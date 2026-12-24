// Phone side of the 12.x PCF contract (docs/49 sections 3-6, docs/54): DCC answer, request-target normalisation,
// /app/properties, refusal of upstream (internet) requests, and one link session gluing SLIP -> IP -> TCP -> HTTP.
// Every value that the package does not confirm is marked ASSUMED and is configurable.
package com.slp.pcf

import java.net.URLDecoder
import kotlin.random.Random

enum class DccMode {
    /** Never send anything before SLIP. */
    OFF,
    /** Answer each exact request string seen before the first SLIP END (doc 49 §3: harmless whether DCC runs or not). */
    ANSWER_BEFORE_FRAMING,
}

class PcfConfig(
    val phoneAddr: Int = IpAddr.PHONE,
    val httpPort: Int = 80,                        // ASSUMED: WebProxy("192.168.1.1") without a port
    val dccMode: DccMode = DccMode.ANSWER_BEFORE_FRAMING,
    val dccRequest: String = "CLIENT",             // CONFIRMED: UNIMODEM default DCCRequest
    val dccResponse: String = "CLIENTSERVER",      // CONFIRMED: UNIMODEM default DCCResponse
    /** ASSUMED neutral answers; the keys are the ones ConnectionManager.UpdateStatus reads (CONFIRMED). */
    val properties: Map<String, String> = DEFAULT_PROPERTIES,
    /** `?gps=1` answer: NO_GPS, GPS_ERROR or "lat,lon" (CONFIRMED tokens). The phone does not share location. */
    val gpsAnswer: String = "NO_GPS",
    /** x-pcf-code on a successful /app/properties reply. Absent is fine: the host checks IsNullOrEmpty first (CONFIRMED). */
    val propertiesPcfCode: String? = null,
    /** HTTP status for requests to other hosts (no upstream proxy in this project). ASSUMED. */
    val refusalStatus: Int = 502,
    /** x-pcf-code on refusals. Its meaning to the host is UNK, so none by default. */
    val refusalPcfCode: String? = null,
    val slipMaxFrame: Int = Slip.DEFAULT_MAX_FRAME,
    val badEscape: BadEscapePolicy = BadEscapePolicy.DROP_FRAME,
    val ip: IpConfig = IpConfig(),
    /** M4 throughput: `GET /bench?n=N` answers N pattern bytes (1..benchMaxBytes); 0 = no such route (404). */
    val benchMaxBytes: Int = 0,
) {
    init {
        // These x-pcf-code values make the 12.x host raise a "pcfACL error" (CheckServiceHandler, CONFIRMED); 909 does so with HTTP 403.
        for (c in listOfNotNull(propertiesPcfCode, refusalPcfCode)) require(c !in ACL_CODES) { "x-pcf-code $c triggers the host's ACL error" }
        require(dccRequest.isNotEmpty() && dccResponse.isNotEmpty())
        require(refusalStatus in 400..599 && refusalStatus != 403)
        require(benchMaxBytes in 0..4 * 1024 * 1024)
    }

    /** The same configuration with another DCC mode (S0.4.1: the debug toggle, applied per new link). */
    fun withDcc(mode: DccMode) = if (mode == dccMode) this else PcfConfig(
        phoneAddr, httpPort, mode, dccRequest, dccResponse, properties, gpsAnswer, propertiesPcfCode, refusalStatus,
        refusalPcfCode, slipMaxFrame, badEscape, ip, benchMaxBytes,
    )

    companion object {
        val ACL_CODES = setOf("302", "303", "304", "909")
        /** network_type 6 = NoInternetConnection in the 12.x NetworkTechnologyEnum (CONFIRMED value; host reaction UNK). */
        val DEFAULT_PROPERTIES = linkedMapOf(
            "network_type" to "6", "access_token" to "", "expiration_date" to "0", "current_date" to "0",
            "user_name" to "", "fiat_id" to "", "environment" to "PROD", "force_refresh" to "0",
        )
    }
}

/** A reply from a route handler (e.g. NavLink); framed into HTTP by the router. */
class PcfReply(val status: Int, val contentType: String, val body: ByteArray, val headers: List<Pair<String, String>> = emptyList())

fun interface PcfRouteHandler {
    /** [pathAndQuery] is origin-form, undecoded, e.g. `/navlink/state?v=1&sid=…`. */
    fun handle(pathAndQuery: String): PcfReply
}

/** Where an HTTP request target points, after absolute-form normalisation (RFC 9112 3.2). */
sealed class Target {
    class Local(val pathAndQuery: String, val absoluteForm: Boolean) : Target()
    class Remote(val authority: String) : Target()
    class Invalid(val reason: String) : Target()

