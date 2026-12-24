using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// What was recorded of something that moves. A recording is a folder of pictures taken in order, or one
/// file of moving pictures. The page plays it, so that a person can judge what no still picture shows.
/// </summary>
static partial class Ask
{
    /// <summary>How the name of a folder of pictures ends.</summary>
    const string FramesEnd = ".frames";
    /// <summary>What says, inside such a folder, what it shows and how far apart its pictures were taken.</summary>
    const string FramesAbout = "frames.md";
    static readonly string[] FramePictures = { ".png", ".jpg", ".jpeg", ".webp" };
    static readonly string[] Films = { ".gif", ".webm", ".mp4" };
    /// <summary>How much one page carries of recordings, counted in the size of their files. What is past it is linked and not played.</summary>
    const long FilmRoom = 24 << 20;
    const int MostFrames = 120;

    /// <summary>One recording kept with a piece of evidence. Frames is empty where it is one file.</summary>
    sealed record Recording(string Id, string Name, List<string> Frames, string Shows, int Every);

    /// <summary>The recordings among the files of a piece of evidence, by name.</summary>
    static List<Recording> Recordings(App a, string id) => Recordings(a, id, EvidenceFiles(a, id));

    static List<Recording> Recordings(App a, string id, List<string> files)
    {
        var found = new List<Recording>();
        foreach (var g in files.Where(f => f.Contains('/')).GroupBy(f => f[..f.LastIndexOf('/')]).Where(g => g.Key.EndsWith(FramesEnd, StringComparison.OrdinalIgnoreCase)))
        {
            // Numbered pictures are played by their number, so 10 comes after 9 also where they were written without zeros.
            var frames = g.Where(f => FramePictures.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => Regex.Replace(f, @"\d+", m => m.Value.PadLeft(12, '0')), StringComparer.OrdinalIgnoreCase).ToList();
            if (frames.Count < 2) continue;
            var about = files.Contains($"{g.Key}/{FramesAbout}") ? ReadShared(a.Rel($"evidence/{id}/{g.Key}/{FramesAbout}")).Split('\n').Select(l => l.TrimEnd('\r')).ToList() : new List<string>();
            int every = int.TryParse(Regex.Match(T.Get(about, "EVERY") ?? "", @"\d+").Value, out int ms) ? Math.Clamp(ms, 20, 5000) : 100;
            found.Add(new(id, g.Key, frames, T.OneLine(T.Get(about, "SHOWS")), every));
        }
        // A file inside a folder of pictures belongs to that recording.
        found.AddRange(files.Where(f => (Films.Contains(Path.GetExtension(f).ToLowerInvariant()) || MovingWebp(a.Rel($"evidence/{id}/{f}"))) && !found.Any(x => f.StartsWith(x.Name + "/")))
            .Select(f => new Recording(id, f, new(), "", 0)));
        return found.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The files that the recordings are made of, which the list of files then names once and not one by one.</summary>
    static HashSet<string> RecordedFiles(List<Recording> recordings) =>
        recordings.SelectMany(x => x.Frames.Append($"{x.Name}/{FramesAbout}")).ToHashSet();

    /// <summary>How many recordings a piece of evidence holds, in words, or nothing where it holds none.</summary>
    static string RecordedCount(App a, string id) =>
        Recordings(a, id).Count is > 0 and var n ? $" ({(n == 1 ? "1 recording" : $"{n} recordings")})" : "";

    static string DataAddress(string path, string kind) =>
        $"data:{(kind is ".webm" or ".mp4" ? "video" : "image")}/{kind switch { ".jpg" => "jpeg", ".svg" => "svg+xml", _ => kind[1..] }};base64,{Convert.ToBase64String(File.ReadAllBytes(path))}";

    /// <summary>Whether a WebP file holds moving pictures. One that holds a single picture is a picture like any other.</summary>
    static bool MovingWebp(string path)
    {
        if (!path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            Span<byte> head = stackalloc byte[21];
            // The extended form of the file says in one bit whether it holds more than one picture.
            return f.Read(head) == 21 && head[..4].SequenceEqual("RIFF"u8) && head[8..16].SequenceEqual("WEBPVP8X"u8) && (head[20] & 2) != 0;
        }
        catch (IOException) { return false; }
    }

    /// <summary>How wide a PNG picture is, read from its first lines, or 0 where it is another kind or cannot be read.</summary>
    static int PngWidth(string path)
    {
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            Span<byte> head = stackalloc byte[24];
            return f.Read(head) == 24 && head[1] == 'P' && head[2] == 'N' && head[3] == 'G' ? BinaryPrimitives.ReadInt32BigEndian(head[16..20]) : 0;
        }
        catch (IOException) { return 0; }
    }

