"""動物の体を、骨と筋肉の形（太さの変わる管と楕円体）を滑らかにつないで彫る道具（docs/16 6.33）。

形は「表面までの距離」の場（SDF）で持つ。部品を足すたびに、つなぎ目が k の幅で滑らかに溶け合う（実物の筋肉と皮のつながり方に近い）。
左右対称なので y ≥ 0 の半分だけを計算し、網にしてから写す。軸は +X が頭、+Y が左、+Z が上（単位 m、実物の大きさ）。

どの部品にも骨の名前を付けておくと、できた網の頂点ごとに、どの骨にどれだけ付いて動くか（ウェイト）も同じ部品から決まる。
"""

import numpy as np
from scipy import ndimage
from skimage import measure

F = np.float32


def spline(points, count):
    """点の並び（各行は位置と太さ）を、通る滑らかな曲線（Catmull-Rom）で count 個に分ける。戻り値は点と、元の番号で測った位置。"""
    p = np.asarray(points, float)
    if len(p) < 3:
        t = np.linspace(0, len(p) - 1, count)
        return np.stack([np.interp(t, np.arange(len(p)), p[:, c]) for c in range(p.shape[1])], 1), t
    seg = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p[:, :3], axis=0), axis=1))]
    at = np.linspace(0, seg[-1], count)
    t = np.interp(at, seg, np.arange(len(p)))
    i = np.minimum(t.astype(int), len(p) - 2)
    u = (t - i)[:, None]
    a, b = p[i], p[i + 1]
    prev = np.where((i > 0)[:, None], p[np.maximum(i - 1, 0)], 2 * a - b)
    nxt = np.where((i + 2 < len(p))[:, None], p[np.minimum(i + 2, len(p) - 1)], 2 * b - a)
    d = np.maximum(seg[i + 1] - seg[i], 1e-9)[:, None]
    d0 = np.where((i > 0)[:, None], (seg[i] - seg[np.maximum(i - 1, 0)])[:, None], d)
    d2 = np.where((i + 2 < len(p))[:, None], (seg[np.minimum(i + 2, len(p) - 1)] - seg[i + 1])[:, None], d)
    m0 = (b - prev) / (d0 + d) * d
    m1 = (nxt - a) / (d + d2) * d
    return (2 * u ** 3 - 3 * u ** 2 + 1) * a + (u ** 3 - 2 * u ** 2 + u) * m0 + (-2 * u ** 3 + 3 * u ** 2) * b + (u ** 3 - u ** 2) * m1, t


