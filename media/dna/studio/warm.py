"""The engine is warm: the coolant gauge under ice. The eye starts close to the frozen needle; it breaks loose and climbs, the ice melts away from it, drops run down the glass, and the light turns
from cold blue to the red of the instrument. The words stand on the black glass below, written by the unit itself. The dial as in dial.py."""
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

LOW, HIGH, COLD, HOT, GOAL, STILL = 50, 130, 70, 118, 80, 1.42
FONT = os.environ["DNA_FONTS"] + "/"
BLUE, RED = Vector((0.10, 0.42, 1.0)), Vector((1.0, 0.03, 0.035))
o = {}


def angle(v):
    return math.radians(183 - 186 * (v - LOW) / (HIGH - LOW))


def water(t):
    """What the needle says: it sticks in the ice, tears loose, climbs, and settles."""
    if t < 0.22:
        return LOW + 1.0 * smooth(part(t, 0.05, 0.22))
    if t < 1.12:
        return lerp(LOW + 1, GOAL + 2.2, smooth(part(t, 0.22, 1.12)) ** 1.15)
    k = t - 1.12
    return GOAL + 2.2 * math.exp(-7 * k) * math.cos(9 * k)


def warmth(t):
    return smooth(part(t, 0.35, 1.25))


def melt(t):
    """How far from the middle the ice has gone."""
    return lerp(0.05, 1.75, part(t, 0.16, STILL) ** 1.25)


