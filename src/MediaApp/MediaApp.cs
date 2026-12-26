// MediaApp: our own full-screen Media screen as a standalone AppManager app (docs/59; owner's choice 2026-12-25: a
// 1-tap shortcut in the factory APPS menu, not a Uconnect LIVE plugin; the factory Media screen stays on the MEDIA key).
// Windows CE 6.0, .NET CF 3.5, C# 2.0. Installed on the unit since 2026-12-25.
//
//   VP2Media.exe AUTO|MANUAL              started by AppManager (registered app, docs/25): handshake, screen, worker
//   VP2Media.exe OUT_DIR probe SECONDS [drive]
//                                         stick test (docs/59 A2): no AppManager registration, shows the screen for
//                                         SECONDS (<= 90), logs to OUT_DIR\MEDIA_LOG.TXT, exits; src/Common/Watchdog.cs.
//                                         With "drive": 3 s after the screen is active, starts Drive.exe (next to this
//                                         EXE) on OUT_DIR\STEPS.TXT for screenshots (the AutoLauncher runs one launch
//                                         at a time, so screenshots must come from inside the probe)
//
// Data: FactoryReader (proven reads only) polled every 500 ms on a guarded worker thread while the screen is active,
// through Media.Core MediaEngine (docs/59 §4, §7): no flashing on a momentary unknown source, never the previous song's
// title for a new track, a smooth clock between sparse BT updates. The factory SDK's messages wake the worker at
// once (EventClient.cs); titles come through MetadataReader.cs.
// One app, two screens (docs/60): Radio while AM/FM plays, else Media; without the tuner reads (VP2_RADIO, not in this
// build) the Media screen says that the radio is playing.
// Drawing: Media.Core draw lists, budgeted by ScreenPainter, replayed in one widget (as HelloNav, VERIFIED on the unit).
// Started by the unit, the app waits unseen and gets ready what needs no focus (MediaWidget.Warm, docs/59 §12); it opens with the last song (LastSong).
// Buttons end in the worker's command queue (docs/59 §10); hard keys are only logged; opening goes to Bluetooth (BluetoothFirst). No CAN, no vehicle
// data, no P/Invoke except the stick watchdog, files only in this app's folder or the probe's OUT_DIR.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Continental.AppManagement;
using Continental.GUI;
using Continental.GUI.Resources;
using Continental.GUI.Widgets;
using Media.Core;
using Microsoft.WindowsCE.Forms;
using NavLink.Core;
using WFTimer = System.Windows.Forms.Timer;

namespace Vp2Media
{
    internal static class Program
    {
        public const string AppName = "VP2Media";
        public const string Version = "0.19.0";

        private static ApplicationMgr appMgr;
        private static AppLifecycle lifecycle;
        private static WFTimer wdTimer;
        private static MediaScreen screen;
        private static MediaWorker worker;
        private static bool closing;

