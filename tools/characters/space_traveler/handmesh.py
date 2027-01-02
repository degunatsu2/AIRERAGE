"""手。指をまっすぐ伸ばして軽く開いた形で作る（立ち絵のゆるく曲げた指は、ポーズ rig.relax で付ける）。

曲げた形で作ると、V サインのように伸ばす動きで、曲げた所の皮膚が引き伸びて指がゆがむ（2026-12-24 の指摘。ほかの VRM も、伸ばした形で作ってある）。

- 指は 12 角の筒。関節ごとに 3 周の輪を寄せ、先は細くすぼめる。爪は別の面を薄く載せる。
- 手のひらは 30 角の筒で、指の付け根の水かきと親指の付け根の穴へ、四角形だけでつながる。
- 手のひらの面は、骨と肉（中手骨・母指球・小指球）を丸い円すいで置いて、なめらかに重ねた形（距離の式）へ寄せる。

長さはミリ。局所の軸は T = 指先の向き、R = 親指の側、N = 手の甲の向き。
"""
import numpy as np
from srkit import *

FORE_ANG = np.radians(31.4)                    # 前腕の向き（真下からの角度。袖と同じ）
HAND_ANG = np.radians(39.0)                    # 手の向き。手首で 8 度ほど外へ反る
WRIST = np.array([.3246, .0070, .9087])        # 手首の位置（袖の手首より 5 mm 先）
SC = 1.075                                     # 手の大きさ。手首から中指の先まで 14.6 cm（床から目までの高さの 1 割。大人の女性の 3D モデル 3 体の割合）
T = np.array([np.sin(HAND_ANG), 0, -np.cos(HAND_ANG)])
R = np.array([0, -1.0, 0])
N = np.array([np.cos(HAND_ANG), 0, np.sin(HAND_ANG)])
FORE = np.array([np.sin(FORE_ANG), 0, -np.cos(FORE_ANG)])
_B = np.stack([T, R, N])


def loc(p):
    """(t, r, n) → 手首を原点にした向きつきの座標（ミリ）。"""
    return np.asarray(p, float) @ _B


def to_model(p):
    return np.asarray(p, float) * .001 * SC + WRIST


def _chain(base, spread, lengths, bends):
    """関節の列。spread は親指の側へ開く角度、bends は節ごとの、手のひらの側へ下がる角度（度）。"""
    q = [np.array(base, float)]
    s = np.radians(spread)
    for n, b in zip(lengths, np.radians(bends)):
        q.append(q[-1] + n * np.array([np.cos(b) * np.cos(s), np.cos(b) * np.sin(s), -np.sin(b)]))
    return [tuple(p) for p in q]


# 関節の位置 (t, r, n): 付け根・第二関節・第一関節・指先。指はほとんどまっすぐで、扇の形に少し開く。
# 寸法は近年の 3D モデル 3 体（ビューワーで甲の真上と正面から見た比率）の真ん中あたり。手首から中指の先までを 100 とすると、
# 親指の関節（中手骨の先）は 30、水かきの底は 35、親指の先は 55、指の股は 51。親指は手のひらの面から手のひらの側へ 8（関節）〜 15（先）下がる。手のひらの幅は 33。
# 前は親指が手首のすぐ先から 46 度に開き（水かき 30・先 48）、手のひらと同じ面の上にあったので、付け根が低く見え、曲げると母指球の皮膚が大きく引きずられてゆがんだ（2026-12-24 の指摘）
_J = dict(
    Thumb=[(9.5, 12.0, -5.0), (39.0, 32.5, -10.5), (57.6, 42.6, -15.0), (73.6, 50.6, -18.8)],
    Index=_chain((54, 17.7, 8.8), 5.0, (31.0, 22.0, 20.5), (2, 4, 7)),
    Middle=_chain((57, 5.9, 10.2), 1.5, (34.0, 23.5, 21.0), (2, 5, 8)),
    Ring=_chain((54, -6.1, 8.6), -2.0, (32.0, 22.8, 20.4), (2, 5, 8)),
    Little=_chain((48.5, -17.2, 5.2), -5.5, (27.0, 18.8, 18.0), (2, 5, 8)))
