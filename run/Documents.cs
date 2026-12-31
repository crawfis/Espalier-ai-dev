namespace Espalier;

/// <summary>
/// The documenter. Each build that is kept is given two documents for a programmer who did not build it, written
/// from its code: a README and a description of what it is made of. They are put at the top of the code folder,
/// beside the pieces, and committed after the build where the application is in git. Nothing waits for them, and
/// nothing here judges what they say.
/// </summary>
static class Documents
{
    /// <summary>The role that writes them, and the seat a model can be given for it.</summary>
    public const string Role = "documenter";
    /// <summary>The documents, by the names they have at the top of the code folder.</summary>
    public static readonly string[] Files = { "README.md", "ARCHITECTURE.md" };
    /// <summary>The line of a kept version's record that says its documents were written: when, in which call, and which.</summary>
    public const string Done = "DOCUMENTED";
    /// <summary>The line of that record that names the commit the documents are in.</summary>
    public const string Committed = "DOCUMENTS COMMIT";
    /// <summary>The file in a call's folder that names the build the call was given to describe.</summary>
    public const string GivenFile = "documents-given.txt";

    /// <summary>The model that writes them: the documenter seat's first, or else the architect's.</summary>
    public static Model? Writer(App a) => a.SeatModels(Role).FirstOrDefault() ?? Flow.Architect(a);

    /// <summary>Where a document is kept.</summary>
    public static string PathOf(App a, string file) => Path.Combine(a.Code, file);

    /// <summary>The build kept last, where its documents are not written yet. Null where there is none, or they are.</summary>
    public static string? Due(App a)
    {
        if (a.Code.Length == 0 || Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root) return null;
        var record = T.Read(root.VersionFile(kept.Version.Split('/')[^1]));
        return record.Count > 0 && T.Get(record, Done) == null ? kept.Version : null;
    }

    /// <summary>A document the role handed in is put at the top of the code folder. Nothing else is taken from it.</summary>
    public static bool Take(App a, string file, string content)
    {
        if (a.Code.Length == 0 || !Files.Contains(file) || content.Trim().Length == 0) return false;
        Directory.CreateDirectory(a.Code);
        T.WriteText(PathOf(a, file), content.Replace("\r\n", "\n"));
        return true;
    }

    /// <summary>What the documenter said becomes state: the build it described is marked, with what it could not check.</summary>
    /// <param name="written">The files of its reply that were taken.</param>
    public static string Took(App a, Job job, string rest, string callDir, List<string> written)
    {
        var wrote = Files.Where(written.Contains).ToList();
        if (wrote.Count == 0) return $"unusable: no {Files[0]} in the reply";
        var given = File.Exists(Path.Combine(callDir, GivenFile)) ? T.Read(Path.Combine(callDir, GivenFile)) : new List<string>();
        if (given.Count < 1 || a.FindNode("tree") is not { } root) return "unusable: which build it was given to describe is not known";
        string version = given[0], name = version.Split('/')[^1];
        var record = T.Read(root.VersionFile(name));
        if (record.Count == 0) return $"ok ({string.Join(" and ", wrote)} written; there is no version {version} any more)";
        string left = T.OneLine(T.Label(rest, "NOT CHECKED")).TrimEnd('.');
        bool all = left.Length == 0 || left.ToUpperInvariant() is "NONE" or "NOTHING";
        string call = Path.GetFileName(callDir.TrimEnd(Path.DirectorySeparatorChar, '/'));
        T.Set(record, Done, $"{T.Now()} : {call} : {string.Join(", ", wrote)}{(all ? "" : $" : not checked: {left}")}");
        T.Remove(record, Committed);
        root.WriteVersion(name, record);
        return $"ok ({string.Join(" and ", wrote)} written for {version}, at the top of the code folder{(all ? "" : "; it says what it did not check")})";
    }

    /// <summary>
    /// The documents of a kept build are committed after it, where the build itself was committed: the two files
    /// and nothing else. Where they are as the last commit has them, they are in that one.
    /// </summary>
    public static void TidyCommit(App a)
    {
        if (a.Code.Length == 0 || Flow.LatestKept(a) is not { } kept || a.FindNode("tree") is not { } root) return;
        string name = kept.Version.Split('/')[^1];
        var record = T.Read(root.VersionFile(name));
        if (T.Get(record, Node.Commit) == null || T.Get(record, Done) == null || T.Get(record, Committed) != null) return;
        if (!Flow.InGit(a.Home) || a.GitIn(a.Home, "rev-parse", "--show-toplevel")?.Trim() is not { Length: > 0 } top) return;
        var files = Files.Select(f => PathOf(a, f)).Where(File.Exists).ToArray();
        if (files.Length == 0) return;
        string? Git(params string[] args) => a.GitIn(top, args.Concat(files).ToArray());
        if (Git("add", "--") == null) return;
        if (Git("diff", "--cached", "--quiet", "--") == null && Git("commit", "-q", "-m", $"{kept.Version}: its documents", "--") == null) return;
        if (a.GitIn(top, "rev-parse", "HEAD")?.Trim() is not { Length: > 0 } sha) return;
        record = T.Read(root.VersionFile(name));
        T.Set(record, Committed, sha);
        root.WriteVersion(name, record);
        a.Ledger("espalier", "-", kept.Version, "", 0, $"committed its documents: {sha[..Math.Min(12, sha.Length)]}");
    }
}
