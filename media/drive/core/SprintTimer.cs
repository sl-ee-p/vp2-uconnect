// The 0-100 km/h timer (docs/65 §2.10): starts by itself when the car pulls away, and keeps the best times. The speed signal says 0 up to about 2.75 km/h
// (recorded on this car), so the start is where the line through the first speeds meets 0, not the first speed that is seen. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using Media.Core;

namespace Drive.Core
{
    public enum SprintState { Moving, Ready, Running }

    public sealed class SprintTimer
    {
        public const double Half = 50, Full = 100;
        /// <summary>FitMs: from these first speeds the start is found, at most BackMs before the first one. GapMs: readings that far apart prove nothing.</summary>
        public const int FitMs = 700, BackMs = 1000, GapMs = 500, LimitMs = 40000;
        /// <summary>Slower than it was by this much (km/h): not a sprint any more. Changing gear costs less.</summary>
        public const double Lost = 4;
        public const string File = "Sprint.txt";
        /// <summary>S1, up to 0.9.1: times to a real 102 km/h, because the speed was read 1.65 % too low. No time to compare with, so they do not count any more.</summary>
        const string Head = "S2";

        private readonly ITextStore store;
        private readonly LogLine log;
        private readonly List<long> t = new List<long>();
        private readonly List<double> v = new List<double>();
        private long at = long.MinValue, first, start;
        private double speed, top;

        public SprintState State = SprintState.Moving;
        /// <summary>Seconds; NaN: none. Last and LastHalf belong to the run that is going on, or the one before.</summary>
        public double Last = double.NaN, LastHalf = double.NaN, Best = double.NaN, BestHalf = double.NaN;

        public SprintTimer(ITextStore store, LogLine log)
        {
            this.store = store; this.log = log;
            if (store == null) return;
            try
            {
                string[] l = store.Load(File);
                string[] p = l == null || l.Length == 0 ? new string[0] : l[l.Length - 1].Split(';');
                if (p.Length == 4 && p[0] == Head && p[3] == "end") { Best = Num(p[1]); BestHalf = Num(p[2]); saved = l[l.Length - 1]; }
            }
            catch (Exception ex) { Best = BestHalf = double.NaN; log("sprint not read: " + ex.GetType().Name); }
        }

        internal static double Num(string s) { return s == "-" ? double.NaN : double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }
        internal static string Num(double d) { return double.IsNaN(d) ? "-" : d.ToString("F2", CultureInfo.InvariantCulture); }

        /// <summary>Nothing was read for a while: only a new start from standstill counts.</summary>
        public void Break() { State = SprintState.Moving; at = long.MinValue; }

        /// <summary>The best times are forgotten.</summary>
        public void Forget() { Best = BestHalf = Last = LastHalf = double.NaN; if (State == SprintState.Running) State = SprintState.Moving; Save(); }

        /// <summary>Seconds of the run that is going on; NaN: none.</summary>
        public double Elapsed(long ms) { return State == SprintState.Running ? (ms - start) / 1000.0 : double.NaN; }

        public void Add(long ms, double kmh)
        {
            if (double.IsNaN(kmh)) return;                       // a single missing value; many of them are a gap
            bool gap = at == long.MinValue || ms - at > GapMs;
            long before = at;
            double was = speed;
            at = ms; speed = kmh;
            if (kmh <= 0) { State = SprintState.Ready; return; }
            if (gap) { State = SprintState.Moving; return; }
            if (State == SprintState.Ready)
            {
                State = SprintState.Running;
                first = start = ms;
                top = kmh;
                Last = LastHalf = double.NaN;
                t.Clear(); v.Clear();
                t.Add(ms); v.Add(kmh);
                return;
            }
            if (State != SprintState.Running) return;
            top = Math.Max(top, kmh);
            if (kmh < top - Lost || ms - first > LimitMs) { State = SprintState.Moving; return; }
            if (ms - first <= FitMs) { t.Add(ms); v.Add(kmh); start = Begin(); }
            if (was < Half && kmh >= Half) { LastHalf = Cross(before, was, ms, kmh, Half); BestHalf = Better(BestHalf, LastHalf); }
            if (was < Full && kmh >= Full)
            {
                Last = Cross(before, was, ms, kmh, Full);
                Best = Better(Best, Last);
                State = SprintState.Moving;
                log("0-100 in " + Num(Last));
            }
            if (State == SprintState.Moving || (was < Half && kmh >= Half)) Save();
        }

        private double Cross(long t0, double v0, long t1, double v1, double level) { return (t0 + (t1 - t0) * (level - v0) / (v1 - v0) - start) / 1000.0; }

        private static double Better(double best, double now) { return double.IsNaN(best) ? now : Math.Min(best, now); }

        /// <summary>Where the line through the first speeds meets 0.</summary>
        private long Begin()
        {
            double mt = 0, mv = 0, tv = 0, tt = 0;
            int n = t.Count;
            for (int i = 0; i < n; i++) { mt += t[i] - first; mv += v[i]; }
            mt /= n; mv /= n;
            for (int i = 0; i < n; i++) { double d = t[i] - first - mt; tv += d * (v[i] - mv); tt += d * d; }
            double slope = tt > 0 ? tv / tt : 0;                 // km/h per ms
            double back = slope > 0 ? mv / slope - mt : BackMs;
            return first - (long)Math.Max(0, Math.Min(BackMs, back));
        }

        private string saved = "";

        private void Save()
        {
            string line = Head + ";" + Num(Best) + ";" + Num(BestHalf) + ";end";
            if (store == null || line == saved) return;
            saved = line;
            try { store.Save(File, line); }
            catch (Exception ex) { log("sprint not saved: " + ex.GetType().Name); }
        }
    }
}
