"""濃い紫のつやのあるショートブーツ。

甲の革は 1 枚の筒: つま先の先から、面を前後の向きから水平の向きへ少しずつ倒しながら、足首の上まで続く（断面の両はしは、つま先〜土踏まずでは底のふち、かかとから上では後ろの真ん中の縫い目）。
底は、ふちの帯（コバ）・本底・かかとの積み革の 3 つ。左足の座標で作り、右は反転する。x = 外側、y = 後ろ、z = 上。原点は足首の中心の真下。
横の形は動画の真横のコマ、幅は立ち絵から。足の長さは、大人の女性の 3D モデル 3 体の割合に合わせた。
"""
import numpy as np
from srkit import *
from pants import AX, AY

TOE_OUT = np.radians(13.0)              # つま先の開き
MAT = 'M_ST_Boots'
N = 34                                  # 断面の列（外の後ろ → 前 → 内の後ろ）
# 底の輪郭（足の座標）: つま先は丸く、母指球で広く、土踏まずでくびれる
_SOLE = np.array([(-.0015, -.1740), (.0165, -.1690), (.0300, -.1540), (.0378, -.1310), (.0404, -.1060), (.0388, -.0760), (.0342, -.0440), (.0306, -.0100), (.0300, .0220), (.0278, .0460), (.0180, .0630),
                  (.0000, .0690), (-.0180, .0630), (-.0272, .0460), (-.0284, .0220), (-.0266, -.0100), (-.0270, -.0440), (-.0322, -.0760), (-.0378, -.1060), (-.0370, -.1310), (-.0305, -.1540), (-.0178, -.1690)])
UV_UP, UV_IN, UV_SOLE, UV_SIDE = (.004, .330, .996, .996), (.004, .262, .700, .322), (.004, .004, .480, .250), (.500, .004, .996, .250)


def welt_z(y):
    """甲の革と底の境目の高さ。つま先は少し反り、かかとは積み革の分だけ高い。"""
    return pchip([-.172, -.150, -.110, -.070, -.040, -.012, .012, .045, .072], [.0222, .0188, .0168, .0184, .0236, .0300, .0338, .0352, .0356], y)


def outline(n, grow=0.0):
    """底のふちの点と、外向きの向き。0 番目がつま先の先。"""
    c = spline(_SOLE, 1600, closed=True)
    c = np.vstack([c, c[:1]])
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    a = np.arange(n) / n * s[-1]
    g = lambda t: np.stack([np.interp(t % s[-1], s, c[:, k]) for k in (0, 1)], 1)
    d = g(a + 1e-3) - g(a - 1e-3)
    nr = unit(np.stack([d[:, 1], -d[:, 0]], 1))
    k = g(a)
    if (nr * k).sum() < 0:
        nr = -nr
    return k + nr * grow, nr


_RING = outline(2000)[0]
_EDGE = {}
for _s in (1, -1):                                                # 外と内の、y → ふちの x
    _q = _RING[(_RING[:, 0] * _s > 0) | (np.abs(_RING[:, 0]) < .0016)]
    _q = _q[np.argsort(_q[:, 1])]
    _EDGE[_s] = _q


def edge_x(y, side):
    return np.interp(y, _EDGE[side][:, 1], np.abs(_EDGE[side][:, 0]))


# 断面の面: 後ろの端 A（底のふちか、後ろの縫い目）、前の端 B（足の甲と、すねの前の線）、いちばん広い所の幅の半分、その位置（A = 0、B = 1）、丸みの次数
_KEY = [
    ((-.1700, .0217), (-.1727, .0252), .0065, 0, 2.2), ((-.1640, .0208), (-.1716, .0326), .0215, 0, 2.3), ((-.1550, .0196), (-.1670, .0402), .0300, 0, 2.5),
    ((-.1420, .0182), (-.1566, .0467), .0355, 0, 2.6), ((-.1255, .0173), (-.1416, .0520), .0382, 0, 2.6), ((-.1075, .0168), (-.1238, .0577), .0390, 0, 2.5),
    ((-.0890, .0173), (-.1054, .0658), .0380, 0, 2.35), ((-.0695, .0184), (-.0878, .0770), .0360, .02, 2.2), ((-.0500, .0214), (-.0730, .0898), .0338, .05, 2.1),
    ((-.0310, .0256), (-.0618, .1022), .0322, .10, 2.05), ((-.0110, .0302), (-.0543, .1142), .0311, .16, 2.05), ((.0110, .0336), (-.0497, .1250), .0304, .24, 2.05),
    ((.0330, .0349), (-.0472, .1342), .0302, .32, 2.1), ((.0530, .0354), (-.0459, .1420), .0300, .40, 2.1), ((.0665, .0370), (-.0452, .1488), .0297, .46, 2.1),
    ((.0698, .0520), (-.0449, .1546), .0293, .48, 2.1), ((.0684, .0710), (-.0448, .1600), .0286, .49, 2.1), ((.0612, .0915), (-.0449, .1648), .0279, .50, 2.1),
    ((.0518, .1115), (-.0452, .1692), .0275, .50, 2.1), ((.0462, .1310), (-.0457, .1734), .0276, .50, 2.12), ((.0438, .1500), (-.0463, .1776), .0285, .50, 2.15),
    ((.0434, .1680), (-.0471, .1818), .0301, .50, 2.2), ((.0442, .1850), (-.0480, .1858), .0320, .50, 2.2), ((.0460, .2040), (-.0490, .1900), .0339, .50, 2.25)]
