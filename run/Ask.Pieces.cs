using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>The pieces: the breakdown by layer and system, where each piece stands, and what holds it back.</summary>
static partial class Ask
{
    /// <summary>What the piece pages are drawn from, read once for each page.</summary>
    sealed record Breakdown(List<Node> Nodes, List<CallRecord> Calls, List<Job> Ready, List<string> Notes, List<Requests.Request> Requests,
        List<Issue> Issues, List<(string Id, string File, List<string> L)> Flags, Dictionary<string, string> Holds)
    {
        public IEnumerable<Node> Parts(Node n) => Nodes.Where(k => k.ParentKey == n.Key && !k.IsAlt);
        public IEnumerable<Node> Others(Node n) => Nodes.Where(k => k.ParentKey == n.Key && k.IsAlt);
        public IEnumerable<CallRecord> Running(Node n) => Calls.Where(c => c.Result == "running" && c.Target == n.Key);
    }

    static Breakdown ReadPieces(App a)
    {
        var notes = new List<string>();
        using (a.Lock())
        {
            var ready = Flow.Ready(a, notes);
            return new Breakdown(a.Nodes(), a.Calls(), ready, notes, Requests.All(a), a.Issues(), a.Items("flags", "F"), Flow.WalkThroughHolds(a));
        }
    }

    /// <summary>Where a piece stands, in words. It judges nothing: no piece passes or fails here.</summary>
    static string Stands(Breakdown t, Node n)
    {
        string v = (n.Chosen ?? "").Split('/')[^1];
        if (n.IsAlt)
        {
            var main = t.Nodes.FirstOrDefault(x => x.Key == n.ParentKey);
            if (main?.Chosen is { } picked) return picked.StartsWith(n.Piece + "/") ? $"{picked.Split('/')[^1]} is used" : "another was chosen";
        }
        return n.State switch
        {
            "draft" => n.Plan == 0 && !t.Parts(n).Any() ? "to be broken down" : n.UsesPlatform.Count > 0 ? "specified, its platform calls not checked yet" : "specified",
            "bound" => n.Key == "tree" ? "to be assembled" : "to be built",
            "building" => "being built",
            "compared" => n.Chosen == null ? "compared, none chosen" : $"{v} chosen, its report not looked at yet",
            "chosen" => (n.Key == "tree" ? "assembled" : "built") + (v.Length > 0 ? $", {v}" : "") + (T.All(n.L, Flow.Waiting).Count > 0 ? ", a change waits" : ""),
            "stale" => "to be specified again",
            var other => other,
        };
    }

