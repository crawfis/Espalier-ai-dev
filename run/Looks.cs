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
    public sealed record Verdict(int Number, string By, string On, string Chose, bool Again, List<string> Saw, string Words, string Call)
    {
        /// <summary>Whether a model gave it, in the looks seat, and not the owner.</summary>
        public bool ByModel => IsModel(By);
    }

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
                Regex.Matches(T.Get(block, "SAW") ?? "", @"E\d{4}").Select(x => x.Value).ToList(), T.Get(block, "AS TYPED") ?? "", T.Get(block, "CALL") ?? ""));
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
        $"{v.On}, {(v.ByModel ? $"a model looking in their place ({v.By}), " : "")}{(v.Chose.Length > 0 ? $"chose {v.Chose}" : "chose none")}{(v.Again ? " and had it built again" : "")}: {(v.Words.Length > 0 ? v.Words : "(no words)")}"));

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
            string chose = version.Length > 0 ? version : n.Chosen ?? "NONE";
            int number = Append(n, by, chose, again, saw, words);
            a.Ledger("owner", by, n.Piece, VerdictsFile, 0, $"verdict {number}: {(chose == "NONE" ? "chose none" : chose)}{(again ? ", to be built again" : "")}");
        }
        told.Insert(0, $"Your verdict on {n.Piece} is kept, in your words.");
        if (again) told.Add(Owner.BuildAgain(a, a.FindNode(piece)!, words, by) + " Whoever builds it is given what you said.");
        return string.Join(" ", told);
    }

    // ---------- a model in the looks seat ----------

    /// <summary>The seat a model holds to look at what was built and give a verdict in the owner's place. No one holds it unless roles.md says so.</summary>
    public const string Seat = "looks";
    /// <summary>How often a model may have one piece built again for how it looks. After that its words are kept for the owner.</summary>
    public const int MostAgain = 1;
    /// <summary>The file in a call's folder that names the evidence the call was given to look at.</summary>
    public const string GivenFile = "saw-given.txt";
    static readonly string[] Seen = { ".png", ".jpg", ".jpeg", ".webp", ".gif", ".webm", ".mp4" };
    /// <summary>How many single pictures of one piece of evidence a model is given by path. A trial of one application left 175.</summary>
    public const int MostGiven = 40;

    public static Model? Holder(App a) => a.SeatModels(Seat).FirstOrDefault();

    /// <summary>Whether a verdict, or a choice by hand, was a model's in the looks seat.</summary>
    public static bool IsModel(string by) => by.StartsWith(Seat + " (", StringComparison.Ordinal);

    /// <summary>The evidence a piece names that holds pictures or recordings, the newest first, with those files.</summary>
    public static List<(string Id, List<string> Files)> Pictured(App a, Node n)
    {
        var found = new List<(string Id, List<string> Files)>();
        foreach (string id in new[] { "EVIDENCE", "EXAMINED", "TRIED" }.SelectMany(label => T.All(n.L, label)).SelectMany(l => Regex.Matches(l, @"\bE\d{4}\b").Select(m => m.Value)).Distinct())
        {
            var files = PicturesIn(a, id);
            if (files.Count > 0) found.Add((id, files));
        }
        return found.OrderByDescending(f => f.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>The pictures and recordings one piece of evidence holds, in the order a person would count them.</summary>
    public static List<string> PicturesIn(App a, string id)
    {
        string dir = a.Rel($"evidence/{id}");
        if (!Directory.Exists(dir)) return new();
        return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Where(f => Seen.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/')).OrderBy(f => Regex.Replace(f, @"\d+", m => m.Value.PadLeft(12, '0')), StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The evidence with pictures that nobody has given a verdict on yet, the owner or a model. A model looks at a piece once it is chosen.</summary>
    public static List<(string Id, List<string> Files)> Due(App a, Node n)
    {
        if (n.IsAlt || n.State != "chosen") return new();
        var seen = Verdicts(n).SelectMany(v => v.Saw).ToHashSet();
        return Pictured(a, n).Where(p => !seen.Contains(p.Id)).ToList();
    }

    /// <summary>
    /// Where a piece stands with its owner: "new" where it has pictures nobody gave a verdict on, "model" where only a
    /// model in the looks seat did, "seen" where the owner did, and nothing where it has no pictures.
    /// </summary>
    public static string Stands(App a, Node n)
    {
        var ids = Pictured(a, n).Select(p => p.Id).ToList();
        var verdicts = Verdicts(n);
        // A piece that is being built again names no evidence for now. It stands as its last verdict left it.
        if (ids.Count == 0) return verdicts.Count == 0 ? "" : verdicts[^1].ByModel ? "model" : "seen";
        if (ids.Except(verdicts.SelectMany(v => v.Saw)).Any()) return "new";
        return ids.Except(verdicts.Where(v => !v.ByModel).SelectMany(v => v.Saw)).Any() ? "model" : "seen";
    }

    /// <summary>What a model in the looks seat is given to look at: each file by its full path, a recording as a few of its pictures in order.</summary>
    public static string ToLookAt(App a, Node n, List<(string Id, List<string> Files)> due)
    {
        var lines = new List<string>();
        foreach (var (id, files) in due)
        {
            lines.Add($"{id}: {a.Rel($"evidence/{id}/evidence.md").Replace('\\', '/')} says what was run.");
            // Where a trial left more single pictures than can be looked at in one call, an even share of them is given, in order.
            var single = files.Where(f => !f.Contains(".frames/")).ToList();
            var kept = single.Count <= MostGiven ? single : Enumerable.Range(0, MostGiven).Select(i => single[i * (single.Count - 1) / (MostGiven - 1)]).Distinct().ToList();
            if (kept.Count < single.Count)
                lines.Add($"  It holds {single.Count} single pictures. These {kept.Count} are an even share of them, in order. The rest are in {a.Rel($"evidence/{id}").Replace('\\', '/')}: open one where you need it.");
            foreach (var g in files.Where(f => f.Contains(".frames/") || kept.Contains(f)).GroupBy(f => f.Contains(".frames/") ? f[..(f.IndexOf(".frames/", StringComparison.Ordinal) + 7)] : f))
            {
                var all = g.ToList();
                // A recording is looked at as its first picture, its last, and a few between, in order.
                var some = all.Count <= 8 ? all : Enumerable.Range(0, 8).Select(i => all[i * (all.Count - 1) / 7]).Distinct().ToList();
                if (all.Count > 1) lines.Add($"  A recording, {g.Key}: {all.Count} pictures in order. Look at these {some.Count}, one after another:");
                lines.AddRange(some.Select(f => $"  {a.Rel($"evidence/{id}/{f}").Replace('\\', '/')}"));
            }
        }
        return string.Join("\n", lines);
    }

    /// <summary>
    /// What a model in the looks seat said of a piece becomes a verdict, marked as its own. The version it picks is
    /// chosen as if by hand. A piece with no parts is built again where it asks, once: after that, and for a piece that
    /// has parts, its words are kept for the owner. The owner's own verdict stands above it.
    /// </summary>
    public static string Took(App a, Job job, string rest, string callDir)
    {
        string One(string label) => T.OneLine(T.Label(rest, label));
        if (a.FindNode(job.Target) is not { IsAlt: false } n) return "unusable: no such piece";
        string chose = One("CHOOSE").Trim('`', '.', ' '), again = One("BUILD AGAIN"), why = One("WHY");
        if (chose.Length == 0 || why.Length == 0) return "unusable: no CHOOSE line or no WHY line";
        if (n.State != "chosen") return "ok (set aside: the piece is being built again, so there is nothing to choose)";
        var saw = System.IO.File.Exists(Path.Combine(callDir, GivenFile)) ? T.Read(Path.Combine(callDir, GivenFile)) : new List<string>();
        // The owner looked while it worked: their verdict is the one that counts.
        if (Verdicts(n).Any(v => !v.ByModel && saw.All(v.Saw.Contains))) return "ok (set aside: the owner gave a verdict while the model looked)";
        string by = $"{Seat} ({job.Model})";
        var live = n.Live().Select(v => $"{n.Piece}/{v.Name}").ToList();
        string named = chose.Split(' ')[0];
        string? version = chose.StartsWith("NONE", StringComparison.OrdinalIgnoreCase) ? null : live.FirstOrDefault(x => x == named) ?? live.FirstOrDefault(x => x == $"{n.Piece}/{named}");
        if (version == null && !chose.StartsWith("NONE", StringComparison.OrdinalIgnoreCase)) return $"unusable: CHOOSE names no version that could be chosen ({chose})";
        bool wants = again.Length > 0 && again.Trim().TrimEnd('.').ToUpperInvariant() is not ("NO" or "NONE");
        bool hasParts = a.Nodes().Any(k => k.ParentKey == n.Key && !k.IsAlt);
        bool once = Verdicts(n).Count(v => v.ByModel && v.Again) >= MostAgain;
        bool does = wants && !hasParts && !once;
        string said = why + (wants ? $" To be different: {again}" : "") +
                      (wants && hasParts ? " It is made of other pieces, so nothing was built again: this is for the owner." : wants && once ? " It was built again for how it looks once already, so this is for the owner." : "");
        bool other = version != null && version != n.Chosen;
        if (other) Flow.ChooseByHand(a, n.Key, version!, by);
        n = a.FindNode(job.Target)!;
        Append(n, by, version ?? "NONE", does, saw, said, Path.GetFileName(callDir.TrimEnd(Path.DirectorySeparatorChar, '/')), One("SURE"));
        if (does)
        {
            n = a.FindNode(job.Target)!;
            string sentBack = $"how it looks was sent back by {by}";
            foreach (var alt in a.Nodes().Where(k => k.ParentKey == n.Key && k.IsAlt)) { alt.Supersede(sentBack); alt.Set("STATE", "bound"); }
            n.Supersede(sentBack);
            n.Set("STATE", "bound");
        }
        return $"ok ({(other ? $"chose {version}" : version != null ? $"kept {version}" : "chose none")}{(does ? ", and had it built again" : wants ? ", and left what it would change to the owner" : "")})";
    }

    static int Append(Node n, string by, string chose, bool again, IEnumerable<string> saw, string words, string call = "", string sure = "")
    {
        int number = Verdicts(n).Count + 1;
        var lines = new List<string> { $"VERDICT {number}", $"BY: {by}    ON: {DateTime.Now:yyyy-MM-dd HH:mm}", $"CHOSE: {chose}" };
        if (again) lines.Add("BUILD AGAIN: yes");
        if (saw.Where(s => Regex.IsMatch(s, @"^E\d{4}$")).Distinct().ToList() is { Count: > 0 } seen) lines.Add($"SAW: {string.Join(", ", seen)}");
        if (call.Length > 0) lines.Add($"CALL: {call}");
        if (sure.Length > 0) lines.Add($"SURE: {sure}");
        if (words.Length > 0) lines.Add($"AS TYPED: {words}");
        lines.Add("");
        System.IO.File.AppendAllText(File(n), string.Join("\n", lines) + "\n");
        return number;
    }
}
