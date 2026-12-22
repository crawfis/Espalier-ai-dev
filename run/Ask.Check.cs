using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>What was decided without the owner, as one list to work down, most rested on first.</summary>
static partial class Ask
{
    /// <summary>
    /// How much rests on each thing to check, counted from the lines that already name it. A point: the specs whose
    /// RESTS ON names it, and the versions built for the specs as they stand whose ASSUMES names it. A guess: the
    /// pieces that use the piece it was made on.
    /// </summary>
    static Dictionary<string, (int Specs, int Versions, int Users)> Resting(App a, IEnumerable<string> ids, List<(string Id, string File, List<string> L)> held)
    {
        var want = ids.ToHashSet();
        var rest = want.ToDictionary(id => id, _ => (Specs: 0, Versions: 0, Users: 0));
        var nodes = a.Nodes();
        foreach (var n in nodes)
        {
            foreach (var id in n.RestsOn.Distinct().Where(want.Contains)) rest[id] = rest[id] with { Specs = rest[id].Specs + 1 };
            foreach (var v in n.Live())
                foreach (var id in T.All(v.L, "ASSUMES").Select(x => x.Split('=')[0].Trim()).Distinct().Where(want.Contains))
                    rest[id] = rest[id] with { Versions = rest[id].Versions + 1 };
        }
        foreach (var f in held.Where(f => want.Contains(f.Id)))
        {
            string piece = T.Get(f.L, "ON") ?? Regex.Replace(T.Get(f.L, "BY") ?? "", @"/v\d+$", "");
            rest[f.Id] = rest[f.Id] with { Users = nodes.Count(n => n.UsesPieces.Contains(piece)) };
        }
        return rest;
    }

    static int Weight((int Specs, int Versions, int Users) r) => r.Specs + r.Versions + r.Users;

    static string Rests((int Specs, int Versions, int Users) r) =>
        r.Users > 0 ? $"{Count(r.Users, "piece")} use{(r.Users == 1 ? "s" : "")} the piece it was made on"
        : r.Specs + r.Versions == 0 ? "Nothing rests on it yet"
        : string.Join(" and ", new[] { r.Specs > 0 ? Count(r.Specs, "spec") : "", r.Versions > 0 ? Count(r.Versions, "version") : "" }.Where(x => x.Length > 0)) + " rest on it";

    /// <summary>The things to check, most rested on first, then by id.</summary>
    static List<Item> InOrder(List<Item> check, Dictionary<string, (int Specs, int Versions, int Users)> rest) =>
        check.OrderByDescending(i => Weight(rest[i.Id])).ThenBy(i => i.Id, StringComparer.Ordinal).ToList();

    static string CheckView(App a, string token, PageRuns r, string? said = null)
    {
        List<Point> points;
        List<(string Id, string File, List<string> L)> held;
        using (a.Lock())
        {
            points = a.Points();
            held = a.Items("flags", "F").Where(f => (T.Get(f.L, "STATE") ?? "held") == "held").ToList();
        }
        var items = Items(points, held, new());
        var check = items.Where(i => i.Group == "check").ToList();
        var rest = Resting(a, check.Select(i => i.Id), held);
        var sb = new StringBuilder("<h1>To check</h1>\n");
        sb.Append("<p class=\"hint\">What was decided without you. It is built on as it stands, and nothing waits on it: work down the list when you like. " +
                  "Leave as is takes it off the list, and it comes back if its rule changes. Overturn it with your own answer.</p>\n");
        if (check.Count == 0) sb.Append("<p>Nothing is left to check.</p>\n");
        var ordered = InOrder(check, rest);
        var weighty = ordered.Where(i => Weight(rest[i.Id]) > 0).ToList();
        var light = ordered.Where(i => Weight(rest[i.Id]) == 0).ToList();
        string Row(Item i) => i.Id.StartsWith('F') ? GuessRow(i, held.First(f => f.Id == i.Id), rest[i.Id], token) : PointRow(points.First(p => p.Id == i.Id), rest[i.Id], token);
        if (weighty.Count > 0) sb.Append("<ul class=\"check\">\n" + string.Join("", weighty.Select(Row)) + "</ul>\n");
        if (light.Count > 0)
            sb.Append($"<details{(weighty.Count == 0 ? " open" : "")}><summary>Nothing rests on these yet <span class=\"n\">{light.Count}</span></summary>\n<ul class=\"check\">\n" +
                      string.Join("", light.Select(Row)) + "</ul></details>\n");
        int looked = items.Count(i => i.Group == "looked");
        if (looked > 0) sb.Append($"<p class=\"hint\">{Count(looked, "point")} you looked over and left as {(looked == 1 ? "it is" : "they are")} are listed under Decisions.</p>\n");
        sb.Append(StandInDecided(a));
        return Shell(a, r, "decisions", "To check", sb.ToString(), said);
    }

    static string PointRow(Point p, (int Specs, int Versions, int Users) rest, string token)
    {
        var stood = p.Last is { ByStandIn: true } s ? s : null;
        string who = stood != null ? $"The {E(stood.By)} answered it. Why: {E(stood.Get("WHY"))} From: {E(stood.Get("FROM"))}. Sure: {E(stood.Get("SURE"))}."
            : T.Get(p.L, "DECIDED") is { } why ? $"The overseer decided it: {E(why)}"
            : $"Proposed by {E(Owner.DecidedBy(p))}, and not asked: it is a detail.";
        return $"<li><a href=\"/{p.Id}\"><span class=\"id\">{p.Id}</span> {E(p.About)}</a>\n" +
               $"<p><b>Built on:</b> {E(p.RuleNow)}</p>\n<p class=\"hint\">{who} {E(Rests(rest))}.</p>\n" +
               $"<form method=\"post\" action=\"/leave\"><input type=\"hidden\" name=\"token\" value=\"{token}\"><input type=\"hidden\" name=\"id\" value=\"{p.Id}\">" +
               $"<input type=\"hidden\" name=\"back\" value=\"check\"><button>Leave as is</button> <a href=\"/{p.Id}#overturn\">Overturn</a></form></li>\n";
    }

    static string GuessRow(Item i, (string Id, string File, List<string> L) f, (int Specs, int Versions, int Users) rest, string token) =>
        $"<li><a href=\"/{f.Id}\"><span class=\"id\">{f.Id}</span> {E(i.Title)}</a>\n" +
        $"<p class=\"hint\">A guess made while building, by {E(T.Get(f.L, "BY") ?? "")}. It is built on until you decide. {E(Rests(rest))}.</p>\n" +
        $"<form method=\"post\" action=\"/flag\"><input type=\"hidden\" name=\"token\" value=\"{token}\"><input type=\"hidden\" name=\"id\" value=\"{f.Id}\">" +
        "<input type=\"hidden\" name=\"back\" value=\"check\"><button name=\"decided\" value=\"confirmed\">The guess is right</button> " +
        "<button name=\"decided\" value=\"overturned\" class=\"quiet\">It is wrong: build that piece again</button></form></li>\n";
}
