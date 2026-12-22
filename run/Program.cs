using System.Text.RegularExpressions;

namespace Espalier;

static class Program
{
    const string Usage = """
        espalier: keeps the state of an application under its .espalier folder, and runs what is ready.

        Run these in the application's own folder (or add --app <folder>). After "init", the application
        has its own way in: .espalier\espalier.cmd, and .espalier/espalier.sh for a Bash shell.

          espalier init --pack <folder> [--platform <folder>] [--code <folder>] [--name <n>] [--owner <n>]
                                                     set this folder up as an application, or point it at Espalier again
          espalier run [--max <n>] [--only <role,role>] [--under <part>] [--watch] [--publish]
                                                     run everything that is ready, until nothing is.
                                                     --watch keeps going and picks up new answers.
                                                     --publish then assembles the whole application from
                                                     what is chosen and examines it; without it, once a
                                                     build has been kept, the systems are mended on their own
          espalier run --persist [--until <when>]    keep going: with nothing to do the run rests, uses no model,
                                                     and goes on when something becomes ready. It ends when it is
                                                     asked to stop, or at --until: a time (07:00), or 'kept', when
                                                     a build is kept. What it prints is also in .espalier\run.log.
                                                     The options of run above can go with it
          espalier ready [--under <part>]            say what would run now, and write the board
                                                     <part> is 'pack' (reading the platform), a system
                                                     (tree/render), or 'app' for the rest
          espalier board                             print what is waiting on whom

          espalier ask [--run <roles>|all|none] [--port <n>] [--no-open]
                                                     open the answering page in your browser: one question at a
                                                     time, with its choices, then what was asked about your answer.
                                                     While it is open, answers are read back and pushed back on
          espalier show <point>                      a point, its briefs and its answers
          espalier answer <point> <your answer>      answer a point; it is read back, not taken as final
          espalier reply <point> <your reply> [--to <model>|added]
                                                     reply to what was asked about your answer, or add to it.
                                                     The answer is kept, and is read back again with the reply
          espalier confirm <point>                   the read-back is right
          espalier leave <point>                     leave what was decided for you as it is. It is put on the
                                                     list to check again if its rule changes
          espalier say <your words>                  say something about the whole application, or about how the
                                                     questions are going. It goes into the description, the frame
                                                     is written again from it, and questions that no longer
                                                     arise are dropped
          espalier restore <point>                   bring back a question that was dropped, or an answer that was
                                                     set aside when you changed course
          espalier oversee                           have all the questions looked over together at the next run:
                                                     the same question asked twice, what an answer already
                                                     settles, and details are taken off your list
          espalier flag <flag> confirmed|overturned  a guess a builder made
          espalier choose <piece> <version>           choose a version by hand; what was built on the other is built again
          espalier accept [<version>] ["<your words>"] accept an assembled version: the one chosen now, or one you name.
                                                     Nothing stops; it marks a build you have tried
          espalier issue "<what you saw>" [--on <piece>] [--weight blocking|serious|minor|"nice to have"]
                                                     something you found. It is weighed like what the examiner finds,
                                                     unless you give its weight yourself
          espalier issue <issue> fix|later|drop ["<your words>"]
                                                     fix it now, keep it for later, or drop it
          espalier stop                              ask the run that is going to stop: it starts no new call and
                                                     ends when its running calls have finished
          espalier onward                            when nothing is ready or running: take the changes that waited
                                                     on built pieces, or else the issues kept for later. A run does
                                                     this by itself; a Project's desk asks for it
          espalier architecture                       write architecture.html: the architecture in short, with a diagram
          espalier request <request> merged|declined what the platform maintainer decided
          espalier request <request> say "<words>"   how the maintainer wants it met; repair is given it
          espalier requests                          write every open request to the platform in full into
                                                     requests.md: the one file to give to whoever works there
          espalier stale <piece>                     have a piece specified and built again
          espalier stale pack | pack/<part>          have the platform's parts, or one of them, read again

          espalier call <role> <target> [--model <m>] [--variant <v>]    run one role call by hand
          espalier begin <role> <target> [--model <m>] [--variant <v>]   open a call for someone else to do: it makes
                                                     the call's folder and says what to read
          espalier apply --call <folder>             hand that call in: its reply.md and the files it left

          espalier models [--try]                    the models in machine.md; --try sends each one line
          espalier selfcheck                         run a scripted application end to end, with no model

        Espalier's own folder is never written to by a run.
        """;

