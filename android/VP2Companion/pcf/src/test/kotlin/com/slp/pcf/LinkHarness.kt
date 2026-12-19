package com.slp.pcf

import kotlin.random.Random

/**
 * Deterministic virtual-clock link: a [VirtualVp2] and a [PcfLinkSession] over a [PipeLink] pair, stepped together
 * every [stepMs]. Faults are set on [unitEnd] (what the unit sends) and [phoneEnd] (what the phone sends).
 */
class LinkHarness(
    val phoneConfig: PcfConfig = PcfConfig(),
    val unitConfig: Vp2Config = Vp2Config(),
    val navlink: PcfRouteHandler? = PcfRouteHandler { pq -> PcfReply(200, "application/json", "{\"echo\":\"$pq\"}".toByteArray()) },
    seed: Int = 1,
) {
    var now = 0L
    val router = PcfRouter(phoneConfig, navlink)
    private val rnd = Random(seed)
    lateinit var unitEnd: PipeLink; private set
    lateinit var phoneEnd: PipeLink; private set
    lateinit var session: PcfLinkSession; private set
    val sessions = ArrayList<PcfLinkSession>()
    val unit = VirtualVp2(unitConfig, Random(seed + 100))
    private val buf = ByteArray(4096)
    /** Extra splitting of what the phone reads: chunks of at most this size (partial SLIP frames). */
    var phoneReadChunk = 4096

    init { connect() }

    /** RFCOMM connect stand-in: a new pipe, a fresh phone session, the unit dials. */
    fun connect() {
        val (u, p) = PipeLink.pair { now }
        unitEnd = u; phoneEnd = p
        session = PcfLinkSession(phoneConfig, router, rnd) { try { phoneEnd.write(it) } catch (e: java.io.IOException) { /* link already dropped */ } }
        sessions += session
        unit.attach(unitEnd, now)
    }

    /** RFCOMM drop: both ends lose the link. */
    fun cut() {
        unitEnd.close()
        session.close("cut")
    }

    fun step(ms: Long = 10) {
        now += ms
        while (true) {
            val n = phoneEnd.read(buf, 0)
            if (n <= 0) break
            var i = 0
            while (i < n) { val k = minOf(phoneReadChunk, n - i); session.onBytes(buf, i, k, now); i += k }
        }
        session.tick(now)
        unit.step(now)
    }

    fun runUntil(limitMs: Long = 60_000, cond: () -> Boolean): Boolean {
        val end = now + limitMs
        while (now < end) { step(); if (cond()) return true }
        return false
    }

    fun run(ms: Long) { val end = now + ms; while (now < end) step() }

    fun upOrFail(): LinkHarness { check(runUntil(10_000) { unit.state != Vp2LinkState.DCC }) { "DCC stuck" }; return this }

    fun fetch(url: String, limitMs: Long = 30_000, timeoutMs: Long = unitConfig.requestTimeoutMs): UnitExchange {
        val ex = unit.get(url, now, timeoutMs = timeoutMs)
        runUntil(limitMs) { ex.done }
        return ex
    }

    fun raw(bytes: ByteArray, limitMs: Long = 30_000): UnitExchange {
        val ex = unit.sendRaw(bytes, now)
        runUntil(limitMs) { ex.done }
        return ex
    }
}