    /// <summary>
    /// One recording, played. Pictures lie side by side in a strip that is moved one picture at a time, so nothing
    /// here needs a script, and the page can be drawn again under it without the recording starting over.
    /// </summary>
    static string Played(App a, Recording x, ref long room)
    {
        string dir = a.Rel($"evidence/{x.Id}");
        string title = Path.GetFileName(x.Name);
        if (title.EndsWith(FramesEnd, StringComparison.OrdinalIgnoreCase)) title = title[..^FramesEnd.Length];
        string head = $"<figure class=\"film\" data-keep=\"film {E(x.Id)}/{E(x.Name)}\">\n<figcaption><b>{E(title)}</b>{(x.Shows.Length > 0 ? " " + E(x.Shows) : "")}";
        string At(string file) => Path.GetFullPath(Path.Combine(dir, file));
        if (x.Frames.Count == 0)
        {
            string path = At(x.Name), kind = Path.GetExtension(x.Name).ToLowerInvariant();
            long size = new FileInfo(path).Length;
            if (size > room || size > 8 << 20)
                return head + $"</figcaption>\n<p class=\"hint\">It is not played here, because {(size > 8 << 20 ? "it is too large" : "this page already holds as much as it can")}. <a href=\"{E(FileAddress(x.Id, x.Name))}\">Open it by itself</a>, or from <code>{E(path)}</code>.</p>\n</figure>\n";
            room -= size;
            return head + "</figcaption>\n" + (kind is ".gif" or ".webp"
                ? $"<img class=\"shot\" alt=\"{E(title)}\" src=\"{DataAddress(path, kind)}\">"
                : $"<video class=\"shot\" controls loop muted autoplay playsinline src=\"{DataAddress(path, kind)}\"></video>") + "\n</figure>\n";
        }
        var frames = x.Frames.Take(MostFrames).ToList();
        long all = frames.Sum(f => new FileInfo(At(f)).Length);
        string count = $"{frames.Count} pictures, {x.Every} ms apart, {frames.Count * x.Every / 1000.0:0.#} seconds" + (x.Frames.Count > frames.Count ? $", the first of {x.Frames.Count}" : "");
        string each = "<p class=\"hint\">Picture by picture: " + string.Join(" ", frames.Select((f, i) => $"<a href=\"{E(FileAddress(x.Id, f))}\">{i + 1}</a>")) + "</p>\n";
        if (all > room)
            return head + $" <span class=\"hint\">{count}.</span></figcaption>\n<p class=\"hint\">It is not played here, because this page already holds as much as it can. It is in <code>{E(At(x.Name))}</code>.</p>\n{each}</figure>\n";
        room -= all;
        int width = PngWidth(At(frames[0]));
        var sb = new StringBuilder(head);
        sb.Append($" <span class=\"hint\">{count}. It holds still while the pointer rests on it.</span></figcaption>\n");
        sb.Append($"<div class=\"reel\"{(width > 0 ? $" style=\"max-width:{width}px\"" : "")}><div class=\"strip\" style=\"--n:{frames.Count};animation-duration:{frames.Count * x.Every}ms;animation-timing-function:steps({frames.Count})\">");
        for (int i = 0; i < frames.Count; i++)
            sb.Append($"<img alt=\"{(i == 0 ? E(x.Shows.Length > 0 ? x.Shows : title) : "")}\" src=\"{DataAddress(At(frames[i]), Path.GetExtension(frames[i]).ToLowerInvariant())}\">");
        sb.Append($"</div></div>\n{each}</figure>\n");
        return sb.ToString();
    }

    /// <summary>The recordings of a piece of evidence, played, under a heading. Nothing where it holds none.</summary>
    static string RecordedBody(App a, List<Recording> recordings, ref long room)
    {
        if (recordings.Count == 0) return "";
        var sb = new StringBuilder("<h2>What was recorded</h2>\n<p class=\"hint\">Something that moves, as it was when it was tried. Whether it looks right is yours to say. <a href=\"/recordings\">All recordings</a></p>\n");
        foreach (var x in recordings) sb.Append(Played(a, x, ref room));
        return sb.ToString();
    }

    /// <summary>Every recording there is, the newest evidence first, so that all that moves can be looked at in one place.</summary>
    static string RecordingsView(App a, PageRuns r)
    {
        string dir = a.Rel("evidence");
        var ids = !Directory.Exists(dir) ? new List<string>() : Directory.EnumerateDirectories(dir).Select(d => Path.GetFileName(d)!)
            .Where(d => Regex.IsMatch(d, @"^E\d{4}$")).OrderByDescending(d => d, StringComparer.Ordinal).ToList();
        var sb = new StringBuilder("<h1>Recordings</h1>\n<p class=\"stage\">What was recorded of things that move, the newest first. A role can say that something moved. Whether it looks and feels right is yours to say: " +
                                   "report an issue on the piece, or have it built again with your reason.</p>\n");
        long room = FilmRoom;
        int found = 0;
        foreach (string id in ids)
        {
            var recordings = Recordings(a, id);
            if (recordings.Count == 0) continue;
            found += recordings.Count;
            string record = a.Rel($"evidence/{id}/evidence.md");
            string first = File.Exists(record) ? ReadShared(record).Split('\n').Select(l => l.Trim().TrimStart('#').Trim()).FirstOrDefault(l => l.Length > 0) ?? "" : "";
            sb.Append($"<section class=\"card wide\"><h2><a href=\"/evidence/{id}\"><span class=\"id\">{id}</span></a> {Inline(a, first)}</h2>\n");
            foreach (var x in recordings) sb.Append(Played(a, x, ref room));
            sb.Append("</section>\n");
        }
        if (found == 0)
            sb.Append("<p>Nothing has been recorded yet. A comparison or a trial records what moves, where the application has something that moves and the pack says how a screen is looked at.</p>\n");
        return Shell(a, r, "", "Recordings", sb.ToString());
    }
}
