using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>People who are not at this computer: their links, what each may do, and the page's second address.</summary>
static partial class SelfCheck
{
    static async Task Elsewhere(string tmp, string espalier, Action<bool, string> Check)
    {
        string home = Path.Combine(tmp, "elsewhere"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file.Replace('/', Path.DirectorySeparatorChar)), lines);
        App D() => new(espalier, home);
        W("app.md", "APP: lantern", "PACK: ../pack", "CODE: code");
        W("description.md", "A tool that draws a maze.");
        W("roles.md", "owner: Tester", "tech-lead: Maria", "platform-maintainer: Tester", "framer: s-opus", "answer-writer: s-small", "hold: cataloger");
        foreach (var (id, whose) in new[] { ("P0001", "owner"), ("P0002", "tech-lead"), ("P0003", "tech-lead"), ("P0004", "owner") })
            W($"points/{id}/point.md", $"POINT: {id}", "RAISED BY: framer on app", $"ABOUT: Question {id}?", $"FOR: {whose}", "INTERRUPT: no", "PROPOSED: As proposed.", "LEVEL: shape", "ROUTE: ask",
                "RULE NOW: As proposed.", "STATE: open", "", $"Question {id}?", "(a) As proposed.", "(b) Otherwise.");
        string Sent(params (string Name, string Value)[] f) => string.Join("&", f.Select(x => $"{Uri.EscapeDataString(x.Name)}={Uri.EscapeDataString(x.Value)}"));
        string Refused(Action does) { try { does(); return ""; } catch (EspalierError e) { return e.Message; } }
        var a = D();
        var runs = new PageRuns { Roles = false, Port = 8712, Door = 9712 };

        // 65. A link for each person, kept on this computer and outside the application.
        var first = People.Let(a, "maria");
        var second = People.Let(a, "Maria");
        var guest = People.Let(a, "Ben");
        string file = People.FileOf(a);
        bool kept = file.StartsWith(Path.Combine(tmp, "this-computer", "people")) && T.ReadText(file).Contains(second.Key) && !Directory.GetFiles(home, "*", SearchOption.AllDirectories).Any(f => T.ReadText(f).Contains(second.Key));
        bool one = first.Name == "Maria" && Regex.IsMatch(first.Key, "^[0-9a-f]{32}$") && first.Key != second.Key && People.ByKey(a, first.Key) == null && People.ByKey(a, second.Key)?.Name == "Maria"
                   && People.ByKey(a, "nobody") == null && People.All(a).Count == 2;
        string model = Refused(() => People.Let(a, "s-opus")), seat = Refused(() => People.Let(a, "framer")), marked = Refused(() => People.Let(a, "A | B")), nobody = Refused(() => People.Let(a, " "));
        bool back = People.TakeBack(a, "ben") && People.ByKey(a, guest.Key) == null && !People.TakeBack(a, "Ben");
        guest = People.Let(a, "Ben");
        Check(kept && one && back && model.Contains("name of a model or of a seat") && seat.Contains("name of a model or of a seat") && marked.Contains("up to 40 letters") && nobody.Contains("Say who"),
            "a link is made for each person and kept on this computer, outside the application; a new one takes the place of the old, one taken back lets nobody in, and a name that is a model's or a seat's is no person's");

