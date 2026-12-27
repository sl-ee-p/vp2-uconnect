// FilmImages: the pictures of the pop-ups (docs/70), read and decoded on their own thread while the page goes on. The DNA films, about 50 files, stay; an event's film is read when it may be needed
// soon and dropped afterwards, because the unit has only some 35 MB free. The first Get makes the framework's object for a picture, and the framework sends it to the unit when it is drawn.
// A film with a missing picture is not shown.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using Continental.GUI.Resources;
using Media.Core;

namespace Vp2Common
{
    internal sealed class FilmImages
    {
        private const int Kinds = (int)PopupKind.Turbo + 1;

        private readonly string dir;
        private readonly LogLine log;
        private readonly object gate = new object();
        // Locked: what is to be there, what has been read (with or without success), the pictures. Not by an array of the kinds: the unit's framework cannot fill an array of enums
        // (ArgumentException in RuntimeHelpers.InitializeArray, 2026-12-27).
        private readonly bool[] asked = new bool[Kinds], read = new bool[Kinds];
        private readonly Dictionary<string, Bitmap> decoded = new Dictionary<string, Bitmap>();
        private bool running;
        private readonly Dictionary<string, ImageResource> made = new Dictionary<string, ImageResource>();       // GUI thread

        /// <summary>dir: the folder with the pictures.</summary>
        public FilmImages(string dir, LogLine log) { this.dir = dir; this.log = log; }

        /// <summary>All its files have been read.</summary>
        public bool Read(PopupKind k) { lock (gate) return read[(int)k]; }

        /// <summary>The whole film has been read and can be shown.</summary>
        public bool Has(PopupKind k)
        {
            List<string> all = DnaPopup.Film(k).Images();
            lock (gate) for (int i = 0; i < all.Count; i++) if (!decoded.ContainsKey(all[i])) return false;
            return true;
        }

        /// <summary>GUI thread. Starts reading, once.</summary>
        public void Load(PopupKind k)
        {
            lock (gate)
            {
                if (asked[(int)k]) return;
                asked[(int)k] = true;
                if (running) return;
                running = true;
            }
            Thread t = new Thread(new ThreadStart(Run));
            t.IsBackground = true;
            t.Priority = ThreadPriority.BelowNormal;
            t.Start();
        }

        /// <summary>GUI thread. The film is not needed any more; its memory is free again. Returns the pictures that were there.</summary>
        public List<string> Drop(PopupKind k)
        {
            List<string> gone = new List<string>();
            lock (gate)
            {
                if (!asked[(int)k]) return gone;
                asked[(int)k] = read[(int)k] = false;
                foreach (string stem in DnaPopup.Film(k).Images())
                {
                    Bitmap b;
                    if (!decoded.TryGetValue(stem, out b)) continue;
                    decoded.Remove(stem);
                    made.Remove(stem);
                    b.Dispose();
                    gone.Add(stem);
                }
            }
            return gone;
        }

        /// <summary>Whatever goes wrong here: the app goes on without pop-ups.</summary>
        private void Run()
        {
            try
            {
                for (PopupKind k = Next(); k != PopupKind.None; k = Next()) ReadAll(k);
            }
            catch (Exception ex)
            {
                log("film images: " + ex.GetType().Name);
                lock (gate) running = false;
            }
        }

        private PopupKind Next()
        {
            lock (gate)
            {
                for (int k = 1; k < Kinds; k++) if (asked[k] && !read[k]) return (PopupKind)k;
                running = false;
                return PopupKind.None;
            }
        }

        private void ReadAll(PopupKind k)
        {
            int t0 = Environment.TickCount, n = 0;
            foreach (string stem in DnaPopup.Film(k).Images())
            {
                try
                {
                    Bitmap b = new Bitmap(Path.Combine(dir, stem + ".png"));
                    lock (gate)
                    {
                        if (!asked[(int)k]) { b.Dispose(); return; }          // dropped meanwhile
                        decoded[stem] = b;
                    }
                    n++;
                }
                catch (Exception ex) { log("image " + stem + ": " + ex.GetType().Name + ": " + ex.Message); }
            }
            lock (gate) read[(int)k] = asked[(int)k];
            log("film " + DnaPopup.Film(k).Name + ": " + n.ToString() + " pictures read in " + unchecked(Environment.TickCount - t0).ToString() + " ms");
        }

        /// <summary>GUI thread. null: not read yet, or missing.</summary>
        public ImageResource Get(string stem)
        {
            ImageResource r;
            if (made.TryGetValue(stem, out r)) return r;
            Bitmap b;
            lock (gate) if (!decoded.TryGetValue(stem, out b)) return null;
            r = new ImageResource(b);
            made[stem] = r;
            return r;
        }
    }
}
