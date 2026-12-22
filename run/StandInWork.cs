using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// What the stand-in does besides answering points: it decides an issue that waits for the owner, says what is
/// done with a piece whose comparisons ran out, and looks over what the roles decided, against the owner's record.
/// Which of these reach it is worked out from the state and the ask and wait lines of roles.md. Nothing here judges
/// an issue, a version or a detail.
/// </summary>
static class StandInWork
{
    /// <summary>On an issue, a spec or a guess: what the stand-in said, as "what | why | from | sure | who, date".</summary>
    public const string Said = "STAND-IN SAID";
    /// <summary>The same, once the owner has decided it themselves.</summary>
    public const string HadSaid = "STAND-IN HAD SAID";
    /// <summary>What the owner themselves decided about an issue.</summary>
    public const string OwnerDecided = "OWNER DECIDED";
    /// <summary>When it began to wait for a person, and why the stand-in left it to them. The same lines as on a point.</summary>
    public const string Asked = "ASKED", Put = "PUT TO OWNER";
    /// <summary>On a decided detail or a held guess: the stand-in has looked at it. On a detail, with a name for the rule it saw.</summary>
    public const string Looked = "LOOKED OVER";
    /// <summary>On a spec: what the stand-in told the next builder, when it had the piece built again.</summary>
    public const string BuildAgain = "BUILD AGAIN";

    public const string Look = "look";
    const string ShownFile = "looked-over.txt";
    /// <summary>How many decisions not looked over yet make a look due while other work is ready, and how many one look is given.</summary>
    public const int LookAt = 10, LookMost = 60;

    // ---------- which of them are the stand-in's ----------

    /// <summary>Why the stand-in decides this issue now, or null where it does not. An issue that stops work is among what is critical.</summary>
    public static string? For(App a, Issue i) => i.State != "asked" || T.Get(i.L, Put) != null ? null : Why(a, true, i.L);

    /// <summary>The piece was compared, no version went forward after it was built again twice, and nobody has said what is done.</summary>
    public static bool RanOut(Node n) => !n.IsAlt && n.State == "compared" && T.Get(n.L, "CHOSEN") == null && T.Get(n.L, Asked) != null;

    /// <summary>Why the stand-in decides about this piece now, or null where it does not.</summary>
    public static string? For(App a, Node n) => !RanOut(n) || T.Get(n.L, Put) != null ? null : Why(a, false, n.L);

    static string? Why(App a, bool critical, List<string> l)
    {
        if (a.Asks == "nothing") return "roles.md says ask: nothing";
        if (a.Asks == "critical" && !critical) return "roles.md says ask: critical, and it is not";
        return a.Wait is { } wait && DateTimeOffset.TryParse(T.Get(l, Asked) ?? "", out var at) && DateTimeOffset.Now - at >= wait ? Flow.Nobody(wait) : null;
    }

    /// <summary>Stamps an issue when it begins to wait for a person, and takes the stamp off once it no longer does.</summary>
    public static void TidyIssues(App a)
    {
        foreach (var i in a.Issues())
        {
            bool stamped = T.Get(i.L, Asked) != null;
            if (i.State == "asked" && !stamped) i.Set(Asked, T.Now());
            else if (i.State != "asked" && (stamped || T.Get(i.L, Put) != null)) { Clear(i.L); i.Save(); }
        }
    }

    /// <summary>It no longer waits for a person.</summary>
    public static void Clear(List<string> l) { T.Remove(l, Asked); T.Remove(l, Put); }

    /// <summary>A person has decided what the stand-in had said something about. What it said is kept, for the record it is shown.</summary>
    public static void Overtaken(List<string> l)
    {
        Clear(l);
        var said = T.All(l, Said);
        T.Remove(l, Said);
        foreach (string s in said) T.Add(l, HadSaid, s);
    }

    public static bool IsStandIn(string by) => by == Flow.StandInName || by.StartsWith(Flow.StandInName + " (", StringComparison.Ordinal);

