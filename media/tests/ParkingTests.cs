// Camera-Free Cofano Rear Parking Radar tests (docs/71 Track 1 Stage 1A):
// band mapping, reverse trigger, exit debounce, asymmetric sectors, fault badge, Cofano layout, dirty rects, and CAFE budget.
using System;
using System.Collections.Generic;
using Media.Core;
using NavLink.Core;

namespace NavLink.Tests
{
    public static class ParkingTests
    {
        sealed class Car : ICarSource
        {
            public readonly Dictionary<int, ulong> Raw = new Dictionary<int, ulong>();
            public readonly List<int> Reads = new List<int>();
            public bool Open() { return true; }
            public bool Read(int signal, out ulong raw)
            {
                Reads.Add(signal);
                return Raw.TryGetValue(signal, out raw);
            }
        }

        [Test]
        public static void EveryProximityValueMapsToTheRightBand()
        {
            Assert.Equal(ParkingRadar.BandClear, ParkingRadar.BandOf(0), "0");
            Assert.Equal(ParkingRadar.BandStop, ParkingRadar.BandOf(1), "1");
            for (ulong r = 2; r <= 4; r++) Assert.Equal(ParkingRadar.BandClose, ParkingRadar.BandOf(r), r.ToString());
            for (ulong r = 5; r <= 7; r++) Assert.Equal(ParkingRadar.BandMedium, ParkingRadar.BandOf(r), r.ToString());
            for (ulong r = 8; r <= 10; r++) Assert.Equal(ParkingRadar.BandFar, ParkingRadar.BandOf(r), r.ToString());
            for (ulong r = 11; r <= 20; r++) Assert.Equal(ParkingRadar.BandClear, ParkingRadar.BandOf(r), r.ToString());
        }

        [Test]
        public static void OnlyReverseTriggersAndSensorsAreNotReadOtherwise()
        {
            Car c = new Car();
            c.Raw[ParkingRadar.ReverseGearSts] = 0;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 4; // D
            ParkingTracker pt = new ParkingTracker();
            ParkingTracker.RawReader read = new ParkingTracker.RawReader(c.Read);

            Assert.False(pt.Step(0, read), "not in reverse");
            Assert.False(pt.State.Active, "inactive");
            Assert.Equal(2, c.Reads.Count, "only 273 and 234 read while driving forward");
            Assert.True(c.Reads[0] == ParkingRadar.ReverseGearSts && c.Reads[1] == ParkingRadar.ShiftLeverPosition, "trigger signals");

            // Trigger via ReverseGearSts == 1
            c.Reads.Clear();
            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 2;
            c.Raw[ParkingRadar.NSPControlSts] = 0;
            c.Raw[ParkingRadar.NSPFailSts] = 0;
            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = 15;
            c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 15;
            Assert.True(pt.Step(100, read), "entered reverse");
            Assert.True(pt.State.Active && pt.State.SensorActive && !pt.State.Fault && pt.State.WorstBand == 0, "active and clear");
            Assert.True(c.Reads.Contains(ParkingRadar.LHRPulsePeriodTimeSts) && c.Reads.Contains(ParkingRadar.RHRPulsePeriodTimeSts), "sensor signals read in reverse");

            // Trigger via ShiftLeverPosition == 2 even if ReverseGearSts == 0 (seen in S1 round 1)
            pt.Reset();
            c.Raw[ParkingRadar.ReverseGearSts] = 0;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 2;
            Assert.True(pt.Step(200, read), "lever R triggers too");
            Assert.True(pt.State.Active, "active on lever R");
        }

        [Test]
        public static void ExitDebouncePreventsFlickerOnRapidShifts()
        {
            Car c = new Car();
            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 2;
            c.Raw[ParkingRadar.NSPControlSts] = 0;
            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = 9;
            c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 9;
            ParkingTracker pt = new ParkingTracker();
            ParkingTracker.RawReader read = new ParkingTracker.RawReader(c.Read);

            pt.Step(1000, read);
            Assert.True(pt.State.Active && pt.State.LeftBand == 1, "active at band 1");

            // Shift out of R briefly (R -> D -> R in 300 ms): must stay active and still track STOP (1) as in 27 Dec S2!
            c.Raw[ParkingRadar.ReverseGearSts] = 0;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 4;
            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = 1;
            c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 1;
            Assert.True(pt.Step(1100, read), "updated to STOP during debounce");
            Assert.True(pt.State.Active && pt.State.WorstBand == ParkingRadar.BandStop, "stays active during debounce");
            Assert.False(pt.Step(1399, read), "still within 400 ms debounce");
            Assert.True(pt.State.Active, "still active at 299 ms");

            // Back to R before 400 ms expires: debounce cancels cleanly
            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 2;
            pt.Step(1400, read);
            Assert.True(pt.State.Active, "back in R without flicker");

            // Leave R for good: dismisses at >= 400 ms
            c.Raw[ParkingRadar.ReverseGearSts] = 0;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 4;
            pt.Step(2000, read);
            Assert.True(pt.State.Active, "at exit moment");
            pt.Step(2350, read);
            Assert.True(pt.State.Active, "at 350 ms");
            Assert.True(pt.Step(2400, read), "exits at 400 ms");
            Assert.False(pt.State.Active, "inactive after debounce");
        }

