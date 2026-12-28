// The Media screen's look, "Cofano" (the owner's design, 2026-12-25; docs/59 §5, images and positions in media/cofano). The bonnet
// with its creases, the control and its progress ring are images; every text is live. All images are opaque and cut from the
// background they lie on, so each must be drawn at its own place (positions.json, compared in tools/tests/test_cofano.py).
// Bluetooth has no covers, so there is none in the design. The Radio screen (not in the app yet) still has the older look: MediaLayout, Parts.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum MediaButton { None, Previous, PlayPause, Next }

    /// <summary>Colours of the live text (0xAARRGGBB).</summary>
    public sealed class CofanoColors
    {
        public string Suffix;
        /// <summary>Panel: the bonnet behind the title, where a fading line starts. Cold: as the lamp for cold water in other cars.</summary>
        public uint Main, Second, Quiet, Note, Idle, Panel, Cold;

        public static readonly CofanoColors Night = new CofanoColors("_n", 0xFFF7F5F3, 0xFFE8D8D8, 0xFFD2A9AD, 0xFFFF9F98, 0xFF7A2F39, 0xFF3B050F, 0xFF7CC4FF);
        public static readonly CofanoColors Day = new CofanoColors("_d", 0xFF131417, 0xFF393A40, 0xFF4F5058, 0xFFB00A20, 0xFFBDBDC4, 0xFFFAFAFB, 0xFF1B5E9E);

        CofanoColors(string suffix, uint main, uint second, uint quiet, uint note, uint idle, uint panel, uint cold)
        {
            Suffix = suffix; Main = main; Second = second; Quiet = quiet; Note = note; Idle = idle; Panel = panel; Cold = cold;
        }

        public static CofanoColors For(bool night) { return night ? Night : Day; }
    }

    public static class CofanoLayout
    {
        public const int Width = 400, Height = 240, TextW = 360, Steps = 40, Part = 5;
        const int Left = (Width - TextW) / 2;
        const string Dot = " · ";

        /// <summary>x, y, w, h of progress_01 .. progress_40. Each is cut on top of the one before: draw them in order.</summary>
        static readonly int[] Ring = {
            198, 155, 11, 5,   206, 155, 8, 7,   211, 157, 9, 7,   217, 159, 8, 8,   221, 163, 9, 8,   226, 167, 8, 9,   230, 172, 7, 9,   232, 177, 7, 10,
            235, 183, 6, 9,    236, 190, 5, 8,   236, 196, 5, 9,   234, 202, 7, 8,   232, 207, 7, 9,   229, 213, 8, 8,   225, 217, 8, 9,   220, 222, 9, 8,
            215, 226, 9, 7,    209, 228, 10, 7,  204, 231, 9, 6,   198, 232, 8, 5,   191, 232, 9, 5,   186, 230, 8, 7,   180, 228, 9, 7,   175, 225, 8, 8,
            170, 221, 9, 8,    166, 216, 8, 9,   163, 211, 7, 9,   161, 205, 7, 10,  159, 200, 6, 9,   159, 194, 5, 8,   159, 187, 5, 9,   159, 182, 7, 8,
            161, 176, 7, 9,    163, 171, 8, 8,   167, 166, 8, 9,   171, 162, 9, 8,   176, 159, 9, 7,   181, 157, 10, 7,  187, 155, 9, 6,   194, 155, 6, 5 };

        /// <summary>Around the first n steps.</summary>
        static Area Around(int n)
        {
            Area a = new Area();
            for (int i = 0; i < n; i++) a = a.With(new Area(Ring[4 * i], Ring[4 * i + 1], Ring[4 * i + 2], Ring[4 * i + 3]));
            return a;
        }

        static readonly int[] OneLine = { 44, 40, 38, 36, 34 }, TwoLines = { 34, 32, 30, 28, 26 };

        /// <summary>The control at (x, y); None between them, for buttons that are off and on message screens.</summary>
        public static MediaButton Hit(MediaModel m, int x, int y)
        {
            if (m == null || !m.ControlsShown || !m.ControlsEnabled) return MediaButton.None;
            if (In(x, y, 56, 158, 92, 82)) return MediaButton.Previous;
            if (In(x, y, 154, 154, 92, 86)) return MediaButton.PlayPause;
            if (In(x, y, 252, 158, 92, 82)) return MediaButton.Next;
            return MediaButton.None;
        }

        /// <summary>1-tap "Salva Brano" hit box on the track title area (cleanly above the transport buttons).</summary>
        public static bool HitSave(MediaModel m, int x, int y)
        {
            return m != null && m.Kind == MediaScreen.Track && m.Title.Length > 0 && !m.TitleIsFallback && In(x, y, 20, 56, 360, 84);
        }

        /// <summary>One of the design's images; "cf_" keeps them apart from the Radio screen's.</summary>
        static DrawOp Pic(string stem, CofanoColors c, int x, int y, int w, int h) { return Draw.Img("cf_" + stem + c.Suffix, x, y, w, h); }

        static bool In(int x, int y, int left, int top, int w, int h) { return x >= left && x < left + w && y >= top && y < top + h; }

        public static List<DrawOp> Render(MediaModel m, ITextMeasurer meas) { return Render(m, meas, MediaButton.None); }

        /// <summary>pressed: the button under the finger.</summary>
        public static List<DrawOp> Render(MediaModel m, ITextMeasurer meas, MediaButton pressed) { return Render(m, meas, pressed, CarGlance.Nothing); }

        /// <summary>car: what stands in the lower corners.</summary>
        public static List<DrawOp> Render(MediaModel m, ITextMeasurer meas, MediaButton pressed, CarGlance car)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(m.Night);
            ops.Add(Pic("background", c, 0, 0, Width, Height));
            // Every image costs 14 ms the first time, however small, and the HMI keeps 50: so the ring is one image for each full Part (the background and
            // those steps, made by tools/build_media_app.py) and at most four single steps on it, not up to 40 (docs/64 O2).
            int steps = RingSteps(m.ProgressPermille), ready = steps - steps % Part;
            if (ready > 0) { Area a = Around(ready); ops.Add(Pic("ring_" + ready.ToString("00"), c, a.X, a.Y, a.W, a.H)); }
            for (int i = ready; i < steps; i++) ops.Add(Pic("progress_" + (i + 1).ToString("00"), c, Ring[4 * i], Ring[4 * i + 1], Ring[4 * i + 2], Ring[4 * i + 3]));

            bool skip = (m.Allowed & CommandKind.Skip) != 0 && m.ControlsShown, play = (m.Allowed & CommandKind.PlayPause) != 0 && m.ControlsShown;
            ops.Add(Pic("btn_prev" + State(skip, pressed == MediaButton.Previous), c, 80, 170, 52, 52));
            ops.Add(Pic((m.Playing ? "btn_pause" : "btn_play") + State(play, pressed == MediaButton.PlayPause), c, 175, 171, 50, 50));
            ops.Add(Pic("btn_next" + State(skip, pressed == MediaButton.Next), c, 268, 170, 52, 52));
            ops.Add(Pic("logo", c, 172, 6, 56, 56));
            if (m.SourceIcon.Length > 0) ops.Add(Pic(m.SourceIcon, c, 12, 10, 24, 24));
            if (m.SourceLabel.Length > 0) ops.Add(Draw.Txt(40, 12, 120, 20, "FONT_20R", c.Quiet, Layout.Fit(m.SourceLabel, 20, 120, meas), Align.Left));
            if (m.Clock.Length > 0) ops.Add(Draw.Txt(304, 11, 80, 22, "FONT_22R", c.Main, m.Clock, Align.Right));

            if (m.Kind == MediaScreen.Track) Track(ops, m, c, meas);
            else Message(ops, m, c, meas);
            Car(ops, car, c);
            return ops;
        }

        /// <summary>The coolant under the elapsed time, blue until the engine is warm, and the DNA mode, as the car writes it, under the remaining one.</summary>
        static void Car(List<DrawOp> ops, CarGlance car, CofanoColors c)
        {
            if (car.Water != CarGlance.NoWater) ops.Add(Draw.Txt(6, 214, 80, 16, "FONT_16R", car.Cold ? c.Cold : c.Quiet, car.Water.ToString() + " °C", Align.Center));
            if (car.Dna != DnaMode.None) ops.Add(Draw.Txt(316, 214, 80, 16, "FONT_16R", car.Dna == DnaMode.Natural ? c.Quiet : car.Dna == DnaMode.Dynamic ? c.Note : c.Cold, DnaPopup.Name(car.Dna), Align.Center));
        }

        public static int RingSteps(int permille) { return permille < 0 ? 0 : Math.Min(Steps, (permille * Steps + 500) / 1000); }

        static string State(bool on, bool pressed) { return !on ? "_off" : pressed ? "_pressed" : "_normal"; }

        static void Track(List<DrawOp> ops, MediaModel m, CofanoColors c, ITextMeasurer meas)
        {
            if (m.StateNote.Length > 0) ops.Add(Draw.Txt(16, 40, 120, 18, "FONT_18R", c.Note, Layout.Fit(m.StateNote, 18, 120, meas), Align.Left));
            Time(ops, m.Elapsed, 46, c.Main, meas);
            Time(ops, m.Remaining, 354, c.Quiet, meas);

            if (m.TitleIsFallback && m.DialNumber.Length > 0 && m.Title.Length > 0)
            {
                // No title: the track number in its place, so none at the top right.
                int px = meas.Width(m.Title, 62) <= TextW ? 62 : Largest(OneLine, m.Title, meas);
                Centre(ops, m.Title, px == 0 ? 34 : px, 59, Motion.Mix(c.Panel, c.Main, m.TitleFade), m.TitleX, meas);
                Centre(ops, m.CountNote, 24, 125, Motion.Mix(c.Panel, c.Second, m.SecondFade), m.SecondX, meas);
                return;
            }
            if (m.Counter.Length > 0) ops.Add(Draw.Txt(244, 40, 140, 18, "FONT_18R", c.Quiet, Layout.Fit(m.Counter, 18, 140, meas), Align.Right));
            if (m.Title.Length == 0)
            {
                if (m.BusyPhase >= 0) Squares(ops, c, 84, m.BusyPhase);     // the new title is awaited
            }
            else if (!Heading(ops, m.Title, m.Artist.Length + m.Album.Length > 0 ? 66 : 80, 62, TwoLines, Motion.Mix(c.Panel, c.Main, m.TitleFade), m.TitleX, meas))
            {
                // One line of title: artist and album share the next line, as long as both fit.
                uint artist = Motion.Mix(c.Panel, c.Second, m.SecondFade), album = Motion.Mix(c.Panel, c.Quiet, m.SecondFade);
                string more = m.Album.Length == 0 ? "" : m.Artist.Length == 0 ? m.Album : Dot + m.Album;
                int aw = meas.Width(m.Artist, 22), w = aw + meas.Width(more, 22);
                if (w > TextW) Centre(ops, m.Artist.Length > 0 ? m.Artist : m.Album, 22, 118, m.Artist.Length > 0 ? artist : album, m.SecondX, meas);
                else
                {
                    int x = (Width - w) / 2 + m.SecondX;
                    if (m.Artist.Length > 0) ops.Add(Draw.Txt(x, 118, aw, 22, "FONT_22R", artist, m.Artist, Align.Left));
                    if (more.Length > 0) ops.Add(Draw.Txt(x + aw, 118, w - aw, 22, "FONT_22R", album, more, Align.Left));
                }
            }
            else Centre(ops, m.Artist, 20, 132, Motion.Mix(c.Panel, c.Second, m.SecondFade), m.SecondX, meas);
        }

        /// <summary>Where the lines of a song stand, for SongSlide: two songs with the same shape have them at the same places.</summary>
        internal static string Shape(MediaModel m, ITextMeasurer meas)
        {
            if (m.TitleIsFallback && m.DialNumber.Length > 0) return "number";
            return (Largest(OneLine, m.Title, meas) > 0 ? "one" : "two") + (m.Artist.Length + m.Album.Length > 0 ? " and more" : "");
        }

        /// <summary>What the second line of a song says.</summary>
        internal static string Second(MediaModel m, ITextMeasurer meas)
        {
            string shape = Shape(m, meas);
            if (shape == "number") return m.CountNote;
            if (shape.StartsWith("two")) return m.Artist;
            string both = m.Album.Length == 0 ? m.Artist : m.Artist.Length == 0 ? m.Album : m.Artist + Dot + m.Album;
            return m.Artist.Length > 0 && meas.Width(both, 22) > TextW ? m.Artist : both;
        }

        static void Message(List<DrawOp> ops, MediaModel m, CofanoColors c, ITextMeasurer meas)
        {
            bool busy = m.BusyPhase >= 0;
            bool two = Heading(ops, m.Message, m.MessageSub.Length > 0 || busy ? 66 : 80, 60, new int[] { 32, 30, 28, 26 }, c.Main, 0, meas);
            if (two) Centre(ops, m.MessageSub, 18, 132, c.Second, 0, meas);
            else Centre(ops, m.MessageSub, 20, 118, c.Second, 0, meas);
            if (busy && !two) Squares(ops, c, m.MessageSub.Length > 0 ? 144 : 124, m.BusyPhase);
        }

        /// <summary>A title or message: one line as large as it fits, else two even lines, else cut. True: it took two lines.
        /// y1: top of a 44 px line; y2: top of a first line of two at the largest of `sizes`, plus what 34 px has over it.</summary>
        static bool Heading(List<DrawOp> ops, string text, int y1, int y2, int[] sizes, uint color, int dx, ITextMeasurer meas)
        {
            int px = Largest(OneLine, text, meas);
            if (px > 0) { Centre(ops, text, px, y1 + (44 - px) / 2, color, dx, meas); return false; }
            string a = null, b = null;
            for (int i = 0; i < sizes.Length && a == null; i++) if (Even(text, sizes[i], meas, out a, out b)) px = sizes[i];
            if (a == null)
            {
                px = 28;
                string[] cut = Layout.Wrap(text, px, TextW, 2, meas);
                if (cut.Length < 2) { Centre(ops, cut.Length == 0 ? "" : cut[0], px, y1 + (44 - px) / 2, color, dx, meas); return false; }   // one endless word
                a = cut[0]; b = cut[1];
            }
            int y = y2 + 34 - px;
            Centre(ops, a, px, y, color, dx, meas);
            Centre(ops, b, px, y + px + 2, color, dx, meas);
            return true;
        }

        static int Largest(int[] sizes, string text, ITextMeasurer meas)
        {
            for (int i = 0; i < sizes.Length; i++) if (meas.Width(text, sizes[i]) <= TextW) return sizes[i];
            return 0;
        }

        /// <summary>Split at the space that makes the wider line as narrow as possible.</summary>
        static bool Even(string text, int px, ITextMeasurer meas, out string a, out string b)
        {
            a = b = null;
            int best = TextW + 1;
            for (int i = text.IndexOf(' '); i > 0; i = text.IndexOf(' ', i + 1))
            {
                string l = text.Substring(0, i).TrimEnd(), r = text.Substring(i + 1).TrimStart();
                if (l.Length == 0 || r.Length == 0) continue;
                int w = Math.Max(meas.Width(l, px), meas.Width(r, px));
                if (w < best) { best = w; a = l; b = r; }
            }
            return a != null;
        }

        /// <summary>A line centred on the screen (dx: beside it, while it moves), cut with an ellipsis if it is too long.</summary>
        static void Centre(List<DrawOp> ops, string text, int px, int y, uint color, int dx, ITextMeasurer meas)
        {
            if (text.Length > 0) ops.Add(Draw.Txt(Left + dx, y, TextW, px, "FONT_" + px.ToString() + "R", color, Layout.Fit(text, px, TextW, meas), Align.Center));
        }

        static void Time(List<DrawOp> ops, string text, int centre, uint color, ITextMeasurer meas)
        {
            if (text.Length == 0) return;
            bool wide = meas.Width(text, 20) > 58;                          // "1:02:05"
            ops.Add(Draw.Txt(centre - 32, wide ? 188 : 187, 64, wide ? 18 : 20, wide ? "FONT_18R" : "FONT_20R", color, text, Align.Center));
        }

        static void Squares(List<DrawOp> ops, CofanoColors c, int y, int phase)
        {
            for (int i = 0; i < 3; i++) ops.Add(Draw.Rect(178 + 18 * i, y, 8, 8, i == phase % 3 ? c.Main : c.Idle));
        }
    }
}
