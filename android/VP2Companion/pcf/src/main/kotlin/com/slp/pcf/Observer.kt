// S1-PREP-2 (docs/61): passive observation of the PCF RFCOMM service. Separate from PcfLinkService on purpose:
// it takes only a LinkAcceptor and a sink, has no router, session, DCC, SLIP, TCP, HTTP or NavLink code path, and it
// can only see each accepted link through ReadOnlyLink, which has no write method. It records what arrives and
// answers nothing.
package com.slp.pcf

import java.io.File
import java.io.IOException
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import java.util.TimeZone

/** Where observation records go. [append] may throw IOException; the observer counts and reports it. */
fun interface ObserveSink { fun append(line: String) }

class ObserveLimits(
    /** Each accepted link is closed after this long. */
    val holdMs: Long = 10_000,
    /** After this many accepted links the server socket (and so the SDP record) is closed for good. */
    val maxLinks: Int = 3,
    /** Total listening time, counted from start, after which the server socket is closed for good. */
    val maxListenMs: Long = 600_000,
    /** Inbound bytes hex-dumped per link; beyond that only counts are recorded. */
    val hexBytesPerLink: Int = 2048,
    /** Finish for good after one link was held for the full [holdMs]; links the peer closes earlier do not count. */
    val endAfterFullHold: Boolean = false,
) {
    companion object {
        /** M3 car run (docs/42): one 3-minute hold, because the LIVE host may start long after the link comes up. */
        val CAR = ObserveLimits(holdMs = 180_000, endAfterFullHold = true)
    }
}

/** IDLE → LISTENING → FINISHED. FINISHED is terminal: a stopped observer never listens again (a new one must be made). */
enum class ObserverState { IDLE, LISTENING, OBSERVING, FINISHED }

data class ObserverSnapshot(
    val state: ObserverState,
    val reason: String,
    val links: Int,
    val bytesIn: Long,
    val logLines: Long,
    val logErrors: Long,
    val lastLogError: String,
)

/** The only view of an accepted link the observer gets: read and close, no write. */
private class ReadOnlyLink(private val l: ByteLink) {
    val description get() = l.description
    fun read(buf: ByteArray, timeoutMs: Int) = l.read(buf, timeoutMs)
    fun close() = try { l.close() } catch (_: IOException) {}
}

