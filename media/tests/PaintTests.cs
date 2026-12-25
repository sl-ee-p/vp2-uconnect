// What painting costs (docs/59 §12): the app's own engine plays a minute of each situation; counted are repaints, draw ops, the
// pixels of the areas repainted (media/core/Dirty.cs; the whole screen has 96,000), and repaints that would draw exactly the same picture again. The unit's real cost per op is unknown until
// A2; these numbers are what we can influence. Table: Media.Harness.exe --paint
using System;
using System.Collections.Generic;
using System.Text;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class PaintTests
    {
        public sealed class Cost
        {
            public string Name;
            public int Repaints, Same, MaxOps;
            public long Ops, Pixels;
        }

        sealed class Feed : IMediaFeed, IRadioFeed
        {
            public MediaReading Media = new MediaReading();
            public RadioReading Radio;
            public long Now;
            public string LastError { get { return ""; } }
            public MediaReading Poll()
            {
                MediaReading r = Media.Copy();
                if (r.Deck == Deck.Play && r.DurationS > 0) r.PositionS = 10 + (int)(Now / 1000);
                return r;
            }
            RadioReading IRadioFeed.Poll(bool active) { return Radio.Copy(); }
        }

        static Cost Minute(string name, Feed f)
        {
            Cost c = new Cost();
            c.Name = name;
            MediaEngine e = new MediaEngine(f, null, f, new MediaEvents(), null);
            PaperScreen paper = new PaperScreen();
            ScreenPainter p = new ScreenPainter(new UnitFont());
            DateTime local = new DateTime(2026, 12, 25, 12, 0, 30);
            string last = "";
            for (long t = 0; t < 70000; )
            {
                f.Now = t;
                bool changed = e.Step(t, local.AddMilliseconds(t));
                if (changed && t < 10000) paper.Show(p.Ops(e.Frame), (int)t, false);
                if (changed && t >= 10000)                       // the first ten seconds are the start, not the steady state
                {
                    List<DrawOp> ops = p.Ops(e.Frame);
                    StringBuilder b = new StringBuilder();
                    foreach (DrawOp o in ops)
                    {
                        b.Append(o.Kind).Append(o.X).Append(',').Append(o.Y).Append(',').Append(o.W).Append(',').Append(o.H).Append(o.Color).Append(o.Image).Append(o.Text).Append(';');
                    }
                    long before = paper.Pixels;
                    paper.Show(ops, (int)t, false);
                    if (c.Repaints % 7 == 0) paper.Check(name + " at " + t);
                    c.Pixels += paper.Pixels - before;
                    c.Repaints++;
                    c.Ops += ops.Count;
                    c.MaxOps = Math.Max(c.MaxOps, ops.Count);
                    if (b.ToString() == last) c.Same++;
                    last = b.ToString();
                }
                t += e.SleepMs(t);
            }
            return c;
        }

        public static List<Cost> All()
        {
            List<Cost> l = new List<Cost>();
            Feed f = new Feed();
            f.Media.Source = MediaSource.Usb; f.Media.Deck = Deck.Play; f.Media.TrackNo = 3; f.Media.TrackCount = 12; f.Media.DurationS = 80;
            l.Add(Minute("USB without titles", f));
            f.Media.Title = "Volare"; f.Media.Artist = "Domenico Modugno"; f.Media.Album = "Nel blu dipinto di blu";
            l.Add(Minute("USB with title", f));
            f.Media.Deck = Deck.Pause; f.Media.PositionS = 30;
            l.Add(Minute("paused", f));
            f = new Feed(); f.Media.Source = MediaSource.Bluetooth; f.Media.Deck = Deck.Play;
            l.Add(Minute("Bluetooth without data", f));
            f = new Feed(); f.Media.Source = MediaSource.Radio; f.Media.AmFm = true; f.Radio = RadioTests.Readings()[0];
            l.Add(Minute("Radio, long text rolling", f));
            f = new Feed(); f.Media.Source = MediaSource.Radio;
            l.Add(Minute("message (radio is playing), as shipped", f));
            f = new Feed(); f.Media.Source = MediaSource.Usb; f.Media.Deck = Deck.Loading; f.Media.TrackCount = 0;
            l.Add(Minute("reading the USB stick (squares)", f));
            return l;
        }

        [Test]
        public static void PaintingStaysCheap()
        {
            foreach (Cost c in All())
            {
                Assert.Equal(0, c.Same, c.Name + ": a repaint that draws the same picture again");
                Assert.True(c.Repaints <= 121, c.Name + ": two a second at most: " + c.Repaints);
                Assert.True(c.MaxOps <= 60, c.Name + ": ops in one picture: " + c.MaxOps);
            }
            Assert.True(All()[1].Repaints <= 62, "a song: once a second, with the time: " + All()[1].Repaints);
            Assert.True(All()[1].Pixels / All()[1].Repaints < 16000, "a song: a sixth of the screen on average: " + All()[1].Pixels / All()[1].Repaints);
            Assert.True(All()[2].Repaints <= 1, "paused: only for the clock: " + All()[2].Repaints);
        }

        public static void Print()
        {
            Console.WriteLine("| A minute of | repaints | of these unchanged | ops per repaint, mean / max | million pixels |");
            Console.WriteLine("|---|---|---|---|---|");
            foreach (Cost c in All())
                Console.WriteLine("| " + c.Name + " | " + c.Repaints + " | " + c.Same + " | " + (c.Repaints == 0 ? "–" : (c.Ops / c.Repaints).ToString()) + " / " + c.MaxOps
                    + " | " + (c.Pixels / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " |");
        }
    }
}
