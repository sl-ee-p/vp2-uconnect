// Album art (docs/59 §9): cover file bytes -> 140 px square of opaque pixels with the cover panel's rounded corners, kept
// per album within a memory cap. The unit ignores PNG alpha, so the corners are filled with the piece of background the
// cover sits on, as design.py does for the drawn images. Pure logic, C# 2.0; the decoder (file bytes -> pixels) and the
// Bitmap belong to the platform (src/MediaApp/ArtImages.cs).
using System;
using System.Collections.Generic;

namespace Media.Core
{
    /// <summary>0xAARRGGBB, row by row.</summary>
    public sealed class Pixels
    {
        public readonly int W, H;
        public readonly int[] Argb;
        public Pixels(int w, int h) : this(w, h, new int[w * h]) { }
        public Pixels(int w, int h, int[] argb)
        {
            if (w <= 0 || h <= 0 || argb.Length < w * h) throw new ArgumentException("pixels " + w.ToString() + "x" + h.ToString());
            W = w; H = h; Argb = argb;
        }
    }

    public interface IImageDecoder
    {
        /// <summary>Null when the data is not a picture it can read.</summary>
        Pixels Decode(byte[] data);
    }

    /// <summary>Looks at a cover file before it is decoded: a decoder given a huge or broken picture could take all memory.</summary>
    public static class ArtFile
    {
        public const int MaxBytes = 1 << 20, MinPx = 16, MaxPx = 1200;   // 1200 px: about 12 MB while it is decoded

        public static bool Usable(byte[] d)
        {
            int w, h;
            return d != null && d.Length <= MaxBytes && Size(d, out w, out h) && w >= MinPx && h >= MinPx && w <= MaxPx && h <= MaxPx;
        }

