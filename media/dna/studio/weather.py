"""All Weather: behind a windscreen full of snow. One stroke of the wiper pushes it off and lays a winter road free, headlights on, snow coming towards the glass.
The eye sits at the origin and looks along +y; the glass stands GLASS units in front of it. One unit is a metre outside."""
import math
import os
import random
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Euler, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import studio as s  # noqa: E402
import wiper  # noqa: E402
from natural import grid, noise, rough  # noqa: E402
from studio import clamp, lerp, out, part, smooth  # noqa: E402

FONT = os.environ["DNA_FONTS"] + "/"
GLASS = 1.0
PIVOT = Vector((wiper.PIVOT[0], GLASS, wiper.PIVOT[1]))
R0, R1, FROM, TO, blade = wiper.R0, wiper.R1, wiper.FROM, wiper.TO, wiper.turned
LOOP = 0.3
o = {}


def pine(rnd, v, f, snow, x, y, h, z):
    """A fir under snow: skirts of drooping branches, each with a smaller white one on it."""
    turn, rows, tips = rnd.uniform(0, 6), 11 if y < 30 else 7, 26 if y < 30 else 14
    for i in range(rows):
        k = i / rows
        lo, hi, r = 0.07 + 0.86 * k, 0.07 + 0.86 * k + 0.24 * (1 - 0.45 * k), 0.23 * (1 - k) ** 0.85 + 0.012
        for w, (dz, wide) in enumerate(((0, 1.0), (0.016, 0.80))):
            q, g = (v, f) if w == 0 else snow
            n = len(q)
            for u in range(tips):
                a, dent = math.tau * u / tips + turn + 1.7 * i, (1.0 if u % 2 else 0.55) * rnd.uniform(0.75, 1.15) * (1 if w == 0 else rnd.uniform(0.45, 1.05))
                q.append((x + r * wide * h * dent * math.cos(a), y + r * wide * h * dent * math.sin(a), z + (lerp(hi, lo, min(1, dent * wide)) + dz) * h))
            q.append((x, y, z + (min(hi, 1.0) + dz) * h))
            g += [(n + u, n + (u + 1) % tips, n + tips) for u in range(tips)]


