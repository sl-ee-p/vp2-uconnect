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

        /// <summary>The car in R with its key on, somebody walking about behind it (DEVICE, 29 Dec, five readings a second; 117 was 0 all the time, 116 too): ms, tone left (115), tone right (114), distance (118 and 119).</summary>
        static readonly int[] Walk = {
            6235, 0, 0, 15,  18964, 0, 0, 6,  19166, 1, 1, 6,  19367, 1, 0, 3,  19568, 1, 0, 2,  19970, 1, 0, 1,  20372, 1, 0, 0,  21176, 1, 1, 0,  21578, 0, 0, 15,
            21779, 1, 0, 0,  22382, 1, 0, 15,  22583, 0, 0, 15,  26804, 1, 1, 14,  27005, 0, 0, 15,  29819, 0, 1, 4,  30020, 0, 1, 1,  30422, 0, 1, 0,  31226, 1, 1, 0,
            31837, 0, 0, 15,  32038, 1, 1, 0,  32239, 0, 1, 0,  32440, 0, 0, 15,  32641, 0, 1, 0,  33847, 0, 0, 15,  38069, 1, 1, 6,  38270, 0, 1, 4,  38471, 0, 1, 3,
            38672, 0, 1, 1,  38873, 0, 1, 0,  39275, 1, 1, 0,  39476, 0, 0, 15,  40079, 1, 1, 4,  40481, 0, 1, 0,  40883, 0, 0, 15,  41285, 1, 1, 6,  41486, 0, 0, 15,
            44501, 1, 1, 11,  44702, 1, 1, 7,  44903, 0, 0, 15,  45104, 1, 1, 3,  45305, 1, 1, 1,  45506, 1, 1, 0,  45908, 0, 0, 15,  46913, 1, 1, 5,  47114, 1, 1, 6,
            47315, 1, 1, 7,  47516, 0, 0, 15,  48521, 1, 1, 10,  48722, 0, 0, 15,  51737, 1, 1, 8,  51953, 1, 1, 7,  52154, 1, 1, 5,  52355, 1, 1, 3,  52757, 1, 1, 1,
            52958, 1, 1, 0,  54767, 0, 0, 15,  60797, 1, 0, 2,  60998, 1, 0, 1,  61199, 1, 0, 0,  61601, 1, 1, 0,  62003, 1, 0, 0,  62204, 0, 0, 15 };
        const int WalkEnds = 73061;

        [Test]
        public static void SomebodyBehindTheCarIsShownDownToTheNearest()
        {
            Car c = new Car();
            c.Raw[ParkingRadar.ReverseGearSts] = 1;
            c.Raw[ParkingRadar.ShiftLeverPosition] = 2;
            c.Raw[ParkingRadar.NSPControlSts] = c.Raw[ParkingRadar.NSPFailSts] = 0;
            ParkingTracker pt = new ParkingTracker();
            int stops = 0, onlyLeft = 0, onlyRight = 0;
            for (int t = Walk[0], k = 0; t <= WalkEnds; t += 100)
            {
                while (k + 4 < Walk.Length && Walk[k + 4] <= t) k += 4;
                bool l = Walk[k + 1] == 1, r = Walk[k + 2] == 1;
                int far = Walk[k + 3];
                c.Raw[ParkingRadar.LHRNSPBuzzerReqSts] = (ulong)Walk[k + 1];
                c.Raw[ParkingRadar.RHRNSPBuzzerReqSts] = (ulong)Walk[k + 2];
                c.Raw[ParkingRadar.LHRPulsePeriodTimeSts] = c.Raw[ParkingRadar.RHRPulsePeriodTimeSts] = (ulong)far;
                pt.Step(t, new ParkingTracker.RawReader(c.Read));
                ParkingState s = pt.State;
                string says = ParkingLayout.StatusText(s, Lang.En), at = t + " ms: " + says;
                Assert.False(s.Fault || says == "", at);
                Assert.Equal(far == 15, says == "Clear", at);
                if (far <= 1) { Assert.Equal("STOP", says, at); stops++; }
                if (far == 15 || !(l || r)) continue;
                Assert.Equal(l, s.LeftStep > 0, "left, " + at);
                Assert.Equal(r, s.RightStep > 0, "right, " + at);
                if (!r) onlyLeft++;
                if (!l) onlyRight++;
            }
            Assert.True(stops > 80 && onlyLeft > 10 && onlyRight > 10, stops + " " + onlyLeft + " " + onlyRight);
        }

        [Test]
        public static void ADistanceBelongsToTheSideThatBeeps()
        {
            Assert.Equal(1, ParkingRadar.Side(0, 0, true, false), "one long tone: the nearest");
            Assert.Equal(15, ParkingRadar.Side(0, 0, false, true), "it beeps on the other side");
            Assert.Equal(0, ParkingRadar.Side(0, 0, false, false), "no tone: not sent");
            Assert.Equal(6, ParkingRadar.Side(6, 6, false, false), "the distance comes a moment before the tone: shown on both sides");
            Assert.Equal(10, ParkingRadar.Side(14, 14, true, true), "it beeps: something is there");
            Assert.Equal(15, ParkingRadar.Side(15, 15, true, false), "the tone goes a moment after the obstacle");
            Assert.Equal(4, ParkingRadar.Side(4, 9, false, true), "a car with a distance for each side");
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

        static string Pictures(int left, int right, bool fault)
        {
            string s = "";
            foreach (DrawOp op in ParkingLayout.Render(new ParkingState(true, true, true, fault, true, true, left, right), false, "", Lang.It)) if (op.Kind == DrawKind.Image) s += op.Image + " ";
            return s.Trim();
        }

        [Test]
        public static void TheCurtainStandsWhereTheObstacleIs()
        {
            Assert.Equal("pk_ground_d", Pictures(15, 15, false), "nothing there");
            Assert.Equal("pk_ground_d", Pictures(0, 12, false), "no steps the car knows");
            Assert.Equal("pk_ground_d pk_b4_d", Pictures(4, 4, false), "the same on both sides: one curtain");
            Assert.Equal("pk_ground_d pk_l2_d pk_r9_d", Pictures(2, 9, false), "each side its own");
            Assert.Equal("pk_ground_d pk_r10_d", Pictures(15, 10, false), "one side only");
            Assert.Equal("pk_ground_d pk_fault_d", Pictures(1, 1, true), "sensors that do not answer");
            Assert.False(new ParkingState(true, true, true, false, true, true, 9, 9).Same(new ParkingState(true, true, true, false, true, true, 8, 8)), "every step is a new picture");
            // Nearer is higher on the screen, up to the bumper.
            int foot = 1000;
            for (int raw = 10; raw >= 1; raw--)
            {
                int i = Array.IndexOf(ParkingPictures.Name, "b" + raw), y = ParkingPictures.Y[i] + ParkingPictures.H[i];
                if (raw > 1) Assert.True(y < foot, "step " + raw);         // STOP also lights the ground
                foot = y;
            }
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

            // An obstacle that comes nearer repaints the ground, never the car.
            List<DrawOp> before = ParkingLayout.Render(new ParkingState(true, true, true, false, true, true, 9, 9), true, "21:34", Lang.It);
            for (int raw = 8; raw >= 2; raw--)
            {
                List<DrawOp> after = ParkingLayout.Render(new ParkingState(true, true, true, false, true, true, raw, raw), true, "21:34", Lang.It);
                Area dirty = Dirty.Between(before, after);
                Assert.True(!dirty.Empty && dirty.Y >= 95, raw + ": " + dirty);
                before = after;
            }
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

        /// <summary>The films of the DNA switch take 5.0 of the 5.2 MB; what the radar pushes out is sent again afterwards (src/Common/rehearsal/PlayerTests.cs). Its own pictures must stay.</summary>
        [Test]
        public static void TheRadarsOwnPicturesFitTheUnitsMemory()
        {
            foreach (bool night in new bool[] { true, false })
            {
                UnitImages unit = new UnitImages();
                int sent = 0, first = 0;
                for (int round = 0; round < 2; round++)
                    for (int left = 1; left <= 11; left++)
                        for (int right = 1; right <= 11; right++)
                            foreach (DrawOp op in ParkingLayout.Render(new ParkingState(true, true, true, false, true, true, left, right), night, "21:34", Lang.It))
                                if (op.Kind == DrawKind.Image && unit.Drawn(op.Image, op.W, op.H)) { sent++; if (round == 0) first++; }
                Assert.Equal(31, first, "the ground and thirty curtains, each once");
                Assert.Equal(first, sent, "and never again");
                Assert.True(unit.Bytes < 2000000, unit.Bytes + " bytes");
            }
        }
    }
}
