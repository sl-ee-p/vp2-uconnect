// Track and station change transitions (docs/59 §5): colour held, one song slides out and the next one in, only new lines move.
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
            public readonly TrackMotion Motion = new TrackMotion(new UnitFont());
            readonly MediaContext ctx;
            public long Now = 1000;

            public Player(MediaContext c) { ctx = c; }

            public MediaModel Frame(MediaReading r)
            {
                Now += Tick;
                ctx.NowMs = Now;
                MediaReading t = tracker.Apply(r, Now);
                return Motion.Apply(MediaDisplay.Build(t, ctx), tracker.Generation, Now);
            }
        }

        static MediaContext Ctx() { return MediaTests.Context(Lang.It, false); }

        static MediaReading Phone(string title, string artist, string album, int pos, int length)
        {
            MediaReading r = Song(0, title, artist, album, pos);
            r.Source = MediaSource.Bluetooth; r.TrackCount = 0; r.DurationS = length;
            return r;
        }

        /// <summary>One song after another as on the unit (with Steady), a picture every FrameMs from the moment the title is there.</summary>
        static List<MediaModel> Change(MediaContext ctx, MediaReading a, MediaReading b, bool back)
        {
            Steady steady = new Steady();
            TrackMotion motion = new TrackMotion(new UnitFont());
            List<MediaModel> l = new List<MediaModel>();
            l.Add(motion.Apply(steady.Apply(MediaDisplay.Build(a, ctx), ctx, 1000), 1, 1000));
            motion.Asked(back, 1900);
            long t = 2000;
            do { l.Add(motion.Apply(steady.Apply(MediaDisplay.Build(b, ctx), ctx, t), 2, t)); t += TrackMotion.FrameMs; } while (motion.Gliding);
            return l;
        }

        /// <summary>The mock-up strip: playing, then every picture of the change to the next song.</summary>
        public static List<MediaModel> Skip(MediaContext ctx)
        {
            return Change(ctx, Phone("Volare", "Domenico Modugno", "Nel blu dipinto di blu", 150, 200), Phone("Vecchio frack", "Domenico Modugno", "Tutto Modugno", 1, 210), false);
        }

        [Test]
        public static void OneSongLeavesAndTheNextOneComesInOverHalfASecond()
        {
            List<MediaModel> l = Skip(Ctx());
            string titles = "", fades = "", places = "";
            foreach (MediaModel m in l) { titles += m.Title.Substring(0, 2) + " "; fades += m.TitleFade + " "; places += m.TitleX + " "; }
            Assert.Equal("Vo Vo Vo Ve Ve Ve Ve ", titles, "the old one, then the new one, never nothing");
            Assert.Equal("1000 600 200 395 691 889 1000 ", fades, "out, and in");
            Assert.Equal("0 -2 -9 9 4 1 0 ", places, "to the left, and from the right, slower and slower");
        }

        [Test]
        public static void AfterOurPreviousButtonItGoesTheOtherWay()
        {
            List<MediaModel> l = Change(Ctx(), Phone("Uno", "A", "B", 9, 200), Phone("Due", "A", "B", 0, 210), true);
            Assert.True(l[1].TitleX > 0 && l[3].TitleX < 0, "right, then from the left: " + l[1].TitleX + " " + l[3].TitleX);
            TrackMotion m = new TrackMotion(new UnitFont());
            m.Apply(MediaDisplay.Build(Phone("Uno", "A", "B", 9, 200), Ctx()), 1, 0);
            m.Asked(true, 0);
            Assert.True(m.Apply(MediaDisplay.Build(Phone("Due", "A", "B", 0, 210), Ctx()), 2, TrackMotion.BackMs).TitleX < 0, "only for the change it asked for");
        }

        [Test]
        public static void ASongOfAnotherSourceComesInAtOnce()
        {
            TrackMotion motion = new TrackMotion(new UnitFont());
            motion.Apply(MediaDisplay.Build(Song(3, "Dalla chiavetta", "A", "B", 100), Ctx()), 1, 0);
            MediaModel m = motion.Apply(MediaDisplay.Build(Phone("Dal telefono", "C", "D", 0, 210), Ctx()), 2, 1000);
            Assert.True(m.Title == "Dal telefono" && m.TitleX > 0, "never the old source's song under the new icon");
        }

        [Test]
        public static void ASongThatChangesAgainOnTheWayGoesOnFromThere()
        {
            foreach (int at in new int[] { 100, 400 })
            {
                TrackMotion motion = new TrackMotion(new UnitFont());
                motion.Apply(MediaDisplay.Build(Phone("Uno", "A", "B", 9, 200), Ctx()), 1, 0);
                string seen = "";
                for (int t = 1000; t < 3000; t += 100)
                {
                    MediaModel m = motion.Apply(MediaDisplay.Build(t < 1000 + at ? Phone("Due", "C", "D", 0, 210) : Phone("Tre", "E", "F", 0, 220), Ctx()), t < 1000 + at ? 2 : 3, t);
                    if (!seen.EndsWith(m.Title + m.Artist + " ")) seen += m.Title + m.Artist + " ";
                }
                Assert.Equal(at == 100 ? "UnoA TreE " : "UnoA DueC TreE ", seen, "in order, texts of one song only, after " + at);
                Assert.False(motion.Gliding, "and it ends");
            }
        }

        [Test]
        public static void ALineThatStaysMovesOnlyIfItsPlaceChanges()
        {
            string longTitle = "La canzone dell'amore perduto e di tutte le altre cose";
            Assert.Equal(1000, Change(Ctx(), Phone("Uno", "A", "B", 9, 200), Phone("Due", "A", "B", 0, 210), false)[1].SecondFade, "same line, same place");
            Assert.True(Change(Ctx(), Phone("Uno", "A", null, 9, 200), Phone(longTitle, "A", null, 0, 210), false)[1].SecondFade < 1000, "a title in two lines pushes it down");
            Assert.True(Change(Ctx(), Phone("Uno", "A", "B", 9, 200), Phone("Uno", "A", "C", 0, 210), false)[1].TitleFade == 1000, "the same title on another album");
        }

        /// <summary>Everything that moves stays on the screen, also the longest line, and the texts never meet the control.</summary>
        [Test]
        public static void NothingLeavesTheScreenOnTheWay()
        {
            string wide = "Il cielo in una stanza e poi ancora un altro titolo molto lungo";
            foreach (bool back in new bool[] { false, true })
                foreach (MediaModel m in Change(Ctx(), Phone(wide, wide, wide, 150, 200), Phone(wide + " due", wide + " due", wide, 1, 210), back))
                    foreach (DrawOp o in CofanoLayout.Render(m, new UnitFont()))
                        Assert.True(o.X >= 0 && o.X + o.W + (o.Kind == DrawKind.Text ? Dirty.TextSlack : 0) <= 400, o.Text + o.Image + " at " + o.X);
        }

        [Test]
        public static void SkippingInAnAlbumKeepsItsColour()
        {
            Player p = new Player(Ctx());
            List<MediaModel> l = new List<MediaModel>();
            for (int i = 0; i < 5; i++) l.Add(p.Frame(Song(5, "Volare", "Domenico Modugno", "Nel blu dipinto di blu", 150)));
            int colour = l[0].CoverVariant;
            Assert.True(colour >= 0, "the album has a colour");
            for (int i = 0; i < 3; i++)
            {
                MediaModel m = p.Frame(Song(6, null, null, null, 0));
                Assert.Equal("", m.Title + m.Artist + m.Album, "without Steady the old text goes on the same poll, frame " + i);
                Assert.True(m.BusyPhase >= 0, "dots while the title is awaited");
                l.Add(m);
            }
            MediaModel first = p.Frame(Song(6, "Vecchio frack", "Domenico Modugno", "Nel blu dipinto di blu", 1));
            l.Add(first);
            Assert.True(first.Title == "Vecchio frack" && first.BusyPhase == -1 && first.TitleFade < 1000 && first.TitleX > 0, "the new title comes in at once, as nothing has to leave");
            foreach (MediaModel m in l) Assert.Equal(colour, m.CoverVariant, "no flash through the neutral colour");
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
        public static void TheRingRunsBackInWholePartsAndASeekJumps()
        {
            List<MediaModel> l = Change(Ctx(), Phone("Uno", "A", "B", 190, 200), Phone("Due", "A", "B", 8, 200), false);
            string ring = "";
            foreach (MediaModel m in l) ring += CofanoLayout.RingSteps(m.ProgressPermille) + " ";
            Assert.Equal("38 25 15 5 5 2 2 ", ring, "slower and slower, at most one image a picture, then exactly where it is");
            Player p = new Player(Ctx());
            for (int i = 0; i < 4; i++) p.Frame(Song(2, "Due", "A", "B", 0));
            Assert.Equal(500, p.Frame(Song(2, "Due", "A", "B", 101)).ProgressPermille, "a seek is not a track change: jumps");
        }

        sealed class Feed : IMediaFeed
        {
            public MediaReading Now;
            public int Polls;
            public string LastError { get { return ""; } }
            public MediaReading Poll() { Polls++; return Now.Copy(); }
        }

        /// <summary>The engine asks for a picture ten times a second only for that moment, and reads nothing but news meanwhile.</summary>
        [Test]
        public static void TheEngineRunsFastOnlyWhileASongChanges()
        {
            Feed f = new Feed();
            f.Now = Phone("Uno", "A", "B", 100, 200);
            MediaEvents ev = new MediaEvents();
            MediaEngine e = new MediaEngine(f, null, null, ev, null);
            PaperScreen paper = new PaperScreen();
            ScreenPainter painter = new ScreenPainter(new UnitFont());
            DateTime local = new DateTime(2026, 12, 27, 12, 0, 0);
            long t = 0, changedAt = -1, last = -1, end = -1;
            int pictures = 0, polls = 0;
            while (t < 20000)
            {
                if (changedAt < 0 && t >= 10000) { f.Now = Phone("Due", "C", "D", 0, 210); changedAt = t; e.Hurry(t); }
                bool changed = e.Step(t, local);
                if (changed) { paper.Show(painter.Ops(e.Frame), (int)t, false); paper.Check("at " + t); }
                if (changedAt >= 0 && end < 0)
                {
                    if (changed) { if (last >= 0) Assert.True(t - last >= 90, "never faster than the unit paints: " + (t - last)); last = t; pictures++; }
                    if (t == changedAt) polls = f.Polls;
                    if (e.Frame.Media.Title == "Due" && e.Frame.Media.TitleFade == 1000) { end = t; Assert.True(f.Polls - polls <= 1, "reads on the way: " + (f.Polls - polls)); }
                }
                int sleep = e.SleepMs(t);
                Assert.True(sleep >= 10, "sleeps");
                t += sleep;
            }
            Assert.True(end > 0 && end - changedAt <= 700, "over after " + (end - changedAt) + " ms");
            Assert.True(pictures >= 6 && pictures <= 7, "pictures: " + pictures);
            Assert.Equal("Due", e.Frame.Media.Title, "the next song stands");
        }

        [Test]
        public static void TheFirstTrackAndTheSwitchOffDoNotAnimate()
        {
            Player p = new Player(Ctx());
            Assert.Equal(1000, p.Frame(Song(1, "Uno", "A", "B", 100)).TitleFade, "first screen appears whole");
            Media.Core.Motion.Enabled = false;
            try
            {
                MediaModel m = p.Frame(Song(2, "Due", "A", "B", 0));
                Assert.Equal(1000, m.TitleFade, "no fade");
                Assert.Equal(0, m.ProgressPermille, "no sweep");
            }
            finally { Media.Core.Motion.Enabled = true; }
        }

        [Test]
        public static void RadioKeepsItsColourWhileTuning()
        {
            RadioMotion motion = new RadioMotion(new UnitFont());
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

        const string LongText = "Ora in onda: Vasco Rossi - Albachiara, dal vivo a San Siro 2024";

        static RadioReading Station(string rt)
        {
            RadioReading r = new RadioReading();
            r.Band = Band.FM; r.Frequency = 102500; r.Ps = "RTL102.5"; r.RadioText = rt; r.Pty = 10; r.Signal = 80;
            return r;
        }

        /// <summary>The mock-up strip: the RadioText at rest, and just after and well after each roll.</summary>
        public static List<RadioModel> Roll(MediaContext ctx)
        {
            RadioMotion motion = new RadioMotion(new UnitFont());
            List<RadioModel> l = new List<RadioModel>();
            foreach (long t in new long[] { 0, 2 * RadioMotion.RollMs, 2 * RadioMotion.RollMs + 1000 }) l.Add(motion.Apply(RadioDisplay.Build(Station(LongText), ctx), t));
            return l;
        }

        static string Shown(RadioModel m)
        {
            string s = "";
            foreach (DrawOp o in RadioLayout.Render(m, new UnitFont()))
                if (o.Kind == DrawKind.Text && o.Font == "FONT_18R" && o.X == MediaLayout.ColX && o.Y >= 100) s += (s.Length > 0 ? "/" : "") + o.Text;
            return s;
        }

        [Test]
        public static void LongRadioTextRollsThroughEveryWordAndRestarts()
        {
            RadioMotion motion = new RadioMotion(new UnitFont());
            MediaContext c = RadioTests.Ctx(Lang.It);
            string first = null, seen = "";
            int repaints = 0;
            string key = null;
            RadioModel m = null;
            int lines = RadioLayout.TextLines(RadioDisplay.Build(Station(LongText), c), new UnitFont()).Length;
            Assert.Equal(3, lines, "three lines for two rows");
            long cycle = (lines - 2 + 3) * RadioMotion.RollMs;
            for (long t = 0; t < cycle; t += Tick)
            {
                m = motion.Apply(RadioDisplay.Build(Station(LongText), c), t);
                string s = Shown(m);
                if (first == null) first = s;
                if (t < 2 * RadioMotion.RollMs) Assert.Equal(first, s, "rests at the start");
                Assert.True(s.IndexOf("…") < 0, "never cut: " + s);
                seen += " " + s.Replace("/", " ");
                if (RadioDisplay.Key(m) != key) { key = RadioDisplay.Key(m); repaints++; }
            }
            foreach (string w in LongText.Split(' ')) Assert.True(seen.IndexOf(w) >= 0, "shown: " + w);
            Assert.Equal(lines - 2, m.TextOffset, "rests at the end");
            Assert.True(repaints <= 5, "few repaints: " + repaints);
            Assert.Equal(first, Shown(motion.Apply(RadioDisplay.Build(Station(LongText), c), cycle)), "starts again");
        }

        [Test]
        public static void ShortRadioTextStaysAndARollFadesOnlyTheNewLine()
        {
            RadioMotion motion = new RadioMotion(new UnitFont());
            MediaContext c = RadioTests.Ctx(Lang.It);
            string key = RadioDisplay.Key(motion.Apply(RadioDisplay.Build(Station("Linus e Nicola"), c), 0));
            for (long t = 0; t < 60000; t += Tick)
                Assert.Equal(key, RadioDisplay.Key(motion.Apply(RadioDisplay.Build(Station("Linus e Nicola"), c), t)), "no repaint for a text that fits");
            RadioModel m = Roll(c)[1];
            Assert.Equal(1, m.TextOffset, "one line up");
            Assert.Equal(1, m.TextFadeFrom, "the line that stays does not blink");
            Assert.Equal(400, m.TextFade, "the new one fades in");
        }

        [Test]
        public static void AGapInTheRadioTextDoesNotRestartItANewTextDoes()
        {
            RadioMotion motion = new RadioMotion(new UnitFont());
            MediaContext c = RadioTests.Ctx(Lang.It);
            motion.Apply(RadioDisplay.Build(Station(LongText), c), 0);
            motion.Apply(RadioDisplay.Build(Station(LongText), c), 6000);
            motion.Apply(RadioDisplay.Build(Station(null), c), 6200);
            Assert.Equal(1, motion.Apply(RadioDisplay.Build(Station(LongText), c), 6400).TextOffset, "goes on");
            RadioModel m = motion.Apply(RadioDisplay.Build(Station("Adesso: " + LongText), c), 6600);
            Assert.Equal(0, m.TextOffset, "a new text starts at its first line");
            Assert.True(m.TextFade < 1000 && m.TextFadeFrom == 0, "and fades in whole");
        }

        [Test]
        public static void ControlCharactersInRadioTextBecomeSpaces()
        {
            Assert.Equal("Vasco Rossi", RadioDisplay.Build(Station("Vasco\nRossi\r"), RadioTests.Ctx(Lang.It)).Text, "RDS line break and end mark");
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
