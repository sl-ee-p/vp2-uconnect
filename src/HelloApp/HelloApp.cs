// HelloApp.cs - minimal Uconnect LIVE plugin for research (design target: 12.00.24.01 host, .NET CF 3.5).
//
// NOT COMPILED, NOT RUN, NOT INSTALLED. Every call below was checked by hand against the typed signatures decoded from the
// 12.x assemblies (see docs/11-hello-world-design.md, "signature check"). No sockets, threads, P/Invoke, CAN, vehicle signals,
// Bluetooth or phone communication. Written from the API facts, not from the PhoneMirror source.
//
// Build (when a compiler is available), from a directory with the extracted references:
//   csc /noconfig /nostdlib+ /target:library /optimize+ /out:HelloApp.dll
//       /reference:<mscorlib 3.5 CE> /reference:<System> /reference:<System.Drawing> /reference:<System.Windows.Forms>
//       /reference:<Microsoft.WindowsCE.Forms> /reference:<Continental.ConfigurationLibrary> /reference:<Continental.GUI>
//       /reference:<UConnect.Utility> HelloApp.cs

using System;
using System.Drawing;
using System.Reflection;
using Continental.GUI;
using Continental.GUI.Widgets;
using UConnect.Utility;
using UConnect.Utility.PlugIn;
using CButton = Continental.GUI.Widgets.Button;

[assembly: AssemblyTitle("Hello plugin (research)")]
[assembly: AssemblyVersion("0.2.0.0")]

namespace HelloApp
{
    /// <summary>
    /// Plugin entry point. The descriptor's key 7 must be exactly "HelloApp.HelloPlugin".
    /// 0.2 (docs/68 §12): shaped like the factory EcoDrivePlugIn, which the 5.18.2 host shows. Init calls base Init then
    /// base Start. The widget is created lazily. No member lets an exception reach the host: in 0.1 a throw in
    /// InitOnHMIThread (called at boot in a host loop without a catch) is the leading suspect for the missing tile.
    /// Each step is traced (see Trace).
    /// </summary>
    public sealed class HelloPlugin : PlugIn
    {
        private HelloWidget widget;
        private bool inFocus;

        public HelloPlugin() { Trace.Write("ctor"); }

        // ---- abstract members of PlugIn (12.x): all overridden ----
        public override Widget ApplicationWidget { get { EnsureWidget(); return widget; } }
        public override void UpdateLanguage() { Trace.Write("UpdateLanguage"); }
        public override void ApplicationGoTo(int where) { Trace.Write("ApplicationGoTo " + where.ToString()); }
        public override AppVisualInfo GetInfo()
        {
            Trace.Write("GetInfo");
            return new AppVisualInfo(new WidgetData(), AppCode);
        }
        public override void ApplicationExit() { Trace.Write("ApplicationExit"); }
        public override bool UpdateStarted() { return true; }
        public override bool UpdateFinished() { return true; }
        public override void ManageHardBack() { Trace.Write("ManageHardBack"); CloseToMenu(); }
        public override void PopupResponse(int code, int popupId) { }
        public override void StartOperations() { Trace.Write("StartOperations"); }
        public override void InitOnHMIThread() { Trace.Write("InitOnHMIThread"); }   // no UI at boot (G6 no-op variant)
        protected override void OnMsgReceived(object sender, MsgEventArgs e) { }

        // ---- optional virtuals ----
        public override bool IsAppInFocus
        {
            get { return inFocus; }
            set { inFocus = value; }
        }

        public override void Init()
        {
            Trace.Write("Init appCode=" + AppCode.ToString());
            try
            {
                base.Init();
                base.Start();     // as EcoDrivePlugIn.Init does
                Trace.Write("Init done");
            }
            catch (Exception ex) { Trace.Fail("Init", ex); }
        }

        public override void Start()
        {
            Trace.Write("Start");
            try
            {
                base.Start();
                EnsureWidget();
                if (widget == null) return;
                // Hand the screen to this plugin (argument meanings copied from the factory call pattern; unverified):
                CommunicationEventArgs args = new CommunicationEventArgs(
                    AppCode, 1, (Continental.GUI.Resources.ImageResource)null, null, 0, CommunicationCode.Forward, null);
                args.HardBackIsManagedByApp = true;
                OnApplicationCommunication(this, args);
                Trace.Write("Start done");
            }
            catch (Exception ex) { Trace.Fail("Start", ex); }
        }

        public override void Stop()
        {
            try { base.Stop(); } catch (Exception ex) { Trace.Fail("Stop", ex); }
        }

