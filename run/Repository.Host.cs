using System.Text.Json;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// What is asked of the host the repository is kept on, through the host's own tool, which machine.md names on its GH
/// line: a pull request for each kept build, whether it was merged, and a repository for an application that has none.
/// The tool is signed in by the person, once, and Espalier holds no password of theirs.
/// </summary>
static partial class Repository
{
    /// <summary>The line of a kept build's record that names the pull request it was offered in, and of a request to the platform whose change is in one.</summary>
    public const string RequestOn = "PULL REQUEST";

    /// <summary>Asks the host's tool, in the repository's top folder. Null where the tool is not on this computer. The self-check puts a scripted one here.</summary>
    public static Func<App, string, string[], (int Code, string Out, string Err)?> Tool = (a, top, args) =>
        Callers.Exe(a.Machine, "GH", "gh") is var exe && File.Exists(exe) ? Run(exe, top, TimeSpan.FromMinutes(2), args) ?? (-1, "", "it did not answer in time") : null;

    /// <summary>The branch a pull request is to be merged into: the default one of the repository it came from.</summary>
    /// <param name="askHost">Whether the host is asked where git here does not know. It may take its time, so a page being drawn does not.</param>
    static string? Base(App a, string top, bool askHost = true)
    {
        if (a.GitIn(top, "symbolic-ref", "--short", "refs/remotes/origin/HEAD")?.Trim() is { Length: > 7 } head && head.StartsWith("origin/", StringComparison.Ordinal)) return head[7..];
        foreach (string b in new[] { "main", "master" })
            if (a.GitIn(top, "rev-parse", "--verify", "--quiet", $"refs/remotes/origin/{b}") != null) return b;
        return askHost && Tool(a, top, new[] { "repo", "view", "--json", "defaultBranchRef", "--jq", ".defaultBranchRef.name" }) is { Code: 0 } r && r.Out.Trim() is { Length: > 0 } named ? named : null;
    }

    static string? Address(string said) => Regex.Match(said, @"https?://\S+") is { Success: true } m ? m.Value.TrimEnd('.', ',') : null;

    /// <summary>
    /// Offers the latest kept build as a pull request from the application's branch into the default one: a new one,
    /// or the one that is open already, with what was chosen since. A person merges it. Where nobody is asked anything
    /// (ask: nothing), Espalier merges it too. A build is offered once, and its record names the pull request.
    /// </summary>
    static void Request(App a, string top, string branch)
    {
        if (Off(a, RequestsLine) || Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root) return;
        string name = kept.Version.Split('/')[^1];
        var record = T.Read(root.VersionFile(name));
        if (T.Get(record, Node.Commit) is not { Length: > 0 } commit || T.Get(record, RequestOn) != null) return;
        if (Base(a, top) is not { } into || into == branch) return;
        void Not(string why)
        {
            bool told = (T.Get(Sent(a), NoRequestLabel) ?? "").EndsWith(why, StringComparison.Ordinal);
            Note(a, (NoRequestLabel, $"{T.Now()} : {why}"));
            if (!told) Tell(a, "", $"{kept.Version} was not offered as a pull request: {why} To have none made, write in app.md: {RequestsLine}: no");
        }
        var open = Tool(a, top, new[] { "pr", "list", "--head", branch, "--base", into, "--state", "open", "--json", "number,url" });
        if (open == null) { Not("the host's tool, gh, was not found on this computer."); return; }
        if (open is not { Code: 0 }) { Not(Why(open)); return; }
        string title = $"{a.Name}: {kept.Version}", body = Offer(a, top, into, commit, kept);
        string? url = null;
        using (var list = JsonDocument.Parse(open.Value.Out.Trim().Length > 0 ? open.Value.Out : "[]"))
            if (list.RootElement.ValueKind == JsonValueKind.Array && list.RootElement.GetArrayLength() > 0)
                url = list.RootElement[0].TryGetProperty("url", out var u) ? u.GetString() : null;
        bool added = url != null;
        var did = added ? Tool(a, top, new[] { "pr", "edit", url!, "--title", title, "--body", body })
            : Tool(a, top, new[] { "pr", "create", "--head", branch, "--base", into, "--title", title, "--body", body });
        if (did is not { Code: 0 } || (url ?? Address(did.Value.Out)) is not { } link) { Not(Why(did)); return; }
        using (a.Lock())
        {
            record = T.Read(root.VersionFile(name));
            T.Set(record, RequestOn, link);
            root.WriteVersion(name, record);
            a.Ledger("espalier", "-", kept.Version, "", 0, added ? $"added to the pull request that was open: {link}" : $"offered as a pull request into {into}: {link}");
        }
        Note(a, (RequestLabel, $"{link} : open"), (NoRequestLabel, null));
        if (a.Asks != "nothing") return;
        // Nobody is asked anything, so nobody is there to merge it. A merge commit keeps the branch as it is; where the host allows none, it is squashed.
        var merged = Tool(a, top, new[] { "pr", "merge", link, "--merge" });
        if (merged is not { Code: 0 }) merged = Tool(a, top, new[] { "pr", "merge", link, "--squash" });
        if (merged is not { Code: 0 }) { Tell(a, kept.Version, $"the host would not merge {link}: {Why(merged)} It is left open for a person."); return; }
        Tell(a, kept.Version, $"merged {link} into {into}, since nobody is asked anything (ask: nothing)");
        Follow(a, top, branch);
    }

