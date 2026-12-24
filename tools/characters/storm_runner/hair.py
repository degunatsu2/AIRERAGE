"""髪: 頭に沿う土台（結び目へ引いた髪）、前髪と横の板、はね、ポニーテール。

前の髪は、頭の上の分け目（RIDGE）から前へ流れる、大きく平らな板の並び。房の輪郭は立ち絵の画素で読み、奥行きは頭に沿う面（surf）で決める。
分け目より後ろは、結び目へ引いた髪。耳は出す（動画の真横と、ポニーテールのゲームのキャラクターに共通の作り。docs/26 の 2.6）。
板はどれも閉じた形で、先は細くとがる。
"""
import numpy as np
from srkit import *
import head as H

# 髪の外側の面（高さごとの半分の幅、いちばん広い奥行き、前、後ろ）
_HW = [(1.355, .040), (1.370, .066), (1.390, .086), (1.410, .0975), (1.440, .1045), (1.470, .1065), (1.500, .1040), (1.530, .0965),
       (1.552, .0870), (1.566, .0780), (1.579, .0660), (1.589, .0510), (1.5945, .0370), (1.5985, .0030)]
_HM = [(1.355, .010), (1.45, .000), (1.5985, .000)]
_HF = [(1.355, -.095), (1.400, -.1080), (1.415, -.1130), (1.430, -.1190), (1.455, -.1290), (1.482, -.1350), (1.510, -.1320), (1.530, -.1230),
       (1.552, -.1080), (1.571, -.0850), (1.587, -.0520), (1.595, -.0260), (1.5985, -.0030)]
_HB = [(1.355, .035), (1.370, .052), (1.382, .068), (1.400, .0925), (1.420, .1070), (1.4416, .1150), (1.482, .1180), (1.520, .1100), (1.550, .0950),
       (1.572, .0740), (1.587, .0480), (1.595, .0240), (1.5985, .0030)]


def tab(t, z):
    a = np.array(t)
    return pchip(a[:, 0], a[:, 1], z)


def shell_front(x, z):
    """前髪の面の奥行き。幅の外では横の面の奥行きに落ち着く。"""
    x, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(z, float))
    zz = np.clip(z, 1.355, 1.5984)
    w, ym, yf = tab(_HW, zz), tab(_HM, zz), tab(_HF, zz)
    e = 2.15
    return ym - (ym - yf) * np.maximum(1 - np.minimum(np.abs(x / w), 1) ** e, 0) ** (1 / e)


def shell_field(p):
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    zz = np.clip(z, 1.355, 1.5984)
    w, ym, yf, yb = tab(_HW, zz), tab(_HM, zz), tab(_HF, zz), tab(_HB, zz)
    d = np.where(y < ym, ym - yf, yb - ym)
    r = np.sqrt((x / w) ** 2 + ((y - ym) / np.maximum(d, 1e-4)) ** 2)
    out = np.maximum(1.355 - z, z - 1.5984)
    return np.where(out > 0, 1 + out * 100, r)


HC = np.array([0.0, .004, 1.468])


def shell_hit(d, f=shell_field, c=HC):
    d = unit(d)
    lo, hi = np.full(d.shape[:-1], .01), np.full(d.shape[:-1], .24)
    for _ in range(32):
        m = (lo + hi) / 2
        ins = f(c + d * m[..., None]) < 1
        lo, hi = np.where(ins, m, lo), np.where(ins, hi, m)
    return c + d * lo[..., None]


def on_shell(px, py, off=0.0):
    """立ち絵の画素を、髪の面（手前へ off メートル浮かせる）の上の点にする。"""
    px, py = np.broadcast_arrays(np.asarray(px, float), np.asarray(py, float))
    y = np.full(px.shape, -.1)
    for _ in range(14):
        p = from_px(px, py, y)
        y = .5 * y + .5 * (shell_front(p[..., 0], p[..., 2]) - off)
    return from_px(px, py, y)


# ---------- 頭に沿う面 ----------

ROUND = 2.08                                    # 面の丸み（2 で楕円、大きいほど角ばる）


def surf(th, z, off=0.0):
    """髪の外側の面の点。th は頭の軸のまわりの角度（度。0 = 正面、+ = 本人の左、180 = 真後ろ）、off は面から外への浮き。"""
    th, z, off = np.broadcast_arrays(np.asarray(th, float), np.asarray(z, float), np.asarray(off, float))

    def at_(a, h):
        q = np.clip(h, 1.355, 1.5975)
        w, ym, yf, yb = tab(_HW, q), tab(_HM, q), tab(_HF, q), tab(_HB, q)
        sn, cs = np.sin(np.radians(a)), np.cos(np.radians(a))
        d = np.where(cs >= 0, ym - yf, yb - ym)
        r = ((np.abs(sn) / w) ** ROUND + (np.abs(cs) / d) ** ROUND) ** (-1 / ROUND)
        return np.stack([r * sn, ym - r * cs, h], -1)
    p = at_(th, z)
    if np.any(off != 0):
        e = .0015
        n = np.cross(at_(th + 1.0, z) - at_(th - 1.0, z), at_(th, np.minimum(z + e, 1.5975)) - at_(th, z - e))
        p = p + unit(n) * off[..., None]
    return p


def param(p):
    """点 → (th, z)。"""
    p = np.asarray(p, float)
    return np.degrees(np.arctan2(p[..., 0], tab(_HM, np.clip(p[..., 2], 1.355, 1.5984)) - p[..., 1])), p[..., 2]


# 分け目から後ろへ下がる、前の髪と後ろへ引いた髪の境（角度 → 高さ）。立ち絵の頭の上の弧と、動画の真横の段差から読んだ
RIDGE = [(0, 1.5660), (9, 1.5735), (20, 1.5715), (33, 1.5590), (43, 1.5420), (54, 1.5220), (68, 1.5030), (82, 1.4860)]


def ridge(th):
    return pchip([q[0] for q in RIDGE], [q[1] for q in RIDGE], np.abs(np.asarray(th, float)))


def place(q, off):
    """輪郭の点の書き方: (角度, 高さ) は頭に沿う面の上、(x, py) は立ち絵の画素、(x, y, z) はそのままの位置。"""
    if len(q) == 3:
        return np.asarray(q, float)
    return on_shell(np.array([q[0]], float), np.array([q[1]], float), off)[0] if q[1] > 3 else surf(q[0], q[1], off)


