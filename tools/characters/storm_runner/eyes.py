"""目・まつげ・眉・口の中・歯。位置は立ち絵の画素（顔の中心線からの距離 h と縦 py）で決める。"""
import numpy as np
from srkit import *
import head as H

# 目まわりの絵（2048 四方）の割り付け: 左上が原点の割合 (x0, y0, x1, y1)
ATLAS = dict(iris=(.01, .01, .45, .53), sclera=(.47, .01, .99, .37), lash=(.47, .39, .99, .47), brow=(.47, .49, .99, .55),
             lid=(.47, .57, .60, .80), light=(.62, .57, .72, .67), light2=(.74, .57, .84, .67), lash_low=(.62, .69, .84, .75),
             teeth=(.01, .56, .45, .70), mouth=(.01, .72, .45, .99), tongue=(.47, .82, .75, .99))


def at_uv(region, u, v):
    """区画の中の割合 (u 右, v 下) を UV にする。"""
    x0, y0, x1, y1 = ATLAS[region]
    return np.stack([x0 + (x1 - x0) * np.asarray(u, float), 1 - (y0 + (y1 - y0) * np.asarray(v, float))], -1)


# 目は 4 つの層を、まぶたの奥へ重ねる（近年の 3D モデルの作り。docs/26 の 4 章）:
#   手前から 角膜（透明で、光沢だけが見える。手前へふくらむ） → ハイライト → 虹彩（奥へ浅く凹んだ皿。ひとみは絵） → 白目
# 虹彩は、顔の丸みに沿わせず、外へ少し向いた 1 枚の平らな面（head.PLANE）を土台にする。顔の面に沿わせると、横や斜めから見たときに
# 虹彩が筒のように反り、ひとみが「C」の字に曲がって見える（2026-12-24 の指摘）。皿は、真ん中が平らな放物面で浅くする。
# まぶたのふちのほうを、この面へ寄せてある（head.socket）ので、横や下から見ても、まぶたと目の間にすき間が出ない。
IRIS_C, IRIS_R = H.IRIS_C, H.IRIS_R
DISH = .0014                                    # 虹彩の皿の深さ（ふちから中心まで）
BEHIND = .0008                                  # 白目は虹彩のこれだけ後ろ
NORMAL = unit(np.array([-H.PLANE[0], 1.0, -H.PLANE[1]]))     # 目の面の、奥へ向く法線


def _el(h, py, c, r):
    return np.hypot((np.asarray(h, float) - c[0]) / r[0], (np.asarray(py, float) - c[1]) / r[1])


def _flat(h, py):
    """土台の平らな面の上の点（正面から見て、絵の h・py に重なる所）。"""
    p = H.face_px(h, py)
    y = p[..., 1].copy()
    for _ in range(3):                                              # 奥行きが変わると、同じ画素に重なる x・z も変わる
        k = (H.CAM_DIST + y) / H.CAM_DIST / H.PX_PER_M
        p[..., 0], p[..., 2] = np.asarray(h, float) * k, H.CAM_Z + (H.IMG_CY - np.asarray(py, float)) * k
        y = H.PLANE[0] * p[..., 0] + H.PLANE[1] * p[..., 2] + H.PLANE[2]
    p[..., 1] = y
    return p


def eye_plane(h, py):
    """白目の面。まぶたのふちのすぐ後ろから始まり、虹彩の後ろだけ浅くくぼむ。輪郭の外では、顔の奥へ離れていく。"""
    p = H.face_px(h, py)
    y0 = H.front_y(p[..., 0], p[..., 2]) + H._detail0(p[..., 0], p[..., 2])
    _, off, d, r = H.socket(p[..., 0], p[..., 2], y0)
    y = np.where(d > 0, np.maximum(y0 + off, p[..., 1]), y0 + off) + .0002 + .0005 * np.maximum(d, 0)
    p[..., 1] = y + (1 - smoothstep(1.0, 1.22, r)) * (BEHIND + (DISH + .0003) * np.maximum(1 - r ** 2, 0))
    return p


