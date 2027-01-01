using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// The answering page, served to a browser on this machine only. People elsewhere come in at a second
/// address of its own, each by their own link: Ask.Elsewhere.cs. It shows one point at a time,
/// with a list of every point beside it, grouped by what is needed from the person. A point's
/// page leads with what is asked of them now: the question, or what a model put to them about
/// their answer, or the read-back to confirm. What came before is beside it or folded away.
/// It records through Owner, as the commands do. While it is open it can also run the roles
/// that deal with an answer, so that a read-back appears soon after the answer is given.
/// </summary>
static partial class Ask
{
    public static Task<int> Run(App a, bool runs, HashSet<string>? roles, int port, bool open, CancellationToken stop, Action<string>? started = null, TextWriter? says = null) =>
        Run(new Site(a.Root) { App = a }, runs, roles, port, open, stop, started, says);

    /// <summary>The page of a site: an application's, or with none yet, the page that sets one up and then becomes its page.</summary>
    /// <param name="door">The port of the second address, for people elsewhere. 0 for the usual one: a thousand above the page's own.</param>
    public static async Task<int> Run(Site site, bool runs, HashSet<string>? roles, int port, bool open, CancellationToken stop, Action<string>? started = null, TextWriter? says = null, int door = 0)
    {
        // With no roles named, or none at all, the page runs every role from the start.
        var r = new PageRuns { Roles = runs, Every = roles is not { Count: > 0 }, Answering = roles is { Count: > 0 } ? roles : Answers.ToHashSet() };
        // Where the page is said to be. The self-check opens a page of its own for a moment and says nothing of it.
        says ??= Console.Out;
        // A run already going here takes up what is recorded, so the page opens beside it and records only.
        void Beside(App a)
        {
            if (!runs) return;
            try { using (a.Running()) { } }
            catch (EspalierError) { r.Roles = false; r.Beside = true; }
        }
        if (site.App != null) Beside(site.App);
        var listener = new TcpListener(IPAddress.Loopback, port != 0 ? port : site.Usual);
        try { listener.Start(); }
        // The usual one is taken, as by another page of the same application: any free one does.
        catch (SocketException) when (port == 0 && site.Usual != 0) { listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(); }
        catch (SocketException e) when (port != 0) { throw new EspalierError($"The page could not be opened at port {port}: {e.Message} Leave --port out, and a free one is taken."); }
        int at = ((IPEndPoint)listener.LocalEndpoint).Port;
        string url = $"http://localhost:{at}/";
        string token = Guid.NewGuid().ToString("N");
        r.Port = at;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stop);
        r.Closing = cts.Token;
        // So many requests from elsewhere are dealt with at once, and one more is closed unanswered: whoever floods
        // the second address takes none of this computer's memory, and nothing of the page at its own address.
        int atOnce = 0;
        async Task Accept(TcpListener from, bool elsewhere)
        {
            while (!cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await from.AcceptTcpClientAsync(cts.Token); }
                catch (OperationCanceledException) { break; }
                if (elsewhere && Interlocked.Increment(ref atOnce) > 64) { Interlocked.Decrement(ref atOnce); client.Dispose(); continue; }
                _ = Task.Run(async () =>
                {
                    try { await Serve(site, client, token, r, elsewhere); }
                    finally { if (elsewhere) Interlocked.Decrement(ref atOnce); }
                });
            }
        }
        // The second address, for people who are not at this computer. It answers on this computer only as well: a
        // program of the owner's choosing passes it on, and goes on pointing at the port it was given. So the port is
        // the application's own: a thousand above the one its page tries first, whichever port the page itself got,
        // and whether the page was opened for the application or became its page. Only where that one is taken, as by
        // another page of the same application, is it any free one.
        var doors = new List<(TcpListener At, Task Takes)>();
        void OpenDoor(App? a)
        {
            int wanted = door != 0 ? door : port != 0 ? (at + 1000 <= 65535 ? at + 1000 : 0) : a != null && site.Usual != 0 ? UsualPort(a.Home) + 1000 : 0;
            TcpListener? second = new TcpListener(IPAddress.Loopback, wanted);
            try { second.Start(); }
            catch (SocketException e) when (door != 0) { throw new EspalierError($"The second address could not be opened at port {door}: {e.Message} Leave --door out, and a free one is taken."); }
            catch (SocketException)
            {
                try { second = new TcpListener(IPAddress.Loopback, 0); second.Start(); }
                catch (SocketException) { second = null; }
            }
            if (second == null) return;
            int its = ((IPEndPoint)second.LocalEndpoint).Port;
            var both = new List<TcpListener> { second };
            // A program that passes it on may ask for "localhost" and be given this computer's newer name for itself, ::1, first.
            if (Socket.OSSupportsIPv6)
                try { var too = new TcpListener(IPAddress.IPv6Loopback, its); too.Start(); both.Add(too); }
                catch (SocketException) { }
            lock (doors) foreach (var l in both) doors.Add((l, Accept(l, true)));
            site.Door = r.Door = its;
        }
        ConsoleCancelEventHandler onCancel = (_, e) => { e.Cancel = true; cts.Cancel(); };
        Console.CancelKeyPress += onCancel;
        Task<int>? work = null;
        void Begin(App a)
        {
            says.WriteLine($"The page for {a.Name} is at {url}\nLeave this window open while you use it. Ctrl+C closes the page.");
            says.WriteLine(r.Beside
                ? "A run is already going in this application, from another console. This page records and shows, and that run takes up what you record.\n"
                : r.Roles
                ? $"While it is open, these run as they become ready: {(r.Every ? "every role" : string.Join(", ", r.Answering))}. Building is started and paused at the top of the page.\n"
                : "Nothing is run from here. Answers are recorded, and the next 'espalier run' takes them up.\n");
            if (r.Door != 0 && People.All(a).Count > 0)
                says.WriteLine($"People elsewhere come in at port {r.Door}, once a program of your choosing passes it on. Who is let in is under People on the page.\n");
            work = Task.Run(() => OwnRun(a, r));
        }
        // A page that becomes an application's page opens that application's second address then.
        site.Open = a => { Beside(a); if (r.Door == 0) OpenDoor(a); Begin(a); site.App = a; };
        try
        {
            // With no application yet there is nobody to let in. A port that was asked for is opened all the same, so
            // that one which cannot be had is said at once.
            if (site.App != null || door != 0 || port != 0) OpenDoor(site.App);
            if (site.App != null) Begin(site.App);
            else says.WriteLine($"The start page is at {url}\nLeave this window open while you use it. Ctrl+C closes the page.\n");
            started?.Invoke(url);
            if (open)
                try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException) { }
            await Accept(listener, false);
            Task[] others;
            lock (doors) others = doors.Select(d => d.Takes).ToArray();
            try { await Task.WhenAll(others); } catch (SocketException) { }
        }
        finally
        {
            listener.Stop();
            lock (doors) foreach (var d in doors) d.At.Stop();
            Console.CancelKeyPress -= onCancel;
        }
        if (work != null)
            try { await work; }
            catch (EspalierError e) { Console.Error.WriteLine(e.Message); }
        // A call started from the page is cut off as the page closes, and recorded as stopped.
        Task[] singles;
        lock (r.Singles) singles = r.Singles.ToArray();
        try { await Task.WhenAll(singles); } catch (Exception) { }
        return 0;
    }

    // ---------- one request ----------

    /// <param name="elsewhere">It came in at the second address: from someone who is not at this computer.</param>
    static async Task Serve(Site site, TcpClient client, string token, PageRuns runs, bool elsewhere)
    {
        using (client)
            try
            {
                var stream = client.GetStream();
                stream.ReadTimeout = 15000;
                // A request that is not whole after half a minute is given up, so that one left open holds nothing.
                using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                var got = new MemoryStream();
                var chunk = new byte[16384];
                int headEnd = -1;
                // What comes before the empty line is short. Somebody who is not let in can send it too, so less of it is read at the second address.
                int most = elsewhere ? 64 << 10 : 1 << 20;
                while (headEnd < 0 && got.Length < most)
                {
                    int n = await stream.ReadAsync(chunk, patience.Token);
                    if (n <= 0) break;
                    // Only what is new is looked through, with the three bytes before it.
                    int from = (int)Math.Max(0, got.Length - 3);
                    got.Write(chunk, 0, n);
                    int at = got.GetBuffer().AsSpan(from, (int)got.Length - from).IndexOf("\r\n\r\n"u8);
                    if (at >= 0) headEnd = from + at;
                }
                if (headEnd < 0) return;
                var all = got.ToArray();
                var head = Encoding.ASCII.GetString(all, 0, headEnd).Split("\r\n");
                var first = head[0].Split(' ');
                string Header(string name) => head.Skip(1).Select(l => l.Split(':', 2)).Where(p => p.Length == 2 && p[0].Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p[1].Trim()).FirstOrDefault() ?? "";
                int length = int.TryParse(Header("Content-Length"), out var len) ? Math.Min(len, 1 << 20) : 0;
                // A program that passes a form on may send it in pieces, each with its length before it, and a piece of no length last.
                bool pieces = Header("Transfer-Encoding").Contains("chunked", StringComparison.OrdinalIgnoreCase);
                var body = new MemoryStream();
                body.Write(all, headEnd + 4, all.Length - headEnd - 4);
                // Somebody who is not let in is answered from these first lines alone. A little of what they send after them is
                // taken off the line and left unread, so that they are shown the answer, and no more than that.
                if (elsewhere && Known(site, Header, runs) == null) (length, pieces) = (Math.Min(length, 64 << 10), false);
                bool Whole() { Unchunk(body.ToArray(), out bool ended); return ended; }
                while (pieces ? !Whole() && body.Length < 1 << 20 : body.Length < length)
                {
                    int n = await stream.ReadAsync(chunk, patience.Token);
                    if (n <= 0) break;
                    body.Write(chunk, 0, n);
                }
                string host = Header("Host").Split(':')[0], method = first[0], target = first.Length > 1 ? first[1] : "/", sent = Encoding.UTF8.GetString(pieces ? Unchunk(body.ToArray(), out _) : body.ToArray());
                string? keeps = null;
                var (status, type, content, location) = elsewhere
                    // At the second address nobody is answered without a link of their own.
                    ? ThroughDoor(site, method, target, sent, Header, runs, out keeps)
                    // Here only a browser on this machine, asking for this page by its own address, is answered. This page asks
                    // nobody who they are, so what a program passed on from elsewhere is turned away.
                    : host is "localhost" or "127.0.0.1" && !PassedOn(head.Skip(1).Select(l => l.Split(':', 2)[0]))
                    ? Respond(site, method, target, sent, token, runs)
                    : ("403 Forbidden", "text/plain", "This page answers only on this machine. People elsewhere come in at its second address: see People on the page.", null);
                // Where to go on to is one line, whatever a form sent that it was made from.
                if (location != null) location = Regex.Replace(location, @"[\x00-\x1f\x7f]", "").Replace(" ", "%20");
                var bytes = Encoding.UTF8.GetBytes(content);
                string reply = $"HTTP/1.1 {status}\r\nContent-Type: {type}; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n"
                               + (location != null ? $"Location: {location}\r\n" : "") + (keeps != null ? $"Set-Cookie: {keeps}\r\n" : "")
                               // No other site shows the page inside its own, where a press meant for that site would land on a button here.
                               + "X-Content-Type-Options: nosniff\r\nX-Frame-Options: SAMEORIGIN\r\n"
                               // What is said elsewhere is kept out of search engines, and a link out of it does not say where it came from.
                               + (elsewhere ? "Referrer-Policy: no-referrer\r\nX-Robots-Tag: noindex, nofollow\r\n" : "") + "\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(reply));
                await stream.WriteAsync(bytes);
            }
            catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or OperationCanceledException) { }
    }

    /// <summary>
    /// A body that was sent in pieces, put together: each piece has its length before it, in hexadecimal, and one of no
    /// length ends it. <paramref name="ended"/> says whether that last one has come, with the empty line after it.
    /// </summary>
    static byte[] Unchunk(byte[] raw, out bool ended)
    {
        ended = false;
        var whole = new MemoryStream();
        for (int at = 0; at < raw.Length;)
        {
            int end = Array.IndexOf(raw, (byte)'\n', at);
            if (end < 0) break;
            string size = Encoding.ASCII.GetString(raw, at, end - at).Split(';')[0].Trim();
            // A length that cannot be read ends it as well: nothing more is waited for, and what came whole is what is taken.
            if (!int.TryParse(size, System.Globalization.NumberStyles.HexNumber, null, out int n) || n < 0) { ended = true; break; }
            if (n == 0) { ended = Encoding.ASCII.GetString(raw, at, raw.Length - at).Contains("\r\n\r\n"); break; }
            if (n > raw.Length - end - 1) break;
            whole.Write(raw, end + 1, n);
            at = end + 1 + n + 2;
        }
        return whole.ToArray();
    }

    static readonly Regex ItemPath = new(@"^/([PFIRpfir]\d+)$");

    /// <summary>What the page answers to one request. It touches no socket, so the self-check can call it.</summary>
    public static (string Status, string Type, string Content, string? Location) Respond(App a, string method, string target, string body, string token, bool runs) =>
        Respond(a, method, target, body, token, new PageRuns { Roles = runs });

    public static (string Status, string Type, string Content, string? Location) Respond(App a, string method, string target, string body, string token, PageRuns r, Visitor? from = null)
    {
        // How things stood before the page was drawn: what changes while it is drawn is then seen at the next look.
        string version = VersionNow(a, r);
        Asking(a, from, token);
        // Someone elsewhere is not shown who else is let in, and what is not theirs to send is not taken from them.
        if (from != null && target.Split('?')[0] is var asked && (asked == "/people" || method == "POST" &&
            !May(a, from, asked, Form(body).Where(f => f.Name == "id").Select(f => f.Value.Trim().ToUpperInvariant()).FirstOrDefault() ?? "")))
            return NotTheirs(a, from, r, asked == "/people" ? "Who is let in is seen and changed only at the computer this page runs on."
                : "It is for someone else to do, or it is done only at the computer this page runs on. Nothing was recorded.");
        var reply = Answer(a, method, target, body, token, r);
        if (reply.Type != "text/html") return reply;
        if (from != null) reply.Content = ForVisitor(a, from, reply.Content);
        // Where the page can be asked for again: a page that answers a form has the form's address, which only takes a form.
        int mark = reply.Content.IndexOf(" data-app=", StringComparison.Ordinal);
        if (mark < 0) return reply;
        string at = E(At(a, method, target.Split('?')[0], body));
        return (reply.Status, reply.Type, reply.Content.Insert(mark, $" data-at=\"{at}\" data-version=\"{E(version)}\"").Replace(ComesBack, ComesBack.Replace("value=\"\"", $"value=\"{at}\"")), reply.Location);
    }

    /// <summary>The address of the page that a request was answered with.</summary>
    static string At(App a, string method, string path, string body)
    {
        if (method == "GET") return path != "/" ? path : Unstarted(a) ? "/start" : Holding(a) != null ? "/decisions" : "/now";
        string Sent(string name) => Regex.Match(body, $@"(?:^|&){name}=([^&]*)") is { Success: true } m ? Uri.UnescapeDataString(m.Groups[1].Value.Replace('+', ' ')).Trim() : "";
        return path switch
        {
            "/work" or "/single" => "/running",
            "/start" => "/start",
            "/people" => "/people",
            "/roles" => "/files/roles",
            "/rubric" => "/looks",
            "/design" or "/design-choose" => "/designer",
            "/verdict" => "/looks/" + (Sent("piece") is { Length: > 5 } looked && looked.StartsWith("tree/") ? looked[5..] : "tree"),
            "/accept" when Sent("back") != "try" => "/now",
            "/repository" => "/now",
            "/accept" or "/build" or "/tried" or "/commands" => "/try",
            "/choose" or "/again" or "/report" => "/pieces/" + (Sent("piece") is { Length: > 0 } piece ? piece : "tree"),
            _ => ItemPath.IsMatch("/" + Sent("id")) ? "/" + Sent("id").ToUpperInvariant() : "/decisions",
        };
    }

    static (string Status, string Type, string Content, string? Location) Answer(App a, string method, string target, string body, string token, PageRuns r)
    {
        bool runs = r.Roles;
        string path = target.Split('?')[0], id = "";
        var typed = new List<string>();
        try
        {
            if (method == "GET" && path == "/version") return ("200 OK", "text/plain", VersionNow(a, r), null);
            // "?done=P0003.replied" says what was just recorded, on the page that comes after it.
            var done = Regex.Match(target, @"[?&]done=([PFIR]\d+|APP)\.(told|answered|replied|confirmed|decided|said|restored|oversee|stands|again|build|pause|started|described|left)\b");
            string? said = !done.Success ? null : done.Groups[2].Value switch
            {
                // What the action said it did, in the words the console prints.
                "told" => r.Told ?? "It was recorded.",
                "answered" => $"{done.Groups[1].Value}: your answer was recorded. It is read back to you before it is settled.",
                "replied" => $"{done.Groups[1].Value}: your reply was recorded with your answer. The whole is read back to you once more, and then it stands.",
                "confirmed" => $"{done.Groups[1].Value} is settled.",
                "left" => $"{done.Groups[1].Value}: left as it is. It is put on the list again if its rule changes.",
                "said" => "What you said is in the description. The frame is written again from it, questions that no longer arise are dropped, and what it was taken to mean is read back to you.",
                "restored" => $"{done.Groups[1].Value} was brought back.",
                "stands" => $"{done.Groups[1].Value}: that stands.",
                "again" => "The questions are looked over again with what you said in hand. What is done with them is read back to you as the first question.",
                "described" => "What you wrote is the description now. " + (r.Roles && (r.Only()?.Contains("framer") ?? true)
                    ? "The framer writes the frame from it, which takes several minutes, and its questions then appear here."
                    : r.Beside ? "The run going in another console writes the frame from it."
                    : "This page runs nothing as it was opened: start the framer under Running, or with espalier run."),
                "build" => CanPersist ? "Building starts as soon as the calls running here have finished. Once the top of the page says Building, this page can be closed and it goes on." : "Building goes on until you pause it or close this page.",
                "pause" => "Building is being paused. No new call starts, and the ones that are running finish. Your answers are still taken up.",
                "started" => "The call was started. It is under Running now, and what came of it is said here when it ends.",
                "oversee" => "All the questions will be looked over together, with every answer you have given. It takes a few minutes. What was done with them is read back to you as the first question.",
                _ => $"{done.Groups[1].Value} was recorded.",
            };
            // An application with nothing written of what it is to be opens on a box for it.
            if (method == "GET" && (path == "/start" || path == "/" && Unstarted(a)))
                return ("200 OK", "text/html", StartView(a, token, r, said), null);
            // The first thing waiting on the person, at its own address, so that a reload shows the same point.
            // While the questions are being rethought, the ones on hold are not led to, and neither is an issue.
            // The front, and the decisions, lead to it. With nothing waiting, the front is the view of now, unless the questions are being rethought.
            if (method == "GET" && path is "/" or "/decisions")
            {
                var hold = Holding(a);
                var held = OnHold(a.Points(), hold);
                return Items(a).FirstOrDefault(i => i.Waits && !held.Contains(i.Id) && (hold == null || i.Group != "issue") && Theirs(a, i.For)) is { } first
                    ? ("303 See Other", "text/plain", "", $"/{first.Id}{(done.Success ? "?" + done.Value.TrimStart('?', '&') : "")}")
                    : ("200 OK", "text/html", path == "/" && hold == null ? NowView(a, token, r, said) : Page(a, token, runs, said: said, r: r), null);
            }
            if (method == "GET" && path == "/now") return ("200 OK", "text/html", NowView(a, token, r, said), null);
            if (method == "GET" && path == "/try") return ("200 OK", "text/html", TryView(a, token, r, Asked(target, "build"), said), null);
            if (method == "GET" && path == "/check") return ("200 OK", "text/html", CheckView(a, token, r, said), null);
            if (method == "GET" && path == "/running") return ("200 OK", "text/html", RunningView(a, token, r, said), null);
            if (method == "GET" && path == "/people" && From == null) return ("200 OK", "text/html", PeopleView(a, token, r, said), null);
            if (method == "GET" && Regex.Match(path, @"^/calls/([^/]+)(?:/([^/]+))?$") is { Success: true } call)
                return ("200 OK", "text/html", call.Groups[2].Success ? CallFileView(a, r, call.Groups[1].Value, call.Groups[2].Value) : CallView(a, r, call.Groups[1].Value), null);
            if (method == "GET" && path == "/files/architecture.html")
                return a.Has("architecture.md") ? ("200 OK", "text/html", Architecture.Html(a), null) : ("404 Not Found", "text/plain", "There is no architecture yet.", null);
            if (method == "GET" && (path == "/files" || path.StartsWith("/files/")))
                return ("200 OK", "text/html", FilesView(a, r, path.Length > 7 ? path[7..] : "", token, said), null);
            if (method == "GET" && (path == "/pieces" || path.StartsWith("/pieces/")))
                return ("200 OK", "text/html", PiecesView(a, token, r, Uri.UnescapeDataString(path["/pieces".Length..]), said), null);
            if (method == "GET" && path == "/history") return ("200 OK", "text/html", HistoryView(a, r, target), null);
            if (method == "GET" && path == "/recordings") return ("200 OK", "text/html", RecordingsView(a, r), null);
            if (method == "GET" && path == "/designer") return ("200 OK", "text/html", DesignerView(a, token, r, said), null);
            if (method == "GET" && path == "/looks") return ("200 OK", "text/html", LooksView(a, token, r, said), null);
            if (method == "GET" && path.StartsWith("/looks/")) return ("200 OK", "text/html", LooksPieceView(a, token, r, Uri.UnescapeDataString(path["/looks".Length..]), said), null);
            if (method == "GET" && path == "/search")
                return Straight(a, Asked(target, "q")) is { } straight ? ("303 See Other", "text/plain", "", straight) : ("200 OK", "text/html", SearchView(a, r, Asked(target, "q")), null);
            if (method == "GET" && Regex.Match(path, @"^/evidence/(E\d{4})(?:/(.*))?$") is { Success: true } seen)
                return ("200 OK", "text/html", EvidenceView(a, r, seen.Groups[1].Value, Uri.UnescapeDataString(seen.Groups[2].Value)), null);
            if (method == "GET" && ItemPath.Match(path) is { Success: true } at)
                return ("200 OK", "text/html", Page(a, token, runs, at.Groups[1].Value.ToUpperInvariant(), said: said, r: r), null);
            if (method != "POST") return ("404 Not Found", "text/plain", "There is nothing here.", null);

            var form = Form(body);
            string One(string name) => form.Where(f => f.Name == name).Select(f => f.Value).FirstOrDefault() ?? "";
            id = One("id").Trim().ToUpperInvariant();
            typed = form.Where(f => f.Name is "text" or "more" or "whole" && f.Value.Trim().Length > 0).Select(f => f.Value.Trim()).ToList();
            // Building started or paused, and one call started now.
            if (path is "/work" or "/single")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was done. This one is current.");
                    return ("303 See Other", "text/plain", "Done.", Act(a, path, One, r));
                }
                catch (EspalierError e) { return ("200 OK", "text/html", RunningView(a, token, r, problem: e.Message), null); }
            // Who is let in from elsewhere: a link made or taken back, and where the page is reached.
            if (path == "/people" && From == null)
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was changed. This one is current.");
                    return ("303 See Other", "text/plain", "Done.", ActOnPeople(a, One, r));
                }
                catch (EspalierError e) { return ("200 OK", "text/html", PeopleView(a, token, r, problem: e.Message, typed: One("do") == "let" ? One("name") : ""), null); }
            // What is to be built, written on the page as it would be in the file.
            if (path == "/start")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was recorded. This one is current.");
                    if (One("words").Trim().Length == 0) throw new EspalierError("Write what you want built first.");
                    bool first = Unstarted(a);
                    Owner.Say(a, One("words"), By);
                    return ("303 See Other", "text/plain", "Recorded.", first ? "/?done=APP.described" : "/?done=APP.said");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", StartView(a, token, r, problem: e.Message, words: One("words")), null); }
            // About a piece: a version of it chosen, the piece built again, or an issue reported in it or in the application.
            if (path is "/choose" or "/again" or "/report")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was recorded. This one is current.");
                    return ("303 See Other", "text/plain", "Recorded.", ActOnPiece(a, path, One, r));
                }
                catch (EspalierError e) { return ("200 OK", "text/html", PiecesView(a, token, r, One("piece") is { Length: > 0 } piece ? piece : "tree", problem: e.Message, typed: One("words")), null); }
            // A repository on the host, for an application that is on this computer only.
            if (path == "/repository")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was done. This one is current.");
                    r.Told = Repository.Make(a, By ?? Environment.UserName);
                    return ("303 See Other", "text/plain", "Done.", "/now?done=APP.told");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", NowView(a, token, r, problem: e.Message), null); }
            // The build to try, accepted with what the person says of it.
            if (path == "/accept")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was recorded. This one is current.");
                    r.Told = Owner.Accept(a, One("version"), One("words"), By);
                    return ("303 See Other", "text/plain", "Recorded.", One("back") == "try" ? $"/try?build={Uri.EscapeDataString(One("version"))}&done=APP.told" : "/now?done=APP.told");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", One("back") == "try" ? TryView(a, token, r, One("version"), problem: e.Message) : NowView(a, token, r, problem: e.Message), null); }
            // A build started for the person to try, how it is started, and how each walk-through went.
            if (path is "/build" or "/tried" or "/commands")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was done. This one is current.");
                    return ("303 See Other", "text/plain", "Done.", ActOnBuild(a, path, One, r));
                }
                catch (Exception e) when (e is EspalierError or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                {
                    return ("200 OK", "text/html", TryView(a, token, r, One("version"), problem: e.Message, given: path == "/commands" ? One : null), null);
                }
            // What the person wants it to look and feel like, and what they say of a piece after looking at its versions.
            if (path == "/rubric")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was changed. This one is current.");
                    r.Told = SetRubric(a, One("text"), One("was"));
                    return ("303 See Other", "text/plain", "Recorded.", "/looks?done=APP.told");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", LooksView(a, token, r, problem: e.Message, typed: One("text")), null); }
            if (path == "/design")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was changed. This one is current.");
                    r.Told = SetDesign(a, One("text"), One("had"));
                    return ("303 See Other", "text/plain", "Recorded.", "/designer?done=APP.told");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", DesignerView(a, token, r, problem: e.Message, design: One("text")), null); }
            if (path == "/design-choose")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was changed. This one is current.");
                    r.Told = ChooseDesign(a, One("model"));
                    return ("303 See Other", "text/plain", "Recorded.", "/designer?done=APP.told");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", DesignerView(a, token, r, problem: e.Message), null); }
            if (path == "/verdict")
            {
                string looked = One("piece") is { Length: > 5 } key && key.StartsWith("tree/") ? key[5..] : "tree";
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was recorded. This one is current.");
                    r.Told = Looks.Give(a, One("piece"), One("version"), One("again") == "yes", One("words"), One("saw").Split(' ', StringSplitOptions.RemoveEmptyEntries),
                        By ?? a.PeopleFor("owner").FirstOrDefault() ?? Environment.UserName);
                    return ("303 See Other", "text/plain", "Recorded.", $"/looks/{looked}?done=APP.told");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", LooksPieceView(a, token, r, looked, problem: e.Message, typed: One("words")), null); }
            }
            // Who holds each seat, as the person wrote it over.
            if (path == "/roles")
                try
                {
                    if (One("token") != token) throw new EspalierError("That page was out of date, so nothing was changed. This one is current.");
                    r.Told = SetRoles(a, One("text"), One("was"));
                    return ("303 See Other", "text/plain", "Recorded.", "/files/roles?done=APP.told");
                }
                catch (EspalierError e) { return ("200 OK", "text/html", FilesView(a, r, "roles", token, problem: e.Message, typed: One("text")), null); }
            if (One("token") != token) return ("200 OK", "text/html", Page(a, token, runs, id, "That page was out of date, so nothing was recorded. This one is current.", typed), null);
            Point Named() => new Point(a, id) is { L.Count: > 0 } p ? p : throw new EspalierError($"No point {id}.");
            var was = Items(a).FirstOrDefault(i => i.Id == id);
            string group = was?.Group ?? "";
            string how;
            switch (path)
            {
                case "/say":
                    // Something about the whole application. The questions are rethought, so the person is taken off the one they were on.
                    if (One("whole").Trim().Length == 0) throw new EspalierError("Write what you want to say about the whole thing first.");
                    bool firstWords = Unstarted(a);
                    Owner.Say(a, One("whole"), By);
                    return ("303 See Other", "text/plain", "Recorded.", firstWords ? "/?done=APP.described" : "/?done=APP.said");
                case "/oversee":
                    Owner.Oversee(a, By);
                    return ("303 See Other", "text/plain", "Recorded.", "/?done=APP.oversee");
                case "/restore": Owner.Restore(a, Named(), By); how = "restored"; break;
                case "/answer":
                {
                    // What was ticked, then the person's own words, exactly as they were given.
                    var picked = form.Where(f => f.Name == "choice").Select(f => f.Value).ToList();
                    string own = One("text").Trim();
                    string text = picked.Count > 0 ? string.Join(" and ", picked) + (own.Length > 0 ? ". " + own : "") : own;
                    if (text.Length == 0) throw new EspalierError($"{id}: tick a choice or write an answer first.");
                    // A point that reads something back is settled by a yes, and anything else is passed on. Neither is read back as an answer.
                    var to = Named();
                    bool readsBack = to.ReadsBack && !to.Dropped, oversaw = to.Oversaw;
                    Owner.Answer(a, to, text, By);
                    how = !readsBack ? "answered" : new Point(a, to.Id).State == "answered" ? "stands" : oversaw ? "again" : "said";
                    break;
                }
                case "/reply":
                {
                    // A tick under what a model put to the person is a reply to that model, in the words of
                    // the choice ticked. A part of what the read-back added is struck with its button, and
                    // that too is recorded in words. The one box holds anything else, in the person's own words.
                    var strikes = form.Where(f => f.Name == "strike" && Regex.IsMatch(f.Value, @"^\(\d+\)$|^all$")).Select(f => f.Value).ToList();
                    string struck = strikes.Contains("all") ? "Strike all of it." : strikes.Count > 0 ? $"Strike {string.Join(" and ", strikes)}." : "";
                    var replies = form.Where(f => f.Name.StartsWith("pick-")).GroupBy(f => f.Name["pick-".Length..])
                        .Select(g => (To: g.Key, Text: string.Join(" Also: ", g.Select(f => f.Value))))
                        .Append((To: "added", Text: struck)).Append((To: "", Text: One("more"))).ToList();
                    if (replies.All(r => r.Text.Trim().Length == 0)) throw new EspalierError($"{id}: tick something, strike something, or write in the box first.");
                    Owner.Reply(a, Named(), replies, By, int.TryParse(One("n"), out var n) ? n : null);
                    how = "replied";
                    break;
                }
                case "/confirm": Owner.Confirm(a, Named(), By); how = "confirmed"; break;
                case "/leave": Owner.Leave(a, Named(), By); how = "left"; break;
                case "/flag": Owner.Decide(a, true, id, One("decided"), By); how = "decided"; break;
                case "/issue":
                    r.Told = Owner.DecideIssue(a, id, One("decided"), One("more"), By);
                    how = "told";
                    // One that waited leads on to the next that waits. Any other stays in view, as it is now.
                    if (group == "issue") break;
                    return ("303 See Other", "text/plain", "Recorded.", $"/{id}?done={id}.told");
                case "/request":
                    r.Told = Owner.Decide(a, false, id, One("decided"), By);
                    return ("303 See Other", "text/plain", "Recorded.", $"/{id}?done={id}.told");
                case "/offer":
                    // The change repair made in the platform is put up for review. Nothing is merged.
                    r.Told = Repository.PutUp(a, id, One("title"), One("text"), By);
                    return ("303 See Other", "text/plain", "Done.", $"/{id}?done={id}.told");
                case "/told":
                    r.Told = Owner.Told(a, id, One("more"), By);
                    return ("303 See Other", "text/plain", "Recorded.", $"/{id}?done={id}.told");
                default: return ("404 Not Found", "text/plain", "There is nothing here.", null);
            }
            // What is left as it is, or decided from the list to check, leads back to that list.
            if (how == "left" || One("back") == "check") return ("303 See Other", "text/plain", "Recorded.", $"/check?done={id}.{how}");
            // On to the next point of the same kind and for the same seat, so that one kind of work is done in one go.
            var waiting = Items(a).Where(i => i.Waits && i.Id != id && Theirs(a, i.For)).OrderBy(i => i.For == (was?.For ?? "owner") ? 0 : 1).ToList();
            var next = waiting.FirstOrDefault(i => i.Group == group && i.For == was?.For && string.CompareOrdinal(i.Id, id) > 0) ?? waiting.FirstOrDefault(i => i.Group == group) ?? waiting.FirstOrDefault();
            return ("303 See Other", "text/plain", "Recorded.", $"/{next?.Id ?? id}?done={id}.{how}");
        }
        catch (EspalierError e)
        {
            return ("200 OK", "text/html", Page(a, token, runs, id.Length > 0 ? id : null, e.Message, typed), null);
        }
    }

    /// <summary>Changes whenever a call finishes, a call starts, or a person records something. The page asks for it to know when to show new results.</summary>
    static string Version(App a) =>
        $"{(File.Exists(a.Rel("ledger.md")) ? new FileInfo(a.Rel("ledger.md")).Length : 0)}-{a.Calls().Count(c => c.Result == "running")}-{Status(a)}";

    /// <summary>The same, with what only this page knows: a run being started, a call it started that has ended, and a build it started.</summary>
    static string VersionNow(App a, PageRuns r) =>
        $"{Version(a)}-{Building(a, r).Words}{(r.NotBegun != null ? "-not" : "")}-{r.SaidAt}-{r.Trying?.Version}{(r.Trying is { } t && t.There() ? "+" : "")}{r.Computer.Stamp}";

    // ---------- what is being worked on ----------

    /// <summary>
    /// What is rethinking the questions just now, if anything: the frame, written again because the owner
    /// said something about the whole application, or a look over all the questions. While it lasts the
    /// questions on the page may be dropped or decided, so the page does not ask for answers to them.
    /// </summary>
    static (string Role, string Lead, string What)? Holding(App a)
    {
        if (a.Has("frame.md") && a.FrameStale().Any(l => l.StartsWith(Owner.Said, StringComparison.Ordinal)))
            return ("framer", "The questions are being rethought. You do not need to answer anything now.",
                "The frame is being written again from what you said about the whole application. Questions that no longer arise will be dropped, " +
                "and what your words were taken to mean will come back as the first question.");
        if (a.Has("oversee.md"))
            return ("overseer", "The questions are being looked over together. You do not need to answer anything now.",
                "Every answer you have given and every open question are being read at once. Questions that repeat each other, that an answer of yours " +
                "already settles, or that are details will be taken off your list, and what was done will come back as the first question.");
        return null;
    }

    /// <summary>
    /// The points that are on hold while the questions are rethought: every question that waits on the
    /// person, and a read-back that the same rethinking will replace. Another read-back still wants its answer.
    /// </summary>
    static HashSet<string> OnHold(List<Point> points, (string Role, string Lead, string What)? hold) => hold is not { } h ? new()
        : points.Where(p => Board.Stage(p) is "asked" or "confirm" or "question" && (!p.ReadsBack || p.RaisedByRole == h.Role)).Select(p => p.Id).ToHashSet();

    /// <summary>What a running call is doing, in the words of someone waiting for it.</summary>
    static string Doing(CallRecord c) => c.Role switch
    {
        "answer-writer" => $"reading your answer to {c.Target} back to you",
        "pushback" => $"checking the read-back of {c.Target} ({c.Model})",
        "collision" => $"checking your answers against each other ({c.Model})",
        "framer" => c.Variant == "revise" ? "writing the frame again" : "writing the frame",
        "overseer" => "looking the questions over together",
        "outfitter" => "choosing what the application is built with",
        "examiner" => "trying the assembled application",
        Looks.Seat when c.Variant == Design.Choose => "choosing between the designs of how the screens are to look, in your place",
        Looks.Seat => $"looking at how {c.Target} came out, in your place",
        Design.Seat when c.Target.StartsWith('P') => $"answering {c.Target}, a question about how it looks, in your place",
        Design.Seat => c.Variant == Design.Review ? "looking at the whole screens of the assembled application" : "writing how the screens are to look",
        "triage" => "weighing what was found",
        Review.Seat => c.Target == "tree" ? "reading the code of the whole application" : $"reading the code of {(c.Target.StartsWith("tree/") ? c.Target["tree/".Length..] : c.Target)}",
        Documents.Role => "writing the documents of the build that was kept",
        "architect" => "setting the layers and what each system offers",
        "follow-up" => "looking at a request again",
        "question-writer" => $"preparing {c.Target} ({c.Model})",
        _ => $"{c.Role} on {c.Target} ({c.Model})",
    };

    /// <summary>How long ago a call started. The page keeps it counting.</summary>
    static string Since(string started)
    {
        if (!DateTimeOffset.TryParse(started, out var t0)) return "a while";
        int s = (int)Math.Max(0, (DateTimeOffset.Now - t0).TotalSeconds);
        return $"<span data-since=\"{E(started)}\">{(s < 60 ? $"{s} s" : $"{s / 60} min {s % 60} s")}</span>";
    }

    static string About(int seconds) => seconds < 90 ? $"about {seconds} seconds" : $"about {(int)Math.Round(seconds / 60.0)} minutes";

    // ---------- what there is to show ----------

    /// <summary>The groups of the list, in the order a person is taken through them.</summary>
    static readonly (string Key, string Title)[] Groups =
    {
        ("asked", "Asked about your answers"), ("confirm", "Read back to confirm"), ("question", "Questions for you"),
        ("issue", "Issues waiting on you"), ("working", "Being worked on now"), ("queued", "Not started yet"), ("check", "To check: decided without you"), ("looked", "Looked over and left as is"),
        ("inhand", "Issues to be dealt with"), ("later", "Issues kept for later"), ("request", "Requests to the platform"),
        ("settled", "Settled"), ("aside", "Set aside"), ("dropped", "Dropped"),
    };

    /// <summary>The groups shown folded: nothing in them waits on the person.</summary>
    static readonly string[] Folded = { "check", "looked", "inhand", "later", "request", "settled", "aside", "dropped" };

    /// <summary>One line of the list: a point, a guess a builder made, an issue, or a request to the platform. Waits is true when it needs the person. For is the seat it is for, and Round how often it was answered.</summary>
    record Item(string Id, string Title, string Group, string Note, string For = "owner", int Round = 0)
    {
        public bool Waits => Group is "asked" or "confirm" or "question" or "issue";
    }

    static List<Item> Items(App a)
    {
        using (a.Lock()) return Items(a.Points(), a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList(), a.Issues());
    }

    /// <param name="calls">The calls there are, where it matters whether one is running on a point or an issue now. Without them, nothing is said to be worked on.</param>
    static List<Item> Items(List<Point> points, List<(string Id, string File, List<string> L)> held, List<Issue> issues, List<CallRecord>? calls = null)
    {
        var items = new List<Item>();
        var running = RunningOf(calls);
        // What the owner looked over and left as it is, with the rule as it stood. A rule changed since puts it back on the list.
        var left = points.Count > 0 ? Owner.LeftAsIs(points[0].App) : new Dictionary<string, string>();
        foreach (var p in points)
        {
            string stage = Board.Stage(p);
            bool stood = p.Last is { InPlace: true }, now = running.Any(c => c.Target == p.Id);
            string group = stage is "reading" or "preparing" or "standing in" ? now ? "working" : "queued"
                : stage != "decided" ? stage
                : !stood && left.TryGetValue(p.Id, out var rule) && rule == T.OneLine(p.RuleNow) ? "looked" : "check";
            items.Add(new Item(p.Id, p.About, group,
                stage == "reading" ? $"your answer is {(now ? "being" : "to be")} read back" : stage == "preparing" ? (p.Route == "settle" ? $"two models agree, and a third {(now ? "is checking" : "is to check")}" : $"a brief is {(now ? "being" : "to be")} written")
                : stage == "standing in" ? (stood ? $"the {p.Last!.Role}'s answer is {(now ? "being" : "to be")} read back" : $"the {(Design.Answers(p.App, p) ? Design.Seat : Flow.StandInName)} {(now ? "is answering" : "answers")} it in your place")
                : stage == "question" && stood && p.PutToOwner.Length > 0 ? $"the {p.Last!.Role}'s answer is built on meanwhile"
                : group == "check" ? (stood ? $"the {p.Last!.Role} answered it" : $"{Owner.DecidedBy(p)} decided it") : "", p.For, p.Answers.Count));
        }
        items.AddRange(held.Select(f => new Item(f.Id, T.Get(f.L, "ASSUMED") ?? "", "check", "a guess made while building")));
        items.AddRange(IssueItems(issues, running));
        // What reads back something the owner said about the whole application comes before everything else that waits.
        var first = points.Where(p => p.ReadsBack).Select(p => p.Id).ToHashSet();
        return items.OrderBy(i => first.Contains(i.Id) && i.Group == "question" ? -1 : Array.FindIndex(Groups, g => g.Key == i.Group))
            // What is for one seat stays together.
            .ThenBy(i => i.Waits ? SeatOrder(i.For) : 0).ThenBy(i => i.Waits ? i.For : "", StringComparer.Ordinal)
            // Issues stay in the order they came: most serious first.
            .ThenBy(i => i.Id[0] == 'I' ? "" : i.Id, StringComparer.Ordinal).ToList();
    }

    // ---------- the page ----------

    static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    static readonly Regex Choice = new(@"^\s*(?:\(([a-z]{1,4})\)|([A-H])[:.)])\s+(\S.*)$");
    static readonly Regex Writer = new(@"^From (\S+):$");

    /// <summary>
    /// A question's text as HTML. A line that starts a lettered choice becomes a box to tick,
    /// and the lines under it stay with it. Everything else is shown as written. With tick
    /// false the choices are only shown, for a question that is there to be read again.
    /// </summary>
    static string QuestionHtml(List<string> lines, bool tick = true)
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
                sb.Append(tick
                    ? $"<label class=\"choice\"><input type=\"checkbox\" name=\"choice\" value=\"{E(c.Value)}\"><span><b>{E(c.Letter)}</b> {E(string.Join(" ", c.Text))}</span></label>\n"
                    : $"<p class=\"choice shown\"><span><b>{E(c.Letter)}</b> {E(string.Join(" ", c.Text))}</span></p>\n");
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
            else if (choice == null && line.StartsWith("- "))
            {
                // One thing of a list: shown on a line of its own.
                Flush();
                // A listed line names points by id: each id opens that point.
                sb.Append($"<p class=\"listed\">{Regex.Replace(E(line[2..].Trim()), @"\bP\d{4}\b", m => $"<a href=\"/{m.Value}\">{m.Value}</a>")}</p>\n");
            }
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

    /// <summary>What a model wrote in its own words, as paragraphs. A link written [text](address) becomes a link.</summary>
    static string Prose(string text) => string.Join("", Regex.Split(text.Trim(), @"\n\s*\n").Where(x => x.Trim().Length > 0).Select(x =>
        "<p>" + Regex.Replace(E(T.OneLine(x)), @"\[([^\]]+)\]\((https?://[^\s)]+)\)", "<a href=\"$2\" target=\"_blank\" rel=\"noopener noreferrer\">$1</a>") + "</p>\n"));

    static string Count(int n, string what) => n == 1 ? $"1 {what}" : $"{n} {what}s";

    /// <summary>A question that opens the way a yes-or-no question does, and offers no "or".</summary>
    static readonly Regex YesOrNo = new(@"^(?!.*\bor\b)(Is|Are|Was|Were|Should|May|Can|Could|Does|Do|Did|Must|Will|Would|Has|Have)\b", RegexOptions.IgnoreCase);

    public static string Page(App a, string token, bool runs, string? focus = null, string? problem = null, List<string>? typed = null, string? said = null, PageRuns? r = null)
    {
        List<Point> points;
        List<CallRecord> calls;
        List<(string Id, string File, List<string> L)> held;
        List<Issue> issues;
        List<Requests.Request> requests;
        r ??= new PageRuns { Roles = runs };
        using (a.Lock())
        {
            points = a.Points();
            calls = a.Calls();
            held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
            issues = a.Issues();
            requests = Requests.All(a).Where(q => q.Open).ToList();
        }
        var items = Items(points, held, issues, calls);
        items.AddRange(requests.Select(q => new Item(q.Id, q.Get("WHAT"), "request",
            (q.State == "sent" ? ChangeWaits(q) : ForMaintainer(a, q) ? "for the maintainer to start" : "open") + (q.Waited ? ", and a piece waits on it" : ""), "platform-maintainer")));
        var running = calls.Where(c => c.Result == "running").ToList();
        // While the questions are being rethought, the ones that wait are on hold.
        var hold = Holding(a);
        var onHold = OnHold(points, hold);
        // Something read back to the person that still wants its answer. It comes before a look over the questions.
        var readBack = points.FirstOrDefault(p => p.ReadsBack && p.State == "open" && !onHold.Contains(p.Id));
        string firstWaiting = items.FirstOrDefault(i => i.Waits && !onHold.Contains(i.Id) && Theirs(a, i.For))?.Id ?? "";
        var here = focus == null ? null : items.FirstOrDefault(i => i.Id == focus) ?? Unlisted(a, focus);
        if (focus != null && here == null) problem ??= $"There is no {focus} here.";
        int N(string group) => items.Count(i => i.Group == group);

        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        int waitsNow = items.Count(i => i.Waits && !onHold.Contains(i.Id) && Theirs(a, i.For));
        sb.Append($"<title>{(waitsNow > 0 ? $"({waitsNow}) " : "")}{E(here != null ? here.Id + ": " : "")}{E(a.Name)}</title>\n<style>{Css}{ViewCss}</style></head><body{(hold != null ? " data-hold=\"1\"" : "")} data-waits=\"{waitsNow}\" data-first=\"{firstWaiting}\" data-app=\"{E(a.Name)}\" data-token=\"{token}\">\n");
        sb.Append($"<header class=\"top\"><a class=\"app\" href=\"/\">{E(a.Name)}</a> <a class=\"others\" href=\"/applications\">other applications</a>\n");
        sb.Append($"<span class=\"counts\">{N("asked")} asked about · {N("confirm")} to confirm · {Count(N("question"), "question")}{(N("issue") > 0 ? $" · {Count(N("issue"), "issue")} to decide" : "")}{(N("working") > 0 ? $" · {N("working")} being worked on" : "")}{(N("queued") > 0 ? $" · {N("queued")} not started yet" : "")}{(N("check") > 0 ? $" · {N("check")} to check" : "")} · {N("settled")} settled{(N("aside") > 0 ? $" · {N("aside")} set aside" : "")}{(N("dropped") > 0 ? $" · {N("dropped")} dropped" : "")}</span>\n");
        sb.Append(BuildSwitch(a, r, token));
        sb.Append(Tabs("decisions", waitsNow, running.Count, Unstarted(a)));
        // What is running, where it can be seen. While the questions are rethought it says so in full, with how long it has been at it.
        if (hold is { } h)
        {
            var mine = running.FirstOrDefault(c => c.Role == h.Role);
            var last = calls.LastOrDefault(c => c.Role == h.Role && c.Seconds > 0 && c.Result.StartsWith("ok"));
            string usual = last == null ? "" : $" The last time it took {About(last.Seconds)}.";
            string status = mine != null ? $"It has been running for {Since(mine.Started)}.{usual} This page shows the result when it is ready."
                : r.Beside ? $"The run that is going takes it up.{usual}"
                : !runs ? "Nothing runs from this page as it was started. <code>espalier run</code> takes it up."
                : running.Count > 0 ? $"It starts when this has finished: {E(string.Join("; ", running.Select(Doing)))}.{usual}"
                : $"It is about to start.{usual}";
            if (h.Role == "framer" && a.Has("oversee.md")) status += " The look over the questions that you asked for comes after it.";
            sb.Append($"<div class=\"hold\" role=\"status\"><span class=\"spin\" aria-hidden=\"true\"></span><div><p class=\"lead\">{E(h.Lead)}</p><p>{E(h.What)}</p><p class=\"status\">{status}</p></div></div>\n");
        }
        else if (running.Count > 0)
            sb.Append($"<div class=\"working\" role=\"status\"><span class=\"spin\" aria-hidden=\"true\"></span><span><b>Working now:</b> {string.Join(" · ", running.Select(c => $"{E(Doing(c))}, {Since(c.Started)}"))}</span></div>\n");
        // Always there, and folded: the way to say that the questions are going the wrong way, or that what is wanted has changed.
        bool looking = a.Has("oversee.md");
        // What a look would deal with: the questions that wait on the owner, not what only reads something back to them.
        int open = points.Count(p => !p.ReadsBack && Board.Stage(p) is "asked" or "confirm" or "question");
        sb.Append("<div class=\"bar\">\n" + (looking || hold != null ? ""
            : readBack != null && open > 0
            ? $"<p class=\"hint\"><a href=\"/{readBack.Id}\">{readBack.Id}</a> reads something back to you. Answer it first: the other {Count(open, "question")} can be looked over together after it.</p>\n"
            : open < 2 ? ""
            : $"<form method=\"post\" action=\"/oversee\"><input type=\"hidden\" name=\"token\" value=\"{token}\"><input type=\"hidden\" name=\"id\" value=\"{E(here?.Id ?? "")}\">" +
              $"<button class=\"quiet\" title=\"One model reads every answer and every open question together. The same question asked twice, what an answer already settles, and details are taken off your list.\">Have the {open} questions looked over together</button></form>\n"));
        sb.Append($"<details class=\"whole\"><summary>Say something about the whole thing</summary>\n<form method=\"post\" action=\"/say\"><input type=\"hidden\" name=\"token\" value=\"{token}\"><input type=\"hidden\" name=\"id\" value=\"{E(here?.Id ?? "")}\">\n" +
                  "<p class=\"hint\">For when the questions are going the wrong way, are too detailed, or what you want has changed. Your words go into the description. " +
                  "The frame is written again from it, questions that no longer arise are dropped, and what it was taken to mean is read back to you.</p>\n" +
                  "<textarea name=\"whole\" rows=\"3\" placeholder=\"In your own words.\"></textarea>\n<button>Send</button>\n</form></details>\n</div>\n");
        // The program is older than its source, so the roles are already using texts that this program was not written for.
        if (Program.NewerSource(a.Root) is { } newer)
            sb.Append($"<div class=\"banner problem\"><p><b>This page is running an older build of Espalier.</b> run/{E(newer)} has changed since it was built, and the roles already use their newer texts. " +
                      $"Close this page with Ctrl+C in its console, delete <code>{E(Path.Combine(a.Root, "run", "out"))}</code>, and start it again.</p></div>\n");
        if (said != null) sb.Append($"<p class=\"banner done\">{E(said)}</p>\n");
        if (problem != null)
        {
            sb.Append($"<div class=\"banner problem\"><p>{E(problem)}</p>\n");
            if (typed is { Count: > 0 }) sb.Append("<p>What you had typed, to copy:</p>" + string.Join("", typed.Select(t => $"<pre>{E(t)}</pre>")) + "\n");
            sb.Append("</div>\n");
        }

        // ---- the list of everything, by what is needed ----
        sb.Append(hold == null ? "<div class=\"shell\">\n<nav id=\"points\">\n" : "<div class=\"shell\">\n<nav class=\"held\" id=\"points\">\n<p class=\"holdnote\">On hold. Nothing here needs an answer now.</p>\n");
        // Who the questions are for: a seat each, and the list can be cut down to one of them.
        var seats = SeatsIn(items);
        sb.Append(SeatPicker(items, seats, onHold));
        foreach (var (key, title) in Groups)
        {
            var group = items.Where(i => i.Group == key).ToList();
            if (group.Count == 0) continue;
            if (key == "check") group = InOrder(group, Resting(a, group.Select(i => i.Id), held));
            bool folded = Folded.Contains(key);
            sb.Append(folded ? $"<details data-keep=\"list-{key}\"{(here?.Group == key ? " open" : "")}><summary>{title} <span class=\"n\">{group.Count}</span></summary>\n" : $"<div class=\"group\"><h2>{title} <span class=\"n\">{group.Count}</span></h2>\n");
            if (key == "check") sb.Append("<p class=\"hint\"><a href=\"/check\">All of them on one page, most rested on first</a></p>\n");
            foreach (string seat in SeatsIn(group))
            {
                var its = group.Where(i => i.For == seat).ToList();
                sb.Append($"<div data-for=\"{E(seat)}\">{(seats.Count > 1 && key is not ("issue" or "request") && (key is "asked" or "confirm" or "question" || seat != "owner" || its.Count < group.Count) ? $"<h3>{E(SeatTitle(a, seat))}{(its.Count < group.Count ? $" <span class=\"n\">{its.Count}</span>" : "")}</h3>" : "")}\n<ul>\n");
                foreach (var i in its)
                    sb.Append($"<li{(onHold.Contains(i.Id) ? " class=\"onhold\"" : "")}><a href=\"/{i.Id}\"{(i.Id == here?.Id ? " class=\"cur\"" : "")}><span class=\"id\">{i.Id}</span><span class=\"t\">{E(i.Title)}</span>{(i.Note.Length > 0 ? $"<i>{E(i.Note)}</i>" : "")}</a></li>\n");
                sb.Append("</ul></div>\n");
            }
            sb.Append(folded ? "</details>\n" : "</div>\n");
        }
        sb.Append("</nav>\n<main>\n");

        // ---- the one point in view ----
        string hidden = $"<input type=\"hidden\" name=\"token\" value=\"{token}\">";
        string Box(string name, string hint, int rows = 3) => $"<textarea name=\"{E(name)}\" rows=\"{rows}\" placeholder=\"{E(hint)}\"></textarea>\n";
        // The question with boxes to tick and a box for the person's own words. Nothing is filled in beforehand.
        string AnswerForm(Point p, string button, string hint) =>
            $"<form method=\"post\" action=\"/answer\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\">\n<div class=\"question\">\n{QuestionHtml(Board.Question(p))}</div>\n" +
            // Findings an earlier version folded into this point, which have no page of their own.
            (T.All(p.L, "ALSO") is { Count: > 0 } also ? "<div class=\"ask more\"><p class=\"who\">Also found between the same answers. Answer these here, in your own words</p><ul>" +
                string.Join("", also.Select(x => $"<li>{E(x)}</li>")) + "</ul></div>\n" : "") +
            (p.RuleNow.Length > 0 && p.Last == null && !p.ReadsBack ? $"<p class=\"meanwhile\"><b>Built on until you answer:</b> {E(p.RuleNow)}</p>\n" : "") +
            Box("text", hint) + $"<button>{E(button)}</button>\n</form>\n";
        // An answer as it was given and as it was read.
        string Given(Answer ans, bool withAdded)
        {
            var d = new StringBuilder("<dl>\n");
            d.Append($"<dt>You answered</dt><dd>{E(ans.Get("AS TYPED"))}</dd>\n");
            if (ans.Replies.Count > 0)
                d.Append("<dt>And replied</dt><dd><ul class=\"replies\">" + string.Join("", ans.Replies.Select(r =>
                    $"<li>{(r.To is "unasked" or Owner.OwnWords ? "" : $"<span class=\"to\" title=\"{E(r.To)}\">{E(r.To.Length > 150 ? r.To[..150].TrimEnd() + "…" : r.To)}</span>")}{E(r.Text)}</li>")) + "</ul></dd>\n");
            if (ans.Get("RULE AS READ").Length > 0) d.Append($"<dt>Read as</dt><dd class=\"rule\">{E(ans.Get("RULE AS READ"))}</dd>\n");
            if (withAdded && Added(ans).Length > 0)
            {
                var (intro, parts) = AddedParts(Added(ans));
                d.Append($"<dt>Added by the read-back, for you to strike</dt><dd>{E(intro)}" +
                         (parts.Count > 0 ? "<ul class=\"parts\">" + string.Join("", parts.Select(x => $"<li><b>{E(x.Mark)}</b> {E(x.Text)}</li>")) + "</ul>" : "") + "</dd>\n");
            }
            if (ans.Get("CONSEQUENCE").Length > 0) d.Append($"<dt>Least obvious consequence</dt><dd>{E(ans.Get("CONSEQUENCE"))}</dd>\n");
            return d.Append("</dl>\n").ToString();
        }
        // What came before, for the side of the page: what the models noted, the question, and earlier answers.
        string Before(Point p, Answer ans, bool openNotes)
        {
            var d = new StringBuilder();
            var (changes, accepted) = Board.Notes(ans);
            if (changes.Count > 0)
                d.Append($"<details{(openNotes ? " open" : "")}><summary>What changes if it stands ({Count(changes.Count, "note")})</summary><ul>" +
                         string.Join("", changes.Select(c => $"<li><span class=\"to\">{E(c.Model)}</span> {E(c.Text)}</li>")) + "</ul></details>\n");
            if (accepted.Count > 0) d.Append($"<p class=\"aside\">Accepted as read by {E(string.Join(", ", accepted))}.</p>\n");
            d.Append($"<details><summary>The question, as it was asked</summary><div class=\"question\">\n{QuestionHtml(Board.Question(p), false)}</div></details>\n");
            var earlier = p.Answers.Where(x => x.N < ans.N).ToList();
            if (earlier.Count > 0)
                d.Append($"<details><summary>{Count(earlier.Count, "earlier answer")}</summary><ol class=\"earlier\">" + string.Join("", earlier.Select(x =>
                    $"<li value=\"{x.N}\">“{E(x.Get("AS TYPED"))}”{(x.Get("RULE AS READ").Length > 0 ? $"<br><span class=\"to\">read as</span> {E(x.Get("RULE AS READ"))}" : "")}</li>")) + "</ol></details>\n");
            return d.ToString();
        }
        // What the read-back added, with a button to strike each part. A strike is not a choice, so it is not a box to tick.
        int strikeId = 0;
        string AddedAsk(Answer ans, string who)
        {
            var (intro, parts) = AddedParts(Added(ans));
            if (parts.Count == 0) parts.Add(("all", intro));
            string Part((string Mark, string Text) x)
            {
                string sid = $"strike{++strikeId}";
                return $"<div class=\"part\"><input type=\"checkbox\" class=\"sr\" id=\"{sid}\" name=\"strike\" value=\"{E(x.Mark)}\">" +
                       $"<div class=\"ptext\">{(x.Mark == "all" ? "" : $"<b>{E(x.Mark)}</b> ")}{E(x.Text)}</div><label for=\"{sid}\" class=\"strikebtn\"></label></div>\n";
            }
            return $"<div class=\"ask added\"><p class=\"who\">{E(who)}</p>\n" +
                   (parts.Count > 0 && parts[0].Mark != "all" && intro.Length > 0 ? $"<p class=\"q\">{E(intro)}</p>\n" : "") +
                   string.Join("", parts.Select(Part)) + "</div>\n";
        }
        // What a model put to the person, with boxes to tick: its own lettered choices, or for an objection whether it is right.
        string AskHtml(Board.Asked ask)
        {
            var d = new StringBuilder($"<div class=\"ask{(ask.Objects ? " objects" : "")}\"><p class=\"who\">{E(ask.Model)} {(ask.Objects ? "objects" : "asks")}</p>\n");
            if (ask.Objects && ask.Reasons.Length > 0) d.Append($"<div class=\"reasons\">{Prose(ask.Reasons)}</div>\n");
            if (ask.Text.Length > 0) d.Append($"<p class=\"q\">{E(ask.Text)}</p>\n");
            if (!ask.Objects && ask.Reasons.Length > 0) d.Append($"<details><summary>Why it asks</summary><div class=\"reasons\">{Prose(ask.Reasons)}</div></details>\n");
            // An objection can be agreed with by a tick. A question has the choices its asker gave, or yes and no where it is that kind of question.
            var picks = ask.Objects ? new List<(string Value, string Shown)> { ("The objection is right.", "The objection is right"), ("My answer stands as I gave it.", "My answer stands as I gave it") } : new();
            picks.AddRange(ask.Choices.Select(c => ($"({c.Letter}) {c.Text}", $"<b>{E(c.Letter)}</b> {E(c.Text)}")));
            if (picks.Count == 0 && YesOrNo.IsMatch(ask.Text)) picks.AddRange(new[] { ("Yes.", "Yes"), ("No.", "No") });
            foreach (var (value, shown) in picks)
                d.Append($"<label class=\"choice\"><input type=\"checkbox\" name=\"pick-{E(ask.Model)}\" value=\"{E(value)}\"><span>{shown}</span></label>\n");
            return d.Append("</div>\n").ToString();
        }
        // What the models still doubt and the person is not asked.
        string DoubtsHtml(Point p, Answer ans) => Board.Doubts(p, ans) is { Count: > 0 } doubts
            ? "<div class=\"doubts\"><p class=\"who\">What the models still doubt. You are not asked, and it is built on as read</p><ul>" +
              string.Join("", doubts.Select(x => $"<li><span class=\"to\">{E(x.Model)}</span> {E(x.Text)}</li>")) + "</ul></div>\n"
            : "";
        string Again(Point p, string summary, string button) =>
            $"<details class=\"again\"><summary>{E(summary)}</summary>\n{AnswerForm(p, button, "Your answer, in full. It replaces the one you gave, and the history is kept.")}</details>\n";

        var point = here == null || here.Id[0] != 'P' ? null : points.First(p => p.Id == here.Id);
        if (here != null)
            sb.Append($"<h1><span class=\"id\">{here.Id}</span> {E(here.Title)}</h1>\n");
        if (point != null && (point.For != "owner" || seats.Count > 1 || a.PeopleFor("owner").Count > 1))
            sb.Append($"<p class=\"aside for\">For the <b>{E(SeatName(point.For))}</b>{(a.PeopleFor(point.For) is { Count: > 0 } them ? $", {E(string.Join(", ", them))}" : "")}{(SeatAsks(point.For) is { Length: > 0 } asksOf ? $": {asksOf}" : "")}</p>\n");

        int inView = sb.Length;
        // A thing to check, or one looked over, is drawn as what it is: a point decided for the owner, or a guess.
        switch (here?.Id[0] switch
        {
            'I' => "an issue", 'R' => "a request", 'F' => here.Group == "check" ? "guess" : "a guess decided",
            _ => here?.Group is "check" or "looked" ? "decided" : here?.Group,
        })
        {
            case "an issue": sb.Append(IssueBody(a, here!.Id, token)); break;
            case "a request": sb.Append(RequestBody(a, here!.Id, token)); break;
            case "a guess decided": sb.Append(GuessBody(a, here!.Id, token)); break;

            case null when hold != null:
                sb.Append("<h1>Nothing is needed from you right now</h1>\n<p class=\"stage\">The questions in the list are on hold. Some may be dropped or decided for you. " +
                          "This page moves on by itself when there is something for you.</p>\n");
                break;

            case null:
            {
                int working = N("working"), queued = N("queued");
                sb.Append(items.Any(i => i.Waits) ? "<h1>Pick a point from the list</h1>\n" : "<h1>Nothing is waiting on you</h1>\n");
                if (working + queued > 0)
                    sb.Append("<p class=\"stage\">" + (working > 0 ? $"{Count(working, "point")} {(working == 1 ? "is" : "are")} being worked on now. " : "") + (queued > 0 ? $"{Count(queued, "point")} {(queued == 1 ? "has" : "have")} not been started yet. " : "") +
                              (runs || r.Beside ? "This page shows each one when it is ready for you." : "Run <code>espalier run</code> to take them up.") + "</p>\n");
                else if (!items.Any(i => i.Waits)) sb.Append("<p class=\"stage\">Everything asked so far is settled.</p>\n");
                if (N("check") > 0) sb.Append($"<p><a href=\"/check\">{Count(N("check"), "thing")} decided without you</a> can be checked when you like. Nothing waits on {(N("check") == 1 ? "it" : "them")}.</p>\n");
                break;
            }

            case "question":
            {
                var p = point!;
                sb.Append(p.Oversaw
                    ? "<p class=\"stage\">This reads back what was done with your questions when they were looked over together. Say whether it is right.</p>\n"
                    : p.ReadsBack
                    ? "<p class=\"stage\">This reads back what you said about the whole application. Say whether it is right.</p>\n"
                    : "<p class=\"stage\">A question for you. Your answer is read back to you before it is settled.</p>\n");
                if (p.Touches.Count > 0)
                    sb.Append($"<p class=\"aside\">This arises between your answers to {string.Join(", ", p.Touches.Select(t => $"<a href=\"/{t}\">{t}</a>"))}. Those stay as they are until you answer this.</p>\n");
                if (p.Last is { InPlace: true } stood && p.PutToOwner.Length > 0)
                    sb.Append($"<div class=\"banner\"><p><b>Built on until you answer:</b> {E(p.RuleNow)}</p>" +
                              $"<p>The {stood.Role} answered “{E(stood.Get("AS TYPED"))}”. Why: {E(stood.Get("WHY"))} From: {E(stood.Get("FROM"))}. Sure: {E(stood.Get("SURE"))}.</p>" +
                              $"<p>It is put to you because {E(p.PutToOwner)}. Answer it below, or leave it as the {stood.Role} answered it.</p>" +
                              $"<form method=\"post\" action=\"/leave\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><button class=\"quiet\">Leave as is</button></form></div>\n");
                else if (p.Last is { Status: "sent back" } back)
                    sb.Append($"<div class=\"banner problem\"><p>You answered “{E(back.Get("AS TYPED"))}”. It was read as: {E(back.Get("RULE AS READ"))}</p><p>It was sent back and is not built on.</p></div>\n");
                sb.Append("<section class=\"focus\">\n" + AnswerForm(p, "Record answer", p.Oversaw
                    ? "What is wrong, in your own words. The questions are looked over again with it in hand."
                    : p.ReadsBack
                    ? "What is wrong, in your own words. It is taken as said about the whole application, and read back again."
                    : "In your own words. Optional if you ticked a choice. “Unsure” leaves it as proposed.") + "</section>\n");
                break;
            }

            case "asked":
            {
                var p = point!;
                var ans = p.Last!;
                var asks = Board.Asks(p, ans);
                bool objected = asks.Any(x => x.Objects);
                var toCome = ans.Status == "new" ? Design.Pushers(a, ans).Where(m => !ans.PushedBy(m.Name)).Select(m => m.Name).ToList() : new List<string>();
                string things = asks.Count == 1 ? "one thing" : $"{asks.Count} things", was = asks.Count == 1 ? "was" : "were";
                sb.Append("<p class=\"stage\">" + (objected ? "Your answer was read back, and a model objected. It is not built on until you reply."
                    : ans.Status == "sent back" ? $"Your answer was read back and then sent back, with {things} asked about it. It is not built on until you reply."
                    : ans.Status == "new" ? $"Your answer has been read back, and so far {things} {was} asked about it."
                    : $"Your answer was read back and is being built on. {char.ToUpperInvariant(things[0])}{things[1..]} {was} asked about it.")
                    + " You are asked once: after your reply it is read back a last time, and then it stands.</p>\n");
                sb.Append("<div class=\"two\">\n<section class=\"focus\">\n<h2>Asked about your answer</h2>\n");
                sb.Append($"<form method=\"post\" action=\"/reply\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><input type=\"hidden\" name=\"n\" value=\"{ans.N}\">\n");
                foreach (var ask in asks) sb.Append(AskHtml(ask));
                if (Added(ans).Length > 0) sb.Append(AddedAsk(ans, "The read-back added this. You did not say it"));
                sb.Append("<div class=\"ask more\"><p class=\"who\">In your own words</p>\n" + Box("more", "Optional if you ticked or struck something.", 3) + "</div>\n");
                sb.Append("<button>Send</button>\n</form>\n");
                if (ans.Status == "read back")
                    sb.Append($"<form method=\"post\" action=\"/confirm\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><button class=\"quiet\">Nothing to add: it is right as read</button></form>\n");
                if (toCome.Count > 0) sb.Append($"<p class=\"hint\">Still reading it: {E(string.Join(", ", toCome))}. You can reply now, or wait for what {(toCome.Count == 1 ? "it asks" : "they ask")}.</p>\n");
                sb.Append(Again(p, "Give a different answer instead", "Record a new answer"));
                sb.Append("</section>\n<aside class=\"prior\">\n<h2>Your answer, as it was read</h2>\n" + Given(ans, false));
                sb.Append("<p class=\"meanwhile\">" + (ans.Status == "read back" ? "It is being built on now, and stays so while you reply."
                    : $"It is not built on yet.{(p.RuleNow.Length > 0 ? " <b>Built on meanwhile:</b> " + E(p.RuleNow) : "")}") + "</p>\n");
                sb.Append(DoubtsHtml(p, ans) + Before(p, ans, false) + "</aside>\n</div>\n");
                break;
            }

            case "confirm":
            {
                var p = point!;
                var ans = p.Last!;
                bool doubted = Board.Doubts(p, ans).Count > 0;
                sb.Append($"<p class=\"stage\">Your answer was read back and is being built on. {(ans.Replied ? "You have replied to what was asked, so nothing more is asked of you." : "Nothing was asked about it.")}" +
                          $"{(doubted ? " What the models still doubt is listed below." : "")} Confirm it, or correct it.</p>\n");
                sb.Append("<div class=\"two\">\n<section class=\"focus\">\n<h2>Your answer, as it was read</h2>\n" + Given(ans, true) + DoubtsHtml(p, ans));
                sb.Append($"<form method=\"post\" action=\"/confirm\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><button>This is right</button></form>\n");
                sb.Append($"<details class=\"again\"><summary>Correct it</summary>\n<form method=\"post\" action=\"/reply\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><input type=\"hidden\" name=\"n\" value=\"{ans.N}\">\n");
                if (Added(ans).Length > 0) sb.Append(AddedAsk(ans, "What the read-back added"));
                sb.Append("<div class=\"ask more\"><p class=\"who\">What is wrong, or missing</p>\n" + Box("more", "Your answer is kept, with this under it, and read back again.", 3) + "</div>\n<button>Send</button>\n</form>\n</details>\n");
                sb.Append(Again(p, "Give a different answer instead", "Record a new answer"));
                sb.Append("</section>\n<aside class=\"prior\">\n<h2>Before this</h2>\n" + Before(p, ans, true) + "</aside>\n</div>\n");
                break;
            }

            case "decided":
            {
                var p = point!;
                string why = T.Get(p.L, "DECIDED") ?? "";
                var stood = p.Last is { InPlace: true } s0 ? s0 : null;
                if (stood != null) why = $"{stood.Get("WHY")} From: {stood.Get("FROM")}. Sure: {stood.Get("SURE")}.".Trim();
                sb.Append($"<p class=\"stage\">{(stood != null ? (stood.ByDesigner ? "Answered by the designer, in your place" : "Answered by the stand-in, as you would") : why.Length > 0 ? "Decided when the questions were looked over together" : "A detail")}. It was decided for you and not asked, and it is built on as below. Leave it as it is, or overturn it if it is wrong.</p>\n<section class=\"focus\">\n");
                sb.Append($"<dl><dt>Built on</dt><dd class=\"rule\">{E(p.RuleNow)}</dd>{(why.Length > 0 ? $"<dt>Why</dt><dd>{E(why)}</dd>" : "")}</dl>\n");
                sb.Append(here!.Group == "looked"
                    ? "<p class=\"aside\">You looked it over and left it as it is. It is put on the list to check again if its rule changes.</p>\n"
                    : $"<form method=\"post\" action=\"/leave\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><button>Leave as is</button></form>\n");
                if (p.Last is { ByPerson: true } said0) sb.Append("<details><summary>What you had answered</summary>" + Given(said0, true) + "</details>\n");
                if (p.Touches.Count > 0) sb.Append($"<p class=\"aside\">It arose between your answers to {string.Join(", ", p.Touches.Select(t => $"<a href=\"/{t}\">{t}</a>"))}.</p>\n");
                sb.Append(Again(p, "The question and its choices: overturn it with your own answer", "Record answer").Replace("<details class=\"again\">", "<details class=\"again\" id=\"overturn\">") +
                          "<script>if (location.hash === '#overturn') document.getElementById('overturn').open = true;</script>\n</section>\n");
                break;
            }

            case "aside":
            case "dropped":
            {
                var p = point!;
                sb.Append(p.Aside
                    ? "<p class=\"stage\">Set aside when you changed course. It was answered or asked about the application as it was before, and what you now want does not rest on it. " +
                      "It is kept, it is not a rule, and nothing is built on it. If it still holds, bring it back.</p>\n<section class=\"focus\">\n"
                    : $"<p class=\"stage\">Dropped: {E(T.Get(p.L, "DROPPED"))}. It is not asked, and nothing is built on it.</p>\n<section class=\"focus\">\n");
                sb.Append($"<form method=\"post\" action=\"/restore\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{p.Id}\"><button class=\"quiet\">Bring it back</button></form>\n");
                if (p.Aside && p.Answers.LastOrDefault(x => !x.ByMethod) is { } had) sb.Append(Given(had, false));
                else if (p.RuleNow.Length > 0) sb.Append($"<dl><dt>The rule it had</dt><dd>{E(p.RuleNow)}</dd></dl>\n");
                sb.Append($"<details><summary>The question, as it was asked</summary><div class=\"question\">\n{QuestionHtml(Board.Question(p), false)}</div></details>\n</section>\n");
                break;
            }

            case "working":
            case "queued":
            {
                var p = point!;
                bool now = here!.Group == "working";
                if (p.Last is { Status: "new" } ans)
                {
                    var toCome = Design.Pushers(a, ans).Where(m => !ans.PushedBy(m.Name)).Select(m => m.Name).ToList();
                    sb.Append($"<p class=\"stage\">Your answer is {(now ? "being" : "to be")} read back.{(now ? "" : " That has not started yet.")} Nothing is needed from you yet.</p>\n<section class=\"focus\">\n" + Given(ans, true));
                    if (ans.Get("RULE AS READ").Length > 0 && toCome.Count > 0) sb.Append($"<p class=\"hint\">Still reading it: {E(string.Join(", ", toCome))}.</p>\n");
                    sb.Append(Before(p, ans, true) + Again(p, "Give a different answer instead", "Record a new answer") + "</section>\n");
                }
                else
                {
                    sb.Append(Design.Answers(a, p) ? $"<p class=\"stage\">A question about how it looks. A model in the designer seat {(now ? "is answering" : "answers")} it in your place. Nothing is needed from you.</p>\n"
                        : $"<p class=\"stage\">{(p.Route == "settle" ? $"Two models agree on this, and a third {(now ? "is checking" : "is to check it")}. It comes to you only if they differ." : $"A brief is {(now ? "being" : "to be")} written for this.{(now ? "" : " That has not started yet.")} It comes to you when there is a question to put.")}</p>\n");
                    if (p.RuleNow.Length > 0) sb.Append($"<p class=\"meanwhile\"><b>Built on meanwhile:</b> {E(p.RuleNow)}</p>\n");
                }
                break;
            }

            case "settled":
            {
                var p = point!;
                var ans = p.Answers.LastOrDefault(x => x.Status == "current");
                string by = ans == null ? "" : ans.ByMethod ? $" without you, by {ans.By}" : ans.Deferred ? $" as proposed, because {ans.By} left the choice open"
                    : ans.InPlace ? $" by the {ans.By}{(ans.Get("CONFIRMED") is { Length: > 0 } leftBy ? $", and left as it was by {(leftBy.Contains(' ') ? leftBy[..leftBy.LastIndexOf(' ')] : leftBy)}" : "")}" : $" by {ans.By}";
                sb.Append($"<p class=\"stage\">Settled{E(by)}. Nothing is final: you can overturn it.</p>\n<section class=\"focus\">\n");
                // The rule is shown by itself unless it is, word for word, how the person's answer was read.
                if (ans is not { ByMethod: false } || ans.Get("RULE AS READ") != p.RuleNow) sb.Append($"<dl><dt>The rule</dt><dd class=\"rule\">{E(p.RuleNow)}</dd></dl>\n");
                if (ans is { ByMethod: false }) sb.Append(Given(ans, true));
                if (ans != null) sb.Append(Before(p, ans, false));
                sb.Append(Again(p, "Overturn it with a different answer", "Overturn with this answer") + "</section>\n");
                break;
            }

            case "guess":
            {
                var f = held.First(x => x.Id == here!.Id);
                sb.Append($"<p class=\"stage\">A guess made while building, by {E(T.Get(f.L, "BY"))}. It is built on until you decide.</p>\n<section class=\"focus\">\n");
                sb.Append($"<form method=\"post\" action=\"/flag\">{hidden}<input type=\"hidden\" name=\"id\" value=\"{f.Id}\"><button name=\"decided\" value=\"confirmed\">The guess is right</button> " +
                          "<button name=\"decided\" value=\"overturned\" class=\"quiet\">It is wrong: build that piece again</button></form>\n</section>\n");
                break;
            }
        }

        // A question that is on hold is folded away, so that the page does not ask for an answer it may not need.
        if (here != null && onHold.Contains(here.Id))
        {
            string shown = sb.ToString(inView, sb.Length - inView);
            sb.Length = inView;
            sb.Append((point is { ReadsBack: true }
                        ? "<div class=\"banner onholdnote\"><p><b>On hold.</b> You have said more since this was written. It is being written again to take that in, and comes back as the first question. " +
                          "It does not need an answer now.</p></div>\n"
                        : "<div class=\"banner onholdnote\"><p><b>On hold.</b> This question may be dropped or decided for you while the questions are rethought, so it does not need an answer now. " +
                          "If you answer it anyway, your answer is kept with it.</p></div>\n") +
                      $"<details class=\"onhold\"><summary>Show it anyway</summary>\n{shown}</details>\n");
        }

        sb.Append($"<footer><p>Nothing you answer is final: you can answer any point again. {(requests.Count > 0 ? Count(requests.Count, "request") + " to the platform's maintainer " + (requests.Count == 1 ? "is" : "are") + " open. " : "")}The whole picture is in <code>{E(a.Rel("board.md"))}</code>.</p></footer>\n");
        sb.Append("</main>\n</div>\n" + NewsList(a, items.Where(i => i.Waits && !onHold.Contains(i.Id) && Theirs(a, i.For)), r) + "<script id=\"run\">" + Script + "</script></body></html>\n");
        return sb.ToString();
    }

    /// <summary>
    /// What the read-back added, taken apart where it numbers its parts "(1) ... (2) ...", so that each
    /// can be struck by itself. Intro is what stands before the first number, or all of it when nothing is numbered.
    /// </summary>
    static (string Intro, List<(string Mark, string Text)> Parts) AddedParts(string added)
    {
        var marks = Regex.Matches(added, @"(?<![\w(])\((\d+)\)\s+");
        if (marks.Count < 2 || marks.Select((m, i) => m.Groups[1].Value != (i + 1).ToString()).Any(x => x)) return (added, new());
        var parts = marks.Select((m, i) => ($"({i + 1})", added[(m.Index + m.Length)..(i + 1 < marks.Count ? marks[i + 1].Index : added.Length)].Trim())).ToList();
        return (added[..marks[0].Index].Trim(), parts);
    }

    /// <summary>What the read-back added to an answer, or nothing.</summary>
    static string Added(Answer ans) => ans.Get("ADDED") is { Length: > 0 } added && added.Trim().ToUpperInvariant() != "NONE" ? added : "";

    const string Css = """
        :root { --ink:#1c1d1f; --soft:#5d6168; --line:#d9dce1; --card:#fff; --page:#f5f6f8; --accent:#1f5fbf; --warn:#8a4b00; --warnbg:#fff4e0; --note:#eef3fb; --ok:#1d6b3a; --okbg:#e6f4ea; }
        @media (prefers-color-scheme: dark) { :root { --ink:#e7e8ea; --soft:#a3a8b0; --line:#3a3d43; --card:#1f2125; --page:#141518; --accent:#8ab4ff; --warn:#ffcf8a; --warnbg:#3a2c14; --note:#1c2636; --ok:#9bd8ae; --okbg:#16301f; } }
        * { box-sizing: border-box; }
        body { margin:0; background:var(--page); color:var(--ink); font:16px/1.5 system-ui, "Segoe UI", sans-serif; }
        a { color:var(--accent); }
        .top { display:flex; flex-wrap:wrap; gap:.4rem 1.25rem; align-items:baseline; padding:.7rem 1.25rem; border-bottom:1px solid var(--line); background:var(--card); }
        .top .app { font-weight:700; font-size:1.1rem; color:var(--ink); text-decoration:none; } .top .counts { color:var(--soft); font-size:.92rem; }
        .work { display:flex; gap:.5rem; align-items:center; margin:0 0 0 auto; max-width:none; font-size:.95rem; } .work button { margin:0; padding:.3rem .9rem; font-size:.95rem; }
        .work i { flex:none; width:.7rem; height:.7rem; border-radius:50%; border:2px solid var(--soft); } .work.on i { background:#2e8b57; border-color:#2e8b57; } .work.waits i, .work.turning i, .work.paused i { background:#d98a00; border-color:#d98a00; } .work.on span { font-weight:600; }
        .work.stuck i { background:#c0392b; border-color:#c0392b; } .work.stuck span { font-weight:600; } .banner ul { margin:.2rem 0; padding-left:1.2rem; } .banner form { margin:.4rem 0 .2rem; } .banner form button { margin:0; }
        .begin { position:relative; } .begin > summary { list-style:none; cursor:pointer; background:var(--accent); color:#fff; border-radius:8px; padding:.3rem .9rem; } .begin > summary::-webkit-details-marker { display:none; }
        .begin.quiet > summary { background:transparent; color:var(--accent); border:1px solid var(--line); }
        .begin > form { position:absolute; right:0; top:calc(100% + .5rem); z-index:5; width:min(32rem, 88vw); box-sizing:border-box; background:var(--card); border:1px solid var(--line); border-radius:10px; padding:1rem; box-shadow:0 8px 24px rgba(0,0,0,.18); }
        fieldset { border:0; margin:0 0 .8rem; padding:0; } legend { font-weight:600; padding:0; margin:0 0 .3rem; } fieldset label { display:flex; gap:.5rem; align-items:baseline; margin:.35rem 0; cursor:pointer; } fieldset input[type=time], fieldset input[type=datetime-local] { font:inherit; color:inherit; background:var(--page); border:1px solid var(--line); border-radius:8px; padding:.1rem .4rem; }
        .banner { margin:.75rem 1.25rem 0; padding:.6rem .8rem; border-radius:8px; background:var(--warnbg); color:var(--warn); } .banner p { margin:.2rem 0; }
        .hold { display:flex; gap:1rem; align-items:flex-start; margin:.9rem 1.25rem 0; padding:1rem 1.2rem; border-radius:10px; background:var(--note); border:2px solid var(--accent); }
        .hold p { margin:.2rem 0; max-width:64rem; } .hold .lead { font-size:1.15rem; font-weight:700; margin-top:0; } .hold .status { color:var(--soft); }
        .spin { flex:none; width:1.5rem; height:1.5rem; margin-top:.15rem; border:3px solid var(--line); border-top-color:var(--accent); border-radius:50%; animation:spin 1s linear infinite; }
        @keyframes spin { to { transform:rotate(360deg); } } @media (prefers-reduced-motion: reduce) { .spin { animation:none; border-style:dotted; } }
        .working { display:flex; gap:.6rem; align-items:center; padding:.45rem 1.25rem; border-bottom:1px solid var(--line); background:var(--note); font-size:.92rem; }
        .working .spin { width:.9rem; height:.9rem; margin:0; border-width:2px; }
        nav.held li.onhold a { opacity:.5; } nav .holdnote { margin:0 0 .7rem; padding:.45rem .55rem; border-radius:8px; background:var(--note); font-size:.85rem; }
        .banner.onholdnote { background:var(--note); color:var(--ink); max-width:60rem; } details.onhold > summary { cursor:pointer; color:var(--accent); margin:.25rem 0 1rem; }
        .banner.done { background:var(--okbg); color:var(--ok); } main .banner { margin:.5rem 0 1rem; } pre { white-space:pre-wrap; margin:.3rem 0; font:.9rem ui-monospace, Consolas, monospace; }
        .shell { display:grid; grid-template-columns:19rem minmax(0, 1fr); align-items:start; }
        nav { padding:1rem .75rem 3rem 1.25rem; border-right:1px solid var(--line); min-height:calc(100vh - 3.2rem); } #points { position:sticky; top:0; max-height:100vh; overflow-y:auto; }
        nav h3 { font-size:.86rem; font-weight:600; color:var(--ink); margin:.7rem 0 .2rem; } #seats { display:flex; flex-wrap:wrap; gap:.3rem; margin:0 0 .9rem; }
        #seats button { margin:0; padding:.15rem .6rem; font-size:.84rem; border-radius:999px; background:transparent; color:var(--accent); border:1px solid var(--line); } #seats button[aria-pressed=true] { background:var(--accent); color:var(--card); border-color:var(--accent); }
        [hidden] { display:none !important; } #news { position:fixed; right:1rem; bottom:1rem; z-index:9; width:min(26rem, calc(100vw - 2rem)); display:flex; flex-direction:column; gap:.45rem; align-items:flex-start; padding:.9rem 1.1rem; border-radius:10px; background:var(--card); border:2px solid var(--accent); box-shadow:0 6px 24px rgba(0,0,0,.25); }
        #news p { margin:0; } #news a { overflow-wrap:anywhere; } #news button { font-size:.86rem; padding:.2rem .7rem; }
        nav h2, nav summary { font-size:.8rem; font-weight:700; letter-spacing:.04em; text-transform:uppercase; color:var(--soft); margin:1.1rem 0 .35rem; } nav h2:first-child { margin-top:0; } nav summary { cursor:pointer; }
        nav .n, .card h3 .n { font-size:.8rem; font-weight:600; border:1px solid var(--line); border-radius:999px; padding:0 .4rem; margin-left:.2rem; }
        nav ul { list-style:none; margin:0; padding:0; } nav li a { display:block; padding:.4rem .5rem; border-radius:8px; color:var(--ink); text-decoration:none; font-size:.9rem; line-height:1.35; }
        nav li a:hover { background:var(--note); } nav li a.cur { background:var(--card); box-shadow:inset 3px 0 0 var(--accent), 0 0 0 1px var(--line); }
        nav .t { display:-webkit-box; -webkit-line-clamp:2; -webkit-box-orient:vertical; overflow:hidden; } nav li i { display:block; color:var(--soft); font-size:.82rem; }
        nav .id { display:inline-block; margin-bottom:.15rem; }
        main { padding:1.25rem 1.75rem 4rem; max-width:88rem; }
        h1 { font-size:1.3rem; line-height:1.35; margin:0 0 .5rem; max-width:60rem; } main h2 { font-size:1rem; margin:0 0 .75rem; }
        .stage { color:var(--soft); margin:0 0 1.1rem; max-width:60rem; } .aside, .writer, .hint, footer { color:var(--soft); font-size:.92rem; } .aside, .writer { margin:.25rem 0 .5rem; } .hint { margin:.5rem 0; }
        .two { display:grid; grid-template-columns:minmax(0, 1.15fr) minmax(0, 1fr); gap:1.25rem; align-items:start; } main > .focus { max-width:52rem; }
        .focus, .prior { border:1px solid var(--line); border-radius:10px; padding:1rem 1.1rem; } .focus { background:var(--card); } .prior { font-size:.94rem; }
        .id { font:600 .8rem ui-monospace, Consolas, monospace; color:var(--soft); border:1px solid var(--line); border-radius:5px; padding:.05rem .35rem; margin-right:.35rem; vertical-align:.1em; }
        .ask { border-left:3px solid var(--accent); padding:.1rem 0 .1rem .85rem; margin:0 0 1.1rem; } .ask.objects { border-left-color:var(--warn); } .ask.added, .ask.more { border-left-color:var(--line); }
        .who { font-size:.8rem; font-weight:700; letter-spacing:.03em; text-transform:uppercase; color:var(--soft); margin:0 0 .2rem; } .ask.objects .who { color:var(--warn); }
        .q { font-size:1.05rem; margin:.1rem 0 .3rem; } .ask.added .q { font-size:1rem; } .reasons p { margin:.3rem 0; } .ask details { margin:.1rem 0 .3rem; font-size:.92rem; }
        .question p { margin:.5rem 0; }
        .choice { display:flex; gap:.6rem; align-items:flex-start; padding:.5rem .6rem; margin:.3rem 0; border:1px solid var(--line); border-radius:8px; cursor:pointer; }
        .parts { list-style:none; padding:0; } .parts li { margin:.35rem 0; } .listed { margin:.3rem 0 .3rem 1rem !important; }
        .part { display:flex; gap:.75rem; align-items:flex-start; padding:.45rem 0; border-top:1px solid var(--line); } .part:first-of-type { border-top:0; } .ptext { flex:1; }
        .sr { position:absolute; opacity:0; width:1px; height:1px; } .part input:checked ~ .ptext { text-decoration:line-through; color:var(--soft); }
        .strikebtn { flex:none; cursor:pointer; font-size:.86rem; font-weight:600; color:var(--warn); border:1px solid var(--warn); border-radius:999px; padding:.1rem .65rem; user-select:none; }
        .strikebtn::before { content:"Strike"; } .part input:checked ~ .strikebtn { background:var(--warn); color:var(--card); } .part input:checked ~ .strikebtn::before { content:"Struck. Undo"; }
        .part input:focus-visible ~ .strikebtn { outline:2px solid var(--accent); outline-offset:2px; }
        .doubts { border-left:3px solid var(--line); padding:.1rem 0 .1rem .85rem; margin:.8rem 0; font-size:.94rem; }
        .bar { display:flex; flex-wrap:wrap; gap:.2rem 1.5rem; align-items:flex-start; padding:.45rem 1.25rem; border-bottom:1px solid var(--line); background:var(--card); }
        .bar > form button { margin:0; font-size:.92rem; padding:.2rem .7rem; } .bar .hint { margin:.15rem 0; }
        .whole { margin:0; flex:1; min-width:16rem; } .whole summary { cursor:pointer; color:var(--accent); font-size:.92rem; padding:.2rem 0; }
        .whole form { max-width:52rem; padding:.3rem 0 .6rem; }
        label.choice:hover { border-color:var(--accent); } .choice input { margin-top:.3rem; width:1.05rem; height:1.05rem; flex:none; } .choice b { margin-right:.25rem; } .choice.shown { cursor:default; }
        .meanwhile { font-size:.94rem; color:var(--soft); margin:.6rem 0; }
        textarea, input.wide { width:100%; margin:.3rem 0; padding:.55rem .65rem; font:inherit; color:inherit; background:var(--page); border:1px solid var(--line); border-radius:8px; resize:vertical; }
        textarea:focus, input.wide:focus { outline:2px solid var(--accent); outline-offset:-1px; }
        button { font:inherit; font-weight:600; color:#fff; background:var(--accent); border:0; border-radius:8px; padding:.5rem .9rem; cursor:pointer; margin-top:.3rem; }
        @media (prefers-color-scheme: dark) { button { color:#10141c; } }
        button.quiet { background:transparent; color:var(--accent); border:1px solid var(--line); } form + form { margin-top:.4rem; }
        dl { margin:0 0 .5rem; } dt { font-weight:600; font-size:.86rem; color:var(--soft); margin-top:.6rem; } dt:first-child { margin-top:0; } dd { margin:0; } dd.rule { font-weight:600; }
        ul { margin:.4rem 0; padding-left:1.2rem; } .replies { list-style:none; padding:0; } .replies li { margin:.45rem 0; } .replies .to { display:block; } .earlier li { margin:.4rem 0; }
        .to { color:var(--soft); font-size:.86rem; }
        main details { margin:.7rem 0 0; } main summary { cursor:pointer; color:var(--accent); } details.again { border-top:1px solid var(--line); padding-top:.7rem; margin-top:1rem; } #new-build { margin-bottom:1rem; }
        code { font:.9em ui-monospace, Consolas, monospace; } footer { margin-top:2.5rem; }
        @media (max-width: 1150px) { .two { grid-template-columns:minmax(0, 1fr); } }
        @media (max-width: 800px) { .shell { grid-template-columns:minmax(0, 1fr); } nav { order:2; border-right:0; border-top:1px solid var(--line); min-height:0; padding:1rem 1.25rem 3rem; } #points { position:static; max-height:none; } main { padding:1rem 1rem 2rem; } }
        """;
}
