// Transport abstraction between the phone endpoint and a NavLink client (the VP2, or a stand-in).
// The phone side only ever sees PhoneTransport + RequestHandler, so providers and the endpoint never
// depend on how bytes travel. Implementations: in-process simulator, loopback HTTP, and the PCF link
// (SLIP/IPv4/TCP/HTTP from the :pcf module, S0.3; development links only, no Bluetooth).
package com.slp.navlink

import com.slp.pcf.DccMode
import com.slp.pcf.LinkAcceptor
import com.slp.pcf.PcfConfig
import com.slp.pcf.PcfLinkService
import com.slp.pcf.PcfReply
import com.slp.pcf.PcfRouter
import com.slp.pcf.PcfServiceSnapshot
import com.slp.pcf.PipeAcceptor
import com.slp.pcf.PipeLink
import com.slp.pcf.UnitExchange
import com.slp.pcf.VirtualVp2
import com.slp.pcf.Vp2LinkState
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.ConcurrentLinkedQueue
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors

fun interface RequestHandler {
    fun handle(pathAndQuery: String): HttpReply
}

/** PCF = SLIP link to the in-process virtual VP2; PCF_BRIDGE = SLIP link over a local TCP socket (external simulator). */
enum class TransportKind { SIMULATOR, LOOPBACK_HTTP, PCF, PCF_BRIDGE, PCF_BLUETOOTH }

sealed class TransportStatus {
    object Stopped : TransportStatus() { override fun toString() = "stopped" }
    data class Ready(val detail: String) : TransportStatus() { override fun toString() = "ready ($detail)" }
    data class Failed(val reason: String) : TransportStatus() { override fun toString() = "failed: $reason" }
}

/** Phone side of a transport: accepts unit requests and passes them to the handler. */
interface PhoneTransport {
    val kind: TransportKind
    val status: TransportStatus
    fun start(handler: RequestHandler)
    fun stop()
}

/** What the unit side gets back for one request. */
sealed class Outcome(val requestId: Int) {
    class Response(requestId: Int, val status: Int, val body: ByteArray) : Outcome(requestId)
    class Failure(requestId: Int, val reason: String) : Outcome(requestId)
}

/**
 * Unit side of a transport, used by the virtual VP2. [send] starts one exchange; completed outcomes are
 * collected with [poll] on the caller's thread, so the client state machine stays single-threaded.
 */
interface UnitChannel {
    fun send(req: Request, nowMs: Long)
    fun poll(nowMs: Long): List<Outcome>
    fun close() {}
}

/** Faults the simulator can inject between the unit and the phone (cf. navlink_sim/faults.py). */
class FaultSettings {
    @Volatile var linkDown = false        // every request fails at once (BT/PCF link down)
    @Volatile var blackhole = false       // requests vanish; the client times out
    @Volatile var latencyMs = 40          // one-way delay of the reply
    @Volatile var corrupt = false         // replies are replaced by garbage
    @Volatile var replay = false          // the previous 200 reply is delivered again (duplicate seq)
}

/**
 * Simulator transport: no sockets. Requests go straight to the handler and the reply is delivered after
 * the configured latency, with optional faults. Deterministic for a given clock.
 */
class SimulatorTransport(val faults: FaultSettings = FaultSettings()) : PhoneTransport, UnitChannel {
    override val kind = TransportKind.SIMULATOR
    @Volatile private var handler: RequestHandler? = null
    private val pending = ArrayList<Pair<Long, Outcome>>()
    private var lastOk: HttpReply? = null

    override val status: TransportStatus
        get() = if (handler == null) TransportStatus.Stopped else TransportStatus.Ready("in-process")

    override fun start(handler: RequestHandler) { this.handler = handler }
    override fun stop() { handler = null; synchronized(pending) { pending.clear() } }

    override fun send(req: Request, nowMs: Long) {
        val h = handler
        val out: Outcome? = when {
            h == null || faults.linkDown -> Outcome.Failure(req.id, "link down")
            faults.blackhole -> null
            else -> {
                var reply = h.handle(req.pathAndQuery)
                if (faults.replay && reply.status == 200 && !req.isHello) lastOk?.let { reply = it }
                if (reply.status == 200 && !req.isHello) lastOk = reply
                if (faults.corrupt) reply = HttpReply(200, "{\"t\":\"state\",\"v\":1,".toByteArray())
                Outcome.Response(req.id, reply.status, reply.body)
            }
        }
        if (out != null) synchronized(pending) { pending.add(nowMs + maxOf(0, faults.latencyMs) * 2L to out) }
    }

