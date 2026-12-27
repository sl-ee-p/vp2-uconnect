// Event path (docs/59 §7): a song change repaints at once; late, doubled and reordered messages never bring back an old
// title and never lead to a playlist read before the list is ready (docs/58).
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Tests;
using Vp2Fake;

namespace Rehearsal
{
    public static class EventTests
    {
        const int TrackInfo = 0x804, DeckStatus = 0x801, TimePosition = 0x808, SourceChanged = 0x751, PlaylistReady = 0x812;

        static Rig New()
        {
            Rig.Fresh();
            Rig r = new Rig();
            r.After = delegate(Rig x) { x.NoStaleTitle(); };
            return r;
        }

        /// <summary>Milliseconds from a track change until the new title is there; nothing but the two songs may show in between.</summary>
        static int TimeToChange(bool messages, int phase)
        {
            Rig r = New();
            World.FillMs = 130;                                          // measured on the unit (docs/03)
            List<Song> l = Rig.Album(4);
            r.PlayUsb(l, 1);
            r.Run(5000 + phase);
            Assert.Equal(l[0].Title, r.Model.Title, "first title read");
            int t0 = FakeClock.Now;
            r.PlayUsb(l, 2);
            if (messages) Rig.Notify(TrackInfo);
            while (r.Model.Title != l[1].Title) { Assert.Equal("Track " + l[0].Title, r.Model.Kind + " " + r.Model.Title, "in between"); r.Step(); }
            return FakeClock.Now - t0;
        }

        [Test]
        public static void ASongChangeGoesFromSongToSong()
        {
            int worstWith = 0, worstWithout = 0;
            for (int phase = 0; phase < 500; phase += 50)
            {
                worstWith = Math.Max(worstWith, TimeToChange(true, phase));
                worstWithout = Math.Max(worstWithout, TimeToChange(false, phase));
            }
            Assert.True(worstWith <= 400 + TrackMotion.LeaveMs, "with a message, one request: " + worstWith);
            Assert.True(worstWithout >= worstWith && worstWithout <= 900, "polling is still the fallback: " + worstWithout);
        }

        [Test]
        public static void AnOrdinarySkipShowsItsTitleSoon()
        {
            foreach (string source in new string[] { Rig.Usb, Rig.Bt })
            {
                Rig r = New();
                World.FillMs = 300;
                List<Song> l = Rig.Album(12);
                if (source == Rig.Usb) r.PlayUsb(l, 1); else r.PlayBt(l[0], 0);
                r.Run(8000);
                for (int i = 1; i < 12; i++)
                {
                    int t0 = FakeClock.Now;
                    if (source == Rig.Usb) r.PlayUsb(l, i + 1); else r.PlayBt(l[i], 400);
                    Rig.Notify(TrackInfo);
                    while (r.Model.Title != l[i].Title) r.Step();
                    Assert.True(FakeClock.Now - t0 <= 1100, source + ": " + (FakeClock.Now - t0) + " ms");
                    r.Run(i % 3 == 0 ? 1500 : 9000);
                }
            }
        }

        [Test]
        public static void TheTitleInBetweenTwoFastSkipsGoesWithinTwoSeconds()
        {
            // The worst case for the app: both skips between two polls, and not one message about them.
            Rig r = New();
            r.After = null;
            World.FillMs = 300;
            List<Song> l = Rig.Album(9);
            int worst = 0, seen = 0;
            for (int i = 0; i < 40; i++)
            {
                r.PlayBt(l[i % 9], 0);
                r.Run(9000 + i * 37 % 500);
                r.PlayBt(l[(i + 1) % 9], 400);
                FakeClock.Advance(150);
                r.PlayBt(l[(i + 2) % 9], 400);
                int wrong = 0, t0 = FakeClock.Now;
                while (FakeClock.Now - t0 < 6000)
                {
                    int t = FakeClock.Now;
                    r.Step();
                    if (r.Model.Title == l[(i + 1) % 9].Title) wrong += FakeClock.Now - t;
                }
                if (wrong > 0) seen++;
                worst = Math.Max(worst, wrong);
                Assert.Equal(l[(i + 2) % 9].Title, r.Model.Title, "the right one in the end");
            }
            Console.WriteLine("double skip: title in between seen in " + seen + " of 40, at most " + worst + " ms");
            Assert.True(worst <= 2000, "gone after the confirming read: " + worst + " ms");
        }

