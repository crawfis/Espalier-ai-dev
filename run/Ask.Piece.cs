using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>One piece, or one version of it, in full, and what a person can do about it.</summary>
static partial class Ask
{
    /// <summary>
    /// The pieces, with the one named by the address in full: "", "grid/cells", or "grid/cells/v2". What was typed in
    /// a form that could not be recorded is put back in it.
    /// </summary>
    static string PiecesView(App a, string token, PageRuns r, string path, string? said = null, string? problem = null, string typed = "")
    {
        var t = ReadPieces(a);
        path = path.Trim('/');
        string? at = path.Length == 0 ? null : PieceAddress(a, path)?["/pieces/".Length..];
        if (path.Length > 0 && at == null) problem ??= $"There is no piece {path} here.";
        string version = at != null && Regex.IsMatch(at[(at.LastIndexOf('/') + 1)..], @"^v\d+$") ? at[(at.LastIndexOf('/') + 1)..] : "";
        if (version.Length > 0) at = at![..at!.LastIndexOf('/')];
        string key = at == null ? "" : at == "tree" ? "tree" : "tree/" + at;
        var n = t.Nodes.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        string body = n == null ? PiecesInShort(a, t) : version.Length > 0 ? VersionBody(a, t, n, version, token) : PieceBody(a, t, n, token, typed);
        return Shell(a, r, "pieces", n == null ? "Pieces" : version.Length > 0 ? $"{n.Piece}/{version}" : n.Piece,
            $"<div class=\"two files\">\n{PieceList(a, t, n?.Key ?? "")}<div>\n{body}</div>\n</div>\n", said, problem);
    }

    static string Hidden(string token, params (string Name, string Value)[] more) =>
        $"<input type=\"hidden\" name=\"token\" value=\"{token}\">" + string.Join("", more.Select(m => $"<input type=\"hidden\" name=\"{m.Name}\" value=\"{E(m.Value)}\">"));

    /// <summary>A piece's name with its kind: a system in its layer, a part, a different spec, or the application.</summary>
    static string Kind(App a, Node n) =>
        n.Key == "tree" ? "The application itself: it uses each system."
        : n.IsAlt ? $"A different spec for {LinkedName(a, n.ParentKey["tree/".Length..])}."
        : Flow.IsSystem(n) ? $"A system{(T.Get(n.L, "LAYER") is { Length: > 0 } layer ? $", in the layer {E(layer)}" : "")}."
        : $"A part of {LinkedName(a, n.ParentKey["tree/".Length..])}.";

    static string PieceBody(App a, Breakdown t, Node n, string token, string typed)
    {
        var sb = new StringBuilder($"<h1>{E(n.Piece)}</h1>\n<p class=\"stage\">{Kind(a, n)} It is {E(Stands(t, n))}.</p>\n");
        if (T.Get(n.L, "PURPOSE") is { Length: > 0 } purpose) sb.Append($"<p>{Inline(a, purpose)}</p>\n");
        var held = HeldBack(a, t, n);
        if (held.Count > 0)
            sb.Append($"<section class=\"card\"><h2>{(n.State == "chosen" ? "Still to come" : "What holds it back")}</h2>\n<ul>{string.Join("", held.Select(h => $"<li>{h}</li>"))}</ul></section>\n");

        // ---- its versions, and those of any different spec for it ----
        var others = t.Others(n).ToList();
        var rows = new[] { n }.Concat(others).SelectMany(x => x.Versions().Select(v => (Of: x, v.Name, v.L))).ToList();
        sb.Append("<h2>Versions</h2>\n");
        if (rows.Count == 0) sb.Append("<p>None is built yet.</p>\n");
        else
        {
            bool canChoose = !n.IsAlt && rows.Any(v => CanChoose(n, v.Of, v.Name, v.L));
            if (canChoose) sb.Append("<p class=\"hint\">Choosing another version by hand has what was built on the one chosen before built again.</p>\n");
            sb.Append($"<div class=\"scroll\"><table class=\"calls\"><tr><th>Version</th><th>By</th><th>Built</th><th>Where it stands</th><th>What its builder ran</th>{(canChoose ? "<th></th>" : "")}</tr>\n");
            foreach (var v in rows.OrderBy(v => v.Of.IsAlt).ThenBy(v => v.Of.Key).ThenByDescending(v => Node.VersionNumber(v.Name)))
                sb.Append($"<tr><td><a href=\"{PieceAddress(a, $"{v.Of.Key}/{v.Name}")}\">{E(v.Of.Key == n.Key ? v.Name : v.Of.Key[(n.Key.Length + 1)..] + "/" + v.Name)}</a></td><td>{E(T.Get(v.L, "BUILT BY"))}</td>" +
                          $"<td class=\"when\">{E(When(v.Of.BuiltAt(v.Name).ToLocalTime().ToString("o")))}</td><td>{VersionStands(a, t, n, v.Of, v.Name, v.L)}</td><td>{Inline(a, Short(T.Get(v.L, "RAN") ?? ""))}</td>" +
                          (canChoose ? $"<td>{(CanChoose(n, v.Of, v.Name, v.L) ? ChooseForm(n, v.Of, v.Name, token) : "")}</td>" : "") + "</tr>\n");
            sb.Append("</table></div>\n");
            if (!n.IsAlt && Shots(a, n) is { Count: > 0 } shots)
                sb.Append($"<p><a href=\"/looks/{E(LookPath(n))}\">See {(shots.Select(s => s.Version).Where(v => v.Length > 0).Distinct().Count() > 1 ? "its versions side by side" : "what was taken of it")}, and give your verdict</a>" +
                          $"{(Looks.Verdicts(n).LastOrDefault() is { } last ? $" <span class=\"hint\">{(last.ByModel ? "The last, by a model in your place" : "Your last")}, {E(last.On)}: {E(Short(last.Words.Length > 0 ? last.Words : "chose " + last.Chose, 120))}</span>" : "")}</p>\n");
        }

