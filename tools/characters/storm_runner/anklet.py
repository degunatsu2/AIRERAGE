"""左足首のストックホルダーを留める足首の帯（docs/25 6 章・docs/26 8 章）。

    blender -b --factory-startup -P anklet.py -- 出力のフォルダ [確認の絵のフォルダ]

StormRunner.blend の靴下の面を測り、その形に沿う板（ストックホルダーの裏のレールを受ける）・織りのベルト・留め具を作って、FBX と絵を書き出す。
- 形は元の姿勢のモデルと同じ場所にある。Unity では、すねの骨の子にするだけで合う。
- SOCKET_StockHolder: ストックホルダーのプレハブを置く所（Z = 表の向き、Y = 上）。大きさは SCALE 倍。
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
sys.path[:0] = [HERE, os.path.join(ROOT, 'tools', 'characters', 'kit')]
MODEL = os.path.join(ROOT, 'Art', 'StormRunner', 'StormRunner.blend')
HOLDER = os.path.join(ROOT, 'Art', 'StockHolder', 'StockHolder.blend')

SCALE = .86                 # ストックホルダーの大きさ（足首は細いので少し小さく。docs/25 6 章の 85〜90%）
CENTER_Z = .168             # 帯の真ん中の高さ（m。くるぶしの上、靴下の中ほど）
FORWARD = 28.0              # 外側の真横から前へ回す角度（度。横からも正面からも核が見える）
RAIL = 10.0                 # ストックホルダーの裏のレールの外の面（mm。design.py）
MOUNT = (0.0, 0.0)          # レールの真ん中（mm。core の位置。main で読む）
PAD, SHELL, BELT = .0012, .0024, .0018      # クッション・板・ベルトの厚さ（m）

# 絵の区画（u の始まり・終わり、v の始まり・終わり）。1 枚の小さな絵に、ベルト・板・金具・クッションを並べる。
CELLS = dict(belt=(0, 1, .52, 1), shell=(.02, .46, .02, .48), metal=(.52, .72, .02, .48), rubber=(.78, .98, .02, .48))
TURQUOISE, TURQUOISE_SHADE = '14D8C6', '0591A0'      # 上着の青緑（scene.py の FLAT・SHADE と同じ）
COLORS = dict(belt=('2A3150', '171B36'), shell=('D5DAE6', '8E96B4'), metal=('6C7489', '3C4259'), rubber=('23262E', '101218'))


def surface():
    """靴下と足の面（元の姿勢。世界の座標）。"""
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    o = bpy.data.objects['SR_Socks'].evaluated_get(dg)
    m = o.matrix_world
    v = [m @ q.co for q in o.data.vertices]
    keep = [p for p in o.data.polygons if all(v[i].x > 0 for i in p.vertices)]
    return BVHTree.FromPolygons(v, [tuple(p.vertices) for p in keep])


class Leg:
    """すねの面。高さ z と向き a（度。0 = 外側の真横、+ = 前）から、面の点を返す。"""

    def __init__(self, tree):
        self.tree = tree
        self.at = {}

    def axis(self, z):
        return Vector((.0888, .0372, z))

    def point(self, a, z, off):
        t = math.radians(a)
        d = Vector((math.cos(t), -math.sin(t), 0))
        # 織りやしわを拾わないように、上下と左右の近い所をならす
        total = 0.0
        for da, dz, w in ((0, 0, 2), (-7, 0, 1), (7, 0, 1), (0, -.006, 1), (0, .006, 1)):
            total += w * self.radius(a + da, z + dz)
        return self.axis(z) + d * (total / 6 + off), d

    def radius(self, a, z):
        k = (round(a, 2), round(z, 5))
        if k not in self.at:
            t = math.radians(a)
            d = Vector((math.cos(t), -math.sin(t), 0))
            c = self.axis(z)
            hit = self.tree.ray_cast(c + d * .2, -d)
            self.at[k] = .2 - hit[3] if hit[0] else .03
        return self.at[k]


class Mesh:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new('UVMap')

    def face(self, vs, uvs):
        f = self.bm.faces.new(vs)
        for l, c in zip(f.loops, uvs):
            l[self.uv].uv = c
        return f

    def sheet(self, grid, inner, cell, closed=False):
        """外の面 grid と内の面 inner（[列][行] の点）をふちでつないだ板。"""
        u0, u1, v0, v1 = CELLS[cell]
        n, m = len(grid), len(grid[0])
        a = [[self.bm.verts.new(p) for p in col] for col in grid]
        b = [[self.bm.verts.new(p) for p in col] for col in inner]

        def uv(i, j):
            return u0 + (u1 - u0) * i / (n if closed else n - 1), v0 + (v1 - v0) * j / (m - 1)
        for i in range(n if closed else n - 1):
            k = (i + 1) % n
            for j in range(m - 1):
                c = (uv(i, j), uv(i + 1, j), uv(i + 1, j + 1), uv(i, j + 1))
                self.face((a[i][j], a[k][j], a[k][j + 1], a[i][j + 1]), c)
                self.face((b[i][j + 1], b[k][j + 1], b[k][j], b[i][j]), c[::-1])
            for j, s in ((0, 1), (m - 1, -1)):
                q = (a[i][j], b[i][j], b[k][j], a[k][j])
                c = (uv(i, j), uv(i, j), uv(i + 1, j), uv(i + 1, j))
                self.face(q[::s], c[::s])
        if not closed:
            for i, s in ((0, -1), (n - 1, 1)):
                for j in range(m - 1):
                    q = (a[i][j], b[i][j], b[i][j + 1], a[i][j + 1])
                    c = (uv(i, j), uv(i, j), uv(i, j + 1), uv(i, j + 1))
                    self.face(q[::s], c[::s])

    def block(self, m, size, cell, bevel=.0006):
        """向き m（列 = 横・奥・上、原点 = 真ん中）の、角を丸めた箱。"""
        x, y, z = (s / 2 for s in size)
        part = bmesh.new()
        bmesh.ops.create_cube(part, size=1, matrix=Matrix.Diagonal((*size, 1)))
        bmesh.ops.bevel(part, geom=part.edges[:], offset=min(bevel, x * .8, y * .8, z * .8), segments=2, affect='EDGES', profile=.5)
        u0, u1, v0, v1 = CELLS[cell]
        verts = {}
        for v in part.verts:
            verts[v] = self.bm.verts.new(m @ v.co)
        for f in part.faces:
            uvs = [(u0 + (u1 - u0) * (.5 + .4 * v.co.x / max(x, 1e-6)), v0 + (v1 - v0) * (.5 + .4 * v.co.z / max(z, 1e-6))) for v in f.verts]
            self.face([verts[v] for v in f.verts], uvs)
        part.free()

    def done(self, name, material):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        for p in me.polygons:
            p.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(50))
        # 頂点の色: R = 輪郭線の太さ、G = 影を出しにくくする度合い（シェーダー Airerage/CharacterToon）
        c = me.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        c.data.foreach_set('color', np.tile(np.array((1, 0, 0, 1), np.float32), len(me.loops)))
        me.materials.append(material)
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        return o


def build(leg, mount):
    """帯の網と、ストックホルダーを置く向き（列 = X・Y（上）・Z（表））。"""
    m = Mesh()
    a0 = FORWARD
    # 板: 外側から前へ回した所を真ん中に、左右 58 度・上下 23 mm。四隅は丸く落とす。
    half, tall = 58.0, .023
    n, k = 33, 13
    grid, inner = [], []
    for i in range(n):
        s = -1 + 2 * i / (n - 1)
        h = tall * (1 - .42 * max(0.0, (abs(s) - .55) / .45) ** 2.2)
        out, ins = [], []
        for j in range(k):
            t = -1 + 2 * j / (k - 1)
            edge = 1 - .55 * max(0.0, (max(abs(s), abs(t)) - .86) / .14) ** 2
            p, d = leg.point(a0 + s * half, CENTER_Z + t * h, PAD + SHELL * edge)
            q, _ = leg.point(a0 + s * half, CENTER_Z + t * h, PAD)
            out.append(p)
            ins.append(q)
        grid.append(out)
        inner.append(ins)
    m.sheet(grid, inner, 'shell')
    # クッション: 板より 1.5 mm 内側に見える黒い面
    grid, inner = [], []
    for i in range(n):
        s = -1 + 2 * i / (n - 1)
        h = (tall + .0014) * (1 - .42 * max(0.0, (abs(s) - .55) / .45) ** 2.2)
        grid.append([leg.point(a0 + s * (half + 2.4), CENTER_Z + (-1 + 2 * j / 6) * h, PAD)[0] for j in range(7)])
        inner.append([leg.point(a0 + s * (half + 2.4), CENTER_Z + (-1 + 2 * j / 6) * h, -.0004)[0] for j in range(7)])
    m.sheet(grid, inner, 'rubber')
    # ベルト: 1 周。板の下では内側へもぐる。
    count = 72
    grid, inner = [], []
    for i in range(count):
        a = a0 + 360 * i / count
        under = max(0.0, 1 - max(0.0, (min(i, count - i) * 360 / count - half + 9) / 9))
        lift = .0004 - .0016 * min(1.0, under)
        grid.append([leg.point(a, CENTER_Z + (-1 + 2 * j / 6) * .0095, lift + BELT * (1 if 0 < j < 6 else .55))[0] for j in range(7)])
        inner.append([leg.point(a, CENTER_Z + (-1 + 2 * j / 6) * .0095, lift - .0006)[0] for j in range(7)])
    m.sheet(grid, inner, 'belt', closed=True)

    def frame(a, z, off):
        p, d = leg.point(a, z, off)
        up = Vector((0, 0, 1))
        side = d.cross(up).normalized()
        return Matrix(((side.x, d.x, 0, p.x), (side.y, d.y, 0, p.y), (0, 0, 1, p.z), (0, 0, 0, 1)))
    # 板の両端でベルトを通す棒と、後ろの留め具
    for s in (-1, 1):
        m.block(frame(a0 + s * (half - 6), CENTER_Z, PAD + SHELL + .0003), (.0042, .0022, .0255), 'metal')
    m.block(frame(a0 + 180, CENTER_Z, .0026), (.0150, .0030, .0235), 'metal', .0009)
    m.block(frame(a0 + 180, CENTER_Z, .0042), (.0070, .0016, .0120), 'shell', .0006)
    # レールを受ける台: ストックホルダーの裏の板と、体に沿う板の間を埋める
    t = math.radians(a0)
    d = Vector((math.cos(t), -math.sin(t), 0))
    face = max(leg.point(a0 + q, CENTER_Z + z, PAD + SHELL)[0].dot(d) for q in (-12, 0, 12) for z in (-.012, 0, .012))
    s = SCALE / 1000
    base = frame(a0, CENTER_Z, 0)
    base.translation = leg.axis(CENTER_Z) + d * (face - leg.axis(CENTER_Z).dot(d) + .0008)
    m.block(base, (.0300 * SCALE, .0052, .0270 * SCALE), 'metal', .0010)
    up = Vector((0, 0, 1))
    x = up.cross(d)
    # レールの真ん中が台の真ん中に来るように、原点（骨組みの真ん中）をずらす。レールは台へ 1.6 mm 差し込む。
    at = leg.axis(CENTER_Z) + d * (face - leg.axis(CENTER_Z).dot(d) + .0034 - .0016 + RAIL * s) - x * (-mount[0] * s) * -1 - up * mount[1] * s
    socket = Matrix(((x.x, up.x, d.x, at.x), (x.y, up.y, d.y, at.y), (x.z, up.z, d.z, at.z), (0, 0, 0, 1)))
    return m, socket


def paint(folder):
    """明るい面と影の面の絵（256 四方）。ベルトは織りの目と、真ん中の青緑の線。"""
    size = 256

    def rgb(h):
        return np.array([int(h[q:q + 2], 16) for q in (0, 2, 4)], float)
    for kind, i in (('BaseColor', 0), ('ShadeColor', 1)):
        px = np.tile(rgb(COLORS['rubber'][i]), (size, size, 1))          # 上の行から
        line = rgb((TURQUOISE, TURQUOISE_SHADE)[i])
        for cell, (u0, u1, v0, v1) in CELLS.items():
            pad = 0 if cell == 'belt' else 5
            x0, x1, y0, y1 = (int(q * size) for q in (u0, u1, 1 - v1, 1 - v0))
            px[max(0, y0 - pad):y1 + pad, max(0, x0 - pad):x1 + pad] = rgb(COLORS[cell][i])
            if cell == 'belt':
                y, x = np.mgrid[y0:y1, 0:size]
                px[y0:y1] *= np.where((x // 2 + y // 3) % 2, 1.10, .94)[..., None]
                mid = (y0 + y1) // 2
                px[mid - 13:mid + 13] *= .6
                px[mid - 11:mid + 11] = line
            elif cell == 'shell':
                # 板のふちの内側に、細い青緑の線
                px[y0 + 9:y0 + 13, x0 + 12:x1 - 12] = line
                px[y1 - 13:y1 - 9, x0 + 12:x1 - 12] = line
        im = bpy.data.images.new(kind, size, size)
        out = np.ones((size, size, 4), np.float32)
        out[..., :3] = np.clip(px[::-1], 0, 255) / 255
        im.pixels.foreach_set(out.ravel())
        im.filepath_raw = os.path.join(folder, f'T_SR_Anklet_{kind}.png')
        im.file_format = 'PNG'
        im.save()


def export(path, o, socket):
    r = Matrix.Rotation(-math.pi / 2, 4, 'X')
    e = bpy.data.objects.new('SOCKET_StockHolder', None)
    bpy.context.scene.collection.objects.link(e)
    e.matrix_world = socket
    bmesh_ = bmesh.new()
    bmesh_.from_mesh(o.data)
    bmesh.ops.triangulate(bmesh_, faces=bmesh_.faces)
    bmesh_.to_mesh(o.data)
    bmesh_.free()
    o.data.transform(r)
    o.matrix_world = r.inverted()
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    e.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'}, mesh_smooth_type='OFF', add_leaf_bones=False, bake_space_transform=False,
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS', use_custom_props=False, path_mode='STRIP', bake_anim=False,
                             colors_type='LINEAR', use_tspace=False)
    print('三角形', len(o.data.polygons))


def preview(folder, socket):
    """確認の絵: 足首に付けた所を、外・前・後ろ・内から。"""
    with bpy.data.libraries.load(HOLDER) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith('SH_') or n == 'StockHolder']
    # ストックホルダーの Blender の正面（−Y）と上（Z）を、置く所の Z と Y へ
    world = socket @ Matrix.Scale(SCALE / 1000, 4) @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
    for q in dst.objects:
        if q is None:
            continue
        bpy.context.scene.collection.objects.link(q)
    for q in dst.objects:
        if q is not None and q.parent is None:
            q.matrix_world = world @ q.matrix_world
    import scene as S
    s = bpy.context.scene
    s.render.engine, s.cycles.device, s.cycles.samples, s.cycles.use_denoising = 'CYCLES', 'CPU', 12, False
    for n, a in (('out', 90 - FORWARD), ('front', 0), ('side', 90), ('back', 180)):
        t = math.radians(a)
        c = Vector((.09, .035, .16))
        cam = bpy.data.cameras.new(n)
        cam.lens, cam.clip_end = 90, 50
        co = bpy.data.objects.new(n, cam)
        s.collection.objects.link(co)
        co.location = c + Vector((math.sin(t), -math.cos(t), .12)) * 1.0
        co.rotation_euler = (c - co.location).to_track_quat('-Z', 'Y').to_euler()
        s.camera = co
        s.render.resolution_x = s.render.resolution_y = 500
        s.render.filepath = os.path.join(folder, f'anklet_{n}.png')
        bpy.ops.render.render(write_still=True)


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    out = args[0]
    sys.path[:0] = [os.path.join(ROOT, 'tools', 'equipment', 'stock_holder'), os.path.join(ROOT, 'tools/characters')]
    from design import CORE
    bpy.ops.wm.open_mainfile(filepath=MODEL)
    material = bpy.data.materials.new('M_SR_Anklet')
    material.diffuse_color = (.2, .24, .42, 1)
    m, socket = build(Leg(surface()), (CORE.x, CORE.z))
    o = m.done('SR_Anklet', material)
    print('SOCKET', [[round(v, 4) for v in row] for row in socket])
    os.makedirs(os.path.join(out, 'Textures'), exist_ok=True)
    paint(os.path.join(out, 'Textures'))
    if len(args) > 1:
        preview(args[1], socket)
    export(os.path.join(out, 'StormRunnerAnklet.fbx'), o, socket)


main()
