namespace Espalier;

/// <summary>What the page draws for a person: a picture that a document names, and the architecture as layers.</summary>
static partial class SelfCheck
{
    static void PicturesDrawn(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "pictured"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        void Bytes(string file, params byte[] bytes)
        {
            string path = Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
        App D() => new(espalier, home);
        W("app.md", "APP: pictured", "PACK: ../pack", "CODE: code");
        W("roles.md", "owner: Tester", "framer: s-opus", "decomposer: s-opus", "builder: s-opus", "comparer: s-opus", "stand-in: s-opus", "ask: nothing", "hold: repair, cataloger");
        W("frame.md", "## Purpose", "1. STATED: \"A game with a board.\"");
        W("description.md", "A game with a board.", "", "![my sketch of P0001](pictures/sketch.svg)", "", "Write it as `![what it shows](pictures/name.png)`.");
        W("design.md", "## Sizes", "A phone: 390 by 844.", "", "![the board on a phone](pictures/board.png)", "![far away](../../outside.png)", "![on a disk](C:/outside.png)",
            "![the roles](roles.md)", "![not there](pictures/none.png)", "- In a list: ![small](./pictures/board.png) and so on.");
        Bytes("pictures/board.png", 1, 2, 3, 250);
        Bytes("pictures/sketch.svg", 60, 115, 118, 103, 47, 62);
        File.WriteAllBytes(Path.Combine(tmp, "outside.png"), new byte[] { 9, 9 });
        W("architecture.md", "# Architecture", "## In short", "A board, and what draws it.",
            "## Layers", "LAYER: rules : what a game is", "LAYER: view : (screen) what is drawn",
            "## Systems", "SYSTEM: board-rules : LAYER rules : says which moves are allowed", "USES: nothing",
            "SYSTEM: stage : LAYER view : draws the board", "USES: board-rules",
            "SYSTEM: sounds : LAYER view : plays a sound for a move", "USES: board-rules, stage, a thing that is not a system",
            "## Other shapes", "SHAPE: one system : everything together", "LAYER: all : everything", "SYSTEM: everything : LAYER all : all of it");
        W("tree/spec.md", "PIECE: pictured", "PURPOSE: Play the game.", "USES: piece stage", "STATE: bound");
        W("tree/stage/spec.md", "PIECE: stage", "LAYER: view", "PURPOSE: Draw the board.", "STATE: bound");
        W("ledger.md", "2026-12-01T08:00:00-05:00 | builder | s-opus | stage |  | 0 | ok");

        var runs = new PageRuns();
        string Get(string at) => Ask.Respond(D(), "GET", at, "", "tok", runs).Content;

        // 94. A picture in a document. A line that names a picture kept in the application's state is drawn where
        // the document is shown, from the file itself. Nothing outside the state is drawn, nor what is no picture.
        string designer = Get("/designer"), described = Get("/files/description");
        string board = "src=\"data:image/png;base64," + Convert.ToBase64String(new byte[] { 1, 2, 3, 250 }) + "\"";
        Check(designer.Contains($"<img class=\"shot\" alt=\"the board on a phone\" title=\"the board on a phone\" {board}>")
              && designer.Contains($"In a list: <img class=\"shot\" alt=\"small\" title=\"small\" {board}> and so on.") && designer.Split("<img ").Length == 3
              && designer.Contains("[far away: ../../outside.png is not drawn. Only a picture kept in the application&#39;s state is") && designer.Contains("[on a disk: C:/outside.png is not drawn.")
              && designer.Contains("[the roles: roles.md is not a picture this page draws]") && designer.Contains("[not there: there is no pictures/none.png in ")
              && designer.Contains("<summary>Change it</summary>") && designer.Contains("![the board on a phone](pictures/board.png)\n") && designer.Contains("put the file in <code>")
              && described.Contains("<img class=\"shot\" alt=\"my sketch of P0001\" title=\"my sketch of P0001\" src=\"data:image/svg+xml;base64," + Convert.ToBase64String(new byte[] { 60, 115, 118, 103, 47, 62 }) + "\">")
              && described.Contains("<code>![what it shows](pictures/name.png)</code>") && described.Split("<img ").Length == 2,
            "a document that names a picture kept in the application's state has it drawn where the document is shown, on the Designer tab and under Files, from the file itself; " +
            "a picture outside the state, a file that is no picture and one that is not there are not drawn and say why, and the same words between backticks are left as written");

        // 95. The architecture as layers. Under Files it is drawn from the file: a band for each layer, the highest at
        // the top, a box for each system, and an arrow from a system to each one it uses. A system that is broken
        // down leads to its page, and pointing at one leaves its own arrows.
        string shown = Get("/files/architecture"), own = Architecture.Html(D());
        var wide = Architecture.Parse(new[] { "## Layers", "LAYER: low : below", "## Systems" }.Concat(Enumerable.Range(1, 8).SelectMany(i => new[] { $"SYSTEM: the-system-number-{i}-of-eight : LAYER low : does {i}", i > 1 ? "USES: the-system-number-1-of-eight" : "USES: nothing" }))).Proposed;
        string eight = Architecture.UsesSvg(wide, "wide");
        var heights = System.Text.RegularExpressions.Regex.Matches(eight, "<rect class=\"box\" x=\"[^\"]+\" y=\"([^\"]+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Check(shown.Contains("<h2>Which system uses which</h2>") && shown.Split("<rect class=\"box\"").Length == 4 && shown.IndexOf(">layer: view<") is > 0 and var view && view < shown.IndexOf(">layer: rules<")
              && shown.Split("<path class=\"uses ").Length == 4 && shown.Contains("class=\"uses from-0 to-2\"") && shown.Contains("class=\"uses from-1 to-2\"") && shown.Contains("class=\"uses from-1 to-0\"")
              && shown.Contains("<a class=\"system system-0\" href=\"/pieces/stage\">") && shown.Contains("<g class=\"system system-2\" tabindex=\"0\">")
              && shown.Contains("<title>stage: draws the board. Uses board-rules. Used by sounds.</title>") && shown.Contains("<title>board-rules: says which moves are allowed. Uses no other system. Used by stage, sounds.</title>")
              && shown.Contains("#uses:has(.system-1:is(:hover,:focus)) .uses.from-1{") && shown.Contains("Point at a system") && shown.Contains("href=\"/files/architecture.html\"")
              && !shown.Contains(">everything<") && own.Contains("<h2>Inside: which system uses which</h2>") && own.Contains("--accent:") && own.Split("<rect class=\"box\"").Length == 4
              && Architecture.UsesSvg(new Architecture.Shape(), "none").Length == 0 && eight.Split("<rect class=\"box\"").Length == 9 && heights.Count == 2 && eight.Contains(">the-system-number-</text>") && eight.Contains(">8-of-eight</text>"),
            "the architecture is drawn under Files from its own lines: a band for each layer with the highest at the top, a box for each system of the shape proposed, and an arrow from a system to each one it uses; " +
            "a system that is broken down leads to its page, each says what it does, what it uses and what uses it, more than six in a layer go on a second row, and the page of its own has the same drawing");
    }
}
