// Reference unit-side NavLink client (line-by-line port of navlink/core/NavLinkClient.cs, docs/20 sections 5-7).
// The companion uses it as the "virtual VP2" in simulation and loopback modes, so the complete protocol
// runs end to end before any car exists. Deterministic: the caller passes a monotonic ms clock.
package com.slp.navlink

enum class LinkState { Stopped, Connecting, Connected, Lost, Incompatible, NoService }

enum class Freshness { None, Fresh, Aging, Expired }

data class ClientConfig(
    val requestTimeoutMs: Int = 2500,
    val linkLostMs: Int = 5000,
    val staleMs: Int = 3000,
    val expiredMs: Int = 10000,
    val minPollMs: Int = 500,
    val maxConsecutiveInvalid: Int = 3,
    val maxConsecutiveOutOfOrder: Int = 5,
    val incompatibleRetryMs: Int = 30000,
    val backoffMs: IntArray = intArrayOf(1000, 2000, 3000),
    val clientMinVersion: Int = 1,
    val clientMaxVersion: Int = 1,
)

data class Request(val id: Int, val isHello: Boolean, val pathAndQuery: String)

class ClientCounters {
    var requests = 0; var accepted = 0; var duplicates = 0; var outOfOrder = 0; var payloadConflicts = 0
    var invalid = 0; var transportErrors = 0; var timeouts = 0; var sessionsStarted = 0; var sessionErrors = 0
    var versionErrors = 0; var busy = 0; var lateResponses = 0
}

data class ClientSnapshot(
    val link: LinkState,
    val state: StateMessage? = null,
    val freshness: Freshness = Freshness.None,
    val dataAgeMs: Long = -1,
    val sid: String? = null,
    val phoneMinVersion: Int = -1,
    val phoneMaxVersion: Int = -1,
    val lastError: String = "",
    val lastRttMs: Long = -1,
)

class NavLinkClient(private val cfg: ClientConfig = ClientConfig()) {
    private enum class Phase { Stopped, Running, Incompatible }

    private var phase = Phase.Stopped
    private var noService = false

    private var nextId = 1
    private var outstanding: Request? = null
    private var sentAt = 0L
    private var nextActionAt = 0L
    private var backoffIndex = 0

    private var sid: String? = null
    private var version = 0
    private var pollMs = 0
    private var lastSeq = 0
    private var consecutiveInvalid = 0
    private var consecutiveOutOfOrder = 0

    private var everGood = false
    private var lastGoodAt = 0L
    private var current: StateMessage? = null
    private var currentSourceLb = 0L
    private var phoneMin = -1
    private var phoneMax = -1
    private var lastError = ""
    private var lastRtt = -1L

    val counters = ClientCounters()
    val sessionId get() = sid
    val pollIntervalMs get() = pollMs

    fun start(now: Long) {
        phase = Phase.Running
        nextActionAt = now
    }

    fun stop() {
        phase = Phase.Stopped
        outstanding = null
    }

    /** Advance time. Returns the request to send now, or null. */
    fun tick(now: Long): Request? {
        if (phase == Phase.Stopped) return null
        if (outstanding != null) {
            if (now - sentAt < cfg.requestTimeoutMs) return null
            outstanding = null
            counters.timeouts++
            failure(now, "timeout")
        }
        if (now < nextActionAt) return null
        val r = if (sid == null || phase == Phase.Incompatible) {
            Request(nextId++, true, "/navlink/hello?min=${cfg.clientMinVersion}&max=${cfg.clientMaxVersion}")
        } else {
            Request(nextId++, false, "/navlink/state?v=$version&sid=$sid")
        }
        outstanding = r
        sentAt = now
        counters.requests++
        return r
    }

    /** Report an HTTP response (any status) for a request from [tick]. */
    fun onResponse(requestId: Int, now: Long, httpStatus: Int, body: ByteArray?) {
        val req = outstanding
        if (req == null || req.id != requestId) { counters.lateResponses++; return }
        val reqSentAt = sentAt
        val rtt = now - sentAt
        lastRtt = rtt
        outstanding = null

        val p = if (body != null && body.isNotEmpty()) Protocol.parse(body) else null

        if (httpStatus == 200) {
            if (p == null || !p.ok) { invalid(now, if (p == null) "empty 200 body" else "${p.error}: ${p.detail}"); return }
            when {
                p.type == MessageType.Error -> handleError(now, p.err!!.code, p.err)
                req.isHello && p.type == MessageType.Hello -> handleHello(now, p.hello!!)
                !req.isHello && p.type == MessageType.State -> handleState(now, reqSentAt, rtt, p.state!!)
                else -> invalid(now, "unexpected message type ${p.type}")
            }
            return
        }

        var em: ErrorMessage? = null
        val code = when {
            p != null && p.ok && p.type == MessageType.Error -> { em = p.err; em!!.code }
            httpStatus == 410 -> ErrorCodes.SESSION
            httpStatus == 426 -> ErrorCodes.VERSION
            httpStatus == 400 -> ErrorCodes.BAD_REQUEST
            httpStatus == 503 -> ErrorCodes.BUSY
            httpStatus == 404 -> { noServiceFound(now); return }
            else -> ErrorCodes.INTERNAL
        }
        handleError(now, code, em)
    }

    /** Report a transport failure (connection refused, reset, PCF down...). */
    fun onTransportError(requestId: Int, now: Long, reason: String) {
        val req = outstanding
        if (req == null || req.id != requestId) { counters.lateResponses++; return }
        outstanding = null
        counters.transportErrors++
        failure(now, "transport: $reason")
    }

