"""Blender の側: 網からオブジェクトを作る、セル調の材質、光とカメラ、レンダー。"""
import math
import os
import bpy
import numpy as np
from srkit import *
from balance import HEIGHT

FLAT = dict(M_SR_Face='FFDCC5', M_SR_Skin='FFDCC5', M_SR_Eyes='F4F6FA', M_SR_Cornea='FFFFFF', M_SR_Hair='4A3A36', M_SR_Jacket='14D8C6', M_SR_Shirt='F6F7FB', M_SR_Shorts='22305A',
            M_SR_Compression='23262E', M_SR_Socks='F7F8FC', M_SR_Shoes='BDEB12')
SHADE = dict(M_SR_Face='F0B09C', M_SR_Skin='F0B09C', M_SR_Eyes='C9CDE4', M_SR_Hair='241C26', M_SR_Jacket='0591A0', M_SR_Shirt='C5C9E6', M_SR_Shorts='121A38',
             M_SR_Compression='101218', M_SR_Socks='C6CAE6', M_SR_Shoes='66B40C')
# 輪郭線の色。黒 1 色にせず、その部分の色を深くした色にする（docs/26 の 2.6）
LINES = dict(M_SR_Face='9C5448', M_SR_Skin='9C5448', M_SR_Hair='1F171C', M_SR_Jacket='07525E', M_SR_Shirt='6A7192', M_SR_Shorts='0D1430',
             M_SR_Compression='08090D', M_SR_Socks='6A7192', M_SR_Shoes='33550C', M_SR_Gear='14161F')


# 両面を描く材質。面が縮んで裏返る所（腕を前で組んだときのわきの前、口を閉じたときの口の角、折り込んだ親指の付け根）は、片面だと裏の輪郭線が見える
BOTH_SIDES = ('M_SR_Jacket', 'M_SR_Shorts', 'M_SR_Face', 'M_SR_Skin')
# 影を落とさない部品。顔に落ちる髪の影と、スパッツに落ちるショーツの影は絵に描いてある（ショーツは、片方のすそがもう片方へ落とす影が染みに見える）
NO_SHADOW = ('SR_Hair_Bangs', 'SR_Hair_Strands', 'SR_Eyes', 'SR_Shorts')
# 自分の影のざらつきを防ぐために、影を調べる点を面から離す距離（m）
SHADOW_OFFSET = dict(SR_Body=.012, SR_Jacket=.03)
# 明るい面と影の面の境目（光の当たり方 0〜1）。目と口は塗り分けない
EDGE = dict(M_SR_Face=.04, M_SR_Skin=.24, M_SR_Eyes=-1.0, M_SR_Hair=.30, M_SR_Jacket=.34, M_SR_Shirt=.30, M_SR_Shorts=.32, M_SR_Socks=.30, M_SR_Shoes=.32, M_SR_Gear=.30)

# 境目のぼかしの幅。肌と髪ははっきり、布はやわらかく（手本の袖も、しわの片側だけがはっきりして、ほかはなだらかに消える）
SOFT = dict(M_SR_Jacket=.07, M_SR_Shirt=.06, M_SR_Shorts=.05, M_SR_Socks=.04, M_SR_Gear=.03)
SOFT_ELSE = .022


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c] + [1.0]


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def collection(name, parent=None):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        (parent or bpy.context.scene.collection).children.link(c)
    return c


