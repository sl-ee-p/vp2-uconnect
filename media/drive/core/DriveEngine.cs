// The driving data screen's values (docs/65): from the car's raw signals to what stands on the screen. Reads through ICarSource, so the
// same code runs on the car (src/DriveApp/CarReader.cs), on a simulated drive and in the tests. Pure logic, C# 2.0, caller-supplied time.
using System;
using System.Collections.Generic;
using System.Globalization;
using Media.Core;
using NavLink.Core;

namespace Drive.Core
{
    /// <summary>Where the raw signal values come from. Only reading: there is no way to send through it.</summary>
    public interface ICarSource
    {
        /// <summary>Once, before any Read. False: this is not the network whose signal numbers we know, so nothing may be read.</summary>
        bool Open();
        /// <summary>The last value the car sent; false: none.</summary>
        bool Read(int signal, out ulong raw);
    }

    /// <summary>Signal numbers and scaling (docs/65 §2.1; the same in tools/car_signals.py, compared in tools/tests/test_drive_app.py).</summary>
    public sealed class CarScale
    {
        public const int SpeedSignal = 341, RevsSignal = 271, BoostSignal = 214, AlongSignal = 338, AsideSignal = 339;
        public const double SpeedFactor = 0.0625, RevsFactor = 32;
        /// <summary>From here up it is "no value" (all bits set) and not a speed or revs of this car (INFERRED, to be seen in D3).</summary>
        public const double SpeedMax = 300, RevsMax = 8000;
        /// <summary>Bar per step of the turbo signal, from a project for the same unit in a MiTo (docs/65 §2.1), not measured on this car. 0: not known, and the screen
        /// does without turbo pressure.</summary>
        public double BoostFactor = 0.015;
        /// <summary>All seven bits set.</summary>
        public const double BoostMax = 1.9;
        /// <summary>The acceleration sensors, m/s² a step around Rest: 2048 is what this car sends when parked, the step that of the same sensors in Alfa's
        /// next platform (docs/65 §2.8), to be checked on a drive.</summary>
        public const double AlongFactor = 0.01, AsideFactor = 0.01, Rest = 2048;
        /// <summary>1: the sensor counts a left turn as positive (assumed); -1: a right turn.</summary>
        public int LeftSign = 1;
        /// <summary>Where the bars end.</summary>
        public double BoostFull = 1.5, AccelFull = 0.5;

        /// <summary>What the car's app uses.</summary>
        public static readonly CarScale Car = new CarScale();
    }

    /// <summary>Acceleration along the road from the speed alone: the slope of the line through the last WindowMs. A single difference would jump, as one
    /// step of the speed signal in a tenth of a second is 0.018 g.</summary>
    public sealed class Acceleration
    {
        public const int WindowMs = 600, SpanMs = 400, GapMs = 350;
        /// <summary>More than tyres can do: a jump in the signal, not a movement.</summary>
        public const double Impossible = 1.5;
        public const double G = 9.80665;

        private readonly List<long> at = new List<long>();
        private readonly List<double> speed = new List<double>();

        public void Clear() { at.Clear(); speed.Clear(); }

        public void Add(long ms, double kmh)
        {
            if (at.Count > 0 && ms - at[at.Count - 1] > GapMs) Clear();
            at.Add(ms);
            speed.Add(kmh / 3.6);
            while (ms - at[0] > WindowMs) { at.RemoveAt(0); speed.RemoveAt(0); }
        }

        /// <summary>In g, forwards positive; NaN while there is too little to go by.</summary>
        public double Value
        {
            get
            {
                int n = at.Count;
                if (n < 4 || at[n - 1] - at[0] < SpanMs) return double.NaN;
                double t = 0, v = 0, tv = 0, tt = 0;
                for (int i = 0; i < n; i++) { t += (at[i] - at[0]) / 1000.0; v += speed[i]; }
                t /= n; v /= n;
                for (int i = 0; i < n; i++) { double d = (at[i] - at[0]) / 1000.0 - t; tv += d * (speed[i] - v); tt += d * d; }
                double a = tv / tt / G;
                return Math.Abs(a) > Impossible ? double.NaN : a;
            }
        }
    }

    /// <summary>What stands on the screen. Never changed after it is made: the GUI thread draws it while the next one is being read.</summary>
    public sealed class DriveModel
    {
        public bool Night;
        public string Clock = "";
        /// <summary>Instead of values, if not empty.</summary>
        public string Message = "", MessageSub = "";
        /// <summary>The large value on the bonnet: turbo pressure, or acceleration while there is no turbo pressure.</summary>
        public string Label = "", Value = "", Peak = "";
        /// <summary>Lit blocks of the bar, and the block of the peak (-1: none).</summary>
        public int Lit, PeakBlock = -1;
        /// <summary>The bar shows braking.</summary>
        public bool Braking;
        public string[] SmallLabels = new string[0], SmallValues = new string[0];
        /// <summary>The G circle: x (right), y (down) in g of the last moments, the oldest first, the last one is the dot. Empty: no sensors. It moves like a marble in a bowl:
        /// up when braking, down when accelerating, to the right in a left turn.</summary>
        public float[] Trail = new float[0];
        /// <summary>The numbers where the cross meets the circle: up (braking), right, down (accelerating), left, in g. While the force points there it is the force
        /// of now, else the most it has been, marked in RimMax. Empty: no sensors.</summary>
        public string[] Rim = new string[0];
        public bool[] RimMax = new bool[0];
    }

