// M2BenchApp.cs - off-car read-only M2a rendering, memory, timing, and input benchmark plugin
// for Uconnect LIVE 5.18.2 (VP2 12.00.24.01, WinCE 6.0, .NET CF 3.5, strict C# 2.0 syntax).
//
// Strictly M2a only: ZERO CAN, vehicle bus, Proxi, EcoDrive, radio, media, phone, BT, or network calls.
// Logs to its own dedicated M2BenchTrace.txt (with .prev rotation via PluginKit.PluginTrace).
// Build: python3 tools/vp2plug.py build src/M2Bench

using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Continental.GUI;
using Continental.GUI.Resources;
using Continental.GUI.Widgets;
using PluginKit;
using CButton = Continental.GUI.Widgets.Button;
using WFTimer = System.Windows.Forms.Timer;

namespace M2Bench
{
    /// <summary>Plugin entry point. Descriptor key 7 must be "M2Bench.M2BenchPlugin".</summary>
    public sealed class M2BenchPlugin : SafePlugin
    {
        private M2BenchWidget benchWidget;
        private int focusChanges;

        protected override string TraceName { get { return "M2Bench"; } }

        protected override string TraceVersion { get { return null; } }

        protected override long TraceMaxBytes { get { return 32 * 1024; } }

        protected override Widget CreateWidget()
        {
            benchWidget = new M2BenchWidget(Trace, CloseHandler);
            return benchWidget;
        }

        protected override void OnInit()
        {
            Trace.Write("LIFE OnInit");
        }

        protected override void OnStarted()
        {
            Trace.Write("LIFE OnStarted");
            if (benchWidget != null)
            {
                benchWidget.OnPluginStarted();
            }
        }

        protected override void OnStopped()
        {
            Trace.Write("LIFE OnStopped");
            if (benchWidget != null)
            {
                benchWidget.OnPluginStopped();
            }
        }

        protected override void OnFocusChanged(bool focused)
        {
            focusChanges++;
            Trace.Write("LIFE FocusChanged focused=" + (focused ? "1" : "0")
                + " count=" + focusChanges.ToString(CultureInfo.InvariantCulture));
            if (benchWidget != null)
            {
                benchWidget.OnFocusState(focused, focusChanges);
            }
        }

        protected override void OnBack()
        {
            Trace.Write("LIFE ManageHardBack -> CloseToMenu");
            CloseToMenu();
        }

        protected override void OnApplicationExitRequested()
        {
            Trace.Write("LIFE ApplicationExit");
            if (benchWidget != null)
            {
                benchWidget.OnPluginStopped();
            }
        }

        protected override void OnDisposing()
        {
            Trace.Write("LIFE OnDisposing");
            if (benchWidget != null)
            {
                benchWidget.Cleanup();
                benchWidget = null;
            }
        }

        public static string OnLoadInfo() { return "M2Bench.M2BenchPlugin"; }
    }