def clear_face(G, gap=.0075):
    """顔の面より奥に入る所を、面から gap だけ手前へ出す（流れに沿ってならし、折れ目を作らない）。"""
    x, y, z = G[..., 0], G[..., 1], G[..., 2]
    near = (1 - smoothstep(.070, .080, np.abs(x))) * smoothstep(1.330, 1.345, z) * (y < -.030)
    push = np.maximum(y - (H.front_y(np.clip(x, -.078, .078), z) - gap), 0) * near
    for _ in range(6):
        push = np.maximum(push, np.vstack([push[:1], (push[:-2] + 2 * push[1:-1] + push[2:]) / 4, push[-1:]]))
    G = G.copy()
    G[..., 1] -= push
    return G


def panel(L, R, thick=.0036, off=(.003,), n=18, cols=4, uv=(0, 0, 1, 1), tag=0.0, hug=(.55, .95), sink=.0085, rise=.13, even=.94, tilt=0.0, blunt=.62):
    """左右のふちの線 L・R の間を張る、薄い板の房。真ん中がわずかに手前へふくらみ、ふちは薄い。付け根は後ろの髪へ沈む。

    hug = (始め, 終わり): 長さの割合。始めまでは面が頭の丸みに沿い、終わりから先は、ふちからふちへまっすぐ張る（顔や首の前へ垂れる所）。
    """
    of = lambda t: np.interp(t, np.linspace(0, 1, len(off)), off)
    ctl = lambda e: np.array([place(p, of(i / (len(e) - 1))) for i, p in enumerate(e)])
    a, b = spline(ctl(L), 200), spline(ctl(R), 200)
    t = np.linspace(0, 1, n) ** even
    a, b = at(a, t), at(b, t)
    s = np.linspace(0, 1, cols + 1)
    G = a[:, None] * (1 - s[None, :, None]) + b[:, None] * s[None, :, None]
    th, z = param(G)
    g = 1 - smoothstep(hug[0], hug[1], t)
    sk = sink * (1 - smoothstep(0, rise, t)) ** 1.5
    S = surf(th, np.minimum(z, 1.5965), of(t)[:, None] - sk[:, None] + tilt * (s[None] - .5))
    G = G * (1 - g[:, None, None]) + S * g[:, None, None]
    G = clear_face(G)
    a, b = G[:, 0], G[:, -1]
    w = np.linalg.norm(b - a, axis=1)
    N = unit(np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0)))
    out = np.array([0, .002, 1.455])
    N *= np.where((N * (G - out)).sum(-1, keepdims=True) < 0, -1, 1)
    N[-1] = N[-2]
    k = np.clip(1 - (np.clip(t - blunt, 0, 1) / (1 - blunt)) ** 1.6 * .85, .12, 1)
    T = np.minimum((np.interp(t, np.linspace(0, 1, len(thick)), thick) if np.ndim(thick) else thick) * k, w * .30)[:, None]
    f = 1 - np.abs(2 * s - 1) ** 2.2
    F, K = G + N * (T * f)[..., None], G - N * (T * f * .45)[..., None]
    m = Mesh('panel', 'M_SR_Hair')
    ring = np.concatenate([F, K[:, 1:-1][:, ::-1]], 1)
    kk = ring.shape[1]
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff((a + b) / 2, axis=0), axis=1))]
    length, run = float(run[-1]), run / run[-1]
    u0, v0, u1, v1 = uv
    us = u0 + (u1 - u0) * np.r_[s, s[1:-1][::-1], s[0]]
    vs = v1 + (v0 - v1) * run
    U = np.stack(np.broadcast_arrays(us[None], vs[:, None]), -1)
    flip = (np.cross(F[2, 1] - F[1, 1], F[1, 2] - F[1, 1]) * N[1, 1]).sum() < 0
    base = m.grid(ring[:-1], U[:-1], close_u=True, flip=flip)
    tip = len(m.v)
    m.v.append(((a[-1] + b[-1]) / 2).tolist())
    r = base + (n - 2) * kk
    for j in range(kk):
        f_, u_ = [r + j, tip, r + (j + 1) % kk], [tuple(U[n - 2, j]), ((us[j] + us[j + 1]) / 2, float(vs[-1])), tuple(U[n - 2, j + 1])]
        m.f.append(f_[::-1] if flip else f_), m.uv.append(u_[::-1] if flip else u_), m.m.append(0)
    for j in range(cols):                                            # 付け根のふた（表と裏の同じ列をつなぐ四角）
        back = lambda i: 0 if i == 0 else cols if i == cols else kk - i
        f_ = []
        for i in (j, j + 1, back(j + 1), back(j)):
            if i not in f_:
                f_.append(i)
        if len(f_) >= 3:
            f_ = f_ if flip else f_[::-1]
            m.f.append([base + i for i in f_]), m.uv.append([tuple(U[0, i]) for i in f_]), m.m.append(0)
    m.attrs['t'] = np.r_[np.repeat(run[:-1], kk), 1.0]
    m.attrs['layer'] = np.full(len(m.v), float(tag))
    m.attrs['outline'] = np.r_[np.repeat(np.clip(w[:-1] / .010, .35, 1), kk), .3]
    m.sheet = dict(P=F, t=run, w=w, uv=uv, length=length)
    return m


# 断面（幅の位置 s、手前へのふくらみ h）。ポニーテールの束
SEC = [(0.0, 0.0), (.07, .52), (.30, .92), (.60, 1.0), (.93, .46), (1.0, 0.0), (.72, -.30), (.28, -.30)]
SEC_THICK = [(0.0, 0.0), (.05, .42), (.26, .86), (.58, 1.0), (.90, .52), (1.0, 0.0), (.93, -.44), (.62, -.84), (.30, -.76), (.07, -.38)]


