package com.slp.vp2companion

import android.Manifest
import android.app.Application
import android.bluetooth.BluetoothManager
import android.content.pm.PackageManager
import android.os.Build
import android.content.pm.ApplicationInfo
import android.os.Handler
import android.os.Looper
import android.os.PowerManager
import android.os.SystemClock
import android.util.Log
import androidx.core.content.edit
import com.slp.navlink.CompanionEngine
import com.slp.navlink.MockRouteProvider
import com.slp.navlink.MonoClock
import com.slp.navlink.OsmAndProvider
import com.slp.navlink.SwitchableProvider
import com.slp.navlink.TransportKind
import com.slp.pcf.BoundedFileSink
import com.slp.pcf.DccMode
import com.slp.pcf.ObserveLimits
import com.slp.pcf.ObserverState
import com.slp.pcf.PcfObserver
import com.slp.pcf.GuardedLimits
import com.slp.pcf.GuardedState
import com.slp.pcf.PcfGuardedAnswerer
import com.slp.pcf.PcfReply
import com.slp.pcf.PcfRouteHandler
import java.io.File
import java.time.LocalTime

/**
 * Holds the companion engine for the process. S0 runs it only while the app process lives (no foreground
 * service yet: that arrives with the real PCF transport, which needs a connectedDevice service).
 * S0.1: the navigation source is switchable between the mock route and OsmAnd; the choice survives restarts.
 */
class CompanionApp : Application() {
    enum class Source { MOCK, OSMAND }

    lateinit var provider: MockRouteProvider
        private set
    lateinit var osmand: OsmAndProvider
        private set
    lateinit var osmandConnector: OsmAndConnector
        private set
    lateinit var engine: CompanionEngine
        private set
    lateinit var source: SwitchableProvider
        private set

    val debuggable get() = applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE != 0

    val currentSource get() = if (source.current === osmand) Source.OSMAND else Source.MOCK

    override fun onCreate() {
        super.onCreate()
        provider = MockRouteProvider(speedup = 1.0)
        osmand = OsmAndProvider(minuteOfDay = { LocalTime.now().let { it.hour * 60 + it.minute } })
        source = SwitchableProvider(provider)
        // elapsedRealtime, not nanoTime: nanoTime stops in deep sleep (docs/42 §10), freezing PCF/TCP
        // timeouts, OsmAnd staleness, and NavLink frame age on a locked phone.
        engine = CompanionEngine(
            source,
            clock = MonoClock(SystemClock::elapsedRealtime),
            nanoClock = SystemClock::elapsedRealtimeNanos,
        )
        osmandConnector = OsmAndConnector(this, osmand, engine.clock, engine.diagnostics)
        osmandConnector.discover()
        val prefs = getSharedPreferences("companion", MODE_PRIVATE)
        val saved = TransportKind.values().firstOrNull { it.name == prefs.getString("transport", "") } ?: TransportKind.SIMULATOR
        // S0.4: the RFCOMM server; opened by PcfTransport on each start, so a missing permission or Bluetooth off
        // shows as a Failed transport that the connection manager retries.
        engine.bluetoothAcceptor = {
            if (!hasBluetoothPermission()) throw java.io.IOException("no BLUETOOTH_CONNECT permission")
            val adapter = getSystemService(BluetoothManager::class.java)?.adapter ?: throw java.io.IOException("no Bluetooth adapter")
            BluetoothLinkAcceptor(adapter)
        }
        // S0.4.1 DCC toggle: debug builds only, restored from prefs; release builds always answer (the tested default).
        if (debuggable && !prefs.getBoolean("dcc_answer", true)) engine.pcfDccMode = DccMode.OFF
        // PCF modes are development-only: restored in debug builds only.
        useTransport(if (saved in PCF_MODES) { if (debuggable) saved else TransportKind.SIMULATOR } else saved)
        val savedSource = prefs.getString("source", Source.MOCK.name)
        useSource(if (savedSource == Source.OSMAND.name) Source.OSMAND else Source.MOCK)
        engine.run()
        if (debuggable) statusLog.run()
    }

