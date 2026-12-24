"""髪の絵。どの房も、平らな下地に、毛の流れに沿う「片側だけくっきり・反対側はぼける」長い帯を重ねて描く。

近年のアニメ調の 3D モデルの髪は、1 本ずつの丸みを描かず、大きく平らな面に帯と細い割れ目を少しだけ描いている（docs/26 の 2.5）。
両ふちを暗くして背を明るくすると、房が筒に見える（2026-12-24 の指摘）。
前髪と横の房は 1 本ずつ縦の帯（hair.strips）に描く。立ち絵で読んだ線（画素の位置）は、通っている房の帯の上へ写す。
"""
import sys
import numpy as np
from srkit import *
from canvas import Canvas, rgb
import hair as HR

OUT = sys.argv[1] if len(sys.argv) > 1 else 'textures'
HI, HI2, LINE = 'B28C7E', 'DFC0AD', '1D181C'


class Lock:
    """房 1 本の帯。立ち絵の画素の線と、帯の上の位置（t = 根元からの割合、s = 幅の割合）を行き来する。"""

    def __init__(self, q, uv, size=2048):
        self.a, self.b, self.uv = spline(q['L'], 90), spline(q['R'], 90), uv
        self.mid = (self.a + self.b) / 2
        self.len = np.linalg.norm(np.diff(self.mid, axis=0), axis=1).sum()
        self.t = np.interp(np.linspace(0, 1, 90), *HR.ribbon(**q).run)      # 立ち絵の線の割合 → 網の上の長さの割合（奥行きで伸びる分を合わせる）
        self.w = np.linalg.norm(self.a - self.b, axis=1)
        self.k = (uv[2] - uv[0]) * size / self.w.max()              # 立ち絵の 1 画素の、絵の上での大きさ（いちばん太い所）
        s = np.linspace(0, 1, 25)
        self.S = np.broadcast_to(s, (90, 25)).ravel()
        self.T = np.repeat(self.t, 25)
        self.G = (self.a[:, None] * (1 - s[:, None]) + self.b[:, None] * s[:, None]).reshape(-1, 2)

    def at(self, t, s):
        t, s = np.broadcast_arrays(np.asarray(t, float), np.asarray(s, float))
        u0, v0, u1, v1 = self.uv
        return np.stack([u0 + (u1 - u0) * s, v1 + (v0 - v1) * t], -1)

    def runs(self, pts, n=60):
        """画素の線のうち、この房の上を通る区間を、帯の上の線にして返す（区間ごとに、線の割合と UV）。"""
        p = spline(pts, n)
        d = np.linalg.norm(p[:, None] - self.G[None], axis=2)
        i = d.argmin(1)
        on = d[np.arange(n), i] < 1.6
        out, k = [], 0
        while k < n:
            if not on[k]:
                k += 1
                continue
            e = k
            while e + 1 < n and on[e + 1]:
                e += 1
            if e - k >= 5:
                t, s = self.T[i[k:e + 1]], self.S[i[k:e + 1]]
                for _ in range(3):
                    s = np.r_[s[0], s[:-2] * .25 + s[1:-1] * .5 + s[2:] * .25, s[-1]]
                j = np.linspace(0, e - k, max(5, (e - k) // 4)).astype(int)
                out.append((np.linspace(0, 1, n)[k:e + 1][j], self.at(t, s)[j]))
            k = e + 1
        return out


# 光の輪の高さ（立ち絵の画素）。形は立ち絵のぎざぎざの帯の真ん中を通し、描き方は毛の流れに沿う細い筋の重ねにする
RING = np.array([(455, 152), (480, 161), (505, 160), (530, 150), (552, 141), (578, 140), (605, 151), (635, 151), (662, 146), (690, 139), (715, 139), (740, 158), (770, 180), (800, 197)], float)
ARCS = [([(505, 156), (530, 136), (550, 114), (572, 97), (590, 88), (608, 83.5), (624, 85)], [1.0, 2.6, 3.4, 3.2, 2.4, 1.6, .6]),
        ([(636, 85), (650, 81.5), (668, 83), (684, 90), (698, 101), (712, 114)], [.6, 1.6, 2.2, 2.8, 3.2, 3.0])]
LINES = [  # 立ち絵の、房の中の線（太さは立ち絵の画素）
    ([(622, 90), (616, 98), (611, 110), (607, 120), (600, 132), (596, 146), (593, 160)], [.8, 1.6, 1.4, 1.6, 2.6, 2.6, 1.6]),
    ([(628, 98), (622, 104), (619, 114), (618, 128), (618, 142), (619, 156)], [6.0, 5.0, 2.4, 1.6, 1.4, .8]),
    ([(642, 99), (651, 98), (662, 104), (672, 114), (681, 126), (690, 138), (699, 152), (707, 170), (712, 190), (716, 214)], [3.0, 3.6, 3.0, 2.0, 1.4, 1.2, 1.4, 1.4, 1.6, 1.0]),
    ([(638, 112), (645, 124), (650, 136), (654, 150), (657, 162)], [.8, 1.6, 2.0, 2.4, 1.6]),
    ([(586, 116), (575, 132), (567, 150), (561, 168), (557, 186), (554, 204)], [.8, 1.4, 2.2, 2.8, 2.6, 2.0]),
    ([(618, 160), (622, 176), (630, 196), (640, 210), (648, 220)], [.9, 1.4, 1.5, 1.4, 1.0]),
    ([(625, 150), (629, 168), (636, 186), (643, 200)], [.8, 1.2, 1.2, .6]),
    ([(647, 160), (650, 176), (651, 194), (650, 210), (648, 226)], [.6, 1.1, 1.3, 1.6, 1.4]),
    ([(602, 176), (604, 192), (609, 210), (614, 226)], [.6, 1.3, 1.6, .8]),
    ([(622, 206), (628, 222), (634, 236)], [.6, 1.4, .6]), ([(631, 178), (639, 206), (646, 232)], [.4, 1.0, .5]),
    ([(664, 154), (676, 178), (688, 200), (700, 222)], [.6, 1.2, 1.6, 1.0]), ([(690, 162), (700, 184), (708, 206), (713, 226)], [.6, 1.0, 1.2, .8]),
    ([(728, 160), (734, 180), (737, 202), (737, 224), (735, 244)], [1.0, 2.0, 1.4, 1.4, .8]), ([(721, 180), (727, 200), (729, 224), (727, 246)], [.5, 1.2, 1.2, .6]),
    ([(716, 236), (720, 252), (718, 268), (712, 280)], [.6, 1.4, 1.4, .6]),
    ([(530, 170), (525, 192), (523, 216), (524, 240)], [.6, 1.6, 1.6, .8]), 
    ([(538, 176), (534, 200), (532, 226), (535, 250), (542, 270)], [.5, 1.1, 1.2, 1.2, .6]), ([(551, 196), (548, 222), (549, 248), (554, 270)], [.6, 1.8, 1.8, .8]),
    ([(552, 158), (546, 178), (543, 200)], [.5, 1.2, .5]),
    ([(520, 158), (500, 164), (484, 162)], [.6, 1.4, .8]), ([(738, 168), (756, 184), (776, 193)], [.6, 1.4, .8]),
]


def _st(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def _saw(x, n, rng, lo=.35, hi=1.0, skip=.0):
    """とがった歯の列（0〜1）。x は 0〜1、n は歯の数。歯ごとに高さと傾きが違う。"""
    e = np.sort(np.r_[0, (np.arange(1, n) + rng.uniform(-.28, .28, n - 1)) / n, 1])
    i = np.clip(np.searchsorted(e, x, side='right') - 1, 0, n - 1)
    f = (x - e[i]) / (e[i + 1] - e[i])
    p = rng.uniform(.30, .70, n)[i]
    h = np.where(rng.uniform(size=n) < skip, .12, rng.uniform(lo, hi, n))[i]
    return h * np.clip(np.where(f < p, f / p, (1 - f) / (1 - p)), 0, 1)


BASE = [(0, '3D3235'), (.45, '4B3C39'), (1, '57453E')]                       # 根元から毛先へ
DARK, SOFT, SPLIT, GLOW = '2F272C', '6B564C', '1F191D', '9C7B6C'


def plate(c, rect, W, L, rng, base=BASE, dark=DARK, soft=SOFT, split=SPLIT, shade=1, glow=None, glow2=HI2, h=13.0, side=1, al=1.0, lines=True, pad=.0016, width=None):
    """平らな板の房 1 本。rect は (左の u, 根元の v, 右の u, 毛先の v)、W・L は立ち絵の画素での幅と長さ。glow は光の帯の真ん中（幅の割合 → 長さの割合の関数）、width は長さの割合 → その所の幅（立ち絵の画素）。"""
    u0, vr, u1, vt = rect
    up = 1 if vt > vr else -1
    j0, j1 = int((u0 - pad) * c.w), int(np.ceil((u1 + pad) * c.w))
    r0, r1 = sorted(((1 - vr + up * .003) * c.w, (1 - vt - up * .003) * c.w))
    i0, i1, j0 = max(int(r0), 0), min(int(np.ceil(r1)), c.w), max(j0, 0)
    y, x = np.mgrid[i0:i1, j0:j1].astype(np.float32) + .5
    s = np.clip((x / c.w - u0) / (u1 - u0), 0, 1)
    t = np.clip((1 - y / c.w - vr) / (vt - vr), 0, 1)
    px = W / max((u1 - u0) * c.w, 1)                                          # 絵の 1 点の、立ち絵の画素での大きさ
    stops = np.array([rgb(q[1]) for q in base])
    a = np.stack([np.interp(t, [q[0] for q in base], stops[:, k]) for k in range(3)], -1).astype(np.float32)

    def mix(m, col):
        nonlocal a
        m = np.clip(m, 0, 1)[..., None]
        a = a * (1 - m) + rgb(col) * m
    # 光と反対の側だけ、広くやわらかく沈める
    q = s if side > 0 else 1 - s
    mix(_st(.55, 1.05, q + .05 * np.sin(5 * t + rng.uniform(0, 6))) * .42 * shade, dark)
    thin = _st(.30, .80, np.interp(t, *width) / W) if width is not None else 1.0       # 毛先の細い所では、帯と線を消す（縮んで、木目のような細かい線になる）
    # 長い帯（暗い・明るいを交互に）。片側はくっきり、反対側はぼける
    n = int(np.clip(round(W / 9.0), 1, 3))
    for i in range(n * 2):
        c0 = (i / 2 + rng.uniform(.25, .75)) / n
        ce = .5 + (c0 - .5) * (1 - .30 * t) + .018 * np.sin(2.2 * t + rng.uniform(0, 6.28))
        ta, tb = rng.uniform(-.35, .40), rng.uniform(.70, 1.35)
        w = rng.uniform(.30, .62) / n * (_st(ta, ta + .30, t) * (1 - _st(tb - .45, tb, t)) + 1e-4)
        d = (s - ce) / w * (1 if rng.uniform() < .5 else -1)
        e = np.maximum(.55 * px / W / w, .02)
        mix(_st(-1 - e, -1 + e, d) * (1 - _st(-.35, 1.0, d)) * (.50 if i % 2 else .40) * al * thin, dark if i % 2 else soft)
    # 割れ目の細い線（毛先から切れ込むものと、途中だけのもの）
    if lines:
        for i in range(max(1, int(round(W / 17.0)))):
            c0 = rng.uniform(.18, .82)
            tip = rng.uniform() < .55
            ta, tb = (rng.uniform(.45, .70), 1.25) if tip else (rng.uniform(.05, .35), rng.uniform(.55, .85))
            ce = .5 + (c0 - .5) * (1 - .30 * t)
            w = rng.uniform(.38, .62) / W * _st(ta, (ta + tb) / 2, t) * (1 - _st((ta + tb) / 2, tb, t)) * 1.5 + 1e-5
            mix((1 - _st(1 - np.minimum(.8 * px / W / w, .9), 1 + .8 * px / W / w, np.abs(s - ce) / w)) * (w * W > .10) * .80 * _st(.15, .6, thin), split)
    # 光の帯: ふちのくっきりした、歯のある 1 枚の形。下の歯は長く、上の歯は短い
    if glow is not None:
        # 立ち絵の光の形: 房ごとに大きな毛先が 2〜3 本下がり、上のふちはなめらかな弧。外側に、上がぼけた薄い帯
        t0 = glow(s) + rng.uniform(-.10, .10) * h / L
        sx = np.clip(s + .02 * np.sin(9 * t), 0, 1)
        dn = _saw(sx, max(2, int(round(W / 11.0))), rng, .45, 1.0, .10)
        env = np.sqrt(np.clip(1 - np.abs(2 * s - 1) ** 3.0, 0, 1))
        m, r = rng.uniform(.44, .56), rng.uniform(.40, .47)
        lens = np.sqrt(np.clip(1 - np.abs((s - m) / r) ** 2.6, 0, 1))
        H_, e = h / L, 1.0 * px / L
        for col, v, up_, lo_, alpha, soft_ in ((GLOW, env, .72, .20 + 1.45 * dn ** 1.3, .52, 4.5), (glow2, lens, .44 - .10 * dn, .14 + 1.10 * dn ** 1.6, .70, 0)):
            hi_, lo_ = t0 - H_ * up_ * v, t0 + H_ * lo_ * v
            mix(_st(hi_ - e - soft_ / L, hi_ + e, t) * (1 - _st(lo_ - e, lo_ + e, t)) * alpha * al * _st(.02, .30, v), col)
    c.a[i0:i1, j0:j1] = a


def ring_of(k):
    """光の輪が房を横切る所（幅の割合 → 長さの割合）。横切らないなら None。"""
    o = []
    for e in (k.a, k.b):
        d = e[:, 1] - np.interp(e[:, 0], RING[:, 0], RING[:, 1])
        j = np.nonzero(np.diff(np.sign(d)))[0]
        o.append(k.t[j[0]] if len(j) else None)
    if o[0] is None and o[1] is None:
        return None
    a, b = (q if q is not None else o[1 - i] for i, q in enumerate(o))
    return lambda s: a + (b - a) * s


def main():
    c = Canvas(2048, '43383A')
    # ---- 前髪と横の房: 根元は灰色寄り、毛先ほど茶色 ----
    rng = np.random.default_rng(23)
    c.fill([(0, .69), (.4985, .69), (.4985, 1), (0, 1)], '453839')
    c.fill([(0, .372), (.4985, .372), (.4985, .69), (0, .69)], '453839')
    bangs = [Lock(q, uv) for q, uv in zip(HR.BANGS, HR.BANG_UV)]
    sides = [Lock(q, uv) for q, uv in zip(HR.SIDES, HR.SIDE_UV)]

    def trace(locks, q, w, color, alpha, scale, blur=0):                   # 立ち絵の線を、通っている房の帯へ
        r = max(((sum(len(uv) for _, uv in k.runs(q)), i) for i, k in enumerate(locks)))[1]       # いちばん長く通る房にだけ描く
        for k in locks[r:r + 1]:
            for f, uv in k.runs(q):
                c.stroke(uv, np.interp(f, np.linspace(0, 1, len(w)), w) * k.k * scale, color, alpha, blur=blur * k.k, taper=(.4, .3))
    rect = lambda k: (k.uv[0], k.uv[3], k.uv[2], k.uv[1])
    for k in bangs:
        plate(c, rect(k), k.w.max(), k.len, rng, glow=ring_of(k), side=1 if k.mid[:, 0].mean() > 600 else -1, lines=k.w.max() > 9, width=(k.t, k.w))
    for q, w in ARCS:                                              # 立ち絵の、生え際をなぞる明るい線
        trace(bangs, q, w, HI, .55, 1.1, .4)
    for q, w in LINES:
        trace(bangs, q, w, LINE, .42, .46, .10)
    for k in sides:
        t0, sl = rng.uniform(.38, .46), rng.uniform(-.05, .05)
        plate(c, rect(k), k.w.max(), k.len, rng, side=1 if k.mid[:, 0].mean() > HR.H.FACE_PX else -1, lines=k.w.max() > 9, width=(k.t, k.w),
              glow=(lambda s, t0=t0, sl=sl: t0 + sl * s) if k.w.max() > 16 else None, h=20, glow2='94786A')
    # ---- 土台: 生え際（下）から結び目（上）へ ----
    rng = np.random.default_rng(11)
    U = lambda a: .005 + (a + 1) / 2 * .49
    V = lambda t: .005 + .33 * (1 - t)
    cuts = [-1, -.90, -.79, -.685, -.60, -.515, -.43, -.35, -.27, -.185, -.09, .015, .10, .19, .275, .36, .445, .53, .615, .70, .80, .905, 1]
    for k, (a, b) in enumerate(zip(cuts[:-1], cuts[1:])):
        m = (a + b) / 2
        t0 = .50 + .030 * np.sin(k * 1.7)
        plate(c, (U(a), V(0), U(b), V(1)), 30, 190, rng, base=[(0, '392F33'), (.7, '493B3A'), (1, '45393A')], shade=.55, side=1 if m > 0 else -1,
              glow=(lambda s, t0=t0: t0) if .10 < abs(m) < .80 else None, h=15, pad=0)
    # 襟足と耳の後ろは暗く
    for sg in (-1, 1):
        c.fill([(U(sg * 1), V(.0)), (U(sg * .5), V(.0)), (U(sg * .52), V(.22)), (U(sg * .7), V(.42)), (U(sg * 1), V(.48))], '2A2430', .62, False, 10)
    for a in cuts:
        c.stroke([(U(a), V(.03)), (U(a) + .0006, V(.35)), (U(a), V(.7)), (U(a), V(1))], [2, 3.4, 2.8, 2], SPLIT, .75, taper=(.1, .5))
    # ---- 結び目の輪（青緑のゴム。動画だけの形なので仮設定） ----
    c.put(c.poly([(.60, 0), (1, 0), (1, .075), (.60, .075)]), '15CDBE')
    c.put(c.poly([(.60, 0), (1, 0), (1, .030), (.60, .030)]), '0797A0')
    # 襟足の毛先
    c.grad(c.poly([(.515, 0), (.565, 0), (.565, .34), (.515, .34)]), '2A2430', '2F272C', (.54, 0), (.54, .33))
    # ---- ポニーテール: 房ごとの縦の列 ----
    rng = np.random.default_rng(5)
    for i in range(12):
        x0, x1 = .52 + .04 * i, .52 + .04 * i + .037
        X = lambda f: x0 + (x1 - x0) * f
        Y = lambda t: .995 - .645 * t                          # hair.sweep の v（根元 = 上）
        q = dict(rect=(x0, Y(0), x1, Y(1)), W=30, L=560, rng=rng, pad=.0014)
        if i in (5, 6, 7):                                     # 正面から見える、青みの暗い裏側
            plate(c, base=[(0, '211D27'), (.3, '262B3B'), (1, '303D57')], dark='1B1A26', soft='3C4C6A', split='12121C', **q)
            continue
        t0 = .26 + .05 * (i % 3)
        plate(c, base=[(0, '41373A'), (.5, '4B3D3B'), (1, '56453E')], glow=lambda s, t0=t0: t0 + .02 * s, h=40, side=-1, **q)
        c.fill([(X(.0), Y(.60)), (X(.14), Y(.72)), (X(.22), Y(.88)), (X(.28), Y(1)), (X(0), Y(1))], '2F3447', .72, True, 2)      # 毛先の内側の、青い照り返し
        c.stroke([(X(.06), Y(.04)), (X(.08), Y(.22)), (X(.05), Y(.44))], [1, 7, 1], HI2 if i in (0, 1, 4, 9, 10, 11) else HI, .70, taper=(.05, .05), blur=.8)     # 外のふちの光
    c.save(OUT + '/T_SR_Hair_BaseColor.png')
    im = c.image()
    # 影の色: 光の帯は消し、全体を青みのある暗い色へ
    lum = im.mean(2, keepdims=True)
    k = np.clip((lum - .30) / .25, 0, 1)
    sh = im * (1 - k) + rgb('5A4846') * k
    tie = (im[..., 1] - im[..., 0])[..., None] > .25
    sh = np.where(tie, im * np.array([.3, .62, .78], np.float32), sh * np.array([.60, .60, .74], np.float32) + np.array([.004, .004, .016], np.float32))
    c.a = np.repeat(np.repeat(sh, c.SS, 0), c.SS, 1).astype(np.float32)
    c.save(OUT + '/T_SR_Hair_ShadeColor.png')


main()
