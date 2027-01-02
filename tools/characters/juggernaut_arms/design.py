"""JUGGERNAUT が技で使う物の形（docs/13 3.42）: 砲弾・フラックの砲弾・地雷・重輸送ヘリコプター。build(kit) が全部の部品を作る。

座標は戦車と同じ（+X が前、+Y が左、+Z が上、m）。どれも実物の構造（部品の役目とつながり）を調べて組み、形は戦車に合わせた独自の物。
- 砲弾（Shell）: 戦車砲の徹甲榴弾。被帽・定心部・銅の弾帯（ライフリングの跡）・船尾形の底・曳光剤。
- フラック（Flak）: 榴弾砲の時限信管付きの榴弾。目盛りの付いた真ちゅうの信管・丸い肩・太い胴・二重の弾帯。
- 地雷（Mine・MineLeg）: 対戦車地雷の胴（圧力板・放射の補強）に、吸着地雷の磁石の足を 4 本付けた物。飛ぶ間は足をたたみ、張り付くと開く。
- ヘリ（Heli・RotorFront・RotorRear・Frame・StrapUp・StrapLow）: 前後 2 つのローターの重輸送機。腹の 2 つのフックから、吊り枠で戦車の車体の
  四隅を吊る。原点は、吊った戦車のハッチの上。吊り帯は 1 本ずつの部品で、機体が傾いても両端がつながるように、試合の中で向きと長さを合わせる
  （CarrierHelicopterView）。
"""
import math
import os
import sys

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import modelkit as mk  # noqa: E402

# 焼くときに、重ならないように離しておく所（本当の位置は、どれも原点）。
PLACE = {"Shell": (0.0, -6.0, 0.0), "Flak": (2.0, -6.0, 0.0), "Mine": (4.0, -6.0, 0.0), "MineLeg": (4.0, -6.0, 0.0), "Lamp": (4.0, -6.0, 0.0),
         "StrapUp": (-2.0, -6.0, -0.5), "StrapLow": (-3.0, -6.0, -0.6)}

FRONT_HUB = (1.78, 0.0, 3.13)
REAR_HUB = (-1.86, 0.0, 3.60)
ROTOR_R = 2.55
LEG_HINGE = (0.205, 0.0, -0.030)      # 地雷の足の付け根（+X の足。ほかは 90 度ずつ回す）


# -------------------------------------------------------------------- 曲面（長い胴）

def pchip(xs, ys):
    """行きすぎない滑らかな補間（Fritsch–Carlson）。"""
    xs, ys = np.asarray(xs, float), np.asarray(ys, float)
    h = np.diff(xs)
    d = np.diff(ys) / h
    m = np.zeros(len(xs))
    for i in range(1, len(xs) - 1):
        if d[i - 1] * d[i] > 0:
            w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
    m[0], m[-1] = d[0], d[-1]

    def f(x):
        x = min(max(x, xs[0]), xs[-1])
        i = min(int(np.searchsorted(xs, x, side='right')) - 1, len(h) - 1)
        t = (x - xs[i]) / h[i]
        return float((1 + 2 * t) * (1 - t) ** 2 * ys[i] + t * (1 - t) ** 2 * h[i] * m[i] + t * t * (3 - 2 * t) * ys[i + 1] + t * t * (t - 1) * h[i] * m[i + 1])
    return f


class Hull:
    """X に沿って切り口（角の丸い四角）が変わる胴。表は (x, 上の高さ, 下の高さ, 半分の幅, 角ばり n)。

    at(x, t, d): t は切り口のひと回り（0 = 真上、0.25 = 右の横、0.5 = 真下、0.75 = 左の横）、d は面から外への距離。
    """

    def __init__(self, table, yc=0.0):
        a = np.array(table, float)
        self.f = [pchip(a[:, 0], a[:, k]) for k in range(1, 5)]
        self.x0, self.x1 = a[0, 0], a[-1, 0]
        self.yc = yc
        self.memo = {}

    def ring(self, x):
        key = round(x, 5)
        if key not in self.memo:
            top, bot, w, n = (f(x) for f in self.f)
            zc, h = (top + bot) / 2, (top - bot) / 2
            a = np.linspace(0, 2 * math.pi, 721)
            s, c = np.sin(a), np.cos(a)
            p = np.stack([self.yc - w * np.sign(s) * np.abs(s) ** (2 / n), zc + h * np.sign(c) * np.abs(c) ** (2 / n)], 1)
            L = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(p, axis=0).T))])
            self.memo[key] = (p, L / L[-1], L[-1])
        return self.memo[key]

    def length(self, x):
        return self.ring(x)[2]

    def flat(self, x, t):
        p, L, _ = self.ring(x)
        t %= 1.0
        return Vector((x, float(np.interp(t, L, p[:, 0])), float(np.interp(t, L, p[:, 1]))))

    def normal(self, x, t):
        e = 0.004
        a = self.flat(min(x + e, self.x1), t) - self.flat(max(x - e, self.x0), t)
        b = self.flat(x, t + e) - self.flat(x, t - e)
        n = b.cross(a)
        n.normalize()
        out = self.flat(x, t) - Vector((x, self.yc, (self.f[0](x) + self.f[1](x)) / 2))
        return n if n.dot(out) >= 0 else -n

    def at(self, x, t, d=0.0):
        p = self.flat(x, t)
        return p + self.normal(x, t) * d if d else p

    def skin(self, stations, seg=56):
        """胴そのもの。"""
        verts, faces = [], []
        for x in stations:
            verts += [self.flat(x, k / seg) for k in range(seg)]
        for i in range(len(stations) - 1):
            for k in range(seg):
                j = (k + 1) % seg
                faces.append((i * seg + k, i * seg + j, (i + 1) * seg + j, (i + 1) * seg + k))
        faces.append(tuple(range(seg)))
        faces.append(tuple(range((len(stations) - 1) * seg, len(stations) * seg))[::-1])
        return mk.bm_from(verts, faces)

    def plate(self, corners, out, inn, radius=0.03, rings=(0.72, 0.4), step=0.05, arc=4):
        """胴の面に沿って曲がった板。corners は (x, t) の並び、radius は角の丸み（m）。窓・扉・点検口に使う。"""
        x_mid = sum(c[0] for c in corners) / len(corners)
        L = self.length(x_mid)
        pts = [Vector((x, t * L)) for x, t in corners]
        ring = []
        n = len(pts)
        for i in range(n):
            p, a, b = pts[i], pts[i - 1], pts[(i + 1) % n]
            u, v = (a - p).normalized(), (b - p).normalized()
            half = math.acos(max(-1, min(1, u.dot(v)))) / 2
            cut = min(radius / max(math.tan(half), 0.05), (a - p).length * 0.45, (b - p).length * 0.45)
            s, e = p + u * cut, p + v * cut
            for k in range(arc + 1):
                f = k / arc
                ring.append((1 - f) ** 2 * s + 2 * f * (1 - f) * p + f * f * e)
        # 長い辺は、胴の丸みに沿うように刻む
        dense = []
        for i, p in enumerate(ring):
            q = ring[(i + 1) % len(ring)]
            m = max(1, int((q - p).length / step))
            dense += [p + (q - p) * (k / m) for k in range(m)]
        c = sum(dense, Vector((0, 0))) / len(dense)
        m = len(dense)
        loops = [dense] + [[c + (p - c) * r for p in dense] for r in rings]
        where = lambda p, d: self.at(p.x, p.y / L, d)
        verts = [where(p, out) for lp in loops for p in lp] + [where(c, out)] + [where(p, inn) for p in dense]
        faces = []
        for r in range(len(loops) - 1):
            for k in range(m):
                j = (k + 1) % m
                faces.append((r * m + k, r * m + j, (r + 1) * m + j, (r + 1) * m + k))
        last, mid, low = (len(loops) - 1) * m, len(loops) * m, len(loops) * m + 1
        for k in range(m):
            j = (k + 1) % m
            faces.append((last + k, last + j, mid))
            faces.append((low + k, low + j, j, k))
        faces.append(tuple(low + k for k in range(m))[::-1])
        return mk.bm_from(verts, faces)

    def strip(self, path, width, out, inn=-0.01):
        """胴の面に沿った細い帯（窓の枠・補強）。path は (x, t) の並び。"""
        x_mid = sum(c[0] for c in path) / len(path)
        L = self.length(x_mid)
        pts = [Vector((x, t * L)) for x, t in path]
        verts, faces = [], []
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            side = Vector((-d.y, d.x)) * width / 2
            for q, h in ((p - side, inn), (p - side, out), (p + side, out), (p + side, inn)):
                verts.append(self.at(q.x, q.y / L, h))
        for i in range(len(pts) - 1):
            for k in range(4):
                j = (k + 1) % 4
                faces.append((i * 4 + k, i * 4 + j, (i + 1) * 4 + j, (i + 1) * 4 + k))
        faces += [(0, 1, 2, 3), tuple(range((len(pts) - 1) * 4, len(pts) * 4))[::-1]]
        return mk.bm_from(verts, faces)

    def spot(self, x, t):
        """面の上の点と、外向きの法線を z とする向き。"""
        return self.at(x, t), mk.frame(self.normal(x, t))


