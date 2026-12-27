// DnaImages: the pictures of the DNA pop-ups (docs/70), read and decoded on their own thread while the page goes on. About 40 files, 3 MB; the first Get after that
// makes the framework's object for one, and the framework sends it to the unit when it is drawn. A film with a missing picture is not shown.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using Continental.GUI.Resources;
using Media.Core;

namespace Vp2DriveApp
{
    internal sealed class DnaImages
    {
        private readonly LogLine log;
        private readonly Dictionary<string, Bitmap> decoded = new Dictionary<string, Bitmap>();       // locked
        private readonly Dictionary<string, ImageResource> made = new Dictionary<string, ImageResource>();       // GUI thread
        private Thread thread;
        private volatile bool ready;

        public DnaImages(LogLine log) { this.log = log; }

        /// <summary>All files have been read.</summary>
        public bool Ready { get { return ready; } }

        /// <summary>The whole film has been read and can be shown.</summary>
        public bool Has(DnaMode m)
        {
            List<string> all = DnaPopup.Film(m).Images();
            lock (decoded) for (int i = 0; i < all.Count; i++) if (!decoded.ContainsKey(all[i])) return false;
            return true;
        }

        /// <summary>GUI thread. Starts reading, once.</summary>
        public void Load()
        {
            if (thread != null) return;
            thread = new Thread(new ThreadStart(Run));
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.BelowNormal;
            thread.Start();
        }

        /// <summary>Whatever goes wrong here: the app goes on without pop-ups.</summary>
        private void Run()
        {
            try { ReadAll(); }
            catch (Exception ex) { log("dna images: " + ex.GetType().Name); }
        }

        private void ReadAll()
        {
            int t0 = Environment.TickCount, n = 0;
            // Not an array of the modes: the unit's framework cannot fill an array of enums (ArgumentException in RuntimeHelpers.InitializeArray, 2026-12-27).
            for (DnaMode m = DnaMode.Natural; m <= DnaMode.AllWeather; m++)
                foreach (string stem in DnaPopup.Film(m).Images())
                {
                    try
                    {
                        Bitmap b = new Bitmap(Path.Combine(Path.Combine(Program.AppDir(), "ICONS"), stem + ".png"));
                        lock (decoded) decoded[stem] = b;
                        n++;
                    }
                    catch (Exception ex) { log("image " + stem + ": " + ex.GetType().Name + ": " + ex.Message); }
                }
            ready = true;
            log("dna images read: " + n.ToString() + " in " + unchecked(Environment.TickCount - t0).ToString() + " ms");
        }

        /// <summary>GUI thread. null: not read yet, or missing.</summary>
        public ImageResource Get(string stem)
        {
            ImageResource r;
            if (made.TryGetValue(stem, out r)) return r;
            Bitmap b;
            lock (decoded) if (!decoded.TryGetValue(stem, out b)) return null;
            r = new ImageResource(b);
            made[stem] = r;
            return r;
        }
    }
}
