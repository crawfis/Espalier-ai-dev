using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// requests.md: every open request to the platform in full, for whoever changes the platform.
/// The board names each request in one line. This file is the one to hand over: each item with
/// its number, the files it names written from the platform's folder, and the items a piece is
/// waiting on first. Written from the request files and never edited by hand.
/// </summary>
static class Requests
{
    public const string FileName = "requests.md";

    /// <summary>One request, as its file holds it.</summary>
    public sealed record Request(string Id, List<string> L, string Kind, string State, List<string> Items, List<string> Loose)
    {
        public string Get(string label) => T.OneLine(T.Get(L, label));
        public bool Open => State is "open" or "sent";
        public bool AboutDocuments => Kind.StartsWith("doc", StringComparison.OrdinalIgnoreCase);
        public bool Waited => Get("WAITING") is { Length: > 0 } w && w.ToUpperInvariant() != "NONE";
    }

    public static List<Request> All(App a) => a.Items("requests", "R").Select(r => Parse(r.Id, r.L)).ToList();

    /// <summary>The open issues that wait on a request: only the change it asks for can mend them.</summary>
    public static List<Issue> IssuesOn(App a, string id) => a.Issues().Where(i => i.Open && i.WaitsOn == id).ToList();

    static readonly Regex LabelLine = new(@"^[A-Z][A-Z '\-]{0,30}:(\s|$)");

    /// <summary>The labeled lines, then one item per list entry. A line that continues an entry is joined to it.</summary>
    public static Request Parse(string id, List<string> l)
    {
        var items = new List<string>();
        var loose = new List<string>();
        bool inItem = false;
        foreach (var line in l)
        {
            if (line.StartsWith("- ")) { items.Add(line[2..].Trim()); inItem = true; }
            else if (line.Trim().Length == 0) inItem = false;
            else if (inItem && (line.StartsWith(' ') || line.StartsWith('\t'))) items[^1] += " " + line.Trim();
            else if (!LabelLine.IsMatch(line)) { loose.Add(line.Trim()); inItem = false; }
            else inItem = false;
        }
        return new Request(id, l, (T.Get(l, "KIND") ?? "").Trim(), (T.Get(l, "STATE") ?? "open").Trim(), items, loose);
    }

    /// <summary>
    /// The pieces named on a request's WAITING line, each as a piece path such as "label/apply".
    /// A role may name a piece the way its task names the spec, "tree/label/apply". Both are the
    /// same piece, and both are read as the path without "tree/".
    /// </summary>
    public static List<string> WaitingPieces(IEnumerable<string> l) =>
        (T.Get(l, "WAITING") ?? "").Split(',', ' ', ';')
            .Select(x => x.Trim().Trim('`', '.', '"', '\'').Replace('\\', '/'))
            .Where(x => x.Length > 0 && x.ToUpperInvariant() != "NONE")
            .Select(x => x.StartsWith("tree/", StringComparison.OrdinalIgnoreCase) ? x["tree/".Length..] : x)
            .Distinct().ToList();

    static readonly Regex Side = new(@"Wrong:\s*(document|source|cannot tell)", RegexOptions.IgnoreCase);

    /// <summary>Which side an item of a request about documents believes wrong: document, source, or cannot tell.</summary>
    public static string Believed(string item) =>
        Side.Match(item) is { Success: true } m ? m.Groups[1].Value.ToLowerInvariant() : "cannot tell";

    /// <summary>How many items of a request believe the document wrong, the source wrong, or cannot tell.</summary>
    public static int[] Count(Request r)
    {
        var n = new int[3];
        foreach (var item in r.Items.Where(i => Side.IsMatch(i)))
            n[Believed(item) switch { "document" => 0, "source" => 1, _ => 2 }]++;
        return n;
    }

    // ---------- the files an item names ----------

    /// <summary>
    /// The platform's tracked files, to write a shortened file name in full. A role is asked to name
    /// every file from the platform's folder. Where it did not, this finds the file it meant when only
    /// one fits, and says so when several do.
    /// </summary>
    public sealed class Files
    {
        readonly HashSet<string> _exact;
        readonly Dictionary<string, List<string>> _byName = new(StringComparer.Ordinal);
        readonly HashSet<string> _extensions = new(StringComparer.Ordinal);
        readonly HashSet<string> _folders = new(StringComparer.Ordinal);

