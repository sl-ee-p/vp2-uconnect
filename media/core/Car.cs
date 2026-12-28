// The car's signals as both apps use them (docs/65 §2.1): numbers, scales, and what the Media screen shows of them. Reads through ICarSource, so the same code runs on the car
// (src/Common/CarReader.cs), on a simulated drive and in the tests. Pure logic, C# 2.0, caller-supplied time.
using System;

namespace Media.Core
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
        public const int SpeedSignal = 341, RevsSignal = 271, BoostSignal = 214, AlongSignal = 338, AsideSignal = 339, FuelSignal = 345, TorqueSignal = 280, WaterSignal = 270, DnaSignal = 130, LeverSignal = 234;
        /// <summary>The lever (docs/66): 1 P, 2 R, 3 N, 4 D, 0 manual or not known. The gear on display (233) cannot tell P from N.</summary>
        public const int Parked = 1;
        /// <summary>Fuel in litres an hour: within 1.5 % of the trip computer on the drive of 2026-12-27 (docs/65 §2.13).</summary>
        public const double RevsFactor = 32, FuelFactor = 0.0022;
        /// <summary>km/h a step, so that speed, distance and mean speed agree with the car's own trip computer. The factory's table says 0.0625, but then the way is 1.65 % too short: measured on
        /// the same drive against the car's distance (signal 213), now never more than 14 m apart over 8.3 km.</summary>
        public const double SpeedFactor = 0.06353;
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

    /// <summary>The coolant, from its raw signal.</summary>
    public sealed class Coolant
    {
        /// <summary>°C; NaN: not known.</summary>
        public double Celsius = double.NaN;
        /// <summary>The engine is not warm yet; stays as it was while nothing is known.</summary>
        public bool Cold = true;

        /// <summary>raw: NaN if the car sent none.</summary>
        public void Read(double raw)
        {
            Celsius = raw > 0 && raw < CarScale.WaterMax ? raw * CarScale.WaterFactor + CarScale.WaterOffset : double.NaN;
            if (!double.IsNaN(Celsius)) Cold = Celsius < (Cold ? CarScale.HotAt : CarScale.HotAt - CarScale.HotBack);
        }
    }

    /// <summary>What the Media screen knows of the car. Never changed after it is made.</summary>
    public sealed class CarGlance
    {
        public const int NoWater = int.MinValue;
        public readonly DnaMode Dna;
        /// <summary>°C, or NoWater.</summary>
        public readonly int Water;
        public readonly bool Cold;
        public readonly ParkingState Parking;
        /// <summary>True when LowBeamSts (286) == 1: instant dark theme in tunnels and garages (docs/71 Track 2.3).</summary>
        public readonly bool LowBeam;
        /// <summary>Increments once on driver door open or engine off in P (docs/71 Track 3.1).</summary>
        public readonly int AutoPauseSeq;

        public CarGlance(DnaMode dna, int water, bool cold) : this(dna, water, cold, ParkingState.Off, false, 0) { }
        public CarGlance(DnaMode dna, int water, bool cold, ParkingState parking) : this(dna, water, cold, parking, false, 0) { }
        public CarGlance(DnaMode dna, int water, bool cold, ParkingState parking, bool lowBeam, int autoPauseSeq)
        {
            Dna = dna; Water = water; Cold = cold; Parking = parking ?? ParkingState.Off;
            LowBeam = lowBeam; AutoPauseSeq = autoPauseSeq;
        }

        public static readonly CarGlance Nothing = new CarGlance(DnaMode.None, NoWater, false, ParkingState.Off, false, 0);
    }

    /// <summary>Signals for the Media screen: DNA switch & rear parking radar at 10 Hz; coolant, headlights & auto-pause once a second.</summary>
    public sealed class CarGlancer
    {
        /// <summary>A car that does not answer (switched on a moment ago) is asked again so many times, so far apart.</summary>
        public const int StepMs = 100, WaterMs = 1000, Tries = 5, TryMs = 10000;

        private readonly ICarSource car;
        private readonly LogLine log;
        private readonly Coolant water = new Coolant();
        private readonly ParkingTracker parking = new ParkingTracker();
        private readonly AutoPauseTracker autoPause = new AutoPauseTracker();
        private DnaMode dna;
        private bool known, anew, lowBeam;
        private int tries;
        private long triedAt, waterAt = long.MinValue;
        private readonly System.Collections.Generic.Dictionary<int, string> failed = new System.Collections.Generic.Dictionary<int, string>();

        public CarGlancer(ICarSource car, LogLine log) { this.car = car; this.log = log; Glance = CarGlance.Nothing; }

        public CarGlance Glance;

        /// <summary>The screen comes back: the switch may have been turned meanwhile, so the next reading is news even if it says the same as before, and a car that did not answer gets another
        /// chance.</summary>
        public void Resume() { anew = true; dna = DnaMode.None; waterAt = long.MinValue; tries = 0; parking.Reset(); autoPause.Reset(); }

        /// <summary>One reading. True: Glance is new.</summary>
        public bool Step(long now)
        {
            if (!known)
            {
                if (tries >= Tries || (tries > 0 && now - triedAt < TryMs)) return false;
                tries++;
                triedAt = now;
                try { known = car.Open(); }
                catch (Exception ex) { log("car: " + ex.GetType().Name + ": " + ex.Message); }
                if (!known) { log("no car data"); return false; }
            }
            DnaMode m = DnaPopup.Of(Read(CarScale.DnaSignal, 7));          // 7: as the car says "not available"
            if (m != DnaMode.None && m != dna) { log("dna " + dna.ToString() + " -> " + m.ToString()); dna = m; }
            bool parkChanged = parking.Step(now, new ParkingTracker.RawReader(ReadRaw));
            if (waterAt == long.MinValue || now - waterAt >= WaterMs)
            {
                waterAt = now;
                water.Read(Read(CarScale.WaterSignal, 0));
                ulong lb, door, eng, lev;
                lowBeam = ReadRaw(ComfortSignals.LowBeamSts, out lb) && lb == 1;
                bool hasDoor = ReadRaw(ComfortSignals.DriverDoorSts, out door);
                bool hasEng = ReadRaw(ComfortSignals.EngineSts, out eng);
                bool hasLev = ReadRaw(ComfortSignals.ShiftLeverPosition, out lev);
                autoPause.Update(hasDoor, door, hasEng, eng, hasLev, lev);
            }
            int c = double.IsNaN(water.Celsius) ? CarGlance.NoWater : (int)Math.Round(water.Celsius);
            if (!anew && !parkChanged && dna == Glance.Dna && c == Glance.Water && water.Cold == Glance.Cold
                && lowBeam == Glance.LowBeam && autoPause.Sequence == Glance.AutoPauseSeq && parking.State.Same(Glance.Parking)) return false;
            anew = false;
            Glance = new CarGlance(dna, c, water.Cold, parking.State, lowBeam, autoPause.Sequence);
            return true;
        }

        private bool ReadRaw(int signal, out ulong raw)
        {
            raw = 0;
            try { return car.Read(signal, out raw); }
            catch (Exception ex)
            {
                string s = "read " + signal.ToString() + ": " + ex.GetType().Name + ": " + ex.Message;
                string prev;
                if (!failed.TryGetValue(signal, out prev) || prev != s) { failed[signal] = s; log(s); }     // ten times a second: say it once per signal
                return false;
            }
        }

        private ulong Read(int signal, ulong none)
        {
            ulong raw;
            return ReadRaw(signal, out raw) ? raw : none;
        }
    }
}