def iris_plane(h, py):
    """虹彩の面。平らな面に、中心へ向かう浅い皿。"""
    p = _flat(h, py)
    p[..., 1] += DISH * np.maximum(1 - _el(h, py, IRIS_C, IRIS_R) ** 2, 0)
    return p


CORNEA = 1.10                                   # 角膜の大きさ（虹彩のふちを 1 として）


def cornea_plane(h, py):
    """角膜の面。虹彩を覆うレンズ。真ん中が手前へふくらむ。"""
    p = _flat(h, py)
    p[..., 1] -= .0003 + .0013 * np.maximum(1 - (_el(h, py, IRIS_C, IRIS_R) / CORNEA) ** 2, 0)
    return p


def sclera():
    m = Mesh('sclera', 'M_SR_Eyes')
    h, py = np.linspace(26, 82, 27), np.r_[218, 223, np.linspace(227, 277, 23), 281, 286]
    hh, pp = np.meshgrid(h, py)
    uv = at_uv('sclera', (hh - 26) / 56, np.clip((pp - 227) / 50, 0, 1))
    m.grid(eye_plane(hh, pp), uv, flip=False)
    # 虹彩の後ろのくぼみも一緒に動かす（動かさないと、視線を振ったときに虹彩が白目に埋まる）。ふちは動かさない
    m.attrs['gaze'] = (1 - smoothstep(1.05, 1.60, _el(hh, pp, IRIS_C, IRIS_R))).ravel()
    return m


def cornea(side=1):
    """透明な角膜。材質 M_SR_Cornea（光沢だけを足す）。UV は 0〜1 の円（光沢の絵 VRM_SR_Cornea の透け方と合わせる）。"""
    m = disc(IRIS_C, (IRIS_R[0] * CORNEA, IRIS_R[1] * CORNEA), 32, 5, cornea_plane, 0.0, None, side=side, gaze=1.0)
    m.mats = ['M_SR_Cornea']
    return m


def disc(center, radius, n=32, rings=4, plane=None, lift=0.0, region='iris', squash=None, side=1, gaze=0.0):
    """目の層の上の円い板。plane は載せる面、lift は手前への浮き。side=-1 で本人の右目（絵の向きは同じ）。"""
    m = Mesh('disc', 'M_SR_Eyes')
    plane = plane or iris_plane
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)

    def pt(dx, dy):
        hpx, ppx = center[0] + dx * radius[0], center[1] + dy * radius[1]
        p = plane(hpx, ppx)
        p[..., 1] -= lift
        u, v = .5 + dx / 2 * side, .5 + dy / 2
        return p, at_uv(region, u, v) if region else np.stack([u, 1 - v], -1)
    vs, uvs = [], []
    for r in np.linspace(0, 1, rings + 1)[1:]:
        dx, dy = np.cos(t) * r, -np.sin(t) * r
        if squash:
            dx, dy = squash(dx, dy)
        p, u = pt(dx, dy)
        vs.append(p)
        uvs.append(u)
    v = np.vstack(vs)
    uv = np.vstack(uvs)
    f = []
    # 中心は四角形で埋める（極の三角形を作らない）
    for r in range(rings - 1):
        for j in range(n):
            j2 = (j + 1) % n
            f.append([r * n + j, (r + 1) * n + j, (r + 1) * n + j2, r * n + j2])
    q = np.column_stack([np.cos(t) / rings, -np.sin(t) / rings])
    if squash:
        q = np.column_stack(squash(q[:, 0], q[:, 1]))
    nf, extra, _ = cap_quads(np.column_stack([q, np.zeros(n)]), uv[:n])
    base = len(v)
    f += [[i if i < n else i - n + base for i in k] for k in nf]
    if len(extra):
        p, u = pt(extra[:, 0], extra[:, 1])
        v, uv = np.vstack([v, p]), np.vstack([uv, u])
    m.add(v, f, uv)
    m.attrs['gaze'] = np.full(len(v), gaze)
    return m


