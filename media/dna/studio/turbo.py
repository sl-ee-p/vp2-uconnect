"""Let the turbo cool down: the turbocharger after a hard drive. The wheel in front still turns, the turbine housing behind it glows, and pales from orange to dark iron while the seconds run. The
words and the seconds stand at the left, written by the unit itself.

Not a film that runs by the clock: LEVELS pictures of the glow, each with TURNS positions of the wheel that follow each other for as long as the level stands (media/core/DnaPopup.cs). In
frames.json "at" is level + 0.3 + a tenth for each position. The shaft is the z axis, the compressor in front."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Euler, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import studio as s  # noqa: E402
from studio import lerp  # noqa: E402

HEAT = (1.0, 0.80, 0.62, 0.45, 0.28, 0.10)
o = {}


def cast(m, strength, scale=26):
    """The grain of a sand mould."""
    n, l = m.node_tree.nodes, m.node_tree.links
    tc, noise, bump = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeTexNoise"), n.new("ShaderNodeBump")
    l.new(tc.outputs["Object"], noise.inputs["Vector"])
    noise.inputs["Scale"].default_value, noise.inputs["Detail"].default_value = scale, 6
    bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = strength, 0.012
    l.new(noise.outputs["Fac"], bump.inputs["Height"])
    l.new(bump.outputs[0], n["Principled BSDF"].inputs["Normal"])


def glow(m, near, far):
    """Iron that glows: hottest at depth `near`, cold at `far` (along the shaft), uneven like a casting. Returns the node with the heat, 0 to 1."""
    n, l = m.node_tree.nodes, m.node_tree.links
    heat, tc, xyz, fall, noise = n.new("ShaderNodeValue"), n.new("ShaderNodeTexCoord"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeMapRange"), n.new("ShaderNodeTexNoise")
    fall.interpolation_type = "SMOOTHSTEP"
    fall.inputs[1].default_value, fall.inputs[2].default_value = far, near
    l.new(tc.outputs["Object"], xyz.inputs[0])
    l.new(xyz.outputs[2], fall.inputs[0])
    l.new(tc.outputs["Object"], noise.inputs["Vector"])
    noise.inputs["Scale"].default_value, noise.inputs["Detail"].default_value = 2.4, 5

    def mul(a, b, op="MULTIPLY"):
        x = n.new("ShaderNodeMath")
        x.operation = op
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                x.inputs[i].default_value = v
            else:
                l.new(v, x.inputs[i])
        return x.outputs[0]

    face = n.new("ShaderNodeLayerWeight")                     # the edges of a round body look cooler
    face.inputs[0].default_value = 0.35
    h = mul(mul(heat.outputs[0], fall.outputs[0]), mul(0.72, mul(noise.outputs["Fac"], 0.56), "ADD"))
    h = mul(h, mul(1.0, mul(face.outputs["Facing"], 0.45), "SUBTRACT"))
    ramp = n.new("ShaderNodeValToRGB")
    e = ramp.color_ramp.elements
    e[0].position, e[0].color, e[1].position, e[1].color = 0.0, (0.05, 0.0, 0.0, 1), 1.0, (1.0, 0.60, 0.20, 1)
    for p, c in ((0.25, (0.35, 0.006, 0.0, 1)), (0.50, (1.0, 0.055, 0.004, 1)), (0.75, (1.0, 0.24, 0.025, 1))):
        e.new(p).color = c
    l.new(h, ramp.inputs[0])
    b = n["Principled BSDF"]
    l.new(ramp.outputs[0], b.inputs["Emission Color"])
    l.new(mul(mul(h, 2.3, "POWER"), 15.0), b.inputs["Emission Strength"])
    return heat


def volute(name, z, start, end, inner, mat, turn, way, pipe):
    """A snail shell around the shaft: a tube that grows from radius start to end, then leaves as a straight pipe with a flange."""
    path, n, k = [], 120, 40
    for i in range(n + 1):
        f = i / n
        a, r = turn + way * math.tau * 0.97 * f, lerp(start, end, f)
        path.append((Vector((math.cos(a), math.sin(a), 0)) * (inner + r), r, Vector((math.cos(a), math.sin(a), 0))))
    c, r, u = path[-1]
    t = Vector((-u.y, u.x, 0)) * way
    for i in range(1, 9):
        path.append((c + t * pipe * i / 8, r * (1 + 0.05 * i / 8), u))
    v, f = [], []
    for c, r, u in path:
        for j in range(k):
            b = math.tau * j / k
            v.append(tuple(c + u * r * math.cos(b) + Vector((0, 0, z + r * 0.92 * math.sin(b)))))
    m = len(path)
    for i in range(m - 1):
        for j in range(k):
            a, b = i * k + j, i * k + (j + 1) % k
            f.append((a, b, b + k, a + k))
    f.append(tuple(range(k)))
    s.mesh(name, v, f, mat, True)
    c, r, u = path[-1]
    fl = s.lathe(name + " flange", [(r * 0.86, -0.02), (r * 1.34, -0.02), (r * 1.34, 0.07), (r * 0.86, 0.07)], mat, 64)
    fl.location = c + Vector((0, 0, z))
    fl.rotation_mode = "QUATERNION"
    fl.rotation_quaternion = t.to_track_quat("Z", "Y")
    return path


def bolts(z, r, n, size, mat, turn=0.0, height=0.05):
    for i in range(n):
        a = turn + math.tau * i / n
        b = s.lathe("bolt", [(0.0, height), (size * 0.8, height), (size, height * 0.8), (size, 0.0)], mat, 6, (math.cos(a) * r, math.sin(a) * r, z))
        b.data.polygons.foreach_set("use_smooth", [False] * len(b.data.polygons))


def wheel(mat, dark):
    """Six long blades and six short ones on a hub that opens like a trumpet, and the nut."""
    pivot = bpy.data.objects.new("wheel", None)
    bpy.context.collection.objects.link(pivot)
    pivot["moves"] = True
    prof = []
    for i in range(25):
        k = i / 24
        prof.append((0.085 + 0.375 * k ** 2.3, 1.02 - 0.55 * k ** 0.72))
    hub = s.lathe("hub", [(0.0, 1.03)] + prof + [(0.46, 0.44)], mat, 128)
    hub.parent = pivot
    nut = s.lathe("nut", [(0.0, 1.13), (0.034, 1.13), (0.046, 1.115), (0.046, 1.03), (0.075, 1.028), (0.075, 1.0)], dark, 6)
    nut.data.polygons.foreach_set("use_smooth", [False] * len(nut.data.polygons))
    nut.parent = pivot
    for b in range(12):
        first = 0.0 if b % 2 == 0 else 0.34
        v, f, nu, nv = [], [], 26, 8
        for i in range(nu + 1):
            k = first + (1 - first) * i / nu
            hr, hz = 0.085 + 0.375 * k ** 2.3, 1.02 - 0.55 * k ** 0.72
            tr, tz = 0.392 + 0.072 * k ** 3, 0.985 - 0.45 * k ** 0.9
            lean = math.tau * b / 12 + 1.05 * (1 - (1 - k) ** 2) * 0.9
            for j in range(nv + 1):
                q = j / nv
                r, z, a = lerp(hr, tr, q), lerp(hz, tz, q), lean - 0.42 * q * (1 - k) ** 1.5
                v.append((r * math.cos(a), r * math.sin(a), z))
        for i in range(nu):
            for j in range(nv):
                a = i * (nv + 1) + j
                f.append((a, a + 1, a + nv + 2, a + nv + 1))
        x = s.mesh("blade", v, f, mat, True)
        x.parent = pivot
        t = x.modifiers.new("thick", "SOLIDIFY")
        t.thickness, t.offset = 0.010, 0
    return pivot


def build():
    w = s.reset()
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.010, 0.008, 0.010, 1)
    alu = s.material("alu", (0.62, 0.63, 0.66), 1.0, 0.40)
    cast(alu, 0.40)
    turned = s.material("turned", (0.34, 0.35, 0.37), 1.0, 0.26)
    bright = s.material("bright", (0.90, 0.91, 0.94), 1.0, 0.13)
    blades = s.material("blades", (0.88, 0.89, 0.92), 0.85, 0.36)
    steel = s.material("steel", (0.42, 0.42, 0.44), 1.0, 0.28)
    iron = s.material("iron", (0.075, 0.066, 0.062), 0.75, 0.58)
    cast(iron, 0.75, 18)
    o["iron"] = glow(iron, -0.72, -0.08)
    rust = s.material("rust", (0.085, 0.070, 0.064), 0.75, 0.52)
    cast(rust, 0.55, 22)
    o["rust"] = glow(rust, -0.95, -0.02)
    shield = s.material("shield", (0.30, 0.29, 0.29), 1.0, 0.33)
    o["shield"] = glow(shield, -0.95, -0.02)

    # the compressor in front
    volute("snail", 0.50, 0.13, 0.32, 0.50, alu, math.radians(-59), 1, 0.9)
    lip = [(0.605 + 0.045 * math.cos(a), 1.09 + 0.045 * math.sin(a)) for a in [math.pi * i / 10 for i in range(11)]]
    s.lathe("mouth", [(0.52, 0.42), (0.56, 0.72), (0.66, 0.86), (0.66, 1.07)] + lip[1:-1] + [(0.555, 1.07), (0.50, 1.02)], alu)
    s.lathe("throat", [(0.56, 1.085), (0.48, 1.03), (0.430, 0.98), (0.418, 0.80), (0.47, 0.56), (0.56, 0.52)], turned)
    s.lathe("back", [(0.0, 0.40), (0.80, 0.40), (0.86, 0.36), (0.86, 0.26), (0.40, 0.24)], alu)
    bolts(0.40, 0.90, 8, 0.045, steel, 0.2, 0.06)
    o["wheel"] = wheel(blades, bright)

    # the bearings between, with their ribs, the oil pipe and the clamp
    s.lathe("bearing", [(0.40, 0.26), (0.33, 0.20), (0.31, 0.10), (0.38, 0.07), (0.38, 0.03), (0.31, 0.0), (0.33, -0.10), (0.46, -0.14)], shield)
    s.lathe("band", [(0.70, -0.13), (0.76, -0.14), (0.78, -0.18), (0.76, -0.22), (0.70, -0.23)], steel)
    s.lathe("plate", [(0.30, -0.13), (0.72, -0.13), (0.72, -0.24)], shield)
    away = Vector((0.55, -0.85, 0.10)).normalized()                  # up and back, as the camera sees it
    for name, prof, mat, n in (("pipe", [(0.055, 0.28), (0.055, 2.4)], steel, 32), ("union", [(0.0, 0.52), (0.09, 0.52), (0.10, 0.50), (0.10, 0.28)], bright, 6)):
        x = s.lathe(name, prof, mat, n, (0, 0, 0.05))
        x.rotation_mode, x.rotation_quaternion = "QUATERNION", away.to_track_quat("Z", "Y")

    # the turbine behind, in the hot gas
    volute("shell", -0.62, 0.17, 0.40, 0.44, iron, math.radians(99), -1, 0.7)
    s.lathe("outlet", [(0.50, -0.70), (0.52, -1.02), (0.70, -1.05), (0.70, -1.16), (0.45, -1.18)], rust)
    s.lathe("face", [(0.0, -0.30), (0.62, -0.28), (0.74, -0.30), (0.74, -0.40), (0.60, -0.46)], rust)
    bolts(-0.28, 0.655, 10, 0.040, steel, 0.1, 0.05)

    s.area("key", (-2.2, -3.6, 3.2), (0, 0, 0.3), 1.6, 130, (0.86, 0.91, 1.0))
    s.area("mouth", (-1.6, -0.6, 3.6), (0, 0, 0.8), 0.7, 90, (0.95, 0.97, 1.0))
    s.area("strip", (-3.4, 2.6, 0.8), (0, 0, 0.2), 0.35, 30, (0.75, 0.85, 1.0), 3.2)
    s.area("rim", (2.6, -2.2, -1.8), (0, 0, 0), 1.0, 80, (1.0, 0.42, 0.22))
    o["hot"] = s.area("hot", (0.2, -0.2, -2.0), (0, 0, 0), 1.0, 0, (1.0, 0.22, 0.04), None, False)
    o["cam"] = s.camera(58, 9)
    o["cam"].data.shift_x = -0.165


def level(t):
    return HEAT[int(t)]


def pose(t):
    o["wheel"].rotation_euler = Euler((0, 0, -math.radians(200) * (t % 1)))
    s.aim(o["cam"], (-5.0, -1.82, 4.45), (0.0, 0.0, 0.02), math.radians(-70))
    o["cam"].data.dof.focus_distance = 6.4


def light(t):
    for k in ("iron", "rust", "shield"):
        o[k].outputs[0].default_value = level(t)
    o["hot"].data.energy = 70 * level(t) ** 2.3


s.film("turbo", build, pose, light, samples=128)