class PcfObserver(
    private val acceptor: LinkAcceptor,
    private val sink: ObserveSink,
    private val limits: ObserveLimits = ObserveLimits(),
    /** Monotonic ms clock for hold/listen limits; Android callers must inject `SystemClock::elapsedRealtime`. */
    private val clock: () -> Long = { System.nanoTime() / 1_000_000 },
    private val wallClock: () -> Long = System::currentTimeMillis,
) {
    @Volatile var state = ObserverState.IDLE
        private set
    @Volatile private var reason = ""
    @Volatile private var links = 0
    @Volatile private var bytesIn = 0L
    @Volatile private var logLines = 0L
    @Volatile private var logErrors = 0L
    @Volatile private var lastLogError = ""
    @Volatile private var current: ReadOnlyLink? = null
    @Volatile private var stopRequested = false
    @Volatile private var stopWhy = "stopped by user"

    private var thread: Thread? = null
    private val finishLock = Any()
    var onEvent: (String) -> Unit = {}

    fun snapshot() = ObserverSnapshot(state, reason, links, bytesIn, logLines, logErrors, lastLogError)

    /** Starts listening once. Returns false if this observer was already started (it is one-shot). */
    @Synchronized fun start(): Boolean {
        if (state != ObserverState.IDLE) return false
        state = ObserverState.LISTENING
        record("START observe-only ${acceptor.description} hold=${limits.holdMs}ms maxLinks=${limits.maxLinks} maxListen=${limits.maxListenMs}ms")
        thread = Thread(::loop, "pcf-observer").apply { isDaemon = true; start() }
        return true
    }

    /** Explicit stop: closes the current link and the server socket; the observer stays FINISHED. */
    fun stop(why: String = "stopped by user") {
        stopWhy = why
        stopRequested = true
        current?.close()
        thread?.let { it.interrupt(); it.join(3000) }
        finish(why)
    }

    private fun loop() {
        val t0 = clock()
        try {
            while (!stopRequested) {
                val left = limits.maxListenMs - (clock() - t0)
                if (left <= 0) { finish("limit: listened ${limits.maxListenMs} ms"); return }
                val l = acceptor.accept(minOf(200L, left).toInt()) ?: continue
                if (stopRequested) { try { l.close() } catch (_: IOException) {}; break }
                links++
                val heldFully = observe(links, ReadOnlyLink(l), t0)
                if (heldFully && limits.endAfterFullHold) { finish("limit: held ${limits.holdMs} ms"); return }
                if (links >= limits.maxLinks) { finish("limit: ${limits.maxLinks} links"); return }
            }
        } catch (_: InterruptedException) {
        } catch (e: Exception) {
            finish("observer error: ${e.javaClass.simpleName}: ${e.message}")
            return
        }
        finish(stopWhy)
    }

    /** Returns true if the link was held for the full [ObserveLimits.holdMs]. */
    private fun observe(n: Int, l: ReadOnlyLink, t0: Long): Boolean {
        current = l
        state = ObserverState.OBSERVING
        val start = clock()
        record("ACCEPT #$n peer=${l.description}")
        val buf = ByteArray(4096)
        var got = 0L
        var why: String
        var heldFully = false
        while (true) {
            if (stopRequested) { why = stopWhy; break }
            val now = clock()
            val holdLeft = limits.holdMs - (now - start)
            val listenLeft = limits.maxListenMs - (now - t0)
            if (holdLeft <= 0) { why = "hold timeout ${limits.holdMs} ms"; heldFully = true; break }
            if (listenLeft <= 0) { why = "listen limit reached"; break }
            val r = try { l.read(buf, minOf(100L, holdLeft, listenLeft).toInt()) } catch (e: IOException) {
                why = if (stopRequested) stopWhy else "read error: ${e.message}"; break
            } catch (e: InterruptedException) {
                why = stopWhy; break // stop() interrupts the thread; the CLOSE record is still written
            }
            if (r < 0) { why = "closed by peer"; break }
            if (r > 0) {
                val off = got
                got += r
                bytesIn += r
                val dumpable = (limits.hexBytesPerLink - off).coerceIn(0, r.toLong()).toInt()
                record("RX #$n off=$off len=$r" + if (dumpable > 0) " hex=${hex(buf, dumpable)}" + (if (dumpable < r) " (+${r - dumpable} not dumped)" else "") else " (not dumped)")
            }
        }
        l.close()
        current = null
        record("CLOSE #$n reason=$why bytesIn=$got bytesOut=0 durationMs=${clock() - start}")
        if (state == ObserverState.OBSERVING) state = ObserverState.LISTENING
        return heldFully
    }

    private fun finish(why: String) {
        synchronized(finishLock) {
            if (state == ObserverState.FINISHED) return
            try { acceptor.close() } catch (_: IOException) {}
            state = ObserverState.FINISHED
            reason = why
            record("FINISH reason=$why links=$links bytesIn=$bytesIn")
        }
    }

    private fun record(event: String) {
        val line = "${utc(wallClock())} $event"
        onEvent(line)
        try { sink.append(line); logLines++ } catch (e: Exception) {
            logErrors++
            lastLogError = "${e.javaClass.simpleName}: ${e.message}"
        }
    }

    private companion object {
        fun hex(b: ByteArray, n: Int) = buildString(n * 2) { for (i in 0 until n) append("%02x".format(b[i])) }
        fun utc(ms: Long): String = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss.SSS'Z'", Locale.ROOT)
            .apply { timeZone = TimeZone.getTimeZone("UTC") }.format(Date(ms))
    }
}

/**
 * Bounded append-only log: [file] plus one rotated predecessor `<file>.1`, each at most [maxBytes]. Total use is
 * therefore ≤ 2 × [maxBytes]. Errors propagate as IOException so the observer can show them.
 */
class BoundedFileSink(private val file: File, private val maxBytes: Long = 256 * 1024) : ObserveSink {
    @Synchronized override fun append(line: String) {
        val data = (line + "\n").toByteArray(Charsets.UTF_8)
        if (file.exists() && file.length() + data.size > maxBytes) {
            val old = File(file.path + ".1")
            if (old.exists() && !old.delete()) throw IOException("cannot delete ${old.name}")
            if (!file.renameTo(old)) throw IOException("cannot rotate ${file.name}")
        }
        file.parentFile?.let { if (!it.isDirectory && !it.mkdirs()) throw IOException("cannot create ${it.path}") }
        file.appendBytes(if (data.size > maxBytes) data.copyOf(maxBytes.toInt()) else data)
    }
}
