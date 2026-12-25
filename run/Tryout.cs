using System.Diagnostics;
using System.Formats.Tar;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>A build the page started for a person to try: which version, what was started, and whether its window is still there.</summary>
sealed record Started(string Version, string What, DateTimeOffset At, Func<bool> There);

/// <summary>How a build is built, started and checked, as command lines run in its folder, and the address it opens at. From says who gave them.</summary>
sealed record Commands(string Build, string Start, string Test, string Opens, string From)
{
    public bool Any => Build.Length + Start.Length + Test.Length > 0;
}

/// <summary>
/// Trying a build of the whole application by hand. Its code is put in a folder of its own, so that the pieces can be
/// built again meanwhile, and the commands its builder gave are run there in a window the person sees.
/// </summary>
static class Tryout
{
    public const string Build = "TO BUILD", Start = "TO START", Test = "TO TEST", Opens = "OPENS";
    /// <summary>The line of a version's record that says how one of the frame's walk-throughs went when a person tried it.</summary>
    public const string Tried = "OWNER TRIED";
    /// <summary>The file, among an application's, that holds the commands a person gave. They stand before a builder's.</summary>
    public const string OwnFile = "start.md";
    const string Mark = "espalier-try.txt";

    /// <summary>The builds there are to try, newest first: each one kept or accepted, and the one chosen now.</summary>
    public static List<(string Name, List<string> L)> Builds(App a)
    {
        if (a.FindNode("tree") is not { } root) return new();
        string now = root.Chosen?.Split('/')[^1] ?? "";
        return root.Versions().Where(v => v.Name == now || T.Get(v.L, Flow.Kept) != null || T.Get(v.L, Flow.Accepted) != null)
            .OrderByDescending(v => Node.VersionNumber(v.Name)).ToList();
    }

    /// <summary>Whether a build's code can still be had: it is in a commit, or it is the code that is there now.</summary>
    public static bool CanTake(App a, string name) =>
        a.FindNode("tree") is { } root && (T.Get(T.Read(root.VersionFile(name)), Node.Commit) is { Length: > 0 } || Directory.Exists(root.CodeOf(name)));

    /// <summary>A command as it is run: on one line, without the marks a model may put round code. Empty where the line says there is none.</summary>
    static string Clean(string? s)
    {
        string x = T.OneLine(s).Trim('`').Trim();
        return Regex.IsMatch(x, @"^(NONE|NOTHING|N/A)\b", RegexOptions.IgnoreCase) ? "" : x;
    }

    /// <summary>The commands for a build: what the person gave for this application, else what the version's builder said.</summary>
    public static Commands CommandsFor(App a, string name)
    {
        static Commands Of(List<string> l, string from) => new(Clean(T.Get(l, Build)), Clean(T.Get(l, Start)), Clean(T.Get(l, Test)), Address(Clean(T.Get(l, Opens))), from);
        var own = Of(T.Read(a.Rel(OwnFile)), "you");
        if (own.Any) return own;
        var said = a.FindNode("tree") is { } root ? Of(T.Read(root.VersionFile(name)), "its builder") : own;
        return said.Any ? said : said with { From = "" };
    }

    /// <summary>Only an address on this machine is opened. Anything else a record holds is left out.</summary>
    static string Address(string s) => Regex.IsMatch(s, @"^https?://(localhost|127\.0\.0\.1)(:\d+)?(/\S*)?$", RegexOptions.IgnoreCase) ? s : "";

    public static void SetCommands(App a, string build, string start, string test, string opens, string by)
    {
        if (opens.Trim().Length > 0 && Address(opens.Trim()).Length == 0) throw new EspalierError("The address has to be on this machine, such as http://localhost:5000. Nothing was recorded.");
        using (a.Lock())
        {
            var l = new List<string> { "> How this application is built, started and checked, as its owner gave it. Each is run in the build's folder." };
            foreach (var (label, value) in new[] { (Build, build), (Start, start), (Test, test), (Opens, opens) })
                if (T.OneLine(value).Length > 0) l.Add($"{label}: {T.OneLine(value)}");
            if (l.Count == 1) File.Delete(a.Rel(OwnFile)); else T.Write(a.Rel(OwnFile), l);
            a.Ledger("owner", by, "app", OwnFile, 0, l.Count == 1 ? "the builder's own commands are used again" : "said how the application is started");
        }
    }

