// TrackTracker (docs/59 §4): which title belongs to the current song.
//
// The factory Media screen keeps the old title after a Bluetooth track change. Here:
//   1. Every reading gets a track identity: source | track number | track count | duration. A change of identity, or the
//      position jumping back to the start on the same identity (BT often reports no track numbers), starts a new
//      generation without a title. What the screen shows until the title comes is Steady's business.
//   2. Metadata is accepted only when tagged with the current generation (OnMetadata); late answers for an older track are
//      thrown away.
//   3. Right after a change, a title equal to the PREVIOUS track's title is suspected stale (the SDK still holding the old
//      AVRCP data) and not given out until it is read again StaleHoldMs after the change; then it is accepted (a song can
//      follow itself).
//   4. Any other title counts at once. After quick skips it can be the title of a song in between: nothing in the readings tells (docs/59
//      §4), and holding every title back for 4 s was worse (owner, 2026-12-25; a phone that reports one skip in two steps, position
//      then length, looks like two skips). So a Bluetooth title is read again every ConfirmMs until StaleHoldMs after the change.
//      A title looked up by track number (OnExactMetadata) cannot lag.
//   5. A phone reports one skip in two steps: the new length first, the position 0.7 to 1.3 s later (the owner's phone and the Redmi, unit,
//      2026-12-25). In between the position is still the old song's: it is given out as 0, and its jump back is no second change.
//   6. NeedsMetadata: at once after a change, for the confirming reads, then every BtRefreshMs on Bluetooth (AVRCP updates
//      arrive late or not at all). Once per track on USB.
// Pure logic, C# 2.0; times are caller-supplied milliseconds (Environment.TickCount on the unit, fixed values in tests).
using System;

namespace Media.Core
{
    public sealed class TrackTracker
    {
        public const int StaleHoldMs = 4000, BtRefreshMs = 5000, RestartWindowS = 3, ConfirmMs = 1000, RetryMs = 500, OldPositionMs = 3000;

        private string id;
        private int generation;
        private int lastPos = -1;
        private bool oldPosition;             // the length is the new song's, the position not yet
        private long changedAt, metaAt = -1;
        private string title, artist, album;   // accepted for the current generation
        private string prevTitle;             // the last title known before the current generation
        private bool doubt;                   // a message says: read the title again (it stays on the screen meanwhile)
        private bool exact;                   // the current title was looked up by track number
        private MediaSource source;

        /// <summary>Increases on every track change; tag metadata requests with it.</summary>
        public int Generation { get { return generation; } }

        /// <summary>The track has played long enough for the SDK to have caught up with it, whatever it reports.</summary>
        public bool Settled(long nowMs)
        {
            return id != null && nowMs - changedAt >= StaleHoldMs;
        }

        public long ChangedAt { get { return changedAt; } }

        /// <summary>Feed every poll. Returns a copy with the metadata that is safe to show for this track.</summary>
        public MediaReading Apply(MediaReading r, long nowMs)
        {
            if (r == null) return null;
            MediaReading o = r.Copy();
            string newId = Identity(r);
            if (oldPosition && (newId != id || r.PositionS <= RestartWindowS || nowMs - changedAt >= OldPositionMs)) { oldPosition = false; if (newId == id) lastPos = r.PositionS; }
            bool restart = id != null && newId == id && lastPos > RestartWindowS && r.PositionS >= 0 && r.PositionS <= RestartWindowS
                           && r.PositionS < lastPos - 2;
            if (newId != id && !restart && Refines(id, r))
            {
                id = newId;   // same track, the duration just became known (BT reports 0 first): not a change
            }
            else if (newId != id || restart)
            {
                if (r.Source != source) prevTitle = null;
                else if (title != null) prevTitle = title;
                oldPosition = r.Source == source && newId != id && r.PositionS > RestartWindowS && lastPos >= 0 && Math.Abs(r.PositionS - lastPos) <= RestartWindowS;
                lastPos = -1;
                id = newId;
                generation++;
                changedAt = nowMs;
                metaAt = -1;
                title = artist = album = null;
                exact = false;
            }
            source = r.Source;
            if (oldPosition) o.PositionS = 0;
            if (r.PositionS >= 0) lastPos = r.PositionS;
            // Metadata read in the same poll belongs to this generation.
            if (r.Title != null || r.Artist != null || r.Album != null) OnMetadata(generation, r.Title, r.Artist, r.Album, nowMs);
            Fill(o, nowMs);
            return o;
        }

        /// <summary>The last polled reading with the metadata that may be shown now (between polls; no change detection).</summary>
        public MediaReading Show(MediaReading r, long nowMs)
        {
            MediaReading o = r.Copy();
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
            title = Clean(t); artist = Clean(ar); album = Clean(al);
            metaAt = nowMs;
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
            if (metaAt - changedAt < StaleHoldMs && nowMs - metaAt >= (title == null ? RetryMs : ConfirmMs)) return true;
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
            return title == prevTitle;
        }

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
    }
}