        public override void ReInit()
        {
            try { base.ReInit(); } catch (Exception ex) { Trace.Fail("ReInit", ex); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && widget != null)
            {
                widget.Dispose();
                widget = null;
            }
            base.Dispose(disposing);
        }

        /// <summary>Convention used by the factory plugins (e.g. DeezerApp); not seen being called by the 12.x host.</summary>
        public static string OnLoadInfo() { return "HelloApp.HelloPlugin"; }

        // ---- helpers ----
        private void EnsureWidget()
        {
            if (widget != null) return;
            try
            {
                widget = new HelloWidget(new EventHandler(OnCloseRequested));
                Trace.Write("widget created");
            }
            catch (Exception ex) { widget = null; Trace.Fail("EnsureWidget", ex); }
        }

        private void OnCloseRequested(object sender, EventArgs e) { CloseToMenu(); }

        private void CloseToMenu()
        {
            try
            {
                OnApplicationCommunication(
                    this,
                    new CommunicationEventArgs(AppCode, CommunicationCode.Back, (PopupData)null));
            }
            catch (Exception ex) { Trace.Fail("CloseToMenu", ex); }
        }
    }

    /// <summary>
    /// Appends one line per lifecycle step to the plugin's DATA folder (the host's own data folder, PROG → DATA, at most
    /// 16 KB) and, when a stick is mounted, to \Hard Disk\HelloTrace.txt. It never throws.
    /// </summary>
    internal static class Trace
    {
        private const string DataFile = "\\Applications\\UConnectApp\\DATA\\HelloTrace.txt";
        private const string StickFile = "\\Hard Disk\\HelloTrace.txt";
        private const long MaxBytes = 16 * 1024;

        public static void Write(string line)
        {
            string text = DateTime.Now.ToString("yyMMdd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)
                + " " + line;
            Append(DataFile, text);
            if (System.IO.Directory.Exists("\\Hard Disk")) Append(StickFile, text);
        }

        public static void Fail(string where, Exception ex)
        {
            Write("EXC " + where + ": " + ex.GetType().FullName + ": " + ex.Message);
            Write("   " + ex.StackTrace);
        }

        private static void Append(string path, string text)
        {
            try
            {
                System.IO.FileInfo fi = new System.IO.FileInfo(path);
                if (fi.Exists && fi.Length > MaxBytes) return;
                using (System.IO.StreamWriter w = new System.IO.StreamWriter(path, true))
                {
                    w.WriteLine(text);
                }
            }
            catch (Exception) { }
        }
    }

    /// <summary>400x240 screen: one text label, a tap counter, a Tap button and a Close button.</summary>
    internal sealed class HelloWidget : Widget
    {
        private readonly CButton tapButton;
        private readonly CButton closeButton;
        private int taps;

        public HelloWidget(EventHandler onClose)
        {
            Size = new Size(400, 240);
            Location = new Point(0, 0);
            BackColor = System.Drawing.Color.Black;

            tapButton = new CButton();
            tapButton.Text = "Tap";
            tapButton.ButtonStyle = ButtonStyles.FixedHeight44WithShadow;
            tapButton.Size = new Size(150, 50);
            tapButton.Location = new Point(30, 160);
            tapButton.Click += new EventHandler(TapClicked);
            Controls.Add(tapButton);

            closeButton = new CButton();
            closeButton.Text = "Close";
            closeButton.ButtonStyle = ButtonStyles.FixedHeight44WithShadow;
            closeButton.Size = new Size(150, 50);
            closeButton.Location = new Point(220, 160);
            closeButton.Click += onClose;
            Controls.Add(closeButton);
        }

        private void TapClicked(object sender, EventArgs e)
        {
            taps++;
            InvalidateWidget();
        }

        protected override void OnWidgetPaint(GraphicsContext gfx)
        {
            base.OnWidgetPaint(gfx);
            gfx.FillRectangle(System.Drawing.Color.FromArgb(24, 24, 48), new Rectangle(0, 0, Width, Height));
            // DrawString takes the nested enum Continental.GUI.ContiFontTypes.Fonts (not the Continental.GUI.Resources.Fonts class).
            gfx.DrawString("Hello from a custom plugin", ContiFontTypes.Fonts.FONT_26R,
                System.Drawing.Color.White, new RectangleF(10f, 50f, 380f, 40f));
            gfx.DrawString("Taps: " + taps.ToString(), ContiFontTypes.Fonts.FONT_24R,
                System.Drawing.Color.FromArgb(255, 140, 0), new RectangleF(10f, 100f, 380f, 36f));
        }
    }
}
