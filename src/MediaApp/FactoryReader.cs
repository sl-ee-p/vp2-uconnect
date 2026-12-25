// FactoryReader: one poll of the factory audio/media services -> Media.Core.MediaReading (docs/59). Shared by the app
// (src/MediaApp) and its Mono rehearsal against the fake SDK (tools/tests/test_media_app.py, docs/01 rule 9).
//
// Only calls PROVEN on the unit (docs/03, 2026-12-25 R1/R1b) are used:
//   IAudio: getAudioCoreInterface, CurrentEntertainmentAudioSource
//   IMediaPlayer: createInstance(USB_MTP_IPOD, true) and createInstance(BT_MEDIA, true), each once per process (the
//   native SDK caches the first instance per type, docs/57), GetDeckStatus, GetMediaEvent, GetTrackInformation,
//   GetTimeInformation, GetTimePosition, GetRandomMode, GetRepeatMode.
// Titles and messages: MetadataReader.cs, EventClient.cs. Not used until proven: album art, every command (R2).
using System;
using System.Collections.Generic;
using Continental.Audio;
using Continental.Media;
using Media.Core;

namespace Vp2Media
{
    /// <summary>Told about each factory object as it is created; only the pending parts use it (Wiring.cs).</summary>
    public interface IPlayerHook
    {
        void AudioReady(IAudio a);
        void PlayerReady(IMediaPlayer p, MediaSource s);
    }

    public sealed class FactoryReader : IMediaFeed
    {
        public readonly List<IPlayerHook> Hooks = new List<IPlayerHook>();

        private IAudio audio;
        private IMediaPlayer usb, bt;
        private const int RetryPolls = 4;        // failed polls between two attempts to create a player
        private int usbWait, btWait;
        private int failures;

        // A player is created once per process (the native SDK keeps the first one per type); only a creation that failed is
        // tried again, and meanwhile the poll counts as failed: the screen says so instead of showing an empty track.

        /// <summary>Consecutive failed polls; the screen shows "service not available" from the third on.</summary>
        public int Failures { get { return failures; } }

        private string lastError = "";
        public string LastError { get { return lastError; } }

        public MediaReading Poll()
        {
            MediaReading r = new MediaReading();
            try
            {
                if (audio == null)
                {
                    audio = AudioCoreFactory.getAudioCoreInterface();
                    for (int i = 0; i < Hooks.Count; i++) Hooks[i].AudioReady(audio);
                }
                AudioTypes.AudioSource src = audio.CurrentEntertainmentAudioSource;
                r.Source = MapSource(src);
                r.AmFm = src == AudioTypes.AudioSource.ENTERTAINMENT_TUNER_AM || src == AudioTypes.AudioSource.ENTERTAINMENT_TUNER_FM;
                IMediaPlayer p = r.Source == MediaSource.Usb ? Usb() : r.Source == MediaSource.Bluetooth ? Bt() : null;
                if (p != null) ReadPlayer(p, r);
                if (r.Source == MediaSource.Bluetooth) r.TrackNo = r.TrackCount = 0;     // always 1 of 1 there (unit, 2026-12-25): says nothing
                if (r.Source == MediaSource.Radio || r.Source == MediaSource.Other || (r.Source == MediaSource.Usb && r.TrackCount <= 0)) r.NoPhone = NoPhone();
                failures = 0;
                lastError = "";
            }
            catch (Exception ex)
            {
                failures++;
                lastError = ex.GetType().Name + ": " + ex.Message;
                r = new MediaReading();
                r.ServiceOk = failures < 3;
            }
            return r;
        }

        /// <summary>While another source plays, the Bluetooth player reads LOAD_CONNECT with a phone connected and UNLOAD_DISCONNECT
        /// without (unit, 2026-12-25). Not known counts as a phone.</summary>
        private bool NoPhone()
        {
            try { return Bt().GetDeckStatus() == MediaPlayerTypes.DeckStatus.UNLOAD_DISCONNECT; }
            catch (Exception) { return false; }
        }

        private IMediaPlayer Usb()
        {
            if (usb == null)
            {
                if (usbWait > 0) { usbWait--; throw new InvalidOperationException("no USB player"); }
                usbWait = RetryPolls;
                usb = Created(MediaPlayer.createInstance(MediaPlayerTypes.MediaType.USB_MTP_IPOD, true), MediaSource.Usb);
            }
            return usb;
        }

