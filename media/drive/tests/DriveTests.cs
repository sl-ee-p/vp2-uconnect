// The driving data screen off-car: values, acceleration from the speed, peaks, missing signals, layout and what a new value repaints.
using System;
using System.Collections.Generic;
using System.Threading;
using Drive.Core;
using Drive.Harness;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;
using Vp2Common;
using Vp2DriveApp;

public static class DriveTests
{
    static readonly DateTime Noon = new DateTime(2026, 12, 26, 12, 0, 0);

    /// <summary>A car whose signals the test sets; a signal that is not set is missing.</summary>
    sealed class Car : ICarSource
    {
        public readonly Dictionary<int, ulong> Raw = new Dictionary<int, ulong>();
        public bool Known = true, Throws;
        public int Opens, Reads, HangMs;
        public bool Open() { Opens++; return Known; }
        public bool Read(int signal, out ulong raw)
        {
            Reads++;
            if (HangMs > 0) Thread.Sleep(HangMs);
            if (Throws) throw new InvalidOperationException("broken");
            return Raw.TryGetValue(signal, out raw);
        }
        public void Speed(double kmh) { Raw[CarScale.SpeedSignal] = (ulong)(kmh / CarScale.SpeedFactor); }
    }

    static readonly List<string> lines = new List<string>();
    static void Log(string s) { lock (lines) lines.Add(s); }
    static DriveEngine Engine(ICarSource car, CarScale scale) { return new DriveEngine(car, scale, Lang.It, new LogLine(Log)); }

    static double Ramp(double g, int stepMs)
    {
        Acceleration a = new Acceleration();
        for (int t = 0; t <= 1000; t += stepMs)
        {
            double v = 60 + g * 9.80665 * 3.6 * t / 1000;
            a.Add(t, Math.Floor(v / CarScale.SpeedFactor) * CarScale.SpeedFactor);
        }
        return a.Value;
    }

    [Test] public static void Acceleration_from_the_stepped_speed_is_right_to_two_hundredths()
    {
        foreach (double g in new double[] { 0, 0.05, 0.21, 0.4, -0.35, -0.9 })
            foreach (int step in new int[] { 50, 100, 130 })
                Assert.True(Math.Abs(Ramp(g, step) - g) < 0.02, g + " g every " + step + " ms: " + Ramp(g, step));
    }

    [Test] public static void No_acceleration_without_enough_samples_after_a_gap_or_from_a_jump()
    {
        Acceleration a = new Acceleration();
        for (int t = 0; t < 400; t += 100) a.Add(t, 50);
        Assert.True(double.IsNaN(a.Value), "too short");
        for (int t = 400; t < 800; t += 100) a.Add(t, 50);
        Assert.True(Math.Abs(a.Value) < 1e-9, "steady speed: " + a.Value);
        a.Add(5000, 90);
        Assert.True(double.IsNaN(a.Value), "after a gap the old samples do not count");
        for (int t = 5100; t < 5600; t += 100) a.Add(t, t < 5300 ? 90 : 0);
        Assert.True(double.IsNaN(a.Value), "a jump from 90 to 0 is no braking");
    }

    [Test] public static void Turbo_is_left_out_without_a_scaling_or_when_the_car_does_not_send_it()
    {
        Car car = new Car();
        car.Speed(50);
        car.Raw[CarScale.BoostSignal] = 80;
        CarScale unknown = new CarScale();
        unknown.BoostFactor = 0;
        DriveEngine e = Engine(car, unknown);
        e.Step(0, Noon);
        Assert.Equal("Accelerazione g", e.Model.Label, "scaling unknown");
        Assert.Equal(14, car.Reads, "and the signal is not even read: eight others, two for reverse, three for comfort and the glow plugs' fault");
        e = Engine(car, CarScale.Car);
        e.Step(0, Noon);
        Assert.Equal("Turbo", e.Model.Label, "sent");
        Assert.Equal("0.8", e.Model.Value, "value, with a point (owner)");
        car.Raw.Remove(CarScale.BoostSignal);
        e.Step(450, Noon);
        Assert.Equal("--", e.Model.Value, "gone for a moment: no value, but the screen keeps its shape");
        Assert.Equal("Turbo", e.Model.Label, "shape");
        car.Raw[CarScale.BoostSignal] = 144;
        e.Step(900, Noon);
        Assert.Equal("1.4", e.Model.Value, "the most of the drive of 2026-12-26: no dashes");
        car.Raw[CarScale.BoostSignal] = 0xFF;
        e.Step(1350, Noon);
        Assert.Equal("--", e.Model.Value, "all bits set is no 2.6 bar");
    }

    [Test] public static void Missing_and_impossible_values_are_dashes_never_zero()
    {
        Car car = new Car();
        DriveEngine e = Engine(car, CarScale.Car);
        e.Step(0, Noon);
        Assert.Equal("-- -- --", e.Model.Value + " " + string.Join(" ", e.Model.SmallValues), "nothing sent");
        car.Raw[CarScale.SpeedSignal] = 0x1FFF;
        car.Raw[CarScale.RevsSignal] = 0xFF;
        e.Step(450, Noon);
        Assert.Equal("-- --", string.Join(" ", e.Model.SmallValues), "all bits set");
        car.Speed(0);
        car.Raw[CarScale.RevsSignal] = 27;
        e.Step(900, Noon);
        Assert.Equal("0 850", string.Join(" ", e.Model.SmallValues), "standing with the engine running");
    }

    [Test] public static void Peaks_hold_ignore_braking_and_start_again_on_a_tap()
    {
        Car car = new Car();
        DriveEngine e = Engine(car, CarScale.Car);
        int t = 0;
        double v = 20;
        for (; t < 2000; t += 100) { car.Speed(v); v += 1; e.Step(t, Noon); }          // 10 km/h a second: 0.28 g
        Assert.Equal("max 0.28", e.Model.Peak, "peak");
        Assert.False(e.Model.Braking, "forwards");
        for (; t < 4000; t += 100) { car.Speed(v); v -= 1; e.Step(t, Noon); }
        Assert.True(e.Model.Braking, "braking");
        Assert.True(e.Model.Value.StartsWith("-0.28") || e.Model.Value.StartsWith("-0.29"), e.Model.Value);
        Assert.Equal("max 0.28", e.Model.Peak, "still there");
        e.StartAgain();
        car.Speed(v);
        Assert.True(e.Step(t, Noon), "the tap shows at once");
        Assert.Equal("max 0.00", e.Model.Peak, "started again");
        Assert.Equal(-1, e.Model.PeakBlock, "no block");
    }

    [Test] public static void A_car_that_is_not_ours_is_never_read_and_asked_again_only_on_reopening()
    {
        Car car = new Car();
        car.Known = false;
        DriveEngine e = Engine(car, CarScale.Car);
        for (int t = 0; t < 5000; t += 100) e.Step(t, Noon);
        Assert.Equal(0, car.Reads, "reads");
        Assert.Equal(1, car.Opens, "asked once");
        Assert.Equal("Nessun dato dall'auto", e.Model.Message, "said so");
        car.Known = true;
        car.Speed(30);
        e.Resume();
        e.Step(5000, Noon);
        Assert.Equal("30", e.Model.SmallValues[0], "after reopening");
        e.Resume();
        e.Step(5400, Noon);
        Assert.Equal(2, car.Opens, "a car that answers is not opened again");
    }

    [Test] public static void A_read_that_throws_is_a_missing_value()
    {
        Car car = new Car();
        car.Throws = true;
        DriveEngine e = Engine(car, CarScale.Car);
        e.Step(0, Noon);
        Assert.Equal("--", e.Model.SmallValues[0], "speed");
    }

    [Test] public static void Numbers_change_slower_than_the_bar()
    {
        SimulatedCar car = new SimulatedCar();
        DriveEngine e = Engine(car, CarScale.Car);
        int pictures = 0, texts = 0;
        string last = "";
        for (int t = 0; t < 9000; t += DriveEngine.SampleMs)
        {
            car.Now = t;
            if (!e.Step(t, Noon)) continue;
            pictures++;
            string s = e.Model.Value + string.Join(" ", e.Model.SmallValues);
            if (s != last) texts++;
            last = s;
        }
        Assert.Equal(60, pictures, "pictures in 9 s");
        Assert.True(texts <= 20, "texts changed " + texts + " times");
    }

    static bool Inside(DrawOp o)
    {
        if (o.Kind == DrawKind.Line) return Math.Abs(o.X - 200) < 33 && Math.Abs(o.W - 200) < 33 && Math.Abs(o.Y - 188) < 33 && Math.Abs(o.H - 188) < 33;
        return o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240;
    }

    [Test] public static void Every_moment_of_the_drive_fits_the_screen()
    {
        UnitFont meas = new UnitFont();
        foreach (bool boost in new bool[] { true, false })
        {
            SimulatedCar car = new SimulatedCar();
            car.SendsBoost = boost;
            DriveEngine e = Engine(car, CarScale.Car);
            for (int t = 0; t < 45000; t += 100)
            {
                car.Now = t;
                e.Step(t, Noon);
                foreach (DrawOp o in DriveLayout.Render(e.Model, meas))
                {
                    Assert.True(Inside(o), t + " ms: " + o.Kind + " " + o.Text + " at " + o.X + "," + o.Y);
                    if (o.Kind == DrawKind.Text) Assert.True(meas.Width(o.Text, o.FontPx) <= o.W, "too wide: " + o.Text);
                }
            }
        }
    }

