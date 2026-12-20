package com.slp.navlink

import com.slp.pcf.LinkAcceptor
import com.slp.pcf.PcfConfig
import com.slp.pcf.PcfLinkSession
import com.slp.pcf.PcfReply
import com.slp.pcf.PcfRouter
import com.slp.pcf.PipeLink
import com.slp.pcf.Slip
import com.slp.pcf.SlipDecoder
import com.slp.pcf.SocketLink
import com.slp.pcf.TcpLinkAcceptor
import com.slp.pcf.UnitExchange
import com.slp.pcf.VirtualVp2
import com.slp.pcf.Vp2Config
import com.slp.pcf.Vp2LinkState
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test
import java.io.File
import java.net.Socket
import java.util.Base64
import java.util.concurrent.TimeUnit
import kotlin.random.Random

/**
 * S0.3 cross-checks of the Kotlin PCF stack against the existing reference implementations (real code, no copies):
 *  - SLIP: byte-for-byte equal to tools/pcf_sim.py on generated vectors;
 *  - the Python virtual VP2 (pcf_sim.py --connect) against the Kotlin phone end over the development TCP bridge;
 *  - the Kotlin virtual VP2 against the Python phone end (pcf_sim.py --serve);
 *  - the C# reference NavLink client (harness pipe mode) as the unit, its requests carried over the Kotlin PCF stack.
 * Each is skipped (not failed) when python3 or mono/mcs is missing.
 */
class PcfCrossImplementationTest {
    private val sim = File(Repo.root, "tools/pcf_sim.py")

    private fun run(vararg cmd: String, timeoutS: Long = 120): Pair<Int, String> {
        val p = ProcessBuilder(*cmd).directory(Repo.outDir).redirectErrorStream(true).start()
        val out = StringBuilder()
        val reader = Thread { out.append(p.inputStream.bufferedReader().readText()) }.apply { start() }
        if (!p.waitFor(timeoutS, TimeUnit.SECONDS)) { p.destroyForcibly(); error("timeout: ${cmd.joinToString(" ")}") }
        reader.join(5000)
        return p.exitValue() to out.toString()
    }

    @Test
    fun slipMatchesPythonByteForByte() {
        assumeTrue("python3 not found", Repo.which("python3"))
        val (code, out) = run("python3", "-I", sim.path, "--slip-vectors", "500", "11")
        assertEquals(out.take(400), 0, code)
        val lines = out.lines().filter { it.isNotBlank() }
        assertEquals(500, lines.size)
        val hex = java.util.HexFormat.of()
        for (ln in lines) {
            val (raw, enc) = ln.split('\t').let { hex.parseHex(it[0]) to hex.parseHex(it[1]) }
            assertArrayEquals(enc, Slip.encode(raw))
            val got = SlipDecoder().feed(enc)
            if (raw.isEmpty()) assertTrue(got.isEmpty()) else assertArrayEquals(raw, got.single())
        }
    }

    @Test
    fun pythonUnitAgainstKotlinPhoneOverTheBridge() {
        assumeTrue("python3 not found", Repo.which("python3"))
        val provider = MockRouteProvider(speedup = 5.0).also { it.start(MonoClock.SYSTEM.nowMs()) }
        val e = CompanionEngine(provider)
        var acceptor: TcpLinkAcceptor? = null
        val t = PcfTransport({ TcpLinkAcceptor(0).also { acceptor = it } as LinkAcceptor }, kind = TransportKind.PCF_BRIDGE)
        e.connection.use(t)
        e.run(20)
        try {
            val port = acceptor!!.boundPort
            for (dcc in listOf(true, false)) {
                val args = mutableListOf("python3", "-I", sim.path, "--connect", "127.0.0.1:$port", "--seconds", "6")
                if (!dcc) args += "--no-dcc"
                val (code, out) = run(*args.toTypedArray())
                File(Repo.outDir, "pcf_python_unit_${if (dcc) "dcc" else "nodcc"}.json").writeText(out)
                assertEquals(out, 0, code)
                assertTrue(out, out.contains("\"navlink_valid\": true"))
                assertTrue(out, out.contains("\"invalid\": 0"))
            }
            val snap = t.snapshot()!!
            assertEquals(2L, snap.linksAccepted)
            assertEquals(1L, snap.dccAnswered)
            assertTrue(snap.router, snap.router.contains("props=8"))   // 2 x (3 polls + gps)
            assertEquals(0L, snap.httpErrors)
        } finally {
            e.shutdown()
        }
    }

