using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>Someone who came to the page from elsewhere, by a link of their own: who they are, and what a form of theirs sends back to be taken.</summary>
sealed record Visitor(string Name, string Token);

/// <summary>
/// The page for people who are not at this computer. It has a second address for them, which a program of the owner's
/// choosing passes on. Nobody is answered there without a link of their own, and the link says who they are. What they
/// record bears their name. What they may do follows from the seats they hold, and is decided here in one place, both
/// for what is taken from them and for what they are shown as theirs to do.
/// </summary>
static partial class Ask
{
    // ---------- who a request is from ----------

    static readonly AsyncLocal<(Visitor? From, string? Token, bool Owner)> Request = new();

    /// <summary>Notes who the request now being answered is from. Everything drawn and recorded for it goes by this.</summary>
    static void Asking(App? a, Visitor? from, string token) => Request.Value = (from, token, from != null && a != null && Owns(a, from));

    /// <summary>Who the request being answered is from, where they are elsewhere. Null for the person at this computer.</summary>
    static Visitor? From => Request.Value.From;

    /// <summary>Their name, for what they record. Null at this computer: what is recorded there bears the owner's name, as it always did.</summary>
    static string? By => From?.Name;

    /// <summary>Whose words the page keeps to show back to them once: "" for the person at this computer.</summary>
    internal static string Teller => From?.Name ?? "";

    /// <summary>
    /// What someone who does not direct the work is here: the first seat they hold, or a guest. Null for whoever directs
    /// it. What such a person writes down in their own words is a report, for an owner to take up.
    /// </summary>
    static string? Standing(App a) => Directs ? null : People.SeatsOf(a, From!.Name).FirstOrDefault() ?? "guest";

    /// <summary>What a form on the page being drawn has to send back to be taken.</summary>
    static string TokenNow => Request.Value.Token ?? "";

    /// <summary>Whoever is asking directs the work: the person at this computer, or an owner who is elsewhere.</summary>
    static bool Directs => Request.Value.From == null || Request.Value.Owner;

    static bool Holds(App a, Visitor v, string seat) => a.PeopleFor(seat).Any(p => People.Same(p, v.Name));

    static bool Owns(App a, Visitor v) => a.SeatPeople("owner").Any(p => People.Same(p, v.Name));

    /// <summary>Whether what waits on a seat waits on whoever is asking. At this computer everything does.</summary>
    static bool Theirs(App a, string seat) => From is not { } v || Owns(a, v) || Holds(a, v, seat);

    /// <summary>An id as Espalier gives them: a letter and four digits or more. Nothing else that a form names is looked for.</summary>
    static bool IsId(char letter, string id) => id.Length >= 5 && id[0] == letter && id.Skip(1).All(char.IsAsciiDigit);

    /// <summary>
    /// What someone elsewhere may do, by the address a form is sent to. Anyone who is let in says what they saw. A
    /// question is answered by whoever holds the seat it is for. What directs the work is the owner's. Everything else
    /// sets this computer up or types commands into it, and is done only at this computer.
    /// </summary>
    static bool May(App a, Visitor v, string action, string id)
    {
        bool owner = Owns(a, v);
        switch (action)
        {
            case "/report": case "/tried":
                return true;
            case "/answer": case "/reply": case "/confirm": case "/leave": case "/restore":
                return IsId('P', id) && new Point(a, id) is { L.Count: > 0 } p && (owner || Holds(a, v, p.For));
            case "/request": case "/told":
                return IsId('R', id) && (owner || Holds(a, v, "platform-maintainer"));
            case "/verdict": case "/rubric":
                return owner || Holds(a, v, Looks.Seat);
            case "/flag":
                return owner && IsId('F', id);
            case "/issue":
                return owner && IsId('I', id);
            // It sends to the platform's host as whoever is signed in to it at this computer.
            case "/offer":
                return owner && IsId('R', id);
            case "/design":
                return owner || Holds(a, v, Design.Seat);
            // Choosing between designs is done in the owner's place, as a verdict is.
            case "/design-choose":
                return owner || Holds(a, v, Looks.Seat);
            case "/say": case "/oversee": case "/start": case "/accept": case "/choose": case "/again": case "/work": case "/single": case "/build":
                return owner;
            // The application's command lines, who holds the seats, who is let in, other applications, and this computer's models.
            default:
                return false;
        }
    }

