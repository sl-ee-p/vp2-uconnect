"""Fault injection between the simulated phone and the unit-side client.

A FaultPlan is a list of Fault windows ``[start_ms, end_ms)`` on the shared
simulation timeline. Transport-level kinds affect individual exchanges; phone-level
kinds change the phone's behaviour while the window is active.

Transport kinds: drop (connection refused), blackhole (no answer; the client times
out), delay (extra latency, ms=), duplicate (re-deliver the previous body), reorder
(deliver an older body, back=), malformed (truncate the body), busy (503 BUSY, retry=),
notfound (HTTP 404: phone app without NavLink).
Phone kinds: freeze (navigation source stops, data ages), restart (service restarts
at start_ms with a new session; down until end_ms), version (phone speaks only vmin..vmax),
night (dn=2).
"""
from dataclasses import dataclass, field


@dataclass
class Fault:
    kind: str
    start_ms: int
    end_ms: int
    params: dict = field(default_factory=dict)

    def active(self, t):
        return self.start_ms <= t < self.end_ms


@dataclass
class Outcome:
    kind: str              # "response" | "transport_error" | "none"
    due_ms: int = 0
    status: int = 0
    body: bytes = b""
    reason: str = ""


class FaultPlan:
    def __init__(self, faults=(), latency_ms=60):
        self.faults = list(faults)
        self.latency_ms = latency_ms
        self.history = []          # bodies of successful 200 state responses, oldest first
        self._restarted = set()
        self.log = []

    def _active(self, kind, t):
        for f in self.faults:
            if f.kind == kind and f.active(t):
                return f
        return None

    def apply_phone(self, phone, t):
        """Phone-level faults; call before each exchange and each time step."""
        phone.frozen = self._active("freeze", t) is not None
        v = self._active("version", t)
        phone.versions = (v.params.get("vmin", 2), v.params.get("vmax", 2)) if v else (1, 1)
        phone.night = 2 if self._active("night", t) else 0
        for i, f in enumerate(self.faults):
            if f.kind == "restart" and t >= f.start_ms and i not in self._restarted:
                self._restarted.add(i)
                phone.restart(t)
                self.log.append((t, "phone restart, new sid " + phone.sid))

    def exchange(self, phone, path, t):
        """Unit sends `path` at time t. Returns what reaches the unit and when."""
        self.apply_phone(phone, t)
        half = self.latency_ms // 2
        for kind in ("restart",):
            f = self._active(kind, t)
            if f:
                return Outcome("transport_error", t + half, reason="phone service down")
        if self._active("drop", t):
            return Outcome("transport_error", t + half, reason="connection refused")
        if self._active("blackhole", t):
            return Outcome("none")
        if self._active("notfound", t):
            return Outcome("response", t + self.latency_ms, 404, b"")
        f = self._active("busy", t)
        if f:
            st, body = phone.err("BUSY", 503, retry=f.params.get("retry", 2000))
            return Outcome("response", t + self.latency_ms, st, body)

        status, body = phone.handle(path, t + half)   # the phone answers when the request arrives
        due = t + self.latency_ms
        f = self._active("delay", t)
        if f:
            due += f.params.get("ms", 3000)
        if status == 200 and path.startswith("/navlink/state"):
            if self._active("duplicate", t) and self.history:
                body = self.history[-1]
            elif self._active("reorder", t) and len(self.history) > 1:
                back = min(len(self.history), self._active("reorder", t).params.get("back", 3))
                body = self.history[-back]
            else:
                self.history.append(body)
                del self.history[:-20]
        if self._active("malformed", t):
            body = body[: max(1, len(body) // 2)]
        return Outcome("response", due, status, body)
