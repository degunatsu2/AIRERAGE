"""ゲームに入れる FBX を書き出す（bake.py の絵の置き場所を使う）。
blender -b -noaudio --python-exit-code 1 -P export.py -- 作業フォルダ 出力の.fbx

- 単位（Shell・Flak・Mine・MineLeg・Lamp・Heli・RotorFront・RotorRear）ごとに 1 つの網。どれも、自分の原点（回す中心）が 0。
- 軸は戦車と同じ: Blender の +X（前）→ Unity の +X、+Z（上）→ +Y、−Y（右 = カメラの側）→ −Z（juggernaut/export.py の説明）。
"""
import os
import pickle
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import design  # noqa: E402
import modelkit as mk  # noqa: E402

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    work, path = argv[0], argv[1]
    mk.reset()
    kit = mk.Kit()
    design.build(kit)
    with open(os.path.join(work, "kit.pickle"), "rb") as f:
        stored = pickle.load(f)
    assert len(stored["parts"]) == len(kit.parts), "絵を焼いた後に形が変わった。bake.py からやり直す"
    for p, (name, uv) in zip(kit.parts, stored["parts"]):
        assert p.name == name and (uv is None or len(uv) == len(p.loop_vert)), f"{name}: 絵を焼いた後に形が変わった"
        p.uv = uv
    flip = np.array([-1, -1, 1], np.float32)
    root = bpy.data.objects.new("JuggernautArms", None)
    bpy.context.scene.collection.objects.link(root)
    counts = {}
    for name, (pivot, _) in kit.nodes.items():
        parts = [p for p in kit.parts if p.node == name]
        obj = kit.to_object(parts, name, pivot=pivot)
        mesh = obj.data
        co = np.empty(len(mesh.vertices) * 3, np.float32)
        mesh.vertices.foreach_get("co", co)
        mesh.vertices.foreach_set("co", (co.reshape(-1, 3) * flip).ravel())
        mesh.update()
        mesh.normals_split_custom_set((np.concatenate([p.normal for p in parts]) * flip).tolist())
        obj.parent = root                      # どの単位も原点に置く（組み立ては JuggernautArmsBuilder）
        counts[name] = int(sum((p.poly_total - 2).sum() for p in parts))
    bpy.context.view_layer.update()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'}, mesh_smooth_type='OFF', use_mesh_modifiers=False, use_triangles=True,
                             add_leaf_bones=False, bake_space_transform=True, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS',
                             use_custom_props=False, path_mode='STRIP')
    print("EXPORT", path, "三角形", sum(counts.values()), counts, flush=True)