def sweep(a, b, thick, uv_rect, front=None, sec=SEC, root_close=True, tag=0.0, taper_u=False):
    """左のふち a と右のふち b（同じ点数）の間を、断面 sec で張る。先端は 1 点に閉じる。"""
    n = len(a)
    a, b = np.asarray(a, float), np.asarray(b, float)
    mid = (a + b) / 2
    t = unit(np.gradient(mid, axis=0))
    ac = b - a
    w = np.linalg.norm(ac, axis=1, keepdims=True)
    ac = ac / np.maximum(w, 1e-9)
    good = w[:, 0] > 2e-4
    last = np.nonzero(good)[0].max()
    ac[last + 1:] = ac[last]
    nr = unit(np.cross(t, ac))
    if front is None:
        front = np.array([0, -1.0, 0])
    if (nr * front).sum() < 0:
        nr = -nr
    for i in range(1, n):                       # 途中で表裏が入れ替わらないように
        if np.dot(nr[i], nr[i - 1]) < 0:
            nr[i] = -nr[i]
    q = np.linspace(0, 1, n)
    th = np.asarray(thick, float) if np.ndim(thick) else thick * (1 - .72 * smoothstep(.50, 1, q))
    th = np.minimum(th, w[:, 0] * .55)[:, None]
    s = np.array([q[0] for q in sec])[None, :, None]
    h = np.array([q[1] for q in sec])[None, :, None]
    P = a[:, None] + (ac * w)[:, None] * s + nr[:, None] * th[:, None] * h
    m = Mesh('clump', 'M_SR_Hair')
    k = len(sec)
    u0, v0, u1, v1 = uv_rect
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))]
    L /= L[-1]
    su = np.array([q[0] for q in sec])
    us = u0 + (u1 - u0) * su
    vs = v1 + (v0 - v1) * L
    ring = np.array([[(us[j], vs[i]) for j in range(k)] for i in range(n)])
    rows = P[:-1]
    flip = np.dot(np.cross(P[1, 1] - P[0, 1], P[0, 2] - P[0, 1]), nr[0]) < 0
    base = m.grid(rows, np.concatenate([ring[:-1], ring[:-1, :1]], 1), close_u=True, flip=flip)
    # 先端
    tip = len(m.v)
    m.v.append(mid[-1].tolist())
    r = base + (n - 2) * k
    for j in range(k):
        j2 = (j + 1) % k
        q = [r + j, tip, r + j2]
        uq = [tuple(ring[n - 2, j]), (float((us[j] + us[j2]) / 2), float(vs[-1])), tuple(ring[n - 2, j2])]
        m.f.append(q[::-1] if flip else q)
        m.uv.append(uq[::-1] if flip else uq)
        m.m.append(0)
    if root_close:
        h2 = k // 2
        for q in range(h2 - 1):
            f = [q, q + 1, k - 1 - q - 1, k - 1 - q] if q else [0, 1, k - 1]
            f = [i for n_, i in enumerate(f) if i not in f[:n_]]
            f = f if flip else f[::-1]
            if len(f) >= 3:
                m.f.append([base + i for i in f])
                m.uv.append([tuple(ring[0, i]) for i in f])
                m.m.append(0)
    m.attrs['t'] = np.r_[np.repeat(L[:-1], k), 1.0]
    m.attrs['layer'] = np.full(len(m.v), tag)
    m.attrs['outline'] = np.r_[np.repeat(np.clip(w[:-1, 0] / .010, .35, 1), k), .3]
    c = np.linspace(0, 1, 5)[None, :, None]
    m.sheet = dict(P=a[:, None] * (1 - c) + b[:, None] * c, t=L, w=w[:, 0], uv=uv_rect, length=float(np.linalg.norm(np.diff(mid, axis=0), axis=1).sum()))
    return m


def tube(c, w, th, face, n=16, uv=(0, 0, 1, 1), sec=SEC, twist=0.0, tag=0.0):
    """3D の中心線 c に沿う房。w 幅・th 厚み（根元→先の列）、face は房の表が向く方向。"""
    c = spline(c, n)
    t = unit(np.gradient(c, axis=0))
    q = np.linspace(0, 1, n)
    f = np.asarray(face, float)
    f = np.broadcast_to(f, (n, 3)) if f.ndim == 1 else np.stack([np.interp(q, np.linspace(0, 1, len(f)), f[:, k]) for k in range(3)], 1)
    nr = unit(f - t * (f * t).sum(1, keepdims=True))
    ac = np.cross(t, nr)
    a = np.asarray(twist, float)
    a = np.interp(q, np.linspace(0, 1, np.size(a)), np.atleast_1d(a))[:, None]
    ac, nr = ac * np.cos(a) + nr * np.sin(a), nr * np.cos(a) - ac * np.sin(a)
    ww = np.interp(q, np.linspace(0, 1, len(w)), w)[:, None] / 2
    ww[-1] = 0
    tt = np.interp(q, np.linspace(0, 1, len(th)), th)
    m = sweep(c - ac * ww, c + ac * ww, tt, uv, nr.mean(0), sec, tag=tag)
    return m


# ---------- 前髪と横の房（立ち絵の画素） ----------

TIE = np.array([0.0, .0830, 1.5690])

