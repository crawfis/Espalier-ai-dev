using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>What a role call makes to do its work is removed when it ends, and nothing else is.</summary>
static partial class SelfCheck
{
    static async Task Cleaned(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "cleaned"), dir = Path.Combine(home, App.StateFolder), code = Path.Combine(home, "code");
        T.Write(Path.Combine(dir, "app.md"), new[] { "APP: cleaned", "PACK: ../pack", "CODE: code" });
        T.Write(Path.Combine(dir, "description.md"), new[] { "A tool that draws a maze." });
        T.Write(Path.Combine(dir, "roles.md"), new[] { "owner: Tester", "framer: s-opus", "comparer: s-opus", "hold: cataloger" });
        // One of the pieces has the name of the folder that examiners try the code in.
        foreach (string piece in new[] { "board", "examine" })
        {
            T.Write(Path.Combine(dir, "tree", piece, "spec.md"), new[] { $"PIECE: {piece}", "STATE: chosen" });
            T.WriteText(Path.Combine(code, piece, "src", "Piece.cs"), "// the piece\n");
        }
        var a = new App(espalier, home);
        static string Put(string file) { T.WriteText(file, "x\n"); return file; }

        // 71. A call that ends takes its folders with it, and what it wrote for its role stays with its record.
        var script = Callers.Script;
        string temp = "";
        Callers.Script = (_, message) =>
        {
            temp = Regex.Match(message, @"TEMPORARY FOLDER: (.+?)\. It is").Groups[1].Value;
            Put(Path.Combine(temp, "profile", "History"));
            return File_("frame.md", "1. It draws a maze.") + "POINTS: NONE\n";
        };
        var (callDir, _) = await Scheduler.Start(a, new Job("framer", "app", "s-opus", ""), CancellationToken.None);
        Callers.Script = script;
        Check(temp.StartsWith(Scratch.TempRoot.Replace('\\', '/')) && !Directory.Exists(temp) && !Directory.Exists(Path.Combine(callDir, "work")) && File.Exists(Path.Combine(callDir, "out", "frame.md")),
            "a role call is given a temporary folder of its own, which goes with its working folder when it ends; the files its role writes stay with its record");

        // 72. What calls that ended have left is removed when a run starts, and a call that is running keeps its own.
        string Call(string result, string note)
        {
            string d = a.NewCallDir("comparer", "tree/board", "s-opus");
            T.Write(Path.Combine(d, "call.md"), new[] { "ROLE: comparer", "TARGET: tree/board", "MODEL: s-opus", $"RESULT: {result}", $"NOTE: {note}" });
            return d;
        }
        List<string> Of(string call) => new() { Put(Path.Combine(Scratch.Temp(a, call), "p", "x")), Put(Path.Combine(call, "work", "x")), Put(Path.Combine(code, "board", "compare", Scratch.Number(call), "x")) };
        string ended = Call("ok", ""), cut = Call("running", "launched by process 4243"), going = Call("running", "launched by process 4242");
        List<string> endeds = Of(ended), cuts = Of(cut), goings = Of(going);
        string before = Put(Path.Combine(code, "board", "compare", "v2run", "x")), results = Put(Path.Combine(code, "_out", "evidence", "NEW-1", "evidence.md")), other = Put(Path.Combine(Scratch.TempRoot, "00000000-0001", "x"));
        string opened = Put(Path.Combine(Scratch.Temp(a, a.NewCallDir("framer", "app", "s-opus")), "x"));   // by another console, which has not written its record yet
        var t0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        T.Write(Path.Combine(cut, "command.txt"), new[] { "claude -p", $"(process: 100, started {t0:O})" });
        string trial = $"/c/x/cleaned/code/board/compare/{Scratch.Number(cut)}", its = Scratch.Temp(a, cut);
        Leftovers.Program P(int id, int parent, int minute, string command) => new(id, parent, t0.AddMinutes(minute), command);
        Leftovers.List = () => new()
        {
            P(10, 1, -600, "explorer.exe"), P(100, 50, 0, "claude -p"), P(110, 100, 1, "bash -c serve"), P(120, 115, 2, $"msedge --user-data-dir={its}\\p"), P(121, 120, 2, $"msedge --type=gpu --user-data-dir={its}\\p"),
            P(122, 116, 3, $"node {trial}/serve.mjs"),
            P(130, 116, 3, "VBCSCompiler.exe -pipename:x"), P(140, 10, 4, $"notepad {trial}/out.txt"), P(150, 117, 4, $"node {trial}1/serve.mjs"), P(160, 118, -5, $"node {trial}/serve.mjs"),
        };
        var stopped = new List<int>();
        Leftovers.Ender = stopped.Add;
        Scheduler.AliveCheck = pid => pid == 4242;
        var log = new StringWriter();
        await Scheduler.Run(new App(espalier, home), 1, new HashSet<string> { "nobody" }, false, log);
        bool kept = goings.Append(opened).All(File.Exists) && File.Exists(before) && File.Exists(other), gone = !endeds.Concat(cuts).Any(File.Exists);
        Scheduler.AliveCheck = _ => false;
        await Scheduler.Run(new App(espalier, home), 1, new HashSet<string> { "nobody" }, false, log);
        (Scheduler.AliveCheck, Leftovers.List, Leftovers.Ender) = (null, null, null);
        Check(kept && gone && !goings.Append(results).Any(File.Exists) && !Directory.Exists(Path.Combine(code, "board", "compare")) && log.ToString().Contains("Removing what calls that have ended left behind")
              && File.Exists(Path.Combine(code, "board", "src", "Piece.cs")) && File.Exists(Path.Combine(code, "examine", "src", "Piece.cs")) && File.Exists(other),
            "a run that starts removes what ended calls left, and leaves a running call's folders, the pieces' code (also of a piece named examine) and another application's calls alone");
        Check(stopped.SequenceEqual(new[] { 100, 110, 120, 121, 122 }),
            "a call that was cut off has its tool ended, and the servers and browsers it started; a build server that others use, and a program the person opened on its folder, are left");