    /// <summary>
    /// What a piece waits for, as sentences ready for the page, in the order the scheduler looks at them. Worked out
    /// from the state, from what is ready, and from what the scheduler notes about the piece. Empty where nothing is
    /// waited for, as with a piece that is built.
    /// </summary>
    static List<string> HeldBack(App a, Breakdown t, Node n)
    {
        var l = new List<string>();
        string Names(IEnumerable<Node> of, int most = 6)
        {
            var all = of.ToList();
            return string.Join(", ", all.Take(most).Select(x => LinkedName(a, x.Piece))) + (all.Count > most ? $" and {all.Count - most} more" : "");
        }
        foreach (var c in t.Running(n))
            l.Add($"The {E(c.Role)} is working on it now, on {E(c.Model)}, for {Since(c.Started)}. <a href=\"/calls/{E(c.Folder)}\">The call</a>");
        var ready = t.Ready.Where(j => j.Target == n.Key && Flow.InHand(t.Calls.Where(c => c.Result == "running").ToList(), j) == null).ToList();
        if (ready.Count > 0)
            l.Add($"Ready to run: {E(string.Join(", ", ready.Select(j => $"{j.Role}{(j.Variant.Length > 0 ? " " + j.Variant : "")} ({j.Model})")))}. It can be started under <a href=\"/running\">Running</a>.");
        // What the scheduler says of a call on this piece: one stopped after two tries, or one no model can take.
        var said = t.Notes.Where(x => !x.Contains("is already running") && Regex.IsMatch(x, $@"\b(?:on|decomposer|binder|builder|comparer|examiner) {Regex.Escape(n.Key)}(?![\w/-])")).ToList();
        l.AddRange(said.Select(x => Inline(a, x)));
        bool moving = l.Count > 0;
        switch (n.State)
        {
            case "stale":
                if (T.Get(n.L, "STALE BECAUSE") is { Length: > 0 } why) l.Add($"Its spec is written again because: {Inline(a, why)}");
                if (t.Nodes.Where(x => x.State == "stale" && n.Key.StartsWith(x.Key + "/")).ToList() is { Count: > 0 } above)
                    l.Add($"The spec above it is read again first, and may write this one again: {Names(above)}.");
                break;
            case "draft":
                if (!moving) l.Add(t.Holds.TryGetValue(n.Key, out var held) ? Inline(a, held) : "The next round of a run takes it up.");
                break;
            case "compared" when !n.IsAlt && n.Chosen == null:
                l.Add($"It was compared and no version went forward. It waits for you: choose a version below, or have it built again.{(T.Get(n.L, "EVIDENCE") is { Length: > 0 } ev ? $" The evidence is {Inline(a, ev)}." : "")}");
                break;
            case "bound" or "building":
            {
                var requests = t.Requests.Where(r => r.Open && Requests.WaitingPieces(r.L).Contains(n.Piece)).ToList();
                var parts = t.Parts(n).Where(k => k.State != "chosen").ToList();
                if (n.IsAlt && t.Nodes.FirstOrDefault(x => x.Key == n.ParentKey) is { } main && Flow.InPlace(a, main))
                    l.Add($"{LinkedName(a, main.Piece)} is mended in place, so there is nothing to compare this with and it is not built.");
                else if (requests.Count > 0) l.Add($"It waits on the platform: {string.Join("; ", requests.Select(r => $"{Linked(a, r.Id)} ({E(r.State)}), {E(r.Get("WHAT"))}"))}");
                else if (n.Key == "tree" && Flow.Published(a)) l.Add(Inline(a, Flow.PublishNote(a)));
                else if (parts.Count > 0) l.Add($"Its parts are built first: {Names(parts)}.");
                else if (!Flow.Outfitted(a)) l.Add("What the application is built with is not chosen yet.");
                else if (a.OutfitStale().Count > 0) l.Add("What the application is built with is being chosen again.");
                else if (Flow.UnbuiltUses(n, t.Nodes) is { Count: > 0 } first) l.Add($"The pieces it uses are built first: {Names(first)}.");
                // Nothing else is left that the scheduler waits for.
                else if (!moving) l.Add("The systems below it are tried on their own first, and what is found there is weighed. <a href=\"/running\">Why the rest waits</a>");
                break;
            }
            case "chosen":
                if (!n.IsAlt && Flow.Reports(n) is { Count: > 0 } reports) l.Add($"A builder of a piece that uses it reported a fault in it, and the comparer looks at that. It stays in use meanwhile: {Inline(a, string.Join("; ", reports))}");
                foreach (string change in T.All(n.L, Flow.Waiting))
                    l.Add($"A change waits until the work in hand is done: {Inline(a, change.Split(" | ")[^1])}");
                break;
        }
        return l;
    }

