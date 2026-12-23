// SafePlugin.cs - PluginKit base class for Uconnect LIVE plugins (12.00.24.01, LIVE 5.18.2, .NET CF 3.5, C# 2.0 syntax).
//
// It carries the HelloApp 0.2 rules that made a plugin show on the unit (docs/02-plugin-guide.md §5):
//   - Init() = base.Init(); base.Start(); as the factory EcoDrivePlugIn does;
//   - InitOnHMIThread() builds no UI (the host calls it at boot in a loop without a catch);
//   - the widget is created lazily on the first ApplicationWidget read or on Start (tap);
//   - no override, paint call, UI event, timer callback, or background thread lets an exception reach UConnectApp.exe;
//   - every lifecycle step is traced (PluginTrace) with per-plugin/version isolation and size-bounded .prev rotation.
//
// Compiled into each plugin's own assembly (no shared DLL on the unit), by tools/vp2plug.py.

using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Continental.GUI;
using Continental.GUI.Widgets;
using UConnect.Utility;
using UConnect.Utility.PlugIn;

namespace PluginKit
{
    /// <summary>Parameterless callback used by SafePlugin exception guards (C# 2.0 / CF 3.5).</summary>
    public delegate void SafeAction();

    /// <summary>Paint callback used by SafePlugin.GuardPaint (avoids per-frame closure allocations).</summary>
    public delegate void SafePaintAction(GraphicsContext gfx);

    /// <summary>Parameterized work callback for background threads.</summary>
    public delegate void SafeStateAction(object state);

    public abstract class SafePlugin : PlugIn
    {
        private Widget widget;
        private bool inFocus;
        private PluginTrace trace;

        protected SafePlugin()
        {
            Trace.Write("ctor");
        }

        /// <summary>Short name used for the trace file (DATA\&lt;TraceName&gt;[ _&lt;TraceVersion&gt;]Trace.txt).</summary>
        protected abstract string TraceName { get; }

        /// <summary>
        /// Optional version tag appended to TraceName (e.g. "v0_3_0") so separate plugin builds never share or clobber
        /// the same trace file. Return null or empty to write &lt;TraceName&gt;Trace.txt directly.
        /// </summary>
        protected virtual string TraceVersion { get { return null; } }

        /// <summary>Maximum active trace file size in bytes before rotating to .prev.</summary>
        protected virtual long TraceMaxBytes { get { return PluginTrace.DefaultMaxBytes; } }

        /// <summary>Builds the plugin's 400x240 widget. Called on the HMI thread, at most once until DisposeWidget.</summary>
        protected abstract Widget CreateWidget();

        /// <summary>Called after the host's Init (no UI here).</summary>
        protected virtual void OnInit() { }

        /// <summary>Called when the user opens the plugin, after the widget is shown.</summary>
        protected virtual void OnStarted() { }

        /// <summary>Called on Stop.</summary>
        protected virtual void OnStopped() { }

        /// <summary>Called when the host updates IsAppInFocus.</summary>
        protected virtual void OnFocusChanged(bool focused) { }

        /// <summary>Hardware back: default closes to the LIVE menu.</summary>
        protected virtual void OnBack() { CloseToMenu(); }

        protected virtual void OnLanguageChanged() { }

        protected virtual void OnMessage(MsgEventArgs e) { }

        protected virtual void OnApplicationExitRequested() { }

        protected virtual void OnDisposing() { }