    [Test] public static void Digits_stay_in_place_when_braking_starts()
    {
        UnitFont meas = new UnitFont();
        DriveModel a = DriveEngine.Empty(Noon, Lang.It), b = DriveEngine.Empty(Noon, Lang.It);
        a.Value = "0.21"; b.Value = "-0.34";
        int xa = -1, xb = -2;
        foreach (DrawOp o in DriveLayout.Render(a, meas)) if (o.Text == "0.21") xa = o.X;
        foreach (DrawOp o in DriveLayout.Render(b, meas)) if (o.Text == "0.34") xb = o.X;
        Assert.Equal(xa, xb, "x of the digits");
    }

    /// <summary>The picture after a second of the same push, in m/s².</summary>
    static DriveModel Pushed(double along, double aside)
    {
        Car car = new Car();
        car.Speed(50);
        car.Raw[CarScale.AlongSignal] = (ulong)Math.Round(2048 + along / CarScale.AlongFactor);
        car.Raw[CarScale.AsideSignal] = (ulong)Math.Round(2048 + aside / CarScale.AsideFactor);
        DriveEngine e = Engine(car, CarScale.Car);
        for (int t = 0; t < 1000; t += DriveEngine.SampleMs) e.Step(t, Noon);
        return e.Model;
    }

    static void Dot(DriveModel m, out int x, out int y)
    {
        x = y = -1;
        foreach (DrawOp o in DriveLayout.Render(m, new UnitFont())) if (o.Kind == DrawKind.Rect && o.W == 6 && o.H == 6) { x = o.X + 3; y = o.Y + 3; }
    }

    [Test] public static void The_dot_moves_like_a_marble_in_a_bowl()
    {
        int x, y;
        Dot(Pushed(0, 0), out x, out y);
        Assert.Equal("200,188", x + "," + y, "at rest in the middle");
        Dot(Pushed(3.92, 0), out x, out y);
        Assert.Equal("200,203", x + "," + y, "0.4 g forwards: down, half way");
        Dot(Pushed(-3.92, 0), out x, out y);
        Assert.Equal("200,173", x + "," + y, "braking: up");
        Dot(Pushed(0, 3.92), out x, out y);
        Assert.Equal("215,188", x + "," + y, "left turn: to the right");
        Dot(Pushed(-12, 9), out x, out y);
        double r = Math.Sqrt((x - 200) * (x - 200) + (y - 188) * (y - 188));
        Assert.True(r > 28 && r < 32, "beyond the rim it stays inside: " + r);
    }

    static string RimOf(DriveModel m)
    {
        string s = "";
        for (int i = 0; i < m.Rim.Length; i++) s += (i > 0 ? " " : "") + m.Rim[i] + (m.RimMax[i] ? "max" : "");
        return s;
    }

    [Test] public static void Rim_numbers_are_the_force_of_now_and_its_maximum_once_it_swings_away()
    {
        Assert.Equal("0.40 0.00max 0.00max 0.00max", RimOf(Pushed(-3.92, 0)), "braking: up, now");
        Assert.Equal("0.00max 0.20 0.31 0.00max", RimOf(Pushed(3.04, 1.96)), "accelerating in a left turn");
        Car car = new Car();
        car.Speed(50);
        DriveEngine e = Engine(car, CarScale.Car);
        int t = 0;
        double[] pushes = { -3.92, -1.96, 2.94 };                  // braking hard, then lightly, then accelerating
        string[] want = { "0.40 0.00max 0.00max 0.00max", "0.20 0.00max 0.00max 0.00max", "0.40max 0.00max 0.30 0.00max" };
        for (int i = 0; i < pushes.Length; i++)
        {
            car.Raw[CarScale.AlongSignal] = (ulong)Math.Round(2048 + pushes[i] / CarScale.AlongFactor);
            car.Raw[CarScale.AsideSignal] = 2048;
            for (int k = 0; k < 24; k++, t += DriveEngine.SampleMs) e.Step(t, Noon);
            Assert.Equal(want[i], RimOf(e.Model), "push " + i);
        }
        List<uint> colours = new List<uint>();
        foreach (DrawOp o in DriveLayout.Render(e.Model, new UnitFont())) if (o.Text == "0.40" || o.Text == "0.30") colours.Add(o.Color);
        Assert.True(colours.Count == 2 && colours[0] != colours[1], "another colour for the maximum");
        e.StartAgain();
        e.Step(t, Noon);
        Assert.True(RimOf(e.Model).StartsWith("0.00max"), "a tap clears them too: " + RimOf(e.Model));
    }

    [Test] public static void The_dot_stays_away_without_sensors()
    {
        Assert.Equal(0, Pushed(40.94, 0).Trail.Length, "all bits set");
        Assert.Equal(0, Pushed(-40.96, 0).Trail.Length, "0");
        Car car = new Car();
        car.Speed(50);
        DriveEngine e = Engine(car, CarScale.Car);
        e.Step(0, Noon);
        Assert.Equal(0, e.Model.Trail.Length, "not sent");
        Assert.Equal(0, e.Model.Rim.Length, "and no numbers");
    }

    [Test] public static void The_trail_fades_and_ends()
    {
        SimulatedCar sim = new SimulatedCar();
        DriveEngine e = Engine(sim, CarScale.Car);
        int most = 0;
        for (int t = 0; t < 40000; t += DriveEngine.SampleMs)
        {
            sim.Now = t;
            if (!e.Step(t, Noon)) continue;
            Assert.True(e.Model.Trail.Length <= 22, "points " + e.Model.Trail.Length);
            int lines = 0;
            uint last = 0;
            foreach (DrawOp o in DriveLayout.Render(e.Model, new UnitFont()))
            {
                if (o.Kind != DrawKind.Line) continue;
                lines++;
                Assert.Equal(2, o.LineW, "thickness");
                uint red = (o.Color >> 16) & 0xFF;
                Assert.True(last == 0 || red <= last, "by day the red grows stronger towards the dot: less light");
                last = red;
            }
            most = Math.Max(most, lines);
        }
        Assert.True(most >= 8 && most <= 10, "lines " + most);
        e.Resume();
        e.Step(41000, Noon);
        Assert.Equal(2, e.Model.Trail.Length, "nothing left of before after coming back");
    }

    [Test] public static void Number_circle_and_labels_are_centred()
    {
        UnitFont meas = new UnitFont();
        foreach (DrawOp o in DriveLayout.Render(Pushed(0, 0), meas))
            if (o.Kind == DrawKind.Text && o.FontPx == 62) Assert.Equal(400, 2 * o.X + o.W, "the number is in the middle, no unit beside it");
    }

    [Test] public static void Only_changed_parts_are_repainted_and_the_only_image_is_the_background()
    {
        UnitFont meas = new UnitFont();
        Canvas canvas = new Canvas();
        Car car = new Car();
        car.Speed(50);
        car.Raw[CarScale.RevsSignal] = 60;
        DriveEngine e = Engine(car, CarScale.Car);
        for (int t = 0; t <= 2000; t += 100) if (e.Step(t, Noon)) canvas.Show(DriveLayout.Render(e.Model, meas), t);
        canvas.Paint(Area.Whole);
        e.Step(2175, Noon);
        Assert.True(canvas.Show(DriveLayout.Render(e.Model, meas), 2200).Empty, "same values: no repaint");
        car.Raw[CarScale.RevsSignal] = 80;
        for (int t = 2300; t <= 2600; t += 100) e.Step(t, Noon);
        Area a = canvas.Show(DriveLayout.Render(e.Model, meas), 2600);
        Assert.True(!a.Empty && a.W * a.H < 8000, "revs alone: " + a);
        int images = 0;
        foreach (DrawOp o in canvas.Ops) if (o.Kind == DrawKind.Image) images++;
        Assert.Equal(1, images, "images");
    }

    [Test] public static void The_worker_reads_only_while_seen_and_drops_values_when_the_car_hangs()
    {
        Car car = new Car();
        car.Speed(50);
        CarWorker w = new CarWorker(car, CarScale.Car, Lang.It, new LogLine(Log));
        int pictures = 0;
        w.Changed += delegate { Interlocked.Increment(ref pictures); };
        try
        {
            Thread.Sleep(300);
            Assert.Equal(0, car.Opens + car.Reads, "not seen yet: nothing is asked");
            w.Seen();
            Thread.Sleep(1000);
            Assert.Equal("50", w.Model.SmallValues[0], "speed");
            Assert.True(pictures >= 4 && pictures <= 8, "pictures " + pictures);
            Assert.False(w.Check(Environment.TickCount, Noon), "all is well");
            w.Pause();
            Thread.Sleep(300);
            int reads = car.Reads;
            Thread.Sleep(400);
            Assert.Equal(reads, car.Reads, "paused: no reads");
            Assert.False(w.Check(Environment.TickCount + 60000, Noon), "paused: silence is normal");
            car.HangMs = 1500;
            w.Seen();
            Thread.Sleep(1700);
            Assert.True(w.Check(Environment.TickCount, Noon), "hangs");
            Assert.Equal("--", w.Model.SmallValues[0], "no old speed on the screen");
            car.HangMs = 0;
        }
        finally { w.Stop(); }
    }

