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
        return text;
    }

    // Which points are shown where. The answering page uses the same lists, so the two agree.

    /// <summary>Waiting on a person: asked, or answered and sent back.</summary>
    public static List<Point> Asking(List<Point> points) =>
        points.Where(p => p.State == "open" && p.Route == "ask" && p.Last?.Status is not ("new" or "read back")).ToList();

    /// <summary>Raised with a question of its own, which can be answered before any brief is written.</summary>
    public static List<Point> Early(List<Point> points) =>
        points.Where(p => p.State == "open" && p.Route == "" && p.Last == null && (p.Text().Count > 0 || p.RaisedByRole == "collision")).ToList();

    public static List<Point> ReadBack(List<Point> points) => points.Where(p => p.State == "open" && p.Last?.Status == "read back").ToList();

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
            if (verdict == "ACCEPT") { accepted.Add(model); continue; }
            if (followUp.Length > 0) lines.Add($"{model} {(verdict == "OBJECT" ? "objects" : "asks")}: {followUp}");
            if (verdict is "NOTICE" or "OBJECT" && changes.Length > 0) lines.Add($"{model} notes what changes: {changes}");
            if (followUp.Length == 0 && changes.Length == 0) lines.Add($"{model}: {(verdict == "OBJECT" && toReadBack ? "objects to the read-back" : verdict.ToLowerInvariant())}");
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

    /// <summary>What changes if the answer stands, as each model noted it, and who accepted the answer as read.</summary>
    public static (List<(string Model, string Text)> Changes, List<string> Accepted) Notes(Answer ans) =>
        (Parsed(ans).Where(x => x.Verdict != "ACCEPT" && x.Changes.Length > 0).Select(x => (x.Model, x.Changes)).ToList(),
         Parsed(ans).Where(x => x.Verdict == "ACCEPT").Select(x => x.Model).ToList());

    /// <summary>
    /// Where a point stands for the person it is for: "asked" (something was put to them about their
    /// answer), "confirm" (read back, with nothing put to them), "question" (not answered yet),
    /// "reading" (their answer is being read back), "preparing" (no question is ready), "decided"
    /// (a detail, decided and not asked), "settled", or "dropped".
    /// </summary>
    public static string Stage(Point p)
    {
        if (p.Dropped) return p.Aside ? "aside" : "dropped";
        if (p.State != "open") return "settled";
        if (p.Decided) return "decided";
        var last = p.Last;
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
        L("The commands below are run from this application's folder, as `.espalier\\espalier <command>`.");

        var interrupts = points.Where(p => p.Interrupt && p.State == "open").ToList();
        if (interrupts.Count > 0)
        {
            H("Interrupts: what a system offers must change");
            foreach (var p in interrupts) L($"- **{p.Id}**: {p.About}");
        }

        var root = nodes.FirstOrDefault(n => n.Key == "tree");
        var held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
        if (root is { State: "chosen", Chosen: { } chosen })
        {
            H("The application is assembled");
            L($"Built as `{chosen}`, in `{root.CodeDir(chosen.Split('/')[^1])}`. Held guesses to look at with it: {held.Count}.");
        }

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

        var pending = points.Where(p => p.State == "open" && (p.Route == "" || p.Route == "settle" || p.Last?.Status == "new") && !early.Contains(p)).ToList();
        if (pending.Count > 0)
        {
            H("Points being prepared");
            foreach (var p in pending)
                L($"- {p.Id}: {p.About} ({(p.Last?.Status == "new" ? "your answer is being read back" : p.Route == "settle" ? "the briefs agree; a third model is pushing back" : "briefs are being written")})");
        }

        var decided = points.Where(p => p.Decided).ToList();
        if (decided.Count > 0)
        {
            H("Decided for you");
            L("These were not asked. Each is built on as below. To overturn one: `espalier answer <point> \"<your answer>\"`");
            L();
            foreach (var p in decided)
            {
                L($"- {p.Id}: {p.About}");
                L($"    - Built on: {p.RuleNow}");
                if (T.Get(p.L, "DECIDED") is { Length: > 0 } why) L($"    - Decided when the questions were looked over: {why}");
            }
        }

        var settled = points.Where(p => p.State == "answered").ToList();
        if (settled.Count > 0)
        {
            H("Settled");
            foreach (var p in settled)
            {
                var ans = p.Answers.LastOrDefault(x => x.Status == "current");
                string by = ans == null ? "" : ans.ByMethod ? $"without you, by {ans.By}; pushback: {string.Join("; ", ans.Pushbacks)}"
                    : ans.Deferred ? $"as proposed, because {ans.By} left the choice open" : $"by {ans.By}";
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

        var requests = a.Items("requests", "R");
        if (requests.Count > 0)
        {
            H($"Requests to the platform, for {Who(a, "platform-maintainer")}");
            // A request about documents says, place by place, which side is believed wrong.
            static int[] Believed(List<string> l)
            {
                var n = new int[3];
                foreach (var line in l.Where(x => x.TrimStart().StartsWith('-')))
                {
                    var m = Regex.Match(line, @"Wrong:\s*(document|source|cannot tell)", RegexOptions.IgnoreCase);
                    if (m.Success) n[m.Groups[1].Value.ToLowerInvariant() switch { "document" => 0, "source" => 1, _ => 2 }]++;
                }
                return n;
            }
            var aboutDocs = requests.Where(r => (T.Get(r.L, "KIND") ?? "").Trim().StartsWith("doc", StringComparison.OrdinalIgnoreCase)).ToList();
            if (aboutDocs.Count > 1)
            {
                var all = aboutDocs.Select(r => Believed(r.L)).ToList();
                L($"{aboutDocs.Count} requests are about documents that disagree with the source. Believed wrong: the document in {all.Sum(x => x[0])} places, " +
                  $"the source in {all.Sum(x => x[1])}, and in {all.Sum(x => x[2])} it could not be told.");
                L();
            }
            if (requests.Any(r => T.Get(r.L, "STATE") is "open" or "sent"))
            {
                L("When one is decided: `espalier request <request> merged` or `declined`.");
                L();
            }
            foreach (var r in requests)
            {
                string believed = "";
                if (aboutDocs.Any(d => d.Id == r.Id) && Believed(r.L) is var b && b.Sum() > 0)
                    believed = $" (believed wrong: document {b[0]}, source {b[1]}, cannot tell {b[2]})";
                L($"- {r.Id} [{T.Get(r.L, "STATE")}] {T.Get(r.L, "KIND")}: {T.Get(r.L, "WHAT")}{believed}");
                if (T.Get(r.L, "SOURCE WRONG") is { Length: > 0 } sw) L($"    - The source, not the document, is wrong here: {sw}");
                if (T.Get(r.L, "WAITING") is { Length: > 0 } w && w.Trim().ToUpperInvariant() != "NONE" && T.Get(r.L, "STATE") is "open" or "sent") L($"    - Waiting on it: {w}");
                if (T.Get(r.L, "CHANGE") is { Length: > 0 } c) L($"    - Change: {c}");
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
        var waiting = ready.Where(j => running.All(r => r.Key != j.Key)).ToList();
        if (waiting.Count > 0)
        {
            H("Ready to run");
            foreach (var j in waiting) L($"- {j}");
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
