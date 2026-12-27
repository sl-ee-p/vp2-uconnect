"""Which parts of the screen each step of the wiper changes: the patches of weather in ../frames.json. python3 strips.py prints them, --write puts them there.

A step's patch reaches from where the last picture's blade began (its blur included) to the front of the snow it pushes now, in BANDS rows, so that it follows the slanted blade.
Only the snowflakes behind the blade do not go on until the stroke is over."""
import json
import math
import sys
from pathlib import Path

from wiper import FROM, PIVOT, R1, TO, turned  # noqa: F401

PLAN = Path(__file__).resolve().parent.parent / "frames.json"
PX_PER_UNIT, UP, BANDS = 33.5 / 36 * 400, 0.030, 2            # the camera of weather.py: its lens, and how far it looks down
AHEAD, BEHIND = 0.066, 0.046                                  # what the pushed snow and the arm need beside the blade's line


def crossing(a, off, top, bottom):
    """The x between two rows of the screen on a line `off` units to the right of the blade; [] if it does not come through there."""
    xs = []
    for i in range(400):
        r = 0.1 + (R1 + 0.06 - 0.1) * i / 399
        x, z = PIVOT[0] + r * math.cos(a) + off * math.sin(a), PIVOT[1] + r * math.sin(a) - off * math.cos(a)
        if top - 1 <= 120 - (z + UP) * PX_PER_UNIT <= bottom + 1:
            xs.append(200 + x * PX_PER_UNIT)
    return xs


def rects(before, now, opened):
    """before: the time of the last picture, None at the first."""
    r = []
    for i in range(BANDS):
        top, bottom = 240 * i // BANDS, 240 * (i + 1) // BANDS
        front = crossing(turned(now), AHEAD, top, bottom)
        back = crossing(turned(before - opened), -BEHIND, top, bottom) if before is not None else []
        a, b = turned(now), turned(before - opened) if before is not None else math.pi
        right = max(front) if front else (0 if math.cos(a) < 0 else 400)
        left = min(back) if back else (0 if math.cos(b) < 0 else 400)
        x0, x1 = max(0, int(left)), min(400, int(math.ceil(right)))
        if x1 - x0 > 2:
            r.append([x0, top, x1 - x0, bottom - top])
    return r


def main():
    plan = json.loads(PLAN.read_text())
    before, total = None, 0
    for i, f in enumerate(plan["weather"]["pictures"][:plan["weather"]["loop"]]):
        if i == 0:
            continue
        f["on"], f["patches"] = i - 1, rects(before, f["at"], f["open"])
        before = f["at"]
        total += sum(w * h for _, _, w, h in f["patches"])
        print(i, f["at"], round(math.degrees(turned(f["at"]))), f["patches"])
    print("pixels", total)
    if "--write" in sys.argv:
        PLAN.write_text(json.dumps(plan, indent=1))


if __name__ == "__main__":
    main()
