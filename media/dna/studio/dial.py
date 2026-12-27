"""The instrument of an old Alfa, for the rev counter (dynamic.py) and the coolant gauge (warm.py): turned metal in a deep black tube with a chrome lip, carbon around it.
One unit is the dial's radius; it lies in the xy plane and looks along +z."""
import math

import studio as s
from studio import lerp


def brushed(m, scale, strength):
    """Fine rings, as turned on a lathe."""
    n, l = m.node_tree.nodes, m.node_tree.links
    tc, noise, bump, xyz, mth = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeTexNoise"), n.new("ShaderNodeBump"), n.new("ShaderNodeCombineXYZ"), n.new("ShaderNodeVectorMath")
    mth.operation = "LENGTH"
    l.new(tc.outputs["Object"], mth.inputs[0])
    l.new(mth.outputs["Value"], xyz.inputs[0])
    l.new(xyz.outputs[0], noise.inputs["Vector"])
    noise.inputs["Scale"].default_value, noise.inputs["Detail"].default_value = scale, 3
    bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = strength, 0.01
    l.new(noise.outputs["Fac"], bump.inputs["Height"])
    l.new(bump.outputs[0], n["Principled BSDF"].inputs["Normal"])


def carbon(m):
    """A woven surface: two directions of stripes, each cell leaning its own way."""
    n, l = m.node_tree.nodes, m.node_tree.links
    tc, ch, mapping, bump = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeTexChecker"), n.new("ShaderNodeMapping"), n.new("ShaderNodeBump")
    mapping.inputs["Rotation"].default_value = (0, 0, math.radians(45))
    ch.inputs["Scale"].default_value = 26
    ch.inputs["Color1"].default_value, ch.inputs["Color2"].default_value = (0.028, 0.026, 0.028, 1), (0.006, 0.005, 0.006, 1)
    l.new(tc.outputs["Object"], mapping.inputs[0])
    l.new(mapping.outputs[0], ch.inputs[0])
    l.new(ch.outputs[0], n["Principled BSDF"].inputs["Base Color"])
    l.new(ch.outputs[1], bump.inputs["Height"])
    bump.inputs["Strength"].default_value = 0.35
    l.new(bump.outputs[0], n["Principled BSDF"].inputs["Normal"])


def instrument():
    """The case; returns its chrome and its black."""
    chrome = s.material("chrome", (0.86, 0.86, 0.90), 1.0, 0.07)
    black = s.material("black", (0.006, 0.005, 0.006), 0.0, 0.10, Coat_Weight=1.0, Coat_Roughness=0.03)
    face = s.material("face", (0.030, 0.012, 0.015), 0.75, 0.34)
    brushed(face, 260, 0.30)
    weave = s.material("weave", (0.02, 0.02, 0.02), 0.3, 0.42, Coat_Weight=0.35, Coat_Roughness=0.22)
    carbon(weave)

    s.mesh("dash", [(-6, -5, -0.34), (6, -5, -0.34), (6, 5, -0.34), (-6, 5, -0.34)], [(0, 1, 2, 3)], weave)
    s.lathe("floor", [(0.0, 0.0), (0.985, 0.0)], face)
    s.lathe("step", [(0.60, 0.0), (0.605, 0.012), (0.618, 0.012), (0.623, 0.0)], chrome)
    # the deep tube of an old Alfa's instrument, and its chrome lip
    s.lathe("tube", [(0.985, -0.02), (1.0, 0.05), (1.03, 0.20), (1.045, 0.21)], black)
    ring = [(1.043 + 0.034 * (1 - math.cos(a)), 0.205 + 0.045 * math.sin(a)) for a in [math.pi * i / 14 for i in range(15)]]
    s.lathe("lip", ring + [(1.115, 0.10), (1.135, -0.34)], chrome)
    return chrome, black


def cover(black, colour):
    """Behind the words the dial's lower part is covered: a lens of black glass with a glowing edge. Returns its parts, and the edge's material."""
    n, v = 64, []
    for i in range(n + 1):
        x = lerp(-1.6, 1.6, i / n)
        v += [(x, -0.165 - 0.035 * (x / 1.25) ** 2, 0.27), (x, -1.4, 0.40)]
    parts = [s.mesh("glass", v, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)], black, True)]
    v = []
    for i in range(n + 1):
        x = lerp(-1.6, 1.6, i / n)
        y = -0.165 - 0.035 * (x / 1.25) ** 2
        v += [(x, y, 0.2705), (x, y + 0.007 * math.exp(-(x / 0.8) ** 2) + 0.001, 0.2705)]
    edge = s.glowing("edge", colour, 1)
    parts.append(s.mesh("edge", v, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(n)], edge))
    for x in parts:
        x["moves"] = True
    return parts, edge