def toon_group():
    """1 本の光で明るい面と影の面を塗り分ける組（境目の幅は少しだけぼかす）。"""
    g = bpy.data.node_groups.get('SR_Toon')
    if g:
        return g
    g = bpy.data.node_groups.new('SR_Toon', 'ShaderNodeTree')
    s = g.interface
    for n, t, d in (('Base', 'NodeSocketColor', (1, 1, 1, 1)), ('Shade', 'NodeSocketColor', (.6, .5, .6, 1)), ('AO', 'NodeSocketFloat', 1.0),
                    ('Edge', 'NodeSocketFloat', .46), ('Soft', 'NodeSocketFloat', .022), ('Rim', 'NodeSocketFloat', 0.0)):
        k = s.new_socket(n, in_out='INPUT', socket_type=t)
        k.default_value = d
    s.new_socket('Normal', in_out='INPUT', socket_type='NodeSocketVector').hide_value = True
    s.new_socket('Shader', in_out='OUTPUT', socket_type='NodeSocketShader')
    N, L = g.nodes, g.links
    i, o = N.new('NodeGroupInput'), N.new('NodeGroupOutput')
    dif = N.new('ShaderNodeBsdfDiffuse')
    dif.inputs['Color'].default_value = (1, 1, 1, 1)
    L.new(i.outputs['Normal'], dif.inputs['Normal'])
    rgb = N.new('ShaderNodeShaderToRGB')
    L.new(dif.outputs[0], rgb.inputs[0])
    bw = N.new('ShaderNodeSeparateColor')
    L.new(rgb.outputs['Color'], bw.inputs[0])

    def math_(op, a, b=None, c=None, clamp=False):
        m = N.new('ShaderNodeMath')
        m.operation, m.use_clamp = op, clamp
        for k, v in enumerate((a, b, c)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                m.inputs[k].default_value = v
            else:
                L.new(v, m.inputs[k])
        return m.outputs[0]

    lit = math_('MULTIPLY', bw.outputs['Red'], i.outputs['AO'])
    t = math_('DIVIDE', math_('SUBTRACT', lit, math_('SUBTRACT', i.outputs['Edge'], i.outputs['Soft'])),
              math_('MULTIPLY', i.outputs['Soft'], 2.0), clamp=True)
    mix = N.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    L.new(t, mix.inputs['Factor'])
    L.new(i.outputs['Shade'], mix.inputs['A'])
    L.new(i.outputs['Base'], mix.inputs['B'])
    fr = N.new('ShaderNodeLayerWeight')
    fr.inputs['Blend'].default_value = .5
    L.new(i.outputs['Normal'], fr.inputs['Normal'])
    rim = math_('MULTIPLY', math_('MULTIPLY', math_('GREATER_THAN', fr.outputs['Facing'], .72), t), i.outputs['Rim'])
    add = N.new('ShaderNodeMix')
    add.data_type, add.blend_type = 'RGBA', 'SCREEN'
    L.new(rim, add.inputs['Factor'])
    L.new(mix.outputs['Result'], add.inputs['A'])
    add.inputs['B'].default_value = (.75, .72, .70, 1)
    em = N.new('ShaderNodeEmission')
    L.new(add.outputs['Result'], em.inputs['Color'])
    L.new(em.outputs[0], o.inputs[0])
    return g


def material(name, tex_dir=None):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    N.clear()
    out = N.new('ShaderNodeOutputMaterial')
    if name.startswith('M_SR_Line_'):
        e = N.new('ShaderNodeEmission')
        e.inputs['Color'].default_value = lin(LINES[name.replace('M_SR_Line_', 'M_SR_')])
        m.diffuse_color = lin(LINES[name.replace('M_SR_Line_', 'M_SR_')])
        L.new(e.outputs[0], out.inputs[0])
        m.use_backface_culling = True
        m.use_backface_culling_shadow = True
        m.surface_render_method = 'DITHERED'
        return m
    if name == 'M_SR_Cornea':
        cornea(m, out)
        return m
    g = N.new('ShaderNodeGroup')
    g.node_tree = toon_group()
    L.new(g.outputs[0], out.inputs[0])
    geo = N.new('ShaderNodeNewGeometry')
    L.new(geo.outputs['Normal'], g.inputs['Normal'])
    g.inputs['Base'].default_value = lin(FLAT.get(name, 'CCCCCC'))
    g.inputs['Shade'].default_value = lin(SHADE.get(name, '888888'))
    m.diffuse_color = lin(FLAT.get(name, 'CCCCCC'))
    key = name.replace('M_SR_', 'T_SR_')
    if tex_dir:
        for suffix, socket in (('_BaseColor', 'Base'), ('_ShadeColor', 'Shade'), ('_Mask', 'AO')):
            p = os.path.join(tex_dir, key + suffix + '.png')
            if os.path.exists(p):
                t = N.new('ShaderNodeTexImage')
                t.image = bpy.data.images.load(p, check_existing=True)
                if suffix == '_Mask':
                    t.image.colorspace_settings.name = 'Non-Color'
                    sp = N.new('ShaderNodeSeparateColor')
                    L.new(t.outputs['Color'], sp.inputs[0])
                    L.new(sp.outputs['Green'], g.inputs['AO'])
                else:
                    L.new(t.outputs['Color'], g.inputs[socket])
    g.inputs['Edge'].default_value = EDGE.get(name, .46)
    g.inputs['Soft'].default_value = SOFT.get(name, SOFT_ELSE)
    if name == 'M_SR_Face':
        at = N.new('ShaderNodeVertexColor')
        at.layer_name = 'SR_Mask'
        sc, su = N.new('ShaderNodeSeparateColor'), N.new('ShaderNodeMath')
        su.operation = 'SUBTRACT'
        su.inputs[0].default_value = EDGE[name]
        L.new(at.outputs['Color'], sc.inputs[0])
        L.new(sc.outputs['Green'], su.inputs[1])
        L.new(su.outputs[0], g.inputs['Edge'])
    m.use_backface_culling = name not in BOTH_SIDES                   # ゲームと同じく、BOTH_SIDES のほかは裏を描かない（裏返った面があれば、ここで見つかる）
    return m


def cornea(m, out):
    """角膜: 透明で、かすめて見たときの白い映り込みと、光の照り返しだけを足す（Airerage/CharacterCornea と同じ式）。"""
    N, L = m.node_tree.nodes, m.node_tree.links
    gl = N.new('ShaderNodeBsdfAnisotropic')
    gl.inputs['Roughness'].default_value = .22
    rgb, bw = N.new('ShaderNodeShaderToRGB'), N.new('ShaderNodeSeparateColor')
    L.new(gl.outputs[0], rgb.inputs[0])
    L.new(rgb.outputs['Color'], bw.inputs[0])
    lw = N.new('ShaderNodeLayerWeight')
    lw.inputs['Blend'].default_value = .5

    def op(o, a, b):
        k = N.new('ShaderNodeMath')
        k.operation = o
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                k.inputs[i].default_value = v
            else:
                L.new(v, k.inputs[i])
        return k.outputs[0]
    rim = op('MULTIPLY', op('POWER', lw.outputs['Facing'], 3.0), .12)
    spec = op('MULTIPLY', op('MINIMUM', bw.outputs[0], 1.0), .10)
    fac = op('MINIMUM', op('ADD', rim, spec), .6)
    tr, em, mx = N.new('ShaderNodeBsdfTransparent'), N.new('ShaderNodeEmission'), N.new('ShaderNodeMixShader')
    em.inputs['Color'].default_value = (.86, .95, 1, 1)
    L.new(fac, mx.inputs[0])
    L.new(tr.outputs[0], mx.inputs[1])
    L.new(em.outputs[0], mx.inputs[2])
    L.new(mx.outputs[0], out.inputs[0])
    m.surface_render_method = 'BLENDED'
    m.use_backface_culling = True
    m.diffuse_color = (.9, .97, 1, .15)


def to_object(m, col, tex_dir=None, outline=.0011, smooth=True, outline_skip=('M_SR_Eyes', 'M_SR_Cornea')):
    me = bpy.data.meshes.new(m.name)
    me.from_pydata(np.asarray(m.v).tolist(), [], m.f)
    for n in m.mats:
        me.materials.append(material(n, tex_dir))
    me.polygons.foreach_set('material_index', np.array(m.m, np.int32))
    uv = me.uv_layers.new(name='UVMap')
    uv.data.foreach_set('uv', np.array([c for q in m.uv for c in q], np.float32).ravel())
    me.polygons.foreach_set('use_smooth', [smooth] * len(me.polygons))
    if me.validate(verbose=False):
        print('VALIDATE', m.name, '直した面がある')
    me.update()
    if m.n is not None:
        nn = np.asarray(m.n, float)                     # 長さ 0 の所は、面から計算した法線のまま
        z = np.linalg.norm(nn, axis=1) < .5
        if z.any():
            nn = np.where(z[:, None], m.normals(), nn)
        me.normals_split_custom_set_from_vertices(nn.tolist())
    o = bpy.data.objects.new(m.name, me)
    col.objects.link(o)
    # 頂点の色: 赤 = 輪郭線の太さ、緑 = 影を出しにくくする度合い
    ones, zeros = np.ones(len(m.v)), np.zeros(len(m.v))
    thick = np.array(m.attrs.get('outline', ones), float)
    for q, k in zip(m.f, m.m):
        if m.mats[k] in outline_skip or not outline:
            thick[q] = 0
    vc = np.stack([np.clip(thick, 0, 1), np.clip(m.attrs.get('lit', zeros), 0, 1), zeros, ones], 1)
    ca = me.color_attributes.new('SR_Mask', 'FLOAT_COLOR', 'CORNER')
    ca.data.foreach_set('color', vc[np.array([i for q in m.f for i in q])].astype(np.float32).ravel())
    if m.keys:
        o.shape_key_add(name='Basis', from_mix=False)
        for k, p in m.keys.items():
            sk = o.shape_key_add(name=k, from_mix=False)
            sk.data.foreach_set('co', np.asarray(p, np.float32).ravel())
            sk.value = 0
    for k, w in m.groups.items():
        g = o.vertex_groups.new(name=k)
        w = np.asarray(w)
        for q in np.unique(np.round(w[w > 1e-3], 3)):
            g.add(np.nonzero(np.abs(np.round(w, 3) - q) < 1e-6)[0].tolist(), float(q), 'REPLACE')
    if m.name in NO_SHADOW:
        o.visible_shadow = False
    if m.name in SHADOW_OFFSET:                                         # 丸めた法線と面の向きの差で、影の境目がざらつくのを防ぐ
        o.shadow_terminator_normal_offset, o.shadow_terminator_geometry_offset = SHADOW_OFFSET[m.name], .5
    if outline:
        add_outline(o, outline, tex_dir)
    return o


def outline_group(tex_dir=None):
    """輪郭線の殻を足す節点の組: 面を写し、向きを裏返し、頂点の色の赤 × 太さだけ外へ押し出す。"""
    g = bpy.data.node_groups.get('SR_Outline')
    if g:
        return g
    g = bpy.data.node_groups.new('SR_Outline', 'GeometryNodeTree')
    g.is_modifier = True
    f = g.interface
    f.new_socket('Geometry', in_out='INPUT', socket_type='NodeSocketGeometry')
    w = f.new_socket('Width', in_out='INPUT', socket_type='NodeSocketFloat')
    w.default_value, w.subtype = .0011, 'DISTANCE'
    f.new_socket('Geometry', in_out='OUTPUT', socket_type='NodeSocketGeometry')
    N, L = g.nodes, g.links
    i, o = N.new('NodeGroupInput'), N.new('NodeGroupOutput')
    at = N.new('GeometryNodeInputNamedAttribute')
    at.data_type = 'FLOAT_COLOR'
    at.inputs['Name'].default_value = 'SR_Mask'
    sc = N.new('FunctionNodeSeparateColor')
    L.new(at.outputs['Attribute'], sc.inputs[0])
    # 太さが 0 の所には殻を作らない
    lt = N.new('FunctionNodeCompare')
    lt.data_type, lt.operation = 'FLOAT', 'LESS_THAN'
    lt.inputs['B'].default_value = .02
    L.new(sc.outputs['Red'], lt.inputs['A'])
    de = N.new('GeometryNodeDeleteGeometry')
    de.domain, de.mode = 'FACE', 'ONLY_FACE'
    L.new(i.outputs['Geometry'], de.inputs['Geometry'])
    L.new(lt.outputs['Result'], de.inputs['Selection'])
    mu = N.new('ShaderNodeMath')
    mu.operation = 'MULTIPLY'
    L.new(sc.outputs['Red'], mu.inputs[0])
    L.new(i.outputs['Width'], mu.inputs[1])
    sv = N.new('ShaderNodeVectorMath')
    sv.operation = 'SCALE'
    L.new(N.new('GeometryNodeInputNormal').outputs[0], sv.inputs[0])
    L.new(mu.outputs[0], sv.inputs['Scale'])
    sp = N.new('GeometryNodeSetPosition')
    L.new(de.outputs['Geometry'], sp.inputs['Geometry'])
    L.new(sv.outputs[0], sp.inputs['Offset'])
    fl, jo = N.new('GeometryNodeFlipFaces'), N.new('GeometryNodeJoinGeometry')
    L.new(sp.outputs['Geometry'], fl.inputs[0])
    last = fl.outputs[0]
    for n in LINES:                                       # 殻の材質を、もとの材質ごとの線の色に替える
        ms, sm = N.new('GeometryNodeMaterialSelection'), N.new('GeometryNodeSetMaterial')
        ms.inputs['Material'].default_value = material(n, tex_dir)      # 初めて作る材質にも、絵をつないでおく
        sm.inputs['Material'].default_value = material(n.replace('M_SR_', 'M_SR_Line_'))
        L.new(last, sm.inputs['Geometry'])
        L.new(ms.outputs[0], sm.inputs['Selection'])
        last = sm.outputs[0]
    L.new(last, jo.inputs[0])
    L.new(i.outputs['Geometry'], jo.inputs[0])
    L.new(jo.outputs[0], o.inputs[0])
    return g


def add_outline(o, width, tex_dir=None):
    """裏返した殻で輪郭線を出す（ゲームの中では同じ事をシェーダーで行う）。"""
    s = o.modifiers.new('Outline', 'NODES')
    s.node_group = outline_group(tex_dir)
    s[[k.identifier for k in s.node_group.interface.items_tree if k.name == 'Width'][0]] = width


def lights(col):
    d = bpy.data.lights.new('SR_KeyLight', 'SUN')
    d.energy, d.angle = math.pi, math.radians(.15)
    o = bpy.data.objects.new('SR_KeyLight', d)
    o.rotation_euler = (math.radians(48), 0, math.radians(-24))
    d.use_shadow = not os.environ.get('SR_NOSHADOW')
    d.shadow_maximum_resolution, d.shadow_filter_radius = .0003, 1.4      # 影のふちの階段をならす
    col.objects.link(o)
    w = bpy.data.worlds.new('SR_World')
    w.use_nodes = True
    bg = w.node_tree.nodes['Background']
    bg.inputs[0].default_value = (0, 0, 0, 1)
    bpy.context.scene.world = w
    return o


def key_dir(o, az, el):
    """光の向き。az は正面から本人の右（絵の左）へ何度、el は上から何度。"""
    a, e = math.radians(az), math.radians(el)
    d = np.array([math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), -math.sin(e)])
    from mathutils import Vector
    o.rotation_euler = Vector(d).to_track_quat('-Z', 'Y').to_euler()


