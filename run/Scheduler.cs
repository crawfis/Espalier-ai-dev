using System.Diagnostics;

namespace Espalier;

/// <summary>
/// The orchestration without a Project: read what is ready from the state files, start those
/// role calls side by side, turn each reply into state, and go round again until nothing is
/// ready and nothing is running. It never stops to wait for a person.
/// </summary>
static class Scheduler
{
    /// <summary>
    /// Opens a call: its folder, its role text (role.md) and its task (task.md). The scheduler
    /// opens one for each call it makes. A Project's thread opens one with "espalier begin".
    /// </summary>
    /// <param name="launched">
    /// A tool is about to be launched for this call by this process. The record then says which
    /// process, and the call is not opened at all while another process has the same one running.
    /// </param>
    public static (string CallDir, Prepared Prep) Open(App a, Job job, bool launched = false)
    {
        string callDir;
        Prepared prep;
        // A role that has no text cannot be called. That is found out before the call is put on record as running.
        string roleText = Roles.RoleText(a, job.Role);
        // A reading of the platform is good for the commit the platform was at when it began.
        // So is a binding: it was checked against the platform as it stood then.
        string? platformAt = job.Role is "cataloger" or "binder" ? (a.PlatformAt() is { Length: > 0 } at ? at : Pack.Unversioned) : null;
        using (a.Lock())
        {
            // Two consoles can ask for the same call in the same moment. The check and the record
            // are both made under the application's lock, so only one of them opens it.
            if (launched && Flow.InHand(a.Calls().Where(RunningElsewhere).ToList(), job) is { } other)
                throw new AlreadyRunning($"{job.Role} on {job.Target} is already running, started from another console or by the answering page " +
                                         $"({other.Folder}, since {other.Started}). Nothing was started.");
            // Nothing is written on the default branch, whoever starts the call and wherever from.
            Branch.Ensure(a);
            callDir = a.NewCallDir(job.Role, job.Target, job.Model);
            prep = Roles.Prepare(a, job, callDir);
            if (job.Role == "builder" && a.FindNode(job.Target) is { State: "bound" } n) n.Set("STATE", "building");
            WriteCall(callDir, job, "running", 0, launched ? $"{Launched} {Environment.ProcessId}" : "", prep.Cwd, platformAt);
        }
        try
        {
            Directory.CreateDirectory(prep.Cwd);
            T.WriteText(Path.Combine(callDir, "role.md"), roleText);
            T.WriteText(Path.Combine(callDir, "task.md"), prep.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw Broke(a, job, callDir, 0, e, false); }
        return (callDir, prep);
    }

    /// <summary>
    /// Records that a call broke off after it was put on record as running, on that same record, and returns what to
    /// throw. Left as running, the record holds for as long as the process that opened it lives, which for a
    /// persistent run is until it is stopped, and whatever waits for the call to end waits as long. It counts as a
    /// try, unless the run was being closed.
    /// </summary>
    static CallBroke Broke(App a, Job job, string callDir, double seconds, Exception e, bool closed)
    {
        string could = closed ? "stopped: the run was closed before it finished" : "unusable: it broke off after it was started: " + e.Message;
        using (a.Lock())
        {
            WriteCall(callDir, job, could, seconds, "");
            if (!closed)
                a.Ledger(job.Role, job.Model, job.Target + (job.Variant.Length > 0 ? " " + job.Variant : ""),
                    Path.GetRelativePath(a.Dir, callDir).Replace('\\', '/'), seconds, could);
        }
        return new CallBroke(e.Message);
    }

    /// <summary>Runs one call from start to recorded result.</summary>
    public static async Task<(string CallDir, CallResult Result)> Start(App a, Job job, CancellationToken ct)
    {
        if (!a.Machine.Models.TryGetValue(job.Model, out var m))
            throw new EspalierError($"machine.md has no model named '{job.Model}'");
        // The record says that a tool was launched for this call, and by which process. A call opened for someone else to do says neither.
        var (callDir, prep) = Open(a, job, launched: true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var result = await Callers.Run(a, job, m, prep, Path.Combine(callDir, "role.md"), callDir, ct);

            // A role with file tools may leave state files under the _out/ its task names instead of
            // putting them in its reply. They are taken up as if they had been in the reply.
            var outDir = prep.Out;
            if (prep.Tools && !prep.OwnRules && Directory.Exists(outDir))
            {
                var blocks = TakeOut(outDir, callDir);
                if (result.ExitCode != null && !result.ToolFailed) result = result with { Reply = blocks + result.Reply };   // not from a run that was cut off
            }
            T.WriteText(Path.Combine(callDir, "reply.md"), result.Reply.Length > 0 ? result.Reply : "(no reply)");
            return (callDir, result);
        }
        // In the first persistent run on a model, a file an examiner left was held by another program when it was taken
        // up. The record stayed as running, and the piece it read was not written in place for the rest of the run.
        catch (Exception e) when (e is not CallBroke) { throw Broke(a, job, callDir, clock.Elapsed.TotalSeconds, e, ct.IsCancellationRequested); }
        // Its reply and its files are with its record by now. What it made on the way there goes, however it ended.
        finally { Scratch.Clear(a, callDir); }
    }

    /// <summary>Takes the files a role left under _out/ and returns them as FILE blocks. The folder is emptied into the call folder.</summary>
    public static string TakeOut(string outDir, string callDir)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var f in Directory.GetFiles(outDir, "*", SearchOption.AllDirectories).OrderBy(f => f))
        {
            var rel = Path.GetRelativePath(outDir, f).Replace('\\', '/');
            string kept = Path.Combine(callDir, "out", rel.Replace('/', Path.DirectorySeparatorChar));
            // A picture or a recording left beside evidence is not text. Read as text and written again it no longer
            // opens, which is how every picture of the first application with a screen was lost. Its bytes are kept as
            // they are, and the reply says only where.
            if (rel.StartsWith("evidence/", StringComparison.Ordinal) && !T.IsText(f))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                File.Copy(f, kept, true);
                sb.Append($"=== FILE: {rel} ===\n{T.KeptAsWritten}out/{rel}\n=== END FILE ===\n");
                continue;
            }
            // A program the tool started may still hold a file for a moment after the tool has ended.
            string text = T.ReadTextWhenFree(f);
            sb.Append($"=== FILE: {rel} ===\n{text.TrimEnd()}\n=== END FILE ===\n");
            T.WriteText(kept, text);
        }
        try { Directory.Delete(outDir, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return sb.ToString();
    }

    /// <summary>Turns a finished call into state, and records it.</summary>
    public static string Finish(App a, Job job, string callDir, CallResult r)
    {
        using var _ = a.Lock();
        string outcome =
            r.Note == "did not fit" ? "did not fit: the message is longer than this model's context"
            : r.ExitCode is not (0 or null) && r.Reply.Trim().Length == 0 ? $"failed: exit code {r.ExitCode}. {r.Note}"
            : Roles.Apply(a, job, r.Reply, callDir);
        WriteCall(callDir, job, outcome, r.Seconds, r.Note, refused: r.Refused);
        a.Ledger(job.Role, job.Model, job.Target + (job.Variant.Length > 0 ? " " + job.Variant : ""),
            Path.GetRelativePath(a.Dir, callDir).Replace('\\', '/'), r.Seconds, outcome);
        Flow.Tidy(a);
        return outcome;
    }

    const string Launched = "launched by process";

    /// <summary>
    /// The file that asks the run going in an application to stop: it starts no new call, lets the
    /// calls that are running finish and be taken, and ends. Written by "espalier stop".
    /// </summary>
    public const string StopFile = ".stop";

    /// <summary>How long a tool that could not be called is left alone before a call is sent to it again.</summary>
    public static TimeSpan TryAgainAfter = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Marks as stopped every call that a run launched, that is still recorded as running, and whose
    /// run is gone. One scheduler runs at a time, so when one starts, what an earlier one left running
    /// was cut off: the page was closed, or the console was. Such a call is ready again, and is not
    /// counted against its two tries. A call opened for someone else to do and hand in is left alone.
    /// </summary>
    /// <param name="cut">Given the folder of each call that was marked.</param>
    public static int MarkStopped(App a, List<string>? cut = null)
    {
        var dir = a.Rel("calls");
        if (!Directory.Exists(dir)) return 0;
        int n = 0;
        foreach (var d in Directory.GetDirectories(dir))
        {
            var file = Path.Combine(d, "call.md");
            var l = T.Read(file);
            if (T.Get(l, "RESULT") != "running") continue;
            string note = T.Get(l, "NOTE") ?? "";
            // Before the record said so, a launched call could be told by the command line kept beside it.
            if (!note.StartsWith(Launched) && !File.Exists(Path.Combine(d, "command.txt"))) continue;
            // A single call started from another console in this same moment is still alive.
            if (LaunchedBy(note) is { } pid && pid != Environment.ProcessId && Alive(pid)) continue;
            T.Set(l, "RESULT", "stopped: the run that started it ended before it finished");
            T.Write(file, l);
            cut?.Add(d);
            n++;
        }
        return n;
    }

    static int? LaunchedBy(string note) =>
        note.StartsWith(Launched) && int.TryParse(note[Launched.Length..].Trim(), out int pid) ? pid : null;

    /// <summary>
    /// A call that some other process launched and still has running: a single call started by hand
    /// from another console, or one the answering page is making. This process's own calls are not
    /// among them, and neither is a call opened for someone else to hand in, which no process runs.
    /// </summary>
    public static bool RunningElsewhere(CallRecord c) =>
        c.Result == "running" && LaunchedBy(c.Note) is { } pid && pid != Environment.ProcessId && Alive(pid);

    /// <summary>
    /// A call running elsewhere that the work in hand waits for. A repair is not one: it works in the platform's folder
    /// and changes nothing in the application, and it can take an hour.
    /// </summary>
    public static bool HoldsUp(CallRecord c) => c.Role != "repair" && RunningElsewhere(c);

    /// <summary>A call that is running now, in this process or in another.</summary>
    public static bool RunningNow(CallRecord c) =>
        c.Result == "running" && LaunchedBy(c.Note) is { } pid && (pid == Environment.ProcessId || Alive(pid));

    /// <summary>The self-check puts its own answer here in place of asking the system about a process.</summary>
    public static Func<int, bool>? AliveCheck;

    public static bool Alive(int pid)
    {
        if (AliveCheck != null) return AliveCheck(pid);
        try { using var p = System.Diagnostics.Process.GetProcessById(pid); return !p.HasExited && (p.ProcessName.Contains("dotnet", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Contains("espalier", StringComparison.OrdinalIgnoreCase)); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    static void WriteCall(string callDir, Job job, string result, double seconds, string note, string? work = null, string? platformAt = null, string refused = "")
    {
        var file = Path.Combine(callDir, "call.md");
        var was = T.Read(file);
        var lines = new List<string>
        {
            $"ROLE: {job.Role}", $"TARGET: {job.Target}", $"MODEL: {job.Model}", $"VARIANT: {job.Variant}",
            $"WORK: {work ?? T.Get(was, "WORK") ?? ""}", $"STARTED: {T.Get(was, "STARTED") ?? T.Now()}",
            $"RESULT: {T.OneLine(result)}", $"SECONDS: {seconds:0}", $"NOTE: {T.OneLine(note)}", $"WRITTEN: {T.Now()}",
        };
        if ((platformAt ?? T.Get(was, "PLATFORM AT")) is { Length: > 0 } at) lines.Add($"PLATFORM AT: {at}");
        if (refused.Length > 0) lines.Add($"REFUSED: {T.OneLine(refused)}");
        T.Write(file, lines);
    }

    /// <param name="under">
    /// Only calls in one part of the work: "pack" for reading the platform, a system such as
    /// "tree/render", or "app" for everything else.
    /// </param>
    /// <param name="watch">Keep going when nothing is ready, and pick up what a person's answer makes ready.</param>
    /// <summary>
    /// The calls this process started one at a time, outside any run's round, and has running: the
    /// page starts them when a person asks. A run in this process leaves them alone, as it leaves
    /// alone a call another process has running.
    /// </summary>
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> Singles = new();

    /// <summary>
    /// Runs one call from start to recorded result, as "espalier call" does, beside whatever else
    /// is running. Cut off by ct, it is recorded as stopped and is ready again at the next run.
    /// </summary>
    public static async Task<string> Single(App a, Job job, CancellationToken ct)
    {
        if (!Singles.TryAdd(job.Key, 0) || Flow.InHand(a.Calls().Where(c => c.Result == "running").ToList(), job) is not null)
        {
            Singles.TryRemove(job.Key, out _);
            throw new AlreadyRunning($"{job.Role} on {job.Target} is already running. Nothing was started.");
        }
        try
        {
            var (callDir, result) = await Start(a, job, ct);
            if (!ct.IsCancellationRequested) return Finish(a, job, callDir, result);
            using (a.Lock()) WriteCall(callDir, job, "stopped: the page was closed before it finished", result.Seconds, "");
            return "stopped";
        }
        finally { Singles.TryRemove(job.Key, out _); }
    }

    /// <param name="heedStop">End when someone has asked this application's run to stop. The answering page's own run does not: it ends when the page is closed.</param>
    /// <param name="scope">Asked on every round for the roles to run, in place of only: the page can be switched from the roles for answers to every role while it runs.</param>
    /// <param name="publish">Once the work in hand is done, assemble the whole application again from what is chosen now, and examine it.</param>
    /// <param name="keep">A persistent run: with nothing to do it rests in place of ending, and says what it waits on.</param>
    public static async Task<int> Run(App a, int max, HashSet<string>? only, bool dry, TextWriter log, string? under = null,
        bool watch = false, CancellationToken stop = default, bool heedStop = true, Func<HashSet<string>?>? scope = null, bool publish = false, Persistent? keep = null)
    {
        using var oneRun = dry ? null : a.Running();
        using var tee = keep != null ? new Persistent.Tee(log, a.Rel(Persistent.LogFile)) : null;
        if (keep != null)
        {
            watch = true;
            keep.Log = log = tee!;
            log.WriteLine($"  note    A persistent run began. With nothing to do it rests, and uses no model. ask: {a.Asks}{(a.Wait is { } w ? $", wait: {w.TotalHours:0.##}h" : "")}. To end it: espalier stop");
        }
        // A stop or a pause that was asked for is for the run that was going then, not for this one.
        if (!dry && heedStop && File.Exists(a.Rel(StopFile))) File.Delete(a.Rel(StopFile));
        if (keep != null) File.Delete(a.Rel(Persistent.PauseFile));
        var asked = only;
        var cutOff = new List<string>();
        if (!dry)
            using (a.Lock())
                if (MarkStopped(a, cutOff) is > 0 and var cut)
                    log.WriteLine($"  note    {(cut == 1 ? "1 call was" : cut + " calls were")} cut off when an earlier run ended. {(cut == 1 ? "It is" : "They are")} marked as stopped, and what {(cut == 1 ? "it was" : "they were")} doing is ready again.");
        // The tool of a call that was cut off may still be going, with nobody to take its reply, in folders the same call is about to use again.
        foreach (string d in cutOff) Scratch.Clear(a, d);
        if (!dry && Scratch.Sweep(a, () => log.WriteLine("  note    Removing what calls that have ended left behind. The first time, this can take some minutes.")) is > 0 and var left) log.WriteLine($"  note    Removed: {left} {(left == 1 ? "folder or file" : "folders and files")}.");
        if (under != null && under is not ("app" or "pack") && !under.StartsWith("tree")) under = "tree/" + under;
        static bool OfPack(Job j) => j.Target == "pack" || j.Target.StartsWith("pack/");
        bool InScope(Job j) => under == null
            || (under == "pack" ? OfPack(j)
                : under == "app" ? !j.Target.StartsWith("tree/") && !OfPack(j)
                : j.Target == under || j.Target.StartsWith(under + "/"));
        var running = new Dictionary<Task<(string, CallResult)>, Job>();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stop);
        string said = "", shown = "";
        ConsoleCancelEventHandler onCancel = (_, e) =>
        {
            e.Cancel = true;
            log.WriteLine("Stopping: no new calls will start, and the calls that are running are being ended.");
            cts.Cancel();
        };
        Console.CancelKeyPress += onCancel;
        Process? ollama = null;
        bool ollamaChecked = false;
        var told = new HashSet<string>();
        // Tools whose calls could not run at all, and when that was seen. Nothing waits on one, and it is tried again after a while.
        var down = new Dictionary<string, DateTime>();
        var leftForDown = false;
        bool stopping = false;
        string kept = Flow.LatestKept(a)?.Version ?? "";
        int done = 0;
        string because = "as asked";
        bool keptOne = false;
        try
        {
            // One look at the state, and what follows from it. False when the run is to end.
            async Task<bool> Round()
            {
                keep?.Reading();
                if (scope != null) only = scope();
                List<Job> ready;
                var notes = new List<string>();
                // A usage limit ends and a sign-in is renewed, so a tool that could not be called is tried again later in the same run.
                foreach (string via in down.Where(d => DateTime.UtcNow - d.Value >= TryAgainAfter).Select(d => d.Key).ToList())
                {
                    down.Remove(via);
                    log.WriteLine($"  note    Calls through {via} are tried again.");
                }
                var downNow = down.Keys.ToHashSet();
                List<Persistent.Yours>? onPeople = null;
                var gaveUp = new List<Job>();
                // All that is read of the state is read while it is held: a command that records an answer cannot write a file that is being read.
                (string Version, string Why)? keptNow;
                List<Point> interrupts;
                using (a.Lock())
                {
                    if (keep != null)
                    {
                        var was = keep.Paused;
                        if (keep.LookPaused() is { } at && at != was)
                            log.WriteLine($"  note    Paused until {at:yyyy-MM-dd HH:mm}, as asked. Until then only the owner's own answers are dealt with.{(running.Count == 0 ? "" : $" {running.Count} running {(running.Count == 1 ? "call is" : "calls are")} left to finish.")} To go on now: espalier resume");
                        else if (keep.Paused == null && was != null) log.WriteLine("  note    The pause is over, and the run goes on.");
                        only = keep.Paused == null ? asked : Ask.Answers.Where(x => asked == null || asked.Contains(x)).ToHashSet();
                    }
                    if (a.RereadSeats()) log.WriteLine($"  note    roles.md was changed, and is read again. ask: {a.Asks}{(a.Wait is { } wait ? $", wait: {wait.TotalHours:0.##}h" : "")}");
                    // What builds the application has it on a branch of its own first, also where nothing is ready: calls that
                    // gave up because the default branch may not be written to are ready again after it.
                    if (!dry && only == null && Branch.Ensure(a) is { } moved) log.WriteLine("  note    " + moved);
                    // Where new builds are made by themselves, one is asked for when its time has come. Only a full run makes one.
                    if (!dry && only == null && under == null && NewBuild.OnSetting(a, DateTimeOffset.Now) is { } due) log.WriteLine("  note    " + due);
                    Flow.Tidy(a, downNow);
                    ready = Flow.Ready(a, notes, downNow, publish, gaveUp);
                    if (keep != null)
                    {
                        var calls = a.Calls();
                        keep.GaveUp = gaveUp.Where(j => (asked == null || asked.Contains(j.Role)) && InScope(j)).Select(j => $"{j} | {Flow.WhyGaveUp(calls, j)}").ToList();
                    }
                    // While it watches with nothing to do, the board is written only when something changed.
                    string state = string.Join("|", ready.Select(j => j.Key)) + "#" + string.Join("|", notes) + "#" + string.Join("|", running.Values.Select(j => j.Key))
                                   + "#" + (File.Exists(a.Rel("ledger.md")) ? new FileInfo(a.Rel("ledger.md")).Length : 0)
                                   + "#" + (keep != null ? Persistent.Status(a) : "");
                    if (state != shown) Board.Write(a, ready, running.Values, notes);
                    shown = state;
                    if (keep != null) onPeople = Persistent.OnPeople(a);
                    keptNow = dry ? null : Flow.LatestKept(a);
                    interrupts = a.Points().Where(p => p.Interrupt && p.State == "open" && !p.Decided).ToList();
                }
                if (keep != null) { keep.Trouble(""); keep.Look(onPeople!); }
                // What was committed is sent to where the repository came from. The run does not wait for it.
                if (!dry) Repository.Send(a);
                // A build that was just kept is said aloud: it is something to try, and the run goes on.
                if (keptNow is { } latest && latest.Version != kept)
                {
                    kept = latest.Version;
                    keptOne = true;
                    keep?.Send($"a build to try was kept, {latest.Version}");
                    log.WriteLine($"\n  KEPT    {latest.Version}: a build to try. {latest.Why}\n          It is in {a.FindNode("tree")?.CodeOf(latest.Version.Split('/')[^1])}. The run goes on.\n");
                }
                if (!dry && heedStop && !stopping && File.Exists(a.Rel(StopFile)))
                {
                    stopping = true;
                    log.WriteLine($"Stopping, as asked: no new calls will start. {(running.Count == 0 ? "Nothing is running." : $"{running.Count} running {(running.Count == 1 ? "call is" : "calls are")} left to finish.")}");
                }
                if (keep != null && !stopping && keep.Ends(keptOne) is { } ends)
                {
                    stopping = true;
                    because = $"because {ends}";
                    log.WriteLine($"Ending, {because}: no new calls will start. {(running.Count == 0 ? "Nothing is running." : $"{running.Count} running {(running.Count == 1 ? "call is" : "calls are")} left to finish.")}");
                }
                if (stopping && running.Count == 0) return false;
                // The work in hand is done. Only a full run goes on from there to what was kept for later.
                if (!dry && !stopping && only == null && under == null && running.Count == 0 && !cts.IsCancellationRequested
                    && !ready.Any(j => !down.ContainsKey(a.Machine.Models[j.Model].Via)) && !a.Calls().Any(HoldsUp) && Singles.IsEmpty)
                {
                    string? went;
                    using (a.Lock()) went = Flow.WhenQuiet(a, publish);
                    if (went != null) { log.WriteLine("  note    " + went); return true; }
                }
                foreach (var p in interrupts.Where(p => told.Add(p.Id)))
                    log.WriteLine($"\n  INTERRUPT {p.Id}: {p.About}\n  What a system offers must change. Building goes on meanwhile. See {a.Rel("board.md")}\n");

                if (!cts.IsCancellationRequested && !stopping)
                    foreach (var job in ready)
                    {
                        if (running.Values.Any(r => r.Key == job.Key) || Singles.ContainsKey(job.Key)) continue;
                        if (only != null && !only.Contains(job.Role)) continue;
                        if (!InScope(job)) continue;
                        var m = a.Machine.Models[job.Model];
                        if (down.ContainsKey(m.Via)) continue;
                        if (running.Count >= max || running.Values.Count(r => a.Machine.Models[r.Model].Via == m.Via) >= a.Machine.Parallel(m.Via))
                            continue;
                        if (dry) { log.WriteLine($"  would start  {job}"); continue; }
                        if (m.Via == "ollama" && !ollamaChecked)
                        {
                            ollamaChecked = true;
                            ollama = Callers.StartOllamaServer(a, out var note);
                            log.WriteLine("  " + note);
                        }
                        log.WriteLine($"  start   {job}");
                        keep?.Blocked("");
                        running[Task.Run(() => Start(a, job, cts.Token))] = job;
                    }

                if (dry || running.Count == 0)
                {
                    // The notes are said once, and again only when they change.
                    string now = string.Join("\n", notes);
                    if (now != said) foreach (var n in notes) log.WriteLine("  note    " + n);
                    said = now;
                    leftForDown = ready.Any(j => (only == null || only.Contains(j.Role)) && InScope(j) && down.ContainsKey(a.Machine.Models[j.Model].Via));
                    if (!watch && !dry && !stopping && only == null && under == null && !cts.IsCancellationRequested && a.Calls().Where(HoldsUp).ToList() is { Count: > 0 } others)
                        log.WriteLine($"  note    The run ends while {string.Join(", ", others.Select(c => $"{c.Role} on {c.Target}"))} runs in another console. " +
                                      "Changes that wait and issues kept for later are not taken up while it does. Run again once it is done.");
                    if (!watch || dry || cts.IsCancellationRequested) return false;
                    if (keep != null)
                    {
                        // Someone else's call may be running, or one was started from another console: that is waited on as well.
                        var on = down.Select(d => $"{d.Key}, which cannot be called and is tried again at {(d.Value + TryAgainAfter).ToLocalTime():HH:mm}")
                            .Concat(a.Calls().Where(RunningElsewhere).Select(c => $"{c.Role} on {c.Target}, running in another console")).ToList();
                        // Only what holds something up is waited on. What else is theirs is said beside it.
                        if (onPeople!.Where(p => p.Holds).ToList() is { Count: > 0 } held) on.Add($"you: {Persistent.Ids(held)}");
                        string why = leftForDown ? "What is ready cannot be run." : "Nothing is ready.";
                        // What it would wait on after a pause is not what keeps it from going on now.
                        if (keep.Paused is { } until) (why, on) = ($"It is paused until {until:yyyy-MM-dd HH:mm}.", new());
                        string? before = Persistent.Status(a);
                        bool begins = keep.Rests(why, on, Persistent.Besides(onPeople!));
                        // The board says so now: the state may not be read again for a while.
                        if (Persistent.Status(a) != before)
                            using (a.Lock()) Board.Write(a, ready, running.Values, notes);
                        if (begins)
                            log.WriteLine($"  rests   {why}{(on.Count > 0 ? $" Waiting on: {string.Join("; ", on)}." : "")}");
                        if (keep.Paused == null)
                        {
                            if (leftForDown) keep.Blocked(string.Join(", ", down.Keys.OrderBy(x => x)));
                            keep.Stuck();
                        }
                    }
                    try { await (keep?.Wait(cts.Token) ?? Task.Delay(Persistent.LookEvery, cts.Token)); } catch (OperationCanceledException) { return false; }
                    return true;
                }

                keep?.Working();
                // A call can run for many minutes. What a person records meanwhile is taken up without waiting for it to end.
                if (!cts.IsCancellationRequested)
                {
                    var tick = Task.Delay(Persistent.LookEvery);
                    if (await Task.WhenAny(running.Keys.Cast<Task>().Append(tick)) == tick) return true;
                }
                var finished = await Task.WhenAny(running.Keys);
                var j = running[finished];
                running.Remove(finished);
                string outcome;
                try
                {
                    var (callDir, result) = await finished;
                    // A call that was cut off when the run was closed says so in its record, and is ready again at the next run.
                    if (cts.IsCancellationRequested)
                    {
                        outcome = "stopped";
                        using (a.Lock()) WriteCall(callDir, j, "stopped: the run was closed before it finished", result.Seconds, "");
                    }
                    else outcome = Finish(a, j, callDir, result);
                    log.WriteLine($"  done    {j}  {result.Seconds:0}s  {outcome}");
                    if (outcome.StartsWith("failed") && down.TryAdd(a.Machine.Models[j.Model].Via, DateTime.UtcNow))
                    {
                        var err = T.Read(Path.Combine(callDir, "stderr.txt")).FirstOrDefault(l => l.Trim().Length > 0) ?? result.Note;
                        log.WriteLine($"\n  Calls through {a.Machine.Models[j.Model].Via} cannot run: {T.OneLine(err)}\n  The run goes on without it: what another model in the same seat can do goes to that model, " +
                                      $"and a brief or a pushback that only it could give is not waited for. It is tried again in {TryAgainAfter.TotalMinutes:0} minutes.\n  See {callDir}\n");
                    }
                }
                catch (AlreadyRunning e)
                {
                    // Another console opened the same call between this run's look and its start. Nothing was started here.
                    log.WriteLine($"  left    {j}  {e.Message}");
                }
                catch (CallBroke e)
                {
                    // It was started, and broke off before its reply was taken up. Its own record says so, and it is ready again.
                    log.WriteLine($"  failed  {j}  {e.Message}");
                }
                catch (Exception e)
                {
                    // The call could not be started at all: its message could not be put together, or its role has no
                    // text. That is the call's trouble and not a tool's, so it counts as a try. A result that began
                    // "failed" was started again at once, and for ever.
                    string could = "unusable: it could not be started: " + e.Message;
                    log.WriteLine($"  failed  {j}  {e.Message}");
                    a.Ledger(j.Role, j.Model, j.Target, "", 0, could);
                    using (a.Lock()) WriteCall(a.NewCallDir(j.Role, j.Target, j.Model), j, could, 0, "");
                }
                done++;
                return true;
            }

            while (true)
            {
                try { if (!await Round()) break; }
                catch (Exception e) when (keep != null && e is IOException or UnauthorizedAccessException or EspalierError)
                {
                    // A file was held by another program for a moment, or was saved half written. A run that is to go on for
                    // days does not end for it. Its calls go on, and what they reply is taken at a look that succeeds.
                    string trouble = $"The state could not be read or brought up to date: {T.OneLine(e.Message)}";
                    if (keep!.Trouble(trouble)) log.WriteLine($"  note    {trouble} It is tried again at each look.");
                    if (running.Count == 0)
                    {
                        if (cts.IsCancellationRequested) break;
                        if (heedStop && File.Exists(a.Rel(StopFile))) { stopping = true; break; }
                        if (keep.Ends(false) is { } ends) { stopping = true; because = $"because {ends}"; break; }
                        keep.Rests(trouble, new List<string>());
                    }
                    await Task.Delay(Persistent.LookEvery);
                }
            }
        }
        catch (Exception e) when (keep != null)
        {
            log.WriteLine($"\nThe run ended on an error: {e}");
            keep.Send($"the run ended on an error: {T.OneLine(e.Message)}");
            throw;
        }
        finally
        {
            keep?.Ended();
            // What the last pass committed is sent before the run is over.
            if (!dry) { Repository.Send(a); Repository.Settle(a); }
            Console.CancelKeyPress -= onCancel;
            if (ollama is { HasExited: false }) { try { ollama.Kill(true); } catch (InvalidOperationException) { } }
        }
        if (stopping)
        {
            try { File.Delete(a.Rel(StopFile)); } catch (IOException) { }
            log.WriteLine($"\n{done} calls. Stopped {because}. What is left is ready at the next run. What is waiting on whom: {a.Rel("board.md")}");
            return 0;
        }
        if (keep != null)
        {
            log.WriteLine($"\n{done} calls. Stopped from its console. What is left is ready at the next run. What is waiting on whom: {a.Rel("board.md")}");
            return 0;
        }
        if (!dry) log.WriteLine($"\n{done} calls. {(leftForDown ? $"Stopped early: what is left needs {string.Join(", ", down.Keys)}, which could not be called." : "Nothing more is ready.")} What is waiting on whom: {a.Rel("board.md")}");
        return leftForDown ? 1 : 0;
    }
}
