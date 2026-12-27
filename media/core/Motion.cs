// Track and station change transitions (docs/59 §5). The unit has no alpha and paints at most about 10 pictures a second (docs/64),
// so everything here is a few repaints with different numbers:
//   - the album (station) colour is held while the new title (name) is awaited, instead of flashing through the neutral
//     red. Only the colour: the old text still goes on the same poll (TrackTracker, StationTracker);
//   - during that wait three dots stand in for the title, if this source has shown real titles before;
//   - from song to song (0.20.0) the old text leaves to the left and fades, the new one comes from the right and slows down (to the other
//     side after our own "previous" button); a line that stays the same, at the same place, does not move;
//   - the progress ring runs back to the start at the same time;
//   - on the Radio screen a line whose text is new fades in over three steps;
//   - RadioText longer than its two lines rolls up line by line, with a rest at both ends, and starts again. No sideways
//     marquee: it would need clipping, constant repaints, and would keep moving in the driver's view.
// Everything follows the clock, not the frame count: a slow paint skips pictures, it never prolongs the transition.
// Applied to the finished model, after MediaDisplay/RadioDisplay.Build. Pure logic, C# 2.0, caller-supplied milliseconds.
using System;
using NavLink.Core;

namespace Media.Core
{
    public static class Motion
    {
        /// <summary>Off: no fades and no sweep (fallback if repaints are slow on the unit). Colour hold and dots stay.</summary>
        public static bool Enabled = true;

        public const int StepMs = 200, Steps = 3, PendingMs = 2000;

        /// <summary>0..1000 over the transition; `since` -1: finished.</summary>
        public static int Progress(long since, long nowMs)
        {
            if (!Enabled || since < 0) return 1000;
            long step = (nowMs - since) / StepMs;
            return step < 0 || step >= Steps - 1 ? 1000 : step == 0 ? 400 : 750;
        }

        /// <summary>Colour between a (0) and b (1000).</summary>
        public static uint Mix(uint a, uint b, int permille)
        {
            if (permille >= 1000) return b;
            uint r = 0xFF000000;
            for (int shift = 0; shift <= 16; shift += 8)
            {
                int ca = (int)((a >> shift) & 0xFF), cb = (int)((b >> shift) & 0xFF);
                r |= (uint)(ca + (cb - ca) * permille / 1000) << shift;
            }
            return r;
        }
    }

    /// <summary>Fade of one text line: restarts when its text changes.</summary>
    internal sealed class LineFade
    {
        private string text = "";
        private long since = -1;

        public int Apply(string t, bool animate, long nowMs)
        {
            if (t != text) { text = t; since = animate ? nowMs : -1; }
            return Motion.Progress(since, nowMs);
        }
    }

    /// <summary>Keeps the last colour variant while the new track's title (station's name) is not known yet.</summary>
    internal sealed class ColourHold
    {
        public const int HoldMs = TrackTracker.StaleHoldMs;

        private string context, id;
        private int last = -1;
        private long since;
        private bool named;   // this source has shown a real title

        /// <summary>settled: the title is real. waiting: nothing can be known yet (tuning), the hold time has not begun.
        /// pending: true for the first PendingMs of the wait, when dots may stand in for the title.</summary>
        public int Apply(string ctx, string newId, int variant, bool settled, bool waiting, long nowMs, out bool pending)
        {
            pending = false;
            if (ctx != context) { context = ctx; id = newId; last = -1; named = false; since = nowMs; }
            if (settled) { id = newId; last = variant; named = true; since = nowMs - HoldMs; return variant; }
            if (newId != id || waiting) { id = newId; since = nowMs; }
            if (nowMs - since >= HoldMs || last < 0) last = variant;
            pending = named && !waiting && nowMs - since < Motion.PendingMs;
            return last;
        }
    }

    /// <summary>The text of one song giving way to the next (0.20.0): out for OutMs, then in for InMs. One picture every FrameMs.</summary>
    internal sealed class SongSlide
    {
        public const int OutMs = 250, InMs = 450, FrameMs = 100, Distance = 16;

        private readonly ITextMeasurer meas;
        private MediaModel old, now;             // old: what leaves; now: what stands or comes. Only their texts count
        private bool title, second;              // which lines move
        private long since = -1;                 // -1: at rest
        private int side = 1;                    // 1: the new one comes from the right

