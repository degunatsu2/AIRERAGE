"""服・靴・手足のテクスチャを描く。

使い方: python paint_clothes.py <出力フォルダ> [jacket shirt shorts compression socks shoes skin]
陰影の段は tones.npz（立ち絵と動画から読んだ領域）、線や模様は立ち絵の画素の位置に描いてから、網の表面へ写す。
どの絵も 2 枚: BaseColor（光が当たる所）と ShadeColor（影になる所）。
"""
import os
import sys
import time
import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from srkit import *                                 # noqa: E402
from bake import Bake, tone_lookup, poly_dist       # noqa: E402

FAST = bool(os.environ.get('SR_FAST'))
OFF = 3.5                                           # 上着の中心と、立ち絵の中心（630.5）の差


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


class Art:
    """ある平面（立ち絵の画素・足の横顔など）に描いた線と形を、表面の点の位置で読む。"""

    def __init__(self, x0, y0, x1, y1, scale):
        self.o, self.s = np.array([x0, y0], float), scale
        self.w, self.h = int((x1 - x0) * scale), int((y1 - y0) * scale)

    def _q(self, p):
        return np.round((np.asarray(p, float) - self.o) * self.s * 16).astype(np.int32)

    def blank(self):
        return np.zeros((self.h, self.w), np.uint8)

    def lines(self, ls, width, smooth=True):
        m = self.blank()
        for l in ls:
            l = np.asarray(l, float)
            if smooth and len(l) > 2:
                l = spline(l, 14 * len(l))
            cv2.polylines(m, [self._q(l)], False, 255, max(1, int(round(width * self.s))), cv2.LINE_AA, 4)
        return m

    def polys(self, ps, smooth=False):
        m = self.blank()
        for q in ps:
            q = np.asarray(q, float)
            if smooth:
                q = spline(q, 16 * len(q), closed=True)
            cv2.fillPoly(m, [self._q(q)], 255, cv2.LINE_AA, 4)
        return m

    def read(self, m, x, y):
        a = ((x - self.o[0]) * self.s).astype(np.float32)
        b = ((y - self.o[1]) * self.s).astype(np.float32)
        return cv2.remap(m.astype(np.float32) / 255, a, b, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)


class Sheet:
    """BaseColor と ShadeColor を同じ手順で塗る。"""

    def __init__(self, size, base, shade):
        self.a = [np.empty((size, size, 3), np.float32) for _ in range(2)]
        self.a[0][:], self.a[1][:] = rgb(base), rgb(shade)
        self.size = size

    def put(self, m, base, shade=None, alpha=1.0):
        m = np.clip(m * alpha, 0, 1).astype(np.float32)[..., None]
        for i, c in enumerate((base, shade or base)):
            c = rgb(c) if isinstance(c, str) else c
            self.a[i] = self.a[i] * (1 - m) + c * m

    def mul(self, m, base, shade=None):
        """乗算（1 = そのまま）。"""
        for i, c in enumerate((base, shade or base)):
            c = rgb(c)
            self.a[i] *= 1 - np.clip(m, 0, 1)[..., None] * (1 - c)

    def save(self, out, name):
        for i, k in enumerate(('BaseColor', 'ShadeColor')):
            im = np.clip(self.a[i][:, :, ::-1] * 255 + .5, 0, 255).astype(np.uint8)
            cv2.imwrite(os.path.join(out, f'T_SR_{name}_{k}.png'), im, [cv2.IMWRITE_PNG_COMPRESSION, 3 if FAST else 9])


def band(d, lo, hi, dens):
    """距離 d が lo〜hi の帯（ふちは 1 画素でなめらかに）。"""
    return np.clip(.5 + (d - lo) * dens, 0, 1) * np.clip(.5 + (hi - d) * dens, 0, 1)


def mirror(ls, c=630.5):
    return [[(2 * c - x, y) for x, y in l] for l in ls]


