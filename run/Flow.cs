using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>One role call that could run now.</summary>
record Job(string Role, string Target, string Model, string Variant = "")
{
    public string Key => $"{Role}|{Target}|{Model}|{Variant}";
    public override string ToString() => $"{Role} {Target}{(Variant.Length > 0 ? " " + Variant : "")} [{Model}]";
}

/// <summary>
/// What is ready, worked out from the state files alone. method/orchestration.md states these
/// rules in words. Nothing here waits on a person: a point that is open is built on at its
/// current rule, and only a part that is not built yet holds up its assembly.
/// </summary>
static class Flow
{
    public static readonly string[] NeedTools = { "cataloger", "surveyor", "outfitter", "binder", "question-writer", "comparer", "examiner", "follow-up", "repair", Looks.Seat, Design.Seat, Review.Seat, Documents.Role };

    /// <summary>
    /// Tries of this call that came to nothing since it last worked. A call that could not run at
    /// all (the tool was missing, signed out or over its limit) is not counted: that is the
    /// tool's trouble, not the call's, and the scheduler stops using that tool for the run instead.
    /// Nor is a call that was cut off when its run was closed.
    /// </summary>
    public static int Failures(List<CallRecord> calls, string key)
    {
        int n = 0;
        foreach (var c in calls.Where(c => c.Key == key && !c.Before))
            n = c.Result.StartsWith("ok") ? 0
                : c.Result == "running" || c.Result.StartsWith("failed") || c.Result.StartsWith("stopped") ? n
                : c.Result.StartsWith("did not fit") ? n + 2          // trying again cannot help
                : n + 1;
        return n;
    }

    static bool Stuck(List<CallRecord> calls, Job job) => Failures(calls, job.Key) >= 2;

    /// <summary>How the note on a call that is not started again begins.</summary>
    public const string StoppedAfter = "Stopped after two tries: ";

    /// <summary>Why a call that gave up came to nothing, as its last try has it: what kept it from writing, or what was wrong with its reply.</summary>
    public static string WhyGaveUp(List<CallRecord> calls, Job job)
    {
        var last = calls.LastOrDefault(c => c.Key == job.Key && !c.Before && c.Result != "running" && !c.Result.StartsWith("stopped"));
        if (last == null) return "no reason was recorded";
        int at = last.Refused.IndexOf(": ", StringComparison.Ordinal);
        string why = last.Refused.Length > 0 ? "it was not allowed to write its files: " + last.Refused[(at + 2)..] : T.OneLine(last.Result);
        if (why.StartsWith("unusable: ")) why = why["unusable: ".Length..];
        return why.Length > 320 ? why[..320].TrimEnd() + "..." : why;
    }

    /// <summary>
    /// The call another process has running that does this job's work, if there is one. It is the
    /// same role on the same target. The variant counts where it names a different piece of work (a
    /// version to build, an answer to push back on, a batch to check), and not where it is only how
    /// the same work is done, such as a first writing or a revision. The model counts only for the
    /// roles that run once for each model that holds the seat.
    /// </summary>
    public static CallRecord? InHand(List<CallRecord> elsewhere, Job job) => elsewhere.FirstOrDefault(c =>
        c.Role == job.Role && c.Target == job.Target
        && (c.Variant == job.Variant || job.Role is not ("builder" or "pushback" or "collision"))
        && (c.Model == job.Model || job.Role is not ("pushback" or "collision" or "question-writer" or Design.Seat)));

    /// <summary>
    /// The model that pushes back on a rule taken from the briefs: one that wrote neither brief. A
    /// model whose tool cannot be called just now is passed over while another holds the seat.
    /// </summary>
    public static Model? SettlePusher(App a, Point p, ISet<string>? down = null)
    {
        var writers = p.Briefs().Select(b => b.Writer).ToList();
        var seat = a.SeatModels("pushback");
        if (seat.Where(m => down?.Contains(m.Via) != true).ToList() is { Count: > 0 } up) seat = up;
        return seat.FirstOrDefault(m => !writers.Contains(m.Name)) ?? seat.FirstOrDefault();
    }

    /// <summary>The rules no collision check has read yet, and a name for that batch.</summary>
    public static (string Key, List<string> Entries) CollisionBatch(App a)
    {
        var covered = T.Read(a.Rel("points/collisions/covered.txt")).ToHashSet();
        var entries = new List<string>();
        foreach (var p in a.Points().Where(p => !p.Dropped && !p.ReadsBack))
        {
            var last = p.Answers.LastOrDefault(x => x.Status is "read back" or "current");
            if (last != null && !covered.Contains($"{p.Id}#{last.N}")) entries.Add($"{p.Id}#{last.N}");
        }
        uint h = 2166136261;
        foreach (char c in string.Join(",", entries)) h = (h ^ c) * 16777619;
        return ($"b{h:x8}", entries);
    }

    static void Choose(Node n, IEnumerable<Node> alts, string version)
    {
        // A version chosen now has not been tried as a whole, even where it carries the name of one that was.
        T.Remove(n.L, "EXAMINED");
        T.Remove(n.L, "CHOSEN BY");
        T.Remove(n.L, StandInWork.BuildAgain);
        T.Set(n.L, "CHOSEN", version);
        n.Set("STATE", "chosen");
        foreach (var x in alts) x.Set("STATE", "chosen");
    }

    /// <summary>How a builder's RAN line begins when it could not build or run what it wrote.</summary>
    public const string NotRun = "NOT RUN";

