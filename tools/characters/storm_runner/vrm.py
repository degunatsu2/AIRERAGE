"""STORM RUNNER を VRM 1.0 にするための設定（docs/26 の 4 章）。export.py から呼ぶ。

「VRM Add-on for Blender」（saturday06、4.10 で確認）が要る。.blend の材質・表情・揺れ・視線を、このアドオンの設定で持たせるので、
.blend をアドオンの「VRM (.vrm)」でもう一度書き出しても、同じ見た目と動きになる。

- 材質: MToon（VRM の標準の塗り分け）。角膜だけは半透明で、絵の透け方（VRM_SR_Cornea の不透明度）が光沢だけを残す。
- 表情: rig.FACES の組み合わせを、VRM の決まった名前（happy・aa など）に割り当てる。
- 視線: 目の骨。揺れ: 横髪・ポニーテール。すそ: ももの前後の回転を写す（roll）。
"""
import json
import os
import struct

import bpy
import numpy as np
from mathutils import Vector

import rig
import eyes as E
import scene as S
from build import LINE

# 表情の割り当て: VRM の名前 → (rig.FACES の名前, まばたきとの重ね方, 口の動きとの重ね方)
# blend = この表情が強いほど、まばたき（口の動き）を弱める。block = 出ている間は止める。足し合わせると、まぶたや唇が突き抜けるため
EXPRESSIONS = {
    'aa': ('A', 'none', 'none'), 'ih': ('I', 'none', 'none'), 'ou': ('U', 'none', 'none'), 'ee': ('E', 'none', 'none'), 'oh': ('O', 'none', 'none'),
    'happy': ('happy', 'block', 'blend'), 'angry': ('angry', 'blend', 'blend'), 'sad': ('sad', 'blend', 'blend'), 'relaxed': ('relaxed', 'blend', 'blend'),
    'surprised': ('surprised', 'blend', 'blend'), 'blink': ('blink', 'none', 'none'),
}
CUSTOM = {'smile': ('smile', 'none', 'blend'), 'wink': ('wink', 'block', 'blend')}
NO_LINE = ('M_SR_Eyes', 'M_SR_Cornea')         # 輪郭線を描かない材質
GAZE = dict(horizontal_inner=8.0, horizontal_outer=8.0, vertical_down=7.0, vertical_up=6.0)          # 90 度の横を見るときに目の骨を回す角度
# 揺れ: かたさ, 重力, 抵抗, 当たりの半径, 揺れの基準の骨（空なら世界。横髪は胸を基準にして、体ごと回ったときに上着の襟へ食い込まないようにする）
PONY = (1.00, .10, .50, .022, '')
SIDE = (1.30, .05, .50, .010, 'UpperChest')
HEM_WEIGHT = .6                                 # すそがももに付いて回る割合。VRM の連動は片側だけで止められないので、1 にすると、ももを後ろへ引いたときにゴムが腰へ沈む
# 当たり（骨, 骨の付け根からの位置（世界の向き・m）, 反対の端, 半径）
_ARM = tuple((np.asarray(rig.BONES['LowerArm.L'][1]) - np.asarray(rig.BONES['UpperArm.L'][1])) * .5)
COLLIDERS = [('Head', (0, .010, .115), None, .098), ('Neck', (0, .004, .010), (0, 0, .060), .046), ('UpperChest', (0, -.006, .200), None, .110),
             ('UpperChest', (.055, .006, .120), (-.055, .006, .120), .088), ('Chest', (.045, .0, .010), (-.045, .0, .010), .108),
             ('UpperArm.L', (0, 0, 0), _ARM, .056), ('UpperArm.R', (0, 0, 0), (-_ARM[0], *_ARM[1:]), .056)]


def enable():
    """アドオンを使えるようにする。.blend を開く前に呼ぶ。"""
    import addon_utils
    for name in ('io_scene_vrm', 'bl_ext.blender_org.vrm', 'bl_ext.user_default.vrm'):
        if addon_utils.enable(name, default_set=True, persistent=True):
            return name
    raise RuntimeError('VRM Add-on for Blender が見つからない（README.md の「道具」を見る）')


