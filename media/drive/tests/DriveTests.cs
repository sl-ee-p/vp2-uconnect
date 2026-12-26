// The driving data screen off-car: values, acceleration from the speed, peaks, missing signals, layout and what a new value repaints.
using System;
using System.Collections.Generic;
using System.Threading;
using Drive.Core;
using Drive.Harness;
using Media.Core;
using NavLink.Core;
using NavLink.Tests;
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
        car.Raw[CarScale.BoostSignal] = 53;
        CarScale unknown = new CarScale();
        unknown.BoostFactor = 0;
        DriveEngine e = Engine(car, unknown);
        e.Step(0, Noon);
        Assert.Equal("Accelerazione", e.Model.Label, "scaling unknown");
        Assert.Equal(2, car.Reads, "and the signal is not even read");
        e = Engine(car, CarScale.Car);
        e.Step(0, Noon);
        Assert.Equal("Turbo", e.Model.Label, "sent");
        Assert.Equal("0,8", e.Model.Value, "value");
        Assert.Equal(3, e.Model.SmallValues.Length, "acceleration moves down");
        car.Raw.Remove(CarScale.BoostSignal);
        e.Step(400, Noon);
        Assert.Equal("--", e.Model.Value, "gone for a moment: no value, but the screen keeps its shape");
        Assert.Equal("Turbo", e.Model.Label, "shape");
        car.Raw[CarScale.BoostSignal] = 0x7F;
        e.Step(800, Noon);
        Assert.Equal("--", e.Model.Value, "all bits set is no 1.9 bar");
    }

    [Test] public static void Missing_and_impossible_values_are_dashes_never_zero()
    {
        Car car = new Car();
        DriveEngine e = Engine(car, CarScale.Car);
        e.Step(0, Noon);
        Assert.Equal("-- -- --", e.Model.Value + " " + string.Join(" ", e.Model.SmallValues), "nothing sent");
        car.Raw[CarScale.SpeedSignal] = 0x1FFF;
        car.Raw[CarScale.RevsSignal] = 0xFF;
        e.Step(400, Noon);
        Assert.Equal("-- --", string.Join(" ", e.Model.SmallValues), "all bits set");
        car.Speed(0);
        car.Raw[CarScale.RevsSignal] = 27;
        e.Step(800, Noon);
        Assert.Equal("0 850", string.Join(" ", e.Model.SmallValues), "standing with the engine running");
    }

    [Test] public static void Peaks_hold_ignore_braking_and_start_again_on_a_tap()
    {
        Car car = new Car();
        DriveEngine e = Engine(car, CarScale.Car);
        int t = 0;
        double v = 20;
        for (; t < 2000; t += 100) { car.Speed(v); v += 1; e.Step(t, Noon); }          // 10 km/h a second: 0.28 g
        Assert.Equal("max 0,28", e.Model.Peak, "peak");
        Assert.False(e.Model.Braking, "forwards");
        for (; t < 4000; t += 100) { car.Speed(v); v -= 1; e.Step(t, Noon); }
        Assert.True(e.Model.Braking, "braking");
        Assert.True(e.Model.Value.StartsWith("-0,28") || e.Model.Value.StartsWith("-0,29"), e.Model.Value);
        Assert.Equal("max 0,28", e.Model.Peak, "still there");
        e.ResetPeaks();
        car.Speed(v);
        Assert.True(e.Step(t, Noon), "the tap shows at once");
        Assert.Equal("max 0,00", e.Model.Peak, "started again");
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
        for (int t = 0; t < 10000; t += 100)
        {
            car.Now = t;
            if (!e.Step(t, Noon)) continue;
            pictures++;
            string s = e.Model.Value + string.Join(" ", e.Model.SmallValues);
            if (s != last) texts++;
            last = s;
        }
        Assert.Equal(50, pictures, "pictures in 10 s");
        Assert.True(texts <= 25, "texts changed " + texts + " times");
    }

    static bool Inside(DrawOp o) { return o.X >= 0 && o.Y >= 0 && o.X + o.W <= 400 && o.Y + o.H <= 240; }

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
        a.Value = "0,21"; b.Value = "-0,34";
        int xa = -1, xb = -2;
        foreach (DrawOp o in DriveLayout.Render(a, meas)) if (o.Text == "0,21") xa = o.X;
        foreach (DrawOp o in DriveLayout.Render(b, meas)) if (o.Text == "0,34") xb = o.X;
        Assert.Equal(xa, xb, "x of the digits");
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
        e.Step(2200, Noon);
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
            Assert.True(pictures >= 3 && pictures <= 6, "pictures " + pictures);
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
}
