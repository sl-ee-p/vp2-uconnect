"""The car on DRIVE's health page (docs/65 D8), seen from above and a little from behind: nose up, so its left is the driver's left. Built from code for Blender 4.5, like the
pop-ups of media/dna/studio; a hatchback of the Giulietta's size and stance in our own geometry, no badge and no lettering.

  blender -b --factory-startup -P car.py -- OUT_DIR [--state closed,fl,fr,rl,rr,boot] [--size 0.5] [--samples 32]

Metres. x to the right, y to the front, z up. s is the distance from the nose. The skin is one surface: at every s a half section through seven points, mirrored.
"""
import math
import sys
from pathlib import Path

import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "dna" / "studio"))
import studio as st  # noqa: E402

LONG, NOSE = 4.351, 2.175
AXLES, WHEEL = (0.94, 3.574), 0.325

# knots over s, after the published size of the car (4.351 x 1.798 x 1.465 m, wheelbase 2.634) and photographs of it
END = LONG
WIDE = [(0, .20), (.02, .32), (.06, .46), (.12, .575), (.22, .685), (.36, .770), (.55, .835), (.80, .876), (1.0, .888), (1.5, .876), (2.2, .876), (2.9, .884), (3.4, .899), (3.7, .895), (3.9, .876), (4.0, .858),
        (4.1, .832), (4.2, .798), (4.27, .765), (4.31, .73), (4.335, .69), (END, .63)]
WIDE_Z = [(0, .46), (.3, .53), (1.0, .65), (2.2, .62), (3.4, .73), (3.9, .76), (4.06, .745), (4.17, .70), (4.24, .625), (4.285, .57), (4.31, .53), (4.335, .44), (END, .335)]
SILL_Z = [(0, .32), (1.0, .28), (3.4, .28), (4.2, .32), (END, .31)]
FLOOR = [(0, .27), (.6, .2), (3.7, .2), (END, .28)]
BELT = [(0, .15), (.02, .255), (.06, .375), (.12, .485), (.22, .59), (.36, .675), (.55, .745), (.80, .797), (1.0, .815), (1.3, .805), (2.2, .787), (3.0, .789), (3.4, .797), (3.7, .775), (3.9, .752), (4.0, .738), (4.1, .72), (4.2, .69),
        (4.27, .665), (4.31, .64), (4.335, .61), (END, .56)]
BELT_Z = [(0, .55), (.02, .60), (.06, .655), (.12, .698), (.22, .748), (.36, .795), (.55, .838), (.80, .875), (1.0, .90), (1.3, .93), (2.2, .965), (3.0, 1.0), (3.4, 1.025), (3.7, 1.03), (3.9, 1.005), (4.0, .975), (4.06, .95),
          (4.12, .912), (4.17, .858), (4.21, .80), (4.24, .74), (4.27, .665), (4.29, .60), (4.315, .565), (4.335, .47), (END, .345)]
RAIL = [(0, .07), (.06, .19), (.12, .25), (.22, .31), (.36, .37), (.75, .47), (1.05, .565), (1.25, .625), (1.5, .612), (1.95, .575), (2.4, .585), (3.0, .578), (3.5, .555), (3.8, .54), (4.0, .52), (4.1, .50), (4.2, .48), (4.3, .45), (END, .38)]
RAIL_Z = [(0, .565), (.02, .625), (.06, .69), (.12, .735), (.22, .782), (.36, .826), (.55, .872), (.75, .908), (1.05, .952), (1.2, .985), (1.5, 1.135), (1.95, 1.335), (2.4, 1.398), (3.0, 1.385), (3.45, 1.325), (3.75, 1.245), (3.9, 1.145),
          (4.0, 1.05), (4.06, .995), (4.12, .952), (4.17, .90), (4.21, .845), (4.24, .785), (4.27, .705), (4.29, .625), (4.315, .585), (4.335, .49), (END, .355)]
ROOF_Z = [(0, .57), (.02, .635), (.06, .70), (.12, .75), (.22, .80), (.36, .845), (.55, .89), (.75, .925), (1.05, .972), (1.2, 1.015), (1.5, 1.19), (1.95, 1.402), (2.4, 1.465), (3.0, 1.450), (3.45, 1.392), (3.75, 1.312), (3.9, 1.200),
          (4.0, 1.095), (4.06, 1.030), (4.12, .977), (4.17, .927), (4.21, .872), (4.24, .81), (4.27, .725), (4.29, .635), (4.315, .597), (4.335, .50), (END, .36)]