        [Test]
        public static void IndependentLeftAndRightSectorsAndFaultState()
        {
            Car c = new Car();
            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 2;
            c.Raw[ParkingRadar.NSPControlSts] = 0;
            c.Raw[ParkingRadar.LHRNSPBuzzerReqSts] = 1;
            c.Raw[ParkingRadar.RHRNSPBuzzerReqSts] = 0;
            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = 3;
            c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 15;
            ParkingTracker pt = new ParkingTracker();
            ParkingTracker.RawReader read = new ParkingTracker.RawReader(c.Read);

            Assert.True(pt.Step(0, read), "asymmetric left close");
            Assert.Equal(ParkingRadar.BandClose, pt.State.LeftBand, "left close");
            Assert.Equal(ParkingRadar.BandClear, pt.State.RightBand, "right clear");
            Assert.Equal(ParkingRadar.BandClose, pt.State.WorstBand, "worst close");
            Assert.True(pt.State.BeepLeft && !pt.State.BeepRight, "buzzer flags");

            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = 9;
            c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 1;
            Assert.True(pt.Step(100, read), "asymmetric right stop");
            Assert.Equal(ParkingRadar.BandFar, pt.State.LeftBand, "left far");
            Assert.Equal(ParkingRadar.BandStop, pt.State.RightBand, "right stop");
            Assert.Equal(ParkingRadar.BandStop, pt.State.WorstBand, "worst stop");

            c.Raw[ParkingRadar.NSPFailSts] = 1;
            Assert.True(pt.Step(200, read), "sensor fault");
            Assert.True(pt.State.Fault && pt.State.LeftBand == 0 && pt.State.RightBand == 0, "fault clears bands");
        }

        /// <summary>One engagement of R with these signals; what the screen says after 0.1, 1 and 2 s.</summary>
        static string Says(int control, int left, int right)
        {
            Car c = new Car();
            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            if (control >= 0) c.Raw[ParkingRadar.NSPControlSts] = (ulong)control;
            if (left >= 0) c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = (ulong)left;
            if (right >= 0) c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = (ulong)right;
            ParkingTracker pt = new ParkingTracker();
            string says = "";
            for (int t = 0; t <= 2000; t += 100)
            {
                pt.Step(t, new ParkingTracker.RawReader(c.Read));
                if (t == 100 || t == 1000 || t == 2000) says += (pt.State.Active ? "[" + ParkingLayout.StatusText(pt.State, Lang.En) + "]" : "off") + " ";
            }
            return says.Trim();
        }

        [Test]
        public static void ItSaysClearOnlyWhenTheSensorsSaySo()
        {
            const string Gone = "[] [] [Parking sensors unavailable]";
            Assert.Equal("[Clear] [Clear] [Clear]", Says(0, 15, 15), "working, nothing there");
            Assert.Equal(Gone, Says(3, 15, 15), "switched off: at rest in R");
            Assert.Equal(Gone, Says(-1, 15, 15), "whether they work cannot be read");
            Assert.Equal(Gone, Says(0, 15, 0), "one side is not sent");
            Assert.Equal(Gone, Says(0, -1, 15), "one side cannot be read");
            Assert.Equal("[Close] [Close] [Close]", Says(0, 3, 0), "but an obstacle on the other side is shown");
            Assert.Equal("off off off", Says(0, 0, 0), "a car without sensors: every signal reads 0, no radar");
            Assert.Equal("off off off", Says(-1, -1, -1), "nothing can be read");
        }

        [Test]
        public static void SensorsThatFallSilentAreNotAClearWay()
        {
            Car c = new Car();
            ParkingTracker pt = new ParkingTracker();
            ParkingTracker.RawReader read = new ParkingTracker.RawReader(c.Read);
            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            c.Raw[ParkingRadar.NSPControlSts] = 0;
            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 1;
            pt.Step(0, read);
            Assert.Equal(ParkingRadar.BandStop, pt.State.WorstBand, "against the wall");
            c.Raw.Remove(ParkingRadar.LHRPulsePeriodTimeSts);
            c.Raw.Remove(ParkingRadar.RHRPulsePeriodTimeSts);
            Assert.True(pt.Step(100, read) && ParkingLayout.StatusText(pt.State, Lang.It) == "", "silent: nothing is said");
            Assert.True(pt.Step(1600, read) && pt.State.Fault, "and then that they are gone");
            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 15;
            Assert.True(pt.Step(1700, read) && !pt.State.Fault && ParkingLayout.StatusText(pt.State, Lang.It) == "Libero", "back");
            // Out of R the sensors rest within the 400 ms: no word flickers.
            c.Raw[ParkingRadar.ReverseGearSts] = 0;
            c.Raw[ParkingRadar.NSPControlSts] = 3;
            Assert.False(pt.Step(1800, read), "as it was");
            Assert.True(pt.Step(2200, read) && !pt.State.Active, "gone");
        }

