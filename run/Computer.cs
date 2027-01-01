using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// What this computer has for Espalier to call: the tools, whether each is signed in, and what is left of a quota where
/// a tool says so. From that, who might hold each seat, and the file that keeps it for this computer alone.
/// Looking calls no model. Only Try does.
/// </summary>
static class Computer
{
    // ---------- the file ----------

    /// <summary>
    /// This computer's own machine.md, outside Espalier's folder, which goes to everyone who clones it. Where there is one it
    /// is read in place of Espalier's. The self-check keeps its own, and ESPALIER_MACHINE names another.
    /// </summary>
    public static string MachineFile = Environment.GetEnvironmentVariable("ESPALIER_MACHINE") is { Length: > 0 } named ? named
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Espalier", "machine.md");

    public static bool Saved => File.Exists(MachineFile);
    public static string SharedFile(string root) => Path.Combine(root, "machine.md");
    public static string FileOf(string root) => Saved ? MachineFile : SharedFile(root);

    static readonly Regex SettingLine = new(@"^([A-Z][A-Z ]*[A-Z]):\s*(.*)$");

    /// <summary>The settings of a machine file, in order: the lines before its notes that begin with a label in capitals.</summary>
    static List<(string Label, string Value)> Settings(IEnumerable<string> lines) =>
        lines.TakeWhile(l => !l.StartsWith("## ")).Select(l => SettingLine.Match(l.TrimEnd())).Where(m => m.Success).Select(m => (m.Groups[1].Value, m.Groups[2].Value.Trim())).ToList();

    const string Against = "SAVED AGAINST";

