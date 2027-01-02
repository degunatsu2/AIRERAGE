"""髪の絵。大きな面に、毛の流れに沿う細い筋・切れ込みへ向かって太る線・弧の連なるつやの帯・毛先の明るいふちを描く。

面は途中から刃の形に分かれる（hair.blades）ので、絵は「親の面の中の位置」で描く。同じ面の刃には同じ乱数を使い、切れ込みより上では、となりの刃と絵がつながる。
描き方の手本は、長い髪の長身の女性の 3D モデル（docs/30）: 面は数枚だけ、筋はうすく細く、濃い線は両はしが消え、つやの帯は 1 本で、ふちだけをはっきりさせる。
"""
import sys
import numpy as np
from scipy.ndimage import map_coordinates
from srkit import *
from canvas import Canvas, rgb
import hair as HR

OUT = sys.argv[1] if len(sys.argv) > 1 else 'textures'

# 根元の黒に近い紺 → 毛先のあざやかな紫（0〜1）
FADE = [(0, '2A2E3B'), (.10, '2D2F42'), (.28, '3E2F62'), (.50, '5B3499'), (.74, '7B45CE'), (1, 'A05CF0')]
CROWN, DEEP, BLUE, EDGE = '3C4352', '161822', '434C7C', '4B5C8C'
INNER, INNER_D = '3F497E', '252B50'                                       # 首の両わきにのぞく、内側の青い髪（明るい所、暗い縦の帯）
BAND, CORE = '7562D6', 'A997FB'                                            # つやの帯（弧の先の青みの紫、真ん中の明るい紫）


def st(a, b, x):
    t = np.clip((x - a) / np.where(np.abs(b - a) < 1e-9, 1e-9, b - a), 0, 1)
    return t * t * (3 - 2 * t)


def garland(x, d, r, x0, x1, cell, deep, cusp, thin=1.3, win=None, nodes=None):
    """つやの帯。上のふちは下へふくらむ丸い弧の連なり、下のふちはその真ん中でとがる。返り値は（形、明るい芯）。
    x = 横の位置、d = 帯の基準からの高さ（上が +）、cell = 弧 1 つの幅、deep = とがった先の長さ、cusp = 弧のつなぎ目の上がり、thin = つなぎ目での帯の太さ（どれも d の単位）。
    win = 位置ごとの帯の太さの割合（0〜1。0 へ向かって細くなり、とがって終わる）。"""
    n = max(2, int(round((x1 - x0) / cell)))
    b = x0 + (x1 - x0) * (np.arange(n + 1) + np.r_[0, r.uniform(-.24, .24, n - 1), 0]) / n
    A = cusp * r.uniform(.62, 1.15, n + 1)                                     # つなぎ目の高さ
    B, lift = deep * r.uniform(.72, 1.15, n), cusp * r.uniform(-.12, .12, n)
    if nodes:                                                                  # 弧のつなぎ目の位置と、弧ごとのとがった先の長さを決めて描く
        b, B = (np.asarray(q, float) for q in nodes)
        n = len(B)
        A, lift = cusp * r.uniform(.8, 1.1, n + 1), np.zeros(n)
    i = np.clip(np.searchsorted(b, x.ravel(), 'right').reshape(x.shape) - 1, 0, n - 1)
    v = np.clip(2 * (x - b[i]) / (b[i + 1] - b[i]) - 1, -1, 1)
    a = np.where(v < 0, A[i], A[i + 1])
    up = a * (1 - np.sqrt(np.maximum(1 - v * v, 0))) + lift[i] * (1 - v * v)
    c = np.clip(1 - np.abs(v), 0, 1) ** 1.7
    lo = (a - thin) * (1 - c) - B[i] * c                                       # 下のふちは、つなぎ目の下で丸く上がり、弧の真ん中の下でとがる
    e = .22
    if win is not None:
        lo = up - (up - lo) * win
    full = st(lo - e, lo + e, d) * (1 - st(up - e, up + e, d)) * (1 if win is None else st(.06, .30, win))
    core = full * np.clip(1 - np.abs(v) * 1.15, 0, 1) ** .8
    return full, core