def _mtoon(m):
    return m.vrm_addon_extension.mtoon1


# ---------------------------------------------------------------- 絵

def mask(objs, name, size=512):
    """頂点の色 SR_Mask（赤 = 輪郭線の太さ、緑 = 影の出にくさ）を絵に焼く。MToon の決まりで、赤に影のずれ、緑に線の太さを入れる。"""
    acc = np.zeros((size, size, 2), np.float32)
    hit = np.zeros((size, size), bool)
    for o in objs:
        me = o.data
        idx = [i for i, s in enumerate(me.materials) if s and s.name == name]
        if not idx:
            continue
        me.calc_loop_triangles()
        nt = len(me.loop_triangles)
        lt, mi = np.empty(nt * 3, np.int32), np.empty(nt, np.int32)
        me.loop_triangles.foreach_get('loops', lt)
        me.loop_triangles.foreach_get('material_index', mi)
        uv = np.empty(len(me.loops) * 2, np.float32)
        me.uv_layers['UVMap'].data.foreach_get('uv', uv)
        co = np.empty(len(me.loops) * 4, np.float32)
        me.color_attributes['SR_Mask'].data.foreach_get('color', co)
        t = lt.reshape(-1, 3)[np.isin(mi, idx)]
        P, V = uv.reshape(-1, 2)[t] * size - .5, co.reshape(-1, 4)[t][..., [1, 0]]
        for p, v in zip(P, V):
            x0, y0 = np.maximum(np.floor(p.min(0)).astype(int), 0)
            x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int) + 1, size)
            if x1 <= x0 or y1 <= y0:
                continue
            (ax, ay), (bx, by), (cx, cy) = p
            d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(d) < 1e-9:
                continue
            Y, X = np.mgrid[y0:y1, x0:x1]
            a = ((by - cy) * (X - cx) + (cx - bx) * (Y - cy)) / d
            b = ((cy - ay) * (X - cx) + (ax - cx) * (Y - cy)) / d
            c = 1 - a - b
            on = (a >= -.02) & (b >= -.02) & (c >= -.02)
            acc[y0:y1, x0:x1][on] = (a[..., None] * v[0] + b[..., None] * v[1] + c[..., None] * v[2])[on]
            hit[y0:y1, x0:x1] |= on
    if acc[..., 1][hit].min(initial=1) > .98 and acc[..., 0].max() < .02:
        return None
    for _ in range(6):                                                # ふちの外へ少し広げる
        near = np.zeros_like(hit)
        fill, n = np.zeros_like(acc), np.zeros((size, size, 1), np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            h, a = np.roll(hit, (dy, dx), (0, 1)), np.roll(acc, (dy, dx), (0, 1))
            fill += a * h[..., None]
            n += h[..., None]
            near |= h
        new = near & ~hit
        acc[new] = (fill / np.maximum(n, 1))[new]
        hit |= new
    acc[..., 1][~hit] = 1
    px = np.concatenate([np.clip(acc, 0, 1), np.zeros((size, size, 1)), np.ones((size, size, 1))], -1).astype(np.float32)
    im = bpy.data.images.new(name.replace('M_SR_', 'T_SR_') + '_Mask', size, size)
    im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(px.ravel())
    im.pack()
    return im


def split_no_line(objs, width):
    """輪郭線の太さが 0 の面を、線のない材質（名前に _NoLine）へ分ける。

    MToon は、太さが 0 の所にも線の殻を同じ位置に重ねて描く。分けないと、皮膚が折れる所や口の角に、線の色の点々が出る。
    """
    out = set()
    for o in objs:
        me = o.data
        co = np.empty(len(me.loops) * 4, np.float32)
        me.color_attributes['SR_Mask'].data.foreach_get('color', co)
        first, slot = np.empty(len(me.polygons), np.int32), np.empty(len(me.polygons), np.int32)
        me.polygons.foreach_get('loop_start', first)
        me.polygons.foreach_get('material_index', slot)
        none = np.maximum.reduceat(co.reshape(-1, 4)[:, 0], first) < .05
        for i, m in enumerate(list(me.materials)):
            if m.name in width and m.name not in NO_LINE and (none & (slot == i)).any():
                c = m.name + '_NoLine'
                me.materials.append(bpy.data.materials.get(c) or bpy.data.materials.new(c))
                slot[none & (slot == i)] = len(me.materials) - 1
                out.add(m.name)
        me.polygons.foreach_set('material_index', slot)
        me.update()
    return out


def materials(objs, tex):
    """塗り分けの材質を MToon にする（色の絵 2 枚・境目・輪郭線の太さは、scene.py の値から）。"""
    width = {}
    for o in objs:
        for m in o.data.materials:
            if m and not m.name.startswith('M_SR_Line_'):
                width[m.name] = max(width.get(m.name, 0), LINE.get(o.name, .0011))
        for md in [m for m in o.modifiers if m.type != 'ARMATURE']:   # 裏返した殻の輪郭線は、MToon の輪郭線に替える
            o.modifiers.remove(md)
        for i in reversed([i for i, m in enumerate(o.data.materials) if m and m.name.startswith('M_SR_Line_')]):
            o.data.materials.pop(index=i)
    masks = {n: mask(objs, n) for n in width if n not in NO_LINE}
    split = split_no_line(objs, width)
    load = lambda f, cs='sRGB': _image(os.path.join(tex, f), cs)
    for n, w, line in sorted([(n, w, True) for n, w in width.items()] + [(n, 0.0, False) for n in split]):
        m = bpy.data.materials[n if line else n + '_NoLine']
        t = _mtoon(m)
        t.enabled = True
        x = t.extensions.vrmc_materials_mtoon
        x.enable_outline_preview = True
        t.pbr_metallic_roughness.base_color_factor = (1, 1, 1, 1)
        t.emissive_factor = (0, 0, 0)
        x.shade_color_factor = (1, 1, 1)
        x.shading_toony_factor = 1 - S.SOFT.get(n, .03)
        x.gi_equalization_factor = .9
        x.parametric_rim_color_factor = (0, 0, 0)
        key = n.replace('M_SR_', 'T_SR_')
        flat = n in NO_LINE                                            # 目と口は塗り分けない
        base = load('VRM_SR_Cornea.png' if n == 'M_SR_Cornea' else key + '_BaseColor.png')
        t.pbr_metallic_roughness.base_color_texture.index.source = base
        x.shade_multiply_texture.index.source = base if flat else load(key + '_ShadeColor.png')
        x.shading_shift_factor = 1.0 if flat else -S.EDGE.get(n, .30)
        t.double_sided = n in S.BOTH_SIDES
        if n == 'M_SR_Cornea':
            t.alpha_mode = 'BLEND'
            x.transparent_with_z_write = False
            x.render_queue_offset_number = 1
        im = masks.get(n)
        if im:
            x.shading_shift_texture.index.source = im
            x.shading_shift_texture.scale = 1.0
        if flat or not line:
            x.outline_width_mode = 'none'
            continue
        if im:
            x.outline_width_multiply_texture.index.source = im
        x.outline_width_factor = w
        x.outline_color_factor = S.lin(S.LINES[n])[:3]
        x.outline_lighting_mix_factor = 0.0
        x.outline_width_mode = 'worldCoordinates'


def _image(path, colorspace):
    im = bpy.data.images.load(path, check_existing=True)
    im.colorspace_settings.name = colorspace
    if not im.packed_file:
        im.pack()
    return im


# ---------------------------------------------------------------- 骨・表情・揺れ

ENDS = {'Ponytail_End': f'Ponytail{rig.PONY_N}', 'HairSide_End.L': 'HairSide3.L', 'HairSide_End.R': 'HairSide3.R'}


def ends(arm):
    """揺れ骨の先に、向きを決めるだけの骨を足す（VRM の揺れは、最後の骨の先が要る）。"""
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    for n, p in ENDS.items():
        b = eb.new(n)
        b.head = eb[p].tail
        b.tail = eb[p].tail + (eb[p].tail - eb[p].head).normalized() * .03
        b.parent, b.use_connect, b.use_deform = eb[p], True, False
    bpy.ops.object.mode_set(mode='OBJECT')


HUMAN = dict(hips='Hips', spine='Spine', chest='Chest', upper_chest='UpperChest', neck='Neck', head='Head')
for _s, _t in (('left', '.L'), ('right', '.R')):
    HUMAN[_s + '_eye'] = 'Eye' + _t
    for _a, _b in (('shoulder', 'Shoulder'), ('upper_arm', 'UpperArm'), ('lower_arm', 'LowerArm'), ('hand', 'Hand'),
                   ('upper_leg', 'UpperLeg'), ('lower_leg', 'LowerLeg'), ('foot', 'Foot'), ('toes', 'Toes')):
        HUMAN[f'{_s}_{_a}'] = _b + _t
    for _f in ('Thumb', 'Index', 'Middle', 'Ring', 'Little'):
        for _i, _g in enumerate(('Proximal', 'Intermediate', 'Distal')):
            _k = ('metacarpal', 'proximal', 'distal')[_i] if _f == 'Thumb' else _g.lower()
            HUMAN[f'{_s}_{_f.lower()}_{_k}'] = _f + _g + _t


def t_action(arm):
    """書き出しに使う T ポーズを、動き（0 フレーム目だけ）として .blend に持たせる。指の開きを残すため、アドオンの自動の T ポーズは使わない（rig.t_pose）。"""
    old = arm.animation_data.action if arm.animation_data else None
    act = bpy.data.actions.new('VRM_TPose')
    act.use_fake_user = True
    arm.animation_data_create().action = act
    keep = [pb.matrix_basis.copy() for pb in arm.pose.bones]
    S.pose(arm, {}, 'T')
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.keyframe_insert('rotation_quaternion', frame=0)
        pb.keyframe_insert('location', frame=0)
    arm.animation_data.action = old
    for pb, m in zip(arm.pose.bones, keep):
        pb.matrix_basis = m
    return act


def humanoid(v, arm):
    h = v.humanoid
    h.human_bones.initial_automatic_bone_assignment = False
    for k, b in HUMAN.items():
        getattr(h.human_bones, k).node.bone_name = b
    h.pose, h.pose_library, h.pose_marker_name = 'customPose', t_action(arm), ''
    head = Vector(rig.BONES['Head'][1])
    eye = Vector(rig.EYE)
    a = v.look_at
    a.type = 'bone'
    a.offset_from_head_bone = (0, eye.z - head.z, -(E.iris_plane(*E.IRIS_C)[1] - head.y))
    for k, d in GAZE.items():
        r = getattr(a, 'range_map_' + k)
        r.input_max_value, r.output_scale = 90, d


def expressions(v, objs):
    def fill(e, face, blink, mouth):
        for o in objs:
            ks = o.data.shape_keys
            for k, w in rig.FACES[face].items():
                if ks and k in ks.key_blocks:
                    b = e.morph_target_binds.add()
                    b.node.mesh_object_name, b.index, b.weight = o.name, k, w
        if not len(e.morph_target_binds):
            raise RuntimeError('表情の形が見つからない: ' + face)
        e.override_blink, e.override_mouth = blink, mouth
    x = v.expressions
    x.initial_automatic_expression_assignment = False
    for n, q in EXPRESSIONS.items():
        fill(getattr(x.preset, n), *q)
    for n, tag in (('blink_left', '_L'), ('blink_right', '_R')):
        e = getattr(x.preset, n)
        for o in objs:
            ks = o.data.shape_keys
            if ks and 'Blink' + tag in ks.key_blocks:
                b = e.morph_target_binds.add()
                b.node.mesh_object_name, b.index, b.weight = o.name, 'Blink' + tag, 1
    for n, q in CUSTOM.items():
        e = x.custom.add()
        e.custom_name = n
        fill(e, *q)


def springs(arm, P):
    """横髪とポニーテールの揺れ。当たりは、立っているときに髪へ食い込まない大きさまで縮める。"""
    sb = arm.data.vrm_addon_extension.spring_bone1
    M = arm.matrix_world
    head = lambda n: np.array(M @ arm.data.bones[n].head_local)
    chains = [([f'Ponytail{i + 1}' for i in range(rig.PONY_N)] + ['Ponytail_End'], PONY)] \
        + [([f'HairSide{i + 1}{s}' for i in range(3)] + ['HairSide_End' + s], SIDE) for s in ('.L', '.R')]
    H = S.HEIGHT
    pts = np.array([[*head(n), q[3] * H] for c, q in chains for n in c[1:]])
    group = None
    for bone, a, b, r in COLLIDERS:
        h = np.array(rig.BONES[bone][1])
        p0, p1 = h + np.array(a) * H, h + np.array(a if b is None else b) * H
        d = p1 - p0
        t = np.clip(((pts[:, :3] - p0) @ d) / max(d @ d, 1e-9), 0, 1)
        gap = (np.linalg.norm(pts[:, :3] - (p0 + t[:, None] * d), axis=1) - pts[:, 3]).min() - .002
        c = sb.add_collider(bpy.context, arm)
        c.node.bone_name = bone
        c.shape_type = 'Sphere' if b is None else 'Capsule'
        shape = c.shape.sphere if b is None else c.shape.capsule
        inv = (M @ arm.data.bones[bone].matrix_local).inverted()
        shape.offset = inv @ Vector(p0)
        if b is not None:
            shape.tail = inv @ Vector(p1)
        shape.radius = float(min(r * H, gap))
        print('  当たり', bone, 'r', round(shape.radius, 4), '（欲しい大きさ', r, '）')
        if group is None:
            group = sb.add_collider_group()
            group.vrm_name = '頭と上半身'
        group.colliders.add().collider_uuid = c.uuid
    for bones, (stiff, grav, drag, rad, center) in chains:
        s = sb.add_spring()
        s.center.bone_name = center
        s.vrm_name = bones[0].rstrip('1').replace('1.', '.')
        for i, n in enumerate(bones):
            j = s.joints.add()
            j.node.bone_name = n
            j.stiffness, j.gravity_power, j.gravity_dir, j.drag_force, j.hit_radius = stiff * (1 - .10 * min(i, 3)), grav, (0, 0, -1), drag, rad * H
        s.collider_groups.add().collider_group_uuid = group.uuid


def sway(arm, chains, bodies):
    """小物の揺れを足す（gear.py）。chains = [(骨の並び, (かたさ, 重力, 抵抗, 半径, 基準の骨))]、bodies は COLLIDERS と同じ書き方。"""
    sb = arm.data.vrm_addon_extension.spring_bone1
    group = sb.add_collider_group()
    group.vrm_name = '腰と脚'
    for bone, a, b, r in bodies:
        h = np.array(arm.matrix_world @ arm.data.bones[bone].head_local)
        c = sb.add_collider(bpy.context, arm)
        c.node.bone_name, c.shape_type = bone, 'Capsule'
        inv = (arm.matrix_world @ arm.data.bones[bone].matrix_local).inverted()
        c.shape.capsule.offset, c.shape.capsule.tail, c.shape.capsule.radius = inv @ Vector(h + np.array(a)), inv @ Vector(h + np.array(b)), r
        group.colliders.add().collider_uuid = c.uuid
    for bones, (stiff, grav, drag, rad, center) in chains:
        s = sb.add_spring()
        s.center.bone_name = center
        s.vrm_name = bones[0].rstrip('1')
        for i, n in enumerate(bones):
            j = s.joints.add()
            j.node.bone_name = n
            j.stiffness, j.gravity_power, j.gravity_dir, j.drag_force, j.hit_radius = stiff * (1 - .10 * min(i, 3)), grav, (0, 0, -1), drag, rad
        s.collider_groups.add().collider_group_uuid = group.uuid


def hem(arm):
    """上着のすそ: もも（上げる回転だけ）を写す。Blender の「回転をコピー」の X だけが、VRM の roll になる。"""
    for sd in ('.L', '.R'):
        pb = arm.pose.bones['JacketHem' + sd]
        for c in list(pb.constraints):
            pb.constraints.remove(c)
        c = pb.constraints.new('COPY_ROTATION')
        c.name = 'ももに付いて上がる'
        c.target, c.subtarget = arm, 'UpperLeg' + sd
        c.use_x, c.use_y, c.use_z = True, False, False
        c.mix_mode, c.target_space, c.owner_space, c.influence = 'ADD', 'LOCAL', 'LOCAL', HEM_WEIGHT


def meta(v, thumbnail):
    """作品の名前と使い方の決まり。いちばん厳しい設定にしてある【仮】。"""
    m = v.meta
    m.vrm_name, m.version = 'STORM RUNNER', '1.0'
    if not len(m.authors):
        m.authors.add()
    m.authors[0].value = 'AIRERAGE'
    m.copyright_information = 'AIRERAGE'
    m.avatar_permission, m.commercial_usage = 'onlyAuthor', 'personalNonProfit'
    m.allow_excessively_violent_usage = m.allow_excessively_sexual_usage = False
    m.allow_political_or_religious_usage = m.allow_antisocial_or_hate_usage = False
    m.credit_notation, m.allow_redistribution, m.modification = 'required', False, 'prohibited'
    if thumbnail:
        m.thumbnail_image = _image(thumbnail, 'sRGB')


def setup(arm, objs, tex, thumbnail=None):
    e = arm.data.vrm_addon_extension
    e.spec_version = '1.0'
    ends(arm)
    materials(objs, tex)
    humanoid(e.vrm1, arm)
    expressions(e.vrm1, objs)
    springs(arm, None)
    hem(arm)
    meta(e.vrm1, thumbnail)


def export(path, arm, springs=3):
    bpy.ops.object.select_all(action='DESELECT')
    r = bpy.ops.export_scene.vrm(filepath=path, armature_object_name=arm.name, ignore_warning=True)
    if r != {'FINISHED'}:
        raise RuntimeError(f'VRM の書き出しに失敗: {r}')
    verify(path, springs)


def verify(path, springs=3):
    """書き出した VRM を読み直して、目・表情・揺れの設定が入っているかを確かめる（どれかが欠けたら止める）。"""
    with open(path, 'rb') as f:
        magic, _, _, n, _ = struct.unpack('<4sIIII', f.read(20))
        g = json.loads(f.read(n))
    ok = lambda c, t: None if c else (_ for _ in ()).throw(RuntimeError('VRM の検査: ' + t))
    x = g['extensions']
    v, sp = x['VRMC_vrm'], x['VRMC_springBone']
    mats = {m['name']: m for m in g['materials']}
    ok(magic == b'glTF', 'glTF ではない')
    ok(not any(m.startswith('M_SR_Line_') for m in mats), '輪郭線の殻が残っている')
    ok(all('VRMC_materials_mtoon' in m['extensions'] for m in mats.values()), 'MToon でない材質がある')
    ok(mats['M_SR_Cornea'].get('alphaMode') == 'BLEND' and 'baseColorTexture' in mats['M_SR_Cornea']['pbrMetallicRoughness'], '角膜が透明でない（目が白くなる）')
    ex = {**v['expressions']['preset'], **v['expressions']['custom']}
    for e in [*EXPRESSIONS, 'blinkLeft', 'blinkRight', *CUSTOM]:
        ok(ex[e].get('morphTargetBinds'), '表情に形が割り当てられていない: ' + e)
    ok(v['lookAt']['type'] == 'bone' and {'leftEye', 'rightEye'} <= set(v['humanoid']['humanBones']), '視線')
    ok(len(sp['springs']) == springs and all(len(s['joints']) >= 3 for s in sp['springs']), '揺れ')
    kind = sorted(k for n in g['nodes'] for k in n.get('extensions', {}).get('VRMC_node_constraint', {}).get('constraint', {}))
    ok(kind == ['aim', 'aim', 'roll', 'roll'], f'補助の骨の連動（二の腕の振りとすそ）: {kind}')
    tri = sum(g['accessors'][p['indices']]['count'] // 3 for m in g['meshes'] for p in m['primitives'])
    print('VRM: 三角', tri, '材質', len(mats), '骨（人型）', len(v['humanoid']['humanBones']), '表情', len(ex), '揺れ', len(sp['springs']), '検査 OK')
