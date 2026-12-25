// MediaWorker: runs a MediaSession on a background thread while the screen is active and publishes its latest frame
// (docs/59 §8). Every factory call happens on this thread, one thread at a time: after a quick close and reopen the new
// thread waits until the old one has left the SDK. No Continental.GUI here, so the rehearsal can run it with real threads.
using System;
using System.Threading;
using Media.Core;

namespace Vp2Media
{
    public sealed class MediaWorker
    {
        private readonly object gate = new object(), sdk = new object();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Heartbeat heart = new Heartbeat();
        private readonly Wiring wiring;
        private readonly MediaSession session;
        private readonly LogLine log;
        private ScreenFrame frame = MediaSession.Waiting(DateTime.Now);
        private Thread thread;
        private int version;
        private volatile int generation;
        private volatile bool running;
        private volatile bool stalled;
        public const int LeaveMs = 1000;
        private bool leaving;          // GUI thread only
        private int leftAt;

        public MediaWorker(IntPtr window, LogLine log, IImageDecoder decoder)
        {
            this.log = log;
            wiring = new Wiring(window, log, decoder);
            session = new MediaSession(wiring, log);
        }

        /// <summary>The app's window, as soon as it exists.</summary>
        public void Attach(IntPtr window) { wiring.Attach(window); wake.Set(); }

        /// <summary>A new picture is ready. Raised on the worker's thread, now and then on the GUI thread.</summary>
        public event EventHandler Changed;

        public ArtStore Covers { get { return wiring.Covers; } }

        public int Version { get { lock (gate) { return version; } } }

        public ScreenFrame Frame { get { lock (gate) { return frame; } } }

        public void Start()
        {
            leaving = false;
            if (running) return;
            running = true;
            int gen = ++generation;
            log("worker start gen=" + gen.ToString());
            Publish(gen, MediaSession.Waiting(DateTime.Now));
            stalled = false;
            heart.Beat(Environment.TickCount);
            thread = new Thread(new ThreadStart(new Loop(this, gen).Run));
            thread.IsBackground = true;
            thread.Start();
        }

        public void Stop(string why)
        {
            if (!running) return;
            running = false;
            generation++;
            heart.Stop();
            wake.Set();
            log("worker stop (" + why + ")");
        }

        /// <summary>The screen went away. The unit takes the focus and gives it back within 0.1 s while it opens the app, and stopping
        /// and starting again cost 2 s there (2026-12-25): so stop only if it stays away (Check).</summary>
        public void StopSoon(int tick) { leaving = running; leftAt = tick; }

        /// <summary>Before the process ends: let a running factory call return, so it does not die inside the SDK (docs/58).</summary>
        public bool Join(int ms)
        {
            if (thread == null || thread.Join(ms)) return true;
            log("worker still inside a call after " + ms.ToString() + " ms");
            return false;
        }

        /// <summary>GUI thread: a factory SDK message for our window. True: the screen may change any moment.</summary>
        public bool OnMessage(int msg)
        {
            if (!wiring.Events.Post(msg)) return false;
            wake.Set();
            return true;
        }

        /// <summary>GUI thread: a tap or a key. False: refused (always, while the controls are off).</summary>
        public bool Post(Command c)
        {
            ScreenFrame f = Frame;
            if (c.What == AppCommand.None || !running) return false;
            if (!session.Commands.Post(c, f.Radio != null ? MediaSource.Radio : f.Media.Source, Environment.TickCount)) return false;
            wake.Set();
            return true;
        }

        /// <summary>GUI thread, every timer tick: when a factory call hangs, show that instead of an old song.</summary>
        public void Check(int tick)
        {
            if (leaving && unchecked(tick - leftAt) >= LeaveMs) { leaving = false; Stop("deactivated"); }
            if (!running || stalled || !heart.Stalled(tick)) return;
            stalled = true;
            log("worker stalled: no turn for " + Heartbeat.StallMs.ToString() + " ms");
            Publish(generation, MediaSession.Unavailable(DateTime.Now));
        }

        private void Publish(int gen, ScreenFrame f)
        {
            lock (gate)
            {
                if (gen != generation) return;
                frame = f;
                version++;
            }
            EventHandler h = Changed;
            if (h != null) h(this, EventArgs.Empty);
        }

        private bool Mine(int gen) { return running && gen == generation; }

        private sealed class Loop
        {
            private readonly MediaWorker w;
            private readonly int gen;
            public Loop(MediaWorker w, int gen) { this.w = w; this.gen = gen; }
            public void Run() { w.Run(gen); }
        }

        private void Run(int gen)
        {
            int turns = 0, begun = Environment.TickCount;
            Meter busy = new Meter();
            Meter first = new Meter();
            try
            {
                lock (sdk)
                {
                    try
                    {
                        if (Mine(gen)) session.Open();
                        while (Mine(gen))
                        {
                            bool changed;
                            int t0 = Environment.TickCount;
                            int sleep = session.Turn(t0, DateTime.Now, out changed);
                            (turns++ == 0 ? first : busy).Add(unchecked(Environment.TickCount - t0));
                            if (!Mine(gen)) break;
                            heart.Beat(Environment.TickCount);
                            if (changed || stalled) { stalled = false; Publish(gen, session.Frame); }
                            wake.WaitOne(sleep, false);
                        }
                    }
                    finally { session.Close(); }
                }
            }
            catch (Exception ex) { log("worker died: " + ex.GetType().Name + ": " + ex.Message); }
            finally
            {
                log("worker end gen=" + gen.ToString() + " turns=" + turns.ToString() + " in " + (unchecked(Environment.TickCount - begun) / 1000).ToString()
                    + " s; first " + first.ToString() + ", then " + busy.ToString() + " ms");
                if (gen == generation) { running = false; heart.Stop(); }   // Start may begin a new one
            }
        }
    }
}
