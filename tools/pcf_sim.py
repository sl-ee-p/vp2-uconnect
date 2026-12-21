#!/usr/bin/env python3
"""Phase S0.2 offline PCF link simulator: a virtual VP2 and a phone endpoint over an in-memory "RFCOMM" byte pipe.

Nothing here touches Bluetooth, a phone or a head unit. It models only what doc 49 establishes, layer by layer, and
labels each choice:

  CONFIRMED  read from the 12.00.24.01 package (doc 49 gives the file and offset)
  REP-13     reported for the 13.x reference only (consistent with 12.x, not proven for it)
  ASSUMED    a simulator choice where the package is silent; the real unit may differ

    RFCOMM byte stream (unit = client, phone = server, UUID 2AA1B750-...)        CONFIRMED (CVTOPCFLINKSRV)
    optional "CLIENT" -> "CLIENTSERVER" text exchange before framing             CONFIRMED present in UNIMODEM (DCC);
                                                                                 whether it runs on this port: ASSUMED
    SLIP, RFC 1055 (END C0, ESC DB, ESC_END DC, ESC_ESC DD), no header compr.    CONFIRMED (RASENTRY framing = SLIP,
                                                                                 dwfOptions without IP header compr.)
    IPv4, unit 192.168.1.2, phone/gateway 192.168.1.1, route 192.168.1.0/27      CONFIRMED (registry + IP table patch)
    TCP to 192.168.1.1:80 (minimal: handshake, MSS, in-order data, RTO, FIN/RST) ASSUMED subset (any compliant stack)
    HTTP/1.1 through proxy 192.168.1.1, so absolute-form targets                CONFIRMED (WebProxy("192.168.1.1"));
                                                                                 absolute-form: HTTP/1.1 proxy rule
    /app/properties XML (results/status, results/data/items/item key/value)     CONFIRMED (ParseServiceHandlerInfo)
    x-pcf-ssl: true on https URLs, x-pcf-code read from replies                 CONFIRMED (BasicPcfConnection)
    /navlink/* routed to the unchanged Python NavLink phone (navlink_sim)        project protocol (doc 20)

Run the demo:  python3 tools/pcf_sim.py --seconds 30

Phase S0.3 adds real-socket modes for cross-checks against the Kotlin implementation (docs/archive/54-55). The socket carries
the raw RFCOMM byte stream (DCC text + SLIP) on 127.0.0.1 only; it is a development stand-in, never Bluetooth:
  --connect HOST:PORT   this unit side dials a phone endpoint (e.g. the companion's PCF bridge via adb forward)
  --rfcomm ADDR[/CH]    the same over Bluetooth RFCOMM to the phone's PCF service (S0.4; channel by SDP lookup)
  --serve PORT          this phone side waits for a unit (e.g. the Kotlin virtual VP2)
  --slip-vectors N SEED deterministic SLIP test vectors (hex raw, tab, hex encoded) for the Kotlin codec
"""
import argparse
import json
import os
import random
import re
import select
import socket
import struct
import subprocess
import sys
import time
from urllib.parse import urlsplit, parse_qs
from xml.etree import ElementTree
from xml.sax.saxutils import escape as xml_escape

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
sys.path.insert(0, os.path.join(ROOT, "navlink", "sim"))
from navlink_sim import route, validate  # noqa: E402
from navlink_sim.phone import Phone  # noqa: E402

UNIT_IP = "192.168.1.2"        # CONFIRMED: RasIpA..D = 2,1,A8,C0 (RegPCFDriverType1.REG)
PHONE_IP = "192.168.1.1"       # CONFIRMED: IpAddrGateway, WebProxy("192.168.1.1")
NETMASK = "255.255.255.224"    # CONFIRMED: CVTOPCFLINKSRV default mask for the IP table patch
HTTP_PORT = 80                 # ASSUMED: WebProxy(host) without a port -> 80
PCF_UUID = "2AA1B750-4346-420E-80CF-8F38CE1AD163"   # CONFIRMED
DCC_REQUEST = b"CLIENT"        # CONFIRMED: UNIMODEM defaults (DCCRequest / DCCResponse)
DCC_RESPONSE = b"CLIENTSERVER"
USER_AGENT = "Mozilla/5.0 (Windows; U; MSIE 9.0; Windows NT 9.0; en-US)"   # CONFIRMED (BasicPcfConnection.Connect)

SLIP_END, SLIP_ESC, SLIP_ESC_END, SLIP_ESC_ESC = 0xC0, 0xDB, 0xDC, 0xDD
SLIP_MAX = 4096                # CONFIRMED: RASENTRY dwFrameSize = 4096 (used here as the receive bound)


# ---------------------------------------------------------------- SLIP (RFC 1055)
def slip_encode(packet):
    out = bytearray([SLIP_END])
    for b in packet:
        if b == SLIP_END:
            out += bytes((SLIP_ESC, SLIP_ESC_END))
        elif b == SLIP_ESC:
            out += bytes((SLIP_ESC, SLIP_ESC_ESC))
        else:
            out.append(b)
    out.append(SLIP_END)
    return bytes(out)


class SlipDecoder:
    """Streaming decoder. Empty frames are ignored; a bad escape or an oversized frame drops that frame only."""

    def __init__(self, max_len=SLIP_MAX):
        self.max_len = max_len
        self.buf = bytearray()
        self.esc = False
        self.bad = False
        self.dropped = 0
        self.preamble = bytearray()   # bytes seen before the first END (where a DCC exchange would appear)
        self.synced = False

    def feed(self, data):
        frames = []
        for b in data:
            if not self.synced:
                if b == SLIP_END:
                    self.synced = True
                else:
                    self.preamble.append(b)
                    continue
            if b == SLIP_END:
                if self.bad or self.esc:
                    self.dropped += 1
                elif self.buf:
                    frames.append(bytes(self.buf))
                self.buf.clear(); self.esc = False; self.bad = False
                continue
            if self.bad:
                continue
            if self.esc:
                self.esc = False
                if b == SLIP_ESC_END:
                    b = SLIP_END
                elif b == SLIP_ESC_ESC:
                    b = SLIP_ESC
                else:
                    self.bad = True
                    continue
            elif b == SLIP_ESC:
                self.esc = True
                continue
            if len(self.buf) >= self.max_len:
                self.bad = True
                continue
            self.buf.append(b)
        return frames


