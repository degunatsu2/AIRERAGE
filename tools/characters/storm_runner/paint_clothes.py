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


def despeckle(a, small):
    """読み取った陰影の段から、小さな島（ノイズ）を、まわりの段で埋める。"""
    a = a.copy()
    for k in range(1, int(a.max()) + 1):
        n, lab, st, _ = cv2.connectedComponentsWithStats((a == k).astype(np.uint8), connectivity=4)
        for i in range(1, n):
            if st[i, cv2.CC_STAT_AREA] >= small:
                continue
            x, y, w, h = st[i, :4]
            x0, y0 = max(x - 1, 0), max(y - 1, 0)
            c = lab[y0:y + h + 1, x0:x + w + 1] == i
            ed = cv2.dilate(c.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool) & ~c
            v = a[y0:y + h + 1, x0:x + w + 1]
            if ed.any():
                v[c] = np.bincount(v[ed]).argmax()
    return a


T = {k: despeckle(v, 70 if k.startswith('front') else 34) for k, v in np.load(os.path.join(HERE, 'tones.npz')).items()}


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
    ang = (u - .665) / .330                                     # 袖の輪の位置: 0 = 外、.5 = 内
    front = np.where(collar_i | flap, True, np.where(sleeve, ang < .5, front))

    q = to_px(p)
    # すその線より下は読まない（すその線は左が高い）
    hx = q[..., 0] - OFF
    hy = np.minimum(q[..., 1], np.where((p[..., 2] < .90) & ~sleeve, 876 + np.clip(hx - 460, 0, 170) * .150, 1e4))
    ft = tone_lookup(T['front_jacket'], hx, hy, (1, 2, 3, 4), s=1.9)
    # 後ろ: 動画のこまの位置へ（すその高さの違いを合わせる）
    vz = pchip([.80, .843, .9045, .95, 1.10, 1.40], [.880, .882, .909, .955, 1.10, 1.40], p[..., 2])
    k = CAM_DIST / (CAM_DIST - p[..., 1])
    bpx = np.where(sleeve, -np.abs(p[..., 0]), p[..., 0])      # 左袖の後ろは髪に隠れているので、右袖を写す
    bx, by = 405.5 - bpx * 747.6 * k * .985, 487 - (vz - 1) * 747.6 * k
    bt = tone_lookup(T['back_jacket'], bx, by, (1, 2, 3, 4), s=2.0)
    t = np.where(front[..., None], ft, bt)
    # 袖の外側: 横から見たコマの陰影
    sx = 410 + (p[..., 1] + .034) * 747.6
    st_ = tone_lookup(T['side_sleeve'], np.clip(sx, 402, 500), (1.6519 - p[..., 2]) * 747.6, (1, 2, 3, 4), s=2.0)
    sd = sleeve & ((ang < .085) | (ang > .885)) & (p[..., 2] < 1.17) & (p[..., 2] > .885)
    t = np.where(sd[..., None], st_, t)
    # わきの下: 立ち絵にも動画にも写っていない（腕に隠れる）ので、手で描く
    A = Art(-.10, -1.16, .13, -.90, 4000)
    ya, za = p[..., 1] + .006, -p[..., 2]
    hid = ~sleeve & (v > .297) & (u < .6405) & (p[..., 2] > .8435) & (np.abs(n[..., 0]) > .60 - .25 * smoothstep(1.02, 1.12, p[..., 2]))
    hs = np.zeros_like(t)
    c1 = A.read(A.polys([[(-.14, -1.20), (-.030, -1.17), (-.040, -1.09), (-.028, -1.04), (-.045, -.985), (-.030, -.94), (-.040, -.89), (.13, -.89), (.13, -1.17)]], True), ya, za) > .5
    c2 = A.read(A.polys([[(.020, -1.17), (.018, -1.10), (.034, -1.06), (.026, -1.01), (.040, -.97), (.030, -.93), (.038, -.89), (.14, -.89), (.14, -1.17)],
                         [(-.022, -1.13), (-.006, -1.128), (-.016, -1.085), (-.044, -1.030), (-.058, -1.005), (-.040, -1.052)],
                         [(-.008, -1.128), (.006, -1.128), (.010, -1.075), (.004, -1.022), (-.006, -.985), (-.002, -1.040), (-.004, -1.085)],
                         [(-.050, -.925), (-.020, -.938), (.006, -.930), (-.018, -.922)]], True), ya, za) > .5
    c3 = A.read(A.polys([[(-.018, -1.14), (.022, -1.14), (.014, -1.112), (.002, -1.098), (-.010, -1.112)]], True), ya, za) > .5
    hs[..., 0] = ~c1
    hs[..., 1] = c1 & ~c2
    hs[..., 2] = (c2 & c1) | (c2 & ~c1)
    hs[..., 0] *= ~c2
    hs[c3] = [0, 0, 0, 1]
    lo = p[..., 2] < .9048                                    # すその帯
    hs[lo] = [0, 1, 0, 0]
    hs[lo & (ya > .012 + .01 * np.sin(za * 90))] = [0, 0, 1, 0]
    t = np.where(hid[..., None], hs, t)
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
    d = np.where(left, poly_dist(p, O[0]), poly_dist(p, O[1]))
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
    s.put((flap & (u > .6614)) | ((u > .642) & (u < .6505) & (v > .28)), '058E99', '05707E')
    # ファスナー
    s.put(zipt * 1.0, 'A9AEBD', '7D8296')
    s.put(pull * 1.0, 'E6E9F0', 'AEB4C6')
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
    s.put(r(A.lines(rg + mirror(rg), .75)), '9AA5CC', '7C88B4', alpha=.75)
    # 紺のリブ
    ed = .832
    s.put(np.clip(.5 + (v - ed) * size, 0, 1), '213358', '141F3C')
    s.put(np.clip(.5 + (v - ed) * size, 0, 1) * smoothstep(.0, .5, -n[..., 2]) * .8, '172548', '0F1830')
    s.put(band(np.abs(v - ed), -1, .0035, size), '0E1730', '0A1022', alpha=.9)
    s.put(np.clip(.5 + (v - .930) * size, 0, 1), '0A1022', '070B18')                          # 襟ぐりの内側のふち（輪郭線の代わり）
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
    ft = tone_lookup(T['front_shorts'], fx, q[..., 1], (1, 2), s=2.0)
    k = CAM_DIST / (CAM_DIST - p[..., 1])
    bt = tone_lookup(T['back_shorts'], 407 - p[..., 0] * 747.6 * k * .87, 487 - (p[..., 2] + .017 - 1) * 747.6 * k, (1, 2), s=2.0)
    t = np.where(front[..., None], ft, bt)
    dens = size / 1.05
    ring = {k_: V[list(r) + [r[0]]] for k_, r in m._rings.items()}
    x = p[..., 0]
    d = np.where(x < 0, poly_dist(p, ring[0]), poly_dist(p, ring[1])) if ring[0][:, 0].mean() < 0 else np.where(x < 0, poly_dist(p, ring[1]), poly_dist(p, ring[0]))
    # 前のすその近くの細かな染みは消す（股の影は残す）
    s = Sheet(size, '22355B', '141F40')
    s.put(t[..., 1] * np.where(front, np.maximum(smoothstep(.016, .034, d), smoothstep(.060, .035, np.abs(x))), 1), '14213F', '0C1430')
    # 前の真ん中と後ろの真ん中の縫い目
    s.put(band(np.abs(p[..., 0]), -1, .0007, dens), '0B1430', '080E22', alpha=.85)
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
    s.save(out, 'Shorts')


