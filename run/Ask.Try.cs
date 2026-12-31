using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

static partial class Ask
{
    /// <summary>
    /// The view where a person tries a build: started and checked from here, gone through by the frame's walk-throughs,
    /// then accepted, or an issue reported in it.
    /// </summary>
    static string TryView(App a, string token, PageRuns r, string build, string? said = null, string? problem = null, Func<string, string>? given = null)
    {
        var builds = Tryout.Builds(a);
        var sb = new StringBuilder("<h1>Try it</h1>\n");
        if (builds.Count == 0)
        {
            sb.Append("<p>There is nothing to try yet. Once every system is built, the application is assembled, and it can be started from here. " +
                      "<a href=\"/pieces/\">What is built so far</a>, and <a href=\"/running\">what is ready next</a>.</p>\n");
            return Shell(a, r, "try", "Try it", sb.ToString(), said, problem);
        }
        string kept = Flow.LatestKept(a)?.Version.Split('/')[^1] ?? "";
        string name = builds.Any(b => b.Name == build) ? build : kept.Length > 0 ? kept : builds[0].Name;
        var (_, record) = builds.First(b => b.Name == name);
        string Stands(List<string> l) => T.Get(l, Flow.Accepted) != null ? "accepted" : T.Get(l, Flow.Kept) != null ? "kept: it was examined and nothing was left to fix" : "assembled, and not kept yet: something may still be wrong with it";
        sb.Append($"<p class=\"stage\"><b>{E(a.Name)} {E(name)}</b> · {Stands(record)} · built {E(When(new DateTimeOffset(a.FindNode("tree")!.BuiltAt(name)).ToLocalTime().ToString("o")))}</p>\n");
        // What the pieces have that this build does not, and the way to a new one.
        if (name == kept) sb.Append(NewBuildPart(a, r, token, "/try"));
        if (builds.Count > 1)
            sb.Append("<p class=\"hint\">Other builds: " + string.Join(" · ", builds.Where(b => b.Name != name).Take(8).Select(b => $"<a href=\"/try?build={E(b.Name)}\">{E(b.Name)}</a>{(b.Name == kept ? " (the latest kept)" : "")}")) + "</p>\n");

        // Starting it.
        var c = Tryout.CommandsFor(a, name);
        // Someone elsewhere reaches a build that runs on this computer only at the address its owner passed on for it.
        string opens = From == null ? c.Opens : c.Opens.Length > 0 ? People.BuildAt(a) : "";
        string of = Hidden(token, ("version", name));
        sb.Append("<section class=\"focus\">\n<h2>Start it</h2>\n");
        if (r.Trying is { } t && t.Version == name)
            sb.Append($"<p class=\"banner done\">{(t.There() ? $"{(t.What == "test" ? "Its checks were started" : t.What == "build" ? "Building it was started" : "It was started")} at {E(When(t.At.ToString("o")))}, in a window of its own. What it says is there." : $"The window opened at {E(When(t.At.ToString("o")))} is closed.")}" +
                      (t.What == "start" && opens.Length > 0 && t.There() ? $" <a href=\"{E(opens)}\" target=\"_blank\" rel=\"noopener\">Open {E(opens)}</a> <span class=\"hint\" data-opens=\"{E(opens)}\">It is not up yet.</span>"
                       : t.What == "start" && c.Opens.Length > 0 && t.There() ? " It opens at an address on the computer it runs on, and that address is not passed on to where you are." : "") + "</p>\n");
        bool can = Tryout.CanTake(a, name);
        // Someone elsewhere is told where a build is reached once it is started at the computer, whoever starts it there.
        if (From != null && opens.Length > 0 && !(r.Trying is { } theirs && theirs.Version == name && theirs.There()))
            sb.Append($"<p>Once it is started on the computer this page runs on, it is reached from where you are at <a href=\"{E(opens)}\" target=\"_blank\" rel=\"noopener\">{E(opens)}</a>.</p>\n");
        if (!can) sb.Append("<p>Its code is no longer there: it was not committed, and the pieces have been built again since. A later build can be tried.</p>\n");
        else if (c.Any)
        {
            string Line(string what, string command) => command.Length > 0 ? $"<dt>{what}</dt><dd><code>{E(command)}</code></dd>\n" : "";
            sb.Append($"<form method=\"post\" action=\"/build\">{of}\n" +
                      (c.Start.Length > 0 ? "<button name=\"what\" value=\"start\">Start it</button> " : "") +
                      (c.Test.Length > 0 ? "<button name=\"what\" value=\"test\" class=\"quiet\">Run its checks</button> " : "") +
                      (c.Start.Length + c.Test.Length == 0 ? "<button name=\"what\" value=\"build\">Build it</button>" : "") + "</form>\n" +
                      $"<dl class=\"record\">\n{Line("First", c.Build)}{Line("To start it", c.Start)}{Line("To check it", c.Test)}{Line("It opens at", From == null || c.Opens.Length == 0 ? c.Opens : opens.Length > 0 ? opens : c.Opens + " on the computer it runs on")}</dl>\n" +
                      $"<p class=\"hint\">These are run {(From == null ? "on this computer as you" : "on the computer this page runs on")}, as {E(c.From)} gave them, in a copy of the build. A window opens {(From == null ? "" : "there ")}and shows what they say. " +
                      (T.Get(record, Node.Commit) is { } sha ? $"The copy is made from commit <code>{E(sha[..Math.Min(12, sha.Length)])}</code>, so work on the pieces does not change it." : "This build was not committed, so the copy is made from the pieces as they are now.") + "</p>\n");
        }
        else
        {
            string outfit = T.Read(a.Rel("outfit.md")).FirstOrDefault(l => l.Contains("Built and run with", StringComparison.OrdinalIgnoreCase)) ?? "";
            sb.Append("<p>Nothing says how to start it yet: this build is from before its builder was asked. Give the commands below once, and they are used from then on. The next build says it itself.</p>\n" +
                      Record(new (string, string?)[] { ("How it is built and run, by the outfit", Inline(a, outfit.Trim().TrimStart('-').Trim())), ("What its builder ran", Inline(a, Short(T.Get(record, "RAN") ?? "", 600))) }));
        }
        string Now(string field, string value) => E(given?.Invoke(field) is { Length: > 0 } v ? v : value);
        if (can)
            sb.Append($"<details class=\"again\"{(c.Any && given == null ? "" : " open")}><summary>{(c.Any ? "Change the commands" : "Give the commands")}</summary>\n<form method=\"post\" action=\"/commands\" class=\"setup\">{of}\n" +
                      $"<p><label for=\"cb\"><b>To build it</b></label><input id=\"cb\" name=\"tobuild\" value=\"{Now("tobuild", c.Build)}\"></p>\n" +
                      $"<p><label for=\"cs\"><b>To start it</b></label><input id=\"cs\" name=\"tostart\" value=\"{Now("tostart", c.Start)}\"></p>\n" +
                      $"<p><label for=\"ct\"><b>To check it</b></label><input id=\"ct\" name=\"totest\" value=\"{Now("totest", c.Test)}\"></p>\n" +
                      $"<p><label for=\"co\"><b>The address it opens at</b></label><input id=\"co\" name=\"opens\" value=\"{Now("opens", c.Opens)}\" placeholder=\"only where it is used in a browser: http://localhost:5000\"></p>\n" +
                      $"<p class=\"hint\">One command line each, as you would type it in the build's folder. They are kept in <code>{E(a.Rel(Tryout.OwnFile))}</code> and stand before what a builder says. Leave all of them empty to go back to the builder's.</p>\n<button>Keep these</button></form></details>\n");
        sb.Append("</section>\n");

        // Going through it.
        var walks = Tryout.Walks(a);
        var tried = Tryout.Said(record);
        if (walks.Count > 0)
        {
            // A walk-through works where everyone who tried it says so, and does not where anyone says it does not.
            bool Fails(int n) => tried.TryGetValue(n, out var s) && s.Any(x => !x.Works);
            int works = walks.Count(w => tried.ContainsKey(w.Number) && !Fails(w.Number)), not = walks.Count(w => Fails(w.Number));
            sb.Append($"<section class=\"focus\">\n<h2>Go through it</h2>\n<p class=\"hint\">What the frame says you can do with it, and what you then see. Do each one and say how it went. {(works + not == 0 ? "None is tried yet." : $"{works} of {walks.Count} work{(works == 1 ? "s" : "")}{(not > 0 ? $", and {not} {(not == 1 ? "does" : "do")} not" : "")}.")}</p>\n<ol class=\"walks\">\n");
            foreach (var w in walks)
            {
                var its = tried.GetValueOrDefault(w.Number) ?? new();
                sb.Append($"<li id=\"walk-{w.Number}\"{(its.Count == 0 ? "" : Fails(w.Number) ? " class=\"not\"" : " class=\"works\"")}><p><span class=\"id\">{w.Number}</span> {Inline(a, w.Text)}</p>\n" +
                          string.Join("", its.Select(s => $"<p class=\"hint\"><b>{(s.Works ? "It works" : "It does not")}</b>, {Inline(a, Clock.Replace(s.Said, m => When(m.Value)))}</p>\n")) +
                          $"<form method=\"post\" action=\"/tried\">{Hidden(token, ("version", name), ("n", w.Number.ToString()))}<button name=\"how\" value=\"works\" class=\"quiet\">It works</button>\n" +
                          $"<details class=\"again\"><summary>It does not</summary>\n<textarea name=\"words\" rows=\"2\" placeholder=\"What happened instead, in your own words.\"></textarea>\n<button name=\"how\" value=\"not\">Report it</button></details></form></li>\n");
            }
            sb.Append("</ol>\n</section>\n");
        }

        // Ending with it.
        bool accepted = T.Get(record, Flow.Accepted) != null;
        sb.Append($"<section class=\"focus\">\n<h2>What you say of it</h2>\n" + (accepted ? $"<p>Accepted: {Inline(a, Clock.Replace(T.Get(record, Flow.Accepted)!, m => When(m.Value)))}</p>\n" :
                  $"<form method=\"post\" action=\"/accept\">{Hidden(token, ("version", name), ("back", "try"))}\n<textarea name=\"words\" rows=\"2\" placeholder=\"What you say of it, in your own words. Optional.\"></textarea>\n" +
                  "<button>Accept this build</button> <span class=\"hint\">It marks a build you have tried. Nothing stops, and nothing is frozen.</span>\n</form>\n") +
                  $"<details class=\"again\"><summary>Report an issue you found</summary>\n{ReportForm(token, "", "")}</details>\n");
        string examined = T.Get(a.FindNode("tree")!.L, "EXAMINED") ?? "";
        if (examined.StartsWith($"{a.FindNode("tree")!.Piece}/{name} ") && Regex.Match(examined, @"\bE\d{4}\b") is { Success: true } e)
            sb.Append($"<p class=\"hint\">The examiner tried it before you: <a href=\"/evidence/{e.Value}\">what it ran and what came out</a>{E(RecordedCount(a, e.Value))}. " +
                      "<a href=\"/recordings\">Everything that was recorded of things that move</a>. <a href=\"/looks\">How it looks, piece by piece, and your verdict</a>.</p>\n");
        sb.Append("</section>\n");
        return Shell(a, r, "try", "Try it", sb.ToString(), said, problem);
    }

    /// <summary>What a person does on that view. Returns where the page goes next.</summary>
    static string ActOnBuild(App a, string path, Func<string, string> one, PageRuns r)
    {
        string name = one("version"), who = By ?? a.PeopleFor("owner").FirstOrDefault() ?? Environment.UserName;
        switch (path)
        {
            case "/commands":
                Tryout.SetCommands(a, one("tobuild"), one("tostart"), one("totest"), one("opens"), who);
                r.Told = "Recorded. They are used from now on.";
                break;
            case "/tried":
                r.Told = Tryout.Record(a, name, int.TryParse(one("n"), out var n) ? n : 0, one("how") == "works", one("words"), who, Standing(a));
                return $"/try?build={name}&done=APP.told#walk-{n}";
            default:
            {
                if (r.Trying is { } t && t.There()) throw new EspalierError($"{a.Name} {t.Version} is still open in its window. Close that window first.");
                var (going, type) = Tryout.Run(a, name, one("what") is "start" or "test" ? one("what") : "build");
                r.Trying = going;
                r.Told = going != null ? "A window was opened for it." : $"The page cannot open a window here. Type this in a console: {type}";
                break;
            }
        }
        return $"/try?build={name}&done=APP.told";
    }
}
