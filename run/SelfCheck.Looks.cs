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
              && !list.Contains("<h2>Looked at</h2>") && now.Contains("2 pieces have pictures or recordings you have not given a verdict on") && piece.Contains("href=\"/looks/stage/effects\">See its versions side by side, and give your verdict</a>")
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
              && listed.Contains("<h2>Looked at</h2>") && listed.IndexOf("<h2>Looked at</h2>", StringComparison.Ordinal) < listed.IndexOf("/looks/stage/effects", StringComparison.Ordinal)
              && listed.Contains("Your last verdict") && Get("/now").Content.Contains("1 piece has pictures or recordings you have not given a verdict on") && Last("verdict 1: stage/effects/v2"),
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
    }
}
