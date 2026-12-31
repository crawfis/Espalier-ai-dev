using System.Text;

namespace Espalier;

static partial class Ask
{
    /// <summary>The application's files a person reads, in the order they come to be: what each holds.</summary>
    static readonly (string Key, string File, string Title, string Holds)[] Kept =
    {
        ("description", "description.md", "Description", "What you want, in your own words, with what you have said since"),
        ("frame", "frame.md", "Frame", "What is being built and why"),
        ("survey", "survey.md", "Survey", "What the platform already provides for each need"),
        ("architecture", "architecture.md", "Architecture", "The layers, the systems in each, and what each system offers the others"),
        ("outfit", "outfit.md", "Outfit", "What the application is built with"),
        ("roles", "roles.md", "Roles", "Who holds each seat"),
        ("requests", "requests.md", "Requests", "Every open request to the platform, in full, to hand to whoever changes it"),
        ("board", "board.md", "Board", "What is waiting on whom, written again after every call"),
    };

    /// <summary>
    /// One of the application's files, drawn for reading, with the others listed beside it. A file that
    /// waits to be written again says why, and says so while it is being written.
    /// </summary>
    static string FilesView(App a, PageRuns r, string key, string token = "", string? said = null, string? problem = null, string? typed = null)
    {
        var have = Kept.Where(k => a.Has(k.File)).ToList();
        if (key.Length == 0) key = have.Any(k => k.Key == "frame") ? "frame" : have.FirstOrDefault().Key ?? "description";
        var shown = Kept.FirstOrDefault(k => k.Key == key);
        var sb = new StringBuilder("<div class=\"two files\">\n<nav class=\"list\" aria-label=\"Files\"><ul>\n");
        foreach (var k in Kept)
            sb.Append(a.Has(k.File)
                ? $"<li><a href=\"/files/{k.Key}\"{(k.Key == key ? " class=\"cur\"" : "")}>{k.Title}<i>{E(k.File)}</i></a></li>\n"
                : $"<li class=\"none\"><span>{k.Title}<i>not written yet</i></span></li>\n");
        sb.Append($"<li><a href=\"/looks\">Rubric<i>{(a.Has(Looks.RubricFile) ? E(Looks.RubricFile) : "how you want it to look")}</i></a></li>\n");
        sb.Append("</ul></nav>\n<article class=\"doc\">\n");
        if (shown.Key == null)
            sb.Append($"<h1>No such file</h1>\n<p>There is no file called {E(key)} here.</p>\n");
        else if (!a.Has(shown.File))
            sb.Append($"<h1>{shown.Title}</h1>\n<p>{E(shown.Holds)}. It has not been written yet.</p>\n");
        else
        {
            sb.Append($"<h1>{shown.Title} <span class=\"hint\">{E(shown.File)}</span></h1>\n<p class=\"hint\">{E(shown.Holds)}. Last written {E(When(File.GetLastWriteTime(a.Rel(shown.File)).ToString("o")))}.</p>\n");
            // Why it waits to be written again, and whether that is going on now.
            var stale = key switch { "frame" => a.FrameStale(), "outfit" => a.OutfitStale(), "architecture" => a.ArchitectureStale(), _ => new List<string>() };
            string? writer = key switch { "frame" => "framer", "outfit" => "outfitter", "architecture" => "architect", _ => null };
            var now = writer == null ? null : a.Calls().LastOrDefault(c => c.Role == writer && c.Result == "running");
            if (now != null)
                sb.Append($"<div class=\"banner\"><p>Being written again now, by the {E(writer)} on {E(now.Model)}, for {Since(now.Started)}. <a href=\"/calls/{E(now.Folder)}\">The call</a></p></div>\n");
            if (stale.Count > 0)
                sb.Append("<div class=\"banner\"><p>" + (now == null ? "It waits to be written again, because:" : "Because:") + "</p><ul>" +
                          string.Join("", stale.Select(l => $"<li>{Linked(a, E(l))}</li>")) + "</ul></div>\n");
            if (key == "architecture" && a.Has("architecture.md"))
            {
                // The systems under their layers and which uses which, drawn from the file. Each system leads to its own page.
                var shape = Architecture.Parse(T.Read(a.Rel("architecture.md"))).Proposed;
                string drawn = Architecture.UsesSvg(shape, "uses", name => PieceAddress(a, name));
                if (drawn.Length > 0)
                    sb.Append($"<h2>Which system uses which</h2>\n<div class=\"scroll\">{drawn}</div>\n<p class=\"hint\">{E(Architecture.UsesKey(shape))} A system that is broken down leads to its page.</p>\n");
                sb.Append("<p><a href=\"/files/architecture.html\">What passes between the systems, the application from outside, and each other shape it could take</a>, on a page of its own.</p>\n");
            }
            if (key == "description" && Unstarted(a))
                sb.Append("<p class=\"hint\">Nothing is written here yet. Write it on <a href=\"/start\">Start</a>, or in this file.</p>\n");
            else if (key == "description")
                sb.Append("<p class=\"hint\">To add to it, say something about the whole application on <a href=\"/decisions\">Decisions</a>. Your words are added here as you give them.</p>\n");
            string text = ReadShared(a.Rel(shown.File));
            if (key == "roles")
            {
                // Each seat on a row of its own. The notes under them are drawn as any other text.
                var rows = text.Replace("\r\n", "\n").Split('\n').Select(l => (Line: l, Row: SeatLine.Match(l))).ToList();
                sb.Append(RolesForm(a, token, text, typed) + Record(rows.Where(x => x.Row.Success).Select(x => (E(x.Row.Groups[1].Value), (string?)E(x.Row.Groups[2].Value)))));
                text = string.Join("\n", rows.Where(x => !x.Row.Success).Select(x => x.Line));
            }
            const int most = 400_000;
            sb.Append(Md(a, text.Length > most ? text[..most] : text));
            if (text.Length > most) sb.Append($"<p class=\"hint\">Only its first {most / 1000} KB is shown. The whole is in <code>{E(a.Rel(shown.File))}</code>.</p>\n");
        }
        sb.Append("</article>\n</div>\n");
        return Shell(a, r, "files", shown.Title ?? "Files", sb.ToString(), said, problem);
    }

    /// <summary>What a file held when it was shown, so that a change made since is not written over.</summary>
    static string Print(string text) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n").Trim())))[..16];

    static string RolesForm(App a, string token, string text, string? typed)
    {
        var here = Setup.Here(a.Machine);
        return $"<details class=\"again\"{(typed != null ? " open" : "")}><summary>Change who holds each seat</summary>\n<form method=\"post\" action=\"/roles\">{Hidden(token, ("was", Print(text)))}\n" +
               $"<p class=\"hint\">Models on this machine: {(here.Count > 0 ? E(string.Join(", ", here)) : "none was found")}. <a href=\"/computer\">This computer</a> has how each of them stands. A name that is not a model is taken to be a person.</p>\n" +
               $"<textarea name=\"text\" rows=\"30\" class=\"code\" spellcheck=\"false\">{E(typed ?? text)}</textarea>\n<button>Save it</button> <span class=\"hint\">A run that is going takes it up at its next look.</span></form></details>\n";
    }

    /// <summary>Writes roles.md over, unless it was changed since it was shown. Returns how the seats were read, so that a name typed wrong is seen.</summary>
    static string SetRoles(App a, string text, string was)
    {
        text = text.Replace("\r\n", "\n").Trim();
        string file = a.Rel("roles.md"), who = a.PeopleFor("owner").FirstOrDefault() ?? Environment.UserName;
        if (T.Get(text.Split('\n').ToList(), "owner") is not { Length: > 0 }) throw new EspalierError("It has to keep a line that says who the owner is, such as: owner: Ada. Nothing was changed.");
        // Who came in from elsewhere by a link and held a seat until now.
        var seated = People.All(a).Select(x => x.Name).Where(n => People.SeatsOf(a, n).Count > 0).ToList();
        using (a.Lock())
        {
            if (Print(ReadShared(file)) != was) throw new EspalierError("roles.md was changed by something else since this page was drawn, so nothing was written. What you wrote is still below: check it against the file as it is now, then save again.");
            T.WriteText(file, text);
            a.RereadSeats();
            a.Ledger("owner", who, "app", "roles.md", 0, "changed who holds the seats");
        }
        var people = Holders(a).Where(h => !a.Machine.Models.ContainsKey(h.Holder)).GroupBy(h => h.Holder).Select(g => $"{g.Key} ({string.Join(", ", g.Select(x => x.Seat))})").ToList();
        // A link is taken back by its owner, and not by a change to the seats. So it is said where someone keeps one.
        var still = seated.Where(n => People.SeatsOf(a, n).Count == 0).ToList();
        return $"Saved. Read as people: {(people.Count > 0 ? string.Join("; ", people) : "nobody")}. Every other holder is a model." +
               (still.Count > 0 ? $" {string.Join(" and ", still)} {(still.Count == 1 ? "holds no seat now and still has a link" : "hold no seat now and still have links")}: " +
                                  "they can come in, read, report an issue and say how a walk-through went. A link is taken back under People." : "");
    }

    static readonly System.Text.RegularExpressions.Regex SeatLine = new(@"^([a-z][a-z-]*(?: small| plan)?):\s*(\S.*)$");

    /// <summary>Every seat that is held, with each of its holders. The settings among the lines, and the notes under them, are left out.</summary>
    internal static List<(string Seat, string Holder)> Holders(App a) =>
        a.Seats.Select(l => SeatLine.Match(l)).Where(m => m.Success && m.Groups[1].Value is not ("ask" or "wait" or "hold" or "small plan"))
            .SelectMany(m => m.Groups[2].Value.Split(',').Select(h => (m.Groups[1].Value, h.Trim()))).Where(x => x.Item2.Length > 0).ToList();
}
