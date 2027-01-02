"""ウインドブレーカーと、その中の白い T シャツ。

身頃は前の開き（ファスナー）から背中を回る 1 枚の格子。わきの高さから上は前後に分かれ、肩の線でつながる。
空いた輪（袖ぐり）から袖の筒が続き、首の線から襟が立つ。袖は立ち絵の左右それぞれの輪郭から作る。
"""
import numpy as np
from srkit import *

NF, NB, NS, K = 14, 14, 4, 14            # 前・後ろ（片側）・わきの下の辺の数、わきから肩までの行の数
MID = 630.5                              # 立ち絵での上着の中心線


def tab(t, z):
    a = np.array(t)
    return pchip(a[:, 0], a[:, 1], z)


_W = [(.843, .1475), (.870, .1480), (.896, .1470), (.906, .1480), (.920, .1535), (.938, .1550), (.960, .1510), (.990, .1420), (1.030, .1345), (1.080, .1310), (1.121, .1310)]
_F = [(.843, -.1120), (.870, -.1130), (.896, -.1140), (.906, -.1165), (.920, -.1240), (.938, -.1270), (.960, -.1240), (.990, -.1200), (1.030, -.1185), (1.080, -.1185), (1.121, -.1175)]
_B = [(.843, .0905), (.870, .0900), (.896, .0880), (.906, .0895), (.920, .0960), (.938, .0990), (.960, .0980), (.990, .0955), (1.030, .0925), (1.080, .0895), (1.121, .0890)]
# 前の開きの、中心線からの幅（下は閉じている）
_OPEN = [(.843, .0), (.955, .0), (.962, .0012), (.985, .0085), (1.048, .0240), (1.105, .0370), (1.150, .0490), (1.194, .0620), (1.247, .0820)]


def section(z, phi, grow=0.0):
    z, phi = np.broadcast_arrays(np.asarray(z, float), np.asarray(phi, float))
    w, f, b = tab(_W, z) + grow, tab(_F, z) - grow, tab(_B, z) + grow
    c, s = np.cos(phi), np.sin(phi)
    n = 2.45
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    ym = .006
    return np.stack([w * c * r, ym - np.where(s > 0, ym - f, b - ym) * s * r, z], -1)


ROWS = np.array([.843, .8480, .872, .896, .9035, .912, .926, .940, .956, .974, .996, 1.022, 1.050, 1.080, 1.102, 1.121])


def body_rows():
    """わきより下の行。列は 右前のファスナー → 右わき → 背中 → 左わき → 左前。返すのは左半分（前 → 背中）。"""
    P = []
    for z in ROWS:
        x0 = float(tab(_OPEN, z))
        # x0 になる角度
        ph = np.linspace(np.pi * .25, np.pi / 2, 400)
        xs = section(z, ph)[:, 0]
        p0 = np.interp(x0, xs[::-1], ph[::-1])
        pf = np.radians(24)
        a = np.r_[np.linspace(p0, pf, NF + 1), np.linspace(pf, -np.radians(20), NS + 1)[1:], np.linspace(-np.radians(20), -np.pi / 2, NB + 1)[1:]]
        P.append(section(z, a))
    return np.array(P)


# すそのゴムの上の寄せじわの谷。前の開き 0 → 背中の中心 1 の割合（0 = 本人の左、1 = 右）
GATHER = {0: (.075, .190, .312, .430, .545, .665, .780, .905), 1: (.052, .165, .290, .412, .530, .640, .765, .890)}


def gather(P, mir):
    """すその切り替えのすぐ上で、布が寄ってふくらむ（動かす量）。"""
    f = np.linspace(0, 1, P.shape[1])
    e = np.r_[-GATHER[mir][0], GATHER[mir], 2 - GATHER[mir][-1]]
    i = np.clip(np.searchsorted(e, f) - 1, 0, len(e) - 2)
    x = (f - e[i]) / (e[i + 1] - e[i])
    h = np.sin(np.pi * x) ** .75 - .60
    z = P[..., 2]
    env = smoothstep(.9040, .9150, z) * (1 - smoothstep(.930, .992, z))
    n = unit(P * [1, 1, 0] - [0, .006, 0])
    return n * (.0042 * env * h[None])[..., None]


def coons(b, t, l, r):
    """4 辺から面を張る。b, t: 下と上の辺（列の並び）、l, r: 左と右の辺（行の並び）。"""
    n, m = len(b) - 1, len(l) - 1
    u, v = np.linspace(0, 1, n + 1)[None, :, None], np.linspace(0, 1, m + 1)[:, None, None]
    c = (1 - v) * b[None] + v * t[None] + (1 - u) * l[:, None] + u * r[:, None]
    return c - ((1 - u) * (1 - v) * b[0] + u * (1 - v) * b[-1] + (1 - u) * v * t[0] + u * v * t[-1])


SH = np.array([.1775, .0170, 1.1990])                       # 袖ぐりの頂点（肩の落ちた所）
NK_F = np.array([.0820, -.0780, 1.2470])                    # 襟の付け根の前の端
NK_S = np.array([.0690, .0150, 1.2980])                     # 首の横
NK_B = np.array([.0000, .0660, 1.3010])                     # 首の後ろ


