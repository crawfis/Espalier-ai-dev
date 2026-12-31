namespace Espalier;

/// <summary>The designer seat: the design is written before anything is built, and whole screens are looked at once the application is assembled.</summary>
static partial class SelfCheck
{
    static void Designed(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "designed"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        void Bytes(string file, params byte[] bytes)
        {
            string path = Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
        App D() => new(espalier, home);
        string[] seats = { "owner: Tester", "framer: s-opus", "decomposer: s-opus", "builder: s-opus", "comparer: s-opus", "stand-in: s-opus", "ask: nothing", "hold: repair, cataloger" };
        W("app.md", "APP: designed", "PACK: ../pack", "CODE: code");
        W("description.md", "A game with a board, and a list of games to choose from.");
        W("roles.md", seats);
        W("frame.md", "## Purpose", "1. STATED: \"A game with a board.\"");
        W("survey.md", "# Survey");
        W("outfit.md", "# Outfit", "AFTER SURVEY: yes");
        W("architecture.md", "# Architecture", "## Layers", "LAYER: view : (screen) what is drawn", "## Systems", "SYSTEM: stage : LAYER view : draws the board and the list");
        W("tree/spec.md", "PIECE: designed", "PURPOSE: Play the game.", "USES: piece stage", "STATE: chosen", "CHOSEN: designed/v1", "EXAMINED: designed/v1 E0002 faults 0");
        W("tree/versions/v1/version.md", "VERSION: designed/v1", "BUILT BY: s-opus", "RAN: it ran");
        W("tree/stage/spec.md", "PIECE: stage", "LAYER: view", "PURPOSE: Draw the board.", "USES: piece stage/marks", "STATE: chosen", "CHOSEN: stage/v1");
        W("tree/stage/versions/v1/version.md", "VERSION: stage/v1", "BUILT BY: s-opus", "RAN: it drew");
        W("tree/stage/marks/spec.md", "PIECE: stage/marks", "PURPOSE: Draw a mark.", "STATE: bound");
        W("evidence/E0002/evidence.md", "# The application was tried.");
        Bytes("evidence/E0002/home.png", 50);
        Bytes("evidence/E0002/home-phone.png", 51);
        W("ledger.md", "2026-12-01T08:00:00-05:00 | builder | s-opus | stage |  | 0 | ok");

        var runs = new PageRuns();
        (string Status, string Type, string Content, string? Location) Get(string at) => Ask.Respond(D(), "GET", at, "", "tok", runs);
        (string Status, string Type, string Content, string? Location) Post(string at, params (string Name, string Value)[] form) =>
            Ask.Respond(D(), "POST", at, string.Join("&", form.Prepend((Name: "token", Value: "tok")).Select(f => $"{f.Name}={Uri.EscapeDataString(f.Value)}")), "tok", runs);
        string Text(string file) => File.Exists(D().Rel(file)) ? T.ReadText(D().Rel(file)).Replace("\r\n", "\n") : "";
        bool Last(string says) => T.Read(D().Rel("ledger.md")).Last(l => l.Length > 0).EndsWith(says);
        string Had(string page) => System.Text.RegularExpressions.Regex.Match(page, "name=\"had\" value=\"([^\"]*)\"").Groups[1].Value;
        var notes = new List<string>();
        List<string> Jobs() { notes = new(); return Flow.Ready(D(), notes).Select(j => j.ToString()).ToList(); }
        var write = new Job(Design.Seat, "app", "s-opus", Design.Write);
        var review = new Job(Design.Seat, "tree", "s-opus", Design.Review);
        const string build = "builder tree/stage/marks v1 [s-opus]", design = "designer app design [s-opus]", look = "designer tree review [s-opus]";

        // 76. The designer seat. Nobody holds it unless roles.md says so. A model that holds it writes the design once it is
        // known what the application is built with, and nothing is built until it has.
        var unheld = Jobs();
        string unheldPage = Get("/designer").Content;
        W("roles.md", seats.Append("designer: s-opus").ToArray());
        var held = Jobs();
        var heldNotes = notes;
        string designDir = D().NewCallDir(Design.Seat, "app", "s-opus");
        string designTask = Roles.Prepare(D(), write, designDir).Message;
        Check(unheld.Contains(build) && !unheld.Any(j => j.StartsWith(Design.Seat)) && unheldPage.Contains("Nothing is written, so each builder picks its own sizes and colors.")
              && held.Contains(design) && !held.Contains(build) && !held.Contains(look) && heldNotes.Any(n => n.StartsWith("Nothing is built until the designer has written"))
              && designTask.Contains("NO DESIGN is written yet.") && designTask.Contains("frame.md, what is being built and why") && designTask.Contains("outfit.md, what the application is built with")
              && designTask.Contains("_out/design.md, and no other file") && Get("/designer").Content.Contains("<b>s-opus</b> writes it once it is known what the application is built with"),
            "nobody holds the designer seat unless roles.md says so; a model that holds it is called to write the design once it is known what the application is built with, " +
            "it is given the owner's words, the frame and the outfit, and nothing is built until the design is written");

        // 77. The design. What the model wrote says so until the owner saves it. Then it is the owner's, and no model writes
        // over it. Whoever builds or tries what a person sees is given it.
        string wrote = Roles.Apply(D(), write, File_("design.md", "## Sizes", "A desk: 1280 by 800. A phone: 390 by 844.", "## Type", "Ordinary text is 16.") + "DESIGN FOR: the board and the list of games\nSURE: medium\n", designDir);
        string designFile = Text("design.md"), written = Get("/designer").Content;
        var after = Jobs();
        string builderTask = Roles.Prepare(D(), new Job("builder", "tree/stage/marks", "s-opus", "v1"), D().NewCallDir("builder", "tree/stage/marks", "s-opus")).Message;
        string examinerTask = Roles.Prepare(D(), new Job("examiner", "tree/stage", "s-opus"), D().NewCallDir("examiner", "tree/stage", "s-opus")).Message;
        var stale = Post("/design", ("text", "## Sizes\nAny."), ("had", "0000"));
        string untouched = Text("design.md");
        var saved = Post("/design", ("text", "## Sizes\r\nA desk: 1440 by 900."), ("had", Had(written)));
        string mine = Get(saved.Location ?? "/").Content;
        bool kept = !Design.Take(D(), "## Sizes\nTiny.", "s-codex") && !Text("design.md").Contains("Tiny");
        string again = "";
        try { Roles.Prepare(D(), write, D().NewCallDir(Design.Seat, "app", "s-opus")); } catch (EspalierError e) { again = e.Message; }
        Check(wrote.StartsWith("ok (the design is written)") && designFile.StartsWith($"{Design.Written}: s-opus, ") && designFile.Contains("\n\n## Sizes\nA desk: 1280 by 800. A phone: 390 by 844.\n")
              && written.Contains("A model in the designer seat wrote this (s-opus") && written.Contains("A desk: 1280 by 800.") && after.Contains(build) && !after.Contains(design)
              && builderTask.Contains("design.md, how the application's screens are to look") && builderTask.Contains("written by a model in the designer seat") && builderTask.Contains("Build to it where this piece shows something on a screen")
              && examinerTask.Contains("Take a picture of each whole screen at each size it names, and name no fault from it")
              && stale.Content.Contains("The design was changed by something else since this page was drawn") && stale.Content.Contains(">## Sizes\nAny.</textarea>") && untouched == designFile
              && saved.Location == "/designer?done=APP.told" && mine.Contains("Saved. It is yours now") && mine.Contains("This is your own.") && Text("design.md") == "## Sizes\nA desk: 1440 by 900.\n"
              && Last("changed the design") && kept && again.Contains("no model writes over it"),
            "the design a model wrote says so until the owner saves it, then it is the owner's and no model writes over it; one changed since the page was drawn is not written over, " +
            "and the roles that build and try what a person sees are given it");

        // 78. Whole screens. Once an assembled version has been examined, the designer looks at the pictures its trial
        // left, once. What it finds weak is a report for the owner, five at most, and nothing is built from one.
        string reviewDir = D().NewCallDir(Design.Seat, "tree", "s-opus");
        string reviewTask = Roles.Prepare(D(), review, reviewDir).Message;
        string silent = Roles.Apply(D(), review, "SURE: low\n", D().NewCallDir(Design.Seat, "tree", "s-opus"));
        int issuesBefore = D().Issues().Count;
        string reported = Roles.Apply(D(), review,
            "REPORT: the board, at the top | the line that says whose turn it is is 9 high | make it 16. | home-phone.png\nREPORT: the list of games | every card looks the same | give each game its own mark\n" +
            string.Join("", Enumerable.Range(3, 5).Select(i => $"REPORT: screen {i} | it is weak | mend it\n")) + "NOT SEEN: a sound\nSURE: medium\n", reviewDir);
        var made = D().Issues().Skip(issuesBefore).ToList();
        string record = Text("tree/versions/v1/version.md");
        string twice = Roles.Apply(D(), review, "REPORT: NONE\n", reviewDir);
        var seen = Jobs();
        Check(after.Contains(look) && reviewTask.Contains("LOOKING AT: designed/v1") && reviewTask.Contains("/evidence/E0002/home-phone.png") && reviewTask.Contains("You write no files.")
              && reviewTask.Contains("design.md, how the application's screens are to look") && reviewTask.Contains("the owner's own") && silent.StartsWith("unusable: no REPORT line")
              && reported.StartsWith("ok (5 reported for the owner to take up or drop: ") && reported.Contains("2 more were left out, since 5 is the most for one look")
              && made.Count == 5 && made.All(i => i.Reported && i.Finder == "s-opus" && i.Evidence == "E0002" && T.Get(i.L, "SEEN ON") == "designed/v1")
              && made[0].About == "the board, at the top: the line that says whose turn it is is 9 high. To mend it: make it 16. Seen in home-phone.png."
              && (T.Get(made[0].L, "FOUND BY") ?? "").StartsWith("designer (s-opus, ") && record.Contains($"\n{Design.Saw}: ") && record.Contains($" : {made[0].Id}, {made[1].Id}, ")
              && twice.StartsWith("ok (set aside: this version was looked at already)") && D().Issues().Count == issuesBefore + 5 && !seen.Any(j => j.StartsWith(Design.Seat))
              && Get("/now").Content.Contains("5 reported by others for an owner to take up"),
            "once an assembled version has been examined, a model in the designer seat is given the pictures its trial left, once; what it finds weak is kept as reports for the owner, five at most, " +
            "each with the version and the evidence it was seen in, and no report is made twice");

        // 79. The owner takes a report up or drops it, and the next look is told which. A build that was kept is looked at
        // though the application waits to be published. Where nothing is shown on a screen, the designer is not asked again.
        string taken = Owner.DecideIssue(D(), made[0].Id, "weigh", "", "Tester");
        string dropped = Owner.DecideIssue(D(), made[1].Id, "drop", "", "Tester");
        W("tree/spec.md", "PIECE: designed", "PURPOSE: Play the game.", "USES: piece stage", "STATE: bound");
        W("tree/versions/v2/version.md", "VERSION: designed/v2", "BUILT BY: s-opus", "RAN: it ran", $"{Flow.Kept}: 2026-12-02T08:00:00-05:00 : it was examined (E0005) and nothing was left to fix; 0 issues were kept for later");
        W("evidence/E0005/evidence.md", "# The application was tried again.");
        var bare = Jobs();
        var bareNotes = notes;
        Bytes("evidence/E0005/home.png", 52);
        var keptBuild = Jobs();
        string nextDir = D().NewCallDir(Design.Seat, "tree", "s-opus");
        string nextTask = Roles.Prepare(D(), review, nextDir).Message;
        string none = Roles.Apply(D(), review, "REPORT: NONE\nNOT SEEN: NONE\nSURE: high\n", nextDir);
        File.Delete(D().Rel("design.md"));
        string nothingDir = D().NewCallDir(Design.Seat, "app", "s-opus");
        string nothing = Roles.Apply(D(), write, "DESIGN FOR: NONE, it only prints a report\nSURE: high\n", nothingDir);
        W("tree/versions/v3/version.md", "VERSION: designed/v3", "BUILT BY: s-opus", "RAN: it ran", $"{Flow.Kept}: 2026-12-03T08:00:00-05:00 : it was examined (E0005) and nothing was left to fix; 0 issues were kept for later");
        var quiet = Jobs();
        string nothingPage = Get("/designer").Content, nothingFile = Text("design.md");
        bool noDesign = !Design.Has(D());
        // Where the seat holds two models, what was built to the design of one is looked at by the other.
        Design.Take(D(), "## Sizes\nA desk.", "s-opus");
        W("roles.md", seats.Append("designer: s-opus, s-codex").ToArray());
        var two = Jobs();
        string twoPage = Get("/designer").Content;
        W("roles.md", seats.Append("designer: s-opus").ToArray());
        Check(taken.Contains("taken up") && dropped.Contains("dropped") && !bare.Contains(look) && bareNotes.Any(n => n.StartsWith("The designer has nothing to look at: the trial of designed/v2 left no pictures"))
              && keptBuild.Contains(look) && nextTask.Contains("LOOKING AT: designed/v2") && nextTask.Contains($"{made[1].Id} (the owner dropped it)") && nextTask.Contains($"{made[0].Id} (the owner took it up: found)")
              && nextTask.Contains($"{made[2].Id} (waits for the owner)") && none.StartsWith("ok (nothing to report)") && Text("tree/versions/v2/version.md").Contains("nothing reported")
              && nothing.StartsWith("ok (nothing here is shown on a screen, so there is no design)") && nothingFile.Contains($"\n{Design.Nothing}: it only prints a report\n") && noDesign
              && !quiet.Any(j => j.StartsWith(Design.Seat)) && nothingPage.Contains("The designer said that nothing here is shown on a screen: it only prints a report")
              && Design.Take(D(), "## Sizes\nA desk.", "s-opus") && Design.Has(D()) && Jobs().Contains(look) && two.Contains("designer tree review [s-codex]") && !two.Contains(look)
              && twoPage.Contains("s-opus wrote the design that is built to, so what is built to it is looked at by another model."),
            "a report is the owner's to take up or to drop, and the next look is told which; a build that was kept is looked at while the application waits to be published, and not where its trial left no pictures; " +
            "where the seat holds two models, what was built to the design of one is looked at by the other; " +
            "where the designer says nothing is shown on a screen, that is kept and it is not asked again");
    }
}