    /// <summary>Where a build is put to be tried: beside the code folder, so that its code finds what lies outside it by the same paths.</summary>
    static string Folder(App a, string name) => Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(a.Code)) ?? a.Home, $"{Path.GetFileName(Path.TrimEndingDirectorySeparator(a.Code))}-try-{name}");

    /// <summary>
    /// Puts a build's code in its folder and gives back the folder its commands run in. A build that was committed is taken
    /// from its commit, just as it was kept. One that was not is copied from the code that is there now. A copy made
    /// before from the same code is used again, with what was built in it.
    /// </summary>
    public static string Take(App a, string name)
    {
        var root = a.FindNode("tree") ?? throw new EspalierError("Nothing is assembled yet, so there is nothing to try.");
        if (Builds(a).All(b => b.Name != name)) throw new EspalierError($"There is no build {name} to try.");
        string to = Folder(a, name), sha = T.Get(T.Read(root.VersionFile(name)), Node.Commit) ?? "";
        string code = root.CodeOf(name);
        // The code of a kept build is in src when it is committed, wherever it lies now.
        string rel = Path.GetRelativePath(a.Code, sha.Length > 0 ? root.SrcDir : code), work = Path.Combine(to, rel);
        string source = sha.Length > 0 ? sha : string.Join(" ", a.Nodes().Where(n => !n.IsAlt).Select(n => T.Get(n.L, Node.InSrc) ?? "").Prepend(name));
        if (T.ReadText(Path.Combine(to, Mark)).Trim() == source && Directory.Exists(work)) return work;
        foreach (string old in Directory.GetDirectories(Path.GetDirectoryName(to)!, Path.GetFileName(Folder(a, "")) + "*"))
        {
            // One with no file in it is what is left of a copy whose window was still open when it was removed.
            bool own = File.Exists(Path.Combine(old, Mark)) || !Directory.EnumerateFiles(old, "*", SearchOption.AllDirectories).Any();
            if (!own || Flow.DeleteTree(old)) continue;
            // The files are gone, its mark with them, and the folder a window is open in is not. Without its mark the next try would take it for someone else's.
            Own(old, "being removed");
            if (string.Equals(old, to, StringComparison.OrdinalIgnoreCase))
                throw new EspalierError($"The build's folder is in use: {to}. Close the window it was started in, and try again.");
        }
        if (Directory.Exists(to)) throw new EspalierError($"There is a folder {to} that Espalier did not make. Move it away, and try again.");
        Directory.CreateDirectory(to);
        if (sha.Length > 0)
        {
            string top = a.GitIn(a.Home, "rev-parse", "--show-toplevel")?.Trim() ?? "", tar = Path.Combine(to, "code.tar");
            string at = top.Length > 0 ? Path.GetRelativePath(top, a.Code).Replace('\\', '/') : "";
            if (top.Length == 0 || a.GitIn(top, "archive", "--format=tar", "-o", tar, at == "." ? sha : $"{sha}:{at}") == null || !File.Exists(tar))
            {
                Flow.DeleteTree(to);
                throw new EspalierError($"Git could not give the code of {name} from its commit {sha[..Math.Min(12, sha.Length)]}. Is that commit still in the repository at {a.Home}?");
            }
            TarFile.ExtractToDirectory(tar, to, true);
            File.Delete(tar);
        }
        else
        {
            if (!Directory.Exists(code)) { Flow.DeleteTree(to); throw new EspalierError($"The code of {name} is no longer there, and it was not committed, so it cannot be tried. A later build can be."); }
            var leave = a.BuildOutput() ?? new();
            var from = a.Nodes().Where(n => !n.IsAlt && n.Key != "tree" && Directory.Exists(n.SrcDir)).Select(n => n.SrcDir).Append(code);
            foreach (string src in from.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string dst = Path.Combine(to, Path.GetRelativePath(a.Code, src));
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                if (!Flow.CopyCode(src, dst, leave)) { Flow.DeleteTree(to); throw new EspalierError($"The code in {src} could not be copied: something is writing to it. Try again in a moment."); }
            }
        }
        if (!Directory.Exists(work)) { Flow.DeleteTree(to); throw new EspalierError($"The application's own code was not found in {name}."); }
        // Written last, since the commit holds the code folder's own .gitignore.
        Own(to, source);
        return work;
    }

    /// <summary>Marks a build's folder as made here, and from what. It is this machine's own, and git leaves it out.</summary>
    static void Own(string folder, string source)
    {
        File.WriteAllText(Path.Combine(folder, ".gitignore"), "*\n");
        File.WriteAllText(Path.Combine(folder, Mark), source + "\n");
    }

    /// <summary>
    /// Opens a build's window: its own console, in the build's folder, that shows what is run and stays open after it.
    /// Gives back a way to ask whether it is still there, or null where a window cannot be opened from here. The
    /// self-check puts its own here, so that no program is started.
    /// </summary>
    public static Func<string, string, Func<bool>?> Opener = (work, script) =>
    {
        if (!OperatingSystem.IsWindows()) return null;
        var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = true, WorkingDirectory = work };
        // From the folder the window starts in, since a whole path may hold what the command prompt reads as its own. The
        // folder is named, as ".\", because a program that starts this one can have told the command prompt not to look there.
        foreach (string s in new[] { "/k", ".\\" + script }) start.ArgumentList.Add(s);
        var p = Process.Start(start) ?? throw new EspalierError("The window could not be opened.");
        return () => !p.HasExited;
    };

    /// <summary>
    /// Starts a build for a person: first the command that builds it, then the one asked for. What is "start", "test" or
    /// "build". Returns the build that was started, or null with the line to type where no window can be opened.
    /// </summary>
    public static (Started? Going, string Type) Run(App a, string name, string what)
    {
        var c = CommandsFor(a, name);
        string line = what switch { "start" => c.Start, "test" => c.Test, _ => c.Build };
        if (line.Length == 0) throw new EspalierError("There is no command for that yet. Give one below.");
        string work = Take(a, name);
        var steps = (what is "start" or "test" && c.Build.Length > 0 ? new[] { c.Build, line } : new[] { line }).ToList();
        string title = $"{a.Name} {name}";
        // Both are written, so that a build can be started by hand from either kind of console as well.
        string bat = $"espalier-{what}.cmd", sh = $"espalier-{what}.sh";
        var b = new StringBuilder($"@echo off\r\nchcp 65001 >nul\r\ntitle {Regex.Replace(title, @"[&|<>^%""]", " ")}\r\ncd /d \"%~dp0\"\r\nset \"NoDefaultCurrentDirectoryInExePath=\"\r\n");
        for (int i = 0; i < steps.Count; i++)
            // In a call of its own, so that a command that is a script itself comes back here.
            b.Append($"echo.\r\necho ^> {Regex.Replace(steps[i], @"([&|<>^()])", "^$1")}\r\ncall {steps[i]}\r\n" +
                     (i < steps.Count - 1 ? "if errorlevel 1 (\r\n  echo.\r\n  echo That did not work, so nothing more was run.\r\n  exit /b 1\r\n)\r\n" : ""));
        b.Append("echo.\r\necho It has ended. Close this window when you are done with it.\r\n");
        File.WriteAllText(Path.Combine(work, bat), b.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(work, sh), "#!/usr/bin/env bash\ncd \"$(dirname \"$0\")\" || exit 1\nset -ev\n" + string.Join("\n", steps) + "\n", new UTF8Encoding(false));
        return Opener(work, bat) is { } there ? (new Started(name, what, DateTimeOffset.Now, there), "") : (null, $"bash \"{Path.Combine(work, sh)}\"");
    }

    // ---------- the walk-throughs ----------

    /// <summary>
    /// The frame's walk-throughs: what a person does with the application and what they see, by the number of each. They are
    /// the numbered sentences under a heading that calls them that.
    /// </summary>
    public static List<FrameSentence> Walks(App a)
    {
        var under = new HashSet<int>();
        int depth = 0;
        foreach (string l in T.Read(a.Rel("frame.md")))
            if (Regex.Match(l, @"^(#+)\s+(.*)$") is { Success: true } h)
            {
                if (Regex.IsMatch(h.Groups[2].Value, @"\bwalk-?\s?throughs?\b", RegexOptions.IgnoreCase)) depth = h.Groups[1].Length;
                else if (h.Groups[1].Length <= depth) depth = 0;
            }
            else if (depth > 0 && Regex.Match(l, @"^\s*(\d+)\.\s") is { Success: true } n) under.Add(int.Parse(n.Groups[1].Value));
        return a.FrameSentences().Where(s => under.Contains(s.Number)).ToList();
    }

    /// <summary>What people said of each walk-through on a build: by its number, for each person who tried it, whether it worked and the rest of the line.</summary>
    public static Dictionary<int, List<(bool Works, string Said)>> Said(List<string> version) =>
        T.All(version, Tried).Select(x => x.Split('|', 3)).Where(x => x.Length == 3 && int.TryParse(x[0].Trim(), out _))
            .GroupBy(x => int.Parse(x[0].Trim())).ToDictionary(g => g.Key, g => g.Select(x => (x[1].Trim() == "works", x[2].Trim())).ToList());

    /// <summary>
    /// Records how a walk-through went when a person tried it. One that did not work becomes an issue in their words, and
    /// is weighed like any other: nothing is decided here about the build.
    /// </summary>
    /// <param name="standing">Null for an owner. For anyone else, what they are here: see <see cref="Owner.NewIssue"/>.</param>
    public static string Record(App a, string name, int number, bool works, string words, string by, string? standing = null)
    {
        var root = a.FindNode("tree") ?? throw new EspalierError("Nothing is assembled yet.");
        if (Builds(a).All(b => b.Name != name)) throw new EspalierError($"There is no build {name}.");
        if (Walks(a).All(s => s.Number != number)) throw new EspalierError($"The frame has no walk-through {number} now.");
        if (!works && T.OneLine(words).Length == 0) throw new EspalierError("Say what happened instead, in your own words. It is what whoever mends it is given.");
        string issue = works ? "" : Owner.NewIssue(a, $"Walk-through {number} of the frame did not go as it says, on {root.Piece}/{name}: {T.OneLine(words)}", null, by, null, standing);
        // A version's record is given to roles. The words of someone who is not an owner are kept only on what they reported.
        string more = !works ? ", " + issue.Split(':')[0] : standing == null && T.OneLine(words).Length > 0 ? ": " + T.OneLine(words) : "";
        using (a.Lock())
        {
            var record = T.Read(root.VersionFile(name));
            // What the same person said of it before is replaced. What someone else said of it stays beside it.
            record.RemoveAll(l => Regex.IsMatch(l, $@"^{Tried}:\s*{number}\s*\|[^|]*\|\s*\S+ by {Regex.Escape(by)}(?=$|:|,)"));
            T.Add(record, Tried, $"{number} | {(works ? "works" : "does not")} | {T.Now()} by {by}{more}");
            root.WriteVersion(name, record);
            a.Ledger("owner", by, $"{root.Piece}/{name}", "", 0, $"tried walk-through {number}: {(works ? "it works" : "it does not, " + issue.Split(':')[0])}");
        }
        return works ? $"Recorded on {name}: walk-through {number} works." : issue;
    }
}