# 前の髪。L・R は、正面から見た左右のふち。どの房も分け目の真ん中から始まり、立ち絵の輪郭へつながる。
# いちばん外の板の後ろのふちは、分け目の線（RIDGE）に沿って下がり、後ろへ引いた髪との境の線になる
BANGS = [
    # 絵の左: 顔の横を包む大きな板（頬の横へとがって落ちる）
    dict(L=[(-10, 1.5720), (-21, 1.5710), (-34, 1.5575), (-43, 1.5390), (-49, 1.5180), (-53, 1.4950), (-56, 1.4710), (-58, 1.4470), (-57.5, 1.4240), (-52, 1.4030), (-40, 1.3870), (578, 299)],
         R=[(-7, 1.5700), (-12, 1.5520), (592, 118), (580, 146), (565, 178), (555, 208), (551, 236), (554, 260), (563, 281), (578, 299)], off=(.0045, .006, .006, .005, .005), n=26, cols=6, hug=(.50, .85)),
    # 絵の左: 額を横切る細い房
    dict(L=[(-8, 1.5710), (-14, 1.5480), (585, 130), (572, 157), (565, 185), (562, 210), (564, 233)], R=[(-5, 1.5690), (-9, 1.5480), (602, 132), (593, 158), (582, 182), (573, 206), (564, 233)],
         off=(.003, .0045, .004, .003), thick=.0026, n=18, cols=3),
    # 真ん中: 先が 3 つに分かれる
    dict(L=[(-6, 1.5690), (-10, 1.5480), (600, 130), (595, 160), (598, 192), (607, 224), (624, 250)], R=[(-1, 1.5660), (-1, 1.5480), (618, 130), (616, 160), (612, 192), (614, 224), (624, 250)], off=(.0035, .005, .005, .004), n=20),
    dict(L=[(-3, 1.5670), (-4, 1.5480), (615, 130), (611, 165), (609, 198), (619, 224), (630, 243), (625, 261)], R=[(3, 1.5670), (5, 1.5480), (642, 130), (646, 165), (647, 200), (645, 226), (638, 247), (625, 261)], off=(.005, .0075, .0085, .007), n=22, cols=5),
    dict(L=[(1, 1.5660), (1, 1.5480), (632, 130), (632, 165), (636, 198), (640, 226), (647, 250), (661, 266)], R=[(6, 1.5690), (11, 1.5480), (656, 130), (660, 162), (657, 197), (650, 226), (652, 249), (661, 266)], off=(.004, .0055, .006, .005), n=20),
    # 真ん中から斜めに横切る 1 本
    dict(L=[(622, 140), (629, 172), (638, 199), (649, 217), (662, 230)], R=[(626, 139), (633.5, 171), (642.5, 197), (652.5, 215), (662, 230)], off=(.009, .0115, .0115, .010), thick=.0018, n=12, cols=2, sink=.006, rise=.3),
    # 絵の右: 目の上に落ちる細い房
    dict(L=[(5, 1.5690), (9, 1.5480), (648, 130), (656, 157), (670, 185), (683, 211), (691, 232)], R=[(8, 1.5710), (17, 1.5480), (674, 128), (683, 157), (690, 184), (694, 208), (691, 232)], off=(.003, .0045, .0045, .003), thick=.003, n=18, cols=3),
    # 絵の右: 顔の横を包む大きな板。先が 2 つに分かれる
    dict(L=[(9, 1.5715), (20, 1.5660), (29, 1.5545), (34.5, 1.5380), (37, 1.5180), (38.5, 1.4960), (40.5, 1.4720), (43, 1.4480), (45.5, 1.4260), (47, 1.4080), (47, 1.3950)],
         R=[(12, 1.5735), (24, 1.5695), (35, 1.5555), (44, 1.5370), (50.5, 1.5160), (55, 1.4930), (57.5, 1.4690), (59, 1.4450), (58.5, 1.4230), (54, 1.4050), (47, 1.3950)],
         off=(.0025, .0035, .004, .003, .003), n=24, cols=4, hug=(.50, .85)),
    dict(L=[(7, 1.5700), (13, 1.5520), (668, 118), (679, 148), (691, 178), (703, 205), (713, 228), (719, 252), (714, 276), (699, 295)],
         R=[(10, 1.5725), (21, 1.5690), (30, 1.5560), (35.5, 1.5380), (38.5, 1.5180), (41, 1.4960), (43.5, 1.4730), (46, 1.4500), (47, 1.4290), (45, 1.4100), (38, 1.3930), (699, 295)],
         off=(.0045, .006, .0065, .0055, .005), n=26, cols=5, hug=(.50, .85)),
]


def mirror(e):
    """本人の左の輪郭を、右の輪郭へ。"""
    return [(-q[0],) + tuple(q[1:]) if len(q) == 3 or q[1] < 3 else (2 * H.FACE_PX - q[0], q[1]) for q in e]


def side_locks(k=1.0, bend=0.0):
    """耳の前の房（本人の左）。後ろのふちは分け目の線（RIDGE）をなぞって耳の前で止め、外へは広げない。k は長さ、bend は毛先の前への曲がり。"""
    z = lambda h: 1.400 + (h - 1.400) * k if h < 1.400 else h
    f = lambda x, y, h: (x, y - bend * max(1.400 - h, 0) / .10, z(h))
    return [
        # もみあげ: 分け目から、前の板の下を通って耳の前へまっすぐ下り、あごの下で細くとがる。先は、立てた襟の内側の前に収める（襟をまたがない）
        dict(L=[(9, 1.5715), (24, 1.5640), (37, 1.5420), (47, 1.5060), f(.0870, -.0670, 1.4640), f(.0808, -.0665, 1.4280), f(.0768, -.0655, 1.3920), f(.0745, -.0640, 1.3580), f(.0732, -.0635, 1.3310), f(.0722, -.0645, 1.3070)],
             R=[(12, 1.5735), (28, 1.5650), (45, 1.5380), (62, 1.5110), (74, 1.4890), f(.1010, -.0190, 1.4600), f(.0985, -.0165, 1.4270), f(.0938, -.0200, 1.3930), f(.0868, -.0310, 1.3600), f(.0790, -.0500, 1.3330), f(.0722, -.0645, 1.3070)],
             off=(.0012, .0016, .0022, .003), thick=(.0006, .0008, .0012, .0022, .0040, .0042, .0042, .0042), n=28, cols=5, hug=(.40, .58)),
        # もみあげの後ろの短い先（耳の上の前で終わる）
        dict(L=[(44, 1.5270), (60, 1.4980), f(.0985, -.0330, 1.4620), f(.0972, -.0250, 1.4350), f(.0940, -.0195, 1.4080), f(.0890, -.0170, 1.3780)],
             R=[(48, 1.5220), (66, 1.4920), f(.1018, -.0205, 1.4640), f(.1018, -.0105, 1.4400), f(.0985, -.0090, 1.4150), f(.0890, -.0170, 1.3780)],
             off=(-.0020, -.0008, .0004, .001), thick=.0026, n=20, cols=3, hug=(.22, .42)),
        # 頬の板ともみあげの間から落ちる 1 本
        dict(L=[(48, 1.5060), f(.0895, -.0640, 1.4660), f(.0825, -.0680, 1.4260), f(.0772, -.0695, 1.3900), f(.0722, -.0715, 1.3580)],
             R=[(52, 1.5030), f(.0915, -.0590, 1.4660), f(.0845, -.0630, 1.4260), f(.0785, -.0660, 1.3900), f(.0722, -.0715, 1.3580)],
             off=(.001, .003, .005), thick=.0018, n=14, cols=2, hug=(.1, .3), sink=.006),
    ]


FLICKS = [
    # 分け目の線をなぞって後ろへ流れ、頭の横から外へはねる毛先（本人の左、右）
    dict(L=[(9, 1.5725), (20, 1.5735), (33, 1.5615), (45, 1.5410), (.0905, -.0610, 1.5260), (.1030, -.0385, 1.5080), (.1145, -.0165, 1.4950), (.1260, .0010, 1.4865), (.1370, .0130, 1.4840)],
         R=[(8, 1.5705), (17, 1.5680), (28, 1.5525), (38, 1.5310), (.0890, -.0690, 1.5130), (.1020, -.0465, 1.4960), (.1130, -.0215, 1.4840), (.1250, -.0010, 1.4800), (.1370, .0130, 1.4840)], off=(.0060, .0075, .0075), thick=.0028, n=26, cols=3, hug=(.42, .62)),
    dict(L=mirror([(8, 1.5720), (19, 1.5735), (32, 1.5625), (.0850, -.0660, 1.5440), (.1005, -.0405, 1.5315), (.1145, -.0185, 1.5230), (.1270, -.0045, 1.5190), (.1390, .0035, 1.5215)]),
         R=mirror([(6, 1.5700), (15, 1.5665), (26, 1.5530), (.0820, -.0760, 1.5310), (.0985, -.0510, 1.5165), (.1125, -.0255, 1.5085), (.1265, -.0060, 1.5100), (.1390, .0035, 1.5215)]), off=(.0060, .0085, .0085), thick=.0028, n=26, cols=3, hug=(.36, .56)),
]
SIDES = side_locks(1.0, .0) + [dict(q, L=mirror(q['L']), R=mirror(q['R'])) for q in side_locks(1.07, .006)] + FLICKS


