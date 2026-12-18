package com.slp.navlink

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test
import java.io.File
import java.util.concurrent.TimeUnit

/**
 * Checks the Kotlin implementation against the existing ones in navlink/ (no protocol copy, the real code):
 *  - the Python validator accepts every body the Kotlin endpoint emits (and the Kotlin parser agrees);
 *  - the Kotlin mock route produces the same samples as the Python route model;
 *  - the Kotlin layout port emits the same draw lists as the C# core for the 48 mock-up cases;
 *  - the C# reference client (Mono harness, live mode) holds a session against the Kotlin HTTP endpoint.
 * Each check is skipped (not failed) when python3 or mono/mcs is missing.
 */
class CrossImplementationTest {
    private fun run(dir: File, vararg cmd: String, timeoutS: Long = 120): Pair<Int, String> {
        val p = ProcessBuilder(*cmd).directory(dir).redirectErrorStream(true).start()
        val out = StringBuilder()
        val reader = Thread { out.append(p.inputStream.bufferedReader().readText()) }.apply { start() }
        if (!p.waitFor(timeoutS, TimeUnit.SECONDS)) { p.destroyForcibly(); error("timeout: ${cmd.joinToString(" ")}") }
        reader.join(5000)
        return p.exitValue() to out.toString()
    }

    private fun bodiesFromAWholeRoute(): List<ByteArray> {
        val p = MockRouteProvider(speedup = 15.0).also { it.start(0) }
        val e = NavLinkEndpoint(p, kotlin.random.Random(11))
        val sid = e.sessionId
        val out = ArrayList<ByteArray>()
        out.add(e.handle("/navlink/hello?min=1&max=1", 0).body)
        var t = 0L
        while (t < 90_000) {
            out.add(e.handle("/navlink/state?v=1&sid=$sid", t).body)
            if (t == 30_000L) { p.force(RouteStatus.RECALCULATING); e.dayNight = DayNight.NIGHT }
            if (t == 33_000L) { p.force(RouteStatus.NO_POSITION) }
            if (t == 36_000L) { p.force(null); e.dayNight = DayNight.AUTO }
            t += 700
        }
        out.add(e.handle("/navlink/state?v=1&sid=00000000", t).body)
        out.add(e.handle("/navlink/state?v=9&sid=$sid", t).body)
        out.add(e.handle("/navlink/hello?min=5&max=6", t).body)
        out.add(e.handle("/navlink/hello?min=zz", t).body)
        e.busyRetryMs = 1000
        out.add(e.handle("/navlink/state?v=1&sid=$sid", t).body)
        val big = "🚗".repeat(80)
        out.add(Messages.state(1, sid, 999, 0, NavSample(RouteStatus.GUIDING, 38, 1000000, big, big, 5000000, 360000, 14399, 300, 0).normalised(), 2))
        return out
    }

    @Test
    fun pythonValidatorAcceptsEveryKotlinBody() {
        assumeTrue("python3 not found", Repo.which("python3"))
        val dir = File(Repo.outDir, "kotlin_bodies").apply { deleteRecursively(); mkdirs() }
        val bodies = bodiesFromAWholeRoute()
        bodies.forEachIndexed { i, b ->
            assertTrue("Kotlin parser rejects body $i", Protocol.parse(b).ok)
            File(dir, "%04d.json".format(i)).writeBytes(b)
        }
        val script = File(Repo.outDir, "validate_dir.py")
        script.writeText(
            """
            import os, sys
            sys.path.insert(0, sys.argv[1])
            from navlink_sim import validate
            bad = 0
            names = sorted(os.listdir(sys.argv[2]))
            for n in names:
                try:
                    validate.parse(open(os.path.join(sys.argv[2], n), "rb").read())
                except validate.Invalid as e:
                    bad += 1
                    print("INVALID", n, e.code)
            print("checked", len(names), "invalid", bad)
            sys.exit(1 if bad else 0)
            """.trimIndent(),
        )
        val (code, out) = run(Repo.outDir, "python3", "-I", script.path, File(Repo.navlink, "sim").path, dir.path)
        assertEquals(out, 0, code)
        assertTrue(out, out.contains("checked ${bodies.size} invalid 0"))
    }

