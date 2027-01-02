"""目・まつげ・眉・口の中・歯。位置は立ち絵の画素（顔の中心線からの距離 h と縦 py）で決める。"""
import numpy as np
from srkit import *
import head as H

# 目まわりの絵（2048 四方）の割り付け: 左上が原点の割合 (x0, y0, x1, y1)
ATLAS = dict(iris=(.01, .01, .45, .53), sclera=(.47, .01, .99, .37), lash=(.47, .39, .99, .47), brow=(.47, .49, .99, .55),
             lid=(.47, .57, .60, .80), light=(.62, .57, .72, .67), light2=(.74, .57, .84, .67), lash_low=(.62, .69, .84, .75),
             teeth=(.01, .56, .45, .70), mouth=(.01, .72, .45, .99), tongue=(.47, .82, .75, .99),
             spike=(.77, .83, .99, .89), lash_side=(.77, .91, .99, .99),
             fold=(.86, .69, .97, .75),                     # 二重の線
             line=(.86, .57, .97, .65))             # 口の線・唇のふち・鼻の印（下まつげと同じ色。色違いで髪の色にならないように分ける）


def at_uv(region, u, v):
    """区画の中の割合 (u 右, v 下) を UV にする。"""
    x0, y0, x1, y1 = ATLAS[region]
    return np.stack([x0 + (x1 - x0) * np.asarray(u, float), 1 - (y0 + (y1 - y0) * np.asarray(v, float))], -1)


# 目は 4 つの層を、まぶたの奥へ重ねる（近年の 3D モデルの作り。docs/26 の 4 章）:
#   手前から 角膜（透明で、光沢だけが見える。手前へふくらむ） → ハイライト → 虹彩（奥へ浅く凹んだ皿。ひとみは絵） → 白目
# 虹彩は、顔の丸みに沿わせず、外へ少し向いた 1 枚の平らな面（head.PLANE）を土台にする。顔の面に沿わせると、横や斜めから見たときに
# 虹彩が筒のように反り、ひとみが「C」の字に曲がって見える（2026-12-24 の指摘）。皿は、真ん中が平らな放物面で浅くする。
# まぶたのふちのほうを、この面へ寄せてある（head.socket）ので、横や下から見ても、まぶたと目の間にすき間が出ない。
IRIS_C, IRIS_R = H.IRIS_C, H.IRIS_R
DISH = .0014                                    # 虹彩の皿の深さ（ふちから中心まで）
BEHIND = .0008                                  # 白目は虹彩のこれだけ後ろ
NORMAL = unit(np.array([-H.PLANE[0], 1.0, -H.PLANE[1]]))     # 目の面の、奥へ向く法線


def _el(h, py, c, r):
    return np.hypot((np.asarray(h, float) - c[0]) / r[0], (np.asarray(py, float) - c[1]) / r[1])


def _flat(h, py):
    """土台の平らな面の上の点（正面から見て、絵の h・py に重なる所）。"""
    p = H.face_px(h, py)
    y = p[..., 1].copy()
    for _ in range(3):                                              # 奥行きが変わると、同じ画素に重なる x・z も変わる
        k = (H.CAM_DIST + y) / H.CAM_DIST / H.PX_PER_M
        p[..., 0], p[..., 2] = np.asarray(h, float) * k, H.CAM_Z + (H.IMG_CY - np.asarray(py, float)) * k
        y = H.PLANE[0] * p[..., 0] + H.PLANE[1] * p[..., 2] + H.PLANE[2]
    p[..., 1] = y
    return p


def eye_plane(h, py):
    """白目の面。まぶたのふちのすぐ後ろから始まり、虹彩の後ろだけ浅くくぼむ。輪郭の外では、顔の奥へ離れていく。"""
    p = H.face_px(h, py)
    y0 = H.skin_y(p[..., 0], p[..., 2])
    _, off, d, r, _ = H.socket(p[..., 0], p[..., 2], y0)
    y = np.where(d > 0, np.maximum(y0 + off, p[..., 1]), y0 + off) + .0002 + .0005 * np.maximum(d, 0)
    p[..., 1] = y + (1 - smoothstep(1.0, 1.22, r)) * (BEHIND + (DISH + .0003) * np.maximum(1 - r ** 2, 0))
    return p


def iris_plane(h, py):
    """虹彩の面。平らな面に、中心へ向かう浅い皿。"""
    p = _flat(h, py)
    p[..., 1] += DISH * np.maximum(1 - _el(h, py, IRIS_C, IRIS_R) ** 2, 0)
    return p


CORNEA = 1.10                                   # 角膜の大きさ（虹彩のふちを 1 として）


def cornea_plane(h, py):
    """角膜の面。虹彩を覆うレンズ。真ん中が手前へふくらむ。"""
    p = _flat(h, py)
    p[..., 1] -= .0003 + .0013 * np.maximum(1 - (_el(h, py, IRIS_C, IRIS_R) / CORNEA) ** 2, 0)
    return p


SCLERA_H = (20.0, 80.0)                         # 白目の横の範囲（画素）。絵（paint_face）と共通


