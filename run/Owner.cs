using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// What a person decides: an answer to a point, a reply about it, a read-back confirmed, a held guess, a request,
/// and what they say about the whole application.
/// The command line and the answering page both record through here, so the two cannot differ.
/// </summary>
static class Owner
{
    static string Who(App a, string seat, string? by) => by ?? a.PeopleFor(seat).FirstOrDefault() ?? Environment.UserName;

    /// <summary>How a line of frame-stale.md starts when it holds something the owner said about the whole application.</summary>
    public const string Said = "OWNER SAID:";

    /// <summary>A reply that answers nothing in particular: the person's own words about their answer.</summary>
    public const string OwnWords = "in their own words";

    /// <summary>
    /// Records what the owner says about the whole application, or about how the questions are going.
    /// It goes into the description word for word, under what was said before. The frame is then
    /// written again from the description, and questions that no longer arise are dropped.
    /// </summary>
    public static string Say(App a, string text, string? by = null)
    {
        if (text.Trim().Length == 0) throw new EspalierError("Say it after the command, in your own words.");
        by = Who(a, "owner", by);
        using (a.Lock())
        {
            bool first = !Flow.Described(a);
            if (!Note(a, text, by, "")) return "That is in the description already, word for word. Nothing was added.";
            a.Ledger("owner", by, "app", "description.md", 0, first ? "described" : "said");
        }
        return a.Has("frame.md")
            ? "Recorded in the description. The frame is written again from it, questions that no longer arise are dropped, and what it was taken to mean is read back to you."
            : "Recorded in the description. The frame is written from it.";
    }

