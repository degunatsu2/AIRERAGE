"""ランニングシューズ。実物の靴と同じ層の重なりで作る: 上の革、ひもの台と履き口の帯（1 枚の重ね）、ベロ、ひも、白い中敷きの層、つま先へ巻き上がるライムの底、かかとの引き手。

左足の座標で作り、右は反転する。x = 外側、y = 後ろ、z = 上。原点は足首の中心の真下。
横の形は動画の真横のコマ、縫い目とひもの位置は立ち絵の画素から、靴の面へ写して決める（on_px）。
"""
import numpy as np
from srkit import *

AX, AY = .0905, .0400                  # 足首の中心
TOE_OUT = np.radians(12.0)              # つま先の開き
PX_DX = 12.0                            # 立ち絵の靴と、左右対称に作った靴の横のずれ（画素）。縦は、立ち絵のほうが少し上から見ている分
# 底の輪郭（足の座標）。母指球で広く、土踏まずでくびれ、かかとで細い
_SOLE = np.array([(.000, -.2030), (.0225, -.1985), (.0402, -.1830), (.0508, -.1550), (.0552, -.1220), (.0515, -.0850), (.0432, -.0480), (.0382, -.0100), (.0365, .0250), (.0325, .0510), (.0205, .0690),
                  (.000, .0755), (-.0195, .0690), (-.0310, .0510), (-.0335, .0250), (-.0322, -.0100), (-.0335, -.0480), (-.0420, -.0850), (-.0506, -.1220), (-.0508, -.1550), (-.0425, -.1830), (-.0255, -.1985)])
NU, NS = 56, 72                          # 上の革の列、底の列
V_SOLE, V_FLAT, V_UP = (.01, .285), (.300, .390), (.400, .990)            # 絵の中の高さの割り当て
WHITE, NAVY, LIME = (.030, .345), (.090, .345), (.150, .345)              # 1 色だけの部品が使う点


def px_dy(py):
    return np.interp(py, [1690, 1760, 1850], [2.0, 3.5, 7.0])


def _outline(n, fine=0.0):
    """底のふちの点 n 個と外向きの法線、つま先の先からの道のり（外側が正）。fine はつま先の先を細かくする度合い。"""
    c = spline(_SOLE, 1200, closed=True)
    c = np.vstack([c, c[:1]])
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    L = s[-1]
    q = np.linspace(-.5, .5, 4001) * L
    w = 1 + fine * np.exp(-(q / .040) ** 4)
    cw = np.r_[0, np.cumsum((w[1:] + w[:-1]) / 2)]
    a = np.interp(np.arange(n) / n * cw[-1] + np.interp(0, q, cw), np.r_[cw, cw[1:] + cw[-1]], np.r_[q, q[1:] + L])
    g = lambda t: np.stack([np.interp(t % L, s, c[:, k]) for k in (0, 1)], 1)
    d = g(a + 1e-3) - g(a - 1e-3)
    nr = unit(np.stack([d[:, 1], -d[:, 0]], 1))
    k = g(a)
    if (nr * k).sum() < 0:
        nr = -nr
    return k, nr, (a + L / 2) % L - L / 2


def bottom_z(y):
    """地面からの高さ: つま先とかかとが反り、土踏まずが浮く（動画の真横のコマから）。"""
    return .0072 * smoothstep(-.135, -.208, y) ** 1.5 + .0085 * smoothstep(.030, .080, y) ** 1.4 + .0085 * smoothstep(-.095, -.055, y) * smoothstep(.005, -.030, y)


def white_top(y):
    """白い層の上のふちの高さ。"""
    return pchip([-.207, -.190, -.160, -.120, -.070, -.020, .020, .050, .078], [.0235, .0250, .0290, .0318, .0330, .0345, .0385, .0425, .0450], y)


def lime_top(s, y):
    """ライムの底の上のふち。つま先の先では、白い層と革の下のはしまで巻き上がる。"""
    lo = bottom_z(y) + .0076 + .0020 * smoothstep(-.10, -.05, y) * smoothstep(.02, -.03, y)
    k = 1 - smoothstep(.0100, .0370, np.abs(s))
    return lo + (.0372 - lo) * k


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


def orient(m):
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


