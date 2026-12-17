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
[assembly: AssemblyVersion("0.1.0.0")]

namespace HelloApp
{
    /// <summary>Plugin entry point. The descriptor's key 7 must be exactly "HelloApp.HelloPlugin".</summary>
    public sealed class HelloPlugin : PlugIn
    {
        private HelloWidget widget;
        private bool inFocus;

        // ---- abstract members of PlugIn (12.x): all overridden ----
        public override Widget ApplicationWidget { get { return widget; } }
        public override void UpdateLanguage() { }
        public override void ApplicationGoTo(int where) { }
        public override AppVisualInfo GetInfo() { return new AppVisualInfo(new WidgetData(), AppCode); }
        public override void ApplicationExit() { }
        public override bool UpdateStarted() { return true; }
        public override bool UpdateFinished() { return true; }
        public override void ManageHardBack() { CloseToMenu(); }
        public override void PopupResponse(int code, int popupId) { }
        public override void StartOperations() { }
        public override void InitOnHMIThread() { EnsureWidget(); }
        protected override void OnMsgReceived(object sender, MsgEventArgs e) { }

        // ---- optional virtuals ----
        public override bool IsAppInFocus
        {
            get { return inFocus; }
            set { inFocus = value; }
        }

        public override void Init()
        {
            base.Init();          // deliberately no UI, threads or I/O here
        }

        public override void Start()
        {
            base.Start();
            EnsureWidget();
            // Hand the screen to this plugin (argument meanings copied from the factory call pattern; unverified):
            CommunicationEventArgs args = new CommunicationEventArgs(
                AppCode, 1, (Continental.GUI.Resources.ImageResource)null, null, 0, CommunicationCode.Forward, null);
            args.HardBackIsManagedByApp = true;
            OnApplicationCommunication(this, args);
        }

        public override void Stop() { base.Stop(); }
        public override void ReInit() { base.ReInit(); }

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
            if (widget == null)
            {
                widget = new HelloWidget(new EventHandler(OnCloseRequested));
            }
        }

        private void OnCloseRequested(object sender, EventArgs e) { CloseToMenu(); }

        private void CloseToMenu()
        {
            OnApplicationCommunication(
                this,
                new CommunicationEventArgs(AppCode, CommunicationCode.Back, (PopupData)null));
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