def frost(m):
    """The glass: ice beyond the melting line, drops on the way behind it, clear where it has long gone. Returns the node that holds the line's radius."""
    n, l = m.node_tree.nodes, m.node_tree.links
    n.clear()

    def new(kind, **set_):
        x = n.new(kind)
        for k, v in set_.items():
            setattr(x, k, v)
        return x

    def math_(op, a, b=None, c=None):
        x = new("ShaderNodeMath", operation=op)
        for i, v in enumerate((a, b, c)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                x.inputs[i].default_value = v
            else:
                l.new(v, x.inputs[i])
        return x.outputs[0]

    def ramp(v, a, b, c=0.0, d=1.0):
        x = new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        l.new(v, x.inputs[0])
        for i, y in ((1, a), (2, b), (3, c), (4, d)):
            if isinstance(y, (int, float)):
                x.inputs[i].default_value = y
            else:
                l.new(y, x.inputs[i])
        return x.outputs[0]

    tc = new("ShaderNodeTexCoord").outputs["Object"]
    length = new("ShaderNodeVectorMath", operation="LENGTH")
    l.new(tc, length.inputs[0])

    def noise(scale, detail, rough=0.55, warp=0.0):
        x = new("ShaderNodeTexNoise")
        l.new(tc, x.inputs["Vector"])
        for k, v in (("Scale", scale), ("Detail", detail), ("Roughness", rough), ("Distortion", warp)):
            x.inputs[k].default_value = v
        return x.outputs["Fac"]

    def cells(scale, feature, warp=None):
        x = new("ShaderNodeTexVoronoi", feature=feature)
        if warp:
            add = new("ShaderNodeVectorMath", operation="MULTIPLY_ADD")
            col = new("ShaderNodeTexNoise")
            l.new(tc, col.inputs["Vector"])
            col.inputs["Scale"].default_value = 5.0
            l.new(col.outputs["Color"], add.inputs[0])
            add.inputs[1].default_value = (warp, warp, warp)
            l.new(tc, add.inputs[2])
            l.new(add.outputs[0], x.inputs["Vector"])
        else:
            l.new(tc, x.inputs["Vector"])
        x.inputs["Scale"].default_value = scale
        return x.outputs["Distance"]

    line = new("ShaderNodeValue")
    far = math_("ADD", length.outputs["Value"], math_("MULTIPLY", math_("SUBTRACT", noise(3.2, 5), 0.5), 1.05))
    ice = ramp(math_("SUBTRACT", far, line.outputs[0]), -0.015, 0.07)
    # crystals: long feathers between the cells' edges, and fine grain
    needles = math_("SUBTRACT", 1.0, ramp(cells(9.0, "DISTANCE_TO_EDGE", 0.9), 0.0, 0.13))
    fine = math_("SUBTRACT", 1.0, ramp(cells(34, "DISTANCE_TO_EDGE", 0.6), 0.0, 0.12))
    grain = noise(60, 4, 0.7)
    crystal = math_("ADD", math_("ADD", math_("MULTIPLY", needles, 0.55), math_("MULTIPLY", fine, 0.30)), math_("MULTIPLY", grain, 0.45))
    thick = ramp(noise(2.1, 3, 0.5, 0.4), 0.30, 0.70, 0.45, 1.0)

    white = new("ShaderNodeBsdfPrincipled")
    white.inputs["Base Color"].default_value = (0.86, 0.94, 1.0, 1)
    white.inputs["Roughness"].default_value = 0.40
    white.inputs["Emission Color"].default_value = (0.45, 0.72, 1.0, 1)
    white.inputs["Emission Strength"].default_value = 0.10
    white.inputs["Specular IOR Level"].default_value = 0.9
    bump = new("ShaderNodeBump")
    bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = 0.75, 0.012
    l.new(crystal, bump.inputs["Height"])
    l.new(bump.outputs[0], white.inputs["Normal"])
    clear = new("ShaderNodeBsdfTransparent")

    # drops: round, of several sizes, the fresh ones near the ice
    drop = math_("MAXIMUM", ramp(cells(11, "F1"), 0.34, 0.20), math_("MULTIPLY", ramp(cells(24, "F1"), 0.34, 0.16), 0.6))
    wet = math_("MULTIPLY", ramp(math_("SUBTRACT", far, line.outputs[0]), -0.95, -0.15), ramp(noise(5, 2), 0.40, 0.52))
    glass = new("ShaderNodeBsdfPrincipled")
    glass.inputs["Base Color"].default_value = (1, 1, 1, 1)
    glass.inputs["Roughness"].default_value = 0.02
    glass.inputs["Transmission Weight"].default_value = 1.0
    glass.inputs["IOR"].default_value = 1.33
    dome = new("ShaderNodeBump")
    dome.inputs["Strength"].default_value, dome.inputs["Distance"].default_value = 1.0, 0.03
    l.new(drop, dome.inputs["Height"])
    l.new(dome.outputs[0], glass.inputs["Normal"])

    a, b, end = new("ShaderNodeMixShader"), new("ShaderNodeMixShader"), new("ShaderNodeOutputMaterial")
    l.new(math_("MULTIPLY", wet, ramp(drop, 0.05, 0.25)), a.inputs[0])
    l.new(clear.outputs[0], a.inputs[1])
    l.new(glass.outputs[0], a.inputs[2])
    l.new(math_("MULTIPLY", ice, math_("MULTIPLY", thick, ramp(crystal, 0.10, 0.62, 0.40, 1.0))), b.inputs[0])
    l.new(a.outputs[0], b.inputs[1])
    l.new(white.outputs[0], b.inputs[2])
    l.new(b.outputs[0], end.inputs[0])
    return line


def build():
    w = s.reset()
    o["world"] = w.node_tree.nodes["Background"].inputs[0]
    figures = bpy.data.fonts.load(FONT + "exo2_Exo2-Italic-SemiBold.ttf")
    chrome, black = instrument()
    o["halo"] = s.glowing("halo", BLUE, 0)
    o["ring"] = s.mesh("ring", [], [], o["halo"])
    o["outer"] = s.glowing("outer", BLUE, 0)
    s.lathe("outer", [(1.16, -0.335), (1.19, -0.335)], o["outer"])

    white, red, blue = s.glowing("white", (1.0, 0.95, 0.93), 2.6), s.glowing("red", RED, 1.6), s.glowing("blue", BLUE, 3.0)
    for i in range(LOW, HIGH + 1, 2):
        big, half = i % 20 == 10, i % 10 == 0
        a, r1, r0, b = angle(i), 0.945, 0.945 - (0.125 if big else 0.085 if half else 0.05), 0.0105 if big else 0.006 if half else 0.0035
        u, n = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        s.mesh("tick", [u * r0 - n * b, u * r1 - n * b, u * r1 + n * b, u * r0 + n * b], [(3, 2, 1, 0)], blue if i <= COLD else red if i >= HOT else white).location.z = 0.012
    for a0, a1, m in ((LOW, COLD, blue), (HOT, HIGH, red)):
        n, v = 40, []
        for i in range(n + 1):
            a = angle(lerp(a0, a1, i / n))
            v += [(math.cos(a) * 0.955, math.sin(a) * 0.955, 0.010), (math.cos(a) * 0.978, math.sin(a) * 0.978, 0.016)]
        s.mesh("zone", v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)], m)
    for i in range(LOW, HIGH + 1, 20):
        o["n%d" % i] = s.glowing("n%d" % i, BLUE if i <= COLD else RED if i >= HOT else (1.0, 0.95, 0.93), 1.5)
        t = s.text(str(i), 0.185, figures, o["n%d" % i])
        r = 0.70
        t.location = (math.cos(angle(i)) * r, math.sin(angle(i)) * r, 0.013)
    dim = s.glowing("dim", (1.0, 0.9, 0.88), 0.9)
    for txt, y, size in (("acqua", 0.37, 0.092), ("°C", 0.275, 0.070)):
        s.text(txt, size, figures, dim).location = (0, y, 0.012)

    pivot = bpy.data.objects.new("pivot", None)
    bpy.context.collection.objects.link(pivot)
    pivot["moves"] = True
    o["needle"] = s.glowing("needle", RED, 12)
    core = s.glowing("core", (1.0, 0.24, 0.16), 20)
    a = s.mesh("needle", [(0.02, -0.024, 0.085), (0.885, -0.0075, 0.085), (0.905, 0, 0.085), (0.885, 0.0075, 0.085), (0.02, 0.024, 0.085), (0.02, 0, 0.105), (0.885, 0, 0.094)],
               [(0, 1, 6, 5), (1, 2, 6), (2, 3, 6), (3, 4, 5, 6), (4, 0, 5), (4, 3, 2, 1, 0)], o["needle"])
    b = s.mesh("core", [(0.10, -0.0045, 0.108), (0.87, -0.0022, 0.098), (0.87, 0.0022, 0.098), (0.10, 0.0045, 0.108)], [(0, 1, 2, 3)], core)
    a.parent = b.parent = pivot
    o["pivot"] = pivot
    s.lathe("hub", [(0.0, 0.165), (0.082, 0.165), (0.098, 0.155), (0.105, 0.135), (0.108, 0.02)], black)
    s.lathe("hubring", [(0.096, 0.1555), (0.100, 0.162), (0.108, 0.160), (0.113, 0.146), (0.113, 0.02)], chrome)

    ice = bpy.data.materials.new("ice")
    ice.use_nodes = True
    o["line"] = frost(ice)
    s.lathe("glass", [(0.0, 0.192), (0.5, 0.192), (1.035, 0.192)], ice)
    s.lathe("rime", [(1.052, 0.236), (1.075, 0.254), (1.10, 0.236), (1.119, 0.10)], ice)

    # water that runs down the glass once the ice has gone
    rnd = random.Random(4)
    wet = s.material("wet", (1, 1, 1), 0.0, 0.02, Transmission_Weight=1.0, IOR=1.33)
    o["runs"] = []
    for i in range(16):
        r = rnd.uniform(0.016, 0.028)
        x = rnd.uniform(-0.85, 0.85)
        top = min(0.75, math.sqrt(max(0.05, 0.92 - x * x))) * rnd.uniform(0.45, 0.98)
        q = s.lathe("run", [(0.0, 0.55 * r), (0.5 * r, 0.47 * r), (0.85 * r, 0.27 * r), (r, 0.0)], wet, 20)
        q["moves"] = True
        o["runs"].append((q, x, top, rnd.uniform(0.55, 1.15), rnd.uniform(0.35, 0.9)))
    o["cover"], o["edge"] = cover(black, BLUE)

    o["top"] = s.area("top", (0.2, 2.8, 2.4), (0, 0.3, 0), 3.0, 34, (0.80, 0.90, 1.0), 0.4)
    o["left"] = s.area("left", (-3.0, 0.4, 1.4), (0, 0, 0), 0.4, 10, (0.45, 0.70, 1.0), 2.4)
    o["right"] = s.area("right", (3.2, 0.9, 1.0), (0.4, 0, 0), 0.4, 14, BLUE, 2.4)
    o["cam"] = s.camera(62, 5.6)