    /// <summary>
    /// Puts the owner's words into the description, and has the frame written again. False when the
    /// description holds those words already. The caller holds the application's lock.
    /// </summary>
    public static bool Note(App a, string text, string by, string where)
    {
        static string Plain(string x) => Regex.Replace(x.ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();
        var file = a.Rel("description.md");
        string body = text.Replace("\r\n", "\n").Trim(), was = File.Exists(file) ? T.ReadText(file) : "";
        bool first = !Flow.Described(a);
        if (!first && Plain(was).Contains(Plain(body))) return false;
        string on = $"{DateTime.Now:yyyy-MM-dd}{(where.Length > 0 ? ", " + where : "")}";
        // The first words are the description itself, below the lines that say what to write, as if written in the file.
        T.WriteText(file, first ? (was.TrimEnd().Length > 0 ? was.TrimEnd() + "\n\n" : "") + body + "\n"
                                : was.TrimEnd() + $"\n\nSaid later by {by} about the whole application ({on}):\n{body}\n");
        if (a.Has("frame.md")) T.Append(a.Rel("frame-stale.md"), $"{Said} ({on}) {T.OneLine(body)}");
        return true;
    }

    /// <summary>
    /// Asks for all the questions to be looked over at once: the overseer reads every answer and
    /// every open question together, and leaves the owner the few that only they can settle.
    /// </summary>
    public static string Oversee(App a, string? by = null)
    {
        by = Who(a, "owner", by);
        using (a.Lock())
        {
            if (a.Points().Count == 0) throw new EspalierError("There are no questions to look over yet.");
            Look(a, by);
            a.Ledger("owner", by, "app", "oversee.md", 0, "asked for the questions to be looked over");
        }
        return "The questions will be looked over together at the next run. What was done with them is read back to you.";
    }

    /// <summary>
    /// Leaves the request for a look over the questions. Where the owner said the last look was not
    /// right, their words and what that look did go with it. The caller holds the application's lock.
    /// </summary>
    static void Look(App a, string by, Point? last = null, string words = "")
    {
        var lines = new List<string> { $"ASKED BY: {by}", $"ASKED: {T.Now()}" };
        if (last != null) lines.AddRange(new[] { $"AFTER: {last.Id}", "", words });
        T.Write(a.Rel("oversee.md"), lines);
    }

    /// <summary>Brings back a question that was dropped. Nothing is final, and that holds for dropping too.</summary>
    public static string Restore(App a, Point p, string? by = null)
    {
        by = Who(a, p.For, by);
        using (a.Lock())
        {
            p = new Point(a, p.Id);
            if (!p.Dropped) throw new EspalierError($"{p.Id} was not dropped, so there is nothing to bring back.");
            BringBack(a, p);
            a.Ledger("owner", by, p.Id, "", 0, "brought back");
            return $"{p.Id}: brought back. {(p.State == "answered" ? "Its answer stands again." : "It is asked again.")}";
        }
    }

    /// <summary>The caller holds the application's lock.</summary>
    public static void BringBack(App a, Point p)
    {
        T.Remove(p.L, "DROPPED");
        T.Remove(p.L, "SET ASIDE");
        p.Set("STATE", p.Answers.Any(x => x.Status == "current") ? "answered" : "open");
        // What rests on it is written again, and so is the frame.
        Flow.Spread(a, p.Id, "was brought back");
    }

    /// <summary>Records an answer word for word. It is read back and pushed back on before it is built on.</summary>
    public static string Answer(App a, Point p, string text, string? by = null)
    {
        if (text.Trim().Length == 0) throw new EspalierError("Give the answer after the point id.");
        by = Who(a, p.For, by);
        using (a.Lock())
        {
            p = new Point(a, p.Id);
            // A point that reads back what the owner said about the whole application needs no model.
            // "a" is yes: what was read back stands. Anything else is the owner saying it again, and
            // goes where the first saying went.
            if (p.ReadsBack && !p.Dropped)
            {
                bool yes = Regex.IsMatch(text.Trim(), @"^\(?a\)?[.!]?$|^yes\b", RegexOptions.IgnoreCase);
                string words = Regex.Replace(text.Trim(), @"^\(?b\)?[.:]?\s*", "", RegexOptions.IgnoreCase);
                if (!yes && words.Length == 0) throw new EspalierError($"{p.Id}: say in your own words what is wrong.");
                var said = p.NewAnswer(by, text, "current");
                said.Put("RULE AS READ", p.RuleNow);
                p.SaveAnswers();
                if (yes)
                {
                    said.AddLine("CONFIRMED", $"{by} {DateTime.Now:yyyy-MM-dd}");
                    p.SaveAnswers();
                    p.Set("STATE", "answered");
                    a.Ledger("owner", by, p.Id, $"answer {said.N}", 0, "confirmed");
                    return p.Oversaw ? $"{p.Id}: what was done with the questions stands." : $"{p.Id}: that stands as what you want now.";
                }
                // What was done with the questions was not right: they are looked over again, with these words in hand.
                if (p.Oversaw)
                {
                    Look(a, by, p, words);
                    T.Set(p.L, "DROPPED", $"the owner said it was not right ({DateTime.Now:yyyy-MM-dd})");
                    p.Set("STATE", "dropped");
                    a.Ledger("owner", by, p.Id, $"answer {said.N}", 0, "said of the look over the questions");
                    return $"{p.Id}: recorded. The questions are looked over again with what you said in hand, and what is done is read back to you again.";
                }
                Note(a, words, by, $"in answer to {p.Id}");
                T.Set(p.L, "DROPPED", $"the owner said it was not right ({DateTime.Now:yyyy-MM-dd})");
                p.Set("STATE", "dropped");
                a.Ledger("owner", by, p.Id, $"answer {said.N}", 0, "said");
                return $"{p.Id}: recorded as something you said about the whole application. The frame is written again from it, and it is read back to you again.";
            }
            foreach (var old in p.Answers.Where(x => x.Status == "new")) old.Put("STATUS", $"superseded by {p.Answers.Count + 1}");
            var ans = p.NewAnswer(by, text, "new");
            p.SaveAnswers();
            Undecide(p);
            // An answer of the person's own replaces what a model answered in their place, and the point is no longer put to them.
            T.Remove(p.L, "PUT TO OWNER");
            p.Set("STATE", "open");
            a.Ledger("owner", by, p.Id, $"answer {ans.N}", 0, "answered");
            return $"{p.Id}: recorded as answer {ans.N}. It will be read back and pushed back on; nothing is final yet.";
        }
    }

    /// <summary>
    /// Records what the person replies about their last answer. The answer is kept word for word, with
    /// every reply under it, and the whole is read back and pushed back on again. A reply is to a
    /// pushback model by name, to "added" (what the read-back added), or to "" (in their own words,
    /// to nothing in particular).
    /// </summary>
    public static string Reply(App a, Point p, IEnumerable<(string To, string Text)> replies, string? by = null, int? shown = null)
    {
        var given = replies.Select(r => (To: r.To.Trim(), Text: T.OneLine(r.Text).Replace('|', '/'))).Where(r => r.Text.Length > 0).ToList();
        if (given.Count == 0) throw new EspalierError($"{p.Id}: write a reply first.");
        by = Who(a, p.For, by);
        using (a.Lock())
        {
            p = new Point(a, p.Id);
            var last = p.Last;
            if (last == null || last.ByMethod) throw new EspalierError($"{p.Id} has no answer of yours to reply about. Answer it first.");
            if (last.InPlace) throw new EspalierError($"{p.Id} was answered by the {last.Role}, not by you. Give your own answer, or confirm it to leave it as it is.");
            if (shown is { } n && n != last.N) throw new EspalierError($"{p.Id}: a newer answer was recorded after that page was shown, so nothing was recorded now.");
            var asks = Board.Asks(p, last);
            var lines = last.Replies.Select(r => $"{r.To} | {r.Text}").ToList();
            foreach (var (to, text) in given)
            {
                bool added = last.Get("ADDED") is { Length: > 0 } was && was.Trim().ToUpperInvariant() != "NONE";
                string about = to.Length == 0 || (to == "added" && !added) ? OwnWords
                    : to == "added" ? $"the read-back added: {last.Get("ADDED")}"
                    : asks.FirstOrDefault(x => x.Model == to) is { } ask ? $"{ask.Model} {(ask.Objects ? "objected" : "asked")}: {(ask.Text.Length > 0 ? ask.Text : ask.Reasons)}"
                    : Board.Doubts(p, last).FirstOrDefault(d => d.Model == to) is { Model: not null } doubt ? $"{to} doubted: {doubt.Text}"
                    : throw new EspalierError($"{p.Id}: {to} put nothing to you about answer {last.N}.");
                lines.Add($"{T.OneLine(about).Replace('|', '/')} | {text}");
            }
            foreach (var old in p.Answers.Where(x => x.Status == "new")) old.Put("STATUS", $"superseded by {p.Answers.Count + 1}");
            var ans = p.NewAnswer(by, last.Get("AS TYPED"), "new");
            foreach (var line in lines) ans.AddLine("REPLY", line);
            p.SaveAnswers();
            Undecide(p);
            p.Set("STATE", "open");
            a.Ledger("owner", by, p.Id, $"answer {ans.N}", 0, "replied");
            return $"{p.Id}: recorded as answer {ans.N}: your answer as you gave it, with {(given.Count == 1 ? "your reply" : $"your {given.Count} replies")} under it. It will be read back again; nothing is final yet.";
        }
    }

    /// <summary>The owner answers a point that was decided for them: it is theirs again, and is asked like any other.</summary>
    public static void Undecide(Point p)
    {
        if (p.Route != "decided") return;
        T.Set(p.L, "ROUTE", "ask");
        T.Remove(p.L, "DECIDED");
    }

    /// <summary>The read-back is right: it becomes the current answer.</summary>
    public static string Confirm(App a, Point p, string? by = null)
    {
        by = Who(a, p.For, by);
        using (a.Lock())
        {
            p = new Point(a, p.Id);
            var ans = p.Last;
            if (ans == null || ans.Status is not ("read back" or "current" or "proposed"))
                throw new EspalierError($"{p.Id} has no read-back to confirm{(ans != null ? $" (its last answer is '{ans.Status}')" : "")}.");
            ans.Put("STATUS", "current");
            ans.AddLine("CONFIRMED", $"{by} {DateTime.Now:yyyy-MM-dd}");
            p.SaveAnswers();
            // Confirming what a model answered in their place leaves it as it is: it is the person's rule now, and the stand-in is shown so.
            T.Remove(p.L, "PUT TO OWNER");
            p.Set("STATE", "answered");
            a.Ledger("owner", by, p.Id, $"answer {ans.N}", 0, ans.InPlace ? $"left as the {ans.Role} answered it" : "confirmed");
            return ans.InPlace ? $"{p.Id}: the {ans.Role}'s answer stands, as yours. Rule: {p.RuleNow}" : $"{p.Id}: confirmed. Rule: {p.RuleNow}";
        }
    }

    /// <summary>
    /// The owner looked over what was decided for them and leaves it as it is. On an answer a model gave in their place, that is
    /// confirming it. Otherwise it decides nothing: the point stays decided and can be overturned as before. Only the
    /// ledger says so, with the rule as it stood, so that the point is put on the list again if its rule changes.
    /// </summary>
    public static string Leave(App a, Point p, string? by = null)
    {
        if (new Point(a, p.Id).Last is { InPlace: true, Status: "read back" or "current" }) return Confirm(a, p, by);
        by = Who(a, p.For, by);
        using (a.Lock())
        {
            p = new Point(a, p.Id);
            if (Board.Stage(p) != "decided") throw new EspalierError($"{p.Id} was not decided for you, so there is nothing to leave as it is.");
            a.Ledger("owner", by, p.Id, "", 0, $"left as {DecidedBy(p)} decided it: {T.OneLine(p.RuleNow)}");
            return $"{p.Id}: left as it is. It is put on the list again if its rule changes. Rule: {p.RuleNow}";
        }
    }

    /// <summary>Who decided a point for the owner: the overseer, or the role that raised it with a proposal.</summary>
    public static string DecidedBy(Point p) => T.Get(p.L, "DECIDED") != null ? "the overseer" : $"the {p.RaisedByRole}";

    /// <summary>
    /// The points the owner left as they were decided, each with the rule as it stood then, from the ledger. The
    /// latest line for a point counts.
    /// </summary>
    public static Dictionary<string, string> LeftAsIs(App a)
    {
        var left = new Dictionary<string, string>();
        foreach (var l in T.Read(a.Rel("ledger.md")))
        {
            var f = l.Split(" | ");
            if (f.Length < 7 || f[1] != "owner") continue;
            var m = Regex.Match(string.Join(" | ", f.Skip(6)), @"^left as .+? decided it: (.*)$");
            if (m.Success) left[f[3]] = m.Groups[1].Value;
        }
        return left;
    }

    /// <summary>A held guess is confirmed or overturned; a request to the platform is merged or declined.</summary>
    /// <summary>
    /// What the maintainer says about how a request is to be met: which of the ways open they want,
    /// or a limit on the change. It is kept on the request in their own words and repair is given
    /// it. It decides nothing. The request stays as it was until it is merged or declined.
    /// </summary>
    public static string Told(App a, string id, string words, string? by = null)
    {
        id = id.ToUpperInvariant();
        words = T.OneLine(words);
        if (words.Length == 0) throw new EspalierError("Say what the maintainer said, in quotes: espalier request <request> say \"<their words>\"");
        var file = a.Rel($"requests/{id}.md");
        if (!Regex.IsMatch(id, @"^R\d+$") || !File.Exists(file)) throw new EspalierError($"No request {id}.");
        using (a.Lock())
        {
            var l = T.Read(file);
            string who = by ?? Environment.UserName;
            T.Add(l, MaintainerSaid, $"{words} ({who}, {DateTime.Now:yyyy-MM-dd})");
            T.Write(file, l);
            a.Ledger("platform-maintainer", who, id, "", 0, "said how it is to be met");
        }
        return $"{id}: kept on the request, and given to repair. To start the change: espalier call repair {id}";
    }

    /// <summary>
    /// The owner accepts an assembled version: the one chosen now, or one they name. It is recorded
    /// on that version with what they said. Nothing stops and nothing is frozen: it marks a build
    /// they have tried and will come back to.
    /// </summary>
    public static string Accept(App a, string? version, string note, string? by = null)
    {
        var root = a.FindNode("tree") ?? throw new EspalierError("The application is not broken down yet, so there is nothing to accept.");
        var built = root.Versions();
        if (built.Count == 0) throw new EspalierError("The application has not been assembled yet, so there is nothing to accept.");
        string name = version is { Length: > 0 } ? version.Split('/')[^1] : (root.Chosen ?? built[^1].Name).Split('/')[^1];
        if (built.All(v => v.Name != name)) throw new EspalierError($"No assembled version {name}. There {(built.Count == 1 ? "is" : "are")}: {string.Join(", ", built.Select(v => v.Name))}.");
        string who = by ?? Environment.UserName;
        using (a.Lock())
        {
            var record = T.Read(root.VersionFile(name));
            T.Set(record, Flow.Accepted, $"{T.Now()} : by {who}{(T.OneLine(note).Length > 0 ? " : " + T.OneLine(note) : "")}");
            root.WriteVersion(name, record);
            a.Ledger("owner", who, $"{root.Piece}/{name}", "", 0, "accepted" + (T.OneLine(note).Length > 0 ? ": " + T.OneLine(note) : ""));
        }
        int later = a.Issues().Count(i => i.State == "later");
        return $"{root.Piece}/{name}: accepted. It is in {root.CodeOf(name)}. The work goes on: {later} {(later == 1 ? "issue is" : "issues are")} kept for later, and the next run takes them up, most serious first.";
    }

    /// <summary>
    /// Something the owner found, in their own words. It becomes an issue and is weighed like any
    /// other. A piece they name is where it starts; triage says where the change goes.
    /// </summary>
    /// <param name="standing">
    /// Null for an owner. For anyone else, what they are here: the seat they hold, or "guest". What they wrote down is
    /// then a report, which holds nothing up and which no role is given until an owner takes it up. Every role works
    /// with tools on the owner's computer, and the owner gave this person no say in what is built.
    /// </param>
    public static string NewIssue(App a, string words, string? on, string? by = null, string? weight = null, string? standing = null)
    {
        words = T.OneLine(words);
        if (words.Length == 0) throw new EspalierError("Say what is wrong, in quotes: espalier issue \"<what you saw>\" [--on <piece>] [--weight <weight>]");
        // The owner may say how much it matters. Triage then keeps that weight, and says only where the change goes.
        string? level = weight == null ? null : Issue.Levels.FirstOrDefault(l => l.Equals(T.OneLine(weight).Replace('-', ' '), StringComparison.OrdinalIgnoreCase))
            ?? throw new EspalierError($"A weight is one of: {string.Join(", ", Issue.Levels)}. In quotes where it has spaces: --weight \"nice to have\"");
        var pieces = new List<string>();
        if (on is { Length: > 0 })
            foreach (string name in on.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0))
                pieces.Add(a.FindNode(name) is { IsAlt: false } n && n.Key != "tree" ? n.Piece : throw new EspalierError($"No piece {name}."));
        string who = by ?? Environment.UserName;
        using (a.Lock())
        {
            if (standing != null)
            {
                var report = a.NewIssue(words, $"{(standing.StartsWith("owner", StringComparison.OrdinalIgnoreCase) ? "guest" : standing)} ({who}, {DateTime.Now:yyyy-MM-dd})", "", pieces,
                    a.FindNode("tree")?.Chosen ?? "", "", "reported", $"{who} wrote it down, and is not an owner. An owner takes it up or drops it. Until then nothing waits on it, and nothing is built from it.");
                a.Ledger("owner", who, report.Id, "", 0, "reported an issue");
                return $"{report.Id}: recorded under your name. An owner takes it up or drops it, and nothing is built from it until then.";
            }
            var issue = a.NewIssue(words, $"owner ({who}, {DateTime.Now:yyyy-MM-dd})", "", pieces, a.FindNode("tree")?.Chosen ?? "", "");
            if (level != null) issue.Set(Issue.OwnerWeighs, level);
            a.Ledger("owner", who, issue.Id, "", 0, "raised an issue" + (level != null ? $", weighed as {level}" : ""));
            return level != null
                ? $"{issue.Id}: recorded as {level}. The next run says where the change goes{(Array.IndexOf(Issue.Levels, level) <= 1 ? " and sends it to be fixed" : " and keeps it for later")}."
                : $"{issue.Id}: recorded. It is weighed at the next run. To have it fixed whatever its weight: espalier issue {issue.Id} fix";
        }
    }