        protected PluginTrace Trace
        {
            get
            {
                if (trace == null)
                {
                    trace = new PluginTrace(TraceNameSafe(), TraceVersionSafe(), TraceMaxBytesSafe());
                }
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

        public override void ApplicationGoTo(int where)
        {
            try { Trace.Write("ApplicationGoTo " + where.ToString(CultureInfo.InvariantCulture)); }
            catch (Exception) { }
        }

        public override AppVisualInfo GetInfo()
        {
            Trace.Write("GetInfo");
            try { return new AppVisualInfo(new WidgetData(), AppCode); }
            catch (Exception ex) { Trace.Fail("GetInfo", ex); return null; }
        }

        public override void ApplicationExit()
        {
            Trace.Write("ApplicationExit");
            try { OnApplicationExitRequested(); } catch (Exception ex) { Trace.Fail("ApplicationExit", ex); }
        }

        public override bool UpdateStarted() { return true; }
        public override bool UpdateFinished() { return true; }

        public override void ManageHardBack()
        {
            Trace.Write("ManageHardBack");
            try { OnBack(); } catch (Exception ex) { Trace.Fail("ManageHardBack", ex); }
        }

        public override void PopupResponse(int code, int popupId)
        {
            try { Trace.Write("PopupResponse code=" + code.ToString(CultureInfo.InvariantCulture) + " id=" + popupId.ToString(CultureInfo.InvariantCulture)); }
            catch (Exception) { }
        }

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
            set
            {
                if (inFocus == value) return;
                inFocus = value;
                Trace.Write("IsAppInFocus=" + (value ? "1" : "0"));
                try { OnFocusChanged(value); } catch (Exception ex) { Trace.Fail("OnFocusChanged", ex); }
            }
        }

        public override void Init()
        {
            Trace.Write("Init appCode=" + AppCode.ToString(CultureInfo.InvariantCulture));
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
            Trace.Write("ReInit");
            try { base.ReInit(); } catch (Exception ex) { Trace.Fail("ReInit", ex); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { OnDisposing(); } catch (Exception ex) { Trace.Fail("OnDisposing", ex); }
                DisposeWidget();
            }
            try { base.Dispose(disposing); } catch (Exception ex) { Trace.Fail("Dispose", ex); }
        }

        // ---- reusable exception guards (static for Widgets/helpers + protected instance shortcuts) ----

        /// <summary>Executes a paint body with GraphicsContext, catching and logging any exception.</summary>
        public static void GuardPaint(PluginTrace trace, string where, GraphicsContext gfx, SafePaintAction action)
        {
            if (action == null) return;
            try
            {
                action(gfx);
            }
            catch (Exception ex)
            {
                LogFail(trace, where, ex);
            }
        }

        /// <summary>Executes a parameterless paint action, catching and logging any exception.</summary>
        public static void GuardPaint(PluginTrace trace, string where, SafeAction action)
        {
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                LogFail(trace, where, ex);
            }
        }

        /// <summary>Executes an inline UI/input event body, catching and logging any exception.</summary>
        public static void GuardEvent(PluginTrace trace, string where, SafeAction action)
        {
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                LogFail(trace, where, ex);
            }
        }

        /// <summary>Wraps a UI EventHandler (e.g. Button.Click) so exceptions never escape to UConnectApp.exe.</summary>
        public static EventHandler GuardEvent(PluginTrace trace, string where, EventHandler handler)
        {
            return new EventHandler(new GuardedEventHandler(trace, where, handler).Invoke);
        }

        /// <summary>Wraps a typed EventHandler&lt;T&gt; (e.g. KnobTurn, HardKeyDown/Up) so exceptions never escape.</summary>
        public static EventHandler<T> GuardEvent<T>(PluginTrace trace, string where, EventHandler<T> handler) where T : EventArgs
        {
            return new EventHandler<T>(new GuardedGenericEventHandler<T>(trace, where, handler).Invoke);
        }

        /// <summary>Wraps a MouseEventHandler so touch callbacks never throw into the host message loop.</summary>
        public static MouseEventHandler GuardEvent(PluginTrace trace, string where, MouseEventHandler handler)
        {
            return new MouseEventHandler(new GuardedMouseEventHandler(trace, where, handler).Invoke);
        }

        /// <summary>Wraps a System.Windows.Forms.Timer Tick EventHandler so exceptions never escape.</summary>
        public static EventHandler GuardTimer(PluginTrace trace, string where, EventHandler onTick)
        {
            return new EventHandler(new GuardedEventHandler(trace, where, onTick).Invoke);
        }

        /// <summary>Wraps a System.Threading.Timer TimerCallback so ThreadPool exceptions never crash UConnectApp.exe.</summary>
        public static TimerCallback GuardTimer(PluginTrace trace, string where, TimerCallback callback)
        {
            return new TimerCallback(new GuardedTimerCallback(trace, where, callback).Invoke);
        }

        /// <summary>Executes an inline timer tick action, catching and logging any exception.</summary>
        public static void GuardTimer(PluginTrace trace, string where, SafeAction action)
        {
            if (action == null) return;
            try
            {
                action();
            }
            catch (Exception ex)
            {
                LogFail(trace, where, ex);
            }
        }

