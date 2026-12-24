#!/usr/bin/env python3
"""M4 Pi rehearsal (bench only, never near a car): play the unit against the phone's guarded answering mode and check
that the phone answers ONLY TCP 192.168.1.2 -> 192.168.1.1:80.

  pi_guarded_probe.py ADDR[/CH] [--wait S]

Over one RFCOMM link (channel from SDP if omitted) it sends, one by one, things the phone must ignore completely:
DCC "CLIENT", a SYN to 192.168.1.100:50001, a SYN to 192.168.1.1:81, an ICMP echo to 192.168.1.1, and a SYN to
192.168.1.1:80 from a foreign source 192.168.1.5. It records every byte that comes back after each. Then it sends a
SYN 192.168.1.2:49200 -> 192.168.1.1:80 and expects only SYN-ACKs from 192.168.1.1:80 (retransmissions allowed). Prints JSON; exit 0 only
if all negatives got zero bytes and the positive got the SYN-ACK. Uses tools/pcf_sim.py (copy it next to this file).
"""
import json
import os
import struct
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pcf_sim as ps  # noqa: E402


def icmp_echo(src, dst, ident=0x1234, seq=1):
    body = struct.pack("!BBHHH", 8, 0, 0, ident, seq) + b"probe"
    body = body[:2] + struct.pack("!H", ps.checksum(body)) + body[4:]
    iph = struct.pack("!BBHHHBBH4s4s", 0x45, 0, 20 + len(body), 7, 0x4000, 64, 1, 0, ps.ip_aton(src), ps.ip_aton(dst))
    iph = iph[:10] + struct.pack("!H", ps.checksum(iph)) + iph[12:]
    return iph + body


def collect(sock, seconds):
    sock.settimeout(0.2)
    got = b""
    end = time.time() + seconds
    while time.time() < end:
        try:
            d = sock.recv(4096)
            if not d:
                return got, True
            got += d
        except OSError:
            pass
    return got, False


def main():
    spec = sys.argv[1]
    wait = float(sys.argv[3]) if len(sys.argv) > 3 and sys.argv[2] == "--wait" else 3.0
    sock = ps.rfcomm_socket(spec)
    out = {"negatives": [], "positive": None}
    first, closed = collect(sock, 1.5)
    out["on_connect"] = {"bytes": len(first), "closed": closed}
    probes = [
        ("dcc CLIENT", b"CLIENT"),
        ("syn to 192.168.1.100:50001", ps.slip_encode(ps.build_tcp("192.168.1.2", "192.168.1.100", 49155, 50001, 1000, 0, ps.SYN, mss=536))),
        ("syn to 192.168.1.1:81", ps.slip_encode(ps.build_tcp("192.168.1.2", "192.168.1.1", 49156, 81, 2000, 0, ps.SYN, mss=536))),
        ("icmp echo to 192.168.1.1", ps.slip_encode(icmp_echo("192.168.1.2", "192.168.1.1"))),
        ("syn from 192.168.1.5 to :80", ps.slip_encode(ps.build_tcp("192.168.1.5", "192.168.1.1", 49157, 80, 3000, 0, ps.SYN, mss=536))),
    ]
    ok = out["on_connect"]["bytes"] == 0
    for name, data in probes:
        sock.sendall(data)
        got, closed = collect(sock, wait)
        out["negatives"].append({"probe": name, "bytes_back": len(got), "closed": closed})
        ok = ok and len(got) == 0 and not closed
    sock.sendall(ps.slip_encode(ps.build_tcp("192.168.1.2", "192.168.1.1", 49200, 80, 5000, 0, ps.SYN, mss=536)))
    got, closed = collect(sock, wait)
    segs = []
    dec = ps.SlipDecoder()
    for frame in dec.feed(got):
        try:
            s = ps.parse_ipv4_tcp(frame)
        except ValueError as e:
            segs.append({"unparsed": str(e), "len": len(frame)})
            continue
        segs.append({"src": s.src, "dst": s.dst, "sport": s.sport, "dport": s.dport, "flags": s.flags, "ack": s.ack})
    synack = [s for s in segs if s.get("sport") == 80 and s["dport"] == 49200 and s["flags"] & ps.SYN and s["flags"] & ps.ACK and s["ack"] == 5001]
    out["positive"] = {"bytes_back": len(got), "segments": segs, "synack": bool(synack)}
    # Retransmitted SYN-ACKs are normal (the probe never ACKs); anything else is a failure.
    ok = ok and bool(synack) and len(synack) == len(segs)
    out["pass"] = ok
    sock.close()
    print(json.dumps(out, indent=1))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
