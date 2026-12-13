using System.Text;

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

        // ---- questions, by who answers them ----
        var asking = points.Where(p => p.State == "open" && p.Route == "ask" && p.Last?.Status != "new" && p.Last?.Status != "read back").ToList();
        foreach (var group in asking.GroupBy(p => Who(a, p.For)))
        {
            H($"Waiting on {group.Key}");
            foreach (var p in group)
            {
                L($"### {p.Id}: {p.About}");
                L();
                var briefs = p.Briefs();
                var kinds = T.All(p.L, "KIND");
                if (kinds.Select(k => k.Split(' ')[^1]).Distinct().Count() > 1)
                    L($"The two question writers disagree on what kind of point this is ({string.Join("; ", kinds)}), so it comes to you.");
                foreach (var b in briefs)
                {
                    var block = T.Label(b.Text, "FOR");
                    if (string.IsNullOrWhiteSpace(block)) continue;
                    L();
                    L($"From {b.Writer}:");
                    L();
                    L(block);
                }
                if (briefs.Count == 0) L("No brief could be written for this point.");
                L();
                foreach (var c in T.All(p.L, "COLLISION")) L($"- Collides with another answer: {c}");
                if (p.Last is { Status: "sent back" } back)
                {
                    L($"- Your answer \"{back.Get("AS TYPED")}\" was sent back:");
                    foreach (var pb in back.Pushbacks) L($"    - {pb}");
                }
                if (p.RuleNow.Length > 0) L($"- Being built on meanwhile: {p.RuleNow}");
                L($"- To answer: `espalier answer {p.Id} \"<your answer>\"`");
                L();
            }
        }

        var readBack = points.Where(p => p.State == "open" && p.Last?.Status == "read back").ToList();
        if (readBack.Count > 0)
        {
            H("Read back: confirm or correct");
            foreach (var p in readBack)
            {
                var ans = p.Last!;
                L($"### {p.Id}: {p.About}");
                L();
                L($"- You typed: \"{ans.Get("AS TYPED")}\"");
                L($"- Read as: {ans.Get("RULE AS READ")}");
                L($"- Added to make it buildable: {ans.Get("ADDED")}");
                if (ans.Get("CONSEQUENCE").Length > 0) L($"- Least obvious consequence: {ans.Get("CONSEQUENCE")}");
                foreach (var pb in ans.Pushbacks) L($"- Pushback: {pb}");
                foreach (var c in T.All(p.L, "COLLISION")) L($"- Collides with another answer: {c}");
                L($"- It is being built on now. If it is right: `espalier confirm {p.Id}`. If not, answer again.");
                L();
            }
        }

        var pending = points.Where(p => p.State == "open" && (p.Route == "" || p.Route == "settle" || p.Last?.Status == "new")).ToList();
        if (pending.Count > 0)
        {
            H("Points being prepared");
            foreach (var p in pending)
                L($"- {p.Id}: {p.About} ({(p.Last?.Status == "new" ? "your answer is being read back" : p.Route == "settle" ? "the briefs agree; a third model is pushing back" : "briefs are being written")})");
        }

        var settled = points.Where(p => p.State == "answered").ToList();
        if (settled.Count > 0)
        {
            H("Settled");
            foreach (var p in settled)
            {
                var ans = p.Answers.LastOrDefault(x => x.Status == "current");
                string by = ans == null ? "" : ans.ByMethod ? $"without you, by {ans.By}; pushback: {string.Join("; ", ans.Pushbacks)}" : $"by {ans.By}";
                L($"- {p.Id}: {p.About}");
                L($"    - Rule: {p.RuleNow}");
                L($"    - Settled {by}. To overturn it: `espalier answer {p.Id} \"<your answer>\"`");
            }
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
            foreach (var r in requests)
            {
                L($"- {r.Id} [{T.Get(r.L, "STATE")}] {T.Get(r.L, "KIND")}: {T.Get(r.L, "WHAT")}");
                if (T.Get(r.L, "WAITING") is { Length: > 0 } w && T.Get(r.L, "STATE") is "open" or "sent") L($"    - Waiting on it: {w}");
                if (T.Get(r.L, "CHANGE") is { Length: > 0 } c) L($"    - Change: {c}");
                if (T.Get(r.L, "STATE") is "open" or "sent") L($"    - When it is decided: `espalier request {r.Id} merged` or `declined`");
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
