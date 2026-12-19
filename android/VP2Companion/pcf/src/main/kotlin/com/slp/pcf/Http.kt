// HTTP/1.1 over one TcpConnection (docs/54 section 4): incremental request parsing with bounds, keep-alive and
// pipelining, bodies by Content-Length only. Knows nothing about PCF routes (Pcf.kt) or NavLink.
package com.slp.pcf

import java.io.ByteArrayOutputStream

class HttpRequest(
    val method: String,
    val target: String,
    val version: String,
    val headers: List<Pair<String, String>>,
    val body: ByteArray,
) {
    /** Last value of a header, case-insensitive. */
    fun header(name: String): String? = headers.lastOrNull { it.first.equals(name, ignoreCase = true) }?.second

    val keepAlive: Boolean
        get() {
            val c = header("Connection")?.lowercase().orEmpty()
            return if (version == "HTTP/1.0") "keep-alive" in c else "close" !in c
        }
}

class HttpResponse(val status: Int, val headers: List<Pair<String, String>> = emptyList(), val body: ByteArray = ByteArray(0)) {
    fun encode(keepAlive: Boolean): ByteArray {
        val h = StringBuilder("HTTP/1.1 ").append(status).append(' ').append(reason(status)).append("\r\n")
        for ((k, v) in headers) h.append(k).append(": ").append(v).append("\r\n")
        h.append("Content-Length: ").append(body.size).append("\r\n")
        h.append("Connection: ").append(if (keepAlive) "keep-alive" else "close").append("\r\n\r\n")
        return h.toString().toByteArray(Charsets.ISO_8859_1) + body
    }

    companion object {
        fun reason(status: Int) = when (status) {
            200 -> "OK"; 400 -> "Bad Request"; 404 -> "Not Found"; 405 -> "Method Not Allowed"; 410 -> "Gone"
            413 -> "Content Too Large"; 414 -> "URI Too Long"; 426 -> "Upgrade Required"; 431 -> "Request Header Fields Too Large"
            500 -> "Internal Server Error"; 501 -> "Not Implemented"; 502 -> "Bad Gateway"; 503 -> "Service Unavailable"
            505 -> "HTTP Version Not Supported"
            else -> "Status"
        }
    }
}

sealed class HttpParse {
    object NeedMore : HttpParse()
    class Ok(val request: HttpRequest) : HttpParse()
    /** The stream cannot be trusted any more: answer [status] and close the connection. */
    class Error(val status: Int, val reason: String) : HttpParse()
}

class HttpRequestParser(val maxHead: Int = 8192, val maxBody: Int = 64 * 1024, val maxTarget: Int = 2048) {
    private val buf = ByteArrayOutputStream()
    private var pending: Pair<HttpRequest, Int>? = null     // head parsed, waiting for the body

    fun feed(data: ByteArray) = buf.write(data)

    val buffered get() = buf.size()

