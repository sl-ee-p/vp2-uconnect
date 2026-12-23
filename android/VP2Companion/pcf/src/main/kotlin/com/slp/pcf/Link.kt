// The byte-stream seam below SLIP (docs/54 section 6). The real PCF link is an RFCOMM socket the unit opens to
// the phone (docs/49 section 2); S0.3 deliberately has no Bluetooth implementation. Provided here:
//   PipeLink       in-memory pair with faults, for tests and the in-app virtual VP2
//   TcpLinkAcceptor  development bridge: raw SLIP bytes over a local TCP socket (tools/pcf_sim.py --connect)
// and PcfLinkService, the thread that accepts links and drives PcfLinkSession.
package com.slp.pcf

import java.io.Closeable
import java.io.IOException
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.net.SocketTimeoutException
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit
import kotlin.random.Random

/** A connected, reliable, ordered byte stream (what an RFCOMM socket gives). */
interface ByteLink : Closeable {
    /** Up to [buf].size bytes; 0 when nothing arrived within [timeoutMs]; -1 at end of stream. */
    fun read(buf: ByteArray, timeoutMs: Int): Int
    fun write(data: ByteArray)
    val description: String
}

interface LinkAcceptor : Closeable {
    /** Next incoming link, or null after [timeoutMs]. */
    fun accept(timeoutMs: Int): ByteLink?
    val description: String
}

/** Faults on one direction of a [PipeLink] (cf. the Pipe of tools/pcf_sim.py). */
class LinkFaults {
    @Volatile var latencyMs = 0
    /** Drop every n-th written chunk (0 = never). On a real RFCOMM link this cannot happen without a drop; it tests TCP recovery. */
    @Volatile var dropEvery = 0
    /** Flip one byte in every n-th written chunk (0 = never). */
    @Volatile var corruptEvery = 0
    /** Swallow everything (silent peer). */
    @Volatile var blackhole = false
    internal var count = 0
}

/**
 * In-memory link. [pair] gives the two ends; writes on one end are read on the other after the configured latency
 * (measured with [clock]). Thread-safe; [read] with timeout 0 never blocks.
 */
class PipeLink private constructor(
    override val description: String,
    private val rx: LinkedBlockingQueue<Pair<Long, ByteArray>>,
    private val tx: LinkedBlockingQueue<Pair<Long, ByteArray>>,
    private val clock: () -> Long,
    val faults: LinkFaults,
    private val state: Shared,
) : ByteLink {
    private class Shared { @Volatile var closed = false }
    private var leftover: ByteArray? = null
    private var leftoverOff = 0

    override fun read(buf: ByteArray, timeoutMs: Int): Int {
        leftover?.let { return drain(it, buf) }
        val deadline = clock() + timeoutMs.coerceAtLeast(0)
        while (true) {
            // FIFO with non-decreasing delivery times (one writer per direction), so only the head matters.
            val head = rx.peek()
            if (head != null && head.first <= clock()) {
                rx.poll()
                leftover = head.second; leftoverOff = 0
                return drain(head.second, buf)
            }
            if (head == null && state.closed) return -1
            if (clock() >= deadline) return 0
            Thread.sleep(1)
        }
    }

    private fun drain(src: ByteArray, buf: ByteArray): Int {
        val n = minOf(buf.size, src.size - leftoverOff)
        src.copyInto(buf, 0, leftoverOff, leftoverOff + n)
        leftoverOff += n
        if (leftoverOff == src.size) leftover = null
        return n
    }

    override fun write(data: ByteArray) {
        if (state.closed) throw IOException("link closed")
        val f = faults
        f.count++
        if (f.blackhole || (f.dropEvery > 0 && f.count % f.dropEvery == 0)) return
        var d = data
        if (f.corruptEvery > 0 && f.count % f.corruptEvery == 0 && d.size > 2) { d = d.copyOf(); d[d.size / 2] = (d[d.size / 2].toInt() xor 0x5A).toByte() }
        tx.add(clock() + f.latencyMs to d)
    }

    override fun close() { state.closed = true }

    val isClosed get() = state.closed

    companion object {
        /**
         * Two connected ends: `first` = unit side, `second` = phone side. Faults apply to what each end writes.
         * [clock] is a monotonic ms clock (Android callers must pass `SystemClock::elapsedRealtime`, since
         * `System.nanoTime()` stops in deep sleep).
         */
        fun pair(clock: () -> Long = { System.nanoTime() / 1_000_000 }): Pair<PipeLink, PipeLink> {
            val a2b = LinkedBlockingQueue<Pair<Long, ByteArray>>()
            val b2a = LinkedBlockingQueue<Pair<Long, ByteArray>>()
            val s = Shared()
            return PipeLink("pipe:unit", b2a, a2b, clock, LinkFaults(), s) to PipeLink("pipe:phone", a2b, b2a, clock, LinkFaults(), s)
        }
    }
}

