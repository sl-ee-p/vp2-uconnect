// Media screen 400x240 layout (docs/59 §5, design v6: night and day themes, Alfa touches). Emits the NavLink.Core draw list (rectangles, lines, PNG images at
// native size, text): all the 12.x Continental GraphicsContext offers. The look comes from pre-rendered PNGs
// (media/mockup/design.py): a gradient background, a cover panel, a round play button. The unit ignores PNG alpha, so
// every image that sits on the gradient is composited at build time onto the exact patch of background it covers; such
// images must be drawn at the positions in Placed (checked by tools/tests/test_media_app.py against the design manifest).
// Flat = true draws solid colours instead of the background images (fallback if text over images draws badly on the unit).
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum MediaButton { None, Previous, PlayPause, Next }

    /// <summary>Runtime colours of one theme (0xAARRGGBB); images carry the same theme by their suffix (_n / _d).</summary>
    public sealed class Palette
    {
        public string Suffix;
        public uint Bg, Bar, BarLine, Fg, Fg2, Dim, Track, Note;
        /// <summary>Text on the station tile, which is dark enough for light text in both themes.</summary>
        public uint TileFg, TileFg2;
        /// <summary>Accent per variant: [0] neutral (Rosso Alfa), [1 + v] cover tint v. Must equal
        /// media/mockup/design.py `accents` (tested).</summary>
        public uint[] Accents;

        public static readonly Palette Night = MakeNight();
        public static readonly Palette Day = MakeDay();

        public static Palette For(bool night) { return night ? Night : Day; }

        public uint AccentFor(int variant) { return variant >= 0 && variant + 1 < Accents.Length ? Accents[variant + 1] : Accents[0]; }

        public uint ToneColor(string tone)
        {
            return tone == "blue" ? Accents[2] : tone == "teal" ? Accents[3] : tone == "amber" ? Accents[4] : Accents[0];
        }

        static Palette MakeNight()
        {
            Palette p = new Palette();
            p.Suffix = "_n";
            p.Bg = 0xFF0E0F12; p.Bar = 0xFF0C0D10; p.BarLine = 0xFF23262C; p.Fg = 0xFFF3F4F6; p.Fg2 = 0xFFB9BDC7;
            p.Dim = 0xFF8F95A3; p.Track = 0xFF2A2D34; p.Note = 0xFFFFB547; p.TileFg = 0xFFF3F4F6; p.TileFg2 = 0xFFE1E4EA;
            p.Accents = new uint[] { 0xFFE32636, 0xFF9B6BFF, 0xFF4A95FF, 0xFF2EC4A6, 0xFFF5A524, 0xFFFF5A6E, 0xFF6F86FF, 0xFF8CC63F, 0xFFD466C9 };
            return p;
        }

        static Palette MakeDay()
        {
            Palette p = new Palette();
            p.Suffix = "_d";
            p.Bg = 0xFFEEF0F3; p.Bar = 0xFFF5F6F8; p.BarLine = 0xFFC3C8D1; p.Fg = 0xFF14161A; p.Fg2 = 0xFF434853;
            p.Dim = 0xFF5D6370; p.Track = 0xFFC6CBD4; p.Note = 0xFF8A5200; p.TileFg = 0xFFFFFFFF; p.TileFg2 = 0xFFF1F3F6;
            p.Accents = new uint[] { 0xFFC42434, 0xFF6A3FD0, 0xFF1B62C4, 0xFF08705F, 0xFF8A5200, 0xFFBE2742, 0xFF4456C8, 0xFF44700F, 0xFFA03493 };
            return p;
        }
    }

    public static class MediaColors
    {
        /// <summary>Status-screen tone by its icon: Bluetooth blue, radio teal, errors amber, USB/media red. The tone names
        /// the background (bg_msg_TONE_*) the icon is composited on; must match media/mockup/design.py STATUS (tested).</summary>
        public static string ToneOf(string icon)
        {
            if (icon.StartsWith("st_bt")) return "blue";
            if (icon == "st_radio") return "teal";
            if (icon == "st_error") return "amber";
            return "red";
        }
    }

    public static class MediaLayout
    {
        public const int Width = 400, Height = 240;
        public const int CoverX = 14, CoverY = 30, CoverPx = 140;
        public const int ColX = 170, ColW = Width - ColX - 14;
        public const int ChipY = 32, ChipIconPx = 18;
        public const int BarTop = 186, ProgY = 151, ProgH = 6;
        public const int SkipPx = 36, PlayPx = 48, IndPx = 20;
        public const int MsgIconX = 148, MsgIconY = 28, MsgIconPx = 104, MsgTitleY = 140;

        /// <summary>Draw solid colours instead of the background images.</summary>
        public static bool Flat;

        /// <summary>Images composited onto the background: stem prefix -> fixed position (x, y).</summary>
        public static readonly string[] Placed = {
            "cover_", "14,30", "dial_", "14,30", "src_usb", "170,32", "src_bt", "170,32", "st_", "148,28", "btn_prev", "82,195", "btn_next", "282,195",
            "btn_play", "176,189", "btn_pause", "176,189", "ind_shuffle", "18,203", "ind_repeat", "362,203",
            "tile_", "14,30", "src_radio", "170,32", "btn_seekdn", "12,195", "btn_seekup", "352,195" };

        /// <summary>Album-coloured variants (glow, accent, cover tint). Off: the neutral set only, at most ~25 images ever
        /// drawn (CAFE keeps every drawn image until focus loss, docs/33: switch off if A2/A4 show memory pressure).</summary>
        public static bool Ambient = true;

        /// <summary>Image name suffix of the model's colour variant: "" neutral, "_v3" for cover tint 3.</summary>
        public static string Sfx(MediaModel m) { return Ambient && m.CoverVariant >= 0 ? "_v" + m.CoverVariant.ToString() : ""; }

        static uint Accent(MediaModel m, Palette p) { return p.AccentFor(Ambient ? m.CoverVariant : -1); }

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
            if (Flat)
            {
                ops.Add(Rect(0, 0, Width, Height, p.Bg));
                if (track) { ops.Add(Rect(0, BarTop, Width, Height - BarTop, p.Bar)); ops.Add(Line(0, BarTop, Width - 1, BarTop, p.BarLine)); }
            }
            else ops.Add(Img(track ? "bg_track" + Sfx(m) + p.Suffix : "bg_msg_" + MediaColors.ToneOf(m.MessageIcon) + p.Suffix, 0, 0, Width, Height));
            if (m.Clock.Length > 0)
            {
                int cw = meas.Width(m.Clock, 16);
                ops.Add(Txt((Width - cw) / 2, 6, cw, 16, "FONT_16R", p.Dim, m.Clock, Align.Center));
            }
            if (track) Track(ops, m, p, meas);
            else Message(ops, m, p, meas);
            return ops;
        }

        static void Chip(List<DrawOp> ops, MediaModel m, Palette p, ITextMeasurer meas, int x, int y, int right)
        {
            int cw = m.Counter.Length > 0 ? meas.Width(m.Counter, 18) : 0;
            if (cw > 0) ops.Add(Txt(right - cw, y, cw, 18, "FONT_18R", p.Dim, m.Counter, Align.Right));
            int lx = x;
            if (m.SourceIcon.Length > 0) { ops.Add(Img(m.SourceIcon + Sfx(m) + p.Suffix, x, y, ChipIconPx, ChipIconPx)); lx += ChipIconPx + 6; }
            int lw = right - (cw > 0 ? cw + 10 : 0) - lx;
            string label = m.SourceLabel.ToUpper(System.Globalization.CultureInfo.InvariantCulture);
            if (m.SourceLabel.Length > 0 && lw > 20)
            {
                label = Layout.Fit(label, 18, lw, meas);
                ops.Add(Txt(lx, y, lw, 18, "FONT_18R", p.Fg2, label, Align.Left));
                // Playing indicator: three accent bars after the label, bottom-aligned on the text baseline.
                int ex = lx + meas.Width(label, 18) + 8;
                if (m.EqPhase >= 0 && ex + 14 <= right - (cw > 0 ? cw + 10 : 0))
                    for (int i = 0; i < 3; i++)
                    {
                        int h = Eq[(m.EqPhase % 4) * 3 + i];
                        ops.Add(Rect(ex + i * 5, y + 16 - h, 3, h, Accent(m, p)));
                    }
            }
        }

        static void Track(List<DrawOp> ops, MediaModel m, Palette p, ITextMeasurer meas)
        {
            // Cover panel (placeholder until album art is proven, docs/57 R1b); an untagged track gets the dial.
            if (m.ArtId > 0) ops.Add(Img(ArtName(m.ArtId, "bg_track" + Sfx(m) + p.Suffix), CoverX, CoverY, CoverPx, CoverPx));
            else if (m.DialNumber.Length > 0 && m.TitleIsFallback && m.Title.Length > 0 && m.CoverVariant < 0) Dial(ops, m, p, meas);
            else ops.Add(Img(Sfx(m).Length > 0 ? "cover" + Sfx(m) + p.Suffix : "cover_none" + p.Suffix, CoverX, CoverY, CoverPx, CoverPx));

            Chip(ops, m, p, meas, ColX, ChipY, ColX + ColW);

            int y = 60;
            uint tc = Motion.Mix(p.Bg, m.TitleIsFallback ? p.Fg2 : p.Fg, m.TitleFade);
            if (m.BusyPhase >= 0) Dots(ops, p, ColX + 21, y + 14, m.BusyPhase, Accent(m, p));   // the new title is awaited
            if (m.Title.Length > 0)
            {
                if (meas.Width(m.Title, 30) <= ColW)
                {
                    ops.Add(Txt(ColX, y, ColW, 30, "FONT_30R", tc, m.Title, Align.Left));
                    y += 38;
                }
                else
                {
                    string[] lines = Layout.Wrap(m.Title, 24, ColW - 6, 2, meas);   // margin: the estimate runs ~1 px short at 24 px
                    for (int i = 0; i < lines.Length; i++) ops.Add(Txt(ColX, y - 2 + i * 28, ColW, 24, "FONT_24R", tc, lines[i], Align.Left));
                    y += lines.Length * 28 + 6;
                }
            }
            // Artist before album: after a two-line title there is room for one more line, and it is the artist.
            if (m.Artist.Length > 0 && y <= 124)
            {
                ops.Add(Txt(ColX, y, ColW, 20, "FONT_20R", Motion.Mix(p.Bg, p.Fg2, m.ArtistFade), Layout.Fit(m.Artist, 20, ColW, meas), Align.Left));
                y += 26;
            }
            if (m.Album.Length > 0 && y <= 124) ops.Add(Txt(ColX, y, ColW, 18, "FONT_18R", Motion.Mix(p.Bg, p.Dim, m.AlbumFade), Layout.Fit(m.Album, 18, ColW, meas), Align.Left));

            // Progress and times.
            if (m.ProgressPermille >= 0)
            {
                ops.Add(Rect(ColX, ProgY, ColW, ProgH, p.Track));
                int fill = ColW * Math.Max(0, Math.Min(1000, m.ProgressPermille)) / 1000;
                if (fill > 0) ops.Add(Rect(ColX, ProgY, fill, ProgH, Accent(m, p)));
                if (fill >= 2 && fill <= ColW - 2) ops.Add(Rect(ColX + fill - 2, ProgY - 4, 4, ProgH + 8, p.Fg));   // knob
            }
            int ty = ProgY + 11;
            if (m.Elapsed.Length > 0) ops.Add(Txt(ColX, ty, 80, 16, "FONT_16R", p.Fg2, m.Elapsed, Align.Left));
            if (m.Remaining.Length > 0)
            {
                int rw = meas.Width(m.Remaining, 16);
                ops.Add(Txt(ColX + ColW - rw, ty, rw, 16, "FONT_16R", p.Dim, m.Remaining, Align.Right));
            }
            if (m.StateNote.Length > 0)
            {
                int nw = Math.Min(110, meas.Width(m.StateNote, 16));
                ops.Add(Txt(ColX + (ColW - nw) / 2, ty, nw, 16, "FONT_16R", p.Note, Layout.Fit(m.StateNote, 16, 110, meas), Align.Center));
            }

            if (!m.ControlsShown) return;
            string off = (m.Allowed & CommandKind.Skip) != 0 ? "" : "_off";
            string play = (m.Playing ? "btn_pause" : "btn_play") + ((m.Allowed & CommandKind.PlayPause) != 0 ? Sfx(m) : "_off") + p.Suffix;
            int cy = BarTop + (Height - BarTop) / 2;
            ops.Add(Img("btn_prev" + off + p.Suffix, Width / 2 - 100 - SkipPx / 2, cy - SkipPx / 2, SkipPx, SkipPx));
            ops.Add(Img(play, Width / 2 - PlayPx / 2, cy - PlayPx / 2, PlayPx, PlayPx));
            ops.Add(Img("btn_next" + off + p.Suffix, Width / 2 + 100 - SkipPx / 2, cy - SkipPx / 2, SkipPx, SkipPx));
            if (m.Shuffle) ops.Add(Img("ind_shuffle" + Sfx(m) + p.Suffix, 18, cy - IndPx / 2, IndPx, IndPx));
            if (m.Repeat) ops.Add(Img("ind_repeat" + Sfx(m) + p.Suffix, Width - 18 - IndPx, cy - IndPx / 2, IndPx, IndPx));
        }

        public const int DialDots = 31;

        /// <summary>Instrument dial: the track number inside a 270 degree ring of dots lit up to the song's position.
        /// The face is dark in both themes, so the colours are always the night ones.</summary>
        static void Dial(List<DrawOp> ops, MediaModel m, Palette p, ITextMeasurer meas)
        {
            const int cx = CoverX + CoverPx / 2, cy = CoverY + CoverPx / 2, radius = 50, inner = 80;
            ops.Add(Img("dial_none" + p.Suffix, CoverX, CoverY, CoverPx, CoverPx));
            for (int i = 0; i < DialDots; i++)
            {
                double a = (135 + 270.0 * i / (DialDots - 1)) * Math.PI / 180;
                bool lit = m.ProgressPermille >= 0 && i * 1000 <= m.ProgressPermille * (DialDots - 1);
                ops.Add(Rect(cx + (int)Math.Round(radius * Math.Cos(a)) - 2, cy + (int)Math.Round(radius * Math.Sin(a)) - 2, 4, 4,
                             lit ? Palette.Night.Accents[0] : DialOff));
            }
            int px = meas.Width(m.DialNumber, 44) <= inner ? 44 : meas.Width(m.DialNumber, 36) <= inner ? 36 : 26;
            ops.Add(Txt(cx - inner / 2, cy - px / 2, inner, px, "FONT_" + px + "R", Palette.Night.Fg, Layout.Fit(m.DialNumber, px, inner, meas), Align.Center));
        }

        const uint DialOff = 0xFF4A4E57;

        static void Message(List<DrawOp> ops, MediaModel m, Palette p, ITextMeasurer meas)
        {
            Status(ops, p, m.MessageIcon, m.Message, m.MessageSub, m.BusyPhase, meas);
        }

        /// <summary>Status screen (Media and Radio): a large haloed icon in the screen's tone, the message, a hint line,
        /// and three animated dots while something is being read (busyPhase 0..2; -1 none). No source chip: the icon says it.</summary>
        public static void Status(List<DrawOp> ops, Palette p, string icon, string title, string sub, int busyPhase, ITextMeasurer meas)
        {
            if (icon.Length > 0) ops.Add(Img(icon + p.Suffix, MsgIconX, MsgIconY, MsgIconPx, MsgIconPx));
            string[] lines = Layout.Wrap(title, 26, Width - 40, 2, meas);
            int y = MsgTitleY;
            for (int i = 0; i < lines.Length; i++) ops.Add(Txt(20, y + i * 30, Width - 40, 26, "FONT_26R", p.Fg, lines[i], Align.Center));
            y += lines.Length * 30 + 4;
            if (sub.Length > 0 && y + 18 <= Height)
            {
                ops.Add(Txt(20, y, Width - 40, 18, "FONT_18R", p.Fg2, Layout.Fit(sub, 18, Width - 40, meas), Align.Center));
                y += 26;
            }
            if (busyPhase >= 0) Dots(ops, p, Width / 2, Math.Min(y + 6, Height - 12), busyPhase, p.ToneColor(MediaColors.ToneOf(icon)));
        }

        /// <summary>Three 6 px dots centred on cx; the one at `phase` lit in the accent, the others dim.</summary>
        public static void Dots(List<DrawOp> ops, Palette p, int cx, int y, int phase, uint accent)
        {
            for (int i = 0; i < 3; i++) ops.Add(Rect(cx - 21 + i * 15, y, 6, 6, i == phase % 3 ? accent : p.Track));
        }

        static DrawOp Rect(int x, int y, int w, int h, uint c)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Rect; o.X = x; o.Y = y; o.W = w; o.H = h; o.Color = c; return o;
        }

        static DrawOp Line(int x1, int y1, int x2, int y2, uint c)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Line; o.X = x1; o.Y = y1; o.W = x2; o.H = y2; o.Color = c; return o;
        }

        static DrawOp Img(string key, int x, int y, int w, int h)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Image; o.Image = key; o.X = x; o.Y = y; o.W = w; o.H = h; return o;
        }

        static DrawOp Txt(int x, int y, int w, int px, string font, uint c, string text, Align a)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Text; o.X = x; o.Y = y; o.W = w; o.H = px; o.FontPx = px;
            o.Font = font; o.Color = c; o.Text = text; o.Align = a; return o;
        }
    }
}