# ---------------------------------------------------------------- IPv4 / TCP (RFC 791 / 793, minimal)
def ip_aton(s):
    return bytes(int(x) for x in s.split("."))


def checksum(data):
    if len(data) % 2:
        data += b"\0"
    s = sum(struct.unpack("!%dH" % (len(data) // 2), data))
    while s >> 16:
        s = (s & 0xFFFF) + (s >> 16)
    return ~s & 0xFFFF


FIN, SYN, RST, PSH, ACK = 0x01, 0x02, 0x04, 0x08, 0x10


def build_tcp(src, dst, sport, dport, seq, ack, flags, payload=b"", window=8192, mss=None, ident=0):
    opts = struct.pack("!BBH", 2, 4, mss) if mss else b""
    off = (20 + len(opts)) // 4
    hdr = struct.pack("!HHIIBBHHH", sport, dport, seq & 0xFFFFFFFF, ack & 0xFFFFFFFF, off << 4, flags, window, 0, 0)
    seg = hdr + opts + payload
    pseudo = ip_aton(src) + ip_aton(dst) + struct.pack("!BBH", 0, 6, len(seg))
    seg = seg[:16] + struct.pack("!H", checksum(pseudo + seg)) + seg[18:]
    iph = struct.pack("!BBHHHBBH4s4s", 0x45, 0, 20 + len(seg), ident & 0xFFFF, 0x4000, 64, 6, 0, ip_aton(src), ip_aton(dst))
    iph = iph[:10] + struct.pack("!H", checksum(iph)) + iph[12:]
    return iph + seg


class Segment:
    __slots__ = ("src", "dst", "sport", "dport", "seq", "ack", "flags", "window", "mss", "payload")


def parse_ipv4_tcp(pkt):
    """Return a Segment or raise ValueError (bad version/length/checksum, fragment, not TCP)."""
    if len(pkt) < 20 or pkt[0] >> 4 != 4:
        raise ValueError("not IPv4")
    ihl = (pkt[0] & 0x0F) * 4
    total = struct.unpack_from("!H", pkt, 2)[0]
    if ihl < 20 or total > len(pkt) or total < ihl + 20:
        raise ValueError("bad IPv4 length")
    if checksum(pkt[:ihl]) != 0:
        raise ValueError("bad IPv4 checksum")
    if struct.unpack_from("!H", pkt, 6)[0] & 0x3FFF:
        raise ValueError("fragment")
    if pkt[9] != 6:
        raise ValueError("not TCP")
    s = Segment()
    s.src = ".".join(str(b) for b in pkt[12:16]); s.dst = ".".join(str(b) for b in pkt[16:20])
    seg = pkt[ihl:total]
    pseudo = pkt[12:20] + struct.pack("!BBH", 0, 6, len(seg))
    if checksum(pseudo + seg) != 0:
        raise ValueError("bad TCP checksum")
    s.sport, s.dport, s.seq, s.ack, off, s.flags, s.window = struct.unpack_from("!HHIIBBH", seg, 0)
    doff = (off >> 4) * 4
    if doff < 20 or doff > len(seg):
        raise ValueError("bad TCP offset")
    s.mss = None
    o = seg[20:doff]; i = 0
    while i < len(o):
        if o[i] == 0:
            break
        if o[i] == 1:
            i += 1; continue
        if i + 1 >= len(o) or o[i + 1] < 2:
            break
        if o[i] == 2 and o[i + 1] == 4 and i + 4 <= len(o):
            s.mss = struct.unpack_from("!H", o, i + 2)[0]
        i += o[i + 1]
    s.payload = seg[doff:]
    return s


class TcpConn:
    """One TCP connection end. In-order delivery only (out-of-order data is dropped and re-ACKed), go-back-N
    retransmission with RTO doubling, abort after `max_retries`."""
    CLOSED, SYN_SENT, SYN_RCVD, ESTABLISHED, FIN_WAIT, CLOSE_WAIT, LAST_ACK = range(7)

    def __init__(self, stack, lport, raddr, rport, iss, mss=536, rto_ms=1000, max_retries=5):
        self.stack, self.lport, self.raddr, self.rport = stack, lport, raddr, rport
        self.state = self.CLOSED
        self.snd_una = self.snd_nxt = iss
        self.rcv_nxt = 0
        self.mss = mss
        self.peer_mss = 536
        self.rto0, self.rto, self.max_retries = rto_ms, rto_ms, max_retries
        self.unacked = []        # (seq, flags, payload)
        self.timer = None
        self.retries = 0
        self.rx = bytearray()
        self.pending = bytearray()
        self.fin_pending = False
        self.peer_closed = False
        self.error = None
        self.retransmissions = 0

    # -- sending
    def _emit(self, seq, flags, payload=b"", mss=None):
        self.stack.send_segment(self, seq, self.rcv_nxt, flags, payload, mss)

    def _queue(self, flags, payload=b"", mss=None):
        seq = self.snd_nxt
        self.unacked.append((seq, flags, payload, mss))
        self.snd_nxt += len(payload) + (1 if flags & (SYN | FIN) else 0)
        self._emit(seq, flags | (ACK if self.state not in (self.CLOSED, self.SYN_SENT) else 0), payload, mss)
        if self.timer is None:
            self.timer = self.stack.now + self.rto

    def connect(self):
        self.state = self.SYN_SENT
        self._queue(SYN, mss=self.mss)

    def send(self, data):
        self.pending += data
        self._flush()

    def close(self):
        self.fin_pending = True
        self._flush()

    def _flush(self):
        if self.state not in (self.ESTABLISHED, self.CLOSE_WAIT):
            return
        while self.pending:
            chunk = bytes(self.pending[:min(self.mss, self.peer_mss)])
            del self.pending[:len(chunk)]
            self._queue(PSH, chunk)
        if self.fin_pending:
            self.fin_pending = False
            self.state = self.FIN_WAIT if self.state == self.ESTABLISHED else self.LAST_ACK
            self._queue(FIN)

    def abort(self, why):
        if self.state != self.CLOSED:
            self._emit(self.snd_nxt, RST | ACK)
        self.error = why
        self.state = self.CLOSED
        self.stack.forget(self)

    # -- timers
    def tick(self):
        if self.timer is not None and self.stack.now >= self.timer and self.unacked:
            self.retries += 1
            if self.retries > self.max_retries:
                self.error = "timeout"
                self.state = self.CLOSED
                self.stack.forget(self)
                return
            self.rto = min(self.rto * 2, 60000)
            for seq, flags, payload, mss in self.unacked:     # go-back-N
                self.retransmissions += 1
                self._emit(seq, flags | (ACK if self.state != self.SYN_SENT else 0), payload, mss)
            self.timer = self.stack.now + self.rto

    # -- receiving
    def on_segment(self, s):
        if s.flags & RST:
            self.error = "reset"; self.state = self.CLOSED; self.stack.forget(self); return
        if self.state == self.SYN_SENT:
            if s.flags & SYN and s.flags & ACK and s.ack == self.snd_nxt:
                self.rcv_nxt = s.seq + 1
                self.peer_mss = s.mss or 536
                self._acked(s.ack)
                self.state = self.ESTABLISHED
                self._emit(self.snd_nxt, ACK)
                self._flush()
            return
        if s.flags & ACK:
            self._acked(s.ack)
            if self.state == self.SYN_RCVD and s.ack == self.snd_nxt:
                self.state = self.ESTABLISHED
                self._flush()
        if s.flags & SYN:           # duplicate SYN (our SYN-ACK was lost): answer again
            self._emit(self.snd_una, SYN | ACK, mss=self.mss)
            return
        if s.payload or s.flags & FIN:
            if s.seq != self.rcv_nxt:
                self._emit(self.snd_nxt, ACK)        # out of order or duplicate: re-ACK, drop
                return
            self.rx += s.payload
            self.rcv_nxt += len(s.payload)
            if s.flags & FIN:
                self.rcv_nxt += 1
                self.peer_closed = True
                if self.state == self.ESTABLISHED:
                    self.state = self.CLOSE_WAIT
                elif self.state == self.FIN_WAIT:
                    self.state = self.CLOSED
                    self.stack.forget(self)
            self._emit(self.snd_nxt, ACK)
        if self.state == self.LAST_ACK and not self.unacked:
            self.state = self.CLOSED
            self.stack.forget(self)

    def _acked(self, ack):
        if (ack - self.snd_una) & 0xFFFFFFFF > (self.snd_nxt - self.snd_una) & 0xFFFFFFFF:
            return                                   # acknowledges data never sent: ignore
        self.snd_una = ack

        def end(u):
            return u[0] + len(u[2]) + (1 if u[1] & (SYN | FIN) else 0)
        self.unacked = [u for u in self.unacked if 0 < (end(u) - ack) & 0xFFFFFFFF < 0x80000000]
        self.retries = 0
        self.rto = self.rto0
        self.timer = (self.stack.now + self.rto) if self.unacked else None


class IpStack:
    """SLIP/IPv4/TCP end attached to one direction of a link."""

    def __init__(self, name, addr, sim, listen=None, mss=536):
        self.name, self.addr, self.sim = name, addr, sim
        self.listen = listen          # port -> on_accept(conn)
        self.mss = mss
        self.conns = {}
        self.decoder = SlipDecoder()
        self.ident = 0
        self.next_port = 49152
        self.next_iss = 1000 if listen is None else 900000
        self.stats = {"frames_in": 0, "bad_packets": 0, "wrong_dst": 0, "rst_sent": 0}
        self.peer_link = None

    @property
    def now(self):
        return self.sim.now

    def send_segment(self, conn, seq, ack, flags, payload, mss):
        self.ident += 1
        pkt = build_tcp(self.addr, conn.raddr, conn.lport, conn.rport, seq, ack, flags, payload, mss=mss, ident=self.ident)
        self.peer_link.write(slip_encode(pkt))

    def forget(self, conn):
        self.conns.pop((conn.lport, conn.raddr, conn.rport), None)

    def open(self, raddr, rport):
        port = self.next_port; self.next_port += 1
        c = TcpConn(self, port, raddr, rport, self.next_iss, mss=self.mss); self.next_iss += 64000
        self.conns[(port, raddr, rport)] = c
        c.connect()
        return c

    def receive_bytes(self, data):
        for f in self.decoder.feed(data):
            self.stats["frames_in"] += 1
            try:
                s = parse_ipv4_tcp(f)
            except ValueError:
                self.stats["bad_packets"] += 1
                continue
            if s.dst != self.addr:
                self.stats["wrong_dst"] += 1
                continue
            key = (s.dport, s.src, s.sport)
            c = self.conns.get(key)
            if c is None:
                if s.flags & SYN and not s.flags & ACK and self.listen and s.dport in self.listen:
                    c = TcpConn(self, s.dport, s.src, s.sport, self.next_iss, mss=self.mss); self.next_iss += 64000
                    c.rcv_nxt = s.seq + 1
                    c.peer_mss = s.mss or 536
                    c.state = TcpConn.SYN_RCVD
                    self.conns[key] = c
                    c.unacked.append((c.snd_nxt, SYN, b"", self.mss))
                    c.snd_nxt += 1
                    c._emit(c.snd_una, SYN | ACK, mss=self.mss)
                    c.timer = self.now + c.rto
                    self.listen[s.dport](c)
                elif not s.flags & RST:
                    self.stats["rst_sent"] += 1
                    self.ident += 1
                    ack = s.seq + len(s.payload) + (1 if s.flags & (SYN | FIN) else 0)
                    self.peer_link.write(slip_encode(build_tcp(self.addr, s.src, s.dport, s.sport,
                                                               s.ack if s.flags & ACK else 0, ack, RST | ACK)))
                continue
            c.on_segment(s)

    def tick(self):
        for c in list(self.conns.values()):
            c.tick()


# ---------------------------------------------------------------- link (in-memory RFCOMM stand-in)
class Pipe:
    """One direction. Faults: drop/corrupt every n-th written chunk, extra latency, cut."""

    def __init__(self, sim, latency_ms=20):
        self.sim, self.latency_ms = sim, latency_ms
        self.queue = []          # (deliver_at, bytes)
        self.sink = None
        self.up = True
        self.drop_every = 0
        self.corrupt_every = 0
        self.count = 0
        self.bytes = 0

    def write(self, data):
        if not self.up:
            return
        self.count += 1
        if self.drop_every and self.count % self.drop_every == 0:
            return
        if self.corrupt_every and self.count % self.corrupt_every == 0 and len(data) > 30:
            data = bytearray(data); data[len(data) // 2] ^= 0x5A; data = bytes(data)
        self.bytes += len(data)
        self.queue.append((self.sim.now + self.latency_ms, data))

    def deliver(self):
        due = [d for d in self.queue if d[0] <= self.sim.now]
        self.queue = [d for d in self.queue if d[0] > self.sim.now]
        for _, data in due:
            if self.up and self.sink:
                self.sink(data)


# ---------------------------------------------------------------- phone endpoint
def parse_http_request(raw):
    """-> (method, target, headers) or raise ValueError. Request line + headers only (GET has no body here)."""
    head = raw.split(b"\r\n\r\n", 1)[0].decode("latin-1")
    lines = head.split("\r\n")
    parts = lines[0].split(" ")
    if len(parts) != 3 or not parts[2].startswith("HTTP/1."):
        raise ValueError("bad request line")
    headers = {}
    for ln in lines[1:]:
        if ":" not in ln:
            raise ValueError("bad header")
        k, v = ln.split(":", 1)
        headers[k.strip().lower()] = v.strip()
    return parts[0], parts[1], headers


def origin_form(target):
    """Absolute-form (proxy) or origin-form -> (host or None, path?query)."""
    if target.startswith("http://") or target.startswith("https://"):
        u = urlsplit(target)
        return u.hostname, (u.path or "/") + ("?" + u.query if u.query else "")
    return None, target


def http_response(status, body=b"", ctype="application/json", extra=()):
    reason = {200: "OK", 204: "No Content", 400: "Bad Request", 404: "Not Found", 405: "Method Not Allowed",
              410: "Gone", 426: "Upgrade Required", 502: "Bad Gateway"}.get(status, "Status")
    h = ["HTTP/1.1 %d %s" % (status, reason), "Content-Length: %d" % len(body), "Connection: keep-alive"]
    if body:
        h.append("Content-Type: " + ctype)
    h += ["%s: %s" % kv for kv in extra]
    return ("\r\n".join(h) + "\r\n\r\n").encode("latin-1") + body


class PhoneEndpoint:
    """Phone side: answers DCC, terminates SLIP/IP/TCP, serves HTTP. Upstream proxying is not simulated."""

    def __init__(self, sim, navlink_phone, answer_dcc=True, properties=None, refusal_pcf_code=None):
        self.sim = sim
        self.stack = IpStack("phone", PHONE_IP, sim, listen={HTTP_PORT: self._accept}, mss=1460)
        self.navlink = navlink_phone
        self.answer_dcc = answer_dcc
        self.dcc_seen = 0
        self.silent = False            # fault: accept TCP but never answer HTTP
        # S0.3: no x-pcf-code on refusals by default. The host checks IsNullOrEmpty first (CheckServiceHandler, CONFIRMED)
        # and the meaning of any value is UNK; S0.2 sent an ASSUMED "500".
        self.refusal_pcf_code = refusal_pcf_code
        # ASSUMED values: what a phone would return is not in the package; keys are the ones UpdateStatus reads
        self.properties = properties or {"network_type": "6",  # 6 = NoInternetConnection (12.x NetworkTechnologyEnum)
                                         "access_token": "", "expiration_date": "0",
                                         "current_date": "0", "user_name": "", "fiat_id": "", "environment": "PROD",
                                         "force_refresh": "0"}
        self.log = []
        self._buf = {}

    def attach(self, rx_pipe, tx_pipe):
        rx_pipe.sink = self.on_bytes
        self.stack.peer_link = tx_pipe

    def on_bytes(self, data):
        self.stack.receive_bytes(data)
        dec = self.stack.decoder
        if self.answer_dcc and not dec.synced and dec.preamble.endswith(DCC_REQUEST):
            dec.preamble.clear()
            self.dcc_seen += 1
            self.stack.peer_link.write(DCC_RESPONSE)

    def _accept(self, conn):
        self._buf[id(conn)] = conn

    def tick(self):
        self.stack.tick()
        for conn in list(self._buf.values()):
            if conn.state == TcpConn.CLOSED:
                self._buf.pop(id(conn), None); continue
            while b"\r\n\r\n" in conn.rx and not self.silent:
                raw, _, rest = bytes(conn.rx).partition(b"\r\n\r\n")
                conn.rx = bytearray(rest)
                conn.send(self.serve(raw + b"\r\n\r\n"))
            if len(conn.rx) > 8192:
                conn.send(http_response(400)); conn.close(); conn.rx.clear()
            if conn.peer_closed and conn.state == TcpConn.CLOSE_WAIT:
                conn.close()

    def serve(self, raw):
        try:
            method, target, headers = parse_http_request(raw)
        except ValueError:
            self.log.append(("400", "malformed"))
            return http_response(400)
        if method != "GET":
            return http_response(405)
        host, pq = origin_form(target)
        self.log.append((method, target, headers.get("x-pcf-ssl")))
        if host not in (None, PHONE_IP):
            # Upstream internet proxying (x-pcf-ssl) is out of scope offline.
            extra = (("x-pcf-code", self.refusal_pcf_code),) if self.refusal_pcf_code else ()
            return http_response(502, b"", extra=extra)
        path = urlsplit(pq).path
        if path == "/app/properties":
            return self.app_properties(pq)
        if path.startswith("/navlink/"):
            status, body = self.navlink.handle(pq, self.sim.now)
            return http_response(status, body)
        return http_response(404)

    def app_properties(self, pq):
        q = {k: v[-1] for k, v in parse_qs(urlsplit(pq).query, keep_blank_values=True).items()}
        if q.get("gps") == "1":
            items = [("gps", "NO_GPS")]        # CONFIRMED response token (ParseGpsResponse); phone GPS not offered
        else:
            items = [(k, self.properties.get(k, v)) for k, v in q.items()]
        xml = "<results><status>0</status><message></message><data><items>%s</items></data></results>" % "".join(
            "<item><key>%s</key><value>%s</value></item>" % (xml_escape(k), xml_escape(v)) for k, v in items)
        return http_response(200, xml.encode("utf-8"), "application/xml")


# ---------------------------------------------------------------- virtual VP2 (unit side)
def parse_properties_xml(body):
    """The 12.x host's reading (ConnectionManager.ParseServiceHandlerInfo): status must be "0", then key/value items."""
    root = ElementTree.fromstring(body)
    if (root.findtext("status") or "").strip() != "0":
        raise ValueError("status %r" % root.findtext("status"))
    return {i.findtext("key"): i.findtext("value") for i in root.iter("item")}


class HttpExchange:
    def __init__(self, url, started, timeout_ms):
        self.url, self.started, self.timeout_ms = url, started, timeout_ms
        self.status = None
        self.headers = {}
        self.body = None
        self.error = None


class UnitClient:
    """Virtual VP2: optional DCC, then SLIP/IP/TCP, HTTP GETs in proxy form, one request per connection at a time."""

    def __init__(self, sim, send_dcc=True, dcc_timeout_ms=3000, request_timeout_ms=15000):
        self.sim = sim
        self.stack = IpStack("unit", UNIT_IP, sim, mss=536)
        self.send_dcc = send_dcc
        self.dcc_timeout_ms = dcc_timeout_ms
        self.request_timeout_ms = request_timeout_ms
        self.link_state = "DOWN"
        self.dcc_started = None
        self.dcc_rx = bytearray()
        self.conn = None
        self.current = None
        self.tx = None

    def attach(self, rx_pipe, tx_pipe):
        rx_pipe.sink = self.on_bytes
        self.tx = tx_pipe
        self.stack.peer_link = tx_pipe

    def dial(self):
        """Link up: RFCOMM is assumed connected by the pipe. DCC first if enabled, then IP is usable."""
        self.stack.decoder = SlipDecoder()
        self.conn = None
        if self.send_dcc:
            self.link_state = "DCC"
            self.dcc_rx.clear()
            self.dcc_started = self.sim.now
            self.tx.write(DCC_REQUEST)
        else:
            self.link_state = "UP"

    def on_bytes(self, data):
        if self.link_state == "DCC":
            self.dcc_rx += data
            if DCC_RESPONSE in self.dcc_rx:
                self.link_state = "UP"
            return
        self.stack.receive_bytes(data)

    def get(self, url, headers=None):
        """Start a GET. URL as the plugin builds it (http or https). Returns the exchange object."""
        ex = HttpExchange(url, self.sim.now, self.request_timeout_ms)
        hdr = {"Host": urlsplit(url).netloc, "User-Agent": USER_AGENT, "Content-Type": "application/xml",
               "Connection": "Keep-Alive"}
        if url.startswith("https://"):
            url = "http://" + url[len("https://"):]
            hdr["x-pcf-ssl"] = "true"
        hdr.update(headers or {})
        ex.raw = ("GET %s HTTP/1.1\r\n" % url + "".join("%s: %s\r\n" % kv for kv in hdr.items()) + "\r\n").encode()
        self.current = ex
        if self.link_state != "UP":
            ex.error = "link down"
            return ex
        if self.conn is None or self.conn.state == TcpConn.CLOSED or self.conn.peer_closed:
            self.conn = self.stack.open(PHONE_IP, HTTP_PORT)
        self.conn.rx.clear()
        self.conn.send(ex.raw)
        return ex

    def tick(self):
        if self.link_state == "DCC" and self.sim.now - self.dcc_started > self.dcc_timeout_ms:
            self.link_state = "DCC_FAILED"
        self.stack.tick()
        ex = self.current
        if ex is None or ex.status is not None or ex.error:
            return
        if self.conn is not None and self.conn.error:
            ex.error = "tcp " + self.conn.error
            self.conn = None
            return
        if self.sim.now - ex.started > ex.timeout_ms:
            ex.error = "timeout"
            if self.conn is not None:
                self.conn.abort("request timeout")
            self.conn = None
            return
        rx = bytes(self.conn.rx) if self.conn else b""
        if b"\r\n\r\n" in rx:
            head, _, body = rx.partition(b"\r\n\r\n")
            lines = head.decode("latin-1").split("\r\n")
            hd = {k.strip().lower(): v.strip() for k, v in (ln.split(":", 1) for ln in lines[1:] if ":" in ln)}
            n = int(hd.get("content-length", "0"))
            if len(body) >= n:
                ex.status = int(lines[0].split(" ")[1])
                ex.headers = hd
                ex.body = body[:n]
                self.conn.rx = bytearray(body[n:])


# ---------------------------------------------------------------- whole link
class Sim:
    def __init__(self, latency_ms=20, send_dcc=True, answer_dcc=True, speedup=1.0, seed=1):
        self.now = 0
        self.up = Pipe(self, latency_ms)      # unit -> phone
        self.down = Pipe(self, latency_ms)    # phone -> unit
        self.route = route.demo_route()
        self.navphone = Phone(lambda t: self.route.sample(t * speedup), seed=seed)
        self.phone = PhoneEndpoint(self, self.navphone, answer_dcc=answer_dcc)
        self.unit = UnitClient(self, send_dcc=send_dcc)
        self.phone.attach(self.up, self.down)
        self.unit.attach(self.down, self.up)

    def step(self, ms=10):
        self.now += ms
        self.up.deliver(); self.down.deliver()
        self.phone.tick(); self.unit.tick()
        self.up.deliver(); self.down.deliver()

    def run_until(self, cond, limit_ms=60000, step=10):
        end = self.now + limit_ms
        while self.now < end:
            self.step(step)
            if cond():
                return True
        return False

    def connect_rfcomm(self):
        """Stand-in for the unit's RFCOMM client connecting to the phone's PCF service (after HFP connects)."""
        self.up.up = self.down.up = True
        self.unit.dial()
        if self.unit.send_dcc:
            self.run_until(lambda: self.unit.link_state != "DCC", limit_ms=10000)
        return self.unit.link_state == "UP"

    def cut_rfcomm(self):
        self.up.up = self.down.up = False
        self.up.queue.clear(); self.down.queue.clear()
        self.unit.link_state = "DOWN"
        self.phone.stack.conns.clear()
        self.phone.stack.decoder = SlipDecoder()
        self.unit.stack.conns.clear()
        self.unit.conn = None

    def fetch(self, url, limit_ms=30000):
        ex = self.unit.get(url)
        if ex.error is None:
            self.run_until(lambda: ex.status is not None or ex.error is not None, limit_ms=limit_ms)
        return ex


def navlink_session(sim, seconds=10, poll_ms=1000):
    """Run the unit's NavLink exchange (hello, then 1 Hz state) over the simulated PCF link; validate every body.

    Each poll is recorded in out["polls"] as (start_ms, end_ms, result) with result "state", "hello", "rehello",
    "other", "invalid" or "error", for judge_session(). The loop waits poll_ms - 10 after each response, so one
    cycle is poll_ms + the round trip (S0.4.1, docs/59)."""
    out = {"hello": 0, "state_ok": 0, "invalid": 0, "errors": 0, "rehello": 0, "sessions": set(), "polls": [],
           "poll_ms": poll_ms, "start_ms": sim.now}
    sid = None
    base = "http://%s/navlink/" % PHONE_IP
    end = sim.now + seconds * 1000
    while sim.now < end:
        url = base + ("hello?min=1&max=1" if sid is None else "state?v=1&sid=%s" % sid)
        t0 = sim.now
        ex = sim.fetch(url)
        result = "other"
        if ex.error or ex.status is None:
            out["errors"] += 1
            result = "error"
        else:
            try:
                msg = validate.parse(ex.body)
            except Exception:
                out["invalid"] += 1
                msg = None
                result = "invalid"
            if msg is not None:
                if msg.get("t") == "hello":
                    sid = msg["sid"]; out["hello"] += 1; out["sessions"].add(sid); result = "hello"
                elif msg.get("t") == "state":
                    out["state_ok"] += 1; result = "state"
                elif msg.get("t") == "err" and msg.get("code") == "SESSION":
                    sid = None; out["rehello"] += 1; result = "rehello"
        out["polls"].append((t0, sim.now, result))
        sim.run_until(lambda: False, limit_ms=max(10, poll_ms - 10))
    out["end_ms"] = sim.now
    out["sessions"] = sorted(out["sessions"])
    return out


def _quantile(values, q):
    v = sorted(values)
    return v[min(len(v) - 1, int(q * len(v)))] if v else 0


STALE_MS = 3000   # the reference client's staleMs (ClientConfig, docs/20): data older than this shows as Aging


def judge_session(out, rtt_limit_ms=1500, idle_factor=1.5, stale_ms=STALE_MS, slack_polls=1):
    """Verdict on a navlink_session() result, from what was measured rather than from the run length (docs/59).

    Fails on any of:
      - an invalid body or a transport error;
      - delayed responses: p95 round trip above rtt_limit_ms;
      - a stall: idle time between one answer and the next request (or before the first / after the last) above
        idle_factor x poll_ms. The loop waits poll_ms - 10 after every answer, so a skipped or stuck poll shows here
        whatever the latency;
      - data the unit would show as stale: more than stale_ms between two good answers (or to the end of the run);
      - missing updates: fewer good answers than active time / measured cycle, minus slack_polls (the poll cut off by
        the end), where cycle = poll_ms + median round trip. Latency lowers the expected count only by what was
        measured; it never excuses an error, a stall or a stale gap.
    Returns (ok, details)."""
    polls, poll_ms = out["polls"], out["poll_ms"]
    good = [p for p in polls if p[2] in ("state", "hello", "rehello")]
    rtts = [p[1] - p[0] for p in polls if p[2] != "error"]
    d = {"polls": len(polls), "good": len(good), "invalid": out["invalid"], "errors": out["errors"]}
    if not good:
        d["reason"] = "no good answer"
        return False, d
    rtt_med, rtt_p95 = _quantile(rtts, 0.5), _quantile(rtts, 0.95)
    cycle = poll_ms + rtt_med
    active = out["end_ms"] - good[0][0]
    starts = [p[0] for p in polls] + [out["end_ms"]]
    ends = [out["start_ms"]] + [p[1] for p in polls]
    max_idle = max(s0 - e0 for e0, s0 in zip(ends, starts))
    answers = [p[1] for p in good] + [out["end_ms"]]
    max_answer_gap = max(b - a for a, b in zip(answers, answers[1:])) if len(answers) > 1 else 0
    expected = max(1, int(active // cycle) - slack_polls)
    d.update({"rtt_median_ms": rtt_med, "rtt_p95_ms": rtt_p95, "cycle_ms": cycle, "active_ms": active,
              "expected_min": expected, "max_idle_ms": max_idle, "idle_limit_ms": int(idle_factor * poll_ms),
              "max_answer_gap_ms": max_answer_gap, "stale_ms": stale_ms})
    reasons = []
    if out["invalid"]:
        reasons.append("invalid bodies")
    if out["errors"]:
        reasons.append("transport errors")
    if rtt_p95 > rtt_limit_ms:
        reasons.append("delayed responses (p95 %d ms > %d)" % (rtt_p95, rtt_limit_ms))
    if max_idle > idle_factor * poll_ms:
        reasons.append("stall: %d ms without a request > %d" % (max_idle, int(idle_factor * poll_ms)))
    if max_answer_gap > stale_ms:
        reasons.append("stale: %d ms between answers > %d" % (max_answer_gap, stale_ms))
    if len(good) < expected:
        reasons.append("missing updates (%d < %d)" % (len(good), expected))
    d["reason"] = "; ".join(reasons) or "ok"
    return not reasons, d


# ---------------------------------------------------------------- real-socket modes (S0.3)
class _Sink:
    sink = None


class _SocketTx:
    def __init__(self, sock):
        self.sock, self.bytes, self.up = sock, 0, True

    def write(self, data):
        if not self.up:
            return
        try:
            self.sock.sendall(data)
            self.bytes += len(data)
        except OSError:
            self.up = False


class RealtimeLink:
    """Wall-clock stand-in for Sim: one side (unit or phone) of the simulator on a connected TCP socket."""

    def __init__(self, sock):
        self.sock = sock
        self.t0 = time.monotonic()
        self.rx = _Sink()
        self.tx = _SocketTx(sock)
        self.peer = None            # object with tick()
        self.closed = False
        self.bytes_in = 0

    @property
    def now(self):
        return int((time.monotonic() - self.t0) * 1000)

    def step(self, ms=10):
        if not self.closed:
            r, _, _ = select.select([self.sock], [], [], ms / 1000.0)
            if r:
                try:
                    data = self.sock.recv(65536)
                except OSError:
                    data = b""
                if not data:
                    self.closed = True
                else:
                    self.bytes_in += len(data)
                    self.rx.sink(data)
        else:
            time.sleep(ms / 1000.0)
        self.peer.tick()

    def run_until(self, cond, limit_ms=60000, step=10):
        end = self.now + limit_ms
        while self.now < end:
            self.step(step)
            if cond():
                return True
        return False

    def fetch(self, url, limit_ms=30000):
        ex = self.unit.get(url)
        if ex.error is None:
            self.run_until(lambda: ex.status is not None or ex.error is not None, limit_ms=limit_ms)
        return ex


PCF_UUID = "2AA1B750-4346-420E-80CF-8F38CE1AD163"


def sdp_channel(addr, uuid=PCF_UUID):
    """RFCOMM channel of the phone's service record with [uuid], found over SDP as the unit does (docs/49). Uses
    `sdptool browse` (its `search` does not take 128-bit UUIDs) and reads the Channel line of the matching record."""
    out = subprocess.run(["sdptool", "browse", addr], capture_output=True, text=True, timeout=60).stdout
    return parse_sdp_channel(out, uuid)


def parse_sdp_channel(browse_output, uuid=PCF_UUID):
    for record in re.split(r"\n(?=Service Name:)", browse_output):
        if uuid.lower() in record.lower():
            m = re.search(r"Channel:\s*(\d+)", record)
            if m:
                return int(m.group(1))
    raise OSError("no SDP record for %s" % uuid)


def rfcomm_socket(spec):
    """S0.4: ADDR or ADDR/CHANNEL -> connected RFCOMM socket (Linux/BlueZ). The link must be paired; BlueZ then encrypts."""
    addr, _, ch = spec.partition("/")
    channel = int(ch) if ch else sdp_channel(addr)
    sock = socket.socket(socket.AF_BLUETOOTH, socket.SOCK_STREAM, socket.BTPROTO_RFCOMM)
    sock.settimeout(15)
    sock.connect((addr, channel))
    sock.settimeout(None)
    return sock


def tcp_socket(hostport):
    host, port = hostport.rsplit(":", 1)
    sock = socket.create_connection((host, int(port)), timeout=10)
    sock.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
    return sock


def connect_mode(hostport, seconds, send_dcc=True, dump=None, sock=None):
    """Python virtual VP2 against a phone endpoint over a socket (TCP bridge or, with [sock], RFCOMM). Exit 0 only if every check passes."""
    if sock is None:
        sock = tcp_socket(hostport)
    t_open = time.monotonic()
    rt = RealtimeLink(sock)
    unit = UnitClient(rt, send_dcc=send_dcc)
    unit.attach(rt.rx, rt.tx)
    rt.unit = unit
    rt.peer = unit
    unit.dial()
    if send_dcc:
        rt.run_until(lambda: unit.link_state != "DCC", limit_ms=10000)
    res = {"link": unit.link_state, "checks": {}}
    if unit.link_state != "UP":
        print(json.dumps(res)); return 1
    c = res["checks"]
    props = [rt.fetch("http://%s/app/properties?network_type=&access_token=&expiration_date=&current_date=&user_name="
                      "&fiat_id=&environment=PROD&force_refresh=0" % PHONE_IP) for _ in range(3)]
    try:
        c["app_properties"] = all(p.status == 200 for p in props) and \
            parse_properties_xml(props[0].body).get("environment") == "PROD" and not props[0].headers.get("x-pcf-code")
    except Exception as e:  # noqa: BLE001
        c["app_properties"] = "error %s" % e
    gps = rt.fetch("http://%s/app/properties?gps=1" % PHONE_IP)
    c["gps"] = gps.status == 200 and parse_properties_xml(gps.body) == {"gps": "NO_GPS"}
    up = rt.fetch("https://uconnect.mobility-managed.com/x")
    c["upstream_refused"] = up.status == 502 and "x-pcf-code" not in up.headers
    c["unknown_path_404"] = rt.fetch("http://%s/nothing" % PHONE_IP).status == 404
    out = navlink_session(rt, seconds)
    c["navlink_valid"], res["judge"] = judge_session(out)
    res.update({k: v for k, v in out.items() if k != "polls"})
    res.update({"dcc": send_dcc, "bytes_up": rt.tx.bytes, "bytes_down": rt.bytes_in, "seconds_open": round(time.monotonic() - t_open, 1),
                "retransmissions": sum(cn.retransmissions for cn in unit.stack.conns.values())})
    if dump:
        os.makedirs(dump, exist_ok=True)
        with open(os.path.join(dump, "result.json"), "w") as f:
            json.dump(res, f, indent=1)
    sock.close()
    print(json.dumps(res, indent=1))
    return 0 if all(v is True for v in c.values()) else 1


def serve_mode(port, seconds, speedup=5.0, answer_dcc=True):
    """Python phone endpoint waiting for one unit at a time on 127.0.0.1:PORT; prints a JSON summary at the end."""
    srv = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    srv.bind(("127.0.0.1", port))
    srv.listen(1)
    print("LISTENING %d" % srv.getsockname()[1], flush=True)
    deadline = time.monotonic() + seconds
    t0 = time.monotonic()
    nav = Phone(lambda t: route.demo_route().sample(t * speedup), seed=1)
    summary = {"links": 0, "dcc_answered": 0, "requests": 0, "bad_packets": 0}
    while time.monotonic() < deadline:
        srv.settimeout(max(0.05, deadline - time.monotonic()))
        try:
            sock, _ = srv.accept()
        except socket.timeout:
            break
        summary["links"] += 1
        rt = RealtimeLink(sock)
        rt.t0 = t0
        phone = PhoneEndpoint(rt, nav, answer_dcc=answer_dcc)
        phone.attach(rt.rx, rt.tx)
        rt.peer = phone
        while not rt.closed and time.monotonic() < deadline:
            rt.step(10)
        summary["dcc_answered"] += phone.dcc_seen
        summary["requests"] += len(phone.log)
        summary["bad_packets"] += phone.stack.stats["bad_packets"]
        sock.close()
    srv.close()
    print(json.dumps(summary), flush=True)
    return 0


def slip_vectors(n, seed):
    rnd = random.Random(seed)
    for _ in range(n):
        size = rnd.randint(0, 600)
        raw = bytes(rnd.choice((SLIP_END, SLIP_ESC, rnd.randrange(256))) if rnd.random() < 0.3 else rnd.randrange(256)
                    for _ in range(size))
        print("%s\t%s" % (raw.hex(), slip_encode(raw).hex()))
    return 0


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--seconds", type=int, default=20)
    ap.add_argument("--no-dcc", action="store_true", help="unit skips the CLIENT/CLIENTSERVER exchange")
    ap.add_argument("--connect", metavar="HOST:PORT", help="unit side over a socket to a phone endpoint (S0.3)")
    ap.add_argument("--rfcomm", metavar="ADDR[/CH]", help="unit side over Bluetooth RFCOMM to the phone (S0.4); channel from SDP if omitted")
    ap.add_argument("--serve", metavar="PORT", type=int, help="phone side on 127.0.0.1:PORT (S0.3)")
    ap.add_argument("--dump", metavar="DIR", help="with --connect: write result.json here")
    ap.add_argument("--slip-vectors", nargs=2, type=int, metavar=("N", "SEED"))
    a = ap.parse_args(argv)
    if a.slip_vectors:
        return slip_vectors(*a.slip_vectors)
    if a.rfcomm:
        return connect_mode(a.rfcomm, a.seconds, send_dcc=not a.no_dcc, dump=a.dump, sock=rfcomm_socket(a.rfcomm))
    if a.connect:
        return connect_mode(a.connect, a.seconds, send_dcc=not a.no_dcc, dump=a.dump)
    if a.serve is not None:
        return serve_mode(a.serve, a.seconds)
    sim = Sim(send_dcc=not a.no_dcc)
    if not sim.connect_rfcomm():
        print(json.dumps({"link": sim.unit.link_state})); return 1
    props = sim.fetch("http://%s/app/properties?network_type=&access_token=&environment=PROD" % PHONE_IP)
    res = navlink_session(sim, a.seconds)
    ok, res["judge"] = judge_session(res)
    res.pop("polls")
    res.update({"link": sim.unit.link_state, "dcc_answered": sim.phone.dcc_seen,
                "app_properties": parse_properties_xml(props.body) if props.status == 200 else props.error,
                "bytes_up": sim.up.bytes, "bytes_down": sim.down.bytes})
    print(json.dumps(res, indent=1))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
