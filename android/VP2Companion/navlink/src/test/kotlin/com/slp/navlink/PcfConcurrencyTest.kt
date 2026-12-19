package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.lang.management.ManagementFactory
import java.util.concurrent.CountDownLatch
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicLong
import java.util.concurrent.atomic.AtomicReference

/**
 * S0.3.1 (docs/57): the 0.3.0 PCF deadlock. The pcf-link thread called ConnectionManager's handler while holding the
 * PcfLinkService monitor, and the handler took the ConnectionManager monitor; the UI's status refresh held that monitor
 * and asked PcfTransport.status for the PcfLinkService monitor. These tests run the real threads (system clock, real
 * pcf-link thread, in-process pipe to the virtual VP2) and fail on a stuck thread or a JVM-detected monitor cycle.
 */
class PcfConcurrencyTest {
    private fun pcfEngine(): CompanionEngine {
        val provider = MockRouteProvider(speedup = 20.0).also { it.start(MonoClock.SYSTEM.nowMs()) }
        return CompanionEngine(provider).apply { useTransport(TransportKind.PCF); run(periodMs = 5) }
    }

    /** A deadlocked engine would block shutdown() forever; fail instead of hanging the test JVM. */
    private fun shutdownBounded(e: CompanionEngine) {
        val t = Thread({ e.shutdown() }, "shutdown").apply { isDaemon = true; start() }
        t.join(5000)
        if (t.isAlive) { assertNoDeadlock(); throw AssertionError("shutdown blocked") }
    }

    private fun lastRequest(e: CompanionEngine) = e.endpoint.snapshot(e.clock.nowMs()).lastRequestMs

    private fun awaitTraffic(e: CompanionEngine, timeoutMs: Long = 10_000) {
        val before = lastRequest(e)
        val end = System.currentTimeMillis() + timeoutMs
        while (lastRequest(e) == before) {
            assertTrue("no PCF request reached the endpoint within $timeoutMs ms", System.currentTimeMillis() < end)
            Thread.sleep(5)
        }
    }

    private fun assertNoDeadlock() {
        val ids = ManagementFactory.getThreadMXBean().findMonitorDeadlockedThreads()
        if (ids != null) {
            val info = ManagementFactory.getThreadMXBean().getThreadInfo(ids, true, true)
            throw AssertionError("monitor deadlock:\n" + info.joinToString("\n"))
        }
    }

    /** Runs [body] on [n] threads for [ms]; every thread must finish within 5 s of the deadline and none may throw. */
    private fun hammer(n: Int, ms: Long, body: (Int) -> Unit): Long {
        val end = System.currentTimeMillis() + ms
        val failure = AtomicReference<Throwable?>()
        val iterations = AtomicLong()
        val threads = (0 until n).map { i ->
            Thread({
                try { while (System.currentTimeMillis() < end) { body(i); iterations.incrementAndGet() } } catch (t: Throwable) { failure.compareAndSet(null, t) }
            }, "hammer-$i").apply { isDaemon = true; start() }
        }
        for (t in threads) {
            t.join(ms + 5000)
            if (t.isAlive) { assertNoDeadlock(); throw AssertionError("${t.name} stuck: " + t.stackTrace.joinToString("\n  ")) }
        }
        failure.get()?.let { throw AssertionError("worker failed", it) }
        return iterations.get()
    }

    /** The exact 0.3.0 cycle, made deterministic: PCF requests must be served while another thread holds the manager. */
    @Test
    fun pcfRequestsAreServedWhileConnectionManagerMonitorIsHeld() {
        val e = pcfEngine()
        try {
            awaitTraffic(e)
            val held = CountDownLatch(1)
            val release = CountDownLatch(1)
            val holder = Thread({ synchronized(e.connection) { held.countDown(); release.await(15, TimeUnit.SECONDS) } }, "holder")
                .apply { isDaemon = true; start() }
            assertTrue(held.await(2, TimeUnit.SECONDS))
            // The engine loop now blocks in connection.step() (inside Engine.step, before unit.step), so the unit side
            // is driven here: its request goes through SLIP/TCP/HTTP on the pcf-link thread into the manager's handler,
            // which in 0.3.0 waited for the monitor held above.
            Thread.sleep(100)
            val unit = e.unit!!
            // Count replies the unit accepts (endpoint.handle runs before the handler's bookkeeping, so the endpoint's
            // own request time would advance even when the link thread then blocks).
            val before = unit.client.counters.accepted
            val end = System.currentTimeMillis() + 5000
            while (unit.client.counters.accepted == before && System.currentTimeMillis() < end) { unit.step(e.clock.nowMs()); Thread.sleep(5) }
            val served = unit.client.counters.accepted > before
            release.countDown()
            holder.join(2000)
            assertTrue("pcf-link thread blocked on the ConnectionManager monitor (0.3.0 deadlock path)", served)
            awaitTraffic(e)
            assertNoDeadlock()
        } finally { shutdownBounded(e) }
    }

