using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// A kit: what a person wrote down, ahead of any application, for one way of building on a platform. It is a folder
/// outside Espalier's own, which holds none. In it are kit.md (what it is called, what it is for, the programs it
/// needs and the tools a call may use), pack.md (the text a new pack is started from) and roles/ (what is put after
/// a role's text: common.md for every role, and one file for a role). A pack is written to, so pack.md is copied
/// into it once. The rest is read from the kit each time, so a correction there holds for every application at once.
/// Nothing here knows of any one platform.
/// </summary>
sealed class Kit
{
    public const string FileName = "kit.md";

    public readonly string Folder;
    /// <summary>What it is called: its KIT line, or else its folder's name. A pack started from it has the same name.</summary>
    public readonly string Name;
    /// <summary>What it builds on, in a line, for someone who chooses between kits.</summary>
    public readonly string For;
    public readonly List<Need> Needs;
    /// <summary>The tools a Claude Code call is allowed besides the ones machine.md names, such as those of a server the person has set up.</summary>
    public readonly List<string> ClaudeTools;
    /// <summary>
    /// Its pack.md names no repositories: it is for a platform in one folder, which is said when an application is set
    /// up. Such a kit is one way of building on any library of a kind, and has a pack for each library it was used on.
    /// </summary>
    public readonly bool OneFolder;

    /// <summary>
    /// A program the kit's way of working uses. It is there where the check is a command that is found and ends
    /// without an error, and where what it prints holds Says, if that is given. Must: the work cannot be done without it.
    /// </summary>
    public sealed record Need(string What, string Check, string Says, string Otherwise, bool Must);

    /// <summary>How a need stands on this computer. Here is null where the check could not be run to its end.</summary>
    public sealed record Stands(Kit Kit, Need Need, bool? Here);

    public Kit(string folder)
    {
        Folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var lines = T.Read(Path.Combine(Folder, FileName)).TakeWhile(l => !l.StartsWith("## ")).ToList();
        Name = T.Get(lines, "KIT") is { Length: > 0 } n && !n.StartsWith('<') ? n.Trim() : Path.GetFileName(Folder);
        For = (T.Get(lines, "FOR") ?? "").Trim();
        Needs = lines.Select(l => (Line: l, Must: l.StartsWith("NEEDS:", StringComparison.Ordinal))).Where(x => x.Must || x.Line.StartsWith("BETTER WITH:", StringComparison.Ordinal))
            .Select(x => Read(x.Line[(x.Line.IndexOf(':') + 1)..], x.Must)).OfType<Need>().ToList();
        ClaudeTools = Listed(T.Get(lines, "CLAUDE TOOLS"));
        OneFolder = Repositories(T.Read(Path.Combine(Folder, "pack.md"))).Count == 0;
    }

    /// <summary>The names on a line, with commas between them. One in angle brackets is a blank that was never filled in.</summary>
    public static List<string> Listed(string? line) =>
        (line ?? "").Split(',', ';').Select(x => x.Trim().Trim('`', '/', '\\')).Where(x => x.Length > 0 && !x.StartsWith('<')).ToList();

    /// <summary>"what it is | the command that shows it is there | says text | what to do without it". The last two may be left out.</summary>
    static Need? Read(string line, bool must)
    {
        var parts = line.Split('|').Select(p => p.Trim().Trim('`')).ToList();
        if (parts.Count < 2 || parts[0].Length == 0 || parts[1].Length == 0) return null;
        var rest = parts.Skip(2).Where(p => p.Length > 0).ToList();
        string says = rest.FirstOrDefault(p => p.StartsWith("says ", StringComparison.OrdinalIgnoreCase)) ?? "";
        return new Need(parts[0], parts[1], says.Length > 0 ? says[5..].Trim() : "", string.Join(" ", rest.Where(p => p != says)), must);
    }

    // ---------- the kits there are ----------

