using System.Text.Json;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>What is done once a pull request was merged: the branch goes on, or the work moves to a new one, and branches that are done with are removed.</summary>
static partial class Repository
{
    /// <summary>Where the end of a branch is kept once its work was merged as one commit and the branch removed, so that the commits its records name stay in the repository.</summary>
    const string Kept = "refs/espalier/merged/";

    /// <summary>
    /// Looks at the pull request that was open. Merged with a merge commit, the default branch holds the application's
    /// branch, which goes on as it is. Merged as one commit, or rebased, it does not, and the next pull request from
    /// the same branch would quarrel with it in every file both wrote: the work then goes on in a new branch from the
    /// default one, with the commits made since carried over. No file in the folder changes. Returns the branch the
    /// work is on.
    /// </summary>
    static string Follow(App a, string top, string branch)
    {
        const string open = " : open";
        if (T.Get(Sent(a), RequestLabel) is not { } asked || !asked.EndsWith(open, StringComparison.Ordinal)) return branch;
        string url = asked[..^open.Length];
        if (Tool(a, top, new[] { "pr", "view", url, "--json", "state,headRefOid,baseRefName,headRefName" }) is not { Code: 0 } view) return branch;
        string state, head, into, from;
        using (var doc = JsonDocument.Parse(view.Out))
        {
            string One(string name) => doc.RootElement.TryGetProperty(name, out var v) ? v.GetString() ?? "" : "";
            (state, head, into, from) = (One("state").ToUpperInvariant(), One("headRefOid"), One("baseRefName"), One("headRefName"));
        }
        if (state is not ("MERGED" or "CLOSED")) return branch;
        // One that was closed and not merged is done with: the next build that is kept is offered in a new one.
        Note(a, (RequestLabel, $"{url} : {state.ToLowerInvariant()}"));
        if (state != "MERGED" || from != branch || head.Length == 0 || into.Length == 0) return branch;
        Run(Git(a), top, TimeSpan.FromMinutes(5), "fetch", "-q", "origin", into);
        string on = $"refs/remotes/origin/{into}";
        string now = branch;
        if (a.GitIn(top, "merge-base", "--is-ancestor", head, on) == null)
            using (a.Lock()) now = Restart(a, top, branch, head, on, into, url);
        foreach (string done in Done(a, top, now, on))
        {
            // The host may have removed it when it merged. Either way it is gone there.
            if (a.GitIn(top, "rev-parse", "--verify", "--quiet", $"refs/remotes/origin/{done}") != null) Run(Git(a), top, TimeSpan.FromMinutes(2), "push", "-q", "origin", "--delete", done);
            Tell(a, "", $"the branch {done} was removed, here and on the host: all of it is in {into}");
        }
        return now;
    }

    /// <summary>
    /// Espalier's own branches that are done with, which are removed here: every one but the one the work is on whose
    /// end the default branch holds, or whose end was kept when its work was merged as one commit.
    /// </summary>
    static List<string> Done(App a, string top, string now, string on)
    {
        var gone = new List<string>();
        string named = Regex.Replace(now, @"-\d+$", "");
        foreach (string b in (a.GitIn(top, "for-each-ref", "--format=%(refname:short)", $"refs/heads/{named}", $"refs/heads/{named}-*") ?? "").Split('\n').Select(x => x.Trim()))
        {
            if (b.Length == 0 || b == now || !Regex.IsMatch(b, "^" + Regex.Escape(named) + @"(-\d+)?$")) continue;
            string? end = a.GitIn(top, "rev-parse", $"refs/heads/{b}")?.Trim();
            bool held = a.GitIn(top, "merge-base", "--is-ancestor", $"refs/heads/{b}", on) != null || (end != null && a.GitIn(top, "rev-parse", "--verify", "--quiet", Kept + b)?.Trim() == end);
            if (held && a.GitIn(top, "branch", "-q", "-D", b) != null) gone.Add(b);
        }
        return gone;
    }

    /// <summary>
    /// The default branch has the pull request as one commit. Where it holds exactly what the pull request did, each
    /// commit made since is made again on top of it, with its own files, words, author and time, and the work goes on
    /// in a new branch that ends there. Where it holds anything else, nothing is done and that is said: what to keep
    /// is a person's to say. The caller holds the lock.
    /// </summary>
    static string Restart(App a, string top, string branch, string head, string on, string into, string url)
    {
        string? Git(params string[] args) => a.GitIn(top, args)?.Trim();
        if (Branch.Current(a.Home) != branch || Git("rev-parse", "HEAD") is not { Length: > 0 } tip || a.GitIn(top, "merge-base", "--is-ancestor", head, tip) == null) return branch;
        if (Git("rev-parse", head + "^{tree}") is not { Length: > 0 } offered || Git("rev-parse", on + "^{tree}") != offered)
        {
            string why = $"{url} was merged as one commit, and {into} on the host holds more than it did. The work stays on {branch}, and its next pull request will not merge as it is. To go on from {into}, pause the building and merge it in by hand: git merge origin/{into}";
            if (!T.Read(a.Rel("ledger.md")).Any(l => l.Contains(url) && l.Contains("holds more than it did"))) a.Ledger("espalier", "-", "app", "", 0, why);
            return branch;
        }
        string at = Git("rev-parse", on)!;
        var since = (Git("rev-list", "--reverse", "--first-parent", $"{head}..{tip}") ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        foreach (string c in since)
        {
            var who = (a.GitIn(top, "log", "-1", "--format=%an%n%ae%n%aI%n%cn%n%ce%n%cI", c) ?? "").Split('\n').Select(x => x.Trim()).ToList();
            string? said = a.GitIn(top, "log", "-1", "--format=%B", c);
            if (who.Count < 6 || said == null) return branch;
            var with = new[] { ("GIT_AUTHOR_NAME", who[0]), ("GIT_AUTHOR_EMAIL", who[1]), ("GIT_AUTHOR_DATE", who[2]), ("GIT_COMMITTER_NAME", who[3]), ("GIT_COMMITTER_EMAIL", who[4]), ("GIT_COMMITTER_DATE", who[5]) };
            var made = Run(Repository.Git(a), top, TimeSpan.FromMinutes(2), with, new[] { "commit-tree", c + "^{tree}", "-p", at, "-m", said.TrimEnd() });
            if (made is not { Code: 0 } || made.Value.Out.Trim().Length == 0) return branch;
            at = made.Value.Out.Trim();
        }
        string named = Regex.Replace(branch, @"-\d+$", ""), next = "";
        for (int n = 2; n < 100 && next.Length == 0; n++)
            if (Git("rev-parse", "--verify", "--quiet", $"refs/heads/{named}-{n}") == null && Git("rev-parse", "--verify", "--quiet", $"refs/remotes/origin/{named}-{n}") == null) next = $"{named}-{n}";
        // The new branch ends in the same files as the old one, so what is checked out is already right.
        if (next.Length == 0 || Git("update-ref", $"refs/heads/{next}", at) == null || Git("symbolic-ref", "HEAD", $"refs/heads/{next}") == null) return branch;
        Git("update-ref", Kept + branch, tip);
        var app = T.Read(a.Rel("app.md"));
        T.Set(app, Branch.Label, next);
        T.Write(a.Rel("app.md"), app);
        a.Ledger("espalier", "-", "app", "app.md", 0,
            $"{url} was merged as one commit, so the work goes on in a new branch, {next}, from {into}{(since.Count > 0 ? $", with the {(since.Count == 1 ? "commit" : $"{since.Count} commits")} made since carried over" : "")}. No file changed.");
        return next;
    }
}
