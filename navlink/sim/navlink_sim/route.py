"""Scripted route: produces the navigation samples a phone navigation app would report.

A route is a list of steps. Step i is driven on ``road`` at ``speed_kmh`` for
``length_m`` metres and ends with manoeuvre ``man`` onto the road of step i+1.
The last step ends with an ARRIVE manoeuvre. Time is in milliseconds since the
start of the drive; the phone-local clock at start is ``start_clock_min``.
"""
from dataclasses import dataclass, field
import math

ARRIVE = 18
STRAIGHT = 2


@dataclass
class Step:
    man: int
    length_m: int
    road: str
    speed_kmh: float
    lim: int = -1


@dataclass
class Route:
    steps: list
    start_clock_min: int = 17 * 60 + 20
    # Source-level overrides: list of (start_ms, end_ms, status) e.g. recalculating windows.
    status_windows: list = field(default_factory=list)

    def __post_init__(self):
        self._t = [0.0]          # cumulative step start times (ms)
        self._s = [0.0]          # cumulative step start positions (m)
        for st in self.steps:
            self._s.append(self._s[-1] + st.length_m)
            self._t.append(self._t[-1] + st.length_m / (st.speed_kmh / 3.6) * 1000.0)

    @property
    def total_m(self):
        return self._s[-1]

    @property
    def duration_ms(self):
        return self._t[-1]

    def _step_at(self, t_ms):
        for i in range(len(self.steps)):
            if t_ms < self._t[i + 1]:
                return i
        return len(self.steps) - 1

    def sample(self, t_ms):
        """Navigation state at drive time t_ms, as NavLink state fields (without t/v/sid/seq/age)."""
        for a, b, st in self.status_windows:
            if a <= t_ms < b:
                return {"st": st}
        if t_ms >= self.duration_ms:
            last = self.steps[-1]
            return {"st": 3, "man": last.man, "dist": 0, "road": last.road, "rd": 0, "rt": 0,
                    "eta": self._eta(t_ms, 0)}
        i = self._step_at(t_ms)
        step = self.steps[i]
        v = step.speed_kmh / 3.6
        pos = self._s[i] + (t_ms - self._t[i]) / 1000.0 * v
        dist = max(0, int(round(self._s[i + 1] - pos)))
        rd = max(0, int(round(self.total_m - pos)))
        rt = max(0, int(round((self.duration_ms - t_ms) / 1000.0)))
        nxt = self.steps[i + 1].road if i + 1 < len(self.steps) else step.road
        out = {"st": 1, "man": step.man, "dist": dist, "road": nxt, "cur": step.road,
               "rd": rd, "rt": rt, "eta": self._eta(t_ms, rt),
               # small, deterministic speed variation around the step speed
               "spd": max(0, int(round(step.speed_kmh + 3 * math.sin(t_ms / 7000.0))))}
        if step.lim > 0:
            out["lim"] = step.lim
        return out

    def _eta(self, t_ms, rt_s):
        return min(14399, int(self.start_clock_min + (t_ms / 1000.0 + rt_s) / 60.0 + 0.5))


def demo_route():
    """A realistic urban/extra-urban route in northern Italy (names are generic)."""
    return Route([
        Step(7, 600, "Via Garibaldi", 35, 50),                       # right onto Via Roma
        Step(32, 650, "Via Roma", 45, 50),                           # roundabout exit 2
        Step(3, 900, "Viale dell\u2019Unit\u00e0 d\u2019Italia", 55, 70),  # bear left
        Step(16, 2600, "SP 41 Vallassina", 80, 90),                  # ramp on the right
        Step(12, 5200, "SS 36 del Lago di Como e dello Spluga", 105, 110),  # keep right
        Step(4, 700, "Via Nazionale", 50, 50),                       # left
        Step(19, 450, "Via Manzoni", 30, 30),                        # destination on the left
    ])
