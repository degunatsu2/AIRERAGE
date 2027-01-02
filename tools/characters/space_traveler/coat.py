"""白いロングコートと、その中の濃い紫のタートルネック。

コートは 1 枚の布の格子。前の開き → わき → 背中の中心。わきの下の線から上は前後に分かれ、肩の線でつながる。腰の下では、
前の短い先（ひし形の印の付いた角）を残して、すそが足首まで続く。背中の真ん中は、ももの途中から割れる（ベント）。
表と裏（紫の裏地）は 5 mm 離した 2 枚で、ふちでつながる。衿・袖口の折り返し・腕の帯・ポケットのふたは、上に重ねた別の布。
形は立ち絵の画素と、動画の横・後ろのコマから読み、左右は平均した（立ち絵は腰を振って立っているので、そのままでは左右が違う）。
"""
import numpy as np
from srkit import *

NF, NS, NB, K, KN = 15, 4, 14, 13, 4     # 前・わきの下・後ろの辺の数、わきから肩までの行の数、前の短い先の列の数
THICK = .0050                            # 表と裏地の間
SHO = np.array([.1030, .0160, 1.2880])   # 肩の関節（高さと幅は、大人の女性の 3D モデル 3 体の割合: 足首から目までの .884 の高さ）
ELB = np.array([.2110, .0240, 1.0950])
WRI = np.array([.3220, .0070, .9130])
MAT, TRIM = 'M_ST_Coat', 'M_ST_Trim'


def tab(t, z):
    a = np.array(t)
    return pchip(a[:, 0], a[:, 1], z)


_W = [(.895, .1480), (.925, .1432), (.960, .1362), (1.000, .1255), (1.045, .1105), (1.090, .1020), (1.135, .1056), (1.170, .1150), (1.198, .1205)]
_F = [(.895, -.1090), (.925, -.1085), (.960, -.1065), (1.000, -.1015), (1.045, -.0955), (1.090, -.0950), (1.135, -.1040), (1.170, -.1118), (1.198, -.1146)]
_B = [(.895, .1100), (.925, .1070), (.960, .1010), (1.000, .0910), (1.045, .0795), (1.090, .0750), (1.135, .0798), (1.170, .0865), (1.198, .0902)]
# 前の開きの、中心線からの幅
_OPEN = [(.895, .0770), (.925, .0735), (.960, .0685), (.995, .0630), (1.040, .0565), (1.090, .0515), (1.150, .0500), (1.200, .0500), (1.250, .0480), (1.290, .0474), (1.313, .0492)]
TIP_Z, NOTCH_Z, NOTCH_W = .8960, .9250, .0330          # 前の短い先の高さ、切り込みの高さ、先の幅
ROWS = np.array([.925, .938, .953, .970, .989, 1.008, 1.028, 1.048, 1.069, 1.091, 1.114, 1.136, 1.157, 1.178, 1.198])


def section(z, phi, grow=0.0):
    z, phi = np.broadcast_arrays(np.asarray(z, float), np.asarray(phi, float))
    w, f, b = tab(_W, z) + grow, tab(_F, z) - grow, tab(_B, z) + grow
    c, s = np.cos(phi), np.sin(phi)
    n = 2.38
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    ym = .004
    return np.stack([w * c * r, ym - np.where(s > 0, ym - f, b - ym) * s * r, z], -1)


def angle_of(x, z, grow=0.0):
    """前の面で、横の位置が x になる角度。"""
    ph = np.linspace(np.pi * .15, np.pi / 2, 500)
    return np.interp(x, section(z, ph, grow)[:, 0][::-1], ph[::-1])


def body_rows():
    """わきより下の行（左半分。前の開き → 背中の中心）。"""
    P = []
    for z in ROWS:
        x0 = float(tab(_OPEN, z))
        p0 = [angle_of(x0 + NOTCH_W * j / KN, z) for j in range(KN + 1)]
        pf = np.radians(17)
        a = np.r_[p0, np.linspace(p0[-1], pf, NF - KN + 1)[1:], np.linspace(pf, -np.radians(19), NS + 1)[1:], np.linspace(-np.radians(19), -np.pi / 2, NB + 1)[1:]]
        P.append(section(z, a))
    return np.array(P)


def coons(b, t, l, r):
    """4 辺から面を張る。b, t: 下と上の辺（列の並び）、l, r: 左と右の辺（行の並び）。"""
    n, m = len(b) - 1, len(l) - 1
    u, v = np.linspace(0, 1, n + 1)[None, :, None], np.linspace(0, 1, m + 1)[:, None, None]
    c = (1 - v) * b[None] + v * t[None] + (1 - u) * l[:, None] + u * r[:, None]
    return c - ((1 - u) * (1 - v) * b[0] + u * (1 - v) * b[-1] + (1 - u) * v * t[0] + u * v * t[-1])


SH = np.array([.1272, .0135, 1.3035])                       # 袖ぐりの頂点（肩の先）
NK_F = np.array([.0492, -.0400, 1.3130])                    # 衿の付け根の前の端
NK_S = np.array([.0505, .0150, 1.3365])                     # 首の横
NK_B = np.array([.0000, .0560, 1.3330])                     # 首の後ろ


def upper(P):
    low = P[-1]
    fr, bk = low[:NF + 1], low[NF + NS:]
    hf, hb = 6, 6
    neck_f = spline(np.array([NK_F, [.0506, -.0205, 1.3262], [.0508, .0000, 1.3335], NK_S]), hf + 1)
    sh = spline(np.array([NK_S, [.0660, .0156, 1.3334], [.0860, .0152, 1.3266], [.1050, .0146, 1.3182], [.1172, .0140, 1.3112], SH]), NF - hf + 1)
    shb = spline(np.array([NK_S, [.0660, .0156, 1.3334], [.0860, .0152, 1.3266], [.1050, .0146, 1.3182], [.1172, .0140, 1.3112], SH]), NB - hb + 1)
    neck_b = spline(np.array([NK_S, [.0432, .0350, 1.3360], [.0240, .0505, 1.3338], NK_B]), hb + 1)
    top_f = np.vstack([neck_f, sh[1:]])
    top_b = np.vstack([shb[::-1], neck_b[1:]])
    v = np.linspace(0, 1, K + 1)
    zz = low[0, 2] + (NK_F[2] - low[0, 2]) * v
    edge = np.array([[float(tab(_OPEN, z)), 0, z] for z in zz])
    edge[:, 1] = pchip([1.198, 1.225, 1.258, 1.290, 1.313], [low[0, 1], -.1080, -.0885, -.0625, NK_F[1]], zz)
    A = lambda p, q, m: spline(np.array([p, *m, q]), K + 1)
    arm_f = A(fr[-1], SH, [[.1082, -.0345, 1.2270], [.1132, -.0190, 1.2720], [.1218, -.0035, 1.2965]])
    arm_b = A(bk[0], SH, [[.1095, .0530, 1.2270], [.1145, .0390, 1.2720], [.1224, .0275, 1.2960]])
    mid = spline(np.array([bk[-1], [0, .0932, 1.236], [0, .0892, 1.279], [0, .0745, 1.314], NK_B]), K + 1)
    F, B = coons(fr, top_f, edge, arm_f), coons(bk, top_b, arm_b, mid)
    u = np.linspace(0, 1, NF + 1)
    bf = np.sin(np.pi * v)[:, None] * np.sin(np.pi * u)[None]
    F = F + bf[..., None] * np.array([.0, -.0070, .0020])
    u = np.linspace(0, 1, NB + 1)
    bf = np.sin(np.pi * v)[:, None] * np.sin(np.pi * u)[None]
    B = B + bf[..., None] * np.array([.0, .0080, .0020])
    return F, B


