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
    lim = np.interp(ah, [0, 25, 33, 60, 84], [400, 400, 240, 234, 226])
    m = np.where(ah < 84, m, 0) * np.clip((lim - px_[..., 1]) * 3 + .5, 0, 1)
    full = np.zeros((w, w), np.float32)
    full[v0:v1, u0:u1] = m
    for s_ in (1, -1):
        e = fuv([(H.FACE_PX + s_ * a_, b_) for a_, b_ in ((80, 100), (80, 160), (80, 226.5), (84, 226))])
        far = .5 + s_ * .36
        full = np.maximum(full, c.poly([tuple(q_) for q_ in e] + [(far, e[-1][1] + .02), (far, e[0][1])]))
    c.put(full, 'E99C8D', .92)
    # 頬の赤み
    for uv in both([(55.5, 283)]):
        c.put(c.blur(c.ellipse(uv[0], (.040, .022)), 26), 'FF9F8E', .40)
    # 鼻の先の赤みと、鼻の影の印
    n = fuv([(634.5, 284.5)])[0]
    c.put(c.blur(c.ellipse(n, (.0125, .0125)), 3), 'FDB4A0', .62)
    # 二重の線
    for uv in both([(65.5, 224.6), (58.5, 223.2), (50.5, 223.4), (41.5, 225.6), (34.0, 229.0), (27.0, 234.6)]):
        c.put(c.line(uv, [1.5, 3.6, 4.4, 5.0, 6.5, 2.0], True, (.1, .1)), 'B5604E')
    # 眉の下の影
    for uv in both([(36.5, 212.5), (32.5, 214.6), (29.0, 217.4), (31.0, 219.0), (36.0, 217.6), (38.5, 214.6)]):
        c.put(c.blur(c.poly(uv, True), 2), 'F8AD9A', .7)
    # 下唇の光と影（口の線は、口の形と一緒に動く網 eyes.mouth_line）
    c.put(c.blur(c.ellipse(fuv([(635.5, 334)])[0], (.010, .0042)), 4), 'F4A894', .55)
    c.put(c.blur(c.ellipse(fuv([(635.5, 331)])[0], (.0046, .0020)), 1.8), 'FFF1E4', .55)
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


def iris(c):
    f = reg('iris')
    cx, cy, rx, ry = 585.2, 252.6, 15.4, 19.4
    P = lambda pts: np.array([f(.5 + (x - cx) / rx / 2, .5 + (y - cy) / ry / 2) for x, y in pts])
    x0, y0, x1, y1 = E.ATLAS['iris']
    ex, ey = (x1 - x0) / 2, (y1 - y0) / 2
    mid = P([(cx, cy)])[0]
    whole = c.ellipse(mid, (ex, ey))
    c.put(c.poly([(x0 - .01, 1 - y0 + .01), (x1 + .005, 1 - y0 + .01), (x1 + .005, 1 - y1 - .005), (x0 - .01, 1 - y1 - .005)]), '06303F')
    c.put(whole, '071428')
    inner = c.ellipse(mid, (ex * .905, ey * .93))
    c.grad(inner, '0A3F7C', '14204E', P([(571, 250)])[0], P([(600, 250)])[0])
    # 上の青紫の明るい所
    v = c.poly(P([(581.2, 239.5), (584.5, 236.6), (589.5, 237.2), (594.5, 240.6), (597.4, 245.4), (596.4, 249.0), (591.6, 248.2), (587.6, 244.2), (583.4, 243.6)]), True)
    c.grad(np.minimum(v, inner), '5566B4', '2C3A84', P([(585, 237)])[0], P([(595, 249)])[0], .95)
    # 水色の部分（下半分。上のふちは波打つ）
    low = c.poly(P([(572.4, 258.0), (573.6, 254.2), (576.4, 251.6), (580.0, 249.8), (584.0, 247.4), (588.4, 248.4), (592.0, 250.2), (595.2, 252.6),
                    (597.6, 256.4), (598.0, 261.0), (595.6, 266.0), (591.0, 269.6), (585.4, 270.6), (579.4, 269.2), (575.0, 265.0), (572.8, 261.4)]), True)
    c.grad(np.minimum(low, inner), '0E97AE', '16E0DC', P([(585, 249)])[0], P([(585, 263)])[0])
    c.put(np.minimum(c.blur(c.ellipse(P([(596.0, 262.5)])[0], (ex * .20, ey * .22)), 14), inner), '1286CC', .8)
    c.put(np.minimum(c.blur(c.ellipse(P([(574.6, 255.6)])[0], (ex * .10, ey * .16)), 9), inner), '2F9BCB', .8)
    # 下の明るい反射
    c.put(np.minimum(c.blur(c.ellipse(P([(585.6, 264.6)])[0], (ex * .42, ey * .22)), 9), inner), '46F2CC', .95)
    c.put(np.minimum(c.blur(c.ellipse(P([(586.0, 265.2)])[0], (ex * .29, ey * .150)), 3), inner), 'CBE9B2')
    # 下のふちの濃い線
    c.put(np.minimum(c.line(P([(575.4, 265.4), (579.8, 269.4), (585.4, 271.2), (591.2, 270.0), (596.2, 265.6)]), [10, 20, 26, 20, 10], True, (.2, .2)), whole), '053446')
    # 両下の白い切れ込み（ふちの光）
    for q in ([(568.6, 261.0), (572.4, 261.0), (575.6, 259.2), (577.2, 259.4), (576.6, 262.6), (574.8, 264.2), (576.8, 266.6), (579.6, 268.8), (578.4, 271.0), (572.0, 268.0)],
              [(603.0, 258.0), (598.6, 258.8), (596.2, 257.6), (594.8, 259.8), (595.2, 262.0), (597.6, 262.2), (596.8, 264.6), (595.0, 267.6), (599.0, 268.4), (604.0, 262.0)]):
        c.put(c.poly(P(q)), 'F7FAFF')