    [Test] public static void Both_languages_and_themes_have_every_screen()
    {
        foreach (Lang l in new Lang[] { Lang.It, Lang.En })
            foreach (bool night in new bool[] { true, false })
                foreach (KeyValuePair<string, DriveModel> s in DriveMockups.Screens(l, night)) Assert.Equal(night, s.Value.Night, s.Key);
    }

    // ---- trip, last trips, 0-100 (docs/65 §2.10) ----

    static bool Km(double km, double expected, double off) { return Math.Abs(km - expected) < off; }

    static TripMeter Meter(DriveMockups.Paper p) { return new TripMeter(p, new LogLine(Log)); }

    /// <summary>Drives at a steady speed; returns the time after it.</summary>
    static long Go(TripMeter m, long from, int seconds, double kmh, double revs, int step)
    {
        long t = from;
        for (; t <= from + seconds * 1000L; t += step) m.Add(t, Noon.AddMilliseconds(t), kmh, revs, kmh > 0 ? 6 : 0.6, 1.2, 0.3);
        return t;
    }

    [Test] public static void A_trip_adds_up_the_same_at_both_reading_speeds()
    {
        foreach (int step in new int[] { DriveEngine.SampleMs, DriveEngine.WatchMs })
        {
            TripMeter m = Meter(null);
            Go(m, 0, 600, 90, 2000, step);
            Assert.True(Km(m.Now.Km, 15, 0.02), "km " + m.Now.Km);
            Assert.True(Math.Abs(m.Now.Average - 6.667) < 0.01, "6 l/h at 90 km/h: " + m.Now.Average);
            Assert.True(Km(m.Now.AverageSpeed, 90, 0.2), "average speed " + m.Now.AverageSpeed);
            Assert.Equal("90 1.2 0.3", m.Now.MaxSpeed + " " + m.Now.MaxBoost.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " " + m.Now.MaxG.ToString("F1", System.Globalization.CultureInfo.InvariantCulture), "highest");
        }
    }

    [Test] public static void A_short_stop_belongs_to_the_trip_a_long_one_ends_it()
    {
        DriveMockups.Paper p = new DriveMockups.Paper();
        TripMeter m = Meter(p);
        long t = Go(m, 0, 120, 60, 1800, 300);
        t = Go(m, t, 300, 0, 0, 300);                                        // engine off for five minutes
        double before = m.Now.Seconds;
        Assert.True(before < 121, "a stop does not count: " + before);
        t = Go(m, t, 120, 60, 1800, 300);
        Assert.True(Km(m.Now.Km, 4, 0.05) && m.Last().Count == 1, "one trip of 4 km: " + m.Now.Km);
        Assert.True(m.Now.Seconds > 239 && m.Now.Seconds < 241, "not when it goes on either, as in the car's trip computer: " + m.Now.Seconds);
        Assert.True(Km(m.Now.AverageSpeed, 60, 0.5), "so the mean speed stays right: " + m.Now.AverageSpeed);
        t = Go(m, t, 660, 0, 0, 2000);
        Assert.True(Km(m.Now.Km, 4, 0.05), "still there to be read after parking");
        t = Go(m, t, 60, 60, 1800, 300);
        Assert.True(m.Now.Km < 1.1 && m.Last().Count == 2 && Km(m.Last()[1].Km, 4, 0.05), "another trip, the first one in the list");
        Assert.Equal(1, p.Files[TripMeter.PastFile].Count, "kept once");
    }

    [Test] public static void Gaps_and_missing_speeds_add_nothing()
    {
        TripMeter m = Meter(null);
        long t = Go(m, 0, 60, 60, 1800, 100);
        double km = m.Now.Km;
        m.Add(t + 8000, Noon, 60, 1800, 6, 1, 0);
        Assert.True(m.Now.Km - km < 0.01, "8 s without a reading");
        for (int i = 0; i < 50; i++) m.Add(t + 8100 + i * 100, Noon, double.NaN, 1800, 6, 1, 0);
        Assert.True(m.Now.Km - km < 0.01, "no speed");
        m = Meter(null);
        for (int i = 0; i < 600; i++) m.Add(i * 100, Noon, 60, 1800, double.NaN, double.NaN, double.NaN);
        Assert.True(double.IsNaN(m.Now.Average) && double.IsNaN(m.Now.MaxBoost), "fuel and turbo that were never read are not 0");
    }

    /// <summary>The app ends and starts again; the unit's clock may have started again too.</summary>
    static TripMeter Again(DriveMockups.Paper p, int minutesLater, bool clockKnown)
    {
        TripMeter m = Meter(p);
        DateTime from = clockKnown ? Noon.AddSeconds(120).AddMinutes(minutesLater) : new DateTime(2014, 1, 1, 0, 2, 0);
        for (int t = 0; t <= 60000; t += 300) m.Add(t, from.AddMilliseconds(t), 60, 1800, 6, 1, 0.1);
        return m;
    }

    [Test] public static void After_a_restart_the_trip_goes_on_only_if_it_was_a_moment_ago()
    {
        foreach (int minutes in new int[] { 3, 45, -1 })
        {
            DriveMockups.Paper p = new DriveMockups.Paper();
            TripMeter m = Meter(p);
            long t = Go(m, 0, 120, 60, 1800, 300);
            m.Flush(t);
            Assert.True(Km(Meter(p).Now.Km, 2, 0.02), "the last trip can be read before driving off");
            m = Again(p, minutes, minutes > 0);
            Assert.True(Km(m.Now.Km, minutes == 3 ? 3 : 1, 0.03), minutes + " min later: " + m.Now.Km);
            Assert.Equal(minutes == 3 ? 1 : 2, m.Last().Count, minutes + " min later, trips");
        }
    }

    [Test] public static void A_file_cut_off_by_a_power_loss_costs_one_trip_at_most()
    {
        DriveMockups.Paper p = new DriveMockups.Paper();
        string good = "T2;2026-12-24 08:12:00;2026-12-24 08:39:00;14.210;1620;0.8810;92.4;1.31;0.41;end";
        for (int cut = 0; cut <= good.Length; cut++) Assert.Equal(cut == good.Length, Trip.Of(good.Substring(0, cut)) != null, "cut at " + cut);
        Assert.Equal(good, Trip.Of(good).Line(), "written as it was read");
        foreach (string bad in new string[] { "", good.Replace("14.210", "x"), good.Replace("08:12", "99:12"), good.Substring(0, 40) }) p.Append(TripMeter.PastFile, bad);
        p.Append(TripMeter.PastFile, good);
        p.Save(TripMeter.NowFile, good.Substring(0, 30));
        TripMeter m = Meter(p);
        Assert.Equal(1, m.Last().Count, "the whole line counts");
        Assert.True(m.Now == null, "no half trip");
        // The power went after the trip was put into the list and before its own file was emptied.
        p.Save(TripMeter.NowFile, good);
        m = Meter(p);
        Assert.Equal(1, m.Last().Count, "not twice");
        Again(p, 500, true);
        Assert.Equal(5, p.Files[TripMeter.PastFile].Count, "nor written twice");
    }

    [Test] public static void Trips_from_before_the_speed_was_corrected_are_put_right_once_and_old_records_do_not_count()
    {
        Trip old = Trip.Of("T1;2026-12-27 23:47:00;2026-12-28 00:10:00;16.627;1380;1.0180;100.0;1.31;0.41;end");
        Assert.Equal("T2;2026-12-27 23:47:00;2026-12-28 00:10:00;16.901;1380;1.0180;101.7;1.31;0.41;end", old.Line(), "km and km/h, not litres, turbo and G");
        Assert.Equal(old.Line(), Trip.Of(old.Line()).Line(), "and not again");
        Assert.True(Trip.Of("T3" + old.Line().Substring(2)) == null, "of a later version: unknown");
        // The running trip goes on with what it had, and the one in both files is still one.
        DriveMockups.Paper p = new DriveMockups.Paper();
        string line = "T1;2026-12-26 11:30:00;2026-12-26 11:59:00;10.000;1740;0.6000;90.0;1.10;0.30;end";
        p.Save(TripMeter.NowFile, line);
        p.Append(TripMeter.PastFile, line);
        Assert.Equal(1, Meter(p).Last().Count, "the same trip");
        TripMeter m = Again(p, 0, true);
        m.Flush(61000);
        Assert.True(Km(m.Now.Km, 11.165, 0.02) && p.Files[TripMeter.NowFile][0].StartsWith("T2;"), "10.165 km and one more: " + m.Now.Km);
        p.Save(SprintTimer.File, "S1;11.32;4.05;end");
        p.Save(PullTimer.File, "P1;6.24;-;end");
        Assert.True(double.IsNaN(new SprintTimer(p, new LogLine(Log)).Best) && double.IsNaN(new PullTimer(p, new LogLine(Log)).Best[0]), "they ran to another speed");
    }

    [Test] public static void Files_are_written_once_a_minute_and_when_the_engine_stops()
    {
        DriveMockups.Paper p = new DriveMockups.Paper();
        TripMeter m = Meter(p);
        long t = Go(m, 0, 590, 60, 1800, 300);
        Assert.True(p.Saves >= 9 && p.Saves <= 10, "ten minutes: " + p.Saves);
        int before = p.Saves;
        Go(m, t, 3600, 0, 0, 2000);
        Assert.Equal(before + 1, p.Saves, "an hour of standing: once");
    }

