"""髪の絵。どの房も、大きく平らな面に、毛の流れに沿う少しの割れ目と、頭の丸みに沿った 1 本の光の輪を描く。

房の網（hair.panel など）が覚えている「絵の点 → 頭の上の位置」を使い、光の輪の高さと、割れ目の太さ（mm）を、どの房でもそろえる。
両ふちを暗くして背を明るくすると、房が筒に見える（2026-12-24 の指摘）。片側だけを、根元と毛先からのくさびで沈める（docs/26 の 2.5・2.6）。
"""
import sys
import numpy as np
from scipy.ndimage import map_coordinates
from srkit import *
from canvas import Canvas, rgb
import hair as HR

OUT = sys.argv[1] if len(sys.argv) > 1 else 'textures'

BASE = [(0, '3E3235'), (.35, '493A38'), (1, '59453C')]                       # 根元から毛先へ
DARK, SOFT, SPLIT = '30272B', '66514A', '20191D'
GLOW, CORE = '93756A', 'C6A695'                                            # 光の輪（外のぼけた帯、真ん中の明るい芯）


def st(a, b, x):
    t = np.clip((x - a) / np.where(np.abs(b - a) < 1e-9, 1e-9, b - a), 0, 1)
    return t * t * (3 - 2 * t)


def drips(s, r, n, power=1.8, lo=.22):
    """光の形のふち: 幅の割合 s（0〜1）に沿って n 本、長さも間隔も不ぞろいな先細りの垂れを並べる（0〜1）。間はなめらかな弧でつながる。"""
    b = np.r_[0, (np.arange(1, n) + r.uniform(-.26, .26, max(n - 1, 0))) / n, 1]
    h = r.uniform(lo, .80, n)
    h[r.integers(n)] = 1.0                                                     # どの房にも、長い垂れを 1 本
    for i in range(1, n):                                                      # となりと同じ長さにしない
        if abs(h[i] - h[i - 1]) < .22:
            h[i] = h[i - 1] * .5 if h[i - 1] > .5 else h[i - 1] + .35
    o = np.zeros(s.shape, np.float32)
    for i in range(n):
        c = b[i] + (b[i + 1] - b[i]) * r.uniform(.34, .66)
        k = np.where(s < c, (s - b[i]) / (c - b[i]), (b[i + 1] - s) / (b[i + 1] - c))
        o = np.maximum(o, h[i] * np.clip(k, 0, 1) ** power)
    return o


def shine(s, W, d, r, down, up, pitch=15):
    """つや 1 房ぶん。上の縁はなめらかな弧、下の縁は先細りの垂れ。返り値は（全体の形、中の明るい芯の形）。
    s = 房の幅の割合、W = 房の幅（mm）、d = 帯の真ん中からの高さ（上が +。down・up と同じ単位）。"""
    n = max(1, int(round(W / pitch)))
    c0 = r.uniform(.38, .62)                                                   # いちばん太い所
    q = np.where(s < c0, s / c0, (1 - s) / (1 - c0))
    arc = np.clip(1 - (1 - np.clip(q, 0, 1)) ** 2.6, 0, 1) if W > 6 else 1.0     # 房の両はしへ細くなる
    lo = drips(s, r, n, 1.45, .10) if W > 6 else np.clip(1 - np.abs(2 * s - 1), 0, 1) ** 1.2
    dn, tp = (.30 * down + .70 * down * lo) * arc, up * arc ** 1.4 * (1 + .10 * np.sin(9 * s + r.uniform(0, 6)))
    e = .30
    full = st(-dn - e, -dn + e, d) * (1 - st(tp - e, tp + e, d)) * st(.03, .10, arc)
    m = np.clip((arc - .45) / .55, 0, 1) ** 1.2 if W > 6 else .5
    dc, tc = (.14 * down + .52 * down * lo) * m, .52 * up * m
    core = st(-dc - e, -dc + e, d) * (1 - st(tc - e, tc + e, d)) * st(.03, .12, m)
    return full, core


def elevation(p):
    """頭の真ん中から見た高さの角度（度）と、頭の軸のまわりの角度。"""
    d = p - HR.HC
    return np.degrees(np.arctan2(d[..., 2], np.hypot(d[..., 0], d[..., 1]))), HR.param(p)[0]