def cap_quads(ring, uv, push=0):
    """n 個（4 の倍数）の輪の内側を格子の四角形で埋める。戻り値は面と、追加の点・UV。"""
    n = len(ring)
    a = n // 4
    P = np.zeros((a + 1, a + 1, 3))
    U = np.zeros((a + 1, a + 1, 2))
    ids = -np.ones((a + 1, a + 1), int)
    for k in range(a):
        for (i, j), q in (((0, k), k), ((k, a), a + k), ((a, a - k), 2 * a + k), ((a - k, 0), 3 * a + k)):
            P[i, j], U[i, j], ids[i, j] = ring[q], uv[q], q
    s = np.linspace(0, 1, a + 1)
    for A in (P, U):
        for i in range(1, a):
            for j in range(1, a):
                u, w = s[j], s[i]
                A[i, j] = (1 - w) * A[0, j] + w * A[a, j] + (1 - u) * A[i, 0] + u * A[i, a] \
                    - ((1 - u) * (1 - w) * A[0, 0] + u * (1 - w) * A[0, a] + (1 - u) * w * A[a, 0] + u * w * A[a, a])
    ex, eu = [], []
    for i in range(1, a):
        for j in range(1, a):
            ids[i, j] = n + len(ex)
            w = 16 * s[i] * (1 - s[i]) * s[j] * (1 - s[j])
            ex.append(P[i, j] + np.asarray(push) * w)
            eu.append(U[i, j])
    f = [[ids[i, j], ids[i, j + 1], ids[i + 1, j + 1], ids[i + 1, j]] for i in range(a) for j in range(a)]
    return f, np.array(ex).reshape(-1, 3), np.array(eu).reshape(-1, 2)


def strip(top, bot, n, region, front=.0020, back=.0006, u0=0.0, u1=1.0, surf=None):
    """上のふちと下のふちの間の帯を、厚みのある閉じた形にする（まつげ・眉）。"""
    a, b = spline(top, n), spline(bot, n)
    return strip_pts(a, b, region, front, back, u0, u1, surf)


def strip_pts(a, b, region, front, back, u0=0.0, u1=1.0, surf=None, kmin=.15):
    n = len(a)
    surf = surf or H.face_px
    pa, pb = surf(a[:, 0], a[:, 1]), surf(b[:, 0], b[:, 1])
    t = np.linspace(0, 1, n)
    th = np.linalg.norm(a - b, axis=1)
    k = np.clip(th / max(th.max(), 1e-6), kmin, 1)[:, None]
    mid = surf(*((a + b) / 2).T)
    F = np.array([0, -1.0, 0])
    rows = np.stack([pb - F * back, pb + F * front * .55 * k, mid + F * front * k, pa + F * front * .5 * k, pa - F * back], 1)
    m = Mesh('strip', 'M_SR_Eyes')
    vv = np.array([1, .92, .5, .08, 0])
    uv = np.stack([at_uv(region, np.full(5, u0 + (u1 - u0) * q), vv) for q in t], 0)
    # 行 = 長さ、列 = 断面の輪
    r = np.concatenate([rows, rows[:, :1]], 1)
    uv = np.concatenate([uv, uv[:, :1]], 1)
    m.grid(np.transpose(r, (1, 0, 2)), np.transpose(uv, (1, 0, 2)), flip=True)
    for e, fl in ((0, False), (n - 1, True)):
        q = [e + n * i for i in range(5)]
        m.f.append(q if fl else q[::-1])
        m.uv.append([tuple(uv[e, 0])] * 5)
        m.m.append(0)
    m.weld(1e-6)
    return m


LASH_N, LASH_T = 33, 8                          # 上まつげの点の数と、そのうち目尻から先のはねの数
# 目尻のはね: 開いた目、閉じた目、笑った目
WING = [(81.4, 246.6), (86.4, 241.4), (90.6, 233.8)]
WING_CLOSED = [(80.8, 254.4), (83.2, 253.8), (86.0, 254.0), (89.2, 255.4)]
WING_JOY = [(80.2, 258.0), (82.6, 258.2), (85.2, 257.2), (88.0, 254.6)]
# 上まつげの束の上のふち。上まぶたの線（EYE_TOP と WING）の点ごとに、その真上に来る点
LASH_EDGE = [(31.7, 252.7), (32.6, 243.9), (37.4, 234.6), (46.8, 227.8), (59.4, 225.8), (69.6, 228.8), (75.8, 232.0), (79.8, 234.8), (83.0, 236.4), (87.0, 236.6), (90.6, 233.8)]


