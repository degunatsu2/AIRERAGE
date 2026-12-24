"""髪の絵。どの房も、毛の流れに沿う細い筋と光の筋で描く。

前髪と横の房は 1 本ずつ縦の帯（hair.strips）に描く。立ち絵で読んだ線（画素の位置）は、通っている房の帯の上へ写す。
"""
import sys
import numpy as np
from srkit import *
from canvas import Canvas, rgb
import hair as HR

OUT = sys.argv[1] if len(sys.argv) > 1 else 'textures'
HI, HI2, LINE, DEEP = 'B28C7E', 'F0D3C0', '1D181C', '262127'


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
SIDE_LINES = [
    ([(533, 190), (531, 230), (531, 270), (533, 310), (540, 345), (556, 372), (580, 390)], [1, 1.8, 2, 2, 1.8, 1.6, .8]),
    ([(543, 190), (541, 230), (542, 270), (546, 310), (554, 344), (570, 370), (590, 384)], [1, 1.4, 1.6, 1.4, 1.4, 1.2, .8]),
    ([(526, 210), (524, 250), (522, 290), (522, 325), (530, 355), (544, 378)], [.8, 1.6, 1.8, 1.8, 1.4, .8]),
    ([(549, 260), (552, 300), (558, 330), (570, 356)], [.6, 1.4, 1.4, .6]),
    ([(505, 185), (492, 212), (482, 236), (477, 256)], [.8, 1.6, 1.6, .8]), ([(524, 190), (510, 218), (503, 250), (501, 285)], [.8, 1.8, 1.8, .8]),
    ([(724, 215), (727, 250), (735, 285), (742, 315), (742, 340)], [.8, 1.6, 1.8, 1.6, .8]), ([(733, 205), (736, 245), (744, 285), (748, 318)], [.8, 1.4, 1.4, .6]),
    ([(745, 220), (751, 260), (757, 300), (759, 340), (760, 370)], [.8, 1.8, 1.8, 1.6, .8]), ([(755, 250), (763, 290), (771, 325), (775, 360), (772, 390)], [.8, 1.8, 1.8, 1.6, .8]),
    ([(766, 280), (777, 316), (787, 346)], [.6, 1.6, .8]), ([(765, 195), (774, 230), (775, 262)], [.6, 1.4, .6]),
]


def lock_paint(c, k, rng, ring=True):
    """房 1 本: ふちを沈ませて丸みを出し、毛の流れに沿う細い筋と、光の筋を重ねる。"""
    A = k.k
    W = k.w.max()
    u0, v0, u1, v1 = k.uv
    e = .0016
    c.grad(c.poly([(u0 - e, v0 - .004), (u1 + e, v0 - .004), (u1 + e, v1 + .003), (u0 - e, v1 + .003)]), '3D3335', '5A463C', (u0, v1 - .25 * (v1 - v0)), (u0, v0))
    t = np.linspace(-.01, 1.01, 12)
    for s, al in ((.0, .75), (1.0, .85)):                                   # 房のふち: 奥へ回り込む影
        c.stroke(k.at(t, s), max(W * .22, 2.0) * A, DEEP, al, taper=(1, 1), blur=W * .055 * A)
    c.stroke(k.at(t, .44), W * .30 * A, '6E554B', .34, taper=(1, .3), blur=W * .08 * A)          # 房の背: ほのかに明るい
    n = max(3, int(W / 3.0))
    for i in range(n):                                                     # 細い筋（暗い毛と、少しの明るい毛）
        s = (i + .5) / n * .84 + .08 + rng.uniform(-.03, .03)
        a = rng.uniform(.02, .55)
        u = np.linspace(a, min(1, a + rng.uniform(.25, .60)), 9)
        dark = i % 3 != 1
        c.stroke(k.at(u, s + .02 * np.sin(u * 5 + i)), np.array([.1, .8, 1, .7, .1]) * (rng.uniform(.6, 1.3) if dark else .8) * A, '2B2225' if dark else '7A5F55', rng.uniform(.22, .46) if dark else rng.uniform(.16, .32), taper=(.1, .1), blur=.3)
    if not ring:
        return
    d = k.mid[:, 1] - np.interp(k.mid[:, 0], RING[:, 0], RING[:, 1])         # 光の輪と交わる所
    j = np.nonzero(np.diff(np.sign(d)))[0]
    if len(j):
        light(c, k.at, k.t[j[0]], 14.5 / k.len, k.w[j[0]], W, A, rng)


