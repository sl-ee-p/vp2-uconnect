// Minimal TCP (RFC 9293 subset) for the SLIP link, both ends: passive open for the phone's port 80, active open
// for the virtual VP2. Scope and limits: docs/53 sections 4-5. Sequence arithmetic is modulo 2^32 (Kotlin Int).
package com.slp.pcf

class TcpConfig(
    /** MSS we announce. The unit's SLIP MTU is UNK (frame size 4096, doc 49); 1460 keeps datagrams well under it. */
    val mss: Int = 1460,
    val receiveBuffer: Int = 16 * 1024,
    val rtoInitialMs: Long = 1000,
    val rtoMinMs: Long = 1000,
    val rtoMaxMs: Long = 30_000,
    val maxRetries: Int = 6,
    val timeWaitMs: Long = 2000,
    val maxConnections: Int = 16,
) {
    init { require(mss in 64..65495 && receiveBuffer in 1..65535) }
}

class TcpSegment(
    val src: Int, val dst: Int, val srcPort: Int, val dstPort: Int,
    val seq: Int, val ackNum: Int, val flags: Int, val window: Int, val mss: Int, val payload: ByteArray,
) {
    val syn get() = flags and SYN != 0
    val ack get() = flags and ACK != 0
    val fin get() = flags and FIN != 0
    val rst get() = flags and RST != 0
    /** Sequence space the segment occupies (SYN and FIN count one each). */
    val seqLength get() = payload.size + (if (syn) 1 else 0) + (if (fin) 1 else 0)

    companion object {
        const val FIN = 0x01; const val SYN = 0x02; const val RST = 0x04; const val PSH = 0x08; const val ACK = 0x10

        fun parse(p: Ipv4Packet): TcpSegment {
            val r = p.raw
            val o = p.payloadOffset
            val len = p.payloadLength
            if (len < 20) throw PacketException("short TCP")
            val pseudo = Checksum.sum(r, 12, 8, (Ipv4.TCP + len).toLong())
            if (Checksum.finish(Checksum.sum(r, o, len, pseudo)) != 0) throw PacketException("bad TCP checksum")
            val doff = (r.u8(o + 12) ushr 4) * 4
            if (doff < 20 || doff > len) throw PacketException("bad TCP offset")
            var mss = -1
            var i = o + 20
            val end = o + doff
            while (i < end) {
                val kind = r.u8(i)
                if (kind == 0) break
                if (kind == 1) { i++; continue }
                if (i + 1 >= end) break
                val l = r.u8(i + 1)
                if (l < 2 || i + l > end) break
                if (kind == 2 && l == 4) mss = r.u16(i + 2)
                i += l
            }
            return TcpSegment(p.src, p.dst, r.u16(o), r.u16(o + 2), r.u32(o + 4), r.u32(o + 8), r.u8(o + 13), r.u16(o + 14),
                mss, r.copyOfRange(o + doff, o + len))
        }

        /** TCP header + payload with checksum (no IP header). [mss] < 0 = no option. */
        fun build(src: Int, dst: Int, sport: Int, dport: Int, seq: Int, ack: Int, flags: Int, window: Int, mss: Int, payload: ByteArray): ByteArray {
            val hl = if (mss >= 0) 24 else 20
            val s = ByteArray(hl + payload.size)
            s.put16(0, sport); s.put16(2, dport); s.put32(4, seq); s.put32(8, ack)
            s[12] = ((hl / 4) shl 4).toByte()
            s[13] = flags.toByte()
            s.put16(14, window.coerceIn(0, 65535))
            if (mss >= 0) { s[20] = 2; s[21] = 4; s.put16(22, mss) }
            payload.copyInto(s, hl)
            val pseudo = ByteArray(8).also { it.put32(0, src); it.put32(4, dst) }
            s.put16(16, Checksum.finish(Checksum.sum(s, 0, s.size, Checksum.sum(pseudo, 0, 8, (Ipv4.TCP + s.size).toLong()))))
            return s
        }
    }
}

/** Growable FIFO of bytes. */
internal class ByteQueue {
    private var buf = ByteArray(1024)
    private var head = 0
    var size = 0
        private set

    fun append(src: ByteArray, off: Int = 0, len: Int = src.size - off) {
        if (len == 0) return
        if (head + size + len > buf.size) {
            val need = size + len
            val nb = if (need > buf.size / 2) ByteArray(maxOf(buf.size * 2, need)) else buf
            buf.copyInto(nb, 0, head, head + size)
            buf = nb; head = 0
        }
        src.copyInto(buf, head + size, off, off + len)
        size += len
    }

