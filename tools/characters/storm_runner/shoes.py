"""ランニングシューズ。足首のまわりの放射状の線（つま先・横・かかと）ごとに、底のふちから履き口までの輪郭を決める。

左足の座標で作り、右は反転する。x = 外側、y = 後ろ、z = 上。
"""
import numpy as np
from srkit import *

AX, AY = .0905, .0400                  # 足首の中心
TOE_OUT = np.radians(12.0)              # つま先の開き
# 底の輪郭（足の座標: x 外側、y 後ろ。足首の中心が原点）
_SOLE = np.array([(.000, -.2030), (.024, -.1980), (.0430, -.1800), (.0535, -.1500), (.0560, -.1180), (.0520, -.0780), (.0455, -.0360), (.0430, .0060), (.0430, .0400), (.0370, .0610), (.0200, .0730),
                  (.000, .0755), (-.0200, .0730), (-.0360, .0610), (-.0415, .0400), (-.0400, .0060), (-.0385, -.0360), (-.0420, -.0780), (-.0490, -.1180), (-.0500, -.1500), (-.0430, -.1800), (-.0255, -.1980)])
NU = 40
WHITE, NAVY = (.03, .345), (.09, .345)            # 1 色だけの部品が使う、絵の中の点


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
    """底の反り: つま先とかかとが上がる（動画の横のコマから）。"""
    return .0030 * smoothstep(-.140, -.207, y) ** 1.6 + .0055 * smoothstep(.040, .085, y)


def white_top(y):
    """白い中敷きの上のふちの高さ。つま先の先で低く、かかとへ向かって高くなる。"""
    return pchip([-.207, -.187, -.165, -.135, -.100, -.053, -.020, .013, .047, .064, .078], [.0290, .0302, .0325, .0325, .0285, .0270, .0310, .0350, .0430, .0510, .0585], y)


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
    """a は 0 = 前（つま先側）から外側を回る角度。前の両わきが高く（ベロの横）、くるぶしの下で下がり、かかとで少し上がる。"""
    c, s = np.cos(a), np.sin(a)
    d = np.abs(np.degrees((np.asarray(a) + np.pi) % (2 * np.pi) - np.pi))
    x = .0350 * s
    y = -.0075 - np.where(c > 0, .0560, .0580) * c
    z = pchip([0, 18, 36, 55, 78, 105, 130, 155, 180], [.1070, .1130, .1235, .1225, .1080, .0985, .0990, .1075, .1120], d)
    return np.stack([x, y, z], -1)


ROWS = np.array([0, .07, .14, .22, .31, .40, .49, .58, .67, .76, .84, .92, 1.0])
_RIDGE = np.array([(-.2050, .0565), (-.1960, .0585), (-.1850, .0605), (-.1700, .0630), (-.1500, .0675), (-.1300, .0740), (-.1100, .0825), (-.0900, .0945), (-.0700, .1055), (-.0500, .1120), (.0, .1150)])