    /// <summary>
    /// What the owner decides about an issue: fix it now, keep it for later, or drop it. What they
    /// add in words is kept on it. Fixing sends it to the pieces it names, with the count of earlier
    /// tries started over, since it is the owner who asks. One that names no piece is weighed again,
    /// and triage is told the owner wants it fixed, so that it says where.
    /// </summary>
    public static string DecideIssue(App a, string id, string what, string words, string? by = null)
    {
        what = what.ToLowerInvariant();
        if (what is not ("fix" or "later" or "drop" or "weigh"))
            throw new EspalierError("An issue is decided as fix, later or drop: espalier issue <issue> fix|later|drop [\"<your words>\"]. One that someone else reported is taken up, to be weighed, with: espalier issue <issue> weigh");
        using (a.Lock()) return DecideIssueHere(a, id.ToUpperInvariant(), what, words, by ?? Environment.UserName);
    }

    /// <summary>The same, for the owner or for the stand-in in their place. The caller holds the application's lock.</summary>
    public static string DecideIssueHere(App a, string id, string what, string words, string who)
    {
        bool standIn = StandInWork.IsStandIn(who);
        if (!Regex.IsMatch(id, @"^I\d+$")) throw new EspalierError($"No issue {id}.");
        var issue = new Issue(a, id);
        if (issue.L.Count == 0) throw new EspalierError($"No issue {id}.");
        if (issue.State is "merged") throw new EspalierError($"{id} was merged into {T.Get(issue.L, "MERGED INTO")}. Decide that one.");
        bool reported = issue.Reported;
        if (what == "weigh" && !reported) throw new EspalierError($"{id} is not a report that waits to be taken up: it is {issue.State}. Decide it as fix, later or drop.");
        // What someone who is not an owner wrote down is an owner's own to take up or to drop. Nobody does that in their place.
        if (reported && standIn) return $"ok (set aside: {id} waits for an owner themselves)";
        if (T.OneLine(words).Length > 0) T.Add(issue.L, "OWNER SAID", $"{T.OneLine(words)} ({who}, {DateTime.Now:yyyy-MM-dd})");
        if (reported && what == "drop")
        {
            // No role was given it, and it is not put on the owner's record either, which the stand-in is given.
            T.Set(issue.L, "BECAUSE", $"dropped by {who}, before any role was given it");
            issue.Set("STATE", "dropped");
            a.Ledger("owner", who, id, "", 0, "issue: drop");
            return $"{id}: dropped. No role was given it.";
        }
        if (reported)
        {
            T.Set(issue.L, Issue.TakenUp, $"{who}, {DateTime.Now:yyyy-MM-dd}");
            T.Remove(issue.L, "BECAUSE");
        }
        StandInWork.Clear(issue.L);
        if (!standIn)
        {
            StandInWork.Overtaken(issue.L);
            T.Set(issue.L, StandInWork.OwnerDecided, $"{what} ({who}, {DateTime.Now:yyyy-MM-dd})");
        }
        string said;
        switch (what)
        {
            case "weigh":
                issue.Set("STATE", "found");
                said = $"{id}: taken up. It is weighed at the next run, like an issue of your own.";
                break;
            case "later":
                T.Set(issue.L, "RANK", (a.Issues().Count(i => i.State == "later") + 1).ToString());
                issue.Set("STATE", "later");
                said = $"{id}: kept for later. Nothing is built on it.";
                break;
            case "drop":
                T.Set(issue.L, "BECAUSE", $"dropped by {who}");
                issue.Set("STATE", "dropped");
                said = $"{id}: dropped.";
                break;
            default:
                T.Remove(issue.L, "ROUNDS");
                if (issue.Level > 1) T.Set(issue.L, "WEIGHT", "serious");
                if (issue.On.Any(p => a.FindNode(p) is { IsAlt: false }))
                {
                    issue.Save();
                    said = Flow.Fix(a, issue) + ".";
                }
                else
                {
                    T.Set(issue.L, "OWNER WANTS", standIn ? "fixed now, said by the stand-in in their place" : "fixed now");
                    issue.Set("STATE", "found");
                    said = $"{id}: to be fixed. It names no piece yet, so it is weighed again at the next run to find where the change goes.";
                }
                break;
        }
        a.Ledger(standIn ? Flow.StandInName : "owner", who, id, "", 0, $"issue: {what}");
        return said;
    }