T = np.load(os.path.join(HERE, 'tones.npz'))


# ---------------------------------------------------------------- 上着

def jacket(out, size):
    import jacket as J
    m = J.jacket()
    info, V = m._info, np.asarray(m.v)
    b = Bake(m, size, up=2)
    p, n = b.p, b.n
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    sleeve = u > .664
    left = np.where(sleeve, v < .5, p[..., 0] > 0)
    collar_o = (u < .6405) & (v < .158) & (v > .02)
    collar_i = (u < .6405) & (v >= .158) & (v < .292)
    flap = (u > .653) & (u < .664) & (v > .28)
    zipt = (u > .650) & (u < .656) & (v < .04)
    pull = (u > .650) & (u < .656) & (v >= .04) & (v < .09)
    front = n[..., 1] < .02
    front = np.where(collar_i | flap, True, front)

    q = to_px(p)
    ft = tone_lookup(T['front_jacket'], q[..., 0] - OFF, q[..., 1], (1, 2, 3, 4))
    # 後ろ: 動画のこまの位置へ（すその高さの違いを合わせる）
    vz = pchip([.80, .843, .9045, .95, 1.10, 1.40], [.830, .873, .909, .955, 1.10, 1.40], p[..., 2])
    k = CAM_DIST / (CAM_DIST - p[..., 1])
    bx, by = 405.5 - p[..., 0] * 747.6 * k * .985, 487 - (vz - 1) * 747.6 * k
    bt = tone_lookup(T['back_jacket'], bx, by, (1, 2, 3, 4), s=1.2)
    t = np.where(front[..., None], ft, bt)
    # 襟の外側: 明るいまま。下に影
    dn = poly_dist(p, V[info['neck']])
    t[collar_o] = [1, 0, 0, 0]
    # 折り返しと袖の中: 暗い段
    t[(v > .291) & (v < .297) & (u < .6405)] = [0, 0, 0, 1]

    s = Sheet(size, '000000', '000000')
    g = smoothstep(1.24, .98, p[..., 2])[..., None]
    lit = rgb('08F0D6') * (1 - g) + rgb('07DECB') * g
    cols = [(None, '07A3A8'), ('05C3B7', '06979F'), ('05939C', '057C88'), ('066E7B', '05606E')]
    for i in range(2):
        a = np.zeros_like(s.a[0])
        for k_, c in enumerate(cols):
            c = lit if (i == 0 and k_ == 0) else rgb(c[i])
            a += t[..., k_:k_ + 1] * c
        s.a[i] = a

    dens = size * .64 / .95                                   # 1 m あたりの画素
    dens = np.where(sleeve, size * .33 / .40, dens)
    LINE = ('0A5862', '063F4B')
    dark = t[..., 2] + t[..., 3]
    tone_line = 1.0

    # ---- ライムの 2 本線（肩から袖口の手前まで） ----
    O = {k_: V[info['outer'][k_]] for k_ in (0, 1)}
    C = {k_: V[info['cuff'][k_]] for k_ in (0, 1)}
    d = np.where(left, poly_dist(p, O[0][:J.NF // 2 + 1 + 13 * J.SUB]), poly_dist(p, O[1][:J.NF // 2 + 1 + 13 * J.SUB]))
    ax = {k_: unit(C[k_].mean(0) - O[k_][-9]) for k_ in (0, 1)}
    dc = np.where(left, poly_dist(p, C[0]), poly_dist(p, C[1]))
    body_up = (v > .55) & (u < .6405)
    # 袖口の輪より手前だけ
    rows_v = np.where(left, .010 + .480 * 0, 0)
    ok = (sleeve | body_up)
    nr = np.where(left, 0, 1)
    vc = {}
    for k_ in (0, 1):                                          # 袖口の輪の v
        i0 = info['cuff'][k_][0]
        for f, uvs in zip(m.f, m.uv):
            if i0 in f and min(w[0] for w in uvs) > .664:
                vc[k_] = uvs[f.index(i0)][1]
                break
    before = np.where(left, v > vc[0], v > vc[1]) | ~sleeve
    st = band(d, .0040, .0210, dens) * ok * before
    s.put(st, 'C6F506', '86C800')
    s.put(st * dark, '86D400', '6BA800')
    for e in (.0040, .0210):
        s.put(band(np.abs(d - e), -1, .0006, dens) * ok * before, *LINE, alpha=.75)

    # ---- 縫い目 ----
    R = {k_: V[info['ring'][k_]] for k_ in (0, 1)}
    dr = np.where(left, poly_dist(p, R[0]), poly_dist(p, R[1]))
    ns = 1 - np.clip(st, 0, 1)
    for e in (.0035, .0095):
        s.put(band(np.abs(dr - e), -1, .00065, dens) * sleeve * ns, *LINE, alpha=.8)
    s.put(band(dc, -1, .0008, dens) * sleeve, *LINE, alpha=.9)
    s.put(band(np.abs(p[..., 2] - .9048 - .0016 * np.sin(p[..., 0] * 31 + 1)), -1, .0008, dens) * (~sleeve) * (u < .6405) * (v > .297), *LINE, alpha=.9)
    s.put(band(dn, -1, .0010, dens) * (u < .6405) * ((v > .5) | collar_o), *LINE, alpha=.9)
    for e in (.0075,):
        s.put(band(np.abs(dn - e), -1, .0006, dens) * (u < .6405) * (v > .5) * (n[..., 1] > .1), *LINE, alpha=.55)
    E = {k_: V[info['edge'][k_]] for k_ in (0, 1)}
    de = np.where(left, poly_dist(p, E[0]), poly_dist(p, E[1]))
    bodyf = (u < .6405) & (v > .297) & front
    s.put(band(np.abs(de - .0105), -1, .0006, dens) * bodyf, *LINE, alpha=.65)
    s.put(band(np.abs(de - .0145), -1, .0006, dens) * bodyf * (p[..., 2] < .96), *LINE, alpha=.65)
    # 襟の先のふち（外側）
    top = V[J_coll_top(m)]
    s.put(band(np.abs(poly_dist(p, top) - .0075), -1, .0006, dens) * collar_o, *LINE, alpha=.6)

    # ---- 立ち絵の画素の上に描く線（正面） ----
    A = Art(400, 330, 860, 940, 5)
    fx, fy = q[..., 0] - OFF, q[..., 1]
    seam = [[(505, 456), (497, 486), (492, 522), (489.5, 556), (489, 590)], [(471, 462), (473, 500), (478, 540), (487, 580)]]
    body = bodyf | (sleeve & front)
    L1 = A.lines([seam[0]] + mirror([seam[0]]), 1.6)
    s.put(A.read(L1, fx, fy) * body * ns, '04414C', '032F3A', alpha=.95)
    # 襟の内側と前立ての縫い目
    ci = [[(516, 401), (530, 425), (543, 447)], [(516, 401), (540, 385), (565, 371)], [(543, 447), (561, 438)], [(540, 455), (562, 443)], [(545, 455), (556, 487), (566, 522), (572, 545)]]
    L2 = A.lines([l for l in ci] + mirror(ci), 1.1)
    s.put(A.read(L2, fx, fy) * (collar_i | flap) * (n[..., 1] < .25), *LINE, alpha=.7)
    # ポケットの口
    w = [[(512, 693), (524.5, 706), (488, 803), (478.5, 795)], [(736, 711), (749.5, 701), (781, 799), (770.5, 812)]]
    e = [l + l[:1] for l in w]
    pw, pe = A.polys(w), A.lines(e, 1.7, smooth=False)
    mk = A.read(pw, fx, fy) * bodyf
    s.put(mk, 'C6F506', '86C800')
    lo = [[(518, 722), (524.5, 706), (488, 803), (478.5, 795), (491, 755), (505, 746)], [(742, 730), (756, 722), (781, 799), (770.5, 812)]]
    s.put(A.read(A.polys(lo), fx, fy) * mk, '84DC02', '6BA800')
    s.put(A.read(pe, fx, fy) * bodyf, '0B4A2E', '08361F', alpha=.95)
    # 襟の下・袖の影のつなぎ
    s.put(flap * smoothstep(.0, 1, (u - .6585) / .003), '05939C', '057C88', alpha=.0)
    # ファスナー
    s.put(zipt * 1.0, 'A9AEBD', '7D8296')
    s.put(pull * 1.0, 'EFF1F6', 'B9BED0')
    s.save(out, 'Jacket')


def J_coll_top(m):
    return m._coll[5]


# ---------------------------------------------------------------- T シャツ

def shirt(out, size):
    import jacket as J
    m = J.shirt()
    b = Bake(m, size, up=2)
    p, n = b.p, b.n
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    v = 1 - (y + .5) / size
    s = Sheet(size, 'FCFCFF', 'CDD2EA')
    q = to_px(p)
    fx, fy = q[..., 0] - OFF, q[..., 1]
    fr = n[..., 1] < .1
    A = Art(520, 380, 740, 830, 6)
    r = lambda a: A.read(a, fx, fy) * fr
    # やわらかい影（えり元のたるみ、腹のしわ）
    f1 = [[(585, 440), (598, 452), (606, 464), (614, 473), (602, 467), (594, 458)], [(689, 438), (668, 466), (650, 486), (638, 499), (655, 477), (668, 458), (676, 446)],
          [(613, 462), (634, 459), (660, 452), (646, 465), (627, 468)]]
    f2 = [[(610, 482), (624, 488), (636, 498), (632, 500), (620, 493)]]
    s.put(r(A.polys(f1)), 'DCE0F2', 'BEC4E2')
    s.put(r(A.polys(f2)), 'EFF0FA', 'C6CBE6')
    low = [[(540, 640), (572, 640), (590, 646), (604, 660), (612, 676), (620, 664), (636, 652), (652, 668), (664, 652), (690, 636), (730, 630), (730, 830), (540, 830)]]
    s.put(r(A.polys(low)), 'D6DBEF', 'B9C0E0')
    s.put(r(A.polys([[(628, 660), (640, 668), (646, 700), (652, 740), (640, 712), (632, 686)]])), 'FCFCFF', 'CDD2EA')
    s.put(r(A.polys([[(600, 672), (612, 700), (632, 726), (642, 740), (618, 726), (604, 706)]])), 'C3CAE7', 'A9B1D6')
    # ラグランの縫い目
    rg = [[(585, 433), (574, 444), (562, 456), (548, 472)], [(589, 436), (577, 448), (564, 460.5), (550, 476)]]
    s.put(r(A.lines(rg + mirror(rg), .9)), '8E9AC6', '707CAB', alpha=.9)
    # 紺のリブ
    ed = .832
    s.put(np.clip(.5 + (v - ed) * size, 0, 1), '213358', '141F3C')
    s.put(np.clip(.5 + (v - ed) * size, 0, 1) * smoothstep(.0, .5, -n[..., 2]) * .8, '172548', '0F1830')
    s.put(band(np.abs(v - ed), -1, .0035, size), '0E1730', '0A1022', alpha=.9)
    s.save(out, 'Shirt')


# ---------------------------------------------------------------- ショーツ

def shorts(out, size):
    import bottoms as B
    m = B.shorts()
    b = Bake(m, size, up=2)
    p, n = b.p, b.n
    V = np.asarray(m.v)
    front = n[..., 1] < 0
    q = to_px(p)
    fx = 622 + (q[..., 0] - 634) * .965
    ft = tone_lookup(T['front_shorts'], fx, q[..., 1], (1, 2))
    k = CAM_DIST / (CAM_DIST - p[..., 1])
    bt = tone_lookup(T['back_shorts'], 407 - p[..., 0] * 747.6 * k * .87, 487 - (p[..., 2] + .017 - 1) * 747.6 * k, (1, 2), s=1.2)
    t = np.where(front[..., None], ft, bt)
    s = Sheet(size, '22355B', '141F40')
    s.put(t[..., 1], '14213F', '0C1430')
    dens = size / 1.05
    # 前の真ん中と後ろの真ん中の縫い目
    s.put(band(np.abs(p[..., 0]), -1, .0007, dens), '0B1430', '080E22', alpha=.85)
    ring = {k_: V[list(r) + [r[0]]] for k_, r in m._rings.items()}
    x = p[..., 0]
    d = np.where(x < 0, poly_dist(p, ring[0]), poly_dist(p, ring[1])) if ring[0][:, 0].mean() < 0 else np.where(x < 0, poly_dist(p, ring[1]), poly_dist(p, ring[0]))
    # わきの線: 切れ込みの頂点から腰へ
    a, zz = np.radians([7, 12, 19, 25, 30]), np.array([.780, .812, .845, .875, .905])
    side = np.array([B.pelvis(z_, a_, .0125) for z_, a_ in zip(zz, a)], float)
    side = spline(side, 40)
    ds = np.minimum(poly_dist(p, side), poly_dist(p, side * [-1, 1, 1]))
    W, WS = 'F6F7FC', 'C2C8E6'
    pipe = np.maximum(band(d, -1, .0076, dens), band(ds, -1, .0040, dens))
    line = np.maximum(band(np.abs(d - .0076), -1, .0008, dens), band(np.abs(ds - .0040), -1, .0008, dens))
    s.put(line * (1 - np.maximum(band(d, -1, .0070, dens), band(ds, -1, .0035, dens))), '0A1024', '070B1A')
    s.put(pipe, W, WS)
    s.put(pipe * t[..., 1] * (d < .01), 'C5CBE7', 'A2AACF')
    s.save(out, 'Shorts')


def compression(out, size):
    import bottoms as B
    m = B.compression()
    b = Bake(m, size, up=2)
    p, n = b.p, b.n
    q = to_px(p)
    X = 634 + np.abs(q[..., 0] - 634)                          # 左右で同じ絵
    Y = q[..., 1]
    s = Sheet(size, '1B1D22', '101116')
    A = Art(600, 940, 860, 1110, 6)
    sh = [[(664, 1078), (666, 1062), (676, 1044), (700, 1030), (742, 1018), (778, 1015), (794, 1024), (800, 1060), (800, 1075), (760, 1081), (712, 1082)]]
    fr = n[..., 1] < 0
    s.put(A.read(A.polys(sh, smooth=False), X, Y) * fr, '33363D', '1C1E24')
    s.put(A.read(A.polys([[(735, 1030), (741, 1031), (739, 1052), (736, 1074), (733, 1052)]]), X, Y) * fr, '6A6E77', '3A3D46')
    # 後ろの照り
    s.put(A.read(A.polys([[(690, 1050), (720, 1040), (770, 1040), (790, 1052), (788, 1072), (700, 1074)]]), X, Y) * (~fr), '2B2D34', '181A20')
    s.put(A.read(A.polys([[(735, 1044), (740, 1044), (738, 1070)]]), X, Y) * (~fr), '53565F', '33363E')
    dens = size / 1.0
    V = np.asarray(m.v)
    d = np.minimum(*[poly_dist(p, V[list(r) + [r[0]]]) for r in m._rings.values()])
    s.put(band(np.abs(d - .0080), -1, .0006, dens), '50535C', '33363E', alpha=.9)
    s.save(out, 'Compression')


def socks(out, size):
    import bottoms as B
    m = B.socks()
    b = Bake(m, size, faces=lambda i: i < len(m.f) // 2, up=1)
    p, n = b.p, b.n
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    s = Sheet(size, 'FAFBFF', 'C9CEE8')
    z = p[..., 2]
    rib = .5 + .5 * np.cos(u * 2 * np.pi * 44)
    s.put(rib * (z > .184), 'EEF0FA', 'BEC4E2', alpha=.5)
    dens = 900
    for a, c in ((.2045, .1985), (.1935, .1875)):
        s.put(band(z, c, a, dens), '09C9C2', '0797A0')
    s.put(band(np.abs(z - .2140), -1, .0006, dens), 'C5CBE6', 'A4ABD0', alpha=.9)
    # 足首のしわ
    ph = np.arctan2(-(p[..., 1] - .040), p[..., 0] - .0905)
    for c, z0, w, a in ((np.pi / 2, .150, .55, .0035), (np.pi / 2 + .3, .139, .40, .0028), (-np.pi / 2, .146, .60, .0030)):
        da = (ph - c + np.pi) % (2 * np.pi) - np.pi
        h = a * np.clip(1 - (da / w) ** 2, 0, None)
        zz = z0 + .004 * np.cos(da * 2)
        s.put(band(z, zz - h, zz + h * .3, dens) * (np.abs(da) < w), 'DADFF1', 'B0B7DA')
    s.save(out, 'Socks')


# ---------------------------------------------------------------- 靴

def shoes(out, size):
    import shoes as SH
    m = SH.shoe()
    b = Bake(m, size, up=2)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    # 足の座標へ戻す
    c, sn = np.cos(SH.TOE_OUT), np.sin(SH.TOE_OUT)
    X, Y, Z = b.p[..., 0] - SH.AX, b.p[..., 1] - SH.AY, b.p[..., 2]
    fx, fy = X * c + Y * sn, -X * sn + Y * c
    nx, ny, nz = b.n[..., 0] * c + b.n[..., 1] * sn, -b.n[..., 0] * sn + b.n[..., 1] * c, b.n[..., 2]
    up = v > .358
    sole = v < .337
    s = Sheet(size, 'BDF000', '70BC0A')
    dens = size / .62
    LN = ('4C7A10', '38600C')
    # ---- 甲の下のほう・かかとの影（立ち絵の塗り） ----
    low = np.clip((.0330 + .006 * np.sin(fy * 30) - Z) * 900, 0, 1) * up * (fy < -.10)
    s.put(low, '86CE06', '5AA008')
    A = Art(-.22, 0, .10, .16, 9000)
    SV = lambda pts: [((a - 285) / 748 - .203, (1231 - b_) / 748) for a, b_ in pts]
    side = np.clip((np.abs(nx) - .05) * 20, 0, 1) * up
    navy = [SV([(355, 1187), (370, 1180.5), (404, 1212), (383, 1220)]), SV([(384, 1175), (395, 1169), (424, 1190), (447, 1180), (470, 1160.5), (472.5, 1163), (456, 1180), (425, 1209)])]
    white = [SV([(370, 1180.5), (384, 1175), (425, 1209), (404, 1214)])]
    N1, W1 = A.read(A.polys(navy), fy, Z) * side, A.read(A.polys(white), fy, Z) * side
    s.put(W1, 'F6F7FC', 'C2C8E6')
    s.put(N1, '18213F', '0E142B')
    ed = [q + q[:1] for q in navy + white]
    s.put(A.read(A.lines(ed, .0009, smooth=False), fy, Z) * side, '10182F', '0A1020', alpha=.8)
    # ---- 縫い目（横） ----
    cap = SV([(282, 1184), (290, 1185), (300, 1193), (318, 1198), (337, 1196), (346, 1203), (353, 1218)])
    vee = SV([(353, 1218), (360, 1209), (368, 1202)])
    col = SV([(352, 1187), (372, 1177), (392, 1167.5), (406, 1160), (420, 1168), (435, 1175), (450, 1175.5), (461, 1167), (469, 1153)])
    heel = SV([(437, 1209), (455, 1195), (470, 1180), (482, 1168)])
    nn = 1 - np.maximum(N1, W1)
    s.put(A.read(A.lines([cap, vee, col, heel], .0010), fy, Z) * up * nn, *LN, alpha=.95)
    s.put(A.read(A.lines([[(a, b_ - .0032) for a, b_ in cap[:-1]]], .0006), fy, Z) * up * nn, *LN, alpha=.45)
    # くるぶしのまわりのふくらみの影
    pad = [col + SV([(462, 1158), (440, 1170), (424, 1163), (408, 1155)])]
    s.put(A.read(A.polys([[(a, b_) for a, b_ in SV([(406, 1160), (420, 1168), (435, 1175), (450, 1175.5), (461, 1167), (450, 1171), (436, 1170.5), (421, 1163.5)])]]), fy, Z) * side, '86CE06', '5AA008')
    # ---- 上から見た縫い目（ひもの台） ----
    B = Art(-.06, -.22, .06, .02, 9000)
    top = np.clip((nz - .15) * 8, 0, 1) * up
    pan = [(-.0335, -.070), (-.0325, -.095), (-.0300, -.130), (-.0285, -.150), (-.0235, -.1585), (-.010, -.1605), (.010, -.1605), (.0235, -.1585), (.0285, -.150), (.0300, -.130), (.0325, -.095), (.0335, -.070)]
    thr = [(-.0150, -.072), (-.0165, -.100), (-.0165, -.130), (-.0140, -.1435), (-.007, -.1470), (.007, -.1470), (.0140, -.1435), (.0165, -.130), (.0165, -.100), (.0150, -.072)]
    s.put(B.read(B.polys([thr], smooth=False), fx, fy) * top, 'A9DC04', '62AA08')
    s.put(B.read(B.lines([pan], .0011), fx, fy) * top * nn, *LN, alpha=.95)
    s.put(B.read(B.lines([thr], .0010), fx, fy) * top, *LN, alpha=.9)
    # ---- 履き口 ----
    s.put(np.clip((v - .986) * size, 0, 1), 'A6D806', '5EA40A')
    # ---- 底 ----
    s.put(sole & (v > .135), 'F8F9FD', 'C3C9E7')
    a = np.abs(fx)
    s.put((sole & (v > .135)) * band(Z, .0185, .0200, 2500) * (fy > -.12), 'D5DAEE', 'A9B0D6', alpha=.9)
    arch = band(fy, -.085, .012, 300) * np.clip(1 - np.abs(Z - .020) / .008, 0, 1)
    s.put(arch * (sole & (v > .135)), 'D9DDF1', 'B0B8DB', alpha=.8)
    s.put(sole & (v <= .135), 'A5D804', '5C9E0A')
    s.put(sole & (v > .125) & (v < .146), '4C7A10', '38600C')
    s.put(sole & (v < .055), '55901A', '3C6A12')
    # つま先の当て（底のライムが前へ巻き上がる）
    hw = .0115 + .0110 * smoothstep(.030, .010, Z)
    toe = np.clip((hw - a) * 2500, 0, 1) * sole * (v > .08) * (fy < -.165) * (ny < -.2)
    s.put(toe, 'B4E604', '66AE0A')
    s.put(np.clip(1 - np.abs(a - hw) * 1400, 0, 1) * sole * (v > .08) * (fy < -.165) * (ny < -.2) * 1.0, *LN, alpha=.95)
    s.put(toe * np.clip((.0140 - Z) * 500, 0, 1), '6FAE10', '4C8010')
    for zz in (.0145, .0110, .0080):
        s.put(toe * band(np.abs(Z - zz), -1, .0004, 2500), *LN, alpha=.6)
    # ---- ベロの白い札 ----
    tg = (u > .298) & (u < .402) & (v > .337) & (v < .358)
    s.put(tg, 'BDF000', '70BC0A')
    s.put(tg * band(Z, .1255, .1365, 2600) * band(np.abs(fx), -1, .0125, 2600), 'FAFAFF', 'C6CBE6')
    s.put(tg * band(np.abs(np.abs(fx) - .0215), -1, .0006, 2600), *LN, alpha=.7)
    # ---- 1 色の部品 ----
    for (cu, cv), a_, b_ in ((SH.WHITE, 'FBFBFF', 'C4CAE6'), (SH.NAVY, '18213F', '0E142B')):
        s.put((np.abs(u - cu) < .025) & (np.abs(v - cv) < .0075), a_, b_)
    s.save(out, 'Shoes')


# ---------------------------------------------------------------- 脚と手の肌

def skin(out, size):
    import limbs as L
    s = Sheet(size, 'FFD7BC', 'EBA48F')
    l = L.leg()
    b = Bake(l, size, up=2)
    q = to_px(b.p)
    X, Y = q[..., 0] - 13, q[..., 1]
    fr = (b.n[..., 1] < 0) & b.ok
    z = b.p[..., 2]
    # ひざのほのかな赤み
    ph = np.arctan2(-(b.p[..., 1] - (-.028)), b.p[..., 0] - .079)
    kn = bump(z, .487, .050) * np.exp(-((ph - np.pi / 2) / .95) ** 2) * b.ok
    s.put(kn, 'FCC4A8', 'E99A86', alpha=.55)
    A = Art(630, 1280, 800, 1420, 6)
    sh = [[(679, 1306), (691, 1323), (706, 1335), (719, 1349), (724, 1368), (713, 1361), (704, 1350), (692, 1336)], [(753, 1303), (751, 1317), (737, 1333), (743, 1318)]]
    s.put(A.read(A.polys(sh), X, Y) * fr, 'F0A890', 'D98A78', alpha=.85)
    # ひざの裏
    bk = np.exp(-((ph + np.pi / 2) / .55) ** 2) * bump(z, .505, .010) * b.ok
    s.put(np.clip(bk * 3 - 1.2, 0, 1), 'F2B09A', 'DB8F7D', alpha=.8)
    # 太ももの上（すその影）
    s.put(b.ok * np.clip((z - .672) * 260, 0, 1), 'EDA791', 'D88A78', alpha=.9)
    s.put(b.ok * np.clip((.226 - z) * 300, 0, 1), 'F3B59E', 'DB8F7D', alpha=.7)

    h = L.hand()
    d = np.load(os.path.join(HERE, 'hand_cc0.npz'))
    raw = Mesh('raw')
    raw.v = d['v'].astype(float).tolist()
    raw.f, raw.uv, raw.m = h.f, h.uv, h.m
    b = Bake(raw, size, up=2)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    isl = ((x + .5) / size > .50) & (1 - (y + .5) / size < .50) & b.ok
    p = b.p
    back = isl & ((x + .5) / size < .752)
    palm = isl & ~back
    tip = smoothstep(.775, .715, p[..., 2])
    s.put(isl * tip, 'FBC0A6', 'E5968A', alpha=.55)
    s.put(palm * 1.0, 'FFD0B6', 'E9A08E', alpha=.6)
    np.save('/tmp/claude-0/s/103577922674/scratchpad/sr/hand_v.npy', d['v']) if os.path.isdir('/tmp/claude-0/s/103577922674/scratchpad/sr') else None
    s.save(out, 'Skin')


ALL = dict(jacket=(jacket, 2048), shirt=(shirt, 1024), shorts=(shorts, 1024), compression=(compression, 1024), socks=(socks, 512), shoes=(shoes, 2048), skin=(skin, 2048))

if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for k in sys.argv[2:] or list(ALL):
        t0 = time.time()
        f, n = ALL[k]
        f(out, n // 2 if FAST and n > 1024 else n)
        print(k, round(time.time() - t0, 1), flush=True)
