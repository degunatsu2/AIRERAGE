"""肌（顔・首・手・脚）と、目まわりの絵。立ち絵の画素の位置を、そのまま面の上に写して描く。"""
import sys
import cv2
import numpy as np
from srkit import *
from canvas import Canvas, rgb
import head as H
import eyes as E

OUT = sys.argv[1] if len(sys.argv) > 1 else 'textures'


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
    c = Canvas(2048, 'FFDCC5')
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
    c.put(full, 'F0AC99', .95)
    # 頬の赤み
    for uv in both([(53.5, 283 + H.EYE_DY * .8)]):
        c.put(c.blur(c.ellipse(uv[0], (.040, .022)), 26), 'FF9F8E', .40)
    # 鼻の先の赤みと、鼻の影の印
    n = fuv([(634.5, 284.5 + H.NOSE_DY)])[0]
    c.put(c.blur(c.ellipse(n, (.0100, .0085)), 10), 'FBAE9A', .42)
    # 二重の線と、内の端のやわらかい赤み
    CR = H.eye((66.5, 224.4), (61.0, 221.8), (54.5, 220.2), (47.0, 220.0), (40.0, 221.8), (33.6, 226.0))
    for uv in both([(a + b, d) for (a, d), b in zip(H.eye((31.0, 224.6), (37.0, 218.8), (45.0, 217.6), (46.0, 219.4), (39.0, 221.4), (33.0, 226.6)), (0,) * 6)]):
        c.put(c.blur(c.poly(uv, True), 5), 'F2937F', .55)
    for uv in both(CR):
        c.put(c.line(uv, [1.2, 3.4, 4.4, 4.8, 5.2, 1.6], True, (.1, .1)), 'A85445')
    # 下唇の光と影（口の線は、口の形と一緒に動く網 eyes.mouth_line）
    c.put(c.blur(c.ellipse(fuv([(635.5, 334 + H.MOUTH_DY)])[0], (.0140, .0034)), 6), 'F4A894', .34)
    c.put(c.blur(c.ellipse(fuv([(635.5, 331 + H.MOUTH_DY)])[0], (.0050, .0018)), 2.4), 'FFF1E4', .40)
    # 耳: ふち（耳輪）の内側の線、くぼみの影、内側の山（対耳輪）、耳の穴の前の小さな出っぱり
    ear = lambda q: [(.905 + .030 * 1.9 * a, .10 + (1.409 - 1.38 + .056 * b) * 1.9) for a, b in q]
    rim = [(-.27, .10), (-.24, .24), (-.12, .36), (.08, .385), (.24, .28), (.30, .08), (.23, -.10), (.11, -.25), (-.04, -.33), (-.17, -.30), (-.20, -.17), (-.13, -.05), (-.20, .02)]
    c.put(c.blur(c.poly(ear(rim), True), 1.2), 'F0AE9B', 1)
    c.put(c.blur(c.poly(ear([(-.20, .14), (-.13, .26), (.02, .31), (.13, .25), (.05, .19), (-.04, .11), (-.10, .04)]), True), 1.6), 'E6A290', .95)
    c.put(c.blur(c.poly(ear([(-.12, .01), (-.02, .05), (.09, -.01), (.10, -.12), (.02, -.22), (-.09, -.24), (-.13, -.15), (-.07, -.08)]), True), 1.4), 'DE9583', 1)
    c.put(c.line(ear([(.17, .22), (.215, .07), (.17, -.09), (.07, -.24)]), [3, 9, 9, 4], True, (.2, .2)), 'FFDCC5', .9)
    c.put(c.line(ear([(.15, .20), (.04, .13), (-.05, .06)]), [6, 7, 3], True, (.3, .2)), 'FFDCC5', .85)
    c.put(c.line(ear(rim[:8]), [1.6, 3.2, 3.8, 3.8, 3.8, 3.4, 2.4, 1.2], True, (.1, .1)), '9C5448')
    c.put(c.line(ear([(-.19, .03), (-.13, -.04), (-.18, -.14), (-.15, -.25)]), [1.2, 3.2, 3.0, 1.0], True, (.2, .2)), '9C5448')
    c.put(c.line(ear([(-.02, .06), (.08, .0), (.105, -.11), (.03, -.225)]), [1.0, 2.6, 2.6, 1.0], True, (.2, .2)), 'B46A5A')
    return c