        public SongSlide(ITextMeasurer meas) { this.meas = meas; }

        public bool Active { get { return since >= 0; } }

        /// <summary>No song on the screen: the next one stands there at once.</summary>
        public void Clear() { old = now = null; since = -1; }

        static bool Same(MediaModel a, MediaModel b)
        {
            return a.Title == b.Title && a.Artist == b.Artist && a.Album == b.Album && a.TitleIsFallback == b.TitleIsFallback && a.DialNumber == b.DialNumber && a.CountNote == b.CountNote;
        }

        static void Texts(MediaModel from, MediaModel to)
        {
            to.Title = from.Title; to.Artist = from.Artist; to.Album = from.Album;
            to.TitleIsFallback = from.TitleIsFallback; to.DialNumber = from.DialNumber; to.CountNote = from.CountNote;
        }

        /// <summary>0..1000 from 0 to `length`.</summary>
        static int Part(long ms, int length) { return (int)Math.Max(0, Math.Min(1000, ms * 1000 / length)); }

        public void Apply(MediaModel m, bool back, long nowMs)
        {
            if (now == null || !Motion.Enabled) { now = m.Copy(); since = -1; return; }
            if (!Same(m, now)) Begin(m, back, nowMs);
            else { now.Source = m.Source; now.Recalled = m.Recalled; }
            if (since < 0) return;

            long t = nowMs - since;
            int fade, x;
            if (t < OutMs)
            {
                int p = Part(t, OutMs);
                Texts(old, m);
                m.BusyPhase = -1;
                fade = 1000 - p;
                x = -Distance * p / 1000 * p / 1000;
            }
            else
            {
                int left = 1000 - Part(t - OutMs + FrameMs / 2, InMs);         // half a picture ahead: never one without any text; the last bit cannot be seen
                if (left < 150) { since = -1; old = null; return; }
                fade = 1000 - left * left / 1000;
                x = Distance * left / 1000 * left / 1000;
            }
            if (title) { m.TitleFade = fade; m.TitleX = side * x; }
            if (second) { m.SecondFade = fade; m.SecondX = side * x; }
        }

        void Begin(MediaModel m, bool back, long nowMs)
        {
            bool leaving = since >= 0 && nowMs - since < OutMs;
            if (!leaving)
            {
                old = now;
                since = nowMs - FrameMs;                                         // the first picture moves already
                // Nothing there that could leave, or nothing that may: a song of another source under the new one's icon, a wrong guess (LastSong),
                // a track number that stands in for a title.
                if (old.Title.Length == 0 || old.TitleIsFallback || old.Source != m.Source || old.Recalled) since = nowMs - OutMs;
            }
            now = m.Copy();
            side = back ? -1 : 1;
            bool moved = CofanoLayout.Shape(old, meas) != CofanoLayout.Shape(now, meas);   // a line that stays, but elsewhere, moves too
            title = moved || old.Title != now.Title;
            second = moved || CofanoLayout.Second(old, meas) != CofanoLayout.Second(now, meas);
            if (!title && !second) since = -1;                                   // only something that is not shown has changed
        }
    }

    public sealed class TrackMotion
    {
        /// <summary>The ring's way back.</summary>
        public const int SweepMs = 500, BackMs = 5000;

        private readonly ColourHold hold = new ColourHold();
        private readonly SongSlide slide;
        private bool onTrack;
        private int generation, shown = -1, from = -1;   // progress ring, permille
        private long sweepAt = -1, backUntil = -1, pictureAt;

        public TrackMotion(ITextMeasurer meas) { slide = new SongSlide(meas); }

        /// <summary>The title is awaited, or something is Gliding.</summary>
        public bool Moving;

        /// <summary>Text or ring are on their way: a picture every SongSlide.FrameMs.</summary>
        public bool Gliding;
        /// <summary>FrameMs: one picture. LeaveMs: as long the old song still shows when the new title is there.</summary>
        public const int FrameMs = SongSlide.FrameMs, LeaveMs = 200;

        /// <summary>Our own button asked for the next song or the one before. The wheel's keys do not come through us: they look like "next".</summary>
        public void Asked(bool back, long nowMs) { backUntil = back ? nowMs + BackMs : -1; }

