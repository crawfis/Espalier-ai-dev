using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>board.md: what is waiting on whom. Written from the state files and never edited by hand.</summary>
static class Board
{
    public static string Write(App a, List<Job> ready, IEnumerable<Job> running, List<string> notes)
    {
        var text = Build(a, ready, running.ToList(), notes);
        T.WriteText(a.Rel("board.md"), text);
        Requests.Write(a);
        return text;
    }

    // Which points are shown where. The answering page uses the same lists, so the two agree.

    /// <summary>
    /// Waiting on a person: asked, or answered and sent back. What the stand-in answers, or has answered, is not:
    /// what it answered and was put to the person all the same is listed apart.
    /// </summary>
    public static List<Point> Asking(List<Point> points) =>
        points.Where(p => p.State == "open" && p.Route == "ask" && p.Last?.Status is not ("new" or "read back") && p.Last is not { InPlace: true }
                          && Flow.ForStandIn(p.App, p) == null && !Design.Answers(p.App, p)).ToList();

    /// <summary>The stand-in is answering it, or its answer is being read back or replied about: nothing waits on the person.</summary>
    public static List<Point> StandingIn(List<Point> points) =>
        points.Where(p => p.State == "open" && Stage(p) == "standing in").ToList();

    /// <summary>Raised with a question of its own, which can be answered before any brief is written.</summary>
    public static List<Point> Early(List<Point> points) =>
        points.Where(p => p.State == "open" && p.Route == "" && p.Last == null && (p.Text().Count > 0 || p.RaisedByRole == "collision")).ToList();

    public static List<Point> ReadBack(List<Point> points) => points.Where(p => p.State == "open" && p.Last is { Status: "read back", InPlace: false }).ToList();

    /// <summary>The question as a person is shown it: what each question writer wrote for them, or the point's own text.</summary>
    public static List<string> Question(Point p)
    {
        var lines = new List<string>();
        foreach (var b in p.Briefs())
        {
            var block = T.Label(b.Text, "FOR");
            if (string.IsNullOrWhiteSpace(block)) continue;
            if (lines.Count > 0) lines.Add("");
            lines.Add($"From {b.Writer}:");
            lines.Add("");
            lines.AddRange(block.Split('\n'));
        }
        return lines.Count > 0 ? lines : p.Text();
    }

    /// <summary>Each pushback line of an answer, taken apart: who, the verdict, what an objection is against, what changes, what was asked and its choices.</summary>
    static IEnumerable<(string Model, string Verdict, bool ToReadBack, string Changes, string FollowUp, string Choices)> Parsed(Answer ans)
    {
        foreach (var pb in ans.Pushbacks)
        {
            var m = Regex.Match(pb, @"^(\S+)\s+(\w+)(.*)$");
            string tail = m.Groups[3].Value;
            string Part(string name) => Regex.Match(tail, @"\|\s*" + name + @":\s*([^|]*)").Groups[1].Value.Trim();
            yield return (m.Groups[1].Value, m.Groups[2].Value, Part("objects to").StartsWith("read", StringComparison.OrdinalIgnoreCase), Part("changes"), Part("follow-up"), Part("choices"));
        }
    }

    /// <summary>What the pushback models said about an answer, one line each, with who accepted it last.</summary>
    public static List<string> Pushes(Answer ans)
    {
        var lines = new List<string>();
        var accepted = new List<string>();
        foreach (var (model, verdict, toReadBack, changes, followUp, _) in Parsed(ans))
        {
            // A change a model names is given whatever its verdict: one that accepts the answer and names a change has still named it.
            if (verdict == "ACCEPT") accepted.Add(model);
            else if (followUp.Length > 0) lines.Add($"{model} {(verdict == "OBJECT" ? "objects" : "asks")}: {followUp}");
            if (changes.Length > 0) lines.Add($"{model} notes what changes: {changes}");
            else if (verdict != "ACCEPT" && followUp.Length == 0) lines.Add($"{model}: {(verdict == "OBJECT" && toReadBack ? "objects to the read-back" : verdict.ToLowerInvariant())}");
        }
        if (accepted.Count > 0) lines.Add($"Accepted as read by {string.Join(", ", accepted)}");
        return lines;
    }