        [MTAThread]
        private static int Main(string[] args)
        {
            bool probe = args.Length >= 3 && args[1] == "probe";
            string dir = probe ? args[0] : AppDir();
            AppTrace.Open(Path.Combine(dir, probe ? "MEDIA_LOG.TXT" : "MediaTrace.txt"), !probe);
            AppTrace.Write("start " + AppName + " " + Version + (probe ? " probe" : " app") + " args=" + string.Join(" ", args));
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(OnUnhandled);
            uint up = unchecked((uint)Environment.TickCount);
            if (probe && up < 180000)
            {
                // A reset re-runs the attached stick at boot (docs/56 §6): never call the factory SDK on a booting unit.
                AppTrace.Write("ABORT: uptime " + (up / 1000).ToString() + " s < 180 s (boot re-run of the stick); nothing called");
                return 3;
            }
            int rc = 0;
            IntPtr hwnd = IntPtr.Zero;
            Pictures.LoadAhead(Path.Combine(AppDir(), "ICONS"));
            // Before anything of the window: registering with AppManager takes 0.8 s, and the music does not need to wait for it.
            worker = new MediaWorker(IntPtr.Zero, new LogLine(AppTrace.Write), new ArtImages(), new SongFile(Path.Combine(AppDir(), "LastSong.txt")));
            if (!probe && args.Length > 0 && args[0] == "AUTO") worker.WaitUntilSeen();
            worker.Start();
            try
            {
                if (probe)
                {
                    int seconds = Math.Max(5, Math.Min(90, int.Parse(args[2])));
                    Vp2Common.Watchdog.Arm(seconds + 30, new Action<string>(AppTrace.Write));
                    screen = new MediaScreen(worker, IntPtr.Zero);
                    if (args.Length >= 4 && args[3] == "drive")
                    {
                        driveDir = dir;
                        WFTimer drive = new WFTimer();
                        drive.Interval = 3000;
                        drive.Tick += Guard.Timer("ProbeDrive", new EventHandler(OnProbeDrive));
                        drive.Enabled = true;
                    }
                    WFTimer stop = new WFTimer();
                    stop.Interval = seconds * 1000;
                    stop.Tick += Guard.Timer("ProbeStop", new EventHandler(OnProbeStop));
                    stop.Enabled = true;
                    ApplicationManager.DefaultScreen = screen;
                }
                else
                {
                    // docs/25 §5.2 (UpdateManager.exe / UConnectApp.exe): hwnd, register, wndproc, screen, watchdog.
                    appMgr = new ApplicationMgr();
                    lifecycle = new AppLifecycle();
                    hwnd = ApplicationManager.GetAppHWnd();
                    AppTrace.Write("hwnd=0x" + hwnd.ToInt32().ToString("x"));
                    appMgr.RegisterToAppManager(AppName, hwnd);
                    ApplicationManager.StartParameters = args;
                    ApplicationManager.RegisterAppWndProc(new WndProcCallback(OnWndProc));
                    screen = new MediaScreen(worker, hwnd);
                    ApplicationManager.DefaultScreen = screen;
                    if (lifecycle.RegisterWatchdog(hwnd, 65535))
                    {
                        wdTimer = new WFTimer();
                        wdTimer.Interval = 10000;
                        wdTimer.Tick += Guard.Timer("Watchdog", new EventHandler(OnWatchdogTick));
                        wdTimer.Enabled = true;
                    }
                }
                screen.Closing += new System.ComponentModel.CancelEventHandler(OnClosing);
                AppTrace.Write("run");
                Application.Run(ApplicationManager.DefaultScreen);
                AppTrace.Write("run returned");
            }
            catch (Exception ex)
            {
                rc = 1;
                AppTrace.Fail("Main", ex);
            }
            finally
            {
                worker.Stop("exit");
                worker.Join(3000);
                if (!probe) Cleanup(hwnd);
            }
            AppTrace.Write("end rc=" + rc.ToString());
            AppTrace.Now();
            return rc;
        }

        public static string AppDir()
        {
            string cb = Assembly.GetExecutingAssembly().GetName().CodeBase;
            if (cb.StartsWith("file:///")) cb = cb.Substring(8);
            return Path.GetDirectoryName(cb.Replace('/', '\\'));
        }

        private static string driveDir;

        private static void OnProbeDrive(object sender, EventArgs e)
        {
            ((WFTimer)sender).Enabled = false;
            string exe = Path.Combine(AppDir(), "Drive.exe");
            AppTrace.Write("starting " + exe);
            System.Diagnostics.Process.Start(exe, "\"" + driveDir + "\" @STEPS.TXT");
        }

        private static void OnProbeStop(object sender, EventArgs e)
        {
            ((WFTimer)sender).Enabled = false;
            AppTrace.Write("probe time up");
            CloseScreen();
        }

        private static void CloseScreen()
        {
            if (closing || screen == null) return;
            closing = true;
            try { screen.Close(); } catch (Exception ex) { AppTrace.Fail("Close", ex); }
        }

        private static void OnWatchdogTick(object sender, EventArgs e)
        {
            lifecycle.RefreshWatchdog(ApplicationManager.GetAppHWnd());
        }

        private static void OnWndProc(ref Microsoft.WindowsCE.Forms.Message msg)
        {
            try
            {
                if (msg.Msg == (int)AppMgrTypes.WM_APP_MANAGEMENT.WM_APPMGR_STOP_APP)
                {
                    AppTrace.Write("WM_APPMGR_STOP_APP");
                    CloseScreen();
                }
                else if (screen != null) screen.OnMessage(msg.Msg);
            }
            catch (Exception ex) { AppTrace.Fail("WndProc", ex); }
        }

        private static void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            closing = true;
            AppTrace.Write("closing");
        }

        private static void OnUnhandled(object sender, UnhandledExceptionEventArgs e)
        {
            AppTrace.Write("UNHANDLED " + (e.ExceptionObject == null ? "?" : e.ExceptionObject.ToString()));
            AppTrace.Now();
        }

