// Minimal IPv4 + ICMP echo for the point-to-point SLIP link (docs/53 section 4). No routing, no fragments,
// no options on output, no ARP (SLIP has no link addresses). TCP lives in Tcp.kt.
package com.slp.pcf

import kotlin.random.Random

object IpAddr {
    /** Phone side of the PCF link: gateway and proxy address the 12.x unit uses (docs/49, CONFIRMED). */
    val PHONE = parse("192.168.1.1")
    /** The unit's fixed address: RasIpA..D = 2,1,A8,C0 (docs/49, CONFIRMED). */
    val UNIT = parse("192.168.1.2")

    fun parse(s: String): Int {
        val p = s.split('.')
        require(p.size == 4) { "bad IPv4 address $s" }
        return p.fold(0) { acc, x -> val v = x.toInt(); require(v in 0..255); (acc shl 8) or v }
    }

    fun format(a: Int) = "${a ushr 24 and 0xFF}.${a ushr 16 and 0xFF}.${a ushr 8 and 0xFF}.${a and 0xFF}"
}

/** RFC 1071 Internet checksum. */
object Checksum {
    fun sum(data: ByteArray, off: Int, len: Int, initial: Long = 0): Long {
        var s = initial
        var i = off
        val end = off + len
        while (i + 1 < end) { s += ((data[i].toInt() and 0xFF) shl 8) or (data[i + 1].toInt() and 0xFF); i += 2 }
        if (i < end) s += (data[i].toInt() and 0xFF) shl 8
        return s
    }

    fun finish(sum: Long): Int {
        var s = sum
        while (s ushr 16 != 0L) s = (s and 0xFFFF) + (s ushr 16)
        return s.toInt().inv() and 0xFFFF
    }

    fun of(data: ByteArray, off: Int = 0, len: Int = data.size - off) = finish(sum(data, off, len))
}

class PacketException(val reason: String) : Exception(reason)

class Ipv4Packet(
    val raw: ByteArray,
    val headerLength: Int,
    val totalLength: Int,
    val protocol: Int,
    val src: Int,
    val dst: Int,
    val id: Int,
) {
    val payloadOffset get() = headerLength
    val payloadLength get() = totalLength - headerLength
}

internal fun ByteArray.u8(i: Int) = this[i].toInt() and 0xFF
internal fun ByteArray.u16(i: Int) = (u8(i) shl 8) or u8(i + 1)
internal fun ByteArray.u32(i: Int) = (u16(i) shl 16) or u16(i + 2)
internal fun ByteArray.put16(i: Int, v: Int) { this[i] = (v ushr 8).toByte(); this[i + 1] = v.toByte() }
internal fun ByteArray.put32(i: Int, v: Int) { put16(i, v ushr 16); put16(i + 2, v) }

object Ipv4 {
    const val ICMP = 1
    const val TCP = 6
    const val UDP = 17

    /** Parse and verify one datagram. Throws [PacketException] for anything the link must drop. */
    fun parse(raw: ByteArray): Ipv4Packet {
        if (raw.size < 20) throw PacketException("short")
        if (raw.u8(0) ushr 4 != 4) throw PacketException("not IPv4")
        val ihl = (raw.u8(0) and 0x0F) * 4
        val total = raw.u16(2)
        if (ihl < 20 || ihl > raw.size) throw PacketException("bad header length")
        if (total < ihl || total > raw.size) throw PacketException("bad total length")
        if (Checksum.of(raw, 0, ihl) != 0) throw PacketException("bad IPv4 checksum")
        if (raw.u16(6) and 0x3FFF != 0) throw PacketException("fragment")
        return Ipv4Packet(raw, ihl, total, raw.u8(9), raw.u32(12), raw.u32(16), raw.u16(4))
    }

