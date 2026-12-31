using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>A file a role put in its reply for Espalier to write.</summary>
record FileBlock(string Path, string Content);

/// <summary>
/// Reading and writing the state files. Every state file is text: labeled lines
/// ("STATE: bound") first, free text below. See method/layout.md.
/// </summary>
static class T
{
    static readonly UTF8Encoding Utf8 = new(false);

    public static List<string> Read(string path) =>
        File.Exists(path) ? ReadText(path).Split('\n').ToList() : new List<string>();

    public static string ReadText(string path) =>
        File.Exists(path) ? File.ReadAllText(path, Utf8).Replace("\r\n", "\n") : "";

    /// <summary>How long a file that another program holds is waited for. The self-check shortens it.</summary>
    public static TimeSpan HeldFor = TimeSpan.FromSeconds(10);

    /// <summary>Reads a file that another program may hold for a moment: a read that is refused is tried again for a while.</summary>
    public static string ReadTextWhenFree(string path)
    {
        var until = DateTime.UtcNow + HeldFor;
        while (true)
        {
            try { return ReadText(path); }
            catch (IOException) when (DateTime.UtcNow < until) { Thread.Sleep(250); }
        }
    }

    static readonly UTF8Encoding Strict = new(false, true);

    /// <summary>
    /// Whether a file can be read as text and written again without loss: it is UTF-8, or says by its first bytes that
    /// it is UTF-16. A picture or a recording is not, and neither is anything that holds a zero byte.
    /// </summary>
    public static bool IsText(string path)
    {
        var until = DateTime.UtcNow + HeldFor;
        while (true)
        {
            try
            {
                var raw = File.ReadAllBytes(path);
                if (raw.Length >= 2 && ((raw[0] == 0xFF && raw[1] == 0xFE) || (raw[0] == 0xFE && raw[1] == 0xFF))) return true;
                if (Array.IndexOf(raw, (byte)0) >= 0) return false;
                try { Strict.GetString(raw); return true; } catch (DecoderFallbackException) { return false; }
            }
            catch (IOException) when (DateTime.UtcNow < until) { Thread.Sleep(250); }
        }
    }

    /// <summary>What stands in a reply for a file that is not text: where in the call's folder its bytes are kept.</summary>
    public const string KeptAsWritten = "KEPT AS WRITTEN: ";

    /// <summary>The file in a call's folder that a FILE block stands for, where the block holds no text of its own.</summary>
    public static string? KeptAt(string content, string callDir)
    {
        string line = content.Trim();
        if (!line.StartsWith(KeptAsWritten, StringComparison.Ordinal) || line.Contains('\n')) return null;
        string rel = line[KeptAsWritten.Length..].Trim();
        if (!rel.StartsWith("out/", StringComparison.Ordinal) || rel.Split('/').Contains("..")) return null;
        string file = Path.Combine(callDir, rel.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(file) ? file : null;
    }

    public static void Write(string path, IEnumerable<string> lines) => WriteText(path, string.Join("\n", lines));

    public static void WriteText(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        text = text.Replace("\r\n", "\n").TrimEnd('\n') + "\n";
        File.WriteAllText(path, text, Utf8);
    }

    public static void Append(string path, string line)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.AppendAllText(path, line.TrimEnd('\n') + "\n", Utf8);
    }

    static bool Is(string line, string label) =>
        line.StartsWith(label + ":", StringComparison.OrdinalIgnoreCase);

    static string After(string line, string label) => line[(label.Length + 1)..].Trim();

    public static string? Get(IEnumerable<string> lines, string label)
    {
        foreach (var l in lines)
            if (Is(l, label)) return After(l, label);
        return null;
    }

    public static List<string> All(IEnumerable<string> lines, string label) =>
        lines.Where(l => Is(l, label)).Select(l => After(l, label)).ToList();

    public static void Set(List<string> lines, string label, string value)
    {
        int i = lines.FindIndex(l => Is(l, label));
        if (i >= 0) lines[i] = $"{label}: {value}";
        else lines.Insert(InsertAt(lines), $"{label}: {value}");
    }