def light(c, at_, t0, h, w, W, A, rng, lo=.07, hi=.93, alpha=.90):
    """光の筋: やわらかいにじみの上に、上はぼけて下は毛先のようにとがる筋を並べる。筋の長さは 2〜4 本ごとに長短をつける。"""
    c.stroke(at_(np.linspace(t0 - h, t0 + h, 9), .5), np.array([.1, .7, 1, .7, .1]) * W * .86 * A, HI, .30, taper=(.1, .1), blur=2.6 * A)
    m = max(3, int(W / 2.9))
    g = rng.uniform(0, 6)
    for i in range(m):
        s = lo + (hi - lo) * (i + .5) / m
        e = (1 - .50 * abs(2 * s - 1) ** 1.5) * (.80 + .34 * np.sin(i * 2.1 + g))
        up, dn = h * e * rng.uniform(.55, .85), h * e * rng.uniform(1.0, 1.45)
        u = np.linspace(max(0, t0 - up), t0 + dn, 11)
        c.stroke(at_(u, s + .010 * np.sin(u * 30 + i)), np.array([.05, .75, 1.2, 1.15, .75, .35, .04]) * W * (hi - lo) / m * 1.02 * A, HI if i % 3 else 'C9A595', alpha * rng.uniform(.72, 1), taper=(.05, .05), blur=.45)


