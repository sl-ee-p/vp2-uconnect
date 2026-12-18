package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.net.InetAddress
import java.net.Socket

/** Real sockets on 127.0.0.1: the HTTP binding of docs/20 section 4 and an end-to-end loopback session. */
class LoopbackHttpTest {
    private fun raw(port: Int, request: String): String =
        Socket(InetAddress.getByName("127.0.0.1"), port).use { s ->
            s.soTimeout = 3000
            s.getOutputStream().write(request.toByteArray(Charsets.ISO_8859_1))
            s.getInputStream().readBytes().toString(Charsets.UTF_8)
        }

    @Test
    fun httpBindingHeadersAndErrors() {
        val provider = MockRouteProvider().also { it.start(0) }
        val ep = NavLinkEndpoint(provider)
        val t = LoopbackHttpTransport(port = 0)
        t.start { pq -> ep.handle(pq, MonoClock.SYSTEM.nowMs()) }
        try {
            val port = t.boundPort
            val ok = raw(port, "GET /navlink/hello?min=1&max=1 HTTP/1.1\r\nHost: x\r\n\r\n")
            assertTrue(ok, ok.startsWith("HTTP/1.1 200 OK\r\n"))
            assertTrue(ok.contains("Content-Type: application/json; charset=utf-8\r\n"))
            assertTrue(ok.contains("Cache-Control: no-store\r\n"))
            val body = ok.substringAfter("\r\n\r\n")
            assertTrue(ok.contains("Content-Length: ${body.toByteArray().size}\r\n"))
            assertTrue(Protocol.parse(body.toByteArray()).ok)

            assertTrue(raw(port, "POST /navlink/hello HTTP/1.1\r\n\r\n").startsWith("HTTP/1.1 405"))
            assertTrue(raw(port, "GET /nope HTTP/1.1\r\n\r\n").startsWith("HTTP/1.1 404"))
            assertTrue(raw(port, "garbage\r\n\r\n").startsWith("HTTP/1.1 400"))
            assertTrue(raw(port, "GET /navlink/hello?" + "a".repeat(3000) + " HTTP/1.1\r\n\r\n").startsWith("HTTP/1.1 400"))
            assertTrue(raw(port, "GET /navlink/state?v=1&sid=00000000 HTTP/1.1\r\n\r\n").startsWith("HTTP/1.1 410"))
        } finally {
            t.stop()
        }
    }

    @Test
    fun endToEndLoopbackSessionWithVirtualUnit() {
        val provider = MockRouteProvider(speedup = 5.0).also { it.start(MonoClock.SYSTEM.nowMs()) }
        val e = CompanionEngine(provider)
        e.useTransport(TransportKind.LOOPBACK_HTTP, httpPort = 0)
        try {
            assertTrue(e.snapshot().connection.transportStatus.toString(), e.snapshot().connection.transportStatus is TransportStatus.Ready)
            val end = System.currentTimeMillis() + 4500
            while (System.currentTimeMillis() < end) { e.step(); Thread.sleep(20) }
            val s = e.snapshot()
            assertEquals(LinkState.Connected, s.unit!!.link)
            assertEquals(Freshness.Fresh, s.unit!!.freshness)
            assertEquals(RouteStatus.GUIDING, s.unit!!.state!!.status)
            assertTrue("accepted ${s.unitCounters!!.accepted}", s.unitCounters!!.accepted >= 3)
            assertEquals(0, s.unitCounters!!.invalid)
            assertTrue(s.connection.unitPresent)
            assertTrue(s.unit!!.lastRttMs in 0..500)
        } finally {
            e.shutdown()
        }
    }

    @Test
    fun portInUseIsReportedAndRetried() {
        val blocker = java.net.ServerSocket(0, 1, InetAddress.getByName("127.0.0.1"))
        try {
            val clock = FakeClock(0)
            val provider = MockRouteProvider().also { it.start(0) }
            val e = CompanionEngine(provider, clock)
            e.useTransport(TransportKind.LOOPBACK_HTTP, httpPort = blocker.localPort)
            assertTrue(e.snapshot().connection.transportStatus is TransportStatus.Failed)
            blocker.close()
            clock.t = 1500
            e.step(clock.t)
            val c = e.snapshot().connection
            assertEquals(1, c.restarts)
            assertTrue(c.transportStatus.toString(), c.transportStatus is TransportStatus.Ready)
            e.shutdown()
        } finally {
            if (!blocker.isClosed) blocker.close()
        }
    }
}
