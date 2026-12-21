#!/usr/bin/env python3
"""S0.4 raw RFCOMM throughput against the companion's test server (debug extra bttest=on, docs/archive/58).

Runs on a Linux/BlueZ host paired with the phone (here: the Raspberry Pi). Measures bulk transfer both ways
on a plain RFCOMM socket, without SLIP/IP/TCP, so it is an upper bound for the PCF link on the same radios. It says
nothing about the car's Bluetooth controller or its UART (docs/34-43).

  python3 tools/rfcomm_throughput.py PHONE_ADDR [--size BYTES] [--rounds N] [--channel CH] [--json FILE]
"""
import argparse
import json
import socket
import sys
import time

sys.path.insert(0, __file__.rsplit("/", 1)[0])
from pcf_sim import sdp_channel  # noqa: E402

TEST_UUID = "6F1C0B2E-5A57-4C1B-9E0B-5032AF0D7A01"


def readline(sock):
    out = bytearray()
    while not out.endswith(b"\n"):
        b = sock.recv(1)
        if not b:
            raise OSError("closed")
        out += b
    return out.decode().strip()


def sink(sock, n):
    """Phone receives n bytes. Returns (wall seconds here, phone ms from first to last byte)."""
    chunk = bytes(range(256)) * 32
    t0 = time.monotonic()
    sock.sendall(b"SINK %d\n" % n)
    left = n
    while left > 0:
        k = min(len(chunk), left)
        sock.sendall(chunk[:k])
        left -= k
    reply = readline(sock)
    return time.monotonic() - t0, int(reply.split()[1])


def source(sock, n):
    """Phone sends n bytes. Returns seconds from the request to the last byte."""
    t0 = time.monotonic()
    sock.sendall(b"SOURCE %d\n" % n)
    left = n
    while left > 0:
        b = sock.recv(min(65536, left))
        if not b:
            raise OSError("closed")
        left -= len(b)
    return time.monotonic() - t0


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("addr")
    ap.add_argument("--size", type=int, default=1_000_000)
    ap.add_argument("--rounds", type=int, default=3)
    ap.add_argument("--channel", type=int)
    ap.add_argument("--json")
    a = ap.parse_args(argv)
    ch = a.channel or sdp_channel(a.addr, TEST_UUID)
    sock = socket.socket(socket.AF_BLUETOOTH, socket.SOCK_STREAM, socket.BTPROTO_RFCOMM)
    sock.settimeout(60)
    t = time.monotonic()
    sock.connect((a.addr, ch))
    res = {"channel": ch, "connect_s": round(time.monotonic() - t, 2), "size": a.size, "up": [], "down": []}
    for _ in range(a.rounds):
        wall, phone_ms = sink(sock, a.size)
        res["up"].append({"wall_s": round(wall, 2), "phone_ms": phone_ms, "kB_s": round(a.size / 1000 / wall, 1)})
        s = source(sock, a.size)
        res["down"].append({"wall_s": round(s, 2), "kB_s": round(a.size / 1000 / s, 1)})
    sock.sendall(b"QUIT\n")
    sock.close()
    for d in ("up", "down"):
        v = sorted(r["kB_s"] for r in res[d])
        res[d + "_median_kB_s"] = v[len(v) // 2]
    print(json.dumps(res, indent=1))
    if a.json:
        with open(a.json, "w") as f:
            json.dump(res, f, indent=1)
    return 0


if __name__ == "__main__":
    sys.exit(main())
