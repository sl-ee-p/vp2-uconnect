// The trace file and the exception guards of our standalone apps: VP2Media and VP2Drive (src/DriveApp).
using System;
using System.IO;
using Media.Core;

namespace Vp2Media
{
    /// <summary>Exception guards for HMI-thread callbacks: log and carry on, never throw into the GUI framework.</summary>
    internal static class Guard
    {
        public static EventHandler Timer(string where, EventHandler inner) { return new EventHandler(new G(where, inner).Invoke); }

        public static EventHandler<T> Event<T>(string where, EventHandler<T> inner) where T : EventArgs
        {
            return new EventHandler<T>(new GT<T>(where, inner).Invoke);
        }

        private sealed class G
        {
            private readonly string where; private readonly EventHandler inner;
            public G(string where, EventHandler inner) { this.where = where; this.inner = inner; }
            public void Invoke(object s, EventArgs e) { try { inner(s, e); } catch (Exception ex) { AppTrace.Fail(where, ex); } }
        }

        private sealed class GT<T> where T : EventArgs
        {
            private readonly string where; private readonly EventHandler<T> inner;
            public GT(string where, EventHandler<T> inner) { this.where = where; this.inner = inner; }
            public void Invoke(object s, T e) { try { inner(s, e); } catch (Exception ex) { AppTrace.Fail(where, ex); } }
        }
    }

    /// <summary>Line log with time stamps; in app mode capped at 32 KB with one .prev generation, and written in batches (LineBuffer).</summary>
    internal static class AppTrace
    {
        private const long MaxBytes = 32 * 1024;
        private static readonly object gate = new object();
        private static string path;
        private static bool app;
        private static readonly LogGate repeats = new LogGate();
        private static readonly LineBuffer waiting = new LineBuffer();

        public static void Open(string p, bool isApp) { path = p; app = isApp; }

        public static void Write(string s)
        {
            if (path == null) return;
            lock (gate)
            {
                int now = Environment.TickCount;
                s = repeats.Pass(s, now);
                if (s == null) return;
                if (waiting.Add(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s, now) || !app) Flush();      // the stick probe: every line at once
            }
        }

        /// <summary>GUI timer.</summary>
        public static void Idle(int tick) { lock (gate) { if (waiting.Due(tick)) Flush(); } }

        /// <summary>The process ends, or something went wrong.</summary>
        public static void Now() { lock (gate) { Flush(); } }

        private static void Flush()
        {
            string[] lines = waiting.Take();
            if (lines.Length == 0) return;
            try
            {
                if (app && File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                {
                    string prev = path + ".prev";
                    if (File.Exists(prev)) File.Delete(prev);
                    File.Move(path, prev);
                }
                using (StreamWriter w = new StreamWriter(path, true))
                    for (int i = 0; i < lines.Length; i++) w.WriteLine(lines[i]);
            }
            catch (Exception) { }
        }

        public static void Fail(string where, Exception ex) { Write("FAIL " + where + ": " + ex.GetType().Name + ": " + ex.Message); Now(); }
    }
}
