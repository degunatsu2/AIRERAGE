"""STORM RUNNER の納品物を書き出す（docs/26）。

blender -b -noaudio --python-exit-code 1 -P export.py -- 絵のフォルダ .blend の保存先 FBX の保存先 参考の絵のフォルダ VRM の保存先

- StormRunner.blend: 部品・骨・表情・VRM の設定（vrm.py。MToon の材質・表情の割り当て・揺れ・視線）・確認用のポーズ（SR_CheckPoses。10 フレームごとに 1 つ、マーカーの名前がポーズ）・カメラ。絵は中に入れる。
  00_REFERENCE（隠してある）に立ち絵と顔の絵、06_ATTACH_POINTS に左足首のストックホルダーの位置（空の目印）。
- StormRunner.fbx: 網と骨と表情だけ（輪郭線・目印・光・カメラは入れない。輪郭線は Unity のシェーダー Airerage/CharacterToon が描く）。
- StormRunner.vrm: VRM 1.0（VRM ビューワーでの確認用）。.blend から VRM Add-on for Blender で書き出しても同じ物になる。
  Unity での向きは正面が +Z、上が +Y で、どの物も回転 0・大きさ 1 になるように、置き方を中の値へ移してから書き出す。
"""
import math
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import bpy                                  # noqa: E402
import numpy as np                          # noqa: E402
from mathutils import Matrix, Vector        # noqa: E402
import build                                # noqa: E402
import rig                                  # noqa: E402
import scene as S                           # noqa: E402
import vrm                                  # noqa: E402
from srkit import CAM_DIST, CAM_Z, IMG_CX, IMG_CY, IMG_H, IMG_W, PX_PER_M   # noqa: E402

STEP = 10                                   # ポーズの間のフレーム数
SOCKET = 'SOCKET_StockHolder_LeftAnkle'
CAMERAS = [('CAM_Front', 0), ('CAM_Left', 90), ('CAM_Back', 180), ('CAM_Right', 270), ('CAM_Quarter', 35)]


def cameras(col):
    for n, a in CAMERAS:
        o = S.turn_camera(a, .84, 1040, (1200, 1800), cz=1.0)
        o.name = o.data.name = n
        for c in o.users_collection:
            c.objects.unlink(o)
        col.objects.link(o)
    o = S.camera('CAM_Face', (0, -CAM_DIST, 1.42), (0, 0, 1.42), (1200, 1200), 4300, CAM_DIST)
    o.users_collection[0].objects.unlink(o)
    col.objects.link(o)
    bpy.context.scene.camera = bpy.data.objects['CAM_Quarter']


def reference(col, folder):
    """参考の絵を、立ち絵のカメラから見て身体と重なる大きさで後ろに置く。"""
    for f, size, at in (('illustration.png', IMG_H / PX_PER_M, ((IMG_W / 2 - IMG_CX) / PX_PER_M, .60, CAM_Z - (IMG_H / 2 - IMG_CY) / PX_PER_M)), ('face.png', .40, (.85, .60, 1.42))):
        im = bpy.data.images.load(os.path.join(folder, f))
        im.pack()
        o = bpy.data.objects.new('REF_' + f.split('.')[0], None)
        o.empty_display_type, o.data = 'IMAGE', im
        o.empty_display_size = size * S.HEIGHT
        o.location, o.rotation_euler = [q * S.HEIGHT for q in at], (math.radians(90), 0, 0)
        col.objects.link(o)
    col.hide_viewport = col.hide_render = True


def socket(col, arm, shoe):
    """左足首の外側（靴下の上）。ストックホルダーを付ける位置の目印。表（+Z）を外へ向ける。"""
    o = bpy.data.objects.new(SOCKET, None)
    o.empty_display_type, o.empty_display_size = 'ARROWS', .04
    col.objects.link(o)
    bpy.context.view_layer.update()
    V = np.asarray(shoe.v)
    z = .150 * S.HEIGHT
    near = V[(np.abs(V[:, 2] - z) < .012) & (V[:, 0] > 0)]
    x = near[:, 0].max()
    y = near[near[:, 0] > x - .002][:, 1].mean()
    m = Matrix(((0, 0, 1, x), (0, 1, 0, y), (-1, 0, 0, z), (0, 0, 0, 1)))   # 列 = X（下）、Y（後ろ）、Z（外）
    o.parent, o.parent_type, o.parent_bone = arm, 'BONE', 'LowerLeg.L'
    bpy.context.view_layer.update()
    o.matrix_world = m
    print('SOCKET', [round(v, 4) for v in o.matrix_world.translation])


def check_poses(arm, P):
    """確認用のポーズを、1 本の動きに 10 フレームごとに入れる。"""
    s = bpy.context.scene
    act = bpy.data.actions.new('SR_CheckPoses')
    arm.animation_data_create().action = act
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
    for i, n in enumerate(rig.POSES):
        f = 1 + i * STEP
        S.pose(arm, P, n)
        for pb in arm.pose.bones:
            if not pb.name.startswith(rig.HELPERS):
                pb.keyframe_insert('rotation_quaternion', frame=f)
        arm.pose.bones['Hips'].keyframe_insert('location', frame=f)
        s.timeline_markers.new(n, frame=f)
    s.frame_start, s.frame_end = 1, 1 + (len(rig.POSES) - 1) * STEP
    s.frame_set(1)


