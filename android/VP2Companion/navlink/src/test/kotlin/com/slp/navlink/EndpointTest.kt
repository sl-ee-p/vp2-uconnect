package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.random.Random

class EndpointTest {
    private fun endpoint(provider: NavigationProvider = MockRouteProvider().also { it.start(0) }, versions: IntRange = 1..1) =
        NavLinkEndpoint(provider, Random(1), versions)

    private fun parse(r: HttpReply) = Protocol.parse(r.body).also { assertTrue(it.detail, it.ok) }

    @Test
    fun helloNegotiation() {
        val e = endpoint(versions = 1..3)
        assertEquals(3, parse(e.handle("/navlink/hello?min=1&max=5", 0)).hello!!.version)
        assertEquals(2, parse(e.handle("/navlink/hello?min=1&max=2", 0)).hello!!.version)
        assertEquals(1, parse(e.handle("/navlink/hello", 0)).hello!!.version)        // defaults min=max=1
        val r = e.handle("/navlink/hello?min=4&max=9", 0)
        assertEquals(426, r.status)
        val err = parse(r).err!!
        assertEquals(ErrorCodes.VERSION, err.code)
        assertEquals(1, err.minVersion); assertEquals(3, err.maxVersion)
        assertEquals(400, e.handle("/navlink/hello?min=x", 0).status)
        // Repeating hello in the same service instance returns the same sid.
        assertEquals(parse(e.handle("/navlink/hello", 0)).hello!!.sid, parse(e.handle("/navlink/hello", 5)).hello!!.sid)
    }

    @Test
    fun errorsAndUnknownPaths() {
        val e = endpoint()
        val sid = e.sessionId
        assertEquals(410, e.handle("/navlink/state?v=1&sid=00000000", 0).status)
        assertEquals(ErrorCodes.SESSION, parse(e.handle("/navlink/state?v=1", 0)).err!!.code)
        assertEquals(426, e.handle("/navlink/state?v=2&sid=$sid", 0).status)
        assertEquals(426, e.handle("/navlink/state?v=abc&sid=$sid", 0).status)
        val nf = e.handle("/navlink/map", 0)
        assertEquals(404, nf.status); assertEquals(0, nf.body.size)
        assertEquals(200, e.handle("/navlink/state?v=1&sid=$sid&extra=1&x=%zz", 0).status)   // unknown params ignored
        e.busyRetryMs = 2000
        val b = e.handle("/navlink/state?v=1&sid=$sid", 0)
        assertEquals(503, b.status); assertEquals(2000, parse(b).err!!.retryMs)
        assertEquals(0, e.counters.selfCheckFailures)
    }

    @Test
    fun seqCountsSamplesNotPolls() {
        val e = endpoint()
        val sid = e.sessionId
        val seqs = (0 until 40).map { i -> parse(e.handle("/navlink/state?v=1&sid=$sid", i * 250L)).state!!.seq }
        // 40 polls over 9.75 s at 1 Hz sampling: seq 1..10, each repeated four times.
        assertEquals((1..10).flatMap { listOf(it, it, it, it) }, seqs)
        val ages = (0 until 4).map { i -> parse(e.handle("/navlink/state?v=1&sid=$sid", 10_000 + i * 250L)).state!!.ageMs }
        assertEquals(listOf(0, 250, 500, 750), ages)
    }

    @Test
    fun frozenSourceKeepsSampleAndAgeGrows() {
        val p = MockRouteProvider().also { it.start(0) }
        val e = endpoint(p)
        val sid = e.sessionId
        val before = parse(e.handle("/navlink/state?v=1&sid=$sid", 1000)).state!!
        p.setFrozen(true)
        val later = parse(e.handle("/navlink/state?v=1&sid=$sid", 9000)).state!!
        assertEquals(before.seq, later.seq)
        assertEquals(8000, later.ageMs)
        p.setFrozen(false)
        val resumed = parse(e.handle("/navlink/state?v=1&sid=$sid", 9100)).state!!
        assertEquals(before.seq + 1, resumed.seq)
        assertEquals(0, resumed.ageMs)
    }

