// Erg: read (and, on explicit request, write) Continental Embedded Registry values through ERG1:, the same way the
// factory lifecycle does (L7e_ssw_sysLifecycle.dll ssw_ergUserReadData / ssw_ergUserWriteData, 12.00.24.01).
//
//   Erg.exe OUT_DIR read KEY[,KEY...] [LEN=1]          e.g. read 010081AE,010084AD,0100859A,0500814D
//   Erg.exe OUT_DIR write KEY HEXBYTES EXPECTED_OLD   writes only if the current value equals EXPECTED_OLD, then reads back
//
// DeviceIoControl(ERG1:, 1 = IOCTL_ERG_READ_DATA, in = {0xFF, key}, out = data) and 9 = IOCTL_ERG_WRITE_DATA_EX with
// the data as the second buffer. Log: OUT_DIR\ERG_LOG.TXT.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Vp2Erg
{
    public static class Erg
    {
        const int IOCTL_READ = 1, IOCTL_WRITE = 9;

        [DllImport("coredll.dll", SetLastError = true)]
        static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("coredll.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr h, int code, byte[] inb, int insz, byte[] outb, int outsz, out int ret, IntPtr ov);
        [DllImport("coredll.dll")] static extern bool CloseHandle(IntPtr h);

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

        static byte[] Req(uint key)
        {
            byte[] b = new byte[8];
            BitConverter.GetBytes(0xFFu).CopyTo(b, 0);
            BitConverter.GetBytes(key).CopyTo(b, 4);
            return b;
        }

        static string Hex(byte[] b)
        {
            StringBuilder s = new StringBuilder();
            foreach (byte x in b) s.Append(x.ToString("X2"));
            return s.ToString();
        }

        public static byte[] ParseHex(string s)
        {
            byte[] b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(2 * i, 2), 16);
            return b;
        }

        static bool Read(IntPtr h, uint key, byte[] buf)
        {
            int ret;
            bool ok = DeviceIoControl(h, IOCTL_READ, Req(key), 8, buf, buf.Length, out ret, IntPtr.Zero);
            Log(string.Format("read {0:X8} len {1}: {2} {3} (ret {4}, err {5})", key, buf.Length, ok ? "ok" : "FAILED",
                              ok ? Hex(buf) : "", ret, ok ? 0 : Marshal.GetLastWin32Error()));
            return ok;
        }

        public static int Main(string[] args)
        {
            if (args.Length < 3) return 2;
            logPath = Path.Combine(args[0], "ERG_LOG.TXT");
            Log("start " + string.Join(" ", args));
            Vp2Common.Watchdog.Arm(30, Log);
            IntPtr h = CreateFileW("ERG1:", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero);
            if (h == new IntPtr(-1)) { Log("CreateFile ERG1: failed, err " + Marshal.GetLastWin32Error()); return 3; }
            int rc = 0;
            try
            {
                if (args[1] == "read")
                {
                    int len = args.Length > 3 ? int.Parse(args[3]) : 1;
                    foreach (string k in args[2].Split(','))
                        if (!Read(h, Convert.ToUInt32(k, 16), new byte[len])) rc = 1;
                }
                else if (args[1] == "write" && args.Length >= 5)
                {
                    uint key = Convert.ToUInt32(args[2], 16);
                    byte[] val = ParseHex(args[3]), expect = ParseHex(args[4]), cur = new byte[val.Length];
                    if (expect.Length != val.Length || !Read(h, key, cur)) { Log("ABORT: cannot read current value"); return 4; }
                    if (Hex(cur) != Hex(expect)) { Log("ABORT: current " + Hex(cur) + " != expected " + Hex(expect) + "; nothing written"); return 5; }
                    int ret;
                    bool ok = DeviceIoControl(h, IOCTL_WRITE, Req(key), 8, val, val.Length, out ret, IntPtr.Zero);
                    Log(string.Format("write {0:X8} = {1}: {2} (err {3})", key, Hex(val), ok ? "ok" : "FAILED", ok ? 0 : Marshal.GetLastWin32Error()));
                    byte[] back = new byte[val.Length];
                    Read(h, key, back);
                    rc = ok && Hex(back) == Hex(val) ? 0 : 6;
                }
                else { Log("usage error"); rc = 2; }
            }
            catch (Exception e) { Log("ERROR " + e.GetType().Name + ": " + e.Message); rc = 1; }
            finally { CloseHandle(h); }
            Log("end rc=" + rc);
            return rc;
        }
    }
}
