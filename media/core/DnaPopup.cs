// The pop-ups (docs/70), for the DNA switch and for two events of the engine: which picture stands when. The pictures are ready-made (media/dna), because the unit paints at most ten a second
// (docs/64) and has no needle, mountain or snow to draw. A picture is a whole screen, or some patches that lie on another picture: they cost little memory, and the
// unit has only room for 1.3 million pixels of an app (docs/70 §3). Everything follows the clock: a slow paint skips pictures, it never makes the pop-up longer. The whole screen, so that it can also stand
// over a factory screen one day. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum DnaMode { None, Natural, Dynamic, AllWeather }

    /// <summary>The first four as in DnaMode.</summary>
    public enum PopupKind { None, Natural, Dynamic, AllWeather, Warm, Turbo }

    /// <summary>One film: its pictures in turn, then those from Loop on again until they have been shown Times times. Each picture has one or more parts, each an image.</summary>
    public sealed class DnaFilm
    {
        const int Fields = 3, Sides = 4;
        /// <summary>What its files begin with, and that without the kind of film before it: dna_natural, natural.</summary>
        public readonly string Stem, Name;
        public readonly int Loop, Times;
        private readonly int[] f, places, first;

        /// <summary>stem: as Stem. pictures: ms, on, number of parts. parts: x, y, w, h of all parts, picture after picture.</summary>
        public DnaFilm(string stem, int loop, int times, int[] pictures, int[] parts)
        {
            Stem = stem; Name = stem.Substring(stem.IndexOf('_') + 1); Loop = loop; Times = times; f = pictures; places = parts;
            first = new int[Pictures + 1];
            for (int i = 0; i < Pictures; i++) first[i + 1] = first[i] + Parts(i);
        }

        public int Pictures { get { return f.Length / Fields; } }
        public int Ms(int i) { return f[i * Fields]; }
        /// <summary>The picture under the patches; -1: this is a whole one itself.</summary>
        public int On(int i) { return f[i * Fields + 1]; }
        public int Parts(int i) { return f[i * Fields + 2]; }
        public Area Place(int i, int part) { int k = (first[i] + part) * Sides; return new Area(places[k], places[k + 1], places[k + 2], places[k + 3]); }
        public string Image(int i, int part) { return Stem + "_" + i.ToString("00") + (On(i) < 0 ? "" : ((char)('a' + part)).ToString()); }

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
        /// <summary>The turbo's pictures: so many steps of its glow, each with so many positions of its wheel. The last step stands for DoneMs once it has cooled down.</summary>
        public const int Glows = 6, Turns = 3, TurnMs = 100, DoneMs = 4000;
        /// <summary>From this picture on the black glass is there on which the words stand.</summary>
        const int WarmWords = 10;

        private readonly Lang lang;
        private DnaMode mode;            // the last one the car has said
        private DnaMode before;          // and the one before that
        private PopupKind shown;         // None: no pop-up
        private PopupKind wanted;        // an event's: comes when its pictures are on the unit
        private long since, end;         // end: when the picture begins to fall
        private int left, total;         // turbo: seconds
        private bool dismissed;          // turbo: a touch has closed it, not again at this stop

        public DnaPopup() : this(Lang.It) { }
        public DnaPopup(Lang lang) { this.lang = lang; }

        /// <summary>What signal 130 says (docs/67 §1). 7, not available, and everything unknown: None.</summary>
        public static DnaMode Of(ulong raw) { return raw == 0 ? DnaMode.Natural : raw == 2 ? DnaMode.Dynamic : raw == 3 ? DnaMode.AllWeather : DnaMode.None; }

        public static string Name(DnaMode m) { return m == DnaMode.AllWeather ? "All Weather" : m == DnaMode.None ? "" : m.ToString(); }

        public static DnaFilm Film(DnaMode m) { return Film((PopupKind)(int)m); }
        public static DnaFilm Film(PopupKind k) { return DnaFilms.All[(int)k]; }

        /// <summary>From its beginning until the screen is as before; not for Turbo, which stands as long as it takes.</summary>
        public static int Length(PopupKind k) { return Film(k).Length + leave.Length * LeaveStepMs; }

        public PopupKind Shown { get { return shown; } }
        public PopupKind Wanted { get { return wanted; } }

        /// <summary>What the car says, as often as it is read. The first mode shows nothing: the app has started, nobody has turned the switch.
        /// Turned again while a pop-up stands: the new one at once.</summary>
        public void Feed(DnaMode now, long ms)
        {
            if (now == DnaMode.None || now == mode) return;
            if (mode != DnaMode.None) { Show((PopupKind)(int)now, ms); before = mode; }
            mode = now;
        }

        private void Show(PopupKind k, long ms) { shown = k; since = ms; end = k == PopupKind.Turbo ? long.MaxValue : ms + Film(k).Length; }

        /// <summary>The engine has just become warm.</summary>
        public void Warm() { if (wanted == PopupKind.None) wanted = PopupKind.Warm; }

        /// <summary>How long the turbo still has to cool down before the engine is switched off: seconds; 0: it has, while the car stood here; below 0: nothing to say.</summary>
        public void Cool(int seconds, long ms)
        {
            if (seconds > 0)
            {
                left = seconds;
                if (shown == PopupKind.Turbo || dismissed) return;
                wanted = PopupKind.Turbo;
                total = seconds;
                return;
            }
            if (wanted == PopupKind.Turbo) wanted = PopupKind.None;
            if (seconds < 0) dismissed = false;
            if (shown == PopupKind.Turbo && end == long.MaxValue) { left = 0; end = seconds == 0 ? ms + DoneMs : ms; }
            else if (shown == PopupKind.Turbo && seconds < 0) end = Math.Min(end, ms);          // it drives off while the last picture stands
        }

        /// <summary>The pictures of the wanted one are on the unit.</summary>
        public void Begin(long ms)
        {
            if (wanted == PopupKind.None || shown != PopupKind.None) return;
            Show(wanted, ms);
            wanted = PopupKind.None;
        }

        /// <summary>The wanted one has no pictures.</summary>
        public void GiveUp() { if (wanted == PopupKind.Turbo) dismissed = true; wanted = PopupKind.None; }

        /// <summary>A touch.</summary>
        public void Close()
        {
            if (shown == PopupKind.Turbo) dismissed = true;
            shown = PopupKind.None;
        }

        /// <summary>Another screen has been in front: what was turned meanwhile, the factory has shown.</summary>
        public void Forget()
        {
            shown = wanted = PopupKind.None;
            mode = DnaMode.None;
            dismissed = false;
        }

        /// <summary>The number of the picture, -1: no pop-up (any more).</summary>
        public int Picture(long ms)
        {
            if (shown == PopupKind.None) return -1;
            if (ms < end || ms - end < leave.Length * LeaveStepMs)
                return shown != PopupKind.Turbo ? Film(shown).At(ms - since) : Glow * Turns + (int)((ms - since) / (left > 0 ? TurnMs : 3 * TurnMs) % Turns);
            shown = PopupKind.None;
            return -1;
        }

        private int Glow { get { return left <= 0 ? Glows - 1 : Math.Max(0, Math.Min(Glows - 2, (total - left) * (Glows - 1) / Math.Max(1, total))); } }

        /// <summary>The pop-up fills the screen: the page behind it need not even be laid out.</summary>
        public bool Covers(long ms) { return Picture(ms) >= 0 && ms < end; }

        /// <summary>What to paint now: the page itself, or the pop-up over it. page may be null while it Covers.</summary>
        public List<DrawOp> Over(List<DrawOp> page, long ms)
        {
            int i = Picture(ms);
            if (i < 0) return page;
            int down = ms < end ? 0 : leave[(int)((ms - end) / LeaveStepMs)];
            List<DrawOp> ops = down > 0 ? new List<DrawOp>(page) : new List<DrawOp>();
            Film(shown).Add(ops, i, down);
            if (shown == PopupKind.Warm && i >= WarmWords) Words(ops, 40, 190, 320, 24, 0xFFFFF6F2, Of("Engine is warm", "Motore in temperatura"), Align.Center, down);
            if (shown == PopupKind.Turbo)
            {
                string[] w = left > 0 ? new string[] { Of("Let the turbo", "Fai raffreddare"), Of("cool down", "il turbo") } : new string[] { Of("You can now", "Ora puoi"), Of("switch off", "spegnere") };
                for (int k = 0; k < 2; k++) Words(ops, 14, (left > 0 ? 54 : 96) + 22 * k, 134, 18, 0xFFFFD2B0, w[k], Align.Left, down);
                if (left > 0) Words(ops, 14, 104, 134, 62, 0xFFFFF6F2, left.ToString(), Align.Left, down);
            }
            return ops;
        }

        private string Of(string en, string it) { return lang == Lang.It ? it : en; }

        static void Words(List<DrawOp> ops, int x, int y, int w, int px, uint color, string text, Align align, int down)
        {
            if (y + down + px * 3 / 2 <= CofanoLayout.Height) ops.Add(Draw.Txt(x, y + down, w, px, "FONT_" + px.ToString() + "R", color, text, align));
        }

        /// <summary>The images that are needed next, to be sent to the unit before, because sending one takes longer than its picture stands (docs/64): those of the wanted pop-up, else of the next turn of
        /// the switch. The unit has room for the films of Dynamic and All Weather together, or for the one of Natural: from Natural the switch goes to either of the two, and from them
        /// back to Natural (INFERRED; straight from one to the other its film plays with fewer pictures). In Natural the mode that was on last comes at the end.</summary>
        public List<string> Ahead()
        {
            if (wanted != PopupKind.None) return Film(wanted).Images();
            if (mode != DnaMode.Natural) return mode == DnaMode.None ? new List<string>() : Film(DnaMode.Natural).Images();
            bool weatherLast = before == DnaMode.AllWeather;
            List<string> l = Film(weatherLast ? DnaMode.Dynamic : DnaMode.AllWeather).Images();
            l.AddRange(Film(weatherLast ? DnaMode.AllWeather : DnaMode.Dynamic).Images());
            return l;
        }
    }
}
