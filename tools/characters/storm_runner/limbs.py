"""脚と手。脚は立ち絵の左右のふちと動画の横顔の前後のふちから作る。手は CC0 の素体の網を、骨の向きと大きさに合わせて使う。

左右の脚は左右対称（立ち絵の左右の脚は傾きが違うので、平均を取った）。
"""
import os
import numpy as np
from srkit import *

HERE = os.path.dirname(os.path.abspath(__file__))
# 立ち絵の高さ（py）ごとの、中心線から外のふちと内のふちまでの画素（左右の平均、線の太さを除いた値）
_LEG = np.array([(1060, 158.5, 18.5), (1085, 156.5, 23.5), (1120, 152.0, 26.0), (1160, 146.5, 29.5), (1200, 139.0, 34.0), (1240, 131.5, 38.5), (1270, 127.5, 41.0), (1300, 127.5, 42.5),
                 (1320, 130.5, 46.0), (1340, 136.0, 51.0), (1380, 147.0, 56.5), (1420, 154.5, 57.0), (1460, 155.0, 58.0), (1500, 151.0, 61.5), (1540, 143.5, 67.0), (1580, 135.0, 72.0), (1610, 129.5, 74.5),
                 (1650, 123.0, 75.0), (1690, 119.0, 74.0), (1740, 118.0, 72.0)])
_LZ = 1 + (IMG_CY - _LEG[:, 0]) / PX_PER_M
# 動画の横顔の前後のふち（線の太さを除いた値）
_SIDE = np.array([(680, 341, 455), (720, 345.5, 448.5), (760, 350.5, 443.5), (800, 358, 437.5), (830, 363, 436.5), (850, 364.5, 438), (870, 367.5, 442.5), (890, 376, 451.5), (910, 385, 463), (930, 390.5, 470), (950, 394.5, 473),
                  (980, 400, 471.5), (1010, 405, 468), (1040, 410, 464.5), (1080, 415, 461), (1120, 414, 460), (1160, 408, 466)])
_SZ = (1235 - _SIDE[:, 0]) / 747.6


def leg_section(z):
    """高さ z での脚の断面: 中心 x、幅の半分、前と後ろの奥行き。"""
    o = np.argsort(_LZ)
    out, inn = pchip(_LZ[o], _LEG[o, 1], z) / PX_PER_M, pchip(_LZ[o], _LEG[o, 2], z) / PX_PER_M
    s = np.argsort(_SZ)
    f, b = (pchip(_SZ[s], _SIDE[s, k], z) for k in (1, 2))
    return (out + inn) / 2, (out - inn) / 2, (f - 410) / 747.6, (b - 410) / 747.6


def leg_point(z, phi, grow=0.0, detail=True):
    """左脚の表面。phi は 0 = 外側、90 度 = 前、180 度 = 内側、270 度 = 後ろ。"""
    z, phi = np.broadcast_arrays(np.asarray(z, float), np.asarray(phi, float))
    cx, w, yf, yb = leg_section(z)
    c, s = np.cos(phi), np.sin(phi)
    # いちばん幅の広い奥行き: ふくらはぎでは後ろ寄り、ひざでは真ん中
    m = .50 + .07 * bump(z, .40, .10)
    ym = yf + (yb - yf) * m
    n = 2.12
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    x = cx + (w + grow) * c * r
    d = np.where(s > 0, ym - yf, yb - ym) + grow
    y = ym - d * s * r
    if detail:
        fr = np.clip(s, 0, 1)
        knee = bump(z, .503, .020) * np.exp(-((phi - np.pi * .52) / .42) ** 2)          # 皿
        under = bump(z, .464, .013) * np.exp(-((phi - np.pi * .52) / .40) ** 2)         # 皿の下のくぼみ
        dent = bump(z, .500, .022) * (np.exp(-((phi - np.pi * .22) / .26) ** 2) + np.exp(-((phi - np.pi * .82) / .26) ** 2))
        shin = bump(z, .36, .13) * np.exp(-((phi - np.pi * .56) / .30) ** 2)
        y = y - (.0030 * knee - .0016 * under - .0024 * dent + .0014 * shin) * np.maximum(fr, .2)
        back = np.exp(-((phi - np.pi * 1.5) / .30) ** 2) * bump(z, .505, .028)           # ひざの裏のくぼみ
        y = y - .0022 * back
    return np.stack([x, y, z], -1)


LEG_ROWS = np.r_[.710, .694, .683, np.linspace(.665, .580, 6), np.linspace(.565, .400, 15), np.linspace(.384, .165, 12)]
LEG_N = 24


