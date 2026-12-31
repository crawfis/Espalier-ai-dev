using System.Globalization;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// A new build of the whole application, asked for by a person. Once a build has been kept, a run mends the pieces and
/// leaves the application as it was assembled. While a new build is asked for, every run does what a run with --publish
/// does: it assembles the application from what is chosen now and examines it, before the issues kept for later. The
/// asking ends by itself when a later build is kept.
/// </summary>
static class NewBuild
{
    /// <summary>In the state only while a new build is asked for: the build that was the latest then, who asked, and when.</summary>
    public const string AskedFile = ".build";

    /// <summary>Who asked for a new build and when, and the build that was the latest then. Null where nobody has.</summary>
    public static (string Since, string By, string At)? Asked(App a)
    {
        if (!a.Has(AskedFile)) return null;
        var l = T.Read(a.Rel(AskedFile));
        // Who asked may be more than one word. When is the last of the line.
        string by = (T.Get(l, "BY") ?? "").Trim();
        int cut = by.LastIndexOf(' ');
        return (T.Get(l, "SINCE") ?? "", cut < 0 ? by : by[..cut], cut < 0 ? "" : by[(cut + 1)..]);
    }

    /// <summary>
    /// The pieces whose chosen code is not what the latest kept build was made of. Unlike Flow.SincePublished, it is
    /// measured from the build a person is shown, also while a later one is being assembled or examined.
    /// </summary>
    public static List<string> Since(App a)
    {
        if (Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root) return new();
        var nodes = a.Nodes();
        return Flow.NotIn(nodes, root, kept.Version.Split('/')[^1], nodes.Where(x => !x.IsAlt && x.Key != "tree" && x.Chosen != null));
    }

    /// <summary>The build that has been assembled after the latest kept one, and is not kept yet. Null where there is none.</summary>
    public static string? Newer(App a) =>
        Flow.LatestKept(a) is { } kept && a.FindNode("tree") is { State: "chosen", Chosen: { } chosen } && chosen != kept.Version ? chosen : null;

    /// <summary>
    /// A new build would differ from the latest kept one: a piece was built again since, a piece holds copies of code
    /// that has changed, or the application itself was set aside to be assembled again.
    /// </summary>
    public static bool SomethingToMake(App a) =>
        Flow.LatestKept(a) != null && (a.FindNode("tree") is not { State: "chosen" } || Since(a).Count > 0 || Flow.Behind(a.Nodes()).Count > 0);

    /// <summary>A person asks for a new build. What was done, in a sentence.</summary>
    public static string Ask(App a, string? by = null)
    {
        using (a.Lock()) return AskHeld(a, by ?? Environment.UserName, "owner");
    }

    /// <summary>The same, for one that holds the state already. The kept build's record says when one was last asked for after it.</summary>
    static string AskHeld(App a, string who, string role)
    {
        var kept = Flow.LatestKept(a) ?? throw new EspalierError("No build has been kept yet. The first one is assembled by itself, once every system is built.");
        if (Asked(a) != null) return "A new build is asked for already.";
        if (!SomethingToMake(a)) throw new EspalierError($"Nothing has been built again since {kept.Version}, so a new build would be the same.");
        string now = T.Now();
        T.Write(a.Rel(AskedFile), new[] { $"SINCE: {kept.Version}", $"BY: {who} {now}" });
        if (a.FindNode("tree") is { } root)
        {
            string name = kept.Version.Split('/')[^1];
            var record = T.Read(root.VersionFile(name));
            T.Set(record, AskedAfter, $"{now} : by {who}");
            root.WriteVersion(name, record);
        }
        a.Ledger(role, who, kept.Version, "", 0, "asked for a new build of the whole application");
        return "A new build is asked for.";
    }

    /// <summary>The person takes it back. What is being assembled or examined by then goes on.</summary>
    public static string TakeBack(App a, string? by = null)
    {
        using (a.Lock())
        {
            if (Asked(a) == null) return "No new build was asked for.";
            File.Delete(a.Rel(AskedFile));
            a.Ledger("owner", by ?? Environment.UserName, "-", "", 0, "took back asking for a new build");
        }
        return "No new build is made. The pieces go on being mended, and the build stays as it is." +
               (Setting(a) is { Kind: not "asked" } when ? $" New builds are still made {when.Says}: the next one is asked for when that comes round." : "");
    }

    /// <summary>The asking is over once a later build is kept, or nothing is left that a new build would change.</summary>
    public static void Tidy(App a)
    {
        if (Asked(a) is not { } asked) return;
        if (Flow.LatestKept(a) is { } kept && kept.Version != asked.Since || !SomethingToMake(a)) File.Delete(a.Rel(AskedFile));
    }

    // ---------- new builds made without being asked for each time ----------

    /// <summary>The line of roles.md that says when new builds are made: "new build: when asked", "when quiet", "every 3h" or "at 02:00".</summary>
    public const string SettingLine = "new build";

    /// <summary>The line of a kept build's record that says when a new build was last asked for after it, and by whom.</summary>
    public const string AskedAfter = "NEW BUILD ASKED";

    /// <summary>Who asked, where the setting did.</summary>
    public const string BySetting = "the setting";

    /// <summary>The shortest time between two builds that the setting makes. Trying the whole application takes about that long.</summary>
    public static readonly TimeSpan Shortest = TimeSpan.FromHours(1);