def upper(P):
    low = P[-1]
    fr, bk = low[:NF + 1], low[NF + NS:]
    h = NF // 2
    # 上の辺: 襟の付け根（前の端 → 首の横）と、肩の線（首の横 → 袖ぐりの頂点）
    neck_f = spline(np.array([NK_F, [.0815, -.0480, 1.2680], [.0765, -.0140, 1.2870], NK_S]), h + 1)
    sh = spline(np.array([NK_S, [.0900, .0153, 1.2922], [.1090, .0156, 1.2856], [.1265, .0160, 1.2780], [.1411, .0165, 1.2670], [.1510, .0168, 1.2540], [.1600, .0170, 1.2370], SH]), h + 1)   # 立ち絵の肩の線（左右の平均）
    neck_b = spline(np.array([NK_S, [.0550, .0420, 1.3000], [.0300, .0600, 1.3005], NK_B]), h + 1)
    top_f = np.vstack([neck_f, sh[1:]])
    top_b = np.vstack([sh[::-1], neck_b[1:]])
    v = np.linspace(0, 1, K + 1)
    zz = low[0, 2] + (NK_F[2] - low[0, 2]) * v
    edge = np.array([[float(tab(_OPEN, z)), 0, z] for z in zz])
    edge[:, 1] = pchip([1.121, 1.150, 1.194, 1.247], [low[0, 1], -.1140, -.1030, NK_F[1]], zz)
    A = lambda p, q, m: spline(np.array([p, m, q]), K + 1)
    arm_f = A(fr[-1], SH, np.array([.1480, -.0420, 1.1630]))
    arm_b = A(bk[0], SH, np.array([.1490, .0700, 1.1660]))
    mid = spline(np.array([bk[-1], [0, .0905, 1.170], [0, .0880, 1.225], [0, .0790, 1.270], NK_B]), K + 1)
    F = coons(fr, top_f, edge, arm_f)
    B = coons(bk, top_b, arm_b, mid)
    # 胸と肩甲骨の丸み
    u = np.linspace(0, 1, NF + 1)
    bf = np.sin(np.pi * np.clip(v, 0, 1))[:, None] * np.sin(np.pi * u)[None]
    F = F + bf[..., None] * np.array([.0, -.0120, .0030])
    B = B + bf[..., None] * np.array([.0, .0100, .0030])
    return F, B


# ---------- 袖（立ち絵の画素。絵の左の袖と右の袖を別々に読む） ----------
SLEEVE_L = dict(          # 絵の左 = 本人の右
    O=[(433, 512), (412, 556), (390, 606), (370, 648), (350, 676), (329, 700), (313, 726), (309, 756), (306, 784), (288, 801), (271, 814), (277, 836), (268, 850), (272, 866), (256, 884), (238, 903)],
    I=[(494, 592), (500, 630), (502, 668), (491, 704), (478, 727), (464, 755), (450, 778), (440, 803), (430, 824), (412, 838), (393, 846), (389, 868), (364, 880), (338, 903), (313, 923), (286, 942)])
SLEEVE_R = dict(
    O=[(836, 510), (860, 562), (882, 612), (905, 653), (928, 678), (944, 702), (950, 730), (956, 759), (984, 769), (990, 798), (994, 820), (1008, 830), (1004, 850), (1003, 868), (1013, 886), (1024, 903)],
    I=[(772, 592), (766, 630), (764, 668), (776, 704), (789, 735), (800, 768), (816, 792), (834, 810), (856, 821), (862, 848), (878, 862), (905, 870), (914, 889), (938, 901), (958, 922), (981, 941)])
SY = np.array([.0170, .0180, .0190, .0200, .0205, .0205, .0195, .0180, .0165, .0145, .0125, .0105, .0085, .0052, .0022, -.0002])       # 奥行きの中心（そで口は、親指の付け根のふくらみに合わせて前へ寄せる）
SD = np.array([.0580, .0625, .0650, .0665, .0680, .0695, .0690, .0670, .0640, .0600, .0590, .0520, .0500, .0370, .0342, .0336])       # 奥行きの半分
CUFF = 13                               # 袖口の切り替えの位置（輪郭の点の番号）
# 袖のしわの谷: 側 → [(外側の位置, 内側の位置)]。立ち絵の輪郭のくびれから読んだ。谷と谷の間は、丸くふくらんだ布になる
VALLEY = {1: [(6.9, 8.0), (9.9, 11.0)], -1: [(8.0, 6.3), (11.1, 9.9)]}
PUFF = (.0040, .0090, .0078)            # 谷から山までの奥行き（上腕・ひじの下・袖口の上）
PARTS_S = (13, 11, 10, 6)               # 行の数: 袖ぐり → 谷 1 → 谷 2 → 袖口の切り替え → 袖口


def _cr(a, q):
    """番号 q の位置を通るなめらかな曲線（Catmull-Rom）。"""
    a = np.vstack([2 * a[0] - a[1], a, 2 * a[-1] - a[-2]])
    i = np.clip(np.floor(q).astype(int), 0, len(a) - 4)
    t = (q - i)[:, None]
    p0, p1, p2, p3 = a[i], a[i + 1], a[i + 2], a[i + 3]
    return .5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2 + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)


def puff(x):
    """谷から谷までの布のふくらみ（0〜1）。谷では鋭く折れ、山は下寄り（布は重さで下へたまる）。"""
    return np.sin(np.pi * np.clip(x, 0, 1) ** 1.25) ** .62


def sleeve_rows(side, th):
    """袖の節の位置 q（行, 列）。谷の線がちょうど節に乗るように、外側と内側で少しずつずらす。"""
    k = (1 - np.cos(th)) / 2                                          # 0 = 外側、1 = 内側
    line = [np.zeros_like(k)] + [a * (1 - k) + b * k for a, b in VALLEY[side]] + [np.full_like(k, CUFF), np.full_like(k, 15.0)]
    rows = [line[0]]
    for i, n in enumerate(PARTS_S):
        t = np.linspace(0, 1, n + 1)[1:]
        c = (.0, .45, .45, .0)[i]
        t = t - c * np.sin(2 * np.pi * t) / (2 * np.pi)               # 谷の近くを細かく
        if i == 0:                                                     # 袖ぐりから: 下の端だけ細かく
            t = 1 - (1 - t) ** 1.18
        rows += [line[i] * (1 - x) + line[i + 1] * x for x in t]
    return np.array(rows), np.array(line)


