package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.random.Random

/** Complete simulated sessions: companion endpoint + simulator transport + reference unit client. */
class SessionTest {
    @Test
    fun fullRouteIsDeliveredFreshAndInOrder() {
        val provider = MockRouteProvider(speedup = 10.0).also { it.start(0) }
        val (e, clock) = simEngine(provider)
        var maxAgeWhileGuiding = 0L
        var lastSeq = 0
        val maneuvers = LinkedHashSet<Int>()
        e.runFor(clock, 150_000) { s ->
            val u = s.unit!!
            val st = u.state ?: return@runFor
            assertTrue("seq went backwards", st.seq >= lastSeq)
            lastSeq = st.seq
            if (st.status == RouteStatus.GUIDING) {
                maneuvers.add(st.maneuver)
                if (s.nowMs > 3000) maxAgeWhileGuiding = maxOf(maxAgeWhileGuiding, u.dataAgeMs)
            }
        }
        val s = e.snapshot()
        assertEquals(LinkState.Connected, s.unit!!.link)
        assertEquals(RouteStatus.ARRIVED, s.unit!!.state!!.status)
        assertEquals(listOf(7, 32, 3, 16, 12, 4, 19), maneuvers.toList())
        // 1 Hz sampling + 1 Hz polling + 80 ms simulated RTT: worst-case age about 2 s (docs/20 section 6.3).
        assertTrue("max age $maxAgeWhileGuiding", maxAgeWhileGuiding <= 2200)
        val c = s.unitCounters!!
        assertEquals(1, c.sessionsStarted)
        assertEquals(0, c.invalid); assertEquals(0, c.outOfOrder); assertEquals(0, c.payloadConflicts)
        assertEquals(0, s.endpoint.counters.selfCheckFailures)
    }

    @Test
    fun linkDownThenResumeKeepsTheSameSession() {
        val (e, clock) = simEngine()
        e.runFor(clock, 5000)
        val sid = e.snapshot().unit!!.sid
        e.faults.linkDown = true
        var sawLost = false
        e.runFor(clock, 12_000) { if (it.unit!!.link == LinkState.Lost) sawLost = true }
        assertTrue(sawLost)
        assertEquals(Freshness.Expired, e.snapshot().unit!!.freshness)
        e.faults.linkDown = false
        e.runFor(clock, 5000)
        val s = e.snapshot().unit!!
        assertEquals(LinkState.Connected, s.link)
        assertEquals(Freshness.Fresh, s.freshness)
        assertEquals(sid, s.sid)                       // resumed, no new handshake
        assertEquals(1, e.snapshot().unitCounters!!.sessionsStarted)
        assertTrue(e.snapshot().unitCounters!!.transportErrors >= 3)
    }

    @Test
    fun blackholeCausesTimeoutsAndBackoffThenRecovers() {
        val (e, clock) = simEngine()
        e.runFor(clock, 3000)
        e.faults.blackhole = true
        e.runFor(clock, 15_000)
        val c = e.snapshot().unitCounters!!
        // 2.5 s timeout + 1/2/3/3 s backoff: about 3 timeouts in 15 s, never a burst.
        assertTrue("timeouts ${c.timeouts}", c.timeouts in 2..4)
        assertEquals(LinkState.Lost, e.snapshot().unit!!.link)
        e.faults.blackhole = false
        e.runFor(clock, 6000)
        assertEquals(LinkState.Connected, e.snapshot().unit!!.link)
    }

    @Test
    fun phoneRestartForcesNewSessionFromSeqOne() {
        val (e, clock) = simEngine()
        e.runFor(clock, 6000)
        val oldSid = e.snapshot().unit!!.sid
        val oldSeq = e.snapshot().unit!!.state!!.seq
        assertTrue(oldSeq > 3)
        e.restartSession()
        e.runFor(clock, 3000)
        val s = e.snapshot()
        assertNotEquals(oldSid, s.unit!!.sid)
        assertEquals(s.endpoint.sid, s.unit!!.sid)
        assertTrue(s.unit!!.state!!.seq < oldSeq)       // accepted from 1 in the new session
        assertEquals(2, s.unitCounters!!.sessionsStarted)
        assertEquals(1, s.unitCounters!!.sessionErrors)
        assertEquals(Freshness.Fresh, s.unit!!.freshness)
    }

