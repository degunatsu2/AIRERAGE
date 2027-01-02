"""紺の細身のジーンズ。腰の帯・ベルト通し・ボタン・すその折り返しは、上に重ねた別の布。

脚の太さは、大人の女性の 3D モデル 3 体の断面（足首から目までの高さを 1 とした割合）と立ち絵の間。ひざで細く、ふくらはぎの外側がふくらみ、足首で締まる（docs/30）。
立ち絵は片足に体重をのせて立っているので、左右は平均した。
"""
import numpy as np
from srkit import *

N = 56                                   # 腰まわりの列（左右で半分ずつ）
CR = 4                                   # 股の下をつなぐ辺の数
LEG_ROWS = 24
Z_CR = .8660                             # 股の高さ
AX, AY = .0910, .0390                    # 足首の中心
MAT = 'M_ST_Jeans'


def tab(t, z):
    a = np.array(t)
    return pchip(a[:, 0], a[:, 1:], z)


# 腰: 高さ、幅の半分、前、後ろ
_HIP = [(.860, .1465, -.0915, .0890), (.878, .1430, -.0925, .0905), (.897, .1380, -.0935, .0910), (.925, .1300, -.0945, .0895), (.955, .1226, -.0948, .0860), (.985, .1157, -.0940, .0815),
        (1.010, .1104, -.0925, .0770), (1.030, .1060, -.0900, .0725), (1.045, .1035, -.0885, .0700)]
# 脚: 高さ、中心 x、中心 y、幅の半分、前、後ろ
_LEG = [(.200, .0908, .0400, .0268, .0300, .0320), (.220, .0910, .0400, .0270, .0302, .0322), (.250, .0914, .0412, .0277, .0310, .0334), (.280, .0922, .0428, .0294, .0322, .0356), (.320, .0936, .0436, .0336, .0350, .0406),
        (.360, .0944, .0416, .0384, .0388, .0454), (.400, .0939, .0372, .0414, .0424, .0484), (.430, .0922, .0322, .0418, .0440, .0490), (.465, .0890, .0222, .0400, .0453, .0472), (.500, .0862, .0120, .0383, .0458, .0450),
        (.530, .0846, .0060, .0384, .0470, .0444), (.560, .0838, .0030, .0396, .0484, .0460), (.600, .0834, .0010, .0425, .0506, .0500), (.650, .0830, -.0010, .0475, .0547, .0552), (.700, .0822, -.0030, .0535, .0602, .0616),
        (.750, .0804, -.0040, .0601, .0663, .0680), (.800, .0780, -.0040, .0664, .0722, .0740), (.840, .0759, -.0030, .0708, .0766, .0780), (.866, .0745, -.0020, .0728, .0788, .0798)]


def pelvis(z, phi, grow=0.0, n=2.35):
    """腰まわりの断面。phi は 0 = 本人の左、90 度 = 前。"""
    q = tab(_HIP, np.full(np.shape(phi), float(z)))
    w, yf, yb = q[..., 0] + grow, q[..., 1] - grow, q[..., 2] + grow
    c, s = np.cos(phi), np.sin(phi)
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    ym = (yf + yb) / 2 * .5
    return np.stack([w * c * r, ym - np.where(s > 0, ym - yf, yb - ym) * s * r, np.broadcast_to(z, np.shape(c))], -1)


# 布のたるみ: 高さ、その幅、向き（度。0 = 外、90 = 前、180 = 内、270 = 後ろ）、その幅、かたむき（度あたりの高さ）、量
_CREASE = ((.545, .010, 60, 62, -.00010, .0016), (.518, .009, 118, 60, .00012, -.0016), (.498, .010, 64, 64, -.00014, .0022), (.474, .010, 122, 58, .00010, .0014),
           (.512, .011, 262, 46, .0, -.0026), (.488, .010, 284, 50, .0001, .0018), (.535, .010, 250, 50, -.0001, .0016),
           (.305, .010, 76, 70, -.00016, .0018), (.286, .008, 150, 60, .00014, .0016), (.300, .010, 260, 60, .0001, .0018), (.322, .011, 20, 60, .0, .0012),
           # 正面から見た輪郭に出る、ひざとすその上のたるみ（外側 0 度・内側 180 度）
           (.552, .010, 0, 46, .0, .0022), (.531, .008, 2, 44, .0, -.0015), (.511, .010, 4, 46, .0, .0021), (.533, .010, 180, 44, .0, .0021), (.513, .008, 180, 42, .0, -.0014), (.493, .010, 178, 44, .0, .0017),
           (.296, .009, 356, 46, .0, .0017), (.288, .009, 184, 44, .0, .0016))