    /// <summary>The rule is the owner's own: a person answered it, or confirmed it, and nothing has replaced that.</summary>
    static bool OwnersRule(Point p) => p.Answers.Any(x => (x.ByPerson || x.Get("CONFIRMED").Length > 0) && !x.Status.StartsWith("superseded"));

    // ---------- the look over what was decided ----------

    static string Mark(string rule)
    {
        uint h = 2166136261;
        foreach (char c in rule) h = (h ^ c) * 16777619;
        return $"r{h:x8}";
    }

    /// <summary>
    /// What was decided with nobody asked and the stand-in has not looked at: each decided detail, again where its rule
    /// has changed since, and each guess a builder made that no point was opened for.
    /// </summary>
    public static List<(string Id, string Mark, string Text)> Unlooked(App a)
    {
        var l = new List<(string, string, string)>();
        var left = Owner.LeftAsIs(a);
        foreach (var p in a.Points().Where(p => p.Decided && !p.ReadsBack && !OwnersRule(p)))
        {
            // The owner looked it over and left it as it is, and its rule has not changed since: that is their word on it.
            if (left.TryGetValue(p.Id, out var rule) && rule == T.OneLine(p.RuleNow)) continue;
            string mark = Mark(p.RuleNow);
            if ((T.Get(p.L, Looked) ?? "").StartsWith(mark)) continue;
            l.Add((p.Id, mark, $"{p.Id} ({T.Get(p.L, "RAISED BY")}): {p.About}\n    BUILT ON: {p.RuleNow}"));
        }
        foreach (var f in a.Items("flags", "F"))
            if ((T.Get(f.L, "STATE") ?? "held") == "held" && T.Get(f.L, "BY") != "Espalier" && T.Get(f.L, "POINT") == null && T.Get(f.L, Looked) == null)
                l.Add((f.Id, "held", $"{f.Id} (a guess by the builder of {T.Get(f.L, "BY")})\n    ASSUMED: {T.Get(f.L, "ASSUMED")}"));
        return l;
    }

    /// <summary>
    /// A look is due once enough was decided since the last one, or once nothing else is ready or running. With nothing
    /// on the owner's record there is nothing to hold a detail against, and no look is made.
    /// </summary>
    public static bool LookDue(App a, bool busy)
    {
        int n = Unlooked(a).Count;
        return n > 0 && (n >= LookAt || !busy) && RecordIds(a).Count > 0;
    }

    /// <summary>What the owner's record holds, by the ids it is listed under.</summary>
    static HashSet<string> RecordIds(App a)
    {
        var ids = new HashSet<string>();
        Roles.Record(a, ids);
        return ids;
    }

    // ---------- what it is given ----------

    /// <summary>A call that is not about a point.</summary>
    public static bool Takes(Job job) => job.Target == "app" || job.Target.StartsWith("tree", StringComparison.Ordinal) || Regex.IsMatch(job.Target, @"^I\d{4}$");

