package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

/** Conformance against the shared corpus in navlink/spec (the same files the C# and Python suites use). */
class ProtocolTest {
    @Test
    fun validCorpusParses() {
        val files = File(Repo.spec, "examples/valid").listFiles()!!.sorted()
        assertEquals(15, files.size)
        for (f in files) {
            val p = Protocol.parse(f.readBytes())
            assertTrue("${f.name}: ${p.error} ${p.detail}", p.ok)
        }
    }

    @Test
    fun invalidCorpusCodesMatchExpected() {
        val d = File(Repo.spec, "examples/invalid")
        val rows = Repo.lines(File(d, "expected.tsv")).map { it.split('\t') }
        assertEquals(35, rows.size)
        for ((name, code) in rows) {
            val p = Protocol.parse(File(d, name).readBytes())
            assertEquals(name, code, p.error.name)
        }
    }

    @Test
    fun maneuverTableMatchesTsv() {
        val rows = Repo.lines(File(Repo.spec, "maneuvers.tsv")).map { it.split('\t') }
        val defined = rows.associate { it[0].toInt() to it[2] }
        for (r in rows) assertEquals(r[1], Maneuvers.name(r[0].toInt()))
        for (id in 0..255) {
            if (id in defined) {
                assertTrue(Maneuvers.isDefined(id))
                assertEquals(defined[id], Maneuvers.iconKey(id))
            } else {
                assertTrue("reserved $id", !Maneuvers.isDefined(id))
                assertEquals("generic", Maneuvers.iconKey(id))
            }
        }
        assertEquals(Maneuvers.RB_ENTER + 3, Maneuvers.roundaboutExit(3, false))
        assertEquals(Maneuvers.RBCW_EXIT_8, Maneuvers.roundaboutExit(12, true))
    }

    @Test
    fun writerProducesValidCompactJson() {
        val s = NavSample(RouteStatus.GUIDING, 7, 350, "Via \"Roma\" \\ 1", "Corso\tItalia", 9800, 1260, 1062, 47, 50).normalised()
        val b = Messages.state(1, "9f2c41d0", 1842, 120, s, DayNight.DAY)
        val p = Protocol.parse(b)
        assertTrue(p.detail, p.ok)
        assertEquals("Via \"Roma\" \\ 1", p.state!!.road)
        assertEquals("CorsoItalia", p.state!!.curRoad)          // control characters are stripped by normalised()
        assertEquals(DayNight.DAY, p.state!!.dayNight)
        val txt = String(b, Charsets.UTF_8)
        assertTrue(txt, txt.startsWith("{\"t\":\"state\",\"v\":1,\"sid\":\"9f2c41d0\",\"seq\":1842,\"age\":120,\"st\":1,\"man\":7"))
    }

    @Test
    fun longAndUnicodeRoadsAreTruncatedByCodePoint() {
        val road = "🚗".repeat(70)                         // 70 emoji = 140 UTF-16 units
        val s = NavSample(RouteStatus.GUIDING, 2, 10, road, "x".repeat(200), 1, 1, 1).normalised()
        assertEquals(64, Protocol.countCodePoints(s.road))
        assertEquals(64, s.curRoad.length)
        val body = Messages.state(1, "00000001", 1, 0, s, 0)
        assertTrue(body.size <= Limits.MAX_BODY_BYTES)
        assertTrue(Protocol.parse(body).ok)
        assertEquals("ab", Text.sanitise("a\uD83Db", 64))       // lone surrogate dropped
    }

    @Test
    fun worstCaseStateStaysUnderBodyLimit() {
        // 64 four-byte code points in both road fields and every optional field at maximum width.
        val big = "🚗".repeat(64)
        val s = NavSample(RouteStatus.GUIDING, 255, 1000000, big, big, 5000000, 360000, 14399, 300, 300)
        val b = Messages.state(255, "ffffffff", Int.MAX_VALUE, 3600000, s.normalised(), DayNight.NIGHT)
        assertTrue("size ${b.size}", b.size <= Limits.MAX_BODY_BYTES)
        assertTrue(Protocol.parse(b).ok)
    }

    @Test
    fun oversizedAndMalformedBodiesAreRejected() {
        assertEquals(ValidationError.TooLarge, Protocol.parse(ByteArray(1025) { ' '.code.toByte() }).error)
        assertEquals(ValidationError.BadUtf8, Protocol.parse(byteArrayOf(0x7B, 0xED.toByte(), 0xA0.toByte(), 0x80.toByte(), 0x7D)).error)
        assertEquals(ValidationError.BadJson, Protocol.parse("{\"t\":\"state\",\"v\":1,".toByteArray()).error)
        assertEquals(ValidationError.Empty, Protocol.parse(ByteArray(0)).error)
    }
}
