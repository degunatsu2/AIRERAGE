"""StockHolder.blend の本体から、FBX（Unity 用）と GLB を書き出す（docs/25）。単位はメートル、正面は glTF の +Z・Unity の +Z。
blender -b StockHolder.blend -noaudio --python-exit-code 1 -P export.py -- 絵のフォルダ（pack.py） 出力フォルダ

- StockHolder.glb: 部品（SH_*）と材質（M_SH_*）をそのまま。色を変えるには M_SH_Core_Emission と M_SH_Accent の色（baseColorFactor・emissiveFactor）を替える。
- StockHolder.fbx: 部品をすべて根のすぐ下に（軸の変換で位置がずれないように）。SH_Accent_Gate は SH_Lock_Gate の子にして使う。
  窓には頂点の色（ガラスの色と不透明度。Airerage/ItemGlass 用）を付ける。遠くの粗い形は Unity が取り込みのときに作る（Mesh LOD）。
"""
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix

GLASS = (0.80, 0.92, 1.0, 0.05)


def simple(tex, color):
    """glTF に書き出せる形の材質に作り直す（名前は同じ）。"""
    images = {}
    for name in ("SH_BaseColor", "SH_ORM", "SH_Normal", "SH_Glow"):
        im = bpy.data.images.load(os.path.join(tex, name + ".png"))
        im.name = name + "_2K"
        if name != "SH_BaseColor":
            im.colorspace_settings.name = 'Non-Color'
        images[name] = im
    for name in ("M_SH_Metal_Light", "M_SH_Metal_Dark", "M_SH_Accent", "M_SH_Core_Emission", "M_SH_Core_Glass"):
        m = bpy.data.materials[name]
        nt = m.node_tree
        nt.nodes.clear()
        out, b = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(b.outputs[0], out.inputs[0])
        if name == "M_SH_Core_Glass":
            b.inputs["Base Color"].default_value = (0.85, 0.93, 1, 1)
            b.inputs["Roughness"].default_value = 0.04
            b.inputs["Alpha"].default_value = 0.12
            m.surface_render_method = 'BLENDED'
            m.use_backface_culling = True
            continue

        def image(key):
            n = nt.nodes.new("ShaderNodeTexImage")
            n.image = images[key]
            return n

        def times(key, factor):
            n = nt.nodes.new("ShaderNodeMix")
            n.data_type, n.blend_type = 'RGBA', 'MULTIPLY'
            n.inputs["Factor"].default_value = 1.0
            nt.links.new(image(key).outputs[0], n.inputs["A"])
            n.inputs["B"].default_value = (*factor, 1)
            return n.outputs["Result"]
        glow = name in ("M_SH_Accent", "M_SH_Core_Emission")
        nt.links.new(times("SH_BaseColor", color) if glow else image("SH_BaseColor").outputs[0], b.inputs["Base Color"])
        split = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(image("SH_ORM").outputs[0], split.inputs[0])
        nt.links.new(split.outputs[1], b.inputs["Roughness"])
        nt.links.new(split.outputs[2], b.inputs["Metallic"])
        bump = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(image("SH_Normal").outputs[0], bump.inputs["Color"])
        nt.links.new(bump.outputs[0], b.inputs["Normal"])
        if glow:
            nt.links.new(times("SH_Glow", color), b.inputs["Emission Color"])
            b.inputs["Emission Strength"].default_value = 3.2 if name == "M_SH_Core_Emission" else 0.9


def meters(objects, root):
    """mm の網を m に。親子の動きは付けたまま、大きさは 1 に。"""
    for o in objects:
        o.data.transform(Matrix.Scale(0.001, 4))
        o.location = o.location * 0.001
    s = bpy.context.scene
    s.unit_settings.scale_length = 1.0
    root.empty_display_size *= 0.001
    bpy.context.view_layer.update()