def sclera():
    m = Mesh('sclera', 'M_ST_Eyes')
    h, py = np.linspace(SCLERA_H[0], SCLERA_H[1], 27), np.r_[218, 223, np.linspace(227, 277, 23), 281, 286] + H.EYE_DY
    hh, pp = np.meshgrid(h, py)
    hc, k = sum(SCLERA_H) / 2, np.clip(1 - (np.abs(pp - 250 - H.EYE_DY) / 43) ** 2.2, .05, 1) ** (1 / 2.2)     # 四すみは要らない（目の外の下のすみが、細い顔ではほほの横へ突き出る）
    hh = hc + (hh - hc) * k
    uv = at_uv('sclera', (hh - SCLERA_H[0]) / (SCLERA_H[1] - SCLERA_H[0]), np.clip((pp - 227 - H.EYE_DY) / 50, 0, 1))
    m.grid(eye_plane(hh, pp), uv, flip=False)
    # 虹彩の後ろのくぼみも一緒に動かす（動かさないと、視線を振ったときに虹彩が白目に埋まる）。ふちは動かさない
    m.attrs['gaze'] = (1 - smoothstep(1.05, 1.60, _el(hh, pp, IRIS_C, IRIS_R))).ravel()
    return m


def cornea(side=1):
    """透明な角膜。材質 M_ST_Cornea（光沢だけを足す）。UV は 0〜1 の円（光沢の絵 VRM_ST_Cornea の透け方と合わせる）。"""
    lid = spline(H.EYE_TOP, 60)                                    # 上のふちは、まぶたの線まで（越えると、ふちの光がまつげの棚の上に細く出る）
    plane = lambda h, py: cornea_plane(h, np.maximum(py, np.interp(h, lid[:, 0], lid[:, 1]) + .4))
    m = disc(IRIS_C, (IRIS_R[0] * CORNEA, IRIS_R[1] * CORNEA), 32, 5, plane, 0.0, None, side=side, gaze=1.0)
    m.mats = ['M_ST_Cornea']
    return m


def disc(center, radius, n=32, rings=4, plane=None, lift=0.0, region='iris', squash=None, side=1, gaze=0.0):
    """目の層の上の円い板。plane は載せる面、lift は手前への浮き。side=-1 で本人の右目（絵の向きは同じ）。"""
    m = Mesh('disc', 'M_ST_Eyes')
    plane = plane or iris_plane
    t = np.linspace(0, 2 * np.pi, n, endpoint=False)

    def pt(dx, dy):
        hpx, ppx = center[0] + dx * radius[0], center[1] + dy * radius[1]
        p = plane(hpx, ppx)
        p[..., 1] -= lift
        u, v = .5 + dx / 2 * side, .5 + dy / 2
        return p, at_uv(region, u, v) if region else np.stack([u, 1 - v], -1)
    vs, uvs = [], []
    for r in np.linspace(0, 1, rings + 1)[1:]:
        dx, dy = np.cos(t) * r, -np.sin(t) * r
        if squash:
            dx, dy = squash(dx, dy)
        p, u = pt(dx, dy)
        vs.append(p)
        uvs.append(u)
    v = np.vstack(vs)
    uv = np.vstack(uvs)
    f = []
    # 中心は四角形で埋める（極の三角形を作らない）
    for r in range(rings - 1):
        for j in range(n):
            j2 = (j + 1) % n
            f.append([r * n + j, (r + 1) * n + j, (r + 1) * n + j2, r * n + j2])
    q = np.column_stack([np.cos(t) / rings, -np.sin(t) / rings])
    if squash:
        q = np.column_stack(squash(q[:, 0], q[:, 1]))
    nf, extra, _ = cap_quads(np.column_stack([q, np.zeros(n)]), uv[:n])
    base = len(v)
    f += [[i if i < n else i - n + base for i in k] for k in nf]
    if len(extra):
        p, u = pt(extra[:, 0], extra[:, 1])
        v, uv = np.vstack([v, p]), np.vstack([uv, u])
    m.add(v, f, uv)
    m.attrs['gaze'] = np.full(len(v), gaze)
    return m


def cap_quads(ring, uv, push=0):
    """n 個（4 の倍数）の輪の内側を格子の四角形で埋める。戻り値は面と、追加の点・UV。"""
    n = len(ring)
    a = n // 4
    P = np.zeros((a + 1, a + 1, 3))
    U = np.zeros((a + 1, a + 1, 2))
    ids = -np.ones((a + 1, a + 1), int)
    for k in range(a):
        for (i, j), q in (((0, k), k), ((k, a), a + k), ((a, a - k), 2 * a + k), ((a - k, 0), 3 * a + k)):
            P[i, j], U[i, j], ids[i, j] = ring[q], uv[q], q
    s = np.linspace(0, 1, a + 1)
    for A in (P, U):
        for i in range(1, a):
            for j in range(1, a):
                u, w = s[j], s[i]
                A[i, j] = (1 - w) * A[0, j] + w * A[a, j] + (1 - u) * A[i, 0] + u * A[i, a] \
                    - ((1 - u) * (1 - w) * A[0, 0] + u * (1 - w) * A[0, a] + (1 - u) * w * A[a, 0] + u * w * A[a, a])
    ex, eu = [], []
    for i in range(1, a):
        for j in range(1, a):
            ids[i, j] = n + len(ex)
            w = 16 * s[i] * (1 - s[i]) * s[j] * (1 - s[j])
            ex.append(P[i, j] + np.asarray(push) * w)
            eu.append(U[i, j])
    f = [[ids[i, j], ids[i, j + 1], ids[i + 1, j + 1], ids[i + 1, j]] for i in range(a) for j in range(a)]
    return f, np.array(ex).reshape(-1, 3), np.array(eu).reshape(-1, 2)


