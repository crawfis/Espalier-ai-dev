namespace Espalier;

/// <summary>The application's repository: a commit for each piece, a tag for each kept build, what is sent, and pull requests.</summary>
static partial class SelfCheck
{
    static void KeptInGit(string tmp, string espalier, Action<bool, string> Check)
    {
        var machine = new Machine(espalier);
        if (App.Git(machine, tmp, "--version") == null) return;
        string home = Path.Combine(tmp, "kept"), kit = Path.Combine(tmp, "kept-kit"), host = Path.Combine(tmp, "kept-host.git");
        void W(string file, params string[] lines) => T.Write(Path.Combine(home, App.StateFolder, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        T.Write(Path.Combine(kit, Kit.FileName), new[] { "KIT: made-up", "FOR: a platform that is made up" });
        T.WriteText(Path.Combine(kit, Repository.KitFiles, ".gitattributes"), "* text=auto\n*.picture binary\n");
        T.Write(Path.Combine(tmp, "kept-pack", "pack.md"), new[] { "PACK: kept-pack", "KIT: ../kept-kit", "RULES: NONE", "BUILD: NONE", "BUILD OUTPUT: bin, obj" });
        W("app.md", "APP: kept", "PACK: ../kept-pack", "CODE: code");
        W("description.md", "> What you want built.", "A tool that draws a maze.", "", "Said later by Tester about the whole application (2026-12-14):", "Make it round.");
        W("roles.md", "owner: Tester", "framer: s-opus", "builder: s-opus", "ask: shape", "hold: cataloger");
        W(".gitignore", ".lock", "calls/*/work/");
        var a = new App(espalier, home);
        Node N(string piece) => new(a, piece == "tree" ? "tree" : "tree/" + piece);
        string? Git(params string[] args) => App.Git(machine, home, args)?.Trim();
        string? Host(params string[] args) => App.Git(machine, host, args)?.Trim();
        void Build(string piece, string version)
        {
            var x = N(piece);
            x.WriteVersion(version, new List<string> { $"VERSION: {x.Piece}/{version}", "BUILT BY: s-opus", $"RAN: built {piece} and ran it on one maze.", $"{Node.CallersSee}: NOTHING", $"{Node.RefersTo}: src", "TO START: run it" });
            T.WriteText(Path.Combine(x.CodeDir(version), "Piece.cs"), $"// {piece} {version}\n");
            T.WriteText(Path.Combine(x.CodeDir(version), "bin", "piece.out"), "built");
            T.Set(x.L, "CHOSEN", $"{x.Piece}/{version}");
            x.Set("STATE", "chosen");
            Flow.TidySrc(a);
        }
        void Spec(string piece, params string[] uses) =>
            T.Write(N(piece).SpecPath, new[] { $"PIECE: {(piece == "tree" ? "kept" : piece)}", "STATE: bound", $"PURPOSE: Be {piece}.", $"OFFERS: what {piece} gives" }.Concat(uses).Append("SETS: 1 version : by hand"));
        string? CommitOf(string piece, string version) => T.Get(T.Read(N(piece).VersionFile(version)), Node.Commit);
        // A build of the whole that is kept: its record says so, and the pass that follows commits it.
        void Keep(string version)
        {
            Build("tree", version);
            var record = T.Read(N("tree").VersionFile(version));
            T.Set(record, Flow.Kept, $"{T.Now()} : it was examined, and nothing is left to fix");
            N("tree").WriteVersion(version, record);
            Flow.TidyCommit(a);
            Repository.Pieces(a);
        }
        bool Said(string what) => T.Read(a.Rel("ledger.md")).Count(l => l.Contains(what)) == 1;
        Spec("tree", "USES: piece floor : all", "USES: piece house : all");
        Spec("floor");
        Spec("house", "USES: piece floor : what it stands on");

        // 105. A repository Espalier starts has an empty first commit on the default branch, and the work leaves it.
        Git("init", "-q");
        Git("symbolic-ref", "HEAD", "refs/heads/main");
        foreach (var (key, value) in new[] { ("user.email", "selfcheck@example.invalid"), ("user.name", "Espalier self-check"), ("core.hooksPath", "no-hooks") }) Git("config", key, value);
        Repository.Start(a);
        Repository.Start(a);
        string? start = Git("rev-parse", "main");
        using (a.Lock()) Branch.Ensure(a);
        Check(start is { Length: > 0 } && Git("rev-list", "--count", "main") == "1" && Git("log", "-1", "--format=%s", "main") == "The start of kept" && Branch.Current(home) == "espalier" && Branch.Named(a) == "espalier",
            "a repository that Espalier starts has an empty first commit on the default branch, made once, so the work on its own branch has something to be merged into");

        // 106. Each piece is a commit once its chosen code is in its src folder: the state and that piece, and nothing else.
        T.WriteText(Path.Combine(home, "mine.txt"), "mine");
        Git("add", "mine.txt");
        Build("floor", "v1");
        Build("house", "v1");
        Repository.Pieces(a);
        string both = Git("log", "-1", "--format=%s") ?? "", tracked = Git("ls-files") ?? "";
        Build("floor", "v2");
        // A piece that is being written in place waits: its folder holds half a change.
        Build("house", "v2");
        string writer = a.NewCallDir("builder", "tree/house", "s-opus");
        T.Write(Path.Combine(writer, "call.md"), new[] { "ROLE: builder", "TARGET: tree/house", "MODEL: s-opus", "VARIANT: v9", $"STARTED: {T.Now()}", "RESULT: running", "NOTE: launched by process 4242" });
        Scheduler.AliveCheck = pid => pid == 4242;
        Repository.Pieces(a);
        Scheduler.AliveCheck = null;
        string one = Git("log", "-1", "--format=%s") ?? "", body = Git("log", "-1", "--format=%b") ?? "", held = Git("show", "--name-only", "--format=", "HEAD") ?? "";
        bool waited = CommitOf("house", "v2") == null;
        Directory.Delete(writer, true);
        Repository.Pieces(a);
        int commits = int.Parse(Git("rev-list", "--count", "HEAD") ?? "0");
        Repository.Pieces(a);
        Check(both == "2 pieces chosen: floor/v1, house/v1" && tracked.Contains("code/floor/src/Piece.cs") && tracked.Contains($"{App.StateFolder}/app.md") && !tracked.Contains("/bin/")
              && one == "floor/v2: built floor and ran it on one maze" && body.Contains("BUILT BY: s-opus") && body.Contains("RAN: built floor and ran it on one maze.") && held.Contains("code/floor/src/Piece.cs") && !held.Contains("code/house/")
              && waited && CommitOf("house", "v2") == Git("rev-parse", "HEAD") && CommitOf("floor", "v2") is { Length: > 0 } f2 && f2 != CommitOf("floor", "v1") && commits == 4 && Git("rev-list", "--count", "HEAD") == "4"
              && (Git("status", "--porcelain", "--", "mine.txt") ?? "").StartsWith("A "),
            "a piece is committed once its chosen code is in its src folder: the state and that piece, named after it with what its builder ran, and its record names the commit; " +
            "one that is being written in place waits, nothing is committed twice, and what the person had staged of their own is not in it");

        // 107. The kit's files for git are put in the application's folder once, and go into the commits while they are as the kit has them.
        string attributes = Path.Combine(home, ".gitattributes");
        bool fromKit = File.Exists(attributes) && tracked.Contains(".gitattributes") && T.ReadText(attributes).Contains("*.picture binary");
        T.WriteText(attributes, "* text=auto\n# the person's own\n");
        Build("floor", "v3");
        Repository.Pieces(a);
        Check(fromKit && T.ReadText(attributes).Contains("the person's own") && (Git("status", "--porcelain", "--", ".gitattributes") ?? "").StartsWith("M"),
            "the kit's files for git are copied into the application's folder where there are none, and committed; one the person changed is left as it is and is not committed for them");

        // 108. A kept build is a commit with a tag, and the folder's README is written from it while it is Espalier's.
        Keep("v1");
        string readme = T.ReadText(Path.Combine(home, "README.md")), built1 = CommitOf("tree", "v1") ?? "";
        bool first = built1.Length > 0 && Git("rev-parse", "build-1^{commit}") == built1 && Git("log", "-1", "--format=%s", built1) == "kept/v1: " + T.OneLine(Flow.LatestKept(a)!.Value.Why)
                     && readme.StartsWith(Repository.ReadmeMark) && readme.Contains("# kept") && readme.Contains("A tool that draws a maze.") && !readme.Contains("Make it round") && !readme.Contains("What you want built")
                     && readme.Contains("`build-1`") && readme.Contains("- To start it: `run it`") && (Git("ls-files") ?? "").Contains("README.md") && Said("with the tag build-1");
        T.WriteText(Path.Combine(home, "README.md"), "# Mine\n");
        Keep("v2");
        Check(first && Git("rev-parse", "build-2^{commit}") == CommitOf("tree", "v2") && T.ReadText(Path.Combine(home, "README.md")).StartsWith("# Mine") && (Git("status", "--porcelain", "--", "README.md") ?? "").StartsWith("M"),
            "a kept build is a commit of its own with a tag, and the folder's README is written from the owner's words and the build's record; a README the person made their own is never written again");
        Git("checkout", "-q", "--", "README.md");

        // The host: a repository with nothing in it but the default branch, and a tool that answers as the host's would.
        App.Git(machine, tmp, "init", "-q", "--bare", host);
        Git("remote", "add", "origin", host);
        Git("push", "-q", "origin", "main");
        var tool = Repository.Tool;
        var asked = new List<string>();
        Func<string[], (int Code, string Out, string Err)?> answers = _ => null;
        Repository.Tool = (_, _, args) => { asked.Add(string.Join(" ", args.Take(2)) + " " + string.Join(" ", args.Where(x => x.StartsWith("--") && x != "--json" && x != "--title" && x != "--body"))); return answers(args); };
        try { Hosted(a, home, host, Check, Git, Host, Keep, Build, CommitOf, Said, asked, f => answers = f); }
        finally { Repository.Tool = tool; }
    }
}
