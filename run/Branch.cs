using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// The branch an application is built on. Its files are never written on the default branch of its repository: a
/// person merges into that one, and many keep anything else from writing there. The person has nothing to do for it,
/// and nothing goes wrong when they forget: before a call is started, the work goes on a branch of its own.
///
/// It is a branch in the same folder, and not a worktree. Most of the state is not committed until a build is kept, so
/// a new worktree would be without it, and folders are recorded with their whole paths. Nothing in the folder changes
/// when the branch is made.
/// </summary>
static class Branch
{
    public const string Name = "espalier";
    /// <summary>The line of app.md that names the branch to build on. It may be the default branch, and then the work stays there.</summary>
    public const string Label = "BRANCH";

    /// <summary>Applications whose repository would not make a branch, and when it was last asked.</summary>
    static readonly ConcurrentDictionary<string, DateTime> Refused = new(StringComparer.OrdinalIgnoreCase);
    static readonly TimeSpan AskAgainAfter = TimeSpan.FromMinutes(5);

    /// <summary>The git folder of the repository a folder is in, and the one its worktrees share. Null where it is in none.</summary>
    static (string Own, string Shared)? GitFolder(string folder)
    {
        for (var d = new DirectoryInfo(folder); d != null; d = d.Parent)
        {
            string at = Path.Combine(d.FullName, ".git");
            if (Directory.Exists(at)) return (at, at);
            if (!File.Exists(at)) continue;
            // A linked worktree has a file there, which says where its own part is.
            var to = Regex.Match(T.ReadText(at), @"^gitdir:\s*(.+?)\s*$", RegexOptions.Multiline);
            if (!to.Success) return null;
            string own = Path.GetFullPath(Path.Combine(d.FullName, to.Groups[1].Value)), shared = Path.Combine(own, "commondir");
            return (own, File.Exists(shared) ? Path.GetFullPath(Path.Combine(own, T.ReadText(shared).Trim())) : own);
        }
        return null;
    }

