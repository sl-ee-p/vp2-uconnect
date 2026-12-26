// Pictures: the app's images, decoded once per process (docs/59 §12). Every small file cost about 38 ms on the unit (open, decode, upload), so
// all but the backgrounds are parts of one sheet per theme: ICONS\cf_sheet_{n,d}.png, with their places in ICONS\cf_sheet.txt, both made by
// tools/build_media_app.py. LoadAhead decodes the theme of the hour on its own thread while the app registers itself, and cuts the sheet up:
// the unit ignores the source position when it draws part of a cached image (0.16.0 showed the badge on every button, 2026-12-25).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using Media.Core;

namespace Vp2Media
{
    internal static class Pictures
    {
        private static readonly object gate = new object();
        private static readonly Dictionary<string, Image> images = new Dictionary<string, Image>();
        private static readonly Dictionary<string, Rectangle> parts = new Dictionary<string, Rectangle>();
        private static string dir;

        public static void LoadAhead(string iconDir)
        {
            dir = iconDir;
            ReadParts(Path.Combine(dir, "cf_sheet.txt"));
            Ahead(SunClock.IsNight(DateTime.Now));
        }

        private static string ahead = "";      // the theme that was asked for last

        /// <summary>GUI thread. Decodes a theme on its own thread, once. Asked on every timer tick: at switch-on the unit's clock says 1 January, 0:00, so
        /// the theme of the start is often the wrong one.</summary>
        public static void Ahead(bool night)
        {
            string theme = night ? "_n" : "_d";
            if (theme == ahead) return;
            ahead = theme;
            Thread t = new Thread(new ThreadStart(Decode));
            t.IsBackground = true;
            t.Start();
        }

        private static void Decode()
        {
            string theme = ahead;
            Get("cf_background" + theme);
            string[] names;
            lock (gate) { names = new string[parts.Count]; parts.Keys.CopyTo(names, 0); }
            foreach (string n in names) if (n.EndsWith(theme)) Get(n);
        }

        /// <summary>One line per part: name x y w h; the same places in both themes.</summary>
        private static void ReadParts(string file)
        {
            try
            {
                using (StreamReader r = new StreamReader(file))
                    for (string l = r.ReadLine(); l != null; l = r.ReadLine())
                    {
                        string[] f = l.Split(' ');
                        if (f.Length != 5) continue;
                        Rectangle p = new Rectangle(int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4]));
                        parts["cf_" + f[0] + "_n"] = p;
                        parts["cf_" + f[0] + "_d"] = p;
                    }
            }
            catch (Exception ex) { AppTrace.Fail("sheet", ex); }
        }

        private static Image Cut(string name, Rectangle part)
        {
            Image sheet = Get(name[name.Length - 1] == 'n' ? "cf_sheet_n" : "cf_sheet_d");
            if (sheet == null) return null;
            Bitmap b = new Bitmap(part.Width, part.Height);
            using (Graphics g = Graphics.FromImage(b)) g.DrawImage(sheet, new Rectangle(0, 0, part.Width, part.Height), part, GraphicsUnit.Pixel);
            return b;
        }

        /// <summary>An image of the layout. null: missing or broken, logged once. Waits for one that is being decoded.</summary>
        public static Image Get(string stem)
        {
            lock (gate)
            {
                Image img;
                if (images.TryGetValue(stem, out img)) return img;
                Rectangle part;
                if (parts.TryGetValue(stem, out part)) { img = Cut(stem, part); images[stem] = img; return img; }
                int t0 = Environment.TickCount;
                string p = Path.Combine(dir, stem + ".png");
                try { img = File.Exists(p) ? new Bitmap(p) : null; }
                catch (Exception ex) { img = null; AppTrace.Write("icon " + stem + ": " + ex.GetType().Name); }
                AppTrace.Write(img == null ? "icon missing " + stem : "icon " + stem + " loaded in " + unchecked(Environment.TickCount - t0).ToString() + " ms");
                images[stem] = img;
                return img;
            }
        }
    }
}
