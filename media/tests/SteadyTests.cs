// Steady (docs/59 §4): between two songs the screen shows a song, never a loading screen; and real news still shows.
using System;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class SteadyTests
    {
        static readonly MediaContext Ctx = MediaTests.Context(Lang.It, true);

        static MediaModel M(MediaSource s, Deck d, int pos, int dur, string title)
        {
            MediaReading r = new MediaReading();
            r.Source = s; r.Deck = d; r.PositionS = pos; r.DurationS = dur; r.TrackNo = r.TrackCount = s == MediaSource.Usb ? 3 : 0;
            r.Title = title; r.Artist = title == null ? null : "Artist of " + title;
            return MediaDisplay.Build(r, Ctx);
        }

        static MediaModel Bt(int pos, int dur, string title) { return M(MediaSource.Bluetooth, Deck.Play, pos, dur, title); }

        [Test]
        public static void ASkipGoesFromSongToSong()
        {
            Steady s = new Steady();
            s.Apply(Bt(100, 200, "Uno"), Ctx, 0);
            MediaModel m = s.Apply(Bt(0, 180, null), Ctx, 1000);
            Assert.Equal("Uno/Artist of Uno", m.Title + "/" + m.Artist, "the text waits for the new title");
            Assert.Equal("0:00", m.Elapsed, "the clock is the new song's");
            Assert.False(m.TitleIsFallback || m.BusyPhase >= 0, "nothing that looks like loading");
            m = s.Apply(Bt(0, 180, "Due"), Ctx, 1400);
            Assert.Equal("Due/Artist of Due", m.Title + "/" + m.Artist, "and changes in one go");
        }

        [Test]
        public static void WhateverThePhoneReportsInBetweenIsBridged()
        {
            Steady s = new Steady();
            s.Apply(Bt(100, 200, "Uno"), Ctx, 0);
            MediaModel[] odd = { M(MediaSource.Bluetooth, Deck.Stop, 0, 0, null), M(MediaSource.Bluetooth, Deck.Loading, 0, 0, null), M(MediaSource.Bluetooth, Deck.Unknown, 0, 0, null),
                M(MediaSource.Bluetooth, Deck.Unloaded, 0, 0, null), M(MediaSource.Bluetooth, Deck.Pause, 0, 180, null), M(MediaSource.Bluetooth, Deck.Seeking, 5, 180, null),
                Bt(0, 0, null), M(MediaSource.Unknown, Deck.Unknown, -1, -1, null) };
            for (int i = 0; i < odd.Length; i++)
            {
                MediaModel m = s.Apply(odd[i], Ctx, 1000 + i * 100);
                Assert.Equal("Track Uno True", m.Kind + " " + m.Title + " " + m.Playing, "reading " + i);
                Assert.True(m.ProgressPermille >= 0 && m.Elapsed.Length > 0, "ring and clock stay, reading " + i);
            }
        }

        [Test]
        public static void TheClockOfTheDayRunsOnAndMotionCannotSpoilTheKeptSong()
        {
            Steady s = new Steady();
            MediaModel a = s.Apply(Bt(100, 200, "Uno"), Ctx, 0);
            a.Title = ""; a.TitleFade = 400;                            // what TrackMotion may do to it afterwards
            MediaContext later = MediaTests.Context(Lang.It, true); later.Clock = "23:59";
            MediaModel m = s.Apply(MediaDisplay.Build(null, later), later, 500);
            Assert.Equal("Uno 1000 23:59", m.Title + " " + m.TitleFade + " " + m.Clock, "kept");
        }

        [Test]
        public static void RealNewsShowsAtOnce()
        {
            MediaReading dead = new MediaReading(); dead.ServiceOk = false;
            MediaModel[] news = { M(MediaSource.Radio, Deck.Unknown, -1, -1, null), MediaDisplay.Build(dead, Ctx), M(MediaSource.Usb, Deck.Unloaded, 0, 0, null), M(MediaSource.Usb, Deck.Play, 5, 100, "Tre") };
            foreach (MediaModel n in news)
            {
                Steady s = new Steady();
                s.Apply(Bt(100, 200, "Uno"), Ctx, 0);
                Assert.True(object.ReferenceEquals(n, s.Apply(n, Ctx, 100)), n.Kind.ToString());
                Assert.False(s.Apply(Bt(0, 180, null), Ctx, 200).Title == "Uno", "and the song before it is forgotten");
            }
        }

        [Test]
        public static void NothingIsKeptForEver()
        {
            Steady s = new Steady();
            s.Apply(Bt(100, 200, "Uno"), Ctx, 0);
            Assert.Equal("Uno", s.Apply(Bt(0, 180, null), Ctx, 1000).Title, "kept");
            Assert.True(s.Bridging, "the engine must look again without a new reading");
            Assert.Equal("Uno", s.Apply(Bt(5, 180, null), Ctx, 999 + Steady.KeepMs).Title, "until the limit");
            Assert.Equal("Musica dal telefono", s.Apply(Bt(6, 180, null), Ctx, 1000 + Steady.KeepMs).Title, "then it is said, without another wait");
            Assert.Equal("Musica dal telefono", s.Apply(Bt(0, 170, null), Ctx, 9000).Title, "a phone that sends no titles does not flicker");
            Assert.False(s.Bridging, "at rest");
            Steady lost = new Steady();
            lost.Apply(Bt(100, 200, "Uno"), Ctx, 0);
            lost.Apply(M(MediaSource.Bluetooth, Deck.Unloaded, 0, 0, null), Ctx, 100);
            Assert.Equal(MediaScreen.Disconnected, lost.Apply(M(MediaSource.Bluetooth, Deck.Unloaded, 0, 0, null), Ctx, 100 + Steady.LostMs).Kind, "a phone that is really gone");
        }

        [Test]
        public static void AHeldTitleOutlivesTheTrackersDoubt()
        {
            Assert.True(Steady.KeepMs >= TrackTracker.StaleHoldMs + TrackTracker.ConfirmMs, "a song that follows itself never drops out");
        }

        [Test]
        public static void OpeningGoesStraightToTheSong()
        {
            Steady s = new Steady();
            Assert.Equal(MediaScreen.Waiting, s.Apply(Bt(50, 200, null), Ctx, 0).Kind, "still reading, no stand-in title");
            Assert.True(s.Bridging, "looked at again");
            Assert.Equal("Uno", s.Apply(Bt(50, 200, "Uno"), Ctx, 700).Title, "the song");
            Steady none = new Steady();
            none.Apply(Bt(50, 200, null), Ctx, 0);
            Assert.Equal("Musica dal telefono", none.Apply(Bt(53, 200, null), Ctx, Steady.FirstMs).Title, "a phone without titles");
        }

        [Test]
        public static void AUsbTrackWithoutATitleShowsItsNumberSoon()
        {
            Steady s = new Steady();
            s.Apply(M(MediaSource.Usb, Deck.Play, 50, 200, "Uno"), Ctx, 0);
            Assert.Equal("Uno", s.Apply(M(MediaSource.Usb, Deck.Play, 0, 100, null), Ctx, 100).Title, "between two titles");
            Assert.Equal("Brano 3", s.Apply(M(MediaSource.Usb, Deck.Play, 2, 100, null), Ctx, 100 + Steady.UsbKeepMs).Title, "none came");
        }
    }
}