/** Accepts [PipeLink] ends handed over with [offer] (in-process virtual VP2). */
class PipeAcceptor : LinkAcceptor {
    private val queue = LinkedBlockingQueue<ByteLink>()
    override val description = "in-process pipe"
    fun offer(link: ByteLink) { queue.add(link) }
    override fun accept(timeoutMs: Int): ByteLink? = queue.poll(timeoutMs.toLong(), TimeUnit.MILLISECONDS)
    override fun close() { queue.clear() }
}

/**
 * Development bridge: a TCP listener whose connections carry the raw RFCOMM byte stream (DCC text + SLIP), so a
 * simulator on the PC can play the unit (`adb forward tcp:P tcp:P`, then `tools/pcf_sim.py --connect 127.0.0.1:P`).
 * Bound to 127.0.0.1 only. Never used for the car.
 */
class TcpLinkAcceptor(port: Int) : LinkAcceptor {
    private val server = ServerSocket().apply {
        reuseAddress = true
        bind(InetSocketAddress(InetAddress.getByName("127.0.0.1"), port))
    }
    val boundPort get() = server.localPort
    override val description get() = "tcp bridge 127.0.0.1:$boundPort"

    override fun accept(timeoutMs: Int): ByteLink? {
        server.soTimeout = timeoutMs.coerceAtLeast(1)
        return try { SocketLink(server.accept()) } catch (e: SocketTimeoutException) { null }
    }

    override fun close() = server.close()
}

class SocketLink(private val s: Socket) : ByteLink {
    init { s.tcpNoDelay = true }
    override val description = "tcp ${s.remoteSocketAddress}"
    private val input = s.getInputStream()
    private val out = s.getOutputStream()

    override fun read(buf: ByteArray, timeoutMs: Int): Int {
        s.soTimeout = timeoutMs.coerceAtLeast(1)
        return try { input.read(buf) } catch (e: SocketTimeoutException) { 0 }
    }

    override fun write(data: ByteArray) { out.write(data); out.flush() }
    override fun close() = s.close()
}

enum class PcfLinkState { STOPPED, LISTENING, CONNECTED, FAILED }

data class PcfServiceSnapshot(
    val state: PcfLinkState,
    val detail: String,
    val linksAccepted: Long,
    val linkDrops: Long,
    val dccAnswered: Long,
    val bytesIn: Long,
    val bytesOut: Long,
    val slip: String,
    val ip: String,
    val router: String,
    val openHttp: Int,
    val httpErrors: Long,
    /** DCC mode of the active link (null: no link) and the mode the next link will use (S0.4.1). */
    val sessionDcc: DccMode? = null,
    val nextDcc: DccMode = DccMode.ANSWER_BEFORE_FRAMING,
)

/**
 * Runs the phone end on one thread: waits for a link, serves it with a fresh [PcfLinkSession] until it drops, and
 * waits again. A new link while one is active replaces it (the unit redialled; the old socket is stale). Session
 * totals survive links; per-link counters are summed into them when a link ends.
 */
