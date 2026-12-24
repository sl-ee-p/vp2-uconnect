// HelloNavApp.cs - NavLink v1 navigation screen as a Uconnect LIVE plugin (12.00.24.01, LIVE 5.18.2, .NET CF 3.5, C# 2.0).
//
// The phone computes the route; this plugin polls it over the PCF link (HTTP to 192.168.1.1:80 only, src/NavProbe/PcfHttp.cs)
// with the portable client in navlink/core and draws the core's 400x240 draw list (navlink/core/Layout.cs) in its widget.
// Protocol proven on the car with NavProbe.exe (docs/03, 2026-12-24); this is the same core and transport in the host.
//
// Threads: one worker (SafePlugin.RunSafeThread) runs the client while the screen is open and in focus, 30 min at most;
// it publishes a DisplayModel under a lock. A WinForms timer on the HMI thread repaints only when the model changed.
// No CAN, vehicle signals, P/Invoke, files outside the plugin folder (trace via PluginTrace), or other hosts.
// Close: the BACK key (ManageHardBack -> CloseToMenu). Build/install: tools/vp2plug.py (plugin.json next to this file).

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using Continental.GUI;
using Continental.GUI.Widgets;
using NavLink.Core;
using PluginKit;
using Vp2Nav;
using WFTimer = System.Windows.Forms.Timer;

namespace HelloNav
{
    /// <summary>Plugin entry point. The descriptor's key 7 must be exactly "HelloNav.HelloNavPlugin".</summary>
    public sealed class HelloNavPlugin : SafePlugin
    {
        private NavWorker worker;
        private bool started;

        protected override string TraceName { get { return "HelloNav"; } }

        protected override string TraceVersion { get { return "v0_1_1"; } }

        protected override long TraceMaxBytes { get { return 32 * 1024; } }

        private NavWorker Worker
        {
            get { if (worker == null) worker = new NavWorker(Trace); return worker; }
        }

        protected override Widget CreateWidget() { return new NavWidget(Trace, Worker); }

        protected override void OnStarted() { started = true; Worker.Start(); }

        protected override void OnStopped() { started = false; Worker.Stop("stopped"); }

        protected override void OnFocusChanged(bool focused)
        {
            if (!focused) Worker.Stop("focus lost");
            else if (started) Worker.Start();
        }

        protected override void OnDisposing() { if (worker != null) worker.Stop("disposed"); }

        public static string OnLoadInfo() { return "HelloNav.HelloNavPlugin"; }
    }

    /// <summary>Runs the NavLink client on a background thread and publishes what the screen should show.</summary>
    internal sealed class NavWorker
    {
        private const int MaxRunMs = 30 * 60 * 1000;
        private readonly PluginTrace trace;
        private readonly object gate = new object();
        private DisplayModel model;
        private int version;
        private volatile int generation;
        private volatile bool running;

        public NavWorker(PluginTrace trace)
        {
            this.trace = trace;
            model = DisplayBuilder.Build(new NavLinkClient(new ClientConfig()).Snapshot(0), Config());
            model.Night = true;
        }

        public static DisplayConfig Config()
        {
            DisplayConfig c = new DisplayConfig();
            c.Language = Lang.It;
            c.UnitNightHint = true;
            return c;
        }

        public int Version { get { lock (gate) { return version; } } }

        public DisplayModel Model { get { lock (gate) { return model; } } }

        public void Start()
        {
            if (running) return;
            running = true;
            int gen = ++generation;
            trace.Write("NavWorker start gen=" + gen.ToString());
            SafePlugin.RunSafeThread(trace, "NavWorker", new SafeStateAction(Loop), gen);
        }

        public void Stop(string why)
        {
            if (!running) return;
            running = false;
            generation++;
            trace.Write("NavWorker stop (" + why + ")");
        }

        private void Loop(object state)
        {
            int gen = (int)state;
            NavLinkClient client = new NavLinkClient(new ClientConfig());
            DisplayConfig dc = Config();
            int t0 = Environment.TickCount;
            client.Start(0);
            string lastKey = null;
            LinkState lastLink = LinkState.Stopped;
            while (running && gen == generation && Environment.TickCount - t0 < MaxRunMs)
            {
                long now = Environment.TickCount - t0;
                Request r = client.Tick(now);
                if (r != null)
                {
                    int status;
                    byte[] body;
                    string err = PcfHttp.Get(PcfHttp.Phone, r.PathAndQuery, 2500, Limits.MaxBodyBytes, out status, out body);
                    now = Environment.TickCount - t0;
                    if (err != null) client.OnTransportError(r.Id, now, err);
                    else client.OnResponse(r.Id, now, status, body);
                }
                now = Environment.TickCount - t0;
                ClientSnapshot snap = client.Snapshot(now);
                if (snap.Link != lastLink)
                {
                    trace.Write("NavLink " + lastLink.ToString() + " -> " + snap.Link.ToString() + (snap.LastError.Length > 0 ? " (" + snap.LastError + ")" : ""));
                    lastLink = snap.Link;
                }
                DisplayModel m = DisplayBuilder.Build(snap, dc);
                m.Night = true;   // only the night icon set is shipped (black background, as the factory screens)
                string key = Key(m);
                if (key != lastKey)
                {
                    lock (gate) { model = m; version++; }
                    lastKey = key;
                }
                Thread.Sleep(50);
            }
            ClientCounters k = client.Counters;
            trace.Write("NavWorker end gen=" + gen.ToString() + " req=" + k.Requests.ToString() + " acc=" + k.Accepted.ToString()
                + " inv=" + k.Invalid.ToString() + " terr=" + k.TransportErrors.ToString() + " tmo=" + k.Timeouts.ToString());
            if (gen == generation) running = false;
        }