def leg_point(z, phi, grow=0.0, crease=True):
    """左脚の布の面。phi は 0 = 外側、90 度 = 前、180 度 = 内側、270 度 = 後ろ。"""
    z, phi = np.broadcast_arrays(np.asarray(z, float), np.asarray(phi, float))
    q = tab(_LEG, z.ravel()).reshape(*z.shape, 5)
    cx, cy, w, f, b = (q[..., k] for k in range(5))
    if crease:
        d = np.degrees(phi)
        for z0, dz, a0, da, sl, h in _CREASE:
            e = (d - a0 + 180) % 360 - 180
            grow = grow + h * np.exp(-((z - z0 - sl * e) / dz) ** 2) * np.exp(-(e / da) ** 2)
    c, s = np.cos(phi), np.sin(phi)
    n = 2.14
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    return np.stack([cx + (w + grow) * c * r, cy - (np.where(s > 0, f, b) + grow) * s * r, z], -1)


CUFF_TOP, CUFF_LOW = .2690, .2235        # すその折り返し
UV_HIP, UV_LEG, UV_CUFF, UV_BAND, UV_BITS = (.004, .690, .996, .900), (.004, .130, .996, .678), (.004, .004, .996, .118), (.004, .912, .800, .972), (.820, .912, .996, .996)
METAL, DARK = (.990, .950), (.990, .920)


def dense(n, a0, a1, c, w, k):
    """a0 から a1 までを n 等分する角度。c の近くを（周期で見て）k 倍ほど細かくする。"""
    a = np.linspace(a0, a1, 2001)
    d = (a - c + np.pi) % (2 * np.pi) - np.pi
    r = 1 + (k - 1) * np.exp(-(d / w) ** 2)
    m = np.r_[0, np.cumsum((r[1:] + r[:-1]) / 2)]
    return np.interp(np.linspace(0, m[-1], n + 1), m, a)


def box(r, a, b):
    return r[0] + (r[2] - r[0]) * a, r[1] + (r[3] - r[1]) * b


