// Radio screen 400x240 layout (docs/60), same design system as MediaLayout: ambient background variant, a 140 px
// station tile (tinted by the station name, frequency drawn on it), chip with band and signal, the RDS name, RadioText
// and programme type, and a control bar with seek buttons and the first four presets. Composited images sit at the
// MediaLayout.Placed positions ("tile_", "src_radio", "btn_seek*").
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum RadioButton { None, SeekDown, SeekUp, Preset }

    public static class RadioLayout
    {
        const int W = MediaLayout.Width, H = MediaLayout.Height, ColX = MediaLayout.ColX, ColW = MediaLayout.ColW, Bar = MediaLayout.BarTop;
        public const int SeekPx = 36, SeekDnX = 12, SeekUpX = W - 12 - SeekPx, PresetX = 60, PresetW = 70;

        public static string Sfx(RadioModel m) { return MediaLayout.Ambient && m.Variant >= 0 ? "_v" + m.Variant.ToString() : ""; }

        static uint Accent(RadioModel m) { return MediaColors.AccentFor(MediaLayout.Ambient ? m.Variant : -1); }

        /// <summary>Touch: seek buttons and preset slots (index in `preset`). Only when controls are enabled (R2).</summary>
        public static RadioButton Hit(RadioModel m, int x, int y, out int preset)
        {
            preset = -1;
            if (m == null || !m.ControlsEnabled || (m.Kind != RadioScreen.Station && m.Kind != RadioScreen.Tuning) || y < Bar) return RadioButton.None;
            if (x < PresetX) return RadioButton.SeekDown;
            if (x >= PresetX + RadioDisplay.PresetSlots * PresetW) return RadioButton.SeekUp;
            preset = (x - PresetX) / PresetW;
            return RadioButton.Preset;
        }

        public static List<DrawOp> Render(RadioModel m, ITextMeasurer meas)
        {
            List<DrawOp> ops = new List<DrawOp>();
            bool station = m.Kind == RadioScreen.Station || m.Kind == RadioScreen.Tuning;
            if (MediaLayout.Flat)
            {
                ops.Add(Rect(0, 0, W, H, MediaColors.Bg));
                if (station) ops.Add(Rect(0, Bar, W, H - Bar, MediaColors.Bar));
            }
            else ops.Add(Img(station ? "bg_track" + Sfx(m) + "_n" : "bg_msg_n", 0, 0, W, H));
            if (m.Clock.Length > 0)
            {
                int cw = meas.Width(m.Clock, 16);
                ops.Add(Txt((W - cw) / 2, 6, cw, 16, "FONT_16R", MediaColors.Dim, m.Clock, Align.Center));
            }
            if (station) Station(ops, m, meas);
            else Message(ops, m, meas);
            return ops;
        }

        static void Chip(List<DrawOp> ops, RadioModel m, ITextMeasurer meas)
        {
            int x = ColX, y = MediaLayout.ChipY;
            if (m.BandIcon.Length > 0) { ops.Add(Img(m.BandIcon + Sfx(m) + "_n", x, y, MediaLayout.ChipIconPx, MediaLayout.ChipIconPx)); x += MediaLayout.ChipIconPx + 6; }
            if (m.BandLabel.Length > 0) ops.Add(Txt(x, y, 40, 18, "FONT_18R", MediaColors.Fg2, m.BandLabel, Align.Left));
            if (m.SignalBars >= 0)
            {
                int right = ColX + ColW;
                for (int i = 0; i < 4; i++)
                {
                    int h = 4 + i * 4;
                    ops.Add(Rect(right - 4 * 6 + i * 6, y + 16 - h, 4, h, i < m.SignalBars ? MediaColors.Fg2 : MediaColors.Track));
                }
            }
        }

        static void Station(List<DrawOp> ops, RadioModel m, ITextMeasurer meas)
        {
            // Tile with the frequency on it.
            ops.Add(Img(Sfx(m).Length > 0 ? "tile" + Sfx(m) + "_n" : "tile_none_n", MediaLayout.CoverX, MediaLayout.CoverY, MediaLayout.CoverPx, MediaLayout.CoverPx));
            int tx = MediaLayout.CoverX, tw = MediaLayout.CoverPx;
            if (m.FreqValue.Length > 0)
            {
                int fpx = meas.Width(m.FreqValue, 44) <= tw - 16 ? 44 : 36;
                int fw = Math.Min(tw - 8, meas.Width(m.FreqValue, fpx));
                ops.Add(Txt(tx + (tw - fw) / 2, MediaLayout.CoverY + 40, fw, fpx, fpx == 44 ? "FONT_44R" : "FONT_36R", MediaColors.Fg, m.FreqValue, Align.Center));
                int uw = meas.Width(m.FreqUnit, 18);
                if (uw > 0) ops.Add(Txt(tx + (tw - uw) / 2, MediaLayout.CoverY + 40 + fpx + 6, uw, 18, "FONT_18R", MediaColors.Fg2, m.FreqUnit, Align.Center));
            }

            Chip(ops, m, meas);
            int y = 60;
            uint nc = m.NameIsFallback ? MediaColors.Fg2 : MediaColors.Fg;
            if (!m.NameIsFallback && meas.Width(m.Name, 30) <= ColW)
            {
                ops.Add(Txt(ColX, y, ColW, 30, "FONT_30R", nc, m.Name, Align.Left));
                y += 40;
            }
            else
            {
                string[] lines = Layout.Wrap(m.Name, 24, ColW - 6, 2, meas);
                for (int i = 0; i < lines.Length; i++) ops.Add(Txt(ColX, y - 2 + i * 28, ColW, 24, "FONT_24R", nc, lines[i], Align.Left));
                y += lines.Length * 28 + 8;
            }
            if (m.Text.Length > 0)
            {
                int max = y <= 100 ? 2 : 1;
                string[] lines = Layout.Wrap(m.Text, 18, ColW - 6, max, meas);
                for (int i = 0; i < lines.Length && y + 18 <= 150; i++) { ops.Add(Txt(ColX, y, ColW, 18, "FONT_18R", MediaColors.Fg2, lines[i], Align.Left)); y += 22; }
            }
            if (m.PtyLabel.Length > 0)
                ops.Add(Txt(ColX, 154, ColW, 16, "FONT_16R", Accent(m), Layout.Fit(m.PtyLabel.ToUpper(System.Globalization.CultureInfo.InvariantCulture), 16, ColW, meas), Align.Left));

            // Control bar: seek buttons and presets.
            string off = m.ControlsEnabled ? "" : "_off";
            int cy = Bar + (H - Bar) / 2;
            ops.Add(Img("btn_seekdn" + off + "_n", SeekDnX, cy - SeekPx / 2, SeekPx, SeekPx));
            ops.Add(Img("btn_seekup" + off + "_n", SeekUpX, cy - SeekPx / 2, SeekPx, SeekPx));
            if (m.PresetsNote.Length > 0)
            {
                int pw = RadioDisplay.PresetSlots * PresetW;
                ops.Add(Txt(PresetX, cy - 9, pw, 16, "FONT_16R", MediaColors.Dim, Layout.Fit(m.PresetsNote, 16, pw, meas), Align.Center));
                return;
            }
            for (int i = 0; i < m.PresetLabels.Length; i++)
            {
                int sx = PresetX + i * PresetW;
                if (i > 0) ops.Add(Line(sx, Bar + 14, sx, H - 14, MediaColors.BarLine));
                bool sel = i == m.PresetSelected;
                if (m.PresetLabels[i] == "—") { ops.Add(Rect(sx + PresetW / 2 - 7, cy - 3, 14, 2, MediaColors.Dim)); continue; }   // empty slot
                string label = Layout.Fit(m.PresetLabels[i], 16, PresetW - 8, meas);
                int lw = meas.Width(label, 16);
                ops.Add(Txt(sx + (PresetW - lw) / 2, cy - 11, lw, 16, "FONT_16R", sel ? MediaColors.Fg : MediaColors.Fg2, label, Align.Center));
                if (sel) ops.Add(Rect(sx + PresetW / 2 - 14, cy + 11, 28, 3, Accent(m)));
            }
        }

        static void Message(List<DrawOp> ops, RadioModel m, ITextMeasurer meas)
        {
            if (m.MessageIcon.Length > 0) ops.Add(Img(m.MessageIcon + "_n", MediaLayout.MsgIconX, MediaLayout.MsgIconY, MediaLayout.MsgIconPx, MediaLayout.MsgIconPx));
            string[] lines = Layout.Wrap(m.Message, 26, W - 40, 2, meas);
            int y = MediaLayout.MsgIconY + MediaLayout.MsgIconPx + 12;
            for (int i = 0; i < lines.Length; i++) ops.Add(Txt(20, y + i * 30, W - 40, 26, "FONT_26R", MediaColors.Fg, lines[i], Align.Center));
            y += lines.Length * 30 + 6;
            if (m.MessageSub.Length > 0 && y + 18 <= H)
                ops.Add(Txt(20, y, W - 40, 18, "FONT_18R", MediaColors.Fg2, Layout.Fit(m.MessageSub, 18, W - 40, meas), Align.Center));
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
