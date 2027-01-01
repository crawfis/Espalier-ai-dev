namespace Espalier;

/// <summary>What Espalier keeps in the application's folder beside its state and its code: the kit's files for git, and a README.</summary>
static partial class Repository
{
    /// <summary>The folder of a kit whose files are put in the application's folder: what git is to do with this platform's files.</summary>
    public const string KitFiles = "repository";
    /// <summary>How the README begins for as long as it is Espalier's to write.</summary>
    public const string ReadmeMark = "<!-- Written by Espalier";
    const string ReadmeFile = "README.md";

    /// <summary>
    /// The files outside the state and the code that go into a commit: each file of the kit's that is in the
    /// application's folder as the kit has it, and the README while it is Espalier's. A kit's file is copied in where
    /// there is none of that name, and is never written over: one the person changed is theirs, and is left out.
    /// </summary>
    static List<string> Beside(App a, string top)
    {
        var ours = new List<string>();
        try
        {
            string from = a.KitDir.Length > 0 ? Path.Combine(a.KitDir, KitFiles) : "";
            if (from.Length > 0 && Directory.Exists(from))
                foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
                {
                    string to = Path.Combine(a.Home, Path.GetRelativePath(from, file));
                    if (!File.Exists(to))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                        File.Copy(file, to);
                        if (Path.GetFileName(to) == ".gitattributes" && File.ReadAllText(to).Contains("filter=lfs")) LargeFiles(a, top);
                    }
                    if (File.ReadAllBytes(to).AsSpan().SequenceEqual(File.ReadAllBytes(file))) ours.Add(to);
                }
            string readme = Path.Combine(a.Home, ReadmeFile);
            if (File.Exists(readme) && T.ReadText(readme).StartsWith(ReadmeMark, StringComparison.Ordinal)) ours.Add(readme);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return ours;
    }

    /// <summary>The kit keeps large files out of the history with git's large-file storage. It is turned on for this repository, and where it is not installed that is said once.</summary>
    static void LargeFiles(App a, string top)
    {
        if (a.GitIn(top, "lfs", "install", "--local") != null) return;
        a.Ledger("espalier", "-", "app", ".gitattributes", 0,
            "the kit keeps large files with git lfs, which is not installed here: they are committed whole until it is. Install it, then: git lfs install --local");
    }

    /// <summary>
    /// The README of the application's folder, written when a build is kept: what the owner said they want, which
    /// build is the latest and how it is built and started, and where the rest is. It is written only where there is
    /// none, or where the one there still begins with Espalier's mark: a README a person wrote is never touched.
    /// </summary>
    static void Readme(App a, string top, string version, string name)
    {
        try
        {
            string file = Path.Combine(a.Home, ReadmeFile);
            if (File.Exists(file) && !T.ReadText(file).StartsWith(ReadmeMark, StringComparison.Ordinal)) return;
            if (a.FindNode("tree") is not { } root) return;
            var record = T.Read(root.VersionFile(name));
            string Rel(string path) => Path.GetRelativePath(a.Home, path).Replace('\\', '/');
            var l = new List<string>
            {
                $"{ReadmeMark} when a build is kept, from description.md and that build's record. Take this line out to make the file yours: it is then left alone. -->",
                $"# {a.Name}", "",
            };
            // What the owner wants, in their own words, up to what they said later.
            var wanted = T.Read(a.Rel("description.md")).TakeWhile(x => !x.StartsWith("Said later", StringComparison.Ordinal))
                .Where(x => !x.StartsWith('>') && !x.StartsWith('#')).ToList();
            while (wanted.Count > 0 && wanted[^1].Trim().Length == 0) wanted.RemoveAt(wanted.Count - 1);
            l.AddRange(wanted.SkipWhile(x => x.Trim().Length == 0));
            l.AddRange(new[] { "", "## The latest build", "", $"`{version}`, under the tag `{TagOf(name)}`. Its code is in `{Rel(root.CodeOf(name))}`." });
            var how = new[] { ("TO BUILD", "To build it"), ("TO START", "To start it"), ("TO TEST", "To run its checks"), ("OPENS", "It opens at") }
                .Where(x => T.Get(record, x.Item1) is { Length: > 0 }).Select(x => $"- {x.Item2}: `{T.OneLine(T.Get(record, x.Item1))}`").ToList();
            if (how.Count > 0) { l.Add(""); l.AddRange(how); }
            var documents = Documents.Files.Select(f => Documents.PathOf(a, f)).Where(File.Exists).Select(f => $"[{Path.GetFileName(f)}]({Rel(f)})").ToList();
            if (documents.Count > 0) l.AddRange(new[] { "", $"What it is made of, for a programmer who did not build it: {string.Join(" and ", documents)}." });
            l.AddRange(new[]
            {
                "", "## How it was built", "",
                $"With Espalier, piece by piece. What was asked, answered and decided is in `{App.StateFolder}/`, in the same history as the code: each piece is a commit, and each build that was kept has a tag.",
            });
            T.Write(file, l);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
