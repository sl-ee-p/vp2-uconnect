// Car: READ-ONLY probe of the car's signals (Windows CE 6.0, .NET CF 3.5, C# 2.0). Plan: docs/65 D1-D4.
//
//   Car.exe OUT_DIR @CAR.TXT        one step per line
//     net               opens the factory's signal library and asks which car network the unit is on
//     read:N[,N...]     the last value of each signal once (numbers: tools/car_signals.py)
//     rec:S:MS:N[,N...] the same every MS ms for S seconds (at most 5400), as lines of OUT_DIR\CAR_REC.TXT
//     wait:MS
//
// Uses three calls of Continental.VehicleEnvironment.VehicleSignal: InitCanNetwork, GetActualCANNetworkID and
// GetDirectCanSigValueBySigId. The library can also send to the car (SetSignalValue, ConfirmSignalGroup): never used here,
// tools/tests/test_car_probe.py checks the compiled program for it. Nothing is registered, so nothing stays behind.
// Signal numbers mean something else on another network: without NetIdFgaClassB (the Giulietta's) nothing is read.
// Log OUT_DIR\CAR_LOG.TXT, "> " before the first call of each kind. Arms src/Common/Watchdog.cs.
using System;
using System.IO;
using System.Text;
using System.Threading;
using Continental.VehicleEnvironment;

namespace Vp2Car
{
    public static class Car
    {
        const uint MinUptimeMs = 180000;
        const int LastSignal = 369;          // last receive signal of VecAccRxNetClassBSignalId
        const int MaxSeconds = 5400;
        const int WriteEveryMs = 2000;       // the recording reaches the stick at least this often

        static string dir;
        static int fails;
        static VehicleSignal car;
        static bool classB;

#if FAKE_WIN
        static uint Uptime()
        {
            string v = Environment.GetEnvironmentVariable("FAKE_UPTIME_MS");
            return v == null || v.Length == 0 ? 3600000 : uint.Parse(v);
        }
#else
        static uint Uptime() { return unchecked((uint)Environment.TickCount); }
#endif

        static void Append(string file, string s)
        {
            try
            {
                using (StreamWriter w = new StreamWriter(Path.Combine(dir, file), true)) w.Write(s);
            }
            catch (Exception) { }
        }

        static void Log(string s) { Append("CAR_LOG.TXT", DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s + "\r\n"); }

        static int Since(int t0) { return unchecked(Environment.TickCount - t0); }

        static void Net()
        {
            if (car == null) car = new VehicleSignal();
            Log("> InitCanNetwork");
            int t0 = Environment.TickCount;
            byte ready = car.InitCanNetwork();
            Log("InitCanNetwork (" + Since(t0) + " ms) = " + ready);
            Log("> GetActualCANNetworkID");
            VehicleSignalTypes.CANnetworkID id = car.GetActualCANNetworkID();
            classB = id == VehicleSignalTypes.CANnetworkID.NetIdFgaClassB;
            Log("network = " + id + " (" + (int)id + ")");
            if (!classB) { fails++; Log("not the Giulietta's network: no signal will be read"); }
        }

        /** The signal's last value, or null if the library has none. */
        static string Value(int n)
        {
            VehicleSignalTypes.Signal s = new VehicleSignalTypes.Signal();
            s.signal_Id = n;
            return car.GetDirectCanSigValueBySigId(out s) ? s.signal_value.ToString() : null;
        }

        static int[] Numbers(string list)
        {
            string[] parts = list.Split(',');
            int[] n = new int[parts.Length];
            for (int i = 0; i < n.Length; i++)
            {
                n[i] = int.Parse(parts[i]);
                if (n[i] < 0 || n[i] > LastSignal) throw new ArgumentException("signal " + n[i] + " is not a receive signal");
            }
            return n;
        }

        static bool Ready()
        {
            if (classB) return true;
            fails++;
            Log("nothing read: no net step before, or another network");
            return false;
        }