    /** Debug builds: one status line per second in logcat (tag VP2S) so tests can be read over adb. */
    private val statusLog = object : Runnable {
        private val ui = Handler(Looper.getMainLooper())
        override fun run() {
            val s = engine.snapshot()
            val d = osmand.diag(s.nowMs)
            val sm = s.endpoint.sample
            val u = s.unit
            Log.i("VP2S", "src=${currentSource.name.lowercase()} osm=${d.link}${if (d.detail.isEmpty()) "" else "(" + d.detail + ")"} cb=${d.callbacks} ai=${d.appInfos}" +
                " raw=[${d.lastRoute?.nextTurn} ${d.lastRoute?.nextDistanceM} '${d.lastRoute?.nextName}' cur='${d.lastRoute?.currentName}' left=${d.lastRoute?.leftDistanceM}/${d.lastRoute?.leftTimeS} cbt=${d.lastDirection?.turnType}/${d.lastDirection?.distanceTo}]" +
                " st=${sm?.status} man=${sm?.maneuver} dist=${sm?.distM} road='${sm?.road}' cur='${sm?.curRoad}' rem=${sm?.remDistM}/${sm?.remTimeS} eta=${sm?.etaMin} rb=${sm?.roundaboutExit}" +
                " sid=${s.endpoint.sid} seq=${s.endpoint.seq} age=${s.endpoint.sampleAgeMs} tr=${s.connection.transport}" +
                " unit=${u?.link}/${u?.freshness}/sid=${u?.sid}/seq=${u?.state?.seq}/age=${u?.dataAgeMs} inv=${s.unitCounters?.invalid} sess=${s.unitCounters?.sessionsStarted}" +
                ((engine.connection.transport as? com.slp.navlink.PcfTransport)?.snapshot()?.let { p ->
                    " pcf=${p.state}/links=${p.linksAccepted}/drops=${p.linkDrops}/dcc=${p.dccAnswered}/dccmode=${p.sessionDcc}->${p.nextDcc}/in=${p.bytesIn}/out=${p.bytesOut} [${p.router}] [${p.ip}]"
                } ?: "") +
                (observer?.snapshot()?.let { o -> " obs=${o.state}/links=${o.links}/in=${o.bytesIn}/log=${o.logLines}/logerr=${o.logErrors}" } ?: "") +
                (answerer?.snapshot()?.let { a -> " ans=${a.state}/links=${a.links}/in=${a.bytesIn}/out=${a.bytesOut}/http=${a.exchanges}/guard=${a.guardDrops}/silent=${a.silentDrops}/never100=${a.neverAnswer}" } ?: ""))
            ui.postDelayed(this, 1000)
        }
    }

    /** Transport choice survives restarts (the PCF development modes only in debug builds, see onCreate). */
    fun useTransport(kind: TransportKind) {
        if (kind == TransportKind.PCF_BLUETOOTH) { observe(false); answer(false) } // all would hold the same UUID
        engine.useTransport(kind)
        getSharedPreferences("companion", MODE_PRIVATE).edit { putString("transport", kind.name) }
        updateService()
    }

    /** S0.4.1 debug toggle; takes effect on the next PCF link (see CompanionEngine.pcfDccMode). */
    fun setDccAnswer(on: Boolean) {
        if (!debuggable) return
        engine.pcfDccMode = if (on) DccMode.ANSWER_BEFORE_FRAMING else DccMode.OFF
        engine.diagnostics.log(engine.clock.nowMs(), "DCC answer ${if (on) "on" else "off"} (from the next PCF link)")
        getSharedPreferences("companion", MODE_PRIVATE).edit { putBoolean("dcc_answer", on) }
    }

    fun hasBluetoothPermission() = Build.VERSION.SDK_INT < 31 ||
        checkSelfPermission(Manifest.permission.BLUETOOTH_CONNECT) == PackageManager.PERMISSION_GRANTED

    private val bluetoothSelected get() = engine.connection.transport.kind == TransportKind.PCF_BLUETOOTH

    /**
     * The foreground service runs while the OsmAnd source (docs/47 §5) or the PCF Bluetooth link (S0.4) is
     * selected; with Bluetooth it also carries the connectedDevice type, which needs BLUETOOTH_CONNECT first.
     */
    fun updateService(): Boolean {
        if (!::source.isInitialized) return false
        val bt = (bluetoothSelected || observing || answering) && hasBluetoothPermission()
        if (currentSource == Source.OSMAND || bt) {
            try {
                CompanionService.start(this, bluetooth = bt)
            } catch (e: IllegalStateException) {
                // ForegroundServiceStartNotAllowedException: process restarted in the background; the next launch retries.
                engine.diagnostics.log(engine.clock.nowMs(), "foreground service not allowed now: ${e.javaClass.simpleName}")
                return false
            }
        } else stopServiceWhenSettled()
        return true
    }