    [Test] public static void Moving_the_car_is_no_trip_and_the_list_ends_at_five()
    {
        DriveMockups.Paper p = new DriveMockups.Paper();
        TripMeter m = Meter(p);
        long t = 0;
        for (int i = 0; i < 9; i++) { t = Go(m, t, i == 4 ? 10 : 60, 60, 1800, 300); m.StartAgain(); }
        Assert.Equal(8, p.Files[TripMeter.PastFile].Count, "all but the one of 170 m");
        Assert.Equal(TripMeter.Listed, m.Last().Count, "shown");
    }

    /// <summary>A launch with a steady push; the signal says 0 below 2.75 km/h and comes in steps, as on this car.</summary>
    static SprintTimer Launch(double kmhPerSecond, double to, int step, int phase, DriveMockups.Paper p)
    {
        SprintTimer s = new SprintTimer(p, new LogLine(Log));
        Launch(s, 0, kmhPerSecond, to, step, phase);
        return s;
    }

    static void Launch(SprintTimer s, long at, double kmhPerSecond, double to, int step, int phase)
    {
        for (int t = 0; t < 2000 + to / kmhPerSecond * 1000 + 500; t += step)
        {
            double v = Math.Min(to, Math.Max(0, (t + phase - 2000) / 1000.0 * kmhPerSecond));
            s.Add(at + t + phase, v < 2.75 ? 0 : Math.Floor(v / CarScale.SpeedFactor) * CarScale.SpeedFactor);
        }
    }

    [Test] public static void The_timer_finds_the_real_start_to_a_tenth()
    {
        foreach (double push in new double[] { 6, 9, 14 })
            for (int phase = 0; phase < 75; phase += 15)
            {
                SprintTimer s = Launch(push, 105, 75, phase, null);
                Assert.True(Math.Abs(s.Last - 100 / push) < 0.1, push + " km/h a second: " + s.Last + " for " + 100 / push);
                Assert.True(Math.Abs(s.LastHalf - 50 / push) < 0.1, "half: " + s.LastHalf);
            }
    }

    [Test] public static void Only_a_whole_run_from_a_standstill_counts()
    {
        SprintTimer s = Launch(9, 80, 75, 0, null);
        Assert.True(double.IsNaN(s.Last) && double.IsNaN(s.Best) && !double.IsNaN(s.BestHalf), "80 is not 100");
        long t = 20000;
        for (int i = 0; i < 200; i++, t += 75) s.Add(t, 80 + i * 0.2);                  // on from 80 after a while: no run
        s = new SprintTimer(null, new LogLine(Log));
        for (t = 0; t < 20000; t += 75) s.Add(t, 30 + t / 200.0);                          // opened while rolling
        Assert.True(double.IsNaN(s.Best) && s.State == SprintState.Moving, "from 30 km/h");
        s = new SprintTimer(null, new LogLine(Log));
        for (t = 0; t < 30000; t += 75) s.Add(t, t < 1000 ? 0 : t < 6000 ? (t - 1000) / 100.0 : t < 9000 ? 50 - (t - 6000) / 300.0 : 40 + (t - 9000) / 200.0);
        Assert.True(double.IsNaN(s.Best), "braked on the way");
        s = new SprintTimer(null, new LogLine(Log));
        for (t = 0; t < 14000; t += 75) if (t < 5000 || t > 5700) s.Add(t, t < 1000 ? 0 : (t - 1000) / 110.0);
        Assert.True(double.IsNaN(s.Best), "a hole in the readings");
        s = Launch(2, 105, 75, 0, null);
        Assert.True(double.IsNaN(s.Best), "50 s is driving, not a sprint");
    }

    [Test] public static void The_best_times_stay_over_a_restart_until_they_are_cleared()
    {
        DriveMockups.Paper p = new DriveMockups.Paper();
        SprintTimer s = Launch(9, 105, 75, 0, p);
        Launch(s, 60000, 7, 105, 75, 0);
        Assert.True(Math.Abs(s.Last - 14.3) < 0.1 && Math.Abs(s.Best - 11.1) < 0.1, "slower: " + s.Last + ", best " + s.Best);
        s = new SprintTimer(p, new LogLine(Log));
        Assert.True(Math.Abs(s.Best - 11.1) < 0.1 && Math.Abs(s.BestHalf - 5.55) < 0.1, "after a restart " + s.Best);
        s.Forget();
        Assert.True(double.IsNaN(new SprintTimer(p, new LogLine(Log)).Best), "cleared for good");
        p.Save(SprintTimer.File, "S2;1");
        Assert.True(double.IsNaN(new SprintTimer(p, new LogLine(Log)).Best), "cut off");
    }

    /// <summary>Speeds from a list of second, km/h, joined by lines.</summary>
    static void Roll(PullTimer p, long at, double[] way, int step)
    {
        for (int t = 0; t <= way[way.Length - 2] * 1000; t += step)
        {
            int k = 2;
            while (k < way.Length - 2 && way[k] * 1000 < t) k += 2;
            double v = way[k - 1] + (way[k + 1] - way[k - 1]) * (t / 1000.0 - way[k - 2]) / (way[k] - way[k - 2]);
            p.Add(at + t, Math.Floor(v / CarScale.SpeedFactor) * CarScale.SpeedFactor);
        }
    }

