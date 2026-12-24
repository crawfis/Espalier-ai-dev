using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Espalier;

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

    /// <summary>"espalier run --persist" in a console window of its own, which closing the page does not close.</summary>
    static Func<bool> InItsOwnWindow(App a, string until)
    {
        var p = InAWindow(a.Home, new[] { "run", "--persist", "--root", a.Root, "--app", a.Home }.Concat(until.Length > 0 ? new[] { "--until", until } : Array.Empty<string>()).ToArray());
        return () => !p.HasExited;
    }

    /// <summary>Starts this program again with other arguments, in a console window of its own.</summary>
    static Process InAWindow(string folder, params string[] args)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath ?? "dotnet") { UseShellExecute = true, WorkingDirectory = folder };
        // Started as "dotnet espalier.dll", or as a program by its own name.
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "espalier.dll"));
        foreach (string s in args) start.ArgumentList.Add(s);
        return Process.Start(start) ?? throw new EspalierError("The program could not be started.");
    }

    /// <summary>
    /// The page's own run. It goes until the page is closed, or until a run that outlives the page is to take its place:
    /// then it starts no new call, lets the running ones finish, and ends, since only one run goes in an application.
    /// </summary>
    static async Task<int> OwnRun(App a, PageRuns r)
    {
        for (bool again = false; ; again = true)
        {
            using var own = CancellationTokenSource.CreateLinkedTokenSource(r.Closing);
            var going = Scheduler.Run(a, 6, r.Only(), false, Console.Out, null, true, own.Token, heedStop: false, scope: r.Only);
            // Only now, when it goes on after the other did not begin. As it starts, a run marks what this program left
            // running as cut off, and a call started on the page before that would be marked as well.
            if (again) r.Persisting = null;
            while (!going.IsCompleted && r.Persisting == null) await Task.WhenAny(going, Task.Delay(Persistent.LookEvery));
            if (!going.IsCompleted) await Finished(a, r);
            own.Cancel();
            int code;
            // Someone started a run from a console in between. That one goes, and the page records only.
            try { code = await going; }
            catch (EspalierError) when (again && RunGoing(a)) { (r.Roles, r.Beside, r.Every) = (false, true, false); return 0; }
            // When the other run does not begin, the page goes on as it was.
            if (r.Closing.IsCancellationRequested || r.Persisting == null || await Begin(a, r)) return code;
        }
    }

    /// <summary>Waits until no call that this page started is running. Twice in a row, since a call may be about to say it has begun.</summary>
    static async Task Finished(App a, PageRuns r)
    {
        for (int quiet = 0; quiet < 2 && !r.Closing.IsCancellationRequested;)
        {
            try { await Task.Delay(Persistent.LookEvery, r.Closing); } catch (OperationCanceledException) { return; }
            using (a.Lock()) quiet = a.Calls().Any(RunningHere) ? 0 : quiet + 1;
        }
    }

    /// <summary>Starts the run that outlives the page. True once it goes: the page then records only, and that run takes up what is recorded.</summary>
    static async Task<bool> Begin(App a, PageRuns r)
    {
        bool begun = false;
        string why = "";
        try
        {
            var there = StartsRun(a, r.Persisting ?? "");
            var clock = Stopwatch.StartNew();
            // It is asked by what the run writes. To try the lock that a run holds could keep this one from taking it.
            while (!(begun = Status(a) != null) && there() && clock.Elapsed < BeginsWithin && !r.Closing.IsCancellationRequested) await Task.Delay(100);
            // One that is slow to read a large state is there all the same.
            begun = begun || there();
        }
        catch (Exception e) when (e is EspalierError or InvalidOperationException or IOException or System.ComponentModel.Win32Exception) { why = " " + e.Message; }
        if (begun) (r.Roles, r.Beside, r.Every, r.Persisting) = (false, true, false, null);
        else r.NotBegun = $"The run that was to go on after this page closes did not begin.{why} To see why, start it from a console: espalier run --persist";
        return begun;
    }

    /// <summary>A person asked for a run that goes on after the page is closed. Until says when it ends: at a time, once a build is kept, or empty for when it is stopped.</summary>
    static string AskToPersist(App a, PageRuns r, string until)
    {
        if (!CanPersist) throw new EspalierError("The page can start such a run on Windows only. Close the page, and start it from a console: espalier run --persist");
        if (r.Persisting != null) throw new EspalierError("That run is being started already.");
        if (!r.Roles && RunGoing(a)) throw new EspalierError("A run is going in this application already. Stop it first.");
        // What it cannot read as a time is refused here, where the person sees it.
        _ = new Persistent(a, until);
        r.NotBegun = null;
        r.Persisting = until;
        // The page's own run sees it, and makes way. With none, the other can start as soon as the calls started here are done.
        if (!r.Roles)
            lock (r.Singles) r.Singles.Add(Task.Run(async () => { await Finished(a, r); if (!r.Closing.IsCancellationRequested) await Begin(a, r); r.Persisting = null; }));
        return "/running?done=APP.persisting";
    }

    /// <summary>The form that asks for it, or what to type where the page cannot start one. The same on Now and on Running.</summary>
    static string PersistForm(string token, bool card = false) => !CanPersist
        ? "<p class=\"hint\">For a persistent run, which goes on after this page is closed, close the page and start <code>espalier run --persist</code>.</p>\n"
        : $"<form method=\"post\" action=\"/persist\" class=\"{(card ? "persist" : "mode")}\">{Hidden(token)}<p><b>Persistent run.</b> It runs every role from a console window of its own, and goes on after this page is closed. " +
          "It calls models whenever something is ready, and rests when nothing is. This page then records only.</p>" +
          "<label>Until <select name=\"until\"><option value=\"\">I stop it</option><option value=\"kept\">a build is kept</option></select></label>" +
          "<label>or until <input type=\"time\" name=\"time\"></label><button class=\"quiet\">Start a persistent run</button></form>\n";

    static readonly Regex Clock = new(@"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d[\d.]*(?:[+-]\d\d:\d\d|Z)?");

    /// <summary>A call that this page started and still has running.</summary>
    static bool RunningHere(CallRecord c) => Scheduler.RunningNow(c) && !Scheduler.RunningElsewhere(c);

    /// <summary>What a persistent run says it is doing, or null when none is going. The run may be writing it in this moment.</summary>
    static string? Status(App a)
    {
        for (int i = 0; ; i++)
            try { return Persistent.Status(a); } catch (IOException) when (i < 10) { Thread.Sleep(20); }
    }

    /// <summary>The same as the page shows it, with its times as the page writes them.</summary>
    static string? Going(App a) => Status(a) is { } s ? Linked(a, E(Clock.Replace(s, m => When(m.Value)))) : null;
}
