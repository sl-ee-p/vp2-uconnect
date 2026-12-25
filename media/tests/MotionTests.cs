// Track and station change transitions (docs/59 §5): colour held, never the old text, only new lines fade.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class MotionTests
    {
        const int Tick = 200;

        static MediaReading Song(int no, string title, string artist, string album, int pos)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Usb; r.Deck = Deck.Play; r.TrackNo = no; r.TrackCount = 12; r.PositionS = pos; r.DurationS = 200 + no;
            r.Title = title; r.Artist = artist; r.Album = album;
            return r;
        }

        /// <summary>One frame per tick through the app's own chain: tracker, display model, motion.</summary>
        sealed class Player
        {
            readonly TrackTracker tracker = new TrackTracker();
            readonly TrackMotion motion = new TrackMotion();
            readonly MediaContext ctx;
            public long Now = 1000;

            public Player(MediaContext c) { ctx = c; }

            public MediaModel Frame(MediaReading r)
            {
                Now += Tick;
                ctx.NowMs = Now;
                MediaReading t = tracker.Apply(r, Now);
                return motion.Apply(MediaDisplay.Build(t, ctx), tracker.Generation, Now);
            }
        }

        static MediaContext Ctx() { return MediaTests.Context(Lang.It, false); }

        /// <summary>The mock-up strip: playing, the skip (title awaited), the new title's first two steps, done.</summary>
        public static List<MediaModel> Skip(MediaContext ctx)
        {
            Player p = new Player(ctx);
            List<MediaModel> l = new List<MediaModel>();
            for (int i = 0; i < 4; i++) p.Frame(Song(5, "Volare", "Domenico Modugno", "Nel blu dipinto di blu", 150));
            l.Add(p.Frame(Song(5, "Volare", "Domenico Modugno", "Nel blu dipinto di blu", 150)));
            for (int i = 0; i < 3; i++) l.Add(p.Frame(Song(6, null, null, null, 0)));
            for (int i = 0; i < 3; i++) l.Add(p.Frame(Song(6, "Vecchio frack", "Domenico Modugno", "Nel blu dipinto di blu", 1)));
            return l;
        }

        [Test]
        public static void SkippingInAnAlbumKeepsItsColourAndDropsTheOldText()
        {
            List<MediaModel> l = Skip(Ctx());
            int colour = l[0].CoverVariant;
            Assert.True(colour >= 0, "the album has a colour");
            foreach (MediaModel m in l) Assert.Equal(colour, m.CoverVariant, "no flash through the neutral colour");
            for (int i = 1; i <= 3; i++)
            {
                Assert.Equal("", l[i].Title + l[i].Artist + l[i].Album, "old text gone on the same poll, frame " + i);
                Assert.True(l[i].BusyPhase >= 0, "dots while the title is awaited");
            }
            Assert.Equal("Vecchio frack", l[4].Title, "new title");
            Assert.Equal(-1, l[4].BusyPhase, "no dots with it");
            Assert.Equal("400,750,1000", l[4].TitleFade + "," + l[5].TitleFade + "," + l[6].TitleFade, "fades in");
        }

        [Test]
        public static void AnotherAlbumTakesItsColourWithItsTitle()
        {
            Player p = new Player(Ctx());
            int a = p.Frame(Song(1, "Uno", "A", "Nel blu dipinto di blu", 100)).CoverVariant;
            MediaModel m = p.Frame(Song(2, "Due", "B", "A Night at the Opera", 0));
            Assert.False(a == m.CoverVariant, "new colour at once");
        }

        [Test]
        public static void WithoutMetadataTheFallbackShowsAndTheColourGoes()
        {
            Player p = new Player(Ctx());
            int a = p.Frame(Song(1, "Uno", "A", "Album", 100)).CoverVariant;
            MediaModel m = p.Frame(Song(2, null, null, null, 0));
            long start = p.Now;
            while (p.Now - start < Motion.PendingMs) m = p.Frame(Song(2, null, null, null, 1));
            Assert.Equal("Brano 2", m.Title, "track number once the wait is over");
            Assert.Equal(-1, m.BusyPhase, "dots gone");
            Assert.Equal(a, m.CoverVariant, "colour still held");
            while (p.Now - start < TrackTracker.StaleHoldMs) m = p.Frame(Song(2, null, null, null, 1));
            Assert.Equal(-1, m.CoverVariant, "an untagged track ends up neutral");
        }

        [Test]
        public static void NoDotsWhereTitlesAreNeverRead()
        {
            // The app today: metadata not proven on the unit (docs/57 R1b), so there is nothing to wait for.
            Player p = new Player(Ctx());
            p.Frame(Song(1, null, null, null, 100));
            MediaModel m = p.Frame(Song(2, null, null, null, 0));
            Assert.Equal("Brano 2", m.Title, "at once");
            Assert.Equal(-1, m.BusyPhase, "no dots");
        }

        [Test]
        public static void OnlyNewLinesFade()
        {
            Player p = new Player(Ctx());
            for (int i = 0; i < 4; i++) p.Frame(Song(1, "Uno", "Artista", "Album", 100));
            MediaModel m = p.Frame(Song(2, "Due", "Artista", "Album", 0));
            Assert.Equal(400, m.TitleFade, "new title fades");
            Assert.Equal(1000, m.ArtistFade, "same artist does not blink");
            Assert.Equal(1000, m.AlbumFade, "same album does not blink");
        }

        [Test]
        public static void ProgressSweepsBackOnceAndASeekJumps()
        {
            Player p = new Player(Ctx());
            for (int i = 0; i < 4; i++) p.Frame(Song(1, "Uno", "A", "B", 200));
            int before = p.Frame(Song(1, "Uno", "A", "B", 200)).ProgressPermille;
            int f1 = p.Frame(Song(2, "Due", "A", "B", 0)).ProgressPermille;
            int f2 = p.Frame(Song(2, "Due", "A", "B", 0)).ProgressPermille;
            int f3 = p.Frame(Song(2, "Due", "A", "B", 0)).ProgressPermille;
            Assert.True(before > f1 && f1 > f2 && f2 > f3, "sweep: " + before + " " + f1 + " " + f2 + " " + f3);
            Assert.Equal(0, f3, "ends at the real position");
            Assert.True(p.Frame(Song(2, "Due", "A", "B", 101)).ProgressPermille == 500, "a seek is not a track change: jumps");
        }

        [Test]
        public static void TheFirstTrackAndTheSwitchOffDoNotAnimate()
        {
            Player p = new Player(Ctx());
            Assert.Equal(1000, p.Frame(Song(1, "Uno", "A", "B", 100)).TitleFade, "first screen appears whole");
            Motion.Enabled = false;
            try
            {
                MediaModel m = p.Frame(Song(2, "Due", "A", "B", 0));
                Assert.Equal(1000, m.TitleFade, "no fade");
                Assert.Equal(0, m.ProgressPermille, "no sweep");
            }
            finally { Motion.Enabled = true; }
        }

        [Test]
        public static void RadioKeepsItsColourWhileTuning()
        {
            RadioMotion motion = new RadioMotion();
            MediaContext c = RadioTests.Ctx(Lang.It);
            RadioReading r = new RadioReading(); r.Band = Band.FM; r.Frequency = 102500; r.Ps = "RTL102.5";
            int a = motion.Apply(RadioDisplay.Build(r, c), 0).Variant;
            r.Ps = null; r.Tuning = true; r.Frequency = 99700;
            Assert.Equal(a, motion.Apply(RadioDisplay.Build(r, c), 9000).Variant, "held however long the tuner searches");
            r.Tuning = false;
            RadioModel m = motion.Apply(RadioDisplay.Build(r, c), 9200);
            Assert.Equal(a, m.Variant, "held while the name is awaited");
            Assert.True(m.Name == "" && m.BusyPhase >= 0, "dots, not a flash of 'no station name'");
            m = motion.Apply(RadioDisplay.Build(r, c), 9200 + Motion.PendingMs);
            Assert.Equal("Nessun nome stazione", m.Name, "then the fallback");
            r.Ps = "DEEJAY";
            m = motion.Apply(RadioDisplay.Build(r, c), 12000);
            Assert.True(m.Variant != a && m.NameFade < 1000, "the new station's own colour, name fading in");
        }

        [Test]
        public static void MixEndsAreExact()
        {
            Assert.Equal(0xFF000000u, Motion.Mix(0xFF000000, 0xFFFFFFFF, 0), "start");
            Assert.Equal(0xFFFFFFFFu, Motion.Mix(0xFF000000, 0xFFFFFFFF, 1000), "end");
            Assert.Equal(0xFF808080u, Motion.Mix(0xFFFFFFFF, 0xFF000000, 500), "downwards too");
        }
    }
}