        private static void Cleanup(IntPtr hwnd)
        {
            if (wdTimer != null) { try { wdTimer.Enabled = false; wdTimer.Dispose(); } catch (Exception) { } wdTimer = null; }
            try { if (lifecycle != null) lifecycle.DeregisterWatchdog(hwnd); } catch (Exception ex) { AppTrace.Fail("DeregisterWatchdog", ex); }
            try { ApplicationManager.Deactivate(); } catch (Exception ex) { AppTrace.Fail("Deactivate", ex); }
            try { if (appMgr != null) appMgr.DeregisterFromAppManager(hwnd); } catch (Exception ex) { AppTrace.Fail("Deregister", ex); }
        }
    }

    /// <summary>The app's only screen: hosts the media widget, runs the worker while active, logs hard keys.</summary>
    internal sealed class MediaScreen : Continental.GUI.Screen
    {
        private readonly MediaWorker worker;
        private readonly MediaWidget widget;

        public MediaScreen(MediaWorker worker, IntPtr window)
        {
            this.worker = worker;
            worker.Attach(window);
            Size = new Size(MediaLayout.Width, MediaLayout.Height);
            Text = Program.AppName;
            BackColor = System.Drawing.Color.Black;
            widget = new MediaWidget(worker);
            Controls.Add(widget);
            HardKeyDown += Guard.Event<HardKeyEventArgs>("HardKeyDown", new EventHandler<HardKeyEventArgs>(OnHardKey));
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            AppTrace.Write("activated");
            worker.Prepare(Environment.TickCount, DateTime.Now, true);
            worker.Start();
            widget.Back();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            AppTrace.Write("deactivated");
            worker.PauseSoon(Environment.TickCount);
            widget.Forget();
            base.OnDeactivate(e);
        }

        /// <summary>A window message from the factory SDK.</summary>
        public void OnMessage(int msg) { worker.OnMessage(msg); }

        private void OnHardKey(object sender, HardKeyEventArgs e)
        {
            // Which keys reach a standalone app is not known yet (docs/61 A2b): log number, name and meaning (Wiring.KeysEnabled).
            ScreenFrame f = worker.Frame;
            AppTrace.Write(ControlMap.Describe(f, (int)e.Key) + (Wiring.KeysEnabled ? "" : " (keys are only logged)"));
            if (Wiring.KeysEnabled) worker.Post(ControlMap.Key(f, (int)e.Key));
        }
    }

    /// <summary>400x240: replays the draw list of the worker's latest frame and takes the taps (draw code as HelloNav 0.1.1 on the unit).</summary>
    internal sealed class MediaWidget : Widget
    {
        private readonly MediaWorker worker;
        private readonly WFTimer timer;
        private readonly UnitFont measurer = new UnitFont();
        private readonly ScreenPainter painter;
        private readonly Dictionary<string, ImageResource> uploaded = new Dictionary<string, ImageResource>();
        private readonly Dictionary<string, ContiFontTypes.Fonts> fonts = new Dictionary<string, ContiFontTypes.Fonts>();
        private readonly Dictionary<int, Pen> pens = new Dictionary<int, Pen>();
        private const int IdleMs = 500, WarmMs = 5000;
        private readonly EventHandler refresh, painted1;
        private int painted = -1, paints, asked;
        private int warmed = -1;               // theme that is ready: 0 day, 1 night
        private readonly int born = Environment.TickCount;
        private bool here = true;              // this app has the focus: only then can it draw (docs/33)
        private readonly Canvas canvas = new Canvas();
        private readonly Meter own = new Meter(), whole = new Meter(), pixels = new Meter();
        private string minute = "";
        private readonly TapTracker taps = new TapTracker();
        private int tapsLogged;

        public MediaWidget(MediaWorker worker)
        {
            this.worker = worker;
            refresh = new EventHandler(OnChanged);
            painted1 = new EventHandler(OnPainted);
            worker.Changed += new EventHandler(OnWorker);
            painter = new ScreenPainter(measurer);
            Size = new Size(MediaLayout.Width, MediaLayout.Height);
            Location = new Point(0, 0);
            BackColor = System.Drawing.Color.Black;
            timer = new WFTimer();
            timer.Interval = IdleMs;
            timer.Tick += Guard.Timer("MediaTimer", new EventHandler(OnTick));
            timer.Enabled = true;
            MouseDown += new MouseEventHandler(OnPress);
            MouseUp += new MouseEventHandler(OnRelease);
        }

        private void OnPress(object sender, MouseEventArgs e)
        {
            try
            {
                ScreenFrame f = worker.Frame;
                taps.Press(f, e.X, e.Y);
                Pressed(f.Radio == null ? CofanoLayout.Hit(f.Media, e.X, e.Y) : MediaButton.None);
            }
            catch (Exception ex) { AppTrace.Fail("press", ex); }
        }

        /// <summary>Shows the button under the finger as pressed; only buttons that are on.</summary>
        private void Pressed(MediaButton b)
        {
            if (painter.Pressed == b) return;
            painter.Pressed = b;
            Refresh();
        }

        private void OnRelease(object sender, MouseEventArgs e)
        {
            try
            {
                Pressed(MediaButton.None);
                Command c = taps.Release(worker.Frame, e.X, e.Y);
                bool sent = worker.Post(c);
                if (++tapsLogged <= 20 || sent) AppTrace.Write("tap " + e.X.ToString() + "," + e.Y.ToString() + " " + c.ToString() + (sent ? "" : " (not sent)"));
            }
            catch (Exception ex) { AppTrace.Fail("release", ex); }
        }

        private void OnTick(object sender, EventArgs e)
        {
            int now = Environment.TickCount;
            DateTime local = DateTime.Now;
            worker.Check(now);
            worker.Prepare(now, local, false);
            Pictures.Ahead(SunClock.IsNight(local.AddMinutes(2)));       // before the theme changes, not while it does
            if (worker.Unseen && unchecked(now - born) >= WarmMs) Warm(worker.Frame);
            if (here && worker.Version != painted) Refresh();
            else if (here) Ask(canvas.Again(now));
            AppTrace.Idle(now);
        }

        /// <summary>Once per theme, while the app waits unseen: everything of its first picture that needs no focus, so that this code is
        /// compiled, the fonts are looked up and the images decoded when the driver opens it. Never ImageResource.Draw or anything else that
        /// touches the framework's image cache: it reads the size of that cache once, on first use, and would keep a wrong one for good; and
        /// an upload that is refused, as all are without the focus, leaves the image under a wrong number (ImageResourceCache, STATIC).</summary>
        private void Warm(ScreenFrame f)
        {
            int theme = f.Media.Night ? 1 : 0;
            if (theme == warmed) return;
            warmed = theme;
            int t0 = Environment.TickCount;
            Canvas trial = new Canvas();
            trial.Show(painter.Ops(f), t0);
            List<DrawOp> ops = trial.Paint(Area.Whole);
            for (int i = 0; i < ops.Count; i++)
            {
                if (ops[i].Kind == DrawKind.Text) { FontFor(ops[i].Font); measurer.Width(ops[i].Text, ops[i].FontPx); }
                else if (ops[i].Kind == DrawKind.Image) Uploaded(ops[i].Image);      // the object only; its first Draw uploads it
            }
            DrawOp nothing = new DrawOp();
            nothing.Kind = DrawKind.Text;
            nothing.Text = "";
            Draw(null, nothing);
            using (Bitmap b = new Bitmap(8, 8)) using (Bitmap copy = new Bitmap(b)) ArtImages.Read(copy, new Rectangle(0, 0, 8, 8));     // as every upload does
            AppTrace.Write("ready to open (" + (theme == 1 ? "night" : "day") + ") in " + unchecked(Environment.TickCount - t0).ToString() + " ms");
        }

        /// <summary>Worker thread: show the new picture now, not at the next tick (which is only a net).</summary>
        private void OnWorker(object sender, EventArgs e)
        {
            try { BeginInvoke(refresh); }
            catch (Exception) { }                  // no window yet, or no more
        }

        private void OnChanged(object sender, EventArgs e)
        {
            try { if (here && worker.Version != painted) Refresh(); }
            catch (Exception ex) { AppTrace.Fail("refresh", ex); }
        }

        /// <summary>The worker has a new picture: repaint what differs from the one on the screen (media/core/Dirty.cs).</summary>
        private void Refresh()
        {
            painted = worker.Version;
            ScreenFrame f = worker.Frame;
            if (f.Media.Clock != minute) { minute = f.Media.Clock; canvas.Lost(); }      // once a minute everything, whatever happened to the screen
            Ask(canvas.Show(painter.Ops(f), Environment.TickCount));
        }

        private void Ask(Area a) { if (!a.Empty) InvalidateWidget(new Rectangle(a.X, a.Y, a.W, a.H)); }

        /// <summary>Focus back: the whole picture, whatever another screen left there.</summary>
        public void Back() { here = true; canvas.Lost(); Refresh(); }

        /// <summary>Focus lost. The framework clears its image cache when another app takes over, and ImageResource.Draw then uploads again by
        /// itself (ImageResourceCache, STATIC); after a popup that leaves the cache alone, nothing is uploaded twice.</summary>
        public void Forget()
        {
            here = false;
            Summary();
            canvas.Lost();
            painter.Budget.Reset();
        }

        protected override void OnWidgetPaint(GraphicsContext gfx)
        {
            try { worker.Seen(); PaintContent(gfx); }
            catch (Exception ex) { AppTrace.Fail("paint", ex); }   // the area is no longer due: the next picture is the next try
        }

        private void PaintContent(GraphicsContext gfx)
        {
            base.OnWidgetPaint(gfx);
            int t0 = Environment.TickCount;
            if (canvas.Ops == null) canvas.Show(painter.Ops(worker.Frame), t0);
            RectangleF c = gfx.ClipBounds;
            Area clip = Area.Whole.Cut(new Area((int)Math.Max(0, c.X), (int)Math.Max(0, c.Y), (int)Math.Min(4000, Math.Ceiling(c.Width)), (int)Math.Min(4000, Math.Ceiling(c.Height))));
            List<DrawOp> ops = canvas.Paint(clip);
            int images = 0, imageMs = 0;
            for (int i = 0; i < ops.Count; i++)
            {
                int t = Environment.TickCount;
                Draw(gfx, ops[i]);
                if (ops[i].Kind == DrawKind.Image) { images++; imageMs += unchecked(Environment.TickCount - t); }
            }
            Timed(clip, ops.Count, t0, images, imageMs);
#if VP2_BENCH
            if (paints == 5) Bench.Run(gfx, Path.Combine(Program.AppDir(), "ICONS"));
#endif
        }

        /// <summary>The first paints one by one, then a summary every 500. The framework finishes the picture after this handler returns
        /// (Screen.RedrawContent), on this thread: a message posted now arrives when that is done.</summary>
        private void Timed(Area clip, int ops, int t0, int images, int imageMs)
        {
            int ms = unchecked(Environment.TickCount - t0);
            paints++;
            own.Add(ms);
            pixels.Add(clip.W * clip.H);
            asked = t0;
            if (paints <= 12) AppTrace.Write("paint #" + paints.ToString() + " " + clip.ToString() + " ops=" + ops.ToString() + " " + ms.ToString() + " ms (" + images.ToString() + " images " + imageMs.ToString() + ")");
            BeginInvoke(painted1);
            if (paints % 500 == 0) Summary();
        }

        private void OnPainted(object sender, EventArgs e)
        {
            whole.Add(unchecked(Environment.TickCount - asked));
#if VP2_BENCH
            Rectangle again = Bench.Next(Environment.TickCount);
            if (here && !again.IsEmpty) InvalidateWidget(again);
#endif
        }

        private void Summary()
        {
            if (own.Count == 0) return;
            AppTrace.Write("paints=" + paints.ToString() + " own=" + own.ToString() + " whole=" + whole.ToString() + " ms pixels=" + pixels.ToString() + " (mean/max of " + own.Count.ToString()
                + ") images=" + painter.Budget.Images.ToString() + " bytes=" + painter.Budget.TotalBytes.ToString() + " managed=" + (GC.GetTotalMemory(false) / 1024).ToString() + " KB");
            own.Reset(); whole.Reset(); pixels.Reset();
        }

        private void Draw(GraphicsContext gfx, DrawOp op)
        {
            Color c = Color.FromArgb(unchecked((int)op.Color));
            switch (op.Kind)
            {
                case DrawKind.Rect:
                    gfx.FillRectangle(c, op.X, op.Y, op.W, op.H);
                    break;
                case DrawKind.Line:
                    gfx.DrawLine(PenFor(c), op.X, op.Y, op.W, op.H);
                    break;
                case DrawKind.Text:
                    if (op.Text.Length == 0) break;
                    // HelloNav 0.1.0 on the unit: the StringFormat overload drew nothing; align by the width estimate.
                    int tw = Math.Min(op.W, measurer.Width(op.Text, op.FontPx));
                    int x = op.Align == NavLink.Core.Align.Center ? op.X + (op.W - tw) / 2 : op.Align == NavLink.Core.Align.Right ? op.X + op.W - tw : op.X;
                    int h = Math.Max(op.H, op.FontPx * 3 / 2);
                    gfx.DrawString(op.Text, FontFor(op.Font), c, new RectangleF(x, op.Y, op.X + op.W - x + 4, h));
                    break;
                case DrawKind.Image:
                    ImageResource img = Uploaded(op.Image);
                    if (img != null) img.Draw(gfx, op.X, op.Y);
                    break;
            }
        }

        /// <summary>Two line colours, one per theme: kept instead of a new native pen for every line.</summary>
        private Pen PenFor(Color c)
        {
            Pen p;
            if (!pens.TryGetValue(c.ToArgb(), out p)) { p = new Pen(c); pens[c.ToArgb()] = p; }
            return p;
        }

        private ContiFontTypes.Fonts FontFor(string name)
        {
            ContiFontTypes.Fonts f;
            if (fonts.TryGetValue(name, out f)) return f;
            try { f = (ContiFontTypes.Fonts)Enum.Parse(typeof(ContiFontTypes.Fonts), name, false); }
            catch (ArgumentException) { f = ContiFontTypes.Fonts.FONT_24R; AppTrace.Write("font missing " + name); }
            fonts[name] = f;
            return f;
        }

        /// <summary>
        /// The image as the factory's own screens draw it: ImageResource.Draw uploads it to CAFE once, then draws it by its cache
        /// number, and uploads it again after the cache was cleared. GraphicsContext.DrawImage(image, x, y) copies all pixels at
        /// every paint (300 ms a frame on the unit, 2026-12-25).
        /// </summary>
        private ImageResource Uploaded(string stem)
        {
            ImageResource r;
            if (uploaded.TryGetValue(stem, out r)) return r;
            Image img = Pictures.Get(stem);
            r = img == null ? null : new ImageResource(img);
            uploaded[stem] = r;
            return r;
        }
    }

    /// <summary>Exception guards for HMI-thread callbacks: log and carry on, never throw into the GUI framework.</summary>
    internal static class Guard
    {
        public static EventHandler Timer(string where, EventHandler inner) { return new EventHandler(new G(where, inner).Invoke); }

        public static EventHandler<T> Event<T>(string where, EventHandler<T> inner) where T : EventArgs
        {
            return new EventHandler<T>(new GT<T>(where, inner).Invoke);
        }

        private sealed class G
        {
            private readonly string where; private readonly EventHandler inner;
            public G(string where, EventHandler inner) { this.where = where; this.inner = inner; }
            public void Invoke(object s, EventArgs e) { try { inner(s, e); } catch (Exception ex) { AppTrace.Fail(where, ex); } }
        }

        private sealed class GT<T> where T : EventArgs
        {
            private readonly string where; private readonly EventHandler<T> inner;
            public GT(string where, EventHandler<T> inner) { this.where = where; this.inner = inner; }
            public void Invoke(object s, T e) { try { inner(s, e); } catch (Exception ex) { AppTrace.Fail(where, ex); } }
        }
    }

    /// <summary>Line log with time stamps; in app mode capped at 32 KB with one .prev generation, and written in batches (LineBuffer).</summary>
    internal static class AppTrace
    {
        private const long MaxBytes = 32 * 1024;
        private static readonly object gate = new object();
        private static string path;
        private static bool app;
        private static readonly LogGate repeats = new LogGate();
        private static readonly LineBuffer waiting = new LineBuffer();

        public static void Open(string p, bool isApp) { path = p; app = isApp; }

        public static void Write(string s)
        {
            if (path == null) return;
            lock (gate)
            {
                int now = Environment.TickCount;
                s = repeats.Pass(s, now);
                if (s == null) return;
                if (waiting.Add(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s, now) || !app) Flush();      // the stick probe: every line at once
            }
        }

        /// <summary>GUI timer.</summary>
        public static void Idle(int tick) { lock (gate) { if (waiting.Due(tick)) Flush(); } }

        /// <summary>The process ends, or something went wrong.</summary>
        public static void Now() { lock (gate) { Flush(); } }

        private static void Flush()
        {
            string[] lines = waiting.Take();
            if (lines.Length == 0) return;
            try
            {
                if (app && File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                {
                    string prev = path + ".prev";
                    if (File.Exists(prev)) File.Delete(prev);
                    File.Move(path, prev);
                }
                using (StreamWriter w = new StreamWriter(path, true))
                    for (int i = 0; i < lines.Length; i++) w.WriteLine(lines[i]);
            }
            catch (Exception) { }
        }

        public static void Fail(string where, Exception ex) { Write("FAIL " + where + ": " + ex.GetType().Name + ": " + ex.Message); Now(); }
    }
}
