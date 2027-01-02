"""形の下見（材質は面の番号の色だけ）。blender -b -P render.py -- 出力フォルダ [views]"""
import math
import os
import sys
import time

import bpy
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import modelkit as mk  # noqa: E402
import design  # noqa: E402

COLORS = {
    "paint": (0.20, 0.27, 0.11, 0, 0.5), "paint_dark": (0.11, 0.155, 0.065, 0, 0.55), "accent": (0.85, 0.75, 0.55, 0, 0.5), "steel": (0.20, 0.20, 0.20, 0.8, 0.45),
    "gunmetal": (0.07, 0.075, 0.08, 0.8, 0.35), "track": (0.10, 0.09, 0.08, 0.7, 0.55), "rubber": (0.025, 0.025, 0.027, 0, 0.75), "lamp": (0.9, 0.88, 0.75, 0, 0.15),
    "amber": (0.9, 0.35, 0.03, 0, 0.2), "redlamp": (0.8, 0.04, 0.03, 0, 0.2), "ident": (0.1, 0.7, 1.0, 0, 0.3), "ident_cloth": (0.1, 0.5, 0.9, 0, 0.8),
    "optic": (0.05, 0.02, 0.12, 0.3, 0.05), "void": (0.004, 0.004, 0.004, 0, 0.9), "exhaust": (0.14, 0.07, 0.04, 0.5, 0.7), "rope": (0.25, 0.24, 0.22, 0.6, 0.5),
    "wood": (0.35, 0.20, 0.09, 0, 0.6), "redpaint": (0.45, 0.05, 0.03, 0, 0.4), "leather": (0.17, 0.08, 0.035, 0, 0.55), "canvas": (0.35, 0.31, 0.20, 0, 0.9),
    "brass": (0.6, 0.42, 0.15, 0.9, 0.3), "interior": (0.65, 0.62, 0.52, 0, 0.5), "screen": (0.05, 0.6, 0.5, 0, 0.3),
}
VIEWS = {
    # 名前: (カメラの方角（度。0 = 右の真横、正 = 前へ回る）, 仰角, 注視点, 映す幅)
    "game": (16, 6, (0.12, 0, 0.98), 3.1), "front": (52, 14, (0.10, 0, 0.92), 2.7), "rear": (-140, 18, (-0.1, 0, 0.95), 2.7), "top": (35, 58, (0, 0, 1.0), 2.6),
    "side": (0, 0, (0.2, 0, 0.98), 3.0), "face": (88, 4, (0.3, 0, 0.95), 2.2), "cupola": (30, 40, (-0.12, 0, 1.6), 1.0), "gear": (12, 2, (0.2, -0.5, 0.35), 1.2),
    "left": (180 - 20, 10, (0.1, 0, 0.95), 3.0), "well": (60, 72, (-0.12, 0, 1.3), 0.9), "crew": (24, 12, (0.0, 0, 1.15), 3.0), "crewin": (0, 0, (0.0, 0, 1.0), 2.4),
}


def setup(width, height, samples):
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = samples
    s.cycles.use_denoising = False
    s.render.resolution_x = width
    s.render.resolution_y = height
    s.view_settings.view_transform = 'Filmic'
    s.view_settings.look = 'Medium High Contrast'
    world = bpy.data.worlds.new("World")
    s.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.47, 0.55, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.55
    for (pos, energy, size, color) in (((1.8, -4.2, 4.6), 420, 2.6, (1, 0.96, 0.9)), ((-3.6, 2.6, 3.0), 260, 1.6, (0.75, 0.86, 1)), ((3.8, 2.0, 1.4), 90, 2.4, (1, 0.9, 0.8))):
        light = bpy.data.lights.new("L", 'AREA')
        light.energy, light.size, light.color = energy, size, color
        o = bpy.data.objects.new("L", light)
        o.location = pos
        o.rotation_euler = (Vector((0, 0, 0.8)) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        s.collection.objects.link(o)
    ground = bpy.data.meshes.new("G")
    ground.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)])
    go = bpy.data.objects.new("G", ground)
    s.collection.objects.link(go)
    m = bpy.data.materials.new("G")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.32, 0.33, 0.35, 1)
    ground.materials.append(m)


def shoot(name, view, folder):
    az, el, target, width = view
    s = bpy.context.scene
    cam = bpy.data.cameras.new("C")
    cam.lens = 85
    cam.sensor_width = 36
    d = width / (36 / 85)
    a, e = math.radians(-90 + az), math.radians(el)
    pos = Vector(target) + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * d
    o = bpy.data.objects.new("C", cam)
    o.location = pos
    o.rotation_euler = (Vector(target) - pos).to_track_quat('-Z', 'Y').to_euler()
    s.collection.objects.link(o)
    s.camera = o
    s.render.filepath = os.path.join(folder, name + ".png")
    bpy.ops.render.render(write_still=True)


def flat_materials(kit, obj):
    for name in kit.mats:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        c = COLORS[name]
        b.inputs["Base Color"].default_value = (*c[:3], 1)
        b.inputs["Metallic"].default_value = c[3]
        b.inputs["Roughness"].default_value = c[4]
        if name in ("lamp", "ident", "screen", "amber", "redlamp"):
            b.inputs["Emission Color"].default_value = (*c[:3], 1)
            b.inputs["Emission Strength"].default_value = 1.2
        obj.data.materials.append(m)
    import numpy as np
    mi = np.empty(len(obj.data.polygons), np.int32)
    obj.data.attributes["mi"].data.foreach_get("value", mi)
    obj.data.polygons.foreach_set("material_index", mi)


