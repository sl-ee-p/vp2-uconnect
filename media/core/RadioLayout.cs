// Radio screen 400x240 layout (docs/60), same design system as MediaLayout: ambient background variant, a 140 px
// station tile (tinted by the station name, frequency drawn on it), chip with band and signal, the RDS name, RadioText
// and programme type, and a control bar with seek buttons and the first four presets. Shared parts: Parts.cs.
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
        const int NameY = 60;

        /// <summary>Touch: seek buttons and preset slots (index in `preset`). Only when controls are enabled (R2).</summary>
        public static RadioButton Hit(RadioModel m, int x, int y, out int preset)
        {
            preset = -1;
            if (m == null || !m.ControlsEnabled || !m.HasControls || x < 0 || x >= W || y >= H || y < Bar) return RadioButton.None;
            if (x < PresetX) return RadioButton.SeekDown;
            if (x >= PresetX + RadioDisplay.PresetSlots * PresetW) return RadioButton.SeekUp;
            preset = (x - PresetX) / PresetW;
            return RadioButton.Preset;
        }

        public static List<DrawOp> Render(RadioModel m, ITextMeasurer meas)
        {
            List<DrawOp> ops = new List<DrawOp>();
            Palette p = Palette.For(m.Night);
            bool station = m.HasControls;
            Parts.Backdrop(ops, p, station, m.Variant, m.MessageIcon, m.Clock, false, meas);
            if (station) Station(ops, m, p, meas);
            else Parts.Status(ops, p, m.MessageIcon, m.Message, m.MessageSub, m.BusyPhase, meas);
            return ops;
        }

        static void Chip(List<DrawOp> ops, RadioModel m, Palette p, ITextMeasurer meas)
        {
            int x = ColX, y = MediaLayout.ChipY;
            if (m.BandIcon.Length > 0) { ops.Add(Draw.Img(m.BandIcon + Parts.Sfx(m.Variant) + p.Suffix, x, y, MediaLayout.ChipIconPx, MediaLayout.ChipIconPx)); x += MediaLayout.ChipIconPx + 6; }
            if (m.BandLabel.Length > 0) ops.Add(Draw.Txt(x, y, 40, 18, "FONT_18R", p.Fg2, m.BandLabel, Align.Left));
            if (m.SignalBars >= 0)
            {
                int right = ColX + ColW;
                for (int i = 0; i < 4; i++)
                {
                    int h = 4 + i * 4;
                    ops.Add(Draw.Rect(right - 4 * 6 + i * 6, y + 16 - h, 4, h, i < m.SignalBars ? p.Fg2 : p.Track));
                }
            }
        }

        static bool NameOnOneLine(RadioModel m, ITextMeasurer meas) { return !m.NameIsFallback && meas.Width(m.Name, 30) <= ColW; }

        static int NameBottom(RadioModel m, ITextMeasurer meas)
        {
            return NameY + (NameOnOneLine(m, meas) ? 40 : Layout.Wrap(m.Name, 24, ColW - 6, 2, meas).Length * 28 + 8);
        }

        static int TextY(RadioModel m, ITextMeasurer meas) { return NameBottom(m, meas) + (m.BusyPhase >= 0 ? 14 : 0); }

        /// <summary>RadioText lines visible at once: two, or one under a two-line name.</summary>
        public static int TextRows(RadioModel m, ITextMeasurer meas) { return TextY(m, meas) <= 100 ? 2 : 1; }

        /// <summary>The whole RadioText, wrapped (at most 64 characters by RDS; the limit is only a guard).</summary>
        public static string[] TextLines(RadioModel m, ITextMeasurer meas) { return Layout.Wrap(m.Text, 18, ColW - 6, 12, meas); }

        static void Station(List<DrawOp> ops, RadioModel m, Palette p, ITextMeasurer meas)
        {
            // Tile with the frequency on it.
            ops.Add(Parts.Panel("tile", m.Variant, p));
            int tx = MediaLayout.CoverX, tw = MediaLayout.CoverPx;
            if (m.FreqValue.Length > 0)
            {
                int fpx = meas.Width(m.FreqValue, 44) <= tw - 16 ? 44 : 36;
                int fw = Math.Min(tw - 8, meas.Width(m.FreqValue, fpx));
                ops.Add(Draw.Txt(tx + (tw - fw) / 2, MediaLayout.CoverY + 40, fw, fpx, fpx == 44 ? "FONT_44R" : "FONT_36R", p.TileFg, m.FreqValue, Align.Center));
                int uw = meas.Width(m.FreqUnit, 18);
                if (uw > 0) ops.Add(Draw.Txt(tx + (tw - uw) / 2, MediaLayout.CoverY + 40 + fpx + 6, uw, 18, "FONT_18R", p.TileFg2, m.FreqUnit, Align.Center));
            }

            Chip(ops, m, p, meas);
            int y = NameY;
            uint nc = Motion.Mix(p.Bg, m.NameIsFallback ? p.Fg2 : p.Fg, m.NameFade);
            if (NameOnOneLine(m, meas)) ops.Add(Draw.Txt(ColX, y, ColW, 30, "FONT_30R", nc, m.Name, Align.Left));
            else
            {
                string[] lines = Layout.Wrap(m.Name, 24, ColW - 6, 2, meas);
                for (int i = 0; i < lines.Length; i++) ops.Add(Draw.Txt(ColX, y - 2 + i * 28, ColW, 24, "FONT_24R", nc, lines[i], Align.Left));
            }
            y = NameBottom(m, meas);
            if (m.BusyPhase >= 0) Parts.Dots(ops, p, ColX + 21, y, m.BusyPhase, Parts.Accent(m.Variant, p));
            if (m.Text.Length > 0)
            {
                string[] lines = TextLines(m, meas);
                y = TextY(m, meas);
                for (int i = 0; i < TextRows(m, meas) && m.TextOffset + i < lines.Length; i++)
                {
                    uint tc = Motion.Mix(p.Bg, p.Fg2, i >= m.TextFadeFrom ? m.TextFade : 1000);
                    ops.Add(Draw.Txt(ColX, y + i * 22, ColW, 18, "FONT_18R", tc, lines[m.TextOffset + i], Align.Left));
                }
            }
            if (m.PtyLabel.Length > 0)
                ops.Add(Draw.Txt(ColX, 154, ColW, 16, "FONT_16R", Parts.Accent(m.Variant, p), Layout.Fit(m.PtyLabel.ToUpper(System.Globalization.CultureInfo.InvariantCulture), 16, ColW, meas), Align.Left));

            // Control bar: seek buttons and presets.
            string off = (m.Allowed & CommandKind.Seek) != 0 ? "" : "_off";
            int cy = Bar + (H - Bar) / 2;
            ops.Add(Draw.Img("btn_seekdn" + off + p.Suffix, SeekDnX, cy - SeekPx / 2, SeekPx, SeekPx));
            ops.Add(Draw.Img("btn_seekup" + off + p.Suffix, SeekUpX, cy - SeekPx / 2, SeekPx, SeekPx));
            if (m.PresetsNote.Length > 0)
            {
                int pw = RadioDisplay.PresetSlots * PresetW;
                ops.Add(Draw.Txt(PresetX, cy - 9, pw, 16, "FONT_16R", p.Dim, Layout.Fit(m.PresetsNote, 16, pw, meas), Align.Center));
                return;
            }
            for (int i = 0; i < m.PresetLabels.Length; i++)
            {
                int sx = PresetX + i * PresetW;
                if (i > 0) ops.Add(Draw.Line(sx, Bar + 14, sx, H - 14, p.BarLine));
                bool sel = i == m.PresetSelected;
                if (m.PresetLabels[i] == "—") { ops.Add(Draw.Rect(sx + PresetW / 2 - 7, cy - 3, 14, 2, p.Dim)); continue; }   // empty slot
                // A name too long for the slot ("RTL102.5") reads better as its frequency than cut ("RTL10…").
                string label = m.PresetLabels[i];
                if (meas.Width(label, 16) > PresetW - 8 && i < m.PresetFreqs.Length && m.PresetFreqs[i].Length > 0) label = m.PresetFreqs[i];
                label = Layout.Fit(label, 16, PresetW - 8, meas);
                int lw = meas.Width(label, 16);
                ops.Add(Draw.Txt(sx + (PresetW - lw) / 2, cy - 11, lw, 16, "FONT_16R", sel ? p.Fg : p.Fg2, label, Align.Center));
                if (sel) ops.Add(Draw.Rect(sx + PresetW / 2 - 14, cy + 11, 28, 3, Parts.Accent(m.Variant, p)));
            }
        }
    }
}
