"""肌（顔・首・手・脚）と、目まわりの絵。立ち絵の画素の位置を、そのまま面の上に写して描く。"""
import sys
import cv2
import numpy as np
from srkit import *
from canvas import Canvas, rgb
import head as H
import eyes as E

OUT = sys.argv[1] if len(sys.argv) > 1 else 'textures'
SKIN = 'FFF3ED'                                                     # 肌の色。手と足首（paint_wear）も同じ色を使う
SKIN_SHADE = (.935, .848, .872), (-.002, .002, .003)                # 影の色 = 肌の色 × 左 + 右
NECK = (.905, .790, .812)                                          # あごの下と首に掛ける色（立ち絵では、首はあごの影の中）


def fuv(pts, side=1):
    """立ち絵の画素（絵の左右どちらか）→ 顔の UV。"""
    p = np.asarray(pts, float)
    h = p[:, 0] - H.FACE_PX
    q = H.face_px(np.abs(h), p[:, 1])
    q[:, 0] *= np.sign(np.where(h == 0, 1, h))
    return H.face_uv(q)


def both(pts):
    """中心線からの距離 h で書いた線を、左右の両方で返す。"""
    p = np.asarray(pts, float)
    return [fuv(np.stack([H.FACE_PX + s * p[:, 0], p[:, 1]], 1)) for s in (1, -1)]