PIECES = (3, 8, 24, 40, 64, 70)            # faces between the seven points of a half section


def curve(knots, x):
    """Monotone cubic: no waves between the knots."""
    k = np.array(knots, float)
    X, Y = k[:, 0], k[:, 1]
    h, d = np.diff(X), np.diff(Y) / np.diff(X)
    m = np.zeros(len(X))
    m[0], m[-1] = d[0], d[-1]
    for i in range(1, len(X) - 1):
        if d[i - 1] * d[i] > 0:
            a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (a + b) / (a / d[i - 1] + b / d[i])
    i = np.clip(np.searchsorted(X, x) - 1, 0, len(h) - 1)
    t = (x - X[i]) / h[i]
    return (1 + 2 * t) * (1 - t) ** 2 * Y[i] + t * (1 - t) ** 2 * h[i] * m[i] + t * t * (3 - 2 * t) * Y[i + 1] + t * t * (t - 1) * h[i] * m[i + 1]


def section(s):
    """The half section at s: [(x, z, piece, place in the piece)], from the floor's middle over the side to the roof's middle."""
    w, wz, b, bz, r, rz = (float(curve(k, s)) for k in (WIDE, WIDE_Z, BELT, BELT_Z, RAIL, RAIL_Z))
    sz, f, c = float(curve(SILL_Z, s)), float(curve(FLOOR, s)), float(curve(ROOF_Z, s))
    p = np.array([(0, f), (w * .86, f), (w - .035, sz), (w, wz), (b, bz), (r, rz), (0, c)])
    # tangents: smooth over the side and the roof, tighter at the shoulder
    g = np.zeros_like(p)
    for i in range(1, 6):
        a, e = np.linalg.norm(p[i] - p[i - 1]) ** .5, np.linalg.norm(p[i + 1] - p[i]) ** .5
        g[i] = ((p[i] - p[i - 1]) / a - (p[i + 1] - p[i - 1]) / (a + e) + (p[i + 1] - p[i]) / e)
    g[0], g[6] = (1, 0), (-1, 0)
    out = []
    for i, n in enumerate(PIECES):
        l = np.linalg.norm(p[i + 1] - p[i])
        t0 = g[i] * (l ** .5 if 0 < i else l)
        t1 = g[i + 1] * (l ** .5 if i + 1 < 6 else l)
        if i == 4:                                  # the side window is nearly flat
            t0, t1 = (p[5] - p[4]) * .9 + t0 * .1, (p[5] - p[4]) * .8 + t1 * .2
        for j in range(n if i < 5 else n + 1):
            t = j / n
            q = (1 + 2 * t) * (1 - t) ** 2 * p[i] + t * (1 - t) ** 2 * t0 + t * t * (3 - 2 * t) * p[i + 1] + t * t * (t - 1) * t1
            out.append((max(0.0, q[0]), q[1], i, t))
    return out


def crease(s, x, z, piece):
    """The bonnet's two lines from the shield to the pillars, the line along the side, and the edge that runs on from the tail lamp."""
    if piece >= 4 and s < 1.25:
        line = .12 + .46 * st.smooth(st.clamp((s - .1) / 1.1))
        on = st.part(s, .08, .35) * (1 - st.part(s, 1.05, 1.25))
        z += (.013 * math.exp(-((x - line) / .035) ** 2) + .014 * st.smooth(st.clamp((line - x) / .12))) * on
    if piece == 5 and 1.9 < s < 3.7:                       # the roof's middle lies a little lower than its edges
        z -= .012 * st.smooth(st.clamp((.40 - x) / .10)) * st.part(s, 1.95, 2.25) * (1 - st.part(s, 3.3, 3.65))
    if 2 <= piece <= 3 and .75 < s < 4.0:
        at = .79 + .07 * (s - .75) / 3.2
        x += .012 * math.exp(-((z - at) / .04) ** 2) * st.part(s, .75, 1.3) * (1 - st.part(s, 3.5, 3.95))
    return x, z


