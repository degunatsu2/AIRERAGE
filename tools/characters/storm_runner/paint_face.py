"""肌（顔・首・手・脚）と、目まわりの絵。立ち絵の画素の位置を、そのまま面の上に写して描く。"""
import sys
import cv2
import numpy as np
from srkit import *
from canvas import Canvas, rgb
import head as H
import eyes as E

OUT = sys.argv[1] if len(sys.argv) > 1 else 'textures'
LEFT, RIGHT = 1, -1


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
    c = Canvas(2048, 'FFD6BA')
    px = 4.2                                       # 立ち絵の 1 画素の大きさ
    # 前髪のすぐ下の影（立ち絵と同じく、房の少し下へずれた帯）
    import hair as HR
    w, k = c.w, 6                                  # 立ち絵の 1 画素を k 点で描いた覆い
    X0, Y0, X1, Y1 = 500, 80, 770, 330
    hm = np.zeros(((Y1 - Y0) * k, (X1 - X0) * k), np.uint8)
    for q in HR.BANGS[:-2]:
        L, R = spline(q['L'], 60), spline(q['R'], 60)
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
    c.put(full, 'E99C8D', .92)
    # 頬の赤み
    for uv in both([(56.5, 283 + H.EYE_DY * .8)]):
        c.put(c.blur(c.ellipse(uv[0], (.040, .022)), 26), 'FF9F8E', .40)
    # 鼻の先の赤みと、鼻の影の印
    n = fuv([(634.5, 284.5 + H.NOSE_DY)])[0]
    c.put(c.blur(c.ellipse(n, (.0125, .0125)), 3), 'FDB4A0', .62)
    # 二重の線
    for uv in both(H.down([(62.0, 222.0), (56.0, 220.8), (49.0, 221.0), (41.5, 222.8), (34.0, 226.4)], H.EYE_DY)):
        c.put(c.line(uv, [1.5, 3.6, 4.4, 5.0, 6.5, 2.0], True, (.1, .1)), 'B5604E')
    # 眉の下の影
    for uv in both(H.down([(36.5, 212.5), (32.5, 214.6), (29.0, 217.4), (31.0, 219.0), (36.0, 217.6), (38.5, 214.6)], H.BROW_DY)):
        c.put(c.blur(c.poly(uv, True), 2), 'F8AD9A', .7)
    # 下唇の光と影（口の線は、口の形と一緒に動く網 eyes.mouth_line）
    c.put(c.blur(c.ellipse(fuv([(635.5, 334 + H.MOUTH_DY)])[0], (.010, .0042)), 4), 'F4A894', .55)
    c.put(c.blur(c.ellipse(fuv([(635.5, 331 + H.MOUTH_DY)])[0], (.0046, .0020)), 1.8), 'FFF1E4', .55)
    # 耳の中の影
    ear = lambda q: [(.905 + .030 * 1.9 * a, .10 + (1.409 - 1.38 + .056 * b) * 1.9) for a, b in q]
    rim = [(-.22, -.02), (-.21, .15), (-.10, .31), (.08, .36), (.25, .25), (.28, .05), (.19, -.12), (.07, -.26), (-.08, -.31), (-.15, -.17)]
    c.put(c.blur(c.poly(ear(rim), True), 1.5), 'EBA491', 1)
    c.put(c.blur(c.poly(ear([(-.18, -.02), (-.10, .10), (.05, .14), (.15, .02), (.07, -.17), (-.07, -.25), (-.13, -.13)]), True), 1.5), 'CF806E', 1)
    c.put(c.line(ear(rim[:7]), [2, 3.4, 4, 4, 4, 3.4, 1.5], True, (.1, .1)), '8E4A3E')
    c.put(c.line(ear([(-.06, .23), (.08, .24), (.17, .14), (.18, .0)]), [1, 2.6, 2.6, 1], True, (.2, .2)), 'B5604E')
    return c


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
    """虹彩。立ち絵の配色（上は紺、下は水色、いちばん下に黄緑の照り返し）のまま、作りを整える:
    濃いふち、中心から外へ伸びる細い筋、ひとみ、上まぶたの影、下の三日月の照り返し。"""
    box, x, y = _region(c, 'iris')
    r, th = np.hypot(x, y), np.arctan2(y, x)
    ell = lambda cx, cy, rx, ry, deg=0: np.hypot(((x - cx) * np.cos(np.radians(deg)) + (y - cy) * np.sin(np.radians(deg))) / rx,
                                                 (-(x - cx) * np.sin(np.radians(deg)) + (y - cy) * np.cos(np.radians(deg))) / ry)
    a = _ramp(y, [(-1, '151C55'), (-.50, '20408F'), (-.16, '1C68B4'), (.10, '129FC4'), (.40, '14CBCF'), (.72, '35E3CE'), (1, '2CCFC8')])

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
    mix(_st(.15, .9, n1) * env * (.25 + .75 * low), '9BF5EA', .34)
    mix(_st(.2, 1.0, -n1) * env, '0A4E94', .34)
    mix(_st(.45, .95, n2) * env * (1 - _st(.62 + .12 * n1, .80 + .12 * n1, r)) * (.3 + .7 * low), 'D2FFF4', .42)
    mix(_st(.55, 1.0, -n2) * env, '083F78', .30)
    # 上まぶたの影（下のふちは、まぶたと平行な弧）
    sh = 1 - _st(-.055, .035, y - (-.02 + .20 * x * x))
    mix(sh, '172062', .52)
    # 影の中の、青紫の照り返し
    mix(1 - _st(.55, 1.05, ell(.30, -.52, .46, .24, 26)), '6E7FDC', .62)
    mix(1 - _st(.55, 1.05, ell(-.52, -.18, .16, .34, 14)), '3F7FD0', .40)
    # 下の三日月の照り返しと、黄緑
    cres = np.exp(-((ell(0, -.10, 1.0, 1.0) - .86) / .13) ** 2) * _st(.10, .62, y)
    mix(cres, '8CFADC', .85)
    mix(1 - _st(.45, 1.05, ell(.02, .66, .40, .17)), 'DDF6A6', .92)
    # ひとみ（縦長の楕円。下に、奥の明るさが少しだけ透ける）
    p = ell(0, .01, .235, .335)
    mix(np.exp(-((p - 1.12) / .16) ** 2) * low, '7DF0E6', .50)
    mix(1 - _st(.93, 1.05, p), _ramp(y, [(-.34, '060B22'), (.02, '0A1838'), (.34, '123A66')]))
    mix(1 - _st(.30, 1.0, ell(0, .17, .10, .13)), '2FA0B8', .60)
    # 濃いふち（上は太く紺、下は細く青緑）
    w = .13 - .055 * _st(-.2, .9, y)
    mix(_st(1 - w * 1.45, 1 - w * .62, r), _ramp(y, [(-1, '080D2C'), (0, '0A2350'), (1, '0C5C74')]))
    # 白い光（立ち絵の目の特徴。2026-12-24 の要望で少しだけ強めた）: ひとみの中の縦の淡い光と、下のふちの左右に斜めに入る小さな光
    q = ell(0, .025, .092, .222)
    mix(1 - _st(.66, 1.04, q), _ramp(y, [(-.22, 'FFFFFF'), (.08, 'ECFCFA'), (.26, 'A4E2E4')]), .92)
    for cx, cy, rx, ry, deg, k in ((-.615, .435, .185, .070, -38, .97), (-.430, .690, .120, .052, -28, .92), (.690, .150, .135, .056, 62, .95)):
        c_, s_ = np.cos(np.radians(deg)), np.sin(np.radians(deg))
        X, Y = ((x - cx) * c_ + (y - cy) * s_) / rx, (-(x - cx) * s_ + (y - cy) * c_) / ry
        mix(1 - _st(.80, 1.08, (np.abs(X) ** 1.5 + np.abs(Y) ** 1.5) ** (1 / 1.5)), 'FCFFFF', k)
    mix(1 - _st(.7, 1.1, ell(.13, .76, .036, .030)), 'F2FFFA', .85)
    c.a[box] = a