        /// <summary>
        /// Starts a background thread whose body is fully exception-guarded so an unhandled exception can never
        /// terminate UConnectApp.exe. Returns the started Thread, or null if creation/start failed.
        /// </summary>
        public static Thread RunSafeThread(PluginTrace trace, string where, ThreadStart work)
        {
            if (work == null) return null;
            try
            {
                SafeThreadRunner runner = new SafeThreadRunner(trace, where, work);
                Thread t = new Thread(new ThreadStart(runner.Run));
                t.IsBackground = true;
                t.Start();
                return t;
            }
            catch (Exception ex)
            {
                LogFail(trace, where, ex);
                return null;
            }
        }

        /// <summary>
        /// Starts a parameterized background thread whose body is fully exception-guarded.
        /// Returns the started Thread, or null if creation/start failed.
        /// </summary>
        public static Thread RunSafeThread(PluginTrace trace, string where, SafeStateAction work, object state)
        {
            if (work == null) return null;
            try
            {
                SafeStateThreadRunner runner = new SafeStateThreadRunner(trace, where, work, state);
                Thread t = new Thread(new ThreadStart(runner.Run));
                t.IsBackground = true;
                t.Start();
                return t;
            }
            catch (Exception ex)
            {
                LogFail(trace, where, ex);
                return null;
            }
        }

        protected void GuardPaint(string where, GraphicsContext gfx, SafePaintAction action)
        {
            GuardPaint(Trace, where, gfx, action);
        }

        protected void GuardPaint(string where, SafeAction action)
        {
            GuardPaint(Trace, where, action);
        }

        protected void GuardEvent(string where, SafeAction action)
        {
            GuardEvent(Trace, where, action);
        }

        protected EventHandler GuardEvent(string where, EventHandler handler)
        {
            return GuardEvent(Trace, where, handler);
        }

        protected EventHandler<T> GuardEvent<T>(string where, EventHandler<T> handler) where T : EventArgs
        {
            return GuardEvent<T>(Trace, where, handler);
        }

        protected MouseEventHandler GuardEvent(string where, MouseEventHandler handler)
        {
            return GuardEvent(Trace, where, handler);
        }

        protected EventHandler GuardTimer(string where, EventHandler onTick)
        {
            return GuardTimer(Trace, where, onTick);
        }

        protected TimerCallback GuardTimer(string where, TimerCallback callback)
        {
            return GuardTimer(Trace, where, callback);
        }

        protected void GuardTimer(string where, SafeAction action)
        {
            GuardTimer(Trace, where, action);
        }

        protected Thread RunSafeThread(string where, ThreadStart work)
        {
            return RunSafeThread(Trace, where, work);
        }

