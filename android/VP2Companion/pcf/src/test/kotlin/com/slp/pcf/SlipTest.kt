package com.slp.pcf

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.random.Random

class SlipTest {
    private fun b(vararg x: Int) = ByteArray(x.size) { x[it].toByte() }

    @Test
    fun knownVectors() {
        // RFC 1055: END -> ESC ESC_END, ESC -> ESC ESC_ESC, everything else unchanged, END closes the frame.
        assertArrayEquals(b(0xC0, 0x01, 0x02, 0xC0), Slip.encode(b(0x01, 0x02)))
        assertArrayEquals(b(0xC0, 0xDB, 0xDC, 0xC0), Slip.encode(b(0xC0)))
        assertArrayEquals(b(0xC0, 0xDB, 0xDD, 0xC0), Slip.encode(b(0xDB)))
        assertArrayEquals(b(0xC0, 0xDC, 0xDD, 0xC0), Slip.encode(b(0xDC, 0xDD)))   // ESC_END/ESC_ESC alone are plain data
        assertArrayEquals(b(0xC0, 0xDB, 0xDD, 0xDC, 0xC0), Slip.encode(b(0xDB, 0xDC)))
        assertArrayEquals(b(0x41, 0xC0), Slip.encode(b(0x41), leadingEnd = false))
        assertArrayEquals(b(0xC0, 0xC0), Slip.encode(ByteArray(0)))
    }

    @Test
    fun decodesConsecutiveFramesAndIgnoresEmptyOnes() {
        val d = SlipDecoder()
        val wire = Slip.encode(b(1, 2)) + Slip.encode(b(0xC0, 0xDB)) + b(0xC0, 0xC0, 0xC0) + Slip.encode(b(9), leadingEnd = false)
        val frames = d.feed(wire)
        assertEquals(3, frames.size)
        assertArrayEquals(b(1, 2), frames[0])
        assertArrayEquals(b(0xC0, 0xDB), frames[1])
        assertArrayEquals(b(9), frames[2])
        assertTrue(d.stats.emptyFrames >= 3)
        assertEquals(0L, d.stats.dropped)
    }

    @Test
    fun frameWithoutLeadingEndAtStreamStart() {
        assertEquals(listOf(listOf<Byte>(5, 6)), SlipDecoder().feed(b(5, 6, 0xC0)).map { it.toList() })
    }

    @Test
    fun partialInputByteByByteAndAtEveryEscapeBoundary() {
        val pkt = b(0xDB, 0xC0, 0x00, 0xDB, 0xDB, 0xC0, 0x7F)
        val wire = Slip.encode(pkt) + Slip.encode(pkt)
        for (cut in 0..wire.size) {
            val d = SlipDecoder()
            val out = d.feed(wire.copyOfRange(0, cut)) + d.feed(wire.copyOfRange(cut, wire.size))
            assertEquals("cut $cut", 2, out.size)
            out.forEach { assertArrayEquals(pkt, it) }
        }
        val d = SlipDecoder()
        val out = ArrayList<ByteArray>()
        for (x in wire) out += d.feed(byteArrayOf(x))
        assertEquals(2, out.size)
    }

    @Test
    fun badEscapeDropsOnlyThatFrame() {
        val d = SlipDecoder()
        val out = d.feed(b(0xC0, 0x41, 0xDB, 0x42, 0x43, 0xC0) + Slip.encode(b(0x4F, 0x4B)))
        assertEquals(1, out.size)
        assertArrayEquals(b(0x4F, 0x4B), out[0])
        assertEquals(1L, d.stats.badEscapes)
    }

    @Test
    fun escFollowedByEndIsATruncatedFrame() {
        val d = SlipDecoder()
        val out = d.feed(b(0xC0, 0x41, 0xDB, 0xC0, 0x42, 0xC0))
        assertEquals(1, out.size)
        assertArrayEquals(b(0x42), out[0])
        assertEquals(1L, d.stats.badEscapes)
    }

    @Test
    fun keepBytePolicyFollowsRfcSampleCode() {
        val out = SlipDecoder(badEscape = BadEscapePolicy.KEEP_BYTE).feed(b(0xC0, 0x41, 0xDB, 0x42, 0xC0))
        assertArrayEquals(b(0x41, 0x42), out.single())
    }

    @Test
    fun oversizedFrameDroppedThenRecovers() {
        val d = SlipDecoder(maxFrame = 10)
        val out = d.feed(Slip.encode(ByteArray(11) { 1 }) + Slip.encode(ByteArray(10) { 2 }))
        assertEquals(1, out.size)
        assertEquals(10, out[0].size)
        assertEquals(1L, d.stats.oversized)
        // A frame of exactly the limit whose last byte is escaped still fits.
        assertEquals(10, SlipDecoder(maxFrame = 10).feed(Slip.encode(ByteArray(9) + b(0xC0))).single().size)
    }

    @Test
    fun recoversFromLineNoise() {
        val rnd = Random(5)
        val d = SlipDecoder(maxFrame = 64)
        val noise = ByteArray(5000).also { rnd.nextBytes(it) }
        d.feed(noise)
        val pkt = ByteArray(40).also { rnd.nextBytes(it) }
        // The END that closes the noise is the one that resyncs; the following frame is intact.
        assertArrayEquals(pkt, d.feed(Slip.encode(pkt)).last())
    }

    @Test
    fun discardPartialForgetsTextBeforeFraming() {
        val d = SlipDecoder()
        d.feed("CLIENT".toByteArray())
        assertEquals(6, d.partialLength)
        d.discardPartial()
        assertArrayEquals(b(1), d.feed(Slip.encode(b(1))).single())
        assertEquals(1L, d.stats.discarded)
    }

    @Test
    fun generatedRoundTripsWithRandomChunking() {
        val rnd = Random(42)
        repeat(300) { round ->
            val packets = List(rnd.nextInt(1, 8)) {
                val p = ByteArray(rnd.nextInt(1, 1500))
                rnd.nextBytes(p)
                // Bias towards the special bytes.
                for (i in p.indices) if (rnd.nextInt(6) == 0) p[i] = (if (rnd.nextBoolean()) 0xC0 else 0xDB).toByte()
                p
            }
            val wire = packets.fold(ByteArray(0)) { acc, p -> acc + Slip.encode(p, leadingEnd = rnd.nextBoolean()) }
            val d = SlipDecoder()
            val out = ArrayList<ByteArray>()
            var i = 0
            while (i < wire.size) {
                val n = minOf(wire.size - i, rnd.nextInt(1, 300))
                d.feed(wire, i, n) { out.add(it) }
                i += n
            }
            assertEquals("round $round", packets.size, out.size)
            packets.indices.forEach { assertArrayEquals("round $round frame $it", packets[it], out[it]) }
            // The encoded body never contains END.
            for (p in packets) { val e = Slip.encode(p); assertTrue(e.copyOfRange(1, e.size - 1).none { it == 0xC0.toByte() }) }
        }
    }
}