def rounded(points, r=.05, across=False):
    """The outline with round corners of about radius r. across: it starts and ends on the middle line and goes on, mirrored, on the other side."""
    p = [np.array(q, float) for q in (points + [(s, -x) for s, x in reversed(points) if x > 0] if across else points)]
    out = []
    for i, q in enumerate(p):
        a, b = p[i - 1] - q, p[(i + 1) % len(p)] - q
        la, lb = np.hypot(*a), np.hypot(*b)
        a, b = q + a * min(.48, r / la), q + b * min(.48, r / lb)
        out += [(1 - k) ** 2 * a + 2 * k * (1 - k) * q + k * k * b for k in np.linspace(0, 1, 7)]
    return np.array(out)


def inside(polygon, x, y):
    """For whole arrays of points."""
    c = np.zeros(x.shape, bool)
    for (a, b), (d, e) in zip(np.roll(polygon, 1, 0), polygon):
        if b != e:
            c ^= ((b > y) != (e > y)) & (x < (d - a) * (y - b) / (e - b) + a)
    return c


def edge(line, x, y, closed=True):
    """Distance to an outline."""
    best = np.full(x.shape, 9.0)
    for a, b in list(zip(np.roll(line, 1, 0), line))[0 if closed else 1:]:
        d = b - a
        if d @ d > 0:
            t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / (d @ d), 0, 1)
            best = np.minimum(best, np.hypot(x - a[0] - t * d[0], y - a[1] - t * d[1]))
    return best


# outlines from the side (s, z)
WINDOWS = [(1.47, .998), (2.42, 1.035), (3.06, 1.068), (3.30, 1.098), (3.425, 1.160), (3.34, 1.243), (3.05, 1.328), (2.50, 1.372), (2.12, 1.342), (1.82, 1.235)]
PILLAR = [(2.36, 1.02), (2.50, 1.02), (2.60, 1.385), (2.48, 1.385)]
DOORS = {"f": [(1.42, .37), (2.43, .37), (2.42, 1.035), (2.54, 1.372), (2.12, 1.342), (1.82, 1.235), (1.46, .998), (1.40, .80)],
         "r": [(2.43, .37), (2.82, .37), (2.93, .47), (3.05, .72), (3.13, 1.072), (3.30, 1.098), (3.425, 1.16), (3.34, 1.243), (3.05, 1.328), (2.54, 1.372), (2.42, 1.035)]}
FUEL = (3.50, .885, .088)
# from above (s, |x|)
SCREEN = [(1.16, 0), (1.205, .32), (1.33, .60), (1.40, .625), (1.95, .54), (1.925, .30), (1.91, 0)]
LAMP = [(.10, .44), (.09, .56), (.17, .68), (.32, .765), (.50, .80), (.66, .785), (.72, .735), (.64, .665), (.46, .605), (.26, .515)]
BONNET = [(.24, 0), (.26, .32), (.36, .545), (.70, .715), (1.10, .742), (1.36, .690), (1.25, .50), (1.165, .25), (1.135, 0)]
# from behind (|x|, z)
BACKLIGHT = [(-.2, 1.30), (.47, 1.295), (.565, 1.17), (.648, 1.060), (.628, 1.012), (.46, .985), (0, .966), (-.2, .966)]
HATCH = [(-.2, 1.31), (.53, 1.31), (.612, 1.12), (.676, 1.04), (.672, .945), (.603, .80), (.53, .665), (.42, .632), (0, .625), (-.2, .625)]
INNER = [(.325, .862), (.345, .884), (.60, .934), (.652, .938), (.592, .80), (.56, .795)]
OUTER = [(.682, .945), (.775, .945), (.85, .915), (.90, .86), (.87, .79), (.78, .75), (.69, .757), (.612, .803)]
WHITE = [(.435, .858), (.445, .876), (.575, .902), (.555, .845)]
PLATE = [(-.2, .560), (.265, .560), (.265, .455), (-.2, .455)]
REFLECTOR = [(.46, .447), (.62, .447), (.62, .424), (.46, .424)]
DIFFUSER = [(-.2, .418), (.58, .415), (.71, .33), (.75, .1), (-.2, .1)]
KINDS = ["paint", "glass", "gap", "lamp", "tail", "dark", "pillar", "alert", "white", "plate", "reflector"]
LINE = .0075


