// MetadataReader: title, artist and album of the current track from the factory playlist (docs/57 R1b/R1c).
// A wrong GetCurrentPlaylist killed our probe and the unit reset
// (docs/58), so the read happens only when BOTH are true:
//   1. WM_MEDIA_BROWSE_CURRENT_PLAYLIST (0x812) has arrived since the request: without messages nothing is ever read;
//   2. GetCurrentPlaylistInfo then reports NumberOfResults > 0: rows of this very request are stored. A late message of an
//      older request therefore cannot trigger a read of the new, still empty list. (TotalNumberOfResults stays 0.)
// Items and rows count from 1; row 0 lies before the SDK's buffer and is what crashed (docs/58 §8).
// One request at a time (each opens a native handle that only GetCurrentPlaylist closes), one item per request, given up
// after TimeoutMs (Bluetooth, one row, about 0.1 s on the unit: BtTimeoutMs) and then not repeated for BackoffMs (the
// first failure in a row on Bluetooth: AgainMs). An answer carries the generation it was asked for; the engine drops
// it when the track has changed since.
// Bluetooth (docs/58 §9, STATIC): the answer is one row, title, artist and album of the track that plays, whatever Start says; more than one row
// must never be asked for. USB answers with the title only: any other field is garbage, so only the title is asked for.
// Proven on the unit on 2026-12-25: USB from item 1, Bluetooth. Not seen yet: USB with Start > 1.
using System;
using System.Collections.Generic;
using Continental.Audio;
using Continental.Media;
using Media.Core;

namespace Vp2Media
{
    public sealed class MetadataReader : IMetadataFeed, IPlayerHook
    {
        public const int TimeoutMs = 10000, BtTimeoutMs = 4000, BackoffMs = 5000, AgainMs = 1000, InfoEveryMs = 250;

        private readonly LogLine log;
        private IMediaPlayerContentBrowser usb, bt;
        private readonly Queue<MetadataAnswer> answers = new Queue<MetadataAnswer>();

        private IMediaPlayerContentBrowser asked;    // null: no request running
        private MediaPlayerTypes.RequestElements request;
        private int generation;
        private bool exact, hinted, failed;
        private long askedAt, lastInfo, notBefore;

        public MetadataReader(LogLine log) { this.log = log; }

        public void AudioReady(IAudio a) { }

        public void PlayerReady(IMediaPlayer p, MediaSource s)
        {
            IMediaPlayerContentBrowser b = p.GetBrowsingControl();
            if (s == MediaSource.Usb) usb = b; else bt = b;
        }

        /// <summary>A new engine counts its generations anew: the running request may finish, but its answer is nobody's.</summary>
        public void Reset() { generation = -1; answers.Clear(); }

        public void Resume(long nowMs) { Reset(); askedAt = nowMs; }

        public void Request(int gen, MediaReading track, long nowMs)
        {
            if (asked != null || nowMs < notBefore) return;
            bool onUsb = track.Source == MediaSource.Usb;
            IMediaPlayerContentBrowser b = onUsb ? usb : track.Source == MediaSource.Bluetooth ? bt : null;
            if (b == null || (onUsb && track.TrackNo <= 0)) return;
            request = new MediaPlayerTypes.RequestElements();
            request.Start = onUsb ? (uint)track.TrackNo : 1;
            request.NumberOfResults = 1;
            MediaPlayerTypes.BrowseTypeValues want = new MediaPlayerTypes.BrowseTypeValues();
            want.Title = true;
            want.Artist = want.Album = !onUsb;
            hinted = false;
            MediaPlayerTypes.MediaBrowsingError e;
            try { e = b.BrowseCurrentPlaylist(ref request, want); }
            catch (Exception ex) { Failed("BrowseCurrentPlaylist: " + ex.GetType().Name, nowMs); return; }
            if (e != MediaPlayerTypes.MediaBrowsingError.NO_ERROR) { Failed("BrowseCurrentPlaylist: " + e, nowMs); return; }
            asked = b;
            generation = gen;
            exact = onUsb;
            askedAt = nowMs;
            lastInfo = nowMs - InfoEveryMs;
        }

        public void Hint(int hints, long nowMs)
        {
            if ((hints & EventHint.PlaylistReady) != 0 && asked != null) hinted = true;
        }

        public MetadataAnswer Take(long nowMs)
        {
            if (asked != null) Advance(nowMs);
            return answers.Count > 0 ? answers.Dequeue() : null;
        }

        private void Advance(long nowMs)
        {
            int limit = exact ? TimeoutMs : BtTimeoutMs;         // exact: USB
            if (nowMs - askedAt >= limit) { Failed("playlist not ready after " + limit.ToString() + " ms", nowMs); return; }
            if (!hinted || nowMs - lastInfo < InfoEveryMs) return;
            lastInfo = nowMs;
            try
            {
                MediaPlayerTypes.RequestInfo info;
                MediaPlayerTypes.MediaBrowsingError e = asked.GetCurrentPlaylistInfo(request.Handle, out info);
                if (e != MediaPlayerTypes.MediaBrowsingError.NO_ERROR || info.NumberOfResults == 0) return;
                request.Start = 1;                       // the first stored row, whichever item was asked for
                request.NumberOfResults = 1;
                MediaPlayerTypes.MetaDataItem[] items;
                e = asked.GetCurrentPlaylist(ref request, out items);
                asked = null;
                if (e != MediaPlayerTypes.MediaBrowsingError.NO_ERROR || items == null || items.Length == 0) { Failed("GetCurrentPlaylist: " + e, nowMs); return; }
                failed = false;
                if (generation < 0) return;
                MetadataAnswer a = new MetadataAnswer();
                a.Generation = generation; a.Exact = exact;
                a.Title = items[0].TitleName; a.Artist = items[0].ArtistName; a.Album = items[0].AlbumName;
                answers.Enqueue(a);
            }
            catch (Exception ex) { Failed("playlist: " + ex.GetType().Name + " " + ex.Message, nowMs); }
        }

        private void Failed(string why, long nowMs)
        {
            asked = null;
            notBefore = nowMs + (exact || failed ? BackoffMs : AgainMs);
            failed = true;
            log("metadata: " + why);
        }
    }
}
