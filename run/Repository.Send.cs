using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// Sending what was committed to where the repository came from. Only the application's own branch is sent, never the
/// default one, and nothing is forced. It is done by whatever builds the application, after each look at the state and
/// outside its lock, since the host may take its time: the building does not wait for it.
/// </summary>
static partial class Repository
{
    /// <summary>The line of app.md that turns sending off: "PUSH: no". Without it, what is committed is sent where the repository has an origin.</summary>
    public const string PushLine = "PUSH";
    /// <summary>The line of app.md that turns pull requests off: "PULL REQUESTS: no".</summary>
    public const string RequestsLine = "PULL REQUESTS";
    /// <summary>In the state, and not in git: what the host has of this application, and what it last refused.</summary>
    public const string SentFile = "sent.md";
    const string SentLabel = "SENT", RefusedLabel = "REFUSED", RequestLabel = "REQUEST", NoRequestLabel = "NO REQUEST";

    /// <summary>Applications with nothing new to send, as far as is known. A new one is looked at once.</summary>
    static readonly ConcurrentDictionary<string, bool> ToSend = new(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentDictionary<string, Task> Sending = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Something was committed, or the host is to be asked again: the next look sends it.</summary>
    public static void Owe(App a) => ToSend[a.Home] = true;

    public static bool Off(App a, string line) => (T.Get(T.Read(a.Rel("app.md")), line) ?? "").Trim().ToLowerInvariant() is "no" or "off" or "never";

    /// <summary>Where the repository came from, without a name or password that may be written in the address. Null where it has no origin.</summary>
    public static string? Origin(App a, string top) =>
        a.GitIn(top, "remote", "get-url", "origin")?.Trim() is { Length: > 0 } url ? Regex.Replace(url, @"(?<=://)[^/@]+@", "") : null;

    public static List<string> Sent(App a) => T.Read(a.Rel(SentFile));

    /// <summary>Writes lines of the record of what was sent. Null takes a line out. The file is kept out of git: it is so on this computer only.</summary>
    static void Note(App a, params (string Label, string? Value)[] lines)
    {
        try
        {
            string ignore = a.Rel(".gitignore");
            if (File.Exists(ignore) && !T.Read(ignore).Contains(SentFile)) T.Append(ignore, SentFile);
            var l = Sent(a);
            if (l.Count == 0) l.Add("Written by Espalier, and not kept in git: what the host has of this application, and what it last refused.");
            foreach (var (label, value) in lines)
                if (value == null) T.Remove(l, label); else T.Set(l, label, T.OneLine(value));
            T.Write(a.Rel(SentFile), l);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void Tell(App a, string what, string said)
    {
        try { using (a.Lock()) a.Ledger("espalier", "-", "app", what, 0, said); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or EspalierError) { }
    }

    /// <summary>
    /// Sends what is owed, without waiting for it. Whatever builds the application calls this after each look at the
    /// state, outside the lock. It comes back at once where nothing was committed since the last time.
    /// </summary>
    public static void Send(App a)
    {
        if (ToSend.TryGetValue(a.Home, out bool owed) && !owed) return;
        if (Sending.TryGetValue(a.Home, out var going) && !going.IsCompleted) return;
        ToSend[a.Home] = false;
        Sending[a.Home] = Task.Run(() =>
        {
            // Whatever goes wrong with the host, the building goes on: it is tried again after the next commit.
            try { SendNow(a); }
            catch (Exception e) when (e is not OutOfMemoryException) { }
        });
    }

    /// <summary>Waits for what is being sent. For the end of a run, and for the self-check.</summary>
    public static void Settle(App a, TimeSpan? atMost = null)
    {
        try { if (Sending.TryGetValue(a.Home, out var going)) going.Wait(atMost ?? TimeSpan.FromMinutes(6)); }
        catch (AggregateException) { }
    }

    static string Git(App a) => a.Machine.Setting("GIT", "git").Trim('`', '"');

    /// <summary>What a program said when it would not, in a line.</summary>
    static string Why((int Code, string Out, string Err)? r) =>
        r is not { } x ? "it did not answer in time, or is not there" : T.OneLine(x.Err.Length > 0 ? x.Err : x.Out) is { Length: > 0 } s ? (s.Length > 300 ? s[..300] + "..." : s) : $"it ended with {x.Code}";

    /// <summary>
    /// Sends the application's branch where the repository has an origin, with the tags of its kept builds. Then the
    /// latest kept build is offered as a pull request. The default branch is never sent: a person merges into it, or
    /// the host does. What the host refuses is kept in the record of what was sent, and told once.
    /// </summary>
    public static void SendNow(App a)
    {
        if (Top(a) is not { } top || Off(a, PushLine)) return;
        // Only the branch app.md names is sent: the one Espalier made for the work. A branch a person chose holds their own work too.
        if (Branch.Current(a.Home) is not { } branch || Branch.IsDefault(a.Home, branch) || Branch.Named(a) != branch || Origin(a, top) is not { } origin) return;
        // A pull request that was merged may have left the branch behind: the work then goes on in a new one.
        branch = Follow(a, top, branch);
        if (a.GitIn(top, "rev-parse", "HEAD")?.Trim() is not { Length: > 0 } head) return;
        var sent = Sent(a);
        if (T.Get(sent, SentLabel) != $"{branch} {head}")
        {
            var r = Run(Git(a), top, TimeSpan.FromMinutes(5), "push", "-q", "--follow-tags", "origin", $"refs/heads/{branch}:refs/heads/{branch}");
            if (r is not { Code: 0 })
            {
                string why = Why(r);
                bool told = (T.Get(sent, RefusedLabel) ?? "").EndsWith(why, StringComparison.Ordinal);
                Note(a, (RefusedLabel, $"{T.Now()} : {why}"));
                if (!told) Tell(a, "", $"{branch} could not be sent to {origin}: {why} It is tried again after the next commit. To stop sending, write in app.md: {PushLine}: no");
                return;
            }
            bool first = T.Get(sent, SentLabel) == null;
            Note(a, (SentLabel, $"{branch} {head}"), ("AT", T.Now()), (RefusedLabel, null));
            if (first) Tell(a, "", $"{branch} was sent to {origin}, and is sent again after each commit. Nothing is sent on the default branch.");
        }
        Request(a, top, branch);
    }
}
