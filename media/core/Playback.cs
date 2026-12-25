// Playback smoothing (docs/59 §4): what the screen shows between and around the SDK's readings.
//   PlaybackClock  - runs the elapsed time on between position updates while playing, so the bar moves every second even
//                    when Bluetooth (AVRCP) reports the position late or sparsely; it never runs more than StallMs ahead
//                    of the last reported position, stops at the duration, and takes any reported change (also
//                    backwards) at once.
//   Stabilizer     - a source that reads Unknown for a moment (source switches, the SDK busy) does not flash the
//                    "reading..." screen: the last good reading is kept for HoldMs. Real changes (another source, no
//                    files, a dead service) show at once.
// Pure logic, C# 2.0; caller-supplied milliseconds.
using System;

namespace Media.Core
{
    public sealed class PlaybackClock
    {
        public const int StallMs = 3000;

        private string id;
        private int raw = -1;
        private long rawAt;

        public MediaReading Apply(MediaReading r, long nowMs)
        {
            if (r == null) return null;
            string newId = TrackTracker.Identity(r);
            if (newId != id || r.PositionS != raw)
            {
                id = newId;
                raw = r.PositionS;
                rawAt = nowMs;
                return r;
            }
            if (r.Deck != Deck.Play || raw < 0) { rawAt = nowMs; return r; }   // frozen while paused: no jump on resume
            long ahead = Math.Min(nowMs - rawAt, StallMs) / 1000;
            int pos = raw + (int)ahead;
            if (r.DurationS > 0 && pos > r.DurationS) pos = r.DurationS;
            if (pos == r.PositionS) return r;
            MediaReading o = Clone(r);
            o.PositionS = pos;
            return o;
        }

        internal static MediaReading Clone(MediaReading r)
        {
            MediaReading o = new MediaReading();
            o.ServiceOk = r.ServiceOk; o.Source = r.Source; o.AmFm = r.AmFm; o.Deck = r.Deck; o.NoFiles = r.NoFiles;
            o.TrackNo = r.TrackNo; o.TrackCount = r.TrackCount; o.PositionS = r.PositionS; o.DurationS = r.DurationS;
            o.Title = r.Title; o.Artist = r.Artist; o.Album = r.Album; o.Shuffle = r.Shuffle; o.Repeat = r.Repeat;
            return o;
        }
    }

    public sealed class Stabilizer
    {
        public const int HoldMs = 2000;

        private MediaReading good;
        private long goodAt;

        public MediaReading Apply(MediaReading r, long nowMs)
        {
            if (r == null) return null;
            bool transient = r.ServiceOk && r.Source == MediaSource.Unknown;
            if (transient && good != null && nowMs - goodAt < HoldMs) return good;
            if (!transient) { good = r; goodAt = nowMs; }
            return r;
        }
    }

    /// <summary>The Stabilizer's rule for the tuner: a failed read (no band, no frequency) keeps the last station for HoldMs.</summary>
    public sealed class RadioStabilizer
    {
        private RadioReading good;
        private long goodAt;

        public void Reset() { good = null; }

        public RadioReading Apply(RadioReading r, long nowMs)
        {
            if (r == null) return good;
            bool transient = r.ServiceOk && r.RadioActive && r.Band == Band.Unknown && r.Frequency < 0;
            if (transient && good != null && nowMs - goodAt < Stabilizer.HoldMs) return good;
            if (!transient) { good = r; goodAt = nowMs; }
            return r;
        }
    }
}