def upper():
    k, nr = sole_outline(NU, 0)
    k = k + nr * (-.0034 + .0028 * smoothstep(-.07, -.14, k[:, 1]))[:, None]
    a = 2 * np.pi * np.linspace(0, 1, NU, endpoint=False)             # 底の輪の、前を 0 とした並び
    op = opening(a)
    if k[1, 0] < 0:
        op[:, 0] *= -1
    d = np.abs((a + np.pi) % (2 * np.pi) - np.pi)
    fr = 1 - smoothstep(np.radians(62), np.radians(112), d)            # つま先の側
    zb = white_top(k[:, 1]) - .0025
    R = pchip([-.21, -.17, -.118, -.036], [.0380, .0440, .0540, .0480], k[:, 1])              # 丸みが終わるまでの、ふちからの距離
    rows = []
    for t in ROWS:
        # つま先〜甲: 高さの面（中心線の高さ × 丸い山）の上を、履き口へ向かって進む
        s1 = .50 * t ** 2.2 + .50 * t ** 1.5
        p1 = k * (1 - s1) + op[:, :2] * s1
        rg = pchip(_RIDGE[:, 0], _RIDGE[:, 1], p1[:, 1])
        q = np.clip(1 - np.linalg.norm(p1 - k, axis=1) / R, 0, 1)
        z1 = zb + (rg - zb) * (1 - q ** 2.1) ** (1 / 2.0)
        g = smoothstep(.58, 1, t)
        z1 = z1 * (1 - g) + op[:, 2] * g
        # 横〜かかと: 立ち上がってから履き口へすぼむ
        s2 = .30 * smoothstep(.1, 1, t) + .70 * t ** .95
        p2 = k * (1 - s2) + op[:, :2] * s2
        z2 = zb + (op[:, 2] - zb) * t ** .94
        side = np.sin(a) ** 2
        p2 = p2 + nr * (.0014 * np.sin(np.pi * min(t * 1.3, 1)) * side)[:, None]
        heel = np.clip(-np.cos(a), 0, 1) ** 2
        p2[:, 1] += heel * (.0050 * np.sin(np.pi * min(1, t * 1.15)) - .0035 * bump(t, .80, .14))
        p = p1 * fr[:, None] + p2 * (1 - fr)[:, None]
        rows.append(np.column_stack([p, z1 * fr + z2 * (1 - fr)]))
    P = np.array(rows)
    # つぎ目をならす（輪の向きと、下から上への向き）
    for _ in range(2):
        Q = P.copy()
        Q[1:-1] = P[1:-1] * .5 + (P[:-2] + P[2:]) * .25
        w = np.ones((len(P), 1, 1)) * .5
        w[0] = w[-1] = 0
        P = Q * (1 - w) + (np.roll(Q, 1, 1) + np.roll(Q, -1, 1)) * .5 * w
    m = Mesh('upper', 'M_SR_Shoes')
    uv = np.stack([np.stack([.005 + .99 * np.linspace(0, 1, NU + 1), np.full(NU + 1, .36 + .63 * t)], 1) for t in ROWS])
    m.grid(place(P), uv, close_u=True)
    # 履き口の厚み（内側へ折り返す）
    R = len(ROWS)
    c = np.array([0, -.004])
    prev = [(R - 1) * NU + i for i in range(NU)]
    top = P[-1]
    d = unit(top[:, :2] - c) * (.62 + .38 * (1 - fr))[:, None]              # 前（ベロの後ろ）は薄く
    for inn, up in ((.0020, .0034), (.0070, .0042), (.0110, .0002), (.0120, -.0220)):
        q = top.copy()
        q[:, :2] -= d * inn
        q[:, 2] += up
        idx = [len(m.v) + i for i in range(NU)]
        m.v.extend(place(q).tolist())
        for i in range(NU):
            j = (i + 1) % NU
            m.f.append([prev[i], idx[i], idx[j], prev[j]])
            m.uv.append([NAVY] * 4 if inn > .003 else [(.005 + .99 * i / NU, .992)] * 2 + [(.005 + .99 * (i + 1) / NU, .992)] * 2)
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
    hs = white_top(y) - zb
    wave = .0018 * np.sin(y * 95 + .6) * smoothstep(-.16, -.10, y)
    spec = [  # (外への張り出し, 高さの割合, 上乗せ, V)
        (-.0090, 0.0, .0000, .020), (-.0032, 0.0, .0009, .060), (.0000, 0.0, .0042, .095),           # 底（ライム）
        (.0010, 0.0, .0080, .130), (.0002, 0.0, .0092, .140),                                     # 底と白の間のみぞ
        (.0014, 0.0, .0104, .150), (.0026, .62, .0010, .220), (.0020, .88, .0002, .275), (.0004, 1.0, .0002, .310), (-.0050, 1.0, -.0012, .335)]
    rows, V = [], []
    for g, h, up, v in spec:
        w = wave * (1 if .1 < h < .95 else .0) + 0 * y
        if h == 0:                                    # つま先は下のかどを大きく丸める
            q = smoothstep(-.125, -.185, y)
            lo = 1 - (up / .0104)
            g, up = g - .0085 * q * lo ** 1.3, up + .0030 * q * (1 - lo ** 2)
        rows.append(np.column_stack([k0 + nr * (g + w)[:, None], zb + hs * h + up]))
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




def tongue(P):
    """ベロ: 甲から上へ立ち上がる、ふちの丸い板。白い札は絵で描く。"""
    m = Mesh('tongue', 'M_SR_Shoes')
    rows = []
    prof = [(-.0820, .0900, .0170), (-.0740, .0990, .0205), (-.0680, .1080, .0235), (-.0635, .1175, .0258), (-.0608, .1280, .0272), (-.0595, .1350, .0266), (-.0590, .1392, .0240), (-.0588, .1418, .0190), (-.0587, .1428, .0120)]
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
    ys = [-.1360, -.1200, -.1050, -.0910]                      # 段の位置（つま先側から）
    hw = [.0195, .0195, .0190, .0185]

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
    # ちょう結び（甲の面からの高さで置く）
    def on(*q):
        c, nn = [], []
        for x, y, h in q:
            e, en = on_top(P, x, y)
            c.append(e + en * h)
            nn.append(en)
        return place(np.array(c)), np.array(nn)
    ky = -.0830
    for s in (1, -1):
        c, nn = on((0, ky, .0040), (s * .0090, ky - .0010, .0075), (s * .0200, ky + .0010, .0085), (s * .0300, ky - .0060, .0075), (s * .0325, ky - .0140, .0055), (s * .0290, ky - .0180, .0045), (s * .0210, ky - .0140, .0042),
                   (s * .0110, ky - .0070, .0040), (s * .0030, ky - .0010, .0035))
        o.join(strap(c, nn + [s * .15, 0, 0], [.0050, .0060, .0066, .0066, .0060, .0060, .0062, .0056, .0046], .0018, WHITE, 36))
        c, nn = on((0, ky, .0040), (s * .0080, ky - .0085, .0062), (s * .0170, ky - .0210, .0066), (s * .0265, ky - .0360, .0056), (s * .0335, ky - .0520, .0036))
        o.join(strap(c, nn, [.0050, .0054, .0050, .0044, .0028], .0016, WHITE, 18))
    c, nn = on((0, ky + .0075, .0030), (0, ky + .0040, .0078), (0, ky - .0040, .0080), (0, ky - .0085, .0034))
    o.join(strap(c, nn, [.0074, .0092, .0092, .0074], .0028, WHITE, 9))
    return o


def heel_tab():
    p = np.array([[0, .0585, .0960], [0, .0560, .1090], [0, .0570, .1210], [0, .0600, .1330], [0, .0570, .1385], [0, .0510, .1340], [0, .0460, .1210], [0, .0410, .1080]])
    n = np.array([[0, 1, -.1], [0, 1, -.1], [0, 1, -.2], [0, .9, .6], [0, -.1, 1], [0, -.9, .4], [0, -1, .2], [0, -1, .2]])
    return strap(place(p), n, [.0190, .0190, .0185, .0175, .0170, .0180, .0190, .0190], .0050, NAVY, 24)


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
