package com.slp.vp2companion

import android.Manifest
import android.app.Application
import android.bluetooth.BluetoothManager
import android.content.pm.PackageManager
import android.os.Build
import android.content.pm.ApplicationInfo
import android.os.Handler
import android.os.Looper
import android.util.Log
import androidx.core.content.edit
import com.slp.navlink.CompanionEngine
import com.slp.navlink.MockRouteProvider
import com.slp.navlink.OsmAndProvider
import com.slp.navlink.SwitchableProvider
import com.slp.navlink.TransportKind
import com.slp.pcf.DccMode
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
        engine = CompanionEngine(source)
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
                } ?: ""))
            ui.postDelayed(this, 1000)
        }
    }

    /** Transport choice survives restarts (the PCF development modes only in debug builds, see onCreate). */
    fun useTransport(kind: TransportKind) {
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
    fun updateService() {
        if (!::source.isInitialized) return
        val bt = bluetoothSelected && hasBluetoothPermission()
        if (currentSource == Source.OSMAND || bt) {
            try {
                CompanionService.start(this, bluetooth = bt)
            } catch (e: IllegalStateException) {
                // ForegroundServiceStartNotAllowedException: process restarted in the background; the next launch retries.
                engine.diagnostics.log(engine.clock.nowMs(), "foreground service not allowed now: ${e.javaClass.simpleName}")
            }
        } else CompanionService.stop(this)
    }

    /** S0.4 raw RFCOMM throughput test server (debug launch extra bttest=on|off). */
    private var throughput: RfcommThroughputServer? = null

    fun throughputTest(on: Boolean) {
        val adapter = getSystemService(BluetoothManager::class.java)?.adapter
        if (on && throughput == null && adapter != null && hasBluetoothPermission()) {
            throughput = RfcommThroughputServer(adapter) { engine.diagnostics.log(engine.clock.nowMs(), it); Log.i("VP2T", it) }.also {
                try { it.start() } catch (e: Exception) { engine.diagnostics.log(engine.clock.nowMs(), "rfcomm test: ${e.message}"); throughput = null }
            }
        } else if (!on) { throughput?.stop(); throughput = null }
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
