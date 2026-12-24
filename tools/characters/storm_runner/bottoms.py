"""ショーツ、その下の黒いコンプレッションショーツ、靴下。"""
import numpy as np
from srkit import *
import limbs as L
import shoes as SH

N = 52              # 腰まわりの列（左右で半分ずつ）
CR = 4              # 股の下をつなぐ辺の数


def dense(n, a0, a1, c, w, k):
    """a0 から a1 までを n 等分する角度。c の近くを（周期で見て）k 倍ほど細かくする。"""
    a = np.linspace(a0, a1, 2001)
    d = (a - c + np.pi) % (2 * np.pi) - np.pi
    r = 1 + (k - 1) * np.exp(-(d / w) ** 2)
    m = np.r_[0, np.cumsum((r[1:] + r[:-1]) / 2)]
    return np.interp(np.linspace(0, m[-1], n + 1), m, a)


SIDE = np.radians(8)          # わきの切れ込みの角度


def pelvis(z, phi, grow=0.0, n=2.35):
    """腰まわりの断面。phi は 0 = 本人の左、90 度 = 前。"""
    w = pchip([.700, .735, .770, .800, .840, .880, .920], [.1405, .1430, .1435, .1405, .1330, .1270, .1230], z) + grow
    yf = pchip([.700, .735, .770, .800, .840, .880, .920], [-.0850, -.0880, -.0900, -.0910, -.0900, -.0890, -.0880], z) - grow
    yb = pchip([.700, .735, .770, .800, .828, .845, .880, .920], [.0600, .0720, .0815, .0830, .0780, .0690, .0610, .0580], z) + grow
    c, s = np.cos(phi), np.sin(phi)
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    ym = (yf + yb) / 2 * .5
    return np.stack([w * c * r, ym - np.where(s > 0, ym - yf, yb - ym) * s * r, np.broadcast_to(z, np.shape(c))], -1)


