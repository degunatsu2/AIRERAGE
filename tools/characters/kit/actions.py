"""動きを、.blend の中のアクションにする（docs/27 の 12 章。Blender の中で動く）。

書き出し（export）の最後と、`motion blend` で呼ばれる。1 つの動きが 1 つのアクション（SR_Run など）になり、Blender の Dope Sheet の
Action Editor で選ぶと再生できる。試合と同じ 1 コマ = 1/60 秒。体の向き（turn）と、試合の中での移動は入れない（その場で動く）。
骨の回転は motion.py の samples が先に計算しておく（Blender の Python には scipy がない）。
"""
import json
import os
import sys

import bpy
import numpy as np


def add(arm, data, prefix):
    """samples の書いた動き data を、骨組み arm のアクションにする。同じ名前の前のアクションは入れ替える。"""
    bpy.context.scene.render.fps = 60
    clips = json.loads(str(data['clips']))
    for i, c in enumerate(clips):
        name = f"{prefix}_{c['name'][0].upper()}{c['name'][1:]}"
        old = bpy.data.actions.get(name)
        if old:
            bpy.data.actions.remove(old)
        act = bpy.data.actions.new(name)
        act.use_fake_user = True                                                 # どこからも使われていなくても、保存で消えない
        n = c['frames']
        at = np.arange(1, n + 1, dtype=np.float32)
        act.use_frame_range, act.frame_start, act.frame_end, act.use_cyclic = True, 1, n, c['loop']

        def curve(path, index, values, group):
            fc = act.fcurves.new(path, index=index, action_group=group)
            if np.ptp(values) < 1e-6:                                            # 動かない所は、キー 1 つで足りる
                fc.keyframe_points.insert(1, float(values[0]))
                return
            fc.keyframe_points.add(n)
            fc.keyframe_points.foreach_set('co', np.stack([at, values], 1).astype(np.float32).ravel())
            fc.keyframe_points.foreach_set('interpolation', np.ones(n, np.int32))         # 1 = LINEAR（全部のコマにキーがある）
            fc.update()

        for k, b in enumerate(c['bones']):
            arm.pose.bones[b].rotation_mode = 'QUATERNION'
            for q in range(4):
                curve(f'pose.bones["{b}"].rotation_quaternion', q, data[f'q{i}'][k, :, q], b)
        for q in range(3):
            curve('pose.bones["Hips"].location', q, data[f'h{i}'][:, q], 'Hips')
        for k, f in c['marks'].items():
            act.pose_markers.new(k).frame = int(round(f)) + 1
    print(f'アクション {len(clips)} 個を入れた', flush=True)


def main():
    blend, samples, folder = sys.argv[sys.argv.index('--') + 1:][:3]
    sys.path.insert(0, folder)
    import vrm
    vrm.enable()                                                                 # VRM の設定の入った .blend を、設定を残したまま保存する
    bpy.ops.wm.open_mainfile(filepath=blend)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    add(arm, np.load(samples), arm.name.split('_')[0])
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)


if __name__ == '__main__':
    main()
