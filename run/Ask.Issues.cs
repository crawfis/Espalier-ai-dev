using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// Issues, requests to the platform, and guesses no longer held: each on a page of its own, with what a person can do
/// about it. Each button does what the command of the same name does.
/// </summary>
static partial class Ask
{
    /// <summary>The issue waits for the owner now. One the stand-in decides under the ask and wait lines does not.</summary>
    static bool WaitsOnOwner(Issue i) => i.State == "asked" && StandInWork.For(i.App, i) == null;

    /// <summary>The calls that are running now, as role and target.</summary>
    static List<(string Role, string Target)> RunningOf(IEnumerable<CallRecord>? calls) => (calls ?? Array.Empty<CallRecord>()).Where(c => c.Result == "running").Select(c => (c.Role, c.Target)).ToList();

    /// <summary>Where an issue stands, in a few words. It is said to be worked on only while a call is running on it.</summary>
    static string IssueStands(Issue i, List<(string Role, string Target)> running) => i.State switch
    {
        "found" => Flow.WorkedOn(i, running) ? "being weighed now" : "to be weighed",
        "fix" when Flow.WaitsForPublish(i.App, i) => $"built, and looked at again in the next build of the whole application, {i.Weight}",
        "fix" => $"{(Flow.WorkedOn(i, running) ? "being fixed now" : "to be fixed")}, {i.Weight}",
        "later" => $"kept for later{(i.Weight.Length > 0 ? ", " + i.Weight : "")}",
        "asked" => WaitsOnOwner(i) ? "waits on you" : "the stand-in is deciding it",
        "reported" => $"reported by {i.Finder}, for an owner to take up",
        "gone" => "fixed, and seen to be gone",
        "merged" => $"merged into {T.Get(i.L, "MERGED INTO")}",
        var other => other,
    };

    /// <summary>The issues in the list: what waits on the person, what is being dealt with, and what is kept for later, most serious first.</summary>
    static IEnumerable<Item> IssueItems(List<Issue> issues, List<(string Role, string Target)> running) =>
        issues.Where(i => i.Open || i.Reported).OrderBy(i => i.Level).ThenBy(i => i.State == "later" ? i.Rank : 0).ThenBy(i => i.Id, StringComparer.Ordinal)
            .Select(i => new Item(i.Id, i.About, WaitsOnOwner(i) || i.Reported ? "issue" : i.State == "later" ? "later" : "inhand",
                i.State == "asked" && WaitsOnOwner(i) || i.State == "later" ? i.Weight : IssueStands(i, running)));

    /// <summary>An issue, a request or a guess that is not in the list, by its id, since its page is still there to open. Null where there is none.</summary>
    static Item? Unlisted(App a, string id)
    {
        if (id.Length != 5 || id[0] is not ('I' or 'R' or 'F') || IdAddress(a, id) == null) return null;
        var l = T.Read(a.Rel($"{(id[0] switch { 'I' => "issues", 'R' => "requests", _ => "flags" })}/{id}.md"));
        return new Item(id, T.OneLine(T.Get(l, id[0] switch { 'I' => "ABOUT", 'R' => "WHAT", _ => "ASSUMED" })), "", "");
    }

    static string Record(IEnumerable<(string Label, string? Html)> rows) =>
        rows.Where(x => x.Html is { Length: > 0 }).ToList() is { Count: > 0 } said
            ? $"<dl class=\"record\">\n{string.Join("", said.Select(x => $"<dt>{x.Label}</dt><dd>{x.Html}</dd>\n"))}</dl>\n" : "";

