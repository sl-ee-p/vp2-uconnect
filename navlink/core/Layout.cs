// NavLink 400x240 layout (docs/22). Emits a draw list restricted to what the
// 12.x Continental GraphicsContext offers (FillRectangle, DrawImage, DrawString,
// DrawLine): no polygons, no alpha, no scaling of images. A thin adapter on the
// unit (not written) would replay it; off-device the mock-up renderer does.
using System;
using System.Collections.Generic;

namespace NavLink.Core
{
    public enum DrawKind { Rect, Image, Text, Line }
    public enum Align { Left, Center, Right }

    public sealed class DrawOp
    {
        public DrawKind Kind;
        public int X, Y, W, H;       // Line: (X,Y)-(W,H) are the two end points
        public uint Color;           // 0xAARRGGBB (alpha always FF)
        public int LineW;            // Line: thickness in pixels, 0 = 1
        public string Font = "";     // Text: FONT_xxR name from the 12.x GUI enum
        public int FontPx;           // Text: assumed pixel size (INFERRED from the name)
        public string Text = "";
        public Align Align;
        public string Image = "";    // Image: file stem, e.g. "right_d"
    }

    public interface ITextMeasurer
    {
        int Width(string text, int fontPx);
    }

    /// <summary>Conservative width estimate (condensed sans). Real metrics come from
    /// the device font; the mock-up renderer reports any overflow against real glyphs.</summary>
    public sealed class ApproxMeasurer : ITextMeasurer
    {
        public int Width(string text, int px)
        {
            double em = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= 0xDC00 && c <= 0xDFFF) continue;               // low surrogate: counted with the high one
                if (c >= '0' && c <= '9') em += 0.58;
                else if (c == ' ') em += 0.29;
                else if ("iljtfrI.,:;'|!()’".IndexOf(c) >= 0) em += 0.33;
                else if ("mwMW".IndexOf(c) >= 0) em += 0.84;
                else if (c >= 'A' && c <= 'Z') em += 0.66;
                else if (c >= 0xD800 && c <= 0xDBFF) em += 1.0;
                else em += 0.54;
            }
            return (int)Math.Ceiling(em * px * 1.04);
        }
    }

    public sealed class Theme
    {
        public uint Bg, Fg, Fg2, Dim, Bar, Accent, Track;
        public string Suffix;   // icon variant suffix: d / n

        public static readonly Theme Day = Make(0xFFF2F2EE, 0xFF101010, 0xFF505050, 0xFF9C9C9C, 0xFFDCDCD6, 0xFFC86400, 0xFFC4C4BE, "d");
        public static readonly Theme Night = Make(0xFF000000, 0xFFFFFFFF, 0xFFB0B0B0, 0xFF5E5E5E, 0xFF1A1A1A, 0xFFFFA820, 0xFF3A3A3A, "n");

        static Theme Make(uint bg, uint fg, uint fg2, uint dim, uint bar, uint accent, uint track, string suffix)
        {
            Theme t = new Theme();
            t.Bg = bg; t.Fg = fg; t.Fg2 = fg2; t.Dim = dim; t.Bar = bar; t.Accent = accent; t.Track = track; t.Suffix = suffix;
            return t;
        }
    }

    public static class Layout
    {
        public const int Width = 400, Height = 240;
        public const int BarH = 44, BarY = Height - BarH;
        public const int IconPx = 120, StatusIconPx = 96, LinkIconPx = 28, LimitPx = 44;
        public const uint Amber = 0xFFE0A000;

        public static List<DrawOp> Render(DisplayModel m, ITextMeasurer meas)
        {
            List<DrawOp> ops = new List<DrawOp>();
            Theme t = m.Night ? Theme.Night : Theme.Day;
            ops.Add(Rect(0, 0, Width, Height, t.Bg));
            if (m.Kind == ScreenKind.Guidance) Guidance(ops, m, t, meas);
            else StatusScreen(ops, m, t, meas);
            return ops;
        }

        static void Guidance(List<DrawOp> ops, DisplayModel m, Theme t, ITextMeasurer meas)
        {
            uint fg = m.Dimmed ? t.Dim : t.Fg;
            string v = m.Dimmed ? "x" : "";
            // Left panel: manoeuvre arrow, optional speed-limit sign.
            ops.Add(Img(m.IconKey + "_" + t.Suffix + v, 20, 22, IconPx, IconPx));
            if (m.LimitKmh > 0)
            {
                ops.Add(Img("limit", 8, BarY - LimitPx - 6, LimitPx, LimitPx));
                string lim = m.LimitKmh.ToString();
                int px = lim.Length >= 3 ? 16 : 20;
                ops.Add(Txt(8, BarY - LimitPx - 6 + (LimitPx - px) / 2, LimitPx, px, FontFor(px), 0xFF000000, lim, Align.Center));
            }

            // Right panel: distance (value + unit), proximity bar, road name.
            const int rx = 168, rw = Width - rx - 8;
            uint distColor = m.Approaching && !m.Dimmed ? t.Accent : fg;
            int vw = meas.Width(m.DistValue, 76);
            ops.Add(Txt(rx, 10, vw, 76, "FONT_76R", distColor, m.DistValue, Align.Left));
            ops.Add(Txt(rx + vw + 6, 10 + 76 - 32 - 4, rw - vw - 6, 32, "FONT_32R", distColor, m.DistUnit, Align.Left));
            if (m.Approaching && m.ProximityPermille >= 0)
            {
                ops.Add(Rect(rx, 98, rw, 8, t.Track));
                int fill = rw * Math.Min(1000, Math.Max(0, m.ProximityPermille)) / 1000;
                if (fill > 0) ops.Add(Rect(rx, 98, fill, 8, m.Dimmed ? t.Dim : t.Accent));
            }
            string[] lines = Wrap(m.Road, 28, rw, 2, meas);
            for (int i = 0; i < lines.Length; i++)
                ops.Add(Txt(rx, 110 + i * 34, rw, 28, "FONT_28R", fg, lines[i], Align.Left));
            if (m.CurRoad.Length > 0)
                ops.Add(Txt(rx, 176, rw, 18, "FONT_18R", t.Fg2, Fit(m.CurRoad, 18, rw, meas), Align.Left));

            // Bottom bar: ETA, remaining time, remaining distance (if it fits) or stale note, link.
            ops.Add(Rect(0, BarY, Width, BarH, t.Bar));
            ops.Add(Line(0, BarY, Width - 1, BarY, t.Track));
            int x = 10;
            string label = m.EtaLabel;
            int lw = meas.Width(label, 16);
            ops.Add(Txt(x, BarY + 14, lw, 16, "FONT_16R", t.Fg2, label, Align.Left));
            x += lw + 6;
            int ew = meas.Width(m.Eta, 30);
            ops.Add(Txt(x, BarY + 7, ew, 30, "FONT_30R", fg, m.Eta, Align.Left));
            x += ew + 18;
            int right = Width - LinkIconPx - 14;
            if (m.StaleNote.Length > 0)
            {
                ops.Add(Txt(x, BarY + 11, right - x, 22, "FONT_22R", Amber, Fit(m.StaleNote, 22, right - x, meas), Align.Left));
            }
            else
            {
                int tw = meas.Width(m.RemTime, 26);
                ops.Add(Txt(x, BarY + 9, tw, 26, "FONT_26R", fg, m.RemTime, Align.Left));
                x += tw + 16;
                int dw = meas.Width(m.RemDist, 26);
                if (x + dw <= right) ops.Add(Txt(right - dw, BarY + 9, dw, 26, "FONT_26R", t.Fg2, m.RemDist, Align.Right));
            }
            LinkIcon(ops, m, Width - LinkIconPx - 8, BarY + (BarH - LinkIconPx) / 2);
        }

        static void StatusScreen(List<DrawOp> ops, DisplayModel m, Theme t, ITextMeasurer meas)
        {
            uint fg = m.Dimmed ? t.Dim : t.Fg;
            string v = m.Dimmed ? "x" : "";
            ops.Add(Img(m.IconKey + "_" + t.Suffix + v, (Width - StatusIconPx) / 2, 22, StatusIconPx, StatusIconPx));
            int px = 32;
            while (px > 24 && meas.Width(m.Title, px) > Width - 24) px -= 2;
            ops.Add(Txt(12, 130, Width - 24, px, FontFor(px), fg, Fit(m.Title, px, Width - 24, meas), Align.Center));
            if (m.Subtitle.Length > 0)
                ops.Add(Txt(12, 172, Width - 24, 22, "FONT_22R", t.Fg2, Fit(m.Subtitle, 22, Width - 24, meas), Align.Center));
            if (m.StaleNote.Length > 0)
                ops.Add(Txt(12, 206, Width - 24, 20, "FONT_20R", Amber, m.StaleNote, Align.Center));
            LinkIcon(ops, m, Width - LinkIconPx - 8, 8);
        }

        static void LinkIcon(List<DrawOp> ops, DisplayModel m, int x, int y)
        {
            string k = m.Indicator == LinkIndicator.Ok ? "link_ok" : m.Indicator == LinkIndicator.Stale ? "link_stale"
                : m.Indicator == LinkIndicator.Lost ? "link_lost" : "link_off";
            ops.Add(Img(k, x, y, LinkIconPx, LinkIconPx));
        }

        /// <summary>Nearest available FONT_xxR at or below px (12.x enum list).</summary>
        public static string FontFor(int px)
        {
            int[] sizes = { 14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 34, 36, 38, 40, 44, 46, 48, 50, 52, 60, 62, 76, 118 };
            int best = sizes[0];
            for (int i = 0; i < sizes.Length; i++) if (sizes[i] <= px) best = sizes[i];
            return "FONT_" + best + "R";
        }

        /// <summary>Truncate with an ellipsis so the text fits maxW.</summary>
        public static string Fit(string s, int px, int maxW, ITextMeasurer meas)
        {
            if (meas.Width(s, px) <= maxW) return s;
            int n = s.Length;
            while (n > 0)
            {
                n--;
                if (n > 0 && s[n - 1] >= 0xD800 && s[n - 1] <= 0xDBFF) n--;   // never split a pair
                string c = s.Substring(0, n).TrimEnd() + "…";
                if (meas.Width(c, px) <= maxW) return c;
            }
            return "…";
        }

        /// <summary>Word-wrap into at most maxLines; the last line is ellipsised.</summary>
        public static string[] Wrap(string s, int px, int maxW, int maxLines, ITextMeasurer meas)
        {
            List<string> lines = new List<string>();
            if (s == null || s.Length == 0) return lines.ToArray();
            string[] words = s.Split(' ');
            string cur = "";
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (w.Length == 0) continue;
                string cand = cur.Length == 0 ? w : cur + " " + w;
                // On the last allowed line everything left is collected and ellipsised.
                if (lines.Count == maxLines - 1 || cur.Length == 0 || meas.Width(cand, px) <= maxW) { cur = cand; continue; }
                lines.Add(Fit(cur, px, maxW, meas));
                cur = w;
            }
            if (cur.Length > 0) lines.Add(Fit(cur, px, maxW, meas));
            return lines.ToArray();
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
