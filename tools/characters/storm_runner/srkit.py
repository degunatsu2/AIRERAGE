"""STORM RUNNER の 3D モデルを作るための共通の道具（numpy だけで動く形の計算）。

座標: x = 本人の左（正面の絵の右）、y = 後ろ（正面は -y）、z = 上。単位はメートル。
立ち絵（1280x1920）の画素と座標は、同じ位置に置いた透視カメラで結び付ける。
"""
import math
import numpy as np

# 立ち絵に合わせたカメラ。足元が少し上から見えているので、平行投影ではなく透視にする。
CAM_DIST = 3.9
CAM_Z = 1.0
PX_PER_M = 1115.0
IMG_CX, IMG_CY = 634.0, 730.0
IMG_W, IMG_H = 1280, 1920


def from_px(px, py, y=0.0):
    """立ち絵の画素 (px, py) を、奥行き y の面の上の座標にする。"""
    px, py, y = np.broadcast_arrays(np.asarray(px, float), np.asarray(py, float), np.asarray(y, float))
    k = (CAM_DIST + y) / CAM_DIST / PX_PER_M
    return np.stack([(px - IMG_CX) * k, y, CAM_Z + (IMG_CY - py) * k], -1)


def to_px(p):
    p = np.asarray(p, float)
    k = PX_PER_M * CAM_DIST / (CAM_DIST + p[..., 1])
    return np.stack([IMG_CX + p[..., 0] * k, IMG_CY - (p[..., 2] - CAM_Z) * k], -1)


# ---------- 補間 ----------

def pchip(xs, ys, x):
    """行きすぎない滑らかな補間（Fritsch–Carlson）。ys は (n,) か (n, k)。"""
    xs = np.asarray(xs, float)
    ys = np.asarray(ys, float)
    if xs[0] > xs[-1]:
        xs, ys = xs[::-1], ys[::-1]
    one = ys.ndim == 1
    if one:
        ys = ys[:, None]
    h = np.diff(xs)[:, None]
    d = np.diff(ys, axis=0) / h
    m = np.zeros_like(ys)
    if len(xs) == 2:
        m[:] = d[0]
    else:
        w1, w2 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]
        ok = d[:-1] * d[1:] > 0
        with np.errstate(divide='ignore', invalid='ignore'):
            hm = (w1 + w2) / (w1 / d[:-1] + w2 / d[1:])
        m[1:-1] = np.where(ok, hm, 0.0)
        for a, b, c, e, r in ((0, 1, 0, 1, 0), (-1, -2, -1, -2, -1)):
            v = ((2 * h[a] + h[b]) * d[c] - h[a] * d[e]) / (h[a] + h[b])
            v = np.where(np.sign(v) != np.sign(d[c]), 0.0, v)
            v = np.where((np.sign(d[c]) != np.sign(d[e])) & (np.abs(v) > 3 * np.abs(d[c])), 3 * d[c], v)
            m[r] = v
    x = np.asarray(x, float)
    q = np.clip(x, xs[0], xs[-1])
    i = np.clip(np.searchsorted(xs, q, side='right') - 1, 0, len(xs) - 2)
    t = ((q - xs[i]) / (xs[i + 1] - xs[i]))[..., None]
    hh = (xs[i + 1] - xs[i])[..., None]
    y0, y1, m0, m1 = ys[i], ys[i + 1], m[i], m[i + 1]
    r = ((1 + 2 * t) * (1 - t) ** 2) * y0 + (t * (1 - t) ** 2) * hh * m0 \
        + (t * t * (3 - 2 * t)) * y1 + (t * t * (t - 1)) * hh * m1
    return r[..., 0] if one else r


def spline(points, n, closed=False, alpha=0.5):
    """通る点を結ぶ Catmull–Rom（向心）の曲線を、長さで等間隔の n 点にする。"""
    p = np.asarray(points, float)
    if closed:
        p = np.vstack([p[-1], p, p[0], p[1]])
    else:
        p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    seg = len(p) - 3
    for i in range(seg):
        p0, p1, p2, p3 = p[i:i + 4]
        t0 = 0.0
        t1 = t0 + max(np.linalg.norm(p1 - p0) ** alpha, 1e-9)
        t2 = t1 + max(np.linalg.norm(p2 - p1) ** alpha, 1e-9)
        t3 = t2 + max(np.linalg.norm(p3 - p2) ** alpha, 1e-9)
        t = np.linspace(t1, t2, 24, endpoint=False)[:, None]
        a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1
        a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2
        a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
        b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
        b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
        out.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    out.append(p[-2][None])
    c = np.vstack(out)
    return resample(c, n, endpoint=not closed)


