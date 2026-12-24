using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// How the application looks and feels, which only its owner can say. The rubric names the qualities they want. A
/// verdict is what they said when they looked at the versions of a piece, in their own words. Nothing here judges.
/// </summary>
static class Looks
{
    /// <summary>The file that holds the qualities, one on a line.</summary>
    public const string RubricFile = "rubric.md";
    /// <summary>The line that says a model wrote the qualities and the owner has not yet made them their own.</summary>
    public const string Drafted = "DRAFTED BY";
    /// <summary>The file beside a piece's spec that holds every verdict on it, the oldest first.</summary>
    public const string VerdictsFile = "verdicts.md";

    /// <summary>One quality: its name, what is wanted, and what is not.</summary>
    public sealed record Quality(string Name, string Wanted, string Not);

    /// <summary>What the owner said of a piece's versions, once.</summary>
    public sealed record Verdict(int Number, string By, string On, string Chose, bool Again, List<string> Saw, string Words);

    public static bool HasRubric(App a) => Qualities(a).Count > 0;

    /// <summary>Who drafted the rubric, where the owner has not saved it since.</summary>
    public static string? DraftedBy(App a) => a.Has(RubricFile) ? T.Get(T.Read(a.Rel(RubricFile)), Drafted) : null;

    /// <summary>The rubric as a person reads and writes it: its lines without the one that says who drafted it.</summary>
    public static string RubricText(App a) => !a.Has(RubricFile) ? ""
        : string.Join("\n", T.Read(a.Rel(RubricFile)).Where(l => !l.StartsWith(Drafted + ":"))).Trim();

    public static List<Quality> Qualities(App a) => Qualities(RubricText(a));