    fun copy(from: Int, len: Int): ByteArray = buf.copyOfRange(head + from, head + from + len)

    fun drop(n: Int) {
        val k = minOf(n, size)
        head += k; size -= k
        if (size == 0) head = 0
    }

    fun takeAll(): ByteArray = copy(0, size).also { drop(size) }
}

enum class TcpState { SYN_SENT, SYN_RECEIVED, ESTABLISHED, FIN_WAIT_1, FIN_WAIT_2, CLOSE_WAIT, CLOSING, LAST_ACK, TIME_WAIT, CLOSED }

class TcpConnection internal constructor(
    private val stack: IpStack,
    val localPort: Int,
    val remoteAddr: Int,
    val remotePort: Int,
    private val iss: Int,
) {
    private val cfg = stack.config.tcp
    var state = TcpState.CLOSED
        private set
    /** Why the connection ended abnormally ("reset", "timeout", "link down", ...), or null. */
    var error: String? = null
        private set
    /** The peer sent FIN: no more data will arrive. */
    var peerClosed = false
        private set

    // send side
    private var sndUna = iss
    private var sndNxt = iss
    private var sndWnd = 0
    private var peerMss = 536
    private var synAcked = false
    private val out = ByteQueue()
    private var dataStart = iss + 1           // sequence number of out[0]
    private var finQueued = false
    private var finAcked = false
    private var timerAt = -1L
    private var retries = 0
    private var rto = cfg.rtoInitialMs
    private var srtt = -1L
    private var rttvar = 0L
    private var timing = false
    private var timedSeq = 0
    private var timedAt = 0L
    private var probe = false
    private var timeWaitUntil = -1L

    // receive side
    private var irs = 0
    private var rcvNxt = 0
    private val rx = ByteQueue()
    private var lastAdvertised = 0

    val isClosed get() = state == TcpState.CLOSED
    /** Bytes received and not yet read. */
    val available get() = rx.size
    /** Bytes written and not yet acknowledged by the peer. */
    val unacknowledged get() = out.size
    val retransmitTimeoutMs get() = rto

    private fun rcvWnd() = (cfg.receiveBuffer - rx.size).coerceAtLeast(0)

    // ------------------------------------------------------------------ opening

    internal fun openActive() {
        state = TcpState.SYN_SENT
        output()
    }

    internal fun openPassive(syn: TcpSegment) {
        irs = syn.seq
        rcvNxt = syn.seq + 1
        peerMss = if (syn.mss > 0) syn.mss else 536
        sndWnd = syn.window
        state = TcpState.SYN_RECEIVED
        output()
    }

    // ------------------------------------------------------------------ application interface

    /** Queue bytes for sending. False when the connection can no longer send. */
    fun write(data: ByteArray): Boolean {
        if (finQueued || state !in WRITABLE) return false
        out.append(data)
        output()
        return true
    }

    /** All bytes received so far (in order). */
    fun read(): ByteArray {
        val d = rx.takeAll()
        // Window update when reading opened a significant amount of space (avoids a stalled zero window).
        if (d.isNotEmpty() && state !in DEAD && rcvWnd() - lastAdvertised >= minOf(cfg.mss, cfg.receiveBuffer / 2)) sendAck()
        return d
    }

    /** Orderly close: FIN after all queued data. */
    fun close() {
        when (state) {
            TcpState.SYN_SENT -> { state = TcpState.CLOSED; stack.forget(this); return }
            TcpState.SYN_RECEIVED, TcpState.ESTABLISHED -> state = TcpState.FIN_WAIT_1
            TcpState.CLOSE_WAIT -> state = TcpState.LAST_ACK
            else -> return
        }
        finQueued = true
        output()
    }

    /** Abortive close: RST now. */
    fun abort(reason: String = "aborted") {
        if (state != TcpState.CLOSED && state != TcpState.SYN_SENT && state != TcpState.TIME_WAIT) {
            emit(sndNxt, TcpSegment.RST or TcpSegment.ACK, IpStack.EMPTY)
            stack.stats.rstSent++
        }
        end(reason)
    }

    internal fun vanish(reason: String) {
        if (state != TcpState.CLOSED) { error = error ?: reason; state = TcpState.CLOSED }
    }

    private fun end(reason: String?) {
        if (reason != null && error == null) error = reason
        state = TcpState.CLOSED
        timerAt = -1
        stack.forget(this)
    }

    // ------------------------------------------------------------------ output

    private fun emit(seq: Int, flags: Int, payload: ByteArray, mss: Int = -1) {
        val w = rcvWnd()
        lastAdvertised = w
        val ack = if (flags and TcpSegment.ACK != 0) rcvNxt else 0
        stack.send(remoteAddr, Ipv4.TCP, TcpSegment.build(stack.localAddr, remoteAddr, localPort, remotePort, seq, ack, flags, w, mss, payload))
    }

    private fun sendAck() = emit(sndNxt, TcpSegment.ACK, IpStack.EMPTY)

    private fun armTimer() { if (timerAt < 0) timerAt = stack.now + rto }

    /** Send whatever the state, the peer window and the queue allow (go-back-N restarts from SND.UNA). */
    private fun output() {
        if (!synAcked) {
            if (sndNxt == iss && (state == TcpState.SYN_SENT || state == TcpState.SYN_RECEIVED || state == TcpState.FIN_WAIT_1)) {
                val f = if (state == TcpState.SYN_SENT) TcpSegment.SYN else TcpSegment.SYN or TcpSegment.ACK
                emit(iss, f, IpStack.EMPTY, cfg.mss)
                sndNxt = iss + 1
                armTimer()
            }
            return
        }
        if (state !in SENDING) return
        while (true) {
            val sent = sndNxt - dataStart
            val unsent = out.size - sent
            if (unsent > 0) {
                var wnd = sndWnd - (sndNxt - sndUna)
                if (wnd <= 0 && probe && sndNxt == sndUna) wnd = 1
                val n = minOf(unsent, peerMss, wnd)
                if (n <= 0) {
                    if (sndNxt == sndUna) armTimer()      // zero window: persist probe on the timer
                    break
                }
                probe = false
                emit(sndNxt, TcpSegment.ACK or TcpSegment.PSH, out.copy(sent, n))
                if (!timing) { timing = true; timedSeq = sndNxt + n; timedAt = stack.now }
                sndNxt += n
                armTimer()
                continue
            }
            if (finQueued && sent == out.size) {
                emit(sndNxt, TcpSegment.FIN or TcpSegment.ACK, IpStack.EMPTY)
                sndNxt += 1
                armTimer()
            }
            break
        }
    }

    // ------------------------------------------------------------------ timers

    internal fun tick() {
        val now = stack.now
        if (state == TcpState.TIME_WAIT) {
            if (now >= timeWaitUntil) end(null)
            return
        }
        if (timerAt < 0 || now < timerAt || state == TcpState.CLOSED) return
        timerAt = -1
        val inFlight = sndNxt != sndUna
        val zeroWindow = synAcked && out.size > sndNxt - dataStart && sndWnd == 0
        if (!inFlight && !zeroWindow) return
        if (++retries > cfg.maxRetries) {
            stack.stats.timeouts++
            abort("timeout")
            return
        }
        rto = minOf(rto * 2, cfg.rtoMaxMs)
        timing = false                                 // Karn: no RTT sample from retransmitted data
        if (inFlight) {
            stack.stats.retransmissions++
            sndNxt = if (synAcked) sndUna else iss
        } else probe = true
        output()
        armTimer()
    }

    // ------------------------------------------------------------------ input

    internal fun onSegment(s: TcpSegment) {
        if (state == TcpState.SYN_SENT) { onSynSent(s); return }
        // A retransmitted SYN while our SYN-ACK is unacknowledged (it was lost): send the SYN-ACK again.
        if (s.syn && !s.ack && s.seq == irs) {
            if (state == TcpState.SYN_RECEIVED) { sndNxt = iss; output() } else sendAck()
            return
        }
        if (!acceptable(s)) {
            if (!s.rst) {
                // Old segment (e.g. after the peer went back N): still learn from its ACK field, then re-ACK.
                if (s.ack && rcvNxt - s.seq in 1 until 65536 && synAcked) onAck(s)
                if (state != TcpState.CLOSED) sendAck()
            }
            return
        }
        if (s.rst) { stack.stats.resets++; end("reset"); return }
        if (s.syn) {                                    // SYN inside the window of a synchronised connection
            abort("unexpected SYN")
            return
        }
        if (!s.ack) return
        if (state == TcpState.SYN_RECEIVED) {
            if (s.ackNum - sndUna <= 0 || s.ackNum - sndNxt > 0) { stack.reset(s); return }
            state = TcpState.ESTABLISHED
        }
        onAck(s)
        if (state == TcpState.CLOSED) return
        var needAck = false
        var fin = s.fin
        val data = s.payload
        if (data.isNotEmpty() && state in RECEIVING) {
            val skip = rcvNxt - s.seq
            if (skip < 0) {
                needAck = true; fin = false              // ahead of RCV.NXT: no reassembly, ask again
            } else if (skip < data.size) {
                val n = minOf(data.size - skip, rcvWnd())
                rx.append(data, skip, n)
                rcvNxt += n
                needAck = true
                if (skip + n < data.size) fin = false
            } else needAck = true
        }
        if (fin && s.seq + data.size == rcvNxt && state in RECEIVING) {
            rcvNxt += 1
            peerClosed = true
            needAck = true
            when (state) {
                TcpState.ESTABLISHED -> state = TcpState.CLOSE_WAIT
                TcpState.FIN_WAIT_1 -> if (finAcked) enterTimeWait() else state = TcpState.CLOSING
                TcpState.FIN_WAIT_2 -> enterTimeWait()
                else -> {}
            }
        }
        if (needAck) sendAck()
        output()
    }

    private fun onSynSent(s: TcpSegment) {
        if (s.ack && s.ackNum != iss + 1) { if (!s.rst) stack.reset(s); return }
        if (s.rst) { if (s.ack) { stack.stats.resets++; end("refused") }; return }
        if (!s.syn || !s.ack) return
        irs = s.seq
        rcvNxt = s.seq + 1
        peerMss = if (s.mss > 0) s.mss else 536
        synAcked = true
        sndUna = s.ackNum
        sndWnd = s.window
        retries = 0
        timerAt = -1
        state = TcpState.ESTABLISHED
        sendAck()
        output()
    }

    private fun acceptable(s: TcpSegment): Boolean {
        val len = s.seqLength
        val wnd = rcvWnd()
        val off = s.seq - rcvNxt
        return when {
            len == 0 && wnd == 0 -> off == 0
            len == 0 -> off in 0 until wnd
            wnd == 0 -> false
            else -> off in 0 until wnd || (s.seq + len - 1 - rcvNxt) in 0 until wnd || (off < 0 && s.seq + len - rcvNxt > 0)
        }
    }

    private fun onAck(s: TcpSegment) {
        val a = s.ackNum
        if (a - sndNxt > 0) { sendAck(); return }       // acknowledges something never sent
        if (a - sndUna >= 0) sndWnd = s.window
        if (a - sndUna <= 0) return
        if (!synAcked) synAcked = true
        var acked = a - dataStart
        if (acked > 0) {
            val d = minOf(acked, out.size)
            out.drop(d)
            dataStart += d
            acked -= d
            if (finQueued && acked >= 1 && out.size == 0) finAcked = true
        }
        sndUna = a
        if (timing && a - timedSeq >= 0) { sampleRtt(stack.now - timedAt); timing = false }
        retries = 0
        timerAt = -1
        if (sndNxt != sndUna) armTimer()
        if (finAcked) when (state) {
            TcpState.FIN_WAIT_1 -> state = TcpState.FIN_WAIT_2
            TcpState.CLOSING -> enterTimeWait()
            TcpState.LAST_ACK -> end(null)
            else -> {}
        }
    }

    /** RFC 6298 estimator; the clock granularity is the tick (G = 10 ms). */
    private fun sampleRtt(r: Long) {
        if (srtt < 0) { srtt = r; rttvar = r / 2 } else {
            rttvar = (3 * rttvar + kotlin.math.abs(srtt - r)) / 4
            srtt = (7 * srtt + r) / 8
        }
        rto = (srtt + maxOf(10L, 4 * rttvar)).coerceIn(cfg.rtoMinMs, cfg.rtoMaxMs)
    }

    private fun enterTimeWait() {
        state = TcpState.TIME_WAIT
        timerAt = -1
        timeWaitUntil = stack.now + cfg.timeWaitMs
    }

    override fun toString() = "tcp ${IpAddr.format(remoteAddr)}:$remotePort->:$localPort $state"

    private companion object {
        val WRITABLE = setOf(TcpState.SYN_SENT, TcpState.SYN_RECEIVED, TcpState.ESTABLISHED, TcpState.CLOSE_WAIT)
        val SENDING = setOf(TcpState.ESTABLISHED, TcpState.CLOSE_WAIT, TcpState.FIN_WAIT_1, TcpState.CLOSING, TcpState.LAST_ACK)
        val RECEIVING = setOf(TcpState.ESTABLISHED, TcpState.FIN_WAIT_1, TcpState.FIN_WAIT_2)
        val DEAD = setOf(TcpState.CLOSED, TcpState.TIME_WAIT)
    }
}
