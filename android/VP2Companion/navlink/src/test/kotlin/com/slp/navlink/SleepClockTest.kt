package com.slp.navlink

import com.slp.pcf.PipeAcceptor
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.util.concurrent.atomic.AtomicLong
import kotlin.random.Random

/**
 * Verifies that :navlink endpoint frame age, OsmAnd staleness, session freshness, client timeouts,
 * connection retry backoff, and end-to-end PCF transport fire accurately across simulated deep-sleep
 * time jumps using an injected monotonic clock (SystemClock.elapsedRealtime() / elapsedRealtimeNanos()
 * on Android; docs/42 §10).
 */
class SleepClockTest {
    private val guiding = OsmAndRouteInfo(
        routeCalculated = true, hasPosition = true, leftTimeS = 600, leftDistanceM = 5200,
        currentName = "Via Garibaldi", nextTurn = "TR", nextDistanceM = 320, nextName = "Via Roma",
    )

    private fun parse(r: HttpReply) = Protocol.parse(r.body).also { assertTrue(it.detail, it.ok) }

    @Test
    fun endpointFrameAgeAndOsmAndStalenessReflectDeepSleepJump() {
        val clock = FakeClock(1_000L)
        val osm = OsmAndProvider(minuteOfDay = { 12 * 60 }).apply { setLink(OsmAndLink.CONNECTED) }
        val ep = NavLinkEndpoint(osm, Random(7), nowMs = clock.nowMs())

        osm.onRouteInfo(clock.nowMs(), guiding)
        clock.t = 2_000L
        val fresh = parse(ep.handle("/navlink/state?v=1&sid=${ep.sessionId}", clock.nowMs())).state!!
        assertEquals(RouteStatus.GUIDING, fresh.status)
        assertEquals(0, fresh.ageMs)
        val seqBeforeSleep = fresh.seq

        // Simulate 15 s deep sleep with no new OsmAnd readings during sleep.
        clock.t += 15_000L
        assertNull("OsmAnd reading must be stale after 15 s sleep", osm.sample(clock.nowMs()))
        val afterSleep = parse(ep.handle("/navlink/state?v=1&sid=${ep.sessionId}", clock.nowMs())).state!!
        assertEquals("seq must not advance while source is stale", seqBeforeSleep, afterSleep.seq)
        assertEquals("reported frame age must include deep-sleep duration", 15_000, afterSleep.ageMs)
        assertEquals(16_000L, osm.diag(clock.nowMs()).lastAppInfoAgoMs)

        // Simulate 2-hour deep sleep: age clamps cleanly to spec MAX_AGE_MS and stays protocol-valid.
        clock.t += 7_200_000L
        val afterLongSleep = ep.handle("/navlink/state?v=1&sid=${ep.sessionId}", clock.nowMs())
        assertEquals(200, afterLongSleep.status)
        val parsedLong = parse(afterLongSleep).state!!
        assertEquals(Limits.MAX_AGE_MS.toInt(), parsedLong.ageMs)
        assertEquals(seqBeforeSleep, parsedLong.seq)
    }