def body():
    """腰の輪が股で 2 つに分かれて、脚の筒になる形。"""
    m = Mesh('ST_Jeans', MAT)
    H = N // 2
    half = dense(H, np.pi / 2, 3 * np.pi / 2, np.pi, .5, 1.5)           # 0 列目が前の真ん中
    ph = np.r_[half, (3 * np.pi - half[::-1])[1:-1]]
    zs = np.array([1.0060, .9950, .9820, .9680, .9540, .9400, .9265, .9140, .9020, .8905, .8790])
    P = np.array([pelvis(z, ph) for z in zs])
    R = len(zs)
    vr = (zs - zs[-1]) / (zs[0] - zs[-1])
    uv = np.stack([np.stack([UV_HIP[0] + (UV_HIP[2] - UV_HIP[0]) * np.linspace(0, 1, N + 1), np.full(N + 1, UV_HIP[1] + (UV_HIP[3] - UV_HIP[1]) * k)], 1) for k in vr])
    m.grid(P, uv, close_u=True)
    base = (R - 1) * N
    f0, b0 = P[-1, 0], P[-1, H]
    ci = []
    for i in range(1, CR):                                                     # 股の下: 前の真ん中から後ろの真ん中へ
        t = i / CR
        y = f0[1] + (b0[1] - f0[1]) * (.5 + .5 * np.sin(np.pi * (t - .5)) * .80)
        ci.append(len(m.v))
        m.v.append([0., y, Z_CR - .0035 * np.sin(np.pi * t)])
    m.legs, lo, hi = [], _LEG[0][0], Z_CR
    for side in (0, 1):
        cols = list(range(0, H + 1)) if side == 0 else list(range(H, N)) + [0]
        top = [base + j for j in cols] + (ci[::-1] if side == 0 else ci)
        TP = np.asarray(m.v)[top]
        sx = np.sign(TP[:, 0].mean())
        K = len(top)
        a = np.unwrap(np.arctan2(-(TP[:, 1] + .002) / .085, (TP[:, 0] * sx - .0745) / .073))
        sg = np.sign(a[-1] - a[0])
        e = a[0] + sg * 2 * np.pi * np.arange(K) / K
        zt = TP[:, 2]
        rows = [.853, .838, .820, .800, .778, .754, .728, .700, .672, .645, .619, .594, .571, .550, .531, .513, .496, .479, .461, .440, .416, .388, .358, .330, .308, .290, .274, .258, .244]
        idx, seq = top, [top]
        k_ = np.arange(K) if side == 0 else (H - 1 - np.arange(K)) % K           # 絵の横の位置: どちらの脚も、前の内 → 外 → 後ろ → 内
        u = np.stack([k_ + (0 if side == 0 else 1), k_ + (1 if side == 0 else 0)], 1) / K * .490 + (.505 if sx > 0 else .005)
        pv = np.ones(K)
        for r, z in enumerate(rows):
            t = smoothstep(0, 6, r + 1.)
            aa = a * (1 - t) + e * t
            zz = z - (zt.max() - zt) * max(0, 1 - (r + 1) / 4) * .55
            q = leg_point(zz, aa)
            g = (1 - smoothstep(0, 5.5, r + 1.)) ** 1.2
            q[:, 0] *= sx
            q[:, :2] = q[:, :2] * (1 - g) + TP[:, :2] * g
            q[:, 0] = np.where(q[:, 0] * sx < .0006, sx * .0006, q[:, 0])
            new = [len(m.v) + i for i in range(K)]
            m.v.extend(q.tolist())
            cv = np.clip((zz - rows[-1]) / (zt.max() - rows[-1]), 0, 1)
            for i in range(K):
                j = (i + 1) % K
                m.f.append([idx[i], new[i], new[j], idx[j]])
                m.uv.append([box(UV_LEG, u[i, 0], pv[i]), box(UV_LEG, u[i, 0], cv[i]), box(UV_LEG, u[i, 1], cv[j]), box(UV_LEG, u[i, 1], pv[j])])
                m.m.append(0)
            idx, pv = new, cv
            seq.append(new)
        m.legs.append((sx, seq))
    nr = m.normals()
    if nr[2 * N + N // 4] @ (np.asarray(m.v)[2 * N + N // 4] * [1, 1, 0]) < 0:
        m.f, m.uv = [f[::-1] for f in m.f], [u[::-1] for u in m.uv]
    return m


def cuffs():
    """すその折り返し。布を 2 回折った厚みと、左右で少し違うよれ。"""
    K, m = 30, Mesh('c', MAT)
    ph = np.linspace(0, 2 * np.pi, K, endpoint=False) + np.pi * 1.5             # 継ぎ目は後ろ
    d = np.degrees(ph)
    for sx in (1, -1):
        w = 1.2 if sx > 0 else -.9
        tilt = .0032 * np.cos(ph - w) + .0012 * np.sin(3 * ph + w)
        low = .0016 * np.sin(2 * ph + w * .7)
        rows = []
        for z, g in ((.2420, .0005), (.2280, .0010), (CUFF_LOW + .0006, .0026), (CUFF_LOW + .0008, .0050), (.2290, .0066), (.2380, .0070), (.2480, .0072), (.2580, .0080), (CUFF_TOP - .0016, .0092), (CUFF_TOP, .0082),
                     (CUFF_TOP - .0010, .0058), (CUFF_TOP - .0090, .0022)):
            k = smoothstep(CUFF_LOW, CUFF_TOP, z)
            cr = sum(h * np.exp(-((((d - a0 + 180) % 360 - 180) - sl * (z - .246) * 1e3) / da) ** 2) for a0, da, sl, h in
                     ((70 + 12 * sx, 13, 1.1, -.0026), (112 + 8 * sx, 15, -1.0, .0020), (30, 18, -.7, .0016), (165, 20, .8, -.0016), (250, 22, 1.0, .0018), (300, 20, -.9, -.0018)))
            q = leg_point(np.full(K, z), ph, g + cr * smoothstep(.0030, .0070, g), False)
            q[:, 2] += tilt * k + low * (1 - k)
            rows.append(q * [sx, 1, 1])
        P = np.array(rows)
        L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[:, 0], axis=0), axis=1))]
        u = np.linspace(0, 1, K + 1) * .490 + (.505 if sx > 0 else .005)
        uv = np.stack([np.stack([UV_CUFF[0] + (UV_CUFF[2] - UV_CUFF[0]) * u, np.full(K + 1, UV_CUFF[1] + (UV_CUFF[3] - UV_CUFF[1]) * k)], 1) for k in L / L[-1]])
        o = Mesh('c', MAT)
        o.grid(P, uv, close_u=True)
        if o.normals()[6 * K] @ (P[6, 0] - P[6].mean(0)) < 0:
            o.f, o.uv = [f[::-1] for f in o.f], [x[::-1] for x in o.uv]
        m.join(o)
    return m


BAND_LOW, BAND_TOP = .9960, 1.0250


def band_z(ph, z):
    """腰の帯は、後ろが 1 cm ほど高い。"""
    return z + .0100 * np.clip(-np.sin(ph), 0, 1) ** 1.3