def eyes():
    c = Canvas(2048, 'FFFFFF')
    c.a[:] = rgb('F9FAFF')
    iris(c)
    # 白目: 上まぶたの影（まつげに近いほど濃い）、目頭の赤み
    box, u, v = _region(c, 'sclera')
    h, py = 26 + (u + 1) / 2 * 56, 227 + H.EYE_DY + (v + 1) / 2 * 50
    lid = np.interp(h, *np.array(spline(H.EYE_TOP, 80)).T)                                        # 上まぶたのふちの高さ
    d = py - lid
    edge = 5.4 + 2.2 * _st(56, 74, h) + 1.6 * _st(44, 34, h)
    q = (1 - _st(edge - .7, edge + .7, d))[..., None]
    a = np.empty(h.shape + (3,), np.float32)
    a[:] = rgb('FBFCFF')
    a = a * (1 - q) + _ramp(d, [(0, 'A9B0D4'), (4.5, 'C3C9E4'), (8, 'CED3EA')]) * q
    q = (_st(37.0, 31.0, h) * .55)[..., None]
    a = a * (1 - q) + rgb('F2B9B0') * q
    c.a[box] = a
    for r in ('light', 'light2'):
        x0, y0, x1, y1 = E.ATLAS[r]
        c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), 'FFFFFF')
    # まつげの帯: 根元（まぶたのふち）は黒に近く、毛先へ向けて青緑へ明るくなる。毛は根元から扇のように、目頭では内へ、目尻では外へ流れる
    box, u, v = _region(c, 'lash')
    u, v = (u + 1) / 2, (v + 1) / 2
    a = _ramp(v, [(0, '17717F'), (.22, '115F70'), (.48, '0A465A'), (.74, '07293A'), (.90, '071825'), (1, '06121C')])
    q = (_st(.50, .0, v) * _st(.16, .36, u) * _st(.74, .52, u) * .55)[..., None]                    # 真ん中の毛先は薄く、肌の色が少し透けて見える
    a = a * (1 - q) + rgb('4F9C9B') * q
    q = (_st(.26, .0, u) * _st(.95, .30, v) * .45)[..., None]                                       # 目頭は茶色みへ薄れる
    a = a * (1 - q) + rgb('3A4A4C') * q
    c.a[box] = a
    f, rnd = reg('lash'), np.random.default_rng(3)
    lean = lambda u_: np.interp(u_, [0, .20, .42, .70, 1], [-.050, -.018, .018, .060, .085])

    def hair_(u0, v0, v1, w, col, al):
        """帯の中の毛 1 本。根元 v0 から毛先 v1 へ、反りながら細くなる。"""
        k = np.linspace(0, 1, 9)
        c.stroke(f(u0 + lean(u0) * k ** 1.35, v0 + (v1 - v0) * k), w * (1 - .92 * k), col, al, taper=(1, 1))
    n = 26
    for i in range(n):                                                                              # 太い束（濃い）。束の間に、帯の明るい色が残る
        u0 = (i + .5 + rnd.uniform(-.22, .22)) / n
        hair_(u0, .95, rnd.uniform(.10, .40), rnd.uniform(14, 22), '07283A', .50)
    for i in range(24):                                                                             # 細い毛（濃い・明るい）
        u0 = rnd.uniform(0, 1)
        hair_(u0, rnd.uniform(.70, .9), rnd.uniform(.0, .30), rnd.uniform(2.6, 4.2), '051F2D', .45)
    for i in range(13):
        u0 = rnd.uniform(.14, .96)
        hair_(u0, rnd.uniform(.46, .60), rnd.uniform(.04, .20), rnd.uniform(2.6, 4.0), '3FA0A8', .30)
    # とげ（毛の束の先）: 根元は帯の上のふちと同じ色、先へ向けて濃く
    box, u, v = _region(c, 'spike')
    u, v = (u + 1) / 2, (v + 1) / 2
    a = _ramp(u, [(0, '1C6E7B'), (.22, '186472'), (.50, '0E4857'), (.78, '08303E'), (1, '071F2B')])
    q = (np.exp(-((v - .42 + .10 * u) / .10) ** 2) * _st(.12, .30, u) * _st(.80, .40, u) * .38)[..., None]
    a = a * (1 - q) + rgb('2F8E98') * q
    q = (np.exp(-((v - .72) / .07) ** 2) * _st(.18, .42, u) * _st(.85, .50, u) * .45)[..., None]
    a = a * (1 - q) + rgb('062230') * q
    c.a[box] = a
    # まつげの側面: 帯の終わりの青緑から、目尻の茶色へ
    box, u, v = _region(c, 'lash_side')
    u, v = (u + 1) / 2, (v + 1) / 2
    a = _ramp(u + .10 * (.5 - v), [(0, '0A4052'), (.10, '143541'), (.26, '35272B'), (.48, '512A26'), (.78, '723B32'), (1, '91564A')])
    q = (_st(.55, .98, v) * .45)[..., None]
    a = a * (1 - q) + rgb('24161A') * q
    c.a[box] = a
    f = reg('lash_side')
    for i, (v0, w) in enumerate(((.30, 7), (.52, 5), (.74, 6))):
        c.stroke(f(np.linspace(.02, .55 + .1 * (i % 2), 9), np.full(9, v0) + np.linspace(0, .06, 9)), w * np.linspace(1, .1, 9), '2A1A1D', .55, taper=(1, 1))
    # 下まぶたの線（目尻は濃い茶、目の真ん中へ向けて明るく）
    f = reg('lash_low')
    x0, y0, x1, y1 = E.ATLAS['lash_low']
    c.grad(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '3A1D1B', '9A574B', f(0, .5), f(1, .5))
    x0, y0, x1, y1 = E.ATLAS['lid']
    c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), 'D98F80')
    x0, y0, x1, y1 = E.ATLAS['brow']
    c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '2C2320')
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
    Image.fromarray(c, 'RGBA').save(OUT + '/VRM_SR_Cornea.png')


if __name__ == '__main__':
    import os
    os.makedirs(OUT, exist_ok=True)
    s = skin()
    s.save(OUT + '/T_SR_Face_BaseColor.png')
    shade_of(s, (.92, .70, .72), (-.02, .0, .005)).save(OUT + '/T_SR_Face_ShadeColor.png')
    eyes().save(OUT + '/T_SR_Eyes_BaseColor.png')
    cornea()