    /** Status refresh (UI 1 s tick, here as fast as possible) concurrently with PCF traffic and every status reader. */
    @Test
    fun concurrentStatusReadsDuringPcfTraffic() {
        val e = pcfEngine()
        try {
            awaitTraffic(e)
            val t = e.connection.transport as PcfTransport
            val n = hammer(4, 4000) { i ->
                when (i % 4) {
                    0 -> e.snapshot()
                    1 -> e.connection.snapshot(e.clock.nowMs())
                    2 -> t.status
                    else -> t.snapshot()
                }
            }
            assertTrue("status readers made progress ($n)", n > 1000)
            awaitTraffic(e)
            assertNoDeadlock()
        } finally { shutdownBounded(e) }
    }

    /**
     * Stress: status readers, link down/up, service restarts during active navigation, transport restarts (stop/start)
     * and mode switches, all at once, repeated. Traffic must still flow at the end.
     */
    @Test
    fun stressLifecycleAgainstStatusAndTraffic() {
        val e = pcfEngine()
        try {
            awaitTraffic(e)
            val p = e.provider as MockRouteProvider
            val rounds = AtomicLong()
            hammer(6, 8000) { i ->
                when (i) {
                    0, 1 -> { e.snapshot(); (e.connection.transport as? PcfTransport)?.snapshot() }
                    2 -> { e.faults.linkDown = true; Thread.sleep(30); e.faults.linkDown = false; Thread.sleep(60) }
                    3 -> { e.restartSession(); p.nextStep(); Thread.sleep(40) }
                    4 -> { e.connection.stop(); e.connection.start(); Thread.sleep(50) }
                    else -> { e.useTransport(TransportKind.PCF); rounds.incrementAndGet(); Thread.sleep(150) }
                }
            }
            assertTrue("mode switches happened", rounds.get() >= 10)
            e.faults.linkDown = false
            awaitTraffic(e, 15_000)
            assertNoDeadlock()
        } finally { shutdownBounded(e) }
    }

    /** Repeated disconnect/reconnect: every cycle comes back to CONNECTED and serves requests again. */
    @Test
    fun repeatedDisconnectReconnect() {
        val e = pcfEngine()
        try {
            repeat(8) { round ->
                awaitTraffic(e)
                e.faults.linkDown = true
                val end = System.currentTimeMillis() + 5000
                while ((e.connection.transport as PcfTransport).snapshot()?.state == com.slp.pcf.PcfLinkState.CONNECTED) {
                    assertTrue("link did not drop in round $round", System.currentTimeMillis() < end)
                    Thread.sleep(10)
                }
                e.faults.linkDown = false
            }
            awaitTraffic(e)
            val s = (e.connection.transport as PcfTransport).snapshot()!!
            assertTrue("8 drops counted (${s.linkDrops})", s.linkDrops >= 8)
            assertNoDeadlock()
        } finally { shutdownBounded(e) }
    }

    /** Shutdown and transport stop while requests are in flight return promptly and leave no pcf-link thread. */
    @Test
    fun shutdownWhileRequestsInProgress() {
        repeat(10) {
            val e = pcfEngine()
            awaitTraffic(e)
            val reader = Thread({ while (!Thread.currentThread().isInterrupted) e.snapshot() }, "reader").apply { isDaemon = true; start() }
            val t0 = System.nanoTime()
            shutdownBounded(e)
            val ms = (System.nanoTime() - t0) / 1_000_000
            reader.interrupt(); reader.join(2000)
            assertTrue("shutdown took $ms ms", ms < 1500)
            assertEquals(TransportStatus.Stopped, e.connection.transport.status)
            assertNoDeadlock()
        }
        val deadline = System.currentTimeMillis() + 3000
        while (Thread.getAllStackTraces().keys.any { it.name == "pcf-link" && it.isAlive } && System.currentTimeMillis() < deadline) Thread.sleep(20)
        assertNull(Thread.getAllStackTraces().keys.firstOrNull { it.name == "pcf-link" && it.isAlive })
    }
}
