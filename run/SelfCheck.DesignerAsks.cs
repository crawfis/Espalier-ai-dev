namespace Espalier;

/// <summary>Questions about how the application looks: who they go to, a model's answer in the owner's place, and the Designer tab.</summary>
static partial class SelfCheck
{
    static void DesignerAsked(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "asked"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        App D() => new(espalier, home);
        Point P(string id) => new(D(), id);
        void Seats(params string[] more) => W("roles.md", new[] { "owner: Tester", "framer: s-opus", "question-writer: s-opus, s-small", "answer-writer: s-small", "decomposer: s-opus", "builder: s-opus", "comparer: s-opus", "hold: repair, cataloger" }.Concat(more).ToArray());
        void Question(string id, string seat, string about)
        {
            W($"points/{id}/point.md", $"POINT: {id}", "RAISED BY: framer on app", $"ABOUT: {about}", $"FOR: {seat}", "INTERRUPT: no", "PROPOSED: Small marks.", "LEVEL: shape", "STATE: open", "", about);
            W($"points/{id}/brief-s-opus.md", "KIND: CHOICE", "RULE: Marks are small.");
            W($"points/{id}/brief-s-small.md", "KIND: SETTLED", "RULE: Marks are large.");
        }
        W("app.md", "APP: asked", "PACK: ../pack", "CODE: code");
        W("description.md", "A game with a board.");
        W("frame.md", "## Purpose", "1. STATED: \"A game with a board.\"");
        W("design.md", "## Type", "Ordinary text is 16.");

        var runs = new PageRuns();
        (string Status, string Type, string Content, string? Location) Get(string at) => Ask.Respond(D(), "GET", at, "", "tok", runs);
        (string Status, string Type, string Content, string? Location) Post(string at, params (string Name, string Value)[] form) =>
            Ask.Respond(D(), "POST", at, string.Join("&", form.Prepend((Name: "token", Value: "tok")).Select(f => $"{f.Name}={Uri.EscapeDataString(f.Value)}")), "tok", runs);
        List<Job> Ready() { Flow.Tidy(D()); return Flow.Ready(D(), new List<string>()); }
        List<string> Jobs() => Ready().Select(j => j.ToString()).ToList();
        // The task and the outcome of the one ready job that starts as given, with a scripted reply.
        (string Task, string Came) Run(string starts, string reply)
        {
            var job = Ready().FirstOrDefault(j => j.ToString().StartsWith(starts, StringComparison.Ordinal));
            if (job == null) return ("NOT READY", "NOT READY: " + starts);
            string callDir = D().NewCallDir(job.Role, job.Target, job.Model);
            string task = Roles.Prepare(D(), job, callDir).Message;
            string came = Roles.Apply(D(), job, reply, callDir);
            Flow.Tidy(D());
            return (task, came);
        }
        const string read = "AS TYPED: (b)\nRULE AS READ: Marks are large.\nADDED: NONE\nDEFERS: no\nBEYOND: Draw everything in blue.\nCONSEQUENCE: None worth naming.\nWHY IT CHANGED: FIRST ANSWER\nRESTS: NONE\n";
        const string accept = "VERDICT: ACCEPT\nCHANGES: NOTHING\nFOLLOW-UP: NONE\n";
        const string objectTo = "VERDICT: OBJECT\nOBJECTS TO: ANSWER\nCHANGES: NOTHING\nFOLLOW-UP: NONE\n";

        // 84. A person holds the designer seat, alone or beside a model: a question for the designer waits for them.
        Seats("pushback: s-codex", "designer: s-opus, Maria");
        Question("P0001", "designer", "How large is a mark?");
        Question("P0002", "owner", "Who plays first?");
        var held = Jobs();
        string tab = Get("/designer").Content, list = Get("/P0001").Content;
        Check(P("P0001").Route == "ask" && Board.Stage(P("P0001")) == "question" && P("P0001").Answers.Count == 0 && !held.Any(j => j.StartsWith(Design.Seat + " P"))
              && tab.Contains("<b>s-opus</b>, and <b>Maria</b>. A question about how something looks is put to <b>Maria</b>.")
              && tab.Contains("<h2>Questions that wait</h2>\n<ul><li><a href=\"/P0001\">") && !tab.Contains("href=\"/P0002\"><span")
              && list.Contains("value=\"designer\"") && list.Contains("title=\"how it looks and feels on a screen\"") && list.Contains("For the designer: Maria"),
            "where a person holds the designer seat, alone or beside a model, a question for the designer waits for that person, is listed on the Designer tab, " +
            "and has a button of its own that cuts the list of questions down to it");

        // 85. Only models hold it: one answers in the owner's place, another pushes back, and the owner can overturn it.
        Seats("pushback: s-opus, s-codex", "designer: s-opus");
        var ready = Jobs();
        bool standing = Board.Stage(P("P0001")) == "standing in";
        var (task, answered) = Run("designer P0001 answer [s-opus]", "ANSWER: (b)\nFROM: the design, under Type\nSURE: high\nWHY: It reads at a glance.\n");
        string by = P("P0001").Last?.By ?? "";
        Run("answer-writer P0001", read);
        var pushers = Jobs().Where(j => j.StartsWith("pushback P0001")).ToList();
        Run("pushback P0001", objectTo);
        var (replyTask, replied) = Run("designer P0001 a1 [s-opus]", "REPLY: The design asks for text that reads at a glance.\n");
        Run("answer-writer P0001", read);
        Run("pushback P0001", accept);
        string decided = Board.Stage(P("P0001")), after = Get("/designer").Content, at = Get("/P0001").Content;
        var over = Post("/answer", ("id", "P0001"), ("text", "Small ones."));
        Flow.Tidy(D());
        var last = P("P0001").Last!;
        Check(ready.Contains("designer P0001 answer [s-opus]") && standing && task.Contains("design.md, how the application's screens are to look") && task.Contains("points/P0001/point.md")
              && task.Contains("brief by s-small") && task.Contains("WHY YOU ANSWER IT") && task.Contains("You write no files.") && answered.StartsWith("ok (answered for the owner, sure: high)")
              && by == "designer (s-opus)" && pushers.Count == 1 && pushers[0].Contains("[s-codex]") && replyTask.Contains("THE OBJECTIONS TO YOUR ANSWER") && replied == "ok (the designer replied)"
              && decided == "decided" && after.Contains("<h2>Answered in your place</h2>\n<ul><li><a href=\"/P0001\">") && at.Contains("Answered by the designer, in your place")
              && over.Status.StartsWith("303") && last.ByPerson && last.Get("AS TYPED") == "Small ones." && Roles.Record(D()).Contains("THE DESIGNER HAD ANSWERED"),
            "where only models hold the designer seat one of them answers a question for it, from the design, the briefs and the owner's words; another model pushes back, " +
            "it replies once, the answer is listed as decided for the owner, and the owner can overturn it");

        // 86. It cannot: the call stopped after two tries, so the first brief's rule is taken as before. And with nobody in the seat, the owner is asked.
        Question("P0003", "designer", "What color is a mark?");
        var waiting3 = Jobs();
        foreach (int n in new[] { 1, 2 })
            W($"calls/900{n}-designer/call.md", "ROLE: designer", "TARGET: P0003", "MODEL: s-opus", "VARIANT: answer", "RESULT: unusable: no ANSWER line");
        var failed = Jobs();
        var three = P("P0003");
        bool fell = waiting3.Contains("designer P0003 answer [s-opus]") && three.Route == "settle" && three.Last is { ByMethod: true, Status: "proposed" } && T.Get(three.L, Design.LeftIt) == "two tries of s-opus came to nothing"
                    && !failed.Any(j => j.StartsWith("designer P0003"));
        Seats("pushback: s-codex");
        Question("P0004", "designer", "Where does the score go?");
        var unheld = Jobs();
        string nobody = Get("/designer").Content;
        Check(fell && P("P0004").Route == "ask" && Board.Stage(P("P0004")) == "question" && !unheld.Any(j => j.StartsWith(Design.Seat + " P"))
              && D().PeopleFor(Design.Seat).SequenceEqual(new[] { "Tester" }) && nobody.Contains("Nobody, so a question about how something looks comes to you."),
            "a question the designer's call stopped on is settled by the first brief's rule, as before, and where nobody holds the designer seat the question comes to the owner");

        // 87. The tab: the design and the reports are there, and How it looks links to it.
        string Report(string about, string state)
        {
            var i = D().NewIssue(about, $"{Design.Seat} (s-opus, 2026-12-01)", "", Array.Empty<string>(), "", "");
            i.Set("STATE", state);
            return i.Id;
        }
        string waiting = Report("The title is faint.", "reported"), taken = Report("The list is crowded.", "found"), dropped = Report("The corner is bare.", "dropped");
        string shown = Get("/designer").Content, looks = Get("/looks").Content, now = Get("/now").Content;
        int w = shown.IndexOf("<h3>Waiting for the owner</h3>", StringComparison.Ordinal), k = shown.IndexOf("<h3>Taken up</h3>", StringComparison.Ordinal), x = shown.IndexOf("<h3>Dropped</h3>", StringComparison.Ordinal);
        Check(shown.Contains("<h2>How its screens are to look</h2>") && shown.Contains("Ordinary text is 16.") && shown.Contains("action=\"/design\"") && w > 0 && k > w && x > k
              && shown.IndexOf($"href=\"/{waiting}\"", w, StringComparison.Ordinal) < k && shown.IndexOf($"href=\"/{taken}\"", k, StringComparison.Ordinal) < x && shown.IndexOf($"href=\"/{dropped}\"", x, StringComparison.Ordinal) > x
              && looks.Contains("<a href=\"/designer\">Designer</a>.</p>") && !looks.Contains("action=\"/design\"") && now.Contains("<a href=\"/designer\">Designer</a>"),
            "the Designer tab, which every view links to, holds the design and what the designer reported, by where each report stands, and How it looks links to it");
    }
}
