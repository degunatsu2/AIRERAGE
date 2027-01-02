"""髪: 頭に沿う土台、片側へ流した前髪、耳の前の横の房、腰まで届く長い後ろ髪。

分け目は本人の左のてっぺん寄り。前髪は分け目から本人の右へ流れ、左の額と耳は出す。房は、どれも大きく平らな薄い板の重ね（docs/27 の 6.5）。
頭の上の部分は「頭の枠」（headspace）で、立ち絵の画素から面の上へ写す。あごより下へ垂れる部分は、立ち絵の枠の点で書く。
立ち絵の長い髪は風で左右へ大きく広がっているので、立体では少し落ち着いた広がりにして、広がりは揺れの骨に任せる。
"""
import numpy as np
from srkit import *
import head as H
from headspace import to_world, to_head, ill, free

# 髪の外側の面（高さごとの半分の幅、いちばん広い奥行き、前、後ろ）
_HW = [(1.355, .1160), (1.370, .1150), (1.390, .1135), (1.410, .1122), (1.440, .1098), (1.470, .1054), (1.500, .0998), (1.530, .0915),
       (1.552, .0818), (1.566, .0732), (1.579, .0625), (1.589, .0490), (1.5945, .0355), (1.5985, .0030)]
_HM = [(1.355, .010), (1.45, .000), (1.5985, .000)]
_HF = [(1.355, -.095), (1.400, -.1080), (1.415, -.1130), (1.430, -.1165), (1.455, -.1235), (1.482, -.1275), (1.510, -.1245), (1.530, -.1170),
       (1.552, -.1080), (1.571, -.0850), (1.587, -.0520), (1.595, -.0260), (1.5985, -.0030)]
_HB = [(1.355, .1120), (1.400, .1140), (1.4416, .1165), (1.482, .1180), (1.520, .1100), (1.550, .0950),
       (1.572, .0740), (1.587, .0480), (1.595, .0240), (1.5985, .0030)]


_TAB = {}


def tab(t, z):
    """表の値（なめらかな補間）。1 回作るのに 25 万回ほど引くので、細かく刻んだ控えから引く。"""
    if id(t) not in _TAB:
        a = np.array(t)
        x = np.linspace(a[0, 0], a[-1, 0], 8001)
        _TAB[id(t)] = x, pchip(a[:, 0], a[:, 1], x), t
    return np.interp(z, *_TAB[id(t)][:2])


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


def top(x, y):
    """頭の上の面の、真上から見た (x, y) の点。"""
    lo, hi = 1.45, 1.5984
    for _ in range(40):
        m = (lo + hi) / 2
        lo, hi = (m, hi) if shell_field(np.array([x, y, m])) < 1 else (lo, m)
    return x, y, lo


def I(*q):
    """立ち絵の画素の並び → 頭の面に載せる点（頭の枠の画素）。"""
    return [ill(*k) for k in q]


def place(q, off):
    """輪郭の点の書き方: (角度, 高さ) は頭に沿う面の上、(x, py) は頭の枠の画素、(x, y, z) はそのままの位置。"""
    if len(q) == 3:
        return np.asarray(q, float)
    return on_shell(np.array([q[0]], float), np.array([q[1]], float), off)[0] if q[1] > 3 else surf(q[0], q[1], off)


def clear_face(G, gap=.0075):
    """顔の面より奥に入る所を、面から gap だけ手前へ出す（流れに沿ってならし、折れ目を作らない）。"""
    x, y, z = G[..., 0], G[..., 1], G[..., 2]
    near = (1 - smoothstep(.070, .080, np.abs(x))) * smoothstep(1.330, 1.345, z) * (y < -.030)
    push = np.maximum(y - (H.skin_y(np.clip(x, -.078, .078), z) - gap), 0) * near
    for _ in range(6):
        push = np.maximum(push, np.vstack([push[:1], (push[:-2] + 2 * push[1:-1] + push[2:]) / 4, push[-1:]]))
    G = G.copy()
    G[..., 1] -= push
    return G


def lay(L, R, S, t, off=(.003,), hug=(.55, .95), sink=.0085, rise=.13, dip=None, bow=0.0):
    """左右のふちの線 L・R の間の面の点。S は幅の割合（段 × 列）、t は段ごとの長さの割合。

    hug = (始め, 終わり): 長さの割合。始めまでは面が頭の丸みに沿い、終わりから先は、ふちからふちへまっすぐ張る（顔や首の前へ垂れる所）。
    dip = ((幅の割合 …), (浮きの足し分 …)): 幅の位置ごとの浮き沈み（となりの房の下へ入る側を沈める）。bow = まっすぐ張る所の、真ん中のふくらみ（m）。
    """
    of = lambda t: np.interp(t, np.linspace(0, 1, len(off)), off)
    ctl = lambda e: np.array([place(p, of(i / (len(e) - 1))) for i, p in enumerate(e)])
    a, b = at(spline(ctl(L), 200), t), at(spline(ctl(R), 200), t)
    G = a[:, None] * (1 - S[..., None]) + b[:, None] * S[..., None]
    if bow:
        G = G + unit((G - HC) * (1, 1, 0)) * (bow * 4 * np.clip(S * (1 - S), 0, 1))[..., None]
    g = ((1 - smoothstep(hug[0], hug[1], t))[:, None] * smoothstep(1.392, 1.430, G[..., 2]))[..., None]
    sk = sink * (1 - smoothstep(0, rise, t)) ** 1.5
    D = unit(G - HC)
    G = G * (1 - g) + (shell_hit(D) + D * (of(t)[:, None] - sk[:, None] + (np.interp(S, *dip) if dip else 0))[..., None]) * g
    return clear_face(G)


def panel(L, R, thick=.0036, n=18, cols=4, uv=(0, 0, 1, 1), tag=0.0, even=.94, blunt=.62, face=None, **q):
    """左右のふちの線 L・R の間を張る、薄い板の房 1 本。真ん中がわずかに手前へふくらみ、ふちは薄い。付け根は後ろの髪へ沈む。"""
    t = np.linspace(0, 1, n) ** even
    return solid(lay(L, R, np.repeat(np.linspace(0, 1, cols + 1)[None], n, 0), t, **q), t, thick, uv, tag, blunt, face)