    @Test
    fun duplicatesNeverRefreshFreshness() {
        val (e, clock) = simEngine()
        e.runFor(clock, 4000)
        e.faults.replay = true                          // every state reply repeats the last one
        e.runFor(clock, 12_000)
        val s = e.snapshot()
        assertTrue(s.unitCounters!!.duplicates >= 8)
        assertEquals(Freshness.Expired, s.unit!!.freshness)
        assertEquals(LinkState.Connected, s.unit!!.link)    // the link itself is alive
    }

    @Test
    fun corruptRepliesTriggerReHandshakeAfterThree() {
        val (e, clock) = simEngine()
        e.runFor(clock, 3000)
        e.faults.corrupt = true
        e.runFor(clock, 6000)
        e.faults.corrupt = false
        e.runFor(clock, 6000)
        val c = e.snapshot().unitCounters!!
        assertTrue(c.invalid >= 3)
        assertTrue("sessions ${c.sessionsStarted}", c.sessionsStarted >= 2)
        assertEquals(LinkState.Connected, e.snapshot().unit!!.link)
    }

    @Test
    fun frozenNavigationSourceAgesThenExpires() {
        val provider = MockRouteProvider().also { it.start(0) }
        val (e, clock) = simEngine(provider)
        e.runFor(clock, 3000)
        provider.setFrozen(true)
        val seen = LinkedHashSet<Freshness>()
        e.runFor(clock, 14_000) { seen.add(it.unit!!.freshness) }
        assertEquals(listOf(Freshness.Fresh, Freshness.Aging, Freshness.Expired), seen.toList())
        val d = DisplayBuilder.build(e.snapshot().unit!!, DisplayConfig())
        assertEquals(ScreenKind.DataStale, d.kind)
    }

    @Test
    fun busyKeepsTheSession() {
        val (e, clock) = simEngine()
        e.runFor(clock, 3000)
        e.endpoint.busyRetryMs = 1500
        e.runFor(clock, 6000)
        e.endpoint.busyRetryMs = -1
        e.runFor(clock, 3000)
        val s = e.snapshot()
        assertTrue(s.unitCounters!!.busy >= 3)
        assertEquals(1, s.unitCounters!!.sessionsStarted)
        assertEquals(Freshness.Fresh, s.unit!!.freshness)
    }

    @Test
    fun versionMismatchShowsIncompatibleAndRetriesSlowly() {
        val provider = MockRouteProvider().also { it.start(0) }
        val clock = FakeClock()
        val ep = NavLinkEndpoint(provider, Random(3), versions = 2..3)
        val (e, _) = simEngine(provider, clock, ep)
        e.runFor(clock, 40_000)
        val s = e.snapshot()
        assertEquals(LinkState.Incompatible, s.unit!!.link)
        assertEquals(2, s.unit!!.phoneMinVersion); assertEquals(3, s.unit!!.phoneMaxVersion)
        assertEquals(2, s.unitCounters!!.requests)        // first hello + one retry after 30 s
    }

    @Test
    fun outOfOrderRepliesForceReHandshakeAfterFive() {
        // A buggy phone that keeps its sid but restarts seq: the unit drops the session after 5 backwards replies.
        val client = NavLinkClient()
        client.start(0)
        val hello = Messages.hello(1, "0badc0de", 1000, "bug")
        var now = 0L
        client.tick(now)!!.let { client.onResponse(it.id, now + 10, 200, hello) }
        val sample = NavSample(RouteStatus.GUIDING, 2, 100, "A", "", 1, 1, 1)
        var seq = 100
        while (client.counters.outOfOrder < 5) {
            now += 1000
            val r = client.tick(now)!!
            assertTrue("re-handshake too early", !r.isHello)
            client.onResponse(r.id, now + 10, 200, Messages.state(1, "0badc0de", seq, 0, sample, 0))
            seq = if (seq == 100) 50 else seq - 1
        }
        assertEquals(1, client.counters.accepted)
        assertEquals(null, client.snapshot(now + 10).sid)
        assertNotNull(client.tick(now + 10)?.takeIf { it.isHello })
    }

