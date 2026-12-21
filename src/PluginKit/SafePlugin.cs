// SafePlugin.cs - PluginKit base class for Uconnect LIVE plugins (12.00.24.01, LIVE 5.18.2, .NET CF 3.5, C# 2.0 syntax).
//
// It carries the HelloApp 0.2 rules that made a plugin show on the unit (docs/02-plugin-guide.md §5):
//   - Init() = base.Init(); base.Start(); as the factory EcoDrivePlugIn does;
//   - InitOnHMIThread() builds no UI (the host calls it at boot in a loop without a catch);
//   - the widget is created lazily on the first ApplicationWidget read or on Start (tap);
//   - no override lets an exception reach the host;
//   - every lifecycle step is traced (PluginTrace).
// A plugin derives from SafePlugin, names itself (TraceName), builds its widget (CreateWidget) and optionally overrides the
// On* hooks. The class named in the descriptor's key 7 is the derived class.
//
// Compiled into each plugin's own assembly (no shared DLL on the unit), by tools/vp2plug.py.

using System;
using Continental.GUI;
using Continental.GUI.Widgets;
using UConnect.Utility;
using UConnect.Utility.PlugIn;

namespace PluginKit
{
    public abstract class SafePlugin : PlugIn
    {
        private Widget widget;
        private bool inFocus;
        private PluginTrace trace;

        protected SafePlugin()
        {
            Trace.Write("ctor");
        }

        /// <summary>Short name used for the trace file (DATA\&lt;TraceName&gt;Trace.txt).</summary>
        protected abstract string TraceName { get; }

        /// <summary>Builds the plugin's 400x240 widget. Called on the HMI thread, at most once until DisposeWidget.</summary>
        protected abstract Widget CreateWidget();

        /// <summary>Called after the host's Init (no UI here).</summary>
        protected virtual void OnInit() { }

        /// <summary>Called when the user opens the plugin, after the widget is shown.</summary>
        protected virtual void OnStarted() { }

        /// <summary>Called on Stop.</summary>
        protected virtual void OnStopped() { }

        /// <summary>Hardware back: default closes to the LIVE menu.</summary>
        protected virtual void OnBack() { CloseToMenu(); }

        protected virtual void OnLanguageChanged() { }

        protected virtual void OnMessage(MsgEventArgs e) { }

        protected PluginTrace Trace
        {
            get
            {
                if (trace == null) trace = new PluginTrace(TraceNameSafe());
                return trace;
            }
        }

        // ---- abstract members of PlugIn (12.x): all overridden, none throws ----
        public override Widget ApplicationWidget
        {
            get { EnsureWidget(); return widget; }
        }

        public override void UpdateLanguage()
        {
            Trace.Write("UpdateLanguage");
            try { OnLanguageChanged(); } catch (Exception ex) { Trace.Fail("UpdateLanguage", ex); }
        }

        public override void ApplicationGoTo(int where) { Trace.Write("ApplicationGoTo " + where.ToString()); }

        public override AppVisualInfo GetInfo()
        {
            Trace.Write("GetInfo");
            return new AppVisualInfo(new WidgetData(), AppCode);
        }

        public override void ApplicationExit() { Trace.Write("ApplicationExit"); }
        public override bool UpdateStarted() { return true; }
        public override bool UpdateFinished() { return true; }

        public override void ManageHardBack()
        {
            Trace.Write("ManageHardBack");
            try { OnBack(); } catch (Exception ex) { Trace.Fail("ManageHardBack", ex); }
        }

        public override void PopupResponse(int code, int popupId) { }
        public override void StartOperations() { Trace.Write("StartOperations"); }
        public override void InitOnHMIThread() { Trace.Write("InitOnHMIThread"); }

        protected override void OnMsgReceived(object sender, MsgEventArgs e)
        {
            try { OnMessage(e); } catch (Exception ex) { Trace.Fail("OnMsgReceived", ex); }
        }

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
                OnInit();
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
                // Hand the screen to this plugin (argument pattern from the factory plugins; works on the unit with HelloApp 0.2).
                CommunicationEventArgs args = new CommunicationEventArgs(
                    AppCode, 1, (Continental.GUI.Resources.ImageResource)null, null, 0, CommunicationCode.Forward, null);
                args.HardBackIsManagedByApp = true;
                OnApplicationCommunication(this, args);
                OnStarted();
                Trace.Write("Start done");
            }
            catch (Exception ex) { Trace.Fail("Start", ex); }
        }

        public override void Stop()
        {
            Trace.Write("Stop");
            try { OnStopped(); base.Stop(); } catch (Exception ex) { Trace.Fail("Stop", ex); }
        }

        public override void ReInit()
        {
            try { base.ReInit(); } catch (Exception ex) { Trace.Fail("ReInit", ex); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeWidget();
            base.Dispose(disposing);
        }

        // ---- helpers for derived plugins ----
        /// <summary>Back to the LIVE menu (Close buttons call this).</summary>
        protected void CloseToMenu()
        {
            try
            {
                OnApplicationCommunication(
                    this,
                    new CommunicationEventArgs(AppCode, CommunicationCode.Back, (PopupData)null));
            }
            catch (Exception ex) { Trace.Fail("CloseToMenu", ex); }
        }

        /// <summary>An EventHandler that calls CloseToMenu, for buttons.</summary>
        protected EventHandler CloseHandler
        {
            get { return new EventHandler(OnCloseRequested); }
        }

        protected void DisposeWidget()
        {
            if (widget == null) return;
            try { widget.Dispose(); } catch (Exception ex) { Trace.Fail("DisposeWidget", ex); }
            widget = null;
        }

        private void OnCloseRequested(object sender, EventArgs e) { CloseToMenu(); }

        private void EnsureWidget()
        {
            if (widget != null) return;
            try
            {
                widget = CreateWidget();
                Trace.Write("widget created");
            }
            catch (Exception ex) { widget = null; Trace.Fail("CreateWidget", ex); }
        }

        private string TraceNameSafe()
        {
            try { return TraceName; } catch (Exception) { return "Plugin"; }
        }
    }

    /// <summary>
    /// Appends one line per call to \Applications\UConnectApp\DATA\&lt;name&gt;Trace.txt (stops at 16 KB) and, when a stick is
    /// mounted, to \Hard Disk\&lt;name&gt;Trace.txt. Never throws.
    /// </summary>
    public sealed class PluginTrace
    {
        private const long MaxBytes = 16 * 1024;
        private readonly string dataFile;
        private readonly string stickFile;

        public PluginTrace(string name)
        {
            dataFile = "\\Applications\\UConnectApp\\DATA\\" + name + "Trace.txt";
            stickFile = "\\Hard Disk\\" + name + "Trace.txt";
        }

        public void Write(string line)
        {
            string text;
            try
            {
                text = DateTime.Now.ToString("yyMMdd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + " " + line;
            }
            catch (Exception) { text = line; }
            Append(dataFile, text);
            try { if (System.IO.Directory.Exists("\\Hard Disk")) Append(stickFile, text); } catch (Exception) { }
        }

        public void Fail(string where, Exception ex)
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
}
