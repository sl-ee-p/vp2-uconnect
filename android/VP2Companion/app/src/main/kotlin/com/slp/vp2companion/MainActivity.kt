package com.slp.vp2companion

import android.app.Activity
import android.content.ActivityNotFoundException
import android.content.Intent
import android.content.pm.ApplicationInfo
import android.graphics.Bitmap
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.widget.ScrollView
import android.widget.TableLayout
import android.widget.TableRow
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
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
import com.slp.navlink.OsmAndDiag
import com.slp.navlink.RouteStatus
import com.slp.navlink.PcfTransport
import com.slp.navlink.TransportKind
import com.slp.pcf.DccMode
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

    /** OsmAnd's own permission dialog; the result lists the groups the user allowed. */
    private val osmandPermission = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { r ->
        val granted = r.data?.getStringArrayExtra(OsmAndConnector.EXTRA_GRANTED_GROUPS)?.joinToString().orEmpty()
        engine.diagnostics.log(engine.clock.nowMs(), "osmand: permission dialog result ${if (r.resultCode == Activity.RESULT_OK) "OK" else "cancelled"} [$granted]")
        if (granted.isNotEmpty()) android.widget.Toast.makeText(this, getString(R.string.osmand_granted, granted), android.widget.Toast.LENGTH_SHORT).show()
        app.osmandConnector.recheck()
    }

    /** S0.4: BLUETOOTH_CONNECT for the PCF Bluetooth mode; the mode is selected either way and retries until granted. */
    private val bluetoothPermission = registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        engine.diagnostics.log(engine.clock.nowMs(), "bluetooth permission ${if (granted) "granted" else "denied"}")
        if (granted) app.useTransport(TransportKind.PCF_BLUETOOTH)
        else android.widget.Toast.makeText(this, R.string.bt_permission_denied, android.widget.Toast.LENGTH_LONG).show()
    }

    private fun useBluetooth() {
        app.useTransport(TransportKind.PCF_BLUETOOTH)
        if (!app.hasBluetoothPermission()) bluetoothPermission.launch(android.Manifest.permission.BLUETOOTH_CONNECT)
    }

    private val refresh = object : Runnable {
        override fun run() {
            update(engine.snapshot())
            findViewById<ChipGroup>(R.id.faultGroup).findViewWithTag<Chip>("observe")?.let { if (it.isChecked != app.observing) it.isChecked = app.observing }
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
        choice(modes, R.string.mode_simulator, engine.connection.transport.kind == TransportKind.SIMULATOR) { app.useTransport(TransportKind.SIMULATOR) }
        choice(modes, R.string.mode_loopback, engine.connection.transport.kind == TransportKind.LOOPBACK_HTTP) { app.useTransport(TransportKind.LOOPBACK_HTTP) }
        // Development-only PCF modes: SLIP/IPv4/TCP/HTTP to a virtual VP2 or a PC simulator (S0.3), or over an RFCOMM
        // server that a test client dials (S0.4, docs/58). Never shown in release builds.
        if (app.debuggable) {
            choice(modes, R.string.mode_pcf, engine.connection.transport.kind == TransportKind.PCF) { app.useTransport(TransportKind.PCF) }
            choice(modes, R.string.mode_pcf_bridge, engine.connection.transport.kind == TransportKind.PCF_BRIDGE) { app.useTransport(TransportKind.PCF_BRIDGE) }
            choice(modes, R.string.mode_pcf_bt, engine.connection.transport.kind == TransportKind.PCF_BLUETOOTH) { useBluetooth() }
        }

        val sources = findViewById<ChipGroup>(R.id.sourceGroup)
        choice(sources, R.string.source_mock, app.currentSource == CompanionApp.Source.MOCK) { app.useSource(CompanionApp.Source.MOCK) }
        choice(sources, R.string.source_osmand, app.currentSource == CompanionApp.Source.OSMAND) { app.useSource(CompanionApp.Source.OSMAND) }
        findViewById<TextView>(R.id.osmandAllow).setOnClickListener { requestOsmAndAccess() }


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
        toggle(faults, R.string.fault_freeze) { app.source.frozen = it }
        toggle(faults, R.string.fault_link_down) { f.linkDown = it }
        toggle(faults, R.string.fault_blackhole) { f.blackhole = it }
        toggle(faults, R.string.fault_replay) { f.replay = it }
        toggle(faults, R.string.fault_corrupt) { f.corrupt = it }
        toggle(faults, R.string.fault_busy) { engine.endpoint.busyRetryMs = if (it) 2000 else -1 }
        action(faults, getString(R.string.fault_restart)) { engine.restartSession() }
        // S0.4.1, debug builds only: whether the phone answers the DCC handshake. Applies to the NEXT PCF link (an
        // active link keeps its mode); the PCF status row shows both.
        if (app.debuggable) chip(faults, getString(R.string.dcc_toggle), true).apply {
            tag = "dcc"
            isChecked = engine.pcfDccMode == DccMode.ANSWER_BEFORE_FRAMING
            setOnCheckedChangeListener { _, on -> app.setDccAnswer(on) }
        }
        // S1-PREP-2, debug builds only: observe-only PCF listener (records, never answers). Synced in update().
        if (app.debuggable) chip(faults, getString(R.string.observe_toggle), true).apply {
            tag = "observe"
            isChecked = app.observing
            setOnClickListener { app.observe(isChecked) }
        }

        val table = findViewById<TableLayout>(R.id.statusTable)
        for (label in intArrayOf(
            R.string.label_companion, R.string.label_provider, R.string.label_osmand_app, R.string.label_osmand_link,
            R.string.label_osmand_updates, R.string.label_osmand_raw, R.string.label_transport, R.string.label_unit,
            R.string.label_pcf, R.string.label_nav_status, R.string.label_road, R.string.label_next, R.string.label_distance, R.string.label_remaining,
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
        handleDebugExtras(intent)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleDebugExtras(intent)
    }

    private fun requestOsmAndAccess() {
        val intent = app.osmandConnector.permissionIntent()
        if (intent == null) {
            android.widget.Toast.makeText(this, R.string.osmand_allow_none, android.widget.Toast.LENGTH_SHORT).show()
        } else if (!app.osmandConnector.hasPermissionDialog()) {
            android.widget.Toast.makeText(this, R.string.osmand_allow_old, android.widget.Toast.LENGTH_LONG).show()
        } else try {
            osmandPermission.launch(intent)
        } catch (e: ActivityNotFoundException) {
            engine.diagnostics.log(engine.clock.nowMs(), "osmand: no permission dialog in this OsmAnd version")
        }
    }

    /**
     * Debug builds only: lets adb drive the screen on phones that refuse injected taps (HyperOS), e.g.
     * `am start -n com.slp.vp2companion/.MainActivity --es source osmand --es transport http --es scroll status`.
     * Extras: source=mock|osmand, transport=sim|http|pcf|pcfbridge|pcfbt, allow=true (opens OsmAnd's dialog), scroll=top|status|events,
     * bttest=on|off (S0.4 raw RFCOMM throughput server, tools/rfcomm_throughput.py), dcc=on|off (S0.4.1, next PCF link),
     * observe=start|stop (S1-PREP-2 observe-only PCF listener, never persisted), route=start|stop|next and speed=1|5|20
     * (mock route, as the Route buttons), answer=start|stop with answerPeers=MAC[,MAC] and answerNav=on (M4 guarded answering).
     */
    private fun handleDebugExtras(i: Intent?) {
        if (i == null || applicationInfo.flags and ApplicationInfo.FLAG_DEBUGGABLE == 0) return
        when (i.getStringExtra("source")) {
            "mock" -> app.useSource(CompanionApp.Source.MOCK)
            "osmand" -> app.useSource(CompanionApp.Source.OSMAND)
        }
        when (i.getStringExtra("transport")) {
            "sim" -> app.useTransport(TransportKind.SIMULATOR)
            "http" -> app.useTransport(TransportKind.LOOPBACK_HTTP)
            "pcf" -> app.useTransport(TransportKind.PCF)
            "pcfbridge" -> app.useTransport(TransportKind.PCF_BRIDGE)
            "pcfbt" -> useBluetooth()
        }
        when (i.getStringExtra("dcc")) {
            "on" -> app.setDccAnswer(true)
            "off" -> app.setDccAnswer(false)
        }
        val provider = app.provider
        when (i.getStringExtra("route")) {
            "start" -> { provider.reset(); provider.start(app.engine.clock.nowMs()) }
            "stop" -> provider.stop()
            "next" -> provider.nextStep()
        }
        i.getStringExtra("speed")?.toIntOrNull()?.takeIf { it in setOf(1, 5, 20) }?.let { provider.speedup = it.toDouble() }
        when (i.getStringExtra("observe")) {
            "start" -> app.observe(true)
            "stop" -> app.observe(false)
        }
        when (i.getStringExtra("answer")) {
            "start" -> app.answer(true, i.getStringExtra("answerPeers")?.split(',')?.filter { it.isNotBlank() }?.toSet() ?: emptySet(),
                nav = i.getStringExtra("answerNav") == "on")
            "stop" -> app.answer(false)
        }
        when (i.getStringExtra("bttest")) {
            "on" -> app.throughputTest(true)
            "off" -> app.throughputTest(false)
        }
        if (i.getStringExtra("source") != null || i.getStringExtra("transport") != null || i.getStringExtra("dcc") != null) recreate()
        if (i.getBooleanExtra("allow", false)) requestOsmAndAccess()
        val scroll = findViewById<ScrollView>(R.id.scroll)
        when (i.getStringExtra("scroll")) {
            "top" -> scroll.post { scroll.scrollTo(0, 0) }
            "status" -> scroll.post { scroll.scrollTo(0, findViewById<TableLayout>(R.id.statusTable).top - 40) }
            "events" -> scroll.post { scroll.scrollTo(0, events.top - 40) }
        }
        i.replaceExtras(null as android.os.Bundle?)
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

    private fun dccLabel(m: DccMode) = getString(if (m == DccMode.OFF) R.string.dcc_off else R.string.dcc_answer)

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
        val pcf = (engine.connection.transport as? PcfTransport)?.snapshot()
        set(R.string.label_pcf, if (pcf == null) getString(R.string.value_pcf_off) else getString(R.string.value_pcf,
            "${pcf.state.name} · ${pcf.detail}", pcf.linksAccepted.toInt(), pcf.linkDrops.toInt(), pcf.dccAnswered.toInt(),
            pcf.bytesIn.toInt(), pcf.bytesOut.toInt(), pcf.openHttp) +
            "\n" + getString(R.string.value_dcc, pcf.sessionDcc?.let(::dccLabel) ?: "—", dccLabel(pcf.nextDcc)) +
            "\n${pcf.router}\n${pcf.ip}\n${pcf.slip}")
        updateOsmAnd(app.osmand.diag(s.nowMs), none)
        set(R.string.label_nav_status, if (sample == null) none else when (sample.status) {
            RouteStatus.GUIDING -> "GUIDING"
            RouteStatus.RECALCULATING -> "RECALCULATING"
            RouteStatus.ARRIVED -> "ARRIVED"
            RouteStatus.NO_POSITION -> "NO_POSITION"
            else -> "NO_ROUTE"
        })
        set(R.string.label_road, sample?.curRoad?.ifEmpty { none } ?: none)
        set(R.string.label_next, if (!guiding) none else "${Maneuvers.name(sample!!.maneuver)} → ${sample.road.ifEmpty { none }}" +
            if (sample.roundaboutExit > 0) getString(R.string.value_exit, sample.roundaboutExit) else "")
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

    private fun updateOsmAnd(d: OsmAndDiag, none: String) {
        val c = app.osmandConnector
        val inst = c.installed
        set(R.string.label_osmand_app, if (inst == null) getString(R.string.value_osmand_missing) else getString(R.string.value_osmand_app,
            inst.pkg, inst.versionName, inst.versionCode.toInt(), getString(if (c.serviceFound) R.string.value_present else R.string.value_absent)))
        set(R.string.label_osmand_link, d.link.name + if (d.detail.isNotEmpty()) " · ${d.detail}" else "")
        fun ago(ms: Long) = if (ms < 0) none else "%.1f s".format(ms / 1000.0)
        set(R.string.label_osmand_updates, getString(R.string.value_osmand_updates, d.callbacks, ago(d.lastCallbackAgoMs), d.appInfos,
            ago(d.lastAppInfoAgoMs), d.unmappedTurns) + if (d.lastUnmapped.isNotEmpty()) " (${d.lastUnmapped})" else "")
        val r = d.lastRoute
        val dir = d.lastDirection
        set(R.string.label_osmand_raw, if (r == null && dir == null) none else getString(R.string.value_osmand_raw,
            r?.nextTurn ?: none, r?.nextDistanceM ?: -1, r?.nextName.orEmpty(), r?.currentName.orEmpty(), r?.leftDistanceM ?: 0,
            r?.leftTimeS ?: 0, dir?.turnType ?: -1, dir?.distanceTo ?: -1))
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
