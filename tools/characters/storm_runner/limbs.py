"""脚と手。脚は断面の表から作る。手は handmesh.py。

左右の脚は左右対称（立ち絵の左右の脚は傾きが違うので、平均を取った）。
"""
import os
import numpy as np
from srkit import *
from handmesh import hand, WRIST

HERE = os.path.dirname(os.path.abspath(__file__))
# 左脚の断面（m）。高さ z ごとの、外のふち x・内のふち x・前のふち y・後ろのふち y。
# 太さは立ち絵から取らない（立ち絵の脚は細すぎる。2026-12-24 のユーザーの指示）。近年の 3D モデルの「床から目までの高さに対する太さの割合」を目安にした
# （ショーツのすそのすぐ下で 10.7%。服装の似た 2 体の値。ひざ 5.7〜5.9%、ふくらはぎ 6.1〜6.4%）。陸上の短距離をしていた脚として、ふくらはぎを少し張らせた。docs/26 の 2.7
_LEG = np.array([
    (.800, .1520, .0040, -.0940, .0615), (.768, .1545, .0045, -.0950, .0615), (.733, .1558, .0055, -.0950, .0605), (.710, .1558, .0065, -.0942, .0592), (.687, .1548, .0085, -.0925, .0572),
    (.663, .1522, .0120, -.0893, .0545), (.6275, .1464, .0180, -.0830, .0496), (.592, .1390, .0243, -.0748, .0438), (.557, .1306, .0302, -.0672, .0396), (.522, .1236, .0338, -.0625, .0386),
    (.505, .1217, .0345, -.0608, .0402), (.487, .1216, .0350, -.0578, .0442), (.470, .1240, .0374, -.0512, .0512), (.452, .1290, .0412, -.0428, .0608), (.430, .1358, .0438, -.0338, .0728),
    (.410, .1402, .0449, -.0278, .0800), (.382, .1424, .0462, -.0214, .0846), (.346, .1405, .0488, -.0150, .0838), (.311, .1355, .0534, -.0090, .0796), (.276, .1290, .0580, -.0030, .0750),
    (.241, .1222, .0616, .0026, .0712), (.206, .1160, .0644, .0060, .0687), (.171, .1108, .0662, .0058, .0673), (.140, .1072, .0664, .0040, .0677), (.110, .1062, .0654, -.0006, .0727), (.080, .1058, .0646, -.0027, .0749)])[::-1]
# 筋肉のふくらみとくぼみ: 高さ・その幅・向き（度。0 = 外、90 = 前、180 = 内、270 = 後ろ）・その幅・量
_FORM = ((.556, .030, 122, 26, .0020), (.606, .046, 44, 30, .0012), (.394, .034, 232, 30, .0026), (.414, .030, 312, 28, .0020), (.236, .036, 226, 22, -.0018), (.236, .036, 314, 22, -.0018))


def leg_section(z):
    """高さ z での脚の断面: 中心 x、幅の半分、前と後ろの奥行き。"""
    out, inn, f, b = (pchip(_LEG[:, 0], _LEG[:, k], z) for k in (1, 2, 3, 4))
    return (out + inn) / 2, (out - inn) / 2, f, b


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
    if detail:
        d = (np.degrees(phi) + 180) % 360 - 180
        for z0, dz, a0, da, h in _FORM:
            grow = grow + h * bump(z, z0, dz) * np.exp(-((((d - a0 + 180) % 360) - 180) / da) ** 2)
    x = cx + (w + grow) * c * r
    d = np.where(s > 0, ym - yf, yb - ym) + grow
    y = ym - d * s * r
    if detail:
        fr = np.clip(s, 0, 1)
        q = np.mod(phi, 2 * np.pi)
        knee = bump(z, .503, .020) * np.exp(-((q - np.pi * .50) / .42) ** 2)          # 皿
        under = bump(z, .464, .013) * np.exp(-((q - np.pi * .50) / .40) ** 2)         # 皿の下のくぼみ
        dent = bump(z, .498, .022) * (np.exp(-((q - np.pi * .20) / .24) ** 2) + np.exp(-((q - np.pi * .80) / .24) ** 2))
        shin = bump(z, .36, .13) * np.exp(-((q - np.pi * .56) / .30) ** 2)
        y = y - (.0032 * knee - .0016 * under - .0022 * dent + .0014 * shin) * np.maximum(fr, .2)
        back = np.exp(-((q - np.pi * 1.5) / .30) ** 2) * bump(z, .505, .028)           # ひざの裏のくぼみ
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
    # 陰影の法線は面の式から（網の粗さや、ショーツの中へすぼめた所で、影の境目が折れないように）
    e = 1e-3
    zz, pp = np.meshgrid(LEG_ROWS, ph, indexing='ij')
    zc = np.minimum(zz, .672)
    n = np.cross(leg_point(zc, pp + .02) - leg_point(zc, pp - .02), leg_point(zc + 4 * e, pp) - leg_point(zc - 4 * e, pp))
    n = unit(n).reshape(-1, 3)
    m.n = n * np.sign((n * m.normals()).sum(1).mean())
    m.attrs['part'] = np.full(len(m.v), 1.0)
    m.attrs['outline'] = np.ones(len(m.v))
    return m


def fit_cuff(body, jacket):
    """手首をそで口の中へ収める: そで口のふちの輪（折り返しの 4 周の手前）より外へ出る所を、内側へなめらかに寄せる。

    寄せるのは、そで口のふちから 8 mm 先まで。もっと先まで寄せると、親指の付け根のふくらみをつぶして、V サインで大きくえぐれる（2026-12-24 の指摘）。"""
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
        lim = np.interp(ang(q), a[k], rc[k], period=2 * np.pi) - .0058     # そで口の裏の厚みの分だけ内側
        over = np.maximum(l - lim, 0) * smoothstep(.008, .0, t)
        if over[t > 0].max() > .002:
            raise ValueError(f'そで口の外の手を {over[t > 0].max() * 1000:.1f} mm 押しつぶしている。手首の太さか、そで口の位置（jacket.sleeve の SD・SY）を直す')
        move = r / np.maximum(l, 1e-6)[:, None] * over[:, None]
        for a_ in [V] + list(body.keys.values()):
            a_[i] -= move
    body.v = V


def limb_parts():
    b = Mesh('SR_Body')
    for p in (leg(), hand()):
        b.join(p)
        b.join(p.mirrored())
    return dict(SR_Body=b)