def elevation(p):
    """頭の真ん中から見た高さの角度（度）と、頭の軸のまわりの角度。"""
    d = p - HR.HC
    return np.degrees(np.arctan2(d[..., 2], np.hypot(d[..., 0], d[..., 1]))), HR.param(p)[0]


def ring_at(th):
    """つやの帯の高さの角度。正面がいちばん低く、横と後ろへ上がる（立ち絵と動画の帯の高さ）。"""
    return np.interp(np.abs(th), [0, 15, 30, 50, 75, 100, 125, 150, 180], [11.0, 12.5, 18.0, 27.0, 36.0, 44.0, 38.0, 30.5, 29.0])


# 前から横へのつやの弧（頭の軸のまわりの角度と、とがった先の長さ。立ち絵の前髪は大きな弧 2 つと細い弧 1 つ、横の房は後ろへ上がる長いくさび）
FRONT = (-108, -82, -56, -35, -25, -12, -8.8, 6.5, 20, 29, 37, 58, 83, 108), (8, 12, 14, 5, 12, 6.5, 13, 3, 13, 10, 14, 12, 8)


def patch(th):
    """つやの帯の太さの割合。帯は頭を一周しない: 前から横へ上がりながら細くなって消え、少し空けて、後ろにもう 1 つある（立ち絵と動画）。"""
    th = (np.asarray(th) + 180) % 360 - 180
    return np.interp(th, [-180, -166, -150, -134, -108, -96, -80, -50, 50, 80, 96, 108, 136, 152, 168, 180], [1, 1, .72, 0, 0, .40, .85, 1, 1, .85, .40, 0, 0, .75, 1, 1]).astype(np.float32)


# 背中の下の、2 本目のつや: 5 つのかたまり（頭の軸のまわりの角度、0〜360。180 が背中の真ん中）の境目と、とがった先の長さ（cm。0 は、かたまりの間のすき間）
LOW = (141, 155, 157, 170, 173, 189, 190.5, 202, 204.5, 217), (3.8, 0, 4.6, 0, 4.8, 0, 4.4, 0, 3.6)


def low(x):
    """2 本目のつやの太さの割合。かたまりの両はしは、急に細くなる。"""
    w = np.zeros(np.shape(x), np.float32)
    for a, b, d in zip(LOW[0][:-1], LOW[0][1:], LOW[1]):
        if d:
            w = np.maximum(w, st(a, a + 1.6, x) * (1 - st(b - 1.6, b, x)))
    return w


class Sheet:
    """房（刃）1 本の絵。s・t = 刃の中の位置、S・T = 親の面の中の位置（幅の割合・長さの割合）。長さはすべて mm。"""

    def __init__(self, c, m, pad=.0016):
        self.c, sh = c, m.sheet
        u0, v0, u1, v1 = sh['uv']                                              # v1 が根元、v0 が毛先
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
        self.p = np.stack([map_coordinates(P[..., k], [r, q], order=1, mode='nearest') for k in range(3)], -1).astype(np.float32)
        row = lambda a: np.interp(self.t, run, a).astype(np.float32)
        self.w = np.maximum(row(sh['w']) * 1000, .05)
        if 'S' in sh:
            (sa, sb), (lo, hi) = sh['S'], sh['span']
            self.S = (row((sa - lo) / (hi - lo)) * (1 - self.s) + row((sb - lo) / (hi - lo)) * self.s)
            self.W, self.T = row(sh['W']) * 1000, row(sh['T'])
            jl, jr = (row(k) for k in m.join)
        else:
            self.S, self.W, self.T = self.s, self.w, self.t
            jl = jr = np.zeros(self.s.shape, np.float32)
        self.fl, self.fr = 1 - jl, 1 - jr                                      # 左右のふちが、となりから離れている度合い
        self.e = .55 * self.w / max((u1 - u0) * c.w, 1)                        # 絵の 1 点の半分（横、mm）
        self.E = self.e * c.SS * 1.25                                          # できあがりの絵の 1 点の半分。線をこれより細くすると、ななめの所で点々に切れる
        self.L = float(sh['length']) * 1000
        self.wide = float(np.max(sh['W'] if 'S' in sh else sh['w'])) * 1000
        self.a = np.zeros(self.s.shape + (3,), np.float32)

    def mix(self, m, col, al=1.0):
        m = np.clip(m * al, 0, 1)[..., None].astype(np.float32)
        self.a = self.a * (1 - m) + (rgb(col) if isinstance(col, str) else col) * m
        return self

    def hit(self, s0, room):
        """親の面の位置 s0 の線が、この刃にかかるか（かからない線は計算しない）。"""
        return self.S.min() - room <= s0 <= self.S.max() + room

    def thread(self, s0, width, ta, tm, tb, lean=0.0):
        """両はしが消える線（太さ mm。面の幅が狭い所では細く）。位置と長さは親の面の中。"""
        h = width / 2 * st(ta, tm, self.T) * (1 - st(tm, tb, self.T)) * np.clip(self.W / self.wide, .25, 1)
        d = np.abs(self.S - s0 - lean * (self.T - tm)) * self.W
        f = np.maximum(h, self.E)
        return (1 - st(f - .7 * self.E, f + .7 * self.E, d)) * np.clip(h / f * 1.15, 0, 1) * st(.02, .12, h)

    def put(self):
        i0, i1, j0, j1 = self.box
        self.c.a[i0:i1, j0:j1] = self.a