NAMES = ('Index', 'Middle', 'Ring', 'Little')
JOINTS = {k: to_model(loc(v)) for k, v in _J.items()}
# 太さ（半径）: 節の番号と割合 u ごと。0 = 付け根、1 = 第二関節、2 = 第一関節、3 = 指先
_RAD = np.array([(0, 7.3), (.45, 6.6), (.78, 6.25), (1.0, 6.3), (1.3, 5.8), (1.7, 5.4), (2.0, 5.4), (2.35, 4.9), (2.6, 4.3), (2.80, 3.4), (2.93, 2.2), (3.0, 1.3)])
_RAD_T = np.array([(0, 11.0), (.6, 9.4), (1.0, 7.9), (1.4, 6.8), (1.8, 6.3), (2.0, 6.4), (2.35, 6.1), (2.6, 5.4), (2.80, 4.3), (2.93, 2.9), (3.0, 1.8)])
_K = dict(Index=.89, Middle=.91, Ring=.86, Little=.785, Thumb=.94)           # 大人の細い指
_PHI = np.radians([45, 15, -15, -45, -75, -105, -135, -165, 165, 135, 105, 75])       # 甲から親指の側への角度
THUMB_D = unit(loc((-.10, .80, .60)))          # 親指の爪の向き
WEB_PHI = np.radians(-99)                      # 親指から見た、人さし指との間の水かきの向き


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


def ring_u(name, k):
    """輪の節の割合。関節の手前と先の輪は斜めに置く: 甲の側は半径の .5 倍、腹の側は 1.0 倍だけ関節から離す。

    腹の側の輪が関節に近すぎると、90 度に曲げたときに、手前と先の輪が互いを追い越して、面が折り重なる（2026-12-24 の指摘のゆがみ）。"""
    if isinstance(k, tuple):
        j, sg = k
        ln = np.linalg.norm(np.diff(np.array(_J[name], float), axis=0), axis=1)[j - 1 if sg < 0 else j]
        r = float(pchip(*((_RAD_T if name == 'Thumb' else _RAD).T), j)) * _K[name]
        u = j + sg * r / ln * (.52 + .48 * smoothstep(.35, -.75, np.cos(_PHI)))
    else:
        u = np.full(12, float(k))
    if name == 'Thumb':                              # 人さし指の側は、水かきの底（付け根の関節の少し先）から筒を始める。そろえて始めると、輪が水かきの中に埋まって、皮膚が折れる
        w = smoothstep(.05, .95, np.cos(_PHI - WEB_PHI))
        u = u + w * np.maximum(1.62 - .34 * smoothstep(1.62, .82, u) - u, 0)
    return u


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
    """骨と肉。ひと続きのもの（中手骨から指の付け根まで、手首から親指まで）は 1 本の鎖にする。

    鎖の中はそのまま（いちばん近い所）、鎖どうしはなめらかに重ねる（全部をなめらかに重ねると、鎖のつなぎ目がこぶになる）。"""
    L = lambda *q: loc(q)
    chain = lambda q: [(L(*a[:3]), L(*b[:3]), a[3], b[3]) for a, b in zip(q[:-1], q[1:])]
    o = []
    # 中手骨: 手首から指の付け根まで、真ん中が甲の側へゆるく反る（まっすぐだと、反らした手首との間で甲がへこんで見える）
    for k, w_, h_, rw, rh in (('Index', (6, 7.2, -.4), (54, 17.7, 8.4), 8.4, 7.8), ('Middle', (6, 2.5, .4), (57, 5.9, 9.4), 8.4, 8.0), ('Ring', (6, -3.5, .4), (54, -6.1, 7.6), 8.4, 7.8),
                              ('Little', (6, -8.4, -.6), (48.5, -17.4, 4.3), 8.4, 7.2)):
        w_, h_ = np.array(w_, float), np.array(h_, float)
        q0, q1 = np.array(_J[k][0], float), np.array(_J[k][1], float)
        P = [w_, w_ * .74 + h_ * .26 + (0, 0, 1.8), w_ * .48 + h_ * .52 + (0, 0, 2.4), w_ * .24 + h_ * .76 + (0, 0, 1.6), h_, q0 + (q1 - q0) * .6]
        o.append(chain([(*p, r) for p, r in zip(P, (rw, rw * .72 + rh * .28 + .3, (rw + rh) / 2 + .4, rw * .25 + rh * .75 + .2, rh, 7.0 * _K[k] + .3))]))
    o.append(chain([(47, 14.5, 2.4, 7.2), (42, -14.4, -1.3, 7.0)]))                 # 指の付け根のふくらみ
    o.append(chain([(10, -7.8, -2.8, 9.6), (22, -12.2, -2.8, 9.0), (36, -14.8, -1.0, 7.5)]))                 # 小指球
    # 手首から母指球、親指の付け根まで（ゆるくふくらみ、段を作らない）
    o.append(chain([(-16, 5.2, -1.6, 11.2), (-4, 6.4, -2.8, 11.5), (6, 10.0, -4.4, 11.8), (15, 16.0, -6.6, 11.6), (25, 23.0, -8.6, 10.4), (33, 28.6, -9.8, 9.0), (39, 32.5, -10.5, 8.0), (45, 35.8, -12.0, 7.4)]))
    o.append(chain([(35.5, 27.4, -7.0, 6.2), (41.0, 24.0, -2.0, 5.8), (49, 19.2, 3.8, 6.4)]))              # 親指と人さし指の間の水かき（弓なりに張る）
    b0, b1 = loc((0, 0, 0)) - FORE * 40, loc((2, 0, 0))
    o += [[(b0 + R * s - N * .6, b1 + R * s - N * 1.4, 11.9, 11.5)] for s in (-7.6, 7.6)]                 # 手首（幅は手の長さの 28 %。太いと、そで口に当たって押しつぶされる）
    return o