def skin():
    c = Canvas(2048, SKIN)
    # 前髪のすぐ下の影（立ち絵と同じく、房の少し下へずれた帯）
    import hair as HR
    w, k = c.w, 6                                  # 立ち絵の 1 画素を k 点で描いた覆い
    X0, Y0, X1, Y1 = 500, 80, 770, 330
    hm = np.zeros(((Y1 - Y0) * k, (X1 - X0) * k), np.uint8)
    for L, R in HR.edges_px():
        cv2.fillPoly(hm, [np.round((np.vstack([L, R[::-1]]) + (3.0, 7.0) - (X0, Y0)) * k * 16).astype(np.int32)], 255, cv2.LINE_AA, 4)
    gx, gy = np.meshgrid(np.arange(X0, X1, 1.0), np.arange(Y0, Y1, 1.0))
    ok = np.abs(gx - H.FACE_PX) < 84
    uvg = fuv(np.stack([np.clip(gx, H.FACE_PX - 84, H.FACE_PX + 84).ravel(), gy.ravel()], 1)).reshape(gx.shape + (2,))
    # UV の格子の四角ごとに、覆いの濃さを写す
    u0, v0 = int(uvg[..., 0].min() * w), max(int((1 - uvg[..., 1].max()) * w), 0)
    u1, v1 = int(uvg[..., 0].max() * w) + 1, int((1 - uvg[..., 1].min()) * w) + 1
    from scipy.interpolate import griddata
    st = 3
    P0 = np.stack([uvg[::st, ::st, 0].ravel() * w, (1 - uvg[::st, ::st, 1].ravel()) * w], 1)
    keep = ok[::st, ::st].ravel()
    yy, xx = np.mgrid[v0:v1:4, u0:u1:4]
    px_ = griddata(P0[keep], np.stack([gx[::st, ::st].ravel(), gy[::st, ::st].ravel()], 1)[keep], (xx, yy), method='linear', fill_value=-1e4)
    px_ = cv2.resize(px_.astype(np.float32), (u1 - u0, v1 - v0), interpolation=cv2.INTER_LINEAR)
    m = cv2.remap(hm, (px_[..., 0] - X0) * k, (px_[..., 1] - Y0) * k, cv2.INTER_LINEAR, borderValue=0).astype(np.float32) / 255
    # 目より下のほほとこめかみには落とさない（横から見たとき、切れはしが帯になって見える）。頬より外は、生え際まで続ける
    ah = np.abs(px_[..., 0] - H.FACE_PX)
    lim = np.interp(ah, [0, 25, 33, 60, 84], np.array([400, 400, 240, 234, 226]) + H.EYE_DY)
    m = np.where(ah < 84, m, 0) * np.clip((lim - px_[..., 1]) * 3 + .5, 0, 1)
    full = np.zeros((w, w), np.float32)
    full[v0:v1, u0:u1] = m
    for s_ in (1, -1):
        e = fuv([(H.FACE_PX + s_ * a_, b_) for a_, b_ in ((80, 100), (80, 160), (80, 226.5 + H.EYE_DY), (84, 226 + H.EYE_DY))])
        far = .5 + s_ * .36
        full = np.maximum(full, c.poly([tuple(q_) for q_ in e] + [(far, e[-1][1] + .02), (far, e[0][1])]))
    # 影は、髪のきわほど濃く、ふちへ向けて消える（一様に塗ると、斜めから見たとき額に四角い帯が見える。2027-01-02 の指摘）
    d = cv2.distanceTransform((full > .5).astype(np.uint8), cv2.DIST_L2, 5)
    full = c.blur(full * np.clip(d / (.030 * w), 0, 1) ** .8, 6)
    c.put(full, 'E9BDB8', .15)
    # 頬の赤み
    for uv in both([(53.5, 283 + H.EYE_DY * .8)]):
        c.put(c.blur(c.ellipse(uv[0], (.040, .022)), 26), 'FF9DA2', .125)
        side = np.sign(uv[0][0] - .5)
        c.put(c.blur(c.ellipse((.5 + side * .345, uv[0][1] - .045), (.045, .060)), 46), 'F2B9B4', .13)     # 耳と首へ向けて、なだらかに温かい色へ
    # 鼻の先の赤みと、鼻の影の印
    n = fuv([(634.5, 284.5 + H.NOSE_DY)])[0]
    c.put(c.blur(c.ellipse(n, (.0100, .0085)), 10), 'F3B3A8', .27)
    # 二重の線（eyes.fold）の、内の端のやわらかい赤み
    at = lambda *q: [(a_, b_ + H.EYE_DY) for a_, b_ in q]                       # 目の倍率を掛けない、そのままの画素
    for uv in both(at((27.2, 248.4), (32.6, 242.2), (40.6, 238.4), (46.0, 238.6), (36.6, 243.6), (29.2, 250.0))):
        c.put(c.blur(c.poly(uv, True), 5), 'EE9A92', .58)
    # 上まぶたの、うすい藤桃色（立ち絵の、二重の線と眉の間のくもり。外のはしは、まつげの紫へ続ける）
    for uv in both(at((25.5, 247.5), (29.5, 237.0), (40.0, 229.5), (56.0, 227.0), (72.0, 230.5), (84.0, 238.0), (80.0, 242.0), (66.0, 237.5), (50.0, 236.0), (38.0, 239.0), (29.0, 247.0))):
        c.put(c.blur(c.poly(uv, True), 9), 'CF8FA6', .25)
    for uv in both(at((66.0, 236.5), (78.0, 236.5), (90.0, 241.5), (88.0, 246.5), (78.0, 243.5), (68.0, 240.0))):
        c.put(c.blur(c.poly(uv, True), 7), '9A6CC4', .20)
    # 下まぶたのまわりの、うすい橙桃色（立ち絵の目元の化粧）
    for uv in both(H.eye((36, 262.0), (43, 265.6), (52, 267.0), (61, 266.4), (69, 263.0), (76, 257.4), (81.5, 250.6), (80, 257.0), (73.0, 264.0), (62.4, 268.4), (52, 269.2), (42, 267.2))):
        c.put(c.blur(c.poly(uv, True), 4), 'F0826E', .46)
    # 唇のうすい色
    lp = lambda q: fuv([(H.FACE_PX + a_, b_ + H.MOUTH_DY) for a_, b_ in q])
    up_ = [(0, 314.6), (4.5, 313.4), (10, 314.4), (17.0, 314.6), (10, 317.4), (0, 318.4), (-10, 317.4), (-17, 314.6), (-10, 314.4), (-4.5, 313.4)]
    lo_ = [(-15.5, 315.9), (0, 318.6), (15.5, 315.9), (9.5, 321.6), (0, 323.6), (-9.5, 321.6)]
    c.put(c.blur(c.poly(lp(up_), True), 3.0), 'F0998F', .32)
    c.put(c.blur(c.poly(lp(lo_), True), 3.0), 'F3A096', .34)
    # 下唇の光と影（口の線は、口の形と一緒に動く網 eyes.mouth_line）
    # 網は笑顔の開いた口（MOUTH_BOT）で割り付けてあるので、下唇の肌は、絵ではその下のふちから始まる
    low = [(-15.0, 322.6), (-7.5, 326.2), (0, 327.0), (7.5, 326.2), (15.0, 322.6), (9.6, 329.6), (0, 331.8), (-9.6, 329.6)]
    c.put(c.blur(c.poly(lp(low), True), 3.4), 'EE948E', .34)
    c.put(c.blur(c.ellipse(fuv([(635.5, 328.6 + H.MOUTH_DY)])[0], (.0046, .0011)), 1.6), 'FFEDE6', .55)
    # 耳: ふち（耳輪）の内側の線、くぼみの影、内側の山（対耳輪）、耳の穴の前の小さな出っぱり
    ear = lambda q: [(.905 + .030 * 1.9 * a, .10 + (1.409 - 1.38 + .056 * b) * 1.9) for a, b in q]
    rim = [(-.27, .10), (-.24, .24), (-.12, .36), (.08, .385), (.24, .28), (.30, .08), (.23, -.10), (.11, -.25), (-.04, -.33), (-.17, -.30), (-.20, -.17), (-.13, -.05), (-.20, .02)]
    c.put(c.blur(c.poly(ear(rim), True), 1.2), 'F3CDC4', 1)
    c.put(c.blur(c.poly(ear([(-.20, .14), (-.13, .26), (.02, .31), (.13, .25), (.05, .19), (-.04, .11), (-.10, .04)]), True), 1.6), 'EDBEB4', .95)
    c.put(c.blur(c.poly(ear([(-.12, .01), (-.02, .05), (.09, -.01), (.10, -.12), (.02, -.22), (-.09, -.24), (-.13, -.15), (-.07, -.08)]), True), 1.4), 'E8B4AB', 1)
    c.put(c.line(ear([(.17, .22), (.215, .07), (.17, -.09), (.07, -.24)]), [3, 9, 9, 4], True, (.2, .2)), SKIN, .9)
    c.put(c.line(ear([(.15, .20), (.04, .13), (-.05, .06)]), [6, 7, 3], True, (.3, .2)), SKIN, .85)
    c.put(c.line(ear(rim[:8]), [1.2, 2.2, 2.6, 2.6, 2.6, 2.4, 1.8, 1.0], True, (.1, .1)), 'A56A66')
    c.put(c.line(ear([(-.19, .03), (-.13, -.04), (-.18, -.14), (-.15, -.25)]), [1.0, 2.4, 2.2, .8], True, (.2, .2)), 'A56A66')
    c.put(c.line(ear([(-.02, .06), (.08, .0), (.105, -.11), (.03, -.225)]), [.8, 2.0, 2.0, .8], True, (.2, .2)), 'C08474')
    return c