def arc(v):
    """The ring of light, lit from the cold end to where the needle is."""
    n, end, p = 96, angle(max(v, LOW + 0.3)), []
    for i in range(n + 1):
        a = lerp(angle(LOW), end, i / n)
        p += [(math.cos(a) * 0.990, math.sin(a) * 0.990, 0.022), (math.cos(a) * 1.004, math.sin(a) * 1.004, 0.060)]
    d = o["ring"].data
    d.clear_geometry()
    d.from_pydata(p, [], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)])
    d.update()


def pose(t):
    v = water(t) + (0.35 * math.sin(t * 61) * part(t, 0.08, 0.2) if t < 0.3 else 0)
    o["pivot"].rotation_euler = Euler((0, 0, angle(v)))
    k = smooth(part(t, 0.18, 1.05))
    at = Vector((-1.05 + 0.10 * t, -0.95, 1.05)).lerp(Vector((0.0, -0.95, 4.42)), k)
    to = Vector((-0.52, 0.16, 0.10)).lerp(Vector((0.0, 0.225, 0.0)), k)
    s.aim(o["cam"], at, to, lerp(-0.30, 0.0, k))
    o["cam"].data.dof.focus_distance = lerp(1.62, (Vector((0, 0.1, 0.1)) - at).length, k)
    o["cam"].data.dof.aperture_fstop = lerp(8, 40, k)
    for x in o["cover"]:
        x.location.y = lerp(-1.6, 0, out(part(t, 0.85, 1.15)))
    for q, x, top, born, speed in o["runs"]:
        k = max(0.0, t - born)
        fall = speed * (0.35 * k + 0.55 * k * k) * (1 + 0.25 * math.sin(9 * k + x * 20))
        q.location = (x + 0.006 * math.sin(k * 14 + x * 9), top - fall, 0.193)
        g = min(1.0, k / 0.12)
        q.scale = (g, g * (1 + 1.1 * min(1.0, speed * k)), g)