        [Test]
        public static void AMessageBeforeTheDataIsFollowedUp()
        {
            Rig r = New();
            List<Song> l = Rig.Album(4);
            r.PlayUsb(l, 1);
            r.Run(5000);
            int t0 = FakeClock.Now;
            Rig.Notify(TrackInfo);                                     // the message comes first ...
            FakeClock.After(100, delegate { r.PlayUsb(l, 2); });       // ... the SDK's values 100 ms later
            while (r.Model.Counter != "2 di 4") r.Step();
            Assert.True(FakeClock.Now - t0 < 400, "seen by a follow-up read: " + (FakeClock.Now - t0));
        }

        [Test]
        public static void AMessageStormDoesNotBecomeAReadStorm()
        {
            Rig r = New();
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(5000);
            int polls = r.Engine.Polls;
            for (int i = 0; i < 1000; i++) FakeClock.After(i, delegate { Rig.Notify(DeckStatus); Rig.Notify(TimePosition); });
            r.Run(1000);
            Assert.True(r.Engine.Polls - polls <= 21, "at most one read per 50 ms: " + (r.Engine.Polls - polls));
            polls = r.Engine.Polls;
            r.Run(10000);
            Assert.True(r.Engine.Polls - polls <= 24, "back to 2 polls a second");
        }

        [Test]
        public static void TimePositionMessagesAloneCauseNoReads()
        {
            Rig r = New();
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(5000);
            int polls = r.Engine.Polls;
            for (int i = 0; i < 20; i++) FakeClock.After(i * 500, delegate { Rig.Notify(TimePosition); });
            r.Run(10000);
            Assert.True(r.Engine.Polls - polls <= 21, "" + (r.Engine.Polls - polls));
        }

        static void Skips(int delay, bool twice, bool swap, string source, int lag)
        {
            Rig r = New();
            FakeWin.ChaosDelayMs = delay; FakeWin.ChaosDouble = twice; FakeWin.ChaosSwap = swap;
            string what = source + " delay=" + delay + " double=" + twice + " swap=" + swap + " lag=" + lag;
            List<Song> l = Rig.Album(12);
            int[] gaps = { 6000, 200, 900, 300, 7000, 1500, 2500, 100, 100, 9000, 400, 8000 };
            int titled = 0;
            for (int round = 0; round < 6; round++)
                for (int i = 0; i < gaps.Length; i++)
                {
                    int no = (round * 5 + i * 7) % 12 + 1;
                    if (source == Rig.Usb) r.PlayUsb(l, no); else r.PlayBt(l[no - 1], lag);
                    Rig.Notify(TrackInfo);
                    Rig.Notify(DeckStatus);
                    r.Run(gaps[i]);
                    if (gaps[i] >= 6000) { titled++; Assert.Equal(l[no - 1].Title, r.Model.Title, "title there after " + gaps[i] + " ms, " + what); }
                }
            Assert.True(titled >= 24, "titles were really shown");
            Assert.Equal(0, World.NativeFaults, "no read of a list that is not ready: " + what);
            Assert.True(World.MaxOpenHandles <= 1, "one browse request at a time: " + World.MaxOpenHandles);
        }

        [Test]
        public static void LateDoubledAndReorderedMessagesNeverShowAnOldTitle()
        {
            World.Reset();
            foreach (string source in new string[] { Rig.Usb, Rig.Bt })
                foreach (int delay in new int[] { 0, 130, 700 })
                    foreach (bool twice in new bool[] { false, true })
                        foreach (bool swap in new bool[] { false, true })
                            foreach (int lag in new int[] { 0, 1200, 2500 })
                                if (source == Rig.Bt || lag == 0) Skips(delay, twice, swap, source, lag);
        }

        [Test]
        public static void LostMessagesCostATitleNeverAWrongOne()
        {
            Rig r = New();
            FakeWin.ChaosLose = true;
            List<Song> l = Rig.Album(12);
            int right = 0;
            for (int i = 0; i < 40; i++)
            {
                r.PlayUsb(l, i * 5 % 12 + 1);
                Rig.Notify(TrackInfo);
                r.Run(20000);                                            // long enough for a give-up and a second request
                if (r.Model.Title == l[i * 5 % 12].Title) right++;
            }
            Assert.True(right >= 35, "titles recover by a new request: " + right + " of 40");
            Assert.True(World.MaxOpenHandles <= 1, "handles");
        }