    /// <summary>The systems under their layers, the highest layer first as the diagram has it, in the order the architecture names them.</summary>
    static List<(string Layer, List<(string Name, Node? System)> Systems)> ByLayer(App a, Breakdown t)
    {
        var shape = Architecture.Parse(T.Read(a.Rel("architecture.md"))).Proposed;
        static bool Same(string x, string y) => x.Equals(y, StringComparison.OrdinalIgnoreCase);
        var all = t.Nodes.Where(Flow.IsSystem).Select(n =>
        {
            string layer = (T.Get(n.L, "LAYER") ?? "").Split(" : ")[0].Trim();
            int at = shape.Systems.FindIndex(s => Same(s.Name, n.Piece));
            return (Name: n.Piece, System: (Node?)n, Layer: layer.Length > 0 ? layer : at >= 0 ? shape.Systems[at].Layer : "", At: at < 0 ? int.MaxValue : at);
        }).Concat(shape.Systems.Select((s, i) => (s.Name, System: (Node?)null, s.Layer, At: i)).Where(s => t.Nodes.All(n => !Same(n.Piece, s.Name)))).ToList();
        int Height(string layer) => shape.Layers.FindIndex(x => Same(x, layer));
        return all.GroupBy(s => s.Layer, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => Height(g.Key)).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, g.OrderBy(s => s.At).ThenBy(s => s.Name, StringComparer.Ordinal).Select(s => (s.Name, s.System)).ToList())).ToList();
    }

    /// <summary>Every piece, for the side of a piece's page: its name, and where it stands.</summary>
    static string PieceList(App a, Breakdown t, string current)
    {
        var sb = new StringBuilder("<nav class=\"list pieces\" aria-label=\"Pieces\">\n");
        string Row(Node n, string name) =>
            $"<li><a href=\"{PieceAddress(a, n.Key)}\"{(n.Key == current ? " class=\"cur\"" : "")} style=\"padding-left:{(0.5 + Math.Max(0, n.Key.Count(c => c == '/') - 1) * 0.9).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}rem\">" +
            $"<span>{E(name)}</span><i>{E(Stands(t, n))}</i></a></li>\n";
        if (t.Nodes.FirstOrDefault(n => n.Key == "tree") is { } root) sb.Append($"<ul>{Row(root, a.Name + ", the application")}</ul>\n");
        foreach (var (layer, systems) in ByLayer(a, t))
        {
            sb.Append($"<h2>{(layer.Length > 0 ? E(layer) : "No layer named")}</h2>\n<ul>\n");
            foreach (var (name, system) in systems)
            {
                if (system == null) { sb.Append($"<li class=\"none\"><span>{E(name)}<i>not specified yet</i></span></li>\n"); continue; }
                sb.Append(Row(system, name));
                foreach (var n in t.Nodes.Where(n => n.Key.StartsWith(system.Key + "/"))) sb.Append(Row(n, n.Key.Split('/')[^1] + (n.IsAlt ? ", a different spec" : "")));
            }
            sb.Append("</ul>\n");
        }
        return sb.Append("</nav>\n").ToString();
    }

    /// <summary>With no piece picked: how many stand where, and what each one not built yet waits for.</summary>
    static string PiecesInShort(App a, Breakdown t)
    {
        var pieces = t.Nodes.Where(n => !n.IsAlt).ToList();
        if (pieces.Count == 0)
            return "<h1>Pieces</h1>\n<p>Nothing is broken down into pieces yet. <a href=\"/running\">What is ready, and why the rest waits</a></p>\n";
        var sb = new StringBuilder("<h1>Pieces</h1>\n");
        var built = pieces.Where(n => n.State == "chosen").ToList();
        var waits = pieces.Where(n => n.State != "chosen").ToList();
        sb.Append($"<p>{built.Count} of {Count(pieces.Count, "piece")} {(built.Count == 1 ? "is" : "are")} built. Pick one to see its spec, its versions and what was found in it. <a href=\"/looks\">How it looks</a> has the pictures of their versions side by side.</p>\n");
        if (waits.Count > 0)
            sb.Append("<h2>Not built yet</h2>\n<div class=\"scroll\"><table class=\"calls\"><tr><th>Piece</th><th>Where it stands</th><th>What holds it back</th></tr>\n" + string.Join("", waits.Select(n =>
                $"<tr><td>{LinkedName(a, n.Key == "tree" ? "tree" : n.Piece)}</td><td>{E(Stands(t, n))}</td><td>{string.Join("<br>", HeldBack(a, t, n).Take(3))}</td></tr>\n")) + "</table></div>\n");
        var more = built.Select(n => (n, Held: HeldBack(a, t, n))).Where(x => x.Held.Count > 0).ToList();
        if (more.Count > 0)
            sb.Append("<h2>Built, with something still to come</h2>\n<div class=\"scroll\"><table class=\"calls\"><tr><th>Piece</th><th>What is to come</th></tr>\n" + string.Join("", more.Select(x =>
                $"<tr><td>{LinkedName(a, x.n.Key == "tree" ? "tree" : x.n.Piece)}</td><td>{string.Join("<br>", x.Held.Take(3))}</td></tr>\n")) + "</table></div>\n");
        return sb.ToString();
    }
}
