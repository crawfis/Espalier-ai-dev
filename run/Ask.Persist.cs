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
    static async Task<int> OwnRun(App a, PageRuns r)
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
                    try { File.Delete(a.Rel(Scheduler.StopFile)); r.Every = false; } catch (IOException) { }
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

    /// <summary>A person starts the building or pauses it. Until says when it is to end by itself: at a time, once a build is kept, or empty for when it is paused.</summary>
    static string Switch(App a, PageRuns r, Func<string, string> one)
    {
        string back = Regex.IsMatch(one("at"), @"^/(?!/)[\w./%-]*\z") ? one("at") : "/running";
        if (r.Persisting != null) throw new EspalierError("Building is just being started. It can be paused once it has begun.");
        if (one("do") == "pause")
        {
            if (r.Roles && !r.Every || !r.Roles && !RunGoing(a)) throw new EspalierError("Nothing is being built, so there is nothing to pause.");
            if (r.Roles) r.Every = false;
            else Owner.Stop(a);
            return $"{back}?done=APP.pause";
        }
        if (r.Every && r.Roles || !r.Roles && RunGoing(a)) throw new EspalierError("It is being built already.");
        // What it cannot read as a time is refused here, where the person sees it.
        string until = one("until") == "time" ? one("time") is { Length: > 0 } t ? t : throw new EspalierError("Say at what time it is to pause.") : one("until");
        _ = new Persistent(a, until);
        r.NotBegun = null;
        if (CanPersist) r.Persisting = until;
        else if (r.Roles) r.Every = true;
        else throw new EspalierError("This page was opened to record only. Start it from a console: espalier run --persist");
        return $"{back}?done=APP.build";
    }

    /// <summary>The running calls are being left to finish, and no new one starts.</summary>
    static bool StopAsked(App a) => File.Exists(a.Rel(Scheduler.StopFile));

    /// <summary>
    /// Whether the application is being built, in a few words, and what the switch does now: start, pause, or nothing
    /// while it is changing over. No words at all while there is nothing to build.
    /// </summary>
    static (string Kind, string Words, string Do) Building(App a, PageRuns r)
    {
        if (r.Persisting != null) return ("turning", "Building is about to start", "");
        if (r.Roles && r.Every) return ("on", "Building", "pause");
        var now = r.Roles ? null : Now(a);
        if (now != null || !r.Roles && RunGoing(a))
            return StopAsked(a) ? ("turning", "Pausing, once the running calls have finished", "")
                : now is not { } n ? ("on", "Building, from another console", "pause")
                : !n.Resting ? ("on", "Building", "pause")
                : n.On.Any(x => x.StartsWith("you:")) ? ("waits", "Building waits for your answers", "pause")
                : ("waits", "Building, with nothing ready now", "pause");
        return Unstarted(a) ? ("", "", "") : ("off", "Not building", "start");
    }

    /// <summary>The switch, at the top right of every page, and below it what kept building from starting.</summary>
    static string BuildSwitch(App a, PageRuns r, string token)
    {
        var (kind, words, act) = Building(a, r);
        return (kind.Length == 0 ? "" : $"<form method=\"post\" action=\"/work\" class=\"work {kind}\">{Hidden(token)}{ComesBack}<i aria-hidden=\"true\"></i><span role=\"status\">{words}</span>" +
                   (act == "start" ? "<button name=\"do\" value=\"start\">Start building</button>" : act == "pause" ? "<button name=\"do\" value=\"pause\" class=\"quiet\">Pause</button>" : "") + "</form>") +
               "</header>\n" + (r.NotBegun is { } not ? $"<div class=\"banner problem\"><p>{E(not)}</p></div>\n" : "");
    }

    /// <summary>Where the switch leads back to. The address of the page is put in once the page is drawn.</summary>
    const string ComesBack = "<input type=\"hidden\" name=\"at\" value=\"\">";

    /// <summary>The same in full, for the top of Running: what goes on, for how long, and what ends it.</summary>
    static string BuildingInFull(App a, PageRuns r, string token, int here)
    {
        var (kind, _, act) = Building(a, r);
        string says = kind switch
        {
            "" => "Nothing is written yet of what is to be built. <a href=\"/start\">Write it</a> first.",
            "off" => (r.Roles || r.Beside ? "<b>Not building.</b> Your questions and answers are worked on while this page is open. " : "<b>Not building.</b> This page was opened to record only, and runs nothing itself. ") +
                     "<b>Start building</b>, at the top, has everything else go on as well: reading the platform, planning, building, and trying what was built. " +
                     (CanPersist ? "It goes on with this page closed, and uses no model while nothing is ready." : "It goes on until you pause it or close this page."),
            "turning" when r.Persisting != null => (here > 0 ? $"Building starts when {Count(here, "call")} running here {(here == 1 ? "has" : "have")} finished, and no new one is started here meanwhile. " : "Building is about to start. ") + "Keep this page open until then.",
            "turning" => "<b>Pausing.</b> No new call starts, and it pauses when the ones that are running have finished. Your answers are taken up again after that.",
            _ when Going(a) is { } going => going + " It goes on in a console window of its own. This page can be closed, and that window cannot.",
            _ when r.Roles => "<b>Building,</b> until you pause it or close this page.",
            _ => "<b>Building,</b> from another console. It takes up what you record here.",
        };
        string Ends(string until, string what) => $"<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "start"), ("until", until))}{what}</form>\n";
        return $"<div class=\"card state\"><p>{says}</p>\n" + (act != "start" || !CanPersist ? "" :
            "<details class=\"again\"><summary>Start it, and have it pause by itself</summary>\n" + Ends("kept", "<button class=\"quiet\">Build until there is a build to try</button>") +
            Ends("time", "<button class=\"quiet\">Build until</button> <input type=\"time\" name=\"time\" aria-label=\"The time to pause at\" required>") + "</details>\n") + "</div>\n";
    }

    // ---------- what a run says of itself ----------

    static readonly Regex Clock = new(@"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d[\d.]*(?:[+-]\d\d:\d\d|Z)?");

    /// <summary>A call that this page started and still has running.</summary>
    static bool RunningHere(CallRecord c) => Scheduler.RunningNow(c) && !Scheduler.RunningElsewhere(c);

    /// <summary>What a persistent run says it is doing, or null when none is going. The run may be writing it in this moment.</summary>
    static Persistent.Doing? Now(App a)
    {
        for (int i = 0; ; i++)
            try { return Persistent.Now(a); } catch (IOException) when (i < 10) { Thread.Sleep(20); }
    }

    static string? Status(App a) => Now(a)?.ToString();

    /// <summary>The same in the page's own words, with its times as the page writes them.</summary>
    static string? Going(App a) => Now(a) is not { } n ? null
        : $"<b>Building</b> since {E(When(n.Since))}, {E(n.Until == "until it is stopped" ? "until you pause it" : n.Until)}." +
          (!n.Resting ? "" : Linked(a, E($" Nothing has run since {When(n.RestsSince)}. {n.Why}{(n.On.Count > 0 ? $" Waiting on {string.Join("; ", n.On)}." : "")}")));
}
