"""形の下見。blender -b -noaudio -P render.py -- 出力フォルダ 見る物 [見る向き,…] [大きさ] [細かさ] [作業フォルダ]

見る物: shells・mine・heli。作業フォルダ（bake.py の出力）と、その中の絵（paint.py の出力）を渡すと、絵を貼って見る。
見る向きは「方角/仰角/x/y/z/映す幅」でも書ける（方角 0 = 右の真横、正 = 前へ回る）。影絵を撮るときは SILHOUETTE=1。
"""
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import design  # noqa: E402
import modelkit as mk  # noqa: E402

COLORS = {
    "paint": (0.20, 0.27, 0.11, 0, 0.5), "paint_dark": (0.11, 0.155, 0.065, 0, 0.55), "accent": (0.85, 0.75, 0.55, 0, 0.5), "steel": (0.20, 0.20, 0.20, 0.8, 0.45),
    "gunmetal": (0.07, 0.075, 0.08, 0.8, 0.35), "rubber": (0.025, 0.025, 0.027, 0, 0.75), "lamp": (0.9, 0.88, 0.75, 0, 0.15), "redlamp": (0.8, 0.04, 0.03, 0, 0.2),
    "greenlamp": (0.03, 0.8, 0.2, 0, 0.2), "deadlamp": (0.16, 0.01, 0.01, 0, 0.15), "ident": (0.1, 0.7, 1.0, 0, 0.3), "optic": (0.05, 0.02, 0.12, 0.3, 0.05),
    "void": (0.004, 0.004, 0.004, 0, 0.9), "exhaust": (0.14, 0.07, 0.04, 0.5, 0.7), "redpaint": (0.45, 0.05, 0.03, 0, 0.4), "brass": (0.6, 0.42, 0.15, 0.9, 0.3),
    "screen": (0.05, 0.6, 0.5, 0, 0.3), "copper": (0.55, 0.24, 0.10, 0.9, 0.35), "shellsteel": (0.055, 0.062, 0.055, 0.2, 0.45), "tracer": (1.0, 0.45, 0.10, 0, 0.3),
    "glass": (0.035, 0.06, 0.075, 0.2, 0.06), "screenmesh": (0.10, 0.10, 0.10, 0.7, 0.5), "amberpaint": (0.75, 0.30, 0.02, 0, 0.45), "hazard": (0.75, 0.52, 0.05, 0, 0.45),
    "webbing": (0.42, 0.34, 0.16, 0, 0.9), "blade": (0.045, 0.05, 0.045, 0, 0.6),
}
GLOW = ("lamp", "redlamp", "greenlamp", "tracer", "screen", "ident")
VIEWS = {
    "shells": {"pair": "22/12/1.0/-6/0/3.4", "shell": "28/10/0.03/-6/0/1.35", "shellback": "-38/12/0/-6/0/1.35", "flak": "28/10/2.03/-6/0/1.35", "flakback": "-38/12/2/-6/0/1.35"},
    "mine": {"mine": "24/26/4/-6/0.02/0.95", "minelow": "10/4/4/-6/0.02/0.95", "minetop": "30/70/4/-6/0/0.95", "minegame": "6/8/4/-6/0.02/0.95"},
    "heli": {"side": "0/0/0.0/0/1.45/7.6", "game": "18/6/0/0/1.45/7.8", "front": "58/10/0/0/1.5/7.0", "rear": "-132/16/0/0/1.7/7.0", "top": "30/56/0/0/2.2/7.4", "below": "24/-22/0/0/1.3/7.2",
             "nose": "42/8/1.6/0/1.95/3.0", "tail": "-40/8/-1.5/0/2.5/3.4", "hub": "24/24/1.78/0/3.1/1.7", "belly": "22/-10/0/0/0.8/3.2", "sidefront": "0/0/1.2/0/2.1/3.0", "siderear": "0/0/-1.4/0/2.3/3.0"},
}