def compression(out, size):
    """薄い伸びる布。太ももの前の真ん中に縦のやわらかいつや、すその折り返しは 2 本針の縫い目、わきに平らな縫い目。"""
    import bottoms as B
    m = B.compression()
    left = [np.asarray(m.v)[f][:, 0].mean() > 0 for f in m.f]
    b = Bake(m, size, faces=lambda i: left[i], up=2)                       # 左右で同じ絵なので、左脚の側だけを写す
    p = b.p
    z = p[..., 2]
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    ph = np.degrees(np.arctan2(-(p[..., 1] + .012) / .092, (np.abs(p[..., 0]) - .0790) / .074))          # 0 = 外、90 = 前、180 = 内、-90 = 後ろ
    dh = z - B.CP_HEM
    g = lambda c, w: np.exp(-(((ph - c + 180) % 360 - 180) / w) ** 2)
    s = Sheet(size, '1C1F27', '12141B')
    # つや: 広くやわらかい面と、その中の細い光。すその近くと、上のショーツの影の中では弱い
    hem_up = B.shorts_hem_z(np.radians(ph))
    cast = smoothstep(-.016, .002, z - hem_up)                             # 上のショーツが落とす影
    fall = (1 - .85 * cast) * (.55 + .45 * smoothstep(.0, .030, dh))
    s.put((g(84, 36) + .8 * g(-88, 34)) * fall, '363B48', '1E212B', alpha=.80)
    s.put((g(80, 13) + .7 * g(-84, 13)) * fall, '555D6E', '2C303D', alpha=.60)
    s.put((g(77, 3.4) + .6 * g(-81, 3.4)) * fall * smoothstep(.004, .020, dh), '7C8698', '3B4150', alpha=.45)
    s.put((g(-2, 26) + g(180, 40)) * 1.0, '12141A', '0B0D12', alpha=.60)     # 脚の外と内は暗く落ちる
    s.put(cast, '0C0E13', '08090D', alpha=.80)
    # わきの平らな縫い目（2 本の糸と、その間のわずかに明るい帯）
    dens = size / .47
    r = .078
    sx = np.radians((ph - 14 - 60 * np.clip(z - .70, 0, .1) + 180) % 360 - 180) * r
    dash = lambda t, step, on: smoothstep(-.12, .12, np.cos(2 * np.pi * t / step) + (2 * on - 1))
    s.put(band(np.abs(sx), -1, .0019, dens), '272B35', '181B23', alpha=.9)
    for e in (-.0017, .0017):
        s.put(band(np.abs(sx - e), -1, .00035, dens) * dash(z, .0026, .62), '5D6576', '333947', alpha=.85 * (1 - .6 * cast))
    # すその折り返し: ごくわずかに暗い帯、上の縁の段、2 本針の縫い目、布の端の細い光
    s.put(band(dh, -1, .0165, dens) * 1.0, '14161D', '0D0F14', alpha=.42)
    s.put(band(np.abs(dh - .0165), -1, .0004, dens), '090A0E', '06070A', alpha=.85)
    s.put(band(np.abs(dh - .0171), -1, .00035, dens) * (.35 + .65 * g(84, 50)), '4A5160', '282C37', alpha=.6)
    along = np.radians(ph) * r
    for e in (.0122, .0142):
        s.put(band(np.abs(dh - e), -1, .00036, dens) * dash(along, .0029, .64), '626A7B', '363C4A', alpha=.80)
    s.put(band(dh, -1, .0011, dens) * (.45 + .55 * np.maximum(g(84, 46), .7 * g(-88, 46))), '4E5564', '2B303C', alpha=.85)
    s.a[1] = s.a[0] * np.array([.80, .80, .86], np.float32)              # 黒い布は、光の境目より布のつやで丸みを見せる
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
    F = SH._upper()
    m = SH.upper(F)
    m.join(SH.outsole(F)), m.join(SH.midsole())
    b = Bake(m, size // 2)
    big = lambda a: cv2.resize(a.astype(np.float32), (size, size), interpolation=cv2.INTER_LINEAR)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    # 足の座標へ戻す
    c, sn = np.cos(SH.TOE_OUT), np.sin(SH.TOE_OUT)
    X, Y = b.p[..., 0] - SH.AX, b.p[..., 1] - SH.AY
    q = np.stack([X * c + Y * sn, -X * sn + Y * c, b.p[..., 2]], -1).astype(np.float32)
    fx, fy, Z = (big(q[..., k]) for k in range(3))
    nx = big(b.n[..., 0] * c + b.n[..., 1] * sn)
    up = v > SH.V_UP[0] - .004
    s = Sheet(size, 'BDF000', '70BC0A')
    LN = ('4C7A10', '38600C')
    dens = 6000 * size / 2048
    lo = slice(0, int((1 - SH.V_UP[0] + .01) * size / 2))                         # 上の革の絵の範囲だけを計算する

    def near(lines, w):
        """面の上の折れ線（足の座標の点の並び）から幅 w の線。"""
        d = np.min([poly_dist(q[lo], l) for l in lines], 0)
        a = np.full(q.shape[:2], 1.0, np.float32)
        a[lo] = d
        return np.clip(.5 + (w / 2 - big(a)) * dens, 0, 1) * up

    def on(pts, smooth=True):
        """立ち絵の画素の線を、面の上へ写す。"""
        ut = SH.on_px(tab, pts)[0]
        a = (ut[:, 0] + .5) % 1 - .5
        g = np.stack([a, ut[:, 1]], 1)
        g = spline(g, 10 * len(g)) if smooth else g
        return F(g[:, 0], np.clip(g[:, 1], 0, 1))
    tab = F.table()
    # ---- 横の帯（紺・白・紺の V 字）。立ち絵と動画の同じ形を、足の横顔に描く ----
    A = Art(-.22, 0, .10, .16, 9000)
    SV = lambda pts: [((a_ - 503) / 729 + .0755, z_) for a_, z_ in pts]
    lat, med = [smoothstep(.0222, .0230, fx * k_) * up for k_ in (1, -1)]             # 外側・内側（のどの中は除く）
    navy = {1: [SV([(352, .100), (386, .100), (420, .026), (396, .026)]), SV([(399, .110), (413, .110), (444, .0600), (470, .0790), (486.5, .1005), (489, .0985), (474, .0700), (446, .026), (444, .026)])],
            -1: [SV([(340, .100), (378, .100), (440, .026), (410, .026)]), SV([(385, .110), (403, .110), (448, .0680), (472, .0820), (486.5, .1005), (489, .0985), (479, .0720), (466, .026), (464, .026)])]}
    white = {1: [SV([(386, .100), (399, .110), (444.5, .026), (420, .026)])], -1: [SV([(378, .100), (385, .110), (464.5, .026), (440, .026)])]}
    rd = lambda f: A.read(f(1), fy, Z) * lat + A.read(f(-1), fy, Z) * med
    N1, W1 = rd(lambda k_: A.polys(navy[k_])), rd(lambda k_: A.polys(white[k_]))
    s.put(W1, 'F6F7FC', 'C2C8E6')
    s.put(N1, '18213F', '0E142B')
    s.put(rd(lambda k_: A.lines([l + l[:1] for l in navy[k_] + white[k_]], .0009, smooth=False)), '10182F', '0A1020', alpha=.8)
    nn = 1 - np.maximum(N1, W1)
    # ---- 縫い目: つま先の重ね・横の切り替え・かかと ----
    cap = [(726.5, 1829), (729, 1822.5), (734, 1817.5), (740, 1815), (744.5, 1817.5), (747, 1823), (751, 1829.5), (758, 1836), (768, 1841), (780, 1843.5), (795, 1844.5), (810, 1843.5), (820, 1840), (826, 1834.5), (828.3, 1828), (827.5, 1821), (825.5, 1815), (824, 1811), (826, 1808.5)]
    in_ = on(cap)
    t2 = on([(727.5, 1833), (731, 1826), (736, 1821.5), (740, 1820), (743, 1822.5), (746, 1828), (750, 1833.5), (758, 1840), (768, 1845), (780, 1847.5), (795, 1848.5), (810, 1847.5), (821.5, 1844), (828.5, 1838), (831, 1830), (830.5, 1822), (829.5, 1815)])
    s.put(near([in_], .0012) * nn, *LN, alpha=.95)
    s.put(near([t2], .0008) * nn, *LN, alpha=.40)
    heel = [np.column_stack([np.zeros(30), l]) for l in (spline(SV([(448, .034), (466, .052), (482, .074), (493, .088)]), 30),)]
    hl = A.read(A.lines([l[:, 1:].tolist() for l in heel], .0011), fy, Z) * (lat + med) * nn
    s.put(hl, *LN, alpha=.9)
    # ---- ひもの台と履き口の帯: 絵の平面で塗り、ふちのすぐ外に線を引く ----
    U, T = SH.band(F)._line
    k = 16
    reg = np.zeros((size, size), np.uint8)
    n = len(U)
    for r in range(n):
        r2 = (r + 1) % n
        a_ = np.array([U[r, 0], U[r, -1], U[r2, -1] + (r2 < r), U[r2, 0] + (r2 < r)])
        t_ = np.array([T[r, 0], T[r, -1], T[r2, -1], T[r2, 0]])
        q_ = SH.up_uv(a_, t_, 0 if a_.mean() < .5 else 1)
        cv2.fillConvexPoly(reg, np.round(np.stack([q_[:, 0] * size - .5, (1 - q_[:, 1]) * size - .5], 1) * k).astype(np.int32), 255, cv2.LINE_AA, 4)
    reg = reg.astype(np.float32) / 255
    s.put(reg, 'BDF000', '70BC0A')
    ringp = [np.vstack([F(U[:, j], T[:, j]), F(U[:1, j], T[:1, j])]) for j in (0, 4)]
    s.put(near([ringp[1]], .0030) * (1 - reg), *LN, alpha=.95)
    inner = ringp[0]                                                              # のど（ひもの下）: 台の影
    s.put(near([inner], .0020) * (Z < .112) * (fy < -.052), *LN, alpha=.9)
    d_thr = np.full(q.shape[:2], 1.0, np.float32)
    d_thr[lo] = poly_dist(q[lo], inner)
    ins = (big(d_thr) < .0060) * (1 - reg) * (np.abs(fx) < .022) * (fy < -.055) * (fy > -.150) * (Z > .060)
    s.put(ins, '8CC808', '5AA008', alpha=.9)
    # 履き口の帯の上の、短いしわ（立ち絵）
    s.put(near([on([(723.5, 1719), (728, 1717), (731.5, 1717.8)])], .0008) * reg, *LN, alpha=.7)
    # ---- つま先の下の影（立ち絵の塗り） ----
    zt = np.interp(fy, np.linspace(-.21, .08, 200), SH.white_top(np.linspace(-.21, .08, 200)))
    low = np.clip((zt - .002 + (.0050 + .0040 * smoothstep(.034, .012, np.abs(fx - .004))) * smoothstep(-.100, -.165, fy) - Z) * 1400, 0, 1) * up * (fy < -.10)
    s.put(low, '7CC40A', '4F940A')
    # ---- 底 ----
    sole = (v < SH.V_SOLE[1] + .004)
    a, z = SH.V_SOLE
    lime = v < a + (z - a) * .40
    wt = sole & ~lime
    s.put(wt, 'F8F9FD', 'C3C9E7')
    f = (v - a) / (z - a)                                                         # 白い層の折り目に沿う、うすい線と面
    s.put(wt * band(f, .625, .720, size * .25) * (fy > -.16), 'E3E6F5', 'B4BADC', alpha=.9)
    s.put(wt * band(f, .712, .728, size * .25), 'C9CEE8', 'A2A9CF', alpha=.9)
    s.put(sole & lime, 'B4E604', '66AE0A')
    g = f / .38
    s.put((sole & lime) * np.clip((.42 - g) * 12, 0, 1), '84C40C', '589410')
    s.put((sole & lime) * np.clip((.20 - g) * 14, 0, 1), '4F940C', '3C7410')
    s.put((sole & lime) * np.clip((g - .765) * 60, 0, 1), *LN, alpha=.9)            # 上のふちの線
    # つま先の当ての横の筋と、底の切れ込み
    toe = np.clip((.030 - np.abs(fx)) * 900, 0, 1) * (fy < -.150) * sole * lime
    for zz, w in ((.0315, .0120), (.0270, .0150), (.0225, .0180), (.0180, .0215)):
        s.put(toe * band(np.abs(Z - zz), -1, .00035, dens) * np.clip((w - np.abs(fx)) * 1200, 0, 1), *LN, alpha=.55)
    for yy in (-.118, -.090, .012, .038, .058):
        s.put((sole & lime) * band(np.abs(fy - yy - (Z - .006) * .25), -1, .0011, dens) * (g < .72), '2F5A10', '24480C', alpha=.9)
    # ---- ベロ ----
    tg = (u > .28) & (u < .52) & (v > SH.V_FLAT[0] - .006) & (v < SH.V_FLAT[1] + .003)
    s.put(tg, 'BDF000', '70BC0A')
    tt = (v - SH.V_FLAT[0]) / (SH.V_FLAT[1] - SH.V_FLAT[0])
    s.put(tg * np.clip((.30 - tt) * 9, 0, 1), '8CC808', '5AA008', alpha=.9)
    uu = np.abs((u - .40) / .10)
    s.put(tg * band(np.abs(uu - .80), -1, .018, 60), *LN, alpha=.35)
    # ---- 1 色の部品 ----
    for (cu, cv_), a_, b_ in ((SH.WHITE, 'FBFBFF', 'C4CAE6'), (SH.NAVY, '18213F', '0E142B'), (SH.LIME, 'BDF000', '70BC0A')):
        s.put((np.abs(u - cu) < .028) & (np.abs(v - cv_) < .042), a_, b_)
    s.save(out, 'Shoes')


# ---------------------------------------------------------------- 脚と手の肌

def seg(x, y, p, q):
    """点 (x, y) から線分 p-q までの距離。"""
    d = np.subtract(q, p).astype(float)
    t = np.clip(((x - p[0]) * d[0] + (y - p[1]) * d[1]) / max(d @ d, 1e-9), 0, 1)
    return np.hypot(x - p[0] - t * d[0], y - p[1] - t * d[1])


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
    sh = [[(672, 1306), (681, 1318), (693, 1329), (705, 1337), (708, 1350), (709, 1364), (700, 1358), (694, 1352), (690, 1364), (688, 1380), (683, 1352), (676, 1330)], [(743, 1302), (741, 1322), (731, 1352), (729, 1330), (735, 1314)]]
    s.put(A.read(A.polys(sh), X, Y) * fr, 'E9A08C', 'CF8071', alpha=.9)
    s.put(A.read(A.lines([[(676, 1309), (688, 1328), (695, 1338), (700, 1354)]], 1.1), X, Y) * fr, 'A9645A', '8E4E4A', alpha=.85)
    # ひざの裏
    bk = np.exp(-((ph + np.pi / 2) / .55) ** 2) * bump(z, .505, .010) * b.ok
    s.put(np.clip(bk * 3 - 1.2, 0, 1), 'F2B09A', 'DB8F7D', alpha=.8)
    # 太ももの上（すその影）
    s.put(b.ok * smoothstep(.6805, .6858, z), 'F0AE97', 'DA8D7A', alpha=.85)         # 薄い布なので、すその影は細くやわらかく
    s.put(b.ok * np.clip((.226 - z) * 300, 0, 1), 'F3B59E', 'DB8F7D', alpha=.7)

    # 手: 広げた座標（横 a・指先への長さ l、ミリ）で描く
    import handmesh as HM
    b = Bake(L.hand(), size, up=2)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    isl = (u > .50) & (v < .50) & b.ok
    palm = isl & (u > .752)
    back = isl & ~palm
    (a0, a1), (l0, l1) = HM.ISLE_W, HM.ISLE_H
    a = a0 + (u - np.where(u > .752, .755, .505)) / .235 * (a1 - a0)
    l = l0 + (v - .02) / .46 * (l1 - l0)
    s.put(palm * 1.0, 'FFD0B6', 'E9A08E', alpha=.6)                          # 手のひらのしわは描かない（指を開いたときに不自然に見える）
    for k, j in HM._J.items():
        c = (46.0, 8.0) if k == 'Thumb' else (j[0][1] * 1.24, j[0][0])
        q = np.array(j, float)
        at_ = c[1] + np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        near = isl * (np.abs(a - c[0]) < 8.3)
        s.put(near * smoothstep(at_[3] - 20, at_[3] - 2, l), 'FBBBA2', 'E5968A', alpha=.55)          # 指先の赤み
        for i in (1, 2):
            s.put(back * np.exp(-((l - at_[i]) / 4.5) ** 2 - ((a - c[0]) / 5.5) ** 2), 'FCC4AC', 'E99A86', alpha=.55)     # 関節の赤み
    # つめ（甲の島の空いた角に 1 枚。5 本の指で使い回す）
    x0, x1, y0, y1 = HM.NAIL_BOX
    na, nl = (a - (x0 + x1) / 2) / ((x1 - x0) / 2), (l - y0) / (y1 - y0)
    on = (u < .752) & (np.abs(na) < 1.15) & (nl > -.08) & (nl < 1.08) & (v < .50)
    s.put(on * 1.0, 'FFE4DA', 'F0B8AC')
    s.put(on * smoothstep(.70, 1.0, np.maximum(np.abs(na), 1 - nl * 2.2)), 'F6B9A6', 'DE9486', alpha=.9)
    s.put(on * smoothstep(.80, .90, nl), 'FFF3EC', 'F4CCC1', alpha=.7)
    s.put(on * (np.abs(na + .35) < .16) * smoothstep(.15, .3, nl) * smoothstep(.75, .6, nl), 'FFFFFF', 'FBE3DC', alpha=.45)
    s.save(out, 'Skin')


ALL = dict(jacket=(jacket, 2048), shirt=(shirt, 1024), shorts=(shorts, 2048), compression=(compression, 1024), socks=(socks, 512), shoes=(shoes, 2048), skin=(skin, 2048))

if __name__ == '__main__':
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for k in sys.argv[2:] or list(ALL):
        t0 = time.time()
        f, n = ALL[k]
        f(out, n // 2 if FAST and n > 1024 else n)
        print(k, round(time.time() - t0, 1), flush=True)
