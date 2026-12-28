// DriveApp: the live driving data screen, a standalone AppManager app of its own in the APPS menu (docs/65). Windows CE 6.0, .NET CF 3.5,
// C# 2.0. The host is VP2Media's (src/MediaApp/MediaApp.cs, proven on the unit) without everything that belongs to music.
//
//   VP2Drive.exe AUTO|MANUAL                    started by AppManager
//   VP2Drive.exe OUT_DIR probe SECONDS demo [drive] [events]
//                                               stick test: not registered, a SIMULATED drive for SECONDS (<= 90), the car is not asked anything; log
//                                               OUT_DIR\VP2DRIVE_LOG.TXT. With "drive": starts Drive.exe on OUT_DIR\STEPS.TXT for screenshots;
//                                               with "events": a drive that warms the engine up, heats the turbo and parks
//
// Six pages (docs/65 §2.10 to §2.12): live, engine, trip, last trips, 0-100, 60-100 with 80-120. A tap on the right half turns to the next one, on the left half back; holding for HoldMs starts again
// what the page adds up. Turning the DNA switch plays a pop-up over the page (docs/70), and so do an engine that has become warm and a hot turbo in a parked car; a touch ends it. CarWorker reads on its own thread; while another app is on the screen slowly, for the trip. No sound, no keys. Files only in this app's folder.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Continental.AppManagement;
using Continental.GUI;
using Continental.GUI.Resources;
using Continental.GUI.Widgets;
using Drive.Core;
using Media.Core;
using Microsoft.WindowsCE.Forms;
using NavLink.Core;
using Vp2Common;
using Vp2Media;
using WFTimer = System.Windows.Forms.Timer;

namespace Vp2DriveApp
{
    internal static class Program
    {
        public const string AppName = "VP2Drive";
        public const string Version = "0.11.1";

        private static ApplicationMgr appMgr;
        private static AppLifecycle lifecycle;
        private static WFTimer wdTimer;
        private static DriveScreen screen;
        private static CarWorker worker;
        private static bool closing;
        private static string driveDir;