def setup(width, height, samples, center):
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = samples
    s.cycles.use_denoising = False
    s.render.resolution_x, s.render.resolution_y = width, height
    if os.environ.get("SILHOUETTE"):
        s.render.film_transparent = True
    s.view_settings.view_transform = 'Filmic'
    s.view_settings.look = 'Medium High Contrast'
    world = bpy.data.worlds.new("World")
    s.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.47, 0.55, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.75
    for (rot, energy, color) in (((48, 0, 28), 3.2, (1, 0.96, 0.9)), ((60, 0, -140), 1.1, (0.75, 0.86, 1)), ((140, 0, 40), 0.5, (1, 0.9, 0.8))):
        light = bpy.data.lights.new("L", 'SUN')
        light.energy, light.color, light.angle = energy, color, 0.15
        o = bpy.data.objects.new("L", light)
        o.rotation_euler = [math.radians(v) for v in rot]
        s.collection.objects.link(o)


def shoot(name, view, folder):
    az, el, x, y, z, width = (float(v) for v in view.split("/"))
    s = bpy.context.scene
    cam = bpy.data.cameras.new("C")
    cam.lens, cam.sensor_width = 85, 36
    d = width / (36 / 85)
    a, e = math.radians(-90 + az), math.radians(el)
    target = Vector((x, y, z))
    pos = target + Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))) * d
    o = bpy.data.objects.new("C", cam)
    o.location = pos
    o.rotation_euler = (target - pos).to_track_quat('-Z', 'Y').to_euler()
    s.collection.objects.link(o)
    s.camera = o
    s.render.filepath = os.path.join(folder, name + ".png")
    bpy.ops.render.render(write_still=True)


def flat(kit, obj):
    for name in kit.mats:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        c = COLORS[name]
        b.inputs["Base Color"].default_value = (*c[:3], 1)
        b.inputs["Metallic"].default_value = c[3]
        b.inputs["Roughness"].default_value = c[4]
        if name in GLOW:
            b.inputs["Emission Color"].default_value = (*c[:3], 1)
            b.inputs["Emission Strength"].default_value = 1.2
        obj.data.materials.append(m)
    mi = np.empty(len(obj.data.polygons), np.int32)
    obj.data.attributes["mi"].data.foreach_get("value", mi)
    obj.data.polygons.foreach_set("material_index", mi)


