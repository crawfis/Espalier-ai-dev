namespace Espalier;

/// <summary>A new build of the whole application, asked for on the page once a build has been kept.</summary>
static partial class SelfCheck
{
    static void NewBuildAsked(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "rebuilt");
        void W(string file, params string[] lines) => T.Write(Path.Combine(home, App.StateFolder, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        W("app.md", "APP: rebuilt", "PACK: ../pack", "CODE: code");
        W("description.md", "A tool that draws a maze.");
        W("roles.md", "owner: Tester", "framer: s-opus", "decomposer: s-opus", "builder: s-opus", "comparer: s-opus", "examiner: s-codex", "triage: s-opus", "answer-writer: s-small", "ask: nothing", "hold: cataloger");
        var a = new App(espalier, home);
        Node N(string piece) => new(a, piece == "tree" ? "tree" : "tree/" + piece);
        foreach (string f in new[] { "frame.md", "survey.md", "architecture.md" }) W(f, "Written by hand.");
        W("outfit.md", "OUTFIT: rebuilt", "AFTER SURVEY: yes");
        var day = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        int hour = 0;
        void Build(string piece, string version, params string[] more)
        {
            var x = N(piece);
            x.WriteVersion(version, new List<string> { $"VERSION: {x.Piece}/{version}", "BUILT BY: s-opus", "RAN: built and ran on one maze", $"{Node.RefersTo}: src", $"BUILT AT: {day.AddHours(++hour):o}" }.Concat(more).ToList());
            T.WriteText(Path.Combine(x.CodeDir(version), "Piece.cs"), $"// {piece} {version}\n");
            T.Set(x.L, "CHOSEN", $"{x.Piece}/{version}");
            x.Set("STATE", "chosen");
        }
        void Spec(string piece, params string[] uses) =>
            T.Write(N(piece).SpecPath, new[] { $"PIECE: {(piece == "tree" ? "rebuilt" : piece)}", "STATE: bound", $"PURPOSE: Be {piece}.", $"OFFERS: what {piece} gives" }.Concat(uses).Append("SETS: 1 version : by hand"));
        void Settle(string piece) { var x = N(piece); x.Set(Flow.Tried, $"{x.Chosen} E0001 faults 0"); }
        List<Job> Ready() => Flow.Ready(a, new List<string>());
        Spec("tree", "USES: piece floor : all", "USES: piece house : all");
        Spec("floor");
        Spec("house", "USES: piece floor : what it stands on");
        foreach (string p in new[] { "floor", "house", "tree" }) Build(p, "v1");
        Flow.TidySrc(a);
        foreach (string p in new[] { "floor", "house" }) Settle(p);
        N("tree").Set("EXAMINED", "rebuilt/v1 E0001 faults 0");
        Flow.Tidy(a);

        // The page starts no program here: what would start a run only says it is there.
        var starts = Ask.StartsRun;
        Ask.StartsRun = (_, _) => () => true;
        var building = new PageRuns { Roles = true, Every = true };
        string Get(PageRuns r, string at) => Ask.Respond(new App(espalier, home), "GET", at, "", "tok", r).Content;
        var post = (PageRuns r, string what) => Ask.Respond(new App(espalier, home), "POST", "/work", $"token=tok&do={what}&at=%2Fnow", "tok", r);

        // 96. Beside the build to try, the page says what has been built since, and offers a new build. Where the build
        // holds all that is built it says nothing, and nothing can be asked for.
        string level = Get(building, "/now");
        var refused = post(building, "newbuild");
        Build("floor", "v2", $"{Node.CallersSee}: NOTHING");
        Flow.TidySrc(a);
        Settle("floor");
        var later = a.NewIssue("The house leans a little.", "examiner on house", "", new[] { "house" }, "", "");
        T.Set(later.L, "WEIGHT", "minor"); later.Set("STATE", "later");
        string now = Get(building, "/now"), tryIt = Get(building, "/try");
        bool notYet = Ready().All(j => j.Target != "tree") && N("tree").State == "chosen";
        Check(Flow.LatestKept(a)?.Version == "rebuilt/v1" && !level.Contains("id=\"new-build\"") && refused.Content.Contains("so a new build would be the same") && !a.Has(NewBuild.AskedFile)
              && now.Contains("1 piece has been built again since, and this build does not hold it: <a href=\"/pieces/floor\">floor</a>.") && now.Contains("<button>Make a new build</button>")
              && now.Contains("It is made once the work in hand is done, before the issues kept for later.") && tryIt.Contains("<button>Make a new build</button>") && !now.Contains("published") && notYet,
            "beside a kept build the page says which pieces were built again since and that the build does not hold them, on Now and on Try it, and offers a new build; " +
            "where nothing was built again it says nothing and refuses one, and until one is asked for the application is not assembled again");

        // 97. A new build that was asked for. Any run then assembles the application again, before the issues kept for
        // later, and the asking is over once a later build is kept.
        var asked = post(building, "newbuild");
        var request = NewBuild.Asked(a);
        string waiting = Get(building, "/now");
        string? went = Flow.WhenQuiet(a);
        bool assembles = Ready().Any(j => j is { Role: "builder", Target: "tree" }) && N("tree").State == "bound" && new Issue(a, later.Id).State == "later";
        Build("tree", "v2");
        N("tree").Set("EXAMINED", "rebuilt/v2 E0002 faults 0");
        string examined = Get(building, "/now");
        Flow.Tidy(a);
        string kept = Get(building, "/now");
        Check(asked.Status.StartsWith("303") && request is { Since: "rebuilt/v1", By: "Tester" or { Length: > 0 } } && waiting.Contains("<b>A new build is asked for</b>") && waiting.Contains("Do not make it</button>")
              && (went ?? "").StartsWith("A new build was asked for") && assembles && examined.Contains("rebuilt/v2 has been put together and is being examined")
              && Flow.LatestKept(a)?.Version == "rebuilt/v2" && !a.Has(NewBuild.AskedFile) && !kept.Contains("id=\"new-build\""),
            "a new build asked for on the page is recorded in the state with who asked; a run without --publish then sets the application aside and assembles it from what is chosen now, " +
            "before the issues kept for later, and once the new build is kept the asking is over and the page says no more of it");

        // 98. Asked for while nothing builds, building starts for it and ends when the build is kept. Taken back, no
        // build is made.
        Build("house", "v2", $"{Node.CallersSee}: NOTHING");
        Flow.TidySrc(a);
        Settle("house");
        var idle = new PageRuns { Roles = true };
        string offered = Get(idle, "/now");
        var begun = post(idle, "newbuild");
        bool started = idle.Persisting == "kept" && NewBuild.Asked(a) is { Since: "rebuilt/v2" };
        var back = post(building, "nobuild");
        // Without the asking, a quiet run goes on to the issue kept for later, and leaves the application as it is.
        string? quiet = Flow.WhenQuiet(a);
        Check(offered.Contains("Building starts for it, and pauses once the new build is kept.") && begun.Status.StartsWith("303") && started && back.Status.StartsWith("303") && !a.Has(NewBuild.AskedFile)
              && (quiet ?? "").Contains("issues kept for later") && N("tree").State == "chosen" && Ready().All(j => j.Target != "tree"),
            "a new build asked for while nothing is being built starts building until that build is kept; taken back, the application is left as it was assembled and the issues kept for later are taken up as before");

        // 99. New builds made by themselves. A line of roles.md says when: whenever pieces have changed, after so many
        // hours, or at a time of day. A run then asks for one as a person would, and not again at once where it was taken back.
        new Issue(a, later.Id).Set("STATE", "dropped");
        Build("house", "v3", $"{Node.CallersSee}: NOTHING");
        Flow.TidySrc(a);
        Settle("house");
        Flow.Tidy(a);
        var read = new[] { "every 3h", "every 90 minutes", "at 02:00", "at 2:30", "when quiet", "when asked", "at 25:00", "now and then", "" }.Select(w => NewBuild.Read(w).Line).ToList();
        bool unset = NewBuild.Setting(a).Kind == "asked" && !NewBuild.Due(a, DateTimeOffset.Now.AddYears(1));
        var set = Ask.Respond(new App(espalier, home), "POST", "/work", "token=tok&do=builds&when=every&hours=3&at=%2Fnow", "tok", building);
        var tooOften = Ask.Respond(new App(espalier, home), "POST", "/work", "token=tok&do=builds&when=every&hours=0.5&at=%2Fnow", "tok", building);
        a.RereadSeats(always: true);
        // A new build was asked for after this one a moment ago, and taken back: the time is counted from then.
        var built = DateTimeOffset.Now;
        bool early = !NewBuild.Due(a, built.AddHours(2)), late = NewBuild.Due(a, built.AddHours(3.1));
        string? made = NewBuild.OnSetting(a, built.AddHours(4));
        var bySetting = NewBuild.Asked(a);
        string? again = NewBuild.OnSetting(a, built.AddHours(8));
        string settingPage = Get(building, "/now");
        NewBuild.TakeBack(a, "Tester");
        // Taken back just now: not asked for again until three hours from now.
        bool rested = !NewBuild.Due(a, DateTimeOffset.Now.AddHours(1)) && NewBuild.Due(a, DateTimeOffset.Now.AddHours(4));
        NewBuild.Set(a, new NewBuild.Timing("at", At: new TimeSpan(2, 0, 0)), "Tester");
        var tonight = new DateTimeOffset(DateTime.Today.AddDays(1).AddHours(1), DateTimeOffset.Now.Offset);
        bool nightly = !NewBuild.Due(a, tonight) && NewBuild.Due(a, tonight.AddHours(2)) && T.Read(a.Rel("roles.md")).Count(l => l.StartsWith("new build:")) == 1;
        NewBuild.Set(a, new NewBuild.Timing("quiet"), "Tester");
        string? always = NewBuild.OnSetting(a, DateTimeOffset.Now);
        string quietPage = Get(building, "/now");
        Check(read.SequenceEqual(new[] { "every 3h", "every 90m", "at 02:00", "at 02:30", "when quiet", "when asked", "when asked", "when asked", "when asked" }) && unset
              && set.Status.StartsWith("303") && tooOften.Content.Contains("a number from 1 to 168") && early && late && (made ?? "").Contains("new builds are made every 3 hours")
              && bySetting is { By: NewBuild.BySetting, Since: "rebuilt/v2" } && again == null
              && settingPage.Contains("<summary>New builds are made every 3 hours, where pieces have been built again</summary>") && settingPage.Contains("Do not make it</button>")
              && rested && nightly && always != null && quietPage.Contains("<b>A new build is asked for</b>") && !quietPage.Contains("Do not make it</button>")
              && quietPage.Contains("<summary>New builds are made whenever pieces have been built again and the work in hand is done</summary>"),
            "a line of roles.md, set on the page, says when new builds are made by themselves: whenever pieces have been built again, after so many hours, or at a time of day; " +
            "a run then asks for one as a person would, once, counted from when the kept build was assembled or one was last asked for, so one that was taken back is not asked for again at once; without the line none is");
        Ask.StartsRun = starts;
    }
}
