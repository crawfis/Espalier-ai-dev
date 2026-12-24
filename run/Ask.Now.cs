using System.Text;

namespace Espalier;

static partial class Ask
{
    /// <summary>
    /// The front of the page when nothing waits to be answered at once: what waits on the person,
    /// the build to try, what is running, the issues, and the last things that happened.
    /// </summary>
    static string NowView(App a, string token, PageRuns r, string? said = null, string? problem = null)
    {
        List<Point> points;
        List<CallRecord> calls;
        List<(string Id, string File, List<string> L)> held;
        List<Issue> issues;
        List<Requests.Request> requests;
        using (a.Lock())
        {
            points = a.Points();
            calls = a.Calls();
            held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
            issues = a.Issues();
            requests = Requests.All(a).Where(q => q.Open).ToList();
        }
        var onHold = OnHold(points, Holding(a));
        var items = Items(points, held, issues);
        var waits = items.Where(i => i.Waits && !onHold.Contains(i.Id)).ToList();
        var sb = new StringBuilder("<h1>Now</h1>\n<div class=\"cards\">\n");

        sb.Append("<section class=\"card\"><h2>Waiting on you</h2>\n");
        if (waits.Count == 0) sb.Append(Unstarted(a) ? "<p>Nothing is written yet of what is to be built. <a href=\"/start\">Write it</a>, and the frame is written from it.</p>\n" : "<p>Nothing waits on you.</p>\n");
        else
        {
            sb.Append(WaitingBySeat(a, waits, 8));
            if (waits.Count > 8) sb.Append($"<p><a href=\"/decisions\">All {waits.Count}</a></p>\n");
        }
        sb.Append("<p class=\"hint\" id=\"notice\" hidden><button type=\"button\" class=\"quiet\"></button><span class=\"why\"></span></p>\n</section>\n");

        // What was decided without the person. Nothing waits on it, and the most rested on comes first.
        var toCheck = items.Where(i => i.Group == "check").ToList();
        if (toCheck.Count > 0)
        {
            var rest = Resting(a, toCheck.Select(i => i.Id), held);
            sb.Append($"<section class=\"card\"><h2>To check</h2>\n<p>{Count(toCheck.Count, "thing")} decided without you. Nothing waits on {(toCheck.Count == 1 ? "it" : "them")}. The most rested on:</p>\n<ul>" +
                      string.Join("", InOrder(toCheck, rest).Take(5).Select(i => $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span>{E(Short(i.Title))}</a><br><span class=\"hint\">{E(Rests(rest[i.Id]))}</span></li>")) +
                      $"</ul>\n<p><a href=\"/check\">All {toCheck.Count}</a></p></section>\n");
        }

        // The build to try, as the board leads with it.
        var root = a.FindNode("tree");
        if (Flow.LatestKept(a) is { } build && root != null)
        {
            string name = build.Version.Split('/')[^1];
            bool accepted = T.Get(T.Read(root.VersionFile(name)), Flow.Accepted) != null;
            // The record begins with when: "2026-12-17T07:45:38-05:00 : why", as the board shows it.
            var why = build.Why.Split(" : ");
            string rest = string.Join(": ", why.Skip(1));
            string day = why.Length < 2 ? build.Why : rest.StartsWith("by ") ? $"{When(why[0])} {rest}" : $"{When(why[0])}: {rest}";
            sb.Append($"<section class=\"card\"><h2>A build to try</h2>\n<p><b>{E(build.Version)}</b>, {(accepted ? "accepted" : "kept")} {Inline(a, day.TrimEnd('.'))}.</p>\n" +
                      $"<p><a class=\"go\" href=\"/try\">Try it</a></p>\n<p class=\"hint\">{Count(issues.Count(i => i.State == "later"), "issue")} kept for later, {(held.Count == 1 ? "1 guess" : $"{held.Count} guesses")} held.</p>\n" +
                      (accepted ? "" : $"<details class=\"again\"><summary>Accept it</summary>\n<form method=\"post\" action=\"/accept\">{Hidden(token, ("version", name))}\n" +
                          "<p class=\"hint\">It marks a build you have tried. Nothing stops, and nothing is frozen.</p>\n" +
                          "<textarea name=\"words\" rows=\"2\" placeholder=\"What you say of it, in your own words. Optional.\"></textarea>\n<button>Accept this build</button>\n</form></details>\n") +
                      $"<details class=\"again\"><summary>Report an issue you found</summary>\n{ReportForm(token, "", "")}</details>\n</section>\n");
        }

        var running = calls.Where(c => c.Result == "running").ToList();
        string? going = Going(a);
        sb.Append("<section class=\"card\"><h2>Running</h2>\n" + (going != null ? $"<p>{going}</p>\n" : "") + (running.Count == 0 ? "<p>Nothing is running.</p>\n"
            : "<ul>" + string.Join("", running.Select(c => $"<li><a href=\"/calls/{E(c.Folder)}\">{E(c.Role)} on {E(c.Target)}</a> <span class=\"hint\">{E(c.Model)} · {Since(c.Started)}</span></li>")) + "</ul>\n") +
            // With only the roles for answers running here, the rest of the work waits for this.
            (r.Roles && !r.Every && r.Persisting == null && !Unstarted(a) ? $"<form method=\"post\" action=\"/every\">{Hidden(token)}<p>This page runs only the roles that deal with your answers. The rest of the work, from surveying the platform to building, starts when you say so.</p><button name=\"every\" value=\"on\">Run every role</button><span class=\"hint\"> Until this page is closed.</span></form>\n" : "") +
            // Asked in this order: while such a run is being started, nothing here may try the lock that it takes.
            (r.Persisting != null || Unstarted(a) ? "" : r.Roles || !RunGoing(a) ? PersistForm(token, card: true)
                : going != null ? $"<form method=\"post\" action=\"/stop\">{Hidden(token)}<button class=\"quiet\">Stop that run</button><span class=\"hint\"> It starts no new call, and ends when the calls that are running have finished.</span></form>\n" : "") +
            $"<p class=\"hint\">{E(RunsLine(a, r, running.Count).Replace("<code>", "").Replace("</code>", ""))}. <a href=\"/running\">What is ready next</a></p>\n</section>\n");

        int found = issues.Count(i => i.State == "found"), fixing = issues.Count(i => i.State == "fix"), later = issues.Count(i => i.State == "later");
        int asked = issues.Count(WaitsOnOwner), standIn = issues.Count(i => i.State == "asked") - asked;
        if (found + fixing + later + asked + standIn > 0)
            sb.Append($"<section class=\"card\"><h2>Issues</h2>\n<p>{asked} waiting on you, {found} being weighed, {fixing} being fixed, {(standIn > 0 ? $"{standIn} being decided by the stand-in, " : "")}{later} kept for later.</p>\n<ul>" +
                      string.Join("", IssueItems(issues).Where(i => !i.Waits).Take(5).Select(i => $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span>{E(Short(i.Title))}</a><br><span class=\"hint\">{E(IssueStands(issues.First(x => x.Id == i.Id)))}</span></li>")) +
                      "</ul>\n<p class=\"hint\">All of them are in the list under <a href=\"/decisions\">Decisions</a>.</p>\n</section>\n");
        if (requests.Count > 0)
            sb.Append("<section class=\"card\"><h2>Requests to the platform</h2>\n<ul>" + string.Join("", requests.OrderBy(q => !q.Waited).ThenBy(q => q.State != "sent").Take(5).Select(q =>
                $"<li><a href=\"/{q.Id}\"><span class=\"id\">{q.Id}</span>{E(Short(q.Get("WHAT")))}</a><br><span class=\"hint\">{(q.State == "sent" ? "a change waits to be merged or declined" : ForMaintainer(a, q) ? "for the platform's maintainer to start" : "open")}{(q.Waited ? ", and a piece waits on it" : "")}</span></li>")) +
                $"</ul>\n<p><a href=\"/files/requests\">{(requests.Count == 1 ? "It is" : $"All {requests.Count} are")} in full in one file</a></p>\n</section>\n");

        var events = Ledger(a).TakeLast(10).Reverse().ToList();
        if (events.Count > 0)
            sb.Append($"<section class=\"card wide\"><h2>The last things that happened</h2>\n<ul>{string.Join("", events.Select(e => EventHtml(a, e)))}</ul>\n<p><a href=\"/history\">All of it</a></p>\n</section>\n");
        sb.Append("</div>\n");
        return Shell(a, r, "now", "Now", sb.ToString(), said, problem);
    }
}
