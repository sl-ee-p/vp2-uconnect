// MediaSession: engine turns that survive anything a turn throws (docs/59 §8). No threads and no windows: Worker.cs runs it
// on the unit, the soak tests run it on a virtual clock.
using System;
using Media.Core;
using NavLink.Core;

namespace Vp2Media
{
    public sealed class MediaSession
    {
        public const int MaxFailures = 3, BackoffMs = 2000;

        private readonly Wiring wiring;
        private readonly LogLine log;
        private readonly MonoClock clock = new MonoClock();
        private MediaEngine engine;
        private int failures;
        private bool back;                   // the screen may show Opening's picture: the next turn's replaces it, changed or not

        public MediaSession(Wiring wiring, LogLine log) : this(wiring, log, null) { }

        /// <summary>songs: where the last song is kept; null: only while the app runs.</summary>
        public MediaSession(Wiring wiring, LogLine log, ISongStore songs)
        {
            this.wiring = wiring;
            this.log = log;
            last = new LastSong(songs, log);
        }

        private readonly LastSong last;
        public LastSong Last { get { return last; } }

        private readonly CommandQueue commands = new CommandQueue();
        public CommandQueue Commands { get { return commands; } }

        /// <summary>Never null: a first turn that fails must leave something to draw.</summary>
        public ScreenFrame Frame = Waiting(DateTime.Now);
        public MediaEngine Engine { get { return engine; } }
        /// <summary>Opening goes to Bluetooth by itself (the rehearsal turns it off where it would be in the way).</summary>
        public bool BluetoothFirst = true;
        public int Restarts;
        public int Failures { get { return failures; } }

        public void Open()
        {
            last.Load();
            engine = wiring.Open(last);
            engine.Context.Language = Lang.It;
            engine.Context.ControlsEnabled = Wiring.ControlsEnabled;
            engine.Context.CommandKinds = Wiring.CommandKinds;
            engine.Polled = new AfterPoll(Polled);
            engine.GoToBluetooth = BluetoothFirst && (engine.Context.Allowed & CommandKind.Source) != 0;
            commands.Clear();
            failures = 0;
        }

        /// <summary>The screen is back; nothing was asked of the unit for awayMs.</summary>
        public void Resume(int awayMs, int tick)
        {
            commands.Clear();
            back = true;
            if (engine != null) engine.Resume(awayMs, clock.Read(tick));
        }

        /// <summary>Another screen has the focus; the unit may be switched off before ours comes back.</summary>
        public void Left(int tick) { last.Save(clock.Read(tick), true); }

        /// <summary>GUI thread, while nothing is read: the picture to open with. f, the last one, with the clock and theme of now; when the app
        /// is opened anew, the last song instead of a message from back then, as it goes to Bluetooth. null: f is right as it is.</summary>
        public ScreenFrame Opening(ScreenFrame f, bool anew, DateTime local)
        {
            MediaModel w = Waiting(local).Media, m = null;
            if (anew && (f.Media.Kind != Media.Core.MediaScreen.Track || f.Media.Recalled)) m = last.Picture(w, Lang.It);
            if (m == null)
            {
                if (f.Radio != null) return null;
                m = f.Media.Copy();
                m.Clock = w.Clock;
                m.Night = w.Night;
            }
            return f.Radio == null && MediaDisplay.Key(m) == MediaDisplay.Key(f.Media) ? null : new ScreenFrame(m, null);
        }

        /// <summary>One turn; returns how long to sleep. changed: Frame is new.</summary>
        public int Turn(int tick, DateTime local, out bool changed)
        {
            changed = false;
            long now = turnAt = clock.Read(tick);
            try
            {
                if (engine == null) Open();
                Send(tick, now);
                changed = engine.Step(now, local);
                if (changed || failures > 0 || back) { Frame = engine.Frame; changed = true; }
                failures = 0;
                back = false;
                last.Save(now, false);
                return engine.SleepMs(now);
            }
            catch (Exception ex)
            {
                failures++;
                try { log("turn failed: " + ex.GetType().Name + ": " + ex.Message); } catch (Exception) { }
                if (failures < MaxFailures) return MediaEngine.PollMs;
                // Something in the engine's state keeps failing: say so on the screen and start afresh.
                Frame = Unavailable(local);
                changed = true;
                Close();
                Restarts++;
                return BackoffMs;
            }
        }

        /// <summary>Waiting commands, one after the other, then a read at once to see their effect.</summary>
        private void Send(int tick, long now)
        {
            for (Command c = commands.Take(engine.Playing, engine.Context.Allowed, tick); c != null; c = commands.Take(engine.Playing, engine.Context.Allowed, tick))
                Send(c, now);
        }

        private long turnAt;

        /// <summary>Bluetooth first, as it needs up to 3 s to start; then the registrations (180 ms each on the unit).</summary>
        private void Polled()
        {
            if (engine.TakeBluetooth()) Send(new Command(AppCommand.Bluetooth, 0), turnAt);
            wiring.Register();
        }

        private void Send(Command c, long now)
        {
            bool ok = wiring.Send(c);
            log("command " + c.ToString() + (ok ? " sent" : " refused " + wiring.CommandError));
            if (ok && c.What == AppCommand.Bluetooth) engine.BluetoothAsked(now);
            if (ok && (c.What == AppCommand.Next || c.What == AppCommand.Previous)) engine.Skipped(c.What == AppCommand.Previous, now);
            engine.Hurry(now);
        }

        public void Close()
        {
            engine = null;
            failures = 0;
            last.Save(turnAt, true);
            try { wiring.Close(); }
            catch (Exception ex) { try { log("close: " + ex.GetType().Name + ": " + ex.Message); } catch (Exception) { } }
        }

        /// <summary>"Service not available", with the hint that the MEDIA key leads to the factory screen.</summary>
        public static ScreenFrame Unavailable(DateTime local)
        {
            MediaReading r = new MediaReading();
            r.ServiceOk = false;
            MediaContext c = new MediaContext();
            c.Language = Lang.It;
            c.Clock = local.ToString("HH:mm");
            c.Night = SunClock.IsNight(local);
            return new ScreenFrame(MediaDisplay.Build(r, c), null);
        }

        /// <summary>"Reading…": what the app shows until its first poll.</summary>
        public static ScreenFrame Waiting(DateTime local)
        {
            MediaContext c = new MediaContext();
            c.Language = Lang.It;
            c.Clock = local.ToString("HH:mm");
            c.Night = SunClock.IsNight(local);
            return new ScreenFrame(MediaDisplay.Build(null, c), null);
        }
    }
}
