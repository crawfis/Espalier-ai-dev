using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>What the page itself runs. A person can change it while the page is open.</summary>
sealed class PageRuns
{
    /// <summary>The page runs roles. False when it was opened to record only, and while another run goes.</summary>
    public bool Roles;
    /// <summary>Another run goes, so the page records only. Once that one has ended, the page takes the answers up again.</summary>
    public bool Beside;
    /// <summary>The page itself builds: every role, not only the roles that deal with answers. Only when it was opened with --run all, or where it can start no run of its own.</summary>
    public volatile bool Every;
    /// <summary>Until when the page's own building is paused. Every is off until then. Null where it is not paused, or another run builds.</summary>
    public volatile Pausing? Paused;
    /// <summary>The roles the page runs while Every is off.</summary>
    public HashSet<string> Answering = new();
    /// <summary>Ends when the page is closed. A call started from the page is cut off by it, as the page's own calls are.</summary>
    public CancellationToken Closing;
    /// <summary>The calls started from the page one at a time. The page waits for them as it closes.</summary>
    public readonly List<Task> Singles = new();
    /// <summary>What became of the last call started from the page.</summary>
    public volatile string? Said;
    /// <summary>When it was said, so that the same words said twice are two things to tell of.</summary>
    public long SaidAt;
    /// <summary>The build this page started last, for a person to try: which version, when, and whether its window is still there.</summary>
    public volatile Started? Trying;
    /// <summary>The port the page answers at on this computer, and the port of its second address, for people elsewhere. 0 where there is none.</summary>
    public volatile int Port, Door;
    /// <summary>What the second address answers to "/here": drawn at random as the page opens, so that the page knows itself when it asks from outside.</summary>
    public readonly string Mark = Guid.NewGuid().ToString("N");
    /// <summary>What the page found the last time it asked for itself at the address people elsewhere use.</summary>
    public volatile AskedThere? Asked;
    /// <summary>Held while the page asks for itself there, so that it asks once at a time.</summary>
    public readonly object Asking = new();
    /// <summary>When each person who came in from elsewhere last asked for anything.</summary>
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> Here = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>
    /// What the last thing a person recorded from the page said it did, in the words the console prints. Shown on the
    /// page after it, to that person: what is said at this computer is not for someone elsewhere to read.
    /// </summary>
    public string? Told
    {
        get => _told.TryGetValue(Ask.Teller, out var said) ? said : null;
        set { if (value == null) _told.TryRemove(Ask.Teller, out _); else _told[Ask.Teller] = value; }
    }
    readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _told = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What was found on this computer since the page was opened, and what is being looked at now.</summary>
    public readonly Looking Computer = new();

    /// <summary>Building is being started, and until when it is to go on. Null when it is not.</summary>
    public volatile string? Persisting;
    /// <summary>The page is about to run roles again, after another run has ended. No call is started from it meanwhile.</summary>
    public volatile bool Taking;
    /// <summary>Why building did not start, until it is started again.</summary>
    public volatile string? NotBegun;

    /// <summary>The roles the page's run takes up on its next round: null for every role, and none while it makes way for another run.</summary>
    public HashSet<string>? Only() => Persisting != null ? new() : Every ? null : Answering;
}

/// <summary>A pause that ends by itself, and when.</summary>
sealed record Pausing(DateTimeOffset Until);

/// <summary>One asking for the page at the address people elsewhere use: for which address and port, when, and what answered. Status 0 where nothing did.</summary>
sealed record AskedThere(string Address, int Door, DateTimeOffset At, int Status, string Said);

static partial class Ask
{
    /// <summary>The roles that deal with a person's own answers: they go on while nothing is being built, and while building is paused.</summary>
    public static readonly string[] Answers = { "answer-writer", "pushback", "collision", "framer", "overseer", "outfitter" };

    /// <summary>The views across the top of every page, in order. A view is one address.</summary>
    static readonly (string Key, string Path, string Title)[] Views =
        { ("now", "/now", "Now"), ("decisions", "/decisions", "Decisions"), ("try", "/try", "Try it"), ("designer", "/designer", "Designer"), ("running", "/running", "Running"), ("files", "/files/", "Files"),
          ("pieces", "/pieces/", "Pieces"), ("history", "/history", "History") };

    /// <summary>Whether nothing is written yet of what the application is to be. Start is a view only until it is.</summary>
    static bool Unstarted(App a) => !a.Has("frame.md") && !Flow.Described(a);