        /// <summary>Everything the layout reads; a change means a repaint.</summary>
        private static string Key(DisplayModel m)
        {
            return m.Kind.ToString() + "|" + m.Dimmed + "|" + m.Approaching + "|" + m.ProximityPermille.ToString() + "|" + m.Indicator.ToString()
                + "|" + m.IconKey + "|" + m.DistValue + "|" + m.DistUnit + "|" + m.Road + "|" + m.CurRoad + "|" + m.EtaLabel + "|" + m.Eta
                + "|" + m.RemTime + "|" + m.RemDist + "|" + m.Title + "|" + m.Subtitle + "|" + m.StaleNote + "|" + m.LimitKmh.ToString();
        }
    }

    /// <summary>400x240 screen: replays Layout.Render for the worker's latest model.</summary>
    internal sealed class NavWidget : Widget
    {
        private readonly PluginTrace trace;
        private readonly NavWorker worker;
        private readonly SafePaintAction paintBody;
        private readonly WFTimer timer;
        private readonly ApproxMeasurer measurer = new ApproxMeasurer();
        private readonly Dictionary<string, Image> images = new Dictionary<string, Image>();
        private readonly Dictionary<string, ContiFontTypes.Fonts> fonts = new Dictionary<string, ContiFontTypes.Fonts>();
        private readonly string iconDir;
        private int painted = -1;
        private int paints;

        public NavWidget(PluginTrace trace, NavWorker worker)
        {
            this.trace = trace;
            this.worker = worker;
            this.paintBody = new SafePaintAction(PaintContent);
            Size = new Size(Layout.Width, Layout.Height);
            Location = new Point(0, 0);
            BackColor = System.Drawing.Color.Black;
            iconDir = IconDir();
            trace.Write("NavWidget icons=" + iconDir);
            timer = new WFTimer();
            timer.Interval = 200;
            timer.Tick += SafePlugin.GuardTimer(trace, "NavTimer", new EventHandler(OnTick));
            timer.Enabled = true;
        }

        private static string IconDir()
        {
            string cb = Assembly.GetExecutingAssembly().GetName().CodeBase;
            if (cb.StartsWith("file:///")) cb = cb.Substring(8);
            return Path.Combine(Path.GetDirectoryName(cb.Replace('/', '\\')), "ICONS");
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (worker.Version != painted) InvalidateWidget();
        }

        protected override void OnWidgetPaint(GraphicsContext gfx)
        {
            SafePlugin.GuardPaint(trace, "NavPaint", gfx, paintBody);
        }

        private void PaintContent(GraphicsContext gfx)
        {
            base.OnWidgetPaint(gfx);
            int v = worker.Version;
            DisplayModel m = worker.Model;
            List<DrawOp> ops = Layout.Render(m, measurer);
            for (int i = 0; i < ops.Count; i++) Draw(gfx, ops[i]);
            painted = v;
            if (++paints <= 3) trace.Write("NavPaint #" + paints.ToString() + " screen=" + m.Kind.ToString() + " ops=" + ops.Count.ToString());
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
                    // 0.1.0 on the unit: the StringFormat overload drew nothing. The 4-argument form is the one HelloApp
                    // uses; align by the layout's own width estimate and give the box room (CAFE may drop clipped lines).
                    int tw = Math.Min(op.W, measurer.Width(op.Text, op.FontPx));
                    int x = op.Align == Align.Center ? op.X + (op.W - tw) / 2 : op.Align == Align.Right ? op.X + op.W - tw : op.X;
                    int h = Math.Max(op.H, op.FontPx * 3 / 2);
                    gfx.DrawString(op.Text, Font(op.Font), c, new RectangleF(x, op.Y, op.X + op.W - x + 4, h));
                    break;
                case DrawKind.Image:
                    Image img = Icon(op.Image);
                    if (img != null) gfx.DrawImage(img, op.X, op.Y);
                    break;
            }
        }

        private ContiFontTypes.Fonts Font(string name)
        {
            ContiFontTypes.Fonts f;
            if (fonts.TryGetValue(name, out f)) return f;
            try { f = (ContiFontTypes.Fonts)Enum.Parse(typeof(ContiFontTypes.Fonts), name, false); }
            catch (ArgumentException) { f = ContiFontTypes.Fonts.FONT_24R; trace.Write("font missing " + name); }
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
            catch (Exception ex) { img = null; trace.Write("icon " + stem + ": " + ex.GetType().Name); }
            if (img == null) trace.Write("icon missing " + stem);
            images[stem] = img;
            return img;
        }
    }
}