    public sealed class DriveEngine
    {
        /// <summary>The car is asked every SampleMs, the bar and the dot move every FrameMs, the numbers change every TextMs (faster cannot be read). One repaint keeps
        /// the unit busy for up to 100 ms (docs/64 E5), so FrameMs leaves it some time.</summary>
        public const int SampleMs = 75, FrameMs = 150, TextMs = 450, Blocks = 18;
        /// <summary>The G circle's trail: how long it lasts, and how far its corners are apart. Every piece costs the unit about 1 ms a picture.</summary>
        public const int TrailMs = 3000, PointMs = 2 * FrameMs;
        public const string None = "--";

        private readonly ICarSource car;
        private readonly CarScale scale;
        private readonly LogLine log;
        private readonly Lang lang;
        private readonly Acceleration motion = new Acceleration();
        private readonly List<float> trail = new List<float>();
        private double marbleX, marbleY;
        private bool corner;
        /// <summary>Up, right, down, left: the most so far; below Still the force points nowhere.</summary>
        private readonly double[] rimPeak = new double[4];
        private string[] rim = new string[0];
        private bool[] rimMax = new bool[0];
        private const double Still = 0.02;
        private bool opened, known, boostSeen;
        private double speed = double.NaN, revs = double.NaN, boost = double.NaN, accel = double.NaN;
        private double boostPeak = double.NaN, accelPeak = double.NaN;
        private double speedText = double.NaN, revsText = double.NaN, boostText = double.NaN, accelText = double.NaN;
        private long frameAt = long.MinValue, textAt = long.MinValue;
        private volatile bool resetAsked;

        public DriveEngine(ICarSource car, CarScale scale, Lang lang, LogLine log)
        {
            this.car = car; this.scale = scale; this.lang = lang; this.log = log;
            Model = Empty(DateTime.Now, lang);
        }

        public DriveModel Model;

        /// <summary>Any thread: the peaks start again.</summary>
        public void ResetPeaks() { resetAsked = true; }

        /// <summary>The screen comes back: old samples say nothing about now, and a car that did not answer gets another chance. The peaks stay.</summary>
        public void Resume()
        {
            motion.Clear();
            trail.Clear();
            if (!known) opened = false;
            frameAt = textAt = long.MinValue;
        }

        /// <summary>One reading. True: Model is new.</summary>
        public bool Step(long now, DateTime local)
        {
            if (!opened)
            {
                opened = true;
                known = false;
                try { known = car.Open(); }
                catch (Exception ex) { log("open: " + ex.GetType().Name + ": " + ex.Message); }
                if (!known) log("no car data: nothing is read");
            }
            if (resetAsked) { resetAsked = false; boostPeak = accelPeak = double.NaN; Array.Clear(rimPeak, 0, 4); frameAt = textAt = long.MinValue; }
            if (known) Sample(now);
            if (frameAt != long.MinValue && now - frameAt < FrameMs) return false;
            frameAt = now;
            if (textAt == long.MinValue || now - textAt >= TextMs)
            {
                textAt = now;
                speedText = speed; revsText = revs; boostText = boost; accelText = accel;
                RimText();
            }
            if (known) Marble();
            Model = known ? Build(local) : NoCar(local, lang);
            return true;
        }

        private void Sample(long now)
        {
            speed = Get(CarScale.SpeedSignal, CarScale.SpeedFactor, CarScale.SpeedMax);
            revs = Get(CarScale.RevsSignal, CarScale.RevsFactor, CarScale.RevsMax);
            if (scale.BoostFactor > 0)
            {
                boost = Get(CarScale.BoostSignal, scale.BoostFactor, CarScale.BoostMax);
                if (!double.IsNaN(boost)) boostSeen = true;
                boostPeak = Higher(boostPeak, boost);
            }
            Sensors();
            if (double.IsNaN(speed)) { motion.Clear(); accel = double.NaN; return; }
            motion.Add(now, speed);
            accel = motion.Value;
            accelPeak = Higher(accelPeak, accel);
        }

        private bool sensed;

        /// <summary>Half of the new value, half of the old: the road shakes the sensors.</summary>
        private void Sensors()
        {
            double along = (Get(CarScale.AlongSignal, 1, 4095) - CarScale.Rest) * CarScale.AlongFactor / Acceleration.G;
            double aside = (Get(CarScale.AsideSignal, 1, 4095) - CarScale.Rest) * CarScale.AsideFactor / Acceleration.G * scale.LeftSign;
            bool ok = Math.Abs(along) <= Acceleration.Impossible && Math.Abs(aside) <= Acceleration.Impossible;        // false for NaN too
            if (ok) { marbleX = sensed ? (marbleX + aside) / 2 : aside; marbleY = sensed ? (marbleY + along) / 2 : along; }
            sensed = ok;
            for (int i = 0; ok && i < 4; i++) rimPeak[i] = Math.Max(rimPeak[i], Towards(i));
        }