# ---------- 土台 ----------

HAIRLINE = [(0.0, (0, -.098, 1.512)), (.10, (.034, -.094, 1.505)), (.20, (.064, -.074, 1.482)), (.29, (.0835, -.045, 1.455)), (.36, (.0925, -.016, 1.438)),
            (.44, (.0985, .0105, 1.4420)), (.52, (.0950, .0265, 1.4210)), (.60, (.0845, .0300, 1.3950)), (.70, (.0650, .0360, 1.3755)), (.82, (.0360, .0420, 1.3640)), (1.0, (0, .0440, 1.3600))]


def cap_field(p):
    """土台の面。前は前髪の下になるので薄く、横と後ろは髪の外側の面。"""
    r = shell_field(p)
    f = smoothstep(-.050, -.105, p[..., 1]) * smoothstep(1.572, 1.535, p[..., 2])
    return r * (1 + .135 * f)


CUTS = [-.925, -.765, -.62, -.505, -.40, -.285, -.14, .03, .155, .27, .365, .49, .60, .735, .885]       # 土台の房の境（0 = 前の真ん中、±1 = 襟足の真ん中）


def hair_base():
    N, R = 120, 18
    a = np.linspace(-1, 1, N, endpoint=False) + 1 / N * 0
    hl = np.array([q[1] for q in HAIRLINE])
    s = np.abs(a)
    P0 = np.stack([pchip([q[0] for q in HAIRLINE], hl[:, k], s) for k in range(3)], 1)
    P0[:, 0] *= np.sign(a)
    d0 = unit(P0 - HC)
    dT = unit(TIE - HC)
    rng = np.random.default_rng(7)
    # 房の分け目: まわりの角度ごとの盛り上がり
    cuts = np.r_[CUTS[-1] - 2, CUTS, CUTS[0] + 2]
    i = np.searchsorted(cuts, a, side='right') - 1
    q = (a - cuts[i]) / (cuts[i + 1] - cuts[i])
    hump = np.sqrt(np.clip(1 - (2 * q - 1) ** 2, 0, 1))
    amp = rng.uniform(.7, 1.25, len(CUTS))[(i - 1) % len(CUTS)]
    rows, uvs = [], []
    T = np.linspace(0, 1, R) ** .92
    for k, t in enumerate(T):
        w = t * .955
        om = np.arccos(np.clip((d0 * dT).sum(1), -1, 1))
        d = (np.sin((1 - w) * om)[:, None] * d0 + np.sin(w * om)[:, None] * dT) / np.maximum(np.sin(om), 1e-6)[:, None]
        p = shell_hit(d, cap_field)
        nrm = unit(p - HC)
        env = smoothstep(0, .16, t) * (1 - .55 * smoothstep(.8, 1, t))
        p = p + nrm * ((hump - .72) * .0020 * amp * env)[:, None]
        if t < .14:                                   # 生え際は頭の皮膚へ沈む
            sk = H.hit(p - H.C)
            g = (1 - t / .14) ** 1.6 * .92
            p = p * (1 - g) + (sk + unit(p - H.C) * .0012) * g
        rows.append(p)
        uvs.append(np.full(N, 1 - t))
    rows = np.array(rows)
    m = Mesh('SR_Hair_Base', 'M_SR_Hair')
    U = np.concatenate([(a + 1) / 2, [1.0]])
    uv = np.stack([np.stack([.005 + U * .49, np.full(N + 1, .005 + .33 * (1 - t))], 1) for t in T])
    m.grid(rows, uv, close_u=True, flip=False)
    m.attrs['t'] = np.repeat(T, N)
    wide = np.linalg.norm(np.diff(np.concatenate([rows, rows[:, :1]], 1), axis=1), axis=2).sum(1)
    sheet = dict(P=np.concatenate([rows, rows[:, :1]], 1), t=T, w=wide, uv=(.005, .005, .495, .335), length=.215)
    m.attrs['layer'] = np.zeros(R * N)
    m.attrs['outline'] = np.repeat(np.where(T < .1, .5, 1), N)
    # 結び目の中をふさぐ
    ring = np.arange((R - 1) * N, R * N)
    c = len(m.v)
    m.v.append((rows[-1].mean(0) + unit(TIE - HC) * .004).tolist())
    for j in range(N):
        m.f.append([int(ring[j]), int(ring[(j + 1) % N]), c])
        m.uv.append([(.25, .34)] * 3)
        m.m.append(0)
    for k in ('t', 'layer', 'outline'):
        m.attrs[k] = np.r_[m.attrs[k], 1.0]
    if np.dot(m.normals()[N * 8 + 5], np.asarray(m.v)[N * 8 + 5] - HC) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    # 襟足のとがった毛先
    s_ = Mesh('nape', 'M_SR_Hair')
    rng = np.random.default_rng(3)
    for x in np.linspace(-.060, .060, 13):
        x = x + rng.uniform(-.003, .003)
        ln, dx, w = rng.uniform(.0045, .0150), rng.uniform(-.005, .005), rng.uniform(.0190, .0300)
        k = np.interp(abs(x), hl[::-1, 0][:5], np.array([q[0] for q in HAIRLINE])[::-1][:5])
        p0 = np.array([pchip([q[0] for q in HAIRLINE], hl[:, j], k) for j in range(3)])
        p0[0] = x
        up = shell_hit(unit(np.array([x * .95, p0[1] + .03, p0[2] + .030]) - HC), cap_field)
        tip = np.array([x + dx, p0[1] + .003 + .15 * ln, p0[2] - ln])
        out = unit(np.array([x * 1.2, .05, .0]))
        s_.join(tube([up - out * .013, p0 + out * .0004, tip], [w * .35, w, 0], [.0010, .0018, .0008], out, 8, (.52, .02, .56, .33)))
    m.join(s_)
    m.sheet = sheet
    return m


# ---------- ポニーテール ----------

