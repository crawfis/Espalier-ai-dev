namespace Espalier;

/// <summary>
/// What a platform brings from outside Espalier's folder: a kit, with the text a pack is started from, what each role
/// is told besides its own text, the programs it uses and the tools a call may use. And a platform that is several
/// repositories. The platform and the kit here are made up: nothing in Espalier knows of a real one.
/// </summary>
static partial class SelfCheck
{
    static void OnAKit(string tmp, string espalier, Action<bool, string> Check)
    {
        string kitDir = Path.Combine(tmp, "kits", "two"), holds = Path.Combine(tmp, "two-repositories");
        string first = Path.Combine(tmp, "on-a-kit"), second = Path.Combine(tmp, "on-a-kit-too");
        static string Slash(string p) => p.Replace('\\', '/');
        T.Write(Path.Combine(kitDir, Kit.FileName), new[]
        {
            "KIT: two", "FOR: a made-up platform of two repositories",
            "NEEDS: the made-up builder | dotnet --version | says 9. | Get it from its site.",
            "NEEDS: its editor | dotnet editors | says 6000. | Install one with its hub.",
            "NEEDS: its slow part | dotnet slow",
            "BETTER WITH: its documents | espalier-no-such-program --version | They are read on the web without it.",
            "CLAUDE TOOLS: mcp__made-up-documents, Read", "", "## Notes", "NEEDS: nothing under a heading is read | dotnet --version",
        });
        var seed = new List<string>
        {
            "PACK: <filled in when the pack is started>", "PLATFORM: <the folder that holds the repositories below>", "REPOSITORIES: One, Two", "MAINTAINER: <filled in when the pack is started>",
            "RULES: NONE", "BUILD: NONE", "BUILD OUTPUT: bin, obj", "", "## What the platform is",
            "- `One` (https://example.invalid/one.git): the library.", "- `Two` (https://example.invalid/two.git): a sample.",
        };
        T.Write(Path.Combine(kitDir, "pack.md"), seed);
        T.WriteText(Path.Combine(kitDir, "roles", "common.md"), "## On the made-up platform\n\n14. Everything here is made up.\n");
        T.WriteText(Path.Combine(kitDir, "roles", "builder.md"), "## On the made-up platform\n\nBuild it the made-up way.\n");
        Directory.CreateDirectory(holds);

        var (asks, commitOf, changedFiles, trackedFiles) = (Computer.Asks, App.CommitOf, App.ChangedFiles, App.TrackedFiles);
        try
        {
            // The programs a kit uses are looked for and never started here: these stand in for what they would say.
            Computer.Asks = (_, _, args) => Task.FromResult(args.FirstOrDefault() switch { "--version" => ((int?)0, "9.1.2"), "slow" => (null, ""), _ => (0, "none is installed") });
            App.CommitOf = null; App.ChangedFiles = null; App.TrackedFiles = null;
            var machine = new Machine(espalier);

            // 100. A kit lies outside Espalier's folder and is found beside it. Choosing it starts its pack from the
            // text a person wrote, with the pack's name, the kit, the platform's folder and the maintainer filled in,
            // and only where every repository it names is there to be read.
            var kit = Kit.Found(espalier).FirstOrDefault(k => k.Name == "two");
            string packDir = kit?.PackFor(espalier) ?? "";
            var site = new Site(espalier);
            var runs = new PageRuns();
            string Get(string path) => Ask.Respond(site, "GET", path, "", "tok", runs).Content;
            var Post = ((string Name, string Value)[] all) => Ask.Respond(site, "POST", "/setup", string.Join("&", all.Select(x => $"{x.Name}={Uri.EscapeDataString(x.Value)}")), "tok", runs);
            var form = new[] { ("token", "tok"), ("folder", first), ("pack", "kit:" + kitDir), ("platform", holds), ("owner", "Tester") };
            string offered = Get("/"), refused = Post(form).Content;
            bool nothingMade = site.App == null && !File.Exists(Path.Combine(packDir, "pack.md")) && !Directory.Exists(Path.Combine(first, App.StateFolder));
            bool Git(string repository, params string[] args) => App.Git(machine, Path.Combine(holds, repository), new[] { "-c", "user.name=Tester", "-c", "user.email=tester@example.invalid", "-c", "commit.gpgsign=false" }.Concat(args).ToArray()) != null;
            bool Commit(string repository, string file, string text)
            {
                T.WriteText(Path.Combine(holds, repository, file.Replace('/', Path.DirectorySeparatorChar)), text);
                return Git(repository, "add", file) && Git(repository, "commit", "-q", "-m", "a change");
            }
            bool git = true;
            foreach (string r in new[] { "One", "Two" })
            {
                Directory.CreateDirectory(Path.Combine(holds, r));
                git &= Git(r, "init", "-q") && Commit(r, $"Runtime/{r}.cs", "// first\n");
            }
            var made = Post(form);
            var a = site.App ?? new App(espalier, first);
            var pack = T.Read(Path.Combine(packDir, "pack.md"));
            Directory.CreateDirectory(second);
            string said = Setup.Init(espalier, second, new() { ["kit"] = "two", ["owner"] = "Tester" });
            string other = "";
            try { Setup.Init(espalier, Path.Combine(tmp, "on-a-kit-not"), new() { ["kit"] = kitDir, ["pack"] = Path.Combine(tmp, "pack") }); } catch (EspalierError e) { other = e.Message; }
            Check(kit is { For: "a made-up platform of two repositories" } && !Kit.Found(espalier).Any(k => k.Folder.StartsWith(espalier, StringComparison.OrdinalIgnoreCase)) && offered.Contains($"value=\"kit:{kitDir}\"")
                  && refused.Contains("git clone https://example.invalid/one.git ") && refused.Contains("git clone https://example.invalid/two.git ") && nothingMade
                  && made.Location == "/start?done=APP.told" && pack.Count == T.Read(Path.Combine(kitDir, "pack.md")).Count + 1 && T.Get(pack, "PACK") == Path.GetFileName(packDir) && pack[1] == $"KIT: {Slash(kitDir)}"
                  && T.Get(pack, "PLATFORM") == Slash(holds) && T.Get(pack, "MAINTAINER") == "Tester" && a.KitDir == kitDir && a.Repositories.SequenceEqual(new[] { "One", "Two" })
                  && a.PlatformFolders().Count == 2 && a.PlatformFolders().All(f => Path.GetDirectoryName(f) == holds) && a.BuildOutput() is { } leave && leave.Contains("bin") && a.Pack().Blank().Count == 0
                  && new App(espalier, second).PackDir == packDir && !said.Contains("Started a pack") && !Get("/applications").Contains("value=\"kit:") && other.Contains("was not started from the kit two")
                  && !File.Exists(Path.Combine(tmp, "on-a-kit-not", App.StateFolder, "app.md")),
                "a kit outside Espalier's folder is found beside it and offered on the page; choosing it starts its pack from the text a person wrote, with the kit, the platform's folder and the maintainer filled in; " +
                "while a repository is missing nothing is made, and what to clone is said; the next application on the kit gets the same pack; a role is let into each repository and not into the folder that holds them");

            // 101. A platform of several repositories. Its commit is the commits of all of them, a file is named from the
            // folder that holds them, and what changed is asked of each repository that moved.
            string was = a.PlatformAt();
            var tracked = a.Tracked() ?? new();
            git &= Commit("Two", "Runtime/Two.cs", "// second\n");
            string now = new App(espalier, first).PlatformAt();
            var changed = a.Changed(was, now);
            Check(!git || (was.Split('+').Length == 2 && was.Split('+').All(c => c.Length == 12) && now != was && now.Split('+')[0] == was.Split('+')[0]
                           && tracked.OrderBy(x => x).SequenceEqual(new[] { "One/Runtime/One.cs", "Two/Runtime/Two.cs" }) && changed != null && changed.SequenceEqual(new[] { "Two/Runtime/Two.cs" })
                           && a.Changed(was, was)!.Count == 0 && a.Changed("one-commit-only", now) == null && a.RepositoryOf("Two/Runtime/Two.cs") == "Two" && a.RepositoryOf("elsewhere/x.cs") == "One"),
                "a platform of several repositories is at the commits of all of them, joined; its files are named from the folder that holds them; and when one repository moves, only its files are said to have changed" +
                (git ? "" : " (not tried: git made no repository here)"));

            // 102. What the kit adds is given to every role after the rules all roles follow, and a role's own part after
            // its text. It is read from the kit, which Espalier holds no part of. A kit that has gone is said.
            string noKit = Path.Combine(tmp, "on-no-kit"), goneHome = Path.Combine(tmp, "on-a-kit-gone"), gonePack = Path.Combine(tmp, "pack-kit-gone");
            T.Write(Path.Combine(noKit, App.StateFolder, "app.md"), new[] { "APP: on-no-kit", "PACK: ../pack", "CODE: code" });
            T.Write(Path.Combine(gonePack, "pack.md"), new[] { "PACK: gone", $"KIT: {Slash(Path.Combine(tmp, "kits", "no-such-kit"))}", $"PLATFORM: {Slash(holds)}", "MAINTAINER: Tester" });
            T.Write(Path.Combine(goneHome, App.StateFolder, "app.md"), new[] { "APP: on-a-kit-gone", $"PACK: {Slash(gonePack)}", "CODE: code" });
            foreach (string h in new[] { noKit, goneHome }) T.Write(Path.Combine(h, App.StateFolder, "roles.md"), new[] { "owner: Tester" });
            const string mark = "## On the made-up platform";
            string builder = Roles.RoleText(a, "builder"), triage = Roles.RoleText(a, "triage"), plain = Roles.RoleText(new App(espalier, noKit), "builder"), gone = "";
            try { Roles.RoleText(new App(espalier, goneHome), "builder"); } catch (EspalierError e) { gone = e.Message; }
            Check(builder.Split(mark).Length == 3 && builder.IndexOf(mark, StringComparison.Ordinal) < builder.IndexOf("# Builder", StringComparison.Ordinal)
                  && builder.LastIndexOf(mark, StringComparison.Ordinal) > builder.IndexOf("# Builder", StringComparison.Ordinal) && builder.TrimEnd().EndsWith("Build it the made-up way.") && triage.Split(mark).Length == 2
                  && !plain.Contains("made-up") && builder.Replace("\r\n", "\n").Replace("\n\n" + mark + "\n\n14. Everything here is made up.", "").Replace("\n\n" + mark + "\n\nBuild it the made-up way.", "") == plain.Replace("\r\n", "\n")
                  && gone.Contains("names a kit") && gone.Contains("no-such-kit"),
                "every role is given what its kit says after the rules all roles follow, and a role that has a part of its own is given that after its text; an application on no kit is given the role texts as they are; " +
                "and where the kit's folder has gone, that is said and no call is made without it");

            // 103. A program that a builder left open on the folder it worked in is ended with the call, and the folder,
            // which holds the version, stays. A program the person opened there is left.
            string callDir = Path.Combine(a.Dir, "calls", "0001-builder-tree-play-jump-s-opus"), version = Path.Combine(a.Code, "play", "jump", "v1");
            var t0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            T.WriteText(Path.Combine(version, "Piece.cs"), "// the version\n");
            T.Write(Path.Combine(callDir, "call.md"), new[] { "ROLE: builder", "TARGET: tree/play/jump", "MODEL: s-opus", "RESULT: ok" });
            T.WriteText(Path.Combine(callDir, "task.md"), $"ROLE: builder\nWORKING FOLDER: {Slash(version)}. It is yours.\n");
            T.Write(Path.Combine(callDir, "command.txt"), new[] { "claude -p", $"(process: 100, started {t0:O})" });
            string elsewhere = Path.Combine(a.Dir, "calls", "0002-framer-app-s-opus"), whole = Path.Combine(a.Dir, "calls", "0003-examiner-tree-s-opus");
            T.WriteText(Path.Combine(elsewhere, "task.md"), $"ROLE: framer\nWORKING FOLDER: {Slash(Path.Combine(elsewhere, "work"))}. It is yours.\n");
            T.WriteText(Path.Combine(whole, "task.md"), $"ROLE: examiner\nWORKING FOLDER: {Slash(a.Code)}. It holds all the code.\n");
            Leftovers.Program P(int id, int parent, int minute, string command) => new(id, parent, t0.AddMinutes(minute), command);
            var stopped = new List<int>();
            (Leftovers.List, Leftovers.Ender) = (() => new()
            {
                P(10, 1, -600, "explorer.exe"), P(100, 50, 0, "claude -p"), P(120, 115, 2, $"editor -batchmode -projectPath {Slash(version)}/example"),
                P(130, 116, 3, $"editor -projectPath {Slash(version)}x/example"), P(140, 10, 4, $"notepad {version}\\Piece.cs"),
            }, stopped.Add);
            try { Scratch.Clear(a, callDir); }
            finally { (Leftovers.List, Leftovers.Ender) = (null, null); }
            Check(Scratch.WorkedIn(a, callDir) == Path.GetFullPath(version) && Scratch.WorkedIn(a, elsewhere) == null && Scratch.WorkedIn(a, whole) == null
                  && stopped.SequenceEqual(new[] { 100, 120 }) && File.Exists(Path.Combine(version, "Piece.cs")),
                "the folder a builder worked in is found from its task, and a program the call left open on it is ended with the call while the folder stays; " +
                "a program on another folder, one the person opened there, and the whole code folder are left alone");

            // 104. What a kit says it uses is looked for and nothing is installed: found, not found, and not answered for
            // are told apart, and what to do is the kit's own words. What it lets a call use is added to what the
            // computer's file allows, and takes nothing from it.
            var stand = Kit.Look(machine, new[] { kit! }).GetAwaiter().GetResult();
            var lacks = Kit.Lacks(stand);
            var tools = Callers.ClaudeTools(a);
            Get("/computer");
            for (int i = 0; i < 200 && (runs.Computer.Found == null || runs.Computer.Now); i++) Thread.Sleep(50);
            string computer = Get("/computer");
            Check(kit!.Needs.Count == 4 && stand.Select(s => s.Here).SequenceEqual(new bool?[] { true, false, null, false }) && lacks.Count == 3
                  && lacks[0] == "Needed, and not found here: its editor (looked for with: dotnet editors). Install one with its hub."
                  && lacks[1].StartsWith("Needed, and not answered for here: its slow part") && lacks[2].StartsWith("Better with, and not found here: its documents") && lacks[2].EndsWith("They are read on the web without it.")
                  && Setup.Lacking(new App(espalier, second)).Split('\n').SequenceEqual(lacks) && runs.Told.Contains(lacks[0])
                  && tools.Last() == "mcp__made-up-documents" && tools.Count(t => t == "Read") == 1 && tools.Count == machine.List("CLAUDE TOOLS", "Read, Glob, Grep, Edit, Write, Bash, PowerShell, WebSearch, WebFetch, Skill").Length + 1
                  && Callers.ClaudeTools(new App(espalier, noKit)).Count == tools.Count - 1
                  && computer.Contains("What the kits need") && computer.Contains("<b>its editor</b>") && computer.Contains("<b>not found</b><br>Install one with its hub.") && computer.Contains("mcp__made-up-documents"),
                "the programs a kit says it uses are looked for when an application is set up on it and on This computer, and what is missing is said in the kit's own words, with nothing installed; " +
                "the tools it names are added to what a Claude Code call is allowed, each once");

            // 105. A kit that names no repositories is for a platform in one folder, which is said when an application
            // is set up. It has a pack for each platform, and stays on offer. Its text says how an application is built
            // and leaves a place for what is read of the library, which a draft fills without repeating the rest.
            string oneDir = Path.Combine(tmp, "kits", "one"), libA = Path.Combine(tmp, "library-a"), libB = Path.Combine(tmp, "library-b");
            const string place = "Anything else a role should know before it touches this platform goes here.";
            T.Write(Path.Combine(oneDir, Kit.FileName), new[] { "KIT: one", "FOR: a made-up way of building on one library" });
            T.Write(Path.Combine(oneDir, "pack.md"), new[]
            {
                "PACK: <filled in when the pack is started>", "PLATFORM: <the library's folder>", "MAINTAINER: <filled in when the pack is started>", "RULES: <the library's own rule file>",
                "BUILD: <how the library is built>", "BUILD OUTPUT: bin, obj", "", "## Building on it", "- A piece is laid out the made-up way.", "", "## This library", place,
            });
            foreach (string lib in new[] { libA, libB }) T.WriteText(Path.Combine(lib, "Library.cs"), "// a library\n");
            string Refused(string home, Dictionary<string, string> opt) { try { Setup.Init(espalier, home, opt); return ""; } catch (EspalierError e) { return e.Message; } }
            string OnOne(string name, Dictionary<string, string> opt)
            {
                string home = Path.Combine(tmp, name);
                Directory.CreateDirectory(home);
                opt["owner"] = "Tester";
                Setup.Init(espalier, home, opt);
                return new App(espalier, home).PackDir;
            }
            string nowhere = Refused(Path.Combine(tmp, "on-one-nowhere"), new() { ["kit"] = "one" });
            string packA = OnOne("on-one-a", new() { ["kit"] = oneDir, ["platform"] = libA }), packB = OnOne("on-one-b", new() { ["kit"] = "one", ["platform"] = libB });
            string again = OnOne("on-one-a-too", new() { ["kit"] = "one", ["platform"] = libA });
            string which = Refused(Path.Combine(tmp, "on-one-which"), new() { ["kit"] = "one" });
            string list = Get("/applications");
            var ofA = new App(espalier, Path.Combine(tmp, "on-one-a"));
            var lacking = ofA.Pack().Blank();
            string task = Roles.Prepare(ofA, new Job("cataloger", "pack", "s-opus", ""), ofA.NewCallDir("cataloger", "pack", "s-opus")).Message;
            var draft = T.Read(Path.Combine(packA, "pack.md")).Select(l => l.StartsWith("RULES:") ? "RULES: NONE" : l.StartsWith("BUILD:") ? "BUILD: make" : l == place ? "- Its guide is README.md." : l).Append("").Append("- Build it outside its folder.");
            var took = ofA.Pack().TakeDraft(string.Join("\n", draft), "s-opus");
            var filled = T.Read(Path.Combine(packA, "pack.md"));
            Check(Kit.Found(espalier).First(k => k.Name == "one").OneFolder && !kit.OneFolder && nowhere.Contains("--platform <its folder>") && !Directory.Exists(Path.Combine(tmp, "on-one-nowhere", App.StateFolder))
                  && Path.GetFileName(packA) == "one-library-a" && Path.GetFileName(packB) == "one-library-b" && again == packA && which.Contains("has a pack for each platform") && which.Contains(packB)
                  && list.Contains($"value=\"kit:{oneDir}\"") && list.Contains("on the platform whose folder is given below") && !list.Contains($"value=\"kit:{kitDir}\"")
                  && lacking.SequenceEqual(new[] { "RULES", "BUILD", "the notes" }) && task.Contains("leave a place for what is particular to this platform")
                  && took.SequenceEqual(new[] { "RULES", "BUILD", "the notes" }) && filled.Count(l => l == "- A piece is laid out the made-up way.") == 1 && filled.Count(l => l == "## This library") == 1 && !filled.Contains(place)
                  && filled.SkipWhile(l => l != "## This library").Where(l => l.Length > 0).SequenceEqual(new[] { "## This library", "- Its guide is README.md.", "- Build it outside its folder." })
                  && T.Get(filled, "RULES") == "NONE" && T.Get(filled, "KIT") == Slash(oneDir) && ofA.Pack().Blank().Count == 0,
                "a kit that names no repositories is for a platform in one folder, said when an application is set up: it has a pack for each platform, named after both, and stays on offer; " +
                "where its text leaves a place for what is read of the library, the cataloger is asked for that only, and its draft is added without what was there being written twice");
        }
        finally { (Computer.Asks, App.CommitOf, App.ChangedFiles, App.TrackedFiles) = (asks, commitOf, changedFiles, trackedFiles); }
    }
}
