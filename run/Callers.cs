using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Espalier;

record CallResult(int? ExitCode, double Seconds, string Reply, string Note)
{
    /// <summary>What kept the call from writing files, where the tool says so: how often, and the reason it was first given.</summary>
    public string Refused { get; init; } = "";

    /// <summary>The tool itself failed, as it does at a usage limit, after it had begun. Whatever the call left is not a reply.</summary>
    public bool ToolFailed { get; init; }
}

/// <summary>
/// How each model is called. The command lines are the ones the two replay runs used
/// (C:\setrun\replay2\run\calls.py), with these changes: the role's working folder and the
/// folders it may read are set per call, a Claude Code tool run is kept from editing the
/// platform by a deny rule instead of the read confinement that refused shell commands in
/// the replay, and each Codex call has its own last-message file so calls can run side by side.
/// The Antigravity CLI was not in those runs: its command line is from the tool's documentation.
/// No call uses a paid API: the key variables are removed from every call's environment.
/// </summary>
static class Callers
{
    /// <summary>The scripted model the self-check uses in place of a real one.</summary>
    public static Func<Job, string, string>? Script;

    public static async Task<CallResult> Run(App a, Job job, Model m, Prepared prep, string roleFile, string callDir, CancellationToken ct)
    {
        Directory.CreateDirectory(prep.Cwd);
        var msg = Encoding.UTF8.GetBytes(prep.Message);
        int toolLimit = int.TryParse(a.Machine.Setting("TOOL LIMIT", "1800"), out var tl) ? tl : 1800;
        return m.Via switch
        {
            "claude" => prep.Tools ? await ClaudeTool(a, m, prep, roleFile, msg, callDir, toolLimit, ct)
                                   : await ClaudeText(a, m, prep, roleFile, msg, callDir, ct),
            "codex" => await Codex(a, m, prep, roleFile, msg, callDir, prep.Tools ? toolLimit : m.Limit, ct),
            "agy" => await Agy(a, m, prep, roleFile, callDir, prep.Tools ? toolLimit : m.Limit, ct),
            "ollama" => await Ollama(a, m, prep, roleFile, msg, callDir, ct),
            "script" => RunScript(job, prep),
            _ => new CallResult(-1, 0, "", $"machine.md gives '{m.Via}' as the way to call {m.Name}; it must be claude, codex, agy or ollama"),
        };
    }

    static CallResult RunScript(Job job, Prepared prep)
    {
        var reply = Script?.Invoke(job, prep.Message) ?? "";
        if (!prep.Tools) return new CallResult(0, 0, reply, "scripted");
        // A scripted model that has tools behaves as a real one should: it leaves its files under
        // the _out/ folder its task names, and replies with its labeled lines only.
        if (job.Role == "builder") File.WriteAllText(Path.Combine(prep.Cwd, "Piece.cs"), "// scripted\n");
        var (files, lines) = T.SplitReply(reply);
        foreach (var f in files) T.WriteText(Path.Combine(prep.Out, f.Path.Replace('/', Path.DirectorySeparatorChar)), f.Content);
        return new CallResult(0, 0, lines, "scripted");
    }

    // ---------- Claude Code ----------

    static async Task<CallResult> ClaudeText(App a, Model m, Prepared prep, string roleFile, byte[] msg, string callDir, CancellationToken ct)
    {
        var args = new List<string> { "-p" };
        if (Safe(a)) args.Add("--safe-mode");
        args.AddRange(new[] { "--disallowedTools", "*", "--no-session-persistence", "--model", m.Id, "--system-prompt-file", roleFile });
        Effort(a, m, args, callDir);
        var outFile = Path.Combine(callDir, "stdout.txt");
        var (rc, secs) = await Proc(a, Exe(a, "CLAUDE", "claude"), args, msg, prep.Cwd, outFile, Path.Combine(callDir, "stderr.txt"), m.Limit, ct, ClaudeEnv(a));
        return new CallResult(rc, secs, rc == null ? Unfinished(m.Limit, "") : T.ReadText(outFile), "");
    }

