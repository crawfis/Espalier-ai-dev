using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// A run that rests when nothing is ready, in place of ending. While it rests it makes no call and uses no model: it
/// looks at the state files, and goes on when something has become ready. This holds what such a run has beside the
/// scheduler's own loop: when it ends, what it says it is doing, its log, and the notices it sends.
/// </summary>
class Persistent
{
    /// <summary>What the run is doing now, for the board and the answering page. It is there only while the run goes.</summary>
    public const string StatusFile = "run.md";
    /// <summary>What the run printed, with the time of each line. Each run adds to it.</summary>
    public const string LogFile = "run.log";

    /// <summary>
    /// Pauses a persistent run until the time in it. The run stays, deals only with a person's own answers, and goes on by
    /// itself once that time has come. Written by "espalier pause". Taken away by the run, or by "espalier resume".
    /// </summary>
    public const string PauseFile = ".pause";

    /// <summary>How often a run looks at the state again while it rests or its calls run.</summary>
    public static TimeSpan LookEvery = TimeSpan.FromSeconds(2);
    /// <summary>
    /// While it rests, the whole state is read again this often. In between only the times of a few files are looked at:
    /// reading the state of a large application every two seconds kept half a processor busy.
    /// </summary>
    public static TimeSpan ReadEvery = TimeSpan.FromSeconds(30);
    /// <summary>Notices are sent no closer together than this. What comes up in between goes into the next one.</summary>
    public static TimeSpan NoticeGap = TimeSpan.FromMinutes(1);
    /// <summary>The self-check takes the notices here, in place of the command.</summary>
    public static Action<string>? Taken;

    readonly App _app;
    readonly string _started = T.Now();
    string _resting = "", _wrote = "", _trouble = "", _blocked = "";
    HashSet<string>? _known;
    readonly List<(string Id, string About, string For)> _new = new();
    DateTime _lastNotice = DateTime.MinValue;

    public DateTimeOffset? Until { get; init; }
    public bool UntilKept { get; }

    public Persistent(App a, string? until = null)
    {
        _app = a;
        if (string.IsNullOrWhiteSpace(until)) return;
        UntilKept = until.Trim().Equals("kept", StringComparison.OrdinalIgnoreCase);
        if (!UntilKept) Until = When(until, DateTimeOffset.Now);
    }

