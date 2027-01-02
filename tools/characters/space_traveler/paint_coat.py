"""白いコートと、付属（裏地・衿・折り返し・腕の帯・ポケットのふた）のテクスチャ。

白い布の影は、大きくて平らな多角形を少しだけ置く。片側の境目だけをくっきりさせ、反対の側へ薄く溶かす（docs/30 の 3 章。
HoYoverse・NTE の大人の女性の白い服は、どれもこの描き方。細い影をたくさん描くと、布が紙くずに見える）。
部品のふちには黒い線、その内側に細いステッチの線。縫い目は細い濃い線で、線のそばに小さな影を付ける。
位置は、体の前・後ろ・袖・すそを、それぞれ広げた平らな面（メートル）で書く。
"""
import cv2
import numpy as np
from srkit import *
from bake import Bake
from cloth import Art, Sheet, band, FAST

BASE = ('F8F8FD', 'D2D7EC')             # 地の色（光・影）
MID = ('DADFF2', 'BBC3E1')              # 平らな影
DARK = ('B9C2E4', '9AA4CF')             # 影の中の影
DEEP = ('959FCD', '747EB4')             # 縫い目の奥
LINE = ('25273C', '1B1C2E')             # ふちと縫い目の線
STITCH = ('97A1C4', '7882AC')           # ステッチの線
VIOLET = ('B98BFF', '8E62E0')           # 光の形のふち（立ち絵の、すその白い形のふち）
GREY = ('6A6C7E', '4C4E64')
GREYL = ('A9ABBA', '777A90')
PURP = ('5A17E0', '3D0FAA')
PURPL = ('8E33FF', '5F20C8')


class Facets:
    """広げた平らな面に置く、多角形の影と光。面は (x0, y0)〜(x1, y1) m、scale = 1 m あたりの画素。"""

    def __init__(self, x0, y0, x1, y1, scale=2600):
        self.A = Art(x0, y0, x1, y1, scale)
        self.m = {k: np.zeros((self.A.h, self.A.w), np.float32) for k in ('mid', 'dark', 'lite', 'rim', 'line', 'thin')}
        gy, gx = np.mgrid[0:self.A.h, 0:self.A.w].astype(np.float32)
        self.x, self.y = gx / scale + x0, gy / scale + y0

    def _add(self, k, m):
        self.m[k] = np.maximum(self.m[k], m)

    def poly(self, kind, pts, k=1.0, fade=None, smooth=False, soft=.0006, rim=0.0):
        """多角形。fade = (濃い点, 消える点)。soft = ふちのぼけ（m）。rim = 光の形のふちに付ける紫の線の幅。"""
        g = self.A.blur(self.A.polys([pts], smooth), soft * 2) / 255.0
        if fade is not None:
            a, b = np.array(fade[0], float), np.array(fade[1], float)
            d = b - a
            t = ((self.x - a[0]) * d[0] + (self.y - a[1]) * d[1]) / (d @ d)
            g = g * (1 - smoothstep(0, 1, t))
        if kind == 'lite':                                     # 光の形は、影を切り取る
            for q in ('mid', 'dark'):
                self.m[q] *= 1 - g * k
        self._add(kind, g.astype(np.float32) * k)
        if rim:
            q = np.asarray(pts + pts[:1], float)
            e = self.A.lines([q], rim, smooth) / 255.0
            self._add('rim', (e * (g > 0 if fade is None else np.clip(g * 1.4, 0, 1))).astype(np.float32) * k)

    def crease(self, pts, w, kind='line', k=1.0):
        """先が細くなる線（折り目の線）。"""
        c = spline(np.asarray(pts, float), 24) if len(pts) > 2 else np.linspace(pts[0], pts[1], 12)
        t = np.linspace(0, 1, len(c))
        d = unit(np.gradient(c, axis=0))
        n = np.stack([-d[:, 1], d[:, 0]], 1) * (w / 2 * np.sin(np.pi * np.clip(t * .88 + .10, 0, 1)) ** .7)[:, None]
        self._add(kind, self.A.polys([np.vstack([c + n, (c - n)[::-1]])]).astype(np.float32) / 255 * k)

    def read(self, x, y):
        return {k: self.A.read(v * 255, x, y) for k, v in self.m.items()}


def mix(a, b, t):
    return tuple(''.join(f'{int(round(int(p[i:i + 2], 16) * (1 - t) + int(q[i:i + 2], 16) * t)):02X}' for i in (0, 2, 4)) for p, q in zip(a, b))


# ---------------------------------------------------------------- しわの置き場所

