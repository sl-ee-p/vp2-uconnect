// Album art (docs/59 §9): file check, scaling, corners on the background, the store's memory cap, the image budget.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class ArtTests
    {
        const int Opaque = unchecked((int)0xFF000000);

        static Pixels Plain(int w, int h, int argb)
        {
            Pixels p = new Pixels(w, h);
            for (int i = 0; i < p.Argb.Length; i++) p.Argb[i] = argb;
            return p;
        }

        static byte[] Jpeg(int w, int h)
        {
            return new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 1, 2, 0xFF, 0xFF, 0xC2, 0, 11, 8, (byte)(h >> 8), (byte)h, (byte)(w >> 8), (byte)w, 1, 0, 0, 0, 0xFF, 0xD9 };
        }

        [Test]
        public static void OnlySensiblePicturesAreDecoded()
        {
            int w, h;
            Assert.True(ArtFile.Size(Jpeg(600, 500), out w, out h) && w == 600 && h == 500, "progressive JPEG after an APP0 and a fill byte");
            Assert.True(ArtFile.Usable(Jpeg(600, 500)), "usable");
            Assert.False(ArtFile.Usable(Jpeg(4000, 4000)), "48 MB once decoded");
            Assert.False(ArtFile.Usable(Jpeg(0, 0)), "no size");
            Assert.False(ArtFile.Usable(null), "nothing");
            Assert.False(ArtFile.Usable(new byte[0]), "empty");
            Assert.False(ArtFile.Usable(new byte[ArtFile.MaxBytes + 1]), "too large a file");
            Random rnd = new Random(1);
            for (int n = 0; n < 20000; n++)
            {
                byte[] d = n % 2 == 0 ? Jpeg(600, 500) : new byte[rnd.Next(40)];
                for (int k = rnd.Next(1, 8); k > 0 && d.Length > 0; k--) d[rnd.Next(d.Length)] = (byte)rnd.Next(256);
                if (d.Length > 0 && n % 3 == 0) Array.Resize(ref d, rnd.Next(d.Length));
                ArtFile.Usable(d);                                       // must neither throw nor hang
            }
        }

        [Test]
        public static void TheMiddleSquareIsAveraged()
        {
            Pixels src = new Pixels(400, 200);
            for (int y = 0; y < 200; y++)
                for (int x = 0; x < 400; x++) src.Argb[y * 400 + x] = Opaque | (x < 100 || x >= 300 ? 0xFF0000 : (x + y) % 2 == 0 ? 0x0000FF : 0x000000);
            Pixels q = ArtImage.Square(src, 100);
            Assert.Equal(100, q.W, "size");
            for (int i = 0; i < q.Argb.Length; i++) Assert.Equal(Opaque | 0x00007F, q.Argb[i], "red sides cut, blue and black averaged, at " + i);
            Pixels big = ArtImage.Square(Plain(20, 20, Opaque | 0x123456), 140);
            Assert.Equal(Opaque | 0x123456, big.Argb[140 * 139 + 139], "a small cover grows");
        }

        [Test]
        public static void CornersShowTheBackgroundAndEverythingIsOpaque()
        {
            int white = -1, green = Opaque | 0x00FF00;
            Pixels o = ArtImage.Compose(Plain(140, 140, white), Plain(140, 140, green));
            foreach (int c in new int[] { 0, 139, 139 * 140, 139 * 140 + 139 }) Assert.Equal(green, o.Argb[c], "corner " + c);
            Assert.Equal(white, o.Argb[70 * 140 + 70], "middle");
            Assert.Equal(white, o.Argb[70], "middle of the top edge");
            int mixed = 0;
            foreach (int p in o.Argb)
            {
                Assert.Equal(Opaque, p & Opaque, "opaque");
                if (p != white && p != green) mixed++;
            }
            Assert.True(mixed > 20 && mixed < 200, "smooth corner edges: " + mixed);
            o = ArtImage.Compose(Plain(140, 140, 0x00FFFFFF), Plain(140, 140, green));
            Assert.Equal(green, o.Argb[70 * 140 + 70], "a transparent cover shows the background, never garbage");
        }

        [Test]
        public static void TheStoreDropsTheLeastRecentlyUsedAlbum()
        {
            ArtStore s = new ArtStore();
            int first = 0;
            for (int i = 0; i < 100; i++)
            {
                s.Put("album " + i, Plain(140, 140, Opaque | i));
                if (i == 0) first = s.Find("album 0"); else s.Find("album 0");   // keeps being played
                Assert.True(s.Bytes <= ArtStore.MaxBytes, "cap: " + s.Bytes);
            }
            Assert.Equal(25, s.Count, "25 covers");
            Assert.Equal(first, s.Find("album 0"), "the one in use stays");
            Assert.Equal(0, s.Find("album 1"), "the oldest went");
            Assert.Equal(99, s.Get(s.Find("album 99")).Argb[0] & 0xFFFFFF, "the newest is there");
            int id = s.Find("album 99");
            s.Put("album 99", Plain(140, 140, Opaque));
            Assert.True(s.Find("album 99") != id && s.Get(id) == null, "read again: a new number, the old one is gone");
        }

        [Test]
        public static void AlbumsAreKeptApartByArtistAndMissingCoversRemembered()
        {
            Assert.False(ArtStore.Key("Greatest Hits", "Queen") == ArtStore.Key("Greatest Hits", "ABBA"), "same title, other artist");
            Assert.Equal(ArtStore.Key(" Arrival ", "ABBA"), ArtStore.Key("arrival", "Abba "), "spelling");
            Assert.Null(ArtStore.Key("  ", "ABBA"), "no album, no cover");
            ArtStore s = new ArtStore();
            Assert.False(s.Known("x"), "worth asking");
            s.PutNone("x");
            Assert.True(s.Known("x") && s.Find("x") == 0, "not asked again, placeholder");
            for (int i = 0; i < 1000; i++) s.PutNone("n" + i);
            Assert.True(s.Known("n999"), "bounded list, latest kept");
        }

        static MediaModel Track(int art, int variant)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Usb; r.Deck = Deck.Play; r.TrackNo = 1; r.TrackCount = 9; r.PositionS = 5; r.DurationS = 100; r.Title = "T";
            MediaModel m = MediaDisplay.Build(r, new MediaContext());
            m.ArtId = art; m.CoverVariant = variant;
            return m;
        }

        static string CoverOf(List<DrawOp> ops)
        {
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Image && o.W == MediaLayout.CoverPx) return o.Image;
            return null;
        }

        [Test]
        public static void TheCoverIsDrawnOnItsOwnBackground()
        {
            ScreenPainter p = new ScreenPainter(new ApproxMeasurer());
            string name = CoverOf(p.Ops(Track(7, 3)));
            Assert.Equal("art:7:bg_track_v3_n", name, "number and background");
            int id; string bg;
            Assert.True(MediaLayout.IsArt(name, out id, out bg) && id == 7 && bg == "bg_track_v3_n", "read back");
            Assert.False(MediaLayout.IsArt("cover_v3_n", out id, out bg), "an ordinary image");
        }

        [Test]
        public static void CoversHaveTheirOwnBudget()
        {
            ScreenPainter p = new ScreenPainter(new ApproxMeasurer());
            int covers = 0;
            for (int i = 1; i <= 60; i++)
            {
                string c = CoverOf(p.Ops(Track(i, i % 8)));
                Assert.NotNull(c, "always something there");
                if (c.StartsWith("art:")) covers++;
            }
            Assert.Equal(ImageBudget.MaxArtBytes / (140 * 140 * 4), covers, "then placeholders");
            Assert.True(p.Budget.ArtBytes <= ImageBudget.MaxArtBytes && p.Budget.OptionalBytes <= ImageBudget.MaxOptionalBytes, "both limits");
            Assert.True(CoverOf(p.Ops(Track(1, 1))).StartsWith("art:1:"), "one already drawn stays available");
            Assert.True(p.Budget.TotalBytes <= 9500000, "all together: " + p.Budget.TotalBytes);
        }
    }
}
