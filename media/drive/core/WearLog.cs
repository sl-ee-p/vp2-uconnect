// Notes for later: one line a drive with what tells how the car ages (docs/65 §2.14): tyres, battery, warming up. Nothing of it is on the screen yet; it takes weeks before there is
// something to compare. Kept as raw steps where the scale is not certain. Pure logic, C# 2.0.
using System;
using System.Globalization;
using Media.Core;

namespace Drive.Core
{
    public sealed class WearLog
    {
        /// <summary>File: one line a drive. NowFile: the last drive, until the next one begins or the app starts again.</summary>
        public const string File = "Wear.txt", NowFile = "WearNow.txt";
        /// <summary>The wheels follow each other: rear right, rear left, front right, front left (docs/66).</summary>
        public const int BatteryVoltageLevel = 100, RHRWheelSpeed = 346;
        public const int EveryMs = 1000, WheelMs = 300, GapMs = 5000;
        /// <summary>Wheels are compared only on a steady, straight road: a bend, the brakes or the engine's pull make more difference than wear. km/h and g. FewWheels: too few readings to say anything.</summary>
        public const double WheelSpeed = 30, WheelForce = 0.03;
        public const int FewWheels = 100, FewCruises = 60;
        /// <summary>The alternator counts once the engine has run for so long.</summary>
        public const int ChargeMs = 60000;
        /// <summary>The fuel and time from one to the other, °C. Above CruiseSpeed and once it has been HotAt, the coolant says whether the thermostat closes.</summary>
        public const double WarmFrom = 40, WarmTo = 70, CruiseSpeed = 60;
        /// <summary>The battery at rest, so many minutes after the engine: the unit stays on for 180.</summary>
        public static readonly int[] RestMinutes = { 10, 60, 170 };

        private readonly ITextStore store;
        private readonly LogLine log;
        private bool open, has, dirty;
        private DateTime start, end;
        private long at, runsFrom, aliveAt, readAt, wheelAt;
        private double seconds, km, speed, fuel;
        private readonly double[] wheel = new double[4];
        private int wheels, volts, cruises, rests;
        private double voltSum, cruiseSum, first, warmSeconds, warmLitres;
        private int warming;                 // 0 not begun, 1 goes on, 2 done, -1 missed
        private bool hot;
        private readonly double[] rest = new double[3];

        public WearLog(ITextStore store, LogLine log)
        {
            this.store = store; this.log = log;
            if (store == null) return;
            try
            {
                string[] l = store.Load(NowFile);
                string s = l == null || l.Length == 0 ? "" : l[l.Length - 1];
                if (!s.StartsWith("W1;") || !s.EndsWith(";end")) return;
                store.Append(File, s);
                store.Save(NowFile, "");
            }
            catch (Exception ex) { log("wear not read: " + ex.GetType().Name); }
        }

        private void Begin(long now, DateTime local)
        {
            open = true;
            start = local;
            seconds = km = voltSum = cruiseSum = warmSeconds = warmLitres = 0;
            Array.Clear(wheel, 0, 4);
            wheels = volts = cruises = warming = rests = 0;
            first = double.NaN;
            hot = has = false;
            for (int i = 0; i < 3; i++) rest[i] = double.NaN;
            runsFrom = aliveAt = now;
            readAt = wheelAt = long.MinValue;
        }

        /// <summary>One reading, at whatever pace. force: the larger of the two accelerations in g, NaN: not known.</summary>
        public void Add(long now, DateTime local, double kmh, double revs, double litresPerHour, double water, double force, CarHealth.Reader get)
        {
            if (store == null) return;
            bool runs = revs > 0;
            if (runs)
            {
                if (open && now - aliveAt >= TripMeter.PauseMs) Close();
                if (!open) Begin(now, local);
                if (now - aliveAt > GapMs) runsFrom = now;                              // it was off for a while
                if (rests > 0) { rests = 0; for (int i = 0; i < 3; i++) rest[i] = double.NaN; }
                seconds += (now - aliveAt) / 1000.0;
                aliveAt = now;
                end = local;
                if (Trip.Known(local) && !Trip.Known(start)) start = local.AddSeconds(-seconds);
                dirty = true;
            }
            if (!open) return;
            bool next = has && now - at <= GapMs;
            double h = (now - at) / 3600000.0;
            if (next && kmh >= 0) km += (speed + kmh) / 2 * h;
            if (runs) Warm(water, next, h, litresPerHour);
            has = kmh >= 0;                                                              // false for NaN
            at = now; speed = kmh; fuel = litresPerHour;
            if (runs && (readAt == long.MinValue || now - readAt >= EveryMs))
            {
                readAt = now;
                Measure(now, kmh, water, get);
            }
            if (runs && kmh > WheelSpeed && force < WheelForce && (wheelAt == long.MinValue || now - wheelAt >= WheelMs - 30)) { wheelAt = now; Wheels(get); }
            if (runs) return;
            if (dirty && now - aliveAt >= 2000) Save();
            if (rests < RestMinutes.Length && now - aliveAt >= RestMinutes[rests] * 60000L)
            {
                rest[rests++] = get(BatteryVoltageLevel, 1, 255);
                Save();
            }
        }

