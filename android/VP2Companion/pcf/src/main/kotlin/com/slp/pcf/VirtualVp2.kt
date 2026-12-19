// Virtual VP2: the unit's side of the PCF link, for off-car tests and the companion's development mode only.
// Models what docs/49 establishes (DCC request, SLIP, IPv4 192.168.1.2, HTTP through the proxy 192.168.1.1 in
// absolute form, the host's User-Agent and x-pcf-ssl rewrite, the /app/properties poll timings). The TCP and DCC
// timing details of Windows CE are UNK; the values here are ASSUMED and configurable.
package com.slp.pcf

import java.io.IOException
import javax.xml.parsers.DocumentBuilderFactory
import kotlin.random.Random

class Vp2Config(
    val unitAddr: Int = IpAddr.UNIT,
    val proxyAddr: Int = IpAddr.PHONE,
    val proxyPort: Int = 80,
    val sendDcc: Boolean = true,
    val dccRequest: String = "CLIENT",
    val dccResponse: String = "CLIENTSERVER",
    val dccTimeoutMs: Long = 3000,                 // ASSUMED (UNIMODEM timer not read)
    val dccRetries: Int = 3,                       // CONFIRMED default DCCRetries
    val leadingEnd: Boolean = true,
    val requestTimeoutMs: Long = 15_000,           // CONFIRMED host timeout for /app/properties
    val maxConnections: Int = 2,                   // INF: .NET CF default per-host limit
    val userAgent: String = "Mozilla/5.0 (Windows; U; MSIE 9.0; Windows NT 9.0; en-US)",   // CONFIRMED
    val ip: IpConfig = IpConfig(tcp = TcpConfig(mss = 536)),
    /** Emulate the host's own poll: 60 s after a good answer, 15 s after a failure (CONFIRMED). */
    val hostPoll: Boolean = false,
    val hostPollGoodMs: Long = 60_000,
    val hostPollRetryMs: Long = 15_000,
)

enum class Vp2LinkState { DOWN, DCC, UP, DCC_FAILED }

class UnitExchange internal constructor(val id: Int, val url: String, val startedMs: Long, internal val raw: ByteArray, val timeoutMs: Long) {
    var status = -1; internal set
    var headers: Map<String, String> = emptyMap(); internal set
    var body: ByteArray? = null; internal set
    var error: String? = null; internal set
    var finishedMs = -1L; internal set
    val done get() = status >= 0 || error != null
}

class Vp2Stats {
    var dials = 0L; var dccAttempts = 0L; var requests = 0L; var responses = 0L; var failures = 0L; var timeouts = 0L
    var hostPolls = 0L; var hostPollOk = 0L; var hostPollFail = 0L; var badProperties = 0L; var aclErrors = 0L
    var bytesIn = 0L; var bytesOut = 0L
    var lastProperties: Map<String, String> = emptyMap()

    override fun toString() = "dials=$dials req=$requests ok=$responses fail=$failures tmo=$timeouts hostPoll=$hostPollOk/$hostPolls"
}

class VirtualVp2(val config: Vp2Config = Vp2Config(), private val random: Random = Random.Default) {
    val stats = Vp2Stats()
    var state = Vp2LinkState.DOWN
        private set
    var lastError = ""
        private set

    private var link: ByteLink? = null
    private var ip: IpStack? = null
    private var slip = SlipDecoder()
    private var dccStarted = 0L
    private var dccTries = 0
    private val dccRx = StringBuilder()
    private var nextId = 1
    private val conns = ArrayList<UnitConn>()
    private val queue = ArrayDeque<UnitExchange>()
    private val buf = ByteArray(4096)
    private var nextHostPoll = -1L
    private var hostExchange: UnitExchange? = null

    private inner class UnitConn(val tcp: TcpConnection) {
        var current: UnitExchange? = null
        val rx = java.io.ByteArrayOutputStream()
        var reusable = true
    }

    /** RFCOMM connected (stand-in): start DCC, or go straight to IP. */
    fun attach(l: ByteLink, nowMs: Long) {
        detach("redial", nowMs)
        link = l
        stats.dials++
        slip = SlipDecoder()
        ip = IpStack(config.unitAddr, config.ip, random) { pkt -> send(Slip.encode(pkt, leadingEnd = config.leadingEnd)) }
        if (config.sendDcc) { state = Vp2LinkState.DCC; dccTries = 0; startDcc(nowMs) } else up(nowMs)
    }

    fun detach(reason: String, nowMs: Long) {
        link?.let { try { it.close() } catch (_: IOException) {} }
        link = null
        ip?.dropAll(reason)
        ip = null
        for (c in conns) c.current?.let { fail(it, "link down", nowMs) }
        conns.clear()
        while (queue.isNotEmpty()) fail(queue.removeFirst(), "link down", nowMs)
        if (state != Vp2LinkState.DCC_FAILED) state = Vp2LinkState.DOWN
        hostExchange = null
        nextHostPoll = -1
    }