        /// <summary>Width and height from a JPEG or PNG header; false for anything else.</summary>
        public static bool Size(byte[] d, out int w, out int h)
        {
            w = h = 0;
            if (d.Length >= 24 && d[0] == 0x89 && d[1] == 'P' && d[2] == 'N' && d[3] == 'G')
            {
                if (d[16] != 0 || d[20] != 0) return false;   // 16 million pixels wide or high
                w = (d[17] << 16) | (d[18] << 8) | d[19];
                h = (d[21] << 16) | (d[22] << 8) | d[23];
                return true;
            }
            if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8) return false;
            int i = 2;
            while (i + 9 < d.Length)
            {
                if (d[i] != 0xFF) return false;
                int marker = d[i + 1];
                if (marker == 0xFF) { i++; continue; }                                        // fill byte
                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD8)) { i += 2; continue; }   // no length
                if (marker == 0xD9 || marker == 0xDA) return false;                            // picture data before a size
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                {
                    h = (d[i + 5] << 8) | d[i + 6];
                    w = (d[i + 7] << 8) | d[i + 8];
                    return true;
                }
                int len = (d[i + 2] << 8) | d[i + 3];
                if (len < 2) return false;
                i += 2 + len;
            }
            return false;
        }
    }

    public static class ArtImage
    {
        public const int CornerPx = 12;   // the cover panel's radius in design.py

        /// <summary>The middle square of src at px x px: averaged when it shrinks, nearest when it grows.</summary>
        public static Pixels Square(Pixels src, int px)
        {
            int side = Math.Min(src.W, src.H), x0 = (src.W - side) / 2, y0 = (src.H - side) / 2;
            Pixels o = new Pixels(px, px);
            for (int y = 0; y < px; y++)
            {
                int ya = y0 + (int)((long)y * side / px), yb = Math.Max(ya + 1, y0 + (int)((long)(y + 1) * side / px));
                for (int x = 0; x < px; x++)
                {
                    int xa = x0 + (int)((long)x * side / px), xb = Math.Max(xa + 1, x0 + (int)((long)(x + 1) * side / px));
                    long a = 0, r = 0, g = 0, b = 0;
                    for (int j = ya; j < yb; j++)
                        for (int i = xa, p = j * src.W + xa; i < xb; i++, p++)
                        {
                            int c = src.Argb[p], ca = (c >> 24) & 255;
                            a += ca; r += ((c >> 16) & 255) * ca; g += ((c >> 8) & 255) * ca; b += (c & 255) * ca;
                        }
                    int n = (xb - xa) * (yb - ya);
                    o.Argb[y * px + x] = a == 0 ? 0 : (int)(a / n) << 24 | (int)(r / a) << 16 | (int)(g / a) << 8 | (int)(b / a);
                }
            }
            return o;
        }

        /// <summary>art over the background patch of the same size, with rounded corners; every pixel opaque.</summary>
        public static Pixels Compose(Pixels art, Pixels patch)
        {
            if (art.W != patch.W || art.H != patch.H) throw new ArgumentException("patch size");
            Pixels o = new Pixels(art.W, art.H);
            for (int y = 0; y < art.H; y++)
                for (int x = 0; x < art.W; x++)
                {
                    int p = y * art.W + x;
                    int cover = Coverage(x, y, art.W, art.H) * ((art.Argb[p] >> 24) & 255) / 255;
                    o.Argb[p] = Over(art.Argb[p], patch.Argb[p], cover);
                }
            return o;
        }

        /// <summary>0..255: how much of the pixel lies inside the rounded square.</summary>
        static int Coverage(int x, int y, int w, int h)
        {
            double cx = x < CornerPx ? CornerPx : x >= w - CornerPx ? w - CornerPx : x + 0.5;
            double cy = y < CornerPx ? CornerPx : y >= h - CornerPx ? h - CornerPx : y + 0.5;
            double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
            double inside = CornerPx + 0.5 - Math.Sqrt(dx * dx + dy * dy);
            return inside >= 1 ? 255 : inside <= 0 ? 0 : (int)(inside * 255);
        }

        static int Over(int top, int under, int a)
        {
            int r = 0;
            for (int s = 0; s <= 16; s += 8)
            {
                int t = (top >> s) & 255, u = (under >> s) & 255;
                r |= (u + (t - u) * a / 255) << s;
            }
            return unchecked((int)0xFF000000) | r;
        }
    }

    /// <summary>Covers by album, at drawing size, least recently used out first. Written by the worker, read by the GUI.</summary>
    public sealed class ArtStore
    {
        /// <summary>About 25 covers of 78 KB. Albums known to have no cover are remembered too (a name each).</summary>
        public const int MaxBytes = 2000000, MaxNone = 200;

        private sealed class Entry { public string Album; public int Id; public Pixels Art; public long Used; }

        private readonly object gate = new object();
        private readonly Dictionary<string, Entry> byAlbum = new Dictionary<string, Entry>();
        private readonly Dictionary<int, Entry> byId = new Dictionary<int, Entry>();
        private readonly Dictionary<string, bool> none = new Dictionary<string, bool>();
        private int bytes, ids;
        private long clock;

        public int Bytes { get { lock (gate) { return bytes; } } }
        public int Count { get { lock (gate) { return byAlbum.Count; } } }

        /// <summary>Album and artist together: "Greatest Hits" exists many times. Null: no album, no cover.</summary>
        public static string Key(string album, string artist)
        {
            if (album == null || album.Trim().Length == 0) return null;
            return (album.Trim() + "|" + (artist ?? "").Trim()).ToLower(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>False: worth asking for.</summary>
        public bool Known(string album) { lock (gate) { return byAlbum.ContainsKey(album) || none.ContainsKey(album); } }

        public void PutNone(string album)
        {
            lock (gate)
            {
                if (none.Count >= MaxNone) none.Clear();
                none[album] = true;
            }
        }

        public void Put(string album, Pixels art)
        {
            lock (gate)
            {
                Entry old;
                if (byAlbum.TryGetValue(album, out old)) Drop(old);
                Entry e = new Entry();
                e.Album = album; e.Art = art; e.Id = ++ids; e.Used = ++clock;
                byAlbum[album] = e;
                byId[e.Id] = e;
                none.Remove(album);
                bytes += art.Argb.Length * 4;
                while (bytes > MaxBytes && byAlbum.Count > 1) Drop(Oldest(e));
            }
        }

        private Entry Oldest(Entry keep)
        {
            Entry o = null;
            foreach (Entry e in byAlbum.Values) if (e != keep && (o == null || e.Used < o.Used)) o = e;
            return o;
        }

        private void Drop(Entry e)
        {
            byAlbum.Remove(e.Album);
            byId.Remove(e.Id);
            bytes -= e.Art.Argb.Length * 4;
        }

        /// <summary>The cover's number, 0 when there is none. A cover read again gets a new number, so an image cached under
        /// the old one is never taken for it.</summary>
        public int Find(string album)
        {
            if (album == null) return 0;
            lock (gate)
            {
                Entry e;
                if (!byAlbum.TryGetValue(album, out e)) return 0;
                e.Used = ++clock;
                return e.Id;
            }
        }

        /// <summary>Null when it has been dropped meanwhile.</summary>
        public Pixels Get(int id)
        {
            lock (gate)
            {
                Entry e;
                return byId.TryGetValue(id, out e) ? e.Art : null;
            }
        }
    }

    public sealed class ArtAnswer
    {
        public int Generation;
        public string Album;
        public byte[] Data;    // null: the SDK says there is no cover
    }

    /// <summary>Asynchronous cover source; like IMetadataFeed.</summary>
    public interface IArtFeed
    {
        void Reset();
        void Request(int generation, string album, MediaSource source, long nowMs);
        void Hint(int hints, long nowMs);
        ArtAnswer Take(long nowMs);
    }

    /// <summary>Asks for the cover of the album on the screen and puts it into the store. A new track's cover may lag like its
    /// title, and nothing in a picture tells whose it is. So it is asked for only once the track is `settled`: played for
    /// TrackTracker.StaleHoldMs, or already under way when first seen. Skipping through songs therefore asks for nothing.</summary>
    public sealed class ArtLoader
    {
        private readonly IArtFeed feed;
        private readonly IImageDecoder decoder;
        private readonly ArtStore store;
        private readonly LogLine log;

        public ArtLoader(IArtFeed feed, IImageDecoder decoder, ArtStore store, LogLine log)
        {
            this.feed = feed; this.decoder = decoder; this.store = store; this.log = log;
            feed.Reset();
        }

        /// <summary>shown: the reading as displayed (no title while it is held back).</summary>
        public void Step(MediaReading shown, int generation, bool settled, int hints, long nowMs)
        {
            if (hints != 0) feed.Hint(hints, nowMs);
            string album = shown == null || shown.Title == null ? null : ArtStore.Key(shown.Album, shown.Artist);
            for (ArtAnswer a = feed.Take(nowMs); a != null; a = feed.Take(nowMs))
                if (a.Generation == generation && a.Album == album) Accept(a);
            if (settled && album != null && !store.Known(album)) feed.Request(generation, album, shown.Source, nowMs);
        }

        private void Accept(ArtAnswer a)
        {
            Pixels p = null;
            if (a.Data != null)
            {
                try { if (ArtFile.Usable(a.Data)) p = decoder.Decode(a.Data); }
                catch (Exception ex) { log("cover: " + ex.GetType().Name + " " + ex.Message); }   // OutOfMemory included
                if (p == null) log("cover not usable: " + a.Data.Length.ToString() + " bytes");
            }
            if (p == null) store.PutNone(a.Album);
            else store.Put(a.Album, ArtImage.Square(p, MediaLayout.CoverPx));
        }
    }
}