    @Test
    fun notFoundMeansNoService() {
        val client = NavLinkClient()
        client.start(0)
        val r = client.tick(0)!!
        client.onResponse(r.id, 20, 404, ByteArray(0))
        assertEquals(LinkState.NoService, client.snapshot(100).link)
        assertEquals(null, client.tick(29_000))
        assertNotNull(client.tick(30_100))
    }

    @Test
    fun pcfTransportsStartWithoutBluetooth() {
        // S0.3 replaced the S0 placeholder: PCF runs on an in-process pipe with the virtual VP2 attached.
        val (e, _) = simEngine()
        e.useTransport(TransportKind.PCF)
        val st = e.snapshot().connection.transportStatus
        assertTrue(st.toString(), st is TransportStatus.Ready && st.detail.contains("in-process pipe"))
        assertTrue(e.unit != null)
        e.shutdown()
    }

    @Test
    fun pcfBridgeBindsLoopbackOnlyAndRetriesWhenThePortIsTaken() {
        val taken = java.net.ServerSocket(0, 1, java.net.InetAddress.getByName("127.0.0.1"))
        val (e, clock) = simEngine()
        e.useTransport(TransportKind.PCF_BRIDGE, pcfBridgePort = taken.localPort)
        assertTrue(e.snapshot().connection.transportStatus is TransportStatus.Failed)
        assertEquals(null, e.unit)
        taken.close()
        e.runFor(clock, 1500)
        val st = e.snapshot().connection.transportStatus
        assertTrue(st.toString(), st is TransportStatus.Ready && st.detail.contains("127.0.0.1:"))
        assertEquals(1, e.snapshot().connection.restarts)
        e.shutdown()
    }

    @Test
    fun pcfBluetoothFailsWithoutAcceptorThenServesThroughTheInjectedOne() {
        // S0.4: the Android RFCOMM server is injected; until it exists (permission, Bluetooth off) the transport is
        // Failed and the manager retries with backoff. A pipe stands in for the RFCOMM socket here.
        val (e, _) = simEngine()
        e.useTransport(TransportKind.PCF_BLUETOOTH)
        val failed = e.snapshot().connection.transportStatus
        assertTrue(failed.toString(), failed is TransportStatus.Failed && failed.toString().contains("Bluetooth not available"))
        assertEquals(null, e.unit)
        e.shutdown()
        // Real time from here: the pcf-link thread and the unit's TCP timers run on the system clock.
        val provider = MockRouteProvider(speedup = 20.0).also { it.start(MonoClock.SYSTEM.nowMs()) }
        val rt = CompanionEngine(provider)
        val acceptor = com.slp.pcf.PipeAcceptor()
        rt.bluetoothAcceptor = { acceptor }
        rt.useTransport(TransportKind.PCF_BLUETOOTH)
        val st = rt.snapshot().connection.transportStatus
        assertTrue(st.toString(), st is TransportStatus.Ready && st.detail.contains("listening"))
        assertEquals(TransportKind.PCF_BLUETOOTH, rt.snapshot().connection.transport)
        assertEquals(null, rt.unit)
        // A unit dialling over the "RFCOMM" pipe is served by the unchanged stack.
        val ch = PcfUnitChannel(com.slp.pcf.VirtualVp2(com.slp.pcf.Vp2Config(hostPoll = true)), acceptor)
        val unit = VirtualUnit(NavLinkClient(), ch).also { it.client.start(rt.clock.nowMs()) }
        rt.run(periodMs = 5)
        val end = System.currentTimeMillis() + 10_000
        while (unit.client.counters.accepted < 3 && System.currentTimeMillis() < end) { unit.step(rt.clock.nowMs()); Thread.sleep(10) }
        assertTrue("unit received NavLink state over PCF_BLUETOOTH (${unit.client.counters.accepted})", unit.client.counters.accepted >= 3)
        rt.shutdown()
        unit.close()
    }
}
