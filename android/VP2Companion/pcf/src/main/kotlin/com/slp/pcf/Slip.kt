// SLIP framing, RFC 1055 (docs/53 section 2). Framing only: it knows nothing about IP, TCP, HTTP or the link.
// The 12.x unit dials its PCF link with RASENTRY.dwFramingProtocol = RASFP_Slip and no IP header compression,
// so every frame carries one raw IPv4 datagram (docs/49 section 3, CONFIRMED).
package com.slp.pcf

import java.io.ByteArrayOutputStream

object Slip {
    const val END = 0xC0
    const val ESC = 0xDB
    const val ESC_END = 0xDC
    const val ESC_ESC = 0xDD

    /** RASENTRY.dwFrameSize of the 12.x PCF entry (docs/49 section 3); used as the default receive bound. */
    const val DEFAULT_MAX_FRAME = 4096

    /**
     * One frame. [leadingEnd] follows RFC 1055's advice to flush line noise before the packet (the receiver drops
     * the resulting empty frame). Worst case output is 2 * size + 2 bytes.
     */
    fun encode(packet: ByteArray, off: Int = 0, len: Int = packet.size - off, leadingEnd: Boolean = true): ByteArray {
        val out = ByteArrayOutputStream(len + len / 16 + 2)
        if (leadingEnd) out.write(END)
        for (i in off until off + len) {
            when (val b = packet[i].toInt() and 0xFF) {
                END -> { out.write(ESC); out.write(ESC_END) }
                ESC -> { out.write(ESC); out.write(ESC_ESC) }
                else -> out.write(b)
            }
        }
        out.write(END)
        return out.toByteArray()
    }
}

/** What to do with ESC followed by anything other than ESC_END/ESC_ESC (RFC 1055 calls it a protocol violation). */
enum class BadEscapePolicy {
    /** Drop the whole frame (default; also what tools/pcf_sim.py does). IP checksums would catch most cases anyway. */
    DROP_FRAME,
    /** RFC 1055 sample code: keep the byte as it is. */
    KEEP_BYTE,
}

class SlipStats {
    var bytesIn = 0L
    var frames = 0L
    var emptyFrames = 0L
    var badEscapes = 0L
    var oversized = 0L
    var discarded = 0L       // partial frames thrown away by discardPartial() (e.g. the DCC text)
    val dropped get() = badEscapes + oversized

    override fun toString() = "frames=$frames empty=$emptyFrames badEsc=$badEscapes oversized=$oversized discarded=$discarded"
}

/**
 * Streaming decoder. Input may arrive in arbitrary pieces (RFCOMM gives a byte stream, not frames); a frame is
 * delivered when its terminating END arrives. Errors affect only the frame they occur in: the next END resyncs.
 * Bytes before the very first END are treated as a frame too (RFC 1055 does not require a leading END).
 */
class SlipDecoder(
    val maxFrame: Int = Slip.DEFAULT_MAX_FRAME,
    val badEscape: BadEscapePolicy = BadEscapePolicy.DROP_FRAME,
) {
    init { require(maxFrame > 0) }

    val stats = SlipStats()
    private var buf = ByteArray(minOf(maxFrame, 2048))
    private var n = 0
    private var esc = false
    private var bad = false          // frame already lost: skip to the next END
    private var oversize = false

    /** Bytes of the frame in progress (0 between frames). */
    val partialLength get() = n

    fun feed(data: ByteArray, off: Int = 0, len: Int = data.size - off, sink: (ByteArray) -> Unit) {
        stats.bytesIn += len
        for (i in off until off + len) {
            var b = data[i].toInt() and 0xFF
            if (b == Slip.END) {
                when {
                    oversize -> stats.oversized++
                    bad -> stats.badEscapes++
                    esc -> stats.badEscapes++                  // ESC END: frame truncated by the sender
                    n == 0 -> stats.emptyFrames++
                    else -> { stats.frames++; sink(buf.copyOf(n)) }
                }
                reset()
                continue
            }
            if (bad || oversize) continue
            if (esc) {
                esc = false
                b = when (b) {
                    Slip.ESC_END -> Slip.END
                    Slip.ESC_ESC -> Slip.ESC
                    else -> if (badEscape == BadEscapePolicy.KEEP_BYTE) b else { bad = true; continue }
                }
            } else if (b == Slip.ESC) {
                esc = true
                continue
            }
            if (n >= maxFrame) { oversize = true; continue }
            if (n == buf.size) buf = buf.copyOf(minOf(maxFrame, buf.size * 2))
            buf[n++] = b.toByte()
        }
    }

    fun feed(data: ByteArray): List<ByteArray> {
        val out = ArrayList<ByteArray>()
        feed(data, 0, data.size) { out.add(it) }
        return out
    }

    /** Forget the frame in progress (used when bytes already fed turn out to be link text, not SLIP). */
    fun discardPartial() {
        if (n > 0 || esc || bad || oversize) stats.discarded++
        reset()
    }

    private fun reset() { n = 0; esc = false; bad = false; oversize = false }
}
