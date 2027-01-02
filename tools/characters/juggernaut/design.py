"""JUGGERNAUT の戦車の形（docs/13 3.37）。build(kit) が全部の部品を作る。

設計（この戦車だけのもの。実物のどれか 1 両の写しではない）:
- 1 人乗りの豆戦車。全長 1.6m・全高 1.9m（JUGGERNAUT の当たり 1.5m × 1.9m）で、身長 1.5m の人が座って収まる実寸。
- 砲塔は、砲を真ん中の溝にはさむ左右 2 枚の楔形の装甲（空間装甲）。溝が前と上へ抜けているので、砲を真上まで上げられる。
- 砲は太く短い大口径の榴弾砲。排煙器と 2 段の砲口制退器。
- 足回りは、大きな転輪を互い違いに重ねた 5 組と、前の誘導輪・後ろの起動輪。履帯の板は 1 枚ずつ本物の形で、道のりに沿って流れる。
- 砲塔の上に、人が上半身を出せる円筒の司令塔（内径 0.47m）と、後ろへ開くハッチ。中に座席・操縦桿・画面・砲尾・弾の棚。
"""
import math
import os
import sys

import bmesh
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
import modelkit as mk  # noqa: E402

# 砲の軸の高さ（シミュレーションの砲弾を出す高さ: 当たりの中心 0.95 + 0.35）。
GUN_Z = 1.30
TRUNNION = (0.27, 0.0, GUN_Z)
TURRET = (-0.06, 0.0, 0.88)
HATCH_CENTER = (-0.15, 0.0)
HATCH_HINGE = (-0.15 - 0.285, 0.0, 1.668)
MUZZLE_X = 1.56
BODY = (0.0, 0.0, 0.45)

# 足回り（右側。y は負）。
TRACK_Y0, TRACK_Y1 = -0.345, -0.605
TRACK_YC = (TRACK_Y0 + TRACK_Y1) / 2
WHEEL_R = 0.172
WHEEL_Z = 0.232
OUTER_X = (-0.36, 0.0, 0.36)
INNER_X = (-0.18, 0.18)
IDLER = (0.612, 0.378)
IDLER_R = 0.128
SPROCKET = (-0.612, 0.378)
SPROCKET_R = 0.1385
ROLLERS = (-0.22, 0.2)
PIN = 0.016
LINKS = 40


def rot_y(deg):
    # 横から見て（+X が右、+Z が上）反時計回りに deg 度。
    return Matrix.Rotation(-math.radians(deg), 3, 'Y')


# -------------------------------------------------------------------- 履帯の道のり

class TrackPath:
    """履帯のピンの線（横から見た閉じた道のり。上を前へ、前を下へ、下を後ろへ回る）。"""

    def __init__(self):
        circles = [((IDLER[0], IDLER[1]), IDLER_R + PIN), ((OUTER_X[2], WHEEL_Z), WHEEL_R + PIN),
                   ((OUTER_X[0], WHEEL_Z), WHEEL_R + PIN), ((SPROCKET[0], SPROCKET[1]), SPROCKET_R + PIN)]
        n = len(circles)
        normals = []
        for i in range(n):
            (ax, az), ra = circles[i]
            (bx, bz), rb = circles[(i + 1) % n]
            dx, dz = bx - ax, bz - az
            d = math.hypot(dx, dz)
            ux, uz = dx / d, dz / d
            c = (ra - rb) / d
            s = math.sqrt(1 - c * c)
            normals.append((ux * c - uz * s, uz * c + ux * s))
        pts = []
        for i in range(n):
            (cx, cz), r = circles[i]
            a0 = math.atan2(normals[i - 1][1], normals[i - 1][0])
            a1 = math.atan2(normals[i][1], normals[i][0])
            while a1 > a0:
                a1 -= 2 * math.pi
            steps = max(2, int((a0 - a1) / math.radians(2)))
            for k in range(steps + 1):
                a = a0 + (a1 - a0) * k / steps
                pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
            # 次の円への直線（上の面は、支えの間で少しだけたるむ）。
            nx = circles[(i + 1) % n]
            q = (nx[0][0] + nx[1] * normals[i][0], nx[0][1] + nx[1] * normals[i][1])
            p = pts[-1]
            for k in range(1, 40):
                t = k / 40
                x, z = p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t
                if i == n - 1:
                    stops = [p[0], ROLLERS[0], ROLLERS[1], q[0]]
                    for a, b in zip(stops, stops[1:]):
                        if a <= x <= b:
                            u = (x - a) / (b - a)
                            z -= 0.014 * 4 * u * (1 - u)
                pts.append((x, z))
        self.pts = pts + [pts[0]]
        self.s = [0.0]
        for a, b in zip(self.pts, self.pts[1:]):
            self.s.append(self.s[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
        self.length = self.s[-1]
        self.pitch = self.length / LINKS

    def at(self, s):
        s %= self.length
        lo, hi = 0, len(self.s) - 1
        while hi - lo > 1:
            mid = (lo + hi) // 2
            if self.s[mid] <= s:
                lo = mid
            else:
                hi = mid
        a, b = self.pts[lo], self.pts[hi]
        t = (s - self.s[lo]) / max(1e-9, self.s[hi] - self.s[lo])
        return a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t

    def frame(self, s):
        """板 1 枚の真ん中と向き（角度。前後のピンを結ぶ弦）。"""
        ax, az = self.at(s - self.pitch / 2)
        bx, bz = self.at(s + self.pitch / 2)
        return (ax + bx) / 2, (az + bz) / 2, math.atan2(bz - az, bx - ax)


# -------------------------------------------------------------------- 小さな部品

class Small:
    """くり返し使う小さな部品（1 つ目だけ絵を描き、ほかは写し）。"""

    def __init__(self, kit):
        self.kit = kit
        self.made = {}

    def _put(self, key, make, node, matrix, sym):
        if key not in self.made:
            part = make()
            self.made[key] = part
            base = part.base_matrix
        else:
            base = self.made[key].base_matrix
        part = self.made[key]
        if not part.used:
            # 1 つ目は、置く所へ動かして使う。
            r = np.array(matrix.to_3x3(), np.float32)
            t = np.array(matrix.translation, np.float32)
            part.co = part.co @ r.T + t
            part.normal = part.normal @ r.T
            part.node = node
            part.used = True
            part.placed = matrix
            self.kit.parts.append(part)
            if sym:
                self.kit.mirror(part)
            return part
        return self.kit.instance(part, matrix @ part.placed.inverted() @ base, node=node, sym=sym)

    def _new(self, bm, name, mat, **kw):
        part = self.kit.add(bm, name, "", mat, **kw)
        self.kit.parts.remove(part)
        part.used = False
        part.base_matrix = Matrix.Identity(4)
        return part

    def bolt(self, node, pos, normal, r=0.011, h=0.008, mat="paint", sym=False):
        """六角のボルトの頭（座金つき）。"""
        key = ("bolt", mat, round(r, 4))

        def make():
            bm = mk.lathe([(r, 0), (r, h * 0.8), (r * 0.78, h), (0, h)], (0, 0, 0), (0, 0, 1), 6)
            if r > 0.008:
                bm = mk.merge(bm, mk.lathe([(r * 1.35, 0), (r * 1.35, h * 0.3), (0, h * 0.3)], (0, 0, 0), (0, 0, 1), 10))
            # 見えない底の面は外す。
            low = min(v.co.z for v in bm.verts)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < low + 1e-6 for v in f.verts)], context='FACES')
            return self._new(bm, "Bolt", mat, density=1.6, weighted=False)
        m = Matrix.Translation(pos) @ mk.frame(normal).to_4x4()
        return self._put(key, make, node, m, sym)

    def rivet(self, node, pos, normal, r=0.009, mat="paint", sym=False):
        key = ("rivet", mat, round(r, 4))

        def make():
            bm = mk.lathe([(r, 0), (r * 0.92, r * 0.4), (r * 0.55, r * 0.72), (0, r * 0.82)], (0, 0, 0), (0, 0, 1), 10)
            return self._new(bm, "Rivet", mat, density=1.6, weighted=False)
        m = Matrix.Translation(pos) @ mk.frame(normal).to_4x4()
        return self._put(key, make, node, m, sym)


# -------------------------------------------------------------------- 足回り