    /// <summary>The part of the stand-in's task that says what to decide. The description, the frame, owner.md and the record come with every task.</summary>
    public static void Task(App a, Job job, string callDir, Action<string, string> body, Action<string, string> give)
    {
        string setting = $". The owner's setting is ask: {a.Asks}.";
        if (job.Target == "app")
        {
            var shown = Unlooked(a).Take(LookMost).ToList();
            T.Write(Path.Combine(callDir, ShownFile), shown.Select(x => $"{x.Id} {x.Mark}").ToArray());
            body("LOOK OVER WHAT WAS DECIDED. Nobody was asked about these. Name each one that goes against something on the owner's record, and no other",
                string.Join("\n", shown.Select(x => x.Text).DefaultIfEmpty("Nothing is waiting to be looked over.")));
            return;
        }
        if (job.Target.StartsWith("tree", StringComparison.Ordinal))
        {
            var n = a.FindNode(job.Target) ?? throw new EspalierError($"No spec at {job.Target}");
            give($"{n.Key}/spec.md", "THE PIECE: its spec");
            var live = new List<string>();
            foreach (var s in a.Nodes().Where(x => x.Key == n.Key || (x.ParentKey == n.Key && x.IsAlt)))
            {
                if (s.IsAlt) give($"{s.Key}/spec.md", "a different spec for the same piece");
                foreach (var v in s.Live())
                {
                    live.Add($"{s.Piece}/{v.Name}");
                    give($"{s.Key}/versions/{v.Name}/version.md", $"VERSION {s.Piece}/{v.Name}: what built it, what it assumed and what it ran");
                }
            }
            if (T.Get(n.L, "EVIDENCE") is { Length: > 0 } e && a.Has($"evidence/{e}/evidence.md")) give($"evidence/{e}/evidence.md", "the comparer's evidence: what was run and what came out");
            body("DECIDE WHAT IS DONE WITH THIS PIECE", $"{n.Piece} was built and compared three times or more, and the comparer sent no version forward. Until someone says what is done, it waits, and so does what is built on it.\n" +
                $"THE VERSIONS THAT CAN BE CHOSEN: {(live.Count > 0 ? string.Join(", ", live) : "none")}\n" +
                (SentAgain(n.L) ? "YOU HAD IT BUILT AGAIN ONCE ALREADY, and still no version went forward. If you say so again, it is put to the owner.\n" : "") +
                string.Concat(T.All(n.L, Said).Select(x => $"YOU SAID BEFORE: {x}\n")) +
                $"WHY YOU DECIDE IT: {For(a, n) ?? "you were asked to"}{setting}");
            return;
        }
        var i = new Issue(a, job.Target);
        if (i.L.Count == 0) throw new EspalierError($"No issue {job.Target}.");
        body($"issues/{i.Id}.md", T.ReadText(i.File));
        if (i.Evidence.Length > 0 && a.Has($"evidence/{i.Evidence}/evidence.md")) give($"evidence/{i.Evidence}/evidence.md", "the evidence: what was run and what came out");
        foreach (string piece in i.On)
            if (a.FindNode(piece) is { } on) give($"{on.Key}/spec.md", $"the spec of {on.Piece}, which the issue names");
        if (i.Aim.Length > 0 && a.FrameSentences().FirstOrDefault(x => x.Number.ToString() == i.Aim) is { } aim)
            body("IT IS AN AIM THAT WAS MISSED, NOT A BROKEN PROMISE", $"The aim: {aim.Text}\nWhat was kept to do when it cannot be met:\n" +
                string.Join("\n", a.OptionsFor(aim).Select((o, k) => $"{k + 1}. {o}").DefaultIfEmpty("Nothing.")));
        if (RuleOf(a, i) is { L.Count: > 0 } p)
            body("the rule triage would change", $"{p.Id}: {p.About}\nRULE NOW: {p.RuleNow}\n" +
                (OwnersRule(p) ? "The owner gave this rule, so you may not change it." : "The owner did not give this rule, so you may change it."));
        if (i.WaitsOn.Length > 0 && a.Has($"requests/{i.WaitsOn}.md")) give($"requests/{i.WaitsOn}.md", "the request to the platform it waits on");
        body("DECIDE THIS ISSUE", (Fixed(i.L) ? "YOU HAD IT FIXED ONCE ALREADY, and it is still so. If you say fix again, it is put to the owner.\n" : "") +
            (i.ByOwner ? "The owner found it, so it is not yours to drop.\n" : "") +
            $"WHY YOU DECIDE IT: {For(a, i) ?? "you were asked to"}{setting}");
    }

    static bool SentAgain(List<string> l) => T.All(l, Said).Any(x => x.StartsWith("build again"));
    static bool Fixed(List<string> l) => T.All(l, Said).Any(x => x.StartsWith("fix"));
    /// <summary>The point whose rule triage said is wrong, or null where it named none.</summary>
    static Point? RuleOf(App a, Issue i) => Regex.Match(T.Get(i.L, "NEW RULE") ?? "", @"^P\d{4}") is { Success: true } m ? new Point(a, m.Value) : null;

    // ---------- what is done with its reply ----------

    static string Plain(string x) => T.OneLine(x).Replace('|', '/');
    static string Sure(string x) => x.Trim().Split(' ', ',', '.')[0].ToLowerInvariant() is var s && s is "high" or "medium" or "low" ? s : "not said";

