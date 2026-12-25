// Fake window/message layer for the off-car rehearsal (docs/58 §5): Svc.cs built with -define:FAKE_WIN uses this instead
// of coredll's CreateWindowExW/PeekMessageW, and the fake SDK assemblies post their WM_* notifications here, the way the
// native SDK posts to a registered client window on the unit.
//
// Two ways to drive the fakes:
//   - environment variables and real time (test_svc_probe.py, single-shot drivers): the default;
//   - World.On = true: one scripted unit whose state the test sets directly, on a virtual clock (FakeClock.Advance), with
//     messages that can be late, doubled or out of order (FakeWin.Chaos*). Hours of driving run in seconds
//     (src/MediaApp/rehearsal/).
using System;
using System.Collections.Generic;
using System.Threading;

namespace Vp2Fake
{
    /** Real time, or a virtual clock with its own timers once Manual is set (single-threaded then). */
    public static class FakeClock
    {
        sealed class Timer { public int Due, Period; public Func<bool> Stop; public Action Tick; }

        public static bool Manual;
        static int now;
        static readonly List<Timer> timers = new List<Timer>();

        public static int Now { get { return Manual ? now : Environment.TickCount; } }

        public static void Reset(int start) { Manual = true; now = start; timers.Clear(); }

        internal static void Add(int delay, int period, Func<bool> stop, Action tick)
        {
            Timer t = new Timer(); t.Due = unchecked(now + delay); t.Period = period; t.Stop = stop; t.Tick = tick;
            timers.Add(t);
        }

        /** Once, after ms (virtual clock only). */
        public static void After(int ms, Action tick) { Add(ms, 0, null, tick); }

        public static int Timers { get { return timers.Count; } }

        public static void Advance(int ms)
        {
            int end = unchecked(now + ms);
            while (true)
            {
                Timer next = null;
                foreach (Timer t in timers)
                    if (unchecked(t.Due - end) <= 0 && (next == null || unchecked(t.Due - next.Due) < 0)) next = t;
                if (next == null) break;
                if (unchecked(next.Due - now) > 0) now = next.Due;
                if (next.Stop != null && next.Stop()) { timers.Remove(next); continue; }
                next.Tick();
                if (next.Period > 0) next.Due = unchecked(next.Due + next.Period); else timers.Remove(next);
            }
            now = end;
        }
    }

    /** The scripted unit (World.On). Enum values by their SDK names; -1 / null: the fakes' defaults. */
    public static class World
    {
        public static bool On;
        public static string Source, Deck, Event;
        public static int TrackNo, Tracks, PositionS, DurationS;
        public static bool Throw;              // every factory call throws
        public static int HangMs;              // the next factory call takes this long (real time: worker tests)
        public static int CreateNulls;         // the next N createInstance calls return null
        public static string ArtError;         // "GetAlbumArt ERROR", "GetAlbumArtData NO_DATA", ...: this call returns that
        public static string BrowseError;      // name of the playlist call that returns GENERAL_ERROR
        public static bool RefuseClients;      // Register... returns false
        public static bool TunerRefuse, PresetsRefuse;   // tuner reads (or only preset lists) return false
        public static int CreateThrows;        // the next N createInstance calls throw
        public static List<string[]> Playlist; // USB: {title, artist, album} per track
        public static string[] Bt;             // what the SDK holds for Bluetooth now (may lag behind the track)
        public static bool Phone;              // connected over Bluetooth
        public static int FillMs, ArtMs;
        public static bool NeverFill;
        public static byte[] Art;              // null: no cover
        public static int ArtRequests, ArtReads;
        // radio
        public static bool Tuning;
        public static int Frequency, Pty;
        public static string Ps, RadioText;
        public static int TunerCalls;
        public static bool TunerThrow;         // only the tuner fails
        public static List<object[]> Presets;  // {name, frequency} per slot; frequency 0: empty
        // what the app did
        public static int NativeFaults, OpenHandles, MaxOpenHandles, Clients, Reads;
        public static List<string> Commands = new List<string>();
        public static Action<string> OnCommand;   // what the unit does with it
        public static bool Refuse;                // commands return false

        public static bool Command(string c)
        {
            Commands.Add(c);
            if (Refuse) return false;
            if (OnCommand != null) OnCommand(c);
            return true;
        }

        /** Every factory call of the fakes passes here. */
        public static void Enter()
        {
            Reads++;
            int threads = Interlocked.Increment(ref inside);
            if (threads > MaxThreads) MaxThreads = threads;
            try
            {
                int h = HangMs;
                if (h > 0) { HangMs = 0; Thread.Sleep(h); }
                if (Throw) throw new InvalidOperationException("fake: service down");
            }
            finally { Interlocked.Decrement(ref inside); }
        }
        static int inside;
        public static int MaxThreads;          // more than 1: two threads in the SDK at once