def running_gear(kit, small):
    path = TrackPath()
    side = "Gear_R"
    y_out, y_in = TRACK_Y1, TRACK_Y0

    # 転輪: 皿形の鋼の円盤（肉抜きの穴 6 つ、ボルト 8 本、ふた）と、ゴムの輪。
    def wheel_disc(r, y0, depth, holes, name, density=1.0):
        prof = [(0.0, 0.030), (0.034, 0.030), (0.040, 0.024), (0.040, 0.010), (0.062, 0.006), (0.075, -0.004), (r - 0.034, -0.012),
                (r - 0.028, 0.004), (r - 0.016, 0.004), (r - 0.016, -depth), (0.0, -depth)]
        cuts = []
        for i in range(holes):
            a = 2 * math.pi * (i + 0.5) / holes
            rr = (0.075 + r - 0.034) / 2
            c = Vector((rr * math.cos(a), 0, rr * math.sin(a)))
            cuts.append(mk.cyl(c + Vector((0, y0 - 0.05, 0)), c + Vector((0, y0 + depth + 0.05, 0)), min(0.021, (r - 0.034 - 0.075) * 0.42), 8))
        # 角の丸みは絵（法線）で出す。形の角は増やさない。
        bm = mk.lathe(prof, (0, y0, 0), (0, -1, 0), 28)
        return kit.add(bm, name, side, "paint_dark", cuts=cuts, density=density, angle=38, weighted=False)

    def tire(r, y0, depth, name, density=1.0):
        w = depth + 0.006
        prof = [(r - 0.020, 0.006), (r - 0.007, 0.006), (r, -0.004), (r, -w + 0.004), (r - 0.007, -w - 0.004), (r - 0.020, -w - 0.004)]
        return kit.add(mk.lathe(prof, (0, y0, 0), (0, -1, 0), 28, closed=True), name, side, "rubber", density=density, angle=50, weighted=False)

    def hub_bolts(part_list, x, z, y, r, n):
        for i in range(n):
            a = 2 * math.pi * i / n
            part_list.append(small.bolt(side, (x + r * math.cos(a), y, z + r * math.sin(a)), (0, -1, 0), 0.0065, 0.007, mat="paint_dark"))

    def spin(parts, x, z, r):
        # 回る部品の印（中心と、1m 進むと回る角度）。シェーダーが回す。
        for p in parts:
            p.extra = ("wheel", x, z, 1.0 / r)

    outer_disc = wheel_disc(WHEEL_R, y_out + 0.006, 0.075, 6, "WheelOuter")
    outer_tire = tire(WHEEL_R, y_out + 0.006, 0.075, "WheelOuterTire")
    inner_disc = wheel_disc(WHEEL_R, y_out + 0.120, 0.095, 6, "WheelInner", 0.5)
    inner_tire = tire(WHEEL_R, y_out + 0.120, 0.095, "WheelInnerTire", 0.5)
    for (disc, rubber, xs) in ((outer_disc, outer_tire, OUTER_X), (inner_disc, inner_tire, INNER_X)):
        moved = []
        for x in xs[1:]:
            m = Matrix.Translation((x, 0, WHEEL_Z)) @ Matrix.Rotation(x * 5.0, 4, 'Y')
            group = [kit.instance(disc, m), kit.instance(rubber, m)]
            if disc is outer_disc:
                hub_bolts(group, x, WHEEL_Z, y_out + 0.002, 0.052, 8)
            spin(group, x, WHEEL_Z, WHEEL_R)
            moved.append(group)
        for p in (disc, rubber):
            p.co = p.co + [xs[0], 0, WHEEL_Z]
        group = [disc, rubber]
        if disc is outer_disc:
            hub_bolts(group, xs[0], WHEEL_Z, y_out + 0.002, 0.052, 8)
        spin(group, xs[0], WHEEL_Z, WHEEL_R)

    # 誘導輪（前）: 6 本の腕の鋼の輪。
    cuts = []
    for i in range(6):
        a0 = 2 * math.pi * i / 6 + 0.16
        a1 = 2 * math.pi * (i + 1) / 6 - 0.16
        ri, ro = 0.050, IDLER_R - 0.026
        poly = [(ri * math.cos(a0 + 0.12), ri * math.sin(a0 + 0.12))]
        poly += [(ro * math.cos(a0 + (a1 - a0) * k / 3), ro * math.sin(a0 + (a1 - a0) * k / 3)) for k in range(4)]
        poly += [(ri * math.cos(a1 - 0.12), ri * math.sin(a1 - 0.12))]
        cuts.append(mk.extrude([(IDLER[0] + px, IDLER[1] + pz) for px, pz in poly], 'y', y_out - 0.05, y_in + 0.05))
    prof = [(0, 0.018), (0.030, 0.018), (0.038, 0.010), (0.040, 0.0), (IDLER_R - 0.022, -0.012), (IDLER_R - 0.016, 0.0), (IDLER_R, -0.004),
            (IDLER_R, -0.070), (0, -0.070)]
    idler = kit.add(mk.lathe(prof, (IDLER[0], y_out + 0.008, IDLER[1]), (0, -1, 0), 28), "Idler", side, "paint_dark", cuts=cuts, angle=38, weighted=False)
    idler_in = kit.instance(idler, Matrix.Translation((0, 0.150, 0)))
    group = [idler, idler_in]
    hub_bolts(group, IDLER[0], IDLER[1], y_out - 0.004, 0.024, 6)
    spin(group, IDLER[0], IDLER[1], IDLER_R + PIN)

    # 起動輪（後ろ）: 履帯の穴にかみ合う 11 枚の歯。
    teeth = 11
    poly = []
    for i in range(teeth):
        a = 2 * math.pi * i / teeth
        w = 2 * math.pi / teeth
        for (da, r) in ((-0.30, SPROCKET_R - 0.006), (-0.17, SPROCKET_R + 0.020), (0.0, SPROCKET_R + 0.025), (0.17, SPROCKET_R + 0.020), (0.30, SPROCKET_R - 0.006)):
            poly.append((SPROCKET[0] + r * math.cos(a + da * w), SPROCKET[1] + r * math.sin(a + da * w)))
    holes = []
    for i in range(6):
        a = 2 * math.pi * (i + 0.5) / 6
        c = Vector((SPROCKET[0] + 0.088 * math.cos(a), 0, SPROCKET[1] + 0.088 * math.sin(a)))
        holes.append(mk.cyl(c + Vector((0, y_out - 0.05, 0)), c + Vector((0, y_in + 0.05, 0)), 0.017, 8))
    ring = kit.add(mk.extrude(poly, 'y', y_out + 0.030, y_out + 0.055), "Sprocket", side, "steel", cuts=holes, angle=38, weighted=False)
    ring_in = kit.instance(ring, Matrix.Translation((0, 0.150, 0)))
    hub = kit.add(mk.lathe([(0, 0.044), (0.030, 0.042), (0.044, 0.030), (0.050, 0.012), (0.074, 0.006), (0.078, -0.02), (0.078, -0.20), (0, -0.20)],
                           (SPROCKET[0], y_out + 0.030, SPROCKET[1]), (0, -1, 0), 24), "SprocketHub", side, "paint_dark", angle=38, weighted=False)
    group = [ring, ring_in, hub]
    hub_bolts(group, SPROCKET[0], SPROCKET[1], y_out + 0.022, 0.062, 10)
    spin(group, SPROCKET[0], SPROCKET[1], SPROCKET_R + PIN)

    # 上の支えの輪。
    top = path.at(0.0)
    roller = kit.add(mk.lathe([(0, 0.004), (0.020, 0.004), (0.026, -0.004), (0.030, 0), (0.034, -0.006), (0.034, -0.05), (0, -0.05)],
                              (ROLLERS[0], y_out + 0.03, 0.446), (0, -1, 0), 14), "Roller", side, "rubber", density=0.6)
    second = kit.instance(roller, Matrix.Translation((ROLLERS[1] - ROLLERS[0], 0, 0)))
    spin([roller], ROLLERS[0], 0.446, 0.034)
    spin([second], ROLLERS[1], 0.446, 0.034)

    # 転輪の腕（トーションバーの揺れ腕）と、車体の横の軸の受け（隙間から見える奥の暗い形）。
    for i, x in enumerate(sorted(OUTER_X + INNER_X)):
        kit.add(mk.convex([Vector(p) for p in _arm(x, y_in)]), f"Arm{i}", side, "steel", bevel=0.004, seg=1, density=0.4)

    # 履帯の板 1 枚（ピンの線が z = 0、長さは x、外が +z）。
    p = path.pitch
    w0, w1 = y_out, y_in
    # 鋳鋼の板と、前後のちょうつがい（互い違い）、真ん中の案内の歯（転輪の間を通る）。
    def knuckle(x, y0, y1):
        return mk.lathe([(0.0115, 0), (0.0115, abs(y1 - y0))], (x, max(y0, y1), 0.002), (0, -1, 0), 6)
    body = mk.merge(
        mk.box((0, (w0 + w1) / 2, 0.008), (p * 0.66, abs(w1 - w0) - 0.030, 0.026)),
        knuckle(-p / 2, w0 + 0.014, w0 + 0.075), knuckle(-p / 2, w1 - 0.075, w1 - 0.014), knuckle(p / 2, w0 + 0.078, w1 - 0.078),
        mk.convex([(-0.020, w0 + 0.100, -0.004), (0.020, w0 + 0.100, -0.004), (-0.020, w0 + 0.116, -0.004), (0.020, w0 + 0.116, -0.004),
                   (-0.007, w0 + 0.104, -0.044), (0.007, w0 + 0.104, -0.044), (-0.007, w0 + 0.112, -0.044), (0.007, w0 + 0.112, -0.044)]))
    link = kit.add(body, "Link", side, "track", density=1.4, angle=50, weighted=False)
    # 端の継ぎ手（横から見える。ピンの頭つき）。
    ends = mk.merge(*[mk.extrude([(x * p * 0.5 + dx, dz) for (x, dx, dz) in ((-1, -0.012, -0.012), (1, 0.012, -0.012), (1, 0.015, 0.004), (1, 0.004, 0.024),
                                                                             (-1, -0.004, 0.024), (-1, -0.015, 0.004))], 'y', a, b)
                      for a, b in ((w0, w0 + 0.013), (w1 - 0.013, w1))])
    end = kit.add(ends, "LinkEnd", side, "steel", density=1.8, angle=30, weighted=False)
    # 接地面のゴムの台（V の字の溝）。
    def pad(y0, y1, lean):
        q = [(-p * 0.36, y0), (p * 0.22, y0), (p * 0.40, y1), (-p * 0.18, y1)] if lean else [(-p * 0.18, y0), (p * 0.40, y0), (p * 0.22, y1), (-p * 0.36, y1)]
        return mk.extrude(q, 'z', 0.016, 0.042)
    yc = (w0 + w1) / 2
    pads = kit.add(mk.merge(pad(w0 + 0.020, yc - 0.006, True), pad(yc + 0.006, w1 - 0.020, False)), "LinkPad", side, "rubber", density=1.4, angle=30, weighted=False)

    track = []
    masters = (link, end, pads)
    frames = [path.frame(p * (k + 0.5)) for k in range(LINKS)]
    for k in range(LINKS):
        track_at = p * (k + 0.5)
        for m in masters:
            part = kit.instance(m, _link_matrix(path.frame(track_at)))
            # 半分・1 枚分進んだときの形（シェーダーが間をつなぐ）。
            part.extra = ("track", _link_matrix(path.frame(track_at + p / 2)), _link_matrix(path.frame(track_at + p)), _link_matrix(path.frame(track_at)))
            track.append(part)
    # 元の 1 枚は 1 番目の板の絵の持ち主として残し、形は出さない。
    for m in masters:
        m.hidden = True
        m.template = m.co.copy()

    # 予備の履帯（前の下の斜めの装甲に、つないだまま 3 枚 × 2 列。車体と一緒に動く）。
    slope = Vector((0.18, 0, 0.245)).normalized()
    out = Vector((slope.z, 0, -slope.x))
    for y in (-0.118, 0.118):
        for i in range(3):
            c = Vector((0.612, y, 0.280)) + slope * (p * (i - 1)) + out * 0.014
            m = Matrix.Translation(c) @ Matrix((slope, Vector((0, -1, 0)), out)).transposed().to_4x4()
            for q in masters:
                spare = kit.instance(q, m @ Matrix.Translation((0, -yc, 0)), node="Body", name="Spare")
                spare.shrink = True
    return path