def triangulated(o):
    """三角形に分けた網に替える。書き出しの途中で分けると、広い面の角の法線がずれて折れ目のような陰が出るので、元の法線を写しておく。"""
    me = o.data
    me.calc_loop_triangles()
    count = len(me.loop_triangles)
    loops, faces = np.empty(count * 3, np.int32), np.empty(count, np.int32)
    me.loop_triangles.foreach_get("loops", loops)
    me.loop_triangles.foreach_get("polygon_index", faces)

    def read(items, key, width, kind=np.float32):
        a = np.empty(len(items) * width, kind)
        items.foreach_get(key, a)
        return a.reshape(-1, width) if width > 1 else a
    co, corner = read(me.vertices, "co", 3), read(me.loops, "vertex_index", 1, np.int32)
    normals = read(me.corner_normals, "vector", 3)[loops]
    # 法線の違う角は頂点を分ける（1 つの頂点に 1 つの法線なら、そのまま保たれる）。
    keys, at = np.unique(np.concatenate([corner[loops][:, None], np.round(normals * 8192).astype(np.int32)], axis=1), axis=0, return_inverse=True)
    new = bpy.data.meshes.new(me.name + "_Tri")
    new.from_pydata(co[keys[:, 0]], [], at.reshape(-1, 3))
    for m in me.materials:
        new.materials.append(m)
    new.polygons.foreach_set("material_index", read(me.polygons, "material_index", 1, np.int32)[faces])
    new.polygons.foreach_set("use_smooth", np.ones(count, bool))
    for layer in me.uv_layers:
        new.uv_layers.new(name=layer.name).data.foreach_set("uv", read(layer.data, "uv", 2)[loops].ravel())
    if len(new.polygons) != count:
        raise RuntimeError(f"{o.name}: 三角形の数が変わった")
    new.normals_split_custom_set(normals)
    kept = (read(new.corner_normals, "vector", 3) * normals).sum(1).reshape(-1, 3).min(1)
    # 面積がほとんどない三角形（0.001 mm² より小さい）は見えないので、数えない。
    off = 1 - kept[read(new.polygons, "area", 1) > 1e-3].min()
    if off > 1e-3:
        raise RuntimeError(f"{o.name}: 法線が保たれていない（{off:.4f}）")
    o.data = new


def fbx(path):
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'}, mesh_smooth_type='OFF', use_mesh_modifiers=False,
                             add_leaf_bones=False, bake_space_transform=True, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
                             use_custom_props=False, path_mode='STRIP', bake_anim=False)


def triangles(objects):
    return sum(len(p.vertices) - 2 for o in objects for p in o.data.polygons)


def select(objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def tint_glass(o):
    """窓の頂点の色と、膜の色を出さないための UV（0）。"""
    layer = o.data.color_attributes.new("Color", 'BYTE_COLOR', 'CORNER')
    layer.data.foreach_set("color_srgb", GLASS * len(o.data.loops))
    uv = o.data.uv_layers.active
    uv.data.foreach_set("uv", (0.0, 0.0) * len(o.data.loops))


if __name__ == "__main__":
    tex, out = sys.argv[sys.argv.index("--") + 1:][:2]
    os.makedirs(out, exist_ok=True)
    root = bpy.data.objects["StockHolder"]
    root["gate_open"] = 0.0
    color = tuple(bpy.data.node_groups["SH_ResonanceColor"].nodes["Resonance"].outputs[0].default_value[:3])
    body = bpy.data.collections["StockHolder_Body"]
    parts = [o for o in body.objects if o.type == 'MESH']
    simple(tex, color)
    for o in parts:
        o.animation_data_clear()
        o.rotation_euler = (0, 0, 0)
        triangulated(o)
    meters(parts, root)
    size = np.array([(o.matrix_world @ v.co)[:] for o in parts for v in o.data.vertices])
    print("大きさ mm", np.round((size.max(0) - size.min(0)) * 1000, 1), "三角形", triangles(parts), flush=True)
    select([root, *parts])
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, "StockHolder.glb"), export_format='GLB', use_selection=True, export_yup=True, export_animations=False, export_tangents=False,
                              export_image_format='AUTO', export_extras=False)
    tint_glass(bpy.data.objects["SH_Core_Glass"])
    # FBX は、どの部品も根のすぐ下に。
    for o in parts:
        w = o.matrix_world.copy()
        o.parent = root
        o.matrix_parent_inverse.identity()
        o.matrix_basis = w
    bpy.context.view_layer.update()
    select([root, *parts])
    fbx(os.path.join(out, "StockHolder.fbx"))
    for f in ("StockHolder.glb", "StockHolder.fbx"):
        print("EXPORT", f, os.path.getsize(os.path.join(out, f)) // 1024, "KB", flush=True)
