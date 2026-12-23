package com.slp.vp2companion

import android.annotation.SuppressLint
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothServerSocket
import android.bluetooth.BluetoothSocket
import android.os.SystemClock
import com.slp.pcf.ByteLink
import com.slp.pcf.LinkAcceptor
import java.io.IOException
import java.util.UUID
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit

// S0.4 (docs/58): the real byte link under the PCF stack. The unit is the RFCOMM client and finds the phone's
// service by UUID over SDP (docs/49 §2), so the phone holds a secure RFCOMM server with that service record.
// Development builds only; nothing here starts unless the "PCF · Bluetooth (dev)" mode is selected.

/** The PCF service UUID read from the 12.x package (`Drivers\BuiltIn\PCFLink\Guid`, docs/49). */
val PCF_UUID: UUID = UUID.fromString("2AA1B750-4346-420E-80CF-8F38CE1AD163")

/**
 * RFCOMM server for [PCF_UUID]. The server socket is opened lazily and reopened after Bluetooth is switched off and
 * on, so [com.slp.pcf.PcfLinkService] can keep calling [accept]. The caller must hold BLUETOOTH_CONNECT (API 31+).
 */
@SuppressLint("MissingPermission") // checked by CompanionApp before the transport is selected
class BluetoothLinkAcceptor(
    private val adapter: BluetoothAdapter,
    private val uuid: UUID = PCF_UUID,
    private val name: String = "VP2 Companion PCF",
) : LinkAcceptor {
    @Volatile private var server: BluetoothServerSocket? = null
    @Volatile private var closed = false
    @Volatile private var lastError = ""

    init { open() } // fail fast (IOException) so the transport reports Failed and the manager retries

    private fun open() {
        if (!adapter.isEnabled) throw IOException("Bluetooth is off")
        server = try {
            adapter.listenUsingRfcommWithServiceRecord(name, uuid)
        } catch (e: SecurityException) {
            throw IOException("no BLUETOOTH_CONNECT permission")
        }
    }

    override val description get() = "rfcomm ${uuid.toString().take(8)}" + if (server == null) " (waiting: $lastError)" else ""

    override fun accept(timeoutMs: Int): ByteLink? {
        if (closed) return null
        val s = server ?: try { open(); server!! } catch (e: IOException) {
            lastError = e.message ?: "error"; Thread.sleep(timeoutMs.toLong()); return null
        }
        return try {
            BluetoothByteLink(s.accept(timeoutMs.coerceAtLeast(1)))
        } catch (e: IOException) {
            // A timeout and a dead server socket (Bluetooth switched off) both arrive as IOException.
            if (!adapter.isEnabled) { lastError = "Bluetooth is off"; closeServer() }
            null
        }
    }

    private fun closeServer() {
        try { server?.close() } catch (_: IOException) {}
        server = null
    }

    override fun close() { closed = true; closeServer() }
}

/**
 * A connected RFCOMM socket as a [ByteLink]. Its InputStream has no read timeout, so a reader thread moves the
 * bytes into a queue; end of stream or a read error becomes -1.
 */
@SuppressLint("MissingPermission")
class BluetoothByteLink(private val socket: BluetoothSocket) : ByteLink {
    private val queue = LinkedBlockingQueue<ByteArray>()
    @Volatile private var eof = false
    private var leftover: ByteArray? = null
    private var off = 0
    override val description = "rfcomm ${socket.remoteDevice.name ?: "?"} ${socket.remoteDevice.address}"

    init {
        Thread({
            val buf = ByteArray(4096)
            try {
                val input = socket.inputStream
                while (true) {
                    val n = input.read(buf)
                    if (n < 0) break
                    if (n > 0) queue.add(buf.copyOf(n))
                }
            } catch (_: IOException) {
            } finally {
                eof = true
                queue.add(EOF)
            }
        }, "rfcomm-reader").apply { isDaemon = true; start() }
    }

