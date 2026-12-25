namespace Espalier;

/// <summary>How it looks: the rubric, a piece's versions side by side, and the owner's verdict in their own words.</summary>
static partial class SelfCheck
{
    static void LookedAt(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "looked"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        void Bytes(string file, params byte[] bytes)
        {
            string path = Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
        App D() => new(espalier, home);
        W("app.md", "APP: looked", "PACK: ../pack", "CODE: code");
        W("description.md", "A game with a board, and sparks when a mark lands.");
        W("roles.md", "owner: Tester", "framer: s-opus", "decomposer: s-opus", "builder: s-opus", "comparer: s-opus", "stand-in: s-opus", "ask: nothing", "hold: repair, cataloger");
        W("architecture.md", "# Architecture", "## Layers", "LAYER: view : (screen) what is drawn", "## Systems", "SYSTEM: stage : LAYER view : draws the board and what moves on it");
        W("tree/spec.md", "PIECE: looked", "PURPOSE: Play the game.", "USES: piece stage", "STATE: chosen", "CHOSEN: looked/v1", "EXAMINED: looked/v1 E0002 faults 0");
        W("tree/versions/v1/version.md", "VERSION: looked/v1", "BUILT BY: s-opus", "RAN: it ran");
        W("tree/stage/spec.md", "PIECE: stage", "LAYER: view", "PURPOSE: Draw the board.", "USES: piece stage/effects", "STATE: chosen", "CHOSEN: stage/v1");
        W("tree/stage/versions/v1/version.md", "VERSION: stage/v1", "BUILT BY: s-opus", "RAN: it drew");
        W("tree/stage/effects/spec.md", "PIECE: stage/effects", "PURPOSE: Show a burst where a mark lands.", "LEAVES OPEN: how a burst looks", "EVIDENCE: E0001", "STATE: chosen", "CHOSEN: stage/effects/v1");
        foreach (int v in new[] { 1, 2 }) W($"tree/stage/effects/versions/v{v}/version.md", $"VERSION: stage/effects/v{v}", "BUILT BY: s-opus", "RAN: it burst");
        // A comparison took a recording and a picture of each version, and one picture of no one version. A trial took one of the application.
        W("evidence/E0001/evidence.md", "# The two versions burst.");
        foreach (int v in new[] { 2, 1 })
        {
            W($"evidence/E0001/burst-v{v}.frames/frames.md", $"SHOWS: Version {v} bursts.", "EVERY: 50 ms");
            Bytes($"evidence/E0001/burst-v{v}.frames/1.png", (byte)(10 + v));
            Bytes($"evidence/E0001/burst-v{v}.frames/2.png", (byte)(20 + v));
            Bytes($"evidence/E0001/board-v{v}.png", (byte)(30 + v));
        }
        Bytes("evidence/E0001/plain.png", 40);
        // A second piece with no parts, for the model that looks in the owner's place: two versions, a picture of each and a recording of one.
        W("tree/stage/marks/spec.md", "PIECE: stage/marks", "PURPOSE: Draw a mark.", "EVIDENCE: E0003", "STATE: chosen", "CHOSEN: stage/marks/v1");
        foreach (int v in new[] { 1, 2 }) W($"tree/stage/marks/versions/v{v}/version.md", $"VERSION: stage/marks/v{v}", "BUILT BY: s-opus", "RAN: it marked");
        W("evidence/E0003/evidence.md", "# Two marks.");
        foreach (int v in new[] { 1, 2 }) Bytes($"evidence/E0003/marks-v{v}.png", (byte)(60 + v));
        W("evidence/E0003/drop-v2.frames/frames.md", "SHOWS: A mark drops.", "EVERY: 50 ms");
        foreach (int i in new[] { 1, 2 }) Bytes($"evidence/E0003/drop-v2.frames/{i}.png", (byte)(70 + i));
        Bytes("evidence/E0001/v2-held.png", 41);
        W("evidence/E0002/evidence.md", "# The application was tried.");
        Bytes("evidence/E0002/home.png", 50);
        W("ledger.md", "2026-12-01T08:00:00-05:00 | builder | s-opus | stage/effects |  | 0 | ok");

        var runs = new PageRuns();
        (string Status, string Type, string Content, string? Location) Get(string at) => Ask.Respond(D(), "GET", at, "", "tok", runs);
        (string Status, string Type, string Content, string? Location) Post(string at, params (string Name, string Value)[] form) =>
            Ask.Respond(D(), "POST", at, string.Join("&", form.Prepend((Name: "token", Value: "tok")).Select(f => $"{f.Name}={Uri.EscapeDataString(f.Value)}")), "tok", runs);
        string Line(string file, string label) => T.Get(T.Read(D().Rel(file)), label) ?? "";
        string Text(string file) => File.Exists(D().Rel(file)) ? T.ReadText(D().Rel(file)).Replace("\r\n", "\n") : "";
        bool Last(string says) => T.Read(D().Rel("ledger.md")).Last(l => l.Length > 0).EndsWith(says);
        string Was(string page) => System.Text.RegularExpressions.Regex.Match(page, "name=\"was\" value=\"([^\"]*)\"").Groups[1].Value;

        // 58. The rubric. A framer drafts one where there is none, and it says so until the owner saves it. Then it is the
        // owner's, no draft replaces it, and the roles that build or try what a person sees are given it.
        string framerTask = Roles.Prepare(D(), new Job("framer", "app", "s-opus"), D().NewCallDir("framer", "app", "s-opus")).Message;
        string none = Get("/looks").Content;
        string framed = Roles.Apply(D(), new Job("framer", "app", "s-opus"),
            File_("frame.md", "## Purpose", "1. STATED: \"A game with a board.\"") + File_("rubric.md", "quick: a burst is over before the next move | it holds the game up") +
            "STATEMENTS: 1 stated, 0 proposed, 0 answered\nPOINTS: NONE\n", D().NewCallDir("framer", "app", "s-opus"));
        string drafted = Get("/looks").Content, draftFile = Text("rubric.md");
        var stale = Post("/rubric", ("text", "slow: never"), ("was", "0000"));
        string untouched = Text("rubric.md");
        var saved = Post("/rubric", ("text", "quick: a burst is over before the next move | it holds the game up\r\n# a note\r\nreadable: whose turn it is shows at a glance"), ("was", Was(drafted)));
        string mine = Get(saved.Location ?? "/").Content;
        bool kept = !Looks.TakeDraft(D(), "loud: everything shakes", "s-codex") && !Text("rubric.md").Contains("loud");
        string builderTask = Roles.Prepare(D(), new Job("builder", "tree/stage/effects", "s-opus", "v3"), D().NewCallDir("builder", "tree/stage/effects", "s-opus")).Message;
        string comparerTask = Roles.Prepare(D(), new Job("comparer", "tree/stage/effects", "s-opus"), D().NewCallDir("comparer", "tree/stage/effects", "s-opus")).Message;
        string framerLater = Roles.Prepare(D(), new Job("framer", "app", "s-opus", "revise"), D().NewCallDir("framer", "app", "s-opus")).Message;
        Check(framerTask.Contains("NO RUBRIC is written yet") && none.Contains("Nothing is written yet. Name a few qualities") && none.Contains("action=\"/rubric\"") && framed.StartsWith("ok")
              && draftFile.StartsWith($"{Looks.Drafted}: s-opus, ") && drafted.Contains("These were drafted by a model (s-opus") && drafted.Contains("<dt>quick</dt><dd>a burst is over before the next move<br><span class=\"hint\">Not: it holds the game up</span></dd>")
              && stale.Content.Contains("was changed by something else since this page was drawn") && stale.Content.Contains(">slow: never</textarea>") && untouched == draftFile
              && saved.Location == "/looks?done=APP.told" && mine.Contains("Saved: 2 qualities.") && mine.Contains("<dt>readable</dt>") && !mine.Contains("drafted by a model") && !Text("rubric.md").Contains(Looks.Drafted)
              && Last("changed the rubric") && kept && Looks.Qualities(D()).Count == 2
              && builderTask.Contains("rubric.md, how the owner wants the application to look and feel") && builderTask.Contains("Build toward it") && comparerTask.Contains("Do not rank the versions by them")
              && framerLater.Contains("do not write it again") && !framerLater.Contains("NO RUBRIC"),
            "the rubric names how the owner wants it to look: a framer drafts one where there is none, it says a model wrote it until the owner saves it, no draft replaces the owner's own, " +
            "one changed since the page was drawn is not written over, and the roles that build and compare are given it");

        // 59. A piece's versions side by side: one row for each thing shown, the versions in order, each with where it
        // stands. A picture that names no version has a row of its own, and one from a trial is of the version tried.
        string before = string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}calls{Path.DirectorySeparatorChar}")).OrderBy(f => f, StringComparer.Ordinal).Select(f => f + File.ReadAllText(f)));
        string list = Get("/looks").Content, side = Get("/looks/stage/effects").Content, whole = Get("/looks/tree").Content, piece = Get("/pieces/stage/effects").Content;
        int board = side.IndexOf("<h2>board</h2>", StringComparison.Ordinal), burst = side.IndexOf("<h2>burst</h2>", StringComparison.Ordinal), plain = side.IndexOf("<h2>plain</h2>", StringComparison.Ordinal);
        int v1 = side.IndexOf("<b>burst-v1</b> Version 1 bursts.", StringComparison.Ordinal), v2 = side.IndexOf("<b>burst-v2</b> Version 2 bursts.", StringComparison.Ordinal);
        string after = string.Join("\n", Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}calls{Path.DirectorySeparatorChar}")).OrderBy(f => f, StringComparer.Ordinal).Select(f => f + File.ReadAllText(f)));
        string now = Get("/now").Content;
        Check(list.Contains("<h2>To look at</h2>") && list.Contains("<a href=\"/looks/stage/effects\">stage/effects</a> <span class=\"hint\">2 recordings, 4 pictures, 2 versions") && list.Contains("<a href=\"/looks/tree\">looked</a>")
              && !list.Contains("<h2>Looked at</h2>") && now.Contains("3 pieces have pictures or recordings you have not given a verdict on") && piece.Contains("href=\"/looks/stage/effects\">See its versions side by side, and give your verdict</a>")
              && board > 0 && board < burst && burst < plain && side.IndexOf("<h2>held</h2>", StringComparison.Ordinal) is var held && held > burst && held < plain && v1 > burst && v1 < v2 && side.Contains("<div class=\"side\">") && side.Contains("<b>v1</b> <span class=\"hint\">chosen</span>")
              && side.Contains("<b>v2</b> <span class=\"hint\">built, not chosen</span>") && side.Contains("<b>no one version</b>") && side.Contains("src=\"data:image/png;base64,Hw==\"") && side.Contains("Play them all from the start together")
              && side.Contains("<dt>quick</dt>") && side.Contains("name=\"version\" value=\"v1\" checked> v1, chosen now") && side.Contains("name=\"saw\" value=\"E0001\"")
              && whole.Contains("<h2>home</h2>") && whole.Contains("<b>v1</b> <span class=\"hint\">chosen</span>") && Get("/looks/nothing").Content.Contains("There is no piece nothing here.") && before == after,
            "the pictures and recordings of a piece's versions are side by side, a row for each thing shown and the versions in order with where each stands, wherever in its name a picture says its version, the rubric is beside them, " +
            "the front says how many pieces wait to be looked at, and looking writes nothing");

        // 60. The verdict. The owner's words are kept as typed, the version they pick is chosen by hand, and the piece no
        // longer waits to be looked at. Nothing is recorded where they said nothing.
        var empty = Post("/verdict", ("piece", "tree/stage/effects"), ("version", "v1"), ("words", ""), ("saw", "E0001"));
        var chose = Post("/verdict", ("piece", "tree/stage/effects"), ("version", "v2"), ("words", "The second is quicker.\r\nKeep the glow of the first."), ("saw", "E0001"));
        string told = Get(chose.Location ?? "/").Content, verdicts = Text("tree/stage/effects/verdicts.md"), listed = Get("/looks").Content;
        Check(empty.Content.Contains("Choose a version, or say what you think of it. Nothing was recorded.") && chose.Location == "/looks/stage/effects?done=APP.told"
              && told.Contains("Your verdict on stage/effects is kept, in your words.") && told.Contains("stage/effects/v2 is now the chosen version of stage/effects.")
              && verdicts.StartsWith("VERDICT 1\nBY: Tester    ON: ") && verdicts.Contains("\nCHOSE: stage/effects/v2\nSAW: E0001\nAS TYPED: The second is quicker. Keep the glow of the first.\n") && !verdicts.Contains("VERDICT 2")
              && Line("tree/stage/effects/spec.md", "CHOSEN") == "stage/effects/v2" && Line("tree/stage/effects/spec.md", "CHOSEN BY").StartsWith("Tester, ")
              && told.Contains("<h2>What you said of it</h2>") && told.Contains("chose stage/effects/v2.</span> The second is quicker. Keep the glow of the first.") && told.Contains("value=\"v2\" checked> v2, chosen now")
              && listed.Contains("<h2>Looked at</h2>") && listed.IndexOf("<h2>Looked at</h2>", StringComparison.Ordinal) < listed.IndexOf("/looks/stage/effects\"", StringComparison.Ordinal)
              && listed.Contains("Your last verdict") && Get("/now").Content.Contains("2 pieces have pictures or recordings you have not given a verdict on") && Last("verdict 1: stage/effects/v2"),
            "the owner's verdict is kept in their own words beside the piece, the version they pick is chosen by hand, the piece no longer waits to be looked at, and nothing is recorded where they said nothing");

        // 61. A verdict that has the piece built again. It needs words, they reach whoever writes the spec again, and the
        // next builder is given every verdict, the oldest first.
        var silent = Post("/verdict", ("piece", "tree/stage/effects"), ("version", "v2"), ("again", "yes"), ("words", " "), ("saw", "E0001"));
        var again = Post("/verdict", ("piece", "tree/stage/effects"), ("version", "v2"), ("again", "yes"), ("words", "Sparks should fall, not fly."), ("saw", "E0001"));
        string said = Get(again.Location ?? "/").Content;
        verdicts = Text("tree/stage/effects/verdicts.md");
        var twice = Post("/verdict", ("piece", "tree/stage/effects"), ("again", "yes"), ("words", "And slower."), ("saw", "E0001"));
        string task = Roles.Prepare(D(), new Job("builder", "tree/stage/effects", "s-opus", "v3"), D().NewCallDir("builder", "tree/stage/effects", "s-opus")).Message;
        int first = task.IndexOf("chose stage/effects/v2: The second is quicker. Keep the glow of the first.", StringComparison.Ordinal);
        Check(silent.Content.Contains("Say what should be different") && again.Location == "/looks/stage/effects?done=APP.told" && said.Contains("stage/effects: stale.") && said.Contains("Whoever builds it is given what you said.")
              && verdicts.Contains("VERDICT 2\n") && verdicts.Contains("\nCHOSE: stage/effects/v2\nBUILD AGAIN: yes\nSAW: E0001\nAS TYPED: Sparks should fall, not fly.\n") && !verdicts.Contains("VERDICT 3")
              && Line("tree/stage/effects/spec.md", "STATE") == "stale" && Line("tree/stage/effects/spec.md", "STALE BECAUSE") == "Sparks should fall, not fly."
              && twice.Content.Contains("is already waiting to be built again") && said.Contains("It is waiting to be built again already.") && !said.Contains("name=\"again\"")
              && task.Contains("WHAT THE OWNER SAID WHEN THEY LOOKED AT THIS PIECE") && first > 0 && task.IndexOf("chose stage/effects/v2 and had it built again: Sparks should fall, not fly.", StringComparison.Ordinal) > first,
            "a verdict can have the piece built again: it needs the owner's words, they reach whoever writes its spec again, a piece that already waits is not sent back twice, " +
            "and the next builder is given every verdict, the oldest first");

        // 62. The looks seat. Nobody holds it unless roles.md says so. A model that holds it is called for each chosen piece
        // with pictures nobody gave a verdict on, and is given the rubric, the versions and the pictures by their paths.
        bool unheld = Flow.Ready(D(), new List<string>()).All(j => j.Role != Looks.Seat) && Get("/looks").Content.Contains("You, and nobody in your place.");
        File.AppendAllText(D().Rel("roles.md"), "looks: s-opus\n");
        var due = Flow.Ready(D(), new List<string>()).Where(j => j.Role == Looks.Seat).Select(j => $"{j.Target} {j.Model}").OrderBy(x => x, StringComparer.Ordinal).ToList();
        string marksDir = D().NewCallDir(Looks.Seat, "tree/stage/marks", "s-opus");
        string looksTask = Roles.Prepare(D(), new Job(Looks.Seat, "tree/stage/marks", "s-opus"), marksDir).Message;
        string refused = "";
        try { Roles.Prepare(D(), new Job(Looks.Seat, "tree/stage/effects", "s-opus"), D().NewCallDir(Looks.Seat, "tree/stage/effects", "s-opus")); } catch (EspalierError e) { refused = e.Message; }
        var many = Looks.ToLookAt(D(), D().FindNode("tree")!, new() { ("E0009", Enumerable.Range(1, 100).Select(i => $"{i}.png").ToList()) }).Split('\n');
        Check(unheld && string.Join("; ", due) == "tree s-opus; tree/stage/marks s-opus" && many.Length == Looks.MostGiven + 2 && many[1].Contains("It holds 100 single pictures. These 40 are an even share")
              && many[2].EndsWith("/E0009/1.png") && many[^1].EndsWith("/E0009/100.png") && Get("/looks").Content.Contains("You, and <b>s-opus</b> in your place")
              && looksTask.Contains("rubric.md, how the owner wants the application to look and feel") && looksTask.Contains("Go through it quality by quality") && looksTask.Contains("VERSION stage/marks/v1, the one chosen now")
              && looksTask.Contains("/evidence/E0003/marks-v2.png") && looksTask.Contains("A recording, drop-v2.frames: 2 pictures in order.") && looksTask.Contains("It can be built again from what you say, once.")
              && looksTask.Contains("You write no files.") && T.ReadText(Path.Combine(marksDir, Looks.GivenFile)).Trim() == "E0003" && refused.Contains("has no pictures or recordings that wait for a verdict"),
            "nobody holds the looks seat unless roles.md says so; a model that holds it is called for each chosen piece with pictures nobody gave a verdict on, and is given the rubric, the versions and each picture by its path, " +
            "or an even share of them where a trial left more than one call can look at");

        // 63. What the model said becomes a verdict marked as its own. The version it picks is chosen, a piece with no parts
        // is built again once and no more, and for a piece made of others its words are kept for the owner.
        string Reply(string chose, string again) => $"QUALITY: quick | v2 | the mark is down by the second picture\nCHOOSE: {chose}\nBUILD AGAIN: {again}\nWHY: The second lands sooner.\nSURE: medium\n";
        string took = Roles.Apply(D(), new Job(Looks.Seat, "tree/stage/marks", "s-opus"), Reply("stage/marks/v2", "Make the mark twice as thick."), marksDir);
        string marks = Text("tree/stage/marks/verdicts.md"), marksPage = Get("/looks/stage/marks").Content, sorted = Get("/looks").Content;
        bool sentBack = Line("tree/stage/marks/spec.md", "STATE") == "bound" && Line("tree/stage/marks/spec.md", "CHOSEN BY").StartsWith("looks (s-opus), ")
                        && Line("tree/stage/marks/versions/v2/version.md", "SUPERSEDED") == "how it looks was sent back by looks (s-opus)";
        string mend = Roles.Prepare(D(), new Job("builder", "tree/stage/marks", "s-opus", "v3"), D().NewCallDir("builder", "tree/stage/marks", "s-opus")).Message;
        // It was built again and compared, with new pictures. The model looks once more, and may not send it back a second time.
        W("tree/stage/marks/versions/v3/version.md", "VERSION: stage/marks/v3", "BUILT BY: s-opus", "RAN: it marked");
        var spec = T.Read(D().Rel("tree/stage/marks/spec.md"));
        T.Set(spec, "STATE", "chosen"); T.Set(spec, "CHOSEN", "stage/marks/v3"); T.Set(spec, "EVIDENCE", "E0004");
        T.Write(D().Rel("tree/stage/marks/spec.md"), spec);
        Bytes("evidence/E0004/marks-v3.png", 63);
        string secondDir = D().NewCallDir(Looks.Seat, "tree/stage/marks", "s-opus");
        string secondTask = Roles.Prepare(D(), new Job(Looks.Seat, "tree/stage/marks", "s-opus"), secondDir).Message;
        string second = Roles.Apply(D(), new Job(Looks.Seat, "tree/stage/marks", "s-opus"), Reply("v3", "Thicker still."), secondDir);
        // The application is made of other pieces, so nothing is built again from what is said of it.
        string wholeDir = D().NewCallDir(Looks.Seat, "tree", "s-opus");
        string wholeTask = Roles.Prepare(D(), new Job(Looks.Seat, "tree", "s-opus"), wholeDir).Message;
        string wholeTook = Roles.Apply(D(), new Job(Looks.Seat, "tree", "s-opus"), Reply("NONE", "Give the board more room."), wholeDir);
        string bad = Roles.Apply(D(), new Job(Looks.Seat, "tree", "s-opus"), "CHOOSE: looked/v1\n", D().NewCallDir(Looks.Seat, "tree", "s-opus"));
        // The owner's own verdict moves the piece from what a model looked at to what they looked at.
        string before63 = Get("/looks").Content;
        Post("/verdict", ("piece", "tree"), ("version", "v1"), ("words", "It is fine as it is."), ("saw", "E0002"));
        string after63 = Get("/looks").Content;
        Check(took == "ok (chose stage/marks/v2, and had it built again)" && marks.StartsWith("VERDICT 1\nBY: looks (s-opus)    ON: ")
              && marks.Contains("\nCHOSE: stage/marks/v2\nBUILD AGAIN: yes\nSAW: E0003\nCALL: ") && marks.Contains("\nSURE: medium\nAS TYPED: The second lands sooner. To be different: Make the mark twice as thick.\n") && sentBack
              && marksPage.Contains("s-opus, looking in your place (<a href=\"/calls/") && marksPage.Contains("<h2>What was said of it</h2>") && sorted.Contains("<h2>Looked at in your place, not by you</h2>")
              && mend.Contains("a model looking in their place (looks (s-opus)), chose stage/marks/v2 and had it built again: The second lands sooner. To be different: Make the mark twice as thick.")
              && secondTask.Contains("It was built again for how it looks once already.") && second == "ok (kept stage/marks/v3, and left what it would change to the owner)"
              && Line("tree/stage/marks/spec.md", "STATE") == "chosen" && Text("tree/stage/marks/verdicts.md").Contains("To be different: Thicker still. It was built again for how it looks once already, so this is for the owner.")
              && wholeTask.Contains("This piece is made of other pieces.") && wholeTook == "ok (chose none, and left what it would change to the owner)" && Line("tree/spec.md", "STATE") == "chosen"
              && Text("tree/verdicts.md").Contains("\nCHOSE: NONE\nSAW: E0002\n") && bad.StartsWith("unusable: no CHOOSE line or no WHY line")
              && Flow.Ready(D(), new List<string>()).All(j => j.Role != Looks.Seat) && before63.Contains("in your place, not by you</h2>\n<ul><li><a href=\"/looks/tree\">")
              && after63.IndexOf("<h2>Looked at</h2>", StringComparison.Ordinal) is > 0 and var mine63 && after63.IndexOf("href=\"/looks/tree\"", StringComparison.Ordinal) > mine63,
            "what a model in the looks seat said is a verdict marked as its own: the version it picks is chosen, a piece with no parts is built again once and its builder is given the words, " +
            "a second time and a piece made of others are left to the owner, and the owner's own verdict stands above it");

        // 64. A picture a role leaves beside its evidence is stored byte for byte. Read as text and written again it would
        // no longer open. A log stays text, also one that says by its first bytes that it is UTF-16.
        byte[] picture = { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0xFF, 0xC3, 0x28, (byte)'N', (byte)'E', (byte)'W', (byte)'-', (byte)'1', 0x0A };
        string left = Path.Combine(tmp, "left-out"), leftCall = D().NewCallDir("comparer", "tree/stage/marks", "s-opus");
        void Left(string file, byte[] bytes)
        {
            string at = Path.Combine(left, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            File.WriteAllBytes(at, bytes);
        }
        Left("evidence/NEW-1/evidence.md", System.Text.Encoding.UTF8.GetBytes("Ran the only version. It is NEW-1.\r\n"));
        Left("evidence/NEW-1/marks-v3.png", picture);
        Left("evidence/NEW-1/drop-v3.frames/1.png", picture);
        Left("evidence/NEW-1/drop-v3.frames/frames.md", System.Text.Encoding.UTF8.GetBytes("SHOWS: A mark drops.\nEVERY: 50 ms\n"));
        Left("evidence/NEW-1/run.log", System.Text.Encoding.Unicode.GetPreamble().Concat(System.Text.Encoding.Unicode.GetBytes("it ran\r\n")).ToArray());
        string blocks = Scheduler.TakeOut(left, leftCall);
        string stored = Roles.Apply(D(), new Job("comparer", "tree/stage/marks", "s-opus"),
            blocks + "EVIDENCE: NEW-1\nINPUTS: 0 real, 1 generated\nDIFFERENCE: NONE\nFORWARD: stage/marks/v3\nPOINTS: NONE\n", leftCall);
        string into = Directory.GetDirectories(D().Rel("evidence")).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).Last()!;
        byte[] Stored(string file) => File.Exists(D().Rel($"evidence/{into}/{file}")) ? File.ReadAllBytes(D().Rel($"evidence/{into}/{file}")) : Array.Empty<byte>();
        Check(stored.StartsWith("ok") && blocks.Contains("=== FILE: evidence/NEW-1/marks-v3.png ===\nKEPT AS WRITTEN: out/evidence/NEW-1/marks-v3.png\n=== END FILE ===") && !blocks.Contains("PNG")
              && Stored("marks-v3.png").SequenceEqual(picture) && Stored("drop-v3.frames/1.png").SequenceEqual(picture) && File.ReadAllBytes(Path.Combine(leftCall, "out", "evidence", "NEW-1", "marks-v3.png")).SequenceEqual(picture)
              && Text($"evidence/{into}/evidence.md") == $"Ran the only version. It is {into}.\n" && Text($"evidence/{into}/run.log") == "it ran\n" && Text($"evidence/{into}/drop-v3.frames/frames.md").StartsWith("SHOWS: A mark drops.")
              && !Directory.Exists(left) && T.KeptAt("KEPT AS WRITTEN: out/../reply.md", leftCall) == null && T.KeptAt("KEPT AS WRITTEN: out/evidence/NEW-1/none.png", leftCall) == null,
            "a picture or a recording a role leaves beside its evidence is stored byte for byte, in the evidence and in the call's folder, and what is text beside it is stored as text");
    }
}
