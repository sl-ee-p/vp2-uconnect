// The pop-ups for the DNA switch (docs/70): which picture stands when. The pictures are ready-made (media/dna), because the unit paints at most ten a second
// (docs/64) and has no needle, road or snow to draw; only the flakes that go on falling are drawn here. Everything follows the clock: a slow paint skips
// pictures, it never makes the pop-up longer. The whole screen, so that it can also stand over a factory screen one day. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum DnaMode { None, Natural, Dynamic, AllWeather }

    public sealed class DnaPopup
    {
        /// <summary>The falling flakes move on this often.</summary>
        public const int FlakeMs = 100;
        const int Flakes = 14;

        static readonly string[] names = { "", "natural", "dynamic", "weather" };
        /// <summary>How long each picture stands, ms; the last one is the finished picture. The same as in media/dna/frames.json (tested).</summary>
        static readonly int[][] stands = {
            new int[0],
            new int[] { 130, 130, 130, 130, 130, 130, 130, 130, 130, 1450 },
            new int[] { 100, 100, 100, 100, 100, 100, 150, 150, 120, 120, 1300 },
            new int[] { 220, 100, 100, 100, 100, 100, 100, 120, 110, 1450 } };

        private DnaMode mode;            // the last one the car has said
        private DnaMode shown;           // None: no pop-up
        private long since;

        /// <summary>What signal 130 says (docs/67 §1). 7, not available, and everything unknown: None.</summary>
        public static DnaMode Of(ulong raw) { return raw == 0 ? DnaMode.Natural : raw == 2 ? DnaMode.Dynamic : raw == 3 ? DnaMode.AllWeather : DnaMode.None; }

        public static string Name(DnaMode m) { return names[(int)m]; }
        public static int[] Stands(DnaMode m) { return (int[])stands[(int)m].Clone(); }

        public static int Length(DnaMode m)
        {
            int all = 0;
            foreach (int ms in stands[(int)m]) all += ms;
            return all;
        }

        /// <summary>What the car says, as often as it is read. The first mode shows nothing: the app has started, nobody has turned the switch.
        /// Turned again while a pop-up stands: the new one at once.</summary>
        public void Feed(DnaMode now, long ms)
        {
            if (now == DnaMode.None || now == mode) return;
            if (mode != DnaMode.None) { shown = now; since = ms; }
            mode = now;
        }

        /// <summary>A touch, or the app has lost the screen.</summary>
        public void Close() { shown = DnaMode.None; }

        /// <summary>The number of the picture, -1: no pop-up (any more).</summary>
        public int Picture(long ms)
        {
            if (shown == DnaMode.None) return -1;
            long t = ms - since;
            int[] s = stands[(int)shown];
            for (int i = 0; i < s.Length; i++) { if (t < s[i]) return i; t -= s[i]; }
            shown = DnaMode.None;
            return -1;
        }

        /// <summary>What to paint now, the whole screen; null: no pop-up.</summary>
        public List<DrawOp> Render(long ms)
        {
            int i = Picture(ms);
            if (i < 0) return null;
            List<DrawOp> ops = new List<DrawOp>();
            ops.Add(Draw.Img(Image(shown, i), 0, 0, CofanoLayout.Width, CofanoLayout.Height));
            int last = stands[(int)shown].Length - 1;
            if (shown == DnaMode.AllWeather && i == last) Snow(ops, (int)((ms - since - Length(shown) + stands[(int)shown][last]) / FlakeMs));
            return ops;
        }

        public static string Image(DnaMode m, int picture) { return "dna_" + names[(int)m] + "_" + picture.ToString("00"); }

        /// <summary>The images that the next turn of the switch can need: those of the two modes that are not on. To be sent to the unit in quiet moments,
        /// because sending one takes longer than its picture stands (docs/64).</summary>
        public List<string> Ahead()
        {
            List<string> l = new List<string>();
            for (int m = 1; m < names.Length; m++)
                for (int i = 0; m != (int)mode && i < stands[m].Length; i++) l.Add(Image((DnaMode)m, i));
            return l;
        }

        /// <summary>Flakes in front of the road, between the wiper's edge and the bonnet: near ones are larger and faster.</summary>
        static void Snow(List<DrawOp> ops, int step)
        {
            const int top = 34, high = 154;
            for (int i = 0; i < Flakes; i++)
            {
                int size = 2 + i % 3 / 2, fall = 5 + 3 * (i % 3);
                int y = top + (i * 67 + step * fall) % high, x = 24 + (i * 131 + step * (i % 2 == 0 ? 2 : -1) + 3520) % 352;
                ops.Add(Draw.Rect(x, y, size, size, i % 3 == 0 ? 0xFFB7CAD6 : 0xFFEDF5FA));
            }
        }
    }
}
