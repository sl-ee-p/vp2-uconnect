// TrackTracker (docs/59 §4): never show the previous song's title for the current one.
//
// The owner sees the factory Media screen keep the old title after a Bluetooth track change. This class makes that
// impossible in our screen, whatever the SDK does:
//   1. Every reading gets a track identity: source | track number | track count | duration. A change of identity, or the
//      position jumping back to the start on the same identity (BT often reports no track numbers), starts a new
//      generation, and the metadata of the old generation is dropped AT ONCE (the screen shows "Brano N" or nothing).
//   2. Metadata is accepted only when tagged with the current generation (OnMetadata); late answers for an older track are
//      thrown away.
//   3. Right after a change, a title equal to the PREVIOUS track's title is suspected stale (the SDK still holding the old
//      AVRCP data) and held back until it is read again StaleHoldMs after the change; then it is accepted (a song can
//      follow itself).
//      The previous title is the last one SHOWN or read, also over tracks skipped before their own title arrived.
//   4. A track skipped before its own title was shown leaves its title behind: the next title that comes in may be that
//      one, so none is trusted until it is read StaleHoldMs after the last skip. (Counting titles against skips was
//      tried: one skip missed between two polls puts the count off for all that follow.) A title looked up by track
//      number (OnExactMetadata) cannot lag and shows at once.
//   5. The other way round: a shown title that changes up to EarlyMs before the identity does was the next track's, early.
//   6. The first track after the app opened or the source changed has no known predecessor. A song at least FirstSightS in
//      has outlived any lag: its title shows at once; one that has just begun is held back like after a skip.
//   7. Two skips between two polls look like one, and nothing in the readings tells them apart (docs/59 §4): the title in
//      between can pass for the current one. So on Bluetooth a title is read again ConfirmMs after it first came, which
//      ends that as soon as the SDK has caught up, and once more StaleHoldMs after the change.
//   8. NeedsMetadata: at once after a change, for the confirming reads, then every BtRefreshMs on Bluetooth (AVRCP updates
//      arrive late or not at all). Once per track on USB.
// Pure logic, C# 2.0; times are caller-supplied milliseconds (Environment.TickCount on the unit, fixed values in tests).
using System;

namespace Media.Core
{
    public sealed class TrackTracker
    {
        public const int StaleHoldMs = 4000, BtRefreshMs = 5000, RestartWindowS = 3, EarlyMs = 3000, FirstSightS = 5, ConfirmMs = 1000;

        private string id;
        private int generation;
        private int lastPos = -1, metaPos = -1;   // the position now, and when the title was read
        private long changedAt, metaAt = -1;
        private long titleAt = -1;            // when the current title first came
        private string title, artist, album;   // accepted for the current generation
        private string prevTitle;             // the last title known before the current generation
        private bool doubt;                   // a message says: read the title again (it stays on the screen meanwhile)
        private bool exact;                   // the current title was looked up by track number
        private bool unsure;                  // the track before was skipped before its title was shown
        private string earlyFrom;             // the shown title that the SDK replaced without a track change
        private long earlyAt;
        private MediaSource source;
        private bool firstSight;              // no known track before this one on this source

        /// <summary>Increases on every track change; tag metadata requests with it.</summary>
        public int Generation { get { return generation; } }

        /// <summary>The track has played long enough for the SDK to have caught up with it, whatever it reports.</summary>
        public bool Settled(long nowMs)
        {
            return id != null && (nowMs - changedAt >= StaleHoldMs || (firstSight && lastPos >= FirstSightS));
        }

        /// <summary>Feed every poll. Returns a copy with the metadata that is safe to show for this track.</summary>
        public MediaReading Apply(MediaReading r, long nowMs)
        {
            if (r == null) return null;
            MediaReading o = Copy(r);
            string newId = Identity(r);
            bool restart = id != null && newId == id && lastPos > RestartWindowS && r.PositionS >= 0 && r.PositionS <= RestartWindowS
                           && r.PositionS < lastPos - 2;
            if (newId != id && !restart && Refines(id, r))
            {
                id = newId;   // same track, the duration just became known (BT reports 0 first): not a change
            }
            else if (newId != id || restart)
            {
                bool early = title != null && earlyFrom != null && nowMs - earlyAt < EarlyMs;
                unsure = !early && !TitleSettled();
                if (early) prevTitle = earlyFrom;
                else if (title != null) prevTitle = title;
                firstSight = id == null || r.Source != source;
                lastPos = -1;
                id = newId;
                generation++;
                changedAt = nowMs;
                metaAt = titleAt = -1;
                title = artist = album = null;
                earlyFrom = null;
                exact = false;
            }
            source = r.Source;
            if (r.PositionS >= 0) lastPos = r.PositionS;
            // Metadata read in the same poll belongs to this generation.
            if (r.Title != null || r.Artist != null || r.Album != null) OnMetadata(generation, r.Title, r.Artist, r.Album, nowMs);
            Fill(o, nowMs);
            return o;
        }

