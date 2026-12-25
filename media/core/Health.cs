// Keeping the app honest over a long drive (docs/59 §8). Pure logic, C# 2.0.
//   Heartbeat   - has the worker made a turn lately? A factory call that hangs must not leave an old song on the screen.
//   LogGate     - a failure that repeats several times a second must not write to the unit's flash each time.
//   ImageBudget - CAFE keeps every drawn image until focus loss and cannot drop a single one (docs/33): the album colours
//                 (one background, cover and buttons each) are admitted up to a limit, then the neutral set is used.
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

    public sealed class ImageBudget
    {
        /// <summary>For images beyond the neutral set, at 4 bytes a pixel (the worst CAFE format, docs/33): about five album
        /// colours. To be set again from the unit's memory readings (docs/59 A2/A4).</summary>
        public const int MaxOptionalBytes = 2500000;

        /// <summary>What the design itself may grow to (media/tests/BudgetTests.cs): the fullest single picture, and all neutral
        /// images of both themes, which are always drawable.</summary>
        public const int MaxImagesAtOnce = 9, MaxBytesAtOnce = 520000, MaxNeutralBytes = 5200000;

        public const int MaxTotalBytes = MaxNeutralBytes + MaxOptionalBytes + MaxArtBytes;

        /// <summary>Album covers, 78 KB each at 4 bytes a pixel: 25 between two focus losses, then placeholders.</summary>
        public const int MaxArtBytes = 2000000;

        private readonly Dictionary<string, int> drawn = new Dictionary<string, int>();
        private int optional, art, total;

        public int Images { get { return drawn.Count; } }
        public int OptionalBytes { get { return optional; } }
        public int ArtBytes { get { return art; } }
        public int TotalBytes { get { return total; } }

        /// <summary>Focus lost: CAFE has dropped everything.</summary>
        public void Reset() { drawn.Clear(); optional = art = total = 0; }

        static bool Art(string image) { return image.StartsWith("art:"); }
        static bool Optional(string image) { return image.IndexOf("_v") > 0 && !Art(image); }

        /// <summary>Count a draw list's images; false (nothing counted) when its new optional ones exceed the limit.</summary>
        public bool Admit(List<DrawOp> ops)
        {
            int extra = 0, covers = 0;
            for (int i = 0; i < ops.Count; i++)
            {
                if (ops[i].Kind != DrawKind.Image || drawn.ContainsKey(ops[i].Image)) continue;
                if (Optional(ops[i].Image)) extra += Bytes(ops[i]);
                else if (Art(ops[i].Image)) covers += Bytes(ops[i]);
            }
            if (extra > 0 && optional + extra > MaxOptionalBytes) return false;
            if (covers > 0 && art + covers > MaxArtBytes) return false;
            for (int i = 0; i < ops.Count; i++)
            {
                DrawOp o = ops[i];
                if (o.Kind != DrawKind.Image || drawn.ContainsKey(o.Image)) continue;
                int b = Bytes(o);
                drawn[o.Image] = b;
                total += b;
                if (Optional(o.Image)) optional += b;
                else if (Art(o.Image)) art += b;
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
            List<DrawOp> ops = MediaLayout.Render(m, meas);
            if (Budget.Admit(ops)) return ops;
            if (m.ArtId > 0)
            {
                // Which of the two is over its limit? First without the cover, in the album's colour ...
                MediaModel plain = m.WithoutArt();
                ops = MediaLayout.Render(plain, meas);
                if (Budget.Admit(ops)) return ops;
                // ... then the cover on the neutral background.
                MediaModel grey = m.Neutral();
                grey.ArtId = m.ArtId;
                ops = MediaLayout.Render(grey, meas);
                if (Budget.Admit(ops)) return ops;
            }
            ops = MediaLayout.Render(m.Neutral(), meas);
            Budget.Admit(ops);
            return ops;
        }
    }
}