        // ---- what it stands on, and what stands on it ----
        sb.Append("<h2>What it rests on, and what rests on it</h2>\n<dl class=\"record\">\n");
        void Row(string label, IEnumerable<string> html)
        {
            var all = html.ToList();
            if (all.Count == 0) return;
            sb.Append($"<dt>{label}</dt><dd>" + (all.Count <= 8 ? string.Join("<br>", all) : string.Join("<br>", all.Take(6)) + $"<details><summary>{all.Count - 6} more</summary>{string.Join("<br>", all.Skip(6))}</details>") + "</dd>\n");
        }
        string Said(string line) => line.Contains(':') ? $": {Inline(a, line[(line.IndexOf(':') + 1)..].Trim())}" : "";
        var uses = T.All(n.L, "USES");
        Row("Offers", T.All(n.L, "OFFERS").Where(x => x.Length > 0).Select(x => Inline(a, x)));
        Row("Parts", t.Parts(n).Select(k => $"{LinkedName(a, k.Piece)}, {E(Stands(t, k))}"));
        Row("Different specs", others.Select(k => $"{LinkedName(a, k.Piece)}, {E(Stands(t, k))}"));
        Row("Uses", uses.Where(u => u.StartsWith("piece ")).Select(u => LinkedName(a, u["piece ".Length..].Split(':')[0].Trim()) + Said(u)));
        Row("Of the platform", uses.Where(u => u.StartsWith("platform ")).Select(u => $"<code>{E(u["platform ".Length..].Split(" : ")[0].Trim())}</code>{(u.Contains(" : ") ? ": " + Inline(a, u[(u.IndexOf(" : ") + 3)..].Trim()) : "")}"));
        Row("From outside", uses.Where(u => u.StartsWith("outside ")).Select(u => Inline(a, u["outside ".Length..])));
        Row("Used by", t.Nodes.Where(x => x.Key != n.Key && x.UsesPieces.Contains(n.Piece)).Select(x => LinkedName(a, x.Key == "tree" ? "tree" : x.Piece)));
        Row("Rests on", a.RestsOn(n).Select(id => new Point(a, id)).Select(p => $"{Linked(a, p.Id)}{(p.L.Count > 0 ? " " + E(p.About) : "")}"));
        var evidence = Id.Matches(string.Join(" ", new[] { "EVIDENCE", "FAULTS", "EXAMINED", "TRIED" }.SelectMany(x => T.All(n.L, x)))).Select(m => m.Value).Where(x => x[0] == 'E').Distinct().ToList();
        Row("Evidence", evidence.Select(id => Linked(a, id) + E(RecordedCount(a, id))));
        Row("Requests", t.Requests.Where(q => Requests.WaitingPieces(q.L).Contains(n.Piece) || Regex.IsMatch(q.Get("RAISED BY"), $@" on (tree/)?{Regex.Escape(n.Piece)}$")).Select(q => $"{Linked(a, q.Id)} ({E(q.State)}): {E(q.Get("WHAT"))}"));
        sb.Append("</dl>\n");

