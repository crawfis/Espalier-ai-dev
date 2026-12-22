using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>The ledger as a timeline: what happened, newest first, by person, role or id.</summary>
static partial class Ask
{
    /// <summary>One line of the ledger, with its place in the file, counted from 0.</summary>
    sealed record Happened(int N, string Time, string Who, string By, string On, string Outputs, string Result)
    {
        /// <summary>A person did it: the owner, or the platform's maintainer.</summary>
        public bool Person => Who is "owner" or "platform-maintainer";
        public DateTimeOffset? At => DateTimeOffset.TryParse(Time, out var t) ? t : null;
    }

    static List<Happened> Ledger(App a) =>
        T.Read(a.Rel("ledger.md")).Select((l, i) => (P: l.Split(" | "), I: i)).Where(x => x.P.Length >= 7)
            .Select(x => new Happened(x.I, x.P[0], x.P[1], x.P[2], x.P[3], x.P[4], string.Join(" | ", x.P.Skip(6)))).ToList();

    /// <summary>One line of the ledger as the page shows it: when, who, on what, what came of it, and the call it was.</summary>
    static string EventHtml(App a, Happened e, bool hour = false) =>
        $"<li><span class=\"hint\">{E(hour && e.At is { } t ? t.ToString("HH:mm") : When(e.Time))}</span> <b>{E(e.Person ? e.By : e.Who)}</b>" +
        (e.Who == "owner" || e.By is "" or "-" ? "" : $" <span class=\"hint\">({E(e.Person ? "the platform's maintainer" : e.By)})</span>") +
        $" · {LinkedName(a, e.On)}: {Inline(a, Short(e.Result))}" +
        (e.Outputs.StartsWith("calls/") ? $" <a href=\"/{E(e.Outputs)}\">the call</a>" : "") + "</li>";

    const int HistoryPage = 150;

    /// <summary>A gap between two things a person did that is longer than this is taken as time away.</summary>
    static readonly TimeSpan Away = TimeSpan.FromMinutes(15);

    /// <summary>
    /// The time people spent on each day, as far as the ledger can tell it: the gaps between one thing a person did and
    /// the next, leaving out each gap of more than a quarter of an hour. Reading that led to nothing is not in it.
    /// </summary>
    static Dictionary<DateTime, TimeSpan> TimeSpent(List<Happened> all)
    {
        var spent = new Dictionary<DateTime, TimeSpan>();
        foreach (var who in all.Where(e => e.Person && e.At != null).GroupBy(e => e.By))
        {
            DateTimeOffset? last = null;
            foreach (var at in who.Select(e => e.At!.Value))
            {
                if (last is { } l && at >= l && at - l <= Away) spent[at.Date] = spent.GetValueOrDefault(at.Date) + (at - l);
                last = at;
            }
        }
        return spent;
    }

    /// <summary>The value of a name in an address's query, or "".</summary>
    static string Asked(string target, string name)
    {
        int q = target.IndexOf('?');
        foreach (var pair in q < 0 ? Array.Empty<string>() : target[(q + 1)..].Split('&'))
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2 && kv[0] == name) return Uri.UnescapeDataString(kv[1].Replace('+', ' ')).Trim();
        }
        return "";
    }

    static string HistoryView(App a, PageRuns r, string target)
    {
        string who = Asked(target, "who") is "you" or "roles" ? Asked(target, "who") : "all", on = Asked(target, "on");
        int before = int.TryParse(Asked(target, "before"), out int b) ? b : int.MaxValue;
        var all = Ledger(a);
        var words = on.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var fits = all.Where(e => who == "all" || who == "you" == e.Person)
            .Where(e => words.All(w => $"{e.Who} {e.By} {e.On} {e.Result}".Contains(w, StringComparison.OrdinalIgnoreCase))).ToList();
        var shown = fits.Where(e => e.N < before).TakeLast(HistoryPage).Reverse().ToList();
        string At(string w, int? older = null) => E($"/history?who={w}{(on.Length > 0 ? "&on=" + Uri.EscapeDataString(on) : "")}{(older != null ? $"&before={older}" : "")}");

        var sb = new StringBuilder("<h1>History</h1>\n<form class=\"mode\" action=\"/history\" method=\"get\">\n<p class=\"pick\">" +
            string.Join(" ", new[] { ("all", "Everything"), ("you", "What people did"), ("roles", "What the roles did") }.Select(x =>
                $"<a href=\"{At(x.Item1)}\"{(x.Item1 == who ? " aria-current=\"true\"" : "")}>{x.Item2}</a>")) +
            $"</p>\n<input type=\"hidden\" name=\"who\" value=\"{who}\"><input class=\"line\" type=\"search\" name=\"on\" value=\"{E(on)}\" placeholder=\"A person, a role, a piece or an id\" aria-label=\"Show only\">\n<button class=\"quiet\">Show</button></form>\n");
        if (all.Count == 0) sb.Append("<p>Nothing has happened yet.</p>\n");
        else if (shown.Count == 0) sb.Append("<p>Nothing fits that.</p>\n");
        else
        {
            var spent = who == "roles" ? new() : TimeSpent(all);
            sb.Append($"<p class=\"hint\">{Count(fits.Count, "line")}, newest first.{(spent.Count > 0 ? " The time by a day is what people spent here, taken from the gaps between one thing they recorded and the next. A gap of more than 15 minutes is left out, and so is reading that led to nothing." : "")}</p>\n");
            foreach (var day in shown.GroupBy(e => e.At?.Date))
            {
                string time = day.Key is { } d && spent.TryGetValue(d, out var s) && s >= TimeSpan.FromMinutes(1) ? $" <span class=\"hint\">about {Spent(s)}</span>" : "";
                sb.Append($"<h2>{(day.Key is { } date ? E(date.ToString("dddd, MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture)) : "No time given")}{time}</h2>\n<ul class=\"events\">{string.Join("\n", day.Select(e => EventHtml(a, e, true)))}</ul>\n");
            }
            if (fits[0].N < shown[^1].N) sb.Append($"<p><a href=\"{At(who, shown[^1].N)}\">Older</a></p>\n");
        }
        return Shell(a, r, "history", "History", sb.ToString());
    }

    static string Spent(TimeSpan s)
    {
        int minutes = (int)Math.Round(s.TotalMinutes);
        return minutes < 60 ? Count(minutes, "minute") : $"{Count(minutes / 60, "hour")}{(minutes % 60 >= 5 ? $" {minutes % 60} minutes" : "")}";
    }
}
