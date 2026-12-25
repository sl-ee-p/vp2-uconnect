// Track and station change transitions (docs/59 §5). The unit has no alpha, no clipping we rely on and an unmeasured paint
// cost, so everything here is a few whole-screen repaints with different numbers, never a moving image:
//   - the album (station) colour is held while the new title (name) is awaited, instead of flashing through the neutral
//     red. Only the colour: the old text still goes on the same poll (TrackTracker, StationTracker);
//   - during that wait three dots stand in for the title, if this source has shown real titles before;
//   - a line whose text is new fades in over three steps; a line that stays the same does not blink;
//   - the progress bar sweeps back to the start.
//   - RadioText longer than its two lines rolls up line by line, with a rest at both ends, and starts again. No sideways
//     marquee: it would need clipping, constant repaints, and would keep moving in the driver's view.
// Steps follow the clock, not the frame count: a slow paint skips steps, it never prolongs the transition.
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

    public sealed class TrackMotion
    {
        private readonly ColourHold hold = new ColourHold();
        private LineFade title = new LineFade(), artist = new LineFade(), album = new LineFade();
        private bool onTrack;
        private int generation, shown = -1, from = -1;   // progress bar, permille
        private long sweepAt = -1;

        /// <summary>A fade or the ring's way back is under way.</summary>
        public bool Moving;

        /// <summary>Feed every model; `gen` is TrackTracker.Generation.</summary>
        public MediaModel Apply(MediaModel m, int gen, long nowMs)
        {
            if (m.Kind != MediaScreen.Track)
            {
                onTrack = false; shown = -1; sweepAt = -1;
                Moving = false;
                return m;
            }
            bool pending;
            m.CoverVariant = hold.Apply(m.SourceIcon, gen.ToString(), m.CoverVariant, !m.TitleIsFallback && m.Title.Length > 0, false, nowMs, out pending);
            if (pending)
            {
                m.Title = "";
                m.BusyPhase = (int)(nowMs / MediaDisplay.EqStepMs % 3);
            }
            m.TitleFade = title.Apply(m.Title, onTrack, nowMs);
            m.ArtistFade = artist.Apply(m.Artist, onTrack, nowMs);
            m.AlbumFade = album.Apply(m.Album, onTrack, nowMs);

            if (onTrack && gen != generation && shown >= 0) { from = shown; sweepAt = nowMs; }
            generation = gen;
            int p = Motion.Progress(sweepAt, nowMs);
            if (m.ProgressPermille >= 0 && p < 1000) m.ProgressPermille = from + (m.ProgressPermille - from) * p / 1000;
            Moving = pending || p < 1000 || m.TitleFade < 1000 || m.ArtistFade < 1000 || m.AlbumFade < 1000;
            shown = m.ProgressPermille;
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