    /// <summary>
    /// A source file that has changed since the program now running was built, when that program is
    /// the one the launcher keeps in run/out. The launcher builds only when there is none. The role
    /// texts are read from disk at each call, so an older program then runs with newer roles, and
    /// a role can be told of a line of its reply that this program does not read.
    /// </summary>
    public static string? NewerSource(string root)
    {
        string run = Path.Combine(root, "run");
        string here = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!here.Equals(Path.GetFullPath(Path.Combine(run, "out")), StringComparison.OrdinalIgnoreCase)) return null;
        return NewerThan(Path.Combine(here, "espalier.dll"), run);
    }

    public static string? NewerThan(string built, string run)
    {
        if (!File.Exists(built) || !Directory.Exists(run)) return null;
        var at = File.GetLastWriteTimeUtc(built).AddSeconds(2);
        return Directory.GetFiles(run, "*.cs").Concat(Directory.GetFiles(run, "*.csproj"))
            .Where(f => File.GetLastWriteTimeUtc(f) > at).OrderByDescending(File.GetLastWriteTimeUtc).Select(Path.GetFileName).FirstOrDefault();
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern uint SetErrorMode(uint mode);

    /// <summary>
    /// Nobody is there to close a dialog. On Windows a program that dies of an error it did not handle may put one up,
    /// and it stays until someone closes it. This tells Windows to show none, for this program and for every program
    /// it starts: a program takes the setting from the one that started it. The program that died still ends with its
    /// error on standard error and its exit code, which is what a call reads.
    /// </summary>
    static void NoErrorDialogs()
    {
        if (!OperatingSystem.IsWindows()) return;
        const uint failCriticalErrors = 0x0001, noFaultDialog = 0x0002, noOpenFileDialog = 0x8000;
        SetErrorMode(failCriticalErrors | noFaultDialog | noOpenFileDialog);
    }

    static async Task<int> Main(string[] argv)
    {
        NoErrorDialogs();
        try { return await Go(argv); }
        catch (EspalierError e) { Console.Error.WriteLine(e.Message); return 2; }
    }

    static async Task<int> Go(string[] argv)
    {
        var pos = new List<string>();
        var opt = new Dictionary<string, string>();
        for (int i = 0; i < argv.Length; i++)
        {
            if (!argv[i].StartsWith("--")) { pos.Add(argv[i]); continue; }
            bool flag = argv[i] is "--try" or "--dry" or "--watch" or "--no-open" or "--publish" or "--persist" || i + 1 >= argv.Length;
            opt[argv[i][2..]] = flag ? "yes" : argv[++i];
        }
        if (pos.Count == 0 || pos[0] is "help" or "-h") { Console.WriteLine(Usage); return 0; }
        string cmd = pos[0];
        string root = FindRoot(opt.GetValueOrDefault("root"));
        if (NewerSource(root) is { } newer)
            Console.Error.WriteLine($"  note    This is an older build of Espalier: run/{newer} has changed since it was built, and the roles already use their newer texts.\n" +
                                    $"          Close the answering page if it is open, delete {Path.Combine(root, "run", "out")} and run this again.");
        if (cmd == "selfcheck") return await SelfCheck.Run(root);
        if (cmd == "models") return await Models(root, opt.ContainsKey("try"));
        if (cmd == "init") return Init(root, Path.GetFullPath(opt.GetValueOrDefault("app") ?? Directory.GetCurrentDirectory()), opt);

        var a = new App(root, FindHome(opt.GetValueOrDefault("app")));
        string Arg(int i, string what) => pos.Count > i ? pos[i] : throw new EspalierError($"'{cmd}' needs {what}.");
        switch (cmd)
        {
            case "run":
                if (opt.ContainsKey("until") && !opt.ContainsKey("persist")) throw new EspalierError("--until says when a persistent run ends: espalier run --persist --until 07:00");
                if (opt.ContainsKey("persist") && opt.ContainsKey("dry")) throw new EspalierError("--dry starts nothing, so it does not go with --persist.");
                return await Scheduler.Run(a, int.TryParse(opt.GetValueOrDefault("max"), out var mx) ? mx : 6,
                    opt.TryGetValue("only", out var o) ? o.Split(',').Select(x => x.Trim()).ToHashSet() : null,
                    opt.ContainsKey("dry"), Console.Out, opt.GetValueOrDefault("under"), opt.ContainsKey("watch"), publish: opt.ContainsKey("publish"),
                    keep: opt.ContainsKey("persist") ? new Persistent(a, opt.GetValueOrDefault("until")) : null);

            case "ready":
                return await Scheduler.Run(a, 99, null, true, Console.Out, opt.GetValueOrDefault("under"));

            case "board":
            {
                var notes = new List<string>();
                using (a.Lock()) { Flow.Tidy(a); Console.Write(Board.Write(a, Flow.Ready(a, notes), Array.Empty<Job>(), notes)); }
                return 0;
            }

            case "requests":
            {
                // Every open request in one file, with each item's number, files and lines.
                string? file;
                using (a.Lock()) file = Requests.Write(a, always: true);
                Console.WriteLine(Requests.Summary(Requests.All(a).Where(r => r.Open).ToList()));
                if (file != null) Console.WriteLine($"In full, to give to whoever works on the platform: {file}");
                return 0;
            }

            case "show":
            {
                var p = FindPoint(a, Arg(1, "a point id"));
                Console.WriteLine(string.Join("\n", p.L));
                foreach (var b in p.Briefs()) Console.WriteLine($"\n--- brief by {b.Writer} ---\n{b.Text}");
                Console.WriteLine("\n--- answers ---\n" + T.ReadText(p.AnswersFile));
                return 0;
            }

            case "answer":
                Console.WriteLine(Owner.Answer(a, FindPoint(a, Arg(1, "a point id")), string.Join(" ", pos.Skip(2)), opt.GetValueOrDefault("by")));
                return 0;

            case "reply":
                // --to names the pushback model replied to, or "added" for what the read-back added.
                Console.WriteLine(Owner.Reply(a, FindPoint(a, Arg(1, "a point id")), new[] { (opt.GetValueOrDefault("to") ?? "", string.Join(" ", pos.Skip(2))) }, opt.GetValueOrDefault("by")));
                return 0;

            case "say":
                // Something about the whole application, or about how the questions are going.
                Console.WriteLine(Owner.Say(a, string.Join(" ", pos.Skip(1)), opt.GetValueOrDefault("by")));
                return 0;

            case "oversee":
                Console.WriteLine(Owner.Oversee(a, opt.GetValueOrDefault("by")));
                return 0;

            case "restore":
                Console.WriteLine(Owner.Restore(a, FindPoint(a, Arg(1, "a point id")), opt.GetValueOrDefault("by")));
                return 0;

            case "confirm":
                Console.WriteLine(Owner.Confirm(a, FindPoint(a, Arg(1, "a point id")), opt.GetValueOrDefault("by")));
                return 0;

            case "leave":
                Console.WriteLine(Owner.Leave(a, FindPoint(a, Arg(1, "a point id")), opt.GetValueOrDefault("by")));
                return 0;

            case "request" when pos.Count > 2 && pos[2].Equals("say", StringComparison.OrdinalIgnoreCase):
                // How the maintainer wants a request met, in their words. It goes to repair with the request.
                Console.WriteLine(Owner.Told(a, pos[1], string.Join(" ", pos.Skip(3)), opt.GetValueOrDefault("by")));
                return 0;

            case "flag":
            case "request":
                Console.WriteLine(Owner.Decide(a, cmd == "flag", Arg(1, cmd == "flag" ? "a flag id" : "a request id"),
                    Arg(2, cmd == "flag" ? "confirmed or overturned" : "merged or declined"), opt.GetValueOrDefault("by")));
                return 0;

            case "architecture":
                Console.WriteLine(Architecture.Write(a) is { } page
                    ? $"The architecture for a person, in short and with a diagram of each shape, is written to {page}\nOpen it in a browser."
                    : "There is no architecture yet. It is written before the breakdown, or by: espalier call architect app");
                return 0;

            case "accept":
            {
                // A version, then words, or words alone.
                bool named = pos.Count > 1 && Regex.IsMatch(pos[1], @"^(.+/)?v\d+$");
                Console.WriteLine(Owner.Accept(a, named ? pos[1] : null, string.Join(" ", pos.Skip(named ? 2 : 1)), opt.GetValueOrDefault("by")));
                return 0;
            }

            case "issue" when pos.Count > 2 && Regex.IsMatch(pos[1], @"^[Ii]\d+$"):
                Console.WriteLine(Owner.DecideIssue(a, pos[1], pos[2], string.Join(" ", pos.Skip(3)), opt.GetValueOrDefault("by")));
                return 0;

            case "issue":
                Console.WriteLine(Owner.NewIssue(a, string.Join(" ", pos.Skip(1)), opt.GetValueOrDefault("on"), opt.GetValueOrDefault("by"), opt.GetValueOrDefault("weight")));
                return 0;

            case "stop":
                Console.WriteLine(Owner.Stop(a, opt.GetValueOrDefault("by")));
                return 0;

            case "onward":
                Console.WriteLine(Owner.Onward(a));
                return 0;

            case "choose":
                Console.WriteLine(Flow.ChooseByHand(a, Arg(1, "a piece, such as grid/cells"), Arg(2, "a version, such as v2"), opt.GetValueOrDefault("by") ?? "the owner"));
                return 0;

            case "ask":
            {
                // The answering page. While it is open it also runs the roles that deal with an answer,
                // unless told otherwise, so a read-back appears on the page soon after the answer. The
                // outfitter is one of them: its choices are questions, and an answer has it write the outfit again.
                string runs = opt.GetValueOrDefault("run") ?? "answer-writer,pushback,collision,framer,overseer,outfitter";
                HashSet<string>? roles = runs == "none" ? null : runs == "all" ? new HashSet<string>() : runs.Split(',').Select(x => x.Trim()).ToHashSet();
                return await Ask.Run(a, runs != "none", roles, int.TryParse(opt.GetValueOrDefault("port"), out var port) ? port : 0, !opt.ContainsKey("no-open"), CancellationToken.None);
            }

            case "stale":
            {
                string what = Arg(1, "a piece, 'pack', or 'pack/<part>'");
                if (a.FindNode(what) is not { } n)
                {
                    // The platform's parts, or one of them: read again at the next run.
                    bool all = what.Equals("pack", StringComparison.OrdinalIgnoreCase);
                    if (!all && !what.StartsWith("pack/", StringComparison.OrdinalIgnoreCase)) throw new EspalierError($"No piece {what}.");
                    using (a.Lock())
                    using (a.PackLock())
                    {
                        var pack = a.Pack();
                        var again = all ? pack.Parts : pack.Parts.Where(p => p.Name.Equals(what["pack/".Length..], StringComparison.OrdinalIgnoreCase)).ToList();
                        if (again.Count == 0)
                            throw new EspalierError(all ? "The platform's parts have not been listed yet. The next run lists them."
                                : $"No part {what}. Parts: {string.Join(", ", pack.Parts.Select(p => p.Name))}");
                        foreach (var p in again) p.ReadAt = "";
                        pack.Save();
                        Console.WriteLine($"{string.Join(", ", again.Select(p => p.Name))}: to be read again at the next run.");
                    }
                    return 0;
                }
                using (a.Lock())
                {
                    n.Supersede("marked stale by hand");
                    T.Set(n.L, "STALE BECAUSE", opt.GetValueOrDefault("because") ?? "marked by hand");
                    n.Set("STATE", "stale");
                }
                Console.WriteLine($"{n.Piece}: stale. It is specified and built again at the next run.");
                return 0;
            }

            case "call":
            {
                var job = JobFor(a, Arg(1, "a role"), Arg(2, "a target"), opt);
                // The same call may be running already: from another console, or from the page or a run.
                if (Flow.InHand(a.Calls().Where(Scheduler.RunningElsewhere).ToList(), job) is { } other)
                    throw new AlreadyRunning($"Not started: {job.Role} on {job.Target} is already running, started from another console, a run or the answering page " +
                                             $"({other.Folder}, since {other.Started}). Let it finish, or stop it first.");
                Console.WriteLine($"start   {job}");
                var (callDir, result) = await Scheduler.Start(a, job, CancellationToken.None);
                Console.WriteLine($"done    {result.Seconds:0}s  {Scheduler.Finish(a, job, callDir, result)}\n        {callDir}");
                return 0;
            }

            case "begin":
            case "message":
            {
                // Opens a call for someone else to do: a subagent in a Project's thread, or a person.
                var job = JobFor(a, Arg(1, "a role"), Arg(2, "a target"), opt);
                var (callDir, _) = Scheduler.Open(a, job);
                string dir = callDir.Replace('\\', '/'), sh = a.Rel("espalier.sh").Replace('\\', '/'), bat = a.Rel("espalier.cmd").Replace('\\', '/');
                Console.WriteLine(
                    $"CALL: {dir}\n" +
                    $"1. Read {dir}/role.md. It is your role for this call.\n" +
                    $"2. Read {dir}/task.md. It says what to read, where to work and where to write.\n" +
                    $"3. Do the role's work. Then write your reply, the labeled lines your role lists, to {dir}/reply.md\n" +
                    "4. Run one of these, and report the one line it prints:\n" +
                    $"     Bash:        \"{sh}\" apply --call \"{dir}\"\n" +
                    $"     PowerShell:  & \"{bat}\" apply --call \"{dir}\"");
                return 0;
            }

            case "apply" when opt.ContainsKey("call"):
            {
                // Hands in a call opened with "begin": its reply.md, and the files left under _out/ where it worked.
                var callDir = Path.GetFullPath(opt["call"]);
                var c = T.Read(Path.Combine(callDir, "call.md"));
                if (T.Get(c, "ROLE") is not { Length: > 0 } role) throw new EspalierError($"{callDir} is not a call folder.");
                if (T.Get(c, "RESULT") is { } done && done != "running") throw new EspalierError($"This call was already handed in: {done}");
                var job = new Job(role, T.Get(c, "TARGET") ?? "", T.Get(c, "MODEL") ?? "", T.Get(c, "VARIANT") ?? "");
                var replyFile = Path.Combine(callDir, "reply.md");
                if (!File.Exists(replyFile)) throw new EspalierError($"Write your reply to {replyFile} first.");
                var reply = T.ReadText(replyFile);
                var outDir = Path.Combine(T.Get(c, "WORK") ?? "", "_out");
                if (job.Role != "repair" && (T.Get(c, "WORK") ?? "").Length > 0 && Directory.Exists(outDir)) reply = Scheduler.TakeOut(outDir, callDir) + reply;
                double took = DateTimeOffset.TryParse(T.Get(c, "STARTED"), out var t0) ? (DateTimeOffset.Now - t0).TotalSeconds : 0;
                Console.WriteLine(Scheduler.Finish(a, job, callDir, new CallResult(0, took, reply, "handed in")));
                return 0;
            }

            case "apply":
            {
                var job = JobFor(a, Arg(1, "a role"), Arg(2, "a target"), opt);
                if (opt.TryGetValue("by", out var by)) job = job with { Model = by };
                var file = opt.GetValueOrDefault("reply") ?? throw new EspalierError("'apply' needs --reply <file>.");
                if (!File.Exists(file)) throw new EspalierError($"No reply file {file}.");
                string callDir;
                using (a.Lock()) callDir = a.NewCallDir(job.Role, job.Target, job.Model);
                var reply = T.ReadText(file);
                if (opt.TryGetValue("out", out var outDir) && Directory.Exists(outDir)) reply = Scheduler.TakeOut(outDir, callDir) + reply;
                T.WriteText(Path.Combine(callDir, "reply.md"), reply);
                double secs = double.TryParse(opt.GetValueOrDefault("seconds"), out var s) ? s : 0;
                Console.WriteLine(Scheduler.Finish(a, job, callDir, new CallResult(0, secs, reply, "applied by hand or by a thread")));
                return 0;
            }
        }
        throw new EspalierError($"Unknown command '{cmd}'.\n\n{Usage}");
    }

    /// <summary>The job a hand-run command means, with the model and variant the scheduler would have picked.</summary>
    static Job JobFor(App a, string role, string target, Dictionary<string, string> opt)
    {
        if (!Roles.All.Contains(role)) throw new EspalierError($"Unknown role '{role}'. Roles: {string.Join(", ", Roles.All)}");
        var node = role is "decomposer" or "binder" or "builder" or "comparer" or "examiner" ? a.FindNode(target) : null;
        if (node != null) target = node.Key;
        if (role is "question-writer" or "pushback" or "answer-writer" or "repair") target = target.ToUpperInvariant();
        // The stand-in answers a point, decides an issue, says what is done with a piece, or looks over what was decided (app).
        if (role == Flow.StandInName && target != "app")
            target = Regex.IsMatch(target, @"^[PI]\d{4}$", RegexOptions.IgnoreCase) ? target.ToUpperInvariant()
                : (a.FindNode(target) ?? throw new EspalierError($"The stand-in is called on a point, an issue, a piece or app, and there is no {target}.")).Key;
        // The cataloger's target is the pack, or one part of the platform by name.
        var pack = role == "cataloger" ? a.Pack() : null;
        PackPart? part = null;
        if (pack != null)
        {
            if (target.StartsWith("pack/", StringComparison.OrdinalIgnoreCase)) target = target["pack/".Length..];
            if (target.Equals("pack", StringComparison.OrdinalIgnoreCase)) target = "pack";
            else
            {
                part = pack.Find(target) ?? throw new EspalierError(
                    $"No part '{target}' in {pack.PartsFile}. Parts: {string.Join(", ", pack.Parts.Select(p => p.Name).DefaultIfEmpty("none listed yet; the target 'pack' lists them"))}");
                target = part.Target;
            }
        }
        string variant = opt.GetValueOrDefault("variant") ?? "";
        if (variant.Length == 0)
            variant = role switch
            {
                "cataloger" when part != null => part.ReadAt.Length > 0 ? "refresh" : "",
                "cataloger" => pack!.Parts.Count > 0 ? "refresh" : "",
                "builder" when node != null => "v" + (node.Versions().Select(v => Node.VersionNumber(v.Name)).DefaultIfEmpty(0).Max() + 1),
                "decomposer" when node is { State: "stale" } => "revise",
                "outfitter" when a.OutfitStale().Count > 0 => "revise",
                "architect" when a.ArchitectureStale().Count > 0 => "revise",
                "outfitter" when a.Has("outfit.md") && a.Has("survey.md") && !Flow.Outfitted(a) => "survey",
                "framer" when a.Has("frame.md") => "revise",
                "pushback" or "answer-writer" => $"a{FindPoint(a, target).Last?.N ?? 0}",
                "collision" => Flow.CollisionBatch(a).Key,
                Flow.StandInName when target == "app" => StandInWork.Look,
                Flow.StandInName when target.StartsWith('P') && FindPoint(a, target).Last is { ByStandIn: true, Status: "sent back" } sentBack => $"a{sentBack.N}",
                "triage" => Flow.IssueBatch(a.Issues().Where(i => i.State == "found").ToList()),
                _ => "",
            };
        string? model = opt.GetValueOrDefault("model") ?? opt.GetValueOrDefault("by");
        model ??= role switch
        {
            "builder" when node != null => Flow.PickBuilder(a, node, Node.VersionNumber(variant), a.Calls())?.Name,
            "pushback" when FindPoint(a, target).Last is { ByMethod: true } => Flow.SettlePusher(a, FindPoint(a, target))?.Name,
            "cataloger" => Flow.PickCataloger(a, part == null ? 0 : pack!.Parts.IndexOf(part))?.Name,
            "overseer" => Flow.Overseer(a)?.Name,
            "outfitter" => Flow.Outfitter(a)?.Name,
            "examiner" => Flow.Examiner(a)?.Name,
            "triage" => Flow.Triage(a)?.Name,
            "architect" => Flow.Architect(a)?.Name,
            "follow-up" => Flow.FollowUp(a)?.Name,
            Flow.StandInName => Flow.StandIn(a)?.Name,
            _ => a.SeatModels(role).FirstOrDefault()?.Name,
        };
        return new Job(role, target, model ?? throw new EspalierError($"No model holds the {role} seat in roles.md; name one with --model."), variant);
    }

    static Point FindPoint(App a, string id)
    {
        var p = new Point(a, id.ToUpperInvariant());
        return p.L.Count > 0 ? p : throw new EspalierError($"No point {id} in {a.Name}.");
    }

    /// <summary>The application's folder: the one given, or the nearest folder at or above this one that holds .espalier.</summary>
    static string FindHome(string? given)
    {
        if (!string.IsNullOrWhiteSpace(given)) return Path.GetFullPath(given);
        if (Environment.GetEnvironmentVariable("ESPALIER_APP") is { Length: > 0 } env) return Path.GetFullPath(env);
        for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, App.StateFolder, "app.md"))) return d.FullName;
        throw new EspalierError("This folder is not inside an application. Go to the application's folder, or add --app <its folder>.\n" +
                               "To set a folder up as an application, run in it: espalier init --pack <the pack's folder>");
    }

    static string FindRoot(string? given)
    {
        var starts = new[] { given, Environment.GetEnvironmentVariable("ESPALIER_ROOT"), AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
        foreach (var start in starts.Where(s => !string.IsNullOrWhiteSpace(s)))
            for (var d = new DirectoryInfo(start!); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "method", "layout.md"))) return d.FullName;
        throw new EspalierError("Cannot find Espalier's folder (the one holding method/layout.md). Run from inside it, or set ESPALIER_ROOT.");
    }

    /// <summary>
    /// Sets a folder up as an application, or points one that already is at this espalier again.
    /// Everything it writes goes into the application's folder. Nothing is written to Espalier.
    /// </summary>
    static int Init(string root, string home, Dictionary<string, string> opt)
    {
        if ((home + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new EspalierError("An application lives in its own folder, outside Espalier. Go to that folder and run init there.");
        var dir = Path.Combine(home, App.StateFolder);
        string name = opt.GetValueOrDefault("name") ?? Path.GetFileName(home);
        string owner = opt.GetValueOrDefault("owner") ?? Environment.UserName;
        static string Slash(string p) => p.Replace('\\', '/');

        if (!File.Exists(Path.Combine(dir, "app.md")))
        {
            string pack = Path.GetFullPath(opt.GetValueOrDefault("pack") ?? throw new EspalierError(
                "'init' needs --pack <folder>: the pack that describes the platform this application is built on.\n" +
                "For a platform with no pack yet, add --platform <its folder> and the pack is started for you."));
            if ((pack + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new EspalierError("A pack is written to as the platform is surveyed, so it cannot live inside Espalier's folder.");
            var packFile = Path.Combine(pack, "pack.md");
            if (!File.Exists(packFile))
            {
                string platform = opt.GetValueOrDefault("platform") ?? throw new EspalierError($"There is no pack at {pack}. Add --platform <the platform's folder> to start one there.");
                T.Write(packFile, new[]
                {
                    $"PACK: {Path.GetFileName(pack)}", $"PLATFORM: {Slash(Path.GetFullPath(platform))}", $"MAINTAINER: {owner}",
                    "RULES: <the file in the platform that says how to work in it, if it has one>",
                    "BUILD: <how to build it>", "BUILD OUTPUT: <the folders a build writes inside a version's folder, such as bin, obj>", "", "Anything else a role should know before it touches this platform goes here.",
                });
                Console.WriteLine($"Started a pack at {packFile}. The cataloger drafts RULES, BUILD and the notes at the first run. Read them afterward.");
            }
            T.Write(Path.Combine(dir, "app.md"), new[] { $"APP: {name}", $"PACK: {Slash(pack)}", $"CODE: {opt.GetValueOrDefault("code") ?? "code"}" });
            T.Write(Path.Combine(dir, "description.md"), new[]
            {
                "> Write what you want built, in your own words, below these lines. What it is for and who will use",
                "> it matter most. Leave out how to build it. Lines that start with > are ignored.", "",
            });
            var m = new Machine(root).Models;
            string Pick(params string[] wanted) => string.Join(", ", wanted.Where(m.ContainsKey).DefaultIfEmpty(m.Keys.FirstOrDefault() ?? "<a model from machine.md>"));
            T.Write(Path.Combine(dir, "roles.md"), new[]
            {
                $"owner: {owner}", $"platform-maintainer: {owner}", "",
                $"cataloger: {Pick("claude-sonnet", "codex")}",
                $"framer: {Pick("claude-opus")}", $"surveyor: {Pick("claude-opus")}", $"decomposer: {Pick("claude-opus")}",
                $"binder: {Pick("claude-sonnet")}", $"question-writer: {Pick("claude-opus", "codex")}",
                $"pushback: {Pick("claude-sonnet", "codex")}", $"collision: {Pick("claude-sonnet", "codex")}",
                $"answer-writer: {Pick("claude-sonnet")}", $"builder: {Pick("claude-sonnet", "codex")}",
                $"builder small: {Pick("claude-haiku")}", "small plan: 5", $"comparer: {Pick("claude-sonnet")}",
                $"overseer: {Pick("claude-opus")}", $"outfitter: {Pick("claude-opus")}", $"repair: {Pick("claude-opus")}", "hold: repair", "",
                $"tech-lead: {owner}", "", "ask: shape", $"stand-in: {Pick("claude-opus")}", "",
                "A seat holds models from Espalier's machine.md, people, or both. A point marked FOR a seat that holds a",
                "person waits for that person, and is built on meanwhile. A point for a seat that holds only models is",
                "settled without anyone. Add seats as the application needs them, for example:   database-designer: claude-opus",
                "The tech-lead seat answers how the application is built: its language, its tools and its libraries. Give it a",
                "model in place of a person where the owner should not be asked such things.",
                "ask: says what still reaches a person. 'shape': every point that changes what the application is. 'critical':",
                "only the frame, the targets and architecture, the kind of program and its language, and a change to what one",
                "system offers another. 'nothing': no point. A detail never does. The stand-in answers the rest as the owner",
                "would, from their record. Add 'wait: 2h' to have it answer, after that long, a point that waits for a person.",
                "Roles named after 'hold:' are never started by the scheduler; someone starts them by hand.",
                "The cataloger reads the platform part by part, and the parts are shared out among the models in its seat.",
            });
            foreach (var d in new[] { "tree", "points", "flags", "requests", "evidence", "issues", "calls" }) Directory.CreateDirectory(Path.Combine(dir, d));
            T.Write(Path.Combine(dir, ".gitignore"), new[]
            {
                "# Written by \"espalier init\". The record of each call is kept. Its scratch, the tools' own logs,",
                "# and the two files that say where Espalier is on this machine are not.",
                ".lock", ".running", ".stop", "espalier.cmd", "espalier.sh", "calls/scratch/", "calls/ollama-serve.log",
                "calls/*/work/", "calls/*/log.jsonl", "calls/*/stdout.txt", "calls/*/stderr.txt", "calls/*/settings.json",
            });
        }

        // The application's own way in. These two files are the pointer to Espalier on this machine.
        var a = new App(root, home);
        File.WriteAllText(a.Rel("espalier.cmd"),
            "@echo off\r\nrem Points this application at Espalier on this machine. Written by \"espalier init\"; not kept in git.\r\n" +
            $"call \"{Path.Combine(root, "espalier.cmd")}\" --app \"%~dp0..\" %*\r\n");
        File.WriteAllText(a.Rel("espalier.sh"),
            "#!/usr/bin/env bash\n# Points this application at Espalier on this machine. Written by \"espalier init\"; not kept in git.\n" +
            $"exec \"{Slash(Path.Combine(root, "espalier.sh"))}\" --app \"$(cd \"$(dirname \"$0\")/..\" && (pwd -W 2>/dev/null || pwd))\" \"$@\"\n");

        // A Claude Code session started in the application's folder can read the platform, the pack and the method.
        AlsoReach(Path.Combine(home, ".claude", "settings.local.json"), a.Platform, a.PackDir, root);
        var claudeMd = Path.Combine(home, "CLAUDE.md");
        var had = T.ReadText(claudeMd);
        if (!had.Contains("<!-- espalier -->"))
            T.WriteText(claudeMd, (had.Trim().Length > 0 ? had.TrimEnd() + "\n\n" : $"# {a.Name}\n\n") + string.Join("\n", new[]
            {
                "<!-- espalier -->",
                "## Built with Espalier",
                "",
                "**If your task names a ROLE and a WORKING FOLDER, you are a role call.** Your role text and your task",
                "govern, and the rest of this section is not for you.",
                "",
                "This application is built by a fixed method. What to build and why is in `.espalier/`: the frame, the spec",
                $"tree, the points and their answers. The code is in `{Slash(Path.GetRelativePath(home, a.Code))}/`, one folder per piece and one per version inside it.",
                "",
                "- Read anything. Change `.espalier/` only through Espalier: `.espalier\\espalier.cmd <command>` in",
                "  PowerShell, `./.espalier/espalier.sh <command>` in a Bash shell. `help` lists the commands. Never edit a",
                "  spec, a point, an answer, a version or the board by hand.",
                "- To do a role's work, run `begin <role> <target>` and follow the steps it prints.",
                "- Record an owner's answer word for word with `answer`. Never reword it, and never treat it as final:",
                "  it is read back and pushed back on.",
                "- A version is not edited after it is built. A change means a new version, asked for through Espalier.",
                $"- The platform is at `{Slash(a.Platform)}`. Use it. Do not copy from it or write beside it. If it is",
                "  wrong, say so. Never change it from here.",
                "<!-- /espalier -->",
            }));

        Console.WriteLine($"{a.Name} is set up in {home}\n  state: {dir}\n  code:  {a.Code}\n  pack:  {a.PackDir}\n" +
                          $"Next: check {a.Rel("roles.md")}, then say what you want built on the answering page: .espalier\\espalier ask\n" +
                          $"  Or write it in {a.Rel("description.md")} and run here: .espalier\\espalier run");
        return 0;
    }

    /// <summary>Adds folders to permissions.additionalDirectories in a Claude Code settings file, keeping what is there.</summary>
    static void AlsoReach(string settingsFile, params string[] folders)
    {
        var json = File.Exists(settingsFile) ? System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(settingsFile)) as System.Text.Json.Nodes.JsonObject : null;
        json ??= new System.Text.Json.Nodes.JsonObject();
        var perms = json["permissions"] as System.Text.Json.Nodes.JsonObject ?? new System.Text.Json.Nodes.JsonObject();
        json["permissions"] = perms;
        var dirs = perms["additionalDirectories"] as System.Text.Json.Nodes.JsonArray ?? new System.Text.Json.Nodes.JsonArray();
        perms["additionalDirectories"] = dirs;
        foreach (var f in folders.Where(Directory.Exists).Select(Path.GetFullPath))
            if (!dirs.Any(d => string.Equals(d?.ToString(), f, StringComparison.OrdinalIgnoreCase))) dirs.Add(f);
        Directory.CreateDirectory(Path.GetDirectoryName(settingsFile)!);
        var indented = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true, TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
        };
        File.WriteAllText(settingsFile, json.ToJsonString(indented) + "\n");
    }

    static async Task<int> Models(string root, bool tryThem)
    {
        var machine = new Machine(root);
        if (machine.Models.Count == 0) throw new EspalierError($"No models listed in {Path.Combine(root, "machine.md")}.");
        var tmp = Path.Combine(Path.GetTempPath(), "espalier-models-" + Guid.NewGuid().ToString("N")[..8]);
        System.Diagnostics.Process? ollama = null;
        bool ollamaChecked = false;
        try
        {
            foreach (var m in machine.Models.Values)
            {
                bool tried = tryThem && m.Via != "script";
                var dir = Path.Combine(tmp, m.Name);
                App? a = null;
                string callDir = "";
                if (tried)
                {
                    T.Write(Path.Combine(dir, App.StateFolder, "app.md"), new[] { "APP: try" });
                    a = new App(root, dir);
                    callDir = a.NewCallDir("try", "app", m.Name);
                    // The local model server is started as a run starts it, and stopped when the check ends. Left to the tool, a
                    // server of its own would start with its own context length and stay running, and every later run would use it.
                    if (m.Via == "ollama" && !ollamaChecked)
                    {
                        ollamaChecked = true;
                        ollama = Callers.StartOllamaServer(a, out var note);
                        Console.WriteLine(ollama != null ? note.Replace("when this run ends", "when this check ends") : note);
                    }
                }
                Console.Write($"{m.Name,-18} {m.Via,-7} {m.Id,-52} tools={(m.Tools ? "yes" : "no"),-3} limit={m.Limit}s");
                if (!tried || a == null) { Console.WriteLine(); continue; }
                var role = Path.Combine(callDir, "role.md");
                T.WriteText(role, "Reply with the single word READY and nothing else.");
                var prep = new Prepared("Are you there?\n", Path.Combine(callDir, "work"), new(), new(), false, false);
                var r = await Callers.Run(a, new Job("try", "app", m.Name), m, prep, role, callDir, CancellationToken.None);
                var said = T.OneLine(T.Clean(r.Reply));
                Console.WriteLine($"   -> {(r.ExitCode == 0 && said.Length > 0 ? "answered" : "NO ANSWER")} in {r.Seconds:0}s: {(said.Length > 60 ? said[..60] : said)} {r.Note}" +
                                  (r.ExitCode == 0 && said.Length > 0 ? "" : $"\n      see {callDir}"));
            }
        }
        finally
        {
            if (ollama is { HasExited: false }) { try { ollama.Kill(true); } catch (InvalidOperationException) { } }
        }
        return 0;
    }
}
