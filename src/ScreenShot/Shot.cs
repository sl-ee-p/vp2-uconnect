// Shot: read-only screen capture for the VP2 unit (Windows CE 6.0, .NET CF 3.5).
//
//   Shot.exe OUT_DIR [COUNT=1] [INTERVAL_MS=1000]
//
// Copies the whole screen (GetDC(NULL) -> BitBlt into a 24-bit DIB section) to OUT_DIR\SHOT_nnn.BMP,
// COUNT times, INTERVAL_MS apart, and appends to OUT_DIR\SHOT_LOG.TXT. OUT_DIR is meant to be on the stick:
// the program writes nothing else, reads no unit files and sends no input. `Shot.exe --selftest OUT_DIR`
// writes a synthetic gradient through the same BMP writer (off-car check, no coredll needed).
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Vp2Shot
{
    public static class Shot
    {
        const int SM_CXSCREEN = 0, SM_CYSCREEN = 1;
        const int SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        [DllImport("coredll.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("coredll.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("coredll.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("coredll.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("coredll.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("coredll.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("coredll.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("coredll.dll")]
        static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, int usage, out IntPtr bits,
                                              IntPtr section, int offset);
        [DllImport("coredll.dll")]
        static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);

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

        public static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--selftest")
            {
                logPath = Path.Combine(args[1], "SHOT_LOG.TXT");
                return SelfTest(args[1]);
            }
            if (args.Length < 1) return 2;
            string dir = args[0];
            int count = args.Length > 1 ? int.Parse(args[1]) : 1;
            int interval = args.Length > 2 ? int.Parse(args[2]) : 1000;
            if (count < 1) count = 1;
            if (count > 60) count = 60;
            logPath = Path.Combine(dir, "SHOT_LOG.TXT");
            Log("start count=" + count + " interval=" + interval);
            Vp2Common.Watchdog.Arm(30 + count * interval / 1000, Log);
            int rc = 0;
            try
            {
                int w = GetSystemMetrics(SM_CXSCREEN), h = GetSystemMetrics(SM_CYSCREEN);
                Log("screen " + w + "x" + h);
                for (int i = 0; i < count; i++)
                {
                    if (i > 0) Thread.Sleep(interval);
                    byte[] px = Capture(w, h);
                    string f = NextName(dir);
                    WriteBmp(f, w, h, px);
                    Log("saved " + Path.GetFileName(f));
                }
            }
            catch (Exception e)
            {
                Log("ERROR " + e.GetType().Name + ": " + e.Message);
                rc = 1;
            }
            Log("end rc=" + rc);
            return rc;
        }

        // Bottom-up 24-bit BGR rows, each padded to 4 bytes (the DIB layout is the BMP layout).
        static byte[] Capture(int w, int h)
        {
            BITMAPINFOHEADER bi = new BITMAPINFOHEADER();
            bi.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bi.biWidth = w;
            bi.biHeight = h;
            bi.biPlanes = 1;
            bi.biBitCount = 24;
            IntPtr screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) throw new InvalidOperationException("GetDC failed");
            IntPtr mem = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                mem = CreateCompatibleDC(screen);
                IntPtr bits;
                dib = CreateDIBSection(screen, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (mem == IntPtr.Zero || dib == IntPtr.Zero || bits == IntPtr.Zero)
                    throw new InvalidOperationException("DIB section failed");
                old = SelectObject(mem, dib);
                if (!BitBlt(mem, 0, 0, w, h, screen, 0, 0, SRCCOPY)) throw new InvalidOperationException("BitBlt failed");
                byte[] px = new byte[Stride(w) * h];
                Marshal.Copy(bits, px, 0, px.Length);
                return px;
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(mem, old);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                if (mem != IntPtr.Zero) DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        public static int Stride(int w) { return (w * 3 + 3) & ~3; }

        static string NextName(string dir)
        {
            for (int n = 0; n < 1000; n++)
            {
                string f = Path.Combine(dir, "SHOT_" + n.ToString("000") + ".BMP");
                if (!File.Exists(f)) return f;
            }
            throw new IOException("no free SHOT_nnn.BMP name");
        }

        public static void WriteBmp(string path, int w, int h, byte[] px)
        {
            int size = 54 + px.Length;
            using (FileStream fs = new FileStream(path, FileMode.CreateNew))
            using (BinaryWriter b = new BinaryWriter(fs))
            {
                b.Write((byte)'B'); b.Write((byte)'M');
                b.Write(size); b.Write(0); b.Write(54);
                b.Write(40); b.Write(w); b.Write(h);
                b.Write((short)1); b.Write((short)24);
                b.Write(0); b.Write(px.Length); b.Write(2835); b.Write(2835); b.Write(0); b.Write(0);
                b.Write(px);
            }
        }

        static int SelfTest(string dir)
        {
            int w = 400, h = 240, s = Stride(w);
            byte[] px = new byte[s * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int o = y * s + x * 3;
                    px[o] = (byte)(x * 255 / w); px[o + 1] = (byte)(y * 255 / h); px[o + 2] = 128;
                }
            string f = NextName(dir);
            WriteBmp(f, w, h, px);
            Log("selftest saved " + Path.GetFileName(f));
            return 0;
        }
    }
}