def neck_shade(c):
    """あごの下は、光の向きにかかわらず影の色にする（首をかしげたとき、あごのすぐ下に細い光の筋が出ないように）。"""
    a, b = H.neck_band(1.2965, 1.312)
    wide = lambda q: np.vstack([(1 - q[::-1, 0:1]) * (1, 0) + q[::-1] * (0, 1), q])     # 左右をつないだ 1 本の線
    m = c.poly([tuple(k) for k in np.vstack([wide(a), wide(b)[::-1]])])
    u = np.abs((np.arange(c.w) + .5) / c.w - .5)[None] / .36 * 90                                     # 正面からの角度
    w = np.clip((u - 32) / 34, 0, 1).astype(np.float32)
    return c.blur(m, 3.2) * (1 - w) + c.blur(m, 7.5) * w                                             # 正面のあごの線ははっきり、耳の下へ向けては少しだけなだらかに


def shaded(c):
    """明るい色 1 つから、影の色を作る（shade_of と同じ式）。"""
    v = np.clip(rgb(c) * np.array(SKIN_SHADE[0]) + np.array(SKIN_SHADE[1]), 0, 1)
    return '%02X%02X%02X' % tuple(int(round(x * 255)) for x in v)


def shade_of(c, mul, add):
    """影の色の絵。明るい色に掛けて、少し青みか赤みを足す。"""
    s = Canvas.__new__(Canvas)
    s.n, s.w = c.n, c.w
    s.a = np.clip(c.a * np.array(mul, np.float32) + np.array(add, np.float32), 0, 1)
    return s