    /// <summary>
    /// How hard a Claude model is asked to think. machine.md says: "CLAUDE EFFORT: high" for every Claude call, or
    /// names a model or a role: "CLAUDE EFFORT: claude-fable high, framer xhigh, architect xhigh". What is said
    /// for the role comes first, then what is said for the model, then what is said for all. With no line, the
    /// model's own default.
    /// </summary>
    static void Effort(App a, Model m, List<string> args, string callDir)
    {
        string role = T.OneLine(T.Get(T.Read(Path.Combine(callDir, "call.md")), "ROLE"));
        string? forAll = null, forModel = null, forRole = null;
        foreach (string part in a.Machine.Setting("CLAUDE EFFORT", "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var w = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (w.Length == 1) forAll = w[0];
            else if (w.Length == 2 && w[0] == role) forRole = w[1];
            else if (w.Length == 2 && w[0] == m.Name) forModel = w[1];
        }
        if ((forRole ?? forModel ?? forAll) is { } level) args.AddRange(new[] { "--effort", level });
    }

    /// <summary>
    /// What a Claude Code call with tools is allowed: what machine.md names, and then what the application's kit adds,
    /// such as the tools of a server that has the platform's documents. A kit can add to the list and take nothing
    /// from it. A server's tools are there only where the person set the server up, and not at all in safe mode.
    /// </summary>
    public static List<string> ClaudeTools(App a)
    {
        var tools = a.Machine.List("CLAUDE TOOLS", "Read, Glob, Grep, Edit, Write, Bash, PowerShell, WebSearch, WebFetch, Skill").ToList();
        if (a.Kit() is { } kit) tools.AddRange(kit.ClaudeTools.Where(t => !tools.Contains(t, StringComparer.OrdinalIgnoreCase)));
        return tools;
    }

    static async Task<CallResult> ClaudeTool(App a, Model m, Prepared prep, string roleFile, byte[] msg, string callDir, int limit, CancellationToken ct)
    {
        var args = new List<string> { "-p" };
        // Safe mode leaves the user's own Claude Code setup out of the call. A repair runs without it,
        // so the platform's own instructions and hooks apply.
        if (!prep.OwnRules && Safe(a)) args.Add("--safe-mode");
        args.AddRange(new[] { "--no-session-persistence", "--permission-mode", "dontAsk", "--allowedTools" });
        args.AddRange(ClaudeTools(a));
        args.AddRange(new[] { "--model", m.Id, "--append-system-prompt-file", roleFile });
        Effort(a, m, args, callDir);
        if (prep.Protect.Count > 0)
        {
            var deny = prep.Protect.Select(p => p.EndsWith("*.md")
                ? $"Edit({RulePath(Path.GetDirectoryName(p)!)}/*.md)"
                : $"Edit({RulePath(p)}/**)");
            var settings = Path.Combine(callDir, "settings.json");
            File.WriteAllText(settings, JsonSerializer.Serialize(new { permissions = new { deny } }));
            args.AddRange(new[] { "--settings", settings });
        }
        var dirs = prep.AddDirs.Where(Directory.Exists).ToList();
        if (dirs.Count > 0) { args.Add("--add-dir"); args.AddRange(dirs); }
        args.AddRange(new[] { "--output-format", "stream-json", "--verbose" });

        var log = Path.Combine(callDir, "log.jsonl");
        var (rc, secs) = await Proc(a, Exe(a, "CLAUDE", "claude"), args, msg, prep.Cwd, log, Path.Combine(callDir, "stderr.txt"), limit, ct, ClaudeEnv(a));
        string reply = "", note = "", lastText = "", refused = "";
        // What each command or edit that failed was answered with, by its id. The last event names the ones that were not allowed.
        var errors = new Dictionary<string, string>();
        foreach (var line in T.Read(log))
        {
            if (!line.StartsWith('{')) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var ev = doc.RootElement;
                var type = ev.TryGetProperty("type", out var t) ? t.GetString() : "";
                if (type == "assistant" && ev.TryGetProperty("message", out var message) && message.TryGetProperty("content", out var content))
                    foreach (var c in content.EnumerateArray())
                        if (c.TryGetProperty("type", out var ctype) && ctype.GetString() == "text" && c.TryGetProperty("text", out var text))
                            lastText = text.GetString() ?? "";
                if (type == "user" && ev.TryGetProperty("message", out var back) && back.TryGetProperty("content", out var results) && results.ValueKind == JsonValueKind.Array)
                    foreach (var c in results.EnumerateArray())
                        if (c.TryGetProperty("is_error", out var bad) && bad.ValueKind == JsonValueKind.True && c.TryGetProperty("tool_use_id", out var of) && c.TryGetProperty("content", out var why))
                            errors[of.GetString() ?? ""] = Words(why);
                if (type == "result")
                {
                    refused = NotAllowed(ev, errors);
                    reply = ev.TryGetProperty("result", out var r) ? r.GetString() ?? "" : "";
                    note = $"turns={(ev.TryGetProperty("num_turns", out var n) ? n.ToString() : "?")}" +
                           $" is_error={(ev.TryGetProperty("is_error", out var e) ? e.ToString() : "?")}" +
                           // How much of the call was the model. The rest is what its commands took.
                           (ev.TryGetProperty("duration_api_ms", out var api) && api.TryGetDouble(out double ms) ? $" model_seconds={ms / 1000:0}" : "");
                }
            }
            catch (JsonException) { }
        }
        if (rc == null) reply = Unfinished(limit, lastText);
        return new CallResult(rc, secs, reply, note) { Refused = refused };
    }