    /// <summary>The qualities in a text: every line that is not a heading or a note, as "name: wanted | not wanted".</summary>
    public static List<Quality> Qualities(string text)
    {
        var found = new List<Quality>();
        foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            string l = Regex.Replace(raw.Trim(), @"^[-*]\s+", "");
            if (l.Length == 0 || l[0] is '#' or '>') continue;
            int colon = l.IndexOf(':');
            string name = colon > 0 ? l[..colon].Trim() : l, rest = colon > 0 ? l[(colon + 1)..].Trim() : "";
            int bar = rest.IndexOf('|');
            found.Add(new(name, bar >= 0 ? rest[..bar].Trim() : rest, bar >= 0 ? rest[(bar + 1)..].Trim() : ""));
        }
        return found;
    }

    /// <summary>The owner writes the rubric, or writes it over. From then on it is theirs, whoever drafted it.</summary>
    public static string SaveRubric(App a, string text, string by)
    {
        text = text.Replace("\r\n", "\n").Trim();
        using (a.Lock())
        {
            int was = Qualities(a).Count, now = Qualities(text).Count;
            if (now == 0 && !a.Has(RubricFile)) throw new EspalierError("Write at least one quality first, such as: quick: an effect is over before the next move | it holds the game up.");
            T.WriteText(a.Rel(RubricFile), text + "\n");
            a.Ledger("owner", by, "app", RubricFile, 0, was == 0 ? "wrote the rubric" : "changed the rubric");
            return now == 0 ? "Saved. It names no quality now, so nothing is built toward one."
                : $"Saved: {(now == 1 ? "1 quality" : now + " qualities")}. Whatever is built from now on is given {(now == 1 ? "it" : "them")}. What is built already stays as it is until you have it built again.";
        }
    }

    /// <summary>A model's draft of the rubric is kept only where the owner has none of their own. It says who drafted it.</summary>
    public static bool TakeDraft(App a, string text, string model)
    {
        if (a.Has(RubricFile) && DraftedBy(a) == null) return false;
        if (Qualities(text).Count == 0) return false;
        string body = string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Where(l => !l.StartsWith(Drafted + ":"))).Trim();
        T.WriteText(a.Rel(RubricFile), $"{Drafted}: {model}, {DateTime.Now:yyyy-MM-dd}. These are a model's words until the owner saves them.\n\n{body}\n");
        return true;
    }

    static string File(Node n) => Path.Combine(n.Dir, VerdictsFile);

    /// <summary>Every verdict on a piece, the oldest first.</summary>
    public static List<Verdict> Verdicts(Node n)
    {
        var found = new List<Verdict>();
        if (!System.IO.File.Exists(File(n))) return found;
        List<string>? block = null;
        void Close()
        {
            if (block == null) return;
            string by = T.Get(block, "BY") ?? "", on = "";
            if (Regex.Match(by, @"^(.*?)\s+ON:\s*(.+)$") is { Success: true } m) (by, on) = (m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim());
            string chose = T.Get(block, "CHOSE") ?? "NONE";
            found.Add(new(found.Count + 1, by, on, chose == "NONE" ? "" : chose, T.Get(block, "BUILD AGAIN") == "yes",
                Regex.Matches(T.Get(block, "SAW") ?? "", @"E\d{4}").Select(x => x.Value).ToList(), T.Get(block, "AS TYPED") ?? ""));
        }
        foreach (string l in T.Read(File(n)))
        {
            if (Regex.IsMatch(l, @"^VERDICT \d+\s*$")) { Close(); block = new(); }
            else block?.Add(l);
        }
        Close();
        return found;
    }

    /// <summary>What was said of a piece's versions, for whoever builds it next: the last few verdicts, each on a line.</summary>
    public static string ForBuilder(Node n) => string.Join("\n", Verdicts(n).TakeLast(5).Select(v =>
        $"{v.On}, {(v.Chose.Length > 0 ? $"chose {v.Chose}" : "chose none")}{(v.Again ? " and had it built again" : "")}: {(v.Words.Length > 0 ? v.Words : "(no words)")}"));

    /// <summary>
    /// The owner's verdict on a piece, after looking at its versions. Their words are kept as typed. A version that is
    /// not the chosen one is chosen by hand, and the piece is built again where they ask for that: its next builder is
    /// given every verdict.
    /// </summary>
    public static string Give(App a, string piece, string version, bool again, string words, IEnumerable<string> saw, string by)
    {
        words = T.OneLine(words ?? "");
        var n = a.FindNode(piece) ?? throw new EspalierError($"There is no piece {piece} here.");
        if (n.IsAlt) throw new EspalierError("A verdict is given on the piece, not on a different spec for it.");
        version = version.Trim();
        if (version.Length > 0 && !version.Contains('/')) version = $"{n.Piece}/{version}";
        if (again && words.Length == 0) throw new EspalierError("Say what should be different, so that whoever builds it next has your words. Nothing was recorded.");
        if (again && n.State == "stale") throw new EspalierError($"{n.Piece} is already waiting to be built again. Nothing was recorded.");
        bool other = version.Length > 0 && version != n.Chosen;
        if (!other && !again && words.Length == 0) throw new EspalierError("Choose a version, or say what you think of it. Nothing was recorded.");
        var told = new List<string>();
        if (other) told.Add(Owner.Choose(a, n.Key, version, by));
        using (a.Lock())
        {
            n = a.FindNode(piece)!;
            int number = Verdicts(n).Count + 1;
            string chose = version.Length > 0 ? version : n.Chosen ?? "NONE";
            var lines = new List<string> { $"VERDICT {number}", $"BY: {by}    ON: {DateTime.Now:yyyy-MM-dd HH:mm}", $"CHOSE: {chose}" };
            if (again) lines.Add("BUILD AGAIN: yes");
            if (saw.Where(s => Regex.IsMatch(s, @"^E\d{4}$")).Distinct().ToList() is { Count: > 0 } seen) lines.Add($"SAW: {string.Join(", ", seen)}");
            if (words.Length > 0) lines.Add($"AS TYPED: {words}");
            lines.Add("");
            System.IO.File.AppendAllText(File(n), string.Join("\n", lines) + "\n");
            a.Ledger("owner", by, n.Piece, VerdictsFile, 0, $"verdict {number}: {(chose == "NONE" ? "chose none" : chose)}{(again ? ", to be built again" : "")}");
        }
        told.Insert(0, $"Your verdict on {n.Piece} is kept, in your words.");
        if (again) told.Add(Owner.BuildAgain(a, a.FindNode(piece)!, words, by) + " Whoever builds it is given what you said.");
        return string.Join(" ", told);
    }
}
