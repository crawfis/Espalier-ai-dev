using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>Someone who is let in from elsewhere: their name, the key their link ends in, when it was made, and when they last came in by it.</summary>
sealed record LetIn(string Name, string Key, string Made, string Came);

/// <summary>
/// Who may come to an application's page from somewhere other than this computer. Each person has a link of their own,
/// and the link says who they are. What they may then do follows from the seats they hold in roles.md: nothing here
/// gives anyone a seat. A link is a key, and the application's folder goes into git, so the list is kept on this
/// computer, outside the application and outside Espalier's folder, one file for each application.
/// </summary>
static class People
{
    /// <summary>Where the lists are kept. The self-check keeps its own, and ESPALIER_PEOPLE names another.</summary>
    public static string Folder = Environment.GetEnvironmentVariable("ESPALIER_PEOPLE") is { Length: > 0 } named ? named
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Espalier", "people");

    const string Person = "PERSON", Reached = "REACHED AT", Build = "BUILD AT", Began = "HISTORY BEGINS";
    static readonly object Gate = new();
    static readonly Regex KeyShape = new(@"^[0-9a-f]{32}$");
    /// <summary>A name as it can be typed for someone who holds no seat: letters, digits, spaces and a few marks.</summary>
    static readonly Regex NameShape = new(@"^[\p{L}\p{N}][\p{L}\p{N} .'_-]{0,39}$");

    /// <summary>The file of one application: named for its folder, with a few characters worked out from the whole path.</summary>
    public static string FileOf(App a)
    {
        uint h = 2166136261;
        foreach (char c in Path.GetFullPath(a.Home).ToLowerInvariant()) h = (h ^ c) * 16777619;
        return Path.Combine(Folder, $"{Regex.Replace(Path.GetFileName(a.Home), @"[^\w.-]", "_")}-{h:x8}.md");
    }

    /// <summary>
    /// How this application's own history begins: a mark of the first line of what it recorded. "" where nothing is
    /// recorded yet, and null where that cannot be read just now.
    /// </summary>
    static string? Beginning(App a)
    {
        try
        {
            string file = a.Rel("ledger.md");
            if (!File.Exists(file)) return "";
            using var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var read = new StreamReader(f);
            string first = T.OneLine(read.ReadLine() ?? "");
            // A mark of the line is kept, and not the line.
            return first.Length == 0 ? "" : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(first)))[..16].ToLowerInvariant();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>
    /// The list as it stands for this application. The list goes by the application's folder. Where another application
    /// is made in that folder later, its history begins otherwise, and the links made for the one before are not links
    /// to it: the list is then read as empty.
    /// </summary>
    static List<string> Lines(App a)
    {
        lock (Gate)
        {
            var lines = T.Read(FileOf(a));
            return T.Get(lines, Began) is { Length: > 0 } began && Beginning(a) is { } now && now != began ? new List<string>() : lines;
        }
    }

    /// <summary>One change to the list at a time, also where two pages are open on the same application.</summary>
    static IDisposable Changing(App a) => App.LockFile(FileOf(a) + ".lock");

    static void Write(App a, List<string> lines)
    {
        if (T.Get(lines, "APPLICATION") == null) lines.Insert(0, $"APPLICATION: {a.Home}");
        if (T.Get(lines, Began) is not { Length: > 0 } && Beginning(a) is { Length: > 0 } began) T.Set(lines, Began, began);
        // Written beside it first and then put in its place, so that a write that is cut off leaves the list as it was.
        string file = FileOf(a), fresh = file + ".new";
        T.Write(fresh, lines);
        // It holds keys, so only the person whose computer this is can read it.
        if (!OperatingSystem.IsWindows())
            try { File.SetUnixFileMode(fresh, UnixFileMode.UserRead | UnixFileMode.UserWrite); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        File.Move(fresh, file, true);
    }

    static LetIn? Read(string line)
    {
        var p = line.Split('|').Select(x => x.Trim()).ToArray();
        return p.Length >= 2 && p[0].Length > 0 && KeyShape.IsMatch(p[1]) ? new LetIn(p[0], p[1], p.Length > 2 ? p[2] : "", p.Length > 3 ? p[3] : "") : null;
    }

    static string Line(LetIn x) => $"{x.Name} | {x.Key} | {x.Made} | {x.Came}";

    public static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Everyone who has a link now.</summary>
    public static List<LetIn> All(App a) => T.All(Lines(a), Person).Select(Read).Where(x => x != null).Select(x => x!).ToList();

    /// <summary>Whose link ends in this key, or nobody's. Every key is compared in full, so that how long it takes says nothing of them.</summary>
    public static LetIn? ByKey(App a, string key)
    {
        if (!KeyShape.IsMatch(key)) return null;
        var given = Encoding.ASCII.GetBytes(key);
        LetIn? found = null;
        foreach (var x in All(a))
            if (CryptographicOperations.FixedTimeEquals(given, Encoding.ASCII.GetBytes(x.Key))) found = x;
        return found;
    }

    /// <summary>
    /// The name a link is made for. Someone who holds a seat is named as roles.md names them. Anyone else is a name the
    /// owner types, which may not be one that is read as a model, a seat or the stand-in.
    /// </summary>
    public static string Named(App a, string typed)
    {
        string name = T.OneLine(typed).Trim();
        if (name.Length == 0) throw new EspalierError("Say who the link is for.");
        if (Holders(a).FirstOrDefault(h => Same(h, name)) is { } seated)
            return seated.Contains('|') ? throw new EspalierError($"A link cannot be made for a name with | in it. Change it in roles.md first: {seated}") : seated;
        if (!NameShape.IsMatch(name)) throw new EspalierError("A name here is up to 40 letters, digits and spaces, and may have . ' _ and - in it.");
        // What was decided without a person is recorded as by the method, and is told by how that begins.
        if (name.StartsWith("method", StringComparison.OrdinalIgnoreCase)) throw new EspalierError("A name that begins with \"method\" is read as Espalier's own in the records, so it cannot be a person's here.");
        if (a.Machine.Models.ContainsKey(name) || StandInWork.IsStandIn(name) || a.Seats.Any(l => l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)) || Same(name, "owner") || Same(name, "Espalier"))
            throw new EspalierError($"{name} is the name of a model or of a seat here, so it cannot be a person's.");
        return name;
    }