def mannequin(pose):
    """人が収まるかを確かめるための、身長 1.5m の簡単な人形（書き出さない）。"""
    hx = design.HATCH_CENTER[0]
    mat = bpy.data.materials.new("Dummy")
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.75, 0.55, 0.45, 1)
    def limb(a, b, r):
        import bmesh
        bm = mk.merge(mk.cyl(a, b, r, 16), mk.lathe([(0, -r)] + [(r * math.sin(math.radians(k * 20)), -r * math.cos(math.radians(k * 20))) for k in range(1, 9)] + [(0, r)], a, (0, 0, 1), 16),
                      mk.lathe([(0, -r)] + [(r * math.sin(math.radians(k * 20)), -r * math.cos(math.radians(k * 20))) for k in range(1, 9)] + [(0, r)], b, (0, 0, 1), 16))
        me = bpy.data.meshes.new("D")
        bm.to_mesh(me)
        o = bpy.data.objects.new("D", me)
        me.materials.append(mat)
        bpy.context.scene.collection.objects.link(o)
    if pose == "sit":
        hip = Vector((hx - 0.06, 0, 0.70))
    else:
        hip = Vector((hx + 0.0, 0, 0.612 + 0.76))
    chest = hip + Vector((0, 0, 0.36))
    neck = chest + Vector((0, 0, 0.10))
    limb(hip, chest, 0.105)
    limb(neck + Vector((0, 0, 0.12)), neck + Vector((0, 0, 0.15)), 0.092)
    limb(chest, neck + Vector((0, 0, 0.06)), 0.045)
    for s in (-1, 1):
        shoulder = chest + Vector((0, s * 0.145, 0.03))
        if pose == "sit":
            knee = hip + Vector((0.36, s * 0.07, 0.03))
            foot = knee + Vector((0.12, 0, -0.38))
            hand = Vector((hx + 0.165, s * 0.105, 0.88))
            limb(shoulder, shoulder + Vector((0.04, s * 0.03, -0.22)), 0.036)
            limb(shoulder + Vector((0.04, s * 0.03, -0.22)), hand, 0.030)
        else:
            knee = hip + Vector((0.02, s * 0.06, -0.36))
            foot = knee + Vector((-0.02, 0, -0.36))
            limb(shoulder, shoulder + Vector((0.06, s * 0.06, -0.20)), 0.036)
            limb(shoulder + Vector((0.06, s * 0.06, -0.20)), Vector((hx + 0.22, s * 0.16, 1.70)), 0.030)
        limb(hip + Vector((0, s * 0.06, 0)), knee, 0.058)
        limb(knee, foot, 0.043)


def clip_right(obj):
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, -0.001, 0), plane_no=(0, -1, 0), clear_outer=True)
    bm.to_mesh(obj.data)
    bm.free()


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    folder = argv[0]
    views = argv[1].split(",") if len(argv) > 1 else ["game", "front", "rear"]
    size = int(argv[2]) if len(argv) > 2 else 760
    samples = int(argv[3]) if len(argv) > 3 else 40
    open_hatch = float(argv[4]) if len(argv) > 4 else 0
    os.makedirs(folder, exist_ok=True)
    t = time.time()
    mk.reset()
    kit = mk.Kit()
    path = design.build(kit)
    print("PARTS", len(kit.parts), "TRIS", kit.triangles(), "PITCH", round(path.pitch, 4), "LENGTH", round(path.length, 3), "TIME", round(time.time() - t, 1), flush=True)
    by = {}
    for p in kit.parts:
        if getattr(p, "hidden", False):
            continue
        by[p.node] = by.get(p.node, 0) + int((p.poly_total - 2).sum())
    print("NODES", by, flush=True)
    if os.environ.get("TRIS"):
        names = {}
        for p in kit.parts:
            if not getattr(p, "hidden", False):
                key = p.name.split("_")[0]
                names[key] = names.get(key, 0) + int((p.poly_total - 2).sum())
        print("BY PART", sorted(names.items(), key=lambda t: -t[1])[:40], flush=True)
    setup(size, int(size * 0.78), samples)
    for node in by:
        parts = [p for p in kit.parts if p.node == node and not getattr(p, "hidden", False)]
        obj = kit.to_object(parts, node, uv=False)
        flat_materials(kit, obj)
        if node == "Hatch" and open_hatch:
            h = Vector(design.HATCH_HINGE)
            obj.matrix_world = Matrix.Translation(h) @ Matrix.Rotation(-math.radians(open_hatch), 4, 'Y') @ Matrix.Translation(-h)
    pose = os.environ.get("CREW")
    if pose:
        mannequin(pose)
        if pose == "sit":
            # 座った姿を見るために、右の外側を外す。
            for o in list(bpy.data.objects):
                if o.name in ("Body", "Turret", "Gear_R", "Hatch"):
                    clip_right(o)
    for v in views:
        t = time.time()
        shoot(v, VIEWS[v], folder)
        print("SHOT", v, round(time.time() - t, 1), flush=True)
