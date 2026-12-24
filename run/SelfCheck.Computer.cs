using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>What this computer has, who might hold each seat, and the file that keeps it. The tools here are made up, and no real one is asked.</summary>
static partial class SelfCheck
{
    static async Task OnThisComputer(string tmp, Action<bool, string> Check)
    {
        string root = Path.Combine(tmp, "espalier53"), tools = Path.Combine(tmp, "tools53").Replace('\\', '/'), pulled = Path.Combine(tmp, "ollama53");
        foreach (string t in new[] { "claude", "codex", "agy", "ollama", "git" }) T.WriteText($"{tools}/{t}.exe", "not a program");
        string[] Shared(string opus, params string[] more) => new[]
        {
            "# This machine", "", $"CLAUDE: {tools}/claude.exe", $"CODEX: {tools}/codex.exe", $"AGY: {tools}/agy.exe", $"OLLAMA: {tools}/ollama.exe", $"GIT: {tools}/git.exe",
            "PARALLEL: claude 10, codex 2", $"NOTIFY: {tools}/git.exe {tools}/no-such-script", "", "| name | via | id | tools | limit |", "|---|---|---|---|---|",
            "| claude-fable | claude | fable-x | yes | 1800 |", $"| claude-opus | claude | {opus} | yes | 900 |", "| claude-sonnet | claude | sonnet | yes | 900 |", "| claude-haiku | claude | haiku | yes | 900 |",
            "| codex | codex | default | yes | 900 |", "| gemini | agy | default | yes | 900 |",
        }.Concat(more).Append("").Append("## What the lines mean").Append("").Append("NOTE: a line of the notes is not a setting").ToArray();
        T.Write(Computer.SharedFile(root), Shared("opus-1"));
        T.WriteText(Path.Combine(pulled, "manifests", "registry.ollama.ai", "library", "small-one", "7b"), "{}");
        T.WriteText(Path.Combine(pulled, "manifests", "hf.co", "someone", "Big-GGUF", "Q4"), "{}");
        T.WriteText(Path.Combine(pulled, "manifests", "registry.ollama.ai", "library", "nomic-embed-text", "latest"), "{}");

        var (asks, models, script) = (Computer.Asks, Computer.OllamaModels, Callers.Script);
        var asked = new List<string>();
        string codexSays = "Logged in using ChatGPT", week = "0%";
        string later = $"{DateTimeOffset.UtcNow.AddDays(5):yyyy-MM-ddTHH:mm:ssZ}", soon = $"{DateTimeOffset.UtcNow.AddHours(2):yyyy-MM-ddTHH:mm:ssZ}";
        Computer.OllamaModels = pulled;
        Computer.Asks = (_, exe, args) =>
        {
            string what = $"{Path.GetFileNameWithoutExtension(exe)} {string.Join(" ", args)}";
            lock (asked) asked.Add(what);
            return Task.FromResult(what switch
            {
                "claude auth status" => ((int?)0, """{ "loggedIn": true, "authMethod": "claude.ai", "email": "ada@example.org", "subscriptionType": "max" }"""),
                "codex login status" => (codexSays.StartsWith("Not") ? 1 : 0, codexSays),
                "agy login --status" => (0, "Signed in as ada@example.org (Google OAuth)."),
                "agy models" => (0, "Fetching available models...\ngemini-a\tGemini A\nclaude-b\tClaude B\n"),
                "agy usage" => (0, $"Gemini Models\tWeekly Limit Remaining\t{week}\t{later}\nGemini Models\tFive Hour Limit Remaining\t100%\t{soon}\nClaude and GPT models\tFive Hour Limit Remaining\t0%\t{soon}\n"),
                _ => (0, $"{what} 1.2.3 (made up)"),
            });
        };

        // 53. What the tools say of themselves. Whose account it is is not kept, and Ollama's program is not started.
        var machine = new Machine(root);
        var look = await Computer.Find(machine);
        Computer.Tool Of(string via) => look.Tools.First(t => t.Via == via);
        Check(look.Tools.All(t => t.Here) && Of("claude") is { Version: "1.2.3", SignedIn: true, Account: "a claude.ai plan (max)" } && Of("codex").Account == "a ChatGPT plan" && Of("agy").Account == "a Google account"
              && Of("agy").Ids.SequenceEqual(new[] { "gemini-a", "claude-b" }) && Of("agy").Quotas is { Count: 3 } left && left[0] is { Of: "Gemini Models", Over: "weekly", Left: 0, Back: not null } && left[1].Over == "five-hour"
              && Of("ollama").Ids.SequenceEqual(new[] { "hf.co/someone/Big-GGUF:Q4", "nomic-embed-text:latest", "small-one:7b" }) && !asked.Any(x => x.StartsWith("ollama")) && !look.Tools.Any(t => t.ToString().Contains("ada@")),
            "each tool is asked for its version, its sign-in and what is left of its quota; whose account it is is not kept; Ollama's models are read from its folder, since its program would start its server");
        Check(Computer.SignedIn("claude", (1, """{ "loggedIn": false }""")) == (false, "") && Computer.SignedIn("claude", (0, """{ "loggedIn": true, "authMethod": "api_key" }""")).Account.Contains("billed by use")
              && Computer.SignedIn("claude", (0, "unknown command")) == (null, "") && Computer.SignedIn("codex", (1, "Not logged in")) == (false, "") && Computer.SignedIn("codex", (0, "Logged in using an API key - sk-abc")).Account == "an API key, which is billed by use"
              && Computer.SignedIn("agy", (1, "Not signed in.")) == (false, "") && Computer.SignedIn("agy", (null, "")) == (null, ""),
            "a tool that is signed out, one that uses an API key, and one that could not say are told apart");

        // 54. Who might hold each seat, from how each model stands.
        List<string> Who(string seat, List<Computer.Standing> stand) => Computer.Suggest(Computer.Seats.First(s => s.Name == seat), machine, n => stand.Any(s => s.Usable && s.Model.Name == n));
        string Why(List<Computer.Standing> stand, string model) => stand.First(s => s.Model.Name == model).Why;
        var all = Computer.Stand(machine, look);
        codexSays = "Not logged in";
        var noCodex = Computer.Stand(machine, await Computer.Find(machine));
        week = "40%";
        var google = Computer.Stand(machine, await Computer.Find(machine));
        var onlyCodex = Computer.Stand(machine, look with { Tools = look.Tools.Where(t => t.Via == "codex").ToList() });
        var silent = Computer.Stand(machine, look, new Dictionary<string, Computer.Tried> { ["claude-opus"] = new(false, 3, "", "somewhere"), ["gemini"] = new(true, 3, "READY", "") });
        Check(Who("framer", all).SequenceEqual(new[] { "claude-opus" }) && Who("pushback", all).SequenceEqual(new[] { "claude-sonnet", "codex" }) && Who("builder small", all).SequenceEqual(new[] { "claude-haiku" })
              && Why(all, "gemini").StartsWith("its weekly quota is used up until ") && Who("pushback", noCodex).SequenceEqual(new[] { "claude-sonnet" }) && Why(noCodex, "codex").Contains("signed out")
              && Who("pushback", google).SequenceEqual(new[] { "claude-sonnet", "gemini" }) && Who("builder", google).SequenceEqual(new[] { "claude-sonnet", "gemini" }) && Who("cataloger", google).SequenceEqual(new[] { "claude-sonnet" })
              && Computer.Seats.All(s => Who(s.Name, onlyCodex).SequenceEqual(new[] { "codex" })) && Who("framer", silent).SequenceEqual(new[] { "claude-sonnet" }) && silent.First(s => s.Model.Name == "gemini").Usable,
            "a seat goes to who is wanted in it and can be used now; the ones that question an answer, and the builders, have a second company's model where there is one; a model whose week is used up, that is signed out or that did not answer is passed over, and it is said why");

        // 55. This computer's file. It is outside Espalier, it is read in place of Espalier's, and it is not written over blindly.
        string Refused(Action does) { try { does(); return ""; } catch (EspalierError e) { return e.Message; } }
        var seats = Computer.Seats.ToDictionary(s => s.Name, s => string.Join(", ", Who(s.Name, all)));
        string Kept() => T.ReadText(Computer.MachineFile);
        string sharedWas = T.ReadText(Computer.SharedFile(root)), person = Refused(() => Computer.Save(root, new Dictionary<string, string>(seats) { ["binder"] = "Ada" }, Array.Empty<string>(), false));
        string reader = Refused(() => Computer.Save(root, new Dictionary<string, string>(seats) { ["binder"] = "small-one-7b" }, new[] { "small-one:7b" }, false));
        bool none = !Computer.Saved;
        string told = Computer.Save(root, new Dictionary<string, string>(seats) { ["builder small"] = "small-one-7b, claude-haiku", ["collision"] = "claude-sonnet, small-one-7b" }, new[] { "small-one:7b" }, false);
        var saved = new Machine(root);
        Check(person.Contains("Ada, named for binder, is not one of the models") && reader.Contains("can only read a message") && none && told.Contains("NOTIFY line was left out") && saved.From == Computer.MachineFile
              && saved.Setting("NOTIFY", "") == "" && saved.Setting("PARALLEL", "") == "claude 10, codex 2" && saved.Setting("NOTE", "") == "" && saved.Models.Count == 7 && saved.Models["small-one-7b"] is { Via: "ollama", Id: "small-one:7b", Tools: false }
              && saved.Seat("builder small") == "small-one-7b, claude-haiku" && saved.Seat("collision") == "claude-sonnet, small-one-7b" && saved.Seat("pushback") == "claude-sonnet, codex" && !Computer.Behind(root) && T.ReadText(Computer.SharedFile(root)) == sharedWas,
            "this computer's file has the tools, every model and the seats, is read in place of Espalier's own, and leaves that one as it was; a name that is no model, and a model that cannot do a seat's work, are refused");
        T.WriteText(Computer.MachineFile, Kept().Replace("claude 10, codex 2", "claude 4, codex 1"));
        T.Write(Computer.SharedFile(root), Shared("opus-2", "| claude-next | claude | next | yes | 900 |"));
        bool behind = Computer.Behind(root);
        var differs = Computer.Differs(root);
        bool known = new Machine(root).Models.ContainsKey("claude-next");
        Computer.Save(root, seats, Array.Empty<string>(), false);
        string mine = new Machine(root).Models["claude-opus"].Id, before = T.ReadText(Path.Combine(Path.GetDirectoryName(Computer.MachineFile)!, "machine.before.md"));
        Computer.Save(root, seats, Array.Empty<string>(), true);
        var taken = new Machine(root);
        Check(behind && differs.SequenceEqual(new[] { "claude-opus is opus-2 there, and opus-1 here", "claude-next is only there" }) && known && mine == "opus-1" && before.Contains("claude 4, codex 1") && before.Contains("builder small: small-one-7b")
              && taken.Models["claude-opus"].Id == "opus-2" && taken.Setting("PARALLEL", "") == "claude 4, codex 1" && taken.Setting("NOTIFY", "") == "" && taken.Models.ContainsKey("small-one-7b") && Computer.Differs(root).Count == 0 && !Computer.Behind(root),
            "saved again it keeps what was changed by hand; it is said when Espalier's own list has changed since, its models are taken only where that is asked for, and a model only it lists is not taken for a person");

        // 56. A new application begins with these seats. One there was keeps its own until its owner says otherwise.
        T.Write(Path.Combine(tmp, "pack53", "pack.md"), new[] { "PACK: p", $"PLATFORM: {tmp}" });
        App Made(string name)
        {
            string home = Path.Combine(tmp, name);
            Directory.CreateDirectory(home);
            Setup.Init(root, home, new() { ["pack"] = Path.Combine(tmp, "pack53"), ["owner"] = "Ada" });
            return new App(root, home);
        }
        var app = Made("computer-one");
        string begun = string.Join(" / ", app.Seat("framer").Concat(app.Seat("pushback")));
        app.L53("cataloger", "Bea"); app.L53("binder", "gemini");
        Computer.Save(root, new Dictionary<string, string>(seats) { ["framer"] = "claude-sonnet", ["builder small"] = "big-gguf-q4" }, new[] { "hf.co/someone/Big-GGUF:Q4" }, false);
        bool stayed = app.Seat("framer").SequenceEqual(new[] { "claude-opus" }) && !app.Machine.Models.ContainsKey("big-gguf-q4");
        string took = Owner.TakeSeats(app, "Ada");
        Check(begun == "claude-opus / claude-sonnet / codex" && stayed && took.Contains("framer, binder, builder small") && took.Contains("A person holds cataloger") && app.Seat("framer").SequenceEqual(new[] { "claude-sonnet" })
              && app.Seat("cataloger").SequenceEqual(new[] { "Bea" }) && app.Seat("owner").SequenceEqual(new[] { "Ada" }) && app.SeatModels("builder small").Select(m => m.Name).SequenceEqual(new[] { "big-gguf-q4" })
              && Made("computer-two").Seat("framer").SequenceEqual(new[] { "claude-sonnet" }) && Owner.TakeSeats(app).StartsWith("Nothing in computer-one was changed"),
            "a new application begins with this computer's seats; one there was takes them only when asked, keeps what a person holds, and knows a model that was added since it was opened");

        // 57. The page. Looking begins by itself and calls no model. A model is sent a line only at the button.
        File.Delete(Computer.MachineFile);
        codexSays = "Logged in using ChatGPT";
        int calls = 0;
        Callers.Script = (job, _) => { Interlocked.Increment(ref calls); return job.Model == "s-mute" ? "" : "READY"; };
        var site = new Site(root);
        var r = new PageRuns();
        string Get(string path) => Ask.Respond(site, "GET", path, "", "tok", r).Content;
        (string Status, string Type, string Content, string? Location) Post(params (string Name, string Value)[] form) =>
            Ask.Respond(site, "POST", "/computer", string.Join("&", form.Select(f => $"{Uri.EscapeDataString(f.Name)}={Uri.EscapeDataString(f.Value)}")), "tok", r);
        async Task Until(Func<bool> so) { for (int i = 0; i < 400 && !so(); i++) await Task.Delay(25); }
        string start = Get("/"), first = Get("/computer");
        await Until(() => r.Computer.Found != null && !r.Computer.Now);
        string page = Get("/computer"), old = Post(("token", "old"), ("do", "save")).Content;
        string Sent(string name) => Regex.Match(page, $"name=\"seat {name}\" value=\"([^\"]*)\"").Groups[1].Value;
        var form = Computer.Seats.Select(s => ("seat " + s.Name, Sent(s.Name))).Prepend(("do", "save")).Prepend(("token", "tok")).ToArray();
        string wrong = Post(form.Select(f => f.Item1 == "seat binder" ? (f.Item1, "Ada") : f).ToArray()).Content;
        bool unsaved = !Computer.Saved;
        var done = Post(form);
        Check(start.Contains("href=\"/computer\">Look at this computer</a>") && first.Contains("Looking at what is installed") && first.Contains("data-at=\"/computer\"") && page.Contains("signed in with a claude.ai plan (max)") && page.Contains("<b>none left</b>")
              && Sent("pushback") == "claude-sonnet, codex" && Regex.Match(page, "data-version=\"([^\"]*)\"").Groups[1].Value != Regex.Match(first, "data-version=\"([^\"]*)\"").Groups[1].Value && old.Contains("out of date")
              && wrong.Contains("Ada, named for binder") && wrong.Contains("name=\"seat binder\" value=\"Ada\"") && unsaved && done.Location == "/computer?done=APP.told" && Computer.Saved && Get("/computer").Contains("As you saved it.") && !Get("/").Contains("Look at this computer</a>")
              && calls == 0 && !page.Contains("ada@"),
            "the page looks at this computer by itself, suggests who holds each seat, and keeps nothing until it is saved; what was typed wrong is still there to mend, and no model is called");
        // The programs here are not programs, so none of them answers, and the page says so and passes them over.
        Post(("token", "tok"), ("do", "try"));
        await Until(() => r.Computer.Waiting.IsEmpty);
        string tried = Get("/computer");
        var came = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        await Computer.Try(root, new[] { new Model("s-one", "script", "-", true, 60), new Model("s-mute", "script", "-", true, 60) }, CancellationToken.None, (m, x) => came[m.Name] = x.Answered);
        Check(r.Computer.Tried.Count == 7 && r.Computer.Tried.Values.All(x => !x.Answered) && tried.Contains("did not answer when it was tried") && tried.Contains("No model can be used here yet") && came["s-one"] && !came["s-mute"] && calls == 2,
            "at the button each model that can be called is sent one line, and one that does not answer is passed over in what is suggested");

        File.Delete(Computer.MachineFile);
        (Computer.Asks, Computer.OllamaModels, Callers.Script) = (asks, models, script);
    }

    /// <summary>Gives a seat of an application to someone, as its owner does by hand.</summary>
    static void L53(this App a, string seat, string to)
    {
        var lines = T.Read(a.Rel("roles.md"));
        T.Set(lines, seat, to);
        T.Write(a.Rel("roles.md"), lines);
        a.RereadSeats(always: true);
    }
}