    fun build(src: Int, dst: Int, protocol: Int, payload: ByteArray, id: Int, ttl: Int = 64): ByteArray {
        val p = ByteArray(20 + payload.size)
        p[0] = 0x45
        p.put16(2, p.size)
        p.put16(4, id)
        p.put16(6, 0x4000)          // DF
        p[8] = ttl.toByte()
        p[9] = protocol.toByte()
        p.put32(12, src)
        p.put32(16, dst)
        p.put16(10, Checksum.of(p, 0, 20))
        payload.copyInto(p, 20)
        return p
    }
}

class IpConfig(
    val answerPing: Boolean = true,
    val tcp: TcpConfig = TcpConfig(),
    /** RST for segments that match no connection or listener (RFC 9293). Off = silently ignored (M4 guarded mode). */
    val resetUnknown: Boolean = true,
    /** If set, TCP segments from any other source address are silently ignored (no RST, no connection). */
    val allowedPeer: Int? = null,
    /**
     * Last check on every outgoing datagram (dst, protocol, IP payload); false = dropped and counted in
     * [IpStats.guardDrops]. M4: only TCP from port 80 to the unit may leave.
     */
    val outputGuard: ((dst: Int, protocol: Int, payload: ByteArray) -> Boolean)? = null,
    /** Destinations that must never be answered; datagrams to them are counted in [IpStats.neverAnswer] (and dropped as wrongDst). */
    val neverAnswer: Set<Int> = emptySet(),
)

class IpStats {
    var packetsIn = 0L; var packetsOut = 0L; var bytesOut = 0L
    var badPackets = 0L; var fragments = 0L; var wrongDst = 0L
    var icmpEchoes = 0L; var otherProtocol = 0L
    var tcpSegments = 0L; var badTcp = 0L; var rstSent = 0L; var retransmissions = 0L
    var accepted = 0L; var refused = 0L; var timeouts = 0L; var resets = 0L
    var silentDrops = 0L; var guardDrops = 0L; var neverAnswer = 0L
    val lastError get() = lastBad
    internal var lastBad = ""

    override fun toString() = "in=$packetsIn out=$packetsOut bad=$badPackets frag=$fragments wrongDst=$wrongDst ping=$icmpEchoes " +
        "other=$otherProtocol badTcp=$badTcp rst=$rstSent retx=$retransmissions acc=$accepted ref=$refused tmo=$timeouts" +
        " silent=$silentDrops guard=$guardDrops never=$neverAnswer"
}

/**
 * One end of the SLIP link at the IP level: verifies and dispatches incoming datagrams, owns the TCP connections and
 * emits outgoing datagrams through [output] (the caller SLIP-encodes them). Single-threaded; driven by [onPacket]
 * and [tick] with a monotonic millisecond clock.
 */
