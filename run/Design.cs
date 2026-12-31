using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// The designer seat. A model that holds it writes how the application's screens are to look, before anything is
/// built, and looks at whole screens once the application is assembled and examined. Where the seat holds several
/// models each writes a design, a piece that shows something is built to each, and one is chosen from what was built.
/// What a designer finds weak is a report that waits for an owner: nothing is built from it until an owner takes it
/// up. Nothing here judges, and nobody holds the seat unless roles.md says so.
/// </summary>
static class Design
{
    /// <summary>The seat a model holds to write the design and to look at whole screens.</summary>
    public const string Seat = "designer";
    /// <summary>The file that holds the design: what every piece that shows something is built to.</summary>
    public const string FileName = "design.md";
    /// <summary>The folder that holds one design from each model in the seat, where there are several to choose from.</summary>
    public const string Folder = "designs";
    /// <summary>The folder under it where the design of a model that no longer holds the seat is set aside.</summary>
    public const string Left = "left";
    /// <summary>The line that says a model wrote the design and the owner has not saved it since.</summary>
    public const string Written = "WRITTEN BY";
    /// <summary>The line of design.md that says who chose it from several, and why.</summary>
    public const string ChosenBy = "CHOSEN BY";
    /// <summary>The line a file holds in place of a design, where the designer said that nothing is shown on a screen.</summary>
    public const string Nothing = "NOTHING TO DESIGN";
    /// <summary>The line of an assembled version's record that says the designer looked at it, in which call, and how much it reported.</summary>
    public const string Saw = "DESIGNER SAW";
    /// <summary>The line of a version's record that names the model whose design it was built to, where it draws something.</summary>
    public const string BuiltTo = "BUILT TO";
    /// <summary>The line of a builder's reply, and of its version's record, that says what the version draws for a person to see.</summary>
    public const string OnScreen = "ON SCREEN";
    /// <summary>What the seat is called for: to write a design, to look at an assembled version, and to choose between designs.</summary>
    public const string Write = "design", Review = "review", Choose = "choose";
    /// <summary>What it is called for besides: a question about how a screen looks, answered in the owner's place.</summary>
    public const string Answering = "answer";
    /// <summary>On a point: why no model in the seat answered it. It is then settled as if none did that.</summary>
    public const string LeftIt = "DESIGNER LEFT IT";
    /// <summary>The file in a call's folder that names what the call was given to look at.</summary>
    public const string GivenFile = "design-given.txt";
    /// <summary>The file in a builder's call folder that names the model whose design its version was given.</summary>
    public const string BuiltToFile = "built-to.txt";
    /// <summary>How many reports one look at the application may leave for the owner.</summary>
    public const int MostReports = 5;
    /// <summary>How many pieces must show several designs side by side before a model chooses between them.</summary>
    public const int EnoughPieces = 3;

    /// <summary>The models that each write a design: every model in the seat.</summary>
    public static List<Model> Writers(App a) => a.SeatModels(Seat);

    /// <summary>The first model in the seat.</summary>
    public static Model? Holder(App a) => Writers(a).FirstOrDefault();

    public static string CandidateRel(string model) => $"{Folder}/{model}.md";

    static List<string> LinesOf(App a, string rel) => a.Has(rel) ? T.Read(a.Rel(rel)) : new();
    static List<string> Lines(App a) => LinesOf(a, FileName);

    /// <summary>Who wrote the design, where the owner has not saved it since: "model, date. ...".</summary>
    public static string? WrittenBy(App a) => T.Get(Lines(a), Written);

    /// <summary>The model that wrote the design, where one did and the owner has not saved it since.</summary>
    public static string? Author(App a) => WrittenBy(a)?.Split(',')[0].Trim();

    /// <summary>Who chose the design from several, where someone did: "who, date, from 2 designs : why".</summary>
    public static string? Chooser(App a) => T.Get(Lines(a), ChosenBy);

    /// <summary>The design as a person reads and writes it: without the lines that say who wrote and chose it.</summary>
    public static string Text(App a) => Body(string.Join("\n", Lines(a)));

    /// <summary>One of several designs, as a person reads it.</summary>
    public static string TextOf(App a, string model) => Body(string.Join("\n", LinesOf(a, CandidateRel(model))));

