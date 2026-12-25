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
// title for a new track, a smooth clock between sparse BT updates. The factory SDK's messages would wake the worker at
// once, but nothing registers for them in this build (Wiring.cs, VP2_EVENTS).
// One app, two screens (docs/60): Radio while AM/FM plays, else Media; without the tuner reads (VP2_RADIO, not in this
// build) the Media screen says that the radio is playing.
// Drawing: Media.Core draw lists, budgeted by ScreenPainter, replayed in one widget (as HelloNav, VERIFIED on the unit).
// Buttons and keys end in the worker's command queue, which refuses everything while the controls are off (docs/59 §10); no browsing, events or album art until proven (docs/57). No CAN, no vehicle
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
        public const string Version = "0.11.10";

        private static ApplicationMgr appMgr;
        private static AppLifecycle lifecycle;
        private static WFTimer wdTimer;
        private static MediaScreen screen;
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
            try
            {
                if (probe)
                {
                    int seconds = Math.Max(5, Math.Min(90, int.Parse(args[2])));
                    Vp2Common.Watchdog.Arm(seconds + 30, new Action<string>(AppTrace.Write));
                    screen = new MediaScreen(AppDir(), IntPtr.Zero);   // images lie beside the EXE; dir is the log folder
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
                    screen = new MediaScreen(AppDir(), hwnd);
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
                if (screen != null) { screen.StopWorker("exit"); screen.JoinWorker(); }
                if (!probe) Cleanup(hwnd);
            }
            AppTrace.Write("end rc=" + rc.ToString());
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

        public MediaScreen(string dir, IntPtr window)
        {
            Size = new Size(MediaLayout.Width, MediaLayout.Height);
            Text = Program.AppName;
            BackColor = System.Drawing.Color.Black;
            worker = new MediaWorker(window, new LogLine(AppTrace.Write), new ArtImages());
            widget = new MediaWidget(worker, Path.Combine(dir, "ICONS"));
            Controls.Add(widget);
            HardKeyDown += Guard.Event<HardKeyEventArgs>("HardKeyDown", new EventHandler<HardKeyEventArgs>(OnHardKey));
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            AppTrace.Write("activated");
            worker.Start();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            AppTrace.Write("deactivated");
            worker.Stop("deactivated");
            widget.Forget();
            base.OnDeactivate(e);
        }

        public void StopWorker(string why) { worker.Stop(why); }

        public void JoinWorker() { worker.Join(3000); }

        /// <summary>A window message from the factory SDK (none arrive unless VP2_EVENTS registered for them).</summary>
        public void OnMessage(int msg) { if (worker.OnMessage(msg)) widget.Hurry(); }

        private void OnHardKey(object sender, HardKeyEventArgs e)
        {
            // Which keys reach a standalone app is not known yet (docs/61 A2): log number, name and meaning. Nothing is sent
            // while the controls are off (Wiring.ControlsEnabled).
            ScreenFrame f = worker.Frame;
            AppTrace.Write(ControlMap.Describe(f, (int)e.Key));
            if (worker.Post(ControlMap.Key(f, (int)e.Key))) widget.Hurry();
        }
    }

    /// <summary>400x240: replays the draw list of the worker's latest frame and takes the taps (draw code as HelloNav 0.1.1 on the unit).</summary>
    internal sealed class MediaWidget : Widget
    {
        private readonly MediaWorker worker;
        private readonly WFTimer timer;
        private readonly UnitFont measurer = new UnitFont();
        private readonly ScreenPainter painter;
        private readonly Dictionary<string, Image> images = new Dictionary<string, Image>();
        private readonly Dictionary<string, ImageResource> uploaded = new Dictionary<string, ImageResource>();
        private readonly Dictionary<string, ContiFontTypes.Fonts> fonts = new Dictionary<string, ContiFontTypes.Fonts>();
        private readonly Dictionary<int, Pen> pens = new Dictionary<int, Pen>();
        private readonly string iconDir;
        private const int IdleMs = 200, HurryMs = 50, HurryTicks = 20;
        private int painted = -1, paints, paintMs, paintMax, hurry;
        private readonly TapTracker taps = new TapTracker();
        private int tapsLogged;

        public MediaWidget(MediaWorker worker, string iconDir)
        {
            this.worker = worker;
            this.iconDir = iconDir;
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
            try { taps.Press(worker.Frame, e.X, e.Y); }
            catch (Exception ex) { AppTrace.Fail("press", ex); }
        }

        private void OnRelease(object sender, MouseEventArgs e)
        {
            try
            {
                Command c = taps.Release(worker.Frame, e.X, e.Y);
                bool sent = worker.Post(c);
                if (++tapsLogged <= 20 || sent) AppTrace.Write("tap " + e.X.ToString() + "," + e.Y.ToString() + " " + c.ToString() + (sent ? "" : " (not sent)"));
                if (sent) Hurry();
            }
            catch (Exception ex) { AppTrace.Fail("release", ex); }
        }

        private void OnTick(object sender, EventArgs e)
        {
            worker.Check(Environment.TickCount);
            if (worker.Version != painted) InvalidateWidget();
            if (hurry > 0 && --hurry == 0) timer.Interval = IdleMs;
        }

        /// <summary>A message says that something changed: look for the new model every 50 ms for the next second.</summary>
        public void Hurry()
        {
            if (hurry == 0) timer.Interval = HurryMs;
            hurry = HurryTicks;
        }

        /// <summary>Focus lost: CAFE has dropped every image (docs/33), so ours can go too.</summary>
        public void Forget()
        {
            images.Clear();
            uploaded.Clear();
            painter.Budget.Reset();
        }

        protected override void OnWidgetPaint(GraphicsContext gfx)
        {
            int v = worker.Version;
            try { PaintContent(gfx); }
            catch (Exception ex) { AppTrace.Fail("paint", ex); }
            finally { painted = v; }   // also after a failure: the next model is the next try, not the next tick
        }

        private void PaintContent(GraphicsContext gfx)
        {
            base.OnWidgetPaint(gfx);
            ScreenFrame f = worker.Frame;
            int t0 = Environment.TickCount;
            List<DrawOp> ops = painter.Ops(f);
            for (int i = 0; i < ops.Count; i++) Draw(gfx, ops[i]);
            Timed(f, ops.Count, Environment.TickCount - t0);
        }

        /// <summary>The first paints one by one, then a summary every 500: the paint cost is an open question (docs/59 A2).</summary>
        private void Timed(ScreenFrame f, int ops, int ms)
        {
            paints++;
            paintMs += ms;
            paintMax = Math.Max(paintMax, ms);
            if (paints <= 10) AppTrace.Write("paint #" + paints.ToString() + " screen=" + f.Name + " ops=" + ops.ToString() + " " + ms.ToString() + " ms");
            else if (paints % 500 == 0)
            {
                AppTrace.Write("paints=" + paints.ToString() + " avg=" + (paintMs / 500).ToString() + " max=" + paintMax.ToString() + " ms images="
                    + painter.Budget.Images.ToString() + " bytes=" + painter.Budget.TotalBytes.ToString());
                paintMs = paintMax = 0;
            }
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

        /// <summary>An album cover with its corners on the background it is drawn on; the placeholder if anything is missing.</summary>
        private Image Cover(int id, string background)
        {
            try
            {
                Pixels art = worker.Covers.Get(id);
                Bitmap bg = Icon(background) as Bitmap;
                if (art != null && bg != null)
                    return ArtImages.ToBitmap(ArtImage.Compose(art, ArtImages.Read(bg, new Rectangle(MediaLayout.CoverX, MediaLayout.CoverY, art.W, art.H))));
            }
            catch (Exception ex) { AppTrace.Fail("cover", ex); }
            return Icon(background.Replace("bg_track_v", "cover_v").Replace("bg_track_", "cover_none_"));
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
            Image img = Icon(stem);
            r = img == null ? null : new ImageResource(img);
            uploaded[stem] = r;
            return r;
        }

        /// <summary>Icons are loaded once and kept.</summary>
        private Image Icon(string stem)
        {
            Image img;
            if (images.TryGetValue(stem, out img)) return img;
            int id;
            string background;
            if (MediaLayout.IsArt(stem, out id, out background))
            {
                img = Cover(id, background);
                images[stem] = img;
                return img;
            }
            string p = Path.Combine(iconDir, stem + ".png");
            try { img = File.Exists(p) ? new Bitmap(p) : null; }
            catch (Exception ex) { img = null; AppTrace.Write("icon " + stem + ": " + ex.GetType().Name); }
            if (img == null) AppTrace.Write("icon missing " + stem);
            images[stem] = img;
            return img;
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

    /// <summary>Line log with time stamps; in app mode capped at 32 KB with one .prev generation.</summary>
    internal static class AppTrace
    {
        private const long MaxBytes = 32 * 1024;
        private static readonly object gate = new object();
        private static string path;
        private static bool rotate;
        private static readonly LogGate repeats = new LogGate();

        public static void Open(string p, bool rotateAtLimit) { path = p; rotate = rotateAtLimit; }

        public static void Write(string s)
        {
            if (path == null) return;
            lock (gate)
            {
                s = repeats.Pass(s, Environment.TickCount);
                if (s == null) return;
                try
                {
                    if (rotate && File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    {
                        string prev = path + ".prev";
                        if (File.Exists(prev)) File.Delete(prev);
                        File.Move(path, prev);
                    }
                    using (StreamWriter w = new StreamWriter(path, true))
                        w.WriteLine(DateTime.Now.ToString("yyMMdd HH:mm:ss.fff") + " " + s);
                }
                catch (Exception) { }
            }
        }

        public static void Fail(string where, Exception ex) { Write("FAIL " + where + ": " + ex.GetType().Name + ": " + ex.Message); }
    }
}
