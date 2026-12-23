// Companion engine: provider -> endpoint -> connection manager/transport, plus an optional virtual VP2
// (the reference client) so a full session runs with no car. Single-threaded core driven by step(now);
// run() wraps it in a background loop for the app.
package com.slp.navlink

import com.slp.pcf.DccMode
import com.slp.pcf.LinkAcceptor
import com.slp.pcf.PipeAcceptor
import com.slp.pcf.TcpLinkAcceptor
import com.slp.pcf.VirtualVp2
import com.slp.pcf.Vp2Config

/**
 * Monotonic millisecond clock (never wall time; docs/20 design rule 1).
 * [SYSTEM] uses `System.nanoTime()` for pure-JVM tests; on Android `nanoTime()` freezes in deep sleep (docs/42 §10),
 * so `:app` must inject `MonoClock(SystemClock::elapsedRealtime)`.
 */
fun interface MonoClock {
    fun nowMs(): Long

    companion object {
        val SYSTEM = MonoClock { System.nanoTime() / 1_000_000 }
    }
}

data class DiagEvent(val atMs: Long, val text: String)

/** Bounded event log for the diagnostics screen. */
class Diagnostics(private val capacity: Int = 60) {
    private val events = ArrayDeque<DiagEvent>()

    @Synchronized fun log(atMs: Long, text: String) {
        events.addLast(DiagEvent(atMs, text))
        while (events.size > capacity) events.removeFirst()
    }

    @Synchronized fun recent(): List<DiagEvent> = events.toList()
}

data class ConnectionSnapshot(
    val transport: TransportKind,
    val transportStatus: TransportStatus,
    val unitPresent: Boolean,
    val lastPollAgoMs: Long,
    val pollsPerMinute: Int,
    val restarts: Int,
    val lastHandlingUs: Long,
)

/**
 * Phone-side connection manager. Wraps the transport's handler to watch the unit's polls (the poll is the
 * heartbeat, docs/20 section 5), reports whether a unit is present, and restarts a failed transport with
 * backoff (1, 2, 5, 10 s ...).
 */
/**
 * Lock order (S0.3.1, docs/57): Engine → ConnectionManager → transport internals (e.g. PcfLinkService) → leaves
 * (endpoint, provider, [pollLock], Diagnostics). Transport threads call [handler] while holding their own locks, so
 * the handler must never take this object's monitor; poll bookkeeping uses the leaf [pollLock] instead.
 */
class ConnectionManager(
    private val endpoint: NavLinkEndpoint,
    private val clock: MonoClock,
    private val diag: Diagnostics,
    private val nanoClock: () -> Long = System::nanoTime,
) {
    @Volatile var transport: PhoneTransport = SimulatorTransport()
        private set

    private val pollLock = Any()

    private var lastPollAt = -1L
    private val pollTimes = ArrayDeque<Long>()
    @Volatile private var restarts = 0
    private var retryAt = -1L
    private var retryIndex = 0
    @Volatile private var lastHandlingUs = 0L
    private val backoff = longArrayOf(1000, 2000, 5000, 10000)

    private val handler = RequestHandler { pq ->
        val t0 = nanoClock()
        val now = clock.nowMs()
        val reply = endpoint.handle(pq, now)
        lastHandlingUs = ((nanoClock() - t0) / 1000).coerceAtLeast(0L)
        synchronized(pollLock) {
            lastPollAt = now
            pollTimes.addLast(now)
            while (pollTimes.isNotEmpty() && now - pollTimes.first() > 60_000) pollTimes.removeFirst()
        }
        if (reply.status != 200) diag.log(now, "reply ${reply.status} to ${pq.substringBefore('?')}")
        reply
    }

    @Synchronized
    fun use(t: PhoneTransport) {
        transport.stop()
        transport = t
        retryIndex = 0
        start()
    }

    @Synchronized
    fun start() {
        transport.start(handler)
        val st = transport.status
        diag.log(clock.nowMs(), "transport ${transport.kind}: $st")
        retryAt = if (st is TransportStatus.Failed) {
            clock.nowMs() + backoff[minOf(retryIndex++, backoff.size - 1)]
        } else -1
    }

    @Synchronized
    fun stop() {
        transport.stop()
        retryAt = -1
    }

    @Synchronized
    fun step(now: Long) {
        if (retryAt in 0..now) {
            restarts++
            start()
        }
    }

    /** Takes no monitor of this object: the UI may call it at any time without waiting behind start/stop. */
    fun snapshot(now: Long): ConnectionSnapshot {
        val t = transport
        val st = t.status
        val (last, polls) = synchronized(pollLock) {
            lastPollAt to pollTimes.count { now - it in 0..60_000 }
        }
        return ConnectionSnapshot(
            t.kind, st,
            last >= 0 && now - last <= 5000,
            if (last < 0) -1 else now - last,
            polls, restarts, lastHandlingUs,
        )
    }
}

/** The reference client wired to a unit channel: a stand-in for the VP2 plugin. */
class VirtualUnit(val client: NavLinkClient, private val channel: UnitChannel) {
    fun step(now: Long) {
        for (o in channel.poll(now)) {
            when (o) {
                is Outcome.Response -> client.onResponse(o.requestId, now, o.status, o.body)
                is Outcome.Failure -> client.onTransportError(o.requestId, now, o.reason)
            }
        }
        client.tick(now)?.let { channel.send(it, now) }
    }

    fun close() = channel.close()
}