        /// <summary>The last polled reading with the metadata that may be shown now (between polls; no change detection).</summary>
        public MediaReading Show(MediaReading r, long nowMs)
        {
            MediaReading o = Copy(r);
            Fill(o, nowMs);
            return o;
        }

        private void Fill(MediaReading o, long nowMs)
        {
            bool held = title != null && Suspect();
            o.Title = held ? null : title;
            o.Artist = held ? null : artist;
            o.Album = held ? null : album;
        }

        /// <summary>Metadata answer for the request made at `gen`. Ignored if the track has changed since.</summary>
        public bool OnMetadata(int gen, string t, string ar, string al, long nowMs)
        {
            if (gen != generation) return false;
            string c = Clean(t);
            if (c != null && c != title && TitleSettled()) { earlyFrom = title; earlyAt = nowMs; }
            if (c != null && c != title) titleAt = nowMs;
            title = c; artist = Clean(ar); album = Clean(al);
            metaAt = nowMs;
            metaPos = lastPos;
            doubt = false;
            exact = false;
            return true;
        }

        /// <summary>Metadata looked up by the track's own number in the playlist.</summary>
        public bool OnExactMetadata(int gen, string t, string ar, string al, long nowMs)
        {
            if (gen != generation) return false;
            title = Clean(t); artist = Clean(ar); album = Clean(al);
            metaAt = nowMs;
            metaPos = lastPos;
            doubt = false;
            exact = true;
            return true;
        }

        /// <summary>True when metadata should be (re)read now for the current track.</summary>
        public bool NeedsMetadata(long nowMs)
        {
            if (id == null || source == MediaSource.Radio || source == MediaSource.Unknown || source == MediaSource.Other) return false;
            if (metaAt < 0 || doubt) return true;
            if (Suspect()) return true;
            if (source != MediaSource.Bluetooth) return false;
            if (titleAt >= 0 && nowMs - titleAt >= ConfirmMs && metaAt - titleAt < ConfirmMs) return true;
            return nowMs - metaAt >= BtRefreshMs || (nowMs - changedAt >= StaleHoldMs && metaAt - changedAt < StaleHoldMs);
        }

        /// <summary>A message says the track may have changed. Bluetooth phones that send no numbers and no duration give
        /// no other sign when a song is skipped in its first seconds: read the title again now, not at the next refresh.</summary>
        public void Doubt()
        {
            if (source == MediaSource.Bluetooth) doubt = true;
        }

        private bool Suspect()
        {
            if (title == null || exact || metaAt - changedAt >= StaleHoldMs) return false;   // read late enough, not merely old
            if (firstSight) return metaPos < FirstSightS;
            return title == prevTitle || unsure;
        }

        private bool TitleSettled() { return title != null && !Suspect(); }

        /// <summary>True when `r` only adds a duration to the identity `old` had without one.</summary>
        private static bool Refines(string old, MediaReading r)
        {
            if (old == null || r.DurationS <= 0) return false;
            string[] p = old.Split('|');
            return p.Length == 4 && p[0] == r.Source.ToString() && p[1] == r.TrackNo.ToString() && p[2] == r.TrackCount.ToString()
                   && (p[3] == "0" || p[3] == "-1");
        }

        public static string Identity(MediaReading r)
        {
            return r.Source.ToString() + "|" + r.TrackNo.ToString() + "|" + r.TrackCount.ToString() + "|" + r.DurationS.ToString();
        }

        private static string Clean(string s)
        {
            if (s == null) return null;
            s = s.Trim();
            return s.Length == 0 ? null : s;
        }

        private static MediaReading Copy(MediaReading r)
        {
            MediaReading o = new MediaReading();
            o.ServiceOk = r.ServiceOk; o.Source = r.Source; o.AmFm = r.AmFm; o.Deck = r.Deck; o.NoFiles = r.NoFiles;
            o.TrackNo = r.TrackNo; o.TrackCount = r.TrackCount; o.PositionS = r.PositionS; o.DurationS = r.DurationS;
            o.Title = r.Title; o.Artist = r.Artist; o.Album = r.Album; o.Shuffle = r.Shuffle; o.Repeat = r.Repeat;
            return o;
        }
    }
}