        public Files(IEnumerable<string> tracked)
        {
            _exact = tracked.Select(f => f.Replace('\\', '/')).ToHashSet(StringComparer.Ordinal);
            foreach (var f in _exact)
            {
                string name = f[(f.LastIndexOf('/') + 1)..];
                if (!_byName.TryGetValue(name, out var list)) _byName[name] = list = new();
                list.Add(f);
                int dot = name.LastIndexOf('.');
                if (dot > 0) _extensions.Add(name[(dot + 1)..]);
                for (int i = f.IndexOf('/'); i > 0; i = f.IndexOf('/', i + 1)) _folders.Add(f[..i]);
            }
        }

        // A path with an extension: letters, digits, dots, dashes and underscores, with folders before it.
        static readonly Regex Mention = new(@"(?<![\w./\\\-])((?:[\w.\-]+[/\\])*[\w\-][\w.\-]*\.[A-Za-z0-9]{1,8})(?![\w\-/\\])");
        static readonly Regex Pathlike = new(@"(?<![\w./\\\-])[\w.\-]+(?:[/\\][\w.\-]+)+");

        /// <summary>
        /// The folders a request is about, in two lists: those its WHERE line names, which are tried
        /// first, and those of every file it names in full.
        /// </summary>
        public List<List<string>> Context(Request r)
        {
            List<string> In(IEnumerable<string> texts)
            {
                var found = new HashSet<string>(StringComparer.Ordinal);
                foreach (var text in texts)
                    foreach (Match m in Pathlike.Matches(text))
                    {
                        string p = m.Value.Replace('\\', '/').TrimEnd('.');
                        if (_exact.Contains(p)) found.Add(p[..p.LastIndexOf('/')]);
                        else if (_folders.Contains(p)) found.Add(p);
                    }
                return found.ToList();
            }
            return new() { In(new[] { r.Get("WHERE") }), In(r.Items.Append(r.Get("WHERE"))) };
        }

        /// <summary>How many folders below a folder the request is about a file sits: 0 in it, -1 outside it.</summary>
        static int Below(string folder, string context) =>
            folder == context ? 0 : folder.StartsWith(context + "/", StringComparison.Ordinal) ? folder[(context.Length + 1)..].Split('/').Length : -1;

        /// <summary>
        /// The item with each shortened file name written in full where exactly one tracked file ends
        /// with it. What stays unsettled is returned as notes: a name taken to be one file because of
        /// the folders the request is about, and a name that fits several files or none.
        /// </summary>
        public (string Text, List<string> Notes) InFull(string item, List<List<string>> context)
        {
            var notes = new List<string>();
            string text = Mention.Replace(item, m =>
            {
                string written = m.Value;
                string p = written.Replace('\\', '/');
                while (p.StartsWith("./")) p = p[2..];
                string name = p[(p.LastIndexOf('/') + 1)..];
                if (!_extensions.Contains(name[(name.LastIndexOf('.') + 1)..])) return written;     // not a file of this platform
                bool hasFolder = p.Contains('/');
                if (hasFolder && _exact.Contains(p)) return written;

                var byName = _byName.TryGetValue(name, out var same) ? same : new List<string>();
                var fits = byName.Where(f => f == p || f.EndsWith("/" + p, StringComparison.Ordinal)).ToList();
                bool wrongFolder = fits.Count == 0 && hasFolder;
                if (wrongFolder) fits = byName;
                if (fits.Count == 0)
                {
                    // A bare name that no file has is most often not a file of the platform at all.
                    if (hasFolder) Note($"no file of the platform is at `{written}`");
                    return written;
                }
                if (fits.Count == 1 && !wrongFolder) return fits[0];

                // Several fit, or the folder as written does not exist: the folders the request is about may settle it.
                bool atTop = !hasFolder && _exact.Contains(p);
                List<string> Nearest(List<string> folders)
                {
                    var inside = fits.Where(f => f.Contains('/'))
                        .Select(f => (File: f, Below: folders.Select(c => Below(f[..f.LastIndexOf('/')], c)).Where(d => d >= 0).DefaultIfEmpty(-1).Min()))
                        .Where(x => x.Below >= 0).ToList();
                    return inside.Count == 0 ? new() : inside.Where(x => x.Below == inside.Min(y => y.Below)).Select(x => x.File).ToList();
                }
                var best = new List<string>();
                foreach (var folders in context)
                    if ((best = Nearest(folders)).Count == 1) break;
                string List(List<string> l) => string.Join(" or ", l.Select(f => $"`{f}`"));
                if (best.Count == 1)
                    Note(wrongFolder ? $"no file is at `{written}`; taken to be `{best[0]}`"
                        : atTop ? $"`{written}` may be `{best[0]}` and not the file of that name at the top of the platform"
                        : $"`{written}` is taken to be `{best[0]}`");
                else if (best.Count > 1)
                    Note($"{(wrongFolder ? $"no file is at `{written}`" : $"which `{written}` is not clear")}: " +
                         (best.Count <= 4 ? $"it could be {List(best)}" : $"{best.Count} files in the folders this request is about have that name"));
                else if (!atTop)
                    Note($"{(wrongFolder ? $"no file is at `{written}`" : $"which `{written}` is not clear")}: " +
                         (fits.Count <= 4 ? $"it could be {List(fits)}" : $"{fits.Count} files have that name, none in the folders this request is about"));
                return written;

                void Note(string n) { if (!notes.Contains(n)) notes.Add(n); }
            });
            return (text, notes);
        }
    }

