// LastSong and its place in Steady (docs/59 §4): opening the app shows the song of last time, never for long and never over real news.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class LastSongTests
    {
        sealed class Shelf : ISongStore
        {
            public string[] Lines;
            public int Saves;
            public bool Broken;
            public string[] Load() { if (Broken) throw new InvalidOperationException("test"); return Lines; }
            public void Save(string[] l) { Saves++; if (Broken) throw new InvalidOperationException("test"); Lines = l; }
        }

        static readonly MediaContext Ctx = MediaTests.Context(Lang.It, true);

        static MediaModel M(MediaSource s, Deck d, string title)
        {
            MediaReading r = new MediaReading();
            r.Source = s; r.Deck = d; r.PositionS = 30; r.DurationS = 200; r.TrackNo = r.TrackCount = s == MediaSource.Usb ? 3 : 0;
            r.Title = title; r.Artist = title == null ? null : "Artist of " + title; r.Album = title == null ? null : "Album";
            return MediaDisplay.Build(r, Ctx);
        }

        static MediaModel Bt(string title) { return M(MediaSource.Bluetooth, Deck.Play, title); }

        static MediaModel Reading() { return MediaDisplay.Build(null, Ctx); }

        static LastSong Fresh(Shelf s) { LastSong l = new LastSong(s, null); l.Load(); return l; }

        /// <summary>For the mock-ups: a short song and one that needs two lines.</summary>
        public static MediaModel[] Openings(MediaContext c)
        {
            List<MediaModel> l = new List<MediaModel>();
            foreach (string t in new string[] { "Certe notti", "Una canzone dal titolo piuttosto lungo che va su due righe" })
            {
                MediaReading r = new MediaReading();
                r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play;
                r.Title = t; r.Artist = "Ligabue"; r.Album = "Buon compleanno Elvis";
                LastSong s = new LastSong(null, null);
                s.Shown(MediaDisplay.Build(r, c), 0);
                l.Add(s.Picture(MediaDisplay.Build(null, c), c.Language));
            }
            return l.ToArray();
        }

        [Test]
        public static void TheSongSurvivesASwitchOff()
        {
            Shelf shelf = new Shelf();
            LastSong a = Fresh(shelf);
            Assert.False(a.Known, "nothing the first time");
            Assert.True(a.Picture(Reading(), Lang.It) == null, "and no picture");
            a.Shown(Bt("Perché però 音楽"), 1000);
            a.Save(1000 + LastSong.SettleMs, false);
            MediaModel m = Fresh(shelf).Picture(Reading(), Lang.It);
            Assert.Equal("Perché però 音楽|Artist of Perché però 音楽|Album|Bluetooth", m.Title + "|" + m.Artist + "|" + m.Album + "|" + m.SourceLabel, "text");
            Assert.Equal("Track True '' '' -1", m.Kind + " " + m.Recalled + " '" + m.Elapsed + "' '" + m.Remaining + "' " + m.ProgressPermille, "no times: nobody knows them");
            Assert.False(m.ControlsShown || m.Playing || m.TitleIsFallback || m.TapForBluetooth, "nothing to press yet");
            Assert.Equal(MediaButton.None, CofanoLayout.Hit(m, 200, 200), "nor under the finger");
        }

        [Test]
        public static void TheFlashIsWrittenOncePerSong()
        {
            Shelf shelf = new Shelf();
            LastSong a = Fresh(shelf);
            for (int t = 0; t < 60000; t += 200) { a.Shown(Bt("Uno"), t); a.Save(t, false); }
            Assert.Equal(1, shelf.Saves, "one song");
            for (int i = 0; i < 20; i++) { a.Shown(Bt("Skip " + i), 60000 + i * 1000); a.Save(60000 + i * 1000, false); }
            Assert.Equal(1, shelf.Saves, "skipping through a list writes nothing");
            a.Save(80000, true);
            Assert.Equal(2, shelf.Saves, "leaving the app does");
            Assert.Equal("Skip 19", shelf.Lines[1], "the newest");
            a.Save(80001, true);
            Fresh(shelf).Save(1, true);
            Assert.Equal(2, shelf.Saves, "what is there already is not written again");
            a.Shown(Bt("Due"), 90000); a.Shown(Bt("Skip 19"), 91000); a.Save(200000, false);
            Assert.Equal(2, shelf.Saves, "nor a song that came back");
        }

        [Test]
        public static void ADamagedFileIsNoSong()
        {
            string[][] bad = { new string[0], new string[] { "VP2Media song 1", "Uno", "A", "B" }, new string[] { "VP2Media song 1", "Uno" }, new string[] { "VP2Media song 2", "Uno", "A", "B", "end" },
                new string[] { "VP2Media song 1", "", "A", "B", "end" }, new string[] { "VP2Media song 1", "Uno", "A", "B", "en" }, new string[] { "VP2Media song 1", "Uno", "A", "B", "end", "x" } };
            foreach (string[] l in bad)
            {
                Shelf s = new Shelf(); s.Lines = l;
                Assert.False(Fresh(s).Known, string.Join("/", l));
            }
            Shelf broken = new Shelf(); broken.Broken = true;
            LastSong a = Fresh(broken);
            Assert.False(a.Known, "a store that throws");
            a.Shown(Bt("Uno"), 0);
            for (int t = 0; t < 100000; t += 1000) a.Save(t, false);
            Assert.Equal(1, broken.Saves, "is not tried again and again for the same song");
            Assert.True(a.Known, "and the song is known while the app runs");
        }

        [Test]
        public static void OddTextsMakeAGoodFile()
        {
            Shelf shelf = new Shelf();
            LastSong a = Fresh(shelf);
            MediaModel m = Bt("Uno\r\ndue\nend"); m.Album = new string('x', 5000);
            a.Shown(m, 0);
            a.Save(0, true);
            Assert.Equal(5, shelf.Lines.Length, "five lines");
            Assert.True(shelf.Lines[1].IndexOf('\n') < 0 && shelf.Lines[1].IndexOf('\r') < 0, "one line each");
            Assert.Equal(LastSong.MaxChars, shelf.Lines[3].Length, "of a sane length");
            Assert.True(Fresh(shelf).Known, "read back");
            a.Shown(M(MediaSource.Usb, Deck.Play, "Dalla chiavetta"), 1);
            a.Save(2, true);
            Assert.True(shelf.Lines[1].StartsWith("Uno"), "a song from USB is not remembered: opening goes to Bluetooth");
        }

        static LastSong Known(string title) { LastSong l = new LastSong(null, null); l.Shown(Bt(title), 0); return l; }

        [Test]
        public static void OpeningShowsTheLastSongUntilTheNewOneIsThere()
        {
            Steady s = new Steady(Known("Uno"));
            foreach (MediaModel m in new MediaModel[] { Reading(), Reading(), Bt(null), Bt(null) })
            {
                MediaModel o = s.Apply(m, Ctx, 1000);
                Assert.Equal("Uno True", o.Title + " " + o.Recalled, "instead of reading");
                Assert.True(s.Bridging, "looked at again");
            }
            MediaModel live = s.Apply(Bt("Due"), Ctx, 2000);
            Assert.Equal("Due False", live.Title + " " + live.Recalled, "corrected at once");
            Assert.Equal("Musica dal telefono", After(Known("Uno"), 0, Bt(null), Steady.FirstMs).Title, "a phone without titles");
        }

        static MediaModel After(LastSong l, long t0, MediaModel m, long ms)
        {
            Steady s = new Steady(l);
            s.Apply(m, Ctx, t0);
            return s.Apply(m, Ctx, t0 + ms);
        }

        [Test]
        public static void RealNewsShowsOverTheLastSong()
        {
            MediaReading dead = new MediaReading(); dead.ServiceOk = false;
            foreach (MediaModel n in new MediaModel[] { M(MediaSource.Radio, Deck.Unknown, null), MediaDisplay.Build(dead, Ctx), M(MediaSource.Bluetooth, Deck.Unloaded, null),
                M(MediaSource.Usb, Deck.Loading, null), M(MediaSource.Usb, Deck.Play, "Tre") })
            {
                Steady s = new Steady(Known("Uno"));
                s.Apply(Reading(), Ctx, 0);
                Assert.True(object.ReferenceEquals(n, s.Apply(n, Ctx, 300)), n.Kind.ToString());
                Assert.Equal(n.Title == "Tre" ? "Tre" : "Uno", s.Apply(Reading(), Ctx, 600).Title, "then Bluetooth is asked for: a song again, the newest");
            }
        }

        [Test]
        public static void TheLastSongIsNotKeptForEver()
        {
            Assert.True(Steady.RecallMs > BluetoothFirst.ConnectMs + Steady.FirstMs, "long enough for the slowest good opening");
            Assert.True(After(Known("Uno"), 0, Reading(), Steady.RecallMs - 1).Recalled, "until the limit");
            Assert.Equal(MediaScreen.Waiting, After(Known("Uno"), 0, Reading(), Steady.RecallMs).Kind, "then it says that it is reading");
            // A song that was live and is bridged already: not a second time, also when that happens in the app's first seconds.
            Steady s = new Steady(Known("Zero"));
            s.Apply(Bt("Uno"), Ctx, 0);
            Assert.False(s.Apply(Reading(), Ctx, 100).Recalled, "bridged with its times");
            Assert.Equal(MediaScreen.Waiting, s.Apply(Reading(), Ctx, 100 + Steady.KeepMs).Kind, "at the end of the bridge");
            Assert.Equal(MediaScreen.Waiting, s.Apply(Reading(), Ctx, 300 + Steady.KeepMs).Kind, "and after");
        }

        [Test]
        public static void TheSameSongGoingOnDoesNotBlink()
        {
            Steady s = new Steady(Known("Uno"));
            TrackMotion motion = new TrackMotion(new UnitFont());
            motion.Apply(s.Apply(Reading(), Ctx, 0), 0, 0);
            MediaModel m = motion.Apply(s.Apply(Bt("Uno"), Ctx, 3000), 1, 3000);
            Assert.Equal("Uno 1000 1000", m.Title + " " + m.TitleFade + " " + m.SecondFade, "the text stays, only clock, ring and buttons come");
            Assert.Equal(150, m.ProgressPermille, "the ring is right at once");
            m = motion.Apply(s.Apply(Bt("Due"), Ctx, 6000), 2, 6000);
            Assert.True(m.Title == "Uno" && m.TitleFade < 1000, "another song: this one leaves");
            s = new Steady(Known("Uno"));
            motion = new TrackMotion(new UnitFont());
            motion.Apply(s.Apply(Reading(), Ctx, 0), 0, 0);
            m = motion.Apply(s.Apply(Bt("Due"), Ctx, 3000), 1, 3000);
            Assert.True(m.Title == "Due" && m.TitleFade < 1000 && !m.Recalled, "a wrong guess is put right at once, coming in");
        }
    }
}