# ---------- 目 ----------

def reg(name):
    return lambda u, v: E.at_uv(name, u, v)


def _region(c, name):
    """区画の画素の範囲と、区画の中を -1〜1（右・下が正）とした座標。"""
    x0, y0, x1, y1 = E.ATLAS[name]
    i0, i1, j0, j1 = (int(round(k * c.w)) for k in (y0, y1, x0, x1))
    y, x = np.mgrid[i0:i1, j0:j1].astype(np.float32) + .5
    return (slice(i0, i1), slice(j0, j1)), (x / c.w - x0) / (x1 - x0) * 2 - 1, (y / c.w - y0) / (y1 - y0) * 2 - 1


def _st(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def _ramp(v, stops):
    """値 v を、(位置, 色) の列で色にする。"""
    p = np.array([q[0] for q in stops], np.float32)
    k = np.array([rgb(q[1]) for q in stops])
    return np.stack([np.interp(v, p, k[:, i]) for i in range(3)], -1).astype(np.float32)


def iris(c):
    """虹彩。立ち絵の配色（上は深い青紫、下へ明るい紫、いちばん下に桃色の照り返し）のまま、作りを整える:
    濃いふち、中心から外へ伸びる細い筋、ひとみ、上まぶたの影、下の三日月の照り返し。"""
    box, x, y = _region(c, 'iris')
    r, th = np.hypot(x, y), np.arctan2(y, x)
    ell = lambda cx, cy, rx, ry, deg=0: np.hypot(((x - cx) * np.cos(np.radians(deg)) + (y - cy) * np.sin(np.radians(deg))) / rx,
                                                 (-(x - cx) * np.sin(np.radians(deg)) + (y - cy) * np.cos(np.radians(deg))) / ry)
    a = _ramp(y, [(-1, '0D0630'), (-.50, '170D56'), (-.16, '22158A'), (.14, '3520B8'), (.44, '5C38E0'), (.74, '8E5CF6'), (1, '7E46E6')])

    def mix(m, col, k=1.0):
        nonlocal a
        q = np.clip(m * k, 0, 1)[..., None]
        a = a * (1 - q) + (rgb(col) if isinstance(col, str) else col) * q
    # 中心から外へ伸びる筋（太い筋と細い筋。長さもばらつかせる）
    rnd = np.random.default_rng(6)
    n1 = sum(rnd.uniform(.5, 1) * np.cos(k * th + rnd.uniform(0, 6.28)) for k in (13, 17, 22, 29))
    n2 = sum(rnd.uniform(.5, 1) * np.cos(k * th + rnd.uniform(0, 6.28)) for k in (41, 53, 67, 79))
    n1, n2 = n1 / 2.2, n2 / 2.2
    env = _st(.30, .52, r) * (1 - _st(.84, .94, r))
    low = _st(-.35, .35, y)
    mix(_st(.15, .9, n1) * env * (.25 + .75 * low), 'CFA8FF', .26)
    mix(_st(.2, 1.0, -n1) * env, '3A1C9C', .34)
    mix(_st(.45, .95, n2) * env * (1 - _st(.62 + .12 * n1, .80 + .12 * n1, r)) * (.3 + .7 * low), 'E6CCFF', .30)
    mix(_st(.55, 1.0, -n2) * env, '2C1580', .30)
    # 上まぶたの影（下のふちは、まぶたと平行な弧）
    sh = 1 - _st(-.06, .05, y - (.05 + .20 * x * x))
    mix(sh, '1A0F55', .56)
    # 影の中の、青紫の照り返し
    mix(1 - _st(.55, 1.05, ell(.30, -.52, .46, .24, 26)), '6257DC', .38)
    mix(1 - _st(.55, 1.05, ell(-.52, -.18, .16, .34, 14)), '4A39C4', .34)
    # 下の三日月の照り返しと、黄緑
    cres = np.exp(-((ell(0, -.10, 1.0, 1.0) - .86) / .13) ** 2) * _st(.10, .62, y)
    mix(cres, 'C790FF', .66)
    mix(1 - _st(.45, 1.05, ell(.02, .68, .34, .14)), 'FFB3E4', .70)
    # ひとみ（縦長の楕円。下に、奥の明るさが少しだけ透ける）
    p = ell(0, .01, .235, .335)
    mix(np.exp(-((p - 1.12) / .16) ** 2) * low, 'C98BFF', .50)
    mix(1 - _st(.93, 1.05, p), _ramp(y, [(-.34, '0A0524'), (.02, '150A3E'), (.34, '33187C')]))
    mix(1 - _st(.30, 1.0, ell(0, .17, .10, .13)), '8A4BE0', .60)
    # 濃いふち（上は太く紺、下は細く青緑）
    w = .13 - .055 * _st(-.2, .9, y)
    mix(_st(1 - w * 1.45, 1 - w * .62, r), _ramp(y, [(-1, '0E0730'), (0, '24105E'), (1, '5B2BA8')]))
    # 白い光（立ち絵の目の特徴。2026-12-24 の要望で少しだけ強めた）: ひとみの中の縦の淡い光と、下のふちの左右に斜めに入る小さな光
    q = ell(0, .025, .092, .222)
    mix(1 - _st(.66, 1.04, q), _ramp(y, [(-.22, 'FFFFFF'), (.08, 'F6ECFF'), (.26, 'CFA8F2')]), .92)
    for cx, cy, rx, ry, deg, k in ((-.615, .435, .185, .070, -38, .97), (-.430, .690, .120, .052, -28, .92), (.690, .150, .135, .056, 62, .95)):
        c_, s_ = np.cos(np.radians(deg)), np.sin(np.radians(deg))
        X, Y = ((x - cx) * c_ + (y - cy) * s_) / rx, (-(x - cx) * s_ + (y - cy) * c_) / ry
        mix(1 - _st(.80, 1.08, (np.abs(X) ** 1.5 + np.abs(Y) ** 1.5) ** (1 / 1.5)), 'FFFCFF', k)
    mix(1 - _st(.7, 1.1, ell(.13, .76, .036, .030)), 'FFF2FC', .85)
    c.a[box] = a


def eyes():
    c = Canvas(2048, 'FFFFFF')
    c.a[:] = rgb('F9FAFF')
    iris(c)
    # 白目: 上まぶたの影（まつげに近いほど濃い）、目頭の赤み
    box, u, v = _region(c, 'sclera')
    h, py = E.SCLERA_H[0] + (u + 1) / 2 * (E.SCLERA_H[1] - E.SCLERA_H[0]), 227 + H.EYE_DY + (v + 1) / 2 * 50
    lid = np.interp(h, *np.array(spline(H.EYE_TOP, 80)).T)                                        # 上まぶたのふちの高さ
    d = py - lid
    edge = 3.8 + 1.8 * _st(52, 71, h) + 1.2 * _st(39, 29, h)
    q = (1 - _st(edge - .7, edge + .7, d))[..., None]
    a = np.empty(h.shape + (3,), np.float32)
    a[:] = rgb('FBFCFF')
    a = a * (1 - q) + _ramp(d, [(0, 'A9B0D4'), (4.5, 'C3C9E4'), (8, 'CED3EA')]) * q
    q = (_st(31.6, 25.6, h) * .50)[..., None]
    a = a * (1 - q) + rgb('F2B9B0') * q
    c.a[box] = a
    for r in ('light', 'light2'):
        x0, y0, x1, y1 = E.ATLAS[r]
        c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), 'FFFFFF')
    # 上まつげ。縦の陰影は付けない（付けると丸い棒に見える。2026-12-24 の指摘）。上の層は、両端にだけ茶と青緑をゆるく乗せた炭色の面。下の層と毛の束は、ほぼ黒の平塗り
    box, u, v = _region(c, 'lash')
    u, v = (u + 1) / 2, (v + 1) / 2
    INK = '150F22'
    lo = _ramp(u, [(0, '4A2634'), (.08, '2C1828'), (.20, INK), (.80, INK), (.93, '241444'), (1, '331B62')])
    # 上の層の色は、横にだけ変わる: 目頭の側に茶、真ん中に軽い白、目尻の側に青緑（2026-12-24 の要望）。毛の流れに沿って斜めに倒す
    d = u + (v - .30) * .055
    up = _ramp(d, [(0, '85484E'), (.07, '693844'), (.17, '432B3C'), (.28, '2C2338'), (.37, '302842'), (.64, '291F3E'), (.74, '35225C'), (.86, '40267A'), (1, '55319E')])
    q = (np.exp(-((d - .468) / .066) ** 2) * .20)[..., None]
    up = up * (1 - q) + rgb('B9B4DC') * q
    # 毛の筋: 照りの中の明るい筋 3 本と、分け目の暗い筋（真ん中・目頭・目尻。先へ細い）
    for x, w, y0, y1, col, k in ((.440, .0050, .11, .60, 'D9D6F2', .26), (.468, .0072, .10, .66, 'E4E1F8', .44), (.502, .0042, .12, .58, 'D9D6F2', .24),
                                 (.453, .0034, .08, .66, '2B2A34', .70), (.488, .0040, .08, .66, '2B2A34', .70), (.405, .0030, .08, .50, '1B1922', .55),
                                 (.545, .0034, .08, .55, '1B1922', .55)):
        f = np.clip((v - y0) / (y1 - y0), 0, 1)
        q = (_st(1.25, .6, np.abs(d - x) / np.maximum(w * np.maximum(np.sin(np.pi * f), 0) ** .8, 1e-4)) * (f > 0) * (f < 1) * k)[..., None]
        up = up * (1 - q) + rgb(col) * q
    for u0, u1, y0, y1, w, col, k in ((.02, .24, .40, .34, .040, '2A1822', .60), (.79, .99, .34, .30, .035, '20103E', .65), (.84, .985, .47, .44, .022, 'B58CF5', .35)):
        f = np.clip((u - u0) / (u1 - u0), 0, 1)
        q = (_st(1.2, .5, np.abs(v - y0 - (y1 - y0) * f) / np.maximum(w * np.sin(np.pi * f), 1e-4)) * (f > 0) * (f < 1) * k)[..., None]
        up = up * (1 - q) + rgb(col) * q
    # 上のふちの細い暗い線
    q = (_st(.095, .075, v) * .95)[..., None]
    up = up * (1 - q) + _ramp(u, [(0, '432430'), (.25, INK), (.80, INK), (1, '2C1758')]) * q
    k = (v > .655)[..., None]
    c.a[box] = np.where(k, lo, up)
    # 毛の束: 平塗りの黒。先にだけ、わずかに青緑
    box, u, v = _region(c, 'spike')
    u, v = (u + 1) / 2, (v + 1) / 2
    a = _ramp(u, [(0, INK), (.60, INK), (1, '2A1650')])
    q = (_st(.09, .04, np.abs(v - .30 - .10 * u)) * _st(.10, .28, u) * _st(.86, .60, u) * .45)[..., None]         # 内のふちの近くに細い光を 1 本
    c.a[box] = a * (1 - q) + rgb('5E4F86') * q
    # 目尻のくさび: 黒から、下の先へ向けて赤茶へ
    box, u, v = _region(c, 'lash_side')
    u, v = (u + 1) / 2, (v + 1) / 2
    a = _ramp(u + .12 * (.5 - v), [(0, '1F123C'), (.10, '1C1326'), (.26, '341A26'), (.48, '62302F'), (.76, '9A5140'), (1, 'C07C60')])
    q = (_st(.60, .98, v) * .35)[..., None]
    c.a[box] = a * (1 - q) + rgb('1C1216') * q
    # 下まぶたの線（目尻は濃い茶、目の真ん中へ向けて明るく）
    for name in ('lash_low', 'line'):
        f = reg(name)
        x0, y0, x1, y1 = E.ATLAS[name]
        c.grad(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '3A1D1B', '9A574B', f(0, .5), f(1, .5))
    x0, y0, x1, y1 = E.ATLAS['fold']
    c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '97545A')
    x0, y0, x1, y1 = E.ATLAS['lid']
    f = reg('lid')                                                  # まぶたのふち: 左が影になった肌の色、右が目頭の肌の色
    c.grad(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), 'D98F80', 'FCE0D6', f(.2, .5), f(.8, .5))
    x0, y0, x1, y1 = E.ATLAS['brow']
    c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '2A2034')
    # 歯: 真っ白に、上のふちの影と、口の端の短い線だけ
    f = reg('teeth')
    c.grad(c.poly([f(0, 0), f(1, 0), f(1, .10), f(0, .10)]), 'D9D6E6', 'FFFFFF', f(.5, 0), f(.5, .10))
    for s in (0, 1):
        g = lambda u, v: f(u if s == 0 else 1 - u, v)
        c.put(c.line([g(.06, .30), g(.12, .37), g(.19, .39)], 4, True, (.2, .2)), 'B9A9B4')
    # 口の中と舌
    x0, y0, x1, y1 = E.ATLAS['mouth']
    f = reg('mouth')
    b = c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)])
    c.put(b, '571B1D')
    c.put(np.minimum(b, c.blur(c.ellipse(f(.5, .5), (.13, .08)), 20)), '6E2428')
    x0, y0, x1, y1 = E.ATLAS['tongue']
    f = reg('tongue')
    c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), 'E98480')
    c.put(c.line([f(.5, .05), f(.5, .7)], 10, False, (.3, .1)), 'D86F70', .6)
    # 区画のふちの色を外へ広げる（縮小したときに、まわりの下地の色が細い部品のふちに灰色でにじまないように）
    k = int(.0045 * c.w)
    for x0, y0, x1, y1 in E.ATLAS.values():
        i0, i1, j0, j1 = (int(round(q * c.w)) for q in (y0, y1, x0, x1))
        a = c.a[i0 + 2:i1 - 2, j0 + 2:j1 - 2]
        c.a[i0 - k:i1 + k, j0 - k:j1 + k] = np.pad(a, ((k + 2, k + 2), (k + 2, k + 2), (0, 0)), mode='edge')
    return c