class Surf:
    """格子の面。(u 輪の位置 0〜1, t 下から上 0〜1) で、位置と法線をなめらかに読む。"""

    def __init__(self, P, T, close=True, out=(0, -.05, .03)):
        self.P, self.T, self.close = P, np.asarray(T, float), close
        du = np.roll(P, -1, 1) - np.roll(P, 1, 1) if close else np.gradient(P, axis=1)
        self.N = unit(np.cross(du, np.gradient(P, axis=0)))
        if ((P - np.array(out)) * self.N).sum() < 0:
            self.N = -self.N

    def __call__(self, u, t, h=0.0):
        u, t = np.broadcast_arrays(np.asarray(u, float), np.asarray(t, float))
        n = self.P.shape[1]
        x = (u % 1) * n if self.close else np.clip(u, 0, 1) * (n - 1)
        i = np.floor(x).astype(int)
        i = i % n if self.close else np.minimum(i, n - 2)
        f = (x - np.floor(x) if self.close else x - i)[..., None]
        k = np.clip(np.searchsorted(self.T, t, side='right') - 1, 0, len(self.T) - 2)
        g = ((t - self.T[k]) / (self.T[k + 1] - self.T[k]))[..., None]
        j = (i + 1) % n
        r = [(a[k, i] * (1 - f) + a[k, j] * f) * (1 - g) + (a[k + 1, i] * (1 - f) + a[k + 1, j] * f) * g for a in (self.P, self.N)]
        return r[0] + unit(r[1]) * np.asarray(h, float)[..., None]

    def table(self, h=0.0, nu=560, nt=260, t0=0.0):
        """立ち絵の画素で引く表。"""
        u, t = np.meshgrid(np.linspace(0, 1, nu, endpoint=not self.close), np.linspace(t0, 1, nt))
        p = self(u, t, np.full(u.shape, h))
        e = place(p)
        q = to_px(e.reshape(-1, 3))[:, :2]
        q = q + np.column_stack([np.full(len(q), PX_DX), px_dy(q[:, 1])])
        nn = place(self(u, t, np.full(u.shape, h + 1e-3))) - e
        see = (nn * (np.array([0, -CAM_DIST, CAM_Z]) - e)).sum(-1).ravel() > 0
        return q[see], np.stack([u, t], -1).reshape(-1, 2)[see], p.reshape(-1, 3)[see], (nn / 1e-3).reshape(-1, 3)[see]


def on_px(tab, pts):
    """立ち絵の画素 → 面の上の (u, t)・位置・法線。近い 6 点の重みつきの平均。"""
    q, ut, p, n = tab
    out = []
    for a in np.asarray(pts, float):
        d = ((q - a) ** 2).sum(1)
        i = np.argpartition(d, 6)[:6]
        i = i[np.linalg.norm(p[i] - p[i[np.argmin(d[i])]], axis=1) < .004]          # 奥の別の面を混ぜない
        w = 1 / (d[i] + .02)
        uu = ut[i, 0].copy()
        uu = np.where(uu - uu[0] > .5, uu - 1, np.where(uu - uu[0] < -.5, uu + 1, uu))
        w /= w.sum()
        out.append(np.r_[w @ uu, w @ ut[i, 1], w @ p[i], w @ n[i]])
    out = np.array(out)
    return out[:, :2], out[:, 2:5], unit(out[:, 5:8])


def keep_inside(p, gap=.0022):
    """左足の身体の座標の点を、上の革の内側へ gap だけ押し込む（靴下が革から突き抜けないように）。履き口より上の点は動かさない。"""
    p = np.array(p, float)
    F = _upper()
    u, t = [a.ravel() for a in np.meshgrid(np.linspace(0, 1, 240, endpoint=False), np.linspace(0, 1, 70))]
    s, s1 = place(F(u, t)), place(F(u, t, np.full(u.shape, 1e-3)))
    n = unit(s1 - s)
    for _ in range(3):
        i = np.array([np.argmin(((s - q) ** 2).sum(1)) for q in p])
        d = ((p - s[i]) * n[i]).sum(1) + gap
        p -= n[i] * (np.maximum(d, 0) * (t[i] < .985))[:, None]
    return p


# ---------------------------------------------------------------- 上の革

ROWS = np.r_[0, .05, .10, .16, .22, .29, .37, .46, .55, .64, .73, .82, .90, .955, 1.0]


def opening(d, sgn):
    """履き口のふち。d は前からの角度（度）。前の両わきがいちばん高く、くるぶしの下で下がり、かかとで上がる。"""
    a = np.radians(d)
    c, s = np.cos(a), np.sin(a)
    x = sgn * .0345 * np.where(c > 0, np.abs(s) ** .74, s) * (1 - .10 * bump(d, 135, 40))
    y = -.0075 - np.where(c > 0, .0560, .0575) * c
    z = pchip([0, 10, 19, 30, 42, 56, 78, 105, 130, 155, 180], [.0990, .1000, .1080, .1225, .1290, .1255, .1095, .0985, .1000, .1085, .1135], d)
    return np.stack([x, y, z], -1)


_RIDGE = np.array([(-.2060, .0600), (-.1960, .0655), (-.1850, .0690), (-.1700, .0712), (-.1530, .0730), (-.1380, .0765), (-.1220, .0830), (-.1070, .0905), (-.0900, .0985), (-.0700, .1050), (-.0500, .1090), (.0, .1120)])