def neck_shade(c):
    """あごの下は、光の向きにかかわらず影の色にする（首をかしげたとき、あごのすぐ下に細い光の筋が出ないように）。"""
    a, b = H.neck_band(1.2965, 1.312)
    wide = lambda q: np.vstack([(1 - q[::-1, 0:1]) * (1, 0) + q[::-1] * (0, 1), q])     # 左右をつないだ 1 本の線
    return c.blur(c.poly([tuple(k) for k in np.vstack([wide(a), wide(b)[::-1]])]), 3.2)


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
    h, py = E.SCLERA_H[0] + (u + 1) / 2 * (E.SCLERA_H[1] - E.SCLERA_H[0]), 227 + H.EYE_DY + (v + 1) / 2 * 50
    lid = np.interp(h, *np.array(spline(H.EYE_TOP, 80)).T)                                        # 上まぶたのふちの高さ
    d = py - lid
    edge = 5.2 + 2.2 * _st(52, 71, h) + 1.6 * _st(39, 29, h)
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
    INK = '15131B'
    lo = _ramp(u, [(0, '4A2A28'), (.08, '2F1C20'), (.20, INK), (.80, INK), (.93, '0E262F'), (1, '0F343E')])
    # 上の層の色は、横にだけ変わる: 目頭の側に茶、真ん中に軽い白、目尻の側に青緑（2026-12-24 の要望）。毛の流れに沿って斜めに倒す
    d = u + (v - .30) * .055
    up = _ramp(d, [(0, '8A5140'), (.07, '74443A'), (.17, '4B3433'), (.28, '312B34'), (.37, '34323D'), (.64, '2A2C37'), (.74, '203E49'), (.86, '19696F'), (1, '23979A')])
    q = (np.exp(-((d - .468) / .066) ** 2) * .46)[..., None]
    up = up * (1 - q) + rgb('F1F2F8') * q
    # 毛の筋: 照りの中の明るい筋 3 本と、分け目の暗い筋（真ん中・目頭・目尻。先へ細い）
    for x, w, y0, y1, col, k in ((.440, .0050, .11, .60, 'FFFFFF', .55), (.468, .0072, .10, .66, 'FFFFFF', .80), (.502, .0042, .12, .58, 'FFFFFF', .50),
                                 (.453, .0034, .08, .66, '2B2A34', .70), (.488, .0040, .08, .66, '2B2A34', .70), (.405, .0030, .08, .50, '1B1922', .55),
                                 (.545, .0034, .08, .55, '1B1922', .55)):
        f = np.clip((v - y0) / (y1 - y0), 0, 1)
        q = (_st(1.25, .6, np.abs(d - x) / np.maximum(w * np.sin(np.pi * f) ** .8, 1e-4)) * (f > 0) * (f < 1) * k)[..., None]
        up = up * (1 - q) + rgb(col) * q
    for u0, u1, y0, y1, w, col, k in ((.02, .24, .40, .34, .040, '2A1B1F', .60), (.79, .99, .34, .30, .035, '0C2C36', .65), (.84, .985, .47, .44, .022, '7FE3DC', .35)):
        f = np.clip((u - u0) / (u1 - u0), 0, 1)
        q = (_st(1.2, .5, np.abs(v - y0 - (y1 - y0) * f) / np.maximum(w * np.sin(np.pi * f), 1e-4)) * (f > 0) * (f < 1) * k)[..., None]
        up = up * (1 - q) + rgb(col) * q
    # 上のふちの細い暗い線
    q = (_st(.095, .075, v) * .95)[..., None]
    up = up * (1 - q) + _ramp(u, [(0, '43262A'), (.25, INK), (.80, INK), (1, '0C3A45')]) * q
    k = (v > .655)[..., None]
    c.a[box] = np.where(k, lo, up)
    # 毛の束: 平塗りの黒。先にだけ、わずかに青緑
    box, u, v = _region(c, 'spike')
    u, v = (u + 1) / 2, (v + 1) / 2
    a = _ramp(u, [(0, INK), (.60, INK), (1, '102A34')])
    q = (_st(.09, .04, np.abs(v - .30 - .10 * u)) * _st(.10, .28, u) * _st(.86, .60, u) * .45)[..., None]         # 内のふちの近くに細い光を 1 本
    c.a[box] = a * (1 - q) + rgb('4A5A68') * q
    # 目尻のくさび: 黒から、下の先へ向けて赤茶へ
    box, u, v = _region(c, 'lash_side')
    u, v = (u + 1) / 2, (v + 1) / 2
    a = _ramp(u + .12 * (.5 - v), [(0, '12222B'), (.10, '181820'), (.26, '2E1D20'), (.48, '552B27'), (.76, '7C3F34'), (1, '9C5E4F')])
    q = (_st(.60, .98, v) * .35)[..., None]
    c.a[box] = a * (1 - q) + rgb('1C1216') * q
    # 下まぶたの線（目尻は濃い茶、目の真ん中へ向けて明るく）
    for name in ('lash_low', 'line'):
        f = reg(name)
        x0, y0, x1, y1 = E.ATLAS[name]
        c.grad(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '3A1D1B', '9A574B', f(0, .5), f(1, .5))
    x0, y0, x1, y1 = E.ATLAS['lid']
    f = reg('lid')                                                  # まぶたのふち: 左が影になった肌の色、右が目頭の肌の色
    c.grad(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), 'D98F80', 'FBD2BC', f(.2, .5), f(.8, .5))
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
    d = shade_of(s, (.945, .775, .77), (-.004, .015, .017))
    s.a += (d.a - s.a) * neck_shade(s)[..., None]
    s.save(OUT + '/T_SR_Face_BaseColor.png')
    d.save(OUT + '/T_SR_Face_ShadeColor.png')
    eyes().save(OUT + '/T_SR_Eyes_BaseColor.png')
    cornea()