# 断面の行: つま先の近くは間にも行を足し、横から見た輪郭の角を立てない（間の値は、なめらかにつなぐ）
_SEC = [*np.arange(0, 7, .5), *range(7, len(_KEY))]


def key(k):
    q = np.array([[*a, *b, w, c, p] for a, b, w, c, p in _KEY])
    r = [float(pchip(np.arange(len(q)), q[:, i], np.array([float(k)]))[0]) for i in range(7)]
    return r[:2], r[2:4], *r[4:]


def collar_z(f):
    """履き口の高さ。f は前からの角度（度、0 = 前の真ん中）。前の真ん中が V の字に下がり、横と後ろが高い。"""
    return pchip([0, 9, 20, 34, 52, 80, 120, 180], [.1856, .1890, .1985, .2062, .2100, .2096, .2064, .2076], np.abs(f))


def section(k, n=N):
    """k 番目の断面の点。外の後ろの端 → 前 → 内の後ろの端。"""
    k = _SEC[k]
    A, B, W, c, p = key(k)
    A, B = np.array([0, *A]), np.array([0, *B])
    d = B - A
    out = []
    for side in (1, -1):
        xe = edge_x(A[1], side) - .0030 if k < 14 else 0.0
        xe *= 1 - smoothstep(12.6, 14, k)
        W_ = max(W * (edge_x(np.clip(A[1], -.164, .03), side) / .0382 if k < 7 else 1), xe) if k < 7 else max(W * (1.02 if side > 0 else .98), xe)
        s = np.linspace(0, 1, 400)
        lo, hi = np.clip((c - s) / max(c, 1e-6), 0, 1), np.clip((s - c) / (1 - c), 0, 1)
        x = np.where(s < c, xe + (W_ - xe) * (1 - lo ** p) ** (1 / p), W_ * (1 - hi ** p) ** (1 / p))
        # つま先の側面は、底のふちからいったん外へふくらんで立つ
        x = x + .0022 * np.sin(np.pi * np.clip(s / .55, 0, 1)) * (k < 8)
        q = np.stack([x * side, A[1] + d[1] * s, A[2] + d[2] * s], 1)
        out.append(q)
    q = np.vstack([out[0], out[1][::-1][1:]])
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    h = np.interp(0, [-1, 1], [0, 1])
    # 列は、前の真ん中がちょうど N/2 番目に来るように、外と内で別に等分する
    m = len(out[0]) - 1
    t = np.r_[np.linspace(0, L[m], n // 2 + 1), np.linspace(L[m], L[-1], n // 2 + 1)[1:]]
    return np.stack([np.interp(t, L, q[:, i]) for i in range(3)], 1), t


SCALE = np.array([.95, .86])            # 足の幅と長さの倍率。立体の靴は絵より大きく見えるので、実物の長さ（すねの高さに対して）より短くする（docs/27 の 6.9）


def place(p):
    """足の座標 → 身体の座標（左足）。"""
    p = np.asarray(p, float)
    c, s = np.cos(TOE_OUT), np.sin(TOE_OUT)
    x, y = p[..., 0] * SCALE[0], p[..., 1] * SCALE[1]
    return np.stack([x * c - y * s + AX, x * s + y * c + AY, p[..., 2]], -1)


def local(p):
    """身体の座標（左足）→ 足の座標。"""
    p = np.asarray(p, float) - (AX, AY, 0)
    c, s = np.cos(TOE_OUT), np.sin(TOE_OUT)
    return np.stack([(p[..., 0] * c + p[..., 1] * s) / SCALE[0], (-p[..., 0] * s + p[..., 1] * c) / SCALE[1], p[..., 2]], -1)


def box(r, a, b):
    return r[0] + (r[2] - r[0]) * a, r[1] + (r[3] - r[1]) * b


def outward(m, flip_if):
    if flip_if:
        m.f, m.uv = [f[::-1] for f in m.f], [u[::-1] for u in m.uv]
    return m


def upper():
    m = Mesh('u', MAT)
    R = len(_SEC)
    P = np.array([section(k)[0] for k in range(R)])
    u = np.linspace(0, 1, N + 1)
    # 履き口: 上の 5 行を、ふちの高さへ寄せる
    ang = np.degrees(np.arctan2(P[-1][:, 0], -(P[-1][:, 1] + .002)))
    zc = collar_z(ang)
    for i, k in zip(range(R - 5, R), (.10, .28, .52, .78, 1.0)):
        P[i, :, 2] = P[i, :, 2] * (1 - k) + (zc - (R - 1 - i) * .0130 * (1 - .4 * np.clip(np.cos(np.radians(ang)), 0, 1))) * k
    # 足首の上の折れじわと、後ろのくびれ
    nr = np.cross(np.gradient(P, axis=1), np.gradient(P, axis=0))
    nr = unit(nr)
    M = R // 2
    nr *= np.sign((nr[M] * (P[M] - P[M].mean(0))).sum())
    th = np.degrees(np.arctan2(P[..., 0], -P[..., 1]))
    z = P[..., 2]
    for z0, dz, a0, da, h in ((.128, .007, 30, 40, .0016), (.118, .007, -26, 40, .0016), (.140, .007, -34, 40, .0014), (.112, .008, 150, 46, .0014), (.124, .007, -150, 50, -.0014), (.106, .007, 20, 34, -.0014)):
        P = P + nr * (h * np.exp(-((z - z0) / dz) ** 2) * np.exp(-(((th - a0 + 180) % 360 - 180) / da) ** 2))[..., None]
    P[:, 0] = P[:, -1] = (P[:, 0] + P[:, -1]) / 2                                     # 後ろの真ん中の合わせ目。しわで左右が離れると、すき間から足首の肌が見える
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[:, N // 2], axis=0), axis=1))]
    v = L / L[-1]
    m.v = P.reshape(-1, 3).tolist()
    I = np.arange(R * (N + 1)).reshape(R, N + 1)
    for i in range(R - 1):
        for j in range(N):
            m.f.append([I[i, j], I[i + 1, j], I[i + 1, j + 1], I[i, j + 1]])
            m.uv.append([box(UV_UP, u[j], v[i]), box(UV_UP, u[j], v[i + 1]), box(UV_UP, u[j + 1], v[i + 1]), box(UV_UP, u[j + 1], v[i])])
            m.m.append(0)
    # つま先の先のふた
    b = len(m.v)
    m.v.append([-.0010, -.1695, .0207])
    for j in range(N):
        m.f.append([I[0, j], I[0, j + 1], b]), m.uv.append([box(UV_UP, u[j], 0), box(UV_UP, u[j + 1], 0), box(UV_UP, .5, 0)]), m.m.append(0)
    # 履き口の内側: 厚み 2.6 mm、紫の裏
    top = P[-1]
    c = np.array([0, -.002, 0])
    d = unit((top - c) * [1, 1, 0])
    prev, pv = I[-1], 1.0
    rows = [(.0012, .0010, .0), (.0026, .0002, .03), (.0032, -.0060, .2), (.0046, -.0260, .6), (.0060, -.0480, 1.0)]
    for g, up, k in rows:
        q = top - d * g + [0, 0, up]
        ix = np.arange(len(m.v), len(m.v) + N + 1)
        m.v.extend(q.tolist())
        for j in range(N):
            m.f.append([prev[j], ix[j], ix[j + 1], prev[j + 1]])
            if k == 0:
                m.uv.append([box(UV_UP, u[j], .999)] * 2 + [box(UV_UP, u[j + 1], .999)] * 2)
            else:
                m.uv.append([box(UV_IN, u[j], pv), box(UV_IN, u[j], 1 - k), box(UV_IN, u[j + 1], 1 - k), box(UV_IN, u[j + 1], pv)])
            m.m.append(0)
        prev, pv = ix, 1 - k
    n = m.normals()
    outward(m, n[I[M, N // 2]] @ np.array([0, -1, 1.0]) < 0)
    m._rows, m._v = P, v
    m.attrs['outline'] = np.ones(len(m.v))
    return m.weld(2e-6)


def strip(rows, uvs, close=True):
    o = Mesh('s', MAT)
    o.grid(np.array(rows), np.array(uvs), close_u=close)
    return o


def sole():
    """コバ（革の下から 3 mm はみ出すふち）と本底、かかとの積み革。"""
    n = 56
    m = Mesh('sole', MAT)
    k, nr = outline(n)
    z = welt_z(k[:, 1])
    u = np.linspace(0, 1, n + 1)
    thick = pchip([-.172, -.110, -.060, -.020, .010, .07], [.0140, .0150, .0120, .0095, .0095, .0100], k[:, 1])
    ring = lambda g, dz: np.stack([k[:, 0] + nr[:, 0] * g, k[:, 1] + nr[:, 1] * g, z + dz], 1)
    rows = [ring(-.0060, .0010), ring(.0016, .0008), ring(.0028, -.0006), ring(.0028, -.0034), ring(.0017, -.0040), ring(.0019, -.0050)]
    low = ring(.0014, 0)
    low[:, 2] = np.maximum(z - thick, 0) + .0012
    b = ring(.0002, 0)
    b[:, 2] = np.maximum(z - thick, 0)
    rows += [low, b]
    vv = [1, .86, .80, .62, .58, .54, .04, 0]
    uv = [np.stack([UV_SIDE[0] + (UV_SIDE[2] - UV_SIDE[0]) * u, np.full(n + 1, UV_SIDE[1] + (UV_SIDE[3] - UV_SIDE[1]) * (.34 + .66 * a))], 1) for a in vv]
    o = strip(rows, uv)
    outward(o, o.normals()[3 * n + 14] @ np.r_[nr[14], 0] < 0)
    # 底の面
    i0 = len(o.v)
    cz = float(b[:, 2].mean())
    mid = [(float(y), float(np.maximum(welt_z(y) - np.interp(y, [-.172, -.110, -.060, -.020, .010, .07], [.0140, .0150, .0120, .0095, .0095, .0100]), 0))) for y in np.linspace(-.150, .052, 9)]
    o.v.extend([[0, y, zz] for y, zz in mid])
    bi = np.arange(7 * n, 8 * n)
    near = [int(np.abs(np.array([q[0] for q in mid]) - y).argmin()) for y in k[:, 1]]
    c = (UV_SOLE[0] + UV_SOLE[2]) / 2, (UV_SOLE[1] + UV_SOLE[3]) / 2
    flat = lambda p: (c[0] + p[1] * 1.90, c[1] + p[0] * 1.90)
    for j in range(n):
        j2 = (j + 1) % n
        a, b_ = near[j], near[j2]
        f = [bi[j], bi[j2], i0 + b_] if a == b_ else [bi[j], bi[j2], i0 + b_, i0 + a]
        V = np.asarray(o.v)
        q = V[f]
        if np.cross(q[1] - q[0], q[2] - q[0])[2] > 0:
            f = f[::-1]
        o.f.append([int(i) for i in f]), o.uv.append([flat(V[i]) for i in f]), o.m.append(0)
    m.join(o)
    # かかとの積み革: 前の面は少しくぼむ
    back = k[k[:, 1] > .0125]
    a = np.arctan2(back[:, 0], back[:, 1] - .02)
    back = back[np.argsort(-a)]                                     # 外の前 → 後ろ → 内の前
    fr = np.linspace(0, 1, 9)[1:-1]
    p0, p1 = back[-1], back[0]
    front = p0 + (p1 - p0) * fr[:, None]
    front[:, 1] += .0050 * np.sin(np.pi * fr)
    hl = np.vstack([back, front])
    cc = hl.mean(0)
    H = len(hl)
    top = welt_z(hl[:, 1]) - .0092
    rows = []
    for g, t in ((1.000, 1.0), (.990, .55), (.972, .10), (.965, .0)):
        q = cc + (hl - cc) * g
        rows.append(np.stack([q[:, 0], q[:, 1], top * t + .0000], 1))
    uh = np.linspace(0, 1, H + 1)
    uv = [np.stack([UV_SIDE[0] + (UV_SIDE[2] - UV_SIDE[0]) * uh, np.full(H + 1, UV_SIDE[1] + (UV_SIDE[3] - UV_SIDE[1]) * .32 * a)], 1) for a in (1, .55, .10, 0)]
    o = strip(rows, uv)
    outward(o, o.normals()[H + 4] @ np.r_[hl[4] - cc, 0] < 0)
    i0 = len(o.v)
    o.v.append([cc[0], cc[1], 0])
    for j in range(H):
        f = [3 * H + j, 3 * H + (j + 1) % H, i0]
        q = np.asarray(o.v)[f]
        if np.cross(q[1] - q[0], q[2] - q[0])[2] > 0:
            f = f[::-1]
        o.f.append(f), o.uv.append([flat(np.asarray(o.v)[i]) for i in f]), o.m.append(0)
    m.join(o)
    m.attrs['outline'] = np.ones(len(m.v))
    return m


def boot():
    m = Mesh('ST_Boot', MAT)
    a, b = upper(), sole()
    m.join(a)
    m.join(b)
    m.upper_n = len(a.v)
    return m


def boot_parts():
    b = boot()
    b.v = place(np.asarray(b.v)).tolist()
    left = Mesh('ST_Boot_L', MAT)
    left.join(b)
    right = Mesh('ST_Boot_R', MAT)
    right.join(b.mirrored())
    return dict(ST_Boot_L=left, ST_Boot_R=right)