def camera(name, eye, target, res, px_per_m=None, dist=None, shift=(0, 0)):
    """位置は、作るときの枠（身長 1.60 m）で書く。身長の倍率 balance.HEIGHT を掛けて置くので、どの身長でも同じ大きさに写る。"""
    c = bpy.data.cameras.new(name)
    o = bpy.data.objects.new(name, c)
    bpy.context.scene.collection.objects.link(o)
    from mathutils import Vector
    e, t = Vector(eye) * HEIGHT, Vector(target) * HEIGHT
    px_per_m, dist = px_per_m / HEIGHT, dist * HEIGHT if dist else None
    o.location = e
    o.rotation_euler = (t - e).to_track_quat('-Z', 'Y').to_euler()
    dist = dist or (t - e).length
    c.sensor_fit = 'HORIZONTAL' if res[0] >= res[1] else 'VERTICAL'
    big = max(res)
    c.sensor_width = c.sensor_height = 36
    c.lens = 36 * px_per_m * dist / big
    c.shift_x, c.shift_y = shift[0] / big, shift[1] / big
    c.clip_start, c.clip_end = .05, 50
    return o


def turn_camera(az, z, px_per_m, res, dist=CAM_DIST, cz=None, cx=0.0, cy=0.0):
    """本人のまわりを az 度まわった所から見るカメラ（0 正面、90 本人の左、180 後ろ）。"""
    a = math.radians(az)
    e = (cx + math.sin(a) * dist, cy - math.cos(a) * dist, cz if cz is not None else z)
    return camera(f'cam_{az}', e, (cx, cy, e[2]), res, px_per_m, dist, (0, (z - e[2]) * px_per_m))