def fade(q, k):
    """根元から毛先への色。k = 0（紺）〜 1（紫）の絵。"""
    c = np.array([rgb(v[1]) for v in FADE])
    q.a[:] = np.stack([np.interp(k, [v[0] for v in FADE], c[:, i]) for i in range(3)], -1)
    return q


def tone(k, a, b):
    """紺の所では a、紫の所では b の色。"""
    return rgb(a) * (1 - k[..., None]) + rgb(b) * k[..., None]


def tones(q, k, seed, pitch=24.0, al=1.0):
    """房の中の、幅の広いなだらかな明暗。細い筋ではなく、面の起伏に見せる。"""
    r = np.random.default_rng(seed)
    n = max(3, int(round(q.wide / pitch)) + 1)
    v = np.interp(q.S + .012 * np.sin(q.T * 9 + seed), np.linspace(0, 1, 2 * n + 1), r.uniform(-1, 1, 2 * n + 1))
    q.mix(np.clip(v, 0, 1), tone(k, '454D63', 'A673F2'), .30 * al)
    q.mix(np.clip(-v, 0, 1), tone(k, '191B27', '4A2A92'), .42 * al)
    return q


def leaf(q, k, s0, w, ta, tm, tb, bend=0.0, al=.85, rim=1, col=None):
    """葉の形の、平らな影。付け根は線のように細く、下へ太って、先でまた閉じる。ふちは硬い。rim = うすい明るい線を添える側（0 で無し）。"""
    if not q.hit(s0, .12):
        return q
    u, m = np.clip((q.T - ta) / (tb - ta), 0, 1), (tm - ta) / (tb - ta)
    h = w / 2 * np.where(u < m, (u / m) ** 1.5, 1 - (np.maximum(u - m, 0) / (1 - m)) ** 2.0) * np.clip(q.W / q.wide, .4, 1)
    x = (q.S - s0 - bend * u * u) * q.W
    e = np.maximum(q.e, .22)
    on = st(.03, .2, h) * (u > 0) * (u < 1)
    q.mix((1 - st(h - e, h + e, np.abs(x))) * on, col or tone(k, '171924', '432587'), al)
    if rim:
        q.mix((1 - st(.18, .18 + 2 * e, np.abs(x * rim - h - .55))) * st(.8, 2.2, h) * on, tone(k, '4C5570', 'B88AFF'), .45 * al)
    return q


