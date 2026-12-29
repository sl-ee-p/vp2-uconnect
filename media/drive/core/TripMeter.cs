// The trip page and the list of the last trips (docs/65 §2.10): distance, time, fuel and the highest values of one drive, added up from the same
// readings as the live page, also while another app is on the screen (CarWorker). Kept over a switch-off in two small files. Pure logic, C# 2.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using Media.Core;

namespace Drive.Core
{
    /// <summary>Small text files beside the EXE; null or an exception: nothing is kept.</summary>
    public interface ITextStore
    {
        /// <summary>The lines at the end of the file; null: there is none.</summary>
        string[] Load(string name);
        void Save(string name, string line);
        void Append(string name, string line);
    }

    public sealed class Trip
    {
        /// <summary>By the unit's clock; Known says whether it can be believed.</summary>
        public DateTime Start, End;
        public double Km, Seconds;
        /// <summary>NaN: never read.</summary>
        public double Litres = double.NaN, MaxSpeed = double.NaN, MaxBoost = double.NaN, MaxG = double.NaN;

        /// <summary>A shorter one is not worth keeping: moving the car.</summary>
        public const double WorthKm = 0.3;
        public bool Worth { get { return Km >= WorthKm; } }

        /// <summary>l/100 km; NaN on the first few hundred metres, where it says nothing.</summary>
        public double Average { get { return Worth ? Litres / Km * 100 : double.NaN; } }
        public double AverageSpeed { get { return Worth && Seconds > 0 ? Km / Seconds * 3600 : double.NaN; } }

        /// <summary>After switching on, the unit's clock says 2014 for a while (docs/59 §12).</summary>
        public static bool Known(DateTime t) { return t.Year >= 2025; }

        /// <summary>Old: written up to 0.9.1, when speeds and distances were OldShort too small. They are put right when they are read.</summary>
        const string Head = "T2", Old = "T1", Tail = "end", Time = "yyyy-MM-dd HH:mm:ss";
        const double OldShort = 1.0165;

        public string Line()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return string.Join(";", new string[] { Head, Start.ToString(Time, c), End.ToString(Time, c), Km.ToString("F3", c), Seconds.ToString("F0", c), Num(Litres, "F4"), Num(MaxSpeed, "F1"),
                Num(MaxBoost, "F2"), Num(MaxG, "F2"), Tail });
        }

        static string Num(double v, string f) { return double.IsNaN(v) ? "-" : v.ToString(f, CultureInfo.InvariantCulture); }
        static double Num(string s) { return s == "-" ? double.NaN : double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }

