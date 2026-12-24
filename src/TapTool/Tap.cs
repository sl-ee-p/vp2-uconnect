// Tap: touch injection for the VP2 unit (Windows CE 6.0, .NET CF 3.5), with a self-test that never reaches the factory UI.
//
//   Tap.exe OUT_DIR selftest          own 40x40 topmost, non-activating window at the bottom-right corner; injects one tap
//                                     with mouse_event ONLY if WindowFromPoint says the point is ours; logs what arrived
//   Tap.exe OUT_DIR tap X Y           real tap at screen X,Y (0..399, 0..239). Use only with coordinates checked on a screenshot
//
// Log: OUT_DIR\TAP_LOG.TXT. Every run arms src/Common/Watchdog.cs (the AutoLauncher runs one launch at a time).
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Vp2Tap
{
    public static class Tap
    {
        const int W = 400, H = 240;
        const int MOUSEEVENTF_MOVE = 0x1, MOUSEEVENTF_LEFTDOWN = 0x2, MOUSEEVENTF_LEFTUP = 0x4, MOUSEEVENTF_ABSOLUTE = 0x8000;
        const int WS_POPUP = unchecked((int)0x80000000), WS_VISIBLE = 0x10000000;
        const int WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x08000000;
        const int WM_TIMER = 0x113, WM_LBUTTONDOWN = 0x201, WM_LBUTTONUP = 0x202, WM_MOUSEMOVE = 0x200;
        static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        const int SWP_NOACTIVATE = 0x10, SWP_NOMOVE = 0x2, SWP_NOSIZE = 0x1;

        delegate int WndProcFn(IntPtr h, int m, IntPtr w, IntPtr l);

        [StructLayout(LayoutKind.Sequential)]
        struct WNDCLASS
        {
            public int style; public IntPtr lpfnWndProc; public int cbClsExtra, cbWndExtra;
            public IntPtr hInstance, hIcon, hCursor, hbrBackground, lpszMenuName, lpszClassName;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MSG { public IntPtr hwnd; public int message; public IntPtr wParam, lParam; public int time, x, y; }

        [DllImport("coredll.dll")] static extern short RegisterClassW(ref WNDCLASS wc);
        [DllImport("coredll.dll")]
        static extern IntPtr CreateWindowExW(int ex, string cls, string title, int style, int x, int y, int w, int h,
                                             IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("coredll.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("coredll.dll")] static extern int DefWindowProcW(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("coredll.dll")] static extern bool PeekMessageW(out MSG m, IntPtr h, int min, int max, int remove);
        [DllImport("coredll.dll")] static extern bool TranslateMessage(ref MSG m);
        [DllImport("coredll.dll")] static extern int DispatchMessageW(ref MSG m);
        [DllImport("coredll.dll")] static extern IntPtr GetModuleHandleW(IntPtr name);
        [DllImport("coredll.dll")] static extern IntPtr GetStockObject(int i);
        [DllImport("coredll.dll")]
        static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
        // CE: POINT by value = two ints in r0/r1
        [DllImport("coredll.dll")] static extern IntPtr WindowFromPoint(int x, int y);
        [DllImport("coredll.dll")] static extern void mouse_event(int flags, int dx, int dy, int data, int extra);
        [DllImport("coredll.dll")] static extern IntPtr GetForegroundWindow();

        static string logPath;
        static int downs, ups, moves;
        static WndProcFn proc;   // kept alive: the native side holds a pointer to it

        static void Log(string s)
        {
            try
            {
                using (StreamWriter w = new StreamWriter(logPath, true))
                    w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
            }
            catch (Exception) { }
        }

        public static int Main(string[] args)
        {
            if (args.Length < 2) return 2;
            logPath = Path.Combine(args[0], "TAP_LOG.TXT");
            Log("start " + string.Join(" ", args));
            Vp2Common.Watchdog.Arm(30, Log);
            int rc;
            try
            {
                if (args[1] == "selftest") rc = SelfTest();
                else if (args[1] == "tap" && args.Length >= 4) rc = RealTap(int.Parse(args[2]), int.Parse(args[3]));
                else { Log("usage error"); rc = 2; }
            }
            catch (Exception e) { Log("ERROR " + e.GetType().Name + ": " + e.Message); rc = 1; }
            Log("end rc=" + rc);
            return rc;
        }

        public static int Abs(int v, int size) { return (v * 65535 + (size - 1) / 2) / (size - 1); }

        public static void Inject(int x, int y)
        {
            int ax = Abs(x, W), ay = Abs(y, H);
            mouse_event(MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_MOVE, ax, ay, 0, 0);
            mouse_event(MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_LEFTDOWN, ax, ay, 0, 0);
            System.Threading.Thread.Sleep(80);
            mouse_event(MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_LEFTUP, ax, ay, 0, 0);
        }

        static int Proc(IntPtr h, int m, IntPtr w, IntPtr l)
        {
            if (m == WM_LBUTTONDOWN) { downs++; Log("got WM_LBUTTONDOWN at " + (l.ToInt32() & 0xffff) + "," + (l.ToInt32() >> 16)); }
            else if (m == WM_LBUTTONUP) { ups++; Log("got WM_LBUTTONUP"); }
            else if (m == WM_MOUSEMOVE) moves++;
            return DefWindowProcW(h, m, w, l);
        }

        static void Pump(int ms)
        {
            DateTime end = DateTime.Now.AddMilliseconds(ms);
            MSG msg;
            while (DateTime.Now < end)
            {
                while (PeekMessageW(out msg, IntPtr.Zero, 0, 0, 1))
                {
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                }
                System.Threading.Thread.Sleep(10);
            }
        }

        static int SelfTest()
        {
            const int X = 360, Y = 200, S = 40;
            proc = new WndProcFn(Proc);
            WNDCLASS wc = new WNDCLASS();
            wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc);
            wc.hInstance = GetModuleHandleW(IntPtr.Zero);
            wc.hbrBackground = GetStockObject(4);   // BLACK_BRUSH
            wc.lpszClassName = Marshal.StringToBSTR("Vp2TapProbe");
            if (RegisterClassW(ref wc) == 0) { Log("RegisterClass failed"); return 3; }
            IntPtr fg = GetForegroundWindow();
            IntPtr hwnd = CreateWindowExW(WS_EX_TOPMOST | WS_EX_NOACTIVATE, "Vp2TapProbe", "", WS_POPUP | WS_VISIBLE,
                                          X, Y, S, S, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
            if (hwnd == IntPtr.Zero) { Log("CreateWindow failed"); return 3; }
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            Pump(300);
            int cx = X + S / 2, cy = Y + S / 2;
            IntPtr at = WindowFromPoint(cx, cy);
            Log(string.Format("probe hwnd {0:X8}; WindowFromPoint({1},{2}) = {3:X8}; foreground before {4:X8}, now {5:X8}",
                              hwnd.ToInt32(), cx, cy, at.ToInt32(), fg.ToInt32(), GetForegroundWindow().ToInt32()));
            int rc;
            if (at != hwnd)
            {
                Log("NOT INJECTED: the point is not ours, so a tap could reach the factory UI");
                rc = 4;
            }
            else
            {
                Inject(cx, cy);
                Pump(700);
                Log(string.Format("RESULT downs={0} ups={1} moves={2}", downs, ups, moves));
                rc = downs > 0 && ups > 0 ? 0 : 5;
            }
            DestroyWindow(hwnd);
            Pump(100);
            Log(string.Format("foreground after {0:X8}", GetForegroundWindow().ToInt32()));
            return rc;
        }

        static int RealTap(int x, int y)
        {
            if (x < 0 || x >= W || y < 0 || y >= H) { Log("out of range"); return 2; }
            Log(string.Format("tap {0},{1} -> window {2:X8}", x, y, WindowFromPoint(x, y).ToInt32()));
            Inject(x, y);
            return 0;
        }
    }
}