def regions(S, X, Z, P):
    """What every face of the skin is made of, and which door or hatch it belongs to ("" none)."""
    kind, part = np.zeros(S.shape, int), np.full(S.shape, "", object)
    k = KINDS.index
    up, side, tail = (P >= 4) | (Z > .7), (P >= 1) & (P <= 4) & (Z > .30), S > 3.72
    bonnet, hatch = rounded(BONNET, .12, True), rounded(HATCH, .06)
    kind[up & (S < 1.4) & (Z > .7) & (edge(bonnet, S, X) < LINE)] = k("gap")
    lamp = rounded(LAMP, .07)
    kind[(P >= 3) & (S < .80) & (Z > .50) & inside(lamp, S, X)] = k("lamp")
    kind[(P >= 3) & (S < .80) & (Z > .50) & (edge(lamp, S, X) < .006)] = k("gap")
    kind[up & (Z > .93) & (S < 2.2) & inside(rounded(SCREEN, .07, True), S, X)] = k("glass")
    for d, line in DOORS.items():
        line = rounded(line, .05)
        part[side & (S < 3.5) & inside(line, S, Z)] = d
        kind[side & (S < 3.5) & (edge(line, S, Z) < LINE)] = k("gap")
    glass = side & (S < 3.5) & inside(rounded(WINDOWS, .06), S, Z)
    kind[glass] = k("glass")
    kind[glass & inside(np.array(PILLAR), S, Z)] = k("pillar")
    column = np.arange(S.shape[1])[None, :] - sum(PIECES[:5])
    kind[(column >= 5) & (column < 7) & (S > 1.99) & (S < 3.63)] = k("pillar")            # the channels in the roof, along the skin's own lines
    r = np.hypot(S - FUEL[0], Z - FUEL[1])
    kind[side & (P <= 3) & (np.abs(r - FUEL[2]) < .005)] = k("gap")
    part[tail & inside(hatch, X, Z)] = "boot"
    kind[tail & (edge(np.array(HATCH[1:]), X, Z, False) < LINE)] = k("gap")
    kind[tail & inside(rounded(BACKLIGHT, .06), X, Z)] = k("glass")
    kind[(S > 3.93) & inside(rounded(INNER, .02), X, Z)] = k("tail")
    kind[(S > 3.90) & inside(rounded(OUTER, .07), X, Z)] = k("tail")
    kind[(S > 3.93) & inside(rounded(WHITE, .012), X, Z)] = k("white")
    kind[(S > 4.2) & inside(np.array(PLATE), X, Z)] = k("plate")
    kind[(S > 4.2) & inside(np.array(REFLECTOR), X, Z)] = k("reflector")
    kind[(S > 4.0) & inside(np.array(DIFFUSER), X, Z)] = k("dark")
    part[up & (S < 1.4) & (Z > .7) & inside(bonnet, S, X)] = "bonnet"
    kind[(P <= 1) | (Z < .27)] = k("dark")
    return kind, part


def skin(m, state):
    """The body as one mesh, and what stands open or is lit as a mesh of its own. Returns those."""
    ss = np.unique(np.concatenate([.3 * np.linspace(0, 1, 110) ** 1.7, np.linspace(.3, 3.95, 560), np.linspace(3.95, 4.20, 80), LONG - .151 * np.linspace(0, 1, 170) ** 1.25]))
    rows = [section(s) for s in ss]
    n, verts = len(rows[0]), []
    for s, row in zip(ss, rows):
        for x, z, piece, _ in row:
            x, z = crease(s, x, z, piece)
            verts.append((x, NOSE - s, z))
    V = np.array(verts).reshape(len(ss), n, 3)
    C = (V[:-1, :-1] + V[1:, :-1] + V[1:, 1:] + V[:-1, 1:]) / 4
    S, X, Z = NOSE - C[..., 1], C[..., 0], C[..., 2]
    P = np.tile(np.array([r[2] for r in rows[0][:-1]]), (len(ss) - 1, 1))
    kind, part = regions(S, X, Z, P)
    wheel = (P <= 3) & (X > .55) & ((np.hypot(S - AXLES[0], Z - WHEEL) < .372) | (np.hypot(S - AXLES[1], Z - WHEEL) < .372))
    faces, mats, loose, alert = [], [], {}, KINDS.index("alert")
    for i in range(len(ss) - 1):
        for j in range(n - 1):
            if wheel[i, j]:
                continue
            a = i * n + j
            quad = (a, a + n, a + n + 1, a + 1)
            for side in (1, -1):
                name = part[i, j]
                name = name + ("r" if side > 0 else "l") if name in ("f", "r") else name
                k = kind[i, j]
                target = loose.setdefault(name, ([], [])) if name and name == state else (faces, mats)
                if target[0] is not faces and k == 0:
                    k = alert
                q = [v + (0 if side > 0 else len(verts)) for v in quad]
                target[0].append(q if side > 0 else q[::-1])
                target[1].append(k)
    allv = verts + [(-x, y, z) for x, y, z in verts]
    for end in (0, len(ss) - 1):                      # nose and tail
        right = [end * n + j for j in range(n)]
        ring = right + [v + len(verts) for v in reversed(right[1:-1])]
        faces.append(ring if end else ring[::-1])
        mats.append(KINDS.index("dark"))
    made = {}
    for name, (f, k) in {"body": (faces, mats), **loose}.items():
        o = st.mesh(name, allv, f, None, True)
        for x in KINDS:
            o.data.materials.append(m[x])
        o.data.polygons.foreach_set("material_index", k)
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.remove_doubles(threshold=.0001)
        bpy.ops.mesh.delete_loose()
        bpy.ops.object.mode_set(mode="OBJECT")
        o.select_set(False)
        if name not in ("body", "bonnet"):
            t = o.modifiers.new("thick", "SOLIDIFY")
            t.thickness, t.offset = .045, -1
        made[name] = o
    return made