    /// <summary>What a pull request says: the build, why it was kept, and what was committed since the branch it goes into.</summary>
    static string Offer(App a, string top, string into, string commit, (string Version, string Why) kept)
    {
        var since = (a.GitIn(top, "log", "--first-parent", "--format=%s", $"refs/remotes/origin/{into}..{commit}") ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        List<Issue> issues;
        using (a.Lock()) issues = a.Issues();
        var l = new List<string> { $"`{kept.Version}` was kept: {T.OneLine(kept.Why)}", "" };
        if (since.Count > 0) l.Add($"Committed since `{into}`:");
        l.AddRange(since.Take(60).Select(s => $"- {s}"));
        if (since.Count > 60) l.Add($"- and {since.Count - 60} more");
        l.AddRange(new[] { "", $"{issues.Count(i => i.State == "later")} issues are kept for later, and {issues.Count(i => i.State is "found" or "fix")} are open.", "",
            $"Written by Espalier. The build has the tag `{TagOf(kept.Version.Split('/')[^1])}`. Merging with a merge commit keeps the branch as it is; after a squash the work goes on in a new branch." });
        return string.Join("\n", l);
    }

    /// <summary>
    /// Makes a private repository on the host for an application that has none, and sends what there is: the default
    /// branch, where it has a commit, and the application's own. A person asks for this. What was done, in a sentence.
    /// </summary>
    public static string Make(App a, string by)
    {
        string top = Top(a) ?? throw new EspalierError($"{a.Home} is in no git repository, so there is nothing to put on a host. Its history is not kept.");
        if (Origin(a, top) is { } has) throw new EspalierError($"Its repository came from {has} already.");
        string name = Regex.Replace(a.Name, @"[^A-Za-z0-9._-]+", "-").Trim('-');
        var made = Tool(a, top, new[] { "repo", "create", name.Length > 0 ? name : "application", "--private", "--source", top, "--remote", "origin" })
                   ?? throw new EspalierError("The host's tool, gh, was not found on this computer. Install it and sign in with: gh auth login");
        if (made.Code != 0) throw new EspalierError($"The host would not make a repository: {Why(made)}");
        string url = Address(made.Out) ?? Origin(a, top) ?? name;
        foreach (string b in new[] { "main", "master" })
            if (a.GitIn(top, "rev-parse", "--verify", "--quiet", $"refs/heads/{b}") != null)
                Run(Git(a), top, TimeSpan.FromMinutes(5), "push", "-q", "-u", "origin", b);
        using (a.Lock()) a.Ledger("owner", by, "app", "", 0, $"had a private repository made on the host: {url}");
        Owe(a);
        return $"A private repository was made for it: {url}. What is committed is sent there from now on, on the application's own branch.";
    }

    /// <summary>Whether the host's tool is on this computer. It may still not be signed in.</summary>
    public static bool HasTool(Machine machine) => File.Exists(Callers.Exe(machine, "GH", "gh"));
}
