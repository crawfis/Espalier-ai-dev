using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// Whether the application is being built, and the one switch for it. Building belongs to the application and not to the
/// page: it goes on in a run of its own, and opening or closing the page changes nothing. While nothing builds, the page
/// itself runs the roles that deal with the person's questions and answers.
/// </summary>
static partial class Ask
{
    /// <summary>
    /// Starts a persistent run that goes on after the page is closed, and gives back a way to ask whether it is still
    /// there. The self-check puts its own here, so that no program is started.
    /// </summary>
    public static Func<App, string, Func<bool>> StartsRun = InItsOwnWindow;

    /// <summary>How long a run may take to say it has begun. It reads the whole state first.</summary>
    static readonly TimeSpan BeginsWithin = TimeSpan.FromSeconds(30);

    /// <summary>Whether the page can start such a run here. A program started from a console ends with it, except in a window of its own.</summary>
    static bool CanPersist => OperatingSystem.IsWindows() || StartsRun != InItsOwnWindow;

    /// <summary>"espalier run --persist" in a console window of its own, which closing the page does not close. It opens out of the way.</summary>
    static Func<bool> InItsOwnWindow(App a, string until)
    {
        var p = InAWindow(a.Home, true, new[] { "run", "--persist", "--root", a.Root, "--app", a.Home }.Concat(until.Length > 0 ? new[] { "--until", until } : Array.Empty<string>()).ToArray());
        return () => !p.HasExited;
    }

