"""Natural: a pass at blue hour. A car climbs the hairpins and leaves its light on the road; day breaks behind the pass and touches the peaks. y leads away from the eye, z is up."""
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
from studio import clamp, lerp, out, part, smooth  # noqa: E402

FONT = os.environ["DNA_FONTS"] + "/"
ROAD = [(6.8, 2.2), (4.9, 2.72), (2.7, 3.12), (0.4, 3.5), (-1.9, 4.05), (-2.95, 4.95), (-1.9, 5.85), (0.2, 6.25), (1.9, 6.85),
        (2.25, 7.6), (1.0, 8.15), (-0.5, 8.65), (-0.95, 9.35), (0.0, 9.95), (0.85, 10.6), (0.95, 11.4), (0.9, 12.6)]
HALF = 0.17
PASS = (0.93, 11.7)
o = {}


def climb(y):
    return 4.1 * np.clip((np.asarray(y, float) + 1.2) / 12.6, 0, 1.1) ** 1.25


def spline(p, n):
    p = np.array(p, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    r = []
    for i in range(1, len(p) - 2):
        u = np.linspace(0, 1, n, endpoint=False)[:, None]
        a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
        r.append(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u ** 2 + (3 * b - a - 3 * c + d) * u ** 3))
    r = np.vstack(r)
    d = np.r_[0, np.cumsum(np.hypot(*np.diff(r, axis=0).T))]
    q = np.linspace(0, d[-1], 900)
    return np.c_[np.interp(q, d, r[:, 0]), np.interp(q, d, r[:, 1])]


def noise(x, y, seed):
    """Smooth noise around 0, about -0.7 to 0.7."""
    g = np.random.default_rng(seed).uniform(0, math.tau, (256, 256))
    i, j = np.floor(x).astype(int), np.floor(y).astype(int)
    u, v = x - i, y - j
    f = lambda a, b: np.cos(g[(i + a) & 255, (j + b) & 255]) * (u - a) + np.sin(g[(i + a) & 255, (j + b) & 255]) * (v - b)
    fu, fv = u ** 3 * (u * (u * 6 - 15) + 10), v ** 3 * (v * (v * 6 - 15) + 10)
    return (f(0, 0) * (1 - fu) + f(1, 0) * fu) * (1 - fv) + (f(0, 1) * (1 - fu) + f(1, 1) * fu) * fv


def rough(x, y, seed, octaves=6):
    return sum(noise(x * 2 ** k + 17 * k, y * 2 ** k + 9 * k, seed + k) / 2 ** k for k in range(octaves))


def ridged(x, y, seed, octaves=7):
    r, w = 0, 1.0
    for k in range(octaves):
        n = (1 - np.abs(noise(x * 2 ** k + 31 * k, y * 2 ** k + 13 * k, seed + k)) * 2.0) ** 2 * w
        r, w = r + n / 2 ** k, np.clip(n * 1.6, 0, 1)
    return r


def grid(name, xs, ys, z, mat):
    n, m = len(xs), len(ys)
    X, Y = np.meshgrid(xs, ys)
    v = np.c_[X.ravel(), Y.ravel(), z.ravel()]
    i = (np.arange(m - 1)[:, None] * n + np.arange(n - 1)[None, :]).ravel()
    d = bpy.data.meshes.new(name)
    d.vertices.add(len(v))
    d.vertices.foreach_set("co", v.ravel())
    q = np.c_[i, i + 1, i + n + 1, i + n]
    d.loops.add(q.size)
    d.loops.foreach_set("vertex_index", q.ravel())
    d.polygons.add(len(q))
    d.polygons.foreach_set("loop_start", np.arange(0, q.size, 4))
    d.polygons.foreach_set("use_smooth", np.ones(len(q), bool))
    d.update(calc_edges=True)
    d.materials.append(mat)
    x = bpy.data.objects.new(name, d)
    bpy.context.collection.objects.link(x)
    return x