def _arm(x, y):
    a = (x + 0.10, WHEEL_Z + 0.075)
    b = (x, WHEEL_Z)
    out = []
    for (cx, cz) in (a, b):
        for (dx, dz) in ((0.028, 0), (-0.028, 0), (0, 0.028), (0, -0.028)):
            for yy in (y + 0.004, y + 0.034):
                out.append((cx + dx, yy, cz + dz))
    return out


def _link_matrix(f):
    x, z, a = f
    return Matrix.Translation((x, 0, z)) @ Matrix.Rotation(-a, 4, 'Y')


# -------------------------------------------------------------------- 車体

def hull(kit, small):
    n = "Body"
    # 下の箱（履帯の間）。
    kit.add(mk.extrude([(-0.70, 0.34), (-0.60, 0.155), (0.52, 0.155), (0.70, 0.40), (0.70, 0.60), (-0.70, 0.60)], 'y', -0.325, 0.325), "Tub", n, "paint_dark",
            bevel=0.012, density=0.7, cuts=[_well(0.30, 0.24, 1.2)])
    # 上の箱（履帯の上へ張り出す。上は少し狭い）。
    pts = []
    for s in (-1, 1):
        pts += [(0.795, s * 0.50, 0.535), (0.700, s * 0.585, 0.520), (0.770, s * 0.585, 0.560), (0.40, s * 0.560, 0.862), (0.36, s * 0.520, 0.875),
                (-0.690, s * 0.520, 0.875), (-0.770, s * 0.560, 0.800), (-0.770, s * 0.585, 0.560), (-0.720, s * 0.585, 0.520)]
    kit.add(mk.convex(pts), "Upper", n, "paint", bevel=0.014, density=1.0, cuts=[_well(0.30, 0.24, 1.2)])

    # 正面の斜めの装甲（増加装甲の板。左右の大きい 2 枚ずつと、真ん中の 1 枚）。
    a = Vector((0.785, 0, 0.548))
    b = Vector((0.395, 0, 0.868))
    along = (b - a).normalized()
    length = (b - a).length
    out = Vector((-along.z, 0, along.x)) * -1
    if out.x < 0:
        out = -out
    def on(u, y, h=0.0):
        return a + along * u + Vector((0, y, 0)) + out * h
    def tile(name, u0, u1, ya, yb, h, mat, chamfer=0.03, **kw):
        base = [(u0, ya), (u1, ya), (u1, yb), (u0, yb)]
        c = chamfer * 0.45
        top = [(u0 + c, ya + c), (u1 - c, ya + c), (u1 - c, yb - c), (u0 + c, yb - c)]
        return kit.add(mk.convex([on(u, y, -0.004) for u, y in base] + [on(u, y, h - 0.012) for u, y in base] + [on(u, y, h) for u, y in top]),
                       name, n, mat, bevel=0.005, **kw)
    for (u0, u1, h) in ((0.014, 0.232, 0.052), (0.246, length - 0.016, 0.046)):
        tile("GlacisTile", u0, u1, -0.545, -0.172, h, "paint", sym=True, unique=True)
        for uu in (u0 + 0.040, u1 - 0.040):
            for yy in (-0.505, -0.212):
                small.bolt(n, on(uu, yy, h - 0.001), out, 0.0115, 0.009, sym=True)
    tile("GlacisCenter", 0.014, length - 0.016, -0.156, 0.156, 0.036, "paint_dark")
    # 真ん中の板の上: ウインチのロープの口（ワイヤーの射出口）。ローラー 2 本と枠。
    c = on(0.150, 0, 0.036)
    rot = Matrix((along, Vector((0, 1, 0)), out)).transposed()
    kit.add(mk.box(c + out * 0.010, (0.150, 0.190, 0.028), rot), "WinchPlate", n, "steel", bevel=0.006,
            cuts=[mk.box(c + out * 0.020, (0.070, 0.110, 0.06), rot)])
    for s in (-1, 1):
        kit.add(mk.cyl(c + along * (s * 0.030) + out * 0.022 + Vector((0, -0.062, 0)), c + along * (s * 0.030) + out * 0.022 + Vector((0, 0.062, 0)), 0.013, 14),
                "WinchRoller", n, "gunmetal", density=1.3)
    kit.add(mk.box(c + out * 0.002, (0.080, 0.120, 0.004), rot), "WinchDark", n, "void", density=0.3)
    kit.add(mk.lathe([(0, 0.036), (0.016, 0.034), (0.020, 0.020), (0.012, 0.004), (0.012, 0)], c + out * 0.012, out, 14), "WinchHook", n, "brass", density=1.5)

    # 先端の横の梁と、牽引の輪。
    kit.add(mk.tube([(0.782, -0.49, 0.520), (0.782, 0.49, 0.520)], 0.026, 12), "NoseBar", n, "paint_dark", density=0.9)
    for y in (-0.33,):
        kit.add(mk.extrude([(0.690, 0.40), (0.752, 0.375), (0.815, 0.415), (0.815, 0.450), (0.770, 0.480), (0.690, 0.480)], 'y', y - 0.017, y + 0.017), "TowLug", n,
                "steel", bevel=0.005, sym=True)
        kit.add(mk.tube([(0.795, y - 0.034, 0.432), (0.822, y - 0.036, 0.405), (0.840, y - 0.022, 0.365), (0.843, y, 0.350), (0.840, y + 0.022, 0.365),
                         (0.822, y + 0.036, 0.405), (0.795, y + 0.034, 0.432)], 0.0105, 10, smooth_steps=3), "Shackle", n, "steel", sym=True)
        kit.add(mk.cyl((0.795, y - 0.046, 0.432), (0.795, y + 0.046, 0.432), 0.0115, 12), "ShacklePin", n, "gunmetal", sym=True)
    # 予備の履帯を押さえる棒。
    for (x, z) in ((0.722, 0.366), (0.560, 0.146)):
        kit.add(mk.box((x, 0, z), (0.030, 0.50, 0.034), rot_y(36)), "SpareBar", n, "paint", bevel=0.005)
        for y in (-0.232, 0, 0.232):
            small.bolt(n, (x + 0.0125, y, z - 0.009), (0.806, 0, -0.592), 0.0085, 0.007)

    # 前の泥よけ（履帯の前の曲面の板と、ゴムの垂れ）。
    outer, inner = [], []
    for k in range(9):
        ang = math.radians(100 - k * 11)
        outer.append((0.610 + 0.222 * math.cos(ang), 0.402 + 0.222 * math.sin(ang)))
        inner.append((0.610 + 0.206 * math.cos(ang), 0.402 + 0.206 * math.sin(ang)))
    kit.add(mk.extrude(outer + inner[::-1], 'y', -0.622, -0.335), "Mudguard", n, "paint", bevel=0.004, seg=1, sym=True)
    ea, ia = outer[-1], inner[-1]
    kit.add(mk.extrude([ea, ia, (ia[0] + 0.012, ia[1] - 0.115), (ea[0] + 0.008, ea[1] - 0.115)], 'y', -0.612, -0.350), "MudFlap", n, "rubber", bevel=0.003, seg=1,
            sym=True, density=0.7)
    for y in (-0.60, -0.48, -0.36):
        small.rivet(n, (0.610 + 0.222 * math.cos(math.radians(16)), y, 0.402 + 0.222 * math.sin(math.radians(16))), (math.cos(math.radians(16)), 0, math.sin(math.radians(16))), sym=True)
    # 後ろの泥よけ。
    kit.add(mk.extrude([(-0.70, 0.602), (-0.79, 0.590), (-0.842, 0.545), (-0.858, 0.440), (-0.846, 0.440), (-0.828, 0.535), (-0.782, 0.574), (-0.70, 0.586)], 'y',
                       -0.622, -0.335), "RearGuard", n, "rubber", bevel=0.003, seg=1, sym=True, density=0.7)

    # 前照灯（ガードつき）と、橙の方向指示灯。
    for y in (-0.435,):
        base = Vector((0.668, y, 0.788))
        fwd = Vector((1, 0, -0.05)).normalized()
        kit.add(mk.lathe([(0, -0.075), (0.026, -0.070), (0.044, -0.046), (0.052, -0.012), (0.056, 0.010), (0.056, 0.022), (0.049, 0.022), (0.047, 0.010), (0, 0.004)],
                         base, fwd, 28), "Headlight", n, "paint_dark", bevel=0.002, seg=1, sym=True, density=1.3)
        kit.add(mk.lathe([(0.047, 0.010), (0.040, 0.018), (0.022, 0.024), (0, 0.026)], base, fwd, 24), "HeadlightGlass", n, "lamp", sym=True, density=1.3)
        kit.add(mk.box((0.640, y, 0.725), (0.050, 0.040, 0.075), rot_y(-12)), "HeadlightFoot", n, "paint_dark", bevel=0.005, sym=True, density=0.7)
        for dy in (-0.030, 0.030):
            kit.add(mk.tube([(0.705, y + dy, 0.655), (0.752, y + dy, 0.715), (0.752, y + dy, 0.822), (0.715, y + dy, 0.868), (0.590, y + dy, 0.872), (0.545, y + dy, 0.800)], 0.0065, 8,
                            smooth_steps=4), "LightGuard", n, "paint_dark", sym=True, density=0.8)
        kit.add(mk.tube([(0.752, y - 0.056, 0.770), (0.752, y + 0.056, 0.770)], 0.006, 8), "LightGuardBar", n, "paint_dark", sym=True, density=0.8)
        kit.add(mk.box((0.664, y - 0.104, 0.735), (0.056, 0.050, 0.048)), "Winker", n, "paint_dark", bevel=0.006, sym=True)
        kit.add(mk.box((0.694, y - 0.104, 0.735), (0.014, 0.040, 0.038)), "WinkerGlass", n, "amber", bevel=0.005, sym=True)

    skirts(kit, small)

    # 車体の上: 後ろの機関室の格子（右と左）と、中央の丸い換気の口。
    for s in (-1,):
        kit.add(mk.box((-0.575, s * 0.330, 0.880), (0.215, 0.290, 0.022)), "GrilleFrame", n, "paint_dark", bevel=0.004, sym=True,
                cuts=[mk.box((-0.575, s * 0.330, 0.890), (0.180, 0.255, 0.05))])
        kit.add(mk.box((-0.575, s * 0.330, 0.876), (0.182, 0.257, 0.004)), "GrilleDark", n, "void", sym=True, density=0.3)
        for i in range(6):
            kit.add(mk.box((-0.650 + i * 0.030, s * 0.330, 0.886), (0.020, 0.255, 0.004), rot_y(38)), "Louver", n, "paint_dark", sym=True, density=0.8, weighted=False)
    # 横の点検のふた（左右の袖部の上）。取っ手つき。
    for (x0, x1) in ((-0.40, -0.12), (-0.09, 0.19)):
        kit.add(mk.box(((x0 + x1) / 2, -0.462, 0.880), (x1 - x0, 0.110, 0.016)), "DeckLid", n, "paint", bevel=0.004, sym=True)
        kit.add(mk.tube([(x0 + 0.09, -0.462, 0.884), (x0 + 0.09, -0.462, 0.905), (x1 - 0.09, -0.462, 0.905), (x1 - 0.09, -0.462, 0.884)], 0.005, 8), "DeckHandle", n,
                "steel", sym=True)

    # 後ろの面: 消音器 2 本（上向きの口）、牽引の輪、尾灯、背もたれの板。
    for y in (-0.30,):
        kit.add(mk.lathe([(0.050, 0), (0.058, 0.010), (0.058, 0.250), (0.050, 0.262), (0.034, 0.268), (0.030, 0.330), (0.034, 0.338), (0.026, 0.338), (0.024, 0.300),
                          (0, 0.300)], (-0.835, y, 0.560), (0, 0, 1), 24), "Exhaust", n, "exhaust", bevel=0.002, seg=1, sym=True)
        for z in (0.610, 0.770):
            kit.add(mk.lathe([(0.0585, 0), (0.0635, 0.003), (0.0635, 0.021), (0.0585, 0.024)], (-0.835, y, z), (0, 0, 1), 24), "ExhaustBand", n, "steel", sym=True,
                    density=0.8)
            kit.add(mk.box((-0.785, y, z + 0.012), (0.06, 0.04, 0.020)), "ExhaustFoot", n, "steel", bevel=0.003, sym=True, density=0.6)
        # 熱よけの網の板（外側）。
        shield = []
        for k in range(9):
            ang = math.radians(100 + k * 20)
            shield.append((-0.835 + 0.078 * math.cos(ang), y + 0.078 * math.sin(ang)))
        for k in range(8, -1, -1):
            ang = math.radians(100 + k * 20)
            shield.append((-0.835 + 0.073 * math.cos(ang), y + 0.073 * math.sin(ang)))
        kit.add(mk.extrude(shield, 'z', 0.625, 0.765), "ExhaustShield", n, "paint_dark", sym=True, weighted=False,
                cuts=[mk.box((-0.90, y, 0.655 + i * 0.027), (0.14, 0.30, 0.011)) for i in range(4)])
    kit.add(mk.box((-0.782, 0, 0.690), (0.040, 0.36, 0.200)), "RearPlate", n, "paint", bevel=0.010)
    for y in (-0.10, 0.10):
        for z in (0.63, 0.75):
            small.bolt(n, (-0.802, y, z), (-1, 0, 0), 0.0115, 0.009)
    kit.add(mk.box((-0.785, -0.500, 0.735), (0.036, 0.085, 0.046)), "TailLamp", n, "paint_dark", bevel=0.005, sym=True)
    kit.add(mk.box((-0.806, -0.482, 0.735), (0.012, 0.036, 0.032)), "TailGlass", n, "redlamp", bevel=0.004, sym=True)
    kit.add(mk.box((-0.806, -0.522, 0.735), (0.012, 0.028, 0.032)), "TailWinker", n, "amber", bevel=0.004, sym=True)
    kit.add(mk.box((-0.778, 0.0, 0.47), (0.08, 0.10, 0.06)), "Hitch", n, "steel", bevel=0.008)
    kit.add(mk.lathe([(0.016, 0), (0.024, 0.006), (0.024, 0.018), (0.012, 0.030), (0, 0.034)], (-0.835, 0, 0.47), (-1, 0, 0), 16), "HitchBall", n, "gunmetal")

    # 右: 牽引のワイヤーロープ。左: ショベルとバール。
    rope = [(0.30, -0.548, 0.866), (0.10, -0.552, 0.872), (-0.20, -0.550, 0.872), (-0.52, -0.552, 0.872), (-0.68, -0.545, 0.860)]
    kit.add(mk.tube(rope, 0.0125, 10, smooth_steps=5), "TowRope", n, "rope", density=1.2)
    for (x, d) in ((0.335, 1), (-0.712, -1)):
        kit.add(mk.tube([(x - d * 0.035, -0.548, 0.862), (x + d * 0.005, -0.568, 0.862), (x + d * 0.030, -0.548, 0.862), (x + d * 0.005, -0.528, 0.862)], 0.009, 8,
                        cyclic=True, smooth_steps=4), "RopeEye", n, "steel")
    for x in (0.10, -0.20, -0.52):
        kit.add(mk.box((x, -0.552, 0.872), (0.020, 0.040, 0.034)), "RopeClamp", n, "paint_dark", bevel=0.004)
    kit.add(mk.tube([(0.26, 0.552, 0.880), (-0.34, 0.552, 0.880)], 0.0125, 10), "ShovelHandle", n, "wood", density=1.2)
    kit.add(mk.convex([(-0.33, 0.540, 0.884), (-0.33, 0.564, 0.884), (-0.38, 0.505, 0.878), (-0.38, 0.590, 0.878), (-0.52, 0.505, 0.874), (-0.52, 0.590, 0.874), (-0.585, 0.548, 0.876),
                       (-0.36, 0.548, 0.892), (-0.50, 0.548, 0.888)]), "ShovelBlade", n, "steel", bevel=0.003, seg=1)
    kit.add(mk.tube([(0.285, 0.522, 0.880), (0.295, 0.552, 0.880), (0.285, 0.582, 0.880)], 0.010, 8), "ShovelGrip", n, "wood")
    kit.add(mk.tube([(0.20, 0.515, 0.880), (-0.28, 0.515, 0.880), (-0.31, 0.515, 0.900)], 0.0075, 8, smooth_steps=2), "Crowbar", n, "redpaint")
    for x in (0.12, -0.22):
        kit.add(mk.box((x, 0.534, 0.884), (0.018, 0.070, 0.028)), "ToolClamp", n, "paint_dark", bevel=0.004)


