using System.Collections.Concurrent;
using System.Text;

namespace Espalier;

/// <summary>What the page has found on this computer, and what it is waiting to hear.</summary>
sealed class Looking
{
    public volatile Computer.Look? Found;
    /// <summary>The tools are being looked at now.</summary>
    public volatile bool Now;
    /// <summary>What came of each model that was sent a line.</summary>
    public readonly ConcurrentDictionary<string, Computer.Tried> Tried = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The models that have not answered yet.</summary>
    public readonly ConcurrentDictionary<string, bool> Waiting = new(StringComparer.OrdinalIgnoreCase);
    int _times;

    /// <summary>Something new is there to show.</summary>
    public void Moved() => Interlocked.Increment(ref _times);
    /// <summary>Goes into what the page asks for to see whether it is out of date. Empty until this computer was looked at.</summary>
    public string Stamp => Volatile.Read(ref _times) is > 0 and var n ? $"-{n}" : "";
}

/// <summary>
/// "This computer": what is installed and signed in, how each model stands, and who holds each seat in a new application.
/// Looking calls no model. A model is sent a line only when the person presses the button for it.
/// </summary>
static partial class Ask
{
    static (string Status, string Type, string Content, string? Location) ThisComputer(string root, App? a, string method, string target, string body, string token, PageRuns r)
    {
        var c = r.Computer;
        if (method == "GET")
        {
            if (c.Found == null) LookAgain(root, r);
            return ("200 OK", "text/html", ComputerView(root, a, token, r, said: target.Contains("done=") ? r.Told : null), null);
        }
        var form = Form(body);
        string One(string name) => form.Where(f => f.Name == name).Select(f => f.Value).FirstOrDefault()?.Trim() ?? "";
        try
        {
            if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was done. This one is current.");
            switch (One("do"))
            {
                case "look":
                    LookAgain(root, r);
                    return ("303 See Other", "text/plain", "Done.", "/computer");
                case "try":
                    TryThem(root, r);
                    return ("303 See Other", "text/plain", "Done.", "/computer");
                case "save":
                    r.Told = Computer.Save(root, Computer.Seats.ToDictionary(s => s.Name, s => One("seat " + s.Name)), form.Where(f => f.Name == "local").Select(f => f.Value.Trim()), One("newer") == "yes");
                    // The application whose page this is knows the models as they are now.
                    a?.RereadSeats(always: true);
                    break;
                case "take" when a != null:
                    r.Told = Owner.TakeSeats(a);
                    break;
                default: throw new EspalierError("The page does not know what was asked of it. Nothing was done.");
            }
            c.Moved();
            return ("303 See Other", "text/plain", "Done.", "/computer?done=APP.told");
        }
        catch (Exception e) when (e is EspalierError or IOException or UnauthorizedAccessException)
        {
            return ("200 OK", "text/html", ComputerView(root, a, token, r, problem: e.Message, given: One("do") == "save" ? One : null), null);
        }
    }

    static void LookAgain(string root, PageRuns r)
    {
        var c = r.Computer;
        lock (c)
        {
            if (c.Now) return;
            c.Now = true;
        }
        c.Moved();
        _ = Task.Run(async () =>
        {
            try { c.Found = await Computer.Find(new Machine(root), Kit.Found(root)); }
            finally { c.Now = false; c.Moved(); }
        });
    }

    /// <summary>Sends a line to each model that can be called here. The page waits for them as it closes, as for any call.</summary>
    static void TryThem(string root, PageRuns r)
    {
        var c = r.Computer;
        if (c.Found is not { } found) throw new EspalierError("This computer has not been looked at yet. Nothing was sent.");
        lock (c)
        {
            if (!c.Waiting.IsEmpty) return;
            var models = Computer.Stand(new Machine(root), found).Where(s => s.Callable).Select(s => s.Model).ToList();
            if (models.Count == 0) throw new EspalierError("No model here can be called, so nothing was sent.");
            foreach (var m in models) { c.Tried.TryRemove(m.Name, out _); c.Waiting[m.Name] = true; }
            var work = Task.Run(async () =>
            {
                try { await Computer.Try(root, models, r.Closing, (m, came) => { c.Tried[m.Name] = came; c.Waiting.TryRemove(m.Name, out _); c.Moved(); }); }
                finally { c.Waiting.Clear(); c.Moved(); }
            });
            lock (r.Singles) r.Singles.Add(work);
        }
        c.Moved();
    }