    static string Times(PullTimer p)
    {
        string s = "";
        foreach (double d in new double[] { p.Last[0], p.Best[0], p.Last[1], p.Best[1] }) s += (s.Length > 0 ? " " : "") + (double.IsNaN(d) ? "-" : d.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
        return s;
    }

    [Test] public static void Rolling_pulls_are_timed_by_themselves_and_overlap()
    {
        foreach (int step in new int[] { 60, 75, 130 })
        {
            PullTimer p = new PullTimer(null, new LogLine(Log));
            Roll(p, 0, new double[] { 0, 50, 2, 50, 12, 130 }, step);                         // 8 km/h a second
            Assert.Equal("5.0 5.0 5.0 5.0", Times(p), "every " + step + " ms");
            Assert.Equal(1, p.Shown, "the one that ended last");
        }
        PullTimer q = new PullTimer(null, new LogLine(Log));
        Roll(q, 0, new double[] { 0, 50, 4, 90 }, 75);
        Assert.True(q.Running && q.Shown == 0 && Math.Abs(q.Elapsed(4000) - 3) < 0.1, "both go on, the first one is shown: " + q.Elapsed(4000));
        Roll(q, 4075, new double[] { 0, 90, 1, 101 }, 75);
        Assert.True(q.Shown == 1 && Math.Abs(q.Elapsed(5075) - 2.1) < 0.2, "then the other: " + q.Elapsed(5075));
        Roll(q, 5150, new double[] { 0, 101, 2, 92 }, 75);
        Assert.True(!q.Running && q.Shown == 0 && q.Last[0] > 3.8 && double.IsNaN(q.Last[1]), "off the pedal before 120: the finished one is shown again");
    }

    [Test] public static void Only_an_uninterrupted_pull_counts()
    {
        PullTimer p = new PullTimer(null, new LogLine(Log));
        Roll(p, 0, new double[] { 0, 50, 3, 80, 4, 74, 8, 110 }, 75);
        Assert.Equal("- - - -", Times(p), "lifted in between: 60 was not passed again, 80 only on the second time");
        p = new PullTimer(null, new LogLine(Log));
        Roll(p, 0, new double[] { 0, 70, 6, 130 }, 75);
        Assert.Equal("- - 4.0 4.0", Times(p), "from 70: only the second one");
        p = new PullTimer(null, new LogLine(Log));
        Roll(p, 0, new double[] { 0, 50, 50, 130 }, 75);
        Assert.Equal("25.0 25.0 25.0 25.0", Times(p), "slow, but whole");
        p = new PullTimer(null, new LogLine(Log));
        Roll(p, 0, new double[] { 0, 50, 70, 130 }, 75);
        Assert.Equal("- - - -", Times(p), "35 s is driving");
        p = new PullTimer(null, new LogLine(Log));
        Roll(p, 0, new double[] { 0, 50, 3, 80 }, 75);
        Roll(p, 3900, new double[] { 0, 88, 5, 130 }, 75);
        Assert.Equal("- - - -", Times(p), "a hole in the readings");
        p = new PullTimer(null, new LogLine(Log));
        Roll(p, 0, new double[] { 0, 50, 3, 80, 3.4, 77.5, 7, 121 }, 75);
        Assert.True(p.Last[0] > 4 && p.Last[1] > 3, "a change of gear costs less than 4 km/h: " + Times(p));
    }

    [Test] public static void The_best_pulls_stay_over_a_restart()
    {
        DriveMockups.Paper f = new DriveMockups.Paper();
        PullTimer p = new PullTimer(f, new LogLine(Log));
        Roll(p, 0, new double[] { 0, 50, 10, 130 }, 75);
        Roll(p, 20000, new double[] { 0, 50, 16, 130 }, 75);
        Assert.Equal("8.0 5.0 8.0 5.0", Times(p), "slower the second time");
        p = new PullTimer(f, new LogLine(Log));
        Assert.Equal("- 5.0 - 5.0", Times(p), "after a restart");
        p.Forget();
        Assert.Equal("- - - -", Times(new PullTimer(f, new LogLine(Log))), "cleared for good");
        f.Save(PullTimer.File, "P2;5.");
        Assert.Equal("- - - -", Times(new PullTimer(f, new LogLine(Log))), "cut off");
    }

    [Test] public static void Pages_turn_both_ways_at_once_and_holding_clears_only_the_page_it_is_on()
    {
        SimulatedCar car = new SimulatedCar();
        DriveMockups.Paper p = new DriveMockups.Paper();
        DriveEngine e = new DriveEngine(car, CarScale.Car, Lang.It, new LogLine(Log), p);
        int t = 0;
        for (; t < 40000; t += DriveEngine.SampleMs) { car.Now = t; e.Step(t, Noon); }
        string seen = "";
        for (int i = 0; i < DriveModel.Pages; i++) { e.Turn(false); Assert.True(e.Step(t += 20, Noon), "at once"); seen += e.Model.Page + " "; }
        e.Turn(true);
        e.Turn(true);
        e.Step(t += 20, Noon);
        Assert.Equal("Engine Trip Drives Sprint Pull Health Live Pull", seen + e.Model.Page, "round and back");
        Assert.True(e.Model.Label == "60-100 km/h" && e.Model.Peak.StartsWith("record "), "the pull ran on its own: " + e.Model.Label + " " + e.Model.Value + " " + e.Model.Peak);
        e.StartAgain();
        e.Step(t += 20, Noon);
        Assert.Equal("-- -- -- --", string.Join(" ", e.Model.SmallValues), "its records cleared");
        e.Turn(true);
        e.Step(t += 20, Noon);
        Assert.True(e.Model.Value != "--" && e.Model.Peak.StartsWith("record "), "it ran on its own: " + e.Model.Value + " " + e.Model.Peak);
        e.StartAgain();
        e.Step(t += 20, Noon);
        Assert.Equal("", e.Model.Peak, "record cleared");
        for (int i = 0; i < 3; i++) e.Turn(false);
        e.Step(t += 20, Noon);
        Assert.True(e.Model.Peak != "max 0.0", "the live page's maximum is still there: " + e.Model.Peak);
        e.Turn(false);
        e.Step(t += 20, Noon);
        Assert.True(e.Model.Peak != "max 0" && e.Model.SmallValues[2] != "0", "the engine's too: " + e.Model.Peak + " " + e.Model.SmallValues[2]);
        e.StartAgain();
        e.Step(t += 20, Noon);
        Assert.Equal("max 0 0", e.Model.Peak + " " + e.Model.SmallValues[2], "both start again");
        e.Turn(false);
        e.Step(t += 20, Noon);
        Assert.True(e.Model.Value != "0.0" && e.Model.Value != "--", "and the trip: " + e.Model.Value);
        e.StartAgain();
        e.Step(t += 20, Noon);
        Assert.Equal("0.0", e.Model.Value, "a new trip");
    }

    [Test] public static void Everything_on_every_page_fits_and_is_centred()
    {
        UnitFont meas = new UnitFont();
        foreach (Lang lang in new Lang[] { Lang.It, Lang.En })
            foreach (DrivePage page in new DrivePage[] { DrivePage.Engine, DrivePage.Trip, DrivePage.Drives, DrivePage.Sprint, DrivePage.Pull })
                foreach (int ms in new int[] { 0, 5000, 16000, 760000 })
                {
                    DriveModel m = DriveMockups.PageAfter(ms, page, lang, Noon, ms > 9999);
                    if (page == DrivePage.Trip && ms > 100000) { m.Value = "1234.5"; m.Under = "12 h 05 min"; m.Under2 = Words(lang) + " 130 km/h"; m.SmallValues = new string[] { "12.3", "1.4", "0.85", "201" }; }
                    if (page == DrivePage.Engine && ms > 100000) { m.Value = "188"; m.Peak = "max 188"; m.SmallValues = new string[] { "355", "108", "355" }; m.Under = lang == Lang.It ? "Motore freddo" : "Cold engine"; }
                    foreach (DrawOp o in DriveLayout.Render(m, meas))
                    {
                        Assert.True(o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240, page + " " + o.Text + " at " + o.X + "," + o.Y);
                        if (o.Kind == DrawKind.Text) Assert.True(meas.Width(o.Text, o.FontPx) <= o.W, page + " too wide: " + o.Text);
                        if (o.Kind == DrawKind.Text && o.FontPx == 62) Assert.True(Math.Abs(2 * o.X + o.W - 400) <= 1, "centred: " + o.Text);
                    }
                }
    }

    // ---- engine (docs/65 §2.11) ----

    /// <summary>The engine page after 3 s of the same signals. torque, water: raw; below 0: not sent.</summary>
    static DriveModel Turning(double revs, int torque, int water)
    {
        Car car = new Car();
        car.Speed(50);
        car.Raw[CarScale.RevsSignal] = (ulong)(revs / CarScale.RevsFactor);
        if (torque >= 0) car.Raw[CarScale.TorqueSignal] = (ulong)torque;
        if (water >= 0) car.Raw[CarScale.WaterSignal] = (ulong)water;
        DriveEngine e = Engine(car, CarScale.Car);
        while (e.Page != DrivePage.Engine) e.Turn(false);
        for (int t = 0; t <= 3000; t += DriveEngine.SampleMs) e.Step(t, Noon);
        return e.Model;
    }

    [Test] public static void Power_is_what_the_engine_gives_beyond_its_own_friction()
    {
        // revs, torque raw, water raw -> CV, Nm, °C
        double[][] cases = { new double[] { 896, 47, 68, 0, 0, 28 }, new double[] { 896, 30, 111, 0, 0, 71 }, new double[] { 2016, 0, 111, 0, 0, 71 }, new double[] { 0, 0, 111, 0, 0, 71 },
            new double[] { 2016, 130, 130, 46, 160, 90 }, new double[] { 3744, 180, 130, 128, 240, 90 }, new double[] { 2016, 147, 60, 46, 160, 20 } };
        foreach (double[] c in cases)
        {
            DriveModel m = Turning(c[0], (int)c[1], (int)c[2]);
            Assert.Equal(c[3] + "|" + c[4] + "|" + c[5] + "|" + c[4], m.Value + "|" + string.Join("|", m.SmallValues), "raw " + c[1] + " at " + c[0]);
            Assert.Equal("max " + c[3], m.Peak, "highest");
        }
        Assert.Equal(DriveEngine.Blocks, Turning(3744, 180, 130).Lit, "a full bar at 120 CV and beyond");
    }

    [Test] public static void Without_torque_or_water_there_are_dashes_and_no_cold_mark()
    {
        DriveModel m = Turning(2016, -1, 60);
        Assert.Equal("--|--|20|--|Motore freddo", m.Value + "|" + string.Join("|", m.SmallValues) + "|" + m.Under, "no torque");
        Assert.Equal("--", Turning(2016, 255, 60).Value, "all bits set");
        foreach (int water in new int[] { -1, 0, 255 })
        {
            m = Turning(2016, 130, water);
            Assert.Equal("46|160|--|160|", m.Value + "|" + string.Join("|", m.SmallValues) + "|" + m.Under, "water " + water);
            Assert.False(m.Cold, "unknown is not cold");
        }
    }

    [Test] public static void The_cold_mark_goes_once_the_engine_is_warm_and_does_not_flicker()
    {
        Car car = new Car();
        car.Speed(0);
        DriveEngine e = Engine(car, CarScale.Car);
        e.Turn(false);
        int t = 0;
        string seen = "";
        foreach (int c in new int[] { 20, 79, 80, 79, 76, 75, 74, 79, 80 })
        {
            car.Raw[CarScale.WaterSignal] = (ulong)(c + 40);
            for (int i = 0; i < 8; i++) e.Step(t += DriveEngine.SampleMs, Noon);
            seen += e.Model.Cold && e.Model.Under.Length > 0 ? "c" : e.Model.Under.Length == 0 ? "-" : "?";
        }
        Assert.Equal("cc----cc-", seen, "20 79 80 79 76 75 74 79 80 °C");
    }

    static string Words(Lang l) { return l == Lang.It ? "media" : "average"; }

    [Test] public static void The_worker_goes_on_with_the_trip_behind_another_app()
    {
        Car car = new Car();
        car.Speed(72);
        car.Raw[CarScale.RevsSignal] = 60;
        DriveMockups.Paper p = new DriveMockups.Paper();
        CarWorker w = new CarWorker(car, CarScale.Car, Lang.It, new LogLine(Log), p);
        int pictures = 0;
        w.Changed += delegate { Interlocked.Increment(ref pictures); };
        try
        {
            w.KeepWatching(int.MaxValue);
            Thread.Sleep(300);
            Assert.Equal(0, car.Opens, "a unit that has just started is left alone");
        }
        finally { w.Stop(); }
        w = new CarWorker(car, CarScale.Car, Lang.It, new LogLine(Log), p);
        w.Changed += delegate { Interlocked.Increment(ref pictures); };
        try
        {
            w.KeepWatching(0);
            Thread.Sleep(3200);
            Assert.True(car.Opens == 1 && car.Reads >= 64 && car.Reads <= 96, "about three times a second: " + car.Reads);
            Assert.Equal(0, pictures, "no picture for nobody");
        }
        finally { w.Stop(); }
        Trip t = Trip.Of(p.Files[TripMeter.NowFile][0]);
        Assert.True(t.Km > 0.045 && t.Km < 0.07, "3 s at 72 km/h, saved at the end: " + t.Km);
    }

    // ---- the wear log (docs/65 §2.14) ----

    /// <summary>A car for the wear log alone: raw steps by signal number; the coolant and the force are given to it directly.</summary>
    sealed class Worn
    {
        public readonly DriveMockups.Paper Paper = new DriveMockups.Paper();
        public readonly Dictionary<int, double> Raw = new Dictionary<int, double>();
        public WearLog Log;
        public long T;
        public double Water = 20, Force = 0.01;
        public int Reads;
        public Worn() { Raw[100] = 88; for (int i = 346; i < 350; i++) Raw[i] = 1000; Start(); }
        public void Start() { Log = new WearLog(Paper, new LogLine(DriveTests.Log)); }
        double Get(int signal, double factor, double max) { Reads++; double v; return Raw.TryGetValue(signal, out v) && v * factor < max ? v * factor : double.NaN; }
        /// <summary>warmer: °C a second.</summary>
        public void Go(int s, double kmh, double revs, double warmer, int step)
        {
            for (long to = T + s * 1000L; T < to; T += step) { Log.Add(T, Noon.AddMilliseconds(T), kmh, revs, revs > 0 ? 3.6 : 0, Water, Force, new CarHealth.Reader(Get)); Water += warmer * step / 1000; }
        }
        public string[] Lines { get { return Paper.Files.ContainsKey(WearLog.File) ? Paper.Files[WearLog.File].ToArray() : new string[0]; } }
        public string[] Now { get { return Paper.Files[WearLog.NowFile][0].Split(';'); } }
    }

    [Test] public static void Wear_notes_one_line_a_drive()
    {
        foreach (int step in new int[] { DriveEngine.SampleMs, DriveEngine.WatchMs })
        {
            Worn c = new Worn();
            c.Raw[347] = 1004;                                                      // the rear left tyre is smaller by 4 thousandths
            c.Go(100, 20, 1500, 0.2, step);                                         // 20 to 40 °C
            c.Go(300, 72, 1800, 0.1, step);                                         // to 70
            c.Go(100, 72, 1800, 0.15, step);                                        // to 85
            c.Go(200, 72, 1800, 0, step);
            Assert.Equal(0, c.Paper.Saves, "nothing is written while driving");
            c.Go(5, 0, 0, 0, step);
            string[] w = c.Now;
            Assert.True(w.Length == 19 && w[0] == "W1" && w[18] == "end", string.Join(";", w));
            Assert.Equal("700 12.6", w[3] + " " + w[4], "s and km");
            Assert.True(int.Parse(w[5]) > 1900 && int.Parse(w[5]) < 2100, "wheels three times a second, above 30 km/h: " + w[5]);
            Assert.Equal("-1.00 3.00 -1.00 -1.00 88.00", string.Join(" ", w, 6, 5), "wheels, battery");
            Assert.Equal("- - - 20", string.Join(" ", w, 11, 4), "no rest yet, first coolant");
            Assert.True(Math.Abs(int.Parse(w[15]) - 300) <= 2 && w[16].StartsWith("0.30"), "40 to 70 °C: 300 s at 3.6 l/h: " + w[15] + " " + w[16]);
            Assert.True(w[17].StartsWith("84."), "on the open road: " + w[17]);
        }
    }

    [Test] public static void Wear_reads_the_battery_at_rest_and_ends_with_the_next_drive()
    {
        Worn c = new Worn();
        c.Go(300, 60, 1800, 0, 300);
        c.Go(120, 0, 0, 0, 300);                                                    // Start&Stop, the shop: the same drive
        c.Go(300, 60, 1800, 0, 300);
        c.Raw[100] = 76;
        c.Go(660, 0, 0, 0, 2000);
        int reads = c.Reads;
        c.Raw[100] = 75;
        c.Go(3000, 0, 0, 0, 10000);
        c.Raw[100] = 74;
        c.Go(3 * 3600, 0, 0, 0, 10000);
        Assert.Equal("76 75 74", string.Join(" ", c.Now, 11, 3), "10, 60 and 170 min");
        Assert.Equal(2, c.Reads - reads, "the parked car is asked twice in hours");
        Assert.True(c.Lines.Length == 0 && c.Paper.Saves <= 5, "still the last drive; written: " + c.Paper.Saves);
        c.Go(60, 60, 1800, 0, 300);
        Assert.True(c.Lines.Length == 1 && c.Lines[0].EndsWith(";end") && c.Lines[0].Split(';')[4] == "10.0" && c.Paper.Files[WearLog.NowFile][0] == "", "one drive of 10 km");
        c.Go(5, 0, 0, 0, 300);
        c.Start();
        Assert.True(c.Lines.Length == 2 && c.Paper.Files[WearLog.NowFile][0] == "", "the app starts again: the last one goes to the others");
        c.Start();
        Assert.Equal(2, c.Lines.Length, "once");
        c.Paper.Files[WearLog.NowFile][0] = "W1;2026-12-28 10:";
        c.Start();
        Assert.Equal(2, c.Lines.Length, "a line that was cut off is none");
    }

    [Test] public static void Wear_would_rather_say_nothing_than_something_wrong()
    {
        Worn c = new Worn();
        c.Force = 0.05;
        c.Water = 55;
        c.Go(400, 60, 1800, 0.1, 300);
        c.Go(5, 0, 0, 0, 300);
        Assert.Equal("0 - - - -", string.Join(" ", c.Now, 5, 5), "only bends");
        Assert.Equal("55 - - -", string.Join(" ", c.Now, 14, 4), "it was warm at the start");
        foreach (double silent in new double[] { 0, 9000 })                         // not sent, and all bits set
        {
            c = new Worn();
            c.Raw[348] = silent;
            c.Go(200, 60, 1800, 0.12, 300);
            c.T += 8000;                                                            // a hole while it warms up
            c.Go(300, 60, 1800, 0.12, 300);
            c.Go(5, 0, 0, 0, 300);
            Assert.Equal("0 - - - -", string.Join(" ", c.Now, 5, 5), "one wheel does not answer");
            Assert.Equal("20 - -", string.Join(" ", c.Now, 14, 3), "no warming up with a hole in it");
        }
        c = new Worn();
        c.Go(10, 30, 1500, 0, 300);
        c.Go(5, 0, 0, 0, 300);
        c.Go(700, 0, 0, 0, 2000);
        c.Go(10, 30, 1500, 0, 300);
        Assert.True(c.Lines.Length == 0 && !c.Paper.Files.ContainsKey(WearLog.NowFile) || c.Paper.Files[WearLog.NowFile][0] == "", "moving the car is no drive");
        new WearLog(null, new LogLine(Log)).Add(0, Noon, 60, 1800, 3, 80, 0, null);
    }

    // ---- the health page (docs/65 D8): built, switched off until its pictures are there ----

    /// <summary>A car with the key on and everything in order, all signals proved in docs/66.</summary>
    static Car Healthy(double revs)
    {
        Car car = new Car();
        car.Speed(0);
        car.Raw[CarScale.RevsSignal] = (ulong)(revs / CarScale.RevsFactor);
        car.Raw[CarScale.WaterSignal] = 130;
        car.Raw[CarHealth.KeySts] = CarHealth.KeyOn;
        car.Raw[CarHealth.BatteryVoltageLevel] = 87;
        car.Raw[CarHealth.DaysToService] = 200;
        car.Raw[CarHealth.DistanceToService] = 9000;
        for (int i = 0; i < 5; i++) car.Raw[CarHealth.DriverDoorSts + i] = 0;
        car.Raw[CarHealth.BatteryLampSts] = car.Raw[CarHealth.OilPressureSts] = revs > 0 ? 0u : 1u;
        car.Raw[CarHealth.GlowPlugFailSts] = 0;
        return car;
    }

    delegate void Check(DriveEngine e, Car car);

    static void OnHealth(Car car, ITextStore store, Check check)
    {
        DriveEngine e = new DriveEngine(car, CarScale.Car, Lang.It, new LogLine(Log), store);
        while (e.Page != DrivePage.Health) e.Turn(false);
        check(e, car);
    }

    static string Says(DriveEngine e, int from, int seconds)
    {
        for (int t = from; t <= from + seconds * 1000; t += DriveEngine.SampleMs) e.Step(t, Noon);
        return string.Join("|", e.Model.SmallValues);
    }

    [Test] public static void Health_is_the_last_of_seven_pages()
    {
        DriveEngine e = Engine(Healthy(0), CarScale.Car);
        e.Turn(true);
        Assert.Equal(DrivePage.Health, e.Page, "one back from the first");
        e.Turn(false);
        Assert.Equal(DrivePage.Live, e.Page, "and round");
        Assert.Equal(7, DriveLayout.Render(DriveEngine.Empty(Noon, Lang.It), new UnitFont()).FindAll(delegate(DrawOp op) { return op.Kind == DrawKind.Rect && op.Y == 18; }).Count, "a mark for each");
    }

    [Test] public static void Health_says_OK_only_for_what_it_knows()
    {
        OnHealth(Healthy(0), null, delegate(DriveEngine e, Car car)
        {
            Assert.Equal("200 giorni|13.9 V|chiuse|nessuna spia|90 °C|--", Says(e, 0, 10), "key on, engine off: the lamps are lit then and say nothing");
            Assert.True(!e.Model.Bonnet && Array.IndexOf(e.Model.Care, true) < 0, "nothing needs care");
            car.Raw[CarHealth.KeySts] = 1;
            Assert.Equal("--|--|--|--|90 °C|--", Says(e, 20000, 2), "key out");
            car.Raw[CarHealth.DriverDoorSts] = 1;
            Assert.Equal("--|--|ant. sin.|--|90 °C|--", Says(e, 23000, 2), "but an open door is one");
        });
        OnHealth(new Car(), null, delegate(DriveEngine e, Car car) { Assert.Equal("--|--|--|--|--|--", Says(e, 0, 10), "a car that sends nothing"); });
        Car silent = Healthy(800);
        silent.Raw[CarHealth.DaysToService] = silent.Raw[CarHealth.DistanceToService] = silent.Raw[CarHealth.BatteryVoltageLevel] = 0;
        OnHealth(silent, null, delegate(DriveEngine e, Car car) { Assert.Equal("--|--|chiuse|nessuna spia|90 °C|OK", Says(e, 0, 10), "0 days, 0 km and 0 V are signals that are not sent"); });
    }

    [Test] public static void The_lamps_count_when_the_engine_has_run_for_five_seconds()
    {
        Car lit = Healthy(800);
        lit.Raw[CarHealth.BatteryLampSts] = lit.Raw[CarHealth.OilPressureSts] = 1;
        OnHealth(lit, null, delegate(DriveEngine e, Car car)
        {
            Assert.Equal("200 giorni|13.9 V|chiuse|nessuna spia|90 °C|--", Says(e, 0, 4), "just started");
            Assert.Equal("200 giorni|non carica|chiuse|nessuna spia|90 °C|spia accesa", Says(e, 4100, 3), "still lit");
            Assert.True(e.Model.Bonnet && e.Model.Care[1] && e.Model.Care[5], "the bonnet is lit");
            car.Raw[CarHealth.BatteryLampSts] = car.Raw[CarHealth.OilPressureSts] = 0;
            Assert.Equal("200 giorni|13.9 V|chiuse|nessuna spia|90 °C|OK", Says(e, 7200, 2), "out");
            car.Raw[CarScale.RevsSignal] = 0;
            car.Raw[CarHealth.OilPressureSts] = 1;
            Assert.Equal("--", Says(e, 9300, 2).Split('|')[5], "engine off again");
        });
    }

    [Test] public static void The_service_is_near_by_days_or_by_km()
    {
        foreach (string s in new string[] { "31 2001 31 giorni -", "30 9000 30 giorni x", "1 9000 1 giorno x", "0 9000 0 giorni x", "200 2000 2000 km x", "12 900 12 giorni x", "0 1500 0 giorni x", "65535 9000 9000 km -" })
        {
            string[] w = s.Split(' ');
            Car c = Healthy(0);
            c.Raw[CarHealth.DaysToService] = ulong.Parse(w[0]);
            c.Raw[CarHealth.DistanceToService] = ulong.Parse(w[1]);
            OnHealth(c, null, delegate(DriveEngine e, Car car)
            {
                string first = Says(e, 0, 2).Split('|')[0];
                Assert.Equal(w[2] + " " + w[3], first, s);
                Assert.True(e.Model.Care[0] == (w[4] == "x") && !e.Model.Bonnet, s + ": care, but no lit bonnet");
            });
        }
    }

    [Test] public static void A_glow_plug_fault_is_remembered_until_the_page_is_held()
    {
        DriveMockups.Paper p = new DriveMockups.Paper();
        OnHealth(Healthy(0), p, delegate(DriveEngine e, Car car)
        {
            // Parked for long, another app in front: the car is asked every ten seconds. The fault is sent for some seconds only.
            int t = 0;
            while (t < DriveEngine.SleepAfterMs + 20000) t += e.Watch(t, Noon);
            car.Raw[CarHealth.GlowPlugFailSts] = 1;
            t += e.Watch(t, Noon);
            car.Raw[CarHealth.GlowPlugFailSts] = 0;
            e.Resume();
            Assert.Equal("controllare", Says(e, t, 2).Split('|')[3], "seen from behind another app");
            Assert.True(e.Model.Care[3] && e.Model.Bonnet, "lit");
        });
        int saves = p.Saves;
        OnHealth(Healthy(0), p, delegate(DriveEngine e, Car car)
        {
            Assert.Equal("controllare", Says(e, 0, 60).Split('|')[3], "after a restart");
            Assert.Equal(saves, p.Saves, "written once");
            e.StartAgain();
            Assert.Equal("nessuna spia", Says(e, 60100, 2).Split('|')[3], "held");
        });
        OnHealth(Healthy(0), p, delegate(DriveEngine e, Car car)
        {
            Assert.Equal("nessuna spia", Says(e, 0, 2).Split('|')[3], "still forgotten after a restart");
            car.Raw[CarHealth.GlowPlugFailSts] = 1;
            Assert.Equal("controllare", Says(e, 2100, 2).Split('|')[3], "the car says it again");
        });
        foreach (string cut in new string[] { "", "H1;glow", "H1;glow;en" })
        {
            p.Files[CarHealth.File] = new List<string>(new string[] { cut });
            Assert.True(!new CarHealth(p, new LogLine(Log)).Glow, "a line that was cut off: " + cut);
        }
    }

    [Test] public static void Every_mix_of_open_doors_has_its_pictures()
    {
        string[] sides = { "ant. sin.", "ant. des.", "post. sin.", "post. des." };
        UnitFont meas = new UnitFont();
        for (int open = 0; open < 32; open++)
        {
            Car c = Healthy(0);
            for (int i = 0; i < 5; i++) c.Raw[CarHealth.DriverDoorSts + i] = (ulong)(open >> i & 1);
            c.Raw[CarHealth.GlowPlugFailSts] = 1;
            OnHealth(c, null, delegate(DriveEngine e, Car car)
            {
                string says = Says(e, 0, 2).Split('|')[2];
                int doors = open & 15, n = (doors & 1) + (doors >> 1 & 1) + (doors >> 2 & 1) + (doors >> 3 & 1);
                Assert.Equal(open == 0 ? "chiuse" : n == 0 ? "aperto" : n > 1 ? n + " aperte" : sides[doors == 1 ? 0 : doors == 2 ? 1 : doors == 4 ? 2 : 3], says, "open " + open);
                int patches = 0;
                foreach (DrawOp op in DriveLayout.Render(e.Model, meas))
                {
                    if (op.Kind != DrawKind.Image) continue;
                    byte[] png = System.IO.File.ReadAllBytes("images/" + op.Image + ".png");         // build.sh runs in media/drive
                    Assert.True((png[18] << 8 | png[19]) == op.W && (png[22] << 8 | png[23]) == op.H, op.Image + " is as large as its place");
                    Assert.True(op.X >= 0 && op.Y >= 0 && op.X + op.W <= DriveLayout.Width && op.Y + op.H <= DriveLayout.Height, op.Image + " is on the screen");
                    patches++;
                }
                int corners = open >> 4 == 0 ? 0 : (open >> 2 & 1) + (open >> 3 & 1);
                Assert.Equal(2 + ((open & 5) != 0 ? 1 : 0) + ((open & 10) != 0 ? 1 : 0) + (open >> 4) + corners, patches, "the car, its bonnet, one for each side, the boot, and where it meets a rear door: " + open);
            });
        }
    }

    [Test] public static void Behind_another_app_a_parked_car_is_hardly_asked()
    {
        Car car = new Car();
        car.Speed(0);
        car.Raw[CarScale.RevsSignal] = 0;
        DriveEngine e = Engine(car, CarScale.Car);
        int t = 0;
        Assert.Equal(DriveEngine.WatchMs, e.Watch(t, Noon), "at first as while driving");
        while (t < DriveEngine.SleepAfterMs + 20000) t += e.Watch(t, Noon);
        Assert.Equal(DriveEngine.SleepMs, e.Watch(t, Noon), "asleep");
        int reads = car.Reads;
        e.Watch(t += 10000, Noon);
        Assert.Equal(3, car.Reads - reads, "speed, revs and the glow plugs' fault only");
        car.Raw[CarScale.RevsSignal] = 27;
        Assert.Equal(DriveEngine.WatchMs, e.Watch(t += 10000, Noon), "the engine runs: awake");
        car = new Car();
        car.Known = false;
        e = Engine(car, CarScale.Car);
        for (t = 0; t < 3600000; ) t += e.Watch(t, Noon);
        Assert.True(car.Opens > 1 && car.Opens <= 6 && car.Reads == 0, "a network that is not there yet: a few more tries, no reads: " + car.Opens);
    }

    [Test] public static void A_turn_of_the_DNA_switch_is_a_new_model_at_once_on_every_page()
    {
        Car car = new Car();
        car.Speed(50);
        car.Raw[CarScale.DnaSignal] = 0;
        DriveEngine e = Engine(car, CarScale.Car);
        int t = 0;
        for (int page = 0; page < DriveModel.Pages; page++, e.Turn(false))
        {
            e.Step(t += 1000, Noon);
            Assert.Equal(DnaMode.Natural, e.Model.Dna, e.Page + ": as it stands");
            car.Raw[CarScale.DnaSignal] = 2;
            Assert.True(e.Step(t += 10, Noon) && e.Model.Dna == DnaMode.Dynamic && e.Model.Page == e.Page, e.Page + ": turned");
            car.Raw[CarScale.DnaSignal] = 7;
            e.Step(t += 1000, Noon);
            Assert.Equal(DnaMode.Dynamic, e.Model.Dna, "not available: as before");
            car.Raw[CarScale.DnaSignal] = 0;
            e.Step(t += 1000, Noon);
        }
        car.Raw.Remove(CarScale.DnaSignal);
        e.Resume();
        e.Step(t += 1000, Noon);
        Assert.Equal(DnaMode.None, e.Model.Dna, "after another screen: only what the car says now");
        Assert.Equal(DnaMode.None, DriveEngine.Empty(Noon, Lang.It).Dna, "no reading, no mode");
    }

    [Test] public static void The_simulated_drive_turns_the_switch_through_all_modes()
    {
        List<string> seen = new List<string>();
        SimulatedCar car = new SimulatedCar();
        DriveEngine e = new DriveEngine(car, CarScale.Car, Lang.It, new LogLine(Log));
        for (int t = 0; t < 160000; t += DriveEngine.SampleMs)
        {
            car.Now = t;
            e.Step(t, Noon);
            string now = e.Model.Dna.ToString();
            if (seen.Count == 0 || seen[seen.Count - 1] != now) seen.Add(now);
        }
        Assert.Equal("Natural Dynamic Natural AllWeather Natural Dynamic Natural AllWeather Natural", string.Join(" ", seen.ToArray()), "80 s, over and over");
    }

    // ---- the engine's pop-ups (docs/70 §6) ----

    [Test] public static void The_turbo_is_hot_after_hard_driving_only_and_cools_down_in_a_minute()
    {
        TurboHeat h = new TurboHeat();
        long t = 0;
        for (; t < 600000; t += 75) h.Add(t, t % 10000 < 2000 ? 1.4 : 0);                 // ordinary: a push every ten seconds
        Assert.True(!h.Hot && h.Heat > 0.2 && h.Heat < 0.42, "ordinary: " + h.Heat);
        for (int i = 0; i < 1600; i++) h.Add(t += 75, 0.9);
        Assert.True(h.Hot && h.Seconds > 55 && h.Seconds <= TurboHeat.MostS, "two minutes uphill: " + h.Seconds);
        int before = h.Seconds, waited = 0;
        for (; h.Hot; waited++) { for (int i = 0; i < 10; i++) h.Add(t += 100, 0); Assert.True(h.Seconds <= before, "only down"); before = h.Seconds; }
        Assert.True(waited > 55 && waited < 70 && h.Seconds == 0, "idles for " + waited + " s");
        for (int i = 0; i < 1600; i++) h.Add(t += 75, 0.9);
        h.Add(t += 1000, double.NaN);
        Assert.True(h.Hot, "a missing value changes nothing");
        h.Add(t += 300000, 0.9);
        Assert.False(h.Hot, "five minutes without a reading count as standing");
    }

    /// <summary>Goes on for `seconds` with the same signals.</summary>
    static int On(DriveEngine e, int t, int seconds) { for (int end = t + seconds * 1000; t < end; t += DriveEngine.SampleMs) e.Step(t, Noon); return t; }

    [Test] public static void The_engine_is_warm_once_after_a_cold_start()
    {
        Car car = new Car();
        car.Speed(50);
        car.Raw[CarScale.RevsSignal] = 60;
        DriveEngine e = Engine(car, CarScale.Car);
        string seen = "";
        int t = 0;
        foreach (int c in new int[] { 85, 70, 85, 59, 79, 80, 74, 81, 40, 82 })
        {
            car.Raw[CarScale.WaterSignal] = (ulong)(c + 40);
            t = On(e, t, 1);
            seen += e.Model.Warmed + " ";
        }
        Assert.Equal("0 0 0 0 0 1 1 1 1 2 ", seen, "started warm: nothing; around 80 only once; and after the next cold start again");
        car.Raw[CarScale.WaterSignal] = 60;
        car.Raw[CarScale.RevsSignal] = 0;
        t = On(e, t, 1);
        car.Raw[CarScale.WaterSignal] = 130;
        t = On(e, t, 1);
        Assert.Equal(2, e.Model.Warmed, "not with the engine off");
    }

    [Test] public static void The_countdown_needs_a_hot_turbo_P_and_a_running_engine()
    {
        Car car = new Car();
        car.Speed(110);
        car.Raw[CarScale.RevsSignal] = 80;
        car.Raw[CarScale.BoostSignal] = 20;
        car.Raw[CarScale.LeverSignal] = 4;
        DriveEngine e = Engine(car, CarScale.Car);
        int t = On(e, 0, 120);
        car.Speed(0);
        car.Raw[CarScale.LeverSignal] = CarScale.Parked;
        t = On(e, t, 1);
        Assert.True(!e.Model.Hot && e.Model.CoolS == -1, "an easy drive");
        car.Speed(130);
        car.Raw[CarScale.LeverSignal] = 4;
        car.Raw[CarScale.BoostSignal] = 80;
        t = On(e, t, 180);
        Assert.True(e.Model.Hot && e.Model.CoolS == -1, "hot, but it drives");
        car.Raw[CarScale.BoostSignal] = 0;
        car.Speed(0);
        car.Raw[233] = 15;                                                     // the gear on display reads the same in P and N: nothing may rest on it
        foreach (int lever in new int[] { 4, 0, 2, 3 })
        {
            car.Raw[CarScale.LeverSignal] = (ulong)lever;
            t = On(e, t, 1);
            Assert.Equal(-1, e.Model.CoolS, "at a red light in D, manual or N, or in R: " + lever);
        }
        car.Raw[CarScale.LeverSignal] = CarScale.Parked;
        t = On(e, t, 1);
        int first = e.Model.CoolS;
        Assert.True(first > 40 && first <= 60, "parked: " + first);
        t = On(e, t, 10);
        Assert.True(Math.Abs(first - 10 - e.Model.CoolS) <= 1, "runs down by the second: " + e.Model.CoolS);
        t = On(e, t, first);
        Assert.True(e.Model.CoolS == 0 && !e.Model.Hot, "cool: " + e.Model.CoolS);
        t = On(e, t, 60);
        Assert.Equal(0, e.Model.CoolS, "stays at 0 while it stands there");
        car.Raw[CarScale.RevsSignal] = 0;
        t = On(e, t, 1);
        Assert.Equal(-1, e.Model.CoolS, "switched off");
        car.Raw.Remove(CarScale.LeverSignal);
        car.Raw[CarScale.RevsSignal] = 80;
        car.Raw[CarScale.BoostSignal] = 90;
        t = On(e, t, 180);
        Assert.Equal(-1, e.Model.CoolS, "a car that does not say where its lever is");
    }

    [Test] public static void The_made_up_drive_for_the_stick_test_shows_both()
    {
        SimulatedCar car = new SimulatedCar(true);
        DriveEngine e = new DriveEngine(car, CarScale.Car, Lang.It, new LogLine(Log));
        int warm = -1, hot = -1, cool = -1;
        for (int t = 0; t < 90000; t += DriveEngine.SampleMs)
        {
            car.Now = t;
            e.Step(t, Noon);
            if (warm < 0 && e.Model.Warmed > 0) warm = t;
            if (hot < 0 && e.Model.CoolS > 0) hot = t;
            if (hot >= 0 && cool < 0 && e.Model.CoolS == 0) cool = t;
            Assert.True(e.Model.Dna == DnaMode.Natural, "the switch stays");
        }
        Assert.True(warm > 15000 && warm < 25000 && hot >= SimulatedCar.ParkedAt && hot < SimulatedCar.ParkedAt + 300 && cool > hot + 20000 && cool < 85000, "warm " + warm + ", hot " + hot + ", cool " + cool);
    }

    [Test] public static void Files_on_a_disk()
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vp2trips-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        try
        {
            TripFiles f = new TripFiles(dir);
            Assert.True(f.Load("a.txt") == null, "none yet");
            f.Save("a.txt", "one"); f.Save("a.txt", "two");
            Assert.Equal("two", string.Join("|", f.Load("a.txt")), "replaced");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "b.txt"), "cut o");
            f.Append("b.txt", "x"); f.Append("b.txt", "y");
            Assert.Equal("cut o|x|y", string.Join("|", f.Load("b.txt")), "a line that was cut off does not swallow the next");
            string line = "T2;2026-12-24 08:12:00;2026-12-24 08:39:00;14.210;1620;0.8810;92.4;1.31;0.41;end";
            for (int i = 0; i < 300; i++) f.Append("c.txt", line);
            string[] l = f.Load("c.txt");
            Assert.True(l.Length > 10 && l.Length < 100 && Trip.Of(l[l.Length - 1]) != null, "only the end of a long file: " + l.Length);
        }
        finally { System.IO.Directory.Delete(dir, true); }
    }
}
