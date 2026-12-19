package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class OsmAndTurnsTest {
    @Test
    fun turnTypesMapToDefinedManeuvers() {
        for (t in 1..14) {
            val m = OsmAndTurns.maneuver(t, 2)
            assertTrue("type $t -> $m", Maneuvers.isDefined(m))
        }
        assertEquals(Maneuvers.RIGHT, OsmAndTurns.maneuver(OsmAndTurns.TR, 0))
        assertEquals(Maneuvers.RB_EXIT_1 + 2, OsmAndTurns.maneuver(OsmAndTurns.RNDB, 3))
        assertEquals(Maneuvers.RBCW_EXIT_8, OsmAndTurns.maneuver(OsmAndTurns.RNLB, 11))
        assertEquals(Maneuvers.RB_ENTER, OsmAndTurns.maneuver(OsmAndTurns.RNDB, 0))
        assertEquals(Maneuvers.UNKNOWN, OsmAndTurns.maneuver(OsmAndTurns.OFFR, 0))
        assertEquals(Maneuvers.UNKNOWN, OsmAndTurns.maneuver(99, 0))
        assertEquals(Maneuvers.UNKNOWN, OsmAndTurns.maneuver(-1, 0))
    }

    @Test
    fun parsesTurnTypeXmlStrings() {
        // Every string TurnType.toXmlString() can produce (OsmAnd-java r5.5).
        val expected = mapOf(
            "C" to Maneuvers.STRAIGHT, "TL" to Maneuvers.LEFT, "TSLL" to Maneuvers.SLIGHT_LEFT, "TSHL" to Maneuvers.SHARP_LEFT,
            "TR" to Maneuvers.RIGHT, "TSLR" to Maneuvers.SLIGHT_RIGHT, "TSHR" to Maneuvers.SHARP_RIGHT,
            "KL" to Maneuvers.KEEP_LEFT, "KR" to Maneuvers.KEEP_RIGHT, "TU" to Maneuvers.UTURN_LEFT, "TRU" to Maneuvers.UTURN_RIGHT,
            "RNDB1" to Maneuvers.RB_EXIT_1, "RNDB3" to Maneuvers.RB_EXIT_1 + 2, "RNDB9" to Maneuvers.RB_EXIT_8,
            "RNLB2" to Maneuvers.RBCW_EXIT_1 + 1, "RNDB0" to Maneuvers.RB_ENTER,
        )
        for ((s, m) in expected) {
            val p = OsmAndTurns.parse(s)!!
            assertEquals(s, m, OsmAndTurns.maneuver(p.first, p.second))
        }
        assertEquals(OsmAndTurns.OFFR to 0, OsmAndTurns.parse("OFFR"))
        for (bad in listOf(null, "", "X", "RNDB", "RNDBx", "RNDB-1", "tr", "EXIT3")) assertNull(bad, OsmAndTurns.parse(bad))
    }

    @Test
    fun parsesLaneStrings() {
        assertEquals(listOf(Lane(1, true), Lane(5, false)), OsmAndTurns.lanes("[3, 10]"))
        assertEquals(emptyList<Lane>(), OsmAndTurns.lanes("[]"))
        assertEquals(emptyList<Lane>(), OsmAndTurns.lanes("[3, x]"))
        assertEquals(emptyList<Lane>(), OsmAndTurns.lanes(null as String?))
    }
}

class OsmAndProviderTest {
    private fun provider() = OsmAndProvider(minuteOfDay = { 17 * 60 + 20 }).also { it.setLink(OsmAndLink.CONNECTED) }

    private val guiding = OsmAndRouteInfo(
        routeCalculated = true, hasPosition = true, leftTimeS = 600, leftDistanceM = 5200, currentName = "Via Garibaldi",
        nextTurn = "RNDB2", nextDistanceM = 320, nextName = "Via Roma", nextLanes = "[3, 10]",
    )

    @Test
    fun guidanceFromAppInfoAndCallback() {
        val p = provider()
        p.onRouteInfo(1000, guiding)
        p.onDirection(1200, OsmAndDirection(300, OsmAndTurns.RNDB))
        val s = p.sample(1500)!!
        assertEquals(RouteStatus.GUIDING, s.status)
        assertEquals(Maneuvers.RB_EXIT_1 + 1, s.maneuver)
        assertEquals(300, s.distM)                       // newer callback distance wins
        assertEquals("Via Roma", s.road)
        assertEquals("Via Garibaldi", s.curRoad)
        assertEquals(5200, s.remDistM)
        assertEquals(600, s.remTimeS)
        assertEquals(17 * 60 + 30, s.etaMin)
        assertEquals(2, s.roundaboutExit)
        assertEquals(listOf(Lane(1, true), Lane(5, false)), s.lanes)
        assertEquals(-1, s.speedKmh)                     // OsmAnd's AIDL gives no speed or limit
        assertTrue(Protocol.parse(Messages.state(1, "0000abcd", 1, 0, s.normalised(), 0)).ok)
        // A callback for a different turn than turnInfo is not mixed in.
        p.onRouteInfo(1600, guiding)
        p.onDirection(1700, OsmAndDirection(90, OsmAndTurns.TL))
        assertEquals(320, p.sample(1800)!!.distM)
    }

