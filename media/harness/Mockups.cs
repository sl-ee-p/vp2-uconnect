// Writes the Media screen draw lists (MediaDisplay + MediaLayout) for every sample reading, both languages, as JSON in
// the format navlink/mockup/render.js rasterises. Usage: Media.Harness.exe OUTDIR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;

namespace Media.Harness
{
    public static class Mockups
    {
        public static int Main(string[] args)
        {
            if (args.Length < 1) { Console.Error.WriteLine("usage: Media.Harness.exe OUTDIR"); return 2; }
            string outDir = args[0];
            Directory.CreateDirectory(outDir);
            ApproxMeasurer meas = new ApproxMeasurer();
            StringBuilder index = new StringBuilder("[");
            int n = 0;
            Dictionary<string, int> used = new Dictionary<string, int>();
            foreach (Lang L in new Lang[] { Lang.It, Lang.En })
                foreach (MediaReading r in MediaTests.Readings())
                    foreach (bool ctl in new bool[] { false, true })
                    {
                        MediaModel m = MediaDisplay.Build(r, MediaTests.Context(L, ctl));
                        if (ctl && !m.ControlsShown) continue;
                        string name = m.Kind.ToString().ToLowerInvariant() + "_" + L.ToString().ToLowerInvariant() + (ctl ? "_ctl" : "");
                        int k;
                        used.TryGetValue(name, out k);
                        used[name] = k + 1;
                        if (k > 0) name += "_" + (k + 1).ToString();
                        File.WriteAllText(Path.Combine(outDir, name + ".json"), Json(name, m.Kind.ToString(), MediaLayout.Render(m, meas)));
                        index.Append(n++ == 0 ? "" : ",").Append('"').Append(name).Append('"');
                    }
            // Radio screens (docs/60)
            foreach (Lang L in new Lang[] { Lang.It, Lang.En })
                foreach (RadioReading r in RadioTests.Readings())
                {
                    MediaContext c = RadioTests.Ctx(L);
                    RadioModel m = RadioDisplay.Build(r, c);
                    string name = "radio_" + m.Kind.ToString().ToLowerInvariant() + "_" + L.ToString().ToLowerInvariant();
                    int k;
                    used.TryGetValue(name, out k);
                    used[name] = k + 1;
                    if (k > 0) name += "_" + (k + 1).ToString();
                    File.WriteAllText(Path.Combine(outDir, name + ".json"), Json(name, m.Kind.ToString(), RadioLayout.Render(m, meas)));
                    index.Append(n++ == 0 ? "" : ",").Append('"').Append(name).Append('"');
                }
            index.Append(']');
            File.WriteAllText(Path.Combine(outDir, "index.json"), index.ToString());
            Console.WriteLine("wrote " + n + " draw lists to " + outDir);
            return 0;
        }

        static string Json(string name, string screen, List<DrawOp> ops)
        {
            StringBuilder b = new StringBuilder();
            b.Append("{\"name\":").Append(Q(name)).Append(",\"w\":400,\"h\":240,\"screen\":").Append(Q(screen));
            b.Append(",\"ops\":[");
            for (int i = 0; i < ops.Count; i++)
            {
                DrawOp o = ops[i];
                if (i > 0) b.Append(",\n");
                b.Append("{\"k\":").Append(Q(o.Kind.ToString().ToLowerInvariant()));
                b.Append(",\"x\":").Append(o.X).Append(",\"y\":").Append(o.Y).Append(",\"w\":").Append(o.W).Append(",\"h\":").Append(o.H);
                if (o.Kind != DrawKind.Image) b.Append(",\"c\":\"#").Append((o.Color & 0xFFFFFF).ToString("x6")).Append('"');
                if (o.Kind == DrawKind.Image) b.Append(",\"src\":").Append(Q(o.Image));
                if (o.Kind == DrawKind.Text)
                    b.Append(",\"font\":").Append(Q(o.Font)).Append(",\"px\":").Append(o.FontPx)
                     .Append(",\"t\":").Append(Q(o.Text)).Append(",\"a\":").Append(Q(o.Align.ToString().ToLowerInvariant()));
                b.Append('}');
            }
            b.Append("]}");
            return b.ToString();
        }

        static string Q(string s)
        {
            StringBuilder b = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
    }
}