def ground(name, low, high, snow_from, haze):
    """Dark meadows, rock where it is steep, snow high up where it is not; the further away, the more it takes the colour of the air."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b, end = n["Principled BSDF"], n["Material Output"]
    b.inputs["Roughness"].default_value = 0.9
    geo, sep, nse, cam = n.new("ShaderNodeNewGeometry"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeTexNoise"), n.new("ShaderNodeCameraData")
    nz = n.new("ShaderNodeSeparateXYZ")
    l.new(geo.outputs["Position"], sep.inputs[0])
    l.new(geo.outputs["Normal"], nz.inputs[0])
    l.new(geo.outputs["Position"], nse.inputs["Vector"])
    nse.inputs["Scale"].default_value, nse.inputs["Detail"].default_value = 2.6, 8

    def ramp(src, a, c0, z, c1):
        r = n.new("ShaderNodeValToRGB")
        r.color_ramp.elements[0].position, r.color_ramp.elements[0].color = a, (*c0, 1)
        r.color_ramp.elements[1].position, r.color_ramp.elements[1].color = z, (*c1, 1)
        l.new(src, r.inputs[0])
        return r.outputs[0]

    def math_(op, a, c):
        x = n.new("ShaderNodeMath")
        x.operation = op
        for i, v in enumerate((a, c)):
            if isinstance(v, (int, float)):
                x.inputs[i].default_value = v
            else:
                l.new(v, x.inputs[i])
        return x.outputs[0]

    def mix(f, a, c):
        x = n.new("ShaderNodeMix")
        x.data_type = "RGBA"
        l.new(f, x.inputs["Factor"])
        l.new(a, x.inputs[6])
        l.new(c, x.inputs[7])
        return x.outputs[2]

    grass = ramp(nse.outputs["Fac"], 0.35, low, 0.65, high)
    rock = ramp(nse.outputs["Fac"], 0.3, (0.045, 0.045, 0.05), 0.7, (0.15, 0.145, 0.145))
    steep = ramp(nz.outputs["Z"], 0.62, (1, 1, 1), 0.80, (0, 0, 0))
    colour = mix(steep, grass, rock)
    white = n.new("ShaderNodeRGB")
    white.outputs[0].default_value = (0.72, 0.75, 0.80, 1)
    height = math_("ADD", sep.outputs["Z"], math_("MULTIPLY", math_("SUBTRACT", nse.outputs["Fac"], 0.5), 2.6))
    lies = math_("MULTIPLY", math_("SMOOTHSTEP" if False else "GREATER_THAN", height, snow_from), ramp(nz.outputs["Z"], 0.45, (0, 0, 0), 0.66, (1, 1, 1)))
    colour = mix(lies, colour, white.outputs[0])
    l.new(colour, b.inputs["Base Color"])
    air, blend = n.new("ShaderNodeEmission"), n.new("ShaderNodeMixShader")
    far = math_("SUBTRACT", 1.0, math_("EXPONENT", math_("DIVIDE", math_("SUBTRACT", cam.outputs["View Distance"], 8.5), -haze), 0))
    l.new(math_("MINIMUM", math_("MAXIMUM", far, 0.0), 0.93), blend.inputs[0])
    l.new(b.outputs[0], blend.inputs[1])
    l.new(air.outputs[0], blend.inputs[2])
    l.new(blend.outputs[0], end.inputs[0])
    o.setdefault("air", []).append(air)
    return m


def sky(w):
    """Night above, the day coming up behind the pass."""
    n, l = w.node_tree.nodes, w.node_tree.links
    tc, sep, r = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeValToRGB")
    l.new(tc.outputs["Generated"], sep.inputs[0])
    l.new(sep.outputs["Z"], r.inputs[0])
    e = r.color_ramp.elements
    e[0].position, e[0].color = 0.0, (0.42, 0.20, 0.13, 1)
    e[1].position, e[1].color = 0.34, (0.003, 0.010, 0.045, 1)
    for p, c in ((0.045, (0.24, 0.16, 0.20, 1)), (0.095, (0.075, 0.11, 0.25, 1)), (0.18, (0.018, 0.048, 0.16, 1))):
        x = e.new(p)
        x.color = c
    dot, sun = n.new("ShaderNodeVectorMath"), n.new("ShaderNodeValToRGB")
    dot.operation = "DOT_PRODUCT"
    dot.inputs[1].default_value = Vector((0.06, 1, -0.02)).normalized()
    l.new(tc.outputs["Generated"], dot.inputs[0])
    l.new(dot.outputs["Value"], sun.inputs[0])
    g = sun.color_ramp.elements
    g[0].position, g[0].color = 0.955, (0, 0, 0, 1)
    g[1].position, g[1].color = 1.0, (1.9, 0.95, 0.42, 1)
    for p, c in ((0.982, (0.10, 0.045, 0.035, 1)), (0.995, (0.55, 0.23, 0.10, 1))):
        x = g.new(p)
        x.color = c
    add, mul = n.new("ShaderNodeVectorMath"), n.new("ShaderNodeVectorMath")
    mul.operation = "SCALE"
    l.new(sun.outputs[0], mul.inputs[0])
    l.new(r.outputs[0], add.inputs[0])
    l.new(mul.outputs[0], add.inputs[1])
    stars, cut, lift = n.new("ShaderNodeTexVoronoi"), n.new("ShaderNodeValToRGB"), n.new("ShaderNodeMath")
    stars.inputs["Scale"].default_value = 90
    l.new(tc.outputs["Generated"], stars.inputs["Vector"])
    l.new(stars.outputs["Distance"], cut.inputs[0])
    cut.color_ramp.elements[0].position, cut.color_ramp.elements[0].color = 0.02, (1, 1, 1, 1)
    cut.color_ramp.elements[1].position, cut.color_ramp.elements[1].color = 0.075, (0, 0, 0, 1)
    lift.operation = "MULTIPLY"
    high = n.new("ShaderNodeMapRange")
    l.new(sep.outputs["Z"], high.inputs[0])
    high.inputs[1].default_value, high.inputs[2].default_value = 0.10, 0.24
    l.new(cut.outputs[0], lift.inputs[0])
    l.new(high.outputs[0], lift.inputs[1])
    last = n.new("ShaderNodeVectorMath")
    l.new(add.outputs[0], last.inputs[0])
    l.new(lift.outputs[0], last.inputs[1])
    l.new(last.outputs[0], n["Background"].inputs[0])
    o["dawn"], o["sky"] = mul, n["Background"]


def build():
    w = s.reset()
    sky(w)
    road = o["road"] = spline(ROAD, 60)
    zr = o["zr"] = climb(road[:, 1])
    near = ground("near", (0.010, 0.020, 0.012), (0.030, 0.045, 0.022), 4.7, 30.0)
    far = ground("far", (0.03, 0.04, 0.035), (0.06, 0.07, 0.05), 4.3, 30.0)

    xs, ys = np.linspace(-9, 9, 620), np.linspace(-2.6, 13.5, 560)
    X, Y = np.meshgrid(xs, ys)
    d, zz = np.full(X.shape, 9.0), np.zeros(X.shape)
    for i in range(0, len(road), 3):
        e = np.hypot(X - road[i, 0], Y - road[i, 1])
        c = e < d
        d[c], zz[c] = e[c], zr[i]
    side = np.abs(X - 0.5) / 4.6
    z = climb(Y) + rough(X * 0.75, Y * 0.75, 3) * 0.75 + 0.9 * np.clip(side - 0.45, 0, 3) ** 1.7 - 0.18
    k = np.clip((d - HALF * 1.15) / 0.85, 0, 1)
    k = k * k * (3 - 2 * k)
    z = zz * (1 - k) + z * k - 0.012
    grid("slope", xs, ys, z, near)
    o["height"] = lambda x, y: z[int(clamp(round((y - ys[0]) / (ys[1] - ys[0])), 0, len(ys) - 1)), int(clamp(round((x - xs[0]) / (xs[1] - xs[0])), 0, len(xs) - 1))]
    dist = lambda x, y: d[int(clamp(round((y - ys[0]) / (ys[1] - ys[0])), 0, len(ys) - 1)), int(clamp(round((x - xs[0]) / (xs[1] - xs[0])), 0, len(xs) - 1))]

    # the peaks, with the gap of the pass between them
    xs2, ys2 = np.linspace(-26, 26, 800), np.linspace(12.6, 34, 420)
    X, Y = np.meshgrid(xs2, ys2)
    away = np.abs(X - 1.4 - 0.05 * (Y - 12))
    lift = np.clip((away - 0.6) / 6.5, 0, 1) ** 0.85 * np.clip((Y - 12.6) / 5.0, 0, 1) ** 0.8
    grid("peaks", xs2, ys2, 3.6 - 0.10 * (Y - 12.6) + lift * (0.8 + 4.6 * ridged(X * 0.125, Y * 0.125, 44)), far)

    # asphalt and its two white lines
    t = np.gradient(road, axis=0)
    t /= np.hypot(*t.T)[:, None]
    nrm = np.c_[-t[:, 1], t[:, 0]]
    o["nrm"], o["tan"] = nrm, t

    def ribbon(name, a, b, up, mat, dash=0):
        v, f = [], []
        for i in range(len(road)):
            v += [(*(road[i] + nrm[i] * a), zr[i] + up), (*(road[i] + nrm[i] * b), zr[i] + up)]
        f = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(road) - 1) if not dash or i % (2 * dash) < dash]
        s.mesh(name, v, f, mat, True)
    ribbon("asphalt", HALF, -HALF, 0.012, s.material("asphalt", (0.030, 0.033, 0.040), 0.0, 0.42))
    line = s.material("line", (0.75, 0.78, 0.82), 0.0, 0.5, (0.45, 0.62, 1.0), 0.035)
    ribbon("left", HALF * 0.93, HALF * 0.85, 0.016, line)
    ribbon("right", -HALF * 0.85, -HALF * 0.93, 0.016, line)
    ribbon("middle", 0.006, -0.006, 0.016, line, 4)

    # firs
    rnd, v, f, c = random.Random(4), [], [], 0
    while c < 5200:
        x, y = rnd.uniform(-8.6, 8.6), rnd.uniform(-0.6, 11.2)
        e = dist(x, y)
        if e < 0.27 or noise(np.array([x * 0.8]), np.array([y * 0.8]), 77)[0] + 0.10 * abs(x) / 3 < rnd.uniform(-0.12, 0.36):
            continue
        h, q = rnd.uniform(0.13, 0.32) * (1.15 if e > 0.6 else 0.8), o["height"](x, y) - 0.01
        for lo, hi, r in ((0.10, 0.62, 0.20), (0.36, 0.84, 0.145), (0.60, 1.0, 0.095)):
            i = len(v)
            v += [(x + r * h * math.cos(a), y + r * h * math.sin(a), q + lo * h) for a in [math.tau * u / 7 + c for u in range(7)]] + [(x, y, q + hi * h)]
            f += [(i + u, i + (u + 1) % 7, i + 7) for u in range(7)]
        c += 1
    s.mesh("firs", v, f, s.material("fir", (0.010, 0.022, 0.015), 0.0, 0.85))

    # the light on the road
    m = o["trail"] = bpy.data.materials.new("trail")
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    n.clear()
    at, e, end = n.new("ShaderNodeVertexColor"), n.new("ShaderNodeEmission"), n.new("ShaderNodeOutputMaterial")
    at.layer_name = "c"
    e.inputs[1].default_value = 20
    l.new(at.outputs[0], e.inputs[0])
    l.new(e.outputs[0], end.inputs[0])
    o["ribbon"] = s.mesh("ribbon", [], [], m)

    car = o["car"] = bpy.data.objects.new("car", None)
    bpy.context.collection.objects.link(car)
    car["moves"], car.rotation_mode = True, "QUATERNION"
    lamp = s.glowing("lamp", (1.0, 0.03, 0.025), 420)
    for x in (-0.055, 0.055):
        q = s.mesh("tail", [(x - 0.024, -0.02, 0.05), (x + 0.024, -0.02, 0.05), (x + 0.024, -0.02, 0.066), (x - 0.024, -0.02, 0.066)], [(0, 1, 2, 3)], lamp)
        q.parent = car
        sp = bpy.data.lights.new("beam", "SPOT")
        sp.energy, sp.color, sp.spot_size, sp.spot_blend, sp.shadow_soft_size = 330, (1.0, 0.90, 0.74), math.radians(46), 0.75, 0.01
        b = bpy.data.objects.new("beam", sp)
        bpy.context.collection.objects.link(b)
        b.parent, b.location, b.rotation_euler = car, (x, 0.20, 0.10), Euler((math.radians(86), 0, 0))
        o.setdefault("beams", []).append(sp)

    d = bpy.data.lights.new("sun", "SUN")
    d.angle, d.color = math.radians(1.2), (1.0, 0.46, 0.22)
    o["sun"] = bpy.data.objects.new("sun", d)
    bpy.context.collection.objects.link(o["sun"])
    # first light reaches the peaks; the slope gets only a little of it
    high, slope = bpy.data.collections.new("high"), bpy.data.collections.new("slope")
    high.objects.link(bpy.data.objects["peaks"])
    for q in bpy.data.objects:
        if q.type == "MESH" and q.name != "peaks":
            slope.objects.link(q)
    o["low"] = bpy.data.objects.new("low", d.copy())
    bpy.context.collection.objects.link(o["low"])
    o["low"].rotation_euler = Euler((math.radians(80), 0, math.radians(-62)))
    o["sun"].light_linking.receiver_collection, o["low"].light_linking.receiver_collection = high, slope
    d = bpy.data.lights.new("moon", "SUN")
    d.angle, d.color, d.energy = math.radians(8), (0.42, 0.60, 1.0), 0.62
    x = bpy.data.objects.new("moon", d)
    x.rotation_euler = Euler((math.radians(48), 0, math.radians(-75)))
    bpy.context.collection.objects.link(x)
    disc = s.lathe("disc", [(0.0, 0.0), (0.40, 0.0)], s.glowing("disc", (1.0, 0.74, 0.42), 130), 48)
    disc.rotation_euler = (math.radians(90), 0, 0)
    disc["moves"] = True
    o["disc"] = disc

    o["cam"] = s.camera(31)
    white = o["white"] = s.glowing("white", (1.0, 0.99, 0.97), 6.0)
    o["name"] = s.text("NATURAL", 0.092, bpy.data.fonts.load(FONT + "exo2_Exo2-Medium.ttf"), white, 0, 1.35)
    o["name"].parent = o["cam"]
    o["name"].location = (0, -0.290, -1.0)


def went(t):
    """How far along the road the car is."""
    return clamp(0.05 + 0.95 * smooth(part(t, -0.16, 1.20)) ** 1.05)


def pose(t):
    k = out(part(t, -0.1, 1.2), 2)
    s.aim(o["cam"], (lerp(-0.45, 0.10, k), lerp(-3.9, -3.55, k), lerp(3.55, 4.15, k)), (lerp(0.05, 0.25, k), 8.0, lerp(2.10, 2.30, k)))
    i = went(t) * (len(o["road"]) - 1)
    j, u = int(min(i, len(o["road"]) - 2)), i - int(min(i, len(o["road"]) - 2))
    p = o["road"][j] * (1 - u) + o["road"][j + 1] * u
    z = o["zr"][j] * (1 - u) + o["zr"][j + 1] * u
    d = Vector((*o["tan"][j], (o["zr"][j + 1] - o["zr"][j]) / max(1e-6, np.hypot(*(o["road"][j + 1] - o["road"][j])))))
    o["car"].location = (*p, z + 0.012)
    o["car"].rotation_quaternion = d.to_track_quat("Y", "Z")
    o["disc"].location = (1.93, 33.0, lerp(4.40, 5.42, smooth(part(t, 1.1, 2.2))))


def light(t):
    n, g = len(o["road"]), went(t)
    end, dawn = int(g * (n - 1)), smooth(part(t, 0.0, 1.5))
    v, f, c = [], [], []
    for side in (-0.055, 0.055):
        b = len(v)
        for i in range(end + 1):
            r = 0.0036 + 0.00072 * math.hypot(o["road"][i, 0], o["road"][i, 1] + 3.8)
            p = o["road"][i] + o["nrm"][i] * side
            age = (end - i) / n
            red, gold = math.exp(-age / 0.07) * (1 - smooth(part(t, 1.15, 1.8))), 0.30 + 0.70 * math.exp(-age / 0.45)
            col = (gold * 0.40 + red * 1.5, gold * 0.185 + red * 0.03, gold * 0.055 + red * 0.022, 1)
            for a in range(5):
                q = math.tau * a / 5
                e = o["nrm"][i] * r * math.cos(q)
                v.append((p[0] + e[0], p[1] + e[1], o["zr"][i] + 0.062 + r * math.sin(q)))
                c.append(col)
        f += [(b + 5 * i + a, b + 5 * i + (a + 1) % 5, b + 5 * i + 5 + (a + 1) % 5, b + 5 * i + 5 + a) for i in range(end) for a in range(5)]
    d = o["ribbon"].data
    d.clear_geometry()
    d.from_pydata(v, [], f)
    d.update()
    q = d.color_attributes.new("c", "FLOAT_COLOR", "POINT")
    q.data.foreach_set("color", np.array(c, np.float32).ravel())
    o["sky"].inputs[1].default_value = lerp(0.55, 1.15, dawn)
    o["dawn"].inputs["Scale"].default_value = lerp(0.12, 1.25, dawn)
    for a in o["air"]:
        a.inputs[0].default_value = (lerp(0.050, 0.20, dawn), lerp(0.085, 0.19, dawn), lerp(0.19, 0.31, dawn), 1)
        a.inputs[1].default_value = lerp(0.55, 1.0, dawn)
    o["sun"].rotation_euler = Euler((math.radians(lerp(84, 78, dawn)), 0, math.radians(-62)))
    o["sun"].data.energy = 10.0 * smooth(part(t, 0.25, 1.4))
    o["low"].data.energy = 1.3 * smooth(part(t, 0.4, 1.4))
    k = smooth(part(t, 0.35, 1.05))
    s.power(o["white"], 6.0 * k)
    o["name"].hide_render = k <= 0
    o["name"].data.space_character = lerp(1.9, 1.35, out(part(t, 0.35, 1.2)))


if __name__ == "__main__":
    s.film("natural", build, pose, light, samples=96)
