"""絵を貼った Blender のファイルを組み立てる（docs/25）。Blender 4.5 で動かす。
blender -b -noaudio --python-exit-code 1 -P assemble.py -- 作業フォルダ 絵のフォルダ 出力の.blend

- 部品は名前（SH_*）ごとに 1 つ。全部 StockHolder（空の親）の子。単位は mm（1 目盛り = 1 mm）。
- 共鳴の色は、ノードのまとまり「SH_ResonanceColor」の中の色 1 つ。核・差し色・井戸の光が全部変わる。
- 門は、StockHolder の「gate_open」（0〜1）で開く。
"""
import math
import os
import pickle
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "..", "characters"))
import design  # noqa: E402
import modelkit as mk  # noqa: E402

RESONANCE = (0.0, 0.40, 0.80)


def collection(name, parent=None):
    c = bpy.data.collections.new(name)
    (parent or bpy.context.scene.collection).children.link(c)
    return c


def move(obj, target):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    target.objects.link(obj)


def images(folder):
    out = {}
    for name in ("SH_BaseColor", "SH_ORM", "SH_Normal", "SH_Glow"):
        im = bpy.data.images.load(os.path.join(folder, name + ".png"))
        im.name = name
        if name != "SH_BaseColor":
            im.colorspace_settings.name = 'Non-Color'
        im.pack()
        out[name] = im
    return out


def resonance_group():
    g = bpy.data.node_groups.new("SH_ResonanceColor", 'ShaderNodeTree')
    g.interface.new_socket("Color", in_out='OUTPUT', socket_type='NodeSocketColor')
    rgb = g.nodes.new("ShaderNodeRGB")
    rgb.name = rgb.label = "Resonance"
    rgb.outputs[0].default_value = (*RESONANCE, 1)
    o = g.nodes.new("NodeGroupOutput")
    o.location = (220, 0)
    g.links.new(rgb.outputs[0], o.inputs[0])
    return g


def material(name, tex, group, kind):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]

    def image(key, y):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = tex[key]
        n.location = (-900, y)
        return n
    if kind == "engraving":
        # 焼き付けた黒。
        b.inputs["Base Color"].default_value = (0.012, 0.012, 0.014, 1)
        b.inputs["Roughness"].default_value = 0.55
        m.diffuse_color = (0.02, 0.02, 0.02, 1)
        return m
    if kind == "glass":
        b.inputs["Base Color"].default_value = (0.94, 0.97, 1, 1)
        b.inputs["Roughness"].default_value = 0.02
        b.inputs["IOR"].default_value = 1.32
        b.inputs["Transmission Weight"].default_value = 1.0
        b.inputs["Coat Weight"].default_value = 0.4
        m.surface_render_method = 'DITHERED'
        m.use_raytrace_refraction = True
        m.diffuse_color = (0.7, 0.9, 1, 0.25)
        return m
    base, orm, normal = image("SH_BaseColor", 400), image("SH_ORM", 80), image("SH_Normal", -520)
    split = nt.nodes.new("ShaderNodeSeparateColor")
    split.location = (-600, 80)
    nt.links.new(orm.outputs[0], split.inputs[0])
    nt.links.new(split.outputs[1], b.inputs["Roughness"])
    nt.links.new(split.outputs[2], b.inputs["Metallic"])
    bump = nt.nodes.new("ShaderNodeNormalMap")
    bump.location = (-600, -520)
    nt.links.new(normal.outputs[0], bump.inputs["Color"])
    nt.links.new(bump.outputs[0], b.inputs["Normal"])
    if kind in ("core", "accent"):
        glow = image("SH_Glow", -220)
        color = nt.nodes.new("ShaderNodeGroup")
        color.node_tree = group
        color.location = (-900, 620)
        tint = nt.nodes.new("ShaderNodeMix")
        tint.data_type, tint.blend_type = 'RGBA', 'MULTIPLY'
        tint.inputs["Factor"].default_value = 1.0
        tint.location = (-560, 480)
        nt.links.new(base.outputs[0], tint.inputs["A"])
        nt.links.new(color.outputs[0], tint.inputs["B"])
        nt.links.new(tint.outputs["Result"], b.inputs["Base Color"])
        # 強く光る所ほど白に寄せる。
        hot = nt.nodes.new("ShaderNodeMix")
        hot.data_type = 'RGBA'
        hot.location = (-300, -160)
        power = nt.nodes.new("ShaderNodeMath")
        power.operation = 'POWER'
        power.inputs[1].default_value = 3.0
        power.location = (-560, -60)
        scale = nt.nodes.new("ShaderNodeMath")
        scale.operation = 'MULTIPLY'
        scale.inputs[1].default_value = 0.55 if kind == "core" else 0.10
        scale.location = (-430, -60)
        nt.links.new(glow.outputs[0], power.inputs[0])
        nt.links.new(power.outputs[0], scale.inputs[0])
        nt.links.new(scale.outputs[0], hot.inputs["Factor"])
        nt.links.new(color.outputs[0], hot.inputs["A"])
        hot.inputs["B"].default_value = (1, 1, 1, 1)
        nt.links.new(hot.outputs["Result"], b.inputs["Emission Color"])
        strength = nt.nodes.new("ShaderNodeMath")
        strength.operation = 'MULTIPLY'
        strength.inputs[1].default_value = 3.2 if kind == "core" else 0.55
        strength.name = strength.label = "Glow strength"
        strength.location = (-300, -340)
        nt.links.new(glow.outputs[0], strength.inputs[0])
        nt.links.new(strength.outputs[0], b.inputs["Emission Strength"])
        m.diffuse_color = (*RESONANCE, 1)
    else:
        ao = nt.nodes.new("ShaderNodeMix")
        ao.data_type, ao.blend_type = 'RGBA', 'MULTIPLY'
        ao.inputs["Factor"].default_value = 0.35
        ao.location = (-300, 380)
        nt.links.new(base.outputs[0], ao.inputs["A"])
        nt.links.new(split.outputs[0], ao.inputs["B"])
        nt.links.new(ao.outputs["Result"], b.inputs["Base Color"])
        m.diffuse_color = {"M_SH_Metal_Light": (0.6, 0.6, 0.62, 1), "M_SH_Metal_Dark": (0.08, 0.085, 0.1, 1)}.get(name, (0.5, 0.5, 0.5, 1))
    return m


