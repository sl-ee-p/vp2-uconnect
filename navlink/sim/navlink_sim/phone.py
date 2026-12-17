"""Simulated phone-side NavLink endpoint (docs/20; HTTP binding section 4).

Transport-agnostic: ``handle(path_and_query, now_ms)`` returns ``(status, body)``.
Time is the phone's own monotonic clock in ms; nothing assumes it matches the unit's.
"""
import json
import random
from urllib.parse import urlsplit, parse_qs

from . import validate

SUPPORTED = (1, 1)


def dumps(obj):
    return json.dumps(obj, separators=(",", ":"), ensure_ascii=False).encode("utf-8")


class Phone:
    def __init__(self, source, seed=1, versions=SUPPORTED, poll_ms=1000, sample_period_ms=1000,
                 server_name="NavLinkSim/0.1"):
        """source(t_ms) -> dict of state fields (st, man, dist, ...), t_ms = phone time."""
        self.source = source
        self.rng = random.Random(seed)
        self.versions = versions
        self.poll_ms = poll_ms
        self.sample_period_ms = sample_period_ms
        self.server_name = server_name
        self.frozen = False          # navigation app stopped delivering samples
        self.night = 0               # dn field: 0 auto, 1 day, 2 night
        self.sid = None
        self.seq = 0
        self.sample = None
        self.sample_at = None
        self.last_now = None
        self.restart(0)

    # ---- lifecycle ----
    def restart(self, now_ms):
        """Service (re)start: new random session id, sequence restarts."""
        old = self.sid
        while True:
            self.sid = "%08x" % self.rng.getrandbits(32)
            if self.sid != old:
                break
        self.seq = 0
        self.sample = None
        self.sample_at = None
        self.last_now = None
        self.update(now_ms)

    def update(self, now_ms):
        """Pull a new sample from the navigation source when one is due."""
        if self.last_now is not None and now_ms < self.last_now:
            return
        self.last_now = now_ms
        if self.frozen:
            return
        if self.sample_at is None or now_ms - self.sample_at >= self.sample_period_ms:
            self.sample = self.source(now_ms)
            self.sample_at = now_ms
            self.seq += 1           # one seq per source sample (docs/20 section 6)

    # ---- message builders ----
    def state_body(self, now_ms):
        m = {"t": "state", "v": 1, "sid": self.sid, "seq": self.seq,
             "age": max(0, min(3600000, now_ms - self.sample_at))}
        m.update(self.sample)
        if self.night:
            m["dn"] = self.night
        return m

    @staticmethod
    def err(code, status, **extra):
        m = {"t": "err", "code": code}
        m.update(extra)
        return status, dumps(m)

    # ---- request handling ----
    def handle(self, path_and_query, now_ms):
        self.update(now_ms)
        u = urlsplit(path_and_query)
        q = {k: v[-1] for k, v in parse_qs(u.query).items()}
        if u.path == "/navlink/hello":
            try:
                cmin, cmax = int(q.get("min", "1")), int(q.get("max", q.get("min", "1")))
            except ValueError:
                return self.err("BADREQ", 400, msg="bad min/max")
            lo, hi = self.versions
            v = min(cmax, hi)
            if v < max(cmin, lo):
                return self.err("VERSION", 426, min=lo, max=hi, msg="no common protocol version")
            body = {"t": "hello", "v": v, "sid": self.sid, "poll": self.poll_ms, "srv": self.server_name}
            return 200, self._checked(body)
        if u.path == "/navlink/state":
            if q.get("sid") != self.sid:
                return self.err("SESSION", 410, msg="unknown sid")
            try:
                v = int(q.get("v", "0"))
            except ValueError:
                v = 0
            if not (self.versions[0] <= v <= self.versions[1]):
                return self.err("VERSION", 426, min=self.versions[0], max=self.versions[1])
            return 200, self._checked(self.state_body(now_ms))
        return 404, b""

    @staticmethod
    def _checked(obj):
        b = dumps(obj)
        validate.parse(b)           # the simulator never emits an invalid message by accident
        return b