def _upper():
    k, nr, s = _outline(NU, .35)
    y0 = k[:, 1]
    k = k - nr * (.0046 - .0012 * smoothstep(-.10, -.16, y0))[:, None]
    sgn = np.where(s >= 0, 1.0, -1.0)
    d = pchip([-.21, -.180, -.150, -.110, -.075, -.045, -.012, .020, .050, .0700, .0755], [0, 5, 10, 20, 36, 56, 86, 114, 146, 171, 180], y0)
    op = opening(d, sgn)
    op[np.abs(s) < 1e-6, 0] = 0
    zb = white_top(y0) - .0030
    r0, rn, _ = _outline(900)
    ring = r0 - rn * (.0046 - .0012 * smoothstep(-.10, -.16, r0[:, 1]))[:, None]
    fr = smoothstep(.004, -.050, y0)
    D = np.linalg.norm(op[:, :2] - k, axis=1)
    e = 1.10 + .75 * smoothstep(.03, .12, D)
    rows = []
    for t in ROWS:
        # つま先〜甲: ふちからの距離で立ち上がり（壁 → かど → 平らな上面）、中心の線の高さへ
        s1 = t ** e
        p1 = k * (1 - s1)[:, None] + op[:, :2] * s1[:, None]
        q = np.sqrt(((p1[:, None] - ring[None]) ** 2).sum(-1)).min(1)
        mid = smoothstep(-.135, -.085, p1[:, 1])
        R = .0300 * (1 - mid) + .0290 * mid
        a = np.clip(q / R, 0, 1)
        g = pchip([0, .035, .10, .22, .42, .68, 1], [0, .22, .46, .70, .88, .97, 1], a) * (1 - mid) + pchip([0, .05, .20, .45, .72, .90, 1], [0, .16, .40, .66, .88, .97, 1], a) * mid
        wx = np.clip(np.abs(p1[:, 0]) / .046, 0, 1.2)
        rg = pchip(_RIDGE[:, 0], _RIDGE[:, 1], p1[:, 1]) - .0085 * wx ** 2 * (1 - mid)
        z1 = zb + (rg - zb) * (g if t > 0 else 0)
        p1 = p1 + nr * (.0034 * smoothstep(-.085, -.135, y0) * smoothstep(0, .10, t) * (1 - smoothstep(.12, .46, t)))[:, None]
        w = smoothstep(.66, 1, t)
        z1 = z1 * (1 - w) + op[:, 2] * w
        # 横〜かかと: ほぼまっすぐ立ち、くるぶしの下でへこみ、履き口のふくらみへ
        s2 = pchip([0, .22, .50, .72, .88, 1], [0, .02, .20, .62, .92, 1], t)
        p2 = k * (1 - s2) + op[:, :2] * s2
        side = np.sin(np.radians(d)) ** 2
        heel = np.clip(-np.cos(np.radians(d)), 0, 1) ** 2
        p2 = p2 + nr * (side * (.0008 * bump(t, .30, .20) - .0020 * bump(t, .66, .13) + .0012 * bump(t, .90, .08)))[:, None]
        p2[:, 1] += heel * (.0022 * bump(t, .34, .20) + .0010 * bump(t, .97, .06))
        z2 = zb + (op[:, 2] - zb) * t ** .97
        rows.append(np.column_stack([p1 * fr[:, None] + p2 * (1 - fr)[:, None], z1 * fr + z2 * (1 - fr)]))
    P = np.array(rows)
    for _ in range(2):                                   # つぎ目をならす
        Q = P.copy()
        Q[1:-1] = P[1:-1] * .6 + (P[:-2] + P[2:]) * .2
        w = np.full((len(P), 1, 1), .4)
        w[0] = w[-1] = 0
        P = Q * (1 - w) + (np.roll(Q, 1, 1) + np.roll(Q, -1, 1)) * .5 * w
    P[:, 0, 0] = 0
    F = Surf(P, ROWS)
    F.s, F.k, F.nr, F.d = s, k, nr, d
    return F


def up_uv(u, t, half):
    """上の革の絵の位置。外側の半分（half 0: u 0〜.5）を上の段、内側の半分（half 1）を下の段に広げ、縦と横の細かさをそろえる。"""
    h = (V_UP[1] - V_UP[0] - .012) / 2
    return np.stack([.005 + .99 * (np.asarray(u, float) * 2 - half), V_UP[1] - h * (half + 1) - .012 * half + h * np.asarray(t, float)], -1)


def halves(m, first=0):
    """(u, t) のまま入れてある UV を、面ごとに段を選んで絵の位置へ直す。"""
    for i in range(first, len(m.f)):
        q = np.array(m.uv[i], float)
        half = 0 if q[:, 0].mean() < .5 else 1
        m.uv[i] = [tuple(a) for a in up_uv(q[:, 0], q[:, 1], half)]


