"""The wiper's stroke in weather.py, apart so that strips.py can use it without Blender. Units of the glass, degrees from the left to the right."""
import math

PIVOT = (0.02, -0.98)          # its axis lies below the picture
R0, R1 = 0.40, 1.245           # it wipes between these
FROM, TO, START, END = 136, 37, 0.08, 1.10


def turned(t):
    """The blade's angle at t: it starts and stops softly."""
    k = min(1.0, max(0.0, (t - START) / (END - START)))
    return math.radians(FROM + (TO - FROM) * (0.45 * k + 0.55 * k * k * (3 - 2 * k)))