    /** Stop the service, but never while a start is still pending (see CompanionService.startPending). */
    private fun stopServiceWhenSettled() {
        main.removeCallbacks(deferredStop)
        // Bounded: after 10 s (Android's own startForeground deadline) stop regardless.
        val waiting = CompanionService.startPending && SystemClock.elapsedRealtime() - CompanionService.startRequestedAt < 10_000
        if (waiting) main.postDelayed(deferredStop, 200) else CompanionService.stop(this)
    }

    private val deferredStop = Runnable {
        val needed = currentSource == Source.OSMAND || ((bluetoothSelected || observing || answering) && hasBluetoothPermission())
        if (!needed) stopServiceWhenSettled()
    }

    /** S0.4 raw RFCOMM throughput test server (debug launch extra bttest=on|off). */
    private var throughput: RfcommThroughputServer? = null

    fun throughputTest(on: Boolean) {
        val adapter = getSystemService(BluetoothManager::class.java)?.adapter
        if (on && throughput == null && adapter != null && hasBluetoothPermission()) {
            throughput = RfcommThroughputServer(adapter, clock = SystemClock::elapsedRealtime) { engine.diagnostics.log(engine.clock.nowMs(), it); Log.i("VP2T", it) }.also {
                try { it.start() } catch (e: Exception) { engine.diagnostics.log(engine.clock.nowMs(), "rfcomm test: ${e.message}"); throughput = null }
            }
        } else if (!on) { throughput?.stop(); throughput = null }
    }

    /**
     * S1-PREP-2 (docs/61): the observe-only PCF listener, debug builds only. A separate object from the PCF transport:
     * it records what a peer sends on the PCF UUID and answers nothing. Deliberately never persisted, so a process or
     * service restart leaves it off; a stopped or finished observer is never restarted (start makes a new one).
     */
    @Volatile var observer: PcfObserver? = null
        private set
    val observeLog get() = File(filesDir, "s1-observe.log")
    val observing get() = observer?.state.let { it == ObserverState.LISTENING || it == ObserverState.OBSERVING }
    private val main = Handler(Looper.getMainLooper())

