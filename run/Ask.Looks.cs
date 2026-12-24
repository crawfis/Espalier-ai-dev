using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// How it looks: the rubric the owner writes, the pictures and recordings of a piece's versions side by side, and
/// the verdict they give from them. The page shows and records. It ranks nothing.
/// </summary>
static partial class Ask
{
    /// <summary>One picture or recording of a piece: the evidence it is in, what it shows, and the version it is of.</summary>
    sealed record Shot(string Id, string Name, string What, string Version, Recording? Film);

    static readonly string[] Stills = { ".png", ".jpg", ".jpeg", ".webp" };
    /// <summary>
    /// The version in a name. A role is told to end the name in it, as "burst-v2" does. In one application pictures taken
    /// before that were named "v4-win" and "shot-v4-2", so it is read wherever it stands as a word of its own.
    /// </summary>
    static readonly Regex OfVersion = new(@"(^|[-_. ])v(\d+)(?=$|[-_. ])", RegexOptions.IgnoreCase);
    /// <summary>How many pictures that name no version are shown for one piece. The rest are in the evidence.</summary>
    const int MostLoose = 12;

    /// <summary>The evidence a piece names, the newest first, each with the version a trial tried where it was a trial.</summary>
    static List<(string Id, string Tried)> LookedIn(Node n)
    {
        var found = new List<(string Id, string Tried)>();
        foreach (string label in new[] { "EVIDENCE", "EXAMINED", "TRIED", "FAULTS" })
            foreach (string line in T.All(n.L, label))
                foreach (Match m in Id.Matches(line).Where(m => m.Value[0] == 'E'))
                {
                    string tried = label is "EXAMINED" or "TRIED" && Regex.Match(line, @"/(v\d+)\s") is { Success: true } v ? v.Groups[1].Value : "";
                    if (!found.Any(f => f.Id == m.Value)) found.Add((m.Value, tried));
                }
        return found.OrderByDescending(f => f.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Every picture and recording kept with a piece's evidence, with the version each is of where its name or its trial says.</summary>
    static List<Shot> Shots(App a, Node n)
    {
        var found = new List<Shot>();
        foreach (var (id, tried) in LookedIn(n))
        {
            var files = EvidenceFiles(a, id);
            if (files.Count == 0) continue;
            var films = Recordings(a, id, files);
            var inFilms = RecordedFiles(films);
            Shot Made(string name, Recording? film)
            {
                string title = Path.GetFileName(name);
                title = title.EndsWith(FramesEnd, StringComparison.OrdinalIgnoreCase) ? title[..^FramesEnd.Length] : Path.GetFileNameWithoutExtension(title);
                var m = OfVersion.Match(title);
                string what = m.Success ? (title[..m.Index] + title[(m.Index + m.Length)..]).Trim('-', '_', '.', ' ') : title;
                return new(id, name, what.Length > 0 ? what : title, m.Success ? "v" + int.Parse(m.Groups[2].Value) : tried, film);
            }
            found.AddRange(films.Select(x => Made(x.Name, x)));
            found.AddRange(files.Where(f => Stills.Contains(Path.GetExtension(f).ToLowerInvariant()) && !inFilms.Contains(f) && !films.Any(x => x.Name == f || f.StartsWith(x.Name + "/")))
                .Select(f => Made(f, null)));
        }
        return found;
    }

    /// <summary>Whether a piece has something to look at that its owner has given no verdict on yet.</summary>
    static bool LooksWait(Node n, List<Shot> shots) =>
        shots.Count > 0 && shots.Select(s => s.Id).Distinct().Except(Looks.Verdicts(n).LastOrDefault()?.Saw ?? new()).Any();

    /// <summary>The pieces that have pictures or recordings, with whether each still waits for a verdict.</summary>
    static List<(Node Piece, List<Shot> Shots, bool Waits)> LooksOf(App a) =>
        a.Nodes().Where(n => !n.IsAlt).Select(n => (Piece: n, Shots: Shots(a, n))).Where(x => x.Shots.Count > 0)
            .Select(x => (x.Piece, x.Shots, LooksWait(x.Piece, x.Shots))).ToList();

    /// <summary>A line for another view that says how many pieces wait to be looked at, or nothing where none does.</summary>
    static string LooksLine(App a)
    {
        int n = LooksOf(a).Count(x => x.Waits);
        return n == 0 ? "" : $"<a href=\"/looks\">{(n == 1 ? "1 piece has" : n + " pieces have")} pictures or recordings you have not given a verdict on</a>";
    }

    static string LookPath(Node n) => n.Key == "tree" ? "tree" : n.Piece;

    static string QualityList(List<Looks.Quality> qualities) =>
        "<dl class=\"record\">\n" + string.Join("", qualities.Select(q =>
            $"<dt>{E(q.Name)}</dt><dd>{E(q.Wanted)}{(q.Not.Length > 0 ? $"<br><span class=\"hint\">Not: {E(q.Not)}</span>" : "")}</dd>\n")) + "</dl>\n";

    /// <summary>The rubric, with the form that writes it, and every piece there is something to look at.</summary>
    static string LooksView(App a, string token, PageRuns r, string? said = null, string? problem = null, string? typed = null)
    {
        var sb = new StringBuilder("<h1>How it looks</h1>\n<p class=\"stage\">Whether the application looks and feels right is yours to say. A role can say that something is drawn, or that it moved. " +
                                   "None says that it is good. Here you say what you want, look at what was built, and give your verdict.</p>\n");
        var qualities = Looks.Qualities(a);
        string text = typed ?? Looks.RubricText(a);
        sb.Append("<div class=\"cards\">\n<section class=\"card wide\"><h2>What you want it to look and feel like</h2>\n");
        if (Looks.DraftedBy(a) is { } by)
            sb.Append($"<div class=\"banner\"><p>These were drafted by a model ({E(by.Split('.')[0])}). They are built toward as they are. Change what is wrong and save, and they are yours.</p></div>\n");
        sb.Append(qualities.Count > 0 ? QualityList(qualities)
            : "<p>Nothing is written yet. Name a few qualities, and whatever is built is given them. Without them, each builder picks for itself how things look.</p>\n");
        sb.Append($"<details class=\"again\" data-keep=\"rubric\"{(typed != null || qualities.Count == 0 ? " open" : "")}><summary>{(qualities.Count > 0 ? "Change them" : "Write them")}</summary>\n" +
                  $"<form method=\"post\" action=\"/rubric\">{Hidden(token, ("was", Print(Looks.RubricText(a))))}\n" +
                  "<p class=\"hint\">One quality on a line: its name, what you want, and after a bar what you do not want. Three to five are enough. For example:<br>" +
                  "<code>quick: an effect is over before the next move | it holds the game up</code><br><code>readable: whose turn it is shows at a glance | you have to look for it</code></p>\n" +
                  $"<textarea name=\"text\" rows=\"7\" spellcheck=\"true\">{E(text)}</textarea>\n<button>Save them</button> " +
                  $"<span class=\"hint\">They are kept in <code>{E(a.Rel(Looks.RubricFile))}</code>. A quality is something to build toward, and never a fault a role can name.</span></form></details>\n</section>\n");

        var all = LooksOf(a);
        string Row((Node Piece, List<Shot> Shots, bool Waits) x)
        {
            int films = x.Shots.Count(s => s.Film != null), stills = x.Shots.Count - films;
            var versions = x.Shots.Select(s => s.Version).Where(v => v.Length > 0).Distinct().ToList();
            var last = Looks.Verdicts(x.Piece).LastOrDefault();
            string has = string.Join(", ", new[] { films > 0 ? Count(films, "recording") : "", stills > 0 ? Count(stills, "picture") : "", versions.Count > 1 ? $"{versions.Count} versions" : "" }.Where(s => s.Length > 0));
            return $"<li><a href=\"/looks/{E(LookPath(x.Piece))}\">{E(x.Piece.Key == "tree" ? a.Name : x.Piece.Piece)}</a> <span class=\"hint\">{E(has)}" +
                   (last != null ? $". Your last verdict, {E(last.On)}: {E(Short(last.Words.Length > 0 ? last.Words : "chose " + last.Chose, 120))}" : "") + "</span></li>";
        }
        var waits = all.Where(x => x.Waits).ToList();
        var seen = all.Where(x => !x.Waits).ToList();
        sb.Append("<section class=\"card wide\"><h2>To look at</h2>\n" + (waits.Count > 0 ? $"<ul>{string.Join("", waits.Select(Row))}</ul>\n"
            : all.Count > 0 ? "<p>Nothing new. You have given a verdict on everything that has pictures.</p>\n"
            : "<p>Nothing has pictures or recordings yet. A comparison takes them of each version of a piece that draws something, and a trial takes them of the application, where the pack says how a screen is looked at.</p>\n") + "</section>\n");
        if (seen.Count > 0) sb.Append($"<section class=\"card wide\"><h2>Looked at</h2>\n<ul>{string.Join("", seen.Select(Row))}</ul>\n</section>\n");
        sb.Append("</div>\n");
        return Shell(a, r, "", "How it looks", sb.ToString(), said, problem);
    }

    /// <summary>One piece: what was taken of each of its versions, side by side, and the form for the owner's verdict.</summary>
    static string LooksPieceView(App a, string token, PageRuns r, string path, string? said = null, string? problem = null, string typed = "")
    {
        var n = PieceAddress(a, path.Trim('/')) == null ? null : a.FindNode(path.Trim('/'));
        if (n == null || n.IsAlt) return LooksView(a, token, r, said, problem ?? $"There is no piece {path.Trim('/')} here.");
        string name = n.Key == "tree" ? a.Name : n.Piece, at = $"/looks/{E(LookPath(n))}";
        var shots = Shots(a, n);
        var sb = new StringBuilder($"<p><a href=\"/looks\">How it looks</a></p>\n<h1>{E(name)}, side by side</h1>\n");
        sb.Append($"<p class=\"stage\">{(T.Get(n.L, "PURPOSE") is { Length: > 0 } purpose ? Inline(a, purpose) + " " : "")}<a href=\"{PieceAddress(a, n.Key)}\">The piece</a></p>\n");
        var qualities = Looks.Qualities(a);
        sb.Append(qualities.Count > 0 ? $"<section class=\"card wide\"><h2>What you said you want</h2>\n{QualityList(qualities)}</section>\n"
            : "<p class=\"hint\">You have not said what you want it to look and feel like. <a href=\"/looks\">Write a few qualities</a>, and what is built next is given them.</p>\n");

        // ---- what was taken, each thing shown on a row of its own with its versions beside each other ----
        var versions = n.Versions().ToDictionary(v => v.Name, v => v.L);
        string Stands(string v) => !versions.TryGetValue(v, out var l) ? "" : n.Chosen == $"{n.Piece}/{v}" ? "chosen" : T.Get(l, "SUPERSEDED") != null ? "set aside" : "built, not chosen";
        long room = FilmRoom;
        var loose = shots.Where(s => s.Version.Length == 0).ToList();
        var shown = shots.Where(s => s.Version.Length > 0).Concat(loose.Take(MostLoose)).ToList();
        if (shown.Count == 0) sb.Append("<p>Nothing was taken of it yet: no picture, and no recording.</p>\n");
        else if (shown.Any(s => s.Film is { Frames.Count: > 0 }))
            sb.Append($"<p class=\"hint\"><a href=\"{at}\">Play them all from the start together</a>. Each holds still while the pointer rests on it.</p>\n");
        foreach (var what in shown.GroupBy(s => s.What).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append($"<h2>{E(what.Key)}</h2>\n<div class=\"side\">\n");
            foreach (var s in what.OrderBy(s => s.Version.Length == 0).ThenBy(s => Node.VersionNumber(s.Version.Length > 0 ? s.Version : "v0")).ThenByDescending(s => s.Id, StringComparer.Ordinal))
            {
                sb.Append($"<div><p class=\"of\"><b>{(s.Version.Length > 0 ? E(s.Version) : "no one version")}</b>{(Stands(s.Version) is { Length: > 0 } stands ? $" <span class=\"hint\">{stands}</span>" : "")} " +
                          $"<a class=\"hint\" href=\"/evidence/{s.Id}\">{s.Id}</a></p>\n");
                if (s.Film != null) sb.Append(Played(a, s.Film, ref room));
                else
                {
                    string file = Path.GetFullPath(a.Rel($"evidence/{s.Id}/{s.Name}"));
                    long size = new FileInfo(file).Length;
                    if (size > room) sb.Append($"<p class=\"hint\"><a href=\"{E(FileAddress(s.Id, s.Name))}\">Open it by itself</a>: this page already holds as much as it can.</p>\n");
                    else
                    {
                        room -= size;
                        sb.Append($"<a href=\"{E(FileAddress(s.Id, s.Name))}\"><img class=\"shot\" alt=\"{E(Path.GetFileName(s.Name))}\" src=\"{DataAddress(file, Path.GetExtension(s.Name).ToLowerInvariant())}\"></a>\n");
                    }
                }
                sb.Append("</div>\n");
            }
            sb.Append("</div>\n");
        }
        if (loose.Count > MostLoose)
            sb.Append($"<p class=\"hint\">{loose.Count - MostLoose} more pictures are in the evidence: {string.Join(", ", loose.Skip(MostLoose).Select(s => s.Id).Distinct().Select(id => Linked(a, id)))}.</p>\n");

        // ---- what the owner said before, and what they say now ----
        var verdicts = Looks.Verdicts(n);
        if (verdicts.Count > 0)
            sb.Append("<h2>What you said of it</h2>\n<ul class=\"check\">" + string.Join("", Enumerable.Reverse(verdicts).Select(v =>
                $"<li><span class=\"hint\">{E(v.On)}, {E(v.By)}: {(v.Chose.Length > 0 ? "chose " + E(v.Chose) : "chose none")}{(v.Again ? ", and had it built again" : "")}.</span> {E(v.Words)}</li>")) + "</ul>\n");
        var live = versions.Where(v => T.Get(v.Value, "SUPERSEDED") == null).Select(v => v.Key).OrderBy(Node.VersionNumber).ToList();
        sb.Append($"<section class=\"card wide\"><h2>Your verdict</h2>\n<form method=\"post\" action=\"/verdict\">{Hidden(token, ("piece", n.Key), ("saw", string.Join(" ", shots.Select(s => s.Id).Distinct())))}\n");
        if (n.State != "stale" && live.Count > 0)
            sb.Append("<p>" + string.Join(" ", live.Select(v =>
                $"<label><input type=\"radio\" name=\"version\" value=\"{E(v)}\"{(n.Chosen == $"{n.Piece}/{v}" ? " checked" : "")}> {E(v)}{(n.Chosen == $"{n.Piece}/{v}" ? ", chosen now" : "")}</label>")) + "</p>\n" +
                (live.Count > 1 ? "<p class=\"hint\">Choosing another version has what was built on the one chosen before built again.</p>\n" : ""));
        sb.Append($"<textarea name=\"words\" rows=\"3\" placeholder=\"What you think of it, in your own words: what is right, what is not, and what to keep from the others.\">{E(typed)}</textarea>\n");
        sb.Append(n.State == "stale" ? "<p class=\"hint\">It is waiting to be built again already. What you say is given to whoever builds it.</p>\n"
            : "<p><label><input type=\"checkbox\" name=\"again\" value=\"yes\"> Build it again with what I said, starting from the version chosen</label></p>\n");
        sb.Append("<button>Give the verdict</button> <span class=\"hint\">Your words are kept as you typed them, beside the piece's spec, and are given to whoever builds it next.</span></form></section>\n");
        return Shell(a, r, "", $"{name}, side by side", sb.ToString(), said, problem);
    }

    /// <summary>The rubric as the person wrote it over, unless it was changed since it was shown.</summary>
    static string SetRubric(App a, string text, string was)
    {
        if (Print(Looks.RubricText(a)) != was)
            throw new EspalierError("The rubric was changed by something else since this page was drawn, so nothing was written. What you wrote is still below: check it against what is there now, then save again.");
        return Looks.SaveRubric(a, text, a.PeopleFor("owner").FirstOrDefault() ?? Environment.UserName);
    }
}
