"""Deterministic co-simulation: the real C# client (NavLink.Harness.exe pipe) against
the simulated phone, on a shared virtual millisecond clock.

    run(route_source, plan, duration_ms) -> Trace
"""
import base64
import json
import os
import subprocess
from dataclasses import dataclass, field

from .phone import Phone

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_HARNESS = os.environ.get("NAVLINK_HARNESS", os.path.join(HERE, "..", "..", "out", "NavLink.Harness.exe"))


@dataclass
class Trace:
    snaps: list = field(default_factory=list)      # one dict per harness reply
    requests: list = field(default_factory=list)   # (t, kind, path)
    deliveries: list = field(default_factory=list) # (t, status or "TERR", body bytes)
    log: list = field(default_factory=list)

    def at(self, t):
        """Last snapshot taken at or before t."""
        best = None
        for s in self.snaps:
            if s["now"] <= t:
                best = s
            else:
                break
        return best

    def window(self, a, b):
        return [s for s in self.snaps if a <= s["now"] < b]


class Harness:
    def __init__(self, exe=DEFAULT_HARNESS, config=()):
        self.p = subprocess.Popen(["mono", exe, "pipe", *config], stdin=subprocess.PIPE,
                                  stdout=subprocess.PIPE, text=True, bufsize=1)

    def cmd(self, line):
        self.p.stdin.write(line + "\n")
        self.p.stdin.flush()
        req, snap = None, None
        while True:
            out = self.p.stdout.readline()
            if not out:
                raise RuntimeError("harness exited")
            out = out.rstrip("\n")
            if out == "END":
                return req, snap
            if out.startswith("REQ "):
                _, rid, kind, path = out.split(" ", 3)
                req = (int(rid), kind, path)
            elif out.startswith("SNAP "):
                snap = json.loads(out[5:])

    def close(self):
        try:
            self.p.stdin.write("QUIT\n")
            self.p.stdin.close()
        except BrokenPipeError:
            pass
        self.p.wait(timeout=10)
        self.p.stdout.close()


def run(source, plan, duration_ms, step_ms=50, config=(), phone_kwargs=None, harness_exe=DEFAULT_HARNESS):
    phone = Phone(source, **(phone_kwargs or {}))
    h = Harness(harness_exe, config)
    tr = Trace()
    pending = []   # (due, rid, outcome)
    try:
        t = 0
        while t <= duration_ms:
            plan.apply_phone(phone, t)
            phone.update(t)
            for item in sorted([p for p in pending if p[0] <= t], key=lambda p: p[0]):
                pending.remove(item)
                due, rid, oc = item
                if oc.kind == "response":
                    b64 = base64.b64encode(oc.body).decode() if oc.body else "-"
                    _, snap = h.cmd(f"RESP {rid} {t} {oc.status} {b64}")
                    tr.deliveries.append((t, oc.status, oc.body))
                else:
                    _, snap = h.cmd(f"TERR {rid} {t} {oc.reason.replace(' ', '_')}")
                    tr.deliveries.append((t, "TERR", b""))
                tr.snaps.append(snap)
            req, snap = h.cmd(f"TICK {t}")
            tr.snaps.append(snap)
            if req:
                rid, kind, path = req
                tr.requests.append((t, kind, path))
                oc = plan.exchange(phone, path, t)
                if oc.kind != "none":
                    pending.append((max(oc.due_ms, t + 1), rid, oc))
            t += step_ms
    finally:
        h.close()
    tr.log = plan.log
    return tr
