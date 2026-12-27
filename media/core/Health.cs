// Keeping the app honest over a long drive (docs/59 §8). Pure logic, C# 2.0.
//   Heartbeat   - has the worker made a turn lately? A factory call that hangs must not leave an old song on the screen.
//   LogGate     - a failure that repeats several times a second must not write to the unit's flash each time.
//   ImageBudget - CAFE keeps every drawn image until focus loss and cannot drop a single one (docs/33): the station colours of
//                 the Radio screen (background, tile and buttons each) are admitted up to a limit, then the neutral set is used.
using System;
using System.Collections.Generic;
using NavLink.Core;

namespace Media.Core
{
    public sealed class Heartbeat
    {
        public const int StallMs = 8000;   // the slowest call seen on the unit took 0.24 s (docs/57 R1b)
        private readonly object gate = new object();
        private int last;
        private bool on;

        public void Beat(int tick) { lock (gate) { last = tick; on = true; } }

        /// <summary>The worker ended on purpose: silence is normal.</summary>
        public void Stop() { lock (gate) { on = false; } }

        public bool Stalled(int tick) { lock (gate) { return on && unchecked(tick - last) > StallMs; } }
    }

    public sealed class LogGate
    {
        public const int RepeatMs = 60000, MaxDistinct = 32;
        private sealed class Entry { public int At, Hidden; }

        private readonly Dictionary<string, Entry> seen = new Dictionary<string, Entry>();

        /// <summary>The line to write, or null when the same line was written less than a minute ago.</summary>
        public string Pass(string line, int tick)
        {
            Entry e;
            if (seen.TryGetValue(line, out e))
            {
                if (unchecked(tick - e.At) < RepeatMs) { e.Hidden++; return null; }
                string s = e.Hidden > 0 ? line + " (and " + e.Hidden.ToString() + " more)" : line;
                e.At = tick;
                e.Hidden = 0;
                return s;
            }
            if (seen.Count >= MaxDistinct) seen.Clear();
            e = new Entry();
            e.At = tick;
            seen[line] = e;
            return line;
        }
    }

    /// <summary>Log lines wait here and go to the unit's flash together: opening and closing the file took about 35 ms a line on the unit, 0.7 s
    /// of the start (2026-12-25). At most HoldMs or MaxLines can be lost if the process dies.</summary>
    public sealed class LineBuffer
    {
        public const int HoldMs = 2000, MaxLines = 40;
        private readonly List<string> lines = new List<string>();
        private int since;

        /// <summary>True: write them now.</summary>
        public bool Add(string line, int tick)
        {
            if (lines.Count == 0) since = tick;
            lines.Add(line);
            return lines.Count >= MaxLines;
        }

        public bool Due(int tick) { return lines.Count > 0 && unchecked(tick - since) >= HoldMs; }

        /// <summary>All of them, and the buffer is empty again.</summary>
        public string[] Take()
        {
            string[] l = lines.ToArray();
            lines.Clear();
            return l;
        }
    }

    /// <summary>Count, mean and maximum of a duration, for one line in the log.</summary>
    public sealed class Meter
    {
        private int n, sum, max;
        public int Count { get { return n; } }
        public void Add(int v) { n++; sum += v; if (v > max) max = v; }
        public void Reset() { n = sum = max = 0; }
        public override string ToString() { return n == 0 ? "-" : (sum / n).ToString() + "/" + max.ToString(); }
    }

    public sealed class ImageBudget
    {
        /// <summary>The HMI keeps 50 images and 5 MB for the app; a new one then replaces the ones not drawn for the longest time (GetCacheSize and
        /// the cache in HS_VP2HMI.DLL 0x1012fcb0, 0x101002a4, STATIC). So one picture must stay far below it, or every repaint sends images again.</summary>
        public const int HmiSlots = 50, HmiBytes = 0x500000;

        /// <summary>For images beyond the neutral set, at 4 bytes a pixel (the worst CAFE format, docs/33): about five album
        /// colours. To be set again from the unit's memory readings (docs/59 A2/A4).</summary>
        public const int MaxOptionalBytes = 2500000;

        /// <summary>What the design itself may grow to (media/tests/BudgetTests.cs): the fullest single picture, and all neutral
        /// images of both themes, which are always drawable.</summary>
        public const int MaxImagesAtOnce = 11, MaxBytesAtOnce = 520000, MaxNeutralBytes = 3900000;

        public const int MaxTotalBytes = MaxNeutralBytes + MaxOptionalBytes;

        private readonly Dictionary<string, int> drawn = new Dictionary<string, int>();
        private int optional, total;

        public int Images { get { return drawn.Count; } }
        public int OptionalBytes { get { return optional; } }
        public int TotalBytes { get { return total; } }

        /// <summary>Focus lost: CAFE has dropped everything.</summary>
        public void Reset() { drawn.Clear(); optional = total = 0; }

        static bool Optional(string image) { return image.IndexOf("_v") > 0; }

        /// <summary>Count a draw list's images; false (nothing counted) when its new optional ones exceed the limit.</summary>
        public bool Admit(List<DrawOp> ops)
        {
            int extra = 0;
            for (int i = 0; i < ops.Count; i++)
            {
                if (ops[i].Kind != DrawKind.Image || drawn.ContainsKey(ops[i].Image)) continue;
                if (Optional(ops[i].Image)) extra += Bytes(ops[i]);
            }
            if (extra > 0 && optional + extra > MaxOptionalBytes) return false;
            for (int i = 0; i < ops.Count; i++)
            {
                DrawOp o = ops[i];
                if (o.Kind != DrawKind.Image || drawn.ContainsKey(o.Image)) continue;
                int b = Bytes(o);
                drawn[o.Image] = b;
                total += b;
                if (Optional(o.Image)) optional += b;
            }
            return true;
        }

        static int Bytes(DrawOp o) { return o.W * o.H * 4; }
    }

    /// <summary>Model -> draw list within the image budget. Used by the unit's widget and by the soak tests.</summary>
    public sealed class ScreenPainter
    {
        private readonly ITextMeasurer meas;
        public readonly ImageBudget Budget = new ImageBudget();
        /// <summary>The Media button under the finger.</summary>
        public MediaButton Pressed;
        /// <summary>What the Media screen says about the car.</summary>
        public CarGlance Car = CarGlance.Nothing;

        public ScreenPainter(ITextMeasurer meas) { this.meas = meas; }

        public List<DrawOp> Ops(ScreenFrame f) { return f.Radio != null ? Ops(f.Radio) : Ops(f.Media); }

        public List<DrawOp> Ops(RadioModel m)
        {
            List<DrawOp> ops = RadioLayout.Render(m, meas);
            if (Budget.Admit(ops)) return ops;
            ops = RadioLayout.Render(m.Neutral(), meas);
            Budget.Admit(ops);
            return ops;
        }

        public List<DrawOp> Ops(MediaModel m)
        {
            List<DrawOp> ops = CofanoLayout.Render(m, meas, Pressed, Car);
            Budget.Admit(ops);
            return ops;
        }
    }
}
