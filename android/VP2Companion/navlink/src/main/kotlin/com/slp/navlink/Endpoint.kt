// Phone-side NavLink v1 endpoint (docs/20 sections 3-6; behaviour mirrors navlink/sim/navlink_sim/phone.py).
// Transport-agnostic: handle(pathAndQuery, nowMs) -> HttpReply. nowMs is the phone's own monotonic clock;
// nothing assumes it matches the unit's.
package com.slp.navlink

import java.net.URLDecoder
import kotlin.random.Random

data class HttpReply(val status: Int, val body: ByteArray) {
    val contentType get() = "application/json; charset=utf-8"
}

class EndpointCounters {
    var requests = 0; var hellos = 0; var states = 0; var notFound = 0
    var sessionErrors = 0; var versionErrors = 0; var badRequests = 0; var busy = 0; var internal = 0
    var samples = 0; var bytesOut = 0L; var selfCheckFailures = 0; var sessionsStarted = 0
}

data class EndpointSnapshot(
    val sid: String,
    val seq: Int,
    val sampleAgeMs: Long,
    val sample: NavSample?,
    val lastRequestMs: Long,
    val lastPath: String,
    val lastBodyBytes: Int,
    val counters: EndpointCounters,
    val busy: Boolean,
)

class NavLinkEndpoint(
    private val provider: NavigationProvider,
    private val random: Random = Random.Default,
    val versions: IntRange = 1..1,
    val pollMs: Int = 1000,
    val samplePeriodMs: Long = 1000,
    val serverName: String = "VP2Companion/0.1",
    nowMs: Long = 0,
) {
    val counters = EndpointCounters()

    /** Display theme preference sent as `dn` (0 auto, 1 day, 2 night). */
    @Volatile var dayNight = DayNight.AUTO

    /** When >= 0, state polls are answered 503 BUSY with this retry (diagnostics/fault injection). */
    @Volatile var busyRetryMs = -1

    private var sid = ""
    private var seq = 0
    private var sample: NavSample? = null
    private var sampleAt = 0L
    private var lastNow = Long.MIN_VALUE
    private var lastRequestAt = -1L
    private var lastPath = ""
    private var lastBodyBytes = 0

    init {
        restart(nowMs)
    }

    /** Service (re)start: new random session id, sequence restarts at 1 (docs/20 section 6.1). */
    @Synchronized
    fun restart(nowMs: Long) {
        val old = sid
        do {
            sid = "%08x".format(random.nextInt())
        } while (sid == old)
        seq = 0
        sample = null
        lastNow = Long.MIN_VALUE
        counters.sessionsStarted++
        update(nowMs)
    }

    /** Take a new sample when one is due; a frozen source (null) keeps the old one, whose age grows. */
    @Synchronized
    fun update(nowMs: Long) {
        if (lastNow != Long.MIN_VALUE && nowMs < lastNow) return
        lastNow = nowMs
        if (sample != null && nowMs - sampleAt < samplePeriodMs) return
        val s = provider.sample(nowMs)
        if (s == null && sample != null) return
        if (seq >= Limits.MAX_SEQ) { restart(nowMs); return }   // never wrap: new session instead
        sample = (s ?: NavSample.NO_ROUTE).normalised()
        sampleAt = nowMs
        seq++
        counters.samples++
    }

    @Synchronized
    fun snapshot(nowMs: Long) = EndpointSnapshot(
        sid, seq, if (sample == null) -1 else nowMs - sampleAt, sample, lastRequestAt, lastPath, lastBodyBytes, counters, busyRetryMs >= 0,
    )

    val sessionId: String @Synchronized get() = sid

    @Synchronized
    fun handle(pathAndQuery: String, nowMs: Long): HttpReply {
        update(nowMs)
        counters.requests++
        lastRequestAt = nowMs
        lastPath = pathAndQuery
        val qi = pathAndQuery.indexOf('?')
        val path = if (qi < 0) pathAndQuery else pathAndQuery.substring(0, qi)
        val q = parseQuery(if (qi < 0) "" else pathAndQuery.substring(qi + 1))
        val reply = when (path) {
            "/navlink/hello" -> hello(q)
            "/navlink/state" -> state(q, nowMs)
            else -> { counters.notFound++; HttpReply(404, ByteArray(0)) }
        }
        lastBodyBytes = reply.body.size
        counters.bytesOut += reply.body.size
        return reply
    }

    private fun hello(q: Map<String, String>): HttpReply {
        counters.hellos++
        val cmin = q["min"] ?: "1"
        val cmax = q["max"] ?: cmin
        val lo = versions.first
        val hi = versions.last
        val a = cmin.toIntStrictOrNull()
        val b = cmax.toIntStrictOrNull()
        if (a == null || b == null) return error(400, ErrorCodes.BAD_REQUEST, msg = "bad min/max")
        val v = minOf(b, hi)
        if (v < maxOf(a, lo)) return error(426, ErrorCodes.VERSION, msg = "no common protocol version", min = lo, max = hi)
        return checked(200, Messages.hello(v, sid, pollMs, serverName))
    }

    private fun state(q: Map<String, String>, nowMs: Long): HttpReply {
        if (q["sid"] != sid) return error(410, ErrorCodes.SESSION, msg = "unknown sid")
        val v = q["v"]?.toIntStrictOrNull() ?: 0
        if (v !in versions) return error(426, ErrorCodes.VERSION, min = versions.first, max = versions.last)
        if (busyRetryMs >= 0) return error(503, ErrorCodes.BUSY, retry = busyRetryMs.coerceAtMost(Limits.MAX_RETRY_MS.toInt()))
        counters.states++
        val age = (nowMs - sampleAt).coerceIn(0, Limits.MAX_AGE_MS).toInt()
        return checked(200, Messages.state(v, sid, seq, age, sample!!, dayNight))
    }

    private fun error(status: Int, code: String, msg: String? = null, min: Int? = null, max: Int? = null, retry: Int? = null): HttpReply {
        when (code) {
            ErrorCodes.SESSION -> counters.sessionErrors++
            ErrorCodes.VERSION -> counters.versionErrors++
            ErrorCodes.BAD_REQUEST -> counters.badRequests++
            ErrorCodes.BUSY -> counters.busy++
            else -> counters.internal++
        }
        return checked(status, Messages.err(code, msg, min, max, retry))
    }

    /** The endpoint never emits an invalid body: a self-check failure becomes 500 INTERNAL (and is counted). */
    private fun checked(status: Int, body: ByteArray): HttpReply {
        val p = Protocol.parse(body)
        if (p.ok) return HttpReply(status, body)
        counters.selfCheckFailures++
        counters.internal++
        return HttpReply(500, Messages.err(ErrorCodes.INTERNAL, "self-check failed"))
    }

    companion object {
        /** Query parsing like Python's parse_qs: '+' and %-escapes decoded, the last value of a repeated key wins. */
        fun parseQuery(q: String): Map<String, String> {
            val out = HashMap<String, String>()
            if (q.isEmpty()) return out
            for (part in q.split('&', ';')) {
                if (part.isEmpty()) continue
                val eq = part.indexOf('=')
                if (eq <= 0) continue   // parse_qs drops blank values and bare keys
                val v = part.substring(eq + 1)
                if (v.isEmpty()) continue
                try {
                    out[URLDecoder.decode(part.substring(0, eq), "UTF-8")] = URLDecoder.decode(v, "UTF-8")
                } catch (e: IllegalArgumentException) {
                    // malformed escape: ignored, like an unknown parameter
                }
            }
            return out
        }

        /** Python int(): optional sign, decimal digits, surrounding whitespace allowed; huge values clamp. */
        private fun String.toIntStrictOrNull(): Int? {
            val t = trim()
            if (t.isEmpty()) return null
            val digits = if (t[0] == '+' || t[0] == '-') t.substring(1) else t
            if (digits.isEmpty() || !digits.all { it in '0'..'9' }) return null
            return t.toBigInteger().max(Int.MIN_VALUE.toBigInteger()).min(Int.MAX_VALUE.toBigInteger()).toInt()
        }
    }
}