    @Test
    fun statusTransitions() {
        val p = provider()
        assertEquals(RouteStatus.NONE, p.sample(0)!!.status)               // connected, nothing received yet
        p.onRouteInfo(0, OsmAndRouteInfo(false, true, 0, 0))
        assertEquals(RouteStatus.NONE, p.sample(10)!!.status)
        p.onRouteInfo(20, guiding.copy(hasPosition = false))
        assertEquals(RouteStatus.NO_POSITION, p.sample(30)!!.status)
        p.onRouteInfo(40, guiding)
        p.onDirection(50, OsmAndDirection(37, OsmAndTurns.OFFR))
        assertEquals(RouteStatus.RECALCULATING, p.sample(60)!!.status)
        p.onRouteInfo(1000, guiding)
        assertEquals(RouteStatus.RECALCULATING, p.sample(2000)!!.status)    // held while OsmAnd may still be rerouting
        p.onRouteInfo(4000, guiding)
        assertEquals(RouteStatus.GUIDING, p.sample(4000)!!.status)
        // A one-poll gap after a passed turn (seen on OsmAnd 5.4.7) holds the previous sample instead of "arrive in 17 km".
        val gap = guiding.copy(nextTurn = null, nextDistanceM = -1, nextName = null, leftDistanceM = 17151)
        p.onRouteInfo(4500, gap)
        assertNull(p.sample(4500))
        p.onRouteInfo(5000, guiding)
        assertEquals(Maneuvers.RB_EXIT_1 + 1, p.sample(5000)!!.maneuver)
        // Last leg: no next turn for >= 3 s, the destination is the manoeuvre.
        val lastLeg = guiding.copy(nextTurn = null, nextDistanceM = -1, nextName = null, leftDistanceM = 140, leftTimeS = 20)
        p.onRouteInfo(6000, lastLeg)
        assertNull(p.sample(6000))
        p.onRouteInfo(9000, lastLeg)
        val last = p.sample(9000)!!
        assertEquals(Maneuvers.ARRIVE, last.maneuver)
        assertEquals(140, last.distM)
        p.onRouteInfo(10000, guiding.copy(nextTurn = null, nextDistanceM = -1, leftDistanceM = 0, leftTimeS = 0))
        assertEquals(RouteStatus.ARRIVED, p.sample(10000)!!.status)
    }

    @Test
    fun staleAndDisconnectedReturnNoNewData() {
        val p = provider()
        p.onRouteInfo(1000, guiding)
        assertEquals(RouteStatus.GUIDING, p.sample(1000)!!.status)
        assertNull(p.sample(1000 + 5001))                                   // OsmAnd stopped answering
        p.onRouteInfo(7000, guiding)
        assertEquals(RouteStatus.GUIDING, p.sample(7000)!!.status)
        p.setLink(OsmAndLink.DISCONNECTED, "service disconnected")
        assertNull(p.sample(7100))
        assertEquals(ProviderState.UNAVAILABLE, p.state)
        p.setLink(OsmAndLink.CONNECTED)
        assertEquals(RouteStatus.NONE, p.sample(7200)!!.status)             // old readings are not reused
    }

    @Test
    fun unknownTurnIsCountedNotGuessed() {
        val p = provider()
        p.onRouteInfo(0, guiding.copy(nextTurn = "XYZ"))
        assertNull(p.sample(0))                                             // treated as "no parsable next turn", held
        assertEquals(1, p.diag(0).unmappedTurns)
        assertEquals("XYZ", p.diag(0).lastUnmapped)
    }

    @Test
    fun directionOnlyWithoutLocationGroup() {
        val p = provider().also { it.setLink(OsmAndLink.NO_PERMISSION, "location group not granted") }
        p.onDirection(0, OsmAndDirection(250, OsmAndTurns.TSLR))
        val s = p.sample(0)!!
        assertEquals(RouteStatus.GUIDING, s.status)
        assertEquals(Maneuvers.SLIGHT_RIGHT, s.maneuver)
        assertEquals(250, s.distM)
        assertTrue(Protocol.parse(Messages.state(1, "0000abcd", 1, 0, s.normalised(), 0)).ok)
        p.onDirection(100, OsmAndDirection(-1, -1))
        assertEquals(RouteStatus.NONE, p.sample(100)!!.status)
    }

