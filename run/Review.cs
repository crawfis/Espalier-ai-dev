using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// The reviewer seat. A model that holds it reads the code of each system once the system has been tried on its
/// own, and the code of the whole application once that has been assembled and tried, as the programmer who
/// changes it next would. What it reports is an issue like any other: triage weighs it before anything is built
/// again from it. Nothing here judges the code, and nobody holds the seat unless roles.md says so.
/// </summary>
static class Review
{
    /// <summary>The seat a model holds to read the code.</summary>
    public const string Seat = "reviewer";
    /// <summary>
    /// The line of a system's spec, and of an assembled version's record, that says its code was read: which
    /// version, in which call, and how much was reported.
    /// </summary>
    public const string Read = "REVIEWED";
    /// <summary>The file in a call's folder that names what the call was given to read: the piece, and its version.</summary>
    public const string GivenFile = "review-given.txt";
    /// <summary>How many reports one reading may leave to be weighed.</summary>
    public const int MostReports = 5;

    /// <summary>The model that reads the code: the first in the seat. Null where nobody holds it.</summary>
    public static Model? Holder(App a) => a.SeatModels(Seat).FirstOrDefault();

    /// <summary>
    /// A system's code is read the first time the system has been tried on its own and nothing in it is being
    /// fixed, and again after its spec is written again. What changes in it for any other reason is read with the
    /// whole application.
    /// </summary>
    public static bool Due(Node system, List<Issue> issues) =>
        Flow.IsSystem(system) && system.State == "chosen" && T.Get(system.L, Read) == null && !Flow.NeedsTrial(system, issues);

    /// <summary>
    /// The assembled version whose code is still to be read as a whole: the one chosen now, once it has been
    /// examined, or else the build that was kept last. Null where there is none, or it was read.
    /// </summary>
    public static string? Assembled(App a) => Design.Assembled(a) is { } seen && !ReadWhole(a, seen.Version) ? seen.Version : null;

    static bool ReadWhole(App a, string version) =>
        a.FindNode("tree") is { } root && root.Versions().Any(v => $"{root.Piece}/{v.Name}" == version && T.Get(v.L, Read) != null);

    /// <summary>What was reported from this seat before, each with where it stands now.</summary>
    public static List<Issue> Reports(App a) => a.Issues().Where(i => i.ByReviewer).ToList();

    /// <summary>
    /// What the reviewer said becomes state. Each thing it reports is an issue that has not been weighed, on the
    /// piece it names, or on the system it read where it names none that exists. What it read is marked as read.
    /// </summary>
    public static string Took(App a, Job job, string rest, string callDir)
    {
        var reports = T.LabelAll(rest, "REPORT").SelectMany(x => x.Split('\n')).Select(T.OneLine).Where(x => x.Length > 0).ToList();
        if (reports.Count == 0) return "unusable: no REPORT line";
        var given = File.Exists(Path.Combine(callDir, GivenFile)) ? T.Read(Path.Combine(callDir, GivenFile)) : new List<string>();
        if (given.Count < 2 || a.FindNode(given[0]) is not { } n) return "unusable: what it was given to read is not known";
        bool whole = n.Key == "tree";
        string version = given[1], name = version.Split('/')[^1];
        // A version's record for the whole application, the spec for a system.
        var record = whole ? T.Read(n.VersionFile(name)) : n.L;
        if (whole && record.Count == 0) return $"ok (set aside: there is no version {version} any more)";
        if (T.Get(record, Read) != null) return "ok (set aside: this was read already)";

        reports = reports.Where(x => x.TrimEnd('.').ToUpperInvariant() is not ("NONE" or "NOTHING")).ToList();
        int over = Math.Max(0, reports.Count - MostReports);
        string by = $"{Seat} on {n.Piece}";
        var made = new List<string>();
        foreach (string report in reports.Take(MostReports))
        {
            // "the piece | what is wrong, and where | what to change" is kept as sentences a person reads.
            var parts = report.Split('|').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            string named = parts.Count >= 2 ? Regex.Replace(parts[0].Trim('`', '.'), @"/v\d+$", "") : "";
            var on = new List<string>();
            if (named.Length > 0 && a.FindNode(named) is { IsAlt: false } at && at.Key != "tree") on.Add(at.Piece);
            else if (!whole) on.Add(n.Piece);
            var said = parts.Count >= 2 ? parts.Skip(1).Select(p => p.TrimEnd('.')).ToList() : parts;
            string words = said.Count >= 2 ? $"{said[0]}. To mend it: {string.Join(". ", said.Skip(1))}." : string.Join(". ", said) + ".";
            made.Add(a.NewIssue(words, by, named, on, version, "").Id);
        }
        string call = Path.GetFileName(callDir.TrimEnd(Path.DirectorySeparatorChar, '/'));
        string mark = $"{version} {call} reports {made.Count}";
        if (whole)
        {
            T.Set(record, Read, mark);
            n.WriteVersion(name, record);
        }
        else n.Set(Read, mark);
        return made.Count == 0 ? "ok (nothing to report)"
            : $"ok ({made.Count} reported, to be weighed: {string.Join(", ", made)}{(over > 0 ? $"; {over} more were left out, since {MostReports} is the most for one reading" : "")})";
    }
}
