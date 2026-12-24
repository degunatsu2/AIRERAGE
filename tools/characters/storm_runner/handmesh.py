"""手。指をまっすぐ伸ばして軽く開いた形で作る（立ち絵のゆるく曲げた指は、ポーズ rig.relax で付ける）。

曲げた形で作ると、V サインのように伸ばす動きで、曲げた所の皮膚が引き伸びて指がゆがむ（2026-12-24 の指摘。ほかの VRM も、伸ばした形で作ってある）。

- 指は 12 角の筒。関節ごとに 3 周の輪を寄せ、先は細くすぼめる。爪は別の面を薄く載せる。
- 手のひらは 30 角の筒で、指の付け根の水かきと親指の付け根の穴へ、四角形だけでつながる。
- 手のひらの面は、骨と肉（中手骨・母指球・小指球）を丸い円すいで置いて、なめらかに重ねた形（距離の式）へ寄せる。

長さはミリ。局所の軸は T = 指先の向き、R = 親指の側、N = 手の甲の向き。
"""
import numpy as np
from srkit import *

WRIST = np.array([.3300, .0040, .8370])        # 手首の位置
HAND_ANG = np.radians(52.0)                    # 手の向き（真下からの角度。腕は約 41 度。立ち絵は 58 度だが、手首で 18 度も反ると手の甲がへこんで見えるので弱めた）
FORE_ANG = np.radians(40.0)
T = np.array([np.sin(HAND_ANG), 0, -np.cos(HAND_ANG)])
R = np.array([0, -1.0, 0])
N = np.array([np.cos(HAND_ANG), 0, np.sin(HAND_ANG)])
FORE = np.array([np.sin(FORE_ANG), 0, -np.cos(FORE_ANG)])
_B = np.stack([T, R, N])


def loc(p):
    """(t, r, n) → 手首を原点にした向きつきの座標（ミリ）。"""
    return np.asarray(p, float) @ _B


def to_model(p):
    return np.asarray(p, float) * .001 + WRIST


def _chain(base, spread, lengths, bends):
    """関節の列。spread は親指の側へ開く角度、bends は節ごとの、手のひらの側へ下がる角度（度）。"""
    q = [np.array(base, float)]
    s = np.radians(spread)
    for n, b in zip(lengths, np.radians(bends)):
        q.append(q[-1] + n * np.array([np.cos(b) * np.cos(s), np.cos(b) * np.sin(s), -np.sin(b)]))
    return [tuple(p) for p in q]


# 関節の位置 (t, r, n): 付け根・第二関節・第一関節・指先。指はほとんどまっすぐで、扇の形に少し開く。親指は手のひらの面に沿って斜め前へ
_J = dict(
    Thumb=[(10, 12, -7), (34.0, 35.0, -11.5), (53.0, 49.6, -13.8), (71.0, 61.0, -15.2)],
    Index=_chain((54, 20.5, 9.6), 8.0, (31.0, 22.0, 20.5), (2, 4, 7)),
    Middle=_chain((57, 6.6, 10.6), 2.5, (34.0, 23.5, 21.0), (2, 5, 8)),
    Ring=_chain((53, -7.4, 8.8), -2.5, (31.0, 22.0, 19.5), (2, 5, 8)),
    Little=_chain((47, -20.6, 4.8), -8.0, (24.0, 16.8, 16.5), (2, 5, 8)))
NAMES = ('Index', 'Middle', 'Ring', 'Little')
JOINTS = {k: to_model(loc(v)) for k, v in _J.items()}
# 太さ（半径）: 節の番号と割合 u ごと。0 = 付け根、1 = 第二関節、2 = 第一関節、3 = 指先
_RAD = np.array([(0, 7.8), (.45, 6.9), (.78, 6.35), (1.0, 6.45), (1.3, 5.95), (1.7, 5.55), (2.0, 5.55), (2.35, 5.15), (2.6, 4.65), (2.80, 3.80), (2.93, 2.6), (3.0, 1.6)])
_RAD_T = np.array([(0, 10.6), (.6, 8.9), (1.0, 7.5), (1.4, 6.7), (1.8, 6.4), (2.0, 6.5), (2.35, 6.2), (2.6, 5.6), (2.80, 4.6), (2.93, 3.2), (3.0, 2.0)])
_K = dict(Index=.94, Middle=.96, Ring=.91, Little=.83, Thumb=1.0)
_PHI = np.radians([45, 15, -15, -45, -75, -105, -135, -165, 165, 135, 105, 75])       # 甲から親指の側への角度
THUMB_D = unit(loc((-.10, .80, .60)))          # 親指の爪の向き


