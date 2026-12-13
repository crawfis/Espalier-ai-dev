using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// The answering page: the questions with their choices, the read-backs to confirm, and a box
/// for the person's own words, served to a browser on this machine only. It records through
/// Owner, as the commands do. While it is open it can also run the roles that deal with an
/// answer, so that a read-back appears on the page soon after the answer is given.
/// </summary>
static class Ask
{
    public static async Task<int> Run(App a, bool runs, HashSet<string>? roles, int port, bool open, CancellationToken stop, Action<string>? started = null)
    {
        if (runs) using (a.Running()) { }             // says so now, if a run is already going here
        var listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        string url = $"http://localhost:{((IPEndPoint)listener.LocalEndpoint).Port}/";
        string token = Guid.NewGuid().ToString("N");
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stop);
        ConsoleCancelEventHandler onCancel = (_, e) => { e.Cancel = true; cts.Cancel(); };
        Console.CancelKeyPress += onCancel;
        Task<int>? work = null;
        try
        {
            Console.WriteLine($"The answering page for {a.Name} is at {url}\nLeave this window open while you answer. Ctrl+C closes the page.");
            Console.WriteLine(runs
                ? $"While it is open, these run as they become ready: {(roles is { Count: > 0 } ? string.Join(", ", roles) : "every role")}.\n"
                : "Nothing is run from here. Answers are recorded, and the next 'espalier run' takes them up.\n");
            if (runs) work = Task.Run(() => Scheduler.Run(a, 6, roles is { Count: > 0 } ? roles : null, false, Console.Out, null, true, cts.Token));
            started?.Invoke(url);
            if (open)
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException) { }
            while (!cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(cts.Token); }
                catch (OperationCanceledException) { break; }
                _ = Task.Run(() => Serve(a, client, token, runs));
            }
        }
        finally
        {
            listener.Stop();
            Console.CancelKeyPress -= onCancel;
        }
        if (work != null)
            try { await work; }
            catch (EspalierError e) { Console.Error.WriteLine(e.Message); }
        return 0;
    }

    // ---------- one request ----------

    static async Task Serve(App a, TcpClient client, string token, bool runs)
    {
        using (client)
            try
            {
                var stream = client.GetStream();
                stream.ReadTimeout = 15000;
                var got = new MemoryStream();
                var chunk = new byte[16384];
                int headEnd = -1;
                while (headEnd < 0 && got.Length < 1 << 20)
                {
                    int n = await stream.ReadAsync(chunk);
                    if (n <= 0) break;
                    got.Write(chunk, 0, n);
                    headEnd = Encoding.ASCII.GetString(got.GetBuffer(), 0, (int)got.Length).IndexOf("\r\n\r\n", StringComparison.Ordinal);
                }
                if (headEnd < 0) return;
                var all = got.ToArray();
                var head = Encoding.ASCII.GetString(all, 0, headEnd).Split("\r\n");
                var first = head[0].Split(' ');
                string Header(string name) => head.Skip(1).Select(l => l.Split(':', 2)).Where(p => p.Length == 2 && p[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p[1].Trim()).FirstOrDefault() ?? "";
                int length = int.TryParse(Header("Content-Length"), out var len) ? Math.Min(len, 1 << 20) : 0;
                var body = new MemoryStream();
                body.Write(all, headEnd + 4, all.Length - headEnd - 4);
                while (body.Length < length)
                {
                    int n = await stream.ReadAsync(chunk);
                    if (n <= 0) break;
                    body.Write(chunk, 0, n);
                }
                // Only a browser on this machine, asking for this page by its own address, is answered.
                string host = Header("Host").Split(':')[0];
                var (status, type, content, location) = host is "localhost" or "127.0.0.1"
                    ? Respond(a, first[0], first.Length > 1 ? first[1].Split('?')[0] : "/", Encoding.UTF8.GetString(body.ToArray()), token, runs)
                    : ("403 Forbidden", "text/plain", "This page answers only on this machine.", null);
                var bytes = Encoding.UTF8.GetBytes(content);
                string reply = $"HTTP/1.1 {status}\r\nContent-Type: {type}; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n"
                               + (location != null ? $"Location: {location}\r\n" : "") + "\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(reply));
                await stream.WriteAsync(bytes);
            }
            catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException) { }
    }

    /// <summary>What the page answers to one request. It touches no socket, so the self-check can call it.</summary>
    public static (string Status, string Type, string Content, string? Location) Respond(App a, string method, string path, string body, string token, bool runs)
    {
        try
        {
            if (method == "GET" && path == "/") return ("200 OK", "text/html", Page(a, token, runs), null);
            if (method == "GET" && path == "/version") return ("200 OK", "text/plain", Version(a), null);
            if (method != "POST") return ("404 Not Found", "text/plain", "There is nothing here.", null);

            var form = new List<(string Name, string Value)>();
            foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=', 2);
                form.Add((Uri.UnescapeDataString(kv[0].Replace('+', ' ')), kv.Length > 1 ? Uri.UnescapeDataString(kv[1].Replace('+', ' ')) : ""));
            }
            string One(string name) => form.Where(f => f.Name == name).Select(f => f.Value).FirstOrDefault() ?? "";
            if (One("token") != token) return ("200 OK", "text/html", Page(a, token, runs, "That page was out of date, so nothing was recorded. This one is current."), null);
            string id = One("id").Trim().ToUpperInvariant();
            Point Named() => new Point(a, id) is { L.Count: > 0 } p ? p : throw new EspalierError($"No point {id}.");
            switch (path)
            {
                case "/answer":
                {
                    // What was ticked, then the person's own words, exactly as they were given.
                    var picked = form.Where(f => f.Name == "choice").Select(f => f.Value).ToList();
                    string own = One("text").Trim();
                    string text = picked.Count > 0 ? string.Join(" and ", picked) + (own.Length > 0 ? ". " + own : "") : own;
                    if (text.Length == 0) throw new EspalierError($"{id}: tick a choice or write an answer first.");
                    Owner.Answer(a, Named(), text);
                    break;
                }
                case "/confirm": Owner.Confirm(a, Named()); break;
                case "/flag": Owner.Decide(a, true, id, One("decided")); break;
                default: return ("404 Not Found", "text/plain", "There is nothing here.", null);
            }
            return ("303 See Other", "text/plain", "Recorded.", "/#" + id);
        }
        catch (EspalierError e)
        {
            return ("200 OK", "text/html", Page(a, token, runs, e.Message), null);
        }
    }

    /// <summary>Changes whenever a call finishes, a call starts, or a person records something. The page asks for it to know when to show new results.</summary>
    static string Version(App a) =>
        $"{(File.Exists(a.Rel("ledger.md")) ? new FileInfo(a.Rel("ledger.md")).Length : 0)}-{a.Calls().Count(c => c.Result == "running")}";

    // ---------- the page ----------

    static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    static readonly Regex Choice = new(@"^\s*(?:\(([a-z]{1,4})\)|([A-H])[:.)])\s+(\S.*)$");
    static readonly Regex Writer = new(@"^From (\S+):$");

    /// <summary>
    /// A question's text as HTML. A line that starts a lettered choice becomes a box to tick,
    /// and the lines under it stay with it. Everything else is shown as written.
    /// </summary>
    static string QuestionHtml(List<string> lines)
    {
        var sb = new StringBuilder();
        var para = new List<string>();
        (string Value, string Letter, List<string> Text)? choice = null;
        string writer = "";
        void Flush()
        {
            if (para.Count > 0) sb.Append($"<p>{E(string.Join(" ", para))}</p>\n");
            para.Clear();
            if (choice is { } c)
                sb.Append($"<label class=\"choice\"><input type=\"checkbox\" name=\"choice\" value=\"{E(c.Value)}\"><span><b>{E(c.Letter)}</b> {E(string.Join(" ", c.Text))}</span></label>\n");
            choice = null;
        }
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            var m = Choice.Match(line);
            if (Writer.Match(line) is { Success: true } w)
            {
                Flush();
                writer = w.Groups[1].Value;
                sb.Append($"<p class=\"writer\">As {E(writer)} puts it:</p>\n");
            }
            else if (m.Success)
            {
                Flush();
                string letter = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                // Two writers may each letter their own choices, so a tick says whose wording it was.
                choice = (writer.Length > 0 ? $"{letter} (as {writer} puts it)" : letter, letter, new List<string> { m.Groups[3].Value.Trim() });
            }
            else if (line.Trim().Length == 0) Flush();
            else if (choice != null && char.IsWhiteSpace(line[0])) choice.Value.Text.Add(line.Trim());
            else
            {
                if (choice != null) Flush();
                para.Add(line.Trim());
            }
        }
        Flush();
        return sb.ToString();
    }

    public static string Page(App a, string token, bool runs, string? problem = null)
    {
        List<Point> points;
        List<CallRecord> calls;
        List<(string Id, string File, List<string> L)> held;
        using (a.Lock())
        {
            points = a.Points();
            calls = a.Calls();
            held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
        }
        var asking = Board.Asking(points).Concat(Board.Early(points)).OrderBy(p => p.Id).ToList();
        var readBack = Board.ReadBack(points);
        var working = points.Where(p => p.State == "open" && !asking.Contains(p) && !readBack.Contains(p)).ToList();
        var settled = points.Where(p => p.State == "answered").ToList();
        var running = calls.Where(c => c.Result == "running").ToList();
        string hidden = $"<input type=\"hidden\" name=\"token\" value=\"{token}\">";
        string Who(string seat) => a.PeopleFor(seat) is { Count: > 0 } people ? string.Join(", ", people) : seat;
        string Head(Point p) => $"<h3><span class=\"id\">{p.Id}</span> {E(p.About)}</h3>\n" +
                                (p.For != "owner" || a.PeopleFor("owner").Count > 1 ? $"<p class=\"for\">For {E(Who(p.For))}</p>\n" : "");
        string List(IEnumerable<string> items) => "<ul>" + string.Join("", items.Select(i => $"<li>{E(i)}</li>")) + "</ul>\n";
        // An answer that was sent back is put in the box again, to change or to send as it is.
        string AnswerBox(Point p, string button, string hint) =>
            $"<textarea name=\"text\" rows=\"3\" placeholder=\"{E(hint)}\">{E(p.Last is { Status: "sent back", ByMethod: false } back ? back.Get("AS TYPED") : "")}</textarea>\n<button>{E(button)}</button>\n";

        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        sb.Append($"<title>{E(a.Name)}: questions</title>\n<style>{Css}</style></head><body><main>\n");
        sb.Append($"<header><h1>{E(a.Name)}</h1>\n<p class=\"counts\">{Count(asking.Count, "question")} for you · {readBack.Count} read back to confirm · {working.Count} being worked on · {settled.Count} settled</p>\n");
        sb.Append(runs
            ? $"<p class=\"note\">Answers are read back and pushed back on while this page is open. {(running.Count > 0 ? Count(running.Count, "call") + " running now." : "Nothing is running now.")} Nothing you answer is final: you can answer any question again.</p>\n"
            : "<p class=\"note\">This page records your answers and runs nothing. The next <code>espalier run</code> takes them up.</p>\n");
        sb.Append("<p id=\"stale\" hidden>There are new results. <a href=\"/\">Show them</a> (what you have typed here is not kept).</p>\n");
        if (problem != null) sb.Append($"<p class=\"problem\">{E(problem)}</p>\n");
        sb.Append("</header>\n");

        if (asking.Count > 0) sb.Append("<h2>Questions for you</h2>\n");
        foreach (var p in asking)
        {
            sb.Append($"<section class=\"card\" id=\"{p.Id}\">\n{Head(p)}");
            if (p.Touches.Count > 0)
                sb.Append($"<p class=\"aside\">This arises between your answers to {E(string.Join(", ", p.Touches))}. Those stay as they are until you answer this.</p>\n");
            if (p.Last is { Status: "sent back" } back)
                sb.Append($"<div class=\"back\"><p>You answered “{E(back.Get("AS TYPED"))}”. It was read as: {E(back.Get("RULE AS READ"))}</p>\n" +
                          $"<p>It was sent back and is not built on:</p>{List(Board.Pushes(back))}</div>\n");
            sb.Append($"<form method=\"post\" action=\"/answer\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\">\n<div class=\"question\">\n{QuestionHtml(Board.Question(p))}</div>\n");
            if (p.RuleNow.Length > 0) sb.Append($"<p class=\"meanwhile\"><b>Built on until you answer:</b> {E(p.RuleNow)}</p>\n");
            sb.Append(AnswerBox(p, "Record answer", "In your own words. Optional if you ticked a choice. “Unsure” leaves it as proposed."));
            sb.Append("</form>\n</section>\n");
        }

        if (readBack.Count > 0) sb.Append("<h2>Read back to you: confirm or correct</h2>\n");
        foreach (var p in readBack)
        {
            var ans = p.Last!;
            sb.Append($"<section class=\"card\" id=\"{p.Id}\">\n{Head(p)}<dl>\n");
            sb.Append($"<dt>You answered</dt><dd>{E(ans.Get("AS TYPED"))}</dd>\n<dt>Read as</dt><dd>{E(ans.Get("RULE AS READ"))}</dd>\n");
            if (ans.Get("ADDED") is { Length: > 0 } added && added.ToUpperInvariant() != "NONE") sb.Append($"<dt>Added, for you to strike</dt><dd>{E(added)}</dd>\n");
            if (ans.Get("CONSEQUENCE").Length > 0) sb.Append($"<dt>Least obvious consequence</dt><dd>{E(ans.Get("CONSEQUENCE"))}</dd>\n");
            sb.Append("</dl>\n");
            if (Board.Pushes(ans) is { Count: > 0 } pushes) sb.Append(List(pushes));
            sb.Append("<p class=\"meanwhile\">It is being built on now.</p>\n");
            sb.Append($"<form method=\"post\" action=\"/confirm\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><button>This is right</button></form>\n");
            sb.Append($"<details><summary>Correct it, or answer what was asked</summary><form method=\"post\" action=\"/answer\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\">\n");
            sb.Append($"<div class=\"question\">\n{QuestionHtml(Board.Question(p))}</div>\n{AnswerBox(p, "Record a new answer", "Your answer, in full. It replaces the one above, and the history is kept.")}</form></details>\n</section>\n");
        }

        if (working.Count > 0)
        {
            sb.Append("<h2>Being worked on</h2>\n<ul class=\"plain\">\n");
            foreach (var p in working)
                sb.Append($"<li id=\"{p.Id}\"><span class=\"id\">{p.Id}</span> {E(p.About)} <i>{(p.Last?.Status == "new" ? $"Your answer “{E(p.Last.Get("AS TYPED"))}” is being read back." : p.Route == "settle" ? "Two models agree on it, and a third is checking." : "A brief is being written.")}</i></li>\n");
            sb.Append("</ul>\n");
        }

        if (held.Count > 0)
        {
            sb.Append("<h2>Guesses made while building</h2>\n");
            foreach (var f in held)
                sb.Append($"<section class=\"card\" id=\"{f.Id}\"><h3><span class=\"id\">{f.Id}</span> {E(T.Get(f.L, "ASSUMED"))}</h3><p class=\"for\">Guessed by {E(T.Get(f.L, "BY"))}</p>\n" +
                          $"<form method=\"post\" action=\"/flag\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{f.Id}\"><button name=\"decided\" value=\"confirmed\">The guess is right</button> " +
                          "<button name=\"decided\" value=\"overturned\" class=\"quiet\">It is wrong: build that piece again</button></form></section>\n");
        }

        if (settled.Count > 0)
        {
            sb.Append($"<details class=\"settled\"><summary>{settled.Count} settled</summary>\n");
            foreach (var p in settled)
                sb.Append($"<section class=\"card\" id=\"{p.Id}\">\n{Head(p)}<p><b>Rule:</b> {E(p.RuleNow)}</p>\n<form method=\"post\" action=\"/answer\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\">\n" +
                          $"{AnswerBox(p, "Overturn with this answer", "A different answer, in full.")}</form></section>\n");
            sb.Append("</details>\n");
        }

        int requests = a.Items("requests", "R").Count(r => T.Get(r.L, "STATE") is "open" or "sent");
        sb.Append($"<footer><p>{(requests > 0 ? Count(requests, "request") + " to the platform's maintainer " + (requests == 1 ? "is" : "are") + " open. " : "")}The whole picture is in <code>{E(a.Rel("board.md"))}</code>.</p></footer>\n");
        sb.Append("</main><script>" + Script + "</script></body></html>\n");
        return sb.ToString();
    }

    static string Count(int n, string what) => n == 1 ? $"1 {what}" : $"{n} {what}s";

    const string Script = """
        let dirty = false, seen = null;
        document.addEventListener('input', () => { dirty = true; });
        setInterval(async () => {
          try {
            const now = await (await fetch('/version', { cache: 'no-store' })).text();
            if (seen === null) { seen = now; return; }
            if (now === seen) return;
            if (dirty) document.getElementById('stale').hidden = false; else location.reload();
          } catch (e) { }
        }, 4000);
        """;

    const string Css = """
        :root { --ink:#1c1d1f; --soft:#5d6168; --line:#d9dce1; --card:#fff; --page:#f5f6f8; --accent:#1f5fbf; --warn:#8a4b00; --warnbg:#fff4e0; --note:#eef3fb; }
        @media (prefers-color-scheme: dark) { :root { --ink:#e7e8ea; --soft:#a3a8b0; --line:#3a3d43; --card:#1f2125; --page:#141518; --accent:#8ab4ff; --warn:#ffcf8a; --warnbg:#3a2c14; --note:#1c2636; } }
        * { box-sizing: border-box; }
        body { margin:0; background:var(--page); color:var(--ink); font:16px/1.5 system-ui, "Segoe UI", sans-serif; }
        main { max-width: 52rem; margin: 0 auto; padding: 1.5rem 1rem 4rem; }
        h1 { font-size:1.5rem; margin:0 0 .25rem; } h2 { font-size:1.15rem; margin:2.25rem 0 .75rem; } h3 { font-size:1.05rem; margin:0 0 .5rem; line-height:1.35; }
        .counts, .for, .aside, footer, .writer { color:var(--soft); } .counts { margin:0 0 .75rem; } .for, .aside, .writer { font-size:.92rem; margin:.25rem 0 .5rem; }
        .note { background:var(--note); padding:.6rem .8rem; border-radius:8px; margin:.5rem 0; }
        .problem, #stale, .back { background:var(--warnbg); color:var(--warn); padding:.6rem .8rem; border-radius:8px; margin:.5rem 0; } .back p { margin:.2rem 0; }
        .card { background:var(--card); border:1px solid var(--line); border-radius:10px; padding:1rem 1.1rem; margin:0 0 1rem; scroll-margin-top:1rem; }
        .card:target { border-color:var(--accent); box-shadow:0 0 0 2px var(--accent); }
        .id { font:600 .8rem ui-monospace, Consolas, monospace; color:var(--soft); border:1px solid var(--line); border-radius:5px; padding:.05rem .35rem; margin-right:.35rem; vertical-align:.1em; }
        .question p { margin:.5rem 0; }
        .choice { display:flex; gap:.6rem; align-items:flex-start; padding:.5rem .6rem; margin:.3rem 0; border:1px solid var(--line); border-radius:8px; cursor:pointer; }
        .choice:hover { border-color:var(--accent); } .choice input { margin-top:.3rem; width:1.05rem; height:1.05rem; flex:none; } .choice b { margin-right:.25rem; }
        .meanwhile { font-size:.94rem; color:var(--soft); margin:.6rem 0; }
        textarea { width:100%; margin:.5rem 0; padding:.55rem .65rem; font:inherit; color:inherit; background:var(--page); border:1px solid var(--line); border-radius:8px; resize:vertical; }
        button { font:inherit; font-weight:600; color:#fff; background:var(--accent); border:0; border-radius:8px; padding:.5rem .9rem; cursor:pointer; }
        @media (prefers-color-scheme: dark) { button { color:#10141c; } }
        button.quiet { background:transparent; color:var(--accent); border:1px solid var(--line); }
        dl { margin:.25rem 0 .5rem; } dt { font-weight:600; font-size:.9rem; color:var(--soft); margin-top:.5rem; } dd { margin:0; }
        ul { margin:.4rem 0; padding-left:1.2rem; } ul.plain { list-style:none; padding:0; } ul.plain li { padding:.35rem 0; border-bottom:1px solid var(--line); } ul.plain i { color:var(--soft); }
        details { margin:.6rem 0 0; } summary { cursor:pointer; color:var(--accent); } details.settled { margin-top:2.25rem; } details.settled > summary { font-weight:600; font-size:1.15rem; color:var(--ink); margin-bottom:.75rem; }
        code { font:.9em ui-monospace, Consolas, monospace; } footer { margin-top:2.5rem; font-size:.92rem; }
        """;
}