    static string? PointsTo(string file, string under) =>
        File.Exists(file) && Regex.Match(T.ReadText(file), @"^ref:\s*" + Regex.Escape(under) + @"(\S+)") is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>
    /// The branch that is checked out where a folder is, or null where it is in no repository or no branch is checked
    /// out. It is read from git's own files: this is asked before every call, and starting git takes longer.
    /// </summary>
    public static string? Current(string folder)
    {
        try { return GitFolder(folder) is { } git ? PointsTo(Path.Combine(git.Own, "HEAD"), "refs/heads/") : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    /// <summary>The default branch: main or master, or the one the repository it was cloned from has.</summary>
    public static bool IsDefault(string folder, string branch)
    {
        if (branch is "main" or "master") return true;
        try { return GitFolder(folder) is { } git && PointsTo(Path.Combine(git.Shared, "refs", "remotes", "origin", "HEAD"), "refs/remotes/origin/") == branch; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    /// <summary>The branch app.md names, or "".</summary>
    public static string Named(App a) => (T.Get(T.Read(a.Rel("app.md")), Label) ?? "").Trim();

    /// <summary>
    /// Puts the work on a branch of its own where the default branch is checked out. Any other branch is one a person
    /// chose, and is left. Returns what to say of it, or null where nothing was done. The caller holds the lock.
    /// </summary>
    public static string? Ensure(App a)
    {
        if (Current(a.Home) is not { } on || !IsDefault(a.Home, on)) return null;
        string file = a.Rel("app.md"), named = Named(a);
        if (named == on) return null;
        bool again = Refused.TryGetValue(a.Home, out var at);
        if (again && DateTime.UtcNow - at < AskAgainAfter) return null;

        bool Git(params string[] args) => a.GitIn(a.Home, args) != null;
        bool There(string b) => Git("rev-parse", "--verify", "--quiet", "refs/heads/" + b);
        string wanted = named.Length > 0 ? named : Name, took = "", said = "";
        if (named.Length > 0 && There(named))
        {
            // Everything on it was merged since, so it goes on from here.
            if (Git("merge-base", "--is-ancestor", "refs/heads/" + named, "HEAD")) { if (Git("checkout", "-q", "-B", named)) took = named; }
            else if (Ahead(a, named))
            {
                // It holds work on the application that is not here, so it is gone back to. That changes files a call may be reading.
                if (a.Calls().Any(Scheduler.RunningNow)) return null;
                if (Git("checkout", "-q", named)) { took = named; said = $"The work went back to its own branch, {named}, which is ahead of {on}."; }
            }
        }
        // A branch of that name that is not this application's is left alone, and a number is added.
        for (int n = 1; n < 10 && took.Length == 0; n++)
        {
            string b = n == 1 ? wanted : $"{wanted}-{n}";
            if (!There(b) && Git("checkout", "-q", "-b", b)) took = b;
        }
        if (took.Length == 0)
        {
            Refused[a.Home] = DateTime.UtcNow;
            return again ? null : $"git would not make a branch for the work, so it goes on on {on}. Where a rule on this machine keeps {on} from being written to, make a branch by hand: git switch -c {Name}";
        }
        Refused.TryRemove(a.Home, out _);
        var app = T.Read(file);
        if (Named(a) != took) { T.Set(app, Label, took); T.Write(file, app); }
        if (said.Length == 0) said = $"The work now goes on a branch of its own, {took}. Nothing more is written on {on}: merge {took} into it when you like.";
        a.Ledger("espalier", "-", "app", "app.md", 0, said);
        // What was refused on the default branch may well work here.
        if (a.Calls().Count > 0) Tries.StartOver(a, $"the work went from {on} to {took}");
        return said;
    }

    /// <summary>The state was committed on this branch since it left the one checked out, and not on that one since.</summary>
    static bool Ahead(App a, string branch) =>
        a.GitIn(a.Home, "merge-base", "refs/heads/" + branch, "HEAD")?.Trim() is { Length: > 0 } from
        && a.GitIn(a.Home, "diff", "--quiet", from, "HEAD", "--", a.Dir) != null
        && a.GitIn(a.Home, "diff", "--quiet", from, "refs/heads/" + branch, "--", a.Dir) == null;

    /// <summary>
    /// An application's folder with the default branch checked out may be without the application: once its work has been
    /// committed on its own branch, going to the default one takes its files out of the folder. Goes back to that branch,
    /// so that the application is there again, and says so. Null where there is nothing of the kind.
    /// </summary>
    public static string? GoBack(string root, string home)
    {
        if (!Directory.Exists(home) || File.Exists(Path.Combine(home, App.StateFolder, "app.md"))) return null;
        if (Current(home) is not { } on || !IsDefault(home, on)) return null;
        var machine = new Machine(root);
        string? Git(params string[] args) => App.Git(machine, home, args);
        if (Git("rev-parse", "--show-prefix")?.Trim() is not { } inside) return null;
        foreach (string b in (Git("for-each-ref", "--sort=-committerdate", "--format=%(refname:short)", $"refs/heads/{Name}", $"refs/heads/{Name}-*") ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            if (Git("cat-file", "-e", $"refs/heads/{b}:{inside}{App.StateFolder}/app.md") == null) continue;
            if (Git("checkout", "-q", b) != null) return $"The application here is kept on the branch {b}, and {on} was checked out. {b} is checked out again.";
            throw new EspalierError($"The application here is kept on the branch {b}, and {on} is checked out. git would not go to {b}, most likely because files changed here would be written over. Commit or set those aside, then: git switch {b}");
        }
        return null;
    }
}

/// <summary>
/// From when tries are counted. A call that came to nothing twice is not started again by itself. When a person asks for
/// all of it to be tried again, or what stood in the way is gone, the tries made before that are not counted.
/// </summary>
static class Tries
{
    public const string File = "tries.md";
    const string From = "COUNTED FROM", After = "AFTER CALL";

    /// <summary>The number a call's folder begins with, or 0.</summary>
    public static int Number(string folder) => int.TryParse(folder.Split('-')[0], out int n) ? n : 0;

    /// <summary>
    /// Calls up to this one, begun by this time, are not counted. Null where all are. The time by itself is not enough:
    /// it is in whole seconds, and a call that comes to nothing at once was not counted in the same second, so it was
    /// started over and over until the second was past.
    /// </summary>
    public static (int Call, DateTimeOffset At)? Since(App a)
    {
        var l = T.Read(a.Rel(File));
        return int.TryParse(T.Get(l, After), out int call) && DateTimeOffset.TryParse(T.Get(l, From), out var at) ? (call, at) : null;
    }

    /// <summary>The caller holds the lock.</summary>
    public static void StartOver(App a, string because) =>
        T.Write(a.Rel(File), new[] { $"{From}: {T.Now()}", $"{After}: {a.Calls().Select(c => Number(c.Folder)).DefaultIfEmpty(0).Max():0000}", $"BECAUSE: {T.OneLine(because)}", "", "Written by Espalier. A call that came to nothing twice is not started again by itself. Tries up to the call named here are not counted." });
}