    /** Start a GET as a plugin would build it (http or https URL). It is sent through the proxy in absolute form. */
    fun get(url: String, nowMs: Long, extraHeaders: List<Pair<String, String>> = emptyList(), timeoutMs: Long = config.requestTimeoutMs): UnitExchange {
        var u = url
        val h = ArrayList<Pair<String, String>>()
        if (u.startsWith("https://")) { u = "http://" + u.removePrefix("https://"); h += "x-pcf-ssl" to "true" }   // CONFIRMED rewrite
        val host = u.removePrefix("http://").substringBefore('/').substringBefore('?')
        val head = StringBuilder("GET ").append(u).append(" HTTP/1.1\r\n")
        for ((k, v) in listOf("User-Agent" to config.userAgent, "Content-Type" to "application/xml", "Host" to host) + h + extraHeaders + ("Connection" to "Keep-Alive"))
            head.append(k).append(": ").append(v).append("\r\n")
        head.append("\r\n")
        val ex = UnitExchange(nextId++, url, nowMs, head.toString().toByteArray(Charsets.ISO_8859_1), timeoutMs)
        stats.requests++
        if (state != Vp2LinkState.UP) { fail(ex, "link down", nowMs); return ex }
        queue.addLast(ex)
        dispatch(nowMs)
        return ex
    }

    /** Raw bytes on an existing or new connection, for malformed-request tests. */
    fun sendRaw(raw: ByteArray, nowMs: Long): UnitExchange {
        val ex = UnitExchange(nextId++, "raw", nowMs, raw, config.requestTimeoutMs)
        stats.requests++
        if (state != Vp2LinkState.UP) { fail(ex, "link down", nowMs); return ex }
        queue.addLast(ex)
        dispatch(nowMs)
        return ex
    }

    /** Raw SLIP-level bytes straight onto the link (garbage, partial frames). */
    fun injectLinkBytes(b: ByteArray) = send(b)

    /** Raw IP datagram, SLIP-framed (e.g. ICMP echo, wrong destination). */
    fun injectPacket(pkt: ByteArray) = send(Slip.encode(pkt))

    val ipStats get() = ip?.stats
    val slipStats get() = slip.stats
    val openConnections get() = conns.size

    fun step(nowMs: Long) {
        val l = link ?: return
        while (true) {
            val n = try { l.read(buf, 0) } catch (e: IOException) { -1 }
            if (n < 0) { lastError = "link closed"; detach("link closed", nowMs); return }
            if (n == 0) break
            stats.bytesIn += n
            onBytes(buf, n, nowMs)
            if (link == null) return
        }
        if (state == Vp2LinkState.DCC && nowMs - dccStarted > config.dccTimeoutMs) {
            if (dccTries >= config.dccRetries) { state = Vp2LinkState.DCC_FAILED; lastError = "no DCC response"; detach("dcc failed", nowMs); return }
            startDcc(nowMs)
        }
        val stack = ip ?: return
        stack.tick(nowMs)
        progress(nowMs)
        hostPoll(nowMs)
    }

    private fun onBytes(b: ByteArray, n: Int, nowMs: Long) {
        var off = 0
        if (state == Vp2LinkState.DCC) {
            for (i in 0 until n) {
                dccRx.append((b[i].toInt() and 0xFF).toChar())
                if (dccRx.endsWith(config.dccResponse)) { off = i + 1; up(nowMs); break }
                if (i == n - 1) return
            }
            if (dccRx.length > 256) dccRx.delete(0, dccRx.length - 64)
        }
        if (state != Vp2LinkState.UP) return
        slip.feed(b, off, n - off) { ip?.onPacket(it, nowMs) }
        progress(nowMs)
    }

    private fun startDcc(nowMs: Long) {
        dccTries++
        stats.dccAttempts++
        dccStarted = nowMs
        dccRx.setLength(0)
        send(config.dccRequest.toByteArray(Charsets.US_ASCII))
    }

    private fun up(nowMs: Long) {
        state = Vp2LinkState.UP
        if (config.hostPoll) nextHostPoll = nowMs
    }

    private fun send(b: ByteArray) {
        val l = link ?: return
        stats.bytesOut += b.size
        try { l.write(b) } catch (e: IOException) { lastError = "write: ${e.message}" }
    }

    private fun dispatch(nowMs: Long) {
        val stack = ip ?: return
        while (queue.isNotEmpty()) {
            val idle = conns.firstOrNull { it.current == null && it.reusable && !it.tcp.isClosed && !it.tcp.peerClosed }
            val c = idle ?: if (conns.size < config.maxConnections) UnitConn(stack.connect(config.proxyAddr, config.proxyPort, nowMs)).also { conns += it } else return
            val ex = queue.removeFirst()
            c.current = ex
            c.rx.reset()
            c.tcp.write(ex.raw)
        }
    }

