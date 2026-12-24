using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>Search, and the pages of evidence that links lead to.</summary>
static partial class Ask
{
    static string SearchBox(string q = "") =>
        $"<form class=\"find\" action=\"/search\" method=\"get\" role=\"search\"><input id=\"find\" name=\"q\" type=\"search\" value=\"{E(q)}\" placeholder=\"Search, or an id such as P0012\" aria-label=\"Search\"></form>";

    /// <summary>
    /// The page a search names outright: an id, in short or in full, a call by its number or folder, a piece or a
    /// version of one. Null where it names none, and the words are looked for instead.
    /// </summary>
    static string? Straight(App a, string q)
    {
        if (Regex.Match(q, @"^([PFIRE])\s*(\d{1,4})$", RegexOptions.IgnoreCase) is { Success: true } id)
            return IdAddress(a, id.Groups[1].Value.ToUpperInvariant() + id.Groups[2].Value.PadLeft(4, '0'));
        string call = q.StartsWith("calls/") ? q["calls/".Length..].TrimEnd('/') : q;
        if (Regex.IsMatch(call, @"^\d{4,}(-[\w.-]+)?$") && Directory.Exists(a.Rel("calls")) &&
            Directory.GetDirectories(a.Rel("calls"), call.Contains('-') ? call : call + "-*").FirstOrDefault() is { } folder) return $"/calls/{Path.GetFileName(folder)}";
        return PieceAddress(a, Regex.Replace(q.Replace('\\', '/').Trim('/'), @"\s+(v\d+)$", "/$1"));
    }

