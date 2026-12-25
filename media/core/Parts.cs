// What the Media and the Radio screen share (docs/59 §5): draw-op shorthands, the background with the clock, the status screen,
// the busy dots, and how a colour variant names its images. C# 2.0.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    internal static class Draw
    {
        public static DrawOp Rect(int x, int y, int w, int h, uint c)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Rect; o.X = x; o.Y = y; o.W = w; o.H = h; o.Color = c; return o;
        }

        public static DrawOp Line(int x1, int y1, int x2, int y2, uint c)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Line; o.X = x1; o.Y = y1; o.W = x2; o.H = y2; o.Color = c; return o;
        }

        public static DrawOp Img(string key, int x, int y, int w, int h)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Image; o.Image = key; o.X = x; o.Y = y; o.W = w; o.H = h; return o;
        }

        public static DrawOp Txt(int x, int y, int w, int px, string font, uint c, string text, Align a)
        {
            DrawOp o = new DrawOp(); o.Kind = DrawKind.Text; o.X = x; o.Y = y; o.W = w; o.H = px; o.FontPx = px;
            o.Font = font; o.Color = c; o.Text = text; o.Align = a; return o;
        }
    }

    internal static class Parts
    {
        /// <summary>Image name part of a colour variant: "" neutral, "_v3" for tint 3.</summary>
        public static string Sfx(int variant) { return MediaLayout.Ambient && variant >= 0 ? "_v" + variant.ToString() : ""; }

        public static uint Accent(int variant, Palette p) { return p.AccentFor(MediaLayout.Ambient ? variant : -1); }

        /// <summary>The accent for small text: a quarter towards the text colour, so it reads on every glow (4.5:1, tested).</summary>
        public static uint AccentText(int variant, Palette p) { return Motion.Mix(Accent(variant, p), p.Fg, 250); }

        /// <summary>Panel at the left (cover, station tile): the variant's image, or the "_none" one.</summary>
        public static DrawOp Panel(string stem, int variant, Palette p)
        {
            string sfx = Sfx(variant);
            return Draw.Img(stem + (sfx.Length > 0 ? sfx : "_none") + p.Suffix, MediaLayout.CoverX, MediaLayout.CoverY, MediaLayout.CoverPx, MediaLayout.CoverPx);
        }

        /// <summary>Background and clock. main: the screen with the control bar in the variant's colour; else a status screen in
        /// its icon's tone.</summary>
        public static void Backdrop(List<DrawOp> ops, Palette p, bool main, int variant, string messageIcon, string clock, ITextMeasurer meas)
        {
            const int w = MediaLayout.Width, h = MediaLayout.Height, bar = MediaLayout.BarTop;
            if (MediaLayout.Flat)
            {
                ops.Add(Draw.Rect(0, 0, w, h, p.Bg));
                if (main) { ops.Add(Draw.Rect(0, bar, w, h - bar, p.Bar)); ops.Add(Draw.Line(0, bar, w - 1, bar, p.BarLine)); }
            }
            else ops.Add(Draw.Img((main ? "bg_track" + Sfx(variant) : "bg_msg_" + MediaColors.ToneOf(messageIcon)) + p.Suffix, 0, 0, w, h));
            if (clock.Length == 0) return;
            int cw = meas.Width(clock, 16);
            ops.Add(Draw.Txt((w - cw) / 2, 6, cw, 16, "FONT_16R", p.Dim, clock, Align.Center));
        }

        /// <summary>Status screen (Media and Radio): a large haloed icon in the screen's tone, the message, a hint line,
        /// and three animated dots while something is being read (busyPhase 0..2; -1 none). No source chip: the icon says it.</summary>
        public static void Status(List<DrawOp> ops, Palette p, string icon, string title, string sub, int busyPhase, ITextMeasurer meas)
        {
            if (icon.Length > 0) ops.Add(Draw.Img(icon + p.Suffix, MediaLayout.MsgIconX, MediaLayout.MsgIconY, MediaLayout.MsgIconPx, MediaLayout.MsgIconPx));
            string[] lines = Layout.Wrap(title, 26, MediaLayout.Width - 40, 2, meas);
            int y = MediaLayout.MsgTitleY;
            for (int i = 0; i < lines.Length; i++) ops.Add(Draw.Txt(20, y + i * 30, MediaLayout.Width - 40, 26, "FONT_26R", p.Fg, lines[i], Align.Center));
            y += lines.Length * 30 + 4;
            if (sub.Length > 0 && y + 18 <= MediaLayout.Height)
            {
                ops.Add(Draw.Txt(20, y, MediaLayout.Width - 40, 18, "FONT_18R", p.Fg2, Layout.Fit(sub, 18, MediaLayout.Width - 40, meas), Align.Center));
                y += 26;
            }
            if (busyPhase >= 0) Dots(ops, p, MediaLayout.Width / 2, Math.Min(y + 6, MediaLayout.Height - 12), busyPhase, p.ToneColor(MediaColors.ToneOf(icon)));
        }

        /// <summary>Three 6 px dots centred on cx; the one at `phase` lit in the accent, the others dim.</summary>
        public static void Dots(List<DrawOp> ops, Palette p, int cx, int y, int phase, uint accent)
        {
            for (int i = 0; i < 3; i++) ops.Add(Draw.Rect(cx - 21 + i * 15, y, 6, 6, i == phase % 3 ? accent : p.Track));
        }
    }
}
