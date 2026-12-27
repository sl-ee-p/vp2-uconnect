// Reads the car on its own thread while our screen is seen, and publishes the latest picture. While another app is on the screen it reads on slowly
// for the trip, if it was told to (KeepWatching). No Continental.GUI here, so that the rehearsal can
// run it with real threads.
using System;
using System.Threading;
using Drive.Core;
using Media.Core;
using NavLink.Core;
using Vp2Common;

namespace Vp2DriveApp
{
    public sealed class CarWorker
    {
        /// <summary>No reading for so long: the old values must not stay on the screen as if they were true.</summary>
        public const int StaleMs = 1500;

        private readonly DriveEngine engine;
        private readonly SimulatedCar simulated;       // null: the real car
        private readonly LogLine log;
        private readonly Lang lang;
        private readonly MonoClock clock = new MonoClock();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Meter reads = new Meter();
        private Thread thread;
        private volatile bool on, stop, resumed;
        private volatile int doneAt;
        private volatile DriveModel model;

        /// <summary>Raised on the worker's thread: Model is new.</summary>
        public event EventHandler Changed;

        public CarWorker(ICarSource car, CarScale scale, Lang lang, LogLine log) : this(car, scale, lang, log, null) { }

        /// <summary>store: where trips and best times are kept; null: only while the app runs.</summary>
        public CarWorker(ICarSource car, CarScale scale, Lang lang, LogLine log, ITextStore store)
        {
            this.lang = lang;
            this.log = log;
            simulated = car as SimulatedCar;
            engine = new DriveEngine(car, scale, lang, log, store);
            model = engine.Model;
        }

        public DriveModel Model { get { return model; } }
        public void StartAgain() { engine.StartAgain(); wake.Set(); }
        public void Turn(bool back) { engine.Turn(back); wake.Set(); }

        /// <summary>A unit that has just been switched on is left alone for so long (its own start takes about 40 s, docs/65 §4), unless our screen is opened.</summary>
        public const int LeaveAloneMs = 90000;
        private bool watching;
        private int watchFrom;

        /// <summary>Once, at the start: the trip counts also while another app is on the screen. fromUptimeMs: LeaveAloneMs.</summary>
        public void KeepWatching(int fromUptimeMs)
        {
            watching = true;
            watchFrom = fromUptimeMs;
            Begin();
        }

        private void Begin()
        {
            if (thread != null) return;
            thread = new Thread(new ThreadStart(Run));
            thread.IsBackground = true;
            thread.Start();
        }

        /// <summary>GUI thread: our picture is being painted. The unit says "activated" to an app that nobody has opened (docs/59), so this counts.</summary>
        public void Seen()
        {
            if (on) return;
            resumed = true;
            doneAt = Environment.TickCount;
            on = true;
            Begin();
            wake.Set();
        }

        /// <summary>GUI thread: another screen has the focus. Nothing is read any more, except for the trip (KeepWatching).</summary>
        public void Pause() { on = false; }

        public void Stop()
        {
            stop = true;
            on = false;
            wake.Set();
            if (thread != null) thread.Join(2000);
        }

        /// <summary>GUI thread, every tick. True: readings have stopped coming (a call that hangs), and the values are gone from the screen.</summary>
        public bool Check(int tick, DateTime local)
        {
            if (!on || unchecked(tick - doneAt) < StaleMs) return false;
            log("the car does not answer");
            model = DriveEngine.Empty(local, lang, engine.Page);
            return true;
        }

        private void Run()
        {
            while (!stop)
            {
                if (!on)
                {
                    if (reads.Count > 0) { log("readings " + reads.Count.ToString() + ", " + reads.ToString() + " ms (mean/max)"); reads.Reset(); }
                    if (!watching) { wake.WaitOne(); continue; }
                    uint up = unchecked((uint)Environment.TickCount);
                    int sleep = up < (uint)watchFrom ? (int)((uint)watchFrom - up) : DriveEngine.RestMs;
                    if (up >= (uint)watchFrom)
                    {
                        try { sleep = engine.Watch(clock.Read(Environment.TickCount), DateTime.Now); }
                        catch (Exception ex) { log("watch: " + ex.GetType().Name + ": " + ex.Message); }
                    }
                    wake.WaitOne(sleep, false);
                    continue;
                }
                int t0 = Environment.TickCount;
                try
                {
                    if (resumed) { resumed = false; engine.Resume(); }
                    long now = clock.Read(t0);
                    if (simulated != null) simulated.Now = now;
                    bool changed = engine.Step(now, DateTime.Now);
                    reads.Add(unchecked(Environment.TickCount - t0));
                    doneAt = Environment.TickCount;
                    if (changed) { model = engine.Model; EventHandler h = Changed; if (h != null) h(this, EventArgs.Empty); }
                }
                catch (Exception ex) { log("turn: " + ex.GetType().Name + ": " + ex.Message); }
                wake.WaitOne(Math.Max(20, DriveEngine.SampleMs - unchecked(Environment.TickCount - t0)), false);
            }
            engine.Flush(clock.Read(Environment.TickCount));
        }
    }
}
