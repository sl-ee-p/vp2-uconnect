// CarWatch: the two signals of the car that the Media screen shows (media/core/Car.cs), READ-ONLY, on their own thread and only while the screen is seen. Apart from the media worker: a slow call
// of the factory's media service must not hold up the DNA pop-up. No Continental.GUI here, so that the rehearsal can run it with real threads.
using System;
using System.Threading;
using Media.Core;

namespace Vp2Media
{
    public sealed class CarWatch
    {
        /// <summary>No reading for so long: an old temperature must not stay on the screen as if it were true.</summary>
        public const int StaleMs = 3000;
        /// <summary>A unit that has just been switched on is left alone for so long: its own start takes about 40 s (docs/65 §4), and the music comes first.</summary>
        public const int LeaveAloneMs = 90000;

        private readonly CarGlancer car;
        private readonly SimulatedClock simulated;
        private readonly LogLine log;
        private readonly int fromUptimeMs;
        private readonly MonoClock clock = new MonoClock();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private Thread thread;
        private volatile bool on, stop, resumed;
        private volatile int doneAt;
        private volatile CarGlance glance = CarGlance.Nothing;

        /// <summary>A made-up car is told the time.</summary>
        public delegate void SimulatedClock(long ms);

        /// <summary>Raised on the reading thread: Glance is new.</summary>
        public event EventHandler Changed;

        /// <summary>simulated: null for the real car. fromUptimeMs: LeaveAloneMs.</summary>
        public CarWatch(ICarSource source, SimulatedClock simulated, int fromUptimeMs, LogLine log)
        {
            car = new CarGlancer(source, log);
            this.simulated = simulated;
            this.fromUptimeMs = fromUptimeMs;
            this.log = log;
        }

        public CarGlance Glance { get { return glance; } }

        /// <summary>GUI thread, every tick: true once the unit has had its time, so that the pictures of the pop-ups may be read too.</summary>
        public bool May(int tick) { return unchecked((uint)tick) >= (uint)fromUptimeMs; }

        /// <summary>GUI thread: our picture is being painted.</summary>
        public void Seen()
        {
            if (on || !May(Environment.TickCount)) return;
            resumed = true;
            doneAt = Environment.TickCount;
            on = true;
            wake.Set();
            if (thread != null) return;
            thread = new Thread(new ThreadStart(Run));
            thread.IsBackground = true;
            thread.Start();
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

        /// <summary>GUI thread, every tick: a call that hangs takes its values off the screen.</summary>
        public void Check(int tick)
        {
            if (!on || glance == CarGlance.Nothing || unchecked(tick - doneAt) < StaleMs) return;
            log("the car does not answer");
            glance = CarGlance.Nothing;
        }

        private void Run()
        {
            while (!stop)
            {
                if (!on) { wake.WaitOne(); continue; }
                int t0 = Environment.TickCount;
                try
                {
                    if (resumed) { resumed = false; car.Resume(); }
                    long now = clock.Read(t0);
                    if (simulated != null) simulated(now);
                    bool changed = car.Step(now);
                    doneAt = Environment.TickCount;
                    if (changed || glance != car.Glance) { glance = car.Glance; EventHandler h = Changed; if (h != null) h(this, EventArgs.Empty); }
                }
                catch (Exception ex) { log("car: " + ex.GetType().Name + ": " + ex.Message); }
                wake.WaitOne(Math.Max(20, CarGlancer.StepMs - unchecked(Environment.TickCount - t0)), false);
            }
        }
    }
}