        // 66. What each may do follows from the seat they hold, both in what is taken from them and in what they are shown.
        Visitor maria = new("Maria", "tm"), ben = new("Ben", "tb"), tester = new("Tester", "tt");
        (string Status, string Type, string Content, string? Location) As(Visitor? v, string method, string at, string body = "") => Ask.Respond(D(), method, at, body, v?.Token ?? "tok", runs, v);
        string hers = As(maria, "GET", "/P0002").Content, notHers = As(maria, "GET", "/P0001").Content, here = As(null, "GET", "/P0001").Content, his = As(ben, "GET", "/P0002").Content;
        bool shown = hers.Contains("<form method=\"post\" action=\"/answer\">") && hers.Contains("data-token=\"tm\"") && hers.Contains("Maria · tech lead") && !hers.Contains("other applications") && !hers.Contains("href=\"/people\"")
                     && !notHers.Contains("action=\"/answer\"") && notHers.Contains("<fieldset disabled") && notHers.Contains("You are here as <b>Maria</b>, the tech lead") && notHers.Contains("Question P0001?")
                     && here.Contains("<form method=\"post\" action=\"/answer\">") && !here.Contains("<fieldset disabled") && here.Contains("href=\"/people\"") && here.Contains("other applications") && here.Contains("data-token=\"tok\"")
                     && his.Contains("Ben · no seat") && !his.Contains("action=\"/answer\"") && his.Contains("hold no seat");
        bool counted = hers.Contains("data-waits=\"2\"") && here.Contains("data-waits=\"4\"") && his.Contains("data-waits=\"0\"")
                       && As(maria, "GET", "/").Location == "/P0002" && As(null, "GET", "/").Location == "/P0001" && As(ben, "GET", "/").Status == "200 OK";
        var took = As(maria, "POST", "/answer", Sent(("token", "tm"), ("id", "P0002"), ("text", "Two bricks.")));
        var notTaken = As(maria, "POST", "/answer", Sent(("token", "tm"), ("id", "P0001"), ("text", "Mine too.")));
        var stale = As(maria, "POST", "/answer", Sent(("token", "tok"), ("id", "P0003"), ("text", "With the page's own mark.")));
        var owners = As(tester, "POST", "/answer", Sent(("token", "tt"), ("id", "P0004"), ("text", "One brick.")));
        bool answered = took.Status == "303 See Other" && took.Location == "/P0003?done=P0002.answered" && new Point(a, "P0002").Last?.By == "Maria" && notTaken.Status == "403 Forbidden" && notTaken.Content.Contains("not yours to do from here")
                        && new Point(a, "P0001").Last == null && stale.Content.Contains("out of date") && new Point(a, "P0003").Last == null && owners.Status == "303 See Other" && new Point(a, "P0004").Last?.By == "Tester";
        int issues = a.Issues().Count;
        var reported = As(ben, "POST", "/report", Sent(("token", "tb"), ("piece", ""), ("words", "The walls are too thin to see."), ("weight", "blocking")));
        var found = a.Issues().LastOrDefault();
        bool said = reported.Status == "303 See Other" && a.Issues().Count == issues + 1 && found != null && (T.Get(found.L, "FOUND BY") ?? "").StartsWith("guest (Ben,") && T.Get(found.L, Issue.OwnerWeighs) == null
                    && found.Reported && !found.ByOwner && !found.Open && As(ben, "GET", "/pieces/").Status == "200 OK";
        string[] never = { "/commands", "/roles", "/people", "/setup", "/open", "/computer", "/nothing" };
        var site = new Site(espalier) { App = D() };
        bool computerOnly = never.All(at => As(tester, "POST", at, Sent(("token", "tt"))).Status == "403 Forbidden") && As(tester, "GET", "/people").Status == "403 Forbidden"
                            && new[] { "/computer", "/applications", "/setup" }.All(at => Ask.Respond(site, "GET", at, "", "tt", runs, tester).Status == "403 Forbidden")
                            && new[] { "/say", "/oversee", "/accept", "/choose", "/again", "/flag", "/issue", "/work", "/single", "/build", "/verdict", "/rubric", "/request", "/told", "/offer" }
                                .All(at => As(maria, "POST", at, Sent(("token", "tm"))).Status == "403 Forbidden" && As(ben, "POST", at, Sent(("token", "tb"))).Status == "403 Forbidden");
        Check(shown && counted && answered && said && computerOnly,
            "someone elsewhere answers the questions of the seat they hold, under their own name, and is told of those alone; what is another's is shown greyed and is not taken from them; anyone let in reports an issue, " +
            "under their own name and not as the owner's; and what types commands into this computer, or says who is let in, is taken from nobody elsewhere, not even an owner");