def skirts(kit, small):
    """横の装甲の板（前 2 枚は厚い複合装甲、後ろ 2 枚は薄い板）。下の縁は斜めに切り、転輪を見せる。"""
    n = "Body"
    panels = [
        ("SkirtA", [(0.300, 0.812), (0.440, 0.812), (0.700, 0.612), (0.716, 0.560), (0.660, 0.500), (0.480, 0.452), (0.300, 0.452)], 0.056, "paint"),
        ("SkirtB", [(-0.060, 0.812), (0.288, 0.812), (0.288, 0.452), (0.232, 0.424), (-0.004, 0.424), (-0.060, 0.452)], 0.056, "paint"),
        ("SkirtC", [(-0.400, 0.806), (-0.074, 0.806), (-0.074, 0.486), (-0.118, 0.466), (-0.356, 0.466), (-0.400, 0.486)], 0.028, "paint"),
        ("SkirtD", [(-0.745, 0.806), (-0.412, 0.806), (-0.412, 0.486), (-0.456, 0.466), (-0.640, 0.486), (-0.745, 0.560)], 0.028, "paint"),
    ]
    for name, poly, t, mat in panels:
        y0 = -0.594
        cx = sum(p[0] for p in poly) / len(poly)
        cz = sum(p[1] for p in poly) / len(poly)
        inset = 0.016 if t > 0.04 else 0.006
        shrunk = [(p[0] + (cx - p[0]) * inset / max(0.05, abs(cx - p[0]) + 1e-6) if abs(cx - p[0]) > 0.05 else p[0],
                   p[1] + (cz - p[1]) * inset / max(0.05, abs(cz - p[1]) + 1e-6) if abs(cz - p[1]) > 0.05 else p[1]) for p in poly]
        pts = [(p[0], y0, p[1]) for p in poly] + [(p[0], y0 - t + inset * 0.8, p[1]) for p in poly] + [(p[0], y0 - t, p[1]) for p in shrunk]
        kit.add(mk.convex(pts), name, n, mat, bevel=0.005, sym=True, unique=True)
        xs = [p[0] for p in poly]
        for x in (min(xs) + 0.045, (max(xs) if name != "SkirtA" else 0.46) - 0.045):
            for z in ((0.778, 0.500) if name != "SkirtD" else (0.778, 0.600)):
                small.bolt(n, (x, y0 - t, z), (0, -1, 0), 0.012, 0.009, sym=True)
    # 厚い板の上の追加の板（一段高い面。2 段の厚みで、のっぺりした面をなくす）。後ろの薄い板は横の筋 2 本。
    for poly in ([(0.340, 0.740), (0.442, 0.740), (0.590, 0.624), (0.590, 0.560), (0.470, 0.512), (0.340, 0.512)],
                 [(-0.014, 0.740), (0.242, 0.740), (0.242, 0.512), (0.200, 0.490), (0.030, 0.490), (-0.014, 0.512)]):
        kit.add(mk.convex([(p[0], -0.648, p[1]) for p in poly] + [(p[0], -0.664, p[1]) for p in poly]), "SkirtPlate", n, "paint_dark", bevel=0.005, sym=True, unique=True)
    for (x0, x1, zs) in ((-0.362, -0.112, (0.722, 0.640, 0.558)), (-0.700, -0.452, (0.722, 0.640))):
        for z in zs:
            kit.add(mk.box(((x0 + x1) / 2, -0.624, z), (x1 - x0, 0.012, 0.020)), "SkirtRib", n, "paint", bevel=0.005, seg=1, sym=True, density=0.9)
    # 厚い板どうしの継ぎ目の当て金と、つり下げの金具。
    for x in (0.294, -0.067, -0.406):
        kit.add(mk.box((x, -0.600, 0.818), (0.070, 0.050, 0.030)), "SkirtHinge", n, "paint_dark", bevel=0.005, sym=True, density=0.8)
        kit.add(mk.cyl((x - 0.042, -0.620, 0.822), (x + 0.042, -0.620, 0.822), 0.010, 10), "SkirtPin", n, "steel", sym=True, density=0.8)
    # 足をかけるステップ（乗り込むための 2 段）。
    for (x, z) in ((0.114, 0.545), (0.114, 0.660)):
        kit.add(mk.tube([(x - 0.060, -0.660, z + 0.024), (x - 0.060, -0.696, z), (x + 0.060, -0.696, z), (x + 0.060, -0.660, z + 0.024)], 0.0085, 8), "Step", n, "paint_dark",
                sym=True)


