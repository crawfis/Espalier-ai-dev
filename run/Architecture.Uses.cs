using System.Text;

namespace Espalier;

/// <summary>
/// The architecture as layers: each system a box in the band of its layer, the highest layer at the top, and an
/// arrow from a system to each one it uses. It is drawn from the LAYER, SYSTEM and USES lines of architecture.md,
/// in the colors of the page it stands in. Pointing at a system leaves only its own arrows.
/// </summary>
static partial class Architecture
{
    /// <summary>The colors the drawing takes from its page, for a page that names none.</summary>
    public const string OwnColors = ":root{--ink:#1d2530;--soft:#5a6675;--line:#d3d9e0;--card:#fff;--page:#f3f5f8;--accent:#1f4e79}";

    sealed class Box
    {
        public string Name = "";
        public double X, Y, Width;            // the middle of the box, and how wide it is
        public List<int> Above = new(), Below = new();   // the arrows that meet its top edge and its bottom edge
    }

    /// <summary>
    /// Which system uses which, as SVG. Empty where the shape names no system.
    /// </summary>
    /// <param name="id">A name no other drawing on the same page has.</param>
    /// <param name="address">Where a system's own page is, or null where it has none.</param>
    public static string UsesSvg(Shape s, string id, Func<string, string?>? address = null)
    {
        if (s.Systems.Count == 0) return "";
        const double W = 940, Edge = 14, BoxHeight = 40, Between = 12, RowGap = 20, LabelHeight = 28, BandGap = 34;
        const int MostInRow = 6;
        var layers = s.Layers.AsEnumerable().Reverse().ToList();
        foreach (var sys in s.Systems) if (!layers.Any(l => Same(l, sys.Layer))) layers.Add(sys.Layer);

        // Where each band and each box stands.
        var boxes = new List<Box>();
        var bands = new List<(string Layer, double Top, double Bottom)>();
        double y = Edge;
        foreach (string layer in layers)
        {
            var inLayer = s.Systems.Where(x => Same(x.Layer, layer)).Select(x => x.Name).ToList();
            int rows = Math.Max(1, (inLayer.Count + MostInRow - 1) / MostInRow);
            double top = y, bottom = top + LabelHeight + rows * BoxHeight + (rows - 1) * RowGap + 14;
            for (int r = 0; r < rows; r++)
            {
                var row = inLayer.Skip(r * MostInRow).Take(MostInRow).ToList();
                double width = Math.Min(150, (W - 2 * Edge - 24 - (row.Count - 1) * Between) / row.Count);
                double left = (W - (row.Count * width + (row.Count - 1) * Between)) / 2;
                for (int i = 0; i < row.Count; i++)
                    boxes.Add(new Box { Name = row[i], Width = width, X = left + i * (width + Between) + width / 2, Y = top + LabelHeight + r * (BoxHeight + RowGap) + BoxHeight / 2 });
            }
            bands.Add((layer, top, bottom));
            y = bottom + BandGap;
        }
        double height = y - BandGap + Edge;
        int At(string name) => boxes.FindIndex(b => Same(b.Name, name));

        // An arrow from each system to each one it uses. It leaves the edge that faces the other, and the arrows
        // on one edge are spread along it in the order of what they lead to, so that they do not lie on each other.
        var arrows = new List<(int From, int To)>();
        foreach (var sys in s.Systems)
            foreach (string used in sys.Uses.Distinct(StringComparer.OrdinalIgnoreCase))
                if (At(sys.Name) is >= 0 and var from && At(used) is >= 0 and var to && from != to && !arrows.Contains((from, to))) arrows.Add((from, to));
        for (int k = 0; k < arrows.Count; k++)
        {
            var (from, to) = arrows[k];
            bool up = boxes[to].Y < boxes[from].Y - 1;
            (up ? boxes[from].Above : boxes[from].Below).Add(k);
            (up || Math.Abs(boxes[to].Y - boxes[from].Y) <= 1 ? boxes[to].Below : boxes[to].Above).Add(k);
        }
        double Port(int box, int arrow, bool above)
        {
            var b = boxes[box];
            int Other(int k) => arrows[k].From == box ? arrows[k].To : arrows[k].From;
            var order = (above ? b.Above : b.Below).OrderBy(k => boxes[Other(k)].X).ThenBy(k => k).ToList();
            return b.X + (order.Count == 1 ? 0 : (order.IndexOf(arrow) / (double)(order.Count - 1) - 0.5) * b.Width * 0.7);
        }

        var sb = new StringBuilder();
        sb.Append($"<svg id=\"{id}\" xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(W)} {N(height)}\" role=\"group\" aria-label=\"Which system uses which\" " +
                  "font-family=\"Segoe UI, Arial, sans-serif\" style=\"width:100%;min-width:640px;max-width:1040px;height:auto\">");
        sb.Append($"<style>#{id} .band{{fill:var(--page);stroke:var(--line)}}#{id} .part{{fill:none;stroke:var(--accent);stroke-width:1.4;stroke-dasharray:7 5}}" +
                  $"#{id} .layer{{fill:var(--soft);font-size:12px}}#{id} .runs{{fill:var(--accent);font-size:12px;text-anchor:end}}" +
                  $"#{id} .box{{fill:var(--card);stroke:var(--accent);stroke-width:1.6}}#{id} .name{{fill:var(--ink);text-anchor:middle}}" +
                  $"#{id} .system:is(:hover,:focus) .box{{stroke-width:3}}#{id} .system{{outline:none;cursor:default}}#{id} a.system{{cursor:pointer}}" +
                  $"#{id} .uses{{fill:none;stroke:var(--soft);stroke-width:1.2;opacity:.5;marker-end:url(#{id}-tip)}}#{id} .tip{{fill:var(--soft)}}#{id} .tip-own{{fill:var(--accent)}}#{id} .tip-other{{fill:var(--ink)}}");
        // Pointing at a system leaves its own arrows: solid to what it uses, dashed from what uses it. The systems
        // at the other ends stay as they are and the rest are dimmed, since an arrow may pass behind a box on its way.
        for (int i = 0; i < boxes.Count; i++)
        {
            string pointed = $"#{id}:has(.system-{i}:is(:hover,:focus))";
            var ends = arrows.Where(k => k.From == i || k.To == i).Select(k => k.From == i ? k.To : k.From).Append(i).Distinct();
            string kept = $"{pointed} :is({string.Join(",", ends.Select(e => $".system-{e}"))})";
            sb.Append($"{pointed} .box{{stroke-opacity:.3}}{pointed} .name{{opacity:.35}}{kept} .box{{stroke-opacity:1}}{kept} .name{{opacity:1}}");
            sb.Append($"{pointed} .uses{{opacity:.06}}{pointed} .uses.from-{i}{{opacity:1;stroke:var(--accent);stroke-width:2.2;marker-end:url(#{id}-tip-own)}}" +
                      $"{pointed} .uses.to-{i}{{opacity:1;stroke:var(--ink);stroke-width:1.8;stroke-dasharray:6 4;marker-end:url(#{id}-tip-other)}}");
        }
        sb.Append("</style><defs>");
        foreach (string tip in new[] { "tip", "tip-own", "tip-other" })
            sb.Append($"<marker id=\"{id}-{tip}\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" markerUnits=\"userSpaceOnUse\" orient=\"auto\"><path class=\"{tip}\" d=\"M0 0L10 5L0 10z\"/></marker>");
        sb.Append("</defs>");

        // A part that runs on its own is outlined around its layers, and named at the outline's top right.
        string PartOf(int band) => s.PartOf.TryGetValue(bands[band].Layer, out var of) ? of : "";
        for (int b = 0; b < bands.Count; b++)
        {
            sb.Append($"<rect class=\"band\" x=\"{N(Edge)}\" y=\"{N(bands[b].Top)}\" width=\"{N(W - 2 * Edge)}\" height=\"{N(bands[b].Bottom - bands[b].Top)}\" rx=\"10\"/>");
            sb.Append($"<text class=\"layer\" x=\"{N(Edge + 12)}\" y=\"{N(bands[b].Top + 18)}\">{E(bands[b].Layer.Length > 0 ? "layer: " + bands[b].Layer : "no layer named")}</text>");
            string of = PartOf(b);
            if (of.Length == 0 || (b > 0 && PartOf(b - 1) == of)) continue;
            int last = b;
            while (last + 1 < bands.Count && PartOf(last + 1) == of) last++;
            sb.Append($"<rect class=\"part\" x=\"{N(Edge - 7)}\" y=\"{N(bands[b].Top - 7)}\" width=\"{N(W - 2 * Edge + 14)}\" height=\"{N(bands[last].Bottom - bands[b].Top + 14)}\" rx=\"14\"/>");
            sb.Append($"<text class=\"runs\" x=\"{N(W - Edge - 12)}\" y=\"{N(bands[b].Top + 18)}\">runs on its own: {E(of)}</text>");
        }

        // The arrows lie under the boxes, so that one that passes a box on its way goes behind it.
        for (int k = 0; k < arrows.Count; k++)
        {
            var (from, to) = arrows[k];
            Box a = boxes[from], b = boxes[to];
            bool level = Math.Abs(b.Y - a.Y) <= 1, up = !level && b.Y < a.Y;
            double x1 = Port(from, k, up), y1 = a.Y + (up ? -1 : 1) * BoxHeight / 2;
            double x2 = Port(to, k, !up && !level), y2 = b.Y + (up || level ? 1 : -1) * BoxHeight / 2;
            double bend = level ? 16 : Math.Clamp(Math.Abs(y2 - y1) * 0.45, 14, 90);
            double c1 = y1 + (up ? -bend : bend), c2 = y2 + (up || level ? bend : -bend);
            sb.Append($"<path class=\"uses from-{from} to-{to}\" d=\"M{N(x1)} {N(y1)}C{N(x1)} {N(c1)} {N(x2)} {N(c2)} {N(x2)} {N(y2)}\"/>");
        }

        for (int i = 0; i < boxes.Count; i++)
        {
            var b = boxes[i];
            var uses = arrows.Where(k => k.From == i).Select(k => boxes[k.To].Name).ToList();
            var usedBy = arrows.Where(k => k.To == i).Select(k => boxes[k.From].Name).ToList();
            string does = s.Does.TryGetValue(b.Name, out var d) && d.Length > 0 ? ": " + d : "";
            string says = $"{b.Name}{does}. {(uses.Count > 0 ? "Uses " + string.Join(", ", uses) : "Uses no other system")}. {(usedBy.Count > 0 ? "Used by " + string.Join(", ", usedBy) : "No other system uses it")}.";
            string? to = address?.Invoke(b.Name);
            sb.Append(to != null ? $"<a class=\"system system-{i}\" href=\"{E(to)}\">" : $"<g class=\"system system-{i}\" tabindex=\"0\">");
            sb.Append($"<title>{E(says)}</title><rect class=\"box\" x=\"{N(b.X - b.Width / 2)}\" y=\"{N(b.Y - BoxHeight / 2)}\" width=\"{N(b.Width)}\" height=\"{N(BoxHeight)}\" rx=\"8\"/>");
            // A name too long for its box is set on two lines, broken after the hyphen nearest its middle.
            double room = b.Width - 12;
            var lines = new List<string> { b.Name };
            if (b.Name.Length * 6.7 > room && b.Name.Contains('-'))
            {
                int cut = Enumerable.Range(0, b.Name.Length).Where(c => b.Name[c] == '-').OrderBy(c => Math.Abs(c - b.Name.Length / 2.0)).First();
                lines = new List<string> { b.Name[..(cut + 1)], b.Name[(cut + 1)..] };
            }
            double needs = lines.Max(l => l.Length) * 6.7, size = needs > room ? Math.Max(9, 12.5 * room / needs) : 12.5;
            for (int l = 0; l < lines.Count; l++)
                sb.Append($"<text class=\"name\" x=\"{N(b.X)}\" y=\"{N(b.Y + 4 + (l - (lines.Count - 1) / 2.0) * 14)}\" font-size=\"{N(size)}\">{E(lines[l])}</text>");
            sb.Append(to != null ? "</a>" : "</g>");
        }
        return sb.Append("</svg>").ToString();
    }

    /// <summary>What the drawing shows, in a line for under it.</summary>
    public static string UsesKey(Shape s) =>
        "A box is a system and a band is a layer, the highest at the top. An arrow goes from a system to one it uses. " +
        (s.Parts.Count > 0 ? "A dashed outline is a part that runs on its own. " : "") +
        "An arrow may pass behind a box on its way. Point at a system, or move to it with the Tab key, to see only its own arrows and the systems at their ends: solid to what it uses, dashed from what uses it.";
}