data class EngineSnapshot(
    val nowMs: Long,
    val providerName: String,
    val providerState: ProviderState,
    val endpoint: EndpointSnapshot,
    val connection: ConnectionSnapshot,
    val unit: ClientSnapshot?,
    val unitCounters: ClientCounters?,
    val events: List<DiagEvent>,
)

class CompanionEngine(
    val provider: NavigationProvider,
    val clock: MonoClock = MonoClock.SYSTEM,
    val endpoint: NavLinkEndpoint = NavLinkEndpoint(provider, nowMs = clock.nowMs()),
    private val nanoClock: () -> Long = System::nanoTime,
) {
    val diagnostics = Diagnostics()
    val connection = ConnectionManager(endpoint, clock, diagnostics, nanoClock)
    val faults = FaultSettings()

    var unit: VirtualUnit? = null
        private set

    private var loop: Thread? = null
    @Volatile private var running = false

    /**
     * S0.4: the RFCOMM server for PCF_BLUETOOTH, supplied by the Android app (this module has no Android code).
     * Called on every transport start; throwing IOException (Bluetooth off, permission missing) makes the transport
     * Failed and the connection manager retries with backoff.
     */
    @Volatile var bluetoothAcceptor: (() -> LinkAcceptor)? = null

    /**
     * S0.4.1 debug toggle: whether the phone answers the DCC CLIENT/CLIENTSERVER exchange. Read by every PCF transport
     * when a NEW link starts; a link already up keeps its mode until it drops. Default = the tested behaviour (answer).
     */
    @Volatile var pcfDccMode: DccMode = DccMode.ANSWER_BEFORE_FRAMING

    /**
     * Switch transport. The virtual VP2 is attached for SIMULATOR, LOOPBACK_HTTP and PCF when [virtualUnit] is true.
     * PCF_BRIDGE waits for an external unit simulator on 127.0.0.1:[pcfBridgePort] (tools/pcf_sim.py --connect);
     * PCF_BLUETOOTH waits on the RFCOMM server from [bluetoothAcceptor] (tools/pcf_sim.py --rfcomm).
     */
    @Synchronized
    fun useTransport(kind: TransportKind, virtualUnit: Boolean = true, httpPort: Int = 8765, pcfBridgePort: Int = 8766) {
        unit?.close()
        unit = null
        val now = clock.nowMs()
        when (kind) {
            TransportKind.SIMULATOR -> {
                val t = SimulatorTransport(faults)
                connection.use(t)
                if (virtualUnit) unit = VirtualUnit(NavLinkClient(), t)
            }
            TransportKind.LOOPBACK_HTTP -> {
                val t = LoopbackHttpTransport(httpPort)
                connection.use(t)
                if (virtualUnit && t.boundPort > 0) unit = VirtualUnit(NavLinkClient(), HttpUnitChannel("http://127.0.0.1:${t.boundPort}"))
            }
            TransportKind.PCF -> {
                val acceptor = PipeAcceptor()
                val t = PcfTransport({ acceptor }, clock = clock, dccMode = { pcfDccMode }).also { it.onEvent = { e -> diagnostics.log(clock.nowMs(), e) } }
                connection.use(t)
                if (virtualUnit) unit = VirtualUnit(NavLinkClient(), PcfUnitChannel(VirtualVp2(Vp2Config(hostPoll = true)), acceptor, faults, clock::nowMs))
            }
            TransportKind.PCF_BLUETOOTH -> connection.use(
                PcfTransport({ bluetoothAcceptor?.invoke() ?: throw java.io.IOException("Bluetooth not available") },
                    kind = TransportKind.PCF_BLUETOOTH, clock = clock, dccMode = { pcfDccMode })
                    .also { it.onEvent = { e -> diagnostics.log(clock.nowMs(), e) } },
            )
            TransportKind.PCF_BRIDGE -> connection.use(
                PcfTransport({ TcpLinkAcceptor(pcfBridgePort) }, kind = TransportKind.PCF_BRIDGE, clock = clock, dccMode = { pcfDccMode })
                    .also { it.onEvent = { e -> diagnostics.log(clock.nowMs(), e) } },
            )
        }
        unit?.client?.start(now)
        diagnostics.log(now, "mode $kind" + if (unit != null) " with virtual VP2" else "")
    }

    /** Simulates a phone-side service restart: new sid, seq from 1 (the unit must re-handshake on 410). */
    @Synchronized
    fun restartSession() {
        val now = clock.nowMs()
        endpoint.restart(now)
        diagnostics.log(now, "service restart: new sid ${endpoint.sessionId}")
    }

    @Synchronized
    fun step(now: Long = clock.nowMs()) {
        endpoint.update(now)
        connection.step(now)
        unit?.step(now)
    }

    @Synchronized
    fun snapshot(now: Long = clock.nowMs()) = EngineSnapshot(
        now, provider.name, provider.state, endpoint.snapshot(now), connection.snapshot(now),
        unit?.client?.snapshot(now), unit?.client?.counters, diagnostics.recent(),
    )

    fun run(periodMs: Long = 50) {
        if (running) return
        running = true
        loop = Thread({
            while (running) {
                step()
                try { Thread.sleep(periodMs) } catch (e: InterruptedException) { break }
            }
        }, "companion-engine").apply { isDaemon = true; start() }
    }

    fun shutdown() {
        running = false
        loop?.interrupt()
        loop = null
        synchronized(this) {
            unit?.close()
            connection.stop()
        }
    }
}
