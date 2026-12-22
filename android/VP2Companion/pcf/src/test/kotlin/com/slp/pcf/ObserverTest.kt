package com.slp.pcf

import java.io.File
import java.io.IOException
import java.nio.file.Files
import org.junit.Assert
import org.junit.Test

private fun assertEquals(expected: Any?, actual: Any?, msg: String = "") = Assert.assertEquals(msg, expected, actual)
private fun assertTrue(c: Boolean, msg: String = "") = Assert.assertTrue(msg, c)
private fun assertFalse(c: Boolean, msg: String = "") = Assert.assertFalse(msg, c)

/** S1-PREP-2 (docs/61): the observe-only PCF listener. Real threads, short limits. */
class ObserverTest {
    private class MemSink : ObserveSink {
        val lines = java.util.Collections.synchronizedList(mutableListOf<String>())
        override fun append(line: String) { lines.add(line) }
        fun has(s: String) = lines.toList().any { s in it }
    }

    /** Counts writes on the phone side; the peer end (the "unit") sees whatever the observer would have sent. */
    private class SpyLink(private val inner: PipeLink) : ByteLink by inner {
        @Volatile var writes = 0
        @Volatile var closed = false
        override fun write(data: ByteArray) { writes++; inner.write(data) }
        override fun close() { closed = true; inner.close() }
        override val description = "rfcomm TEST AA:BB:CC:DD:EE:FF"
    }

    private class Acceptor : LinkAcceptor {
        private val q = java.util.concurrent.LinkedBlockingQueue<ByteLink>()
        @Volatile var closed = false
        @Volatile var acceptCalls = 0
        fun offer(l: ByteLink) = q.add(l)
        override fun accept(timeoutMs: Int): ByteLink? {
            acceptCalls++
            if (closed) { Thread.sleep(timeoutMs.toLong()); return null }
            return q.poll(timeoutMs.toLong(), java.util.concurrent.TimeUnit.MILLISECONDS)
        }
        override val description = "test acceptor"
        override fun close() { closed = true }
    }

    private fun connect(acc: Acceptor): Pair<SpyLink, PipeLink> {
        val (phone, unit) = PipeLink.pair()
        val spy = SpyLink(phone)
        acc.offer(spy)
        return spy to unit
    }

    private fun waitFor(ms: Long = 3000, cond: () -> Boolean) {
        val end = System.currentTimeMillis() + ms
        while (!cond()) { check(System.currentTimeMillis() < end) { "timed out" }; Thread.sleep(10) }
    }

    private fun drain(unit: PipeLink): Int {
        val buf = ByteArray(4096); var total = 0
        while (true) { val r = unit.read(buf, 0); if (r <= 0) return total; total += r }
    }

    private val dccAndHttp: ByteArray = "CLIENT".toByteArray() +
        Slip.encode("GET http://192.168.1.1/app/properties?gps=1 HTTP/1.1\r\n\r\n".toByteArray()) +
        Slip.encode("GET /navlink/hello HTTP/1.1\r\n\r\n".toByteArray())