def body(work, tex_folder, target):
    """本体の部品を作り、親（StockHolder）を返す。"""
    with open(os.path.join(work, "kit.pickle"), "rb") as f:
        data = pickle.load(f)
    kit = mk.Kit()
    kit.parts, kit.mats = data["parts"], data["mats"]
    tex = images(tex_folder)
    group = resonance_group()
    kinds = {"M_SH_Core_Emission": "core", "M_SH_Accent": "accent", "M_SH_Core_Glass": "glass", "M_SH_Engraving": "engraving"}
    mats = {}
    for name in ("M_SH_Metal_Light", "M_SH_Metal_Dark", "M_SH_Core_Glass", "M_SH_Core_Emission", "M_SH_Accent", "M_SH_Engraving"):
        mats[name] = material(name, tex, group, kinds.get(name, "metal"))
    root = bpy.data.objects.new("StockHolder", None)
    root.empty_display_size = 8
    target.objects.link(root)
    root["gate_open"] = 0.0
    root.id_properties_ui("gate_open").update(min=0.0, max=1.0, description="0 = closed, 1 = open")
    made = {}
    for name, (pivot, parent) in data["nodes"].items():
        parts = [p for p in kit.parts if p.node == name]
        obj = kit.to_object(parts, name, pivot=pivot)
        move(obj, target)
        used = []
        index = np.zeros(sum(len(p.mi) for p in parts), np.int32)
        at = 0
        for p in parts:
            slot = np.array([design.MATERIALS[kit.mats[i]] for i in p.mi])
            for mat in np.unique(slot):
                if mat not in used:
                    used.append(str(mat))
                index[at:at + len(p.mi)][slot == mat] = used.index(mat)
            at += len(p.mi)
        for mat in used:
            obj.data.materials.append(mats[mat])
        obj.data.polygons.foreach_set("material_index", index)
        obj.data.attributes.remove(obj.data.attributes["mi"])
        obj.parent = made[parent] if parent else root
        obj.location = np.array(pivot) - (np.array(data["nodes"][parent][0]) if parent else 0)
        made[name] = obj
    drive = made["SH_Lock_Gate"].driver_add("rotation_euler", 1).driver
    drive.type = 'SCRIPTED'
    var = drive.variables.new()
    var.name = "open"
    var.targets[0].id = root
    var.targets[0].data_path = '["gate_open"]'
    drive.expression = f"-{math.radians(design.GATE_OPEN):.5f}*open"
    return root, made, mats


def units():
    s = bpy.context.scene
    s.unit_settings.system = 'METRIC'
    s.unit_settings.scale_length = 0.001
    s.unit_settings.length_unit = 'MILLIMETERS'


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    work, tex, path = argv[:3]
    mk.reset()
    units()
    root, made, mats = body(work, tex, collection("StockHolder_Body"))
    try:
        import adapters
    except ImportError:
        adapters = None
    if adapters:
        adapters.build(root, made, mats)
    import studio
    studio.build()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    print("SAVED", path, os.path.getsize(path) // 1024, "KB", flush=True)
