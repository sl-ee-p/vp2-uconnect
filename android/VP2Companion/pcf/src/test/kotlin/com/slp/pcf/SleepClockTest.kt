package com.slp.pcf

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.util.Collections
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger
import java.util.concurrent.atomic.AtomicLong
import kotlin.random.Random

/**
 * Verifies that :pcf link, TCP, service, and observer timeouts use the injected monotonic clock
 * (SystemClock.elapsedRealtime() on Android) and fire accurately across simulated deep-sleep jumps
 * where System.nanoTime() would have frozen (docs/42 §10).
 */
class SleepClockTest {
    private fun waitFor(timeoutMs: Long = 5000, cond: () -> Boolean) {
        val end = System.currentTimeMillis() + timeoutMs
        while (!cond()) {
            assertTrue("timed out waiting for condition", System.currentTimeMillis() < end)
            Thread.sleep(5)
        }
    }

    @Test
    fun pipeLinkReadHonorsInjectedClockAcrossDeepSleepJump() {
        val clock = AtomicLong(1_000L)
        val (unitEnd, phoneEnd) = PipeLink.pair(clock::get)
        val buf = ByteArray(64)

        // Zero-timeout poll never blocks even when clock is stationary.
        assertEquals(0, phoneEnd.read(buf, 0))

        // Delayed packet becomes visible as soon as the injected clock jumps across deep sleep.
        unitEnd.faults.latencyMs = 5_000
        unitEnd.write("hello".toByteArray())
        clock.set(5_999L)
        assertEquals(0, phoneEnd.read(buf, 0))
        clock.set(60_000L)
        val n = phoneEnd.read(buf, 0)
        assertEquals("hello", String(buf, 0, n))

        // Blocking read(timeoutMs = 10_000) returns immediately when the injected clock jumps +60 s,
        // without waiting 10 s of real wall time (proving PipeLink.read does not use System.nanoTime()).
        val started = CountDownLatch(1)
        val finished = CountDownLatch(1)
        val result = AtomicInteger(-99)
        val t0Wall = System.currentTimeMillis()
        val reader = Thread({
            started.countDown()
            result.set(phoneEnd.read(buf, 10_000))
            finished.countDown()
        }, "sleep-pipe-read").apply { isDaemon = true; start() }
        assertTrue(started.await(2, TimeUnit.SECONDS))
        Thread.sleep(20)
        assertEquals("read should still be waiting before sleep jump", 1L, finished.count)
        clock.addAndGet(60_000L)
        assertTrue("read should return immediately after sleep jump", finished.await(2, TimeUnit.SECONDS))
        reader.join(1000)
        assertEquals(0, result.get())
        assertTrue("finished in ${System.currentTimeMillis() - t0Wall} ms", System.currentTimeMillis() - t0Wall < 2000)
        unitEnd.close()
    }

