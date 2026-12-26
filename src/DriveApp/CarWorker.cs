// Reads the car on its own thread while our screen is seen, and publishes the latest picture. No Continental.GUI here, so that the rehearsal can
// run it with real threads.
using System;
using System.Threading;
using Drive.Core;
using Media.Core;
using NavLink.Core;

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

        public CarWorker(ICarSource car, CarScale scale, Lang lang, LogLine log)
        {
            this.lang = lang;
            this.log = log;
            simulated = car as SimulatedCar;
            engine = new DriveEngine(car, scale, lang, log);
            model = engine.Model;
        }

        public DriveModel Model { get { return model; } }
        public void ResetPeaks() { engine.ResetPeaks(); }

        /// <summary>GUI thread: our picture is being painted. The unit says "activated" to an app that nobody has opened (docs/59), so this counts.</summary>
        public void Seen()
        {
            if (on) return;
            resumed = true;
            doneAt = Environment.TickCount;
            on = true;
            if (thread == null)
            {
                thread = new Thread(new ThreadStart(Run));
                thread.IsBackground = true;
                thread.Start();
            }
            wake.Set();
        }

        /// <summary>GUI thread: another screen has the focus. Nothing is read any more.</summary>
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
            model = DriveEngine.Empty(local, lang);
            return true;
        }

        private void Run()
        {
            while (!stop)
            {
                if (!on)
                {
                    if (reads.Count > 0) { log("readings " + reads.Count.ToString() + ", " + reads.ToString() + " ms (mean/max)"); reads.Reset(); }
                    wake.WaitOne();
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
        }
    }
}
