"""服・靴・手足のテクスチャを描く。

使い方: python paint_clothes.py <出力フォルダ> [jacket shirt shorts compression socks shoes skin]
しわと陰影は cloth.py の Folds で、網の表面の位置（m）に描く。線や模様は立ち絵の画素の位置に描いてから、網の表面へ写す。上着は paint_jacket.py。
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
from bake import Bake, poly_dist                    # noqa: E402
from cloth import *                                 # noqa: E402
from cloth import FAST, OFF                         # noqa: E402
from paint_jacket import jacket                     # noqa: E402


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
    # えり元のたるみと、ファスナーの下の端へ寄るしわ（立ち絵の画素の位置）
    F, K = Folds(fx.shape), 1 / 1115.0
    for kind, pts, w, side, k, kw in (
            ('leaf', [(583, 442), (600, 464), (628, 484)], 11, -1, .46, dict(soft=1.0)),
            ('leaf', [(692, 441), (676, 470), (655, 492)], 11, 1, .44, dict(soft=1.0)),
            ('leaf', [(618, 463), (640, 468), (660, 459)], 6, 1, .24, dict(soft=1.0)),
            ('leaf', [(578, 604), (598, 664), (626, 728)], 15, -1, .60, dict(soft=.85)),
            ('leaf', [(694, 596), (668, 660), (643, 730)], 15, 1, .60, dict(soft=.85)),
            ('leaf', [(640, 634), (645, 690), (638, 752)], 9, -1, .45, dict(soft=.9)),
            ('leaf', [(612, 640), (622, 686), (634, 736)], 7, 1, .38, dict(soft=.9))):
        F.fold(fx * K, -fy * K, fr & b.ok, np.array(pts, float) * [K, -K], w * K, kind, side, k, **{**dict(line=0, lite=0), **kw})
    F.shade(.45 * smoothstep(640, 780, fy) * fr)
    F.paint(s, ('E4E7F6', 'BEC5E3'), ('C9CFEA', 'ABB3D8'), ('B4BCE0', '99A2CC'), ('FFFFFF', 'D8DDF0'))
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
    dens = size / 1.05
    x = p[..., 0]
    s = Sheet(size, '22355B', '141F40')
    # しわ: 軽い布が腰から下がる、脚ごとの縦のゆるいひだ。位置は (わきへの長さ, 高さ) m で、左右は少し変える
    F, z = Folds(x.shape), p[..., 2]
    for sg in (1, -1):
        for fr, rows in ((True, [
                ('leaf', [(.050, .838), (.056, .806), (.054, .768)], .0110, 1, .35, dict(line=0, soft=.9)),
                ('leaf', [(.060, .772), (.066, .750), (.064, .728)], .0120, 1, .50, dict(line=.2)),
                ('leaf', [(.104, .800), (.107, .764), (.100, .732)], .0100, 1, .50, dict(line=.2))]),
                (False, [
                ('leaf', [(.040, .846), (.046, .808), (.042, .768)], .0110, 1, .32, dict(line=0, soft=.9)),
                ('leaf', [(.092, .846), (.094, .806), (.086, .764)], .0110, 1, .38, dict(line=0, soft=.9)),
                ('leaf', [(.058, .778), (.063, .752), (.060, .728)], .0120, 1, .50, dict(line=.2)),
                ('leaf', [(.100, .786), (.106, .756), (.102, .730)], .0100, 1, .50, dict(line=.2))])):
            on = b.ok & ((n[..., 1] < 0) == fr) & (x * sg > 0)
            for kind, pts, w, side, k, kw in rows:
                q = np.array(pts) + [.004 * (sg < 0), -.003 * (sg < 0)]
                F.fold(np.abs(x), z, on, q, w, kind, side, k, **{**dict(line=.35, lite=.45), **kw})
    F.shade(.75 * smoothstep(.826, .862, z))                                # 上着のすその下
    F.shade(.35 * np.exp(-((np.abs(x) - .142) / .020) ** 2))
    F.paint(s, ('1A294B', '101938'), ('14213F', '0C1430'), ('0E1834', '090F26'), ('34507F', '1D2C54'), ('0B1430', '080E22'))
    # 前の真ん中と後ろの真ん中の縫い目
    s.put(band(np.abs(p[..., 0]), -1, .0007, dens), '0B1430', '080E22', alpha=.85)
    # わきの線: 切れ込みの頂点から腰へ
    G = np.array([r for r in m._legs if V[r[0], 0].mean() > 0][0])          # 左脚の行 × 列
    ap = V[G[-1][V[G[-1], 2].argmax()]]
    t = np.radians(np.linspace(-20, 30, 201))
    a0 = np.degrees(t[np.abs(B.pelvis(.785, t, .0125)[:, 1] - ap[1]).argmin()])
    zz = np.linspace(.783, .905, 40)
    a = np.radians(pchip([.783, .812, .845, .875, .905], [a0, a0 + (19 - a0) * .46, 19, 25, 30], zz))
    side = np.array([B.pelvis(z_, a_, .0125) for z_, a_ in zip(zz, a)], float)
    side[:, 0] += (ap[0] - side[0, 0]) * smoothstep(.802, .786, zz)        # 脚の筒は、腰より少し外にある
    ds = np.minimum(b.dist(side), b.dist(side * [-1, 1, 1]))
    W, WS = 'F6F7FC', 'C2C8E6'
    A = Art(0, 0, 1, 1, size)                                              # いちばん下の段がちょうど白いふち
    hem = A.polys([np.stack([q[:, 0], 1 - q[:, 1]], 1) for q in m._last]) / 255.
    top = [np.stack([q[:len(q) // 2, 0], 1 - q[:len(q) // 2, 1]], 1) for q in m._last]
    s.put(np.maximum(A.lines(top, .0100, smooth=False) / 255., band(ds, -1, .0048)), '0A1024', '070B1A')
    s.put(np.maximum(hem, band(ds, -1, .0040)), W, WS)
    s.save(out, 'Shorts')


def compression(out, size):
    """薄い伸びる布。太ももの前の真ん中に縦のやわらかいつや、すその折り返しは 2 本針の縫い目、わきに平らな縫い目。"""
    import bottoms as B
    m = B.compression()
    left = [np.asarray(m.v)[f][:, 0].mean() > 0 for f in m.f]
    b = Bake(m, size, faces=lambda i: left[i], up=2)                       # 左右で同じ絵なので、左脚の側だけを写す
    p = b.p
    z = p[..., 2]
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


SKIN = 'FFDCC5'                                                     # 顔の肌（paint_face）と同じ色


def shaded(c):
    """肌の明るい色から影の色を作る（paint_face の shade_of と同じ式）。"""
    v = np.array([int(c[k:k + 2], 16) for k in (0, 2, 4)]) / 255
    v = np.clip(v * (.945, .775, .77) + (-.004, .015, .017), 0, 1)
    return '%02X%02X%02X' % tuple(int(round(x * 255)) for x in v)


def skin(out, size):
    import limbs as L
    s = Sheet(size, SKIN, shaded(SKIN))
    put = lambda m, c, alpha=1.0: s.put(m, c, shaded(c), alpha=alpha)      # 影の色は、顔の絵（paint_face）と同じ式で決める。別々に決めると、首や手首の境目で色がずれる
    l = L.leg()
    b = Bake(l, size, up=2)
    q = to_px(b.p)
    X, Y = q[..., 0] - 13, q[..., 1]
    fr = (b.n[..., 1] < 0) & b.ok
    z = b.p[..., 2]
    # ひざ: ほのかな赤みのぼかしと、皿の下のごく短い線だけ（硬い影を描くと、傷に見える。HoYoverse の素足のモデルも、どれもこの描き方。docs/26 の 2.6）
    ph = np.arctan2(-(b.p[..., 1] - (-.028)), b.p[..., 0] - .079)
    kn = bump(z, .487, .062) * np.exp(-((ph - np.pi / 2) / .95) ** 2) * b.ok
    put(kn, 'FFC3AB', alpha=.62)
    A = Art(630, 1280, 800, 1420, 6)
    cap = cv2.GaussianBlur(A.polys([[(676, 1300), (690, 1297), (703, 1303), (707, 1318), (701, 1332), (688, 1336), (677, 1328), (672, 1313)]]).astype(np.float32), (0, 0), 24)
    put(A.read(cap, X, Y) * fr, 'FFE3D0', alpha=.55)                       # 皿のふくらみ（ほんの少し明るく）
    low = cv2.GaussianBlur(A.polys([[(676, 1330), (688, 1340), (702, 1336), (708, 1326), (708, 1344), (696, 1356), (684, 1350)]]).astype(np.float32), (0, 0), 16)
    put(A.read(low, X, Y) * fr, 'F2AE98', alpha=.62)                       # 皿の下のくぼみ
    put(A.read(A.lines([[(681, 1335), (688, 1341), (697, 1341)]], .8), X, Y) * fr, 'D98E7C', alpha=.7)
    # ひざの裏: 上下にぼけた赤みと、曲げ目の細い線（ふちのくっきりした面にすると、あざに見える）
    hol = np.exp(-((ph + np.pi / 2) / .62) ** 2) * b.ok
    put(hol * np.exp(-((z - .503) / .021) ** 2), 'F5B7A1', alpha=.55)
    fold = .5035 + .0030 * ((ph + np.pi / 2) / .5) ** 2
    put(hol ** 2 * np.exp(-((z - fold) / .0011) ** 2), 'E39C88', alpha=.55)
    # 太ももの上（すその影）
    put(b.ok * smoothstep(.6805, .6858, z), 'F0AE97', alpha=.85)         # 薄い布なので、すその影は細くやわらかく
    put(b.ok * np.clip((.226 - z) * 300, 0, 1), 'F3B59E', alpha=.7)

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
    # 手のひらの赤みは、展開図の島のふちで 0、内側へ 6 mm で満ちる（ふちまで塗ると、親指の付け根に四角い継ぎ目が出る）。しわは描かない（指を開いたときに不自然に見える）
    h, on = L.hand(), np.zeros((size, size), np.uint8)
    for i in range(len(h.f)):
        q = np.asarray(h.uv[i], float)
        if q[:, 0].min() > .752 and q[:, 1].max() < .50:
            cv2.fillPoly(on, [np.round(np.stack([q[:, 0] * size - .5, (1 - q[:, 1]) * size - .5], 1)).astype(np.int32)], 1)
    mm = (a1 - a0) / (.235 * size)
    put(smoothstep(.6, 6.5, cv2.distanceTransform(on, cv2.DIST_L2, 5) * mm), 'FFD0B6', alpha=.6)
    for k, j in HM._J.items():
        c = (46.0, 8.0) if k == 'Thumb' else (j[0][1] * 1.24, j[0][0])
        q = np.array(j, float)
        at_ = c[1] + np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        near = isl * (np.abs(a - c[0]) < 8.3)
        put(near * smoothstep(at_[3] - 20, at_[3] - 2, l), 'FBBBA2', alpha=.55)          # 指先の赤み
        for i in (1, 2):
            put(back * np.exp(-((l - at_[i]) / 4.5) ** 2 - ((a - c[0]) / 5.5) ** 2) * smoothstep(7.2, 4.0, np.abs(a - c[0])), 'FCC4AC', alpha=.55)     # 関節の赤み
    # つめ（甲の島の空いた角に 1 枚。5 本の指で使い回す）
    x0, x1, y0, y1 = HM.NAIL_BOX
    na, nl = (a - (x0 + x1) / 2) / ((x1 - x0) / 2), (l - y0) / (y1 - y0)
    on = (u < .752) & (np.abs(na) < 1.15) & (nl > -.08) & (nl < 1.08) & (v < .50)
    put(on * 1.0, 'FFE4DA')
    put(on * smoothstep(.70, 1.0, np.maximum(np.abs(na), 1 - nl * 2.2)), 'F6B9A6', alpha=.9)
    put(on * smoothstep(.80, .90, nl), 'FFF3EC', alpha=.7)
    put(on * (np.abs(na + .35) < .16) * smoothstep(.15, .3, nl) * smoothstep(.75, .6, nl), 'FFFFFF', alpha=.45)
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
