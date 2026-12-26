// Drafts of the driving data screen (docs/65 D5), values made up. Writes draw lists for navlink/mockup/render.js: only what the unit can
// draw (rectangles, images, text in the unit's own font widths). Usage: Sketch.exe OUTDIR (see build.sh). Not part of any app.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Media.Core;

public static class Sketch
{
    static readonly UnitFont font = new UnitFont();
    static readonly List<string> names = new List<string>();
    static StringBuilder b;
    static bool night;
    static uint main, second, quiet, accent, off, peak;

    static void Theme(bool n)
    {
        night = n;
        CofanoColors c = CofanoColors.For(n);
        main = c.Main; second = c.Second; quiet = c.Quiet;
        accent = n ? 0xFFFF4B55 : 0xFFC8102E; off = n ? 0xFF4A1A22 : 0xFFD3D3D9; peak = n ? 0xFFFFC857 : 0xFF8A5200;
    }

    static void Op(string s) { if (b[b.Length - 1] != '[') b.Append(",\n"); b.Append(s); }
    static string C(uint c) { return "\"#" + (c & 0xFFFFFF).ToString("x6") + "\""; }

    static void Rect(int x, int y, int w, int h, uint c)
    {
        if (w > 0 && h > 0) Op("{\"k\":\"rect\",\"x\":" + x + ",\"y\":" + y + ",\"w\":" + w + ",\"h\":" + h + ",\"c\":" + C(c) + "}");
    }

    static void Text(string t, int px, int x, int y, int w, string align, uint c)
    {
        Op("{\"k\":\"text\",\"x\":" + x + ",\"y\":" + y + ",\"w\":" + w + ",\"h\":" + px + ",\"c\":" + C(c) + ",\"font\":\"FONT_" + px + "R\",\"px\":" + px +
           ",\"t\":\"" + t + "\",\"a\":\"" + align + "\",\"tw\":" + font.Width(t, px) + "}");
    }

    static void Start(string bg)
    {
        b = new StringBuilder("[");
        Op("{\"k\":\"image\",\"x\":0,\"y\":0,\"w\":400,\"h\":240,\"src\":\"" + bg + (night ? "_n" : "_d") + "\"}");
        Text("02:35", 22, 304, 11, 80, "right", main);
    }

    static void End(string stem)
    {
        string name = stem + "_it_" + (night ? "night" : "day");
        names.Add(name);
        File.WriteAllText(Path.Combine(dir, name + ".json"), "{\"name\":\"" + name + "\",\"w\":400,\"h\":240,\"screen\":\"Drive\",\"ops\":" + b + "]}");
    }

    /// <summary>A row of blocks, lit up to `value`, with the peak's block in its own colour (both 0..1).</summary>
    static void Blocks(int x, int y, int n, int w, int gap, int h, double value, double top)
    {
        int lit = (int)Math.Round(value * n), p = (int)Math.Round(top * n) - 1;
        for (int i = 0; i < n; i++) Rect(x + i * (w + gap), y, w, h, i < lit ? accent : i == p ? peak : off);
    }

    static void Small(int cx, string label, string value, string unit)
    {
        Text(value, 34, cx - 60, 172, 120, "center", main);
        Text(label + " " + unit, 16, cx - 65, 210, 130, "center", quiet);
    }

    /// <summary>A: one value large on the bonnet, three small ones below.</summary>
    static void Bonnet(string stem, string label, string value, string unit, string top, double v, double p, bool turbo)
    {
        Start("bonnet");
        Text(label, 20, 120, 14, 160, "center", quiet);
        int vw = font.Width(value, 62), x = 200 - (vw + 6 + font.Width(unit, 20)) / 2;
        Text(value, 62, x, 44, vw, "left", main);
        Text(unit, 20, x + vw + 6, 80, 40, "left", quiet);
        Blocks(129, 120, 18, 6, 2, 14, v, p);
        Text("max " + top, 18, 120, 143, 160, "center", peak);
        if (turbo)
        {
            Small(68, "Velocità", "87", "km/h"); Small(200, "Acceler.", "0,21", "g"); Small(332, "Giri", "2850", "/min");
        }
        else { Small(110, "Velocità", "87", "km/h"); Small(290, "Giri", "2850", "/min"); }
        End(stem);
    }

    static void Row(int y, string label, string value, string unit, double v, double p)
    {
        Text(label, 18, 16, y + 1, 150, "left", second);
        Text(value, 34, 262, y + 3, 74, "right", main);
        Text(unit, 16, 342, y + 18, 50, "left", quiet);
        Blocks(16, y + 24, 20, 10, 2, 12, v, p);
    }

    /// <summary>B: four equal rows with bars.</summary>
    static void Rows()
    {
        Start("plain");
        Text("Guida", 20, 16, 12, 150, "left", quiet);
        Row(44, "Turbo", "0,8", "bar", 0.53, 0.8);
        Row(93, "Accelerazione", "0,21", "g", 0.42, 0.75);
        Row(142, "Velocità", "87", "km/h", 0.40, 0);
        Row(191, "Giri motore", "2850", "/min", 0.47, 0);
        End("b_righe");
    }

    static void Graph(int y, int h, string label, string value, string unit, string top, Func<double, double> f, uint c)
    {
        const int n = 60, w = 3, gap = 1, x0 = 16;
        for (int i = 0; i < n; i++)
        {
            int k = Math.Max(1, (int)(h * f(i / (double)n)));
            Rect(x0 + i * (w + gap), y + h - k, w, k, c);
        }
        Rect(x0, y + h, n * (w + gap) - gap, 1, quiet);
        Text(label, 16, 268, y, 116, "left", quiet);
        Text(value, 40, 268, y + 16, 76, "left", main);
        Text(unit, 18, 268 + font.Width(value, 40) + 6, y + 36, 40, "left", quiet);
        Text("max " + top, 16, 268, y + 58, 116, "left", peak);
    }

    /// <summary>C: the last seconds as a graph.</summary>
    static void Graphs()
    {
        Start("plain");
        Text("87 km/h", 22, 16, 11, 100, "left", main);
        Text("2850 giri", 22, 122, 11, 130, "left", second);
        Graph(48, 78, "Turbo", "0,8", "bar", "1,2", t => t < .25 ? .08 : t < .55 ? .08 + (t - .25) * 2.6 : t < .7 ? .86 - (t - .55) * 4.6 : .17 + (t - .7) * 1.4, accent);
        Graph(144, 78, "Accelerazione", "0,21", "g", "0,38", t => t < .28 ? .05 : t < .5 ? .05 + (t - .28) * 3.4 : t < .7 ? .8 - (t - .5) * 3.2 : .16 + (t - .7) * 1.0, second);
        End("c_grafico");
    }

    static string dir;

    public static int Main(string[] args)
    {
        dir = args[0];
        Directory.CreateDirectory(dir);
        foreach (bool n in new bool[] { true, false })
        {
            Theme(n);
            Bonnet("a_cofano", "Turbo", "0,8", "bar", "1,2", 0.53, 0.8, true);
            Rows();
            Graphs();
            Bonnet("a_senza_turbo", "Accelerazione", "0,21", "g", "0,38", 0.42, 0.75, false);
        }
        File.WriteAllText(Path.Combine(dir, "index.json"), "[\"" + string.Join("\",\"", names.ToArray()) + "\"]");
        return 0;
    }
}