    internal static class WinCeMemory
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUS
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public uint dwTotalPhys;
            public uint dwAvailPhys;
            public uint dwTotalPageFile;
            public uint dwAvailPageFile;
            public uint dwTotalVirtual;
            public uint dwAvailVirtual;
        }

        [DllImport("coredll.dll")]
        private static extern void GlobalMemoryStatus(ref MEMORYSTATUS lpBuffer);

        public static string Sample(string tag, PluginTrace trace)
        {
            long gcKb = 0;
            try { gcKb = GC.GetTotalMemory(false) / 1024; } catch (Exception) { }
            try
            {
                MEMORYSTATUS ms = new MEMORYSTATUS();
                ms.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUS));
                GlobalMemoryStatus(ref ms);
                uint availPhysKb = ms.dwAvailPhys / 1024;
                uint totalPhysKb = ms.dwTotalPhys / 1024;
                uint availVirtKb = ms.dwAvailVirtual / 1024;
                uint totalVirtKb = ms.dwTotalVirtual / 1024;
                string line = "MEM tag=" + tag
                    + " load=" + ms.dwMemoryLoad.ToString(CultureInfo.InvariantCulture) + "%"
                    + " phys=" + availPhysKb.ToString(CultureInfo.InvariantCulture) + "/" + totalPhysKb.ToString(CultureInfo.InvariantCulture) + "KB"
                    + " virt=" + availVirtKb.ToString(CultureInfo.InvariantCulture) + "/" + totalVirtKb.ToString(CultureInfo.InvariantCulture) + "KB"
                    + " gc=" + gcKb.ToString(CultureInfo.InvariantCulture) + "KB";
                trace.Write(line);
                return "RAM " + (availPhysKb / 1024).ToString(CultureInfo.InvariantCulture) + "/"
                    + (totalPhysKb / 1024).ToString(CultureInfo.InvariantCulture) + "MB V"
                    + (availVirtKb / 1024).ToString(CultureInfo.InvariantCulture) + "MB";
            }
            catch (Exception ex)
            {
                trace.Fail("GlobalMemoryStatus(" + tag + ")", ex);
                return "RAM err GC=" + gcKb.ToString(CultureInfo.InvariantCulture) + "KB";
            }
        }
    }

    /// <summary>Pure managed builders for valid in-memory PNG test images (no external files).</summary>
    public static class SyntheticImages
    {
        private static readonly uint[] CrcTable = BuildCrcTable();

        private static uint[] BuildCrcTable()
        {
            uint[] t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    if ((c & 1) != 0) c = 0xEDB88320u ^ (c >> 1);
                    else c = c >> 1;
                }
                t[n] = c;
            }
            return t;
        }

        private static uint Crc32(byte[] buf, int offset, int count)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = 0; i < count; i++)
            {
                c = CrcTable[(c ^ buf[offset + i]) & 0xFF] ^ (c >> 8);
            }
            return c ^ 0xFFFFFFFFu;
        }

        private static void WriteBE32(Stream s, uint v)
        {
            s.WriteByte((byte)((v >> 24) & 0xFF));
            s.WriteByte((byte)((v >> 16) & 0xFF));
            s.WriteByte((byte)((v >> 8) & 0xFF));
            s.WriteByte((byte)(v & 0xFF));
        }

        private static void WriteChunk(Stream s, string type, byte[] data)
        {
            byte[] block = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) block[i] = (byte)type[i];
            Buffer.BlockCopy(data, 0, block, 4, data.Length);
            WriteBE32(s, (uint)data.Length);
            s.Write(block, 0, block.Length);
            WriteBE32(s, Crc32(block, 0, block.Length));
        }

        /// <summary>Builds a valid 24-bit RGB PNG using uncompressed deflate stored blocks (RFC 1950/1951).</summary>
        public static byte[] BuildRgbPng(int width, int height)
        {
            int rowStride = 1 + width * 3;
            byte[] raw = new byte[rowStride * height];
            uint a = 1;
            uint b = 0;
            int pos = 0;
            for (int y = 0; y < height; y++)
            {
                raw[pos++] = 0; // filter None
                a = (a + 0) % 65521u;
                b = (b + a) % 65521u;
                for (int x = 0; x < width; x++)
                {
                    bool checker = (((x >> 3) ^ (y >> 3)) & 1) == 0;
                    byte r = checker ? (byte)((x * 255) / Math.Max(1, width - 1)) : (byte)32;
                    byte g = checker ? (byte)180 : (byte)((y * 255) / Math.Max(1, height - 1));
                    byte bl = checker ? (byte)220 : (byte)64;
                    raw[pos++] = r; a = (a + r) % 65521u; b = (b + a) % 65521u;
                    raw[pos++] = g; a = (a + g) % 65521u; b = (b + a) % 65521u;
                    raw[pos++] = bl; a = (a + bl) % 65521u; b = (b + a) % 65521u;
                }
            }

            MemoryStream zlib = new MemoryStream();
            zlib.WriteByte(0x78);
            zlib.WriteByte(0x01);
            int rem = raw.Length;
            int off = 0;
            while (rem > 0)
            {
                int chunk = rem > 65535 ? 65535 : rem;
                bool last = (rem == chunk);
                zlib.WriteByte(last ? (byte)0x01 : (byte)0x00);
                ushort len = (ushort)chunk;
                ushort nlen = (ushort)(~len);
                zlib.WriteByte((byte)(len & 0xFF));
                zlib.WriteByte((byte)((len >> 8) & 0xFF));
                zlib.WriteByte((byte)(nlen & 0xFF));
                zlib.WriteByte((byte)((nlen >> 8) & 0xFF));
                zlib.Write(raw, off, chunk);
                off += chunk;
                rem -= chunk;
            }
            WriteBE32(zlib, (b << 16) | a);

            MemoryStream png = new MemoryStream();
            byte[] sig = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            png.Write(sig, 0, sig.Length);

            MemoryStream ihdr = new MemoryStream(13);
            WriteBE32(ihdr, (uint)width);
            WriteBE32(ihdr, (uint)height);
            ihdr.WriteByte(8); // bit depth
            ihdr.WriteByte(2); // color type RGB
            ihdr.WriteByte(0); // compression
            ihdr.WriteByte(0); // filter
            ihdr.WriteByte(0); // interlace
            WriteChunk(png, "IHDR", ihdr.ToArray());
            WriteChunk(png, "IDAT", zlib.ToArray());
            WriteChunk(png, "IEND", new byte[0]);
            return png.ToArray();
        }
    }

    /// <summary>Single persistent 400x240 M2a benchmark widget with Bench and Close buttons.</summary>
    internal sealed class M2BenchWidget : Widget
    {
        private readonly PluginTrace trace;
        private readonly CButton benchButton;
        private readonly CButton closeButton;
        private readonly SafePaintAction paintAction;
        private readonly WFTimer initTimer;
        private readonly Pen dividerPen;
        private readonly Pen rectPen;
        private readonly Pen linePen;
        private readonly byte[] png64;

        private bool benchPending;
        private int runCount;
        private int knobTotal;
        private string memSummary = "RAM: pending";
        private string boundsSummary = "Bounds: pending";
        private string drawSummary = "Draw: tap Bench";
        private string imgSummary = "Img: pending";
        private string inputSummary = "In: touch/knob/key";
        private string focusSummary = "Focus: -";

        public M2BenchWidget(PluginTrace trace, EventHandler onClose)
        {
            this.trace = trace;
            this.paintAction = new SafePaintAction(PaintContent);
            this.dividerPen = new Pen(Color.FromArgb(64, 180, 220));
            this.rectPen = new Pen(Color.FromArgb(80, 200, 255));
            this.linePen = new Pen(Color.FromArgb(255, 160, 40));
            this.png64 = SyntheticImages.BuildRgbPng(64, 64);

            Size = new Size(400, 240);
            Location = new Point(0, 0);
            BackColor = Color.Black;

            benchButton = new CButton();
            benchButton.Text = "Bench";
            benchButton.ButtonStyle = ButtonStyles.FixedHeight44WithShadow;
            benchButton.Size = new Size(150, 44);
            benchButton.Location = new Point(30, 188);
            benchButton.Click += SafePlugin.GuardEvent(trace, "BenchClick", new EventHandler(OnBenchClicked));
            Controls.Add(benchButton);

            closeButton = new CButton();
            closeButton.Text = "Close";
            closeButton.ButtonStyle = ButtonStyles.FixedHeight44WithShadow;
            closeButton.Size = new Size(150, 44);
            closeButton.Location = new Point(220, 188);
            closeButton.Click += onClose;
            Controls.Add(closeButton);

            this.KnobTurn += SafePlugin.GuardEvent<KnobEventArgs>(trace, "KnobTurn", new EventHandler<KnobEventArgs>(OnKnobTurned));
            this.HardKeyDown += SafePlugin.GuardEvent<HardKeyEventArgs>(trace, "HardKeyDown", new EventHandler<HardKeyEventArgs>(OnHardKeyDownEvent));
            this.HardKeyUp += SafePlugin.GuardEvent<HardKeyEventArgs>(trace, "HardKeyUp", new EventHandler<HardKeyEventArgs>(OnHardKeyUpEvent));

            // One-shot guarded WinForms timer to capture initial bounds/memory/bench right after first layout.
            initTimer = new WFTimer();
            initTimer.Interval = 300;
            initTimer.Tick += SafePlugin.GuardTimer(trace, "InitBenchTimer", new EventHandler(OnInitTimerTick));
        }

        public void OnPluginStarted()
        {
            LogBounds("Start");
            memSummary = WinCeMemory.Sample("Start", trace);
            benchPending = true;
            try
            {
                initTimer.Enabled = true;
            }
            catch (Exception ex) { trace.Fail("InitTimerStart", ex); }
            InvalidateWidget();
        }

        public void OnPluginStopped()
        {
            try { initTimer.Enabled = false; } catch (Exception) { }
        }

        public void OnFocusState(bool focused, int count)
        {
            focusSummary = "Focus=" + (focused ? "1" : "0") + " #" + count.ToString(CultureInfo.InvariantCulture);
            if (!focused)
            {
                try { initTimer.Enabled = false; } catch (Exception) { }
            }
            else
            {
                LogBounds("Focus");
                InvalidateWidget();
            }
        }

        public void Cleanup()
        {
            try
            {
                if (initTimer != null)
                {
                    initTimer.Enabled = false;
                    initTimer.Dispose();
                }
            }
            catch (Exception ex) { trace.Fail("CleanupTimer", ex); }
            try { if (dividerPen != null) dividerPen.Dispose(); } catch (Exception) { }
            try { if (rectPen != null) rectPen.Dispose(); } catch (Exception) { }
            try { if (linePen != null) linePen.Dispose(); } catch (Exception) { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Cleanup();
            }
            try { base.Dispose(disposing); } catch (Exception) { }
        }

        private void OnInitTimerTick(object sender, EventArgs e)
        {
            initTimer.Enabled = false;
            LogBounds("Timer");
            benchPending = true;
            InvalidateWidget();
        }

        private void OnBenchClicked(object sender, EventArgs e)
        {
            LogBounds("BenchBtn");
            benchPending = true;
            InvalidateWidget();
        }

        private void LogBounds(string tag)
        {
            try
            {
                int w = Width;
                int h = Height;
                int x = Left;
                int y = Top;
                int sw = Continental.GUI.Screen.ScreenWidth;
                int sh = Continental.GUI.Screen.ScreenHeight;
                string parentInfo = "";
                if (Parent != null)
                {
                    parentInfo = " parent=" + Parent.Width.ToString(CultureInfo.InvariantCulture) + "x"
                        + Parent.Height.ToString(CultureInfo.InvariantCulture) + "@("
                        + Parent.Left.ToString(CultureInfo.InvariantCulture) + ","
                        + Parent.Top.ToString(CultureInfo.InvariantCulture) + ")";
                }
                trace.Write("BOUNDS tag=" + tag
                    + " widget=" + w.ToString(CultureInfo.InvariantCulture) + "x" + h.ToString(CultureInfo.InvariantCulture)
                    + "@(" + x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + ")"
                    + " screen=" + sw.ToString(CultureInfo.InvariantCulture) + "x" + sh.ToString(CultureInfo.InvariantCulture)
                    + parentInfo);
                boundsSummary = "W=" + w.ToString(CultureInfo.InvariantCulture) + "x" + h.ToString(CultureInfo.InvariantCulture)
                    + " S=" + sw.ToString(CultureInfo.InvariantCulture) + "x" + sh.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception ex) { trace.Fail("LogBounds", ex); }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            SafePlugin.GuardEvent(trace, "WidgetGotFocus", new SafeAction(delegate
            {
                base.OnGotFocus(e);
                trace.Write("LIFE WidgetGotFocus");
            }));
        }

        protected override void OnLostFocus(EventArgs e)
        {
            SafePlugin.GuardEvent(trace, "WidgetLostFocus", new SafeAction(delegate
            {
                base.OnLostFocus(e);
                trace.Write("LIFE WidgetLostFocus");
            }));
        }

        protected override void OnResize(EventArgs e)
        {
            SafePlugin.GuardEvent(trace, "WidgetResize", new SafeAction(delegate
            {
                base.OnResize(e);
                LogBounds("Resize");
            }));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            SafePlugin.GuardEvent(trace, "MouseDown", new SafeAction(delegate
            {
                base.OnMouseDown(e);
                if (e != null)
                {
                    trace.Write("TOUCH down x=" + e.X.ToString(CultureInfo.InvariantCulture)
                        + " y=" + e.Y.ToString(CultureInfo.InvariantCulture));
                    inputSummary = "Touch D(" + e.X.ToString(CultureInfo.InvariantCulture) + ","
                        + e.Y.ToString(CultureInfo.InvariantCulture) + ")";
                    InvalidateWidget();
                }
            }));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            SafePlugin.GuardEvent(trace, "MouseUp", new SafeAction(delegate
            {
                base.OnMouseUp(e);
                if (e != null)
                {
                    trace.Write("TOUCH up x=" + e.X.ToString(CultureInfo.InvariantCulture)
                        + " y=" + e.Y.ToString(CultureInfo.InvariantCulture));
                    inputSummary = "Touch U(" + e.X.ToString(CultureInfo.InvariantCulture) + ","
                        + e.Y.ToString(CultureInfo.InvariantCulture) + ")";
                    InvalidateWidget();
                }
            }));
        }

        private void OnKnobTurned(object sender, KnobEventArgs e)
        {
            if (e == null) return;
            int delta = e.Delta;
            knobTotal += delta;
            trace.Write("KNOB delta=" + delta.ToString(CultureInfo.InvariantCulture)
                + " total=" + knobTotal.ToString(CultureInfo.InvariantCulture));
            inputSummary = "Knob d=" + delta.ToString(CultureInfo.InvariantCulture)
                + " tot=" + knobTotal.ToString(CultureInfo.InvariantCulture);
            InvalidateWidget();
        }

        private void OnHardKeyDownEvent(object sender, HardKeyEventArgs e)
        {
            if (e == null) return;
            int code = (int)e.Key;
            trace.Write("HKEY down code=" + code.ToString(CultureInfo.InvariantCulture) + " key=" + e.Key.ToString());
            inputSummary = "KeyD " + code.ToString(CultureInfo.InvariantCulture) + " " + e.Key.ToString();
            InvalidateWidget();
        }

        private void OnHardKeyUpEvent(object sender, HardKeyEventArgs e)
        {
            if (e == null) return;
            int code = (int)e.Key;
            trace.Write("HKEY up code=" + code.ToString(CultureInfo.InvariantCulture) + " key=" + e.Key.ToString());
            inputSummary = "KeyU " + code.ToString(CultureInfo.InvariantCulture) + " " + e.Key.ToString();
            InvalidateWidget();
        }

        protected override void OnWidgetPaint(GraphicsContext gfx)
        {
            SafePlugin.GuardPaint(trace, "M2BenchPaint", gfx, paintAction);
        }

        private void PaintContent(GraphicsContext gfx)
        {
            int frameStart = Environment.TickCount;
            base.OnWidgetPaint(gfx);

            if (benchPending)
            {
                benchPending = false;
                RunDrawAndDecodeBenchmark(gfx);
            }

            // Clean final HUD frame
            gfx.FillRectangle(Color.FromArgb(16, 24, 38), new Rectangle(0, 0, Width, Height));
            gfx.FillRectangle(Color.FromArgb(24, 88, 120), new Rectangle(0, 0, Width, 28));
            gfx.DrawLine(dividerPen, 0, 28, Width - 1, 28);

            gfx.DrawString("M2a Bench #" + runCount.ToString(CultureInfo.InvariantCulture) + " " + focusSummary,
                ContiFontTypes.Fonts.FONT_20R, Color.White, new RectangleF(8f, 3f, 384f, 24f));
            gfx.DrawString(boundsSummary, ContiFontTypes.Fonts.FONT_18R,
                Color.FromArgb(180, 230, 255), new RectangleF(8f, 34f, 384f, 24f));
            gfx.DrawString(memSummary, ContiFontTypes.Fonts.FONT_18R,
                Color.FromArgb(160, 255, 180), new RectangleF(8f, 60f, 384f, 24f));
            gfx.DrawString(drawSummary, ContiFontTypes.Fonts.FONT_18R,
                Color.FromArgb(255, 220, 120), new RectangleF(8f, 86f, 384f, 24f));
            gfx.DrawString(imgSummary, ContiFontTypes.Fonts.FONT_18R,
                Color.FromArgb(255, 190, 140), new RectangleF(8f, 112f, 384f, 24f));
            gfx.DrawString(inputSummary, ContiFontTypes.Fonts.FONT_18R,
                Color.White, new RectangleF(8f, 140f, 384f, 24f));

            int frameMs = unchecked(Environment.TickCount - frameStart);
            if (frameMs > 0)
            {
                trace.Write("PAINT frame_ms=" + frameMs.ToString(CultureInfo.InvariantCulture));
            }
        }

        private void RunDrawAndDecodeBenchmark(GraphicsContext gfx)
        {
            runCount++;
            memSummary = WinCeMemory.Sample("PreBench#" + runCount.ToString(CultureInfo.InvariantCulture), trace);

            // 1. FillRectangle x20
            int t0 = Environment.TickCount;
            for (int i = 0; i < 20; i++)
            {
                gfx.FillRectangle(Color.FromArgb(20 + i * 4, 40, 80), new Rectangle(10 + i * 2, 34, 160, 80));
            }
            int fillMs = unchecked(Environment.TickCount - t0);

            // 2. Rect outline (4 DrawLine calls per rect) x20
            int t1 = Environment.TickCount;
            for (int i = 0; i < 20; i++)
            {
                int x1 = 10 + i * 2;
                int y1 = 36 + i;
                int x2 = x1 + 140;
                int y2 = y1 + 60;
                gfx.DrawLine(rectPen, x1, y1, x2, y1);
                gfx.DrawLine(rectPen, x2, y1, x2, y2);
                gfx.DrawLine(rectPen, x2, y2, x1, y2);
                gfx.DrawLine(rectPen, x1, y2, x1, y1);
            }
            int rectMs = unchecked(Environment.TickCount - t1);

            // 3. DrawLine x40
            int t2 = Environment.TickCount;
            for (int i = 0; i < 40; i++)
            {
                gfx.DrawLine(linePen, 8, 34 + i * 3, 390, 150 - i * 2);
            }
            int lineMs = unchecked(Environment.TickCount - t2);

            // 4. DrawString x20
            int t3 = Environment.TickCount;
            RectangleF textRect = new RectangleF(10f, 40f, 360f, 28f);
            for (int i = 0; i < 20; i++)
            {
                gfx.DrawString("Bench line " + i.ToString(CultureInfo.InvariantCulture),
                    ContiFontTypes.Fonts.FONT_20R, Color.White, textRect);
            }
            int textMs = unchecked(Environment.TickCount - t3);

            // 5. Embedded/in-memory PNG decode & uncached DrawImage timing (never LoadImageToCache!)
            int loader64Ms = -1;
            int bmp64Ms = -1;
            int draw64Ms = -1;
            int bmp190Ms = -1;
            int draw190Ms = -1;

            try
            {
                int ti = Environment.TickCount;
                using (MemoryStream ms = new MemoryStream(png64, false))
                {
                    ImageResource res = ImageLoader.LoadImageFromStream(ms);
                    loader64Ms = unchecked(Environment.TickCount - ti);
                    IDisposable disp = res as IDisposable;
                    if (disp != null) disp.Dispose();
                }
            }
            catch (Exception ex)
            {
                trace.Fail("BenchImageLoader64", ex);
            }

            try
            {
                int tb = Environment.TickCount;
                using (MemoryStream ms = new MemoryStream(png64, false))
                {
                    using (Bitmap bmp = new Bitmap(ms))
                    {
                        bmp64Ms = unchecked(Environment.TickCount - tb);
                        int td = Environment.TickCount;
                        gfx.DrawImage(bmp, 320, 40);
                        draw64Ms = unchecked(Environment.TickCount - td);
                    }
                }
            }
            catch (Exception ex)
            {
                trace.Fail("BenchBitmap64", ex);
            }

            try
            {
                byte[] png190 = SyntheticImages.BuildRgbPng(190, 160);
                int tb2 = Environment.TickCount;
                using (MemoryStream ms = new MemoryStream(png190, false))
                {
                    using (Bitmap bmp = new Bitmap(ms))
                    {
                        bmp190Ms = unchecked(Environment.TickCount - tb2);
                        int td2 = Environment.TickCount;
                        gfx.DrawImage(bmp, 200, 34);
                        draw190Ms = unchecked(Environment.TickCount - td2);
                    }
                }
            }
            catch (Exception ex)
            {
                trace.Fail("BenchBitmap190", ex);
            }

            int totalMs = unchecked(Environment.TickCount - t0);
            trace.Write("BENCH_DRAW run=" + runCount.ToString(CultureInfo.InvariantCulture)
                + " fill20=" + fillMs.ToString(CultureInfo.InvariantCulture) + "ms"
                + " rect20=" + rectMs.ToString(CultureInfo.InvariantCulture) + "ms"
                + " line40=" + lineMs.ToString(CultureInfo.InvariantCulture) + "ms"
                + " text20=" + textMs.ToString(CultureInfo.InvariantCulture) + "ms"
                + " total=" + totalMs.ToString(CultureInfo.InvariantCulture) + "ms");
            trace.Write("BENCH_IMG run=" + runCount.ToString(CultureInfo.InvariantCulture)
                + " png64_bytes=" + png64.Length.ToString(CultureInfo.InvariantCulture)
                + " ldr64=" + loader64Ms.ToString(CultureInfo.InvariantCulture) + "ms"
                + " bmp64=" + bmp64Ms.ToString(CultureInfo.InvariantCulture) + "ms"
                + " draw64=" + draw64Ms.ToString(CultureInfo.InvariantCulture) + "ms"
                + " bmp190=" + bmp190Ms.ToString(CultureInfo.InvariantCulture) + "ms"
                + " draw190=" + draw190Ms.ToString(CultureInfo.InvariantCulture) + "ms");

            drawSummary = "F20:" + fillMs.ToString(CultureInfo.InvariantCulture)
                + " R20:" + rectMs.ToString(CultureInfo.InvariantCulture)
                + " L40:" + lineMs.ToString(CultureInfo.InvariantCulture)
                + " T20:" + textMs.ToString(CultureInfo.InvariantCulture) + "ms";
            imgSummary = "64:" + loader64Ms.ToString(CultureInfo.InvariantCulture) + "/"
                + bmp64Ms.ToString(CultureInfo.InvariantCulture) + "+"
                + draw64Ms.ToString(CultureInfo.InvariantCulture)
                + " 190:" + bmp190Ms.ToString(CultureInfo.InvariantCulture) + "+"
                + draw190Ms.ToString(CultureInfo.InvariantCulture) + "ms";

            memSummary = WinCeMemory.Sample("PostBench#" + runCount.ToString(CultureInfo.InvariantCulture), trace);
        }
    }
}