def eyes():
    c = Canvas(2048, 'FFFFFF')
    c.a[:] = rgb('F9FAFF')
    iris(c)
    # 白目: 上まぶたの影
    f = reg('sclera')
    P = lambda pts: np.array([f((h - 26) / 56, (py - 227) / 50) for h, py in pts])
    sh = c.poly(P([(24, 224), (84, 224), (84, 254), (77.5, 253.5), (74.0, 250.0), (69.0, 245.4), (63.5, 242.6), (56, 241.0), (46, 241.0), (38, 244.0), (33.5, 249.5), (30.0, 254.0), (24, 254)]))
    x0, y0, x1, y1 = E.ATLAS['sclera']
    box = c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)])
    c.put(np.minimum(sh, box), 'CDCEDF')
    # ひとみ: 濃いふちの中に明るい縦の光
    x0, y0, x1, y1 = E.ATLAS['pupil']
    f = reg('pupil')
    c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '04162C')
    cap = c.poly([f(u, v) for u, v in ((.38, .26), (.44, .17), (.56, .17), (.63, .25), (.66, .50), (.69, .72), (.62, .81), (.50, .83), (.37, .81), (.30, .72), (.33, .50))], True)
    c.grad(cap, 'FFFFFF', 'B9DAD8', f(.5, .15), f(.5, .9))
    for r in ('light', 'light2'):
        x0, y0, x1, y1 = E.ATLAS[r]
        c.put(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), 'FFFFFF')
    # まつげ
    x0, y0, x1, y1 = E.ATLAS['lash']
    f = reg('lash')
    b = c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)])
    c.put(b, '03465A')
    c.grad(b * c.ramp(f(.42, .5), f(.0, .5)), '1E1A1E', '1E1A1E', f(0, 0), f(1, 0), 1.0)
    c.grad(b * c.ramp(f(.5, .55), f(.5, 1.0)), '0A1420', '0A1420', f(0, 0), f(1, 0), .75)
    x0, y0, x1, y1 = E.ATLAS['lash_low']
    f = reg('lash_low')
    c.grad(c.poly([(x0, 1 - y0), (x1, 1 - y0), (x1, 1 - y1), (x0, 1 - y1)]), '3A1D1B', '84453C', f(0, .5), f(1, .5))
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
    film = .035 + .05 * s(.70, 1.0, r)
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