    static string Beside(string root) => Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))) ?? root;

    static bool Same(string a, string b) => string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    static bool Inside(string folder, string root) =>
        (Path.GetFullPath(folder) + Path.DirectorySeparatorChar).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The kits on this computer: each folder with a kit.md that lies beside Espalier's own folder, or one folder
    /// further in, so that one repository can hold several. Then the kit of each pack there is, wherever it lies.
    /// </summary>
    public static List<Kit> Found(string root)
    {
        var all = new List<Kit>();
        void Add(string folder)
        {
            try { if (File.Exists(Path.Combine(folder, FileName)) && !Inside(folder, root) && !all.Any(k => Same(k.Folder, folder))) all.Add(new Kit(folder)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        }
        static IEnumerable<string> In(string folder)
        {
            try { return Directory.GetDirectories(folder).Where(d => Path.GetFileName(d) is { Length: > 0 } n && n[0] != '.' && n != "node_modules").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
        }
        foreach (string d in In(Beside(root)))
        {
            Add(d);
            if (!File.Exists(Path.Combine(d, FileName)) && !Same(d, root)) foreach (string inner in In(d)) Add(inner);
        }
        foreach (var p in Setup.Packs(root))
            if (Of(p.Folder) is { Length: > 0 } named) Add(named);
        return all;
    }

    /// <summary>The folder of the kit a pack names on its KIT line, or empty.</summary>
    public static string Of(string pack)
    {
        try { return T.Get(T.Read(Path.Combine(pack, "pack.md")), "KIT") is { Length: > 0 } k && !k.StartsWith('<') ? Path.GetFullPath(Path.Combine(pack, k.Trim().Trim('`'))) : ""; }
        catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException) { return ""; }
    }

    /// <summary>The kit a person named: by its folder, or by the name of one that was found here.</summary>
    public static Kit Named(string root, string said)
    {
        string s = said.Trim().Trim('"');
        if (s.Length > 0 && File.Exists(Path.Combine(Path.GetFullPath(s), FileName)))
            return Inside(s, root) ? throw new EspalierError("A kit is kept outside Espalier's folder, which holds nothing of any one platform.") : new Kit(s);
        var found = Found(root);
        return found.FirstOrDefault(k => k.Name.Equals(s, StringComparison.OrdinalIgnoreCase)) ?? throw new EspalierError(
            $"There is no kit at {s}, and none called that was found: a kit is a folder with a {FileName} in it." +
            (found.Count > 0 ? "\nFound here: " + string.Join(", ", found.Select(k => $"{k.Name} ({k.Folder})")) : $"\nNone was found beside Espalier's folder, in {Beside(root)}."));
    }

    /// <summary>
    /// The pack of a kit: the one there is that names it, or where one is started, under the kit's name: beside the
    /// packs there are, or in a folder "packs" beside Espalier's. A kit for a platform in one folder has a pack for
    /// each such folder, named after both. Without the folder it is the one pack the kit has, and where it has
    /// several, which one is asked.
    /// </summary>
    public string PackFor(string root, string? platform = null)
    {
        var packs = Setup.Packs(root);
        static string Slug(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^a-z0-9.]+", "-").Trim('-');
        static string PlatformOf(string pack) => (T.Get(T.Read(Path.Combine(pack, "pack.md")), "PLATFORM") ?? "").Trim();
        bool onOne = OneFolder && platform is { Length: > 0 };
        bool Mine(string pack)
        {
            try { return Of(pack) is { Length: > 0 } k && Same(k, Folder) && (!onOne || (PlatformOf(pack) is { Length: > 0 } p && Same(p, platform!))); }
            catch (Exception e) when (e is IOException or ArgumentException or NotSupportedException) { return false; }
        }
        var mine = packs.Where(p => Mine(p.Folder)).Select(p => p.Folder).ToList();
        if (OneFolder && !onOne && mine.Count > 1)
            throw new EspalierError($"The kit {Name} has a pack for each platform it was used on:\n" + string.Join("\n", mine.Select(m => $"  {m} ({PlatformOf(m)})")) +
                                    "\nSay which platform this application is built on: --platform <its folder>");
        if (mine.Count > 0) return mine[0];
        string beside = packs.Select(p => Path.GetDirectoryName(p.Folder)).OfType<string>().FirstOrDefault() ?? Path.Combine(Beside(root), "packs");
        string name = Slug(Name) + (onOne && Slug(Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(platform!)))) is { Length: > 0 } on ? "-" + on : "");
        string at = Path.Combine(beside, name.Length > 0 ? name : "kit");
        if (Mine(at)) return at;
        // Not in a folder that holds something else: another kit's pack of the same name, or what is no pack at all.
        return Directory.Exists(at) && Directory.EnumerateFileSystemEntries(at).Any() ? at + "-kit" : at;
    }

    // ---------- starting a pack ----------

    /// <summary>The repositories a pack's text names, each with the address its notes give in brackets after its name, or an empty one.</summary>
    public static List<(string Name, string From)> Repositories(List<string> text) =>
        Listed(T.Get(text, "REPOSITORIES")).Select(n => (n, text.Select(l => Regex.Match(l, @"^\s*-\s*`?" + Regex.Escape(n) + @"`?\s*\((https?://[^\s)]+)\)"))
            .Where(m => m.Success).Select(m => m.Groups[1].Value).FirstOrDefault() ?? "")).ToList();

    /// <summary>
    /// Starts a pack from the kit's pack.md, with the pack's name, the kit's folder, the platform's folder and the
    /// maintainer filled in. Every repository it names has to be there to be read: a survey of half a platform would
    /// be built on. So one that is missing stops it, with what to type, and nothing is made.
    /// </summary>
    /// <param name="platform">The platform's folder. For several repositories it is the folder they are in, and without it the one Espalier's own folder is in.</param>
    public string Start(string root, string pack, string owner, string? platform)
    {
        string from = Path.Combine(Folder, "pack.md");
        if (!File.Exists(from)) throw new EspalierError($"The kit at {Folder} has no pack.md, which a pack is started from.");
        var text = T.Read(from);
        var named = Repositories(text);
        if (named.Count == 0 && platform is not { Length: > 0 })
            throw new EspalierError($"The kit {Name} is for a platform in one folder. Say where it is on this computer: --platform <its folder>");
        string at = Path.GetFullPath(platform is { Length: > 0 } ? platform : Beside(root));
        if (!Directory.Exists(at)) throw new EspalierError($"There is no folder {at}. The platform is what the application is built on, and it has to be on this computer to be read.");
        var missing = named.Where(r => !Directory.Exists(Path.Combine(at, r.Name))).ToList();
        if (missing.Count > 0)
            throw new EspalierError(
                $"The kit {Name} builds on {named.Count} repositories, which are read from one folder. In {at}, {(missing.Count == 1 ? "this one is" : "these are")} missing:\n" +
                string.Join("\n", missing.Select(r => r.From.Length > 0 ? $"  git clone {r.From} \"{Path.Combine(at, r.Name)}\"" : $"  {r.Name}")) +
                "\nClone what is missing and set the application up again. Where they are in another folder, say so: --platform <that folder>");
        int after = -1;
        foreach (var (label, value) in new[] { ("PACK", Path.GetFileName(pack)), ("KIT", Folder.Replace('\\', '/')), ("PLATFORM", at.Replace('\\', '/')), ("MAINTAINER", owner) })
        {
            int i = text.FindIndex(l => l.StartsWith(label + ":", StringComparison.Ordinal));
            if (i >= 0) text[i] = $"{label}: {value}"; else text.Insert(i = after + 1, $"{label}: {value}");
            after = i;
        }
        T.Write(Path.Combine(pack, "pack.md"), text);
        return $"Started a pack at {Path.Combine(pack, "pack.md")}, from the kit {Name} at {Folder}. The first run reads {(named.Count > 0 ? $"the repositories in {at}" : at)} into it.\n";
    }

    // ---------- what it needs ----------

    /// <summary>Looks for each program the kits need, all at once. No model is called, and nothing is installed.</summary>
    public static async Task<List<Stands>> Look(Machine machine, IEnumerable<Kit> kits)
    {
        async Task<Stands> One(Kit k, Need n)
        {
            var words = Persistent.Split(n.Check);
            string exe = words.Count > 0 ? Callers.Named(words[0]) : "";
            if (!File.Exists(exe)) return new Stands(k, n, false);
            var (code, said) = await Computer.Asks(machine, exe, words.Skip(1).ToArray());
            return new Stands(k, n, code == null ? null : code == 0 && (n.Says.Length == 0 || said.Contains(n.Says, StringComparison.OrdinalIgnoreCase)));
        }
        return (await Task.WhenAll(kits.SelectMany(k => k.Needs.Select(n => One(k, n))))).ToList();
    }

    /// <summary>What to say of the needs that were not found, one line each. Empty where all are there.</summary>
    public static List<string> Lacks(IEnumerable<Stands> stand) =>
        stand.Where(s => s.Here != true).Select(s =>
            $"{(s.Need.Must ? "Needed" : "Better with")}, and {(s.Here == null ? "not answered for" : "not found")} here: {s.Need.What} (looked for with: {s.Need.Check}).{(s.Need.Otherwise.Length > 0 ? " " + s.Need.Otherwise : "")}").ToList();
}