def strip(top, bot, n, region, front=.0020, back=.0006, u0=0.0, u1=1.0, surf=None):
    """上のふちと下のふちの間の帯を、厚みのある閉じた形にする（まつげ・眉）。"""
    a, b = spline(top, n), spline(bot, n)
    return strip_pts(a, b, region, front, back, u0, u1, surf)


def strip_pts(a, b, region, front, back, u0=0.0, u1=1.0, surf=None, kmin=.15, v=(0.0, 1.0)):
    n = len(a)
    surf = surf or H.face_px
    pa, pb = surf(a[:, 0], a[:, 1]), surf(b[:, 0], b[:, 1])
    t = np.linspace(0, 1, n)
    th = np.linalg.norm(a - b, axis=1)
    k = np.clip(th / max(th.max(), 1e-6), kmin, 1)[:, None]
    mid = surf(*((a + b) / 2).T)
    F = np.array([0, -1.0, 0])
    rows = np.stack([pb - F * back, pb + F * front * .55 * k, mid + F * front * k, pa + F * front * .5 * k, pa - F * back], 1)
    m = Mesh('strip', 'M_ST_Eyes')
    vv = v[0] + (v[1] - v[0]) * np.array([1, .92, .5, .08, 0])
    uv = np.stack([at_uv(region, np.full(5, u0 + (u1 - u0) * q), vv) for q in t], 0)
    # 行 = 長さ、列 = 断面の輪
    r = np.concatenate([rows, rows[:, :1]], 1)
    uv = np.concatenate([uv, uv[:, :1]], 1)
    m.grid(np.transpose(r, (1, 0, 2)), np.transpose(uv, (1, 0, 2)), flip=True)
    for e, fl in ((0, False), (n - 1, True)):
        q = [e + n * i for i in range(5)]
        m.f.append(q if fl else q[::-1])
        m.uv.append([tuple(uv[e, 0])] * 5)
        m.m.append(0)
    m.weld(1e-6)
    return m


# ---------- 上まつげ ----------
# 近年の 3D モデルの目を、いろいろな角度から拡大して見て決めた作り（2026-12-24 の 5 回目の指摘。docs/26 の 2.6）:
#   下の層 = まぶたのふちに沿う、細くて黒い帯。ひさしの先のように、いちばん手前へ張り出す
#   上の層 = その張り出しから、上のまぶたへ戻っていく広い面。縦の陰影は付けず（付けると丸い棒に見える）、色は横にだけゆるく変わる
#   目頭では、2 つの層が 1 つの毛先へ細く集まり、上のふちから細い毛が 1 本だけ分かれる。目尻では、上の層だけが少し先まで伸びる
#   （同じ太さのまま丸く終わると、毛ではなく帯に見える）
#   毛の束 = 2 つの層の境目から、手前・外・上へ伸びる、根元の広い平たい葉

LASH_N, LASH_T = 37, 6                          # 上まつげの点の数と、そのうち目尻から先の数
_LD = lambda *q: H.down(q, H.EYE_DY)
TIP = np.array([-3.2, 1.1])                    # 下の層の目頭の先。目の開きの角から、内へ・上へ（画素）
# 目尻から先（下の層の終わり）の下のふち: 開いた目、閉じた目、笑った目
WING = H.eye((80.6, 249.7), (86.4, 245.8))
WING_CLOSED = H.eye((83.0, 252.9), (88.0, 250.2))
WING_JOY = H.eye((83.8, 258.2), (88.0, 258.8))
# 開いた目の線。点は、まぶたの線の点（目頭の先・EYE_TOP の 2 点目から・WING）と 1 つずつ組になる。
# MID = 2 つの層の境目、TOP = 上の層の上のふち。TAIL は、上の層の先（下の層の先より少し外）
_IN = tuple(np.array(H.EYE_TOP[0]) + TIP)                            # 目頭の先
MID = [_IN] + H.eye((31.2, 255.6), (36.8, 249.2), (45.6, 243.4), (56.2, 240.5), (65.8, 240.3), (72.8, 241.8), (77.8, 243.9), (81.8, 245.1), (86.4, 245.8))
TOP = [_IN] + H.eye((30.4, 254.4), (35.4, 247.2), (44.4, 240.0), (56.4, 235.8), (67.2, 234.8), (75.0, 235.9), (80.8, 237.8), (85.4, 239.6), (90.4, 241.4))


def _lid_run(lid_top, drop):
    """まつげの下のふち: 目頭の先 → まぶたの線 → 目尻の先。"""
    q = np.asarray(lid_top, float)
    shut = drop >= .4
    wing = WING_CLOSED if drop >= .99 else WING_JOY if shut else np.array(WING) + q[-1] - np.array(H.EYE_TOP[-1])
    if shut:                                                        # 閉じた目と笑った目は、線がそのまま先になる
        head = np.vstack([q[:1] + (q[0] - q[1]) * .35, q])
    else:
        head = np.vstack([q[:1] + TIP * (1 - .5 * min(drop / .12, 1)), q[1:]])
    n, nt = LASH_N, LASH_T
    return np.vstack([spline(head, n - nt), spline(np.vstack([q[-1:], wing]), nt + 1)[1:]])


_B0 = _lid_run(H.EYE_TOP, 0)
_AT = [int(np.argmin(np.linalg.norm(_B0 - k, axis=1))) for k in np.vstack([_B0[:1], H.EYE_TOP[1:], WING])]