# 中心線（立ち絵の横の位置と、動画の横からの奥行き）
PONY_C = np.array([(0.000, .0830, 1.5690), (.004, .1010, 1.5960), (.018, .1220, 1.6130), (.044, .1420, 1.6060), (.078, .1580, 1.5760), (.108, .1720, 1.5300),
                   (.135, .1850, 1.4760), (.165, .1990, 1.4200), (.196, .2130, 1.3680), (.222, .2280, 1.3160)])

# 房ごと: 立ち絵で読んだ内側のふち I と外側のふち O（根元は結び目。頭の後ろに隠れる）。奥行きは、動画の真横の絵で読んだ
# side = (いちばん高い所の奥行き, [(高さ、None は先端, 奥行き, 内外の奥行きの差)])。結び目のふくらみだけは y = [(進み, 奥行き, 差)]
PONY = [
    # 先の曲がる大きな束
    dict(I=[(645, 107), (655, 72), (675, 56), (700, 66), (724, 90), (745, 125), (758, 162), (766, 200), (776, 240), (795, 283), (822, 320), (848, 352), (866, 380), (877, 405), (880, 428), (877, 448), (868, 464), (856, 473), (845, 476)],
         O=[(625, 107), (640, 60), (668, 36), (700, 42), (728, 72), (752, 110), (775, 148), (792, 185), (803, 222), (817, 258), (838, 292), (862, 325), (886, 360), (903, 393), (911, 420), (908, 443), (895, 461), (876, 474), (858, 481), (845, 476)],
         side=(.100, [(1.60, .128, .008), (1.55, .158, .016), (1.50, .182, .022), (1.45, .202, .024), (1.40, .222, .022), (1.33, .246, .016), (1.27, .258, .010), (None, .230, .000)]), thick=.024, n=34),
    # 右の外側
    dict(I=[(642, 107), (652, 62), (672, 40), (700, 48), (728, 76), (752, 112), (776, 150), (795, 188), (808, 226), (824, 262), (846, 300), (870, 338), (890, 370), (904, 400), (913, 425), (917, 444), (914, 457), (907, 464)],
         O=[(628, 107), (640, 48), (668, 29), (702, 38), (734, 74), (759, 115), (786, 151), (803, 188), (816, 224), (833, 260), (856, 296), (878, 335), (900, 364), (914, 388), (923, 412), (927, 435), (922, 455), (907, 464)],
         side=(.106, [(1.60, .142, .010), (1.55, .178, .016), (1.50, .200, .018), (1.45, .222, .018), (1.40, .246, .016), (1.33, .284, .012), (1.27, .308, .006), (None, .296, .000)]), thick=.020, n=34),
    # 右へ流れて下へ巻く束
    dict(I=[(642, 107), (652, 68), (676, 50), (704, 60), (730, 90), (752, 128), (768, 165), (782, 204), (794, 242), (811, 276), (835, 302), (862, 318), (890, 328), (912, 340), (927, 355), (932, 370), (929, 382), (920, 391)],
         O=[(628, 107), (642, 54), (672, 33), (704, 42), (732, 74), (756, 113), (780, 150), (797, 186), (808, 226), (822, 258), (845, 285), (872, 301), (898, 314), (918, 326), (934, 342), (943, 360), (942, 377), (920, 391)],
         side=(.103, [(1.60, .136, .008), (1.55, .170, .014), (1.50, .196, .016), (1.45, .218, .016), (1.40, .254, .014), (1.35, .300, .008), (None, .296, .000)]), thick=.018, n=34),
    # 右へ跳ね上がる束
    dict(I=[(642, 107), (654, 64), (678, 46), (706, 56), (732, 86), (755, 124), (772, 162), (786, 202), (798, 240), (814, 272), (838, 296), (866, 308), (892, 315), (912, 317), (930, 313), (941, 305), (949, 297)],
         O=[(628, 107), (642, 50), (672, 31), (704, 40), (733, 74), (758, 114), (783, 151), (799, 190), (809, 226), (820, 254), (836, 277), (857, 293), (882, 303), (907, 308), (927, 306), (940, 299), (949, 297)],
         side=(.098, [(1.60, .120, .006), (1.55, .146, .010), (1.50, .166, .012), (1.45, .184, .012), (1.42, .202, .010), (None, .316, .000)]), thick=.014, n=32),
    # 右上で輪を描く束
    dict(I=[(642, 107), (654, 60), (676, 40), (704, 50), (730, 80), (752, 114), (772, 147), (790, 178), (808, 202), (826, 216), (840, 233), (847, 250), (847, 268), (840, 284), (826, 296)],
         O=[(628, 107), (642, 44), (672, 27), (706, 40), (735, 74), (759, 114), (786, 149), (815, 179), (844, 209), (859, 227), (868, 246), (872, 264), (869, 282), (856, 297), (826, 296)],
         side=(.112, [(1.60, .152, .008), (1.55, .190, .010), (1.50, .226, .010), (1.46, .272, .008), (1.43, .298, .006), (None, .262, .000)]), thick=.014, n=32),
    # 内側（正面から見える、暗い裏側）
    dict(I=[(645, 107), (662, 84), (688, 80), (712, 98), (732, 125), (745, 158), (751, 190), (751, 225), (751, 262), (757, 292), (772, 318), (795, 340), (822, 356), (847, 371)],
         O=[(628, 107), (645, 72), (680, 60), (712, 76), (738, 106), (757, 145), (772, 188), (784, 230), (797, 266), (815, 300), (835, 328), (850, 348), (855, 362), (847, 371)],
         side=(.092, [(1.60, .106, .004), (1.55, .128, .012), (1.50, .146, .018), (1.45, .162, .020), (1.40, .180, .018), (1.36, .202, .012), (None, .226, .000)]), thick=.018, n=28, dark=1),
    dict(I=[(645, 107), (664, 88), (692, 88), (716, 108), (735, 140), (747, 178), (752, 215), (758, 255), (768, 290), (786, 325), (812, 352), (836, 368), (848, 385), (852, 402), (848, 420), (838, 431), (828, 435), (820, 435)],
         O=[(628, 107), (646, 72), (682, 58), (714, 74), (740, 106), (760, 148), (774, 195), (787, 240), (803, 282), (822, 318), (845, 348), (861, 371), (871, 395), (872, 415), (863, 432), (848, 441), (832, 441), (820, 435)],
         side=(.094, [(1.60, .110, .004), (1.55, .136, .012), (1.50, .158, .018), (1.45, .176, .020), (1.40, .196, .018), (1.33, .230, .012), (1.29, .250, .008), (None, .226, .000)]), thick=.018, n=34, dark=1),
    dict(I=[(645, 107), (664, 90), (690, 94), (708, 118), (716, 150), (717, 190), (713, 230), (709, 268), (710, 296), (720, 320), (740, 340), (765, 353), (795, 363), (822, 368), (846, 371)],
         O=[(628, 107), (650, 74), (684, 66), (712, 86), (734, 118), (748, 160), (754, 205), (754, 245), (756, 280), (766, 308), (784, 330), (804, 346), (824, 356), (838, 364), (846, 371)],
         side=(.090, [(1.58, .100, .002), (1.55, .112, .006), (1.50, .134, .010), (1.45, .146, .012), (1.40, .155, .010), (1.36, .176, .006), (None, .212, .000)]), thick=.014, n=28, dark=1),
    # 後ろから見える束
    dict(I=[(645, 107), (654, 66), (674, 48), (698, 60), (722, 92), (742, 132), (755, 175), (766, 218), (780, 258), (800, 298), (826, 334), (850, 368), (866, 400), (872, 428), (868, 452), (858, 466)],
         O=[(625, 107), (640, 50), (668, 31), (700, 41), (728, 74), (750, 114), (770, 158), (785, 200), (800, 240), (818, 280), (842, 316), (866, 350), (884, 384), (892, 414), (888, 440), (876, 456), (858, 466)],
         side=(.110, [(1.60, .150, .010), (1.55, .186, .016), (1.50, .212, .018), (1.45, .234, .018), (1.40, .258, .014), (1.33, .276, .010), (None, .300, .000)]), thick=.020, n=32),
    # 結び目の上のふくらみ
    dict(I=[(640, 107), (630, 80), (622, 62), (620, 53), (627, 47), (640, 46), (656, 52), (674, 64), (692, 80)],
         O=[(622, 107), (604, 82), (596, 62), (596, 46), (604, 36), (618, 31), (636, 33), (656, 44), (676, 60), (692, 80)],
         y=[(0, .083, .0), (.3, .092, .0), (.6, .108, .006), (1, .140)], thick=.018, n=22),
    dict(I=[(644, 107), (640, 78), (638, 58), (642, 44), (650, 37), (660, 40), (674, 52), (690, 68), (706, 90)],
         O=[(624, 107), (612, 76), (612, 48), (621, 28), (635, 19), (648, 17), (661, 25), (676, 40), (692, 62), (706, 90)],
         y=[(0, .083, .0), (.3, .098, .0), (.6, .120, .006), (1, .160)], thick=.020, n=24),
    dict(I=[(646, 107), (652, 80), (657, 58), (666, 46), (678, 44), (692, 53), (708, 70), (724, 94), (738, 122)],
         O=[(628, 107), (630, 72), (640, 42), (654, 28), (670, 25), (686, 31), (703, 44), (720, 66), (734, 94), (738, 122)],
         y=[(0, .083, .0), (.3, .104, .0), (.6, .134, .006), (1, .180)], thick=.020, n=24),
    # 正面では頭に隠れる束。後ろから見ると、結び目からまっすぐ垂れて左へ流れる（動画の背面と左斜め後ろ）
    dict(I=[(640, 107), (640, 70), (648, 48), (664, 60), (680, 100), (694, 150), (708, 200), (728, 250), (756, 290), (790, 325), (822, 356), (846, 388), (856, 415), (850, 440)],
         O=[(622, 107), (618, 60), (636, 28), (668, 34), (700, 72), (722, 122), (738, 172), (758, 222), (786, 268), (818, 305), (850, 340), (872, 375), (880, 410), (850, 440)],
         side=(.106, [(1.60, .150, .008), (1.55, .188, .012), (1.50, .214, .014), (1.45, .236, .014), (1.40, .252, .012), (1.33, .270, .008), (None, .262, .0)]), thick=.022, n=30),
    dict(I=[(638, 107), (628, 78), (630, 58), (642, 62), (654, 100), (662, 150), (676, 200), (698, 245), (728, 285), (758, 318), (786, 340), (806, 350)],
         O=[(620, 107), (608, 64), (616, 36), (642, 38), (672, 80), (692, 130), (708, 180), (730, 228), (760, 268), (790, 300), (810, 326), (806, 350)],
         side=(.100, [(1.60, .136, .006), (1.55, .168, .010), (1.50, .190, .012), (1.45, .206, .012), (1.40, .218, .010), (None, .226, .0)]), thick=.024, n=28),
    dict(I=[(632, 107), (616, 80), (612, 60), (616, 58), (622, 100), (628, 150), (642, 200), (668, 245), (704, 282), (744, 315), (784, 340), (816, 362), (838, 388)],
         O=[(616, 107), (598, 66), (600, 36), (620, 30), (646, 70), (664, 125), (682, 180), (710, 228), (748, 268), (788, 302), (822, 332), (848, 362), (838, 388)],
         side=(.104, [(1.60, .152, .006), (1.55, .194, .008), (1.50, .222, .010), (1.45, .240, .010), (1.40, .250, .010), (1.35, .256, .006), (None, .262, .0)]), thick=.022, n=30),
]