    /// <summary>What has every word of the search in it: points, issues, requests, guesses and pieces, each by what it says of itself.</summary>
    static string SearchView(App a, PageRuns r, string q)
    {
        var words = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        const int most = 40;
        var sb = new StringBuilder($"<h1>Search</h1>\n<form class=\"mode\" action=\"/search\" method=\"get\"><input class=\"line\" name=\"q\" type=\"search\" value=\"{E(q)}\" aria-label=\"Search\"><button class=\"quiet\">Search</button></form>\n");
        if (words.Length == 0) return Shell(a, r, "", "Search", sb.Append("<p>Write a word, an id, or a piece. An id or a piece goes straight to its page.</p>\n").ToString());
        if (Regex.IsMatch(q, @"^[PFIRE]\s*\d{1,4}$", RegexOptions.IgnoreCase)) sb.Append($"<p>There is no {E(q.ToUpperInvariant())} here.</p>\n");
        List<Point> points;
        List<Issue> issues;
        List<Requests.Request> requests;
        List<(string Id, string File, List<string> L)> flags;
        List<Node> nodes;
        using (a.Lock())
        {
            points = a.Points();
            issues = a.Issues();
            requests = Requests.All(a);
            flags = a.Items("flags", "F");
            nodes = a.Nodes();
        }
        int found = 0;
        // A thing fits when every word is somewhere in what it says of itself. One that has them all in its title comes first.
        void Group(string title, IEnumerable<(string At, string Name, string Title, string Under)> all)
        {
            bool Has(string text) => words.All(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
            var fits = all.Where(x => Has($"{x.Name} {x.Title} {x.Under}")).OrderBy(x => !Has($"{x.Name} {x.Title}")).ToList();
            if (fits.Count == 0) return;
            found += fits.Count;
            sb.Append($"<h2>{title} <span class=\"hint\">{fits.Count}</span></h2>\n<ul class=\"check\">" + string.Join("", fits.Take(most).Select(x =>
                $"<li><a href=\"{x.At}\"><span class=\"id\">{E(x.Name)}</span> {Marked(x.Title, words)}</a>{(x.Under.Length > 0 ? $"<p class=\"hint\">{Marked(Short(x.Under, 300), words)}</p>" : "")}</li>\n")) + "</ul>\n" +
                (fits.Count > most ? $"<p class=\"hint\">The first {most} are shown. Another word narrows it down.</p>\n" : ""));
        }
        Group("Pieces", nodes.Select(n => (PieceAddress(a, n.Key) ?? "/pieces/", n.Piece, T.Get(n.L, "PURPOSE") ?? "", string.Join(" · ", T.All(n.L, "OFFERS")))));
        Group("Questions and rules", points.Select(p => ($"/{p.Id}", p.Id, p.About, p.RuleNow)));
        Group("Issues", issues.Select(i => ($"/{i.Id}", i.Id, i.About, T.Get(i.L, "TO FIX") ?? "")));
        Group("Requests to the platform", requests.Select(x => ($"/{x.Id}", x.Id, x.Get("WHAT"), x.Get("WHERE"))));
        Group("Guesses made while building", flags.Select(f => ($"/{f.Id}", f.Id, T.Get(f.L, "ASSUMED") ?? "", "")));
        if (found == 0) sb.Append($"<p>Nothing has {(words.Length == 1 ? "that word" : "all of those words")} in it. The search looks at what points, rules, issues, requests and guesses say, and at what pieces are for and offer. <a href=\"/history?on={E(Uri.EscapeDataString(q))}\">Look in the history</a></p>\n");
        return Shell(a, r, "", $"Search: {q}", sb.ToString());
    }

    /// <summary>Text, escaped, with the words searched for marked.</summary>
    static string Marked(string text, string[] words) =>
        string.Concat(Regex.Split(text, $"({string.Join("|", words.OrderByDescending(w => w.Length).Select(Regex.Escape))})", RegexOptions.IgnoreCase)
            .Select((part, i) => i % 2 == 1 ? $"<mark>{E(part)}</mark>" : E(part)));

    // ---------- evidence ----------

    static readonly string[] Pictures = { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp", ".svg" };

    /// <summary>The files of a piece of evidence, by their path in its folder.</summary>
    static List<string> EvidenceFiles(App a, string id)
    {
        string dir = a.Rel($"evidence/{id}");
        return !Directory.Exists(dir) ? new() : Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/')).OrderBy(f => f != "evidence.md").ThenBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
    }

    static string FileAddress(string id, string file) => $"/evidence/{id}/{string.Join("/", file.Split('/').Select(Uri.EscapeDataString))}";

    /// <summary>What was run and what came out, and every file that was kept with it. For a page of its own, and folded on an issue's page.</summary>
    static string EvidenceBody(App a, string id)
    {
        var files = EvidenceFiles(a, id);
        // A recording is played above the list, and named in it once: its pictures are not listed one by one.
        var recordings = Recordings(a, id, files);
        var recorded = RecordedFiles(recordings);
        var others = files.Where(f => f != "evidence.md" && !recorded.Contains(f)).ToList();
        long room = FilmRoom;
        string played = RecordedBody(a, recordings, ref room);
        string folders = string.Join("", recordings.Where(x => x.Frames.Count > 0).Select(x => $"<li>{E(x.Name)}, {x.Frames.Count} pictures, played above</li>"));
        const int most = 200;
        string record = a.Rel($"evidence/{id}/evidence.md");
        return (File.Exists(record) ? $"<article class=\"doc\">{Md(a, ReadShared(record))}</article>\n" : "<p>It has no record of its own, only the files below.</p>\n") +
            played +
            (others.Count == 0 && folders.Length == 0 ? "" : $"<h2>Its files</h2>\n<ul class=\"evidence\">" + folders + string.Join("", others.Take(most).Select(f => $"<li><a href=\"{E(FileAddress(id, f))}\">{E(f)}</a></li>")) + "</ul>\n" +
                (others.Count > most ? $"<p class=\"hint\">The first {most} of {others.Count} are listed. All are in <code>{E(a.Rel($"evidence/{id}"))}</code>.</p>\n" : ""));
    }

    static string EvidenceView(App a, PageRuns r, string id, string file)
    {
        if (IdAddress(a, id) == null) return Shell(a, r, "", "Evidence", "<h1>No such evidence</h1>\n", problem: $"There is no {id} here.");
        var about = a.Issues().Where(i => i.Evidence == id).Select(i => Linked(a, i.Id)).ToList();
        if (file.Length == 0)
            return Shell(a, r, "", id, $"<h1><span class=\"id\">{id}</span> Evidence</h1>\n<p class=\"stage\">What was run, and what came out.{(about.Count > 0 ? $" {(about.Count == 1 ? "The issue" : "The issues")} found with it: {string.Join(", ", about)}." : "")}</p>\n{EvidenceBody(a, id)}");
        // Only a file in the folder of that evidence is shown, whatever the address says.
        if (!EvidenceFiles(a, id).Contains(file)) return Shell(a, r, "", id, $"<p><a href=\"/evidence/{id}\">{id}</a></p>\n<h1>No such file</h1>\n", problem: $"There is no file {file} in {id}.");
        string path = Path.GetFullPath(a.Rel($"evidence/{id}/{file}"));
        string kind = Path.GetExtension(file).ToLowerInvariant();
        long size = new FileInfo(path).Length;
        string body;
        if (Pictures.Contains(kind) && size <= 8 << 20)
            body = $"<p><img class=\"shot\" alt=\"{E(file)}\" src=\"{DataAddress(path, kind)}\"></p>\n";
        else if (kind is ".webm" or ".mp4" && size <= 8 << 20)
            body = $"<p><video class=\"shot\" controls loop muted autoplay playsinline src=\"{DataAddress(path, kind)}\"></video></p>\n";
        else
        {
            const int most = 300_000;
            string text = size > 32 << 20 ? "\0" : ReadShared(path);
            body = text.Contains('\0') ? $"<p>It is {(size > 32 << 20 ? "too large to show here" : "not text")}. Open it from its folder.</p>\n"
                : (kind is ".html" or ".htm" ? "<p class=\"hint\">Shown as it is written. Open the file itself to see the page it makes.</p>\n" : "") +
                  (text.Length > most ? $"<p class=\"hint\">Its first {most / 1000} KB of {text.Length / 1000} KB.</p>\n" : "") + $"<pre class=\"file\">{E(text.Length > most ? text[..most] : text)}</pre>\n";
        }
        return Shell(a, r, "", file, $"<p><a href=\"/evidence/{id}\">{id}</a></p>\n<h1>{E(file)}</h1>\n<p class=\"hint\"><code>{E(path)}</code></p>\n{body}");
    }
}
