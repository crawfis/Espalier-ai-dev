namespace Espalier;

/// <summary>A person's link as a code to scan with a phone: what is drawn, and where.</summary>
static partial class SelfCheck
{
    static void QrCodes(string tmp, string espalier, Action<bool, string> Check)
    {
        // The squares of a code, each row as hexadecimal digits, from the left.
        static string Rows(bool[,] dark)
        {
            int n = dark.GetLength(0);
            return string.Join(" ", Enumerable.Range(0, n).Select(y => string.Concat(Enumerable.Range(0, (n + 3) / 4).Select(d =>
                Enumerable.Range(4 * d, 4).Aggregate(0, (v, x) => v * 2 + (x < n && dark[y, x] ? 1 : 0)).ToString("x")))));
        }

        // 88. The squares are those that another program gave for the same text: qrcode 8 for Python, at level M, choosing
        // the size and the pattern itself. The links are made up. The last is long enough to carry its size (7).
        const string first = "https://example.net/in/3f9c2a7b5d1e4f60", second = "https://exämple.net/in/é日本語",
            third = "https://a-computer.example.net/a/longer/way/to/the/page/than/most/have/in/3f9c2a7b5d1e4f603f9c2a7b5d1e4f600123456789";
        const string ofFirst =
            "fe48f3f8 820f4208 baa19ae8 baf5f2e8 bab21ae8 8297ea08 " +
            "feaaabf8 00d18000 be7d53e0 ed52bb88 c211cd80 75893d50 " +
            "7a79f060 78945788 2fcf23e0 3c858c90 967b4860 8988bfa8 " +
            "93f1e8a0 80a38810 a641efb8 00ee08f8 fe377ae0 82bc3888 " +
            "baf34fa0 bae4ad78 ba81bff0 82448bd0 fefff7a0";
        const string ofSecond =
            "fe69fbf8 82584a08 ba82a2e8 bae072e8 bae77ae8 82bf4a08 " +
            "feaaabf8 0094d800 be1a93e0 8dd93788 9ee86280 cd6a49d0 " +
            "7ab86860 85567a08 eec62d60 1cdd4c90 276a40e0 cda8bf28 " +
            "937042a0 b8ebfc10 96183fb8 00c608f8 fe465ae0 82c5d888 " +
            "ba8aefb0 bacd2978 bad01ff0 8228c9d0 fedf41a0";
        const string ofThird =
            "fe45904e4bf8 8226b1a41208 baf324dfd2e8 bab72ed21ae8 ba85df863ae8 " +
            "82aac8e04208 feaaaaaaabf8 00ba08dec800 be425fc103e0 901138dbc8b8 " +
            "aa1df0ec7f70 e06065ebbfa0 4b0772732208 1c7ac2538cc8 cbb0dfe5a250 " +
            "a11d838fabf0 8fe22cb72048 910912071ca8 1e172df5f2d0 6559515d91b0 " +
            "6fd4efa41fd8 c89d8892d8e8 aaa22af92ab0 e8d978b9a8f8 dff6af960fd8 " +
            "e91c7fdf8248 9301e331e8d0 44d59b8a96e0 2f1931962a90 517d6b4b1238 " +
            "07fdf134e140 41299cdef368 ba6318c304d0 bcf1765f8728 0b5b0531ec10 " +
            "7997b8dd9b78 9b9dafe44f98 009dc89698e8 fe721ae57aa0 8295b88ad8e0 " +
            "baf32fc43fd0 ba8be4c281d8 bae331a5fd30 826c480bdd60 fed941d11e10";
        Check(Rows(Qr.Modules(first)) == ofFirst && Rows(Qr.Modules(second)) == ofSecond && Rows(Qr.Modules(third)) == ofThird && Qr.Modules(third).GetLength(0) == 45,
            "a code made here is square for square the one another program makes of the same text: of a link, of one with letters beyond English ones, and of one long enough for a larger size");

        // 89. On the page. Under a person's link is a code of the whole link, once the address is written down. Before that
        // the link is not complete, and no code is drawn.
        string home = Path.Combine(tmp, "codes"), dir = Path.Combine(home, App.StateFolder);
        void W(string file, params string[] lines) => T.Write(Path.Combine(dir, file), lines);
        W("app.md", "APP: codes", "PACK: ../pack", "CODE: code");
        W("description.md", "A tool that draws a maze.");
        W("roles.md", "owner: Tester", "tech-lead: Maria");
        var a = new App(espalier, home);
        string key = People.Let(a, "Maria").Key;
        var runs = new PageRuns { Roles = false, Port = 8712, Door = 9712 };
        string View() => Ask.Respond(new App(espalier, home), "GET", "/people", "", "tok", runs).Content;
        int Codes(string page) => page.Split("<details class=\"qr\"").Length - 1;
        string without = View();
        People.SetAddresses(a, "https://example.net", "");
        string with = View();
        string drawn = Qr.Svg($"https://example.net/in/{key}", "The link for Maria, as a code to scan");
        Check(Codes(without) == 0 && without.Contains($"value=\"/in/{key}\"") && without.Contains("first fill in the address it is reached at from elsewhere")
              && Codes(with) == 1 && with.Contains("<details class=\"qr\" data-keep=\"code-Maria\"><summary>Show it as a code to scan with a phone</summary>\n" + drawn)
              && with.Contains("Whoever scans it is taken to be Maria") && !with.Contains("first fill in the address"),
            "the owner sees under a person's link a code of that whole link, drawn in the page itself, once the address it is reached at is written down; before that there is no code, and the page says what to fill in");

        // 90. The picture draws those squares and no others, black on white, with the white edge a phone needs.
        var squares = Qr.Modules(first);
        int size = squares.GetLength(0);
        string svg = Qr.Svg(first, "A <made-up> link");
        var seen = new bool[size, size];
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(svg, @"M(\d+) (\d+)h(\d+)v1h-\3z"))
            for (int x = 0; x < int.Parse(m.Groups[3].Value); x++) seen[int.Parse(m.Groups[2].Value) - 4, int.Parse(m.Groups[1].Value) - 4 + x] = true;
        Check(Rows(seen) == ofFirst && svg.Contains($"viewBox=\"0 0 {size + 8} {size + 8}\"") && svg.Contains($"<rect width=\"{size + 8}\" height=\"{size + 8}\" fill=\"#fff\"/>")
              && svg.Contains("<path fill=\"#000\"") && svg.Contains("role=\"img\" aria-label=\"A &lt;made-up&gt; link\""),
            "the picture of a code draws its squares and no others, black on white whatever the page's colors, with a white edge of four squares around them, and says what it is to who cannot see it");
    }
}