    @Test
    fun sessionFreshnessLinkLossAndClientTimeoutAcrossDeepSleepJump() {
        val clock = FakeClock(0L)
        val osm = OsmAndProvider(minuteOfDay = { 12 * 60 }).apply { setLink(OsmAndLink.CONNECTED) }
        val ep = NavLinkEndpoint(osm, Random(11), nowMs = clock.t)
        val e = CompanionEngine(osm, clock, ep)
        e.useTransport(TransportKind.SIMULATOR)

        // Establish a fresh guiding session.
        repeat(40) {
            clock.t += 50
            if (clock.t % 500L == 0L) osm.onRouteInfo(clock.t, guiding)
            e.step(clock.t)
        }
        val initial = e.snapshot(clock.t)
        assertEquals(LinkState.Connected, initial.unit!!.link)
        assertEquals(Freshness.Fresh, initial.unit!!.freshness)
        assertTrue(initial.connection.unitPresent)
        assertTrue(initial.connection.pollsPerMinute >= 1)

        // 5.5 s deep sleep without OsmAnd updates (> 5 s OsmAnd staleAfterMs, > 3 s client staleMs) -> Aging.
        clock.t += 5_500L
        e.step(clock.t)
        clock.t += 100L // let post-sleep poll complete its simulated 80 ms RTT
        e.step(clock.t)
        val aging = e.snapshot(clock.t)
        assertEquals(LinkState.Connected, aging.unit!!.link)
        assertEquals(Freshness.Aging, aging.unit!!.freshness)
        assertTrue("age ${aging.unit!!.dataAgeMs}", aging.unit!!.dataAgeMs >= 5_500L)

        // Another 6 s deep sleep (> 10 s expiredMs) -> Expired; link stays Connected -> DataStale screen.
        clock.t += 6_000L
        e.step(clock.t)
        clock.t += 100L
        e.step(clock.t)
        val expired = e.snapshot(clock.t)
        assertEquals(LinkState.Connected, expired.unit!!.link)
        assertEquals(Freshness.Expired, expired.unit!!.freshness)
        assertEquals(ScreenKind.DataStale, DisplayBuilder.build(expired.unit!!, DisplayConfig()).kind)

        // Blackhole link: let client send one poll, then jump 6 s across deep sleep ->
        // request timeout (2.5 s) and link-lost (5 s) both fire on first wakeup step.
        e.faults.blackhole = true
        clock.t += 1_500L
        e.step(clock.t)
        val timeoutsBefore = e.snapshot(clock.t).unitCounters!!.timeouts
        clock.t += 6_000L
        e.step(clock.t)
        val lost = e.snapshot(clock.t)
        assertTrue("client timeout should fire after sleep", lost.unitCounters!!.timeouts > timeoutsBefore)
        assertEquals(LinkState.Lost, lost.unit!!.link)
        assertEquals(ScreenKind.Disconnected, DisplayBuilder.build(lost.unit!!, DisplayConfig()).kind)
        assertEquals(false, lost.connection.unitPresent)
        assertTrue("lastPollAgoMs ${lost.connection.lastPollAgoMs}", lost.connection.lastPollAgoMs >= 6_000L)

        // 65 s deep sleep -> pollsPerMinute drops to 0 without waiting for another incoming poll.
        clock.t += 65_000L
        assertEquals(0, e.snapshot(clock.t).connection.pollsPerMinute)
        e.shutdown()
    }

    @Test
    fun connectionManagerRetryBackoffAndNanoClockWorkAcrossDeepSleep() {
        val clock = FakeClock(10_000L)
        val nanoCalls = AtomicLong(0L)
        val provider = MockRouteProvider().also { it.start(clock.t) }
        val ep = NavLinkEndpoint(provider, Random(13), nowMs = clock.t)
        val e = CompanionEngine(provider, clock, ep, nanoClock = { nanoCalls.incrementAndGet() * 345_000L })
        try {
            // Verify ConnectionManager measures lastHandlingUs via injected nanoClock (not System.nanoTime()).
            e.useTransport(TransportKind.SIMULATOR)
            clock.t += 1_000L
            e.step(clock.t)
            assertTrue("nanoClock should be called for request timing", nanoCalls.get() >= 2L)
            assertEquals(345L, e.snapshot(clock.t).connection.lastHandlingUs)

            // Verify transport retry backoff fires accurately after a deep-sleep jump.
            e.useTransport(TransportKind.PCF_BLUETOOTH)
            assertTrue(e.snapshot(clock.t).connection.transportStatus is TransportStatus.Failed)
            assertEquals(0, e.snapshot(clock.t).connection.restarts)

            clock.t += 999L
            e.step(clock.t)
            assertEquals("must not retry before 1000 ms backoff", 0, e.snapshot(clock.t).connection.restarts)

            e.bluetoothAcceptor = { PipeAcceptor() }
            clock.t += 5_000L // deep-sleep jump well past backoff deadline
            e.step(clock.t)
            val recovered = e.snapshot(clock.t).connection
            assertEquals(1, recovered.restarts)
            assertTrue(recovered.transportStatus.toString(), recovered.transportStatus is TransportStatus.Ready)
        } finally {
            e.shutdown()
        }
    }