def lines(q, k, seed, pitch=24.0, T0=0.0, T1=1.0, al=.9, near=()):
    """房の境目の黒い線。数は少なく、長く、両はしは細って消える。ときどき 2 本が寄りそう。near = 線を通す位置（切れ込みなど）。"""
    r = np.random.default_rng(seed + 900)
    n = max(1, int(round(q.wide / pitch)))
    dark = tone(k, '090A11', '26124F')
    at_ = list(near) + [(i + r.uniform(.3, .7)) / n for i in range(n)]
    used = []
    for s0 in at_:
        if any(abs(s0 - v) * q.wide < pitch * .42 for v in used):
            continue
        used.append(s0)
        ta = T0 - .1 * (T1 - T0) if r.uniform() < .6 else T0 + (T1 - T0) * r.uniform(.05, .35)
        ln = (T1 - T0) * r.uniform(.45, .85)
        wd, lean = r.uniform(.8, 1.35), r.uniform(-.012, .012) / max(T1 - T0, 1e-6)
        if q.hit(s0, .05):
            q.mix(q.thread(s0, wd, ta, ta + ln * r.uniform(.3, .6), ta + ln, lean), dark, al)
            if r.uniform() < .35:
                q.mix(q.thread(s0 + r.choice([-1, 1]) * r.uniform(1.6, 2.6) / q.wide, wd * .6, ta + ln * .15, ta + ln * .5, ta + ln * .8, lean * .6), dark, al * .8)
    return q


def rims(q, k, cut, side=1, glow=1.0, w=.30, root=0.0):
    """切れ込みへ向かって太る線と、となりの刃の下になる側の影（ふちの硬い、葉の半分の形）、刃の先の明るい縁。cut = 切れ込みの上へ伸ばす長さ（T の単位）。"""
    dl, dr = q.s * q.w, (1 - q.s) * q.w
    dark, e = tone(k, '090A11', '26124F'), np.maximum(q.e, .22)
    for d, f in ((dl, q.fl), (dr, q.fr)):                                      # 切れ込みの上: つながったふちの、細って消える線
        on = f < .5
        if on.any() and f.max() > .5:
            tc = q.T[f >= .5].min()                                            # 切れ込みの始まり
            h = .80 * st(tc - cut, tc, q.T) * (q.T < tc + .002)
            q.mix((1 - st(np.maximum(h - q.e, 0), h + q.e, d)) * st(.02, .12, h), dark, .9)
    a, b, fa, fb = (dl, dr, q.fl, q.fr) if side > 0 else (dr, dl, q.fr, q.fl)
    if fb.max() > .5:
        tc = float(q.T[fb >= .5].min())
        far = st(root * .4, root, q.T) if root else 1.0                        # root = 付け根から、影を出し始める長さ
        u = np.clip((q.T - (tc - cut * .8)) / (q.T.max() - tc + cut * .8), 0, 1)
        h = w * float(q.w[q.T >= tc].max()) * np.where(u < .45, (u / .45) ** 1.6, 1 - .75 * (np.maximum(u - .45, 0) / .55) ** 1.5) * np.clip(q.w / q.w.max(), .15, 1)
        q.mix((1 - st(h - e, h + e, b)) * st(.05, .3, h) * far, tone(k, '171924', '432587'), .80)
        q.mix((1 - st(.16, .16 + 2 * e, np.abs(b - h - .5))) * st(1.0, 2.4, h) * far, tone(k, '4C5570', 'B88AFF'), .34 * glow)
    h = np.minimum(.60, q.w * .06)
    q.mix((1 - st(h - q.e, h + q.e, np.abs(a - .55 - h))) * st(0, .25, fa) * st(.35, .70, q.t), tone(k, '5D688F', 'CDA2FF'), .55 * glow)
    return q


def parts(q, seed, pitch, x):
    """束ごとの段差。並び x（度）を不ぞろいの束に分けて、束ごとに −1〜1 の値を返す（つやの帯を、束ごとに上下へずらす）。"""
    r = np.random.default_rng(seed)
    n = int(360 / pitch) + 2
    e = np.cumsum(r.uniform(.45, 1.55, n)) * pitch - 185
    v = r.uniform(-1, 1, n + 1)
    return v[np.searchsorted(e, x)]