class Tube:
    """太さの変わる管。点は (x, y, z, 横の半径, 上の半径, 下の半径)。上 = 進む向き × side（前へ伸びる胴なら +Z、下へ伸びる足なら前）。"""

    def __init__(self, points, bones, k, side=(0, 1, 0), count=28):
        points = [tuple(p) if len(p) == 6 else tuple(p[:5]) + (p[4],) for p in points]
        self.bones = [bones] * len(points) if isinstance(bones, (str, dict)) else list(bones)
        self.k = k
        self.p, self.t = spline(points, max(count, len(points)))
        tangent = np.gradient(self.p[:, :3], axis=0)
        self.tangent = tangent / np.linalg.norm(tangent, axis=1, keepdims=True)
        s = np.asarray(side, float) - self.tangent * (self.tangent @ np.asarray(side, float))[:, None]
        self.side = s / np.linalg.norm(s, axis=1, keepdims=True)
        self.up = np.cross(self.tangent, self.side)
        r = self.p[:, 3:].max(1)[:, None]
        self.lo, self.hi = (self.p[:, :3] - r).min(0), (self.p[:, :3] + r).max(0)

    def nearest(self, q):
        """いちばん近い中心線の所（番号 i と、次の点への割合 u）。"""
        c = self.p[:, :3].astype(F)
        best, bi, bu = np.full(len(q), 1e9, F), np.zeros(len(q), np.int32), np.zeros(len(q), F)
        for i in range(len(c) - 1):
            ab = c[i + 1] - c[i]
            w = q - c[i]
            u = np.clip(w @ ab / max(float(ab @ ab), 1e-12), 0, 1)
            e = w - u[:, None] * ab
            d = np.einsum("ij,ij->i", e, e)
            m = d < best
            best[m], bi[m], bu[m] = d[m], i, u[m]
        return bi, bu

    def distance(self, q):
        i, u = self.nearest(q)

        def mix(a):
            return a[i].astype(F) * (1 - u)[:, None] + a[i + 1].astype(F) * u[:, None]
        p = mix(self.p)
        d = q - p[:, :3]
        side, up, tan = mix(self.side), mix(self.up), mix(self.tangent)
        ds, du, dl = (np.einsum("ij,ij->i", d, a) for a in (side, up, tan))
        ru = np.where(du > 0, p[:, 4], p[:, 5])
        rho = np.sqrt((ds / p[:, 3]) ** 2 + (du / ru) ** 2 + (dl / np.minimum(ru, p[:, 3])) ** 2)
        length = np.sqrt(np.einsum("ij,ij->i", d, d))
        return np.where(rho > 1e-3, length * (1 - 1 / np.maximum(rho, 1e-3)), -np.minimum(ru, p[:, 3]))

    def weights(self, q, names):
        i, u = self.nearest(q)
        t = self.t[i] * (1 - u) + self.t[i + 1] * u
        a = np.minimum(t.astype(int), len(self.bones) - 1)
        b = np.minimum(a + 1, len(self.bones) - 1)
        f = (t - a)[:, None]
        table = np.stack([one(x, names) for x in self.bones])
        return table[a] * (1 - f) + table[b] * f


class Ball:
    """楕円体。rot は xz の面で回す角（度。頭を上げる向きが正）、yaw は上から見て回す角。"""

    def __init__(self, center, radius, bone, k, rot=0.0, yaw=0.0):
        self.c, self.r = np.asarray(center, float), np.asarray(radius, float) * np.ones(3)
        self.bones, self.k = bone, k
        a, b = np.radians(rot), np.radians(yaw)
        pitch = np.array([[np.cos(a), 0, -np.sin(a)], [0, 1, 0], [np.sin(a), 0, np.cos(a)]])
        turn = np.array([[np.cos(b), -np.sin(b), 0], [np.sin(b), np.cos(b), 0], [0, 0, 1]])
        self.m = (turn @ pitch).astype(F)
        half = np.sqrt(((turn @ pitch) ** 2 * self.r[None] ** 2).sum(1))
        self.lo, self.hi = self.c - half, self.c + half

    def distance(self, q):
        d = (q - self.c.astype(F)) @ self.m
        rho = np.sqrt(np.einsum("ij,ij->i", d / self.r.astype(F), d / self.r.astype(F)))
        length = np.sqrt(np.einsum("ij,ij->i", d, d))
        return np.where(rho > 1e-3, length * (1 - 1 / np.maximum(rho, 1e-3)), -self.r.min())

    def weights(self, q, names):
        return np.tile(one(self.bones, names), (len(q), 1))


def one(bone, names):
    """骨の名前、または {名前: 重み} を、骨の並びの重みにする。"""
    w = np.zeros(len(names))
    for n, v in (bone.items() if isinstance(bone, dict) else [(bone, 1.0)]):
        w[names.index(n)] = v
    return w


def smin(a, b, k):
    if k <= 0:
        return np.minimum(a, b)
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * 0.25