def upright(arm, objs):
    """置き方（Z が上 → Y が上）を中の値へ移し、物の回転を打ち消しておく。FBX では回転 0 になる。"""
    r = Matrix.Rotation(-math.pi / 2, 4, 'X')
    for o in objs:
        me = o.data
        nn = np.empty(len(me.loops) * 3, np.float32)
        me.corner_normals.foreach_get('vector', nn)
        nn = nn.reshape(-1, 3) @ np.array(r.to_3x3()).T
        me.transform(r, shape_keys=True)
        me.normals_split_custom_set(nn.tolist())
    arm.data.transform(r)
    arm.matrix_world = r.inverted()
    for o in objs:
        o.matrix_parent_inverse.identity()
        o.matrix_basis.identity()
    bpy.context.view_layer.update()


def fbx(path, arm, objs, mark=SOCKET):
    for o in objs:
        for md in [m for m in o.modifiers if m.type != 'ARMATURE']:
            o.modifiers.remove(md)
        w = {m.name for m in o.material_slots if m.material}
        print('  ', o.name, len(o.data.vertices), sorted(w), 'keys', len(o.data.shape_keys.key_blocks) - 1 if o.data.shape_keys else 0)
    bpy.ops.object.select_all(action='DESELECT')
    for o in [arm, *objs, bpy.data.objects[mark]]:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'ARMATURE', 'EMPTY'}, mesh_smooth_type='OFF', use_mesh_modifiers=False, add_leaf_bones=False,
                             bake_space_transform=False, axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS', use_custom_props=False, path_mode='STRIP',
                             bake_anim=False, use_armature_deform_only=False, colors_type='LINEAR', use_tspace=False)


def thumbnail(folder):
    """VRM の見出しの絵（立ち絵と同じ笑顔）。"""
    ks = [o.data.shape_keys for o in bpy.data.objects if o.type == 'MESH' and o.data.shape_keys]
    for k in ks:
        if 'Mouth_Smile' in k.key_blocks:
            k.key_blocks['Mouth_Smile'].value = 1
    p = os.path.join(folder, 'T_SR_Thumbnail.png')
    cam = S.camera('CAM_Thumb', (0, -CAM_DIST, 1.41), (0, 0, 1.41), (512, 512), 1750, CAM_DIST)
    S.render(p, cam, (512, 512), 16)
    bpy.data.objects.remove(cam)
    for k in ks:
        if 'Mouth_Smile' in k.key_blocks:
            k.key_blocks['Mouth_Smile'].value = 0
    return p


def main():
    a = sys.argv[sys.argv.index('--') + 1:]
    tex, blend, out, ref, vrm_out = (os.path.abspath(p) for p in a[:5])
    S.reset()
    vrm.enable()
    P = build.all_parts()
    rig.apply(P)
    cols, objs = {}, []
    for cn, names in build.COLLECTIONS:
        cols[cn] = S.collection(cn)
        for n in names:
            objs.append(S.to_object(P[n], cols[cn], tex, build.LINE.get(n, .0011)))
    S.key_dir(S.lights(cols['07_LIGHTS_CAMERAS']), 16, 38)
    S.setup((1200, 1800), 16)
    arm = S.armature(cols['05_RIG'], objs)
    cameras(cols['07_LIGHTS_CAMERAS'])
    reference(cols['00_REFERENCE'], ref)
    socket(cols['06_ATTACH_POINTS'], arm, P['SR_Socks'])
    check_poses(arm, P)
    s = bpy.context.scene
    s.name = 'STORM_RUNNER'
    names = [o.name for o in objs]
    for p in (blend, out, vrm_out):
        os.makedirs(os.path.dirname(p), exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0                 # 前の版（.blend1）を残さない
    with tempfile.TemporaryDirectory() as tmp:
        thumb = thumbnail(tmp)
        bpy.context.scene.camera = bpy.data.objects['CAM_Quarter']
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(tmp, 'work.blend'))
        # FBX のためだけの変更（.blend には残さない）
        arm.animation_data_clear()
        S.pose(arm, P, '1_A')
        for pb in arm.pose.bones:
            for c in list(pb.constraints):
                pb.constraints.remove(c)
            pb.matrix_basis.identity()
        upright(arm, objs)
        fbx(out, arm, objs)
        # VRM の設定を入れて .blend を保存し、VRM を書き出す
        bpy.ops.wm.open_mainfile(filepath=os.path.join(tmp, 'work.blend'))
        arm, objs = bpy.data.objects['SR_Armature'], [bpy.data.objects[n] for n in names]
        vrm.setup(arm, objs, tex, thumb)
        for im in bpy.data.images:
            if im.filepath and not im.packed_file:
                im.pack()
        bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=False, do_recursive=True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
        vrm.export(vrm_out, arm)
    for f in (blend, out, vrm_out):
        print('EXPORT', os.path.basename(f), os.path.getsize(f) // 1024, 'KB')


if __name__ == '__main__':
    main()