    @Test
    fun pcfTransportEndToEndStalenessAcrossDeepSleep() {
        val clock = AtomicLong(1_000L)
        val osm = OsmAndProvider(minuteOfDay = { 12 * 60 }).apply { setLink(OsmAndLink.CONNECTED) }
        val ep = NavLinkEndpoint(osm, Random(17), nowMs = clock.get())
        val e = CompanionEngine(osm, MonoClock(clock::get), ep)
        e.useTransport(TransportKind.PCF)

        fun waitFor(timeoutMs: Long = 5000, stepAction: () -> Unit = {}, cond: () -> Boolean) {
            val end = System.currentTimeMillis() + timeoutMs
            while (!cond()) {
                assertTrue("timed out", System.currentTimeMillis() < end)
                stepAction()
                Thread.sleep(5)
            }
        }

        try {
            // Bring PCF link up and deliver a fresh OsmAnd guiding frame.
            waitFor(stepAction = {
                val t = clock.addAndGet(20)
                if (t % 200L == 0L) osm.onRouteInfo(t, guiding)
                e.step(t)
            }) {
                val u = e.snapshot(clock.get()).unit
                u != null && u.link == LinkState.Connected && u.freshness == Freshness.Fresh && u.state?.status == RouteStatus.GUIDING
            }

            val before = e.snapshot(clock.get())
            val sid = before.unit!!.sid!!
            val seqBefore = before.unit!!.state!!.seq
            val dupesBefore = before.unitCounters!!.duplicates

            // Simulate 15 s deep sleep with no OsmAnd updates; the answering PCF stack must serve
            // a state whose age includes the 15 s sleep so the unit marks it Expired.
            clock.addAndGet(15_000L)
            waitFor(stepAction = {
                val t = clock.addAndGet(20)
                e.step(t)
            }) {
                val snap = e.snapshot(clock.get())
                val u = snap.unit
                u != null && u.freshness == Freshness.Expired && u.dataAgeMs >= 15_000L &&
                    snap.unitCounters!!.duplicates > dupesBefore
            }

            val stale = e.snapshot(clock.get())
            assertTrue("endpoint sampleAgeMs=${stale.endpoint.sampleAgeMs}", stale.endpoint.sampleAgeMs >= 15_000L)
            assertEquals(seqBefore, stale.unit!!.state!!.seq)
            assertEquals(Freshness.Expired, stale.unit!!.freshness)
            assertTrue("unit dataAgeMs=${stale.unit!!.dataAgeMs}", stale.unit!!.dataAgeMs >= 15_000L)
            val wireState = parse(e.endpoint.handle("/navlink/state?v=1&sid=$sid", clock.get())).state!!
            assertTrue("wire state ageMs=${wireState.ageMs}", wireState.ageMs >= 15_000)

            // Resume OsmAnd updates after wakeup: same session recovers Freshness.Fresh and advances seq.
            waitFor(stepAction = {
                val t = clock.addAndGet(20)
                if (t % 200L == 0L) osm.onRouteInfo(t, guiding)
                e.step(t)
            }) {
                val u = e.snapshot(clock.get()).unit
                u != null && u.freshness == Freshness.Fresh && (u.state?.seq ?: 0) > seqBefore
            }

            val recovered = e.snapshot(clock.get())
            assertEquals("same NavLink session survives wakeup", sid, recovered.unit!!.sid)
            assertEquals(0, recovered.unitCounters!!.invalid)
        } finally {
            e.shutdown()
        }
    }
}