    /// <summary>One issue: where it stands, what to do about it, what was seen, and the fix that was proposed.</summary>
    static string IssueBody(App a, string id, string token)
    {
        var i = new Issue(a, id);
        string? standIn = StandInWork.For(a, i);
        bool now = Flow.WorkedOn(i, RunningOf(a.Calls()));
        string Get(string label) => T.OneLine(T.Get(i.L, label));
        string Lines(string label) => string.Join("<br>", T.All(i.L, label).Select(x => Inline(a, x)));
        var sb = new StringBuilder("<p class=\"stage\">" + i.State switch
        {
            "asked" when standIn != null => $"The stand-in decides it in your place, since {E(standIn)}. You can decide it yourself instead.",
            "asked" => "It waits for you. It is serious, or could not be placed, and no good fix is known, or it is an aim of yours that was missed. Nothing is built from it until you say.",
            "reported" when i.ByDesigner => $"A model in the designer seat ({E(i.Finder)}) saw it in the pictures of an assembled build. It waits for an owner to take it up or drop it. Nothing waits on it, and nothing is built from it until then.",
            "reported" => $"{E(i.Finder)} wrote it down, and is not an owner. It waits for an owner to take it up or drop it. Nothing waits on it, and no role is given it until then.",
            "found" => $"It is {(now ? "being" : "to be")} weighed: how much it matters, and where the change goes.",
            "fix" when Flow.WaitsForPublish(a, i) => "What it names was built again. It is looked at once more in the next build of the whole application, which is made when you ask for one under <a href=\"/now#new-build\">Now</a>.",
            "fix" => now ? $"It is being fixed now, as {E(i.Weight)}." : $"It is to be fixed, as {E(i.Weight)}. No call is on it at the moment.",
            "later" => "It is kept for later, and nothing is built on it. " + (i.On.Count == 0 ? "It names no piece, so no run takes it up."
                : i.Held ? $"It waits on {Linked(a, i.WaitsOn)}, a request to the platform, so no run takes it up until that is decided." : "When nothing more pressing is left, a run takes it up."),
            "gone" => "It was fixed, and seen to be gone.",
            "merged" => $"It was merged into {Inline(a, Get("MERGED INTO"))}. Decide that one.",
            "dropped" => "It was dropped. Nothing is built from it.",
            _ => $"It is {E(i.State)}.",
        } + "</p>\n");

        // What to do about it comes first where it waits for the person, and otherwise after what it is.
        string decide = i.State == "merged" ? "" :
            $"<form method=\"post\" action=\"/issue\">{Hidden(token, ("id", id))}\n" +
            $"<textarea name=\"more\" rows=\"3\" placeholder=\"What to do about it, in your own words. Optional. It is kept on the issue, and whoever fixes it is given it.\"></textarea>\n" +
            (i.Reported ? "<button name=\"decided\" value=\"weigh\">Take it up</button> " : "") +
            (i.State == "fix" ? "" : $"<button name=\"decided\" value=\"fix\"{(i.Reported ? " class=\"quiet\"" : "")}>Fix it now</button> ") +
            (i.State == "later" ? "" : "<button name=\"decided\" value=\"later\" class=\"quiet\">Keep it for later</button> ") +
            (i.State == "dropped" ? "" : "<button name=\"decided\" value=\"drop\" class=\"quiet\">Drop it</button>") +
            $"\n<p class=\"hint\">{(i.Reported ? "Taking it up has it weighed at the next run, like an issue of your own. " : "")}{(i.State == "fix" ? "" : i.On.Count > 0 ? $"Fixing it sends it to {string.Join(", ", i.On.Select(p => LinkedName(a, p)))}. " : "It names no piece yet, so fixing it has it weighed again first, to find where the change goes. ")}You can decide otherwise later.</p>\n</form>\n";