    @Test fun acceptsRecordsExactBytesAndWritesNothing() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 400))
        assertTrue(o.start())
        val (spy, unit) = connect(acc)
        unit.write(dccAndHttp)
        waitFor { sink.has("CLOSE #1") }
        val hex = sink.lines.filter { "RX #1" in it }.joinToString("") { it.substringAfter("hex=").substringBefore(" ") }
        assertEquals(dccAndHttp.joinToString("") { "%02x".format(it) }, hex)
        assertTrue(sink.has("ACCEPT #1 peer=rfcomm TEST AA:BB:CC:DD:EE:FF"))
        assertTrue(sink.has("bytesIn=${dccAndHttp.size} bytesOut=0"))
        assertEquals(0, spy.writes, "observer must never write")
        assertEquals(0, drain(unit), "unit must receive nothing (no DCC answer, no SLIP/TCP/HTTP)")
        assertTrue(spy.closed)
        o.stop()
    }

    @Test fun noProtocolHandlerIsReachable() {
        // Structural: the observer holds no router, session, config or NavLink object, only the acceptor and the sink.
        val forbidden = listOf("PcfRouter", "PcfLinkSession", "PcfConfig", "PcfLinkService", "NavLink", "Http", "Dcc")
        for (f in PcfObserver::class.java.declaredFields) {
            assertFalse(forbidden.any { it in f.type.name }, "field ${f.name}: ${f.type.name}")
        }
        // Behavioural: a long stream of protocol-looking input changes no state other than counters.
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 300, maxLinks = 5))
        o.start()
        val (spy, unit) = connect(acc)
        repeat(50) { unit.write(dccAndHttp) }
        unit.write("QUIT\nSTOP\nSINK 5\n".toByteArray())
        waitFor { sink.has("CLOSE #1") }
        assertEquals(ObserverState.LISTENING, o.state)
        assertEquals(0, spy.writes); assertEquals(0, drain(unit))
        o.stop()
    }

    @Test fun holdTimeoutClosesTheLink() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 300))
        o.start()
        val t = System.currentTimeMillis()
        val (spy, _) = connect(acc)
        waitFor { spy.closed }
        val dt = System.currentTimeMillis() - t
        assertTrue(dt in 250..1500, "closed after $dt ms")
        assertTrue(sink.has("reason=hold timeout 300 ms"))
        o.stop()
    }

    @Test fun peerCloseIsRecorded() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 5000))
        o.start()
        val (_, unit) = connect(acc)
        unit.write(byteArrayOf(1, 2, 3)); Thread.sleep(100); unit.close()
        waitFor { sink.has("CLOSE #1") }
        assertTrue(sink.has("reason=closed by peer bytesIn=3"))
        o.stop()
    }

    @Test fun linkCountLimitClosesTheServerForGood() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 100, maxLinks = 3))
        o.start()
        repeat(3) { connect(acc) }
        waitFor { o.state == ObserverState.FINISHED }
        assertTrue(acc.closed)
        assertEquals("limit: 3 links", o.snapshot().reason)
        val (late, _) = connect(acc)
        Thread.sleep(300)
        assertFalse(sink.has("ACCEPT #4")); assertEquals(0, late.writes)
    }

    @Test fun oneFullHoldEndsObservationForGood() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 300, endAfterFullHold = true))
        o.start()
        val (_, early) = connect(acc)
        early.write(byteArrayOf(1)); Thread.sleep(50); early.close() // the unit drops the first link: keep listening
        waitFor { sink.has("CLOSE #1 reason=closed by peer") }
        assertFalse(acc.closed)
        val (spy, unit) = connect(acc)
        unit.write(dccAndHttp)
        waitFor { o.state == ObserverState.FINISHED }
        assertEquals("limit: held 300 ms", o.snapshot().reason)
        assertTrue(acc.closed); assertTrue(spy.closed)
        assertEquals(0, spy.writes); assertEquals(0, drain(unit))
        connect(acc); Thread.sleep(300)
        assertFalse(sink.has("ACCEPT #3"))
    }

    @Test fun carLimitsHoldThreeMinutesOnce() {
        val c = ObserveLimits.CAR
        assertEquals(180_000L, c.holdMs); assertTrue(c.endAfterFullHold)
        assertEquals(3, c.maxLinks); assertEquals(600_000L, c.maxListenMs)
    }

    @Test fun totalListenLimitStopsListeningAndCutsAnActiveLink() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 10_000, maxListenMs = 600))
        o.start()
        val (spy, _) = connect(acc)
        waitFor { o.state == ObserverState.FINISHED }
        assertTrue(spy.closed); assertTrue(acc.closed)
        assertTrue(sink.has("reason=listen limit reached"))
        assertTrue(o.snapshot().reason.startsWith("limit: listened"))
    }

    @Test fun explicitStopDuringALinkAndIsOneShot() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 10_000))
        o.start()
        val (spy, _) = connect(acc)
        waitFor { o.state == ObserverState.OBSERVING }
        val t = System.currentTimeMillis()
        o.stop()
        assertTrue(System.currentTimeMillis() - t < 1500)
        assertEquals(ObserverState.FINISHED, o.state)
        assertTrue(spy.closed); assertTrue(acc.closed)
        assertTrue(sink.has("CLOSE #1 reason=stopped by user"))
        assertFalse(o.start(), "a stopped observer never starts again")
        val calls = acc.acceptCalls; Thread.sleep(300)
        assertEquals(calls, acc.acceptCalls, "no accept after stop")
    }

    @Test fun stopReasonIsRecordedAsGiven() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 10_000))
        o.start()
        connect(acc)
        waitFor { o.state == ObserverState.OBSERVING }
        o.stop("service ended")
        assertEquals("service ended", o.snapshot().reason)
        assertTrue(sink.has("CLOSE #1 reason=service ended"))
        assertTrue(sink.has("FINISH reason=service ended"))
    }

    @Test fun stopBeforeStartPreventsStart() {
        val o = PcfObserver(Acceptor(), MemSink())
        o.stop("service ended")
        assertFalse(o.start())
        assertEquals("service ended", o.snapshot().reason)
    }

    @Test fun hexDumpIsBounded() {
        val acc = Acceptor(); val sink = MemSink()
        val o = PcfObserver(acc, sink, ObserveLimits(holdMs = 400, hexBytesPerLink = 10))
        o.start()
        val (_, unit) = connect(acc)
        unit.write(ByteArray(25) { it.toByte() })
        waitFor { sink.has("CLOSE #1") }
        val hex = sink.lines.filter { "RX #1" in it && "hex=" in it }.joinToString("") { it.substringAfter("hex=").substringBefore(" ") }
        assertEquals(20, hex.length)
        assertTrue(sink.has("bytesIn=25"))
        o.stop()
    }

    @Test fun sinkFailureIsCountedAndObservationContinues() {
        val acc = Acceptor()
        val events = mutableListOf<String>()
        val o = PcfObserver(acc, { throw IOException("disk full") }, ObserveLimits(holdMs = 200))
        o.onEvent = { synchronized(events) { events.add(it) } }
        o.start()
        val (spy, unit) = connect(acc)
        unit.write(byteArrayOf(9))
        waitFor { synchronized(events) { events.any { "CLOSE #1" in it } } }
        val s = o.snapshot()
        assertTrue(s.logErrors >= 3); assertEquals(0L, s.logLines)
        assertEquals("IOException: disk full", s.lastLogError)
        assertEquals(0, spy.writes)
        o.stop()
    }

    @Test fun boundedFileSinkRotatesAndCapsTotalSize() {
        val dir = Files.createTempDirectory("obs").toFile()
        val f = File(dir, "s1-observe.log")
        val sink = BoundedFileSink(f, maxBytes = 1000)
        repeat(500) { sink.append("line $it " + "x".repeat(40)) }
        assertTrue(f.length() <= 1000)
        assertTrue(File(dir, "s1-observe.log.1").length() <= 1000)
        assertEquals(setOf("s1-observe.log", "s1-observe.log.1"), dir.list()!!.toSet())
        assertTrue(f.readText().trimEnd().endsWith("line 499 " + "x".repeat(40)))
        dir.deleteRecursively()
    }

    @Test fun boundedFileSinkReportsErrors() {
        val dir = Files.createTempDirectory("obs").toFile()
        val blocker = File(dir, "notadir").apply { writeText("x") }
        val sink = BoundedFileSink(File(blocker, "s1-observe.log"))
        Assert.assertThrows(IOException::class.java) { sink.append("a") }
        dir.deleteRecursively()
    }
}