    /** Start or stop observing; returns what happened (also logged). Refuses while the PCF Bluetooth mode holds the UUID. */
    fun observe(on: Boolean): String {
        val msg = when {
            !debuggable -> "observe: debug builds only"
            !on -> if (observing) { observer?.stop(); "observe: stopped by user" } else "observe: not running"
            observing -> "observe: already running"
            answering -> "observe: refused, guarded answering holds the PCF UUID"
            bluetoothSelected -> "observe: refused, PCF · Bluetooth holds the PCF UUID (switch to Simulator first)"
            !hasBluetoothPermission() -> "observe: refused, no BLUETOOTH_CONNECT permission"
            else -> {
                val adapter = getSystemService(BluetoothManager::class.java)?.adapter
                try {
                    if (adapter == null) throw java.io.IOException("no Bluetooth adapter")
                    var errors = 0L
                    val limits = ObserveLimits.CAR
                    // elapsedRealtime, not nanoTime: nanoTime stops in deep sleep, so a dozing phone held a link past
                    // its limit (docs/42 rehearsal 1). The wake lock keeps the limits on time; it expires by itself.
                    val o = PcfObserver(BluetoothLinkAcceptor(adapter), BoundedFileSink(observeLog), limits,
                        clock = SystemClock::elapsedRealtime)
                    val awake = getSystemService(PowerManager::class.java)
                        .newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "vp2companion:observe")
                        .apply { setReferenceCounted(false); acquire(limits.maxListenMs + 30_000) }
                    o.onEvent = { line ->
                        Log.i("VP2O", line)
                        engine.diagnostics.log(engine.clock.nowMs(), "observe: ${line.substringAfter(' ')}")
                        main.post {
                            val s = o.snapshot()
                            if (s.logErrors != errors) { errors = s.logErrors; Log.w("VP2O", "LOG ERROR ($errors): ${s.lastLogError}"); engine.diagnostics.log(engine.clock.nowMs(), "observe LOG ERROR: ${s.lastLogError}") }
                            if (s.state == ObserverState.FINISHED) { if (awake.isHeld) awake.release(); updateService() }
                        }
                    }
                    observer = o
                    o.start()
                    // Without the foreground service a background process is frozen: the thread would not run, so
                    // the hold and count limits would not be enforced while the stack still accepts links (seen in
                    // rehearsal R0, docs/61). Refuse rather than listen unsupervised.
                    if (!updateService()) {
                        o.stop("refused: foreground service not running (open the app, then start)")
                        updateService()
                        "observe: refused, foreground service not allowed now (start from the open app)"
                    } else "observe: listening"
                } catch (e: java.io.IOException) { "observe: cannot listen: ${e.message}" }
            }
        }
        Log.i("VP2O", msg)
        engine.diagnostics.log(engine.clock.nowMs(), msg)
        updateService()
        return msg
    }

    /**
     * M4 (docs/42, docs/05): guarded answering on the PCF UUID, debug builds only. Answers TCP 192.168.1.2 ->
     * 192.168.1.1:80 and nothing else (PcfGuardedAnswerer enforces it); never persisted, so a restart leaves it off.
     */
    @Volatile var answerer: PcfGuardedAnswerer? = null
        private set
    val answerLog get() = File(filesDir, "m4-guarded.log")
    val answering get() = answerer?.state.let { it == GuardedState.LISTENING || it == GuardedState.ANSWERING }

    fun answer(on: Boolean, peers: Set<String> = emptySet(), nav: Boolean = false): String {
        val msg = when {
            !debuggable -> "answer: debug builds only"
            !on -> if (answering) { answerer?.stop(); "answer: stopped by user" } else "answer: not running"
            answering -> "answer: already running"
            observing -> "answer: refused, observe holds the PCF UUID"
            bluetoothSelected -> "answer: refused, PCF · Bluetooth holds the PCF UUID (switch to Simulator first)"
            !hasBluetoothPermission() -> "answer: refused, no BLUETOOTH_CONNECT permission"
            on && peers.isEmpty() -> "answer: refused, no peer allowlist (launch extra answerPeers=MAC[,MAC])"
            else -> {
                val adapter = getSystemService(BluetoothManager::class.java)?.adapter
                try {
                    if (adapter == null) throw java.io.IOException("no Bluetooth adapter")
                    val limits = GuardedLimits(allowedPeers = peers.map { it.trim().uppercase() }.toSet())
                    // NavLink (answerNav=on): the engine's own endpoint and current source (mock unless OsmAnd is chosen).
                    val navHandler = if (!nav) null else PcfRouteHandler { pq ->
                        val r = engine.endpoint.handle(pq, engine.clock.nowMs())
                        PcfReply(r.status, r.contentType, r.body)
                    }
                    val a = PcfGuardedAnswerer(BluetoothLinkAcceptor(adapter), BoundedFileSink(answerLog, 4 * 1024 * 1024), limits,
                        clock = SystemClock::elapsedRealtime, navlink = navHandler)
                    val awake = getSystemService(PowerManager::class.java)
                        .newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "vp2companion:answer")
                        .apply { setReferenceCounted(false); acquire(limits.maxListenMs + 30_000) }
                    a.onEvent = { line ->
                        Log.i("VP2A", line)
                        main.post { if (a.state == GuardedState.FINISHED) { if (awake.isHeld) awake.release(); updateService() } }
                    }
                    answerer = a
                    a.start()
                    if (!updateService()) {
                        a.stop("refused: foreground service not running (open the app, then start)")
                        updateService()
                        "answer: refused, foreground service not allowed now (start from the open app)"
                    } else "answer: listening (guarded: only 192.168.1.1:80, navlink ${if (nav) "on" else "off"})"
                } catch (e: java.io.IOException) { "answer: cannot listen: ${e.message}" }
            }
        }
        Log.i("VP2A", msg)
        engine.diagnostics.log(engine.clock.nowMs(), msg)
        updateService()
        return msg
    }

    /**
     * Called when the foreground service is destroyed: the observer must not outlive it. Checked a moment later,
     * because a destroy of an older instance can arrive after a new start (seen in rehearsal, docs/61).
     */
    fun onServiceDestroyed() {
        main.postDelayed({
            if (!CompanionService.running && !CompanionService.startPending) {
                if (observing) observer?.stop("service ended")
                if (answering) answerer?.stop("service ended")
            }
        }, 500)
    }

    private companion object { val PCF_MODES = setOf(TransportKind.PCF, TransportKind.PCF_BRIDGE, TransportKind.PCF_BLUETOOTH) }

    fun useSource(s: Source) {
        if (s == Source.OSMAND) {
            source.current = osmand
            osmandConnector.start()
        } else {
            osmandConnector.stop()
            source.current = provider
        }
        updateService()
        engine.diagnostics.log(engine.clock.nowMs(), "source ${s.name.lowercase()}")
        getSharedPreferences("companion", MODE_PRIVATE).edit { putString("source", s.name) }
    }
}