def upper(F):
    m = Mesh('upper', 'M_SR_Shoes')
    P = F.P
    m.grid(place(P), np.array([np.stack([np.linspace(0, 1, NU + 1), np.full(NU + 1, t)], 1) for t in ROWS]), close_u=True)
    halves(m)
    # 履き口の厚み（ふくらんだふちを内側へ折り返す）
    prev = [(len(ROWS) - 1) * NU + i for i in range(NU)]
    top = P[-1]
    d = unit(top[:, :2] - [0, -.004])
    fr = smoothstep(-.054, -.060, top[:, 1])               # 前（ベロの後ろ）は薄く
    d = d * (1 - .6 * fr)[:, None]
    for inn, up in ((.0022, .0026), (.0062, .0030), (.0096, -.0006), (.0106, -.0200)):
        q = top.copy()
        q[:, :2] -= d * inn
        q[:, 2] += up * (1 - .7 * fr) if up > 0 else up
        idx = [len(m.v) + i for i in range(NU)]
        m.v.extend(place(q).tolist())
        for i in range(NU):
            j = (i + 1) % NU
            m.f.append([prev[i], idx[i], idx[j], prev[j]])
            m.uv.append([NAVY] * 4 if inn > .003 else [LIME] * 4)
            m.m.append(0)
        prev = idx
    n = m.normals()
    if np.dot(n[3 * NU + NU // 4], np.asarray(m.v)[3 * NU + NU // 4] - place([0, -.02, .05])) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    m.attrs['outline'] = np.ones(len(m.v))
    return m


def patch(F, U, T, h, uv, edge=.0012, closed=False):
    """面 F の上に、厚み h の板を重ねる。U, T は (行, 列) の面の座標。ふちは垂直に近い段にして、下の面へ届かせる。"""
    U, T = np.asarray(U, float), np.asarray(T, float)
    R, C = U.shape
    m = Mesh('patch', 'M_SR_Shoes')
    A = F(U, T, np.full(U.shape, h))
    m.grid(place(A), uv, close_v=closed)
    base = F(U, T, np.full(U.shape, -.0006))
    idx = lambda r, c: (r % R) * C + c
    if closed:
        rims = [[(r, 0) for r in range(R)], [(r, C - 1) for r in range(R)][::-1]]
    else:
        rims = [[(r, 0) for r in range(R)] + [(R - 1, c) for c in range(1, C)] + [(r, C - 1) for r in range(R - 2, -1, -1)] + [(0, c) for c in range(C - 2, 0, -1)]]
    cen = A.reshape(-1, 3).mean(0)
    for rim in rims:
        n = len(rim)
        top = np.array([A[a] for a in rim])
        low = np.array([base[a] for a in rim])
        inn = np.array([A[a[0], 1 if a[1] == 0 else (C - 2 if a[1] == C - 1 else a[1])] if a[1] in (0, C - 1) else A[1 if a[0] == 0 else R - 2, a[1]] for a in rim])
        low = low + unit(top - inn) * edge                  # すそを少し広げて、なめらかな段に
        j0 = len(m.v)
        m.v.extend(place(low).tolist())
        for i in range(n):
            j = (i + 1) % n
            m.f.append([idx(*rim[i]), j0 + i, j0 + j, idx(*rim[j])])
            a, b = rim[i], rim[j]
            if closed and abs(a[0] - b[0]) > 1:                      # 輪のつなぎ目
                a, b = [(R, c[1]) if c[0] == 0 else c for c in (a, b)]
            # 輪の板では、段の下のはしの絵を少し外（ふちの線の中）から取り、段の全体を線の色にする
            low_uv = [uv[c] + (uv[c] - uv[c[0], 1 if c[1] == 0 else C - 2]) * .8 for c in (a, b)] if closed else (uv[a], uv[b])
            m.uv.append([tuple(uv[a]), tuple(low_uv[0]), tuple(low_uv[1]), tuple(uv[b])])
            m.m.append(0)
    # 面の向き: 板の真ん中で、下の面の外を向くように
    v = np.asarray(m.v)
    q = m.f[0]
    nn = np.cross(v[q[2]] - v[q[0]], v[q[3]] - v[q[1]])
    if np.dot(nn, place(A[0, 0]) - place(base[0, 0])) < 0:
        k = (R if closed else R - 1) * (C - 1)
        m.f[:k] = [f[::-1] for f in m.f[:k]]
        m.uv[:k] = [u[::-1] for u in m.uv[:k]]
    top = {}
    for q in m.f[:(R if closed else R - 1) * (C - 1)]:
        for a, b in zip(q, q[1:] + q[:1]):
            top[(a, b)] = 1
    for i in range((R if closed else R - 1) * (C - 1), len(m.f)):          # ふちの段は、上の面と逆向きに辺を通る
        q = m.f[i]
        if any((a, b) in top for a, b in zip(q, q[1:] + q[:1])):
            m.f[i], m.uv[i] = q[::-1], m.uv[i][::-1]
    m.attrs['outline'] = np.full(len(m.v), .7)
    return m


# 立ち絵の画素: ひもの台の外のふち（内側の足首の側 / 外側の側）と、のどの内のふち。つま先の中央から上へ
_PAN_IN = [(781, 1807), (766, 1807.3), (753, 1804), (747.5, 1797), (745, 1788)]
_PAN_OUT = [(781, 1807), (796, 1806.2), (807.5, 1803.3), (811, 1796), (810.5, 1786)]
_THR_IN = [(781, 1799.5), (770, 1799), (763.5, 1794.5), (760.5, 1786), (758, 1776)]
_THR_OUT = [(781, 1799.5), (792, 1799), (797.8, 1794), (797.5, 1785), (796, 1776)]


# 動画の真横のコマ: 台と帯の外のふち（奥行き, 高さ）と、向かい合う履き口の角度（度。None は、のどの画素）
_COLLAR = [((-.0860, .0770), None), ((-.0660, .0830), None), ((-.0520, .0890), 24), ((-.0380, .0985), 34), ((-.0290, .1025), 44), ((-.0180, .0955), 60), ((-.0040, .0860), 78), ((.0097, .0810), 100), ((.0234, .0840), 122),
           ((.0340, .0910), 142), ((.0440, .0985), 162), ((.0520, .1015), 180)]


def on_side(F, pts, s):
    """真横から見た (y, z) → 面の座標 (u, t)。s は外側 +1、内側 −1。"""
    u, t = np.meshgrid(np.linspace(0, .5, 400), np.linspace(0, 1, 300))
    p = F(s * u, t)
    out = []
    for a in pts:
        d = ((p[..., 1:] - a) ** 2).sum(-1).ravel()
        i = np.argpartition(d, 5)[:5]
        w = 1 / (d[i] + 1e-9)
        out.append([s * (w @ u.ravel()[i]) / w.sum(), (w @ t.ravel()[i]) / w.sum()])
    return np.array(out)


def band_lines(F):
    """ひもの台と履き口の帯の、外と内のふち（面の座標 (u, t)）。前は立ち絵の画素、横は動画の真横のコマから。"""
    tab = F.table()
    res = {}
    for side, pan, thr, up in (('out', _PAN_OUT, _THR_OUT, [(793.5, 1766), (790.5, 1756)]), ('in', _PAN_IN, _THR_IN, [(755.5, 1766), (753, 1756)])):
        s = 1 if side == 'out' else -1
        a, b, c = (on_px(tab, q)[0] for q in (pan, thr, up))
        for q in (a, b, c):
            q[:, 0] = (q[:, 0] + .5) % 1 - .5
        a[0, 0] = b[0, 0] = 0                             # 継ぎ目は、つま先の中心
        i = np.nonzero(F.s * s >= -1e-9)[0]
        i = i[np.argsort(F.d[i])]
        ui = np.where(i > NU // 2, i - NU, i) / NU
        o = on_side(F, [q for q, _ in _COLLAR], s)
        o[-1, 0] = s * .5
        r = np.array([[np.interp(d, F.d[i], np.abs(ui)) * s, 1.0] for _, d in _COLLAR if d is not None])
        r[-1, 0] = s * .5
        res[side] = (np.vstack([a, o]), np.vstack([b, c, r]))
    return res


def band(F, L=None, n=40):
    """ひもの台と履き口の帯: のどと履き口をぐるりと囲む、1 枚の重ね。"""
    L = L or band_lines(F)
    half = {}
    for k, (a, b) in L.items():
        pa, pb = F(a[:, 0], a[:, 1]), F(b[:, 0], b[:, 1])
        w = np.r_[0, np.cumsum(np.linalg.norm(np.diff((pa + pb) / 2, axis=0), axis=1))]
        q = np.linspace(0, w[-1], n)
        g = lambda c: np.stack([pchip(w, c[:, 0], q), pchip(w, np.minimum(c[:, 1], 1), q)], 1)
        half[k] = (g(a), g(b))
    ring = [np.vstack([half['out'][j], half['in'][j][::-1][1:-1]]) for j in (0, 1)]             # 外側を後ろへ、内側を前へ
    ring[0][n - 1, 0] = ring[1][n - 1, 0] = .5
    o, i = [c.copy() for c in ring]
    for c in (o, i):
        c[n:, 0] += 1                                    # 内側の u は 1 まわりの続き
    f = np.array([0, .10, .5, .90, 1.0])
    U = i[:, :1] * (1 - f) + o[:, :1] * f
    T = np.clip(i[:, 1:] * (1 - f) + o[:, 1:] * f, 0, 1)
    m = patch(F, U, T, .0019, np.stack([np.vstack([U, U[:1] + 1]), np.vstack([T, T[:1]])], -1), edge=.0006, closed=True)
    halves(m)
    m._line = (U, T)
    return m


# ---------------------------------------------------------------- 底

def _wall(z, zt, y):
    """白い層の壁の、底のふちからの張り出し。z は高さ。下で少し広がり、真ん中に折り目、上のふちは面取り。"""
    a = np.clip(z / np.maximum(zt, 1e-6), 0, 1.6)
    heel = smoothstep(-.02, .05, y)
    g = pchip([0, .20, .42, .52, .60, .88, .97, 1.0, 1.6], [.0006, .0018, .0018, .0004, .0008, .0008, -.0002, -.0016, -.0050], a)
    return g + heel * .0010 * (1 - smoothstep(.2, .9, a))


def _arch(y):
    return smoothstep(-.095, -.050, y) * smoothstep(.010, -.030, y)


def midsole():
    """白い層。"""
    m = Mesh('sole', 'M_SR_Shoes')
    k, nr, s = _outline(NS, 2.2)
    y = k[:, 1]
    zt, zl = white_top(y), np.minimum(lime_top(s, y), white_top(y) - .004)
    under = smoothstep(.002, .012, lime_top(s, y) - white_top(y) + .010)
    rows, V = [], []
    for f in (0, .22, .42, .52, .60, .88, .97, 1.0):
        z = np.maximum(zt * f, 0) if f > .3 else (zl - .003) * (1 - f / .42) + zt * f
        z = np.maximum(z, zl - .003 + .0004 * f)
        rows.append(np.column_stack([k + nr * (_wall(z, zt, y) - .0030 * _arch(y) * (1 - smoothstep(.2, .8, f)) - .0040 * under)[:, None], z]))
        V.append(V_SOLE[0] + (V_SOLE[1] - V_SOLE[0]) * (.42 + .58 * f))
    rows.append(np.column_stack([k - nr * .0090, zt - .0012]))
    V.append(V_SOLE[1])
    uv = np.stack([np.stack([.005 + .99 * np.linspace(0, 1, NS + 1), np.full(NS + 1, v)], 1) for v in V])
    m.grid(place(np.array(rows)), uv, close_u=True)
    R = len(rows)
    close_ring(m, list(range(NS)), place(np.r_[0, -.06, .012]), WHITE)
    close_ring(m, [(R - 1) * NS + i for i in range(NS)][::-1], place(np.r_[0, -.06, .030]), WHITE)
    m.attrs['outline'] = np.full(len(m.v), .8)
    return orient(m)


def outsole(F):
    """ライムの底。つま先の先で、白い層の上へ巻き上がる。"""
    m = Mesh('out', 'M_SR_Shoes')
    k, nr, s = _outline(NS, 2.2)
    y = k[:, 1]
    zb, zt, zl = bottom_z(y), white_top(y), lime_top(s, y)
    ar = _arch(y)
    toe, fore = smoothstep(-.12, -.19, y), smoothstep(-.070, -.120, y)         # 前足の下の角は丸く落とす

    tt = np.linspace(0, .5, 60)
    o = np.argsort(F.s)
    fu = np.interp(s, np.r_[F.s[o] - .001, F.s[o][-1] + .02], np.r_[np.where(o > NU // 2, o - NU, o), NU // 2]) / NU
    W = F(fu[:, None], tt[None])                                          # 列ごとの、革のつま先の壁
    ins = np.einsum('ijk,ik->ij', k[:, None] - W[..., :2], nr)

    def ring(z, g):
        lo = _wall(z, zt, y)
        hi = np.array([-np.interp(zz, w[:, 2], i) for zz, w, i in zip(z, W, ins)])         # 白い層より上は、革に沿う
        a = smoothstep(-.0050, .0060, z - zt)
        return np.column_stack([k + nr * (np.where(z > zt - .005, _wall(np.minimum(z, zt - .005), zt, y) * (1 - a) + (hi + .0004) * a, lo) + g - .0030 * ar)[:, None], z])
    rows = [np.column_stack([k - nr * (.0120 + .004 * toe)[:, None], zb]), ring(zb + .0005, -.0045 - .0052 * toe - .0030 * fore), ring(zb + .0030, -.0006 - .0024 * toe - .0016 * fore)]
    H = zl - zb - .0030
    for f, g in ((.30, .0010), (.60, .0016), (.88, .0021), (.965, .0019), (1.0, .0008)):
        rows.append(ring(zb + .0030 + H * f, g))
    rows.append(ring(zl - .0015, -.0030))
    V = np.linspace(V_SOLE[0], V_SOLE[0] + (V_SOLE[1] - V_SOLE[0]) * .38, len(rows))
    uv = np.stack([np.stack([.005 + .99 * np.linspace(0, 1, NS + 1), np.full(NS + 1, v)], 1) for v in V])
    m.grid(place(np.array(rows)), uv, close_u=True)
    close_ring(m, list(range(NS)), place(np.r_[0, -.06, .0110]), LIME)
    v = np.asarray(m.v)
    n = m.normals()
    i = 4 * NS + NS // 4
    if np.dot(n[i], v[i] - place([0, -.06, v[i][2]])) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    m.attrs['outline'] = np.ones(len(m.v))
    return m


# ---------------------------------------------------------------- ベロ・ひも・引き手

def strap(pts, nrm, w, th, uvc, n=None):
    """平たいひも。pts に沿い、nrm が表の向き。両はしは丸く閉じる。"""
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
    sec = [(-1, 0), (-.62, .80), (0, 1), (.62, .80), (1, 0), (0, -.35)]
    P = np.stack([c + b * (w * s)[:, None] + nn * (th * h)[:, None] for s, h in sec], 1)
    m = Mesh('strap', 'M_SR_Shoes')
    k = len(sec)
    m.grid(P, np.broadcast_to(np.array(uvc, float), (n, k + 1, 2)), close_u=True)
    for r, fl, sg in ((0, False, -1), (n - 1, True, 1)):
        close_ring(m, [r * k + i for i in range(k)], P[r].mean(0) + t[r] * sg * w[r] * .55, tuple(uvc), fl)
    m.attrs['outline'] = np.full(len(m.v), .75)
    return orient(m)


_TG = np.array([  # 真ん中の線 (y, z)、幅の半分、両はしの奥行き、両はしの下がり
    (-.0880, .0960, .0165, .004, .004), (-.0770, .1035, .0190, .007, .005), (-.0680, .1115, .0225, .011, .006), (-.0615, .1205, .0255, .016, .007), (-.0578, .1295, .0275, .020, .008), (-.0560, .1370, .0280, .022, .0105), (-.0550, .1420, .0268, .021, .0125)])
TG_COLS = 13


def tongue_surf():
    s = np.linspace(-1, 1, TG_COLS)
    a = s * np.radians(74)
    P = np.array([np.column_stack([w * np.sin(a) / np.sin(a[-1]), y + dep * (1 - np.cos(a)) / (1 - np.cos(a[-1])), z - drop * np.abs(s) ** 2.6]) for y, z, w, dep, drop in _TG])
    return Surf(P, np.linspace(0, 1, len(P)), close=False, out=(0, 0, .11))


def tongue(G):
    """ベロ: 甲から足首の前へ巻き付く、詰め物のある板。"""
    m = Mesh('tongue', 'M_SR_Shoes')
    A, N = G.P, G.N
    loops = [np.concatenate([A[r], (A[r] - N[r] * .0062)[::-1]]) for r in range(len(A))]
    top, n = A[-1], N[-1]
    for dep, up in ((.0012, .0022), (.0031, .0030)):                     # 上のふちの丸み
        loops.append(np.concatenate([top - n * dep + [0, 0, up], (top - n * (.0062 - dep) + [0, 0, up])[::-1]]))
    L = np.array(loops)
    k = L.shape[1]
    u0, u1 = .30, .50
    uv = np.zeros((len(L), k + 1, 2))
    vv = np.r_[np.linspace(V_FLAT[0], V_FLAT[1] - .010, len(A)), V_FLAT[1] - .006, V_FLAT[1] - .003]
    for j in range(k + 1):
        jj = j if j < TG_COLS else (2 * TG_COLS - 1 - j if j < k else 0)
        uv[:, j, 0], uv[:, j, 1] = u0 + (u1 - u0) * jj / (TG_COLS - 1), vv
    m.grid(place(L), uv, close_u=True)
    b = (len(L) - 1) * k
    for j in range(TG_COLS - 1):                                          # 上のふちを閉じる
        m.f.append([b + j, b + j + 1, b + k - 2 - j, b + k - 1 - j])
        m.uv.append([tuple(uv[-1, j]), tuple(uv[-1, j + 1]), tuple(uv[-1, j + 1]), tuple(uv[-1, j])])
        m.m.append(0)
    close_ring(m, list(range(k))[::-1], place(L[0].mean(0)), LIME)
    m.attrs['outline'] = np.ones(len(m.v))
    m = orient(m)
    # 白い札
    u, t = np.meshgrid(np.linspace(-1, 1, 7), np.linspace(0, 1, 4))
    U = .5 + .185 * u * (1 - .02 * (t > .9))
    T = .700 + .210 * t
    m.join(patch(G, U, T, .0008, np.broadcast_to(np.array(WHITE, float), (4, 7, 2)), edge=.0004))
    return m


def laces(F, G):
    """ひも: 台の穴から出て交差する 3 段と、いちばん下の横の 1 本、ちょう結び。位置は立ち絵の画素から。"""
    o = Mesh('laces', 'M_SR_Shoes')
    tabs = {}

    def pt(q, h):
        """画素 q の、面から h だけ浮いた点と法線（甲の面とベロの面の、手前にある方）。"""
        hh = round(h, 4)
        if hh not in tabs:
            a, b = F.table(hh, t0=.35), G.table(hh)
            tabs[hh] = [np.concatenate([x, y]) for x, y in zip(a, b)]
        _, p, n = on_px(tabs[hh], [q])
        return place(p[0]), n[0]

    def lace(px, hs, w, n):
        c, nn = zip(*[pt(q, h) for q, h in zip(px, hs)])
        o.join(strap(np.array(c), np.array(nn), w, .0022, WHITE, n))
    lerp = lambda a, b, k: [(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t) for t in np.linspace(0, 1, k)]
    W = .0066
    lace([(757, 1793.5), (764, 1792.2), (773, 1791.2), (782, 1790.8), (791, 1791), (798, 1791.8), (803, 1792.6)], [.0030, .0032, .0030, .0030, .0030, .0032, .0030], W, 14)
    # (上の内側の端, 上の外側の端, 下の内側, 下の外側)
    for (a, b, c, d) in (((749, 1777), (800, 1776), (762, 1789), (796.5, 1788)), ((746, 1759), (796, 1757), (757.5, 1772.5), (794, 1771)), ((748, 1743), (789, 1741), (752.5, 1754.5), (790, 1754.5))):
        q = lerp(a, d, 7)
        lace(q, [.0030, .0034, .0030, .0024, .0020, .0016, .0008], W * .97, 14)                        # 内側の上 → 外側の下（下に来る）
        q = lerp(b, c, 7)
        lace(q, [.0030, .0036, .0040, .0044, .0038, .0024, .0008], W * .97, 14)                        # 外側の上 → 内側の下（上を通る）
    # ちょう結び: 輪は、結び目から外へ、少し後ろへ倒れた面の上に置く
    kn = pt((767, 1728), .0050)[0]

    def loop(px, lift):
        c = []
        for (a, b), h in zip(px, lift):
            y_ = kn[1]
            for _ in range(4):
                w = from_px(a - PX_DX, b - px_dy(b), y_)
                y_ = kn[1] + .34 * abs(w[0] - kn[0]) + .55 * (w[2] - kn[2]) - h
            c.append(w)
        c = np.array(c)
        nn = np.array([[np.sign(w[0] - kn[0]) * .30, -.86, .42] for w in c])
        o.join(strap(c, nn, [.0050, .0060, .0066, .0068, .0066, .0064, .0066, .0066, .0056, .0046], .0022, WHITE, 34))
    lf = [.0010, .0045, .0062, .0062, .0050, .0036, .0024, .0016, .0008, .0004]
    loop([(766, 1726), (757, 1722.5), (746, 1723), (735, 1728), (727.5, 1735.5), (726.5, 1742), (733, 1745), (742, 1740.5), (752, 1734), (764, 1729)], lf)
    loop([(768, 1726), (777, 1722), (788, 1723), (798, 1728.5), (806, 1735.5), (806.5, 1742), (800, 1743.5), (791, 1739.5), (781, 1734), (770, 1729)], lf)
    lace([(765, 1729), (757, 1737), (749, 1748), (743, 1760), (739.5, 1771), (738, 1780)], [.0052, .0074, .0072, .0062, .0050, .0040], [.0046, .0054, .0052, .0046, .0036, .0020], 18)
    lace([(769, 1729), (778, 1737), (788, 1747), (798, 1759), (806, 1769), (811.5, 1776.5)], [.0052, .0074, .0072, .0062, .0050, .0040], [.0046, .0054, .0052, .0046, .0036, .0020], 18)
    c, nn = zip(*[pt(q, h) for q, h in (((767, 1720.5), .0040), ((767, 1723), .0090), ((767, 1728), .0098), ((767, 1732.5), .0046))])
    o.join(strap(np.array(c), np.array(nn), [.0076, .0096, .0098, .0078], .0030, WHITE, 9))
    return o


def heel_tab(F):
    """かかとの引き手: 履き口の後ろから外へ出て、後ろへ倒れた輪。"""
    b = F(.5, 1.0)
    y, z = b[1], b[2]
    p = np.array([[0, y + .0050, z - .0270], [0, y + .0040, z - .0120], [0, y + .0040, z + .0030], [0, y + .0095, z + .0118], [0, y + .0185, z + .0150], [0, y + .0232, z + .0128], [0, y + .0170, z + .0098], [0, y + .0060, z + .0060],
                  [0, y - .0050, z + .0042], [0, y - .0120, z + .0010], [0, y - .0128, z - .0110]])
    w = F(np.full(60, .5), np.linspace(.2, 1, 60))                       # 下のはしは、帯の丸みのすぐ外に沿わせる（真ん中が埋まらないように）
    p[:2, 1] = np.interp(p[:2, 2], w[:, 2], w[:, 1]) + .0036
    t = unit(np.gradient(spline(p, len(p)), axis=0))
    nn = np.cross(t, [1.0, 0, 0])                                        # 表は、輪の外の側
    c = p.mean(0)
    if ((p - c) * nn).sum() < 0:
        nn = -nn
    cs, sn = np.cos(TOE_OUT), np.sin(TOE_OUT)
    nn = np.stack([nn[:, 0] * cs - nn[:, 1] * sn, nn[:, 0] * sn + nn[:, 1] * cs, nn[:, 2]], 1)
    return strap(place(p), nn, [.0185, .0215, .0250, .0245, .0215, .0190, .0205, .0225, .0235, .0230, .0220], .0016, NAVY, 26)


def shoe():
    m = Mesh('SR_Shoe_L', 'M_SR_Shoes')
    F, G = _upper(), tongue_surf()
    b = band(F)
    for q in (outsole(F), midsole(), upper(F), b, tongue(G), laces(F, G), heel_tab(F)):
        m.join(q)
    m._surf, m._tongue, m._band = F, G, b._line
    return m


def shoe_parts():
    l = shoe()
    r = l.mirrored()
    return dict(SR_Shoe_L=l, SR_Shoe_R=r)
