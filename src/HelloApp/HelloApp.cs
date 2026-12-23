// HelloApp.cs - minimal Uconnect LIVE plugin (12.00.24.01 host, LIVE 5.18.2, .NET CF 3.5).
//
// 0.2 RAN ON THE OWNER'S UNIT (2026-12-21): tile in the LIVE menu, own screen, Tap counter (docs/02-plugin-guide.md).
// 0.3 is the same plugin on PluginKit's SafePlugin (src/PluginKit/SafePlugin.cs), which now holds the 0.2 rules,
// per-version trace isolation (Hello_v0_3_0Trace.txt), and paint/event exception guards.
// No sockets, threads, P/Invoke, CAN, vehicle signals, Bluetooth or phone communication.
//
// Build, stick, install: tools/vp2plug.py (metadata in plugin.json next to this file).

using System;
using System.Drawing;
using Continental.GUI;
using Continental.GUI.Widgets;
using PluginKit;
using CButton = Continental.GUI.Widgets.Button;

namespace HelloApp
{
    /// <summary>Plugin entry point. The descriptor's key 7 must be exactly "HelloApp.HelloPlugin".</summary>
    public sealed class HelloPlugin : SafePlugin
    {
        protected override string TraceName { get { return "Hello"; } }

        protected override string TraceVersion { get { return "v0_3_0"; } }

        protected override Widget CreateWidget() { return new HelloWidget(Trace, CloseHandler); }

        /// <summary>Convention used by the factory plugins (e.g. DeezerApp); not seen being called by the 12.x host.</summary>
        public static string OnLoadInfo() { return "HelloApp.HelloPlugin"; }
    }

    /// <summary>400x240 screen: one text label, a tap counter, a Tap button and a Close button.</summary>
    internal sealed class HelloWidget : Widget
    {
        private readonly PluginTrace trace;
        private readonly CButton tapButton;
        private readonly CButton closeButton;
        private readonly SafePaintAction paintBody;
        private int taps;

        public HelloWidget(PluginTrace trace, EventHandler onClose)
        {
            this.trace = trace;
            this.paintBody = new SafePaintAction(PaintContent);

            Size = new Size(400, 240);
            Location = new Point(0, 0);
            BackColor = System.Drawing.Color.Black;

            tapButton = new CButton();
            tapButton.Text = "Tap";
            tapButton.ButtonStyle = ButtonStyles.FixedHeight44WithShadow;
            tapButton.Size = new Size(150, 50);
            tapButton.Location = new Point(30, 160);
            tapButton.Click += SafePlugin.GuardEvent(trace, "HelloTapClick", new EventHandler(TapClicked));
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
            SafePlugin.GuardPaint(trace, "HelloPaint", gfx, paintBody);
        }

        private void PaintContent(GraphicsContext gfx)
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