    /** Host notification that the phone link went down (e.g. PcfChanged on the unit). */
    fun onLinkDown(now: Long) {
        if (outstanding != null) { outstanding = null; counters.transportErrors++ }
        failure(now, "link down")
    }

    fun snapshot(now: Long): ClientSnapshot {
        val link = when {
            phase == Phase.Stopped -> LinkState.Stopped
            phase == Phase.Incompatible -> if (noService) LinkState.NoService else LinkState.Incompatible
            everGood && now - lastGoodAt <= cfg.linkLostMs -> LinkState.Connected
            everGood -> LinkState.Lost
            else -> LinkState.Connecting
        }
        val cur = current ?: return ClientSnapshot(link, null, Freshness.None, -1, sid, phoneMin, phoneMax, lastError, lastRtt)
        val age = maxOf(0L, now - currentSourceLb)
        val fr = when {
            age > cfg.expiredMs -> Freshness.Expired
            age > cfg.staleMs -> Freshness.Aging
            else -> Freshness.Fresh
        }
        return ClientSnapshot(link, cur, fr, age, sid, phoneMin, phoneMax, lastError, lastRtt)
    }

    private fun good(now: Long) {
        everGood = true
        lastGoodAt = now
        backoffIndex = 0
    }

    private fun handleHello(now: Long, h: HelloMessage) {
        if (h.version < cfg.clientMinVersion || h.version > cfg.clientMaxVersion) {
            phoneMin = h.version; phoneMax = h.version
            incompatible(now, "phone chose unsupported version ${h.version}")
            return
        }
        good(now)
        sid = h.sid
        version = h.version
        pollMs = maxOf(h.pollMs, cfg.minPollMs)
        lastSeq = 0
        consecutiveInvalid = 0
        consecutiveOutOfOrder = 0
        noService = false
        phase = Phase.Running
        counters.sessionsStarted++
        nextActionAt = now // first state immediately
    }

    private fun handleState(now: Long, reqSentAt: Long, rtt: Long, m: StateMessage) {
        if (m.sid != sid || m.version != version) { invalid(now, "state for another session/version"); return }
        good(now)
        consecutiveInvalid = 0
        val lb = now - rtt - m.ageMs
        if (lastSeq == 0 || m.seq > lastSeq) {
            current = m
            currentSourceLb = lb
            lastSeq = m.seq
            consecutiveOutOfOrder = 0
            counters.accepted++
        } else if (m.seq == lastSeq) {
            consecutiveOutOfOrder = 0
            // A repeated seq never tightens the freshness bound (docs/20 section 6.3).
            counters.duplicates++
            if (!m.samePayload(current)) counters.payloadConflicts++
        } else {
            counters.outOfOrder++
            consecutiveOutOfOrder++
            if (consecutiveOutOfOrder >= cfg.maxConsecutiveOutOfOrder) {
                lastError = "sequence went backwards repeatedly; re-handshake"
                sid = null
                consecutiveOutOfOrder = 0
                nextActionAt = now
                return
            }
        }
        val next = reqSentAt + pollMs
        nextActionAt = if (next > now) next else now
    }

    private fun handleError(now: Long, code: String, em: ErrorMessage?) {
        lastError = "error $code" + if (em != null && em.text.isNotEmpty()) ": ${em.text}" else ""
        when (code) {
            ErrorCodes.SESSION -> {
                counters.sessionErrors++
                good(now)            // the phone answered: link is alive
                sid = null
                nextActionAt = now   // re-handshake at once
            }
            ErrorCodes.VERSION -> {
                counters.versionErrors++
                if (em != null) { phoneMin = em.minVersion; phoneMax = em.maxVersion }
                incompatible(now, lastError)
            }
            ErrorCodes.BUSY -> {
                counters.busy++
                good(now)
                val wait = if (em != null && em.retryMs >= 0) em.retryMs else cfg.backoffMs[0]
                nextActionAt = now + maxOf(wait, cfg.minPollMs)
            }
            ErrorCodes.BAD_REQUEST -> {
                sid = null           // our request was not understood: start over
                failure(now, lastError)
            }
            else -> failure(now, lastError)
        }
    }

    private fun invalid(now: Long, why: String) {
        counters.invalid++
        lastError = "invalid message: $why"
        consecutiveInvalid++
        if (consecutiveInvalid >= cfg.maxConsecutiveInvalid) {
            consecutiveInvalid = 0
            sid = null
            failure(now, lastError)
            return
        }
        nextActionAt = now + if (pollMs > 0) pollMs else cfg.backoffMs[0]
    }

    private fun failure(now: Long, why: String) {
        lastError = why
        if (phase == Phase.Incompatible) { nextActionAt = now + cfg.incompatibleRetryMs; return }
        val i = if (backoffIndex < cfg.backoffMs.size) backoffIndex else cfg.backoffMs.size - 1
        nextActionAt = now + cfg.backoffMs[i]
        if (backoffIndex < cfg.backoffMs.size - 1) backoffIndex++
    }

    private fun incompatible(now: Long, why: String) {
        lastError = why
        sid = null
        noService = false
        phase = Phase.Incompatible
        nextActionAt = now + cfg.incompatibleRetryMs
    }

    private fun noServiceFound(now: Long) {
        incompatible(now, "no NavLink service on the phone (HTTP 404)")
        noService = true
    }
}