    // ---------- the file ----------

    static readonly Dictionary<string, string> Written = new();

    /// <summary>
    /// Writes requests.md when a request or the platform's commit has changed since this program last
    /// wrote it. Returns the file's path, or null when the application has no request.
    /// </summary>
    public static string? Write(App a, bool always = false)
    {
        string file = a.Rel(FileName);
        var folder = new DirectoryInfo(a.Rel("requests"));
        var files = folder.Exists ? folder.GetFiles("R*.md") : Array.Empty<FileInfo>();
        if (files.Length == 0) return File.Exists(file) ? file : null;
        string held = string.Join(",", a.Issues().Where(i => i.Open && i.WaitsOn.Length > 0).Select(i => $"{i.Id}:{i.WaitsOn}:{i.Weight}"));
        string stamp = $"{a.PlatformAt()}|{files.Length}|{files.Max(f => f.LastWriteTimeUtc.Ticks)}|{files.Sum(f => f.Length)}|{held}";
        lock (Written)
        {
            if (!always && File.Exists(file) && Written.TryGetValue(file, out var was) && was == stamp) return file;
            T.WriteText(file, Build(a));
            Written[file] = stamp;
        }
        return file;
    }

    /// <summary>One line on what is open, for the board and for the command.</summary>
    public static string Summary(List<Request> open)
    {
        if (open.Count == 0) return "No request to the platform is open.";
        var docs = open.Where(r => r.AboutDocuments).ToList();
        var said = new List<string>();
        int waited = open.Count(r => r.Waited);
        if (waited > 0) said.Add($"{waited} that a piece is waiting on");
        foreach (var kind in open.Where(r => !r.AboutDocuments).Select(r => r.Kind).Distinct())
            said.Add($"{open.Count(r => r.Kind == kind)} of kind {kind}");
        if (docs.Count > 0)
        {
            var n = docs.Select(Count).ToList();
            said.Add($"{docs.Count} about documents that disagree with the source (believed wrong: the document in {n.Sum(x => x[0])} places, " +
                     $"the source in {n.Sum(x => x[1])}, and in {n.Sum(x => x[2])} it could not be told)");
        }
        return $"{open.Count} {(open.Count == 1 ? "request is" : "requests are")} open, with {open.Sum(r => r.Items.Count)} items: {string.Join("; ", said)}.";
    }