def pony_center(n=60):
    return spline(PONY_C, n)


def tie_ring():
    """髪留め（動画の青緑のゴム。仮設定）。"""
    m = Mesh('tie', 'M_SR_Hair')
    ax = unit(PONY_C[1] - PONY_C[0] + np.array([0, .004, .0]))
    e1 = unit(np.cross(ax, [1, 0, 0]))
    e2 = np.cross(ax, e1)
    n, k = 20, 8
    c = PONY_C[0] + ax * .0035
    rows = []
    for i in range(n):
        t = 2 * np.pi * i / n
        rd = e1 * np.cos(t) + e2 * np.sin(t)
        rr = .0185
        s = 2 * np.pi * np.arange(k) / k
        sq = lambda v: np.sign(v) * np.abs(v) ** .8
        rows.append(c + rd * rr + rd * (sq(np.cos(s)) * .0052)[:, None] + ax * (sq(np.sin(s)) * .0088)[:, None])
    uv = np.stack([np.stack([np.full(k + 1, .62 + .35 * i / n), .02 + .04 * np.linspace(0, 1, k + 1)], 1) for i in range(n + 1)])
    m.grid(np.array(rows), uv, close_u=True, close_v=True)
    if np.dot(m.normals()[0], np.asarray(m.v)[0] - c) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    for q, v in (('t', 0), ('layer', 0), ('outline', 1)):
        m.attrs[q] = np.full(len(m.v), float(v))
    return m