def waist():
    """腰の帯（厚み 3 mm）と、ベルト通し 2 本、前のボタン。"""
    m = Mesh('w', MAT)
    ph = np.linspace(0, 2 * np.pi, N, endpoint=False) + np.pi * 1.5
    rows = []
    for z, g in ((BAND_LOW, .0002), (BAND_LOW - .0004, .0026), (BAND_LOW + .0020, .0034), ((BAND_LOW + BAND_TOP) / 2, .0034), (BAND_TOP - .0018, .0034), (BAND_TOP, .0024), (BAND_TOP - .0006, .0), (BAND_TOP - .0120, -.0010)):
        zz = band_z(ph, z)
        rows.append(np.array([pelvis(a, b, g) for a, b in zip(zz, ph)]))
    P = np.array(rows)
    vv = [0, .05, .11, .50, .89, .95, .975, 1]
    uv = np.stack([np.stack([UV_BAND[0] + (UV_BAND[2] - UV_BAND[0]) * np.linspace(0, 1, N + 1), np.full(N + 1, UV_BAND[1] + (UV_BAND[3] - UV_BAND[1]) * k)], 1) for k in vv])
    m.grid(P, uv, close_u=True)
    if m.normals()[3 * N] @ (P[3, 0] - P[3].mean(0)) < 0:
        m.f, m.uv = [f[::-1] for f in m.f], [x[::-1] for x in m.uv]
    # ベルト通し
    for i, a in enumerate(np.radians([61, 119])):                            # 見えるのは前の 2 本だけ（ほかは上着の中）
        w = .0046 / .1000
        prof = [(BAND_LOW - .0100, .0006), (BAND_LOW - .0098, .0030), (BAND_LOW - .0040, .0056), ((BAND_LOW + BAND_TOP) / 2, .0066), (BAND_TOP - .0010, .0060), (BAND_TOP + .0030, .0042), (BAND_TOP + .0026, .0006)]
        g = np.array([[pelvis(float(band_z(np.array(b), z)), b, h * (1 if abs(s) < 1 else .55)) for b, s in ((a + w * k, k) for k in (-1, -.72, .72, 1))] for z, h in prof])
        o = Mesh('l', MAT)
        u = np.stack([np.stack([UV_BITS[0] + (UV_BITS[2] - UV_BITS[0]) * (np.array([0, .12, .88, 1]) * .16 + .18 * i), np.full(4, UV_BITS[1] + (UV_BITS[3] - UV_BITS[1]) * (.02 + .96 * k / 6))], 1) for k in range(7)])
        o.grid(g, u)
        if o.normals()[13] @ (g[3, 1] * [1, 1, 0]) < 0:
            o.f, o.uv = [f[::-1] for f in o.f], [x[::-1] for x in o.uv]
        m.join(o)
    # ボタン: 皿の形
    zc = (BAND_LOW + BAND_TOP) / 2
    c = pelvis(zc, np.pi / 2, .0034)
    t = np.linspace(0, 2 * np.pi, 16, endpoint=False)
    o = Mesh('b', MAT)
    ring = lambda r, d: np.stack([c[0] + r * np.cos(t), np.full(16, c[1] - d), c[2] + r * np.sin(t)], 1)
    P = np.array([ring(.0062, -.0006), ring(.0066, .0016), ring(.0060, .0028), ring(.0047, .0030), ring(.0042, .0022), ring(.0010, .0022)])
    mu = np.array([METAL[0], METAL[1]])
    rr = [1.0, .96, .86, .68, .60, .10]
    uv = np.stack([np.stack([mu[0] - .0 * k + 0 * np.r_[t, 0], np.full(17, mu[1])], 1) for k in rr])
    o.grid(P, uv, close_u=True)
    o.v.append((c + [0, -.0022, 0]).tolist())
    for i in range(16):
        o.f.append([5 * 16 + i, 5 * 16 + (i + 1) % 16, len(o.v) - 1]), o.uv.append([tuple(mu)] * 3), o.m.append(0)
    if o.normals()[2 * 16] @ np.array([0, -1, 0]) < 0:
        o.f, o.uv = [f[::-1] for f in o.f], [x[::-1] for x in o.uv]
    # ボタンの色は、面ごとに変える（ふち = 明るい、溝 = 暗い）。絵の中の銀の島を読む
    bx = (.945, .915, .995, .965)
    V = np.asarray(o.v)
    o.uv = [[((bx[0] + bx[2]) / 2 + (V[i, 0] - c[0]) / .0068 * (bx[2] - bx[0]) / 2, (bx[1] + bx[3]) / 2 + (V[i, 2] - c[2]) / .0068 * (bx[3] - bx[1]) / 2) for i in f] for f in o.f]
    m.join(o)
    m.attrs['outline'] = np.ones(len(m.v))
    return m


def jeans():
    m = body()
    n = len(m.v)
    legs = m.legs
    a = np.ones(n)
    c, w = cuffs(), waist()
    c.attrs['outline'], m.attrs['outline'] = np.ones(len(c.v)), a
    m.join(c)
    m.join(w)
    m.legs, m.body_n, m.cuff_n = legs, n, n + len(c.v)
    return m


def pants_parts():
    return dict(ST_Jeans=jeans())
