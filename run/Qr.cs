using System.Text;

namespace Espalier;

/// <summary>
/// A QR code of a short text, made here (ISO/IEC 18004). What it is used for is a person's own link, which lets whoever
/// has it act as that person, so it is never sent anywhere to be drawn. The text is kept as its bytes (UTF-8), a code can
/// lose about 15 in 100 of itself and still be read (level M), and the smallest size that holds the text is used.
/// </summary>
static class Qr
{
    // Level M, by size 1 to 40: the check bytes of each block, and how many blocks. The first entry is not used.
    static readonly int[] Check = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26,
                                    26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 };
    static readonly int[] Blocks = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16,
                                     17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 };

    /// <summary>Whether a text is short enough for any code to hold.</summary>
    public static bool Holds(string text) => SizeFor(Encoding.UTF8.GetByteCount(text)) > 0;

    /// <summary>
    /// The squares of the code, by row and then column: true is dark. Without the white edge around it.
    /// Of the eight patterns that may be laid over it, the one that scores best is used, unless one is named.
    /// </summary>
    public static bool[,] Modules(string text, int mask = -1)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        int version = SizeFor(bytes.Length);
        if (version == 0) throw new ArgumentException("The text is too long for a QR code.", nameof(text));
        int n = 17 + 4 * version;
        var dark = new bool[n, n];
        var fixedAt = new bool[n, n];
        Patterns(version, dark, fixedAt);
        Place(Interleaved(version, Data(version, bytes)), dark, fixedAt);
        if (mask < 0)
        {
            // Each is scored as it would be read, with the format and the size written.
            int best = int.MaxValue;
            for (int m = 0; m < 8; m++)
            {
                Mask(m, dark, fixedAt);
                Format(m, dark);
                Size(version, dark);
                int score = Penalty(dark);
                if (score < best) (best, mask) = (score, m);
                Mask(m, dark, fixedAt);
            }
        }
        Mask(mask, dark, fixedAt);
        Format(mask, dark);
        Size(version, dark);
        return dark;
    }

    /// <summary>
    /// The code as a picture to put in a page: black on white whatever the page's colors are, since a phone often does
    /// not read a code drawn light on dark, with the white edge of four squares that it needs.
    /// </summary>
    public static string Svg(string text, string label)
    {
        var dark = Modules(text);
        int n = dark.GetLength(0), all = n + 8;
        var path = new StringBuilder();
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                if (!dark[y, x]) continue;
                int from = x;
                while (x + 1 < n && dark[y, x + 1]) x++;
                path.Append($"M{from + 4} {y + 4}h{x - from + 1}v1h-{x - from + 1}z");
            }
        string name = label.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {all} {all}\" role=\"img\" aria-label=\"{name}\" shape-rendering=\"crispEdges\">" +
               $"<rect width=\"{all}\" height=\"{all}\" fill=\"#fff\"/><path fill=\"#000\" d=\"{path}\"/></svg>";
    }

    /// <summary>How many squares are left for data and check bytes, in whole bytes.</summary>
    static int Room(int version)
    {
        int bits = (16 * version + 128) * version + 64;
        if (version >= 2)
        {
            int align = version / 7 + 2;
            bits -= (25 * align - 10) * align - 55;
            if (version >= 7) bits -= 36;
        }
        return bits / 8;
    }

    static int DataBytes(int version) => Room(version) - Check[version] * Blocks[version];

    /// <summary>The smallest size that holds that many bytes, or 0 where none does.</summary>
    static int SizeFor(int count)
    {
        for (int v = 1; v <= 40; v++)
            if (4 + (v < 10 ? 8 : 16) + 8L * count <= 8L * DataBytes(v)) return v;
        return 0;
    }

    /// <summary>The data bytes: that it is bytes, how many, the bytes, an end mark, and filling.</summary>
    static byte[] Data(int version, byte[] bytes)
    {
        var data = new byte[DataBytes(version)];
        int at = 0;
        void Put(int value, int bits)
        {
            for (int i = bits - 1; i >= 0; i--, at++)
                if ((value >> i & 1) != 0) data[at / 8] |= (byte)(0x80 >> (at % 8));
        }
        Put(4, 4);
        Put(bytes.Length, version < 10 ? 8 : 16);
        foreach (byte b in bytes) Put(b, 8);
        // The end mark is up to four light bits, and the rest of its byte is light too: all of them are zero already.
        int used = (Math.Min(at + 4, data.Length * 8) + 7) / 8;
        for (int i = used; i < data.Length; i++) data[i] = (byte)((i - used) % 2 == 0 ? 0xEC : 0x11);
        return data;
    }

    /// <summary>Multiplication in the field of 256 that the check bytes are worked out in.</summary>
    static int Times(int a, int b)
    {
        int product = 0;
        for (int i = 7; i >= 0; i--)
        {
            product = (product << 1) ^ ((product >> 7) * 0x11D);
            product ^= ((b >> i) & 1) * a;
        }
        return product;
    }

    /// <summary>The data cut into blocks, each given its check bytes, and all dealt out a byte at a time.</summary>
    static byte[] Interleaved(int version, byte[] data)
    {
        int count = Blocks[version], check = Check[version];
        // The divisor of the Reed-Solomon code, highest power first and without its leading 1.
        var divisor = new int[check];
        divisor[check - 1] = 1;
        for (int i = 0, root = 1; i < check; i++, root = Times(root, 2))
            for (int j = 0; j < check; j++)
                divisor[j] = Times(divisor[j], root) ^ (j + 1 < check ? divisor[j + 1] : 0);

        // Where the data does not divide evenly, the last blocks hold one byte more.
        int shortest = data.Length / count, shorter = count - data.Length % count;
        var blocks = new byte[count][];
        var checks = new byte[count][];
        for (int b = 0, from = 0; b < count; b++)
        {
            int length = shortest + (b < shorter ? 0 : 1);
            blocks[b] = data[from..(from + length)];
            from += length;
            var rest = new int[check];
            foreach (byte value in blocks[b])
            {
                int factor = value ^ rest[0];
                Array.Copy(rest, 1, rest, 0, check - 1);
                rest[check - 1] = 0;
                for (int j = 0; j < check; j++) rest[j] ^= Times(divisor[j], factor);
            }
            checks[b] = Array.ConvertAll(rest, v => (byte)v);
        }

        var all = new List<byte>(Room(version));
        for (int i = 0; i <= shortest; i++)
            foreach (var block in blocks)
                if (i < block.Length) all.Add(block[i]);
        for (int i = 0; i < check; i++)
            foreach (var block in checks) all.Add(block[i]);
        return all.ToArray();
    }

    /// <summary>What is the same in every code of a size, and the places kept for the format and the size.</summary>
    static void Patterns(int version, bool[,] dark, bool[,] fixedAt)
    {
        int n = dark.GetLength(0);
        void Set(int x, int y, bool on) { dark[y, x] = on; fixedAt[y, x] = true; }

        for (int i = 0; i < n; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }

        // The three large squares in the corners, each with its light border.
        foreach (var (cx, cy) in new[] { (3, 3), (n - 4, 3), (3, n - 4) })
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy, ring = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (x >= 0 && x < n && y >= 0 && y < n) Set(x, y, ring != 2 && ring != 4);
                }

        // The small squares, in a grid, save where the large ones are.
        if (version >= 2)
        {
            int count = version / 7 + 2;
            int step = version == 32 ? 26 : (version * 4 + count * 2 + 1) / (count * 2 - 2) * 2;
            var at = new int[count];
            at[0] = 6;
            for (int i = count - 1, p = n - 7; i >= 1; i--, p -= step) at[i] = p;
            for (int i = 0; i < count; i++)
                for (int j = 0; j < count; j++)
                {
                    if (i == 0 && j == 0 || i == 0 && j == count - 1 || i == count - 1 && j == 0) continue;
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            Set(at[i] + dx, at[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
                }
        }

        for (int i = 0; i < 9; i++)
        {
            if (i != 6) { Set(8, i, false); Set(i, 8, false); }
            if (i < 8) { Set(n - 1 - i, 8, false); Set(8, n - 1 - i, false); }
        }
        if (version >= 7)
            for (int i = 0; i < 18; i++) { Set(n - 11 + i % 3, i / 3, false); Set(i / 3, n - 11 + i % 3, false); }
    }

    /// <summary>The bytes are laid two columns at a time, from the right, up and then down, around what is fixed.</summary>
    static void Place(byte[] bytes, bool[,] dark, bool[,] fixedAt)
    {
        int n = dark.GetLength(0), at = 0;
        bool up = true;
        for (int right = n - 1; right >= 1; right -= 2, up = !up)
        {
            if (right == 6) right = 5;
            for (int i = 0; i < n; i++)
            {
                int y = up ? n - 1 - i : i;
                for (int x = right; x >= right - 1; x--)
                {
                    if (fixedAt[y, x] || at >= bytes.Length * 8) continue;
                    dark[y, x] = (bytes[at / 8] >> (7 - at % 8) & 1) != 0;
                    at++;
                }
            }
        }
    }

    /// <summary>Turns over the data squares that one of the eight patterns covers. Done twice, it is undone.</summary>
    static void Mask(int mask, bool[,] dark, bool[,] fixedAt)
    {
        int n = dark.GetLength(0);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool turn = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    7 => ((x + y) % 2 + x * y % 3) % 2 == 0,
                    _ => throw new ArgumentOutOfRangeException(nameof(mask)),
                };
                if (turn && !fixedAt[y, x]) dark[y, x] = !dark[y, x];
            }
    }

    /// <summary>How hard a pattern of squares is to read, by the four rules of the standard. Less is better.</summary>
    static int Penalty(bool[,] dark)
    {
        int n = dark.GetLength(0), score = 0, darks = 0;
        for (int turned = 0; turned < 2; turned++)
            for (int i = 0; i < n; i++)
            {
                int run = 0, last11 = 0;
                bool color = false;
                for (int j = 0; j < n; j++)
                {
                    bool on = turned == 0 ? dark[i, j] : dark[j, i];
                    // Five or more of one color in a line.
                    if (j > 0 && on == color) run++;
                    else (run, color) = (1, on);
                    if (run == 5) score += 3;
                    else if (run > 5) score++;
                    // What looks like one of the corner squares, with four light squares on one side.
                    last11 = (last11 << 1 | (on ? 1 : 0)) & 0x7FF;
                    if (j >= 10 && last11 is 0x5D0 or 0x05D) score += 40;
                }
            }
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                if (dark[y, x]) darks++;
                // Two by two of one color.
                if (x + 1 < n && y + 1 < n && dark[y, x] == dark[y, x + 1] && dark[y, x] == dark[y + 1, x] && dark[y, x] == dark[y + 1, x + 1]) score += 3;
            }
        // How far the share of dark squares is from half, in steps of 5 in 100.
        return score + Math.Abs(darks * 20 - n * n * 10) / (n * n) * 10;
    }

    /// <summary>The level and the pattern used, with check bits, written twice beside the corner squares.</summary>
    static void Format(int mask, bool[,] dark)
    {
        int n = dark.GetLength(0), rest = mask; // Level M is written as 00, above the three bits of the pattern.
        for (int i = 0; i < 10; i++) rest = (rest << 1) ^ ((rest >> 9) * 0x537);
        int bits = (mask << 10 | rest) ^ 0x5412;
        bool Bit(int i) => (bits >> i & 1) != 0;
        for (int i = 0; i < 6; i++) dark[i, 8] = Bit(i);
        dark[7, 8] = Bit(6);
        dark[8, 8] = Bit(7);
        dark[8, 7] = Bit(8);
        for (int i = 9; i < 15; i++) dark[8, 14 - i] = Bit(i);
        for (int i = 0; i < 8; i++) dark[8, n - 1 - i] = Bit(i);
        for (int i = 8; i < 15; i++) dark[n - 15 + i, 8] = Bit(i);
        dark[n - 8, 8] = true;
    }

    /// <summary>From size 7 up, the size is written in the code too, with check bits, in two places.</summary>
    static void Size(int version, bool[,] dark)
    {
        if (version < 7) return;
        int n = dark.GetLength(0), rest = version;
        for (int i = 0; i < 12; i++) rest = (rest << 1) ^ ((rest >> 11) * 0x1F25);
        int bits = version << 12 | rest;
        for (int i = 0; i < 18; i++)
        {
            bool on = (bits >> i & 1) != 0;
            dark[i / 3, n - 11 + i % 3] = on;
            dark[n - 11 + i % 3, i / 3] = on;
        }
    }
}