def leg():
    m = Mesh('leg', 'M_SR_Skin')
    ph = np.linspace(0, 2 * np.pi, LEG_N, endpoint=False) + np.pi * 1.25       # 縫い目は内側の後ろ
    P = np.array([leg_point(z, ph, -.0045 * smoothstep(.684, .694, z)) for z in LEG_ROWS])
    v = (LEG_ROWS - .165) / (.710 - .165)
    uv = np.stack([np.stack([.01 + .48 * np.linspace(0, 1, LEG_N + 1), np.full(LEG_N + 1, .01 + .98 * a)], 1) for a in v])
    m.grid(P, uv, close_u=True)
    c = P.mean(1)[5]
    if np.dot(m.normals()[5 * LEG_N], P[5, 0] - c) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    m.attrs['part'] = np.full(len(m.v), 1.0)
    m.attrs['outline'] = np.ones(len(m.v))
    return m


# ---------- 手 ----------

ARM_ANG = np.radians(37.0)                     # 腕の開き（真下からの角度）
WRIST = np.array([.3300, .0040, .8370])        # 手首の位置
HAND_SCALE = .875
_B_WRIST = np.array([.3292, -.0165, .8800])


def hand_map(p):
    """素体の座標 → この身体の左手の座標。"""
    q = (np.asarray(p, float) - _B_WRIST) * HAND_SCALE
    q[..., 1] *= .96
    a = ARM_ANG - .045
    c, s = np.cos(a), np.sin(a)
    return np.stack([q[..., 0] * c - q[..., 2] * s, q[..., 1], q[..., 0] * s + q[..., 2] * c], -1) + WRIST


def hand():
    d = np.load(os.path.join(HERE, 'hand_cc0.npz'))
    v0, f = d['v'].astype(float), d['f']
    v = v0.copy()
    # 指を細く、先をすっきりと（アニメ調）
    tip = smoothstep(.800, .715, v[:, 2])
    v = hand_map(v)
    m = Mesh('hand', 'M_SR_Skin')
    nrm = Mesh('t')
    nrm.add(v0, [[int(i) for i in q if i >= 0] for q in f])
    n0 = nrm.normals()
    q = [[int(i) for i in a if i >= 0] for a in f]
    # 絵: 手の甲（外向き +x）と手のひら（内向き）を別の島に
    U = lambda i, back: (((v0[i, 1] + .092) / .125) * .235 + (.505 if back else .755), .02 + (v0[i, 2] - .700) / .225 * .46)
    uv = []
    for a in q:
        fn = np.cross(v0[a[1]] - v0[a[0]], v0[a[2]] - v0[a[0]])
        b = fn[0] > 0
        uv.append([U(i, b) for i in a])
    m.add(v, q, uv)
    m.attrs['part'] = np.full(len(m.v), 2.0)
    m.attrs['outline'] = .55 + .35 * (1 - tip)
    return m


def fit_cuff(body, jacket):
    """手首をそで口の中へ収める: そで口のふちの輪（折り返しの 4 周の手前）より外へ出る所を、内側へなめらかに寄せる。"""
    V, J = np.asarray(body.v, float), np.asarray(jacket.v, float)
    body.keys = {k: np.array(p, float) for k, p in body.keys.items()}
    part = np.asarray(body.attrs['part'])
    for mir, (_, end, n) in jacket._info['sleeve'].items():
        c = J[end - 5 * n:end - 4 * n]
        o = c.mean(0)
        ax = unit(np.linalg.svd(c - o)[2][2])
        i = np.nonzero((part == 2) & (V[:, 0] * o[0] > 0))[0]
        ax = ax * np.sign((V[i].mean(0) - o) @ ax)
        e1 = unit(np.cross(ax, [0, 1, 0]))
        e2 = np.cross(ax, e1)
        ang = lambda q: np.arctan2(q @ e2, q @ e1)
        a = ang(c - o)
        k = np.argsort(a)
        rc = np.linalg.norm((c - o) - np.outer((c - o) @ ax, ax), axis=1)
        q = V[i] - o
        t = q @ ax
        r = q - np.outer(t, ax)
        l = np.linalg.norm(r, axis=1)
        lim = np.interp(ang(q), a[k], rc[k], period=2 * np.pi) - .0070     # そで口の裏の厚みの分だけ内側
        over = np.maximum(l - lim, 0) * smoothstep(.030, .0, t)
        move = r / np.maximum(l, 1e-6)[:, None] * over[:, None]
        for a_ in [V] + list(body.keys.values()):
            a_[i] -= move
    body.v = V


def limb_parts():
    b = Mesh('SR_Body')
    for p in (leg(), hand()):
        b.join(p)
        b.join(p.mirrored())
    b.n = None
    return dict(SR_Body=b)
