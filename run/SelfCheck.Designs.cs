namespace Espalier;

/// <summary>Several designs: each model in the designer seat writes one, pieces are built to each, and one is chosen from what was built.</summary>
static partial class SelfCheck
{
    static void DesignsCompared(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "several"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        void Bytes(string file, params byte[] bytes)
        {
            string path = Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
        App D() => new(espalier, home);
        string[] seats = { "owner: Tester", "framer: s-opus", "decomposer: s-opus", "builder: s-opus", "comparer: s-opus", "stand-in: s-opus", "ask: nothing", "hold: repair, cataloger", "designer: s-opus, s-codex" };
        W("app.md", "APP: several", "PACK: ../pack", "CODE: code");
        W("description.md", "A game with a board, and a list of games to choose from.");
        W("roles.md", seats);
        W("frame.md", "## Purpose", "1. STATED: \"A game with a board.\"");
        W("survey.md", "# Survey");
        W("outfit.md", "# Outfit", "AFTER SURVEY: yes");
        W("architecture.md", "# Architecture", "## Layers", "LAYER: view : (screen) what is drawn", "## Systems", "SYSTEM: stage : LAYER view : draws the board and the list");
        W("tree/spec.md", "PIECE: several", "PURPOSE: Play the game.", "USES: piece stage", "STATE: chosen", "CHOSEN: several/v1", "EXAMINED: several/v1 E0002 faults 0");
        W("tree/versions/v1/version.md", "VERSION: several/v1", "BUILT BY: s-opus", $"{Node.RefersTo}: src", "RAN: it ran");
        W("tree/stage/spec.md", "PIECE: stage", "LAYER: view", "PURPOSE: Draw the board.", "USES: piece stage/marks", "STATE: chosen", "CHOSEN: stage/v1");
        W("tree/stage/versions/v1/version.md", "VERSION: stage/v1", "BUILT BY: s-opus", $"{Node.RefersTo}: src", "RAN: it drew");
        W("tree/stage/marks/spec.md", "PIECE: stage/marks", "PURPOSE: Draw a mark.", "SETS: 2 versions : one to each design that is being compared", "STATE: bound");
        W("evidence/E0002/evidence.md", "# The application was tried.");
        Bytes("evidence/E0002/home.png", 50);
        W("ledger.md", "2026-12-01T08:00:00-05:00 | builder | s-opus | stage |  | 0 | ok");

        var runs = new PageRuns();
        (string Status, string Type, string Content, string? Location) Get(string at) => Ask.Respond(D(), "GET", at, "", "tok", runs);
        (string Status, string Type, string Content, string? Location) Post(string at, params (string Name, string Value)[] form) =>
            Ask.Respond(D(), "POST", at, string.Join("&", form.Prepend((Name: "token", Value: "tok")).Select(f => $"{f.Name}={Uri.EscapeDataString(f.Value)}")), "tok", runs);
        string Text(string file) => File.Exists(D().Rel(file)) ? T.ReadText(D().Rel(file)).Replace("\r\n", "\n") : "";
        string Line(string file, string label) => T.Get(T.Read(D().Rel(file)), label) ?? "";
        bool Last(string says) => T.Read(D().Rel("ledger.md")).Last(l => l.Length > 0).EndsWith(says);
        string Task(Job job, string callDir) { try { return Roles.Prepare(D(), job, callDir).Message; } catch (EspalierError e) { return "REFUSED: " + e.Message; } }
        var notes = new List<string>();
        List<string> Jobs() { notes = new(); return Flow.Ready(D(), notes).Select(j => j.ToString()).ToList(); }
        const string one = "designer app design [s-opus]", two = "designer app design [s-codex]";
        const string build1 = "builder tree/stage/marks v1 [s-opus]", build2 = "builder tree/stage/marks v2 [s-opus]", choose = "looks app choose [s-far]";
        var writeOne = new Job(Design.Seat, "app", "s-opus", Design.Write);
        var writeTwo = new Job(Design.Seat, "app", "s-codex", Design.Write);

        // 80. Several designs. Where the seat holds several models, each writes a design apart from the others, and
        // nothing is built until each has. No design is the one yet: they are kept side by side, for the owner to read.
        var none = Jobs();
        var noneNotes = notes;
        string oneDir = D().NewCallDir(Design.Seat, "app", "s-opus");
        string oneTask = Task(writeOne, oneDir);
        string first = Roles.Apply(D(), writeOne, File_("design.md", "## Sizes", "A desk: 1280 by 800.", "## Color", "Dark, with one bright color.") + "DESIGN FOR: the board\nSURE: medium\n", oneDir);
        var half = Jobs();
        string halfPage = Get("/designer").Content;
        string twoDir = D().NewCallDir(Design.Seat, "app", "s-codex");
        string twoTask = Task(writeTwo, twoDir);
        string second = Roles.Apply(D(), writeTwo, File_("design.md", "## Sizes", "A phone first: 390 by 844.", "## Color", "Light, like paper.") + "DESIGN FOR: the board\nSURE: medium\n", twoDir);
        var both = Jobs();
        var bothNotes = notes;
        string page = Get("/designer").Content;
        Check(none.Contains(one) && none.Contains(two) && !none.Any(j => j.StartsWith("builder")) && noneNotes.Any(n => n.StartsWith("Nothing is built until each designer has written"))
              && oneTask.Contains("ONE OF 2 DESIGNS.") && first.StartsWith("ok (its design is written, to be compared with the other)") && !File.Exists(D().Rel("design.md"))
              && Text("designs/s-opus.md").StartsWith($"{Design.Written}: s-opus, ") && half.Contains(two) && !half.Contains(one) && !half.Any(j => j.StartsWith("builder"))
              && halfPage.Contains("s-opus has written its design, and it is the one built to. The other has not been written yet.")
              && twoTask.Contains("ONE OF 2 DESIGNS.") && !twoTask.Contains("s-opus.md") && second.StartsWith("ok (its design is written") && Text("designs/s-codex.md").Contains("Light, like paper.")
              && both.Contains(build1) && both.Contains(build2) && !both.Any(j => j.StartsWith(Design.Seat + " app"))
              && bothNotes.Any(n => n.StartsWith("2 designs of how the screens are to look are being compared (s-opus, s-codex), and the design of s-opus is the one built to until one is chosen"))
              && page.Contains("<b>2 designs are being compared</b>") && page.Contains("The design of s-codex") && page.Contains("Light, like paper.") && page.Contains("action=\"/design-choose\""),
            "where the designer seat holds several models each is called to write a design, apart from the others, and nothing is built until each has; " +
            "the designs are kept side by side and none is the one yet, the first is built to meanwhile, and the page shows each with a way to choose it");

        // 81. Built to each. The versions of one piece are given the designs in turn, so that what was built to each can be
        // looked at side by side. A version says what it draws, and its record says whose design it was built to.
        var b1 = new Job("builder", "tree/stage/marks", "s-opus", "v1");
        var b2 = new Job("builder", "tree/stage/marks", "s-opus", "v2");
        string b1Dir = D().NewCallDir("builder", "tree/stage/marks", "s-opus");
        string b1Task = Task(b1, b1Dir);
        string b2Dir = D().NewCallDir("builder", "tree/stage/marks", "s-opus");
        string b2Task = Task(b2, b2Dir);
        var marks = D().FindNode("tree/stage/marks")!;
        T.WriteText(Path.Combine(marks.CodeDir("v1"), "Marks.cs"), "// a mark\n");
        T.WriteText(Path.Combine(marks.CodeDir("v2"), "Marks.cs"), "// a mark\n");
        const string reply = "USED: Draw.Line\nNOT USED: NONE\nASSUMES: NONE\nFLAGS: NONE\nRAN: it ran\nCALLERS SEE: NOTHING\n";
        string built1 = Roles.Apply(D(), b1, "VERSION: stage/marks/v1\n" + reply + "ON SCREEN: a mark, as a cross or a ring\n", b1Dir);
        string built2 = Roles.Apply(D(), b2, "VERSION: stage/marks/v2\n" + reply + "ON SCREEN: NOTHING\n", b2Dir);
        string rec1 = Text("tree/stage/marks/versions/v1/version.md"), rec2 = Text("tree/stage/marks/versions/v2/version.md");
        string splitTask = Task(new Job("decomposer", "tree/stage", "s-opus"), D().NewCallDir("decomposer", "tree/stage", "s-opus"));
        string compareTask = Task(new Job("comparer", "tree/stage/marks", "s-opus"), D().NewCallDir("comparer", "tree/stage/marks", "s-opus"));
        Check(b1Task.Contains("s-opus.md, THE DESIGN THIS VERSION IS BUILT TO, written by s-opus") && !b1Task.Contains("s-codex.md")
              && b2Task.Contains("s-codex.md, THE DESIGN THIS VERSION IS BUILT TO, written by s-codex") && !b2Task.Contains("s-opus.md")
              && b1Task.Contains("ON SCREEN: end your reply with one more line") && built1.StartsWith("ok") && built2.StartsWith("ok")
              && rec1.Contains("\nON SCREEN: a mark, as a cross or a ring\n") && rec1.Contains($"\n{Design.BuiltTo}: s-opus\n") && rec2.Contains("\nON SCREEN: NOTHING\n") && !rec2.Contains(Design.BuiltTo)
              && splitTask.Contains("DESIGNS: 2 designs of how the screens are to look are being compared") && splitTask.Contains("SETS: 2 versions : one to each design that is being compared")
              && compareTask.Contains("says on its BUILT TO line whose design it was built to") && compareTask.Contains("Do not rank the versions by their design"),
            "while several designs are compared the versions of one piece are built to them in turn, each given one design and no other; a version's record says what it draws and whose design it was built to, " +
            "and one that draws nothing was built to none; the decomposer is told to plan a version to each design, and the comparer to picture each and not to rank by design");

        // 82. The choice. One design is chosen from what was built to each: by a model in the looks seat that wrote none
        // of them, or by the owner on the page. The pieces follow, and one the owner chose by hand stays.
        void Piece(string name, string evidence, string extra, params string[] builtTo)
        {
            var spec = new List<string> { $"PIECE: stage/{name}", "PURPOSE: Draw it.", $"SETS: {builtTo.Length} versions : one to each design", "STATE: chosen", $"CHOSEN: stage/{name}/v1" };
            if (evidence.Length > 0) spec.Add($"EVIDENCE: {evidence}");
            if (extra.Length > 0) spec.Add(extra);
            W($"tree/stage/{name}/spec.md", spec.ToArray());
            for (int i = 0; i < builtTo.Length; i++)
            {
                var record = new List<string> { $"VERSION: stage/{name}/v{i + 1}", "BUILT BY: s-opus", "RAN: it ran", $"ON SCREEN: {(builtTo[i].Length > 0 ? "it" : "NOTHING")}" };
                if (builtTo[i].Length > 0) record.Add($"{Design.BuiltTo}: {builtTo[i]}");
                W($"tree/stage/{name}/versions/v{i + 1}/version.md", record.ToArray());
            }
            if (evidence.Length == 0) return;
            W($"evidence/{evidence}/evidence.md", "# The versions were run.");
            for (int i = 0; i < builtTo.Length; i++) Bytes($"evidence/{evidence}/{name}-v{i + 1}.png", (byte)(60 + i));
        }
        Piece("marks", "E0011", "", "s-opus", "s-codex");
        Piece("list", "E0012", "", "s-opus", "s-codex");
        Piece("board", "E0013", "", "s-opus", "s-codex");
        Piece("bar", "E0014", "", "s-opus");
        Piece("hand", "E0015", "CHOSEN BY: Tester, 2026-12-01", "s-opus", "s-codex");
        Piece("quiet", "", "", "", "s-codex");
        var unjudged = Jobs();
        var unjudgedNotes = notes;
        W("roles.md", seats.Append("looks: s-opus").ToArray());
        var ownJudge = Jobs();
        W("roles.md", seats.Append("looks: s-far").ToArray());
        var judged = Jobs();
        var chooseJob = new Job(Looks.Seat, "app", "s-far", Design.Choose);
        string chooseDir = D().NewCallDir(Looks.Seat, "app", "s-far");
        string chooseTask = Task(chooseJob, chooseDir);
        string ownTask = Task(new Job(Looks.Seat, "app", "s-opus", Design.Choose), D().NewCallDir(Looks.Seat, "app", "s-opus"));
        string nobody = Post("/design-choose", ("model", "s-nobody")).Content;
        string chose = Roles.Apply(D(), chooseJob, "CHOOSE: s-codex\nWHY: its marks can be told apart on a phone\nSURE: medium\n", chooseDir);
        string chosen = Text("design.md"), chosenPage = Get("/designer").Content;
        var followed = Jobs();
        string barDir = D().NewCallDir("builder", "tree/stage/bar", "s-opus");
        string barTask = Task(new Job("builder", "tree/stage/bar", "s-opus", "v2"), barDir);
        Check(!unjudged.Any(j => j.StartsWith(Looks.Seat)) && unjudgedNotes.Any(n => n.Contains("4 pieces were built to more than one of them, and no model in the looks seat wrote none of them."))
              && !ownJudge.Any(j => j.StartsWith("looks app")) && judged.Contains(choose) && ownTask.Contains("s-opus wrote one of the designs, so it does not choose between them.")
              && chooseTask.Contains("CHOOSING BETWEEN 2 DESIGNS") && chooseTask.Contains("s-codex.md, THE DESIGN OF s-codex. To choose it, reply CHOOSE: s-codex")
              && chooseTask.Contains("stage/marks: stage/marks/v1 to the design of s-opus (the version chosen now), stage/marks/v2 to the design of s-codex")
              && chooseTask.Contains("/evidence/E0011/marks-v2.png") && chooseTask.Contains("You write no files.") && nobody.Contains("There is no design by s-nobody.")
              && chose.StartsWith("ok (The design of s-codex is the one to build to now. Chosen in its place, since a version built to it was there: ")
              && chose.Contains("stage/marks") && chose.Contains("stage/list") && chose.Contains("stage/board") && chose.Contains("Built again to it: stage/bar.")
              && chosen.StartsWith($"{Design.Written}: s-codex, ") && chosen.Contains($"\n{Design.ChosenBy}: looks (s-far), ")
              && chosen.Contains(", from 2 designs : its marks can be told apart on a phone\n\n## Sizes\nA phone first: 390 by 844.\n")
              && Line("tree/stage/marks/spec.md", "CHOSEN") == "stage/marks/v2" && Line("tree/stage/marks/spec.md", "CHOSEN BY").StartsWith("looks (s-far), ")
              && Line("tree/stage/bar/spec.md", "STATE") == "bound" && Text("tree/stage/bar/versions/v1/version.md").Contains("SUPERSEDED: it was built to a design that was not chosen")
              && Line("tree/stage/hand/spec.md", "CHOSEN") == "stage/hand/v1" && Line("tree/stage/quiet/spec.md", "CHOSEN") == "stage/quiet/v1" && Line("tree/stage/quiet/spec.md", "STATE") == "chosen"
              && !Design.Open(D()) && !followed.Contains(choose) && followed.Contains("builder tree/stage/bar v2 [s-opus]") && Design.Looker(D())?.Name == "s-opus"
              && barTask.Contains("design.md, how the application's screens are to look") && T.ReadText(Path.Combine(barDir, Design.BuiltToFile)).Trim() == "s-codex"
              && chosenPage.Contains("It was chosen from several: looks (s-far), ") && chosenPage.Contains("A model in the designer seat wrote this (s-codex"),
            "one of several designs is chosen from what was built to each, by a model in the looks seat that wrote none of them, once enough pieces show more than one; " +
            "it becomes the design and says who chose it and why; a piece whose chosen version was built to another design takes its version built to this one, or is built again to it, " +
            "and a version the owner chose by hand, or one that draws nothing, stays");

        // 83. Afterwards, and the owner's own choice. A piece whose comparison ends after the design was chosen follows it,
        // and one that anybody chose by hand since then does not. The owner chooses a design on the page at any time.
        Piece("late", "E0016", "", "s-opus", "s-codex");
        Piece("since", "E0017", $"CHOSEN BY: looks (s-far), {DateTime.Now:yyyy-MM-dd}", "s-opus", "s-codex");
        var (lateTaken, _) = Design.Follow(D());
        string lateChose = Line("tree/stage/late/spec.md", "CHOSEN"), sinceChose = Line("tree/stage/since/spec.md", "CHOSEN");
        File.Delete(D().Rel("design.md"));
        bool openAgain = Design.Open(D());
        var owners = Post("/design-choose", ("model", "s-opus"));
        string ownersPage = Get(owners.Location ?? "/").Content, ownersDesign = Text("design.md");
        Check(lateTaken.SequenceEqual(new[] { "stage/late" }) && lateChose == "stage/late/v2" && sinceChose == "stage/since/v1" && openAgain
              && owners.Location == "/designer?done=APP.told" && ownersPage.Contains("The design of s-opus is the one to build to now.")
              && ownersDesign.StartsWith($"{Design.Written}: s-opus, ") && ownersDesign.Contains($"\n{Design.ChosenBy}: Tester, ") && ownersDesign.Contains("\n\n## Sizes\nA desk: 1280 by 800.\n")
              && Line("tree/stage/marks/spec.md", "CHOSEN") == "stage/marks/v1" && Line("tree/stage/marks/spec.md", "CHOSEN BY").StartsWith("Tester, ")
              && Line("tree/stage/hand/spec.md", "CHOSEN") == "stage/hand/v1" && Last("chose the design of s-opus"),
            "a piece whose comparison chose a version after the design was chosen follows the design, and one that was chosen by hand since then is left as it was chosen; " +
            "the owner chooses one of several designs on the page at any time, it says that they chose it, and the pieces follow as they do for a model's choice");

        // 91. A model that leaves the seat. A design belongs to a model in the seat: where roles.md no longer names its
        // model, the design is set aside and is not compared, and a model that came into the seat writes its own.
        File.Delete(D().Rel("design.md"));
        int shownBefore = Design.ShownInSeveral(D(), D().Nodes()).Count;
        W("roles.md", seats.Where(s => !s.StartsWith("designer:")).Append("designer: s-opus, s-far").ToArray());
        var leftAtOnce = Design.Candidates(D());
        var setAside = Design.SetAsideLeft(D());
        bool ledgerSays = Last("set aside: s-codex no longer holds the designer seat");
        var again = Design.SetAsideLeft(D());
        var afterLeft = Jobs();
        Check(shownBefore > 0 && leftAtOnce.SequenceEqual(new[] { "s-opus" }) && setAside.SequenceEqual(new[] { "s-codex" }) && again.Count == 0 && ledgerSays
              && !File.Exists(D().Rel("designs/s-codex.md")) && Text("designs/left/s-codex.md").Contains("Light, like paper.") && Text("designs/s-opus.md").Contains("A desk: 1280 by 800.")
              && Design.Candidates(D()).SequenceEqual(new[] { "s-opus" }) && !Design.Open(D()) && Design.ShownInSeveral(D(), D().Nodes()).Count == 0
              && afterLeft.Contains("designer app design [s-far]") && !afterLeft.Contains(one) && !afterLeft.Any(j => j.StartsWith("looks app")),
            "a design belongs to a model in the designer seat: where roles.md no longer names its model the design is set aside in a folder of its own, at once and one time only, " +
            "it is no longer compared or built to, what was built to it is not counted, and a model that came into the seat is called to write its own");
    }
}
