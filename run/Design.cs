using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// The designer seat. A model that holds it writes how the application's screens are to look, before anything is
/// built, and looks at whole screens once the application is assembled and examined. What it finds weak is a report
/// that waits for an owner, as a report from a person who is not an owner does: nothing is built from it until an
/// owner takes it up. Nothing here judges, and nobody holds the seat unless roles.md says so.
/// </summary>
static class Design
{
    /// <summary>The seat a model holds to write the design and to look at whole screens.</summary>
    public const string Seat = "designer";
    /// <summary>The file that holds the design: what every piece that shows something is built to.</summary>
    public const string FileName = "design.md";
    /// <summary>The line that says a model wrote the design and the owner has not saved it since.</summary>
    public const string Written = "WRITTEN BY";
    /// <summary>The line the file holds in place of a design, where the designer said that nothing is shown on a screen.</summary>
    public const string Nothing = "NOTHING TO DESIGN";
    /// <summary>The line of an assembled version's record that says the designer looked at it, in which call, and how much it reported.</summary>
    public const string Saw = "DESIGNER SAW";
    /// <summary>The two things the seat is called for: to write the design, and to look at an assembled version.</summary>
    public const string Write = "design", Review = "review";
    /// <summary>The file in a call's folder that names the version and the evidence the call was given to look at.</summary>
    public const string GivenFile = "design-given.txt";
    /// <summary>How many reports one look at the application may leave for the owner.</summary>
    public const int MostReports = 5;

    /// <summary>The model that writes the design: the first in the seat.</summary>
    public static Model? Holder(App a) => a.SeatModels(Seat).FirstOrDefault();

    /// <summary>
    /// The model that looks at whole screens: the last in the seat. Where the seat holds two, what was built to one
    /// model's design is looked at by the other, so that no model checks its own work alone.
    /// </summary>
    public static Model? Looker(App a) => a.SeatModels(Seat).LastOrDefault();

    /// <summary>Whether a model's design is older than the rubric it was written from, so that the two may disagree.</summary>
    public static bool BehindRubric(App a) => Has(a) && WrittenBy(a) != null && a.Has(Looks.RubricFile)
        && System.IO.File.GetLastWriteTimeUtc(a.Rel(Looks.RubricFile)) > System.IO.File.GetLastWriteTimeUtc(a.Rel(FileName));

    static List<string> Lines(App a) => a.Has(FileName) ? T.Read(a.Rel(FileName)) : new();

    /// <summary>Who wrote the design, where the owner has not saved it since.</summary>
    public static string? WrittenBy(App a) => T.Get(Lines(a), Written);

    /// <summary>Why there is nothing to design, where the designer said that nothing is shown on a screen.</summary>
    public static string? NothingBecause(App a) => T.Get(Lines(a), Nothing);

    /// <summary>The design as a person reads and writes it: without the lines that say who wrote it.</summary>
    public static string Text(App a) => Body(string.Join("\n", Lines(a)));