    /// <summary>Takes the stand-in's reply. The caller holds the application's lock.</summary>
    public static string Took(App a, Job job, string rest, string callDir)
    {
        string One(string label) => T.OneLine(T.Label(rest, label));
        string by = $"{Flow.StandInName} ({job.Model})";
        string from = One("FROM") is { Length: > 0 } f ? f : "not said", why = One("WHY"), sure = Sure(One("SURE"));
        string Line(string what) => $"{what} | {Plain(why)} | {Plain(from)} | {sure} | {by}, {DateTime.Now:yyyy-MM-dd}";
        if (job.Target == "app") return TookLook(a, rest, callDir, by);

        if (job.Target.StartsWith("tree", StringComparison.Ordinal))
        {
            string choose = One("CHOOSE").Trim('`', '.', ' ');
            if (choose.Length == 0) return "unusable: no CHOOSE line";
            if (a.FindNode(job.Target) is not { } n || !RanOut(n)) return "ok (set aside: the piece no longer waits for someone to say what is done)";
            string Left(string because) { n.Set(Put, because); return $"ok (put to the owner: {because})"; }
            if (choose.StartsWith("BUILD AGAIN", StringComparison.OrdinalIgnoreCase))
            {
                if (SentAgain(n.L)) return Left("the stand-in had it built again once, and would again");
                string tell = One("TO FIX");
                if (tell.Length > 0) T.Set(n.L, BuildAgain, tell);
                T.Add(n.L, Said, Line("build again"));
                Clear(n.L);
                Flow.SetAside(a, n, T.Get(n.L, "EVIDENCE") ?? "");
                return "ok (the stand-in had it built again)";
            }
            var live = a.Nodes().Where(s => s.Key == n.Key || (s.ParentKey == n.Key && s.IsAlt)).SelectMany(s => s.Live().Select(v => $"{s.Piece}/{v.Name}")).ToList();
            string named = choose.Split(' ')[0];
            if ((live.FirstOrDefault(x => x == named) ?? live.FirstOrDefault(x => x == $"{n.Piece}/{named}")) is not { } version)
                return $"unusable: CHOOSE names no version that could be chosen ({choose})";
            Flow.ChooseByHand(a, n.Piece, version, by);
            n = a.FindNode(job.Target)!;
            T.Add(n.L, Said, Line($"choose {version}"));
            n.Save();
            return $"ok (the stand-in chose {version}, sure: {sure})";
        }

        string what = One("DECIDE").Trim('`', ' ').Split(' ', ',', '.', ':')[0].ToLowerInvariant();
        if (what is not ("fix" or "later" or "drop" or "rule")) return "unusable: no DECIDE line that says fix, later, drop or rule";
        var issue = new Issue(a, job.Target);
        if (issue.State != "asked") return "ok (set aside: the issue no longer waits for someone to decide it)";
        string ToOwner(string because) { issue.Set(Put, because); return $"ok (put to the owner: {because})"; }
        if (what == "fix" && Fixed(issue.L)) return ToOwner("the stand-in had it fixed once, it is still so, and it would have it fixed again");
        if (what == "drop" && issue.ByOwner) return ToOwner($"the stand-in sees no issue in it, and you raised it. {why}".Trim());
        if (what == "rule")
        {
            var p = RuleOf(a, issue);
            string wording = Regex.Replace(One("NEW RULE") is { Length: > 0 } w ? w : T.Get(issue.L, "NEW RULE") ?? "", @"^\W*P\d{4}\W+", "").Trim();
            if (p == null || p.L.Count == 0 || p.Dropped || wording.Length == 0) return ToOwner("the stand-in would change a rule, and no rule in force was named");
            if (OwnersRule(p)) return ToOwner($"the stand-in would change {p.Id}, and that rule is yours");
            Answered(p, by, wording, from, sure, why);
            T.Add(issue.L, Said, Line($"rule {p.Id}"));
            T.Set(issue.L, "BECAUSE", $"the rule is changed instead, {p.Id}: {wording}. {why}".Trim());
            Clear(issue.L);
            issue.Set("STATE", "dropped");
            return $"ok (the stand-in changed the rule of {p.Id}, which is read back)";
        }
        if (what == "fix" && One("TO FIX") is { Length: > 0 } toFix) T.Set(issue.L, "TO FIX", toFix);
        T.Add(issue.L, Said, Line(what));
        issue.Save();
        return $"ok ({Owner.DecideIssueHere(a, issue.Id, what, "", by)} Sure: {sure})";
    }