def painted(work):
    """ゲームと同じ 4 枚の絵を貼った材質（色の合わせ方は CharacterLit.shader と同じ）。"""
    m = bpy.data.materials.new("Painted")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]

    def image(name, data):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(work, f"JuggernautArms_{name}.png"))
        n.image.colorspace_settings.name = 'Non-Color' if data else 'sRGB'
        n.image.alpha_mode = 'CHANNEL_PACKED'
        return n
    base, paint, mask, bump = image("Base", False), image("Paint", True), image("Mask", True), image("Normal", True)

    def node(kind, op, *inputs):
        n = nt.nodes.new(kind)
        n.operation = op
        for i, v in enumerate(inputs):
            if hasattr(v, "links"):
                nt.links.new(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        return n.outputs[0]
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(paint.outputs[0], sep.inputs[0])
    weights = [sep.outputs[0], sep.outputs[1], sep.outputs[2], paint.outputs[1]]
    lin = lambda c: tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)
    colors = [lin(c) for c in ((0.37, 0.47, 0.23), (0.22, 0.29, 0.155), (0.94, 0.88, 0.70), (0.25, 0.75, 1.0))]
    total = None
    tint = None
    for w, c in zip(weights, colors):
        part = node("ShaderNodeVectorMath", 'SCALE', tuple(v * 2 for v in c))
        nt.links.new(w, part.node.inputs["Scale"])
        tint = part if tint is None else node("ShaderNodeVectorMath", 'ADD', tint, part)
        total = w if total is None else node("ShaderNodeMath", 'ADD', total, w)
    rest = node("ShaderNodeMath", 'SUBTRACT', 1.0, total)
    rest.node.use_clamp = True
    tint = node("ShaderNodeVectorMath", 'ADD', tint, rest)
    color = node("ShaderNodeVectorMath", 'MULTIPLY', base.outputs[0], tint)
    ms = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(mask.outputs[0], ms.inputs[0])
    shade = node("ShaderNodeVectorMath", 'SCALE', color)
    nt.links.new(node("ShaderNodeMath", 'MULTIPLY_ADD', ms.outputs[1], 0.45, 0.55), shade.node.inputs["Scale"])
    nt.links.new(shade, b.inputs["Base Color"])
    nt.links.new(ms.outputs[0], b.inputs["Metallic"])
    nt.links.new(node("ShaderNodeMath", 'SUBTRACT', 1.0, mask.outputs[1]), b.inputs["Roughness"])
    nt.links.new(color, b.inputs["Emission Color"])
    nt.links.new(node("ShaderNodeMath", 'MULTIPLY', ms.outputs[2], 1.6), b.inputs["Emission Strength"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(bump.outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    return m


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    folder, what = argv[0], argv[1]
    views = argv[2].split(",") if len(argv) > 2 and argv[2] != "-" else list(VIEWS[what])
    size = int(argv[3]) if len(argv) > 3 else 900
    samples = int(argv[4]) if len(argv) > 4 else 24
    work = argv[5] if len(argv) > 5 else None
    os.makedirs(folder, exist_ok=True)
    t = time.time()
    mk.reset()
    kit = mk.Kit()
    if work:
        import pickle
        design.build(kit)
        with open(os.path.join(work, "kit.pickle"), "rb") as f:
            for p, (name, uv) in zip(kit.parts, pickle.load(f)["parts"]):
                assert p.name == name
                p.uv = uv
    else:
        design.build(kit, {what})
    nodes = {"shells": ("Shell", "Flak"), "mine": ("Mine", "MineLeg", "Lamp"), "heli": ("Heli", "RotorFront", "RotorRear", "Frame", "StrapUp", "StrapLow")}[what]
    skip = tuple(v for v in os.environ.get("SKIP", "").split(",") if v)           # 名前がこれで始まる部品を外す（影絵を比べるとき）
    kit.parts = [p for p in kit.parts if not (skip and p.name.startswith(skip))]
    by = {}
    for p in kit.parts:
        if p.node in nodes:
            by[p.node] = by.get(p.node, 0) + int((p.poly_total - 2).sum())
    print("PARTS", len(kit.parts), "TRIS", sum(by.values()), by, "TIME", round(time.time() - t, 1), flush=True)
    if os.environ.get("TRIS"):
        names = {}
        for p in kit.parts:
            key = p.name.split("_")[0].rstrip("0123456789-")
            names[key] = names.get(key, 0) + int((p.poly_total - 2).sum())
        print("BY PART", sorted(names.items(), key=lambda v: -v[1])[:24], flush=True)
    setup(size, int(size * 0.66), samples, None)
    mat = painted(work) if work else None
    for node in by:
        parts = [p for p in kit.parts if p.node == node]
        copies = [Matrix.Identity(4)]
        if node == "MineLeg":
            o = Vector(design.PLACE["Mine"])
            copies = [Matrix.Translation(o) @ design.rot_z(90 * k) @ Matrix.Translation(-o) for k in range(4)]
        if node.startswith("Strap"):
            # 試合の中（CarrierHelicopterView）と同じつなぎ方で 4 本置く。
            o, up = Vector(design.PLACE[node]), node == "StrapUp"
            copies = []
            for sx in (1, -1):
                for sy in (1, -1):
                    c = Vector((sx * design.FRAME[0], sy * design.FRAME[1], design.FRAME[2]))
                    a = Vector((sx * design.HOOK[0], 0, design.HOOK[1])) if up else c + Vector((0, 0, -0.10))
                    lug = design.LUG_FRONT if sx > 0 else design.LUG_REAR
                    b = c + Vector((0, 0, 0.10)) if up else Vector((lug[0], sy * lug[1], lug[2]))
                    d = b - a
                    copies.append(Matrix.Translation(a) @ mk.frame(d).to_4x4() @ Matrix.Diagonal((1, 1, d.length / (design.UP_LENGTH if up else design.LOW_LENGTH), 1)) @ Matrix.Translation(-o))
        for m in copies:
            obj = kit.to_object(parts, node, uv=bool(work))
            if mat:
                obj.data.materials.append(mat)
            else:
                flat(kit, obj)
            obj.matrix_world = m
    for v in views:
        t = time.time()
        shoot(v if "/" not in v else "view_" + v.replace("/", "_"), VIEWS[what].get(v, v), folder)
        print("SHOT", v, round(time.time() - t, 1), flush=True)