        // 67. The second address, over real connections: nobody without a link, and nothing passed on at the page's own.
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        async Task<(int Status, string Body, string Cookie, string Headers)> Go(string at, string? cookie = null, (string Name, string Value)[]? form = null, (string Name, string Value)? with = null, bool inPieces = false)
        {
            using var ask = new HttpRequestMessage(form == null ? HttpMethod.Get : HttpMethod.Post, at);
            if (cookie != null) ask.Headers.TryAddWithoutValidation("Cookie", cookie);
            if (with is { } h) ask.Headers.TryAddWithoutValidation(h.Name, h.Value);
            if (form != null) ask.Content = new FormUrlEncodedContent(form.Select(f => new KeyValuePair<string, string>(f.Name, f.Value)));
            // As a program that passes a form on may send it: in pieces, with no length said beforehand.
            if (form != null && inPieces)
            {
                ask.Content = new StreamContent(new MemoryStream(await ask.Content!.ReadAsByteArrayAsync())) { Headers = { ContentType = new("application/x-www-form-urlencoded") } };
                ask.Headers.TransferEncodingChunked = true;
            }
            using var got = await http.SendAsync(ask);
            return ((int)got.StatusCode, await got.Content.ReadAsStringAsync(), got.Headers.TryGetValues("Set-Cookie", out var c) ? string.Join("\n", c) : "", got.Headers.ToString() + got.Headers.Location);
        }
        using var close = new CancellationTokenSource();
        string? url = null;
        var page = Ask.Run(site, false, null, 0, false, close.Token, u => url = u.Replace("localhost", "127.0.0.1"), TextWriter.Null);
        for (int i = 0; i < 400 && (url == null || site.Door == 0); i++) await Task.Delay(25);
        string door = $"http://127.0.0.1:{site.Door}/";
        var none = await Go(door);
        var wrong = await Go(door + "in/" + new string('0', 32));
        var came = await Go(door + "in/" + second.Key, with: ("X-Forwarded-Proto", "https"));
        var plainly = await Go(door + "in/" + second.Key);
        string cookie = came.Cookie.Split(';')[0];
        var mine = await Go(door + "P0003", cookie);
        string token = Regex.Match(mine.Body, "data-token=\"([0-9a-f]+)\"").Groups[1].Value;
        var local = await Go(url + "P0001");
        string own = Regex.Match(local.Body, "data-token=\"([0-9a-f]+)\"").Groups[1].Value;
        bool letIn = none.Status == 403 && !none.Body.Contains("lantern") && none.Body.Contains("for the people its owner let in") && wrong.Status == 403 && wrong.Body.Contains("lets no one in") && wrong.Cookie.Length == 0
                     && came.Status == 303 && cookie == $"espalier{site.Door}={second.Key}" && came.Cookie.Contains("HttpOnly") && came.Cookie.Contains("SameSite=Lax") && came.Cookie.Contains("Secure") && !plainly.Cookie.Contains("Secure")
                     && People.ByKey(a, second.Key)?.Came.Length > 0 && mine.Status == 200 && mine.Body.Contains("Maria · tech lead") && mine.Headers.Contains("no-referrer") && mine.Headers.Contains("noindex")
                     && token.Length == 32 && own.Length == 32 && token != own && local.Status == 200 && !local.Body.Contains("<fieldset disabled") && !local.Headers.Contains("no-referrer");
        var crossed = await Go(door + "answer", cookie, new[] { ("token", own), ("id", "P0003"), ("text", "With the mark of the page at the computer.") });
        var forged = await Go(url + "answer", null, new[] { ("token", token), ("id", "P0001"), ("text", "With the mark of someone elsewhere.") });
        bool apart = crossed.Body.Contains("out of date") && forged.Body.Contains("out of date") && new Point(a, "P0003").Last == null && new Point(a, "P0001").Last == null;
        var sent = await Go(door + "answer", cookie, new[] { ("token", token), ("id", "P0003"), ("text", "Three bricks.") });
        bool recorded = sent.Status == 303 && new Point(a, "P0003").Last?.By == "Maria" && T.ReadText(a.Rel("ledger.md")).Contains("| Maria |");
        var passedOn = await Go(url + "now", with: ("X-Forwarded-For", "203.0.113.9"));
        var funnel = await Go(url + "now", with: ("Tailscale-Funnel-Request", "?1"));
        var named = await Go(url + "now", with: ("Host", "page.example.net"));
        var atHome = await Go(url + "now");
        bool turnedAway = passedOn.Status == 403 && funnel.Status == 403 && named.Status == 403 && passedOn.Body.Contains("second address") && atHome.Status == 200
                          && (await Go(door + "people", cookie)).Status == 403 && (await Go(door + "computer", cookie)).Status == 403 && (await Go(door + "now", cookie, with: ("X-Forwarded-For", "203.0.113.9"))).Status == 200;
        string hisCookie = $"espalier{site.Door}={guest.Key}", hisMark = Regex.Match((await Go(door + "now", hisCookie)).Body, "data-token=\"([0-9a-f]+)\"").Groups[1].Value;
        int issuesBefore = a.Issues().Count;
        var pieces = await Go(door + "report", hisCookie, new[] { ("token", hisMark), ("piece", ""), ("words", "Sent in pieces, as a tunnel may send it.") }, inPieces: true);
        bool whole = pieces.Status == 303 && a.Issues().Count == issuesBefore + 1 && a.Issues()[^1].About == "Sent in pieces, as a tunnel may send it." && local.Headers.Contains("SAMEORIGIN") && mine.Headers.Contains("SAMEORIGIN");
        var left = await Go(door + "out", cookie);
        People.TakeBack(a, "Maria");
        var after = await Go(door + "now", cookie);
        close.Cancel();
        await page;
        Check(letIn && apart && recorded && turnedAway && whole && left.Cookie.Contains("Max-Age=0") && after.Status == 403,
            "the page's second address answers nobody without a link of their own and says nothing of the application to them; a link makes the browser theirs, and what they send bears their name; the mark of a form at one address " +
            "is not taken at the other; the page's own address turns away what a program passed on from elsewhere; and a link taken back lets its holder in no longer");

