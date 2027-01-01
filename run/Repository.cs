using System.Collections.Concurrent;
using System.Diagnostics;

namespace Espalier;

/// <summary>
/// The repository an application is kept in, which Espalier looks after. A piece is committed when its chosen code is
/// put in its src folder, so that the history reads piece by piece and git has every version that was ever built on.
/// A build of the whole application that is kept is a commit of its own, with a tag. What is committed is sent to
/// where the repository came from, on the application's own branch and never on the default one, and a kept build is
/// offered as a pull request. A role never does any of this: several work in one folder at a time (rule 156).
/// </summary>
static partial class Repository
{
    /// <summary>Applications with a piece in src that no commit holds yet, as far as is known. A new one is looked at once.</summary>
    static readonly ConcurrentDictionary<string, bool> Owed = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Applications whose repository would not take a commit, and when. It is not asked again at every pass.</summary>
    static readonly ConcurrentDictionary<string, DateTime> Refused = new(StringComparer.OrdinalIgnoreCase);
    static readonly TimeSpan AskAgainAfter = TimeSpan.FromMinutes(5);

    /// <summary>The top folder of the repository the application is in, or null where it is in none.</summary>
    public static string? Top(App a) =>
        Flow.InGit(a.Home) && a.GitIn(a.Home, "rev-parse", "--show-toplevel")?.Trim() is { Length: > 0 } top ? top : null;

    /// <summary>
    /// Runs a program to its end, with nobody there to type anything: what would ask for a password says no. What it
    /// printed and the code it ended with, or null where it is not there or took too long.
    /// </summary>
    public static (int Code, string Out, string Err)? Run(string exe, string folder, TimeSpan limit, params string[] args) => Run(exe, folder, limit, null, args);

    /// <param name="with">Variables the program is started with, besides those it would have.</param>
    public static (int Code, string Out, string Err)? Run(string exe, string folder, TimeSpan limit, IEnumerable<(string Name, string Value)>? with, string[] args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            foreach (string x in args) psi.ArgumentList.Add(x);
            foreach (var (k, v) in new[] { ("GIT_TERMINAL_PROMPT", "0"), ("GCM_INTERACTIVE", "never"), ("GH_PROMPT_DISABLED", "1"), ("GH_NO_UPDATE_NOTIFIER", "1") }.Concat(with ?? Array.Empty<(string, string)>()))
                psi.Environment[k] = v;
            using var p = Process.Start(psi);
            if (p == null) return null;
            p.StandardInput.Close();
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(limit)) { try { p.Kill(true); } catch (InvalidOperationException) { } return null; }
            return (p.ExitCode, stdout.Wait(5000) ? stdout.Result : "", stderr.Wait(5000) ? stderr.Result : "");
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    /// <summary>The file in the code folder that keeps what a build writes out of git. Written once, and then the person's to change.</summary>
    static string Ignore(App a, List<string> leave)
    {
        string ignore = Path.Combine(a.Code, ".gitignore");
        if (!File.Exists(ignore))
            T.Write(ignore, new[] { "# Written by Espalier: what a build writes, as the pack's BUILD OUTPUT line names it, and what the examiner and the comparer write to try the code." }
                .Concat(leave.Select(x => x + "/")).Concat(new[] { "examine/", "compare/" }));
        return ignore;
    }