def blades(P, cuts, slit, tips, thick=.0036, head=8, tail=14, cols=3, start=0.0, free=.07, bend=(), ease=1.75, lift=(), hook=(), **q):
    """1 枚の大きな面 P(幅の位置, 長さ) の先に切れ込みを入れて、刃の形の先に分ける。切れ込みまでは 1 枚の面のまま、線も段差も出ない。

    cuts = 刃の境目の、幅の位置（刃の数 + 1。数か、長さ → 位置の関数）。slit = 境目ごとの、切れ込みが始まる長さ（両はしは、丸まり始める長さ）。
    tips = 刃ごとの (幅の位置, 長さ)。bend = 刃の反り（−1〜1。+ で、先が幅の + の側へ反る）。ease = 先のすぼまり方（大きいほど、先の近くで急に細くなる。刃ごとの並びでもよい）。
    lift = 刃の先の、面からの浮き（m。となりの刃の上や下を横切って流れる刃に使う）。hook = 先の手前で横へふくらむ量（幅の位置の単位。先は元の位置へ戻るので、毛先が巻いて見える）。
    返り値は、solid の引数と親の面の情報の組。
    """
    f = [c if callable(c) else (lambda t, c=c: np.full(np.shape(t), float(c))) for c in cuts]
    k = len(tips)
    rows = np.linspace(start, min(slit), head) if np.ndim(head) == 0 else np.r_[start, [v for v in head if start < v < min(slit) - 1e-4], min(slit)]        # head = 段の数か、段の位置の並び
    common = np.unique(np.round(np.r_[rows, np.linspace(min(slit), max(slit), 7), slit], 6))
    d, span = 1e-3 * (max(v[1] for v in tips) - start), lambda t: f[-1](t) - f[0](t)
    o = []
    for j, (st_, tt) in enumerate(tips):
        t0 = max(slit[j], slit[j + 1])                                          # つながっている間は、となりの刃と同じ段を使う（段がちがうと、つなぎ目にすき間ができる）
        t = np.r_[common[common < t0 - 1e-6], t0]
        t = np.r_[t, t0 + (tt - t0) * np.linspace(0, 1, tail + 1)[1:] ** .92]
        w = bend[j] if len(bend) else 0
        edge = []
        for side, c, sl in ((-1, f[j](t), slit[j]), (1, f[j + 1](t), slit[j + 1])):
            u = np.clip((t - sl) / max(tt - sl, 1e-6), 0, 1)
            edge.append(c + (st_ - c) * u ** ((ease[j] if np.ndim(ease) else ease) * (1 + .42 * w * side)))
        u = np.clip((t - t0) / (tt - t0), 0, 1)
        if len(hook):
            edge = [e + hook[j] * np.sin(np.pi * u ** 1.3) for e in edge]                                     # 先まで同じ調子で巻く（先の 1 段だけで急に戻すと、くちばしの形に折れる）
        mid, half = (edge[0] + edge[1]) / 2, (edge[1] - edge[0]) / 2
        half = np.maximum(half, np.interp(t0, t, half) * .55 * (1 - u) ** .8)                            # 左右のふちを交わらせない（面が裏返って、黒い板に見える）
        edge = [mid - half, mid + half]
        s = np.linspace(0, 1, cols + 1)[None]
        S = edge[0][:, None] * (1 - s) + edge[1][:, None] * s
        S[-1] = st_
        join = [np.zeros(len(t)) if j + d in (0, k) else 1 - smoothstep(slit[j + d], slit[j + d] + free, t) for d in (0, 1)]
        G = P(S, t)
        ds = (span(t) * 2e-3)[:, None]
        nrm = unit(np.cross(P(S + ds, t) - P(S - ds, t), P(S, t + d) - P(S, t - d)))
        if len(lift) and lift[j]:
            out = np.sign((nrm * (G - [0, .004, 0] - [0, 0, 1] * np.minimum(G[..., 2:], 1.455))).sum(-1).mean())
            up = [smoothstep(0, 1, (t - v) / (tt - v)) for v in (slit[j], slit[j + 1])]                          # つながっている側のふちは、まだ浮かせない
            G = G + nrm * out * lift[j] * (up[0][:, None] * (1 - s) + up[1][:, None] * s)[..., None]
        full = np.linalg.norm(np.diff(P(np.stack([np.linspace(float(f[0](v)), float(f[-1](v)), 15) for v in t]), t), axis=1), axis=-1).sum(1)
        th_ = np.atleast_1d(np.asarray(thick, float))
        body = np.interp((t - start) / (common[-1] - start), np.linspace(0, 1, len(th_)), th_) * np.clip(1 - np.clip((t - t0) / (tt - t0), 0, 1) ** 1.6 * .85, .12, 1)
        o.append(dict(G=G, nrm=nrm, body=body, wide=full, t=(t - start) / (tt - start), join=join, sheet=dict(S=edge, T=t, W=full, span=(f[0](t), f[-1](t))), **q))
    return o


def build(q, uv, tag=0.0):
    """blades の 1 つ（または panel の引数）を網にする。絵を描くときに要る、親の面の中の位置も覚えさせる。"""
    if 'G' not in q:
        return panel(uv=uv, tag=tag, **{k: v for k, v in q.items() if k != 'dark'})
    m = solid(uv=uv, tag=tag, **{k: v for k, v in q.items() if k not in ('sheet', 'dark')})
    m.sheet.update(q['sheet'])
    m.join = q.get('join') or [np.zeros(len(q['G']))] * 2
    return m


