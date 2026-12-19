package com.slp.pcf

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import kotlin.random.Random

/** Hand-made segments against the phone's stack (server side), checking RFC 9293 edge cases. */
class TcpTest {
    private val sent = ArrayList<TcpSegment>()
    private val stack = IpStack(IpAddr.PHONE, IpConfig(), Random(3)) { sent.add(TcpSegment.parse(Ipv4.parse(it))) }
    private var accepted: TcpConnection? = null
    private var now = 0L

    init { stack.listen(80) { accepted = it } }

    private fun seg(seq: Int, ack: Int, flags: Int, data: String = "", window: Int = 8192, mss: Int = -1) {
        val t = TcpSegment.build(IpAddr.UNIT, IpAddr.PHONE, 40000, 80, seq, ack, flags, window, mss, data.toByteArray())
        stack.onPacket(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.TCP, t, 1), now)
    }

    private fun last() = sent.last()

    /** Handshake with the given client ISN; returns the server's ISN + 1. */
    private fun open(isn: Int, window: Int = 8192, mss: Int = 536): Int {
        seg(isn, 0, TcpSegment.SYN, window = window, mss = mss)
        val synAck = last()
        assertEquals(TcpSegment.SYN or TcpSegment.ACK, synAck.flags)
        assertEquals(isn + 1, synAck.ackNum)
        assertEquals(1460, synAck.mss)
        seg(isn + 1, synAck.seq + 1, TcpSegment.ACK, window = window)
        assertEquals(TcpState.ESTABLISHED, accepted!!.state)
        return synAck.seq + 1
    }

    @Test
    fun outOfOrderDroppedAndReAckedThenOverlapTrimmed() {
        val s = open(1000)
        seg(1006, s, TcpSegment.ACK, "WORLD")          // gap: bytes 1001..1005 missing
        assertEquals(1001, last().ackNum)
        assertEquals(0, accepted!!.available)
        seg(1001, s, TcpSegment.ACK, "HELLO")
        assertEquals(1006, last().ackNum)
        seg(1003, s, TcpSegment.ACK, "LLOWORLD")         // retransmission overlapping 3 known bytes
        assertEquals(1011, last().ackNum)
        assertEquals("HELLOWORLD", String(accepted!!.read()))
    }

    @Test
    fun sequenceNumbersWrapAround() {
        val isn = -3                                     // 0xFFFFFFFD: data crosses 2^32
        val s = open(isn)
        seg(isn + 1, s, TcpSegment.ACK, "abcdefgh")
        assertEquals(isn + 9, last().ackNum)
        assertEquals("abcdefgh", String(accepted!!.read()))
        accepted!!.write("reply".toByteArray())
        assertEquals("reply", String(last().payload))
        seg(isn + 9, s + 5, TcpSegment.ACK)
        assertEquals(0, accepted!!.unacknowledged)
    }

    @Test
    fun duplicateSynGetsTheSynAckAgain() {
        seg(500, 0, TcpSegment.SYN, mss = 536)
        val first = last()
        seg(500, 0, TcpSegment.SYN, mss = 536)           // our SYN-ACK was lost
        assertEquals(first.seq, last().seq)
        assertEquals(TcpSegment.SYN or TcpSegment.ACK, last().flags)
        assertEquals(1L, stack.stats.accepted)
    }

    @Test
    fun rstOutsideTheWindowIsIgnoredInsideItCloses() {
        val s = open(2000)
        seg(2000 + 100_000, 0, TcpSegment.RST)
        assertEquals(TcpState.ESTABLISHED, accepted!!.state)
        seg(2001, 0, TcpSegment.RST)
        assertEquals(TcpState.CLOSED, accepted!!.state)
        assertEquals("reset", accepted!!.error)
        assertTrue(s != 0)
    }

    @Test
    fun ackForUnsentDataIsAnsweredNotTrusted() {
        val s = open(3000)
        accepted!!.write("x".toByteArray())
        seg(3001, s + 50, TcpSegment.ACK)
        assertEquals(1, accepted!!.unacknowledged)
    }

    @Test
    fun peerMssAndWindowLimitWhatWeSend() {
        val s = open(4000, window = 1000, mss = 300)
        accepted!!.write(ByteArray(2500) { 7 })
        val data = sent.filter { it.payload.isNotEmpty() }
        assertTrue(data.all { it.payload.size <= 300 })
        assertEquals(1000, data.sumOf { it.payload.size })   // only the advertised window is in flight
        seg(4001, s + 1000, TcpSegment.ACK, window = 1000)
        assertEquals(2000, sent.filter { it.payload.isNotEmpty() }.sumOf { it.payload.size })
    }

    @Test
    fun zeroWindowIsProbedAndRecovers() {
        val s = open(5000, window = 0)
        accepted!!.write("data".toByteArray())
        assertTrue(sent.none { it.payload.isNotEmpty() })
        now += 1000; stack.tick(now)
        val probe = last()
        assertEquals(1, probe.payload.size)               // persist probe
        seg(5001, s, TcpSegment.ACK, window = 100)        // window opens (probe not yet accepted)
        now += 2000; stack.tick(now)
        val all = sent.filter { it.payload.isNotEmpty() }.last()
        assertEquals("data", String(all.payload))
    }

    @Test
    fun retransmissionBacksOffAndAborts() {
        open(6000)
        accepted!!.write("lost".toByteArray())
        var t = 0L
        val times = ArrayList<Long>()
        var n = sent.size
        while (t < 200_000 && accepted!!.state != TcpState.CLOSED) {
            t += 10; now = t; stack.tick(now)
            if (sent.size > n) { if (sent.last().payload.isNotEmpty()) times += t; n = sent.size }
        }
        assertEquals("timeout", accepted!!.error)
        // 1 s initial RTO, doubling, capped at 30 s (RFC 6298 5.5).
        assertEquals(listOf(1000L, 3000L, 7000L, 15000L, 31000L, 61000L), times)
        assertEquals(1L, stack.stats.timeouts)
    }

    @Test
    fun passiveCloseAndFinRetransmission() {
        val s = open(7000)
        seg(7001, s, TcpSegment.ACK or TcpSegment.FIN, "bye")
        assertEquals(7005, last().ackNum)
        assertTrue(accepted!!.peerClosed)
        assertEquals(TcpState.CLOSE_WAIT, accepted!!.state)
        accepted!!.close()
        assertEquals(TcpSegment.FIN or TcpSegment.ACK, last().flags)
        assertEquals(TcpState.LAST_ACK, accepted!!.state)
        seg(7004, s, TcpSegment.ACK or TcpSegment.FIN)    // peer retransmits its FIN: re-ACK
        assertEquals(7005, last().ackNum)
        seg(7005, s + 1, TcpSegment.ACK)
        assertEquals(TcpState.CLOSED, accepted!!.state)
        assertNull(accepted!!.error)
        assertTrue(stack.connections.isEmpty())
    }

    @Test
    fun clientAndServerStacksTalk() {
        val a2b = ArrayList<ByteArray>(); val b2a = ArrayList<ByteArray>()
        val client = IpStack(IpAddr.UNIT, IpConfig(), Random(1)) { a2b.add(it) }
        val server = IpStack(IpAddr.PHONE, IpConfig(), Random(2)) { b2a.add(it) }
        var srv: TcpConnection? = null
        server.listen(80) { srv = it }
        val c = client.connect(IpAddr.PHONE, 80, 0)
        c.write(ByteArray(10_000) { it.toByte() })
        repeat(200) { t ->
            a2b.toList().also { a2b.clear() }.forEach { server.onPacket(it, t.toLong()) }
            b2a.toList().also { b2a.clear() }.forEach { client.onPacket(it, t.toLong()) }
        }
        assertArrayEquals(ByteArray(10_000) { it.toByte() }, srv!!.read())
        c.close()
        repeat(20) { t ->
            a2b.toList().also { a2b.clear() }.forEach { server.onPacket(it, 300L + t) }
            b2a.toList().also { b2a.clear() }.forEach { client.onPacket(it, 300L + t) }
        }
        assertTrue(srv!!.peerClosed)
        srv!!.close()
        repeat(20) { t ->
            a2b.toList().also { a2b.clear() }.forEach { server.onPacket(it, 400L + t) }
            b2a.toList().also { b2a.clear() }.forEach { client.onPacket(it, 400L + t) }
        }
        assertEquals(TcpState.TIME_WAIT, c.state)
        client.tick(10_000)
        assertEquals(TcpState.CLOSED, c.state)
        assertTrue(server.connections.isEmpty() && client.connections.isEmpty())
    }
}
