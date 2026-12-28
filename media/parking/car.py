"""The car of the parking radar (docs/71): the owner's model from behind and above, as the radar's page shows it.

  blender -b --factory-startup -P media/parking/car.py -- car_detailed.glb OUT_DIR

car_detailed.glb is in ~/research/vp2/design/car (17 MB, so not in the repository; the owner allows it to be public). Writes OUT_DIR/radar_{n,d}.png, four times the screen's size, transparent ground. Camera and size are in view.json, which make.js uses too, so that what it draws on the ground
lies on the ground.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "dna" / "studio"))
import studio as st  # noqa: E402

VIEW = json.loads((HERE / "view.json").read_text())
SCALE = 4
# Studio light: (place, size, colour, strength); the model looks to -y. By night the rims are red like the page's glow.
LIGHTS = {                                                             # the last value: seen in the paint and the window
    "n": [((0, 2.2, 6.5), (3, 2), (1, .97, .95), 185, False), ((0, 9.5, 2.6), (7, .5), (1, .96, .94), 95, True), ((-5, 2.0, 1.6), (.4, 5), (1, .07, .10), 65, True), ((5, 2.0, 1.6), (.4, 5), (1, .07, .10), 65, True)],
    "d": [((0, 2.0, 7), (4, 4), (1, 1, 1), 330, False), ((0, 9.5, 2.8), (8, 1), (1, 1, 1), 240, True), ((-6, 3, 2.4), (1, 6), (.93, .96, 1), 160, True), ((6, 3, 2.4), (1, 6), (.93, .96, 1), 160, True)],
}
WORLD = {"n": .06, "d": .30}


def scene(glb, theme):
    world = st.reset()
    world.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = WORLD[theme]
    bpy.ops.import_scene.gltf(filepath=str(glb))
    for m in bpy.data.materials:
        b = m.node_tree.nodes.get("Principled BSDF") if m.use_nodes else None
        if not b:
            continue
        name = m.name.split(".")[0]
        if name == "paint":
            b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value = .25, .32
            b.inputs["Coat Weight"].default_value, b.inputs["Coat Roughness"].default_value = 1, .06
        if name in ("L_rev", "L_tail"):                                # the reversing lights and the rings of the rear lamps
            b.inputs["Emission Color"].default_value = (1, .98, .95, 1) if name == "L_rev" else (1, .02, .03, 1)
            b.inputs["Emission Strength"].default_value = 9 if name == "L_rev" else 2.2
    for at, size, color, strength, seen in LIGHTS[theme]:
        d = bpy.data.lights.new("l", "AREA")
        d.shape, d.size, d.size_y, d.color, d.energy = "RECTANGLE", *size, color, strength
        o = bpy.data.objects.new("l", d)
        o.location, o.visible_glossy = at, seen
        o.rotation_euler = (Vector((0, .8, .6)) - Vector(at)).to_track_quat("-Z", "Y").to_euler()
        bpy.context.scene.collection.objects.link(o)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    ex, ey, ez = VIEW["eye"]
    tx, ty, tz = VIEW["target"]                                       # the model's axes: y up, z to the nose
    cam.location = (ex, -ez, ey)
    cam.rotation_euler = (Vector((tx, -tz, ty)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.sensor_fit, cam.data.clip_end = "VERTICAL", 100
    cam.data.angle = math.radians(VIEW["fov"])


def main():
    glb, out = (Path(p).resolve() for p in sys.argv[sys.argv.index("--") + 1:][:2])
    out.mkdir(parents=True, exist_ok=True)
    for theme in "nd":
        scene(glb, theme)
        s = bpy.context.scene
        r, c = s.render, s.cycles
        r.engine, r.film_transparent = "CYCLES", True
        r.resolution_x, r.resolution_y, r.resolution_percentage = VIEW["width"] * SCALE, VIEW["height"] * SCALE, 100
        c.samples, c.use_denoising, c.denoiser, c.max_bounces = 96, True, "OPENIMAGEDENOISE", 6
        r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
        s.view_settings.view_transform = "Standard"
        r.filepath = str(out / f"radar_{theme}.png")
        bpy.ops.render.render(write_still=True)


main()