    private fun progress(nowMs: Long) {
        val it = conns.iterator()
        while (it.hasNext()) {
            val c = it.next()
            val data = c.tcp.read()
            if (data.isNotEmpty()) c.rx.write(data)
            val ex = c.current
            if (ex != null) {
                if (!ex.done) tryComplete(c, ex, nowMs)
                if (!ex.done && c.tcp.isClosed) fail(ex, "tcp ${c.tcp.error ?: "closed"}", nowMs)
                if (!ex.done && nowMs - ex.startedMs > ex.timeoutMs) {
                    stats.timeouts++
                    fail(ex, "timeout", nowMs)
                    c.tcp.abort("request timeout")
                }
                if (ex.done) c.current = null
            }
            if (c.current == null && (c.tcp.isClosed || c.tcp.peerClosed || !c.reusable)) {
                if (!c.tcp.isClosed) c.tcp.close()
                it.remove()
            }
        }
        // Requests queued for queued connection slots, or whose connection closed under them before sending.
        for (ex in queue.toList()) if (nowMs - ex.startedMs > ex.timeoutMs) { queue.remove(ex); stats.timeouts++; fail(ex, "timeout", nowMs) }
        dispatch(nowMs)
    }

    private fun tryComplete(c: UnitConn, ex: UnitExchange, nowMs: Long) {
        val b = c.rx.toByteArray()
        var end = -1
        for (i in 0..b.size - 4) if (b[i] == 13.toByte() && b[i + 1] == 10.toByte() && b[i + 2] == 13.toByte() && b[i + 3] == 10.toByte()) { end = i; break }
        if (end < 0) return
        val lines = String(b, 0, end, Charsets.ISO_8859_1).split("\r\n")
        val st = lines[0].split(' ').getOrNull(1)?.toIntOrNull()
        if (st == null) { fail(ex, "bad status line", nowMs); c.reusable = false; return }
        val hd = LinkedHashMap<String, String>()
        for (ln in lines.drop(1)) { val k = ln.indexOf(':'); if (k > 0) hd[ln.substring(0, k).trim().lowercase()] = ln.substring(k + 1).trim() }
        val len = hd["content-length"]?.toIntOrNull() ?: 0
        if (b.size < end + 4 + len) return
        ex.status = st
        ex.headers = hd
        ex.body = b.copyOfRange(end + 4, end + 4 + len)
        ex.finishedMs = nowMs
        stats.responses++
        if (hd["connection"].equals("close", true)) c.reusable = false
        c.rx.reset()
        c.rx.write(b, end + 4 + len, b.size - end - 4 - len)
    }

    private fun fail(ex: UnitExchange, why: String, nowMs: Long) {
        if (ex.done) return
        ex.error = why
        ex.finishedMs = nowMs
        stats.failures++
    }

    /** The host's ConnectionManager loop (docs/49 section 5): poll, parse the XML, wait 60 s or 15 s. */
    private fun hostPoll(nowMs: Long) {
        val ex = hostExchange
        if (ex != null) {
            if (!ex.done) return
            hostExchange = null
            val good = ex.status == 200 && parseProperties(ex)
            if (good) stats.hostPollOk++ else stats.hostPollFail++
            nextHostPoll = nowMs + if (good) config.hostPollGoodMs else config.hostPollRetryMs
            return
        }
        if (!config.hostPoll || state != Vp2LinkState.UP || nextHostPoll < 0 || nowMs < nextHostPoll) return
        stats.hostPolls++
        hostExchange = get(PROPERTIES_URL, nowMs)
    }

    private fun parseProperties(ex: UnitExchange): Boolean {
        val code = ex.headers["x-pcf-code"]
        if (!code.isNullOrEmpty() && code in PcfConfig.ACL_CODES) { stats.aclErrors++; return false }
        val p = parsePropertiesXml(ex.body ?: return false)
        if (p == null) { stats.badProperties++; return false }
        stats.lastProperties = p
        return true
    }

    companion object {
        /** Built like ConnectionManager.BuildServiceHandlerUrl (keys CONFIRMED; values blank on a fresh unit, ASSUMED). */
        val PROPERTIES_URL = "http://192.168.1.1/app/properties?" +
            listOf("network_type", "access_token", "expiration_date", "current_date", "user_name", "fiat_id").joinToString("") { "$it=&" } +
            "environment=PROD&force_refresh=0"

        /** The host's reading (ParseServiceHandlerInfo): //results/status must be 0; items = key/value. Null if rejected. */
        fun parsePropertiesXml(body: ByteArray): Map<String, String>? = try {
            val f = DocumentBuilderFactory.newInstance()
            f.isExpandEntityReferences = false
            val doc = f.newDocumentBuilder().parse(body.inputStream())
            val root = doc.documentElement
            val status = root.getElementsByTagName("status").item(0)?.textContent?.trim()
            if (root.tagName != "results" || status != "0") null else {
                val items = root.getElementsByTagName("item")
                val out = LinkedHashMap<String, String>()
                for (i in 0 until items.length) {
                    val kids = items.item(i).childNodes
                    val els = (0 until kids.length).map { kids.item(it) }.filter { it.nodeType == org.w3c.dom.Node.ELEMENT_NODE }
                    if (els.isNotEmpty()) out[els.first().textContent] = els.last().textContent
                }
                out
            }
        } catch (e: Exception) { null }
    }
}
