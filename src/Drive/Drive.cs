// Drive: run a step list on the unit in one AutoLauncher launch (Windows CE 6.0, .NET CF 3.5).
//
//   Drive.exe OUT_DIR STEP [STEP ...]     or   Drive.exe OUT_DIR @STEPS.TXT  (steps from OUT_DIR\STEPS.TXT,
//                                          whitespace-separated; CE passes at most 256 characters of arguments)
//     shot         read the HMI's 400x240 surfaces (src/FrameGrab: ReadProcessMemory) to SHOT_<n>_<i>.RAW; known
//                  addresses are checked by header first, the full scan only runs if they do not match
// Refuses to run when the unit has been up for less than 3 minutes (a reset re-runs the attached stick at boot).
//     key:HH       one bezel key press + release with common key ID HH: IDS1: IOCTL 0x14 (pgmAMTIN, the input queue
//                  every key source feeds) with the 12-byte button message sendBtnMsg builds: {0x00, pressed, 0xFF, id, 0, 0}
//     hold:X,Y     the same as touch, with the finger on the screen for 1.2 s
//     touch:X,Y    touch tap at screen X,Y as the HMI sees it: IDS1: IOCTL 0x14 touch messages as sswStimulateTouchScreen
//                  builds them ({0x52 down | 0x12 up, 0, x:u16, y:u16, 0...}); the HMI ignores GWES mouse_event
//     tap:X,Y      GWES mouse_event tap (reaches ordinary windows only, src/TapTool)
//     wait:MS      sleep
//     load:MS      processor time per process and thread over MS milliseconds, free memory (read-only, Load.cs)
//     threads      when every thread was made and what it has used since, to the log and THREADS.TXT (read-only, Load.cs)
//     react:HH, react:X,Y   a key (never 03) or a touch, and how long until the screen changes and is quiet again (React.cs)
//     files        how long reading the files of our own app takes, twice (read-only, React.cs)
//     restart      controlled system restart exactly as the diagnostic ECU reset requests it:
//                  SLS0: IOCTL 0x2D {mode 0, reason 5} (sls_RequestSystemRestart2; PIC code 3, not the watchdog code).
//                  Only when uptime >= 3 min, so the boot re-run of the stick can never restart again.
//     poweron      if every GUI surface (0, 1, 2, 4) is all black (radio in standby after a restart with the key out),
//                  press ON/OFF (key code 03) once; otherwise do nothing. Retries until the HMI surfaces are readable.
//     boot         the steps after it are for a start of the unit: at any other time the list ends here (not together with restart)
// Boot continuation: with uptime < 3 min a list containing "restart" or "boot" runs only the steps after it (the post-restart
// part); any other list is refused at boot.
// Log: OUT_DIR\DRIVE_LOG.TXT. Watchdog: 60 s + 20 s per step.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Vp2Drive
{
    public static class Drive
    {
        const int IOCTL_IDS_INJECT = 0x14;

        [DllImport("coredll.dll", SetLastError = true)]
        static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("coredll.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, int code, byte[] inb, int insz, byte[] outb, int outsz, out int ret, IntPtr ov);
        [DllImport("coredll.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("coredll.dll")] static extern int GetTickCount();
        const int MIN_UPTIME_MS = 180000;   // a reset re-runs the attached stick at boot: never act on a booting unit

        static void Log(string s) { Vp2Fb.Fb.Log(s); }

        static bool Restart()
        {
            IntPtr h = CreateFileW("SLS0:", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == new IntPtr(-1)) { Log("CreateFile SLS0: failed, err " + Marshal.GetLastWin32Error()); return false; }
            try
            {
                byte[] req = new byte[8];          // {mode 0, reason 5}
                BitConverter.GetBytes(0).CopyTo(req, 0);
                BitConverter.GetBytes(5).CopyTo(req, 4);
                Log("restart: requesting SLS0: IOCTL 0x2D mode 0 reason 5");
                int ret;
                bool ok = DeviceIoControl(h, 0x2D, req, 8, null, 0, out ret, IntPtr.Zero);
                Log("restart: " + (ok ? "accepted" : "FAILED, err " + Marshal.GetLastWin32Error()));
                return ok;
            }
            finally { CloseHandle(h); }
        }

        // The first step to run, up being the unit's uptime in ms; 0: the unit is starting and none of the list is for that.
        public static int First(string[] args, int up)
        {
            if (up < 0 || up >= MIN_UPTIME_MS) return 1;
            int r = Array.IndexOf(args, "restart");
            if (r < 0) r = Array.IndexOf(args, "boot");
            return r + 1;
        }

        static bool AllBlack(IntPtr hp, uint[] surfaces)
        {
            foreach (int k in new int[] { 0, 1, 2, 4 })
            {
                byte[] px = Vp2Fb.Fb.Read(hp, surfaces[k], 192000);
                for (int i = 0; i < px.Length; i += 2)
                    if (px[i] != 0 || px[i + 1] != 0) return false;
            }
            return true;
        }

        public static byte[] ButtonMsg(int id, bool pressed)
        {
            byte[] m = new byte[12];
            m[0] = 0x00;                   // type 0 = button
            m[1] = (byte)(pressed ? 1 : 0);
            m[2] = 0xFF;                   // priority as the key sources pass it
            m[3] = (byte)id;               // common key ID
            return m;                      // words at +4 (timestamp, filled by IDS) and +8 stay 0
        }

        public static byte[] TouchMsg(bool down, int x, int y)
        {
            byte[] m = new byte[12];
            m[0] = (byte)(down ? 0x52 : 0x12);
            BitConverter.GetBytes((ushort)(x & 0xfff)).CopyTo(m, 2);
            BitConverter.GetBytes((ushort)(y & 0xfff)).CopyTo(m, 4);
            return m;
        }

        /// <summary>Half a key press or touch, for "react".</summary>
        static void Send(byte[] msg, string what)
        {
            IntPtr h = CreateFileW("IDS1:", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
            if (h == new IntPtr(-1)) throw new IOException("CreateFile IDS1: failed, err " + Marshal.GetLastWin32Error());
            try
            {
                int ret;
                if (!DeviceIoControl(h, IOCTL_IDS_INJECT, msg, 12, null, 0, out ret, IntPtr.Zero)) throw new IOException(what + " failed, err " + Marshal.GetLastWin32Error());
            }
            finally { CloseHandle(h); }
        }

        /// <summary>The message pair of "react:HH" or "react:X,Y". ON/OFF is refused: with the key out the unit shuts down (docs/56 §3).</summary>
        public static byte[][] Pair(string arg)
        {
            string[] xy = arg.Split(',');
            if (xy.Length == 2) return new byte[][] { TouchMsg(true, int.Parse(xy[0]), int.Parse(xy[1])), TouchMsg(false, int.Parse(xy[0]), int.Parse(xy[1])) };
            int id = Convert.ToInt32(arg, 16);
            if (id == 0x03 || id > 0x0A) throw new ArgumentException("key " + arg + " is not for react");
            return new byte[][] { ButtonMsg(id, true), ButtonMsg(id, false) };
        }

        static bool Inject(byte[] down, byte[] up, string what) { return Inject(down, up, what, 120); }

        static bool Inject(byte[] down, byte[] up, string what, int pressMs)
        {
            IntPtr h = CreateFileW("IDS1:", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
            if (h == new IntPtr(-1)) { Log("CreateFile IDS1: failed, err " + Marshal.GetLastWin32Error()); return false; }
            try
            {
                int ret;
                bool a = DeviceIoControl(h, IOCTL_IDS_INJECT, down, 12, null, 0, out ret, IntPtr.Zero);
                int ea = a ? 0 : Marshal.GetLastWin32Error();
                Thread.Sleep(pressMs);
                bool b = DeviceIoControl(h, IOCTL_IDS_INJECT, up, 12, null, 0, out ret, IntPtr.Zero);
                int eb = b ? 0 : Marshal.GetLastWin32Error();
                Log(string.Format("{0}: down {1} ({2}), up {3} ({4})", what, a ? "ok" : "FAILED", ea, b ? "ok" : "FAILED", eb));
                return a && b;
            }
            finally { CloseHandle(h); }
        }

        static bool Key(int id)
        {
            IntPtr h = CreateFileW("IDS1:", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
            if (h == new IntPtr(-1)) { Log("CreateFile IDS1: failed, err " + Marshal.GetLastWin32Error()); return false; }
            try
            {
                int ret;
                bool a = DeviceIoControl(h, IOCTL_IDS_INJECT, ButtonMsg(id, true), 12, null, 0, out ret, IntPtr.Zero);
                int ea = a ? 0 : Marshal.GetLastWin32Error();
                Thread.Sleep(120);
                bool b = DeviceIoControl(h, IOCTL_IDS_INJECT, ButtonMsg(id, false), 12, null, 0, out ret, IntPtr.Zero);
                int eb = b ? 0 : Marshal.GetLastWin32Error();
                Log(string.Format("key {0:X2}: press {1} ({2}), release {3} ({4})", id, a ? "ok" : "FAILED", ea, b ? "ok" : "FAILED", eb));
                return a && b;
            }
            finally { CloseHandle(h); }
        }

        public static int Main(string[] args)
        {
            if (args.Length < 2) return 2;
            string dir = args[0];
            Vp2Fb.Fb.logPath = Path.Combine(dir, "DRIVE_LOG.TXT");
            if (args.Length == 2 && args[1].StartsWith("@"))
            {
                string text;
                using (StreamReader r = new StreamReader(Path.Combine(dir, args[1].Substring(1)))) text = r.ReadToEnd();
                System.Collections.ArrayList l = new System.Collections.ArrayList();
                l.Add(dir);
                foreach (string t in text.Split(' ', '\t', '\r', '\n')) if (t.Length > 0) l.Add(t);
                args = (string[])l.ToArray(typeof(string));
            }
            Log("start " + string.Join(" ", args));
            int up = GetTickCount();
            int first = First(args, up);
            if (up >= 0 && up < MIN_UPTIME_MS)
            {
                if (first == 0)
                {
                    Log("ABORT: uptime " + up / 1000 + " s < " + MIN_UPTIME_MS / 1000 + " s (boot re-run of the stick); nothing done");
                    return 7;
                }
                Log("boot continuation after restart: uptime " + up / 1000 + " s, running steps " + first + ".." + (args.Length - 1));
            }
            int seconds = 120 + 20 * (args.Length - 1);
            foreach (string a in args) if (a.StartsWith("load:")) seconds += int.Parse(a.Substring(5)) / 1000;
            Vp2Common.Watchdog.Arm(seconds, Log);
            IntPtr hp = IntPtr.Zero;
            uint[] surfaces = null;
            int shot = 0, rc = 0;
            try
            {
                for (int i = first; i < args.Length; i++)
                {
                    string st = args[i];
                    if (st == "shot")
                    {
                        if (surfaces == null) surfaces = Vp2Fb.Fb.KnownSurfaces(out hp);
                        if (surfaces == null)
                        {
                            System.Collections.Hashtable blocks;
                            int frc = Vp2Fb.Fb.FindBlocks(out hp, out blocks);
                            if (frc != 0) { Log("ABORT: FindBlocks rc " + frc); return frc; }
                            surfaces = Vp2Fb.Fb.Surfaces(blocks);
                            string list = "";
                            foreach (uint v in surfaces) list += v.ToString("X8") + " ";
                            Log("surfaces: " + list);
                        }
                        for (int k = 0; k < surfaces.Length; k++)
                        {
                            byte[] px = Vp2Fb.Fb.Read(hp, surfaces[k], 192000);
                            using (FileStream fs = new FileStream(Path.Combine(dir, string.Format("SHOT_{0:00}_{1}.RAW", shot, k)), FileMode.Create))
                                fs.Write(px, 0, px.Length);
                        }
                        Log("shot " + shot + " saved");
                        shot++;
                    }
                    else if (st.StartsWith("key:")) { if (!Key(Convert.ToInt32(st.Substring(4), 16))) rc = 1; }
                    else if (st.StartsWith("touch:") || st.StartsWith("hold:"))
                    {
                        bool hold = st[0] == 'h';
                        string[] xy = st.Substring(hold ? 5 : 6).Split(',');
                        int x = int.Parse(xy[0]), y = int.Parse(xy[1]);
                        if (!Inject(TouchMsg(true, x, y), TouchMsg(false, x, y), (hold ? "hold " : "touch ") + x + "," + y, hold ? 1200 : 120)) rc = 1;
                    }
                    else if (st.StartsWith("tap:"))
                    {
                        string[] xy = st.Substring(4).Split(',');
                        int x = int.Parse(xy[0]), y = int.Parse(xy[1]);
                        Vp2Tap.Tap.Inject(x, y);
                        Log("tap " + x + "," + y);
                    }
                    else if (st.StartsWith("wait:")) Thread.Sleep(int.Parse(st.Substring(5)));
                    else if (st.StartsWith("load:")) Vp2Load.Probe.Run(int.Parse(st.Substring(5)), new Vp2Load.Say(Log));
                    else if (st == "threads")
                    {
                        using (StreamWriter w = new StreamWriter(Path.Combine(dir, "THREADS.TXT"), false))
                            Vp2Load.Probe.Starts(new Vp2Load.Say(Log), new Vp2Load.Say(w.WriteLine));
                    }
                    else if (st == "files") Vp2React.Files.Run(@"\Applications\VP2Media\PROG", new Vp2React.Say(Log));
                    else if (st.StartsWith("react:"))
                    {
                        if (surfaces == null) surfaces = Vp2Fb.Fb.KnownSurfaces(out hp);
                        if (surfaces == null) { Log("react: the HMI's surfaces are not where they were; use shot first"); rc = 1; continue; }
                        string what = st.Substring(6);
                        byte[][] m = Pair(what);
                        Vp2React.Screen.Run(what, hp, surfaces, delegate { Send(m[0], "press"); }, delegate { Send(m[1], "release"); }, new Vp2React.Say(Log));
                    }
                    else if (st == "restart")
                    {
                        if (GetTickCount() < MIN_UPTIME_MS) { Log("restart skipped: uptime < 3 min"); continue; }
                        if (hp != IntPtr.Zero) { Vp2Fb.Fb.Close(hp); hp = IntPtr.Zero; }
                        if (!Restart()) rc = 1;
                        Thread.Sleep(60000);       // the unit goes down; nothing after this runs in this boot
                    }
                    else if (st == "boot") { Log("boot: up for " + up / 1000 + " s, not a start of the unit; the rest is left"); break; }
                    else if (st == "poweron")
                    {
                        uint[] sf = null;
                        for (int t = 0; t < 12 && sf == null; t++)
                        {
                            sf = Vp2Fb.Fb.KnownSurfaces(out hp);
                            if (sf == null) Thread.Sleep(5000);
                        }
                        if (sf == null) { Log("poweron: HMI surfaces not readable; nothing pressed"); rc = 1; continue; }
                        surfaces = sf;
                        if (AllBlack(hp, sf)) { Log("poweron: screen is black (standby) -> ON/OFF"); Key(0x03); }
                        else Log("poweron: screen has content; nothing pressed");
                    }
                    else { Log("unknown step " + st); rc = 2; }
                }
            }
            catch (Exception e) { Log("ERROR " + e.GetType().Name + ": " + e.Message); rc = 1; }
            finally { if (hp != IntPtr.Zero) Vp2Fb.Fb.Close(hp); }
            Log("end rc=" + rc);
            return rc;
        }
    }
}