    @Test
    fun ageIsClampedToSpecMaximum() {
        val p = MockRouteProvider().also { it.start(0) }
        val e = endpoint(p)
        p.setFrozen(true)
        val s = parse(e.handle("/navlink/state?v=1&sid=${e.sessionId}", 5_000_000)).state!!
        assertEquals(Limits.MAX_AGE_MS.toInt(), s.ageMs)
    }

    @Test
    fun restartChangesSidAndResetsSeq() {
        val e = endpoint()
        val old = e.sessionId
        e.handle("/navlink/state?v=1&sid=$old", 5000)
        e.restart(6000)
        assertNotEquals(old, e.sessionId)
        assertEquals(410, e.handle("/navlink/state?v=1&sid=$old", 6000).status)
        assertEquals(1, parse(e.handle("/navlink/state?v=1&sid=${e.sessionId}", 6000)).state!!.seq)
    }

    @Test
    fun statusTransitionsAndOptionalFields() {
        val p = MockRouteProvider().also { it.start(0) }
        val e = endpoint(p)
        val sid = e.sessionId
        fun st(t: Long) = parse(e.handle("/navlink/state?v=1&sid=$sid", t)).state!!
        val g = st(1000)
        assertEquals(RouteStatus.GUIDING, g.status)
        assertEquals(Maneuvers.RIGHT, g.maneuver)
        assertEquals("Via Roma", g.road); assertEquals("Via Garibaldi", g.curRoad); assertEquals(50, g.limitKmh)
        p.force(RouteStatus.RECALCULATING)
        val r = st(2000)
        assertEquals(RouteStatus.RECALCULATING, r.status); assertTrue(!r.hasGuidance)
        p.force(RouteStatus.NO_POSITION)
        assertEquals(RouteStatus.NO_POSITION, st(3000).status)
        p.force(null)
        repeat(10) { p.nextStep() }
        val a = st(4000)
        assertEquals(RouteStatus.ARRIVED, a.status); assertEquals("Via Manzoni", a.road)
        p.stop()
        assertEquals(RouteStatus.NONE, st(5000).status)
        e.dayNight = DayNight.NIGHT
        assertEquals(DayNight.NIGHT, st(6000).dayNight)
    }

    @Test
    fun seqNeverWrapsANewSessionStartsInstead() {
        val p = MockRouteProvider().also { it.start(0) }
        val e = endpoint(p)
        // Drive the counter to the limit through the public API: one sample per second.
        val f = NavLinkEndpoint::class.java.getDeclaredField("seq").apply { isAccessible = true }
        f.setInt(e, Int.MAX_VALUE)
        val old = e.sessionId
        e.update(10_000)
        assertNotEquals(old, e.sessionId)
        assertEquals(1, e.snapshot(10_000).seq)
    }

    @Test
    fun bodiesOverAWholeRouteStayValidAndSmall() {
        val p = MockRouteProvider(speedup = 20.0).also { it.start(0) }
        val e = endpoint(p)
        val sid = e.sessionId
        var max = 0
        var t = 0L
        while (t < 120_000) {
            val r = e.handle("/navlink/state?v=1&sid=$sid", t)
            assertEquals(200, r.status)
            max = maxOf(max, r.body.size)
            t += 500
        }
        assertTrue("max body $max", max in 100..400)
        assertEquals(0, e.counters.selfCheckFailures)
    }

    @Test
    fun queryParsingFollowsParseQs() {
        val q = NavLinkEndpoint.parseQuery("v=1&sid=abc&sid=9f2c41d0&empty=&bare&a+b=c%20d")
        assertEquals("9f2c41d0", q["sid"])
        assertEquals("c d", q["a b"])
        assertTrue("empty" !in q && "bare" !in q)
    }
}
