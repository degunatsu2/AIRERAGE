"""絵を貼った見た目の下見（Cycles）。blender -b -P look.py -- 作業フォルダ 絵のフォルダ 出力フォルダ views [幅] [標本] [ハッチの角度]"""
import math
import os
import pickle
import sys
import time

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import design  # noqa: E402
import modelkit as mk  # noqa: E402
import paint  # noqa: E402
import render  # noqa: E402

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    work, textures, folder, views = argv[0], argv[1], argv[2], argv[3].split(",")
    size = int(argv[4]) if len(argv) > 4 else 900
    samples = int(argv[5]) if len(argv) > 5 else 24
    hatch = float(argv[6]) if len(argv) > 6 else 0
    os.makedirs(folder, exist_ok=True)
    mk.reset()
    kit = mk.Kit()
    design.build(kit)
    with open(os.path.join(work, "kit.pickle"), "rb") as f:
        stored = pickle.load(f)
    for p, (name, uv) in zip(kit.parts, stored["parts"]):
        assert p.name == name
        p.uv = uv
    render.setup(size, int(size * 0.78), samples)
    m = bpy.data.materials.new("Tank")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]

    def image(name, srgb):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(textures, name))
        n.image.alpha_mode = 'CHANNEL_PACKED'
        n.image.colorspace_settings.name = 'sRGB' if srgb else 'Non-Color'
        return n

    def math_node(op, a, c, clamp=False):
        n = nt.nodes.new("ShaderNodeMath")
        n.operation = op
        n.use_clamp = clamp
        for i, v in enumerate((a, c)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                nt.links.new(v, n.inputs[i])
        return n.outputs[0]
    base, pmap, mask, normal = image("Juggernaut_Base.png", True), image("Juggernaut_Paint.png", False), image("Juggernaut_Mask.png", False), image("Juggernaut_Normal.png", False)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(pmap.outputs["Color"], sep.inputs[0])
    weights = [sep.outputs[0], sep.outputs[1], sep.outputs[2], pmap.outputs["Alpha"]]
    # 色 = 絵 × ((1 - 重みの和) + Σ 重み × 塗装の色 × 2)
    total = math_node('ADD', math_node('ADD', weights[0], weights[1]), math_node('ADD', weights[2], weights[3]))
    rest = math_node('SUBTRACT', 1.0, total, True)
    acc = nt.nodes.new("ShaderNodeCombineColor")
    for i in range(3):
        nt.links.new(rest, acc.inputs[i])
    acc = acc.outputs[0]
    for w, c in zip(weights, (paint.PAINT_MAIN, paint.PAINT_SUB, paint.PAINT_MARK, paint.IDENT)):
        lin = [float(v) * 2 for v in paint.linear(c)]
        s = nt.nodes.new("ShaderNodeVectorMath")
        s.operation = 'SCALE'
        s.inputs[0].default_value = lin
        nt.links.new(w, s.inputs["Scale"])
        a = nt.nodes.new("ShaderNodeVectorMath")
        a.operation = 'ADD'
        nt.links.new(acc, a.inputs[0])
        nt.links.new(s.outputs[0], a.inputs[1])
        acc = a.outputs[0]
    mul = nt.nodes.new("ShaderNodeVectorMath")
    mul.operation = 'MULTIPLY'
    nt.links.new(base.outputs["Color"], mul.inputs[0])
    nt.links.new(acc, mul.inputs[1])
    ms = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(mask.outputs["Color"], ms.inputs[0])
    occluded = nt.nodes.new("ShaderNodeVectorMath")
    occluded.operation = 'SCALE'
    nt.links.new(mul.outputs[0], occluded.inputs[0])
    nt.links.new(math_node('ADD', math_node('MULTIPLY', ms.outputs[1], 0.5), 0.5), occluded.inputs["Scale"])
    nt.links.new(occluded.outputs[0], b.inputs["Base Color"])
    nt.links.new(ms.outputs[0], b.inputs["Metallic"])
    nt.links.new(math_node('SUBTRACT', 1.0, mask.outputs["Alpha"]), b.inputs["Roughness"])
    nt.links.new(mul.outputs[0], b.inputs["Emission Color"])
    nt.links.new(math_node('MULTIPLY', ms.outputs[2], 2.5), b.inputs["Emission Strength"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nm.uv_map = "UVMap"
    nt.links.new(normal.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], b.inputs["Normal"])
    for node in {p.node for p in kit.parts}:
        obj = kit.to_object([p for p in kit.parts if p.node == node and not getattr(p, "hidden", False)], node)
        obj.data.materials.append(m)
        if node == "Hatch" and hatch:
            h = Vector(design.HATCH_HINGE)
            obj.matrix_world = Matrix.Translation(h) @ Matrix.Rotation(-math.radians(hatch), 4, 'Y') @ Matrix.Translation(-h)
    for v in views:
        t = time.time()
        render.shoot(v, render.VIEWS[v], folder)
        print("SHOT", v, round(time.time() - t, 1), flush=True)