        // 68. The view where the owner lets people in, at this computer.
        string view = As(null, "GET", "/people").Content;
        var let = As(null, "POST", "/people", Sent(("token", "tok"), ("do", "let"), ("name", "Maria")));
        var addressed = As(null, "POST", "/people", Sent(("token", "tok"), ("do", "address"), ("reached", "https://home.example.net/"), ("build", "https://maze.example.net")));
        string with = As(null, "GET", "/people").Content, key = People.All(a).First(x => x.Name == "Maria").Key;
        string badAddress = As(null, "POST", "/people", Sent(("token", "tok"), ("do", "address"), ("reached", "home.example.net/page?x"))).Content;
        string badName = As(null, "POST", "/people", Sent(("token", "tok"), ("do", "let"), ("name", "s-opus"))).Content, old = As(null, "POST", "/people", Sent(("token", "old"), ("do", "let"), ("name", "Ana"))).Content;
        var takenBack = As(null, "POST", "/people", Sent(("token", "tok"), ("do", "back"), ("name", "Ben")));
        Check(view.Contains("tailscale serve --bg 9712") && view.Contains("Pass on port 9712 and no other") && view.Contains("<b>Tester</b>") && view.Contains("<b>Maria</b>") && view.Contains($"/in/{guest.Key}")
              && let.Location == "/people?done=APP.told" && addressed.Status == "303 See Other" && with.Contains($"https://home.example.net/in/{key}") && People.BuildAt(a) == "https://maze.example.net"
              && badAddress.Contains("as it is typed in a browser") && People.ReachedAt(a) == "https://home.example.net" && badName.Contains("name of a model or of a seat") && old.Contains("out of date")
              && People.All(a).All(x => x.Name != "Ana") && takenBack.Status == "303 See Other" && People.All(a).All(x => x.Name != "Ben"),
            "at this computer the owner sees who holds a seat and who has a link, makes a link and takes one back, and writes down where the page is reached, with which each link is written out");