    /// <summary>
    /// Commits the state with some of the code, and what Espalier keeps beside them. Only those go in: in a project
    /// the person had already, they may have staged work of their own (rule 175). The commit, or null where git
    /// would not make one. Where nothing differs from the last commit, that one is it. The caller holds the lock.
    /// </summary>
    /// <param name="code">The folders of code to take in as they are now.</param>
    /// <param name="all">Every file of the code folder that git has already is taken in as it is now, as for a build of the whole.</param>
    /// <param name="changed">Whether a commit was made.</param>
    static string? Commit(App a, string top, string message, IEnumerable<string> code, bool all, out bool changed)
    {
        changed = false;
        if (a.BuildOutput() is not { } leave) return null;
        var beside = Beside(a, top);
        var paths = new List<string> { a.Rel(""), Ignore(a, leave) };
        paths.AddRange(code);
        paths.AddRange(beside);
        string? Git(params string[] args) => App.Git(a.Machine, top, TimeSpan.FromMinutes(30), args);
        // The first commit holds the record of every call so far, which can be thousands of files. git writes each new file
        // by itself, and that took a tenth of a second each on the machine it was tried on. Taken in as they are, they are
        // written as one pack, in a second or two. Files git has already are left to the usual way, line endings and all.
        if ((Git("ls-files", "-o", "--exclude-standard", "--", a.Rel("")) ?? "").Split('\n').Length > 200)
            Git("-c", "core.bigFileThreshold=1", "-c", "core.autocrlf=false", "add", "--", a.Rel(""));
        if (Git(new[] { "add", "-A", "--" }.Concat(paths).ToArray()) == null) return null;
        var only = all ? new List<string> { a.Rel(""), a.Code } : paths.Take(2).Concat(code).ToList();
        if (all && Git("add", "-u", "--", a.Code) == null) return null;
        only.AddRange(beside);
        if (a.GitIn(top, new[] { "diff", "--cached", "--quiet", "--" }.Concat(only).ToArray()) == null)
        {
            if (Git(new[] { "commit", "-q", "-m", message, "--" }.Concat(only).ToArray()) == null) return null;
            changed = true;
        }
        return a.GitIn(top, "rev-parse", "HEAD")?.Trim() is { Length: > 0 } sha ? sha : null;
    }

    /// <summary>
    /// A build of the whole application that was kept or accepted is committed, where the application's folder is in
    /// git: its state, and the src folder of each piece without what a build writes. Its record names the commit, and
    /// a tag names the build, so that it can be found and taken out again whatever is built after it.
    /// </summary>
    public static void KeptBuild(App a)
    {
        if (Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root || a.Code.Length == 0 || a.BuildOutput() == null) return;
        string name = kept.Version.Split('/')[^1];
        if (T.Get(T.Read(root.VersionFile(name)), Node.Commit) != null || Waits(a) || Top(a) is not { } top) return;
        Readme(a, top, kept.Version, name);
        var code = a.Nodes().Where(x => !x.IsAlt && Directory.Exists(x.SrcDir)).Select(x => x.SrcDir);
        if (Commit(a, top, $"{kept.Version}: {T.OneLine(kept.Why)}", code, true, out _) is not { } sha) { Refused[a.Home] = DateTime.UtcNow; return; }
        var record = T.Read(root.VersionFile(name));
        T.Set(record, Node.Commit, sha);
        root.WriteVersion(name, record);
        string tag = TagOf(name);
        bool tagged = a.GitIn(top, "tag", "-a", tag, "-m", $"{kept.Version}: {T.OneLine(kept.Why)}", sha) != null;
        a.Ledger("espalier", "-", kept.Version, "", 0, $"committed: {sha[..Math.Min(12, sha.Length)]}{(tagged ? $", with the tag {tag}" : "")}");
        Owe(a);
    }

    /// <summary>
    /// The first commit of a repository Espalier started: an empty one, on the default branch. The work goes on a
    /// branch of its own from there, so there is something for it to be merged into, here and on a host.
    /// </summary>
    public static void Start(App a)
    {
        if (a.GitIn(a.Home, "rev-parse", "--verify", "--quiet", "HEAD") == null)
            a.GitIn(a.Home, "commit", "-q", "--allow-empty", "-m", $"The start of {a.Name}");
    }

    /// <summary>The tag of a kept build: build-3 for v3. One of that name that is there already is left, and the build has none.</summary>
    public static string TagOf(string version) => $"build-{Node.VersionNumber(version)}";