    /// <summary>The text of what a command or an edit was answered with: a string, or a list of blocks.</summary>
    static string Words(JsonElement content) => T.OneLine(content.ValueKind == JsonValueKind.String ? content.GetString()
        : content.ValueKind != JsonValueKind.Array ? "" : string.Join(" ", content.EnumerateArray().Select(b => b.ValueKind == JsonValueKind.Object && b.TryGetProperty("text", out var t) ? t.GetString() : "")));

    /// <summary>
    /// The edits that Claude Code did not allow in a call: how many, and the reason the first was given. A rule of the
    /// person's own, such as one that keeps a branch from being written to, refuses them this way, and the call then
    /// comes to nothing for a reason its reply may not name. A command that was not allowed is left out: roles are kept
    /// from some on purpose.
    /// </summary>
    public static string NotAllowed(JsonElement result, Dictionary<string, string> errors)
    {
        if (!result.TryGetProperty("permission_denials", out var denials) || denials.ValueKind != JsonValueKind.Array) return "";
        var ids = denials.EnumerateArray().Where(d => d.TryGetProperty("tool_name", out var tool) && tool.GetString() is "Edit" or "Write" or "MultiEdit" or "NotebookEdit")
            .Select(d => d.TryGetProperty("tool_use_id", out var id) ? id.GetString() ?? "" : "").ToList();
        if (ids.Count == 0) return "";
        string why = ids.Select(id => errors.GetValueOrDefault(id, "")).FirstOrDefault(w => w.Length > 0) ?? "no reason was given";
        return $"{ids.Count} {(ids.Count == 1 ? "edit was" : "edits were")} not allowed: {(why.Length > 300 ? why[..300].TrimEnd() + "..." : why)}";
    }

