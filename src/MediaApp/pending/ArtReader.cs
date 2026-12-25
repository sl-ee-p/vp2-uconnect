// ArtReader: the current track's cover from the factory player (docs/57 R1b/R1c, docs/59 §9). PENDING: compiled only with
// VP2_ART. GetAlbumArt starts a request on every call (proven, 2026-12-25) and GetAlbumArtData has never run on the unit.
// So: one request at a time; the data is read only after WM_MEDIA_CTRL_ALBUM_ART (0x80E) has arrived since the request, once
// per message; given up after TimeoutMs, then not asked again for BackoffMs. Without VP2_EVENTS no message ever
// arrives and nothing is read.
// Unproven besides the call: the data's length is not given, and nothing tells the SDK how large our buffer is. It is
// 1 MB; what was written is found by a fill pattern. Run 3b (docs/61) shows the real size of a 20 KB cover first.
using System;
using System.Runtime.InteropServices;
using Continental.Audio;
using Continental.Media;
using Media.Core;

namespace Vp2Media
{
    public sealed class ArtReader : IArtFeed, IPlayerHook
    {
        public const int TimeoutMs = 10000, BackoffMs = 5000;
        private const byte Fill = 0xA5;

        private readonly LogLine log;
        private IMediaPlayer usb, bt, asked;    // asked null: no request running
        private int generation;
        private string album;
        private bool hinted;
        private long askedAt, notBefore;
        private ArtAnswer answer;
        private IntPtr buffer = IntPtr.Zero;    // kept: one allocation for the life of the process
        private byte[] copy;

        public ArtReader(LogLine log) { this.log = log; }

        public void AudioReady(IAudio a) { }
        public void PlayerReady(IMediaPlayer p, MediaSource s) { if (s == MediaSource.Usb) usb = p; else bt = p; }

        public void Reset() { generation = -1; answer = null; }

        public void Request(int gen, string albumKey, MediaSource source, long nowMs)
        {
            if (asked != null || nowMs < notBefore) return;
            IMediaPlayer p = source == MediaSource.Usb ? usb : source == MediaSource.Bluetooth ? bt : null;
            if (p == null) return;
            hinted = false;
            generation = gen;
            album = albumKey;
            try
            {
                ushort handle = 0;
                MediaPlayerTypes.AlbumArtReturn r = p.GetAlbumArt(ref handle);
                if (r == MediaPlayerTypes.AlbumArtReturn.NO_DATA) { Answer(null); notBefore = nowMs + BackoffMs; return; }
                if (r == MediaPlayerTypes.AlbumArtReturn.ERROR) { Failed("GetAlbumArt: " + r, nowMs); return; }
                asked = p;
                askedAt = nowMs;
            }
            catch (Exception ex) { Failed("GetAlbumArt: " + ex.GetType().Name, nowMs); }
        }

        public void Hint(int hints, long nowMs)
        {
            if ((hints & EventHint.ArtReady) != 0 && asked != null) hinted = true;
        }

        public ArtAnswer Take(long nowMs)
        {
            if (asked != null) Advance(nowMs);
            ArtAnswer a = answer;
            answer = null;
            return a;
        }

        private void Advance(long nowMs)
        {
            if (nowMs - askedAt >= TimeoutMs) { Failed("not ready after " + TimeoutMs.ToString() + " ms", nowMs); return; }
            if (!hinted) return;
            hinted = false;
            try
            {
                if (buffer == IntPtr.Zero) { buffer = Marshal.AllocHGlobal(ArtFile.MaxBytes); copy = new byte[ArtFile.MaxBytes]; }
                for (int i = 0; i < copy.Length; i++) copy[i] = Fill;
                Marshal.Copy(copy, 0, buffer, copy.Length);
                MediaPlayerTypes.AlbumArtReturn r = asked.GetAlbumArtData(buffer);
                if (r == MediaPlayerTypes.AlbumArtReturn.DATA_PENDING) return;      // a message for an older request
                asked = null;
                if (r == MediaPlayerTypes.AlbumArtReturn.NO_DATA) { Answer(null); return; }
                if (r != MediaPlayerTypes.AlbumArtReturn.SUCCESS) { Failed("GetAlbumArtData: " + r, nowMs); return; }
                Marshal.Copy(buffer, copy, 0, copy.Length);
                int n = copy.Length;
                while (n > 0 && copy[n - 1] == Fill) n--;
                byte[] data = new byte[n];
                Buffer.BlockCopy(copy, 0, data, 0, n);
                Answer(data);
            }
            catch (Exception ex) { Failed("cover: " + ex.GetType().Name + " " + ex.Message, nowMs); }
        }

        private void Answer(byte[] data)
        {
            if (generation < 0) return;
            answer = new ArtAnswer();
            answer.Generation = generation; answer.Album = album; answer.Data = data;
        }

        private void Failed(string why, long nowMs)
        {
            asked = null;
            notBefore = nowMs + BackoffMs;
            log("cover: " + why);
        }
    }
}
