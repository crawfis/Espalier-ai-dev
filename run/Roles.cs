using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>What a role call is given: its message, where it works, and what it may reach.</summary>
record Prepared(string Message, string Cwd, List<string> AddDirs, List<string> Protect, bool Tools, bool OwnRules);

/// <summary>
/// The two halves of a role call that do not depend on which model runs it: putting the
/// message together from the state files, and turning the reply back into state.
/// </summary>
static class Roles
{
    public static readonly string[] All =
    {
        "framer", "surveyor", "decomposer", "binder", "question-writer", "pushback", "collision",
        "answer-writer", "builder", "comparer", "repair",
    };

    public static string RoleText(App a, string role)
    {
        var dir = Path.Combine(a.Root, "method", "roles");
        var file = Path.Combine(dir, role + ".md");
        if (!File.Exists(file)) throw new EspalierError($"No role file {file}");
        return T.ReadText(Path.Combine(dir, "common.md")).TrimEnd() + "\n\n" + T.ReadText(file);
    }

    // ---------- the task ----------

    /// <summary>
    /// A role on a model that has file tools works with files: it is given paths, reads what it
    /// needs, and leaves what it writes under _out/ in its working folder. The three roles that
    /// read a point and reply with a few labeled lines are always given their text in the message.
    /// </summary>
    public static bool WorksWithFiles(string role, Model m) => m.Tools && role is not ("pushback" or "collision" or "answer-writer");

