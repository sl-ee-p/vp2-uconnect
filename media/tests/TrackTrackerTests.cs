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
            Assert.Null(t.Apply(Bt(4, 10, 2, 240, null), 2000).Title, "A's title was never seen, so this could be it");
            Assert.True(t.OnMetadata(t.Generation, "Song B", "X", "Y", 5000), "read again after the hold");
            Assert.Equal("Song B", t.Apply(Bt(4, 10, 5, 240, null), 5000).Title, "B shown");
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
        public static void SkippedTracksNeverLendTheirTitle()
        {
            // The SDK lags: at track C it still says A, then B, then C. (B was skipped before its own title came.)
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            Assert.Null(t.Apply(Bt(0, 0, 0, 180, "Song A"), 1000).Title, "B: still A's title");
            Assert.Null(t.Apply(Bt(0, 0, 0, 220, "Song A"), 1500).Title, "C: still A's title");
            Assert.Null(t.Apply(Bt(0, 0, 1, 220, "Song B"), 2500).Title, "C: B's title is not C's");
            Assert.True(t.NeedsMetadata(2600), "asked again");
            Assert.Null(t.Apply(Bt(0, 0, 2, 220, "Song C"), 3000).Title, "nobody can tell yet that this is C's own");
            Assert.Equal("Song C", t.Apply(Bt(0, 0, 4, 220, "Song C"), 1500 + TrackTracker.StaleHoldMs).Title, "4 s after the last skip");
            // and with no title at all for B
            TrackTracker u = new TrackTracker();
            u.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            u.Apply(Bt(0, 0, 0, 180, null), 1000);
            Assert.Null(u.Apply(Bt(0, 0, 0, 220, "Song A"), 1500).Title, "C must not show A although B had no title");
        }

        [Test]
        public static void ATitleTheSdkSkippedToIsShownAfterTheHold()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            t.Apply(Bt(0, 0, 0, 180, "Song A"), 1000);
            t.Apply(Bt(0, 0, 0, 220, "Song A"), 1500);
            Assert.Null(t.Apply(Bt(0, 0, 1, 220, "Song C"), 2000).Title, "B's or C's? not known yet");
            Assert.Equal("Song C", t.Apply(Bt(0, 0, 5, 220, "Song C"), 1500 + TrackTracker.StaleHoldMs).Title, "it stayed: C's");
        }

        [Test]
        public static void ATitleThatArrivesBeforeTheTrackChangeIsNotHeld()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 190, 200, "Song A"), 0);
            t.Apply(Bt(0, 0, 199, 200, "Song B"), 5000);
            Assert.Equal("Song B", t.Apply(Bt(0, 0, 0, 180, "Song B"), 5500).Title, "early title, shown at once");
            Assert.Null(t.Apply(Bt(0, 0, 0, 220, "Song B"), 9000).Title, "but it is stale for the track after");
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
        public static void TheFirstTitleOfASourceIsTrustedByThePosition()
        {
            TrackTracker t = new TrackTracker();
            Assert.Equal("Song A", t.Apply(Bt(0, 0, 42, 200, "Song A"), 0).Title, "opened mid-song: at once");
            TrackTracker u = new TrackTracker();
            Assert.Null(u.Apply(Bt(0, 0, 1, 200, "Song A"), 0).Title, "just begun: it may still be the song before");
            Assert.Equal("Song B", u.Apply(Bt(0, 0, 5, 200, "Song B"), 4000).Title, "after the hold");
            MediaReading r = new MediaReading(); r.Source = MediaSource.Radio;
            u.Apply(r, 5000);
            Assert.Null(u.Apply(Bt(0, 0, 0, 180, "Song B"), 9000).Title, "back from the radio, the phone has just moved on");
        }

        [Test]
        public static void AHeldTitleGivingWayIsNotAnEarlyOne()
        {
            // Soak seed 104: at C the SDK says B, then C; D follows at once and the SDK still says C.
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            t.Apply(Bt(0, 0, 0, 180, null), 1000);
            Assert.Null(t.Apply(Bt(0, 0, 0, 220, "Song B"), 2000).Title, "B's title at C");
            Assert.Null(t.Apply(Bt(0, 0, 1, 220, "Song C"), 2700).Title, "C's, not certain yet");
            Assert.Null(t.Apply(Bt(0, 0, 0, 160, "Song C"), 3200).Title, "D is not C");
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
        public static void ABluetoothTitleIsConfirmedAfterASecond()
        {
            TrackTracker t = new TrackTracker();
            t.Apply(Bt(0, 0, 60, 200, "Song A"), 0);
            t.Apply(Bt(0, 0, 0, 180, null), 10000);
            t.OnMetadata(t.Generation, "Song B", null, null, 10400);
            Assert.False(t.NeedsMetadata(11000), "0.6 s later: no");
            Assert.True(t.NeedsMetadata(11400), "after a second: once more");
            t.OnMetadata(t.Generation, "Song C", null, null, 11600);           // B was skipped over unseen
            Assert.Equal("Song C", t.Show(Bt(0, 0, 1, 180, null), 11600).Title, "corrected");
            Assert.True(t.NeedsMetadata(12600), "the new title is confirmed too");
            t.OnMetadata(t.Generation, "Song C", null, null, 12700);
            Assert.False(t.NeedsMetadata(13900), "then quiet ...");
            Assert.True(t.NeedsMetadata(14000), "... until 4 s after the change");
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
