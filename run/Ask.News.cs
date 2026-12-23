using System.Text;

namespace Espalier;

/// <summary>
/// What there is to tell a person of: each thing that waits on them, a build that was kept, and a call they started
/// that ended. Every page carries the whole list, and the browser shows what it has not shown before until it is
/// opened or put away.
/// </summary>
static partial class Ask
{
    /// <summary>One piece of news. The key changes when there is something new to say of the same thing.</summary>
    static string NewsLine(string key, string href, string text) => $"<a data-key=\"{E(key)}\" href=\"{E(href)}\">{E(text)}</a>\n";

    static string NewsList(App a, IEnumerable<Item> waits, PageRuns? r)
    {
        var sb = new StringBuilder("<div id=\"news-list\" hidden>\n");
        foreach (var i in waits)
        {
            string whose = i.For == "owner" ? "" : $" for the {SeatName(i.For)}";
            sb.Append(NewsLine($"{i.Id} {i.Group} {i.Round}", "/" + i.Id, i.Group switch
            {
                "asked" => $"{i.Id}, something is asked about your answer: ",
                "confirm" => $"{i.Id} is read back for you to confirm: ",
                "issue" => $"{i.Id}, an issue waits on you: ",
                _ => $"{i.Id}, a question{whose}: ",
            } + Short(i.Title, 110)));
        }
        if (Flow.LatestKept(a) is { } build)
            sb.Append(NewsLine($"build {build.Version}", "/try", $"A build is ready to try: {build.Version}"));
        if (r?.Said is { } said) sb.Append(NewsLine($"call {r.SaidAt}", "/running", "The call you started has ended. " + Short(said, 140)));
        return sb.Append("</div>\n").ToString();
    }
}