def lash_upper(lid_top, drop=0.0):
    """上まつげの束。下のふちは上まぶたの線、上のふちは、目頭でとがって目尻へ向けて太くなり、はねの先でまたとがる。drop は閉じる割合。"""
    lid_top = np.asarray(lid_top, float)
    n, nt = LASH_N, LASH_T
    wing = WING_CLOSED if drop >= .99 else WING_JOY if drop >= .4 else np.array(WING) + (0, drop * 14)
    run = lambda top, w: np.vstack([spline(top, n - nt), spline(np.vstack([top[-1:], w]), nt + 1)[1:]])
    b = run(lid_top, wing)
    if drop >= .4:                                                  # 閉じた目と笑った目は、細い弧
        t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(b, axis=0), axis=1))]
        th = np.interp(t / t[-1], [0, .10, .32, .58, .78, .90, 1], [.3, 2.2, 4.4, 5.6, 5.4, 3.2, .05])
        up = np.array([.10, -1.0]) if drop >= .99 else unit(b - np.array([56.0, 268.0]))
        return b, b + up * th[:, None]
    # 開いた目の厚みの向きと太さを、ほかの形のまぶたの線に移す
    knots = np.array(H.EYE_TOP + WING, float)
    b0 = run(np.array(H.EYE_TOP, float), WING)
    at_ = [int(np.argmin(np.linalg.norm(b0 - k, axis=1))) for k in knots]
    d = pchip(at_, np.array(LASH_EDGE) - b0[at_], np.arange(n))
    d[-1] = 0
    return b, b + d * (1 - .8 * drop) + (1e-3, 0)


def lash_band(lid_top, drop=0.0):
    """上まつげの束の立体。断面は、まぶたの下のふちから目の面まで届く棚（下から見ても肌の色の段が見えない）と、手前へふくらむ面。"""
    b, a = lash_upper(lid_top, drop)
    n = len(b)
    th = np.linalg.norm(a - b, axis=1)
    k = np.clip(th / 9.0, .10, 1)[:, None]
    shut = min(max(drop, 0) * 2.2, 1)
    deep = ((1 - shut * .6) * smoothstep(-.06, .20, np.linspace(0, 1, n)))[:, None]               # 目頭では、棚を浅く
    q = b + unit(b - a) * .90 * np.minimum(th / 2.5, 1)[:, None]                                        # まぶたのふちより、わずかに内側から
    F = np.array([0, 1.0, 0])
    pt = lambda w: H.face_px(*(q * (1 - w) + a * w).T)
    p0 = pt(0.0)
    if drop >= .4:                                                  # 閉じた目・笑った目では、目尻の先が頬に埋まらないように浮かせる
        F_ = -F * .0020 * smoothstep(.45, .85, np.linspace(0, 1, n))[:, None]
        p0, base = p0 + F_, pt
        pt = lambda w: base(w) + F_
    rows = np.stack([p0 + F * (H.LID + .0008) * deep, p0 - F * .0013 * k, pt(.22) - F * .0021 * k, pt(.58) - F * .0019 * k, pt(.88) - F * .0009 * k, pt(1.0) + F * .0005], 1)
    vv = np.array([1, .90, .74, .42, .12, 0])
    uv = np.stack([at_uv('lash', np.full(6, u), vv) for u in np.linspace(0, 1, n)], 0)
    m = Mesh('band', 'M_SR_Eyes')
    r = np.concatenate([rows, rows[:, :1]], 1)
    uv = np.concatenate([uv, uv[:, :1]], 1)
    m.grid(np.transpose(r, (1, 0, 2)), np.transpose(uv, (1, 0, 2)), flip=True)
    for e, fl in ((0, False), (n - 1, True)):
        c = [e + n * i for i in range(6)]
        m.f.append(c if fl else c[::-1])
        m.uv.append([tuple(uv[e, 0])] * 6)
        m.m.append(0)
    m.weld(1e-6)
    return m