    override fun poll(nowMs: Long): List<Outcome> = synchronized(pending) {
        val due = pending.filter { it.first <= nowMs }
        pending.removeAll(due.toSet())
        due.map { it.second }
    }
}

/** Loopback HTTP transport: a real HTTP/1.1 server (127.0.0.1 by default) speaking the docs/20 binding. */
class LoopbackHttpTransport(val port: Int = 8765, val bindLoopbackOnly: Boolean = true) : PhoneTransport {
    override val kind = TransportKind.LOOPBACK_HTTP
    @Volatile private var server: MiniHttpServer? = null
    @Volatile private var failure: String? = null

    override val status: TransportStatus
        get() = failure?.let { TransportStatus.Failed(it) }
            ?: server?.let { TransportStatus.Ready("http://${if (bindLoopbackOnly) "127.0.0.1" else "0.0.0.0"}:${it.boundPort}") }
            ?: TransportStatus.Stopped

    val boundPort get() = server?.boundPort ?: -1

    override fun start(handler: RequestHandler) {
        stop()
        try {
            server = MiniHttpServer(port, bindLoopbackOnly, handler).also { it.start() }
            failure = null
        } catch (e: IOException) {
            failure = e.message ?: e.javaClass.simpleName
        }
    }

    override fun stop() {
        server?.close()
        server = null
    }
}

/** Unit-side HTTP client channel (what the plugin's HttpWebRequest does, off-device). */
class HttpUnitChannel(private val baseUrl: String, private val timeoutMs: Int = 2500) : UnitChannel {
    private val exec: ExecutorService = Executors.newSingleThreadExecutor { r -> Thread(r, "navlink-unit-http").apply { isDaemon = true } }
    private val done = ConcurrentLinkedQueue<Outcome>()

    override fun send(req: Request, nowMs: Long) {
        exec.execute {
            done.add(
                try {
                    val c = URL(baseUrl + req.pathAndQuery).openConnection() as HttpURLConnection
                    c.connectTimeout = timeoutMs
                    c.readTimeout = timeoutMs
                    c.useCaches = false
                    c.setRequestProperty("Connection", "close")
                    val code = c.responseCode
                    val stream = if (code >= 400) c.errorStream else c.inputStream
                    val body = stream?.use { it.readBytes() } ?: ByteArray(0)
                    c.disconnect()
                    Outcome.Response(req.id, code, body)
                } catch (e: IOException) {
                    Outcome.Failure(req.id, e.javaClass.simpleName + (e.message?.let { ": $it" } ?: ""))
                },
            )
        }
    }

    override fun poll(nowMs: Long): List<Outcome> {
        val out = ArrayList<Outcome>()
        while (true) out.add(done.poll() ?: break)
        return out
    }

    override fun close() { exec.shutdownNow() }
}

/**
 * PCF transport (docs/54): the phone end of the unit's PCF link. Below the [RequestHandler] it runs the :pcf stack
 * (DCC answer, SLIP, IPv4/TCP at 192.168.1.1:80, HTTP with absolute-form targets, /app/properties); only
 * `/navlink/…` requests reach the handler, already in origin form. The byte link comes from [acceptorFactory]
 * (called on every start): an in-process pipe or the development TCP bridge. No Bluetooth in S0.3.
 */
