package com.slp.navlink

import com.slp.pcf.PcfConfig
import com.slp.pcf.PcfLinkSession
import com.slp.pcf.PcfReply
import com.slp.pcf.PcfRouter
import com.slp.pcf.PipeLink
import com.slp.pcf.VirtualVp2
import com.slp.pcf.Vp2Config
import com.slp.pcf.Vp2LinkState
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.random.Random

/**
 * The unchanged NavLink endpoint behind the PCF stack, with the reference client as the unit, on a virtual clock:
 * NavLinkEndpoint -> PcfRouter -> HTTP -> TCP -> IPv4 -> SLIP -> PipeLink -> VirtualVp2 -> NavLinkClient.
 */
class PcfSim(speedup: Double = 5.0, hostPoll: Boolean = true, seed: Int = 7, val stepMs: Long = 20) {
    var now = 0L
    val provider = MockRouteProvider(speedup = speedup).also { it.start(0) }
    val endpoint = NavLinkEndpoint(provider, Random(seed))
    val router = PcfRouter(PcfConfig()) { pq -> endpoint.handle(pq, now).let { PcfReply(it.status, it.contentType, it.body) } }
    val vp2 = VirtualVp2(Vp2Config(hostPoll = hostPoll), Random(seed + 1))
    val client = NavLinkClient()
    lateinit var unitEnd: PipeLink
    lateinit var phoneEnd: PipeLink
    lateinit var session: PcfLinkSession
    private val pending = HashMap<Int, com.slp.pcf.UnitExchange>()
    private val buf = ByteArray(4096)
    val bodies = ArrayList<ByteArray>()
    var linkSessions = 0
    /** Hook to observe every 200 reply body the unit receives. */
    var maxOpenConnections = 0

    init { connect(); client.start(0) }

    fun connect() {
        val (u, p) = PipeLink.pair { now }
        unitEnd = u; phoneEnd = p
        session = PcfLinkSession(PcfConfig(), router, Random(linkSessions)) { try { phoneEnd.write(it) } catch (e: java.io.IOException) {} }
        linkSessions++
        vp2.attach(unitEnd, now)
    }

    fun cut() { unitEnd.close(); session.close("cut") }

    fun step() {
        now += stepMs
        endpoint.update(now)
        while (true) { val n = phoneEnd.read(buf, 0); if (n <= 0) break; session.onBytes(buf, 0, n, now) }
        session.tick(now)
        vp2.step(now)
        val done = pending.filterValues { it.done }
        for ((id, ex) in done) {
            pending.remove(id)
            if (ex.error != null) client.onTransportError(id, now, ex.error!!)
            else { if (ex.status == 200) bodies += ex.body!!; client.onResponse(id, now, ex.status, ex.body) }
        }
        client.tick(now)?.let { r -> pending[r.id] = vp2.get(PcfUnitChannel.BASE + r.pathAndQuery, now, timeoutMs = 2500) }
        maxOpenConnections = maxOf(maxOpenConnections, vp2.openConnections)
    }

    fun run(ms: Long, each: () -> Unit = {}) { val end = now + ms; while (now < end) { step(); each() } }
    fun snap() = client.snapshot(now)
}

class PcfNavLinkTest {
    @Test
    fun sessionOverPcfWithHostPollAndValidBodies() {
        val s = PcfSim()
        var lastSeq = 0
        var fresh = 0
        var steps = 0
        s.run(120_000) {
            val sn = s.snap()
            sn.state?.let { assertTrue("seq never goes back", it.seq >= lastSeq); lastSeq = it.seq }
            if (sn.freshness == Freshness.Fresh) fresh++
            steps++
        }
        val c = s.client.counters
        assertEquals(LinkState.Connected, s.snap().link)
        assertEquals(0, c.invalid)
        assertEquals(1, c.sessionsStarted)
        assertTrue("accepted ${c.accepted}", c.accepted >= 110)
        assertTrue(fresh > steps * 0.95)
        assertEquals(1L, s.session.stats.dccAnswered)
        assertEquals(2L, s.vp2.stats.hostPollOk)            // t = 0 and 60 s
        assertEquals(s.vp2.stats.hostPolls, s.router.stats.properties)
        assertTrue(s.bodies.all { Protocol.parse(it).ok })
        assertTrue(s.maxOpenConnections <= 2)
    }

