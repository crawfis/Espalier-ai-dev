using System.Text.Json;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// A change that repair made in the platform, put up for review. Repair commits it on a branch there, and stops where
/// the platform's rules do not let anything be sent without asking. A person asks for it here: the branch is sent to
/// where the platform's repository came from, and a pull request is opened for it. Nothing is merged.
/// </summary>
static partial class Repository
{
    /// <summary>A change in the platform: the repository it is in, its branch, and where that repository came from.</summary>
    public sealed record Change(string Folder, string Branch, string Origin);

    /// <summary>The pull request a request's change is in: the one on its record, or one that repair named itself. Null where none is known.</summary>
    public static string? ReviewOf(List<string> request) =>
        T.Get(request, RequestOn) is { Length: > 0 } opened ? opened
        : Regex.Match(T.Get(request, "CHANGE") ?? "", @"https?://[^\s`)>\]]+/pull/\d+") is { Success: true } m ? m.Value : null;

    /// <summary>
    /// The branch a request's CHANGE line names. The line is a model's own words, so a word of it counts only where the
    /// platform has a branch of that name, and the default branch never does. Null where there is none, or where the
    /// repository came from nowhere, so that there is nowhere to send it.
    /// </summary>
    public static Change? ChangeOf(App a, List<string> request)
    {
        var words = Regex.Matches(T.Get(request, "CHANGE") ?? "", @"[^\s`'"",;()<>\[\]]+").Select(m => m.Value.TrimEnd('.', ':')).ToList();
        // Repair worked in the repository that the request names first.
        string? first = a.RepositoryOf(T.Get(request, "WHERE") ?? "");
        foreach (string folder in a.PlatformFolders().Where(Directory.Exists).OrderBy(f => first != null && !Path.GetFileName(f).Equals(first, StringComparison.OrdinalIgnoreCase)))
        {
            var branches = (a.GitIn(folder, "for-each-ref", "--format=%(refname:lstrip=2)", "refs/heads") ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToHashSet(StringComparer.Ordinal);
            if (words.FirstOrDefault(w => branches.Contains(w) && !Branch.IsDefault(folder, w)) is { } branch && Origin(a, folder) is { } origin) return new(folder, branch, origin);
        }
        return null;
    }

    /// <summary>
    /// What the pull request says unless the person writes something else: what the commits on the branch say. They
    /// were written for the platform. The request was written for the application, which the platform need not know of.
    /// </summary>
    public static (string Title, string Text) Describe(App a, Change c)
    {
        string branch = $"refs/heads/{c.Branch}";
        var which = Base(a, c.Folder, askHost: false) is { } into ? new[] { "-20", $"refs/remotes/origin/{into}..{branch}" } : new[] { "-1", branch };
        var commits = (a.GitIn(c.Folder, new[] { "log", "--reverse", "--no-merges", "--format=%s%x1f%b%x1e" }.Concat(which).ToArray()) ?? "")
            .Split('\u001e').Select(x => x.Trim().Split('\u001f')).Where(x => x[0].Length > 0).Select(x => (Subject: x[0], Body: Said(x.Length > 1 ? x[1] : ""))).ToList();
        return commits.Count == 0 ? (c.Branch, "")
            : commits.Count == 1 ? commits[0]
            : (commits[0].Subject, string.Join("\n\n", commits.Select(x => $"**{x.Subject}**{(x.Body.Length > 0 ? "\n\n" + x.Body : "")}")));

        // Who wrote a commit with whom stays on the commit.
        static string Said(string body)
        {
            var l = body.Replace("\r\n", "\n").Trim().Split('\n').ToList();
            while (l.Count > 0 && (l[^1].Trim().Length == 0 || Regex.IsMatch(l[^1], @"^(Co-Authored-By|Signed-off-by):", RegexOptions.IgnoreCase))) l.RemoveAt(l.Count - 1);
            return string.Join("\n", l);
        }
    }

    /// <summary>
    /// Sends the branch a request's change is on, and opens a pull request for it, or finds the one that is open for
    /// that branch already. The person who asks is the one who allows both. What was done, in a sentence.
    /// </summary>
    /// <param name="title">What the person wrote for the title, and under it the text. Null or empty for what the commits say.</param>
    public static string PutUp(App a, string id, string? title, string? text, string? by)
    {
        id = id.Trim().ToUpperInvariant();
        string file = a.Rel($"requests/{id}.md");
        if (!Regex.IsMatch(id, @"^R\d+$") || !File.Exists(file)) throw new EspalierError($"No request {id}.");
        var request = T.Read(file);
        string state = T.Get(request, "STATE") ?? "open";
        if (state != "sent") throw new EspalierError($"{id} has no change that waits for review: it is {state}.");
        if (ReviewOf(request) is { } has) throw new EspalierError($"The change for {id} is in a pull request already: {has}");
        var c = ChangeOf(a, request) ?? throw new EspalierError($"The CHANGE line of {id} names no branch that is in the platform's repository here and can be sent, so no pull request was opened. It says: {T.OneLine(T.Get(request, "CHANGE"))}");

        // The host is asked first, so that nothing is sent where its tool is missing or signed out.
        var open = Tool(a, c.Folder, new[] { "pr", "list", "--head", c.Branch, "--state", "open", "--json", "url" })
                   ?? throw new EspalierError("The host's tool, gh, was not found on this computer, so nothing was sent. Install it and sign in with: gh auth login");
        if (open.Code != 0) throw new EspalierError($"The host would not say whether a pull request is open, so nothing was sent: {Why(open)}");
        string? link = null;
        using (var list = JsonDocument.Parse(open.Out.Trim().Length > 0 ? open.Out : "[]"))
            if (list.RootElement.ValueKind == JsonValueKind.Array && list.RootElement.GetArrayLength() > 0 && list.RootElement[0].TryGetProperty("url", out var u)) link = u.GetString();

        // The platform may have checks of its own that run before anything is sent.
        var sent = Run(Git(a), c.Folder, TimeSpan.FromMinutes(10), "push", "-q", "-u", "origin", $"refs/heads/{c.Branch}:refs/heads/{c.Branch}");
        if (sent is not { Code: 0 }) throw new EspalierError($"{c.Branch} could not be sent to {c.Origin}, so no pull request was opened: {Why(sent)}");
        bool was = link != null;
        if (!was)
        {
            var says = Describe(a, c);
            string head = T.OneLine(title) is { Length: > 0 } t ? t : says.Title, body = text?.Replace("\r\n", "\n").Trim() is { Length: > 0 } x ? x : says.Text;
            // It goes into the branch the host has as the default one.
            var made = Tool(a, c.Folder, new[] { "pr", "create", "--head", c.Branch, "--title", head, "--body", body });
            link = made is { Code: 0 } ? Address(made.Value.Out) : null;
            if (link == null) throw new EspalierError($"{c.Branch} was sent to {c.Origin}, and the host would not open a pull request for it: {Why(made)}");
        }
        using (a.Lock())
        {
            request = T.Read(file);
            T.Set(request, RequestOn, link!);
            T.Write(file, request);
            a.Ledger("platform-maintainer", by ?? Environment.UserName, id, "", 0, $"{(was ? "sent its change to the pull request that was open" : "opened a pull request for its change")}: {link}");
        }
        return $"{id}: {c.Branch} was sent to {c.Origin}, and {(was ? "the pull request that was open for it already is on the request now" : "a pull request was opened for it")}: {link}";
    }
}