def ring_at(th):
    """光の輪の高さの角度。前は立ち絵の光の帯の高さ、後ろは少し上がる。"""
    return np.interp(np.abs(th), [0, 12, 25, 40, 70, 110, 180], [15.5, 16.8, 19.5, 21.5, 21.5, 23.5, 27.0])


class Sheet:
    """房 1 枚の絵。s は幅の割合（0〜1）、t は根元からの長さの割合。長さはすべて mm。"""

    def __init__(self, c, sh, rng, pad=.0016):
        self.c, self.rng = c, rng
        u0, v0, u1, v1 = sh['uv']                                              # v1 が根元、v0 が毛先
        self.W, self.L = sh['w'].max() * 1000, sh['length'] * 1000
        j0, j1 = int((u0 - pad) * c.w), int(np.ceil((u1 + pad) * c.w))
        i0, i1 = sorted(((1 - v1) * c.w, (1 - v0) * c.w))
        k = .003 * c.w
        self.box = max(int(i0 - k), 0), min(int(np.ceil(i1 + k)), c.w), max(j0, 0), min(j1, c.w)
        i0, i1, j0, j1 = self.box
        y, x = np.mgrid[i0:i1, j0:j1].astype(np.float32) + .5
        self.s = np.clip((x / c.w - u0) / (u1 - u0), 0, 1)
        self.t = np.clip((1 - y / c.w - v1) / (v0 - v1), 0, 1)
        run = np.asarray(sh['t'], float)
        P = np.asarray(sh['P'], float)
        r = np.interp(self.t, run, np.arange(len(run)))
        q = self.s * (P.shape[1] - 1)
        self.p = np.stack([map_coordinates(P[..., k], [r, q], order=1, mode='nearest') for k in range(3)], -1)
        self.w = np.maximum(np.interp(self.t, run, sh['w']) * 1000, .05)
        self.e = .55 * self.w / ((u1 - u0) * c.w)                              # 絵の 1 点の半分（横、mm）
        self.a = np.zeros(self.s.shape + (3,), np.float32)

    def base(self, stops):
        q = np.array([rgb(k[1]) for k in stops])
        self.a[:] = np.stack([np.interp(self.t, [k[0] for k in stops], q[:, k]) for k in range(3)], -1)
        return self

    def mix(self, m, col, al=1.0):
        m = np.clip(m * al, 0, 1)[..., None].astype(np.float32)
        self.a = self.a * (1 - m) + rgb(col) * m
        return self

    def wedge(self, s0, half, ta, tm, tb, crisp=1, lean=0.0, soft=1.0):
        """毛の流れに沿う、とがったくさびの覆い。half は半分の幅（mm）、ta〜tm〜tb で太って細る。crisp の側のふちだけくっきり。"""
        h = half * st(ta, tm, self.t) * (1 - st(tm, tb, self.t)) if tb > tm else half * st(ta, tm, self.t)
        d = (self.s - s0 - lean * (self.t - tm)) * self.w * crisp
        return st(-h - self.e, -h + self.e, d) * (1 - st(h * (1 - 1.4 * soft), h + self.e, d)) * st(.02, .30, h)

    def thread(self, s0, width, ta, tm, tb, lean=0.0):
        """細い割れ目の線（太さ mm。両端は細く消える）。"""
        h = width / 2 * st(ta, tm, self.t) * (1 - st(tm, tb, self.t)) if tb < 1.2 else width / 2 * st(ta, tm, self.t)
        d = np.abs(self.s - s0 - lean * (self.t - tm)) * self.w
        return (1 - st(np.maximum(h - self.e, 0), h + self.e, d)) * st(.03, .14, h)

    def strands(self, side=1, shade=1.0, lines=1.0, gap=13.0):
        """片側だけのやわらかい陰と、少しの割れ目。面の大部分は、なめらかなまま残す。"""
        r, W = self.rng, self.W
        q = self.s if side > 0 else 1 - self.s
        self.mix(st(.42, 1.10, q + .05 * np.sin(3 * self.t + r.uniform(0, 6))), DARK, .40 * shade)
        self.mix(st(.02, .28, q) * (1 - st(.28, .66, q)) * st(.30, .60, self.t) * (1 - st(.78, 1, self.t)), SOFT, .34 * shade)
        for i in range(max(1, int(round(W / 22)))):                               # 毛先から上がる陰のくさび
            self.mix(self.wedge((i + r.uniform(.35, .75)) / max(1, int(round(W / 22))), r.uniform(1.8, 3.4), r.uniform(.42, .62), 1.0, .5, side), DARK, .60 * shade)
        n = max(1, int(round(W / 12)))
        for i in range(n):                                                     # 根元から下りる陰のくさび
            self.mix(self.wedge((i + r.uniform(.2, .8)) / n, r.uniform(.7, 1.5), -.6, .0, r.uniform(.16, .34), r.choice([-1, 1])), DARK, .70 * shade)
        k = int(round(W / gap * lines))
        for i in range(k):
            s0 = (i + r.uniform(.2, .8)) / k
            if r.uniform() < .6:                                               # 毛先から切れ込む線
                m = self.thread(s0, r.uniform(.55, .85), r.uniform(.40, .66), r.uniform(.86, .95), 1.3)
            else:
                ta = r.uniform(-.1, .10)
                m = self.thread(s0, r.uniform(.5, .75), ta, ta + r.uniform(.12, .2), ta + r.uniform(.30, .50), r.uniform(-.03, .03))
            self.mix(m, SPLIT, .78)
        return self

    def ring(self, d, al=1.0, core=1.0, down=8.0, up=3.4, glow=GLOW, core_c=CORE, seed=0):
        """つや。d は帯の真ん中からの高さ（度など。上が +）。1 房に 1 つの、ふちのくっきりした形で描く
        （毛筋の細かいギザギザで描くと、破れた紙に見える。docs/26 の 2.6）。"""
        r = np.random.default_rng(int(1000 + seed * 31 + self.W * 7 + self.L))
        full, inner = shine(self.s, self.W, d + r.uniform(-1.4, 1.4), r, down * r.uniform(.8, 1.15), up)
        self.mix(st(-down * 1.5, 0, d) * (1 - st(0, up * 2.2, d)), glow, .16 * al)             # まわりの、ごく淡いにじみ
        self.mix(full, glow, .58 * al)
        if core:
            self.mix(inner, core_c, .40 * al * core)
        return self

    def put(self):
        i0, i1, j0, j1 = self.box
        self.c.a[i0:i1, j0:j1] = self.a