    static string Body(string text) =>
        string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Where(l => !l.StartsWith(Written + ":") && !l.StartsWith(Nothing + ":"))).Trim();

    /// <summary>Whether there is a design to build to.</summary>
    public static bool Has(App a) => Text(a).Length > 0;

    /// <summary>Whether the owner made the design their own, so that no model writes over it.</summary>
    static bool Owners(App a) => a.Has(FileName) && WrittenBy(a) == null;

    /// <summary>A model's design is kept where the owner has none of their own. It says who wrote it.</summary>
    public static bool Take(App a, string text, string model)
    {
        string body = Body(text);
        if (Owners(a) || body.Length == 0) return false;
        T.WriteText(a.Rel(FileName), $"{Written}: {model}, {DateTime.Now:yyyy-MM-dd}. It is a model's until the owner saves it.\n\n{body}\n");
        return true;
    }

    /// <summary>The designer said that nothing here is shown on a screen. That is kept, so that it is not asked again.</summary>
    static bool TakeNothing(App a, string why, string model)
    {
        if (Owners(a) || Has(a)) return false;
        T.WriteText(a.Rel(FileName), $"{Written}: {model}, {DateTime.Now:yyyy-MM-dd}.\n{Nothing}: {T.OneLine(why)}\n");
        return true;
    }

    /// <summary>The owner writes the design, or writes it over. From then on it is theirs, whoever wrote it first.</summary>
    public static string Save(App a, string text, string by)
    {
        text = Body(text);
        if (text.Length == 0) throw new EspalierError("Write the design first. To have none, delete the file. Nothing was changed.");
        using (a.Lock())
        {
            bool was = Has(a);
            T.WriteText(a.Rel(FileName), text + "\n");
            a.Ledger("owner", by, "app", FileName, 0, was ? "changed the design" : "wrote the design");
            return "Saved. It is yours now, and no model writes over it. Whatever is built from now on is given it. What is built already stays as it is until you have it built again.";
        }
    }

    /// <summary>
    /// The assembled version there is to look at, and the evidence of its trial: the one chosen now, once it has been
    /// examined, or else the build that was kept last. Null where no assembled version has been examined.
    /// </summary>
    public static (string Version, string Evidence)? Assembled(App a)
    {
        if (a.FindNode("tree") is not { } root) return null;
        if (root is { State: "chosen", Chosen: { Length: > 0 } chosen } && (T.Get(root.L, "EXAMINED") ?? "") is var examined && examined.StartsWith(chosen + " "))
            return (chosen, examined[(chosen.Length + 1)..].Split(' ')[0]);
        foreach (var v in root.Versions().OrderByDescending(v => Node.VersionNumber(v.Name)))
            if (T.Get(v.L, Flow.Kept) is { } kept && Regex.Match(kept, @"\bE\d{4}\b") is { Success: true } m) return ($"{root.Piece}/{v.Name}", m.Value);
        return null;
    }

    /// <summary>Whether the designer has looked at an assembled version.</summary>
    public static bool Looked(App a, string version) =>
        a.FindNode("tree") is { } root && root.Versions().Any(v => $"{root.Piece}/{v.Name}" == version && T.Get(v.L, Saw) != null);

    /// <summary>What the designer reported before, each with where it stands now.</summary>
    public static List<Issue> Reports(App a) => a.Issues().Where(i => i.ByDesigner).ToList();

    /// <summary>
    /// What the designer said becomes state. A design is kept where the owner has none of their own. Each thing it found
    /// weak in an assembled version is a report for an owner to take up or drop, and the version is marked as looked at.
    /// </summary>
    /// <param name="wrote">Whether the reply held a design that was taken.</param>
    public static string Took(App a, Job job, string rest, string callDir, bool wrote)
    {
        if (job.Variant != Review)
        {
            string covers = T.OneLine(T.Label(rest, "DESIGN FOR"));
            if (wrote) return "ok (the design is written)";
            if (Owners(a)) return "ok (set aside: the owner has a design of their own)";
            if (covers.StartsWith("NONE", StringComparison.OrdinalIgnoreCase))
                return TakeNothing(a, covers.Length > 4 ? covers[4..].TrimStart(':', ',', '.', ' ', '-') : "it did not say why", job.Model)
                    ? "ok (nothing here is shown on a screen, so there is no design)" : "ok (set aside: there is a design already)";
            return $"unusable: no {FileName} in the reply, and no DESIGN FOR: NONE line";
        }
        var reports = T.LabelAll(rest, "REPORT").SelectMany(x => x.Split('\n')).Select(T.OneLine).Where(x => x.Length > 0).ToList();
        if (reports.Count == 0) return "unusable: no REPORT line";
        var given = System.IO.File.Exists(Path.Combine(callDir, GivenFile)) ? T.Read(Path.Combine(callDir, GivenFile)) : new List<string>();
        if (given.Count < 2 || a.FindNode("tree") is not { } root) return "unusable: what it was given to look at is not known";
        string version = given[0], evidence = given[1];
        if (Looked(a, version)) return "ok (set aside: this version was looked at already)";
        string name = version.Split('/')[^1];
        var record = T.Read(root.VersionFile(name));
        if (record.Count == 0) return $"ok (set aside: there is no version {version} any more)";
        reports = reports.Where(x => x.TrimEnd('.').ToUpperInvariant() is not ("NONE" or "NOTHING")).ToList();
        int over = Math.Max(0, reports.Count - MostReports);
        string by = $"{Seat} ({job.Model}, {DateTime.Now:yyyy-MM-dd})";
        var made = new List<string>();
        foreach (string report in reports.Take(MostReports))
        {
            // "where | what is weak | what would mend it | the picture" is kept as sentences a person reads.
            var parts = report.Split('|').Select(p => p.Trim().TrimEnd('.')).Where(p => p.Length > 0).ToList();
            string words = parts.Count >= 3 ? $"{parts[0]}: {parts[1]}. To mend it: {parts[2]}.{(parts.Count > 3 ? $" Seen in {string.Join(", ", parts.Skip(3))}." : "")}" : string.Join(": ", parts) + ".";
            made.Add(a.NewIssue(words, by, "", Array.Empty<string>(), version, evidence, "reported",
                $"the designer ({job.Model}) saw it in the pictures of {version}. An owner takes it up or drops it. Until then nothing waits on it, and nothing is built from it.").Id);
        }
        T.Set(record, Saw, $"{T.Now()} : {Path.GetFileName(callDir.TrimEnd(Path.DirectorySeparatorChar, '/'))} : {(made.Count == 0 ? "nothing reported" : string.Join(", ", made))}");
        root.WriteVersion(name, record);
        return made.Count == 0 ? "ok (nothing to report)"
            : $"ok ({made.Count} reported for the owner to take up or drop: {string.Join(", ", made)}{(over > 0 ? $"; {over} more were left out, since {MostReports} is the most for one look" : "")})";
    }
}
