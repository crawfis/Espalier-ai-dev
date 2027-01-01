using System.Text;

namespace Espalier;

/// <summary>
/// The view where the owner lets people in from elsewhere: how the second address is passed on, and a link for each
/// person. It is shown and changed only at this computer.
/// </summary>
static partial class Ask
{
    /// <summary>What someone may do, in a few words, by the seats they hold.</summary>
    static string MayDo(App a, string name)
    {
        var seats = People.SeatsOf(a, name);
        if (seats.Contains("owner")) return "Answers any question, decides issues and guesses, chooses versions, accepts a build, and starts and pauses building.";
        var does = new List<string>();
        foreach (string seat in seats)
            does.Add(seat switch
            {
                "platform-maintainer" => "decides requests to the platform",
                Looks.Seat => "says how each piece looks",
                Review.Seat => "reads the code and reports what is hard to change",
                Documents.Role => "writes the documents of each build that is kept",
                Design.Seat => "answers the questions about how it looks, and writes or changes the design",
                _ => $"answers the questions for the {SeatName(seat)}",
            });
        string own = does.Count > 0 ? char.ToUpperInvariant(does[0][0]) + string.Join(", ", does)[1..] + ". Also reads" : "Reads";
        return $"{own} everything, says how a walk-through went, and reports an issue for an owner to take up.";
    }

    /// <summary>
    /// A person's link as a code to scan with a phone, folded away under the link. It is drawn here, by this program, since
    /// whoever has the link is taken to be that person. Without the address the link is not complete, and no code is drawn.
    /// </summary>
    static string CodeOf(string name, string reached, string key)
    {
        if (reached.Length == 0)
            return "<br><span class=\"hint\">For a code to scan with a phone, first fill in the address it is reached at from elsewhere, above.</span>";
        string link = $"{reached}/in/{key}";
        if (!Qr.Holds(link)) return "<br><span class=\"hint\">The address is too long to be shown as a code.</span>";
        return $"<details class=\"qr\" data-keep=\"code-{E(name)}\"><summary>Show it as a code to scan with a phone</summary>\n{Qr.Svg(link, $"The link for {name}, as a code to scan")}\n" +
               $"<span class=\"hint\">Whoever scans it is taken to be {E(name)}, so let nobody else do so.</span></details>\n";
    }

    /// <summary>What asks an address for "/here". The self-check puts its own here, so that it asks nothing outside this computer.</summary>
    public static Func<string, (int Status, string Said)?> AsksThere = AskThere;

    /// <summary>Asks an address for "/here", as someone elsewhere reaches it, and gives what answered. Null where nothing did.</summary>
    public static (int Status, string Said)? AskThere(string address)
    {
        try
        {
            using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            return Task.Run(async () =>
            {
                using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
                using var got = await http.GetAsync(address.TrimEnd('/') + "/here", HttpCompletionOption.ResponseHeadersRead, patience.Token);
                // The answer looked for is 32 characters. Of a longer one the beginning says enough.
                var some = new byte[64];
                using var body = await got.Content.ReadAsStreamAsync(patience.Token);
                int n = await body.ReadAtLeastAsync(some, some.Length, false, patience.Token);
                return ((int)got.StatusCode, Encoding.ASCII.GetString(some, 0, n).Trim());
            }).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or InvalidOperationException or UriFormatException or NotSupportedException) { return null; }
    }

    /// <summary>
    /// Whether the address that was written down brings people to this page, in words for the owner. A program that
    /// passes the second address on goes on pointing at the port it was given. When that is the port of another page,
    /// a link leads nowhere and nothing on this computer says why. So the page asks for itself at that address each
    /// time this view is shown. What it found holds for a few seconds, so that a view drawn again at once asks no second time.
    /// </summary>
    static string Reaches(string reached, PageRuns r)
    {
        if (reached.Length == 0 || r.Door == 0) return "";
        AskedThere? was;
        lock (r.Asking)
        {
            was = r.Asked;
            if (was == null || was.Address != reached || was.Door != r.Door || DateTimeOffset.Now - was.At > TimeSpan.FromSeconds(5))
            {
                var got = AsksThere(reached);
                r.Asked = was = new AskedThere(reached, r.Door, DateTimeOffset.Now, got?.Status ?? 0, got?.Said ?? "");
            }
        }
        if (was.Status == 200 && was.Said == r.Mark)
            return $"<p class=\"hint\">Asked just now: <code>{E(reached)}</code> brings people to this page.</p>\n";
        string pass = $"Pass on port {r.Door}: <i>Programs that pass it on</i>, above, has what to type. The links and codes below open once that is done.";
        string Wrong(string what, string why) => $"<div class=\"banner problem\"><p><b>{what}</b> {why} {pass}</p></div>\n";
        if (was.Status == 0)
            return Wrong($"Nothing answered at {E(reached)} when this computer asked just now.", "The program that passes the second address on may not be running, so a link or a code below would not open.");
        if (was.Status == 200 && was.Said.Length == 32 && was.Said.All(Uri.IsHexDigit))
            return Wrong($"{E(reached)} brings people to another page now, and not to this one.", "The program that passes the second address on points at that page's port, so a link or a code below lets nobody in.");
        if (was.Status is 502 or 503 or 504)
            return Wrong($"{E(reached)} leads nowhere now.", "The program that passes the second address on answers, and finds nothing at the port it points at: " +
                "it was given the port of another page, or of this one as it was opened another time. A link or a code below would not open.");
        return $"<p class=\"hint\">Asked just now, it could not be told whether <code>{E(reached)}</code> brings people to this page: what answered there ({was.Status}) was not this page's own answer. " +
               $"If a link does not open, see that the program that passes the second address on points at port {r.Door}.</p>\n";
    }