        /// <summary>Feed every model; `gen` is TrackTracker.Generation.</summary>
        public MediaModel Apply(MediaModel m, int gen, long nowMs)
        {
            if (m.Kind != MediaScreen.Track)
            {
                onTrack = false; shown = -1; sweepAt = -1;
                slide.Clear();
                Moving = Gliding = false;
                return m;
            }
            bool pending;
            m.CoverVariant = hold.Apply(m.SourceIcon, gen.ToString(), m.CoverVariant, !m.TitleIsFallback && m.Title.Length > 0, false, nowMs, out pending);
            if (pending)
            {
                m.Title = "";
                m.BusyPhase = (int)(nowMs / MediaDisplay.EqStepMs % 3);
                slide.Clear();                       // the old text goes at once, the squares take its place
            }
            // A turn between two pictures (a message from the unit) moves nothing: the unit could not paint it in time.
            if (!Gliding || nowMs - pictureAt >= FrameMs - 10) pictureAt = nowMs;
            slide.Apply(m, nowMs < backUntil, pictureAt);

            if (onTrack && gen != generation && shown >= 0 && Motion.Enabled) { from = shown; sweepAt = pictureAt - FrameMs; }
            generation = gen;
            shown = m.ProgressPermille;
            if (sweepAt >= 0 && (pictureAt - sweepAt >= SweepMs || m.ProgressPermille < 0)) sweepAt = -1;
            if (sweepAt >= 0)
            {
                int left = 1000 - (int)((pictureAt - sweepAt) * 1000 / SweepMs);
                left = left * left / 1000;
                // In whole parts of the ring, each one image: single steps would be up to four more, 14 ms each when new (docs/64 F1).
                int part = 1000 * CofanoLayout.Part / CofanoLayout.Steps, p = m.ProgressPermille + (from - m.ProgressPermille) * left / 1000;
                shown = p;
                m.ProgressPermille = (p + part / 2) / part * part;
            }
            Gliding = slide.Active || sweepAt >= 0;
            Moving = pending || Gliding;
            onTrack = true;
            return m;
        }
    }

    public sealed class RadioMotion
    {
        private readonly ColourHold hold = new ColourHold();
        private readonly LineFade name = new LineFade();
        private readonly ITextMeasurer meas;
        private bool onStation;
        private string text = "", station;
        private long textAt, fadeAt = -1;
        private int offset, fadeFrom;

        /// <summary>One line of RadioText rolls up every RollMs; the first and last position rest for two.</summary>
        public const int RollMs = 3000;

        public RadioMotion(ITextMeasurer meas) { this.meas = meas; }

        void Roll(RadioModel m, long nowMs)
        {
            if (m.Text.Length == 0) return;   // a gap in the RDS data: the same text goes on where it was
            if (m.Text != text || m.FreqValue != station)
            {
                text = m.Text; station = m.FreqValue;
                textAt = nowMs; offset = 0; fadeFrom = 0;
                fadeAt = onStation ? nowMs : -1;
            }
            int rows = RadioLayout.TextRows(m, meas), last = RadioLayout.TextLines(m, meas).Length - rows;
            int to = 0;
            if (last > 0)
            {
                int step = (int)((nowMs - textAt) / RollMs % (last + 3));
                to = Math.Max(0, Math.Min(step - 1, last));
            }
            if (to != offset)
            {
                fadeFrom = to == offset + 1 ? rows - 1 : 0;   // a roll brings one new line; the restart brings them all
                offset = to;
                fadeAt = nowMs;
            }
            m.TextOffset = offset;
            m.TextFade = Motion.Progress(fadeAt, nowMs);
            m.TextFadeFrom = m.TextFade < 1000 ? fadeFrom : 0;
        }

        public RadioModel Apply(RadioModel m, long nowMs)
        {
            if (m.Kind != RadioScreen.Station && m.Kind != RadioScreen.Tuning) { onStation = false; return m; }
            bool pending;
            m.Variant = hold.Apply(m.BandLabel, m.FreqValue, m.Variant, !m.NameIsFallback, m.Kind == RadioScreen.Tuning, nowMs, out pending);
            if (pending)
            {
                m.Name = "";
                m.BusyPhase = (int)(nowMs / MediaDisplay.EqStepMs % 3);
            }
            m.NameFade = name.Apply(m.Name, onStation, nowMs);
            Roll(m, nowMs);
            onStation = true;
            return m;
        }
    }
}
