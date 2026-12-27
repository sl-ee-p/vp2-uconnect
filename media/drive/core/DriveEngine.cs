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
        public const int SpeedSignal = 341, RevsSignal = 271, BoostSignal = 214, AlongSignal = 338, AsideSignal = 339, FuelSignal = 345, TorqueSignal = 280, WaterSignal = 270, DnaSignal = 130;
        /// <summary>Fuel in litres an hour: fits the drive of 2026-12-26 (7.2 l/100 km), INFERRED, not compared with the trip computer yet.</summary>
        public const double SpeedFactor = 0.0625, RevsFactor = 32, FuelFactor = 0.0022;
        /// <summary>From here up it is "no value" (all bits set) and not a speed or revs of this car (INFERRED, to be seen in D3).</summary>
        public const double SpeedMax = 300, RevsMax = 8000, FuelMax = 100;
        /// <summary>Bar per step of the turbo signal: what fits this car's drive of 2026-12-26 (docs/65 §2.9), INFERRED. 0: not known, and the screen does without
        /// turbo pressure.</summary>
        public double BoostFactor = 0.01;
        /// <summary>All eight bits set, or nearly.</summary>
        public const double BoostMax = 2.5;
        /// <summary>The acceleration sensors, m/s² a step around Rest, measured on this car's drive of 2026-12-26 against its speed and its wheels
        /// (docs/65 §2.9).</summary>
        public const double AlongFactor = 0.02, AsideFactor = 0.02, Rest = 2048;
        /// <summary>1: the sensor counts a left turn as positive (measured there too); -1: a right turn.</summary>
        public int LeftSign = 1;
        /// <summary>Nm a step of the torque signal: what the drive of 2026-12-26 gives against the force at its wheels (docs/65 §2.11), INFERRED, about 10 % either way. It holds the
        /// engine's own friction too: FreeCold steps without any load up to ColdAt °C, FreeWarm from WarmAt on (measured there with no gear engaged).</summary>
        public const double TorqueFactor = 1.6, TorqueMax = 408, FreeCold = 47, FreeWarm = 30, ColdAt = 30, WarmAt = 60;
        /// <summary>Coolant: °C = raw + WaterOffset (another project; plausible on that drive). All bits set is no value, and 0 is a car that says nothing.</summary>
        public const double WaterFactor = 1, WaterOffset = -40, WaterMax = 255;
        /// <summary>Metric horsepower (CV, PS) in a kW.</summary>
        public const double HorsesPerKw = 1.35962;
        /// <summary>The engine counts as cold until its coolant has HotAt °C, and again below HotAt - HotBack.</summary>
        public const double HotAt = 80, HotBack = 5;
        /// <summary>Where the bars end.</summary>
        public double BoostFull = 1.5, AccelFull = 0.5, PowerFull = 120;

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
    public enum DrivePage { Live, Engine, Trip, Drives, Sprint }

    public sealed class DriveModel
    {
        public const int Pages = 5;
        public DrivePage Page;
        public bool Night;
        public string Clock = "";
        /// <summary>Where the DNA switch stands; None: not known.</summary>
        public DnaMode Dna;
        /// <summary>Instead of values, if not empty.</summary>
        public string Message = "", MessageSub = "";
        /// <summary>The large value on the bonnet: turbo pressure, or acceleration while there is no turbo pressure.</summary>
        public string Label = "", Value = "", Peak = "";
        /// <summary>Lit blocks of the bar, and the block of the peak (-1: none).</summary>
        public int Lit, PeakBlock = -1;
        /// <summary>The bar shows braking.</summary>
        public bool Braking;
        public string[] SmallLabels = new string[0], SmallValues = new string[0];
        /// <summary>Trip: the two lines under the large value. Sprint: the first says what the timer waits for. Engine: the first says that it is cold.</summary>
        public string Under = "", Under2 = "";
        /// <summary>Engine: not warm yet.</summary>
        public bool Cold;
        /// <summary>Drives: when, km, time, l/100 km, km/h at most; the newest first.</summary>
        public string[][] Rows = new string[0][];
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
        private volatile bool resetAsked, turned;
        private volatile int page;
        private double litres = double.NaN;
        private double power = double.NaN, torque = double.NaN, water = double.NaN, powerPeak = double.NaN, torquePeak = double.NaN;
        private double powerText = double.NaN, torqueText = double.NaN, waterText = double.NaN;
        private bool cold = true;
        private DnaMode dna;
        private readonly TripMeter trip;
        private readonly SprintTimer sprint;

        public DriveEngine(ICarSource car, CarScale scale, Lang lang, LogLine log) : this(car, scale, lang, log, null) { }

        /// <summary>store: where trips and best times are kept; null: only while the app runs.</summary>
        public DriveEngine(ICarSource car, CarScale scale, Lang lang, LogLine log, ITextStore store)
        {
            this.car = car; this.scale = scale; this.lang = lang; this.log = log;
            trip = new TripMeter(store, log);
            sprint = new SprintTimer(store, log);
            Model = Empty(DateTime.Now, lang);
        }

        public DriveModel Model;

        /// <summary>Any thread: what the page on the screen adds up starts again: the peaks, the trip, the best times.</summary>
        public void StartAgain() { resetAsked = true; }

        /// <summary>Any thread: the next page, or the one before.</summary>
        public void Turn(bool back) { page = (page + (back ? DriveModel.Pages - 1 : 1)) % DriveModel.Pages; turned = true; }
        public DrivePage Page { get { return (DrivePage)page; } }

        /// <summary>The engine's thread, before the app ends.</summary>
        public void Flush(long now) { trip.Flush(now); }

        /// <summary>WatchMs: how often the car is asked while another app is on the screen. RestMs, SleepMs: the same once the engine has been off and the car standing for
        /// RestAfterMs, SleepAfterMs; then only for speed and revs.</summary>
        public const int WatchMs = 300, RestMs = 2000, SleepMs = 10000, RestAfterMs = 60000, SleepAfterMs = 600000;
        private long lifeAt = long.MinValue;
        private int tries;

        /// <summary>One reading for the trip alone, while another app is on the screen: no picture, no sprint. Returns how long to wait for the next one.</summary>
        public int Watch(long now, DateTime local)
        {
            if (lifeAt == long.MinValue) lifeAt = now;
            if (!opened) Open();
            if (!known)
            {
                if (++tries <= 5) opened = false;                // switched on a moment ago: the car's network may not be there yet
                return RestAfterMs;
            }
            sprint.Break();
            motion.Clear();
            if (now - lifeAt < RestAfterMs) Sample(now, false);
            else
            {
                speed = Get(CarScale.SpeedSignal, CarScale.SpeedFactor, CarScale.SpeedMax);
                revs = Get(CarScale.RevsSignal, CarScale.RevsFactor, CarScale.RevsMax);
            }
            Add(now, local);
            if (speed > 0 || revs > 0) lifeAt = now;
            return now - lifeAt < RestAfterMs ? WatchMs : now - lifeAt < SleepAfterMs ? RestMs : SleepMs;
        }

        private void Add(long now, DateTime local) { trip.Add(now, local, speed, revs, litres, boost, sensed ? Math.Sqrt(marbleX * marbleX + marbleY * marbleY) : double.NaN); }

        private void Open()
        {
            opened = true;
            known = false;
            try { known = car.Open(); }
            catch (Exception ex) { log("open: " + ex.GetType().Name + ": " + ex.Message); }
            if (!known) log("no car data: nothing is read");
        }

        /// <summary>The screen comes back: old samples say nothing about now, and a car that did not answer gets another chance. The peaks stay.</summary>
        public void Resume()
        {
            motion.Clear();
            trail.Clear();
            sprint.Break();
            dna = DnaMode.None;
            lifeAt = long.MinValue;
            if (!known) opened = false;
            frameAt = textAt = long.MinValue;
        }

        /// <summary>One reading. True: Model is new.</summary>
        public bool Step(long now, DateTime local)
        {
            if (!opened) Open();
            DrivePage on = Page;
            if (resetAsked)
            {
                resetAsked = false;
                if (on == DrivePage.Live) { boostPeak = accelPeak = double.NaN; Array.Clear(rimPeak, 0, 4); }
                else if (on == DrivePage.Engine) powerPeak = torquePeak = double.NaN;
                else if (on == DrivePage.Trip) trip.StartAgain();
                else if (on == DrivePage.Sprint) sprint.Forget();
                turned = true;
            }
            if (turned) { turned = false; frameAt = textAt = long.MinValue; }
            if (known) { Sample(now, true); Add(now, local); sprint.Add(now, speed); Switch(); }
            if (frameAt != long.MinValue && now - frameAt < FrameMs) return false;
            frameAt = now;
            if (textAt == long.MinValue || now - textAt >= TextMs)
            {
                textAt = now;
                speedText = speed; revsText = revs; boostText = boost; accelText = accel;
                powerText = power; torqueText = torque; waterText = water;
                RimText();
            }
            else if (on == DrivePage.Trip || on == DrivePage.Drives) return false;      // only numbers there
            if (known) Marble();
            if (on == DrivePage.Drives) Model = BuildDrives(local);
            else if (!known) Model = NoCar(local, lang, on);
            else Model = on == DrivePage.Engine ? BuildEngine(local) : on == DrivePage.Trip ? BuildTrip(local) : on == DrivePage.Sprint ? BuildSprint(now, local) : Build(local);
            Model.Dna = dna;
            return true;
        }

        /// <summary>live: also what only the pages with moving values need.</summary>
        private void Sample(long now, bool live)
        {
            speed = Get(CarScale.SpeedSignal, CarScale.SpeedFactor, CarScale.SpeedMax);
            revs = Get(CarScale.RevsSignal, CarScale.RevsFactor, CarScale.RevsMax);
            if (scale.BoostFactor > 0)
            {
                boost = Get(CarScale.BoostSignal, scale.BoostFactor, CarScale.BoostMax);
                if (!double.IsNaN(boost)) boostSeen = true;
                boostPeak = Higher(boostPeak, boost);
            }
            litres = Get(CarScale.FuelSignal, CarScale.FuelFactor, CarScale.FuelMax);
            Sensors();
            Engine();
            if (!live) return;
            if (double.IsNaN(speed)) { motion.Clear(); accel = double.NaN; return; }
            motion.Add(now, speed);
            accel = motion.Value;
            accelPeak = Higher(accelPeak, accel);
        }

        /// <summary>The DNA switch, only while our screen is seen. A turn makes a new model at once: its pop-up must not wait for the next picture.</summary>
        private void Switch()
        {
            ulong raw;
            try { if (!car.Read(CarScale.DnaSignal, out raw)) return; }
            catch (Exception ex) { log("read " + CarScale.DnaSignal.ToString() + ": " + ex.GetType().Name + ": " + ex.Message); return; }
            DnaMode now = DnaPopup.Of(raw);
            if (now == DnaMode.None || now == dna) return;
            log("dna " + dna.ToString() + " -> " + now.ToString() + " (" + raw.ToString() + ")");
            dna = now;
            frameAt = textAt = long.MinValue;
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

        /// <summary>What the engine gives beyond its own friction; 0 while it only turns or the car pushes it. Half of the new value, half of the old, as with the sensors.</summary>
        private void Engine()
        {
            double w = Get(CarScale.WaterSignal, CarScale.WaterFactor, CarScale.WaterMax);
            water = w > 0 ? w + CarScale.WaterOffset : double.NaN;
            if (!double.IsNaN(water)) cold = water < (cold ? CarScale.HotAt : CarScale.HotAt - CarScale.HotBack);
            double all = Get(CarScale.TorqueSignal, CarScale.TorqueFactor, CarScale.TorqueMax), warm = double.IsNaN(water) ? 1 : (water - CarScale.ColdAt) / (CarScale.WarmAt - CarScale.ColdAt);
            double free = CarScale.FreeCold + (CarScale.FreeWarm - CarScale.FreeCold) * Math.Max(0, Math.Min(1, warm));
            double nm = double.IsNaN(revs) || double.IsNaN(all) ? double.NaN : revs <= 0 ? 0 : Math.Max(0, all - free * CarScale.TorqueFactor);
            double hp = nm * revs * Math.PI / 30 / 1000 * CarScale.HorsesPerKw;
            torque = double.IsNaN(torque) ? nm : (torque + nm) / 2;
            power = double.IsNaN(power) ? hp : (power + hp) / 2;
            torquePeak = Higher(torquePeak, torque);
            powerPeak = Higher(powerPeak, power);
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

        private DriveModel BuildEngine(DateTime local)
        {
            DriveModel m = Empty(local, lang, DrivePage.Engine);
            Large(m, m.Label, Text(powerText, 0), power, powerPeak, 0, scale.PowerFull);
            m.Cold = cold && !double.IsNaN(waterText);
            if (m.Cold) m.Under = Words.Cold(lang);
            m.SmallValues = new string[] { Fives(torqueText), Text(waterText, 0), Fives(torquePeak) };
            return m;
        }

        private DriveModel BuildTrip(DateTime local)
        {
            DriveModel m = Empty(local, lang, DrivePage.Trip);
            Trip t = trip.Now;
            if (t == null) return m;
            m.Value = Text(Math.Floor(t.Km * 10) / 10, 1);                                // as an odometer: not 0.1 before it is
            m.Under = Words.Time(t.Seconds);
            if (!double.IsNaN(t.AverageSpeed)) m.Under2 = Words.Mean(lang) + " " + Text(t.AverageSpeed, 0) + " km/h";
            m.SmallValues = new string[] { Text(t.Average, 1), Text(t.MaxBoost, 1), Text(t.MaxG, 2), Text(t.MaxSpeed, 0) };
            return m;
        }

        private DriveModel BuildDrives(DateTime local)
        {
            DriveModel m = Empty(local, lang, DrivePage.Drives);
            List<Trip> l = trip.Last();
            m.Rows = new string[l.Count][];
            for (int i = 0; i < l.Count; i++)
                m.Rows[i] = new string[] { Trip.Known(l[i].Start) ? l[i].Start.ToString("dd/MM  HH:mm", CultureInfo.InvariantCulture) : None, Text(Math.Floor(l[i].Km * 10) / 10, 1), Words.Clock(l[i].Seconds),
                    Text(l[i].Average, 1), Text(l[i].MaxSpeed, 0) };
            if (l.Count == 0) m.Message = Words.NoDrives(lang);
            return m;
        }

        private DriveModel BuildSprint(long now, DateTime local)
        {
            DriveModel m = Empty(local, lang, DrivePage.Sprint);
            bool runs = sprint.State == SprintState.Running;
            m.Value = Text(runs ? Math.Max(0, sprint.Elapsed(now)) : sprint.Last, 1);
            m.Lit = Block(speed, SprintTimer.Full);
            m.Peak = double.IsNaN(sprint.Best) ? "" : "record " + Text(sprint.Best, 1);
            m.Under = runs ? Words.Runs(lang) : sprint.State == SprintState.Ready ? Words.Ready(lang) : Words.FromRest(lang);
            m.SmallValues = new string[] { Text(sprint.LastHalf, 1), Text(speedText, 0), Text(sprint.BestHalf, 1) };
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

        /// <summary>In steps of 5: a step of the signal is 1.6 Nm, and its scale is not known better.</summary>
        private static string Fives(double v) { return double.IsNaN(v) ? None : ((int)Math.Round(v / 5) * 5).ToString(); }

        /// <summary>The screen without any value: before the first reading, and when readings stop coming.</summary>
        public static DriveModel Empty(DateTime local, Lang lang) { return Empty(local, lang, DrivePage.Live); }

        public static DriveModel Empty(DateTime local, Lang lang, DrivePage page)
        {
            DriveModel m = new DriveModel();
            m.Page = page;
            m.Night = SunClock.IsNight(local);
            m.Clock = local.ToString("HH:mm");
            m.Value = None;
            if (page == DrivePage.Live) { m.Label = Words.Accel(lang); m.SmallLabels = new string[] { Words.Speed(lang), Words.Revs(lang) }; }
            else if (page == DrivePage.Engine) { m.Label = Words.Power(lang); m.SmallLabels = new string[] { Words.Torque(lang), Words.Water(lang), "max Nm" }; }
            else if (page == DrivePage.Trip) { m.Label = Words.Trip(lang); m.SmallLabels = new string[] { "l/100 km", "max turbo", "max G", "max km/h" }; }
            else if (page == DrivePage.Drives) { m.Label = Words.Drives(lang); m.SmallLabels = new string[] { "", "km", Words.Hours(lang), "l/100", "max" }; }
            else { m.Label = "0-100 km/h"; m.SmallLabels = new string[] { "0-50 km/h", Words.Speed(lang), "0-50 record" }; }
            m.SmallValues = new string[page == DrivePage.Drives ? 0 : m.SmallLabels.Length];
            for (int i = 0; i < m.SmallValues.Length; i++) m.SmallValues[i] = None;
            return m;
        }

        private static DriveModel NoCar(DateTime local, Lang lang, DrivePage page)
        {
            DriveModel m = Empty(local, lang, page);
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
        public static string Power(Lang l) { return Of(l, "Power hp", "Potenza CV"); }
        public static string Torque(Lang l) { return Of(l, "Torque Nm", "Coppia Nm"); }
        public static string Water(Lang l) { return Of(l, "Coolant °C", "Acqua °C"); }
        public static string Cold(Lang l) { return Of(l, "Cold engine", "Motore freddo"); }
        public static string Trip(Lang l) { return Of(l, "Trip km", "Viaggio km"); }
        public static string Mean(Lang l) { return Of(l, "average", "media"); }
        public static string Drives(Lang l) { return Of(l, "Last trips", "Ultimi viaggi"); }
        public static string Hours(Lang l) { return Of(l, "time", "tempo"); }
        public static string NoDrives(Lang l) { return Of(l, "No trips yet", "Ancora nessun viaggio"); }
        public static string Ready(Lang l) { return Of(l, "Ready", "Pronto"); }
        public static string Runs(Lang l) { return Of(l, "Running", "In corso"); }
        public static string FromRest(Lang l) { return Of(l, "Starts from a standstill", "Parte da fermo"); }
        /// <summary>"38 min", "1 h 05 min".</summary>
        public static string Time(double s) { int m = (int)(s / 60); return m < 60 ? m.ToString() + " min" : (m / 60).ToString() + " h " + (m % 60).ToString("00") + " min"; }
        /// <summary>"0:38".</summary>
        public static string Clock(double s) { int m = (int)(s / 60); return (m / 60).ToString() + ":" + (m % 60).ToString("00"); }
        public static string NoData(Lang l) { return Of(l, "No data from the car", "Nessun dato dall'auto"); }
        public static string NoDataSub(Lang l) { return Of(l, "Open the screen again to retry", "Riapri la schermata per riprovare"); }
    }
}