    fun next(): HttpParse {
        var bytes = buf.toByteArray()
        pending?.let { (req, need) ->
            if (bytes.size < need) return HttpParse.NeedMore
            pending = null
            consume(need)
            return HttpParse.Ok(HttpRequest(req.method, req.target, req.version, req.headers, bytes.copyOf(need)))
        }
        // RFC 9112 2.2: ignore empty lines before the request line.
        var start = 0
        while (start + 1 < bytes.size && bytes[start] == CR && bytes[start + 1] == LF) start += 2
        if (start > 0) { consume(start); bytes = buf.toByteArray() }
        val end = indexOfHeadEnd(bytes)
        if (end < 0) return if (bytes.size > maxHead) HttpParse.Error(431, "head too large") else HttpParse.NeedMore
        if (end + 4 > maxHead) return HttpParse.Error(431, "head too large")
        consume(end + 4)
        val head = String(bytes, 0, end, Charsets.ISO_8859_1)
        val lines = head.split("\r\n")
        val parts = lines[0].split(' ')
        if (parts.size != 3 || parts[0].isEmpty() || parts[1].isEmpty() || !parts[0].all { it in TCHAR }) return HttpParse.Error(400, "bad request line")
        if (!parts[2].startsWith("HTTP/1.")) return HttpParse.Error(if (parts[2].startsWith("HTTP/")) 505 else 400, "bad version")
        if (parts[1].length > maxTarget) return HttpParse.Error(414, "target too long")
        if (parts[1].any { it.code <= 0x20 || it.code >= 0x7F }) return HttpParse.Error(400, "bad target")
        val headers = ArrayList<Pair<String, String>>()
        for (ln in lines.drop(1)) {
            if (ln.isEmpty()) return HttpParse.Error(400, "bad header")
            if (ln[0] == ' ' || ln[0] == '\t') return HttpParse.Error(400, "obsolete line folding")
            val c = ln.indexOf(':')
            if (c <= 0) return HttpParse.Error(400, "bad header")
            val name = ln.substring(0, c)
            if (!name.all { it in TCHAR }) return HttpParse.Error(400, "bad header name")
            headers.add(name to ln.substring(c + 1).trim(' ', '\t'))
        }
        val req = HttpRequest(parts[0], parts[1], parts[2], headers, ByteArray(0))
        if (req.header("Transfer-Encoding") != null) return HttpParse.Error(501, "transfer-encoding not supported")
        val lengths = headers.filter { it.first.equals("Content-Length", true) }.map { it.second }.distinct()
        if (lengths.size > 1) return HttpParse.Error(400, "conflicting Content-Length")
        val n = lengths.firstOrNull()?.let { v -> if (v.isEmpty() || !v.all { it in '0'..'9' } || v.length > 9) return HttpParse.Error(400, "bad Content-Length"); v.toInt() } ?: 0
        if (n > maxBody) return HttpParse.Error(413, "body too large")
        if (n == 0) return HttpParse.Ok(req)
        pending = req to n
        return next()
    }

    private fun consume(n: Int) {
        val all = buf.toByteArray()
        buf.reset()
        buf.write(all, n, all.size - n)
    }

    private fun indexOfHeadEnd(b: ByteArray): Int {
        for (i in 0..b.size - 4) if (b[i] == CR && b[i + 1] == LF && b[i + 2] == CR && b[i + 3] == LF) return i
        return -1
    }

    private companion object {
        const val CR = '\r'.code.toByte()
        const val LF = '\n'.code.toByte()
        val TCHAR = (('a'..'z') + ('A'..'Z') + ('0'..'9') + "!#$%&'*+-.^_`|~".toList()).toSet()
    }
}

/**
 * Serves one TCP connection: requests are answered in order (pipelining allowed), the connection stays open unless
 * the client asks to close or the stream is broken. [handler] must not throw; a throw becomes 500.
 */
class HttpServerConnection(val tcp: TcpConnection, private val handler: (HttpRequest) -> HttpResponse) {
    private val parser = HttpRequestParser()
    private var closing = false
    var requests = 0
        private set
    var errors = 0
        private set

    val finished get() = tcp.isClosed

    fun step() {
        if (tcp.isClosed) return
        val data = tcp.read()
        if (data.isNotEmpty() && !closing) parser.feed(data)
        // Backpressure: do not queue more replies than the peer has room to take soon.
        var drained = false
        while (!closing && tcp.unacknowledged < 64 * 1024) {
            when (val r = parser.next()) {
                is HttpParse.NeedMore -> { drained = true; break }
                is HttpParse.Ok -> {
                    requests++
                    val resp = try { handler(r.request) } catch (e: RuntimeException) { HttpResponse(500) }
                    val keep = r.request.keepAlive
                    tcp.write(resp.encode(keep))
                    if (!keep) { closing = true; tcp.close() }
                }
                is HttpParse.Error -> {
                    errors++
                    tcp.write(HttpResponse(r.status, listOf("Content-Type" to "text/plain"), r.reason.toByteArray()).encode(false))
                    closing = true
                    tcp.close()
                }
            }
        }
        // The client half-closed: answer what was complete, then close (a partial request is discarded).
        if (tcp.peerClosed && !closing && drained) { closing = true; tcp.close() }
    }
}
