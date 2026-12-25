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
//      AVRCP data) and held back for up to StaleHoldMs while metadata is requested again; then it is accepted (a song
//      can follow itself).
//   4. NeedsMetadata: at once after a change, then every BtRefreshMs on Bluetooth (AVRCP updates arrive late or not at
//      all), once per track on USB.
// Pure logic, C# 2.0; times are caller-supplied milliseconds (Environment.TickCount on the unit, fixed values in tests).
using System;

namespace Media.Core
{
    public sealed class TrackTracker
    {
        public const int StaleHoldMs = 4000, BtRefreshMs = 5000, RestartWindowS = 3;

        private string id;
        private int generation;
        private int lastPos = -1;
        private long changedAt, metaAt = -1;
        private string title, artist, album;   // accepted for the current generation
        private string prevTitle;             // the last title shown for the previous generation
        private MediaSource source;

        /// <summary>Increases on every track change; tag metadata requests with it.</summary>
        public int Generation { get { return generation; } }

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
                if (id != null) prevTitle = title;
                id = newId;
                generation++;
                changedAt = nowMs;
                metaAt = -1;
                title = artist = album = null;
            }
            source = r.Source;
            if (r.PositionS >= 0) lastPos = r.PositionS;
            // Metadata read in the same poll belongs to this generation.
            if (r.Title != null || r.Artist != null || r.Album != null) OnMetadata(generation, r.Title, r.Artist, r.Album, nowMs);
            o.Title = Shown(nowMs);
            o.Artist = o.Title == null && title != null ? null : artist;
            o.Album = o.Title == null && title != null ? null : album;
            return o;
        }

        /// <summary>Metadata answer for the request made at `gen`. Ignored if the track has changed since.</summary>
        public bool OnMetadata(int gen, string t, string ar, string al, long nowMs)
        {
            if (gen != generation) return false;
            title = Clean(t); artist = Clean(ar); album = Clean(al);
            metaAt = nowMs;
            return true;
        }

        /// <summary>True when metadata should be (re)read now for the current track.</summary>
        public bool NeedsMetadata(long nowMs)
        {
            if (id == null || source == MediaSource.Radio || source == MediaSource.Unknown || source == MediaSource.Other) return false;
            if (metaAt < 0) return true;
            if (Suspect(nowMs)) return true;
            return source == MediaSource.Bluetooth && nowMs - metaAt >= BtRefreshMs;
        }

        private string Shown(long nowMs)
        {
            if (title == null) return null;
            return Suspect(nowMs) ? null : title;
        }

        private bool Suspect(long nowMs)
        {
            return title != null && prevTitle != null && title == prevTitle && nowMs - changedAt < StaleHoldMs;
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

        private static MediaReading Copy(MediaReading r)
        {
            MediaReading o = new MediaReading();
            o.ServiceOk = r.ServiceOk; o.Source = r.Source; o.Deck = r.Deck; o.NoFiles = r.NoFiles;
            o.TrackNo = r.TrackNo; o.TrackCount = r.TrackCount; o.PositionS = r.PositionS; o.DurationS = r.DurationS;
            o.Title = r.Title; o.Artist = r.Artist; o.Album = r.Album; o.Shuffle = r.Shuffle; o.Repeat = r.Repeat;
            return o;
        }
    }
}
