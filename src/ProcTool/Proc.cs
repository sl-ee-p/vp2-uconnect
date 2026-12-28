// Proc: process/window listing and a guarded restart of Uconnect LIVE (Windows CE 6.0, .NET CF 3.5).
//
//   Proc.exe OUT_DIR list
//   Proc.exe OUT_DIR restart-live [WATCH_S=150]
//   Proc.exe OUT_DIR stop-drive
//
// list:         processes (Toolhelp) and top-level windows (class, visible, owner pid) to OUT_DIR\PROC_LOG.TXT.
// restart-live: acts on exactly one process named UConnectApp.exe and nothing else. Posts WM_CLOSE to its visible
//               main form, waits up to 20 s, and only then calls TerminateProcess. Then watches WATCH_S seconds for
//               UConnectApp.exe to come back, and finally copies \Applications\UConnectApp\DATA\*Trace.txt* to
//               OUT_DIR (read from the unit, written to the stick). The only change on the unit is the stopped process.
//
// stop-drive:   asks our own VP2Drive.exe to close (WM_CLOSE), as its files are locked while it runs and no other app's start closes it
//               (docs/65). Never ends it by force. rc 0: it is not running (any more).
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Vp2Proc
{
    public static class Proc
    {
        const string TARGET = "UConnectApp.exe";
        const string DATA = "\\Applications\\UConnectApp\\DATA";
        const uint TH32CS_SNAPPROCESS = 2, TH32CS_SNAPNOHEAPS = 0x40000000;
        const int PE_SIZE = 564;                 // PROCESSENTRY32 (CE): 9 DWORDs, WCHAR[260], 2 DWORDs
        const int GW_HWNDNEXT = 2, GW_CHILD = 5;
        const int WM_CLOSE = 0x0010;
        static readonly IntPtr INVALID = new IntPtr(-1);

        [DllImport("toolhelp.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("toolhelp.dll")] static extern bool CloseToolhelp32Snapshot(IntPtr h);
        [DllImport("toolhelp.dll")] static extern bool Process32First(IntPtr h, byte[] pe);
        [DllImport("toolhelp.dll")] static extern bool Process32Next(IntPtr h, byte[] pe);
        [DllImport("coredll.dll")] static extern IntPtr OpenProcess(int access, bool inherit, uint pid);
        [DllImport("coredll.dll")] static extern bool TerminateProcess(IntPtr h, uint code);
        [DllImport("coredll.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("coredll.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("coredll.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);
        [DllImport("coredll.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("coredll.dll")] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("coredll.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("coredll.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        static string logPath;

        static void Log(string s)
        {
            try
            {
                using (StreamWriter w = new StreamWriter(logPath, true))
                    w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
            }
            catch (Exception) { }
        }

        struct P { public uint Pid, Parent, Threads; public string Name; }

        static P[] Processes()
        {
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS | TH32CS_SNAPNOHEAPS, 0);
            if (snap == INVALID || snap == IntPtr.Zero) throw new InvalidOperationException("snapshot failed");
            System.Collections.ArrayList list = new System.Collections.ArrayList();
            try
            {
                byte[] pe = new byte[PE_SIZE];
                BitConverter.GetBytes(PE_SIZE).CopyTo(pe, 0);
                bool ok = Process32First(snap, pe);
                while (ok)
                {
                    P p = new P();
                    p.Pid = BitConverter.ToUInt32(pe, 8);
                    p.Threads = BitConverter.ToUInt32(pe, 20);
                    p.Parent = BitConverter.ToUInt32(pe, 24);
                    p.Name = WStr(pe, 36, 260);
                    list.Add(p);
                    BitConverter.GetBytes(PE_SIZE).CopyTo(pe, 0);
                    ok = Process32Next(snap, pe);
                }
            }
            finally { CloseToolhelp32Snapshot(snap); }
            return (P[])list.ToArray(typeof(P));
        }

        public static string WStr(byte[] b, int off, int maxChars)
        {
            int n = 0;
            while (n < maxChars && (b[off + 2 * n] != 0 || b[off + 2 * n + 1] != 0)) n++;
            return Encoding.Unicode.GetString(b, off, 2 * n);
        }

        static IntPtr[] TopWindows()
        {
            System.Collections.ArrayList list = new System.Collections.ArrayList();
            IntPtr h = GetWindow(GetDesktopWindow(), GW_CHILD);
            for (int i = 0; h != IntPtr.Zero && i < 500; i++)
            {
                list.Add(h);
                h = GetWindow(h, GW_HWNDNEXT);
            }
            return (IntPtr[])list.ToArray(typeof(IntPtr));
        }

        static void Dump(string tag)
        {
            Log("--- " + tag + ": processes");
            foreach (P p in Processes())
                Log(string.Format("pid {0:X8} parent {1:X8} thr {2,3} {3}", p.Pid, p.Parent, p.Threads, p.Name));
            Log("--- " + tag + ": top-level windows (z-order)");
            foreach (IntPtr h in TopWindows())
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                // No GetWindowText: for another process's window it sends WM_GETTEXT and blocks if that thread
                // does not pump (seen on the unit 2026-12-24). GetClassName reads the class without a message.
                Log(string.Format("hwnd {0:X8} pid {1:X8} vis {2} class \"{3}\"",
                                  h.ToInt32(), pid, IsWindowVisible(h) ? 1 : 0, ClassOf(h)));
            }
        }

        static string ClassOf(IntPtr h)
        {
            StringBuilder c = new StringBuilder(128);
            GetClassName(h, c, c.Capacity);
            return c.ToString();
        }

        static uint[] Find(string name)
        {
            System.Collections.ArrayList l = new System.Collections.ArrayList();
            foreach (P p in Processes())
                if (string.Compare(p.Name, name, true) == 0) l.Add(p.Pid);
            return (uint[])l.ToArray(typeof(uint));
        }

        public static int Main(string[] args)
        {
            if (args.Length < 2) return 2;
            logPath = Path.Combine(args[0], "PROC_LOG.TXT");
            Log("start " + string.Join(" ", args));
            int watch = args.Length > 2 ? int.Parse(args[2]) : 150;
            Vp2Common.Watchdog.Arm(args[1] == "restart-live" ? watch + 60 : 30, Log);
            int rc;
            try
            {
                if (args[1] == "list") { Dump("now"); rc = 0; }
                else if (args[1] == "restart-live") rc = RestartLive(args[0], watch);
                else if (args[1] == "stop-drive") rc = Stop("VP2Drive.exe", new Action<string>(Log)) ? 0 : 3;
                else { Log("unknown command"); rc = 2; }
            }
            catch (Exception e)
            {
                Log("ERROR " + e.GetType().Name + ": " + e.Message);
                rc = 1;
            }
            Log("end rc=" + rc);
            return rc;
        }

        /// <summary>Asks one of our own apps to close; also used by the public installer (src/AppReg). True: it is not running (any more).</summary>
        public static bool Stop(string exe, Action<string> log)
        {
            if (exe != "VP2Drive.exe" && exe != "VP2Media.exe") throw new ArgumentException("not one of our apps: " + exe);
            uint[] pids = Find(exe);
            if (pids.Length == 0) { log(exe + " is not running"); return true; }
            bool gone = true;
            foreach (uint pid in pids)
            {
                int posted = 0;
                foreach (IntPtr h in TopWindows())
                {
                    uint wp;
                    GetWindowThreadProcessId(h, out wp);
                    if (wp == pid && ClassOf(h) == "#NETCF_AGL_BASE_" && PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero)) posted++;
                }
                log(string.Format("WM_CLOSE posted to {0} window(s) of pid {1:X8}", posted, pid));
                if (!WaitGone(pid, 10)) gone = false;
            }
            log(exe + (gone ? " closed" : " STILL RUNNING; nothing forced"));
            return gone;
        }

        static int RestartLive(string outDir, int watch)
        {
            Dump("before");
            uint[] pids = Find(TARGET);
            if (pids.Length != 1)
            {
                Log("ABORT: " + pids.Length + " processes named " + TARGET + "; nothing done");
                return 3;
            }
            uint pid = pids[0];
            int posted = 0;
            foreach (IntPtr h in TopWindows())
            {
                uint wp;
                GetWindowThreadProcessId(h, out wp);
                // Only LIVE's visible main form; its hidden forms and the CF helper windows are left alone.
                if (wp == pid && IsWindowVisible(h) && ClassOf(h) == "#NETCF_AGL_BASE_"
                    && PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero)) posted++;
            }
            Log(string.Format("WM_CLOSE posted to {0} window(s) of pid {1:X8}", posted, pid));
            bool gone = WaitGone(pid, 20);
            if (gone) Log("closed gracefully");
            else
            {
                IntPtr h = OpenProcess(0, false, pid);
                bool t = h != IntPtr.Zero && TerminateProcess(h, 0);
                if (h != IntPtr.Zero) CloseHandle(h);
                Log("TerminateProcess " + (t ? "ok" : "FAILED"));
                gone = WaitGone(pid, 10);
                Log(gone ? "terminated" : "STILL RUNNING");
            }
            DateTime end = DateTime.Now.AddSeconds(watch);
            string last = "";
            while (DateTime.Now < end)
            {
                uint[] now = Find(TARGET);
                string s = now.Length == 0 ? "none" : "";
                foreach (uint q in now) s += (s.Length > 0 ? "," : "") + Hex(q);
                if (s != last) { Log(TARGET + " now: " + s); last = s; }
                Thread.Sleep(2000);
            }
            Dump("after");
            CopyTraces(outDir);
            return 0;
        }

        static string Hex(uint v) { return v.ToString("X8"); }

        static bool WaitGone(uint pid, int seconds)
        {
            for (int i = 0; i < seconds * 2; i++)
            {
                bool alive = false;
                foreach (P p in Processes()) if (p.Pid == pid) alive = true;
                if (!alive) return true;
                Thread.Sleep(500);
            }
            return false;
        }

        static void CopyTraces(string outDir)
        {
            try
            {
                foreach (string f in Directory.GetFiles(DATA))
                {
                    string n = Path.GetFileName(f);
                    if (n.IndexOf("Trace.txt", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    File.Copy(f, Path.Combine(outDir, n), true);
                    Log("copied " + n + " (" + new FileInfo(f).Length + " bytes)");
                }
            }
            catch (Exception e) { Log("trace copy: " + e.GetType().Name + ": " + e.Message); }
        }
    }
}