def cornea():
    """角膜の絵（VRM の材質用）。色は白、見えるのは不透明度だけ: 上の細い三日月の光沢、下の淡い照り返し、ふちのうすい膜。"""
    from PIL import Image
    n = 256
    y, x = (np.mgrid[0:n, 0:n] + .5) / n * 2 - 1
    r = np.hypot(x, y)
    s = lambda a, b, v: np.clip((v - a) / (b - a), 0, 1) ** 2 * (3 - 2 * np.clip((v - a) / (b - a), 0, 1))
    in_ = s(1.0, .955, r)
    top = s(.94, .84, r) * s(.66, .82, np.hypot(x * .96, y - .10)) * s(-.05, -.55, y) * .20
    low = s(.93, .80, r) * s(.62, .84, np.hypot(x, y + .10)) * s(.25, .70, y) * .13
    film = .012 + .035 * s(.70, 1.0, r)
    a = np.clip(np.maximum(np.maximum(top, low), film) * in_, 0, 1)
    c = np.dstack([np.full((n, n), 232), np.full((n, n), 246), np.full((n, n), 255), a * 255]).round().astype(np.uint8)
    Image.fromarray(c, 'RGBA').save(OUT + '/VRM_ST_Cornea.png')


if __name__ == '__main__':
    import os
    os.makedirs(OUT, exist_ok=True)
    s = skin()
    d = shade_of(s, *SKIN_SHADE)
    k = neck_shade(s)[..., None]
    s.a *= 1 - k * (1 - np.array(NECK, np.float32))
    d.a *= 1 - k * (1 - np.array([.955, .915, .935], np.float32))
    s.save(OUT + '/T_ST_Face_BaseColor.png')
    d.save(OUT + '/T_ST_Face_ShadeColor.png')
    eyes().save(OUT + '/T_ST_Eyes_BaseColor.png')
    cornea()