        /// <summary>null: not a whole line (cut off when the power went).</summary>
        public static Trip Of(string line)
        {
            string[] p = line == null ? new string[0] : line.Split(';');
            if (p.Length != 10 || (p[0] != Head && p[0] != Old) || p[9] != Tail) return null;
            try
            {
                Trip t = new Trip();
                t.Start = DateTime.ParseExact(p[1], Time, CultureInfo.InvariantCulture);
                t.End = DateTime.ParseExact(p[2], Time, CultureInfo.InvariantCulture);
                t.Km = Num(p[3]); t.Seconds = Num(p[4]); t.Litres = Num(p[5]); t.MaxSpeed = Num(p[6]); t.MaxBoost = Num(p[7]); t.MaxG = Num(p[8]);
                if (p[0] == Old) { t.Km *= OldShort; t.MaxSpeed *= OldShort; }
                return t.Km >= 0 && t.Seconds >= 0 ? t : null;
            }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
        }
    }

    public sealed class TripMeter
    {
        /// <summary>Engine off and standing for so long: the next start is another trip. A short stop, or Start&Stop at a light, is not.</summary>
        public const int PauseMs = 10 * 60000;
        /// <summary>Between two readings further apart nothing is added.</summary>
        public const int GapMs = 5000;
        public const int SaveMs = 60000, Listed = 5;
        public const string NowFile = "TripNow.txt", PastFile = "Trips.txt";

        private readonly ITextStore store;
        private readonly LogLine log;
        private readonly List<Trip> past = new List<Trip>();     // the newest last
        private Trip trip;
        private bool restored;               // from the file: whether it goes on is decided at the first sign of life
        private bool has, dirty;             // has: there is a reading before
        private bool ran;                    // the engine did, at that reading
        private long at, aliveAt, savedAt;
        private double speed, fuel;

        public TripMeter(ITextStore store, LogLine log)
        {
            this.store = store; this.log = log;
            if (store == null) return;
            try
            {
                string[] l = store.Load(PastFile);
                for (int i = 0; l != null && i < l.Length; i++) Keep(Trip.Of(l[i]));
                l = store.Load(NowFile);
                trip = l == null || l.Length == 0 ? null : Trip.Of(l[l.Length - 1]);
                restored = trip != null;
            }
            catch (Exception ex) { log("trips not read: " + ex.GetType().Name); }
        }

        /// <summary>The one that is running, or the last one; null: none yet.</summary>
        public Trip Now { get { return trip; } }

        /// <summary>The newest first, the running one among them.</summary>
        public List<Trip> Last()
        {
            List<Trip> l = new List<Trip>();
            if (trip != null && trip.Worth) l.Add(trip);
            for (int i = past.Count - 1; i >= 0 && l.Count < Listed; i--) if (!Same(past[i], trip)) l.Add(past[i]);
            return l;
        }

        private static bool Same(Trip a, Trip b) { return a != null && b != null && a.Line() == b.Line(); }

        private void Keep(Trip t)
        {
            if (t == null) return;
            past.Add(t);
            if (past.Count > Listed + 1) past.RemoveAt(0);
        }

        /// <summary>One reading; NaN: that signal was not there.</summary>
        public void Add(long ms, DateTime local, double kmh, double revs, double litresPerHour, double boost, double g)
        {
            if (double.IsNaN(kmh)) { has = ran = false; return; }
            bool alive = kmh > 0 || revs > 0;
            if (alive)
            {
                if (trip != null && Over(ms, local)) Close();
                if (trip == null) { trip = new Trip(); trip.Start = local; aliveAt = ms; savedAt = ms; has = false; }
                if (restored) { restored = false; aliveAt = ms; savedAt = ms; }
                if (ran) trip.Seconds += (ms - aliveAt) / 1000.0;             // a stop with the engine off is not driving time: the car's trip computer stands still too (docs/65 §2.13)
                aliveAt = ms;
                if (Trip.Known(local) && !Trip.Known(trip.Start)) trip.Start = local.AddSeconds(-trip.Seconds);
                trip.End = local;
                dirty = true;
            }
            if (trip != null && !restored)
            {
                if (has && ms - at <= GapMs)
                {
                    double h = (ms - at) / 3600000.0;
                    trip.Km += (speed + kmh) / 2 * h;
                    if (!double.IsNaN(fuel) && !double.IsNaN(litresPerHour)) trip.Litres = (double.IsNaN(trip.Litres) ? 0 : trip.Litres) + (fuel + litresPerHour) / 2 * h;
                }
                if (alive)
                {
                    trip.MaxSpeed = Higher(trip.MaxSpeed, kmh);
                    trip.MaxBoost = Higher(trip.MaxBoost, boost);
                    trip.MaxG = Higher(trip.MaxG, g);
                }
            }
            has = true; ran = alive; at = ms; speed = kmh; fuel = litresPerHour;
            if (dirty && (ms - savedAt >= SaveMs || (!alive && ms - aliveAt >= 2000))) Save(ms);
        }

        /// <summary>Is this start another trip than the one there is?</summary>
        private bool Over(long ms, DateTime local)
        {
            if (!restored) return ms - aliveAt >= PauseMs;
            if (!Trip.Known(local) || !Trip.Known(trip.End)) return true;
            double away = (local - trip.End).TotalMilliseconds;
            return away < -60000 || away >= PauseMs;
        }

        /// <summary>The driver starts a new trip by hand.</summary>
        public void StartAgain() { Close(); }

        private void Close()
        {
            if (trip == null) return;
            // The same trip is there already if the power went between the two files.
            bool there = past.Count > 0 && Same(past[past.Count - 1], trip);
            try
            {
                if (trip.Worth && !there) { Keep(trip); if (store != null) store.Append(PastFile, trip.Line()); }
                if (store != null) store.Save(NowFile, "");
            }
            catch (Exception ex) { log("trip not kept: " + ex.GetType().Name); }
            trip = null;
            restored = dirty = has = ran = false;
        }

        /// <summary>Before the app ends.</summary>
        public void Flush(long ms) { if (dirty) Save(ms); }

        private void Save(long ms)
        {
            savedAt = ms;
            dirty = false;
            try { if (store != null) store.Save(NowFile, trip.Line()); }
            catch (Exception ex) { log("trip not saved: " + ex.GetType().Name); }
        }

        internal static double Higher(double most, double v) { return double.IsNaN(v) ? most : double.IsNaN(most) ? v : Math.Max(most, v); }
    }
}
