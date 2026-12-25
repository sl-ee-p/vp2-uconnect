// MediaCommands: play, pause, next, previous (docs/57 R2, docs/59 §10). PENDING: compiled only with VP2_MEDIA_COMMANDS, and even
// then nothing is sent while MediaContext.ControlsEnabled is false. These calls change what the car plays: each kind needs the
// owner's go before its first use. Open: whether SetTrackPosition(NEXT) wants 0 or 1 as its second argument.
using System;
using Continental.Audio;
using Continental.Media;
using Media.Core;

namespace Vp2Media
{
    public sealed class MediaCommands : IPlayerHook
    {
        private IMediaPlayer usb, bt;

        public void AudioReady(IAudio a) { }
        public void PlayerReady(IMediaPlayer p, MediaSource s) { if (s == MediaSource.Usb) usb = p; else bt = p; }

        public bool Send(Command c)
        {
            IMediaPlayer p = c.Source == MediaSource.Usb ? usb : c.Source == MediaSource.Bluetooth ? bt : null;
            if (p == null) return false;
            switch (c.What)
            {
                case AppCommand.Play: return p.SetDeckStatus(MediaPlayerTypes.DeckStatus.PLAY);
                case AppCommand.Pause: return p.SetDeckStatus(MediaPlayerTypes.DeckStatus.PAUSE);
                case AppCommand.Next: return p.SetTrackPosition(MediaPlayerTypes.TrackSelection.NEXT, 0);
                case AppCommand.Previous: return p.SetTrackPosition(MediaPlayerTypes.TrackSelection.PREVIOUS, 0);
                default: return false;
            }
        }
    }
}