def _dirs(name):
    q = loc(_J[name])
    return q, unit(np.diff(q, axis=0))


def finger_frame(name, u):
    """節の割合 u での中心・進む向き・親指側の向き・甲の向き・半径。"""
    q, d = _dirs(name)
    i = min(int(u), 2)
    c = q[i] + (q[i + 1] - q[i]) * (u - i)
    t = d[i]
    for j in (1, 2):                                # 関節の角を丸める（2 次の曲線）
        if abs(u - j) < .30:
            a, e = q[j] + (q[j - 1] - q[j]) * .30, q[j] + (q[j + 1] - q[j]) * .30
            w = (u - j) / .60 + .5
            c = a * (1 - w) ** 2 + 2 * q[j] * w * (1 - w) + e * w ** 2
    for j in (1, 2):                                # 関節の前後で、輪の向きをなめらかに変える
        if abs(u - j) < .32:
            w = np.clip((u - j) / .64 + .5, 0, 1)
            t = unit(d[j - 1] * (1 - w) + d[j] * w)
    if name == 'Thumb':
        D = unit(THUMB_D - t * (THUMB_D @ t))
        L = np.cross(t, D)
    else:
        L = unit(R - t * (R @ t))
        D = np.cross(L, t)
    tb = _RAD_T if name == 'Thumb' else _RAD
    return c, t, L, D, float(pchip(tb[:, 0], tb[:, 1], u)) * _K[name]


def finger_point(name, u, phi, grow=0.0):
    """指の表面。甲の側は平たく、腹の側は節の真ん中がふくらむ。"""
    c, t, L, D, r = finger_frame(name, u)
    phi = np.asarray(phi, float)
    co, si = np.cos(phi), np.sin(phi)
    f = u - np.floor(u) if u < 3 else 1.0
    pad = np.sin(np.pi * np.clip(f, 0, 1)) * (.07 if u < 2 else .13)
    crease = -.05 * sum(np.exp(-((u - j) / .06) ** 2) for j in (1, 2))
    kn = .045 * sum(np.exp(-((u - j) / .10) ** 2) for j in (1, 2))
    dorsal = .93 + kn - (.07 * smoothstep(2.3, 2.6, u))
    palmar = .98 + pad + crease
    d = np.where(co > 0, dorsal, palmar)
    k = (np.abs(co) ** 2.25 + np.abs(si) ** 2.25) ** (-1 / 2.25)
    lift = .10 * r * smoothstep(2.4, 3.0, u)         # 指先は少し甲の側へ上がる
    return c + D * lift + (r + grow) * k[..., None] * (co * d)[..., None] * D + (r + grow) * (k * si)[..., None] * L


# ---------- 手のひらの形（距離の式） ----------