def ref_camera(res=(IMG_W, IMG_H)):
    """立ち絵と同じ見え方のカメラ。"""
    return camera('cam_ref', (0, -CAM_DIST, CAM_Z), (0, 0, CAM_Z), res, PX_PER_M, CAM_DIST, (res[0] / 2 - IMG_CX, -(res[1] / 2 - IMG_CY)))


def setup(res, samples=8, bg='93A09E'):
    s = bpy.context.scene
    s.render.engine = 'BLENDER_EEVEE_NEXT'
    s.eevee.taa_render_samples = samples
    s.eevee.use_shadows = True
    s.eevee.use_raytracing = False
    s.render.resolution_x, s.render.resolution_y = res
    s.view_settings.view_transform = 'Standard'
    s.render.film_transparent = False
    s.render.image_settings.file_format = 'PNG'
    if s.world:
        b = s.world.node_tree.nodes['Background']
        b.inputs[0].default_value = lin(bg)
        # 背景の色が体を照らさないように、カメラからだけ見せる
        nt = s.world.node_tree
        if not nt.nodes.get('cam_only'):
            lp = nt.nodes.new('ShaderNodeLightPath')
            lp.name = 'cam_only'
            nt.links.new(lp.outputs['Is Camera Ray'], b.inputs[1])


