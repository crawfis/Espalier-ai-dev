using System.Text;

namespace Espalier;

static partial class Ask
{
    /// <summary>
    /// The front of the page when nothing waits to be answered at once: what waits on the person,
    /// the build to try, what is running, the issues, and the last things that happened.
    /// </summary>
    static string NowView(App a, PageRuns r, string? said = null)
    {
        List<Point> points;
        List<CallRecord> calls;
        List<(string Id, string File, List<string> L)> held;
        List<Issue> issues;
        using (a.Lock())
        {
            points = a.Points();
            calls = a.Calls();
            held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
            issues = a.Issues();
        }
        var onHold = OnHold(points, Holding(a));
        var waits = Items(points, held).Where(i => i.Waits && !onHold.Contains(i.Id)).ToList();
        var titles = Groups.ToDictionary(g => g.Key, g => g.Title);
        var sb = new StringBuilder("<h1>Now</h1>\n<div class=\"cards\">\n");

        sb.Append("<section class=\"card\"><h2>Waiting on you</h2>\n");
        if (waits.Count == 0) sb.Append(Unstarted(a) ? "<p>Nothing is written yet of what is to be built. <a href=\"/start\">Write it</a>, and the frame is written from it.</p>\n" : "<p>Nothing waits on you.</p>\n");
        else
        {
            sb.Append("<ul>" + string.Join("", waits.Take(8).Select(i => $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span>{E(i.Title)}</a><br><span class=\"hint\">{E(titles[i.Group])}</span></li>")) + "</ul>\n");
            if (waits.Count > 8) sb.Append($"<p><a href=\"/decisions\">All {waits.Count}</a></p>\n");
        }
        var asked = issues.Where(i => i.State == "asked").ToList();
        if (asked.Count > 0)
            sb.Append($"<p>{Count(asked.Count, "issue")} {(asked.Count == 1 ? "waits" : "wait")} on you: {E(string.Join(", ", asked.Select(i => i.Id)))}. They are listed in full in <a href=\"/files/board\">the board</a>.</p>\n");
        sb.Append("</section>\n");

        // What was decided without the person. Nothing waits on it, and the most rested on comes first.
        var toCheck = Items(points, held).Where(i => i.Group == "check").ToList();
        if (toCheck.Count > 0)
        {
            var rest = Resting(a, toCheck.Select(i => i.Id), held);
            sb.Append($"<section class=\"card\"><h2>To check</h2>\n<p>{Count(toCheck.Count, "thing")} decided without you. Nothing waits on {(toCheck.Count == 1 ? "it" : "them")}. The most rested on:</p>\n<ul>" +
                      string.Join("", InOrder(toCheck, rest).Take(5).Select(i => $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span>{E(i.Title)}</a><br><span class=\"hint\">{E(Rests(rest[i.Id]))}</span></li>")) +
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
            sb.Append($"<section class=\"card\"><h2>A build to try</h2>\n<p><b>{E(build.Version)}</b>, {(accepted ? "accepted" : "kept")} {E(day.TrimEnd('.'))}.</p>\n" +
                      $"<p class=\"hint\">It is in <code>{E(root.CodeDir(name))}</code>. {Count(issues.Count(i => i.State == "later"), "issue")} kept for later, {(held.Count == 1 ? "1 guess" : $"{held.Count} guesses")} held.</p>\n" +
                      (accepted ? "" : $"<p class=\"hint\">When you have tried it: <code>espalier accept {E(name)} \"&lt;your words&gt;\"</code>. What you find: <code>espalier issue \"&lt;what you saw&gt;\"</code></p>\n") + "</section>\n");
        }

        var running = calls.Where(c => c.Result == "running").ToList();
        sb.Append("<section class=\"card\"><h2>Running</h2>\n" + (running.Count == 0 ? "<p>Nothing is running.</p>\n"
            : "<ul>" + string.Join("", running.Select(c => $"<li><a href=\"/calls/{E(c.Folder)}\">{E(c.Role)} on {E(c.Target)}</a> <span class=\"hint\">{E(c.Model)} · {Since(c.Started)}</span></li>")) + "</ul>\n") +
            $"<p class=\"hint\">{E(RunsLine(a, r, running.Count).Replace("<code>", "").Replace("</code>", ""))}. <a href=\"/running\">What is ready next</a></p>\n</section>\n");

        int found = issues.Count(i => i.State == "found"), fixing = issues.Count(i => i.State == "fix"), later = issues.Count(i => i.State == "later");
        if (found + fixing + later + asked.Count > 0)
            sb.Append($"<section class=\"card\"><h2>Issues</h2>\n<p>{asked.Count} waiting on you, {found} being weighed, {fixing} being fixed, {later} kept for later.</p>\n" +
                      "<p class=\"hint\">Each is in full in <a href=\"/files/board\">the board</a>.</p>\n</section>\n");

        var events = Events(a, 10);
        if (events.Count > 0)
            sb.Append("<section class=\"card wide\"><h2>The last things that happened</h2>\n<ul>" + string.Join("", events.Select(e =>
                $"<li><span class=\"hint\">{E(When(e.Time))}</span> <b>{E(e.Who == "owner" ? e.By : e.Who)}</b>{(e.Who == "owner" ? "" : $" <span class=\"hint\">({E(e.By)})</span>")} · {Linked(E(e.On))}: {Linked(E(e.Result.Length > 200 ? e.Result[..200] + "…" : e.Result))}" +
                (e.Outputs.StartsWith("calls/") ? $" <a href=\"/{E(e.Outputs)}\">the call</a>" : "") + "</li>")) + "</ul>\n</section>\n");
        sb.Append("</div>\n");
        return Shell(a, r, "now", "Now", sb.ToString(), said);
    }

    /// <summary>The last lines of the ledger, newest first, taken apart.</summary>
    static List<(string Time, string Who, string By, string On, string Outputs, string Result)> Events(App a, int last) =>
        T.Read(a.Rel("ledger.md")).Select(l => l.Split(" | ")).Where(p => p.Length >= 7)
            .Select(p => (p[0], p[1], p[2], p[3], p[4], string.Join(" | ", p.Skip(6)))).TakeLast(last).Reverse().ToList();
}