class Sculpt:
    def __init__(self, lo, hi, step):
        """lo・hi は箱の角（y は 0 から）、step は升目の細かさ。"""
        self.step = step
        self.lo = np.array([lo[0], 0.0, lo[2]])
        self.n = np.ceil((np.asarray(hi) - self.lo) / step).astype(int) + 1
        self.f = np.full(self.n, 0.5, F)
        self.parts = []

    def _box(self, part, margin):
        a = np.maximum(np.floor((part.lo - margin - self.lo) / self.step).astype(int), 0)
        b = np.minimum(np.ceil((part.hi + margin - self.lo) / self.step).astype(int) + 1, self.n)
        axes = [(self.lo[c] + np.arange(a[c], b[c]) * self.step).astype(F) for c in range(3)]
        q = np.stack(np.meshgrid(*axes, indexing="ij"), -1).reshape(-1, 3)
        return tuple(slice(a[c], b[c]) for c in range(3)), q

    def _field(self, part, q):
        d = part.distance(q)
        if part.lo[1] < part.k + 0.01 and part.hi[1] + part.lo[1] > 1e-6:
            # 真ん中の近くの横の部品は、反対側の同じ部品とも溶け合わせる。
            d = smin(d, part.distance(q * np.array([1, -1, 1], F)), part.k)
        return d.astype(F)

    def add(self, part):
        """部品を足す。"""
        box, q = self._box(part, part.k + 3 * self.step)
        d = self._field(part, q).reshape(self.f[box].shape)
        self.f[box] = smin(self.f[box], d, part.k)
        self.parts.append(part)
        return part

    def cut(self, part):
        """部品の形にへこませる（目のくぼみ・鼻の穴・口の線）。"""
        box, q = self._box(part, part.k + 3 * self.step)
        d = self._field(part, q).reshape(self.f[box].shape)
        self.f[box] = -smin(-self.f[box], d, part.k)

    def below(self, z, box_lo, box_hi):
        """高さ z より下を平らに落とす（ひづめの底）。"""
        a = np.maximum(((np.asarray(box_lo) - self.lo) / self.step).astype(int), 0)
        b = np.minimum(((np.asarray(box_hi) - self.lo) / self.step).astype(int) + 1, self.n)
        s = tuple(slice(a[c], b[c]) for c in range(3))
        zs = (self.lo[2] + np.arange(a[2], b[2]) * self.step).astype(F)
        self.f[s] = np.maximum(self.f[s], (z - zs)[None, None, :])

    def swell(self, amount):
        """表面を、場所ごとの量（m。q → 量の関数）だけふくらませる（毛の束の凹凸）。表面の近くだけを計算する。"""
        near = np.abs(self.f) < 0.05
        i = np.argwhere(near)
        q = (self.lo + i * self.step).astype(F)
        self.f[near] -= amount(q).astype(F)

    def soften(self, width, where):
        """where（x, z → 真偽）の範囲だけ、width（m）の幅でならす（管の節の段をなくす。顔のような細かな所は外す）。"""
        s = width / self.step
        pad = int(np.ceil(s * 3)) + 1
        wide = np.concatenate([self.f[:, pad:0:-1], self.f], 1)
        soft = ndimage.gaussian_filter(wide, s, mode="nearest", truncate=3)[:, pad:]
        x, z = np.meshgrid(self.lo[0] + np.arange(self.n[0]) * self.step, self.lo[2] + np.arange(self.n[2]) * self.step, indexing="ij")
        m = ndimage.gaussian_filter(where(x, z).astype(F), 0.025 / self.step)[:, None, :]
        self.f = self.f * (1 - m) + soft * m

    def mesh(self):
        """左右をつないだ網（頂点・三角形・法線）。"""
        pad = np.pad(self.f, ((1, 1), (0, 1), (1, 1)), constant_values=0.5)
        v, t, _, _ = measure.marching_cubes(pad, 0.0, allow_degenerate=False)
        v = (v - [1, 0, 1]) * self.step + self.lo
        mid = np.abs(v[:, 1]) < 1e-7
        right = np.where(mid, np.arange(len(v)), 0)
        right[~mid] = len(v) + np.arange((~mid).sum())
        v = np.r_[v, v[~mid] * [1, -1, 1]]
        t = np.r_[t, right[t][:, ::-1]]
        n = self.normals(v)
        # 三角形の表が外を向くようにそろえる。
        face = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
        if (np.einsum("ij,ij->i", face, n[t[:, 0]]) < 0).mean() > 0.5:
            t = t[:, ::-1]
        return v, t, n

    def sample(self, q):
        i = (np.c_[q[:, 0], np.abs(q[:, 1]), q[:, 2]] - self.lo) / self.step
        return ndimage.map_coordinates(self.f, i.T, order=1, mode="nearest")

    def surface(self, origin, direction, reach=0.2):
        """中の点 origin から direction へ進んで、表面に出る点。"""
        d = np.asarray(direction, float)
        d = d / np.linalg.norm(d)
        t = np.linspace(0, reach, 2000)
        f = self.sample(np.asarray(origin, float) + t[:, None] * d)
        return np.asarray(origin, float) + d * t[np.argmax(f > 0)]

    def normals(self, q, h=None):
        h = h or self.step * 1.2
        g = np.stack([self.sample(q + e) - self.sample(q - e) for e in np.eye(3) * h], 1)
        return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)

    def weights(self, v, names, blur=0.03):
        """頂点ごとの骨の重み。近い部品の骨ほど重い（blur は混ざる幅）。左の半分の骨の名前で返す。"""
        q = np.c_[v[:, 0], np.abs(v[:, 1]), v[:, 2]].astype(F)
        total = np.zeros((len(v), len(names)))
        d = np.stack([np.maximum(p.distance(q), -0.02) for p in self.parts], 1)
        d -= d.min(1, keepdims=True)
        w = np.exp(-(d / blur) ** 2 * 3)
        w[w < 0.01] = 0
        for j, part in enumerate(self.parts):
            m = w[:, j] > 0
            if m.any():
                total[m] += w[m, j:j + 1] * part.weights(q[m], names)
        return total / total.sum(1, keepdims=True)


