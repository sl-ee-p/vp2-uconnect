// EventClient: registers the app's window with the factory SDK for WM_AUDIO_* / WM_MEDIA_* messages (docs/57 R1c,
// docs/59 §7). PENDING: compiled only with VP2_EVENTS (tools/build_media_app.py never sets it for the shipped app) until
// RegisterAudioClient and RegisterMediaPlayerClient are proven on the unit (docs/57 runs 1 and 2, docs/01 rule 9).
// Rehearsed against the fake SDK in src/MediaApp/rehearsal/. Every registration is undone in Close; a refused or failing
// registration is logged and the app simply goes on polling. Runs on the worker thread, like every factory call.
using System;
using System.Collections.Generic;
using Continental.Audio;
using Continental.Media;
using Media.Core;

namespace Vp2Media
{
    public sealed class EventClient : IPlayerHook
    {
        private readonly IntPtr window;
        private readonly LogLine log;
        private IAudio audio;
        private readonly List<IMediaPlayer> players = new List<IMediaPlayer>();
        private bool open, audioOn;
        private readonly List<IMediaPlayer> playersOn = new List<IMediaPlayer>();

        public EventClient(IntPtr window, LogLine log) { this.window = window; this.log = log; }

        /// <summary>The worker starts: register what is known, and from now on every player as it is created.</summary>
        public void Open()
        {
            open = true;
            if (audio != null) Add(audio);
            for (int i = 0; i < players.Count; i++) Add(players[i]);
        }

        public void AudioReady(IAudio a) { audio = a; if (open) Add(a); }

        public void PlayerReady(IMediaPlayer p, MediaSource s) { players.Add(p); if (open) Add(p); }

        private void Add(IAudio a)
        {
            if (audioOn) return;
            try { audioOn = a.RegisterAudioClient(window); log("audio client registered: " + audioOn); }
            catch (Exception ex) { log("RegisterAudioClient: " + ex.GetType().Name + " " + ex.Message); }
        }

        private void Add(IMediaPlayer p)
        {
            if (playersOn.Contains(p)) return;
            try
            {
                bool ok = p.RegisterMediaPlayerClient(window);
                if (ok) playersOn.Add(p);
                log("media client registered: " + ok);
            }
            catch (Exception ex) { log("RegisterMediaPlayerClient: " + ex.GetType().Name + " " + ex.Message); }
        }

        /// <summary>The worker ends: undo every registration, each on its own so one failure does not keep the others. One
        /// that cannot be undone (service down) still counts as registered: it is not made a second time, and undone next time.</summary>
        public void Close()
        {
            open = false;
            for (int i = playersOn.Count - 1; i >= 0; i--)
            {
                try { playersOn[i].UnregisterMediaPlayerClient(window); playersOn.RemoveAt(i); }
                catch (Exception ex) { log("UnregisterMediaPlayerClient: " + ex.GetType().Name + " " + ex.Message); }
            }
            if (!audioOn) return;
            try { audio.UnregisterAudioClient(window); audioOn = false; }
            catch (Exception ex) { log("UnregisterAudioClient: " + ex.GetType().Name + " " + ex.Message); }
        }
    }
}
