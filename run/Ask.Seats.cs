using System.Text;

namespace Espalier;

/// <summary>Who each question is for. What waits is kept apart by seat, so that a person who holds one of them sees what is theirs.</summary>
static partial class Ask
{
    /// <summary>The order the seats are asked in: what it is, then how it is built, then how it looks, then any other, then the platform.</summary>
    static int SeatOrder(string seat) => seat switch { "owner" => 0, "tech-lead" => 1, Design.Seat => 2, "platform-maintainer" => 4, _ => 3 };

    static string SeatName(string seat) => seat.Replace('-', ' ');

    /// <summary>What a seat is asked, in a few words. Empty for one the application added itself: its name says it.</summary>
    static string SeatAsks(string seat) => seat switch
    {
        "owner" => "what it is to do, and for whom",
        "tech-lead" => "how it is built, and with what",
        Design.Seat => "how it looks and feels on a screen",
        "platform-maintainer" => "changes to the platform itself",
        _ => "",
    };

    /// <summary>A seat with who holds it: "For the tech lead: Roger".</summary>
    static string SeatTitle(App a, string seat) =>
        $"For the {SeatName(seat)}{(a.PeopleFor(seat) is { Count: > 0 } people ? ": " + string.Join(", ", people) : "")}";

    static List<string> SeatsIn(IEnumerable<Item> items) =>
        items.Select(i => i.For).Distinct().OrderBy(SeatOrder).ThenBy(s => s, StringComparer.Ordinal).ToList();

    /// <summary>
    /// The buttons that cut the list down to one seat, each with how many things wait on it. The browser remembers
    /// which one was pressed. Nothing where everything is for one seat.
    /// </summary>
    static string SeatPicker(List<Item> items, List<string> seats, HashSet<string> onHold)
    {
        if (seats.Count < 2) return "";
        int Waits(string seat) => items.Count(i => i.Waits && !onHold.Contains(i.Id) && (seat.Length == 0 || i.For == seat));
        string Button(string seat, string title) =>
            $"<button type=\"button\" value=\"{E(seat)}\" aria-pressed=\"{(seat.Length == 0 ? "true" : "false")}\"{(SeatAsks(seat) is { Length: > 0 } asks ? $" title=\"{E(asks)}\"" : "")}>{E(title)}{(Waits(seat) is > 0 and var n ? $" ({n})" : "")}</button>";
        return $"<div id=\"seats\" role=\"group\" aria-label=\"Whose questions to list\">{Button("", "Everyone")}{string.Join("", seats.Select(s => Button(s, SeatName(s))))}</div>\n";
    }

    /// <summary>What waits, as a card's list: a heading for each seat where there is more than one, and the first few of each.</summary>
    static string WaitingBySeat(App a, List<Item> waits, int most)
    {
        var titles = Groups.ToDictionary(g => g.Key, g => g.Title);
        var seats = SeatsIn(waits);
        // Something of every seat is shown, however many wait on the first.
        int each = Math.Max(2, most / Math.Max(1, seats.Count));
        var sb = new StringBuilder();
        foreach (string seat in seats)
        {
            var its = waits.Where(i => i.For == seat).ToList();
            if (seats.Count > 1)
                sb.Append($"<h3>{E(SeatTitle(a, seat))} <span class=\"n\">{its.Count}</span></h3>\n{(SeatAsks(seat) is { Length: > 0 } asks ? $"<p class=\"hint\">{E(char.ToUpperInvariant(asks[0]) + asks[1..])}</p>\n" : "")}");
            sb.Append("<ul>" + string.Join("", its.Take(seats.Count > 1 ? each : most).Select(i =>
                $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span>{E(i.Title)}</a><br><span class=\"hint\">{E(titles[i.Group])}</span></li>")) + "</ul>\n");
        }
        return sb.ToString();
    }
}
