"""目・まつげ・眉・口の中・歯。位置は立ち絵の画素（顔の中心線からの距離 h と縦 py）で決める。"""
import numpy as np
from srkit import *
import head as H

# 目まわりの絵（2048 四方）の割り付け: 左上が原点の割合 (x0, y0, x1, y1)
ATLAS = dict(iris=(.01, .01, .45, .53), sclera=(.47, .01, .99, .37), lash=(.47, .39, .99, .47), brow=(.47, .49, .99, .55),
             pupil=(.47, .57, .60, .80), light=(.62, .57, .72, .67), light2=(.74, .57, .84, .67), lash_low=(.62, .69, .84, .75),
             teeth=(.01, .56, .45, .70), mouth=(.01, .72, .45, .99), tongue=(.47, .82, .75, .99))


def at_uv(region, u, v):
    """区画の中の割合 (u 右, v 下) を UV にする。"""
    x0, y0, x1, y1 = ATLAS[region]
    return np.stack([x0 + (x1 - x0) * np.asarray(u, float), 1 - (y0 + (y1 - y0) * np.asarray(v, float))], -1)


# 目は 4 つの層を、まぶたの奥へ重ねる（近年の 3D モデルの作り。docs/26 の 4 章）:
#   手前から 角膜（透明で、光沢だけが見える。手前へふくらむ） → ハイライト → ひとみと虹彩（奥へ浅く凹んだ皿） → 白目
# 虹彩は、顔の丸みに沿わせず、外へ少し向いた 1 枚の平らな面を土台にする。顔の面に沿わせると、横や斜めから見たときに
# 虹彩が筒のように反り、ひとみが「C」の字に曲がって見える（2026-12-24 の指摘）。皿は、真ん中が平らな放物面で浅くする。
IRIS_C, IRIS_R = (50.8, 250.6), (15.4, 18.6)
DEEP = .0007                                    # 虹彩の土台の面を、顔の面から決まる位置よりさらに奥へ
DISH = .0016                                    # 虹彩の皿の深さ（ふちから中心まで）
BEHIND = .0011                                  # 白目は虹彩のこれだけ後ろ


def _el(h, py, c, r):
    return np.hypot((np.asarray(h, float) - c[0]) / r[0], (np.asarray(py, float) - c[1]) / r[1])


def _fit():
    """虹彩のふちの後ろを通る平らな面（y = a x + b z + c）。まぶたのふちより必ず奥になる。"""
    t = np.linspace(0, 2 * np.pi, 32, endpoint=False)
    p = H.face_px(IRIS_C[0] + IRIS_R[0] * np.cos(t), IRIS_C[1] + IRIS_R[1] * np.sin(t))
    A = np.column_stack([p[:, 0], p[:, 2], np.ones(len(t))])
    k = np.linalg.lstsq(A, p[:, 1], rcond=None)[0]
    k[2] += (p[:, 1] - A @ k).max() + .0010 + DEEP
    return k


_K = _fit()


def _flat(h, py):
    """土台の平らな面の上の点（正面から見て、絵の h・py に重なる所）。"""
    p = H.face_px(h, py)
    y = p[..., 1].copy()
    for _ in range(3):                                              # 奥行きが変わると、同じ画素に重なる x・z も変わる
        k = (H.CAM_DIST + y) / H.CAM_DIST / H.PX_PER_M
        p[..., 0], p[..., 2] = np.asarray(h, float) * k, H.CAM_Z + (H.IMG_CY - np.asarray(py, float)) * k
        y = _K[0] * p[..., 0] + _K[1] * p[..., 2] + _K[2]
    p[..., 1] = y
    return p


def eye_plane(h, py):
    """白目の面。虹彩のまわりは土台の面のすぐ後ろ、まぶたの近くは顔の面のすぐ後ろ。"""
    f = H.face_px(h, py)
    p = _flat(h, py)
    r = _el(h, py, IRIS_C, IRIS_R)
    w = (1 - smoothstep(1.0, 1.75, r))[..., None]
    q = p.copy()
    q[..., 1] += BEHIND + (DISH + .0004) * np.maximum(1 - r ** 2, 0)
    f[..., 1] += .0034 + .010 * np.maximum(r - 1.75, 0)
    o = q * w + f * (1 - w)
    o[..., 1] = np.maximum(o[..., 1], f[..., 1] - .0014)
    return o


def iris_plane(h, py):
    """虹彩の面。平らな面に、中心へ向かう浅い皿。"""
    p = _flat(h, py)
    p[..., 1] += DISH * np.maximum(1 - _el(h, py, IRIS_C, IRIS_R) ** 2, 0)
    return p


CORNEA = 1.10                                   # 角膜の大きさ（虹彩のふちを 1 として）