    /**
     * S0.4.1 DCC toggle through the engine, with the Python unit over the bridge: the mode is read when a link starts,
     * a change during a link does not touch that link, and each reconnect picks up the current setting.
     */
    @Test
    fun dccToggleAppliesPerNewLinkOnly() {
        assumeTrue("python3 not found", Repo.which("python3"))
        val provider = MockRouteProvider(speedup = 5.0).also { it.start(MonoClock.SYSTEM.nowMs()) }
        val e = CompanionEngine(provider)
        val free = java.net.ServerSocket(0).use { it.localPort }
        e.useTransport(TransportKind.PCF_BRIDGE, pcfBridgePort = free)
        e.run(20)
        val t = e.connection.transport as PcfTransport
        fun unit(seconds: Int, dcc: Boolean): Pair<Int, String> {
            val args = mutableListOf("python3", "-I", sim.path, "--connect", "127.0.0.1:$free", "--seconds", "$seconds")
            if (!dcc) args += "--no-dcc"
            return run(*args.toTypedArray())
        }
        try {
            assertEquals(com.slp.pcf.DccMode.ANSWER_BEFORE_FRAMING, t.snapshot()!!.nextDcc)
            // 1. Default: answer. Switched off DURING the link: that link keeps answering, the next one will not.
            var midLink: com.slp.pcf.PcfServiceSnapshot? = null
            val flip = Thread {
                val end = System.currentTimeMillis() + 20_000
                while (t.snapshot()?.sessionDcc == null && System.currentTimeMillis() < end) Thread.sleep(10)
                Thread.sleep(1500)
                e.pcfDccMode = com.slp.pcf.DccMode.OFF
                Thread.sleep(200)
                midLink = t.snapshot()
            }.apply { start() }
            val (c1, o1) = unit(6, dcc = true)
            flip.join(30_000)
            assertEquals(o1, 0, c1)
            assertTrue(o1, o1.contains("\"navlink_valid\": true"))
            assertEquals("active link kept its mode", com.slp.pcf.DccMode.ANSWER_BEFORE_FRAMING, midLink!!.sessionDcc)
            assertEquals("next link takes the new mode", com.slp.pcf.DccMode.OFF, midLink!!.nextDcc)
            assertEquals(1L, t.snapshot()!!.dccAnswered)
            // 2. Off, unit without DCC (reconnect): works, nothing answered.
            val (c2, o2) = unit(4, dcc = false)
            assertEquals(o2, 0, c2)
            assertTrue(o2, o2.contains("\"navlink_valid\": true"))
            assertEquals(1L, t.snapshot()!!.dccAnswered)
            // 3. Off, unit that insists on DCC: it gets no CLIENTSERVER and never brings the link up.
            val (c3, o3) = unit(4, dcc = true)
            assertTrue(o3, c3 != 0 && !o3.contains("\"link\": \"UP\""))
            assertEquals(1L, t.snapshot()!!.dccAnswered)
            // 4. Back on (reconnect): answered again.
            e.pcfDccMode = com.slp.pcf.DccMode.ANSWER_BEFORE_FRAMING
            val (c4, o4) = unit(4, dcc = true)
            assertEquals(o4, 0, c4)
            assertEquals(2L, t.snapshot()!!.dccAnswered)
            assertEquals(4L, t.snapshot()!!.linksAccepted)
            assertEquals(0L, t.snapshot()!!.httpErrors)
        } finally {
            e.shutdown()
        }
    }

    @Test
    fun kotlinUnitAgainstPythonPhone() {
        assumeTrue("python3 not found", Repo.which("python3"))
        val p = ProcessBuilder("python3", "-I", sim.path, "--serve", "0", "--seconds", "25").directory(Repo.outDir).start()
        try {
            val out = p.inputStream.bufferedReader()
            val port = out.readLine().split(' ')[1].toInt()
            val vp2 = VirtualVp2(Vp2Config(hostPoll = true))
            val client = NavLinkClient()
            val pending = HashMap<Int, UnitExchange>()
            val t0 = System.nanoTime()
            fun now() = (System.nanoTime() - t0) / 1_000_000
            vp2.attach(SocketLink(Socket("127.0.0.1", port)), now())
            client.start(now())
            var lastSeq = 0
            while (now() < 8000) {
                vp2.step(now())
                for ((id, ex) in pending.filterValues { it.done }) {
                    pending.remove(id)
                    if (ex.error != null) client.onTransportError(id, now(), ex.error!!) else client.onResponse(id, now(), ex.status, ex.body)
                }
                client.tick(now())?.let { r -> pending[r.id] = vp2.get(PcfUnitChannel.BASE + r.pathAndQuery, now(), timeoutMs = 2500) }
                client.snapshot(now()).state?.let { assertTrue(it.seq >= lastSeq); lastSeq = it.seq }
                Thread.sleep(5)
            }
            assertEquals(Vp2LinkState.UP, vp2.state)
            assertEquals(1L, vp2.stats.hostPollOk)
            assertEquals("PROD", vp2.stats.lastProperties["environment"])
            val c = client.counters
            assertEquals(0, c.invalid)
            assertEquals(1, c.sessionsStarted)
            assertTrue("accepted ${c.accepted}", c.accepted >= 5)
            assertEquals(Freshness.Fresh, client.snapshot(now()).freshness)
            vp2.detach("done", now())
        } finally {
            p.destroy()
            p.waitFor(10, TimeUnit.SECONDS)
        }
    }