def _well(r, z0, z1):
    return mk.cyl((HATCH_CENTER[0], 0, z0), (HATCH_CENTER[0], 0, z1), r, 40)


# -------------------------------------------------------------------- 砲塔

def turret(kit, small):
    n = "Turret"
    hx = HATCH_CENTER[0]
    kit.add(mk.lathe([(0.300, 0), (0.392, 0), (0.392, 0.020), (0.372, 0.030), (0.372, 0.062), (0.300, 0.062)], (TURRET[0], 0, 0.868), (0, 0, 1), 56, closed=True), "Ring", n,
            "steel", bevel=0.003, seg=1, density=0.7)
    # 本体。砲の溝（前と上へ抜ける）と、人の入る縦の穴。
    low = [(0.17, 0.300), (-0.06, 0.420), (-0.42, 0.400), (-0.54, 0.300)]
    mid = [(0.20, 0.350), (-0.06, 0.492), (-0.46, 0.470), (-0.60, 0.350)]
    top = [(0.12, 0.330), (-0.09, 0.420), (-0.44, 0.400), (-0.55, 0.300)]
    pts = []
    for s in (-1, 1):
        pts += [(x, s * y, 0.925) for x, y in low] + [(x, s * y, 1.215) for x, y in mid] + [(x, s * y, 1.520) for x, y in top]
    slot = mk.box((0.42, 0, 1.36), (0.70, 0.316, 0.84))
    kit.add(mk.convex(pts), "Shell", n, "paint", bevel=0.014, cuts=[slot, _well(0.262, 0.5, 2.0)])
    # 溝の下の敷居（砲の胴の丸みに沿う受け。下から中が見えないようにふさぐ）。
    sill = [(0.110, 0.940), (0.345, 0.940), (0.436, 1.095), (0.399, 1.150)]
    sill += [(TRUNNION[0] + 0.194 * math.cos(math.radians(a)), GUN_Z + 0.194 * math.sin(math.radians(a))) for a in range(-55, -146, -10)]
    kit.add(mk.extrude(sill, 'y', -0.157, 0.157), "SlotSill", n, "paint_dark", bevel=0.004, seg=1, angle=40)
    # 溝の壁の内側と、砲の軸受け。
    kit.add(mk.cyl((TRUNNION[0], -0.205, GUN_Z), (TRUNNION[0], -0.158, GUN_Z), 0.105, 32), "Bearing", n, "steel", bevel=0.004, seg=1, sym=True, density=0.7)

    # 楔形の正面の装甲（左右）。上下の面が 1.215 の高さの鋭い縁で合う。
    for s in (-1,):
        pts = [(0.590, s * 0.172, 1.225), (0.215, s * 0.560, 1.225), (-0.105, s * 0.572, 1.225),
               (0.330, s * 0.172, 1.512), (0.285, s * 0.250, 1.522), (0.045, s * 0.462, 1.522), (-0.105, s * 0.470, 1.522),
               (0.360, s * 0.172, 0.945), (0.300, s * 0.260, 0.935), (0.070, s * 0.452, 0.935), (-0.105, s * 0.462, 0.935),
               (0.200, s * 0.172, 1.512), (0.200, s * 0.172, 0.945)]
        bm = mk.convex(pts)
        # 照準器の箱を収める切り欠き（右の頬の上）。
        kit.add(bm, "Cheek", n, "paint", bevel=0.010, sym=True, unique=True)
        # 頬の板の継ぎ目に沿うボルト。
        for (x, y, z, nx, ny, nz) in ((0.02, -0.500, 1.440, 0.0, -0.93, 0.36), (-0.06, -0.500, 1.440, 0.0, -0.93, 0.36), (0.02, -0.505, 1.020, 0, -0.93, -0.36),
                                      (-0.06, -0.505, 1.020, 0, -0.93, -0.36)):
            p, normal = _on_plane(pts, Vector((x, y, z)), Vector((nx, ny, nz)))
            small.bolt(n, p, normal, 0.012, 0.009, sym=True)
        # つり上げの輪（頬の上）。
        kit.add(mk.tube([(0.235, s * 0.225, 1.516), (0.235, s * 0.225, 1.546), (0.200, s * 0.225, 1.560), (0.165, s * 0.225, 1.546), (0.165, s * 0.225, 1.516)], 0.0095, 8,
                        smooth_steps=3), "LiftEye", n, "steel", sym=True)

    # 横の装甲の板（番号と印を描く面。左右で別の絵）。
    side_low = [(-0.125, -0.452, 0.985), (-0.500, -0.430, 0.985), (-0.125, -0.516, 1.215), (-0.535, -0.494, 1.215), (-0.125, -0.442, 1.485), (-0.470, -0.420, 1.485)]
    outp = [Vector((x, y - (0.052 if z > 1.1 and z < 1.3 else 0.040), z)) for (x, y, z) in side_low]
    kit.add(mk.convex([Vector(p) for p in side_low] + outp), "SidePlate", n, "paint", bevel=0.007, sym=True, unique=True, density=1.25)
    # 発煙弾の筒（2 段 × 3 本。斜め前の外へ）。
    for i in range(3):
        for j in range(2):
            base = Vector((-0.270 - i * 0.082, -0.548 - (0.0 if j == 0 else 0.012), 1.342 + j * 0.082))
            d = Vector((0.62, -0.62, 0.36)).normalized()
            key = "smoke"
            m = Matrix.Translation(base) @ mk.frame(d).to_4x4()
            if key not in small.made:
                bm = mk.lathe([(0.0, -0.02), (0.026, -0.02), (0.030, 0.0), (0.030, 0.100), (0.0335, 0.102), (0.0335, 0.118), (0.0265, 0.118), (0.0265, 0.060), (0, 0.060)],
                              (0, 0, 0), (0, 0, 1), 16)
                part = small._new(bm, "Smoke", "gunmetal", density=1.2)
                small.made[key] = part
            small._put(key, None, n, m, True)
    kit.add(mk.box((-0.345, -0.520, 1.375), (0.235, 0.040, 0.150), Matrix.Rotation(math.radians(-14), 3, 'X')), "SmokeBracket", n, "paint_dark", bevel=0.006, sym=True)

    # 屋根の板の継ぎ目と、砲手の照準器（右の頬の上の箱。前に硝子）。
    kit.add(mk.box((0.062, -0.350, 1.566), (0.150, 0.110, 0.104)), "GunnerSight", n, "paint", bevel=0.009,
            cuts=[mk.box((0.137, -0.350, 1.570), (0.050, 0.080, 0.062))])
    kit.add(mk.box((0.117, -0.350, 1.570), (0.012, 0.078, 0.060)), "GunnerGlass", n, "optic", bevel=0.003, seg=1, density=1.4)
    kit.add(mk.box((0.072, -0.350, 1.621), (0.156, 0.124, 0.010)), "GunnerHood", n, "paint_dark", bevel=0.003, seg=1)
    # 全周を見る照準器（左の前。回る頭）。
    kit.add(mk.lathe([(0.066, 0), (0.066, 0.020), (0.050, 0.030), (0.050, 0.070), (0.058, 0.076), (0.058, 0.088), (0, 0.088)], (0.060, 0.255, 1.518), (0, 0, 1), 28), "PanoramaBase",
            n, "paint_dark", bevel=0.003, seg=1)
    kit.add(mk.convex([(0.125, 0.200, 1.610), (0.125, 0.310, 1.610), (0.000, 0.205, 1.610), (0.000, 0.305, 1.610), (0.125, 0.200, 1.735), (0.125, 0.310, 1.735), (0.100, 0.205, 1.755),
                       (0.100, 0.305, 1.755), (0.000, 0.205, 1.740), (0.000, 0.305, 1.740)]), "PanoramaHead", n, "paint", bevel=0.009,
            cuts=[mk.box((0.125, 0.255, 1.680), (0.030, 0.080, 0.080))])
    kit.add(mk.box((0.113, 0.255, 1.680), (0.008, 0.078, 0.078)), "PanoramaGlass", n, "optic", bevel=0.003, seg=1, density=1.4)

    cupola(kit, small)
    bustle(kit, small)