def solid(G, t, thick=.0036, uv=(0, 0, 1, 1), tag=0.0, blunt=.62, face=None, join=None, nrm=None, body=None, wide=None):
    """面の点の格子 G（段 × 列。いちばん下の段は 1 点）に厚みを付けて、薄い板の房にする。

    join = (左, 右): 段ごとの 0〜1。1 の所は、となりの房とつながった 1 枚の面の途中（ふちを薄くせず、輪郭線も出さない）。0 は、ふつうの房のふち。
    """
    n, cols = len(G), G.shape[1] - 1
    s = np.linspace(0, 1, cols + 1)
    jl, jr = (np.zeros(n), np.zeros(n)) if join is None else join
    a, b = G[:, 0], G[:, -1]
    w = np.linalg.norm(b - a, axis=1)
    N = unit(np.cross(np.gradient(G, axis=1), np.gradient(G, axis=0))) if nrm is None else np.array(nrm)
    out = np.stack([0 * G[..., 0], .002 + 0 * G[..., 0], np.minimum(G[..., 2], 1.455)], -1) if face is None else G - np.asarray(face, float)
    N *= np.where((N * (G - out)).sum(-1, keepdims=True) < 0, -1, 1)
    N[-1] = N[-2]
    k = np.clip(1 - (np.clip(t - blunt, 0, 1) / (1 - blunt)) ** 1.6 * .85, .12, 1)
    T = (np.interp(t, np.linspace(0, 1, len(thick)), thick) if np.ndim(thick) else thick) * k if body is None else body
    T = np.minimum(T, w * .30 if wide is None else w * .30 * (1 - np.maximum(jl, jr)) + wide * .08 * np.maximum(jl, jr))[:, None]
    f = np.broadcast_to(1 - np.abs(2 * s - 1) ** 2.2, (n, cols + 1)).copy()
    near = np.where(s < .5, jl[:, None], jr[:, None])
    f = f * (1 - near) + near                                                # つながっている側は、ふちまで同じ厚み
    F, K = G + N * (T * f)[..., None], G - N * (T * f * .45)[..., None]
    m = Mesh('panel', 'M_ST_Hair')
    ring = np.concatenate([F, K[:, 1:-1][:, ::-1]], 1)
    kk = ring.shape[1]
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff((a + b) / 2, axis=0), axis=1))]
    length, run = float(run[-1]), run / run[-1]
    u0, v0, u1, v1 = uv
    us = u0 + (u1 - u0) * np.r_[s, s[1:-1][::-1], s[0]]
    vs = v1 + (v0 - v1) * run
    U = np.stack(np.broadcast_arrays(us[None], vs[:, None]), -1)
    flip = (np.cross(G[1:, :-1] - G[:-1, :-1], G[:-1, 1:] - G[:-1, :-1]) * N[:-1, :-1]).sum() < 0           # 面の向きは、面積の重みつきで板の全体から決める（1 か所だけで決めると、細い段やねじれた段で誤って、黒い板に見える）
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
            f_ = f_[::-1] if flip else f_
            m.f.append([base + i for i in f_]), m.uv.append([tuple(U[0, i]) for i in f_]), m.m.append(0)
    m.attrs['t'] = np.r_[np.repeat(run[:-1], kk), 1.0]
    m.attrs['layer'] = np.full(len(m.v), float(tag))
    line = np.clip(w[:-1] / .010, .35, 1)[:, None] * np.ones((1, kk))
    far = smoothstep(.10, .26, run[:-1] * length / .68)                        # 付け根のふちには線を出さない（頭の上に、割れ目のような黒い線が見える）
    line[:, 0] *= (1 - jl[:-1]) * far
    line[:, cols] *= (1 - jr[:-1]) * far
    m.attrs['outline'] = np.r_[line.ravel(), .3]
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
    m = Mesh('clump', 'M_ST_Hair')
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
        for f in [[0, 1, k - 1]] + [[q, q + 1, k - q - 1, k - q] for q in range(1, h2 - 1)] + [[h2 - 1, h2, h2 + 1]]:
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


def ribbon(c, w, face, n=24, cols=3, arch=.10):
    """3D の中心線 c に沿う、平らな帯の面の点。w = 幅の並び（根元 → 先）、face = 表の向き（並びでもよい）。"""
    c = spline(np.asarray(c, float), n)
    q = np.linspace(0, 1, n)
    d = unit(np.gradient(c, axis=0))
    f = np.atleast_2d(np.asarray(face, float))
    f = np.stack([np.interp(q, np.linspace(0, 1, len(f)), f[:, k]) for k in range(3)], 1) if len(f) > 1 else np.repeat(f, n, 0)
    nr = unit(f - d * (f * d).sum(1, keepdims=True))
    ac = np.cross(d, nr)
    ww = np.interp(q, np.linspace(0, 1, len(w)), w)
    ww[-1] = 0
    s = np.linspace(0, 1, cols + 1)[None, :, None]
    return c[:, None] + ac[:, None] * (s - .5) * ww[:, None, None] + nr[:, None] * (1 - (2 * s - 1) ** 2) * arch * ww[:, None, None], q


# ---------- 前髪（立ち絵の画素） ----------

PART = top(.0150, -.0560)                        # 分け目の前の端の近く（すべての房の付け根の集まり）
# 本人の右へ流す前髪: 分け目からこめかみまでの 1 枚の面。先を 6 つの刃に分ける（立ち絵では、3 つ目の前が大きく開いて、右の目と眉が見える）
_SWEEP = dict(L=[top(.004, -.058)] + I((617, 82), (601, 90), (586, 105), (568, 127), (555, 150), (549, 175), (548, 205), (553, 236)),
              R=[top(.0160, -.069)] + I((650, 108), (648.5, 128), (649, 150), (648, 170), (645.5, 190), (640.5, 210), (634, 230)),
              off=(.0035, .0055, .0075, .0080, .0080), hug=(1.2, 1.3), dip=((0, .12, .24, .38, .50), (-.0150, -.0120, -.0055, -.0010, 0)))
# 本人の左: 分け目から、額の生え際に沿って横の房の下へもぐる、短い毛の 1 枚（立ち絵では、横の房の内側に暗い三角に見える）
_BACKSWEEP = dict(L=[top(.0160, -.066)] + I((644, 110), (637, 130), (640, 145), (657, 148.5), (672, 156), (684, 169)) + [(50, 1.452), (66, 1.440), (82, 1.446)],
                  R=[top(.0190, -.056)] + I((663, 93), (678, 99), (692, 114), (701, 138)) + [(56, 1.497), (70, 1.478), (88, 1.468)], off=(.002, .0030, .0015, -.0045, -.0045), hug=(1.2, 1.3))

def _row(e, py):
    """前髪の面の、立ち絵の高さ py に当たる長さの割合 t。"""
    c = at(spline(np.array([place(p, .007) for p in e]), 200), np.linspace(0, 1, 400))
    return float(np.interp(py, 311 + (to_px(c)[40:, 1] - 364.0) * .861, np.linspace(0, 1, 400)[40:]))