        // 73. Trials that run at the same time leave their results apart, each where its own task says.
        T.Write(Path.Combine(dir, "tree", "spec.md"), new[] { "PIECE: cleaned", "STATE: chosen", "CHOSEN: cleaned/v1" });
        T.Write(Path.Combine(dir, "frame.md"), new[] { "1. It draws a maze." });
        var trials = new[] { "tree/board", "tree/examine" }.Select(target =>
        {
            string d = a.NewCallDir("examiner", target, "s-opus");
            return (Prep: Roles.Prepare(a, new Job("examiner", target, "s-opus", ""), d), Out: Path.Combine(code, "examine", Scratch.Number(d), "_out"));
        }).ToList();
        Check(trials[0].Out != trials[1].Out && trials.All(x => x.Prep.Out == x.Out && x.Prep.Message.Contains($"under {x.Out.Replace('\\', '/')}/ ,")),
            "two systems tried at the same time leave what was found in folders of their own, so that neither takes the other's evidence");

        // 74. Either system's list of programs is read.
        var now = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        var read = Leftovers.Read($"4 0 {t0.Ticks} \r\n 812 4 {t0.Ticks} C:\\a b\\x.exe -y 1:02\r\n  77     1    1-02:03:04 node /x/serve.mjs\n   78    77       00:09 ps\n", now);
        Check(read.SequenceEqual(new[] { new Leftovers.Program(4, 0, t0, ""), new(812, 4, t0, "C:\\a b\\x.exe -y 1:02"), new(77, 1, now - new TimeSpan(1, 2, 3, 4), "node /x/serve.mjs"), new(78, 77, now.AddSeconds(-9), "ps") }),
            "the list of running programs is read as Windows and as other systems write it");

        // 75. Folders of self-checks from days before go; today's stay.
        string root = Path.Combine(tmp, "tries"), old = Path.Combine(root, "espalier-selfcheck-1"), today = Path.Combine(root, "espalier-selfcheck-2"), theirs = Path.Combine(root, "other-1");
        foreach (string d in new[] { old, today, theirs }) Put(Path.Combine(d, "x"));
        foreach (string d in new[] { old, theirs }) Directory.SetLastWriteTimeUtc(d, DateTime.UtcNow.AddDays(-3));
        Check(Scratch.OldTries(root) == 1 && !Directory.Exists(old) && Directory.Exists(today) && Directory.Exists(theirs), "a self-check removes what self-checks of days before left, and nothing else");
    }
}
