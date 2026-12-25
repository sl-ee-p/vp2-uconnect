// Heartbeat, LogGate and ImageBudget (docs/59 §8).
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class HealthTests
    {
        [Test]
        public static void HeartbeatNoticesSilenceButNotAStop()
        {
            Heartbeat h = new Heartbeat();
            Assert.False(h.Stalled(100000), "never started");
            h.Beat(int.MaxValue - 1000);
            Assert.False(h.Stalled(unchecked(int.MaxValue + 2000)), "3 s, across the tick wrap");
            Assert.True(h.Stalled(unchecked(int.MaxValue + 8000)), "9 s");
            h.Stop();
            Assert.False(h.Stalled(unchecked(int.MaxValue + 8000)), "stopped on purpose");
        }

        [Test]
        public static void RepeatedLogLinesAreCountedNotWritten()
        {
            LogGate g = new LogGate();
            Assert.Equal("FAIL paint", g.Pass("FAIL paint", 0), "first");
            for (int t = 200; t < 60000; t += 200) Assert.Null(g.Pass("FAIL paint", t), "repeat at " + t);
            Assert.Equal("other", g.Pass("other", 300), "another line passes");
            Assert.Equal("FAIL paint (and 299 more)", g.Pass("FAIL paint", 60000), "a minute later, with the count");
            for (int i = 0; i < 1000; i++) g.Pass("line " + i, 60000);
            Assert.Equal("FAIL paint", g.Pass("FAIL paint", 60001), "bounded memory: forgotten after many different lines");
        }

        static MediaModel Track(int variant, bool night)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Usb; r.Deck = Deck.Play; r.TrackNo = 1; r.TrackCount = 9; r.PositionS = 5; r.DurationS = 100; r.Title = "T";
            r.Shuffle = r.Repeat = true;
            MediaContext c = new MediaContext(); c.Night = night; c.ControlsEnabled = true;
            MediaModel m = MediaDisplay.Build(r, c);
            m.CoverVariant = variant;
            return m;
        }

        static bool Coloured(List<DrawOp> ops)
        {
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Image && o.Image.IndexOf("_v") > 0) return true;
            return false;
        }

        [Test]
        public static void AlbumColoursStopAtTheImageBudget()
        {
            ScreenPainter p = new ScreenPainter(new ApproxMeasurer());
            int coloured = 0;
            foreach (bool night in new bool[] { true, false })
                for (int v = 0; v < 8; v++) if (Coloured(p.Ops(Track(v, night)))) coloured++;
            Assert.True(coloured >= 4 && coloured < 16, "some colours, not all: " + coloured);
            Assert.True(p.Budget.OptionalBytes <= ImageBudget.MaxOptionalBytes, "within the limit");
            Assert.True(Coloured(p.Ops(Track(0, true))), "a colour already drawn stays available");
            Assert.False(Coloured(p.Ops(Track(7, false))), "a new one is drawn neutral");
            p.Budget.Reset();
            Assert.True(Coloured(p.Ops(Track(7, false))), "after focus loss the cache is empty again");
        }

        [Test]
        public static void EveryNeutralImageTogetherStaysUnderTheDocumentedSum()
        {
            ScreenPainter p = new ScreenPainter(new ApproxMeasurer());
            foreach (bool night in new bool[] { true, false })
                foreach (bool ctl in new bool[] { true, false })
                {
                    MediaContext c = MediaTests.Context(Lang.It, ctl); c.Night = night;
                    foreach (MediaReading r in MediaTests.Readings()) p.Ops(MediaDisplay.Build(r, c).Neutral());
                }
            Assert.Equal(0, p.Budget.OptionalBytes, "neutral only");
            Assert.True(p.Budget.TotalBytes <= 5000000, "docs/59 §8: " + p.Budget.TotalBytes);
        }
    }
}