def mast(levels, seg=36):
    """Z に沿った塔。段は (z, 前の x, 後ろの x, 半分の幅)。前は丸く、後ろは少し角ばる。"""
    verts, faces = [], []
    for z, xf, xb, w in levels:
        c, a = (xf + xb) / 2, (xf - xb) / 2
        for k in range(seg):
            u = 2 * math.pi * k / seg
            cx, sy = math.cos(u), math.sin(u)
            p = 2.0 if cx > 0 else 3.2
            verts.append((c + a * math.copysign(abs(cx) ** (2 / p), cx), w * math.copysign(abs(sy) ** (2 / 2.6), sy), z))
    n = len(levels)
    for i in range(n - 1):
        for k in range(seg):
            j = (k + 1) % seg
            faces.append((i * seg + k, i * seg + j, (i + 1) * seg + j, (i + 1) * seg + k))
    faces += [tuple(range(seg))[::-1], tuple(range((n - 1) * seg, n * seg))]
    return mk.bm_from(verts, faces)


def mast_side(levels, x, z):
    """塔の右の面の上の点と外向きの法線（羽板・印を面に沿って置く）。"""
    def half(x, z):
        xf, xb, w = (float(np.interp(z, [v[0] for v in levels], [v[k] for v in levels])) for k in (1, 2, 3))
        c, a = (xf + xb) / 2, (xf - xb) / 2
        u = min(1.0, abs(x - c) / a)
        p = 2.0 if x > c else 3.2
        return w * (1 - u ** p) ** (1 / 2.6)
    e = 0.01
    n = Vector(((half(x + e, z) - half(x - e, z)) / (2 * e), 1.0, (half(x, z + e) - half(x, z - e)) / (2 * e)))
    n = Vector((-n.x, 1.0, -n.z)).normalized()
    return Vector((x, -half(x, z), z)), Vector((n.x, -n.y, n.z))


def spread(rows, n):
    """段の表を、滑らかに n 段へ増やす。"""
    a = np.array(rows, float)
    f = [pchip(a[:, 0], a[:, k]) for k in range(1, a.shape[1])]
    return [(z, *(g(z) for g in f)) for z in np.linspace(a[0, 0], a[-1, 0], n)]


def rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'Z')


# -------------------------------------------------------------------- 砲弾

def shells(kit):
    X = (1, 0, 0)
    for name in ("Shell", "Flak"):
        kit.node(name, PLACE[name])
    # 空中横の砲弾: 徹甲榴弾。細長い被帽、締まった胴、船尾形の底。全長 1.06m・直径 0.40m（当たりの半径 0.35）。
    o = Vector(PLACE["Shell"])
    at = lambda prof: mk.lathe([(r, x) for x, r in prof], o, X, 48)
    ogive = [(0.130 + 0.400 * t, 0.198 * math.sqrt(max(0.0, 1 - t ** 1.75)) * (1 - 0.10 * t)) for t in np.linspace(0, 0.965, 15)]
    kit.add(at([(-0.455, 0.152), (-0.345, 0.196), (-0.318, 0.198), (-0.318, 0.190), (-0.192, 0.190), (-0.192, 0.198), (0.060, 0.198)]), "ShellBody", "Shell", "shellsteel", 0.004, 2, density=1.5)
    kit.add(at([(0.060, 0.1985), (0.066, 0.2030), (0.118, 0.2030), (0.126, 0.1985)]), "ShellBourrelet", "Shell", "steel", 0.002, 1, density=1.5)
    kit.add(at([(0.126, 0.1960)] + ogive[:8]), "ShellOgive", "Shell", "shellsteel", 0.0, density=1.5, angle=50)
    # 被帽の継ぎ目と、先の風防（差し色）。
    s = ogive[7]
    kit.add(at([(s[0], s[1] + 0.0012), (s[0] + 0.006, s[1] + 0.0016)] + [(x, r + 0.0012) for x, r in ogive[8:]] + [(0.548, 0.016), (0.552, 0.0)]), "ShellCap", "Shell", "accent", 0.0, density=1.5, angle=50)
    # 弾帯: 2 本の銅の輪（ライフリングの跡は絵で刻む）。
    for i, (a, b) in enumerate(((-0.312, -0.262), (-0.248, -0.198))):
        kit.add(at([(a, 0.188), (a + 0.006, 0.2085), (b - 0.006, 0.2085), (b, 0.188)]), f"ShellBand{i}", "Shell", "copper", 0.002, 1, density=1.5)
    # 底: 曳光剤の筒と、締める穴。
    kit.add(at([(-0.455, 0.150), (-0.461, 0.143), (-0.461, 0.086), (-0.440, 0.080), (-0.440, 0.0)]), "ShellBase", "Shell", "gunmetal", 0.0, density=1.4)
    kit.add(at([(-0.445, 0.074), (-0.452, 0.066), (-0.455, 0.040), (-0.456, 0.0)]), "ShellTracer", "Shell", "tracer", 0.0, density=1.0)
    for i in range(3):
        a = math.radians(120 * i + 30)
        p = o + Vector((-0.460, 0.116 * math.cos(a), 0.116 * math.sin(a)))
        kit.add(mk.cyl(p + Vector((0.006, 0, 0)), p + Vector((-0.004, 0, 0)), 0.011, 12), f"ShellKey{i}", "Shell", "steel", 0.002, 1, density=1.0)

    # フラックの砲弾: 榴弾砲の榴弾。太い胴と丸い肩、真ちゅうの時限信管。全長 1.04m・直径 0.44m。
    o = Vector(PLACE["Flak"])
    at = lambda prof: mk.lathe([(r, x) for x, r in prof], o, X, 48)
    shoulder = [(0.040 + 0.300 * t, 0.218 - 0.118 * t ** 2.05) for t in np.linspace(0, 1, 11)]
    kit.add(at([(-0.470, 0.172), (-0.372, 0.212), (-0.345, 0.218), (-0.345, 0.206), (-0.222, 0.206), (-0.222, 0.218)] + shoulder), "FlakBody", "Flak", "paint", 0.004, 2, density=1.5, angle=40)
    kit.add(at([(-0.332, 0.204), (-0.326, 0.2290), (-0.286, 0.2290), (-0.280, 0.204)]), "FlakBand", "Flak", "copper", 0.002, 1, density=1.5)
    kit.add(at([(-0.272, 0.204), (-0.268, 0.2250), (-0.236, 0.2250), (-0.230, 0.204)]), "FlakSeal", "Flak", "rubber", 0.002, 1, density=1.2)
    kit.add(at([(0.006, 0.2185), (0.010, 0.2225), (0.046, 0.2225), (0.052, 0.2185)]), "FlakBourrelet", "Flak", "steel", 0.002, 1, density=1.5)
    # 信管: 締める溝のある胴 → 目盛りの付いた回る輪 → 先の丸い帽子。
    kit.add(at([(0.338, 0.100), (0.345, 0.1060), (0.372, 0.1060), (0.378, 0.1000)]), "FuzeCollar", "Flak", "steel", 0.0015, 1, density=1.5)
    kit.add(at([(0.378, 0.098), (0.380, 0.1020), (0.428, 0.0930), (0.432, 0.0880)]), "FuzeRing", "Flak", "brass", 0.0015, 1, density=2.2)
    kit.add(at([(0.432, 0.086), (0.436, 0.0890), (0.470, 0.0800), (0.474, 0.0750)]), "FuzeRing2", "Flak", "brass", 0.0015, 1, density=2.0)
    kit.add(at([(0.474, 0.0735), (0.500, 0.0640), (0.530, 0.0480), (0.552, 0.0290), (0.560, 0.0180), (0.566, 0.0)]), "FuzeNose", "Flak", "steel", 0.0, density=1.6, angle=40)
    for i in range(2):
        a = math.radians(180 * i)
        m = Matrix.Translation(o + Vector((0.358, 0, 0))) @ Matrix.Rotation(a, 4, 'X')
        kit.add(mk.box((0, 0, 0.1025), (0.016, 0.026, 0.008)), f"FuzeSlot{i}", "Flak", "void", 0.0, matrix=m, density=0.8)
    kit.add(at([(-0.470, 0.170), (-0.476, 0.162), (-0.476, 0.120), (-0.452, 0.112), (-0.448, 0.0)]), "FlakBase", "Flak", "gunmetal", 0.0, density=1.3)
    kit.add(at([(-0.450, 0.060), (-0.462, 0.054), (-0.464, 0.0)]), "FlakPlug", "Flak", "steel", 0.0, density=1.0, angle=40)


