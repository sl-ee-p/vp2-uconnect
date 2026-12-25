// Fake window/message layer for the off-car rehearsal (docs/58 §5): Svc.cs built with -define:FAKE_WIN uses this instead
// of coredll's CreateWindowExW/PeekMessageW, and the fake SDK assemblies post their WM_* notifications here, the way the
// native SDK posts to a registered client window on the unit.
using System;
using System.Collections.Generic;
using System.Threading;

namespace Vp2Fake
{
    public static class FakeWin
    {
        public struct Msg { public IntPtr Hwnd; public int Message; public IntPtr WParam, LParam; }

        static readonly object gate = new object();
        static readonly Queue<Msg> queue = new Queue<Msg>();
        static readonly HashSet<IntPtr> alive = new HashSet<IntPtr>();
        static int next = 0x1000;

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
                queue.Enqueue(m);
                return true;
            }
        }

        public static bool Take(IntPtr h, out Msg m)
        {
            lock (gate)
            {
                if (queue.Count > 0 && queue.Peek().Hwnd == h) { m = queue.Dequeue(); return true; }
                m = new Msg();
                return false;
            }
        }

        /** Post msg to h every periodMs until stop() says so (a timer thread in the fake SDK). */
        public static void Every(int periodMs, Func<bool> stop, Action tick)
        {
            Thread t = new Thread(delegate() { while (!stop()) { tick(); Thread.Sleep(periodMs); } });
            t.IsBackground = true;
            t.Start();
        }
    }
}