def _through(points):
    """points を _AT の番号で通る、なめらかな線（帯の点と同じ数）。まぶたの線からの差を補間すると、目尻の角でふちが波打つ。"""
    c = spline(points, 600)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    return at(c, pchip(_AT, [s[np.argmin(np.linalg.norm(c - q, axis=1))] / s[-1] for q in points], np.arange(LASH_N)))


_DM, _DT = (_through(MID) - _B0) * .92, (_through(TOP) - _B0) * .86                       # 大人の目は、帯を少し薄く
_DL = _DM + (np.array(TOP[-1]) - np.array(MID[-1])) * smoothstep(LASH_N - LASH_T - .5, LASH_N - 1, np.arange(LASH_N))[:, None] ** 1.6


def lash_lines(lid_top, drop=0.0):
    """上まつげの 4 本の線: 下のふち（まぶたの線）、下の層の上のふち、上の層の下のふち、上の層の上のふち。drop は閉じる割合。"""
    b = _lid_run(lid_top, drop)
    if drop < .4:
        k = 1 - .8 * drop
        return b, b + _DM * k, b + _DL * k, b + _DT * k
    t = np.r_[0, np.cumsum(np.linalg.norm(np.diff(b, axis=0), axis=1))]                          # 閉じた目と笑った目は、弧に沿う帯
    th = np.interp(t / t[-1], [0, .10, .30, .52, .70, .86, 1], [.2, 2.0, 5.0, 7.0, 6.6, 3.7, .05])       # 手本の閉じた目は、真ん中から外が太い（幅の .11〜.13 倍）
    up = np.array([.10, -1.0]) if drop >= .99 else unit(b - np.array([H.EYE_M[0], 268.0 + H.EYE_DY]))
    m_ = b + up * (th * .42)[:, None]
    return b, m_, m_, b + up * th[:, None]


# 帯の断面: (下のふち 0 → 上のふち 1 の位置, 張り出しに対する浮きの割合, 絵の縦)。None は、まぶたの裏の目の面まで
_SEC_LOW = [(.0, None, 1.0), (.0, .66, .97), (.5, .90, .86), (1.0, 1.0, .72), (1.0, .40, .70)]
_SEC_UP = [(.0, .30, .62), (.0, .86, .60), (.45, .60, .33), (1.0, .16, .03), (.96, -.30, .0)]


def _visor(n, shut=0.0):
    """張り出し（m）。目頭で小さく、目の真ん中から目尻の手前で大きく、先でまた小さい。"""
    t = np.linspace(0, 1, n)
    return pchip([0, .10, .35, .72, .90, 1], np.array([.0004, .0012, .0028, .0034, .0028, .0016]) * (1 - .35 * shut), t)


def _ring(rows, vs, region='lash'):
    """断面の輪（行 = 長さ、列 = 輪）を、両端をふさいだ形にする。頂点の数は形によらず同じ（位置でまとめると、表情の形と数が合わなくなる）。"""
    n, ns = rows.shape[:2]
    uv = np.stack([at_uv(region, np.full(ns, u), np.asarray(vs, float)) for u in np.linspace(0, 1, n)], 0)
    m = Mesh('band', 'M_ST_Eyes')
    m.grid(np.transpose(rows, (1, 0, 2)), np.transpose(np.concatenate([uv, uv[:, :1]], 1), (1, 0, 2)), close_v=True, flip=True)
    for e, fl in ((0, False), (n - 1, True)):
        c = [e + n * i for i in range(ns)]
        m.f.append(c if fl else c[::-1])
        m.uv.append([tuple(uv[e, 0])] * ns)
        m.m.append(0)
    return m


def lash_band(lid_top, drop=0.0):
    """上まつげの 2 つの層。下の層は、まぶたのふちから目の面まで届く棚（下から見ても、肌の色の段が見えない）。"""
    b, m_, l, a = lash_lines(lid_top, drop)
    l = np.where(l[:, 1:] < a[:, 1:], a, l)                                                       # 先で 2 本の線が入れ違わないように
    n = len(b)
    t = np.linspace(0, 1, n)
    shut = min(max(drop, 0) * 2.2, 1)
    V = _visor(n, shut)[:, None]
    deep = ((1 - shut * .6) * smoothstep(-.02, .16, t))[:, None]                                 # 目頭では、棚を浅く
    q = b + unit(b - a - 1e-9) * .80 * smoothstep(0, .10, t)[:, None]                             # まぶたのふちより、わずかに目の側から
    F = np.array([0, 1.0, 0])
    out = -F * (.0020 * smoothstep(.45, .85, t) if drop >= .4 else 0 * t)[:, None]                # 閉じた目・笑った目では、目尻の先が頬に埋まらないように浮かせる
    rows = [H.face_px(*(q * (1 - w) + m_ * w).T) + out + (F * (H.LID + .0008) * deep if up is None else -F * up * V) for w, up, _ in _SEC_LOW]
    o = _ring(np.stack(rows, 1), [v for *_, v in _SEC_LOW])
    # 上の層。下のふちは、下の層の裏へ少しもぐる。目尻の先は、肌から離して浮かせる
    V = V + (.0008 * (1 - .8 * shut) * smoothstep(.86, 1.0, t))[:, None]
    q = l + unit(l - a - 1e-9) * .45 * (smoothstep(.02, .16, t) * smoothstep(.94, .82, t))[:, None]
    end = smoothstep(.90, .985, t)[:, None]                                                        # 先は厚みもなくす（残すと、斜めから見たとき先に細い尾が付いて見える）
    rows = [H.face_px(*(q * (1 - w) + a * w).T) + out - F * (up * (1 - end) + .6 * end) * V for w, up, _ in _SEC_UP]
    o.join(_ring(np.stack(rows, 1), [v for *_, v in _SEC_UP]))
    return o