    @Test
    fun tcpRetransmissionTimeoutAndTimeWaitExpireAcrossDeepSleep() {
        val sent = ArrayList<TcpSegment>()
        val stack = IpStack(IpAddr.PHONE, IpConfig(), Random(3)) { sent.add(TcpSegment.parse(Ipv4.parse(it))) }
        var accepted: TcpConnection? = null
        stack.listen(80) { accepted = it }

        var now = 10_000L
        fun seg(seq: Int, ack: Int, flags: Int, data: String = "") {
            val t = TcpSegment.build(IpAddr.UNIT, IpAddr.PHONE, 41000, 80, seq, ack, flags, 8192, 536, data.toByteArray())
            stack.onPacket(Ipv4.build(IpAddr.UNIT, IpAddr.PHONE, Ipv4.TCP, t, 1), now)
        }

        // Complete 3-way handshake and send data that will never be ACKed.
        seg(1000, 0, TcpSegment.SYN)
        val synAck = sent.last()
        seg(1001, synAck.seq + 1, TcpSegment.ACK)
        val conn = accepted!!
        assertEquals(TcpState.ESTABLISHED, conn.state)
        conn.write("payload".toByteArray())
        val initialSent = sent.size

        // Simulate deep-sleep jumps past each RTO (up to rtoMaxMs = 30 s) until maxRetries (6) aborts.
        var jumps = 0
        while (conn.state != TcpState.CLOSED && jumps < 10) {
            now += 35_000L
            stack.tick(now)
            jumps++
        }
        assertEquals(TcpState.CLOSED, conn.state)
        assertEquals("timeout", conn.error)
        assertEquals(1L, stack.stats.timeouts)
        assertEquals(6L, stack.stats.retransmissions)
        assertEquals(7, jumps)
        assertTrue("retransmissions emitted", sent.size > initialSent + 5)
        assertTrue(stack.connections.isEmpty())

        // TIME_WAIT expiry across a single deep-sleep jump.
        val a2b = ArrayList<ByteArray>()
        val b2a = ArrayList<ByteArray>()
        val client = IpStack(IpAddr.UNIT, IpConfig(), Random(1)) { a2b.add(it) }
        val server = IpStack(IpAddr.PHONE, IpConfig(), Random(2)) { b2a.add(it) }
        var srv: TcpConnection? = null
        server.listen(80) { srv = it }
        var t = 1_000L
        val c = client.connect(IpAddr.PHONE, 80, t)
        fun pump(rounds: Int) = repeat(rounds) {
            t += 10
            a2b.toList().also { a2b.clear() }.forEach { server.onPacket(it, t) }
            b2a.toList().also { b2a.clear() }.forEach { client.onPacket(it, t) }
        }
        pump(10)
        c.close(); pump(10)
        srv!!.close(); pump(10)
        assertEquals(TcpState.TIME_WAIT, c.state)

        // Single 60 s deep-sleep jump immediately clears TIME_WAIT (2 s default).
        t += 60_000L
        client.tick(t)
        assertEquals(TcpState.CLOSED, c.state)
        assertTrue(client.connections.isEmpty())
    }

    @Test
    fun pcfLinkServiceDrivesTcpTimeoutsAcrossSimulatedDeepSleep() {
        val clock = AtomicLong(1_000L)
        val acceptor = PipeAcceptor()
        val config = PcfConfig()
        val router = PcfRouter(config) { PcfReply(200, "application/json", "{\"ok\":true}".toByteArray()) }
        val service = PcfLinkService(acceptor, config, router, clock = clock::get, tickMs = 5)
        service.start()
        val vp2 = VirtualVp2(Vp2Config(hostPoll = false), Random(7))
        val wallStart = System.currentTimeMillis()
        try {
            val (unitEnd, phoneEnd) = PipeLink.pair(clock::get)
            acceptor.offer(phoneEnd)
            vp2.attach(unitEnd, clock.get())
            waitFor {
                clock.addAndGet(10)
                vp2.step(clock.get())
                vp2.state == Vp2LinkState.UP
            }

            // Hard Rule #6 check: non-192.168.1.1:80 target (including 192.168.1.100:50001) is refused.
            val refused = vp2.get("http://192.168.1.100:50001/probe", clock.get())
            waitFor { clock.addAndGet(10); vp2.step(clock.get()); refused.done }
            assertEquals(502, refused.status)
            assertEquals(1L, router.stats.refused)

            // Allowed target succeeds on the keep-alive TCP connection.
            val ok = vp2.get("http://192.168.1.1/app/properties?gps=1", clock.get())
            waitFor { clock.addAndGet(10); vp2.step(clock.get()); ok.done }
            assertEquals(200, ok.status)
            assertEquals(1, service.snapshot().openHttp)

            // Blackhole phone -> unit replies so the server's HTTP response goes unacknowledged.
            phoneEnd.faults.blackhole = true
            vp2.get("http://192.168.1.1/navlink/ping", clock.get(), timeoutMs = 600_000L)
            waitFor {
                clock.addAndGet(10)
                vp2.step(clock.get())
                router.stats.navlink == 1L
            }

            // Simulate deep-sleep jumps (>30 s max RTO each); PcfLinkService must advance TCP timers
            // from the injected clock and abort the dead connection without waiting real minutes.
            repeat(8) {
                if (service.snapshot().openHttp == 0) return@repeat
                val beforeIp = service.snapshot().ip
                clock.addAndGet(35_000L)
                waitFor(2000) {
                    clock.addAndGet(5L) // post-wakeup tick advances PipeLink.read(tickMs=5) if jump raced with entry
                    val s = service.snapshot()
                    s.openHttp == 0 || s.ip != beforeIp
                }
            }

            val snap = service.snapshot()
            assertEquals("dead TCP/HTTP connection should be closed", 0, snap.openHttp)
            assertTrue("TCP timeout counter should increment: ${snap.ip}", snap.ip.contains("tmo=1"))
            assertTrue("completed far faster than simulated sleep (${System.currentTimeMillis() - wallStart} ms)",
                System.currentTimeMillis() - wallStart < 4000)
        } finally {
            service.stop()
            vp2.detach("done", clock.get())
        }
    }

