// Steady (docs/59 §4, owner 2026-12-25: "it shouldn't be loading again, should just show the next song"): once a song is on the
// screen, the next thing on it is the next song. What the readings go through in between (no title yet, no length yet, a deck that loads
// or stops for a moment, a source being switched) is bridged with the last real song, for a limited time:
//   - the title is not there yet: the old text stays, clock and ring are already the new song's; the text changes in one go;
//   - the reading says nothing useful at all: the whole last picture stays;
//   - no song yet since the source came: "reading", not "music from the phone", which is only for phones that send no titles;
//   - instead of "reading", the song of last time if one is known (LastSong), for at most RecallMs: it is nearly always the one that goes on.
// Real news shows at once: the radio, no files, a USB stick removed, a dead service.
// Applied to the finished model, between MediaDisplay.Build and TrackMotion. Pure logic, C# 2.0, caller-supplied milliseconds.
using System;

namespace Media.Core
{
    public sealed class Steady
    {
        /// <summary>KeepMs is longer than TrackTracker.StaleHoldMs plus one request, so that a song that follows itself never drops out.</summary>
        public const int KeepMs = 6000, UsbKeepMs = 2000, LostMs = 2500, FirstMs = 3000, DeckMs = 1500;
        /// <summary>As long as opening may take: the first read, Bluetooth, the first title.</summary>
        public const int RecallMs = 1000 + BluetoothFirst.ConnectMs + FirstMs;

        private MediaModel song;             // the last real one; null: none on this source
        private long since = -1;             // bridging since; -1: not bridging
        private long firstAt = -1;           // Bluetooth without a title since; -1: not yet
        private const long Never = long.MinValue;
        private long recalledAt = Never;     // "reading" since, with the song of last time in its place
        private readonly LastSong last;      // null: nothing is remembered

        public Steady() : this(null) { }

        public Steady(LastSong last) { this.last = last; }

        /// <summary>Something will change by time alone.</summary>
        public bool Bridging { get { return since >= 0 || recalledAt != Never; } }

        public MediaModel Apply(MediaModel m, MediaContext ctx, long nowMs)
        {
            m = Now(m, ctx, nowMs);
            if (m.Kind != MediaScreen.Waiting || last == null) { recalledAt = Never; return m; }
            if (recalledAt == Never) recalledAt = nowMs;
            return (nowMs - recalledAt < RecallMs ? last.Picture(m, ctx.Language) : null) ?? m;
        }

        private MediaModel Now(MediaModel m, MediaContext ctx, long nowMs)
        {
            if (m.Kind == MediaScreen.Track && m.Title.Length > 0 && !m.TitleIsFallback)
            {
                song = m.Copy();
                if (last != null) last.Shown(m, nowMs);
                since = firstAt = -1;
                return m;
            }
            if (song != null && Between(m))
            {
                if (since < 0) since = nowMs;
                if (nowMs - since < Limit(m)) return Bridged(m, nowMs);
                firstAt = nowMs - FirstMs;                       // waited long enough: say what there is
                recalledAt = nowMs - RecallMs;                   // and not the same song once more
            }
            song = null;
            since = -1;
            if (m.Kind == MediaScreen.Track && m.Source == MediaSource.Bluetooth)
            {
                if (firstAt < 0) firstAt = nowMs;
                if (nowMs - firstAt < FirstMs) { since = nowMs; return MediaDisplay.Build(null, ctx); }
            }
            else if (m.Kind != MediaScreen.Waiting) firstAt = -1;
            return m;
        }

        /// <summary>Can this be a moment between two songs?</summary>
        bool Between(MediaModel m)
        {
            if (m.Kind == MediaScreen.Waiting) return true;
            return m.Source == song.Source && (m.Kind == MediaScreen.Track
                || (m.Source == MediaSource.Bluetooth && (m.Kind == MediaScreen.BtIdle || m.Kind == MediaScreen.Disconnected)));
        }

        static int Limit(MediaModel m)
        {
            if (m.Kind == MediaScreen.BtIdle || m.Kind == MediaScreen.Disconnected) return LostMs;
            return m.Source == MediaSource.Usb ? UsbKeepMs : KeepMs;
        }

        MediaModel Bridged(MediaModel m, long nowMs)
        {
            if (m.Kind != MediaScreen.Track || (m.ProgressPermille < 0 && song.ProgressPermille >= 0))
            {
                MediaModel s = song.Copy();
                s.Clock = m.Clock;
                s.Night = m.Night;
                return s;
            }
            m.Title = song.Title; m.Artist = song.Artist; m.Album = song.Album;
            m.TitleIsFallback = false;
            m.DialNumber = "";
            m.CoverVariant = song.CoverVariant;
            if (nowMs - since < DeckMs) { m.Playing = song.Playing; m.StateNote = song.StateNote; }     // a skip may pause for a moment
            return m;
        }
    }
}
