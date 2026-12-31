namespace Espalier;

/// <summary>The reviewer seat and the documenter: the code is read before anything is built on it, and each kept build is given its documents.</summary>
static partial class SelfCheck
{
    static void ReadAndDocumented(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "reviewed"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        App D() => new(espalier, home);
        string Text(string file) => File.Exists(D().Rel(file)) ? T.ReadText(D().Rel(file)).Replace("\r\n", "\n") : "";
        string[] seats = { "owner: Tester", "framer: s-opus", "decomposer: s-opus", "builder: s-opus", "comparer: s-opus", "stand-in: s-opus", "ask: nothing", "hold: repair, cataloger" };
        W("app.md", "APP: reviewed", "PACK: ../pack", "CODE: code");
        W("description.md", "A game with a board.");
        W("roles.md", seats);
        W("frame.md", "## Purpose", "1. STATED: \"A game with a board.\"");
        W("survey.md", "# Survey");
        W("outfit.md", "# Outfit", "AFTER SURVEY: yes");
        W("tree/spec.md", "PIECE: reviewed", "PURPOSE: Play the game.", "OFFERS: a game to play", "USES: piece stage", "STATE: bound", "SETS: 1 version : by hand");
        W("tree/stage/spec.md", "PIECE: stage", "PURPOSE: Draw the board.", "OFFERS: a board that is drawn", "USES: piece stage/marks", "STATE: chosen", "CHOSEN: stage/v1", $"{Flow.Tried}: stage/v1 E0001 faults 0");
        W("tree/stage/versions/v1/version.md", "VERSION: stage/v1", "BUILT BY: s-opus", "RAN: it drew");
        W("tree/stage/marks/spec.md", "PIECE: stage/marks", "PURPOSE: Draw a mark.", "OFFERS: a mark", "STATE: chosen", "CHOSEN: stage/marks/v1");
        W("tree/stage/marks/versions/v1/version.md", "VERSION: stage/marks/v1", "BUILT BY: s-opus", "RAN: it drew");
        W("evidence/E0001/evidence.md", "# The stage was tried.");
        W("ledger.md", "2026-12-01T08:00:00-05:00 | builder | s-opus | stage |  | 0 | ok");
        Directory.CreateDirectory(Path.Combine(home, "code", "stage", Node.SrcFolder));

        var notes = new List<string>();
        List<string> Jobs() { notes = new(); return Flow.Ready(D(), notes).Select(j => j.ToString()).ToList(); }
        var readStage = new Job(Review.Seat, "tree/stage", "s-opus");
        var readAll = new Job(Review.Seat, "tree", "s-opus");
        var describe = new Job(Documents.Role, "app", "s-opus");
        const string assemble = "builder tree v1 [s-opus]", read = "reviewer tree/stage [s-opus]", whole = "reviewer tree [s-opus]", document = "documenter app [s-opus]";

        // 91. The reviewer seat. Nobody holds it unless roles.md says so. A model that holds it reads the code of a system
        // once the system has been tried on its own, and nothing is built on the system until it has. What it reports
        // is an issue to be weighed, five at most, on the piece it names.
        var unheld = Jobs();
        W("roles.md", seats.Append("reviewer: s-opus").ToArray());
        var held = Jobs();
        string readDir = D().NewCallDir(Review.Seat, "tree/stage", "s-opus");
        string readTask = Roles.Prepare(D(), readStage, readDir).Message;
        string silent = Roles.Apply(D(), readStage, "NOT READ: NOTHING\n", D().NewCallDir(Review.Seat, "tree/stage", "s-opus"));
        string reported = Roles.Apply(D(), readStage,
            "REPORT: stage/marks | Place is declared again in stage/marks/src/Mark.cs:3, and stage/src/Stage.cs:40 turns one into the other | use the one the rules hold.\n" +
            "REPORT: no such piece | the board's timeout is named ShortWhile in stage/src/Stage.cs:12 | call it a timeout\n" +
            string.Join("", Enumerable.Range(3, 5).Select(i => $"REPORT: stage | thing {i} is hard to read | mend it\n")) + "NOT READ: NOTHING\n", readDir);
        var made = D().Issues();
        string twice = Roles.Apply(D(), readStage, "REPORT: NONE\nNOT READ: NOTHING\n", readDir);
        var after = Jobs();
        Check(unheld.Contains(assemble) && !unheld.Any(j => j.StartsWith(Review.Seat))
              && held.Contains(read) && !held.Contains(assemble) && !held.Contains(whole)
              && readTask.Contains("ONE SYSTEM: you are reading stage") && readTask.Contains("You write no files.") && readTask.Contains("stage/marks: ") && readTask.Contains("The application code is read only for you.")
              && silent.StartsWith("unusable: no REPORT line")
              && reported.StartsWith("ok (5 reported, to be weighed: ") && reported.Contains("2 more were left out, since 5 is the most for one reading")
              && made.Count == 5 && made.All(i => i.State == "found" && i.ByReviewer && T.Get(i.L, "FOUND BY") == "reviewer on stage" && i.SeenOn == "stage/v1")
              && made[0].On.SequenceEqual(new[] { "stage/marks" }) && made[1].On.SequenceEqual(new[] { "stage" })
              && made[0].About == "Place is declared again in stage/marks/src/Mark.cs:3, and stage/src/Stage.cs:40 turns one into the other. To mend it: use the one the rules hold."
              && (T.Get(D().FindNode("tree/stage")!.L, Review.Read) ?? "").StartsWith("stage/v1 ") && (T.Get(D().FindNode("tree/stage")!.L, Review.Read) ?? "").EndsWith(" reports 5")
              && twice.StartsWith("ok (set aside: this was read already)") && D().Issues().Count == 5
              && !after.Any(j => j.StartsWith(Review.Seat)) && after.Any(j => j.StartsWith("triage app ")),
            "nobody holds the reviewer seat unless roles.md says so; a model that holds it reads the code of a system once the system has been tried, and nothing is built on the system until it has; " +
            "what it reports is kept as issues to be weighed, five at most, each on the piece it names or else on the system, and no system is read twice");

        // 92. The whole application. Once an assembled version has been examined its code is read as a whole, once, for
        // what shows only across systems. The next reading is told what was reported before.
        foreach (var i in made) i.Set("STATE", "later");
        W("tree/spec.md", "PIECE: reviewed", "PURPOSE: Play the game.", "OFFERS: a game to play", "USES: piece stage", "STATE: chosen", "CHOSEN: reviewed/v1", "EXAMINED: reviewed/v1 E0002 faults 0");
        W("tree/versions/v1/version.md", "VERSION: reviewed/v1", "BUILT BY: s-opus", "RAN: it ran", $"{Tryout.Build}: dotnet build", $"{Tryout.Start}: dotnet run --project game");
        W("evidence/E0002/evidence.md", "# The application was tried.");
        var assembled = Jobs();
        string allDir = D().NewCallDir(Review.Seat, "tree", "s-opus");
        string allTask = Roles.Prepare(D(), readAll, allDir).Message;
        string across = Roles.Apply(D(), readAll, "REPORT: stage/marks | the same type is in two systems | keep one.\nNOT READ: NOTHING\n", allDir);
        var last = D().Issues().Last();
        Check(assembled.Contains(whole) && !assembled.Contains(read) && allTask.Contains("THE WHOLE APPLICATION: you are reading reviewed/v1") && allTask.Contains("what was reported from this seat before")
              && allTask.Contains($"{made[0].Id} (later) in stage/marks: ") && across.StartsWith("ok (1 reported, to be weighed: ")
              && last.ByReviewer && T.Get(last.L, "FOUND BY") == "reviewer on reviewed" && last.On.SequenceEqual(new[] { "stage/marks" }) && last.SeenOn == "reviewed/v1"
              && Text("tree/versions/v1/version.md").Contains($"\n{Review.Read}: reviewed/v1 ") && !Jobs().Any(j => j.StartsWith(Review.Seat)),
            "once an assembled version has been examined, a model in the reviewer seat reads its code as a whole, once, and is told what was reported before; what it reports is weighed like the rest");

        // 93. The documents. Each build that is kept is given a README and a description of what it is made of, written
        // from its code and put at the top of the code folder. Nothing else is taken from the call, and a build is
        // described once. The seat's model writes them, or else the architect's.
        last.Set("STATE", "later");
        var before = Jobs();
        Flow.TidyKept(D());
        var kept = Jobs();
        string docDir = D().NewCallDir(Documents.Role, "app", "s-opus");
        string docTask = Roles.Prepare(D(), describe, docDir).Message;
        string bare = Roles.Apply(D(), describe, File_("ARCHITECTURE.md", "# What it is made of") + "DOCUMENTED: reviewed/v1\nNOT CHECKED: NOTHING\n", D().NewCallDir(Documents.Role, "app", "s-opus"));
        bool nothingYet = !File.Exists(Path.Combine(home, "code", "ARCHITECTURE.md"));
        string wrote = Roles.Apply(D(), describe,
            File_("README.md", "# Reviewed", "A game with a board.") + File_("ARCHITECTURE.md", "# What it is made of", "The stage draws the board.") + File_("code/stage/src/Stage.cs", "// changed")
            + "DOCUMENTED: reviewed/v1\nNOT CHECKED: the command that starts it\n", docDir);
        string record = Text("tree/versions/v1/version.md");
        var done = Jobs();
        W("tree/versions/v2/version.md", "VERSION: reviewed/v2", "BUILT BY: s-opus", "RAN: it ran", $"{Flow.Kept}: 2026-12-02T08:00:00-05:00 : it was examined (E0002) and nothing was left to fix; 0 issues were kept for later");
        var next = Jobs();
        string nextTask = Roles.Prepare(D(), describe, D().NewCallDir(Documents.Role, "app", "s-opus")).Message;
        Check(!before.Contains(document) && kept.Contains(document) && Documents.Writer(D())?.Name == "s-opus"
              && docTask.Contains("THE BUILD: reviewed/v1, which was kept.") && docTask.Contains("To build: dotnet build") && docTask.Contains("To start: dotnet run --project game") && docTask.Contains("To run its checks: not given")
              && docTask.Contains("stage (a system): ") && docTask.Contains("_out/README.md and _out/ARCHITECTURE.md, and no other file") && docTask.Contains("what is known to be wrong in this build and was kept for later")
              && bare.StartsWith("unusable: no README.md in the reply") && nothingYet
              && wrote.StartsWith("ok (README.md and ARCHITECTURE.md written for reviewed/v1") && wrote.Contains("it says what it did not check") && wrote.Contains("not applied")
              && File.ReadAllText(Path.Combine(home, "code", "README.md")).StartsWith("# Reviewed\nA game with a board.")
              && File.Exists(Path.Combine(home, "code", "ARCHITECTURE.md")) && !File.Exists(Path.Combine(home, "code", "stage", Node.SrcFolder, "Stage.cs"))
              && record.Contains($"\n{Documents.Done}: ") && record.Contains(" : README.md, ARCHITECTURE.md : not checked: the command that starts it")
              && !done.Contains(document) && next.Contains(document) && nextTask.Contains("THE BUILD: reviewed/v2") && nextTask.Contains("README.md AS IT IS NOW, written for an earlier build"),
            "each build that is kept is given a README and a description of what it is made of, written from its code by the documenter seat's model or else the architect's, and put at the top of the code folder; " +
            "a reply without the README is not taken in part, no other file is taken from the call, a build is described once, and the next kept build has them written again from what is there");
    }
}
