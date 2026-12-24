using System.Text.Json;

namespace Espalier;

/// <summary>What lets building go on with nobody there: a branch of its own, work that gave up, and who decides.</summary>
static partial class SelfCheck
{
    static async Task Away(string tmp, string espalier, Action<bool, string> Check)
    {
        const string onMain = "C:/x is on main. Create a branch (git switch -c <name>) before editing files here.";
        App Made(string name, params string[] more)
        {
            string home = Path.Combine(tmp, name), dir = Path.Combine(home, App.StateFolder);
            T.Write(Path.Combine(dir, "app.md"), new[] { $"APP: {name}", "PACK: ../pack", "CODE: code" }.Concat(more));
            T.Write(Path.Combine(dir, "description.md"), new[] { "A tool that draws a maze." });
            T.Write(Path.Combine(dir, "roles.md"), new[] { "owner: Tester", "framer: s-opus", "ask: shape", "hold: cataloger" });
            return new App(espalier, home);
        }
        // Two tries that came to nothing, as a rule that keeps a branch from being written to makes them.
        void GaveUp(App x, string refused = "2 edits were not allowed: " + onMain)
        {
            foreach (string n in new[] { "0001", "0002" })
                T.Write(x.Rel($"calls/{n}-framer-app/call.md"), new[] { "ROLE: framer", "TARGET: app", "MODEL: s-opus", $"STARTED: {DateTimeOffset.Now.AddHours(-1):yyyy-MM-ddTHH:mm:sszzz}", $"REFUSED: {refused}", "RESULT: unusable: the reply holds no frame.md" });
        }
        List<Job> Given(App x) { var l = new List<Job>(); Flow.Ready(x, new List<string>(), gaveUp: l); return l; }

        // 47. A branch of its own. Nothing is asked of the person, and forgetting it does not leave the work stuck.
        var machine = new Machine(espalier);
        if (App.Git(machine, tmp, "--version") != null)
        {
            string? Git(App x, params string[] args) => App.Git(machine, x.Home, args);
            App Repo(string name, params string[] more)
            {
                var x = Made(name, more);
                Init(x);
                return x;
            }
            void Init(App x)
            {
                Git(x, "init", "-q");
                Git(x, "symbolic-ref", "HEAD", "refs/heads/main");
                foreach (var (key, value) in new[] { ("user.email", "selfcheck@example.invalid"), ("user.name", "Espalier self-check"), ("core.hooksPath", "no-hooks") }) Git(x, "config", key, value);
            }
            void Commit(App x, string what) { Git(x, "add", "--", "."); Git(x, "commit", "-q", "-m", what); }
            string? Put(App x) { using (x.Lock()) return Branch.Ensure(x); }

            // A new repository with no commit in it, on main, where two tries were refused. A run puts it right by itself.
            var fresh = Repo("branch-new");
            GaveUp(fresh);
            var before = Given(fresh);
            string why = before.Count == 1 ? Flow.WhyGaveUp(fresh.Calls(), before[0]) : "";
            var log = new StringWriter();
            await Scheduler.Run(fresh, 2, null, false, log);
            Check(before.Count == 1 && why.Contains("not allowed to write its files") && why.Contains("is on main") && Branch.Current(fresh.Home) == "espalier" && Branch.Named(fresh) == "espalier"
                  && log.ToString().Contains("a branch of its own, espalier") && T.Read(fresh.Rel("ledger.md")).Any(l => l.Contains("| espalier | - | app | app.md")) && fresh.Has("frame.md") && Given(fresh).Count == 0,
                "an application on the default branch is put on a branch of its own before a call is started, with nothing asked of the person, and what was refused there is tried again and goes through");

            // A branch that a person chose, and a repository whose work is to stay on main, are left alone.
            var chosen = Repo("branch-chosen");
            Git(chosen, "checkout", "-q", "-b", "trial");
            var stays = Repo("branch-stays", "BRANCH: main");
            var noGit = Made("branch-none");
            // The folder of the check itself may be in a repository of the person's, and then this says nothing.
            bool inNone = Branch.Current(tmp) == null;
            Check(Put(chosen) == null && Branch.Current(chosen.Home) == "trial" && Branch.Named(chosen).Length == 0 && Put(stays) == null && Branch.Current(stays.Home) == "main"
                  && (!inNone || Put(noGit) == null && Branch.Named(noGit).Length == 0),
                "a branch a person chose is left as it is, and so is main where app.md names it, and a folder in no repository");

            // A branch of the same name that is not this application's is left alone.
            var other = Repo("branch-other");
            Commit(other, "the start");
            Git(other, "branch", "espalier");
            string? numbered = Put(other);
            bool second = numbered != null && Branch.Current(other.Home) == "espalier-2" && Branch.Named(other) == "espalier-2";
            // Merged into main, and main went on: the branch goes on from there. Not merged: the work goes back to it.
            Commit(other, "work");
            Git(other, "checkout", "-q", "main");
            Git(other, "merge", "-q", "espalier-2");
            T.WriteText(Path.Combine(other.Home, "mine.txt"), "mine");
            Commit(other, "the person's own");
            string? merged = Put(other);
            bool forward = merged != null && Branch.Current(other.Home) == "espalier-2" && File.Exists(Path.Combine(other.Home, "mine.txt")) && Git(other, "rev-parse", "main") == Git(other, "rev-parse", "espalier-2");
            T.WriteText(other.Rel("frame.md"), "1. STATED: It draws a maze.");
            Commit(other, "more work");
            Git(other, "checkout", "-q", "main");
            bool gone = !other.Has("frame.md");
            string? back = Put(other);
            Check(second && forward && gone && back != null && back.Contains("went back to its own branch, espalier-2") && Branch.Current(other.Home) == "espalier-2" && other.Has("frame.md"),
                "a branch of the same name that is not the application's gets a number beside it; once merged, the branch goes on from main; and work on it that main does not have is gone back to");

            // Going to main takes the application out of the folder, where it was only ever on its own branch.
            var hidden = Made("branch-hidden");
            Directory.Move(hidden.Dir, hidden.Dir + "-kept");
            T.WriteText(Path.Combine(hidden.Home, "readme.txt"), "mine");
            Init(hidden);
            Git(hidden, "add", "readme.txt");
            Git(hidden, "commit", "-q", "-m", "the start");
            Directory.Move(hidden.Dir + "-kept", hidden.Dir);
            Put(hidden);
            Commit(hidden, "work");
            Git(hidden, "checkout", "-q", "main");
            bool away = !hidden.Has("app.md");
            var site = new Site(espalier);
            var opened = Ask.Respond(site, "POST", "/open", $"token=tok&folder={Uri.EscapeDataString(hidden.Home)}", "tok", new PageRuns());
            Check(away && hidden.Has("app.md") && Branch.Current(hidden.Home) == "espalier" && site.App?.Home == hidden.Home && opened.Location != null && Branch.GoBack(espalier, hidden.Home) == null,
                "an application whose branch is not the one checked out is found and opened: its branch is checked out again");
        }

        // What Claude Code did not allow is told from the call's own log, and only for edits.
        using var end = JsonDocument.Parse("""{"permission_denials":[{"tool_name":"Bash","tool_use_id":"a"},{"tool_name":"Write","tool_use_id":"b"},{"tool_name":"Edit","tool_use_id":"c"}]}""");
        using var none = JsonDocument.Parse("""{"permission_denials":[{"tool_name":"Bash","tool_use_id":"a"}]}""");
        Check(Callers.NotAllowed(end.RootElement, new() { ["a"] = "no shell here", ["b"] = onMain }) == "2 edits were not allowed: " + onMain && Callers.NotAllowed(none.RootElement, new()) == "",
            "edits that were not allowed are counted in a call, with the reason given, and a command that was not allowed is not");

        // 48. Work that gave up. The page says that building is stuck and why, a notice is sent once, and one button tries all of it again.
        var stuck = Made("stuck");
        GaveUp(stuck);
        var only = new HashSet<string> { "framer" };
        var sent = new List<string>();
        var look = Persistent.LookEvery;
        (Persistent.LookEvery, Persistent.Taken) = (TimeSpan.FromMilliseconds(50), s => { lock (sent) sent.Add(s); });
        var runs = new PageRuns();
        (string Status, string Type, string Content, string? Location) Get(string at) => Ask.Respond(stuck, "GET", at, "", "tok", runs);
        (string Status, string Type, string Content, string? Location) Post(string body) => Ask.Respond(stuck, "POST", "/work", "token=tok&at=%2Fnow&" + body, "tok", runs);
        async Task<bool> Soon(Func<bool> so)
        {
            for (int i = 0; i < 200; i++) { try { if (so()) return true; } catch (Exception e) when (e is IOException or EspalierError) { } await Task.Delay(25); }
            return false;
        }
        var going = Scheduler.Run(new App(espalier, stuck.Home), 2, only, false, TextWriter.Null, keep: new Persistent(stuck));
        bool rests = await Soon(() => Persistent.Now(stuck) is { Resting: true, GaveUp.Count: 1 });
        string front = Get("/now").Content, inFull = Get("/running").Content, board = Persistent.Status(stuck) ?? "";
        await Task.Delay(200);
        int notices; lock (sent) notices = sent.Count(s => s.Contains("building is stuck"));
        Check(rests && front.Contains("Building is stuck: 1 piece of work gave up") && front.Contains("not allowed to write its files") && front.Contains(">Try it again</button>") && front.Contains(">Pause</button>")
              && inFull.Contains("id=\"gave-up\"") && inFull.Contains("framer on app") && !inFull.Contains(Flow.StoppedAfter) && board.Contains("espalier retry") && notices == 1,
            "a run with nothing left but work that gave up says on every page that it is stuck, and why, with a button to try it again; a notice of it is sent once");
        var again = Post("do=again");
        bool done = await Soon(() => stuck.Has("frame.md") && Persistent.Now(stuck) is { Resting: true, GaveUp.Count: 0 });
        string after = Get("/now").Content;
        Check(again.Location == "/now?done=APP.told" && done && !after.Contains("Building is stuck") && !after.Contains("Try it again") && T.Read(stuck.Rel("ledger.md")).Any(l => l.Contains("asked for 1 piece of work that gave up to be tried again")),
            "work that gave up is tried again when the person asks for it, by the run that is going, and the page no longer says that it is stuck");

        // Tried again, a call that comes to nothing at once is started twice more and not over and over.
        var twice = Made("tried-again");
        GaveUp(twice);
        var replies = Callers.Script;
        Callers.Script = (_, _) => "";
        Owner.TryAgain(twice);
        using (var enough = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            await Scheduler.Run(new App(espalier, twice.Home), 2, only, false, TextWriter.Null, stop: enough.Token);
        Callers.Script = replies;
        Check(twice.Calls().Count == 4 && Given(twice).Count == 1, "what is tried again gets two tries, also where each comes to nothing within the same second");

        // 49. Who decides while the person is away: asked when building is started, and changed while it goes.
        bool waits = front.Contains("every question that changes what the application is comes to you");
        var told = Post("do=who&who=nothing");
        string roles = T.ReadText(stuck.Rel("roles.md")), now = Get("/now?done=APP.told").Content;
        bool wrong = Post("do=who&who=everyone").Content.Contains("Say who decides");
        Owner.Stop(stuck);
        await Task.WhenAny(going, Task.Delay(5000));
        (Persistent.LookEvery, Persistent.Taken) = (look, null);
        Check(waits && told.Location == "/now?done=APP.told" && roles.Contains("ask: nothing") && !roles.Contains("ask: shape") && now.Contains("While you are away, what comes up is decided for you.") && wrong
              && T.Read(stuck.Rel("ledger.md")).Any(l => l.Contains("chose who decides while they are away: ask: nothing")) && going.IsCompleted,
            "the page says who decides while the person is away, and changes it in roles.md, with a line in the ledger");
        var fresh49 = Made("who-decides");
        var runs49 = new PageRuns { Roles = true, Answering = new() { "answer-writer" } };
        string panel = Ask.Respond(fresh49, "GET", "/now", "", "tok", runs49).Content;
        var begun = Ask.Respond(fresh49, "POST", "/work", "token=tok&at=%2Fnow&do=start&who=critical&until=", "tok", runs49);
        runs49.Persisting = null; runs49.Every = false;
        string later = Ask.Respond(fresh49, "GET", "/now", "", "tok", runs49).Content;
        Check(panel.Contains("name=\"who\" value=\"nothing\" checked") && !panel.Contains("value=\"shape\" checked") && begun.Location == "/now?done=APP.build" && fresh49.Asks == "critical" && later.Contains("name=\"who\" value=\"critical\" checked"),
            "starting building asks who decides while the person is away, with the choice that keeps nothing waiting ticked until they have chosen, and what they chose from then on");

        // 50. What is being worked on. A point or an issue is said to be worked on only while a call is running on it.
        T.Write(stuck.Rel("issues/I0001.md"), new[] { "ISSUE: I0001", "ABOUT: A door has a gap.", "FOUND BY: examiner on stuck", "ON: doors", "WEIGHT: serious", "TO FIX: Close it.", "STATE: fix" });
        T.Write(stuck.Rel("tree/doors/spec.md"), new[] { "PIECE: doors", "STATE: ready", "PURPOSE: Doors." });
        string waiting = Get("/I0001").Content;
        T.Write(stuck.Rel("calls/0009-builder-doors/call.md"), new[] { "ROLE: builder", "TARGET: tree/doors", "MODEL: s-opus", $"STARTED: {T.Now()}", $"NOTE: launched by process {Environment.ProcessId}", "RESULT: running" });
        string worked = Get("/I0001").Content;
        Check(waiting.Contains("It is to be fixed, as serious. No call is on it at the moment.") && !waiting.Contains("being fixed now") && worked.Contains("It is being fixed now, as serious."),
            "an issue is said to be fixed now only while a call is running on a piece it names, and to be fixed otherwise");
    }
}
