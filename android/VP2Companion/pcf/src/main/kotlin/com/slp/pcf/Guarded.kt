// M4 (docs/42, docs/05): guarded answering on the PCF RFCOMM link. The first mode that sends data to the unit, so it
// answers exactly one thing: TCP to 192.168.1.1:80 from the unit's own address 192.168.1.2. Everything else is
// silently ignored (no RST, no ICMP, no DCC), 192.168.1.100 is never answered (Hard Rule 6), and a last-line output
// filter drops any datagram that is not TCP from port 80 to the unit. Every datagram in and out and every HTTP
// exchange is written to a file log; time and link limits end the session for good.
package com.slp.pcf

import java.io.IOException
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.TimeZone
import kotlin.random.Random

object Guarded {
    /** SWL MediaDetector / LT trace server (docs/05): never answered. */
    val SWL = IpAddr.parse("192.168.1.100")

    /** Only TCP, only from our port 80, only to the unit. */
    fun outputAllowed(dst: Int, protocol: Int, payload: ByteArray, httpPort: Int = 80): Boolean =
        dst == IpAddr.UNIT && protocol == Ipv4.TCP && payload.size >= 20 &&
            ((payload[0].toInt() and 0xFF) shl 8 or (payload[1].toInt() and 0xFF)) == httpPort

    fun config(base: PcfConfig = PcfConfig()) = PcfConfig(
        phoneAddr = IpAddr.PHONE,
        httpPort = 80,
        dccMode = DccMode.OFF,
        properties = base.properties,
        gpsAnswer = base.gpsAnswer,
        ip = IpConfig(
            answerPing = false,
            tcp = base.ip.tcp,
            resetUnknown = false,
            allowedPeer = IpAddr.UNIT,
            outputGuard = { d, p, pl -> outputAllowed(d, p, pl) },
            neverAnswer = setOf(SWL),
        ),
        benchMaxBytes = 256 * 1024,
    )

    /** One-line summary of an IPv4 datagram: src:port>dst:port proto flags len. */
    fun describe(pkt: ByteArray): String = try {
        val p = Ipv4.parse(pkt)
        val head = "${IpAddr.format(p.src)}>${IpAddr.format(p.dst)}"
        if (p.protocol == Ipv4.TCP) {
            val s = TcpSegment.parse(p)
            val f = buildString {
                if (s.syn) append('S'); if (s.ack) append('A'); if (s.fin) append('F'); if (s.rst) append('R')
            }
            "tcp ${IpAddr.format(s.src)}:${s.srcPort}>${IpAddr.format(s.dst)}:${s.dstPort} $f seq=${s.seq} ack=${s.ackNum} len=${s.payload.size}"
        } else "proto=${p.protocol} $head len=${pkt.size}"
    } catch (e: PacketException) { "unparsed (${e.reason}) len=${pkt.size}" }
}

class GuardedLimits(
    /** Each accepted link is closed after this long. */
    val holdMs: Long = 180_000,
    /** After this many links the server socket closes for good. */
    val maxLinks: Int = 3,
    /** Total time from start, after which everything closes for good. */
    val maxListenMs: Long = 600_000,
    /** HTTP body bytes logged per exchange. */
    val bodyLogBytes: Int = 400,
    /**
     * Bluetooth addresses (upper case, as in the link description) that may be served. Mandatory: any other peer is
     * closed at once without a byte sent and does not count as a link (Pi rehearsal vs the car, which dials at once).
     */
    val allowedPeers: Set<String> = emptySet(),
) {
    init { require(allowedPeers.isNotEmpty()) { "GuardedLimits needs an explicit peer allowlist" } }
}

enum class GuardedState { IDLE, LISTENING, ANSWERING, FINISHED }

data class GuardedSnapshot(
    val state: GuardedState, val reason: String, val links: Int, val bytesIn: Long, val bytesOut: Long,
    val exchanges: Long, val guardDrops: Long, val silentDrops: Long, val neverAnswer: Long, val logErrors: Long,
)

