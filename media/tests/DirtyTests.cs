// The changed area (media/core/Dirty.cs): painting only that must leave exactly the picture that painting everything leaves.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    /// <summary>A screen on paper: every pixel holds a hash of what was drawn there, so that a wrong or missing repaint shows.</summary>
    public sealed class PaperScreen
    {
        const int W = 400, H = 240;
        readonly int[] px = new int[W * H];
        public readonly Canvas Canvas = new Canvas();
        public int Repaints, Whole;
        public long Pixels;

        static void Draw(int[] to, List<DrawOp> ops, Area clip)
        {
            foreach (DrawOp o in ops)
            {
                Area a = Dirty.Of(o), c = a.Cut(clip);
                int look = (int)o.Kind * 31 + o.Color.GetHashCode() * 7 + o.Image.GetHashCode() * 3 + o.Text.GetHashCode() + o.Font.GetHashCode() * 5 + (int)o.Align;
                for (int y = c.Y; y < c.Y + c.H; y++)
                    for (int x = c.X; x < c.X + c.W; x++)
                    {
                        int here = unchecked(look * 1000003 + (x - a.X) * 4099 + (y - a.Y));
                        to[y * W + x] = o.Kind == DrawKind.Text ? unchecked(to[y * W + x] * 31 + here) : here;   // letters let the ground through
                    }
            }
        }

        /// <summary>dropped: the framework throws this repaint away.</summary>
        public void Show(List<DrawOp> ops, int tick, bool dropped)
        {
            Area a = Canvas.Show(ops, tick);
            if (!dropped) Paint(a);
        }

        public void Paint(Area a)
        {
            if (a.Empty) return;
            Repaints++;
            Pixels += a.W * a.H;
            if (a.W == W && a.H == H) Whole++;
            Draw(px, Canvas.Paint(a), a);
        }

        public void Check(string what)
        {
            int[] full = new int[W * H];
            Draw(full, Canvas.Ops, Area.Whole);
            for (int i = 0; i < full.Length; i++)
                if (full[i] != px[i]) throw new AssertFailed(what + ": wrong pixel at " + i % W + "," + i / W);
        }
    }

    public static class DirtyTests
    {
        static MediaReading Song(string title, int at)
        {
            MediaReading r = new MediaReading();
            r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play; r.TrackNo = r.TrackCount = 0; r.DurationS = 200; r.PositionS = at;
            r.Title = title; r.Artist = "Lucio Battisti"; r.Album = "Il mio canto libero";
            return r;
        }

        static List<DrawOp> Picture(MediaReading r, string clock, bool night)
        {
            MediaContext c = new MediaContext();
            c.Clock = clock; c.Night = night; c.ControlsEnabled = true;
            return CofanoLayout.Render(MediaDisplay.Build(r, c), new UnitFont());
        }

        [Test]
        public static void ASecondThatPassesCostsTheTwoTimes()
        {
            Area a = Dirty.Between(Picture(Song("Il mio canto libero", 61), "21:04", true), Picture(Song("Il mio canto libero", 62), "21:04", true));
            Assert.True(a.Y >= 180 && a.H <= 40, "one strip: " + a);
            Assert.True(a.W * a.H < 96000 / 8, "less than an eighth of the screen: " + a);
        }

        [Test]
        public static void TheSamePictureCostsNothing()
        {
            Assert.True(Dirty.Between(Picture(Song("A", 1), "21:04", true), Picture(Song("A", 1), "21:04", true)).Empty, "nothing changed");
            Assert.Equal("0,0 400x240", Dirty.Between(null, Picture(Song("A", 1), "21:04", true)).ToString(), "unknown screen");
            Assert.Equal("0,0 400x240", Dirty.Between(Picture(Song("A", 1), "21:04", true), Picture(Song("A", 1), "21:04", false)).ToString(), "night and day");
        }

        /// <summary>Any picture after any other, with repaints that get lost in between.</summary>
        [Test]
        public static void PartialPaintsLeaveTheWholePicture()
        {
            Random rnd = new Random(5);
            string[] titles = { "Azzurro", "Il mio canto libero", "La canzone dell'amore perduto e di tutte le altre cose", "", "Nel blu dipinto di blu (Volare)", "Ho visto un re" };
            PaperScreen s = new PaperScreen();
            int tick = 0;
            for (int i = 0; i < 600; i++)
            {
                tick += rnd.Next(1000);
                MediaReading r = Song(titles[rnd.Next(titles.Length)], rnd.Next(200));
                if (rnd.Next(4) == 0) r.Deck = Deck.Pause;
                if (rnd.Next(12) == 0) r = null;
                else if (rnd.Next(12) == 0) { r.Source = MediaSource.Radio; r.NoPhone = rnd.Next(2) == 0; }
                else if (rnd.Next(6) == 0) { r.Artist = ""; r.Album = null; }
                bool dropped = rnd.Next(5) == 0;
                if (rnd.Next(40) == 0) s.Canvas.Lost();
                s.Show(Picture(r, "21:" + rnd.Next(10, 13), i / 300 % 2 == 0), tick, dropped);
                if (dropped)
                {
                    Assert.True(s.Canvas.Again(tick + 100).Empty, "not at once");
                    Area again = s.Canvas.Again(tick + Canvas.AgainMs);
                    if (rnd.Next(2) == 0) continue;                 // a newer picture may come first
                    s.Paint(again);
                }
                Assert.True(s.Canvas.Due.Empty, "nothing left to do");
                s.Check("picture " + i);
            }
        }

        [Test]
        public static void LogLinesWaitForEachOther()
        {
            LineBuffer b = new LineBuffer();
            Assert.False(b.Due(5000), "nothing to write");
            Assert.False(b.Add("a", 1000) || b.Add("b", 2500), "two lines can wait");
            Assert.False(b.Due(2999), "not yet");
            Assert.True(b.Due(3000), "two seconds after the first");
            Assert.Equal("a|b", string.Join("|", b.Take()), "in order");
            Assert.False(b.Due(9000), "empty again");
            for (int i = 1; i < LineBuffer.MaxLines; i++) Assert.False(b.Add("x", 0), "line " + i);
            Assert.True(b.Add("x", 0), "too many to wait");
        }
    }
}
