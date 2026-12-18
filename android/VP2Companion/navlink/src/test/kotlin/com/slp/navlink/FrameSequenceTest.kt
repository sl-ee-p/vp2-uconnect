package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

/**
 * Produces the dashboard frame sequence used by the image experiments (tools/frame_budget.py rasterize/delta):
 * what the virtual VP2 shows once per second over two simulated minutes of the demo route, as draw lists.
 */
class FrameSequenceTest {
    @Test
    fun dumpDashboardSequence() {
        val provider = MockRouteProvider(speedup = 3.0).also { it.start(0) }
        val (e, clock) = simEngine(provider)
        val dir = File(Repo.outDir, "sequence").apply { deleteRecursively(); mkdirs() }
        var n = 0
        var guidance = 0
        e.runFor(clock, 120_000) { s ->
            if (s.nowMs % 1000L == 0L) {
                val d = DisplayBuilder.build(s.unit!!, DisplayConfig())
                if (d.kind == ScreenKind.Guidance) guidance++
                File(dir, "%03d.json".format(n++)).writeText(Layout.toJson("seq$n", d.kind, Layout.render(d, ApproxMeasurer)))
            }
        }
        assertEquals(120, n)
        assertTrue("guidance frames $guidance", guidance >= 110)
    }
}