NAVY = [(0, '272432'), (.5, '2C2B3A'), (1, '363B50')]


def main():
    c = Canvas(2048, '453839')
    rng = np.random.default_rng(23)
    # ---- 前髪と横の房 ----
    for m in HR.sheets(HR.BANGS, *HR.BANG_V):
        q = Sheet(c, m.sheet, rng).base(BASE)
        q.strands(side=1 if m.sheet['P'][..., 0].mean() > 0 else -1, lines=1.0 if q.W > 8 else 0)
        el, th = elevation(q.p)
        q.ring(el - ring_at(th), al=1.0 if q.W > 6 else .5).put()
    for i, m in enumerate(HR.sheets(HR.SIDES, *HR.SIDE_V)):
        q = Sheet(c, m.sheet, rng).base(BASE)
        q.strands(side=1 if m.sheet['P'][..., 0].mean() > 0 else -1, lines=1.0 if q.W > 9 else 0)
        el, th = elevation(q.p)
        q.ring(el - ring_at(th), al=.9)
        if q.W > 30:                                                           # もみあげの、頬の横のやわらかい光
            q.ring((q.p[..., 2] - 1.408) / .0023, al=.40, core=.0, down=9, up=5, seed=7)
        q.put()
    # ---- 土台: 生え際から結び目へ ----
    rng = np.random.default_rng(11)
    b = HR.hair_base().sheet
    q = Sheet(c, b, rng, pad=0).base([(0, '372D33'), (.25, '43363A'), (.7, '4A3B39'), (1, '3F3335')])
    a = 2 * q.s - 1
    el, th = elevation(q.p)
    cuts = np.asarray(HR.CUTS)
    for x0, x1 in zip(cuts, np.r_[cuts[1:], cuts[0] + 2]):                       # 房ごと: 片側のやわらかい陰と、流れの線 1 本
        k = (a - x0) % 2 / (x1 - x0)
        on = (k <= 1).astype(np.float32)
        sd = np.where((x0 + x1) / 2 > 0, k, 1 - k)
        q.mix(on * st(.50, 1.05, sd) * st(0, .15, q.t), DARK, .40)
        s0, ta = (x0 + (x1 - x0) * rng.uniform(.3, .7) + 1) / 2 % 1, rng.uniform(.10, .45)
        q.mix(q.thread(s0, rng.uniform(.6, .9), ta, ta + .12, ta + rng.uniform(.30, .45)), SPLIT, .62)
    patch = np.interp(np.abs(th), [55, 72, 100, 126, 150, 180], [1, 1, .85, .25, .75, .75])          # 後ろへ引いた髪は、とぎれとぎれの控えめな光
    d = el - ring_at(th) - 3.0
    for i, (x0, x1) in enumerate(zip(cuts, np.r_[cuts[1:], cuts[0] + 2])):
        k = (a - x0) % 2 / (x1 - x0)
        f, _ = shine(np.clip(k, 0, 1), (x1 - x0) * 150, d + rng.uniform(-1.2, 1.2), np.random.default_rng(300 + i), 6.5 * rng.uniform(.6, 1.1), 2.6, 18)
        q.mix(f * (k <= 1) * patch, GLOW, .36)
    ln = HR.ridge(th) - q.p[..., 2]                                            # 前の髪の境のすぐ後ろは、重なりの陰
    q.mix((1 - st(.0, .010, np.abs(ln + .004))) * (np.abs(th) < 95), SPLIT, .55)
    q.mix(st(1.450, 1.395, q.p[..., 2]) * st(.0, .035, q.p[..., 1]), '282437', .72)         # 襟足は青みの暗い色へ
    for x in cuts:                                                            # 房の境の割れ目
        q.mix(q.thread(((x + 1) / 2) % 1, 1.15, -.10, .12, .98), SPLIT, .75)
    q.put()
    # ---- 結び目の輪（青緑のゴム。動画だけの形なので仮設定） ----
    c.put(c.poly([(.60, 0), (1, 0), (1, .075), (.60, .075)]), '15CDBE')
    c.put(c.poly([(.60, 0), (1, 0), (1, .030), (.60, .030)]), '0797A0')
    # 襟足の毛先
    c.grad(c.poly([(.515, 0), (.565, 0), (.565, .34), (.515, .34)]), '262334', '30283A', (.54, 0), (.54, .33))
    # ---- ポニーテール: 房ごとの縦の列 ----
    rng = np.random.default_rng(5)
    for m in HR.pony_locks():
        sh, dark = m.sheet, m.dark
        q = Sheet(c, sh, rng).base(NAVY if dark else [(0, '40353A'), (.4, '4A3B39'), (1, '5C483E')])
        if dark:                                                              # 正面から見える、青みの暗い裏側
            q.mix(q.wedge(.35, 5, .05, .5, .95, 1), '3A425A', .5).mix(q.wedge(.75, 4, .2, .6, 1.1, -1), '1D1B28', .6)
            for s0 in (.28, .62):
                q.mix(q.thread(s0, .9, .15, .5, .95), '14131D', .8)
            q.put()
            continue
        q.strands(side=-1, gap=15, shade=.9)
        z, back = q.p[..., 2], q.p[..., 1]
        q.ring(np.where(q.t < .5, (z - 1.560 - .10 * (back - .15)) / .0030, -99), al=.9, core=.9, down=9, up=4.0, seed=3)
        q.ring(np.where(q.t > .3, (z - 1.425 - .06 * (back - .20)) / .0032, -99), al=.50, core=.25, down=9, up=4.0, seed=5)
        q.mix(st(.72, 1.0, q.t) * st(.55, .05, q.s), '3A3B4E', .55).put()                    # 毛先の内側の、青い照り返し
    c.save(OUT + '/T_SR_Hair_BaseColor.png')
    im = c.image()
    # 影の色: 光の帯は弱く残し、全体を青みのある暗い色へ
    lum = im.mean(2, keepdims=True)
    k = np.clip((lum - .30) / .25, 0, 1)
    sh = im * (1 - k) + rgb('5C4A48') * k
    tie = (im[..., 1] - im[..., 0])[..., None] > .25
    sh = np.where(tie, im * np.array([.3, .62, .78], np.float32), sh * np.array([.62, .61, .74], np.float32) + np.array([.006, .004, .016], np.float32))
    c.a = np.repeat(np.repeat(sh, c.SS, 0), c.SS, 1).astype(np.float32)
    c.save(OUT + '/T_SR_Hair_ShadeColor.png')


main()