    /// <summary>What Espalier's own file says, without its notes, in a few characters: whether it has changed since is told by it.</summary>
    static string Print(string root)
    {
        var shared = new Machine(SharedFile(root), null);
        string all = string.Join("\n", Settings(shared.Lines).Select(s => $"{s.Label}: {s.Value}").Concat(shared.Models.Values.Select(m => m.ToString())));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(all)))[..12];
    }

    /// <summary>Whether Espalier's own file has changed since this computer's was saved, as a new model's name there does.</summary>
    public static bool Behind(string root) => Saved && T.Get(T.Read(MachineFile), Against) is { Length: > 0 } then && then != Print(root);

    /// <summary>Each model that Espalier's own file has otherwise than this computer's, in words.</summary>
    public static List<string> Differs(string root)
    {
        if (!Saved) return new();
        var mine = new Machine(MachineFile, null);
        return new Machine(SharedFile(root), null).Models.Values.Where(s => !mine.Models.TryGetValue(s.Name, out var m) || m != s)
            .Select(s => mine.Models.TryGetValue(s.Name, out var m) ? m.Id != s.Id ? $"{s.Name} is {s.Id} there, and {m.Id} here" : $"{s.Name} has other settings there" : $"{s.Name} is only there").ToList();
    }

    // ---------- what is found ----------

    /// <summary>What a tool says is left of a quota: of which models, over what time, how many percent, and when it is whole again.</summary>
    public sealed record Quota(string Of, string Over, int Left, DateTimeOffset? Back);

    /// <summary>One tool. SignedIn is null where that could not be told or there is nothing to sign in to. Ids are the models it says it can run.</summary>
    public sealed record Tool(string Via, string Title, string Exe, bool Here, string Version, bool? SignedIn, string Account, List<string> Ids, List<Quota> Quotas);

    public sealed record Look(DateTimeOffset At, List<Tool> Tools)
    {
        /// <summary>How each program stands that a kit found here says its way of working uses.</summary>
        public List<Kit.Stands> Needs { get; init; } = new();
    }

    static readonly (string Via, string Title)[] Kinds = { ("claude", "Claude Code"), ("codex", "Codex"), ("agy", "Antigravity"), ("ollama", "Ollama"), ("git", "git") };

    /// <summary>Where Ollama keeps the models it has pulled.</summary>
    public static string OllamaModels = Environment.GetEnvironmentVariable("OLLAMA_MODELS") is { Length: > 0 } kept ? kept
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ollama", "models");

    /// <summary>Asks a tool something that calls no model, and returns all it printed. Null for the code where it could not be asked. The self-check puts its own here.</summary>
    public static Func<Machine, string, string[], Task<(int? Code, string Said)>> Asks = Start;

    /// <summary>Looks at every tool at once, and for what the kits need. No model is called.</summary>
    public static async Task<Look> Find(Machine machine, IEnumerable<Kit>? kits = null)
    {
        var needs = Kit.Look(machine, kits ?? Array.Empty<Kit>());
        var tools = await Task.WhenAll(Kinds.Select(k => One(machine, k.Via, k.Title)));
        return new Look(DateTimeOffset.Now, tools.ToList()) { Needs = await needs };
    }

    static async Task<Tool> One(Machine machine, string via, string title)
    {
        string exe = Callers.Exe(machine, via.ToUpperInvariant(), via);
        var tool = new Tool(via, title, exe, File.Exists(exe), "", null, "", new(), new());
        if (!tool.Here) return tool;
        // Ollama's program starts its server, whatever it is asked. So it is asked nothing, and its folder is read.
        if (via == "ollama") return tool with { Ids = Pulled() };
        Task<(int? Code, string Said)> Ask(params string[] args) => Asks(machine, exe, args);
        var version = Ask("--version");
        var signIn = via switch { "claude" => Ask("auth", "status"), "codex" => Ask("login", "status"), "agy" => Ask("login", "--status"), _ => null };
        var ids = via == "agy" ? Ask("models") : null;
        var usage = via == "agy" ? Ask("usage") : null;
        tool = tool with { Version = Regex.Match((await version).Said, @"\d+(\.\d+)+").Value };
        if (signIn == null) return tool;
        var (signedIn, account) = SignedIn(via, await signIn);
        tool = tool with { SignedIn = signedIn, Account = account };
        // Signed out, what it prints of its models and its quota is about nobody.
        return ids == null || usage == null || signedIn == false ? tool : tool with { Ids = IdsIn((await ids).Said), Quotas = QuotasIn((await usage).Said) };
    }

    const string ByUse = "an API key, which is billed by use";

    /// <summary>Whether a tool is signed in, and to what kind of account. Whose it is is not kept.</summary>
    public static (bool? In, string Account) SignedIn(string via, (int? Code, string Said) told)
    {
        string said = told.Said;
        if (told.Code == null) return (null, "");
        if (via == "claude")
        {
            int from = said.IndexOf('{'), to = said.LastIndexOf('}');
            if (from < 0 || to < from) return (null, "");
            try
            {
                using var doc = JsonDocument.Parse(said[from..(to + 1)]);
                string Of(string name) => doc.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                if (!doc.RootElement.TryGetProperty("loggedIn", out var on)) return (null, "");
                if (on.ValueKind != JsonValueKind.True) return (false, "");
                string method = Of("authMethod"), plan = Of("subscriptionType");
                return (true, method == "claude.ai" ? $"a claude.ai plan{(plan.Length > 0 ? $" ({plan})" : "")}" : method.Contains("api_key") ? ByUse : method);
            }
            catch (JsonException) { return (null, ""); }
        }
        if (Regex.IsMatch(said, @"\bnot (logged|signed) in\b", RegexOptions.IgnoreCase)) return (false, "");
        if (via == "codex")
            return said.Contains("ChatGPT") ? (true, "a ChatGPT plan") : said.Contains("API key", StringComparison.OrdinalIgnoreCase) ? (true, ByUse) : told.Code == 0 ? (null, "") : (false, "");
        return told.Code != 0 ? (false, "") : said.Contains("signed in", StringComparison.OrdinalIgnoreCase) ? (true, "a Google account") : (null, "");
    }

    /// <summary>The ids in what "agy models" prints: one to a line, a tab, and its name in full.</summary>
    static List<string> IdsIn(string said) => said.Split('\n').Select(l => l.Split('\t')).Where(p => p.Length > 1 && Regex.IsMatch(p[0], @"^[A-Za-z0-9][\w.\-]*$")).Select(p => p[0]).ToList();

    /// <summary>What "agy usage" prints: the models, the limit, the percent left and when it is whole again, with tabs between.</summary>
    static List<Quota> QuotasIn(string said) =>
        said.Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(p => p.Length > 2 && int.TryParse(p[2].Trim().TrimEnd('%'), out _))
            .Select(p => new Quota(p[0].Trim(), Regex.Replace(p[1], @"\s*Limit Remaining\s*$", "", RegexOptions.IgnoreCase).Trim().ToLowerInvariant().Replace(' ', '-'), int.Parse(p[2].Trim().TrimEnd('%')),
                p.Length > 3 && DateTimeOffset.TryParse(p[3], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var back) ? back.ToLocalTime() : null)).ToList();

    /// <summary>The models Ollama has pulled, read from its folder: one file to each, under where it came from and its name.</summary>
    static List<string> Pulled()
    {
        string dir = Path.Combine(OllamaModels, "manifests");
        try
        {
            return !Directory.Exists(dir) ? new() : Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/').Split('/')).Where(p => p.Length > 2)
                .Select(p => Regex.Replace(string.Join("/", p[..^1]), @"^registry\.ollama\.ai/(library/)?", "") + ":" + p[^1]).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
    }

    static async Task<(int? Code, string Said)> Start(Machine machine, string exe, string[] args)
    {
        var psi = new ProcessStartInfo(exe)
        {
            WorkingDirectory = Path.GetTempPath(), UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string arg in args) psi.ArgumentList.Add(arg);
        // As a role call is made: an API key in the environment would be reported in place of the sign-in that calls use.
        foreach (string k in machine.List("STRIP", Callers.DefaultStrip)) psi.Environment.Remove(k);
        try
        {
            using var p = Process.Start(psi)!;
            try
            {
                p.StandardInput.Close();
                var all = Task.WhenAll(p.StandardOutput.ReadToEndAsync(), p.StandardError.ReadToEndAsync());
                await Task.WhenAll(all, p.WaitForExitAsync()).WaitAsync(TimeSpan.FromSeconds(20));
                return (p.ExitCode, string.Join("\n", await all));
            }
            catch (TimeoutException)
            {
                try { p.Kill(entireProcessTree: true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                return (null, "");
            }
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { return (null, ""); }
    }

    // ---------- how each model stands ----------

    /// <summary>What came of sending a model one line.</summary>
    public sealed record Tried(bool Answered, double Seconds, string Said, string Folder);

    /// <summary>A model of the machine file as things are here. Usable: it may be suggested for a seat. Callable: it can be sent a line. Why says how it stands.</summary>
    public sealed record Standing(Model Model, bool Usable, bool Callable, string Why);

    public static List<Standing> Stand(Machine machine, Look look, IReadOnlyDictionary<string, Tried>? tried = null) =>
        machine.Models.Values.Select(m => Stands(m, look.Tools.FirstOrDefault(t => t.Via == m.Via), tried != null && tried.TryGetValue(m.Name, out var x) ? x : null)).ToList();

    static Standing Stands(Model m, Tool? t, Tried? tried)
    {
        if (t == null) return new(m, false, false, $"there is no tool {m.Via} to run it");
        if (!t.Here) return new(m, false, false, $"{t.Title} was not found here");
        if (t.SignedIn == false) return new(m, false, false, $"{t.Title} is signed out. To sign in: {SignIn(t)}");
        if (m.Via == "ollama" && !t.Ids.Any(i => SameId(i, m.Id))) return new(m, false, false, $"not pulled. To get it: ollama pull {m.Id}");
        if (tried is { Answered: true }) return new(m, true, true, $"answered in {tried.Seconds:0} s");
        if (tried != null) return new(m, false, true, $"did not answer when it was tried. See {tried.Folder}");
        if (m.Via == "agy" && m.Id != "default" && t.Ids.Count > 0 && !t.Ids.Contains(m.Id)) return new(m, false, true, $"{m.Id} is not among the models of this account");
        // Google's own models have one quota there, and the other companies' models another. The tool's own choice is one of Google's.
        bool others = Regex.IsMatch(m.Id, "^(claude|gpt)");
        if (t.Quotas.Where(q => q.Left <= 0 && !q.Of.StartsWith("Gemini", StringComparison.OrdinalIgnoreCase) == others).OrderByDescending(q => q.Back ?? DateTimeOffset.MaxValue).FirstOrDefault() is { } none)
            // One that is back within a day is no reason to give a seat to another model.
            return new(m, none.Back != null && none.Back < DateTimeOffset.Now.AddDays(1), true, $"its {none.Over} quota is used up{(none.Back is { } back ? $" until {back:yyyy-MM-dd HH:mm}" : "")}");
        return new(m, true, true, t.SignedIn == null && m.Via != "ollama" ? "found. Whether it is signed in could not be told" : "ready");
    }

    static bool SameId(string a, string b) => string.Equals(a, b.Contains(':') ? b : b + ":latest", StringComparison.OrdinalIgnoreCase);

    static string SignIn(Tool t) =>
        $"{(File.Exists(Callers.Named(t.Via)) ? t.Via : $"{(OperatingSystem.IsWindows() ? "& " : "")}\"{t.Exe}\"")} {(t.Via == "claude" ? "auth login" : "login")}";

    /// <summary>The models Ollama has here that the machine file does not list.</summary>
    public static List<string> Unlisted(Machine machine, Look look) =>
        look.Tools.Where(t => t.Via == "ollama").SelectMany(t => t.Ids).Where(i => !i.Contains("embed") && !machine.Models.Values.Any(m => m.Via == "ollama" && SameId(i, m.Id))).ToList();

    // ---------- who might hold each seat ----------

    /// <summary>A seat that models hold: who is wanted in it, in order, whether two companies' models should be, and what it does.</summary>
    public sealed record Seat(string Name, string[] Wants, bool Two, string Does);

    public static readonly Seat[] Seats =
    {
        new("cataloger", new[] { "claude-sonnet", "codex" }, false, "Reads the platform, part by part. The parts are shared out."),
        new("framer", new[] { "claude-opus" }, false, "Writes what the application is, from your words. Everything rests on it."),
        new("surveyor", new[] { "claude-opus" }, false, "Finds what the platform has for this application."),
        new("decomposer", new[] { "claude-opus" }, false, "Breaks it down into systems and pieces, and writes each spec."),
        new("binder", new[] { "claude-sonnet" }, false, "Ties each piece to the parts of the platform it uses."),
        new("question-writer", new[] { "claude-opus", "codex" }, true, "Puts a question to you, each model on its own."),
        new("pushback", new[] { "claude-sonnet", "codex" }, true, "Questions your answers. Another company's model sees other things."),
        new("collision", new[] { "claude-sonnet", "codex" }, true, "Finds where an answer goes against another."),
        new("answer-writer", new[] { "claude-sonnet" }, false, "Reads your answer back as a rule."),
        new("builder", new[] { "claude-sonnet", "codex" }, true, "Builds the versions of a piece, each model in turn, so that they differ."),
        new("builder small", new[] { "claude-haiku" }, false, "Builds the small pieces first."),
        new("comparer", new[] { "claude-sonnet" }, false, "Tries the versions side by side and says what it saw."),
        new("overseer", new[] { "claude-opus" }, false, "Looks all the questions over together."),
        new("outfitter", new[] { "claude-opus" }, false, "Chooses what the application is built with."),
        new("repair", new[] { "claude-opus" }, false, "Changes the platform, only when you start it."),
        new("stand-in", new[] { "claude-opus" }, false, "Answers as you would, where you leave it to."),
    };

    /// <summary>Who takes a seat when nobody wanted in it can: the nearest first.</summary>
    static readonly string[] Instead = { "claude-opus", "claude-sonnet", "codex", "gemini", "claude-fable", "claude-haiku" };

    /// <summary>A model that can only read a message and reply cannot hold a seat whose role has to read the platform or run something.</summary>
    static bool CanHold(Seat seat, Model m) => m.Tools || !Flow.NeedTools.Contains(seat.Name);

    /// <summary>
    /// Who might hold a seat, of the models that can be used here. Empty where there is nobody.
    /// </summary>
    public static List<string> Suggest(Seat seat, Machine machine, Func<string, bool> usable)
    {
        bool Can(string n) => machine.Models.TryGetValue(n, out var m) && usable(n) && CanHold(seat, m);
        string Via(string n) => machine.Models[n].Via;
        var holds = seat.Wants.Where(Can).ToList();
        // A local model is suggested only where there is no other: no build by one was ever chosen.
        var others = Instead.Concat(machine.Models.Keys).Distinct().Where(Can).OrderBy(n => Via(n) == "ollama").ToList();
        if (holds.Count == 0 && others.Count > 0) holds.Add(others[0]);
        if (seat.Two && holds.Count > 0 && holds.All(n => Via(n) == Via(holds[0])) && others.FirstOrDefault(n => Via(n) != Via(holds[0]) && Via(n) != "ollama") is { } second) holds.Add(second);
        return holds;
    }

    /// <summary>Why a suggestion is not simply who is wanted in the seat. Empty where it is.</summary>
    public static string WhyNot(Seat seat, IEnumerable<Standing> standing) =>
        string.Join("; ", seat.Wants.Select(w => (w, s: standing.FirstOrDefault(x => x.Model.Name == w))).Where(x => x.s is not { Usable: true }).Select(x => $"{x.w}: {x.s?.Why ?? "not in the list of models"}"));

    // ---------- saving it ----------

    /// <summary>
    /// Writes this computer's file: the settings and models there were, with each tool where it is here, the local models
    /// added, and who holds each seat in a new application. Refused where a seat names what is no model. Returns what to say of it.
    /// </summary>
    /// <param name="newer">Take the models as Espalier's own file has them now, where the two differ.</param>
    public static string Save(string root, IReadOnlyDictionary<string, string> seats, IEnumerable<string> locals, bool newer)
    {
        bool first = !Saved;
        var shared = new Machine(SharedFile(root), null);
        var was = new Machine(root);
        var models = was.Models.Values.Select(m => newer && shared.Models.TryGetValue(m.Name, out var s) ? s : m).ToList();
        foreach (string id in locals.Where(i => i.Length > 0 && !i.Contains('|') && !models.Any(m => m.Via == "ollama" && SameId(i, m.Id))))
        {
            string name = T.Slug(id.Split('/')[^1].Replace(":latest", "").Replace(':', '-')).ToLowerInvariant();
            for (int i = 2; models.Any(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); i++) name = Regex.Replace(name, @"_\d+$", "") + "_" + i;
            models.Add(new Model(name, "ollama", id, false, 900));
        }
        var held = Seats.Select(s => (Seat: s, Holders: (seats.GetValueOrDefault(s.Name) ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct().ToList())).ToList();
        foreach (var (seat, holders) in held)
        {
            if (holders.Count == 0) throw new EspalierError($"Nobody holds {seat.Name}. Name a model for it. Nothing was saved.");
            foreach (string h in holders)
            {
                var m = models.FirstOrDefault(x => x.Name.Equals(h, StringComparison.OrdinalIgnoreCase))
                        ?? throw new EspalierError($"{h}, named for {seat.Name}, is not one of the models: {string.Join(", ", models.Select(x => x.Name))}. A person is given a seat in an application's own roles.md. Nothing was saved.");
                if (!CanHold(seat, m)) throw new EspalierError($"{h} can only read a message and reply, and {seat.Name} has to read files or run something. Nothing was saved.");
            }
        }

        var settings = Settings(was.Lines).Where(s => s.Label != Against).ToList();
        settings.AddRange(Settings(shared.Lines).Where(s => s.Label != "NOTIFY" && settings.All(x => x.Label != s.Label)));
        settings = settings.Select(s => Kinds.Any(k => k.Via.ToUpperInvariant() == s.Label) ? (s.Label, Callers.Line(s.Label, s.Value)) : s).ToList();
        // Espalier's file goes from one computer to the next, and what it says to start for a notice may be on only one of them.
        string dropped = "";
        if (first && settings.FindIndex(s => s.Label == "NOTIFY") is >= 0 and var n && !Starts(settings[n].Value))
        {
            dropped = " Its NOTIFY line was left out: what it starts is not on this computer.";
            settings.RemoveAt(n);
        }
        settings.Add((Against, Print(root)));

        var text = new List<string>
        {
            "# This computer", "",
            "What Espalier may call on this computer, and who holds each seat in a new application. It is read in",
            $"place of {SharedFile(root).Replace('\\', '/')},",
            "which says what each line means. Saved " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ". It may be changed by hand. Saving it from Espalier's page",
            "keeps the lines and the models here, and puts the file as it was beside it, in machine.before.md.", "",
        };
        text.AddRange(settings.Select(s => $"{s.Label}: {s.Value}"));
        text.AddRange(new[] { "", "| name | via | id | tools | limit |", "|---|---|---|---|---|" });
        text.AddRange(models.Select(m => $"| {m.Name} | {m.Via} | {m.Id} | {(m.Tools ? "yes" : "no")} | {m.Limit} |"));
        text.AddRange(new[] { "", "## Who holds each seat in a new application", "" });
        text.AddRange(held.Select(h => $"{h.Seat.Name}: {string.Join(", ", h.Holders)}"));
        // Written beside it first, so that a run that begins in this moment reads one or the other, whole.
        string file = MachineFile, next = file + ".new";
        T.Write(next, text);
        if (!first) File.Copy(file, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file))!, "machine.before.md"), true);
        File.Move(next, file, true);
        return $"Saved for this computer, in {file}.{dropped} New applications begin with these seats. A run that is going keeps what it began with.";
    }

    /// <summary>Whether a command line names what is on this computer: its program, and each whole path given to it.</summary>
    static bool Starts(string command)
    {
        var parts = Persistent.Split(command);
        return parts.Count > 0 && File.Exists(Callers.Named(parts[0])) && parts.Skip(1).Where(Path.IsPathFullyQualified).All(p => File.Exists(p) || Directory.Exists(p));
    }

    // ---------- trying the models ----------

    /// <summary>Sends each model one line, as a role call is made, and tells of each as it answers. Every model that is not on this computer itself is tried at once.</summary>
    public static async Task Try(string root, IReadOnlyCollection<Model> models, CancellationToken ct, Action<Model, Tried> each, Action<string>? note = null)
    {
        Scratch.OldTries();
        string tmp = Path.Combine(Path.GetTempPath(), "espalier-models-" + Guid.NewGuid().ToString("N")[..8]);
        async Task One(Model m)
        {
            string dir = Path.Combine(tmp, T.Slug(m.Name));
            try
            {
                T.Write(Path.Combine(dir, App.StateFolder, "app.md"), new[] { "APP: try" });
                var a = new App(root, dir);
                string callDir = a.NewCallDir("try", "app", m.Name), role = Path.Combine(callDir, "role.md");
                Process? server = null;
                try
                {
                    // The local model server is started as a run starts it, and stopped again. Left to the tool, a server of
                    // its own would start with its own context length and stay running, and every later run would use it.
                    if (m.Via == "ollama")
                    {
                        server = Callers.StartOllamaServer(a, out var told);
                        note?.Invoke(server != null ? told.Replace("when this run ends", "when this check ends") : told);
                    }
                    T.WriteText(role, "Reply with the single word READY and nothing else.");
                    var prep = new Prepared("Are you there?\n", Path.Combine(callDir, "work"), new(), new(), false, false);
                    var r = await Callers.Run(a, new Job("try", "app", m.Name), m, prep, role, callDir, ct);
                    string said = T.OneLine(T.Clean(r.Reply));
                    each(m, new Tried(r.ExitCode == 0 && said.Length > 0, r.Seconds, $"{(said.Length > 60 ? said[..60] : said)} {r.Note}".Trim(), callDir));
                }
                finally
                {
                    if (server is { HasExited: false }) try { server.Kill(true); } catch (InvalidOperationException) { }
                    Scratch.Clear(a, callDir);
                }
            }
            catch (Exception e) when (e is EspalierError or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or OperationCanceledException)
            {
                each(m, new Tried(false, 0, T.OneLine(e.Message), dir));
            }
        }
        async Task InTurn(IEnumerable<Model> some) { foreach (var m in some) await One(m); }
        await Task.WhenAll(models.Where(m => m.Via != "ollama").Select(One).Append(InTurn(models.Where(m => m.Via == "ollama"))));
    }
}
