package com.slp.pcf

import kotlin.random.Random
import org.junit.Assert
import org.junit.Test

private fun eq(expected: Any?, actual: Any?, msg: String = "") = Assert.assertEquals(msg, expected, actual)
private fun yes(c: Boolean, msg: String = "") = Assert.assertTrue(msg, c)
private fun no(c: Boolean, msg: String = "") = Assert.assertFalse(msg, c)

/** M4 guarded answering: the phone answers TCP 192.168.1.2 -> 192.168.1.1:80 and nothing else. */
class GuardedTest {
    private fun harness() = LinkHarness(phoneConfig = Guarded.config(), unitConfig = Vp2Config(sendDcc = false), navlink = null)

    private fun phoneSent(h: LinkHarness) = h.session.stats.bytesOut

    @Test fun answersAppPropertiesOnPort80() {
        val h = harness()
        h.runUntil(2000) { h.unit.state == Vp2LinkState.UP }
        val ex = h.unit.get("http://192.168.1.1/app/properties?gps=1", h.now)
        yes(h.runUntil(20_000) { ex.done }, "exchange finished")
        eq(200, ex.status)
        yes(ex.body!!.toString(Charsets.UTF_8).contains("<key>gps</key><value>NO_GPS</value>"))
        eq(0L, h.session.ip.stats.guardDrops)
        eq(0L, h.session.ip.stats.rstSent)
    }

    @Test fun benchRouteOnlyWhenGuarded() {
        val h = harness()
        h.runUntil(2000) { h.unit.state == Vp2LinkState.UP }
        val ex = h.unit.get("http://192.168.1.1/bench?n=50000", h.now)
        yes(h.runUntil(60_000) { ex.done }, "exchange finished")
        eq(200, ex.status)
        yes(ex.body!!.contentEquals(PcfRouter.benchBody(50000)), "pattern bytes")
        eq(0L, h.session.ip.stats.guardDrops)
        val big = h.unit.get("http://192.168.1.1/bench?n=${256 * 1024 + 1}", h.now)
        yes(h.runUntil(20_000) { big.done })
        eq(400, big.status)
        val plain = LinkHarness(phoneConfig = PcfConfig(), unitConfig = Vp2Config(sendDcc = false), navlink = null)
        plain.runUntil(2000) { plain.unit.state == Vp2LinkState.UP }
        val off = plain.unit.get("http://192.168.1.1/bench?n=10", plain.now)
        yes(plain.runUntil(20_000) { off.done })
        eq(404, off.status)
    }

    @Test fun neverAnswersSwl100() {
        val h = harness()
        h.runUntil(500) { false }
        val syn = TcpSegment.build(IpAddr.UNIT, Guarded.SWL, 49155, 50001, 1234, 0, TcpSegment.SYN, 8192, 536, ByteArray(0))
        h.unit.injectPacket(Ipv4.build(IpAddr.UNIT, Guarded.SWL, Ipv4.TCP, syn, 7))
        h.runUntil(5000) { false }
        eq(0L, phoneSent(h), "nothing sent for a SYN to .100:50001")
        eq(1L, h.session.ip.stats.neverAnswer)
    }