        // ---- what was found in it ----
        var issues = t.Issues.Where(i => i.On.Contains(n.Piece)).OrderBy(i => !i.Open).ThenBy(i => i.Level).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
        if (issues.Count > 0)
        {
            var busy = RunningOf(a.Calls());
            sb.Append("<h2>Issues in it</h2>\n<ul class=\"check\">" + string.Join("", issues.Select(i => $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span> {E(i.About)}</a> <span class=\"hint\">{E(IssueStands(i, busy))}</span></li>")) + "</ul>\n");
        }

        // ---- what a person can do ----
        if (n.State != "stale")
            sb.Append($"<details class=\"again\"><summary>Have it built again</summary>\n<form method=\"post\" action=\"/again\">{Hidden(token, ("piece", n.Key))}\n" +
                      "<p class=\"hint\">Its spec is written again with your reason in hand, its versions are set aside and kept, and it is built again at the next run.</p>\n" +
                      "<textarea name=\"words\" rows=\"2\" placeholder=\"Why, in your own words. Optional.\"></textarea>\n<button>Build it again</button>\n</form></details>\n");
        if (!n.IsAlt)
            sb.Append($"<details class=\"again\"{(typed.Length > 0 ? " open" : "")}><summary>Report an issue {(n.Key == "tree" ? "you found" : "in it")}</summary>\n{ReportForm(token, n.Key == "tree" ? "" : n.Piece, typed)}</details>\n");