# -------------------------------------------------------------------- 地雷

def mine(kit):
    o = Vector(PLACE["Mine"])
    kit.node("Mine", o)
    kit.node("Lamp", o + Vector((0, 0, 0.150)), "Mine")
    Z = (0, 0, 1)
    at = lambda prof, seg=56: mk.lathe(prof, o, Z, seg)
    # 胴: 上下に合わせた鋼板の皿。合わせ目の輪を、留め金で締める。
    kit.add(at([(0.235, -0.088), (0.262, -0.078), (0.277, -0.058), (0.277, -0.016)]), "MineLower", "Mine", "paint", 0.004, 2, density=1.5)
    kit.add(at([(0.279, -0.018), (0.290, -0.012), (0.290, 0.012), (0.279, 0.018)]), "MineSeam", "Mine", "gunmetal", 0.002, 1, density=1.4)
    kit.add(at([(0.277, 0.016), (0.277, 0.040), (0.266, 0.062), (0.240, 0.076), (0.196, 0.083), (0.184, 0.083), (0.180, 0.072), (0.160, 0.070)]), "MineUpper", "Mine", "paint", 0.004, 2, density=1.5)
    kit.add(at([(0.236, -0.087), (0.120, -0.090), (0.0, -0.090)]), "MineBottom", "Mine", "paint_dark", 0.0, density=0.7)
    # 放射の補強（打ち出し）。
    for i in range(12):
        m = Matrix.Translation(o) @ rot_z(30 * i + 15)
        kit.add(mk.convex([(0.205, s * 0.012, 0.0795) for s in (-1, 1)] + [(0.262, s * 0.012, 0.064) for s in (-1, 1)] + [(0.212, s * 0.007, 0.0895) for s in (-1, 1)] + [(0.258, s * 0.007, 0.0755) for s in (-1, 1)]),
                f"MineRib{i}", "Mine", "paint", 0.0015, 1, matrix=m, density=0.9)
    # 圧力板: 段のある円い板。真ん中に、起爆の受信機の筒と赤い灯。
    kit.add(at([(0.158, 0.064), (0.158, 0.092), (0.150, 0.098), (0.108, 0.101), (0.102, 0.096), (0.084, 0.096)]), "MinePlate", "Mine", "paint_dark", 0.003, 2, density=1.5)
    kit.add(at([(0.086, 0.092), (0.086, 0.122), (0.078, 0.130), (0.060, 0.131), (0.058, 0.126)]), "MineCollar", "Mine", "gunmetal", 0.002, 2, density=1.4)
    kit.add(at([(0.060, 0.124), (0.054, 0.142), (0.040, 0.157), (0.020, 0.165), (0.0, 0.167)], 32), "MineLens", "Mine", "deadlamp", 0.0, density=1.0, angle=60)
    kit.add(mk.lathe([(0.0615, 0.124), (0.0555, 0.1432), (0.0412, 0.1584), (0.0206, 0.1665), (0.0, 0.1686)], o, Z, 32), "MineGlow", "Lamp", "redlamp", 0.0, density=1.0, angle=60)
    # 灯を守る籠。
    for i in range(4):
        m = Matrix.Translation(o) @ rot_z(90 * i + 45)
        kit.add(mk.tube([(0.080, 0, 0.122), (0.076, 0, 0.158), (0.050, 0, 0.184), (0.0, 0, 0.192)], 0.0058, 8, smooth_steps=3), f"MineCage{i}", "Mine", "steel", matrix=m, density=0.7)
    # 圧力板の締めねじと、信管の口、短い空中線。
    for i in range(6):
        a = math.radians(60 * i)
        p = o + Vector((0.129 * math.cos(a), 0.129 * math.sin(a), 0.098))
        kit.add(mk.cyl(p, p + Vector((0, 0, 0.008)), 0.0095, 6), f"MineBolt{i}", "Mine", "steel", 0.0015, 1, density=0.8)
    kit.add(mk.cyl(o + Vector((0.0, 0.270, 0.0)), o + Vector((0.0, 0.312, 0.0)), 0.024, 20), "MineWell", "Mine", "brass", 0.003, 2, density=1.0)
    kit.add(mk.cyl(o + Vector((0.0, 0.310, 0.0)), o + Vector((0.0, 0.318, 0.0)), 0.015, 6), "MineWellKey", "Mine", "steel", 0.002, 1, density=0.8)
    m = Matrix.Translation(o) @ rot_z(28)                            # 足と留め金の間
    kit.add(mk.box((0, -0.288, 0.016), (0.096, 0.046, 0.062)), "MineRadio", "Mine", "gunmetal", 0.006, 2, matrix=m, density=1.3)
    kit.add(mk.cyl((0.030, -0.294, 0.045), (0.030, -0.294, 0.062), 0.011, 12), "MineAerialBase", "Mine", "steel", 0.002, 1, matrix=m, density=0.8)
    kit.add(mk.cyl((0.030, -0.294, 0.060), (0.044, -0.304, 0.235), 0.0055, 8, 0.0040), "MineAerial", "Mine", "rubber", matrix=m, density=0.7)
    kit.add(mk.box((-0.020, -0.312, 0.024), (0.018, 0.004, 0.018)), "MineLed", "Mine", "screen", 0.002, 1, matrix=m, density=0.8)
    # 合わせ目の留め金。
    for i in range(4):
        m = Matrix.Translation(o) @ rot_z(90 * i + 45)
        kit.add(mk.box((0.290, 0, 0.0), (0.018, 0.040, 0.056)), f"MineClamp{i}", "Mine", "steel", 0.004, 2, matrix=m, density=0.9)
        kit.add(mk.cyl((0.300, 0, -0.010), (0.300, 0, 0.022), 0.0075, 10), f"MineClampPin{i}", "Mine", "gunmetal", 0.002, 1, matrix=m, density=0.7)
        kit.add(mk.box((LEG_HINGE[0] + 0.050, 0, LEG_HINGE[2] - 0.030), (0.060, 0.060, 0.030)), f"MineHinge{i}", "Mine", "gunmetal", 0.005, 2, matrix=Matrix.Translation(o) @ rot_z(90 * i), density=0.8)

    # 足（+X の 1 本。開いた形。4 本は Unity で 90 度ずつ回して使う）: 腕・ばね・首振りの継手・蹄形の磁石。
    h = o + Vector(LEG_HINGE)
    kit.node("MineLeg", h + Vector((0.055, 0, -0.016)), "Mine")            # 回す中心 = 付け根のピン
    kit.add(mk.cyl(h + Vector((0.055, -0.030, -0.016)), h + Vector((0.055, 0.030, -0.016)), 0.011, 14), "LegPin", "MineLeg", "steel", 0.002, 1, density=0.9)
    for s in (-1, 1):
        kit.add(mk.convex([h + Vector(p) for y in (0.012, 0.022) for p in ((0.048, s * y, -0.004), (0.052, s * y, -0.030), (0.118, s * y, 0.014), (0.108, s * y, 0.030), (0.172, s * y, -0.034), (0.160, s * y, -0.046))]),
                f"LegArm{s}", "MineLeg", "paint_dark", 0.003, 2, density=1.1)
    kit.add(mk.cyl(h + Vector((0.066, 0, -0.006)), h + Vector((0.140, 0, 0.000)), 0.0085, 10), "LegDamper", "MineLeg", "steel", 0.002, 1, density=0.9)
    kit.add(mk.cyl(h + Vector((0.164, -0.028, -0.036)), h + Vector((0.164, 0.028, -0.036)), 0.010, 12), "LegKnuckle", "MineLeg", "steel", 0.002, 1, density=0.9)
    horse = []
    for k in range(13):
        a = math.radians(180 * k / 12)
        horse.append((0.0, 0.0))
    outer = [(0.046 * math.cos(math.radians(a)), 0.046 * math.sin(math.radians(a))) for a in range(0, 181, 15)]
    inner = [(0.021 * math.cos(math.radians(a)), 0.021 * math.sin(math.radians(a))) for a in range(180, -1, -15)]
    shape = [(0.046, -0.020)] + outer + [(-0.046, -0.020), (-0.021, -0.020)] + inner + [(0.021, -0.020)]
    # 磁石は足の先で水平に置く（蹄の口を外へ向ける）。
    turn = Matrix.Translation(h + Vector((0.176, 0, -0.058))) @ rot_z(90)
    kit.add(mk.extrude(shape, 'z', -0.016, 0.014), "LegMagnet", "MineLeg", "redpaint", 0.004, 2, matrix=turn, density=1.3)
    tips = [[(a * 0.046, -0.020), (a * 0.021, -0.020), (a * 0.021, -0.006), (a * 0.046, -0.006)] for a in (-1, 1)]
    for i, t in enumerate(tips):
        kit.add(mk.extrude([(x * 1.02, y * 1.06 - 0.001) for x, y in t], 'z', -0.0175, 0.0155), f"LegPole{i}", "MineLeg", "steel", 0.003, 1, matrix=turn, density=1.1)


