"""What the three DNA scenes share (docs/70): Blender 4.5 with Cycles, driven from Python. No .blend file: every scene is built from code, so the same code is the same film.

  blender -b --factory-startup -P SCENE.py -- OUT_DIR [--only 3,4] [--size 0.5] [--samples 32]

A scene module calls film(name, build, pose, light): build() makes the objects once, pose(t) puts every moving one where it is at second t, light(t) sets what cannot blur
(brightness, lengths). Each picture of ../frames.json is exposed like a photograph: the shutter is open for `open` seconds and closes at `at`; the last moments count for more,
like a flash at the end of a long exposure, so a fast needle is sharp and has a trail. Written as linear EXR; finish.py makes the pictures of them.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
W, H = 400, 240
STEPS = 8                      # positions of every moving object within one exposure


def options():
    a = sys.argv[sys.argv.index("--") + 1:]
    o = {"out": Path(a[0]), "only": None, "size": 1.0, "samples": None}
    for k, v in zip(a[1::2], a[2::2]):
        o[k[2:]] = [int(x) for x in v.split(",")] if k == "--only" else float(v)
    return o


def clamp(x, a=0.0, b=1.0):
    return min(b, max(a, x))


def lerp(a, b, k):
    return a + (b - a) * k


def part(t, a, b):
    return clamp((t - a) / (b - a))


def smooth(k):
    return k * k * (3 - 2 * k)


def out(k, p=3):
    return 1 - (1 - k) ** p


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.preferences.addon_enable(module="cycles")
    w = bpy.data.worlds.new("w")
    bpy.context.scene.world = w
    w.use_nodes = True
    return w


def material(name, color=(0.8, 0.8, 0.8), metal=0.0, rough=0.4, emit=None, strength=0.0, **more):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    for k, v in more.items():
        b.inputs[k.replace("_", " ")].default_value = v
    return m


def glowing(name, color, strength):
    """Light only: no reflection of its own."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    n = m.node_tree.nodes
    n.clear()
    e, o = n.new("ShaderNodeEmission"), n.new("ShaderNodeOutputMaterial")
    e.inputs[0].default_value, e.inputs[1].default_value = (*color, 1), strength
    m.node_tree.links.new(e.outputs[0], o.inputs[0])
    return m


def airy(m, colour, start, length, most=0.95):
    """The further away, the more a surface takes the colour of the air."""
    n, l = m.node_tree.nodes, m.node_tree.links
    end = next(x for x in n if x.type == "OUTPUT_MATERIAL")
    was = end.inputs[0].links[0].from_socket
    cam, air, mix, far = n.new("ShaderNodeCameraData"), n.new("ShaderNodeEmission"), n.new("ShaderNodeMixShader"), n.new("ShaderNodeMapRange")
    air.inputs[0].default_value = (*colour, 1)
    far.interpolation_type = "SMOOTHERSTEP"
    far.inputs[1].default_value, far.inputs[2].default_value, far.inputs[4].default_value = start, start + length, most
    l.new(cam.outputs["View Distance"], far.inputs[0])
    l.new(far.outputs[0], mix.inputs[0])
    l.new(was, mix.inputs[1])
    l.new(air.outputs[0], mix.inputs[2])
    l.new(mix.outputs[0], end.inputs[0])


def power(m, v):
    for n in m.node_tree.nodes:
        if n.type == "EMISSION":
            n.inputs[1].default_value = v
        elif n.type == "BSDF_PRINCIPLED":
            n.inputs["Emission Strength"].default_value = v


def mesh(name, verts, faces, mat=None, soft=False):
    d = bpy.data.meshes.new(name)
    d.from_pydata(verts, [], faces)
    d.update()
    o = bpy.data.objects.new(name, d)
    bpy.context.collection.objects.link(o)
    if mat:
        d.materials.append(mat)
    if soft:
        d.polygons.foreach_set("use_smooth", [True] * len(d.polygons))
    return o


def lathe(name, profile, mat, n=256, at=(0, 0, 0)):
    """A profile of (radius, z) turned around the z axis."""
    v, f, k = [], [], len(profile)
    for i in range(n):
        a = math.tau * i / n
        v += [(r * math.cos(a), r * math.sin(a), z) for r, z in profile]
    for i in range(n):
        for j in range(k - 1):
            a, b = i * k + j, (i + 1) % n * k + j
            f.append((a, b, b + 1, a + 1))
    o = mesh(name, v, f, mat, True)
    o.location = at
    return o


