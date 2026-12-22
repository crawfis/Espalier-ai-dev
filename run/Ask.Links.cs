using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// Links: whatever a text names that has a page here opens it. A point, a guess, an issue, a request, a call, a piece
/// of evidence, a piece and a version of one. Only what exists is linked, so a path in the platform stays as written.
/// </summary>
static partial class Ask
{
    /// <summary>
    /// What a text may name, in the order it is tried at each place. A path is two or more names with slashes between
    /// them, not part of a longer path, an address or a file with an extension other than .md.
    /// </summary>
    static readonly Regex Named = new(
        @"\bcalls/(?<call>\d{4,}-[\w.-]*\w)" +
        @"|\bevidence/(?<evidence>E\d{4})(?:/(?<file>[\w./-]*\w))?" +
        @"|\b(?<id>[PFIRE]\d{4})\b" +
        @"|(?<![\w/.\\:-])[\w-]+(?:/[\w-]+)+(?:\.md)?(?![\w\\-]|/\w|\.\w)");

    static readonly Regex Id = new(@"\b[PFIRE]\d{4}\b");
    static readonly Regex PiecePath = new(@"^[\w-]+(?:/[\w-]+)*(?:\.md)?$");

    /// <summary>The page of a point, a guess, an issue, a request or a piece of evidence. Null where there is none by that id.</summary>
    static string? IdAddress(App a, string id) => id[0] switch
    {
        'P' => a.Has($"points/{id}/point.md"),
        'F' => a.Has($"flags/{id}.md"),
        'I' => a.Has($"issues/{id}.md"),
        'R' => a.Has($"requests/{id}.md"),
        _ => Directory.Exists(a.Rel($"evidence/{id}")),
    } ? (id[0] == 'E' ? $"/evidence/{id}" : $"/{id}") : null;

    /// <summary>
    /// The page of the piece, or of the version of one, that a path names: "grid/cells", "tree/grid/cells/spec.md",
    /// "grid/cells/v2", "tree/grid/cells/versions/v2/version.md". The application itself is "tree", or its own name.
    /// Null where there is no such piece or version.
    /// </summary>
    static string? PieceAddress(App a, string path)
    {
        if (!PiecePath.IsMatch(path)) return null;
        if (path.EndsWith(".md")) path = path.Contains('/') ? path[..path.LastIndexOf('/')] : path;
        if (path.StartsWith("tree/")) path = path["tree/".Length..];
        path = Regex.Replace(path, @"(^|/)versions/", "$1");
        string version = path[(path.LastIndexOf('/') + 1)..];
        if (!Regex.IsMatch(version, @"^v\d+$")) version = "";
        else path = path.Contains('/') ? path[..path.LastIndexOf('/')] : "tree";
        if (path == a.Name && !a.Has($"tree/{path}/spec.md")) path = "tree";
        string dir = path == "tree" ? "tree" : "tree/" + path;
        if (!a.Has(dir + "/spec.md") || version.Length > 0 && !a.Has($"{dir}/versions/{version}/version.md")) return null;
        return $"/pieces/{path}{(version.Length > 0 ? "/" + version : "")}";
    }

    static string LinkIds(App a, string html) =>
        Id.Replace(html, m => IdAddress(a, m.Value) is { } at ? $"<a href=\"{at}\">{m.Value}</a>" : m.Value);

    /// <summary>Text already escaped, with everything it names that has a page made a link. One pass, so a link is never linked again.</summary>
    static string Linked(App a, string html) => Named.Replace(html, m =>
    {
        if (m.Groups["call"].Success) return $"<a href=\"/calls/{m.Groups["call"].Value}\">{m.Value}</a>";
        if (m.Groups["evidence"].Success)
        {
            string id = m.Groups["evidence"].Value, file = m.Groups["file"].Value;
            if (IdAddress(a, id) is not { } folder) return m.Value;
            return $"<a href=\"{folder}{(file.Length > 0 && file != "evidence.md" && a.Has($"evidence/{id}/{file}") ? "/" + file : "")}\">{m.Value}</a>";
        }
        if (m.Groups["id"].Success) return LinkIds(a, m.Value);
        // A path that is no piece may still have an id in it: points/P0003/point.md.
        return PieceAddress(a, m.Value) is { } page ? $"<a href=\"{page}\">{m.Value}</a>" : LinkIds(a, m.Value);
    });

    /// <summary>
    /// A field that holds a name and nothing else, or a name and a version, as a link: "grid", "tree v3", "P0003". In
    /// running text a system's name is an ordinary word and is left alone. Here it is known to be a name.
    /// </summary>
    static string LinkedName(App a, string name)
    {
        name = name.Trim();
        // "app" is how a role's task names the whole application, and "pack/..." a part of the platform.
        if (name == "app" || name.StartsWith("app ") || name.StartsWith("pack/")) return E(name);
        // The application itself is "tree" in the records, and has a name of its own for a person.
        if (name == "tree" && a.Has("tree/spec.md")) return $"<a href=\"/pieces/tree\">{E(a.Name)}</a>";
        int end = name.IndexOf(' ');
        string first = end < 0 ? name : name[..end], rest = end < 0 ? "" : name[end..];
        if (Regex.IsMatch(rest, @"^ v\d+$") && PieceAddress(a, first + "/" + rest.Trim()) is { } version) return $"<a href=\"{version}\">{E(name)}</a>";
        return PieceAddress(a, first) is { } at ? $"<a href=\"{at}\">{E(first)}</a>{Linked(a, E(rest))}" : Linked(a, E(name));
    }
}
