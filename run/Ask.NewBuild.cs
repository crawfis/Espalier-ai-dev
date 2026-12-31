namespace Espalier;

/// <summary>
/// Beside the build to try: what has been built since it was made, and the way to have a new one made. Once a build is
/// kept, the pieces are mended one by one and the build stays as it was, so without this a person sees an old build and
/// no word of why.
/// </summary>
static partial class Ask
{
    /// <summary>How many names of pieces are written out before the rest is counted.</summary>
    const int PiecesNamed = 6;

    /// <summary>The pieces built again since the build to try, in a sentence. Empty where there is none.</summary>
    static string BuiltSince(App a)
    {
        var since = NewBuild.Since(a);
        if (since.Count == 0) return "";
        string names = string.Join(", ", since.Take(PiecesNamed).Select(p => LinkedName(a, p))) + (since.Count > PiecesNamed ? $", and {since.Count - PiecesNamed} more" : "");
        return $"{Count(since.Count, "piece")} {(since.Count == 1 ? "has" : "have")} been built again since, and this build does not hold {(since.Count == 1 ? "it" : "them")}: {names}.";
    }

    /// <summary>
    /// What stands between the build to try and the pieces as they are now, and what a person can do about it: ask for a
    /// new build, or take that back. Empty where the build holds everything that is built.
    /// </summary>
    /// <param name="back">The view the person comes back to.</param>
    static string NewBuildPart(App a, PageRuns r, string token, string back)
    {
        if (Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root) return "";
        string since = BuiltSince(a);
        string building = Building(a, r).Do;
        if (NewBuild.Asked(a) is { } asked)
        {
            string stands = NewBuild.Newer(a) is { } newer ? $"{E(newer)} has been put together and is being examined. It is shown here once nothing is left to fix in it."
                : root.State == "building" ? "It is being put together now."
                : building == "start" ? "Nothing is being built, so it is not being made. Start building, at the top of the page."
                : building == "resume" ? "Building is paused. It is made once building goes on and the work in hand is done."
                : "It is made once the work in hand is done: the whole application is put together from the pieces as they are now, and examined.";
            // Where one is made whenever pieces have changed, taking it back would only have it asked for again.
            bool always = asked.By == NewBuild.BySetting && NewBuild.Setting(a).Kind == "quiet";
            return $"<div id=\"new-build\"><p><b>A new build is asked for</b>{(asked.At.Length > 0 ? $", {E(When(asked.At))} by {E(asked.By)}" : "")}. {stands}</p>\n" +
                   (since.Length > 0 ? $"<p class=\"hint\">{since}</p>\n" : "") +
                   (always ? "" : $"<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "nobuild"), ("at", back))}<button class=\"quiet\">Do not make it</button></form>") + "</div>\n";
        }
        if (NewBuild.Newer(a) is { } later)
            return $"<div id=\"new-build\"><p>A later build, <a href=\"/try?build={E(later.Split('/')[^1])}\">{E(later)}</a>, has been put together and is not kept yet: it is being examined, or what was found in it is being fixed.</p></div>\n";
        if (!NewBuild.SomethingToMake(a)) return "";
        string what = since.Length > 0 ? since : "The application has changed since this build, and has not been put together again.";
        string then = building == "start" ? $"Building starts for it, and pauses once the new build is kept. While you are away, {E(Deciding(a))}."
            : "It is made once the work in hand is done, before the issues kept for later.";
        var when = NewBuild.Setting(a);
        return $"<div id=\"new-build\"><p>{what} The pieces are mended one by one, and a new build is made {(when.Kind == "asked" ? "only when you ask for one" : E(when.Says))}.</p>\n" +
               $"<details class=\"again\"><summary>Make a new build</summary>\n<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "newbuild"), ("at", back))}\n" +
               $"<p class=\"hint\">The whole application is put together from the pieces as they are now, and examined whole. It is the longest step there is. {then}</p>\n" +
               "<button>Make a new build</button></form></details></div>\n";
    }

    /// <summary>
    /// When new builds are made, and the way to change it: only when the person asks, whenever pieces have been built
    /// again, after so many hours, or at a time of day. Shown wherever a build has been kept.
    /// </summary>
    static string NewBuildsSetting(App a, string token, string back)
    {
        if (Flow.LatestKept(a) == null) return "";
        var now = NewBuild.Setting(a);
        string Tick(string kind) => now.Kind == kind ? " checked" : "";
        string hours = now.Kind == "every" ? now.Every.TotalHours.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "3";
        string time = now.Kind == "at" ? now.At.ToString("hh\\:mm") : "02:00";
        return $"<details class=\"again\" id=\"new-builds\"><summary>New builds are made {E(now.Says)}</summary>\n<form method=\"post\" action=\"/work\">{Hidden(token, ("do", "builds"), ("at", back))}\n" +
               "<fieldset><legend>Make a new build</legend>\n" +
               $"<label><input type=\"radio\" name=\"when\" value=\"asked\"{Tick("asked")}> <span>only when I ask</span></label>\n" +
               $"<label><input type=\"radio\" name=\"when\" value=\"quiet\"{Tick("quiet")}> <span>whenever pieces have been built again and the work in hand is done</span></label>\n" +
               $"<label><input type=\"radio\" name=\"when\" value=\"every\"{Tick("every")}> <span>every <input type=\"number\" name=\"hours\" min=\"1\" max=\"168\" step=\"any\" style=\"width:4.5rem\" value=\"{hours}\" aria-label=\"Every how many hours\"> hours</span></label>\n" +
               $"<label><input type=\"radio\" name=\"when\" value=\"at\"{Tick("at")}> <span>each day at <input type=\"time\" name=\"time\" value=\"{time}\" aria-label=\"The time of day\"></span></label>\n</fieldset>\n" +
               "<p class=\"hint\">One is made only where pieces have been built again since the last, and only while building is going. " +
               "Each is the longest step there is: the whole application is put together and examined, and the issues kept for later wait for it.</p>\n<button>Keep it</button></form></details>\n";
    }

    /// <summary>Why the application itself is not being assembled, for the views that say what waits. It links to where a new build is asked for.</summary>
    static string NewBuildNote(App a)
    {
        string build = Flow.LatestKept(a)?.Version ?? "The last build";
        if (NewBuild.Asked(a) != null) return $"{E(build)} is the latest whole build. A new one is asked for, and is made once the work in hand is done.";
        string since = BuiltSince(a);
        return $"{E(build)} is the latest whole build. {(since.Length > 0 ? since + " " : "")}A new one is made when you ask for it: <a href=\"/now#new-build\">Make a new build</a>.";
    }
}
