package com.slp.navlink

import org.junit.Assert.assertEquals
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
        assertEquals(Maneuvers.UNKNOWN, OsmAndTurns.maneuver(99, 0))
    }

    @Test
    fun sampleIsValidNavLinkStateAndOffRouteRecalculates() {
        val s = OsmAndTurns.sample(320, OsmAndTurns.RNDB, 2, "Via Roma", 600, 5200, 17 * 60 + 20, intArrayOf(1 or (5 shl 1), 2 shl 1))
        assertEquals(Maneuvers.RB_EXIT_1 + 1, s.maneuver)
        assertEquals(17 * 60 + 30, s.etaMin)
        assertEquals(listOf(Lane(5, true), Lane(2, false)), s.lanes)
        assertTrue(Protocol.parse(Messages.state(1, "0000abcd", 1, 0, s, 0)).ok)
        assertEquals(RouteStatus.RECALCULATING, OsmAndTurns.sample(0, OsmAndTurns.OFFR, 0, null, 0, 0, 0).status)
    }
}