class PcfGuardedAnswerer(
    private val acceptor: LinkAcceptor,
    private val sink: ObserveSink,
    private val limits: GuardedLimits = GuardedLimits(),
    private val config: PcfConfig = Guarded.config(),
    /** Monotonic ms clock; Android callers must inject `SystemClock::elapsedRealtime`. */
    private val clock: () -> Long = { System.nanoTime() / 1_000_000 },
    private val wallClock: () -> Long = System::currentTimeMillis,
    private val random: Random = Random.Default,
    /** NavLink over the car link (paths under `/navlink/`); null answers 503 "navlink not running". Same guards either way. */
    private val navlink: PcfRouteHandler? = null,
) {
    init {
        // The guard is the point of this class: refuse a configuration without it.
        require(config.dccMode == DccMode.OFF && !config.ip.answerPing && !config.ip.resetUnknown &&
            config.ip.allowedPeer == IpAddr.UNIT && config.ip.outputGuard != null && Guarded.SWL in config.ip.neverAnswer) {
            "PcfGuardedAnswerer needs the guarded configuration (Guarded.config())"
        }
    }

    @Volatile var state = GuardedState.IDLE
        private set
    @Volatile private var reason = ""
    @Volatile private var links = 0
    @Volatile private var bytesIn = 0L
    @Volatile private var bytesOut = 0L
    @Volatile private var exchanges = 0L
    @Volatile private var guardDrops = 0L
    @Volatile private var silentDrops = 0L
    @Volatile private var neverAnswer = 0L
    @Volatile private var logErrors = 0L
    @Volatile private var rejected = 0
    @Volatile private var current: ByteLink? = null
    @Volatile private var stopRequested = false
    @Volatile private var stopWhy = "stopped by user"
    private var thread: Thread? = null
    private val finishLock = Any()
    var onEvent: (String) -> Unit = {}

    fun snapshot() = GuardedSnapshot(state, reason, links, bytesIn, bytesOut, exchanges, guardDrops, silentDrops, neverAnswer, logErrors)

    @Synchronized fun start(): Boolean {
        if (state != GuardedState.IDLE) return false
        state = GuardedState.LISTENING
        record("START guarded-answer ${acceptor.description} only=192.168.1.2>192.168.1.1:80 dcc=off ping=off rst=off " +
            "hold=${limits.holdMs}ms maxLinks=${limits.maxLinks} maxListen=${limits.maxListenMs}ms peers=${limits.allowedPeers} navlink=${if (navlink != null) "on" else "off"}")
        thread = Thread(::loop, "pcf-guarded").apply { isDaemon = true; start() }
        return true
    }

    fun stop(why: String = "stopped by user") {
        stopWhy = why
        stopRequested = true
        try { current?.close() } catch (_: IOException) {}
        thread?.let { it.interrupt(); it.join(3000) }
        finish(why)
    }

    private fun loop() {
        val t0 = clock()
        try {
            while (!stopRequested) {
                val left = limits.maxListenMs - (clock() - t0)
                if (left <= 0) { finish("limit: listened ${limits.maxListenMs} ms"); return }
                val l = acceptor.accept(minOf(200L, left).toInt()) ?: continue
                if (stopRequested) { try { l.close() } catch (_: IOException) {}; break }
                val peer = l.description.uppercase()
                if (limits.allowedPeers.none { it in peer }) {
                    try { l.close() } catch (_: IOException) {}
                    rejected++
                    record("REJECT peer=${redact(l.description)} (not in allowlist; closed, nothing sent)")
                    continue
                }
                links++
                serve(links, l, t0)
                if (links >= limits.maxLinks) { finish("limit: ${limits.maxLinks} links"); return }
            }
        } catch (_: InterruptedException) {
        } catch (e: Exception) {
            finish("guarded error: ${e.javaClass.simpleName}: ${e.message}")
            return
        }
        finish(stopWhy)
    }

    private fun serve(n: Int, l: ByteLink, t0: Long) {
        current = l
        state = GuardedState.ANSWERING
        val start = clock()
        record("ACCEPT #$n peer=${redact(l.description)}")
        val router = PcfRouter(config, navlink)
        router.onExchange = { req, resp ->
            exchanges++
            val body = if (req.target.contains("/bench?")) "<${resp.body.size} pattern bytes>" else resp.body.copyOf(minOf(resp.body.size, limits.bodyLogBytes)).toString(Charsets.UTF_8).replace("\n", "\\n").replace("\r", "\\r")
            record("HTTP #$n ${req.method} ${req.target} -> ${resp.status} len=${resp.body.size} body=$body")
        }
        var linkOut = 0L
        var linkIn = 0L
        val session = PcfLinkSession(config, router, random,
            onPacketIn = { record("IN  #$n ${Guarded.describe(it)}") },
            onPacketOut = { record("OUT #$n ${Guarded.describe(it)}") },
        ) { bytes ->
            try { l.write(bytes); linkOut += bytes.size; bytesOut += bytes.size } catch (e: IOException) { /* dropped below on read */ }
        }
        val buf = ByteArray(4096)
        var why: String
        while (true) {
            if (stopRequested) { why = stopWhy; break }
            val now = clock()
            val holdLeft = limits.holdMs - (now - start)
            val listenLeft = limits.maxListenMs - (now - t0)
            if (holdLeft <= 0) { why = "hold timeout ${limits.holdMs} ms"; break }
            if (listenLeft <= 0) { why = "listen limit reached"; break }
            val r = try { l.read(buf, minOf(50L, holdLeft, listenLeft).toInt()) } catch (e: IOException) {
                why = if (stopRequested) stopWhy else "read error: ${e.message}"; break
            } catch (e: InterruptedException) { why = stopWhy; break }
            if (r < 0) { why = "closed by peer"; break }
            if (r > 0) { linkIn += r; bytesIn += r; session.onBytes(buf, 0, r, clock()) }
            session.tick(clock())
        }
        session.close(why)
        try { l.close() } catch (_: IOException) {}
        current = null
        val ip = session.ip.stats
        guardDrops += ip.guardDrops; silentDrops += ip.silentDrops; neverAnswer += ip.neverAnswer
        record("CLOSE #$n reason=$why bytesIn=$linkIn bytesOut=$linkOut durationMs=${clock() - start} ip=[$ip] http=[${router.stats}]")
        if (state == GuardedState.ANSWERING) state = GuardedState.LISTENING
    }

    private fun finish(why: String) {
        synchronized(finishLock) {
            if (state == GuardedState.FINISHED) return
            try { acceptor.close() } catch (_: IOException) {}
            state = GuardedState.FINISHED
            reason = why
            record("FINISH reason=$why links=$links rejected=$rejected bytesIn=$bytesIn bytesOut=$bytesOut exchanges=$exchanges guardDrops=$guardDrops silentDrops=$silentDrops never100=$neverAnswer")
        }
    }

    private fun record(event: String) {
        val line = "${utc(wallClock())} $event"
        onEvent(line)
        try { sink.append(line) } catch (e: Exception) { logErrors++ }
    }

    private companion object {
        /** The car's Bluetooth name carries the VIN: keep it out of the log. */
        fun redact(s: String) = s.replace(Regex("ZAR[0-9A-Z]{14}"), "<VIN>")
        fun utc(ms: Long): String = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss.SSS'Z'", Locale.ROOT)
            .apply { timeZone = TimeZone.getTimeZone("UTC") }.format(Date(ms))
    }
}