        // An aim that was missed: what it says, what was kept to do when it cannot be met, and what triage would take.
        var aim = i.Aim.Length > 0 ? a.FrameSentences().FirstOrDefault(x => x.Number.ToString() == i.Aim) : null;
        string options = aim == null ? "" : string.Join("<br>", a.OptionsFor(aim).Select((o, k) => $"{k + 1}. {Inline(a, o)}"));
        string what = Record(new (string, string?)[]
        {
            ("An aim that was missed, not a broken promise", i.Aim.Length == 0 ? null : aim != null ? Inline(a, aim.Text) : $"Sentence {E(i.Aim)} of the frame"),
            ("Kept for when it cannot be met", options),
            ("Triage would take", E(Get("OPTION"))),
            ("To change the aim itself", aim is { Points.Count: > 0 } ? $"Answer {Linked(a, aim.Points[0])} with the aim as you want it." : null),
            ("Weighed as", E(i.Weight)),
            ("In", string.Join(", ", i.On.Select(p => LinkedName(a, p)))),
            ("Why it waits", i.State is "asked" or "reported" ? Inline(a, Get("BECAUSE")) : null),
            ("Because", i.State is "asked" or "reported" ? null : Inline(a, Get("BECAUSE"))),
            ("Taken up by", E(Get(Issue.TakenUp))),
            ("Put to you because", Inline(a, Get(StandInWork.Put))),
            ("A fix that was proposed", Inline(a, Get("TO FIX"))),
            ("Triage thinks the rule is wrong, not the code", Get("NEW RULE") is { Length: > 0 } rule ? $"It proposes: {Inline(a, rule)}. The rule is yours: to change it, open it and answer it again." : null),
            ("Waits on the platform", i.Held ? $"Nothing built can mend it until the platform meets {Linked(a, i.WaitsOn)}, a request that is still {E(i.RequestState)}." : null),
            ("Sent to be fixed", i.Rounds > 0 ? $"{Count(i.Rounds, "time")}, and it is still so" : null),
            ("Seen again", Lines("ALSO SEEN")),
            ("Found by", Inline(a, Get("FOUND BY"))),
            ("Seen on", Inline(a, i.SeenOn)),
            ("What you said", Lines("OWNER SAID")),
            ("You decided", E(Get(StandInWork.OwnerDecided))),
            ("What the stand-in said", Lines(StandInWork.Said) + Lines(StandInWork.HadSaid)),
        });
        if (WaitsOnOwner(i) || i.Reported) sb.Append($"<div class=\"two\">\n<section class=\"focus\">\n<h2>What is done about it</h2>\n{decide}</section>\n<aside class=\"prior\">\n<h2>What was found</h2>\n{what}</aside>\n</div>\n");
        else sb.Append($"<section class=\"focus\">\n{what}{(decide.Length > 0 ? $"<details class=\"again\"><summary>Decide what is done about it</summary>\n{decide}</details>\n" : "")}</section>\n");
        if (IdAddress(a, i.Evidence.Length > 0 ? i.Evidence : "E0000") is { } shown)
            sb.Append($"<details class=\"again\" open><summary>The evidence</summary>\n<p><a href=\"{shown}\">{E(i.Evidence)}</a> on a page of its own</p>\n{EvidenceBody(a, i.Evidence)}</details>\n");
        return sb.Append($"<details class=\"again\"><summary>Its whole record</summary>\n<article class=\"doc\">{Md(a, T.ReadText(i.File))}</article></details>\n").ToString();
    }

    // ---------- requests to the platform ----------

    /// <summary>Whether a repair on this request is for the maintainer to start: it is open, and roles.md has repair on hold.</summary>
    static bool ForMaintainer(App a, Requests.Request q) => q.State == "open" && a.Hold("repair");

    /// <summary>Where a change that was made for a request stands, in a few words.</summary>
    static string ChangeWaits(Requests.Request q) => Repository.ReviewOf(q.L) != null ? "a change waits in a pull request" : "a change waits to be merged or declined";

    static string RequestBody(App a, string id, string token)
    {
        var q = Requests.All(a).First(x => x.Id == id);
        var waits = Requests.WaitingPieces(q.L);
        var onIt = Requests.IssuesOn(a, id);
        var now = a.Calls().LastOrDefault(c => c.Role == "repair" && c.Target == id && c.Result == "running");
        var model = a.SeatModels("repair").FirstOrDefault();
        string? review = Repository.ReviewOf(q.L);
        var sb = new StringBuilder("<p class=\"stage\">A request to the platform. " + q.State switch
        {
            "open" when now != null => $"The change is being made now, on {E(now.Model)}, for {Since(now.Started)}. <a href=\"/calls/{E(now.Folder)}\">The call</a>",
            "open" => a.Hold("repair") ? "It is open. No change is started for it until the platform's maintainer says so." : "It is open. The next run starts the change.",
            "sent" when review != null => "A change was made for it, and is in a pull request. It waits for the platform's maintainer to merge or decline it there.",
            "sent" => "A change was made for it, and waits for the platform's maintainer to merge or decline it.",
            "merged" => "It was merged.",
            "declined" => "It was declined.",
            _ => $"It is {E(q.State)}.",
        } + "</p>\n<section class=\"focus\">\n");
        sb.Append(Record(new (string, string?)[]
        {
            ("Its pull request", review == null ? null : $"<a href=\"{E(review)}\" target=\"_blank\" rel=\"noopener\">{E(review)}</a>"),
            ("The change that was made", Inline(a, q.Get("CHANGE"))),
            ("Waiting on it", q.Open ? string.Join(", ", waits.Select(p => LinkedName(a, p))) : null),
            ("Issues waiting on it", string.Join("<br>", onIt.Select(i => $"{Linked(a, i.Id)} {E(i.About)}"))),
            ("What the maintainer said", string.Join("<br>", T.All(q.L, Owner.MaintainerSaid).Select(x => Inline(a, x)))),
        }));
        if (q.Open)
        {
            // Started here as "espalier call repair" starts it. Where repair is not on hold the page's own run or the next one takes it up.
            if (now == null && model != null && ForMaintainer(a, q))
                sb.Append($"<form method=\"post\" action=\"/single\">{Hidden(token, ("role", "repair"), ("target", id), ("model", model.Name), ("variant", ""))}<button>Start the change</button>" +
                          $"<p class=\"hint\">One call, on {E(model.Name)}. It makes the change on a branch in the platform, by the platform's own rules, and never merges it.</p></form>\n");
            // Repair stops at a branch where the platform's rules do not let it send anything. The person who presses this does.
            if (q.State == "sent" && now == null && review == null && Repository.ChangeOf(a, q.L) is { } change)
            {
                var (title, text) = Repository.Describe(a, change);
                sb.Append($"<form method=\"post\" action=\"/offer\">{Hidden(token, ("id", id))}<button>Open a pull request</button>\n" +
                          $"<p class=\"hint\">It sends the branch <code>{E(change.Branch)}</code> to {E(change.Origin)} and opens a pull request for it with <code>gh</code>, as whoever is signed in to it at this computer. It merges nothing.</p>\n" +
                          $"<details><summary>What it will say</summary>\n<p><label>Title<br><input type=\"text\" class=\"wide\" name=\"title\" value=\"{E(title)}\"></label></p>\n" +
                          $"<textarea name=\"text\" rows=\"12\" aria-label=\"What the pull request says\">\n{E(text)}</textarea>\n<p class=\"hint\">It is what the commits on the branch say. Change it here if you like.</p></details></form>\n");
            }
            sb.Append($"<form method=\"post\" action=\"/request\">{Hidden(token, ("id", id))}\n<button name=\"decided\" value=\"merged\" class=\"quiet\">It is merged</button> <button name=\"decided\" value=\"declined\" class=\"quiet\">Decline it</button>\n" +
                      $"<p class=\"hint\">This records what was decided. It merges nothing itself.{(waits.Count > 0 || onIt.Count > 0 ? " What waits on it goes on either way." : "")}</p></form>\n");
            sb.Append($"<details class=\"again\"><summary>Say how it is to be met</summary>\n<form method=\"post\" action=\"/told\">{Hidden(token, ("id", id))}\n" +
                      "<p class=\"hint\">Which of the ways open is wanted, or a limit on the change. It is kept on the request, and whoever makes the change is given it. It decides nothing.</p>\n" +
                      "<textarea name=\"more\" rows=\"3\" placeholder=\"In your own words.\"></textarea>\n<button>Keep it on the request</button>\n</form></details>\n");
        }
        return sb.Append($"</section>\n<article class=\"doc\">{Md(a, string.Join("\n", q.L))}</article>\n").ToString();
    }

    // ---------- guesses that are no longer held ----------

    static string GuessBody(App a, string id, string token)
    {
        var l = T.Read(a.Rel($"flags/{id}.md"));
        string state = T.Get(l, "STATE") ?? "held";
        bool standIn = state == "overturned" && T.Get(l, StandInWork.Said) != null;
        return $"<p class=\"stage\">A guess made while building, by {Inline(a, T.Get(l, "BY"))}. {(standIn ? "The stand-in overturned it, and the piece is built again without it." : $"It was {E(state)}.")}</p>\n<section class=\"focus\">\n" +
            Record(T.All(l, StandInWork.Said).Concat(T.All(l, StandInWork.HadSaid)).Select(x => ("What the stand-in said", (string?)Inline(a, x)))) +
            (standIn ? $"<form method=\"post\" action=\"/flag\">{Hidden(token, ("id", id))}<button name=\"decided\" value=\"confirmed\">The guess was right after all</button></form>\n" : "") +
            $"<article class=\"doc\">{Md(a, string.Join("\n", l))}</article>\n</section>\n";
    }

    /// <summary>What the stand-in decided besides points, for the list of things to check: each with the command or the page to decide otherwise.</summary>
    static string StandInDecided(App a) => StandInWork.Decided(a) is { Count: > 0 } stood
        ? $"<h2>Issues, pieces and guesses the stand-in decided for you <span class=\"hint\">{stood.Count}</span></h2>\n<p class=\"hint\">The ones it was unsure of first. Open an issue or a guess to decide it otherwise here, or use the command shown.</p>\n" +
          $"<div class=\"doc\">{Md(a, string.Join("\n", stood.Select(s => "- " + s)))}</div>\n" : "";
}