def side_depth(p):
    """真横の絵で読んだ奥行き（高さの表）を、房の進み t の表に直す。"""
    t = np.linspace(0, 1, 400)
    x, py = ((at(spline(p['I'], 80), t) + at(spline(p['O'], 80), t)) / 2).T
    y = np.full(400, .15)
    for _ in range(3):                                                 # 高さは奥行きでも変わる（遠近）ので、繰り返して合わせる
        z = from_px(x, py, y)[:, 2]
        top = int(np.argmax(z))
        out, k = [(0, .083, 0), (t[top], p['side'][0], .002)], top
        for h, d, w in p['side'][1]:
            if h is not None and h > z[top] - .006:
                continue
            k = 399 if h is None else k + int(np.argmax(z[k:] <= h))
            out.append((t[k], d, w))
        y = pchip([q[0] for q in out], [q[1] for q in out], t)
    return out


_U = np.linspace(0, 1, 400)


def bend_rows(a, b, y, n):
    """房の節の位置。曲がりのきつい所（跳ねた毛先）ほど細かく分ける。等間隔だと、毛先が角ばって見える。"""
    m = (a + b) / 2
    p = from_px(m[:, 0], m[:, 1], y)
    d = np.diff(p, axis=0)
    ds = np.linalg.norm(d, axis=1)
    u = d / np.maximum(ds, 1e-9)[:, None]
    turn = np.r_[0, np.degrees(np.arccos(np.clip((u[1:] * u[:-1]).sum(1), -1, 1)))]
    turn = np.convolve(np.pad(turn, 12, 'edge'), np.ones(25) / 25, 'valid')
    c = np.r_[0, np.cumsum(ds / ds.sum() + 1.15 * turn / max(turn.sum(), 60) + .25 * (_U[1:] > .80) / (_U[1:] > .80).sum())]
    return np.interp(np.linspace(0, 1, n), c / c[-1], _U)


def pony_locks():
    """ポニーテールの房（立ち絵の左右のふちと、真横から読んだ奥行き）。"""
    out, k = [], .48 / len(PONY)
    for i, p in enumerate(PONY):
        a, b, y = spline(p['O'], 80), spline(p['I'], 80), p.get('y') or side_depth(p)
        t = bend_rows(at(a, _U), at(b, _U), pchip([v[0] for v in y], [v[1] for v in y], _U), p['n'] + 3)
        a, b = at(a, t), at(b, t)
        k_ = .5 - .5 * (1 - .46 * smoothstep(.52, .96, t))[:, None]              # 毛先へ向けて、長く細くとがらせる
        a, b = a * (1 - k_) + b * k_, b * (1 - k_) + a * k_
        q = [v[0] for v in y]
        mid, dy = pchip(q, [v[1] for v in y], t), np.interp(t, q, [v[2] if len(v) > 2 else 0 for v in y])
        m = sweep(from_px(a[:, 0], a[:, 1], mid + dy), from_px(b[:, 0], b[:, 1], mid - dy), p['thick'] * .80, (.52 + k * i, .35, .52 + k * i + k * .925, .995), sec=SEC_THICK, tag=2.0 + p.get('dark', 0))
        m.dark = p.get('dark', 0)
        out.append(m)
    return out


def ponytail():
    m = Mesh('SR_Hair_Ponytail', 'M_SR_Hair')
    for q in pony_locks():
        m.join(q)
    m.join(tie_ring())
    return m


def strips(n, v0, v1, w, u0=.0025, u1=.4960):
    """房 1 本に 1 つの縦の帯（UV）。幅は房の太さ w に合わせる。帯の中は、横が房の幅・縦が根元からの長さ。"""
    w = np.asarray(w, float) + .0035
    e = u0 + (u1 - u0) * np.r_[0, np.cumsum(w)] / w.sum()
    pad = .0018
    return [(a + pad, v0, b - pad, v1) for a, b in zip(e[:-1], e[1:])]


def sheets(locks, v0, v1):
    w = [panel(**q).sheet['w'].max() for q in locks]
    return [panel(uv=uv, **q) for q, uv in zip(locks, strips(len(locks), v0, v1, w))]


BANG_V, SIDE_V = (.7000, .9960), (.3800, .6800)


def edges_px():
    """前の髪の房の左右のふち（立ち絵の画素）。顔に落ちる影の絵に使う。"""
    o = []
    for q in BANGS:
        P = panel(**{**q, 'n': 40}).sheet['P']
        o.append((to_px(P[:, 0]), to_px(P[:, -1])))
    return o


def soft_normals(m, k=.80):
    """陰影は、房ごとではなく頭全体の丸みで付ける（房ごとに明暗が付くと、1 本ずつが筒に見える）。裏側はそのまま。"""
    p, own = np.asarray(m.v), m.normals()
    q = p.copy()
    q[:, 2] = np.maximum(q[:, 2], 1.43)
    px = unit((q - HC) * np.array([1, .85, .9]))
    d = (own * px).sum(1, keepdims=True)
    w = k * smoothstep(-.25, .25, d)
    m.n = unit(own * (1 - w) + px * w)


def pony_normals(m, k=.62):
    """ポニーテールの陰影: 束の全体を 1 つの太い流れとみなした向きへ寄せる。"""
    p, own = np.asarray(m.v), m.normals()
    c = pony_center(80)
    i = np.linalg.norm(p[:, None] - c[None], axis=2).argmin(1)
    px = unit(p - c[i] + own * .004)
    w = k * smoothstep(-.2, .3, (own * px).sum(1, keepdims=True)) * (m.attrs['layer'] > 1.5)[:, None]
    m.n = unit(own * (1 - w) + px * w)


THIN = .66                                      # 前髪と横の房の輪郭線の細さ


def hair_parts():
    b, s = Mesh('SR_Hair_Bangs', 'M_SR_Hair'), Mesh('SR_Hair_Strands', 'M_SR_Hair')
    for m in sheets(BANGS, *BANG_V):
        b.join(m)
    for m in sheets(SIDES, *SIDE_V):
        s.join(m)
    s.attrs['layer'] = np.ones(len(s.v))
    c = hair_base()
    for q in (b, s, c):
        soft_normals(q)
    for q in (b, s):
        q.attrs['outline'] = q.attrs['outline'] * THIN
    t = ponytail()
    pony_normals(t)
    t.attrs['outline'] = t.attrs['outline'] * .8
    return dict(SR_Hair_Base=c, SR_Hair_Bangs=b, SR_Hair_Strands=s, SR_Hair_Ponytail=t)