_BODY = _bodies()


def dist(p, k=3.4):
    d = np.stack([np.min([_cone(p, *b) for b in c], 0) for c in _BODY], -1)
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
_ROWS = [-32.0, -22.0, -14.0, -6.5, 0.5]                     # 手首から腕の側へ（腕の向きに）
_FR = [.12, .25, .39, .53, .65, .76, .86, .955, 1.05]      # 手首から指の付け根までの割合
_US = [.56, .72, (1, -1), 1.0, (1, 1), 1.50, (2, -1), 2.0, (2, 1), 2.40, 2.57, 2.74, 2.88, 2.96]            # (j, ±1) は関節 j の手前と先の輪
_UT = [(1, -1), 1.0, (1, 1), 1.50, (2, -1), 2.0, (2, 1), 2.40, 2.57, 2.74, 2.88, 2.96]


def _build():
    V, F, lab, dig, ul = [], [], [], [], []         # 位置・面・腹の側か・指の番号・広げた座標 (横, 長さ)
    pin = []

    def put(p, l, g, a, fix):
        V.append(np.asarray(p, float)), lab.append(l), dig.append(g), ul.append(a), pin.append(fix)
        return len(V) - 1
    # 列ごとの、指の付け根での横の位置と前後
    edge = [25.2, 13.0, -.3, -13.1, -24.6]
    col_r = np.concatenate([np.linspace(edge[k], edge[k + 1], 4)[:3] for k in range(4)] + [[edge[4]]])
    knee = np.interp(-col_r, [-19.6, -6.4, 6.9, 19.2], [54, 57, 53, 47])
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
        for k in us:
            w = ring_u(name, k)
            pts = [finger_point(name, float(a), _PHI[j:j + 1])[0] for j, a in enumerate(w)]
            u = float(w.mean())
            rad = finger_frame(name, u)[4]
            c = r0_ + (lat - r0_) * smoothstep(.4, 1.0, u)
            cur = [put(pts[j], int(4 < j < 11), g, (c + rad * 1.06 * (np.sin(_PHI[j]) if j not in (4, 5, 10, 11) else np.sign(np.sin(_PHI[j]))), l0 + float(np.interp(w[j], range(4), ln))), True) for j in range(12)]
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
    u0 = ring_u('Thumb', _UT[0])
    tgt = np.array([finger_point('Thumb', float(a), _PHI[j:j + 1])[0] for j, a in enumerate(u0)])
    fit = finger_point('Thumb', .84, _PHI)         # 合わせる相手は、水かきの側をずらす前のまっすぐな輪
    best = None
    for rev in (0, 1):
        q = loop[::-1] if rev else loop
        for s in range(12):
            z = q[s:] + q[:s]
            e = sum(((V[i] - fit[j]) ** 2).sum() for j, i in enumerate(z))
            # 向きの合うほうだけ（進む向きのまわりに同じ回り方）
            if best is None or e < best[0]:
                best = (e, z)
    # 穴のふちと最初の輪の間に、もう 1 周置く（付け根のふくらみが角ばらないように。位置はあとでならす）
    z = best[1]
    mid = [put((V[i] + tgt[j]) / 2, int(4 < j < 11), 0, tuple((np.array(ul[i]) + (41 + 8 * np.sin(_PHI[j]), 8 + u0.mean() * 30)) / 2), False) for j, i in enumerate(z)]
    for j in range(12):
        F.append([z[j], mid[j], mid[(j + 1) % 12], z[(j + 1) % 12]])
    tube('Thumb', mid, _UT, 5, 41, 8, 46)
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