def _on_plane(pts, p, normal):
    """点 p から normal の向きに外へ進んで、点の凸の立体の表面に出た所と、その面の法線。"""
    bm = mk.convex([Vector(q) for q in pts])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    best, best_n = None, None
    normal = normal.normalized()
    for f in bm.faces:
        d = f.normal.dot(normal)
        if d <= 1e-4:
            continue
        t = (f.verts[0].co - p).dot(f.normal) / d
        if best is None or t < best:
            best, best_n = t, f.normal.copy()
    bm.free()
    return p + normal * best, best_n


def cupola(kit, small):
    n = "Turret"
    hx = HATCH_CENTER[0]
    # 円筒の司令塔（内径 0.47m）。
    kit.add(mk.lathe([(0.262, -0.020), (0.322, -0.020), (0.322, 0.012), (0.306, 0.022), (0.300, 0.118), (0.290, 0.140), (0.250, 0.140), (0.236, 0.128), (0.236, -0.020)],
                     (hx, 0, 1.520), (0, 0, 1), 64, closed=True), "Cupola", n, "paint", bevel=0.003, seg=1)
    # のぞき窓 8 つ（硝子は、プレイヤーの色に光る）。
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        r = Matrix.Rotation(a, 4, 'Z')
        m = Matrix.Translation((hx, 0, 1.590)) @ r
        if "scope" not in small.made:
            bm = mk.convex([(0.285, -0.054, -0.044), (0.285, 0.054, -0.044), (0.340, -0.048, -0.040), (0.340, 0.048, -0.040), (0.285, -0.054, 0.048), (0.285, 0.054, 0.048),
                            (0.322, -0.048, 0.050), (0.322, 0.048, 0.050), (0.340, -0.048, 0.030), (0.340, 0.048, 0.030)])
            small.made["scope"] = small._new(bm, "Scope", "paint_dark", bevel=0.005, seg=1, cuts=[mk.box((0.340, 0, -0.004), (0.022, 0.076, 0.048))])
            small.made["scopeglass"] = small._new(mk.box((0.3325, 0, -0.004), (0.006, 0.075, 0.047)), "ScopeGlass", "ident", density=1.4, weighted=False)
        small._put("scope", None, n, m, False)
        small._put("scopeglass", None, n, m, False)
    for i in range(16):
        a = 2 * math.pi * i / 16
        if i % 2 == 0:
            small.bolt(n, (hx + 0.312 * math.cos(a), 0.312 * math.sin(a), 1.533), (0, 0, 1), 0.0085, 0.007)
    # ハッチのちょうつがい（後ろ）。
    hz = HATCH_HINGE[2]
    for y in (-0.085,):
        kit.add(mk.extrude([(-0.405, 1.628), (-0.405, hz + 0.004), (HATCH_HINGE[0] - 0.006, hz + 0.022), (HATCH_HINGE[0] - 0.026, hz), (HATCH_HINGE[0] - 0.026, 1.560),
                            (-0.440, 1.530)], 'y', y - 0.020, y + 0.020), "HingeFoot", n, "paint_dark", bevel=0.004, sym=True)
    kit.add(mk.cyl((HATCH_HINGE[0], -0.130, hz), (HATCH_HINGE[0], 0.130, hz), 0.0135, 14), "HingePin", n, "steel")

    # ハッチ（後ろの軸で開く。内側は革の詰め物と取っ手）。
    h = "Hatch"
    kit.add(mk.lathe([(0.0, 0.052), (0.120, 0.048), (0.200, 0.036), (0.246, 0.018), (0.262, 0.0), (0.262, -0.016), (0.228, -0.018), (0.226, -0.034), (0.0, -0.034)],
                     (hx, 0, 1.678), (0, 0, 1), 56), "Lid", h, "paint", bevel=0.003, seg=1, density=1.2)
    kit.add(mk.lathe([(0.0, -0.066), (0.150, -0.064), (0.186, -0.056), (0.196, -0.034), (0, -0.034)], (hx, 0, 1.678), (0, 0, 1), 40), "LidPad", h, "leather", density=0.9)
    kit.add(mk.tube([(hx + 0.070, -0.052, 1.612), (hx + 0.070, -0.052, 1.578), (hx + 0.070, 0.052, 1.578), (hx + 0.070, 0.052, 1.612)], 0.0085, 8, smooth_steps=3), "LidHandle", h, "steel")
    kit.add(mk.box((hx + 0.195, 0, 1.622), (0.050, 0.030, 0.028)), "LidLatch", h, "gunmetal", bevel=0.004)
    # 外の取っ手と、腕（軸へつながる 2 本）。
    kit.add(mk.tube([(hx + 0.120, -0.060, 1.722), (hx + 0.120, -0.060, 1.748), (hx + 0.120, 0.060, 1.748), (hx + 0.120, 0.060, 1.722)], 0.008, 8, smooth_steps=3), "LidGrip", h, "steel")
    for y in (-0.052,):
        kit.add(mk.extrude([(HATCH_HINGE[0] - 0.022, hz - 0.018), (HATCH_HINGE[0] - 0.022, hz + 0.020), (hx - 0.215, 1.716), (hx - 0.110, 1.736), (hx - 0.100, 1.724), (hx - 0.225, 1.690),
                            (HATCH_HINGE[0] + 0.018, hz - 0.018)], 'y', y - 0.014, y + 0.014), "LidArm", h, "paint_dark", bevel=0.004, sym=True)
    # ばねの筒（重いふたを軽く開ける）。
    kit.add(mk.cyl((HATCH_HINGE[0], -0.036, hz), (HATCH_HINGE[0], 0.036, hz), 0.026, 20), "Spring", h, "gunmetal", bevel=0.003, seg=1)
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        small.bolt(h, (hx + 0.222 * math.cos(a), 0.222 * math.sin(a), 1.7055), Vector((math.cos(a) * 0.35, math.sin(a) * 0.35, 1)), 0.0085, 0.007)


