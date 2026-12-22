"""キャラクターの 3D モデルを Blender で組み立てる道具（docs/13 3.37）。

部品（Part）を 1 つずつ作り、動かす単位（node。例: Turret、Barrel、Hatch）ごとに 1 つの網へまとめて FBX に書き出す。
- 座標: +X が正面、+Y が左、+Z が上、地面が z = 0（m）。
- 角は Bevel（面取り）と WeightedNormal で整える（大きい面は平らなまま、角だけが光を拾う）。
- 同じ部品のくり返し（転輪・履帯の板・ボルト）と左右の対称の部品は、絵（UV）を共有する（instance・sym）。
- 材質は面の番号 mi（MATS の番号）で持ち、絵を描く所（paint.py）が読む。
"""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


class Part:
    """動かす単位 node に入る部品 1 つ。verts・loops などは、変換と面取りを済ませた後の配列。"""

    def __init__(self, name, node, density, share=None):
        self.name = name
        self.node = node
        self.density = density
        # UV を共有する元の部品（自分が元なら None）。
        self.share = share
        self.co = None
        self.poly_start = None
        self.poly_total = None
        self.loop_vert = None
        self.normal = None
        self.mi = None
        self.uv = None
        self.extra = None


class Kit:
    def __init__(self):
        self.parts = []
        self.nodes = {}
        self.mats = []

    # ---------------------------------------------------------------- 動かす単位

    def node(self, name, pivot, parent=None):
        self.nodes[name] = (Vector(pivot), parent)
        return name

    # ---------------------------------------------------------------- 網 → 部品

    def add(self, bm, name, node, mat, bevel=0.0, seg=2, smooth=True, density=1.0, sym=False, unique=False, angle=32.0, cuts=None, weighted=True,
            matrix=None, bevel_angle=28.0):
        """bmesh を部品にする。sym は y を反転した写しも作る（unique なら写しの絵は別に描く）。"""
        if matrix is not None:
            bm.transform(matrix)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new(name)
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        for poly in mesh.polygons:
            poly.use_smooth = smooth
        mesh.use_auto_smooth = True
        mesh.auto_smooth_angle = math.radians(angle)
        helpers = []
        for cut in cuts or []:
            helper = self._cutter(cut)
            helpers.append(helper)
            mod = obj.modifiers.new("Cut", 'BOOLEAN')
            mod.object = helper
            mod.operation = 'DIFFERENCE'
            mod.solver = 'EXACT'
        if bevel > 0:
            mod = obj.modifiers.new("Bevel", 'BEVEL')
            mod.width = bevel
            mod.segments = seg
            mod.limit_method = 'ANGLE'
            mod.angle_limit = math.radians(bevel_angle)
            mod.miter_outer = 'MITER_ARC'
            mod.use_clamp_overlap = True
        if weighted and smooth:
            mod = obj.modifiers.new("Weighted", 'WEIGHTED_NORMAL')
            mod.weight = 50
            mod.keep_sharp = True
        part = self._evaluate(obj, name, node, density)
        part.mi[:] = self.mat(mat)
        bpy.data.objects.remove(obj, do_unlink=True)
        for helper in helpers:
            bpy.data.objects.remove(helper, do_unlink=True)
        self.parts.append(part)
        if sym:
            self.mirror(part, unique)
        return part

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    @staticmethod
    def _cutter(bm):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        mesh = bpy.data.meshes.new("Cutter")
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new("Cutter", mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj

    @staticmethod
    def _evaluate(obj, name, node, density):
        bpy.context.view_layer.update()
        graph = bpy.context.evaluated_depsgraph_get()
        evaluated = obj.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        mesh.calc_normals_split()
        part = Part(name, node, density)
        n = len(mesh.vertices)
        part.co = np.empty(n * 3, np.float32)
        mesh.vertices.foreach_get("co", part.co)
        part.co = part.co.reshape(-1, 3)
        part.poly_start = np.empty(len(mesh.polygons), np.int32)
        part.poly_total = np.empty(len(mesh.polygons), np.int32)
        mesh.polygons.foreach_get("loop_start", part.poly_start)
        mesh.polygons.foreach_get("loop_total", part.poly_total)
        part.loop_vert = np.empty(len(mesh.loops), np.int32)
        mesh.loops.foreach_get("vertex_index", part.loop_vert)
        part.normal = np.empty(len(mesh.loops) * 3, np.float32)
        mesh.loops.foreach_get("normal", part.normal)
        part.normal = part.normal.reshape(-1, 3)
        part.mi = np.zeros(len(mesh.polygons), np.int32)
        evaluated.to_mesh_clear()
        return part

    # ---------------------------------------------------------------- 写し

    def mirror(self, part, unique=False):
        """y を反転した写し（面の向きも直す）。"""
        m = Part(part.name + "_L", part.node, part.density, None if unique else part)
        m.co = part.co * np.array([1, -1, 1], np.float32)
        self._reverse(part, m)
        m.normal = m.normal * np.array([1, -1, 1], np.float32)
        m.mi = part.mi.copy()
        self.parts.append(m)
        return m

    @staticmethod
    def _reverse(src, dst):
        # 面の頂点の並びを逆にする。UV を共有する写しのために、元の並びの番号 order も残す。
        order = np.empty(len(src.loop_vert), np.int32)
        for start, total in zip(src.poly_start, src.poly_total):
            order[start:start + total] = np.arange(start + total - 1, start - 1, -1)
        dst.poly_start = src.poly_start.copy()
        dst.poly_total = src.poly_total.copy()
        dst.loop_vert = src.loop_vert[order]
        dst.normal = src.normal[order]
        dst.order = order

    def instance(self, part, matrix, node=None, name=None, sym=False):
        """部品の写し（回転と移動だけ。絵を共有する）。"""
        matrix = Matrix(matrix)
        p = Part(name or part.name + "_i", node or part.node, part.density, part)
        r = np.array(matrix.to_3x3(), np.float32)
        t = np.array(matrix.translation, np.float32)
        p.co = part.co @ r.T + t
        p.poly_start = part.poly_start.copy()
        p.poly_total = part.poly_total.copy()
        p.loop_vert = part.loop_vert.copy()
        p.normal = part.normal @ r.T
        p.mi = part.mi.copy()
        p.order = None
        self.parts.append(p)
        if sym:
            m = self.mirror(p)
            m.share = p.share
        return p

    # ---------------------------------------------------------------- 数

    def triangles(self):
        return int(sum((p.poly_total - 2).sum() for p in self.parts))

    # ---------------------------------------------------------------- Blender の網へ

    def to_object(self, parts, name, uv=True, pivot=None):
        """部品をまとめて 1 つの網にする（法線はそのまま）。"""
        co, starts, totals, loops, normals, mis, uvs = [], [], [], [], [], [], []
        v = l = 0
        for p in parts:
            co.append(p.co)
            starts.append(p.poly_start + l)
            totals.append(p.poly_total)
            loops.append(p.loop_vert + v)
            normals.append(p.normal)
            mis.append(p.mi)
            uvs.append(self.uv_of(p) if uv else np.zeros((len(p.loop_vert), 2), np.float32))
            v += len(p.co)
            l += len(p.loop_vert)
        co = np.concatenate(co)
        if pivot is not None:
            co = co - np.array(pivot, np.float32)
        starts = np.concatenate(starts)
        totals = np.concatenate(totals)
        loops = np.concatenate(loops)
        mesh = bpy.data.meshes.new(name)
        mesh.vertices.add(len(co))
        mesh.vertices.foreach_set("co", co.ravel())
        mesh.loops.add(len(loops))
        mesh.loops.foreach_set("vertex_index", loops)
        mesh.polygons.add(len(starts))
        mesh.polygons.foreach_set("loop_start", starts)
        mesh.polygons.foreach_set("loop_total", totals)
        attr = mesh.attributes.new("mi", 'INT', 'FACE')
        attr.data.foreach_set("value", np.concatenate(mis))
        layer = mesh.uv_layers.new(name="UVMap")
        layer.data.foreach_set("uv", np.concatenate(uvs).ravel())
        mesh.update(calc_edges=True)
        mesh.validate(clean_customdata=False)
        mesh.polygons.foreach_set("use_smooth", np.ones(len(starts), bool))
        mesh.use_auto_smooth = True
        mesh.normals_split_custom_set(np.concatenate(normals).tolist())
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj

    def uv_of(self, part):
        if part.uv is not None:
            return part.uv
        src = part.share
        if src is None:
            return np.zeros((len(part.loop_vert), 2), np.float32)
        uv = self.uv_of(src)
        order = getattr(part, "order", None)
        return uv if order is None else uv[order]


# -------------------------------------------------------------------- 形（bmesh を返す）

def bm_from(verts, faces):
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in verts]
    for f in faces:
        bm.faces.new([vs[i] for i in f])
    return bm


