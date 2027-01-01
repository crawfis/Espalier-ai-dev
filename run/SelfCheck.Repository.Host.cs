namespace Espalier;

/// <summary>What is sent to the host and asked of it. The host is a repository in a folder, and its tool is scripted.</summary>
static partial class SelfCheck
{
    delegate string? AsksGit(params string[] args);

    static void Hosted(App a, string home, string host, Action<bool, string> Check, AsksGit Git, AsksGit Host, Action<string> Keep, Action<string, string> Build,
        Func<string, string, string?> CommitOf, Func<string, bool> Said, List<string> asked, Action<Func<string[], (int Code, string Out, string Err)?>> Answers)
    {
        void AppFile(params string[] more) => T.Write(a.Rel("app.md"), new[] { "APP: kept", "PACK: ../kept-pack", "CODE: code" }.Concat(more));
        void Asks(string ask) { T.Write(a.Rel("roles.md"), new[] { "owner: Tester", "framer: s-opus", "builder: s-opus", $"ask: {ask}", "hold: cataloger" }); a.RereadSeats(true); }
        string? Head() => Git("rev-parse", "HEAD");
        string? On(string branch) => Host("rev-parse", "--verify", "--quiet", $"refs/heads/{branch}");
        string? RequestOf(string version) => T.Get(T.Read(new Node(a, "tree").VersionFile(version)), Repository.RequestOn);
        string? Request() => T.Get(Repository.Sent(a), "REQUEST");
        // What the host says of each pull request, and the commit it was merged at.
        var pulls = new Dictionary<string, (string State, string Head)>();
        string View(string url) => pulls.TryGetValue(url, out var p)
            ? $"{{\"state\":\"{p.State}\",\"headRefOid\":\"{p.Head}\",\"baseRefName\":\"main\",\"headRefName\":\"{Host("for-each-ref", "--points-at", p.Head, "--format=%(refname:short)", "refs/heads/espalier*")}\"}}"
            : "{\"state\":\"OPEN\",\"headRefOid\":\"\",\"baseRefName\":\"main\",\"headRefName\":\"espalier\"}";
        // The host merges a pull request as one commit: the default branch then holds its files, and not its commits.
        string Squash(string head)
        {
            string one = Git("commit-tree", head + "^{tree}", "-p", On("main")!, "-m", "Merged as one commit")!;
            Git("push", "-q", "origin", $"{one}:refs/heads/main");
            return one;
        }

        // 109. What is committed is sent on the application's own branch, with the tags, and never on the default one.
        Repository.SendNow(a);
        bool sent = On("espalier") == Head() && Host("rev-parse", "build-2^{commit}") == CommitOf("tree", "v2") && On("main") == Git("rev-parse", "main")
                    && T.Get(Repository.Sent(a), "SENT") == $"espalier {Head()}" && Git("status", "--porcelain", "--ignored", "--", a.Rel(Repository.SentFile))!.StartsWith("!!") && Said("espalier was sent to");
        string? was = On("espalier");
        Build("floor", "v4");
        Repository.Pieces(a);
        AppFile("BRANCH: espalier", "PUSH: no");
        Repository.SendNow(a);
        bool off = On("espalier") == was;
        AppFile("BRANCH: mine");
        Repository.SendNow(a);
        bool chosen = On("espalier") == was;
        AppFile("BRANCH: espalier");
        Repository.SendNow(a);
        Check(sent && off && chosen && On("espalier") == Head() && Head() != was && Said("gh, was not found"),
            "what is committed is sent to where the repository came from, on the application's own branch and with the tags of its kept builds, and the default branch is not sent; " +
            "nothing is sent where app.md says PUSH: no, or from a branch a person chose; without the host's tool no pull request is made, and that is said once");

        // 110. A kept build is offered as a pull request, once, and a person merges it.
        const string pull = "https://host.example/kept/pull/1";
        string[] made = Array.Empty<string>();
        Answers(args => args[1] switch
        {
            "list" => (0, "[]", ""),
            "create" => ((Func<(int, string, string)>)(() => { made = args; return (0, $"Creating pull request for espalier into main\n{pull}\n", ""); }))(),
            "view" => (0, View(args[2]), ""),
            _ => (1, "", "not expected"),
        });
        asked.Clear();
        Repository.SendNow(a);
        string said = string.Join("\n", made);
        bool offered = RequestOf("v2") == pull && Request() == $"{pull} : open" && asked.SequenceEqual(new[] { "pr list --head --base --state", "pr create --head --base" })
                       && made.SkipWhile(x => x != "--head").Skip(1).FirstOrDefault() == "espalier" && made.SkipWhile(x => x != "--base").Skip(1).FirstOrDefault() == "main" && said.Contains("kept: kept/v2")
                       && said.Contains("`kept/v2` was kept") && said.Contains("- floor/v1") == false && said.Contains("- 2 pieces chosen: floor/v1, house/v1") && said.Contains("`build-2`") && Said($"offered as a pull request into main: {pull}");
        asked.Clear();
        Repository.SendNow(a);
        Check(offered && asked.SequenceEqual(new[] { "pr view " }) && !asked.Any(x => x.StartsWith("pr merge")),
            "a kept build is offered as a pull request from the application's branch into the default one, with what was committed since, and its record names it; it is offered once, and a person merges it");

        // 111. A build kept while its pull request is open is added to it. Merged with a merge commit, the branch goes on.
        Answers(args => args[1] switch { "list" => (0, $"[{{\"number\":1,\"url\":\"{pull}\"}}]", ""), "edit" => (0, "", ""), "view" => (0, View(args[2]), ""), _ => (1, "", "not expected") });
        Keep("v3");
        Repository.SendNow(a);
        bool added = RequestOf("v3") == pull && Said("added to the pull request that was open");
        string at = Head()!, merge = Git("commit-tree", at + "^{tree}", "-p", On("main")!, "-p", at, "-m", "Merged")!;
        Git("push", "-q", "origin", $"{merge}:refs/heads/main");
        pulls[pull] = ("MERGED", at);
        Build("house", "v3");
        Repository.Pieces(a);
        Repository.SendNow(a);
        Check(added && Branch.Current(home) == "espalier" && Request() == $"{pull} : merged" && On("espalier") == Head() && Git("rev-list", "--count", $"{merge}..HEAD") == "1",
            "a build kept while its pull request is open is added to that one; once it was merged with a merge commit, the branch goes on as it is");

        // 112. Where nobody is asked anything, Espalier merges. Merged as one commit, the work goes on in a new branch.
        const string pull2 = "https://host.example/kept/pull/2";
        Asks("nothing");
        Answers(args => args[1] switch
        {
            "list" => (0, "[]", ""), "create" => (0, pull2, ""), "view" => (0, View(args[2]), ""),
            "merge" when args.Contains("--merge") => (1, "", "Merge commits are not allowed on this repository."),
            "merge" => ((Func<(int, string, string)>)(() => { pulls[pull2] = ("MERGED", On("espalier")!); Squash(On("espalier")!); return (0, "", ""); }))(),
            _ => (1, "", "not expected"),
        });
        asked.Clear();
        Keep("v4");
        string tip = Head()!;
        Repository.SendNow(a);
        Check(asked.Contains("pr merge --merge") && asked.Contains("pr merge --squash") && Branch.Current(home) == "espalier-2" && Branch.Named(a) == "espalier-2" && Head() == On("main")
              && Git("rev-parse", "HEAD^{tree}") == Git("rev-parse", tip + "^{tree}") && Git("status", "--porcelain", "--", "code") == "" && Git("rev-parse", "--verify", "--quiet", "refs/heads/espalier") == null
              && On("espalier") == null && Git("cat-file", "-e", tip + "^{commit}") != null && Said("since nobody is asked anything") && Said("the work goes on in a new branch, espalier-2") && Said("the branch espalier was removed"),
            "where nobody is asked anything, Espalier merges the pull request itself; merged as one commit, the work goes on in a new branch from the default one with no file changed, " +
            "and the old branch is removed here and on the host while the commits its records name are kept");

        // 113. Commits made since the pull request are carried over. Where the default branch holds more, nothing is moved.
        const string pull3 = "https://host.example/kept/pull/3", pull4 = "https://host.example/kept/pull/4";
        string next = pull3;
        Asks("shape");
        Answers(args => args[1] switch { "list" => (0, "[]", ""), "create" => (0, next, ""), "view" => (0, View(args[2]), ""), _ => (1, "", "not expected") });
        Keep("v5");
        Repository.SendNow(a);
        string offered3 = Head()!, one3 = Squash(offered3);
        pulls[pull3] = ("MERGED", offered3);
        Build("house", "v4");
        Repository.Pieces(a);
        string piece = Head()!, words = Git("log", "-1", "--format=%s %aI %an")!;
        Repository.SendNow(a);
        bool carried = Branch.Current(home) == "espalier-3" && Git("rev-list", "--count", $"{one3}..HEAD") == "1" && Git("log", "-1", "--format=%s %aI %an") == words && Head() != piece
                       && Git("rev-parse", "HEAD^{tree}") == Git("rev-parse", piece + "^{tree}") && Git("cat-file", "-e", piece + "^{commit}") != null && On("espalier-3") == Head() && On("espalier-2") == null
                       && Said("in a new branch, espalier-3, from main, with the commit made since carried over");
        next = pull4;
        Keep("v6");
        Repository.SendNow(a);
        string offered4 = Head()!, one4 = Squash(offered4);
        Git("push", "-q", "origin", $"{Git("commit-tree", Git("rev-parse", "main^{tree}")!, "-p", one4, "-m", "The person's own")}:refs/heads/main");
        pulls[pull4] = ("MERGED", offered4);
        Build("floor", "v5");
        Repository.Pieces(a);
        Repository.SendNow(a);
        Check(carried && RequestOf("v6") == pull4 && Branch.Current(home) == "espalier-3" && On("espalier-3") == Head() && Said("holds more than it did"),
            "commits made after a pull request that was merged as one commit are made again on the new branch, with their own files, words, author and time; " +
            "where the default branch holds more than the pull request did, nothing is moved and the person is told");

        // 114. The front of the page says where the application is kept, and a repository can be made for one that has none.
        string now = Ask.Respond(new App(a.Root, home), "GET", "/now", "", "tok", new PageRuns()).Content;
        string alone = Path.Combine(Path.GetDirectoryName(home)!, "kept-alone"), host2 = Path.Combine(Path.GetDirectoryName(home)!, "kept-alone-host.git");
        T.Write(Path.Combine(alone, App.StateFolder, "app.md"), new[] { "APP: kept alone", "PACK: ../kept-pack", "CODE: code" });
        T.Write(Path.Combine(alone, App.StateFolder, "roles.md"), new[] { "owner: Tester", "framer: s-opus", "ask: shape" });
        var b = new App(a.Root, alone);
        string? Git2(params string[] args) => b.GitIn(alone, args)?.Trim();
        Git2("init", "-q");
        Git2("symbolic-ref", "HEAD", "refs/heads/main");
        foreach (var (key, value) in new[] { ("user.email", "selfcheck@example.invalid"), ("user.name", "Espalier self-check"), ("core.hooksPath", "no-hooks") }) Git2("config", key, value);
        Repository.Start(b);
        using (b.Lock()) Branch.Ensure(b);
        string[] create = Array.Empty<string>();
        Answers(args => args[1] == "create"
            ? ((Func<(int, string, string)>)(() => { create = args; b.GitIn(alone, "init", "-q", "--bare", host2); Git2("remote", "add", "origin", host2); return (0, "https://host.example/kept-alone\n", ""); }))()
            : (1, "", "not expected"));
        string lone = Ask.Respond(new App(a.Root, alone), "GET", "/now", "", "tok", new PageRuns()).Content;
        var runs = new PageRuns();
        var posted = Ask.Respond(new App(a.Root, alone), "POST", "/repository", "token=tok", "tok", runs);
        Repository.SendNow(b);
        Check(now.Contains("<h2>Kept in git</h2>") && now.Contains("On the branch <b>espalier-3</b>") && now.Contains("Sent to ") && now.Contains($"<a href=\"{pull4}\"") && lone.Contains("It is on this computer only.")
              && posted.Status.StartsWith("303") && (runs.Told ?? "").StartsWith("A private repository was made for it: https://host.example/kept-alone.") && create.Contains("--private") && create.Contains("kept-alone")
              && b.GitIn(host2, "rev-parse", "refs/heads/main")?.Trim() == Git2("rev-parse", "main") && b.GitIn(host2, "rev-parse", "refs/heads/espalier")?.Trim() == Git2("rev-parse", "HEAD"),
            "the front of the page says which branch the application is on, what was sent and its pull request; for one that is on this computer only, a private repository is made on the host when the person asks, and what there is goes there");
    }
}
