using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Espalier;

static partial class Ask
{
    /// <summary>
    /// What is running, how long each call has taken against the usual for its role on its model,
    /// what is ready next and why the rest waits, and the last calls. It judges nothing: a call that
    /// runs long is said to, and nothing is stopped for it.
    /// </summary>
    static string RunningView(App a, string token, PageRuns r, string? said = null, string? problem = null)
    {
        List<CallRecord> calls;
        List<Job> ready;
        var notes = new List<string>();
        using (a.Lock())
        {
            calls = a.Calls();
            ready = Flow.Ready(a, notes);
        }
        var running = calls.Where(c => c.Result == "running").ToList();
        string hidden = $"<input type=\"hidden\" name=\"token\" value=\"{token}\">";
        var sb = new StringBuilder("<h1>Running</h1>\n");

        // What the page runs, and the one switch that changes it.
        if (r.Persisting != null)
        {
            int here = running.Count(RunningHere);
            sb.Append($"<p class=\"mode\">A run that goes on after this page is closed is being started. {(here > 0 ? $"It begins when {Count(here, "call")} running here {(here == 1 ? "has" : "have")} finished, and no new one is started here. " : "")}Keep the page open until then.</p>\n");
        }
        else if (r.Roles)
            sb.Append($"<form method=\"post\" action=\"/every\" class=\"mode\">{hidden}<p>" + (r.Every
                ? "This page runs <b>every role</b>, as <code>espalier run</code> would, until you switch it back or close the page."
                : $"This page runs <b>the roles for answers</b>: {E(string.Join(", ", r.Answering.OrderBy(x => x)))}. Every other role waits for you to start it here or from a console.") +
                $"</p><button name=\"every\" value=\"{(r.Every ? "off" : "on")}\"{(r.Every ? " class=\"quiet\"" : "")}>{(r.Every ? "Only the roles for answers" : "Run every role")}</button>" +
                "<span class=\"hint\"> It is off each time the page opens. Calls already running finish either way.</span></form>\n" + PersistForm(token));
        else if (RunGoing(a))
            sb.Append($"<form method=\"post\" action=\"/stop\" class=\"mode\">{hidden}<p>{Going(a) ?? "A run is going in another console."} This page records, and that run takes up what you record.</p>" +
                      "<button class=\"quiet\">Stop that run</button><span class=\"hint\"> It starts no new call, and ends when the calls that are running have finished.</span></form>\n");
        else
            sb.Append($"<p class=\"mode\">{(r.Beside ? "The run that was going has ended. Nothing runs from this page: open it again to have it run roles, or start <code>espalier run</code>."
                : "This page records only, as it was opened. <code>espalier run</code> takes up what you record.")} A call below can still be started from here.</p>\n" + PersistForm(token));
        if (r.NotBegun is { } not) sb.Append($"<div class=\"banner problem\"><p>{E(not)}</p></div>\n");
        if (r.Said is { } last) sb.Append($"<p class=\"hint\">The last call started from this page: {E(last)}</p>\n");

        if (running.Count > 0)
        {
            sb.Append("<h2>Running now</h2>\n<div class=\"scroll\"><table class=\"calls\"><tr><th>Call</th><th>Model</th><th>Started</th><th>So far</th><th>Against the usual</th></tr>\n");
            foreach (var c in running)
            {
                int usual = Usual(calls, c.Role, c.Model);
                sb.Append($"<tr><td><a href=\"/calls/{E(c.Folder)}\">{E(c.Role)} on {E(c.Target)}</a></td><td>{E(c.Model)}</td><td>{E(When(c.Started))}</td><td>{Since(c.Started)}</td><td>" +
                          (usual > 0 ? $"<div class=\"took\" data-from=\"{E(c.Started)}\" data-usual=\"{usual}\"><i></i><u></u></div><span class=\"hint\">usually {Took(usual)}<span class=\"over\" hidden>; this one has run more than twice that</span></span>"
                                     : "<span class=\"hint\">no earlier call of this role on this model</span>") + "</td></tr>\n");
            }
            sb.Append("</table></div>\n");
        }
        else sb.Append("<p>Nothing is running.</p>\n");

        // What could start now. A call the page's own run will take up is said to; any can be started now by hand.
        var next = ready.Where(j => running.All(c => Flow.InHand(new List<CallRecord> { c }, j) == null)).ToList();
        sb.Append("<h2>Ready to run</h2>\n");
        if (next.Count == 0) sb.Append("<p>Nothing is ready.</p>\n");
        else
        {
            sb.Append("<ul class=\"ready\">\n");
            foreach (var j in next)
            {
                bool taken = r.Roles && (r.Every || r.Answering.Contains(j.Role));
                sb.Append($"<li><span>{E(j.Role)} on {E(j.Target)}{(j.Variant.Length > 0 ? " " + E(j.Variant) : "")} <span class=\"hint\">({E(j.Model)})</span>" +
                          (taken ? "<span class=\"hint\"> · this page's run starts it</span>" : "") + "</span>" +
                          $"<form method=\"post\" action=\"/single\">{hidden}<input type=\"hidden\" name=\"role\" value=\"{E(j.Role)}\"><input type=\"hidden\" name=\"target\" value=\"{E(j.Target)}\">" +
                          $"<input type=\"hidden\" name=\"model\" value=\"{E(j.Model)}\"><input type=\"hidden\" name=\"variant\" value=\"{E(j.Variant)}\"><button class=\"quiet\">Start now</button></form></li>\n");
            }
            sb.Append("</ul>\n");
        }
        if (notes.Count > 0)
            sb.Append("<h2>Why the rest waits</h2>\n<ul>" + string.Join("", notes.Select(n => $"<li>{Linked(a, E(n))}</li>")) + "</ul>\n");

        var done = calls.Where(c => c.Result != "running").Reverse().Take(40).ToList();
        if (done.Count > 0)
        {
            sb.Append("<h2>The last calls</h2>\n<div class=\"scroll\"><table class=\"calls\"><tr><th>Started</th><th>Call</th><th>Model</th><th>Took</th><th>Result</th></tr>\n");
            foreach (var c in done)
                sb.Append($"<tr><td>{E(When(c.Started))}</td><td><a href=\"/calls/{E(c.Folder)}\">{E(c.Role)} on {E(c.Target)}</a></td><td>{E(c.Model)}</td><td>{(c.Seconds > 0 ? Took(c.Seconds) : "")}</td>" +
                          $"<td>{Linked(a, E(c.Result.Length > 200 ? c.Result[..200] + "…" : c.Result))}</td></tr>\n");
            sb.Append("</table></div>\n");
        }
        return Shell(a, r, "running", "Running", sb.ToString(), said, problem);
    }

    /// <summary>
    /// What a person asks of the page's running: the switch between the roles for answers and every
    /// role, one ready call started now, as "espalier call" starts it, or a run in another console
    /// asked to stop, as "espalier stop" asks it. Returns where the page goes next.
    /// </summary>
    static string Act(App a, string path, Func<string, string> one, PageRuns r)
    {
        switch (path)
        {
            case "/persist": return AskToPersist(a, r, one("time") is { Length: > 0 } time ? time : one("until"));
            case "/every":
                if (!r.Roles) throw new EspalierError("This page runs no roles, so there is nothing to switch. Open it again with no run going to have it run roles.");
                r.Every = one("every") == "on";
                return $"/running?done=APP.{(r.Every ? "every" : "only")}";
            case "/stop":
                if (r.Roles || !RunGoing(a)) throw new EspalierError("No run is going in another console, so there is nothing to stop. This page's own run ends when the page is closed.");
                Owner.Stop(a);
                return "/running?done=APP.stop";
            default:
            {
                if (r.Persisting != null) throw new EspalierError("A run that goes on after this page is closed is being started, so no call is started here. That run takes up what is ready.");
                // Only a call that is ready now is started: the page shows what was ready when it was drawn.
                var job = new Job(one("role"), one("target"), one("model"), one("variant"));
                List<Job> ready;
                using (a.Lock()) ready = Flow.Ready(a, new List<string>());
                // A repair on hold is never ready by itself: starting it is the maintainer's word, as "espalier call repair" is.
                bool byHand = job.Role == "repair" && a.SeatModels("repair").Any(m => m.Name == job.Model) && Requests.All(a).Any(q => q.Id == job.Target && ForMaintainer(a, q));
                if (!byHand && ready.All(j => j.Key != job.Key)) throw new EspalierError($"{job} is not ready now, so it was not started. The list below is as it is now.");
                if (Flow.InHand(a.Calls().Where(c => c.Result == "running").ToList(), job) is { } other)
                    throw new EspalierError($"{job.Role} on {job.Target} is already running ({other.Folder}). Nothing was started.");
                var t = Task.Run(async () =>
                {
                    try { r.Said = $"{job}: {await Scheduler.Single(a, job, r.Closing)}"; }
                    catch (Exception e) when (e is EspalierError or IOException) { r.Said = $"{job}: not started. {e.Message}"; }
                    r.SaidAt = DateTime.UtcNow.Ticks;
                });
                lock (r.Singles)
                {
                    r.Singles.RemoveAll(x => x.IsCompleted);
                    r.Singles.Add(t);
                }
                return "/running?done=APP.started";
            }
        }
    }

    /// <summary>The usual time for a role on a model: the middle of its last ten calls that worked. 0 when there are none.</summary>
    static int Usual(List<CallRecord> calls, string role, string model)
    {
        var took = calls.Where(c => c.Role == role && c.Model == model && c.Result.StartsWith("ok") && c.Seconds > 0).Select(c => c.Seconds).TakeLast(10).OrderBy(s => s).ToList();
        return took.Count == 0 ? 0 : took[took.Count / 2];
    }

    static string Took(int seconds) => seconds < 90 ? $"{seconds} s" : $"{(int)Math.Round(seconds / 60.0)} min";

    static readonly Regex CallFolder = new(@"^\d{4,}-[\w.-]+$");
    static readonly Regex CallFile = new(@"^(?!\.+$)[\w.-]+$");

    /// <summary>One call: its record, what it has done so far as its log tells it, and its files.</summary>
    static string CallView(App a, PageRuns r, string folder)
    {
        string dir = a.Rel("calls/" + folder);
        if (!CallFolder.IsMatch(folder) || !Directory.Exists(dir)) return Shell(a, r, "running", "Running", "<h1>No such call</h1>\n", problem: $"There is no call {folder}.");
        var record = T.Read(Path.Combine(dir, "call.md"));
        var sb = new StringBuilder($"<p><a href=\"/running\">Running</a></p>\n<h1>{E(folder)}</h1>\n<dl class=\"record\">");
        foreach (var line in record.Where(l => T.AnyLabel.IsMatch(l)))
        {
            int c = line.IndexOf(':');
            sb.Append($"<dt>{E(line[..c])}</dt><dd>{Linked(a, E(line[(c + 1)..].Trim()))}</dd>");
        }
        sb.Append("</dl>\n<p class=\"files\">Its files: " + string.Join(" · ", Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(f => f)
            .Select(f => $"<a href=\"/calls/{E(folder)}/{E(f)}\">{E(f)}</a>")) + "</p>\n");
        var log = LogLines(Path.Combine(dir, "log.jsonl"), 200);
        sb.Append($"<h2>What it has done{(T.Get(record, "RESULT") == "running" ? " so far" : "")}</h2>\n");
        sb.Append(log.Count == 0 ? "<p class=\"hint\">Its log is empty, or the tool keeps none.</p>\n"
            : "<ol class=\"log\">" + string.Join("", log.Select(x => $"<li class=\"{x.Kind}\"><span class=\"kind\">{x.Kind}</span> {E(x.Text)}</li>")) + "</ol>\n");
        return Shell(a, r, "running", folder, sb.ToString());
    }

    /// <summary>One file of a call, as it is. A large file shows its end, which is where a log or a reply is still growing.</summary>
    static string CallFileView(App a, PageRuns r, string folder, string file)
    {
        string path = a.Rel($"calls/{folder}/{file}");
        if (!CallFolder.IsMatch(folder) || !CallFile.IsMatch(file) || !File.Exists(path))
            return Shell(a, r, "running", "Running", "<h1>No such file</h1>\n", problem: $"There is no file {file} in call {folder}.");
        string text = ReadShared(path);
        const int most = 300_000;
        string shown = text.Length > most ? text[^most..] : text;
        return Shell(a, r, "running", file, $"<p><a href=\"/calls/{E(folder)}\">{E(folder)}</a></p>\n<h1>{E(file)}</h1>\n" +
            (text.Length > most ? $"<p class=\"hint\">Its last {most / 1000} KB of {text.Length / 1000} KB.</p>\n" : "") + $"<pre class=\"file\">{E(shown)}</pre>\n");
    }

    /// <summary>A file another process may still be writing.</summary>
    static string ReadShared(string path)
    {
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var rd = new StreamReader(f, Encoding.UTF8);
            return rd.ReadToEnd();
        }
        catch (IOException) { return ""; }
    }

    /// <summary>
    /// What a call has done, from its tool's log: what the model said, and each tool it used with what
    /// it was used on. A line the page cannot read is shown as it is. The last lines only.
    /// </summary>
    public static List<(string Kind, string Text)> LogLines(string file, int last)
    {
        var lines = new List<(string, string)>();
        if (!File.Exists(file)) return lines;
        static string Cut(string s) { s = T.OneLine(s); return s.Length > 600 ? s[..600] + "…" : s; }
        static string Str(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        foreach (string raw in ReadShared(file).Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            if (!line.StartsWith('{')) { lines.Add(("text", Cut(line))); continue; }
            try
            {
                using var doc = JsonDocument.Parse(line);
                var o = doc.RootElement;
                string type = Str(o, "type");
                if (type == "assistant" && o.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
                    foreach (var part in content.EnumerateArray())
                    {
                        string kind = Str(part, "type");
                        if (kind == "text" && Str(part, "text").Trim().Length > 0) lines.Add(("says", Cut(Str(part, "text"))));
                        else if (kind == "tool_use")
                        {
                            part.TryGetProperty("input", out var input);
                            string on = new[] { "file_path", "path", "command", "pattern", "query", "url", "description" }.Select(k => Str(input, k)).FirstOrDefault(v => v.Length > 0) ?? "";
                            lines.Add(("uses", Cut($"{Str(part, "name")} {on}")));
                        }
                    }
                else if (type == "item.completed" && o.TryGetProperty("item", out var item))
                {
                    string kind = Str(item, "type");
                    if (kind == "agent_message") lines.Add(("says", Cut(Str(item, "text"))));
                    else if (kind == "command_execution") lines.Add(("uses", Cut("shell " + Str(item, "command"))));
                    else if (kind == "file_change") lines.Add(("uses", "changes files"));
                }
                else if (type == "result") lines.Add(("ends", Cut($"finished: {Str(o, "subtype")} {Str(o, "stop_reason")}")));
                else if (type == "turn.completed") lines.Add(("ends", "finished its turn"));
            }
            catch (JsonException) { lines.Add(("text", Cut(line))); }
        }
        return lines.Count > last ? lines.GetRange(lines.Count - last, last) : lines;
    }
}
