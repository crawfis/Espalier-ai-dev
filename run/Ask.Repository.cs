namespace Espalier;

static partial class Ask
{
    /// <summary>
    /// Where the application is kept, on the front of the page: its branch, what was sent to where the repository came
    /// from and what was refused there, and the pull request of the latest build. Where it is on this computer only,
    /// a repository can be made for it on the host from here.
    /// </summary>
    static string RepositoryCard(App a, string token)
    {
        if (Repository.Top(a) is not { } top) return "";
        string branch = Branch.Current(a.Home) ?? "", named = Branch.Named(a);
        var sent = Repository.Sent(a);
        string? origin = Repository.Origin(a, top);
        string When(string label) => (T.Get(sent, label) ?? "").Split(" : ")[0] is { Length: >= 16 } at ? $"{at[..10]} at {at[11..16]}" : "";
        string Rest(string label) => string.Join(" : ", (T.Get(sent, label) ?? "").Split(" : ").Skip(1));
        var sb = new System.Text.StringBuilder("<section class=\"card\"><h2>Kept in git</h2>\n" +
            $"<p>{(branch.Length > 0 ? $"On the branch <b>{E(branch)}</b>. " : "")}Each piece is a commit once it is chosen, and each build that is kept has a tag.</p>\n");
        if (origin == null)
            sb.Append("<p>It is on this computer only.</p>\n" + (Repository.HasTool(a.Machine)
                ? $"<form method=\"post\" action=\"/repository\">{Hidden(token)}<button class=\"quiet\">Make a private repository for it on GitHub</button></form>\n" +
                  "<p class=\"hint\">It is made with <code>gh</code>, as whoever is signed in to it here. What is committed is then sent there, on the application's own branch.</p>\n"
                : "<p class=\"hint\">To keep a copy elsewhere, give its repository an origin: <code>git remote add origin &lt;its address&gt;</code>. What is committed is then sent there.</p>\n"));
        else if (Repository.Off(a, Repository.PushLine))
            sb.Append($"<p>Nothing is sent to {E(origin)}: <code>app.md</code> says <code>{Repository.PushLine}: no</code>.</p>\n");
        else if (branch.Length == 0 || Branch.IsDefault(a.Home, branch))
            sb.Append($"<p>Nothing is sent to {E(origin)} from the default branch. A person merges into it.</p>\n");
        else if (named != branch)
            sb.Append($"<p>Nothing is sent to {E(origin)}: {E(branch)} is a branch you chose, and may hold work of your own.</p>\n<p class=\"hint\">To have it sent, write in <code>app.md</code>: <code>{Branch.Label}: {E(branch)}</code></p>\n");
        else if (T.Get(sent, "REFUSED") != null)
            sb.Append($"<p><b>It could not be sent</b> to {E(origin)}, on {When("REFUSED")}: {E(Rest("REFUSED"))}</p>\n<p class=\"hint\">It is tried again after the next commit.</p>\n");
        else if (T.Get(sent, "SENT") != null)
            sb.Append($"<p>Sent to {E(origin)}, last on {When("AT")}.</p>\n");
        else sb.Append($"<p>It is sent to {E(origin)} after the next commit.</p>\n");

        if (T.Get(sent, "REQUEST") is { } asked && asked.LastIndexOf(" : ", StringComparison.Ordinal) is > 0 and var cut)
        {
            string url = asked[..cut], state = asked[(cut + 3)..];
            sb.Append($"<p>Its pull request: <a href=\"{E(url)}\" target=\"_blank\" rel=\"noopener\">{E(url)}</a>, {E(state)}.</p>\n");
        }
        if (T.Get(sent, "NO REQUEST") != null)
            sb.Append($"<p class=\"hint\">The latest build was not offered as a pull request: {E(Rest("NO REQUEST"))}</p>\n");
        return sb.Append("</section>\n").ToString();
    }
}