    /// <summary>
    /// Something a pushback model put to the person about an answer: a question, with its lettered
    /// choices where the model gave any, or an objection to what they answered. Reasons is what the
    /// model wrote before its labeled lines, which for an objection says what is wrong.
    /// </summary>
    public record Asked(string Model, bool Objects, string Text, string Reasons, List<(string Letter, string Text)> Choices);

    /// <summary>What a pushback model wrote before its labeled lines.</summary>
    public static string Reasons(Point p, Answer ans, string model)
    {
        string file = Path.Combine(p.Dir, $"pushback-a{ans.N}-{model}.md");
        return !File.Exists(file) ? "" : string.Join("\n", T.Read(file).TakeWhile(l => !Regex.IsMatch(l, @"^\s*(```|RULE AS READ:|VERDICT:)"))).Trim();
    }

    static List<(string Letter, string Text)> Lettered(string choices) =>
        Regex.Matches(choices, @"\(([a-h])\)\s+(.*?)(?=\s+\([a-h]\)\s|\s*$)", RegexOptions.Singleline)
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value.Trim())).Where(c => c.Item2.Length > 0).ToList();

    /// <summary>
    /// True when something is put to the person about the answer: a model asked a question, or
    /// objected to what they answered. A person is asked once: an answer that carries their replies
    /// puts nothing more to them. An objection to the read-back is between the models.
    /// </summary>
    public static bool HasAsks(Answer ans) => !ans.Replied && Parsed(ans).Any(x => x.Verdict == "OBJECT" ? !x.ToReadBack : x.FollowUp.Length > 0);

    public static List<Asked> Asks(Point p, Answer ans)
    {
        var asks = new List<Asked>();
        if (ans.Replied) return asks;
        foreach (var (model, verdict, toReadBack, _, followUp, choices) in Parsed(ans))
        {
            bool objects = verdict == "OBJECT";
            if (objects ? toReadBack : followUp.Length == 0) continue;
            asks.Add(new Asked(model, objects, followUp, Reasons(p, ans, model), Lettered(choices)));
        }
        return asks;
    }

    /// <summary>
    /// What the models still doubt and the person is not asked: an objection to the read-back that
    /// stands after it was written again, and anything asked or objected once the person has replied.
    /// It is listed beside the rule, and the rule is built on.
    /// </summary>
    public static List<(string Model, string Text)> Doubts(Point p, Answer ans)
    {
        var doubts = new List<(string, string)>();
        foreach (var (model, verdict, toReadBack, _, followUp, _) in Parsed(ans))
        {
            bool objects = verdict == "OBJECT";
            if (!(ans.Replied ? objects || followUp.Length > 0 : objects && toReadBack)) continue;
            string reasons = objects ? T.OneLine(Reasons(p, ans, model)) : "";
            doubts.Add((model, objects ? (reasons.Length > 0 ? reasons : followUp.Length > 0 ? followUp : "objects, without saying why") : followUp));
        }
        return doubts;
    }

    /// <summary>What changes if the answer stands, as each model noted it whatever its verdict, and who accepted the answer as read.</summary>
    public static (List<(string Model, string Text)> Changes, List<string> Accepted) Notes(Answer ans) =>
        (Parsed(ans).Where(x => x.Changes.Length > 0).Select(x => (x.Model, x.Changes)).ToList(),
         Parsed(ans).Where(x => x.Verdict == "ACCEPT").Select(x => x.Model).ToList());

    /// <summary>
    /// Where a point stands for the person it is for: "asked" (something was put to them about their
    /// answer), "confirm" (read back, with nothing put to them), "question" (not answered yet),
    /// "reading" (their answer is being read back), "preparing" (no question is ready), "decided"
    /// (a detail, decided and not asked, or answered by the stand-in), "standing in" (the stand-in's
    /// answer is being read back, or it is about to answer), "settled", or "dropped".
    /// </summary>
    public static string Stage(Point p) =>
        StageBefore(p) is "question" && p.Last is not { InPlace: true } && (Flow.ForStandIn(p.App, p) != null || Design.Answers(p.App, p)) ? "standing in" : StageBefore(p);

    /// <summary>The stage, before asking whether the stand-in answers the point in the person's place.</summary>
    public static string StageBefore(Point p)
    {
        if (p.Dropped) return p.Aside ? "aside" : "dropped";
        if (p.State != "open") return "settled";
        if (p.Decided) return "decided";
        var last = p.Last;
        // Answered by the stand-in: decided for the person once read back. Where it was put to them all the same,
        // it is a question for them, and the stand-in's answer is what is built on until they answer.
        if (last is { InPlace: true })
            return p.PutToOwner.Length > 0 ? "question" : last.Status is "read back" or "current" ? "decided" : "standing in";
        // While the read-back is being written again there is nothing to show yet.
        bool again = last is { Status: "new" } && last.NeedsReread;
        if (last is { ByMethod: false, Status: "new" or "read back" or "sent back" } && last.Get("RULE AS READ").Length > 0 && !again && HasAsks(last)) return "asked";
        if (last?.Status == "read back") return "confirm";
        if (last?.Status == "new") return "reading";
        if (p.Route == "ask" || (p.Route == "" && last == null && (p.Text().Count > 0 || p.RaisedByRole == "collision"))) return "question";
        return "preparing";
    }

    static string Build(App a, List<Job> ready, List<Job> running, List<string> notes)
    {
        var sb = new StringBuilder();
        void H(string title) => sb.Append($"\n## {title}\n\n");
        void L(string line = "") => sb.Append(line).Append('\n');
        var points = a.Points();
        var nodes = a.Nodes();

        L($"# {a.Name}: board");
        L();
        L($"Written {T.Now()} from the state files. Do not edit; it is written again after every call.");
        if (Persistent.Status(a) is { } going) L(going);
        L("The commands below are run from this application's folder, as `.espalier\\espalier <command>`.");

        // One that was decided as a detail is listed with the rest of what was decided, and is not put before what waits.
        var interrupts = points.Where(p => p.Interrupt && p.State == "open" && !p.Decided).ToList();
        if (interrupts.Count > 0)
        {
            H("Interrupts: what a system offers must change");
            foreach (var p in interrupts) L($"- **{p.Id}**: {p.About}");
        }

        var root = nodes.FirstOrDefault(n => n.Key == "tree");
        var held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
        var issues = a.Issues();
        var kept = Flow.LatestKept(a);
        if (kept is { } build && root != null)
        {
            H("A build to try");
            string name = build.Version.Split('/')[^1];
            bool accepted = T.Get(T.Read(root.VersionFile(name)), Flow.Accepted) != null;
            // The record begins with when: "2026-12-17T07:45:38-05:00 : why".
            var when = build.Why.Split(" : ", 2);
            string day = when[0].Length >= 16 && when.Length == 2 ? $"on {when[0][..10]} at {when[0][11..16]}: {when[1]}" : build.Why;
            L($"`{build.Version}`, in `{root.CodeOf(name)}`. {(accepted ? "Accepted" : "Kept")} {day.TrimEnd('.')}.");
            int forLater = issues.Count(i => i.State == "later");
            L($"Open against it: {forLater} {(forLater == 1 ? "issue" : "issues")} kept for later, and {held.Count} held {(held.Count == 1 ? "guess" : "guesses")}. The work goes on.");
            // What the pieces have that this build does not. A new one is made only when someone asks for it.
            int since = NewBuild.Since(a).Count;
            if (NewBuild.Asked(a) is { } asked) L($"A new build is asked for, by {asked.By}{(asked.At.Length >= 16 ? $" on {asked.At[..10]} at {asked.At[11..16]}" : "")}. It is made once the work in hand is done.");
            else if (NewBuild.Newer(a) is { } newer) L($"A later build, `{newer}`, is assembled and not kept yet.");
            else if (since > 0) L($"{since} {(since == 1 ? "piece has" : "pieces have")} been built again since, and this build does not hold {(since == 1 ? "it" : "them")}. A new build is made {(NewBuild.Setting(a) is { Kind: not "asked" } timing ? $"{timing.Says} (`{NewBuild.SettingLine}: {timing.Line}` in roles.md), or " : "")}when it is asked for: `espalier run --publish`, or **Make a new build** on the page.");
            if (!accepted) L($"When you have tried it: `espalier accept {name} \"<your words>\"`. What you find: `espalier issue \"<what you saw>\"`");
            // What was measured against an aim, and what was seen where a degree is left open. None of it is a fault.
            var record = T.Read(root.VersionFile(name));
            var said = a.FrameSentences();
            string Words(string number) => said.FirstOrDefault(s => s.Number.ToString() == number) is { } s ? $" ({(s.Text.Length > 100 ? s.Text[..100].TrimEnd() + " ..." : s.Text)})" : "";
            var measured = T.All(record, Flow.Measured).Select(m => m.Split(" | ")).Where(p => p.Length >= 3).Select(p => $"- Aim {p[0]}{Words(p[0])}: {p[1]}. {p[2]}")
                .Concat(T.All(record, Flow.Saw).Select(s => s.Split(" | ")).Where(p => p.Length >= 2).Select(p => $"- Left open, {p[0]}{Words(p[0])}: {p[1]}")).ToList();
            if (measured.Count > 0)
            {
                L();
                L("What was measured where the frame has an aim, and what was seen where it leaves a degree open. None of it is a fault:");
                L();
                foreach (string m in measured) L(m);
            }
        }
        if (root is { State: "chosen", Chosen: { } chosen })
        {
            H("The application is assembled");
            L($"Built as `{chosen}`, in `{root.CodeOf(chosen.Split('/')[^1])}`. Held guesses to look at with it: {held.Count}.");
            if (kept?.Version != chosen)
                L(issues.Any(i => i.State == "asked" && StandInWork.For(a, i) == null) ? "It is not kept: a serious issue below waits for you."
                    : issues.Any(i => i.State is "found" or "fix" or "asked") ? "It is not kept yet: what was found in it is to be weighed or fixed first."
                    : (T.Get(root.L, "EXAMINED") ?? "").StartsWith(chosen + " ") ? "It has been examined." : "It has not been examined yet.");
        }

        // ---- issues: what was found, weighed, and what is done with each ----
        string What(Issue i) => i.About.TrimEnd().TrimEnd('.') + ".";
        // What a call is running on now. Without one, a thing is only waiting for its turn, and it is not said to be worked on.
        var busy = running.Select(j => (j.Role, j.Target)).ToList();
        string Where(Issue i) => i.On.Count > 0 ? $" In {string.Join(", ", i.On)}." : "";
        string Seen(Issue i) => i.Evidence.Length > 0 ? $" Evidence: `evidence/{i.Evidence}/evidence.md`." : "";
        var waiting = issues.Where(i => i.State == "asked" && StandInWork.For(a, i) == null).OrderBy(i => i.Level).ThenBy(i => i.Id).ToList();
        if (waiting.Count > 0)
        {
            H($"Issues waiting on {Who(a, "owner")}");
            L("Each is serious, or could not be placed, and no good fix is known, or is an aim of yours that was missed. Nothing is built from one until you say.");
            L();
            var sentences = a.FrameSentences();
            foreach (var i in waiting)
            {
                L($"### {i.Id}: {i.About}");
                L();
                // An aim that was missed: what it says, what was kept to do when it cannot be met, and what triage would take.
                var aim = i.Aim.Length > 0 ? sentences.FirstOrDefault(x => x.Number.ToString() == i.Aim) : null;
                if (i.Aim.Length > 0)
                {
                    L($"- It is an aim that was missed, not a broken promise{(aim != null ? $". The aim: {aim.Text}" : "")}");
                    var options = aim != null ? a.OptionsFor(aim) : new List<string>();
                    for (int k = 0; k < options.Count; k++) L($"- Option {k + 1}, kept for when it cannot be met: {options[k]}");
                    if (T.Get(i.L, "OPTION") is { Length: > 0 } option) L($"- Triage would take: {option}");
                    foreach (string again in T.All(i.L, "ALSO SEEN")) L($"- Measured again: {again}");
                    if (aim is { Points.Count: > 0 }) L($"- To change the aim itself, or to say you do not care about it yet: `espalier answer {aim.Points[0]} \"<the aim as you want it>\"`");
                }
                if (i.Weight.Length > 0) L($"- Weighed as {i.Weight}.{Where(i)}{Seen(i)}");
                else if (Where(i).Length + Seen(i).Length > 0) L($"-{Where(i)}{Seen(i)}");
                if (T.Get(i.L, "BECAUSE") is { Length: > 0 } why) L($"- Why it waits: {why}");
                if (T.Get(i.L, "TO FIX") is { Length: > 0 } fix) L($"- A fix that was proposed: {fix}");
                if (i.Held) L($"- Nothing built can mend it until the platform meets {i.WaitsOn}, a request to the platform that is still {i.RequestState}.");
                if (T.Get(i.L, "NEW RULE") is { Length: > 0 } rule) L($"- Triage thinks the rule is wrong, not the code, and the rule is yours. To change it: `espalier answer {rule.Split(' ')[0]} \"<the rule as you want it>\"`. It proposes: {rule}");
                if (i.Rounds > 0) L($"- It was sent to be fixed {i.Rounds} {(i.Rounds == 1 ? "time" : "times")} and is still so.");
                L($"- `espalier issue {i.Id} fix \"<what to do>\"`, `espalier issue {i.Id} later`, or `espalier issue {i.Id} drop`");
                if (T.Get(i.L, StandInWork.Put) is { Length: > 0 } left) L($"- Put to you because {left}");
                L();
            }
        }
        // What someone who is not an owner wrote down. Their words are in the issue's own file, and not here.
        var reported = issues.Where(i => i.Reported).OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
        if (reported.Count > 0)
        {
            H($"Reported by others, for {Who(a, "owner")} to take up");
            L("Someone who is not an owner wrote each of these down, or a model in the designer seat did. They are for an owner alone: nothing waits on one, nothing is built from one, and no role decides one, until an owner has taken it up.");
            L();
            foreach (var i in reported)
                L($"- {i.Id}, by {(i.ByDesigner ? "the designer, " : "")}{i.Finder}. It is read on the page, under Decisions. To take it up: `espalier issue {i.Id} weigh`, `fix` or `later`. To drop it: `espalier issue {i.Id} drop`");
            L();
        }
        if (StandInWork.Deciding(a) is { Count: > 0 } deciding)
        {
            H("Being decided by the stand-in");
            foreach (string d in deciding) L("- " + d);
        }
        if (StandInWork.Decided(a) is { Count: > 0 } stood)
        {
            H("Issues, pieces and guesses the stand-in decided for you");
            foreach (string d in stood) L("- " + d);
        }
        var inHand = issues.Where(i => i.State is "found" or "fix").ToList();
        var later = issues.Where(i => i.State == "later").OrderBy(i => i.Level).ThenBy(i => i.Rank).ThenBy(i => i.Id).ToList();
        if (inHand.Count + later.Count > 0)
        {
            H("Issues");
            foreach (var i in inHand)
                L($"- {i.Id} ({(i.State == "found" ? Flow.WorkedOn(i, busy) ? "being weighed" : "to be weighed" : Flow.WaitsForPublish(a, i) ? $"built, and looked at again when the application is published, {i.Weight}" : $"{(Flow.WorkedOn(i, busy) ? "being fixed" : "to be fixed")}, {i.Weight}")}): {What(i)}{Where(i)}{Seen(i)}");
            if (later.Count > 0)
            {
                if (inHand.Count > 0) L();
                L("Kept for later, most serious first. Nothing is built on these. When nothing more pressing is left, a run takes them up, about ten at a time.");
                L("To have one fixed now: `espalier issue <issue> fix`. To drop one: `espalier issue <issue> drop`");
                L();
                foreach (var i in later)
                    L($"- {i.Id} ({i.Weight}): {What(i)}{Where(i)}{Seen(i)}" + (T.Get(i.L, "TO FIX") is { Length: > 0 } fix ? $" To fix: {fix}" : "") + (i.On.Count == 0 ? " It names no piece, so no run takes it up." : "")
                      + (i.Held ? $" It waits on {i.WaitsOn}, a request to the platform, so no run takes it up until that is decided." : ""));
            }
        }
        int closed = issues.Count(i => !i.Open && !i.Reported);
        if (closed > 0 && inHand.Count + later.Count + waiting.Count == 0) { H("Issues"); }
        if (closed > 0)
            L($"{(inHand.Count + later.Count > 0 ? "\n" : "")}{issues.Count(i => i.State == "gone")} fixed and seen to be gone, {issues.Count(i => i.State == "merged")} merged into another, {issues.Count(i => i.State == "dropped")} dropped. Each is a file in `issues/`.");

        // ---- the platform's catalog ----
        var pack = a.Pack();
        if (pack.Parts.Count > 0)
        {
            var unread = pack.Parts.Where(p => p.ReadAt.Length == 0).Select(p => p.Name).ToList();
            string at = a.PlatformAt();
            var behind = at.Length == 0 ? new List<string>() : pack.Parts.Where(p => p.ReadAt.Length > 0 && p.ReadAt != at).Select(p => p.Name).ToList();
            if (unread.Count > 0 || behind.Count > 0 || pack.Drafted != null)
            {
                H("The platform's catalog");
                L($"{pack.Parts.Count - unread.Count} of {pack.Parts.Count} parts of the platform have been read.");
                if (unread.Count > 0) L($"- Not read yet: {string.Join(", ", unread)}");
                if (behind.Count > 0) L($"- Changed in the platform since they were read: {string.Join(", ", behind)}");
                if (pack.Drafted is { } drafted) L($"- `{pack.PackFile}` holds a draft by {drafted}");
            }
        }

        // ---- questions, by who answers them ----
        var asking = Asking(points);
        foreach (var group in asking.GroupBy(p => Who(a, p.For)))
        {
            H($"Waiting on {group.Key}");
            foreach (var p in group)
            {
                L($"### {p.Id}: {p.About}");
                L();
                var kinds = T.All(p.L, "KIND");
                if (kinds.Select(k => k.Split(' ')[^1]).Distinct().Count() > 1)
                    L($"The two question writers disagree on what kind of point this is ({string.Join("; ", kinds)}), so it comes to you.");
                foreach (var line in Question(p)) L(line);
                L();
                if (p.Touches.Count > 0) L($"- It arises between your answers to {string.Join(", ", p.Touches)}. Those stay as they are until you answer this.");
                if (p.Last is { Status: "sent back" } back)
                {
                    L($"- Your answer \"{back.Get("AS TYPED")}\" was read as: {back.Get("RULE AS READ")}");
                    foreach (var r in back.Replies) L($"    - You replied ({r.To}): {r.Text}");
                    L("- It was sent back, and is not built on:");
                    foreach (var pb in Pushes(back)) L($"    - {pb}");
                }
                if (p.RuleNow.Length > 0) L($"- Being built on meanwhile: {p.RuleNow}");
                if (p.Last is { Status: "sent back" } && HasAsks(p.Last)) L($"- To reply to what was asked, keeping your answer: `espalier reply {p.Id} \"<your reply>\"`");
                L($"- To answer{(p.Last is { Status: "sent back" } ? " afresh" : "")}: `espalier answer {p.Id} \"<your answer>\"`");
                L();
            }
        }

        var readBack = ReadBack(points);
        if (readBack.Count > 0)
        {
            H("Read back: confirm or correct");
            foreach (var p in readBack)
            {
                var ans = p.Last!;
                L($"### {p.Id}: {p.About}");
                L();
                L($"- You typed: \"{ans.Get("AS TYPED")}\"");
                foreach (var r in ans.Replies) L($"    - You replied ({r.To}): {r.Text}");
                L($"- Read as: {ans.Get("RULE AS READ")}");
                L($"- Added to make it buildable: {ans.Get("ADDED")}");
                if (ans.Get("CONSEQUENCE").Length > 0) L($"- Least obvious consequence: {ans.Get("CONSEQUENCE")}");
                foreach (var pb in Pushes(ans)) L($"- {pb}");
                foreach (var d in Doubts(p, ans)) L($"- {d.Model} still doubts it, and you are not asked: {d.Text}");
                L($"- It is being built on now. If it is right: `espalier confirm {p.Id}`. To add to it or reply to what was asked: `espalier reply {p.Id} \"<your reply>\"`. To replace it, answer again.");
                L();
            }
        }

        // A point whose briefs are not in yet, but whose own text already puts the question:
        // it can be answered now, and the briefs add to it when they come.
        var early = Early(points);
        foreach (var group in early.GroupBy(p => Who(a, p.For)))
        {
            H($"Asked of {group.Key}, with fuller briefs still to come");
            foreach (var p in group)
            {
                L($"### {p.Id}: {p.About}");
                L();
                foreach (var line in p.Text()) L(line);
                L();
                if (p.Touches.Count > 0) L($"- It arises between your answers to {string.Join(", ", p.Touches)}. Those stay as they are until you answer this.");
                if (p.RuleNow.Length > 0) L($"- Being built on meanwhile: {p.RuleNow}");
                L($"- To answer now: `espalier answer {p.Id} \"<your answer>\"`");
                L();
            }
        }

        var standing = StandingIn(points);
        var pending = points.Where(p => p.State == "open" && (p.Route == "" || p.Route == "settle" || p.Last?.Status == "new") && !early.Contains(p) && !standing.Contains(p)).ToList();
        if (pending.Count + standing.Count > 0)
        {
            H("Points being prepared");
            string Being(Point p) => running.Any(j => j.Target == p.Id) ? "being" : "to be";
            foreach (var p in pending)
                L($"- {p.Id}: {p.About} ({(p.Last?.Status == "new" ? $"your answer is {Being(p)} read back" : p.Route == "settle" ? $"the briefs agree; a third model {(Being(p) == "being" ? "is pushing back" : "is to push back")}" : $"briefs are {Being(p)} written")})");
            foreach (var p in standing)
                L($"- {p.Id}: {p.About} ({(Flow.ForStandIn(a, p) is { } why ? $"the stand-in answers it: {why}" : Design.Answers(a, p) ? "a model in the designer seat answers it" : p.Last!.Status == "sent back" ? $"the {p.Last!.Role} replies to an objection to its answer" : $"the {p.Last!.Role}'s answer is {Being(p)} read back")})");
        }

        var decided = points.Where(p => Stage(p) == "decided").ToList();
        if (decided.Count > 0)
        {
            H("Decided for you");
            L("These were not asked. Each is built on as below. To overturn one: `espalier answer <point> \"<your answer>\"`. " +
              "To leave one the stand-in or the designer answered as it is: `espalier confirm <point>`");
            L();
            foreach (var p in decided)
            {
                L($"- {p.Id}: {p.About}");
                L($"    - Built on: {p.RuleNow}");
                if (T.Get(p.L, "DECIDED") is { Length: > 0 } why) L($"    - Decided when the questions were looked over: {why}");
                if (p.Last is { InPlace: true } si)
                    L($"    - Answered by the {si.By}, sure: {(si.Get("SURE") is { Length: > 0 } sure ? sure : "not said")}. From: {si.Get("FROM")}. {si.Get("WHY")}".TrimEnd());
            }
        }
        foreach (var put in points.Where(p => p.State == "open" && p.PutToOwner.Length > 0).GroupBy(p => p.Last?.Role ?? Flow.StandInName))
        {
            H($"Answered by the {put.Key}, and put to you");
            L($"The {put.Key}'s answer is built on until you give yours: `espalier answer <point> \"<your answer>\"`, or `espalier confirm <point>` to leave it.");
            L();
            foreach (var p in put) L($"- {p.Id}: {p.About}\n    - Built on: {p.RuleNow}\n    - Put to you because {p.PutToOwner}");
        }

        var settled = points.Where(p => p.State == "answered").ToList();
        if (settled.Count > 0)
        {
            H("Settled");
            foreach (var p in settled)
            {
                var ans = p.Answers.LastOrDefault(x => x.Status == "current");
                string by = ans == null ? "" : ans.ByMethod ? $"without you, by {ans.By}; pushback: {string.Join("; ", ans.Pushbacks)}"
                    : ans.Deferred ? $"as proposed, because {ans.By} left the choice open"
                    : ans.InPlace ? $"by the {ans.By}{(ans.Get("CONFIRMED") is { Length: > 0 } leftBy ? $", and left as it was by {(leftBy.Contains(' ') ? leftBy[..leftBy.LastIndexOf(' ')] : leftBy)}" : "")}" : $"by {ans.By}";
                L($"- {p.Id}: {p.About}");
                L($"    - Rule: {p.RuleNow}");
                L($"    - Settled {by}. To overturn it: `espalier answer {p.Id} \"<your answer>\"`");
            }
        }

        var aside = points.Where(p => p.Aside).ToList();
        if (aside.Count > 0)
        {
            H("Set aside");
            L("Answered or asked before the owner changed course, and not something the frame now rests on. They are kept, and none is a rule. To bring one back: `espalier restore <point>`");
            L();
            foreach (var p in aside) L($"- {p.Id}: {p.About}{(p.RuleNow.Length > 0 ? $" The rule it had: {p.RuleNow}" : "")}");
        }

        var gone = points.Where(p => p.Dropped && !p.Aside).ToList();
        if (gone.Count > 0)
        {
            H("Dropped");
            L("These no longer arise, since the owner said something about the whole application. Nothing is built on them. To bring one back: `espalier restore <point>`");
            L();
            foreach (var p in gone) L($"- {p.Id}: {p.About} ({T.Get(p.L, "DROPPED")})");
        }

        if (held.Count > 0)
        {
            H("Held guesses");
            foreach (var f in held)
                L($"- {f.Id} (by {T.Get(f.L, "BY")}): {T.Get(f.L, "ASSUMED")}. `espalier flag {f.Id} confirmed` or `overturned`");
        }

        var requests = Requests.All(a);
        if (requests.Count > 0)
        {
            H($"Requests to the platform, for {Who(a, "platform-maintainer")}");
            var open = requests.Where(r => r.Open).ToList();
            L(Requests.Summary(open));
            L();
            if (open.Count > 0)
            {
                // One line each here. The file beside the board is the one to hand over.
                L($"All of them in full are in `{Requests.FileName}`, beside this board: each item with its number, its files and its lines. " +
                  "That is the file to give to whoever works on the platform.");
                L();
                L("When one is decided: `espalier request <request> merged` or `declined`.");
                L();
            }
            foreach (var r in requests)
            {
                string believed = "";
                if (r.AboutDocuments && Requests.Count(r) is var b && b.Sum() > 0)
                    believed = $" (believed wrong: document {b[0]}, source {b[1]}, cannot tell {b[2]})";
                L($"- {r.Id} [{r.State}] {r.Kind}: {r.Get("WHAT")}{believed}");
                if (r.Get("WHERE") is { Length: > 0 } where) L($"    - Where: {where}");
                if (r.Get("SOURCE WRONG") is { Length: > 0 } sw) L($"    - The source, not the document, is wrong here: {sw}");
                if (r.Waited && r.Open) L($"    - Waiting on it: {r.Get("WAITING")}");
                if (r.Open && Requests.IssuesOn(a, r.Id) is { Count: > 0 } onIt) L($"    - Issues waiting on it: {string.Join("; ", onIt.Select(i => $"{i.Id} ({i.Weight}): {i.About}"))}");
                if (r.Get("CHANGE") is { Length: > 0 } c) L($"    - Change: {c}");
                if (r.Get(Repository.RequestOn) is { Length: > 0 } pull) L($"    - Pull request: {pull}");
            }
        }

        if (nodes.Count > 0)
        {
            H("Pieces");
            L("| piece | state | versions | chosen |");
            L("|---|---|---|---|");
            foreach (var n in nodes)
                L($"| {n.Piece}{(n.IsAlt ? " (a different spec)" : "")} | {n.State} | {string.Join(", ", n.Live().Select(v => $"{v.Name} by {T.Get(v.L, "BUILT BY")}"))} | {n.Chosen ?? ""} |");
        }

        if (running.Count > 0)
        {
            H("Running now");
            foreach (var j in running) L($"- {j}");
        }
        var toRun = ready.Where(j => running.All(r => r.Key != j.Key)).ToList();
        if (toRun.Count > 0)
        {
            H("Ready to run");
            foreach (var j in toRun) L($"- {j}");
        }
        if (notes.Count > 0)
        {
            H("Notes");
            foreach (var n in notes) L($"- {n}");
        }
        return sb.ToString();
    }

    static string Who(App a, string seat)
    {
        var people = a.PeopleFor(seat);
        return people.Count == 0 ? seat : $"{string.Join(", ", people)} ({seat})";
    }
}
