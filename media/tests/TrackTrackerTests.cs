// TrackTracker tests: the factory screen's "old song still shown after a Bluetooth skip" must never happen in ours.
using System;
using Media.Core;

namespace NavLink.Tests
{
    public static class TrackTrackerTests
    {
        static MediaReading Bt(int no, int count, int pos, int dur, string title)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play; r.TrackNo = no; r.TrackCount = count; r.PositionS = pos; r.DurationS = dur;
            r.Title = title; if (title != null) r.Artist = "Artist of " + title;
            return r;
        }

        [Test]
        public static void SkipWithChangedDurationDropsTheOldTitleAtOnce()
        {
            TrackTracker t = new TrackTracker();
            Assert.Equal("Song A", t.Apply(Bt(0, 0, 60, 200, "Song A"), 0).Title, "A shown");
            MediaReading r = t.Apply(Bt(0, 0, 1, 180, null), 500);   // skip: BT gives no track numbers, only a new duration
            Assert.Null(r.Title, "old title gone on the very first poll of the new track");
            Assert.Null(r.Artist, "old artist gone too");
            Assert.True(t.NeedsMetadata(500), "metadata requested at once");
        }

        [Test]
        public static void SkipThatOnlyResetsThePosition()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 150, 0, "Song A"), 0);
            Assert.Null(t.Apply(Bt(0, 0, 1, 0, null), 500).Title, "position back to the start = new track");
        }

        [Test]
        public static void LateAnswerForThePreviousTrackIsIgnored()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(3, 10, 60, 200, null), 0);
            int genA = t.Generation;
            t.Apply(Bt(4, 10, 0, 240, null), 1000);                   // next track before A's metadata came back
            Assert.False(t.OnMetadata(genA, "Song A", "X", "Y", 1100), "late answer refused");
            Assert.Null(t.Apply(Bt(4, 10, 1, 240, null), 1500).Title, "still nothing shown for track 4");
            Assert.True(t.OnMetadata(t.Generation, "Song B", "X", "Y", 1600), "current answer accepted");
            Assert.Equal("Song B", t.Apply(Bt(4, 10, 2, 240, null), 2000).Title, "B shown at once");
        }

        [Test]
        public static void StaleSdkTitleIsHeldBackThenAccepted()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            // the SDK still reports A's title for the new track (the factory screen's bug)
            Assert.Null(t.Apply(Bt(0, 0, 1, 180, "Song A"), 500).Title, "suspect: hidden");
            Assert.True(t.NeedsMetadata(1000), "asked again while suspect");
            Assert.Equal("Song B", t.Apply(Bt(0, 0, 2, 180, "Song B"), 1500).Title, "real title shown as soon as it changes");
            // a song that genuinely follows itself is shown after the hold
            TrackTracker u = new TrackTracker();
            u.Apply(Bt(0, 0, 60, 200, "Same"), 0);
            u.Apply(Bt(0, 0, 1, 200, "Same"), 500);
            Assert.Null(u.Apply(Bt(0, 0, 2, 200, "Same"), 1000).Title, "within the hold");
            Assert.Equal("Same", u.Apply(Bt(0, 0, 5, 200, "Same"), 500 + TrackTracker.StaleHoldMs).Title, "after the hold");
        }

        [Test]
        public static void DurationBecomingKnownIsNotATrackChange()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 8, 0, "Song B"), 0);                      // BT: duration 0 at first
            Assert.Equal("Song B", t.Apply(Bt(0, 0, 9, 180, null), 500).Title, "same track, title kept");
            Assert.Equal(1, t.Generation, "one generation");
        }

        [Test]
        public static void PlayingOnNeedsNoChurn()
        {
            TrackTracker t = new TrackTracker();
            MediaReading u = new MediaReading();
            u.Source = MediaSource.Usb; u.Deck = Deck.Play; u.TrackNo = 1; u.TrackCount = 4; u.DurationS = 120;
            for (int s = 10; s < 60; s++)
            {
                u.PositionS = s; u.Title = s == 10 ? "Prova Uno" : null;
                Assert.Equal("Prova Uno", t.Apply(u, s * 1000).Title, "kept at " + s);
            }
            u.PositionS = 100;                                         // seek forward: same track
            Assert.Equal("Prova Uno", t.Apply(u, 61000).Title, "seek forward keeps the title");
            Assert.False(t.NeedsMetadata(61000), "USB: once per track");
            Assert.Equal(1, t.Generation, "no spurious generations");
        }

        [Test]
        public static void BluetoothMetadataIsRefreshed()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 10, 200, "Song A"), 0);
            Assert.False(t.NeedsMetadata(900), "fresh");
            Assert.True(t.NeedsMetadata(TrackTracker.BtRefreshMs), "refresh on BT");
        }

        [Test]
        public static void SourceChangeResets()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(1, 4, 10, 200, "Song A"), 0);
            MediaReading u = new MediaReading();
            u.Source = MediaSource.Usb; u.TrackNo = 1; u.TrackCount = 4; u.PositionS = 10; u.DurationS = 200;
            Assert.Null(t.Apply(u, 500).Title, "BT title never shown for USB");
            MediaReading radio = new MediaReading(); radio.Source = MediaSource.Radio;
            t.Apply(radio, 600);
            Assert.False(t.NeedsMetadata(700), "no metadata reads on the radio");
        }

        [Test]
        public static void AfterQuickSkipsATitleInBetweenGivesWayToTheRightOne()
        {
            // The SDK lags: at track C it still says A, then B, then C. (B was skipped before its own title came.)
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            Assert.Null(t.Apply(Bt(0, 0, 0, 180, "Song A"), 1000).Title, "B: still A's title");
            Assert.Null(t.Apply(Bt(0, 0, 0, 220, "Song A"), 1500).Title, "C: still A's title");
            Assert.Equal("Song B", t.Apply(Bt(0, 0, 1, 220, "Song B"), 2500).Title, "nothing tells that this is not C's");
            Assert.True(t.NeedsMetadata(2500 + TrackTracker.ConfirmMs), "so it is asked again soon");
            Assert.Equal("Song C", t.Apply(Bt(0, 0, 2, 220, "Song C"), 3500).Title, "and corrected");
            // and with no title at all for B
            TrackTracker u = new TrackTracker();
            u.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            u.Apply(Bt(0, 0, 0, 180, null), 1000);
            Assert.Null(u.Apply(Bt(0, 0, 0, 220, "Song A"), 1500).Title, "C must not show A although B had no title");
        }

        [Test]
        public static void OneSkipReportedInTwoStepsDoesNotDelayTheTitle()
        {
            // The phone first puts the position back, then sends the new length: two changes for one skip.
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            Assert.Null(t.Apply(Bt(0, 0, 0, 200, null), 1000).Title, "position first");
            Assert.Null(t.Apply(Bt(0, 0, 0, 180, null), 1200).Title, "then the length");
            Assert.Equal("Song B", t.Apply(Bt(0, 0, 0, 180, "Song B"), 1400).Title, "the title counts at once, not 4 s later");
        }

        [Test]
        public static void ExactMetadataShowsAtOnceEvenAfterQuickSkips()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(1, 9, 60, 200, "Same"), 0);
            t.Apply(Bt(2, 9, 0, 180, null), 500);
            t.Apply(Bt(3, 9, 0, 180, null), 600);
            Assert.True(t.OnExactMetadata(t.Generation, "Same", "X", "Y", 700), "looked up by number");
            Assert.Equal("Same", t.Show(Bt(3, 9, 0, 180, null), 700).Title, "no hold needed");
        }

        [Test]
        public static void AHeldTitleIsNotReleasedByTimeAlone()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            t.Apply(Bt(0, 0, 0, 180, "Song A"), 1000);                  // read while the SDK still held A
            Assert.Null(t.Apply(Bt(0, 0, 4, 180, null), 1000 + TrackTracker.StaleHoldMs + 500).Title, "old reading, not trusted later");
            Assert.True(t.NeedsMetadata(6000), "still asking");
            Assert.Equal("Song A", t.Apply(Bt(0, 0, 5, 180, "Song A"), 6000).Title, "read again after the hold: it is the song");
        }

        [Test]
        public static void TheOldPositionIsNotShownUnderTheNewSong()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 109, 163, "Song A"), 0);
            MediaReading r = t.Apply(Bt(0, 0, 109, 78, null), 1000);
            Assert.Equal(0, r.PositionS, "not 1:18 of 1:18");
            int gen = t.Generation;
            t.Apply(Bt(0, 0, 110, 78, "Song B"), 1500);
            r = t.Apply(Bt(0, 0, 0, 78, null), 2300);
            Assert.Equal("Song B 0", r.Title + " " + r.PositionS, "the position follows");
            Assert.Equal(gen, t.Generation, "one skip, one change");
            t.Apply(Bt(0, 0, 40, 78, null), 42000);
            t.Apply(Bt(0, 0, 0, 78, null), 43000);
            Assert.Equal(gen + 1, t.Generation, "a real restart still counts");
            TrackTracker u = new TrackTracker();                         // a phone whose position really goes on
            u.Apply(Bt(0, 0, 50, 200, "Mix"), 0);
            u.Apply(Bt(0, 0, 51, 210, null), 1000);
            Assert.Equal(55, u.Apply(Bt(0, 0, 55, 210, null), 1000 + TrackTracker.OldPositionMs).PositionS, "believed after a while");
        }

        [Test]
        public static void TheFirstTitleOfASourceCountsAtOnce()
        {
            TrackTracker t = new TrackTracker();
            Assert.Equal("Song A", t.Apply(Bt(0, 0, 1, 200, "Song A"), 0).Title, "just begun");
            MediaReading r = new MediaReading(); r.Source = MediaSource.Radio;
            t.Apply(r, 5000);
            Assert.Equal("Song A", t.Apply(Bt(0, 0, 2, 200, "Song A"), 6000).Title, "back from the radio to the same song");
            Assert.True(t.NeedsMetadata(6000 + TrackTracker.ConfirmMs), "confirmed soon");
        }

        [Test]
        public static void ADoubtRereadsWithoutHidingTheTitle()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, null), 0);
            t.Apply(Bt(0, 0, 0, 180, null), 1000);
            t.Apply(Bt(0, 0, 5, 180, "Song B"), 6000);
            t.Doubt();
            Assert.True(t.NeedsMetadata(6100), "asked again");
            Assert.Equal("Song B", t.Apply(Bt(0, 0, 5, 180, null), 6100).Title, "still shown");
            t.OnMetadata(t.Generation, "Song B", null, null, 6400);
            Assert.False(t.NeedsMetadata(6500), "settled again");
        }

        /// <summary>A phone as the app sees it: duration, position and a title that lags. skips: {when, song}.</summary>
        static MediaReading PhoneAt(int t, int[][] skips, int[] durations, string[] titles, int lag)
        {
            int song = 0, since = -100000, shown = 0;
            foreach (int[] s in skips) if (s[0] <= t) { song = s[1]; since = s[0]; }
            foreach (int[] s in skips) if (s[0] + lag <= t) shown = s[1];
            return Bt(0, 0, (t - since) / 1000, durations[song], titles[shown]);
        }

        [Test]
        public static void TwoSkipsBetweenTwoPollsCannotBeToldFromOne()
        {
            // World 1: A, then C. World 2: A, B, C within one poll interval, and B happens to be called what C is called in world 1.
            // Up to the moment the SDK corrects itself every reading is the same, so whatever a tracker shows in world 1 it
            // shows in world 2. Only a delay as long as the SDK's lag, on every single skip, could avoid it.
            int[] durations = { 200, 170, 220 };
            int[][] one = { new int[] { 5100, 2 } }, two = { new int[] { 5100, 1 }, new int[] { 5400, 2 } };
            string[] titles1 = { "A", "?", "X" }, titles2 = { "A", "X", "C" };
            TrackTracker t1 = new TrackTracker(), t2 = new TrackTracker();
            int same = 0, wrong = 0;
            for (int t = 0; t <= 12000; t += 500)
            {
                MediaReading r1 = PhoneAt(t, one, durations, titles1, 700), r2 = PhoneAt(t, two, durations, titles2, 700);
                bool equal = TrackTracker.Identity(r1) == TrackTracker.Identity(r2) && r1.PositionS == r2.PositionS && r1.Title == r2.Title;
                string s1 = t1.Apply(r1, t).Title, s2 = t2.Apply(r2, t).Title;
                if (t > 5100 && equal && same >= 0) { same++; Assert.Equal(s1, s2, "same readings, same answer, at " + t); }
                else if (t > 5100) same = -100;
                if (s2 == "X") wrong++;
            }
            Assert.True(wrong > 0, "so world 2 does show the title in between");
            Assert.True(wrong <= 1, "for one poll, then the SDK's own correction is taken over: " + wrong);
        }

        [Test]
        public static void ABluetoothTitleIsConfirmedEverySecondAtFirst()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            t.Apply(Bt(0, 0, 0, 180, null), 10000);
            t.OnMetadata(t.Generation, null, null, null, 10100);
            Assert.True(t.NeedsMetadata(10100 + TrackTracker.RetryMs), "an empty answer: again after half a second");
            t.OnMetadata(t.Generation, "Song B", null, null, 10400);
            Assert.False(t.NeedsMetadata(11000), "0.6 s later: no");
            Assert.True(t.NeedsMetadata(11400), "after a second: once more");
            t.OnMetadata(t.Generation, "Song C", null, null, 11600);           // B was skipped over unseen
            Assert.Equal("Song C", t.Show(Bt(0, 0, 1, 180, null), 11600).Title, "corrected");
            for (long at = 12600; at <= 14600; at += 1000) { Assert.True(t.NeedsMetadata(at), "at " + at); t.OnMetadata(t.Generation, "Song C", null, null, at); }
            Assert.False(t.NeedsMetadata(16000), "then quiet");
            TrackTracker u = new TrackTracker();
            MediaReading usb = Bt(1, 9, 60, 200, null); usb.Source = MediaSource.Usb;
            u.Apply(usb, 0);
            u.OnExactMetadata(u.Generation, "Song A", null, null, 100);
            Assert.False(u.NeedsMetadata(60000), "USB is looked up by number: once");
        }

        [Test]
        public static void MonoClockSurvivesTheTickWrap()
        {
            MonoClock c = new MonoClock();
            long a = c.Read(int.MaxValue - 100);
            long b = c.Read(unchecked(int.MaxValue + 400));
            Assert.Equal(500L, b - a, "500 ms across the wrap at 24.9 days of uptime");
            Assert.Equal(b, c.Read(unchecked(int.MaxValue + 300)), "never backwards");
        }
    }
}
