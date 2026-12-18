package com.slp.vp2companion

import android.graphics.Bitmap
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.widget.TableLayout
import android.widget.TableRow
import android.widget.TextView
import androidx.annotation.StringRes
import androidx.appcompat.app.AppCompatActivity
import com.google.android.material.chip.Chip
import com.google.android.material.chip.ChipGroup
import com.slp.navlink.ApproxMeasurer
import com.slp.navlink.DayNight
import com.slp.navlink.DisplayBuilder
import com.slp.navlink.DisplayConfig
import com.slp.navlink.EngineSnapshot
import com.slp.navlink.Lang
import com.slp.navlink.Layout
import com.slp.navlink.Maneuvers
import com.slp.navlink.RouteStatus
import com.slp.navlink.TransportKind
import java.io.ByteArrayOutputStream

/** Diagnostic UI: mode, VP2 preview, route controls, fault injection, status and events. */
class MainActivity : AppCompatActivity() {
    private val app get() = application as CompanionApp
    private val engine get() = app.engine
    private val provider get() = app.provider
    private val ui = Handler(Looper.getMainLooper())
    private lateinit var preview: DashboardPreviewView
    private lateinit var events: TextView
    private lateinit var measureResult: TextView
    private val values = HashMap<Int, TextView>()
    private var lang = Lang.En

    private val refresh = object : Runnable {
        override fun run() {
            update(engine.snapshot())
            ui.postDelayed(this, 250)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)
        preview = findViewById(R.id.preview)
        events = findViewById(R.id.events)
        measureResult = findViewById(R.id.measureResult)
        lang = if (resources.configuration.locales[0].language == "it") Lang.It else Lang.En

        val modes = findViewById<ChipGroup>(R.id.modeGroup)
        choice(modes, R.string.mode_simulator, engine.connection.transport.kind == TransportKind.SIMULATOR) { engine.useTransport(TransportKind.SIMULATOR) }
        choice(modes, R.string.mode_loopback, engine.connection.transport.kind == TransportKind.LOOPBACK_HTTP) { engine.useTransport(TransportKind.LOOPBACK_HTTP) }
        choice(modes, R.string.mode_pcf, engine.connection.transport.kind == TransportKind.PCF) { engine.useTransport(TransportKind.PCF) }

        val view = findViewById<ChipGroup>(R.id.viewGroup)
        view.isSingleSelection = false
        choice(view, R.string.lang_en, lang == Lang.En, group = "lang") { lang = Lang.En }
        choice(view, R.string.lang_it, lang == Lang.It, group = "lang") { lang = Lang.It }
        choice(view, R.string.theme_auto, engine.endpoint.dayNight == DayNight.AUTO, group = "theme") { engine.endpoint.dayNight = DayNight.AUTO }
        choice(view, R.string.theme_day, engine.endpoint.dayNight == DayNight.DAY, group = "theme") { engine.endpoint.dayNight = DayNight.DAY }
        choice(view, R.string.theme_night, engine.endpoint.dayNight == DayNight.NIGHT, group = "theme") { engine.endpoint.dayNight = DayNight.NIGHT }

        val route = findViewById<ChipGroup>(R.id.routeGroup)
        action(route, getString(R.string.route_start)) { provider.reset(); provider.start(engine.clock.nowMs()) }
        action(route, getString(R.string.route_stop)) { provider.stop() }
        action(route, getString(R.string.route_next)) { provider.nextStep() }
        action(route, getString(R.string.route_approach)) { provider.approach() }
        action(route, getString(R.string.route_recalc)) { provider.force(RouteStatus.RECALCULATING) }
        action(route, getString(R.string.route_nogps)) { provider.force(RouteStatus.NO_POSITION) }
        action(route, getString(R.string.route_resume)) { provider.force(null) }
        for (k in intArrayOf(1, 5, 20)) action(route, getString(R.string.route_speed, k)) { provider.speedup = k.toDouble() }

        val faults = findViewById<ChipGroup>(R.id.faultGroup)
        val f = engine.faults
        toggle(faults, R.string.fault_freeze) { provider.setFrozen(it) }
        toggle(faults, R.string.fault_link_down) { f.linkDown = it }
        toggle(faults, R.string.fault_blackhole) { f.blackhole = it }
        toggle(faults, R.string.fault_replay) { f.replay = it }
        toggle(faults, R.string.fault_corrupt) { f.corrupt = it }
        toggle(faults, R.string.fault_busy) { engine.endpoint.busyRetryMs = if (it) 2000 else -1 }
        action(faults, getString(R.string.fault_restart)) { engine.restartSession() }

        val table = findViewById<TableLayout>(R.id.statusTable)
        for (label in intArrayOf(
            R.string.label_companion, R.string.label_provider, R.string.label_transport, R.string.label_unit,
            R.string.label_road, R.string.label_next, R.string.label_distance, R.string.label_remaining,
            R.string.label_sid, R.string.label_seq, R.string.label_age, R.string.label_sent, R.string.label_errors, R.string.label_rtt,
        )) {
            val row = TableRow(this)
            row.addView(TextView(this).apply { setText(label); setPadding(0, 2, 24, 2) })
            val v = TextView(this).apply { setPadding(0, 2, 0, 2) }
            row.addView(v)
            table.addView(row)
            values[label] = v
        }

        findViewById<TextView>(R.id.measure).setOnClickListener { measureFrame() }
    }