def light(t):
    h, v = warmth(t), water(t)
    c = BLUE.lerp(RED, h)
    glow = 1 + 0.9 * math.exp(-((t - 1.2) / 0.12) ** 2)
    for m in (o["halo"], o["outer"], o["edge"]):
        m.node_tree.nodes["Emission"].inputs[0].default_value = (*c, 1)
    arc(v)
    s.power(o["halo"], (3.5 + 4.5 * h) * glow)
    s.power(o["outer"], (1.5 + 7.5 * h) * glow)
    s.power(o["edge"], (1.5 + 7 * h) * glow)
    s.power(o["needle"], 9 + 5 * h)
    o["world"].default_value = (*Vector((0.010, 0.022, 0.050)).lerp(Vector((0.010, 0.004, 0.006)), h), 1)
    o["right"].data.color = BLUE.lerp(Vector((1.0, 0.16, 0.18)), h)
    o["left"].data.color = Vector((0.45, 0.70, 1.0)).lerp(Vector((1.0, 0.75, 0.72)), h)
    o["top"].data.energy = lerp(95, 34, h)
    o["line"].outputs[0].default_value = melt(t)
    for i in range(LOW, HIGH + 1, 20):
        s.power(o["n%d" % i], 2.3 + 4.0 * math.exp(-((v - i) * 0.09) ** 2))


s.film("warm", build, pose, light, samples=128)