def _bangs():
    P = lambda S, t: lay(S=S, t=t, **_SWEEP)
    Q = lambda S, t: lay(S=S, t=t, **_BACKSWEEP)
    line = lambda a, b, **k: dict(L=a, R=b, hug=(1.2, 1.3), **k)
    y = lambda py: (_row(_SWEEP['L'], py) + _row(_SWEEP['R'], py)) / 2
    return [
        blades(P, (0, .33, .53, .64, .92, 1), (y(190), y(212), y(184), y(183), y(198), y(190)),
               ((.165, y(238)), (.26, y(229)), (.47, y(223)), (.69, y(232)), (.945, y(226))),
               thick=.0036, head=24, tail=12, bend=(.2, -.4, -.5, -.6, -.4), ease=(1.6, 1.35, 1.35, 1.9, 1.5), lift=(0, .0010, -.0005, .0025, -.0015)),
        blades(Q, (0, .52, 1), (.84, .74, .90), ((.16, .99), (.85, 1.0)), thick=.0028, head=26, tail=12, bend=(.3, 0)),
        # 面の上に重ねる細い毛。面の流れに沿わせて、先だけ少し外す
        line([top(.0125, -.066)] + I((644, 112), (641, 138), (638, 163), (633, 188), (625, 210), (614, 226)), [top(.0150, -.069)] + I((647, 112), (645, 138), (642.5, 163), (637.5, 189), (629, 212), (614, 226)), off=(.005, .0080, .0100, .0110, .0110), thick=.0018, n=22, cols=2),
        # 生え際の短い毛先 2 つ: ふちに沿って、根もとから額の中へ向けて寝かせる。根もとは上の 1 枚の中に埋めて、先だけを肌の上へ出す
        *(line(I(*a), I(*b), off=(.0006, .0026, .0036), thick=.0012, n=10, cols=2, sink=0) for a, b in (
            (((679, 153.5), (669, 152.6), (657, 152.0)), ((680, 158), (669, 156.2), (657, 152.0))),
            (((691, 168.5), (683, 163.8), (672.5, 160.4)), ((692, 174), (683, 168.0), (672.5, 160.4))))),
    ]


# ---------- 耳の前の横の房 ----------

# 頭のいちばん外側の房: 分け目から弧を描いて前髪の上を越え、こめかみで頭を離れて、目じりのすぐ外をまっすぐ下りる。外側のふちは耳のすぐ前
_LEFT = dict(L=[top(.0170, -.058)] + I((662, 97), (673, 104), (681, 118), (686, 135)) + [free(689, 152, -.1000), free(690.5, 166, -.0950), free(691.5, 182, -.0895), free(692, 200, -.0835), free(692.5, 218, -.0780), free(693, 236, -.0735), free(693, 268, -.0690), free(691.5, 302, -.0695), free(688, 342, -.0740), free(679.5, 385, -.0880), free(665, 424, -.1110), free(648, 456, -.1210)],
             R=[top(.0240, -.036), (47, 1.5726), (60.5, 1.5381), (70, 1.4917), (76.3, 1.4590)] + [free(735.5, 200, -.0165), free(732.5, 218, -.0125), free(729, 236, -.0110), free(725, 268, -.0120), free(721.5, 302, -.0200), free(718, 342, -.0390), free(712, 385, -.0680), free(700, 424, -.1010), free(682, 456, -.1170)],
             off=(.002, .006, .0075, .0075), hug=(.25, .42), bow=.0095)
_RIGHT = dict(L=[top(-.006, -.040), (-52, 1.5726), (-64, 1.5381), (-71.5, 1.4917), (-77.3, 1.4590)] + [free(532, 200, -.0155), free(534.5, 218, -.0115), free(537, 236, -.0100), free(538, 268, -.0105), free(537.5, 302, -.0170), free(536, 342, -.0340), free(527, 378, -.0630), free(509, 412, -.0910), free(497, 452, -.1140), free(498, 484, -.1200)],
              R=[top(.0120, -.060)] + I((634, 83), (619, 81.5), (604, 89), (592, 104), (581, 124), (573, 144)) + [free(569, 156, -.0945), free(567.5, 168, -.0915), free(567, 182, -.0875), free(566.5, 200, -.0825), free(566.5, 218, -.0775), free(567, 236, -.0730), free(568.5, 268, -.0690), free(570.5, 302, -.0700), free(570, 342, -.0760), free(560, 378, -.0880), free(546, 412, -.1070), free(537, 452, -.1220), free(538, 484, -.1260)],
              off=(.002, .0075, .0080, .0080), hug=(.25, .42), bow=.0055)


def _sides():
    P = lambda S, t: lay(S=S, t=np.maximum(t, 0) ** 1.18, **_LEFT)
    Q = lambda S, t: lay(S=S, t=np.maximum(t, 0) ** 1.18, **_RIGHT)
    return [
        blades(P, (0, .56, 1), (.84, .76, .82), ((.20, 1.0), (.62, .935)), thick=.0050, head=34, tail=14, bend=(-.5, -.4), ease=(3.0, 2.7), hook=(.16, .20)),
        blades(Q, (0, .42, 1), (.82, .74, .84), ((.30, .930), (.74, 1.0)), thick=.0050, head=34, tail=14, bend=(.4, .5), ease=(2.7, 3.0), hook=(-.20, -.16)),
    ]


# ---------- 長い後ろ髪 ----------

# 髪の外側の面（立ち絵の枠）: 高さごとの、半分の幅、真ん中の奥行き、後ろの奥行き。上は頭の面へつながる
_BW = [(.58, .140), (.70, .196), (.78, .256), (.85, .298), (.92, .314), (1.00, .287), (1.05, .262), (1.15, .212), (1.25, .166), (1.316, .1325), (1.376, .1100), (1.42, .0995), (1.464, .0955), (1.48, .0940)]
_BM = [(.58, .116), (.70, .114), (.85, .106), (.95, .101), (1.05, .096), (1.15, .088), (1.25, .074), (1.316, .050), (1.376, .020), (1.42, .002), (1.48, -.004)]
_BB = [(.58, .110), (.70, .150), (.78, .196), (.85, .243), (.92, .268), (1.00, .252), (1.05, .236), (1.15, .198), (1.25, .158), (1.316, .1325), (1.376, .1140), (1.42, .1035), (1.48, .096)]
ROOT, Z_RING = .21, 1.430                             # 頭の上の長さ（根元 → 輪の高さ）と、輪の高さ（頭の枠）
Z_RING_W = 1.4637                                     # 輪の高さ（立ち絵の枠）
long = lambda z: ROOT + Z_RING_W - z                  # 立ち絵の枠の高さ → 根元からの長さ
_KH = np.array([0, .10, .26, .44, .62, .80, 1.0])
_KZ = np.array([1.395, 1.345, 1.28, 1.20, 1.11, 1.02, .93, .84, .75, .66, .58])