# 毛の束: (どの線から生えるか, 根元の内の端, 外の端（帯の長さの割合）, 開いた目での根元の真ん中から先まで（外へ, 上へ。画素）, 先の張り出しの足し分（m）,
#         両ふちの内への反り（内のふち, 外のふち）, 絵の場所（None は毛の束の絵、数字は帯の絵の横の位置: 根元 → 先）)
TUFTS = [('mid', .485, .725, (10.8, 4.6), .0040, (.075, .09), None),        # 目尻の手前の、大きな束
         ('top', .165, .245, (-5.2, -2.7), .0006, (-.03, .04), (.13, .04)),
         ('top', .575, .660, (3.6, 5.4), .0014, (.05, .03), (.62, .64))]        # 上のふちの真ん中より外に立つ、とげ（手本の大人の女性の多くにある）
# 閉じた目と笑った目での、大きな束: (生える線, 根元の両端（帯の長さの割合。下のふちから下へ生えるときは逆の順）, 根元の真ん中から先まで（外へ, 下へ）, 先の張り出し)
TUFT_CLOSED = ('low', .755, .600, (8.6, 3.6), .0020)
TUFT_JOY = ('mid', .560, .715, (10.4, -.6), .0026)
TUFT_N, TUFT_C = 8, 5


def tufts(lid_top, drop):
    """帯から分かれて伸びる毛の束。根元が帯に沿って広く、両ふちがわずかに内へ反ってとがる。"""
    b, m_, _, a = lash_lines(lid_top, drop)
    n = len(b)
    t = np.linspace(0, 1, n)
    V = _visor(n, min(max(drop, 0) * 2.2, 1))
    pt = lambda c, u: np.array([np.interp(u, t, c[:, 0]), np.interp(u, t, c[:, 1])])
    out = []
    for line, u0, u1, (dx, dy), fwd, (ka, kb), pic in TUFTS:
        big = line == 'mid'
        if big and drop >= .4:
            line, u0, u1, d, fwd = TUFT_CLOSED if drop >= .99 else TUFT_JOY
            c = b if line == 'low' else m_
            A, B = pt(c, u0), pt(c, u1)
            tip = (A + B) / 2 + d
            pull = lambda p, k: (p + tip) / 2 + unit((A + B) / 2 - (p + tip) / 2) * k * np.linalg.norm(tip - p)
            ca, cb = pull(A, ka), pull(B, kb)
        else:
            # 上のふちの毛は、根元を上の層の裏へ少し入れる（ふちに揃えると、斜めから見たときに離れて見える）
            now, was = (m_, _B0 + _DM) if big else (a * .62 + m_ * .38, _B0 + _DT * .62 + _DM * .38)
            base = lambda c: (pt(c, u0), pt(c, u1), unit(pt(c, u1) - pt(c, u0)))
            _, _, T = base(was)
            along, rise = dx * T[0] - dy * T[1], dx * T[1] + dy * T[0]    # 開いた目の帯の向きから見た、先の位置
            if not big and drop >= .4:
                along, rise = along * .55, rise * .3
            A, B, T = base(now)
            N = np.array([T[1], -T[0]])
            tip = (A + B) / 2 + T * along + N * rise
            pull = lambda p, d: (p + tip) / 2 + d * np.linalg.norm(tip - p)
            ca, cb = (pull(A, -N * ka), pull(B, -T * kb)) if big else (pull(A, N * kb), pull(B, -N * ka))
        s = np.linspace(0, 1, TUFT_N)[:, None]
        bez = lambda p, c: p * (1 - s) ** 2 + 2 * c * s * (1 - s) + tip * s ** 2
        ea, eb = bez(A, ca), bez(B, cb)
        w = np.linspace(0, 1, TUFT_C)
        L = ea[:, None] * (1 - w[:, None]) + eb[:, None] * w[:, None]
        root = np.interp(np.linspace(u0, u1, TUFT_C), t, V)[None] * (1 if big else .02)
        lift = root * (1 - s * .25) + fwd * s ** 1.2
        ridge = np.sin(np.pi * w)[None] * (.0009 * (1 - s) ** .7 if big else .0012 * s * (1 - s))
        P = H.face_px(L[..., 0], L[..., 1])
        front, back = P.copy(), P.copy()
        front[..., 1] -= lift + ridge
        back[..., 1] -= lift - ridge * .9 - .0016 * (1 - s)         # 裏は、上の層の面へ付く
        ring = np.concatenate([front, back[:, 1:-1][:, ::-1]], 1)     # 断面の輪（両ふちは表と裏で共有）
        k, e = ring.shape[1], TUFT_N - 1                             # e = 先の点の列（1 点にまとめる）
        uu = np.r_[w, w[1:-1][::-1], 0]
        pq = lambda q: (q, uu) if pic is None else (pic[0] + (pic[1] - pic[0]) * q, .10 + .16 * uu)
        uv = np.transpose(np.stack([at_uv('spike' if pic is None else 'lash', np.full(k + 1, float(pq(q)[0])), pq(q)[1]) for q in s[:, 0]], 0), (1, 0, 2))
        m = Mesh('tuft', 'M_ST_Eyes')
        m.grid(np.transpose(ring[:e], (1, 0, 2)), uv[:, :e], close_v=True)
        m.v.append(ring[e].mean(0).tolist())
        for i in range(k):
            f, g = [i * e + e - 1, (i + 1) % k * e + e - 1, k * e], [tuple(uv[i, e - 1]), tuple(uv[i + 1, e - 1]), tuple(uv[i, e])]
            m.f.append(f)
            m.uv.append(g)
            m.m.append(0)
        out.append(m)
    return out