    /// <summary>A time of day, which is the next one to come, or a date with a time.</summary>
    public static DateTimeOffset When(string until, DateTimeOffset now, bool orKept = true)
    {
        string s = until.Trim();
        if (Regex.IsMatch(s, @"^\d{1,2}:\d{2}$") && TimeSpan.TryParseExact(s, @"h\:mm", CultureInfo.InvariantCulture, out var time))
        {
            var at = now.Date + time;
            if (at <= now.DateTime) at = at.AddDays(1);
            return new DateTimeOffset(at, TimeZoneInfo.Local.GetUtcOffset(at));
        }
        if (DateTime.TryParseExact(s.Replace('T', ' '), "yyyy-MM-dd H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            if (day <= now.DateTime) throw new EspalierError($"--until {s} has already passed.");
            return new DateTimeOffset(day, TimeZoneInfo.Local.GetUtcOffset(day));
        }
        throw new EspalierError($"--until takes a time such as 07:00, {(orKept ? "" : "or ")}a date and time such as \"2026-12-24 07:00\"{(orKept ? ", or kept" : "")}. It was given: {s}");
    }

    /// <summary>Why the run ends now, or null while it goes on.</summary>
    public string? Ends(bool keptOne) =>
        UntilKept && keptOne ? "a build was kept, which this run was to go on until"
        : Until is { } u && DateTimeOffset.Now >= u ? $"it is {u:HH:mm}, which this run was to go on until" : null;

    // ---------- paused until a time ----------

    /// <summary>Until when this run is paused, as it last looked. Null while it is not.</summary>
    public DateTimeOffset? Paused { get; private set; }

    /// <summary>Looks whether the run is paused now, and clears away a pause that is over. Called with the state held, as a pause is written.</summary>
    public DateTimeOffset? LookPaused()
    {
        Paused = PausedUntil(_app);
        if (Paused == null) File.Delete(_app.Rel(PauseFile));
        return Paused;
    }

    /// <summary>Until when the run going in an application is to be paused. Null where no time is given, and once it has passed.</summary>
    static DateTimeOffset? PausedUntil(App a)
    {
        if (!a.Has(PauseFile)) return null;
        // Read so that the run can still take it away, and a person can still change it.
        using var f = new FileStream(a.Rel(PauseFile), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var text = new StreamReader(f, Encoding.UTF8);
        return DateTimeOffset.TryParse(T.Get(text.ReadToEnd().Split('\n').ToList(), "UNTIL"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) && at > DateTimeOffset.Now ? at : null;
    }

    // ---------- what it is doing ----------

    string Says => Until is { } u ? $" until {u:yyyy-MM-dd HH:mm}" : UntilKept ? " until a build is kept" : " until it is stopped";

    /// <summary>What gave up after two tries, as the last look found it: each call, and why its last try came to nothing.</summary>
    public List<string> GaveUp = new();

    /// <summary>Calls are running, or have just been started.</summary>
    public void Working()
    {
        _resting = "";
        if (GaveUp.Count == 0) _stuck = false;
        Write("working", new List<string>());
    }

    /// <summary>Nothing can be started and nothing runs. Returns true when the run has only now come to rest.</summary>
    /// <param name="besides">What is the person's to look at and holds nothing up.</param>
    public bool Rests(string why, List<string> waitingOn, List<string>? besides = null)
    {
        bool begins = _resting.Length == 0;
        if (begins) _resting = T.Now();
        Write($"resting since {_resting}", new List<string> { $"WHY: {why}" }.Concat(waitingOn.Select(w => $"WAITING ON: {w}")).Concat((besides ?? new()).Select(b => $"BESIDES: {b}")).ToList());
        return begins;
    }

    /// <summary>The files that change when a person says something, a call ends, or the run is asked to stop.</summary>
    static readonly string[] Telling = { "ledger.md", "roles.md", "description.md", "owner.md", Scheduler.StopFile, PauseFile, NewBuild.AskedFile };

    string Stamp() => string.Join("|", Telling.Select(f => new FileInfo(_app.Rel(f))).Select(f => f.Exists ? $"{f.LastWriteTimeUtc.Ticks} {f.Length}" : "-"));

    string _stamp = "";

    /// <summary>Taken before the state is read, so that what changes while it is being read is seen as a change.</summary>
    public void Reading() => _stamp = Stamp();

    /// <summary>Waits until one of those files changes, the run is to end or a pause is over, or it is time to read the whole state again.</summary>
    public async Task Wait(CancellationToken ct)
    {
        var clock = Stopwatch.StartNew();
        do await Task.Delay(LookEvery, ct);
        while (clock.Elapsed < ReadEvery && Stamp() == _stamp && Ends(false) == null && !(Paused <= DateTimeOffset.Now));
    }

    void Write(string state, List<string> more)
    {
        var lines = new List<string> { $"RUN: going since {_started},{Says}", $"PROCESS: {Environment.ProcessId}", $"STATE: {state}" }.Concat(more).Concat(GaveUp.Select(g => $"GAVE UP: {g}")).ToList();
        string text = string.Join("\n", lines);
        if (text == _wrote) return;
        // The board or the page may be reading it in this moment. It is written at the next look then.
        try { T.WriteText(_app.Rel(StatusFile), text); _wrote = text; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The run is over: its status is taken away, and the board is written once more without it.</summary>
    public void Ended()
    {
        try
        {
            File.Delete(_app.Rel(StatusFile));
            using var one = _app.Lock();
            File.Delete(_app.Rel(PauseFile));
            var notes = new List<string>();
            Board.Write(_app, Flow.Ready(_app, notes), Array.Empty<Job>(), notes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or EspalierError) { }
    }

    /// <summary>
    /// What a persistent run is doing: since when it goes, until what, and, while it rests, since when, why, and what it
    /// waits on. Besides is what is the person's to look at and holds nothing up, GaveUp each call that gave up, with why,
    /// and Paused the time it is paused until, where it is.
    /// </summary>
    public sealed record Doing(string Since, string Until, string State, string Why, List<string> On, List<string> Besides, List<(string Job, string Why)> GaveUp, DateTimeOffset? Paused)
    {
        public bool Resting => State.StartsWith("resting");
        public string RestsSince => Resting ? State["resting since".Length..].Trim() : "";
        /// <summary>In one line, for the board.</summary>
        public override string ToString() => $"A persistent run is going since {Since}, {Until}. " +
            (Paused is { } p ? $"It is paused until {p:yyyy-MM-dd HH:mm}, or until \"espalier resume\", and then goes on by itself. Meanwhile it deals only with the owner's own answers.{(Resting ? "" : " Calls are still running.")}{string.Concat(Besides.Select(b => " " + b))}"
                : Resting ? $"It is {State}. {Why}{(On.Count > 0 ? $" Waiting on: {string.Join("; ", On)}." : "")}{string.Concat(Besides.Select(b => " " + b))}" : "Calls are running.") +
            (GaveUp.Count > 0 ? $" {Gave(GaveUp.Count)} up after two tries each. To try all of it again: espalier retry" : "");
    }

    /// <summary>
    /// What a persistent run going in this application is doing: null when none is going. What a run left behind that was
    /// cut off is not taken for one that goes.
    /// </summary>
    public static Doing? Now(App a)
    {
        for (int i = 0; ; i++)
            try { return Read(a); }
            // The run may be writing it in this moment.
            catch (Exception e) when (i < 10 && e is IOException or UnauthorizedAccessException) { Thread.Sleep(20); }
    }

    static Doing? Read(App a)
    {
        var l = T.Read(a.Rel(StatusFile));
        if (!int.TryParse(T.Get(l, "PROCESS"), out int pid) || (pid != Environment.ProcessId && !Scheduler.Alive(pid))) return null;
        var run = Regex.Match(T.Get(l, "RUN") ?? "", @"^going since (\S+), (.*)$");
        return new Doing(run.Groups[1].Value, run.Groups[2].Value, T.Get(l, "STATE") ?? "", T.Get(l, "WHY") ?? "", T.All(l, "WAITING ON").ToList(), T.All(l, "BESIDES").ToList(),
            // Asked for a moment ago to be tried again, it is not said to have given up any more.
            File.GetLastWriteTimeUtc(a.Rel(Tries.File)) > File.GetLastWriteTimeUtc(a.Rel(StatusFile)) ? new()
                : T.All(l, "GAVE UP").Select(g => g.Split(" | ", 2)).Select(g => (g[0], g.Length > 1 ? g[1] : "")).ToList(), PausedUntil(a));
    }

    /// <summary>"1 piece of work gave", "18 pieces of work gave".</summary>
    public static string Gave(int n) => $"{(n == 1 ? "1 piece" : $"{n} pieces")} of work gave";

    /// <summary>The same in one line, for the board.</summary>
    public static string? Status(App a) => Now(a)?.ToString();

    /// <summary>
    /// Something that is a person's to look at. Holds is true where something waits for it. Answered is true for a
    /// person's own answer that was read back: it is built on already, and only wants a yes. For is the seat it is put to.
    /// </summary>
    public sealed record Yours(string Id, string About, bool Holds, bool Answered = false, string For = "owner");

    /// <summary>
    /// What is a person's to look at now: points, issues and pieces, each with what it is about. The board lists the same
    /// ones, and also the points a person may answer while a question is still being written for the stand-in. A question
    /// holds something up only where a system is not broken down before it is answered: everything else is built on what
    /// was proposed. An issue that was put to them, and a piece no version of which went forward, wait for them.
    /// </summary>
    public static List<Yours> OnPeople(App a)
    {
        var holding = new HashSet<string>();
        Flow.WalkThroughHolds(a, holding);
        var l = a.Points().Where(p => Board.Stage(p) is "asked" or "confirm" or "question" && !Flow.TakenOnceWritten(a, p))
            .Select(p => new Yours(p.Id, p.About, holding.Contains(p.Id), Board.Stage(p) != "question", p.For)).ToList();
        l.AddRange(a.Issues().Where(i => i.State == "asked" && StandInWork.For(a, i) == null).Select(i => new Yours(i.Id, i.About, true)));
        // What someone who is not an owner reported holds nothing up, and a notice of it does not repeat their words.
        l.AddRange(a.Issues().Where(i => i.Reported).Select(i => new Yours(i.Id, $"{(i.ByDesigner ? $"The designer ({i.Finder})" : i.Finder)} reported an issue, for you to take up or drop", false)));
        l.AddRange(a.Nodes().Where(n => StandInWork.RanOut(n) && StandInWork.For(a, n) == null).Select(n => new Yours(n.Piece, "no version was good enough", true)));
        return l;
    }

    public static string Ids(List<Yours> l) => string.Join(", ", l.Take(12).Select(p => p.Id)) + (l.Count > 12 ? $" and {l.Count - 12} more" : "");

    /// <summary>What is theirs to look at while nothing waits for it, in a sentence for each kind.</summary>
    public static List<string> Besides(List<Yours> yours)
    {
        var open = yours.Where(y => !y.Holds && !y.Answered).ToList();
        var toConfirm = yours.Where(y => !y.Holds && y.Answered).ToList();
        var said = new List<string>();
        if (open.Count > 0) said.Add($"Not answered yet, with nothing held up by it: {Ids(open)}.");
        if (toConfirm.Count > 0) said.Add($"Your own answers, read back for you to confirm, with nothing held up by it: {Ids(toConfirm)}.");
        return said;
    }

    // ---------- trouble ----------

    /// <summary>
    /// The state could not be read or brought up to date: a file was held by another program, or was saved half
    /// written. A run that is to go on for days does not end for it. Returns true when this has not been said yet.
    /// </summary>
    public bool Trouble(string message)
    {
        bool isNew = message != _trouble;
        _trouble = message;
        return isNew;
    }

    // ---------- notices ----------

    /// <summary>
    /// Notes what has begun to wait for a person since the last look, and says so. What waited when the run began is not
    /// news, and neither is an answer of their own that only wants a yes.
    /// </summary>
    public void Look(List<Yours> yours)
    {
        var waits = yours.Where(y => !y.Answered).Select(y => (y.Id, y.About, y.For)).ToList();
        var now = waits.Select(w => w.Id).ToHashSet();
        if (_known != null) _new.AddRange(waits.Where(w => !_known.Contains(w.Id)));
        // One that was answered and is put to them again later is news again.
        _known = now;
        _new.RemoveAll(w => !now.Contains(w.Id));
        if (_new.Count == 0 || DateTime.UtcNow - _lastNotice < NoticeGap) return;
        var ids = _new.DistinctBy(w => w.Id).ToList();
        string about = T.OneLine(ids[0].About);
        // The notice goes to the owner. Where a seat is held by someone else, it says by name whom the thing waits for.
        var owners = _app.PeopleFor("owner");
        string Whom(string seat) => _app.PeopleFor(seat) is { Count: > 0 } people && !people.All(p => owners.Contains(p, StringComparer.OrdinalIgnoreCase)) ? string.Join(" and ", people) : "you";
        var whom = ids.Select(w => Whom(w.For)).Distinct().OrderBy(w => w == "you" ? 0 : 1).ToList();
        Send(ids.Count == 1 ? $"{ids[0].Id} waits for {whom[0]}: {about}"
            : $"{ids.Count} things wait for {string.Join(" and ", whom)}: {string.Join(", ", ids.Take(12).Select(w => w.Id))}{(ids.Count > 12 ? $" and {ids.Count - 12} more" : "")}");
        _lastNotice = DateTime.UtcNow;
        _new.Clear();
    }

    /// <summary>Everything that is ready needs a tool that cannot be called. Said once, until something runs again.</summary>
    public void Blocked(string tools)
    {
        if (tools == _blocked) return;
        _blocked = tools;
        if (tools.Length > 0) Send($"nothing can run, because {tools} cannot be called");
    }

    bool _stuck;

    /// <summary>The run rests, and work gave up. Said once, until nothing has given up any more.</summary>
    public void Stuck()
    {
        if (GaveUp.Count > 0 && !_stuck) Send($"building is stuck, {Gave(GaveUp.Count)} up");
        _stuck = GaveUp.Count > 0;
    }

    /// <summary>
    /// Runs the command on the NOTIFY line of machine.md, with one line of text as its last argument. Nothing waits for
    /// it, and what goes wrong in it is only logged. Espalier itself sends nothing anywhere.
    /// </summary>
    public void Send(string text)
    {
        string line = Plain($"{_app.Name}: {text}");
        if (Taken != null) { Taken(line); return; }
        var command = Split(_app.Machine.Setting("NOTIFY", ""));
        if (command.Count == 0) return;
        _ = Task.Run(async () =>
        {
            try
            {
                var psi = new ProcessStartInfo(command[0]) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, WorkingDirectory = _app.Home };
                foreach (string x in command.Skip(1).Append(line)) psi.ArgumentList.Add(x);
                foreach (string k in _app.Machine.List("STRIP", Callers.DefaultStrip)) psi.Environment.Remove(k);
                using var p = Process.Start(psi);
                if (p == null) return;
                p.StandardInput.Close();
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                try { await p.WaitForExitAsync(limit.Token); }
                catch (OperationCanceledException) { p.Kill(true); Log?.WriteLine("  note    The NOTIFY command had not ended after a minute, and was ended."); return; }
                if (p.ExitCode != 0) Log?.WriteLine($"  note    The NOTIFY command ended with exit code {p.ExitCode}.");
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
            {
                Log?.WriteLine($"  note    The NOTIFY command could not be run: {e.Message}");
            }
        });
    }

    public TextWriter? Log;

    /// <summary>
    /// The text of a notice, kept to letters, digits and plain marks, and to 200 characters. A model wrote part of it,
    /// and it is put on a command line: a batch file or a shell would act on a quote, a percent sign or an ampersand.
    /// </summary>
    public static string Plain(string text)
    {
        string s = Regex.Replace(Regex.Replace(text, @"[^\p{L}\p{Nd} .,:/?_-]", " "), " {2,}", " ").Trim().TrimStart('-', '/');
        return s.Length > 200 ? s[..197].TrimEnd() + "..." : s;
    }

    /// <summary>A command line taken apart at its spaces, with what is in double quotes kept whole.</summary>
    public static List<string> Split(string command) =>
        Regex.Matches(command, "\"([^\"]*)\"|(\\S+)").Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Where(x => x.Length > 0).ToList();

    // ---------- the log ----------

    /// <summary>What the run prints, on the console and in run.log. In the log each line begins with its time.</summary>
    public sealed class Tee : TextWriter
    {
        readonly TextWriter _console;
        readonly StreamWriter _file;
        readonly object _one = new();

        public Tee(TextWriter console, string file)
        {
            _console = console;
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            // Opened so that the page, or an editor, can read it while the run goes.
            _file = new StreamWriter(new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(false)) { AutoFlush = true };
        }

        public override Encoding Encoding => Encoding.UTF8;
        public override void Write(char value) => Write(value.ToString());
        public override void Write(string? value) { if (value != null) WriteLine(value.TrimEnd('\r', '\n')); }

        public override void WriteLine(string? value)
        {
            lock (_one)
            {
                _console.WriteLine(value);
                foreach (string l in (value ?? "").Replace("\r\n", "\n").Split('\n'))
                    if (l.Trim().Length > 0)
                        try { _file.WriteLine($"{T.Now()}  {l.TrimEnd()}"); } catch (Exception e) when (e is IOException or ObjectDisposedException) { }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) lock (_one) _file.Dispose();
            base.Dispose(disposing);
        }
    }
}