def swing(o, axis, at, angle):
    """Turns an object around a line through `at`."""
    from mathutils import Matrix
    o.matrix_world = Matrix.Translation(at) @ Matrix.Rotation(angle, 4, axis) @ Matrix.Translation([-v for v in at]) @ o.matrix_world


def wheels(m):
    for ax in AXLES:
        for side in (1, -1):
            x = side * .775
            tyre = st.lathe("tyre", [(.0, -.10), (.23, -.10), (.315, -.095), (WHEEL, -.07), (WHEEL, .07), (.315, .095), (.235, .10), (.225, .07), (0, .06)], m["tyre"], 96)
            tyre.rotation_euler, tyre.location = (0, side * math.pi / 2, 0), (x, NOSE - ax, WHEEL)
            for k in range(5):
                a = math.tau * k / 5
                spoke = st.mesh("spoke", [(.03, -.025, .085), (.225, -.04, .098), (.225, .04, .098), (.03, .025, .085)], [(0, 1, 2, 3)], m["rim"])
                spoke.parent, spoke.rotation_euler = tyre, (0, 0, a)
            rim = st.lathe("rim", [(.205, .09), (.215, .102), (.232, .102), (.238, .09)], m["rim"], 96)
            rim.parent = tyre
        well = st.mesh("well", [(-.72, NOSE - ax - .4, .12), (.72, NOSE - ax - .4, .12), (.72, NOSE - ax + .4, .12), (-.72, NOSE - ax + .4, .12),
                                (-.72, NOSE - ax - .4, .66), (.72, NOSE - ax - .4, .66), (.72, NOSE - ax + .4, .66), (-.72, NOSE - ax + .4, .66)],
                       [(0, 1, 2, 3), (4, 5, 6, 7), (0, 3, 7, 4), (1, 2, 6, 5), (0, 1, 5, 4), (3, 2, 6, 7)], m["dark"])
        well.visible_glossy = False


def ball(name, at, size, mat, turn=0.0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, location=at)
    o = bpy.context.object
    o.name, o.scale, o.rotation_euler = name, size, (0, 0, turn)
    o.data.materials.append(mat)
    o.data.polygons.foreach_set("use_smooth", [True] * len(o.data.polygons))
    return o


def tube(name, points, r, mat):
    c = bpy.data.curves.new(name, "CURVE")
    c.dimensions, c.bevel_depth, c.bevel_resolution, c.resolution_u = "3D", r, 3, 16
    p = c.splines.new("NURBS")
    p.points.add(len(points) - 1)
    for q, v in zip(p.points, points):
        q.co = (*v, 1)
    p.use_endpoint_u, p.order_u = True, 3
    c.materials.append(mat)
    o = bpy.data.objects.new(name, c)
    bpy.context.collection.objects.link(o)
    return o


def surface(s, x):
    """Height of the skin at s and |x|, from above."""
    row = sorted(crease(s, a, b, p) for a, b, p, _ in section(s) if p >= 3)
    return float(np.interp(x, [a for a, _ in row], [b for _, b in row]))