    /// <summary>Starts this program again with other arguments, in a console window of its own.</summary>
    static Process InAWindow(string folder, bool small, params string[] args)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath ?? "dotnet") { UseShellExecute = true, WorkingDirectory = folder, WindowStyle = small ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Normal };
        // Started as "dotnet espalier.dll", or as a program by its own name.
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "espalier.dll"));
        foreach (string s in args) start.ArgumentList.Add(s);
        return Process.Start(start) ?? throw new EspalierError("The program could not be started.");
    }

    // ---------- what the page runs, beside or in place of another run ----------

    /// <summary>
    /// What the page runs for as long as it is open. Only one run goes in an application. While another goes, the page
    /// only records, and takes the questions and answers up again once that one has ended. When building is started, the
    /// page's own run starts no new call, lets the running ones finish, and makes way.
    /// </summary>
    public static async Task<int> OwnRun(App a, PageRuns r)
    {
        // Opened to record only, it runs nothing at any time.
        bool runs = r.Roles || r.Beside, failed = false;
        Func<bool>? there = null;
        for (; ; )
        {
            if (r.Beside)
            {
                // Its lock is tried last: a run that is only starting could be kept from taking it.
                while (!r.Closing.IsCancellationRequested && (there?.Invoke() == true || Status(a) != null || RunGoing(a))) await Look(r);
                there = null;
                // As it starts, a run marks what this program left running as cut off. So none may be running, and none is started meanwhile.
                r.Taking = true;
                await Finished(a, r);
                if (r.Closing.IsCancellationRequested) return 0;
                (r.Beside, r.Roles) = (false, runs);
            }
            using var own = CancellationTokenSource.CreateLinkedTokenSource(r.Closing);
            var going = runs ? Scheduler.Run(a, 6, r.Only(), false, Console.Out, null, true, own.Token, heedStop: false, scope: r.Only) : null;
            r.Taking = false;
            if (failed) r.Persisting = null;
            failed = false;
            while (going?.IsCompleted != true && r.Persisting == null && !r.Closing.IsCancellationRequested)
            {
                await Look(r);
                // "espalier stop" in a console, while this page is what builds.
                if (runs && StopAsked(a))
                    try { File.Delete(a.Rel(Scheduler.StopFile)); (r.Every, r.Paused) = (false, null); } catch (IOException) { }
                // A pause of the page's own building is over.
                if (r.Paused is { } pause && DateTimeOffset.Now >= pause.Until) (r.Every, r.Paused) = (true, null);
            }
            if (going?.IsCompleted != true) await Finished(a, r);
            own.Cancel();
            int code = 0;
            // Someone started a run from a console in between. That one goes, and the page records only.
            try { if (going != null) code = await going; }
            catch (EspalierError) when (RunGoing(a)) { (r.Roles, r.Beside, r.Every, r.Persisting) = (false, true, false, null); continue; }
            if (r.Closing.IsCancellationRequested || r.Persisting == null) return code;
            // When the other run does not begin, the page goes on as it was.
            there = await Begin(a, r);
            failed = there == null;
        }
    }

    /// <summary>Until the next look, or until the page closes.</summary>
    static async Task Look(PageRuns r)
    {
        try { await Task.Delay(Persistent.LookEvery, r.Closing); } catch (OperationCanceledException) { }
    }

    /// <summary>Waits until no call that this page started is running. Twice in a row, since a call may be about to say it has begun.</summary>
    static async Task Finished(App a, PageRuns r)
    {
        for (int quiet = 0; quiet < 2 && !r.Closing.IsCancellationRequested;)
        {
            await Look(r);
            using (a.Lock()) quiet = a.Calls().Any(RunningHere) ? 0 : quiet + 1;
        }
    }

    /// <summary>Starts the run that builds. Gives back a way to ask whether it is still there, or null when it did not begin.</summary>
    static async Task<Func<bool>?> Begin(App a, PageRuns r)
    {
        string why = "";
        try
        {
            var there = StartsRun(a, r.Persisting ?? "");
            var clock = Stopwatch.StartNew();
            bool begun;
            // It is asked by what the run writes. To try the lock that a run holds could keep this one from taking it.
            while (!(begun = Status(a) != null) && there() && clock.Elapsed < BeginsWithin && !r.Closing.IsCancellationRequested) await Task.Delay(100);
            // One that is slow to read a large state is there all the same.
            if (begun || there())
            {
                (r.Roles, r.Beside, r.Every, r.Persisting) = (false, true, false, null);
                return there;
            }
        }
        catch (Exception e) when (e is EspalierError or InvalidOperationException or IOException or System.ComponentModel.Win32Exception) { why = " " + e.Message; }
        r.NotBegun = $"Building did not start.{why} To see why, start it from a console: espalier run --persist";
        return null;
    }

    // ---------- the switch ----------

    /// <summary>
    /// A person starts the building, pauses it, or has it go on. Until says when what they start is to end by itself: for
    /// building at a time, once a build is kept, or empty for when it is paused; for a pause at a time, or empty for when
    /// building is started again.
    /// </summary>
    static string Switch(App a, PageRuns r, Func<string, string> one)
    {
        string back = Regex.IsMatch(one("at"), @"^/(?!/)[\w./%-]*\z") ? one("at") : "/running";
        if (one("do") == "who")
        {
            Owner.WhoDecides(a, one("who"), By);
            r.Told = $"From now on, while you are away, {Deciding(a)}.";
            return $"{back}?done=APP.told";
        }
        if (one("do") == "again")
        {
            r.Told = Owner.TryAgain(a, By);
            return $"{back}?done=APP.told";
        }
        if (one("do") == "builds")
        {
            var when = one("when") switch
            {
                "quiet" => new NewBuild.Timing("quiet"),
                "every" => double.TryParse(one("hours"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double hours) && hours is >= 1 and <= 168
                    ? new NewBuild.Timing("every", Every: TimeSpan.FromHours(hours)) : throw new EspalierError("Say every how many hours: a number from 1 to 168."),
                "at" => TimeSpan.TryParseExact(one("time"), "hh\\:mm", System.Globalization.CultureInfo.InvariantCulture, out var time)
                    ? new NewBuild.Timing("at", At: time) : throw new EspalierError("Say at what time of day new builds are made."),
                _ => new NewBuild.Timing("asked"),
            };
            r.Told = NewBuild.Set(a, when, By);
            return $"{back}?done=APP.told";
        }
        if (one("do") == "nobuild")
        {
            r.Told = NewBuild.TakeBack(a, By);
            return $"{back}?done=APP.told";
        }
        // A new build of the whole application. Where it is being built already, or is paused, asking is all there is to do.
        bool whole = one("do") == "newbuild";
        if (whole && Building(a, r).Do is var does && does != "start")
        {
            r.Told = NewBuild.Ask(a, By) + (does == "resume" ? " It is made once building goes on and the work in hand is done." : " It is made once the work in hand is done.");
            return $"{back}?done=APP.told";
        }
        if (r.Persisting != null) throw new EspalierError("Building is just being started. It can be paused once it has begun.");
        if (one("do") == "pause")
        {
            if (r.Roles && !r.Every && r.Paused == null || !r.Roles && !RunGoing(a)) throw new EspalierError("Nothing is being built, so there is nothing to pause.");
            if (one("until") == "time")
            {
                string to = one("time") is { Length: > 0 } given ? given : throw new EspalierError("Say until when it is to be paused.");
                var at = Persistent.When(to, DateTimeOffset.Now, orKept: false);
                if (r.Roles) (r.Paused, r.Every) = (new Pausing(at), false);
                else Owner.Pause(a, to, By);
                r.Told = $"Building is paused until {When(at)}, and then goes on by itself. The calls that are running finish, and your own answers are still dealt with.";
                return $"{back}?done=APP.told";
            }
            if (r.Roles) (r.Every, r.Paused) = (false, null);
            else Owner.Stop(a, By);
            return $"{back}?done=APP.pause";
        }
        if (one("do") == "resume")
        {
            bool own = r.Roles && r.Paused != null;
            if (own) (r.Every, r.Paused) = (true, null);
            r.Told = own ? "The run goes on now." : Owner.Resume(a);
            return $"{back}?done=APP.told";
        }
        if (r.Every && r.Roles || !r.Roles && RunGoing(a)) throw new EspalierError("It is being built already.");
        // What it cannot read as a time is refused here, where the person sees it.
        string until = whole ? CanPersist ? "kept" : "" : one("until") == "time" ? one("time") is { Length: > 0 } t ? t : throw new EspalierError("Say at what time it is to pause.") : one("until");
        _ = new Persistent(a, until);
        if (!CanPersist && !r.Roles) throw new EspalierError("This page was opened to record only. Start it from a console: espalier run --persist");
        // To go on until there is a build to try, where one has been kept already, is to ask for a new one.
        if (whole || until == "kept" && NewBuild.Asked(a) == null && NewBuild.SomethingToMake(a)) NewBuild.Ask(a, By);
        if (one("who").Length > 0) Owner.WhoDecides(a, one("who"), By);
        // Whoever starts it wants all of it done, so what gave up before is tried again.
        Owner.TryAgain(a, By);
        (r.NotBegun, r.Paused) = (null, null);
        if (CanPersist) r.Persisting = until;
        else r.Every = true;
        return $"{back}?done=APP.build";
    }

    /// <summary>The running calls are being left to finish, and no new one starts.</summary>
    static bool StopAsked(App a) => File.Exists(a.Rel(Scheduler.StopFile));

    /// <summary>
    /// Whether the application is being built, in a few words, and what the switch does now: start, pause, resume, or
    /// nothing while it is changing over. No words at all while there is nothing to build.
    /// </summary>
    static (string Kind, string Words, string Do) Building(App a, PageRuns r)
    {
        if (r.Persisting != null) return ("turning", "Building is about to start", "");
        if (r.Roles && r.Every) return ("on", "Building", "pause");
        if (r.Roles && r.Paused is { } own) return ("paused", $"Paused until {When(own.Until)}", "resume");
        var now = r.Roles ? null : Now(a);
        if (now != null || !r.Roles && RunGoing(a))
            return StopAsked(a) ? ("turning", "Pausing, once the running calls have finished", "")
                : now is not { } n ? ("on", "Building, from another console", "pause")
                : n.Paused is { } until ? ("paused", $"Paused until {When(until)}", "resume")
                : !n.Resting ? ("on", "Building", "pause")
                : n.GaveUp.Count > 0 ? ("stuck", $"Building is stuck: {Persistent.Gave(n.GaveUp.Count)} up", "pause")
                : n.On.Any(x => x.StartsWith("you:")) ? ("waits", "Building waits for you", "pause")
                : ("waits", "Building, with nothing ready now", "pause");
        return Unstarted(a) ? ("", "", "") : ("off", "Not building", "start");
    }

    /// <summary>
    /// The switch, at the top right of every page, and below it what kept building from starting, or what gave up. To
    /// start it opens on what only the person can say: who decides while they are away, and when it is to pause. To pause
    /// it opens on when it is to go on.
    /// </summary>
    static string BuildSwitch(App a, PageRuns r, string token)
    {
        var (kind, words, act) = Building(a, r);
        string dot = $"<i aria-hidden=\"true\"></i><span role=\"status\">{words}</span>";
        string says = kind.Length == 0 ? ""
            : act == "start" ? $"<div class=\"work {kind}\">{dot}{StartPanel(a, token)}</div>"
            : act == "pause" ? $"<div class=\"work {kind}\">{dot}<details class=\"begin quiet\" id=\"pause\"><summary>Pause</summary>\n{PauseForm(token, CanGoOn(a, r), null)}</details></div>"
            : $"<form method=\"post\" action=\"/work\" class=\"work {kind}\">{Hidden(token)}{ComesBack}{dot}{(act == "resume" ? "<button name=\"do\" value=\"resume\" class=\"quiet\">Resume now</button>" : "")}</form>";
        var gaveUp = act == "pause" && !r.Roles && Now(a) is { } n ? n.GaveUp : new();
        return says + "</header>\n" + (r.NotBegun is { } not ? $"<div class=\"banner problem\"><p>{E(not)}</p></div>\n" : "") +
               (gaveUp.Count == 0 ? "" : $"<div class=\"banner problem\" role=\"status\"><p><b>{(kind == "stuck" ? "Building is stuck. " : "")}{Persistent.Gave(gaveUp.Count)} up,</b> after two tries{(gaveUp.Count > 1 ? " each" : "")}.{(kind == "stuck" ? "" : " The rest goes on.")} " +
                   $"<a href=\"/running#gave-up\">See which</a></p>\n{Reasons(gaveUp)}<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "again"))}{ComesBack}<button>Try {(gaveUp.Count > 1 ? "it all" : "it")} again</button></form></div>\n");
    }

    /// <summary>Why work gave up: each reason once, with how much of it that was, the most common first.</summary>
    static string Reasons(List<(string Job, string Why)> gaveUp)
    {
        var why = gaveUp.GroupBy(g => g.Why).OrderByDescending(g => g.Count()).ToList();
        return why.Count == 1 ? $"<p>Why: {E(why[0].Key)}</p>\n"
            : $"<ul>{string.Join("", why.Take(3).Select(g => $"<li>{g.Count()}: {E(g.Key)}</li>"))}</ul>\n" + (why.Count > 3 ? $"<p>And {Count(why.Count - 3, "other reason")}.</p>\n" : "");
    }

    // ---------- who decides while the person is away ----------

    static readonly (string Ask, string Title, string Says, string Now)[] Deciders =
    {
        ("nothing", "Decide for me", "A model answers in your place, from what you have said so far, and nothing waits for you. What it decided is listed under To check, and you can change any of it.",
            "what comes up is decided for you"),
        ("critical", "Ask me only about the big things", "Those are what the application is, how it is laid out, and a change to what one part offers another. The rest is decided for you, and listed under To check.",
            "you are asked only about the big things, and the rest is decided for you"),
        ("shape", "Wait for me", "Every question that changes what the application is comes to you. Building goes on with what was proposed, but some parts wait for your answer. Small details are decided for you.",
            "every question that changes what the application is comes to you"),
    };

    /// <summary>What roles.md says of it now, in words that follow "While you are away,".</summary>
    static string Deciding(App a) => Deciders.First(d => d.Ask == a.Asks).Now + (a.Asks != "nothing" && a.Wait is { } w ? $", and what you have not answered in {Hours(w)} is decided for you" : "");

    static string Hours(TimeSpan w) => w.TotalHours >= 1 ? $"{w.TotalHours:0.#} {(w.TotalHours == 1 ? "hour" : "hours")}" : $"{w.TotalMinutes:0} minutes";

    /// <summary>The three choices. Until the person has chosen, the one that keeps nothing waiting is ticked: it is why most start it and leave.</summary>
    static string WhoChoices(App a)
    {
        string now = Owner.Chosen(a) ? a.Asks : "nothing";
        return "<fieldset><legend>When something has to be decided while you are away</legend>\n" + string.Join("", Deciders.Select(d =>
                   $"<label><input type=\"radio\" name=\"who\" value=\"{d.Ask}\"{(d.Ask == now ? " checked" : "")}> <span><b>{d.Title}</b> {d.Says}</span></label>\n")) +
               (a.Wait is { } w ? $"<p class=\"hint\">With either of the last two, what you have not answered in {Hours(w)} is decided for you, as the wait line of roles.md says.</p>\n" : "") + "</fieldset>\n";
    }

    static string StartPanel(App a, string token) =>
        $"<details class=\"begin\" id=\"begin\"><summary>Start building</summary>\n<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "start"))}{ComesBack}\n{WhoChoices(a)}" +
        (!CanPersist ? "" : "<fieldset><legend>Go on</legend>\n<label><input type=\"radio\" name=\"until\" value=\"\" checked> <span>until I pause it</span></label>\n" +
            $"<label><input type=\"radio\" name=\"until\" value=\"kept\"> <span>until there is a {(Flow.Published(a) ? "new " : "")}build to try</span></label>\n" +
            "<label><input type=\"radio\" name=\"until\" value=\"time\"> <span>until <input type=\"time\" name=\"time\" aria-label=\"The time to pause at\"></span></label></fieldset>\n") +
        "<button>Start building</button></form></details>";

    /// <summary>Whether what builds here can go on by itself after a pause. A plain run from another console ends when it is paused.</summary>
    static bool CanGoOn(App a, PageRuns r) => r.Roles || Now(a) != null;

    /// <summary>What there is to say of a pause: how long. With no time it is over when the person starts building again.</summary>
    /// <param name="timed">It can go on by itself, so a time can be given.</param>
    /// <param name="until">When the pause there is now ends, where it is being changed.</param>
    static string PauseForm(string token, bool timed, DateTimeOffset? until) =>
        $"<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "pause"))}{ComesBack}\n<fieldset><legend>Pause</legend>\n" +
        $"<label><input type=\"radio\" name=\"until\" value=\"\"{(until == null ? " checked" : "")}> <span>until I start it again</span></label>\n" +
        (!timed ? "" : $"<label><input type=\"radio\" name=\"until\" value=\"time\"{(until != null ? " checked" : "")}> <span>until <input type=\"datetime-local\" name=\"time\" value=\"{until ?? Persistent.When("7:00", DateTimeOffset.Now):yyyy-MM-ddTHH:mm}\" aria-label=\"The time to go on at\"> when it goes on by itself</span></label>\n") +
        $"</fieldset>\n<p class=\"hint\">The calls that are running finish first. Your own answers are still dealt with.</p>\n<button>{(until == null ? "Pause" : "Change it")}</button></form>";

    /// <summary>Where the switch leads back to. The address of the page is put in once the page is drawn.</summary>
    const string ComesBack = "<input type=\"hidden\" name=\"at\" value=\"\">";

    /// <summary>The same in full, for the top of Running: what goes on, for how long, and what ends it.</summary>
    static string BuildingInFull(App a, PageRuns r, string token, int here, int gaveUp)
    {
        var (kind, _, act) = Building(a, r);
        string says = kind switch
        {
            "" => "Nothing is written yet of what is to be built. <a href=\"/start\">Write it</a> first.",
            "off" => (r.Roles || r.Beside ? "<b>Not building.</b> Your questions and answers are worked on while this page is open. " : "<b>Not building.</b> This page was opened to record only, and runs nothing itself. ") +
                     "<b>Start building</b>, at the top, has everything else go on as well: reading the platform, planning, building, and trying what was built. " +
                     (CanPersist ? "It goes on with this page closed, and uses no model while nothing is ready." : "It goes on until you pause it or close this page.") +
                     (gaveUp > 0 ? $" {Persistent.Gave(gaveUp)} up earlier. {(gaveUp == 1 ? "It is" : "They are")} tried again then." : ""),
            "turning" when r.Persisting != null => (here > 0 ? $"Building starts when {Count(here, "call")} running here {(here == 1 ? "has" : "have")} finished, and no new one is started here meanwhile. " : "Building is about to start. ") + "Keep this page open until then.",
            "turning" => "<b>Pausing.</b> No new call starts, and it pauses when the ones that are running have finished. Your answers are taken up again after that.",
            "paused" when r.Roles => Going(a, r) + " Leave this page open: it is what builds.",
            _ when Going(a, r) is { } going => going + " It goes on in a console window of its own. This page can be closed, and that window cannot.",
            _ when r.Roles => "<b>Building,</b> until you pause it or close this page.",
            _ => "<b>Building,</b> from another console. It takes up what you record here.",
        };
        // Before it is started, the switch asks who decides. While it goes, that is changed here.
        string when = act != "resume" ? "" : $"<details class=\"again\" id=\"pause\"><summary>Change when it goes on</summary>\n{PauseForm(token, true, r.Roles ? r.Paused?.Until : Now(a)?.Paused)}</details>\n";
        string who = act is not ("pause" or "resume") ? "" : $"<p>While you are away, {E(Deciding(a))}.</p>\n<details class=\"again\" id=\"who\"><summary>Change who decides</summary>\n" +
            $"<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "who"))}\n{WhoChoices(a)}<button>Change it</button></form></details>\n";
        string on = Branch.Current(a.Home) is not { } b ? "" : kind.Length > 0 && Branch.IsDefault(a.Home, b) && Branch.Named(a) != b
            ? $"<p class=\"hint\">Its repository is on <code>{E(b)}</code>. The work goes on a branch of its own before anything is written.</p>\n"
            : $"<p class=\"hint\">The work is on the branch <code>{E(b)}</code>. Taking it into another branch is yours to do.</p>\n";
        return $"<div class=\"card state\"><p>{says}</p>\n{when}{who}{on}</div>\n";
    }

    // ---------- what a run says of itself ----------

    static readonly Regex Clock = new(@"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d[\d.]*(?:[+-]\d\d:\d\d|Z)?");

    /// <summary>A call that this page started and still has running.</summary>
    static bool RunningHere(CallRecord c) => Scheduler.RunningNow(c) && !Scheduler.RunningElsewhere(c);

    /// <summary>What a persistent run says it is doing, or null when none is going.</summary>
    static Persistent.Doing? Now(App a) => Persistent.Now(a);

    static string? Status(App a) => Now(a)?.ToString();

    static string PausedUntil(DateTimeOffset until) => $"<b>Paused</b> until {E(When(until))}. No new call starts before then, except to deal with your own answers. Building then goes on by itself. <b>Resume now</b>, at the top, has it go on sooner.";

    /// <summary>The same in the page's own words, with its times as the page writes them.</summary>
    static string? Going(App a, PageRuns r) => r.Roles && r.Paused is { } own ? PausedUntil(own.Until) : Now(a) is not { } n ? null
        : n.Paused is { } until ? PausedUntil(until)
        : $"<b>Building</b> since {E(When(n.Since))}, {E(n.Until == "until it is stopped" ? "until you pause it" : n.Until)}." +
          (!n.Resting ? "" : Linked(a, E($" Nothing has run since {When(n.RestsSince)}. {n.Why}{(n.On.Count > 0 ? $" Waiting on {string.Join("; ", n.On)}." : "")}{string.Concat(n.Besides.Select(b => " " + b))}")));
}