# -------------------------------------------------------------------- ヘリコプター

FUSE = [(-2.50, 2.50, 2.04, 0.50, 3.6), (-2.34, 2.545, 1.95, 0.585, 4.0), (-1.90, 2.56, 1.685, 0.640, 4.3), (-1.42, 2.56, 1.415, 0.650, 4.5), (-1.10, 2.56, 1.352, 0.650, 4.5),
        (0.00, 2.56, 1.350, 0.650, 4.5), (1.20, 2.56, 1.350, 0.650, 4.5), (1.52, 2.545, 1.352, 0.645, 4.2), (1.78, 2.475, 1.362, 0.628, 3.8), (2.02, 2.335, 1.380, 0.592, 3.4),
        (2.22, 2.170, 1.410, 0.530, 3.0), (2.38, 2.010, 1.450, 0.445, 2.7), (2.49, 1.880, 1.500, 0.340, 2.5), (2.56, 1.780, 1.560, 0.205, 2.3), (2.585, 1.700, 1.620, 0.060, 2.0)]


def heli(kit):
    kit.node("Heli", (0, 0, 0))
    H = "Heli"
    hull = Hull(FUSE)
    xs = sorted(set(np.round(np.concatenate([np.linspace(-2.50, -1.10, 15), np.linspace(-1.10, 1.45, 12), np.linspace(1.45, 2.30, 15), np.linspace(2.30, 2.585, 9)]), 4)))
    kit.add(hull.skin(xs, 60), "Fuselage", H, "paint", 0.0, density=1.0, angle=40, weighted=False)

    # ---- 操縦席の窓（前・上・横・足もと）。枠は胴の曲面に沿う。t は真上が 0、右の横が 0.25。
    def window(name, corners, sym=True, r=0.035, rim=0.020):
        """コーナーの並び (x, t) の窓を、右（と左）に作る。枠 → ガラス。"""
        for side in ((1, -1) if sym else (1,)):
            c = [(x, t if side > 0 else 1 - t if t > 0 else -t) for x, t in corners]
            c = [(x, (t + 0.5) % 1.0 - 0.5) for x, t in c] if max(abs(t) for _, t in corners) < 0.2 else c
            if side < 0:
                c = c[::-1]
            cx = sum(p[0] for p in c) / len(c)
            ct = sum(p[1] for p in c) / len(c)
            L = hull.length(cx)
            big = []
            for x, t in c:
                d = Vector((x - cx, (t - ct) * L))
                e = d * (1 + rim / max(d.length, 0.05) * 1.3)
                big.append((cx + e.x, ct + e.y / L))
            tag = name + ("" if side > 0 else "_Left")
            kit.add(hull.plate(big, 0.012, -0.01, r + rim), tag + "Frame", H, "paint_dark", 0.004, 1, density=0.9, angle=40)
            kit.add(hull.plate(c, 0.0165, 0.004, r), tag + "Glass", H, "glass", 0.0, density=1.0, angle=60)
    window("Shield", [(2.145, 0.010), (2.400, 0.012), (2.335, 0.132), (2.040, 0.128)])
    window("Brow", [(1.66, 0.086), (1.80, 0.086), (1.85, 0.132), (1.63, 0.136)], r=0.02, rim=0.016)
    window("Side", [(1.58, 0.158), (1.94, 0.154), (2.060, 0.246), (1.58, 0.264)])
    window("Quarter", [(2.020, 0.154), (2.300, 0.164), (2.345, 0.250), (2.150, 0.250)], r=0.025)
    window("Chin", [(2.10, 0.296), (2.435, 0.280), (2.425, 0.372), (2.14, 0.386)], r=0.03)
    # 窓の拭き取り棒。
    for side in (1, -1):
        a, b = hull.at(2.415, side * 0.066, 0.020), hull.at(2.22, side * 0.030, 0.026)
        kit.add(mk.tube([a, (a + b) / 2 + Vector((0.01, 0, 0.006)), b], 0.006, 6), f"Wiper{side}", H, "rubber", density=0.5)

    # ---- 丸窓（3 つずつ）・乗員の扉・点検口。
    for side in (1, -1):
        for i, x in enumerate((-1.02, -0.38, 0.26)):
            p, f = hull.spot(x, 0.25 * side + (0 if side > 0 else 1) - side * 0.032)
            n = f.col[2].copy()
            kit.add(mk.lathe([(0.100, -0.010), (0.100, 0.012), (0.090, 0.018), (0.078, 0.014), (0.078, 0.0)], p, n, 28), f"Port{i}_{side}Ring", H, "paint_dark", 0.002, 1, density=0.9)
            kit.add(mk.lathe([(0.079, 0.004), (0.060, 0.016), (0.032, 0.023), (0.0, 0.025)], p, n, 28), f"Port{i}_{side}Glass", H, "glass", 0.0, density=1.0, angle=60)
    door = lambda s: [(x, t if s > 0 else 1 - t) for x, t in ((0.72, 0.152), (1.30, 0.152), (1.30, 0.372), (0.72, 0.372))][::s]
    for side in (1, -1):
        kit.add(hull.plate(door(side), 0.011, -0.01, 0.06), f"Door{side}", H, "paint", 0.004, 2, density=1.0, angle=40)
        w = [(x, t if side > 0 else 1 - t) for x, t in ((0.82, 0.172), (1.20, 0.172), (1.20, 0.242), (0.82, 0.242))][::side]
        kit.add(hull.plate(w, 0.0165, 0.0, 0.03), f"DoorWindow{side}", H, "glass", 0.002, 1, density=1.0, angle=50)
        # 扉の取っ手と、上のレール、足掛け。
        t = (lambda v: v if side > 0 else 1 - v)
        kit.add(mk.tube([hull.at(1.235, t(0.285), 0.012), hull.at(1.235, t(0.285), 0.034), hull.at(1.235, t(0.315), 0.034), hull.at(1.235, t(0.315), 0.012)], 0.0075, 8), f"DoorHandle{side}", H, "steel", density=0.6)
        kit.add(hull.strip([(x, t(0.140)) for x in np.linspace(0.02, 1.34, 8)], 0.026, 0.016), f"DoorRail{side}", H, "gunmetal", 0.003, 1, density=0.7)
        for i, x in enumerate((-1.30, -1.30, -1.30)):
            p = hull.at(x, t(0.20 + 0.045 * i), 0.006)
            kit.add(mk.box(p, (0.10, 0.018, 0.030)), f"Step{i}_{side}", H, "void", 0.006, 1, density=0.5)
        for i, (x0, x1, t0, t1) in enumerate(((-0.72, -0.52, 0.128, 0.160), (-0.14, 0.02, 0.128, 0.158), (-1.78, -1.52, 0.235, 0.275), (0.42, 0.60, 0.205, 0.255))):
            c = [(x0, t(t0)), (x1, t(t0)), (x1, t(t1)), (x0, t(t1))][::side]
            kit.add(hull.plate(c, 0.008, -0.01, 0.02), f"Hatch{i}_{side}", H, "paint", 0.003, 1, density=0.9, angle=40)

    # ---- 横の張り出し（燃料タンク）。給油口・下げる段。
    for side in (1, -1):
        y = -0.685 * side
        sp = Hull([(-2.02, 1.740, 1.620, 0.030, 2.2), (-1.94, 1.800, 1.545, 0.090, 2.5), (-1.72, 1.850, 1.450, 0.145, 2.9), (-1.40, 1.862, 1.400, 0.165, 3.2), (0.95, 1.862, 1.400, 0.165, 3.2), (1.18, 1.840, 1.415, 0.150, 2.9),
                   (1.34, 1.775, 1.480, 0.100, 2.5), (1.42, 1.690, 1.560, 0.030, 2.2)], y)
        sx = [-2.02, -1.99, -1.94, -1.85, -1.72, -1.56, -1.40, -0.60, 0.2, 0.95, 1.07, 1.18, 1.27, 1.34, 1.39, 1.42]
        kit.add(sp.skin(sx, 36), f"Sponson{side}", H, "paint", 0.0, density=1.0, angle=45, weighted=False)
        t = (lambda v: v if side > 0 else 1 - v)
        for i, x in enumerate((-1.15, -0.35, 0.45)):
            p, f = sp.spot(x, t(0.135))
            kit.add(mk.lathe([(0.048, -0.008), (0.048, 0.008), (0.042, 0.012), (0.018, 0.012), (0.016, 0.018), (0.0, 0.018)], p, f.col[2], 20), f"FuelCap{i}_{side}", H, "gunmetal", 0.002, 1, density=0.9)
        for i, x in enumerate((-0.76, 0.06, 0.80)):
            kit.add(sp.strip([(x, t(v)) for v in np.linspace(0.03, 0.47, 12)], 0.022, 0.006), f"TankBand{i}_{side}", H, "paint_dark", 0.002, 1, density=0.7)
        # 横の位置灯。
        p, f = sp.spot(1.20, t(0.235))
        kit.add(mk.lathe([(0.026, -0.006), (0.026, 0.006), (0.018, 0.020), (0.0, 0.026)], p, f.col[2], 16), f"NavLight{side}", H, "greenlamp" if side > 0 else "redlamp", 0.0, density=0.8, angle=60)

    # ---- 前の塔と後ろの塔（ローターの軸と変速機の覆い）。
    fp = spread([(2.24, 2.13, 0.92, 0.430), (2.42, 2.115, 1.00, 0.390), (2.60, 2.095, 1.14, 0.335), (2.84, 2.065, 1.32, 0.295), (2.97, 2.040, 1.41, 0.270), (3.045, 1.990, 1.49, 0.230), (3.085, 1.910, 1.60, 0.160)], 17)
    kit.add(mast(fp, 40), "FrontPylon", H, "paint", 0.0, density=1.0, angle=45, weighted=False)
    ap = spread([(2.40, -0.86, -2.52, 0.470), (2.62, -1.02, -2.54, 0.420), (2.95, -1.18, -2.55, 0.375), (3.25, -1.28, -2.54, 0.335), (3.42, -1.34, -2.48, 0.295), (3.51, -1.42, -2.38, 0.245), (3.55, -1.56, -2.22, 0.170)], 19)
    kit.add(mast(ap, 44), "RearPylon", H, "paint", 0.0, density=1.0, angle=45, weighted=False)
    # 塔の前の空気取り入れ口（網と枠）、横の換気の羽板、点検の扉。
    for i, z in enumerate((2.74, 2.84, 2.94)):
        kit.add(mk.box((-1.085 - (z - 2.74) * 0.34, 0, z), (0.060, 0.34, 0.052)), f"Intake{i}", H, "void", 0.010, 2, density=0.6)
        kit.add(mk.box((-1.066 - (z - 2.74) * 0.34, 0, z + 0.036), (0.080, 0.40, 0.016)), f"IntakeLip{i}", H, "paint_dark", 0.004, 1, density=0.7)
    for side in (1, -1):
        for name, levels, x, z0, w in (("FrontLouver", fp, 1.72, 2.66, 0.25), ("RearLouver", ap, -2.14, 3.02, 0.29)):
            for i in range(5):
                q, nr = mast_side(levels, x, z0 + i * 0.043)
                q, nr = Vector((q.x, q.y * side, q.z)), Vector((nr.x, nr.y * side, nr.z))
                across = Vector((0, 0, 1)).cross(nr).normalized()
                out = (nr + Vector((0, 0, -0.55))).normalized()                # 羽板は下へ傾けて開く
                f = Matrix((across, across.cross(out) * -1, out)).transposed()
                kit.add(mk.box((0, 0, 0.004), (w, 0.012, 0.056)), f"{name}{i}_{side}", H, "paint_dark", 0.003, 1, matrix=Matrix.Translation(q) @ f.to_4x4(), density=0.7)

    # ---- エンジン（後ろの塔の両脇）。前に異物よけの網の半球、後ろに焼けた排気管。
    ex, ey, ez = -1.18, -0.615, 2.835
    o = Vector((ex, ey, ez))
    B = (-1, 0, 0)
    kit.add(mk.lathe([(0.176, 0.030), (0.196, 0.060), (0.204, 0.130), (0.204, 0.560), (0.196, 0.680), (0.176, 0.790), (0.164, 0.830), (0.150, 0.830)], o, B, 36), "Nacelle", H, "paint", 0.004, 2, sym=True, unique=True, density=1.0)
    kit.add(mk.lathe([(0.0, -0.118), (0.058, -0.110), (0.108, -0.086), (0.146, -0.046), (0.166, 0.006), (0.168, 0.040)], o, B, 36), "IntakeScreen", H, "screenmesh", 0.0, sym=True, density=1.2, angle=60)
    kit.add(mk.lathe([(0.168, 0.016), (0.184, 0.010), (0.190, 0.026), (0.184, 0.044), (0.168, 0.044)], o, B, 36, closed=True), "IntakeRing", H, "steel", 0.002, 1, sym=True, density=0.9)
    for x in (0.200, 0.470, 0.660):
        kit.add(mk.lathe([(0.200, x - 0.010), (0.2085, x - 0.008), (0.2085, x + 0.008), (0.200, x + 0.010)], o, B, 36), f"NacelleBand{int(x * 100)}", H, "paint_dark", 0.002, 1, sym=True, density=0.7)
    kit.add(mk.lathe([(0.150, 0.826), (0.146, 0.900), (0.154, 1.060), (0.160, 1.090), (0.148, 1.090), (0.140, 1.050), (0.132, 0.900), (0.130, 0.850)], o, B, 36), "ExhaustPipe", H, "exhaust", 0.0, sym=True, density=1.1, angle=45)
    kit.add(mk.lathe([(0.133, 0.900), (0.060, 0.905), (0.030, 0.960), (0.0, 0.985)], o, B, 28), "ExhaustCone", H, "void", 0.0, sym=True, density=0.6, angle=50)
    for i in range(6):
        a = math.radians(60 * i)
        p = o + Vector((-0.96, 0.095 * math.cos(a), 0.095 * math.sin(a)))
        kit.add(mk.box((0, 0, 0), (0.060, 0.006, 0.080)), f"ExhaustVane{i}", H, "exhaust", matrix=Matrix.Translation(p) @ Matrix.Rotation(a + math.pi / 2, 4, 'X'), sym=True, density=0.5)
    # 塔とつなぐ支え。
    kit.add(mk.convex([(ex - x, -y, z) for x, y, z in ((0.16, 0.36, 2.72), (0.16, 0.36, 2.92), (0.68, 0.36, 2.72), (0.68, 0.36, 2.92), (0.20, 0.56, 2.76), (0.20, 0.56, 2.90), (0.64, 0.56, 2.76), (0.64, 0.56, 2.90))]),
            "EngineMount", H, "paint", 0.008, 2, sym=True, density=0.9)
    kit.add(mk.cyl((ex - 0.30, -0.50, 2.66), (ex - 0.30, -0.44, 2.50), 0.022, 12), "EngineStrutA", H, "steel", 0.002, 1, sym=True, density=0.6)
    kit.add(mk.cyl((ex - 0.56, -0.50, 2.66), (ex - 0.56, -0.44, 2.50), 0.022, 12), "EngineStrutB", H, "steel", 0.002, 1, sym=True, density=0.6)
    # 補助動力の排気口（塔の後ろ）。
    kit.add(mk.cyl((-2.46, 0, 3.10), (-2.63, 0, 3.13), 0.060, 20), "ApuPipe", H, "exhaust", 0.004, 1, density=0.8)
    kit.add(mk.cyl((-2.62, 0, 3.129), (-2.632, 0, 3.131), 0.046, 20), "ApuHole", H, "void", density=0.5)

    # ---- 背の駆動軸の覆い（前後の塔をつなぐ）。
    top = [(-0.95, 2.556), (-0.86, 2.625), (0.88, 2.625), (1.02, 2.556)]
    kit.add(mk.extrude([(-0.125, 2.540), (0.125, 2.540), (0.110, 2.605), (0.060, 2.640), (-0.060, 2.640), (-0.110, 2.605)], 'x', -0.98, 1.16), "DriveTunnel", H, "paint", 0.010, 2, density=0.9)
    for i, x in enumerate(np.linspace(-0.78, 0.86, 6)):
        kit.add(mk.extrude([(-0.130, 2.540), (0.130, 2.540), (0.116, 2.611), (0.063, 2.647), (-0.063, 2.647), (-0.116, 2.611)], 'x', x - 0.012, x + 0.012), f"TunnelRib{i}", H, "paint_dark", 0.003, 1, density=0.6)
    # 背の上の空中線・灯・線切り。
    for i, (x, h, w) in enumerate(((0.10, 0.20, 0.10), (-0.55, 0.14, 0.08))):
        kit.add(mk.convex([(x + a * w * k, s * 0.006, 2.635 + b * h) for a, b, k in ((-0.7, 0, 1), (0.7, 0, 1), (-0.9, 1, 1), (0.0, 1, 1)) for s in (-1, 1)]), f"BladeAerial{i}", H, "paint_dark", 0.003, 1, density=0.7)
    kit.add(mk.lathe([(0.040, 0.0), (0.040, 0.020), (0.032, 0.045), (0.016, 0.060), (0.0, 0.064)], (-0.25, 0, 2.636), (0, 0, 1), 20), "Beacon", H, "redlamp", 0.0, density=0.8, angle=60)
    kit.add(mk.lathe([(0.046, -0.004), (0.046, 0.016), (0.040, 0.018)], (-0.25, 0, 2.636), (0, 0, 1), 20), "BeaconBase", H, "gunmetal", 0.002, 1, density=0.6)
    wc = hull.at(2.26, 0.0)
    kit.add(mk.convex([wc + Vector(p) for s in (-0.008, 0.008) for p in ((-0.10, s, -0.01), (0.06, s, -0.02), (0.02, s, 0.16), (-0.02, s, 0.16))]), "WireCutterTop", H, "steel", 0.002, 1, density=0.7)
    wb = hull.at(2.20, 0.5)
    kit.add(mk.convex([wb + Vector(p) for s in (-0.008, 0.008) for p in ((-0.12, s, 0.01), (0.05, s, 0.01), (0.10, s, -0.13), (0.06, s, -0.14))]), "WireCutterLow", H, "steel", 0.002, 1, density=0.7)
    # 鼻: 速度を測る管、下の首振りの観測装置。
    for side in (1, -1):
        p = hull.at(2.49, side * 0.17)
        kit.add(mk.tube([p, p + Vector((0.07, -side * 0.006, 0.006)), p + Vector((0.28, -side * 0.006, 0.006))], 0.0085, 8), f"Pitot{side}", H, "steel", density=0.5)
    eye = Vector((2.10, 0, 1.335))
    kit.add(mk.cyl(eye + Vector((0, 0, 0.085)), eye + Vector((0, 0, 0.030)), 0.085, 24), "EyeBase", H, "paint_dark", 0.004, 2, density=0.8)
    kit.add(mk.lathe([(0.0, -0.100), (0.044, -0.090), (0.078, -0.062), (0.098, -0.020), (0.100, 0.014), (0.088, 0.052)], eye, (0, 0, 1), 28), "EyeBall", H, "gunmetal", 0.0, density=0.9, angle=60)
    for i, (y, r) in enumerate(((-0.034, 0.030), (0.036, 0.024))):
        kit.add(mk.cyl(eye + Vector((0.060, y, -0.030)), eye + Vector((0.104, y, -0.036)), r, 18), f"EyeTube{i}", H, "gunmetal", 0.003, 1, density=0.8)
        kit.add(mk.cyl(eye + Vector((0.103, y, -0.036)), eye + Vector((0.106, y, -0.0365)), r * 0.82, 18), f"EyeLens{i}", H, "optic", density=0.9)

    # ---- 後ろ: 貨物の傾斜板（少し開いている）・開口・妨害弾の箱。
    kit.add(mk.convex([(-2.512, s * 0.42, 2.385) for s in (-1, 1)] + [(-2.512, s * 0.42, 2.10) for s in (-1, 1)] + [(-2.498, s * 0.42, 2.385) for s in (-1, 1)] + [(-2.498, s * 0.42, 2.10) for s in (-1, 1)]), "RearOpening", H, "void", 0.0, density=0.5)
    ramp = Matrix.Translation((-2.47, 0, 2.085)) @ Matrix.Rotation(math.radians(-18), 4, 'Y')
    kit.add(mk.box((-0.21, 0, 0), (0.44, 0.86, 0.040)), "Ramp", H, "paint", 0.008, 2, matrix=ramp, density=1.0)
    for i in range(6):
        kit.add(mk.box((-0.06 - i * 0.062, 0, 0.023), (0.016, 0.76, 0.010)), f"RampCleat{i}", H, "steel", 0.002, 1, matrix=ramp, density=0.6)
    for side in (1, -1):
        kit.add(mk.cyl((-2.44, side * 0.40, 2.36), ramp @ Vector((-0.30, side * 0.40, 0.03)), 0.014, 10), f"RampRod{side}", H, "steel", 0.002, 1, density=0.5)
        for i, (x, z) in enumerate(((-2.06, 2.26), (-2.26, 2.19))):
            t = 0.205
            p, f = hull.spot(x, t if side > 0 else 1 - t)
            m = Matrix.Translation(p) @ f.to_4x4() @ Matrix.Rotation(math.radians(20 * side), 4, 'Z')
            kit.add(mk.box((0, 0, 0.022), (0.130, 0.110, 0.060)), f"Flare{i}_{side}", H, "gunmetal", 0.005, 2, matrix=m, density=0.9)
            for a in range(3):
                for b in range(2):
                    kit.add(mk.box((-0.040 + a * 0.040, -0.024 + b * 0.048, 0.052), (0.028, 0.034, 0.006)), f"FlareCell{i}{a}{b}_{side}", H, "void", matrix=m, density=0.4)

    # ---- 脚: 前は 2 輪ずつ、後ろは 1 輪ずつ。緩衝の筒と斜めの腕。
    def wheel(name, c, r, w):
        c = Vector(c)
        half = w / 2
        kit.add(mk.lathe([(r * 0.52, -half * 0.72), (r * 0.60, -half), (r * 0.86, -half), (r * 0.97, -half * 0.72), (r, -half * 0.30), (r, half * 0.30), (r * 0.97, half * 0.72), (r * 0.86, half), (r * 0.60, half), (r * 0.52, half * 0.72)], c, (0, 1, 0), 30),
                name + "Tyre", H, "rubber", 0.003, 1, sym=True, density=0.9)
        for s in (-1, 1):
            kit.add(mk.lathe([(0.0, half * 0.46), (r * 0.16, half * 0.46), (r * 0.20, half * 0.66), (r * 0.30, half * 0.60), (r * 0.44, half * 0.60), (r * 0.53, half * 0.86), (r * 0.56, half * 0.74)], c, (0, s, 0), 24), f"{name}Rim{s}", H, "steel", 0.0, sym=True, density=0.8, angle=35)
    fx = 0.98
    kit.add(mk.cyl((fx, -0.50, 1.44), (fx, -0.50, 1.20), 0.042, 18), "FrontOleo", H, "paint_dark", 0.004, 2, sym=True, density=0.8)
    kit.add(mk.cyl((fx, -0.50, 1.21), (fx, -0.50, 1.08), 0.028, 16), "FrontPiston", H, "steel", 0.002, 1, sym=True, density=0.8)
    kit.add(mk.cyl((fx, -0.395, 1.065), (fx, -0.605, 1.065), 0.022, 14), "FrontAxle", H, "steel", 0.002, 1, sym=True, density=0.6)
    for i, (a, b) in enumerate((((fx - 0.055, 1.19), (fx - 0.110, 1.135)), ((fx - 0.110, 1.135), (fx - 0.050, 1.08)))):
        kit.add(mk.cyl((a[0], -0.50, a[1]), (b[0], -0.50, b[1]), 0.013, 10), f"FrontScissor{i}", H, "steel", 0.002, 1, sym=True, density=0.5)
    wheel("FrontIn", (fx, -0.415, 1.065), 0.155, 0.085)
    wheel("FrontOut", (fx, -0.585, 1.065), 0.155, 0.085)
    rx = -1.50
    kit.add(mk.cyl((rx + 0.02, -0.66, 1.50), (rx, -0.66, 1.24), 0.040, 18), "RearOleo", H, "paint_dark", 0.004, 2, sym=True, density=0.8)
    kit.add(mk.cyl((rx, -0.66, 1.25), (rx - 0.006, -0.66, 1.10), 0.026, 16), "RearPiston", H, "steel", 0.002, 1, sym=True, density=0.8)
    kit.add(mk.cyl((rx + 0.26, -0.62, 1.42), (rx + 0.01, -0.655, 1.11), 0.024, 12), "RearArm", H, "paint_dark", 0.003, 1, sym=True, density=0.7)
    kit.add(mk.cyl((rx, -0.62, 1.075), (rx, -0.79, 1.075), 0.021, 14), "RearAxle", H, "steel", 0.002, 1, sym=True, density=0.6)
    wheel("Rear", (rx, -0.755, 1.075), 0.155, 0.095)

    # ---- 腹: 2 つの貨物フック（梁・首・鉤・掛け金）、作業灯、点検口。
    for i, x in enumerate((0.66, -0.66)):
        kit.add(mk.box((x, 0, 1.330), (0.16, 0.50, 0.060)), f"HookBeam{i}", H, "paint_dark", 0.008, 2, density=0.8)
        kit.add(mk.box((x, 0, 1.285), (0.10, 0.12, 0.070)), f"HookBlock{i}", H, "gunmetal", 0.010, 2, density=0.8)
        kit.add(mk.tube([(x, 0, 1.255), (x, 0, 1.205), (x + 0.052, 0, 1.165), (x + 0.045, 0, 1.105), (x - 0.012, 0, 1.085), (x - 0.056, 0, 1.118), (x - 0.050, 0, 1.150)], 0.019, 10, smooth_steps=4), f"Hook{i}", H, "steel", density=0.9)
        kit.add(mk.cyl((x - 0.046, 0, 1.152), (x - 0.006, 0, 1.196), 0.0095, 8), f"HookLatch{i}", H, "amberpaint", density=0.6)
    for i, x in enumerate((1.50, -0.02)):
        p = Vector((x, 0.0 if i == 0 else 0.24, 1.345))
        kit.add(mk.lathe([(0.060, 0.0), (0.060, 0.050), (0.048, 0.060)], p, (0.25, 0, -1), 22), f"FloodCan{i}", H, "gunmetal", 0.003, 1, density=0.7)
        kit.add(mk.lathe([(0.049, 0.054), (0.030, 0.060), (0.0, 0.062)], p, (0.25, 0, -1), 22), f"FloodLamp{i}", H, "lamp", 0.0, density=0.7, angle=60)

    sling(kit)
    rotor(kit, "RotorFront", FRONT_HUB, 1)
    rotor(kit, "RotorRear", REAR_HUB, -1)