def spike(root, tip, w, bend=.0, front=.0010, flare=.0, u=(.80, .96), region='lash'):
    """まつげの 1 本のとげ。根元が広く、先へ細くとがる三角。bend だけ反り、flare だけ先が面から浮く。"""
    root, tip = np.asarray(root, float), np.asarray(tip, float)
    d = tip - root
    c = np.array([root, root + d * .5 + np.array([-d[1], d[0]]) * bend, tip])
    l = spline(c, 8)
    t = np.linspace(0, 1, 8)
    nrm = unit(np.gradient(l, axis=0))[:, ::-1] * [1, -1]
    ww = (np.array([1, .80, .61, .44, .29, .16, .07, .01]) * w)[:, None]
    a_, b_ = l + nrm * ww, l - nrm * ww
    if (a_[2] - a_[0])[0] * (b_ - a_)[0, 1] - (a_[2] - a_[0])[1] * (b_ - a_)[0, 0] < 0:
        a_, b_ = b_, a_
    m = strip_pts(a_, b_, region, front, .0003, *u, kmin=.5)
    if flare:                                                       # 先ほど、面から手前と外へ離れる
        v = np.asarray(m.v)
        k = np.linalg.norm(H.to_px(v)[:, :2] - H.to_px(H.face_px(*root)[None])[:, :2], axis=1) / max(np.linalg.norm(d), 1e-6)
        m.v = (v + np.array([.35, -1, 0]) * (flare * np.clip(k, 0, 1) ** 1.6)[:, None]).tolist()
    return m


def spikes(lid_top, drop):
    """上まつげのとげ。目尻の側の上のふちに 2 本、はねの下に小さく 1 本（根元は束の中）。"""
    b, top = lash_upper(lid_top, drop)
    b0, top0 = lash_upper(H.EYE_TOP, 0)
    out = []
    for i, tip, w, bend, low in ((23, (84.8, 228.4), 1.7, .05, 0), (18, (75.0, 223.8), 1.4, .05, 0), (28, (88.6, 246.0), 1.0, -.05, 1)):
        P, P0 = (b, b0) if low else (top, top0)
        into = unit(b0[i] - top0[i]) * (-1 if low else 1)
        d = np.array(tip) - P0[i]
        if drop >= .4:                                             # 閉じたとき・笑ったときは、目尻のほうへ寝かせて短く
            d = np.array([abs(d[0]) * .7 + 1.0, (.4 if drop >= .99 else -.5) * abs(d[1]) * .5])
        out.append(spike(P[i] + into * (1.0 if low else 2.2 + 1.5 * min(drop / .12, 1)), P[i] + d, w, bend, .0010 + .0022 * min(drop / .12, 1), .0016))   # まぶたが下りる表情では、動いた肌に根元が埋まらないように浮かせる
    return out


def lash_lower(lid_bot, k=1.0):
    """下まぶたのふちの細い線。目尻の角では茶色の小さな三角になり、目の真ん中へ向けて消える。"""
    bot = spline(lid_bot, 60)[::-1]
    b = at(bot[:40], np.linspace(0, 1, 15) ** 1.15)
    w = np.interp(np.linspace(0, 1, 15), [0, .10, .22, .36, .55, .8, 1], [3.0, 2.3, 1.6, 1.05, .75, .5, .05])[:, None] * k
    n = unit(b - np.array([54.0, 251.0]))
    return strip_pts(b + n * w, b - n * .45, 'lash_low', .0010, .0004, kmin=.9)