def sleeve(side, ring):
    """side: +1 本人の左（絵の右）、-1 右。ring は袖ぐりの輪（頂点 → 前 → わきの下 → 後ろ）。"""
    d = SLEEVE_R if side > 0 else SLEEVE_L
    O, I = np.array(d['O'], float), np.array(d['I'], float)
    to = lambda p, y: np.column_stack([from_px(p[:, 0] + (634 - MID), p[:, 1], y)])
    # 輪郭線の太さの分だけ内へ
    dr = unit(I - O)
    n = len(O)
    q = np.linspace(0, n - 1, 601)
    o, i, yd = _cr(to(O + dr * 2.5, SY), q), _cr(to(I - dr * 2.5, SY), q), pchip(np.arange(n), SD, q)
    o[:, 0], i[:, 0] = np.abs(o[:, 0]), np.abs(i[:, 0])
    # 始まりを袖ぐりの輪に合わせ、ずれは肩からひじの手前までで消す
    fade = (1 - smoothstep(0, 5.5, q))[:, None]
    o = o + (ring[0] * [1, 0, 1] - o[0] * [1, 0, 1]) * fade
    lo = ring[K + NS // 2]
    i = i + (lo * [1, 0, 1] - i[0] * [1, 0, 1]) * fade
    c0 = (o[0] + i[0]) / 2
    N = len(ring)
    # 輪の角度: 0 = 外、前まわりで 180 度 = 内
    k = np.arange(N)
    th = np.where(k <= K, np.pi * .84 * k / K, np.where(k <= K + NS, np.pi * (.84 + .32 * (k - K) / NS), np.pi * (1.16 + .84 * (k - K - NS) / K)))
    Q, line = sleeve_rows(side, th)
    rows = []
    cs, sn = np.cos(th), np.sin(th)
    m = 2.25
    r = (np.abs(cs) ** m + np.abs(sn) ** m) ** (-1 / m)
    for qr in Q[1:]:
        oo, ii = (np.stack([np.interp(qr, q, e[:, a]) for a in range(3)], -1) for e in (o, i))
        c, u = (oo + ii) / 2, (oo - ii) / 2
        # ふくらみ: 谷と谷の間で前後へ丸く張り出す。輪郭（外と内）は立ち絵の線のまま
        w = np.zeros(N)
        for e, (a, b) in enumerate(zip(line[:-2], line[1:-1])):
            x = (qr - a) / (b - a)
            f = puff(x) if e else np.where(x > .5, puff(x), 1.0)
            w += np.where((x >= 0) & (x <= 1) if e == 0 else (x > 0) & (x <= 1), PUFF[e] * (f - .62) * (smoothstep(.45, .85, x) if e == 0 else 1), 0)
        u = u * (1 + .36 * w / np.linalg.norm(u, axis=1))[:, None]              # 輪郭のくびれも、谷の線で少し折る
        w = w * (.25 + .75 * np.abs(sn))
        p = c + u * (cs * r)[:, None] + np.array([0, -1.0, 0]) * ((np.interp(qr, q, yd) + w) * sn * r)[:, None]
        g = ((1 - smoothstep(0, 3.2, qr)) ** 1.2 * (qr < 3.2))[:, None]        # 袖ぐりの輪からなめらかに移る
        rows.append(p * (1 - g) + (ring + (c - c0)) * g)
    return np.array(rows), th, Q


def jacket():
    m = Mesh('SR_Jacket', 'M_SR_Jacket')
    P = body_rows()
    F, B = upper(P)
    hc = P.shape[1]                                              # 片側の列の数
    R = len(ROWS)
    side_len = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[-1], axis=0), axis=1))]
    side_len /= side_len[-1]
    # u: 右前 0.005 → 背中 0.3225 → 左前 0.64
    uL = lambda c: .640 - .3175 * side_len[c]
    uR = lambda c: .005 + .3175 * side_len[c]
    h = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P[:, 0], axis=0), axis=1))]
    top = h[-1] + .150
    v_low = .30 + .695 * h / top
    v_up = np.linspace(v_low[-1], .995, K + 1)
    ids = {}
    info = dict(outer={}, ring={}, cuff={}, edge={}, sleeve={}, sq={}, sv={})

    def vert(key, p):
        if key not in ids:
            ids[key] = len(m.v)
            m.v.append(list(map(float, p)))
        return ids[key]
    X = np.array([-1, 1, 1.0])

    def quad(ks, uv, mir):
        if mir:
            ks, uv = ks[::-1], uv[::-1]
        m.f.append(ks)
        m.uv.append(uv)
        m.m.append(0)
    for mir in (0, 1):
        s = (lambda p: p * X) if mir else (lambda p: p)
        u = uR if mir else uL
        nm = lambda r, c: ('b', r, c, mir if c < hc - 1 else 2)
        G = gather(P, mir)
        # 下の格子
        for r in range(R):
            for c in range(hc):
                vert(nm(r, c), s(P[r, c] + G[r, c]))
        for r in range(R - 1):
            for c in range(hc - 1):
                quad([ids[nm(r, c)], ids[nm(r, c + 1)], ids[nm(r + 1, c + 1)], ids[nm(r + 1, c)]],
                     [(u(c), v_low[r]), (u(c + 1), v_low[r]), (u(c + 1), v_low[r + 1]), (u(c), v_low[r + 1])], mir)
        # 上: 前と後ろ。肩の線は共有
        def fn(r, c):
            return nm(R - 1, c) if r == 0 else ('f', r, c, mir)

        def bn(r, c):
            if r == 0:
                return nm(R - 1, NF + NS + c)
            if r == K and c <= NB // 2:
                return ('f', K, NF - c, mir)                       # 肩の線
            return ('k', r, c, mir if c < NB else 2)
        for r in range(1, K + 1):
            for c in range(NF + 1):
                vert(fn(r, c), s(F[r, c]))
        for r in range(1, K + 1):
            for c in range(NB + 1):
                k = bn(r, c)
                if k[0] == 'f' and c == 0:
                    pass
                vert(k, s(B[r, c]))
        for r in range(K):
            for c in range(NF):
                quad([ids[fn(r, c)], ids[fn(r, c + 1)], ids[fn(r + 1, c + 1)], ids[fn(r + 1, c)]],
                     [(u(c), v_up[r]), (u(c + 1), v_up[r]), (u(c + 1), v_up[r + 1]), (u(c), v_up[r + 1])], mir)
            for c in range(NB):
                a = NF + NS + c
                quad([ids[bn(r, c)], ids[bn(r, c + 1)], ids[bn(r + 1, c + 1)], ids[bn(r + 1, c)]],
                     [(u(a), v_up[r]), (u(a + 1), v_up[r]), (u(a + 1), v_up[r + 1]), (u(a), v_up[r + 1])], mir)
        # 袖ぐりの輪: 頂点 → 前 → わきの下 → 後ろ
        ring = [fn(r, NF) for r in range(K, -1, -1)] + [nm(R - 1, NF + j) for j in range(1, NS + 1)] + [bn(r, 0) for r in range(1, K)]
        ri = [ids[k] for k in ring]
        rp = np.asarray(m.v)[ri] * (X if mir else 1)
        S, th, Q = sleeve(-1 if mir else 1, rp)
        cuff_row = sum(PARTS_S[:3])                                   # 袖口の切り替えの行
        N = len(ri)
        L0 = np.r_[0, np.cumsum(np.linalg.norm(np.diff(np.concatenate([rp[None], S])[:, 0], axis=0), axis=1) + np.linalg.norm(np.diff(np.concatenate([rp[None], S])[:, N // 2], axis=0), axis=1))]
        L0 /= L0[-1]
        v0, v1 = (.505, .995) if mir else (.010, .490)
        sv = v1 - (v1 - v0) * L0
        su = .665 + .330 * np.linspace(0, 1, N + 1)
        prev = ri
        ol = [ids[('f', K, c, mir)] for c in range(NF // 2, NF + 1)]
        first = len(m.v)
        for r in range(len(S)):
            idx = [len(m.v) + i for i in range(N)]
            if r + 1 <= cuff_row:
                ol.append(idx[0])
                info['cuff'][mir] = idx + idx[:1]
            m.v.extend(s(S[r]).tolist())
            for i in range(N):
                j = (i + 1) % N
                quad([prev[i], prev[j], idx[j], idx[i]], [(su[i], sv[r]), (su[i + 1], sv[r]), (su[i + 1], sv[r + 1]), (su[i], sv[r + 1])], mir)
            prev = idx
        info['outer'][mir], info['ring'][mir] = ol, ri + ri[:1]
        # 袖口の折り返し
        cu = S[-1]
        cc, ax = cu.mean(0), unit(S[-1].mean(0) - S[-3].mean(0))
        rd = unit(cu - cc)
        for inn, ad in ((.0012, .0014), (.0032, .0008), (.0040, -.0060), (.0042, -.0220)):
            idx = [len(m.v) + i for i in range(N)]
            m.v.extend(s(cu - rd * inn + ax * ad).tolist())
            for i in range(N):
                j = (i + 1) % N
                quad([prev[i], prev[j], idx[j], idx[i]], [(su[i], v0 - .004)] * 2 + [(su[i], v0 - .006)] * 2, mir)
            prev = idx
        info['sleeve'][mir] = (first, len(m.v), N)                    # 袖の頂点の範囲と、1 周の数
        info['sq'][mir] = Q                                           # 節の位置（行, 列）
        info['sv'][mir] = [sv[sum(PARTS_S[:i])] for i in range(1, 4)]  # 谷 1・谷 2・袖口の切り替えの、絵の縦の位置
        # すその折り返し
        hr = [ids[nm(0, c)] for c in range(hc)]
        prev = hr
        p0 = P[0]
        rd = unit(p0 * [1, 1, 0])
        for t_, (inn, ad) in enumerate(((.0012, -.0016), (.0045, -.0010), (.0058, .0060), (.0062, .0300))):
            row = []
            for c in range(hc):
                row.append(vert(('h', t_, c, mir if c < hc - 1 else 2), s(p0[c] - rd[c] * inn + np.array([0, 0, ad]))))
            for c in range(hc - 1):
                quad([prev[c], row[c], row[c + 1], prev[c + 1]], [(u(c), .294)] * 2 + [(u(c + 1), .294)] * 2, mir)
            prev = row
    # ---- 前身頃の裏地（開いた前から見える内側。1 色） ----
    Vn = m.normals()
    if Vn[ids[('b', 12, 5, 0)]][1] > 0:
        Vn = -Vn
    Vp = np.asarray(m.v)
    for mir in (0, 1):
        nm = lambda r, c: ('b', r, c, mir if c < hc - 1 else 2)
        cl_ = list(range(0, NF - 3))
        rows_ = [[ids[nm(r, c)] for c in cl_] for r in range(1, R)] + [[ids[('f', r, c, mir)] for c in cl_] for r in range(1, K)] + [[ids[('f', K, c, mir)] for c in cl_]]
        yoke = [[ids[('f', r, c, mir)] for c in range(NF - 4, NF + 1)] for r in range(4, K + 1)]          # 肩の近く
        back = [[ids[('f', K, NF - c, mir) if r == K and c <= NB // 2 else ('k', r, c, mir if c < NB else 2)] for c in range(NB + 1)] for r in range(3, K + 1)]  # 背中の上の方（襟もとのすきまから見える）
        for rs in (rows_, yoke, back):
            prev = None
            for rw in rs:
                idx = [len(m.v) + i for i in range(len(rw))]
                q = Vp[rw]
                near = smoothstep(1.150, 1.215, q[:, 2]) * (1 - smoothstep(.004, .022, np.linalg.norm(q - q[0], axis=1))) if rs is rows_ else np.zeros(len(rw))
                m.v.extend((q - Vn[rw] * (.0045 - .0040 * near)[:, None]).tolist())
                info.setdefault('thin', []).extend(idx)                # 裏地の線の殻は、前立てより手前に出てとげに見える
                if prev:
                    for i in range(len(rw) - 1):
                        quad([prev[i + 1], prev[i], idx[i], idx[i + 1]], [(.6490, .40)] * 4, mir)
                prev = idx
        # 袖ぐりの穴をふさぐ裏地（ないと、開いた前から、袖の中に表の絵が見える）
        q = Vp[info['ring'][mir][:-1]]
        N, inn = len(q), np.array([1.0 if mir else -1.0, 0, 0])
        ra, rb = ([len(m.v) + i + j * N for i in range(N)] for j in (0, 1))
        m.v.extend((q + inn * .0030).tolist() + (q * .5 + q.mean(0) * .5 + inn * .0080).tolist())
        info['thin'] += ra + rb
        for i in range(N):
            j = (i + 1) % N
            quad([ra[i], ra[j], rb[j], rb[i]], [(.6490, .40)] * 4, mir)
        for i in range(1, N // 2 - 1):
            quad([rb[i], rb[i + 1], rb[N - i - 1], rb[N - i]], [(.6490, .40)] * 4, mir)
        for i in (0, N // 2 - 1):                                         # 両はしは三角
            quad([rb[i], rb[i + 1], rb[(N - i) % N] if i else rb[N - 1]], [(.6490, .40)] * 3, mir)
    # ---- 襟: 首の線（右前 → 背中 → 左前）から立ち上がり、内側へ折り返す ----
    h2 = NF // 2
    nk = [('f', K, c, 1) for c in range(h2 + 1)] + [('k', K, c, 1 if c < NB else 2) for c in range(h2 + 1, NB + 1)]
    nk += [('k', K, c, 0) for c in range(NB - 1, h2, -1)] + [('f', K, c, 0) for c in range(h2, -1, -1)]
    ni = [ids[k] for k in nk]
    base = np.asarray(m.v)[ni]
    half = np.array([[.1100, -.0820, 1.2935], [.0890, -.0620, 1.3160], [.0665, -.0340, 1.3360], [.0600, .0080, 1.3455], [.0450, .0500, 1.3505], [.0, .0690, 1.3540]])
    hs = spline(half, len(ni) // 2 + 1)
    topc = np.vstack([hs * X, hs[::-1][1:]])
    M = len(ni)
    cen = np.array([0, .0100, 0])
    rows, V = [], []
    mid_out = lambda t: base * (1 - t) + topc * t
    outw = unit((topc - cen) * [1, 1, 0])
    for t in (.16, .36, .60, .84, 1.0):
        rows.append(mid_out(t) + outw * (.0030 * np.sin(np.pi * t))[..., None] if np.ndim(t) else mid_out(t) + outw * (.0032 * np.sin(np.pi * t)))
        V.append(.035 + .115 * t)
    inn = outw.copy()
    rows.append(topc - inn * .0020 + [0, 0, .0016]); V.append(.156)
    rows.append(topc - inn * .0042 + [0, 0, .0002]); V.append(.160)
    # 内側の面: 前の端から内へ折れて、正面を向く（立ち絵の、開いた襟の内側）
    ib = np.array([[.0815, -.0775, 1.2470], [.0640, -.0690, 1.2520], [.0590, -.0400, 1.2680], [.0600, .0060, 1.2850], [.0470, .0460, 1.2920], [.0, .0610, 1.2940]])
    ihs = spline(ib, len(ni) // 2 + 1)
    ibase = np.vstack([ihs * X, ihs[::-1][1:]])
    itop = topc - inn * .0042 + [0, 0, .0002]
    for t in (.80, .55, .28, .02):
        rows.append(ibase * (1 - t) + itop * t); V.append(.160 + .115 * (1 - t))
    w = smoothstep(.90, 1.0, np.abs(np.linspace(-1, 1, M)))               # 前の角は内側の奥へ。ファスナーの横から胸の前へ突き抜けない
    rows.append(ibase + np.stack([-np.sign(ibase[:, 0]) * .0165 * w, .0040 + .0120 * w, np.full(M, -.0180)], 1)); V.append(.290)
    cl = np.r_[0, np.cumsum(np.linalg.norm(np.diff(topc, axis=0), axis=1))]
    cu = .005 + .635 * cl / cl[-1]
    prev = ni
    pv = .035
    coll = [ni]
    for p, v in zip(rows, V):
        idx = [len(m.v) + i for i in range(M)]
        m.v.extend(p.tolist())
        for i in range(M - 1):
            quad([prev[i], prev[i + 1], idx[i + 1], idx[i]], [(cu[i], pv), (cu[i + 1], pv), (cu[i + 1], v), (cu[i], v)], 1)
        prev, pv = idx, v
        coll.append(idx)
    # ---- 前のふちの見返し（内側へ折った細い帯）: すそ → 襟の先 ----
    V3 = np.asarray(m.v)
    for mir in (0, 1):
        nm = lambda r, c: ('b', r, c, mir if c < hc - 1 else 2)
        e = [ids[nm(r, 0)] for r in range(R)] + [ids[('f', r, 0, mir)] for r in range(1, K + 1)] + [q[0 if mir else -1] for q in coll[1:6]]
        info['edge'][mir] = e
        g = [ids[nm(r, 1)] for r in range(R)] + [ids[('f', r, 1, mir)] for r in range(1, K + 1)] + [q[1 if mir else -2] for q in coll[1:6]]
        p, d = V3[e], unit(V3[g] - V3[e])
        n = unit(np.cross(np.gradient(p, axis=0), d)) * (1 if mir else -1)
        if (n[:, 1] > 0).mean() > .5:
            n = -n
        prev = e
        thin = info.setdefault('thin', [])
        thin += e               # ファスナーの帯に隠れる所。輪郭線の殻が帯の横からのぞくので、線をなくす
        nb = R + K                                                    # 襟には自分の内側の面があるので、見返しは襟の下まで
        for a, b in ((-.0006, .0024), (.0040, .0044), (.0200, .0050)):
            idx = [len(m.v) + i for i in range(nb)]
            thin += idx
            m.v.extend((p + d * a - n * b * (1 - .8 * smoothstep(1.150, 1.215, p[:, 2:])))[:nb].tolist())
            for i in range(nb - 1):
                quad([prev[i], prev[i + 1], idx[i + 1], idx[i]], [(.6490, .40)] * 4, mir)
            prev = idx
        # ファスナーより内側に見える帯（前立て）。開いている所だけ。立ち絵では襟の内側の布と 1 枚に続くので、上の端は
        # 襟の布の下の端とぴったり重ねる（ずれると、境目に段・切れはし・暗いすき間が見える）
        o0 = R - 7
        pp, nf = p[o0:R + K], n[o0:R + K]
        w = pchip([.93, .960, 1.05, 1.107, 1.164, 1.190, 1.216, 1.247], [.0010, .0015, .0032, .0046, .0078, .0112, .0154, .0204], pp[:, 2])
        ins = np.array([1.0 if mir else -1.0, 0, 0])
        cv = np.array([[V3[coll[r][i if mir else -1 - i]] for i in range(5)] for r in range(8, 13)])   # 襟の内側の布の前の端（8〜12 段目）
        cn = unit(np.cross(np.gradient(cv, axis=1), np.gradient(cv, axis=0)))
        cn *= np.where((cn * [1.0 if mir else -1.0, -1.0, 0]).sum(-1) > 0, 1, -1)[..., None]     # 表は、首と正面を向く
        cloth = lambda r, i, o: cv[r - 8, i] - cn[r - 8, i] * o                                         # 布の表から o だけ裏
        k = smoothstep(1.180, 1.247, pp[:, 2])[:, None]
        cols = [pp - nf * .0016 + ins * .0008]
        # 布の表（2 列）・内のふち・裏へ折った先。内のふちは、襟の布が首のほうへ回り込む所（3 列目）へなめらかに続ける
        # 折った先は 3 mm 外へ戻す（まっすぐ奥へ折ると、正面から見て輪郭線と布の間が開く）
        for i, back, ww, out in ((1, 0, .50, 0), (2, .0022, .82, 0), (3, .0050, 1.0, 0), (3, .0110, 1.0, .0030)):
            flat = -nf * (.0022 if i == 1 else .0010) + ins * (w * ww - out)[:, None] + [0, back, 0]
            top = cloth(11, i, .0012 if back > .010 else 0) - pp[-1]                                   # 上の端は、襟の布の下の端と同じ点
            cols.append(pp + flat * (1 - k) + top * k)
        cols[0] += (cloth(11, 0, 0) - cols[0][-1]) * k
        N = len(cols[0])
        tt = np.linspace(0, 1, N)
        # 表の 4 列と、裏へ折った 2 列（内のふちは、表と折り返しで別の点。輪郭線の殻が横へ出て、布と線の間にすき間ができない）
        rw = []
        for q in (*cols[:4], cols[3], cols[4]):
            rw.append([len(m.v) + i for i in range(N)])
            m.v.extend(q.tolist())
        thin += [i for q in rw[:4] for i in q] + [q[-1] for q in rw[4:]]
        info.setdefault('fade', []).extend((q[-1 - i], w_) for q in rw[4:] for i, w_ in ((1, .25), (2, .6), (3, .85)))   # 縫い目へ向けて細くする
        info.setdefault('flap', {})[mir] = rw
        for ra, rb, ua, ub in ((rw[0], rw[1], .6545, .6572), (rw[1], rw[2], .6572, .6600), (rw[2], rw[3], .6600, .6628), (rw[4], rw[5], .6435, .6470)):
            for i in range(N - 1):
                quad([ra[i + 1], rb[i + 1], rb[i], ra[i]], [(ua, .30 + tt[i + 1] * .65), (ub, .30 + tt[i + 1] * .65), (ub, .30 + tt[i] * .65), (ua, .30 + tt[i] * .65)], mir)
    n = m.normals()
    k = ids[('b', 12, 5, 0)]
    if np.dot(n[k], np.asarray(m.v)[k] * [1, 1, 0]) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    # 襟の内側の前の折り返しは、曲がりが急で光の境目が折れ線になる。光の向きだけ、正面へなだらかにそろえる
    nn, cn = np.zeros((len(m.v), 3)), m.normals()
    c = np.abs(np.linspace(-1, 1, M))
    w = (.88 * smoothstep(.42, .74, c))[:, None]
    for idx in coll[7:]:
        q = cn[idx] * (1 if cn[idx][M // 2, 1] < 0 else -1)               # 首の後ろの内側は、前を向く
        nn[idx] = unit(q * (1 - w) + unit(np.array([0, -1, .30]) + np.linspace(.22, -.22, M)[:, None] * [1, 0, 0]) * w)
    for mir, rw in info['flap'].items():                                 # 前立ても、襟の布と同じ向きにそろえる
        for i, q in enumerate(rw[:4]):
            nn[q] = unit(np.array([.22 if mir else -.22, -1, .30]))
            nn[q[-1]] = nn[coll[11][i if mir else -1 - i]]
        nn[rw[4]], nn[rw[5]] = unit(np.array([1 if mir else -1, -.15, 0])), unit(np.array([.5 if mir else -.5, .85, 0]))
    nn[coll[12]] = unit(np.array([0, .7, -1]))                            # 布の下の端は、奥へ折れた所なので影にする
    e = [idx[i] for idx in coll[11:13] for q in range(4) for i in (q, -1 - q)]
    info['thin'] += e                                                     # 前立てとの境目は縫い目の絵だけ（線の殻を重ねない）
    z = np.linalg.norm(nn, axis=1) < .5                                   # ほかは、布の細かいふくらみをならした向き
    nn[z] = m.soft_normals(16, .8)[z]
    m.n = nn
    m._ids, m._coll = ids, coll
    info['neck'] = ni
    info['total'] = len(m.v)
    m._info = info
    return m


ZIP_U, ZIP_V = (.6432, .6628), (.104, .270)             # ファスナーの絵の場所
PULL_V, PULL_BOX = (.020, .096), (.0100, .0380, .0295)   # 引き手の絵の場所と、写す範囲（幅・高さ・引き手の中心から下のはしまで）
ZIP_ROWS, ZIP_TEETH = 12, 22                            # 絵 1 枚で描く行の数（行ったり来たりで使い回す）と、むしの数


def tri(x):
    return 1 - np.abs((x % 2) - 1)


def zipper(j):
    """ファスナー: ふちに沿う細い帯（むし）と、引き手。"""
    o = Mesh('zip', 'M_SR_Jacket')
    ids = j._ids
    V = np.asarray(j.v)
    import shoes as S
    for mir in (0, 1):
        nm = lambda r: ('b', r, 0, mir)
        e = [ids[nm(r)] for r in range(len(ROWS))] + [ids[('f', r, 0, mir)] for r in range(1, K + 1)] + [q[0 if mir else -1] for q in j._coll[1:6]]
        p = V[e]
        s = -1 if mir else 1
        # 閉じた所は中央に 1 本ずつ寄せ、開いた所はふちに沿わせる
        p = p + np.array([s * -.0004, -.0012, 0])
        nr = np.tile([s * -.12, -1.0, .10], (len(p), 1))
        q = S.strap(p, nr, .0068, .0016, (.6525, .008), len(p) * 2)
        q.mats = ['M_SR_Jacket']
        k = 6                                                         # 断面の点の数（shoes.strap）
        sx = np.array([-1, -.62, 0, .62, 1, 0])
        rows = len(p) * 2
        uv = lambda i: (ZIP_U[0] + (ZIP_U[1] - ZIP_U[0]) * (.5 + .5 * sx[i % k]), ZIP_V[0] + (ZIP_V[1] - ZIP_V[0]) * tri(i // k / ZIP_ROWS)) if i < rows * k else (.6525, .008)
        q.uv = [[uv(i) for i in f] for f in q.f]
        o.join(q)
    # 引き手: すべり金具と、下がる札。角を丸めた板で、表の縁を面取りする
    z = .955
    y = float(section(z, np.pi / 2)[1])
    (u0, u1), (v0, v1) = ZIP_U, PULL_V

    def plate(cy, zc, w, h, t, r):
        a = np.concatenate([np.linspace(0, np.pi / 2, 4) + k * np.pi / 2 for k in range(4)])
        sx, sz = np.sign(np.cos(a + 1e-3)), np.sign(np.sin(a + 1e-3))
        q = np.stack([sx * (w / 2 - r) + r * np.cos(a), np.zeros(16), sz * (h / 2 - r) + r * np.sin(a)], 1)
        b = Mesh('b', 'M_SR_Jacket')
        rings = [q + [0, t / 2, 0], q + [0, -t / 2 + .0006, 0], q * [.86, 1, 1 - .14 * w / h] + [0, -t / 2, 0]]
        c = np.array([0, cy, zc])
        P = np.concatenate(rings + [[[0, -t / 2, 0]]]) + c
        f = [[i + k * 16, (i + 1) % 16 + k * 16, (i + 1) % 16 + (k + 1) * 16, i + (k + 1) * 16] for k in (0, 1) for i in range(16)] + [[32 + i, 32 + (i + 1) % 16, 48] for i in range(16)]
        uv = np.stack([u0 + (u1 - u0) * (.5 + P[:, 0] / PULL_BOX[0]), v0 + (v1 - v0) * (P[:, 2] - (z - PULL_BOX[2])) / PULL_BOX[1]], 1)
        b.add(P, f, uv)
        return S.orient(b)
    o.join(plate(y - .0036, z, .0098, .0150, .0060, .0024))
    o.join(plate(y - .0062, z - .0180, .0082, .0205, .0024, .0030))
    o.attrs['outline'] = np.zeros(len(o.v))                             # 線の殻は布に埋まって途切れるので使わず、絵のふちに描く
    return o


def shirt():
    """白い T シャツ。見えるのは前の開きの中だけなので、袖ぐりは作らず、肩まわりは上着の下で首へすぼめる。"""
    m = Mesh('SR_Shirt', 'M_SR_Shirt')
    N = 48
    ph = np.linspace(0, 2 * np.pi, N, endpoint=False) - np.pi / 2         # 0 列目が後ろ
    sp = np.clip(np.sin(ph), 0, 1)
    sn = np.clip(-np.sin(ph), 0, 1)

    def neck(k):
        """襟ぐり。k = 0 がリブの内側のふち、1 が外側のふち（どちらも立ち絵から読んだ線）。"""
        z = (1.3010 - .0395 * sp ** 1.4) * (1 - k) + (1.2980 - .0505 * sp ** 1.35) * k - .012 * sn
        rx, yf, yb = .0500 + .0125 * k, .0490 + .0110 * k, 0.0480 + .0080 * k
        return np.stack([rx * np.cos(ph), .0020 - np.where(np.sin(ph) > 0, yf, yb) * np.sin(ph), z], -1)
    rows = []
    for z, w, f, b in ((.930, .118, -.098, .070), (.975, .116, -.099, .070), (1.020, .115, -.101, .070), (1.060, .115, -.1035, .070), (1.095, .115, -.1045, .070), (1.125, .114, -.1025, .070)):
        c, s = np.cos(ph), np.sin(ph)
        r = (np.abs(c) ** 2.35 + np.abs(s) ** 2.35) ** (-1 / 2.35)
        rows.append(np.stack([w * c * r, -np.where(s > 0, -f, b) * s * r, np.full(N, z)], -1))
    e = rows[-1]
    nb = neck(1.06)
    for t in (.22, .44, .66, .84, 1.0):
        q = e * (1 - t) + nb * t
        q[:, 2] = e[:, 2] + (nb[:, 2] - e[:, 2]) * (t ** .92)
        q += unit(q * [1, 1, 0]) * (.0060 * np.sin(np.pi * t))
        rows.append(q)
    # 上着に隠れる脇の側は奥へ下げる（腕を前へ回したときに、上着の胸から白く突き抜けないように）
    for i, q in enumerate(rows):
        s = smoothstep(.056, .105, np.abs(q[:, 0])) * (1 - smoothstep(1.215, 1.265, q[:, 2]))
        q[:, 0] *= 1 - .16 * s
        q[:, 1] += np.where(q[:, 1] < .01, .030, -.006) * s
    k = len(rows)
    # 襟（紺のリブ）
    c0 = np.array([0, .002, 1.24])
    for g, o in ((1.0, .0016), (.66, .0030), (.30, .0028), (.04, .0014), (-.02, -.0008)):
        q = neck(g)
        rows.append(q + unit(q - c0) * o)
    q = neck(.0)
    rows.append(q * [.985, .985, 1] + [0, 0, -.0110])
    R = len(rows)
    v = np.r_[np.linspace(.01, .80, k), np.linspace(.84, .99, R - k)]
    uv = np.stack([np.stack([.005 + .99 * np.linspace(0, 1, N + 1), np.full(N + 1, a)], 1) for a in v])
    m.grid(np.array(rows), uv, close_u=True)
    i = 3 * N + 5
    if np.dot(m.normals()[i], np.asarray(m.v)[i] * [1, 1, 0]) < 0:
        m.f = [f[::-1] for f in m.f]
        m.uv = [u[::-1] for u in m.uv]
    # 襟ぐりは首の肌に触れているので、線の殻が肌に埋まって途切れる。輪郭線は使わず、ふちの濃い線を絵に描く（paint_clothes.shirt）
    m.attrs['outline'] = np.where(np.repeat(np.arange(R), len(m.v) // R) >= k - 1, 0.0, 1.0)
    return m


def jacket_parts():
    j = jacket()
    j.attrs['outline'] = np.ones(len(j.v))
    j.attrs['outline'][j._info['thin']] = 0
    for i, w in j._info['fade']:
        j.attrs['outline'][i] = w
    # 前のふちから胸へ折れ曲がる所は、斜めから見ると布の途中に輪郭線が出て、切り込みに見える。ふちに近い列は線をなくす
    # （ここの輪郭は、ファスナーと襟が描く）
    for (t, r, c, _), i in j._ids.items():
        if t == 'f':
            j.attrs['outline'][i] *= max(np.interp(r, [0, 3], [1, 0]), np.interp(c, [6, 9], [0, 1]))
    z = zipper(j)
    j.join(z)
    # わきの前は、腕を前で組むと縮んで重なる。裏返った面でも法線は手前を向くので、
    # 線の殻が布より手前に出て黒い染みになる。ここだけ線をなくす（太さ 0 の殻は布の後ろに回る）
    v = np.asarray(j.v)
    x = np.abs(v[:, 0])
    c = smoothstep(.090, .106, x) * (1 - smoothstep(.160, .178, x)) * smoothstep(1.066, 1.090, v[:, 2]) * (1 - smoothstep(1.214, 1.236, v[:, 2])) * smoothstep(.016, .030, -v[:, 1])
    j.attrs['outline'] = j.attrs.get('outline', np.ones(len(v))) * (1 - c)
    # ひじの内側（列 6〜8、前を向いた側）は、曲げると布が折り重なり、殻が切り傷のような短い線になってのぞく。ここも線をなくす
    for mir in (0, 1):
        a, b, N = j._info['sleeve'][mir]
        r, k = np.divmod(np.arange(b - a), N)
        j.attrs['outline'][a:b] *= 1 - np.interp(r, [4.5, 6, 8.5, 10], [0, 1, 1, 0]) * np.interp(k / N, [.14, .24, .44, .54], [0, 1, 1, 0])
    return dict(SR_Jacket=j, SR_Shirt=shirt())