def body_facets(F, mir, half):
    """体の半分。x = 前の開きからの長さ、y = −高さ。0 = 本人の左、1 = 右。"""
    z = lambda ps: [(a, -h) for a, h in ps]
    o = .0035 if mir else 0
    # 胸の下: 光が上から当たるので、胸より下は広くうすい影。境目は、わきから前の開きへ下がる 1 本の折れ線
    F.poly('mid', z([(-.01, 1.118), (.030, 1.136), (.062, 1.126), (.090, 1.158), (.116, 1.190), (.150, 1.178), (.168, 1.120), (.160, 1.050), (.100, 1.040), (.040, 1.050), (-.01, 1.056)]), .72, ((.06, -1.145), (.06, -1.040)))
    # わきから胸へ走るしわ
    F.poly('mid', z([(.128, 1.216), (.094, 1.202), (.066, 1.176), (.088, 1.182), (.118, 1.196)]), 1.0, ((.126, -1.208), (.064, -1.176)))
    F.poly('mid', z([(.130, 1.204), (.104, 1.172), (.090, 1.140), (.112, 1.160), (.136, 1.190)]), 1.0, ((.132, -1.198), (.090, -1.140)))
    F.poly('dark', z([(.1305, 1.2115), (.108, 1.2005), (.090, 1.1865), (.110, 1.1950), (.129, 1.2035)]), .85, ((.130, -1.208), (.092, -1.187)))
    # わきの下の奥
    F.poly('mid', z([(.128, 1.200), (.150, 1.192), (.176, 1.192), (.196, 1.200), (.184, 1.120), (.172, 1.060), (.158, 1.090), (.140, 1.150)]), .95, ((.160, -1.196), (.166, -1.060)))
    F.poly('dark', z([(.136, 1.200), (.162, 1.186), (.188, 1.200), (.172, 1.150), (.160, 1.120), (.148, 1.158)]), .90, ((.162, -1.196), (.162, -1.122)))
    # 腰: 留めボタンと腰のくびれへ集まる、くさび形の影
    F.poly('mid', z([(.014 + o, 1.099), (.052, 1.116), (.096, 1.122), (.070, 1.104), (.040, 1.094)]), .95, ((.016, -1.100), (.096, -1.120)))
    F.poly('mid', z([(.014 + o, 1.093), (.046, 1.078), (.082, 1.050), (.060, 1.052), (.032, 1.068)]), .95, ((.016, -1.092), (.078, -1.052)))
    F.poly('mid', z([(.1060, 1.1020), (.140, 1.0985), (.182, 1.0880), (.146, 1.0900), (.1062, 1.0880)]), .90, ((.118, -1.094), (.180, -1.089)))
    F.poly('mid', z([(.104, 1.070), (.126, 1.040), (.150, 1.000), (.126, 1.016), (.108, 1.040)]), .85, ((.106, -1.066), (.146, -1.004)))
    # 腰から下: 前の短い先へ落ちる広い面
    F.poly('mid', z([(.030, 1.052), (.048, 1.000), (.050, .940), (.030, .900), (.020, .960), (.022, 1.010)]), .55, ((.040, -1.040), (.030, -.905)))
    # 背中: 肩甲骨の間の縦の面と、腰へ絞る 2 本
    h = half
    F.poly('mid', z([(h - .016, 1.290), (h - .050, 1.262), (h - .062, 1.190), (h - .046, 1.120), (h - .030, 1.170), (h - .022, 1.240)]), .62, ((h - .052, -1.24), (h - .018, -1.20)))
    F.poly('mid', z([(.212, 1.214), (.236, 1.170), (.262, 1.110), (.300, 1.084), (.262, 1.090), (.226, 1.130)]), .90, ((.214, -1.205), (.298, -1.086)))
    F.poly('mid', z([(.196, 1.130), (.222, 1.092), (.262, 1.062), (.318, 1.056), (.262, 1.046), (.216, 1.068)]), .90, ((.200, -1.120), (.316, -1.056)))
    F.poly('dark', z([(.206, 1.116), (.230, 1.086), (.262, 1.064), (.232, 1.074)]), .75, ((.208, -1.112), (.262, -1.064)))
    F.poly('mid', z([(.236, 1.040), (.262, .990), (.276, .920), (.252, .940), (.236, .990)]), .70, ((.244, -1.030), (.264, -.925)))
    # 肩: 袖ぐりのきわの縦の影
    F.poly('mid', z([(.112, 1.300), (.126, 1.262), (.128, 1.214), (.112, 1.232), (.106, 1.268)]), .62, ((.127, -1.25), (.104, -1.26)))
    F.poly('mid', z([(.214, 1.300), (.204, 1.262), (.202, 1.214), (.222, 1.232), (.226, 1.268)]), .62, ((.204, -1.25), (.228, -1.26)))