# 吊り具の寸法（CarrierHelicopterView と同じ値にする。フックの輪の下の端・枠の角・車体の角の金具）。
HOOK = (0.66, 1.015)               # x（前後）・高さ
FRAME = (0.66, 0.66, 0.16)         # 枠の角の x・y・高さ
LUG_FRONT = (0.45, 0.60, -1.275)   # 車体の角の吊り金具。前は斜めの板の上の端、後ろは機関室の上の角（面は地面から 0.81m。輪の分だけ上）
LUG_REAR = (-0.63, 0.60, -1.275)
UP_LENGTH, LOW_LENGTH = 1.00, 1.24


def sling(kit):
    """吊り枠: 2 つのフック → 枠の四隅 → 車体の四隅。枠が帯を外へ広げるので、砲塔に触れない。"""
    for sx in (1, -1):
        hook = Vector((sx * HOOK[0], 0, 1.105))
        kit.add(mk.tube([hook + Vector((0, 0.052 * math.cos(a), -0.052 + 0.052 * math.sin(a))) for a in np.linspace(0, 2 * math.pi, 16, endpoint=False)], 0.012, 8, cyclic=True), f"SlingRing{sx}", "Heli", "steel", density=0.7)
    fx, fy, fz = FRAME
    kit.node("Frame", (0, 0, fz), "Heli")
    for side in (1, -1):
        kit.add(mk.box((0, side * fy, fz), (fx * 2 + 0.16, 0.070, 0.090)), f"FrameSide{side}", "Frame", "hazard", 0.007, 2, density=1.0)
        kit.add(mk.box((side * fx, 0, fz), (0.070, fy * 2 - 0.070, 0.080)), f"FrameEnd{side}", "Frame", "hazard", 0.007, 2, density=1.0)
    for sx in (1, -1):
        for sy in (1, -1):
            c = Vector((sx * fx, sy * fy, fz))
            kit.add(mk.box(c, (0.110, 0.110, 0.120)), f"FrameCorner{sx}{sy}", "Frame", "gunmetal", 0.010, 2, density=0.8)
            shackle(kit, f"ShackleUp{sx}{sy}", "Frame", c + Vector((0, 0, 0.085)), Vector((0, -sy * 0.65, 0.76)).normalized())
            shackle(kit, f"ShackleMid{sx}{sy}", "Frame", c + Vector((0, 0, -0.085)), Vector((0, 0, -1)))
    # 吊り帯 1 本（原点から +Z へ、決まった長さ）。下の帯の先には、車体の金具につなぐ輪。
    for name, length in (("StrapUp", UP_LENGTH), ("StrapLow", LOW_LENGTH)):
        o = Vector(PLACE[name])
        kit.node(name, o, "Heli")
        kit.add(mk.box(o + Vector((0, 0, length / 2)), (0.062, 0.026, length)), name, name, "webbing", 0.003, 1, density=0.7)
        for k, t in enumerate((0.055, length - 0.055)):
            kit.add(mk.box(o + Vector((0, 0, t)), (0.070, 0.040, 0.110)), f"{name}Sewn{k}", name, "rubber", 0.003, 1, density=0.6)
    shackle(kit, "ShackleLow", "StrapLow", o + Vector((0, 0, LOW_LENGTH + 0.035)), Vector((0, 0, -1)))