class PcfTransport(
    private val acceptorFactory: () -> LinkAcceptor,
    val config: PcfConfig = PcfConfig(),
    override val kind: TransportKind = TransportKind.PCF,
    /** Monotonic ms clock; Android callers must inject `MonoClock(SystemClock::elapsedRealtime)`. */
    private val clock: MonoClock = MonoClock.SYSTEM,
    /** DCC mode for each NEW link (S0.4.1 debug toggle); an active link keeps the mode it started with. */
    private val dccMode: () -> DccMode = { config.dccMode },
) : PhoneTransport {
    @Volatile private var service: PcfLinkService? = null
    @Volatile private var failure: String? = null
    @Volatile var onEvent: (String) -> Unit = {}

    override val status: TransportStatus
        get() = failure?.let { TransportStatus.Failed(it) }
            ?: service?.snapshot()?.let { TransportStatus.Ready("${it.state.name.lowercase()} · ${it.detail}") }
            ?: TransportStatus.Stopped

    fun snapshot(): PcfServiceSnapshot? = service?.snapshot()

    override fun start(handler: RequestHandler) {
        stop()
        val acceptor = try {
            acceptorFactory()
        } catch (e: IOException) {
            failure = e.message ?: e.javaClass.simpleName
            return
        }
        failure = null
        val router = PcfRouter(config) { pq ->
            val r = handler.handle(pq)
            PcfReply(r.status, r.contentType, r.body)
        }
        service = PcfLinkService(acceptor, config, router, clock::nowMs, linkConfig = { config.withDcc(dccMode()) }).also { it.onEvent = { e -> onEvent(e) }; it.start() }
    }

    override fun stop() {
        service?.stop()
        service = null
    }
}

/**
 * Unit side over PCF for the virtual VP2: the reference [NavLinkClient]'s requests become HTTP GETs through the
 * proxy 192.168.1.1 (absolute form) on a [VirtualVp2], over an in-process [PipeLink] handed to [acceptor]. The link
 * is redialled [redialMs] after a drop (the unit's real retry interval is UNK). [faults] map onto the pipe:
 * linkDown = RFCOMM drop (no redial while set), blackhole = phone replies vanish, latency = one-way delay both ways,
 * corrupt = damaged bytes (caught by IP/TCP checksums and retransmitted, unlike the simulator's garbage body);
 * replay has no meaning under TCP and is ignored.
 */
class PcfUnitChannel(
    val vp2: VirtualVp2,
    private val acceptor: PipeAcceptor,
    private val faults: FaultSettings = FaultSettings(),
    /** Monotonic ms clock; Android callers must inject `SystemClock::elapsedRealtime`. */
    private val clock: () -> Long = { System.nanoTime() / 1_000_000 },
    private val requestTimeoutMs: Long = ClientConfig().requestTimeoutMs.toLong(),
    val redialMs: Long = 2000,
) : UnitChannel {
    private val pending = ArrayList<Pair<Int, UnitExchange>>()
    private val failed = ArrayList<Outcome>()
    private var ends: Pair<PipeLink, PipeLink>? = null
    private var nextDial = 0L
    var dials = 0
        private set

    override fun send(req: Request, nowMs: Long) {
        pending += req.id to vp2.get(BASE + req.pathAndQuery, nowMs, timeoutMs = requestTimeoutMs)
    }

    override fun poll(nowMs: Long): List<Outcome> {
        applyFaults()
        val linkUp = ends?.first?.isClosed == false && vp2.state != Vp2LinkState.DOWN && vp2.state != Vp2LinkState.DCC_FAILED
        if (!linkUp && !faults.linkDown && nowMs >= nextDial) dial(nowMs)
        vp2.step(nowMs)
        val out = ArrayList<Outcome>(failed)
        failed.clear()
        val it = pending.iterator()
        while (it.hasNext()) {
            val (id, ex) = it.next()
            if (!ex.done) continue
            it.remove()
            out += if (ex.error != null) Outcome.Failure(id, ex.error!!) else Outcome.Response(id, ex.status, ex.body ?: ByteArray(0))
        }
        return out
    }

    private fun dial(nowMs: Long) {
        nextDial = nowMs + redialMs
        val pair = PipeLink.pair(clock)
        ends = pair
        dials++
        acceptor.offer(pair.second)
        vp2.attach(pair.first, nowMs)
    }

    private fun applyFaults() {
        val (u, p) = ends ?: return
        if (faults.linkDown && !u.isClosed) u.close()
        p.faults.blackhole = faults.blackhole
        p.faults.latencyMs = maxOf(0, faults.latencyMs)
        u.faults.latencyMs = maxOf(0, faults.latencyMs)
        p.faults.corruptEvery = if (faults.corrupt) 3 else 0
    }

    override fun close() {
        ends?.first?.close()
        vp2.detach("closed", clock())
    }

    companion object {
        const val BASE = "http://192.168.1.1"
    }
}
