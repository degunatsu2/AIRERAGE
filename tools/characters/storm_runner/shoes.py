"""ランニングシューズ。足首のまわりの放射状の線（つま先・横・かかと）ごとに、底のふちから履き口までの輪郭を決める。

左足の座標で作り、右は反転する。x = 外側、y = 後ろ、z = 上。
"""
import numpy as np
from srkit import *

AX, AY = .0905, .0400                  # 足首の中心
TOE_OUT = np.radians(6.0)              # つま先の開き
# 底の輪郭（足の座標: x 外側、y 後ろ。足首の中心が原点）
_SOLE = np.array([(.000, -.2030), (.024, -.1980), (.0430, -.1800), (.0535, -.1500), (.0560, -.1180), (.0520, -.0780), (.0455, -.0360), (.0430, .0060), (.0430, .0400), (.0370, .0610), (.0200, .0730),
                  (.000, .0755), (-.0200, .0730), (-.0360, .0610), (-.0415, .0400), (-.0400, .0060), (-.0385, -.0360), (-.0420, -.0780), (-.0490, -.1180), (-.0500, -.1500), (-.0430, -.1800), (-.0255, -.1980)])
NU = 40


def sole_outline(n=NU, grow=0.0):
    c = spline(_SOLE, 600, closed=True)
    # 足首から見た角度でなく、輪郭に沿った長さでそろえる（つま先とかかとを細かく）
    k = resample(np.vstack([c, c[:1]]), n + 1)[:-1]
    d = np.roll(k, -1, 0) - np.roll(k, 1, 0)
    nr = unit(np.stack([d[:, 1], -d[:, 0]], 1))
    if (nr * k).sum() < 0:
        nr = -nr
    return k + nr * grow, nr


def bottom_z(y):
    """底の反り: つま先とかかとが上がる。"""
    return .0230 * smoothstep(-.105, -.215, y) ** 1.6 + .0060 * smoothstep(.045, .085, y)


def place(p):
    """足の座標 → 身体の座標（左足）。"""
    p = np.asarray(p, float)
    c, s = np.cos(TOE_OUT), np.sin(TOE_OUT)
    return np.stack([p[..., 0] * c - p[..., 1] * s + AX, p[..., 0] * s + p[..., 1] * c + AY, p[..., 2]], -1)


def close_ring(m, ring, c, uv, flip=False):
    i0 = len(m.v)
    m.v.append(list(c))
    for i in range(len(ring)):
        f = [ring[i], ring[(i + 1) % len(ring)], i0]
        m.f.append(f[::-1] if flip else f)
        m.uv.append([uv] * 3)
        m.m.append(0)


def orient(m, k=None):
    """閉じた形の面の向きを外へそろえる（体積の符号で決める）。"""
    v = np.asarray(m.v)
    vol = 0
    for q in m.f:
        for i in range(1, len(q) - 1):
            vol += np.dot(v[q[0]], np.cross(v[q[i]], v[q[i + 1]]))
    if vol < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    return m


# 上のふち（履き口）の輪: 足の座標の (x, y, z)。前はベロの下
def opening(a):
    """a は 0 = 前（つま先側）から外側を回る角度。"""
    c, s = np.cos(a), np.sin(a)
    x = .0345 * s
    y = -.0090 - .0520 * c
    z = .1060 + .0020 * smoothstep(-.2, 1, c) - .0060 * np.exp(-((np.abs(np.abs(a) - 1.85)) / .50) ** 2) + .0200 * smoothstep(-.50, -1, c)
    y = y + .008 * smoothstep(-.3, -1, c)
    return np.stack([x, y, z], -1)


ROWS = np.array([0, .06, .13, .21, .30, .40, .50, .60, .70, .80, .90, 1.0])