def shackle(kit, name, node, p, d):
    f = mk.frame(d).to_4x4()
    m = Matrix.Translation(p) @ f
    kit.add(mk.tube([(-0.024, 0, -0.018), (-0.026, 0, 0.018), (-0.016, 0, 0.040), (0.0, 0, 0.048), (0.016, 0, 0.040), (0.026, 0, 0.018), (0.024, 0, -0.018)], 0.0075, 8, smooth_steps=2), name, node, "steel", matrix=m, density=0.6)
    kit.add(mk.cyl((-0.036, 0, -0.012), (0.038, 0, -0.012), 0.0085, 8), name + "Pin", node, "amberpaint", 0.002, 1, matrix=m, density=0.5)


def rotor(kit, node, hub, turn):
    """ローター 1 つ: 軸・回転斜板・3 本の腕（羽の根もとの筒・がたつき止め・角度を変える棒）・羽。turn は回る向き（上から見て + が反時計回り）。"""
    h = Vector(hub)
    kit.node(node, h, "Heli")
    Z = (0, 0, 1)
    kit.add(mk.lathe([(0.066, -0.070), (0.066, 0.140), (0.0, 0.140)], h, Z, 24), node + "Mast", node, "steel", 0.003, 1, density=0.8)
    kit.add(mk.lathe([(0.150, -0.046), (0.168, -0.034), (0.168, -0.006), (0.150, 0.004), (0.070, 0.006)], h, Z, 32), node + "Swash", node, "gunmetal", 0.003, 2, density=0.9)
    kit.add(mk.lathe([(0.108, 0.066), (0.126, 0.082), (0.126, 0.150), (0.108, 0.168), (0.070, 0.172)], h, Z, 32), node + "HubDrum", node, "gunmetal", 0.004, 2, density=0.9)
    kit.add(mk.lathe([(0.112, 0.166), (0.104, 0.192), (0.076, 0.214), (0.036, 0.226), (0.0, 0.229)], h, Z, 32), node + "HubCap", node, "ident", 0.0, density=0.9, angle=60)
    for i in range(6):
        a = math.radians(60 * i + 30)
        p = h + Vector((0.116 * math.cos(a), 0.116 * math.sin(a), 0.168))
        kit.add(mk.cyl(p, p + Vector((0, 0, 0.012)), 0.011, 6), f"{node}Bolt{i}", node, "steel", 0.0015, 1, density=0.6)
    first = None
    for i in range(3):
        m = Matrix.Translation(h + Vector((0, 0, 0.116))) @ rot_z(120 * i) @ Matrix.Rotation(math.radians(-3.0), 4, 'Y')
        parts = []
        if i == 0:
            def add(bm, name, mat, *rest, **more):
                parts.append(kit.add(bm, node + name, node, mat, *rest, matrix=m, **more))
            add(mk.box((0.160, 0, 0), (0.130, 0.090, 0.060)), "Yoke", "gunmetal", 0.008, 2, density=0.8)
            add(mk.cyl((0.190, 0, -0.062), (0.190, 0, 0.062), 0.024, 16), "FlapPin", "steel", 0.003, 1, density=0.8)
            add(mk.lathe([(0.040, 0.200), (0.056, 0.215), (0.056, 0.400), (0.046, 0.430), (0.040, 0.430)], (0, 0, 0), (1, 0, 0), 20), "PitchHousing", "steel", 0.003, 2, density=0.9)
            add(mk.cyl((0.250, turn * 0.078, 0.014), (0.430, turn * 0.082, 0.014), 0.021, 14), "Damper", "brass", 0.003, 1, density=0.8)
            add(mk.box((0.300, turn * 0.060, 0.0), (0.040, 0.060, 0.030)), "DamperBracket", "gunmetal", 0.004, 1, density=0.6)
            add(mk.convex([(0.240, -turn * y, z) for y in (0.040, 0.118) for z in (-0.016, 0.016)] + [(0.300, -turn * y, z) for y in (0.040, 0.100) for z in (-0.016, 0.016)]), "PitchHorn", "gunmetal", 0.004, 1, density=0.7)
            add(mk.cyl((0.252, -turn * 0.104, -0.014), (0.150, -turn * 0.104, -0.135), 0.0095, 10), "PitchLink", "steel", 0.0, density=0.6)
            add(mk.convex([(x, y, z) for x, w, t in ((0.420, 0.050, 0.030), (0.470, 0.062, 0.026), (0.600, 0.080, 0.016)) for y in (-w, w) for z in (-t, t)]), "Cuff", "gunmetal", 0.006, 2, density=0.8)
            add(blade(turn), "Blade", "blade", 0.0, density=0.75, angle=40, weighted=False)
            first = (parts, m)
        else:
            src, m0 = first
            for p in src:
                kit.instance(p, m @ m0.inverted(), name=f"{p.name}_{i}")