def build():
    w = s.reset()
    n, l = w.node_tree.nodes, w.node_tree.links
    tc, sep, r = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeValToRGB")
    l.new(tc.outputs["Generated"], sep.inputs[0])
    l.new(sep.outputs["Z"], r.inputs[0])
    l.new(r.outputs[0], n["Background"].inputs[0])
    e = r.color_ramp.elements
    e[0].position, e[0].color = 0.0, (0.17, 0.245, 0.33, 1)
    e[1].position, e[1].color = 0.55, (0.012, 0.028, 0.060, 1)
    x = e.new(0.16)
    x.color = (0.060, 0.105, 0.175, 1)

    # the ground: snow walls beside a road with two tracks pressed into it
    xs, ys = np.linspace(-26, 26, 700), np.concatenate([np.linspace(2.0, 26, 520), np.linspace(26.2, 120, 260)])
    X, Y = np.meshgrid(xs, ys)
    bend = 0.0105 * np.clip(Y - 16, 0, 200) ** 1.55 * 0.30
    U = X - bend
    z = -1.18 + 0.10 * rough(X * 0.35, Y * 0.35, 5) + 0.010 * rough(X * 2.2, Y * 2.2, 6, 4)
    wall = np.clip((np.abs(U) - 2.55) / 0.8, 0, 1)
    z = z * 1.0 + 0.55 * wall * wall * (3 - 2 * wall) + 0.16 * wall * rough(X * 0.9, Y * 0.9, 9) + 0.03 * np.clip(np.abs(U) - 4, 0, 30)
    for c in (-0.78, 0.78):
        d = np.abs(U - c)
        z -= 0.085 * np.exp(-(d / 0.20) ** 4) - 0.030 * np.exp(-((d - 0.31) / 0.07) ** 2)
        z += 0.004 * np.exp(-(d / 0.19) ** 4) * np.sin(Y * 44 + 3 * np.sign(U - c)) * (Y < 16)
    snow = s.material("snow", (0.80, 0.85, 0.92), 0.0, 0.62, Subsurface_Weight=0.25, Subsurface_Scale=0.12)
    track = np.maximum(np.exp(-((U - 0.78) / 0.23) ** 6), np.exp(-((U + 0.78) / 0.23) ** 6)) * np.clip(0.80 + 0.5 * rough(X * 1.3, Y * 0.5, 40, 4), 0, 1)
    road = s.material("road", (0.8, 0.85, 0.92), 0.0, 0.55)
    q = grid("ground", xs, ys, z, road)
    a = q.data.color_attributes.new("c", "FLOAT_COLOR", "POINT")
    pale, dark = np.array([0.80, 0.85, 0.92, 1.0]), np.array([0.040, 0.055, 0.075, 1.0])
    a.data.foreach_set("color", (pale + (dark - pale) * track.ravel()[:, None]).astype(np.float32).ravel())
    vc = road.node_tree.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "c"
    road.node_tree.links.new(vc.outputs[0], road.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    o["at"] = lambda x, y: z[int(np.argmin(np.abs(ys - y))), int(np.argmin(np.abs(xs - x)))]
    curve = lambda y: 0.0105 * max(0, y - 16) ** 1.55 * 0.30

    rnd, v, f, sv = random.Random(8), [], [], ([], [])
    for i in range(420):
        y = 8 + 86 * rnd.random() ** 1.4
        side = rnd.choice((-1, 1))
        x = curve(y) + side * (4.9 + rnd.uniform(0, 1.0) + 17 * rnd.random() ** 1.6)
        pine(rnd, v, f, sv, x, y, rnd.uniform(3.4, 7.2), o["at"](x, y) - 0.1)
    fir = s.material("fir", (0.012, 0.030, 0.026), 0.0, 0.8)
    s.mesh("firs", v, f, fir)
    s.mesh("load", sv[0], sv[1], snow)
    red, white = s.material("red", (0.75, 0.02, 0.03), 0, 0.35, (1, 0.02, 0.03), 0.16), s.material("post", (0.8, 0.8, 0.8), 0, 0.4)
    for i in range(9):
        for side in (-1, 1):
            y = 6.5 + 7.5 * i
            x = curve(y) + side * 2.95
            for j in range(5):
                q = s.lathe("pole", [(0.026, 0), (0.026, 0.30)], red if j % 2 == 0 else white, 10, (x, y, o["at"](x, y) + 0.30 * j - 0.1))
                q.rotation_euler = (0.03 * side, 0.02 * side, 0)
    # far hills
    xs, ys = np.linspace(-150, 170, 300), np.linspace(120, 200, 60)
    X, Y = np.meshgrid(xs, ys)
    grid("hills", xs, ys, -3 + (Y - 120) * 0.10 + 13 * (rough(X * 0.018, Y * 0.018, 21) + 0.35) + 0.0009 * (X - 12) ** 2, snow)

    for m in (road, snow, fir, red, white):
        s.airy(m, (0.115, 0.170, 0.245), 9, 75)

    # the headlights, two beams on the road and a little on the walls
    for x in (-0.62, 0.62):
        for size, energy, tilt in ((62, 1100, 3.4), (26, 2600, 1.6)):
            d = bpy.data.lights.new("beam", "SPOT")
            d.energy, d.color, d.spot_size, d.spot_blend, d.shadow_soft_size = energy, (1.0, 0.93, 0.82), math.radians(size), 0.9, 0.05
            b = bpy.data.objects.new("beam", d)
            b.location, b.rotation_euler = (x, 2.7, -0.62), Euler((math.radians(90 - tilt), 0, math.radians(-1.2 * (1 if x > 0 else -1))))
            bpy.context.collection.objects.link(b)

    # falling snow: every flake flies towards the glass; those near it are streaks
    flake = s.glowing("flake", (0.80, 0.90, 1.0), 2.2)
    near = s.glowing("near", (0.97, 0.96, 0.95), 5.0)
    rnd, o["flakes"] = random.Random(31), []
    for layer in range(5):
        go = Vector((rnd.uniform(-0.6, 0.3), rnd.uniform(-17, -12), rnd.uniform(-2.2, -1.2)))
        o["flakes"].append((s.mesh("flakes", [], [], near if layer % 2 == 0 else flake), go,
                            [(rnd.uniform(0, -go.y * LOOP), rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(0.0045, 0.0105)) for _ in range(54)]))

    # the bonnet with its two creases, wet and dark
    v, f, m, k = [], [], 60, 14
    for j in range(k + 1):
        y = lerp(1.30, 2.35, j / k)
        for i in range(m + 1):
            x = lerp(-1.25, 1.25, i / m)
            crease = sum(0.020 * math.exp(-abs(x - c * (0.56 - 0.20 * j / k)) / 0.05) for c in (-1, 1))
            v.append((x, y - 0.22 * (x / 1.25) ** 2 * (j / k), -0.560 + 0.012 * j / k - 0.075 * (x / 1.25) ** 2 - 0.10 * max(0, j / k - 0.72) ** 1.4 + crease))
    f = [(j * (m + 1) + i, j * (m + 1) + i + 1, (j + 1) * (m + 1) + i + 1, (j + 1) * (m + 1) + i) for j in range(k) for i in range(m)]
    s.mesh("bonnet", v, f, s.material("paint", (0.20, 0.006, 0.012), 0.45, 0.36, Coat_Weight=0.5, Coat_Roughness=0.12), True)
    s.area("sheen", (0, 6, 3.4), (0, 1.8, -0.5), 5.0, 34, (0.60, 0.78, 1.0), 1.4, False)

    # snow on the glass. What the blade has passed is gone; a rim of it stays along both arcs
    rnd, rng = random.Random(3), np.random.default_rng(3)
    clump = s.material("clump", (0.86, 0.90, 0.96), 0.0, 0.6)
    ice = bpy.data.materials.new("ice")
    ice.use_nodes = True
    n, l = ice.node_tree.nodes, ice.node_tree.links
    n.clear()
    tr, df, gl, mx, m2, ns, cr, end, geo = (n.new("ShaderNode" + q) for q in ("BsdfTransparent", "BsdfTranslucent", "BsdfDiffuse", "MixShader", "MixShader", "TexNoise", "ValToRGB", "OutputMaterial", "NewGeometry"))
    df.inputs[0].default_value, gl.inputs[0].default_value = (0.80, 0.88, 0.98, 1), (0.78, 0.86, 0.95, 1)
    l.new(geo.outputs["Position"], ns.inputs["Vector"])
    ns.inputs["Scale"].default_value, ns.inputs["Detail"].default_value = 5.5, 9
    l.new(ns.outputs["Fac"], cr.inputs[0])
    cr.color_ramp.elements[0].position, cr.color_ramp.elements[0].color = 0.30, (0.95, 0.95, 0.95, 1)
    cr.color_ramp.elements[1].position, cr.color_ramp.elements[1].color = 0.62, (1, 1, 1, 1)
    m2.inputs[0].default_value = 0.45
    l.new(df.outputs[0], m2.inputs[1])
    l.new(gl.outputs[0], m2.inputs[2])
    l.new(cr.outputs[0], mx.inputs[0])
    l.new(tr.outputs[0], mx.inputs[1])
    l.new(m2.outputs[0], mx.inputs[2])
    l.new(mx.outputs[0], end.inputs[0])
    for m, much in ((ice, 0.62), (clump, 0.40)):
        n, l = m.node_tree.nodes, m.node_tree.links
        end = next(q for q in n if q.type == "OUTPUT_MATERIAL")
        geo, off, ln, fall, glow, both = (n.new("ShaderNode" + q) for q in ("NewGeometry", "VectorMath", "VectorMath", "MapRange", "Emission", "AddShader"))
        off.operation, ln.operation, fall.interpolation_type = "MULTIPLY_ADD", "LENGTH", "SMOOTHERSTEP"
        off.inputs[1].default_value, off.inputs[2].default_value = (1, 0, 1.5), (0, 0, 0.17)
        fall.inputs[1].default_value, fall.inputs[2].default_value, fall.inputs[3].default_value, fall.inputs[4].default_value = 0.0, 0.58, much, 0.0
        glow.inputs[0].default_value = (1.0, 0.86, 0.68, 1)
        l.new(geo.outputs["Position"], off.inputs[0])
        l.new(off.outputs[0], ln.inputs[0])
        l.new(ln.outputs["Value"], fall.inputs[0])
        l.new(fall.outputs[0], glow.inputs[1])
        l.new(end.inputs[0].links[0].from_socket, both.inputs[0])
        l.new(glow.outputs[0], both.inputs[1])
        l.new(both.outputs[0], end.inputs[0])
    o["film"], o["snow"], o["rim"] = s.mesh("film", [], [], ice), s.mesh("onglass", [], [], clump), s.mesh("rim", [], [], clump)
    c = []
    while len(c) < 9000:                      # x, z on the glass, size, height
        x, zz = rnd.uniform(-0.70, 0.70), rnd.uniform(-0.44, 0.44)
        thick = 0.5 + noise(np.array([x * 5.0]), np.array([zz * 5.0]), 13)[0] * 1.1
        if rnd.random() < clamp(thick, 0.12, 1):
            c.append((x, zz, (0.0024 + 0.0105 * rnd.random() ** 2.6) * (0.6 + thick), rnd.uniform(0.6, 1.25)))
    o["clumps"] = np.array(c)
    a = np.radians(rng.uniform(TO - 8, FROM + 30, 1500))
    outer = rng.random(1500) < 0.72
    rr = np.where(outer, R1 + rng.gamma(1.3, 0.008, 1500) - 0.004, R0 - rng.gamma(1.3, 0.007, 1500) + 0.003)
    o["rims"] = (a, rr, 0.0022 + 0.0085 * rng.random(1500) ** 2)
    b = 1500
    o["heap"] = (rng.uniform(R0 - 0.01, R1 + 0.005, b), rng.gamma(1.4, 0.012, b), 0.003 + 0.0105 * rng.random(b) ** 2, rng.uniform(-0.010, 0.030, b))
    o["heaped"] = s.mesh("heaped", [], [], clump)
    o["heaped"]["moves"] = True

    # the wiper: rubber, spine and arm
    pivot = o["pivot"] = bpy.data.objects.new("pivot", None)
    bpy.context.collection.objects.link(pivot)
    pivot.location, pivot["moves"] = PIVOT, True
    o["heaped"].parent = None
    dark, steel = s.material("rubber", (0.008, 0.008, 0.009), 0.0, 0.45), s.material("steel", (0.045, 0.047, 0.052), 0.6, 0.30, Coat_Weight=0.6)

    def bar(name, x0, x1, half0, half1, y0, y1, off, mat):
        q = s.mesh(name, [(x0, y0, off - half0), (x1, y0, off - half1), (x1, y0, off + half1), (x0, y0, off + half0), (x0, y1, off - half0 * 0.5), (x1, y1, off - half1 * 0.5), (x1, y1, off + half1 * 0.5), (x0, y1, off + half0 * 0.5)],
                   [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], mat)
        q.parent = pivot
    bar("lip", R0 - 0.01, R1, 0.0032, 0.0032, 0.004, -0.010, 0.0, dark)
    bar("spine", R0 - 0.012, R1 + 0.004, 0.0085, 0.0060, -0.010, -0.024, 0.0, steel)
    bar("arm", 0.0, 0.86, 0.022, 0.011, -0.024, -0.050, 0.010, steel)

    o["cam"] = s.camera(33.5, 5.6)
    o["cam"].data.clip_start = 0.01
    white = s.glowing("white", (0.97, 0.99, 1.0), 4.2)
    n, l = white.node_tree.nodes, white.node_tree.links
    geo, sep, dx, dz, tan, over, mul = (n.new("ShaderNode" + q) for q in ("NewGeometry", "SeparateXYZ", "Math", "Math", "Math", "Math", "Math"))
    dx.operation = dz.operation = "SUBTRACT"
    tan.operation, over.operation, mul.operation = "ARCTAN2", "GREATER_THAN", "MULTIPLY"
    dx.inputs[1].default_value, dz.inputs[1].default_value, mul.inputs[1].default_value = PIVOT.x, PIVOT.z, 4.2
    l.new(geo.outputs["Position"], sep.inputs[0])
    l.new(sep.outputs["X"], dx.inputs[0])
    l.new(sep.outputs["Z"], dz.inputs[0])
    l.new(dz.outputs[0], tan.inputs[0])
    l.new(dx.outputs[0], tan.inputs[1])
    l.new(tan.outputs[0], over.inputs[0])
    l.new(over.outputs[0], mul.inputs[0])
    l.new(mul.outputs[0], next(q for q in n if q.type == "EMISSION").inputs[1])
    o["passed"] = over.inputs[1]
    o["name"] = s.text("ALL WEATHER", 0.092, bpy.data.fonts.load(FONT + "exo2_Exo2-Bold.ttf"), white, 0, 1.10)
    o["name"].rotation_euler = Euler((math.radians(90), 0, 0))
    o["name"].location = (0, GLASS + 0.006, -0.276)
    # light that grazes the glass from above on the left shows the relief of the snow; a warm rest comes from the instruments below
    s.area("graze", (-0.95, 0.80, 0.75), (0.1, 1, -0.1), 0.35, 9.5, (0.66, 0.82, 1.0), 0.35, False)
    s.area("inside", (0.25, 0.35, -0.75), (0.1, 1, -0.2), 0.5, 0.35, (1.0, 0.45, 0.32), 0.2, False)
    # drops that the blade leaves
    o["wet"] = s.mesh("wet", [], [], s.material("water", (1, 1, 1), 0.0, 0.0, Transmission_Weight=1.0, IOR=1.33))
    o["drops"] = np.c_[rng.uniform(-0.6, 0.6, 150), rng.uniform(-0.2, 0.33, 150), 0.0016 + 0.0042 * rng.random(150) ** 3, np.full(150, 0.6)]


def balls(d, x, z, r, h, y):
    """Lumps of snow lying on the glass, as one mesh: flat below, uneven."""
    ring, n = 9, len(x)
    a = np.linspace(0, math.tau, ring, endpoint=False)
    wob = 0.75 + 0.5 * np.abs(np.sin(x[:, None] * 917 + a[None, :] * 2.3 + z[:, None] * 531))
    v = np.concatenate([np.stack([x[:, None] + k * r[:, None] * wob * np.cos(a), y - q * (r * h)[:, None] * np.ones(ring), z[:, None] + k * r[:, None] * wob * np.sin(a)], -1)
                        for k, q in ((1.0, 0.0), (0.74, 0.72))] + [np.stack([x, y - r * h, z], -1)[:, None]], 1)
    m = 2 * ring + 1
    f = [(i * m + u, i * m + (u + 1) % ring, i * m + ring + (u + 1) % ring, i * m + ring + u) for i in range(n) for u in range(ring)]
    f += [(i * m + ring + u, i * m + ring + (u + 1) % ring, i * m + 2 * ring) for i in range(n) for u in range(ring)]
    d.clear_geometry()
    d.from_pydata(v.reshape(-1, 3), [], f)
    d.polygons.foreach_set("use_smooth", np.ones(len(d.polygons), bool))
    d.update()


def pose(t):
    s.aim(o["cam"], (0.0, 0.0, 0.0), (0.0, 10.0, -0.30))
    o["cam"].data.dof.focus_distance = lerp(1.05, 9.0, smooth(part(t, 0.10, 0.30)))
    o["cam"].data.dof.aperture_fstop = 30
    o["pivot"].rotation_euler = Euler((0, -blade(t), 0))


def snowfall(t):
    """Every flake is a streak along its way, as long as it flies in 0.03 s, and only where the headlights reach."""
    for q, go, base in o["flakes"]:
        v, f, u = [], [], go.normalized()
        side, up, half = u.cross(Vector((0, 0, 1))).normalized(), Vector((0, 0, 1)), go.length * 0.015
        for y0, wide, high, r0 in base:
            for k in range(11):
                w = k * LOOP - t % LOOP
                p = Vector((wide * 9, 1.7 + y0, high * 4.5 + 0.7)) - go * w
                if p.y < 1.9 or abs(p.x / p.y) > 0.33 or not -0.150 < p.z / p.y < 0.225:
                    continue
                n, a = len(v), r0 * (1 + 0.035 * p.y)
                v += [p + u * half, p - u * half, p + side * a, p - side * a, p + up * a, p - up * a]
                f += [(n + i, n + j, n + m) for i, j, m in ((0, 2, 4), (2, 1, 4), (1, 3, 4), (3, 0, 4), (2, 0, 5), (1, 2, 5), (3, 1, 5), (0, 3, 5))]
        q.data.clear_geometry()
        q.data.from_pydata(v, [], f)
        q.data.update()


def light(t):
    snowfall(t)
    a = blade(t)
    o["passed"].default_value = a
    gone = lambda x, z: (np.hypot(x - PIVOT.x, z - PIVOT.z) < R1) & (np.hypot(x - PIVOT.x, z - PIVOT.z) > R0) & (np.arctan2(z - PIVOT.z, x - PIVOT.x) > a)
    c = o["clumps"]
    c = c[~gone(c[:, 0], c[:, 1])]
    balls(o["snow"].data, c[:, 0], c[:, 1], c[:, 2], c[:, 3], GLASS - 0.002)
    ang, rr, size = o["rims"]
    k = ang > a
    balls(o["rim"].data, PIVOT.x + rr[k] * np.cos(ang[k]), PIVOT.z + rr[k] * np.sin(ang[k]), size[k], np.full(k.sum(), 0.8), GLASS - 0.002)
    w = o["drops"]
    w = w[gone(w[:, 0], w[:, 1])]
    balls(o["wet"].data, w[:, 0], w[:, 1], w[:, 2], w[:, 3], GLASS - 0.002)
    # the film of ice between the lumps: everything but the wiped sector, cut into small tiles
    n, m = 260, 160
    X, Z = np.meshgrid(np.linspace(-0.72, 0.72, n), np.linspace(-0.45, 0.45, m))
    g = gone(X, Z)
    keep = ~(g[:-1, :-1] & g[1:, 1:] & g[1:, :-1] & g[:-1, 1:])
    i = (np.arange(m - 1)[:, None] * n + np.arange(n - 1)[None, :])[keep]
    d = o["film"].data
    d.clear_geometry()
    d.from_pydata(np.c_[X.ravel(), np.full(X.size, GLASS), Z.ravel()], [], np.c_[i, i + 1, i + n + 1, i + n].tolist())
    d.update()
    # what the blade pushes in front of it grows on the way
    along, ahead, size, lift = o["heap"]
    much = int(len(along) * clamp(0.25 + 1.1 * part(t, 0.14, 0.85))) if t < 1.05 else int(len(along) * 0.35)
    along, ahead, size, lift = along[:much], np.minimum(0.034, ahead[:much]) * (0.6 + 0.9 * part(t, 0.14, 0.85)), size[:much], lift[:much]
    q = a - np.arctan2(ahead + 0.004, along)
    balls(o["heaped"].data, PIVOT.x + np.hypot(along, ahead) * np.cos(q), PIVOT.z + np.hypot(along, ahead) * np.sin(q), size, np.full(much, 1.0), GLASS - 0.002)


if __name__ == "__main__":
    s.film("weather", build, pose, light, samples=96)