    override fun onStart() {
        super.onStart()
        ui.post(refresh)
    }

    override fun onStop() {
        ui.removeCallbacks(refresh)
        super.onStop()
    }

    private fun chip(group: ChipGroup, text: String, checkable: Boolean) = Chip(this).also {
        it.text = text
        it.isCheckable = checkable
        group.addView(it)
    }

    private fun action(group: ChipGroup, text: String, onClick: () -> Unit) {
        chip(group, text, false).setOnClickListener { onClick() }
    }

    private fun toggle(group: ChipGroup, @StringRes text: Int, onChange: (Boolean) -> Unit) {
        chip(group, getString(text), true).setOnCheckedChangeListener { _, checked -> onChange(checked) }
    }

    /** Mutually exclusive chips; [group] names the exclusivity set when several share one ChipGroup. */
    private fun choice(parent: ChipGroup, @StringRes text: Int, checked: Boolean, group: String = "", onPick: () -> Unit) {
        val c = chip(parent, getString(text), true)
        c.tag = group
        c.isChecked = checked
        c.setOnClickListener {
            for (i in 0 until parent.childCount) {
                val other = parent.getChildAt(i) as Chip
                if (other.tag == group) other.isChecked = other === c
            }
            onPick()
        }
    }

    private fun update(s: EngineSnapshot) {
        val u = s.unit
        if (u != null) {
            val d = DisplayBuilder.build(u, DisplayConfig(language = lang))
            preview.render(Layout.render(d, ApproxMeasurer))
        }
        val none = getString(R.string.value_none)
        val sample = s.endpoint.sample
        val guiding = sample != null && (sample.status == RouteStatus.GUIDING)
        set(R.string.label_companion, getString(R.string.value_running, s.endpoint.counters.sessionsStarted))
        set(R.string.label_provider, "${s.providerName} · ${s.providerState.name.lowercase()}")
        set(R.string.label_transport, "${s.connection.transport} · ${s.connection.transportStatus}" + if (s.connection.restarts > 0) getString(R.string.value_restarts, s.connection.restarts) else "")
        set(R.string.label_unit, if (u == null) getString(R.string.value_no_unit)
            else getString(R.string.value_unit, u.link.name, u.freshness.name, s.unitCounters!!.sessionsStarted))
        set(R.string.label_road, sample?.curRoad?.ifEmpty { none } ?: none)
        set(R.string.label_next, if (sample == null) none else when (sample.status) {
            RouteStatus.GUIDING -> "${Maneuvers.name(sample.maneuver)} → ${sample.road}"
            RouteStatus.RECALCULATING -> "RECALCULATING"
            RouteStatus.ARRIVED -> "ARRIVED"
            RouteStatus.NO_POSITION -> "NO_POSITION"
            else -> "NO_ROUTE"
        })
        set(R.string.label_distance, if (guiding) "${sample!!.distM} m" else none)
        set(R.string.label_remaining, if (guiding) "${sample!!.remDistM} m · ${sample.remTimeS} s · ETA ${DisplayBuilder.formatEta(sample.etaMin)}" else none)
        set(R.string.label_sid, s.endpoint.sid + if (u?.sid != null && u.sid != s.endpoint.sid) getString(R.string.value_unit_sid, u.sid) else "")
        set(R.string.label_seq, "${s.endpoint.seq}" + if (u?.state != null) getString(R.string.value_unit_seq, u.state!!.seq) else "")
        set(R.string.label_age, getString(R.string.value_sample_age, s.endpoint.sampleAgeMs,
            if (u == null || u.dataAgeMs < 0) none else getString(R.string.value_ms, u.dataAgeMs.toInt())))
        val c = s.endpoint.counters
        set(R.string.label_sent, getString(R.string.value_sent, c.states, c.hellos, c.bytesOut.toInt(), s.connection.pollsPerMinute))
        val k = s.unitCounters
        set(R.string.label_errors, getString(R.string.value_errors, c.sessionErrors, c.versionErrors, c.busy, c.notFound,
            k?.invalid ?: 0, k?.timeouts ?: 0, k?.transportErrors ?: 0, k?.duplicates ?: 0) +
            if (u != null && u.lastError.isNotEmpty()) "\n${u.lastError}" else "")
        set(R.string.label_rtt, if (u == null || u.lastRttMs < 0) none else getString(R.string.value_ms, u.lastRttMs.toInt()) +
            getString(R.string.value_handler, s.connection.lastHandlingUs.toInt()))
        events.text = s.events.takeLast(12).reversed().joinToString("\n") { "%7.1f s  %s".format((it.atMs - s.nowMs) / 1000.0, it.text) }
    }

    private fun set(@StringRes label: Int, text: String) {
        values[label]?.text = text
    }

    /** Encodes the current 400x240 preview frame on this phone (image-transmission groundwork, docs/44 §8). */
    private fun measureFrame() {
        fun size(fmt: Bitmap.CompressFormat, q: Int) = ByteArrayOutputStream().also { preview.frame.compress(fmt, q, it) }.size()
        measureResult.text = getString(
            R.string.frame_result,
            size(Bitmap.CompressFormat.JPEG, 30), size(Bitmap.CompressFormat.JPEG, 50), size(Bitmap.CompressFormat.JPEG, 70),
            size(Bitmap.CompressFormat.PNG, 100),
        )
    }
}