        [Test]
        public static void AReadyMessageForAnOlderRequestDoesNotReadTheNewList()
        {
            Rig r = New();
            List<Song> l = Rig.Album(4);
            World.FillMs = 3000;
            r.PlayUsb(l, 1);
            r.Run(200);
            for (int i = 0; i < 10; i++) { Rig.Notify(PlaylistReady); r.Run(200); }   // ready messages, but the list is empty
            Assert.Equal("Brano 1", r.Model.Title, "nothing read, track number shown");
            r.Run(4000);
            Assert.Equal(l[0].Title, r.Model.Title, "read once it is really ready");
        }

        [Test]
        public static void WithoutMessagesThePlaylistIsNeverRead()
        {
            Rig r = New();
            r.Pump = false;
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(60000);
            Assert.Equal("Brano 1", r.Model.Title, "no message, no title");
            Assert.True(World.MaxOpenHandles <= 1, "requests do not pile up");
            Assert.True(r.Log.FindAll(delegate(string s) { return s.StartsWith("metadata:"); }).Count <= 5, "backs off");
        }

        [Test]
        public static void APhoneWithoutNumbersOrDurationIsCorrectedSoon()
        {
            // Skipped within the first 3 s, no duration, no track number: only the title itself tells (docs/59 §7).
            Rig r = New();
            r.After = null;
            Song a = new Song("Prima", "X", "Y", 0), b = new Song("Seconda", "X", "Y", 0);
            World.FillMs = 300;
            r.PlayBt(a, 0);
            r.Run(1000);
            Assert.Equal("Prima", r.Model.Title, "first");
            r.PlayBt(b, 0);
            Rig.Notify(TrackInfo);
            r.Run(1000);
            Assert.Equal("Seconda", r.Model.Title, "a track message re-reads the title at once");
            r.PlayBt(a, 0);                                             // and with no message: at the 5 s refresh
            r.Run(TrackTracker.BtRefreshMs + 1000);
            Assert.Equal("Prima", r.Model.Title, "refresh");
        }

        [Test]
        public static void SourceMessageSwitchesTheScreenAtOnce()
        {
            Rig r = New();
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(5100);
            World.Source = Rig.Fm;
            Rig.Notify(SourceChanged);
            int t0 = FakeClock.Now;
            while (r.Model.Kind == MediaScreen.Track) r.Step();
            Assert.True(FakeClock.Now - t0 <= 260, "" + (FakeClock.Now - t0));
        }

        [Test]
        public static void EveryRegistrationIsUndoneAndRedone()
        {
            Rig r = New();
            r.PlayUsb(Rig.Album(4), 1);
            r.Run(1000);
            r.PlayBt(Rig.Album(4)[1], 0);
            r.Run(1000);
            Assert.Equal(3, World.Clients, "audio, USB, Bluetooth");
            r.Session.Close();
            Assert.Equal(0, World.Clients, "all undone when the screen goes away");
            r.Reopen();
            Assert.Equal(0, World.Clients, "nothing before the first poll: that one is in a hurry");
            r.Run(100);
            Assert.Equal(3, World.Clients, "and back");
            r.Session.Close();
            r.Session.Close();
            Assert.Equal(0, World.Clients, "closing twice is harmless");
        }

        [Test]
        public static void AnAnswerFromBeforeTheScreenWasClosedIsNobodys()
        {
            Rig r = New();
            List<Song> l = Rig.Album(4);
            r.PlayUsb(l, 1);
            World.FillMs = 2500;
            r.Run(500);                                                 // request for track 1 is running
            r.PlayUsb(l, 3);
            r.Reopen();                                 // both engines call their first track generation 1
            r.Run(8000);
            Assert.Equal(l[2].Title, r.Model.Title, "track 3's own title in the end (track 1's never shown: checked every step)");
        }

        /// <summary>The unit's own beat: one message a second while a song plays (docs/59 §12).</summary>
        static void Beat(Rig r, Func<bool> on)
        {
            FakeWin.Every(1000, delegate { return false; }, delegate
            {
                if (World.Deck != "PLAY") return;
                World.PositionS++;
                if (on()) Rig.Notify(TimePosition);
            });
        }

