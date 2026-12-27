"""Dynamic: the rev counter. The camera starts close to the needle and is thrown back with it; the needle hits the red, sparks fly, the name slams in, and the engine
stays on its limiter. One unit is the dial's radius; the dial lies in the xy plane and looks along +z."""
import math
import os
import random
import sys
from pathlib import Path

import bpy
from mathutils import Euler, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import studio as s  # noqa: E402
from dial import cover, instrument  # noqa: E402
from studio import clamp, lerp, out, part, smooth  # noqa: E402

TOP, RED, STILL = 6, 4.6, 0.495
FONT = os.environ["DNA_FONTS"] + "/"
o = {}


def angle(v):
    """Where a value stands: 0 at nine o'clock, 6 at three."""
    return math.radians(183 - 186 * v / TOP)


def limiter(t):
    """The needle on the limiter: thrown back six times a second, a little less each time it is looked at."""
    k = (t * 4.0) % 1
    return -0.62 * (math.exp(-5.5 * k) - math.exp(-24 * k))


def revs(t):
    if t < 0.03:
        return 0.0
    if t < 0.36:
        return 5.85 * part(t, 0.03, 0.36) ** 1.55
    if t < 1.0:
        k = t - 0.36
        return 5.55 + 0.30 * math.cos(math.tau * 6.2 * k) * math.exp(-10 * k)
    return 5.55 + limiter(t - 1.0)


def heat(t):
    """How hot everything glows. From STILL on nothing but the needle, the red zone and the sparks changes: the last pictures are patches on one still picture."""
    return 0.15 * part(t, 0, 0.3) + 0.85 * part(t, 0.31, 0.37) - 0.38 * smooth(part(t, 0.40, STILL))


def build():
    w = s.reset()
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.010, 0.004, 0.006, 1)
    italic = bpy.data.fonts.load(FONT + "exo2_Exo2-Italic-ExtraBold.ttf")
    figures = bpy.data.fonts.load(FONT + "exo2_Exo2-Italic-SemiBold.ttf")
    chrome, black = instrument()
    o["halo"] = s.glowing("halo", (1.0, 0.03, 0.035), 0)
    o["ring"] = s.mesh("ring", [], [], o["halo"])
    o["outer"] = s.glowing("outer", (1.0, 0.02, 0.03), 0)
    s.lathe("outer", [(1.16, -0.335), (1.19, -0.335)], o["outer"])

    white = s.glowing("white", (1.0, 0.95, 0.93), 2.8)
    o["red"] = s.glowing("red", (1.0, 0.03, 0.045), 2.0)
    for i in range(TOP * 10 + 1):
        v, big, half = i / 10, i % 10 == 0, i % 5 == 0
        a, r1, r0, b = angle(v), 0.945, 0.945 - (0.125 if big else 0.085 if half else 0.05), 0.0105 if big else 0.006 if half else 0.0035
        u, n = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        s.mesh("tick", [u * r0 - n * b, u * r1 - n * b, u * r1 + n * b, u * r0 + n * b], [(3, 2, 1, 0)], white if v < RED else o["red"]).location.z = 0.012
    n = 60
    v = []
    for i in range(n + 1):
        a = angle(lerp(RED, TOP, i / n))
        v += [(math.cos(a) * 0.955, math.sin(a) * 0.955, 0.010), (math.cos(a) * 0.978, math.sin(a) * 0.978, 0.016)]
    s.mesh("zone", v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)], o["red"])
    for i in range(TOP + 1):
        o["n%d" % i] = s.glowing("n%d" % i, (1.0, 0.95, 0.93) if i < 5 else (1.0, 0.045, 0.06), 1.5)
        t = s.text(str(i), 0.215, figures, o["n%d" % i])
        t.location = (math.cos(angle(i)) * 0.715, math.sin(angle(i)) * 0.715, 0.013)
    dim = s.glowing("dim", (1.0, 0.9, 0.88), 0.9)
    for txt, y, size in (("giri", 0.37, 0.092), ("x 1000", 0.285, 0.062)):
        s.text(txt, size, figures, dim).location = (0, y, 0.012)

    o["needle"] = s.glowing("needle", (1.0, 0.03, 0.025), 17)
    core = s.glowing("core", (1.0, 0.24, 0.16), 24)
    pivot = bpy.data.objects.new("pivot", None)
    bpy.context.collection.objects.link(pivot)
    pivot["moves"] = True
    a = s.mesh("needle", [(0.02, -0.024, 0.085), (0.885, -0.0075, 0.085), (0.905, 0, 0.085), (0.885, 0.0075, 0.085), (0.02, 0.024, 0.085), (0.02, 0, 0.105), (0.885, 0, 0.094)],
               [(0, 1, 6, 5), (1, 2, 6), (2, 3, 6), (3, 4, 5, 6), (4, 0, 5), (4, 3, 2, 1, 0)], o["needle"])
    b = s.mesh("core", [(0.10, -0.0045, 0.108), (0.87, -0.0022, 0.098), (0.87, 0.0022, 0.098), (0.10, 0.0045, 0.108)], [(0, 1, 2, 3)], core)
    a.parent = b.parent = pivot
    o["pivot"] = pivot
    s.lathe("hub", [(0.0, 0.165), (0.082, 0.165), (0.098, 0.155), (0.105, 0.135), (0.108, 0.02)], black)
    s.lathe("hubring", [(0.096, 0.1555), (0.100, 0.162), (0.108, 0.160), (0.113, 0.146), (0.113, 0.02)], chrome)

    # sparks: small hot bodies, their paths known for every moment
    rnd = random.Random(11)
    o["sparks"] = []
    hot = [s.glowing("hot%d" % i, c, p) for i, (c, p) in enumerate((((1.0, 0.36, 0.08), 700), ((1.0, 0.62, 0.25), 1100), ((1.0, 0.16, 0.05), 500)))]
    o["hot"] = hot
    for i in range(150):
        r = rnd.uniform(0.0018, 0.0046)
        q = s.mesh("spark", [(r, 0, 0), (-r, 0, 0), (0, r, 0), (0, -r, 0), (0, 0, r), (0, 0, -r)], [(0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5)], hot[i % 3])
        q["moves"] = True
        a = angle(rnd.gauss(5.72, 0.16))
        speed, side = rnd.uniform(0.6, 4.6), rnd.gauss(-0.35, 0.75)
        u, n = Vector((math.cos(a), math.sin(a), 0)), Vector((math.sin(a), -math.cos(a), 0))
        o["sparks"].append((q, u * 0.93 + Vector((0, 0, 0.1)), (u * rnd.uniform(-0.9, 0.9) + n * -side + Vector((0, 0, rnd.uniform(0.1, 1.6)))) * speed, rnd.uniform(0.18, 0.62), 0.35 + rnd.uniform(-0.01, 0.05)))

    o["name"] = s.text("DYNAMIC", 0.262, italic, s.glowing("name", (1.0, 0.97, 0.96), 4.2), 0.0, 1.10)
    o["name"]["moves"] = True
    back = s.text("DYNAMIC", 0.262, italic, s.glowing("back", (1.0, 0.02, 0.035), 2.4), 0.022, 1.10)
    back.location, back.parent = (0, 0, -0.026), o["name"]
    # behind the name the dial's lower part is covered: a lens of black glass with a red edge
    o["cover"], o["edge"] = cover(black, (1.0, 0.03, 0.045))
    s.area("top", (0.2, 2.8, 2.4), (0, 0.3, 0), 3.0, 34, (0.90, 0.86, 1.0), 0.4)
    s.area("left", (-3.0, 0.4, 1.4), (0, 0, 0), 0.4, 10, (1.0, 0.75, 0.72), 2.4)
    s.area("right", (3.2, 0.9, 1.0), (0.4, 0, 0), 0.4, 14, (1.0, 0.16, 0.18), 2.4)
    o["flash"] = s.area("flash", (1.15, -0.10, 0.75), (0.75, 0.0, 0), 0.25, 0, (1.0, 0.45, 0.25), None, False)
    o["cam"] = s.camera(62, 5.6)