def drape(th, z, k=1.0):
    """長い髪の面の点（立ち絵の枠の高さ z）→ 頭の枠。th は surf と同じ角度、k は内側の層ほど小さい。"""
    th, z = np.broadcast_arrays(np.asarray(th, float), np.asarray(z, float))
    w, m, b = (tab(t, z) for t in (_BW, _BM, _BB))
    k = 1 - (1 - k) * smoothstep(1.47, 1.30, z)                                # 内側の層も、頭の輪からなだらかに内へ離れる
    s, c = np.sin(np.radians(th)), np.cos(np.radians(th))
    return to_head(np.stack([w * (1 - (1 - k) * .55) * s, m - (b - m) * k * c, z], -1))


def _basis(x, t):
    """並び x の上の点の値を、なめらかに補間する重み（t の数 × x の数）。"""
    i = np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(x) - 2)
    h = x[i + 1] - x[i]
    u = np.clip((t - x[i]) / h, 0, 1)
    B = np.zeros((len(t), len(x)))
    r = np.arange(len(t))
    def slope(j, k):                                       # j 番の点での傾きに k を掛けて足す
        lo, hi = np.maximum(j - 1, 0), np.minimum(j + 1, len(x) - 1)
        d = k / (x[hi] - x[lo])
        np.add.at(B, (r, hi), d), np.add.at(B, (r, lo), -d)
    np.add.at(B, (r, i), 2 * u ** 3 - 3 * u ** 2 + 1)
    np.add.at(B, (r, i + 1), -2 * u ** 3 + 3 * u ** 2)
    slope(i, h * (u ** 3 - 2 * u ** 2 + u))
    slope(i + 1, h * (u ** 3 - u ** 2))
    return B


def fall(th, g, off=.004, k=1.0):
    """頭のてっぺんから放射に流れ、背中の後ろへ垂れる面の点。th = 角度（段 × 列）、g = 根元からの長さ（段ごと、m）。"""
    pole, ring = unit(np.array(top(.0140, -.0250)) - HC), unit(surf(th, Z_RING) - HC)
    om = np.arccos(np.clip((ring * pole).sum(-1), -1, 1))[..., None]
    K = []
    for h in _KH:
        d = (np.sin((1 - h) * om) * pole + np.sin(h * om) * ring) / np.maximum(np.sin(om), 1e-6)
        K.append(shell_hit(d) + d * (off - .0075 * (1 - smoothstep(0, .30, h)) - (1 - k) * .012 * h))
    o = np.stack([np.sin(np.radians(th)), -np.cos(np.radians(th)), 0 * th], -1)
    for z in _KZ:
        K.append(drape(th, z, k) + o * off)
    return np.einsum('im,mijc->ijc', _basis(np.r_[_KH * ROOT, long(_KZ)], g), np.array(K))


def _way(*q):
    """(長さ, 角度) の並び → 長さから角度を出す関数（境目の線）。"""
    a = np.array(q, float)
    return lambda g: pchip(a[:, 0], a[:, 1], np.clip(g, a[0, 0], a[-1, 0]))


# 背中の大きな面の、刃の境目の角度と、切れ込みの始まる高さ（立ち絵の枠。両はしは、丸まり始める高さ）
# 両わき（120 度より前、240 度より後ろ）は 1 枚の広い刃にする。細かく分けると、横から見たときに、ほうきの先に見える。背中は 5〜7 cm の刃（動画の背中のコマ）
_WAVE = (120, 141, 157, 171, 184, 197, 210, 224, 240)
_SLIT = (1.06, 1.06, 1.10, 1.02, 1.13, 1.03, 1.24, 1.02, 1.12, 1.06, 1.06)