        [Test]
        public static void TheClockRunsOnTheUnitsBeat()
        {
            Rig r = New();
            r.PlayBt(Rig.Album(1)[0], 0);
            World.DurationS = 200; World.PositionS = 20;
            bool beating = true;
            Beat(r, delegate { return beating; });
            r.Run(5000);
            int polls = r.Engine.Polls, steps = r.Steps, late = 0, was = World.PositionS;
            r.After = delegate(Rig x)
            {
                if (World.PositionS == was) return;                  // a new second: this turn must already show it
                was = World.PositionS;
                if (x.Model.Elapsed != MediaDisplay.Clock(was)) late++;
            };
            r.Run(60000);
            Assert.Equal(0, late, "every second at once");
            Assert.True(r.Engine.Polls - polls <= 66, "one read a second: " + (r.Engine.Polls - polls));
            Assert.True(r.Steps - steps <= 140, "and hardly any other turn: " + (r.Steps - steps));
            beating = false;                                         // the messages stop, the song does not
            r.After = null;
            polls = r.Engine.Polls;
            r.Run(20000);
            Assert.True(r.Engine.Polls - polls >= 36, "back to asking twice a second: " + (r.Engine.Polls - polls));
            Assert.True(r.Model.Elapsed == MediaDisplay.Clock(World.PositionS) || r.Model.Elapsed == MediaDisplay.Clock(World.PositionS - 1), "and right, to half a second: " + r.Model.Elapsed);
        }

        [Test]
        public static void ASkipOnTheBeatIsSeenAsFastAsBefore()
        {
            Rig r = New();
            r.After = delegate(Rig x) { x.NoStaleTitle(); };
            World.FillMs = 130;
            List<Song> l = Rig.Album(6);
            r.PlayBt(l[0], 0);
            Beat(r, delegate { return true; });
            r.Run(8000);
            for (int i = 1; i < l.Count; i++)
            {
                r.PlayBt(l[i], 200);
                r.Run(1500);
                Assert.Equal(l[i].Title, r.Model.Title, "also without its own message");
                r.Run(8000);
                Assert.Equal(l[i].Title, r.Model.Title, "the new title");
            }
        }

        /// <summary>Every picture is a song: no loading screen, no stand-in title, no empty line, no missing ring.</summary>
        static void AlwaysASong(Rig r)
        {
            r.After = delegate(Rig x)
            {
                x.NoStaleTitle();
                MediaModel m = x.Model;
                Assert.True(m.Kind == MediaScreen.Track && !m.TitleIsFallback && m.Title.Length > 0 && m.BusyPhase < 0, "a song on the screen: " + m.Kind + " '" + m.Title + "'");
                Assert.True(m.Elapsed.Length > 0 && m.ProgressPermille >= 0, "with its clock and ring");
            };
        }

        /// <summary>The owner's first report (2026-12-25): the volume popup takes the focus for a few seconds.</summary>
        [Test]
        public static void AfterTheVolumePopupTheSongIsStillThere()
        {
            Rig r = New();
            r.Session.BluetoothFirst = true; r.Reopen();
            r.PlayBt(Rig.Album(1)[0], 0);
            Beat(r, delegate { return true; });
            r.Run(6000);
            AlwaysASong(r);
            for (int i = 0; i < 10; i++) { r.Away(1500 + i * 400, null); r.Run(3000); }
            Assert.Equal(2, World.Clients, "registered all the time");
            Assert.Equal("", string.Join(",", World.Commands.ToArray()), "and nothing is asked of a unit that plays");
        }

        /// <summary>The third: another screen for a while, and the phone has gone on.</summary>
        [Test]
        public static void BackFromThePhoneScreenTheSongIsThereAtOnce()
        {
            foreach (bool skipped in new bool[] { false, true })
            {
                Rig r = New();
                World.FillMs = 130;                                                  // measured on the unit (docs/03)
                List<Song> l = Rig.Album(3);
                r.PlayBt(l[0], 0);
                Beat(r, delegate { return true; });
                r.Run(6000);
                AlwaysASong(r);
                r.Away(40000, delegate { FakeClock.Advance(10000); if (skipped) r.PlayBt(l[1], 400); });
                int t0 = FakeClock.Now;
                while (r.Model.Title != l[skipped ? 1 : 0].Title || r.Model.Elapsed != MediaDisplay.Clock(World.PositionS)) r.Step();
                Assert.True(FakeClock.Now - t0 <= 350 + (skipped ? TrackMotion.LeaveMs : 0), "right within a third of a second, and the old song leaves: " + (FakeClock.Now - t0));
                r.Run(5000);
            }
        }

