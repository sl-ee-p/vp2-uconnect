// MediaCommands: play, pause, next, previous, and Bluetooth as the source (docs/57 R2, docs/59 §10). Every one of these calls has run
// on the unit (docs/03, 2026-12-25). NEXT and PREVIOUS always move by one: the native SDK ignores the second argument (STATIC).
using System;
using Continental.Audio;
using Continental.Media;
using Media.Core;

namespace Vp2Media
{
    public sealed class MediaCommands : IPlayerHook
    {
        private IAudio audio;
        private IMediaPlayer usb, bt;

        public void AudioReady(IAudio a) { audio = a; }
        public void PlayerReady(IMediaPlayer p, MediaSource s) { if (s == MediaSource.Usb) usb = p; else bt = p; }

        public bool Send(Command c)
        {
            if (c.What == AppCommand.Bluetooth) return audio != null && audio.SetEntertainmentSource(AudioTypes.AudioSource.ENTERTAINMENT_BT);
            IMediaPlayer p = c.Source == MediaSource.Usb ? usb : c.Source == MediaSource.Bluetooth ? bt : null;
            if (p == null) return false;
            switch (c.What)
            {
                case AppCommand.Play: return p.SetDeckStatus(MediaPlayerTypes.DeckStatus.PLAY);
                case AppCommand.Pause: return p.SetDeckStatus(MediaPlayerTypes.DeckStatus.PAUSE);
                case AppCommand.Next: return p.SetTrackPosition(MediaPlayerTypes.TrackSelection.NEXT, 1);
                case AppCommand.Previous: return p.SetTrackPosition(MediaPlayerTypes.TrackSelection.PREVIOUS, 1);
                default: return false;
            }
        }
    }
}