    @Test
    fun pcfObserverHoldAndListenLimitsFireAcrossDeepSleepJump() {
        // 1) CAR 3-minute hold limit fires immediately after a simulated 180 s deep sleep.
        val clock = AtomicLong(1_000L)
        val acc = PipeAcceptor()
        val lines = Collections.synchronizedList(mutableListOf<String>())
        val o = PcfObserver(acc, { lines.add(it) }, ObserveLimits.CAR, clock = clock::get, wallClock = { 1_700_000_000_000L })
        val wallStart = System.currentTimeMillis()
        assertTrue(o.start())
        try {
            val (unit, phone) = PipeLink.pair(clock::get)
            acc.offer(phone)
            waitFor { o.state == ObserverState.OBSERVING }
            unit.write("CLIENT".toByteArray())
            waitFor { lines.toList().any { "RX #1" in it } }

            // Jump 3 minutes (deep sleep): observer must terminate hold immediately with 0 bytes sent.
            clock.addAndGet(180_000L)
            waitFor { o.state == ObserverState.FINISHED }
            assertEquals("limit: held 180000 ms", o.snapshot().reason)
            assertEquals(6L, o.snapshot().bytesIn)
            assertTrue(lines.toList().any { "CLOSE #1 reason=hold timeout 180000 ms bytesIn=6 bytesOut=0 durationMs=180000" in it })
            assertTrue("observer sent zero bytes", unit.read(ByteArray(64), 0) <= 0)
            assertTrue("elapsed wall ${System.currentTimeMillis() - wallStart} ms", System.currentTimeMillis() - wallStart < 2000)
        } finally {
            o.stop()
        }

        // 2) Total 10-minute listen limit fires immediately after a simulated 600 s deep sleep while idle.
        val idleClock = AtomicLong(5_000L)
        val acceptEntered = CountDownLatch(1)
        val idleAcc = object : LinkAcceptor {
            override val description = "idle-test-acceptor"
            override fun accept(timeoutMs: Int): ByteLink? {
                acceptEntered.countDown()
                Thread.sleep(minOf(timeoutMs, 20).toLong())
                return null
            }
            override fun close() {}
        }
        val idleLines = Collections.synchronizedList(mutableListOf<String>())
        val idleObs = PcfObserver(idleAcc, { idleLines.add(it) }, ObserveLimits.CAR, clock = idleClock::get, wallClock = { 1_700_000_000_000L })
        assertTrue(idleObs.start())
        try {
            assertTrue("observer loop should enter accept()", acceptEntered.await(2, TimeUnit.SECONDS))
            idleClock.addAndGet(600_000L)
            waitFor { idleObs.state == ObserverState.FINISHED }
            assertEquals("limit: listened 600000 ms", idleObs.snapshot().reason)
            assertFalse(idleObs.start())
        } finally {
            idleObs.stop()
        }
    }
}
