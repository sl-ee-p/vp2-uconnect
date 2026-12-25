// Memory budget (docs/59 §8): which images each screen can draw in every colour, control state and theme, and the worst case
// between two focus losses. CAFE keeps each drawn image until focus is lost (docs/33). The numbers in the docs come from
// Media.Harness.exe --budget; these tests fail when a new image or screen pushes past them.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class BudgetTests
    {
        public sealed class Row
        {
            public string Screen;
            public int AtOnce, AtOnceBytes;                                          // the fullest single picture
            public Dictionary<string, int> All = new Dictionary<string, int>();     // image -> bytes, every colour and state
        }

        static readonly ApproxMeasurer Meas = new ApproxMeasurer();

        static void Count(List<Row> rows, string screen, List<DrawOp> ops)
        {
            Row r = rows.Find(delegate(Row x) { return x.Screen == screen; });
            if (r == null) { r = new Row(); r.Screen = screen; rows.Add(r); }
            Dictionary<string, int> now = new Dictionary<string, int>();
            foreach (DrawOp o in ops) if (o.Kind == DrawKind.Image) { now[o.Image] = o.W * o.H * 4; r.All[o.Image] = o.W * o.H * 4; }
            if (Sum(now) > r.AtOnceBytes) { r.AtOnceBytes = Sum(now); r.AtOnce = now.Count; }
        }

        public static int Sum(Dictionary<string, int> images)
        {
            int n = 0;
            foreach (int b in images.Values) n += b;
            return n;
        }

        /// <summary>Every screen of one theme, with no budget applied. Covers are left out: they have their own limit.</summary>
        public static List<Row> Screens(bool night)
        {
            List<Row> rows = new List<Row>();
            foreach (int kinds in new int[] { CommandKind.None, CommandKind.All })
            {
                MediaContext c = new MediaContext();
                c.Night = night; c.ControlsEnabled = kinds != 0; c.Clock = "12:00"; c.NowMs = 0;
                foreach (MediaSource s in new MediaSource[] { MediaSource.Usb, MediaSource.Bluetooth })
                    foreach (Deck d in new Deck[] { Deck.Play, Deck.Pause, Deck.Stop, Deck.Loading, Deck.Unloaded, Deck.Seeking, Deck.Unknown })
                        foreach (int tracks in new int[] { 0, 9 })
                            foreach (bool titled in new bool[] { false, true })
                                for (int v = -1; v < MediaDisplay.CoverVariants; v++)
                                {
                                    MediaReading r = new MediaReading();
                                    r.Source = s; r.Deck = d; r.TrackCount = tracks; r.TrackNo = tracks > 0 ? 3 : 0; r.PositionS = 9; r.DurationS = 99;
                                    r.Shuffle = r.Repeat = true;
                                    if (titled) r.Title = "T";
                                    MediaModel m = MediaDisplay.Build(r, c);
                                    if (m.Kind == MediaScreen.Track) m.CoverVariant = v;     // also the held colour of an untitled track
                                    Count(rows, "Media " + m.Kind, MediaLayout.Render(m, Meas));
                                }
                MediaReading x = new MediaReading();
                foreach (MediaSource s in new MediaSource[] { MediaSource.Unknown, MediaSource.Radio, MediaSource.Other })
                {
                    x.Source = s;
                    MediaModel m = MediaDisplay.Build(x, c);
                    Count(rows, "Media " + m.Kind, MediaLayout.Render(m, Meas));
                }
                x.ServiceOk = false;
                Count(rows, "Media NoService", MediaLayout.Render(MediaDisplay.Build(x, c), Meas));
                foreach (RadioReading r in RadioTests.Readings())
                    for (int v = -1; v < MediaDisplay.CoverVariants; v++)
                    {
                        RadioModel m = RadioDisplay.Build(r, c);
                        if (m.HasControls) m.Variant = v;
                        Count(rows, "Radio " + m.Kind, RadioLayout.Render(m, Meas));
                    }
                Count(rows, "Radio Waiting", RadioLayout.Render(RadioDisplay.Build(null, c), Meas));
            }
            return rows;
        }

        static Dictionary<string, int> Together(bool neutral, bool radio)
        {
            Dictionary<string, int> all = new Dictionary<string, int>();
            foreach (bool night in new bool[] { true, false })
                foreach (Row r in Screens(night))
                    if (radio || !r.Screen.StartsWith("Radio"))
                        foreach (KeyValuePair<string, int> i in r.All) if (!neutral || i.Key.IndexOf("_v") < 0) all[i.Key] = i.Value;
            return all;
        }

        [Test]
        public static void EveryScreenIsCounted()
        {
            List<Row> rows = Screens(true);
            foreach (MediaScreen k in Enum.GetValues(typeof(MediaScreen))) Assert.True(rows.Exists(delegate(Row r) { return r.Screen == "Media " + k; }), "Media " + k);
            foreach (RadioScreen k in Enum.GetValues(typeof(RadioScreen))) Assert.True(rows.Exists(delegate(Row r) { return r.Screen == "Radio " + k; }), "Radio " + k);
        }

        [Test]
        public static void NoSingleScreenOutgrowsItsBudget()
        {
            foreach (bool night in new bool[] { true, false })
                foreach (Row r in Screens(night))
                    Assert.True(r.AtOnce <= ImageBudget.MaxImagesAtOnce && r.AtOnceBytes <= ImageBudget.MaxBytesAtOnce,
                                r.Screen + ": " + r.AtOnce + " images, " + r.AtOnceBytes + " bytes at once");
        }

        [Test]
        public static void AllNeutralImagesOfBothThemesStayWithinTheirBudget()
        {
            int all = Sum(Together(true, true));
            Assert.True(all <= ImageBudget.MaxNeutralBytes, "neutral set of both themes: " + all);
            Assert.True(all > ImageBudget.MaxNeutralBytes * 9 / 10, "the budget is not padded: " + all);
        }

        [Test]
        public static void TheWorstDriveStaysWithinTheTotal()
        {
            // Every screen in every colour in both themes, with a new cover each time, and never a focus loss.
            ScreenPainter p = new ScreenPainter(Meas);
            int art = 0;
            foreach (bool night in new bool[] { true, false })
            {
                MediaContext c = new MediaContext(); c.Night = night;
                foreach (bool ctl in new bool[] { true, false })
                {
                    c.ControlsEnabled = ctl;
                    foreach (MediaReading r in MediaTests.Readings())
                        for (int v = -1; v < MediaDisplay.CoverVariants; v++)
                        {
                            MediaModel m = MediaDisplay.Build(r, c);
                            if (m.Kind == MediaScreen.Track) { m.CoverVariant = v; p.Ops(m); m.ArtId = ++art; }
                            p.Ops(m);
                        }
                    foreach (RadioReading r in RadioTests.Readings())
                        for (int v = -1; v < MediaDisplay.CoverVariants; v++)
                        {
                            RadioModel m = RadioDisplay.Build(r, c);
                            if (m.HasControls) m.Variant = v;
                            p.Ops(m);
                        }
                }
            }
            Assert.True(p.Budget.TotalBytes <= ImageBudget.MaxTotalBytes, "all together: " + p.Budget.TotalBytes);
            Assert.True(p.Budget.OptionalBytes > ImageBudget.MaxOptionalBytes / 2 && p.Budget.ArtBytes > ImageBudget.MaxArtBytes / 2, "the test really fills it");
        }

        /// <summary>The table of docs/59 §8.</summary>
        public static void Print()
        {
            Console.WriteLine("| Screen | images at once | KB at once | distinct images, one theme | KB |");
            Console.WriteLine("|---|---|---|---|---|");
            foreach (Row r in Screens(true))
                Console.WriteLine("| " + r.Screen + " | " + r.AtOnce + " | " + r.AtOnceBytes / 1000 + " | " + r.All.Count + " | " + Sum(r.All) / 1000 + " |");
            Dictionary<string, int> n = Together(true, true), m = Together(true, false), a = Together(false, true);
            Console.WriteLine("both themes, neutral, Media only: " + m.Count + " images, " + Sum(m) + " bytes");
            Console.WriteLine("both themes, neutral, with Radio: " + n.Count + " images, " + Sum(n) + " bytes");
            Console.WriteLine("both themes, every colour, no limit: " + a.Count + " images, " + Sum(a) + " bytes");
        }
    }
}