    public static string Build(App a)
    {
        var all = All(a);
        var open = all.Where(r => r.Open).ToList();
        var tracked = Directory.Exists(a.Platform) || App.TrackedFiles != null ? a.Tracked() : null;
        var files = tracked is { Count: > 0 } ? new Files(tracked) : null;
        string at = a.PlatformAt();

        var sb = new StringBuilder();
        void L(string line = "") => sb.Append(line).Append('\n');

        L($"# {a.Name}: requests to the platform");
        L();
        L($"Written {T.Now()} from the files in `requests/`. Do not edit; it is written again when a request changes.");
        L();
        var people = a.PeopleFor("platform-maintainer");
        L($"For {(people.Count > 0 ? string.Join(", ", people) + ", who maintains the platform" : "the platform's maintainer")}, and for whoever makes the changes there. " +
          "This one file holds every open request in full, so it can be handed over as it is.");
        L();
        if (a.Platform.Length > 0)
            L($"The platform is at `{a.Platform.Replace('\\', '/')}`{(at.Length > 0 ? $", now at commit `{at}`" : "")}. Files are named from that folder." +
              (files != null ? " Where a request shortened a file's name and only one file of the platform fits, the full name is written here in its place. " +
                               "Where that could not be settled, a line under the item says so." : ""));
        L();
        L(Summary(open));
        int decided = all.Count - open.Count;
        if (decided > 0) L($"{decided} more {(decided == 1 ? "is" : "are")} decided (merged or declined) and left out.");
        if (open.Count == 0) return sb.ToString();
        L();
        L("Each item has a number: R0004.2 is the second item of request R0004. Use it to say what was done about an item.");
        L($"When a request is decided, {(people.Count > 0 ? people[0] : "the maintainer")} records it from the application's folder: `espalier request <request> merged` or `declined`.");

        var held = open.ToDictionary(r => r.Id, r => IssuesOn(a, r.Id));
        int section = 0;
        void Section(string title, string says, List<Request> requests, Func<string, bool>? only = null)
        {
            var shown = requests.Select(r => (R: r, Items: r.Items.Select((text, i) => (Text: text, N: i + 1)).Where(x => only == null || only(x.Text)).ToList()))
                .Where(x => only == null || x.Items.Count > 0).ToList();
            if (shown.Count == 0) return;
            int items = shown.Sum(x => x.Items.Count);
            L();
            L($"## {++section}. {title} ({items} {(items == 1 ? "item" : "items")} in {shown.Count} {(shown.Count == 1 ? "request" : "requests")})");
            L();
            L(says);
            foreach (var (r, its) in shown)
            {
                L();
                L($"### {r.Id}: {r.Get("WHAT")}");
                L();
                L($"- Kind: {r.Kind}{(r.State == "sent" ? ", already sent" : "")}");
                foreach (var (label, word) in new[] { ("WHERE", "Where"), ("WHY", "Why"), ("TRIED FIRST", "Tried first"), ("BREAKS", "Breaks"),
                                                      ("RAISED BY", "Raised by"), ("SOURCE WRONG", "Found since, the source is wrong at"), ("CHANGE", "Change"), (Repository.RequestOn, "Pull request") })
                    if (r.Get(label) is { Length: > 0 } v) L($"- {word}: {v}{(label == "RAISED BY" && r.Get("PLATFORM AT") is { Length: > 0 } then ? $", with the platform at commit `{then}`" : "")}");
                foreach (var said in T.All(r.L, Owner.MaintainerSaid)) L($"- The maintainer said: {said}");
                if (r.Waited) L($"- Waiting on it: {r.Get("WAITING")}");
                foreach (var i in held.GetValueOrDefault(r.Id) ?? new List<Issue>()) L($"- An issue waiting on it: {i.Id} ({i.Weight}), {i.About}");
                foreach (var note in r.Loose) L($"- Note: {note}");
                if (only != null && its.Count < r.Items.Count) L($"- {its.Count} of its {r.Items.Count} items are here. The others are in another section.");
                if (its.Count > 0) L();
                var context = files?.Context(r) ?? new List<List<string>>();
                foreach (var (text, n) in its)
                {
                    var (full, notes) = files != null ? files.InFull(text, context) : (text, new List<string>());
                    L($"- **{r.Id}.{n}** {full}");
                    foreach (var note in notes) L($"    - File name: {note}.");
                }
            }
        }

        var waitedOn = open.Where(r => r.Waited).ToList();
        var issueWaits = open.Where(r => !r.Waited && held[r.Id].Count > 0).ToList();
        var rest = open.Where(r => !r.Waited && held[r.Id].Count == 0).ToList();
        var docs = rest.Where(r => r.AboutDocuments).ToList();
        Section("A piece of the application is waiting on these",
            "Nothing that uses them is built until they are decided.", waitedOn);
        Section("An issue found in the application is waiting on these",
            "Each issue can only be mended by the change asked for, so it is not taken up until the request is decided.", issueWaits);
        Section("Documents and source disagree, and the source is believed wrong",
            "Each is a change to code, or a ruling that the code is right and the document is to say so. A request about documents does not ask for the code to be changed: " +
            "that needs the maintainer's word.", docs, i => Believed(i) == "source");
        Section("Documents and source disagree, and it could not be told which is wrong",
            "Each needs the maintainer to say which of the two is meant.", docs, i => Believed(i) == "cannot tell");
        Section("Documents and source disagree, and the document is believed wrong",
            "Each is a correction to a document, or to a comment in the source.", docs, i => Believed(i) == "document");
        foreach (var kind in rest.Where(r => !r.AboutDocuments).Select(r => r.Kind).Distinct().OrderBy(k => k == "defect" ? 0 : 1).ToList())
            Section(kind == "defect" ? "Defects no piece is waiting on" : kind == "missing" ? "Missing from the platform, and no piece is waiting on it" : $"Of kind {kind}",
                "Found while the platform was read, and asked for by no piece. Nothing is held up by them, so they come last.",
                rest.Where(r => r.Kind == kind).ToList());
        return sb.ToString();
    }
}