def cornea_plane(h, py):
    """角膜の面。虹彩を覆うレンズ。真ん中が手前へふくらむ。"""
    p = _flat(h, py)
    p[..., 1] -= .0005 + .0017 * np.maximum(1 - (_el(h, py, IRIS_C, IRIS_R) / CORNEA) ** 2, 0)
    return p


def sclera():
    m = Mesh('sclera', 'M_SR_Eyes')
    h, py = np.linspace(26, 82, 23), np.r_[214, 220.5, np.linspace(227, 277, 19), 283.5, 290]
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


def strip_pts(a, b, region, front, back, u0=0.0, u1=1.0, surf=None):
    n = len(a)
    surf = surf or H.face_px
    pa, pb = surf(a[:, 0], a[:, 1]), surf(b[:, 0], b[:, 1])
    t = np.linspace(0, 1, n)
    th = np.linalg.norm(a - b, axis=1)
    k = np.clip(th / max(th.max(), 1e-6), .15, 1)[:, None]
    mid = (pa + pb) / 2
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


LASH_TOP = [(28.4, 250.4), (31.2, 244.2), (36.2, 235.4), (42.6, 229.2), (50.6, 225.8), (59.4, 226.0), (67.0, 228.7), (75.0, 233.2),
            (81.0, 238.0), (85.6, 243.2)]
TAIL = [(78.8, 248.4), (80.8, 248.4), (82.8, 247.8), (84.6, 246.4), (85.8, 244.2)]


def lash_upper(lid_top, drop=0.0):
    """上まつげ。下のふちは上まぶたの線、上のふちは立ち絵の帯の形。drop は閉じる割合。"""
    n = 23
    inner = spline(lid_top, n - 5)
    if drop >= .99:                                                 # 閉じた目: 下へふくらむ弧に、目尻のはね
        b = np.vstack([inner, [(80.6, 254.4), (82.8, 253.6), (85.0, 253.4), (87.0, 253.8), (88.6, 254.8)]])
        th = np.interp(np.linspace(0, 1, n), [0, .12, .35, .6, .78, .9, 1], [.8, 2.4, 4.2, 5.4, 6.0, 4.0, .2])
        return b, b + np.array([.10, -1.0]) * th[:, None]
    if drop >= .4:                                                  # 笑った目: 上へふくらむ弧に、目尻のはね
        b = np.vstack([inner, [(79.8, 257.6), (81.8, 257.8), (83.8, 257.4), (85.6, 256.4), (87.2, 254.8)]])
        th = np.interp(np.linspace(0, 1, n), [0, .12, .35, .6, .78, .9, 1], [.6, 2.8, 5.0, 5.8, 5.6, 4.0, .2])
        return b, b + unit(b - np.array([56.0, 268.0])) * th[:, None]
    tail = np.array(TAIL, float)
    tail[:, 1] += drop * 7.5
    b = np.vstack([inner, tail])
    a = spline(LASH_TOP, 60)
    # 上のふちを、下のふちに対応する位置で取る
    sb = np.r_[0, np.cumsum(np.linalg.norm(np.diff(b, axis=0), axis=1))]
    top = at(a, np.clip((sb / sb[-1]) ** .96, 0, 1))
    open_b = np.vstack([spline(H.EYE_TOP, n - 5), TAIL])
    flat = 1 - np.interp(drop, [0, .45, 1], [0, .16, .62])
    top = b + (top - open_b) * np.array([1.0, flat])
    top[-1] = b[-1] + (0.2, -.2)
    for i, q in enumerate((.12, .45, .8)):                          # 目頭へ細くなる
        top[i] = b[i] + (top[i] - b[i]) * q
    return b, top


def spikes(open_top, lid_top, drop):
    """まつげの小さなはね。根元は上のふちに付ける。"""
    b, top = lash_upper(lid_top, drop)
    b0, top0 = lash_upper(H.EYE_TOP, 0)
    out = []
    for i, tip, w in ((11, (69.4, 223.6), .9), (15, (80.8, 230.4), .9), (17, (86.0, 235.4), 1.0), (5, (26.4, 241.4), .7), (2, (26.0, 251.4), .7)):
        root = top[i]
        d = np.array(tip) - top0[i]
        d[1] += drop * abs(d[1]) * 1.5                             # 閉じたときは下へ向く
        d *= 1 - drop * (.65 if i < 8 else .25)
        c = np.array([root + (0, .6), root + d * .5 + (0, .5), root + d])
        line = spline(c, 5)
        nrm = unit(np.gradient(line, axis=0))[:, ::-1] * [1, -1]
        ww = np.array([1, .8, .55, .3, .05])[:, None] * w
        a_, b_ = line + nrm * ww, line - nrm * ww
        u_, v_ = a_[2] - a_[0], b_[0] - a_[0]
        if u_[0] * v_[1] - u_[1] * v_[0] < 0:
            a_, b_ = b_, a_
        out.append(strip_pts(a_, b_, 'lash', .0014, .0002, .2, .5))
    return out