def arc(v):
    """The ring of light around the dial, lit from 0 to where the needle is."""
    n, end, p = 96, angle(max(v, 0.02)), []
    for i in range(n + 1):
        a = lerp(angle(0), end, i / n)
        p += [(math.cos(a) * 0.990, math.sin(a) * 0.990, 0.022), (math.cos(a) * 1.004, math.sin(a) * 1.004, 0.060)]
    d = o["ring"].data
    d.clear_geometry()
    d.from_pydata(p, [], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)])
    d.update()


def pose(t):
    v = revs(t)
    o["pivot"].rotation_euler = Euler((0, 0, angle(v)))
    k = smooth(part(t, 0.10, 0.42))
    blow = part(t, 0.345, 0.375) * math.exp(-11 * max(0.0, t - 0.375)) * (1 - smooth(part(t, 0.42, STILL)))
    shake = Vector((0.045 * math.sin(t * 38), 0.040 * math.cos(t * 31), 0.0)) * blow
    at = Vector((-1.20 + 0.25 * t, -1.50, 0.72)).lerp(Vector((0.0, -0.95, 4.42)), k) + shake + Vector((0, 0, -0.55 * blow))
    to = Vector((-0.42, 0.10, 0.05)).lerp(Vector((0.0, 0.225, 0.0)), k) + shake
    s.aim(o["cam"], at, to, lerp(-0.42, 0.0, k) + 0.03 * blow * math.sin(t * 30))
    o["cam"].data.dof.focus_distance = (Vector((math.cos(angle(v)) * 0.6, math.sin(angle(v)) * 0.6, 0.08)).lerp(Vector((0, 0.1, 0.1)), k) - at).length
    o["cam"].data.dof.aperture_fstop = lerp(9, 40, k)
    for x in o["cover"]:
        x.location.y = lerp(-1.6, 0, out(part(t, 0.24, 0.40)))
    n = part(t, 0.40, STILL)
    o["name"].location = (lerp(-2.6, 0.0, out(n, 3)), -0.345, 0.34) if n > 0 else (0, -9, 0)
    o["name"].rotation_euler = Euler((math.radians(-20), 0, 0))
    for q, p, d, life, born in o["sparks"]:
        k = t - born
        q.location = p + d * (0.42 * (1 - math.exp(-k / 0.42))) + Vector((0, -1.7 * k * k, 0)) if k >= 0 else (0, 0, -3)
        q.scale = [max(0.0, 1 - max(0.0, k) / life) ** 0.6] * 3


def light(t):
    h, v = heat(t), revs(t)
    hot = h + (0.75 * limiter(t - 1.0) if t > 1.0 else 0)
    s.power(o["red"], 1.5 + 9 * hot)
    arc(v)
    s.power(o["halo"], 2.5 + 6.5 * h)
    s.power(o["outer"], 0.5 + 11 * h)
    s.power(o["edge"], 1.0 + 9 * h)
    for i in range(TOP + 1):
        near = math.exp(-((v - i) * 1.5) ** 2)
        s.power(o["n%d" % i], 2.3 + (4.0 if i < 5 else 3.0) * near + (2.2 * hot if i > 4 else 0))
    o["flash"].data.energy = 46 * part(t, 0.33, 0.37) * math.exp(-7 * max(0, t - 0.4)) * (1 - part(t, 0.42, STILL))


s.film("dynamic", build, pose, light, samples=96)