        private IMediaPlayer Bt()
        {
            if (bt == null)
            {
                if (btWait > 0) { btWait--; throw new InvalidOperationException("no Bluetooth player"); }
                btWait = RetryPolls;
                bt = Created(MediaPlayer.createInstance(MediaPlayerTypes.MediaType.BT_MEDIA, true), MediaSource.Bluetooth);
            }
            return bt;
        }

        private IMediaPlayer Created(IMediaPlayer p, MediaSource s)
        {
            if (p == null) throw new InvalidOperationException("createInstance(" + s + ") gave no player");
            for (int i = 0; i < Hooks.Count; i++) Hooks[i].PlayerReady(p, s);
            return p;
        }

        private static void ReadPlayer(IMediaPlayer p, MediaReading r)
        {
            r.Deck = MapDeck(p.GetDeckStatus());
            MediaPlayerTypes.MediaEvent ev = p.GetMediaEvent();
            r.NoFiles = ev == MediaPlayerTypes.MediaEvent.FILE_TRACK_NOT_FOUND || ev == MediaPlayerTypes.MediaEvent.FILTER_WITH_NO_MEDIA_FILE_TRACK;
            MediaPlayerTypes.TrackInformation ti;
            p.GetTrackInformation(out ti);
            r.TrackCount = (int)ti.CurrentNumberOfTracks;
            r.TrackNo = (int)ti.CurrentRelativeTrackPosition;
            MediaPlayerTypes.TimeInformation tm;
            p.GetTimeInformation(out tm);
            r.DurationS = (int)tm.TotalTrackTime;          // seconds (unit: 120 for the 120 s test track)
            uint pos;
            p.GetTimePosition(out pos);
            r.PositionS = (int)pos;                         // seconds (unit: 28 -> 54 over 26 s)
            if (r.Source == MediaSource.Bluetooth) return;    // reads 11 and 2 there: neither on nor off (unit, 2026-12-25)
            r.Shuffle = p.GetRandomMode() == MediaPlayerTypes.RandomMode.ON;
            r.Repeat = p.GetRepeatMode() == MediaPlayerTypes.RepeatMode.ON;
        }

        public static MediaSource MapSource(AudioTypes.AudioSource s)
        {
            switch (s)
            {
                case AudioTypes.AudioSource.ENTERTAINMENT_USB:
                case AudioTypes.AudioSource.ENTERTAINMENT_USB_2:
                    return MediaSource.Usb;
                case AudioTypes.AudioSource.ENTERTAINMENT_BT:
                    return MediaSource.Bluetooth;
                case AudioTypes.AudioSource.ENTERTAINMENT_TUNER_AM:
                case AudioTypes.AudioSource.ENTERTAINMENT_TUNER_FM:
                case AudioTypes.AudioSource.ENTERTAINMENT_DAB:
                case AudioTypes.AudioSource.ENTERTAINMENT_SDARS:
                    return MediaSource.Radio;
                case AudioTypes.AudioSource.UNKNOWN:
                    return MediaSource.Unknown;
                default:
                    return MediaSource.Other;
            }
        }

        public static Deck MapDeck(MediaPlayerTypes.DeckStatus d)
        {
            switch (d)
            {
                case MediaPlayerTypes.DeckStatus.PLAY: return Deck.Play;
                case MediaPlayerTypes.DeckStatus.PAUSE: return Deck.Pause;
                case MediaPlayerTypes.DeckStatus.STOP:
                case MediaPlayerTypes.DeckStatus.STOP_FFRW: return Deck.Stop;
                case MediaPlayerTypes.DeckStatus.LOAD_CONNECT:
                case MediaPlayerTypes.DeckStatus.READ_ANALYSIS: return Deck.Loading;
                case MediaPlayerTypes.DeckStatus.UNLOAD_DISCONNECT:
                case MediaPlayerTypes.DeckStatus.MEDIA_TIMEOUT: return Deck.Unloaded;
                case MediaPlayerTypes.DeckStatus.SEARCH_FORWARD:
                case MediaPlayerTypes.DeckStatus.SEARCH_BACKWARD:
                case MediaPlayerTypes.DeckStatus.FAST_FORWARD:
                case MediaPlayerTypes.DeckStatus.FAST_BACKWARD: return Deck.Seeking;
                default: return Deck.Unknown;
            }
        }
    }
}