def back(x, z):
    """s of the tail's skin at |x| and z."""
    for s in np.linspace(LONG, 3.8, 400):
        if surface(s, x) >= z:
            return float(s)
    return 3.8


def details(m, state):
    for side in (1, -1):
        ball("mirror", (side * .955, NOSE - 1.545, 1.040), (.108, .062, .076), m["paint"], side * -.20)
        tube("arm", [(side * .80, NOSE - 1.50, .975), (side * .87, NOSE - 1.52, .985), (side * .93, NOSE - 1.545, 1.0)], .022, m["dark"])
        a, b = (.10 if side > 0 else -.52), (.56 if side > 0 else -.02)
        tube("wiper", [(a, NOSE - 1.225, surface(1.225, abs(a)) + .012), ((a + b) / 2, NOSE - 1.245, surface(1.245, abs(a + b) / 2) + .014), (b, NOSE - (1.27 if side > 0 else 1.215), surface(1.27, abs(b)) + .012)], .008, m["dark"])
        for s, x in ((.24, .585), (.33, .635), (.43, .675), (.53, .705), (.62, .73)):          # the row of lights inside the lamp's upper edge
            ball("led", (side * x, NOSE - s, surface(s, x) + .003), (.013, .013, .010), m["led"])
        tube("handle", [(side * .888, NOSE - 2.17, .905), (side * .902, NOSE - 2.24, .910), (side * .888, NOSE - 2.32, .912)], .013, m["chrome"])
        if state != "boot":
            for x0, z0, r in ((.765, .853, .062),):                                     # the ring of the round lamp
                ring = [(x0 + r * math.cos(k), z0 + r * math.sin(k)) for k in np.linspace(math.radians(150), math.radians(420), 16)]
                tube("ring", [(side * x, NOSE - back(x, z) - .006, z) for x, z in ring], .010, m["red"])
        line = [(.37, .879), (.45, .897), (.54, .915), (.62, .929)]
        if state != "boot":
            tube("line", [(side * x, NOSE - back(x, z) - .006, z) for x, z in line], .007, m["red"])
    # the spoiler: the roof goes on over the rear window
    n, v, f = 40, [], []
    for i in range(n + 1):
        x = st.lerp(-.545, .545, i / n)
        u = abs(x) / .545
        s0, s1 = 3.62, 3.90 - .085 * u ** 2.2
        z0 = surface(s0, abs(x)) + .003
        z1 = 1.337 - .075 * u ** 2.6
        v += [(x, NOSE - s0, z0), (x, NOSE - (s0 + s1) / 2, (z0 + z1) / 2 + .006), (x, NOSE - s1, z1), (x, NOSE - s1 + .012, z1 - .030), (x, NOSE - s0 - .03, z0 - .06)]
    for i in range(n):
        f += [(5 * i + j, 5 * i + j + 1, 5 * i + j + 6, 5 * i + j + 5) for j in range(4)]
    spoiler = [st.mesh("spoiler", v, f, m["paint"], True)]
    spoiler.append(tube("third", [(x, NOSE - 3.905 + .085 * (abs(x) / .545) ** 2.2, 1.322) for x in (-.13, -.05, .05, .13)], .009, m["red"]))
    if state != "boot":
        tube("rear wiper", [(x, NOSE - back(abs(x), z) - .012, z) for x, z in ((0, 1.002), (-.14, 1.018), (-.30, 1.03))], .010, m["dark"])
    ball("foot", (0, NOSE - 3.44, surface(3.44, 0) + .008), (.018, .045, .018), m["dark"])
    tube("aerial", [(0, NOSE - 3.45, surface(3.44, 0) + .01), (0, NOSE - 3.52, 1.50), (0, NOSE - 3.60, 1.60)], .005, m["dark"])


