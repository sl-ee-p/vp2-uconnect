// The pop-ups for the DNA switch (docs/70): which picture stands when. The pictures are ready-made (media/dna), because the unit paints at most ten a second
// (docs/64) and has no needle, mountain or snow to draw. A picture is a whole screen, or some patches that lie on another picture: they cost little memory, and the
// unit has only room for 1.3 million pixels of an app (docs/70 §3). Everything follows the clock: a slow paint skips pictures, it never makes the pop-up longer. The whole screen, so that it can also stand
// over a factory screen one day. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum DnaMode { None, Natural, Dynamic, AllWeather }

    /// <summary>One film: its pictures in turn, then those from Loop on again until they have been shown Times times. Each picture has one or more parts, each an image.</summary>
    public sealed class DnaFilm
    {
        const int Fields = 3, Sides = 4;
        public readonly string Name;
        public readonly int Loop, Times;
        private readonly int[] f, places, first;

        /// <summary>pictures: ms, on, number of parts. parts: x, y, w, h of all parts, picture after picture.</summary>
        public DnaFilm(string name, int loop, int times, int[] pictures, int[] parts)
        {
            Name = name; Loop = loop; Times = times; f = pictures; places = parts;
            first = new int[Pictures + 1];
            for (int i = 0; i < Pictures; i++) first[i + 1] = first[i] + Parts(i);
        }

        public int Pictures { get { return f.Length / Fields; } }
        public int Ms(int i) { return f[i * Fields]; }
        /// <summary>The picture under the patches; -1: this is a whole one itself.</summary>
        public int On(int i) { return f[i * Fields + 1]; }
        public int Parts(int i) { return f[i * Fields + 2]; }
        public Area Place(int i, int part) { int k = (first[i] + part) * Sides; return new Area(places[k], places[k + 1], places[k + 2], places[k + 3]); }
        public string Image(int i, int part) { return "dna_" + Name + "_" + i.ToString("00") + (On(i) < 0 ? "" : ((char)('a' + part)).ToString()); }

        /// <summary>All images, in the order in which they are first shown.</summary>
        public List<string> Images()
        {
            List<string> l = new List<string>();
            for (int i = 0; i < Pictures; i++) for (int k = 0; k < Parts(i); k++) l.Add(Image(i, k));
            return l;
        }

        /// <summary>Picture i, moved down by so many pixels: what it lies on first.</summary>
        public void Add(List<DrawOp> ops, int i, int down)
        {
            if (On(i) >= 0) Add(ops, On(i), down);
            for (int k = 0; k < Parts(i); k++)
            {
                Area a = Place(i, k);
                if (a.Y + down < CofanoLayout.Height) ops.Add(Draw.Img(Image(i, k), a.X, a.Y + down, a.W, a.H));
            }
        }

        private int Sum(int from, int to)
        {
            int all = 0;
            for (int i = from; i < to; i++) all += Ms(i);
            return all;
        }

        public int Length { get { return Sum(0, Loop) + Times * Sum(Loop, Pictures); } }

        /// <summary>The picture that stands `t` ms after the start; after the end the last one.</summary>
        public int At(long t)
        {
            int from = 0;
            if (t >= Length) return Pictures - 1;
            int intro = Sum(0, Loop);
            if (t >= intro) { t = (t - intro) % Sum(Loop, Pictures); from = Loop; }
            for (int i = from; i < Pictures; i++) { if (t < Ms(i)) return i; t -= Ms(i); }
            return Pictures - 1;
        }
    }

    public sealed class DnaPopup
    {
        /// <summary>At the end the picture falls out of the screen, faster and faster, and the page behind it shows: so many pictures, one every LeaveStepMs.</summary>
        public const int LeaveStepMs = 100;
        static readonly int[] leave = { 22, 78, 158 };

        private DnaMode mode;            // the last one the car has said
        private DnaMode before;          // and the one before that
        private DnaMode shown;           // None: no pop-up
        private long since;

        /// <summary>What signal 130 says (docs/67 §1). 7, not available, and everything unknown: None.</summary>
        public static DnaMode Of(ulong raw) { return raw == 0 ? DnaMode.Natural : raw == 2 ? DnaMode.Dynamic : raw == 3 ? DnaMode.AllWeather : DnaMode.None; }

        public static DnaFilm Film(DnaMode m) { return DnaFilms.All[(int)m]; }

        /// <summary>From the turn of the switch until the screen is as before.</summary>
        public static int Length(DnaMode m) { return Film(m).Length + leave.Length * LeaveStepMs; }

        public DnaMode Shown { get { return shown; } }

        /// <summary>What the car says, as often as it is read. The first mode shows nothing: the app has started, nobody has turned the switch.
        /// Turned again while a pop-up stands: the new one at once.</summary>
        public void Feed(DnaMode now, long ms)
        {
            if (now == DnaMode.None || now == mode) return;
            if (mode != DnaMode.None) { shown = now; since = ms; before = mode; }
            mode = now;
        }

        /// <summary>A touch.</summary>
        public void Close() { shown = DnaMode.None; }

        /// <summary>Another screen has been in front: what was turned meanwhile, the factory has shown.</summary>
        public void Forget() { shown = mode = DnaMode.None; }

        /// <summary>The number of the picture, -1: no pop-up (any more).</summary>
        public int Picture(long ms)
        {
            if (shown == DnaMode.None) return -1;
            if (ms - since < Length(shown)) return Film(shown).At(ms - since);
            shown = DnaMode.None;
            return -1;
        }

        /// <summary>The pop-up fills the screen: the page behind it need not even be laid out.</summary>
        public bool Covers(long ms) { return Picture(ms) >= 0 && ms - since < Film(shown).Length; }

        /// <summary>What to paint now: the page itself, or the pop-up over it. page may be null while it Covers.</summary>
        public List<DrawOp> Over(List<DrawOp> page, long ms)
        {
            int i = Picture(ms);
            if (i < 0) return page;
            DnaFilm f = Film(shown);
            long over = ms - since - f.Length;
            int down = over < 0 ? 0 : leave[(int)(over / LeaveStepMs)];
            List<DrawOp> ops = down > 0 ? new List<DrawOp>(page) : new List<DrawOp>();
            f.Add(ops, i, down);
            return ops;
        }

        /// <summary>The images that the next turn of the switch needs, to be sent to the unit before, because sending one takes longer than its picture stands (docs/64). The unit
        /// has room for the films of Dynamic and All Weather together, or for the one of Natural: from Natural the switch goes to either of the two, and from them
        /// back to Natural (INFERRED; straight from one to the other its film plays with fewer pictures). In Natural the mode that was on last comes at the end: drawing the
        /// other one first keeps what is still there of it (the unit throws out what has not been drawn for the longest time).</summary>
        public List<string> Ahead()
        {
            if (mode != DnaMode.Natural) return mode == DnaMode.None ? new List<string>() : Film(DnaMode.Natural).Images();
            bool weatherLast = before == DnaMode.AllWeather;
            List<string> l = Film(weatherLast ? DnaMode.Dynamic : DnaMode.AllWeather).Images();
            l.AddRange(Film(weatherLast ? DnaMode.AllWeather : DnaMode.Dynamic).Images());
            return l;
        }
    }
}