    @Test
    fun packetLossCorruptionAndDelayAreAbsorbed() {
        val s = PcfSim()
        s.run(10_000)
        s.unitEnd.faults.dropEvery = 7
        s.phoneEnd.faults.dropEvery = 9
        s.phoneEnd.faults.corruptEvery = 11
        s.phoneEnd.faults.latencyMs = 150
        s.run(60_000)
        val c = s.client.counters
        assertEquals(0, c.invalid)
        assertTrue(c.accepted >= 50)
        assertTrue(s.session.ip.stats.retransmissions + s.vp2.ipStats!!.retransmissions > 0)
        s.unitEnd.faults.dropEvery = 0; s.phoneEnd.faults.dropEvery = 0; s.phoneEnd.faults.corruptEvery = 0; s.phoneEnd.faults.latencyMs = 0
        s.run(5000)
        assertEquals(Freshness.Fresh, s.snap().freshness)
    }

    @Test
    fun delaysBeyondTheClientBudgetGoStaleThenRecover() {
        val s = PcfSim()
        s.run(5000)
        s.phoneEnd.faults.latencyMs = 3000
        val seen = HashSet<Freshness>()
        s.run(20_000) { seen += s.snap().freshness }
        assertTrue(s.client.counters.timeouts > 0)
        assertTrue(seen.toString(), Freshness.Expired in seen || Freshness.Aging in seen)
        s.phoneEnd.faults.latencyMs = 0
        s.run(10_000)
        assertEquals(Freshness.Fresh, s.snap().freshness)
        assertEquals(0, s.client.counters.invalid)
    }

    @Test
    fun linkDropAndRedialKeepTheNavLinkSession() {
        val s = PcfSim()
        s.run(10_000)
        val sid = s.endpoint.sessionId
        s.cut()
        s.run(12_000)
        assertEquals(Vp2LinkState.DOWN, s.vp2.state)
        assertNotEquals(Freshness.Fresh, s.snap().freshness)
        s.connect()
        s.run(8000)
        assertEquals(Freshness.Fresh, s.snap().freshness)
        assertEquals(sid, s.client.sessionId)
        assertEquals(1, s.client.counters.sessionsStarted)  // no re-hello: the phone app stayed alive
        assertEquals(0, s.client.counters.invalid)
    }

    @Test
    fun companionRestartGivesNewSessionAfter410() {
        val s = PcfSim()
        s.run(10_000)
        val old = s.endpoint.sessionId
        // Process restart: the RFCOMM server closes (link drops), state is lost, the unit redials.
        s.cut()
        s.endpoint.restart(s.now)
        s.run(2000)
        s.connect()
        s.run(10_000)
        assertNotEquals(old, s.client.sessionId)
        assertEquals(s.endpoint.sessionId, s.client.sessionId)
        assertEquals(2, s.client.counters.sessionsStarted)
        assertTrue(s.client.counters.sessionErrors >= 1)
        assertEquals(Freshness.Fresh, s.snap().freshness)
    }

    @Test
    fun phoneStackLossWithLinkUpIsRecoveredByTcpReset() {
        val s = PcfSim()
        s.run(10_000)
        // The phone forgets its TCP state but the byte link stays (e.g. transport restarted on the same socket):
        // the unit's keep-alive connection gets a RST and it reconnects.
        val keepUnit = s.unitEnd
        s.session = PcfLinkSession(PcfConfig(), s.router, Random(99)) { try { s.phoneEnd.write(it) } catch (e: java.io.IOException) {} }
        s.run(10_000)
        assertTrue(keepUnit === s.unitEnd)
        assertTrue(s.session.ip.stats.rstSent >= 1)
        assertEquals(Freshness.Fresh, s.snap().freshness)
        assertEquals(0, s.client.counters.invalid)
    }