def thumb_share(V, F, dig):
    """手のひらの皮膚が、親指の中手骨に付いて動く量。網の上でなめらかに広げる（ラプラスの式を解く）。

    1 に決める所: 親指そのものと、中手骨の外側の半分。0 に決める所: 指、手首、手相の生命線より小指の側、甲は人さし指の中手骨より小指の側。
    そのほか（母指球の内側と、親指と人さし指の間の水かき）は、まわりの平均。距離で決めると、水かきに段が付いて、親指をたたんだときに面が折れる（2026-12-24 の指摘）。"""
    q = np.asarray(V, float) @ _B.T                  # (t, r, n)
    a, b = np.array(_J['Thumb'][0], float), np.array(_J['Thumb'][1], float)
    L = np.linalg.norm(b - a)
    d = (b - a) / L
    s = (q - a) @ d
    of = q - a - s[:, None] * d
    outer = of @ unit(np.array([-.55, .80, -.10]))
    life = np.interp(q[:, 0], [-6, 6, 22, 36, 48, 58], [6, 3, 4, 10, 21, 30])
    dors = np.interp(q[:, 0], [-6, 6, 54], [9, 9, 19])
    zero = ((dig > 0) & (dig < 5)) | (s < -7) | (q[:, 0] > 57) | (q[:, 1] < np.where(q[:, 2] > 0, dors, life))
    one = (dig == 5) | ((dig == 0) & (s > .42 * L) & (outer > 2.0))
    w = np.where(one, 1.0, 0.0)
    free = ~(zero | one)
    E_ = np.array([(q_[i], q_[(i + 1) % len(q_)]) for q_ in F for i in range(len(q_))])
    I, J = np.r_[E_[:, 0], E_[:, 1]], np.r_[E_[:, 1], E_[:, 0]]
    ln = 1 / np.maximum(np.linalg.norm(q[I] - q[J], axis=1), .4)
    den = np.maximum(np.bincount(I, ln, len(q)), 1e-9)          # 親指の穴の中の点は、どの面にも使われていない
    w[free] = np.clip(s[free] / L, 0, 1) * .5
    for _ in range(600):
        w[free] = (np.bincount(I, ln * w[J], len(q)) / den)[free]
    for _ in range(3):                               # 決めた所との境目もならす（指そのものは 1 と 0 のまま）
        m = np.bincount(I, ln * w[J], len(q)) / den
        w = np.where(dig == 0, w * .5 + m * .5, w)
    return w


def hand():
    V, F, lab, dig, ul = _build()
    m = Mesh('hand', 'M_ST_Skin')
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
    # 輪郭線の太さ。親指の付け根の、手のひらと人さし指に向いた側は 0 へ細める（親指をたたんだときに、折り込まれた皮膚から殻がはみ出して、えぐれた色の塊に見えるため）
    ax, L_ = _J['Thumb'], V @ _B.T
    a0, d0 = np.array(ax[0], float), unit(np.array(ax[1], float) - ax[0])
    s_ = (L_ - a0) @ d0
    of = L_ - a0 - np.clip(s_, 0, 60)[:, None] * d0
    inner = (of @ unit(np.array([.62, -.60, -.50]))) / np.maximum(np.linalg.norm(of, axis=1), 1e-6)
    near = (1 - smoothstep(24, 34, np.linalg.norm(of, axis=1))) * smoothstep(-14, -2, s_) * (1 - smoothstep(44, 56, s_))
    line = .62 * (1 - (dig == 0) * near * smoothstep(-.15, .20, inner) * np.where(lab == 1, 1, .85))                   # 親指そのものの線は残す
    line *= 1 - (lab == 1) * smoothstep(-26, -14, L_[:, 0]) * (1 - smoothstep(14, 26, L_[:, 0])) * (1 - smoothstep(10, 17, np.abs(L_[:, 1])))      # 手首の内側のしわ
    # 親指の付け根の、甲の側の股（手を開いたときの輪郭には出ない）と、手のひらを向いた側。V サインや握りこぶしで折れると、放射状の線や、折れ曲がった線の端になる
    q = (L_ - (42, 32, 1)) / (17, 9.5, 9.5)
    line *= smoothstep(.72, 1.12, np.linalg.norm(q, axis=1))
    line *= 1 - (dig == 5) * (1 - smoothstep(43, 53, L_[:, 0])) * smoothstep(33, 29, L_[:, 1]) * smoothstep(-5, -9, L_[:, 2])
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
    m.attrs['thumb'] = np.r_[thumb_share(V, F, dig), np.zeros(len(m.v) - len(V))] + 1.0 * (digit == 5) * (np.arange(len(m.v)) >= len(V))
    m.attrs['outline'] = line
    m.attrs['digit'] = digit
    return m


if __name__ == '__main__':
    h = hand()
    print('頂点', len(h.v), '面', len(h.f), '開いた辺', h.edges_open())