        public static void Reset()
        {
            On = true; MaxThreads = 0;
            Source = "ENTERTAINMENT_USB"; Deck = "PLAY"; Event = "NORMAL_OPERATION";
            TrackNo = 1; Tracks = 4; PositionS = 0; DurationS = 120;
            Throw = false; HangMs = 0; CreateThrows = CreateNulls = 0; ArtError = BrowseError = null; RefuseClients = TunerRefuse = PresetsRefuse = false; Playlist = new List<string[]>(); Bt = null;
            Phone = true;
            FillMs = 1500; ArtMs = 2000; NeverFill = false; Art = null; ArtRequests = ArtReads = 0;
            Tuning = false; Frequency = 102500; Pty = 10; Ps = "RTL102.5"; RadioText = null; TunerCalls = 0; TunerThrow = false; Presets = new List<object[]>();
            NativeFaults = OpenHandles = MaxOpenHandles = Clients = Reads = 0;
            Commands = new List<string>();
            OnCommand = null; Refuse = false;
            FakeWin.Reset();
        }
    }

    public static class FakeWin
    {
        public struct Msg { public IntPtr Hwnd; public int Message; public IntPtr WParam, LParam; }

        static readonly object gate = new object();
        static readonly Queue<Msg> queue = new Queue<Msg>();
        static readonly HashSet<IntPtr> alive = new HashSet<IntPtr>();
        static int next = 0x1000;

        /** Message disorder (World only): every message this many ms late, sent twice, pairs swapped (a single
            one comes 300 ms late), every third lost. */
        public static int ChaosDelayMs;
        public static bool ChaosDouble, ChaosSwap, ChaosLose;
        static bool haveHeld;
        static Msg held;
        static int heldNo, posted;

        public static void Reset()
        {
            lock (gate) { queue.Clear(); alive.Clear(); }
            ChaosDelayMs = 0; ChaosDouble = ChaosSwap = ChaosLose = haveHeld = false; posted = 0;
        }

        public static IntPtr Create()
        {
            lock (gate) { IntPtr h = new IntPtr(next += 4); alive.Add(h); return h; }
        }

        public static void Destroy(IntPtr h)
        {
            lock (gate) alive.Remove(h);
        }

        /** PostMessage: false (dropped) for a window that does not exist, as on CE. */
        public static bool Post(IntPtr h, int msg, int w, int l)
        {
            lock (gate)
            {
                if (!alive.Contains(h)) return false;
                Msg m = new Msg(); m.Hwnd = h; m.Message = msg; m.WParam = new IntPtr(w); m.LParam = new IntPtr(l);
                if (!World.On) { queue.Enqueue(m); return true; }
            }
            Msg c = new Msg(); c.Hwnd = h; c.Message = msg; c.WParam = new IntPtr(w); c.LParam = new IntPtr(l);
            if (ChaosDelayMs > 0) FakeClock.Add(ChaosDelayMs, 0, null, delegate { Deliver(c); });
            else Deliver(c);
            return true;
        }

        static void Deliver(Msg m)
        {
            if (ChaosLose && ++posted % 3 == 0) return;
            if (ChaosSwap)
            {
                if (!haveHeld)
                {
                    held = m; haveHeld = true;
                    int no = ++heldNo;
                    FakeClock.After(300, delegate { if (haveHeld && heldNo == no) { haveHeld = false; Enqueue(held); } });
                    return;
                }
                haveHeld = false;
                Enqueue(m);
                Enqueue(held);
                return;
            }
            Enqueue(m);
        }

        static void Enqueue(Msg m)
        {
            lock (gate)
            {
                queue.Enqueue(m);
                if (ChaosDouble) queue.Enqueue(m);
            }
        }

        public static bool Any(IntPtr h) { lock (gate) return queue.Count > 0 && queue.Peek().Hwnd == h; }

        public static bool Take(IntPtr h, out Msg m)
        {
            lock (gate)
            {
                if (queue.Count > 0 && queue.Peek().Hwnd == h) { m = queue.Dequeue(); return true; }
                m = new Msg();
                return false;
            }
        }

        /** Post msg to h every periodMs until stop() says so (a timer thread in the fake SDK; a timer on the virtual clock). */
        public static void Every(int periodMs, Func<bool> stop, Action tick)
        {
            if (FakeClock.Manual) { FakeClock.Add(0, Math.Max(1, periodMs), stop, tick); return; }
            Thread t = new Thread(delegate() { while (!stop()) { tick(); Thread.Sleep(periodMs); } });
            t.IsBackground = true;
            t.Start();
        }
    }
}
