using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Espalier;

/// <summary>
/// The architecture for a person: one page with what it says in short, a diagram of each shape, and the
/// questions still open on it. A diagram is drawn from the labeled lines of architecture.md, in the manner
/// of a data flow diagram: a circle for a system, a box for someone or something outside, an open box for
/// something kept, and an arrow for what passes. Nothing here judges an architecture.
/// </summary>
static partial class Architecture
{
    public const string PageName = "architecture.html";

    /// <summary>One shape: the one proposed, or another the architect thought worth building.</summary>
    public sealed class Shape
    {
        public string Name = "", Differs = "";
        public List<string> Layers = new();                                   // lowest first, as written
        public List<(string Name, string Layer, List<string> Uses)> Systems = new();
        public List<string> Externals = new(), Stores = new();
        public List<(string From, string To, string What)> Flows = new();
        public List<string> Parts = new();                                    // the parts that run separately, where there is more than one
        public Dictionary<string, string> PartOf = new(StringComparer.OrdinalIgnoreCase);   // a layer, to the part it belongs to
        public Dictionary<string, string> Does = new(StringComparer.OrdinalIgnoreCase);     // a system, to what its line says it does
    }

    static readonly Regex Labeled = new(@"^(PART|LAYER|SYSTEM|EXTERNAL|STORE|FLOW|USES|SHAPE):\s*(.*)$");
    static readonly Regex Flow = new(@"^(.+?)\s*->\s*(.+?)\s*(?::\s*(.*))?$");

    public static (List<string> Short, Shape Proposed, List<Shape> Others) Parse(IEnumerable<string> lines)
    {
        var proposed = new Shape();
        var others = new List<Shape>();
        var brief = new List<string>();
        var cur = proposed;
        string section = "", part = "";
        bool code = false;
        foreach (string raw in lines)
        {
            string l = raw.Trim();
            if (l.StartsWith("```")) { code = !code; continue; }
            if (code) continue;
            if (l.StartsWith("## ")) { section = l[3..].Trim().ToLowerInvariant(); part = ""; continue; }
            if (section == "in short") { if (l.Length > 0) brief.Add(l); continue; }
            var m = Labeled.Match(l);
            if (!m.Success)
            {
                // Under a SHAPE line, plain lines say what that shape is better and worse at.
                if (cur != proposed && section == "other shapes" && l.Length > 0 && !Regex.IsMatch(l, @"^[A-Z][A-Z ]+:")) cur.Differs += " " + l;
                continue;
            }
            string value = m.Groups[2].Value.Trim();
            var parts = value.Split(" : ", 3);
            switch (m.Groups[1].Value)
            {
                case "SHAPE": cur = new Shape { Name = parts[0].Trim(), Differs = parts.Length > 1 ? string.Join(" : ", parts.Skip(1)).Trim() : "" }; others.Add(cur); part = ""; break;
                case "PART": part = parts[0].Trim(); if (!cur.Parts.Any(x => Same(x, part))) cur.Parts.Add(part); break;
                case "LAYER":
                {
                    string layer = parts[0].Trim();
                    cur.Layers.Add(layer);
                    // A layer belongs to the part whose PART line it stands under. A model has also named the part in brackets, first on the line.
                    string of = part.Length > 0 ? part
                        : parts.Length > 1 && Regex.Match(parts[1], @"^\(([^)]+)\)") is { Success: true } named ? cur.Parts.FirstOrDefault(x => Same(x, named.Groups[1].Value.Trim())) ?? "" : "";
                    if (of.Length > 0) cur.PartOf[layer] = of;
                    break;
                }
                case "SYSTEM":
                    cur.Systems.Add((parts[0].Trim(), parts.Length > 1 ? Regex.Replace(parts[1].Trim(), @"^LAYER\s+", "") : "", new()));
                    if (parts.Length > 2) cur.Does[parts[0].Trim()] = parts[2].Trim();
                    break;
                case "USES": if (cur.Systems.Count > 0) cur.Systems[^1].Uses.AddRange(Regex.Matches(value, @"[\w\-]+").Select(x => x.Value)); break;
                case "EXTERNAL": cur.Externals.Add(parts[0].Trim()); break;
                case "STORE": cur.Stores.Add(parts[0].Trim()); break;
                case "FLOW": if (Flow.Match(value) is { Success: true } f) cur.Flows.Add((f.Groups[1].Value.Trim(), f.Groups[2].Value.Trim(), f.Groups[3].Value.Trim())); break;
            }
        }
        return (brief, proposed, others);
    }