def spike(c, w, front=.0010, lift=.0, flare=.0, u=(0.0, 1.0), region='spike', n=9, v=(0.0, 1.0)):
    """細い毛の 1 本。c は (根元, 曲がりの点, 先)。根元が広く、内側へ反りながら細くとがる。lift は面からの浮き、flare は先の浮きの足し分。"""
    c = np.asarray(c, float)
    t = np.linspace(0, 1, n)[:, None]
    l = c[0] * (1 - t) ** 2 + 2 * c[1] * t * (1 - t) + c[2] * t ** 2
    nrm = unit(np.gradient(l, axis=0))[:, ::-1] * [1, -1]
    ww = w * np.maximum((1 - t) ** 1.25, .012)
    a_, b_ = l + nrm * ww, l - nrm * ww
    if (a_[2] - a_[0])[0] * (b_ - a_)[0, 1] - (a_[2] - a_[0])[1] * (b_ - a_)[0, 0] < 0:
        a_, b_ = b_, a_
    m = strip_pts(a_, b_, region, front, .0003, *u, kmin=.5, v=v)
    if lift or flare:                                               # 先ほど、面から手前と外へ離れる
        v = np.asarray(m.v)
        k = np.linalg.norm(H.to_px(v)[:, :2] - H.to_px(H.face_px(*c[0])[None])[:, :2], axis=1) / max(np.linalg.norm(c[2] - c[0]), 1e-6)
        k = np.clip(k, 0, 1)
        m.v = (v + np.array([0, -1, 0]) * lift + np.array([.45, -1, 0]) * (flare * k ** 1.5)[:, None]).tolist()
    return m


SIDE = H.eye((82.0, 247.2), (79.2, 252.2), (75.6, 257.6), (71.0, 262.0), (65.4, 265.4))        # 目尻のくさびの、外のふち


def lash_side(lid_bot, k=1.0):
    """まつげの側面。目尻で帯の終わりから下へ回り込み、目の高さの半分ほどで下まぶたの線に消える（上は帯と同じ青緑、下は茶色）。"""
    n = 13
    inner = lambda q: at(spline(q, 60)[::-1], np.linspace(0, .285, n))
    a, a0 = inner(lid_bot), inner(H.EYE_BOT)
    d = spline(SIDE, n) - a0
    c = unit(a0 - np.array([H.EYE_M[0], H.EYE_M[1] - 1]))
    o, i = a + d * k, a - c * .6 * k
    t = np.linspace(0, 1, n)[:, None]
    # 断面: まぶたのふち（低い）から、外のふちへ向けて手前へ起きる面。外のふちの裏は、面の中へ深く入れてすき間を作らない
    F = np.array([0, -1.0, 0])
    q = max(k, .25)
    k0 = .62 + .38 * smoothstep(0, .25, t)                             # 先は、帯の先と同じ高さにする
    rows = [H.face_px(*(i * (1 - w) + o * w).T) + F * (up * q * k0 * (1 - .55 * t)) for w, up in ((0, -.0004), (0, .0010), (.35, .0022), (.75, .0030), (1.0, .0026), (.96, -.0030))]
    vv = (1, .95, .65, .25, .04, 0)
    m = Mesh('side', 'M_ST_Eyes')
    r = np.array(rows + rows[:1])
    m.grid(r, np.stack([at_uv('lash_side', t[:, 0], np.full(n, v)) for v in vv + vv[:1]]), flip=True)
    for e, fl in ((0, False), (n - 1, True)):
        g = [e + n * j for j in range(len(rows))]
        m.f.append(g if fl else g[::-1])
        m.uv.append([tuple(at_uv('lash_side', float(t[e, 0]), .5))] * len(g))
        m.m.append(0)
    m.weld(1e-6)
    return m


def lash_lower(lid_bot, k=1.0):
    """下まぶたのふちの細い線。目尻の角では茶色の小さな三角になり、目の真ん中へ向けて消える。"""
    bot = spline(lid_bot, 60)[::-1]
    b = at(bot[:40], np.linspace(0, 1, 15) ** 1.15)
    w = np.interp(np.linspace(0, 1, 15), [0, .10, .22, .36, .55, .8, 1], [3.0, 2.3, 1.6, 1.05, .75, .5, .05])[:, None] * k
    n = unit(b - np.array([H.EYE_M[0], H.EYE_M[1] - 1]))
    return strip_pts(b + n * w, b - n * .45, 'lash_low', .0010, .0004, kmin=.9)


def spikes_low(lid_bot, k=1.0):
    """目尻の側の下まつげ。細い線に付いた、小さなとげ 3 本。"""
    bot, b0 = spline(lid_bot, 60), spline(H.EYE_BOT, 60)
    o = []
    for i, tip, w in ((49, (78.0, 260.8), .70), (43, (71.8, 266.6), .70), (36, (64.0, 269.8), .56)):
        d = (np.array(H.eye(tip)[0]) - b0[i]) * k
        n = unit(b0[i] - np.array([H.EYE_M[0], H.EYE_M[1] - 1]))
        r = bot[i] - n * .2
        e = bot[i] + d
        o.append(spike([r, (r + e) / 2 + np.array([-(e - r)[1], (e - r)[0]]) * .04, e], w * max(k, .05), .0011 if k > .3 else -.0020, u=(.0, .10), region='lash_low', n=8))
    return o


