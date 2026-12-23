"""形の案 3 つのブロックアウト（docs/25）。正面・側面・斜め前と輪郭を撮る。
blender -b -noaudio -P blockout.py -- 出力フォルダ [標本数]
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "..", "characters"))
import modelkit as mk  # noqa: E402
import shape as sh  # noqa: E402

COLORS = {"dark": (0.09, 0.10, 0.115), "light": (0.55, 0.57, 0.6), "core": (0.02, 0.5, 0.7), "accent": (0.02, 0.42, 0.6)}


def put(bm, mat, x, name):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location.x = x
    for p in mesh.polygons:
        p.use_smooth = True
    mod = obj.modifiers.new("B", 'BEVEL')
    mod.width, mod.segments, mod.limit_method, mod.angle_limit = 0.7, 2, 'ANGLE', math.radians(35)
    obj.modifiers.new("W", 'WEIGHTED_NORMAL').keep_sharp = True
    m = bpy.data.materials.get(mat) or bpy.data.materials.new(mat)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*COLORS[mat], 1)
    b.inputs["Roughness"].default_value = 0.42
    b.inputs["Metallic"].default_value = 0.0 if mat in ("core", "accent") else 0.6
    if mat == "core":
        b.inputs["Emission Color"].default_value = (0.05, 0.8, 1, 1)
        b.inputs["Emission Strength"].default_value = 1.5
    mesh.materials.append(m)
    return obj


def core(x, cx, cz, r, front=-10.5):
    put(mk.lathe([(r, 8), (r, front + 3), (r - 1.6, front + 1.2), (r - 1.6, front)], (cx, 0, cz), (0, 1, 0), 48), "dark", x, "Housing")
    put(mk.lathe([(r - 2.2, front - 0.8), (r - 2.2, front + 1), (r - 5.5, front + 1), (r - 5.5, front - 0.8)], (cx, 0, cz), (0, 1, 0), 48, closed=True), "light", x, "Bezel")
    put(mk.lathe([(r - 1.2, front + 0.3), (r - 1.2, front + 1.4), (r - 2.4, front + 1.4), (r - 2.4, front + 0.3)], (cx, 0, cz), (0, 1, 0), 48, closed=True), "accent", x, "Ring")
    k = r - 6.5
    put(mk.convex([(cx + a * k * 0.62, front + 1.4, cz) for a in (-1, 1)] + [(cx, front + 1.4, cz + a * k) for a in (-1, 1)] + [(cx, front - 1.2, cz + a * k * 0.45) for a in (-1, 1)]), "core", x, "Gem")


def gate(x, a, b, r=3.3, sleeve=4.5):
    a, b = Vector((a[0], 0, a[1])), Vector((b[0], 0, b[1]))
    put(mk.cyl(a, b, r, 20), "light", x, "Gate")
    put(mk.cyl(a.lerp(b, 0.28), a.lerp(b, 0.72), sleeve, 24), "dark", x, "Sleeve")
    put(mk.cyl(a.lerp(b, 0.75), a.lerp(b, 0.80), sleeve - 0.6, 24), "accent", x, "Band")
    put(mk.cyl(a + Vector((0, -5.6, 0)), a + Vector((0, 5.6, 0)), 3.0, 20), "light", x, "Pin")


def concept_a(x):
    """A: 偏心 D 形の環の中に、核を抱える。"""
    pts = [(25.5, -13, 4.2), (21, -27, 4.4), (8, -36, 4.2), (-9, -36.5, 4.2), (-22.5, -27, 4.4), (-27, -9, 4.6), (-27, 12, 4.4), (-22, 28, 4.0), (-7, 37.5, 3.8), (11, 37, 3.6), (24, 28, 3.4), (28, 20, 3.0)]
    put(sh.sweep(sh.curve(pts, 2.0), sh.round_section(5.0, 1.8)), "light", x, "Frame")
    core(x, 0, -8, 19)
    put(mk.box((-21, 0, -8), (10, 9, 13)), "dark", x, "Bridge")
    put(mk.box((3, 0, -30), (12, 9, 8)), "dark", x, "Foot")
    gate(x, (25.5, -12), (28.3, 21))


def concept_b(x):
    """B: 左右対称のあご 2 つで支柱をはさむ。"""
    for s in (-1, 1):
        pts = [(s * 12, -33, 4.0), (s * 23, -20, 4.8), (s * 28, 0, 4.8), (s * 26, 20, 4.4), (s * 15, 33, 3.6), (s * 9, 35.5, 3.0)]
        put(sh.sweep(sh.curve(pts, 2.0), sh.round_section(5.0, 1.8)), "light", x, "Jaw")
    core(x, 0, -17, 20)
    put(mk.box((0, 0, 37), (22, 7, 7)), "dark", x, "Latch")
    put(mk.box((0, -4.0, 37), (10, 1.4, 3)), "accent", x, "LatchMark")
    for s in (-1, 1):
        put(mk.cyl((s * 21, -5.8, 26), (s * 21, 5.8, 26), 3, 20), "dark", x, "Pin")


def concept_c(x):
    """C: 核の箱から伸びる 1 本のかぎ（？の形）と、針金の門。"""
    pts = [(-10, -28, 4.6), (-22, -18, 5.0), (-27, 0, 4.8), (-25, 20, 4.4), (-12, 35, 4.0), (6, 37.5, 3.8), (21, 30, 3.6), (27, 17, 3.2), (25.5, 9, 2.6), (28, 4, 2.0)]
    put(sh.sweep(sh.curve(pts, 2.0), sh.round_section(5.0, 1.8)), "light", x, "Hook")
    put(mk.extrude(mk.rounded(44, 42, 13, 6, 5, -18), 'y', -7.5, 8), "dark", x, "Case")
    core(x, 5, -18, 17.5, -11)
    put(mk.tube([(24, 0, 0), (17, 0, 12), (19, 0, 22), (22, 0, 25)], 1.1, 10, smooth_steps=5), "light", x, "Wire")


def scene(samples):
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.render.film_transparent = False
    s.view_settings.view_transform = 'AgX' if 'AgX' in s.view_settings.bl_rna.properties['view_transform'].enum_items else 'Filmic'
    w = bpy.data.worlds.new("W")
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.62, 0.64, 0.67, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    for loc, size, power in (((-120, -160, 160), 90, 900000), ((170, -120, 60), 60, 420000), ((0, 160, 120), 90, 500000)):
        light = bpy.data.lights.new("L", 'AREA')
        light.size, light.energy = size, power
        o = bpy.data.objects.new("L", light)
        o.location = loc
        o.rotation_euler = (-Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        s.collection.objects.link(o)
    cam = bpy.data.cameras.new("C")
    cam.type = 'ORTHO'
    cam.clip_end = 5000
    o = bpy.data.objects.new("C", cam)
    s.collection.objects.link(o)
    s.camera = o
    return s, o


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    out, samples = argv[0], int(argv[1]) if len(argv) > 1 else 24
    os.makedirs(out, exist_ok=True)
    mk.reset()
    s, cam = scene(samples)
    for i, f in enumerate((concept_a, concept_b, concept_c)):
        f((i - 1) * 400)
    s.render.resolution_x = s.render.resolution_y = 560
    for i, tag in enumerate("ABC"):
        at = Vector(((i - 1) * 400, 0, 0))
        for view, d in (("front", (0, -1, 0)), ("side", (1, 0, 0)), ("quarter", (-0.62, -1, 0.42)), ("back", (0.6, 1, 0.3))):
            d = Vector(d).normalized()
            cam.location = at + d * 300
            cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
            cam.data.ortho_scale = 102
            s.render.filepath = os.path.join(out, f"{tag}_{view}.png")
            bpy.ops.render.render(write_still=True)