    static string Body(string text) =>
        string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Where(l => !l.StartsWith(Written + ":") && !l.StartsWith(Nothing + ":") && !l.StartsWith(ChosenBy + ":"))).Trim();

    /// <summary>Whether design.md holds a design.</summary>
    public static bool Has(App a) => Text(a).Length > 0;

    /// <summary>Whether the owner made the design their own, so that no model writes over it.</summary>
    static bool Owners(App a) => a.Has(FileName) && WrittenBy(a) == null;

    /// <summary>
    /// The models whose designs there are to choose from, where none has been chosen, in the order of the seat. A design
    /// counts only while roles.md names its model on the designer line. Empty once there is a design.md.
    /// </summary>
    public static List<string> Candidates(App a)
    {
        if (a.Has(FileName) || !Directory.Exists(a.Rel(Folder))) return new();
        var files = Directory.GetFiles(a.Rel(Folder), "*.md").Select(f => Path.GetFileNameWithoutExtension(f)!).Where(m => TextOf(a, m).Length > 0).ToList();
        return a.Seat(Seat).Select(h => files.FirstOrDefault(f => Named(f, h))).Where(f => f != null).Select(f => f!).Distinct().ToList();
    }

    static bool Named(string file, string holder) => string.Equals(file, holder, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A design belongs to a model in the seat. Where roles.md no longer names its model on the designer line, the design
    /// is set aside, in a folder of its own: it is not compared, built to or chosen, and nothing of it is lost. The
    /// design that was chosen is in design.md, and stays. Returns the models whose designs were set aside.
    /// </summary>
    public static List<string> SetAsideLeft(App a)
    {
        var gone = new List<string>();
        if (!Directory.Exists(a.Rel(Folder))) return gone;
        var seat = a.Seat(Seat);
        foreach (string file in Directory.GetFiles(a.Rel(Folder), "*.md"))
        {
            string model = Path.GetFileNameWithoutExtension(file);
            if (seat.Any(h => Named(model, h))) continue;
            string kept = $"{Folder}/{Left}/{model}.md";
            Directory.CreateDirectory(Path.GetDirectoryName(a.Rel(kept))!);
            File.Move(file, a.Rel(kept), overwrite: true);
            a.Ledger(Seat, model, "app", kept, 0, $"set aside: {model} no longer holds the {Seat} seat");
            gone.Add(model);
        }
        return gone;
    }

    /// <summary>Whether several designs are being compared, and none has been chosen.</summary>
    public static bool Open(App a) => Candidates(a).Count > 1;

    /// <summary>Whether a spec written now should plan for several designs: the seat holds several models and no design has been chosen.</summary>
    public static int Comparing(App a) => !a.Has(FileName) && Writers(a).Count > 1 ? Writers(a).Count : 0;

    /// <summary>Whether a model in the seat has handed in its design, or said that there is nothing to design.</summary>
    public static bool HandedIn(App a, string model) => a.Has(FileName) || a.Has(CandidateRel(model));

    /// <summary>
    /// The design that is built to and looked at by, as a path under the state: design.md, or the first of several
    /// while none has been chosen. Nothing waits for the choice. Null where there is none.
    /// </summary>
    public static string? InForce(App a) => Has(a) ? FileName : Candidates(a).FirstOrDefault() is { } first ? CandidateRel(first) : null;

    /// <summary>The model that wrote the design in force, where a model did.</summary>
    public static string? AuthorInForce(App a) => Has(a) ? Author(a) : Candidates(a).FirstOrDefault();

    /// <summary>
    /// The model whose design a version of a piece is built to while several are being compared: the versions of one
    /// set go to the designs in turn. Null where there is nothing to compare, or the piece is mended in place.
    /// </summary>
    public static string? For(App a, Node n, int version)
    {
        var all = Candidates(a);
        if (all.Count < 2 || Flow.InPlace(a, n)) return null;
        return all[(version - 1) % Math.Max(1, n.Sets) % all.Count];
    }

    /// <summary>
    /// The model that looks at whole screens: one in the seat that did not write the design in force, the last such.
    /// Where the seat holds one model it looks at what was built to its own design.
    /// </summary>
    public static Model? Looker(App a)
    {
        string? author = AuthorInForce(a);
        return Writers(a).LastOrDefault(m => m.Name != author) ?? Writers(a).LastOrDefault();
    }

    /// <summary>The model that chooses between several designs in the owner's place: one in the looks seat that wrote none of them.</summary>
    public static Model? Judge(App a) => a.SeatModels(Looks.Seat).FirstOrDefault(m => !Candidates(a).Contains(m.Name));

    /// <summary>Why there is nothing to design, where every designer that handed something in said that nothing is shown on a screen.</summary>
    public static string? NothingBecause(App a)
    {
        if (a.Has(FileName)) return T.Get(Lines(a), Nothing);
        if (!Directory.Exists(a.Rel(Folder)) || Candidates(a).Count > 0) return null;
        return Directory.GetFiles(a.Rel(Folder), "*.md").OrderBy(f => f, StringComparer.Ordinal).Select(f => T.Get(T.Read(f), Nothing)).FirstOrDefault(x => x != null);
    }

    /// <summary>Whether a model's design is older than the rubric it was written from, so that the two may disagree.</summary>
    public static bool BehindRubric(App a) => Has(a) && WrittenBy(a) != null && a.Has(Looks.RubricFile)
        && File.GetLastWriteTimeUtc(a.Rel(Looks.RubricFile)) > File.GetLastWriteTimeUtc(a.Rel(FileName));

    static string Marked(string model) => $"{Written}: {model}, {DateTime.Now:yyyy-MM-dd}. It is a model's until the owner saves it.";

    /// <summary>
    /// A model's design is kept where the owner has none of their own. It says who wrote it. Where the seat holds
    /// several models and none of their designs has been chosen, it is kept beside the others, to be compared.
    /// </summary>
    public static bool Take(App a, string text, string model)
    {
        string body = Body(text);
        if (Owners(a) || body.Length == 0) return false;
        if (Writers(a).Count > 1 && !Has(a))
        {
            // A line that said nothing is shown on a screen gives way to a design.
            if (a.Has(FileName)) File.Delete(a.Rel(FileName));
            T.WriteText(a.Rel(CandidateRel(model)), $"{Marked(model)}\n\n{body}\n");
        }
        else T.WriteText(a.Rel(FileName), $"{Marked(model)}\n\n{body}\n");
        return true;
    }

    /// <summary>The designer said that nothing here is shown on a screen. That is kept, so that it is not asked again.</summary>
    static bool TakeNothing(App a, string why, string model)
    {
        if (Owners(a) || Has(a)) return false;
        string says = $"{Written}: {model}, {DateTime.Now:yyyy-MM-dd}.\n{Nothing}: {T.OneLine(why)}\n";
        if (Writers(a).Count > 1 && !a.Has(FileName)) { if (!a.Has(CandidateRel(model))) T.WriteText(a.Rel(CandidateRel(model)), says); else return false; }
        else T.WriteText(a.Rel(FileName), says);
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

    // ---------- questions about how it looks ----------

    /// <summary>A call of the seat on a point, to answer it or to reply about its answer.</summary>
    public static bool IsAnswer(Job job) => job.Role == Seat && Regex.IsMatch(job.Target, @"^P\d{4}$");

    /// <summary>
    /// The model that answers a question: the one whose design is built to, or else the first in the seat. While several
    /// designs are compared that is the author of the first, so the answer and what is built to agree.
    /// </summary>
    public static Model? Answerer(App a) => Writers(a).FirstOrDefault(m => m.Name == AuthorInForce(a)) ?? Holder(a);

    /// <summary>Whether a point is one for the models in the seat to answer: it is for the designer, and no person holds the seat.</summary>
    public static bool ForModels(App a, Point p) => p.State == "open" && p.For == Seat && a.ModelsOnly(Seat) && !p.ReadsBack;

    /// <summary>Whether a question waits for a model in the designer seat now. Nobody has answered it, and it was not left.</summary>
    public static bool Answers(App a, Point p) => ForModels(a, p) && p.Route == "ask" && p.Answers.All(x => x.ByMethod)
                                                  && T.Get(p.L, LeftIt) == null && Board.StageBefore(p) == "question";

    /// <summary>Why this model cannot be called on the point just now, or null where it can.</summary>
    public static string? WhyNot(Model? m, Point p, string variant, List<CallRecord> calls, ISet<string>? down) =>
        m == null ? "no model holds the seat now"
        : !m.Tools ? $"{m.Name} has no tools"
        : down?.Contains(m.Via) == true ? $"{m.Name} cannot be called just now"
        : Flow.Failures(calls, new Job(Seat, p.Id, m.Name, variant).Key) >= 2 ? $"two tries of {m.Name} came to nothing"
        : null;

    /// <summary>The model that gave an answer of the designer's, which is the one that replies about it.</summary>
    public static Model? Gave(App a, Answer ans) => Writers(a).FirstOrDefault(m => ans.By == $"{Seat} ({m.Name})") ?? Answerer(a);

    /// <summary>
    /// The models that push back on an answer. On the designer's, the model that gave it is left out where another holds
    /// the pushback seat, so that no model's word is taken alone.
    /// </summary>
    public static List<Model> Pushers(App a, Answer ans)
    {
        var seat = a.SeatModels("pushback");
        if (!ans.ByDesigner) return seat;
        var others = seat.Where(m => ans.By != $"{Seat} ({m.Name})").ToList();
        return others.Count > 0 ? others : seat;
    }

    // ---------- several designs, and the choice between them ----------

    /// <summary>The records of every version of a piece and of the different specs for it, each with its full name.</summary>
    static List<(string Full, List<string> L, bool Live)> Family(App a, Node n, List<Node> nodes) =>
        nodes.Where(s => s.Key == n.Key || (s.ParentKey == n.Key && s.IsAlt))
            .SelectMany(s => s.Versions().Select(v => ($"{s.Piece}/{v.Name}", v.L, T.Get(v.L, "SUPERSEDED") == null))).ToList();

    /// <summary>The pieces that have pictures and versions built to more than one design: what there is to choose by.</summary>
    public static List<Node> ShownInSeveral(App a, List<Node> nodes)
    {
        // A version built to a design that was set aside shows nothing there is to choose.
        var between = Candidates(a);
        return nodes.Where(n => !n.IsAlt && n.Key != "tree" && Family(a, n, nodes).Select(v => T.Get(v.L, BuiltTo)).Where(x => x != null && between.Contains(x)).Distinct().Count() > 1
                                && Looks.Pictured(a, n).Count > 0).ToList();
    }

    /// <summary>Which design each version of a piece was built to, for whoever chooses: one line.</summary>
    public static string BuiltLine(App a, Node n, List<Node> nodes)
    {
        var between = Candidates(a);
        return string.Join(", ", Family(a, n, nodes).Where(v => T.Get(v.L, BuiltTo) is { } to && between.Contains(to))
            .Select(v => $"{v.Full} to the design of {T.Get(v.L, BuiltTo)}{(v.Full == n.Chosen ? " (the version chosen now)" : "")}"));
    }

    /// <summary>
    /// One of several designs is chosen, by the owner or by a model in the looks seat in their place. It becomes
    /// design.md, which says who chose it and why. The others stay where they are, and the pieces follow.
    /// </summary>
    public static string Decide(App a, string model, string by, string why)
    {
        var all = Candidates(a);
        if (all.Count < 2) throw new EspalierError("There are not several designs to choose from now. Nothing was changed.");
        if (!all.Contains(model)) throw new EspalierError($"There is no design by {model}. There are: {string.Join(", ", all)}. Nothing was changed.");
        why = T.OneLine(why);
        T.WriteText(a.Rel(FileName), $"{Marked(model)}\n{ChosenBy}: {by}, {DateTime.Now:yyyy-MM-dd}, from {all.Count} designs{(why.Length > 0 ? " : " + why : "")}\n\n{TextOf(a, model)}\n");
        var (taken, again) = Follow(a, all: true);
        return $"The design of {model} is the one to build to now." +
               (taken.Count > 0 ? $" Chosen in its place, since a version built to it was there: {string.Join(", ", taken)}." : "") +
               (again.Count > 0 ? $" Built again to it: {string.Join(", ", again)}." : "");
    }

    /// <summary>The owner chooses one of several designs on the page.</summary>
    public static string DecideByOwner(App a, string model, string by)
    {
        using (a.Lock())
        {
            string told = Decide(a, model.Trim(), by, "");
            a.Ledger("owner", by, "app", FileName, 0, $"chose the design of {model.Trim()}");
            return told;
        }
    }

    /// <summary>
    /// What follows from a design that was chosen from several: a chosen piece whose version was built to another
    /// design takes its version built to this one, where there is one, and is built again where there is none. That
    /// is done as whoever chose the design. A version the owner chose by hand stays. A version that draws nothing was
    /// built to no design, and stays. Some pieces were still being built: each follows when its comparison chooses a
    /// version, and one that anybody chose by hand after the design was chosen is left as they chose it.
    /// </summary>
    /// <param name="all">The design was chosen just now: what a model chose by hand before that follows as well.</param>
    public static (List<string> Taken, List<string> Again) Follow(App a, bool all = false)
    {
        var taken = new List<string>();
        var again = new List<string>();
        if (Chooser(a) is not { } chooser || Author(a) is not { } winner) return (taken, again);
        string by = chooser.Split(',')[0].Trim(), why = $"it was built to a design that was not chosen, and the design of {winner} was";
        foreach (string key in a.Nodes().Where(n => !n.IsAlt && n.Key != "tree" && n.State == "chosen" && n.Chosen is { Length: > 0 }).Select(n => n.Key).ToList())
        {
            var nodes = a.Nodes();
            if (nodes.FirstOrDefault(x => x.Key == key) is not { State: "chosen", Chosen: { Length: > 0 } chosen } n) continue;
            var family = Family(a, n, nodes);
            var record = family.Where(v => v.Full == chosen).Select(v => v.L).FirstOrDefault();
            if (record == null || T.Get(record, BuiltTo) is not { } built || built == winner) continue;
            if (T.Get(n.L, "CHOSEN BY") is { } hand && (!all || (!StandInWork.IsStandIn(hand) && !Looks.IsModel(hand)))) continue;
            string? theirs = family.Where(v => v.Live && T.Get(v.L, BuiltTo) == winner).Select(v => v.Full).FirstOrDefault();
            if (theirs != null)
            {
                Flow.ChooseByHand(a, n.Key, theirs, by);
                taken.Add(n.Piece);
            }
            else
            {
                foreach (var alt in nodes.Where(k => k.ParentKey == n.Key && k.IsAlt)) { alt.Supersede(why); alt.Set("STATE", "bound"); }
                n.Supersede(why);
                n.Set("STATE", "bound");
                again.Add(n.Piece);
            }
        }
        return (taken, again);
    }

    // ---------- whole screens ----------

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

    // ---------- what a call said ----------

    /// <summary>
    /// What the designer said becomes state. A design is kept where the owner has none of their own. One of several is
    /// chosen. Each thing found weak in an assembled version is a report for an owner to take up or drop, and the
    /// version is marked as looked at.
    /// </summary>
    /// <param name="wrote">Whether the reply held a design that was taken.</param>
    public static string Took(App a, Job job, string rest, string callDir, bool wrote)
    {
        if (job.Variant == Choose) return Chose(a, job, rest, callDir);
        if (job.Variant != Review)
        {
            string covers = T.OneLine(T.Label(rest, "DESIGN FOR"));
            if (wrote) return a.Has(FileName) ? "ok (the design is written)" : $"ok (its design is written, to be compared with the {(Writers(a).Count == 2 ? "other" : "others")})";
            if (Owners(a)) return "ok (set aside: the owner has a design of their own)";
            if (covers.StartsWith("NONE", StringComparison.OrdinalIgnoreCase))
                return TakeNothing(a, covers.Length > 4 ? covers[4..].TrimStart(':', ',', '.', ' ', '-') : "it did not say why", job.Model)
                    ? "ok (nothing here is shown on a screen, so there is no design)" : "ok (set aside: there is a design already)";
            return $"unusable: no {FileName} in the reply, and no DESIGN FOR: NONE line";
        }
        var reports = T.LabelAll(rest, "REPORT").SelectMany(x => x.Split('\n')).Select(T.OneLine).Where(x => x.Length > 0).ToList();
        if (reports.Count == 0) return "unusable: no REPORT line";
        var given = File.Exists(Path.Combine(callDir, GivenFile)) ? T.Read(Path.Combine(callDir, GivenFile)) : new List<string>();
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

    /// <summary>A model in the looks seat chose between several designs, from what was built to each.</summary>
    static string Chose(App a, Job job, string rest, string callDir)
    {
        string chose = T.OneLine(T.Label(rest, "CHOOSE")).Trim('`', '.', ' '), why = T.OneLine(T.Label(rest, "WHY"));
        if (chose.Length == 0 || why.Length == 0) return "unusable: no CHOOSE line or no WHY line";
        var all = Candidates(a);
        if (all.Count < 2) return "ok (set aside: a design was chosen while it looked)";
        // It names the model, or the file that holds its design. The longest name that fits is the one meant.
        string? model = all.Where(m => Regex.IsMatch(chose, $@"(^|[\s/`'""(])({Regex.Escape(m)})(\.md)?($|[\s,.;:`'"")])")).OrderByDescending(m => m.Length).FirstOrDefault();
        if (model == null) return $"unusable: CHOOSE names none of the designs ({chose})";
        return $"ok ({Decide(a, model, $"{Looks.Seat} ({job.Model})", why)})";
    }
}