def sleeve_facets(F, mir):
    """袖。x = 周りの割合（0 = 外、.25 = 前、.5 = 内、.75 = 後ろ）× .24、y = 肩からの長さ。"""
    e = .006 if mir else 0
    W = .24
    p = lambda ps: [(a * W, b) for a, b in ps]
    for dx in (-W, 0, W):                                                    # 継ぎ目（外 = 0）をまたぐ形のために、両どなりにも同じものを置く
        q = lambda ps, dx=dx: [(x + dx, y) for x, y in p(ps)]
        f = lambda a, b, dx=dx: ((a[0] * W + dx, a[1]), (b[0] * W + dx, b[1]))
        # 袖山: 袖ぐりから下りる縦の面
        F.poly('mid', q([(.12, .020), (.20, .040), (.27, .085), (.22, .088), (.15, .066)]), .72, f((.14, .030), (.26, .088)))
        F.poly('mid', q([(.88, .020), (.80, .040), (.72, .085), (.78, .088), (.85, .066)]), .72, f((.86, .030), (.74, .088)))
        # 腕の帯のすぐ下の、大きなぎざぎざの影（帯で布が寄る）
        F.poly('mid', q([(-.04, .126), (.030, .146), (.085, .136), (.170, .178 + e), (.235, .142), (.330, .190), (.400, .150), (.60, .150), (.690, .186 - e), (.760, .140), (.860, .166), (.930, .136), (.96, .126)]), .90)
        # 内側（体に向く側）は、ずっと影
        F.poly('mid', q([(.40, .130), (.435, .190), (.415, .250), (.440, .320), (.420, .440), (.60, .440), (.575, .320), (.610, .250), (.580, .190), (.61, .130)]), .85, soft=.0012)
        F.poly('dark', q([(.455, .130), (.475, .170), (.500, .206), (.530, .172), (.555, .130)]), .70, f((.50, .130), (.50, .206)))
        # ひじ: 曲げる所へ集まる、大きなくさび（前に 2 つ、後ろに 2 つ）
        F.poly('mid', q([(.455, .2120), (.320, .1960), (.130, .1700 + e), (.250, .2080), (.400, .2270)]), 1.0, f((.42, .214), (.14, .174)))
        F.poly('mid', q([(.450, .2290), (.340, .2560), (.170, .2900), (.090, .2960), (.240, .2580), (.370, .2340)]), 1.0, f((.43, .234), (.10, .295)))
        F.poly('dark', q([(.452, .2165), (.330, .2105), (.215, .1985), (.330, .2165), (.440, .2225)]), .62, f((.43, .218), (.22, .200)))
        F.poly('mid', q([(.560, .2120), (.690, .2070), (.880 - e, .1850), (.770, .2170), (.620, .2290)]), 1.0, f((.58, .216), (.87, .188)))
        F.poly('mid', q([(.565, .2310), (.660, .2640), (.800, .3000), (.900, .3080), (.750, .2640), (.640, .2370)]), 1.0, f((.58, .238), (.89, .306)))
        F.poly('dark', q([(.560, .2175), (.680, .2150), (.780, .2050), (.680, .2205), (.575, .2240)]), .58, f((.58, .219), (.77, .207)))
        # ひじの外から前腕へ流れる、細長い光
        F.poly('lite', q([(-.050, .1920), (.040, .2040), (.072, .2460), (.050, .3080), (.014, .3560), (-.012, .2860), (-.034, .2340)]), .9, f((.02, .240), (.02, .350)))
        # 前腕: 袖口へ向かう長い面
        F.poly('mid', q([(.10, .300), (.24, .318), (.30, .380), (.27, .440), (.15, .440), (.19, .370)]), .62, f((.28, .400), (.10, .350)))
        F.poly('mid', q([(.90, .306), (.78, .322), (.70, .380), (.72, .440), (.84, .440), (.82, .370)]), .62, f((.72, .400), (.90, .350)))


def skirt_facets(F, mir):
    """すそ。x = 前の切り替えからの割合 × .52（.5 が横の切り替え）、y = 下への割合 × .72。大きな面を 3 つと、先のとがった光の形。"""
    p = lambda ps: [(a * .52, b * .72) for a, b in ps]
    f = lambda a, b: ((a[0] * .52, a[1] * .72), (b[0] * .52, b[1] * .72))
    e = .012 if mir else 0
    # 腰から前のふちへ、ななめに落ちる面。下のななめの境目だけがくっきり
    F.poly('mid', p([(.355 + e, -.03), (.300 + e, .16), (.180, .42), (.050, .640), (.040, .30), (.075, -.03)]), 1.0, f((.215, .36), (.060, .12)))
    F.poly('dark', p([(.318 + e, .100), (.270 + e, .215), (.170, .425), (.075, .595), (.150, .380), (.250, .190)]), .55, f((.20, .37), (.15, .30)))
    # 横から後ろへ開く、広い面
    F.poly('mid', p([(.400, .02), (.392 + e, .34), (.330, .62), (.262, 1.02), (.470, 1.02), (.500, .60), (.470, .22)]), .80, f((.37, .5), (.52, .54)))
    F.poly('mid', p([(.560, -.03), (.620, .20), (.735 - e, .40), (.700, .18), (.665, -.03)]), .80, f((.60, .08), (.73, .36)))
    # 後ろ: 背中の中心から、ななめ下へ
    F.poly('mid', p([(1.0, .02), (.865, .215), (.755 + e, .440), (.790 + e, .700), (.850, .470), (1.0, .255)]), .74, f((.83, .30), (.93, .42)))
    F.poly('mid', p([(.640, .52), (.655, .78), (.640, 1.02), (.800, 1.02), (.760, .80), (.690, .60)]), .60, f((.655, .8), (.80, .84)))
    # 光の形: 先のとがった三角。ふちに紫の細い線（立ち絵と動画）
    F.poly('lite', p([(.062, 1.03), (.070, .86), (.140 + e, .585), (.215 + e, .76), (.190 + e, 1.03)]), 1.0, rim=.0018)
    F.poly('lite', p([(.560, .62), (.585, .44), (.640 - e, .340), (.632, .50), (.600, .70), (.570, .84)]), .9, f((.59, .62), (.585, .84)))


