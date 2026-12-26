// The driving data screen's look: draft A "Cofano", chosen by the owner on 2026-12-26 (docs/65 §2.4). One large value on the bonnet with its bar
// and peak, the others below. The background is the only image; bars are rectangles, so a new value costs no upload.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace Drive.Core
{
    public static class DriveLayout
    {
        public const int Width = 400, Height = 240;
        const int BarX = 129, BarY = 120, BlockW = 6, BlockStep = 8, BlockH = 14;

        static uint Lit(bool night) { return night ? 0xFFFF4B55 : 0xFFC8102E; }
        static uint Off(bool night) { return night ? 0xFF4A1A22 : 0xFFD3D3D9; }
        static uint Peak(bool night) { return night ? 0xFFFFC857 : 0xFF8A5200; }

        public static List<DrawOp> Render(DriveModel m, ITextMeasurer meas)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(m.Night);
            ops.Add(Draw.Img("dr_background" + c.Suffix, 0, 0, Width, Height));
            if (m.Clock.Length > 0) ops.Add(Draw.Txt(304, 11, 80, 22, "FONT_22R", c.Main, m.Clock, Align.Right));
            if (m.Message.Length > 0)
            {
                string[] lines = Layout.Wrap(m.Message, 24, 170, 2, meas);
                for (int i = 0; i < lines.Length; i++) ops.Add(Draw.Txt(115, 54 + 30 * i, 170, 24, "FONT_24R", c.Main, lines[i], Align.Center));
                ops.Add(Draw.Txt(20, 188, 360, 18, "FONT_18R", c.Second, Layout.Fit(m.MessageSub, 18, 360, meas), Align.Center));
                return ops;
            }

            ops.Add(Draw.Txt(120, 14, 160, 20, "FONT_20R", c.Quiet, m.Label, Align.Center));
            // Centred without the sign, so that the digits stay where they are when the car starts to brake.
            bool minus = m.Value.Length > 1 && m.Value[0] == '-' && m.Value != DriveEngine.None;
            string digits = minus ? m.Value.Substring(1) : m.Value;
            int w = meas.Width(digits, 62), x = (Width - w - 6 - meas.Width(m.Unit, 20)) / 2;
            if (minus) ops.Add(Draw.Txt(x - meas.Width("-", 62) - 2, 44, meas.Width("-", 62), 62, "FONT_62R", c.Main, "-", Align.Left));
            ops.Add(Draw.Txt(x, 44, w, 62, "FONT_62R", c.Main, digits, Align.Left));
            ops.Add(Draw.Txt(x + w + 6, 80, 40, 20, "FONT_20R", c.Quiet, m.Unit, Align.Left));
            for (int i = 0; i < DriveEngine.Blocks; i++)
                ops.Add(Draw.Rect(BarX + i * BlockStep, BarY, BlockW, BlockH, i == m.PeakBlock ? Peak(m.Night) : i >= m.Lit ? Off(m.Night) : m.Braking ? c.Second : Lit(m.Night)));
            if (m.Peak.Length > 0) ops.Add(Draw.Txt(140, 143, 120, 18, "FONT_18R", Peak(m.Night), m.Peak, Align.Center));

            int n = m.SmallValues.Length;
            for (int i = 0; i < n; i++)
            {
                int cx = n == 2 ? 110 + 180 * i : 68 + 132 * i;
                ops.Add(Draw.Txt(cx - 60, 172, 120, 34, "FONT_34R", c.Main, m.SmallValues[i], Align.Center));
                ops.Add(Draw.Txt(cx - 64, 210, 128, 16, "FONT_16R", c.Quiet, m.SmallLabels[i], Align.Center));
            }
            return ops;
        }
    }
}
