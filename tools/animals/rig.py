"""骨と毛の層を付けて FBX に書き出す（Blender）。
blender -b -noaudio --python-exit-code 1 -P rig.py -- 動物 作業フォルダ 出力の.fbx [毛の層の数]

- 体の網 Body: 皮の面の上に、毛の長さだけ外へ広げた同じ網を何枚も重ねる（シェル法。毛の向きへ寝かせる）。毛のない所（1.2 mm より短い）は重ねない。
  頂点の色の赤 = 層の高さ（0 = 皮、1 = 毛先）、緑 = 1（体）・0（彫らずに作った部品）。2 組目の UV は毛の粒の絵の場所（1 が 64 本分。毛の間隔は design.STRAND）。
- 羽の網 Feathers（アオサギ）: 1 枚ずつの板。
- 軸は Unity で +X = 頭、+Y = 上、−Z = カメラの側（juggernaut_arms/export.py と同じ）。
"""
import importlib
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bones as B  # noqa: E402

name, work, path = sys.argv[sys.argv.index("--") + 1:][:3]
layers = int(sys.argv[sys.argv.index("--") + 4]) if len(sys.argv) > sys.argv.index("--") + 4 else 9
mesh = np.load(os.path.join(work, "mesh.npz"))
paint = np.load(os.path.join(work, "painted.npz"), allow_pickle=True)
skeleton, _ = B.load(name)
FLIP = np.array([-1, -1, 1.0])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

arm = bpy.data.armatures.new(name.capitalize())
rig = bpy.data.objects.new(name.capitalize(), arm)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
for bone, (parent, head, tail) in skeleton.items():
    b = arm.edit_bones.new(bone)
    b.head, b.tail = Vector(np.multiply(head, FLIP)), Vector(np.multiply(tail, FLIP))
    b.roll = 0
    if parent:
        b.parent = arm.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT')


def build(label, v, t, n, weight, loop_uv, color=None, loop_uv2=None):
    me = bpy.data.meshes.new(label)
    me.from_pydata((v * FLIP).tolist(), [], t.tolist())
    me.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
    me.uv_layers.new(name="UV").data.foreach_set("uv", loop_uv.astype(np.float32).ravel())
    if loop_uv2 is not None:
        me.uv_layers.new(name="Strand").data.foreach_set("uv", loop_uv2.astype(np.float32).ravel())
        me.uv_layers[0].active = True
    if color is not None:
        me.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", color.astype(np.float32).ravel())
    me.normals_split_custom_set_from_vertices((n * FLIP).tolist())
    ob = bpy.data.objects.new(label, me)
    scene.collection.objects.link(ob)
    for i, bone in enumerate(skeleton):
        w = weight[:, i]
        on = np.flatnonzero(w > 0.004)
        if len(on):
            g = ob.vertex_groups.new(name=bone)
            for j in on.tolist():
                g.add([j], float(w[j]), 'REPLACE')
    ob.parent = rig
    ob.modifiers.new("rig", 'ARMATURE').object = rig
    return len(t)


def four(w):
    """頂点ごとの骨を 4 本までにする。"""
    if w.shape[1] <= 4:
        return w / w.sum(1, keepdims=True)
    cut = np.sort(w, axis=1)[:, -4][:, None]
    w = np.where(w >= cut, w, 0)
    return w / w.sum(1, keepdims=True)


v, t, uv, part = mesh["v"], mesh["t"], mesh["uv"], mesh["part"]
n, weight, flow, fur = paint["n"], four(paint["weight"]), paint["flow"], paint["fur"]
V, T, N, W, U, C = [v], [t], [n], [weight], [uv], []
base = np.zeros((len(v), 4))
base[:, 3] = 1
inside = np.zeros(len(v), bool)
inside[t[part == 0]] = True
base[:, 1] = inside
C.append(base)
count = len(v)
if fur.max() > 0.0012:
    keep = t[(part == 0) & (fur[t].max(1) > 0.0012)]
    pick_uv = uv[(part == 0) & (fur[t].max(1) > 0.0012)]
    used, index = np.unique(keep, return_inverse=True)
    index = index.reshape(keep.shape)
    for k in range(1, layers + 1):
        h = k / layers
        # 毛は根元で立ち、先ほど毛の向きへ寝る。
        out = n[used] * (fur[used, None] * (h - 0.42 * h * h)) + flow[used] * (fur[used, None] * 0.95 * h * h)
        V.append(v[used] + out)
        nn = n[used]
        N.append(nn)
        T.append(index + count)
        W.append(weight[used])
        U.append(pick_uv)
        c = np.zeros((len(used), 4))
        c[:, 0], c[:, 1], c[:, 3] = h, 1, 1
        C.append(c)
        count += len(used)
strand = float(mesh["scale"]) * 64 * B.strand(name)            # 絵の幅の中で、毛の粒の絵 1 枚が占める割合
U = np.concatenate(U)
body = build("Body", np.concatenate(V), np.concatenate(T), np.concatenate(N), np.concatenate(W), U, np.concatenate(C), U / strand)
wings = 0
if os.path.exists(os.path.join(work, "feathers.npz")):
    f = np.load(os.path.join(work, "feathers.npz"))
    flat = np.zeros((len(f["v"]), 4))
    flat[:, 3] = 1
    wings = build("Feathers", f["v"], f["t"], f["n"], four(f["weight"]), f["uv"][f["t"]], flat, f["uv"][f["t"]])
bpy.context.view_layer.update()
os.makedirs(os.path.dirname(path), exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'ARMATURE'}, mesh_smooth_type='OFF', use_mesh_modifiers=False, add_leaf_bones=False, bake_space_transform=False,
                         axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS', use_custom_props=False, path_mode='STRIP', bake_anim=False, use_armature_deform_only=False,
                         colors_type='LINEAR', use_tspace=False)
print(f"RIG {name}: 体 {body} 三角形（皮 {len(t)}・毛の層 {layers}）、羽 {wings}、骨 {len(skeleton)}、{os.path.getsize(path) / 1e6:.1f} MB", flush=True)