    public static Prepared Prepare(App a, Job job, string callDir)
    {
        Model model = a.Machine.Models.TryGetValue(job.Model, out var mm) && mm != null ? mm : new Model(job.Model, "person", "", true, 0);
        bool files = WorksWithFiles(job.Role, model);
        var head = new List<string> { $"APPLICATION: {a.Name}", $"ROLE: {job.Role}", $"TARGET: {job.Target}" };
        List<string> toRead = new();
        StringBuilder sb = new();
        static string Slash(string path) => path.Replace('\\', '/');
        void Body(string title, string text) => sb.Append($"--- {title} ---\n").Append(text.TrimEnd()).Append("\n\n");

        // With file tools the role gets the path and opens the file itself. Without, it gets the content.
        void GiveFile(string path, string what)
        {
            if (!File.Exists(path) || new FileInfo(path).Length == 0) return;
            if (files) toRead.Add($"- {Slash(path)} : {what}");
            else Body(what, T.ReadText(path));
        }
        void Give(string rel, string what) => GiveFile(a.Rel(rel), $"{rel}, {what}");
        void GivePack(string name, string what) => GiveFile(Path.Combine(a.PackDir, name), $"pack/{name}, {what}");
        void Pack()
        {
            GivePack("pack.md", "where the platform is and how to work on it");
            GivePack("purpose-index.md", "what the platform provides, one line per purpose");
            GivePack("vocabulary.md", "the platform's own words for things");
        }
        const string Frame = "what is being built and why";
        const string Survey = "what the platform provides for each need. It is long: search it, do not read it whole";

        string cwd = Path.Combine(callDir, "work");
        string work = "Use it for anything you need to write while you work.";
        var add = new List<string>();
        var protect = new List<string>();
        bool ownRules = false;
        if (files)
        {
            // The role may read all of the state. It may not edit it. Its own working folder sits
            // under calls/, so the state is named part by part and calls/ is left out.
            add.Add(a.Dir);
            protect.Add(Path.Combine(a.Dir, "*.md"));
            foreach (var part in new[] { "tree", "points", "flags", "requests", "evidence" }) protect.Add(Path.Combine(a.Dir, part));
            if (Directory.Exists(a.PackDir)) { add.Add(a.PackDir); protect.Add(a.PackDir); }
        }
        void Reach(bool code = true)
        {
            if (Directory.Exists(a.Platform)) { add.Add(a.Platform); protect.Add(a.Platform); head.Add($"PLATFORM (read only): {Slash(a.Platform)}"); }
            if (code && a.Code.Length > 0) { add.Add(a.Code); head.Add($"APPLICATION CODE: {Slash(a.Code)}"); }
        }

        Node Need() => a.FindNode(job.Target) ?? throw new EspalierError($"No spec at {job.Target}");
        Point NeedPoint() => new Point(a, job.Target) is { L.Count: > 0 } p ? p : throw new EspalierError($"No point {job.Target}");

        switch (job.Role)
        {
            case "framer":
                Give("description.md", "what the owner wants, in their own words");
                Pack();
                break;

            case "surveyor":
                Reach(code: false);
                Give("frame.md", Frame);
                Pack();
                break;

            case "decomposer":
                Give("frame.md", Frame);
                Give("survey.md", Survey);
                Body("current rules", a.RulesText());
                if (job.Target == "tree" && a.FindNode("tree") == null)
                    Body("what to write",
                        $"This is the first level. Write tree/spec.md for the application as a whole (PIECE: {a.Name}), with one\n" +
                        "USES: piece line per system, and tree/<system>/spec.md for each system.");
                else
                {
                    var n = Need();
                    if (n.Key != "tree") Give("tree/spec.md", "the application's spec");
                    Give($"{n.Key}/spec.md", "THE SPEC TO WORK ON");
                    var sibs = a.Nodes().Where(k => k.ParentKey == n.ParentKey && k.Key != n.Key && !k.IsAlt)
                        .Select(k => $"{k.Piece}: {T.Get(k.L, "OFFERS")}").ToList();
                    if (sibs.Count > 0) Body("what its neighbors offer", string.Join("\n", sibs));
                    var used = n.UsesPieces.Select(u => a.FindNode(u)).Where(x => x != null)
                        .Select(x => $"{x!.Piece}: {T.Get(x.L, "OFFERS")}").ToList();
                    if (job.Variant == "revise" && used.Count > 0) Body("what the pieces it uses offer now", string.Join("\n", used));
                    Body("what to write", job.Variant == "revise"
                        ? $"The spec {n.Key}/spec.md is stale ({T.Get(n.L, "STALE BECAUSE")}). Write it again for the current rules.\n" +
                          "Keep everything the change does not touch. If its pieces must change too, write their specs again as well."
                        : $"Split {n.Piece}. Write {n.Key}/<piece>/spec.md for each piece, and write {n.Key}/spec.md again with a\n" +
                          $"USES: piece line for each. If {n.Piece} is already small enough to be a mini-spec, write\n" +
                          $"{n.Key}/spec.md again with its PLAN instead. Keep its OFFERS line word for word unless what it\n" +
                          "offers must change: other pieces are written again when it does.");
                }
                break;

            case "binder":
            {
                var n = Need();
                Reach(code: false);
                Give($"{n.Key}/spec.md", "THE SPEC TO BIND");
                Give("survey.md", Survey);
                GivePack("purpose-index.md", "what the platform provides, one line per purpose");
                Body("current rules", a.RulesText(n.RestsOn));
                break;
            }

            case "question-writer":
            {
                var p = NeedPoint();
                Reach();
                if (a.Code.Length > 0) protect.Add(a.Code);
                work = "Write throwaway code here and nowhere else.";
                Give($"points/{p.Id}/point.md", "THE POINT");
                if (a.FindNode(p.RaisedOn) is { } n) Give($"{n.Key}/spec.md", "the spec of the piece that raised it");
                Give("frame.md", Frame);
                Give("survey.md", Survey);
                foreach (var e in T.All(p.L, "EVIDENCE")) Give($"evidence/{e.Split(' ')[0]}/evidence.md", "evidence the point cites");
                break;
            }

            case "pushback":
            {
                var p = NeedPoint();
                var ans = AnswerFor(p, job.Variant) ?? throw new EspalierError($"{p.Id} has no answer to push back on");
                Body($"points/{p.Id}/point.md", T.ReadText(p.File));
                foreach (var b in p.Briefs()) Body($"brief by {b.Writer}", b.Text);
                Body("THE ANSWER, AS TYPED", ans.Get("AS TYPED") + "\n\nGIVEN BY: " +
                    (ans.ByMethod ? "nobody yet. It is the RULE the briefs recommend, and it will be built on if you accept it." : ans.By));
                break;
            }

            case "collision":
            {
                Body("frame.md", T.ReadText(a.Rel("frame.md")));
                var lines = a.Points().Where(p => p.RuleNow.Length > 0).Select(p => $"{p.Id}: {p.About}\n    ANSWER: {p.RuleNow}");
                Body("every current answer", string.Join("\n", lines));
                break;
            }

            case "answer-writer":
            {
                var p = NeedPoint();
                var ans = AnswerFor(p, job.Variant) ?? throw new EspalierError($"{p.Id} has no answer to read back");
                Body($"points/{p.Id}/point.md", T.ReadText(p.File));
                foreach (var b in p.Briefs()) Body($"brief by {b.Writer}", b.Text);
                var earlier = p.Answers.Where(x => x.N < ans.N).SelectMany(x => x.L.Append("")).ToList();
                if (earlier.Count > 0) Body("earlier answers", string.Join("\n", earlier));
                Body("THE ANSWER, AS TYPED", ans.Get("AS TYPED") + "\n\nGIVEN BY: " + ans.By);
                var rests = a.Nodes().Where(n => n.RestsOn.Contains(p.Id)).Take(12)
                    .Select(n => $"{n.Piece}: {T.Get(n.L, "PURPOSE")}\n    " + string.Join("\n    ", T.All(n.L, "RESTS ON").Where(r => r.StartsWith(p.Id))));
                Body("the pieces that rest on this point", string.Join("\n", rests.DefaultIfEmpty("None yet.")));
                break;
            }

            case "builder":
            {
                var n = Need();
                cwd = n.CodeDir(job.Variant);
                work = "Write this version's code here and nowhere else.";
                Reach();
                int k = Node.VersionNumber(job.Variant);
                head.Add($"VERSION: {n.Piece}/{job.Variant}");
                head.Add($"VERSION INDEX: {(k - 1) % n.Sets + 1} of {n.Sets}. If the SETS line gives each version something different to build, build the one for this index.");
                if (!files) head.Add("YOU HAVE NO TOOLS. Reply with each code file as a FILE block whose path starts with code/ .");
                Give($"{n.Key}/spec.md", "THE SPEC TO BUILD");
                Give($"{n.Key}/binding.md", "how each platform member it names was checked");
                var uses = new List<string>();
                foreach (var u in n.UsesPieces.Concat(a.Nodes().Where(c => c.ParentKey == n.Key && !c.IsAlt).Select(c => c.Piece)).Distinct())
                    if (a.FindNode(u) is { } x)
                        uses.Add($"{x.Piece}\n    OFFERS: {T.Get(x.L, "OFFERS")}\n    CODE: {(x.Chosen is { } c ? Slash(ChosenCode(a, x, c)) : "not built yet; rely on what it offers")}");
                if (uses.Count > 0) Body("the pieces it uses", string.Join("\n", uses));
                if (files) GivePack("purpose-index.md", "what the platform provides. Search it for the members the spec names");
                else
                {
                    var members = n.UsesPlatform.Select(u => u["platform ".Length..].Split(':')[0].Trim()).Where(m => m.Length > 2).ToList();
                    var index = T.Read(Path.Combine(a.PackDir, "purpose-index.md")).Where(l => members.Any(m => l.Contains(m.Split('.')[0]))).ToList();
                    if (index.Count > 0) Body("pack/purpose-index.md, the lines for the members it names", string.Join("\n", index));
                }
                Body("current rules", a.RulesText(n.RestsOn) + "Where a RESTS ON line in the spec and the current rule differ, the current rule holds.");
                break;
            }

            case "comparer":
            {
                var n = Need();
                cwd = Path.GetDirectoryName(n.CodeDir("v1"))!;
                work = "It holds each version's code. Put what you write to run the comparison under compare/ here.";
                Reach();
                Give($"{n.Key}/spec.md", "THE SPEC THE VERSIONS WERE BUILT FROM");
                foreach (var s in a.Nodes().Where(x => x.Key == n.Key || (x.ParentKey == n.Key && x.IsAlt)))
                {
                    if (s.IsAlt) Give($"{s.Key}/spec.md", "a different spec for the same piece");
                    foreach (var v in s.Live())
                        Give($"{s.Key}/versions/{v.Name}/version.md", $"VERSION {s.Piece}/{v.Name}: what built it, where its code is, what it assumed");
                }
                break;
            }

            case "repair":
            {
                var file = a.Rel($"requests/{job.Target}.md");
                if (!File.Exists(file)) throw new EspalierError($"No request {job.Target}");
                cwd = a.Platform;
                work = "It is the platform. You are working in it, under its own rules.";
                ownRules = true;
                Give($"requests/{job.Target}.md", "THE REQUEST");
                GivePack("pack.md", "how to work on the platform");
                if (T.Get(T.Read(file), "POINT") is { } pid)
                {
                    var p = new Point(a, pid.Split(' ')[0]);
                    foreach (var b in p.Briefs()) Give($"points/{p.Id}/brief-{b.Writer}.md", $"what {b.Writer} found on the point behind it");
                }
                break;
            }

            default:
                throw new EspalierError($"Unknown role '{job.Role}'. Roles: {string.Join(", ", All)}");
        }

        var text = new StringBuilder(string.Join("\n", head)).Append('\n');
        if (files)
        {
            text.Append($"WORKING FOLDER: {Slash(cwd)}. {work}\n");
            text.Append($"APPLICATION STATE (read only): {Slash(a.Dir)}\n");
            if (Directory.Exists(a.PackDir)) text.Append($"PACK (read only): {Slash(a.PackDir)}\n");
            if (toRead.Count > 0)
                text.Append("\nREAD THESE FILES. Open them yourself, and search the long ones for what you need.\n" +
                            "You may read anything else under the application state and the pack.\n")
                    .Append(string.Join("\n", toRead)).Append('\n');
        }
        text.Append('\n').Append(sb);
        if (files && !ownRules)
        {
            string examples = job.Role switch
            {
                "builder" => "_out/flags/NEW-1.md, _out/points/NEW-1/point.md. The code itself goes in the working folder, not under _out/",
                "comparer" => "_out/evidence/NEW-1/evidence.md, with raw output beside it, and _out/points/NEW-2/point.md",
                _ => "_out/frame.md, _out/tree/<system>/spec.md, _out/points/NEW-1/point.md, _out/pack/vocabulary.md",
            };
            text.Append($"WRITE the files your role names under {Slash(Path.Combine(cwd, "_out"))}/ , each at its own path. For example:\n" +
                        $"{examples}.\n" +
                        "They are moved into place when you finish. Do not write into the application state or the pack.\n" +
                        "Your reply is then only the labeled lines your role lists.\n");
        }
        else if (!files)
            text.Append("Everything you are given is above, in full. Put each file your role writes in your reply as a FILE block.\n");

        return new Prepared(text.ToString(), cwd, add.Distinct().ToList(), protect.Distinct().ToList(), files, ownRules);
    }