    // ---------- what they are shown ----------

    static readonly Regex PostForm = new(@"<form method=""post"" action=""(/[a-z]+)""([^>]*)>(.*?)</form>", RegexOptions.Singleline);
    static readonly Regex HiddenId = new(@"<input type=""hidden"" name=""id"" value=""([^""]*)"">");
    static readonly Regex OlderBuild = new(@"<div class=""banner problem""><p><b>This page is running an older build of Espalier\.</b>.*?</div>\n", RegexOptions.Singleline);
    const string Others = " <a class=\"others\" href=\"/applications\">other applications</a>";

    /// <summary>Who someone is here as, in a few words: their seats, or that they hold none.</summary>
    static string HereAs(App a, Visitor v) => People.SeatsOf(a, v.Name) is { Count: > 0 } seats ? string.Join(", ", seats.Select(SeatName)) : "no seat";

    /// <summary>
    /// A page as someone elsewhere is shown it. They can read all of it. A form they may not send is still shown, greyed
    /// and with nothing in it that can be pressed, so that they see what there is to do and that it is not theirs. What
    /// only means something at this computer is left out.
    /// </summary>
    static string ForVisitor(App a, Visitor v, string html)
    {
        int main = html.IndexOf("<main", StringComparison.Ordinal), greyed = 0;
        html = PostForm.Replace(html, m =>
        {
            string id = HiddenId.Match(m.Groups[3].Value) is { Success: true } h ? WebUtility.HtmlDecode(h.Groups[1].Value).Trim().ToUpperInvariant() : "";
            if (May(a, v, m.Groups[1].Value, id)) return m.Value;
            if (main >= 0 && m.Index > main) greyed++;
            string own = Regex.Match(m.Groups[2].Value, @"class=""([^""]*)""") is { Success: true } c ? c.Groups[1].Value + " " : "";
            return $"<fieldset disabled class=\"{own}notyours\" title=\"Not yours to do from here.\">{m.Groups[3].Value}</fieldset>";
        });
        html = OlderBuild.Replace(html, "");
        string seats = HereAs(a, v);
        html = html.Replace(Others, $" <span class=\"you\" title=\"You came in by your own link. What you record bears your name.\">{E(v.Name)} · {E(seats)} · <a href=\"/out\">leave</a></span>");
        if (greyed > 0 && html.IndexOf('>', html.IndexOf("<main", StringComparison.Ordinal)) is > 0 and var end)
            html = html.Insert(end + 1, $"\n<p class=\"banner yours\">You are here as <b>{E(v.Name)}</b>{(seats == "no seat" ? ", and hold no seat" : $", the {E(seats)}")}. " +
                                        "What is greyed out on this page is not yours to do from where you are. You can read all of it.</p>");
        return html.Replace("</style>", " .notyours { opacity:.55; min-width:0; } .you { font-size:.82rem; color:var(--soft); } .banner.yours { background:var(--note); color:var(--ink); }</style>");
    }

    /// <summary>What someone elsewhere is told when they ask for what is done only at this computer, or send what is not theirs to send.</summary>
    static (string Status, string Type, string Content, string? Location) NotTheirs(App a, Visitor v, PageRuns r, string what) =>
        ("403 Forbidden", "text/html", ForVisitor(a, v, Shell(a, r, "", "Not yours to do", $"<h1>That is not yours to do from here</h1>\n<p class=\"stage\">{E(what)}</p>\n<p><a class=\"go\" href=\"/\">Back to the page</a></p>\n")), null);

    // ---------- coming in ----------

    static readonly byte[] Secret = RandomNumberGenerator.GetBytes(32);