def _cone(p, a, b, ra, rb):
    """丸い円すい（端の半径が違うカプセル）までの距離。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = b - a
    h = np.clip((p - a) @ d / (d @ d), 0, 1)
    return np.linalg.norm(p - a - h[..., None] * d, axis=-1) - (ra + (rb - ra) * h - .5)


def _bodies():
    L = lambda *q: loc(q)
    # 中手骨: 手首から指の付け根まで、真ん中が甲の側へゆるく反る（まっすぐだと、反らした手首との間で甲がへこんで見える）
    o = []
    for w_, h_, rw, rh in (((6, 8, 3.5), (54, 20.5, 9.6), 10.4, 7.6), ((6, 3, 4.5), (57, 6.6, 10.0), 10.4, 7.8), ((6, -4, 4.5), (53, -7.4, 7.9), 10.4, 7.5), ((6, -9, 2.5), (47, -21.0, 3.9), 10.4, 6.9)):
        w_, h_ = np.array(w_, float), np.array(h_, float)
        m_ = w_ * .48 + h_ * .52 + (0, 0, 2.4)
        o += [(L(*w_), L(*m_), rw, (rw + rh) / 2 + .3), (L(*m_), L(*h_), (rw + rh) / 2 + .3, rh)]
    o += [(L(45, 17, 2.6), L(40, -17, -1.5), 7.2, 6.9)]                         # 指の付け根のふくらみ
    o += [(L(12, -10, -3.5), L(34, -19.0, -1.0), 9.2, 7.6)]                     # 小指球
    o += [(L(10, 8, -5.5), L(27, 26.0, -10.0), 11.2, 9.4), (L(27, 26.0, -10.0), L(37, 37.0, -11.8), 9.4, 7.6)]         # 母指球（手首からゆるくふくらみ、段を作らない）
    b0, b1 = loc((0, 0, 0)) - FORE * 40, loc((2, 0, 0))
    o += [(b0 + R * s - N * 1.5, b1 + R * s - N * 1.0, 15.4, 14.6) for s in (-9.0, 9.0)]            # 手首
    for k in NAMES:                                                             # 指の付け根
        q = loc(_J[k])
        s = _K[k]
        o.append((q[0], q[0] + (q[1] - q[0]) * .6, 8.1 * s, 6.7 * s))
    return o


_BODY = _bodies()


def dist(p, k=3.4):
    d = np.stack([_cone(p, *b) for b in _BODY], -1)
    m = d.min(-1, keepdims=True)
    return m[..., 0] - k * np.log(np.exp(-(d - m) / k).sum(-1))


def snap(p, steps=4):
    for _ in range(steps):
        d = dist(p)
        g = np.stack([dist(p + e) - dist(p - e) for e in np.eye(3) * .05], -1) / .1
        g2 = (g * g).sum(-1)
        p = p - (np.clip(d, -4, 4) / np.maximum(g2, .25))[:, None] * g
    return p


# ---------- 網 ----------

ND = 13                                         # 甲の側の列（指 4 本 × 3 + 1）
RING = 2 * ND + 4
_ROWS = [-32.0, -20.0, -9.0, 1.0]                     # 手首から腕の側へ（腕の向きに）
_FR = [.16, .30, .44, .58, .71, .83, .94, 1.05]      # 手首から指の付け根までの割合
_US = [.60, .75, .88, 1.0, 1.12, 1.34, 1.66, 1.87, 2.0, 2.13, 2.36, 2.56, 2.74, 2.88, 2.96]
_UT = [.80, .91, 1.0, 1.10, 1.36, 1.68, 1.87, 2.0, 2.13, 2.36, 2.56, 2.74, 2.88, 2.96]


def _build():
    V, F, lab, dig, ul = [], [], [], [], []         # 位置・面・腹の側か・指の番号・広げた座標 (横, 長さ)
    pin = []

    def put(p, l, g, a, fix):
        V.append(np.asarray(p, float)), lab.append(l), dig.append(g), ul.append(a), pin.append(fix)
        return len(V) - 1
    # 列ごとの、指の付け根での横の位置と前後
    edge = [26.0, 13.6, -.4, -14.2, -26.0]
    col_r = np.concatenate([np.linspace(edge[k], edge[k + 1], 4)[:3] for k in range(4)] + [[edge[4]]])
    knee = np.interp(-col_r, [-20.5, -6.6, 7.4, 21.0], [54, 57, 53, 47])
    ring = lambda up, dn, su, sd: np.vstack([up, su, dn[::-1], sd])
    rows = []
    n_all = len(_ROWS) + len(_FR)
    for i in range(n_all):
        w = i < len(_ROWS)
        fr = 0.0 if w else _FR[i - len(_ROWS)]
        s = .50 + .50 * smoothstep(-.1, .85, fr)
        rr = col_r * s
        t = knee * fr
        nu, nd = 14 + 6 * fr, -14 + 10 * fr
        up = np.stack([t, rr, np.full(ND, nu)], 1)
        th = 15 * smoothstep(-4, 12, rr / s) * (1 - smoothstep(.45, .85, fr))          # 母指球のふくらみの側は、深い所から始める
        dn = np.stack([t, rr, nd - th], 1)
        side = lambda j, sg: [(t[j], rr[j] + sg * 5, nu * a + dn[j, 2] * (1 - a)) for a in (.66, .34)]
        P = ring(up, dn, side(-1, -1), side(0, 1)[::-1])
        Q = loc(P)
        if w:
            Q = Q - loc((0, 0, 0)) + FORE * _ROWS[i]
        lb = [0] * ND + [0, 1] + [1] * ND + [1, 0]
        rows.append([put(Q[j], lb[j], 0, (P[j, 1], P[j, 0] + (_ROWS[i] if w else 0)), i == 0) for j in range(RING)])
    # 指の付け根の輪: となりの指と分け合う頂点は、2 本の表面の真ん中（水かき）
    def at_(k, u, j):
        return finger_point(NAMES[k], u, _PHI[j])
    UD, UM, UP = .30, .50, .46
    lu = lambda k, u: _J[NAMES[k]][0][0] + u * 30
    D, P_, MU, MR, web = [None] * ND, [None] * ND, None, None, []
    for k in range(4):
        r0 = _J[NAMES[k]][0][1]
        for j in range(3 if k < 3 else 4):
            if j == 0 and k > 0:
                pu = (at_(k, UD, 0) + at_(k - 1, UD, 3)) / 2 - N * 1.2
                pd = (at_(k, UP, 9) + at_(k - 1, UP, 6)) / 2 + N * .6
                a, fx = (r0 + _J[NAMES[k - 1]][0][1]) / 2, True
            else:
                pu, pd, a, fx = at_(k, UD - .04, j), at_(k, UP, 9 - j), r0 + 6 - 4 * j, False
            D[3 * k + j] = put(pu, 0, k + 1 if j in (1, 2) else 0, (a, lu(k, UD)), fx)
            P_[3 * k + j] = put(pd, 1, k + 1 if j in (1, 2) else 0, (a, lu(k, UP)), fx)
        if k < 3:
            r1 = _J[NAMES[k + 1]][0][1]
            web.append([put((at_(k, UM, a) + at_(k + 1, UM, b)) / 2, l, 0, ((r0 + r1) / 2, (lu(k, UM) + lu(k + 1, UM)) / 2), True) for a, b, l in ((4, 11, 0), (5, 10, 1))])
    MU = [put(at_(3, .36, 4), 0, 4, (-28, lu(3, .36)), True), put(at_(3, .42, 5), 1, 4, (-28, lu(3, .42)), True)]
    MR = [put(at_(0, .42, 10), 1, 1, (28, lu(0, .42)), True), put(at_(0, .36, 11), 0, 1, (28, lu(0, .36)), True)]
    rows.append(D + MU + P_[::-1] + MR)
    # 親指の穴: 腹の側の端の 2 列と、親指の側の縦の 3 マス × 指の向きに 3 マス
    r0 = len(_ROWS)
    cols = [2 * ND + 2 - 1, 2 * ND + 2, 2 * ND + 3]                     # P0-MR の手前から 3 マス（P1→P0, P0→MR, MR→MR'）
    cols = [2 * ND, 2 * ND + 1, 2 * ND + 2]
    hole = set((i, j) for i in (r0, r0 + 1, r0 + 2) for j in cols)
    for i in range(len(rows) - 1):
        for j in range(RING):
            if (i, j) in hole:
                continue
            a, b = rows[i], rows[i + 1]
            F.append([a[j], b[j], b[(j + 1) % RING], a[(j + 1) % RING]])
    # 指
    def tube(name, ring0, us, g, r0_, l0, lat):
        prev = ring0
        q = loc(_J[name])
        ln = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
        for u in us:
            pts = finger_point(name, u, _PHI)
            rad = finger_frame(name, u)[4]
            c = r0_ + (lat - r0_) * smoothstep(.4, 1.0, u)
            cur = [put(pts[j], int(4 < j < 11), g, (c + rad * 1.06 * (np.sin(_PHI[j]) if j not in (4, 5, 10, 11) else np.sign(np.sin(_PHI[j]))), l0 + float(np.interp(u, range(4), ln))), True) for j in range(12)]
            for j in range(12):
                F.append([prev[j], cur[j], cur[(j + 1) % 12], prev[(j + 1) % 12]])
            prev = cur
        # 先の丸み: 3 × 3 のふた
        c, t, L_, D_, rad = finger_frame(name, 3.0)
        tipc = np.mean([V[i] for i in prev], 0)
        grid = np.empty((4, 4), int)
        o = prev
        grid[0] = [o[0], o[1], o[2], o[3]]
        grid[3] = [o[9], o[8], o[7], o[6]]
        grid[1, 0], grid[2, 0], grid[1, 3], grid[2, 3] = o[11], o[10], o[4], o[5]
        l = l0 + ln[-1]
        for a, b in ((1, 1), (1, 2), (2, 1), (2, 2)):
            p = (V[grid[0, b]] * (3 - a) + V[grid[3, b]] * a + V[grid[a, 0]] * (3 - b) + V[grid[a, 3]] * b) / 6
            p = tipc + (p - tipc) * .95 + t * rad * .62
            grid[a, b] = put(p, int(a == 2), g, (c_lat(lat, b, rad), l), True)
        for a in range(3):
            for b in range(3):
                F.append([grid[a, b], grid[a + 1, b], grid[a + 1, b + 1], grid[a, b + 1]])
    c_lat = lambda lat, b, rad: lat + rad * (.4 if b == 1 else -.4)
    for k in range(4):
        w_u = web[k] if k < 3 else MU
        w_r = web[k - 1][::-1] if k > 0 else MR
        r = D[3 * k:3 * k + 4] + list(w_u) + P_[3 * k:3 * k + 4][::-1] + list(w_r)
        r0_, l0 = _J[NAMES[k]][0][1], _J[NAMES[k]][0][0]
        tube(NAMES[k], r, _US, k + 1, r0_, l0, r0_ * 1.24)
    # 親指: 穴のふち 12 点を、輪の 12 点へ（ねじれないように合わせる）
    a, b, c, d = (rows[r0 + i] for i in range(4))
    j0, j1, j2, j3 = cols[0], cols[1], cols[2], cols[2] + 1
    loop = [a[j0], a[j1], a[j2], a[j3], b[j3], c[j3], d[j3], d[j2], d[j1], d[j0], c[j0], b[j0]]
    tgt = finger_point('Thumb', _UT[0], _PHI)
    best = None
    for rev in (0, 1):
        q = loop[::-1] if rev else loop
        for s in range(12):
            z = q[s:] + q[:s]
            e = sum(((V[i] - tgt[j]) ** 2).sum() for j, i in enumerate(z))
            # 向きの合うほうだけ（進む向きのまわりに同じ回り方）
            if best is None or e < best[0]:
                best = (e, z)
    tube('Thumb', best[1], _UT, 5, 41, 8, 46)
    V_ = np.array(V)
    # 手のひらをならして、形の式の面へ寄せる
    free = ~np.array(pin)
    nb = [set() for _ in V]
    for q in F:
        for i in range(4):
            nb[q[i]].add(q[(i + 1) % 4]), nb[q[(i + 1) % 4]].add(q[i])
    I = np.concatenate([[i] * len(s) for i, s in enumerate(nb)]).astype(int)
    J = np.concatenate([list(s) for s in nb]).astype(int)
    cnt = np.maximum(np.bincount(I, minlength=len(V)), 1)[:, None]
    V_[free] = snap(V_[free], 8)
    for it in range(260):
        m = np.zeros_like(V_)
        np.add.at(m, I, V_[J])
        V_[free] += (m / cnt - V_)[free] * .5
        V_[free] = snap(V_[free], 2)
    return V_, F, np.array(lab), np.array(dig), np.array(ul, float)


ISLE_W, ISLE_H = (-40.0, 60.0), (-30.0, 134.0)       # 絵に広げる範囲（横・長さ、ミリ）
NAIL_BOX = (40.0, 58.0, 104.0, 132.0)                # 爪の絵を置く所（甲の島の空いた角）


def uv_of(a, l, palm):
    """広げた座標（横・長さ）→ UV。甲と腹で別の島。"""
    a, l = np.asarray(a, float), np.asarray(l, float)
    return np.stack([(.755 if palm else .505) + (a - ISLE_W[0]) / (ISLE_W[1] - ISLE_W[0]) * .235, .02 + (l - ISLE_H[0]) / (ISLE_H[1] - ISLE_H[0]) * .46], -1)


def nail(name):
    """爪: 指の甲の面に、ほんの少し浮かせて載せる板。ふちは肉へ沈める。"""
    u = np.linspace(2.40, 2.93, 6)
    ph = np.radians(np.linspace(62, -62, 6))
    up = np.full((6, 6), .16)
    up[0], up[:, 0], up[:, -1] = -.25, -.25, -.25
    P = np.array([[finger_point(name, a, np.array([b * (1 - .16 * (i / 5) ** 3)]), up[i, j])[0] for j, b in enumerate(ph)] for i, a in enumerate(u)])
    x0, x1, y0, y1 = NAIL_BOX
    A, B = np.meshgrid(np.linspace(x1, x0, 6), np.linspace(y0, y1, 6))
    return P, uv_of(A, B, False)


def hand():
    V, F, lab, dig, ul = _build()
    m = Mesh('hand', 'M_SR_Skin')
    uv = []
    for q in F:
        p = int(sum(lab[i] for i in q) * 2 > len(q)) if len(set(lab[i] for i in q)) > 1 else int(lab[q[0]])
        uv.append([tuple(c) for c in uv_of(ul[q, 0], ul[q, 1], p)])
    m.add(to_model(V), F, uv)
    # 面の向き: 指の輪の外へ
    n = m.normals()
    c = np.mean([finger_frame('Index', 1.5)[0]], 0)
    i = np.nonzero(dig == 1)[0]
    i = i[np.linalg.norm(V[i] - c, axis=1) < 12]
    if ((V[i] - c) * n[i]).sum() < 0:
        m.f = [q[::-1] for q in m.f]
        m.uv = [q[::-1] for q in m.uv]
    # 陰影の法線をならす（手のひらと甲は広く、指は少し）。面ごとの向きのむらで、影の境目がぎざぎざになるのを防ぐ
    E_ = np.array([(q[i], q[(i + 1) % len(q)]) for q in m.f for i in range(len(q))])
    I_, J_ = np.r_[E_[:, 0], E_[:, 1]], np.r_[E_[:, 1], E_[:, 0]]
    for it in range(9):
        acc = np.zeros_like(n)
        np.add.at(acc, I_, n[J_])
        k_ = np.where(dig == 0, .65, .5 if it < 3 else 0)[:, None]
        n = unit(n * (1 - k_) + unit(acc) * k_)
    m.n = n
    digit = dig.astype(float)
    line = np.full(len(V), .62)
    for k, g in (('Index', 1), ('Middle', 2), ('Ring', 3), ('Little', 4), ('Thumb', 5)):
        P, u = nail(k)
        b = len(m.v)
        m.grid(to_model(P), u)
        q = np.array(m.v)
        fn = np.cross(q[b + 6 * 2 + 2 + 6] - q[b + 6 * 2 + 2], q[b + 6 * 2 + 3] - q[b + 6 * 2 + 2])
        if fn @ finger_frame(k, 2.7)[3] < 0:
            cnt = 25
            m.f[-cnt:] = [x[::-1] for x in m.f[-cnt:]]
            m.uv[-cnt:] = [x[::-1] for x in m.uv[-cnt:]]
        digit = np.r_[digit, np.full(36, g)]
        m.n = np.vstack([m.n, np.zeros((36, 3))])
        line = np.r_[line, np.zeros(36)]
    m.attrs['part'] = np.full(len(m.v), 2.0)
    m.attrs['outline'] = line
    m.attrs['digit'] = digit
    return m


if __name__ == '__main__':
    h = hand()
    print('頂点', len(h.v), '面', len(h.f), '開いた辺', h.edges_open())
