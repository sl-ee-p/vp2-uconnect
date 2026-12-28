// What the Media screen shows of the car (media/core/Car.cs), and whether the pop-ups' images are on the unit when the DNA switch is turned (media/core/SendAhead.cs, docs/70 §3).
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class CarTests
    {
        /// <summary>A car whose signals the test sets; one that is not set is missing.</summary>
        sealed class Car : ICarSource
        {
            public readonly Dictionary<int, ulong> Raw = new Dictionary<int, ulong>();
            public readonly List<int> Reads = new List<int>();
            public bool Known = true, Throws;
            public int Opens;
            public bool Open() { Opens++; return Known; }
            public bool Read(int signal, out ulong raw)
            {
                Reads.Add(signal);
                if (Throws) throw new InvalidOperationException("broken");
                return Raw.TryGetValue(signal, out raw);
            }
        }

        static readonly List<string> lines = new List<string>();
        static CarGlancer Glancer(Car c) { lines.Clear(); return new CarGlancer(c, delegate(string s) { lines.Add(s); }); }
        static string Says(CarGlancer g) { return g.Glance.Dna + " " + (g.Glance.Water == CarGlance.NoWater ? "-" : g.Glance.Water.ToString()) + (g.Glance.Cold ? " cold" : ""); }

        [Test]
        public static void TheSwitchIsReadOftenTheCoolantOnceASecondAndNothingElse()
        {
            Car c = new Car();
            c.Raw[CarScale.DnaSignal] = 0;
            c.Raw[CarScale.WaterSignal] = 60;
            CarGlancer g = Glancer(c);
            int changed = 0;
            for (int t = 0; t < 3000; t += CarGlancer.StepMs) if (g.Step(t)) changed++;
            Assert.Equal("Natural 20 cold", Says(g), "raw 0 and 60");
            Assert.Equal(1, changed, "the same values are no news");
            Assert.Equal(30, c.Reads.FindAll(delegate(int s) { return s == CarScale.DnaSignal; }).Count, "switch");
            Assert.Equal(30, c.Reads.FindAll(delegate(int s) { return s == ParkingRadar.ReverseGearSts; }).Count, "reverse gear");
            Assert.Equal(33, c.Reads.FindAll(delegate(int s) { return s == ParkingRadar.ShiftLeverPosition; }).Count, "lever");
            Assert.Equal(3, c.Reads.FindAll(delegate(int s) { return s == CarScale.WaterSignal; }).Count, "coolant");
            Assert.Equal(3, c.Reads.FindAll(delegate(int s) { return s == ComfortSignals.LowBeamSts; }).Count, "low beam");
            Assert.Equal(3, c.Reads.FindAll(delegate(int s) { return s == ComfortSignals.DriverDoorSts; }).Count, "driver door");
            Assert.Equal(3, c.Reads.FindAll(delegate(int s) { return s == ComfortSignals.EngineSts; }).Count, "engine");
            Assert.Equal(0, c.Reads.FindAll(delegate(int s) { return s >= 114 && s <= 119; }).Count, "parking sensors not read out of reverse");
            Assert.Equal(105, c.Reads.Count, "nothing else");
            c.Raw[CarScale.DnaSignal] = 2;
            Assert.True(g.Step(3010) && g.Glance.Dna == DnaMode.Dynamic, "a turn is seen at the next reading");
            c.Raw[CarScale.DnaSignal] = 7;
            Assert.False(g.Step(3110), "not available: as before");
            Assert.Equal(1, c.Opens, "opened once");
        }

        /// <summary>As MediaWidget does it: what was known before the screen came back does not count, the next news does.</summary>
        [Test]
        public static void AfterAnotherScreenTheFirstTurnOfTheSwitchCountsAgain()
        {
            foreach (int meanwhile in new int[] { 0, 3 })
            {
                Car c = new Car();
                c.Raw[CarScale.DnaSignal] = 0;
                c.Raw[CarScale.WaterSignal] = 125;
                CarGlancer g = Glancer(c);
                DnaPopup p = new DnaPopup();
                g.Step(0);
                p.Feed(g.Glance.Dna, 0);
                p.Forget();
                CarGlance old = g.Glance;
                c.Raw[CarScale.DnaSignal] = (ulong)meanwhile;
                g.Resume();
                Assert.True(g.Step(60000) && g.Glance != old, "the same values are news after coming back");
                p.Feed(g.Glance.Dna, 60000);
                Assert.Equal(PopupKind.None, p.Shown, "turned while away: nothing");
                Assert.True(p.Ahead().Count > 0, "and the next pop-up is prepared");
                Assert.False(g.Step(60100), "once");
                c.Raw[CarScale.DnaSignal] = 2;
                g.Step(60200);
                p.Feed(g.Glance.Dna, 60200);
                Assert.Equal(PopupKind.Dynamic, p.Shown, "turned now");
            }
        }

        [Test]
        public static void ColdUntilEightyAndWithoutFlicker()
        {
            Car c = new Car();
            CarGlancer g = Glancer(c);
            string seen = "";
            int t = 0;
            foreach (int water in new int[] { 20, 79, 80, 76, 74, 81, 255 - 40, -40 })
            {
                c.Raw[CarScale.WaterSignal] = (ulong)(water + 40);
                g.Step(t += 1000);
                seen += Says(g).Substring(5) + ",";
            }
            Assert.Equal("20 cold,79 cold,80,76,74 cold,81,-,-,", seen, "all bits set and 0 are no temperature");
        }

        [Test]
        public static void ACarThatDoesNotAnswerIsAskedAFewTimesAndNeverRead()
        {
            Car c = new Car();
            c.Known = false;
            CarGlancer g = Glancer(c);
            for (int t = 0; t < 300000; t += 100) g.Step(t);
            Assert.Equal(CarGlancer.Tries, c.Opens, "tries");
            Assert.Equal(0, c.Reads.Count, "reads");
            Assert.True(g.Glance == CarGlance.Nothing, "nothing to show");
            c.Known = true;
            c.Raw[CarScale.DnaSignal] = 3;
            g.Resume();
            g.Step(300100);
            Assert.Equal(DnaMode.AllWeather, g.Glance.Dna, "another chance when the screen comes back");
            c = new Car();
            c.Throws = true;
            g = Glancer(c);
            for (int t = 0; t < 5000; t += 100) g.Step(t);
            Assert.True(lines.Count <= 14, "the same failure is not written ten times a second: " + lines.Count);
            Assert.True(g.Glance.Dna == DnaMode.None && g.Glance.Water == CarGlance.NoWater, "a read that throws is a missing value");
        }

        [Test]
        public static void TheLowerCornersSayItInBothThemesAndNothingWithoutACar()
        {
            UnitFont meas = new UnitFont();
            MediaContext c = MediaTests.Context(Lang.It, true);
            foreach (bool night in new bool[] { true, false })
                foreach (MediaReading r in MediaTests.Readings())
                {
                    c.Night = night;
                    MediaModel m = MediaDisplay.Build(r, c);
                    List<DrawOp> plain = CofanoLayout.Render(m, meas);
                    Assert.Equal(plain.Count, CofanoLayout.Render(m, meas, MediaButton.None, CarGlance.Nothing).Count, "nothing known");
                    foreach (DnaMode mode in new DnaMode[] { DnaMode.Natural, DnaMode.Dynamic, DnaMode.AllWeather })
                    {
                        List<DrawOp> ops = CofanoLayout.Render(m, meas, MediaButton.None, new CarGlance(mode, -12, true));
                        Assert.Equal(plain.Count + 2, ops.Count, "two texts");
                        Assert.Equal("-12 °C|" + DnaPopup.Name(mode), ops[plain.Count].Text + "|" + ops[plain.Count + 1].Text, "what they say");
                        for (int i = plain.Count; i < ops.Count; i++)
                        {
                            Assert.True(meas.Width(ops[i].Text, ops[i].FontPx) <= ops[i].W, "fits: " + ops[i].Text);
                            Assert.True(ops[i].Y + ops[i].FontPx * 3 / 2 <= 240, "on the screen");
                            int w = meas.Width(ops[i].Text, ops[i].FontPx) - 8;      // the longest one reaches 4 pixels into the empty corner of a button's image
                            for (int k = 1; k < plain.Count; k++)            // 0 is the background
                                Assert.False(new Area(ops[i].X + (ops[i].W - w) / 2, ops[i].Y, w, 20).Meets(new Area(plain[k].X, plain[k].Y, plain[k].W, plain[k].Kind == DrawKind.Text ? plain[k].FontPx : plain[k].H)), ops[i].Text + " over " + plain[k].Text + plain[k].Image);
                        }
                    }
                    Assert.False(CofanoLayout.Render(m, meas, MediaButton.None, new CarGlance(DnaMode.None, 90, false))[plain.Count].Color == CofanoColors.For(night).Cold, "warm: no longer blue");
                }
        }

        // ---- images on the unit ----

        [Test]
        public static void TheUnitKeepsFiftyImagesAndFiveMegabytes()
        {
            UnitImages u = new UnitImages();
            for (int i = 0; i < 50; i++) Assert.True(u.Drawn("i" + i, 10, 10), "sent");
            Assert.False(u.Drawn("i0", 10, 10), "there");
            u.Drawn("new", 10, 10);
            Assert.True(u.Has("i0") && !u.Has("i1") && u.Count == 50, "the one not drawn for the longest time goes");
            int n = u.Count;
            u.Orphan("i5");
            Assert.True(!u.Has("i5") && u.Count == n && u.Drawn("i5", 10, 10), "our object is gone: its copy takes up room, but a new one is sent");
            u.Clear();
            for (int i = 0; i < 14; i++) u.Drawn("s" + i, 400, 240);
            Assert.True(u.Count == 13 && !u.Has("s0") && u.Bytes <= 0x500000, "thirteen whole screens");
        }

        /// <summary>A song after the other on the Media screen as MediaWidget paints it, for `seconds`; at the turns of the switch the film's images are counted that have to be sent while it plays.</summary>
        sealed class Song : IMediaFeed
        {
            const int Length = 200;
            public long Now;
            public string LastError { get { return ""; } }
            public MediaReading Poll()
            {
                MediaReading r = new MediaReading();
                r.Source = MediaSource.Bluetooth; r.Deck = Deck.Play;
                r.PositionS = (int)(Now / 1000 % Length); r.DurationS = Length;
                r.TrackNo = 1 + (int)(Now / 1000 / Length); r.TrackCount = 9;
                r.Title = "Volare " + r.TrackNo; r.Artist = "Domenico Modugno"; r.Album = "Nel blu dipinto di blu";
                return r;
            }
        }

        static Dictionary<string, Area> Sizes()
        {
            Dictionary<string, Area> d = new Dictionary<string, Area>();
            foreach (DnaMode m in new DnaMode[] { DnaMode.Natural, DnaMode.Dynamic, DnaMode.AllWeather })
                for (int i = 0; i < DnaPopup.Film(m).Pictures; i++) for (int k = 0; k < DnaPopup.Film(m).Parts(i); k++) d[DnaPopup.Film(m).Image(i, k)] = DnaPopup.Film(m).Place(i, k);
            return d;
        }

        [Test]
        public static void InMediaThePopUpsImagesAreThereWheneverTheSwitchIsTurned()
        {
            Dictionary<string, Area> sizes = Sizes();
            UnitImages unit = new UnitImages();
            SendAhead ahead = new SendAhead(unit, 350, 4000);
            DnaPopup popup = new DnaPopup();
            Canvas canvas = new Canvas();
            ScreenPainter painter = new ScreenPainter(new UnitFont());
            Song song = new Song();
            MediaEngine engine = new MediaEngine(song, null, null, new MediaEvents(), null);
            DateTime local = new DateTime(2026, 12, 27, 16, 0, 0);
            DnaMode[] turns = { DnaMode.Natural, DnaMode.Dynamic, DnaMode.Natural, DnaMode.AllWeather, DnaMode.Natural, DnaMode.AllWeather, DnaMode.Natural, DnaMode.Dynamic };
            int turned = 0, late = 0, sent = 0, whole = 0, busy = 0;
            long nextTurn = 0;
            string minute = "";
            Random rnd = new Random(5);
            ahead.Wait(0);
            for (long t = 0; t < 1800000; t += 100)
            {
                song.Now = t;
                engine.Step(t, local.AddMilliseconds(t));
                if (t >= nextTurn)
                {
                    painter.Car = new CarGlance(turns[turned % turns.Length], 85, false);
                    popup.Feed(turns[turned++ % turns.Length], t);
                    nextTurn = t + 25000 + rnd.Next(120000);
                }
                bool on = popup.Shown != PopupKind.None;
                if (engine.Frame.Media.Clock != minute) { minute = engine.Frame.Media.Clock; canvas.Lost(); }
                Area due = canvas.Show(popup.Over(painter.Ops(engine.Frame), t), (int)t);
                if (!due.Empty)
                    foreach (DrawOp o in canvas.Paint(due))
                        if (o.Kind == DrawKind.Image && unit.Drawn(o.Image, o.W, o.H) && o.Image.StartsWith("dna_")) late++;
                if (on && popup.Shown == PopupKind.None) ahead.Wait((int)t, SendAhead.AfterFilmMs);
                if (on || t % 500 != 0 || !ahead.Due(popup.Ahead(), (int)t)) continue;
                busy++;
                for (int ms = 0; ahead.Next != null && ms < 70; )                       // a whole picture takes about 140 ms, one that is there 2 ms (docs/70 §3)
                {
                    Area a = sizes[ahead.Next];
                    if (unit.Drawn(ahead.Next, a.W, a.H)) { sent++; ms += 4 + a.W * a.H * 140 / 96000; if (a.W * a.H == 96000) whole++; }
                    else ms += 2;
                    ahead.Done((int)t);
                }
            }
            Assert.True(turned > 15, "turns " + turned);
            Assert.Equal(0, late, "images sent while a pop-up played");
            Assert.True(busy < 1800 / 5, "turns of sending in half an hour: " + busy + ", images " + sent + ", whole ones " + whole);
            Console.WriteLine("     half an hour of music, " + turned + " turns of the switch: " + busy + " turns of sending, " + sent + " images, " + whole + " of them whole");
        }
    }
}