        /// <summary>How much of the force points up, right, down or left; negative: the other way.</summary>
        private double Towards(int i) { return i == 0 ? -marbleY : i == 1 ? marbleX : i == 2 ? marbleY : -marbleX; }

        private void RimText()
        {
            rim = new string[sensed ? 4 : 0];
            rimMax = new bool[rim.Length];
            for (int i = 0; i < rim.Length; i++)
            {
                rimMax[i] = Towards(i) < Still;
                rim[i] = Text(rimMax[i] ? rimPeak[i] : Towards(i), 2);
            }
        }

        /// <summary>The trail's last point is always where the dot is now; every second one stays as a corner.</summary>
        private void Marble()
        {
            if (!sensed) { trail.Clear(); return; }
            if (corner && trail.Count > 2) trail.RemoveRange(trail.Count - 2, 2);
            corner = !corner;
            trail.Add((float)marbleX);
            trail.Add((float)marbleY);
            while (trail.Count > 2 * (TrailMs / PointMs + 1)) trail.RemoveRange(0, 2);
        }

        private double Get(int signal, double factor, double max)
        {
            ulong raw;
            try { if (!car.Read(signal, out raw)) return double.NaN; }
            catch (Exception ex) { log("read " + signal.ToString() + ": " + ex.GetType().Name + ": " + ex.Message); return double.NaN; }
            double v = raw * factor;
            return v >= max ? double.NaN : v;
        }

        /// <summary>Peaks are of what pushes: never below 0.</summary>
        private static double Higher(double peak, double v)
        {
            if (double.IsNaN(v)) return peak;
            return double.IsNaN(peak) ? Math.Max(0, v) : Math.Max(peak, v);
        }

        private DriveModel Build(DateTime local)
        {
            DriveModel m = Empty(local, lang);
            if (boostSeen) Large(m, "Turbo", Text(boostText, 1), boost, boostPeak, 1, scale.BoostFull);
            else Large(m, Words.Accel(lang), Text(accelText, 2), accel, accelPeak, 2, scale.AccelFull);
            m.SmallValues = new string[] { Text(speedText, 0), Revs(revsText) };
            m.Trail = trail.ToArray();
            m.Rim = rim;
            m.RimMax = rimMax;
            return m;
        }

        private void Large(DriveModel m, string label, string value, double now, double peak, int decimals, double full)
        {
            m.Label = label; m.Value = value;
            m.Lit = Block(Math.Abs(now), full);
            m.Braking = now < 0;
            m.PeakBlock = Block(peak, full) - 1;
            m.Peak = double.IsNaN(peak) ? "" : "max " + Text(peak, decimals);
        }

        /// <summary>How many blocks a value fills, 0 to Blocks.</summary>
        private static int Block(double v, double full)
        {
            return double.IsNaN(v) || v <= 0 ? 0 : Math.Min(Blocks, (int)Math.Round(v / full * Blocks));
        }

        /// <summary>With a point in both languages (owner, 2026-12-26).</summary>
        private static string Text(double v, int decimals)
        {
            if (double.IsNaN(v)) return None;
            string s = v.ToString("F" + decimals.ToString(), CultureInfo.InvariantCulture);
            if (s.StartsWith("-") && s.Trim('-', '0', '.').Length == 0) s = s.Substring(1);        // "-0.00"
            return s;
        }

        /// <summary>In steps of 50: the last digits would only flicker.</summary>
        private static string Revs(double v) { return double.IsNaN(v) ? None : ((int)Math.Round(v / 50) * 50).ToString(); }

        /// <summary>The screen without any value: before the first reading, and when readings stop coming.</summary>
        public static DriveModel Empty(DateTime local, Lang lang)
        {
            DriveModel m = new DriveModel();
            m.Night = SunClock.IsNight(local);
            m.Clock = local.ToString("HH:mm");
            m.Label = Words.Accel(lang); m.Value = None;
            m.SmallLabels = new string[] { Words.Speed(lang), Words.Revs(lang) };
            m.SmallValues = new string[] { None, None };
            return m;
        }

        private static DriveModel NoCar(DateTime local, Lang lang)
        {
            DriveModel m = Empty(local, lang);
            m.Message = Words.NoData(lang);
            m.MessageSub = Words.NoDataSub(lang);
            return m;
        }
    }

    internal static class Words
    {
        static string Of(Lang l, string en, string it) { return l == Lang.It ? it : en; }
        public static string Accel(Lang l) { return Of(l, "Acceleration g", "Accelerazione g"); }
        public static string Speed(Lang l) { return Of(l, "Speed km/h", "Velocità km/h"); }
        public static string Revs(Lang l) { return Of(l, "Revs /min", "Giri /min"); }
        public static string NoData(Lang l) { return Of(l, "No data from the car", "Nessun dato dall'auto"); }
        public static string NoDataSub(Lang l) { return Of(l, "Open the screen again to retry", "Riapri la schermata per riprovare"); }
    }
}
