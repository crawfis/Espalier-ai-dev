using System.Text;

namespace Espalier;

/// <summary>The view an application opens on while nothing is written of what it is to be.</summary>
static partial class Ask
{
    /// <summary>
    /// A box for what is to be built. What is written there is the description, as if written in the
    /// file. Once the frame is written from it, the description is only added to, so that what was
    /// said, and when, is kept.
    /// </summary>
    static string StartView(App a, string token, PageRuns r, string? said = null, string? problem = null, string words = "")
    {
        var sb = new StringBuilder("<h1>Start</h1>\n");
        if (!Unstarted(a))
        {
            sb.Append("<p>What is to be built is written. <a href=\"/files/description\">Read it</a>. To add to it, or to change course, " +
                      "say something about the whole thing on <a href=\"/decisions\">Decisions</a>.</p>\n");
            return Shell(a, r, "start", "Start", sb.ToString(), said, problem);
        }
        bool framer = r.Roles && (r.Only()?.Contains("framer") ?? true);
        string next = framer ? "The framer starts from it as soon as it is recorded, and its questions appear here after several minutes."
            : r.Beside ? "The run going in another console starts from it."
            : "This page runs nothing as it was opened. Once it is recorded, start the framer under Running, or with espalier run.";
        sb.Append("<div class=\"doc\">\n<p>Write what you want built, in your own words. What it is for and who will use it matter most. " +
                  "Leave out how to build it: that is chosen later, and the choices that are yours come to you as questions.</p>\n" +
                  $"<form method=\"post\" action=\"/start\"><input type=\"hidden\" name=\"token\" value=\"{token}\">\n" +
                  $"<textarea name=\"words\" rows=\"14\" placeholder=\"What it is for, and who will use it.\">{E(words)}</textarea>\n" +
                  "<p><button>Start from this</button></p>\n</form>\n" +
                  $"<p class=\"hint\">{E(next)}</p>\n" + WhoStarts(a) +
                  $"<p class=\"hint\">It is kept in <code>{E(a.Rel("description.md"))}</code>, as if you had written it there, and writing it there works as well. " +
                  "Once the frame is written from it, it is added to and not rewritten. Before it starts, read <a href=\"/files/roles\">roles.md</a>: " +
                  "which model holds each role, and who answers which kind of question.</p>\n</div>\n");
        return Shell(a, r, "start", "Start", sb.ToString(), said, problem);
    }

    /// <summary>Which model is called first, by which tool, and any seat whose tool is not on this machine, before anything is started.</summary>
    static string WhoStarts(App a)
    {
        var here = Setup.Here(a.Machine);
        var gone = Holders(a).Where(h => a.Machine.Models.ContainsKey(h.Holder) && !here.Contains(h.Holder)).GroupBy(h => h.Holder).ToList();
        var first = a.SeatModels("framer").FirstOrDefault();
        return (first == null ? "<div class=\"banner problem\"><p>No model holds the framer's seat, so nothing can start. <a href=\"/files/roles\">Give it one</a>.</p></div>\n"
                   : $"<p class=\"hint\">The first call is to <b>{E(first.Name)}</b>, through the program <code>{E(first.Via)}</code> on this machine and the account it is signed in to.</p>\n") +
               string.Join("", gone.Select(g => $"<div class=\"banner problem\"><p><b>{E(g.Key)}</b> holds {E(string.Join(", ", g.Select(x => x.Seat)))}, and the program that runs it was not found on this machine. <a href=\"/files/roles\">Give {(g.Count() == 1 ? "that seat" : "those seats")} to another model</a>, or install it.</p></div>\n"));
    }
}