    /// <summary>What a person's forms send back: worked out from their key, so that it is theirs alone and is not the one the page at this computer uses.</summary>
    static string TokenFor(string key) => Convert.ToHexString(HMACSHA256.HashData(Secret, Encoding.ASCII.GetBytes(key)))[..32].ToLowerInvariant();

    /// <summary>The headers that a program which passes a request on from elsewhere adds to it. A browser on this computer sends none of them.</summary>
    public static bool PassedOn(IEnumerable<string> names) => names.Select(n => n.Trim().ToLowerInvariant()).Any(n =>
        n.StartsWith("x-forwarded-") || n.StartsWith("tailscale-") || n.StartsWith("cf-") || n is "forwarded" or "via" or "cdn-loop" or "x-real-ip" or "x-original-host");

    static (string Status, string Type, string Content, string? Location) NotLetIn(string status, string lead, string rest) =>
        (status, "text/html", "<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><meta name=\"robots\" content=\"noindex\">\n" +
            $"<title>Espalier</title>\n<style>{Css}</style></head><body>\n<main>\n<h1>{E(lead)}</h1>\n<p class=\"stage\">{E(rest)}</p>\n</main></body></html>\n", null);

    static string CookieName(PageRuns r) => $"espalier{r.Door}";

    /// <summary>Who a request at the second address is from, by what their browser kept. Null for somebody who is not let in.</summary>
    static LetIn? Known(Site site, Func<string, string> header, PageRuns r) => site.App is not { } a ? null
        : People.ByKey(a, header("Cookie").Split(';').Select(c => c.Trim().Split('=', 2)).Where(c => c.Length == 2 && c[0] == CookieName(r)).Select(c => c[1]).FirstOrDefault() ?? "");

    /// <summary>
    /// What the second address answers. A link is taken once, and the browser then keeps what says who it is. Without
    /// that, nothing of the application is said, not even its name.
    /// </summary>
    static (string Status, string Type, string Content, string? Location) ThroughDoor(Site site, string method, string target, string body, Func<string, string> header, PageRuns r, out string? cookie)
    {
        cookie = null;
        string path = target.Split('?')[0];
        string kept = $"Path=/; HttpOnly; SameSite=Lax{(header("X-Forwarded-Proto").StartsWith("https", StringComparison.OrdinalIgnoreCase) ? "; Secure" : "")}";
        // The page asks this of itself, at the address its owner wrote down, to see whether that address leads here. The
        // answer was drawn at random as the page opened, and says nothing of the application.
        if (method == "GET" && path == "/here") return ("200 OK", "text/plain", r.Mark, null);
        if (site.App is not { } a) return NotLetIn("403 Forbidden", "Nothing is open here yet", "Whoever sent you here has not opened their application on this page yet.");
        if (method == "GET" && path == "/out")
        {
            cookie = $"{CookieName(r)}=; Max-Age=0; {kept}";
            return NotLetIn("200 OK", "You have left", "Your own link brings you back in.");
        }
        if (method == "GET" && path.StartsWith("/in/", StringComparison.Ordinal))
        {
            // A key is 32 characters drawn at random, so trying keys one after another finds none, and nothing is counted.
            if (People.ByKey(a, path[4..]) is not { } came)
                return NotLetIn("403 Forbidden", "This link lets no one in", "It may have been taken back, or a new one was made in its place. Ask whoever sent it for the one that works now.");
            People.Came(a, came);
            cookie = $"{CookieName(r)}={came.Key}; Max-Age=7776000; {kept}";
            return ("303 See Other", "text/plain", "", "/");
        }
        if (Known(site, header, r) is not { } who)
            return NotLetIn("403 Forbidden", "This page is for the people its owner let in", "Open the link you were sent. If it no longer works, ask for a new one.");
        r.Here[who.Name] = DateTimeOffset.Now;
        // Who holds which seat is read as it is now: a seat given or taken away at the computer holds from the next thing they do.
        // A file that is being saved in this moment is read at their next request.
        try { a.RereadSeats(); } catch (IOException) { }
        return Respond(site, method, target, body, TokenFor(who.Key), r, new Visitor(who.Name, TokenFor(who.Key)));
    }
}