    @Test
    fun routeModelMatchesPython() {
        assumeTrue("python3 not found", Repo.which("python3"))
        val route = ScriptedRoute.demo()
        val times = generateSequence(0.0) { it + 3700.0 }.takeWhile { it < route.durationMs + 10_000 }.toList()
        val script = File(Repo.outDir, "route_samples.py")
        script.writeText(
            """
            import json, sys
            sys.path.insert(0, sys.argv[1])
            from navlink_sim import route
            r = route.demo_route()
            for line in sys.stdin:
                print(json.dumps(r.sample(float(line)), sort_keys=True, ensure_ascii=False))
            """.trimIndent(),
        )
        val p = ProcessBuilder("python3", "-I", script.path, File(Repo.navlink, "sim").path).directory(Repo.outDir).start()
        p.outputStream.bufferedWriter().use { w -> times.forEach { w.write("$it\n") } }
        val lines = p.inputStream.bufferedReader(Charsets.UTF_8).readLines()
        assertEquals(0, p.waitFor())
        assertEquals(times.size, lines.size)
        times.forEachIndexed { i, t ->
            val s = route.sample(t)
            // Same keys as route.py emits, sorted, to compare with json.dumps(sort_keys=True).
            val m = sortedMapOf<String, Any>("st" to s.status)
            if (s.status == RouteStatus.GUIDING || s.status == RouteStatus.ARRIVED) {
                m["man"] = s.maneuver; m["dist"] = s.distM; m["road"] = s.road; m["rd"] = s.remDistM; m["rt"] = s.remTimeS; m["eta"] = s.etaMin
            }
            if (s.status == RouteStatus.GUIDING) { m["cur"] = s.curRoad; m["spd"] = s.speedKmh; if (s.limitKmh > 0) m["lim"] = s.limitKmh }
            val sb = StringBuilder("{")
            m.entries.forEachIndexed { j, (key, v) ->
                if (j > 0) sb.append(", ")
                JsonObjectWriter.quote(sb, key); sb.append(": ")
                if (v is String) JsonObjectWriter.quote(sb, v) else sb.append(v)
            }
            sb.append("}")
            assertEquals("t=$t", lines[i], sb.toString())
        }
    }

    private fun buildCSharp(): File? {
        if (!Repo.which("mcs") || !Repo.which("mono")) return null
        val out = File(Repo.outDir, "csharp")
        val (code, log) = run(Repo.navlink, "sh", "build.sh", out.path)
        assertEquals(log, 0, code)
        return out
    }

    @Test
    fun layoutDrawListsMatchCSharpCore() {
        val cs = buildCSharp()
        assumeTrue("mono/mcs not found", cs != null)
        val csDir = File(Repo.outDir, "drawlists_cs").apply { deleteRecursively() }
        val (code, log) = run(Repo.outDir, "mono", File(cs, "NavLink.Harness.exe").path, "mockup", csDir.path)
        assertEquals(log, 0, code)
        val ktDir = File(Repo.outDir, "drawlists_kt").apply { deleteRecursively(); mkdirs() }
        var n = 0
        for ((name, snap) in MockupCases.all()) for (lang in Lang.values()) for (night in listOf(false, true)) {
            val d = DisplayBuilder.build(snap, DisplayConfig(language = lang, unitNightHint = night))
            val full = "${name}_${if (lang == Lang.En) "en" else "it"}_${if (night) "night" else "day"}"
            val json = Layout.toJson(full, d.kind, Layout.render(d, ApproxMeasurer))
            File(ktDir, "$full.json").writeText(json)
            assertEquals(full, File(csDir, "$full.json").readText(Charsets.UTF_8), json)
            n++
        }
        assertEquals(48, n)
    }