    /// <summary>
    /// What a run does by itself when the work in hand is done, for an orchestration that is not a
    /// run: a Project's desk asks for it when the board shows nothing ready and nothing running. The
    /// changes that waited on built pieces are taken, or else the issues kept for later.
    /// </summary>
    public static string Onward(App a)
    {
        using (a.Lock())
        {
            Flow.Tidy(a);
            var notes = new List<string>();
            var ready = Flow.Ready(a, notes);
            if (ready.Count > 0)
                return $"Not yet: {ready.Count} {(ready.Count == 1 ? "call is" : "calls are")} ready to run. This is for when the work in hand is done.";
            if (a.Calls().Any(c => c.Result == "running"))
                return "Not yet: a call is still running. This is for when the work in hand is done.";
            string said = Flow.WhenQuiet(a) ?? "Nothing waited: no change on a built piece, and no issue kept for later that names a piece.";
            Flow.Tidy(a);
            notes.Clear();
            Board.Write(a, Flow.Ready(a, notes), Array.Empty<Job>(), notes);
            return said;
        }
    }

    /// <summary>
    /// Everything that gave up after two tries is to be tried again. A run that is going takes it up at once: it looks
    /// at the ledger. Nothing is started here.
    /// </summary>
    public static string TryAgain(App a, string? by = null)
    {
        using (a.Lock())
        {
            var gaveUp = new List<Job>();
            Flow.Ready(a, new List<string>(), gaveUp: gaveUp);
            if (gaveUp.Count == 0) return "Nothing has given up, so there is nothing to try again.";
            string who = by ?? a.PeopleFor("owner").FirstOrDefault() ?? Environment.UserName, what = gaveUp.Count == 1 ? "1 piece of work that gave up" : $"{gaveUp.Count} pieces of work that gave up";
            Tries.StartOver(a, $"{who} asked for it");
            a.Ledger("owner", who, "app", Tries.File, 0, $"asked for {what} to be tried again");
            var notes = new List<string>();
            Board.Write(a, Flow.Ready(a, notes), Array.Empty<Job>(), notes);
            return $"{char.ToUpperInvariant(what[0])}{what[1..]} {(gaveUp.Count == 1 ? "is" : "are")} tried again.";
        }
    }

