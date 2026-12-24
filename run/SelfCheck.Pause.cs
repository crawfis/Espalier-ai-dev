namespace Espalier;

/// <summary>A pause that ends by itself: in a run of its own, and where the page itself is what builds.</summary>
static partial class SelfCheck
{
    static async Task Paused(string tmp, string espalier, Action<bool, string> Check)
    {
        App Made(string name)
        {
            string home = Path.Combine(tmp, name), dir = Path.Combine(home, App.StateFolder);
            T.Write(Path.Combine(dir, "app.md"), new[] { $"APP: {name}", "PACK: ../pack", "CODE: code" });
            T.Write(Path.Combine(dir, "description.md"), new[] { "A tool that draws a maze." });
            T.Write(Path.Combine(dir, "roles.md"), new[] { "owner: Tester", "framer: s-opus", "stand-in: s-opus", "answer-writer: s-small", "pushback: s-small", "ask: nothing", "hold: cataloger" });
            return new App(espalier, home);
        }
        void Point(App x, string id) => T.Write(x.Rel($"points/{id}/point.md"), new[] { $"POINT: {id}", "RAISED BY: framer on app", $"ABOUT: Question {id}?", "FOR: owner", "INTERRUPT: no",
            $"PROPOSED: As proposed for {id}.", "LEVEL: shape", "ROUTE: ask", $"RULE NOW: As proposed for {id}.", "STATE: open", "", $"Question {id}?", "(a) As proposed.", "(b) Otherwise." });
        async Task<bool> Soon(Func<bool> so)
        {
            for (int i = 0; i < 400; i++) { try { if (so()) return true; } catch (Exception e) when (e is IOException or UnauthorizedAccessException or EspalierError) { } await Task.Delay(25); }
            return false;
        }
        string Refused(Action does) { try { does(); return ""; } catch (EspalierError e) { return e.Message; } }
        var (look, read) = (Persistent.LookEvery, Persistent.ReadEvery);
        (Persistent.LookEvery, Persistent.ReadEvery, Persistent.Taken) = (TimeSpan.FromMilliseconds(50), TimeSpan.Zero, _ => { });

        // 51. A run is paused until a time. What the stand-in would take waits, and what a person says is read back.
        var app = Made("paused");
        string pause = app.Rel(Persistent.PauseFile), far = $"{DateTimeOffset.Now.AddDays(2):yyyy-MM-dd} 07:00";
        string none = Refused(() => Owner.Pause(app, far, "Tester"));
        // One left behind by a run that was cut off does not hold up the next.
        T.Write(pause, new[] { $"UNTIL: {DateTimeOffset.Now.AddDays(2):yyyy-MM-ddTHH:mm:sszzz}" });
        var log = new StringWriter();
        var only = new HashSet<string> { Flow.StandInName, "answer-writer", "pushback" };
        var run = Scheduler.Run(new App(espalier, app.Home), 4, only, false, TextWriter.Synchronized(log), keep: new Persistent(app));
        bool fresh = await Soon(() => Persistent.Now(app) is { Resting: true, Paused: null }) && !File.Exists(pause);
        string said = Owner.Pause(app, far, "Tester"), wrong = Refused(() => Owner.Pause(app, "kept", "Tester"));
        bool paused = await Soon(() => T.ReadText(app.Rel("run.md")).Contains("WHY: It is paused until"));
        Point(app, "P0001");
        Point(app, "P0002");
        Owner.Answer(app, new Point(app, "P0002"), "(b)", "Tester");
        bool mine = await Soon(() => new Point(app, "P0002").Last is { Status: "read back" });
        await Task.Delay(300);
        bool waits = new Point(app, "P0001").Last == null && !run.IsCompleted;
        Check(none.Contains("None is going") && fresh && said.StartsWith($"Paused until {far}.") && wrong.Contains("--until takes a time") && !wrong.Contains("or kept") && paused && mine && waits
              && (Persistent.Status(app) ?? "").Contains($"It is paused until {far}"),
            "a persistent run that is paused until a time stays, and starts nothing until then but what deals with a person's own answers; a pause left behind by an earlier run does not hold up the next");

        // The page says so, on every view, and has it go on at once.
        var runs = new PageRuns { Beside = true };
        string Get(string at) => Ask.Respond(app, "GET", at, "", "tok", runs).Content;
        (string Status, string Type, string Content, string? Location) Post(string body) => Ask.Respond(app, "POST", "/work", "token=tok&at=%2Fnow&" + body, "tok", runs);
        string front = Get("/now"), inFull = Get("/running");
        string past = Post("do=pause&until=time&time=2020-01-01T07%3A00").Content, blank = Post("do=pause&until=time&time=").Content;
        bool still = File.Exists(pause);
        var moved = Post($"do=pause&until=time&time={DateTimeOffset.Now.AddDays(3):yyyy-MM-dd}T08%3A30");
        bool later = await Soon(() => T.ReadText(app.Rel("run.md")).Contains($"paused until {DateTimeOffset.Now.AddDays(3):yyyy-MM-dd} 08:30"));
        var goes = Post("do=resume");
        bool on = await Soon(() => new Point(app, "P0001").Last is { ByStandIn: true });
        string after = Get("/now");
        Check(front.Contains("Paused until ") && front.Contains(">Resume now</button>") && !front.Contains("<summary>Pause</summary>") && front.Contains("While you are away") && inFull.Contains("<summary>Change when it goes on</summary>")
              && inFull.Contains("This page can be closed, and that window cannot") && past.Contains("has already passed") && blank.Contains("Say until when") && still && moved.Location == "/now?done=APP.told" && later
              && goes.Location == "/now?done=APP.told" && on && !File.Exists(pause) && !after.Contains("Paused until ") && after.Contains("<summary>Pause</summary>") && after.Contains("type=\"datetime-local\""),
            "the page says until when building is paused, changes that, and has it go on at once; a time that is missing or has passed changes nothing");

        // It goes on by itself once the time has come.
        T.Write(pause, new[] { $"UNTIL: {DateTimeOffset.Now.AddSeconds(2):yyyy-MM-ddTHH:mm:sszzz}" });
        bool again = await Soon(() => Persistent.Now(app)?.Paused != null && T.ReadText(app.Rel("run.md")).Contains("WHY: It is paused until"));
        Point(app, "P0003");
        await Task.Delay(200);
        bool held = new Point(app, "P0003").Last == null;
        bool itself = await Soon(() => new Point(app, "P0003").Last is { ByStandIn: true });
        Check(again && held && itself && !File.Exists(pause) && log.ToString().Contains("  note    The pause is over, and the run goes on."),
            "a pause ends by itself at its time, and what waited is started then");

        // Paused, it can still be ended. With no time a pause ends it, as before.
        Owner.Pause(app, far, "Tester");
        await Soon(() => T.ReadText(app.Rel("run.md")).Contains("WHY: It is paused until"));
        var ends = Post("do=pause&until=");
        bool ended = await Task.WhenAny(run, Task.Delay(10000)) == run;
        // A run that is to end first would not go on again.
        T.Write(app.Rel("run.md"), new[] { "RUN: going since then, until 2099-01-01 07:00", $"PROCESS: {Environment.ProcessId}", "STATE: working" });
        string tooLate = Refused(() => Owner.Pause(app, "2099-01-01 07:00", "Tester"));
        bool inTime = Owner.Pause(app, "2099-01-01 06:59", "Tester").StartsWith("Paused until");
        File.Delete(app.Rel("run.md"));
        File.Delete(pause);
        Check(ends.Location == "/now?done=APP.pause" && ended && tooLate.Contains("would not go on again") && inTime && Owner.Resume(app).StartsWith("No run is paused"),
            "a run that is paused until a time can still be ended; one that is to end before that time is not paused until it");

        // 52. Where the page itself is what builds, it goes on by itself as well, for as long as it is open.
        var own = Made("page-paused");
        using var close = new CancellationTokenSource();
        var builds = new PageRuns { Roles = true, Every = true, Answering = new() { "answer-writer" }, Closing = close.Token };
        var asked = Ask.Respond(own, "POST", "/work", $"token=tok&at=%2Fnow&do=pause&until=time&time={far.Replace(' ', 'T').Replace(":", "%3A")}", "tok", builds);
        string shown = Ask.Respond(own, "GET", "/running", "", "tok", builds).Content;
        bool off = !builds.Every && builds.Paused != null && builds.Only()!.SetEquals(builds.Answering);
        builds.Paused = new Pausing(DateTimeOffset.Now.AddSeconds(1));
        var console = Console.Out;
        Console.SetOut(TextWriter.Null);
        var page = Ask.OwnRun(own, builds);
        await Task.Delay(300);
        bool quiet = own.Calls().Count == 0;
        bool framed = await Soon(() => own.Has("frame.md") && builds.Every && builds.Paused == null);
        close.Cancel();
        await Task.WhenAny(page, Task.Delay(10000));
        Console.SetOut(console);
        Check(asked.Location == "/now?done=APP.told" && shown.Contains("Leave this page open: it is what builds.") && shown.Contains(">Resume now</button>") && off && quiet && framed,
            "where the page itself builds, a pause until a time ends by itself too");
        (Persistent.LookEvery, Persistent.ReadEvery, Persistent.Taken) = (look, read, null);
    }
}