        private void Warm(double water, bool next, double h, double litresPerHour)
        {
            if (double.IsNaN(water)) return;
            if (double.IsNaN(first)) { first = water; if (water >= WarmFrom) warming = -1; }
            if (water >= CarScale.HotAt) hot = true;
            if (warming == 0 && water >= WarmFrom) { warming = 1; return; }
            if (warming != 1) return;
            if (!next || double.IsNaN(litresPerHour) || double.IsNaN(fuel)) { warming = -1; return; }        // a hole in it: no figure is better than a wrong one
            warmSeconds += h * 3600;
            warmLitres += (fuel + litresPerHour) / 2 * h;
            if (water >= WarmTo) warming = 2;
        }

        private void Measure(long now, double kmh, double water, CarHealth.Reader get)
        {
            if (now - runsFrom >= ChargeMs)
            {
                double v = get(BatteryVoltageLevel, 1, 255);
                if (v > 0) { voltSum += v; volts++; }
            }
            if (hot && kmh > CruiseSpeed && !double.IsNaN(water)) { cruiseSum += water; cruises++; }
        }

        private void Wheels(CarHealth.Reader get)
        {
            double[] w = new double[4];
            double all = 0;
            for (int i = 0; i < 4; i++) all += w[i] = get(RHRWheelSpeed + i, 1, 8191);
            for (int i = 0; i < 4; i++) if (!(Math.Abs(w[i] * 4 / all - 1) < 0.05)) return;         // one is missing
            for (int i = 0; i < 4; i++) wheel[i] += w[i];
            wheels++;
        }

        /// <summary>W1; begin; end; s; km; readings of the wheels; the four wheels against their mean in thousandths (more: a smaller tyre); battery while charging, and 10, 60 and 170 min after the engine,
        /// in steps of the signal; coolant at first; s and litres from 40 to 70 °C; coolant on the open road once warm; end.</summary>
        public string Line()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            string s = "W1;" + start.ToString("yyyy-MM-dd HH:mm:ss", c) + ";" + end.ToString("yyyy-MM-dd HH:mm:ss", c) + ";" + seconds.ToString("F0", c) + ";" + km.ToString("F1", c) + ";" + wheels.ToString();
            double mean = (wheel[0] + wheel[1] + wheel[2] + wheel[3]) / 4;
            for (int i = 0; i < 4; i++) s += ";" + Num(wheels >= FewWheels ? (wheel[i] / mean - 1) * 1000 : double.NaN, "F2");
            s += ";" + Num(volts > 0 ? voltSum / volts : double.NaN, "F2");
            for (int i = 0; i < 3; i++) s += ";" + Num(rest[i], "F0");
            return s + ";" + Num(first, "F0") + ";" + Num(warming == 2 ? warmSeconds : double.NaN, "F0") + ";" + Num(warming == 2 ? warmLitres : double.NaN, "F3") + ";"
                + Num(cruises >= FewCruises ? cruiseSum / cruises : double.NaN, "F1") + ";end";
        }

        private static string Num(double v, string f) { return double.IsNaN(v) ? "-" : v.ToString(f, CultureInfo.InvariantCulture); }

        private void Close()
        {
            open = false;
            Write(File, km >= Trip.WorthKm ? Line() : null);
            Write(NowFile, "");
        }

        /// <summary>Before the app ends.</summary>
        public void Flush() { if (dirty) Save(); }

        private void Save()
        {
            dirty = false;
            if (km >= Trip.WorthKm) Write(NowFile, Line());
        }

        private void Write(string name, string line)
        {
            if (line == null) return;
            try { if (name == File) store.Append(name, line); else store.Save(name, line); }
            catch (Exception ex) { log("wear not saved: " + ex.GetType().Name); }
        }
    }
}