    override fun read(buf: ByteArray, timeoutMs: Int): Int {
        val src = leftover ?: queue.poll(timeoutMs.toLong(), TimeUnit.MILLISECONDS)?.also { off = 0 } ?: return 0
        if (src === EOF) { queue.add(EOF); return -1 }
        val n = minOf(buf.size, src.size - off)
        src.copyInto(buf, 0, off, off + n)
        off += n
        leftover = if (off < src.size) src else null
        return n
    }

    override fun write(data: ByteArray) {
        if (eof) throw IOException("link closed")
        socket.outputStream.write(data)
        socket.outputStream.flush()
    }

    override fun close() = try { socket.close() } catch (_: IOException) {}

    private companion object { val EOF = ByteArray(0) }
}

/**
 * Raw RFCOMM throughput test (S0.4), on its own test-only UUID so it never collides with the PCF service.
 * Line protocol from tools/rfcomm_throughput.py: `SINK n` then n bytes (phone answers `OK <ms>`), `SOURCE n` (phone
 * sends n bytes, starting right after the line), `QUIT`. Results go to [log].
 */
@SuppressLint("MissingPermission")
class RfcommThroughputServer(
    private val adapter: BluetoothAdapter,
    private val clock: () -> Long = SystemClock::elapsedRealtime,
    private val log: (String) -> Unit,
) {
    companion object { val TEST_UUID: UUID = UUID.fromString("6F1C0B2E-5A57-4C1B-9E0B-5032AF0D7A01") }

    @Volatile private var server: BluetoothServerSocket? = null
    private var thread: Thread? = null

    fun start() {
        if (thread != null) return
        val s = adapter.listenUsingRfcommWithServiceRecord("VP2 Companion RFCOMM test", TEST_UUID)
        server = s
        log("rfcomm test: listening")
        thread = Thread({
            while (server != null) {
                val sock = try { s.accept() } catch (e: IOException) { break }
                try { serve(sock) } catch (e: IOException) { log("rfcomm test: ${e.message}") } finally { try { sock.close() } catch (_: IOException) {} }
            }
        }, "rfcomm-test").apply { isDaemon = true; start() }
    }

    fun stop() {
        try { server?.close() } catch (_: IOException) {}
        server = null
        thread = null
        log("rfcomm test: stopped")
    }

    private fun serve(sock: BluetoothSocket) {
        val input = sock.inputStream
        val out = sock.outputStream
        fun line(): String? {
            val sb = StringBuilder()
            while (true) { val c = input.read(); if (c < 0) return null; if (c == '\n'.code) return sb.toString(); sb.append(c.toChar()) }
        }
        val buf = ByteArray(8192)
        while (true) {
            val cmd = line()?.trim() ?: return
            val parts = cmd.split(" ")
            val n = parts.getOrNull(1)?.toLongOrNull() ?: 0L
            when (parts[0]) {
                "SINK" -> {
                    var left = n
                    var t0 = -1L
                    while (left > 0) {
                        val r = input.read(buf, 0, minOf(buf.size.toLong(), left).toInt())
                        if (r < 0) return
                        if (t0 < 0L) t0 = clock()
                        left -= r
                    }
                    val ms = if (t0 < 0L) 0L else (clock() - t0).coerceAtLeast(0L)
                    out.write("OK $ms\n".toByteArray()); out.flush()
                    log("rfcomm test: received $n B in $ms ms")
                }
                "SOURCE" -> {
                    val t0 = clock()
                    var left = n
                    while (left > 0) { val k = minOf(buf.size.toLong(), left).toInt(); out.write(buf, 0, k); left -= k }
                    out.flush()
                    log("rfcomm test: sent $n B in ${(clock() - t0).coerceAtLeast(0L)} ms (phone side, buffered)")
                }
                "QUIT" -> return
                else -> { out.write("ERR\n".toByteArray()); out.flush() }
            }
        }
    }
}
