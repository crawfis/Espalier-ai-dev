using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>The port of the page's second address, and whether the address people elsewhere use leads to the page.</summary>
static partial class SelfCheck
{
    static async Task SecondAddress(string tmp, string espalier, Action<bool, string> Check)
    {
        App Made(string folder, string name)
        {
            string dir = Path.Combine(tmp, folder, App.StateFolder);
            T.Write(Path.Combine(dir, "app.md"), new[] { $"APP: {name}", "PACK: ../pack", "CODE: code" });
            T.Write(Path.Combine(dir, "description.md"), new[] { "A tool that draws a maze." });
            T.Write(Path.Combine(dir, "roles.md"), new[] { "owner: Tester" });
            return new App(espalier, Path.Combine(tmp, folder));
        }
        static TcpListener? Held(int port)
        {
            var l = new TcpListener(IPAddress.Loopback, port);
            try { l.Start(); return l; }
            catch (SocketException) { return null; }
        }
        static bool Free(int port) { var l = Held(port); l?.Stop(); return l != null; }
        async Task<bool> Soon(Func<bool> so) { for (int i = 0; i < 400 && !so(); i++) await Task.Delay(25); return so(); }
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        var fake = Ask.AsksThere;

        // 113. An application's second address is at the application's own port, also when its page could not have its
        // usual one. The page knows itself there, and says whether the address that was written down leads to it.
        var a = Made("door", "gate");
        People.Let(a, "Tester");
        int usual = Ask.UsualPort(a.Home), wanted = usual + 1000;
        bool free = Free(wanted);
        // Something else has the port the page tries first, as another program may.
        var taken = Held(usual);
        var site = new Site(espalier) { App = a, Usual = usual };
        using var close = new CancellationTokenSource();
        string? url = null;
        var page = Ask.Run(site, false, null, 0, false, close.Token, u => url = u.Replace("localhost", "127.0.0.1"), TextWriter.Null);
        await Soon(() => url != null && site.Door != 0);
        string door = $"http://127.0.0.1:{site.Door}";
        bool same = url != null && !url.Contains($":{usual}/") && (site.Door == wanted || !free && site.Door != 0);
        var here = Ask.AskThere(door);
        using var unknown = await http.GetAsync(door + "/");
        People.SetAddresses(a, door, "");
        Ask.AsksThere = Ask.AskThere;
        string leads = await http.GetStringAsync(url + "people");
        close.Cancel();
        await page;
        taken?.Stop();
        var runs = new PageRuns { Roles = false, Port = 8712, Door = site.Door };
        string View() { runs.Asked = null; return Ask.Respond(new App(espalier, a.Home), "GET", "/people", "", "tok", runs).Content; }
        string closed = View();
        Ask.AsksThere = fake;
        Check(same && here is { Status: 200, Said.Length: 32 } && (int)unknown.StatusCode == 403 && leads.Contains($"<code>{door}</code> brings people to this page")
              && Ask.AskThere(door) == null && closed.Contains($"Nothing answered at {door}") && closed.Contains($"Pass on port {site.Door}:"),
            "an application's second address is a thousand above the port its page tries first, also when the page itself could not have that one; the page answers there with a mark of its own to anyone, " +
            "and says of the address that was written down whether it leads to this page, by asking there itself");

        // 114. A page that was opened with no application has no second address. It opens the application's own when it
        // becomes that application's page, so that the port is the same as when the page is opened for it.
        var b = Made("door-later", "arch");
        int later = Ask.UsualPort(b.Home) + 1000;
        bool freeLater = Free(later);
        var first = Held(0)!;
        int start = ((IPEndPoint)first.LocalEndpoint).Port;
        first.Stop();
        var bare = new Site(espalier) { Usual = start };
        using var close2 = new CancellationTokenSource();
        string? url2 = null;
        var page2 = Ask.Run(bare, false, null, 0, false, close2.Token, u => url2 = u.Replace("localhost", "127.0.0.1"), TextWriter.Null);
        await Soon(() => url2 != null);
        bool noneYet = bare.Door == 0 && bare.App == null;
        string token = Regex.Match(await http.GetStringAsync(url2), "data-token=\"([0-9a-f]+)\"").Groups[1].Value;
        using var opened = await http.PostAsync(url2 + "open", new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("token", token), new("folder", b.Home) }));
        bool became = (int)opened.StatusCode == 303 && bare.App?.Name == "arch" && (bare.Door == later || !freeLater && bare.Door != 0);
        using var through = await http.GetAsync($"http://127.0.0.1:{bare.Door}/");
        string told = await through.Content.ReadAsStringAsync();
        close2.Cancel();
        await page2;
        Check(noneYet && became && (int)through.StatusCode == 403 && told.Contains("for the people its owner let in") && !told.Contains("arch"),
            "a page opened with no application has no second address until it becomes an application's page, and then opens that application's own, which lets nobody in without a link");

        // 115. What the owner is told of the address, by what answered there. Nothing is asked where no address was
        // written down, and a view drawn again at once asks no second time.
        var asked = new List<string>();
        (int Status, string Said)? answer = null;
        Ask.AsksThere = at => { asked.Add(at); return answer; };
        People.SetAddresses(a, "https://home.example.net", "");
        runs = new PageRuns { Roles = false, Port = 8712, Door = 9712 };
        string silent = View();
        answer = (200, runs.Mark);
        string right = View();
        answer = (200, new string('a', 32));
        string another = View();
        answer = (502, "Bad Gateway");
        string nowhere = View();
        answer = (403, "<!doctype html>");
        string unsure = View();
        string again = Ask.Respond(new App(espalier, a.Home), "GET", "/people", "", "tok", runs).Content;
        int times = asked.Count;
        People.SetAddresses(a, "", "");
        string unaddressed = View();
        Ask.AsksThere = fake;
        const string pass = "Pass on port 9712:";
        Check(silent.Contains("Nothing answered at https://home.example.net") && silent.Contains(pass) && right.Contains("<code>https://home.example.net</code> brings people to this page") && !right.Contains(pass)
              && another.Contains("brings people to another page now") && another.Contains(pass) && nowhere.Contains("https://home.example.net leads nowhere now") && nowhere.Contains(pass)
              && unsure.Contains("could not be told") && unsure.Contains("(403)") && !unsure.Contains(pass) && again == unsure && times == 5 && asked.All(x => x == "https://home.example.net")
              && asked.Count == 5 && !unaddressed.Contains("Asked just now") && !unaddressed.Contains(pass),
            "the owner is told under People when the address that was written down leads to another page, to nothing, or to no answer at all, with the port to pass on; " +
            "an answer the page cannot read is said to be unsure and raises no alarm; and nothing is asked where no address was written down");
    }
}