def spikes_low(lid_bot, k=1.0):
    """目尻の側の下まつげ。細い線に付いた、小さなとげ 3 本。"""
    bot, b0 = spline(lid_bot, 60), spline(H.EYE_BOT, 60)
    o = []
    for i, tip, w in ((49, (74.6, 262.6), .75), (43, (68.4, 269.4), .75), (36, (61.2, 273.0), .62)):
        d = (np.array(tip) - b0[i]) * k
        n = unit(b0[i] - np.array([54.0, 251.0]))
        o.append(spike(bot[i] - n * .2, bot[i] + d, w * max(k, .05), .04, .0011 if k > .3 else -.0020, u=(.0, .10), region='lash_low'))
    return o


def nose_mark():
    """鼻の下の短い線（立ち絵の鼻の印）。面に描くと鼻の下側の面で伸びるので、小さな帯にする。"""
    py = np.array([290.2, 291.2, 292.4, 293.6, 294.6])
    w = np.array([.25, .55, .6, .5, .2])
    return strip_pts(np.stack([w, py], 1), np.stack([-w, py], 1), 'lash_low', .0004, .0004, 0, .1)


BROW_C = [(23.0, 207.0), (30.0, 203.8), (39.0, 201.2), (49.0, 200.0), (59.0, 200.3), (69.0, 202.2), (79.0, 205.4), (88.0, 209.6)]
BROW_W = [.6, 1.7, 1.75, 1.6, 1.4, 1.15, .85, .2]


def brow(dy=0.0, tilt=0.0, arch=0.0):
    c = np.array(BROW_C)
    c[:, 1] += dy + tilt * (c[:, 0] - 55) / 33 - arch * (1 - ((c[:, 0] - 55) / 33) ** 2)
    l = spline(c, 13)
    w = np.interp(np.linspace(0, 1, 13), np.linspace(0, 1, 8), BROW_W)[:, None]
    n = unit(np.gradient(l, axis=0))[:, ::-1] * [1, -1]
    return strip_pts(l + n * w, l - n * w, 'brow', .0012, .0004)


# ---------- 口 ----------

MOUTH_Y = -.0912                                # 前歯の表の奥行き（唇のすぐ奥）
TEETH_UP, TEETH_LOW = 1.3580, 1.3594            # かみ合わせたときの、上の歯の下のふちと、下の歯の上のふちの高さ


def mouth_line(name):
    """口のふちの線。唇の面に載せた細い帯で、口の形と一緒に動く（顔の絵に描くと、口を小さくしたときに線の切れ端が残る）。"""
    top, bot, _, pout, _, (w0, w1, w2) = H.MOUTHS[name]
    n = 15
    c = np.vstack([spline(top, n), spline(bot, n)[::-1][1:]])               # 上の真ん中 → 口角 → 下の真ん中
    t = np.gradient(c, axis=0)
    t[0], t[-1] = (1, 0), (-1, 0)
    nrm = unit(np.stack([t[:, 1], -t[:, 0]], 1))                             # 口の外へ向く側
    nrm[n - 1] = unit(unit(c[n - 1] - c[n - 2]) - unit(c[n] - c[n - 1]))     # 口角は、線の延びる向き
    k = np.abs(np.linspace(-1, 1, len(c)))[:, None]                          # 1 = 真ん中、0 = 口角
    w = w1 + (np.where(np.arange(len(c))[:, None] < n, w0, w2) - w1) * smoothstep(0, .55, k)
    rows = []
    for o, lift in ((1.0, .0007), (.4, .0011), (-.35, .0006)):
        q = c + nrm * w * o
        q[:, 0] = np.maximum(q[:, 0], 0)
        p = H.face_px(q[:, 0], q[:, 1])
        p[:, 1] -= lift + pout
        p[[0, -1], 0] = 0
        rows.append(p)
    m = Mesh('line', 'M_SR_Eyes')
    u = np.r_[np.full(n, .05), np.linspace(.15, .8, len(c) - n)]
    m.grid(np.array(rows), np.stack([at_uv('lash_low', u, np.full(len(c), v)) for v in (.2, .5, .8)]))
    return m