    companion object {
        fun of(target: String, hostHeader: String?, localHost: String, localPort: Int): Target {
            val lower = target.lowercase()
            val scheme = when {
                lower.startsWith("http://") -> 7
                lower.startsWith("https://") -> 8
                target.startsWith("/") -> return if (hostHeader == null || isLocal(hostHeader, localHost, localPort)) Local(target, false) else Remote(hostHeader)
                else -> return Invalid("unsupported target form")
            }
            val rest = target.substring(scheme)
            val cut = rest.indexOfFirst { it == '/' || it == '?' }
            val authority = if (cut < 0) rest else rest.substring(0, cut)
            if (authority.isEmpty() || '@' in authority) return Invalid("bad authority")
            if ('#' in rest) return Invalid("fragment in target")
            var pq = if (cut < 0) "/" else rest.substring(cut)
            if (pq.startsWith("?")) pq = "/$pq"
            return if (isLocal(authority, localHost, localPort)) Local(pq, true) else Remote(authority)
        }

        private fun isLocal(authority: String, host: String, port: Int): Boolean {
            val c = authority.lastIndexOf(':')
            val h = if (c < 0) authority else authority.substring(0, c)
            val p = if (c < 0) port else authority.substring(c + 1).toIntOrNull() ?: return false
            return h.equals(host, ignoreCase = true) && p == port
        }
    }
}

class RouterStats {
    var requests = 0L; var absoluteForm = 0L; var properties = 0L; var gps = 0L; var navlink = 0L; var bench = 0L
    var refused = 0L; var notFound = 0L; var badTarget = 0L; var badMethod = 0L; var sslFlag = 0L
    var lastRefused = ""

    override fun toString() = "req=$requests abs=$absoluteForm props=$properties gps=$gps nav=$navlink bench=$bench refused=$refused 404=$notFound bad=$badTarget"
}

/** HTTP routing for the phone end (docs/54 section 4). */
class PcfRouter(private val config: PcfConfig, @Volatile var navlink: PcfRouteHandler? = null) {
    val stats = RouterStats()
    private val localHost = IpAddr.format(config.phoneAddr)
    /** Called after every routed request with its response (M4 guarded mode logs each exchange). */
    @Volatile var onExchange: ((HttpRequest, HttpResponse) -> Unit)? = null

    @Synchronized
    fun handle(req: HttpRequest): HttpResponse {
        val r = route(req)
        onExchange?.invoke(req, r)
        return r
    }

    private fun route(req: HttpRequest): HttpResponse {
        stats.requests++
        if (req.header("x-pcf-ssl").equals("true", ignoreCase = true)) stats.sslFlag++
        return when (val t = Target.of(req.target, req.header("Host"), localHost, config.httpPort)) {
            is Target.Invalid -> { stats.badTarget++; text(400, t.reason) }
            is Target.Remote -> {
                // Upstream proxying (and the TLS that x-pcf-ssl asks for) is out of scope: refuse without inventing a PCF code.
                stats.refused++
                stats.lastRefused = t.authority
                HttpResponse(config.refusalStatus, listOfNotNull(config.refusalPcfCode?.let { "x-pcf-code" to it }))
            }
            is Target.Local -> {
                if (t.absoluteForm) stats.absoluteForm++
                local(req, t.pathAndQuery)
            }
        }
    }

    private fun local(req: HttpRequest, pq: String): HttpResponse {
        if (req.method != "GET") { stats.badMethod++; return HttpResponse(405, listOf("Allow" to "GET")) }
        val path = pq.substringBefore('?')
        return when {
            path == "/app/properties" -> appProperties(pq.substringAfter('?', ""))
            path.startsWith("/navlink/") -> {
                val h = navlink ?: return text(503, "navlink not running")
                stats.navlink++
                val r = h.handle(pq)
                HttpResponse(r.status, listOf("Content-Type" to r.contentType, "Cache-Control" to "no-store") + r.headers, r.body)
            }
            path == "/bench" && config.benchMaxBytes > 0 -> bench(pq.substringAfter('?', ""))
            else -> { stats.notFound++; HttpResponse(404) }
        }
    }

    /** The 12.x host's poll (ConnectionManager.BuildServiceHandlerUrl / ParseServiceHandlerInfo, docs/49 section 5). */
    private fun appProperties(query: String): HttpResponse {
        stats.properties++
        val q = parseQuery(query)
        val items = if (q["gps"] == "1") {
            stats.gps++
            listOf("gps" to config.gpsAnswer)
        } else q.map { (k, v) -> k to (config.properties[k] ?: v) }
        val xml = StringBuilder("<results><status>0</status><message></message><data><items>")
        for ((k, v) in items) xml.append("<item><key>").append(xmlEscape(k)).append("</key><value>").append(xmlEscape(v)).append("</value></item>")
        xml.append("</items></data></results>")
        val headers = mutableListOf("Content-Type" to "application/xml")
        config.propertiesPcfCode?.let { headers += "x-pcf-code" to it }
        return HttpResponse(200, headers, xml.toString().toByteArray(Charsets.UTF_8))
    }

    /** `n` bytes of 'a'..'z' repeating (byte i = 'a' + i % 26), so the client can check every byte. */
    private fun bench(query: String): HttpResponse {
        val n = parseQuery(query)["n"]?.toIntOrNull() ?: return text(400, "n missing")
        if (n !in 1..config.benchMaxBytes) return text(400, "n out of range 1..${config.benchMaxBytes}")
        stats.bench++
        return HttpResponse(200, listOf("Content-Type" to "application/octet-stream", "Cache-Control" to "no-store"), benchBody(n))
    }