    @Test
    fun endpointSessionWithOsmAndSource() {
        var now = 0L
        val p = provider()
        val ep = NavLinkEndpoint(p, nowMs = now)
        for (i in 0 until 20) {
            now += 1000
            p.onRouteInfo(now, guiding.copy(nextDistanceM = 320 - i * 10, leftDistanceM = 5200 - i * 10))
            ep.update(now)
        }
        val before = ep.snapshot(now)
        assertEquals(RouteStatus.GUIDING, before.sample!!.status)
        assertEquals(130, before.sample!!.distM)
        // OsmAnd closed: the sample freezes and ages, seq does not advance.
        p.setLink(OsmAndLink.DISCONNECTED)
        now += 4000
        ep.update(now)
        val frozen = ep.snapshot(now)
        assertEquals(before.seq, frozen.seq)
        assertTrue(frozen.sampleAgeMs >= 4000)
        // Reconnected: same session, sequence resumes.
        p.setLink(OsmAndLink.CONNECTED)
        p.onRouteInfo(now + 1000, guiding)
        ep.update(now + 1000)
        assertEquals(before.sid, ep.snapshot(now + 1000).sid)
        assertEquals(before.seq + 1, ep.snapshot(now + 1000).seq)
    }

    @Test
    fun freezingTheSelectedSourceAgesTheSample() {
        var now = 0L
        val p = provider()
        val sw = SwitchableProvider(p)
        val ep = NavLinkEndpoint(sw, nowMs = now)
        p.onRouteInfo(now, guiding)
        ep.update(now)
        val seq = ep.snapshot(now).seq
        sw.frozen = true
        assertEquals(ProviderState.FROZEN, sw.state)
        for (i in 1..12) { now += 1000; p.onRouteInfo(now, guiding); ep.update(now) }
        assertEquals(seq, ep.snapshot(now).seq)
        assertTrue(ep.snapshot(now).sampleAgeMs >= 12000)
        sw.frozen = false
        now += 1000; p.onRouteInfo(now, guiding); ep.update(now)
        assertEquals(seq + 1, ep.snapshot(now).seq)
    }

    @Test
    fun osmAndEndOfRouteAsMeasured() {
        // Sequence recorded on OsmAnd 5.4.7 (Monza, 12:01:34-12:01:42): final "C" leg, then the route vanishes at 57 m.
        val p = provider()
        val leg = guiding.copy(nextTurn = "C", nextDistanceM = 85, nextName = "Viale Regina Margherita di Savoia",
            currentName = "Viale Cesare Battisti", leftDistanceM = 85, leftTimeS = 21)
        p.onRouteInfo(1000, leg)
        val s = p.sample(1000)!!
        assertEquals(Maneuvers.ARRIVE, s.maneuver)
        assertEquals(85, s.distM)
        assertEquals("Viale Regina Margherita di Savoia", s.road)
        p.onRouteInfo(2000, leg.copy(nextDistanceM = 58, leftDistanceM = 58))
        assertEquals(RouteStatus.GUIDING, p.sample(2000)!!.status)
        p.onRouteInfo(3000, OsmAndRouteInfo(false, true, 0, 0))
        assertEquals(RouteStatus.ARRIVED, p.sample(3000)!!.status)
        p.onRouteInfo(20000, OsmAndRouteInfo(false, true, 0, 0))
        assertEquals(RouteStatus.ARRIVED, p.sample(20000)!!.status)
        p.onRouteInfo(34000, OsmAndRouteInfo(false, true, 0, 0))
        assertEquals(RouteStatus.NONE, p.sample(34000)!!.status)
        // A "C" that is not the last leg stays STRAIGHT; stopping far from the destination is "no route", not arrival.
        val q = provider()
        q.onRouteInfo(0, leg.copy(nextDistanceM = 400, leftDistanceM = 5200))
        assertEquals(Maneuvers.STRAIGHT, q.sample(0)!!.maneuver)
        q.onRouteInfo(1000, OsmAndRouteInfo(false, true, 0, 0))
        assertEquals(RouteStatus.NONE, q.sample(1000)!!.status)
        assertTrue(Protocol.parse(Messages.state(1, "0000abcd", 1, 0, s.normalised(), 0)).ok)
    }
}