def bustle(kit, small):
    """砲塔の後ろの荷台（管の枠）と、丸めた幌・燃料の缶・木箱・横に掛けた地雷 2 枚・アンテナ。"""
    n = "Turret"
    z0, z1 = 1.055, 1.375
    xb, xf = -0.845, -0.560
    for z in (z0, z1):
        kit.add(mk.tube([(xf, -0.330, z), (xb + 0.03, -0.350, z), (xb, -0.320, z), (xb, 0.320, z), (xb + 0.03, 0.350, z), (xf, 0.330, z)], 0.0115, 10, smooth_steps=3), "RackRail", n,
                "paint_dark", density=0.9)
    for (x, y) in ((xb, -0.300), (xb, -0.100), (xb, 0.100), (xb, 0.300), (-0.700, -0.342), (-0.700, 0.342)):
        kit.add(mk.tube([(x, y, z0), (x, y, z1)], 0.0085, 8), "RackPost", n, "paint_dark", density=0.7)
    kit.add(mk.box(((xb + xf) / 2, 0, z0 - 0.004), (xf - xb - 0.02, 0.66, 0.010)), "RackFloor", n, "paint_dark", bevel=0.003, seg=1, density=0.7)
    # 丸めた幌（革の帯 2 本）。
    seg = 26
    bm = mk.lathe([(0.0, -0.300), (0.050, -0.300), (0.076, -0.290), (0.084, -0.250)] + [(0.084 + 0.004 * math.sin(k * 1.9), -0.250 + 0.5 * k / 12) for k in range(1, 12)] +
                  [(0.084, 0.250), (0.076, 0.290), (0.050, 0.300), (0.0, 0.300)], (-0.735, 0, 1.448), (0, 1, 0), seg)
    kit.add(bm, "Tarp", n, "canvas", density=0.9, weighted=False, angle=60)
    for y in (-0.170, 0.170):
        kit.add(mk.lathe([(0.0885, -0.016), (0.0935, -0.014), (0.0935, 0.014), (0.0885, 0.016)], (-0.735, y, 1.448), (0, 1, 0), 26), "TarpStrap", n, "leather", density=0.9,
                weighted=False)
        kit.add(mk.box((-0.735 - 0.060, y, 1.448 + 0.074), (0.030, 0.040, 0.010), rot_y(40)), "TarpBuckle", n, "brass", bevel=0.003, seg=1)
    # 燃料の缶（X の字のくぼみ）と木箱。
    can = mk.extrude(mk.rounded(0.170, 0.250, 0.026, 3, -0.705, 1.190), 'y', -0.300, -0.215)
    kit.add(can, "JerryCan", n, "paint_dark", bevel=0.010, seg=2)
    for d in (1, -1):
        kit.add(mk.box((-0.705, -0.302, 1.180), (0.200, 0.008, 0.018), rot_y(52 * d)), "JerryRib", n, "paint_dark", bevel=0.003, seg=1)
    kit.add(mk.tube([(-0.755, -0.258, 1.312), (-0.745, -0.258, 1.342), (-0.675, -0.258, 1.342), (-0.665, -0.258, 1.312)], 0.008, 8), "JerryHandle", n, "paint_dark")
    kit.add(mk.box((-0.700, 0.165, 1.165), (0.220, 0.260, 0.210)), "Crate", n, "wood", bevel=0.006)
    for x in (-0.785, -0.615):
        kit.add(mk.box((x, 0.165, 1.165), (0.020, 0.276, 0.222)), "CrateBand", n, "steel", bevel=0.003, seg=1)
    # 横に掛けた地雷（E で撃つ物と同じ形）。
    for (x, z) in ((-0.665, 1.215),):
        kit.add(mk.lathe([(0.0, 0.040), (0.040, 0.040), (0.050, 0.034), (0.098, 0.028), (0.112, 0.014), (0.112, -0.010), (0.100, -0.020), (0, -0.020)], (x, -0.375, z), (0, -1, 0), 32), "Mine",
                n, "gunmetal", bevel=0.002, seg=1, sym=True)
        kit.add(mk.lathe([(0.026, 0.040), (0.022, 0.050), (0.0, 0.054)], (x, -0.375, z), (0, -1, 0), 16), "MineLamp", n, "redlamp", sym=True)
        for i in range(6):
            a = 2 * math.pi * i / 6
            kit.add(mk.box((x + 0.082 * math.cos(a), -0.406, z + 0.082 * math.sin(a)), (0.026, 0.008, 0.012), rot_y(math.degrees(a))), "MineRib", n, "paint_dark", bevel=0.002, seg=1,
                    sym=True, density=0.8)
    # アンテナ（根元のばねは砲塔、しなる棒は別の単位）。
    for y in (0.300,):
        kit.add(mk.lathe([(0.026, 0), (0.030, 0.008), (0.030, 0.022), (0.018, 0.030), (0.016, 0.050), (0.021, 0.056), (0.016, 0.062), (0.021, 0.068), (0.016, 0.074), (0.021, 0.080), (0.014, 0.090),
                          (0, 0.092)], (-0.480, y, 1.515), (0, 0, 1), 16), "AntennaBase", n, "rubber")
        m = "Antenna"
        kit.add(mk.tube([(-0.480, y, 1.600), (-0.495, y, 1.900), (-0.520, y, 2.150), (-0.560, y, 2.330)], 0.0048, 6, smooth_steps=4), "AntennaWhip", m, "gunmetal", density=0.6)
        kit.add(mk.lathe([(0, 0), (0.010, 0.006), (0.010, 0.022), (0, 0.030)], (-0.560, y, 2.325), (-0.2, 0, 1), 10), "AntennaTip", m, "ident", density=0.6)
        flag = [(-0.532, 2.215), (-0.780, 2.200), (-0.735, 2.135), (-0.780, 2.075), (-0.515, 2.090)]
        kit.add(mk.extrude(flag, 'y', y - 0.0025, y + 0.0025), "Pennant", m, "ident_cloth", density=1.0, weighted=False)


# -------------------------------------------------------------------- 砲

def gun(kit, small):
    g = "Gun"
    tx, _, tz = TRUNNION
    # 回る軸の胴と、砲身の根元を包む厚い防盾。
    kit.add(mk.lathe([(0.0, -0.150), (0.170, -0.150), (0.186, -0.138), (0.186, 0.138), (0.170, 0.150), (0.0, 0.150)], (tx, 0, tz), (0, 1, 0), 44), "Rotor", g, "paint_dark",
            bevel=0.003, seg=1)
    pts = []
    for s in (-1, 1):
        pts += [(tx + 0.08, s * 0.142, tz + 0.150), (tx + 0.08, s * 0.142, tz - 0.150), (tx + 0.215, s * 0.142, tz + 0.105), (tx + 0.215, s * 0.142, tz - 0.105),
                (tx + 0.285, s * 0.100, tz + 0.075), (tx + 0.285, s * 0.100, tz - 0.075)]
    kit.add(mk.convex(pts), "Mantlet", g, "paint", bevel=0.012)
    for y in (-0.112, 0.112):
        for z in (0.078, -0.078):
            p, normal = _on_plane(pts, Vector((tx + 0.15, y, tz + z)), Vector((1, 0, 0)))
            small.bolt(g, p, normal, 0.011, 0.009)
    # 同軸の機銃の口。
    kit.add(mk.cyl((tx + 0.20, 0.108, tz + 0.052), (tx + 0.335, 0.108, tz + 0.052), 0.013, 14), "Coax", g, "gunmetal", bevel=0.002, seg=1)
    # 砲尾（中から見える）。
    kit.add(mk.box((tx - 0.225, 0, tz), (0.160, 0.170, 0.170)), "Breech", g, "gunmetal", bevel=0.012, density=0.6)
    kit.add(mk.cyl((tx - 0.150, 0, tz), (tx, 0, tz), 0.070, 20), "BreechTube", g, "steel", density=0.4)

    b = "Barrel"
    x = tx
    prof = [(0.0, 0.05), (0.112, 0.05), (0.112, 0.300), (0.126, 0.306), (0.126, 0.352), (0.112, 0.358),
            (0.104, 0.366), (0.100, 0.470), (0.108, 0.474), (0.108, 0.494), (0.100, 0.498),
            (0.099, 0.545), (0.126, 0.572), (0.132, 0.590), (0.132, 0.742), (0.126, 0.760), (0.097, 0.786),
            (0.093, 0.860), (0.101, 0.864), (0.101, 0.884), (0.092, 0.888), (0.089, 0.990)]
    kit.add(mk.lathe(prof + [(0.0, 0.990)], (x, 0, tz), (1, 0, 0), 44), "BarrelTube", b, "paint", bevel=0.0025, seg=1, density=1.1)
    # 砲口制退器（横に抜ける口 2 段）。
    brake = [(0.089, 0.960), (0.104, 0.972), (0.128, 0.990), (0.134, 1.000), (0.134, 1.250), (0.128, 1.268), (0.112, 1.290), (0.066, 1.290), (0.062, 1.284), (0.062, 0.960)]
    cuts = []
    for bx in (1.050, 1.165):
        cuts.append(mk.extrude([(x + bx - 0.034, tz - 0.075), (x + bx + 0.020, tz - 0.075), (x + bx + 0.040, tz), (x + bx + 0.020, tz + 0.075), (x + bx - 0.034, tz + 0.075), (x + bx - 0.014, tz)],
                               'y', -0.30, 0.30))
    kit.add(mk.lathe(brake, (x, 0, tz), (1, 0, 0), 44, closed=True), "MuzzleBrake", b, "gunmetal", bevel=0.004, seg=1, cuts=cuts, density=1.2, angle=40)
    # 砲身の中（暗い）と、溝。
    kit.add(mk.lathe([(0.0, 0.70), (0.0605, 0.70), (0.0605, 1.283), (0.0575, 1.283), (0.0575, 0.712), (0, 0.712)], (x, 0, tz), (1, 0, 0), 28), "Bore", b, "void", density=0.4, weighted=False)
    # 砲身の印の帯（撃破の印のように、差し色の輪）。
    for h in (0.900, 0.925):
        kit.add(mk.lathe([(0.0925, 0), (0.0925, 0.014)], (x + h, 0, tz), (1, 0, 0), 44), "KillRing", b, "accent", density=0.8, weighted=False)