    /// <summary>The people roles.md names, each once, as it writes them.</summary>
    public static List<string> Holders(App a) =>
        Ask.Holders(a).Select(h => h.Holder).Where(h => !a.Machine.Models.ContainsKey(h)).GroupBy(h => h, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();

    /// <summary>The seats a person is named for in roles.md.</summary>
    public static List<string> SeatsOf(App a, string name) => Ask.Holders(a).Where(h => Same(h.Holder, name)).Select(h => h.Seat).Distinct().ToList();

    /// <summary>Makes a link for a person, in place of the one they had. The old one stops working.</summary>
    public static LetIn Let(App a, string typed)
    {
        string name = Named(a, typed);
        var made = new LetIn(name, Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(), T.Now(), "");
        lock (Gate)
            using (Changing(a))
            {
                var lines = Lines(a);
                lines.RemoveAll(l => T.Get(new[] { l }, Person) is { } x && Read(x) is { } was && Same(was.Name, name));
                T.Add(lines, Person, Line(made));
                Write(a, lines);
            }
        return made;
    }

    /// <summary>Takes a person's link back. False where they had none.</summary>
    public static bool TakeBack(App a, string name)
    {
        lock (Gate)
            using (Changing(a))
            {
                var lines = Lines(a);
                int gone = lines.RemoveAll(l => T.Get(new[] { l }, Person) is { } x && Read(x) is { } was && Same(was.Name, name));
                if (gone > 0) Write(a, lines);
                return gone > 0;
            }
    }

    /// <summary>Notes that a person came in by their link just now.</summary>
    public static void Came(App a, LetIn who)
    {
        lock (Gate)
            using (Changing(a))
            {
                var lines = Lines(a);
                int i = lines.FindIndex(l => T.Get(new[] { l }, Person) is { } x && Read(x) is { } was && was.Key == who.Key);
                if (i < 0) return;
                lines[i] = $"{Person}: {Line(who with { Came = T.Now() })}";
                Write(a, lines);
            }
    }

    /// <summary>Where the page is reached from elsewhere, as its owner wrote it down, or "" where they have not.</summary>
    public static string ReachedAt(App a) => T.Get(Lines(a), Reached) ?? "";

    /// <summary>Where a build that was started is reached from elsewhere, or "".</summary>
    public static string BuildAt(App a) => T.Get(Lines(a), Build) ?? "";

    /// <summary>An address as a browser takes it, with nothing after the name and the port. "" stays "".</summary>
    static string Address(string typed, string what)
    {
        string s = typed.Trim().TrimEnd('/');
        if (s.Length == 0) return "";
        return Regex.IsMatch(s, @"^https?://[A-Za-z0-9.-]+(:\d{1,5})?$") ? s
            : throw new EspalierError($"Give {what} as it is typed in a browser, with nothing after the name: https://my-computer.example.net");
    }

    /// <summary>Keeps where the page, and a build that was started, are reached from elsewhere.</summary>
    public static void SetAddresses(App a, string reached, string build)
    {
        reached = Address(reached, "the address of this page");
        build = Address(build, "the address of the running build");
        lock (Gate)
            using (Changing(a))
            {
                var lines = Lines(a);
                T.Remove(lines, Reached);
                T.Remove(lines, Build);
                if (reached.Length > 0) T.Set(lines, Reached, reached);
                if (build.Length > 0) T.Set(lines, Build, build);
                Write(a, lines);
            }
    }
}
