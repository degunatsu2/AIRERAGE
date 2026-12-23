"""形だけの下見（絵を焼く前）。blender 4.5 で動かす。
blender -b -noaudio -P preview.py -- 出力の頭 標本数 大きさ 見る向き…"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "..", "characters"))
import design  # noqa: E402
import modelkit as mk  # noqa: E402

VIEWS = {"front": ((0, -1, 0), (1, 0, -1), 96), "back": ((0, 1, 0), (1, 0, -1), 96), "right": ((1, 0, 0), (1, 0, -1), 96), "quarter": ((-0.62, -1, 0.36), (1, 0, -1), 100),
         "quarter2": ((0.8, -1, 0.3), (1, 0, -1), 100), "backq": ((0.7, 1, 0.35), (1, 0, -1), 100), "core": ((-0.25, -1, 0.2), (-2.2, 0, -9.8), 42),
         "gate": ((0.5, -1, 0.15), (26, 0, 4), 48), "mount": ((-0.4, 1, 0.3), (-2.2, 0, -9.8), 42), "top": ((-0.2, -0.7, 1), (1, 0, 0), 90)}
LOOK = {"light": ((0.60, 0.61, 0.63), 1.0, 0.30), "dark": ((0.055, 0.060, 0.068), 0.9, 0.38), "rubber": ((0.03, 0.03, 0.032), 0.0, 0.7), "accent": ((0.0, 0.38, 0.55), 0.2, 0.3),
        "core": ((0.0, 0.5, 0.7), 0.0, 0.15), "engrave": ((0.012, 0.013, 0.015), 0.0, 0.6), "glass": ((1, 1, 1), 0.0, 0.0)}


def materials(kit):
    out = []
    for name in kit.mats:
        color, metal, rough = LOOK[name]
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*color, 1)
        b.inputs["Metallic"].default_value = metal
        b.inputs["Roughness"].default_value = rough
        if name in ("core", "accent"):
            b.inputs["Emission Color"].default_value = (0.02, 0.7, 1.0, 1)
            b.inputs["Emission Strength"].default_value = 0.9 if name == "core" else 0.3
        if name == "glass":
            b.inputs["Transmission Weight"].default_value = 1.0
            b.inputs["IOR"].default_value = 1.25
        out.append(m)
    return out


def studio(hdri, samples, strength=0.9):
    s = bpy.context.scene
    s.render.engine = 'CYCLES'
    s.cycles.samples = samples
    s.cycles.use_denoising = True
    s.cycles.max_bounces = 8
    s.view_settings.view_transform = 'AgX'
    s.view_settings.look = 'AgX - Medium High Contrast'
    w = bpy.data.worlds.new("Studio")
    s.world = w
    w.use_nodes = True
    nt = w.node_tree
    env = nt.nodes.new("ShaderNodeTexEnvironment")
    env.image = bpy.data.images.load(hdri)
    bg = nt.nodes["Background"]
    nt.links.new(env.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength
    # 背景は無地の灰色（映り込みだけに HDRI を使う）。
    path = nt.nodes.new("ShaderNodeLightPath")
    flat = nt.nodes.new("ShaderNodeBackground")
    flat.inputs[0].default_value = (0.36, 0.38, 0.41, 1)
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(path.outputs["Is Camera Ray"], mix.inputs[0])
    nt.links.new(bg.outputs[0], mix.inputs[1])
    nt.links.new(flat.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["World Output"].inputs[0])
    cam = bpy.data.cameras.new("Camera")
    cam.type = 'ORTHO'
    cam.clip_end = 5000
    o = bpy.data.objects.new("Camera", cam)
    s.collection.objects.link(o)
    s.camera = o
    return o


def aim(cam, view):
    d, at, scale = VIEWS[view]
    d = Vector(d).normalized()
    cam.location = Vector(at) + d * 400
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    cam.data.ortho_scale = scale


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    head, samples, size, hdri, views = argv[0], int(argv[1]), int(argv[2]), argv[3], argv[4:]
    mk.reset()
    kit = design.build(mk.Kit())
    print("三角形", kit.triangles(), {n: int(sum((p.poly_total - 2).sum() for p in kit.parts if p.node == n)) for n in kit.nodes}, flush=True)
    mats = materials(kit)
    for node in kit.nodes:
        parts = [p for p in kit.parts if p.node == node]
        obj = kit.to_object(parts, node, uv=False)
        for m in mats:
            obj.data.materials.append(m)
        import numpy as np
        obj.data.polygons.foreach_set("material_index", np.concatenate([p.mi for p in parts]).astype(np.int32))
    lo = np.min([p.co.min(0) for p in kit.parts], 0)
    hi = np.max([p.co.max(0) for p in kit.parts], 0)
    print("外形", (hi - lo).round(1), lo.round(1), hi.round(1), flush=True)
    cam = studio(hdri, samples)
    s = bpy.context.scene
    s.render.resolution_x = s.render.resolution_y = size
    for v in views:
        aim(cam, v)
        s.render.filepath = f"{head}_{v}.png"
        bpy.ops.render.render(write_still=True)
