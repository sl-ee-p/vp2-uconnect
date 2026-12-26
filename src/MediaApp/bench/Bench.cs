// Bench (docs/59 §12): how long images, texts and rectangles take on the unit. Only in the stick probe `vp2shot.py bench`
// (compiled with VP2_BENCH), never in the app. Runs inside one paint, so that drawing goes the same way as in the app. No factory
// media or audio call. After that it repaints without a pause, 8 s for each of three sizes, while src/Drive/Load.cs measures who works for 5 of
// them: if the threads together stay far below 100 %, a repaint is mostly waiting (docs/64 E5).
using System;
using System.Drawing;
using System.IO;
using System.Threading;
using Continental.GUI;
using Continental.GUI.Resources;

namespace Vp2Media
{
    internal static class Bench
    {
        private static bool done;

        public static void Run(GraphicsContext gfx, string dir)
        {
            if (done) return;
            done = true;
            string[] files = Directory.GetFiles(dir, "bench_*");
            Array.Sort(files);
            foreach (string f in files)
            {
                int t0 = Environment.TickCount;
                byte[] b = Read(f);
                int read = Since(t0);
                string line = "bench " + Path.GetFileName(f) + " bytes=" + b.Length.ToString() + " read=" + read.ToString();
                try
                {
                    t0 = Environment.TickCount;
                    Bitmap m = new Bitmap(new MemoryStream(b));
                    line += " bitmap=" + Since(t0).ToString();
                    line += Draws(gfx, new ImageResource(m), m.Width, m.Height);
                }
                catch (Exception ex) { line += " " + ex.GetType().Name; }
                try
                {
                    t0 = Environment.TickCount;
                    ImageResource r = ImageLoader.LoadImageFromStream(new MemoryStream(b, 0, b.Length, true, true));
                    line += " | loader=" + Since(t0).ToString();
                    line += Draws(gfx, r, r.Width, r.Height);
                }
                catch (Exception ex) { line += " " + ex.GetType().Name; }
                AppTrace.Write(line);
            }
            Color c = Color.FromArgb(unchecked((int)0xFF3B050F));
            Many("rect 400x240", 20, delegate { gfx.FillRectangle(c, 0, 0, 400, 240); });
            Many("rect 60x20", 50, delegate { gfx.FillRectangle(c, 0, 0, 60, 20); });
            Many("text 10 letters 20R", 50, delegate { gfx.DrawString("Domenico M", ContiFontTypes.Fonts.FONT_20R, Color.White, new RectangleF(10, 10, 200, 30)); });
            Many("text 10 letters 44R", 50, delegate { gfx.DrawString("Domenico M", ContiFontTypes.Fonts.FONT_44R, Color.White, new RectangleF(10, 10, 390, 66)); });
            Many("Enum.Parse font", 20, delegate { Enum.Parse(typeof(ContiFontTypes.Fonts), "FONT_44R", false); });
            Many("DateTime.Now", 200, delegate { DateTime d = DateTime.Now; });
            Many("GetTotalMemory", 20, delegate { GC.GetTotalMemory(false); });
        }

        private const int PhaseMs = 8000, LoadMs = 5000;
        private static readonly Rectangle[] sizes = { new Rectangle(14, 187, 64, 20), new Rectangle(14, 180, 372, 40), new Rectangle(0, 0, 400, 240) };
        private static int phase = -1, count, began;

        /// <summary>GUI thread, when a repaint is finished: the area of the next one; empty when all is measured.</summary>
        public static Rectangle Next(int tick)
        {
            if (!done) return new Rectangle(0, 0, 400, 240);          // on to the paint that runs Run
            if (phase >= sizes.Length) return Rectangle.Empty;
            count++;
            if (phase >= 0 && unchecked(tick - began) < PhaseMs) return sizes[phase];
            if (phase >= 0)
                AppTrace.Write("bench repaint " + sizes[phase].Width.ToString() + "x" + sizes[phase].Height.ToString() + ": " + count.ToString() + " in " + unchecked(tick - began).ToString() + " ms");
            if (++phase >= sizes.Length) return Rectangle.Empty;
            count = 0;
            began = tick;
            Thread t = new Thread(new ThreadStart(Load));
            t.IsBackground = true;
            t.Start();
            return sizes[phase];
        }

        private static void Load()
        {
            try { Vp2Load.Probe.Run(LoadMs, new Vp2Load.Say(AppTrace.Write)); }
            catch (Exception ex) { AppTrace.Write("bench load " + ex.GetType().Name + ": " + ex.Message); }
        }

        private delegate void Act();

        private static void Many(string what, int n, Act a)
        {
            int t0 = Environment.TickCount;
            a();
            int first = Since(t0);
            t0 = Environment.TickCount;
            for (int i = 0; i < n; i++) a();
            AppTrace.Write("bench " + what + " first=" + first.ToString() + " then " + n.ToString() + " in " + Since(t0).ToString() + " ms");
        }

        /// <summary>The first draw uploads; then whole and part of it from the cache, 20 times each.</summary>
        private static string Draws(GraphicsContext gfx, ImageResource r, int w, int h)
        {
            int t0 = Environment.TickCount;
            r.Draw(gfx, 0, 0);
            string s = " upload=" + Since(t0).ToString();
            t0 = Environment.TickCount;
            for (int i = 0; i < 20; i++) r.Draw(gfx, 0, 0);
            s += " whole20=" + Since(t0).ToString();
            t0 = Environment.TickCount;
            for (int i = 0; i < 20; i++) r.Draw(gfx, new Rectangle(10 + i, 10, 10, 10), new Rectangle(w / 2, h / 2, 10, 10));
            return s + " part20=" + Since(t0).ToString();
        }

        private static int Since(int t0) { return unchecked(Environment.TickCount - t0); }

        private static byte[] Read(string p)
        {
            using (FileStream s = new FileStream(p, FileMode.Open, FileAccess.Read))
            {
                byte[] b = new byte[(int)s.Length];
                int n = 0;
                while (n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k <= 0) break; n += k; }
                return b;
            }
        }
    }
}