    /// <summary>The stand-in answers a point that has a rule already. It is read back and pushed back on like any answer.</summary>
    static void Answered(Point p, string by, string answer, string from, string sure, string why)
    {
        foreach (var old in p.Answers.Where(x => x.Status == "new")) old.Put("STATUS", $"superseded by {p.Answers.Count + 1}");
        var ans = p.NewAnswer(by, answer, "new");
        ans.Put("FROM", from);
        ans.Put("SURE", sure);
        if (why.Length > 0) ans.Put("WHY", why);
        p.SaveAnswers();
        Owner.Undecide(p);
        T.Remove(p.L, Put);
        p.Set("STATE", "open");
    }

    /// <summary>
    /// The look over what was decided. One it names is overturned only where its FROM line cites something that is on
    /// the owner's record. Whatever it was shown and did not overturn is not shown again.
    /// </summary>
    static string TookLook(App a, string rest, string callDir, string by)
    {
        var blocks = new List<(string Id, Dictionary<string, string> Said)>();
        bool any = false;
        foreach (var (label, value) in T.Labels(rest))
        {
            if (label == "OVERTURN")
            {
                any = true;
                blocks.Add((Regex.Match(value, @"\b[PF]\d{4}\b").Value, new Dictionary<string, string>()));
            }
            else if (blocks.Count > 0) blocks[^1].Said.TryAdd(label, T.OneLine(value));
        }
        if (!any) return "unusable: no OVERTURN line";
        var shown = T.Read(Path.Combine(callDir, ShownFile)).Select(x => x.Trim().Split(' ')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        var now = Unlooked(a).ToDictionary(x => x.Id, x => x.Mark);
        var record = RecordIds(a);
        var overturned = new List<string>();
        var left = new List<string>();
        foreach (var (id, said) in blocks.Where(b => b.Id.Length > 0))
        {
            // Only one it was shown, and that is still as it was shown.
            if (!shown.TryGetValue(id, out var mark) || now.GetValueOrDefault(id) != mark || overturned.Contains(id)) continue;
            string answer = said.GetValueOrDefault("ANSWER") ?? "", from = said.GetValueOrDefault("FROM") ?? "", why = said.GetValueOrDefault("WHY") ?? "";
            if (answer.Length == 0 || !Regex.Matches(from, @"\b[PIF]\d{4}\b").Any(m => record.Contains(m.Value))) { left.Add(id); continue; }
            string sure = Sure(said.GetValueOrDefault("SURE") ?? "");
            if (id[0] == 'P') Answered(new Point(a, id), by, answer, from, sure, why);
            else
            {
                var file = a.Rel($"flags/{id}.md");
                var l = T.Read(file);
                T.Add(l, Said, $"overturned: {Plain(answer)} | {Plain(why)} | {Plain(from)} | {sure} | {by}, {DateTime.Now:yyyy-MM-dd}");
                T.Write(file, l);
                Owner.DecideHere(a, true, id, "overturned", by, $"{answer} ({from})");
            }
            overturned.Add(id);
        }
        foreach (var (id, mark) in shown.Where(x => !overturned.Contains(x.Key) && now.GetValueOrDefault(x.Key) == x.Value))
        {
            var file = a.Rel(id[0] == 'P' ? $"points/{id}/point.md" : $"flags/{id}.md");
            if (id[0] == 'P') new Point(a, id).Set(Looked, $"{mark} {T.Now()}");
            else { var l = T.Read(file); T.Set(l, Looked, T.Now()); T.Write(file, l); }
        }
        return $"ok ({shown.Count} looked over, " + (overturned.Count > 0 ? $"overturned: {string.Join(", ", overturned)}" : "none overturned") +
               (left.Count > 0 ? $"; left as they were, since nothing on the owner's record was named: {string.Join(", ", left)}" : "") + ")";
    }

    // ---------- the board ----------

    /// <summary>What the stand-in is deciding now, besides points.</summary>
    public static List<string> Deciding(App a) =>
        a.Issues().Select(i => (i, why: For(a, i))).Where(x => x.why != null).Select(x => $"{x.i.Id}: {x.i.About} (the stand-in decides it: {x.why})")
            .Concat(a.Nodes().Select(n => (n, why: For(a, n))).Where(x => x.why != null).Select(x => $"{x.n.Piece}: no version went forward (the stand-in says what is done: {x.why})")).ToList();

    /// <summary>What the stand-in decided and the owner has not decided since, besides points: the ones it was unsure of first.</summary>
    public static List<string> Decided(App a)
    {
        var l = new List<(bool Unsure, string Text)>();
        void Add(string what, List<string> lines, string undo)
        {
            if (T.All(lines, Said).LastOrDefault() is not { } said) return;
            var s = said.Split('|').Select(x => x.Trim()).ToArray();
            if (s.Length < 5) return;
            l.Add((s[3] == "low", $"{what}\n    - Decided: {s[0]}. {s[1]}\n    - From: {s[2]}. Sure: {s[3]}. By the {s[4]}\n    - To decide otherwise: {undo}"));
        }
        foreach (var i in a.Issues().Where(i => i.State != "merged" && T.Get(i.L, Put) == null)) Add($"{i.Id}: {i.About} It is now `{i.State}`.", i.L, $"`espalier issue {i.Id} fix`, `later` or `drop`");
        foreach (var n in a.Nodes().Where(n => !n.IsAlt && T.Get(n.L, Put) == null)) Add($"{n.Piece}: no version went forward", n.L, $"`espalier choose {n.Piece} <version>`");
        foreach (var f in a.Items("flags", "F").Where(f => T.Get(f.L, "STATE") == "overturned")) Add($"{f.Id}: a builder's guess: {T.Get(f.L, "ASSUMED")}", f.L, $"`espalier flag {f.Id} confirmed`");
        return l.OrderByDescending(x => x.Unsure).Select(x => x.Text).ToList();
    }

    /// <summary>The part of the owner's record that is not answers to points: issues, guesses and versions the owner decided.</summary>
    public static void Record(App a, StringBuilder sb, ISet<string>? ids)
    {
        void Had(List<string> l) { foreach (string s in T.All(l, HadSaid)) sb.Append($"  THE STAND-IN HAD SAID: {s}\n"); }
        foreach (var i in a.Issues())
            if (T.Get(i.L, OwnerDecided) is { } decided)
            {
                ids?.Add(i.Id);
                sb.Append($"{i.Id}, an issue: {i.About}\n");
                Had(i.L);
                sb.Append($"  THE OWNER DECIDED: {decided}{string.Concat(T.All(i.L, "OWNER SAID").Select(x => $" / {x}"))}\n");
            }
        foreach (var f in a.Items("flags", "F"))
            if (T.Get(f.L, "STATE") is "confirmed" or "overturned" && T.Get(f.L, Said) == null)
            {
                ids?.Add(f.Id);
                sb.Append($"{f.Id}, a builder's guess: {T.Get(f.L, "ASSUMED")}\n");
                Had(f.L);
                sb.Append($"  THE OWNER {T.Get(f.L, "STATE")!.ToUpperInvariant()} IT\n");
            }
        foreach (var n in a.Nodes().Where(n => T.Get(n.L, HadSaid) != null && T.Get(n.L, "CHOSEN BY") is { } by && !IsStandIn(by)))
        {
            sb.Append($"{n.Piece}, a piece where no version went forward\n");
            Had(n.L);
            sb.Append($"  THE OWNER CHOSE: {n.Chosen}\n");
        }
    }
}
