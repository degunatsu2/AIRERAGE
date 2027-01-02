"""白いコートと、付属（裏地・衿・折り返し・腕の帯・ポケットのふた）のテクスチャ。

白い布の影は、大きくて平らな多角形を少しだけ置く。片側の境目だけをくっきりさせ、反対の側へ薄く溶かす（docs/30 の 4 章。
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
MID = ('C3CAE4', 'A8B1D7')              # 平らな影
DARK = ('A6B0D5', '8993C4')             # 影の中の影
PINK = ('EFDCEA', 'CDBBDF')             # 影の境目のにじみ（立ち絵の、影のふちのほのかな桃色）
DEEP = ('959FCD', '747EB4')             # 縫い目の奥
LINE = ('25273C', '1B1C2E')             # ふちと縫い目の線
STITCH = ('97A1C4', '7882AC')           # ステッチの線
VIOLET = ('B98BFF', '8E62E0')           # 光の形のふち（立ち絵の、すその白い形のふち）
GREY = ('6A6C7E', '4C4E64')
GREYL = ('A9ABBA', '777A90')
PURP = ('5A17E0', '3D0FAA')
PURPL = ('8E33FF', '5F20C8')


LAYERS = ('mid', 'dark', 'lite', 'rim', 'line', 'thin', 'pink')


class Facets:
    """広げた平らな面に置く、多角形の影と光。面は (x0, y0)〜(x1, y1) m、scale = 1 m あたりの画素。"""

    def __init__(self, x0, y0, x1, y1, scale=2600):
        self.A = Art(x0, y0, x1, y1, scale)
        self.m = {k: np.zeros((self.A.h, self.A.w), np.float32) for k in LAYERS}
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

    def edge(self, kind, pts, w, k=1.0):
        """影の境目に沿う、やわらかい帯（幅 w）。"""
        self._add(kind, (self.A.blur(self.A.lines([np.asarray(pts, float)], w, False), w * .8) / 255.0).astype(np.float32) * k)

    def read(self, x, y):
        return {k: self.A.read(v * 255, x, y) for k, v in self.m.items()}


def mix(a, b, t):
    return tuple(''.join(f'{int(round(int(p[i:i + 2], 16) * (1 - t) + int(q[i:i + 2], 16) * t)):02X}' for i in (0, 2, 4)) for p, q in zip(a, b))


# ---------------------------------------------------------------- しわの置き場所

# 前身頃と袖の影は、立ち絵の画素で書く（本人の左。右は写す）。立ち絵では、胸の高さから下が 1 段はっきり影に入り、その中へ白い形が切り込む。
# 影は平らで、ふちがはっきりしている。ぼかした影だけで描くと、布が平らに見える
_EY = [385, 400, 420, 440, 460, 480, 500, 520, 560, 600, 620, 640, 660, 680, 700, 740, 780, 820, 845]                  # 高さの画素
_EX = [677.5, 676, 672, 669, 664, 659, 657, 656.5, 656, 655, 656.5, 659, 661, 663, 665, 668, 672, 676, 678]           # 前の開きのふち
_HX = [775, 768, 759, 749, 740, 737, 737, 737, 737, 737, 737, 737, 737, 737, 737, 737, 737, 737, 737]                 # 袖ぐりの縫い目
_SY = [380, 410, 440, 470, 486, 512, 560, 600, 630, 645, 660, 680, 700, 740, 780, 810, 850]
_SI = [748, 742, 738, 737, 737.5, 737.5, 728, 731, 736, 737, 741, 745.5, 747, 754, 766, 776, 790]                      # 袖の内のふち
_SO = [781, 789, 793.5, 795, 797, 799, 801, 801, 802, 811, 811, 815, 819, 829, 840, 850, 862]                          # 袖の外のふち


def _dense(ps, n=6):
    q = np.asarray(ps, float)
    t = np.linspace(0, 1, n, endpoint=False)[:, None]
    return np.vstack([a + (b - a) * t for a, b in zip(q, np.roll(q, -1, 0))])


def front_px(ps, close=True):
    """立ち絵の画素 → 身頃の絵の座標（前の開きからの長さ, −高さ）。胸より上は、袖ぐりまでの割合で合わせる。下は、わきに近いほど体の丸みのぶん広く取る。"""
    q = _dense(ps) if close else np.asarray(ps, float)
    x0 = np.interp(q[:, 1], _EY, _EX)
    t = (q[:, 0] - x0) / PX_PER_M
    lo = np.where(t > 0, 1.05 * t + 22 * np.maximum(t - .030, 0) ** 2, t)
    up = (q[:, 0] - x0) / (np.interp(q[:, 1], _EY, _HX) - x0) * .128
    k = smoothstep(466, 500, q[:, 1])
    return np.stack([up * (1 - k) + lo * k, -(CAM_Z + (IMG_CY - q[:, 1]) / PX_PER_M)], 1).tolist()


def sleeve_px(ps, back=False, dx=0.0):
    """立ち絵の画素 → 袖の絵の座標（まわりの割合 × .24, 肩からの長さ）。back = 後ろ半分へ写す。"""
    q = _dense(ps)
    a, b = np.interp(q[:, 1], _SY, _SI), np.interp(q[:, 1], _SY, _SO)
    t = (q[:, 0] - a) / (b - a)
    r = np.arccos(np.clip(2 * t - 1, -1, 1)) / (2 * np.pi) - .12 * np.maximum(t - 1, 0) + .12 * np.maximum(-t, 0)
    y = np.interp(q[:, 1], [380, 498, 640, 812, 880], [-.004, .0933, .2213, .3560, .4300])
    return np.stack([(1 - r if back else r) * .24 + dx, y], 1).tolist()


def body_facets(F, mir, half):
    """体の半分。x = 前の開きからの長さ、y = −高さ。0 = 本人の左、1 = 右。"""
    z = lambda ps: [(a, -h) for a, h in ps]
    e = -5 if mir else 0                                       # 本人の右は、影の境目が少し高い
    # 胸から下の影
    top = [(646, 504 + e), (676, 507 + e), (703, 512 + e), (713, 511 + e), (721, 500 + e), (727, 489), (731, 478), (738, 468)]
    F.poly('mid', front_px([*top, (770, 478), (770, 735), (718, 735), (717.5, 702), (709, 680), (701, 697), (697.5, 674), (694, 667), (687, 648), (680.5, 640), (663, 652), (658, 640), (646, 622)]))
    F.edge('pink', front_px(top, False), .0032)
    F.edge('pink', front_px([(663, 652), (680.5, 640), (679, 622)], False), .0026)
    if not mir:                                                # 切り込む白い形: 縫い目の横のとがった光、腰の短い帯
        F.poly('lite', front_px([(704, 500), (713.5, 500), (712, 530), (709.5, 552), (706, 530)]))
    else:
        F.poly('lite', front_px([(706, 494), (711, 494), (711, 560), (705, 628), (702, 600), (706, 548)]), .55)
    F.poly('lite', front_px([(703, 651), (708.5, 655), (702, 668), (697.5, 676), (697, 662)]))
    F.poly('lite', front_px([(700, 540), (701.5, 541), (696.5, 604), (694.5, 626), (692.5, 626), (694.5, 600)]), .75)
    # 影の中の影: 留めボタンへ寄る細いくさびと、わき腹
    F.poly('dark', front_px([(673, 560), (677.5, 586), (680, 615), (675, 592), (669, 577)]), .9)
    F.poly('dark', front_px([(711, 546), (716, 577), (729, 558), (737, 590), (722, 616), (709, 642), (700, 652), (694, 640), (693, 612), (700, 592), (709, 578)]), .9)
    # 腰から下: 白い布に、うすい縦の面だけ
    F.poly('mid', front_px([(694, 672), (690, 690), (679, 720), (678, 760), (681.5, 802), (685.5, 770), (691, 735), (697, 706), (699.5, 690)]), .42)
    F.poly('mid', front_px([(735, 790), (747, 800), (752, 812), (752, 870), (742, 870), (737, 820)]), .40)
    F.poly('mid', front_px([(727, 768), (752, 762), (754, 778), (741, 774), (737.5, 781), (739, 800), (733, 800)]), .95)             # ポケットのふたの下
    # 衿の下に落ちる影、肩とわきの間のしわ、下衿の後ろ
    F.poly('mid', front_px([(698, 404), (734, 392), (739, 405), (713, 417.5), (700, 416)]), .95)
    F.edge('pink', front_px([(739, 405), (713, 417.5)], False), .0016)
    F.poly('mid', front_px([(752, 403), (757, 410), (755, 421), (748, 434), (744, 447), (742, 470), (739, 462), (739, 445), (742, 430), (744, 414)]), .72)
    F.poly('mid', front_px([(734, 426), (747, 440), (743, 452), (744, 468), (738, 464), (735, 456), (725, 462), (727, 446)]), .90)
    # わきの下の奥
    F.poly('mid', z([(.118, 1.214), (.150, 1.206), (.176, 1.206), (.200, 1.214), (.190, 1.120), (.176, 1.040), (.160, 1.060), (.118, 1.060)]), 1.0)
    F.poly('dark', z([(.130, 1.212), (.162, 1.196), (.192, 1.212), (.178, 1.150), (.162, 1.100), (.146, 1.150)]), .90)
    F.poly('mid', z([(.104, 1.070), (.126, 1.040), (.150, 1.000), (.126, 1.016), (.108, 1.040)]), .85, ((.106, -1.066), (.146, -1.004)))
    # 背中: 肩甲骨の間の縦の面と、腰へ絞る 2 本
    h = half
    F.poly('mid', z([(h - .016, 1.290), (h - .050, 1.262), (h - .062, 1.190), (h - .046, 1.120), (h - .030, 1.170), (h - .022, 1.240)]), .70, ((h - .052, -1.24), (h - .012, -1.19)))
    F.poly('mid', z([(.212, 1.214), (.236, 1.170), (.262, 1.110), (.300, 1.084), (.262, 1.090), (.226, 1.130)]), .95, ((.214, -1.205), (.318, -1.076)))
    F.poly('mid', z([(.196, 1.130), (.222, 1.092), (.262, 1.062), (.318, 1.056), (.262, 1.046), (.216, 1.068)]), .95, ((.200, -1.120), (.336, -1.050)))
    F.poly('dark', z([(.206, 1.116), (.230, 1.086), (.262, 1.064), (.232, 1.074)]), .75, ((.208, -1.112), (.262, -1.064)))
    F.poly('mid', z([(.236, 1.040), (.262, .990), (.276, .920), (.252, .940), (.236, .990)]), .75, ((.244, -1.030), (.270, -.905)))
    # 肩の後ろ: 袖ぐりのきわの縦の影
    F.poly('mid', z([(.214, 1.300), (.204, 1.262), (.202, 1.214), (.222, 1.232), (.226, 1.268)]), .70, ((.204, -1.25), (.232, -1.26)))


def sleeve_facets(F, mir):
    """袖。x = 周りの割合（0 = 外、.25 = 前、.5 = 内、.75 = 後ろ）× .24、y = 肩からの長さ。"""
    W = .24
    for dx in (-W, 0, W):                                                    # 継ぎ目（外 = 0）をまたぐ形のために、両どなりにも同じものを置く
        q = lambda ps, dx=dx: [(a * W + dx, b) for a, b in ps]
        for bk in (False, True):                                             # 後ろ半分にも、同じ形を写して置く
            s = lambda ps, bk=bk, dx=dx: sleeve_px(ps, bk, dx)
            # 袖山のうすい縦の面
            F.poly('mid', s([(769, 388), (773, 400), (775, 430), (774.5, 452), (770, 456), (767.5, 432), (769, 412)]), .42)
            F.poly('mid', s([(787, 400), (800, 440), (800, 486), (777, 486), (781.5, 440), (785, 415)]), .46)
            F.poly('mid', s([(740, 462), (752, 440), (763, 416), (764.5, 440), (758, 472), (754.5, 490), (749.5, 490), (757, 466), (752, 457), (745, 468), (738, 484), (735, 474)]), .42)
            # 腕の帯の下からひじまでは影
            F.poly('mid', s([(722, 506), (806, 506), (806, 648), (811, 660), (797, 663), (790.5, 668.5), (783, 662), (795, 694.5), (784, 686), (757, 674), (752, 690), (745, 676), (722, 650)]))
            # その中へ切り込む白い形: 帯の下の大きな 1 枚・帯のきわの曲がった帯・ひじへ走る細い斜めの線
            w1 = [(748, 515), (760, 522), (789, 546), (796.5, 549), (789, 591.5), (765, 571), (757, 560), (757, 546), (755, 532)]
            F.poly('lite', s(w1))
            F.edge('pink', s([(796.5, 549), (789, 591.5), (765, 571), (757, 560)])[:18], .0022)
            F.poly('lite', s([(763, 516), (786, 511), (779, 523), (777, 528), (789, 531), (795.5, 525), (789, 537), (774, 533)]), .92)
            if not bk and not mir:
                F.poly('lite', s([(737.5, 522), (742, 526), (758, 553), (778, 585), (803, 634), (798, 641), (771, 595), (750, 557), (737, 531)]))
            # ひじ: 集まるしわのあいだの白い面
            F.poly('lite', s([(752, 628), (766, 634), (780, 639), (797, 640), (803, 634), (813, 641), (803, 646), (790, 651), (780, 654), (768, 654), (783, 646), (774, 642), (761, 638)]))
            F.poly('lite', s([(744, 641), (752, 648), (764, 654), (775, 657), (784, 663), (796, 695.5), (781, 677), (766, 663), (752, 650)]))
            F.poly('mid', s([(774, 657), (800, 644), (814, 645), (814, 662), (797, 663), (790.5, 668.5), (783, 662)]), .62)
            # 前腕: 白い布に、うすい面が 2 つと折り目の線
            F.poly('mid', s([(747, 696), (757, 725), (774, 752), (795, 780), (809, 800), (790, 810), (792, 850), (770, 850), (764, 780), (744, 720)]), .52)
            F.poly('mid', s([(806, 662), (818, 690), (819, 735), (813, 772), (800, 767), (812, 785), (832, 806), (875, 812), (875, 690), (822, 668)]), .46)
            F.crease(s([(757, 676), (772, 716), (787, 746), (801, 768), (832, 804)])[:25:6], .0016, 'dark', .8)
        # 内側（体に向く側）は、ずっと影
        F.poly('mid', q([(.415, .098), (.435, .190), (.425, .250), (.440, .320), (.425, .440), (.59, .440), (.575, .320), (.595, .250), (.580, .190), (.60, .098)]), .95, soft=.0012)
        F.poly('dark', q([(.455, .100), (.475, .145), (.500, .186), (.530, .148), (.555, .100)]), .80)


def skirt_facets(F, mir):
    """すそ。x = 前のふちからの割合 × .52（.5 が横の切り替え、1 が背中の中心）、y = 下への割合 × .72。

    動画の左右の横と背中から: 前のふちのそばは白。その後ろは、横の切り替えまで大きな 1 枚の影の面。その中を、山形の白い面が下へ開く。
    後ろの切り替えの手前は 1 段濃い。背中は白く、スリットの上の端から、ななめ下へ広い影。
    """
    p = lambda ps: [(a * .52, b * .72) for a, b in ps]
    f = lambda a, b: ((a[0] * .52, a[1] * .72), (b[0] * .52, b[1] * .72))
    top = .470 if mir else .405                                    # 白い面の山の高さ（立ち絵: 本人の左の方が高い）
    e = .012 if mir else 0
    # 前のふちの後ろから、後ろの切り替えまで
    F.poly('mid', p([(.118 + e, -.04), (.108, .18), (.080, .40), (.062, .60), (.075, .78), (.300, .86), (.480, .80), (.700, .70), (.735, .30), (.735, -.04)]), .92, soft=.0028)
    F.poly('dark', p([(.318 + e, -.02), (.285 + e, .145), (.190, .330), (.150, .405), (.230, .215), (.262, .060)]), .55, f((.26, .25), (.20, .05)))
    F.poly('dark', p([(.560, -.04), (.600, .20), (.662, .46), (.712, .74), (.735, .74), (.735, -.04)]), .62, f((.70, .3), (.56, .36)))
    F.poly('dark', p([(.452, .30), (.505, .47), (.560, .76), (.470, .60)]), .42, f((.53, .55), (.455, .52)))
    # 山形の白い面。ふちに紫の細い線（立ち絵と動画）
    F.poly('lite', p([(.160, top), (.262, top + .135), (.398, .735), (.430, .86), (.300, 1.03), (.030, 1.03), (.040, .80), (.100, top + .245), (.163, top + .150), (.118, top + .065)]), 1.0, rim=.0018)
    # 帯の下
    F.poly('mid', p([(.440, .82), (.415, 1.03), (.560, 1.03), (.545, .80)]), .55, f((.43, .92), (.56, .92)))
    F.poly('mid', p([(.640, .74), (.655, 1.03), (.740, 1.03), (.740, .72)]), .80, f((.735, .88), (.645, .88)))
    # 背中
    if mir:
        F.poly('mid', p([(.745, -.04), (.800, .20), (.846, .40), (.818, .62), (.800, 1.03), (.748, 1.03), (.742, .50)]), .72, f((.79, .5), (.742, .52)))
        F.poly('mid', p([(.996, .395), (.880, .565), (.858, .440), (.852, .700), (.890, 1.03), (.975, 1.03), (.950, .62)]), .70, f((.868, .62), (.985, .74)))
    else:
        F.poly('mid', p([(.745, -.04), (.772, .24), (.782, .50), (.762, .74), (.746, .74)]), .72)
        F.poly('mid', p([(.996, .385), (.852, .530), (.858, .660), (.806, 1.03), (.930, 1.03), (.960, .66)]), .78, f((.845, .70), (.975, .78)))
        F.poly('mid', p([(.835, -.04), (.885, .12), (.862, .33), (.828, .18)]), .60, f((.865, .20), (.83, .05)))
    F.poly('mid', p([(.905, -.04), (.945, .10), (.985, .30), (1.0, .30), (1.0, -.04)]), .55, f((.99, .05), (.93, .16)))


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
    lay = {k: np.zeros((size, size), np.float32) for k in LAYERS}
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
    g = bd * smoothstep(1.02, .92, z) * .10 + sl * smoothstep(.10, .40, al) * .06 + sk * .10
    s.put(g, *MID)
    s.put(lay['mid'], *MID)
    s.put(lay['dark'], *DARK)
    s.put(lay['pink'], *PINK, alpha=.62)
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
    ao(dr, .0040, .38, sl | bd)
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
    i_t, i_n, i_h = info['cut']
    a_n = float(np.linalg.norm(np.diff(E[0][i_t:i_n + 1] * [1, 1, 0], axis=0), axis=1).sum())
    pr = np.array(front_px([(702.5, 504), (701, 530), (698.5, 560), (694, 600), (693, 620), (695, 650), (697, 672), (700, 700), (705, 722), (709, 736), (714, 760), (718, 785), (722, 812)], False)) * [1, -1]
    pr[:, 0] += (a_n - pr[-1, 0]) * smoothstep(1.03, .93, pr[:, 1])
    d = a - np.interp(z, pr[::-1, 1], pr[::-1, 0])
    on = bd * band(z, C.NOTCH_Z, pr[0, 1])
    s.put(np.exp(-np.abs(d) / .0026) * on * (d > 0), *MID, alpha=.55)
    seam(d, .00050, .78, on)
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
    cut = lambda a, c: np.where(left, b.dist(E[0][a:c]), b.dist(E[1][a:c]))
    d_op, d_lo, df = cut(0, i_t + 1), cut(i_t, i_n + 1), cut(i_n, i_h + 1)                       # 前の開き・短い先の下・すその前
    on = bd * smoothstep(1.112, 1.096, z)
    seam(np.minimum(d_op, d_lo) - .0072, .0005, .85, on * (a < a_n - .0010), STITCH)
    seam(d_op - .0160, .0005, .80, on * smoothstep(.945, .985, z), STITCH)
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
    be = C.BAND[3] + C.BAND_DROP * (1 - np.cos(at_ * 2 * np.pi)) / 2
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
    LIN = ('671FE6', '5A18D2')                                                                  # 裏地は、陰でもあざやかな紫のまま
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
    s.put(L['dark'] * on, '5416CC', '4C13B8', alpha=.90)
    s.put(L['lite'] * on, 'A23EFF', '9336F6', alpha=.88)
    s.put(on * smoothstep(.30, .0, t), '420EB2', '390C9C', alpha=.70)                            # 上は体の影
    vent = {k: np.array([q for q in E[k] if q[1] > .10 and abs(q[0]) < C.VENT_W + .003]) for k in (0, 1)}
    de = np.where(left, b.dist(E[0]), b.dist(E[1]))
    dv = np.where(left, b.dist(vent[0]), b.dist(vent[1]))
    i_n, i_h = info['cut'][1:]
    df_ = np.where(left, b.dist(E[0][i_n:i_h + 1]), b.dist(E[1][i_n:i_h + 1]))
    i_v = i_h + len(info['sf'])
    dh = np.where(left, b.dist(E[0][i_h:i_v]), b.dist(E[1][i_h:i_v]))
    de = np.minimum(np.minimum(dh, dv * 1.75), df_ * 2.9)                                       # ふちの帯は、すそ 21 mm・割れ目 12 mm・前 7 mm（立ち絵と動画）
    s.put(band(de, -1, .0215) * on, *GREY)
    s.put(band(de, .0020, .0195) * on * np.clip(np.sin((f * 9 + t * 3) * 3.1) * 2.5 - 1.5, 0, 1), *GREYL, alpha=.60)
    s.put(band(np.abs(de - .0215), -1, .0009) * on, *LINE)
    # ---- 裏地（体）: 見えるのは前の開きのきわだけ ----
    on = box(C.UV_LBODY)
    s.put(on, '3E10AC', '2C0A80')
    s.put(on * smoothstep(.004, .030, de), '25086E', '1C0654')
    s.put(on * smoothstep(1.258, 1.268, p[..., 2]), *mix(MID, DARK, .6))                         # 首に近い所は、衿の内側と同じ共布。紫のままだと、衿の付け根に点になってのぞく
    s.put(band(de, -1, .0012) * on * (p[..., 2] < 1.262), *LINE)
    # ---- 白い布の部品: ふちの黒い線と、内側のステッチ ----
    def cloth(on, d, w=.0015, st=(.0068,), sh=.0045, k=.55, son=1.0):
        s.put(np.exp(-d / sh) * on, *MID, alpha=k)
        for g in st:
            s.put(band(np.abs(d - g), -1, .00042) * on * son, *STITCH, alpha=.95)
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
        s.put(on * np.exp(-np.maximum(c - .15, 0) / .07) * .40, *MID)
        zb = 1.2030 + (.0045 if mir else 0) - .10 * (np.abs(p[..., 0]) - .050) - p[..., 2]              # 胸から下は影（身頃の影と同じ高さ）
        s.put(on * smoothstep(-.0005, .0007, zb), *MID)
        s.put(on * np.exp(-(zb / .0022) ** 2), *PINK, alpha=.60)
        d = b.dist(np.vstack([G[:, nc - 1], G[-1, 5:nc - 1][::-1]]))                             # 上の辺は、切り込みより外だけ。内は上衿の下に入る
        cloth(on, d, .0017, (.0066,))
    # 本人の左の下衿の、紫の小さな印
    r = C.UV_LAPEL[0]
    on = box(r)
    i0 = info['lapel'][0][0]
    G = V[i0:i0 + nr_ * nc].reshape(nr_, nc, 3)
    ex = unit(G[14, 8] - G[14, 5])                                                                # 上の辺の向き
    ez = unit(np.cross(ex, [0, -1, 0]))
    ez = ez * np.sign(ez[2])
    ctr = G[14, 8] - ex * .0144 - ez * .0108                                                      # 先から 14 mm 内、上の辺から 11 mm 下（立ち絵）
    dx, dz = (p - ctr) @ ex, (p - ctr) @ ez
    k = np.maximum(np.abs(dx) / .0066, np.abs(dz) / .0029)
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
    cloth(on & (t > .27), d, .0016, (.0066,), son=t > .42)
    s.put(on * (t > .945), *DARK)
    # 折り返し（袖口）
    r = C.UV_CUFF
    on = box(r)
    t = fb(r)
    i = np.where(u < (r[0] + r[2]) / 2, 0, 1)
    ang = np.where(i == 0, (u - r[0]) / ((r[2] - r[0]) / 2 - .002), (u - (r[0] + r[2]) / 2 - .002) / ((r[2] - r[0]) / 2 - .002))
    s.put(on, *BASE)
    F = Facets(-.05, -.05, 1.05, 1.05, 1400)
    def cuff_px(ps, bk):
        """立ち絵の画素（本人の左の折り返し）→ (まわりの割合, 上のふちからの割合)。"""
        x, y = _dense(ps).T
        xi, xo = np.interp(y, [838, 884], [775, 792]), np.interp(y, [820, 877], [864, 870])
        yb, yt = np.interp(x, [790, 820, 846, 870], [882, 882, 876, 876]), np.interp(x, [775, 795, 815, 840, 864], [838, 843, 839, 830, 819])
        a_ = np.arccos(np.clip(2 * (x - xi) / (xo - xi) - 1, -1, 1)) / (2 * np.pi)
        return np.stack([1 - a_ if bk else a_, (y - yt) / (yb - yt)], 1).tolist()
    for bk in (False, True):
        F.poly('mid', cuff_px([(773, 832), (800, 843), (814, 864), (809, 872), (803, 888), (806, 875), (796, 862), (791, 888), (780, 872)], bk), .95, soft=.004)
        F.poly('mid', cuff_px([(839, 826), (864, 815), (864, 826), (854, 856), (866, 872), (870, 880), (845, 869), (828, 857)], bk), .50, soft=.004)
    g_ = F.read(ang, 1 - t / .80)
    out_ = on & (t < .815)
    s.put(g_['mid'] * out_, *MID)
    s.put(out_ * band(np.abs(ang - .5), -1, .055), *MID)
    up = np.where(i == 0, 0, 1)
    U = {k_: V[np.r_[np.arange(info['cuff'][k_][1], info['cuff'][k_][1] + info['cuff'][k_][2]), info['cuff'][k_][1]]] for k_ in (0, 1)}
    Lw = {k_: V[np.r_[np.arange(info['cuff'][k_][0], info['cuff'][k_][0] + info['cuff'][k_][2]), info['cuff'][k_][0]]] for k_ in (0, 1)}
    du = np.where(i == 0, b.dist(U[0]), b.dist(U[1]))
    dl = np.where(i == 0, b.dist(Lw[0]), b.dist(Lw[1]))
    # 上のふち: 紫が上、灰が下（立ち絵）
    s.put(band(du, -1, .0066) * out_, *PURP)
    s.put(band(du, -1, .0066) * out_ * smoothstep(.10, .20, ang) * smoothstep(.42, .36, ang), *PURPL, alpha=.85)
    s.put(band(du, .0066, .0142) * out_, *GREY)
    s.put(band(du, .0070, .0138) * out_ * np.clip(np.sin(ang * 31) * 6 - 4.2, 0, 1), *GREYL, alpha=.75)
    s.put(band(np.abs(du - .0066), -1, .0005) * out_, *LINE)
    s.put(band(np.abs(du - .0142), -1, .0007) * out_, *LINE)
    s.put(band(du, -1, .0010) * out_, *LINE)
    s.put(band(np.abs(dl - .0068), -1, .00042) * out_, *STITCH)
    s.put(band(dl, -1, .0013) * out_ * (t > .02), *LINE)
    # 後ろの切れ込み（紫の裏地がのぞく）
    sv = np.abs(ang - .78) * .235
    k = (.0006 + .0095 * smoothstep(.030, .002, du - .0142)) * (du > .0137) * (du < .046)
    s.put(np.clip((k - sv) * 1800 + .5, 0, 1) * out_ * (k > 0), *PURP)
    s.put(band(np.abs(sv - k), -1, .0006) * out_ * (du > .0142) * (du < .046), *LINE)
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
