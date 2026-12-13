using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// Runs a small made-up application through the scheduler with scripted replies in place of
/// models. It checks the orchestration: what becomes ready when, how replies become state,
/// and how an answer spreads. It says nothing about how well any model plays a role.
/// </summary>
static class SelfCheck
{
    public static async Task<int> Run(string root)
    {
        // Three folders, as in real use: a copy of Espalier, a platform with its pack, and the application.
        var tmp = Path.Combine(Path.GetTempPath(), "espalier-selfcheck-" + Guid.NewGuid().ToString("N")[..8]);
        var espalier = Path.Combine(tmp, "espalier");
        CopyDir(Path.Combine(root, "method"), Path.Combine(espalier, "method"));
        T.Write(Path.Combine(espalier, "machine.md"), new[]
        {
            "PARALLEL: script 4",
            "| name | via | id | tools | limit |", "|---|---|---|---|---|",
            "| s-opus | script | - | yes | 60 |", "| s-codex | script | - | yes | 60 |", "| s-small | script | - | no | 60 |",
        });
        var platform = Path.Combine(tmp, "platform");
        Directory.CreateDirectory(platform);
        File.WriteAllText(Path.Combine(platform, "Lib.cs"), "// the platform\n");
        T.Write(Path.Combine(tmp, "pack", "pack.md"), new[] { "PACK: demo", $"PLATFORM: {platform}", "MAINTAINER: Tester" });
        var home = Path.Combine(tmp, "maze");
        var dir = Path.Combine(home, App.StateFolder);
        T.Write(Path.Combine(dir, "app.md"), new[] { "APP: maze", "PACK: ../pack", "CODE: code" });
        T.Write(Path.Combine(dir, "description.md"), new[] { "> ignored", "A tool that draws a maze so a player can see where the walls are." });
        T.Write(Path.Combine(dir, "roles.md"), new[]
        {
            "owner: Tester", "platform-maintainer: Tester",
            "framer: s-opus", "surveyor: s-opus", "decomposer: s-opus", "binder: s-codex",
            "question-writer: s-opus, s-codex", "pushback: s-small, s-codex", "collision: s-opus, s-codex",
            "answer-writer: s-small", "builder: s-opus, s-codex", "builder small: s-small", "small plan: 5",
            "comparer: s-codex", "repair: s-opus", "hold: repair",
        });
        var a = new App(espalier, home);
        string EspalierFiles() => string.Join("|", Directory.GetFiles(espalier, "*", SearchOption.AllDirectories)
            .OrderBy(f => f).Select(f => $"{f}:{new FileInfo(f).Length}:{File.GetLastWriteTimeUtc(f).Ticks}"));
        string before = EspalierFiles();
        Callers.Script = (job, task) => Reply(a, job, task);
        var log = new StringWriter();
        var checks = new List<(bool Ok, string What)>();
        void Check(bool ok, string what) => checks.Add((ok, what));
        Node N(string key) => a.FindNode(key) ?? new Node(a, "tree/missing");
        Point P(string id) => new(a, id);
        string Lines() => log.ToString();

        // 1. From a description to everything that can be built without the platform request.
        await Scheduler.Run(a, 8, null, false, log);
        Check(a.Has("frame.md") && a.Has("survey.md"), "the frame and the survey are written");
        Check(File.Exists(Path.Combine(a.PackDir, "purpose-index.md")), "the surveyor's purpose index went to the pack");
        var surveyCall = Directory.GetDirectories(a.Rel("calls"), "*-surveyor-*").First();
        Check(File.Exists(Path.Combine(surveyCall, "out", "survey.md")) && !Directory.Exists(Path.Combine(surveyCall, "work", "_out")),
            "a role with tools left its files in its working folder, and they were moved into place");
        Check(T.ReadText(Path.Combine(surveyCall, "task.md")).Contains("/frame.md : frame.md") && !T.ReadText(Path.Combine(surveyCall, "task.md")).Contains("STATED:"),
            "its task names the files to read and does not paste them");
        var pushCall = Directory.GetDirectories(a.Rel("calls"), "*-pushback-*").First();
        Check(T.ReadText(Path.Combine(pushCall, "task.md")).Contains("--- brief by s-opus ---"), "a role without tools is given its text in full");
        Check(N("tree").L.Count > 0 && N("tree/grid").L.Count > 0 && N("tree/draw").L.Count > 0, "the application and its two systems have specs");
        Check(N("tree/grid/cells").State == "chosen", "a leaf with two specs was built twice, compared and chosen: " + N("tree/grid/cells").Chosen);
        Check(T.Get(N("tree/grid/cells").L, "EVIDENCE") == "E0001", "the comparison is recorded as evidence E0001");
        Check(T.Get(T.Read(N("tree/grid/cells").VersionFile("v1")), "BUILT BY") == "s-small", "the short-plan leaf went to the small model, which has no tools");
        Check(File.Exists(Path.Combine(N("tree/grid/cells").CodeDir("v1"), "Cells.cs")), "that model's code came back in the reply and was written to the code folder");
        Check(N("tree/grid").State == "chosen", "the system above it was assembled once its part was chosen");
        Check(P("P0002").State == "answered" && P("P0002").Last is { ByMethod: true, Status: "current" }, "P0002: both writers said settled, a third model accepted, nobody was asked");
        Check(P("P0002").Last!.PushedBy("s-small"), "the model that pushed back on P0002 wrote neither brief");
        Check(P("P0001").State == "open" && P("P0001").Route == "ask", "P0001: the writers disagreed on its kind, so it waits for the owner");
        Check(P("P0001").RuleNow.Contains("lines"), "P0001 is built on at the first brief's rule meanwhile");
        Check(N("tree/draw").State == "bound" && N("tree/draw").Live().Count == 0, "draw is bound and not built: it waits on request R0001");
        Check(N("tree").State is "bound" or "draft" && N("tree").Live().Count == 0, "the application is not assembled while a system is unbuilt");
        Check(!Lines().Contains("start   repair"), "repair is on hold and was not started");
        Check(T.ReadText(a.Rel("board.md")).Contains("Waiting on Tester (owner)"), "the board lists what waits on the owner");

        // 2. The maintainer merges the request: draw is released, then the application assembles.
        await Decide("request", a, "R0001", "merged");
        await Scheduler.Run(a, 8, null, false, log);
        Check(N("tree/draw").State == "chosen" && N("tree/draw").Live().Count == 2, "draw was built twice by two different models and one was chosen: " + N("tree/draw").Chosen);
        Check(N("tree/draw").Live().Select(v => T.Get(v.L, "BUILT BY")).Distinct().Count() == 2, "the two versions came from two models");
        Check(N("tree").State == "chosen", "the application is assembled");
        Check(a.Items("flags", "F").Count == 1, "one builder guessed and wrote a flag");

        // 3. The owner answers P0001 differently from what was built on.
        await Decide("answer", a, "P0001", "blocks");
        await Scheduler.Run(a, 8, null, false, log);
        var ans = P("P0001").Last!;
        Check(ans.Get("RULE AS READ").Contains("blocks") && ans.Get("ADDED") == "NONE", "the answer was read back as a rule");
        Check(ans.PushedBy("s-small") && ans.PushedBy("s-codex"), "both pushback models judged the owner's answer");
        Check(P("P0001").RuleNow.Contains("blocks"), "the rule in force is now the owner's");
        Check(N("tree/draw").Versions().Count == 4 && N("tree/draw").Live().Count == 2, "draw rests on P0001: its old versions are superseded and two new ones built");
        Check(T.ReadText(N("tree/draw").SpecPath).Contains("blocks"), "draw's spec was written again for the new rule");
        Check(N("tree/grid/cells").Versions().Count == 1, "cells does not rest on P0001 and was not rebuilt");
        Check(N("tree").State == "chosen" && N("tree").Versions().Count == 2, "the application was assembled again");
        Check(T.All(P("P0001").L, "COLLISION").Count == 1 && T.All(P("P0002").L, "COLLISION").Count == 1, "the collision check ran on the batch and marked both points, once each");
        Check(P("P0002").State == "open" && P("P0002").Route == "ask", "a settled point that collides is open again and goes to the owner");
        Check(ans.Status == "read back", "the owner's answer is built on, and still waits to be confirmed");

        // 4. The owner confirms.
        await Decide("confirm", a, "P0001", "");
        Check(P("P0001").State == "answered" && P("P0001").Last!.Status == "current", "confirming makes it the current answer");
        var again = new List<string>();
        Flow.Tidy(a);
        Check(Flow.Ready(a, again).Count == 0, "nothing is ready: the run is idle, not looping");
        Check(T.Read(a.Rel("ledger.md")).Count(l => l.Contains("| owner |")) == 2, "the owner's two actions are in the ledger");

        // 5. What a piece offers changes: the piece that uses it is written again, and only that one.
        var cells = N("tree/grid/cells");
        cells.Supersede("marked stale by hand");
        cells.Set("STATE", "stale");
        await Scheduler.Run(a, 8, null, false, log);
        Check(N("tree/grid/cells").State == "chosen" && T.Get(N("tree/grid/cells").L, "OFFERS")!.Contains("neighbors"), "cells was written again with a wider offer, rebuilt and chosen");
        Check(N("tree/grid/cells/alt-2").Versions().Count == 2 && N("tree/grid/cells").Chosen!.EndsWith("v2"), "the different spec for cells was written again and rebuilt too, and a new version was chosen: " + N("tree/grid/cells").Chosen);
        Check(T.Get(N("tree/grid").L, "REVISED") == "1", "grid uses cells, so it was written again once");
        Check(N("tree/grid").State == "chosen" && N("tree/grid").Versions().Count == 2, "grid was assembled again");
        Check(T.Get(N("tree/draw").L, "REVISED") == "1" && N("tree/draw").Versions().Count == 4, "draw uses grid, whose offer did not change, so draw was left alone");
        Check(N("tree").State == "chosen" && N("tree").Versions().Count == 3, "the application was assembled a third time");
        Flow.Tidy(a);
        Check(Flow.Ready(a, new List<string>()).Count == 0, "nothing is ready after that either");

        Check(EspalierFiles() == before, "Espalier's folder was not written to: every file the run made is in the application's folder or the pack");
        Check(File.Exists(Path.Combine(home, "code", "grid", "cells", "v1", "Cells.cs")) && Directory.Exists(Path.Combine(home, App.StateFolder, "calls")),
            "code and state are both inside the application's folder");

        Console.WriteLine(Lines());
        Console.WriteLine("---- board.md ----");
        var notes = new List<string>();
        Console.WriteLine(Board.Write(a, Flow.Ready(a, notes), Array.Empty<Job>(), notes));
        Console.WriteLine("---- checks ----");
        foreach (var (ok, what) in checks) Console.WriteLine($"{(ok ? "ok  " : "FAIL")}  {what}");
        int failed = checks.Count(c => !c.Ok);
        Console.WriteLine($"\n{checks.Count - failed} of {checks.Count} checks passed. State kept in {tmp}");
        Console.WriteLine("This checks the orchestration with scripted replies. No model was called.");
        return failed == 0 ? 0 : 1;
    }

