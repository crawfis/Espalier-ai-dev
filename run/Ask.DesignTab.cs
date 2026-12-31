using System.Text;

namespace Espalier;

/// <summary>
/// Designer: everything of the designer seat in one place. Who holds it, the questions about how the application looks,
/// the design, and what the seat reported from the whole screens.
/// </summary>
static partial class Ask
{
    static string DesignerView(App a, string token, PageRuns r, string? said = null, string? problem = null, string? design = null)
    {
        var sb = new StringBuilder("<h1>Designer</h1>\n<p class=\"stage\">How the application looks and feels on a screen: what was asked about it, " +
                                   "how its screens are to look, and what was found weak in them.</p>\n<div class=\"cards\">\n");

        // ---- who holds the seat ----
        var models = Design.Writers(a).Select(m => m.Name).ToList();
        var people = a.SeatPeople(Design.Seat);
        string Named(IEnumerable<string> names) => string.Join(" and ", names.Select(n => $"<b>{E(n)}</b>"));
        sb.Append("<section class=\"card wide\"><h2>Who holds the seat</h2>\n<p>" +
            (models.Count > 0 && people.Count > 0
                ? $"{Named(models)}, and {Named(people)}. A question about how something looks is put to {Named(people)}. The design and the look at whole screens are left to {(models.Count > 1 ? "the models" : "the model")}."
                : people.Count > 0 ? $"{Named(people)}. A question about how something looks is put to {(people.Count > 1 ? "them" : "that person")}."
                : models.Count > 0 ? $"{Named(models)}. A question about how something looks is answered in your place, and you can overturn the answer."
                : "Nobody, so a question about how something looks comes to you. To give the seat to a model or to a person, add a line such as " +
                  "<code>designer: &lt;a model or a name&gt;</code> under <a href=\"/files/roles\">Files, Roles</a>.") + "</p>\n</section>\n");

        // ---- the questions ----
        var points = a.Points().Where(p => p.For == Design.Seat && !p.ReadsBack).ToList();
        var items = Items(a).Where(i => points.Any(p => p.Id == i.Id)).ToList();
        var inPlace = points.Where(p => !p.Dropped && p.Answers.LastOrDefault() is { ByDesigner: true }).Select(p => p.Id).ToHashSet();
        var waits = items.Where(i => i.Waits).ToList();
        var answered = items.Where(i => !i.Waits && inPlace.Contains(i.Id)).ToList();
        var others = items.Where(i => !i.Waits && !inPlace.Contains(i.Id)).ToList();
        var titles = Groups.ToDictionary(g => g.Key, g => g.Title);
        string Line(Item i) => $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span>{E(i.Title)}</a><br><span class=\"hint\">" +
                               E(titles[i.Group] + (i.Note.Length > 0 ? $": {i.Note}" : "")) + "</span></li>";
        void Questions(string title, List<Item> list, string? none = null)
        {
            if (list.Count == 0 && none == null) return;
            sb.Append($"<section class=\"card wide\"><h2>{title}</h2>\n" + (list.Count > 0 ? $"<ul>{string.Join("", list.Select(Line))}</ul>\n" : $"<p>{none}</p>\n") + "</section>\n");
        }
        Questions("Questions that wait", waits, "No question about how it looks waits for anyone.");
        Questions("Answered in your place", answered);
        Questions("The other questions about how it looks", others);

        // ---- the design ----
        sb.Append(DesignCard(a, token, design));

        // ---- what was reported ----
        var reports = Design.Reports(a);
        sb.Append("<section class=\"card wide\"><h2>What the designer reported</h2>\n");
        if (reports.Count == 0)
            sb.Append("<p>Nothing yet. A model in the seat looks at the whole screens of each assembled build, once it has been tried.</p>\n");
        foreach (var (title, its) in new[]
        {
            ("Waiting for the owner", reports.Where(i => i.Reported).ToList()),
            ("Taken up", reports.Where(i => !i.Reported && i.State != "dropped").ToList()),
            ("Dropped", reports.Where(i => i.State == "dropped").ToList()),
        })
            if (its.Count > 0)
                sb.Append($"<h3>{title}</h3>\n<ul>{string.Join("", its.Select(i => $"<li><a href=\"/{i.Id}\"><span class=\"id\">{i.Id}</span>{E(i.About)}</a></li>"))}</ul>\n");
        sb.Append("</section>\n</div>\n");
        return Shell(a, r, "designer", "Designer", sb.ToString(), said, problem);
    }
}