        protected Thread RunSafeThread(string where, SafeStateAction work, object state)
        {
            return RunSafeThread(Trace, where, work, state);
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

        /// <summary>An exception-guarded EventHandler that calls CloseToMenu, for buttons.</summary>
        protected EventHandler CloseHandler
        {
            get { return GuardEvent("CloseButton", new EventHandler(OnCloseRequested)); }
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

        private string TraceVersionSafe()
        {
            try { return TraceVersion; } catch (Exception) { return null; }
        }

        private long TraceMaxBytesSafe()
        {
            try
            {
                long m = TraceMaxBytes;
                return m > 0 ? m : PluginTrace.DefaultMaxBytes;
            }
            catch (Exception) { return PluginTrace.DefaultMaxBytes; }
        }

        private static void LogFail(PluginTrace trace, string where, Exception ex)
        {
            if (trace == null) return;
            try { trace.Fail(where != null ? where : "Guard", ex); } catch (Exception) { }
        }

        private sealed class GuardedEventHandler
        {
            private readonly PluginTrace trace;
            private readonly string where;
            private readonly EventHandler inner;

            public GuardedEventHandler(PluginTrace trace, string where, EventHandler inner)
            {
                this.trace = trace;
                this.where = where;
                this.inner = inner;
            }

            public void Invoke(object sender, EventArgs e)
            {
                if (inner == null) return;
                try { inner(sender, e); } catch (Exception ex) { LogFail(trace, where, ex); }
            }
        }

        private sealed class GuardedGenericEventHandler<T> where T : EventArgs
        {
            private readonly PluginTrace trace;
            private readonly string where;
            private readonly EventHandler<T> inner;

            public GuardedGenericEventHandler(PluginTrace trace, string where, EventHandler<T> inner)
            {
                this.trace = trace;
                this.where = where;
                this.inner = inner;
            }

            public void Invoke(object sender, T e)
            {
                if (inner == null) return;
                try { inner(sender, e); } catch (Exception ex) { LogFail(trace, where, ex); }
            }
        }

        private sealed class GuardedMouseEventHandler
        {
            private readonly PluginTrace trace;
            private readonly string where;
            private readonly MouseEventHandler inner;

            public GuardedMouseEventHandler(PluginTrace trace, string where, MouseEventHandler inner)
            {
                this.trace = trace;
                this.where = where;
                this.inner = inner;
            }

            public void Invoke(object sender, MouseEventArgs e)
            {
                if (inner == null) return;
                try { inner(sender, e); } catch (Exception ex) { LogFail(trace, where, ex); }
            }
        }

        private sealed class GuardedTimerCallback
        {
            private readonly PluginTrace trace;
            private readonly string where;
            private readonly TimerCallback inner;

            public GuardedTimerCallback(PluginTrace trace, string where, TimerCallback inner)
            {
                this.trace = trace;
                this.where = where;
                this.inner = inner;
            }

            public void Invoke(object state)
            {
                if (inner == null) return;
                try { inner(state); } catch (Exception ex) { LogFail(trace, where, ex); }
            }
        }

        private sealed class SafeThreadRunner
        {
            private readonly PluginTrace trace;
            private readonly string where;
            private readonly ThreadStart work;

            public SafeThreadRunner(PluginTrace trace, string where, ThreadStart work)
            {
                this.trace = trace;
                this.where = where;
                this.work = work;
            }

            public void Run()
            {
                try { work(); }
                catch (ThreadAbortException) { }
                catch (Exception ex) { LogFail(trace, where, ex); }
            }
        }

        private sealed class SafeStateThreadRunner
        {
            private readonly PluginTrace trace;
            private readonly string where;
            private readonly SafeStateAction work;
            private readonly object state;

            public SafeStateThreadRunner(PluginTrace trace, string where, SafeStateAction work, object state)
            {
                this.trace = trace;
                this.where = where;
                this.work = work;
                this.state = state;
            }

            public void Run()
            {
                try { work(state); }
                catch (ThreadAbortException) { }
                catch (Exception ex) { LogFail(trace, where, ex); }
            }
        }
    }

    /// <summary>
    /// Thread-safe, per-plugin/version isolated trace logger with size-bounded .prev rotation.
    /// Appends one line per call to \Applications\UConnectApp\DATA\&lt;stem&gt;Trace.txt and, when a stick is
    /// mounted, to \Hard Disk\&lt;stem&gt;Trace.txt. When an active file reaches MaxBytes it rotates cleanly to
    /// &lt;file&gt;.prev and continues writing. Never throws.
    /// </summary>
    public sealed class PluginTrace
    {
        public const long DefaultMaxBytes = 16 * 1024;
        public const string DefaultDataDir = "\\Applications\\UConnectApp\\DATA";
        public const string DefaultStickDir = "\\Hard Disk";

        private readonly object sync = new object();
        private readonly long maxBytes;
        private readonly string fileName;
        private readonly string dataDir;
        private readonly string stickDir;
        private readonly string dataFile;
        private readonly string prevDataFile;
        private readonly string stickFile;
        private readonly string prevStickFile;

        public PluginTrace(string name)
            : this(name, null, DefaultMaxBytes, DefaultDataDir, DefaultStickDir)
        {
        }

        public PluginTrace(string name, long maxBytes)
            : this(name, null, maxBytes, DefaultDataDir, DefaultStickDir)
        {
        }

        public PluginTrace(string name, string versionTag)
            : this(name, versionTag, DefaultMaxBytes, DefaultDataDir, DefaultStickDir)
        {
        }

        public PluginTrace(string name, string versionTag, long maxBytes)
            : this(name, versionTag, maxBytes, DefaultDataDir, DefaultStickDir)
        {
        }

        public PluginTrace(string name, string versionTag, long maxBytes, string dataDir, string stickDir)
        {
            string safeName = SanitizeToken(name, "Plugin");
            string safeVer = SanitizeToken(versionTag, "");
            string stem = (safeVer.Length > 0) ? (safeName + "_" + safeVer) : safeName;
            this.fileName = stem + "Trace.txt";
            this.maxBytes = (maxBytes > 0) ? maxBytes : DefaultMaxBytes;
            this.dataDir = dataDir;
            this.stickDir = stickDir;
            this.dataFile = CombineSafe(dataDir, fileName);
            this.prevDataFile = (this.dataFile != null) ? (this.dataFile + ".prev") : null;
            this.stickFile = CombineSafe(stickDir, fileName);
            this.prevStickFile = (this.stickFile != null) ? (this.stickFile + ".prev") : null;
        }

        public string FileName { get { return fileName; } }
        public string DataFilePath { get { return dataFile; } }
        public string PrevDataFilePath { get { return prevDataFile; } }
        public string StickFilePath { get { return stickFile; } }
        public string PrevStickFilePath { get { return prevStickFile; } }
        public long MaxBytes { get { return maxBytes; } }

        public static string SanitizeToken(string raw, string fallback)
        {
            if (raw == null || raw.Length == 0) return fallback;
            StringBuilder sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
                else if (c == '.')
                {
                    sb.Append('_');
                }
            }
            string s = sb.ToString();
            return s.Length > 0 ? s : fallback;
        }

        public void Write(string line)
        {
            string body = (line != null) ? line : "";
            string text;
            try
            {
                text = DateTime.Now.ToString("yyMMdd HH:mm:ss", CultureInfo.InvariantCulture) + " " + body;
            }
            catch (Exception) { text = body; }

            lock (sync)
            {
                if (dataFile != null)
                {
                    Append(dataDir, dataFile, prevDataFile, text, maxBytes);
                }
                if (stickFile != null)
                {
                    try
                    {
                        if (Directory.Exists(stickDir))
                        {
                            Append(stickDir, stickFile, prevStickFile, text, maxBytes);
                        }
                    }
                    catch (Exception) { }
                }
            }
        }

        public void Fail(string where, Exception ex)
        {
            string tag = (where != null && where.Length > 0) ? where : "unknown";
            if (ex == null)
            {
                Write("EXC " + tag + ": (null)");
                return;
            }
            string typeName;
            string message;
            string stack;
            try { typeName = ex.GetType().FullName; } catch (Exception) { typeName = "Exception"; }
            try { message = ex.Message; } catch (Exception) { message = ""; }
            try { stack = ex.StackTrace; } catch (Exception) { stack = ""; }
            Write("EXC " + tag + ": " + typeName + ": " + message);
            if (stack != null && stack.Length > 0)
            {
                Write("   " + stack);
            }
        }

        private static string CombineSafe(string dir, string name)
        {
            if (dir == null || dir.Length == 0) return null;
            try { return Path.Combine(dir, name); }
            catch (Exception) { return dir + "\\" + name; }
        }

        private static void Append(string dir, string path, string prevPath, string text, long maxBytes)
        {
            try
            {
                if (dir != null && dir.Length > 0 && !Directory.Exists(dir)) return;
                long incoming = 0;
                try { incoming = Encoding.UTF8.GetByteCount(text) + 2; } catch (Exception) { incoming = text.Length + 2; }

                FileInfo fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 0 && (fi.Length + incoming > maxBytes))
                {
                    Rotate(path, prevPath);
                }
                using (StreamWriter w = new StreamWriter(path, true))
                {
                    w.WriteLine(text);
                }
            }
            catch (Exception) { }
        }

        private static void Rotate(string path, string prevPath)
        {
            if (prevPath == null || prevPath.Length == 0) return;
            try
            {
                if (File.Exists(prevPath))
                {
                    File.Delete(prevPath);
                }
                if (File.Exists(path))
                {
                    File.Move(path, prevPath);
                }
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.Copy(path, prevPath, true);
                        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write)) { }
                    }
                }
                catch (Exception)
                {
                    try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
                }
            }
        }
    }
}
