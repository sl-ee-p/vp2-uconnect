#!/usr/bin/env python3
"""Phase S0.1 end-to-end probe: poll a live NavLink v1 phone endpoint like a unit would and check every reply.

Typical use (phone running VP2 Companion in "Loopback HTTP" mode, nothing else involved):
    adb forward tcp:18765 tcp:8765
    python3 tools/navlink_probe.py --url http://127.0.0.1:18765 --seconds 120 --jsonl out.jsonl

Each body is validated with the reference Python validator (navlink/sim/navlink_sim/validate.py). The probe
re-handshakes on 410 like the unit client, and reports sessions, sequence behaviour (strictly increasing per
session, repeats allowed between samples), the age field, status/manoeuvre histograms and transport errors.
Exit code 0 only if no invalid body was seen. Read-only: it sends only GET /navlink/hello and /navlink/state.
"""
import argparse
import collections
import json
import os
import sys
import time
import urllib.error
import urllib.request

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "navlink", "sim"))
from navlink_sim import validate  # noqa: E402


def get(url, timeout):
    """Returns (status, body) or (None, error string) on a transport failure."""
    try:
        with urllib.request.urlopen(url, timeout=timeout) as r:
            return r.status, r.read()
    except urllib.error.HTTPError as e:
        return e.code, e.read()
    except Exception as e:  # connection refused, reset, timeout
        return None, f"{type(e).__name__}: {e}"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--url", default="http://127.0.0.1:18765")
    ap.add_argument("--seconds", type=float, default=60)
    ap.add_argument("--period", type=float, default=1.0, help="poll period in seconds (unit default 1 s)")
    ap.add_argument("--timeout", type=float, default=2.5)
    ap.add_argument("--jsonl", help="append one JSON line per poll to this file")
    a = ap.parse_args(argv)

    out = open(a.jsonl, "a", encoding="utf-8") if a.jsonl else None
    sid, last_seq = None, 0
    c = collections.Counter()
    status_hist, man_hist, sessions, max_age = collections.Counter(), collections.Counter(), [], 0
    seq_backwards = 0
    end = time.monotonic() + a.seconds
    while time.monotonic() < end:
        t0 = time.monotonic()
        if sid is None:
            code, body = get(f"{a.url}/navlink/hello?min=1&max=1", a.timeout)
            path = "hello"
        else:
            code, body = get(f"{a.url}/navlink/state?v=1&sid={sid}", a.timeout)
            path = "state"
        rec = {"t": round(time.time(), 3), "path": path, "code": code}
        if code is None:
            c["transport_error"] += 1
            rec["error"] = body
        else:
            try:
                msg = validate.parse(body)
                rec["msg"] = msg
                c[f"{path}_{code}"] += 1
                if msg["t"] == "hello":
                    sid, last_seq = msg["sid"], 0
                    sessions.append(sid)
                elif msg["t"] == "state":
                    if msg["sid"] != sid:
                        c["sid_mismatch"] += 1
                    if msg["seq"] < last_seq:
                        seq_backwards += 1
                    elif msg["seq"] == last_seq:
                        c["seq_repeat"] += 1
                    last_seq = msg["seq"]
                    max_age = max(max_age, msg["age"])
                    status_hist[msg["st"]] += 1
                    if msg["st"] == 1:
                        man_hist[msg["man"]] += 1
                elif msg["t"] == "err" and msg["code"] == "SESSION":
                    sid = None   # 410: re-handshake, as the unit client does
            except validate.Invalid as e:
                c["invalid"] += 1
                rec["invalid"] = str(e)
                rec["raw"] = body.decode("utf-8", "replace")
        if out:
            out.write(json.dumps(rec, ensure_ascii=False) + "\n")
        time.sleep(max(0.0, a.period - (time.monotonic() - t0)))

    summary = {
        "counts": dict(c), "sessions": sessions, "seq_backwards_within_session": seq_backwards,
        "max_age_ms": max_age, "status_hist": dict(status_hist), "maneuver_hist": dict(man_hist),
    }
    print(json.dumps(summary, ensure_ascii=False))
    return 0 if c["invalid"] == 0 and seq_backwards == 0 and c["sid_mismatch"] == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