def trousers(name, mat, zs, z_cr, leg_rows, legfun, grow, uvr, blend=1.6, share=False, N=N):
    """腰の輪が股で 2 つに分かれて脚の筒になる形。

    zs: 腰の行（上から）、z_cr: 股の高さ、legfun(t, phi) -> 脚の筒（t = 0 が股のすぐ下、1 がすそ）。
    share: 左右の脚で同じ絵を（鏡に映して）使う。脚 1 本に絵の幅の全部を使えるので、縫い目まで細かく描ける。
    """
    m = Mesh(name, mat)
    # 0 列目が前の真ん中。わきを細かく
    half = dense(N // 2, np.pi / 2, 3 * np.pi / 2, np.pi - SIDE, .42, 2.6)
    ph = np.r_[half, (3 * np.pi - half[::-1])[1:-1]]
    P = np.array([pelvis(z, ph, grow) for z in zs])
    u0, v0, u1, v1 = uvr
    GAP = .012                                                      # 腰と脚の絵の島の間（つながった絵にすると、継ぎ目に線がにじむ）
    vrow = lambda k, n: v1 + (v0 - v1) * k / n
    R = len(zs)
    T = R + leg_rows
    uv = np.stack([np.stack([u0 + (u1 - u0) * np.linspace(0, 1, N + 1), np.full(N + 1, vrow(k, T))], 1) for k in range(R)])
    m.grid(P, uv, close_u=True)
    base = (R - 1) * N
    H = N // 2
    # 股の下: 前の真ん中から後ろの真ん中へ
    f0, b0 = P[-1, 0], P[-1, H]
    cr = []
    for i in range(1, CR):
        t = i / CR
        p = f0 * (1 - t) + b0 * t
        p[2] = z_cr - .004 * np.sin(np.pi * t)
        p[1] = f0[1] + (b0[1] - f0[1]) * (.5 + .5 * np.sin(np.pi * (t - .5)) * .86)
        cr.append(p)
    ci = [len(m.v) + i for i in range(CR - 1)]
    m.v.extend([q.tolist() for q in cr])
    rings = {}
    for side in (0, 1):
        # 左（列 H..N→ x>0?）と右
        cols = list(range(0, H + 1)) if side == 0 else list(range(H, N)) + [0]
        ring = [base + j for j in cols]
        inner = ci[::-1] if side == 0 else ci
        top = ring + inner
        TP = np.asarray(m.v)[top]
        sx = np.sign(TP[:, 0].mean())
        # 脚の筒の角度: 上の輪の点を、脚の中心から見た角度で並べる
        K = len(top)
        c = np.array([sx * .0790, -.012, 0])
        a = np.arctan2(-(TP[:, 1] - c[1]) / .092, (TP[:, 0] - c[0]) * sx / .074)
        a = np.unwrap(a)
        # 均等に近づける
        sg = np.sign(a[-1] - a[0])
        e = dense(K, a[0], a[0] + sg * 2 * np.pi, SIDE, .46, 3.0)[:-1]
        prev = top
        for r in range(1, leg_rows + 1):
            t = r / leg_rows
            aa = a * (1 - min(1, t * 1.4)) + e * min(1, t * 1.4)
            q = legfun(t, aa, TP[:, 2])
            q[:, 0] *= sx
            if t < 1:                                   # 上の輪からなめらかに移る
                g = (1 - t) ** blend
                q[:, :2] = q[:, :2] * (1 - g) + TP[:, :2] * g
            idx = [len(m.v) + i for i in range(K)]
            m.v.extend(q.tolist())
            uu = np.linspace(0, 1, K + 1)
            ua = u0 + (u1 - u0) * ((uu * .492) if side == 0 else (.508 + uu * .492))
            ub = ua[1:]
            if share:
                k_ = np.arange(K) if side == 0 else (H - 1 - np.arange(K)) % K
                ua, ub = (u0 + (u1 - u0) * (k_ + e_) / K for e_ in ((0, 1) if side == 0 else (1, 0)))
            va, vb = (v0 + (vrow(R - 1, T) - GAP - v0) * (1 - k_ / leg_rows) for k_ in (r - 1, r))
            for i in range(K):
                j = (i + 1) % K
                f = [prev[i], idx[i], idx[j], prev[j]]
                m.f.append(f)
                m.uv.append([(ua[i], va), (ua[i], vb), (ub[i], vb), (ub[i], va)])
                m.m.append(0)
            prev = idx
        rings[side] = prev
    n = m.normals()
    if np.dot(n[2 * N + N // 4], np.asarray(m.v)[2 * N + N // 4] * [1, 1, 0]) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
        flip = True
    else:
        flip = False
    m._flip = flip
    m._rings = rings
    return m


def hem(m, ring, drops, uvv, flip):
    """すその折り返し。drops は (内側へ, 上へ) の並び。"""
    p = np.asarray(m.v)[ring]
    c = p.mean(0)
    K = len(ring)
    d = unit((p - c) * [1, 1, 0])
    prev = list(ring)
    for inn, up in drops:
        q = p - d * inn + np.array([0, 0, up])
        idx = [len(m.v) + i for i in range(K)]
        m.v.extend(q.tolist())
        for i in range(K):
            j = (i + 1) % K
            f = [prev[i], idx[i], idx[j], prev[j]]
            m.f.append(f[::-1] if flip else f)
            m.uv.append([uvv] * 4)
            m.m.append(0)
        prev = idx


CP_HEM = .6870          # 黒いコンプレッションショーツのすその高さ
CP_GROW = .0014         # 肌からの浮き。薄い伸びる布なので、厚みはほとんど見せない


def compression():
    """薄い伸びる布のショーツ。肌にぴったり沿わせ、すそは 1 mm に満たない厚みで肌に着ける。"""
    def lf(t, a, zt):
        z = zt + (CP_HEM - zt) * t
        hide = smoothstep(.738, .756, z) * smoothstep(.35, -.25, np.cos(a))              # ショーツの股の布から出ないように、見えない所は細く
        return L.leg_point(z, a, CP_GROW - .0065 * hide, False)
    m = trousers('SR_CompressionShorts', 'M_SR_Compression', np.linspace(.870, .802, 5), .786, 11, lf, -.0070, (.01, .01, .99, .99), 2.6, share=True)
    line = np.ones(len(m.v))
    for r in m._rings.values():
        line[r] = .45                                                    # すその輪郭線は細く（太いと布が厚く見える）
        hem(m, r, [(.0006, -.0002), (.0016, .0012), (.0036, .0060)], (.5, .005), m._flip)
    m.attrs['outline'] = np.r_[line, np.full(len(m.v) - len(line), .30)]
    return m


SH_HEM = .7265


def shorts_hem_z(a):
    """すその高さ。前の身頃の角は丸く上がり、後ろの身頃との間に切れ込みができる（立ち絵の白いふちから読んだ）。"""
    d = np.degrees((np.asarray(a) + np.pi) % (2 * np.pi) - np.pi)
    x = [-180, -60, -36, -22, -14, -8, -3, 2, 7, 12, 18, 25, 33, 43, 56, 72, 90, 180]
    y = [.7270, .7275, .7300, .7370, .7460, .7580, .7720, .7820, .7805, .7740, .7650, .7560, .7480, .7415, .7355, .7305, .7280, .7270]
    return pchip(x, y, d)


def shorts():
    def lf(t, a, zt):
        z = zt + (shorts_hem_z(a) - zt) * t
        c, s = np.cos(a), np.sin(a)
        n = 2.3
        r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
        w_out = .0745 + .0035 * t
        w_in = .0770 - .0010 * t
        # 後ろの身頃は、切れ込みの所で外へ開く
        d = (np.asarray(a) + np.pi) % (2 * np.pi) - np.pi
        flare = .0085 * t * np.exp(-((d + np.radians(13)) / .24) ** 2) - .0030 * t * np.exp(-((d - np.radians(22)) / .34) ** 2)
        x = .0830 + (np.where(c > 0, w_out, w_in) + flare) * c * r
        y = -.0060 - np.where(s > 0, .0905 + .0070 * t, .0880 + .0030 * t) * s * r
        # すその波（前は股から外へ流れる引きつれ）
        y = y - np.where(s > 0, 1, -1) * .0022 * t * np.cos(3.2 * a + .6) * np.abs(s)
        return np.stack([x, y, np.broadcast_to(z, x.shape)], -1)
    m = trousers('SR_Shorts', 'M_SR_Shorts', np.array([.905, .888, .872, .857, .842, .828, .815, .803, .793]), .7640, 7, lf, .0125, (.01, .06, .99, .99), N=76)
    # 引きつれとしわ
    v = np.asarray(m.v)
    n = m.normals()
    fold = np.zeros(len(v))
    for ang, z0, slope, amp, wd in ((62, .800, .55, .0030, .012), (45, .835, .75, .0026, .013), (118, .800, -.55, .0030, .012), (136, .838, -.75, .0026, .013),
                                    (245, .800, .5, .0026, .013), (295, .800, -.5, .0026, .013), (270, .845, 0, .0022, .016)):
        a = np.radians(ang)
        th = np.arctan2(-v[:, 1], v[:, 0]) % (2 * np.pi)
        da = (th - a + np.pi) % (2 * np.pi) - np.pi
        zz = z0 + slope * da * .12
        fold += amp * np.exp(-((v[:, 2] - zz) / wd) ** 2) * np.exp(-(da / .42) ** 2)
    v = v + n * (fold - .0008)[:, None] * smoothstep(.735, .765, v[:, 2])[:, None]
    m.v = v.tolist()
    for r in m._rings.values():
        hem(m, r, [(.0008, -.0010), (.0030, -.0004), (.0062, .0040), (.0110, .0120)], (.5, .02), m._flip)
    return m


def socks():
    o = Mesh('SR_Socks', 'M_SR_Socks')
    zs = np.array([.2175, .2135, .2060, .1960, .1860, .1740, .1600, .1450, .1300, .1150, .1000, .0820])
    ph = np.linspace(0, 2 * np.pi, 24, endpoint=False) + np.pi * 1.25
    rows, K = [], len(zs)
    # 口の折り返し（内側から外へ）
    for g, dz in ((.0002, -.0070), (.0004, .0002), (.0014, .0012)):
        rows.append(L.leg_point(np.full(24, zs[0] + dz), ph, g, False))
    for i, z in enumerate(zs):
        g = .0025 - .0003 * smoothstep(.206, .196, z) + .0006 * np.sin(i * 2.2) * (z < .18)
        p = L.leg_point(np.full(24, z), ph, g, False)
        if z < .128:                                     # 足首から足へ: 靴の中で前へ広がる
            t = smoothstep(.128, .082, z)
            p[:, 1] = np.where(p[:, 1] < .035, p[:, 1] - .022 * t * np.clip((.035 - p[:, 1]) / .03, 0, 1), p[:, 1] + .010 * t * np.clip((p[:, 1] - .035) / .03, 0, 1))
        rows.append(p)
    P = np.array(rows)
    P[P[..., 2] < .125] = SH.keep_inside(P[P[..., 2] < .125])
    R = len(P)
    v = np.r_[.99, .985, .975, .97 - .95 * (zs[0] - zs) / (zs[0] - zs[-1])]
    uv = np.stack([np.stack([.01 + .98 * np.linspace(0, 1, 25), np.full(25, a)], 1) for a in v])
    m = Mesh('s', 'M_SR_Socks')
    m.grid(P, uv, close_u=True)
    k = 7 * 24
    if np.dot(m.normals()[k], P[7, 0] - P[7].mean(0)) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    o.join(m)
    o.join(m.mirrored())
    return o


def bottom_parts():
    return dict(SR_Shorts=shorts(), SR_CompressionShorts=compression(), SR_Socks=socks())
