// The times from 60 to 100 and from 80 to 120 km/h (docs/65 §2.12): how the car pulls when it is already rolling, as for overtaking. Starts by itself when the car gets faster than 60 or 80, and
// keeps the best times. Pure logic, C# 2.0.
using System;
using Media.Core;

namespace Drive.Core
{
    public sealed class PullTimer
    {
        public const string File = "Pulls.txt";
        /// <summary>P1, up to 0.9.1: with the old speed, as in SprintTimer.</summary>
        const string Head = "P2";
        /// <summary>Longer is no pull, only driving.</summary>
        public const int LimitMs = 30000;
        public static readonly int[] From = { 60, 80 }, To = { 100, 120 };

        private readonly ITextStore store;
        private readonly LogLine log;
        private readonly long[] start = new long[2];
        private readonly bool[] runs = new bool[2];
        private long at = long.MinValue;
        private double speed, top;
        private string saved = "";

        /// <summary>Seconds, by From and To; NaN: none.</summary>
        public readonly double[] Last = { double.NaN, double.NaN }, Best = { double.NaN, double.NaN };
        /// <summary>The one to look at: the one that began first of those that go on, else the last one that was finished; -1: none yet.</summary>
        public int Shown = -1;

        public PullTimer(ITextStore store, LogLine log)
        {
            this.store = store; this.log = log;
            if (store == null) return;
            try
            {
                string[] l = store.Load(File);
                string[] p = l == null || l.Length == 0 ? new string[0] : l[l.Length - 1].Split(';');
                if (p.Length == 4 && p[0] == Head && p[3] == "end") { Best[0] = SprintTimer.Num(p[1]); Best[1] = SprintTimer.Num(p[2]); saved = l[l.Length - 1]; }
            }
            catch (Exception ex) { Best[0] = Best[1] = double.NaN; log("pulls not read: " + ex.GetType().Name); }
        }

        public bool Running { get { return runs[0] || runs[1]; } }

        /// <summary>Nothing was read for a while: what goes on is lost.</summary>
        public void Break() { runs[0] = runs[1] = false; at = long.MinValue; }

        /// <summary>The best times are forgotten.</summary>
        public void Forget()
        {
            Break();
            for (int i = 0; i < 2; i++) Last[i] = Best[i] = double.NaN;
            Shown = -1;
            Save();
        }

        /// <summary>Seconds since the one that is Shown began; NaN: it does not go on.</summary>
        public double Elapsed(long ms) { return Shown >= 0 && runs[Shown] ? (ms - start[Shown]) / 1000.0 : double.NaN; }

        public void Add(long ms, double kmh)
        {
            if (double.IsNaN(kmh)) return;                       // a single missing value; many of them are a gap
            bool gap = at == long.MinValue || ms - at > SprintTimer.GapMs;
            long before = at;
            double was = speed;
            at = ms; speed = kmh;
            if (gap) { runs[0] = runs[1] = false; top = kmh; return; }
            if (kmh < top - SprintTimer.Lost) { runs[0] = runs[1] = false; top = kmh; }
            else top = Math.Max(top, kmh);
            for (int i = 0; i < 2; i++)
            {
                if (was < From[i] && kmh >= From[i]) { runs[i] = true; start[i] = Cross(before, was, ms, kmh, From[i]); }
                if (runs[i] && (kmh < From[i] || ms - start[i] > LimitMs)) runs[i] = false;
                if (!runs[i] || kmh < To[i]) continue;
                runs[i] = false;
                Last[i] = (Cross(before, was, ms, kmh, To[i]) - start[i]) / 1000.0;
                Best[i] = double.IsNaN(Best[i]) ? Last[i] : Math.Min(Best[i], Last[i]);
                Shown = i;
                log(From[i].ToString() + "-" + To[i].ToString() + " in " + SprintTimer.Num(Last[i]));
                Save();
            }
            if (runs[0] || runs[1]) Shown = runs[0] ? 0 : 1;
            else if (Shown >= 0 && double.IsNaN(Last[Shown])) Shown = double.IsNaN(Last[1 - Shown]) ? -1 : 1 - Shown;       // it was not finished
        }

        private static long Cross(long t0, double v0, long t1, double v1, double level) { return t0 + (long)Math.Round((t1 - t0) * (level - v0) / (v1 - v0)); }

        private void Save()
        {
            string line = Head + ";" + SprintTimer.Num(Best[0]) + ";" + SprintTimer.Num(Best[1]) + ";end";
            if (store == null || line == saved) return;
            saved = line;
            try { store.Save(File, line); }
            catch (Exception ex) { log("pulls not saved: " + ex.GetType().Name); }
        }
    }
}
