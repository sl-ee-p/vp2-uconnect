// Media screen 400x240 layout (docs/59 §5). Emits the NavLink.Core draw list (rectangles, lines, PNG images at native size,
// text): all the 12.x Continental GraphicsContext offers. The look comes from pre-rendered PNGs (media/mockup/design.py).
// The unit ignores PNG alpha, so every image that sits on the gradient is composited at build time
// onto the exact patch of background it covers and must be drawn there: design.py's PLACED and the positions here are
// compared in tools/tests/test_media_app.py. What both screens share is in Parts.cs.
// Flat = true draws solid colours instead of the background images (fallback if text over images draws badly on the unit).
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum MediaButton { None, Previous, PlayPause, Next }

    public static class MediaLayout
    {
        public const int Width = 400, Height = 240;
        public const int CoverX = 14, CoverY = 30, CoverPx = 140;
        public const int ColX = 170, ColW = Width - ColX - 14;
        public const int ChipY = 32, ChipIconPx = 18;
        public const int BarTop = 186, ProgY = 151, ProgH = 6;
        public const int SkipPx = 36, PlayPx = 48, IndPx = 20;
        public const int MsgIconX = 148, MsgIconY = 28, MsgIconPx = 104, MsgTitleY = 140;

        /// <summary>Draw solid colours instead of the background images. The images must be cut to match: change this default
        /// (design.py reads it), run media/build_mockups.sh, then build the app.</summary>
        public static bool Flat = false;

        /// <summary>Album-coloured variants (glow, accent, cover tint). Off: the neutral set only, at most ~25 images ever
        /// drawn (CAFE keeps every drawn image until focus loss, docs/33: switch off if A2/A4 show memory pressure).</summary>
        public static bool Ambient = true;

        /// <summary>Name of a cover image: the cover's number and the background its corners are filled with.</summary>
        public static string ArtName(int id, string background) { return "art:" + id.ToString() + ":" + background; }

        /// <summary>Takes such a name apart; false for an ordinary image.</summary>
        public static bool IsArt(string image, out int id, out string background)
        {
            id = 0; background = "";
            if (!image.StartsWith("art:")) return false;
            int c = image.IndexOf(':', 4);
            id = int.Parse(image.Substring(4, c - 4));
            background = image.Substring(c + 1);
            return true;
        }

        /// <summary>Bar heights (px) of the playing indicator per phase: three bars, like a level meter.</summary>
        static readonly int[] Eq = { 6, 12, 9,  12, 7, 14,  9, 14, 6,  14, 9, 11 };

        public static MediaButton Hit(MediaModel m, int x, int y)
        {
            if (m == null || !m.ControlsShown || !m.ControlsEnabled || y < BarTop || y >= Height || x < 0 || x >= Width) return MediaButton.None;
            if (x < Width / 3) return MediaButton.Previous;
            if (x < Width * 2 / 3) return MediaButton.PlayPause;
            return MediaButton.Next;
        }

        public static List<DrawOp> Render(MediaModel m, ITextMeasurer meas)
        {
            List<DrawOp> ops = new List<DrawOp>();
            Palette p = Palette.For(m.Night);
            bool track = m.Kind == MediaScreen.Track;
            Parts.Backdrop(ops, p, track, m.CoverVariant, m.MessageIcon, m.Clock, meas);
            if (track) Track(ops, m, p, meas);
            else Parts.Status(ops, p, m.MessageIcon, m.Message, m.MessageSub, m.BusyPhase, meas);
            return ops;
        }

        static void Chip(List<DrawOp> ops, MediaModel m, Palette p, ITextMeasurer meas, int x, int y, int right)
        {
            int cw = m.Counter.Length > 0 ? meas.Width(m.Counter, 18) : 0;
            if (cw > 0) ops.Add(Draw.Txt(right - cw, y, cw, 18, "FONT_18R", p.Dim, m.Counter, Align.Right));
            int lx = x;
            if (m.SourceIcon.Length > 0) { ops.Add(Draw.Img(m.SourceIcon + Parts.Sfx(m.CoverVariant) + p.Suffix, x, y, ChipIconPx, ChipIconPx)); lx += ChipIconPx + 6; }
            int lw = right - (cw > 0 ? cw + 10 : 0) - lx;
            string label = m.SourceLabel.ToUpper(System.Globalization.CultureInfo.InvariantCulture);
            if (m.SourceLabel.Length > 0 && lw > 20)
            {
                label = Layout.Fit(label, 18, lw, meas);
                ops.Add(Draw.Txt(lx, y, lw, 18, "FONT_18R", p.Fg2, label, Align.Left));
                // Playing indicator: three accent bars after the label, bottom-aligned on the text baseline.
                int ex = lx + meas.Width(label, 18) + 8;
                if (m.EqPhase >= 0 && ex + 14 <= right - (cw > 0 ? cw + 10 : 0))
                    for (int i = 0; i < 3; i++)
                    {
                        int h = Eq[(m.EqPhase % 4) * 3 + i];
                        ops.Add(Draw.Rect(ex + i * 5, y + 16 - h, 3, h, Parts.Accent(m.CoverVariant, p)));
                    }
            }
        }

        static void Track(List<DrawOp> ops, MediaModel m, Palette p, ITextMeasurer meas)
        {
            // Cover panel (placeholder until album art is proven, docs/57 R1b); an untagged track gets the dial.
            if (m.ArtId > 0) ops.Add(Draw.Img(ArtName(m.ArtId, "bg_track" + Parts.Sfx(m.CoverVariant) + p.Suffix), CoverX, CoverY, CoverPx, CoverPx));
            else if (m.DialNumber.Length > 0 && m.TitleIsFallback && m.Title.Length > 0 && m.CoverVariant < 0) Dial(ops, m, p, meas);
            else ops.Add(Parts.Panel("cover", m.CoverVariant, p));

            Chip(ops, m, p, meas, ColX, ChipY, ColX + ColW);

            int y = 60;
            uint tc = Motion.Mix(p.Bg, m.TitleIsFallback ? p.Fg2 : p.Fg, m.TitleFade);
            if (m.BusyPhase >= 0) Parts.Dots(ops, p, ColX + 21, y + 14, m.BusyPhase, Parts.Accent(m.CoverVariant, p));   // the new title is awaited
            if (m.Title.Length > 0)
            {
                if (meas.Width(m.Title, 30) <= ColW)
                {
                    ops.Add(Draw.Txt(ColX, y, ColW, 30, "FONT_30R", tc, m.Title, Align.Left));
                    y += 38;
                }
                else
                {
                    string[] lines = Layout.Wrap(m.Title, 24, ColW - 6, 2, meas);   // margin: the estimate runs ~1 px short at 24 px
                    for (int i = 0; i < lines.Length; i++) ops.Add(Draw.Txt(ColX, y - 2 + i * 28, ColW, 24, "FONT_24R", tc, lines[i], Align.Left));
                    y += lines.Length * 28 + 6;
                }
            }
            // Artist before album: after a two-line title there is room for one more line, and it is the artist.
            if (m.Artist.Length > 0 && y <= 124)
            {
                ops.Add(Draw.Txt(ColX, y, ColW, 20, "FONT_20R", Motion.Mix(p.Bg, p.Fg2, m.ArtistFade), Layout.Fit(m.Artist, 20, ColW, meas), Align.Left));
                y += 26;
            }
            if (m.Album.Length > 0 && y <= 124) ops.Add(Draw.Txt(ColX, y, ColW, 18, "FONT_18R", Motion.Mix(p.Bg, p.Dim, m.AlbumFade), Layout.Fit(m.Album, 18, ColW, meas), Align.Left));

            // Progress and times.
            if (m.ProgressPermille >= 0)
            {
                ops.Add(Draw.Rect(ColX, ProgY, ColW, ProgH, p.Track));
                int fill = ColW * Math.Max(0, Math.Min(1000, m.ProgressPermille)) / 1000;
                if (fill > 0) ops.Add(Draw.Rect(ColX, ProgY, fill, ProgH, Parts.Accent(m.CoverVariant, p)));
                if (fill >= 2 && fill <= ColW - 2) ops.Add(Draw.Rect(ColX + fill - 2, ProgY - 4, 4, ProgH + 8, p.Fg));   // knob
            }
            int ty = ProgY + 11;
            if (m.Elapsed.Length > 0) ops.Add(Draw.Txt(ColX, ty, 80, 16, "FONT_16R", p.Fg2, m.Elapsed, Align.Left));
            if (m.Remaining.Length > 0)
            {
                int rw = meas.Width(m.Remaining, 16);
                ops.Add(Draw.Txt(ColX + ColW - rw, ty, rw, 16, "FONT_16R", p.Dim, m.Remaining, Align.Right));
            }
            if (m.StateNote.Length > 0)
            {
                int nw = Math.Min(110, meas.Width(m.StateNote, 16));
                ops.Add(Draw.Txt(ColX + (ColW - nw) / 2, ty, nw, 16, "FONT_16R", p.Note, Layout.Fit(m.StateNote, 16, 110, meas), Align.Center));
            }

            if (!m.ControlsShown) return;
            string off = (m.Allowed & CommandKind.Skip) != 0 ? "" : "_off";
            string play = (m.Playing ? "btn_pause" : "btn_play") + ((m.Allowed & CommandKind.PlayPause) != 0 ? Parts.Sfx(m.CoverVariant) : "_off") + p.Suffix;
            int cy = BarTop + (Height - BarTop) / 2;
            ops.Add(Draw.Img("btn_prev" + off + p.Suffix, Width / 2 - 100 - SkipPx / 2, cy - SkipPx / 2, SkipPx, SkipPx));
            ops.Add(Draw.Img(play, Width / 2 - PlayPx / 2, cy - PlayPx / 2, PlayPx, PlayPx));
            ops.Add(Draw.Img("btn_next" + off + p.Suffix, Width / 2 + 100 - SkipPx / 2, cy - SkipPx / 2, SkipPx, SkipPx));
            if (m.Shuffle) ops.Add(Draw.Img("ind_shuffle" + Parts.Sfx(m.CoverVariant) + p.Suffix, 18, cy - IndPx / 2, IndPx, IndPx));
            if (m.Repeat) ops.Add(Draw.Img("ind_repeat" + Parts.Sfx(m.CoverVariant) + p.Suffix, Width - 18 - IndPx, cy - IndPx / 2, IndPx, IndPx));
        }

        public const int DialDots = 31;

        /// <summary>Instrument dial: the track number inside a 270 degree ring of dots lit up to the song's position. The unlit
        /// dots are in the image (design.py, same positions, tested): only lit ones cost a rectangle.
        /// The face is dark in both themes, so the colours are always the night ones.</summary>
        static void Dial(List<DrawOp> ops, MediaModel m, Palette p, ITextMeasurer meas)
        {
            const int cx = CoverX + CoverPx / 2, cy = CoverY + CoverPx / 2, radius = 50, inner = 80;
            ops.Add(Draw.Img("dial_none" + p.Suffix, CoverX, CoverY, CoverPx, CoverPx));
            for (int i = 0; i < DialDots && m.ProgressPermille >= 0 && i * 1000 <= m.ProgressPermille * (DialDots - 1); i++)
            {
                double a = (135 + 270.0 * i / (DialDots - 1)) * Math.PI / 180;
                ops.Add(Draw.Rect(cx + (int)Math.Round(radius * Math.Cos(a)) - 2, cy + (int)Math.Round(radius * Math.Sin(a)) - 2, 4, 4, Palette.Night.Accents[0]));
            }
            int px = meas.Width(m.DialNumber, 44) <= inner ? 44 : meas.Width(m.DialNumber, 36) <= inner ? 36 : 26;
            ops.Add(Draw.Txt(cx - inner / 2, cy - px / 2, inner, px, "FONT_" + px + "R", Palette.Night.Fg, Layout.Fit(m.DialNumber, px, inner, meas), Align.Center));
        }
    }
}