    static string Tabs(string view, int waiting, int running, bool start) =>
        // Who is let in from elsewhere is seen and changed at this computer only.
        "<nav class=\"views\" aria-label=\"Views\">" + string.Join("", (start ? Views.Prepend((Key: "start", Path: "/start", Title: "Start")) : Views).Concat(From == null ? new[] { (Key: "people", Path: "/people", Title: "People") } : Array.Empty<(string Key, string Path, string Title)>()).Select(v =>
            $"<a href=\"{v.Path}\"{(v.Key == view ? " aria-current=\"page\"" : "")}>{v.Title}" +
            (v.Key == "decisions" && waiting > 0 ? $"<b>{waiting}</b>" : v.Key == "running" && running > 0 ? $"<b>{running}</b>" : "") + "</a>")) + SearchBox() + "</nav>\n";

    /// <summary>Whether a run is going in this application in another process. Only asked when the page runs nothing itself.</summary>
    static bool RunGoing(App a)
    {
        try { using (a.Running()) { } return false; }
        catch (EspalierError) { return true; }
    }

    /// <summary>
    /// A page for any view but the decisions: the same header as the decisions, the views, what is
    /// running, then the view's own content.
    /// </summary>
    /// <summary>What is the person's to look at, by kind. Whether anything is held up by it is said where building is.</summary>
    static string InWords(List<Item> waits) => string.Join(" · ", new[]
    {
        (N: waits.Count(i => i.Group == "question"), What: "question", After: " for you"), (N: waits.Count(i => i.Group == "issue"), What: "issue", After: " waiting on you"),
        (N: waits.Count(i => i.Group is "asked" or "confirm"), What: "answer", After: " to confirm"),
    }.Where(x => x.N > 0).Select(x => Count(x.N, x.What) + x.After));

    static string Shell(App a, PageRuns r, string view, string title, string body, string? said = null, string? problem = null)
    {
        List<Point> points;
        List<CallRecord> calls;
        List<(string Id, string File, List<string> L)> held;
        List<Issue> issues;
        using (a.Lock())
        {
            points = a.Points();
            calls = a.Calls();
            issues = a.Issues();
            held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
        }
        var hold = OnHold(points, Holding(a));
        // Someone who came in from elsewhere is told of what waits on the seats they hold.
        var waits = Items(points, held, issues, calls).Where(i => i.Waits && !hold.Contains(i.Id) && Theirs(a, i.For)).ToList();
        int waiting = waits.Count;
        var running = calls.Where(c => c.Result == "running").ToList();
        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        sb.Append($"<title>{(waiting > 0 ? $"({waiting}) " : "")}{E(title)}: {E(a.Name)}</title>\n<style>{Css}{ViewCss}</style></head><body data-waits=\"{waiting}\" data-app=\"{E(a.Name)}\" data-token=\"{TokenNow}\">\n");
        sb.Append($"<header class=\"top\"><a class=\"app\" href=\"/\">{E(a.Name)}</a> <a class=\"others\" href=\"/applications\">other applications</a>\n<span class=\"counts\">{(waiting > 0 ? InWords(waits) : Unstarted(a) ? "nothing is written yet of what is to be built" : "nothing waits on you")}</span>\n");
        sb.Append(BuildSwitch(a, r, TokenNow));
        sb.Append(Tabs(view, waiting, running.Count, Unstarted(a)));
        if (running.Count > 0)
            sb.Append($"<div class=\"working\" role=\"status\"><span class=\"spin\" aria-hidden=\"true\"></span><span><b>Working now:</b> {string.Join(" · ", running.Select(c => $"{E(Doing(c))}, {Since(c.Started)}"))}</span></div>\n");
        if (Program.NewerSource(a.Root) is { } newer)
            sb.Append($"<div class=\"banner problem\"><p><b>This page is running an older build of Espalier.</b> run/{E(newer)} has changed since it was built. " +
                      $"Close this page with Ctrl+C in its console, delete <code>{E(Path.Combine(a.Root, "run", "out"))}</code>, and start it again.</p></div>\n");
        if (said != null) sb.Append($"<p class=\"banner done\">{E(said)}</p>\n");
        if (problem != null) sb.Append($"<div class=\"banner problem\"><p>{E(problem)}</p></div>\n");
        sb.Append($"<main class=\"view\">\n{body}</main>\n{NewsList(a, waits, r)}<script id=\"run\">{Script}</script></body></html>\n");
        return sb.ToString();
    }

    /// <summary>
    /// A state file as HTML: headings, paragraphs, lists, tables, code, and labeled lines as rows.
    /// Everything is escaped first. What it names that has a page here becomes a link.
    /// </summary>
    static string Md(App a, string text)
    {
        var sb = new StringBuilder();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var para = new List<string>();
        void Flush()
        {
            if (para.Count > 0) sb.Append($"<p>{Inline(a, string.Join(" ", para))}</p>\n");
            para.Clear();
        }
        for (int i = 0; i < lines.Length; i++)
        {
            string l = lines[i].TrimEnd();
            if (l.TrimStart().StartsWith("```"))
            {
                Flush();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].TrimStart().StartsWith("```"); i++) code.Add(lines[i].TrimEnd());
                sb.Append($"<pre>{E(string.Join("\n", code))}</pre>\n");
            }
            else if (Regex.Match(l, @"^(#{1,6})\s+(.*)$") is { Success: true } h)
            {
                Flush();
                int n = Math.Min(h.Groups[1].Length + 1, 4);
                sb.Append($"<h{n}>{Inline(a, h.Groups[2].Value)}</h{n}>\n");
            }
            else if (l.TrimStart().StartsWith('|'))
            {
                Flush();
                var rows = new List<string>();
                for (; i < lines.Length && lines[i].TrimStart().StartsWith('|'); i++) rows.Add(lines[i].Trim());
                i--;
                bool head = rows.Count > 1 && Regex.IsMatch(rows[1], @"^\|[\s:|-]+$");
                sb.Append("<div class=\"scroll\"><table>");
                for (int k = 0; k < rows.Count; k++)
                {
                    if (head && k == 1) continue;
                    string tag = head && k == 0 ? "th" : "td";
                    sb.Append("<tr>" + string.Join("", rows[k].Trim('|').Split('|').Select(c => $"<{tag}>{Inline(a, c.Trim())}</{tag}>")) + "</tr>");
                }
                sb.Append("</table></div>\n");
            }
            else if (Regex.Match(l, @"^(\s*)([-*]|\d+\.)\s+(.*)$") is { Success: true } li)
            {
                Flush();
                // A line set in under the item goes on with it.
                string item = li.Groups[3].Value;
                while (i + 1 < lines.Length && Regex.IsMatch(lines[i + 1], @"^\s{2,}(?![-*]\s|\d+\.\s|\||```|\s)")) item += " " + lines[++i].Trim();
                string mark = li.Groups[2].Value.EndsWith('.') ? E(li.Groups[2].Value) : "•";
                sb.Append($"<p class=\"li\" style=\"margin-left:{(Math.Min(li.Groups[1].Length, 12) * 0.6 + 0.2).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}rem\"><span class=\"mark\">{mark}</span>{Inline(a, item)}</p>\n");
            }
            else if (T.AnyLabel.IsMatch(l))
            {
                Flush();
                int c = l.IndexOf(':');
                sb.Append($"<p class=\"lab\"><b>{E(l[..c])}:</b>{Inline(a, l[(c + 1)..])}</p>\n");
            }
            else if (l.Trim().Length == 0) Flush();
            else para.Add(l.Trim());
        }
        Flush();
        return sb.ToString();
    }

    /// <summary>A picture named in a document, as "![what it shows](where it is)", or the same words between backticks, which are left as they are.</summary>
    static readonly Regex Pictured = new(@"`[^`]+`|!\[([^\]]*)\]\(\s*([^)\s]+)\s*\)");
    /// <summary>The folder of the application's state where a person puts pictures of their own for a document to show.</summary>
    public const string PicturesFolder = "pictures";
    /// <summary>The largest picture that is drawn in a document.</summary>
    const long LargestPicture = 8 << 20;

    /// <summary>One line of a state file as HTML: escaped, with code, bold, pictures, and the ids that have a page made links.</summary>
    static string Inline(App a, string? s)
    {
        // A picture is taken out first and put back last, so that nothing in it is escaped or made a link.
        var pictures = new List<string>();
        string text = Pictured.Replace(s ?? "", m =>
        {
            if (!m.Groups[2].Success) return m.Value;
            pictures.Add(Picture(a, m.Groups[1].Value.Trim(), m.Groups[2].Value));
            return $"\u0001{pictures.Count - 1}\u0001";
        });
        string html = Regex.Replace(E(text), @"`([^`]+)`", "<code>$1</code>");
        html = Regex.Replace(html, @"\*\*([^*]+)\*\*", "<b>$1</b>");
        html = Linked(a, html);
        return pictures.Count == 0 ? html : Regex.Replace(html, "\u0001(\\d+)\u0001", m => pictures[int.Parse(m.Groups[1].Value)]);
    }

    /// <summary>
    /// A picture that a document names, drawn where it is named. Its place is given from the application's state
    /// folder, and only a picture kept in that folder is drawn: it is put into the page itself, so that nothing is
    /// loaded from elsewhere. One that cannot be drawn says why, in the words the document gave for it.
    /// </summary>
    static string Picture(App a, string shows, string where)
    {
        string Not(string why) => $"<span class=\"hint\">[{E(shows.Length > 0 ? shows : "a picture")}: {E(why)}]</span>";
        string place = where.Replace('\\', '/');
        while (place.StartsWith("./")) place = place[2..];
        if (place.StartsWith(App.StateFolder + "/")) place = place[(App.StateFolder.Length + 1)..];
        if (place.Contains(':') || place.StartsWith('/') || place.Split('/').Contains(".."))
            return Not($"{where} is not drawn. Only a picture kept in the application's state is, such as pictures/<its name>");
        string kind = Path.GetExtension(place).ToLowerInvariant();
        if (!Pictures.Contains(kind)) return Not($"{where} is not a picture this page draws");
        string path = Path.GetFullPath(a.Rel(place));
        if (!path.StartsWith(Path.GetFullPath(a.Dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            return Not($"there is no {place} in {a.Dir}");
        if (new FileInfo(path).Length > LargestPicture) return Not($"{place} is larger than {LargestPicture >> 20} MB, so it is not drawn");
        try { return $"<img class=\"shot\" alt=\"{E(shows)}\"{(shows.Length > 0 ? $" title=\"{E(shows)}\"" : "")} src=\"{DataAddress(path, kind)}\">"; }
        catch (IOException) { return Not($"{place} could not be read just now"); }
    }

    /// <summary>A time from a record, short: the hour today, or the day and hour before today.</summary>
    static string When(string time) =>
        !DateTimeOffset.TryParse(time, out var t) ? time : When(t);

    static string When(DateTimeOffset t) => t.Date == DateTime.Today ? t.ToString("HH:mm") : t.ToString("MMM d, HH:mm");

    /// <summary>What the views other than the decisions add to the page's look.</summary>
    const string ViewCss = """
        nav.views, nav.list { border-right:0; border-top:0; min-height:0; }
        .others { font-size:.82rem; } .go { display:inline-block; padding:.35rem 1rem; border-radius:6px; background:var(--accent); color:var(--card); text-decoration:none; }
        .view > .focus { margin:0 0 1rem; } .view > .focus > h2:first-child { margin-top:.2rem; } .card h3 { font-size:.95rem; margin:.9rem 0 .2rem; } .card h3 + .hint { margin:0 0 .3rem; }
        .setup label { display:block; } .setup input:not([type=checkbox]), .setup select { width:100%; max-width:44rem; display:block; font:inherit; padding:.4rem .5rem; margin:.2rem 0; border:1px solid var(--line); border-radius:6px; background:var(--card); color:var(--ink); }
        main > .focus.wide { max-width:72rem; } table.seats input { width:100%; min-width:16rem; box-sizing:border-box; font:inherit; padding:.3rem .5rem; border:1px solid var(--line); border-radius:6px; background:var(--card); color:inherit; } td .spin { display:inline-block; vertical-align:-.1em; }
        .setup .hint { display:block; max-width:44rem; } ul.known { list-style:none; padding:0; } ul.known li { margin:.4rem 0; } textarea.code { font-family:ui-monospace, Consolas, monospace; font-size:.86rem; }
        details.qr svg { display:block; width:15rem; height:auto; margin:.4rem 0; }
        ol.walks { list-style:none; padding:0; } ol.walks li { padding:.2rem 1rem .8rem; border:1px solid var(--line); border-left-width:4px; border-radius:10px; background:var(--page); margin:1.2rem 0; }
        ol.walks li.works { border-left-color:#2e8b57; } ol.walks li.not { border-left-color:#c0392b; } ol.walks details.again { border-top:0; padding-top:0; margin-top:.6rem; }
        nav.views { display:flex; gap:.15rem; padding:0 1rem; background:var(--card); border-bottom:1px solid var(--line); overflow-x:auto; }
        nav.views a { padding:.55rem .75rem .45rem; color:var(--soft); text-decoration:none; border-bottom:3px solid transparent; white-space:nowrap; font-size:.95rem; }
        nav.views a[aria-current=page] { color:var(--ink); border-bottom-color:var(--accent); font-weight:600; }
        nav.views b { font-weight:600; font-size:.78rem; border:1px solid var(--line); border-radius:999px; padding:0 .4rem; margin-left:.3rem; }
        main.view h2 { margin:1.4rem 0 .5rem; } .scroll { overflow-x:auto; }
        .cards { display:grid; grid-template-columns:repeat(auto-fit, minmax(19rem, 1fr)); gap:1rem; align-items:start; }
        .card { background:var(--card); border:1px solid var(--line); border-radius:10px; padding:.9rem 1.1rem; } .card.wide { grid-column:1/-1; }
        main.view .card h2 { font-size:.8rem; letter-spacing:.04em; text-transform:uppercase; color:var(--soft); margin:0 0 .5rem; }
        .card ul, ul.ready { list-style:none; padding:0; margin:.2rem 0; } .card li { padding:.35rem 0; border-top:1px solid var(--line); } .card li:first-child { border-top:0; } .card li a { text-decoration:none; }
        table.calls { border-collapse:collapse; width:100%; font-size:.93rem; }
        table.calls th, table.calls td, .doc th, .doc td { text-align:left; vertical-align:top; padding:.4rem .8rem .4rem 0; border-bottom:1px solid var(--line); } table.calls th { color:var(--soft); font-weight:600; font-size:.85rem; }
        .took { position:relative; height:.55rem; min-width:8rem; border-radius:4px; background:var(--line); margin:.35rem 0 .2rem; }
        .took i { position:absolute; inset:0 auto 0 0; border-radius:4px; background:var(--accent); } .took.long i { background:var(--warn); } .took u { position:absolute; top:-.2rem; bottom:-.2rem; width:2px; background:var(--ink); }
        .mode { display:flex; flex-wrap:wrap; gap:.4rem 1rem; align-items:center; background:var(--card); border:1px solid var(--line); border-radius:10px; padding:.7rem 1rem; margin:0 0 1rem; max-width:none; }
        .mode p { margin:0; flex:1 1 30rem; } .mode button { margin:0; } form.mode { margin:0 0 1rem; }
        .state { margin:0 0 1rem; } .state p { margin:0; } .state details { margin-top:.6rem; } .state details + p { margin-top:.8rem; } .state form { margin:.5rem 0 0; } .state form button { margin:0; } .state input[type=time], .state input[type=datetime-local] { font:inherit; color:inherit; background:var(--page); border:1px solid var(--line); border-radius:8px; padding:.3rem .5rem; }
        ul.check { list-style:none; padding:0; margin:.4rem 0; } ul.check li { padding:.6rem 0; border-top:1px solid var(--line); } ul.check li p { margin:.25rem 0; }
        ul.check form { margin:.3rem 0 0; display:flex; gap:1rem; align-items:center; }
        ul.ready li { display:flex; flex-wrap:wrap; justify-content:space-between; align-items:center; gap:.3rem 1rem; padding:.35rem 0; border-bottom:1px solid var(--line); } ul.ready form { margin:0; } ul.ready button { margin:0; padding:.25rem .7rem; font-size:.9rem; }
        dl.record { display:grid; grid-template-columns:max-content minmax(0,1fr); gap:.2rem 1rem; } dl.record dt { margin:0; }
        ol.log { list-style:none; padding:0; font-size:.92rem; } ol.log li { padding:.3rem 0; border-top:1px solid var(--line); }
        ol.log .kind { display:inline-block; min-width:3.5rem; color:var(--soft); font-size:.8rem; font-weight:600; } ol.log li.uses, ol.log li.ends { color:var(--soft); }
        pre.file { background:var(--card); border:1px solid var(--line); border-radius:8px; padding:.8rem; }
        .two.files { grid-template-columns:15rem minmax(0,1fr); } .two.files:has(> nav.pieces) { grid-template-columns:21rem minmax(0,1fr); }
        nav.list { padding:0; } nav.list ul { list-style:none; margin:0; padding:0; } nav.list a, nav.list span { display:block; padding:.4rem .5rem; border-radius:8px; color:var(--ink); text-decoration:none; font-size:.95rem; }
        nav.list a.cur { background:var(--card); box-shadow:inset 3px 0 0 var(--accent), 0 0 0 1px var(--line); } nav.list i { display:block; color:var(--soft); font-size:.8rem; font-style:normal; } nav.list .none span { color:var(--soft); }
        .doc { background:var(--card); border:1px solid var(--line); border-radius:10px; padding:1rem 1.3rem; max-width:62rem; } .doc h1 .hint { font-weight:400; font-size:.9rem; }
        .doc p { margin:.45rem 0; } .doc p.lab, .doc p.li { margin:.15rem 0; } .doc .mark { display:inline-block; min-width:2.2rem; padding-right:.3rem; color:var(--soft); } .doc table { border-collapse:collapse; }
        .doc h2, .doc h3, .doc h4 { margin:1.2rem 0 .4rem; } .doc pre { background:var(--page); padding:.6rem; border-radius:6px; overflow-x:auto; } .doc .banner { margin:.5rem 0 1rem; }
        .find { margin:0 0 0 auto; align-self:center; max-width:none; flex:none; } .find input, input.line { font:inherit; font-size:.92rem; color:inherit; background:var(--page); border:1px solid var(--line); border-radius:8px; padding:.25rem .6rem; }
        .find input { width:17rem; max-width:100%; } input.line { flex:1 1 16rem; padding:.45rem .6rem; } select { font:inherit; color:inherit; background:var(--page); border:1px solid var(--line); border-radius:8px; padding:.25rem; }
        .find input:focus-visible, input.line:focus-visible, select:focus-visible { outline:2px solid var(--accent); outline-offset:-1px; }
        .mode p.pick { flex:0 1 auto; display:flex; flex-wrap:wrap; gap:.3rem 1rem; } .pick a { text-decoration:none; } .pick a[aria-current] { color:var(--ink); font-weight:600; border-bottom:2px solid var(--accent); }
        nav.pieces h2 { padding-left:.5rem; } nav.pieces li a, nav.pieces .none > span { display:flex; justify-content:space-between; align-items:baseline; gap:.75rem; font-size:.9rem; } nav.pieces a > span { padding:0; font-size:.9rem; overflow-wrap:anywhere; }
        nav.pieces i { text-align:right; flex:none; max-width:55%; }
        ul.events { list-style:none; padding:0; margin:0; } ul.events li { padding:.3rem 0; border-top:1px solid var(--line); } ul.evidence { columns:18rem; } ul.evidence li { break-inside:avoid; overflow-wrap:anywhere; }
        mark { background:var(--warnbg); color:inherit; padding:0 .1rem; border-radius:3px; } img.shot, video.shot { max-width:100%; border:1px solid var(--line); border-radius:8px; }
        figure.film { margin:1rem 0 1.4rem; } figure.film figcaption { margin-bottom:.4rem; } .reel { overflow:hidden; max-width:100%; border:1px solid var(--line); border-radius:8px; }
        .strip { display:flex; width:calc(var(--n) * 100%); animation-name:reel; animation-iteration-count:infinite; } .strip img { flex:0 0 calc(100% / var(--n)); width:calc(100% / var(--n)); height:auto; display:block; }
        .reel:hover .strip { animation-play-state:paused; } @keyframes reel { to { transform:translateX(-100%); } }
        .side { display:grid; grid-template-columns:repeat(auto-fit, minmax(15rem, 1fr)); gap:1rem; align-items:start; margin:.4rem 0 1.4rem; } .side > div { min-width:0; } .side p.of { margin:0 0 .3rem; }
        .side figure.film { margin:0; } .side figure.film figcaption { font-size:.9rem; }
        table.calls form, table.calls button { margin:0; } table.calls button { padding:.15rem .6rem; font-size:.88rem; } main .card h2 + p { margin-top:0; }
        td.when { white-space:nowrap; } main code { overflow-wrap:anywhere; } .focus + .doc { margin-top:1.2rem; }
        @media (max-width: 800px) { nav.views { flex-wrap:wrap; } .find { margin:.2rem 0 .5rem; } .two.files { grid-template-columns:minmax(0, 1fr); } main.view { padding:1rem; }
          .two.files > nav.list:not(.pieces) { order:0; } .two.files > nav.list:not(.pieces) ul { display:flex; flex-wrap:wrap; gap:.35rem; }
          .two.files > nav.list:not(.pieces) a, .two.files > nav.list:not(.pieces) span { padding:.25rem .65rem; border:1px solid var(--line); border-radius:999px; } .two.files > nav.list:not(.pieces) i { display:none; } }
        """;
}