def nose_mark():
    """鼻の下の短い線（立ち絵の鼻の印）。面に描くと鼻の下側の面で伸びるので、小さな帯にする。"""
    py = np.array([290.2, 291.2, 292.4, 293.6, 294.6]) + H.NOSE_DY
    w = np.array([.22, .48, .52, .44, .18])
    return strip_pts(np.stack([w, py], 1), np.stack([-w, py], 1), 'line', .0004, .0004, .78, .9)


# 大人の細い弓形の眉。立ち絵では目のすぐ上にあり、外へ向けて上がる
BROW_C = [(21.0, 234.4), (28.2, 230.9), (37.4, 227.8), (47.0, 225.5), (56.4, 224.4), (65.0, 224.9), (72.8, 227.0), (80.0, 230.6)]
BROW_W = [.45, 1.55, 1.95, 1.90, 1.65, 1.25, .80, .12]


def brow(dy=0.0, tilt=0.0, arch=0.0):
    c = np.array(BROW_C)
    c[:, 1] += H.BROW_DY + dy + tilt * (c[:, 0] - 51) / 33 - arch * (1 - ((c[:, 0] - 51) / 33) ** 2)
    l = spline(c, 13)
    w = np.interp(np.linspace(0, 1, 13), np.linspace(0, 1, 8), BROW_W)[:, None]
    n = unit(np.gradient(l, axis=0))[:, ::-1] * [1, -1]
    return strip_pts(l + n * w, l - n * w, 'brow', .0012, .0004)


FOLD_C = [(72.0, 240.6), (64.0, 237.4), (55.0, 236.2), (45.8, 237.4), (36.6, 241.6), (29.6, 247.6)]
FOLD_W = [.08, .36, .48, .54, .56, .10]
FOLD_K = .40                                    # 上まぶたのふちが動いた分のうち、二重の線が付いていく割合


def fold(top, skin):
    """二重の線。肌の絵に描くと、目を閉じたときに伸びてぎざぎざになるので、眉と同じ細い帯にして、まぶたの形 top から直接置く。skin = その形の顔の面（head.Front）。"""
    c = np.array(FOLD_C) + (0, H.EYE_DY)
    c = spline(c, 17)
    at = lambda q: np.interp(c[:, 0], *np.array(sorted(map(tuple, spline(q, 60)))).T)
    c[:, 1] += FOLD_K * (at(top) - at(H.EYE_TOP))
    w = np.interp(np.linspace(0, 1, 17), np.linspace(0, 1, 6), FOLD_W)[:, None]
    n = unit(np.gradient(c, axis=0))[:, ::-1] * [1, -1]

    def surf(h, py):
        p = H.face_px(h, py)
        y = skin(p[:, 0], p[:, 2])
        p[:, 1] = np.where(y < .5, y, p[:, 1])
        return p
    return strip_pts(c + n * w, c - n * w, 'fold', .0005, .0004, surf=surf, kmin=1.0)


# ---------- 口 ----------

MOUTH_Y = -.0965                                # 前歯の表の奥行き（唇のすぐ奥）
TEETH_UP, TEETH_LOW = 1.3580 + H.MOUTH_DZ, 1.3594 + H.MOUTH_DZ            # かみ合わせたときの、上の歯の下のふちと、下の歯の上のふちの高さ


def mouth_line(name):
    """口のふちの線。唇の面に載せた細い帯で、口の形と一緒に動く（顔の絵に描くと、口を小さくしたときに線の切れ端が残る）。"""
    top, bot, drop, pout, _, (w0, w1, w2) = H.MOUTHS[name]
    n = 15
    c = np.vstack([spline(top, n), spline(bot, n)[::-1][1:]])               # 上の真ん中 → 口角 → 下の真ん中
    t = np.gradient(c, axis=0)
    t[0], t[-1] = (1, 0), (-1, 0)
    nrm = unit(np.stack([t[:, 1], -t[:, 0]], 1))                             # 口の外へ向く側
    nrm[n - 1] = unit(unit(c[n - 1] - c[n - 2]) - unit(c[n] - c[n - 1]))     # 口角は、線の延びる向き
    k = np.abs(np.linspace(-1, 1, len(c)))[:, None]                          # 1 = 真ん中、0 = 口角
    w = w1 + (np.where(np.arange(len(c))[:, None] < n, w0, w2) - w1) * smoothstep(0, .55, k)
    rows = []
    side = np.where(np.arange(len(c)) < n, 1.0, -1.0) * np.minimum(k[:, 0] * 4, 1)       # 上唇の側が正、下唇の側が負
    up = {'U': 3.0, 'O': 2.6, 'Surprise': 2.4}.get(name, 1)                   # すぼめた口では、唇の面の折れ目が口角に集まるので、線をその分だけ浮かせる
    for o, lift in ((1.0, .0005 * up), (.4, .0005 * up), (-.35, .0002 * up)):      # 唇の面は平らな板のつなぎなので、その分だけ浮かせる（浮かせすぎると、真横から見た口の線がくさび形に太る）
        q = c + nrm * w * o
        q[:, 0] = np.maximum(q[:, 0], 0)
        p = H.face_px(q[:, 0], q[:, 1])
        p[:, 1] = H.jaw_skin(p[:, 0], p[:, 2], drop) + H.lips(p[:, 0], side * np.maximum(o, 0) * w[:, 0] * .00088) - lift - pout
        p[[0, -1], 0] = 0
        rows.append(p)
    m = Mesh('line', 'M_ST_Eyes')
    u = np.r_[np.full(n, .05), np.linspace(.15, .8, len(c) - n)]
    m.grid(np.array(rows), np.stack([at_uv('line', u, np.full(len(c), v)) for v in (.2, .5, .8)]))
    return m