        // ---- the texts themselves, and the calls on it ----
        sb.Append($"<details class=\"again\"><summary>Its spec</summary>\n<article class=\"doc\">{Md(a, string.Join("\n", n.L))}</article></details>\n");
        string binding = Path.Combine(n.Dir, "binding.md");
        if (File.Exists(binding)) sb.Append($"<details class=\"again\"><summary>How its platform calls were checked</summary>\n<article class=\"doc\">{Md(a, T.ReadText(binding))}</article></details>\n");
        var calls = t.Calls.Where(c => c.Target == n.Key).Reverse().ToList();
        if (calls.Count > 0)
            sb.Append($"<details class=\"again\"><summary>{Count(calls.Count, "call")} on it</summary>\n<div class=\"scroll\"><table class=\"calls\"><tr><th>Started</th><th>Call</th><th>Model</th><th>Result</th></tr>\n" + string.Join("", calls.Take(60).Select(c =>
                $"<tr><td class=\"when\">{E(When(c.Started))}</td><td><a href=\"/calls/{E(c.Folder)}\">{E(c.Role)}{(c.Variant.Length > 0 ? " " + E(c.Variant) : "")}</a></td><td>{E(c.Model)}</td><td>{Inline(a, Short(c.Result))}</td></tr>\n")) +
                $"</table></div>{(calls.Count > 60 ? "<p class=\"hint\">The last 60 are shown.</p>" : "")}</details>\n");
        return sb.ToString();
    }

    /// <summary>A text cut to a length, after a whole word where there is one, and with code it was cut in closed again.</summary>
    static string Short(string s, int most = 200)
    {
        if (s.Length <= most) return s;
        int word = s.LastIndexOf(' ', most);
        s = s[..(word > most / 2 ? word : most)].TrimEnd(' ', ',', ';', ':', '(');
        return s + (s.Count(c => c == '`') % 2 == 1 ? "`…" : "…");
    }

    /// <summary>Whether a version could be chosen by hand now: it was built for the spec as it stands, and is not the one chosen.</summary>
    static bool CanChoose(Node main, Node of, string version, List<string> l) =>
        !main.IsAlt && main.State != "stale" && T.Get(l, "SUPERSEDED") == null && main.Chosen != $"{of.Piece}/{version}";

    static string ChooseForm(Node main, Node of, string version, string token) =>
        $"<form method=\"post\" action=\"/choose\">{Hidden(token, ("piece", main.Key), ("version", $"{of.Piece}/{version}"))}<button class=\"quiet\">Choose</button></form>";

    /// <summary>The form that writes down something the person found. Triage weighs it, unless they give the weight.</summary>
    static string ReportForm(string token, string on, string typed) =>
        $"<form method=\"post\" action=\"/report\">{Hidden(token, ("piece", on))}\n" +
        $"<textarea name=\"words\" rows=\"3\" placeholder=\"What you saw, in your own words.\">{E(typed)}</textarea>\n" +
        // How much it matters is the owner's to say. What anyone else writes down is a report, for an owner to take up.
        (Directs ? "<p><label>How much it matters: <select name=\"weight\"><option value=\"\">let it be weighed</option>" +
                   string.Join("", Issue.Levels.Select(w => $"<option>{E(w)}</option>")) + "</select></label></p>\n"
                 : "<p class=\"hint\">It is recorded under your name. An owner takes it up or drops it, and nothing is built from it until then.</p>\n") + "<button>Report it</button>\n</form>\n";

    /// <summary>Where a version stands, in words: chosen and by whom, set aside and why, or built.</summary>
    static string VersionStands(App a, Breakdown t, Node main, Node of, string version, List<string> l)
    {
        string full = $"{of.Piece}/{version}";
        var says = new List<string>();
        if (main.Chosen == full) says.Add("<b>chosen</b>" + (T.Get(main.L, "CHOSEN BY") is { Length: > 0 } by ? $" by hand, {E(by)}" : ""));
        else if (T.Get(l, "SUPERSEDED") is { } why) says.Add($"set aside: {Inline(a, why)}");
        else says.Add(main.Chosen != null ? "built, not chosen" : "built");
        if (T.Get(l, Flow.Accepted) is { } accepted) says.Add($"accepted {E(string.Join(": ", accepted.Split(" : ").Skip(1)))}");
        else if (T.Get(l, Flow.Kept) is { } kept) says.Add($"kept {E(string.Join(": ", kept.Split(" : ").Skip(1)))}");
        var guesses = t.Flags.Where(f => T.Get(f.L, "BY") == full && (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
        if (guesses.Count > 0) says.Add($"holds {(guesses.Count == 1 ? "the guess" : "the guesses")} {string.Join(", ", guesses.Select(f => Linked(a, f.Id)))}");
        return string.Join("; ", says);
    }

    static string VersionBody(App a, Breakdown t, Node n, string version, string token)
    {
        var l = T.Read(n.VersionFile(version));
        var main = n.IsAlt ? t.Nodes.FirstOrDefault(x => x.Key == n.ParentKey) ?? n : n;
        var sb = new StringBuilder($"<p>A version of {LinkedName(a, n.Key == "tree" ? "tree" : n.Piece)}</p>\n<h1>{E(n.Piece)}/{E(version)}</h1>\n");
        sb.Append($"<p class=\"stage\">By {E(T.Get(l, "BUILT BY"))}, {E(When(n.BuiltAt(version).ToLocalTime().ToString("o")))}: {VersionStands(a, t, main, n, version, l)}.</p>\n");
        if (CanChoose(main, n, version, l))
            sb.Append($"{ChooseForm(main, n, version, token)}\n<p class=\"hint\">What was built on the version chosen before is then built again.</p>\n");
        string code = n.CodeOf(version);
        sb.Append(Directory.Exists(code) ? $"<p>Its code is in <code>{E(code)}</code>.</p>\n" : "<p>Its code is no longer in a folder of its own. Git keeps what was committed.</p>\n");
        sb.Append($"<article class=\"doc\">{Md(a, string.Join("\n", l))}</article>\n");
        string surface = Path.Combine(Path.GetDirectoryName(n.VersionFile(version))!, Roles.SurfaceName);
        if (File.Exists(surface)) sb.Append($"<h2>What it has to be called</h2>\n<p class=\"hint\">As its builder listed it, for the pieces that use it.</p>\n<pre class=\"file\">{E(T.ReadText(surface).Trim())}</pre>\n");
        return sb.ToString();
    }

    /// <summary>
    /// What a person does about a piece: choose a version of it, have it built again, or report an issue in it. Each is
    /// what the command does, and what it says it did is shown on the page that comes next, whose address this returns.
    /// </summary>
    static string ActOnPiece(App a, string path, Func<string, string> one, PageRuns r)
    {
        string piece = one("piece");
        if (path == "/report")
        {
            r.Told = Owner.NewIssue(a, one("words"), piece, By, Directs && one("weight") is { Length: > 0 } weight ? weight : null, Standing(a));
            return $"/{r.Told[..5]}?done=APP.told";
        }
        var n = a.FindNode(piece) ?? throw new EspalierError($"There is no piece {piece} here.");
        r.Told = path == "/choose" ? Owner.Choose(a, n.Key, one("version"), By) : Owner.BuildAgain(a, n, one("words"), By);
        return $"{PieceAddress(a, n.Key)}?done=APP.told";
    }
}