        [MTAThread]
        private static int Main(string[] args)
        {
            bool probe = args.Length >= 4 && args[1] == "probe" && args[3] == "demo";
            if (!probe && args.Length > 1) return 2;                  // a stick test without "demo": the app must not ask the car from there
            string dir = probe ? args[0] : AppDir();
            AppTrace.Open(Path.Combine(dir, probe ? "VP2DRIVE_LOG.TXT" : "DriveTrace.txt"), !probe);
            AppTrace.Write("start " + AppName + " " + Version + (probe ? " probe" : " app") + " args=" + string.Join(" ", args));
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(OnUnhandled);
            uint up = unchecked((uint)Environment.TickCount);
            if (probe && up < 180000)
            {
                // A reset re-runs the attached stick at boot (docs/56 §6).
                AppTrace.Write("ABORT: uptime " + (up / 1000).ToString() + " s < 180 s (boot re-run of the stick); nothing called");
                return 3;
            }
            int rc = 0;
            IntPtr hwnd = IntPtr.Zero;
            LogLine log = new LogLine(AppTrace.Write);
            worker = probe ? new CarWorker(new SimulatedCar(Array.IndexOf(args, "events") > 0), CarScale.Car, Lang.It, log) : RealCar(log);
            try
            {
                if (probe)
                {
                    int seconds = Math.Max(5, Math.Min(90, int.Parse(args[2])));
                    Watchdog.Arm(seconds + 30, new Action<string>(AppTrace.Write));
                    screen = new DriveScreen(worker);
                    if (Array.IndexOf(args, "drive") > 0) { driveDir = dir; Once(3000, "ProbeDrive", new EventHandler(OnProbeDrive)); }
                    Once(seconds * 1000, "ProbeStop", new EventHandler(OnProbeStop));
                    ApplicationManager.DefaultScreen = screen;
                }
                else
                {
                    // docs/25 §5.2: hwnd, register, wndproc, screen, watchdog.
                    appMgr = new ApplicationMgr();
                    lifecycle = new AppLifecycle();
                    hwnd = ApplicationManager.GetAppHWnd();
                    appMgr.RegisterToAppManager(AppName, hwnd);
                    ApplicationManager.StartParameters = args;
                    ApplicationManager.RegisterAppWndProc(new WndProcCallback(OnWndProc));
                    screen = new DriveScreen(worker);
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
                worker.Stop();
                if (!probe) Cleanup(hwnd);
            }
            AppTrace.Write("end rc=" + rc.ToString());
            AppTrace.Now();
            return rc;
        }

        /// <summary>Apart, so that the stick test does not even load the factory's signal library.</summary>
        private static CarWorker RealCar(LogLine log)
        {
            CarWorker w = new CarWorker(new CarReader(log), CarScale.Car, Lang.It, log, new TripFiles(AppDir()));
            w.KeepWatching(CarWorker.LeaveAloneMs);
            return w;
        }

        public static string AppDir()
        {
            string cb = Assembly.GetExecutingAssembly().GetName().CodeBase;
            if (cb.StartsWith("file:///")) cb = cb.Substring(8);
            return Path.GetDirectoryName(cb.Replace('/', '\\'));
        }

        private static void Once(int ms, string name, EventHandler what)
        {
            WFTimer t = new WFTimer();
            t.Interval = ms;
            t.Tick += Guard.Timer(name, what);
            t.Enabled = true;
        }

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

        private static void OnWatchdogTick(object sender, EventArgs e) { lifecycle.RefreshWatchdog(ApplicationManager.GetAppHWnd()); }

        private static void OnWndProc(ref Microsoft.WindowsCE.Forms.Message msg)
        {
            try
            {
                if (msg.Msg != (int)AppMgrTypes.WM_APP_MANAGEMENT.WM_APPMGR_STOP_APP) return;
                AppTrace.Write("WM_APPMGR_STOP_APP");
                CloseScreen();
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

    internal sealed class DriveScreen : Continental.GUI.Screen
    {
        private readonly CarWorker worker;
        private readonly DriveWidget widget;

        public DriveScreen(CarWorker worker)
        {
            this.worker = worker;
            Size = new Size(DriveLayout.Width, DriveLayout.Height);
            Text = Program.AppName;
            BackColor = System.Drawing.Color.Black;
            widget = new DriveWidget(worker);
            Controls.Add(widget);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            AppTrace.Write("activated");
            widget.Back();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            AppTrace.Write("deactivated");
            worker.Pause();
            widget.Forget();
            base.OnDeactivate(e);
        }
    }

    /// <summary>400x240: replays the draw list of the worker's latest model, only what changed (media/core/Dirty.cs).</summary>
    internal sealed class DriveWidget : Widget
    {
        /// <summary>After a repaint the unit gets this much time for everything else, however fast the values change.</summary>
        private const int RestMs = 50, TickMs = 250;
        /// <summary>The pop-ups' images are sent so long after the screen has come up.</summary>
        private const int SendAfterMs = 1500;

        private readonly CarWorker worker;
        private readonly WFTimer timer;
        private readonly UnitFont measurer = new UnitFont();
        private readonly Dictionary<string, ImageResource> images = new Dictionary<string, ImageResource>();
        private readonly Dictionary<string, ContiFontTypes.Fonts> fonts = new Dictionary<string, ContiFontTypes.Fonts>();
        private readonly Dictionary<int, Pen> pens = new Dictionary<int, Pen>();
        private readonly EventHandler refresh, finished;
        private readonly Canvas canvas = new Canvas();
        private readonly PopupPlayer pops = new PopupPlayer(Path.Combine(Program.AppDir(), "ICONS"), SendAfterMs, AppTrace.Write);
        private readonly Meter own = new Meter(), whole = new Meter(), pixels = new Meter();
        private DriveModel shown, old;           // old: from before our screen came back, says nothing about the switch now
        private int warmed;                      // DriveModel.Warmed as last seen
        private string minute = "";
        private bool here = true, painting;
        private int paints, asked, restedAt = Environment.TickCount;

        public DriveWidget(CarWorker worker)
        {
            this.worker = worker;
            refresh = new EventHandler(OnChanged);
            finished = new EventHandler(OnPainted);
            worker.Changed += new EventHandler(OnWorker);
            Size = new Size(DriveLayout.Width, DriveLayout.Height);
            Location = new Point(0, 0);
            BackColor = System.Drawing.Color.Black;
            timer = new WFTimer();
            timer.Interval = TickMs;
            timer.Tick += Guard.Timer("DriveTimer", new EventHandler(OnTick));
            timer.Enabled = true;
            MouseDown += new MouseEventHandler(OnPress);
            MouseUp += new MouseEventHandler(OnRelease);
        }

        /// <summary>A finger that stays this long means "start again".</summary>
        private const int HoldMs = 800;
        private int pressedAt;
        private bool pressed;

        private void OnPress(object sender, MouseEventArgs e) { pressed = true; pressedAt = Environment.TickCount; }

        private void OnRelease(object sender, MouseEventArgs e)
        {
            try
            {
                int ms = pressed ? unchecked(Environment.TickCount - pressedAt) : 0;
                pressed = false;
                if (pops.On) { pops.Close(); Refresh(); }
                else if (ms >= HoldMs) worker.StartAgain();
                else worker.Turn(e.X < DriveLayout.Width / 2);
                AppTrace.Write((ms >= HoldMs ? "held " : "tap ") + ms.ToString() + " ms at " + e.X.ToString() + "," + e.Y.ToString());
            }
            catch (Exception ex) { AppTrace.Fail("release", ex); }
        }

        private void OnTick(object sender, EventArgs e)
        {
            int now = Environment.TickCount;
            if (here && pops.FilmOn) { if (!painting || unchecked(now - asked) > Canvas.AgainMs) Refresh(); }
            else if (here)
            {
                worker.Check(now, DateTime.Now);
                if (worker.Model != shown) Refresh();
                else Ask(canvas.Again(now));
                if (!painting && pops.Send(now)) InvalidateWidget(PopupPlayer.Corner);
            }
            if (!pops.FilmOn) AppTrace.Idle(now);
        }

        /// <summary>Worker thread.</summary>
        private void OnWorker(object sender, EventArgs e)
        {
            try { BeginInvoke(refresh); }
            catch (Exception) { }                  // no window yet, or no more
        }

        private void OnChanged(object sender, EventArgs e)
        {
            // A picture that comes too early is not lost: the next one is 150 ms away, and the timer looks too.
            try { if (here && !painting && (worker.Model.Dna != shown.Dna || !worker.Model.Parking.Same(shown.Parking) || unchecked(Environment.TickCount - restedAt) >= RestMs) && worker.Model != shown) Refresh(); }
            catch (Exception ex) { AppTrace.Fail("refresh", ex); }
        }

        private void Refresh()
        {
            shown = worker.Model;
            if (shown.Clock != minute) { minute = shown.Clock; canvas.Lost(); }      // once a minute everything, whatever happened to the screen
            int now = Environment.TickCount;
            if (shown != old) Tell(now);
            Ask(canvas.Show(pops.Over(new PopupPlayer.Page(PageOps), now), now));
            int tick = pops.FilmOn ? PopupPlayer.FilmTickMs : TickMs;
            if (timer.Interval != tick) timer.Interval = tick;
        }

        /// <summary>What the car says to the pop-ups.</summary>
        private void Tell(int now)
        {
            pops.Park(shown.Parking, shown.Night, shown.Clock);
            pops.Feed(shown.Dna, now);
            if (shown.Warmed > warmed) { warmed = shown.Warmed; pops.Warm(); }
            pops.Cool(shown.Hot, shown.CoolS, now);
        }

        private List<DrawOp> PageOps() { return DriveLayout.Render(shown, measurer); }

        private void Ask(Area a) { if (!a.Empty) InvalidateWidget(new Rectangle(a.X, a.Y, a.W, a.H)); }

        public void Back()
        {
            here = true;
            painting = false;
            pops.Back(Environment.TickCount);
            old = worker.Model;
            warmed = Math.Max(warmed, old.Warmed);
            canvas.Lost();
            Refresh();
        }

        public void Forget()
        {
            here = false;
            pressed = false;
            pops.Forget();
            timer.Interval = TickMs;
            Summary();
            canvas.Lost();
        }

        protected override void OnWidgetPaint(GraphicsContext gfx)
        {
            try
            {
                if (here) worker.Seen();
                PaintContent(gfx);
            }
            catch (Exception ex) { AppTrace.Fail("paint", ex); }
        }

        private void PaintContent(GraphicsContext gfx)
        {
            base.OnWidgetPaint(gfx);
            int t0 = Environment.TickCount;
            if (canvas.Ops == null) { shown = worker.Model; canvas.Show(PageOps(), t0); }
            if (here) pops.SendNow(gfx);
            RectangleF c = gfx.ClipBounds;
            Area clip = Area.Whole.Cut(new Area((int)Math.Max(0, c.X), (int)Math.Max(0, c.Y), (int)Math.Min(4000, Math.Ceiling(c.Width)), (int)Math.Min(4000, Math.Ceiling(c.Height))));
            List<DrawOp> ops = canvas.Paint(clip);
            for (int i = 0; i < ops.Count; i++) Draw(gfx, ops[i]);
            int ms = unchecked(Environment.TickCount - t0);
            paints++;
            own.Add(ms);
            pixels.Add(clip.W * clip.H);
            asked = t0;
            if (paints <= 12) AppTrace.Write("paint #" + paints.ToString() + " " + clip.ToString() + " ops=" + ops.Count.ToString() + " " + ms.ToString() + " ms");
            painting = true;
            BeginInvoke(finished);                 // arrives when the framework has finished the picture (docs/64)
            if (paints % 500 == 0) Summary();
        }

        private void OnPainted(object sender, EventArgs e)
        {
            painting = false;
            restedAt = Environment.TickCount;
            whole.Add(unchecked(restedAt - asked));
            if (here && pops.Painted(unchecked(restedAt - asked))) Refresh();
            else if (here && pops.Urgent && pops.Send(restedAt)) InvalidateWidget(PopupPlayer.Corner);
        }

        private void Summary()
        {
            if (own.Count == 0) return;
            AppTrace.Write("paints=" + paints.ToString() + " own=" + own.ToString() + " whole=" + whole.ToString() + " ms pixels=" + pixels.ToString() + " (mean/max of " + own.Count.ToString()
                + ") managed=" + (GC.GetTotalMemory(false) / 1024).ToString() + " KB");
            own.Reset(); whole.Reset(); pixels.Reset();
        }

        private void Draw(GraphicsContext gfx, DrawOp op)
        {
            Color c = Color.FromArgb(unchecked((int)op.Color));
            if (op.Kind == DrawKind.Rect) gfx.FillRectangle(c, op.X, op.Y, op.W, op.H);
            else if (op.Kind == DrawKind.Line) gfx.DrawLine(PenFor(c, op.LineW), op.X, op.Y, op.W, op.H);
            else if (op.Kind == DrawKind.Image)
            {
                if (pops.Draw(gfx, op)) return;
                ImageResource img = Uploaded(op.Image);
                if (img != null) img.Draw(gfx, op.X, op.Y);          // uploads once, then draws the HMI's copy (docs/59 §12)
            }
            else if (op.Kind == DrawKind.Text && op.Text.Length > 0)
            {
                // The StringFormat overload draws nothing on the unit (HelloNav 0.1.0): align by the font's widths.
                int tw = Math.Min(op.W, measurer.Width(op.Text, op.FontPx));
                int x = op.Align == NavLink.Core.Align.Center ? op.X + (op.W - tw) / 2 : op.Align == NavLink.Core.Align.Right ? op.X + op.W - tw : op.X;
                gfx.DrawString(op.Text, FontFor(op.Font), c, new RectangleF(x, op.Y, op.X + op.W - x + 4, Math.Max(op.H, op.FontPx * 3 / 2)));
            }
        }

        /// <summary>The trail's colours are few (DriveLayout): each native pen is made once.</summary>
        private Pen PenFor(Color c, int width)
        {
            Pen p;
            if (!pens.TryGetValue(c.ToArgb(), out p)) { p = new Pen(c, width); pens[c.ToArgb()] = p; }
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

        private ImageResource Uploaded(string stem)
        {
            ImageResource r;
            if (images.TryGetValue(stem, out r)) return r;
            string p = Path.Combine(Path.Combine(Program.AppDir(), "ICONS"), stem + ".png");
            try { r = new ImageResource(new Bitmap(p)); }
            catch (Exception ex) { r = null; AppTrace.Fail("image " + stem, ex); }
            images[stem] = r;
            return r;
        }
    }
}