    public static void Add(List<string> lines, string label, string value)
    {
        int i = lines.FindLastIndex(l => Is(l, label));
        lines.Insert(i >= 0 ? i + 1 : InsertAt(lines), $"{label}: {value}");
    }

    public static void Remove(List<string> lines, string label) => lines.RemoveAll(l => Is(l, label));

    public static readonly Regex AnyLabel = new(@"^[A-Z][A-Z '\-]{0,30}:(\s|$)");

    // A new labeled line goes at the end of the leading labeled lines, before PLAN.
    static int InsertAt(List<string> lines)
    {
        int last = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            if (Is(lines[i], "PLAN")) return i;
            if (AnyLabel.IsMatch(lines[i])) last = i;
        }
        return last + 1;
    }

    /// <summary>Rows of the PLAN table, not counting its header.</summary>
    public static int PlanRows(List<string> lines)
    {
        int i = lines.FindIndex(l => Is(l, "PLAN"));
        if (i < 0) return 0;
        int n = 0;
        for (int j = i + 1; j < lines.Count; j++)
        {
            var s = lines[j].Trim();
            if (s.Length == 0) { if (n > 0) break; continue; }
            if (!s.StartsWith('|')) break;
            if (s.Replace("|", "").Replace("-", "").Replace(":", "").Trim().Length == 0) continue;
            var first = s.Trim('|').Split('|')[0].Trim().ToLowerInvariant();
            if (first is "step" or "#" or "") continue;
            n++;
        }
        return n;
    }

    // ---------- replies ----------

    static readonly Regex FileStart = new(@"^\s*=+\s*FILE:\s*(.+?)\s*=*\s*$", RegexOptions.IgnoreCase);
    static readonly Regex FileEnd = new(@"^\s*=+\s*END FILE\s*=*\s*$", RegexOptions.IgnoreCase);

    /// <summary>
    /// Drops a local model's printed reasoning, which comes before its reply. Some local models open their reasoning in
    /// the prompt, so only its closing tag is printed: with "local", what comes before the first closing tag that was
    /// never opened is dropped too. That is asked for only where the reply came from a local model, because a file
    /// that another model wrote may hold the tag.
    /// </summary>
    public static string Clean(string reply, bool local = false)
    {
        reply = reply.Replace("\r\n", "\n");
        int c = reply.LastIndexOf("<channel|>", StringComparison.Ordinal);
        if (c >= 0) reply = reply[(c + "<channel|>".Length)..];
        reply = Regex.Replace(reply, @"<think>.*?</think>", "", RegexOptions.Singleline);
        int closed = local ? reply.IndexOf("</think>", StringComparison.Ordinal) : -1;
        if (closed >= 0) reply = reply[(closed + "</think>".Length)..];
        return reply.Trim('\n', ' ') + "\n";
    }

    /// <summary>Splits a reply into the FILE blocks it holds and the text around them.</summary>
    public static (List<FileBlock> Files, string Around) SplitReply(string reply)
    {
        var files = new List<FileBlock>();
        var rest = new StringBuilder();
        string? path = null;
        var body = new List<string>();
        void Close()
        {
            if (path == null) return;
            files.Add(new FileBlock(path, Unfence(body)));
            path = null;
            body = new List<string>();
        }
        foreach (var line in reply.Replace("\r\n", "\n").Split('\n'))
        {
            var m = FileStart.Match(line);
            if (m.Success) { Close(); path = m.Groups[1].Value.Trim().Trim('`').Replace('\\', '/'); continue; }
            if (path != null && FileEnd.IsMatch(line)) { Close(); continue; }
            if (path != null) body.Add(line); else rest.Append(line).Append('\n');
        }
        Close();
        return (files, rest.ToString());
    }

    // A model sometimes wraps a file's content in a code fence. Take the fence off.
    static string Unfence(List<string> body)
    {
        var b = body.SkipWhile(string.IsNullOrWhiteSpace).Reverse().SkipWhile(string.IsNullOrWhiteSpace).Reverse().ToList();
        if (b.Count >= 2 && b[0].TrimStart().StartsWith("```") && b[^1].Trim() == "```")
            b = b.GetRange(1, b.Count - 2);
        return string.Join("\n", b) + "\n";
    }

    static readonly string[] Known =
    {
        "RULE AS READ", "WHY IT CHANGED", "AGAINST THE FRAME", "NOT USED", "NOT READ", "FOLLOW-UP", "AS TYPED",
        "KIND", "RULE", "BREAKS", "TOUCHES", "DOUBTS", "VERDICT", "CHANGES", "EVIDENCE", "COLLISION", "ADDED",
        "CONSEQUENCE", "RESTS", "STATEMENTS", "POINTS", "NEEDS", "DISAGREEMENTS", "NODES", "LEAVES", "BOUND",
        "REBOUND", "RESHAPED", "ASKED", "ADAPTERS", "REQUESTS", "VERSION", "CODE", "USED", "ASSUMES", "FLAGS",
        "RAN", "INPUTS", "DIFFERENCE", "FORWARD", "REQUEST", "CHANGE", "DOCS", "STATE",
        "SOURCE WRONG", "PARTS", "PROVIDES", "PART", "PACK", "DEFERS", "QUESTION", "CASE", "CHOICES",
        "OBJECTS TO", "BEYOND", "LEVEL", "TAKE", "DROP", "RESTORE", "NOW",
        "SAME", "SETTLED", "DETAIL", "GONE", "KEEP", "SUMMARY", "STANDS", "REPLACED", "NOT TRIED", "TRIED", "FAULT IN", "FAULT", "SYSTEMS", "FORMS", "MET", "BECAUSE",
        "ISSUE", "WEIGHT", "AT FAULT", "TO FIX", "NEW RULE", "LATER ORDER", "STILL", "AIM", "SAW", "OPTION", "CALLERS SEE", "WAITS ON",
        "ANSWER", "FROM", "SURE", "WHY", "REPLY", "DECIDE", "CHOOSE", "OVERTURN",
        "TO BUILD", "TO START", "TO TEST", "OPENS", "QUALITY", "BUILD AGAIN", "DESIGN FOR", "REPORT", "NOT SEEN", "ON SCREEN",
        "DOCUMENTED", "NOT CHECKED",
    };

    static readonly Regex Decoration = new(@"^[\s>*#`\-]*");
    static readonly Regex ForHeading = new(@"^FOR\s+[A-Z][A-Z \-]*:?\s*$");
    static readonly Regex ChecksHeading = new(@"^CHECKS\s*:?\s*$");

    /// <summary>
    /// The labeled values in a reply, in order. A value runs until the next labeled line.
    /// Only the labels the roles use are recognized, so "A: first choice" stays inside its value.
    /// </summary>
    public static List<(string Label, string Value)> Labels(string text)
    {
        var found = new List<(string, StringBuilder)>();
        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = Decoration.Replace(raw, "").Replace("**", "");
            string? label = null;
            string value = "";
            if (ForHeading.IsMatch(line)) label = "FOR";
            else if (ChecksHeading.IsMatch(line)) label = "CHECKS";
            else
                foreach (var k in Known)
                    if (line.StartsWith(k, StringComparison.Ordinal) && line[k.Length..].TrimStart().StartsWith(':'))
                    {
                        label = k;
                        value = line[k.Length..].TrimStart()[1..].Trim();
                        break;
                    }
            if (label != null) found.Add((label, new StringBuilder(value)));
            else if (found.Count > 0) found[^1].Item2.Append('\n').Append(raw);
        }
        return found.Select(f => (f.Item1, f.Item2.ToString().Trim())).ToList();
    }

    public static string? Label(string text, string label) =>
        Labels(text).Where(l => l.Label == label).Select(l => l.Value).FirstOrDefault();

    public static List<string> LabelAll(string text, string label) =>
        Labels(text).Where(l => l.Label == label).Select(l => l.Value).ToList();

    public static string OneLine(string? s) => Regex.Replace(s ?? "", @"\s+", " ").Trim();

    public static string Slug(string s) => Regex.Replace(s, @"[^A-Za-z0-9.]+", "-").Trim('-');

    public static string Now() => DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz");
}
