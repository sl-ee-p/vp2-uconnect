// Minimal HTTP/1.1 server for the NavLink binding (docs/20 section 4): GET only, one request per
// connection, small bounded reads. Used by the loopback transport; the future PCF transport will feed
// the same RequestHandler from its own TCP endpoint.
package com.slp.navlink

import java.io.ByteArrayOutputStream
import java.io.Closeable
import java.io.IOException
import java.io.InputStream
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.net.SocketException
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors

class MiniHttpServer(port: Int, loopbackOnly: Boolean, private val handler: RequestHandler) : Closeable {
    private val socket = ServerSocket().apply {
        reuseAddress = true
        // IPv4 literal on purpose: Android's getLoopbackAddress() is ::1, but NavLink clients (and the unit,
        // whose PCF link is IPv4-only, docs/19) address 127.0.0.1 / 192.168.1.1.
        bind(InetSocketAddress(InetAddress.getByName(if (loopbackOnly) "127.0.0.1" else "0.0.0.0"), port))
    }
    private val workers: ExecutorService = Executors.newFixedThreadPool(2) { r -> Thread(r, "navlink-http").apply { isDaemon = true } }
    @Volatile private var running = false
    private var acceptor: Thread? = null

    val boundPort: Int get() = socket.localPort

    fun start() {
        running = true
        acceptor = Thread({
            while (running) {
                val s = try { socket.accept() } catch (e: IOException) { break }
                workers.execute { serve(s) }
            }
        }, "navlink-http-accept").apply { isDaemon = true; start() }
    }

    override fun close() {
        running = false
        try { socket.close() } catch (_: IOException) {}
        workers.shutdownNow()
    }

    private fun serve(s: Socket) {
        s.use { sock ->
            try {
                sock.soTimeout = 3000
                val head = readHead(sock.getInputStream()) ?: return
                val requestLine = head.lineSequence().firstOrNull().orEmpty()
                val parts = requestLine.split(' ')
                val reply = when {
                    parts.size != 3 || !parts[2].startsWith("HTTP/1.") -> HttpReply(400, Messages.err(ErrorCodes.BAD_REQUEST, "bad request line"))
                    parts[0] != "GET" -> HttpReply(405, ByteArray(0))
                    parts[1].length > MAX_TARGET -> HttpReply(400, Messages.err(ErrorCodes.BAD_REQUEST, "request target too long"))
                    else -> try {
                        handler.handle(parts[1])
                    } catch (e: RuntimeException) {
                        HttpReply(500, Messages.err(ErrorCodes.INTERNAL, "handler failure"))
                    }
                }
                write(sock, reply)
            } catch (e: SocketException) {
                // client went away
            } catch (e: IOException) {
                // timeout or reset: nothing to answer
            }
        }
    }

    /** Request line + headers up to the blank line, or null if the peer closed early. Bounded to 8 KB. */
    private fun readHead(input: InputStream): String? {
        val buf = ByteArrayOutputStream()
        var state = 0
        while (buf.size() < 8192) {
            val b = input.read()
            if (b < 0) return null
            buf.write(b)
            state = when {
                b == '\r'.code && (state == 0 || state == 2) -> state + 1
                b == '\n'.code && (state == 1 || state == 3) -> state + 1
                else -> 0
            }
            if (state == 4) return buf.toString("ISO-8859-1")
        }
        return null
    }

    private fun write(sock: Socket, r: HttpReply) {
        val head = StringBuilder()
            .append("HTTP/1.1 ").append(r.status).append(' ').append(reason(r.status)).append("\r\n")
            .append("Content-Type: ").append(r.contentType).append("\r\n")
            .append("Content-Length: ").append(r.body.size).append("\r\n")
            .append("Cache-Control: no-store\r\n")
            .append("Connection: close\r\n\r\n")
        val out = sock.getOutputStream()
        out.write(head.toString().toByteArray(Charsets.ISO_8859_1))
        out.write(r.body)
        out.flush()
    }

    companion object {
        const val MAX_TARGET = 2048

        fun reason(status: Int) = when (status) {
            200 -> "OK"; 400 -> "Bad Request"; 404 -> "Not Found"; 405 -> "Method Not Allowed"; 410 -> "Gone"
            426 -> "Upgrade Required"; 500 -> "Internal Server Error"; 503 -> "Service Unavailable"
            else -> "Status"
        }
    }
}