    @Test
    fun csharpClientHoldsSessionAgainstKotlinEndpoint() {
        val cs = buildCSharp()
        assumeTrue("mono/mcs not found", cs != null)
        val provider = MockRouteProvider(speedup = 5.0).also { it.start(MonoClock.SYSTEM.nowMs()) }
        val e = CompanionEngine(provider)
        e.useTransport(TransportKind.LOOPBACK_HTTP, virtualUnit = false, httpPort = 0)
        e.run(20)
        try {
            val port = (e.connection.transport as LoopbackHttpTransport).boundPort
            val (code, out) = run(Repo.outDir, "mono", File(cs, "NavLink.Harness.exe").path, "live", "http://127.0.0.1:$port", "6")
            assertEquals(out, 0, code)
            val last = out.lines().last { it.startsWith("SNAP ") }
            File(Repo.outDir, "csharp_live_last_snap.json").writeText(last)
            assertTrue(last, last.contains("\"link\":\"Connected\""))
            assertTrue(last, last.contains("\"fresh\":\"Fresh\""))
            assertTrue(last, last.contains("\"screen\":\"Guidance\""))
            assertTrue(last, last.contains("\"inv\":0,"))
            assertTrue(last, last.contains("\"sess\":1,"))
            val acc = Regex("\"acc\":(\\d+)").find(last)!!.groupValues[1].toInt()
            assertTrue(last, acc >= 4)
        } finally {
            e.shutdown()
        }
    }
}

/** The 12 fixed mock-up states of navlink/harness/Mockups.cs, reproduced as Kotlin snapshots. */
object MockupCases {
    private fun g(man: Int, dist: Int, road: String, rd: Int, rt: Int, eta: Int, lim: Int, cur: String = "") =
        StateMessage(1, "00000000", 1, 0, RouteStatus.GUIDING, true, man, dist, road, cur, rd, rt, eta, -1, lim)

    private fun st(status: Int, road: String) = StateMessage(1, "00000000", 1, 0, status, road = road)

    private fun s(link: LinkState, state: StateMessage?, age: Long, f: Freshness) = ClientSnapshot(link, state, f, age)

    fun all(): List<Pair<String, ClientSnapshot>> = listOf(
        "01_normal" to s(LinkState.Connected, g(Maneuvers.RIGHT, 350, "Via Roma", 12400, 1290, 17 * 60 + 42, 50, "Corso Italia"), 300, Freshness.Fresh),
        "02_approaching" to s(LinkState.Connected, g(Maneuvers.RB_EXIT_1 + 1, 80, "Viale dell’Unità d’Italia", 11650, 1200, 17 * 60 + 42, 50, "Via Roma"), 200, Freshness.Fresh),
        "03_recalculating" to s(LinkState.Connected, st(RouteStatus.RECALCULATING, ""), 400, Freshness.Fresh),
        "04_no_route" to s(LinkState.Connected, st(RouteStatus.NONE, ""), 300, Freshness.Fresh),
        "05_disconnected" to s(LinkState.Lost, g(Maneuvers.LEFT, 900, "Via Garibaldi", 5000, 600, 18 * 60 + 5, -1), 14000, Freshness.Expired),
        "06_stale" to s(LinkState.Connected, g(Maneuvers.LEFT, 900, "Via Garibaldi", 5000, 600, 18 * 60 + 5, -1), 15000, Freshness.Expired),
        "07_aging" to s(LinkState.Connected, g(Maneuvers.KEEP_RIGHT, 1800, "A4 Torino-Trieste", 98300, 3900, 19 * 60 + 2, 130, "Tangenziale Est"), 5400, Freshness.Aging),
        "08_long_road" to s(
            LinkState.Connected,
            g(Maneuvers.SLIGHT_LEFT, 2400, "Strada Statale 36 del Lago di Como e dello Spluga", 41200, 2460, 23 * 60 + 50, 90, "Viale Brianza (Monza) – uscita 12 direzione Lecco centro"),
            250, Freshness.Fresh,
        ),
        "09_arrived" to s(LinkState.Connected, st(RouteStatus.ARRIVED, "Via Garibaldi 12"), 300, Freshness.Fresh),
        "10_incompatible" to s(LinkState.Incompatible, null, -1, Freshness.None),
        "11_connecting" to s(LinkState.Connecting, null, -1, Freshness.None),
        "12_no_gps" to s(LinkState.Connected, st(RouteStatus.NO_POSITION, ""), 300, Freshness.Fresh),
    )
}
