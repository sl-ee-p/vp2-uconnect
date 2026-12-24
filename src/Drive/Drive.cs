// Drive: run a step list on the unit in one AutoLauncher launch (Windows CE 6.0, .NET CF 3.5).
//
//   Drive.exe OUT_DIR STEP [STEP ...]
//     shot         read the HMI's 400x240 surfaces (src/FrameGrab: ReadProcessMemory) to SHOT_<n>_<i>.RAW
//     key:HH       one bezel key press + release with common key ID HH: IDS1: IOCTL 0x14 (pgmAMTIN, the input queue
//                  every key source feeds) with the 12-byte button message sendBtnMsg builds: {0x00, pressed, 0xFF, id, 0, 0}
//     tap:X,Y      touch tap at screen X,Y (src/TapTool mouse_event)
//     wait:MS      sleep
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

        static void Log(string s) { Vp2Fb.Fb.Log(s); }

        public static byte[] ButtonMsg(int id, bool pressed)
        {
            byte[] m = new byte[12];
            m[0] = 0x00;                   // type 0 = button
            m[1] = (byte)(pressed ? 1 : 0);
            m[2] = 0xFF;                   // priority as the key sources pass it
            m[3] = (byte)id;               // common key ID
            return m;                      // words at +4 (timestamp, filled by IDS) and +8 stay 0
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
            Log("start " + string.Join(" ", args));
            Vp2Common.Watchdog.Arm(60 + 20 * (args.Length - 1), Log);
            IntPtr hp = IntPtr.Zero;
            uint[] surfaces = null;
            int shot = 0, rc = 0;
            try
            {
                for (int i = 1; i < args.Length; i++)
                {
                    string st = args[i];
                    if (st == "shot")
                    {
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
                    else if (st.StartsWith("tap:"))
                    {
                        string[] xy = st.Substring(4).Split(',');
                        int x = int.Parse(xy[0]), y = int.Parse(xy[1]);
                        Vp2Tap.Tap.Inject(x, y);
                        Log("tap " + x + "," + y);
                    }
                    else if (st.StartsWith("wait:")) Thread.Sleep(int.Parse(st.Substring(5)));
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
