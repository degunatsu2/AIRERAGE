"""ストックホルダーの共通本体の形（docs/25）。寸法はすべてここ（mm）。+X が右、+Z が上、−Y が正面。

骨組みは、偏った D 形のカラビナ。下半分に核の箱を受ける輪を持ち、上半分があき（ストックを通す所）。右の門が、かぎの先とかみ合って閉じる。
上の辺と下の辺は約 12° 傾け、ゲームの画面の斜めの札とそろえる。
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

import modelkit as mk
import shape as sh

FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Assets", "_Project", "Resources", "Fonts")

# 核の箱の中心と、門の軸・かぎの先。
CORE = Vector((-2.2, 0, -9.8))
HINGE = Vector((25.0, 0, -13.5))
NOSE = Vector((29.55, 0, 17.7))
GATE = (NOSE - HINGE).normalized()
GATE_LENGTH = (NOSE - HINGE).length
# 門を開く角度の上限（度）。これより開くと、筒が箱に当たる。
GATE_OPEN = 22.0

# 絵の材質 → 渡すときの材質。
MATERIALS = {"light": "M_SH_Metal_Light", "dark": "M_SH_Metal_Dark", "rubber": "M_SH_Metal_Dark", "accent": "M_SH_Accent", "core": "M_SH_Core_Emission",
             "glass": "M_SH_Core_Glass", "engrave": "M_SH_Engraving"}
# 動かす単位と親。門だけが動く。
PARENTS = {"SH_Accent_Gate": "SH_Lock_Gate"}

Y = (0, 1, 0)


# -------------------------------------------------------------------- 骨組み

def fillet(points, step):
    """折れ線の角を円で丸める。points は (x, z, 半径, 半分の幅, 半分の厚み)。"""
    p = [np.array(q, float) for q in points]
    out = [np.array([p[0][0], p[0][1], p[0][3], p[0][4]])]
    for i in range(1, len(p) - 1):
        a, b, c = p[i - 1][:2], p[i][:2], p[i + 1][:2]
        u, v = (a - b) / np.linalg.norm(a - b), (c - b) / np.linalg.norm(c - b)
        half = math.acos(float(np.clip(u @ v, -1, 1))) / 2
        r = p[i][2]
        t = r / math.tan(half)
        start, end = b + u * t, b + v * t
        center = b + (u + v) / np.linalg.norm(u + v) * (r / math.sin(half))
        a0 = math.atan2(*(start - center)[::-1])
        a1 = math.atan2(*(end - center)[::-1])
        turn = (a1 - a0 + math.pi) % (2 * math.pi) - math.pi
        n = max(4, int(math.ceil(abs(turn) / math.radians(7.0))))
        for k in range(n + 1):
            q = a0 + turn * k / n
            out.append(np.array([center[0] + r * math.cos(q), center[1] + r * math.sin(q), p[i][3], p[i][4]]))
    out.append(np.array([p[-1][0], p[-1][1], p[-1][3], p[-1][4]]))
    # まっすぐな所も刻み、幅と厚みを長さに沿ってなめらかに変える。
    q = np.array(out)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q[:, :2], axis=0), axis=1))])
    at = [0.0]
    for a, b in zip(s, s[1:]):
        m = max(1, int(round((b - a) / step)))
        at += list(a + (b - a) * np.arange(1, m + 1) / m)
    at = np.array(at)
    path = np.stack([np.interp(at, s, q[:, k]) for k in range(4)], 1)
    keys = [0.0]
    for i in range(1, len(p) - 1):
        near = int(np.argmin(np.linalg.norm(q[:, :2] - p[i][:2], axis=1)))
        keys.append(s[near])
    keys.append(s[-1])
    for k, col in ((2, 3), (3, 4)):
        values = [r[col] for r in p]
        j = np.clip(np.searchsorted(keys, at, side="right") - 1, 0, len(keys) - 2)
        t = np.clip((at - np.array(keys)[j]) / np.maximum(np.diff(keys)[j], 1e-6), 0, 1)
        t = t * t * (3 - 2 * t)
        path[:, k] = np.array(values)[j] * (1 - t) + np.array(values)[j + 1] * t
    return path, at


def frame_path():
    d = 5.0
    along = HINGE + GATE * 54
    path, at = fillet([(HINGE.x, HINGE.z, 0, 4.7, d), (22.6, -30.6, 11.5, 4.5, d), (-25.2, -41.0, 16.5, 4.7, d), (-27.3, 27.4, 16.0, 4.7, d),
                       (along.x, along.z, 14.5, 3.9, d), (NOSE.x, NOSE.z, 0, 3.55, 3.85)], 2.2)
    # かぎの先は、門の太さへ丸く落とす。
    end, total = path[-1].copy(), at[-1]
    keep = at < total - 1.3
    path, at = path[keep], at[keep]
    for back, cut in ((1.0, 0.0), (0.62, 0.06), (0.3, 0.24), (0.1, 0.5), (0.0, 0.85)):
        path = np.vstack([path, [end[0] + GATE.x * back, end[1] + GATE.z * back, end[2] - cut, end[3] - cut]])
        at = np.append(at, total - back)
    return path, at


def forged(path, at, pockets, rim=1.75, depth=1.45, crown=0.45, c=1.35):
    """鍛造した I 形の断面。pockets = [(始め, 終わり)] の間だけ、前後の面をくぼませる（長さ mm）。"""
    def section(i, w):
        d = path[i, 3]
        ease = 0.0
        for a, b in pockets:
            t = min(at[i] - a, b - at[i]) / 3.6
            t = min(1.0, max(0.0, t))
            ease = max(ease, math.sqrt(1 - (1 - t) ** 2))
        p = depth * ease
        q = w - c - 0.05 - (rim - c) * 1.0
        # くぼみの端は、幅も細くして丸く終わらせる。
        inner = max(0.12, q * (0.25 + 0.75 * ease)) if ease > 0 else q * 0.25
        arc = [(w - c + c * math.sin(a), -(d - c) - c * math.cos(a)) for a in (0, math.radians(30), math.radians(60), math.radians(90))]
        front = [(0.0, -d + p), (inner - 0.55 * min(1, ease), -d + p), (inner - 0.16 * min(1, ease), -d + p * 0.72), (inner, -d + p * 0.12), (inner + 0.22, -d)]
        quarter = front + arc + [(w + crown, 0.0)]
        half = quarter + [(a, -y) for a, y in quarter[-2::-1]]
        return half + [(-a, y) for a, y in half[-2:0:-1]]
    return sh.sweep(path[:, :3], section)


def on_path(path, at, s, offset=0.0):
    x = np.interp(s, at, path[:, 0])
    z = np.interp(s, at, path[:, 1])
    n, _ = sh.normals2(path, False)
    return float(x + np.interp(s, at, n[:, 0]) * offset), float(z + np.interp(s, at, n[:, 1]) * offset)


def ribbon(path, at, a, b, half, y0, y1, step=1.6):
    """骨組みの中心線に沿った細い帯（はめ込みの線）。"""
    s = np.linspace(a, b, max(3, int((b - a) / step)))
    left = [on_path(path, at, t, half) for t in s]
    right = [on_path(path, at, t, -half) for t in s]
    cap0 = [on_path(path, at, a - half * math.sin(q), half * math.cos(q)) for q in np.linspace(0, math.pi, 5)][1:-1]
    cap1 = [on_path(path, at, b + half * math.sin(q), -half * math.cos(q)) for q in np.linspace(0, math.pi, 5)][1:-1]
    return mk.extrude(left + cap1[::-1] + right[::-1] + cap0[::-1], 'y', y0, y1)


# -------------------------------------------------------------------- 小さな形

# 刻みの 4 点の寄せ方（山の両端は寄せて壁を立てる）。
GROOVE = (-0.30, 0.35, -0.30, 0.30)


def coin(profile, origin, axis, teeth, per=4):
    """(半径, 高さ, 溝の深さ) の線を回した立体。溝の深さのある所は、硬貨の縁のように刻む。"""
    m = Matrix.Translation(origin) @ mk.frame(axis).to_4x4()
    seg = teeth * per
    bm = bmesh.new()
    rings = []
    for r, h, k in profile:
        ring = []
        for i in range(seg):
            low = k if per == 4 and i % 4 in (2, 3) else 0.0
            a = 2 * math.pi * (i + (GROOVE[i % 4] if per == 4 else 0)) / seg
            ring.append(bm.verts.new(m @ Vector(((r - low) * math.cos(a), (r - low) * math.sin(a), h))))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], b[i], b[j], a[j]))
    return bm, rings


def ring_y(profile, center, seg=72):
    """正面を向いた輪。profile は (半径, y) を 1 周。"""
    return mk.lathe(profile, (center.x, 0, center.z), Y, seg, closed=True)


def disc_y(profile, center, seg=72):
    return mk.lathe(profile, (center.x, 0, center.z), Y, seg)


def arc_ring(center, r0, r1, y0, y1, a0, a1, step=5.0):
    """正面を向いた弧の帯（度。0 が右、反時計回り）。"""
    n = max(2, int(abs(a1 - a0) / step))
    q = [math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
    poly = [(center.x + r1 * math.cos(t), center.z + r1 * math.sin(t)) for t in q] + [(center.x + r0 * math.cos(t), center.z + r0 * math.sin(t)) for t in reversed(q)]
    n = len(poly)
    half = n // 2
    verts = [(x, y0, z) for x, z in poly] + [(x, y1, z) for x, z in poly]
    faces = []
    for i in range(half - 1):
        j = n - 1 - i
        faces.append((i, i + 1, j - 1, j))
        faces.append((i + n, j + n, j - 1 + n, i + 1 + n))
    for i in range(n):
        k = (i + 1) % n
        faces.append((i, i + n, k + n, k))
    return mk.bm_from(verts, faces)


def polar(center, r, deg, y=0.0):
    a = math.radians(deg)
    return Vector((center.x + r * math.cos(a), y, center.z + r * math.sin(a)))


def hexagon(center, r, start=0.0):
    return [(center[0] + r * math.cos(math.radians(start + 60 * i)), center[1] + r * math.sin(math.radians(start + 60 * i))) for i in range(6)]


def screw(kit, name, at, y, r=1.5, node="SH_Details", facing=-1, material="light"):
    """六角穴のねじ（面 y に沈めて置く）。facing −1 が正面。"""
    x, z = at
    f = facing
    head = mk.lathe([(r, 1.4 * -f), (r, 0.10 * f), (r - 0.28, 0.38 * f)], (x, y, z), Y, 20)
    cut = mk.extrude(hexagon((x, z), r * 0.52, 12), 'y', y - 0.45 * f, y + 1.0 * f)
    kit.add(head, name, node, material, bevel=0.07, seg=1, cuts=[cut], density=0.9)
    # ねじの頭を受ける座ぐりの影。
    kit.add(ring_disc(x, z, r + 0.42, r + 0.02, y + 0.03 * f, facing), name + "_Seat", node, "dark", recalc=False, density=0.5, weighted=False)


def ring_disc(x, z, r1, r0, y, facing, seg=24):
    """平らな輪（向きは facing）。"""
    verts, faces = [], []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        verts += [(x + r1 * math.cos(a), y, z + r1 * math.sin(a)), (x + r0 * math.cos(a), y, z + r0 * math.sin(a))]
    for i in range(seg):
        a, b = 2 * i, 2 * ((i + 1) % seg)
        f = (a, b, b + 1, a + 1)
        faces.append(f if facing < 0 else f[::-1])
    return mk.bm_from(verts, faces)


def text(content, size, font="Orbitron-Bold.ttf", spacing=1.0):
    """文字の網（平面。中心が 0）。返すのは (点 n×2, 面)。"""
    cu = bpy.data.curves.new("Text", 'FONT')
    cu.body = content
    cu.font = bpy.data.fonts.load(os.path.normpath(os.path.join(FONTS, font)), check_existing=True)
    cu.size = size
    cu.space_character = spacing
    cu.align_x, cu.align_y = 'CENTER', 'CENTER'
    cu.resolution_u = 2
    obj = bpy.data.objects.new("Text", cu)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.update()
    mesh = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    verts = np.array([v.co[:2] for v in mesh.vertices], float)
    faces = [tuple(p.vertices) for p in mesh.polygons]
    obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
    bpy.data.objects.remove(obj, do_unlink=True)
    # 高さは大文字の真ん中を 0 に。
    verts[:, 1] -= (verts[:, 1].min() + verts[:, 1].max()) / 2
    verts[:, 0] -= (verts[:, 0].min() + verts[:, 0].max()) / 2
    return verts, faces


def lay(kit, name, flat, place, facing=-1, node="SH_Engraving"):
    """平面の文字を place(u, v) = (x, y, z) で面に貼る。facing −1 が正面の向き。"""
    verts, faces = flat
    bm = mk.bm_from([place(u, v) for u, v in verts], [])
    bm.verts.ensure_lookup_table()
    for f in faces:
        face = bm.faces.new([bm.verts[i] for i in f])
        face.normal_update()
        if face.normal.y * facing < 0:
            face.normal_flip()
    kit.add(bm, name, node, "engrave", recalc=False, density=0.12, weighted=False)


# -------------------------------------------------------------------- 組み立て

def build(kit):
    kit.max_sides = 4
    for name in ("SH_Body_Frame", "SH_Core_Housing", "SH_Core_Glass", "SH_Core_Inner", "SH_Accent_Ring", "SH_Accent_Line", "SH_Lock_Gate", "SH_Accent_Gate", "SH_Hinge",
                 "SH_Back_Mount", "SH_Details", "SH_Engraving"):
        kit.node(name, HINGE if name in ("SH_Lock_Gate", "SH_Accent_Gate", "SH_Hinge") else (0, 0, 0), PARENTS.get(name))
    frame(kit)
    housing(kit)
    core(kit)
    gate(kit)
    mount(kit)
    engraving(kit)
    kit.cull((None, opened), clear=("SH_Core_Glass",))
    return kit


def opened(part):
    """門を開いたときの、門の部品の置き方。"""
    if part.node not in ("SH_Lock_Gate", "SH_Accent_Gate"):
        return None
    m = Matrix.Translation(HINGE) @ Matrix.Rotation(-math.radians(GATE_OPEN), 4, 'Y') @ Matrix.Translation(-HINGE)
    return np.array(m, np.float32)


def frame(kit):
    n = "SH_Body_Frame"
    path, at = frame_path()
    total = at[-1]
    # くぼみ: 下の辺から背骨・上の辺まで続け、門の軸とかぎの先の手前で終わらせる。
    pockets = [(20.5, total - 24.0)]
    slot = mk.box((0, 0, 1.5), (16, 4.6, 14.5))
    slot.transform(gate_matrix())
    kit.add(forged(path, at, pockets), "Frame", n, "light", bevel=0.0, density=1.15, angle=40, cuts=[slot])
    kit.frame_line = (path, at)
    # 門の軸のふくらみ（門の舌が入る溝を切る）。
    boss = disc_y([(4.9, -5.45), (5.5, -4.85), (5.5, 4.85), (4.9, 5.45)], HINGE, 40)
    slot = mk.box((0, 0, 2.2), (16, 4.6, 16))
    slot.transform(gate_matrix())
    kit.add(boss, "Boss", n, "light", bevel=0.22, cuts=[slot])
    # かぎの先（門の溝に入る T 形の舌）。
    m = gate_matrix()
    neck = mk.box((0, 0, GATE_LENGTH - 0.8), (3.0, 2.0, 4.4))
    neck.transform(m)
    kit.add(neck, "NoseNeck", n, "light", bevel=0.25)
    bulb = mk.lathe([(1.9, -1.0), (1.9, 1.0)], (0, 0, GATE_LENGTH - 3.4), Y, 24)
    bulb.transform(m)
    kit.add(bulb, "NoseBulb", n, "light", bevel=0.25)
    # 核の箱を受ける輪。
    kit.add(ring_y([(18.35, -4.2), (18.9, -4.75), (20.9, -4.75), (21.7, -3.95), (21.7, 3.95), (20.9, 4.75), (18.9, 4.75), (18.35, 4.2)], CORE, 96), "Socket", n, "light",
            bevel=0.0, density=1.1)
    # 輪と骨組みをつなぐひれ（細く尖ったすき間を残さない）。
    webs = [([polar(CORE, 20.6, a) for a in (166, 154, 143)], (-24.4, 9.6), (-25.6, -6)),
            ([polar(CORE, 20.6, a) for a in (194, 206, 217)], (-24.6, -29.4), (-25.6, -13))]
    for i, (arc, corner, base) in enumerate(webs):
        poly = [(p.x, p.z) for p in arc]
        a, b = Vector((poly[-1][0], poly[-1][1])), Vector(corner)
        mid = (a + b) / 2
        inward = Vector((CORE.x, CORE.z)) - mid
        dip = mid + inward.normalized() * 1.1 if i else mid + Vector((0.4, -1.6))
        poly += [tuple(dip), corner, base]
        kit.add(mk.extrude(poly, 'y', -3.3, 3.3), f"WebLeft{i}", n, "light", bevel=0.35)
    poly = [polar(CORE, 20.6, a) for a in (240, 252, 264, 276, 288, 300)]
    poly = [(p.x, p.z) for p in poly] + [(8.6, -34.0), (-12.0, -38.4)]
    kit.add(mk.extrude(poly, 'y', -3.3, 3.3), "WebBottom", n, "light", bevel=0.35)
    poly = [polar(CORE, 20.6, a) for a in (-24, -14, -4, 6, 13)]
    poly = [(p.x, p.z) for p in poly] + [(22.4, -8.9), (25.0, -13.5), (22.6, -19.5)]
    kit.add(mk.extrude(poly, 'y', -3.3, 3.3), "WebRight", n, "light", bevel=0.35)


def housing(kit):
    n = "SH_Core_Housing"
    # 箱: 輪の前にかぶさる縁、首、前の肩。
    kit.add(disc_y([(18.0, 5.7), (18.3, 5.4), (18.3, -4.9), (20.05, -4.9), (20.35, -5.2), (20.35, -5.9), (19.75, -6.5), (18.7, -6.5), (18.7, -7.2), (18.95, -7.45), (18.95, -8.3),
                    (18.3, -8.95), (12.8, -8.95), (12.8, -6.2), (0, -6.2)], CORE, 96), "Case", n, "dark", bevel=0.12, seg=1, density=1.0)
    # 冷却の溝（首の横。輪の上と下に分けて置く）。
    for i, a in enumerate((58, 66, 74, 82, 90, 98, 106, 114, 122)):
        p = polar(CORE, 19.35, a, -5.7)
        kit.add(mk.box((0, 0, 0), (0.62, 2.0, 1.9), Matrix.Rotation(math.radians(90 - a), 3, 'Y')), f"Fin{i}", n, "dark", bevel=0.12, seg=1, density=0.6,
                matrix=Matrix.Translation(p))
    # 縁の輪（外は硬貨の縁の刻み。前の面に刻印を入れる）。
    prof = [(16.6, -8.5, 0), (17.55, -8.75, 0), (17.95, -9.1, 0.34), (17.95, -10.9, 0.34), (17.5, -11.35, 0), (16.95, -11.95, 0), (16.6, -12.1, 0), (14.0, -12.1, 0), (13.78, -11.9, 0),
            (13.78, -11.0, 0), (12.55, -11.0, 0), (12.55, -8.5, 0)]
    bm, rings = coin(prof, (CORE.x, 0, CORE.z), Y, 54)
    for i in range(len(rings[0])):
        j = (i + 1) % len(rings[0])
        bm.faces.new((rings[-1][i], rings[0][i], rings[0][j], rings[-1][j]))
    kit.add(bm, "Bezel", n, "light", bevel=0.07, seg=1, density=1.25, angle=30, bevel_angle=32)
    # 井戸: 段のついた斜めの壁と床。
    kit.add(disc_y([(0, -6.6), (12.6, -6.6), (12.6, -11.15), (12.25, -11.35), (11.95, -11.1), (10.75, -8.7), (10.3, -8.7), (9.95, -8.35), (9.95, -7.0), (0, -7.0)], CORE, 96), "Well", n, "dark",
            bevel=0.0, density=1.1, angle=26)
    # 井戸の床の放射の溝（下から光が回り込む板）。
    for i in range(12):
        a = 15 + 30 * i
        p = polar(CORE, 7.0, a, -7.05)
        kit.add(mk.box((0, 0, 0), (0.42, 0.6, 3.0), Matrix.Rotation(math.radians(90 - a), 3, 'Y')), f"Ray{i}", n, "light", bevel=0.1, seg=1, density=0.7, matrix=Matrix.Translation(p))
    # 結晶を留める 4 本の爪。
    for i, (a, r) in enumerate(((90, 8.5), (270, 8.5), (0, 5.3), (180, 5.3))):
        base = polar(CORE, r, a, -6.95)
        tip = polar(CORE, r - 0.75, a, -10.15)
        side = Vector((-math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        out = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
        pts = [base + side * s * 1.0 + out * o for s in (-1, 1) for o in (-0.2, 1.15)] + [tip + side * s * 0.55 + out * o + Vector((0, d, 0)) for s in (-1, 1) for o, d in ((-0.55, 0), (0.45, 0), (0.6, 0.9))]
        kit.add(mk.convex(pts), f"Prong{i}", n, "light", bevel=0.16, density=1.0)
    # 鞍: ストックの当たる、溝のあるゴムの受け。
    saddle(kit)


def saddle(kit):
    n = "SH_Core_Housing"
    center = Vector((-1.6, 0, 21.2))
    pole = 9.2
    top = [polar(center, pole, a) for a in np.linspace(230, 310, 11)]
    left, right = top[0], top[-1]
    bottom = [polar(CORE, 21.0, a) for a in np.linspace(66, 114, 7)]
    poly = [(left.x - 2.6, left.z - 0.35), (left.x - 1.3, left.z + 0.15)] + [(p.x, p.z) for p in top] + [(right.x + 1.3, right.z + 0.15), (right.x + 2.6, right.z - 0.35)]
    poly += [(p.x, p.z) for p in bottom]
    kit.add(mk.extrude(poly, 'y', -4.1, 4.1), "Saddle", n, "rubber", bevel=0.5, density=1.0)
    for i, a in enumerate(np.linspace(238, 302, 7)):
        p = polar(center, pole - 0.02, a)
        kit.add(mk.box((0, 0, 0), (0.95, 6.4, 0.7), Matrix.Rotation(math.radians(90 - a), 3, 'Y')), f"SaddleRib{i}", n, "rubber", bevel=0.2, seg=1, density=0.6, matrix=Matrix.Translation(p))


def core(kit):
    # 前のふくらんだ窓。
    r, h = 12.5, 1.9
    big = (r * r + h * h) / (2 * h)
    dome = [(big * math.sin(q), -11.55 - h + big * (1 - math.cos(q))) for q in np.linspace(0, math.asin(r / big), 9)]
    inner = [(rr * 0.97, y + 0.75) for rr, y in dome[::-1]]
    kit.add(disc_y([(0, inner[-1][1])] + inner[-2::-1] + [(r, -11.0)] + dome[::-1], CORE, 72), "Lens", "SH_Core_Glass", "glass", density=0.35, angle=50)
    # 結晶: ひし形を段々に落とした、面の多い石（ワイヤーのアンカーの印と同じ形）。
    pts = []
    y0 = -9.35
    H, W = 7.9, 4.75
    for s, y, bulge in ((1.0, y0 + 0.22, 1.0), (1.0, y0 - 0.22, 1.0), (0.80, y0 - 1.05, 1.06), (0.46, y0 - 1.75, 1.0)):
        for i in range(8):
            a = i * math.pi / 4
            if i % 2 == 0:
                pts.append((CORE.x + W * s * math.cos(a), y, CORE.z + H * s * math.sin(a)))
            else:
                pts.append((CORE.x + W * s * 0.5 * bulge * math.copysign(1.07, math.cos(a)), y, CORE.z + H * s * 0.5 * bulge * math.copysign(1.07, math.sin(a))))
    pts += [(CORE.x, y0 + 1.75, CORE.z + H * 0.42 * s) for s in (-1, 1)]
    kit.add(mk.convex(pts), "Crystal", "SH_Core_Inner", "core", bevel=0.0, smooth=False, density=1.5, weighted=False)
    # 井戸の底で光る細い輪。
    kit.add(ring_y([(9.32, -7.4), (9.75, -7.4), (9.75, -6.9), (9.32, -6.9)], CORE, 72), "Halo", "SH_Core_Inner", "core", density=0.7, angle=40)
    # 核を囲む差し色の輪（3 つの弧）と、その間の留め具。
    for i, a in enumerate((90, 210, 330)):
        kit.add(arc_ring(CORE, 12.86, 13.62, -11.72, -10.9, a + 5.0, a + 115.0), f"Accent{i}", "SH_Accent_Ring", "accent", bevel=0.13, seg=2, density=0.9)
        p = polar(CORE, 13.24, a, -11.45)
        kit.add(mk.box((0, 0, 0), (1.5, 1.3, 1.2), Matrix.Rotation(math.radians(90 - a), 3, 'Y')), f"AccentStop{i}", "SH_Core_Housing", "light", bevel=0.2, density=0.9, matrix=Matrix.Translation(p))


def gate_matrix(extra=0.0):
    """門の座標（z が門の向き、原点が軸）→ 全体の座標。"""
    angle = math.atan2(GATE.x, GATE.z)
    return Matrix.Translation(HINGE) @ Matrix.Rotation(angle + extra, 4, 'Y')


def gate(kit):
    n = "SH_Lock_Gate"
    m = gate_matrix()
    axis = (0, 0, 1)
    # 舌: 軸のまわりに丸く、上で軸の棒に太る。
    tongue = mk.lathe([(4.5, -2.0), (4.5, 2.0)], (0, 0, 0), Y, 32)
    tongue.transform(m)
    kit.add(tongue, "Tongue", n, "light", bevel=0.35, density=1.0)
    neck = mk.box((0, 0, 4.0), (5.4, 4.0, 7.0))
    neck.transform(m)
    kit.add(neck, "TongueNeck", n, "light", bevel=0.4, density=1.0)
    top = GATE_LENGTH - 0.45
    pocket = mk.lathe([(2.4, -1.25), (2.4, 1.25)], (0, 0, GATE_LENGTH - 3.4), Y, 24)
    slot = mk.box((0, 0, top), (3.6, 2.5, 7.0))
    rod = mk.lathe([(3.1, 6.6), (3.75, 7.3), (3.75, top - 0.7), (3.1, top)], (0, 0, 0), axis, 40)
    for bm in (rod, slot, pocket):
        bm.transform(m)
    kit.add(rod, "Rod", n, "light", bevel=0.14, seg=1, density=1.0, cuts=[slot, pocket])
    # 回して閉める筒（縦の刻み）。
    prof = [(3.7, 8.7, 0), (4.55, 8.7, 0), (4.85, 9.0, 0), (4.85, 10.1, 0), (4.5, 10.45, 0), (4.5, 10.8, 0), (5.05, 11.25, 0.42), (5.05, 18.2, 0.42), (4.5, 18.65, 0), (4.5, 19.0, 0), (4.85, 19.35, 0),
            (4.85, 20.4, 0), (4.55, 20.7, 0), (3.7, 20.7, 0)]
    bm, _ = coin(prof, (0, 0, 0), axis, 18)
    bm.transform(m)
    kit.add(bm, "Sleeve", n, "dark", bevel=0.08, seg=1, density=1.1, angle=32, bevel_angle=30)
    # いつも見える差し色の帯（実物のねじ込み式では、閉まっていないときに見える印の場所）。
    band = mk.lathe([(3.76, 21.35), (3.98, 21.35), (3.98, 23.05), (3.76, 23.05)], (0, 0, 0), axis, 40, closed=True)
    band.transform(m)
    kit.add(band, "Band", "SH_Accent_Gate", "accent", bevel=0.08, seg=1, density=0.9)
    # 軸のピン（両側に丸い頭）。
    x, z = HINGE.x, HINGE.z
    for f in (-1, 1):
        cut = mk.extrude(hexagon((x, z), 1.5, 8), 'y', 5.55 * f, 8.0 * f)
        kit.add(disc_y([(3.35, 4.6 * f), (3.35, 5.75 * f), (2.95, 6.25 * f), (2.2, 6.5 * f), (0, 6.6 * f)], HINGE, 32), f"Pin{f}", "SH_Hinge", "dark", bevel=0.12, seg=1, cuts=[cut])
        kit.add(ring_disc(x, z, 3.75, 3.3, 5.48 * f, f, 32), f"PinSeat{f}", "SH_Hinge", "dark", recalc=False, density=0.4, weighted=False)
    kit.add(mk.cyl((x, -4.7, z), (x, 4.7, z), 2.4, 24), "PinRod", "SH_Hinge", "dark", density=0.4)


def mount(kit):
    n = "SH_Back_Mount"
    cx, cz = CORE.x, CORE.z
    # 裏の板。
    kit.add(disc_y([(0, 7.0), (15.2, 7.0), (15.9, 6.3), (15.9, 5.5), (0, 5.5)][::-1], CORE, 72), "Plate", n, "dark", bevel=0.12, seg=1)
    # あり溝のレール（外へ広い台形。上から差し込み、下の止めで止まる）。
    a, b, y0, y1 = 7.6, 10.0, 6.9, 10.3
    prof = [(cx - a, y0), (cx - a, y0 + 0.7), (cx - b, y1 - 0.55), (cx - b, y1), (cx + b, y1), (cx + b, y1 - 0.55), (cx + a, y0 + 0.7), (cx + a, y0)]
    z0, z1 = cz - 12.6, cz + 12.6
    verts = [(x, y, z) for z in (z0, z1) for x, y in prof]
    k = len(prof)
    faces = [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, i + k, (i + 1) % k + k, (i + 1) % k) for i in range(k)]
    # 差し込み口の角を落とし（案内）、両側に縦の溝を入れる。
    lead = [mk.extrude([(cx + q * (b + 1), z1 - 3.4), (cx + q * (b + 1), z1 + 1), (cx + q * (b - 3.4), z1 + 1)], 'y', y0 - 1, y1 + 1) for q in (-1, 1)]
    grooves = [mk.extrude(mk.rounded(1.3, 21.0, 0.6, 3, cx + q * 7.75, cz), 'y', y1 - 0.55, y1 + 1) for q in (-1, 1)]
    holes = [mk.cyl((cx, 8.0, cz + d), (cx, 12, cz + d), 1.55, 24) for d in (-8.6, 8.6)]
    holes.append(mk.cyl((cx, 8.6, cz + 3.2), (cx, 12, cz + 3.2), 1.9, 24, 2.3))
    holes.append(mk.extrude(mk.rounded(12.6, 3.6, 0.8, 3, cx, cz - 2.6), 'y', 9.75, 12))
    kit.add(mk.bm_from(verts, faces), "Rail", n, "light", bevel=0.24, cuts=holes + lead + grooves, density=1.1)
    # ねじ穴の中の山と、端子。
    for i, d in enumerate((-8.6, 8.6)):
        for j in range(3):
            y = 8.35 + j * 0.62
            kit.add(mk.lathe([(1.58, y - 0.2), (1.25, y), (1.58, y + 0.2)], (cx, 0, cz + d), Y, 20, closed=True), f"Thread{i}{j}", n, "light", density=0.4)
    kit.add(mk.extrude(mk.rounded(12.4, 3.4, 0.7, 3, cx, cz - 2.6), 'y', 9.6, 9.8), "ContactBase", n, "dark", density=0.6)
    for i in range(5):
        kit.add(mk.extrude(mk.rounded(1.5, 2.2, 0.4, 3, cx + (i - 2) * 2.3, cz - 2.6), 'y', 9.7, 10.06), f"Contact{i}", n, "light", bevel=0.1, seg=1, density=0.6)
    # 下の止めと、抜け止めのつめ（押すと外れる）。
    kit.add(mk.box((cx, 8.55, z0 - 1.35), (17.0, 3.3, 2.0)), "Stop", n, "dark", bevel=0.4)
    kit.add(mk.box((cx, 9.4, z1 + 1.0), (7.2, 1.5, 3.4)), "Latch", n, "dark", bevel=0.35)
    for i in range(3):
        kit.add(mk.box((cx, 10.2, z1 + 0.0 + i * 0.95), (5.4, 0.4, 0.42)), f"LatchGrip{i}", n, "dark", bevel=0.1, seg=1, density=0.5)
    # 前から骨組みに留めるねじ。
    screw(kit, "ScrewLeft", (-20.6, 5.7), -3.3, 1.25)
    screw(kit, "ScrewLow", (-20.4, -26.2), -3.3, 1.25)
    for i, a in enumerate((20, 160, 200, 340)):
        p = polar(CORE, 13.3, a)
        screw(kit, f"ScrewBack{i}", (p.x, p.z), 7.0, 1.25, facing=1)


def engraving(kit):
    path, at = kit.frame_line
    lift = 0.03
    # はめ込みの差し色の線（上の辺のくぼみ）。
    top = [s for s in at if on_path(path, at, s)[1] > 20 and -14 < on_path(path, at, s)[0] < 21]
    kit.add(ribbon(path, at, min(top), max(top), 0.62, -3.95, -3.2), "Line", "SH_Accent_Line", "accent", bevel=0.12, seg=2, density=0.9)
    # 背骨のくぼみに名前。
    spine = [s for s in at if on_path(path, at, s)[0] < -26.5 and -22 < on_path(path, at, s)[1] < 14]
    mid = (min(spine) + max(spine)) / 2
    x, z = on_path(path, at, mid)
    name = text("AIRERAGE", 3.7, "Orbitron-Bold.ttf", 1.12)
    lean = math.atan2(-2.1, 68.4)
    u = Vector((math.sin(lean), 0, math.cos(lean)))
    v = Vector((-math.cos(lean), 0, math.sin(lean)))
    lay(kit, "Name", name, lambda a, b: Vector((x, -3.55 - lift, z)) + u * a + v * b)
    # 縁の輪の前の面: 目盛りと言葉。
    def ring_text(content, size, deg, r, flip=False):
        flat = text(content, size, "Orbitron-Medium.ttf", 1.18)
        def place(a, b):
            q = math.radians(deg) + (a / r if flip else -a / r)
            rr = r - b if flip else r + b
            return (CORE.x + rr * math.cos(q), -12.1 - lift, CORE.z + rr * math.sin(q))
        return flat, place
    for key, args in (("Maker", ("STOCK HOLDER", 1.75, 90, 15.3)), ("Serial", ("SH-00 / 0000", 1.5, 270, 15.3, True))):
        flat, place = ring_text(*args)
        lay(kit, key, flat, place)
    marks_v, marks_f = [], []
    for i in range(72):
        a = i * 5
        if abs((a - 90 + 180) % 360 - 180) < 52 or abs((a - 270 + 180) % 360 - 180) < 42:
            continue
        long = a % 30 == 0
        r0, r1, w = (14.6, 16.2, 0.16) if long else (15.3, 16.2, 0.09)
        q = math.radians(a)
        c, s = math.cos(q), math.sin(q)
        b = len(marks_v)
        marks_v += [(r * c - e * s, r * s + e * c) for r, e in ((r0, -w), (r1, -w), (r1, w), (r0, w))]
        marks_f.append((b, b + 1, b + 2, b + 3))
    lay(kit, "Scale", (marks_v, marks_f), lambda a, b: (CORE.x + a, -12.1 - lift, CORE.z + b))
    # 井戸の斜めの壁の目盛り。
    wall_v, wall_f = [], []
    for i in range(48):
        a = math.radians(i * 7.5)
        c, s = math.cos(a), math.sin(a)
        w = 0.13 if i % 4 == 0 else 0.07
        t0 = 0.25 if i % 4 == 0 else 0.5
        ends = []
        for t in (t0, 0.86):
            r = 10.55 + (11.95 - 10.55) * t
            y = -8.6 + (-11.1 + 8.6) * t
            ends.append((r - 0.03, y - 0.03))
        b = len(wall_v)
        for (r, y), e in ((ends[0], -w), (ends[1], -w), (ends[1], w), (ends[0], w)):
            wall_v.append((CORE.x + r * c - e * s, y, CORE.z + r * s + e * c))
        wall_f.append((b, b + 1, b + 2, b + 3))
    bm = mk.bm_from(wall_v, [])
    bm.verts.ensure_lookup_table()
    for f in wall_f:
        face = bm.faces.new([bm.verts[i] for i in f])
        face.normal_update()
        if face.normal.y > 0:
            face.normal_flip()
    kit.add(bm, "WellScale", "SH_Engraving", "light", recalc=False, density=0.3, weighted=False)
    # 下の辺のくぼみに、門の向きの印。
    low = [s for s in at if on_path(path, at, s)[1] < -28 and -18 < on_path(path, at, s)[0] < 16]
    x, z = on_path(path, at, (min(low) + max(low)) / 2)
    slope = math.atan2(10.4, 47.8)
    u = Vector((math.cos(slope), 0, math.sin(slope)))
    v = Vector((-math.sin(slope), 0, math.cos(slope)))
    lay(kit, "GateMark", text("LOCK", 2.2, "Orbitron-Bold.ttf", 1.15), lambda a, b: Vector((x, -3.55 - lift, z)) + u * (a - 3.0) + v * b)
    chevrons = [(3.4 + i * 1.7 + q, w) for i in range(3) for q, w in ((0, -1.05), (0.75, -1.05), (1.75, 0), (0.75, 1.05), (0, 1.05), (1.0, 0))]
    lay(kit, "GateArrow", (chevrons, [f for i in range(3) for f in ((6 * i, 6 * i + 1, 6 * i + 2, 6 * i + 5), (6 * i + 5, 6 * i + 2, 6 * i + 3, 6 * i + 4))]),
        lambda a, b: Vector((x, -3.55 - lift, z)) + u * a + v * b)
    # 裏: 差し込む向き・名前・番号。
    cx, cz = CORE.x, CORE.z
    arrow = ([(-1.3, -0.7), (1.3, -0.7), (0, 0.9)], [(0, 1, 2)])
    lay(kit, "BackArrow", arrow, lambda a, b: (cx - a, 10.3 + lift, cz + 6.0 - b), facing=1)
    lay(kit, "BackName", text("STOCK", 1.3, "Orbitron-Bold.ttf", 1.1), lambda a, b: (cx - a + 4.6, 10.3 + lift, cz - 8.6 + b), facing=1)
    lay(kit, "BackNumber", text("SH-00", 1.3, "Orbitron-Bold.ttf", 1.1), lambda a, b: (cx - a - 4.6, 10.3 + lift, cz - 8.6 + b), facing=1)
