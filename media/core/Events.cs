// Factory SDK window messages as hints (docs/57 R1c, docs/59 §7). A message only says "look now": its parameters are never
// used as data, because what the unit sends, and in which order, is not known yet. So a late, repeated or reordered
// message costs at most a few extra reads and can never put wrong text on the screen. Polling goes on as before.
// Off until the app's window is known (Enabled): Post ignores everything.
// Pure logic, C# 2.0. Post runs on the GUI thread, Take on the worker.
using System;

namespace Media.Core
{
    /// <summary>What a message is about; values are bits, so a burst collapses into one set of flags.</summary>
    public static class EventHint
    {
        public const int None = 0, State = 1, PlaylistReady = 2, ArtReady = 4, Radio = 8, Track = 16, Time = 32;

        /// <summary>WM_AUDIO_* 0x750.., WM_MEDIA_* 0x800.., WM_BC_AMFM 0xB00.. (docs/47).</summary>
        public static int Of(int msg)
        {
            switch (msg)
            {
                case 0x751: case 0x753:                                   // entertainment source, its state
                case 0x800: case 0x801: case 0x802:                       // device, deck status, deck event
                case 0x805: case 0x806: case 0x809:                       // random, repeat, media event
                    return State;
                case 0x803: case 0x804: case 0x807: return State | Track; // track position, track and time information
                case 0x812: return PlaylistReady;                         // WM_MEDIA_BROWSE_CURRENT_PLAYLIST
                case 0x80E: return ArtReady;                              // WM_MEDIA_CTRL_ALBUM_ART
                case 0xB00: case 0xB01: case 0xB03: case 0xB04: case 0xB05: case 0xB07:   // tuner state, station, presets, frequency, text
                    return Radio;
                case 0x808: return Time;                                  // the position, once a second while playing (unit, 2026-12-25)
                default: return None;   // volume, mute, errors
            }
        }
    }

    public sealed class MediaEvents
    {
        private readonly object gate = new object();
        private int flags;

        public bool Enabled;

        /// <summary>True when the worker should be woken.</summary>
        public bool Post(int msg)
        {
            if (!Enabled) return false;
            int h = EventHint.Of(msg);
            if (h == EventHint.None) return false;
            lock (gate) { flags |= h; }
            return true;
        }

        public int Take()
        {
            lock (gate) { int f = flags; flags = 0; return f; }
        }
    }
}
