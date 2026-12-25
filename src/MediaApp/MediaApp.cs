// MediaApp: our own full-screen Media screen as a standalone AppManager app (docs/59; owner's choice 2026-12-25: a
// 1-tap shortcut in the factory APPS menu, not a Uconnect LIVE plugin; the factory Media screen stays on the MEDIA key).
// Windows CE 6.0, .NET CF 3.5, C# 2.0. NOT RUN ON THE UNIT YET.
//
//   VP2Media.exe AUTO|MANUAL              started by AppManager (registered app, docs/25): handshake, screen, worker
//   VP2Media.exe OUT_DIR probe SECONDS [drive]
//                                         stick test (docs/59 A2): no AppManager registration, shows the screen for
//                                         SECONDS (<= 90), logs to OUT_DIR\MEDIA_LOG.TXT, exits; src/Common/Watchdog.cs.
//                                         With "drive": 3 s after the screen is active, starts Drive.exe (next to this
//                                         EXE) on OUT_DIR\STEPS.TXT for screenshots (the AutoLauncher runs one launch
//                                         at a time, so screenshots must come from inside the probe)
//
// Data: FactoryReader (proven reads only) polled every 500 ms on a guarded worker thread while the screen is active;
// every reading goes through Media.Core Stabilizer -> TrackTracker -> PlaybackClock (docs/59 §4): no flashing on a
// momentary unknown source, never the previous song's title for a new track, a smooth clock between sparse BT updates.
// Drawing: Media.Core MediaDisplay + MediaLayout draw list replayed in one widget (as HelloNav, VERIFIED on the unit).
// No commands (play/pause/next) until R2; no browsing, events or album art until proven (docs/57). No CAN, no vehicle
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
        public const string Version = "0.7.0";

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
            int rc = 0;
            IntPtr hwnd = IntPtr.Zero;
            try
            {
                if (probe)
                {
                    int seconds = Math.Max(5, Math.Min(90, int.Parse(args[2])));
                    Vp2Common.Watchdog.Arm(seconds + 30, new Action<string>(AppTrace.Write));
                    screen = new MediaScreen(dir);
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
                    screen = new MediaScreen(AppDir());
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
                if (screen != null) screen.StopWorker("exit");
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
        private readonly MediaWorker worker = new MediaWorker();
        private readonly MediaWidget widget;

        public MediaScreen(string dir)
        {
            Size = new Size(MediaLayout.Width, MediaLayout.Height);
            Text = Program.AppName;
            BackColor = System.Drawing.Color.Black;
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
            base.OnDeactivate(e);
        }

        public void StopWorker(string why) { worker.Stop(why); }

        private void OnHardKey(object sender, HardKeyEventArgs e)
        {
            // The key layout of a standalone app is not known yet (docs/59 A2): log it, act on nothing.
            AppTrace.Write("hard key " + e.ToString());
        }
    }

    /// <summary>Polls the factory services and publishes the latest screen model under a lock.</summary>
    internal sealed class MediaWorker
    {
        private const int PollMs = 500, TickMs = 200, MaxRunMs = 4 * 60 * 60 * 1000;
        private readonly object gate = new object();
        private MediaModel model = MediaDisplay.Build(null, Lang.It, false);
        private int version;
        private volatile int generation;
        private volatile bool running;

        public int Version { get { lock (gate) { return version; } } }

        public MediaModel Model { get { lock (gate) { return model; } } }

        public void Start()
        {
            if (running) return;
            running = true;
            int gen = ++generation;
            AppTrace.Write("worker start gen=" + gen.ToString());
            Thread t = new Thread(new ThreadStart(new GuardedLoop(this, gen).Run));
            t.IsBackground = true;
            t.Start();
        }

        public void Stop(string why)
        {
            if (!running) return;
            running = false;
            generation++;
            AppTrace.Write("worker stop (" + why + ")");
        }

        private sealed class GuardedLoop
        {
            private readonly MediaWorker w;
            private readonly int gen;
            public GuardedLoop(MediaWorker w, int gen) { this.w = w; this.gen = gen; }
            public void Run()
            {
                try { w.Loop(gen); }
                catch (Exception ex) { AppTrace.Fail("worker", ex); }
            }
        }

        private void Loop(int gen)
        {
            FactoryReader reader = Reader.Shared;
            Stabilizer stable = new Stabilizer();        // a momentary Unknown source does not flash "reading..."
            TrackTracker tracker = new TrackTracker();   // never the old song's title for a new track (docs/59 §4)
            PlaybackClock clock = new PlaybackClock();   // smooth elapsed time between sparse (BT) updates
            TrackMotion motion = new TrackMotion();      // colour hold and fades on a track change (docs/59 §5)
            MediaContext ctx = new MediaContext();
            ctx.Language = Lang.It;
            string lastKey = null, lastErr = "";
            int lastGen = 0, polls = 0;
            int t0 = Environment.TickCount, lastPoll = t0 - PollMs;
            MediaReading tracked = null;
            while (running && gen == generation && Environment.TickCount - t0 < MaxRunMs)
            {
                int now = Environment.TickCount;
                if (now - lastPoll >= PollMs)
                {
                    lastPoll = now;
                    MediaReading r = reader.Poll();
                    polls++;
                    if (reader.LastError != lastErr) { AppTrace.Write("poll error: " + reader.LastError); lastErr = reader.LastError; }
                    if (polls <= 3) AppTrace.Write("poll #" + polls.ToString() + " " + (Environment.TickCount - now).ToString() + " ms source=" + r.Source
                        + " deck=" + r.Deck + " track=" + r.TrackNo + "/" + r.TrackCount + " time=" + r.PositionS + "/" + r.DurationS);
                    tracked = tracker.Apply(stable.Apply(r, now), now);
                    if (tracker.Generation != lastGen)
                    {
                        AppTrace.Write("track change gen=" + tracker.Generation.ToString() + " id=" + TrackTracker.Identity(tracked));
                        lastGen = tracker.Generation;
                    }
                    // Metadata reads (R1b) plug in here once proven: if (tracker.NeedsMetadata(now)) read, then
                    // tracker.OnMetadata(genAtRequest, ...), so a late answer for the previous track is dropped.
                }
                ctx.NowMs = now;
                DateTime local = DateTime.Now;
                ctx.Clock = local.ToString("HH:mm");
                ctx.Night = SunClock.IsNight(local);
                MediaModel m = motion.Apply(MediaDisplay.Build(clock.Apply(tracked, now), ctx), tracker.Generation, now);
                string key = MediaDisplay.Key(m);
                if (key != lastKey)
                {
                    lock (gate) { model = m; version++; }
                    lastKey = key;
                }
                int left = TickMs - (Environment.TickCount - now);
                if (left > 0) Thread.Sleep(left);
            }
            AppTrace.Write("worker end gen=" + gen.ToString() + " polls=" + polls.ToString());
            if (gen == generation) running = false;
        }
    }

    /// <summary>One reader per process: the native SDK keeps one player per media type (docs/57 R1b).</summary>
    internal static class Reader
    {
        public static readonly FactoryReader Shared = new FactoryReader();
    }

    /// <summary>400x240: replays MediaLayout for the worker's latest model (draw code as HelloNav 0.1.1 on the unit).</summary>
    internal sealed class MediaWidget : Widget
    {
        private readonly MediaWorker worker;
        private readonly WFTimer timer;
        private readonly ApproxMeasurer measurer = new ApproxMeasurer();
        private readonly Dictionary<string, Image> images = new Dictionary<string, Image>();
        private readonly Dictionary<string, ContiFontTypes.Fonts> fonts = new Dictionary<string, ContiFontTypes.Fonts>();
        private readonly string iconDir;
        private int painted = -1, paints;

        public MediaWidget(MediaWorker worker, string iconDir)
        {
            this.worker = worker;
            this.iconDir = iconDir;
            Size = new Size(MediaLayout.Width, MediaLayout.Height);
            Location = new Point(0, 0);
            BackColor = System.Drawing.Color.Black;
            timer = new WFTimer();
            timer.Interval = 200;
            timer.Tick += Guard.Timer("MediaTimer", new EventHandler(OnTick));
            timer.Enabled = true;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (worker.Version != painted) InvalidateWidget();
        }

        protected override void OnWidgetPaint(GraphicsContext gfx)
        {
            try { PaintContent(gfx); }
            catch (Exception ex) { AppTrace.Fail("paint", ex); }
        }

        private void PaintContent(GraphicsContext gfx)
        {
            base.OnWidgetPaint(gfx);
            int v = worker.Version;
            MediaModel m = worker.Model;
            List<DrawOp> ops = MediaLayout.Render(m, measurer);
            for (int i = 0; i < ops.Count; i++) Draw(gfx, ops[i]);
            painted = v;
            if (++paints <= 3) AppTrace.Write("paint #" + paints.ToString() + " screen=" + m.Kind.ToString() + " ops=" + ops.Count.ToString());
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
                    gfx.DrawLine(new Pen(c), op.X, op.Y, op.W, op.H);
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
                    Image img = Icon(op.Image);
                    if (img != null) gfx.DrawImage(img, op.X, op.Y);
                    break;
            }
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

        /// <summary>Icons are loaded once and kept (the same Image object every frame: CAFE caches by image).</summary>
        private Image Icon(string stem)
        {
            Image img;
            if (images.TryGetValue(stem, out img)) return img;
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

        public static void Open(string p, bool rotateAtLimit) { path = p; rotate = rotateAtLimit; }

        public static void Write(string s)
        {
            if (path == null) return;
            lock (gate)
            {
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