def teeth(lower=False, open_=0.0):
    """歯の帯。絵のとおり 1 本ずつは分けない。唇の面のすぐ奥を同じ曲がりでたどり、斜めから見ても口の端まで白く見える。"""
    m = Mesh('teeth', 'M_SR_Eyes')
    n = 17
    h = np.linspace(-26, 26, n)
    q = H.face_px(np.abs(h), np.full(n, 319.0))
    x, y = q[:, 0] * np.sign(h), q[:, 1] + .0032 + .0040 * smoothstep(18, 27, np.abs(h)) + (.0005 if lower else 0)
    t = h / 26 * np.pi / 2
    zt, zb = (1.3745, TEETH_UP) if not lower else (TEETH_LOW, 1.3496)
    zb = zb + .0016 * np.abs(np.sin(t)) ** 2
    zt = np.full(n, zt)
    rows, vs = [], []
    for w, dy, v in ((0, .0035, 0), (.04, 0, .06), (.35, -.0004, .35), (.7, -.0003, .7), (.96, .0004, .95), (1, .0030, 1)):
        rows.append(np.stack([x * (1 - dy * 4), y + dy + (.0030 * w if lower else 0), zt + (zb - zt) * w], 1))
        vs.append(v)
    uv = np.stack([at_uv('teeth', np.linspace(0, 1, n), np.full(n, (.0 if not lower else .52) + .46 * v)) for v in vs])
    m.grid(np.array(rows), uv)
    return m


def tongue_shape(z, wide=.0118, low=.010, arch=0.0):
    """舌の形。正面から見ると、口の下の側に盛り上がった山に見える。z = 山の頂の高さ、low = 頂から舌の先までの下がり。"""
    r, c = 9, 17
    u, w = np.meshgrid(np.linspace(-1, 1, c), np.linspace(0, 1, r))
    x = u * wide * (1 - .30 * w ** 3)
    y = MOUTH_Y + .024 - .0205 * w
    zz = z + arch * np.sin(np.pi * w) - low * (w ** 2.4 + .75 * np.abs(u) ** 2.6 * (1 - .5 * w))
    return np.stack([x, y, zz], -1)[::-1].reshape(-1, 3)


def tongue():
    m = Mesh('tongue', 'M_SR_Eyes')
    r, c = 9, 17
    u, w = np.meshgrid(np.linspace(-1, 1, c), np.linspace(0, 1, r))
    m.grid(tongue_shape(1.3500).reshape(r, c, 3), at_uv('tongue', (u + 1) / 2, w)[::-1], flip=True)
    return m


def shrink(v, k):
    """虹彩の中心へ向けて縮める（驚いたときの小さなひとみ）。"""
    c = iris_plane(*IRIS_C)
    return c + (v - c) * k


def tilt(deg, radius):
    """傾いた楕円にする（disc の squash）。"""
    a, (rx, ry) = np.radians(deg), radius
    return lambda dx, dy: ((dx * rx * np.cos(a) - dy * ry * np.sin(a)) / rx, (dx * rx * np.sin(a) + dy * ry * np.cos(a)) / ry)


def eye_parts(side):
    """片目の部品（本人の左の形で作り、右は左右を写す。虹彩の絵の向きは両目で同じ）。gaze は目の骨に付いていく割合。"""
    iris = disc(IRIS_C, IRIS_R, 48, 7, side=side, gaze=1.0)
    # 光は絵の左上に大きく 1 つ、右下に小さく 1 つ（両目で同じ側）。角膜のすぐ下に浮かべ、視線には半分だけ付いていく
    c = IRIS_C
    r1, r2 = (3.9, 4.7), (1.9, 2.2)
    hi = disc((c[0] - 6.0 * side, c[1] - 9.2), r1, 28, 3, cornea_plane, -.0005, 'light', side=side, gaze=.45, squash=tilt(20 * side, r1))
    hi2 = disc((c[0] + 6.2 * side, c[1] + 8.2), r2, 20, 2, cornea_plane, -.0005, 'light2', side=side, gaze=.45, squash=tilt(20 * side, r2))
    return [iris, hi, hi2, cornea(side)]
