"""彫った網を軽くして、絵の置き場所（UV）を切り開く（Blender）。
blender -b -noaudio --python-exit-code 1 -P mesh.py -- body.npz mesh.npz 三角形の数

入力 body.npz: v・t（体）、extra_v・extra_t・extra_part（彫らずに作る部品。番号は 1 から）。出力: v・t・part・uv（三角形の角ごと）・scale（1 m が絵の幅の何倍か）。
"""
import math
import sys

import bpy
import numpy as np

src, dst, want = sys.argv[sys.argv.index("--") + 1:][:3]
data = np.load(src)
bpy.ops.wm.read_factory_settings(use_empty=True)
view = bpy.context.view_layer


def add(name, v, t):
    me = bpy.data.meshes.new(name)
    me.from_pydata(v.tolist(), [], t.tolist())
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


body = add("Body", data["v"], data["t"])
mod = body.modifiers.new("d", 'DECIMATE')
mod.ratio = float(want) / len(data["t"])
mod.use_symmetry = True
mod.symmetry_axis = 'Y'
mod.use_collapse_triangulate = True
me = body.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
me.calc_loop_triangles()
v = np.array([x.co for x in me.vertices], float)
t = np.array([x.vertices for x in me.loop_triangles], int)
part = np.zeros(len(t), int)
if len(data["extra_t"]):
    t = np.r_[t, data["extra_t"] + len(v)]
    part = np.r_[part, data["extra_part"]]
    v = np.r_[v, data["extra_v"]]
whole = add("Whole", v, t)
bpy.data.objects.remove(body)
whole.select_set(True)
view.objects.active = whole
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
bpy.ops.uv.select_all(action='SELECT')
bpy.ops.uv.average_islands_scale()
bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method='FRACTION', margin=0.0022, shape_method='CONCAVE')
bpy.ops.object.mode_set(mode='OBJECT')
m = whole.data
uv = np.empty(len(m.loops) * 2)
m.uv_layers.active.data.foreach_get("uv", uv)
uv = uv.reshape(-1, 3, 2)
t = np.array([p.vertices for p in m.polygons], int)
e1, e2 = v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]
area = np.linalg.norm(np.cross(e1, e2), axis=1)
d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
flat = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0])
scale = math.sqrt(flat.sum() / area.sum())
print(f"MESH 頂点 {len(v)} 三角形 {len(t)} 絵の使用率 {flat.sum() / 2:.2f} 1m = 絵の幅の {scale:.3f}", flush=True)
np.savez(dst, v=v, t=t, part=part, uv=uv, scale=scale)
