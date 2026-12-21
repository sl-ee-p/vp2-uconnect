# 53 — SLIP transport and network-layer design (Phase S0.3, offline)

Phase S0.3 (2026-12-19). Design of the phone-side layers below HTTP for the PCF link established in doc 49: SLIP framing, the
network-layer choice and its limits. Written before the network layer was implemented. Code: `android/VP2Companion/pcf/`
(module `:pcf`, package `com.slp.pcf`, no `android.*` imports, no dependencies). Nothing here touched a car, the VP2 or Bluetooth.

Labels as in doc 49: **CONFIRMED** (read in the 12.x package), **INF**, **REP-13** (13.x reference only), **ASSUMED** (our choice,
no evidence), **UNK**.

## 1. What SLIP is and is not

SLIP (RFC 1055) only delimits datagrams on a byte stream. It has no addressing, no type field, no checksum, no negotiation and no
keepalive. The 12.x unit selects it with `RASENTRY.dwFramingProtocol = RASFP_Slip`, without `RASEO_IpHeaderCompression`, so each
frame is one raw IPv4 datagram (CONFIRMED, doc 49 §3). **Everything above framing — IPv4, ICMP, TCP and HTTP — has to be implemented
or provided by the phone.** A SLIP codec alone carries nothing the host can use.

## 2. SLIP codec (`Slip.kt`)

| Topic | Behaviour |
|---|---|
| Bytes | `END 0xC0`, `ESC 0xDB`, `ESC_END 0xDC`, `ESC_ESC 0xDD` (RFC 1055) |
| Encoder | `END` + escaped datagram + `END`. The leading `END` is optional (RFC 1055 recommends it to flush line noise); the receiver sees an empty frame and drops it |
| Decoder | Streaming, any chunking (RFCOMM is a byte stream). A frame is delivered at its terminating `END`. Bytes before the first `END` count as a frame (RFC 1055 does not require a leading `END`) |
| Empty frames | Ignored, counted |
| Bad escape (`ESC` + other byte) | Default: drop that frame (same as `tools/pcf_sim.py`). Option `KEEP_BYTE` = RFC sample code behaviour |
| `ESC` + `END` | Truncated frame: dropped, counted; the `END` still delimits |
| Oversized | Bound = 4096 decoded bytes by default (= `RASENTRY.dwFrameSize`, CONFIRMED); the frame is skipped up to the next `END`, counted |
| Recovery | Every error is local to its frame; the next `END` resynchronises |
| Pre-framing text | `discardPartial()` lets the link layer remove text that turned out not to be SLIP (the DCC `CLIENT`, doc 54 §3) |

The codec has no IP or link knowledge. Tests (`SlipTest`, 11): RFC vectors, consecutive/empty frames, missing leading `END`, every
cut point of a stream, byte-by-byte input, bad escape, `ESC END`, `KEEP_BYTE`, oversized + recovery, random line noise, 300 generated
rounds with random chunking; plus a byte-for-byte cross-check against `tools/pcf_sim.py` (doc 55).

## 3. Network layer: options considered

What the phone must offer on the IP side (doc 49 §6): IPv4 at 192.168.1.1, point-to-point (no ARP/DHCP), a TCP **server** on port 80
accepting several connections from 192.168.1.2, ICMP echo advisable (REP-13), and tolerance for an UNK CE TCP (MSS, window, timers).

| Option | For | Against | Verdict |
|---|---|---|---|
| **A. Android `VpnService` TUN + the kernel's TCP/IP** | Real, complete TCP; an ordinary `ServerSocket` on 192.168.1.1:80 | Takes the phone's single VPN slot (conflicts with any VPN the owner uses), needs a consent dialog and shows the key icon; the route 192.168.1.0/27 would shadow home LANs that use 192.168.1.x; behaviour with packets "from" 192.168.1.2 entering the TUN is device/kernel dependent; cannot be tested on the JVM | Rejected for now; worth a separate look if the own stack proves insufficient |
| **B. lwIP (or another C stack) through the NDK/JNI** | Mature, complete | Native build, NDK toolchain, JNI glue and lifecycle, larger code base than the whole need; harder deterministic tests | Rejected: overkill for one peer and one port |
| **C. An existing pure-JVM user-space TCP stack** | No native code | The JVM libraries I know of either only parse packets (no TCP state machine, e.g. pcap4j) or are VPN-forwarding engines tied to their own app and licences (e.g. NetGuard, GPLv3, native) or unmaintained hobby stacks. Not exhaustively surveyed | None fits without pulling in a large or unmaintained dependency |
| **D. Own minimal IPv4/ICMP/TCP, isolated in `:pcf`** | Small, no dependency, deterministic (virtual clock), fully JVM-testable, both ends (server for the phone, client for the virtual VP2) | We own its correctness; only a subset of TCP | **Chosen** |

## 4. Chosen design (D)