def sheen(c, X, Y, t, h, n, rng, wpx, color, alpha=.85, lo=.10, hi=.90):
    """縦の列（土台・ポニーテール）の光の筋。X(0〜1 の横) と Y(根元からの割合) は UV への式。"""
    light(c, lambda u, s: np.stack(np.broadcast_arrays(X(np.asarray(s)), Y(np.asarray(u))), -1), t, h, wpx, n * 2.9, wpx / (n * 2.9), rng, lo, hi, alpha)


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
    for k in bangs:
        lock_paint(c, k, rng)
    for q, w in ARCS:                                              # 立ち絵の、生え際をなぞる明るい線
        trace(bangs, q, w, HI, .50, 1.6, 1.2)
        trace(bangs, q, w, HI2, .85, .8, .25)
    for q, w in LINES:
        trace(bangs, q, w, LINE, .62, .62, .12)
    for k in sides:
        lock_paint(c, k, rng, ring=False)
        s0, t0 = rng.uniform(.25, .45), rng.uniform(.34, .46)              # 垂れる房の、ほのかな縦のつや
        c.stroke(k.at(np.linspace(t0 - .16, t0 + .20, 7), s0), np.array([.1, 1, .8, .1]) * k.w.max() * .20 * k.k, HI, .42, taper=(.1, .1), blur=.8 * k.k)
        c.stroke(k.at(np.linspace(t0 - .10, t0 + .15, 7), s0), np.array([.1, 1, .7, .1]) * 1.3 * k.k, 'C9A595', .60, taper=(.1, .1), blur=.4)
    for q, w in SIDE_LINES:
        trace(sides, q, w, LINE, .60, .60, .12)
    # ---- 土台: 生え際（下）から結び目（上）へ ----
    rng = np.random.default_rng(11)
    U = lambda a: .005 + (a + 1) / 2 * .49
    V = lambda t: .005 + .33 * (1 - t)
    c.grad(c.poly([(0, 0), (.4985, 0), (.4985, .3385), (0, .3385)]), '3A3033', '493C3B', (.2, V(0)), (.2, V(.7)))
    # 襟足と耳の後ろは暗く
    for sg in (-1, 1):
        c.fill([(U(sg * 1), V(.0)), (U(sg * .5), V(.0)), (U(sg * .52), V(.22)), (U(sg * .7), V(.42)), (U(sg * 1), V(.48))], '2A2430', .85, False, 10)
    cuts = [-1, -.90, -.79, -.685, -.60, -.515, -.43, -.35, -.27, -.185, -.09, .015, .10, .19, .275, .36, .445, .53, .615, .70, .80, .905, 1]
    for k, a in enumerate(cuts):
        c.stroke([(U(a), V(.03)), (U(a) + .0006, V(.35)), (U(a), V(.7)), (U(a), V(1))], [3, 5.5, 4.5, 3], LINE, .9, taper=(.2, .5))
        if k + 1 < len(cuts):
            b = cuts[k + 1]
            for j in range(3):
                q = a + (b - a) * (.2 + .3 * j + rng.uniform(-.06, .06))
                t0 = rng.uniform(.02, .45)
                t1 = min(1, t0 + rng.uniform(.3, .6))
                c.stroke([(U(q), V(t0)), (U(q + rng.uniform(-.006, .006)), V((t0 + t1) / 2)), (U(q), V(t1))], [1, rng.uniform(1.6, 3), 1], LINE, rng.uniform(.55, .9), taper=(.05, .05))
            # 光の筋
            w = b - a
            t = .50 + .035 * np.sin(k * 1.7)
            if .10 < abs((a + b) / 2) < .80:
                sheen(c, lambda f: U(a + w * f), V, t, .085, max(5, int(w * 60)), rng, w / 2 * .49 * 2048, HI, .80)
    # ---- 結び目の輪（青緑のゴム。動画だけの形なので仮設定） ----
    c.put(c.poly([(.60, 0), (1, 0), (1, .075), (.60, .075)]), '15CDBE')
    c.put(c.poly([(.60, 0), (1, 0), (1, .030), (.60, .030)]), '0797A0')
    # 襟足の毛先
    c.grad(c.poly([(.515, 0), (.565, 0), (.565, .34), (.515, .34)]), '2A2430', '2F272C', (.54, 0), (.54, .33))
    # ---- ポニーテール: 房ごとの縦の列 ----
    for i in range(12):
        x0, x1 = .52 + .04 * i, .52 + .04 * i + .037
        dark = i in (5, 6, 7)
        X = lambda f: x0 + (x1 - x0) * f
        Y = lambda t: .995 - .645 * t                          # hair.sweep の v（根元 = 上）
        box = c.poly([(x0 - .0014, 1), (x1 + .0014, 1), (x1 + .0014, .347), (x0 - .0014, .347)])
        if dark:
            c.grad(box, '231F29', '2E3B54', (x0, Y(.12)), (x0, Y(.55)))
        else:
            c.grad(box, '41373A', '4E3E3B', (x0, Y(.2)), (x0, Y(.9)))
            c.fill([(X(.0), Y(.62)), (X(.16), Y(.72)), (X(.24), Y(.9)), (X(.3), Y(1)), (X(0), Y(1))], '2F3447', .8, False, 3)
        for j in range(4):
            f = .14 + .25 * j + rng.uniform(-.05, .05)
            t0, t1 = rng.uniform(.02, .3), rng.uniform(.62, 1)
            c.stroke([(X(f), Y(t0)), (X(f + rng.uniform(-.04, .04)), Y((t0 + t1) / 2)), (X(.5 + (f - .5) * .7), Y(t1))], [1.4, rng.uniform(2.0, 3.6), 1.4], '14141E' if dark else LINE, .85, taper=(.1, .05))
        if dark:
            c.fill([(X(.55), Y(.2)), (X(.75), Y(.42)), (X(.7), Y(.66)), (X(.6), Y(.45))], '1D1B28', .8, True, 3)
            continue
        # 外側（u の小さい側）のふちの光と、上の光の筋
        c.stroke([(X(.05), Y(.04)), (X(.07), Y(.22)), (X(.04), Y(.44))], [2, 13, 2], HI2 if i in (0, 1, 4, 9, 10, 11) else HI, .85, taper=(.05, .05), blur=1.6)
        t = .26 + .05 * (i % 3)
        sheen(c, X, Y, t, .075, 9, rng, (x1 - x0) * 2048, HI, .85, .18, .90)
        c.stroke([(X(.12), Y(.60)), (X(.20), Y(.74)), (X(.34), Y(.92))], [1, 5, 1], HI, .55, taper=(0, 0), blur=1.2)
        c.stroke([(X(.55), Y(.55)), (X(.58), Y(.70)), (X(.55), Y(.86))], [1, 4, 1], HI, .35, taper=(0, 0), blur=1.4)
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
