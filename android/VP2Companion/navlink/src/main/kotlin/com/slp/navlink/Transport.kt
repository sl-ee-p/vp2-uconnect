// Transport abstraction between the phone endpoint and a NavLink client (the VP2, or a stand-in).
// The phone side only ever sees PhoneTransport + RequestHandler, so providers and the endpoint never
// depend on how bytes travel. Implementations: in-process simulator, loopback HTTP, and the future PCF link.
package com.slp.navlink

import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.ConcurrentLinkedQueue
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors

fun interface RequestHandler {
    fun handle(pathAndQuery: String): HttpReply
}

enum class TransportKind { SIMULATOR, LOOPBACK_HTTP, PCF }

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
 * Future Bluetooth/PCF transport. Deliberately NOT implemented in S0: the framing between the phone and
 * the unit's CVTOPCF stack (SLIP vs PPP over RFCOMM), the unit's IP/MTU settings and the RFCOMM role are not
 * yet established by evidence (docs/37, docs/43 Q4, docs/46). What it will have to provide:
 *  1. an RFCOMM server socket on UUID 2AA1B750-4346-420E-80CF-8F38CE1AD163 (the unit is the client, doc 19);
 *  2. the link framing (SLIP or PPP/LCP/IPCP) and a minimal IPv4 + TCP endpoint as 192.168.1.1;
 *  3. an HTTP/1.1 server on TCP port 80 feeding this same [RequestHandler];
 *  4. answers for the host's own polls (e.g. /app/properties) so the unit keeps the link up.
 * Until then [start] reports a failure and nothing touches Bluetooth.
 */
class PcfTransport : PhoneTransport {
    override val kind = TransportKind.PCF
    override var status: TransportStatus = TransportStatus.Stopped
        private set

    override fun start(handler: RequestHandler) {
        status = TransportStatus.Failed("PCF transport not implemented in S0 (framing unverified, see docs/46)")
    }

    override fun stop() { status = TransportStatus.Stopped }
}