def upper():
    k, nr = sole_outline(NU, -.0045)
    # 底の輪の、前を 0 とした角度の並び
    L = np.linspace(0, 1, NU, endpoint=False)
    a = 2 * np.pi * L
    op = opening(np.where(a > np.pi, a - 2 * np.pi, a))
    if k[1, 0] < 0:
        op[:, 0] *= -1
    front = np.clip(np.cos(a), 0, 1)                                  # つま先の側
    rows = []
    zb = bottom_z(k[:, 1]) + .0215 + .0075 * smoothstep(-.10, .05, k[:, 1])
    for t in ROWS:
        # 横: ほぼまっすぐ立ち上がってから、履き口へすぼむ
        h = t
        sx = smoothstep(0, 1, t) * .55 + .45 * t
        p = k * (1 - sx)[..., None] + op[:, :2] * sx if np.ndim(sx) else k * (1 - sx) + op[:, :2] * sx
        z = zb + (op[:, 2] - zb) * h
        # つま先: まず丸く立ち上がり、そこから甲へなだらかに上がる
        f = front ** 1.3
        toe_h = .0360
        prof = np.where(t < .30, toe_h * np.sin(min(t / .30, 1) * np.pi / 2), toe_h + 0)
        tt = max(0, (t - .30) / .70)
        zt = zb + prof + (op[:, 2] - zb - toe_h) * (tt ** 1.30)
        adv = np.where(t < .30, .17 * (1 - np.cos(min(t / .30, 1) * np.pi / 2)) ** .8, .17 + .83 * tt ** .96)
        pt = k * (1 - adv) + op[:, :2] * adv
        z = z * (1 - f) + zt * f
        p = p * (1 - f[:, None]) + pt * f[:, None]
        # 横のふくらみ
        side = np.abs(np.sin(a)) ** 2
        p = p + nr * (.0035 * np.sin(np.pi * min(t * 1.25, 1)) * side)[:, None]
        # かかとの丸みと、履き口の下のくびれ
        heel = np.clip(-np.cos(a), 0, 1) ** 2
        p[:, 1] += heel * (.0030 * np.sin(np.pi * t) - .0050 * bump(t, .72, .18))
        rows.append(np.column_stack([p, z]))
    P = np.array(rows)
    m = Mesh('upper', 'M_SR_Shoes')
    uv = np.stack([np.stack([.005 + .99 * np.linspace(0, 1, NU + 1), np.full(NU + 1, .36 + .63 * t)], 1) for t in ROWS])
    m.grid(place(P), uv, close_u=True)
    # 履き口の厚み（内側へ折り返す）
    R = len(ROWS)
    c = np.array([0, -.004])
    prev = [(R - 1) * NU + i for i in range(NU)]
    top = P[-1]
    tail = np.clip(-np.cos(a), 0, 1)
    d = unit(top[:, :2] - c)
    for inn, up in ((.0020, .0030), (.0060, .0024), (.0082, -.0040), (.0090, -.0220)):
        q = top.copy()
        q[:, :2] -= d * inn
        q[:, 2] += up
        idx = [len(m.v) + i for i in range(NU)]
        m.v.extend(place(q).tolist())
        for i in range(NU):
            j = (i + 1) % NU
            m.f.append([prev[i], idx[i], idx[j], prev[j]])
            vv = .352 if inn > .003 else .992
            m.uv.append([(.005 + .99 * i / NU, vv)] * 2 + [(.005 + .99 * (i + 1) / NU, vv)] * 2)
            m.m.append(0)
        prev = idx
    n = m.normals()
    if np.dot(n[3 * NU + NU // 4], np.asarray(m.v)[3 * NU + NU // 4] - place([0, -.02, .05])) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    m.attrs['outline'] = np.ones(len(m.v))
    m._P = P
    return m


def midsole():
    """白い中敷きの層と、ライムの底、つま先の当て。"""
    m = Mesh('sole', 'M_SR_Shoes')
    k0, nr = sole_outline(NU, 0)
    y = k0[:, 1]
    zb = bottom_z(y)
    hs = .0245 + .0080 * smoothstep(-.10, .05, y)
    wave = .0018 * np.sin(y * 95 + .6) * smoothstep(-.16, -.10, y)
    spec = [  # (外への張り出し, 高さの割合, 上乗せ, V)
        (-.0075, 0.0, .0000, .020), (-.0010, 0.0, .0010, .060), (.0015, 0.0, .0045, .095),           # 底（ライム）
        (.0012, 0.0, .0085, .130), (-.0004, 0.0, .0098, .140),                                     # 底と白の間のみぞ
        (.0026, 0.0, .0112, .150), (.0046, .62, .0010, .220), (.0034, .86, .0004, .275), (.0004, 1.0, .0006, .310), (-.0050, 1.0, -.0012, .335)]
    rows, V = [], []
    for g, h, up, v in spec:
        w = wave * (1 if .1 < h < .95 else .0)
        rows.append(np.column_stack([k0 + nr * (np.full(NU, g) + w)[:, None], zb + hs * h + up]))
        V.append(v)
    uv = np.stack([np.stack([.005 + .99 * np.linspace(0, 1, NU + 1), np.full(NU + 1, v)], 1) for v in V])
    m.grid(place(np.array(rows)), uv, close_u=True)
    close_ring(m, list(range(NU)), place(np.r_[0, -.06, .0005]), (.5, .02))
    R = len(rows)
    close_ring(m, [(R - 1) * NU + i for i in range(NU)][::-1], place(np.r_[0, -.06, .030]), (.5, .33))
    orient(m)
    return m


def surf(P, u, t):
    """甲の面の上の点（u 輪の位置 0〜1、t 高さ 0〜1）と法線（足の座標）。"""
    g = lambda uu, tt: _lerp(P, uu, tt)
    p = g(u, t)
    e = 1e-3
    n = unit(np.cross(g(u + e, t) - g(u - e, t), g(u, min(t + e, 1)) - g(u, max(t - e, 0))))
    if np.dot(n, p - np.array([0, -.05, .03])) < 0:
        n = -n
    return p, n


def _lerp(P, u, t):
    x = (u % 1) * NU
    i = int(np.floor(x)) % NU
    f = x - np.floor(x)
    k = np.clip(np.searchsorted(ROWS, t, side='right') - 1, 0, len(ROWS) - 2)
    g = (t - ROWS[k]) / (ROWS[k + 1] - ROWS[k])
    a = P[k, i] * (1 - f) + P[k, (i + 1) % NU] * f
    b = P[k + 1, i] * (1 - f) + P[k + 1, (i + 1) % NU] * f
    return a * (1 - g) + b * g


def on_top(P, x, y):
    """真上から見た (x, y) の、甲の面の高さと法線。"""
    v = P.reshape(-1, 3)
    d = ((v[:, :2] - (x, y)) ** 2).sum(1)
    # 上を向く側の点だけから、重みつきの平面で求める
    w = np.exp(-d / (2 * .0085 ** 2))
    A = np.column_stack([np.ones(len(v)), v[:, 0] - x, v[:, 1] - y, (v[:, 0] - x) ** 2])
    c, *_ = np.linalg.lstsq(A * w[:, None], v[:, 2] * w, rcond=None)
    n = unit(np.array([-c[1], -c[2], 1.0]))
    return np.array([x, y, c[0]]), n


def strap(pts, nrm, w, th, uvc, n=None, round_=True):
    """平たいひも。pts に沿い、nrm が表の向き。"""
    pts = np.asarray(pts, float)
    n = n or len(pts) * 3
    q = np.linspace(0, 1, n)
    c = spline(pts, n)
    nn = np.asarray(nrm, float)
    nn = np.stack([np.interp(q, np.linspace(0, 1, len(nn)), nn[:, k]) for k in range(3)], 1) if nn.ndim == 2 else np.tile(nn, (n, 1))
    t = unit(np.gradient(c, axis=0))
    nn = unit(nn - t * (nn * t).sum(1, keepdims=True))
    b = np.cross(t, nn)
    w = np.interp(q, np.linspace(0, 1, np.size(w)), np.atleast_1d(w)) / 2
    th = np.interp(q, np.linspace(0, 1, np.size(th)), np.atleast_1d(th))
    sec = [(-1, 0), (-.6, .75), (0, 1), (.6, .75), (1, 0), (0, -.35)]
    P = np.stack([c + b * (w * s)[:, None] + nn * (th * h)[:, None] for s, h in sec], 1)
    m = Mesh('strap', 'M_SR_Shoes')
    k = len(sec)
    uv = np.broadcast_to(np.array(uvc, float), (n, k + 1, 2))
    m.grid(P, uv, close_u=True)
    for r, fl in ((0, False), (n - 1, True)):
        close_ring(m, [r * k + i for i in range(k)], P[r].mean(0), tuple(uvc), fl)
    m.attrs['outline'] = np.full(len(m.v), .75)
    return orient(m)


WHITE, NAVY, LIME, LIME2 = (.03, .345), (.09, .345), (.15, .345), (.21, .345)


def tongue(P):
    """ベロ: 甲から上へ立ち上がる、ふちの丸い板。白い札は絵で描く。"""
    m = Mesh('tongue', 'M_SR_Shoes')
    rows = []
    prof = [(-.0880, .0780, .0170), (-.0780, .0880, .0205), (-.0690, .1000, .0235), (-.0630, .1140, .0262), (-.0600, .1270, .0278), (-.0590, .1380, .0262), (-.0588, .1435, .0200)]
    ncol = 9
    s = np.linspace(-1, 1, ncol)
    front = []
    for y, z, w in prof:
        r = np.column_stack([w * np.sin(s * 1.25) / np.sin(1.25), y + .0165 * (1 - np.cos(s * 1.25)) / (1 - np.cos(1.25)) * (w / .026), np.full(ncol, z) - .0045 * np.abs(s) ** 3])
        front.append(r)
    F = np.array(front)
    th = .0055
    B = F.copy()
    B[..., 1] += th
    B[..., 0] *= .88
    B[-1, :, 2] -= .0010
    loop = np.concatenate([F, B[:, ::-1]], 1)
    k = loop.shape[1]
    uv = np.zeros((len(F), k + 1, 2))
    for i in range(len(F)):
        for j in range(k + 1):
            jj = j if j < ncol else (2 * ncol - 1 - j if j < k else 0)
            uv[i, j] = (.30 + .10 * jj / (ncol - 1), .340 + .0 * i) if j >= ncol else (.30 + .10 * jj / (ncol - 1), .338 + .018 * i / (len(F) - 1))
    m.grid(place(loop), uv, close_u=True)
    top = [(len(F) - 1) * k + i for i in range(k)]
    close_ring(m, top, place(loop[-1].mean(0) + [0, 0, .0022]), (.35, .356))
    close_ring(m, list(range(k))[::-1], place(loop[0].mean(0)), (.35, .34))
    m.attrs['outline'] = np.ones(len(m.v))
    return orient(m)


def laces(P):
    """ひも: 横の段、斜めの交差、ちょう結び。"""
    o = Mesh('laces', 'M_SR_Shoes')
    up = lambda x, y, g=.0012: (lambda r: r[0] + r[1] * g)(on_top(P, x, y))
    ys = [-.1330, -.1175, -.1030, -.0890]                      # 段の位置（つま先側から）
    hw = [.0170, .0178, .0182, .0186]

    def path(a, b, lift=.0016, n=7):
        q = [on_top(P, a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t) for t in np.linspace(0, 1, n)]
        return np.array([p + nn * (lift * (.55 + .45 * np.sin(np.pi * t))) for (p, nn), t in zip(q, np.linspace(0, 1, n))]), np.array([nn for _, nn in q])
    for i, (y, w) in enumerate(zip(ys, hw)):
        if i == 0:
            p, n = path((-w, y), (w, y + .0008), .0026)
            o.join(strap(place(p), n, .0062, .0022, WHITE, 16))
        if i + 1 < len(ys):
            for s in (1, -1):
                p, n = path((s * w, y), (-s * hw[i + 1], ys[i + 1]), .0024 + .0014 * (s > 0))
                o.join(strap(place(p), n, .0058, .0020, WHITE, 16))
                e, en = on_top(P, s * (w + .001), y)
                o.join(strap(place(np.array([e + en * .0022 + [s * -.004, 0, 0], e + en * .0024, e + en * .0004 + [s * .0048, 0, -.0006]])), en, .0066, .0020, WHITE, 8))
    # ちょう結び
    kn = np.array([0.0, -.0800, .1010])
    fw = np.array([0, -.75, .66])
    R = lambda *q: place(np.array([kn + np.array(x) for x in q]))
    for s in (1, -1):
        o.join(strap(R((0, -.002, .002), (s * .010, -.0055, .0040), (s * .0230, -.0070, -.0010), (s * .0335, -.0055, -.0105), (s * .0345, -.0035, -.0165), (s * .0290, -.0035, -.0170), (s * .0175, -.0045, -.0095), (s * .006, -.0030, -.0020), (0, -.001, 0)),
                     fw + [s * .35, 0, 0], [.0055, .0068, .0070, .0068, .0062, .0066, .0066, .0050], .0018, WHITE, 34))
        o.join(strap(R((0, -.002, -.001), (s * .0080, -.0085, -.0110), (s * .0165, -.0165, -.0235), (s * .0265, -.0230, -.0395), (s * .0325, -.0260, -.0510)), fw + [s * .45, 0, 0], [.0050, .0052, .0050, .0044, .0030], .0016, WHITE, 18))
    b = strap(R((0, -.0028, .0085), (0, -.0062, .0030), (0, -.0060, -.0040), (0, -.0024, -.0085)), np.array([0, -1.0, .3]), [.0070, .0090, .0092, .0070], .0030, WHITE, 9)
    o.join(b)
    return o


def heel_tab():
    p = np.array([[0, .0585, .0960], [0, .0560, .1090], [0, .0545, .1220], [0, .0540, .1330], [0, .0500, .1370], [0, .0455, .1320], [0, .0440, .1200]])
    n = np.array([[0, 1, .1], [0, 1, .0], [0, 1, .1], [0, .3, 1], [0, -.6, .8], [0, -1, 0], [0, -1, 0]])
    return strap(place(p), n, [.0150, .0150, .0148, .0145, .0145, .0148, .0148], .0022, NAVY, 24)


def shoe():
    m = Mesh('SR_Shoe_L', 'M_SR_Shoes')
    u = upper()
    for q in (midsole(), u, tongue(u._P), laces(u._P), heel_tab()):
        m.join(q)
    return m


def shoe_parts():
    l = shoe()
    r = l.mirrored()
    return dict(SR_Shoe_L=l, SR_Shoe_R=r)