class PcfLinkService(
    private val acceptor: LinkAcceptor,
    val config: PcfConfig,
    val router: PcfRouter,
    /** Monotonic ms clock; Android callers must inject `SystemClock::elapsedRealtime` (`nanoTime()` stops in Doze). */
    private val clock: () -> Long = { System.nanoTime() / 1_000_000 },
    private val random: Random = Random.Default,
    private val tickMs: Int = 10,
    /** Read once per accepted link (S0.4.1): a changed setting applies from the next link, never mid-session. */
    private val linkConfig: () -> PcfConfig = { config },
) {
    @Volatile private var sessionDcc: DccMode? = null
    @Volatile var state = PcfLinkState.STOPPED
        private set
    @Volatile private var detail = ""
    @Volatile private var running = false
    private var thread: Thread? = null
    private var link: ByteLink? = null
    private var session: PcfLinkSession? = null
    private var accepted = 0L
    private var drops = 0L
    private var pastDcc = 0L; private var pastIn = 0L; private var pastOut = 0L; private var pastHttpErr = 0L
    private var lastSession: PcfLinkSession? = null
    var onEvent: (String) -> Unit = {}

    fun start() {
        if (running) return
        running = true
        state = PcfLinkState.LISTENING
        detail = acceptor.description
        thread = Thread(::loop, "pcf-link").apply { isDaemon = true; start() }
    }

    fun stop() {
        running = false
        thread?.interrupt()
        thread?.join(2000)
        thread = null
        synchronized(this) { endLink("stopped") }
        try { acceptor.close() } catch (_: IOException) {}
        state = PcfLinkState.STOPPED
    }

    private fun loop() {
        val buf = ByteArray(4096)
        var lastAcceptCheck = Long.MIN_VALUE
        while (running) {
            try {
                val cur = link
                if (cur == null) {
                    val l = acceptor.accept(200) ?: continue
                    synchronized(this) { begin(l) }
                    continue
                }
                val now = clock()
                if (lastAcceptCheck == Long.MIN_VALUE || now - lastAcceptCheck >= 200) {
                    lastAcceptCheck = now
                    acceptor.accept(1)?.let { l -> synchronized(this) { endLink("replaced by a new link"); begin(l) }; continue }
                }
                val n = cur.read(buf, tickMs)
                synchronized(this) {
                    val s = session ?: return@synchronized
                    if (n < 0) { endLink("link closed by peer"); return@synchronized }
                    if (n > 0) s.onBytes(buf, 0, n, clock())
                    s.tick(clock())
                }
            } catch (e: InterruptedException) {
                break
            } catch (e: IOException) {
                synchronized(this) { endLink("link error: ${e.message ?: e.javaClass.simpleName}") }
            }
        }
    }

    private fun begin(l: ByteLink) {
        link = l
        accepted++
        val cfg = linkConfig()
        sessionDcc = cfg.dccMode
        val s = PcfLinkSession(cfg, router, random) { bytes ->
            try { l.write(bytes) } catch (e: IOException) { /* the read side notices the drop */ }
        }
        session = s
        lastSession = s
        state = PcfLinkState.CONNECTED
        detail = l.description
        onEvent("pcf link up (${l.description})")
    }

    private fun endLink(why: String) {
        val s = session
        if (s != null) {
            s.close(why)
            pastDcc += s.stats.dccAnswered; pastIn += s.stats.bytesIn; pastOut += s.stats.bytesOut; pastHttpErr += s.stats.httpErrors
            drops++
            onEvent("pcf link down: $why")
        }
        try { link?.close() } catch (_: IOException) {}
        link = null
        session = null
        sessionDcc = null
        if (running) { state = PcfLinkState.LISTENING; detail = acceptor.description }
    }

    @Synchronized
    fun snapshot(): PcfServiceSnapshot {
        val s = session
        val last = lastSession
        return PcfServiceSnapshot(
            state, detail, accepted, drops,
            pastDcc + (s?.stats?.dccAnswered ?: 0), pastIn + (s?.stats?.bytesIn ?: 0), pastOut + (s?.stats?.bytesOut ?: 0),
            last?.slip?.stats?.toString() ?: "", last?.ip?.stats?.toString() ?: "", router.stats.toString(),
            s?.openHttpConnections ?: 0, pastHttpErr + (s?.stats?.httpErrors ?: 0),
            sessionDcc, linkConfig().dccMode,
        )
    }
}
