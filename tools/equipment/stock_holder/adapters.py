"""装着テスト（docs/25）。共通の受け金具と、手首・腰・胸の仮のアダプター、大きさの分かる人体の模型。どれも仮の形。

- Adapter_Receiver: 本体の裏のレール（あり溝）に上から差し込む受け金具。どのアダプターもこれを使う（ねじ穴 20 × 16 mm）。
- Adapter_Wrist・Adapter_Waist・Adapter_Chest: 受け金具の裏に付ける。
- Wear_Test: 人体の模型と、3 か所に置いた写し（本体は同じ部品のリンク）。
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

import modelkit as mk
from design import CORE

CX, CZ = CORE.x, CORE.z
BACK = 14.0        # 受け金具の裏の面（y）
CLEAR = 0.25       # レールとのすきま
WRIST = (34.5, 34.0)  # 手首の板の半径（横・奥行き）


def plain(name, color, rough, metal=0.0, weave=False, coat=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    b.inputs["Coat Weight"].default_value = coat
    m.diffuse_color = (*color, 1)
    if weave:
        # 織りの目（UV は mm。長さ × 幅）。
        uv = nt.nodes.new("ShaderNodeUVMap")
        a, c = nt.nodes.new("ShaderNodeTexWave"), nt.nodes.new("ShaderNodeTexWave")
        for w, d, s in ((a, 'X', 0.55), (c, 'Y', 0.42)):
            w.bands_direction = d
            w.inputs["Scale"].default_value = s
            nt.links.new(uv.outputs[0], w.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMath")
        mix.operation = 'MULTIPLY'
        nt.links.new(a.outputs["Fac"], mix.inputs[0])
        nt.links.new(c.outputs["Fac"], mix.inputs[1])
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = 0.6
        bump.inputs["Distance"].default_value = 0.3
        nt.links.new(mix.outputs[0], bump.inputs["Height"])
        nt.links.new(bump.outputs[0], b.inputs["Normal"])
        ramp = nt.nodes.new("ShaderNodeMix")
        ramp.data_type = 'RGBA'
        ramp.inputs["A"].default_value = (*[v * 0.45 for v in color], 1)
        ramp.inputs["B"].default_value = (*[v * 1.6 for v in color], 1)
        nt.links.new(mix.outputs[0], ramp.inputs["Factor"])
        nt.links.new(ramp.outputs["Result"], b.inputs["Base Color"])
    return m


def put(bm, name, target, material, bevel=0.0, seg=2, cuts=(), smooth=35):
    """網を部品にして集まりに入れる。角の丸めは付けたまま残す（.blend で直せるように）。"""
    if bm.loops.layers.uv.active is None:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    target.objects.link(o)
    me.materials.append(material)
    if cuts:
        for i, c in enumerate(cuts):
            bmesh.ops.recalc_face_normals(c, faces=c.faces)
            cm = bpy.data.meshes.new(f"{name}_Cut{i}")
            c.to_mesh(cm)
            c.free()
            co = bpy.data.objects.new(f"{name}_Cut{i}", cm)
            target.objects.link(co)
            mod = o.modifiers.new("Cut", 'BOOLEAN')
            mod.operation, mod.object, mod.solver = 'DIFFERENCE', co, 'EXACT'
        bpy.context.view_layer.update()
        done = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        for mod in list(o.modifiers):
            bpy.data.objects.remove(mod.object, do_unlink=True)
        o.modifiers.clear()
        o.data = done
        done.name = name
    if bevel > 0:
        b = o.modifiers.new("Bevel", 'BEVEL')
        b.width, b.segments, b.limit_method, b.angle_limit = bevel, seg, 'ANGLE', math.radians(32)
        b.harden_normals = True
    for p in o.data.polygons:
        p.use_smooth = True
    o.data.set_sharp_from_angle(angle=math.radians(smooth))
    return o


def smooth_line(points, step=2.0, closed=False):
    """3 次元の点を通るなめらかな線。"""
    p = np.array(points, float)
    n = len(p)
    out = []
    for i in range(n if closed else n - 1):
        a, b, c, d = (p[(i + k) % n] if closed else p[min(max(i + k, 0), n - 1)] for k in (-1, 0, 1, 2))
        for t in np.linspace(0, 1, max(2, int(np.linalg.norm(c - b) / step)), endpoint=False):
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    if not closed:
        out.append(p[-1])
    return np.array(out)


def strap(path, side, width, thick, closed=False, round_end=False):
    """帯。path に沿い、side（幅の向き。1 つか点ごと）へ width、厚さ thick。UV は長さと幅（mm）。"""
    path = np.array(path, float)
    n = len(path)
    side = np.broadcast_to(np.array(side, float), (n, 3)).copy()
    t = (np.roll(path, -1, 0) - np.roll(path, 1, 0)) if closed else np.gradient(path, axis=0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    side -= t * (side * t).sum(1, keepdims=True)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    up = np.cross(t, side)
    at = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))])
    w = np.full(n, width / 2)
    if round_end:
        w *= np.sqrt(np.clip(1 - (1 - np.clip(np.minimum(at, at[-1] - at) / (width * 0.35), 0, 1)) ** 2, 0.12, 1))
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    h, e = thick / 2, min(thick * 0.3, 0.8)
    rings = []
    for i in range(n):
        prof = [(-w[i], -h + e), (-w[i] + e, -h), (w[i] - e, -h), (w[i], -h + e), (w[i], h - e), (w[i] - e, h), (-w[i] + e, h), (-w[i], h - e)]
        rings.append(([bm.verts.new(path[i] + side[i] * a + up[i] * b) for a, b in prof], [a for a, _ in prof]))
    for i in range(n if closed else n - 1):
        (a, u), (b, v) = rings[i], rings[(i + 1) % n]
        s0, s1 = at[i], at[i + 1] if i + 1 < n else at[i] + float(np.linalg.norm(path[0] - path[-1]))
        for k in range(8):
            q = (k + 1) % 8
            f = bm.faces.new((a[k], a[q], b[q], b[k]))
            for loop, c in zip(f.loops, ((s0, u[k]), (s0, u[q]), (s1, v[q]), (s1, v[k]))):
                loop[uv].uv = c
    if not closed:
        bm.faces.new(rings[0][0][::-1])
        bm.faces.new(rings[-1][0])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def bolt(name, x, z, y, target, mat, r=2.0, back=False):
    s = -1 if back else 1
    head = mk.lathe([(0, 0.0), (r, 0.0), (r, -0.9 * s), (r - 0.4, -1.3 * s), (0, -1.3 * s)], (x, y, z), Vector((0, 1, 0)), 20)
    put(head, name, target, mat, bevel=0.1, seg=1, cuts=[mk.cyl((x, y - 0.5 * s, z), (x, y - 3 * s, z), r * 0.55, 6)])


def receiver(c, m):
    """レールを抱く C の形の受け金具。前の面（y 7.6）から裏の面（BACK）まで。"""
    z0, z1 = CZ - 12.4, CZ + 11.0
    a, b = 7.6 + CLEAR, 10.0 + CLEAR
    outer = 13.6
    prof = [(-outer, 7.7), (-a, 7.7), (-b, 9.65), (-b, 10.3 + CLEAR), (b, 10.3 + CLEAR), (b, 9.65), (a, 7.7), (outer, 7.7), (outer, BACK - 1.4), (outer - 1.4, BACK), (-outer + 1.4, BACK), (-outer, BACK - 1.4)]
    bm = mk.extrude([(CX + x, y) for x, y in prof], 'z', z0, z1)
    holes = [mk.cyl((CX + x, 9, CZ - 0.7 + z), (CX + x, 16, CZ - 0.7 + z), 1.25, 16) for x in (-10.0, 10.0) for z in (-8.0, 8.0)]
    put(bm, "AD_Receiver", c, m["shell"], bevel=0.35, cuts=holes)
    # 端子の相手（本体のレールの端子に触れる）と、つめの受け。
    put(mk.box((CX, 10.75, CZ - 2.6), (12.4, 0.5, 3.4)), "AD_Receiver_Contact", c, m["metal"], bevel=0.15, seg=1)
    put(mk.box((CX, 12.3, z1 + 0.5), (9.0, 2.2, 1.6)), "AD_Receiver_Catch", c, m["metal"], bevel=0.3)


def wrist(c, m):
    """前腕の外側に沿う曲がった板と、1 本のベルト。腕の軸は z。"""
    a, b, y = WRIST[0], WRIST[1], BACK + 3.4
    center = Vector((CX, y + b, CZ))

    def arc(d0, d1, off, n):
        q = np.radians(np.linspace(d0, d1, n))
        return [(center.x + (a + off) * math.sin(t), center.y - (b + off) * math.cos(t), CZ - 0.7) for t in q]
    put(strap(arc(-66, 66, 0.0, 45), (0, 0, 1), 46, 3.0, round_end=True), "AD_Wrist_Shell", c, m["shell"])
    put(strap(arc(-60, 60, -2.0, 41), (0, 0, 1), 41, 1.4, round_end=True), "AD_Wrist_Pad", c, m["rubber"])
    put(mk.box((CX, BACK + 1.6, CZ - 0.7), (26, 3.4, 22)), "AD_Wrist_Base", c, m["shell"], bevel=0.8)
    put(strap(arc(52, 308, 0.9, 90), (0, 0, 1), 24, 1.8), "AD_Wrist_Strap", c, m["strap"])
    # 板の両端の、ベルトを通す金具。
    for i, d in enumerate((-61, 61)):
        t = math.radians(d)
        p = Vector((center.x + (a + 2.4) * math.sin(t), center.y - (b + 2.4) * math.cos(t), CZ - 0.7))
        turn = Matrix.Rotation(math.atan2(b * math.sin(t), a * math.cos(t)), 3, 'Z')
        put(mk.box(p, (5.0, 2.0, 31), turn), f"AD_Wrist_Bar{i}", c, m["metal"], bevel=0.6)


def waist(c, m):
    """腰のベルト（幅 40 mm まで）に上から掛けるクリップ。"""
    x0 = BACK + 1.7
    line = [(x0, -24), (x0, 0), (x0, 19)]
    turn = [(x0 + 4.6 - 4.6 * math.cos(t), 21 + 4.6 * math.sin(t)) for t in np.linspace(0, math.pi, 13)]
    back = [(x0 + 9.2, 18), (x0 + 9.0, 0), (x0 + 8.4, -20), (x0 + 9.6, -25), (x0 + 11.8, -28.5)]
    path = [(CX, y, CZ + z) for y, z in line + turn + back]
    put(strap(smooth_line(path, 1.2), (1, 0, 0), 34, 3.2, round_end=False), "AD_Waist_Clip", c, m["shell"], smooth=40)
    put(mk.box((CX, BACK + 0.4, CZ - 0.7), (26, 1.6, 22)), "AD_Waist_Base", c, m["shell"], bevel=0.4)
    for i, (x, z) in enumerate(((-13.6, -19), (13.6, -19), (-13.6, 15), (13.6, 15))):
        bolt(f"AD_Waist_Rivet{i}", CX + x, CZ + z, BACK + 0.1, c, m["metal"], 1.7)


def chest(c, m):
    """胸の帯（幅 38 mm）を通す 2 つの細長い穴のある板。帯は板の裏を通り、上下の桟の前へ出る。"""
    w, h = 50.0, 78.0
    plate = mk.extrude([(CX + x, CZ + z) for x, z in mk.rounded(w, h, 7, 6, 0, 0)], 'y', BACK, BACK + 3.0)
    cuts = [mk.extrude([(CX + x, CZ + z) for x, z in mk.rounded(40.5, 5.6, 2.0, 4, 0, s * 29.0)], 'y', BACK - 1, BACK + 5) for s in (-1, 1)]
    put(plate, "AD_Chest_Plate", c, m["shell"], bevel=0.7, cuts=cuts)
    for i, (x, z) in enumerate(((-20, -20.5), (20, -20.5), (-20, 20.5), (20, 20.5))):
        bolt(f"AD_Chest_Rivet{i}", CX + x, CZ + z, BACK + 0.1, c, m["metal"], 1.9)
    path = chest_strap(70)
    put(strap(smooth_line(path, 1.5), (1, 0, 0), 38, 1.8), "AD_Chest_Strap", c, m["strap"])


def chest_strap(reach):
    y = BACK + 4.4
    half = [(y, 0), (y, 22), (y - 0.6, 26), (BACK - 0.2, 31.5), (BACK - 1.6, 35), (BACK - 1.0, 39), (BACK + 2.2, 44), (y, 52)]
    up = half + ([(y, reach)] if reach > 56 else [])
    return [(CX, a, CZ - z) for a, z in up[::-1]] + [(CX, a, CZ + z) for a, z in up[1:]]


# ---------------------------------------------------------------- 人体の模型（大きさを見るだけの、顔のない人台）

def mannequin(c, mat):
    """人台を置き、体の面を調べる木を返す。形は Blender Studio の Human Base Meshes（CC0）の男性の基本形から（単位 0.1 mm、原点はへその高さ）。"""
    z = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), "mannequin.npz"))
    v, f, part, names = z["v"] / 10.0, z["f"], z["part"], list(z["names"])
    for k, name in enumerate(names):
        faces = f[part == k]
        used, index = np.unique(faces[faces >= 0], return_inverse=True)
        me = bpy.data.meshes.new("WT_" + name)
        lens = (faces >= 0).sum(1)
        me.from_pydata(v[used].tolist(), [], [q.tolist() for q in np.split(index, np.cumsum(lens)[:-1])])
        me.materials.append(mat)
        me.shade_smooth()
        c.objects.link(bpy.data.objects.new("WT_" + name, me))
    body = np.isin(part, [names.index(n) for n in ("chest", "belly", "pelvis", "shoulder.L", "neck")])
    return BVHTree.FromPolygons(v.tolist(), [[int(i) for i in q if i >= 0] for q in f[body]])


def hull(points):
    """平面の点を囲む凸な線（反時計回り）。"""
    p = sorted(map(tuple, points))

    def half(q):
        out = []
        for a in q:
            while len(out) > 1 and (out[-1][0] - out[-2][0]) * (a[1] - out[-2][1]) - (out[-1][1] - out[-2][1]) * (a[0] - out[-2][0]) <= 0:
                out.pop()
            out.append(a)
        return out[:-1]
    return np.array(half(p) + half(p[::-1]))


def resample(p, step, closed=False):
    p = np.vstack([p, p[:1]]) if closed else np.asarray(p, float)
    at = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    n = max(3, int(at[-1] / step))
    t = np.linspace(0, at[-1], n, endpoint=not closed)
    return np.stack([np.interp(t, at, p[:, k]) for k in range(p.shape[1])], 1)


def soften(p, times, closed=False):
    """角をならす。"""
    for _ in range(times):
        if closed:
            p = (np.roll(p, 1, 0) + 2 * p + np.roll(p, -1, 0)) / 4
        else:
            p = np.vstack([p[:1], (p[:-2] + 2 * p[1:-1] + p[2:]) / 4, p[-1:]])
    return p


def instance(name, source, target, matrix):
    o = bpy.data.objects.new(name, None)
    o.instance_type = 'COLLECTION'
    o.instance_collection = source
    o.matrix_world = matrix
    o.empty_display_size = 20
    target.objects.link(o)
    return o


def wear(c, sources, m):
    """人台に 3 つ付ける（体の正面は −Y、体の左は +X）。"""
    tree = mannequin(c, m["clay"])

    def hit(start, way):
        q = tree.ray_cast(Vector(start), Vector(way), 2000)[0]
        return tuple(q) if q else None

    # 胸: 左の肩から腰のベルトまでの帯。体のくぼみはまたいで張る。
    x = 74.0
    cut = [hit((x, y, z), (0, w, 0)) for z in range(-40, 440, 8) for y, w in ((-500, 1), (500, -1))] + [hit((x, y, 700), (0, 0, -1)) for y in range(-140, 110, 6)]
    line = resample(hull([(q[1], q[2]) for q in cut if q]), 6, True)
    # 前の下（ベルトの高さ）から始めて、上へ、肩を越えて背中の下へ。
    line = np.roll(line, -int(np.argmin(np.abs(line[:, 1] + 30) + (line[:, 0] > 0) * 1e4)), 0)
    if line[10, 1] < line[0, 1]:
        line = np.roll(line[::-1], 1, 0)
    top = int(np.argmax(line[:, 1]))
    line = line[:top + int(np.argmin(np.abs(line[top:, 1] - 60)))]
    line = soften(line, 6)
    along = np.gradient(line, axis=0)
    along /= np.linalg.norm(along, axis=1, keepdims=True)
    normal = np.stack([-along[:, 1], along[:, 0]], 1)
    # 体は横にも丸いので、帯の幅の向きを面に合わせる。
    side = []
    for (y, z), n in zip(line, normal):
        d = [tree.ray_cast(Vector((x + e, y + n[0] * 90, z + n[1] * 90)), Vector((0, -n[0], -n[1])), 200)[3] for e in (-16, 16)]
        d = [90.0 if v is None else v for v in d]
        rise = np.clip(d[0] - d[1], -30, 30)
        side.append((32.0, n[0] * rise, n[1] * rise))
    side = soften(np.array(side), 40)
    line = line + normal * 2.4
    k = int(np.argmin(np.abs(line[:, 1] - 285) + (np.arange(len(line)) > top) * 1e4))
    right = Vector(side[k]).normalized()
    up = Vector((0, *along[k]))
    up = (up - right * up.dot(right)).normalized()
    # 部品の向き: 横 = 体の左、奥（+y）= 体の中へ、上 = 帯に沿って上。
    place = Matrix.Translation((x, *line[k])) @ Matrix((right, up.cross(right), up)).transposed().to_4x4() @ Matrix.Translation((-CX, -(BACK + 5.4), -CZ))
    for n in ("body", "receiver", "chest"):
        instance("WT_Chest_" + n, sources[n], c, place)
    ends = [place @ Vector((CX, BACK + 4.4, CZ + d)) for d in (-69.0, 69.0)]
    reach = 78 // 6
    whole = np.column_stack([np.full(len(line), x), line])
    for name, end, way in (("WT_Chest_Strap_Low", ends[0], -1), ("WT_Chest_Strap_Up", ends[1], 1)):
        index = np.arange(k + way * reach, len(line) if way > 0 else -1, way)
        path, wide = whole[index].copy(), side[index].copy()
        # アダプターの帯の端から、体に沿う線へなめらかに寄せる。
        far = np.arange(len(path)) / 24.0
        ease = np.where(far < 1, (1 - far) ** 2 * (1 + 2 * far), 0)[:, None]
        path += (np.array(end + up * way * 7) - path[0]) * ease
        wide += (np.array(right) * 32 - wide[0]) * ease
        path, wide = np.vstack([np.array(end - up * way * 1.0), path]), np.vstack([np.array(right) * 32, wide])
        put(strap(path[::way], wide[::way], 38, 1.8), name, c, m["strap"])

    # 腰: 右の前寄りに、ベルトへ掛けて。
    h = -34.0
    ring = [hit((900 * math.cos(q), 900 * math.sin(q) - 10, h + d), (-math.cos(q), -math.sin(q), 0)) for q in np.linspace(0, 2 * math.pi, 180, endpoint=False) for d in (-14, 14)]
    belt = soften(resample(hull([q[:2] for q in ring if q]), 6, True), 6, True)
    t = np.roll(belt, -1, 0) - np.roll(belt, 1, 0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    belt = belt + np.stack([t[:, 1], -t[:, 0]], 1) * 3.0
    put(strap(np.column_stack([belt, np.full(len(belt), h)]), (0, 0, 1), 40, 4.0, closed=True), "WT_Belt", c, m["belt"])
    k = int(np.argmin(np.abs(belt[:, 0]) + (belt[:, 1] > 0) * 1e4))
    put(mk.box((0, belt[k, 1] - 3.4, h), (50, 4, 47)), "WT_Belt_Buckle", c, m["metal"], bevel=1.6)
    k = int(np.argmin(np.abs(belt[:, 0] + 84) + (belt[:, 1] > 0) * 1e4))
    place = Matrix.Translation((*belt[k], h)) @ Matrix.Rotation(math.atan2(t[k, 1], t[k, 0]), 4, 'Z') @ Matrix.Translation((-CX, -(BACK + 6.3), -CZ + 1))
    for n in ("body", "receiver", "waist"):
        instance("WT_Waist_" + n, sources[n], c, place)

    # 前腕: 手首の少し上の外側。装置の上が肘を向く（腕を下ろすと正しい向きに見える）。
    axis = Vector((0.38334, -0.18402, -0.90509)).normalized()
    mid = Vector((361.7, 24.8, 42.2)) + axis * 74
    out = Vector((0.42, -0.9, 0))
    out = (out - axis * out.dot(axis)).normalized()
    side = (-out).cross(-axis)
    place = Matrix.Translation(mid) @ Matrix((side, -out, -axis)).transposed().to_4x4() @ Matrix.Translation((-CX, -(BACK + 3.4 + WRIST[1]), -CZ))
    for n in ("body", "receiver", "wrist"):
        instance("WT_Wrist_" + n, sources[n], c, place)


def build(root, made, mats):
    scene = bpy.context.scene.collection
    m = {"shell": plain("M_AD_Shell", (0.022, 0.024, 0.028), 0.46), "metal": mats["M_SH_Metal_Dark"], "rubber": plain("M_AD_Rubber", (0.014, 0.014, 0.015), 0.8),
         "strap": plain("M_AD_Strap", (0.05, 0.053, 0.06), 0.85, weave=True), "belt": plain("M_AD_Belt", (0.035, 0.03, 0.028), 0.6, weave=True),
         "clay": plain("M_WT_Clay", (0.42, 0.42, 0.43), 0.62)}
    m["metal"] = plain("M_AD_Metal", (0.30, 0.31, 0.33), 0.35, 1.0)
    made = {"body": bpy.data.collections["StockHolder_Body"]}
    top = bpy.data.collections.new("Adapters_Provisional")
    scene.children.link(top)
    for name, make in (("receiver", receiver), ("wrist", wrist), ("waist", waist), ("chest", chest)):
        c = bpy.data.collections.new("Adapter_" + name.capitalize())
        top.children.link(c)
        make(c, m)
        made[name] = c
    c = bpy.data.collections.new("Wear_Test")
    scene.children.link(c)
    wear(c, made, m)
    for c in (*top.children, c):
        c.hide_viewport = c.hide_render = True