    /// <summary>
    /// True if the model that built a version ran it. A model without tools writes code that it
    /// cannot build or run. One with tools can be kept from it, and then says so: its RAN line begins
    /// NOT RUN, or says nothing at all. Either way the comparer builds and runs what was written
    /// before it can be chosen. A record with no RAN line was not written by a builder's reply.
    /// </summary>
    public static bool WasRun(App a, List<string> version)
    {
        if (T.Get(version, "BUILT BY") is { Length: > 0 } by && a.Machine.Models.TryGetValue(by.Trim(), out var m) && m != null && !m.Tools) return false;
        return T.Get(version, "RAN") is not { } ran || (ran.Trim().Length > 0 && !ran.TrimStart().StartsWith(NotRun, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The pieces a spec uses that are not built yet. A piece is built against the code of what it
    /// uses, so those go first. One that could not be built before this spec, because it uses this
    /// spec in turn or holds it as one of its parts, is not waited for: this spec is then built
    /// against what that piece offers.
    /// </summary>
    public static List<Node> UnbuiltUses(Node n, List<Node> nodes)
    {
        var byPiece = nodes.ToDictionary(x => x.Piece, x => x);
        List<Node> Needs(Node x) => x.UsesPieces.Where(byPiece.ContainsKey).Select(u => byPiece[u])
            .Concat(nodes.Where(k => k.ParentKey == x.Key && !k.IsAlt)).Where(y => y.Key != x.Key).DistinctBy(y => y.Key).ToList();
        bool Reaches(Node from, Node to)
        {
            var seen = new HashSet<string>();
            var todo = new Stack<Node>(new[] { from });
            while (todo.Count > 0)
                foreach (var next in Needs(todo.Pop()))
                {
                    if (next.Key == to.Key) return true;
                    if (seen.Add(next.Key)) todo.Push(next);
                }
            return false;
        }
        return n.UsesPieces.Where(byPiece.ContainsKey).Select(u => byPiece[u])
            .Where(x => x.Key != n.Key && x.ParentKey != n.Key && x.State != "chosen" && !Reaches(x, n)).DistinctBy(x => x.Key).ToList();
    }

    public static void Choose(App a, Node n, string version) =>
        Choose(n, a.Nodes().Where(k => k.ParentKey == n.Key && k.IsAlt), version);

    /// <summary>Why a version was set aside when the comparer found a fault in every version it was given.</summary>
    public const string Faulty = "the comparer found a fault in every version";
    /// <summary>Why a version is set aside when the examiner, trying the whole application, names its piece as the one at fault.</summary>
    public const string FoundByExaminer = "the examiner found a fault in it";
    /// <summary>Why a version is set aside when a comparer, running a piece that uses it or holds it, names its piece as the one at fault.</summary>
    public const string FoundFromAbove = "the comparer of a piece that uses it found a fault in it";
    /// <summary>The line of a spec that holds what a builder reported about its chosen version, until the comparer has looked.</summary>
    public const string Questioned = "QUESTIONED";
    /// <summary>The line of a spec that names a chosen version the comparer looked at after a report, and that stood.</summary>
    public const string Stood = "STOOD";

    /// <summary>
    /// A role that ran a piece pinned a fault on it: its versions are set aside and it is built again,
    /// by the next model in turn, which is given the evidence. Twice at most for each kind of finder,
    /// so that a fault no builder can mend does not go round for ever. False where nothing was sent back.
    /// </summary>
    public static bool SendBack(App a, Node atFault, string reason, string evidence)
    {
        if (atFault.IsAlt || atFault.Key == "tree" || atFault.Live().Count == 0) return false;
        // One round for each finding that sent it back, however many versions it had then.
        int rounds = atFault.Versions().Select(v => T.Get(v.L, "SUPERSEDED") ?? "").Where(r => r.StartsWith(reason)).Distinct().Count();
        if (rounds >= 2) return false;
        atFault.Supersede($"{reason}: {evidence}");
        T.Set(atFault.L, "FAULTS", evidence);
        atFault.Set("STATE", "bound");
        return true;
    }

    /// <summary>What builders of pieces that use this one have reported about the version that is chosen now, and the comparer has not looked at yet.</summary>
    public static List<string> Reports(Node n) =>
        n.Chosen is { } chosen ? T.All(n.L, Questioned).Where(q => q.StartsWith(chosen + " : ", StringComparison.Ordinal)).ToList() : new();

    /// <summary>
    /// The pieces built on a piece, the one above it and every one that uses it, are built again. Not one that refers to
    /// the piece's src folder: what is chosen is put there, and the pieces that use it are given an issue where it differs.
    /// </summary>
    public static int RebuildUsers(App a, Node n, string why)
    {
        int again = 0;
        foreach (var m in a.Nodes().Where(m => !m.IsAlt && m.Key != n.Key && (m.UsesPieces.Contains(n.Piece) || m.Key == n.ParentKey)
                                               && m.Live().Any(v => !Node.FollowsSrc(v.L))))
        {
            m.Supersede(why);
            if (m.State is "building" or "compared" or "chosen") m.Set("STATE", "bound"); else m.Save();
            again++;
        }
        return again;
    }

    /// <summary>
    /// What a comparison leaves a node in. The comparer names the versions that go forward, best
    /// first, by the version's name or by the folder its code is in. The first one that is a live
    /// version is chosen. Where none goes forward because the fault is in a piece below, which was
    /// sent back, this one is built again after that piece. Where none goes forward and no question
    /// was put to a person, every version had a fault: they are set aside and the piece is built
    /// again, by the next model in turn, which is given the evidence. After two such rounds it waits
    /// for the owner.
    /// </summary>
    /// <param name="raisedPoint">The comparer raised a question that someone is asked. One decided as a detail asks nobody.</param>
    /// <param name="sentBack">The pieces below this one that the comparer found at fault and that were sent back to be built again.</param>
    public static string Compared(App a, Node n, string forwardLine, string evidence, bool raisedPoint, List<string>? sentBack = null)
    {
        var alts = a.Nodes().Where(k => k.ParentKey == n.Key && k.IsAlt).ToList();
        var live = alts.Prepend(n).SelectMany(s => s.Live().Select(v => $"{s.Piece}/{v.Name}")).ToList();
        string? forward = System.Text.RegularExpressions.Regex.Split(forwardLine, @"[,;\s]+")
            .Select(x => x.Trim('`', '.', '"', '\'').Replace('\\', '/').TrimEnd('/'))
            .Select(x => live.FirstOrDefault(l => l == x || l.EndsWith("/" + x) || x.EndsWith("/" + l)))
            .FirstOrDefault(x => x != null);
        if (forward != null) { Choose(n, alts, forward); return ""; }
        if (sentBack is { Count: > 0 })
        {
            // Its own versions are not the ones at fault. They are set aside when the piece below has been built again.
            n.Set("STATE", "building");
            return $" (no version went forward: it is built again after {string.Join(", ", sentBack)}, where the fault was found)";
        }
        if (raisedPoint) return " (no version went forward: a person is asked)";
        int rounds = n.Versions().Count(v => (T.Get(v.L, "SUPERSEDED") ?? "").StartsWith(Faulty)) / Math.Max(1, n.Sets);
        if (rounds >= 2) return " (no version went forward, after it was built again twice: it waits for the owner)";
        SetAside(a, n, evidence);
        return " (no version went forward: it is built again)";
    }

    /// <summary>Every version of a piece is set aside for what the comparer found, and the piece is built again with the evidence in hand.</summary>
    public static void SetAside(App a, Node n, string evidence)
    {
        foreach (var s in a.Nodes().Where(k => k.ParentKey == n.Key && k.IsAlt).Prepend(n))
        {
            s.Supersede($"{Faulty}: {evidence}");
            if (s.Key == n.Key) T.Set(s.L, "FAULTS", evidence);
            s.Set("STATE", "bound");
        }
    }

    /// <summary>
    /// A node that was compared and has nothing chosen, where the comparer's reply is on record: the
    /// reply is read again. It mends a comparison whose FORWARD line was not understood when it came in.
    /// </summary>
    static void TidyCompared(App a)
    {
        List<CallRecord>? calls = null;
        foreach (var n in a.Nodes())
        {
            // It no longer waits for someone to say what is done with it.
            if ((n.State != "compared" || T.Get(n.L, "CHOSEN") != null) && (T.Get(n.L, StandInWork.Asked) != null || T.Get(n.L, StandInWork.Put) != null))
            {
                StandInWork.Clear(n.L);
                n.Save();
            }
            if (n.IsAlt || n.State != "compared" || T.Get(n.L, "CHOSEN") != null || T.Get(n.L, "EVIDENCE") is not { } evidence) continue;
            calls ??= a.Calls();
            var last = calls.LastOrDefault(c => c.Role == "comparer" && c.Target == n.Key && c.Result.StartsWith("ok"));
            if (last == null) continue;
            string reply = T.ReadText(a.Rel($"calls/{last.Folder}/reply.md"));
            if (T.Label(reply, "FORWARD") is not { } forward) continue;
            // It waits only while a question the comparer raised is still open and with someone. One the stand-in answered is built on.
            bool asked = System.Text.RegularExpressions.Regex.Matches(T.OneLine(T.Label(reply, "POINTS")), @"P\d{4}")
                .Select(m => new Point(a, m.Value)).Any(p => p.L.Count > 0 && p.State == "open" && !p.Decided && p.Last is not { InPlace: true, Status: "read back" or "current" });
            Compared(a, n, T.OneLine(forward), evidence, asked);
            // Its comparisons ran out: from now on it waits for a person, or for the stand-in in their place.
            if (n.State == "compared" && !asked && T.Get(n.L, StandInWork.Asked) == null) n.Set(StandInWork.Asked, T.Now());
        }
    }

    static bool IsNone(string s) => s.Length == 0 || s.Trim().TrimEnd('.').Equals("NONE", StringComparison.OrdinalIgnoreCase);

    /// <summary>A rule changed: every spec that rests on the point is stale and is written again.</summary>
    public static void Spread(App a, string pointId, string why)
    {
        // A point raised on the frame, or between answers to such points: the frame states the old
        // rule, so it is written again too.
        var point = new Point(a, pointId);
        if (a.Has("frame.md") && point.RaisedByRole is "framer" or "collision" or "overseer") T.Append(a.Rel("frame-stale.md"), $"{pointId} {why}");
        // A point on what the application is built with: the outfit states the old rule, so it is written again.
        if (a.Has("outfit.md") && point.RaisedByRole == "outfitter") T.Append(a.Rel("outfit-stale.md"), $"{pointId} {why}");
        // A point on the layers or on what a system offers: the architecture states the old rule, so it is written again.
        if (a.Has("architecture.md") && point.RaisedByRole == "architect") T.Append(a.Rel("architecture-stale.md"), $"{pointId} {why}");
        // A question that arose between other answers changes what rests on those answers as well.
        var ids = point.Touches.Append(pointId).ToHashSet();
        // A point raised on a piece by a role that built it, compared it or tried the whole application was not
        // there when the piece's spec was written, so no spec rests on it. The spec it was raised on takes it in.
        string? raisedOn = a.TakenInBy(point)?.Key;
        foreach (var n in a.Nodes())
            if (n.RestsOn.Any(ids.Contains) || n.Key == raisedOn)
                Change(n, $"{pointId} changed", $"{pointId} {why}");
        Interrupted(a, point, why);
    }

    /// <summary>
    /// A point raised with INTERRUPT: yes says that what another system offers must change. The piece
    /// that raised it cannot write that system's spec, and neither can its own reading. The spec above
    /// the piece can: it is read again with the rule in hand, and writes again what must change.
    /// </summary>
    static void Interrupted(App a, Point p, string why)
    {
        if (!p.Interrupt || a.RaisedOnNode(p) is not { } on || on.ParentKey.Length == 0 || a.FindNode(on.ParentKey) is not { } above) return;
        Change(above, $"{p.Id} was settled", $"{p.Id} {why}: {on.Piece} raised it because what a piece beside it offers must change");
    }

    /// <summary>
    /// Marks a spec stale: what was built from it no longer counts, and it is read again. A spec that
    /// is stale already is given the new reason beside the ones it has, so that a change that comes
    /// while it is being read again is not lost when that reading is applied.
    /// </summary>
    public static void MarkStale(Node n, string superseded, string because)
    {
        if (n.State == "stale")
        {
            string was = T.Get(n.L, "STALE BECAUSE") ?? "";
            if (!was.Split("; ").Contains(because)) n.Set("STALE BECAUSE", was.Length > 0 ? $"{was}; {because}" : because);
            return;
        }
        n.Supersede(superseded.Length > 0 ? superseded : because);
        T.Set(n.L, "STALE BECAUSE", because);
        n.Set("STATE", "stale");
    }

    /// <summary>The line of a spec that holds a change that is waiting for the work in hand: what its versions are set aside for, and why the spec is read again.</summary>
    public const string Waiting = "WAITING CHANGE";

    /// <summary>
    /// A rule changed under a piece. A piece that is built and chosen is done for now: the change is
    /// kept on its spec and waits, so that the changes that arrive while other work is going are
    /// taken together and the piece is read and built again once. It is taken when the work in hand
    /// is done, or as soon as the piece is set aside for any other reason. A piece that is not
    /// chosen is read again at once, as before.
    /// </summary>
    public static void Change(Node n, string superseded, string because)
    {
        if (n.State != "chosen" || n.Live().Count == 0) { MarkStale(n, superseded, because); return; }
        string line = $"{(superseded.Length > 0 ? superseded : because)} | {because}";
        if (!T.All(n.L, Waiting).Contains(line)) T.Add(n.L, Waiting, line);
        n.Save();
    }

    /// <summary>Takes the changes that were waiting on a spec: it is read again for all of them at once.</summary>
    static bool TakeWaiting(Node n)
    {
        var lines = T.All(n.L, Waiting);
        if (lines.Count == 0) return false;
        T.Remove(n.L, Waiting);
        n.Save();
        foreach (var parts in lines.Select(l => l.Split(" | ", 2)))
            MarkStale(n, parts[0], parts.Length > 1 ? parts[1] : parts[0]);
        return true;
    }

    /// <summary>
    /// A point was settled at the rule already in force: answered as it was proposed, or accepted by
    /// the models. Nothing that rests on it has to change. Two things still do. What the examiner
    /// raised, it raised on the application as built, which does not do it yet: the application's spec
    /// is read again, and the rule is carried down from there. And a comparer that put no version
    /// forward and asked instead has had its piece wait for this.
    /// </summary>
    public static void Settled(App a, Point p, string why)
    {
        Interrupted(a, p, why);
        if (a.TakenInBy(p) is not { } on) return;
        if (p.RaisedByRole == "examiner")
            Change(on, $"{p.Id} was settled", $"{p.Id} {why}: the examiner raised it on the application as built, which does not do it yet");
        else if (on.State == "compared" && on.Chosen == null)
            MarkStale(on, $"{p.Id} was settled", $"{p.Id} {why}: its versions were compared, and none was put forward until this was settled");
    }

    /// <summary>The line of a spec that counts how often it went stale because one piece it uses changed what it offers.</summary>
    public const string StaleFor = "STALE FOR";

    /// <summary>How often a spec has gone stale because this piece changed what it offers.</summary>
    public static int TimesStaleFor(Node n, string piece) =>
        T.All(n.L, StaleFor).Select(x => x.Split(" : ")).Where(x => x.Length == 2 && x[0].Trim() == piece)
            .Select(x => int.TryParse(x[1].Trim(), out int k) ? k : 0).DefaultIfEmpty(0).Max();

    static void CountStaleFor(Node n, string piece, int times)
    {
        n.L.RemoveAll(l => l.StartsWith($"{StaleFor}: {piece} : ", StringComparison.Ordinal));
        if (times > 0) T.Add(n.L, StaleFor, $"{piece} : {times}");
    }

    /// <summary>
    /// What a piece offers changed: every spec that uses it is stale and is written again. A spec
    /// that the same piece has already sent back three times is left alone and a held guess says
    /// so, so two pieces that keep changing what they offer each other cannot go round for ever.
    /// The count is kept for each piece it uses, so a spec is still written again when another
    /// piece changes, however often it has been written before. Overturning the guess writes it again.
    /// </summary>
    public static void SpreadOffer(App a, string piece, List<string> alreadyWritten)
    {
        foreach (var n in a.Nodes())
        {
            // One that only gathers its code takes the code as it is, whatever it offers.
            if (!n.CallsPieces.Contains(piece) || alreadyWritten.Contains(n.Key + "/spec.md")) continue;
            // It is being read again already: the reason is kept, so that a reading begun before this change is followed by another.
            if (n.State == "stale") { MarkStale(n, "", $"what {piece} offers changed"); continue; }
            int times = TimesStaleFor(n, piece);
            if (times >= 3)
            {
                var id = a.NewId("F");
                T.Write(a.Rel($"flags/{id}.md"), new[]
                {
                    $"FLAG: {id}", "BY: Espalier", $"ON: {n.Piece}",
                    $"ASSUMED: {n.Piece} still fits, although what {piece} offers changed again. It has been written again {times} times for that piece and was left as it is.",
                    "STATE: held",
                });
                continue;
            }
            n.Supersede($"what {piece} offers changed");
            T.Set(n.L, "STALE BECAUSE", $"what {piece} offers changed");
            CountStaleFor(n, piece, times + 1);
            n.Set("STATE", "stale");
        }
    }

    /// <summary>
    /// A guess Espalier itself wrote, that a spec still fits, was overturned: the spec is written
    /// again, and the count that kept it from being written starts over.
    /// </summary>
    public static bool WriteAgain(App a, string piece, string why)
    {
        if (a.FindNode(piece) is not { } n) return false;
        n.L.RemoveAll(l => l.StartsWith(StaleFor + ":", StringComparison.Ordinal));
        n.Save();
        Change(n, why, why);
        return true;
    }

    /// <summary>The models that read the platform's parts: the cataloger seat, or the surveyor's where an application has none.</summary>
    public static List<Model> CatalogSeat(App a) => a.SeatModels("cataloger") is { Count: > 0 } seat ? seat : a.SeatModels("surveyor");

    /// <summary>Which model reads part number i. The parts are shared out among the seat's models that have tools.</summary>
    public static Model? PickCataloger(App a, int i)
    {
        var seat = CatalogSeat(a);
        var able = seat.Where(m => m.Tools).ToList();
        return able.Count > 0 ? able[i % able.Count] : seat.FirstOrDefault();
    }

    /// <summary>
    /// The platform moved to a new commit. A part none of whose files changed is still read, and so
    /// is the list of parts when every changed file belongs to a part or was left out on purpose.
    /// Those are marked as read at the new commit with no call. The rest are left for the cataloger.
    /// </summary>
    static void TidyPack(App a)
    {
        if (!Directory.Exists(a.Platform)) return;
        string at = a.PlatformAt();
        if (at.Length == 0) return;
        bool Behind(string was) => was.Length > 0 && was != at;
        if (a.Pack() is var seen && !Behind(seen.PartsAt) && !seen.Parts.Any(p => Behind(p.ReadAt))) return;
        using var _ = a.PackLock();
        var pack = a.Pack();
        bool changed = false;
        List<string>? Since(string was) => was == Pack.Unversioned ? new() : a.Changed(was, at);
        if (Behind(pack.PartsAt) && Since(pack.PartsAt) is { } files && files.All(pack.Covers))
        {
            pack.PartsAt = at;
            changed = true;
        }
        foreach (var p in pack.Parts.Where(p => Behind(p.ReadAt)))
            if (Since(p.ReadAt) is { } theirs && !theirs.Any(p.Owns))
            {
                p.ReadAt = at;
                changed = true;
            }
        if (changed) pack.Save();
    }

    static string Plain(string? x) => System.Text.RegularExpressions.Regex.Replace((x ?? "").ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();

    /// <summary>The model that says what the application is built with: the outfitter seat, or the framer's where an application has none.</summary>
    public static Model? Outfitter(App a) => a.SeatModels("outfitter").FirstOrDefault() ?? a.SeatModels("framer").FirstOrDefault();

    /// <summary>The model that sets the layers and what each system offers: the architect seat, or the decomposer's where an application has none.</summary>
    public static Model? Architect(App a) => a.SeatModels("architect").FirstOrDefault() ?? a.SeatModels("decomposer").FirstOrDefault();

    /// <summary>The model that tries the assembled application: the examiner seat, or the comparer's where an application has none.</summary>
    public static Model? Examiner(App a) => a.SeatModels("examiner").FirstOrDefault() ?? a.SeatModels("comparer").FirstOrDefault();

    /// <summary>The model that weighs what was found: the triage seat, or the framer's where an application has none.</summary>
    public static Model? Triage(App a) => a.SeatModels("triage").FirstOrDefault() ?? a.SeatModels("framer").FirstOrDefault();

    /// <summary>The line of a system's spec that says which of its versions was tried on its own, where the evidence is, and how many faults were named.</summary>
    public const string Tried = "TRIED";
    /// <summary>
    /// On the record of a version that was tried: what was measured against an aim ("29 | missed | what | E0007"),
    /// and what was seen where a degree is left open ("30 | what | E0007").
    /// </summary>
    public const string Measured = "MEASURED", Saw = "SAW";
    /// <summary>The line of an assembled version's record that says it was kept: an examination left nothing to fix in it.</summary>
    public const string Kept = "KEPT";
    /// <summary>The line of an assembled version's record that says the owner accepted it, and what they said.</summary>
    public const string Accepted = "ACCEPTED";

    /// <summary>A system: a piece directly under the application.</summary>
    public static bool IsSystem(Node n) => n.ParentKey == "tree" && !n.IsAlt;

    // ---------- the stand-in ----------

    /// <summary>How an answer by the stand-in begins its BY line, and the name of its role.</summary>
    public const string StandInName = "stand-in";

    /// <summary>The model that answers as the owner would: the stand-in seat's first, or else the framer's.</summary>
    public static Model? StandIn(App a) => a.SeatModels(StandInName).FirstOrDefault() ?? a.SeatModels("framer").FirstOrDefault();

    /// <summary>A point of shape: not a detail. A point whose LEVEL line is missing, or says something else, is taken as one, as it has always been asked.</summary>
    public static bool OfShape(Point p) => !p.Detail;

    /// <summary>
    /// A point that reaches the person at "ask: critical". It is told by who raised it and where, not by judging it:
    /// a point of shape from the framer or the architect, from the outfitter for the owner (the kind of program, and
    /// its language), from a collision check or the overseer, or one that changes what a system offers another.
    /// </summary>
    public static bool Critical(Point p) => OfShape(p) && (p.Interrupt || p.RaisedByRole is "framer" or "architect" or "collision" or "overseer"
                                                           || (p.RaisedByRole == "outfitter" && p.For.Equals("owner", StringComparison.OrdinalIgnoreCase)));

    /// <summary>A point that waits for a person and that nobody has answered: not the briefs' rule, not the stand-in.</summary>
    public static bool WaitsUnanswered(App a, Point p) => p.State == "open" && p.Route == "ask" && !p.ReadsBack && !a.ModelsOnly(p.For)
                                                          && p.Answers.All(x => x.ByMethod) && Board.StageBefore(p) == "question";

    /// <summary>
    /// Why the stand-in answers this point now, or null where it does not. It answers a point that waits for a person
    /// where the ask line of roles.md does not put that point to them, or where it has waited longer than the wait line.
    /// What reads back the owner's own words, or what the overseer did, stays theirs.
    /// </summary>
    public static string? ForStandIn(App a, Point p)
    {
        if (!WaitsUnanswered(a, p)) return null;
        if (NotAsked(a, p) is { } why) return why;
        if (a.Wait is { } wait && p.AskedAt is { } at && DateTimeOffset.Now - at >= wait) return Nobody(wait);
        return null;
    }

    /// <summary>Why roles.md does not put this point to a person, however long it waits, or null where it does.</summary>
    static string? NotAsked(App a, Point p) =>
        a.Asks == "nothing" ? "roles.md says ask: nothing"
        : a.Asks == "critical" && !Critical(p) ? "roles.md says ask: critical, and it is not"
        : !OfShape(p) ? "it is a detail" : null;

    /// <summary>
    /// A point that can be answered before its question is written, and that the stand-in takes as soon as it is
    /// written. A person may still answer it meanwhile, but it does not wait for them.
    /// </summary>
    public static bool TakenOnceWritten(App a, Point p) => p.State == "open" && p.Route == "" && p.Last == null && !p.ReadsBack && !a.ModelsOnly(p.For)
                                                           && NotAsked(a, p) != null;

    /// <summary>Why the stand-in takes what waited for a person longer than the wait line.</summary>
    public static string Nobody(TimeSpan wait) => $"nobody answered it in {(wait.TotalHours >= 1 ? $"{wait.TotalHours:0.#} hours" : $"{wait.TotalMinutes:0} minutes")}";

    /// <summary>The walk-throughs of a frame, by number, each with the points it is marked with, from the heading Walk-throughs to the next heading.</summary>
    public static Dictionary<string, List<string>> WalkThroughs(List<string> frame)
    {
        var walks = new Dictionary<string, List<string>>();
        bool inside = false;
        foreach (var line in frame)
        {
            if (line.StartsWith('#')) { inside = Regex.IsMatch(line, @"^#+\s*Walk-throughs", RegexOptions.IgnoreCase); continue; }
            var m = inside ? Regex.Match(line, @"^\s*(\d+)\.\s+[A-Z][A-Z ,]*\(([^)]*)\)") : Match.Empty;
            if (m.Success) walks[m.Groups[1].Value] = Regex.Matches(m.Groups[2].Value, @"P\d+").Select(x => x.Value).ToList();
        }
        return walks;
    }

    /// <summary>The words of each walk-through's trace, by its number, from the Traces of an architecture. What is in brackets is left out.</summary>
    public static Dictionary<string, List<string>> Traces(List<string> architecture)
    {
        var traces = new Dictionary<string, List<string>>();
        bool inside = false;
        foreach (var line in architecture)
        {
            if (line.StartsWith('#')) { inside = Regex.IsMatch(line, @"^#+\s*Traces", RegexOptions.IgnoreCase); continue; }
            var m = inside ? Regex.Match(line, @"^\s*(\d+)\s*:\s*(.+)$") : Match.Empty;
            if (m.Success) traces[m.Groups[1].Value] = Regex.Matches(Regex.Replace(m.Groups[2].Value, @"\([^)]*\)", " "), @"[\w][\w.-]*").Select(x => x.Value).ToList();
        }
        return traces;
    }

    /// <summary>
    /// The systems whose own breakdown waits for a person, by node, each with what it waits for: a walk-through traced
    /// through the system is marked with a point that waits for a person and that nobody has answered. Waiting on an
    /// answer about one system holds no other, and the breakdown of the application as a whole waits for none.
    /// </summary>
    /// <param name="by">Filled with the points that hold back a system which would be broken down now.</param>
    public static Dictionary<string, string> WalkThroughHolds(App a, HashSet<string>? by = null)
    {
        var holds = new Dictionary<string, string>();
        if (!a.Has("frame.md") || !a.Has("architecture.md")) return holds;
        var points = a.Points().ToDictionary(p => p.Id);
        var nodes = a.Nodes().Where(IsSystem).ToList();
        var systems = nodes.ToDictionary(n => n.Piece, n => n.Key);
        var whole = nodes.Where(n => n.State == "draft" && n.Plan == 0).Select(n => n.Key).ToHashSet();
        var traces = Traces(T.Read(a.Rel("architecture.md")));
        var waits = new Dictionary<string, List<string>>();
        foreach (var (number, ids) in WalkThroughs(T.Read(a.Rel("frame.md"))))
        {
            var open = ids.Where(id => points.TryGetValue(id, out var p) && WaitsUnanswered(a, p)).ToList();
            if (open.Count == 0 || !traces.TryGetValue(number, out var words)) continue;
            foreach (string key in words.Where(systems.ContainsKey).Select(w => systems[w]).Distinct())
            {
                if (whole.Contains(key)) by?.UnionWith(open);
                (waits.TryGetValue(key, out var l) ? l : waits[key] = new()).Add($"{number} ({string.Join(", ", open)})");
            }
        }
        foreach (var (key, walks) in waits)
            holds[key] = $"{key["tree/".Length..]} is broken down once the walk-throughs traced through it are answered: " +
                         $"{(walks.Count == 1 ? "walk-through" : "walk-throughs")} {string.Join(", ", walks)}. The other systems go on.";
        return holds;
    }

    /// <summary>The system a piece belongs to, by its key. Null for the application's own spec.</summary>
    public static string? SystemOf(string key) => key == "tree" || !key.StartsWith("tree/") ? null : string.Join('/', key.Split('/').Take(2));

    /// <summary>
    /// True where trying this piece tries everything an issue names: the piece is the whole
    /// application, or every piece the issue names is the piece or under it.
    /// </summary>
    public static bool Covers(Node n, Issue i) =>
        n.Key == "tree" || (i.On.Count > 0 && i.On.All(p => "tree/" + p == n.Key || ("tree/" + p).StartsWith(n.Key + "/", StringComparison.Ordinal)));

    /// <summary>
    /// An issue sent to be fixed in more than one system, whose pieces have all been built since. No system's own trial
    /// covers it, and the whole application is tried only when it is published, so nothing is being done about it now.
    /// </summary>
    public static bool WaitsForPublish(App a, Issue i) =>
        i.State == "fix" && i.On.Count > 0 && Published(a)
        && i.On.All(p => a.FindNode(p) is { State: "chosen" })
        && i.On.Select(p => SystemOf("tree/" + p)).Distinct().Count() > 1;

    /// <summary>
    /// A call is running on this issue now: one that weighs what was found, or one on a piece that it is to be fixed in.
    /// Without one, the issue is only waiting for its turn.
    /// </summary>
    public static bool WorkedOn(Issue i, IEnumerable<(string Role, string Target)> running) => running.Any(c =>
        i.State == "found" ? c.Role == "triage"
        : i.On.Select(p => i.App.FindNode(p)?.Key ?? "tree/" + p).Any(key => c.Target == key || key != "tree" && c.Target.StartsWith(key + "/", StringComparison.Ordinal)));

    /// <summary>
    /// A system is tried on its own the first time it is chosen, again after its own spec is written
    /// again, and again after an issue in it was sent to be fixed. What changes in it for any other
    /// reason is tried with the whole application.
    /// </summary>
    public static bool NeedsTrial(Node system, List<Issue> issues) =>
        T.Get(system.L, Tried) == null || issues.Any(i => i.State == "fix" && Covers(system, i));

    /// <summary>The file beside the evidence of a trial that says what was tried: each piece it could reach, and the version of it.</summary>
    public const string TriedWith = "tried-with.txt";

    /// <summary>What a trial of this piece reaches: the platform, the spec it is tried against, the frame, and each piece and its chosen version.</summary>
    public static List<string> TrialOf(App a, Node n)
    {
        var nodes = a.Nodes();
        var reach = Reached(nodes, new[] { n.Key });
        return new[] { $"TRIED: {n.Key}", $"PLATFORM: {a.PlatformAt()}", $"SPEC: {T.Get(n.L, Roles.WrittenIn)}" }
            .Concat(a.FrameSentences().Select(s => $"SENTENCE: {s.Number} | {s.Marks.Trim()} | {s.Text}"))
            .Concat(nodes.Where(x => !x.IsAlt && x.Chosen != null && reach.Contains(x.Key)).Select(x => $"PIECE: {x.Piece} | {x.Chosen}")).ToList();
    }

    /// <summary>
    /// What has changed since this piece was last tried: the evidence of that trial, the pieces with other code now, and
    /// the frame's sentences that say something else. Null where that is not known, or where the platform or the spec it
    /// is tried against is another one: then everything is tried.
    /// </summary>
    public static (string Evidence, List<string> Pieces, List<string> Sentences)? SinceTried(App a, Node n)
    {
        string dir = a.Rel("evidence");
        if (!Directory.Exists(dir)) return null;
        foreach (string e in Directory.GetDirectories(dir, "E*").OrderByDescending(d => d, StringComparer.Ordinal))
        {
            var was = T.Read(Path.Combine(e, TriedWith));
            if (T.Get(was, "TRIED") != n.Key) continue;
            var now = TrialOf(a, n);
            if (T.Get(was, "PLATFORM") is not { Length: > 0 } at || at != T.Get(now, "PLATFORM") || T.Get(was, "SPEC") != T.Get(now, "SPEC")) return null;
            List<string> Differ(string label) => T.All(was, label).Except(T.All(now, label)).Concat(T.All(now, label).Except(T.All(was, label)))
                .Select(x => x.Split('|')[0].Trim()).Distinct().ToList();
            return (Path.GetFileName(e), Differ("PIECE"), Differ("SENTENCE"));
        }
        return null;
    }

    /// <summary>True where one of the pieces an issue names, or a piece below it, is among those that changed. True where it names none.</summary>
    public static bool Touched(List<Node> nodes, Issue i, List<string> changed) =>
        i.On.Count == 0 || Reached(nodes, i.On.Select(p => "tree/" + p)).Overlaps(changed.Select(p => p == "tree" ? p : "tree/" + p));

    /// <summary>An aim is measured on the whole application the first time, and then once in this many assembled versions.</summary>
    public const int MeasureEvery = 5;

    /// <summary>
    /// The aims a trial measures. On any trial, those whose miss was sent to be fixed. On the whole application, those
    /// never measured on it to the end, and those last measured so MeasureEvery versions ago or more. Measuring is slow
    /// and says little when nothing was done about speed, so it is kept apart from trying what was promised.
    /// </summary>
    public static List<int> AimsDue(App a, Node n)
    {
        var sentToFix = a.Issues().Where(i => i.State == "fix" && i.Aim.Length > 0 && Covers(n, i)).Select(i => i.Aim).ToHashSet();
        int at = n.Chosen is { } c ? Node.VersionNumber(c.Split('/')[^1]) : 0;
        int Last(int number) => n.Versions().Where(v => T.All(v.L, Measured).Any(m => m.Split('|') is { Length: > 1 } p && p[0].Trim() == $"{number}" && p[1].Trim() is "met" or "missed"))
            .Select(v => Node.VersionNumber(v.Name)).DefaultIfEmpty(int.MinValue / 2).Max();
        return a.FrameSentences().Where(s => s.Aim && (sentToFix.Contains($"{s.Number}") || (n.Key == "tree" && at - Last(s.Number) >= MeasureEvery))).Select(s => s.Number).ToList();
    }

    /// <summary>A name for a batch of issues to weigh, which changes when one of them comes back after a fix.</summary>
    public static string IssueBatch(List<Issue> found)
    {
        uint h = 2166136261;
        foreach (char c in string.Join(",", found.Select(i => $"{i.Id}#{i.Rounds}#{T.All(i.L, "OWNER SAID").Count + T.All(i.L, StandInWork.Said).Count}"))) h = (h ^ c) * 16777619;
        return $"w{h:x8}";
    }

    /// <summary>
    /// Sends an issue to be fixed. A piece with no parts is mended: its versions are set aside and its
    /// builder is given the issue. A piece with parts is fixed in its spec, which is read again with
    /// the issue in hand. An issue is sent twice at most; after that, or where it names no piece that
    /// exists, it waits for the owner. Issues kept for later that name only pieces now being built
    /// again are fixed with it, so a piece is given all of its issues together, except one that waits
    /// on a request to the platform.
    /// </summary>
    public static string Fix(App a, Issue issue)
    {
        if (issue.Rounds >= 2)
        {
            issue.Set("STATE", "asked");
            return $"{issue.Id} was sent to be fixed twice and is still so: it waits for the owner";
        }
        var nodes = a.Nodes();
        int round = issue.Rounds + 1;
        string why = $"issue {issue.Id}, round {round}";
        string toFix = T.Get(issue.L, "TO FIX") is { Length: > 0 } fix ? $" To fix: {fix}" : "";
        string seen = issue.Evidence.Length > 0 ? $" The evidence is evidence/{issue.Evidence}/evidence.md." : "";
        var sent = new List<string>();
        foreach (string piece in issue.On)
        {
            if (nodes.FirstOrDefault(x => x.Piece == piece && !x.IsAlt) is not { } n) continue;
            if (n.Key == "tree" || nodes.Any(k => k.ParentKey == n.Key && !k.IsAlt))
                MarkStale(n, why, $"{why}: {issue.About}{toFix}{seen}");
            else if (n.Live().Count > 0)
            {
                n.Supersede(why);
                foreach (var alt in nodes.Where(k => k.ParentKey == n.Key && k.IsAlt)) { alt.Supersede(why); alt.Set("STATE", "bound"); }
                n.Set("STATE", "bound");
            }
            sent.Add(n.Piece);
        }
        if (sent.Count == 0)
        {
            issue.Set("STATE", "asked");
            return $"{issue.Id} names no piece that exists: it waits for the owner";
        }
        T.Set(issue.L, "ROUNDS", round.ToString());
        issue.Set("STATE", "fix");
        var with = new List<string>();
        foreach (var other in a.Issues().Where(o => o.Id != issue.Id && o.State == "later" && o.Rounds < 2 && !o.Held && o.On.Count > 0 && o.On.All(sent.Contains)))
        {
            T.Set(other.L, "ROUNDS", (other.Rounds + 1).ToString());
            other.Set("STATE", "fix");
            with.Add(other.Id);
        }
        return $"{issue.Id} is being fixed in {string.Join(", ", sent)}" + (with.Count > 0 ? $", and with it {string.Join(", ", with)}, kept for later on the same {(sent.Count == 1 ? "piece" : "pieces")}" : "");
    }

    /// <summary>The assembled version that was kept or accepted last, and what its record says. Null where none was.</summary>
    public static (string Version, string Why)? LatestKept(App a)
    {
        if (a.FindNode("tree") is not { } root) return null;
        foreach (var v in root.Versions().OrderByDescending(v => Node.VersionNumber(v.Name)))
            if ((T.Get(v.L, Accepted) ?? T.Get(v.L, Kept)) is { } why) return ($"{root.Piece}/{v.Name}", why);
        return null;
    }

    /// <summary>
    /// An assembled version is kept when it has been examined and nothing is left to fix in it: no
    /// issue is waiting to be weighed, being fixed, or waiting for the owner as serious. Issues kept
    /// for later do not stop it. The program does not judge the build: it reads what the examiner
    /// and triage said.
    /// </summary>
    public static void TidyKept(App a)
    {
        if (a.FindNode("tree") is not { State: "chosen", Chosen: { } chosen } root) return;
        string examined = T.Get(root.L, "EXAMINED") ?? "";
        if (!examined.StartsWith(chosen + " ")) return;
        string name = chosen.Split('/')[^1];
        var record = T.Read(root.VersionFile(name));
        if (record.Count == 0 || T.Get(record, Kept) != null) return;
        var issues = a.Issues();
        // An aim that was missed is not a broken promise: it holds no build back, whoever must say what is done about it.
        if (issues.Any(i => i.Aim.Length == 0 && i.State is "found" or "fix" or "asked")) return;
        int later = issues.Count(i => i.State == "later");
        T.Set(record, Kept, $"{T.Now()} : it was examined ({examined.Split(' ').ElementAtOrDefault(1)}) and nothing was left to fix; {later} {(later == 1 ? "issue was" : "issues were")} kept for later");
        root.WriteVersion(name, record);
        a.Ledger("espalier", "-", chosen, "", 0, $"kept: nothing was left to fix, {later} for later");
    }

    /// <summary>How many issues kept for later are sent to be fixed together. The first system's are all sent, however many.</summary>
    public const int FixesAtOnce = 10;

    /// <summary>
    /// Called when the work in hand is done: nothing is ready and nothing is running. First the
    /// changes that waited on pieces already built are taken, all together. When there are none, the
    /// issues kept for later are gone through, most serious first: every one in the system that holds the
    /// most serious one is sent to be fixed, and with them those of the next systems, up to FixesAtOnce issues.
    /// Only once the application has been assembled and examined, so that a whole build comes first.
    /// Returns what was done, or null where there was nothing to do.
    /// </summary>
    public static string? WhenQuiet(App a, bool publish = false)
    {
        // A new build that a person asked for is made as a run that publishes makes one, and before the issues kept for later.
        bool asked = NewBuild.Asked(a) != null;
        publish |= asked;
        // The changes that waited on pieces already built are taken first, all together.
        var took = a.Nodes().Where(TakeWaiting).Select(n => n.Piece).ToList();
        if (took.Count > 0)
            return $"The work in hand is done, so the changes that waited are taken together. {(took.Count == 1 ? "This piece is" : $"These {took.Count} pieces are")} read again, each once for all of its changes: {string.Join(", ", took)}.";
        // The application is about to be assembled, for the first time or by a publishing that has begun: nothing goes in
        // it that holds copies of code that has changed since.
        if (a.FindNode("tree") is { State: "bound" or "building" } && (publish || !Published(a)) && a.Nodes().Where(IsSystem).All(x => x.State == "chosen")
            && GatherAgain(a) is { } gathered)
            return $"The application is assembled next, so what holds copies of other pieces' code is gathered again first: {gathered}.";
        // A whole build comes first, and an assembled build is examined before anything else is taken up. Once one has
        // been kept, the systems are mended on their own while the application waits to be published.
        var top = a.FindNode("tree");
        bool whole = top is { State: "chosen", Chosen: { } chosen } && (T.Get(top.L, "EXAMINED") ?? "").StartsWith(chosen + " ");
        if (!whole && !(Published(a) && top is not { State: "chosen" })) return null;
        var issues = a.Issues();
        // One that only the whole application's trial can show to be gone waits for this, and is not waited for.
        if (issues.Any(i => i.State is "found" or "fix" && !WaitsForPublish(a, i))) return null;
        bool Exists(string piece) => a.FindNode(piece) is { IsAlt: false };
        // One that waits on a request to the platform is passed over until the request is decided: nothing built before then can mend it.
        var later = issues.Where(i => i.State == "later" && i.Rounds < 2 && !i.Held && i.On.Any(Exists))
            .OrderBy(i => i.Level).ThenBy(i => i.Rank).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();
        if (later.Count == 0 || asked) return publish ? Publish(a, asked) : null;
        // The most serious one is taken whatever it names. With it go the others whose pieces all lie in the systems
        // it names, so that each of those systems is read and built again once for all of them. The next systems are
        // taken the same way, each whole, while there is room: work in one seldom waits for work in another.
        var systems = new List<string?>();
        var take = new List<Issue>();
        foreach (var i in later)
        {
            if (take.Contains(i)) continue;
            var with = systems.Concat(i.On.Where(Exists).Select(p => SystemOf("tree/" + p))).Distinct().ToList();
            var all = later.Where(x => x.On.Where(Exists).All(p => with.Contains(SystemOf("tree/" + p)))).ToList();
            if (take.Count > 0 && all.Count > FixesAtOnce) continue;
            systems = with;
            take = all;
        }
        var said = new List<string>();
        foreach (var i in take)
            if (new Issue(a, i.Id) is { State: "later" } now) said.Add(Fix(a, now));
        string where = string.Join(", ", systems.Select(s => s is { Length: > 5 } ? s["tree/".Length..] : "the application"));
        return said.Count == 0 ? (publish ? Publish(a, asked) : null)
            : $"Nothing more pressing is left, so the issues kept for later in {where} are taken up, most serious first: {string.Join("; ", said)}.";
    }

    /// <summary>
    /// Publishing: the published build is set aside, and the whole application is assembled again from what is chosen
    /// now and examined. A piece that holds copies of code that has changed is gathered again first. Null where nothing
    /// was chosen since it was made, or it is already being made again.
    /// </summary>
    static string? Publish(App a, bool asked = false)
    {
        if (a.FindNode("tree") is not { State: "chosen" } root) return null;
        var since = SincePublished(a);
        string? gathered = GatherAgain(a);
        if (since.Count == 0 && gathered == null) return null;
        root.Supersede(since.Count == 0 ? "published again: what it holds copies in was gathered again"
            : $"published again: {since.Count} {(since.Count == 1 ? "piece was" : "pieces were")} chosen since");
        root.Set("STATE", "bound");
        return (asked ? "A new build was asked for, and the work in hand is done, so the application is assembled from what is chosen now, and examined whole."
                   : "Nothing more pressing is left, so the application is published: it is assembled from what is chosen now, and examined whole.") +
               (since.Count == 0 ? "" : $" Chosen since the last build: {string.Join(", ", since.Take(12))}{(since.Count > 12 ? $", and {since.Count - 12} more" : "")}.") +
               (gathered == null ? "" : $" Gathered again first, since they hold copies of other pieces' code: {gathered}.");
    }

    /// <summary>
    /// The pieces whose code goes into what a spec gathers: each it names, the parts of that one, and what they are built
    /// on in turn. Not one that is built on the gathering piece itself, which would keep each behind the other for ever.
    /// </summary>
    public static List<Node> GatheredBy(List<Node> nodes, Node spec)
    {
        var named = spec.Gathers;
        if (named.Count == 0) return new();
        string piece = spec.IsAlt ? spec.ParentKey : spec.Key;
        var from = Reached(nodes, named.Select(g => "tree/" + g));
        return nodes.Where(x => !x.IsAlt && x.Key != "tree" && x.Chosen != null && from.Contains(x.Key) && !Reached(nodes, new[] { x.Key }).Contains(piece)).ToList();
    }

    /// <summary>
    /// The built pieces that hold copies of code that is no longer the chosen one, each with the pieces that changed. One
    /// that gathers another that is behind is behind too, since that one is about to change.
    /// </summary>
    public static List<(Node Piece, List<string> Changed)> Behind(List<Node> nodes)
    {
        var holding = nodes.Where(x => !x.IsAlt && x.Key != "tree" && x is { State: "chosen", Chosen: not null })
            .Select(x => (Piece: x, Spec: Holder(nodes, x))).Where(x => x.Spec.Gathers.Count > 0)
            .Select(x => (x.Piece, x.Spec, From: GatheredBy(nodes, x.Spec))).ToList();
        var behind = holding.Select(x => (x.Piece, Changed: NotIn(nodes, x.Spec, x.Piece.Chosen!.Split('/')[^1], x.From))).Where(x => x.Changed.Count > 0).ToList();
        for (bool more = true; more;)
        {
            more = false;
            foreach (var x in holding.Where(x => behind.All(b => b.Piece.Key != x.Piece.Key)))
                if (x.From.Select(f => f.Piece).Where(f => behind.Any(b => b.Piece.Piece == f)).ToList() is { Count: > 0 } through) { behind.Add((x.Piece, through)); more = true; }
        }
        return behind;
    }

    /// <summary>Sets aside each piece that holds copies of code that has changed, to be built again. What it did, or null where none was behind.</summary>
    static string? GatherAgain(App a)
    {
        var nodes = a.Nodes();
        var said = new List<string>();
        foreach (var (n, changed) in Behind(nodes))
        {
            string of = $"{string.Join(", ", changed.Take(6))}{(changed.Count > 6 ? $", and {changed.Count - 6} more" : "")}";
            string why = $"to be gathered again, for the code chosen now of {of}";
            n.Supersede(why);
            foreach (var alt in nodes.Where(k => k.ParentKey == n.Key && k.IsAlt)) { alt.Supersede(why); alt.Set("STATE", "bound"); }
            n.Set("STATE", "bound");
            said.Add($"{n.Piece} ({of})");
        }
        return said.Count == 0 ? null : string.Join("; ", said);
    }

    /// <summary>What the board says while the whole application waits to be published.</summary>
    public static string PublishNote(App a)
    {
        var since = SincePublished(a);
        string build = LatestKept(a)?.Version ?? "the last build";
        return since.Count == 0 && a.FindNode("tree") is { State: "chosen" }
            ? $"{build} is the published build, and nothing has been chosen since."
            : $"{build} is the published build. {(since.Count > 0 ? $"{since.Count} {(since.Count == 1 ? "piece has" : "pieces have")} been chosen since. " : "")}" +
              "The whole application is assembled and examined when it is published: `espalier run --publish`, or **Make a new build** on the page.";
    }

    /// <summary>The outfit has been written with the survey in hand: it says what comes from outside the platform.</summary>
    public static bool Outfitted(App a) => a.Has("outfit.md") && T.Get(T.Read(a.Rel("outfit.md")), "AFTER SURVEY") != null;

    /// <summary>
    /// The files a binding names that have changed in the platform since the binding was checked.
    /// Null when that cannot be told: no commit is on record for the binding, or git does not know
    /// the one that is.
    /// </summary>
    public static List<string>? ChangedUnder(App a, Node n, string at)
    {
        string binding = T.ReadText(Path.Combine(n.Dir, "binding.md"));
        // A binding made before the commit was kept on the spec may say in its own words which commit it was read at.
        string? boundAt = T.Get(n.L, "BOUND AT")
            ?? (SaysCommit.Match(binding) is { Success: true } m ? m.Groups[1].Value : null);
        if (boundAt == null) return null;
        if (boundAt.StartsWith(at) || at.StartsWith(boundAt)) return new();
        var named = FilesNamed(binding);
        // A shortened name is not taken for a file in a folder the catalog leaves out, such as a generated copy
        // of the source. A binding that means such a file names it in full.
        var leftOut = a.Pack().LeftOut;
        return a.Changed(boundAt, at)?.Where(f => named.Contains(f) || (!leftOut.Any(x => Pack.Under(f, x)) && Names(named, f))).ToList();
    }

    static readonly System.Text.RegularExpressions.Regex SaysCommit =
        new(@"\b(?:commit|AT)\b[:\s`]*([0-9a-f]{7,40})\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly System.Text.RegularExpressions.Regex PathLike = new(@"[\w./\\-]+");

    /// <summary>
    /// Every word of a text that could be a file: it has a dot in it, and may have folders before it.
    /// A file's own name, where the text also gives that file with its folders, is the same file said
    /// shortly, and is left out.
    /// </summary>
    public static HashSet<string> FilesNamed(string text)
    {
        var all = PathLike.Matches(text)
            .Select(m => m.Value.Replace('\\', '/').TrimStart('.', '/').TrimEnd('.'))
            .Where(t => t.Contains('.') && !t.EndsWith('/')).ToHashSet(StringComparer.Ordinal);
        return all.Where(t => !all.Any(longer => longer.EndsWith("/" + t, StringComparison.Ordinal))).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Whether one of those names a file of the platform: by its path from the platform's root, or by
    /// the end of that path where a binding shortened it, down to the file's own name. A short name
    /// can fit more than one file. That costs a binding one more reading, and misses none.
    /// </summary>
    public static bool Names(HashSet<string> named, string file)
    {
        for (int i = 0; i >= 0 && i < file.Length; i = file.IndexOf('/', i) is var slash and >= 0 ? slash + 1 : -1)
            if (named.Contains(file[i..])) return true;
        return false;
    }

    /// <summary>What a spec carries while it waits to be bound again and nobody can say which files changed.</summary>
    public const string NotKnown = "not known";

    /// <summary>
    /// The platform moved to a new commit and the pack has been brought level with it. A binding names
    /// the files of the platform it was checked against. Where one of those has changed since, the
    /// piece goes back to the binder, which is told which files; what was built from it is built
    /// again. A binding none of whose files changed is good for the new commit as it is. Where the
    /// commit a binding was checked at is not known, it is checked again in full, once.
    /// </summary>
    static void TidyBindings(App a)
    {
        if (!Directory.Exists(a.Platform)) return;
        string at = a.PlatformAt();
        if (at.Length == 0) return;
        var pack = a.Pack();
        // The catalog comes first: while a part is still to be read again, no binding is looked at.
        if ((pack.PartsAt.Length > 0 && pack.PartsAt != at) || pack.Parts.Any(p => p.ReadAt != at)) return;
        foreach (var n in a.Nodes())
        {
            // Only a piece that calls the platform has a binding to check, and only the binder binds it again.
            if (n.State is not ("bound" or "building" or "compared" or "chosen") || n.UsesPlatform.Count == 0 || !File.Exists(Path.Combine(n.Dir, "binding.md"))) continue;
            if (T.Get(n.L, "BOUND AT") == at) continue;
            var changed = ChangedUnder(a, n, at);
            if (changed is { Count: 0 }) { n.Set("BOUND AT", at); continue; }
            n.Supersede("the platform changed under its binding");
            T.Set(n.L, "PLATFORM CHANGED", changed == null ? NotKnown : string.Join(", ", changed));
            n.Set("STATE", "draft");
        }
    }

    /// <summary>
    /// An issue kept for later that waited on a request the platform's maintainer then declined cannot be
    /// mended the way triage said. It waits for the owner, and what it waited on is kept as WAITED ON, so
    /// that the owner can keep it for later again. One whose request was merged is left kept for later,
    /// and a run takes it up as it does any other.
    /// </summary>
    public static void TidyDeclined(App a)
    {
        foreach (var i in a.Issues().Where(i => i.State == "later" && i.RequestState == "declined"))
        {
            string request = i.WaitsOn;
            T.Remove(i.L, Issue.WaitsOnLabel);
            T.Set(i.L, "WAITED ON", $"{request} declined");
            T.Set(i.L, "BECAUSE", $"{request}, the request to the platform it waited on, was declined. {T.Get(i.L, "BECAUSE")}".Trim());
            i.Set("STATE", "asked");
        }
    }

    /// <summary>
    /// The platform moved to a new commit and the pack is level with it. An open request names the files
    /// of the platform it is about. Where one of those has changed since the request was written or last
    /// looked at, the platform may now meet it: it is looked at again, and whoever looks is told which
    /// files. A request none of whose files changed stands as it is. Where the commit a request was
    /// written at is not known, it is looked at once.
    /// </summary>
    static void TidyRequests(App a)
    {
        if (!Directory.Exists(a.Platform)) return;
        string at = a.PlatformAt();
        if (at.Length == 0 || at == Pack.Unversioned) return;
        var pack = a.Pack();
        if ((pack.PartsAt.Length > 0 && pack.PartsAt != at) || pack.Parts.Any(p => p.ReadAt != at)) return;
        foreach (var r in a.Items("requests", "R"))
        {
            if ((T.Get(r.L, "STATE") ?? "open") is not ("open" or "sent") || T.Get(r.L, "PLATFORM CHANGED") != null) continue;
            string? since = T.Get(r.L, "CHECKED AT") ?? T.Get(r.L, "PLATFORM AT");
            if (since != null && (since.StartsWith(at) || at.StartsWith(since))) continue;
            var named = FilesNamed(string.Join("\n", r.L));
            var changed = since == null ? null : a.Changed(since, at)?.Where(f => named.Contains(f) || Names(named, f)).ToList();
            if (changed is { Count: 0 }) T.Set(r.L, "CHECKED AT", at);
            else T.Set(r.L, "PLATFORM CHANGED", changed == null ? NotKnown : string.Join(", ", changed));
            T.Write(r.File, r.L);
        }
    }

    /// <summary>
    /// The piece that this one uses, or that sits under it, whose chosen version was built after one of this
    /// piece's own versions. Such a version cannot have been built on it. Null where there is none. When a version
    /// was built is on its record, and not the time of the record's file, which Espalier writes again for other reasons.
    /// </summary>
    static string? BuiltBefore(App a, List<Node> nodes, Node n)
    {
        // A version that refers to the chosen code of what it uses follows it, and the published build is made again
        // only when it is published. Only a version built against numbered versions can be left behind.
        if (n.Key == "tree" && Published(a)) return null;
        var pinned = n.Live().Where(v => !Node.FollowsSrc(v.L)).ToList();
        if (pinned.Count == 0) return null;
        var oldest = pinned.Min(v => n.BuiltAt(v.Name));
        foreach (string piece in n.UsesPieces.Concat(nodes.Where(k => k.ParentKey == n.Key && !k.IsAlt).Select(k => k.Piece)).Distinct())
        {
            if (a.FindNode(piece) is not { State: "chosen", Chosen: { } chosen } u) continue;
            string name = chosen.Split('/')[^1];
            // The chosen version may be one of a different spec for the same piece.
            var holder = nodes.FirstOrDefault(x => (x.Key == u.Key || (x.ParentKey == u.Key && x.IsAlt)) && chosen == $"{x.Piece}/{name}") ?? u;
            string file = holder.VersionFile(name);
            if (File.Exists(file) && holder.BuiltAt(name) > oldest) return piece;
        }
        return null;
    }

    /// <summary>The model that looks at a request again: the follow-up seat, or the cataloger's where an application has none.</summary>
    public static Model? FollowUp(App a) => a.SeatModels("follow-up").FirstOrDefault() ?? a.SeatModels("cataloger").FirstOrDefault();

    /// <summary>
    /// The owner chooses a version by hand. What was built on the version chosen before is built again:
    /// the piece above it and every piece that uses it.
    /// </summary>
    public static string ChooseByHand(App a, string piece, string version, string by)
    {
        var n = a.FindNode(piece.StartsWith("tree") ? piece : "tree/" + piece) ?? throw new EspalierError($"No piece {piece}.");
        string full = version.Contains('/') ? version : $"{n.Piece}/{version}";
        var live = a.Nodes().Where(s => s.Key == n.Key || (s.ParentKey == n.Key && s.IsAlt)).SelectMany(s => s.Live().Select(v => $"{s.Piece}/{v.Name}")).ToList();
        if (!live.Contains(full))
            throw new EspalierError($"{n.Piece} has no version {full} that could be chosen. It has: {(live.Count > 0 ? string.Join(", ", live) : "none")}.");
        string? was = n.Chosen;
        if (was == full && n.State == "chosen") return $"{full} is already the chosen version of {n.Piece}.";
        Choose(a, n, full);
        // The owner chose where the stand-in had said what is done: what it said is kept for the record it is shown.
        if (!StandInWork.IsStandIn(by) && !Looks.IsModel(by)) StandInWork.Overtaken(n.L);
        n.Set("CHOSEN BY", $"{by}, {DateTime.Now:yyyy-MM-dd}");
        int again = was != null && was != full ? RebuildUsers(a, n, $"{n.Piece} was chosen again by hand") : 0;
        return $"{full} is now the chosen version of {n.Piece}." + (again > 0 ? $" Built again, since they were built on {was}: {again} {(again == 1 ? "piece" : "pieces")}." : "");
    }

    /// <summary>The model that looks over all the questions at once: the overseer seat, or the framer's where an application has none.</summary>
    public static Model? Overseer(App a) => a.SeatModels("overseer").FirstOrDefault() ?? a.SeatModels("framer").FirstOrDefault();

    /// <summary>True while a person's answer is still being read back or pushed back on.</summary>
    static bool Reading(App a) => a.Points().Any(p => p.State == "open" && p.Last is { Status: "new" });

    /// <summary>
    /// Puts each chosen version's code in its piece's src folder, where every piece that uses it refers to it. A version
    /// built in place is there already. One built beside it is copied in, without what a build wrote, once no running call
    /// can reach the piece, and the folders the piece's versions were built in are removed: git keeps what src held before.
    /// Where src held another version, the system that holds the piece is tried again, and each piece in another system
    /// that uses it, or uses a piece it is part of, is given an issue to weigh, unless its builder said a piece that calls
    /// it sees nothing different. Nothing that uses it is built again. One that gathers its code is given no issue: the
    /// change is always the same, to take the code again, and that is done when the application is published.
    /// </summary>
    public static void TidySrc(App a)
    {
        // Without the pack's word on what a build writes, a copy could take that along, which can be far larger than the code.
        if (a.Code.Length == 0 || a.BuildOutput() is not { } leave) return;
        var nodes = a.Nodes();
        HashSet<string>? busy = null;
        foreach (var n in nodes.Where(x => !x.IsAlt && x.State == "chosen" && x.Chosen is { Length: > 0 }))
        {
            string chosen = n.Chosen!;
            string? before = T.Get(n.L, Node.InSrc);
            if (before == chosen && Directory.Exists(n.SrcDir)) continue;
            var owner = nodes.FirstOrDefault(x => x.IsAlt && x.ParentKey == n.Key && chosen.StartsWith(x.Piece + "/", StringComparison.Ordinal)) ?? n;
            string v = chosen.Split('/')[^1];
            var record = T.Read(owner.VersionFile(v));
            string from = owner.CodeOf(v);
            if (!Same(from, n.SrcDir))
            {
                busy ??= Reached(nodes, a.Calls().Where(Scheduler.RunningNow).Select(c => c.Target));
                if (busy.Contains(n.Key) || !Directory.Exists(from) || !CopyCode(from, n.SrcDir, leave)) continue;
                // A version built before src folders were kept refers to the numbered versions of what it uses.
                if (!Node.FollowsSrc(record)) PointAtSrc(n.SrcDir, nodes);
                ClearVersions(a, n, nodes, chosen);
            }
            record = T.Read(owner.VersionFile(v));
            T.Set(record, "CODE", n.SrcDir);
            T.Set(record, Node.RefersTo, "src");
            owner.WriteVersion(v, record);
            T.Remove(n.L, Node.CompareAgain);
            n.Set(Node.InSrc, chosen);
            if (before == null || before == chosen || n.Key == "tree") continue;

            string? system = SystemOf(n.Key);
            if (system != null && nodes.FirstOrDefault(x => x.Key == system) is { } held && T.Get(held.L, Tried) != null)
            {
                T.Remove(held.L, Tried);
                held.Save();
            }
            string? said = T.Get(record, Node.CallersSee) is { } s ? T.OneLine(s).Trim().TrimEnd('.') : null;
            if (said != null && Node.SeesNothing(said)) continue;
            string see = said is { Length: > 0 }
                ? $"its builder said a piece that calls it sees this: {said}."
                : "its builder did not say what a piece that calls it sees.";
            // The piece and every assembly above it in its own system: a piece in another system may use any of them.
            var within = new List<string>();
            for (string k = n.Key; k.StartsWith("tree/", StringComparison.Ordinal); k = k[..k.LastIndexOf('/')])
            {
                within.Add(k["tree/".Length..]);
                if (k == system) break;
            }
            foreach (var user in nodes.Where(x => !x.IsAlt && x.Key != "tree" && SystemOf(x.Key) != system && x.Chosen != null && x.CallsPieces.Any(within.Contains)))
            {
                string used = user.CallsPieces.First(within.Contains);
                a.NewIssue($"{chosen} was chosen in place of {before}, and {see} {user.Piece} uses {used}, and may need to change.",
                    $"Espalier, when {chosen} was chosen", user.Piece, new[] { user.Piece }, chosen, "");
            }
        }
    }

    /// <summary>The folder or one above it holds a git repository. Looked at before git is asked, which is slower.</summary>
    public static bool InGit(string folder)
    {
        for (var d = new DirectoryInfo(folder); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git"))) return true;
        return false;
    }

    static bool Same(string x, string y) => Path.GetFullPath(x).TrimEnd(Path.DirectorySeparatorChar).Equals(Path.GetFullPath(y).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Once a version is in src: the versions of the piece that were not chosen are set aside, and the folders its
    /// versions were built in are removed. Only a version's own folder is removed: one beside src, or one inside the
    /// folder of a different spec for the piece, as versions were laid out before.
    /// </summary>
    static void ClearVersions(App a, Node n, List<Node> nodes, string chosen)
    {
        string home = Path.GetDirectoryName(n.SrcDir)!;
        foreach (var spec in nodes.Where(x => x.Key == n.Key || (x.IsAlt && x.ParentKey == n.Key)))
        {
            foreach (var v in spec.Versions())
            {
                if ($"{spec.Piece}/{v.Name}" != chosen && T.Get(v.L, "SUPERSEDED") == null)
                {
                    T.Set(v.L, "SUPERSEDED", $"{chosen} was chosen, and the folder this one was built in was removed");
                    spec.WriteVersion(v.Name, v.L);
                }
                foreach (string? dir in new[] { T.Get(v.L, "CODE"), spec.CodeDir(v.Name), Path.Combine(a.Code, spec.Piece.Replace('/', Path.DirectorySeparatorChar), v.Name) })
                    if (dir != null && VersionFolder(dir, home)) DeleteTree(dir);
            }
            string before = Path.Combine(a.Code, spec.Piece.Replace('/', Path.DirectorySeparatorChar));
            if (spec.IsAlt && Directory.Exists(before) && !Directory.EnumerateFileSystemEntries(before).Any())
                try { Directory.Delete(before); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    static bool VersionFolder(string dir, string home)
    {
        string full = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar), name = Path.GetFileName(full);
        string parent = Path.GetDirectoryName(full) ?? "";
        if (Same(parent, home)) return Regex.IsMatch(name, @"^(alt-\d+-)?v\d+$");
        return Path.GetDirectoryName(parent) is { } above && Same(above, home) && Regex.IsMatch(Path.GetFileName(parent), @"^alt-\d+$") && Regex.IsMatch(name, @"^v\d+$");
    }

    /// <summary>
    /// Points code that refers to numbered versions of the pieces at their src folders: in each text file, a path such
    /// as ../../expand-view/v1/ becomes ../../expand-view/src/. The src folder sits where the versions did, so nothing
    /// else in the path changes. The names are the last part of each piece's path.
    /// </summary>
    public static void PointAtSrc(string folder, List<Node> nodes)
    {
        var names = nodes.Where(x => !x.IsAlt).Select(x => x.Key == "tree" ? "_app" : x.Piece[(x.Piece.LastIndexOf('/') + 1)..])
            .Distinct().OrderByDescending(x => x.Length).Select(Regex.Escape).ToList();
        if (names.Count == 0) return;
        var pattern = new Regex($@"(?<=[/\\])(?<name>{string.Join("|", names)})(?<sep>[/\\])(?:alt-\d+\k<sep>)?v\d+(?=[/\\""'<>\s;,)]|$)");
        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            var info = new FileInfo(file);
            if (info.Length > 2_000_000) continue;
            byte[] bytes = File.ReadAllBytes(file);
            if (Array.IndexOf(bytes, (byte)0) >= 0) continue;
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text;
            try { text = new System.Text.UTF8Encoding(false, true).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0)); }
            catch (System.Text.DecoderFallbackException) { continue; }
            string now = pattern.Replace(text, m => $"{m.Groups["name"].Value}{m.Groups["sep"].Value}{Node.SrcFolder}");
            if (now == text) continue;
            File.WriteAllBytes(file, (bom ? new byte[] { 0xEF, 0xBB, 0xBF } : Array.Empty<byte>()).Concat(new System.Text.UTF8Encoding(false).GetBytes(now)).ToArray());
        }
    }

    /// <summary>
    /// A build of the whole application that was kept or accepted is committed, where the application's folder is in
    /// git: its state, and the src folder of each piece without what a build writes. Its record names the commit.
    /// </summary>
    public static void TidyCommit(App a)
    {
        if (LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root || a.Code.Length == 0 || a.BuildOutput() is not { } leave) return;
        string name = kept.Version.Split('/')[^1];
        var record = T.Read(root.VersionFile(name));
        if (T.Get(record, Node.Commit) != null || !InGit(a.Home) || a.GitIn(a.Home, "rev-parse", "--show-toplevel")?.Trim() is not { Length: > 0 } top) return;
        string ignore = Path.Combine(a.Code, ".gitignore");
        if (!File.Exists(ignore))
            T.Write(ignore, new[] { "# Written by Espalier: what a build writes, as the pack's BUILD OUTPUT line names it, and what the examiner and the comparer write to try the code." }
                .Concat(leave.Select(x => x + "/")).Concat(new[] { "examine/", "compare/" }));
        var paths = new List<string> { a.Rel(""), ignore };
        paths.AddRange(a.Nodes().Where(x => !x.IsAlt && Directory.Exists(x.SrcDir)).Select(x => x.SrcDir));
        string? Git(params string[] args) => App.Git(a.Machine, top, TimeSpan.FromMinutes(30), args);
        // The first commit holds the record of every call so far, which can be thousands of files. git writes each new file
        // by itself, and that took a tenth of a second each on the machine it was tried on. Taken in as they are, they are
        // written as one pack, in a second or two. Files git has already are left to the usual way, line endings and all.
        if ((Git("ls-files", "-o", "--exclude-standard", "--", a.Rel("")) ?? "").Split('\n').Length > 200)
            Git("-c", "core.bigFileThreshold=1", "-c", "core.autocrlf=false", "add", "--", a.Rel(""));
        if (Git(new[] { "add", "-A", "--" }.Concat(paths).ToArray()) == null || Git("add", "-u", "--", a.Code) == null) return;
        // Where nothing changed since the last commit, the build is in that one. Only what is Espalier's goes in: in a
        // project the person had already, they may have staged work of their own.
        if (a.GitIn(top, "diff", "--cached", "--quiet", "--", a.Rel(""), a.Code) == null && Git("commit", "-q", "-m", $"{kept.Version}: {T.OneLine(kept.Why)}", "--", a.Rel(""), a.Code) == null) return;
        if (a.GitIn(top, "rev-parse", "HEAD")?.Trim() is not { Length: > 0 } sha) return;
        record = T.Read(root.VersionFile(name));
        T.Set(record, Node.Commit, sha);
        root.WriteVersion(name, record);
        a.Ledger("espalier", "-", kept.Version, "", 0, $"committed: {sha[..Math.Min(12, sha.Length)]}");
    }

    /// <summary>
    /// The pieces whose code the given calls may build: each target, the pieces it uses, its parts, and so on down.
    /// The application's own spec reaches every piece.
    /// </summary>
    static HashSet<string> Reached(List<Node> nodes, IEnumerable<string> targets)
    {
        var seen = new HashSet<string>();
        var todo = new Stack<string>(targets.Where(t => t == "tree" || t.StartsWith("tree/", StringComparison.Ordinal)));
        while (todo.Count > 0)
        {
            string key = todo.Pop();
            if (!seen.Add(key)) continue;
            foreach (var x in nodes.Where(x => x.ParentKey == key)) todo.Push(x.Key);
            if (nodes.FirstOrDefault(x => x.Key == key) is { } n)
                foreach (string u in n.UsesPieces) todo.Push("tree/" + u);
        }
        return seen;
    }

    /// <summary>
    /// Copies a version's code to a folder of its own, leaving out the folders a build writes. The copy is made
    /// beside it first and put in place whole, so that nothing reads half of it. Where a file in the folder it replaces
    /// is held open, as by a build, nothing is replaced and the copy is tried again later. False where it could not be.
    /// </summary>
    public static bool CopyCode(string from, string to, List<string> leave)
    {
        string fresh = to + ".new", old = to + ".old";
        // What an earlier copy could not remove stays where it is, and this copy uses a name of its own.
        if (!DeleteTree(fresh)) fresh = $"{to}.new-{DateTime.UtcNow.Ticks}";
        if (!DeleteTree(old)) old = $"{to}.old-{DateTime.UtcNow.Ticks}";
        try
        {
            void Copy(string src, string dst)
            {
                Directory.CreateDirectory(dst);
                foreach (string f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
                foreach (string d in Directory.GetDirectories(src))
                    if (!leave.Contains(Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)) Copy(d, Path.Combine(dst, Path.GetFileName(d)));
            }
            Copy(from, fresh);
            // A folder with a file held open is not moved at all, where deleting it could leave half of it behind.
            if (Directory.Exists(to)) Directory.Move(to, old);
            Directory.Move(fresh, to);
            DeleteTree(old);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            DeleteTree(fresh);
            return false;
        }
    }

    /// <summary>
    /// Removes a folder and all that is in it, and says whether it is gone. A file marked read-only, as git marks its
    /// objects, is unmarked first. A file this account may not touch, as a tool's sandbox can leave behind, stays.
    /// </summary>
    public static bool DeleteTree(string dir)
    {
        if (!Directory.Exists(dir)) return true;
        try { Directory.Delete(dir, true); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var all = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
        foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", all))
            try { if (f.Attributes.HasFlag(FileAttributes.ReadOnly)) f.Attributes &= ~FileAttributes.ReadOnly; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        try { Directory.Delete(dir, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return !Directory.Exists(dir);
    }

    /// <summary>
    /// A piece is built again in place: one builder edits its src folder, and nothing is compared. Not before a version
    /// is in src, and not where the spec was written again since, which is a new design: then several versions are
    /// built beside src and compared, as for a first build. Not where src holds a version of a different spec for the
    /// piece either: a builder is given one spec, and would be changing code written to another.
    /// </summary>
    public static bool InPlace(App a, Node n) =>
        !n.IsAlt && T.Get(n.L, Node.InSrc) is { } inSrc && !inSrc.Contains("/alt-") && T.Get(n.L, Node.CompareAgain) == null
        && Directory.Exists(n.SrcDir) && a.BuildOutput() != null;

    /// <summary>
    /// The jobs that can start together: a builder that writes a piece in place does not start while another call can
    /// reach that piece, and no call that can reach it starts while it is being written. A half-written piece is then
    /// never what another call builds on or tries.
    /// </summary>
    public static List<Job> NotWhileWritten(App a, List<Node> nodes, List<CallRecord> calls, List<Job> jobs, List<string> notes)
    {
        bool Writes(string role, string target) => role == "builder" && nodes.FirstOrDefault(x => x.Key == target) is { } n && InPlace(a, n);
        var running = calls.Where(Scheduler.RunningNow).ToList();
        var writing = running.Where(c => Writes(c.Role, c.Target)).Select(c => c.Target).ToHashSet();
        var reading = Reached(nodes, running.Where(c => !Writes(c.Role, c.Target)).Select(c => c.Target));
        var kept = new List<Job>();
        var held = new List<string>();
        foreach (var j in jobs)
        {
            if (!j.Target.StartsWith("tree", StringComparison.Ordinal)) { kept.Add(j); continue; }
            var reach = Reached(nodes, new[] { j.Target });
            if (Writes(j.Role, j.Target))
            {
                // A piece whose own build is running waits on nothing, so no note is made of it.
                if (writing.Contains(j.Target)) continue;
                if (reading.Contains(j.Target)) { held.Add(j.Target); continue; }
                writing.Add(j.Target);
            }
            else if (reach.Overlaps(writing)) continue;
            else reading.UnionWith(reach);
            kept.Add(j);
        }
        if (held.Count > 0)
            notes.Add($"{string.Join(", ", held.Distinct().Select(k => k == "tree" ? "the application" : k["tree/".Length..]))} {(held.Distinct().Count() == 1 ? "is" : "are")} written in place once the calls that read {(held.Distinct().Count() == 1 ? "it" : "them")} are done.");
        return kept;
    }

    /// <summary>A build of the whole application has been kept or accepted. From then on the application is assembled only when it is published.</summary>
    public static bool Published(App a) => LatestKept(a) != null;

    /// <summary>
    /// What has been chosen since the published build was made: each piece whose chosen code is not the one the build
    /// was made of. A build from before the published copy was kept is measured by when its pieces were built.
    /// </summary>
    public static List<string> SincePublished(App a)
    {
        var nodes = a.Nodes();
        if (nodes.FirstOrDefault(x => x.Key == "tree") is not { Chosen: { } built } root) return new();
        string name = built.Split('/')[^1];
        return NotIn(nodes, root, name, nodes.Where(x => !x.IsAlt && x.Key != "tree" && x.Chosen != null));
    }

    /// <summary>
    /// The application's spec was read again for a rule and stands. Where nothing it is made of has changed since its last
    /// build, building it again would give the same thing, and trying it whole is the longest call there is: that build is
    /// chosen again, with what was found of it. Not where the spec rests on the rule, or the examiner raised the point on
    /// the build: then its own code may have to change. And not where anything but a rule had it read again.
    /// </summary>
    public static bool PutBack(App a, Node n)
    {
        if (n.Key != "tree" || T.Get(n.L, "STATE BEFORE") != "chosen") return false;
        var why = (T.Get(n.L, "STALE BECAUSE") ?? "").Split("; ").Select(x => Regex.Match(x, @"^P\d{4}(?= )").Value).ToList();
        if (why.Any(id => id.Length == 0 || new Point(a, id) is var p && (p.L.Count == 0 || p.RaisedByRole == "examiner" || n.RestsOn.Any(r => r == id || p.Touches.Contains(r))))) return false;
        if (n.Versions().LastOrDefault() is not { L: { } record } last || T.Get(record, Node.WasChosen) == null) return false;
        string name = $"{n.Piece}/{last.Name}";
        var nodes = a.Nodes();
        var pieces = nodes.Where(x => !x.IsAlt && x.Key != "tree").ToList();
        if (T.Get(n.L, Node.InSrc) != name || pieces.Any(x => x is not { State: "chosen", Chosen: not null }) || NotIn(nodes, n, last.Name, pieces).Count > 0) return false;
        T.Remove(record, "SUPERSEDED"); T.Remove(record, Node.WasChosen);
        n.WriteVersion(last.Name, record);
        // Its guesses were set aside with it, and are held again.
        foreach (var f in a.Items("flags", "F").Where(f => T.Get(f.L, "BY") == name && T.Get(f.L, "STATE") == "superseded"))
        {
            T.Set(f.L, "STATE", "held");
            T.Write(f.File, f.L);
        }
        T.Remove(n.L, "STATE BEFORE"); T.Remove(n.L, "STALE BECAUSE");
        T.Set(n.L, "CHOSEN", name);
        n.Set("STATE", "chosen");
        return true;
    }

    /// <summary>The spec that a piece's chosen version was built from, which may be a different spec for the same piece.</summary>
    static Node Holder(List<Node> nodes, Node x) =>
        nodes.FirstOrDefault(h => h.IsAlt && h.ParentKey == x.Key && x.Chosen!.StartsWith(h.Piece + "/", StringComparison.Ordinal)) ?? x;

    /// <summary>Those of the pieces whose chosen code is not what a version was made of, by its record, or by when each was built where the record does not say.</summary>
    public static List<string> NotIn(List<Node> nodes, Node built, string version, IEnumerable<Node> pieces)
    {
        var madeOf = T.All(T.Read(built.VersionFile(version)), Node.MadeOf).ToHashSet();
        if (madeOf.Count > 0) return pieces.Where(x => !madeOf.Contains(x.Chosen!)).Select(x => x.Piece).ToList();
        var at = built.BuiltAt(version);
        return pieces.Where(x => Holder(nodes, x).BuiltAt(x.Chosen!.Split('/')[^1]) > at).Select(x => x.Piece).ToList();
    }

    /// <summary>The steps that need no model: state that follows from other state.</summary>
    /// <param name="down">The tools that cannot be called just now. A brief or a pushback that only they could give is not waited for.</param>
    public static void Tidy(App a, ISet<string>? down = null)
    {
        bool Down(Model m) => down?.Contains(m.Via) == true;
        TidyPack(a);
        TidyBindings(a);
        TidyRequests(a);
        TidyDeclined(a);
        TidyCompared(a);
        StandInWork.TidyIssues(a);
        TidyKept(a);
        NewBuild.Tidy(a);
        Design.SetAsideLeft(a);
        Design.Follow(a);
        var calls = a.Calls();
        for (int round = 0; round < 20; round++)
        {
            bool changed = false;
            var nodes = a.Nodes();
            List<Node> Kids(Node n) => nodes.Where(k => k.ParentKey == n.Key && !k.IsAlt).ToList();
            List<Node> Alts(Node n) => nodes.Where(k => k.ParentKey == n.Key && k.IsAlt).ToList();

            foreach (var n in nodes)
            {
                var kids = Kids(n);
                // It is no longer chosen, so it is to be built again anyway: the changes that waited on it are taken now.
                if (n.State != "chosen" && TakeWaiting(n)) { changed = true; continue; }
                // Nothing to check against the platform.
                if (n.State == "draft" && (n.Plan > 0 || kids.Count > 0) && n.UsesPlatform.Count == 0)
                {
                    n.Set("STATE", "bound");
                    changed = true;
                }
                // A piece it was built on has been built again since. Its code still refers to the version that was set aside.
                else if (!n.IsAlt && n.State is "building" or "compared" or "chosen" && n.Live().Count > 0 && BuiltBefore(a, nodes, n) is { } newer)
                {
                    n.Supersede($"{newer} was built again after it");
                    n.Set("STATE", "bound");
                    changed = true;
                }
                // A part changed under an assembly. One whose versions refer to the chosen code of its parts follows them,
                // and the published build is made again only when it is published.
                else if (kids.Count > 0 && n.State is "building" or "compared" or "chosen" && kids.Any(k => k.State != "chosen")
                         && (n.Live().Count > 0 || n.State != "building")
                         && !(n.Key == "tree" && Published(a)) && !(n.Live().Count > 0 && n.Live().All(v => Node.FollowsSrc(v.L))))
                {
                    n.Supersede("a part changed");
                    n.Set("STATE", "bound");
                    changed = true;
                }
                // The only version asked for is in.
                else if (!n.IsAlt && n.State is "bound" or "building")
                {
                    // Built in place, there is one version and nothing to compare it with.
                    bool inPlace = InPlace(a, n);
                    var alts = inPlace ? new List<Node>() : Alts(n);
                    var live = n.Live();
                    bool complete = live.Count >= (inPlace ? 1 : n.Sets) && alts.All(x => x.Live().Count >= x.Sets);
                    // A version its builder could not run is run by the comparer first.
                    if (complete && alts.Count == 0 && live.Count == 1 && WasRun(a, live[0].L))
                    {
                        Choose(n, alts, $"{n.Piece}/{live[0].Name}");
                        changed = true;
                    }
                }
            }

            var writers = a.SeatModels("question-writer").Where(m => m.Tools).ToList();
            var reader = a.SeatModels("answer-writer").FirstOrDefault();
            foreach (var p in a.Points())
            {
                if (p.State != "open") continue;
                var last = p.Last;

                // A person's answer has been read back and pushed back on.
                if (last != null && last.Status == "new")
                {
                    string v = $"a{last.N}";
                    bool read = last.Get("RULE AS READ").Length > 0 || reader == null
                                || Stuck(calls, new Job("answer-writer", p.Id, reader.Name, v));
                    // Left to the application: what was proposed stands, and there is nothing to push back on.
                    bool pushed = last.Deferred || Design.Pushers(a, last).All(m => last.PushedBy(m.Name) || Down(m) || Stuck(calls, new Job("pushback", p.Id, m.Name, v)));
                    if (!read || !pushed) continue;
                    // A model objected to the read-back, not to the answer. The answer writer writes it
                    // again, once, and the person is shown the second one.
                    if (last.NeedsReread && reader != null && !Stuck(calls, new Job("answer-writer", p.Id, reader.Name, v + "r"))) continue;
                    if (last.SentBack) last.Put("STATUS", "sent back");
                    else
                    {
                        foreach (var old in p.Answers.Where(x => x != last && !x.Status.StartsWith("superseded")))
                            old.Put("STATUS", $"superseded by {last.N}");
                        var rule = last.Get("RULE AS READ");
                        // Left open by the person: what was proposed when the point was raised stands.
                        string proposed = T.Get(p.L, "PROPOSED") is { Length: > 0 } was ? T.OneLine(was) : p.RuleNow;
                        string now = last.Deferred && proposed.Length > 0 ? proposed : rule.Length > 0 ? rule : last.Get("AS TYPED");
                        bool differs = Plain(now) != Plain(p.RuleNow);
                        T.Set(p.L, "RULE NOW", now);
                        if (last.Deferred) { last.Put("STATUS", "current"); T.Set(p.L, "STATE", "answered"); }
                        else last.Put("STATUS", "read back");
                        // An answer by the stand-in that a model still objects to after its reply, or that it was unsure
                        // of, is put to the person all the same, except where they asked to be asked nothing. It is built on meanwhile.
                        if (last.InPlace && a.Asks != "nothing")
                        {
                            string why = last.Get("SURE").StartsWith("low", StringComparison.OrdinalIgnoreCase) ? $"the {last.Role} was unsure of its answer"
                                : last.Replied && last.Objections.Any(o => !o.ReadBack) ? $"a model still objects to the {last.Role}'s answer, after its reply" : "";
                            if (why.Length > 0) T.Set(p.L, "PUT TO OWNER", why);
                        }
                        if (differs) Spread(a, p.Id, $"answer {last.N}"); else Settled(a, p, $"answer {last.N}");
                    }
                    T.Set(p.L, "ROUTE", "ask");
                    p.Save();
                    p.SaveAnswers();
                    changed = true;
                    continue;
                }

                // The designer's answer was objected to, and it cannot reply: the owner is asked, and nothing waits on a call.
                if (last is { ByDesigner: true, Status: "sent back" } && p.PutToOwner.Length == 0
                    && Design.WhyNot(Design.Gave(a, last), p, $"a{last.N}", calls, down) is { } mute)
                {
                    p.Set("PUT TO OWNER", $"a model objected to the designer's answer, and it could not reply: {mute}");
                    changed = true;
                    continue;
                }

                // A question for the designer that no model in the seat can answer just now is settled as any other that
                // only models hold the seat of: the first brief's rule is taken, or else it is left for the owner.
                if (Design.Answers(a, p) && Design.WhyNot(Design.Answerer(a), p, Design.Answering, calls, down) is { } cannot)
                {
                    T.Set(p.L, Design.LeftIt, cannot);
                    var written = p.Briefs();
                    var rule = written.Select(b => T.OneLine(T.Label(b.Text, "RULE"))).FirstOrDefault(r => r.Length > 0) ?? "";
                    if (rule.Length > 0 && p.Answers.Count == 0)
                    {
                        T.Set(p.L, "ROUTE", "settle");
                        var taken = p.NewAnswer($"method ({string.Join(", ", written.Select(b => b.Writer))})", rule, "proposed");
                        taken.Put("RULE AS READ", rule);
                        p.SaveAnswers();
                    }
                    p.Save();
                    changed = true;
                    continue;
                }

                // The rule taken from the briefs could not be pushed back on: it goes to a person.
                if (p.Route == "settle" && last is { Status: "proposed" } && last.Pushbacks.Count == 0)
                {
                    var m = SettlePusher(a, p, down);
                    if (m == null || Down(m) || Stuck(calls, new Job("pushback", p.Id, m.Name, $"a{last.N}")))
                    {
                        p.Set("ROUTE", "ask");
                        changed = true;
                    }
                    continue;
                }

                // Both question writers are in: decide who settles the point.
                if (p.Route != "") continue;
                var briefs = p.Briefs();
                if (writers.Any(w => briefs.All(b => b.Writer != w.Name) && !Down(w) && !Stuck(calls, new Job("question-writer", p.Id, w.Name))))
                    continue;
                // No brief can be written just now: the point waits for one, and is built on as proposed meanwhile.
                if (briefs.Count == 0 && writers.Count > 0 && writers.All(Down)) continue;
                var kinds = briefs.Select(b => (T.Label(b.Text, "KIND") ?? "").Trim().ToUpperInvariant().Split(' ')[0]).ToList();
                var first = briefs.Select(b => T.OneLine(T.Label(b.Text, "RULE"))).FirstOrDefault(r => r.Length > 0) ?? "";
                if (first.Length > 0 && p.RuleNow.Length == 0) T.Set(p.L, "RULE NOW", first);
                bool agree = briefs.Count >= 2 && kinds.Distinct().Count() == 1 && kinds[0] is "DEFECT" or "SETTLED";
                // A question for the designer is not settled by the first brief where a model in that seat can answer it.
                bool designers = Design.ForModels(a, p) && Design.WhyNot(Design.Answerer(a), p, Design.Answering, calls, down) == null;
                if (first.Length > 0 && (agree || (a.ModelsOnly(p.For) && !designers)))
                {
                    T.Set(p.L, "ROUTE", "settle");
                    var ans = p.NewAnswer($"method ({string.Join(", ", briefs.Select(b => b.Writer))})", first, "proposed");
                    ans.Put("RULE AS READ", first);
                    p.SaveAnswers();
                }
                else T.Set(p.L, "ROUTE", "ask");
                p.Save();
                changed = true;
            }

            // A point that has begun to wait for a person says since when, so that a wait line can count from it.
            foreach (var p in a.Points().Where(p => T.Get(p.L, "ASKED") == null && WaitsUnanswered(a, p)))
                p.Set("ASKED", T.Now());

            // Every collision model has read the batch.
            var (key, entries) = CollisionBatch(a);
            var checkers = a.SeatModels("collision");
            if (entries.Count > 0 && checkers.Count > 0 && checkers.All(m =>
                    File.Exists(a.Rel($"points/collisions/{key}-{m.Name}.md")) || Stuck(calls, new Job("collision", "app", m.Name, key))))
            {
                foreach (var e in entries) T.Append(a.Rel("points/collisions/covered.txt"), e);
                changed = true;
            }

            if (!changed) break;
        }
        // A kept build is committed as it was kept, before what was chosen since is put in the src folders.
        TidyCommit(a);
        Documents.TidyCommit(a);
        TidySrc(a);
    }

    /// <summary>Whether the description has words in it. Lines that start with &gt; or # say what to write, and do not count.</summary>
    public static bool Described(App a) => T.Read(a.Rel("description.md")).Any(l => l.Trim().Length > 0 && !l.StartsWith('>') && !l.StartsWith('#'));

    /// <summary>The role calls that are ready now. Notes say what is not running and why.</summary>
    /// <param name="down">The tools that cannot run just now. Nothing waits for a call that only they could make.</param>
    /// <param name="publish">The run was asked to publish: the whole application may be assembled again and examined.</param>
    /// <param name="gaveUp">Filled with the calls that would be ready, and are not started again because two tries of each came to nothing.</param>
    public static List<Job> Ready(App a, List<string> notes, ISet<string>? down = null, bool publish = false, List<Job>? gaveUp = null)
    {
        var jobs = new List<Job>();
        // A new build that a person asked for: the application is assembled as in a run that publishes.
        publish |= NewBuild.Asked(a) != null;
        var calls = a.Calls();
        // What another process has running: a call started by hand from another console, or by the page.
        // It is not started a second time here.
        var elsewhere = calls.Where(Scheduler.RunningElsewhere).ToList();
        bool reading = Reading(a);

        // The collision check and the frame rewrite both raise questions, and side by side they raised
        // the same question twice. So they go one after the other, and each is shown what the other
        // raised. The collision check goes first. Where the owner has said something about the whole
        // application the frame goes first, since that may drop the very answers a check would read.
        var (batch, unread) = CollisionBatch(a);
        bool frameStale = a.Has("frame.md") && a.FrameStale().Count > 0;
        bool pivot = frameStale && a.FrameStale().Any(l => l.StartsWith(Owner.Said, StringComparison.Ordinal));
        bool colliding = !reading && !pivot && unread.Count > 0 && a.Points().Count(p => p.RuleNow.Length > 0) >= 2
            && a.SeatModels("collision").Any(m => down?.Contains(m.Via) != true && !File.Exists(a.Rel($"points/collisions/{batch}-{m.Name}.md")) && !Stuck(calls, new Job("collision", "app", m.Name, batch)));

        void Add(string role, string target, Model? m, string variant = "")
        {
            string v = variant.Length > 0 ? $" --variant {variant}" : "";
            if (m == null) { notes.Add($"No model holds the {role} seat in roles.md, so {role} on {target} cannot run."); return; }
            if (NeedTools.Contains(role) && !m.Tools) { notes.Add($"{m.Name} has no tools and {role} needs them, so {role} on {target} cannot run."); return; }
            var job = new Job(role, target, m.Name, variant);
            if (InHand(elsewhere, job) is { } other)
            {
                notes.Add($"{role} on {target} is already running, started from another console or by the answering page ({other.Folder}). It is left to finish there.");
                return;
            }
            if (Stuck(calls, job))
            {
                gaveUp?.Add(job);
                notes.Add($"{StoppedAfter}{job}. To try again: espalier call {role} {target}{v} --model {m.Name}. To try all such calls again: espalier retry");
            }
            else jobs.Add(job);
        }
        Model? First(string role) => a.SeatModels(role).FirstOrDefault();

        // ---- the platform's catalog ----
        // It needs no frame, so it starts with the first run and goes on beside the framing.
        bool cataloging = false;
        if (Directory.Exists(a.Platform))
        {
            var pack = a.Pack();
            string at = a.PlatformAt();
            bool Behind(string was) => at.Length > 0 && was.Length > 0 && was != at;
            var wanted = new List<(string Target, Model? Model, string Variant)>();
            if (pack.Parts.Count == 0) wanted.Add(("pack", PickCataloger(a, 0), ""));
            else
            {
                if (Behind(pack.PartsAt)) wanted.Add(("pack", PickCataloger(a, 0), "refresh"));
                for (int i = 0; i < pack.Parts.Count; i++)
                {
                    var p = pack.Parts[i];
                    if (p.ReadAt.Length == 0) wanted.Add((p.Target, PickCataloger(a, i), ""));
                    else if (Behind(p.ReadAt)) wanted.Add((p.Target, PickCataloger(a, i), "refresh"));
                }
            }
            if (wanted.Count > 0 && a.Hold("cataloger"))
                notes.Add($"The cataloger is on hold, so the platform is surveyed without it. Not read: {string.Join(", ", wanted.Select(w => w.Target))}. To read one: espalier call cataloger <target>");
            else
            {
                int before = jobs.Count;
                foreach (var w in wanted) Add("cataloger", w.Target, w.Model, w.Variant);
                cataloging = jobs.Count > before;
            }
            if (at.Length == 0 && Directory.Exists(Path.Combine(a.Platform, ".git")))
                notes.Add($"git could not say which commit {a.Platform} is at, so the catalog is not brought up to date when the platform changes.");
        }

        // ---- the application ----
        if (!a.Has("frame.md"))
        {
            if (Described(a)) Add("framer", "app", First("framer"));
            else notes.Add($"Nothing to start from. Write what you want built, in your own words, in {a.Rel("description.md")}");
        }
        else
        {
            // An answer changed a rule the frame states: the framer writes the frame again.
            // It waits for every answer to be read back, so that one rewrite takes them all in.
            int before = jobs.Count;
            bool stale = frameStale;
            if (stale && reading) notes.Add("The frame is written again once every answer has been read back.");
            else if (stale && colliding) notes.Add("The frame is written again once the collision check has run, so that the two do not raise the same question.");
            else if (stale) Add("framer", "app", First("framer"), "revise");
            bool reframing = stale && (reading || colliding || jobs.Count > before);
            if (!a.Has("survey.md"))
            {
                if (!Directory.Exists(a.Platform))
                    notes.Add($"The pack names no platform folder that exists ({Path.Combine(a.PackDir, "pack.md")}, PLATFORM), so there is nothing to survey.");
                else if (cataloging) notes.Add("The survey starts when the platform's parts have been read.");
                else if (reframing) notes.Add("The survey starts when the frame has been written again.");
                else Add("surveyor", "app", First("surveyor"));
            }
            else if (File.GetLastWriteTimeUtc(a.Rel("frame.md")) > File.GetLastWriteTimeUtc(a.Rel("survey.md")))
                notes.Add("The frame was written again after the survey was made. To survey again: espalier call surveyor app");

            // ---- what the application is built with ----
            // How the application is delivered is chosen with its architecture, from its requirements, and what it
            // is built with follows from that. So the outfit is written once the architecture is, with the survey
            // in hand. An application broken down before it had an architecture is not held up for one.
            if (!a.Has("outfit.md"))
            {
                if (reframing) notes.Add("What the application is built with is chosen when the frame has been written again.");
                else if (!a.Has("architecture.md") && a.FindNode("tree") == null)
                    notes.Add("What the application is built with is chosen once the architecture says how it is delivered (architecture.md).");
                else Add("outfitter", "app", Outfitter(a));
            }
            else if (a.OutfitStale().Count > 0) Add("outfitter", "app", Outfitter(a), "revise");
            else if (a.Has("survey.md") && !Outfitted(a)) Add("outfitter", "app", Outfitter(a), "survey");
            else if (!reframing && File.GetLastWriteTimeUtc(a.Rel("frame.md")) > File.GetLastWriteTimeUtc(a.Rel("outfit.md")))
                notes.Add("The frame was written again after what the application is built with was chosen. To choose again: espalier call outfitter app");
            // The outfit starts from the pack's notes on building. When they change, the two can come to disagree.
            else if (File.Exists(Path.Combine(a.PackDir, "pack.md")) && File.GetLastWriteTimeUtc(Path.Combine(a.PackDir, "pack.md")) > File.GetLastWriteTimeUtc(a.Rel("outfit.md")))
                notes.Add("The pack's notes were changed after what the application is built with was chosen, so the two may disagree. To choose again: espalier call outfitter app");
        }

        // ---- how its screens are to look ----
        // A model holds the designer seat and there is no design: it writes one once it is known what the application is
        // built with, and nothing is built meanwhile. Not where its call cannot run just now, or stopped after two tries.
        // Where the seat holds several models each writes one, apart from the others, and what is built decides between them.
        bool designing = false, noDesign = false;
        if (Design.Holder(a) != null && !a.Has(Design.FileName) && a.Has("frame.md") && Outfitted(a) && a.OutfitStale().Count == 0)
        {
            if (frameStale) notes.Add("The design is written once the frame has been written again.");
            else
                foreach (var designer in Design.Writers(a).Where(m => !Design.HandedIn(a, m.Name)))
                {
                    int before = jobs.Count;
                    Add(Design.Seat, "app", designer, Design.Write);
                    designing |= jobs.Count > before && down?.Contains(designer.Via) != true;
                }
        }

        // ---- the tree ----
        // The breakdown names what each piece uses, so it starts once the outfit says what comes from outside the platform.
        var nodes = a.Nodes();
        bool brokenDown = nodes.Any(n => n.Key == "tree");
        // ---- the architecture ----
        // How the application is delivered, the layers, the systems in each and what each offers the others are set
        // before the outfit and the breakdown, which then work inside them. It needs the frame and the survey.
        if (a.Has("frame.md") && a.Has("survey.md"))
        {
            if (a.ArchitectureStale().Count > 0) Add("architect", "app", Architect(a), "revise");
            else if (!a.Has("architecture.md"))
            {
                if (!brokenDown && frameStale) notes.Add("The architecture is written once the frame has been written again.");
                else if (!brokenDown) Add("architect", "app", Architect(a));
                else notes.Add("This application was broken down with no architecture written: no layers, and nothing set on what each system offers the others. " +
                               "To write one: espalier call architect app. The application's spec and each system's are then read again against it.");
            }
        }
        if (a.Has("frame.md") && a.Has("survey.md") && !brokenDown)
        {
            if (!a.Has("architecture.md")) notes.Add("The breakdown starts once the architecture is written: how the application is delivered, the layers, the systems, and what each offers the others (architecture.md).");
            else if (!Outfitted(a)) notes.Add("The breakdown starts once what the application is built with has been chosen, with the architecture and the survey in hand (outfit.md).");
            else Add("decomposer", "tree", First("decomposer"));
        }

        // ---- requests the platform may already meet ----
        foreach (var r in a.Items("requests", "R"))
            if ((T.Get(r.L, "STATE") ?? "open") is "open" or "sent" && T.Get(r.L, "PLATFORM CHANGED") != null)
                Add("follow-up", r.Id, FollowUp(a));

        // A piece is built once every system below it has been tried on its own and what was found there has been
        // weighed. Below means: reached through what it uses and what it holds, in another system. A system that
        // reaches back is not waited for, and neither is a trial or a weighing that cannot run just now.
        var issues = a.Issues();
        var byKey = nodes.ToDictionary(x => x.Key, x => x);
        IEnumerable<string> Under(Node x) => x.UsesPieces.Select(u => "tree/" + u).Concat(nodes.Where(k => k.ParentKey == x.Key && !k.IsAlt).Select(k => k.Key)).Where(byKey.ContainsKey);
        HashSet<string> SystemsBelow(IEnumerable<Node> from)
        {
            var seen = new HashSet<string>();
            var todo = new Stack<Node>(from);
            while (todo.Count > 0)
                foreach (string next in Under(todo.Pop()))
                    if (seen.Add(next)) todo.Push(byKey[next]);
            return seen.Select(SystemOf).Where(x => x != null).Select(x => x!).ToHashSet();
        }
        var reach = nodes.Where(IsSystem).ToDictionary(x => x.Key, x => SystemsBelow(nodes.Where(k => !k.IsAlt && SystemOf(k.Key) == x.Key)));
        var tester = Examiner(a);
        var weigher = Triage(a);
        var unweighed = issues.Where(i => i.State == "found").ToList();
        bool canWeigh = unweighed.Count > 0 && weigher != null && down?.Contains(weigher.Via) != true && !Stuck(calls, new Job("triage", "app", weigher.Name, IssueBatch(unweighed)));
        bool CanTry(Node system) => a.Code.Length > 0 && tester is { Tools: true } && down?.Contains(tester.Via) != true && !Stuck(calls, new Job("examiner", system.Key, tester.Name));
        bool In(Issue i, Node system) => i.On.Any(p => SystemOf("tree/" + p) == system.Key) || (i.On.Count == 0 && T.Get(i.L, "FOUND BY") == $"examiner on {system.Piece}");
        // A model holds the reviewer seat: a system's code is read once it has been tried, before anything is built on it.
        var codeReader = Review.Holder(a);
        bool CanRead(Node system) => a.Code.Length > 0 && codeReader is { Tools: true } && down?.Contains(codeReader.Via) != true && !Stuck(calls, new Job(Review.Seat, system.Key, codeReader.Name));
        var unsettled = nodes.Where(IsSystem).Where(x => x.State != "chosen" || (NeedsTrial(x, issues) && CanTry(x)) || (Review.Due(x, issues) && CanRead(x)) || (canWeigh && unweighed.Any(i => In(i, x))))
            .Select(x => x.Key).ToHashSet();
        string? Untried(Node n)
        {
            string? own = SystemOf(n.Key);
            return SystemsBelow(new[] { n }).FirstOrDefault(t => t != own && unsettled.Contains(t) && (own == null || !reach[t].Contains(own)));
        }
        var afterTrial = new List<(string Piece, string System)>();
        var afterOthers = new List<(string Piece, string Uses)>();
        int staleBelow = 0;
        bool noOutfit = false;
        var behind = Behind(nodes);
        var holds = WalkThroughHolds(a);
        var waiting = new HashSet<string>();
        foreach (var r in a.Items("requests", "R"))
            if ((T.Get(r.L, "STATE") ?? "open") is "open" or "sent")
                foreach (var w in Requests.WaitingPieces(r.L))
                    waiting.Add(w);

        foreach (var n in nodes)
        {
            var kids = nodes.Where(k => k.ParentKey == n.Key && !k.IsAlt).ToList();
            var alts = nodes.Where(k => k.ParentKey == n.Key && k.IsAlt).ToList();
            if (n.State == "stale")
            {
                // The spec above it is stale too. That one is read again first, since reading it may write this one again.
                // Not where that reading has stopped after two tries: this one is then read without waiting for it.
                if (nodes.Any(x => x.State == "stale" && n.Key.StartsWith(x.Key + "/", StringComparison.Ordinal)
                                   && !(First("decomposer") is { } reader && Stuck(calls, new Job("decomposer", x.Key, reader.Name, "revise"))))) staleBelow++;
                else Add("decomposer", n.Key, First("decomposer"), "revise");
                continue;
            }
            // A builder of a piece that uses it reported a fault in its chosen version: the comparer builds and
            // runs that version with the report in hand. It stays chosen meanwhile, so nothing built on it moves.
            if (n.State == "chosen" && !n.IsAlt && Reports(n).Count > 0) { Add("comparer", n.Key, First("comparer")); continue; }
            // A model holds the looks seat, and the piece has pictures nobody has given a verdict on: it looks at them in the owner's place.
            if (n.State == "chosen" && !n.IsAlt && Looks.Holder(a) is { } looker && Looks.Due(a, n).Count > 0) Add(Looks.Seat, n.Key, looker);
            if (n.State == "draft")
            {
                // A system is not split while a walk-through traced through it waits for a person. No other system waits for it.
                if (n.Plan == 0 && kids.Count == 0 && IsSystem(n) && holds.TryGetValue(n.Key, out var held)) notes.Add(held);
                else if (n.Plan == 0 && kids.Count == 0) Add("decomposer", n.Key, First("decomposer"));
                else if (n.UsesPlatform.Count > 0) Add("binder", n.Key, First("binder"));
                continue;
            }
            if (n.State == "compared" && !n.IsAlt && T.Get(n.L, "CHOSEN") == null)
            {
                // Its comparisons ran out, and the owner's setting does not put that to them: the stand-in says what is done.
                if (StandInWork.For(a, n) != null) Add(StandInName, n.Key, StandIn(a));
                else notes.Add($"{n.Piece} was compared and no version went forward. The evidence is {T.Get(n.L, "EVIDENCE")}. It waits for the owner." +
                               (T.Get(n.L, StandInWork.Put) is { } left ? $" It was put to them because {left}. To choose one: espalier choose {n.Piece} <version>" : ""));
            }
            if (n.State is not ("bound" or "building")) continue;
            // A different spec for a piece that is built in place: there is nothing to compare, so it is not built.
            if (n.IsAlt && nodes.FirstOrDefault(x => x.Key == n.ParentKey) is { } main && InPlace(a, main)) continue;
            if (waiting.Contains(n.Piece)) { notes.Add($"{n.Piece} waits on a request to the platform."); continue; }
            // Once a build has been kept, the whole application is assembled again only when it is published.
            if (n.Key == "tree" && !publish && Published(a)) { notes.Add(PublishNote(a)); continue; }
            if (kids.Any(k => k.State != "chosen")) continue;          // its parts are not built yet
            // Nothing is built before it is known what the application is built with, or while that is being written again.
            if (!Outfitted(a) || a.OutfitStale().Count > 0) { noOutfit = true; continue; }
            // A designer is writing how the screens are to look: what is built is given it, so it is written first.
            if (designing) { noDesign = true; continue; }
            // It is built against the code of the pieces it uses, so they are built first.
            if (UnbuiltUses(n, nodes) is { Count: > 0 } first) { afterOthers.Add((n.Piece, first[0].Piece)); continue; }
            if (Untried(n) is { } below) { afterTrial.Add((n.Piece, below["tree/".Length..])); continue; }
            // A piece that holds copies of code that has changed is gathered again first, once nothing else is running.
            if (n.Key == "tree" && behind.Count > 0) continue;

            var live = n.Live();
            bool inPlace = InPlace(a, n);
            int sets = inPlace ? 1 : n.Sets;
            if (inPlace) alts = new List<Node>();
            int from = n.Versions().Where(v => T.Get(v.L, "SUPERSEDED") != null).Select(v => Node.VersionNumber(v.Name)).DefaultIfEmpty(0).Max();
            for (int k = from + 1; k <= from + sets; k++)
                if (live.All(v => v.Name != $"v{k}"))
                    Add("builder", n.Key, PickBuilder(a, n, k, calls, down), $"v{k}");

            if (n.IsAlt) continue;
            bool complete = live.Count >= sets && alts.All(x => x.Live().Count >= x.Sets);
            if (complete && live.Count + alts.Sum(x => x.Live().Count) > 1) Add("comparer", n.Key, First("comparer"));
            // One version, from a model that could not run what it wrote: the comparer builds and runs it.
            else if (complete && live.Count == 1 && alts.Count == 0 && !WasRun(a, live[0].L)) Add("comparer", n.Key, First("comparer"));
        }
        // Each system is tried on its own against the promises it has a part in, before anything is built on it.
        if (a.Code.Length > 0)
            foreach (var system in nodes.Where(x => IsSystem(x) && x.State == "chosen" && NeedsTrial(x, issues)))
                Add("examiner", system.Key, Examiner(a));
        // Its code is read once the trial is done, where a model holds the reviewer seat. What it reports is weighed as any issue is.
        if (a.Code.Length > 0 && codeReader != null)
            foreach (var system in nodes.Where(x => Review.Due(x, issues)))
                Add(Review.Seat, system.Key, codeReader);
        // What was found is weighed before anything is built again from it: all that is waiting, in one call.
        if (unweighed.Count > 0) Add("triage", "app", weigher, IssueBatch(unweighed));
        // One that waits for a person, and that the owner's setting does not put to them, is decided by the stand-in.
        foreach (var i in issues.Where(i => StandInWork.For(a, i) != null)) Add(StandInName, i.Id, StandIn(a));
        if (afterTrial.Count > 0)
            notes.Add($"{afterTrial.Count} {(afterTrial.Count == 1 ? "piece is" : "pieces are")} built once the systems below {(afterTrial.Count == 1 ? "it" : "them")} have been tried on their own and what was found is weighed. " +
                      $"The first is {afterTrial[0].Piece}, after {afterTrial[0].System}.");
        var waitingChanges = nodes.Where(x => T.All(x.L, Waiting).Count > 0).Select(x => x.Piece).ToList();
        if (waitingChanges.Count > 0)
            notes.Add($"{waitingChanges.Count} built {(waitingChanges.Count == 1 ? "piece has" : "pieces have")} a change waiting, taken together when the work in hand is done: {string.Join(", ", waitingChanges)}.");
        bool assembling = nodes.Any(x => x.Key == "tree" && x.State != "chosen") && (publish || !Published(a));
        foreach (var (n, changed) in behind)
            notes.Add($"{n.Piece} holds copies of other pieces' code and is behind {changed.Count} {(changed.Count == 1 ? "piece" : "pieces")}: {string.Join(", ", changed.Take(6))}{(changed.Count > 6 ? $", and {changed.Count - 6} more" : "")}. " +
                      (assembling ? "It is gathered again before the application is assembled." : "It is gathered again when the application is published."));
        // The assembled application is tried against what was asked for, once for each version of it that is chosen.
        if (nodes.FirstOrDefault(x => x.Key == "tree") is { State: "chosen" } whole && T.Get(whole.L, "CHOSEN") is { Length: > 0 } assembled)
        {
            string examined = T.Get(whole.L, "EXAMINED") ?? "";
            if (!examined.StartsWith(assembled + " ")) Add("examiner", "tree", Examiner(a));
            else if (examined[(assembled.Length + 1)..].Split(' ') is [var evidence, "faults", var count])
                notes.Add($"The assembled application was examined, and {(count == "1" ? "1 fault was" : count + " faults were")} named. What was tried, and what could not be, is in evidence/{evidence}/evidence.md");
        }
        // A model holds the designer seat: it looks at each assembled version once, when that version has been examined,
        // and what it finds weak waits for the owner. It goes by the design, so that is written first.
        if (Design.BehindRubric(a))
            notes.Add($"The rubric was changed after the design was written, so the two may disagree. To have the design written again: espalier call {Design.Seat} app");
        if (Design.Looker(a) is { } reviewer && Design.NothingBecause(a) == null && !designing && Design.Assembled(a) is { } toSee && !Design.Looked(a, toSee.Version))
        {
            if (Looks.PicturesIn(a, toSee.Evidence).Count > 0) Add(Design.Seat, "tree", reviewer, Design.Review);
            else notes.Add($"The designer has nothing to look at: the trial of {toSee.Version} left no pictures or recordings ({toSee.Evidence}).");
        }
        // The code of an assembled version is read as a whole once, where a model holds the reviewer seat: for what shows
        // only across systems. And each build that is kept is given its documents, written from its code.
        if (a.Code.Length > 0 && codeReader != null && Review.Assembled(a) != null) Add(Review.Seat, "tree", codeReader);
        if (Documents.Due(a) != null) Add(Documents.Role, "app", Documents.Writer(a));
        // Several designs are being compared. One is chosen from what was built to each: by a model in the looks seat that
        // wrote none of them, once enough pieces show more than one, or by the owner on the page at any time. Nothing
        // waits for it: the first is built to meanwhile.
        if (Design.Open(a) && !designing)
        {
            var between = Design.Candidates(a);
            var shown = Design.ShownInSeveral(a, nodes);
            bool allBuilt = nodes.Where(x => !x.IsAlt && x.Key != "tree").All(x => x.State == "chosen");
            string these = $"{between.Count} designs of how the screens are to look are being compared ({string.Join(", ", between)}), and the design of {between[0]} is the one built to until one is chosen";
            if (shown.Count >= Design.EnoughPieces || (shown.Count > 0 && allBuilt))
            {
                if (Design.Judge(a) is { } judge) Add(Looks.Seat, "app", judge, Design.Choose);
                else notes.Add($"{these}. {(shown.Count == 1 ? "1 piece was" : shown.Count + " pieces were")} built to more than one of them, and no model in the {Looks.Seat} seat wrote none of them. Choose one under Designer on the page.");
            }
            else if (allBuilt) notes.Add($"{these}. No piece was built to more than one of them, so there is nothing to choose by. Choose one under Designer on the page.");
            else notes.Add($"{these}. That is done once {Design.EnoughPieces} pieces have been built to more than one of them and pictures taken ({shown.Count} so far), or by you at any time, under Designer on the page.");
        }
        if (noDesign) notes.Add($"Nothing is built until {(Design.Writers(a).Count > 1 ? "each designer" : "the designer")} has written how the screens are to look.");
        if (a.Code.Length > 0 && a.BuildOutput() == null && nodes.Any(x => x.State == "chosen" && x.Key != "tree"))
            notes.Add("pack.md has no BUILD OUTPUT line, so no piece's chosen code is put in its src folder, and a piece is built again whenever a piece it uses is. " +
                      "Name the folders a build writes inside a version's folder, such as `BUILD OUTPUT: bin, obj`, or `BUILD OUTPUT: NONE`.");
        // What was chosen since the published build is in it once it is published.
        if (!publish && Published(a) && nodes.FirstOrDefault(x => x.Key == "tree") is { State: "chosen" } && SincePublished(a).Count > 0) notes.Add(PublishNote(a));
        // A model on a builder seat that has been given builds here, none of which is in use.
        foreach (string m in a.SeatModels("builder").Concat(a.SeatModels("builder small")).Select(m => m.Name).Distinct())
        {
            int given = calls.Count(c => c.Role == "builder" && c.Model == m);
            if (given >= 3 && !nodes.Any(x => x.Live().Any(v => T.Get(v.L, "BUILT BY") == m)))
                notes.Add($"{m} has been given {given} builds here and none of them is in use. roles.md says which seats it holds.");
        }
        if (noOutfit) notes.Add(a.Has("outfit.md")
            ? "Nothing is built while what the application is built with is being written again (outfit.md)."
            : "Nothing is built until what the application is built with has been chosen: its language, its tools and its libraries (outfit.md).");
        if (staleBelow > 0)
            notes.Add($"{staleBelow} stale {(staleBelow == 1 ? "spec is" : "specs are")} read again after the stale spec above {(staleBelow == 1 ? "it" : "them")}, which may write {(staleBelow == 1 ? "it" : "them")} again.");
        if (afterOthers.Count is > 0 and <= 3)
            notes.Add(string.Join("; ", afterOthers.Select(w => $"{w.Piece} is built after {w.Uses}, which it uses")) + ".");
        else if (afterOthers.Count > 3)
            notes.Add($"{afterOthers.Count} pieces are built after the pieces they use, which are not built yet. The first is {afterOthers[0].Piece}, after {afterOthers[0].Uses}.");

        // ---- points ----
        var writers = a.SeatModels("question-writer");
        foreach (var w in writers.Where(w => !w.Tools))
            notes.Add($"{w.Name} holds the question-writer seat but has no tools, so it writes no briefs.");
        foreach (var p in a.Points())
        {
            if (p.State != "open") continue;
            var last = p.Last;
            // A point the setting does not put to a person, or that has waited too long for one, is answered by the
            // stand-in. An answer of its own that a model objected to goes back to it once, as a reply.
            if (last is { ByStandIn: true, Status: "sent back" }) { Add(StandInName, p.Id, StandIn(a), $"a{last.N}"); continue; }
            if (ForStandIn(a, p) != null) { Add(StandInName, p.Id, StandIn(a)); continue; }
            // A question about how it looks that only models hold the seat of is answered by one of them, in the same way.
            if (last is { ByDesigner: true, Status: "sent back" })
            {
                if (p.PutToOwner.Length == 0) Add(Design.Seat, p.Id, Design.Gave(a, last), $"a{last.N}");
                continue;
            }
            if (Design.Answers(a, p)) { Add(Design.Seat, p.Id, Design.Answerer(a), Design.Answering); continue; }
            if (last != null && last.Status == "new")
            {
                string v = $"a{last.N}";
                var reader = First("answer-writer");
                bool readBack = last.Get("RULE AS READ").Length > 0;
                if (!readBack) Add("answer-writer", p.Id, reader, v);
                // Pushback judges the answer as it was read back, so it comes after the read-back.
                if ((readBack || reader == null || Stuck(calls, new Job("answer-writer", p.Id, reader.Name, v))) && !last.Deferred)
                    foreach (var m in Design.Pushers(a, last))
                        if (!last.PushedBy(m.Name)) Add("pushback", p.Id, m, v);
                // Every model has judged it, and one objected to the read-back: it is written again, once.
                if (readBack && !last.Deferred && last.NeedsReread
                    && Design.Pushers(a, last).All(m => last.PushedBy(m.Name) || Stuck(calls, new Job("pushback", p.Id, m.Name, v))))
                    Add("answer-writer", p.Id, reader, v + "r");
            }
            else if (p.Route == "")
            {
                foreach (var w in writers.Where(w => w.Tools))
                    if (!File.Exists(p.BriefFile(w.Name))) Add("question-writer", p.Id, w);
            }
            else if (p.Route == "settle" && last is { Status: "proposed" } && last.Pushbacks.Count == 0)
                Add("pushback", p.Id, SettlePusher(a, p, down), $"a{last.N}");
        }

        // ---- collisions ----
        // One check per batch of answers, once they have all been read back. The seat's models go
        // one after another, so each is shown what the ones before it raised.
        var (key, entries) = CollisionBatch(a);
        if (entries.Count > 0 && a.Points().Count(p => p.RuleNow.Length > 0) >= 2)
        {
            if (reading) notes.Add("The collision check runs once every answer has been read back.");
            else if (pivot) notes.Add("The collision check runs once the frame has been written again for what the owner said.");
            else
                foreach (var m in a.SeatModels("collision"))
                {
                    if (File.Exists(a.Rel($"points/collisions/{key}-{m.Name}.md"))) continue;
                    int before = jobs.Count;
                    Add("collision", "app", m, key);
                    if (jobs.Count > before) break;
                }
        }

        // ---- a look over all the questions, when someone asks for one ----
        // It comes last, so that it sees every answer and every question the other roles raised.
        if (a.Has("oversee.md"))
        {
            if (reading) notes.Add("The questions are looked over once every answer has been read back.");
            else if (colliding || frameStale) notes.Add("The questions are looked over once the collision check has run and the frame has been written again.");
            else Add("overseer", "app", Overseer(a));
        }

        // ---- requests to the platform ----
        var forMaintainer = new List<string>();
        foreach (var r in a.Items("requests", "R"))
        {
            if ((T.Get(r.L, "STATE") ?? "open") != "open") continue;
            if (a.Hold("repair")) forMaintainer.Add(r.Id);
            else Add("repair", r.Id, First("repair"));
        }
        if (forMaintainer.Count is > 0 and <= 3)
            notes.Add($"{string.Join(", ", forMaintainer)}: for the platform maintainer to start, with: espalier call repair <request>");
        else if (forMaintainer.Count > 3)
            notes.Add($"{forMaintainer.Count} requests, {forMaintainer[0]} to {forMaintainer[^1]}, are for the platform maintainer. " +
                      $"One at a time: espalier call repair <request>. Or all at once: give {Requests.FileName}, beside the board, to whoever works on the platform");

        // ---- a look over what was decided with nobody asked ----
        // It comes last: with little to look over, it waits until nothing else is ready or running.
        if (StandInWork.LookDue(a, jobs.Count > 0 || calls.Any(Scheduler.RunningNow))) Add(StandInName, "app", StandIn(a), StandInWork.Look);

        notes.RemoveAll(string.IsNullOrWhiteSpace);
        var distinct = notes.Distinct().ToList();
        notes.Clear();
        notes.AddRange(distinct);
        return NotWhileWritten(a, nodes, calls, jobs, notes);
    }

    /// <summary>
    /// Which model builds version k. Versions of one spec go to different models in turn. A leaf
    /// with a short plan goes to the "builder small" seat. A model the message did not fit is skipped,
    /// and so is one whose tool cannot be called just now, while another model holds the seat.
    /// </summary>
    public static Model? PickBuilder(App a, Node n, int k, List<CallRecord> calls, ISet<string>? down = null)
    {
        var small = a.SeatModels("builder small");
        // The builder seat's models take turns from a different place for each piece, so that pieces asking for
        // one version are not all built by the model the seat lists first.
        var builders = a.SeatModels("builder");
        if (builders.Count > 1)
        {
            int start = n.Key.Sum(c => (int)c) % builders.Count;
            builders = builders.Skip(start).Concat(builders.Take(start)).ToList();
        }
        var seat = n.Plan > 0 && n.Plan <= a.SmallPlan && small.Count > 0 ? small.Concat(builders).ToList() : builders;
        var tooBig = calls.Where(c => c.Role == "builder" && c.Target == n.Key && c.Result.StartsWith("did not fit")).Select(c => c.Model).ToHashSet();
        seat = seat.Where(m => !tooBig.Contains(m.Name)).DistinctBy(m => m.Name).ToList();
        // A model that gave nothing usable for this version twice is passed over, so the version goes to the next one.
        // Where every model has, the version stays with the one whose turn it was, and a note says it stopped.
        var able = seat.Where(m => !Stuck(calls, new Job("builder", n.Key, m.Name, $"v{k}"))).ToList();
        if (able.Count > 0) seat = able;
        // The version's turn is worked out over the whole seat, so that a tool going down moves only the versions that were its own.
        var turn = seat.Count == 0 ? null : seat[(k - 1) % seat.Count];
        if (turn != null && down?.Contains(turn.Via) == true && seat.Where(m => !down.Contains(m.Via)).ToList() is { Count: > 0 } up)
            turn = up[(k - 1) % up.Count];
        return turn;
    }
}
