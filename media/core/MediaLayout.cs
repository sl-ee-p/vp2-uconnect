// Media screen 400x240 layout (docs/59). Emits the same draw list as NavLink.Core.Layout (rectangles, lines, PNG images
// at native size, text), restricted to what the 12.x Continental GraphicsContext offers. Icons are file stems; the
// app ships them flattened onto the theme background (PNG alpha is ignored on the unit, docs/03 HelloNav 0.1.0).
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public enum MediaButton { None, Previous, PlayPause, Next }

    public static class MediaLayout
    {
        public const int Width = 400, Height = 240;
        public const int HeadH = 36, CtlY = 196, CtlH = Height - CtlY, CtlIconPx = 32, SrcIconPx = 24, MsgIconPx = 72;
        public const int BarX = 12, BarY = 166, BarW = Width - 2 * BarX, BarH = 6;
        public const uint Amber = 0xFFE0A000;

        /// <summary>Touch zones of the control row: the whole third of the row, so a gloved finger hits it.</summary>
        public static MediaButton Hit(MediaModel m, int x, int y)
        {
            if (m == null || !m.ControlsShown || !m.ControlsEnabled || y < CtlY || y >= Height || x < 0 || x >= Width) return MediaButton.None;
            if (x < Width / 3) return MediaButton.Previous;
            if (x < Width * 2 / 3) return MediaButton.PlayPause;
            return MediaButton.Next;
        }

        public static List<DrawOp> Render(MediaModel m, ITextMeasurer meas)
        {
            List<DrawOp> ops = new List<DrawOp>();
            Theme t = m.Night ? Theme.Night : Theme.Day;
            ops.Add(Rect(0, 0, Width, Height, t.Bg));
            Header(ops, m, t, meas);
            if (m.Kind == MediaScreen.Track) Track(ops, m, t, meas);
            else Message(ops, m, t, meas);
            return ops;
        }

        static void Header(List<DrawOp> ops, MediaModel m, Theme t, ITextMeasurer meas)
        {
            ops.Add(Rect(0, 0, Width, HeadH, t.Bar));
            int x = 10;
            if (m.SourceIcon.Length > 0)
            {
                ops.Add(Img(m.SourceIcon + "_" + t.Suffix, x, (HeadH - SrcIconPx) / 2, SrcIconPx, SrcIconPx));
                x += SrcIconPx + 8;
            }
            int cw = m.Counter.Length > 0 ? meas.Width(m.Counter, 22) : 0;
            if (cw > 0) ops.Add(Txt(Width - 10 - cw, 7, cw, 22, "FONT_22R", t.Fg2, m.Counter, Align.Right));
            int lw = Width - 10 - cw - 12 - x;
            if (m.SourceLabel.Length > 0 && lw > 0) ops.Add(Txt(x, 7, lw, 22, "FONT_22R", t.Fg, Layout.Fit(m.SourceLabel, 22, lw, meas), Align.Left));
        }

        static void Track(List<DrawOp> ops, MediaModel m, Theme t, ITextMeasurer meas)
        {
            const int tx = 12, tw = Width - 24;
            string[] title = Layout.Wrap(m.Title, 32, tw, 1, meas);
            int y = 48;
            if (m.Title.Length > 0 && meas.Width(m.Title, 32) > tw)
            {
                title = Layout.Wrap(m.Title, 26, tw, 2, meas);
                for (int i = 0; i < title.Length; i++) ops.Add(Txt(tx, 44 + i * 30, tw, 26, "FONT_26R", m.TitleIsFallback ? t.Fg2 : t.Fg, title[i], Align.Left));
                y = 44 + title.Length * 30 + 4;
            }
            else if (m.Title.Length > 0)
            {
                ops.Add(Txt(tx, 46, tw, 32, "FONT_32R", m.TitleIsFallback ? t.Fg2 : t.Fg, title[0], Align.Left));
                y = 88;
            }
            if (m.Artist.Length > 0 && y <= 130)
            {
                ops.Add(Txt(tx, y, tw, 24, "FONT_24R", t.Fg2, Layout.Fit(m.Artist, 24, tw, meas), Align.Left));
                y += 30;
            }
            if (m.Album.Length > 0 && y <= 136) ops.Add(Txt(tx, y, tw, 20, "FONT_20R", t.Dim, Layout.Fit(m.Album, 20, tw, meas), Align.Left));

            // Progress bar and times.
            if (m.ProgressPermille >= 0)
            {
                ops.Add(Rect(BarX, BarY, BarW, BarH, t.Track));
                int fill = BarW * Math.Max(0, Math.Min(1000, m.ProgressPermille)) / 1000;
                if (fill > 0) ops.Add(Rect(BarX, BarY, fill, BarH, t.Accent));
            }
            int ty = BarY + BarH + 4;
            if (m.Elapsed.Length > 0) ops.Add(Txt(BarX, ty, 90, 18, "FONT_18R", t.Fg2, m.Elapsed, Align.Left));
            if (m.Remaining.Length > 0)
            {
                int rw = meas.Width(m.Remaining, 18);
                ops.Add(Txt(BarX + BarW - rw, ty, rw, 18, "FONT_18R", t.Fg2, m.Remaining, Align.Right));
            }
            if (m.StateNote.Length > 0)
            {
                int nw = Math.Min(180, meas.Width(m.StateNote, 18));
                ops.Add(Txt((Width - nw) / 2, ty, nw, 18, "FONT_18R", Amber, Layout.Fit(m.StateNote, 18, 180, meas), Align.Center));
            }

            // Control row: previous | play/pause | next. Disabled until the commands are proven (R2): "_off" icons.
            if (!m.ControlsShown) return;
            ops.Add(Line(0, CtlY, Width - 1, CtlY, t.Bar));
            string off = m.ControlsEnabled ? "" : "_off";
            int iy = CtlY + (CtlH - CtlIconPx) / 2;
            ops.Add(Img("ctl_prev" + off + "_" + t.Suffix, Width / 6 - CtlIconPx / 2, iy, CtlIconPx, CtlIconPx));
            ops.Add(Img((m.Playing ? "ctl_pause" : "ctl_play") + off + "_" + t.Suffix, Width / 2 - CtlIconPx / 2, iy, CtlIconPx, CtlIconPx));
            ops.Add(Img("ctl_next" + off + "_" + t.Suffix, Width * 5 / 6 - CtlIconPx / 2, iy, CtlIconPx, CtlIconPx));
            ops.Add(Line(Width / 3, CtlY + 8, Width / 3, Height - 8, t.Bar));
            ops.Add(Line(Width * 2 / 3, CtlY + 8, Width * 2 / 3, Height - 8, t.Bar));
        }

        static void Message(List<DrawOp> ops, MediaModel m, Theme t, ITextMeasurer meas)
        {
            if (m.MessageIcon.Length > 0) ops.Add(Img(m.MessageIcon + "_" + t.Suffix, (Width - MsgIconPx) / 2, HeadH + 16, MsgIconPx, MsgIconPx));
            string[] lines = Layout.Wrap(m.Message, 26, Width - 24, 2, meas);
            int y = HeadH + 16 + MsgIconPx + 14;
            for (int i = 0; i < lines.Length; i++) ops.Add(Txt(12, y + i * 30, Width - 24, 26, "FONT_26R", t.Fg, lines[i], Align.Center));
            y += lines.Length * 30 + 4;
            if (m.MessageSub.Length > 0 && y + 20 <= Height)
                ops.Add(Txt(12, y, Width - 24, 20, "FONT_20R", t.Fg2, Layout.Fit(m.MessageSub, 20, Width - 24, meas), Align.Center));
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