def lash_lower(lid_bot, k=1.0):
    """目尻の下の細い茶色の影（外側の下まつげ）。"""
    bot = spline(lid_bot, 40)[::-1]
    b = bot[:16:3]
    b = at(bot[:17], np.linspace(0, 1, 7))
    w = np.array([8.2, 6.4, 4.6, 3.0, 1.7, .8, .1])[:, None] * k
    n = unit(b - np.array([54.0, 251.0]))
    o = b + n * w
    return strip_pts(b, o, 'lash_low', .0009, .0004)


def nose_mark():
    """鼻の下の短い線（立ち絵の鼻の印）。面に描くと鼻の下側の面で伸びるので、小さな帯にする。"""
    py = np.array([290.2, 291.2, 292.4, 293.6, 294.6])
    w = np.array([.25, .55, .6, .5, .2])
    return strip_pts(np.stack([w, py], 1), np.stack([-w, py], 1), 'lash_low', .0004, .0004, 0, .1)


def lash_dots(hide=False):
    """下まぶたの小さなまつげの点。笑った目では隠す（面に描くと、まぶたと一緒に伸びてしまう）。"""
    o = []
    for h, py, w in ((67.6, 266.4, 1.3), (61.6, 269.2, 1.4), (55.8, 270.2, 1.7), (50.8, 270.8, 2.0), (46.4, 270.2, 1.6)):
        t = np.linspace(-1, 1, 5)
        k = .02 if hide else 1.0
        e = np.sqrt(np.maximum(1 - (t * .92) ** 2, 0)) * w * .42 * k
        o.append(strip_pts(np.stack([h + t * w * .72 * k, py - e], 1), np.stack([h + t * w * .72 * k, py + e], 1), 'lash_low', -.0030 if hide else .0003, .0034 if hide else .0003, 0, .1))
    return o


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
    for o, lift in ((1.0, .0003), (.4, .0008), (-.35, .0004)):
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
    r, c = 7, 9
    u, w = np.meshgrid(np.linspace(-1, 1, c), np.linspace(0, 1, r))
    x = u * wide * (1 - .30 * w ** 3)
    y = MOUTH_Y + .024 - .0205 * w
    zz = z + arch * np.sin(np.pi * w) - low * (w ** 2.4 + .75 * np.abs(u) ** 2.6 * (1 - .5 * w)) - .0006 * np.exp(-(u / .14) ** 2)
    return np.stack([x, y, zz], -1)[::-1].reshape(-1, 3)


def tongue():
    m = Mesh('tongue', 'M_SR_Eyes')
    r, c = 7, 9
    u, w = np.meshgrid(np.linspace(-1, 1, c), np.linspace(0, 1, r))
    m.grid(tongue_shape(1.3500).reshape(r, c, 3), at_uv('tongue', (u + 1) / 2, w)[::-1], flip=True)
    return m


def shrink(v, k):
    """虹彩の中心へ向けて縮める（驚いたときの小さなひとみ）。"""
    c = iris_plane(*IRIS_C)
    return c + (v - c) * k


def eye_parts(side):
    """片目の部品（本人の左の形で作り、右は左右を写す。虹彩の絵の向きは両目で同じ）。gaze は目の骨に付いていく割合。"""
    iris = disc(IRIS_C, IRIS_R, 40, 7, side=side, gaze=1.0)
    pupil = disc((50.2 - .6 * side, 251.0), (4.0, 8.2), 20, 3, lift=.0003, region='pupil', side=side, squash=capsule, gaze=1.0)
    # 光は絵の左上（本人の右目は目尻の側、左目は目頭の側）。角膜のすぐ下に浮かべ、視線には半分だけ付いていく
    hi = disc((IRIS_C[0] - 6.6 * side, 240.0), (3.3, 3.4), 20, 2, cornea_plane, -.0006, 'light', side=side, gaze=.45)
    hi2 = disc((50.2 - .6 * side - .4 * side, 246.0), (1.7, 1.8), 12, 1, cornea_plane, -.0006, 'light2', side=side, gaze=.45)
    return [iris, pupil, hi, hi2, cornea(side)]


def capsule(dx, dy):
    """円を縦長の丸い棒の形にする（半径で割った座標）。"""
    r = np.hypot(dx, dy)
    e = 3.2
    s = r / np.maximum((np.abs(dx) ** e + np.abs(dy) ** e) ** (1 / e), 1e-9)
    return dx * np.minimum(s, 1.25), dy * s