def _back():
    # 前のふち: 横の房の下から出て、房に沿って下り、耳の上をかすめて耳の後ろへ回る
    front = lambda s: _way(*[(g, 180 - s * (180 - a)) for g, a in ((0, 54), (.06, 50), (.11, 51), (.145, 54), (.168, 57), (.182, 61), (.193, 70), (.203, 83), (.214, 95), (.228, 102), (.27, 102), (.40, 97), (.52, 90), (.66, 84), (.95, 82))])
    edge = lambda S, g: np.minimum(S - front(1)(g)[:, None], front(-1)(g)[:, None] - S)[..., None]                                     # 前のふちからの角度
    under = lambda S, g: .0055 - .0060 * (1 - smoothstep(2, 16, edge(S, g))) * (1 - smoothstep(.212, .240, g))[:, None, None]           # 横の房の下へ入る所は沈める
    L = lambda *z: [long(v) for v in z]
    def tips(*q):
        return [(a, long(z)) for a, z in q]
    wave = lambda c, a, p: (lambda g: c + a * np.sin((g - .30) * 7.0 + p) * smoothstep(.30, .60, g))

    def over(c, tip, w, z0, z1, **k):
        """面の上に重ねる長い毛束。付け根も先も細い。c = 中心の角度（高さ → 角度の並び）、w = いちばん太い所の幅（度）。"""
        mid = _way(*[(long(z), a) for z, a in c])
        half = lambda g: w / 2 * np.clip((g - long(z0)) / .10, .04, 1) ** .8
        off = lambda g: .0018 + .0077 * smoothstep(long(z0) + .02, long(z0) + .16, g)                     # 付け根は下の面の厚みの中に隠す（それより沈めると、正面から首の横に切り口が見える）
        return blades(lambda S, g: fall(S, g, off(g)[:, None, None]), (lambda g: mid(g) - half(g), lambda g: mid(g) + half(g)), (long(z1 + .17), long(z1 + .17)), ((tip, long(z1)),),
                      start=long(z0), head=10, tail=10, cols=2, thick=.0042, **k)[0]
    return [
        # 外側の層: 耳の後ろから背中を回る 1 枚の面。背中の途中から切れ込みが入り、先は 10 の刃。両わきの刃は前へ巻き、背中の刃は、先をそろって本人の右へ流して、となりの上へ重ねる
        blades(lambda S, g: fall(S, g, under(S, g)),
               (front(1), *[wave(a, 2, p) for a, p in zip(_WAVE, (.5, 2, 0, 1.5, 3, .5, 2, .5, 1.2))], front(-1)),
               L(*_SLIT),
               tips((90, .872), (128, .838), (165, .826), (183, .806), (202, .800), (198, .826), (216, .818), (230, .828), (249, .842), (271, .874)),
               thick=(.0035, .0050, .0055, .0055, .0055), head=np.r_[np.linspace(0, .345, 25), np.linspace(.365, .62, 10)], tail=14, cols=4, free=.05, bend=(-.4, .5, .7, .8, .8, .3, .5, .5, .6, .4),
               ease=(2.1, 1.9, 1.75, 1.8, 1.8, 1.7, 1.75, 1.8, 1.9, 2.1), lift=(.001, .013, .012, .010, .007, -.004, .006, .003, .008, .001),
               hook=(6, 5, 4, 4, 5, 2, 3, 3, -5, -6)),
        # 面の上に重ねる毛束。両わきの 2 本ずつは広く、先を前へ巻く
        over([(1.40, 107), (1.20, 110), (1.00, 113), (.88, 109)], 101, 17, 1.32, .866, bend=(-.7,), ease=2.6, hook=(7,)),
        over([(1.40, 125), (1.20, 129), (1.00, 137), (.87, 135)], 125, 16, 1.33, .840, bend=(-.7,), ease=2.6, hook=(8,)),
        over([(1.40, 176), (1.20, 175), (1.06, 175), (.96, 184)], 195, 11, 1.27, .935, bend=(.8,), ease=2.0, hook=(5,)),                 # 背中の真ん中を斜めに横切る、短い束
        over([(1.40, 206), (1.20, 208), (1.00, 214), (.84, 222)], 224, 13, 1.31, .838, bend=(.7,), ease=2.6, hook=(6,)),
        over([(1.40, 236), (1.20, 232), (1.00, 226), (.87, 229)], 238, 15, 1.33, .843, bend=(.7,), ease=2.6, hook=(-8,)),
        over([(1.40, 253), (1.20, 250), (1.00, 247), (.88, 251)], 259, 17, 1.32, .862, bend=(.7,), ease=2.6, hook=(-7,)),
        # 2 枚目: 切れ込みの間からのぞく、少し奥の面
        *[{**q, 'dark': 1} for q in blades(lambda S, g: fall(S, g, -.0070, .93),
               (93, 122, 150, 174, 192, 212, 239, 267), L(1.04, 1.02, .98, 1.06, 1.00, 1.06, 1.00, 1.04),
               tips((99, .905), (128, .876), (170, .850), (190, .862), (207, .846), (232, .882), (261, .908)),
               thick=.0050, start=.170, head=9, tail=10, cols=3, free=.05, bend=(-.4, -.4, .5, .4, .4, .5, .4), ease=2.4, hook=(5, 6, -3, 4, -3, -4, -5))],
        # 内側の層: 首の後ろの青みの髪（正面から、顔の両わきと首の横に見える）
        *[{**q, 'dark': 2} for q in blades(lambda S, g: fall(S, g, -.0140, .50),
               (106, 136, 165, 195, 224, 254), L(1.12, 1.07, 1.14, 1.08, 1.14, 1.12), tips((112, .97), (148, .91), (181, .88), (213, .92), (249, .97)),
               thick=.0050, start=.185, head=9, tail=8, cols=3, free=.05, bend=(.3, .2, 0, -.2, -.3))],
    ]


# 左右へ流れて毛先が巻く束（立ち絵の枠。画素と奥行きで中心線を書く）: (中心線, 幅)。立ち絵の束と同じく、途中で 2〜3 本に分かれて、先はどれも体の側へ巻く。
# いちばん外の線は、立ち絵の輪郭（高さ 1.30 m で中心から 13.5 cm、1.16 m で 20 cm、1.05 m で 28 cm、0.94 m で 34 cm）に合わせてある
_F = lambda *q: np.array([free(*k) for k in q])
FLOW = [
    # 本人の左: 外の束と、そこから分かれる 2 本
    (_F((704, 262, .056), (724, 330, .074), (768, 400, .100), (816, 500, .128), (846, 550, .142), (881, 600, .154), (913, 650, .163), (953, 700, .168), (983, 740, .168), (1001, 775, .162), (1009, 806, .150), (1002, 837, .130)), (.006, .024, .038, .046, .047, .046, .042, .034, .025, .018, .011, .003)),
    (_F((846, 560, .150), (880, 620, .161), (915, 676, .170), (944, 715, .175), (964, 752, .176), (974, 785, .170), (968, 808, .158), (954, 821, .142)), (.010, .028, .034, .030, .023, .016, .009, .003)),
    (_F((940, 690, .176), (966, 722, .181), (985, 757, .181), (996, 792, .174), (995, 820, .162), (984, 839, .146)), (.008, .018, .019, .014, .008, .003)),
    # 本人の左: 内の太い束と、分かれて巻く 1 本
    (_F((700, 270, .060), (714, 340, .082), (745, 420, .112), (782, 500, .142), (822, 580, .168), (862, 650, .186), (898, 705, .197), (922, 755, .200), (933, 802, .194), (926, 845, .178), (907, 881, .154)), (.004, .016, .026, .034, .041, .047, .048, .044, .035, .020, .004)),
    (_F((922, 752, .208), (931, 796, .206), (919, 828, .198), (896, 845, .186), (874, 845, .172)), (.010, .020, .017, .010, .003)),
    # 本人の右（立ち絵の左側。束の分かれ方が少し違う）
    (_F((566, 262, .056), (545, 330, .074), (505, 400, .100), (459, 500, .128), (431, 550, .142), (392, 600, .154), (351, 645, .163), (304, 690, .168), (271, 735, .168), (256, 770, .160), (257, 793, .146), (271, 803, .128)), (.006, .024, .038, .046, .047, .046, .040, .029, .018, .011, .007, .003)),
    (_F((430, 560, .150), (395, 606, .161), (350, 652, .170), (311, 692, .176), (288, 735, .178), (283, 775, .172), (296, 806, .158), (319, 822, .142)), (.010, .026, .034, .034, .028, .021, .013, .003)),
    (_F((312, 692, .182), (297, 735, .184), (294, 768, .179), (302, 786, .169), (317, 788, .155)), (.008, .017, .014, .008, .003)),
    (_F((570, 270, .060), (556, 340, .082), (527, 420, .112), (492, 500, .142), (452, 570, .166), (405, 630, .184), (366, 688, .196), (348, 740, .200), (344, 785, .195), (356, 825, .182), (379, 847, .162)), (.004, .016, .026, .034, .041, .047, .048, .044, .034, .018, .004)),
    (_F((346, 775, .206), (341, 816, .200), (350, 850, .188), (373, 868, .170)), (.010, .018, .011, .003)),
]
FLOW_L = 5                                       # FLOW の前から何本が本人の左か
# 本人の右の、頭の横から 1 本だけ離れて落ちる細い束
STRAY = (_F((546, 168, .012), (523, 222, .018), (507, 280, .024), (494, 330, .034), (494, 374, .050), (507, 414, .066)), (.003, .0080, .0095, .0090, .0070, .0035))