    static string PeopleView(App a, string token, PageRuns r, string? said = null, string? problem = null, string typed = "")
    {
        string reached = People.ReachedAt(a), build = People.BuildAt(a);
        var let = People.All(a);
        var sb = new StringBuilder("<h1>People elsewhere</h1>\n<p class=\"stage\">Other people can answer and say what they see from their own computers and phones, and so can you when you are away. " +
            "Each comes in by a link of their own. The link says who they are: what they record bears their name, and what they may do follows from the seat they hold.</p>\n");

        // How the page is reached from elsewhere.
        sb.Append("<section class=\"focus wide\">\n<h2>1. Pass the second address on</h2>\n");
        if (r.Door == 0)
            sb.Append("<p class=\"banner problem\">The second address is not open on this page. Close the page with Ctrl+C in its console and start it again.</p>\n");
        else
            sb.Append($"<p>This page is at <code>http://localhost:{r.Port}</code>, and answers on this computer only. For everyone else it has a second address, <code>http://localhost:{r.Door}</code>, " +
                      "which lets nobody in without a link. Nothing outside this computer reaches that one either, until a program of your choosing passes it on.</p>\n" +
                      "<details><summary>Programs that pass it on, and what to type</summary>\n<table class=\"calls\">\n<tr><th>With</th><th>Type this in a console</th><th>Who can then reach it</th></tr>\n" +
                      $"<tr><td>Tailscale</td><td><code>tailscale serve --bg {r.Door}</code></td><td>Your own devices, and people in your Tailscale network</td></tr>\n" +
                      $"<tr><td>Tailscale, for anyone</td><td><code>tailscale funnel --bg {r.Door}</code></td><td>Anyone who has the address</td></tr>\n" +
                      $"<tr><td>Cloudflare</td><td><code>cloudflared tunnel --url http://127.0.0.1:{r.Door}</code></td><td>Anyone who has the address. It is a new address each time, and needs no account</td></tr>\n" +
                      $"<tr><td>Microsoft dev tunnels</td><td><code>devtunnel host -p {r.Door} --allow-anonymous</code></td><td>Anyone who has the address</td></tr>\n" +
                      $"<tr><td>Visual Studio Code</td><td>The Ports view: Forward a Port, {r.Door}, then set its visibility to Public</td><td>Anyone who has the address</td></tr>\n</table>\n" +
                      "<p class=\"hint\">Each is as its own documentation gave it in December 2026, and each prints the address it gives the page. <code>REFERENCE.md</code> says more of them.</p>\n</details>\n" +
                      $"<p><b>Pass on port {r.Door} and no other.</b> Port {r.Port} is the page as you see it now, which asks nobody who they are.</p>\n");
        sb.Append($"<form method=\"post\" action=\"/people\" class=\"setup\">{Hidden(token, ("do", "address"))}\n" +
                  $"<p><label for=\"pr\"><b>The address it is reached at from elsewhere</b></label><input id=\"pr\" name=\"reached\" value=\"{E(reached)}\" placeholder=\"https://my-computer.example.net\">\n" +
                  "<span class=\"hint\">What the program printed. The links below are written out with it. Left empty, a link is shown from <code>/in/</code> on, to be put after the address.</span></p>\n" +
                  $"<p><label for=\"pb\"><b>The address a build you started is reached at</b></label><input id=\"pb\" name=\"build\" value=\"{E(build)}\">\n" +
                  "<span class=\"hint\">Only for an application that is used in a browser, and only where you pass the port it runs on as well. People elsewhere are then shown this address under Try it. " +
                  "Whoever has it reaches the build without a link.</span></p>\n<button class=\"quiet\">Keep these</button></form>\n" + Reaches(reached, r) + "</section>\n");

        // Who has a link.
        sb.Append("<section class=\"focus wide\">\n<h2>2. Give each person a link</h2>\n<p class=\"hint\">Send a link to the one person it is for, and to nobody else: whoever opens it is taken to be them. " +
                  "It works until you take it back. Someone who is to answer questions is given a seat first, under <a href=\"/files/roles\">who holds the seats</a>.</p>\n<table class=\"calls\">\n");
        var named = People.Holders(a);
        foreach (string name in named.Concat(let.Select(x => x.Name).Where(n => !named.Any(h => People.Same(h, n)))))
        {
            var has = let.FirstOrDefault(x => People.Same(x.Name, name));
            string seats = People.SeatsOf(a, name) is { Count: > 0 } s ? string.Join(", ", s.Select(SeatName)) : "no seat";
            bool now = r.Here.TryGetValue(name, out var at) && DateTimeOffset.Now - at < TimeSpan.FromSeconds(20);
            sb.Append($"<tr><td><b>{E(name)}</b><br><span class=\"hint\">{E(seats)}</span></td><td>{E(MayDo(a, name))}");
            if (has != null)
                sb.Append($"<br><input class=\"line\" readonly size=\"64\" aria-label=\"The link for {E(name)}\" value=\"{E(reached)}/in/{has.Key}\" onfocus=\"this.select()\"><br>" +
                          $"<span class=\"hint\">Made {E(When(has.Made))}. {(now ? "<b>At the page now.</b>" : has.Came.Length > 0 ? $"Came in by it last {E(When(has.Came))}." : "Has not come in by it yet.")}</span>" + CodeOf(name, reached, has.Key));
            sb.Append("</td><td>" + (has != null
                ? $"<form method=\"post\" action=\"/people\">{Hidden(token, ("do", "back"), ("name", name))}<button class=\"quiet\">Take it back</button></form>" +
                  $"<form method=\"post\" action=\"/people\">{Hidden(token, ("do", "let"), ("name", name))}<button class=\"quiet\" title=\"The link they have now stops working.\">Make a new one</button></form>"
                : $"<form method=\"post\" action=\"/people\">{Hidden(token, ("do", "let"), ("name", name))}<button>Make a link</button></form>") + "</td></tr>\n");
        }
        sb.Append($"</table>\n<form method=\"post\" action=\"/people\" class=\"mode\">{Hidden(token, ("do", "let"))}\n" +
                  $"<p><label for=\"pn\"><b>Let in someone who holds no seat</b></label>, such as a person who tries a build for you. They read everything and say how each walk-through went. An issue they report waits for you to take it up, and nothing is built from it before.</p>\n" +
                  $"<input class=\"line\" id=\"pn\" name=\"name\" required maxlength=\"40\" value=\"{E(typed)}\" placeholder=\"Their name\"> <button>Make a link</button></form>\n</section>\n");

        sb.Append("<section class=\"focus wide\">\n<h2>What each may do from elsewhere</h2>\n<ul>\n" +
                  "<li><b>Anyone with a link</b> reads all of this application's page: the questions and answers, the pieces, what the models were sent and what they replied. They say how a walk-through went, and report an issue. What they report waits for an owner, and no model is given it until an owner takes it up.</li>\n" +
                  "<li><b>Someone who holds a seat</b> also answers the questions that are for that seat, and their answers are built on as yours are. The platform's maintainer decides requests to the platform. Whoever holds the looks seat says how a piece looks, and whoever holds the designer seat may change the design.</li>\n" +
                  "<li><b>An owner</b> does everything that directs the work: answers any question, decides issues and guesses, chooses versions, accepts a build, starts and pauses building, and starts a build to try.</li>\n" +
                  "<li><b>Only at this computer:</b> the command lines a build is started with, who holds the seats, who is let in, other applications, and this computer's models.</li>\n</ul>\n" +
                  "<p class=\"hint\">The models work with a console on this computer, and they act on what an owner says and on what a seat's holder answers. " +
                  "So give a seat, or an owner's link, only to someone you would let direct the work at this computer.</p>\n" +
                  "<p class=\"hint\">The second address is open while this page is: leave its console window open for as long as people are to come in. " +
                  $"The list of who is let in is kept on this computer only, in <code>{E(People.FileOf(a))}</code>, and never with the application.</p>\n</section>\n");
        return Shell(a, r, "people", "People", sb.ToString(), said, problem);
    }

    /// <summary>What the owner does on that view. Returns where the page goes next.</summary>
    static string ActOnPeople(App a, Func<string, string> one, PageRuns r)
    {
        switch (one("do"))
        {
            case "address":
                People.SetAddresses(a, one("reached"), one("build"));
                r.Told = "Recorded. The links are written out with the address now.";
                break;
            case "back":
                r.Told = People.TakeBack(a, one("name")) ? $"The link of {one("name")} was taken back. A page they have open answers them no longer." : $"{one("name")} had no link.";
                break;
            case "let":
            {
                bool had = People.All(a).Any(x => People.Same(x.Name, one("name")));
                var made = People.Let(a, one("name"));
                r.Told = $"{made.Name} has a {(had ? "new link now, and the one they had no longer works" : "link now")}. Send it to them and to nobody else: whoever opens it is taken to be {made.Name}.";
                break;
            }
            default: throw new EspalierError("There is nothing to do with that.");
        }
        return "/people?done=APP.told";
    }
}