def band(q, x, d, seed, x0, x1, cell, deep, cusp, thin, al=1.0, hi=1.0, win=None, nodes=None):
    """つやの帯を描く。中は、弧のつなぎ目ほど暗く青く、真ん中ほど明るい。"""
    f, c = garland(x, d, np.random.default_rng(seed), x0, x1, cell, deep, cusp, thin, win, nodes)
    q.mix(f, BAND, .94 * al)
    q.mix(c, CORE, np.minimum(1.05 * al * hi, 1))
    return q


BLADE_DIM = (.10, .00, .15, .04, .12, .20, .02, .14, .04, .14)                       # 背中の大きな面の刃を、何割暗くするか


def main():
    c = Canvas(2048, '2B2C40')
    flat = np.zeros((c.w, c.w, 1), np.float32)                                 # 明るい色と影の色を同じにする所（首の横の内側の髪。影の境目が、ぎざぎざに見えないように）
    # ---- 前髪: 先だけ紫 ----
    for m in HR.bangs():
        q = Sheet(c, m)
        el, th = elevation(q.p)
        sweep, lock = m.parent == 0, m.parent == 1
        k = np.zeros(q.t.shape, np.float32) if lock or m.parent >= 3 else st(.60, .97, q.T) * (.50 + .50 * st(.10, .50, q.S))
        fade(q, k)
        q.mix(st(38, 66, el), CROWN, .75)
        if sweep:
            tones(q, k, 11, 26, .45)
            band(q, th, el - ring_at(th), 77, 0, 1, 1, 0, 5.5, 8.5, nodes=FRONT)
        elif lock:                                                             # 横の房の下へもぐる短い毛は、暗く沈める
            q.mix(st(.16, .52, q.T), DEEP, .80)
        if sweep:
            lines(q, k, 31, 60, .10, 1, near=(.915, .585, .41))
            leaf(q, k, .50, 5.5, .42, .74, .98, .04), leaf(q, k, .84, 5.0, .46, .76, .98, -.03)
        elif lock:
            for s0, a_, b_ in ((.34, .16, .62), (.66, .12, .80), (.50, .40, .90)):
                q.mix(q.thread(s0, 1.3, a_, (a_ + b_) / 2, b_), '07070D', .95)
            q.mix(q.thread(.82, 3.4, .30, .52, .72), '4A3F86', .8)
        rims(q, k, .22, side=-1 if sweep else 1).put()
    # ---- 横の房 ----
    for m in HR.sides():
        q = Sheet(c, m)
        el, th = elevation(q.p)
        k = st(.56, .96, q.T)
        fade(q, k)
        q.mix(st(38, 66, el), CROWN, .75)
        tones(q, k, 51 + m.parent, 26, .45)
        band(q, th, np.where(q.T < .5, el - ring_at(th), -99), 77, 0, 1, 1, 0, 5.5, 8.5, hi=.85, win=patch(th), nodes=FRONT)
        near = (.30, .58) if m.parent == 0 else (.42, .72)
        lines(q, k, 61 + m.parent, 90, .16, 1, near=near)
        for s0, w, ta, tm, tb, bd in ((near[0] + .10, 5.0, .22, .50, .74, .05), (near[1] + .06, 4.5, .50, .72, .93, -.04)):
            leaf(q, k, s0, w, ta, tm, tb, bd, rim=1 if m.parent == 0 else -1)
        rims(q, k, .20, side=1 if m.parent == 0 else -1).put()
    # ---- 土台 ----
    b = HR.hair_base()
    q = Sheet(c, b, pad=0)
    fade(q, np.zeros(q.t.shape))
    q.mix(st(38, 66, elevation(q.p)[0]), CROWN, .6)
    rng = np.random.default_rng(23)
    for i in range(18):                                                        # 分け目から放射に流れる房の境目
        q.mix(q.thread((i + rng.uniform(.2, .8)) / 18, rng.uniform(.6, 1.2), -.2, rng.uniform(.05, .5), 1.3), '0D0E16', .5)
    _, th = elevation(q.p)
    nape = st(1.475, 1.425, q.p[..., 2]) * st(70, 100, np.abs(th))
    q.mix(nape, INNER_D, .97)                   # 耳の後ろから首すじは、内側の髪と同じ青（首の両わきに見える。筋を見せない）
    q.put()
    flat[q.box[0]:q.box[1], q.box[2]:q.box[3], 0] = nape
    # ---- 長い後ろ髪 ----
    for m in HR.backs():
        q = Sheet(c, m)
        z = HR.to_world(q.p, False)[..., 2].astype(np.float32)
        el, th = elevation(q.p)
        g0, g1 = float(q.T.min()), float(q.T.max())
        if m.dark == 2:                                                        # 首の後ろの、青みの暗い内側の層
            k = st(1.12, .92, z) * .80
            fade(q, k)
            q.mix(1 - k, INNER, .94)                                           # 立ち絵: あごのすぐ横から、青い面と暗い縦の帯が交互に並ぶ
            q.mix(st(1.360, 1.398, z), INNER_D, .95)                            # 土台の下のふちで、色が急に変わって見えないように
            r = np.random.default_rng(71)
            for i in range(9):                                                 # 幅の広い、暗い縞
                leaf(q, k * .0, (i + r.uniform(.3, .7)) / 9, r.uniform(9, 17), HR.long(1.52), HR.long(r.uniform(1.30, 1.38)), HR.long(r.uniform(.96, 1.06)), r.uniform(-.03, .03), .8, 0, INNER_D)
            lines(q, k, 71, 34, HR.long(1.42), HR.long(.95), .8)
            rims(q, k, .10, glow=.3).put()
            flat[q.box[0]:q.box[1], q.box[2]:q.box[3], 0] = st(1.08, 1.20, z)
            continue
        k = st(1.135, .905, z) * (.90 if m.dark else .98)                          # 立ち絵: 高さ 1.07 m から紫、0.95 m であざやか
        fade(q, k)
        if m.parent >= 20:                                                     # 左右へ流れて巻く束
            k = st(1.15, .915, z)
            fade(q, k)
            tones(q, k, 200 + m.parent, 14)
            lines(q, k, 300 + m.parent, 5, 0, 1)
            leaf(q, k, .68, 8.0, .10, .55, .97, .05, rim=-1)
            rims(q, k, .2, side=1).put()
            flat[q.box[0]:q.box[1], q.box[2]:q.box[3], 0] = .60 * k                   # 正面からは裏側だけが見えるので、影でも紫をあざやかに残す（立ち絵）
            continue
        q.mix(st(38, 66, el) * (q.T < HR.ROOT * 1.05), CROWN, .75)
        q.mix(st(.30, 1.0, np.cos(np.radians(th * 1.0 - 205)) ** 2) * st(1.42, 1.20, z) * (1 - k), '363C55', .45)      # 背中の面の、広くなだらかな明るさ
        q.mix(np.maximum(st(118, 84, np.mod(th, 360)), st(242, 276, np.mod(th, 360))) * st(1.50, 1.40, z) * (1 - k), EDGE, .42)     # 左右のふちは、青みの明るい縁
        tones(q, k, 80 + m.dark + (m.parent if m.parent > 1 else 0), 44, .55)
        x = np.mod(th, 360)
        if not m.dark:
            d = np.where(q.T < HR.ROOT * 1.05, el - ring_at(th), -99)
            side = np.abs(x - 180) > 60
            band(q, (x + 180) % 360 - 180, np.where(side, d, -99), 77, 0, 1, 1, 0, 5.5, 8.5, .94, .70, win=patch(th), nodes=FRONT)                                  # 横の房から続く、後ろへ上がるくさび
            band(q, x, np.where(side, -99, d + .6 * parts(q, 6, 16, x - 180)), 78, 48, 312, 24.0, 15.0, 8.0, 13.0, .90, .55, win=patch(th))                       # 後ろの真ん中のかたまり
            band(q, x, (z - 1.135 + .016 * np.cos(np.radians(x - 180) * 2)) * 100, 79, 0, 1, 1, 0, 2.6, 3.0, .74, .30, win=low(x), nodes=LOW)     # 背中の下の 2 本目。ひと続きにせず、5 つのかたまりに分ける
        if m.parent == 0:                                                      # 背中の大きな面: 切れ込みへつながる線と、上から下りる葉の形の影
            cut = [HR.cut_at(j) for j in range(1, len(HR._WAVE) + 1)]
            r = np.random.default_rng(29)
            for s0, g in cut:                                                  # 切れ込みの上へ、長さの違う線が 1 本ずつ続く
                ta = max(g - r.uniform(.20, .46), .24)
                q.mix(q.thread(s0, r.uniform(.9, 1.5), ta, g - .03, g + .06), tone(k, '090A11', '26124F'), .9)
            for s0, a_, b_ in ((.405, .05, .30), (.422, .08, .26), (.560, .04, .40)):     # 頭の後ろ: つやの帯を切る、細い線
                q.mix(q.thread(s0, 1.1, a_, (a_ + b_) / 2, b_), tone(k, '090A11', '26124F'), .85)
            r = np.random.default_rng(17)
            for j, (s0, g) in enumerate(cut):
                leaf(q, k, s0 + .006 * (-1) ** j, r.uniform(8, 15), g - r.uniform(.26, .40), g - .02, g + r.uniform(.05, .12), r.uniform(-.012, .012), .72, -1 if s0 < .5 else 1)
            c_, h_ = 180 + 3.5 * st(1.24, 1.41, z), 12.5 * np.clip((z - 1.235) / .175, 0, 1)               # 背中の真ん中の、上から下りて細くとがる濃い面（動画の背中のコマ）
            q.mix((1 - st(h_ - .5, h_ + .5, np.abs(x - c_))) * st(1.235, 1.25, z) * st(1.50, 1.34, z), '14151E', .60)
            for s0, w, z0, z1, z2 in ((.515, 15, 1.44, 1.24, 1.08), (.30, 11, 1.40, 1.16, .98), (.71, 12, 1.42, 1.20, 1.00)):       # 動画の背中のコマの、上から下りる濃い影
                leaf(q, k, s0, w, HR.long(z0), HR.long(z1), HR.long(z2), .010, 1.0, 1)
        else:
            lines(q, k, 90 + m.dark + (m.parent if m.parent > 1 else 0), 18 if m.parent < 2 else 6, .02, HR.long(.90))
        if m.dark:
            q.mix(st(.98, 1.24, z), DEEP, .72)
            q.a *= .86
        elif m.parent == 0:                                                    # 刃ごとに、切れ込みから先の明るさを変える（同じ明るさが並ぶと、毛先が 1 枚の布に見える）
            q.a *= 1 - (.07 + BLADE_DIM[m.order % len(BLADE_DIM)] * st(1.00, .86, z))[..., None] * st(1.10, .95, z)[..., None]
        rims(q, k, .22, side=-1, glow=.55 if m.dark else 1.0, root=.34 if m.parent == 0 else 0).put()
        flat[q.box[0]:q.box[1], q.box[2]:q.box[3], 0] = .35 * k
    c.save(OUT + '/T_ST_Hair_BaseColor.png')
    im = c.image()
    # 影の色: つやの帯は弱く残し、全体を青みのある暗い色へ
    vivid = np.clip((im.max(2, keepdims=True) - im.min(2, keepdims=True) - .25) / .35, 0, 1)
    sh = im * (np.array([.76, .77, .84], np.float32) * (1 - vivid) + np.array([.70, .62, .82], np.float32) * vivid) + np.array([.003, .003, .010], np.float32)
    flat = flat.reshape(c.n, c.SS, c.n, c.SS, 1).mean((1, 3))
    sh = sh * (1 - flat) + im * flat
    c.a = np.repeat(np.repeat(sh, c.SS, 0), c.SS, 1).astype(np.float32)
    c.save(OUT + '/T_ST_Hair_ShadeColor.png')


main()