        // 69. A notice says by name whom a thing waits for, where that is not the owner.
        var notices = new List<string>();
        var taken = Persistent.Taken;
        Persistent.Taken = line => notices.Add(line);
        foreach (var waits in new[] { new List<Persistent.Yours> { new("P0009", "How wide is a door?", false, false, "tech-lead") }, new() { new("P0008", "Yours?", false), new("P0009", "Hers?", false, false, "tech-lead") },
                                      new() { new("P0008", "Yours alone?", false) } })
        {
            var keep = new Persistent(D());
            keep.Look(new());
            keep.Look(waits);
        }
        Persistent.Taken = taken;
        Check(notices.SequenceEqual(new[] { "lantern: P0009 waits for Maria: How wide is a door?", "lantern: 2 things wait for you and Maria: P0008, P0009", "lantern: P0008 waits for you: Yours alone?" }),
            "a notice of what waits says by name whom it waits for, where the seat is held by someone other than the owner");

        // 70. What someone who is not an owner writes down is a report. Nothing waits on it and no role is given it until
        // an owner takes it up. And nothing that a form names reaches a file outside the application's state.
        bool Weighing() => Flow.Ready(D(), new List<string>()).Any(j => j.Role == "triage");
        var other = a.Issues().First(i => i.About.StartsWith("Sent in pieces"));
        string hisPage = As(ben, "GET", "/" + found!.Id).Content, ownersPage = As(null, "GET", "/" + found.Id).Content, front = As(null, "GET", "/now").Content;
        bool held = !Weighing() && other.Reported && hisPage.Contains("wrote it down, and is not an owner") && hisPage.Contains("<fieldset disabled") && ownersPage.Contains("value=\"weigh\">Take it up</button>")
                    && !ownersPage.Contains("<fieldset disabled") && front.Contains("2 reported by others for an owner to take up")
                    && Persistent.OnPeople(D()).Any(y => y.Id == found.Id && !y.Holds && y.About == "Ben reported an issue, for you to take up or drop")
                    && Owner.DecideIssueHere(D(), found.Id, "fix", "", Flow.StandInName).StartsWith("ok (set aside") && new Issue(a, found.Id).Reported;
        string board = Board.Write(D(), new List<Job>(), Array.Empty<Job>(), new List<string>());
        bool listed = board.Contains($"- {found.Id}, by Ben.") && board.Contains($"`espalier issue {found.Id} weigh`") && !board.Contains("The walls are too thin");
        var notHis = As(ben, "POST", "/issue", Sent(("token", "tb"), ("id", found.Id), ("decided", "weigh")));
        var drop = As(null, "POST", "/issue", Sent(("token", "tok"), ("id", other.Id), ("decided", "drop")));
        var gone = new Issue(a, other.Id);
        bool droppedUnseen = notHis.Status == "403 Forbidden" && gone.State == "dropped" && T.Get(gone.L, StandInWork.OwnerDecided) == null && (T.Get(gone.L, "BECAUSE") ?? "").Contains("before any role was given it") && !Weighing();
        var takeUp = As(tester, "POST", "/issue", Sent(("token", "tt"), ("id", found.Id), ("decided", "weigh"), ("more", "Look at the outer wall.")));
        var up = new Issue(a, found.Id);
        var weigh = Flow.Ready(D(), new List<string>()).FirstOrDefault(j => j.Role == "triage");
        string task = weigh == null ? "" : Refused(() => throw new EspalierError(Roles.Prepare(D(), weigh, D().NewCallDir("triage", "app", weigh.Model)).Message));
        bool takenUp = takeUp.Status == "303 See Other" && up.State == "found" && up.ByOwner && (T.Get(up.L, Issue.TakenUp) ?? "").StartsWith("Tester,") && (T.Get(up.L, "FOUND BY") ?? "").StartsWith("guest (Ben,")
                       && T.All(up.L, "OWNER SAID").Any(x => x.StartsWith("Look at the outer wall.")) && task.Contains("FOUND BY: guest (Ben,") && task.Contains("SOMEONE WHO IS NOT THE OWNER WROTE IT DOWN, AND THE OWNER TOOK IT UP (Tester,")
                       && Refused(() => Owner.DecideIssue(a, found.Id, "weigh", "")).Contains("not a report that waits");
        // An id is a letter and digits. Anything else that is sent as one is not looked for, and no path made of it leaves the state.
        string rolesBefore = T.ReadText(a.Rel("roles.md")), outside = Path.Combine(home, "outside.md");
        T.Write(outside, new[] { "STATE: open" });
        var climbs = new[] { "../roles", "..\\roles", "../../outside", "requests/../../outside", Path.Combine(home, "outside") };
        bool inside = climbs.All(id => As(tester, "POST", "/told", Sent(("token", "tt"), ("id", id), ("more", "Written from elsewhere."))).Status == "403 Forbidden"
                                       && As(tester, "POST", "/request", Sent(("token", "tt"), ("id", id), ("decided", "merged"))).Status == "403 Forbidden"
                                       && As(tester, "POST", "/issue", Sent(("token", "tt"), ("id", id), ("decided", "drop"))).Status == "403 Forbidden"
                                       && As(tester, "POST", "/answer", Sent(("token", "tt"), ("id", id), ("text", "Written from elsewhere."))).Status == "403 Forbidden"
                                       && Refused(() => Owner.Told(a, id, "Written at the console.")).StartsWith("No request")
                                       && Refused(() => Owner.Decide(a, false, id, "merged")).StartsWith("No request")
                                       && Refused(() => Owner.DecideIssue(a, id, "drop", "")).StartsWith("No issue")
                                       && Path.GetFullPath(a.Rel($"requests/{id}.md")).StartsWith(Path.GetFullPath(a.Rel("")), StringComparison.OrdinalIgnoreCase)
                                       && a.FindNode(id) == null)
                      && T.ReadText(a.Rel("roles.md")) == rolesBefore && T.ReadText(outside).Trim() == "STATE: open"
                      && new[] { outside, "../outside.md", "points/../../outside.md" }.All(x => Path.GetFullPath(a.Rel(x)).StartsWith(Path.GetFullPath(a.Rel("")), StringComparison.OrdinalIgnoreCase) && !File.Exists(a.Rel(x)))
                      && a.Rel("points/P0001/point.md") == Path.Combine(dir, "points", "P0001", "point.md") && File.Exists(a.Rel("points/P0001/point.md"));
        // What the page said last to the person at the computer is not shown to someone elsewhere.
        As(null, "POST", "/people", Sent(("token", "tok"), ("do", "let"), ("name", "Ana")));
        string toldHere = As(null, "GET", "/people?done=APP.told").Content, toldThere = As(ben, "GET", "/now?done=APP.told").Content;
        bool apartToo = toldHere.Contains("Ana has a link now") && !toldThere.Contains("has a link now");
        // The list of who is let in goes by the folder. Another application made in that folder later has none of its links.
        string ledger = T.ReadText(a.Rel("ledger.md"));
        int before = People.All(a).Count;
        T.WriteText(a.Rel("ledger.md"), "2020-01-01T00:00:00+00:00 | owner | Someone | app | | 0 | another application began here\n");
        int another = People.All(a).Count;
        T.WriteText(a.Rel("ledger.md"), ledger);
        Check(held && listed && droppedUnseen && takenUp && inside && apartToo && before > 0 && another == 0 && People.All(a).Count == before,
            "what someone who is not an owner writes down is a report: nothing waits on it, no role is given it, and the stand-in does not decide it, until an owner takes it up, and one an owner drops is given to no role at all; " +
            "an id that a form sends is a letter and digits, and no path made of a name leaves the application's state; what the page said to the person at the computer is not shown to someone elsewhere; " +
            "and the links made for one application let nobody into another that is made in the same folder later");
    }
}