        static void Read(int[] signals)
        {
            foreach (int n in signals)
            {
                Log("> signal " + n);
                int t0 = Environment.TickCount;
                string v = Value(n);
                Log("signal " + n + " (" + Since(t0) + " ms) = " + (v == null ? "none" : v));
            }
        }

        static void Record(int seconds, int every, int[] signals)
        {
            if (seconds > MaxSeconds || seconds < 1 || every < 50) throw new ArgumentException("rec: 1.." + MaxSeconds + " s, 50 ms or more");
            StringBuilder b = new StringBuilder("ms");
            foreach (int n in signals) b.Append(' ').Append(n);
            b.Append("\r\n");
            Log("> recording");
            int t0 = Environment.TickCount, written = t0, rows = 0, longest = 0;
            while (Since(t0) < seconds * 1000)
            {
                int t = Environment.TickCount;
                b.Append(unchecked(t - t0));
                foreach (int n in signals) { string v = Value(n); b.Append(' ').Append(v == null ? "-" : v); }
                b.Append("\r\n");
                rows++;
                longest = Math.Max(longest, Since(t));
                if (Since(written) >= WriteEveryMs) { Append("CAR_REC.TXT", b.ToString()); b.Length = 0; written = Environment.TickCount; }
                int left = every - Since(t);
                if (left > 0) Thread.Sleep(left);
            }
            Append("CAR_REC.TXT", b.ToString());
            Log("recorded " + rows + " rows in " + Since(t0) + " ms, longest row " + longest + " ms");
        }

        static void Step(string st)
        {
            string[] p = st.Split(':');
            if (st == "net") Net();
            else if (p[0] == "wait" && p.Length == 2) Thread.Sleep(int.Parse(p[1]));
            else if (p[0] == "read" && p.Length == 2) { int[] n = Numbers(p[1]); if (Ready()) Read(n); }
            else if (p[0] == "rec" && p.Length == 4) { int[] n = Numbers(p[3]); if (Ready()) Record(int.Parse(p[1]), int.Parse(p[2]), n); }
            else { Log("unknown step"); fails++; }
        }

        /** The watchdog's time: every rec and wait of the list, and two minutes. */
        static int Seconds(string[] steps)
        {
            int s = 120;
            foreach (string st in steps)
            {
                string[] p = st.Trim().Split(':');
                try
                {
                    if (p[0] == "rec") s += Math.Min(int.Parse(p[1]), MaxSeconds);
                    else if (p[0] == "wait") s += int.Parse(p[1]) / 1000;
                }
                catch (Exception) { }     // the step itself reports it
            }
            return s;
        }

        public static int Main(string[] args)
        {
            if (args.Length != 2 || !args[1].StartsWith("@")) return 2;
            dir = args[0];
            string text;
            using (StreamReader r = new StreamReader(Path.Combine(dir, args[1].Substring(1)))) text = r.ReadToEnd();
            string[] steps = text.Split('\n');
            Log("start Car (read-only) " + text.Replace("\r", "").Replace("\n", " "));
            uint up = Uptime();
            if (up < MinUptimeMs)
            {
                // A reset re-runs the attached stick at boot (docs/56 §6): never call the factory SDK on a booting unit.
                Log("ABORT: uptime " + up / 1000 + " s < " + MinUptimeMs / 1000 + " s (boot re-run of the stick); nothing called");
                return 3;
            }
            Vp2Common.Watchdog.Arm(Seconds(steps), Log);
            for (int i = 0; i < steps.Length; i++)
            {
                string st = steps[i].Trim();
                if (st.Length == 0) continue;
                Log("== " + st);
                try { Step(st); }
                catch (Exception e) { fails++; Log(st + ": ERROR " + e.GetType().Name + ": " + e.Message); }
            }
            Log("end fails=" + fails);
            return fails == 0 ? 0 : 1;
        }
    }
}