    // The owner's and maintainer's commands, as the command line runs them.
    static Task Decide(string cmd, App a, string id, string arg)
    {
        switch (cmd)
        {
            case "request":
                var file = a.Rel($"requests/{id}.md");
                var l = T.Read(file);
                T.Set(l, "STATE", arg);
                T.Write(file, l);
                a.Ledger("platform-maintainer", "Tester", id, "", 0, arg);
                break;
            case "answer":
                var p = new Point(a, id);
                var ans = p.NewAnswer("Tester", arg, "new");
                p.SaveAnswers();
                p.Set("STATE", "open");
                a.Ledger("owner", "Tester", id, $"answer {ans.N}", 0, "answered");
                break;
            case "confirm":
                var q = new Point(a, id);
                q.Last!.Put("STATUS", "current");
                q.SaveAnswers();
                q.Set("STATE", "answered");
                a.Ledger("owner", "Tester", id, $"answer {q.Last!.N}", 0, "confirmed");
                break;
        }
        return Task.CompletedTask;
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    static string File_(string path, params string[] lines) => $"=== FILE: {path} ===\n{string.Join("\n", lines)}\n=== END FILE ===\n";

    /// <summary>What the scripted model says for each call.</summary>
    static string Reply(App a, Job job, string message)
    {
        bool blocks = message.Contains("blocks");
        switch (job.Role)
        {
            case "framer":
                return File_("frame.md", "# Frame", "1. STATED: It draws a maze so a player can see the walls.", "2. PROPOSED: Walls are drawn as lines. (P0001)")
                     + File_("points/NEW-1/point.md", "POINT: NEW-1", "ABOUT: Are walls drawn as lines or as filled blocks?", "FOR: owner", "INTERRUPT: no")
                     + File_("points/NEW-2/point.md", "POINT: NEW-2", "ABOUT: What is drawn for a maze with no cells?", "FOR: owner", "INTERRUPT: no")
                     + "STATEMENTS: 1 stated, 1 proposed\nPOINTS: NEW-1, NEW-2\n";

            case "surveyor":
                return File_("survey.md", "Draw a wall: EXISTS, Lib.Draw", "Hold the cells: EXISTS, Lib.Grid", "Thick walls: MISSING")
                     + File_("pack/purpose-index.md", "Draw a line between two points: Lib.Draw.Line", "Hold a grid of cells: Lib.Grid")
                     + "NEEDS: 2 exist, 0 partial, 1 missing\nAGAINST THE FRAME: 0\nDISAGREEMENTS: 0\nNOT READ: NONE\n";

            case "decomposer" when job.Target == "tree" && job.Variant == "":
                return File_("tree/spec.md", "PIECE: maze", "STATE: draft", "PURPOSE: Show a player where the walls are.", "OFFERS: a picture of a maze",
                           "USES: piece grid : the cells", "USES: piece draw : the picture", "SETS: 1 version : it only joins the two systems")
                     + File_("tree/grid/spec.md", "PIECE: grid", "PURPOSE: Hold the maze.", "OFFERS: the cells and which walls each has")
                     + File_("tree/draw/spec.md", "PIECE: draw", "PURPOSE: Turn cells into a picture.", "OFFERS: a picture of the walls",
                           "USES: piece grid : which walls each cell has", "USES: platform Lib.Draw.Line : to draw each wall", "USES: platform Lib.Draw.Thick : for thick walls",
                           "RESTS ON: P0001 : walls are drawn as lines", "LEAVES OPEN: the order walls are drawn in", "SETS: 2 versions : the wall order could be read two ways",
                           "PLAN:", "| step | call |", "|---|---|", "| 1 | Lib.Grid.Cells |", "| 2 | Lib.Draw.Line |", "| 3 | a |", "| 4 | b |", "| 5 | c |", "| 6 | d |")
                     + "NODES: tree, tree/grid, tree/draw\nLEAVES: tree/draw\nPOINTS: NONE\n";

            case "decomposer" when job.Target == "tree/grid" && job.Variant == "":
                return File_("tree/grid/spec.md", "PIECE: grid", "PURPOSE: Hold the maze.", "OFFERS: the cells and which walls each has", "USES: piece grid/cells : the cells")
                     + File_("tree/grid/cells/spec.md", "PIECE: grid/cells", "PURPOSE: Hold the cells.", "OFFERS: each cell's walls", "USES: platform Lib.Grid : to hold them",
                           "RESTS ON: P0002 : an empty maze has no cells", "SETS: 1 version : a direct table of calls", "PLAN:", "| step | call |", "|---|---|", "| 1 | Lib.Grid |")
                     + File_("tree/grid/cells/alt-2/spec.md", "PIECE: grid/cells/alt-2", "PURPOSE: Hold the cells, one list per row.", "OFFERS: each cell's walls",
                           "USES: platform Lib.Grid : to hold them", "SETS: 1 version : the design is unsure", "PLAN:", "| step | call |", "|---|---|", "| 1 | Lib.Grid |")
                     + "NODES: tree/grid, tree/grid/cells, tree/grid/cells/alt-2\nLEAVES: tree/grid/cells\nPOINTS: NONE\n";

            case "decomposer" when job.Variant == "revise" && job.Target == "tree/grid/cells":
                return File_("tree/grid/cells/spec.md", "PIECE: grid/cells", "PURPOSE: Hold the cells.", "OFFERS: each cell's walls, and which cells are its neighbors",
                           "USES: platform Lib.Grid : to hold them", "RESTS ON: P0002 : an empty maze has no cells", "SETS: 1 version : a direct table of calls",
                           "PLAN:", "| step | call |", "|---|---|", "| 1 | Lib.Grid |")
                     + "NODES: tree/grid/cells\nLEAVES: tree/grid/cells\nPOINTS: NONE\n";

            case "decomposer" when job.Variant == "revise" && job.Target == "tree/grid/cells/alt-2":
                return File_("tree/grid/cells/alt-2/spec.md", "PIECE: grid/cells/alt-2", "PURPOSE: Hold the cells, one list per row.", "OFFERS: each cell's walls, and which cells are its neighbors",
                           "USES: platform Lib.Grid : to hold them", "SETS: 1 version : the design is unsure", "PLAN:", "| step | call |", "|---|---|", "| 1 | Lib.Grid |")
                     + "NODES: tree/grid/cells/alt-2\nLEAVES: tree/grid/cells/alt-2\nPOINTS: NONE\n";

            case "decomposer" when job.Variant == "revise" && job.Target == "tree/grid":
                return File_("tree/grid/spec.md", "PIECE: grid", "PURPOSE: Hold the maze.", "OFFERS: The cells, and which walls each has.", "USES: piece grid/cells : the cells and their neighbors")
                     + "NODES: tree/grid\nLEAVES: NONE\nPOINTS: NONE\n";

            case "decomposer" when job.Variant == "revise":
                return File_("tree/draw/spec.md", "PIECE: draw", "PURPOSE: Turn cells into a picture.", "OFFERS: a picture of the walls",
                           "USES: piece grid : which walls each cell has", "USES: platform Lib.Draw.Line : to outline each block",
                           "RESTS ON: P0001 : walls are drawn as filled blocks", "SETS: 2 versions : the fill order could be read two ways",
                           "PLAN:", "| step | call |", "|---|---|", "| 1 | Lib.Grid.Cells |", "| 2 | Lib.Draw.Line |", "| 3 | a |", "| 4 | b |", "| 5 | c |", "| 6 | d |")
                     + "NODES: tree/draw\nLEAVES: tree/draw\nPOINTS: NONE\n";

            case "binder":
                bool thick = T.ReadText(a.FindNode(job.Target)!.SpecPath).Contains("Lib.Draw.Thick");   // a role with tools opens the file itself
                return File_($"{job.Target}/binding.md", "USES: platform (each line): bound as written")
                     + (thick ? File_("requests/NEW-1.md", "REQUEST: NEW-1", "KIND: missing", "WHAT: a way to draw a thick wall", "WHERE: Lib.Draw",
                                      "WHY: draw needs it", "TRIED FIRST: Line twice; it leaves gaps", "BREAKS: NOTHING", "WAITING: draw") : "")
                     + $"BOUND: 1\nREBOUND: 0\nRESHAPED: 0\nASKED: NONE\nADAPTERS: NONE\nREQUESTS: {(thick ? "NEW-1" : "NONE")}\n";

            case "question-writer":
                string kind = job.Target == "P0001" && job.Model == "s-opus" ? "CHOICE" : "SETTLED";
                string rule = job.Target == "P0001" ? "Walls are drawn as lines." : "A maze with no cells draws nothing.";
                return $"KIND: {kind}\nFOR THE OWNER\nHow should a wall look?\nA: a thin line\nB: a filled block\nIf you do not answer I will draw lines.\n" +
                       $"RULE: {rule}\nBREAKS: NOTHING\nTOUCHES: NONE\nCHECKS\nEvidence: read the frame\nOutside practice: none found\nAgainst: blocks read better when small\nDOUBTS: none\n";

            case "pushback":
                return message.Contains("GIVEN BY: nobody yet")
                    ? "It can be built.\nRULE AS READ: A maze with no cells draws nothing.\nVERDICT: ACCEPT\nCHANGES: NOTHING\nFOLLOW-UP: NONE\nEVIDENCE: NONE\n"
                    : "It can be built and the picture changes.\nRULE AS READ: Walls are drawn as filled blocks.\nVERDICT: NOTICE\nCHANGES: every picture drawn so far\nFOLLOW-UP: NONE\nEVIDENCE: NONE\n";

            case "answer-writer":
                return "AS TYPED: blocks\nRULE AS READ: Walls are drawn as filled blocks.\nADDED: NONE\n" +
                       "CONSEQUENCE: Two walls that meet at a corner overlap, so the corner is drawn twice.\nWHY IT CHANGED: FIRST ANSWER\nRESTS: draw\n";

            case "collision":
                return message.Contains("ANSWER: Walls are drawn as filled blocks")
                    ? "Blocks need a size, and an empty maze gives none.\nCOLLISION: P0001, P0002: a block's size comes from the cells, and an empty maze has none.\n"
                    : "NONE\n";

            case "builder":
                string v = job.Variant;
                bool guess = job.Target == "tree/draw" && v == "v1";
                return (job.Model == "s-small" ? File_("code/Cells.cs", "// cells, by the small model") : "")
                     + (guess ? File_("flags/NEW-1.md", "FLAG: NEW-1", "ASSUMED: walls on the outer edge are drawn too", "STATE: held") : "")
                     + $"VERSION: {job.Target}/{v}\nCODE: here\nUSED: Lib.Grid{(job.Target == "tree/draw" ? ", Lib.Draw.Line" : "")}\nNOT USED: NONE\n" +
                       $"ASSUMES: {(guess ? "P0001=" + (blocks ? "blocks" : "lines") : "NONE")}\nFLAGS: {(guess ? "NEW-1" : "NONE")}\nRAN: built and ran on one maze\n";

            case "comparer":
                var versions = Regex.Matches(message, @"VERSION (\S+/v\d+):").Select(m => m.Groups[1].Value).ToList();
                return File_("evidence/NEW-1/evidence.md", "Ran each version on 3 mazes, twice.", "No bug. One trade-off: time.")
                     + $"EVIDENCE: NEW-1\nINPUTS: 0 real, 3 generated\nDIFFERENCE: TRADE-OFF: 3: the second is faster\nFORWARD: {versions.LastOrDefault()}\nPOINTS: NONE\n";
        }
        return "";
    }
}
