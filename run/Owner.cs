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
            if (!Note(a, text, by, "")) return "That is in the description already, word for word. Nothing was added.";
            a.Ledger("owner", by, "app", "description.md", 0, "said");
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
        if (Plain(was).Contains(Plain(body))) return false;
        string on = $"{DateTime.Now:yyyy-MM-dd}{(where.Length > 0 ? ", " + where : "")}";
        T.WriteText(file, was.TrimEnd() + $"\n\nSaid later by {by} about the whole application ({on}):\n{body}\n");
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
            p.Set("STATE", "answered");
            a.Ledger("owner", by, p.Id, $"answer {ans.N}", 0, "confirmed");
            return $"{p.Id}: confirmed. Rule: {p.RuleNow}";
        }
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
        if (!File.Exists(file)) throw new EspalierError($"No request {id}.");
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

    /// <summary>The line of a request that holds what the maintainer said about it.</summary>
    public const string MaintainerSaid = "MAINTAINER SAID";

    public static string Decide(App a, bool flag, string id, string decided, string? by = null)
    {
        id = id.ToUpperInvariant();
        decided = decided.ToLowerInvariant();
        if (!(flag ? decided is "confirmed" or "overturned" : decided is "merged" or "declined"))
            throw new EspalierError(flag ? "A flag is confirmed or overturned." : "A request is merged or declined.");
        var file = a.Rel($"{(flag ? "flags" : "requests")}/{id}.md");
        if (!File.Exists(file)) throw new EspalierError($"No {(flag ? "flag" : "request")} {id}.");
        using (a.Lock())
        {
            var l = T.Read(file);
            if (flag && T.Get(l, "STATE") is { } was && was != "held")
                throw new EspalierError($"{id} is no longer held (it is '{was}'), so there is nothing to decide.");
            T.Set(l, "STATE", decided);
            T.Write(file, l);
            // An overturned guess: the piece that made it is specified and built again. A guess Espalier wrote
            // names the piece it left as it was, and that piece is written again.
            if (decided == "overturned" && T.Get(l, "BY") is { } maker)
            {
                // One written before the guess named its piece on a line of its own names it first in what it assumed.
                string? left = T.Get(l, "ON") ?? (maker == "Espalier" && Regex.Match(T.Get(l, "ASSUMED") ?? "", @"^(\S+) still fits") is { Success: true } m ? m.Groups[1].Value : null);
                if (left is { Length: > 0 }) Flow.WriteAgain(a, left, $"{id} was overturned: {T.Get(l, "ASSUMED")}");
                else if (a.FindNode(Regex.Replace(maker, @"/v\d+$", "")) is { } n)
                {
                    n.Supersede($"{id} was overturned");
                    T.Set(n.L, "STALE BECAUSE", $"{id} was overturned: {T.Get(l, "ASSUMED")}");
                    n.Set("STATE", "stale");
                }
            }
            a.Ledger(flag ? "owner" : "platform-maintainer", by ?? Environment.UserName, id, "", 0, decided);
        }
        return $"{id}: {decided}.";
    }
}