# ---------------------------------------------------------------- コートの表

def coat(out, size):
    import coat as C
    m = C.coat()
    info, V = m._info, np.asarray(m.v)
    b = Bake(m, size, faces=lambda i: m.m[i] == 0, up=2)
    p = b.p
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    left = p[..., 0] > 0
    sk = (v < .480) & b.ok
    bd = (v > .480) & (u < .645) & b.ok
    sl = (v > .480) & (u > .645) & b.ok
    left = np.where(sl, u < .823, left)
    fa = lambda r: (u - r[0]) / (r[2] - r[0])
    fb = lambda r: (v - r[1]) / (r[3] - r[1])
    half = info['half']
    a = (1 - np.abs(fa(C.UV_BODY) - .5) / .5) * half
    z = p[..., 2]
    fs, ss = 1 - np.abs(fa(C.UV_SKIRT) - .5) / .5, 1 - fb(C.UV_SKIRT)
    LA = C.arm_s(2.0) + .012
    at_ = np.where(u < .823, fa(C.UV_SLEEVE[0]), fa(C.UV_SLEEVE[1]))
    al = (1 - fb(C.UV_SLEEVE[0])) * LA - .012
    lay = {k: np.zeros((size, size), np.float32) for k in ('mid', 'dark', 'lite', 'rim', 'line', 'thin')}
    for mir in (0, 1):
        side = left if mir == 0 else ~left
        for on, box, fn, X, Y in ((bd, (-.02, -1.345, half + .02, -.885), lambda F: body_facets(F, mir, half), a, -z),
                                  (sl, (-.03, -.02, .27, .46), lambda F: sleeve_facets(F, mir), at_ * .24, al),
                                  (sk, (-.02, -.03, .54, .76), lambda F: skirt_facets(F, mir), fs * .52, ss * .72)):
            F = Facets(*box, scale=2200 if FAST else 3600)
            fn(F)
            w = smoothstep(.0, .10, ss) if on is sk else smoothstep(.925, .975, z) if on is bd else 1.0       # 腰の切り替え（身頃とすその絵の継ぎ目）では、どちらの影も消しておく
            for k, g in F.read(X, Y).items():
                lay[k] = np.where(on & side, g * w, lay[k])
    s = Sheet(size, *BASE)
    # 広いぼかし: 下へ行くほど、ほんのり藤色
    g = bd * smoothstep(1.215, 1.030, z) * .30 + sl * smoothstep(.10, .40, al) * .16 + sk * .30
    s.put(g, *MID)
    s.put(lay['mid'], *MID)
    s.put(lay['dark'], *DARK)
    s.put(lay['lite'], 'FFFFFF', 'E6EAF7', alpha=.95)
    rim_ = lay['rim']

    # ---- 縫い目 ----
    E = {k: V[info['edge'][k]] for k in (0, 1)}
    R = {k: V[info['ring'][k] + info['ring'][k][:1]] for k in (0, 1)}
    de = np.where(left, b.dist(E[0]), b.dist(E[1]))
    dr = np.where(left, b.dist(R[0]), b.dist(R[1]))

    def seam(d, w=.0007, k=.92, on=1.0, c=LINE):
        s.put(band(np.abs(d), -1, w) * on, *c, alpha=k)

    def ao(d, r, k, on=1.0, c=DARK):
        s.put(np.exp(-np.maximum(d, 0) / r) * on, *c, alpha=k)
    ao(dr, .0045, .55, sl | bd)
    seam(dr, .0008, .95, sl | bd)
    # 前の切り替え線（わきの前 → 腰 → すそ）と、後ろの切り替え線
    def curve(pts, X):
        q = spline(np.array(pts, float), 60)
        return X - np.interp(-Yb, -q[::-1, 1] if q[0, 1] < q[-1, 1] else -q[:, 1], q[::-1, 0] if q[0, 1] < q[-1, 1] else q[:, 0])
    Yb = z
    fr = [(.1215, 1.222), (.1110, 1.185), (.1050, 1.140), (.1060, 1.090), (.1120, 1.040), (.1180, .990), (.1215, .925)]
    bk = [(.2050, 1.224), (.2230, 1.180), (.2360, 1.130), (.2380, 1.085), (.2300, 1.040), (.2150, .990), (.1980, .925)]
    for pts in (fr, bk):
        d = curve(pts, a)
        on = bd * smoothstep(1.2225, 1.2205, z)
        s.put(np.exp(-np.abs(d) / .0032) * on * (d > 0), *MID, alpha=.75)
        seam(d, .00055, .80, on)
    seam((a - half), .0007, .85, bd * 1.0)
    s.put(np.exp(-np.abs(a - half) / .0040) * bd, *MID, alpha=.55)
    # すそ: 前からの長さ X と、下のふちからの長さ Y（m）
    P = C.body_rows()
    S, sf = C.skirt(P)
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(S[:, S.shape[1] // 2], axis=0), axis=1))]
    XA = np.concatenate([np.zeros((len(S), 1)), np.cumsum(np.linalg.norm(np.diff(S, axis=1), axis=2), axis=1)], 1)
    row = np.interp(ss * L[-1], L, np.arange(len(L))).astype(np.float32)
    col = np.interp(fs, sf, np.arange(len(sf))).astype(np.float32)
    X = cv2.remap(XA.astype(np.float32), col, row, cv2.INTER_LINEAR)
    h = S[-1].copy()
    h[-1, 0] = C.VENT_W
    hem = {0: h, 1: h * [-1, 1, 1]}
    dh = np.where(left, b.dist(hem[0]), b.dist(hem[1]))
    fsm = .505 + .03 * ss                                                                       # 横と後ろの切り替え
    dsm = (fs - fsm) * np.interp(ss, [0, 1], [.30, .52])
    s.put(np.exp(-np.abs(dsm) / .0040) * (dsm > 0) * sk, *MID, alpha=.70)
    seam(dsm, .00055, .80, sk * 1.0)
    seam((1 - fs) * np.interp(ss, [0, 1], [.30, .52]), .0007, .85, sk * (ss < .400))
    # ふちの帯（前 20 mm・すそ 21 mm・割れ目 20 mm）: 内側に細い線、すその帯の中に破線
    vent = {k: np.array([q for q in E[k] if q[1] > .10 and abs(q[0]) < .045]) for k in (0, 1)}
    dv = np.where(left, b.dist(vent[0]), b.dist(vent[1]))
    i_t, i_n, i_h = info['cut']
    cut = lambda a, c: np.where(left, b.dist(E[0][a:c]), b.dist(E[1][a:c]))
    d_op, d_lo, df = cut(0, i_t + 1), cut(i_t, i_n + 1), cut(i_n, i_h + 1)                       # 前の開き・短い先の下・すその前
    on = bd * smoothstep(1.112, 1.096, z)
    a_n = float(np.linalg.norm(np.diff(E[0][i_t:i_n + 1] * [1, 1, 0], axis=0), axis=1).sum())
    seam(np.minimum(d_op, d_lo) - .0072, .0005, .85, on * (a < a_n - .0010), STITCH)
    seam(d_op - .0160, .0005, .80, on * smoothstep(.945, .985, z), STITCH)
    seam(a - a_n - (z - C.NOTCH_Z) * .25, .0005, .90, bd * (z > C.NOTCH_Z - .002) * (z < .972), STITCH)      # 切り込みから、ポケットの下まで上がる縫い目
    hb = sk & (fs > .15)
    seam(np.minimum(dh, dv) - .0200, .0006, .90, hb, LINE)
    dash = (np.mod(X, .0075) < .0050)
    seam(dh - .0160, .0004, .70, sk * dash * (fs > .18) * (dv > .016), STITCH)

    # ---- すそ の Γ 形の帯（灰・紫・灰） ----
    X0, zc, th = .0480, .3180, np.radians(24)
    Yd = dh                                                                                      # すそのふちからの高さ
    yc = float(np.median(p[..., 1][sk & (np.abs(X - X0) < .002) & (np.abs(z - zc) < .006)]))
    D = np.minimum(X - X0, (zc + np.tan(th) * (p[..., 1] - yc) - z) * np.cos(th) * .97)           # 横から見て、角からまっすぐ後ろへ上がる線
    st = sk & (dsm < 0)
    # 前の細い帯: ふちに沿う線。下では、細長い四角になって閉じる（中にひし形の印）
    up_ = smoothstep(zc + .010, zc + .060, z)
    dn_ = smoothstep(.924, .890, z)                                                              # 切り込みの下から、だんだん濃く
    seam(df - .0102, .0005, .85, sk * (dh > .0165) * dn_, STITCH)
    seam(df - .0182, .0005, .80, sk * up_ * dn_, STITCH)
    inb = sk * (1 - up_) * (df > .0098)
    seam(D + .0068, .0005, .85, inb * (dh > .0165) * (z < zc + .010), STITCH)
    seam(dh - .0168, .0005, .85, inb * (D < -.0065), STITCH)
    s.put(rim_ * np.where(sk, smoothstep(.006, -.004, D) * smoothstep(zc + .01, zc + .07, z), 1), *VIOLET, alpha=.75)
    for lo, hi, c in ((0, .0135, GREY), (.0135, .0275, PURP), (.0275, .0410, GREY)):
        s.put(band(D, lo, hi) * st, *c)
    # 帯の光: 灰はところどころ明るく、紫は下ほど明るい
    gl = np.clip(np.sin((X * 1.0 + Yd * .8) * 60) * 2.2 - 1.2, 0, 1)
    for lo, hi in ((.0010, .0125), (.0285, .0400)):
        s.put(band(D, lo, hi) * st * gl, *GREYL, alpha=.55)
    s.put(band(D, .0135, .0275) * st * smoothstep(.10, .0, Yd), *PURPL, alpha=.75)
    for e in (0, .0135, .0275, .0410):
        seam(D - e, .0008, 1.0, st * 1.0)
    # 帯の影が布へ落ちる
    s.put(np.exp(-np.maximum(D - .0410, 0) / .0055) * (D > .0410) * st, *MID, alpha=.80)
    # 前の角の、細い線の四角とひし形
    dd = np.abs((df - .0102) - (-.0068 - D)) / 2 / .0050 + np.abs(Yd - .0300) / .0085
    s.put(np.clip((1.0 - dd) * 9, 0, 1) * sk * (X < X0), '3B3D55', '2C2E44')
    # ---- 前の短い先の、紫のひし形 ----
    ha, hz = .0180, .9370
    q = (a - ha) - (z - hz) * .46
    dd = np.maximum(np.abs(q) / .0040, np.abs((z - hz) + q * .75) / .0072)
    s.put(np.clip((1.22 - dd) * 7, 0, 1) * bd, *LINE)
    s.put(np.clip((1 - dd) * 7, 0, 1) * bd, *PURP)
    s.put(np.clip((1 - dd) * 7, 0, 1) * bd * smoothstep(.002, -.006, z - hz), *PURPL, alpha=.6)
    # ---- 影（上に重なる物の下） ----
    be = C.BAND[3] + .0085 * (1 - np.cos(at_ * 2 * np.pi)) / 2
    under = sl * smoothstep(be - .0010, be + .0005, al) * np.exp(-np.maximum(al - be, 0) / .0085)       # 腕の帯の下
    s.put(under, *DARK, alpha=.80)
    # ふちの黒い線（太さは少しゆらぐ）
    w = .0011 + .0005 * np.sin(p[..., 2] * 41 + p[..., 0] * 23)
    s.put(band(de, -1, w) * (sk | bd), *LINE)
    s.put(band(dh, -1, .0016) * sk, *LINE)
    s.save(out, 'Coat')


# ---------------------------------------------------------------- 付属

def trim(out, size):
    import coat as C
    m = C.coat()
    info, V = m._info, np.asarray(m.v)
    b = Bake(m, size, faces=lambda i: m.m[i] == 1, up=2)
    p = b.p
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    u, v = (x + .5) / size, 1 - (y + .5) / size
    fa = lambda r: (u - r[0]) / (r[2] - r[0])
    fb = lambda r: (v - r[1]) / (r[3] - r[1])
    e = .002
    box = lambda r: (u > r[0] - e) & (u < r[2] + e) & (v > r[1] - e) & (v < r[3] + e)
    left = p[..., 0] > 0
    s = Sheet(size, *BASE)
    E = {k: V[info['edge'][k]] for k in (0, 1)}
    LIN = ('5316D8', '4612C2')                                                                  # 裏地は、陰でもあざやかな紫のまま
    # ---- 裏地（すそ） ----
    r = C.UV_LINE
    on = box(r)
    f, t = 1 - np.abs(fa(r) - .5) / .5, 1 - fb(r)
    s.put(on, *LIN)
    F = Facets(-.02, -.03, .54, .76, 1600 if FAST else 2600)
    q = lambda ps: [(a * .52, c * .72) for a, c in ps]
    g = lambda a, c: ((a[0] * .52, a[1] * .72), (c[0] * .52, c[1] * .72))
    for c0, w0, c1, w1, k in ((.10, .020, .17, .085, .9), (.30, .018, .36, .075, .8), (.52, .020, .56, .090, .9), (.74, .018, .76, .080, .8), (.92, .016, .94, .070, .8)):
        F.poly('dark', q([(c0 - w0, .0), (c0 + w0, .0), (c1 + w1, 1.02), (c1 - w1, 1.02)]), k, g((c1 - w1, .7), (c1 + w1 * 1.3, .66)))
    for c0, c1, w1, k in ((.205, .275, .030, 1.0), (.435, .470, .034, .9), (.640, .665, .032, .9), (.850, .860, .028, .8)):
        F.poly('lite', q([(c0, .16), (c1 + w1, 1.02), (c1 - w1, 1.02)]), k, g((c1, 1.0), (c0, .20)))
    L = F.read(f * .52, t * .72)
    s.put(L['dark'] * on, '420EBC', '390C9F', alpha=.85)
    s.put(L['lite'] * on, '9038FF', '7C2CEA', alpha=.80)
    s.put(on * smoothstep(.30, .0, t), '390BA2', '300A88', alpha=.70)                            # 上は体の影
    vent = {k: np.array([q for q in E[k] if q[1] > .10 and abs(q[0]) < C.VENT_W + .003]) for k in (0, 1)}
    de = np.where(left, b.dist(E[0]), b.dist(E[1]))
    dv = np.where(left, b.dist(vent[0]), b.dist(vent[1]))
    i_n, i_h = info['cut'][1:]
    df_ = np.where(left, b.dist(E[0][i_n:i_h + 1]), b.dist(E[1][i_n:i_h + 1]))
    de = de * np.where(dv < de + .0005, 1.75, np.where(df_ < de + .0005, 2.9, 1.0))                # ふちの帯は、すそ 21 mm・割れ目 12 mm・前 7 mm（立ち絵と動画）
    s.put(band(de, -1, .0215) * on, *GREY)
    s.put(band(de, .0020, .0195) * on * np.clip(np.sin((f * 9 + t * 3) * 3.1) * 2.5 - 1.5, 0, 1), *GREYL, alpha=.60)
    s.put(band(np.abs(de - .0215), -1, .0009) * on, *LINE)
    # ---- 裏地（体）: 見えるのは前の開きのきわだけ ----
    on = box(C.UV_LBODY)
    s.put(on, '3E10AC', '2C0A80')
    s.put(on * smoothstep(.004, .030, de), '25086E', '1C0654')
    s.put(band(de, -1, .0012) * on, *LINE)
    # ---- 白い布の部品: ふちの黒い線と、内側のステッチ ----
    def cloth(on, d, w=.0015, st=(.0068,), sh=.0045, k=.55):
        s.put(np.exp(-d / sh) * on, *MID, alpha=k)
        for g in st:
            s.put(band(np.abs(d - g), -1, .00042) * on, *STITCH, alpha=.95)
        s.put(band(d, -1, w) * on, *LINE)
    nr_, nc = 15, 9
    for mir in (0, 1):
        r = C.UV_LAPEL[mir]
        on = box(r)
        i0 = info['lapel'][mir][0]
        G = V[i0:i0 + nr_ * nc].reshape(nr_, nc, 3)
        s.put(on, *BASE)
        c, t = (fa(r) - .06) / .88, (fb(r) - .03) / .94
        # 返り線のきわは、丸みの影。下衿の下半分はうすい影
        s.put(on * np.exp(-np.maximum(c - .15, 0) / .10) * .70, *MID)
        s.put(on * smoothstep(.62, .10, t) * .55, *MID)
        F = Facets(-.05, -.05, 1.05, 1.05, 900)
        F.poly('mid', [(.16, .98), (.46, .70), (.62, .30), (.40, .34), (.20, .60)], .85, ((.2, .9), (.62, .32)))
        F.poly('mid', [(1.0, .70), (.72, .62), (.50, .44), (.76, .46), (1.0, .50)], .80, ((1.0, .62), (.5, .45)))
        g_ = F.read(c, 1 - t)
        s.put(g_['mid'] * on, *MID)
        d = b.dist(np.vstack([G[:, nc - 1], G[-1, ::-1][1:-1]]))
        cloth(on, d, .0017, (.0066,))
    # 本人の左の下衿の、紫の小さな印
    r = C.UV_LAPEL[0]
    on = box(r)
    i0 = info['lapel'][0][0]
    G = V[i0:i0 + nr_ * nc].reshape(nr_, nc, 3)
    ctr = G[11, 6] * .55 + G[11, 7] * .45
    ex = unit(G[14, 8] - G[14, 5])                                                                # 上の辺の向き
    ez = unit(np.cross(ex, [0, -1, 0]))
    dx, dz = (p - ctr) @ ex, (p - ctr) @ ez
    k = np.maximum(np.abs(dx) / .0088, np.abs(dz) / .0046)
    s.put(np.clip((1.14 - k) * 12, 0, 1) * on, *LINE)
    s.put(np.clip((1 - k) * 12, 0, 1) * on, *PURP)
    s.put(np.clip((1 - k) * 12, 0, 1) * on * smoothstep(.002, -.006, dx), *PURPL, alpha=.6)
    # 上衿
    r = C.UV_COLLAR
    on = box(r)
    i0, _, M = info['collar']
    G = V[i0:i0 + 8 * M].reshape(8, M, 3)
    s.put(on, *BASE)
    t = 1 - fb(r)
    s.put(on * (t < .30) * smoothstep(.30, .10, t), *mix(MID, DARK, .6))                          # 内側（首の側）
    s.put(on * np.exp(-np.abs(t - .30) / .05) * .45, *MID)
    bk = np.exp(-((fa(r) - .5) / .16) ** 2)
    s.put(on * (t > .30) * bk * .55, *MID)
    d = b.dist(np.vstack([G[2:6, 0], G[5, 1:-1], G[2:6, -1][::-1]]))
    cloth(on & (t > .27), d, .0016, (.0066,))
    s.put(on * (t > .945), *DARK)
    # 折り返し（袖口）
    r = C.UV_CUFF
    on = box(r)
    t = fb(r)
    i = np.where(u < (r[0] + r[2]) / 2, 0, 1)
    ang = np.where(i == 0, (u - r[0]) / ((r[2] - r[0]) / 2 - .002), (u - (r[0] + r[2]) / 2 - .002) / ((r[2] - r[0]) / 2 - .002))
    s.put(on, *BASE)
    F = Facets(-.05, -.05, 1.05, 1.05, 1400)
    for a0, k in ((.06, .8), (.30, .9), (.47, 1.0), (.66, .9), (.86, .8)):
        F.poly('mid', [(a0 - .030, .98), (a0 + .020, .60), (a0 + .050, .20), (a0 + .085, .45), (a0 + .060, .98)], k, ((a0, .7), (a0 + .10, .6)))
    F.poly('mid', [(-.02, 1.0), (1.02, 1.0), (1.02, .80), (-.02, .80)], .8, ((.5, 1.0), (.5, .78)))
    g_ = F.read(ang, 1 - t / .80)
    out_ = on & (t < .815)
    s.put(g_['mid'] * out_, *MID)
    s.put(out_ * np.exp(-((ang - .5) / .13) ** 2), *MID, alpha=.75)
    up = np.where(i == 0, 0, 1)
    U = {k_: V[np.r_[np.arange(info['cuff'][k_][1], info['cuff'][k_][1] + info['cuff'][k_][2]), info['cuff'][k_][1]]] for k_ in (0, 1)}
    Lw = {k_: V[np.r_[np.arange(info['cuff'][k_][0], info['cuff'][k_][0] + info['cuff'][k_][2]), info['cuff'][k_][0]]] for k_ in (0, 1)}
    du = np.where(i == 0, b.dist(U[0]), b.dist(U[1]))
    dl = np.where(i == 0, b.dist(Lw[0]), b.dist(Lw[1]))
    s.put(band(du, -1, .0060) * out_, *GREY)
    s.put(band(du, .0060, .0125) * out_, *PURP)
    s.put(band(du, .0006, .0050) * out_ * np.clip(np.sin(ang * 31) * 3 - 1.6, 0, 1), *GREYL, alpha=.6)
    s.put(band(np.abs(du - .0060), -1, .0005) * out_, *LINE)
    s.put(band(np.abs(du - .0125), -1, .0007) * out_, *LINE)
    s.put(band(du, -1, .0010) * out_, *LINE)
    s.put(band(np.abs(dl - .0068), -1, .00042) * out_, *STITCH)
    s.put(band(dl, -1, .0013) * out_ * (t > .02), *LINE)
    # 後ろの切れ込み（紫の裏地がのぞく）
    sv = np.abs(ang - .78) * .235
    k = (.0006 + .0095 * smoothstep(.030, .002, du - .0125)) * (du > .0120) * (du < .044)
    s.put(np.clip((k - sv) * 1800 + .5, 0, 1) * out_ * (k > 0), *PURP)
    s.put(band(np.abs(sv - k), -1, .0006) * out_ * (du > .0125) * (du < .044), *LINE)
    s.put(on * (t >= .815), *PURP)                                                                # 折り返しの内側
    s.put(on * (t >= .815) * smoothstep(.84, 1.0, t), '2A0880', '200660')
    # 腕の帯
    r = C.UV_BAND
    on = box(r)
    t, ang = 1 - fb(r), fa(r)
    s.put(on, *GREY)
    gl = np.clip(np.sin(ang * 2 * np.pi * 5 + .8) * 2.4 - 1.1, 0, 1) * np.clip(np.sin(ang * 2 * np.pi * 2 + 2.0) * 2 + 1.2, 0, 1)
    s.put(on * gl * (((t > .06) & (t < .32)) | ((t > .68) & (t < .94))), *GREYL, alpha=.75)
    c = on * (t > .350) * (t < .650)
    s.put(c, *PURP)
    s.put(c * smoothstep(.25, .75, .5 + .5 * np.sin(ang * 2 * np.pi * 2 + .6)), *PURPL, alpha=.70)
    for e_ in (.0, .345, .655, 1.0):
        s.put(on * smoothstep(.030, .018, np.abs(t - e_)), *LINE)
    # ポケットのふた
    for r, W, H, st in ((C.UV_FLAP, .100, .0385, 1), (C.UV_CHEST, .0270, .0172, 0)):
        on = box(r)
        X, Y = (fa(r) - .5) * W, (fb(r) - .5) * H
        rr = .0050 if st else .0022
        qx, qy = np.abs(X) - W / 2 + rr + .0006, np.abs(Y) - H / 2 + rr + .0006
        sd = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - rr                   # 角の丸い四角（内が負）
        s.put(on, *BASE)
        s.put(on * smoothstep(.2, -.5, Y / H) * .55, *MID)
        s.put(on * smoothstep(.0, .55, X / W) * .30, *MID)
        s.put(on * band(np.abs(sd + .0011), -1, .0009), *LINE)
        if st:
            s.put(on * band(np.abs(sd + .0046), -1, .00042), *STITCH)
            for sx in (-1, 1):                                                                     # 両わきの小さな留め金
                k = np.maximum(np.abs(X - sx * .0400) / .0021, np.abs(Y - .0092) / .0028)
                s.put(on * np.clip((1.45 - k) * 6, 0, 1), *LINE)
                s.put(on * np.clip((1 - k) * 6, 0, 1), *GREYL)
    # ---- 1 色の点 ----
    sq = lambda c, w=.030: (np.abs(u - c[0]) < w) & (np.abs(v - c[1]) < w)
    s.put(sq(C.GREY), *GREY)
    s.put(sq(C.WHITE), *mix(BASE, MID, .5))
    s.put(sq(C.PURPLE), '2A0880', '200660')
    s.put(sq(C.BUTTON), '4A4C62', '34364A')
    s.save(out, 'Trim')


if __name__ == '__main__':
    from cloth import run
    run(dict(coat=(coat, 4096), trim=(trim, 2048)))