def teeth(lower=False, open_=0.0):
    """歯の帯。絵のとおり 1 本ずつは分けない。唇の面のすぐ奥を同じ曲がりでたどり、斜めから見ても口の端まで白く見える。"""
    m = Mesh('teeth', 'M_ST_Eyes')
    n = 17
    h = np.linspace(-26, 26, n)
    q = H.face_px(np.abs(h), np.full(n, 319.0 + H.MOUTH_DY))
    x, y = q[:, 0] * np.sign(h), q[:, 1] + .0032 + .0018 * smoothstep(18, 27, np.abs(h)) + (.0005 if lower else 0)
    t = h / 26 * np.pi / 2
    zt, zb = (1.3745 + H.MOUTH_DZ, TEETH_UP) if not lower else (TEETH_LOW, 1.3496 + H.MOUTH_DZ)
    zb = zb + .0016 * np.abs(np.sin(t)) ** 2
    zt = np.full(n, zt)
    rows, vs = [], []
    for w, dy, v in ((0, .0035, 0), (.04, 0, .06), (.35, -.0004, .35), (.7, -.0003, .7), (.96, .0004, .95), (1, .0030, 1)):
        z = zt + (zb - zt) * w
        # あごの面は口から下で奥へ引くので、下の歯は、その高さの肌より必ず奥に置く
        rows.append(np.stack([x * (1 - dy * 4), np.maximum(y + (.0030 * w if lower else 0), H.skin_y(np.abs(x), z) + .0032) + dy, z], 1))
        vs.append(v)
    uv = np.stack([at_uv('teeth', np.linspace(0, 1, n), np.full(n, (.0 if not lower else .52) + .46 * v)) for v in vs])
    m.grid(np.array(rows), uv)
    return m


def behind(p, drop, gap):
    """口の中の物を、あごを drop だけ下げたときの肌より gap 以上奥へ押し込む（あごの面は口から下で奥へ引くので、そのままだと肌を突き抜ける）。"""
    p = np.array(p, float)
    p[..., 1] = np.maximum(p[..., 1], H.jaw_skin(np.abs(p[..., 0]), p[..., 2], drop) + gap)
    return p


def tongue_shape(z, wide=.0118, low=.010, arch=0.0, drop=0.0):
    """舌の形。正面から見ると、口の下の側に盛り上がった山に見える。z = 山の頂の高さ、low = 頂から舌の先までの下がり、drop = あごの下がり。"""
    r, c = 9, 17
    u, w = np.meshgrid(np.linspace(-1, 1, c), np.linspace(0, 1, r))
    x = u * wide * (1 - .30 * w ** 3)
    y = MOUTH_Y + .024 - .0205 * w
    zz = z + arch * np.sin(np.pi * w) - low * (w ** 2.4 + .75 * np.abs(u) ** 2.6 * (1 - .5 * w))
    return behind(np.stack([x, y, zz], -1)[::-1].reshape(-1, 3), drop, .0050)


def tongue():
    m = Mesh('tongue', 'M_ST_Eyes')
    r, c = 9, 17
    u, w = np.meshgrid(np.linspace(-1, 1, c), np.linspace(0, 1, r))
    m.grid((tongue_shape(1.3500 + H.MOUTH_DZ) + (0, .012, 0)).reshape(r, c, 3), at_uv('tongue', (u + 1) / 2, w)[::-1], flip=True)
    return m


def shrink(v, k):
    """虹彩の中心へ向けて縮める（驚いたときの小さなひとみ）。"""
    c = iris_plane(*IRIS_C)
    return c + (v - c) * k


def tilt(deg, radius):
    """傾いた楕円にする（disc の squash）。"""
    a, (rx, ry) = np.radians(deg), radius
    return lambda dx, dy: ((dx * rx * np.cos(a) - dy * ry * np.sin(a)) / rx, (dx * rx * np.sin(a) + dy * ry * np.cos(a)) / ry)


def eye_parts(side):
    """片目の部品（本人の左の形で作り、右は左右を写す。虹彩の絵の向きは両目で同じ）。gaze は目の骨に付いていく割合。"""
    iris = disc(IRIS_C, IRIS_R, 48, 7, side=side, gaze=1.0)
    # 光は絵の左上に大きく 1 つ、右下に小さく 1 つ（両目で同じ側）。角膜のすぐ下に浮かべ、視線には半分だけ付いていく
    c = IRIS_C
    r1, r2 = (3.9, 4.6), (2.0, 2.3)
    hi = disc((c[0] - 5.0 * side, c[1] - 3.6), r1, 28, 3, cornea_plane, -.0005, 'light', side=side, gaze=.45, squash=tilt(20 * side, r1))
    hi2 = disc((c[0] + 5.4 * side, c[1] + 8.0), r2, 20, 2, cornea_plane, -.0005, 'light2', side=side, gaze=.45, squash=tilt(20 * side, r2))
    return [iris, hi, hi2, cornea(side)]
