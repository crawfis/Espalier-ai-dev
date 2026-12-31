namespace Espalier;

/// <summary>
/// A new build of the whole application, asked for by a person. Once a build has been kept, a run mends the pieces and
/// leaves the application as it was assembled. While a new build is asked for, every run does what a run with --publish
/// does: it assembles the application from what is chosen now and examines it, before the issues kept for later. The
/// asking ends by itself when a later build is kept.
/// </summary>
static class NewBuild
{
    /// <summary>In the state only while a new build is asked for: the build that was the latest then, who asked, and when.</summary>
    public const string AskedFile = ".build";

    /// <summary>Who asked for a new build and when, and the build that was the latest then. Null where nobody has.</summary>
    public static (string Since, string By, string At)? Asked(App a)
    {
        if (!a.Has(AskedFile)) return null;
        var l = T.Read(a.Rel(AskedFile));
        var by = (T.Get(l, "BY") ?? "").Split(' ', 2);
        return (T.Get(l, "SINCE") ?? "", by[0], by.Length > 1 ? by[1] : "");
    }

    /// <summary>
    /// The pieces whose chosen code is not what the latest kept build was made of. Unlike Flow.SincePublished, it is
    /// measured from the build a person is shown, also while a later one is being assembled or examined.
    /// </summary>
    public static List<string> Since(App a)
    {
        if (Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root) return new();
        var nodes = a.Nodes();
        return Flow.NotIn(nodes, root, kept.Version.Split('/')[^1], nodes.Where(x => !x.IsAlt && x.Key != "tree" && x.Chosen != null));
    }

    /// <summary>The build that has been assembled after the latest kept one, and is not kept yet. Null where there is none.</summary>
    public static string? Newer(App a) =>
        Flow.LatestKept(a) is { } kept && a.FindNode("tree") is { State: "chosen", Chosen: { } chosen } && chosen != kept.Version ? chosen : null;

    /// <summary>
    /// A new build would differ from the latest kept one: a piece was built again since, a piece holds copies of code
    /// that has changed, or the application itself was set aside to be assembled again.
    /// </summary>
    public static bool SomethingToMake(App a) =>
        Flow.LatestKept(a) != null && (a.FindNode("tree") is not { State: "chosen" } || Since(a).Count > 0 || Flow.Behind(a.Nodes()).Count > 0);

    /// <summary>A person asks for a new build. What was done, in a sentence.</summary>
    public static string Ask(App a, string? by = null)
    {
        using (a.Lock())
        {
            var kept = Flow.LatestKept(a) ?? throw new EspalierError("No build has been kept yet. The first one is assembled by itself, once every system is built.");
            if (Asked(a) != null) return "A new build is asked for already.";
            if (!SomethingToMake(a)) throw new EspalierError($"Nothing has been built again since {kept.Version}, so a new build would be the same.");
            string who = by ?? Environment.UserName;
            T.Write(a.Rel(AskedFile), new[] { $"SINCE: {kept.Version}", $"BY: {who} {T.Now()}" });
            a.Ledger("owner", who, kept.Version, "", 0, "asked for a new build of the whole application");
        }
        return "A new build is asked for.";
    }

    /// <summary>The person takes it back. What is being assembled or examined by then goes on.</summary>
    public static string TakeBack(App a, string? by = null)
    {
        using (a.Lock())
        {
            if (Asked(a) == null) return "No new build was asked for.";
            File.Delete(a.Rel(AskedFile));
            a.Ledger("owner", by ?? Environment.UserName, "-", "", 0, "took back asking for a new build");
        }
        return "No new build is made. The pieces go on being mended, and the build stays as it is.";
    }

    /// <summary>The asking is over once a later build is kept, or nothing is left that a new build would change.</summary>
    public static void Tidy(App a)
    {
        if (Asked(a) is not { } asked) return;
        if (Flow.LatestKept(a) is { } kept && kept.Version != asked.Since || !SomethingToMake(a)) File.Delete(a.Rel(AskedFile));
    }
}