    @Test fun silentOnOtherPortsPingAndForeignSources() {
        val h = harness()
        h.runUntil(500) { false }
        val syn81 = TcpSegment.build(IpAddr.UNIT, IpAddr.PHONE, 49156, 81, 99, 0, TcpSegment.SYN, 8192, 536, ByteArray(0))
        h.unit.injectPacket(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.TCP, syn81, 8))
        val foreign = IpAddr.parse("192.168.1.5")
        val syn80 = TcpSegment.build(foreign, IpAddr.PHONE, 49157, 80, 5, 0, TcpSegment.SYN, 8192, 536, ByteArray(0))
        h.unit.injectPacket(Ipv4.build(foreign, IpAddr.PHONE, Ipv4.TCP, syn80, 9))
        val echo = ByteArray(8).also { it[0] = 8 }
        echo.put16(2, Checksum.of(echo))
        h.unit.injectPacket(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.ICMP, echo, 10))
        h.runUntil(5000) { false }
        eq(0L, phoneSent(h), "no RST, no SYN-ACK, no echo reply")
        eq(0L, h.session.ip.stats.rstSent)
        eq(2L, h.session.ip.stats.silentDrops)
    }

    @Test fun noDccAnswer() {
        val h = harness()
        h.unit.injectLinkBytes("CLIENT".toByteArray())
        h.runUntil(2000) { false }
        eq(0L, h.session.stats.dccAnswered)
        eq(0L, phoneSent(h))
    }

    @Test fun outputFilter() {
        val tcpFrom80 = TcpSegment.build(IpAddr.PHONE, IpAddr.UNIT, 80, 49163, 1, 1, TcpSegment.ACK, 8192, -1, ByteArray(0))
        val tcpFrom81 = TcpSegment.build(IpAddr.PHONE, IpAddr.UNIT, 81, 49163, 1, 1, TcpSegment.ACK, 8192, -1, ByteArray(0))
        yes(Guarded.outputAllowed(IpAddr.UNIT, Ipv4.TCP, tcpFrom80))
        no(Guarded.outputAllowed(IpAddr.UNIT, Ipv4.TCP, tcpFrom81))
        no(Guarded.outputAllowed(Guarded.SWL, Ipv4.TCP, tcpFrom80))
        no(Guarded.outputAllowed(IpAddr.UNIT, Ipv4.ICMP, ByteArray(8)))
    }

    @Test fun limitsNeedAnAllowlist() {
        try { GuardedLimits(); Assert.fail("accepted limits without peers") } catch (e: IllegalArgumentException) { }
    }

    @Test fun answererRejectsPeersNotAllowed() {
        val lines = java.util.Collections.synchronizedList(ArrayList<String>())
        val acceptor = PipeAcceptor()
        val g = PcfGuardedAnswerer(acceptor, { lines += it }, GuardedLimits(holdMs = 1000, maxLinks = 1, maxListenMs = 3000, allowedPeers = setOf("AA:BB:CC:DD:EE:01")))
        g.start()
        val (unitEnd, phoneEnd) = PipeLink.pair()
        acceptor.offer(phoneEnd)
        unitEnd.write(Slip.encode(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.TCP,
            TcpSegment.build(IpAddr.UNIT, IpAddr.PHONE, 49163, 80, 1, 0, TcpSegment.SYN, 8192, 536, ByteArray(0)), 1)))
        val end = System.nanoTime() / 1_000_000 + 6000
        while (g.state != GuardedState.FINISHED && System.nanoTime() / 1_000_000 < end) Thread.sleep(20)
        yes(lines.any { "REJECT" in it }, lines.joinToString("\n"))
        yes(unitEnd.read(ByteArray(64), 0) <= 0, "nothing sent to a rejected peer (closed)")
        eq(0L, g.snapshot().bytesOut)
    }

    @Test fun answererServesNavlinkWhenGiven() {
        val lines = java.util.Collections.synchronizedList(ArrayList<String>())
        val acceptor = PipeAcceptor()
        val nav = PcfRouteHandler { pq -> PcfReply(200, "application/json", "{\"nav\":\"$pq\"}".toByteArray()) }
        val g = PcfGuardedAnswerer(acceptor, { lines += it }, GuardedLimits(holdMs = 3000, maxLinks = 1, maxListenMs = 20_000, allowedPeers = setOf("PIPE:PHONE")), navlink = nav)
        g.start()
        val (unitEnd, phoneEnd) = PipeLink.pair()
        acceptor.offer(phoneEnd)
        val unit = VirtualVp2(Vp2Config(sendDcc = false), Random(7))
        val t0 = System.nanoTime() / 1_000_000
        unit.attach(unitEnd, 0)
        val ex = unit.get("http://192.168.1.1/navlink/hello?min=1&max=1", 0)
        while (!ex.done && System.nanoTime() / 1_000_000 - t0 < 10_000) { unit.step(System.nanoTime() / 1_000_000 - t0); Thread.sleep(2) }
        eq(200, ex.status)
        yes(ex.body!!.toString(Charsets.UTF_8).contains("/navlink/hello?min=1&max=1"))
        g.stop()
        yes(lines.first().contains("navlink=on"), lines.first())
        yes(lines.any { it.contains("HTTP #1 GET http://192.168.1.1/navlink/hello?min=1&max=1 -> 200") }, lines.joinToString("\n"))
        yes(lines.last().contains("guardDrops=0"), lines.last())
    }

    @Test fun answererRefusesUnguardedConfig() {
        try { PcfGuardedAnswerer(PipeAcceptor(), { }, GuardedLimits(allowedPeers = setOf("X")), config = PcfConfig()); Assert.fail("accepted an unguarded config") } catch (e: IllegalArgumentException) { }
    }

    @Test fun answererLogsExchangeAndFinishes() {
        val lines = ArrayList<String>()
        val acceptor = PipeAcceptor()
        val g = PcfGuardedAnswerer(acceptor, { lines += it }, GuardedLimits(holdMs = 3000, maxLinks = 1, maxListenMs = 20_000, allowedPeers = setOf("PIPE:PHONE")))
        yes(g.start())
        val (unitEnd, phoneEnd) = PipeLink.pair()
        acceptor.offer(phoneEnd)
        val unit = VirtualVp2(Vp2Config(sendDcc = false), Random(5))
        val t0 = System.nanoTime() / 1_000_000
        unit.attach(unitEnd, 0)
        val ex = unit.get("http://192.168.1.1/app/properties?gps=1", 0)
        while (!ex.done && System.nanoTime() / 1_000_000 - t0 < 10_000) { unit.step(System.nanoTime() / 1_000_000 - t0); Thread.sleep(2) }
        eq(200, ex.status)
        val end = System.nanoTime() / 1_000_000 + 10_000
        while (g.state != GuardedState.FINISHED && System.nanoTime() / 1_000_000 < end) Thread.sleep(20)
        eq(GuardedState.FINISHED, g.state)
        yes(lines.any { it.contains("HTTP #1 GET http://192.168.1.1/app/properties?gps=1 -> 200") }, "n=${lines.size} snap=${g.snapshot()}\n" + lines.joinToString("\n"))
        yes(lines.any { it.contains("OUT #1 tcp 192.168.1.1:80>192.168.1.2:") }, "n=${lines.size} snap=${g.snapshot()}\n" + lines.joinToString("\n"))
        yes(lines.last().contains("FINISH") && lines.last().contains("guardDrops=0"), "n=${lines.size} snap=${g.snapshot()}\n" + lines.joinToString("\n"))
    }
}

