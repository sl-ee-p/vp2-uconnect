// React: how long the unit takes to answer (Windows CE 6.0, .NET CF 3.5), docs/64 E2 and E4. Read-only except for the key or touch itself.
//   react:HH or react:X,Y   presses a bezel key (key code, docs/56 §3) or touches the screen, and looks at the HMI's surfaces until they are quiet
//   files                   reads the files of our own app, twice: the second time they come from memory
// The surfaces are read as for "shot" (src/FrameGrab), every 8th line of the four that carry the GUI.
using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Vp2React
{
    public delegate void Say(string s);
    public delegate void Act();

    /// <summary>When which lines changed. Arithmetic and text only: tested off the unit.</summary>
    public sealed class Timeline
    {
        public const int QuietMs = 1000, LeastMs = 1500, MostMs = 8000;
        const int Big = 8, Listed = 40;           // lines of one surface that count as "the screen changed", not a clock or a counter

        readonly int perSurface;
        int[] last;
        int samples, changes, firstAt = -1, lastAt = -1, bigAt = -1, longest, before;
        readonly StringBuilder list = new StringBuilder();

        public Timeline(int linesPerSurface) { perSurface = linesPerSurface; }

        /// <summary>ms: since the press; negative before it.</summary>
        public void Add(int ms, int[] lines, int tookMs)
        {
            int most = 0, all = 0;
            for (int s = 0; last != null && s < lines.Length; s += perSurface)
            {
                int n = 0;
                for (int i = s; i < s + perSurface; i++) if (lines[i] != last[i]) n++;
                all += n;
                if (n > most) most = n;
            }
            last = (int[])lines.Clone();
            if (ms < 0) { if (all > 0) before++; return; }
            samples++;
            if (tookMs > longest) longest = tookMs;
            if (all == 0) return;
            if (firstAt < 0) firstAt = ms;
            lastAt = ms;
            if (most >= Big) bigAt = ms;
            if (++changes <= Listed) list.Append(' ').Append(ms).Append(':').Append(most);
        }

        public bool Done(int ms) { return ms >= MostMs || (ms >= LeastMs && firstAt >= 0 && ms - lastAt >= QuietMs); }

        static string Ms(int v) { return v < 0 ? "none" : v.ToString() + " ms"; }

        public void Write(string what, int ms, Say say)
        {
            say("react " + what + ": first change " + Ms(firstAt) + ", screen " + Ms(bigAt) + ", last change " + Ms(lastAt) + "; " + changes.ToString() + " changes, "
                + samples.ToString() + " looks, every " + (samples == 0 ? 0 : ms / samples).ToString() + " ms, longest " + longest.ToString() + " ms; before the press " + before.ToString() + " changes in 500 ms");
            if (changes > 0) say("react " + what + ": ms:lines" + list.ToString() + (changes > Listed ? " ..." : ""));
        }

        /// <summary>FNV-1a over the pixels of a line.</summary>
        public static int Hash(int[] words)
        {
            int h = unchecked((int)2166136261);
            for (int i = 0; i < words.Length; i++) h = unchecked((h ^ words[i]) * 16777619);
            return h;
        }
    }

    public static class Screen
    {
        const int Stride = 800, Rows = 240, Step = 8, PressMs = 120;
        static readonly int[] Gui = { 0, 1, 2, 4 };

        static int[] Look(IntPtr hmi, uint[] surfaces, byte[] row, int[] words)
        {
            int[] h = new int[Gui.Length * (Rows / Step)];
            int n = 0;
            foreach (int k in Gui)
                for (int y = 0; y < Rows; y += Step)
                {
                    if (!Vp2Fb.Fb.TryRead(hmi, surfaces[k] + (uint)(y * Stride), row, Stride)) throw new IOException("surface " + k.ToString() + " not readable");
                    Buffer.BlockCopy(row, 0, words, 0, Stride);
                    h[n++] = Timeline.Hash(words);
                }
            return h;
        }

        public static void Run(string what, IntPtr hmi, uint[] surfaces, Act press, Act release, Say say)
        {
            byte[] row = new byte[Stride];
            int[] words = new int[Stride / 4];
            Timeline t = new Timeline(Rows / Step);
            int t0 = Environment.TickCount;
            while (unchecked(Environment.TickCount - t0) < 500) { t.Add(-1, Look(hmi, surfaces, row, words), 0); Thread.Sleep(5); }
            press();
            t0 = Environment.TickCount;
            bool down = true;
            int ms = 0;
            try
            {
                while (!t.Done(ms))
                {
                    int began = Environment.TickCount;
                    int[] now = Look(hmi, surfaces, row, words);
                    ms = unchecked(Environment.TickCount - t0);
                    t.Add(ms, now, unchecked(Environment.TickCount - began));
                    if (down && ms >= PressMs) { down = false; release(); }
                    Thread.Sleep(5);
                }
            }
            finally { if (down) release(); }           // never leave a key held
            t.Write(what, ms, say);
        }
    }

    public static class Files
    {
        public static void Run(string folder, Say say)
        {
            string[] names = { "VP2Media.exe", @"ICONS\cf_background_d.png", @"ICONS\cf_background_n.png", @"ICONS\cf_sheet_d.png", @"ICONS\cf_sheet_n.png" };
            byte[] buffer = new byte[32768];
            foreach (string n in names)
            {
                string p = Path.Combine(folder, n), line = "files " + n + ":";
                try
                {
                    for (int turn = 0; turn < 2; turn++)
                    {
                        int t0 = Environment.TickCount, opened, bytes = 0;
                        using (FileStream s = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read))
                        {
                            opened = unchecked(Environment.TickCount - t0);
                            for (int k = s.Read(buffer, 0, buffer.Length); k > 0; k = s.Read(buffer, 0, buffer.Length)) bytes += k;
                        }
                        line += (turn == 0 ? " " + bytes.ToString() + " bytes, first " : ", again ") + unchecked(Environment.TickCount - t0).ToString() + " ms (open " + opened.ToString() + ")";
                    }
                }
                catch (IOException ex) { line += " " + ex.GetType().Name; }
                say(line);
            }
        }
    }
}