def noise(q, scale, seed=0):
    """なめらかな雑音（-1〜1）。scale はむらの大きさ（m。1 つか、軸ごと）。"""
    p = np.asarray(q, float) / np.asarray(scale, float) + seed * 17.31
    i = np.floor(p).astype(np.int64)
    f = p - i
    f = f * f * (3 - 2 * f)
    out = 0.0
    for c in range(8):
        o = np.array([c & 1, c >> 1 & 1, c >> 2 & 1])
        k = i + o
        h = (k[:, 0] * 73856093) ^ (k[:, 1] * 19349663) ^ (k[:, 2] * 83492791) ^ (seed * 2654435761)
        h = (h ^ (h >> 13)) * 1274126177
        h = ((h ^ (h >> 16)) & 0xFFFF) / 32767.5 - 1
        out = out + h * np.prod(np.where(o, f, 1 - f), 1)
    return out


# ---- 彫らずに作る細い部品（角・ひげ・目・耳・羽） ----------------------------------------------------------------------------

def tube_mesh(points, sides=10, cap=True, bumps=None):
    """太さの変わる細い管の網。点は (x, y, z, 半径)。bumps(位置 t, 角度) で太さに凹凸を付ける。"""
    p = np.asarray(points, float)
    tan = np.gradient(p[:, :3], axis=0)
    tan /= np.linalg.norm(tan, axis=1, keepdims=True)
    ref = np.array([0.0, 1.0, 0.0]) if abs(tan[0][1]) < 0.8 else np.array([1.0, 0, 0])
    v, n = [], []
    for i in range(len(p)):
        a = ref - tan[i] * (ref @ tan[i])
        a /= np.linalg.norm(a)
        ref = a
        b = np.cross(tan[i], a)
        ang = np.linspace(0, 2 * np.pi, sides, endpoint=False)
        r = p[i, 3] * (1 + (bumps(i / (len(p) - 1), ang) if bumps else 0))
        ring = np.outer(np.cos(ang), a) + np.outer(np.sin(ang), b)
        v.append(p[i, :3] + ring * np.reshape(r, (-1, 1)))
        n.append(ring)
    v, n = np.concatenate(v), np.concatenate(n)
    t = []
    for i in range(len(p) - 1):
        for j in range(sides):
            a, b = i * sides + j, i * sides + (j + 1) % sides
            t += [(a, b, b + sides), (a, b + sides, a + sides)]
    if cap:
        for end, i in ((0, 0), (1, len(p) - 1)):
            v = np.r_[v, p[i:i + 1, :3]]
            n = np.r_[n, (tan[i] if end else -tan[i])[None]]
            c, s = len(v) - 1, i * sides
            t += [(c, s + j, s + (j + 1) % sides) if end else (c, s + (j + 1) % sides, s + j) for j in range(sides)]
    return v, np.array(t), n