# ---------- すそ ----------
SR = 17                                                       # すその行の数
VENT, VENT_W = 7, .0420                                       # この行から下で、背中の真ん中が割れる。すその所の、割れ目の幅の半分
# すその下の線: 切り込みからの長さの割合 → 位置。立ち絵より少し落ち着いた広がり（動くと広がる）
_HEM = np.array([(.2700, -.0860, .1600), (.3340, -.0330, .1730), (.3760, .0520, .1930), (.3650, .1540, .2090), (.3000, .2420, .2190), (.1880, .2960, .2240), (VENT_W, .3160, .2230)])
SS = np.linspace(0, 1, SR + 1) ** 1.05


def skirt(P):
    """切り込みの高さから下。行 0 が body_rows の 0 行目（KN 列目から後ろ）と同じ。"""
    T = P[0][KN:]
    n = len(T)
    f = np.r_[0, np.cumsum(np.linalg.norm(np.diff(T, axis=0), axis=1))]
    f /= f[-1]
    H = at(spline(_HEM, 400), f)
    L = np.linalg.norm(H - T, axis=1)[:, None]
    out = unit((T - [0, .004, 0]) * [1, 1, 0])
    # 前と横は、腰からすぐに広がって、すそでは立つ（立ち絵の輪郭）。後ろは、まっすぐ落ちる
    c = (H - T) * [1, 1, 0] / (T - H)[:, 2:]
    k = lambda v: np.interp(f, [0, .45, .75, 1], v)[:, None]
    m0, m1 = (unit(c * k(v) + [0, 0, -1.0]) * L for v in ((1.65, 1.60, 1.25, 1.05), (.40, .50, .80, .95)))
    s = SS[:, None, None]
    S = (2 * s ** 3 - 3 * s ** 2 + 1) * T + (s ** 3 - 2 * s ** 2 + s) * m0 + (-2 * s ** 3 + 3 * s ** 2) * H + (s ** 3 - s ** 2) * m1
    # 布のたるみ: 後ろへ行くほど深い、縦のゆるい波。前のふちと、割れ目のふちでは消える
    w = np.sin(2 * np.pi * (2.6 * f - .12)) * np.sin(np.pi * np.clip(f * 1.04, 0, 1)) ** .6
    o2 = unit(np.gradient(H, axis=0) * [1, 1, 0])
    o2 = np.stack([-o2[:, 1], o2[:, 0], 0 * f], 1)
    o2 *= np.sign((o2 * out).sum(1).mean())
    S = S + o2 * (.0115 * w * SS[:, None] ** 1.4)[..., None]
    return S, f


# ---------- 袖 ----------
_AX = [SHO + (-.0040, 0, .0020), SHO + (ELB - SHO) * .30, SHO + (ELB - SHO) * .68, ELB, ELB + (WRI - ELB) * .34, ELB + (WRI - ELB) * .70, WRI]
_AQ = np.array([0, .30, .68, 1.0, 1.34, 1.70, 2.0])
_A = [(0, .0370), (.20, .0328), (.45, .0296), (.80, .0294), (1.0, .0308), (1.25, .0314), (1.6, .0336), (2.0, .0355)]     # 正面から見た幅の半分
_D = [(0, .0440), (.20, .0405), (.45, .0378), (.80, .0375), (1.0, .0385), (1.25, .0385), (1.6, .0375), (2.0, .0370)]     # 奥行きの半分
LEN = (np.linalg.norm(ELB - SHO), np.linalg.norm(WRI - ELB))


def arm_s(q):
    """袖の位置 q（0 = 肩、1 = ひじ、2 = 手首）→ 肩からの長さ（m）。"""
    return np.interp(q, [0, 1, 2], [0, LEN[0], LEN[0] + LEN[1]])


_cax = spline(np.array(_AX), 400)
_caq = np.interp(np.linspace(0, 1, 400), np.r_[0, np.cumsum(np.linalg.norm(np.diff(_AX, axis=0), axis=1))] / np.linalg.norm(np.diff(_AX, axis=0), axis=1).sum(), _AQ)


def tube(q, th, grow=0.0):
    """袖の筒の面。th: 0 = 外（上）、90 度 = 前、180 度 = 内。"""
    q, th = np.broadcast_arrays(np.asarray(q, float), np.asarray(th, float))
    c = np.stack([np.interp(q, _caq, _cax[:, k]) for k in range(3)], -1)
    d = np.stack([np.interp(q + .04, _caq, _cax[:, k]) - np.interp(q - .04, _caq, _cax[:, k]) for k in range(3)], -1)
    d = unit(d)
    fw = np.array([0, -1.0, 0])
    o = unit(np.cross(d, fw))                                                                # 外の向き
    o = np.where((o[..., :1] > 0), o, -o)
    fw = unit(np.cross(o, d))
    fw = np.where(fw[..., 1:2] < 0, fw, -fw)
    a, b = tab(_A, q) + grow, tab(_D, q) + grow
    cs, sn = np.cos(th), np.sin(th)
    # ひじの上下で、布が少したまる
    r = (np.abs(cs) ** 2.2 + np.abs(sn) ** 2.2) ** (-1 / 2.2)
    k = .0022 * (bump(q, .84, .09) - .8 * bump(q, .98 + .05 * cs, .05) + .9 * bump(q, 1.13, .09) + .5 * bump(q, 1.62, .10)) * (.55 + .45 * np.cos(th - 2.3))
    return c + o * ((a + k) * cs * r)[..., None] + fw * ((b + k) * sn * r)[..., None]