    /// <summary>
    /// When new builds are made. Kind is "asked": only when a person asks; "quiet": whenever pieces have been built again;
    /// "every": after so long; "at": at a time of day.
    /// </summary>
    public readonly record struct Timing(string Kind, TimeSpan Every = default, TimeSpan At = default)
    {
        /// <summary>As the line of roles.md has it.</summary>
        public string Line => Kind switch
        {
            "quiet" => "when quiet",
            "every" => Every.TotalHours >= 1 && Every.TotalMinutes % 60 == 0 ? $"every {Every.TotalHours:0}h" : $"every {Every.TotalMinutes:0}m",
            "at" => $"at {At:hh\\:mm}",
            _ => "when asked",
        };

        /// <summary>In words that follow "new builds are made".</summary>
        public string Says => Kind switch
        {
            "quiet" => "whenever pieces have been built again and the work in hand is done",
            "every" => Every.TotalMinutes % 60 == 0 ? $"every {(Every.TotalHours == 1 ? "hour" : $"{Every.TotalHours:0} hours")}, where pieces have been built again" : $"every {Every.TotalMinutes:0} minutes, where pieces have been built again",
            "at" => $"each day at {At:hh\\:mm}, where pieces have been built again",
            _ => "only when you ask",
        };
    }

    /// <summary>What the line of roles.md says. A line that cannot be read is no setting: builds are made when asked for.</summary>
    public static Timing Setting(App a) => Read(T.Get(a.Seats, SettingLine) ?? "");

    public static Timing Read(string words)
    {
        string w = words.Trim().ToLowerInvariant();
        if (w is "when quiet" or "quiet") return new("quiet");
        if (Regex.Match(w, @"^every\s+(\d+(?:\.\d+)?)\s*(h|hours?|m|mins?|minutes?)$") is { Success: true } e)
        {
            double n = double.Parse(e.Groups[1].Value, CultureInfo.InvariantCulture);
            var every = e.Groups[2].Value.StartsWith('h') ? TimeSpan.FromHours(n) : TimeSpan.FromMinutes(n);
            if (every > TimeSpan.Zero) return new("every", Every: every);
        }
        if (Regex.Match(w, @"^at\s+(\d{1,2}):(\d\d)$") is { Success: true } t && int.Parse(t.Groups[1].Value) < 24 && int.Parse(t.Groups[2].Value) < 60)
            return new("at", At: new TimeSpan(int.Parse(t.Groups[1].Value), int.Parse(t.Groups[2].Value), 0));
        return new("asked");
    }

    /// <summary>A person says when new builds are made. It is written to roles.md, which a run reads again when it changes.</summary>
    public static string Set(App a, Timing when, string? by = null)
    {
        if (when.Kind == "every" && when.Every < Shortest) throw new EspalierError("Trying the whole application takes about an hour, so builds are made an hour apart or more.");
        string file = a.Rel("roles.md");
        using (a.Lock())
        {
            var l = T.Read(file);
            int at = l.FindIndex(x => x.StartsWith(SettingLine + ":", StringComparison.OrdinalIgnoreCase));
            if (at >= 0) l[at] = $"{SettingLine}: {when.Line}";
            else l.Insert(Math.Max(l.FindIndex(x => x.StartsWith("ask:", StringComparison.OrdinalIgnoreCase)), l.FindIndex(x => x.StartsWith("owner:", StringComparison.OrdinalIgnoreCase))) + 1, $"{SettingLine}: {when.Line}");
            T.Write(file, l);
            a.RereadSeats(always: true);
            a.Ledger("owner", by ?? Environment.UserName, "app", "roles.md", 0, $"chose when new builds are made: {SettingLine}: {when.Line}");
        }
        return $"From now on, new builds are made {when.Says}.";
    }

    /// <summary>
    /// The setting asks for a new build now: one is kept, pieces have been built again since, none is asked for or on its
    /// way, and its time has come. The time is counted from when the kept build was assembled, or from when a new one was
    /// last asked for after it, so one that a person took back is not asked for again at once.
    /// </summary>
    public static bool Due(App a, DateTimeOffset now)
    {
        var when = Setting(a);
        if (when.Kind == "asked" || Asked(a) != null || Newer(a) != null) return false;
        if (Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root || root.State == "building" || !SomethingToMake(a)) return false;
        if (when.Kind == "quiet") return true;
        string name = kept.Version.Split('/')[^1];
        var last = new DateTimeOffset(root.BuiltAt(name), TimeSpan.Zero);
        string asked = (T.Get(T.Read(root.VersionFile(name)), AskedAfter) ?? "").Split(" : ")[0];
        if (DateTimeOffset.TryParse(asked, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at) && at > last) last = at;
        if (when.Kind == "every") return now - last >= when.Every;
        // The time of day that came last, as this computer's clock has it.
        var turn = new DateTimeOffset(now.Date + when.At, now.Offset);
        if (turn > now) turn = turn.AddDays(-1);
        return last < turn;
    }

    /// <summary>Asks for a new build where the setting says it is time. For a run that holds the state. What was done, or null.</summary>
    public static string? OnSetting(App a, DateTimeOffset now)
    {
        if (!Due(a, now)) return null;
        AskHeld(a, BySetting, "espalier");
        return $"A new build is asked for, since new builds are made {Setting(a).Says}. It is made once the work in hand is done.";
    }
}