def ball_mesh(center, radius, rings=10, sides=16, axis=(0, 1, 0)):
    """球の網（極は axis の向き）。"""
    axis = np.asarray(axis, float) / np.linalg.norm(axis)
    a = np.cross(axis, [0, 0, 1.0]) if abs(axis[2]) < 0.9 else np.cross(axis, [1.0, 0, 0])
    a /= np.linalg.norm(a)
    b = np.cross(axis, a)
    n = [axis]
    for i in range(1, rings):
        th = np.pi * i / rings
        for j in range(sides):
            ph = 2 * np.pi * j / sides
            n.append(np.cos(th) * axis + np.sin(th) * (np.cos(ph) * a + np.sin(ph) * b))
    n.append(-axis)
    n = np.array(n)
    t = [(0, 1 + j, 1 + (j + 1) % sides) for j in range(sides)]
    for i in range(rings - 2):
        for j in range(sides):
            p, q = 1 + i * sides + j, 1 + i * sides + (j + 1) % sides
            t += [(p, p + sides, q + sides), (p, q + sides, q)]
    last = len(n) - 1
    t += [(last, last - sides + (j + 1) % sides, last - sides + j) for j in range(sides)]
    return np.asarray(center) + n * np.asarray(radius), np.array(t), n


def sheet_mesh(grid, thickness=0.0):
    """点の格子 (行, 列, 3) から作る板。thickness があれば裏表のある薄い立体にする。"""
    g = np.asarray(grid, float)
    r, c = g.shape[:2]
    du, dv = np.gradient(g, axis=0), np.gradient(g, axis=1)
    n = np.cross(du, dv)
    n /= np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-12)
    idx = np.arange(r * c).reshape(r, c)
    a, b, d, e = idx[:-1, :-1], idx[1:, :-1], idx[1:, 1:], idx[:-1, 1:]
    t = np.r_[np.stack([a, b, d], -1).reshape(-1, 3), np.stack([a, d, e], -1).reshape(-1, 3)]
    v = g.reshape(-1, 3)
    n = n.reshape(-1, 3)
    if thickness <= 0:
        return v, t, n
    edge = np.ones((r, c))
    edge[:, 0] = edge[:, -1] = 0
    edge[-1] = 0
    half = (thickness * 0.5 * edge).reshape(-1, 1)
    return np.r_[v + n * half, v - n * half], np.r_[t, t[:, ::-1] + r * c], np.r_[n, -n]


# ---- 骨の重み ----------------------------------------------------------------------------------------------------------------

def skin(design, sc, v, body, extras, bones, mirror):
    """頂点ごとの骨の重み（体は彫った部品から、ほかの部品は design.ATTACH の骨に固定）。"""
    names = list(bones)
    left = [n + ".L" if n in design.SIDED else n for n in design.BONES]
    w = np.zeros((len(v), len(names)))
    table = np.zeros((len(left), len(names)))
    for i, n in enumerate(left):
        table[i, names.index(n)] = 1
    plain = sc.weights(v[body], list(design.BONES), design.BLEND)
    both = plain @ table
    swap = np.array([names.index(mirror.get(n, n)) for n in names])
    right = v[body][:, 1] < 0
    both[right] = both[right][:, swap]
    near = np.clip(0.5 - np.abs(v[body][:, 1]) / 0.02, 0, 0.5)[:, None]
    w[body] = both * (1 - near) + both[:, swap] * near
    offset = len(v) - len(extras["v"])
    for label, a, b in extras["range"]:
        bone = design.ATTACH[label]
        y = extras["v"][a:b, 1].mean()
        pick = {(k + (".L" if y > 0 else ".R") if k in design.SIDED else k): x for k, x in (bone(extras["v"][a:b]) if callable(bone) else bone).items()}
        for k, x in pick.items():
            w[offset + a:offset + b, names.index(k)] = x
    return w / w.sum(1, keepdims=True)
