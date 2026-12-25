// BluetoothFirst (docs/59 §10): opening the app goes to Bluetooth by itself, as the MEDIA key does on the factory screen (owner's wish,
// 2026-12-25). Once per opening, and not when a USB track is there. Without a phone the unit would try for 3 s and go back to the radio
// (docs/03), so the request waits for one: the app may be opened before the phone has connected. Pure logic, C# 2.0.
using System;

namespace Media.Core
{
    public sealed class BluetoothFirst
    {
        public const int Tries = 2, RetryMs = 3000;      // the source follows within 0.5 s (docs/03, 2026-12-25)
        public const int ConnectMs = 8000;               // then the unit starts the phone's music itself, up to 3.2 s after the request

        public const int PhoneMs = 120000;               // how long it waits for a phone

        private long openedAt = -1;
        private int left = Tries;
        private long sentAt = -1;

        /// <summary>True: ask for Bluetooth now.</summary>
        public bool Due(MediaReading r, long nowMs)
        {
            if (left == 0 || r == null || !r.ServiceOk || r.Source == MediaSource.Unknown) return false;
            if (r.Source == MediaSource.Bluetooth || UsbHasMusic(r)) { left = 0; return false; }
            if (openedAt < 0) openedAt = nowMs;
            if (left == Tries && nowMs - openedAt > PhoneMs) { left = 0; return false; }
            if (r.NoPhone || (left < Tries && nowMs - sentAt < RetryMs)) return false;
            left--;
            sentAt = nowMs;
            return true;
        }

        /// <summary>Asked, and the answer may still come: nothing to tell the driver yet.</summary>
        public bool Pending(MediaReading r, long nowMs)
        {
            if (sentAt < 0 || r == null || !r.ServiceOk) return false;
            if (r.Source != MediaSource.Bluetooth) return nowMs - sentAt < RetryMs;
            return r.Deck == Deck.Loading && r.TrackCount <= 0 && nowMs - sentAt < ConnectMs;
        }

        /// <summary>The driver asked with a tap.</summary>
        public void Asked(long nowMs) { sentAt = nowMs; }

        static bool UsbHasMusic(MediaReading r)
        {
            return r.Source == MediaSource.Usb && r.TrackCount > 0 && !r.NoFiles
                && (r.Deck == Deck.Play || r.Deck == Deck.Pause || r.Deck == Deck.Stop || r.Deck == Deck.Seeking);
        }
    }
}