    @Test
    fun csharpClientAsTheUnitOverKotlinPcf() {
        if (!Repo.which("mcs") || !Repo.which("mono")) assumeTrue("mono/mcs not found", false)
        val cs = File(Repo.outDir, "csharp")
        val (bc, log) = ProcessBuilder("sh", "build.sh", cs.path).directory(Repo.navlink).redirectErrorStream(true).start()
            .let { it.waitFor(300, TimeUnit.SECONDS); it.exitValue() to it.inputStream.bufferedReader().readText() }
        assertEquals(log, 0, bc)
        val errFile = File(Repo.outDir, "pcf_csharp_stderr.txt")
        val h = ProcessBuilder("mono", File(cs, "NavLink.Harness.exe").path, "pipe").directory(Repo.outDir).redirectError(errFile).start()
        val w = h.outputStream.bufferedWriter()
        val r = h.inputStream.bufferedReader()
        var now = 0L
        val provider = MockRouteProvider(speedup = 5.0).also { it.start(0) }
        val endpoint = NavLinkEndpoint(provider, Random(5))
        val router = PcfRouter(PcfConfig()) { pq -> endpoint.handle(pq, now).let { PcfReply(it.status, it.contentType, it.body) } }
        var (u, ph) = PipeLink.pair { now }
        var session = PcfLinkSession(PcfConfig(), router, Random(1)) { try { ph.write(it) } catch (e: java.io.IOException) {} }
        val vp2 = VirtualVp2(Vp2Config(hostPoll = true), Random(2))
        vp2.attach(u, now)
        val pending = HashMap<Int, UnitExchange>()
        val buf = ByteArray(4096)
        var snap = ""

        fun send(line: String) {
            w.write(line); w.write("\n"); w.flush()
            while (true) {
                val l = r.readLine() ?: error("harness ended after '$line': ${errFile.readText().take(800)}")
                if (l == "END") break
                if (l.startsWith("SNAP ")) snap = l
                if (l.startsWith("REQ ")) {
                    val p = l.split(' ')
                    pending[p[1].toInt()] = vp2.get(PcfUnitChannel.BASE + p[3], now, timeoutMs = 2500)
                }
            }
        }

        fun stepLink() {
            while (true) { val n = ph.read(buf, 0); if (n <= 0) break; session.onBytes(buf, 0, n, now) }
            session.tick(now)
            vp2.step(now)
            endpoint.update(now)
            for ((id, ex) in pending.filterValues { it.done }.toList()) {
                pending.remove(id)
                if (ex.error != null) send("TERR $id $now ${ex.error!!.replace(' ', '_')}")
                else send("RESP $id $now ${ex.status} ${if (ex.body!!.isEmpty()) "-" else Base64.getEncoder().encodeToString(ex.body)}")
            }
        }

        try {
            val snaps = ArrayList<String>()
            while (now < 90_000) {
                now += 20
                stepLink()
                send("TICK $now")
                if (now % 1000 == 0L) snaps += snap
                if (now == 30_000L) { u.close(); session.close("cut") }               // RFCOMM drop
                if (now == 34_000L) {                                                   // unit redials
                    val pr = PipeLink.pair { now }; u = pr.first; ph = pr.second
                    session = PcfLinkSession(PcfConfig(), router, Random(3)) { try { ph.write(it) } catch (e: java.io.IOException) {} }
                    vp2.attach(u, now)
                }
                if (now == 60_000L) endpoint.restart(now)                              // companion restart -> 410 -> hello
            }
            w.write("QUIT\n"); w.flush()                                          // QUIT has no reply
            File(Repo.outDir, "pcf_csharp_snaps.txt").writeText(snaps.joinToString("\n"))
            assertTrue(snap, snap.contains("\"link\":\"Connected\""))
            assertTrue(snap, snap.contains("\"fresh\":\"Fresh\""))
            assertTrue(snap, snap.contains("\"inv\":0,"))
            assertTrue(snap, snap.contains("\"sess\":2,"))
            assertTrue(snaps.any { it.contains("\"fresh\":\"Aging\"") || it.contains("\"fresh\":\"Expired\"") })
            val acc = Regex("\"acc\":(\\d+)").find(snap)!!.groupValues[1].toInt()
            assertTrue(snap, acc >= 75)
            assertTrue(vp2.stats.hostPollOk >= 2)
        } finally {
            h.destroy()
            h.waitFor(10, TimeUnit.SECONDS)
        }
    }
}
