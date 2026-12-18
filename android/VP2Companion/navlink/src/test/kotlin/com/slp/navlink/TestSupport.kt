package com.slp.navlink

import java.io.File

object Repo {
    /** Repository root (set by Gradle; falls back to walking up from the working directory). */
    val root: File by lazy {
        System.getProperty("vp2.repoRoot")?.let { File(it) }
            ?: generateSequence(File("").absoluteFile) { it.parentFile }.first { File(it, "navlink/spec").isDirectory }
    }
    val spec get() = File(root, "navlink/spec")
    val navlink get() = File(root, "navlink")
    val outDir: File by lazy { File(System.getProperty("vp2.outDir") ?: "build/crosscheck").also { it.mkdirs() } }

    fun lines(f: File) = f.readLines(Charsets.UTF_8).filter { it.isNotBlank() && !it.startsWith("#") }

    fun which(cmd: String): Boolean = System.getenv("PATH").orEmpty().split(File.pathSeparator).any { File(it, cmd).canExecute() }
}

class FakeClock(var t: Long = 0) : MonoClock {
    override fun nowMs() = t
}

/** Run a simulated session: step the engine every [stepMs] for [durationMs] while [each] observes snapshots. */
fun CompanionEngine.runFor(clock: FakeClock, durationMs: Long, stepMs: Long = 50, each: (EngineSnapshot) -> Unit = {}) {
    val end = clock.t + durationMs
    while (clock.t < end) {
        clock.t += stepMs
        step(clock.t)
        each(snapshot(clock.t))
    }
}

fun simEngine(provider: NavigationProvider = MockRouteProvider().also { it.start(0) }, clock: FakeClock = FakeClock(),
              endpoint: NavLinkEndpoint? = null): Pair<CompanionEngine, FakeClock> {
    val e = CompanionEngine(provider, clock, endpoint ?: NavLinkEndpoint(provider, kotlin.random.Random(7), nowMs = clock.t))
    e.useTransport(TransportKind.SIMULATOR)
    return e to clock
}