def resample(c, n, endpoint=True, weight=None):
    """折れ線を長さ（weight があれば重みつきの長さ）で等間隔に n 点へ。"""
    c = np.asarray(c, float)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    if weight is not None:
        w = weight(s / s[-1])
        s = np.r_[0, np.cumsum((w[1:] + w[:-1]) / 2 * np.diff(s))]
    t = np.linspace(0, s[-1], n, endpoint=endpoint)
    return np.stack([np.interp(t, s, c[:, k]) for k in range(c.shape[1])], 1)


def at(c, t):
    """折れ線の長さの割合 t (0〜1) の点。"""
    c = np.asarray(c, float)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
    t = np.asarray(t, float) * s[-1]
    return np.stack([np.interp(t, s, c[:, k]) for k in range(c.shape[1])], -1)


def smoothstep(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bump(x, c, w):
    return np.exp(-((np.asarray(x, float) - c) / w) ** 2)


def unit(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


# ---------- 網 ----------

class Mesh:
    """頂点・面・UV（面の角ごと）・材質の番号。面は外から見て反時計回り。"""

    def __init__(self, name='', mat=''):
        self.name, self.v, self.f, self.uv, self.m = name, [], [], [], []
        self.mats = [mat] if mat else []
        self.n = None          # 頂点の法線（None なら面から計算）
        self.keys = {}         # 表情: 名前 → 頂点の位置
        self.groups = {}       # 頂点の重み: 骨の名前 → (n,)
        self.attrs = {}        # 頂点の値: 名前 → (n,)

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def add(self, v, f, uv=None, mat=0):
        """v (n,3)、f 面の番号の列、uv は頂点ごと (n,2) か面の角ごとの列。"""
        base = len(self.v)
        self.v.extend(np.asarray(v, float).tolist())
        if isinstance(mat, str):
            mat = self.mat(mat)
        per_vertex = uv is not None and not isinstance(uv, list)
        for k, q in enumerate(f):
            q = [int(i) for i in q]
            self.f.append([i + base for i in q])
            if uv is None:
                self.uv.append([(0.0, 0.0)] * len(q))
            elif per_vertex:
                self.uv.append([tuple(uv[i]) for i in q])
            else:
                self.uv.append([tuple(c) for c in uv[k]])
            self.m.append(mat)
        return base

    def grid(self, p, uv=None, close_u=False, close_v=False, flip=False, mat=0, skip=None):
        """p (rows, cols, 3) の格子。close_u は列の輪、close_v は行の輪。uv (rows+1?, cols+1?, 2)。"""
        p = np.asarray(p, float)
        r, c = p.shape[:2]
        rr, cc = r + (1 if close_v else 0), c + (1 if close_u else 0)
        if uv is None:
            u, w = np.meshgrid(np.linspace(0, 1, cc), np.linspace(1, 0, rr))
            uv = np.stack([u, w], -1)
        base = len(self.v)
        self.v.extend(p.reshape(-1, 3).tolist())
        if isinstance(mat, str):
            mat = self.mat(mat)
        idx = lambda i, j: base + (i % r) * c + (j % c)
        for i in range(rr - 1):
            for j in range(cc - 1):
                if skip is not None and skip(i, j):
                    continue
                q = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                if flip:
                    q = q[::-1]
                self.f.append([idx(a, b) for a, b in q])
                self.uv.append([tuple(uv[a][b]) for a, b in q])
                self.m.append(mat)
        return base

    def join(self, o):
        base = len(self.v)
        self.v.extend(np.asarray(o.v).tolist())
        mm = [self.mat(n) for n in o.mats] or [0]
        self.f += [[i + base for i in q] for q in o.f]
        self.uv += o.uv
        self.m += [mm[i] for i in o.m]
        for d, od in ((self.attrs, o.attrs), (self.groups, o.groups)):
            for k in set(d) | set(od):
                z = np.ones if k == 'outline' else np.zeros          # 輪郭線の太さは、決めていなければ 1
                a = d.get(k, z(base))
                b = od.get(k, z(len(o.v)))
                d[k] = np.r_[np.asarray(a, float), np.asarray(b, float)]
        for k in set(self.keys) | set(o.keys):
            a = self.keys.get(k, np.asarray(self.v)[:base])
            b = o.keys.get(k, np.asarray(o.v))
            self.keys[k] = np.vstack([np.asarray(a).reshape(-1, 3), b])
        if self.n is not None or o.n is not None:
            a = self.n if self.n is not None else np.zeros((base, 3))
            b = o.n if o.n is not None else np.zeros((len(o.v), 3))
            self.n = np.vstack([np.asarray(a).reshape(-1, 3), b])
        return base

    def mirrored(self):
        """左右を反転した写し（x の符号を変え、面の向きを直す）。四角形を三角形に割る対角線は元と同じにする（絵の線がずれないように）。"""
        o = Mesh(self.name)
        s = np.array([-1, 1, 1.0])
        o.v = (np.asarray(self.v) * s).tolist()
        o.f = [q[:1] + q[:0:-1] for q in map(list, self.f)]
        o.uv = [u[:1] + u[:0:-1] for u in map(list, self.uv)]
        o.m, o.mats = list(self.m), list(self.mats)
        o.n = None if self.n is None else np.asarray(self.n) * s
        o.keys = {swap_side(k): np.asarray(p) * s for k, p in self.keys.items()}
        o.groups = {swap_side(k): np.array(w) for k, w in self.groups.items()}
        o.attrs = {k: np.array(w) for k, w in self.attrs.items()}
        return o

    def weld(self, tol=1e-5):
        """同じ位置の頂点を 1 つにする（左右の境目など）。"""
        v = np.asarray(self.v)
        key = np.round(v / tol).astype(np.int64)
        _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
        inv = inv.reshape(-1)
        order = np.argsort(first)
        rank = np.empty_like(order)
        rank[order] = np.arange(len(order))
        keep = first[order]
        m = rank[inv]
        self.v = v[keep].tolist()
        nf, nu, nm = [], [], []
        for q, u, k in zip(self.f, self.uv, self.m):
            a, b = [], []
            for i, c in zip(q, u):
                if not a or (m[i] != a[-1] and m[i] != a[0]):
                    a.append(int(m[i]))
                    b.append(c)
            if len(a) >= 3:
                nf.append(a), nu.append(b), nm.append(k)
        self.f, self.uv, self.m = nf, nu, nm
        if self.n is not None:
            acc = np.zeros((len(keep), 3))
            np.add.at(acc, m, np.asarray(self.n))
            self.n = unit(acc)
        for d in (self.keys, self.groups, self.attrs):
            for k in d:
                d[k] = np.asarray(d[k])[keep]
        return self

    def normals(self):
        v = np.asarray(self.v)
        acc = np.zeros_like(v)
        for q in self.f:
            p = v[q]
            n = np.zeros(3)
            for i in range(len(q)):
                a, b = p[i], p[(i + 1) % len(q)]
                n += np.cross(a, b)
            acc[q] += n
        return unit(acc)

    def edges_open(self):
        from collections import Counter
        c = Counter()
        for q in self.f:
            for i in range(len(q)):
                a, b = q[i], q[(i + 1) % len(q)]
                c[(min(a, b), max(a, b))] += 1
        return sum(1 for k in c.values() if k == 1), sum(1 for k in c.values() if k > 2)


def swap_side(name):
    if name.endswith('.L'):
        return name[:-2] + '.R'
    if name.endswith('.R'):
        return name[:-2] + '.L'
    if name.endswith('_L'):
        return name[:-2] + '_R'
    if name.endswith('_R'):
        return name[:-2] + '_L'
    return name


# ---------- 管・帯 ----------

def frames(c, up=(0, 0, 1), closed=False):
    """曲線に沿う、ねじれの少ない枠 (接線, 法線, 従法線)。"""
    c = np.asarray(c, float)
    t = np.gradient(c, axis=0)
    if closed:
        t = np.roll(c, -1, 0) - np.roll(c, 1, 0)
    t = unit(t)
    n = np.empty_like(c)
    u = np.asarray(up, float)
    u = u - t[0] * (u @ t[0])
    n[0] = unit(u) if np.linalg.norm(u) > 1e-6 else unit(np.cross(t[0], [1, 0, 0]))
    for i in range(1, len(c)):
        v1 = c[i] - c[i - 1]
        c1 = v1 @ v1
        if c1 < 1e-18:
            n[i] = n[i - 1]
            continue
        rl = n[i - 1] - 2 / c1 * (v1 @ n[i - 1]) * v1
        tl = t[i - 1] - 2 / c1 * (v1 @ t[i - 1]) * v1
        v2 = t[i] - tl
        c2 = v2 @ v2
        n[i] = unit(rl - (2 / c2 * (v2 @ rl) * v2 if c2 > 1e-18 else 0))
    return t, n, np.cross(t, n)