        /// <summary>The second: a skip as phones report it, in pieces: a stopped deck, no length, position before length, title last.</summary>
        [Test]
        public static void ASkipInPiecesGoesFromSongToSong()
        {
            foreach (string deck in new string[] { "PLAY", "PAUSE", "STOP", "LOAD_CONNECT", "SEARCH_FORWARD", "UNLOAD_DISCONNECT" })
            {
                Rig r = New();
                World.FillMs = 130;
                List<Song> l = Rig.Album(8);
                r.PlayBt(l[0], 0);
                Beat(r, delegate { return true; });
                r.Run(6000);
                AlwaysASong(r);
                for (int i = 1; i < l.Count; i++)
                {
                    int t0 = FakeClock.Now, length = l[i].Duration;
                    World.PositionS = 0; World.Deck = deck; Rig.Notify(DeckStatus);
                    r.Run(150);
                    World.DurationS = 0; Rig.Notify(TrackInfo);
                    r.Run(150);
                    r.PlayBt(l[i], 300);
                    Rig.Notify(TrackInfo);
                    while (r.Model.Title != l[i].Title) r.Step();
                    Assert.True(FakeClock.Now - t0 <= 1300, deck + ": " + (FakeClock.Now - t0) + " ms, 600 of them the phone's");
                    r.Run(i % 2 == 0 ? 900 : 9000);
                }
            }
        }

        /// <summary>The owner's phone, 2026-12-25 (trace of 0.16.1): length first, position 773, 1246 or 743 ms later.</summary>
        [Test]
        public static void ASkipAsTheOwnersPhoneReportsIt()
        {
            int[] gap = { 773, 1246, 743 };
            for (int lag = 0; lag <= 600; lag += 200)
            {
                Rig r = New();
                World.FillMs = 130;
                List<Song> l = Rig.Album(gap.Length + 1);
                r.PlayBt(l[0], 0);
                Beat(r, delegate { return true; });
                r.Run(60000);
                AlwaysASong(r);
                for (int i = 0; i < gap.Length; i++)
                {
                    int old = World.PositionS, t0 = FakeClock.Now;
                    r.PlayBt(l[i + 1], lag);
                    World.PositionS = old;
                    Rig.Notify(TrackInfo);
                    int shown = -1;
                    while (FakeClock.Now - t0 < gap[i] || (shown < 0 && FakeClock.Now - t0 < lag + 1000))
                    {
                        if (FakeClock.Now - t0 >= gap[i] && World.PositionS == old) World.PositionS = 0;
                        r.Step();
                        Assert.True(r.Model.Elapsed.StartsWith("0:0") || r.Model.Elapsed == MediaDisplay.Clock(old), "the new song's clock, not the old one's: " + r.Model.Elapsed);
                        if (shown < 0 && r.Model.Title == l[i + 1].Title) shown = FakeClock.Now - t0;
                    }
                    Assert.True(shown >= 0 && shown <= lag + 700 + TrackMotion.LeaveMs, "title after " + shown + " ms, the phone's own delay " + lag);
                    World.PositionS = 0;
                    r.Run(30000);
                    Assert.Equal(l[i + 1].Title, r.Model.Title, "and it stays");
                }
                Assert.Equal(gap.Length, r.Log.FindAll(delegate(string s) { return s.StartsWith("track change"); }).Count - 1, "one change a skip");
            }
        }

        /// <summary>Changed to the radio meanwhile: opening our screen again goes back to Bluetooth, over the song that was there.</summary>
        [Test]
        public static void BackFromTheRadioScreenBluetoothComesByItself()
        {
            Rig r = New();
            r.Session.BluetoothFirst = true; r.Reopen();
            List<Song> l = Rig.Album(1);
            r.PlayBt(l[0], 0);
            r.Run(6000);
            World.OnCommand = delegate(string c) { FakeClock.After(400, delegate { World.Source = Rig.Bt; World.Deck = "LOAD_CONNECT"; World.DurationS = World.PositionS = 0; });
                                                   FakeClock.After(3000, delegate { r.PlayBt(l[0], 0); }); };
            r.After = delegate(Rig x) { x.NoStaleTitle(); Assert.Equal("Track " + l[0].Title, x.Model.Kind + " " + x.Model.Title, "no other screen in between"); };
            r.Away(5000, delegate { World.Source = Rig.Fm; });
            r.Run(8000);
            Assert.Equal("SetEntertainmentSource ENTERTAINMENT_BT", string.Join(",", World.Commands.ToArray()), "asked once");
            // But a volume popup while the radio plays under our screen is no reason to leave the radio.
            r.After = null;
            World.Commands.Clear();
            World.Source = Rig.Fm;
            r.Run(3000);
            r.Away(3000, null);
            r.Run(5000);
            Assert.Equal(0, World.Commands.Count, "the driver's choice stays");
        }
    }
}