def render(path, cam, res, samples=8):
    s = bpy.context.scene
    s.camera = cam
    s.render.resolution_x, s.render.resolution_y = res
    s.eevee.taa_render_samples = samples
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------- 骨

def armature(col, parts):
    """rig.BONES から骨組みを作り、部品（Mesh の groups を頂点グループにした物）につなぐ。"""
    import rig
    from mathutils import Vector
    d = bpy.data.armatures.new('SR_Armature')
    o = bpy.data.objects.new('SR_Armature', d)
    col.objects.link(o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT')
    for n, (pr, h, t, up) in rig.BONES.items():
        b = d.edit_bones.new(n)
        b.head, b.tail = Vector(h), Vector(t)
        b.align_roll(Vector(up))
        if pr:
            b.parent = d.edit_bones[pr]
            b.use_connect = (Vector(rig.BONES[pr][2]) - b.head).length < 1e-6 and not n.startswith('Head')
    bpy.ops.object.mode_set(mode='OBJECT')
    d.display_type = 'STICK'
    o.show_in_front = True
    for n in rig.BONES:
        q = np.array(d.bones[n].matrix_local.to_3x3())
        if np.abs(q - rig.rest(n)).max() > 1e-3:
            raise RuntimeError(f'骨の向きが式と違う: {n}')
    for sd in ('.L', '.R'):                                           # すその補助の骨は、ももに付いて動く（rig.follow と同じ）
        c = o.pose.bones['JacketHem' + sd].constraints.new('TRANSFORM')
        c.name = 'すそを押し上げる'
        c.target, c.subtarget = o, 'UpperLeg' + sd
        c.target_space = c.owner_space = 'LOCAL'
        c.map_from = c.map_to = 'ROTATION'
        c.from_min_x_rot, c.from_max_x_rot = math.radians(rig.HEM[0]), math.radians(rig.HEM[1])
        c.map_to_x_from, c.to_min_x_rot, c.to_max_x_rot = 'X', 0, math.radians(rig.HEM[2])
        c = o.pose.bones['ArmSwing' + sd].constraints.new('DAMPED_TRACK')      # 二の腕の振りだけの骨は、ひじの方を向く（VRM の aim になる）
        c.name = 'ひじの方を向く'
        c.target, c.subtarget, c.track_axis = o, 'LowerArm' + sd, 'TRACK_Y'
    for m in parts:
        m.parent = o
        md = m.modifiers.new('Armature', 'ARMATURE')
        md.object = o
        m.modifiers.move(len(m.modifiers) - 1, 0)                     # 輪郭線より先に動かす
    return o


def pose(arm, P, name):
    """rig.POSES の名前のポーズにする。地面のポーズは、靴のいちばん低い所を 0 に合わせる。"""
    import rig
    from mathutils import Matrix
    M, R = rig.solve(rig.POSES[name])
    drop = 0.0
    if name in rig.GROUND:
        drop = min(rig.deform(P[k], M)[:, 2].min() for k in ('SR_Shoe_L', 'SR_Shoe_R') if k in P)
    for pb in arm.pose.bones:
        if pb.name not in rig.BONES:                                  # VRM の書き出しで足す、揺れ骨の先だけの骨
            continue
        q = rig.rest(pb.name)
        b = np.eye(4)
        if not pb.name.startswith(rig.HELPERS):                       # 補助の骨は制約が動かす
            b[:3, :3] = q.T @ R.get(pb.name, np.eye(3)) @ q
        if pb.name == 'Hips':
            b[:3, 3] = q.T @ np.array([0, 0, -drop])
        pb.matrix_basis = Matrix(b.tolist())
    bpy.context.view_layer.update()
    return drop