```
 RFCOMM byte stream (ByteLink)            link/       one active link at a time; newest wins (unit redial)
   └ DccResponder ("CLIENT" -> "CLIENTSERVER", configurable)  doc 54 §3
   └ SlipDecoder / Slip.encode            Slip.kt     framing only
     └ IpStack (192.168.1.1)              Ip.kt       IPv4 parse/build, checksums, ICMP echo, dispatch
       └ TcpConnection (port 80)          Tcp.kt      server + client state machine
         └ HttpServerConnection           Http.kt     HTTP/1.1, keep-alive, absolute-form targets   doc 54
           └ PcfRouter                    Pcf.kt      /app/properties, /navlink/* -> NavLink, refusals
```

Single-threaded core: every layer is driven by `onBytes(..., nowMs)` and `tick(nowMs)` with a monotonic millisecond clock, so tests
run on a virtual clock and are deterministic. The Android transport wraps it in one thread (doc 54 §6).

**IPv4 (RFC 791):** version 4, IHL ≥ 5 (options skipped), total length checked (trailing link bytes ignored), header checksum checked,
**fragments dropped and counted** (MF or offset ≠ 0; the unit's TCP should never need them with our MSS), destination must be
192.168.1.1 (others counted as `wrongDst`, no forwarding), TTL ignored. We send DF, TTL 64, incrementing ID.
**ICMP:** echo request → echo reply (REP-13 says the reference answers; harmless). Everything else counted and dropped.
**UDP and other protocols:** counted and dropped silently (no ICMP unreachable: the 12.x host does not need them; ASSUMED).

**TCP (RFC 9293 subset):**
- Passive open on listening ports (80), active open for the virtual VP2; random ISN; MSS option sent and honoured (default peer
  MSS 536 when absent). Window scaling, SACK and timestamps are **not** offered, so a compliant peer does not use them.
- Send: byte buffer from `SND.UNA`, respects the peer's window, segments ≤ peer MSS, zero-window persist probe (1 byte).
- Retransmission: go-back-N from `SND.UNA` on RTO; RTO per RFC 6298 (SRTT/RTTVAR, Karn's rule, min 1 s by default, doubling, cap 30 s);
  the connection aborts after 6 retries (configurable). No fast retransmit, no congestion control (ASSUMED acceptable: a single
  reliable RFCOMM hop where loss means a dropped link, doc 49 §3).
- Receive: in-order delivery only. Data ahead of `RCV.NXT` is dropped and re-ACKed (no reassembly queue); a retransmission that
  overlaps received data is trimmed. Every data segment is ACKed at once (no delayed ACK). Advertised window = free space of a 16 KB
  receive buffer.
- RFC 793 acceptability checks for sequence numbers and RSTs (RST accepted only in window), SYN in a synchronised state → RST,
  duplicate SYN after a lost SYN-ACK → SYN-ACK again, segments for unknown connections → RST (except RSTs).
- Close: FIN in both directions, `LAST_ACK`/`CLOSE_WAIT` for the passive side, short `TIME_WAIT` (2 s, ASSUMED: one peer on a
  point-to-point link) for the active side. A connection table limit (16) refuses extra SYNs with RST.
- Seq arithmetic modulo 2^32 throughout.

## 5. Limitations (known, accepted for S0.3)

1. **Not a general TCP/IP stack.** No routing, fragmentation/reassembly, IP options, UDP sockets, ARP, IPv6, congestion control,
   fast retransmit, SACK, window scaling or out-of-order reassembly. Each is either unnecessary on a single point-to-point SLIP hop or
   costs only a retransmission.
2. **CE TCP behaviour is UNK** (doc 52 B2): its MSS, window, delayed-ACK and RTO values were not read from the package. The stack is
   written to be tolerant (any MSS ≥ 1, any window, duplicate and overlapping segments), but only a live link can confirm it.
3. **Throughput is bounded by design choices**: no congestion window, stop-and-wait-like behaviour when the peer window is small,
   go-back-N retransmission. At NavLink rates (~1 request/s, < 1 KB) this is irrelevant; for images (S3) it would need measurement.
4. **Timing**: the core is ticked every 10–20 ms by the Android thread; timer resolution is that tick.
5. **No upstream internet proxy.** Requests for other hosts are refused at the HTTP layer (doc 54 §4). Out of scope by decision.
6. **Security**: the stack only listens on port 80 of a link the unit dials over an encrypted, paired RFCOMM channel (doc 49 §2); it
   parses untrusted bytes with explicit bounds (frame 4096, HTTP head 8 KB, body 64 KB, 16 connections).

## 6. Where Bluetooth would plug in (not done)

`ByteLink`/`LinkAcceptor` (doc 54 §6) are the seam. An RFCOMM acceptor would wrap
`BluetoothAdapter.listenUsingRfcommWithServiceRecord(name, UUID 2AA1B750-4346-420E-80CF-8F38CE1AD163)` and return each accepted
`BluetoothSocket`'s streams as a `ByteLink`. It is **not implemented** in S0.3: opening a Bluetooth server needs a separate approval.