        [Test]
        public static void LayoutFitsBothLanguagesBothThemesAndRepaintsOnlyChangedSector()
        {
            UnitFont meas = new UnitFont();
            ParkingState[] states = {
                new ParkingState(true, true, true, false, false, false, 15, 15),
                new ParkingState(true, true, true, false, true, true, 9, 9),
                new ParkingState(true, true, true, false, true, true, 6, 6),
                new ParkingState(true, true, true, false, true, true, 3, 3),
                new ParkingState(true, true, true, false, true, true, 1, 1),
                new ParkingState(true, true, true, false, true, false, 3, 15),
                new ParkingState(true, true, false, true, false, false, 15, 15)
            };
            foreach (Lang lang in new Lang[] { Lang.It, Lang.En })
                foreach (bool night in new bool[] { true, false })
                    foreach (ParkingState s in states)
                    {
                        List<DrawOp> ops = ParkingLayout.Render(s, night, "21:34", lang);
                        int lastImg = -1, firstTxt = int.MaxValue;
                        for (int i = 0; i < ops.Count; i++)
                        {
                            DrawOp o = ops[i];
                            Assert.True(o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240, "inside 400x240: " + o.Kind + " " + o.Image + o.Text);
                            if (o.Kind == DrawKind.Image) { lastImg = i; Assert.True(o.Image.StartsWith("pk_"), "pk prefix"); }
                            if (o.Kind == DrawKind.Text)
                            {
                                if (i < firstTxt) firstTxt = i;
                                Assert.True(meas.Width(o.Text, o.FontPx) <= o.W, lang + " fits: " + o.Text);
                            }
                        }
                        Assert.True(lastImg < firstTxt, "images drawn before texts");
                    }

            // Changing ONLY the left sector (from 0 -> 1) while status changes leaves car image and right sector untouched
            List<DrawOp> clearOps = ParkingLayout.Render(new ParkingState(true, true, true, false, false, false, 15, 15), true, "21:34", Lang.It);
            List<DrawOp> leftOps = ParkingLayout.Render(new ParkingState(true, true, true, false, true, false, 9, 15), true, "21:34", Lang.It);
            Area dirty = Dirty.Between(clearOps, leftOps);
            Assert.True(dirty.Y >= ParkingLayout.SectorY, "car image at top is NOT repainted when proximity changes: " + dirty);
        }

        [Test]
        public static void CarGlancerPollsParkingAtTenHzAndResetsOnResume()
        {
            Car c = new Car();
            c.Raw[CarScale.DnaSignal] = 0;
            c.Raw[CarScale.WaterSignal] = 120;
            c.Raw[ParkingRadar.ReverseGearSts] = 0;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 1;
            CarGlancer g = new CarGlancer(c, delegate(string s) { });

            Assert.True(g.Step(0), "initial");
            Assert.False(g.Glance.Parking.Active, "not reversing");

            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 2;
            c.Raw[ParkingRadar.NSPControlSts] = 0;
            c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = 4;
            c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = 15;
            Assert.True(g.Step(100), "enters reverse immediately at 100 ms");
            Assert.True(g.Glance.Parking.Active && g.Glance.Parking.LeftBand == 3 && g.Glance.Parking.RightBand == 0, "bands in CarGlance");

            g.Resume();
            c.Raw[ParkingRadar.ReverseGearSts] = 0;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 4;
            Assert.True(g.Step(200), "resumed out of reverse");
            Assert.False(g.Glance.Parking.Active, "reset on resume");
        }

        [Test]
        public static void ParkingRadarFitsInsideUnitCacheWithoutEvictingDnaFilms()
        {
            UnitImages unit = new UnitImages();
            unit.Drawn("dr_background_n", 400, 240);
            foreach (DnaMode m in new DnaMode[] { DnaMode.Dynamic, DnaMode.AllWeather })
            {
                DnaFilm f = DnaPopup.Film(m);
                for (int i = 0; i < f.Pictures; i++)
                    for (int k = 0; k < f.Parts(i); k++)
                    {
                        Area a = f.Place(i, k);
                        unit.Drawn(f.Image(i, k), a.W, a.H);
                    }
            }
            int beforeBytes = unit.Bytes;
            // Draw one active frame of ParkingLayout: car + left sector + right sector = 40,416 px (161.7 KB)
            List<DrawOp> ops = ParkingLayout.Render(new ParkingState(true, true, true, false, true, true, 4, 4), true, "21:34", Lang.It);
            int addedPx = 0;
            for (int i = 0; i < ops.Count; i++)
                if (ops[i].Kind == DrawKind.Image) { unit.Drawn(ops[i].Image, ops[i].W, ops[i].H); addedPx += ops[i].W * ops[i].H; }
            Assert.Equal(40416, addedPx, "3 compact patches total 40,416 px");
            Assert.True(beforeBytes + addedPx * 4 <= ImageBudget.HmiBytes, "fits inside 5 MiB without evicting a single DNA picture");
            foreach (DnaMode m in new DnaMode[] { DnaMode.Dynamic, DnaMode.AllWeather })
                foreach (string img in DnaPopup.Film(m).Images())
                    Assert.True(unit.Has(img), "DNA picture still cached: " + img);
        }
    }
}