def cut_at(j):
    """背中の大きな面の、j 番目の切れ込みの（幅の位置, 根元からの長さ）。"""
    return float((_WAVE[j - 1] - 54) / 252), long(_SLIT[j])


def _seat(c):
    """流れる束の付け根を、背中の面のすぐ外へ乗せる（面の内側を通ると、正面から首の横に切り口が見える）。面の幅より外へ出た所は、そのまま。"""
    p = to_world(c, False)
    w, m, b = (tab(t, p[:, 2]) for t in (_BW, _BM, _BB))
    q = np.clip(np.abs(p[:, 0]) / w, 0, 1)
    y = m + (b - m) * np.sqrt(1 - q ** 2) + .0075
    p[:, 1] += np.where(q < .999, np.maximum(y - p[:, 1], 0), 0) * smoothstep(1.16, 1.24, p[:, 2])              # 毛先の、体の側へ巻く所は動かさない
    return to_head(p)


def _flow():
    """左右の巻く束。表は、外と手前を向く。"""
    o = []
    for c, w in [*((_seat(c), w) for c, w in FLOW), STRAY]:
        s = np.sign(c[:, 0].mean())
        G, t = ribbon(c, np.array(w) / .861, [(.55 * s, .8, .1), (.72 * s, .68, .1), (.78 * s, .55, .3)], 12 + int(260 * np.linalg.norm(np.diff(c, axis=0), axis=1).sum() / 7))               # 後ろと外の真ん中を向ける（後ろだけを向けると、横から線にしか見えない）
        o.append(dict(G=G, t=t, thick=.0045, blunt=.55, face=np.array([.68 * s, .72, .1]), sheet={}))
    # 背中の面から少し離れて、弧を描いて戻る細い毛（横から見た背中の線を、1 本だけやわらげる）
    for th, d, z0, z1, out, w in ((157, 9, 1.345, .905, .030, .0085), (204, 12, 1.300, .880, .024, .0070)):
        q = np.linspace(0, 1, 11)
        a, z = th + d * q, z0 + (z1 - z0) * q
        n = np.stack([np.sin(np.radians(a)), -np.cos(np.radians(a)), 0 * a], 1)
        G, t = ribbon(drape(a, z) + n * (-.003 + out * np.sin(np.pi * q ** 1.25) ** 1.3)[:, None], np.array([.35, .8, 1, 1, .9, .7, .25]) * w, n.mean(0), 24, 2)
        o.append(dict(G=G, t=t, thick=.0030, blunt=.55, face=unit(n.mean(0)), sheet={}))
    return o


# ---------- 土台 ----------

HAIRLINE = [(0.0, (.012, -.101, 1.506)), (.10, (.036, -.095, 1.500)), (.20, (.066, -.073, 1.478)), (.29, (.0845, -.045, 1.453)), (.36, (.0935, -.016, 1.438)),
            (.44, (.0985, .0105, 1.4420)), (.52, (.0950, .0265, 1.4210)), (.60, (.0845, .0300, 1.3950)), (.70, (.0650, .0360, 1.3755)), (.82, (.0360, .0420, 1.3640)), (1.0, (0, .0440, 1.3580))]
POLE = np.array(top(.0140, -.0250))
BASE_UV = (.8120, .8200, .9960, .9960)


def cap_field(p):
    """土台の面。どこも房の下になるので、髪の外側の面より薄い。"""
    r = shell_field(p)
    return r * (1.030 + .045 * smoothstep(-.050, -.105, p[..., 1]) * smoothstep(1.572, 1.535, p[..., 2]))


def hair_base():
    """頭に沿う土台。分け目のてっぺんから生え際へ。"""
    N, R = 108, 13
    a = np.linspace(-1, 1, N, endpoint=False)
    hl = np.array([q[1] for q in HAIRLINE])
    s = np.abs(a)
    P0 = np.stack([pchip([q[0] for q in HAIRLINE], hl[:, k], s) for k in range(3)], 1)
    P0[:, 0] = np.where(s < .1, P0[:, 0] * np.sign(a) * smoothstep(0, .1, s) + .012 * (1 - smoothstep(0, .1, s)), P0[:, 0] * np.sign(a))
    d0, dT = unit(P0 - HC), unit(POLE - HC)
    rows = []
    T = np.linspace(0, 1, R) ** .92
    for t in T:
        w = t * .985
        om = np.arccos(np.clip((d0 * dT).sum(1), -1, 1))
        d = (np.sin((1 - w) * om)[:, None] * d0 + np.sin(w * om)[:, None] * dT) / np.maximum(np.sin(om), 1e-6)[:, None]
        p = shell_hit(d, cap_field)
        if t < .14:                                   # 生え際は頭の皮膚へ沈む
            sk = H.hit(p - H.C)
            g = (1 - t / .14) ** 1.6 * .92
            p = p * (1 - g) + (sk + unit(p - H.C) * .0012) * g
        rows.append(p)
    rows = np.array(rows)
    m = Mesh('ST_Hair_Base', 'M_ST_Hair')
    U = np.concatenate([(a + 1) / 2, [1.0]])
    u0, v0, u1, v1 = BASE_UV
    uv = np.stack([np.stack([u0 + U * (u1 - u0), np.full(N + 1, v0 + (v1 - v0) * t)], 1) for t in T])
    m.grid(rows, uv, close_u=True, flip=False)
    c = len(m.v)
    m.v.append(rows[-1].mean(0).tolist())
    ring = np.arange((R - 1) * N, R * N)
    for j in range(N):
        m.f.append([int(ring[(j + 1) % N]), int(ring[j]), c])
        m.uv.append([((u0 + u1) / 2, v1)] * 3)
        m.m.append(0)
    m.attrs['t'] = np.r_[np.repeat(1 - T, N), 0.0]
    m.attrs['layer'] = np.zeros(len(m.v))
    nape = smoothstep(-.02, .0, rows[:, :N, 1]) * smoothstep(.34, .22, T)[:, None]                       # 耳の後ろから首すじのふちには、線を出さない（内側の髪の前に、横の線が見える）
    m.attrs['outline'] = np.r_[(np.where(T < .1, .5, 1)[:, None] * (1 - nape)).ravel(), 1.0]
    if np.dot(m.normals()[N * 6 + 5], np.asarray(m.v)[N * 6 + 5] - HC) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    m.sheet = dict(P=np.concatenate([rows, rows[:, :1]], 1)[::-1], t=1 - T[::-1], w=np.full(R, .5), uv=(u0, v0, u1, v1), length=.215)
    return m