def lights():
    """A dark studio with a red floor's glow: a broad soft sky, long lights over the shoulders, red from below the horizon."""
    w = bpy.context.scene.world.node_tree
    n, l = w.nodes, w.links
    tc, xyz, ramp = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeValToRGB")
    l.new(tc.outputs["Generated"], xyz.inputs[0])
    l.new(xyz.outputs[2], ramp.inputs[0])
    e = ramp.color_ramp.elements
    e[0].position, e[0].color, e[1].position, e[1].color = .0, (.05, .006, .010, 1), 1.0, (.20, .205, .22, 1)
    mid = e.new(.55)
    mid.color = (.022, .020, .023, 1)
    l.new(ramp.outputs[0], n["Background"].inputs[0])
    n["Background"].inputs[1].default_value = 1.0
    st.area("sky", (0, 1.2, 6), (0, .2, 0), 1.5, 185, (1, .99, .98), 4.0, mirrored=False)
    for side in (1, -1):
        st.area("strip", (side * 3.6, -.2, 4.4), (0, 0, .7), .30, 60, (1, .98, .97), 6.0)
        st.area("low", (side * 5.0, -.5, 1.0), (0, 0, .6), .5, 34, (1, .10, .13), 6.0)
    st.area("behind", (0, -6.5, 3.4), (0, -1.6, .8), 4.6, 120, (1, .97, .96), .9)


def build(state):
    st.reset()
    shiny = {"Coat_Weight": 1.0, "Coat_Roughness": .03}
    m = {"paint": st.material("paint", (.80, .815, .81), .22, .36, **shiny),                       # Bianco Lunare 764/A, a metallic white
         "alert": st.material("alert", (1, .36, .0), .1, .34, (1, .30, .0), .30, **shiny),
         "glass": st.material("glass", (.006, .006, .008), 0, .05, **shiny), "pillar": st.material("pillar", (.018, .017, .018), 0, .32),
         "gap": st.material("gap", (.03, .028, .028), 0, .8), "dark": st.material("dark", (.014, .013, .014), 0, .5),
         "lamp": st.material("lamp", (.07, .07, .08), .75, .16, **shiny), "chrome": st.material("chrome", (.8, .8, .82), 1, .12),
         "tail": st.material("tail", (.50, .0, .008), 0, .14, (1, .01, .015), .45 if state == "reverse" else .26, **shiny),
         "white": st.material("white", (.96, .95, .92), .05, .12, (1, .97, .90), 2.8, **shiny) if state == "reverse" else st.material("white", (.75, .68, .68), .2, .2, **shiny),
         "plate": st.material("plate", (.62, .62, .60), 0, .5), "reflector": st.material("reflector", (.5, .0, .01), 0, .2),
         "red": st.glowing("red", (1, .02, .03), 3.4 if state == "reverse" else 2.6), "led": st.glowing("led", (1, .97, .92), 3),
         "tyre": st.material("tyre", (.012, .011, .012), 0, .7), "rim": st.material("rim", (.42, .42, .44), 1, .28)}
    parts = skin(m, state)
    wheels(m)
    details(m, state)
    lights()
    for name, o in parts.items():
        if name in ("fl", "fr", "rl", "rr"):
            side, s = (1 if name[1] == "r" else -1), (1.41 if name[0] == "f" else 2.43)
            swing(o, "Z", (side * .86, NOSE - s, 0), side * math.radians(48))
        elif name == "boot":
            swing(o, "X", (0, NOSE - 3.72, 1.31), math.radians(-68))


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    o = {"out": a[0], "state": "closed", "size": "1", "samples": "96", "view": "behind"}
    for k, v in zip(a[1::2], a[2::2]):
        o[k[2:]] = v
    for state in o["state"].split(","):
        build(state)
        cam = st.camera(190 if o["view"] in ("behind", "radar") else 135)
        at, to = {"behind": ((0, -16.4, 17.6), (0, -.13, .66)), "radar": ((0, -13.6, 12.2), (0, -.78, .68)), "front": ((7.5, 12.6, 9.2), (0, 0, .55)), "rear": ((7.0, -13.5, 5.6), (0, 0, .62))}[o["view"]]
        st.aim(cam, at, to)
        s = bpy.context.scene
        r, c = s.render, s.cycles
        r.engine, r.film_transparent = "CYCLES", True
        r.resolution_x, r.resolution_y = (800, 620) if o["view"] == "radar" else (800, 960)
        r.resolution_percentage = int(100 * float(o["size"]))
        c.samples, c.max_bounces = int(o["samples"]), 6
        try:
            c.use_denoising, c.denoiser = True, "OPENIMAGEDENOISE"
        except TypeError:
            c.use_denoising = False
        r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
        s.view_settings.view_transform = "Standard"
        r.filepath = str(Path(o["out"]).resolve() / f"car_{o['view']}_{state}.png")
        bpy.ops.render.render(write_still=True)
        print("picture", state, flush=True)


if __name__ == "__main__":
    main()