def box(center, size, rot=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Diagonal((*size, 1.0))
    if rot is not None:
        m = rot.to_4x4() @ m
    bm.transform(Matrix.Translation(center) @ m)
    return bm


def convex(points):
    """点を包む凸の立体（同じ平面の三角は 1 枚にまとめる）。"""
    bm = bmesh.new()
    for p in points:
        bm.verts.new(p)
    result = bmesh.ops.convex_hull(bm, input=bm.verts)
    loose = [g for g in result["geom_interior"] + result["geom_unused"] if isinstance(g, bmesh.types.BMVert)]
    if loose:
        bmesh.ops.delete(bm, geom=list(set(loose)), context='VERTS')
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(1.0), verts=bm.verts, edges=bm.edges)
    return bm


def extrude(poly, axis, a, b):
    """2D の多角形を axis に沿って a から b まで押し出す。poly は axis 'x' なら (y, z)、'y' なら (x, z)、'z' なら (x, y)。"""
    def at(p, t):
        if axis == 'x':
            return (t, p[0], p[1])
        if axis == 'y':
            return (p[0], t, p[1])
        return (p[0], p[1], t)
    n = len(poly)
    verts = [at(p, a) for p in poly] + [at(p, b) for p in poly]
    faces = [list(range(n)), list(range(2 * n - 1, n - 1, -1))]
    faces += [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    return bm_from(verts, faces)


def frame(axis):
    """axis（向き）を z とする回転。"""
    z = Vector(axis).normalized()
    x = Vector((0, 0, 1)).cross(z)
    if x.length < 1e-5:
        x = Vector((1, 0, 0))
    x.normalize()
    y = z.cross(x)
    return Matrix((x, y, z)).transposed()


def lathe(profile, origin, axis, seg=24, closed=False, start=0.0):
    """(半径, 高さ) の線を axis のまわりに回した立体。closed は線の終わりを始めにつなぐ（輪）。"""
    bm = bmesh.new()
    m = Matrix.Translation(origin) @ frame(axis).to_4x4()
    rings = []
    for r, h in profile:
        if r <= 1e-6:
            rings.append([bm.verts.new(m @ Vector((0, 0, h)))])
        else:
            rings.append([bm.verts.new(m @ Vector((r * math.cos(start + 2 * math.pi * i / seg), r * math.sin(start + 2 * math.pi * i / seg), h)))
                          for i in range(seg)])
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    for a, b in pairs:
        if len(a) == 1 and len(b) == 1:
            continue
        for i in range(seg):
            j = (i + 1) % seg
            if len(a) == 1:
                bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1:
                bm.faces.new((a[i], b[0], a[j]))
            else:
                bm.faces.new((a[i], b[i], b[j], a[j]))
    if not closed:
        for ring in (rings[0], rings[-1]):
            if len(ring) > 1:
                bm.faces.new(ring)
    return bm


def cyl(p0, p1, r, seg=20, r1=None):
    p0, p1 = Vector(p0), Vector(p1)
    return lathe([(r, 0), (r if r1 is None else r1, (p1 - p0).length)], p0, p1 - p0, seg)


def tube(path, r, seg=8, cyclic=False, smooth_steps=0):
    """path に沿った管。smooth_steps > 0 なら、曲がり角を Catmull-Rom で丸める。"""
    pts = [Vector(p) for p in path]
    if smooth_steps > 0:
        out = []
        n = len(pts)
        count = n if cyclic else n - 1
        for i in range(count):
            p0 = pts[(i - 1) % n] if cyclic or i > 0 else pts[0]
            p1, p2 = pts[i], pts[(i + 1) % n]
            p3 = pts[(i + 2) % n] if cyclic or i + 2 < n else pts[-1]
            for k in range(smooth_steps):
                t = k / smooth_steps
                out.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
        if not cyclic:
            out.append(pts[-1])
        pts = out
    bm = bmesh.new()
    n = len(pts)
    rings = []
    up = None
    for i, p in enumerate(pts):
        a = pts[(i - 1) % n] if cyclic or i > 0 else pts[i]
        b = pts[(i + 1) % n] if cyclic or i + 1 < n else pts[i]
        t = (b - a).normalized()
        if up is None:
            up = t.orthogonal().normalized()
        up = (up - t * up.dot(t)).normalized()
        side = t.cross(up)
        rings.append([bm.verts.new(p + (up * math.cos(2 * math.pi * k / seg) + side * math.sin(2 * math.pi * k / seg)) * r) for k in range(seg)])
    pairs = list(zip(rings, rings[1:]))
    if cyclic:
        pairs.append((rings[-1], rings[0]))
    for a, b in pairs:
        for k in range(seg):
            j = (k + 1) % seg
            bm.faces.new((a[k], a[j], b[j], b[k]))
    if not cyclic:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    return bm


def merge(*bms):
    """重ねずに 1 つの bmesh にまとめる。"""
    out = bmesh.new()
    for bm in bms:
        mesh = bpy.data.meshes.new("tmp")
        bm.to_mesh(mesh)
        bm.free()
        out.from_mesh(mesh)
        bpy.data.meshes.remove(mesh)
    return out


def rounded(w, h, r, n=4, cx=0.0, cy=0.0):
    """角の丸い四角の点（反時計回り）。"""
    out = []
    for (sx, sy, a0) in ((1, -1, -90), (1, 1, 0), (-1, 1, 90), (-1, -1, 180)):
        ox, oy = cx + sx * (w / 2 - r), cy + sy * (h / 2 - r)
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            out.append((ox + r * math.cos(a), oy + r * math.sin(a)))
    return out
