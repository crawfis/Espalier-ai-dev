using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// What a person decides: an answer to a point, a read-back confirmed, a held guess, a request.
/// The command line and the answering page both record through here, so the two cannot differ.
/// </summary>
static class Owner
{
    static string Who(App a, string seat, string? by) => by ?? a.PeopleFor(seat).FirstOrDefault() ?? Environment.UserName;

    /// <summary>Records an answer word for word. It is read back and pushed back on before it is built on.</summary>
    public static string Answer(App a, Point p, string text, string? by = null)
    {
        if (text.Trim().Length == 0) throw new EspalierError("Give the answer after the point id.");
        by = Who(a, p.For, by);
        using (a.Lock())
        {
            p = new Point(a, p.Id);
            foreach (var old in p.Answers.Where(x => x.Status == "new")) old.Put("STATUS", $"superseded by {p.Answers.Count + 1}");
            var ans = p.NewAnswer(by, text, "new");
            p.SaveAnswers();
            p.Set("STATE", "open");
            a.Ledger("owner", by, p.Id, $"answer {ans.N}", 0, "answered");
            return $"{p.Id}: recorded as answer {ans.N}. It will be read back and pushed back on; nothing is final yet.";
        }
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
            // An overturned guess: the piece that made it is specified and built again.
            if (decided == "overturned" && T.Get(l, "BY") is { } maker && a.FindNode(Regex.Replace(maker, @"/v\d+$", "")) is { } n)
            {
                n.Supersede($"{id} was overturned");
                T.Set(n.L, "STALE BECAUSE", $"{id} was overturned: {T.Get(l, "ASSUMED")}");
                n.Set("STATE", "stale");
            }
            a.Ledger(flag ? "owner" : "platform-maintainer", by ?? Environment.UserName, id, "", 0, decided);
        }
        return $"{id}: {decided}.";
    }
}