SQ = np.r_[np.linspace(.06, .74, 11), .80, .86, .92, .98, 1.04, 1.10, 1.17, 1.26, 1.37, 1.50, 1.64, 1.79]      # 袖の節。この先は折り返しの中
BAND = (.0785, .0880, .0985, .1080)                          # 腕の帯（肩からの長さ）: 灰・紫・灰。立ち絵より 1 cm 低い（これより上げると、わきの下の袖ぐりに掛かる）
BAND_DROP = .0120                                            # 帯の、わきの下の側を下げる量
CUFF_Q = (1.985, 1.655)                                      # 折り返しの下の端と、上のふち


def ring_th(N):
    k = np.arange(N)
    return np.where(k <= K, np.pi * .84 * k / K, np.where(k <= K + NS, np.pi * (.84 + .32 * (k - K) / NS), np.pi * (1.16 + .84 * (k - K - NS) / K)))


Q_FREE = .85                                                 # ここから先の節は、袖の向きに直角


class Sleeve:
    """袖の面。袖ぐりの輪（頂点 → 前 → わきの下 → 後ろ）の点は、袖の筒の上の違う高さにある（わきの下は、肩の先より 10 cm ほど下）。
    列ごとに、輪の点にいちばん近い高さ q0 から始める。同じ高さから始めると、わきの下で布が余って、体の横に垂れる。"""

    def __init__(self, ring):
        self.th = ring_th(len(ring))
        q = np.linspace(0, .78, 300)
        d = np.linalg.norm(tube(q[:, None], self.th[None]) - ring[None], axis=-1)
        a = q[d.argmin(0)]
        for _ in range(3):
            a = (np.roll(a, 1) + a * 2 + np.roll(a, -1)) / 4
        a[0] = 0
        self.q0, self.off = a, ring - tube(a, self.th)

    def q(self, k):
        """節の値 k（0 = 袖ぐり）→ 列ごとの q。"""
        return np.where(k < Q_FREE, self.q0 + (Q_FREE - self.q0) * k / Q_FREE, k)

    def at(self, k, grow=0.0):
        k = np.broadcast_to(np.asarray(k, float), self.th.shape)
        w = (1 - smoothstep(0, .40, k)) ** 1.25
        puff = .0042 * bump(k, .13, .085) * np.clip(np.cos(self.th), 0, 1) ** .8             # 袖山。肩の先を丸くする
        return tube(self.q(k), self.th, grow + puff) + self.off * w[:, None]

    def across(self, q, grow=0.0):
        """袖に直角な輪（腕の帯）。袖ぐりより上に当たる列は、輪の所で止める。"""
        k = np.clip((q - self.q0) / (Q_FREE - self.q0) * Q_FREE, 0, None)
        ks = np.r_[0, SQ]                                                    # 網の節の間は平らなので、その面の上の点にする（曲がった面から出すと、袖が帯を突き抜ける）
        i = np.clip(np.searchsorted(ks, k, 'right') - 1, 0, len(ks) - 2)
        rows = np.array([self.at(x) for x in ks])
        c = np.arange(len(k))
        w = ((k - ks[i]) / (ks[i + 1] - ks[i]))[:, None]
        return rows[i, c] * (1 - w) + rows[i + 1, c] * w + unit(self.at(k, .001) - self.at(k)) * grow


# ---------- 組み立て ----------
# 絵の割り当て。コート（白い表）: 下 = すそ、上の左 = 身頃、上の右 = 袖。付属（TRIM）: 裏地・衿・折り返し・帯・ふた
UV_SKIRT, UV_BODY, UV_SLEEVE = (.004, .004, .996, .476), (.004, .484, .640, .996), ((.650, .484, .818, .996), (.828, .484, .996, .996))
UV_LINE, UV_LBODY, UV_LAPEL, UV_COLLAR = (.004, .004, .996, .440), (.004, .450, .500, .620), ((.510, .450, .620, .760), (.630, .450, .740, .760)), (.004, .630, .500, .760)
UV_CUFF, UV_BAND, UV_FLAP, UV_CHEST = (.004, .770, .400, .960), (.750, .450, .996, .560), (.410, .770, .640, .880), (.650, .770, .740, .830)
GREY, WHITE, PURPLE, BUTTON = (.800, .700), (.900, .700), (.960, .700), (.800, .600)            # 1 色の点


class Build:
    def __init__(self):
        self.m = Mesh('ST_Coat', MAT)
        self.m.mat(TRIM)
        self.ids, self.info = {}, {}

    def v(self, key, p):
        if key not in self.ids:
            self.ids[key] = len(self.m.v)
            self.m.v.append([float(x) for x in p])
        return self.ids[key]

    def quad(self, q, uv, mat=0, flip=False):
        a, b = [], []
        for i, c in zip(q, uv):                                  # つぶれた角は 1 つにする
            if not a or (i != a[-1] and i != a[0]):
                a.append(i), b.append(tuple(c))
        if len(a) < 3:
            return
        if flip:
            a, b = a[::-1], b[::-1]
        self.m.f.append(a), self.m.uv.append(b), self.m.m.append(mat)

    def strip(self, P, uv, mat, mir=False, close=False, flip=False):
        """左右を写せる格子。P (行, 列, 3) は左側の形。頂点の番号を返す。"""
        P = np.asarray(P, float) * ([-1, 1, 1] if mir else [1, 1, 1])
        r, c = P.shape[:2]
        b = len(self.m.v)
        self.m.v.extend(P.reshape(-1, 3).tolist())
        I = b + np.arange(r * c).reshape(r, c)
        for i in range(r - 1):
            for j in range(c if close else c - 1):
                k = (j + 1) % c
                self.quad([I[i, j], I[i, k], I[i + 1, k], I[i + 1, j]], [uv[i][j], uv[i][j + 1], uv[i + 1][j + 1], uv[i + 1][j]], mat, mir != flip)
        return I


def lerp(r, a, b):
    """絵の枠 r = (u0, v0, u1, v1) の中の、割合 (a, b) の点。"""
    return r[0] + (r[2] - r[0]) * a, r[1] + (r[3] - r[1]) * b