    @Test
    fun sustainedNavigationThirtyMinutes() {
        val s = PcfSim(speedup = 1.0)
        val t0 = System.nanoTime()
        s.run(30 * 60_000L)
        val cpuMs = (System.nanoTime() - t0) / 1_000_000
        val c = s.client.counters
        assertEquals(0, c.invalid)
        assertEquals(1, c.sessionsStarted)
        assertTrue("accepted ${c.accepted}", c.accepted >= 1750)
        assertEquals(30L, s.vp2.stats.hostPollOk)
        assertTrue(s.session.ip.connections.size <= 2)
        assertEquals(0L, s.session.ip.stats.retransmissions)
        val bytes = s.session.stats.bytesIn + s.session.stats.bytesOut
        val perSecond = bytes / 1800.0
        java.io.File(Repo.outDir, "pcf_sustained.txt").writeText(
            "virtual 30 min, accepted=${c.accepted}, link bytes in=${s.session.stats.bytesIn} out=${s.session.stats.bytesOut}, " +
                "avg=${"%.0f".format(perSecond)} B/s, host polls=${s.vp2.stats.hostPollOk}, JVM wall=${cpuMs} ms\n",
        )
        assertTrue("$perSecond B/s", perSecond < 1500)
    }

    @Test
    fun pythonValidatorAcceptsEveryBodyCarriedOverPcf() {
        org.junit.Assume.assumeTrue("python3 not found", Repo.which("python3"))
        val s = PcfSim(speedup = 15.0)
        s.run(60_000) {
            if (s.now == 20_000L) s.provider.force(RouteStatus.RECALCULATING)
            if (s.now == 23_000L) s.provider.force(null)
        }
        val dir = java.io.File(Repo.outDir, "pcf_bodies").apply { deleteRecursively(); mkdirs() }
        s.bodies.forEachIndexed { i, b -> java.io.File(dir, "%04d.json".format(i)).writeBytes(b) }
        val script = java.io.File(Repo.outDir, "validate_dir.py")
        if (!script.exists()) script.writeText(
            """
            import os, sys
            sys.path.insert(0, sys.argv[1])
            from navlink_sim import validate
            bad = 0
            names = sorted(os.listdir(sys.argv[2]))
            for n in names:
                try:
                    validate.parse(open(os.path.join(sys.argv[2], n), "rb").read())
                except validate.Invalid as e:
                    bad += 1
                    print("INVALID", n, e.code)
            print("checked", len(names), "invalid", bad)
            sys.exit(1 if bad else 0)
            """.trimIndent(),
        )
        val p = ProcessBuilder("python3", "-I", script.path, java.io.File(Repo.navlink, "sim").path, dir.path).redirectErrorStream(true).start()
        val out = p.inputStream.bufferedReader().readText()
        assertEquals(out, 0, p.waitFor())
        assertTrue(out, out.contains("checked ${s.bodies.size} invalid 0"))
        assertTrue(s.bodies.size > 50)
    }

    @Test
    fun engineRunsPcfModeWithThreadsAndRealClock() {
        val provider = MockRouteProvider(speedup = 5.0).also { it.start(MonoClock.SYSTEM.nowMs()) }
        val e = CompanionEngine(provider)
        e.useTransport(TransportKind.PCF)
        e.run(20)
        try {
            val deadline = System.currentTimeMillis() + 8000
            while (System.currentTimeMillis() < deadline && e.snapshot().unit?.freshness != Freshness.Fresh) Thread.sleep(50)
            Thread.sleep(2500)
            val s = e.snapshot()
            assertEquals(LinkState.Connected, s.unit!!.link)
            assertEquals(Freshness.Fresh, s.unit!!.freshness)
            assertEquals(0, s.unitCounters!!.invalid)
            val t = e.connection.transport as PcfTransport
            val p = t.snapshot()!!
            assertEquals(com.slp.pcf.PcfLinkState.CONNECTED, p.state)
            assertEquals(1L, p.dccAnswered)
            assertTrue(p.router, p.router.contains("props=1"))
            assertTrue(s.connection.unitPresent)
            // Link-down fault: the RFCOMM stand-in drops; clearing it redials.
            e.faults.linkDown = true
            Thread.sleep(1500)
            assertEquals(com.slp.pcf.PcfLinkState.LISTENING, t.snapshot()!!.state)
            e.faults.linkDown = false
            val back = System.currentTimeMillis() + 8000
            while (System.currentTimeMillis() < back && (t.snapshot()!!.linksAccepted < 2 || e.snapshot().unit?.freshness != Freshness.Fresh)) Thread.sleep(50)
            assertEquals(2L, t.snapshot()!!.linksAccepted)
            assertEquals(Freshness.Fresh, e.snapshot().unit!!.freshness)
            assertEquals(1, e.snapshot().unitCounters!!.sessionsStarted)
        } finally {
            e.shutdown()
        }
    }
}