# -------------------------------------------------------------------- 中（人の入る所）

def interior(kit, small):
    """人の入る縦の穴の内張り（明るいクリーム色。本物の車内と同じ）・座席・操縦桿・画面・弾の棚。砲塔と一緒に回る。"""
    n = "Cabin"
    hx = HATCH_CENTER[0]
    # 内張り（内側だけの筒）。
    bm = mk.lathe([(0.234, 1.640), (0.234, 1.500), (0.258, 1.470), (0.258, 0.905), (0.285, 0.890), (0.285, 0.262), (0.0, 0.262)], (hx, 0, 0), (0, 0, 1), 48)
    for f in list(bm.faces):
        if len(f.verts) > 4:
            bm.faces.remove(f)
            continue
        c = f.calc_center_median()
        if c.z < 0.88 and c.x > hx + 0.15 and abs(c.y) < 0.24 and max(v.co.z for v in f.verts) > 0.3:
            bm.faces.remove(f)
    part = kit.add(bm, "Lining", n, "interior", density=0.45, weighted=False)
    _face_inward(part, Vector((hx, 0, 0)))
    # 内張りの外側の、前の半分をふさぐ暗い板（砲を上げたときに、砲の上の隙間から内張りの中が見えないように）。
    arc = [math.radians(-100 + 200 * i / 16) for i in range(17)]
    ring = [(hx + 0.2595 * math.cos(t), 0.2595 * math.sin(t)) for t in arc]
    shade = mk.bm_from([(px, py, 0.905) for px, py in ring] + [(px, py, 1.498) for px, py in ring], [(i, i + 1, i + 18, i + 17) for i in range(16)])
    kit.add(shade, "LiningShade", n, "void", density=0.15, weighted=False)
    # 足の入る所（内張りの前の下。箱の内側）。
    x0, x1, yw, z0, z1 = hx + 0.150, hx + 0.640, 0.235, 0.262, 0.850
    well = mk.bm_from([(x0, -yw, z0), (x0, yw, z0), (x0, -yw, z1), (x0, yw, z1), (x1, -yw, z0 + 0.10), (x1, yw, z0 + 0.10), (x1 - 0.12, -yw, z1), (x1 - 0.12, yw, z1),
                       (x1 - 0.14, -yw, z0), (x1 - 0.14, yw, z0)],
                      [(0, 8, 4, 6, 2), (1, 3, 7, 5, 9), (0, 1, 9, 8), (8, 9, 5, 4), (4, 5, 7, 6), (2, 6, 7, 3)])
    foot = kit.add(well, "Footwell", n, "interior", density=0.35, weighted=False, smooth=False)
    _face_inward(foot, Vector((hx + 0.40, 0, 0)), Vector((hx + 0.40, 0, 0.55)))
    for y in (-0.085,):
        kit.add(mk.box((hx + 0.500, y, 0.400), (0.020, 0.085, 0.150), rot_y(-35)), "Pedal", n, "gunmetal", bevel=0.005, sym=True, density=0.5)
    # 床の縞鋼板。
    kit.add(mk.cyl((hx, 0, 0.262), (hx, 0, 0.272), 0.280, 32), "Floor", n, "steel", density=0.5)
    # 座席（上げ下げできる柱。背もたれと詰め物）。
    kit.add(mk.cyl((hx - 0.040, 0, 0.272), (hx - 0.040, 0, 0.560), 0.030, 16), "SeatPost", n, "gunmetal", density=0.4)
    kit.add(mk.extrude(mk.rounded(0.290, 0.300, 0.050, 4, hx - 0.045, 0), 'z', 0.560, 0.612), "SeatCushion", n, "leather", bevel=0.016, seg=3, density=0.8)
    kit.add(mk.box((hx - 0.205, 0, 0.760), (0.046, 0.280, 0.300), rot_y(6)), "SeatBack", n, "leather", bevel=0.018, seg=3, density=0.8)
    # 操縦桿 2 本・計器の画面 3 枚。
    for y in (-0.105,):
        kit.add(mk.tube([(hx + 0.215, y, 0.640), (hx + 0.190, y, 0.780), (hx + 0.165, y, 0.850)], 0.010, 8), "Stick", n, "gunmetal", sym=True, density=0.6)
        kit.add(mk.lathe([(0, 0), (0.017, 0.005), (0.020, 0.040), (0.018, 0.080), (0.012, 0.092), (0, 0.096)], (hx + 0.168, y, 0.840), (-0.25, 0, 1), 14), "StickGrip", n, "rubber", sym=True,
                density=0.8)
        kit.add(mk.box((hx + 0.195, y * 1.35, 1.080), (0.022, 0.120, 0.095), Matrix.Rotation(math.radians(-y * 260), 3, 'Z') @ rot_y(10)), "Screen", n, "gunmetal", bevel=0.005, sym=True, density=0.8)
        kit.add(mk.box((hx + 0.182, y * 1.31, 1.080), (0.004, 0.100, 0.076), Matrix.Rotation(math.radians(-y * 260), 3, 'Z') @ rot_y(10)), "ScreenGlass", n, "screen", sym=True, density=1.0)
    # 壁の弾の棚（真鍮の薬きょう）。
    for i in range(5):
        a = math.radians(140 + i * 20)
        c = Vector((hx + 0.232 * math.cos(a), 0.232 * math.sin(a), 0))
        if "round" not in small.made:
            small.made["round"] = small._new(mk.lathe([(0, 0), (0.022, 0.0), (0.022, 0.150), (0.018, 0.165), (0.018, 0.190), (0.010, 0.235), (0, 0.250)], (0, 0, 0), (0, 0, 1), 14), "Round", "brass",
                                             density=0.7)
        small._put("round", None, n, Matrix.Translation(c + Vector((0, 0, 0.920))), False)


def _face_inward(part, axis, center=None):
    """面を軸（center があればその点）の側へ向ける。"""
    order = np.empty(len(part.loop_vert), np.int32)
    flips = np.zeros(len(part.loop_vert), bool)
    for start, total in zip(part.poly_start, part.poly_total):
        idx = np.arange(start, start + total)
        v = part.co[part.loop_vert[idx]]
        normal = np.cross(v[1] - v[0], v[2] - v[0])
        c = v.mean(0)
        if center is not None:
            inward = np.array(center, np.float32) - c
        elif np.ptp(v[:, 2]) < 1e-4:
            inward = np.array([0, 0, 1], np.float32)
        else:
            inward = np.array([axis.x - c[0], axis.y - c[1], 0], np.float32)
        good = normal.dot(inward) > 0
        order[start:start + total] = idx if good else idx[::-1]
        flips[start:start + total] = not good
    part.loop_vert = part.loop_vert[order]
    part.normal = part.normal[order]
    part.normal[flips] *= -1


# -------------------------------------------------------------------- 全体

def build(kit):
    kit.node("Gear_R", (0, 0, 0))
    kit.node("Gear_L", (0, 0, 0))
    kit.node("Body", BODY)
    kit.node("Turret", TURRET, "Body")
    kit.node("Gun", TRUNNION, "Turret")
    kit.node("Barrel", TRUNNION, "Gun")
    kit.node("Hatch", HATCH_HINGE, "Turret")
    # 中（ハッチが閉まっている間は、ゲームでは描かない）。
    kit.node("Cabin", TURRET, "Turret")
    kit.node("Antenna", (-0.480, 0.300, 1.600), "Turret")
    # 目印（空の単位）。人を置く所と、火や煙の出る所。
    kit.node("Muzzle", (MUZZLE_X, 0, GUN_Z), "Barrel")
    kit.node("SeatPoint", (HATCH_CENTER[0] - 0.045, 0, 0.612), "Turret")
    kit.node("StandPoint", (HATCH_CENTER[0], 0, 0.612), "Turret")
    kit.node("RimPoint", (HATCH_CENTER[0] - 0.270, 0, 1.660), "Turret")
    kit.node("ExhaustR", (-0.835, -0.30, 0.90), "Body")
    kit.node("ExhaustL", (-0.835, 0.30, 0.90), "Body")
    kit.node("MineLauncher", (-0.665, -0.40, 1.215), "Turret")
    small = Small(kit)
    path = running_gear(kit, small)
    hull(kit, small)
    turret(kit, small)
    gun(kit, small)
    interior(kit, small)
    # 左の足回りは、右の足回りの写し。
    for p in [q for q in kit.parts if q.node == "Gear_R" and not getattr(q, "hidden", False)]:
        m = kit.mirror(p)
        m.node = "Gear_L"
        m.extra = p.extra
        m.share = p.share if p.share is not None else p
    return path