    static bool Safe(App a) => a.Machine.Setting("CLAUDE SAFE MODE", "no").StartsWith("y", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Outside safe mode, a call loads the user's Claude Code setup, and the skills of every folder
    /// it is given. This variable makes it load those folders' CLAUDE.md as well, so the platform's
    /// own instructions reach a role that only reads the platform.
    /// </summary>
    static Dictionary<string, string>? ClaudeEnv(App a) =>
        Safe(a) ? null : new Dictionary<string, string> { ["CLAUDE_CODE_ADDITIONAL_DIRECTORIES_CLAUDE_MD"] = "1" };

    /// <summary>A folder as a permission rule writes it: C:\Repos\X becomes //c/Repos/X.</summary>
    public static string RulePath(string folder)
    {
        var p = Path.GetFullPath(folder).Replace('\\', '/').TrimEnd('/');
        var m = Regex.Match(p, @"^([A-Za-z]):/(.*)$");
        return m.Success ? $"//{m.Groups[1].Value.ToLowerInvariant()}/{m.Groups[2].Value}" : "/" + p;
    }

    // ---------- Codex ----------

    static async Task<CallResult> Codex(App a, Model m, Prepared prep, string roleFile, byte[] msg, string callDir, int limit, CancellationToken ct)
    {
        var last = Path.Combine(callDir, "codex-last-message.txt");
        var effort = a.Machine.Setting("CODEX EFFORT", "high");
        var args = new List<string>
        {
            "exec", "--sandbox", prep.Tools ? "workspace-write" : "read-only", "--ephemeral", "--skip-git-repo-check",
            "-C", prep.Cwd, "--color", "never",
        };
        if (prep.Tools) args.AddRange(new[] { "-c", "web_search=\"live\"" });
        args.AddRange(new[] { "-c", $"model_reasoning_effort=\"{effort}\"" });
        if (m.Id.Length > 0 && m.Id != "default") args.AddRange(new[] { "-m", m.Id });
        args.AddRange(new[] { "--json", "-o", last, "-" });

        var stdin = Encoding.UTF8.GetBytes(T.ReadText(roleFile) + "\n").Concat(msg).ToArray();
        var log = Path.Combine(callDir, "log.jsonl");
        var (rc, secs) = await Proc(a, Exe(a, "CODEX", "codex"), args, stdin, prep.Cwd, log, Path.Combine(callDir, "stderr.txt"), limit, ct);
        var read = ReadCodex(T.Read(log));
        string note = $"items={read.Items}" + (read.Error.Length > 0 ? " error=" + (read.Error.Length > 240 ? read.Error[..240] : read.Error) : "");
        if (rc == null) return new CallResult(null, secs, Unfinished(limit, read.Text), note);
        // A turn that failed, as one does at a usage limit, is the tool failing and not the model's reply, however much
        // it had said by then. Its last words were once taken as the reply, so the call counted as a try.
        if (read.Error.Length > 0) return new CallResult(rc == 0 ? 1 : rc, secs, "", note) { ToolFailed = true };
        var reply = File.Exists(last) ? T.ReadText(last) : "";
        return new CallResult(rc, secs, reply.Length > 0 ? reply : read.Text, note);
    }

    /// <summary>
    /// Reads what Codex wrote, one event to a line: the last thing the model said, how many steps it finished, and what
    /// went wrong where its turn ended in a failure. An error that the tool got over, and went on from, is not one.
    /// </summary>
    public static (string Text, int Items, string Error) ReadCodex(IEnumerable<string> lines)
    {
        string lastText = "", error = "";
        int items = 0;
        foreach (var line in lines)
        {
            if (!line.StartsWith('{')) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var ev = doc.RootElement;
                string type = ev.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
                if (type == "item.completed" && ev.TryGetProperty("item", out var item))
                {
                    items++;
                    if (item.TryGetProperty("type", out var it) && it.GetString() == "agent_message" && item.TryGetProperty("text", out var text))
                        lastText = text.GetString() ?? "";
                }
                else if (type == "turn.completed") error = "";
                else if (type == "turn.failed")
                    error = ev.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out var m)
                            && T.OneLine(m.GetString()) is { Length: > 0 } said ? said : "the turn failed, with no reason given";
            }
            catch (JsonException) { }
        }
        return (lastText, items, error);
    }

    // ---------- Antigravity CLI ----------

    /// <summary>
    /// Google's models, through the Antigravity CLI (agy) on the Google sign-in. The role and the message go in on
    /// standard input as one line of stream-json, because the tool otherwise takes its prompt on the command line, which
    /// cannot hold a whole message. Standard input is then closed, and the tool exits when the turn is done. It has no
    /// flag for a role's text, so the role comes first in the message, as it does for Codex and Ollama. No folder is
    /// added to its workspace, so what it may write without approval stays its working folder. In its auto mode it
    /// reads outside that folder without asking, which is how it reaches the platform and the state.
    /// Written from the tool's documentation (antigravity.google/docs/cli/headless). machine.md says what has been run.
    /// </summary>
    static async Task<CallResult> Agy(App a, Model m, Prepared prep, string roleFile, string callDir, int limit, CancellationToken ct)
    {
        var log = Path.Combine(callDir, "log.jsonl");
        string errFile = Path.Combine(callDir, "stderr.txt");
        var (rc, secs) = await Proc(a, Exe(a, "AGY", "agy"), AgyArgs(a.Machine, m, prep.Tools), AgyInput(T.ReadText(roleFile), prep.Message),
            prep.Cwd, log, errFile, limit, ct);
        var read = ReadAgy(T.Read(log));
        string note = read.Note;
        // When a turn gives nothing, the tool says why on standard error: for one, that it refused an action nobody
        // was there to approve. The call's record carries that, since an empty reply alone says nothing.
        string said = read.Reply.Trim().Length == 0 ? T.OneLine(T.ReadText(errFile)) : "";
        if (said.Length > 0) note += " said=" + (said.Length > 240 ? said[..240] : said);
        if (rc == null) return new CallResult(null, secs, Unfinished(limit, read.Text), note);
        // The tool ends cleanly when standard input closes, whether or not its turn gave anything. A turn that ended in
        // an error with no response is the tool failing, as a usage limit does, and is reported as one.
        return new CallResult(rc == 0 && read.Failed ? 1 : rc, secs, read.Reply, note);
    }

    /// <summary>
    /// The arguments of an Antigravity CLI call. A call with tools is given the mode on machine.md's AGY MODE line, since
    /// nobody is there to approve what it does: auto, accept-edits, skip-permissions, or default for the tool's own setting.
    /// </summary>
    public static List<string> AgyArgs(Machine machine, Model m, bool tools)
    {
        var args = new List<string> { "--input-format", "stream-json", "--output-format", "stream-json" };
        if (m.Id.Length > 0 && m.Id != "default") args.AddRange(new[] { "--model", m.Id });
        if (!tools) return args;
        string mode = machine.Setting("AGY MODE", "auto").Trim().ToLowerInvariant();
        if (mode == "skip-permissions") args.Add("--dangerously-skip-permissions");
        else if (mode != "default") args.AddRange(new[] { "--mode", mode });
        return args;
    }

    /// <summary>The role and the message as the one line the tool reads from standard input.</summary>
    public static byte[] AgyInput(string role, string message) =>
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { @event = "user", message = new { content = role + "\n" + message } }) + "\n");

    /// <summary>
    /// Reads what the tool wrote, one event to a line. The reply is the response of the last result event. The note's
    /// "permission" is the tool's own permission setting as it reports it, which is not the mode the call was given. Text is what
    /// the model had written in its last step, for a call that was cut off before any result. Failed says the last
    /// result was not a success and held no response.
    /// </summary>
    public static (string Reply, string Text, string Note, bool Failed) ReadAgy(IEnumerable<string> lines)
    {
        static string Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        string reply = "", text = "", status = "", error = "", turns = "?", mode = "?";
        int step = -1;
        foreach (var line in lines)
        {
            if (!line.StartsWith('{')) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var ev = doc.RootElement;
                string type = Str(ev, "event");
                if (type == "init" && ev.TryGetProperty("init", out var init)) mode = Str(init, "permission_mode") is { Length: > 0 } pm ? pm : mode;
                if (type == "step_update" && ev.TryGetProperty("step_update", out var update) && Str(update, "step_type") == "agent_response")
                {
                    int index = update.TryGetProperty("step_index", out var si) && si.TryGetInt32(out var i) ? i : step;
                    if (index != step) { step = index; text = ""; }
                    text += Str(update, "text_delta");
                }
                if (type == "result" && ev.TryGetProperty("result", out var result))
                {
                    status = Str(result, "status");
                    reply = Str(result, "response");
                    error = Str(result, "error");
                    turns = result.TryGetProperty("num_turns", out var n) ? n.ToString() : "?";
                }
            }
            catch (JsonException) { }
        }
        error = T.OneLine(error);
        string note = $"status={(status.Length > 0 ? status : "?")} turns={turns} permission={mode}" + (error.Length > 0 ? $" error={(error.Length > 200 ? error[..200] : error)}" : "");
        return (reply, text, note, status.Length > 0 && status != "SUCCESS" && reply.Trim().Length == 0);
    }

    // ---------- Ollama ----------

    static async Task<CallResult> Ollama(App a, Model m, Prepared prep, string roleFile, byte[] msg, string callDir, CancellationToken ct)
    {
        int ctx = int.TryParse(a.Machine.Setting("OLLAMA CONTEXT", "32768"), out var c) ? c : 32768;
        var prompt = Encoding.UTF8.GetBytes(T.ReadText(roleFile) + "\n").Concat(msg).ToArray();
        if (prompt.Length / 2 > ctx) return new CallResult(-2, 0, "", "did not fit");
        var args = new List<string> { "run", m.Id, "--hidethinking", "--nowordwrap", "--verbose" };
        var outFile = Path.Combine(callDir, "stdout.txt");
        var errFile = Path.Combine(callDir, "stderr.txt");
        var (rc, secs) = await Proc(a, Exe(a, "OLLAMA", "ollama"), args, prompt, prep.Cwd, outFile, errFile, m.Limit, ct);
        var err = Regex.Replace(T.ReadText(errFile), @"\x1b\[[0-9;?]*[A-Za-z]", "");
        var pe = Regex.Match(err, @"prompt eval count:\s+(\d+)");
        var ev = Regex.Match(err, @"^eval count:\s+(\d+)", RegexOptions.Multiline);
        string note = $"prompt_tokens={(pe.Success ? pe.Groups[1].Value : "?")} output_tokens={(ev.Success ? ev.Groups[1].Value : "?")} ctx={ctx}";
        if (pe.Success && ev.Success && int.Parse(pe.Groups[1].Value) + int.Parse(ev.Groups[1].Value) > ctx) note += " OVER_CTX";
        // What the model printed is kept whole in stdout.txt. Its reply is what follows its reasoning.
        string said = T.Clean(T.ReadText(outFile), local: true);
        return new CallResult(rc, secs, rc == null ? Unfinished(m.Limit, "") : said.Trim().Length == 0 ? "" : said, note);
    }

    /// <summary>
    /// Starts the Ollama server with the context length machine.md asks for, if none is running.
    /// A server that is already running keeps whatever context length it was started with.
    /// </summary>
    public static Process? StartOllamaServer(App a, out string note)
    {
        try
        {
            using var probe = new TcpClient();
            probe.Connect("127.0.0.1", 11434);
            note = "An Ollama server was already running. Its context length is whatever it was started with, not the one in machine.md.";
            return null;
        }
        catch (SocketException) { }
        var psi = new ProcessStartInfo(Exe(a, "OLLAMA", "ollama"), "serve")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var k in a.Machine.List("STRIP", DefaultStrip)) psi.Environment.Remove(k);
        psi.Environment["OLLAMA_CONTEXT_LENGTH"] = a.Machine.Setting("OLLAMA CONTEXT", "32768");
        psi.Environment["OLLAMA_NO_CLOUD"] = "1";
        psi.Environment["OLLAMA_KEEP_ALIVE"] = "10m";
        var p = Process.Start(psi)!;
        var log = File.Create(a.Rel("calls/ollama-serve.log"));
        _ = p.StandardOutput.BaseStream.CopyToAsync(log);
        _ = p.StandardError.BaseStream.CopyToAsync(log);
        Thread.Sleep(3000);
        note = $"Started an Ollama server with a context length of {psi.Environment["OLLAMA_CONTEXT_LENGTH"]}. It stops when this run ends.";
        return p;
    }

    // ---------- running a program ----------

    public const string DefaultStrip = "ANTHROPIC_API_KEY, GEMINI_API_KEY, GOOGLE_API_KEY, OPENAI_API_KEY";

    static string Unfinished(int limit, string lastText) =>
        $"UNFINISHED: stopped at the {limit / 60}-minute limit. Last text it wrote:\n\n{lastText}";

    /// <summary>Finds the program a machine.md line names. A path may hold * for a folder whose name changes.</summary>
    public static string Exe(App a, string label, string fallback) => Exe(a.Machine, label, fallback);

    /// <summary>Whether the tool that runs a model, such as claude or codex, is on this machine.</summary>
    public static bool Found(Machine machine, string via) => File.Exists(Exe(machine, via.ToUpperInvariant(), via));

    /// <summary>
    /// The program a line of machine.md names. A path may start with ~ for the person's own folder and hold a * where a
    /// folder's name changes. machine.md is shared with Espalier, so a path in it may be right on one computer and
    /// missing on the next: the tool is then looked for by its usual name.
    /// </summary>
    public static string Exe(Machine machine, string label, string fallback)
    {
        string named = Named(machine.Setting(label, fallback).Trim('`', '"'));
        return File.Exists(named) ? named : Places(label, fallback).Select(Named).FirstOrDefault(File.Exists) ?? named;
    }

    /// <summary>What a machine file's line for a tool should say on this computer: what it says, where that is right, or else where the tool is. Left as it was where it is nowhere.</summary>
    public static string Line(string label, string says) =>
        Places(label, label.ToLowerInvariant()).Prepend(says).FirstOrDefault(x => File.Exists(Named(x.Trim('`', '"')))) ?? says;

    /// <summary>Where a tool is looked for: by its usual name on the PATH, and then where its installer puts it, which a console opened before that does not know.</summary>
    static IEnumerable<string> Places(string label, string usual) => new[] { usual }.Concat(label switch
    {
        "CLAUDE" => new[] { "~/.local/bin/claude.exe", "~/.local/bin/claude" },
        "CODEX" => new[] { "~/.vscode/extensions/openai.chatgpt-*/bin/*/codex.exe", "~/.vscode/extensions/openai.chatgpt-*/bin/*/codex", "~/.cursor/extensions/openai.chatgpt-*/bin/*/codex.exe" },
        "AGY" => new[] { "~/AppData/Local/agy/bin/agy.exe", "~/.local/bin/agy" },
        "OLLAMA" => new[] { "~/AppData/Local/Programs/Ollama/ollama.exe", "/usr/local/bin/ollama" },
        _ => Array.Empty<string>(),
    });

    public static string Named(string name)
    {
        if (name.StartsWith("~/") || name.StartsWith("~\\"))
            name = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace('\\', '/') + "/" + name[2..];
        if (name.Contains('*'))
        {
            var parts = name.Replace('\\', '/').Split('/');
            IEnumerable<string> found = new[] { parts[0] + "/" };
            foreach (var part in parts.Skip(1))
                found = found.SelectMany(d => part.Contains('*')
                    ? (Directory.Exists(d) ? Directory.GetFileSystemEntries(d, part) : Array.Empty<string>())
                    : new[] { Path.Combine(d, part) });
            var hit = found.Where(File.Exists).OrderBy(f => File.GetLastWriteTimeUtc(f)).LastOrDefault();
            return hit ?? name;
        }
        if (name.Contains('/') || name.Contains('\\')) return name;
        var exts = OperatingSystem.IsWindows() ? new[] { ".exe", ".cmd", ".bat", "" } : new[] { "" };
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            foreach (var ext in exts)
            {
                var full = Path.Combine(dir.Trim('"'), name + ext);
                if (dir.Length > 0 && File.Exists(full)) return full;
            }
        return name;
    }

    /// <summary>Runs a program with the message on standard input and its output in files.</summary>
    static async Task<(int? ExitCode, double Seconds)> Proc(App a, string exe, List<string> args, byte[] stdin, string cwd,
        string outFile, string errFile, int limitSeconds, CancellationToken ct, Dictionary<string, string>? env = null)
    {
        var psi = new ProcessStartInfo(exe)
        {
            WorkingDirectory = cwd, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        foreach (var k in a.Machine.List("STRIP", DefaultStrip)) psi.Environment.Remove(k);
        foreach (var (k, v) in env ?? new()) psi.Environment[k] = v;
        // What the tool, and everything it starts, puts in the temporary folder goes in one of the call's own.
        string callDir = Path.GetDirectoryName(outFile)!, temp = Scratch.Temp(a, callDir), command = Path.Combine(callDir, "command.txt");
        Directory.CreateDirectory(temp);
        foreach (var k in new[] { "TMP", "TEMP", "TMPDIR" }) psi.Environment[k] = temp;
        File.WriteAllText(command,
            exe + " " + string.Join(" ", args.Select(x => x.Contains(' ') ? $"\"{x}\"" : x)) + $"\n(working folder: {cwd})\n");

        var sw = Stopwatch.StartNew();
        Process p;
        try { p = Process.Start(psi)!; }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            File.WriteAllText(errFile, $"Could not start {exe}: {e.Message}\n");
            File.WriteAllText(outFile, "");
            return (-1, 0);
        }
        using (p)
        {
            Leftovers.Note(command, p);
            // Opened so that the log can be read while the call is still running.
            await using var fo = new FileStream(outFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            await using var fe = new FileStream(errFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            var o = p.StandardOutput.BaseStream.CopyToAsync(fo);
            var e = p.StandardError.BaseStream.CopyToAsync(fe);
            var feed = Task.Run(async () =>
            {
                try { await p.StandardInput.BaseStream.WriteAsync(stdin); p.StandardInput.Close(); }
                catch (IOException) { }
            });
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(limitSeconds));
            int? rc;
            try { await p.WaitForExitAsync(limit.Token); rc = p.ExitCode; }
            catch (OperationCanceledException)
            {
                try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                await p.WaitForExitAsync();
                rc = null;
            }
            try { await Task.WhenAll(o, e, feed).WaitAsync(TimeSpan.FromSeconds(10)); } catch (Exception) { }
            return (rc, sw.Elapsed.TotalSeconds);
        }
    }
}
