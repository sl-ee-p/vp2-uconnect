// Writes the Media screen draw lists (MediaDisplay + CofanoLayout) for every sample reading, both languages, as JSON in
// the format navlink/mockup/render.js rasterises. Usage: Media.Harness.exe OUTDIR [flat|plain]
// or:   Media.Harness.exe --budget   the image table of docs/59 §8;  --paint: what painting costs, §12
// flat: MediaLayout.Flat (no background images); plain: MediaLayout.Ambient off (the neutral colour set only)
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
            if (args.Length == 1 && args[0] == "--budget") { BudgetTests.Print(); return 0; }
            if (args.Length == 1 && args[0] == "--paint") { PaintTests.Print(); return 0; }
            if (args.Length < 1) { Console.Error.WriteLine("usage: Media.Harness.exe OUTDIR [flat|plain]"); return 2; }
            string outDir = args[0];
            if (args.Length > 1) { MediaLayout.Flat = args[1] == "flat"; MediaLayout.Ambient = args[1] != "plain"; }
            Directory.CreateDirectory(outDir);
            UnitFont meas = new UnitFont();
            // Names end in _LANG_THEME: render.js puts them on that review sheet.
            foreach (Lang L in new Lang[] { Lang.It, Lang.En })
                foreach (bool night in new bool[] { true, false })
                {
                    foreach (MediaReading r in MediaTests.Readings())
                        foreach (bool ctl in new bool[] { false, true })
                        {
                            MediaContext c = MediaTests.Context(L, ctl);
                            c.Night = night;
                            MediaModel m = MediaDisplay.Build(r, c);
                            if (ctl && !m.ControlsShown) continue;
                            Write(outDir, m.Kind.ToString().ToLowerInvariant() + (ctl ? "_ctl" : ""), L, night, m.Kind.ToString(), CofanoLayout.Render(m, meas));
                        }
                    // Opening the app: the song of last time, until something plays (LastSong)
                    MediaContext oc = MediaTests.Context(L, true);
                    oc.Night = night;
                    foreach (MediaModel m in LastSongTests.Openings(oc)) Write(outDir, "opening", L, night, m.Kind.ToString(), CofanoLayout.Render(m, meas));
                    // A track change in the same album, frame by frame (MotionTests.Skip)
                    MediaContext mc = MediaTests.Context(L, true);
                    mc.Night = night;
                    foreach (MediaModel m in MotionTests.Skip(mc)) Write(outDir, "change", L, night, m.Kind.ToString(), CofanoLayout.Render(m, meas));
                    // Radio screens (docs/60)
                    foreach (RadioReading r in RadioTests.Readings())
                        foreach (bool ctl in new bool[] { false, true })
                        {
                            MediaContext c = RadioTests.Ctx(L);
                            c.Night = night;
                            c.ControlsEnabled = ctl;
                            RadioModel m = RadioDisplay.Build(r, c);
                            if (ctl && !m.HasControls) continue;
                            Write(outDir, "radio_" + m.Kind.ToString().ToLowerInvariant() + (ctl ? "_ctl" : ""), L, night, m.Kind.ToString(), RadioLayout.Render(m, meas));
                        }
                    MediaContext rc = RadioTests.Ctx(L);
                    rc.Night = night;
                    foreach (RadioModel m in MotionTests.Roll(rc)) Write(outDir, "radio_text", L, night, m.Kind.ToString(), RadioLayout.Render(m, meas));
                }
            File.WriteAllText(Path.Combine(outDir, "index.json"), "[\"" + string.Join("\",\"", names.ToArray()) + "\"]");
            Console.WriteLine("wrote " + names.Count + " draw lists to " + outDir);
            return 0;
        }

        static readonly List<string> names = new List<string>();

        /// <summary>One draw list; a repeated screen gets a number: track_2_it_night.</summary>
        static void Write(string outDir, string stem, Lang L, bool night, string screen, List<DrawOp> ops)
        {
            string suffix = "_" + L.ToString().ToLowerInvariant() + (night ? "_night" : "_day");
            string name = stem + suffix;
            for (int k = 2; names.Contains(name); k++) name = stem + "_" + k + suffix;
            names.Add(name);
            File.WriteAllText(Path.Combine(outDir, name + ".json"), Json(name, screen, ops));
        }

        static readonly UnitFont unitFont = new UnitFont();   // tw: the width on the unit; render.js draws the stand-in font that wide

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
                     .Append(",\"t\":").Append(Q(o.Text)).Append(",\"a\":").Append(Q(o.Align.ToString().ToLowerInvariant()))
                     .Append(",\"tw\":").Append(unitFont.Width(o.Text, o.FontPx));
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