def text(s, size, font, mat, depth=0.0, track=1.0, bevel=0.0, align="CENTER"):
    c = bpy.data.curves.new(s, "FONT")
    c.body, c.size, c.font, c.extrude, c.space_character, c.align_x, c.align_y = s, size, font, depth, track, align, "CENTER"
    c.bevel_depth, c.bevel_resolution, c.resolution_u = bevel, 2, 16
    c.materials.append(mat)
    o = bpy.data.objects.new(s, c)
    bpy.context.collection.objects.link(o)
    return o


def area(name, at, to, size, energy, color=(1, 1, 1), size_y=None, mirrored=True):
    l = bpy.data.lights.new(name, "AREA")
    l.energy, l.color, l.size = energy, color, size
    if size_y:
        l.shape, l.size_y = "RECTANGLE", size_y
    o = bpy.data.objects.new(name, l)
    bpy.context.collection.objects.link(o)
    aim(o, at, to)
    o.visible_camera, o.visible_glossy = False, mirrored
    return o


def aim(o, at, to, roll=0.0):
    o.location = at
    q = (Vector(to) - Vector(at)).to_track_quat("-Z", "Y")
    e = q.to_euler("XYZ")
    if roll:
        from mathutils import Quaternion
        e = (q @ Quaternion((0, 0, 1), roll)).to_euler("XYZ")
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = e.to_quaternion()


def camera(lens=50, fstop=None):
    c = bpy.data.cameras.new("cam")
    c.lens, c.sensor_width = lens, 36
    if fstop:
        c.dof.use_dof, c.dof.aperture_fstop = True, fstop
    o = bpy.data.objects.new("cam", c)
    bpy.context.collection.objects.link(o)
    bpy.context.scene.camera = o
    return o


def film(name, build, pose, light=lambda t: None, samples=96, bounces=6, volume=0):
    o = options()
    build()
    s = bpy.context.scene
    r, c = s.render, s.cycles
    r.engine = "CYCLES"
    r.resolution_x, r.resolution_y, r.resolution_percentage = int(2 * W * o["size"]), int(2 * H * o["size"]), 100
    c.samples, c.use_denoising, c.denoiser = int(o["samples"] or samples), True, "OPENIMAGEDENOISE"
    c.use_adaptive_sampling, c.adaptive_threshold = True, 0.02
    c.max_bounces, c.volume_bounces, c.seed, c.use_animated_seed = bounces, volume, 7, False
    c.sample_clamp_indirect = 8
    r.use_persistent_data = True
    r.image_settings.file_format, r.image_settings.color_mode, r.image_settings.color_depth = "OPEN_EXR", "RGB", "16"
    s.view_settings.view_transform = "Raw"
    r.motion_blur_position = "END"
    k = r.motion_blur_shutter_curve
    pts = k.curves[0].points
    while len(pts) > 2:
        pts.remove(pts[1])
    pts[0].location, pts[1].location = (0, 0.05), (1, 1)
    for p in ((0.88, 0.38), (0.94, 1.0)):
        pts.new(*p)
    for p in pts:
        p.handle_type = "VECTOR"
    k.update()
    o["out"].mkdir(parents=True, exist_ok=True)
    plan = json.loads((HERE.parent / "frames.json").read_text())[name]
    moving = [x for x in bpy.data.objects if x.get("moves")]
    for x in moving + [s.camera]:
        x.cycles.use_motion_blur, x.cycles.motion_steps = True, 4
    for i, f in enumerate(plan["pictures"]):
        if o["only"] and i not in o["only"]:
            continue
        opened = max(f.get("open", 0.0), 1e-4)
        for x in moving + [s.camera]:
            x.animation_data_clear()
        for j in range(STEPS + 1):
            pose(f["at"] - opened + opened * j / STEPS)
            for x in moving + [s.camera]:
                for p in ("location", "scale", "rotation_quaternion" if x.rotation_mode == "QUATERNION" else "rotation_euler"):
                    x.keyframe_insert(p, frame=j)
        for x in moving + [s.camera]:
            for fc in x.animation_data.action.fcurves:
                for q in fc.keyframe_points:
                    q.interpolation = "LINEAR"
        light(f["at"])
        r.use_motion_blur, r.motion_blur_shutter = f.get("open", 0) > 0, STEPS
        s.frame_set(STEPS)
        r.filepath = str(o["out"] / f"{name}_{i:02d}.exr")
        bpy.ops.render.render(write_still=True)
        print("picture", name, i, flush=True)