class IpStack(
    val localAddr: Int,
    val config: IpConfig = IpConfig(),
    internal val random: Random = Random.Default,
    private val output: (ByteArray) -> Unit,
) {
    val stats = IpStats()
    internal var now = 0L
    private var ident = random.nextInt(0x10000)
    private var nextPort = 49152 + random.nextInt(1000)
    private val listeners = HashMap<Int, (TcpConnection) -> Unit>()
    private val conns = LinkedHashMap<ConnKey, TcpConnection>()

    internal data class ConnKey(val remote: Int, val remotePort: Int, val localPort: Int)

    val connections: Collection<TcpConnection> get() = conns.values

    fun listen(port: Int, onAccept: (TcpConnection) -> Unit) { listeners[port] = onAccept }

    fun connect(remote: Int, remotePort: Int, nowMs: Long): TcpConnection {
        now = nowMs
        var port: Int
        do { port = nextPort; nextPort = if (nextPort >= 65535) 49152 else nextPort + 1 } while (ConnKey(remote, remotePort, port) in conns)
        val c = TcpConnection(this, port, remote, remotePort, random.nextInt())
        conns[ConnKey(remote, remotePort, port)] = c
        c.openActive()
        return c
    }

    fun onPacket(raw: ByteArray, nowMs: Long) {
        now = nowMs
        stats.packetsIn++
        val p = try {
            Ipv4.parse(raw)
        } catch (e: PacketException) {
            if (e.reason == "fragment") stats.fragments++ else stats.badPackets++
            stats.lastBad = e.reason
            return
        }
        if (p.dst in config.neverAnswer) stats.neverAnswer++
        if (p.dst != localAddr) { stats.wrongDst++; return }
        when (p.protocol) {
            Ipv4.TCP -> onTcp(p)
            Ipv4.ICMP -> onIcmp(p)
            else -> stats.otherProtocol++
        }
    }

    fun tick(nowMs: Long) {
        now = nowMs
        for (c in conns.values.toList()) c.tick()
    }

    /** Link gone: every connection disappears without sending anything. */
    fun dropAll(reason: String) {
        for (c in conns.values.toList()) c.vanish(reason)
        conns.clear()
    }

    private fun onIcmp(p: Ipv4Packet) {
        val off = p.payloadOffset
        val len = p.payloadLength
        if (len < 8 || Checksum.of(p.raw, off, len) != 0) { stats.badPackets++; stats.lastBad = "bad ICMP"; return }
        if (p.raw.u8(off) != 8 || !config.answerPing) { stats.otherProtocol++; return }   // only echo request
        stats.icmpEchoes++
        val reply = p.raw.copyOfRange(off, off + len)
        reply[0] = 0
        reply.put16(2, 0)
        reply.put16(2, Checksum.of(reply))
        send(p.src, Ipv4.ICMP, reply)
    }

    private fun onTcp(p: Ipv4Packet) {
        val s = try {
            TcpSegment.parse(p)
        } catch (e: PacketException) {
            stats.badTcp++; stats.lastBad = e.reason; return
        }
        stats.tcpSegments++
        if (config.allowedPeer != null && s.src != config.allowedPeer) { stats.silentDrops++; return }
        val key = ConnKey(s.src, s.srcPort, s.dstPort)
        val c = conns[key]
        if (c != null) { c.onSegment(s); return }
        val accept = listeners[s.dstPort]
        if (s.syn && !s.ack && !s.rst && accept != null) {
            if (conns.size >= config.tcp.maxConnections) {
                stats.refused++
                if (config.resetUnknown) reset(s) else stats.silentDrops++
                return
            }
            val nc = TcpConnection(this, s.dstPort, s.src, s.srcPort, random.nextInt())
            conns[key] = nc
            stats.accepted++
            nc.openPassive(s)
            accept(nc)
            return
        }
        if (s.rst) return
        if (config.resetUnknown) reset(s) else stats.silentDrops++
    }

    /** RST for a segment that belongs to no connection (RFC 9293 3.10.7.1). */
    internal fun reset(s: TcpSegment) {
        stats.rstSent++
        val seg = if (s.ack) TcpSegment.build(localAddr, s.src, s.dstPort, s.srcPort, s.ackNum, 0, TcpSegment.RST, 0, -1, EMPTY)
        else TcpSegment.build(localAddr, s.src, s.dstPort, s.srcPort, 0, s.seq + s.seqLength, TcpSegment.RST or TcpSegment.ACK, 0, -1, EMPTY)
        send(s.src, Ipv4.TCP, seg)
    }

    internal fun send(dst: Int, protocol: Int, payload: ByteArray) {
        val guard = config.outputGuard
        if (dst in config.neverAnswer || (guard != null && !guard(dst, protocol, payload))) { stats.guardDrops++; return }
        ident = (ident + 1) and 0xFFFF
        val pkt = Ipv4.build(localAddr, dst, protocol, payload, ident)
        stats.packetsOut++
        stats.bytesOut += pkt.size
        output(pkt)
    }

    internal fun forget(c: TcpConnection) { conns.remove(ConnKey(c.remoteAddr, c.remotePort, c.localPort)) }

    companion object {
        internal val EMPTY = ByteArray(0)
    }
}