def coat():
    B = Build()
    m, ids, info = B.m, B.ids, B.info
    P = body_rows()
    F, Bk = upper(P)
    S, sf = skirt(P)
    R, C = len(ROWS), P.shape[1]
    run = lambda q: np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    al = run(P[-1])
    half = al[-1]
    fa = al / half                                                # 前の開き 0 → 背中の中心 1
    hz = np.r_[run(P[:, 8]), 0]
    bh = run(P[:, 8])[-1]
    top = .150
    vb = (bh / (bh + top)) * (.06 + .94 * (run(P[:, 8]) / bh))
    vb = np.interp(ROWS, [ROWS[0], ROWS[-1]], [.075, .60])
    vu = np.linspace(.60, 1.0, K + 1)
    X = np.array([-1, 1, 1.0])
    ub = lambda c, mir: .5 + (.5 if mir else -.5) * (1 - fa[c])    # 本人の左の前 0 → 背中 .5 → 右の前 1
    us = lambda c, mir: .5 + (.5 if mir else -.5) * (1 - sf[c])
    info.update(fa=fa, half=half, sf=sf)
    outer = []                                                    # 裏地を付ける面（外の頂点の並び, 裏地の絵）
    for mir in (0, 1):
        s = (lambda p: np.asarray(p) * X) if mir else (lambda p: np.asarray(p))
        nm = lambda r, c: ('b', r, c, mir if c < C - 1 else 2)
        for r in range(R):
            for c in range(C):
                B.v(nm(r, c), s(P[r, c]))

        def fn(r, c):
            return nm(R - 1, c) if r == 0 else ('f', r, c, mir)

        def bn(r, c):
            if r == 0:
                return nm(R - 1, NF + NS + c)
            if r == K and c <= NB - 6:                            # 肩の線（前と共有。前は 6 列目から 9 辺、後ろは 8 辺）
                return ('s', c, mir)
            return ('k', r, c, mir if c < NB else 2)
        for r in range(1, K + 1):
            for c in range(NF + 1):
                B.v(fn(r, c), s(F[r, c]))
            for c in range(NB + 1):
                B.v(bn(r, c), s(Bk[r, c]))
        uv = lambda c, v: lerp(UV_BODY, ub(c, mir), v)
        face = []

        def cell(k4, c4, v4):
            B.quad([ids[k] for k in k4], [uv(c, v) for c, v in zip(c4, v4)], 0, mir)
            face.append([ids[k] for k in k4])
        for r in range(R - 1):
            for c in range(C - 1):
                cell((nm(r, c), nm(r, c + 1), nm(r + 1, c + 1), nm(r + 1, c)), (c, c + 1, c + 1, c), (vb[r], vb[r], vb[r + 1], vb[r + 1]))
        for r in range(K):
            for c in range(NF):
                cell((fn(r, c), fn(r, c + 1), fn(r + 1, c + 1), fn(r + 1, c)), (c, c + 1, c + 1, c), (vu[r], vu[r], vu[r + 1], vu[r + 1]))
            for c in range(NB):
                a = NF + NS + c
                cell((bn(r, c), bn(r, c + 1), bn(r + 1, c + 1), bn(r + 1, c)), (a, a + 1, a + 1, a), (vu[r], vu[r], vu[r + 1], vu[r + 1]))
        # 前の短い先
        lo = []
        for c in range(KN + 1):
            t = c / KN
            z = TIP_Z + (NOTCH_Z - TIP_Z) * t
            lo.append(nm(0, c) if c == KN else ('t', c, mir))
            if c < KN:
                x0 = float(tab(_OPEN, z)) + .0015
                B.v(lo[-1], s(section(z, angle_of(x0 + NOTCH_W * .93 * t, z, .001), .001)))
        for c in range(KN):
            vt = lambda c_: .0 + .075 * c_ / KN
            cell((lo[c], lo[c + 1], nm(0, c + 1), nm(0, c)), (c, c + 1, c + 1, c), (vt(c), vt(c + 1), vb[0], vb[0]))
        # すそ
        ns = S.shape[1]

        def sn(r, c):
            if r == 0:
                return nm(0, KN + c)
            return ('q', r, c, mir if c < ns - 1 or r >= VENT else 2)
        for r in range(1, SR + 1):
            for c in range(ns):
                p = S[r, c].copy()
                if c == ns - 1:
                    p[0] = 0 if r < VENT else VENT_W * ((r - VENT + 1) / (SR - VENT + 1)) ** 1.15
                B.v(sn(r, c), s(p))
        L = run(S[:, ns // 2])
        vs = 1 - L / L[-1]
        for r in range(SR):
            for c in range(ns - 1):
                k4 = (sn(r + 1, c), sn(r + 1, c + 1), sn(r, c + 1), sn(r, c))
                B.quad([ids[k] for k in k4], [lerp(UV_SKIRT, us(a, mir), v) for a, v in ((c, vs[r + 1]), (c + 1, vs[r + 1]), (c + 1, vs[r]), (c, vs[r]))], 0, mir)
        outer.append((mir, nm, fn, bn, sn, lo, vs))
        info.setdefault('sleeve', {})
        # 袖ぐりの輪
        ring = [fn(r, NF) for r in range(K, -1, -1)] + [nm(R - 1, NF + j) for j in range(1, NS + 1)] + [bn(r, 0) for r in range(1, K)]
        ri = [ids[k] for k in ring]
        ids[('s', 0, mir)] = ids[fn(K, NF)]
        rp = np.asarray(m.v)[ri] * (X if mir else 1)
        sl_ = Sleeve(rp)
        th = sl_.th
        N = len(ri)
        r4 = UV_SLEEVE[mir]
        vq = lambda q: 1 - (arm_s(q) + .012) / (arm_s(2.0) + .012)
        prev, pv, first = ri, vq(sl_.q0), len(m.v)
        for k in SQ:
            ix, nv = [len(m.v) + i for i in range(N)], vq(sl_.q(k))
            m.v.extend(s(sl_.at(k)).tolist())
            for i in range(N):
                j = (i + 1) % N
                B.quad([prev[i], prev[j], ix[j], ix[i]], [lerp(r4, a, b) for a, b in ((i / N, pv[i]), ((i + 1) / N, pv[j]), ((i + 1) / N, nv[j]), (i / N, nv[i]))], 0, mir)
            prev, pv = ix, nv
        pv = float(pv[0])
        info['ring'] = info.get('ring', {}) | {mir: ri}
        # 袖の先: 折り返しの内側を手首まで続け、表へ折り返して上へ戻る。上のふちの内側に紫の裏地が見える
        q0, q1 = CUFF_Q
        prof = [(1.90, .0, 0), (1.97, .0010, 0), (q0 + .012, .0040, 1), (q0 + .004, .0072, 1), (q0 - .03, .0084, 1), ((q0 + q1) / 2, .0110, 1), (q1 + .045, .0138, 1), (q1, .0150, 1),
                (q1 - .004, .0136, 2), (q1 + .006, .0118, 2), (q1 + .06, .0070, 2), (q1 + .14, .0030, 2)]
        ang = np.arange(N + 1) / N
        slant = lambda q, g, t: q - .030 * np.cos(t - .5) * (g > .0115)                      # 上のふちは、外が高く内が低い
        cv = lambda i: np.interp(i, [1, 2, 4, 7, 8, 9, 11], [0, .03, .10, .80, .86, .90, 1.0])
        start = len(m.v)
        u4 = (UV_CUFF[0], UV_CUFF[1], (UV_CUFF[0] + UV_CUFF[2]) / 2 - .002, UV_CUFF[3]) if not mir else ((UV_CUFF[0] + UV_CUFF[2]) / 2 + .002, UV_CUFF[1], UV_CUFF[2], UV_CUFF[3])
        for i, (q, g, kind) in enumerate(prof):
            row = tube(slant(q, g, th), th, g)
            if i == 2:                                                                       # 折り目。ここから先は布の裏が表になるので、点を分ける
                fold = [len(m.v) + j for j in range(N)]
                m.v.extend(s(row).tolist())
                for j in range(N):
                    k = (j + 1) % N
                    B.quad([prev[j], prev[k], fold[k], fold[j]], [lerp(r4, a, b) for a, b in ((ang[j], pv), (ang[j + 1], pv), (ang[j + 1], .0), (ang[j], .0))], 0, mir)
            ix = [len(m.v) + j for j in range(N)]
            m.v.extend(s(row).tolist())
            for j in range(N):
                k = (j + 1) % N
                if i < 2:
                    t4, mt = [lerp(r4, a, b) for a, b in ((ang[j], pv), (ang[j + 1], pv), (ang[j + 1], max(vq(q), 0)), (ang[j], max(vq(q), 0)))], 0
                else:
                    t4, mt = [lerp(u4, a, b) for a, b in ((ang[j], cv(i - 1)), (ang[j + 1], cv(i - 1)), (ang[j + 1], cv(i)), (ang[j], cv(i)))], 1
                if i != 2:
                    B.quad([prev[j], prev[k], ix[k], ix[j]], t4, mt, mir if i < 2 else not mir)
            prev = ix
            pv = max(vq(q), 0) if i < 2 else pv
        info['cuff'] = info.get('cuff', {}) | {mir: (start + 3 * N, start + 8 * N, N)}
        # 手首の穴の奥（暗い）
        row0 = [start + 3 * N + j for j in range(N)]
        prev = row0
        for q, g in ((q0 - .005, .0005), (q0 - .10, -.0025), (q0 - .36, -.0070)):
            ix = [len(m.v) + j for j in range(N)]
            m.v.extend(s(tube(q, th, g)).tolist())
            for j in range(N):
                k = (j + 1) % N
                B.quad([prev[j], prev[k], ix[k], ix[j]], [PURPLE] * 4, 1, not mir)
            prev = ix
        # 腕の帯: 上下の灰の帯を 3 mm 浮かせ、間は紫
        s2q = lambda x: x / LEN[0]
        rows = [(BAND[0], -.0016), (BAND[0], .0032), (BAND[1], .0034), (BAND[1], .0018), (BAND[2], .0018), (BAND[2], .0034), (BAND[3], .0032), (BAND[3], -.0016)]
        vv = [0, .05, .33, .37, .63, .67, .95, 1]
        bp = np.array([sl_.across(s2q(x + BAND_DROP * (1 - np.cos(th)) / 2), g) for x, g in rows])                  # 内側（わき）を少し下げて、袖ぐりに掛からないようにする
        bu = [[lerp(UV_BAND, a, 1 - e) for a in ang] for e in vv]
        I = B.strip(bp, bu, 1, mir, True, flip=False)
        info['sleeve'][mir] = (first, len(m.v), N)
    info['outer_n'] = len(m.v)
    # 面の向きを外へそろえる（胸の前の点で決める）
    Vn = m.normals()
    for k, d in ((('b', 10, 8, 0), (0, -1, 0)), (('b', 10, 8, 1), (0, -1, 0)), (('q', 10, 12, 0), (1, .5, 0)), (('q', 10, 12, 1), (-1, .5, 0)), (('k', 5, 9, 0), (0, 1, 0))):
        if Vn[ids[k]] @ np.array(d, float) < 0:
            raise ValueError(f'コートの面が裏返っている {k}')
    V = np.asarray(m.v)
    # ---- 裏地: 表から 5 mm 内側。ふち（前・先・すそ・割れ目）で表とつなぐ ----
    inner = {}

    def inn(i, t=THICK):
        if i not in inner:
            inner[i] = len(m.v)
            m.v.append((V[i] - Vn[i] * t).tolist())
        return inner[i]
    for mir, nm, fn, bn, sn, lo, vs in outer:
        fl = not mir
        lb = lambda c, v: lerp(UV_LBODY, ub(c, mir), v)
        for r in range(R - 1):
            for c in range(C - 1):
                B.quad([inn(ids[k]) for k in (nm(r, c), nm(r, c + 1), nm(r + 1, c + 1), nm(r + 1, c))], [lb(c, vb[r]), lb(c + 1, vb[r]), lb(c + 1, vb[r + 1]), lb(c, vb[r + 1])], 1, fl)
        for r in range(K):
            for c in range(NF):
                B.quad([inn(ids[k]) for k in (fn(r, c), fn(r, c + 1), fn(r + 1, c + 1), fn(r + 1, c))], [lb(c, vu[r]), lb(c + 1, vu[r]), lb(c + 1, vu[r + 1]), lb(c, vu[r + 1])], 1, fl)
            for c in range(NB):
                a = NF + NS + c
                B.quad([inn(ids[k]) for k in (bn(r, c), bn(r, c + 1), bn(r + 1, c + 1), bn(r + 1, c))], [lb(a, vu[r]), lb(a + 1, vu[r]), lb(a + 1, vu[r + 1]), lb(a, vu[r + 1])], 1, fl)
        for c in range(KN):
            B.quad([inn(ids[k]) for k in (lo[c], lo[c + 1], nm(0, c + 1), nm(0, c))], [lb(c, 0), lb(c + 1, .03), lb(c + 1, vb[0]), lb(c, vb[0])], 1, fl)
        ns = S.shape[1]
        for r in range(SR):
            for c in range(ns - 1):
                k4 = (sn(r + 1, c), sn(r + 1, c + 1), sn(r, c + 1), sn(r, c))
                B.quad([inn(ids[k]) for k in k4], [lerp(UV_LINE, us(a, mir), v) for a, v in ((c, vs[r + 1]), (c + 1, vs[r + 1]), (c + 1, vs[r]), (c, vs[r]))], 1, fl)
        # ふち: 上の前の端 → 開き → 先 → 切り込み → すその前 → すそ → 割れ目
        e = [fn(r, 0) for r in range(K, -1, -1)] + [nm(r, 0) for r in range(R - 2, -1, -1)] + lo + [sn(r, 0) for r in range(1, SR + 1)]
        e += [sn(SR, c) for c in range(1, ns)] + [sn(r, ns - 1) for r in range(SR - 1, VENT - 2, -1)]
        for i, (a, b) in enumerate(zip(e[:-1], e[1:])):                       # 下衿が返っている高さの厚みは、白い布のまま
            a, b = ids[a], ids[b]
            B.quad([a, b, inn(b), inn(a)], [WHITE if i < K + 3 else GREY] * 4, 1, fl)
        info['edge'] = info.get('edge', {}) | {mir: [ids[k] for k in e]}
        info['cut'] = (K + R, K + R + KN, K + R + KN + SR)                     # ふちの並びの中の、短い先・切り込み・すその前の角の番号
        nk = [fn(K, c) for c in range(0, 7)] + [bn(K, c) for c in range(NB - 6, NB + 1)]
        nk = [k for i, k in enumerate(nk) if i == 0 or ids[k] != ids[nk[i - 1]]]
        for a, b in zip(nk[:-1], nk[1:]):
            a, b = ids[a], ids[b]
            B.quad([a, inn(a), inn(b), b], [WHITE] * 4, 1, fl)
        # 袖ぐりの穴をふさぐ
        ri = [inn(i) for i in info['ring'][mir]]
        q = np.asarray(m.v)[ri]
        N = len(ri)
        c = len(m.v)
        m.v.append(q.mean(0).tolist())
        for i in range(N):
            B.quad([ri[i], ri[(i + 1) % N], c], [PURPLE] * 3, 1, fl)
    info['inner'] = inner
    info['body_n'] = len(m.v)
    lapels(B, F, P)
    flaps(B, F, P)
    m._info, m._ids = info, ids
    m.n = np.zeros((len(m.v), 3))
    sn = m.soft_normals(10, .72)
    m.n[:] = sn
    o = np.ones(len(m.v))
    a, _, M = info['collar']
    o[a:a + 2 * M], o[a + 2 * M:a + 3 * M] = 0, .6                            # 上衿の内側（首に向く面）は、輪郭線を出さない。首の横に、とげのような線が出る
    o[[i for i in info['inner'].values() if m.v[i][2] > 1.285]] = 0                # 首に近い裏の面も同じ
    m.attrs['outline'] = o
    return m


def front_surface(F, P):
    """前身頃の面: (横, 高さ) → 奥行きと向き。衿とポケットを乗せるときに使う。"""
    q = np.concatenate([P[:, :NF + 1].reshape(-1, 3), F[1:].reshape(-1, 3)])

    def f(x, z):
        """まわりの点への、重み付きの平らな面の当てはめ。布の外でも、なめらかに延びる。"""
        dx, dz = q[:, 0] - x, q[:, 2] - z
        r2 = dx ** 2 + dz ** 2
        w = np.exp(-r2 / (2 * max(.0055, np.sqrt(r2.min()) * .7) ** 2))
        A = np.stack([np.ones(len(q)), dx, dz], 1)
        return float(np.linalg.solve((A * w[:, None]).T @ A + np.eye(3) * 1e-12, (A * w[:, None]).T @ q[:, 1])[0])
    return f


def lapels(B, F, P):
    """衿: 前の開きから外へ返る下衿と、首の後ろを回る上衿。先の切り込み（ノッチ）は立ち絵から。"""
    m, info = B.m, B.info
    fy = front_surface(F, P)
    op = lambda z: float(tab(_OPEN, z))

    def on(x, z, h):
        """前身頃の上、面から h だけ浮いた点。"""
        e = .004
        y = fy(x, z)
        n = unit(np.array([(fy(x + e, z) - fy(x - e, z)) / (2 * e), -1.0, (fy(x, z + e) - fy(x, z - e)) / (2 * e)]))
        n = n * (1 if n[1] < 0 else -1)
        return np.array([x, float(y), z]) + n * h
    # 下衿: 前の開きの内側から、ふちを巻いて外へ返る。(高さ, 返り線からの幅)。先の切り込み（ノッチ）の位置は立ち絵から
    LW = [(1.0960, .0), (1.1180, .0070), (1.1450, .0150), (1.1700, .0225), (1.2050, .0340), (1.2400, .0455), (1.2680, .0510)]
    nr_ = 15
    roll = np.array([(z, op(z)) for z in np.linspace(1.0960, 1.3000, nr_)])
    out = spline(np.array([(z, op(z) + w) for z, w in LW]), nr_)
    R0 = (1.3000, op(1.3000))
    NO = (1.2850, .0670)                                                    # ノッチの角
    TIP = (1.2680, .0980)                                                   # 下衿の先
    CT = (1.2975, .0930)                                                    # 上衿の先
    U_ = [0, .14, .30, .47, .64, .82, 1.0]                                  # 返った先の列
    rows, uv = [], []
    for i in range(nr_):
        t = i / (nr_ - 1)
        a, b = roll[i], out[i]
        g = smoothstep(0, .22, t)                                           # 下の端では、布にぴったり重なる
        row = [on(a[1] + .0004, a[0], -.0046 * g - .0004), on(a[1] - .0022 * g, a[0], .0006 + .0016 * g)]          # ふちを巻く所
        for u in U_:
            z, x = a * (1 - u) + b * u
            if t > .76:                                                     # 上の辺: 返り線の上の端 → ノッチ → 先 の折れ線へ寄せる
                e = .50
                top = np.array(R0) * (1 - u / e) + np.array(NO) * (u / e) if u <= e else np.array(NO) * (1 - (u - e) / (1 - e)) + np.array(TIP) * ((u - e) / (1 - e))
                k = smoothstep(.70, 1.0, t)
                z, x = np.array([z, x]) * (1 - k) + top * k
            row.append(on(x - .0016 * g * (1 - u) ** 6, z, .0030 + g * (.0062 * np.exp(-(u / .34) ** 2) + .0014 * np.sin(np.pi * u))))
        rows.append(row)
        uv.append([(t, c) for c in (0, .06, *(.13 + .87 * np.array(U_)))])
    T = np.array(rows)
    nc = T.shape[1]
    for mir in (0, 1):
        r4 = UV_LAPEL[mir]
        U = [[lerp(r4, .06 + .88 * b, .03 + .94 * a) for a, b in row] for row in uv]
        I = B.strip(T, U, 1, mir, flip=False)
        # 厚み: ふちから身頃へ
        ed = [(nr_ - 1, j) for j in range(2, nc)] + [(i, nc - 1) for i in range(nr_ - 2, -1, -1)]
        q = np.array([T[e] for e in ed])
        dn = np.array([on(p[0], p[2], .0004) for p in q])
        V = [I[e] for e in ed]
        b = len(m.v)
        m.v.extend((dn * ([-1, 1, 1] if mir else [1, 1, 1])).tolist())
        for k in range(len(ed) - 1):
            B.quad([V[k], V[k + 1], b + k + 1, b + k], [WHITE] * 4, 1, not mir)
        info['lapel'] = info.get('lapel', {}) | {mir: (int(I[0, 0]), len(m.v))}
    # 上衿。列: 前（ノッチ）→ 肩 → 首の後ろ。行: 内の付け根 → 立ち上がり → 折り山 → 返り → 外のふち → 裏
    n = 17
    t = np.linspace(0, 1, n)
    c_fo = spline(np.array([on(R0[1] - .0008, R0[0], .0092), [.0466, -.0420, 1.3185], [.0480, -.0190, 1.3362], [.0488, .0050, 1.3500], [.0440, .0290, 1.3580], [.0270, .0465, 1.3626], [.0120, .0522, 1.3638], [0, .0530, 1.3640]]), n)
    c_in = spline(np.array([on(R0[1] - .0010, R0[0] - .0010, -.0030), [.0455, -.0340, 1.3110], [.0464, -.0150, 1.3262], [.0466, .0070, 1.3366], [.0405, .0295, 1.3395], [.0245, .0450, 1.3385], [.0110, .0498, 1.3378], [0, .0505, 1.3376]]), n)
    c_ed = spline(np.array([on(CT[1], CT[0], .0062), on(.0918, 1.3090, .0070), on(.0885, 1.3190, .0074), [.0800, .0140, 1.3352], [.0632, .0420, 1.3345], [.0370, .0660, 1.3215], [.0165, .0738, 1.3155], [0, .0750, 1.3145]]), n)
    c_st = (c_in + c_fo) / 2 + unit(((c_in + c_fo) / 2 - [0, .004, 0]) * [1, 1, 0]) * -.0016
    c_in = c_in - np.array([0, 0, .0110]) * smoothstep(.10, .40, t)[:, None]                         # 付け根は身頃の中まで下げる（首の横から、衿の裏がのぞかないように）
    back = smoothstep(.0, .55, t)[:, None]
    puff = unit((c_fo + c_ed) / 2 * [1, 1, 0] - np.array([0, .004, 0])) * (.45 + .55 * back) + np.array([0, 0, .75]) * (1 - .45 * back)
    c_mid, c_lo = c_fo + (c_ed - c_fo) * .36 + puff * .0052, c_fo + (c_ed - c_fo) * .72 + puff * .0032
    fade = np.exp(-(np.arange(n) / 2.2) ** 2)[:, None]                        # 前の端は、返り線の端 → ノッチの角 → 衿の先 の折れ線
    c_mid = c_mid + (on((R0[1] + NO[1]) / 2, (R0[0] + NO[0]) / 2, .0094) - c_mid[0]) * fade
    c_lo = c_lo + (on(NO[1], NO[0], .0074) - c_lo[0]) * fade
    dn = np.array([[0, .0016, -.0016]] * n) * (1 - back) + np.array([0, -.0012, -.0010]) * back
    c_ud = c_ed + dn * 1.0 + unit((np.array([0, .004, 0]) - c_ed) * [1, 1, 0]) * .0024
    c_u2 = (c_mid + c_lo) / 2 - puff * .0055
    C = np.array([c_in, c_st, c_fo, c_mid, c_lo, c_ed, c_ud, c_u2])
    vv = [.0, .14, .30, .52, .76, .93, .95, 1.0]
    full = np.concatenate([C * [-1, 1, 1], C[:, ::-1][:, 1:]], 1)            # 本人の右の前 → 後ろ → 左の前
    M = full.shape[1]
    U = [[lerp(UV_COLLAR, j / (M - 1), 1 - v) for j in range(M)] for v in vv]
    I = B.strip(full, U, 1, flip=False)
    for j in (0, M - 1):                                                     # 前の端の厚み
        q = np.array([full[k, j] for k in (2, 3, 4, 5)])
        sx = np.sign(q[0, 0])
        dn = np.array([on(abs(p[0]), p[2], .0006) * [sx, 1, 1] for p in q])
        b = len(m.v)
        m.v.extend(dn.tolist())
        for k in range(3):
            B.quad([I[2 + k, j], I[3 + k, j], b + k + 1, b + k], [WHITE] * 4, 1, j == 0)
    info['collar'] = (int(I[0, 0]), len(m.v), M)
    info['collar_w'] = np.concatenate([np.tile(np.abs(np.linspace(-1, 1, M)), 8), np.ones(8)])


def plate(B, fn, w, h, nu, nv, box, lift=.0035, mir=False, hang=.0):
    """身頃の面に沿う板（ポケットのふた）。fn(s, t) は面の点と向き。s: 横 0〜1、t: 上 0 → 下 1。"""
    m = B.m
    rows, uv = [], []
    for i in range(nv + 1):
        for_ = []
        for j in range(nu + 1):
            p, n = fn(j / nu, i / nv)
            for_.append(p + n * (lift + hang * i / nv))
        rows.append(for_)
        uv.append([lerp(box, j / nu, 1 - i / nv) for j in range(nu + 1)])
    T = np.array(rows)
    I = B.strip(T, uv, 1, mir, flip=True)
    ed = [(0, j) for j in range(nu + 1)] + [(i, nu) for i in range(1, nv + 1)] + [(nv, j) for j in range(nu - 1, -1, -1)] + [(i, 0) for i in range(nv - 1, -1, -1)]
    b = len(m.v)
    X = np.array([-1 if mir else 1, 1, 1])
    for (i, j) in ed[:-1]:
        p, n = fn(j / nu, i / nv)
        m.v.append(((p + n * .0003) * X).tolist())
    k = len(ed) - 1
    for a in range(k):
        B.quad([I[ed[a]], I[ed[a + 1]], b + (a + 1) % k, b + a], [WHITE] * 4, 1, not mir)
    return I


def button(B, c, n, rad, mir=False, squash=1.0):
    """平たい丸ボタン。c = 中心、n = 外の向き。"""
    m = B.m
    n = unit(np.asarray(n, float))
    e1 = unit(np.cross([0, 0, 1.0], n))
    e2 = np.cross(n, e1)
    t = np.linspace(0, 2 * np.pi, 12, endpoint=False)
    d = (np.cos(t)[:, None] * e1 * squash + np.sin(t)[:, None] * e2)
    X = np.array([-1 if mir else 1, 1, 1])
    b = len(m.v)
    for r_, h in ((1.0, .0002), (1.02, .0016), (.86, .0024)):
        m.v.extend(((c + d * rad * r_ + n * h) * X).tolist())
    m.v.append(((c + n * .0021) * X).tolist())
    for i in range(12):
        j = (i + 1) % 12
        for k in range(2):
            B.quad([b + k * 12 + i, b + k * 12 + j, b + k * 12 + 12 + j, b + k * 12 + 12 + i], [BUTTON] * 4, 1, mir)
        B.quad([b + 24 + i, b + 24 + j, b + 36], [BUTTON] * 3, 1, mir)


def flaps(B, F, P):
    """腰のポケットのふた（左右）、左胸の小さいふた、ボタン。"""
    from math import radians
    fy = front_surface(F, P)

    def side(s, t):
        """腰: 前の方から、わきへ回る。上の辺は後ろが少し高い。"""
        z = 1.0040 - .0385 * t - .0050 * (1 - s)
        a0, a1 = angle_of(.0930, z), radians(9)
        ph = a0 + (a1 - a0) * s
        p = section(z, ph)
        q = section(z, ph, .001)
        return p, unit(q - p + np.array([0, 0, .0002]))

    def chest(s, t):
        x, z = .0790 + .0265 * s + .0016 * t, 1.2395 - .0170 * t - .0030 * s
        e = .003
        y = fy(x, z)
        n = unit(np.array([(fy(x + e, z) - fy(x - e, z)) / (2 * e), -1.0, (fy(x, z + e) - fy(x, z - e)) / (2 * e)]))
        return np.array([x, y, z]), n * (1 if n[1] < 0 else -1)
    for mir in (0, 1):
        I = plate(B, side, 1, 1, 7, 3, UV_FLAP, .0040, bool(mir), .0018)
        B.info['flap'] = B.info.get('flap', []) + [(int(I[0, 0]), len(B.m.v))]
    I = plate(B, chest, 1, 1, 4, 2, UV_CHEST, .0018)
    B.info['flap'].append((int(I[0, 0]), len(B.m.v)))
    # 前の留めボタン（本人の右だけ）
    z = 1.1030
    p = section(z, angle_of(float(tab(_OPEN, z)) + .0105, z))
    q = section(z, angle_of(float(tab(_OPEN, z)) + .0105, z), .001)
    button(B, p, q - p, .0056, True)


SHIRT_N = 48


def shirt():
    """濃い紫のタートルネック。コートの中なので、腕の側は作らず、肩へすぼめる。首は 2 cm ほどの筒で、上のふちを内へ折る。"""
    m = Mesh('ST_Shirt', 'M_ST_Shirt')
    N = SHIRT_N
    ph = np.linspace(0, 2 * np.pi, N, endpoint=False) - np.pi / 2              # 0 列目が後ろ
    c, s = np.cos(ph), np.sin(ph)
    n = 2.25
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    rows, v = [], []
    #        高さ    幅     前      後ろ
    body = [(.960, .1180, -.0935, .0820), (.985, .1130, -.0920, .0780), (1.010, .1060, -.0885, .0720), (1.040, .0980, -.0845, .0660), (1.070, .0930, -.0830, .0620),
            (1.100, .0925, -.0860, .0620), (1.130, .0960, -.0925, .0650), (1.160, .1000, -.0990, .0690), (1.185, .1020, -.1015, .0715), (1.210, .1030, -.0985, .0730),
            (1.235, .1020, -.0905, .0740), (1.258, .0980, -.0785, .0735), (1.278, .0900, -.0650, .0710), (1.294, .0780, -.0530, .0660), (1.306, .0640, -.0440, .0610)]
    for z, w, f, b in body:
        e = .006 * smoothstep(1.18, 1.27, z)
        rows.append(np.stack([w * c * r, .004 - np.where(s > 0, .004 - f, b - .004) * s * r, z - e * np.abs(s) * 0 + 0 * s], -1))
    # 首の筒。前へ少し傾く
    # 二つ折りの衿: 首の筒の上へ、外の 1 枚がかぶさる
    for z, rx, ryf, ryb, yc in ((1.3150, .0505, .0428, .0480, .0080), (1.3215, .0430, .0400, .0428, .0066), (1.3285, .0394, .0390, .0394, .0056), (1.3290, .0418, .0416, .0418, .0052), (1.3305, .0428, .0424, .0428, .0049),
                                (1.3400, .0414, .0412, .0414, .0036), (1.3500, .0398, .0400, .0398, .0019), (1.3610, .0384, .0388, .0384, .0000), (1.3695, .0375, .0379, .0375, -.0012), (1.3735, .0364, .0368, .0364, -.0018)):
        # 衿は、前が低く、横と後ろが高い（立ち絵では、上のふちも折り返しの下のふちも U の字）
        k, f = smoothstep(1.3120, 1.3285, z), np.clip(s, 0, 1) ** 1.5
        zz = z - (.0125 - .0035 * smoothstep(1.3285, 1.3735, z)) * k * f + .0055 * k * np.clip(-s, 0, 1)
        rows.append(np.stack([(rx + .0008 * k) * c, yc - np.where(s > 0, ryf + .0016 * k, ryb) * s, zz], -1))
    t = rows[-1]
    cc = np.array([0, -.0018, 0])
    d = unit((t - cc) * [1, 1, 0])
    for g, up in ((.0012, .0016), (.0034, .0018), (.0050, .0002), (.0056, -.0120)):
        rows.append(t - d * g + [0, 0, up])
    P = np.array(rows)
    # 布のしわ: 首の横へのぼる浅いたるみ、腰の上のたまり
    vz = P[..., 2]
    nr = unit((P - [0, .004, 0]) * [1, 1, 0])
    w = .0016 * np.sin(vz * 150 + 3 * np.cos(ph)[None]) * smoothstep(1.035, 1.0, vz) * smoothstep(.958, .975, vz)
    P = P + nr * w[..., None]
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[:, N // 2], axis=0), axis=1))]
    v = .006 + .988 * L / L[-1]
    uv = np.stack([np.stack([.004 + .992 * np.linspace(0, 1, N + 1), np.full(N + 1, a)], 1) for a in v])
    m.grid(P, uv, close_u=True)
    i = 3 * N + 5
    if np.dot(m.normals()[i], np.asarray(m.v)[i] * [1, 1, 0]) < 0:
        m.f, m.uv = [f[::-1] for f in m.f], [u[::-1] for u in m.uv]
    m.attrs['outline'] = np.ones(len(m.v))
    m._L, m._v = L, v
    return m


def coat_parts():
    return dict(ST_Coat=coat(), ST_Shirt=shirt())