    static bool Waits(App a) => Refused.TryGetValue(a.Home, out var at) && DateTime.UtcNow - at < AskAgainAfter;

    /// <summary>The version whose code is in a piece's src folder, with the piece or the other spec of it that it is a version of.</summary>
    static (Node Of, string Name)? InSrc(List<Node> nodes, Node n)
    {
        if (T.Get(n.L, Node.InSrc) is not { Length: > 0 } held || !Directory.Exists(n.SrcDir)) return null;
        var of = nodes.FirstOrDefault(x => x.IsAlt && x.ParentKey == n.Key && held.StartsWith(x.Piece + "/", StringComparison.Ordinal)) ?? n;
        return (of, held.Split('/')[^1]);
    }

    /// <summary>A piece was just put in its src folder: the next pass commits it.</summary>
    public static void Chosen(App a) => Owed[a.Home] = true;

    /// <summary>
    /// Each piece whose chosen code is in its src folder, and is in no commit yet, is committed: the state and the
    /// src folders of those pieces. Usually that is one piece, and the commit is named after it and says what its
    /// builder ran. A piece that is being written in place just now waits, since its folder holds half a change. The
    /// application itself is committed when a build of it is kept, and not here. The caller holds the lock.
    /// </summary>
    public static void Pieces(App a)
    {
        if (Owed.TryGetValue(a.Home, out bool owed) && !owed) return;
        if (a.Code.Length == 0 || a.BuildOutput() == null || Waits(a) || Top(a) is not { } top) return;
        var nodes = a.Nodes();
        var written = a.Calls().Where(Scheduler.RunningNow).Where(c => c.Role == "builder").Select(c => c.Target).ToHashSet();
        var todo = new List<(Node N, Node Of, string Name, List<string> Record)>();
        bool later = false;
        foreach (var n in nodes.Where(x => !x.IsAlt && x.Key != "tree"))
        {
            if (InSrc(nodes, n) is not { } held) continue;
            var record = T.Read(held.Of.VersionFile(held.Name));
            if (record.Count == 0 || T.Get(record, Node.Commit) != null) continue;
            if (written.Contains(n.Key)) { later = true; continue; }
            todo.Add((n, held.Of, held.Name, record));
        }
        Owed[a.Home] = later;
        if (todo.Count == 0) return;
        if (Commit(a, top, Says(todo.Select(t => ($"{t.Of.Piece}/{t.Name}", t.Record)).ToList()), todo.Select(t => t.N.SrcDir), false, out bool changed) is not { } sha)
        {
            Refused[a.Home] = DateTime.UtcNow;
            Owed[a.Home] = true;
            return;
        }
        foreach (var t in todo)
        {
            var record = T.Read(t.Of.VersionFile(t.Name));
            T.Set(record, Node.Commit, sha);
            t.Of.WriteVersion(t.Name, record);
        }
        if (changed) Owe(a);
    }

    /// <summary>What a commit of pieces says: the version and what its builder ran, and under that who built it and what a caller sees.</summary>
    static string Says(List<(string Version, List<string> Record)> pieces)
    {
        static string Short(string s, int most) => s.Length <= most ? s : s[..(most - 3)].TrimEnd() + "...";
        string Ran(List<string> r) => T.OneLine(T.Get(r, "RAN") ?? "").TrimEnd('.');
        string first = pieces.Count == 1
            ? pieces[0].Version + (Ran(pieces[0].Record) is { Length: > 0 } ran ? ": " + ran : ": chosen")
            : $"{pieces.Count} pieces chosen: {string.Join(", ", pieces.Select(p => p.Version))}";
        var body = pieces.SelectMany(p => new[] { "", p.Version }.Concat(new[] { "BUILT BY", "RAN", Node.CallersSee }
            .Where(l => T.Get(p.Record, l) is { Length: > 0 }).Select(l => $"{l}: {T.OneLine(T.Get(p.Record, l))}")));
        return Short(first, 100) + "\n" + string.Join("\n", body);
    }
}