    // ---------- the view ----------

    static string ComputerView(string root, App? a, string token, PageRuns r, string? said = null, string? problem = null, Func<string, string>? given = null)
    {
        // How things stood before it is drawn: what changes while it is drawn is then seen at the next look.
        string version = a != null ? VersionNow(a, r) : "";
        var c = r.Computer;
        var machine = new Machine(root);
        var sb = new StringBuilder("<h1>This computer</h1>\n<p>What Espalier can call here, and which model does what in a new application. Looking calls no model.</p>\n");
        if (c.Now) sb.Append("<div class=\"working\" role=\"status\"><span class=\"spin\" aria-hidden=\"true\"></span><span>Looking at what is installed and signed in. This takes a few seconds.</span></div>\n");
        if (c.Found is { } found)
        {
            var stand = Computer.Stand(machine, found, c.Tried);
            sb.Append(ToolsFound(found, token, c.Now)).Append(KitsFound(root, found)).Append(ModelsHere(machine, stand, token, c)).Append(SeatsForm(root, machine, found, stand, token, given)).Append(TakeForm(a, machine, token));
        }
        if (a == null) sb.Append("<p><a href=\"/\">Set up an application, or open one</a></p>\n");
        if (a == null) return Bare("This computer", "/computer", sb.ToString(), token, r, said, problem);
        string page = Shell(a, r, "computer", "This computer", sb.ToString(), said, problem);
        return page.Insert(page.IndexOf(" data-app=", StringComparison.Ordinal), $" data-at=\"/computer\" data-version=\"{E(version)}\"").Replace(ComesBack, ComesBack.Replace("value=\"\"", "value=\"/computer\""));
    }

    static string ToolsFound(Computer.Look found, string token, bool now)
    {
        string Row(Computer.Tool t)
        {
            string how = !t.Here ? "not found" : t.SignedIn switch { true => $"signed in with {E(t.Account)}", false => "<b>signed out</b>", _ => t.Via == "ollama" ? $"{Count(t.Ids.Count, "model")} pulled" : t.Via == "git" ? "found" : "found. Whether it is signed in could not be told" };
            string left = string.Join("<br>", t.Quotas.Select(q => $"{E(q.Of)}, {E(q.Over)}: {(q.Left <= 0 ? "<b>none left</b>" : $"{q.Left}% left")}{(q.Left < 100 && q.Back is { } back ? $", whole again {E(When(back))}" : "")}"));
            return $"<tr><td><b>{E(t.Title)}</b>{(t.Version.Length > 0 ? $" {E(t.Version)}" : "")}</td><td>{how}</td><td>{left}</td></tr>\n";
        }
        return "<section class=\"focus wide\">\n<h2>What is installed</h2>\n<div class=\"scroll\"><table class=\"calls\"><tr><th>Tool</th><th>How it stands</th><th>What it says is left</th></tr>\n" + string.Join("", found.Tools.Select(Row)) + "</table></div>\n" +
               $"<form method=\"post\" action=\"/computer\">{Hidden(token, ("do", "look"))}<button class=\"quiet\"{(now ? " disabled" : "")}>Look again</button> <span class=\"hint\">Looked at {E(When(found.At))}.</span></form>\n</section>\n";
    }