def strips(n, v0, v1, w, u0=.0025, u1=.4960):
    """房 1 本に 1 つの縦の帯（UV）。幅は房の太さ w に合わせる。帯の中は、横が房の幅・縦が根元からの長さ。"""
    w = np.asarray(w, float) + .0035
    e = u0 + (u1 - u0) * np.r_[0, np.cumsum(w)] / w.sum()
    pad = .0018
    return [(a + pad, v0, b - pad, v1) for a, b in zip(e[:-1], e[1:])]


# 絵の中の置き場所: (下, 上, 左, 右)
BANG_A, SIDE_A, BACK_A, DEEP_A = (.8200, .9960, .0025, .8040), (.4600, .8100, .6340, .9970), (.0040, .8100, .0025, .6260), (.0040, .4500, .6340, .9970)


def flat(groups):
    """blades の組を、房 1 本ずつの並びに（親の面の番号を付けて）。"""
    o = []
    for i, g in enumerate(groups):
        for q in (g if isinstance(g, list) else [g]):
            o.append((i, q))
    return o


def sheets(groups, area, tag=0.0):
    """房 1 本ごとに、絵の縦の帯を割り当てて網にする。"""
    v0, v1, u0, u1 = area
    lk = flat(groups)
    w = [build(q, (0, 0, 1, 1)).sheet['w'].max() * (1, .45, .40)[q.get('dark', 0)] for _, q in lk]                 # 見えにくい奥の層は、絵の幅を狭くして外側の面に回す
    o, n = [], {}
    for (i, q), uv in zip(lk, strips(len(lk), v0, v1, w, u0, u1)):
        m = build(q, uv, tag)
        n[i] = n.get(i, -1) + 1
        m.dark, m.parent, m.order = q.get('dark', 0), i, n[i]                       # order = 同じ面の中の、何番目の刃か
        o.append(m)
    return o


def bangs():
    return sheets(_bangs(), BANG_A)


def sides():
    return sheets(_sides(), SIDE_A, 1.0)


def backs():
    """長い後ろ髪: 外側と 2 枚目の層は左の大きな場所、内側の層と巻く束は右下。"""
    b = _back()
    deep = [q for q in b if isinstance(q, dict) and q.get('dark') == 2]
    rest = [q for q in b if not (isinstance(q, dict) and q.get('dark') == 2)]
    under = [q for q in rest if isinstance(q, dict) and q.get('dark') == 1]
    rest = [q for q in rest if isinstance(q, list)] + [under] + [q for q in rest if isinstance(q, dict) and not q.get('dark')]      # 親の番号: 0 = 外側、1 = 2 枚目、2〜 = 重ねる毛束
    a, c = sheets(rest, BACK_A, 2.0), sheets([deep] + _flow(), DEEP_A, 2.0)
    for m in c:
        m.flow = 0 < m.parent <= len(FLOW)
        m.parent += 20
    return a + c


def edges_px():
    """前の髪の房の左右のふち（立ち絵の画素）。顔に落ちる影の絵に使う。"""
    return [(to_px(m.sheet['P'][:, 0]), to_px(m.sheet['P'][:, -1])) for m in bangs()]


def soft_normals(m, k=.80):
    """陰影は、房ごとではなく頭と髪全体の丸みで付ける（房ごとに明暗が付くと、1 本ずつが筒に見える）。裏側はそのまま。"""
    p, own = np.asarray(m.v), m.normals()
    q = p.copy()
    q[:, 2] = np.maximum(q[:, 2], 1.43)
    px = unit((q - HC) * np.array([1, .85, .9]))
    d = (own * px).sum(1, keepdims=True)
    w = k * smoothstep(-.25, .25, d)
    m.n = unit(own * (1 - w) + px * w)


def crown(p):
    """てっぺんの起伏（頭の枠）: 分け目に沿って浅くくぼみ、両わきがふっくら盛り上がる。どの房にも同じだけ効くので、重なりは変わらない。"""
    x, z = p[:, 0], p[:, 2]
    bell = lambda c, w: np.exp(-((x - c) / w) ** 2)
    o = p.copy()
    o[:, 2] += (.0042 * bell(-.022, .026) - .0040 * bell(.0175, .0110) + .0016 * bell(.046, .016)) * smoothstep(1.535, 1.588, z)
    return o


THIN = .66                                      # 前髪と横の房の輪郭線の細さ


def hair_parts():
    b, s, k = (Mesh('ST_Hair_' + n, 'M_ST_Hair') for n in ('Bangs', 'Sides', 'Back'))
    for o, q in ((b, bangs()), (s, sides()), (k, backs())):
        for m in q:
            m.attrs['flow'] = np.full(len(m.v), m.parent - 20.0 if getattr(m, 'flow', False) else 0.0)       # 左右へ流れる束の番号（自分の揺れの骨に付ける）
            o.join(m)
    c = hair_base()
    for q in (b, s, c, k):
        q.v = crown(np.asarray(q.v, float)).tolist()
        soft_normals(q)
    for q in (b, s):
        q.attrs['outline'] = q.attrs['outline'] * THIN * smoothstep(.10, .30, q.attrs['t'])
    k.attrs['outline'] = k.attrs['outline'] * .8 * smoothstep(.05, .16, k.attrs['t'])                        # てっぺんの合わせ目には線を出さない
    return dict(ST_Hair_Base=c, ST_Hair_Bangs=b, ST_Hair_Sides=s, ST_Hair_Back=k)