    /// <summary>
    /// The part of architecture.md that the builder of a piece in one system needs, for a model that is given text
    /// and opens no files: what the application is in short, the layers, the words, that system, and the systems it
    /// may use. The other systems, the choices, the flows, the traces and the shapes that were not chosen are left
    /// out. Null where the system is not found under Systems, so that the whole is given.
    /// </summary>
    public static string? PartFor(IReadOnlyList<string> lines, string system)
    {
        var mine = Parse(lines).Proposed.Systems.FirstOrDefault(s => Same(s.Name, system));
        if (mine.Name == null) return null;
        var wanted = new HashSet<string>(mine.Uses, StringComparer.OrdinalIgnoreCase) { mine.Name };
        static bool Whole(string section) => section is "in short" or "layers" or "words" or "names";
        var keep = new List<string>();
        string section = "";
        bool inWanted = false, found = false;
        foreach (string line in lines)
        {
            if (line.StartsWith("## "))
            {
                section = line[3..].Trim().ToLowerInvariant();
                inWanted = false;
                if (Whole(section) || section == "systems") keep.Add(line);
            }
            else if (section.Length == 0 || Whole(section)) keep.Add(line);
            else if (section == "systems")
            {
                if (Labeled.Match(line.Trim()) is { Success: true } m && m.Groups[1].Value == "SYSTEM")
                {
                    string name = m.Groups[2].Value.Split(" : ")[0].Trim();
                    inWanted = wanted.Contains(name);
                    found |= Same(name, mine.Name);
                }
                if (inWanted) keep.Add(line);
            }
        }
        if (!found) return null;
        return string.Join("\n", keep).TrimEnd() + "\n\n(The rest of architecture.md is left out here: the other systems, the choices, the flows, the traces and the shapes that were not chosen.)";
    }