def blade(turn):
    """羽: 前が丸く後ろが薄い断面。根もとは立て、先へねじり下ろす。先は後ろへ斜めに落とす。"""
    chord = 0.235
    section = []
    for s in (1, -1):
        for x in ((0.0, 0.02, 0.07, 0.18, 0.34, 0.55, 0.78, 1.0) if s > 0 else (0.78, 0.55, 0.34, 0.18, 0.07, 0.02)):
            t = 0.60 * (0.2969 * math.sqrt(x) - 0.1260 * x - 0.3516 * x ** 2 + 0.2843 * x ** 3 - 0.1036 * x ** 4) * (1.0 if s > 0 else 0.72)
            section.append((x, s * max(t, 0.004)))
    n = len(section)
    verts, faces = [], []
    stations = [0.50, 0.58, 0.72, 1.0, 1.4, 1.8, 2.2, 2.42, 2.50, 2.54, ROTOR_R]
    for r in stations:
        f = (r - 0.5) / (ROTOR_R - 0.5)
        c = chord * (0.42 + 0.58 * min(1, (r - 0.5) / 0.16))
        sweep = 0.0
        if r > 2.44:
            g = (r - 2.44) / (ROTOR_R - 2.44)
            c *= 1 - 0.42 * g * g
            sweep = 0.055 * g * g
        a = math.radians(11 - 9 * f)
        for x, z in section:
            y = (0.27 - x) * c - sweep                     # 前縁は +（回る向き）
            zz = z * c
            y, zz = y * math.cos(a) - zz * math.sin(a), y * math.sin(a) + zz * math.cos(a)
            verts.append((r, turn * y, zz - 0.055 * f * f))
    for i in range(len(stations) - 1):
        for k in range(n):
            j = (k + 1) % n
            faces.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
    faces += [tuple(range(n)), tuple(range((len(stations) - 1) * n, len(stations) * n))[::-1]]
    return mk.bm_from(verts, faces)


def build(kit, only=None):
    for name, make in (("shells", shells), ("mine", mine), ("heli", heli)):
        if only is None or name in only:
            make(kit)
    # 小さな物は、近くで見ても文字や目盛りが読めるように、絵の細かさを上げる。
    for p in kit.parts:
        if p.node in ("Shell", "Flak"):
            p.density *= 1.7
        elif p.node in ("Mine", "MineLeg", "Lamp"):
            p.density *= 2.0
    return kit
