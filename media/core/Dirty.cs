// Dirty (docs/59 §12): which part of the screen a new draw list changes. The unit's GUI framework takes a rectangle to repaint, clips all
// drawing to it and copies only that to the display (Screen.RedrawContent, STATIC), so a second that passes costs two short texts
// instead of 96,000 pixels. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    /// <summary>A rectangle; W 0 means empty.</summary>
    public struct Area
    {
        public int X, Y, W, H;

        public Area(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }

        public bool Empty { get { return W <= 0 || H <= 0; } }

        public static Area Whole { get { return new Area(0, 0, CofanoLayout.Width, CofanoLayout.Height); } }

        public bool Meets(Area o) { return !Empty && !o.Empty && X < o.X + o.W && o.X < X + W && Y < o.Y + o.H && o.Y < Y + H; }

        public Area With(Area o)
        {
            if (Empty) return o;
            if (o.Empty) return this;
            int x = Math.Min(X, o.X), y = Math.Min(Y, o.Y);
            return new Area(x, y, Math.Max(X + W, o.X + o.W) - x, Math.Max(Y + H, o.Y + o.H) - y);
        }

        public Area Cut(Area o)
        {
            if (!Meets(o)) return new Area();
            int x = Math.Max(X, o.X), y = Math.Max(Y, o.Y);
            return new Area(x, y, Math.Min(X + W, o.X + o.W) - x, Math.Min(Y + H, o.Y + o.H) - y);
        }

        public override string ToString() { return X.ToString() + "," + Y.ToString() + " " + W.ToString() + "x" + H.ToString(); }
    }

    public static class Dirty
    {
        /// <summary>A text may be drawn a little wider than its box and as tall as its font needs (MediaWidget.Draw).</summary>
        public const int TextSlack = 4;

        /// <summary>The pixels an operation can touch.</summary>
        public static Area Of(DrawOp o)
        {
            if (o.Kind == DrawKind.Line)
                return new Area(Math.Min(o.X, o.W) - o.LineW, Math.Min(o.Y, o.H) - o.LineW, Math.Abs(o.W - o.X) + 1 + 2 * o.LineW, Math.Abs(o.H - o.Y) + 1 + 2 * o.LineW);
            if (o.Kind == DrawKind.Text)
                return o.Text.Length == 0 ? new Area() : new Area(o.X, o.Y, o.W + TextSlack, Math.Max(o.H, o.FontPx * 3 / 2));
            return new Area(o.X, o.Y, o.W, o.H);
        }

        /// <summary>What must be repainted to get from one picture to the next: everything that is in only one of them. before null:
        /// nothing is known about the screen, so all of it.</summary>
        public static Area Between(List<DrawOp> before, List<DrawOp> after)
        {
            if (before == null) return Area.Whole;
            int head = 0, a = before.Count, b = after.Count;
            while (head < a && head < b && Same(before[head], after[head])) head++;
            while (a > head && b > head && Same(before[a - 1], after[b - 1])) { a--; b--; }
            Area r = new Area();
            for (int i = head; i < a; i++) if (!In(before[i], after, head, b)) r = r.With(Of(before[i]));
            for (int i = head; i < b; i++) if (!In(after[i], before, head, a)) r = r.With(Of(after[i]));
            return r.Cut(Area.Whole);
        }

        static bool In(DrawOp o, List<DrawOp> l, int from, int to)
        {
            for (int i = from; i < to; i++) if (Same(o, l[i])) return true;
            return false;
        }

        static bool Same(DrawOp a, DrawOp b)
        {
            return a.Kind == b.Kind && a.X == b.X && a.Y == b.Y && a.W == b.W && a.H == b.H && a.Color == b.Color && a.LineW == b.LineW && a.FontPx == b.FontPx
                && a.Align == b.Align && a.Image == b.Image && a.Text == b.Text && a.Font == b.Font;
        }
    }

    /// <summary>What the widget has on the screen, and what is still to be painted. A repaint that the framework drops (it does while
    /// the focus changes) stays due.</summary>
    public sealed class Canvas
    {
        public const int AgainMs = 500;

        private List<DrawOp> shown;
        private Area due;
        private int askedAt;
        private bool lost = true;

        /// <summary>The latest picture; null before the first.</summary>
        public List<DrawOp> Ops { get { return shown; } }
        public Area Due { get { return due; } }

        /// <summary>Nothing on the screen can be relied on any more: the next picture is painted whole.</summary>
        public void Lost() { lost = true; }

        /// <summary>A new picture. Returns the area to invalidate now; empty: nothing to do.</summary>
        public Area Show(List<DrawOp> ops, int tick)
        {
            due = due.With(Dirty.Between(lost ? null : shown, ops));
            lost = false;
            shown = ops;
            askedAt = tick;
            return due;
        }

        /// <summary>No new picture: is an old request still unanswered?</summary>
        public Area Again(int tick)
        {
            if (due.Empty || unchecked(tick - askedAt) < AgainMs) return new Area();
            askedAt = tick;
            return due;
        }

        /// <summary>Our images are never transparent: the framework drops that (docs/70 §4).</summary>
        static bool Covers(DrawOp o, Area clip)
        {
            return o.Kind == DrawKind.Image && o.X <= clip.X && o.Y <= clip.Y && o.X + o.W >= clip.X + clip.W && o.Y + o.H >= clip.Y + clip.H;
        }

        /// <summary>The operations to draw inside `clip`, which the framework has set.</summary>
        public List<DrawOp> Paint(Area clip)
        {
            List<DrawOp> l = new List<DrawOp>();
            int first = shown == null ? 0 : shown.Count - 1;
            while (first > 0 && !Covers(shown[first], clip)) first--;          // what lies under an image that fills all of `clip` cannot be seen
            for (int i = first; shown != null && i < shown.Count; i++) if (Dirty.Of(shown[i]).Meets(clip)) l.Add(shown[i]);
            if (clip.X <= due.X && clip.Y <= due.Y && clip.X + clip.W >= due.X + due.W && clip.Y + clip.H >= due.Y + due.H) due = new Area();
            return l;
        }
    }
}