    static string E(string s) => WebUtility.HtmlEncode(s);
    static string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The diagram of one shape, as SVG. Layers are bands, highest at the top; what is outside goes above or below them.</summary>
    public static string Svg(Shape s)
    {
        const double W = 940, RowH = 132, R = 44, HalfW = 68, HalfH = 21;
        var layers = s.Layers.AsEnumerable().Reverse().ToList();
        foreach (var sys in s.Systems) if (!layers.Contains(sys.Layer)) layers.Add(sys.Layer);
        var systems = s.Systems.Select(x => x.Name).ToList();
        // What passes is drawn from the FLOW lines. An architecture with none shows which system uses which.
        // Inside the application: what passes between its systems, one arrow for each pair and direction. What
        // crosses its edge is on the picture from outside and in the list under this one.
        bool usesOnly = s.Flows.Count == 0;
        var flows = s.Flows.Where(f => systems.Any(x => Same(x, f.From)) && systems.Any(x => Same(x, f.To)))
            .GroupBy(f => (f.From.ToLowerInvariant(), f.To.ToLowerInvariant()))
            .Select(g => (g.First().From, g.First().To, What: string.Join("; ", g.Select(x => x.What).Where(w => w.Length > 0).Distinct()))).ToList();
        if (usesOnly) foreach (var sys in s.Systems) foreach (string u in sys.Uses.Where(u => systems.Any(x => Same(x, u)))) flows.Add((sys.Name, u, ""));
        int LayerOf(string name) => s.Systems.FindIndex(x => Same(x.Name, name)) is >= 0 and var i ? layers.IndexOf(s.Systems[i].Layer) : -1;
        // Someone or something outside stands above the layers when it deals with the upper half of them, and below otherwise.
        var above = new List<string>();
        var below = new List<string>();
        foreach (string e in new List<string>())
        {
            var touched = flows.Where(f => Same(f.From, e) || Same(f.To, e)).Select(f => LayerOf(Same(f.From, e) ? f.To : f.From)).Where(i => i >= 0).ToList();
            (touched.Count > 0 && touched.Average() > (layers.Count - 1) / 2.0 ? below : above).Add(e);
        }
        var rows = new List<(string Band, List<(string Name, char Kind)> Nodes)>();
        if (above.Count > 0) rows.Add(("", above.Select(e => (e, 'E')).ToList()));
        foreach (string layer in layers) rows.Add((layer, s.Systems.Where(x => x.Layer == layer).Select(x => (x.Name, 'S')).ToList()));
        if (below.Count > 0) rows.Add(("", below.Select(e => (e, 'E')).ToList()));
        var at = new Dictionary<string, (double X, double Y, char Kind)>(StringComparer.OrdinalIgnoreCase);
        var sb = new StringBuilder();
        double height = rows.Count * RowH + 16;
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(W)} {N(height)}\" role=\"img\" font-family=\"Segoe UI, Arial, sans-serif\">");
        sb.Append("<defs><marker id=\"tip\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M0 0L10 5L0 10z\" fill=\"#444\"/></marker></defs>");
        sb.Append($"<rect width=\"{N(W)}\" height=\"{N(height)}\" fill=\"#fff\"/>");
        for (int r = 0; r < rows.Count; r++)
        {
            double y = 8 + r * RowH + RowH / 2;
            if (rows[r].Band.Length > 0 || s.Layers.Count > 0 && rows[r].Nodes.All(n => n.Kind == 'S'))
            {
                sb.Append($"<rect x=\"8\" y=\"{N(y - RowH / 2 + 6)}\" width=\"{N(W - 16)}\" height=\"{N(RowH - 12)}\" rx=\"10\" fill=\"#f3f5f8\" stroke=\"#d3d9e0\"/>");
                sb.Append($"<text x=\"20\" y=\"{N(y - RowH / 2 + 24)}\" font-size=\"12\" fill=\"#5a6675\">{E(rows[r].Band.Length > 0 ? "layer: " + rows[r].Band : "no layer named")}</text>");
            }
            for (int i = 0; i < rows[r].Nodes.Count; i++)
                at[rows[r].Nodes[i].Name] = (W * (i + 1) / (rows[r].Nodes.Count + 1), y, rows[r].Nodes[i].Kind);
        }
        // A part that runs on its own is outlined around its layers, and named at the outline's top right.
        string PartOfRow(int r) => s.PartOf.TryGetValue(rows[r].Band, out var of) ? of : "";
        for (int r = 0; r < rows.Count; r++)
        {
            string of = PartOfRow(r);
            if (of.Length == 0 || (r > 0 && PartOfRow(r - 1) == of)) continue;
            int last = r;
            while (last + 1 < rows.Count && PartOfRow(last + 1) == of) last++;
            double top = 8 + r * RowH + 2, bottom = 8 + (last + 1) * RowH - 2;
            sb.Append($"<rect x=\"3\" y=\"{N(top)}\" width=\"{N(W - 6)}\" height=\"{N(bottom - top)}\" rx=\"12\" fill=\"none\" stroke=\"#1f4e79\" stroke-width=\"1.4\" stroke-dasharray=\"7 5\"/>");
            sb.Append($"<text x=\"{N(W - 20)}\" y=\"{N(top + 22)}\" font-size=\"12\" text-anchor=\"end\" fill=\"#1f4e79\">runs on its own: {E(of)}</text>");
        }
        (double X, double Y) Rim((double X, double Y, char Kind) n, double dx, double dy)
        {
            if (n.Kind == 'S') return (n.X + R * dx, n.Y + R * dy);
            double t = Math.Min(Math.Abs(dx) < 1e-9 ? 1e9 : HalfW / Math.Abs(dx), Math.Abs(dy) < 1e-9 ? 1e9 : HalfH / Math.Abs(dy));
            return (n.X + dx * t, n.Y + dy * t);
        }
        var labels = new StringBuilder();
        foreach (var f in flows)
        {
            if (!at.TryGetValue(f.From, out var a) || !at.TryGetValue(f.To, out var b) || Same(f.From, f.To)) continue;
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1) continue;
            dx /= len; dy /= len;
            var p = Rim(a, dx, dy);
            var q = Rim(b, -dx, -dy);
            // Two arrows between the same pair, one each way, are drawn side by side.
            double shift = flows.Any(o => Same(o.From, f.To) && Same(o.To, f.From)) ? 8 : 0;
            double px = p.X - dy * shift, py = p.Y + dx * shift, qx = q.X - dy * shift, qy = q.Y + dx * shift;
            // An arrow that would pass behind another node goes round it.
            bool behind = at.Any(o => !Same(o.Key, f.From) && !Same(o.Key, f.To)
                && Math.Abs((o.Value.X - a.X) * dy - (o.Value.Y - a.Y) * dx) < R + 10 && (o.Value.X - a.X) * dx + (o.Value.Y - a.Y) * dy is > 0 and var along && along < len);
            double cx = (px + qx) / 2 - dy * (behind ? 190 : 0), cy = (py + qy) / 2 + dx * (behind ? 190 : 0);
            sb.Append($"<path d=\"M{N(px)} {N(py)}Q{N(cx)} {N(cy)} {N(qx)} {N(qy)}\" fill=\"none\" stroke=\"#444\" stroke-width=\"1.4\"{(usesOnly ? " stroke-dasharray=\"5 4\"" : "")} marker-end=\"url(#tip)\"/>");
            if (f.What.Length > 0)
                labels.Append($"<text x=\"{N(0.3364 * px + 0.4872 * cx + 0.1764 * qx)}\" y=\"{N(0.3364 * py + 0.4872 * cy + 0.1764 * qy + 4)}\" font-size=\"11.5\" text-anchor=\"middle\" fill=\"#1d2530\" stroke=\"#fff\" stroke-width=\"4\" paint-order=\"stroke\">{E(f.What)}</text>");
        }
        foreach (var (name, n) in at)
        {
            if (n.Kind == 'S') sb.Append($"<circle cx=\"{N(n.X)}\" cy=\"{N(n.Y)}\" r=\"{N(R)}\" fill=\"#fff\" stroke=\"#1f4e79\" stroke-width=\"2\"/>");
            else if (n.Kind == 'E') sb.Append($"<rect x=\"{N(n.X - HalfW)}\" y=\"{N(n.Y - HalfH)}\" width=\"{N(2 * HalfW)}\" height=\"{N(2 * HalfH)}\" fill=\"#fff\" stroke=\"#333\" stroke-width=\"1.6\"/>");
            else sb.Append($"<rect x=\"{N(n.X - HalfW)}\" y=\"{N(n.Y - HalfH)}\" width=\"{N(2 * HalfW)}\" height=\"{N(2 * HalfH)}\" fill=\"#fff\"/>" +
                           $"<path d=\"M{N(n.X - HalfW)} {N(n.Y - HalfH)}h{N(2 * HalfW)}M{N(n.X - HalfW)} {N(n.Y + HalfH)}h{N(2 * HalfW)}\" stroke=\"#333\" stroke-width=\"1.6\"/>");
            sb.Append($"<text x=\"{N(n.X)}\" y=\"{N(n.Y + 4)}\" font-size=\"{(name.Length > 12 ? "10.5" : "12.5")}\" text-anchor=\"middle\" fill=\"#111\">{E(name)}</text>");
        }
        sb.Append(labels).Append("</svg>");
        return sb.ToString();
    }

    /// <summary>The application from outside: one circle, with who and what stands around it and what passes each way.</summary>
    public static string Context(Shape s, string app)
    {
        // At this level a flow names the application itself, one of its parts, or one of its systems.
        bool In(string n) => Same(n, app) || s.Parts.Any(x => Same(x, n)) || s.Systems.Any(x => Same(x.Name, n));
        var around = s.Externals.Select(e => (Name: e, Kind: 'E')).Concat(s.Stores.Select(k => (Name: k, Kind: 'K'))).ToList();
        if (around.Count == 0) return "";
        const double W = 940, HalfW = 78, HalfH = 22, R = 62;
        double H = Math.Max(260, (around.Count + 1) / 2 * 190 + 40), cx = W / 2, cy = H / 2;
        var sb = new StringBuilder();
        sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(W)} {N(H)}\" role=\"img\" font-family=\"Segoe UI, Arial, sans-serif\">");
        sb.Append("<defs><marker id=\"tip\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M0 0L10 5L0 10z\" fill=\"#444\"/></marker></defs>");
        sb.Append($"<rect width=\"{N(W)}\" height=\"{N(H)}\" fill=\"#fff\"/>");
        // What passes one way, as up to three short lines of text set one under the other, starting at height y.
        string Label(IEnumerable<string> what, double x, double y, bool upward)
        {
            var lines = new List<string>();
            foreach (string w in what.Where(z => z.Length > 0).Distinct())
                if (lines.Count > 0 && lines[^1].Length + w.Length + 2 <= 36) lines[^1] += "; " + w; else lines.Add(w);
            if (lines.Count > 3) { lines = lines.Take(3).ToList(); lines[2] += "; ..."; }
            if (lines.Count == 0) return "";
            double top = upward ? y - 13 * (lines.Count - 1) : y;
            return $"<text font-size=\"11.5\" text-anchor=\"middle\" fill=\"#1d2530\" stroke=\"#fff\" stroke-width=\"4\" paint-order=\"stroke\">" +
                   string.Concat(lines.Select((l, i) => $"<tspan x=\"{N(x)}\" y=\"{N(top + 13 * i)}\">{E(l)}</tspan>")) + "</text>";
        }
        for (int i = 0; i < around.Count; i++)
        {
            bool left = i % 2 == 0;
            int inColumn = left ? (around.Count + 1) / 2 : around.Count / 2;
            double x = left ? 96 : W - 96, y = H * (i / 2 + 1) / (inColumn + 1), ex = left ? x + HalfW : x - HalfW;
            string name = around[i].Name;
            var into = s.Flows.Where(f => Same(f.From, name) && In(f.To)).Select(f => f.What).ToList();
            var outOf = s.Flows.Where(f => Same(f.To, name) && In(f.From)).Select(f => f.What).ToList();
            double dx = cx - ex, dy = cy - y, len = Math.Sqrt(dx * dx + dy * dy);
            double ax = cx - dx / len * R, ay = cy - dy / len * R, mx = ex + (ax - ex) * 0.36, my = y + (ay - y) * 0.36;   // nearer the outside, where the lines are furthest apart
            if (into.Count > 0)
                sb.Append($"<line x1=\"{N(ex)}\" y1=\"{N(y - 9)}\" x2=\"{N(ax)}\" y2=\"{N(ay - 9)}\" stroke=\"#444\" stroke-width=\"1.4\" marker-end=\"url(#tip)\"/>").Append(Label(into, mx, my - 17, true));
            if (outOf.Count > 0)
                sb.Append($"<line x1=\"{N(ax)}\" y1=\"{N(ay + 9)}\" x2=\"{N(ex)}\" y2=\"{N(y + 9)}\" stroke=\"#444\" stroke-width=\"1.4\" marker-end=\"url(#tip)\"/>").Append(Label(outOf, mx, my + 25, false));
            sb.Append(around[i].Kind == 'E'
                ? $"<rect x=\"{N(x - HalfW)}\" y=\"{N(y - HalfH)}\" width=\"{N(2 * HalfW)}\" height=\"{N(2 * HalfH)}\" fill=\"#fff\" stroke=\"#333\" stroke-width=\"1.6\"/>"
                : $"<path d=\"M{N(x - HalfW)} {N(y - HalfH)}h{N(2 * HalfW)}M{N(x - HalfW)} {N(y + HalfH)}h{N(2 * HalfW)}\" stroke=\"#333\" stroke-width=\"1.6\"/>");
            sb.Append($"<text x=\"{N(x)}\" y=\"{N(y + 4)}\" font-size=\"12.5\" text-anchor=\"middle\" fill=\"#111\">{E(name)}</text>");
        }
        sb.Append($"<circle cx=\"{N(cx)}\" cy=\"{N(cy)}\" r=\"{N(R)}\" fill=\"#fff\" stroke=\"#1f4e79\" stroke-width=\"2\"/><text x=\"{N(cx)}\" y=\"{N(cy + 4)}\" font-size=\"12.5\" text-anchor=\"middle\" fill=\"#111\">{E(app)}</text></svg>");
        return sb.ToString();
    }

    /// <summary>The page: in short, the diagram, the other shapes, and the questions the architect raised.</summary>
    public static string Html(App a)
    {
        var (brief, proposed, others) = Parse(T.Read(a.Rel("architecture.md")));
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>" + E(a.Name) + ": architecture</title><style>" +
                  OwnColors + "body{font:15px/1.5 Segoe UI,Arial,sans-serif;color:#1d2530;max-width:980px;margin:24px auto;padding:0 16px}h1{font-size:22px}h2{font-size:17px;margin-top:28px}" +
                  "svg{width:100%;height:auto;border:1px solid #d3d9e0;border-radius:8px;background:#fff}.key{color:#5a6675;font-size:13px}.q{border-left:3px solid #1f4e79;padding:2px 12px;margin:12px 0}code{background:#f3f5f8;padding:1px 4px;border-radius:3px}table{border-collapse:collapse}td,th{border-bottom:1px solid #e3e7ec;padding:3px 12px 3px 0;text-align:left;font-size:13.5px}" +
                  "</style></head><body>");
        sb.Append($"<h1>{E(a.Name)}: the architecture</h1>");
        sb.Append("<p class=\"key\">Drawn from <code>architecture.md</code>, which has the detail the roles work from. Written again by <code>espalier architecture</code>.</p>");
        if (brief.Count > 0) { sb.Append("<h2>In short</h2>"); foreach (string p in brief) sb.Append($"<p>{E(p)}</p>"); }
        if (Context(proposed, a.Name) is { Length: > 0 } outside)
            sb.Append("<h2>From outside</h2>").Append(outside).Append("<p class=\"key\">The application as one circle. A box is someone or something outside it, an open box is something kept, and an arrow is what passes.</p>");
        if (UsesSvg(proposed, "uses") is { Length: > 0 } uses)
            sb.Append("<h2>Inside: which system uses which</h2>").Append(uses).Append($"<p class=\"key\">{E(UsesKey(proposed))}</p>");
        sb.Append("<h2>Inside: the shape proposed</h2>").Append(Svg(proposed));
        sb.Append("<p class=\"key\">A circle is a system and a band is a layer, the highest at the top. " +
                  (proposed.Parts.Count > 0 ? "A dashed outline is a part that runs on its own. " : "") +
                  (proposed.Flows.Count > 0 ? "An arrow is what passes between two systems." : "No flows are written yet, so a dashed arrow shows only which system uses which.") + "</p>");
        bool IsPart(string n) => proposed.Parts.Any(x => Same(x, n));
        var between = proposed.Flows.Where(f => IsPart(f.From) && IsPart(f.To)).ToList();
        if (between.Count > 0)
        {
            sb.Append("<h2>Between the parts that run on their own</h2><table><tr><th>From</th><th>To</th><th>What passes</th></tr>");
            foreach (var f in between) sb.Append($"<tr><td>{E(f.From)}</td><td>{E(f.To)}</td><td>{E(f.What)}</td></tr>");
            sb.Append("</table>");
        }
        var edge = proposed.Flows.Where(f => !(proposed.Systems.Any(x => Same(x.Name, f.From)) && proposed.Systems.Any(x => Same(x.Name, f.To))) && !between.Contains(f)).ToList();
        if (edge.Count > 0)
        {
            sb.Append("<h2>What crosses its edge</h2><table><tr><th>From</th><th>To</th><th>What passes</th></tr>");
            foreach (var f in edge) sb.Append($"<tr><td>{E(f.From)}</td><td>{E(f.To)}</td><td>{E(f.What)}</td></tr>");
            sb.Append("</table>");
        }
        if (others.Count > 0)
        {
            sb.Append("<h2>Other shapes it could take</h2>");
            foreach (var o in others) sb.Append($"<h3>{E(o.Name)}</h3><p>{E(o.Differs.Trim())}</p>").Append(o.Systems.Count > 0 ? Svg(o) : "");
        }
        var asked = a.Points().Where(p => p.RaisedByRole == "architect" && !p.Dropped).ToList();
        if (asked.Count > 0)
        {
            sb.Append("<h2>Questions on it</h2>");
            foreach (var p in asked)
            {
                sb.Append($"<div class=\"q\"><p><b>{E(p.Id)}</b> {E(T.OneLine(T.Get(p.L, "ABOUT")))}</p>");
                foreach (string c in p.L.Where(x => x.TrimStart().StartsWith('('))) sb.Append($"<p>{E(c.Trim())}</p>");
                sb.Append($"<p class=\"key\">Built on meanwhile: {E(p.RuleNow)}<br>To answer: <code>espalier answer {E(p.Id)} \"...\"</code></p></div>");
            }
        }
        return sb.Append("</body></html>").ToString();
    }

    /// <summary>Writes the page beside architecture.md. Null where there is no architecture yet.</summary>
    public static string? Write(App a)
    {
        if (!a.Has("architecture.md")) return null;
        string file = a.Rel(PageName);
        File.WriteAllText(file, Html(a), new UTF8Encoding(false));
        return file;
    }
}