    private fun text(status: Int, msg: String) = HttpResponse(status, listOf("Content-Type" to "text/plain"), msg.toByteArray())

    companion object {
        fun benchBody(n: Int) = ByteArray(n) { ('a'.code + it % 26).toByte() }

        /** Keeps blank values and request order (the host sends `key=&key2=…`); the last repeat wins. */
        fun parseQuery(q: String): LinkedHashMap<String, String> {
            val out = LinkedHashMap<String, String>()
            for (part in q.split('&')) {
                if (part.isEmpty()) continue
                val eq = part.indexOf('=')
                val k = decode(if (eq < 0) part else part.substring(0, eq))
                if (k.isEmpty()) continue
                out[k] = if (eq < 0) "" else decode(part.substring(eq + 1))
            }
            return out
        }

        private fun decode(s: String) = try { URLDecoder.decode(s, "UTF-8") } catch (e: IllegalArgumentException) { s }

        fun xmlEscape(s: String): String {
            val b = StringBuilder(s.length)
            for (c in s) when (c) {
                '&' -> b.append("&amp;"); '<' -> b.append("&lt;"); '>' -> b.append("&gt;")
                '"' -> b.append("&quot;"); '\'' -> b.append("&apos;")
                else -> if (c.code < 0x20 && c != '\t' && c != '\n' && c != '\r') b.append('?') else b.append(c)
            }
            return b.toString()
        }
    }
}

class LinkStats {
    var dccAnswered = 0L
    var bytesIn = 0L
    var bytesOut = 0L
    var framesOut = 0L
    var httpConnections = 0L
    var httpErrors = 0L
}

/**
 * One RFCOMM connection from the unit, from the first byte to the drop. Holds every per-link state (DCC, SLIP,
 * IP/TCP, HTTP connections); NavLink state lives outside (in the router's handler) and survives redials.
 * Single-threaded: call [onBytes] and [tick] from one thread. [output] receives raw link bytes.
 */
class PcfLinkSession(
    val config: PcfConfig,
    val router: PcfRouter,
    random: Random = Random.Default,
    /** Every decoded inbound datagram, before the IP stack sees it (logging only). */
    private val onPacketIn: ((ByteArray) -> Unit)? = null,
    /** Every outbound datagram that passed the stack's output guard, before SLIP (logging only). */
    private val onPacketOut: ((ByteArray) -> Unit)? = null,
    private val output: (ByteArray) -> Unit,
) {
    val stats = LinkStats()
    val slip = SlipDecoder(config.slipMaxFrame, config.badEscape)
    val ip = IpStack(config.phoneAddr, config.ip, random) { pkt ->
        onPacketOut?.invoke(pkt)
        val f = Slip.encode(pkt)
        stats.framesOut++
        stats.bytesOut += f.size
        output(f)
    }
    private val http = ArrayList<HttpServerConnection>()
    private val dccReq = config.dccRequest.toByteArray(Charsets.US_ASCII)
    private val dccTail = ByteArray(dccReq.size)
    private var dccFill = 0
    var framingSeen = false
        private set

    init {
        ip.listen(config.httpPort) { c ->
            stats.httpConnections++
            http.add(HttpServerConnection(c, router::handle))
        }
    }

    val openHttpConnections get() = http.size

    fun onBytes(data: ByteArray, off: Int, len: Int, nowMs: Long) {
        stats.bytesIn += len
        var i = off
        val end = off + len
        // Before the first SLIP END: watch for the DCC request text (doc 49 §3, configurable).
        while (!framingSeen && i < end) {
            val b = data[i++]
            slip.feed(data, i - 1, 1) { onPacketIn?.invoke(it); ip.onPacket(it, nowMs) }
            if (b.toInt() and 0xFF == Slip.END) { framingSeen = true; break }
            if (config.dccMode == DccMode.ANSWER_BEFORE_FRAMING && dccMatch(b)) {
                slip.discardPartial()
                stats.dccAnswered++
                val r = config.dccResponse.toByteArray(Charsets.US_ASCII)
                stats.bytesOut += r.size
                output(r)
            }
        }
        if (i < end) slip.feed(data, i, end - i) { onPacketIn?.invoke(it); ip.onPacket(it, nowMs) }
        serve()
    }

    fun tick(nowMs: Long) {
        ip.tick(nowMs)
        serve()
    }

    /** The link dropped: forget all connections (nothing can be sent any more). */
    fun close(reason: String) {
        ip.dropAll(reason)
        http.clear()
    }

    private fun serve() {
        val it = http.iterator()
        while (it.hasNext()) {
            val h = it.next()
            val before = h.errors
            h.step()
            stats.httpErrors += h.errors - before
            if (h.finished) it.remove()
        }
    }

    private fun dccMatch(b: Byte): Boolean {
        if (dccFill < dccTail.size) dccTail[dccFill++] = b else { dccTail.copyInto(dccTail, 0, 1); dccTail[dccTail.size - 1] = b }
        if (dccFill == dccTail.size && dccTail.contentEquals(dccReq)) { dccFill = 0; return true }
        return false
    }
}
