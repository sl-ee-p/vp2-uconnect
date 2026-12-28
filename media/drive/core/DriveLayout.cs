// The driving data screen's look: draft A "Cofano", chosen by the owner on 2026-12-26 (docs/65 §2.4), with the G circle where the Media screen has its
// round button (§2.8). Everything is centred on the screen's middle. The background with the circle's rings is the only image; bar, trail and dot are drawn,
// so a new value costs no upload. A rectangle or line costs the unit about 1 ms.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace Drive.Core
{
    public static class DriveLayout
    {
        public const int Width = 400, Height = 240;
        /// <summary>The circle in the background image (media/drive/build.sh), and what its rim stands for.</summary>
        public const int CircleX = 200, CircleY = 188, CircleR = 34;
        public const double CircleG = 0.8;
        const int BarX = 129, BarY = 94, BlockW = 6, BlockStep = 8, BlockH = 14;

        /// <summary>The numbers outside the rim: up, right, down, left.</summary>
        static readonly int[] RimX = { CircleX - 20, CircleX + CircleR + 5, CircleX - 20, CircleX - CircleR - 45 }, RimY = { 137, CircleY - 8, 223, CircleY - 8 };

        /// <summary>The colour of the circle's ground: the trail fades into it. The same as in media/drive/build.sh (tested).</summary>
        public static uint Ground(bool night) { return night ? 0xFF16060A : 0xFFF4F4F7; }
        static uint Lit(bool night) { return night ? 0xFFFF4B55 : 0xFFC8102E; }
        static uint Off(bool night) { return night ? 0xFF4A1A22 : 0xFFD3D3D9; }
        static uint Peak(bool night) { return night ? 0xFFFFC857 : 0xFF7A4600; }

        public static List<DrawOp> Render(DriveModel m, ITextMeasurer meas)
        {
            List<DrawOp> ops = new List<DrawOp>();
            CofanoColors c = CofanoColors.For(m.Night);
            bool list = m.Page == DrivePage.Drives, health = m.Page == DrivePage.Health && m.Message.Length == 0;
            ops.Add(Draw.Img((m.Page == DrivePage.Live ? "dr_background" : list ? "dr_list" : health ? "dr_health" : "dr_plain") + c.Suffix, 0, 0, Width, Height));
            for (int i = 0; i < m.Count; i++) ops.Add(Draw.Rect(16 + 12 * i, 18, 6, 6, i == (int)m.Page ? c.Main : c.Idle));       // which page: across from the clock
            if (m.Clock.Length > 0) ops.Add(Draw.Txt(304, 11, 80, 22, "FONT_22R", c.Main, m.Clock, Align.Right));
            if (m.Manual && (m.Page == DrivePage.Live || m.Page == DrivePage.Engine))
            {
                ops.Add(Draw.Rect(360, 40, 24, 22, 0xFFC8102E));
                ops.Add(Draw.Txt(360, 42, 24, 18, "FONT_18R", 0xFFFFFFFF, "M", Align.Center));
            }
            if (list) { Drives(ops, m, c, meas); return ops; }
            if (health) { Health(ops, m, c); return ops; }
            if (m.Message.Length > 0)
            {
                Lines(ops, m.Message, 24, 24, 180, c.Main, meas);
                Lines(ops, m.MessageSub, 16, 86, 146, c.Second, meas);
                return ops;
            }

            ops.Add(Draw.Txt(120, 3, 160, 20, "FONT_20R", c.Quiet, m.Label, Align.Center));
            // Centred without the sign, so that the digits stay where they are when the car starts to brake.
            bool minus = m.Value.Length > 1 && m.Value[0] == '-' && m.Value != DriveEngine.None;
            string digits = minus ? m.Value.Substring(1) : m.Value;
            int w = meas.Width(digits, 62), x = (Width - w) / 2;
            if (minus) ops.Add(Draw.Txt(x - meas.Width("-", 62) - 2, 26, meas.Width("-", 62), 62, "FONT_62R", c.Main, "-", Align.Left));
            ops.Add(Draw.Txt(x, 26, w, 62, "FONT_62R", c.Main, digits, Align.Left));
            if (m.Page == DrivePage.Trip) { Trip(ops, m, c); return ops; }
            for (int i = 0; i < DriveEngine.Blocks; i++)
                ops.Add(Draw.Rect(BarX + i * BlockStep, BarY, BlockW, BlockH, i == m.PeakBlock ? Peak(m.Night) : i >= m.Lit ? Off(m.Night) : m.Braking ? c.Second : Lit(m.Night)));
            if (m.Peak.Length > 0) ops.Add(Draw.Txt(140, 112, 120, 18, "FONT_18R", Peak(m.Night), m.Peak, Align.Center));

            if (m.Page == DrivePage.Sprint || m.Page == DrivePage.Engine || m.Page == DrivePage.Pull)
            {
                if (m.Under.Length > 0) ops.Add(Draw.Txt(100, 143, 200, 16, "FONT_16R", m.Cold ? c.Cold : c.Second, m.Under, Align.Center));
                for (int i = 0; m.Page == DrivePage.Pull && i < m.SmallValues.Length; i++) Small(ops, 50 + 100 * i, 96, m.SmallValues[i], m.SmallLabels[i], i % 2 == 1 ? Peak(m.Night) : c.Main, c);
                if (m.Page == DrivePage.Pull) return ops;
                for (int i = 0; i < m.SmallValues.Length; i++) Small(ops, 68 + 132 * i, 132, m.SmallValues[i], m.SmallLabels[i], i == 2 ? Peak(m.Night) : i == 1 && m.Cold ? c.Cold : c.Main, c);
                return ops;
            }
            for (int i = 0; i < m.SmallValues.Length; i++)
            {
                int cx = 68 + 264 * i;
                ops.Add(Draw.Txt(cx - 60, 166, 120, 34, "FONT_34R", c.Main, m.SmallValues[i], Align.Center));
                ops.Add(Draw.Txt(cx - 64, 204, 128, 16, "FONT_16R", c.Quiet, m.SmallLabels[i], Align.Center));
            }
            Marble(ops, m, c);
            for (int i = 0; i < m.Rim.Length; i++)
                ops.Add(Draw.Txt(RimX[i], RimY[i], 40, 16, "FONT_16R", m.RimMax[i] ? Peak(m.Night) : c.Main, m.Rim[i], i == 1 ? Align.Left : i == 3 ? Align.Right : Align.Center));
            return ops;
        }

        static void Small(List<DrawOp> ops, int cx, int w, string value, string label, uint color, CofanoColors c)
        {
            ops.Add(Draw.Txt(cx - w / 2, 172, w, 34, "FONT_34R", color, value, Align.Center));
            ops.Add(Draw.Txt(cx - w / 2, 210, w, 16, "FONT_16R", c.Quiet, label, Align.Center));
        }

        static void Trip(List<DrawOp> ops, DriveModel m, CofanoColors c)
        {
            if (m.Under.Length > 0) ops.Add(Draw.Txt(130, 88, 140, 22, "FONT_22R", c.Main, m.Under, Align.Center));
            if (m.Under2.Length > 0) ops.Add(Draw.Txt(135, 113, 130, 16, "FONT_16R", c.Quiet, m.Under2, Align.Center));
            for (int i = 0; i < m.SmallValues.Length; i++) Small(ops, 50 + 100 * i, 96, m.SmallValues[i], m.SmallLabels[i], i == 0 ? c.Main : Peak(m.Night), c);     // yellow: the most, as on the live page
        }

        /// <summary>The car from above in the middle, three values on each side. What is open lies as a patch over the closed car, in the order of media/drive/health/make.js.</summary>
        static void Health(List<DrawOp> ops, DriveModel m, CofanoColors c)
        {
            if ((m.Open & CarHealth.Boot) != 0) Patch(ops, "boot", c);
            if (m.Bonnet) Patch(ops, "bonnet", c);
            Side(ops, m.Open & (CarHealth.FrontLeft | CarHealth.RearLeft), CarHealth.FrontLeft, CarHealth.RearLeft, "fl", "rl", "left", c);
            Side(ops, m.Open & (CarHealth.FrontRight | CarHealth.RearRight), CarHealth.FrontRight, CarHealth.RearRight, "fr", "rr", "right", c);
            // The boot and an open rear door meet in a corner that both patches cover: a small picture of its own.
            if ((m.Open & CarHealth.Boot) != 0 && (m.Open & CarHealth.RearLeft) != 0) Patch(ops, "boot_left", c);
            if ((m.Open & CarHealth.Boot) != 0 && (m.Open & CarHealth.RearRight) != 0) Patch(ops, "boot_right", c);
            for (int i = 0; i < m.SmallValues.Length; i++)
            {
                bool right = i >= 3;
                int x = right ? 264 : 16, y = 54 + 56 * (i % 3);
                ops.Add(Draw.Txt(x, y, 120, 16, "FONT_16R", c.Quiet, m.SmallLabels[i], right ? Align.Right : Align.Left));
                ops.Add(Draw.Txt(x, y + 18, 120, 20, "FONT_20R", i < m.Care.Length && m.Care[i] ? Peak(m.Night) : i == 4 && m.Cold ? c.Cold : c.Main, m.SmallValues[i], right ? Align.Right : Align.Left));
            }
        }

        static void Side(List<DrawOp> ops, int open, int front, int rear, string one, string other, string both, CofanoColors c)
        {
            if (open != 0) Patch(ops, open == front ? one : open == rear ? other : both, c);
        }

        static void Patch(List<DrawOp> ops, string name, CofanoColors c)
        {
            int i = Array.IndexOf(HealthPictures.Name, name);
            ops.Add(Draw.Img("dr_health_" + name + c.Suffix, HealthPictures.X[i], HealthPictures.Y[i], HealthPictures.W[i], HealthPictures.H[i]));
        }

        /// <summary>The right edges of the columns; the first one stands at the left.</summary>
        static readonly int[] Column = { 150, 208, 266, 328, 384 };

        static void Drives(List<DrawOp> ops, DriveModel m, CofanoColors c, ITextMeasurer meas)
        {
            ops.Add(Draw.Txt(120, 8, 160, 20, "FONT_20R", c.Quiet, m.Label, Align.Center));
            if (m.Message.Length > 0) { ops.Add(Draw.Txt(20, 116, 360, 24, "FONT_24R", c.Second, m.Message, Align.Center)); return; }
            for (int k = 1; k < Column.Length; k++) ops.Add(Draw.Txt(Column[k] - 56, 46, 56, 16, "FONT_16R", c.Quiet, m.SmallLabels[k], Align.Right));
            for (int i = 0; i < m.Rows.Length; i++)
            {
                int y = 74 + 32 * i;
                ops.Add(Draw.Txt(16, y, Column[0] - 16, 22, "FONT_22R", c.Second, m.Rows[i][0], Align.Left));
                for (int k = 1; k < Column.Length; k++) ops.Add(Draw.Txt(Column[k] - 56, y, 56, 22, "FONT_22R", c.Main, m.Rows[i][k], Align.Right));
            }
        }

        static void Lines(List<DrawOp> ops, string text, int px, int y, int width, uint color, ITextMeasurer meas)
        {
            string[] lines = Layout.Wrap(text, px, width, 2, meas);
            for (int i = 0; i < lines.Length; i++) ops.Add(Draw.Txt((Width - width) / 2, y + (px + 4) * i, width, px, "FONT_" + px.ToString() + "R", color, lines[i], Align.Center));
        }

        /// <summary>The trail, paler the older it is, and the dot at its end.</summary>
        static void Marble(List<DrawOp> ops, DriveModel m, CofanoColors c)
        {
            int n = m.Trail.Length / 2, full = DriveEngine.TrailMs / DriveEngine.PointMs;
            if (n == 0) return;
            int x, y, x0, y0;
            At(m, 0, out x0, out y0);
            for (int i = 1; i < n; i++, x0 = x, y0 = y)
            {
                At(m, i, out x, out y);
                if (x == x0 && y == y0) continue;
                DrawOp l = Draw.Line(x0, y0, x, y, Motion.Mix(Ground(m.Night), Lit(m.Night), 1000 - 900 * (n - 1 - i) / full));
                l.LineW = 2;
                ops.Add(l);
            }
            At(m, n - 1, out x, out y);
            ops.Add(Draw.Rect(x - 4, y - 2, 8, 4, c.Main));
            ops.Add(Draw.Rect(x - 2, y - 4, 4, 8, c.Main));
            ops.Add(Draw.Rect(x - 3, y - 3, 6, 6, c.Main));
        }

        /// <summary>Where point i is on the screen. Beyond the rim it runs along the rim.</summary>
        static void At(DriveModel m, int i, out int x, out int y)
        {
            double gx = m.Trail[2 * i], gy = m.Trail[2 * i + 1], g = Math.Sqrt(gx * gx + gy * gy), room = CircleR - 4;
            double k = g > CircleG ? room / g : room / CircleG;
            x = CircleX + (int)Math.Round(gx * k);
            y = CircleY + (int)Math.Round(gy * k);
        }
    }
}