    /// <summary>
    /// The kits found here, and how each program stands that one of them says it uses. Nothing is installed from here:
    /// what is missing is said, with what the kit says to do about it.
    /// </summary>
    static string KitsFound(string root, Computer.Look found)
    {
        var kits = Kit.Found(root);
        if (kits.Count == 0) return "";
        var sb = new StringBuilder("<section class=\"focus wide\">\n<h2>What the kits need</h2>\n<p class=\"hint\">A kit is what someone wrote down for one way of building on a platform: how an application on it is laid out and built, what each role is told, and the programs that takes. " +
                                   "Espalier looks for those programs, and installs none of them.</p>\n");
        foreach (var k in kits)
        {
            var needs = found.Needs.Where(s => string.Equals(s.Kit.Folder, k.Folder, StringComparison.OrdinalIgnoreCase)).ToList();
            sb.Append($"<h3>{E(k.Name)}{(k.For.Length > 0 ? $": {E(k.For)}" : "")}</h3>\n<p class=\"hint\"><code>{E(k.Folder)}</code></p>\n");
            if (needs.Count > 0)
                sb.Append("<div class=\"scroll\"><table class=\"calls\"><tr><th>It uses</th><th>How it stands</th><th>Looked for with</th></tr>\n" + string.Join("", needs.Select(s =>
                    $"<tr><td><b>{E(s.Need.What)}</b>{(s.Need.Must ? "" : "<br><span class=\"hint\">better with it</span>")}</td>" +
                    $"<td>{(s.Here switch { true => "found", false => "<b>not found</b>", _ => "<b>did not answer</b>" })}{(s.Here != true && s.Need.Otherwise.Length > 0 ? $"<br>{E(s.Need.Otherwise)}" : "")}</td>" +
                    $"<td><code>{E(s.Need.Check)}</code>{(s.Need.Says.Length > 0 ? $"<br><span class=\"hint\">which has to say: {E(s.Need.Says)}</span>" : "")}</td></tr>\n")) + "</table></div>\n");
            else if (k.Needs.Count > 0) sb.Append("<p class=\"hint\">It was found after this computer was looked at. Look again to see how what it uses stands.</p>\n");
            else sb.Append("<p class=\"hint\">It names no program of its own.</p>\n");
            if (k.ClaudeTools.Count > 0)
                sb.Append($"<p class=\"hint\">In an application on it, a Claude Code call may also use: <code>{E(string.Join(", ", k.ClaudeTools))}</code>. A tool of a server is there only where you have set that server up in Claude Code.</p>\n");
        }
        return sb.Append("</section>\n").ToString();
    }

    static string ModelsHere(Machine machine, List<Computer.Standing> stand, string token, Looking c)
    {
        int can = stand.Count(s => s.Callable);
        string Now(Computer.Standing s) => c.Waiting.ContainsKey(s.Model.Name) ? "<span class=\"spin\" aria-hidden=\"true\"></span> sent a line, and waiting" : s.Usable ? E(s.Why) : $"<b>{(s.Callable ? "not now" : "cannot be used")}</b>: {E(s.Why)}";
        return "<section class=\"focus wide\">\n<h2>The models</h2>\n<div class=\"scroll\"><table class=\"calls\"><tr><th>Model</th><th>Its name in the tool</th><th>How it stands</th></tr>\n" +
               string.Join("", stand.Select(s => $"<tr><td><b>{E(s.Model.Name)}</b></td><td>{E(s.Model.Via)}: {E(s.Model.Id)}</td><td>{Now(s)}</td></tr>\n")) + "</table></div>\n" +
               (can == 0 ? "" : $"<form method=\"post\" action=\"/computer\">{Hidden(token, ("do", "try"))}<button class=\"quiet\"{(c.Waiting.IsEmpty ? "" : " disabled")}>Try {(can == 1 ? "it" : $"these {can}")}</button> " +
                    "<span class=\"hint\">Sends each one line, and uses that much of the plan its tool is signed in to. It is the only way to know that your plan has a model.</span></form>\n") +
               $"<p class=\"hint\">They are listed in <code>{E(machine.From)}</code>.</p>\n</section>\n";
    }

    static string SeatsForm(string root, Machine machine, Computer.Look found, List<Computer.Standing> stand, string token, Func<string, string>? given)
    {
        var usable = stand.Where(s => s.Usable).Select(s => s.Model.Name).ToList();
        var sb = new StringBuilder("<section class=\"focus wide\">\n<h2>Who does what in a new application</h2>\n");
        if (usable.Count == 0) sb.Append("<p><b>No model can be used here yet.</b> Install Claude Code or another of the tools above and sign in to it, then look again.</p>\n");
        sb.Append($"<p class=\"hint\">{(Computer.Saved ? "As you saved it." : "A suggestion, from what was found. Change what you like: nothing is kept until you save it.")} Where a seat has more than one model, put commas between them. {(usable.Count > 0 ? $"Ready here: {E(string.Join(", ", usable))}." : "")}</p>\n" +
                  $"<form method=\"post\" action=\"/computer\">{Hidden(token, ("do", "save"))}\n<div class=\"scroll\"><table class=\"calls seats\"><tr><th>Seat</th><th>Held by</th><th></th></tr>\n");
        foreach (var seat in Computer.Seats)
        {
            string could = string.Join(", ", Computer.Suggest(seat, machine, usable.Contains)), why = Computer.WhyNot(seat, stand), holds = given?.Invoke("seat " + seat.Name) ?? machine.Seat(seat.Name) ?? could;
            string note = string.Join(" ", new[] { holds != could && could.Length > 0 ? $"Suggested now: <b>{E(could)}</b>." : "", why.Length > 0 ? E(why) + "." : "" }.Where(x => x.Length > 0));
            sb.Append($"<tr><td><label for=\"seat-{E(seat.Name.Replace(' ', '-'))}\"><b>{E(seat.Name)}</b></label><br><span class=\"hint\">{E(seat.Does)}</span></td>" +
                      $"<td><input id=\"seat-{E(seat.Name.Replace(' ', '-'))}\" name=\"seat {E(seat.Name)}\" value=\"{E(holds)}\" spellcheck=\"false\"></td><td class=\"hint\">{note}</td></tr>\n");
        }
        sb.Append("</table></div>\n");
        if (Computer.Unlisted(machine, found) is { Count: > 0 } locals)
            sb.Append($"<details class=\"again\"><summary>Local models that are not in the list ({locals.Count})</summary>\n<p class=\"hint\">No build by a local model was ever chosen, so none is suggested. One you tick is added as a model that can only read a message and reply. Once it is saved, name it above for a seat, such as builder small. It cannot hold a seat that reads files or runs something: {E(string.Join(", ", Computer.Seats.Select(s => s.Name).Where(Flow.NeedTools.Contains)))}.</p>\n" +
                      string.Join("", locals.Select(l => $"<p><label><input type=\"checkbox\" name=\"local\" value=\"{E(l)}\"> {E(l)}</label></p>\n")) + "</details>\n");
        if (Computer.Differs(root) is { Count: > 0 } other)
            sb.Append($"<p><label><input type=\"checkbox\" name=\"newer\" value=\"yes\"{(Computer.Behind(root) ? " checked" : "")}> Take the models as Espalier's own <code>machine.md</code> has them now</label><br><span class=\"hint\">{E(string.Join("; ", other))}.</span></p>\n");
        return sb.Append($"<p><button>Save for this computer</button> <span class=\"hint\">It is kept in <code>{E(Computer.MachineFile)}</code>, which is read in place of Espalier's own <code>machine.md</code>. Applications you have keep their seats.</span></p>\n</form>\n</section>\n").ToString();
    }

    /// <summary>For the application whose page this is: its seats that are held otherwise, and a way to have them held as here.</summary>
    static string TakeForm(App? a, Machine machine, string token)
    {
        if (a == null || !Computer.Saved) return "";
        var roles = ReadShared(a.Rel("roles.md")).Replace("\r\n", "\n").Split('\n').ToList();
        var apart = Owner.SeatsApart(roles, machine);
        return $"<section class=\"focus wide\">\n<h2>{E(a.Name)}</h2>\n" + (apart.Count == 0 ? "<p>Its seats are held as above.</p>\n"
            : "<p>It has given these seats to others:</p>\n" + Record(apart.Select(x => (E(x.Seat), (string?)$"{E(T.Get(new[] { roles[x.At] }, x.Seat) ?? "")} <span class=\"hint\">above: {E(x.Now)}</span>"))) +
              $"<form method=\"post\" action=\"/computer\">{Hidden(token, ("do", "take"))}<button class=\"quiet\">Use the seats above in {E(a.Name)} too</button> <span class=\"hint\">A seat that a person holds is left as it is.</span></form>\n") + "</section>\n";
    }
}
