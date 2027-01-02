"""ゲームに入れる FBX を書き出す（bake.py の絵の置き場所を使う）。
blender -b -noaudio --python-exit-code 1 -P export.py -- 作業フォルダ 出力の.fbx

- 単位（Body・Turret・Gun・Barrel・Hatch・Cabin・Antenna・Gear_R・Gear_L）ごとに 1 つの網。目印（Muzzle・SeatPoint など）は空の単位。
- 軸: Blender の +X（戦車の前）→ Unity の +X、+Z（上）→ +Y、−Y（右＝カメラの側）→ −Z。FBX の変換と合わせるため、網を Z のまわりに
  180° 回してから書き出す（tools/items/itemlib.py の export_fbx と同じ）。
- 履帯と車輪は、絵の UV のほかに 3 組の UV を持つ（CharacterLit.shader の _Gear が 1 のとき、頂点を動かす）:
  履帯の板: UV1 = 半分進んだときの位置（x・上）、UV2 = 1 枚分進んだときの位置、UV3 = そこまでに回る角度（半分・1 枚。ラジアン）。
  車輪: UV1 = 中心、UV2 = (1m 進むと回る角度, 0)、UV3 = (0, 1000)。動かない物: UV3 = (0, 2000)。
"""
import json
import math
import os
import pickle
import sys

import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import design  # noqa: E402
import modelkit as mk  # noqa: E402


def gear_uvs(kit, parts):
    """足回りの部品の、動きの UV 3 組（角ごと）。"""
    out = [[], [], []]
    for p in parts:
        n = len(p.loop_vert)
        extra = getattr(p, "extra", None)
        a = np.zeros((n, 2), np.float32)
        b = np.zeros((n, 2), np.float32)
        c = np.zeros((n, 2), np.float32)
        if extra is None:
            c[:, 1] = 2000
        elif extra[0] == "wheel":
            a[:] = (extra[1], extra[2])
            b[:] = (extra[3], 0)
            c[:, 1] = 1000
        else:
            _, half, full, start = extra
            inverse = start.inverted()
            co = p.co[p.loop_vert]
            for target, uv in ((half, a), (full, b)):
                m = np.array(target @ inverse, np.float32)
                moved = co @ m[:3, :3].T + m[:3, 3]
                uv[:, 0], uv[:, 1] = moved[:, 0], moved[:, 2]
            c[:] = (_turn(half @ inverse), _turn(full @ inverse))
        for store, uv in zip(out, (a, b, c)):
            store.append(uv)
    return [np.concatenate(v) for v in out]


def _turn(m):
    # 横から見た面（x・上）での回転の角度。
    v = m.to_3x3() @ mk.Vector((1, 0, 0))
    return math.atan2(v.z, v.x)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    work, path = argv[0], argv[1]
    mk.reset()
    kit = mk.Kit()
    track = design.build(kit)
    with open(os.path.join(work, "kit.pickle"), "rb") as f:
        stored = pickle.load(f)
    assert len(stored["parts"]) == len(kit.parts), "絵を焼いた後に形が変わった。bake.py からやり直す"
    for p, (name, uv) in zip(kit.parts, stored["parts"]):
        assert p.name == name and (uv is None or len(uv) == len(p.loop_vert)), f"{name}: 絵を焼いた後に形が変わった"
        p.uv = uv
    flip = np.array([-1, -1, 1], np.float32)
    objects = {}
    counts = {}
    for name, (pivot, parent) in kit.nodes.items():
        parts = [p for p in kit.parts if p.node == name and not getattr(p, "hidden", False)]
        if parts:
            obj = kit.to_object(parts, name, pivot=pivot)
            mesh = obj.data
            co = np.empty(len(mesh.vertices) * 3, np.float32)
            mesh.vertices.foreach_get("co", co)
            normals = np.concatenate([p.normal for p in parts]) * flip
            mesh.vertices.foreach_set("co", (co.reshape(-1, 3) * flip).ravel())
            if name.startswith("Gear_"):
                for k, uv in enumerate(gear_uvs(kit, parts)):
                    layer = mesh.uv_layers.new(name=f"Motion{k + 1}", do_init=False)
                    layer.data.foreach_set("uv", uv.ravel())
            mesh.update()
            mesh.normals_split_custom_set(normals.tolist())
            counts[name] = int(sum((p.poly_total - 2).sum() for p in parts))
        else:
            obj = bpy.data.objects.new(name, None)
            bpy.context.scene.collection.objects.link(obj)
        objects[name] = obj
    # 入れ子にすると、軸の変換（bake_space_transform）で子の位置がずれるので、どの単位も根のすぐ下に置く。親子は Unity で組む
    # （JuggernautModelBuilder.Hierarchy。design.py の kit.node と同じ）。
    root = bpy.data.objects.new("Juggernaut", None)
    bpy.context.scene.collection.objects.link(root)
    for name, (pivot, parent) in kit.nodes.items():
        objects[name].location = [float(a * f) for a, f in zip(pivot, flip)]
        objects[name].parent = root
    bpy.context.view_layer.update()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'}, mesh_smooth_type='OFF', use_mesh_modifiers=False, use_triangles=True,
                             add_leaf_bones=False, bake_space_transform=True, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
                             use_custom_props=False, path_mode='STRIP')
    print("EXPORT", path, "三角形", sum(counts.values()), counts, "履帯 1 枚", round(track.pitch, 5), flush=True)