    static Answer? AnswerFor(Point p, string variant)
    {
        int n = int.TryParse(variant.TrimStart('a'), out var x) ? x : 0;
        return p.Answers.FirstOrDefault(a => a.N == n) ?? p.Last;
    }

    static string ChosenCode(App a, Node x, string chosen)
    {
        var v = chosen.Split('/')[^1];
        var owner = chosen.Contains("/alt-") ? a.FindNode(chosen[..chosen.LastIndexOf('/')]) ?? x : x;
        return T.Get(T.Read(owner.VersionFile(v)), "CODE") ?? owner.CodeDir(v);
    }

    // ---------- the reply ----------

    static readonly Regex PointFile = new(@"^points/P\d+/point\.md$");
    static readonly Regex FlagFile = new(@"^flags/F\d+\.md$");
    static readonly Regex RequestFile = new(@"^requests/R\d+\.md$");
    static readonly Regex EvidenceFile = new(@"^evidence/E\d+/.+$");

    /// <summary>
    /// Turns a reply into state. Returns "ok", or the reason the reply could not be used.
    /// Takes the application's lock itself, so a thread of a Project can call it too.
    /// </summary>
    public static string Apply(App a, Job job, string rawReply, string callDir)
    {
        var reply = T.Clean(rawReply);
        if (reply.Trim().Length == 0) return "unusable: the reply was empty";
        if (reply.StartsWith("UNFINISHED")) return "unfinished: stopped at the time limit";
        var (files, rest) = T.SplitReply(reply);
        // A path is relative to the application's folder, however the role spelled it.
        string Norm(string path)
        {
            if (path.StartsWith("./")) path = path[2..];
            path = path.TrimStart('/');
            foreach (var prefix in new[] { App.StateFolder + "/", "_out/" })
                if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) path = path[prefix.Length..];
            return path;
        }
        files = files.Select(f => new FileBlock(Norm(f.Path), f.Content)).ToList();

