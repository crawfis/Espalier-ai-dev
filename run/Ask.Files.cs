using System.Text;

namespace Espalier;

static partial class Ask
{
    /// <summary>The application's files a person reads, in the order they come to be: what each holds.</summary>
    static readonly (string Key, string File, string Title, string Holds)[] Kept =
    {
        ("description", "description.md", "Description", "What you want, in your own words, with what you have said since"),
        ("frame", "frame.md", "Frame", "What is being built and why"),
        ("survey", "survey.md", "Survey", "What the platform already provides for each need"),
        ("architecture", "architecture.md", "Architecture", "The layers, the systems in each, and what each system offers the others"),
        ("outfit", "outfit.md", "Outfit", "What the application is built with"),
        ("roles", "roles.md", "Roles", "Who holds each seat"),
        ("requests", "requests.md", "Requests", "Every open request to the platform, in full, to hand to whoever changes it"),
        ("board", "board.md", "Board", "What is waiting on whom, written again after every call"),
    };

    /// <summary>
    /// One of the application's files, drawn for reading, with the others listed beside it. A file that
    /// waits to be written again says why, and says so while it is being written.
    /// </summary>
    static string FilesView(App a, PageRuns r, string key)
    {
        var have = Kept.Where(k => a.Has(k.File)).ToList();
        if (key.Length == 0) key = have.Any(k => k.Key == "frame") ? "frame" : have.FirstOrDefault().Key ?? "description";
        var shown = Kept.FirstOrDefault(k => k.Key == key);
        var sb = new StringBuilder("<div class=\"two files\">\n<nav class=\"list\" aria-label=\"Files\"><ul>\n");
        foreach (var k in Kept)
            sb.Append(a.Has(k.File)
                ? $"<li><a href=\"/files/{k.Key}\"{(k.Key == key ? " class=\"cur\"" : "")}>{k.Title}<i>{E(k.File)}</i></a></li>\n"
                : $"<li class=\"none\"><span>{k.Title}<i>not written yet</i></span></li>\n");
        sb.Append("</ul></nav>\n<article class=\"doc\">\n");
        if (shown.Key == null)
            sb.Append($"<h1>No such file</h1>\n<p>There is no file called {E(key)} here.</p>\n");
        else if (!a.Has(shown.File))
            sb.Append($"<h1>{shown.Title}</h1>\n<p>{E(shown.Holds)}. It has not been written yet.</p>\n");
        else
        {
            sb.Append($"<h1>{shown.Title} <span class=\"hint\">{E(shown.File)}</span></h1>\n<p class=\"hint\">{E(shown.Holds)}. Last written {E(When(File.GetLastWriteTime(a.Rel(shown.File)).ToString("o")))}.</p>\n");
            // Why it waits to be written again, and whether that is going on now.
            var stale = key switch { "frame" => a.FrameStale(), "outfit" => a.OutfitStale(), "architecture" => a.ArchitectureStale(), _ => new List<string>() };
            string? writer = key switch { "frame" => "framer", "outfit" => "outfitter", "architecture" => "architect", _ => null };
            var now = writer == null ? null : a.Calls().LastOrDefault(c => c.Role == writer && c.Result == "running");
            if (now != null)
                sb.Append($"<div class=\"banner\"><p>Being written again now, by the {E(writer)} on {E(now.Model)}, for {Since(now.Started)}. <a href=\"/calls/{E(now.Folder)}\">The call</a></p></div>\n");
            if (stale.Count > 0)
                sb.Append("<div class=\"banner\"><p>" + (now == null ? "It waits to be written again, because:" : "Because:") + "</p><ul>" +
                          string.Join("", stale.Select(l => $"<li>{Linked(a, E(l))}</li>")) + "</ul></div>\n");
            if (key == "architecture" && a.Has("architecture.md"))
                sb.Append("<p><a href=\"/files/architecture.html\">The architecture in short, with a diagram of each shape</a>, on a page of its own.</p>\n");
            if (key == "description" && Unstarted(a))
                sb.Append("<p class=\"hint\">Nothing is written here yet. Write it on <a href=\"/start\">Start</a>, or in this file.</p>\n");
            else if (key == "description")
                sb.Append("<p class=\"hint\">To add to it, say something about the whole application on <a href=\"/decisions\">Decisions</a>. Your words are added here as you give them.</p>\n");
            string text = ReadShared(a.Rel(shown.File));
            const int most = 400_000;
            sb.Append(Md(a, text.Length > most ? text[..most] : text));
            if (text.Length > most) sb.Append($"<p class=\"hint\">Only its first {most / 1000} KB is shown. The whole is in <code>{E(a.Rel(shown.File))}</code>.</p>\n");
        }
        sb.Append("</article>\n</div>\n");
        return Shell(a, r, "files", shown.Title ?? "Files", sb.ToString());
    }
}