    /// <summary>
    /// Who decides while the owner is away: the ask line of roles.md. Nothing puts every question to the stand-in,
    /// critical leaves the big ones to the owner, and shape puts all but details to them.
    /// </summary>
    public static bool WhoDecides(App a, string ask, string? by = null)
    {
        if (ask is not ("nothing" or "critical" or "shape")) throw new EspalierError("Say who decides while you are away: nothing, critical or shape.");
        string file = a.Rel("roles.md");
        using (a.Lock())
        {
            if (a.Asks == ask && Chosen(a)) return false;
            var l = T.Read(file);
            int at = l.FindIndex(x => System.Text.RegularExpressions.Regex.IsMatch(x, @"^ask:\s*\S*\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            if (at >= 0) l[at] = $"ask: {ask}";
            else l.Insert(l.FindIndex(x => x.StartsWith("owner:", StringComparison.OrdinalIgnoreCase)) + 1, $"ask: {ask}");
            T.Write(file, l);
            a.RereadSeats(always: true);
            a.Ledger("owner", by ?? a.PeopleFor("owner").FirstOrDefault() ?? Environment.UserName, "app", "roles.md", 0, ChoseWho + ask);
            return true;
        }
    }

    const string ChoseWho = "chose who decides while they are away: ask: ";

    /// <summary>
    /// The owner chose who decides. A new application's roles.md says ask: shape before anyone was asked, so that line by
    /// itself is no choice.
    /// </summary>
    public static bool Chosen(App a) => a.Asks != "shape" || T.Read(a.Rel("ledger.md")).Any(l => l.Contains(ChoseWho, StringComparison.Ordinal));

    /// <summary>Asks the run that is going in this application to stop: it starts nothing new and ends when its running calls have finished.</summary>
    public static string Stop(App a, string? by = null)
    {
        try
        {
            using (a.Running()) { }
            return "No run is going in this application, so there is nothing to stop.";
        }
        catch (EspalierError)
        {
            T.WriteText(a.Rel(Scheduler.StopFile), $"{by ?? Environment.UserName} {T.Now()}\n");
            return "Asked the run to stop. It starts no new call, and ends when the calls that are running have finished. The answering page, if it is the one running, goes on with your answers only. Ctrl+C in its own window closes it.";
        }
    }

    /// <summary>
    /// Pauses the persistent run that is going in this application until a time. It starts nothing until then but what
    /// deals with the owner's own answers, and goes on by itself after that. Said again, the later word holds.
    /// </summary>
    public static string Pause(App a, string until, string? by = null)
    {
        var at = Persistent.When(until, DateTimeOffset.Now, orKept: false);
        if (Persistent.Now(a) is not { } run)
            throw new EspalierError("Only a run that rests can be paused until a time: one started with Start building on the page, or with espalier run --persist. None is going in this application.");
        if (File.Exists(a.Rel(Scheduler.StopFile))) throw new EspalierError("The run has been asked to stop, and will not go on again by itself.");
        if (Regex.Match(run.Until, @"^until (\d{4}-\d\d-\d\d \d\d:\d\d)$") is { Success: true } ends && string.CompareOrdinal($"{at:yyyy-MM-dd HH:mm}", ends.Groups[1].Value) >= 0)
            throw new EspalierError($"Building goes on until {ends.Groups[1].Value} only, so it would not go on again at {at:yyyy-MM-dd HH:mm}. Pause it until an earlier time, or pause it with no time and start it again when you want it.");
        using (a.Lock()) T.Write(a.Rel(Persistent.PauseFile), new[] { $"UNTIL: {at:yyyy-MM-ddTHH:mm:sszzz}", $"BY: {by ?? Environment.UserName} {T.Now()}" });
        return $"Paused until {at:yyyy-MM-dd HH:mm}. Until then no new call starts, except to deal with your own answers, and the calls that are running finish. Then it goes on by itself. To go on sooner: espalier resume";
    }

    /// <summary>
    /// Gives the seats of this application to the models this computer's file names for them. A seat that a person holds, or
    /// that roles.md does not list, stays as it is.
    /// </summary>
    public static string TakeSeats(App a, string? by = null)
    {
        var machine = new Machine(a.Root);
        var (given, left) = (new List<string>(), new List<string>());
        using (a.Lock())
        {
            var lines = T.Read(a.Rel("roles.md"));
            foreach (var (seat, at, now) in SeatsApart(lines, machine))
            {
                if (T.Get(new[] { lines[at] }, seat)!.Split(',').Any(h => !machine.Models.ContainsKey(h.Trim()))) { left.Add(seat); continue; }
                lines[at] = $"{seat}: {now}";
                given.Add(seat);
            }
            if (given.Count > 0)
            {
                T.Write(a.Rel("roles.md"), lines);
                a.Ledger("owner", by ?? a.PeopleFor("owner").FirstOrDefault() ?? Environment.UserName, "app", "roles.md", 0, $"took this computer's seats: {string.Join(", ", given)}");
            }
            a.RereadSeats(always: true);
        }
        return (given.Count > 0 ? $"{a.Name} now has this computer's models in {string.Join(", ", given)}." : $"Nothing in {a.Name} was changed.") + (left.Count > 0 ? $" A person holds {string.Join(", ", left)}, so that was left." : "");
    }

    /// <summary>The seats an application has given to others than this computer's file names, with the line of roles.md each is on.</summary>
    public static List<(string Seat, int At, string Now)> SeatsApart(List<string> roles, Machine machine) =>
        Computer.Seats.Select(s => (s.Name, At: roles.FindIndex(l => l.StartsWith(s.Name + ":", StringComparison.OrdinalIgnoreCase)), Now: machine.Seat(s.Name) ?? ""))
            .Where(x => x.At >= 0 && x.Now.Length > 0 && T.Get(new[] { roles[x.At] }, x.Name) != x.Now).ToList();

    /// <summary>Has a run that is paused until a time go on now.</summary>
    public static string Resume(App a)
    {
        if (Persistent.Now(a) is not { } run) return "No run is paused in this application. To start one: espalier run --persist";
        if (run.Paused == null) return "The run is not paused.";
        using (a.Lock()) File.Delete(a.Rel(Persistent.PauseFile));
        return "The run goes on now.";
    }

    /// <summary>The owner chooses a version of a piece by hand. What was built on the one chosen before is built again.</summary>
    public static string Choose(App a, string piece, string version, string? by = null)
    {
        using (a.Lock())
        {
            string? was = a.FindNode(piece)?.Chosen;
            string said = Flow.ChooseByHand(a, piece, version, by ?? "the owner");
            var n = a.FindNode(piece)!;
            if (n.Chosen != was) a.Ledger("owner", by ?? Environment.UserName, n.Piece, "", 0, $"chose {n.Chosen} by hand");
            return said;
        }
    }

    /// <summary>
    /// The owner has a piece specified and built again. Its versions are set aside and kept, and why, in their words, is
    /// given to whoever writes its spec again.
    /// </summary>
    public static string BuildAgain(App a, Node n, string? because, string? by = null)
    {
        because = T.OneLine(because ?? "");
        using (a.Lock())
        {
            n.Supersede("marked stale by hand");
            T.Set(n.L, "STALE BECAUSE", because.Length > 0 ? because : "marked by hand");
            n.Set("STATE", "stale");
            a.Ledger("owner", by ?? Environment.UserName, n.Piece, "", 0, "to be built again" + (because.Length > 0 ? $": {because}" : ""));
        }
        return $"{n.Piece}: stale. It is specified and built again at the next run.";
    }

    /// <summary>The line of a request that holds what the maintainer said about it.</summary>
    public const string MaintainerSaid = "MAINTAINER SAID";

    public static string Decide(App a, bool flag, string id, string decided, string? by = null)
    {
        id = id.ToUpperInvariant();
        decided = decided.ToLowerInvariant();
        if (!(flag ? decided is "confirmed" or "overturned" : decided is "merged" or "declined"))
            throw new EspalierError(flag ? "A flag is confirmed or overturned." : "A request is merged or declined.");
        using (a.Lock()) return DecideHere(a, flag, id, decided, by ?? Environment.UserName);
    }

    /// <summary>
    /// The same, for the owner or for the stand-in in their place, with why where that is said. The caller holds the
    /// application's lock. A guess the stand-in overturned can still be confirmed by the owner: the piece is then
    /// read again with that.
    /// </summary>
    public static string DecideHere(App a, bool flag, string id, string decided, string by, string because = "")
    {
        var file = a.Rel($"{(flag ? "flags" : "requests")}/{id}.md");
        if (!Regex.IsMatch(id, flag ? @"^F\d+$" : @"^R\d+$") || !File.Exists(file)) throw new EspalierError($"No {(flag ? "flag" : "request")} {id}.");
        var l = T.Read(file);
        bool standIn = StandInWork.IsStandIn(by);
        bool takenBack = flag && !standIn && decided == "confirmed" && T.Get(l, "STATE") == "overturned" && T.Get(l, StandInWork.Said) != null;
        if (flag && !takenBack && T.Get(l, "STATE") is { } was && was != "held")
            throw new EspalierError($"{id} is no longer held (it is '{was}'), so there is nothing to decide.");
        T.Set(l, "STATE", decided);
        if (takenBack) StandInWork.Overtaken(l);
        T.Write(file, l);
        string why = $"{id} was {(takenBack ? "confirmed by the owner after all" : "overturned")}: {T.Get(l, "ASSUMED")}{(because.Length > 0 ? $". Instead: {because}" : "")}";
        // An overturned guess: the piece that made it is specified and built again. A guess Espalier wrote
        // names the piece it left as it was, and that piece is written again.
        if ((decided == "overturned" || takenBack) && T.Get(l, "BY") is { } maker)
        {
            // One written before the guess named its piece on a line of its own names it first in what it assumed.
            string? left = T.Get(l, "ON") ?? (maker == "Espalier" && Regex.Match(T.Get(l, "ASSUMED") ?? "", @"^(\S+) still fits") is { Success: true } m ? m.Groups[1].Value : null);
            if (left is { Length: > 0 }) Flow.WriteAgain(a, left, why);
            else if (a.FindNode(Regex.Replace(maker, @"/v\d+$", "")) is { } n)
                Flow.Change(n, $"{id} was {(takenBack ? "confirmed after all" : "overturned")}", why);
        }
        a.Ledger(standIn ? Flow.StandInName : flag ? "owner" : "platform-maintainer", by, id, "", 0, decided);
        return $"{id}: {decided}.";
    }
}
