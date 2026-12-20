#!/usr/bin/env python3
"""S1-PREP-2 (docs/61): Pi-side rehearsal client for the phone's observe-only PCF listener. Bench use only, never
near a car. It plays the unit: finds the PCF UUID over SDP, connects, sends marked test bytes and records every byte
the phone sends back (must be 0) and when the phone closes the link.

  pi_observe_rehearsal.py ADDR sdp                 # is the PCF record advertised? (channel or "absent")
  pi_observe_rehearsal.py ADDR link [--hold 15]    # one connection; prints JSON
Stdlib only (AF_BLUETOOTH sockets need Linux/BlueZ)."""
import json
import re
import socket
import subprocess
import sys
import time

PCF_UUID = "2aa1b750-4346-420e-80cf-8f38ce1ad163"


def sdp_channel(addr):
    out = subprocess.run(["sdptool", "browse", addr], capture_output=True, text=True, timeout=60).stdout
    for rec in out.split("Service Name:"):
        if PCF_UUID in rec.lower():
            m = re.search(r"Channel:\s*(\d+)", rec)
            if m:
                return int(m.group(1))
    return None


def payload(n):
    # Marker, the DCC request string and a SLIP-framed HTTP request: protocol-looking input the observer must not answer.
    http = b"GET http://192.168.1.1/app/properties?gps=1 HTTP/1.1\r\nHost: 192.168.1.1\r\n\r\n"
    return b"S1REHEARSAL-%d|" % n + b"CLIENT" + b"\xc0" + http + b"\xc0"


def link(addr, n, hold):
    res = {"n": n, "t_start": time.time()}
    ch = sdp_channel(addr)
    res["channel"] = ch
    if ch is None:
        res["result"] = "no PCF SDP record"
        return res
    s = socket.socket(socket.AF_BLUETOOTH, socket.SOCK_STREAM, socket.BTPROTO_RFCOMM)
    s.settimeout(10)
    try:
        s.connect((addr, ch))
    except OSError as e:
        res["result"] = "connect failed: %s" % e
        return res
    t0 = time.time()
    sent = payload(n)
    s.sendall(sent)
    res["sent_hex"] = sent.hex()
    rx = b""
    s.settimeout(0.5)
    closed_after = None
    while time.time() - t0 < hold:
        try:
            d = s.recv(4096)
        except socket.timeout:
            continue
        except OSError as e:
            closed_after = round(time.time() - t0, 2)
            res["close"] = "error: %s" % e
            break
        if not d:
            closed_after = round(time.time() - t0, 2)
            res["close"] = "eof"
            break
        rx += d
    s.close()
    res.update(result="connected", rx_bytes=len(rx), rx_hex=rx.hex(), closed_by_phone_after_s=closed_after)
    return res


def main():
    addr, cmd = sys.argv[1], sys.argv[2]
    if cmd == "sdp":
        ch = sdp_channel(addr)
        print(json.dumps({"sdp_channel": ch, "advertised": ch is not None}))
    elif cmd == "link":
        hold = float(sys.argv[sys.argv.index("--hold") + 1]) if "--hold" in sys.argv else 15
        n = int(sys.argv[sys.argv.index("--n") + 1]) if "--n" in sys.argv else 1
        print(json.dumps(link(addr, n, hold)))


if __name__ == "__main__":
    main()
