package com.slp.vp2companion

import android.app.Application
import android.content.pm.ApplicationInfo
import android.os.Handler
import android.os.Looper
import android.util.Log
import com.slp.navlink.CompanionEngine
import com.slp.navlink.MockRouteProvider
import com.slp.navlink.OsmAndProvider
import com.slp.navlink.SwitchableProvider
import com.slp.navlink.TransportKind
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
        useTransport(if (prefs.getString("transport", "") == TransportKind.LOOPBACK_HTTP.name) TransportKind.LOOPBACK_HTTP else TransportKind.SIMULATOR)
        val saved = getSharedPreferences("companion", MODE_PRIVATE).getString("source", Source.MOCK.name)
        useSource(if (saved == Source.OSMAND.name) Source.OSMAND else Source.MOCK)
        engine.run()
        if (applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE != 0) statusLog.run()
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
                " unit=${u?.link}/${u?.freshness}/sid=${u?.sid}/seq=${u?.state?.seq}/age=${u?.dataAgeMs} inv=${s.unitCounters?.invalid} sess=${s.unitCounters?.sessionsStarted}")
            ui.postDelayed(this, 1000)
        }
    }

    /** Transport choice survives restarts (PCF is never restored: it is a placeholder). */
    fun useTransport(kind: TransportKind) {
        engine.useTransport(kind)
        if (kind != TransportKind.PCF) getSharedPreferences("companion", MODE_PRIVATE).edit().putString("transport", kind.name).apply()
    }

    fun useSource(s: Source) {
        if (s == Source.OSMAND) {
            source.current = osmand
            osmandConnector.start()
            try {
                CompanionService.start(this)
            } catch (e: IllegalStateException) {
                // ForegroundServiceStartNotAllowedException: process restarted in the background; the next launch retries.
                engine.diagnostics.log(engine.clock.nowMs(), "foreground service not allowed now: ${e.javaClass.simpleName}")
            }
        } else {
            CompanionService.stop(this)
            osmandConnector.stop()
            source.current = provider
        }
        engine.diagnostics.log(engine.clock.nowMs(), "source ${s.name.lowercase()}")
        getSharedPreferences("companion", MODE_PRIVATE).edit().putString("source", s.name).apply()
    }
}