        // New ids. A role writes NEW-1, NEW-2 and so on; Espalier gives each its real id.
        var ids = new Dictionary<string, string>();
        foreach (var f in files)
            foreach (Match m in Regex.Matches(f.Path, @"NEW-\d+"))
                if (!ids.ContainsKey(m.Value))
                {
                    string letter = f.Path.StartsWith("points/") ? "P" : f.Path.StartsWith("flags/") ? "F"
                        : f.Path.StartsWith("requests/") ? "R" : f.Path.StartsWith("evidence/") ? "E" : "";
                    if (letter.Length > 0) ids[m.Value] = a.NewId(letter);
                }
        string Real(string s) => Regex.Replace(s, @"\bNEW-\d+\b", m => ids.TryGetValue(m.Value, out var id) ? id : m.Value);
        files = files.Select(f => new FileBlock(Real(f.Path), Real(f.Content))).ToList();
        rest = Real(rest);
        var created = ids.Values.ToHashSet();

        string piece = job.Target == "tree" ? a.Name : job.Target.StartsWith("tree/") ? job.Target["tree/".Length..] : job.Target;
        var written = new List<string>();
        var refused = new List<string>();
        var offersChanged = new List<string>();
        static string Plain(string? x) => Regex.Replace((x ?? "").ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();
        foreach (var f in files)
        {
            bool bad = f.Path.Contains("..") || f.Path.Contains(':') || f.Path.StartsWith('/');
            bool spec = f.Path.EndsWith("/spec.md") && (f.Path == job.Target + "/spec.md" || f.Path.StartsWith(job.Target + "/"));
            bool mine = Regex.Match(f.Path, @"[PFRE]\d+").Value is { Length: > 0 } id && created.Contains(id);
            bool raised = mine && (PointFile.IsMatch(f.Path) || FlagFile.IsMatch(f.Path) || RequestFile.IsMatch(f.Path));
            bool ok = !bad && job.Role switch
            {
                "framer" => f.Path == "frame.md" || raised,
                "surveyor" => f.Path is "survey.md" or "pack/purpose-index.md" or "pack/vocabulary.md" || raised,
                "decomposer" => spec || raised,
                "binder" => f.Path == job.Target + "/binding.md" || spec || raised,
                "question-writer" => raised,
                "builder" => raised || f.Path.StartsWith("code/"),
                "comparer" => raised || (mine && EvidenceFile.IsMatch(f.Path)),
                _ => false,
            };
            if (!ok)
            {
                refused.Add(f.Path);
                T.WriteText(Path.Combine(callDir, "not-applied", T.Slug(f.Path) + ".txt"), f.Content);
                continue;
            }
            string dest = f.Path.StartsWith("pack/") ? Path.Combine(a.PackDir, f.Path["pack/".Length..])
                : f.Path.StartsWith("code/") ? Path.Combine(a.FindNode(job.Target)!.CodeDir(job.Variant), f.Path["code/".Length..].Replace('/', Path.DirectorySeparatorChar))
                : a.Rel(f.Path);
            string? offered = f.Path.EndsWith("/spec.md") && File.Exists(dest) ? T.Get(T.Read(dest), "OFFERS") : null;
            T.WriteText(dest, f.Content);
            written.Add(f.Path);

            // What Espalier, not the role, decides about a new file.
            if (f.Path.EndsWith("/spec.md"))
            {
                var n = new Node(a, f.Path[..^"/spec.md".Length]);
                T.Remove(n.L, "CHOSEN"); T.Remove(n.L, "EVIDENCE"); T.Remove(n.L, "STALE BECAUSE");
                if (T.Get(n.L, "PIECE") == null) T.Set(n.L, "PIECE", n.Piece);
                if (offered != null && Plain(offered) != Plain(T.Get(n.L, "OFFERS"))) offersChanged.Add(n.Piece);
                if (job.Role == "decomposer") { n.Supersede("the spec was written again"); n.Set("STATE", "draft"); }
                else n.Set("STATE", n.Key == job.Target ? "draft" : (T.Get(n.L, "STATE") ?? "draft"));
            }
            else if (PointFile.IsMatch(f.Path))
            {
                var p = new Point(a, f.Path.Split('/')[1]);
                T.Set(p.L, "POINT", p.Id);
                if (T.Get(p.L, "RAISED BY") == null) T.Set(p.L, "RAISED BY", $"{job.Role} on {piece}");
                if (T.Get(p.L, "FOR") == null) T.Set(p.L, "FOR", "owner");
                p.Set("STATE", "open");
            }
            else if (FlagFile.IsMatch(f.Path) || RequestFile.IsMatch(f.Path))
            {
                var l = T.Read(dest);
                bool flag = f.Path.StartsWith("flags/");
                T.Set(l, flag ? "FLAG" : "REQUEST", Path.GetFileNameWithoutExtension(f.Path));
                if (flag && T.Get(l, "BY") == null) T.Set(l, "BY", $"{piece}/{job.Variant}");
                T.Set(l, "STATE", flag ? "held" : "open");
                T.Write(dest, l);
            }
        }
        // What a piece offers changed: every spec that uses it is stale, unless this reply wrote it again too.
        foreach (var changed in offersChanged)
            Flow.SpreadOffer(a, changed, written);

        // An id that was taken but never filled is given back.
        foreach (var id in created)
        {
            var empty = a.Rel(id[0] == 'F' ? $"flags/{id}.md" : $"requests/{id}.md");
            if (id[0] is 'F' or 'R' && File.Exists(empty) && new FileInfo(empty).Length == 0) File.Delete(empty);
        }
        string extra = refused.Count > 0 ? $" (not applied, kept in the call folder: {string.Join(", ", refused)})" : "";

        string? Val(string label) => T.Label(rest, label);
        string One(string label) => T.OneLine(Val(label));
        bool None(string s) => s.Length == 0 || s.TrimEnd('.').ToUpperInvariant() is "NONE" or "NOTHING";

        switch (job.Role)
        {
            case "framer":
                return a.Has("frame.md") ? "ok" + extra : "unusable: no frame.md in the reply" + extra;

            case "surveyor":
                return a.Has("survey.md") ? "ok" + extra : "unusable: no survey.md in the reply" + extra;

            case "decomposer":
            {
                var n = a.FindNode(job.Target);
                if (n == null) return "unusable: no spec for " + job.Target + extra;
                bool kids = a.Nodes().Any(k => k.ParentKey == n.Key && !k.IsAlt);
                if (job.Variant == "revise")
                {
                    if (!written.Contains(job.Target + "/spec.md")) return "unusable: the stale spec was not written again" + extra;
                    n.Set("REVISED", ((int.TryParse(T.Get(n.L, "REVISED"), out var times) ? times : 0) + 1).ToString());
                    // A different spec for the same piece is written again too, unless this reply already did.
                    foreach (var alt in a.Nodes().Where(x => x.ParentKey == n.Key && x.IsAlt && x.State != "stale" && !written.Contains(x.Key + "/spec.md")))
                    {
                        alt.Supersede($"{n.Piece} was written again");
                        T.Set(alt.L, "STALE BECAUSE", $"{n.Piece}, the spec it is an alternative to, was written again");
                        alt.Set("STATE", "stale");
                    }
                    return "ok" + extra;
                }
                return n.Plan > 0 || kids ? "ok" + extra : "unusable: neither pieces nor a plan came back" + extra;
            }

            case "binder":
            {
                var n = a.FindNode(job.Target);
                if (n == null || !a.Has(job.Target + "/binding.md")) return "unusable: no binding.md in the reply" + extra;
                n.Set("STATE", "bound");
                return "ok" + extra;
            }

            case "question-writer":
            {
                var kind = One("KIND").ToUpperInvariant().Split(' ')[0];
                if (kind is not ("DEFECT" or "SETTLED" or "CHOICE")) return "unusable: no KIND line" + extra;
                var p = new Point(a, job.Target);
                T.WriteText(p.BriefFile(job.Model), reply);
                T.Add(p.L, "KIND", $"{job.Model} {kind.ToLowerInvariant()}");
                p.Save();
                return "ok" + extra;
            }

            case "pushback":
            {
                var verdict = One("VERDICT").ToUpperInvariant().Split(' ')[0].Trim('.', '*');
                if (verdict is not ("ACCEPT" or "NOTICE" or "CLARIFY" or "OBJECT")) return "unusable: no VERDICT line";
                var p = new Point(a, job.Target);
                var ans = AnswerFor(p, job.Variant);
                if (ans == null) return "unusable: the answer is gone";
                T.WriteText(Path.Combine(p.Dir, $"pushback-a{ans.N}-{job.Model}.md"), reply);
                string line = $"{job.Model} {verdict}";
                if (!None(One("CHANGES"))) line += $" | changes: {One("CHANGES")}";
                if (!None(One("FOLLOW-UP"))) line += $" | follow-up: {One("FOLLOW-UP")}";
                ans.AddLine("PUSHBACK", line);
                if (ans.ByMethod && ans.Status == "proposed")
                {
                    if (verdict is "ACCEPT" or "NOTICE") { ans.Put("STATUS", "current"); T.Set(p.L, "STATE", "answered"); }
                    else { ans.Put("STATUS", "sent back"); T.Set(p.L, "ROUTE", "ask"); }
                    p.Save();
                }
                p.SaveAnswers();
                return "ok";
            }

            case "collision":
            {
                T.WriteText(a.Rel($"points/collisions/{job.Variant}-{job.Model}.md"), reply);
                var known = a.Points().ToDictionary(p => p.Id);
                foreach (var c in T.LabelAll(rest, "COLLISION"))
                {
                    var hit = Regex.Matches(c, @"P\d{4}").Select(m => m.Value).Distinct().Where(known.ContainsKey).OrderBy(x => x).ToList();
                    if (hit.Count == 0) continue;
                    string tag = $"[{string.Join(", ", hit)}]";
                    string text = T.OneLine(Regex.Replace(c, @"^[P\d,\s]+(and\s+P\d+)?\s*:\s*", ""));
                    foreach (var id in hit)
                    {
                        var p = known[id];
                        if (T.All(p.L, "COLLISION").Any(x => x.StartsWith(tag))) continue;
                        T.Add(p.L, "COLLISION", $"{tag} {text} (found by {job.Model})");
                        T.Set(p.L, "ROUTE", "ask");
                        p.Set("STATE", "open");
                    }
                }
                return "ok";
            }

            case "answer-writer":
            {
                var rule = One("RULE AS READ");
                if (rule.Length == 0) return "unusable: no RULE AS READ line";
                var p = new Point(a, job.Target);
                var ans = AnswerFor(p, job.Variant);
                if (ans == null) return "unusable: the answer is gone";
                ans.Put("RULE AS READ", rule);
                ans.Put("ADDED", None(One("ADDED")) ? "NONE" : One("ADDED"));
                if (One("CONSEQUENCE").Length > 0) ans.Put("CONSEQUENCE", One("CONSEQUENCE"));
                if (One("WHY IT CHANGED").Length > 0) ans.Put("WHY IT CHANGED", One("WHY IT CHANGED"));
                p.SaveAnswers();
                return "ok";
            }

            case "builder":
            {
                var n = a.FindNode(job.Target);
                if (n == null) return "unusable: the spec is gone";
                var dir = n.CodeDir(job.Variant);
                if (!Directory.Exists(dir) || !Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Any())
                    return "unusable: no code was written" + extra;
                var v = new List<string>
                {
                    $"VERSION: {n.Piece}/{job.Variant}",
                    $"BUILT BY: {job.Model}",
                    $"CODE: {dir}",
                    $"USED: {One("USED")}",
                    $"NOT USED: {(None(One("NOT USED")) ? "NONE" : One("NOT USED"))}",
                };
                var assumes = T.LabelAll(rest, "ASSUMES").SelectMany(x => x.Split('\n')).Select(T.OneLine).Where(x => !None(x)).ToList();
                v.AddRange(assumes.Select(x => $"ASSUMES: {x}"));
                v.Add($"FLAGS: {string.Join(", ", created.Where(i => i[0] == 'F').OrderBy(i => i).DefaultIfEmpty("NONE"))}");
                v.Add($"RAN: {One("RAN")}");
                T.Write(n.VersionFile(job.Variant), v);
                if (n.State == "bound") n.Set("STATE", "building");
                return "ok" + extra;
            }

            case "comparer":
            {
                var n = a.FindNode(job.Target);
                var evidence = created.FirstOrDefault(i => i[0] == 'E');
                if (n == null || evidence == null || Val("FORWARD") == null) return "unusable: no evidence file or no FORWARD line" + extra;
                T.Set(n.L, "EVIDENCE", evidence);
                n.Set("STATE", "compared");
                var live = a.Nodes().Where(x => x.Key == n.Key || (x.ParentKey == n.Key && x.IsAlt))
                    .SelectMany(s => s.Live().Select(v => $"{s.Piece}/{v.Name}")).ToList();
                var forward = Regex.Split(One("FORWARD"), @"[,;\s]+").Select(x => x.Trim('`', '.'))
                    .Select(x => live.FirstOrDefault(l => l == x || l.EndsWith("/" + x))).FirstOrDefault(x => x != null);
                if (forward != null) Flow.Choose(a, n, forward);
                return "ok" + (forward == null ? " (no version went forward)" : "") + extra;
            }

            case "repair":
            {
                var file = a.Rel($"requests/{job.Target}.md");
                if (Val("CHANGE") == null) return "unusable: no CHANGE line";
                var l = T.Read(file);
                T.Set(l, "CHANGE", One("CHANGE"));
                T.Set(l, "STATE", "sent");
                T.Write(file, l);
                return "ok";
            }
        }
        return "unusable: unknown role";
    }
}
