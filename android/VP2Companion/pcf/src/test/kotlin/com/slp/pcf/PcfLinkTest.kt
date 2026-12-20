package com.slp.pcf

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class PcfLinkTest {
    private val nav = "http://192.168.1.1/navlink/"
    private fun up(h: LinkHarness = LinkHarness()) = h.upOrFail()

    // ------------------------------------------------------------------ link and DCC

    @Test
    fun dccAnsweredThenIpComesUp() {
        val h = up()
        assertEquals(Vp2LinkState.UP, h.unit.state)
        assertEquals(1L, h.session.stats.dccAnswered)
        // The DCC text never reaches IP as a packet.
        assertEquals(0L, h.session.ip.stats.badPackets)
        assertEquals(1L, h.session.slip.stats.discarded)
    }

    @Test
    fun unitWithoutDccWorksAgainstAnsweringPhone() {
        val h = up(LinkHarness(unitConfig = Vp2Config(sendDcc = false)))
        assertEquals(200, h.fetch(nav + "x").status)
        assertEquals(0L, h.session.stats.dccAnswered)
    }

    @Test
    fun silentPhoneMakesDccFailAfterRetries() {
        val h = LinkHarness(phoneConfig = PcfConfig(dccMode = DccMode.OFF))
        h.run(15_000)
        assertEquals(Vp2LinkState.DCC_FAILED, h.unit.state)
        assertEquals(3L, h.unit.stats.dccAttempts)
    }

    @Test
    fun repeatedDccRequestsAreEachAnswered() {
        val h = LinkHarness(unitConfig = Vp2Config(dccTimeoutMs = 100))
        h.phoneEnd.faults.dropEvery = 1                      // first two answers lost on the way back
        h.run(150)                                           // answers at ~10 ms and ~120 ms are dropped
        h.phoneEnd.faults.dropEvery = 0
        h.upOrFail()
        assertEquals(Vp2LinkState.UP, h.unit.state)
        assertEquals(3L, h.session.stats.dccAnswered)
    }

    @Test
    fun customDccStrings() {
        val h = up(LinkHarness(PcfConfig(dccRequest = "HELLO", dccResponse = "OLLEH"), Vp2Config(dccRequest = "HELLO", dccResponse = "OLLEH")))
        assertEquals(200, h.fetch(nav + "x").status)
    }

    // ------------------------------------------------------------------ PCF HTTP contract

    @Test
    fun appPropertiesInAbsoluteFormParsesTheHostWay() {
        val h = up()
        val ex = h.fetch(VirtualVp2.PROPERTIES_URL)
        assertEquals(200, ex.status)
        assertEquals("application/xml", ex.headers["content-type"])
        assertNull("no x-pcf-code by default", ex.headers["x-pcf-code"])
        val p = VirtualVp2.parsePropertiesXml(ex.body!!)!!
        assertEquals(listOf("network_type", "access_token", "expiration_date", "current_date", "user_name", "fiat_id", "environment", "force_refresh"), p.keys.toList())
        assertEquals("6", p["network_type"])
        assertEquals("0", p["expiration_date"])
        assertEquals("PROD", p["environment"])
        assertEquals(1L, h.router.stats.absoluteForm)
    }

    @Test
    fun gpsAndLockQueries() {
        val h = up()
        assertEquals(mapOf("gps" to "NO_GPS"), VirtualVp2.parsePropertiesXml(h.fetch("http://192.168.1.1/app/properties?gps=1").body!!))
        assertEquals(mapOf("lock_superapp" to "1"), VirtualVp2.parsePropertiesXml(h.fetch("http://192.168.1.1/app/properties?lock_superapp=1").body!!))
        assertEquals("a<b&c", VirtualVp2.parsePropertiesXml(h.fetch("http://192.168.1.1/app/properties?k=a%3Cb%26c").body!!)!!["k"])
    }

    @Test
    fun repeatedPollsReuseOneKeepAliveConnection() {
        val h = up()
        repeat(20) { assertEquals(200, h.fetch(VirtualVp2.PROPERTIES_URL).status) }
        assertEquals(1L, h.session.ip.stats.accepted)
        assertEquals(20L, h.router.stats.properties)
    }

    @Test
    fun hostPollLoopTimings() {
        val h = up(LinkHarness(unitConfig = Vp2Config(hostPoll = true)))
        h.run(181_000)
        assertEquals(4L, h.unit.stats.hostPollOk)              // t = 0, 60, 120, 180 s
        assertEquals(0L, h.unit.stats.hostPollFail)
        assertEquals("6", h.unit.stats.lastProperties["network_type"])
    }

    @Test
    fun aclCodesCannotBeConfigured() {
        for (c in listOf("302", "303", "304", "909")) {
            val e = runCatching { PcfConfig(propertiesPcfCode = c) }.exceptionOrNull()
            assertTrue(c, e is IllegalArgumentException)
            assertTrue(c, runCatching { PcfConfig(refusalPcfCode = c) }.isFailure)
        }
        assertTrue(runCatching { PcfConfig(refusalStatus = 403) }.isFailure)
    }

    @Test
    fun configuredPcfCodesAreSent() {
        val h = up(LinkHarness(PcfConfig(propertiesPcfCode = "200", refusalPcfCode = "500")))
        assertEquals("200", h.fetch(VirtualVp2.PROPERTIES_URL).headers["x-pcf-code"])
        assertEquals("500", h.fetch("http://example.com/").headers["x-pcf-code"])
    }

    @Test
    fun httpsUpstreamIsRefusedWithoutInventedCode() {
        val h = up()
        val ex = h.fetch("https://uconnect.mobility-managed.com/subscription?x=1")
        assertEquals(502, ex.status)
        assertNull(ex.headers["x-pcf-code"])
        assertEquals(1L, h.router.stats.sslFlag)
        assertEquals("uconnect.mobility-managed.com", h.router.stats.lastRefused)
        // The link and the connection stay usable.
        assertEquals(200, h.fetch(nav + "x").status)
    }

    @Test
    fun navlinkGetsOriginFormAndUnknownPathsAre404() {
        val h = up()
        val ex = h.fetch(nav + "state?v=1&sid=abc")
        assertEquals(200, ex.status)
        assertEquals("{\"echo\":\"/navlink/state?v=1&sid=abc\"}", String(ex.body!!))
        assertEquals("no-store", ex.headers["cache-control"])
        assertEquals(404, h.fetch("http://192.168.1.1/other").status)
        assertEquals(200, h.fetch("http://192.168.1.1:80/navlink/x").status)
        assertEquals(502, h.fetch("http://192.168.1.1:8080/navlink/x").status)
    }

    @Test
    fun malformedRequestsGetErrorsAndTheLinkSurvives() {
        val h = up()
        val cases = mapOf(
            "garbage\r\n\r\n" to 400,
            "GET /navlink/x\r\n\r\n" to 400,
            "GET http://192.168.1.1/navlink/x HTTP/2.0\r\n\r\n" to 505,
            "GET ftp://192.168.1.1/x HTTP/1.1\r\nHost: a\r\n\r\n" to 400,
            "GET http://user@192.168.1.1/x HTTP/1.1\r\n\r\n" to 400,
            "GET * HTTP/1.1\r\n\r\n" to 400,
            "GET /navlink/x HTTP/1.1\r\n folded\r\n\r\n" to 400,
            "GET /navlink/x HTTP/1.1\r\nBad Header: x\r\n\r\n" to 400,
            "GET /navlink/x HTTP/1.1\r\nNoColon\r\n\r\n" to 400,
            "GET /navlink/x HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n" to 501,
            "GET /navlink/x HTTP/1.1\r\nContent-Length: 1\r\nContent-Length: 2\r\n\r\nab" to 400,
            "GET /navlink/x HTTP/1.1\r\nContent-Length: 999999\r\n\r\n" to 413,
            "GET /${"a".repeat(3000)} HTTP/1.1\r\n\r\n" to 414,
            "GET /x HTTP/1.1\r\nX: ${"a".repeat(9000)}\r\n\r\n" to 431,
            "POST http://192.168.1.1/app/properties HTTP/1.1\r\nContent-Length: 3\r\n\r\nabc" to 405,
            "CONNECT 192.168.1.1:443 HTTP/1.1\r\n\r\n" to 400,
        )
        for ((req, status) in cases) assertEquals(req.take(40), status, h.raw(req.toByteArray()).status)
        assertEquals(200, h.fetch(nav + "x").status)
        assertEquals(Vp2LinkState.UP, h.unit.state)
    }

    @Test
    fun originFormWithForeignHostIsRemote() {
        assertTrue(Target.of("/x", "example.com", "192.168.1.1", 80) is Target.Remote)
        assertTrue(Target.of("/x", null, "192.168.1.1", 80) is Target.Local)
        assertTrue(Target.of("/x", "192.168.1.1:80", "192.168.1.1", 80) is Target.Local)
        val t = Target.of("HTTP://192.168.1.1?a=b", null, "192.168.1.1", 80) as Target.Local
        assertEquals("/?a=b", t.pathAndQuery)
        assertTrue(Target.of("http://192.168.1.1/x#f", null, "192.168.1.1", 80) is Target.Invalid)
    }

    @Test
    fun pipelinedRequestsAnsweredInOrder() {
        val h = up()
        val two = "GET ${nav}a HTTP/1.1\r\nHost: 192.168.1.1\r\n\r\nGET ${nav}b HTTP/1.1\r\nHost: 192.168.1.1\r\n\r\n"
        val ex = h.raw(two.toByteArray())
        assertEquals(200, ex.status)
        assertTrue(String(ex.body!!).contains("/navlink/a"))
        h.run(200)
        assertEquals(2L, h.router.stats.navlink)
    }

    @Test
    fun connectionCloseIsHonoured() {
        val h = up()
        val ex = h.raw("GET ${nav}a HTTP/1.1\r\nConnection: close\r\n\r\n".toByteArray())
        assertEquals("close", ex.headers["connection"])
        h.run(3000)
        assertEquals(0, h.session.openHttpConnections)
        assertEquals(200, h.fetch(nav + "b").status)
        assertEquals(2L, h.session.ip.stats.accepted)
    }

    // ------------------------------------------------------------------ IP level

    @Test
    fun icmpEchoWrongDestinationOtherProtocolsAndClosedPorts() {
        val h = up()
        val echo = byteArrayOf(8, 0, 0, 0, 0x12, 0x34, 0, 1, 'h'.code.toByte(), 'i'.code.toByte())
        echo.put16(2, Checksum.of(echo))
        h.unit.injectPacket(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.ICMP, echo, 7))
        h.unit.injectPacket(Ipv4.build(IpAddr.UNIT, IpAddr.parse("8.8.8.8"), Ipv4.ICMP, echo, 8))
        h.unit.injectPacket(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.UDP, ByteArray(12), 9))
        h.run(200)
        val s = h.session.ip.stats
        assertEquals(1L, s.icmpEchoes)
        assertEquals(1L, s.wrongDst)
        assertEquals(1L, s.otherProtocol)
        // A connection to a closed port is reset.
        val ex = h.fetch("http://192.168.1.1/x").let { h.unit.ipStats!! }
        assertTrue(ex.packetsIn > 0)
        val tcp = TcpSegment.build(IpAddr.UNIT, IpAddr.PHONE, 40000, 81, 1, 0, TcpSegment.SYN, 1000, 536, ByteArray(0))
        h.unit.injectPacket(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.TCP, tcp, 10))
        h.run(100)
        assertEquals(1L, s.rstSent)
    }

    @Test
    fun badChecksumsAndFragmentsAreDropped() {
        val h = up()
        val ok = Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.UDP, ByteArray(8), 1)
        val badIp = ok.copyOf().also { it[8] = 1 }                 // TTL changed, checksum stale
        val frag = Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.UDP, ByteArray(8), 2).also { it.put16(6, 0x2000); it.put16(10, 0); it.put16(10, Checksum.of(it, 0, 20)) }
        val tcp = TcpSegment.build(IpAddr.UNIT, IpAddr.PHONE, 40000, 80, 1, 0, TcpSegment.SYN, 1000, 536, ByteArray(0)).also { it[16] = (it[16] + 1).toByte() }
        for (p in listOf(badIp, frag, Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.TCP, tcp, 3), byteArrayOf(0x45, 0), byteArrayOf(0x60) + ByteArray(39))) h.unit.injectPacket(p)
        h.run(100)
        val s = h.session.ip.stats
        assertEquals(3L, s.badPackets)
        assertEquals(1L, s.fragments)
        assertEquals(1L, s.badTcp)
        assertEquals(200, h.fetch(nav + "x").status)
    }

    @Test
    fun partialAndMalformedSlipOnTheWire() {
        val h = up()
        h.phoneReadChunk = 3                                        // every frame arrives in tiny pieces
        assertEquals(200, h.fetch(nav + "a").status)
        h.unit.injectLinkBytes(byteArrayOf(0x41, 0xDB.toByte(), 0x42, 0xC0.toByte()))   // bad escape
        h.unit.injectLinkBytes(ByteArray(5000) { 0x11 } + byteArrayOf(0xC0.toByte()))   // oversized
        h.unit.injectLinkBytes(byteArrayOf(0xC0.toByte(), 0xC0.toByte()))               // empty
        h.unit.injectLinkBytes(byteArrayOf(1, 2, 3, 0xC0.toByte()))                     // not IPv4
        h.run(100)
        val s = h.session.slip.stats
        assertEquals(1L, s.badEscapes)
        assertEquals(1L, s.oversized)
        assertTrue(s.emptyFrames >= 2)
        assertEquals(200, h.fetch(nav + "b").status)
    }

    // ------------------------------------------------------------------ TCP behaviour under faults

    @Test
    fun packetLossIsRecoveredByRetransmission() {
        val h = up()
        h.unitEnd.faults.dropEvery = 4
        h.phoneEnd.faults.dropEvery = 5
        var ok = 0
        repeat(30) { if (h.fetch(nav + "s$it").status == 200) ok++ }
        assertEquals(30, ok)
        assertTrue(h.session.ip.stats.retransmissions + h.unit.ipStats!!.retransmissions > 0)
    }

    @Test
    fun corruptionIsDroppedByChecksumsAndRecovered() {
        val h = up()
        h.unitEnd.faults.corruptEvery = 3
        h.phoneEnd.faults.corruptEvery = 4
        repeat(20) { assertEquals(200, h.fetch(nav + "c$it").status) }
        assertTrue(h.session.ip.stats.badPackets + h.session.ip.stats.badTcp + h.session.slip.stats.dropped > 0)
    }

    @Test
    fun delayedResponsesAndRequestTimeout() {
        val h = up()
        h.phoneEnd.faults.latencyMs = 1500                          // handshake + reply > the NavLink client's 2.5 s
        val slow = h.fetch(nav + "slow", timeoutMs = 2500)
        assertEquals("timeout", slow.error)
        h.phoneEnd.faults.latencyMs = 300
        assertEquals(200, h.fetch(nav + "ok", timeoutMs = 2500).status)
        h.phoneEnd.faults.latencyMs = 0
        // A blackholed phone makes the host's 15 s timeout fire.
        h.phoneEnd.faults.blackhole = true
        val ex = h.fetch(VirtualVp2.PROPERTIES_URL)
        assertEquals("timeout", ex.error)
        assertTrue(ex.finishedMs - ex.startedMs in 15_000..15_100)
    }

    @Test
    fun deadPeerTimesOutTcpAndFreesTheConnection() {
        val h = up()
        assertEquals(200, h.fetch(nav + "a").status)
        h.unitEnd.faults.blackhole = true
        h.phoneEnd.faults.blackhole = true
        h.fetch(nav + "b", timeoutMs = 120_000, limitMs = 130_000)
        assertTrue(h.unit.ipStats!!.timeouts >= 1)
    }

    @Test
    fun cutAndRedialKeepsWorkingAndStartsAFreshLinkSession() {
        val h = up()
        assertEquals(200, h.fetch(nav + "a").status)
        h.cut()
        h.step()
        assertEquals(Vp2LinkState.DOWN, h.unit.state)
        assertEquals("link down", h.fetch(nav + "b").error)
        h.connect()
        h.upOrFail()
        assertEquals(200, h.fetch(nav + "c").status)
        assertEquals(2, h.sessions.size)
        assertEquals(1L, h.session.stats.dccAnswered)
    }

    @Test
    fun smallPeerWindowAndMssAreRespected() {
        val big = ByteArray(20_000) { (it % 251).toByte() }
        val h = up(LinkHarness(unitConfig = Vp2Config(ip = IpConfig(tcp = TcpConfig(mss = 100, receiveBuffer = 300))),
            navlink = { PcfReply(200, "application/octet-stream", big) }))
        h.phoneEnd.faults.latencyMs = 30
        val ex = h.fetch(nav + "big")
        assertEquals(200, ex.status)
        assertArrayEquals(big, ex.body)
    }

    @Test
    fun connectionTableLimitRefusesExtraSyns() {
        val h = up(LinkHarness(PcfConfig(ip = IpConfig(tcp = TcpConfig(maxConnections = 2))), Vp2Config(maxConnections = 4)))
        val ex = (1..4).map { h.unit.get(nav + "p$it", h.now) }
        h.runUntil { ex.all { it.done } }
        assertTrue(h.session.ip.stats.refused >= 1)
        assertTrue(ex.count { it.status == 200 } >= 2)
    }

    @Test
    fun keepBadEscapeOption() {
        val h = up(LinkHarness(PcfConfig(badEscape = BadEscapePolicy.KEEP_BYTE)))
        assertEquals(200, h.fetch(nav + "x").status)
        assertFalse(h.session.slip.badEscape == BadEscapePolicy.DROP_FRAME)
    }

    @Test
    fun withDccChangesOnlyTheDccMode() {
        val c = PcfConfig(httpPort = 8080, dccRequest = "X", dccResponse = "Y", gpsAnswer = "G", refusalStatus = 503,
            refusalPcfCode = "7", slipMaxFrame = 777)
        val off = c.withDcc(DccMode.OFF)
        org.junit.Assert.assertEquals(DccMode.OFF, off.dccMode)
        org.junit.Assert.assertSame(c, c.withDcc(c.dccMode))
        org.junit.Assert.assertEquals(listOf(8080, "X", "Y", "G", 503, "7", 777, c.properties, c.ip, c.badEscape, c.phoneAddr),
            listOf(off.httpPort, off.dccRequest, off.dccResponse, off.gpsAnswer, off.refusalStatus, off.refusalPcfCode,
                off.slipMaxFrame, off.properties, off.ip, off.badEscape, off.phoneAddr))
    }
}
