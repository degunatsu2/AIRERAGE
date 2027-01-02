"""小物を身体の面に沿わせる道具（docs/26 9 章）。gear.py が使う。

- Surface: 身体の部品の面。光線の当たる所と、いちばん近い所の骨の重みを返す。
- Round: 軸のまわりの面（すね・腕・頭・腰）。向き a（度）と高さ s（m）から面の点を返す。a = 0 が out の向きで、外から見て右へ増える。
- At・Bend: 平らに作った形（u = 右、v = 上、w = 外。m）を、まっすぐ置く・面に沿わせて曲げる。
- Gear: modelkit の部品に、元の平らな座標（local。絵を描くときに使う）と、骨への付け方（bind）を持たせる。
"""
import math
import os
import sys

import bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import modelkit as mk                       # noqa: E402


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


class Surface:
    """身体の部品の面。names の「:trunk」は、腕の骨で動く面（そで）を除く。keep（面の角の位置 → 真偽）でも絞れる。"""

    ARM = ('UpperArm', 'LowerArm', 'Hand', 'ArmSwing')

    def __init__(self, P, names, keep=None):
        verts, faces, bones = [], [], {}
        base = 0
        for n in names:
            n, _, part = n.partition(':')
            m = P[n]
            v = np.asarray(m.v, float)
            fs = m.f if keep is None else [f for f in m.f if keep(v[list(f)])]
            if part == 'trunk':
                arm = sum(np.asarray(w, float) for g, w in m.groups.items() if g.startswith(self.ARM))
                fs = [f for f in fs if arm[list(f)].max() < .25]
            faces += [tuple(int(i) + base for i in f) for f in fs]
            for g, w in m.groups.items():
                bones.setdefault(g, []).append((base, np.asarray(w, float)))
            verts.append(v)
            base += len(v)
        self.v = np.concatenate(verts)
        self.f = faces
        self.names = sorted(bones)
        self.w = np.zeros((base, len(self.names)))
        for k, g in enumerate(self.names):
            for at, w in bones[g]:
                self.w[at:at + len(w), k] = w
        self.tree = BVHTree.FromPolygons(self.v.tolist(), faces)

    def ray(self, start, toward, far):
        hit = self.tree.ray_cast(Vector(start), Vector(toward), far)
        return hit[3] if hit[0] is not None else None

    def nearest(self, p):
        co, n, i, _ = self.tree.find_nearest(Vector(p))
        return np.array(co), np.array(n), i

    def weights(self, points):
        """点ごとに、いちばん近い面の上の重み（面の中は、角の値をなめらかにつないだ値）を返す（骨は 4 本まで）。"""
        out = np.zeros((len(points), len(self.names)))
        for k, p in enumerate(points):
            co, _, i = self.nearest(p)
            idx = list(self.f[i])
            w = np.maximum(np.array(poly_3d_calc([Vector(self.v[j]) for j in idx], Vector(co))), 0)
            out[k] = (w / w.sum()) @ self.w[idx]
        low = np.sort(out, axis=1)[:, -4][:, None] if out.shape[1] > 4 else 0
        out = np.where(out >= np.maximum(low, .01), out, 0)
        return out / out.sum(1, keepdims=True)


class Round:
    def __init__(self, surface, p0, p1, out, s0, s1, da=4.0, ds=.004, blur=(1.2, 1.0), hull=False, far=.2):
        self.o = np.asarray(p0, float)
        self.z = unit(np.asarray(p1, float) - self.o)
        self.x = unit(np.asarray(out, float) - self.z * (self.z @ np.asarray(out, float)))
        self.y = np.cross(self.z, self.x)
        self.angles = np.arange(0, 360, da)
        self.s = np.linspace(s0, s1, max(2, int(round((s1 - s0) / ds)) + 1))
        r = np.full((len(self.s), len(self.angles)), np.nan)
        for i, s in enumerate(self.s):
            c = self.o + self.z * s
            for j, a in enumerate(self.angles):
                d = self.way(a)
                hit = surface.ray(c + d * far, -d, far)
                if hit is not None:
                    r[i, j] = far - hit
        self.r = self._blur(self._fill(r), blur)
        if hull:
            self.r = np.array([self._hull(q) for q in self.r])

    def firm(self, s0, s1, share):
        """高さ s0〜s1 の間を、いちばん太い所にそろえた輪（share は 0〜1）。固いベルトが、すぼまった布の上でまっすぐ立つ形。"""
        import copy
        out = copy.copy(self)
        k = (self.s >= s0) & (self.s <= s1)
        out.r = self.r.copy()
        out.r[k] += (self.r[k].max(0) - self.r[k]) * share
        return out

    def way(self, a):
        t = np.radians(a)
        return np.cos(t)[..., None] * self.x + np.sin(t)[..., None] * self.y

    @staticmethod
    def _fill(r):
        for i in range(len(r)):
            bad = np.isnan(r[i])
            if bad.all():
                continue
            n = len(r[i])
            k = np.nonzero(~bad)[0]
            r[i] = np.interp(np.arange(n), np.concatenate([k - n, k, k + n]), np.tile(r[i][k], 3))
        good = [i for i in range(len(r)) if not np.isnan(r[i]).any()]
        if not good:
            raise RuntimeError('面が見つからない（軸か far を見直す）')
        for i in range(len(r)):
            if np.isnan(r[i]).any():
                r[i] = r[min(good, key=lambda k: abs(k - i))]
        return r

    @staticmethod
    def _blur(r, blur):
        out = r
        for axis, sigma in ((1, blur[0]), (0, blur[1])):
            if sigma <= 0:
                continue
            n = int(math.ceil(sigma * 3))
            w = np.exp(-.5 * (np.arange(-n, n + 1) / sigma) ** 2)
            w /= w.sum()
            if axis == 1:
                out = sum(q * np.roll(out, k, 1) for k, q in zip(range(-n, n + 1), w))
            else:
                pad = np.concatenate([np.repeat(out[:1], n, 0), out, np.repeat(out[-1:], n, 0)])
                out = sum(q * pad[n + k:n + k + len(out)] for k, q in zip(range(-n, n + 1), w))
        return out

    def _hull(self, r):
        """引っぱって張ったひものように、へこみを渡る輪。"""
        t = np.radians(self.angles)
        p = np.stack([r * np.cos(t), r * np.sin(t)], 1)
        order = sorted(range(len(p)), key=lambda i: (p[i][0], p[i][1]))

        def turned(a, b, c):
            return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

        def half(ids):
            h = []
            for i in ids:
                while len(h) > 1 and turned(p[h[-2]], p[h[-1]], p[i]) <= 0:
                    h.pop()
                h.append(i)
            return h
        lo, hi = half(order), half(order[::-1])
        h = p[lo[:-1] + hi[:-1]]
        out = np.empty(len(r))
        nxt = np.roll(h, -1, 0)
        for j, a in enumerate(t):
            d = np.array([math.cos(a), math.sin(a)])
            e = nxt - h
            den = d[0] * e[:, 1] - d[1] * e[:, 0]
            k = np.abs(den) > 1e-12
            m = (h[k, 0] * e[k, 1] - h[k, 1] * e[k, 0]) / den[k]
            q = (h[k, 0] * d[1] - h[k, 1] * d[0]) / den[k]
            good = (m > 0) & (q >= -1e-6) & (q <= 1 + 1e-6)
            out[j] = m[good].max() if good.any() else r[j]
        return out

    def radius(self, a, s):
        a, s = np.broadcast_arrays(np.asarray(a, float), np.asarray(s, float))
        n = len(self.angles)
        x = (a % 360) / 360 * n
        i0 = np.floor(x).astype(int)
        fx = x - i0
        y = np.clip((s - self.s[0]) / (self.s[-1] - self.s[0]) * (len(self.s) - 1), 0, len(self.s) - 1)
        j0 = np.minimum(np.floor(y).astype(int), len(self.s) - 2)
        fy = y - j0

        def cubic(t):
            # Catmull-Rom の 4 つの重み（向きに沿ってなめらかに）
            return (-.5 * t + t ** 2 - .5 * t ** 3, 1 - 2.5 * t ** 2 + 1.5 * t ** 3, .5 * t + 2 * t ** 2 - 1.5 * t ** 3, -.5 * t ** 2 + .5 * t ** 3)
        w = cubic(fx)
        row = lambda j: sum(w[k] * self.r[j, (i0 + k - 1) % n] for k in range(4))
        return row(j0) * (1 - fy) + row(j0 + 1) * fy

    def at(self, a, s, w=0.0):
        a, s, w = np.broadcast_arrays(np.asarray(a, float), np.asarray(s, float), np.asarray(w, float))
        return self.o + self.z * s[..., None] + self.way(a) * (self.radius(a, s) + w)[..., None]

    def length(self, s, lift=.002):
        """高さ s の輪に沿った長さの表（−720〜720 度）。"""
        a = np.arange(-720, 721, 2.0)
        p = self.at(a, s, lift)
        return a, np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])

    def turn(self, a0, u, s, lift=.002):
        """a0 から、輪に沿って u（m）進んだ向き（度）。"""
        a, length = self.length(s, lift)
        return np.interp(np.interp(a0, a, length) + u, length, a)

    def out(self, a, s):
        """面の向き（近くの点から求める）。"""
        e = 1.5
        du = self.at(a + e, s) - self.at(a - e, s)
        dv = self.at(a, s + .002) - self.at(a, s - .002)
        return unit(np.cross(du, dv))


class At:
    """平らな座標（u・v・w）を、点 origin に、w を out、v を up へ向けて置く。roll は外から見て左回り（度）。"""

    def __init__(self, origin, out, up=(0, 0, 1), roll=0.0):
        w = unit(out)
        v = unit(np.asarray(up, float) - w * (w @ np.asarray(up, float)))
        u = np.cross(v, w)
        c, s = math.cos(math.radians(roll)), math.sin(math.radians(roll))
        self.R = np.stack([u * c + v * s, v * c - u * s, w], 1)
        self.o = np.asarray(origin, float)

    def map(self, q):
        return np.asarray(q, float) @ self.R.T + self.o

    def __call__(self, co, normal, loop_vert):
        return self.map(co), normal @ self.R.T

    whole = __call__

    def then(self, u, v, w, roll=0.0, tilt=0.0):
        """この向きの上の点 (u, v, w) に、roll と、u の軸まわりの傾き tilt（度。上が奥へ）を付けて置く。"""
        a = math.radians(tilt)
        out = self.R @ np.array([0, math.sin(a), math.cos(a)])
        up = self.R @ np.array([0, math.cos(a), -math.sin(a)])
        return At(self.map(np.array([u, v, w])), out, up, roll)


class Bend:
    """平らな座標を、輪の面に沿わせる。lean は上へ行くほど奥へ倒す角度（度）。stiff なら、上下には曲げない（高さ s0 の輪だけに沿う）。"""

    def __init__(self, ring, a0, s0, roll=0.0, lift=0.0, lean=0.0, stiff=False):
        self.ring, self.a0, self.s0, self.lift, self.lean, self.stiff = ring, a0, s0, lift, math.tan(math.radians(lean)), stiff
        self.c, self.s = math.cos(math.radians(roll)), math.sin(math.radians(roll))
        a, length = ring.length(s0)
        self.table = (a, length, np.interp(a0, a, length))

    def map(self, q):
        u, v, w = np.asarray(q, float).T
        u, v = u * self.c - v * self.s, u * self.s + v * self.c
        a, length, start = self.table
        a = np.interp(start + u, length, a)
        w = w + self.lift - v * self.lean
        if self.stiff:
            return self.ring.at(a, self.s0, w) + self.ring.z * v[..., None]
        return self.ring.at(a, self.s0 + v, w)

    def __call__(self, co, normal, loop_vert):
        e = 3e-4
        d = [(self.map(co + e * q) - self.map(co - e * q)) / (2 * e) for q in np.eye(3)]
        cof = (np.cross(d[1], d[2]), np.cross(d[2], d[0]), np.cross(d[0], d[1]))
        n = sum(normal[:, k:k + 1] * cof[k][loop_vert] for k in range(3))
        return self.map(co), n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)

    def spot(self, u=0.0, v=0.0, w=0.0):
        """面の上の点 (u, v) に、まっすぐ置く向き。"""
        e = 2e-3
        p = self.map(np.array([[u, v, w], [u + e, v, w], [u - e, v, w], [u, v + e, w], [u, v - e, w]]))
        out = np.cross(p[1] - p[2], p[3] - p[4])
        return At(p[0], out, p[3] - p[4])


def cut(bm, step, axis=0):
    """曲げられるように、向き axis に step ごとの切れ目を入れる。"""
    co = np.array([v.co[axis] for v in bm.verts])
    n = [0.0, 0.0, 0.0]
    n[axis] = 1.0
    for k in range(int(math.ceil(co.min() / step)), int(math.floor(co.max() / step)) + 1):
        if co.min() + 1e-4 < k * step < co.max() - 1e-4:
            p = [0.0, 0.0, 0.0]
            p[axis] = k * step
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=p, plane_no=n, dist=1e-6)
    return bm


def patch(P, name, frame, poly, lift, depth=.03):
    """身体の部品の面を、frame（At）から見た凸の多角形 poly（m。反時計回り）で切り抜き、lift だけ浮かせた布にする。

    もとの面と同じ形なので、体が曲がっても突き抜けない。返す網は、置いた後の位置（local は frame の座標）。
    """
    m = P[name]
    v = np.asarray(m.v, float)
    q = (v - frame.o) @ frame.R
    n = np.zeros_like(v)
    for f in m.f:
        p = v[list(f)]
        k = np.cross(p[1] - p[0], p[2] - p[0])
        n[list(f)] += k
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    poly = np.asarray(poly, float)
    lo, hi = poly.min(0) - .02, poly.max(0) + .02
    bm = bmesh.new()
    lay = bm.verts.layers.float_vector.new('n')
    made = {}
    for f in m.f:
        c = q[list(f)]
        if (c[:, :2].max(0) < lo).any() or (c[:, :2].min(0) > hi).any() or np.abs(c[:, 2]).min() > depth or (n[list(f)] @ frame.R[:, 2]).min() < .1:
            continue
        for i in f:
            if i not in made:
                made[i] = bm.verts.new(q[i])
                made[i][lay] = n[i] @ frame.R
        bm.faces.new([made[i] for i in f])
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        d = b - a
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(*a, 0), plane_no=(d[1], -d[0], 0), clear_outer=True, dist=1e-6)
    base = {k: k.co.copy() for k in bm.verts}
    for k in bm.verts:
        k.co = base[k] + k[lay].normalized() * lift
    edge = [e for e in bm.edges if e.is_boundary]
    grown = bmesh.ops.extrude_edge_only(bm, edges=edge)['geom']
    for k in [g for g in grown if isinstance(g, bmesh.types.BMVert)]:
        k.co = k.co - k[lay].normalized() * (lift + .0006)
    return bm


def strip(P, name, planes, seed, lift, reach=.16):
    """身体の部品の面を、面の並び planes（点と、残す側と反対の向き）で切り、seed に近いひとつながりを、lift だけ浮かせた布にする（腕章）。"""
    m = P[name]
    v = np.asarray(m.v, float)
    n = np.zeros_like(v)
    for f in m.f:
        p = v[list(f)]
        n[list(f)] += np.cross(p[1] - p[0], p[2] - p[0])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    bm = bmesh.new()
    lay = bm.verts.layers.float_vector.new('n')
    made = {}
    close = np.linalg.norm(v - np.asarray(seed, float), axis=1) < reach
    for f in m.f:
        if not close[list(f)].all():
            continue
        for i in f:
            if i not in made:
                made[i] = bm.verts.new(v[i])
                made[i][lay] = n[i]
        bm.faces.new([made[i] for i in f])
    for p, d in planes:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=tuple(map(float, p)), plane_no=tuple(map(float, d)), clear_outer=True, dist=1e-6)
    s = Vector(seed)
    first = min(bm.faces, key=lambda f: (f.calc_center_median() - s).length)
    keep, todo = {first}, [first]
    while todo:
        for e in todo.pop().edges:
            for f in e.link_faces:
                if f not in keep:
                    keep.add(f)
                    todo.append(f)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context='FACES')
    for k in bm.verts:
        k.co = k.co + k[lay].normalized() * lift
    grown = bmesh.ops.extrude_edge_only(bm, edges=[e for e in bm.edges if e.is_boundary])['geom']
    for k in [g for g in grown if isinstance(g, bmesh.types.BMVert)]:
        k.co = k.co - k[lay].normalized() * (lift + .0006)
    return bm


def skin(P, name, keep, lift, sink=.0006):
    """身体の部品のうち keep（面の頂点の番号の列 → 真偽）の面を、法線の向きへ lift だけ浮かせた殻にする（手袋など）。"""
    m = P[name]
    v = np.asarray(m.v, float)
    n = np.zeros_like(v)
    faces = [list(f) for f in m.f if keep(np.asarray(f))]
    for f in faces:
        p = v[f]
        n[f] += np.cross(p[1] - p[0], p[2] - p[0]) + (np.cross(p[2] - p[0], p[3] - p[0]) if len(f) > 3 else 0)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    bm = bmesh.new()
    lay = bm.verts.layers.float_vector.new('n')
    made = {}
    for f in faces:
        for i in f:
            if i not in made:
                made[i] = bm.verts.new(v[i] + n[i] * lift)
                made[i][lay] = n[i]
        bm.faces.new([made[i] for i in f])
    grown = bmesh.ops.extrude_edge_only(bm, edges=[e for e in bm.edges if e.is_boundary])['geom']
    for k in [g for g in grown if isinstance(g, bmesh.types.BMVert)]:
        k.co = k.co - k[lay].normalized() * (lift + sink)
    return bm


def slab(poly, w0, w1):
    """(u, v) の多角形を、w0 から w1 まで押し出した板。"""
    return mk.extrude([tuple(map(float, p)) for p in poly], 'z', w0, w1)


def frame2d(outer, inner, w0, w1):
    """外の線と内の線（同じ数の点）の間の、枠の形の板。"""
    n = len(outer)
    v = [(*p, w) for w in (w0, w1) for ring in (outer, inner) for p in ring]
    f = []
    for i in range(n):
        j = (i + 1) % n
        o0, i0, o1, i1 = 0, n, 2 * n, 3 * n
        f += [(o1 + i, o1 + j, i1 + j, i1 + i), (o0 + j, o0 + i, i0 + i, i0 + j), (o0 + i, o0 + j, o1 + j, o1 + i), (i0 + j, i0 + i, i1 + i, i1 + j)]
    return mk.bm_from([tuple(map(float, q)) for q in v], f)


def loft(sections):
    """(点の列, w) の断面（同じ数の点）を順につないだ立体。"""
    n = len(sections[0][0])
    v = [(float(p[0]), float(p[1]), float(w)) for poly, w in sections for p in poly]
    f = [tuple(range(n))[::-1], tuple(range((len(sections) - 1) * n, len(sections) * n))]
    for k in range(len(sections) - 1):
        for i in range(n):
            j = (i + 1) % n
            f.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
    return mk.bm_from(v, f)


def ribbon(path, half, thick, widths=None):
    """(v, w) の折れ線に沿って、幅 half × 2、厚さ thick の帯を渡す（u が幅の向き。w の外側へ厚みを付ける）。"""
    p = np.asarray(path, float)
    d = np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    out = np.stack([d[:, 1], -d[:, 0]], 1)
    if out[len(out) // 2] @ np.array([0, 1]) < 0:
        out = -out
    v, f = [], []
    for i, (q, o) in enumerate(zip(p, out)):
        h = half * (widths[i] if widths is not None else 1)
        for u, t in ((-h, 0), (h, 0), (h, thick), (-h, thick)):
            v.append((u, q[0] + o[0] * t, q[1] + o[1] * t))
    for i in range(len(p) - 1):
        a, b = i * 4, i * 4 + 4
        for k in range(4):
            m = (k + 1) % 4
            f.append((a + k, a + m, b + m, b + k))
    f += [(3, 2, 1, 0), tuple(len(v) - 4 + k for k in range(4))]
    return mk.bm_from(v, f)


def rail(points, normals, half, thick, taper=None):
    """空間の折れ線 points に沿う角棒。normals は外の向き、half は幅の半分、thick は外への厚み。元の平らな座標（長さ・幅・高さ）も返す。"""
    p, n = np.asarray(points, float), np.asarray(normals, float)
    d = np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    side = np.cross(n, d)
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    n = np.cross(d, side)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    v, local = [], []
    for i in range(len(p)):
        h = half * (taper[i] if taper is not None else 1)
        for a, w in ((-h, 0), (h, 0), (h, thick), (-h, thick)):
            v.append(p[i] + side[i] * a + n[i] * w)
            local.append((run[i], a, w))
    f = [(i * 4 + k, i * 4 + (k + 1) % 4, i * 4 + 4 + (k + 1) % 4, i * 4 + 4 + k) for i in range(len(p) - 1) for k in range(4)]
    f += [(3, 2, 1, 0), tuple(len(v) - 4 + k for k in range(4))]
    return mk.bm_from([tuple(map(float, q)) for q in v], f), np.array(local, np.float32)


def grow(poly, d):
    """線を外（d > 0）へずらす。poly は反時計回り。"""
    p = np.asarray(poly, float)
    t = np.roll(p, -1, 0) - np.roll(p, 1, 0)
    t /= np.linalg.norm(t, axis=1, keepdims=True)
    return p + np.stack([t[:, 1], -t[:, 0]], 1) * d


def ring_path(points, steps=6):
    """閉じた線をなめらかにする。"""
    p = [np.asarray(q, float) for q in points]
    n = len(p)
    out = []
    for i in range(n):
        p0, p1, p2, p3 = p[(i - 1) % n], p[i], p[(i + 1) % n], p[(i + 2) % n]
        for k in range(steps):
            t = k / steps
            out.append(.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return np.array(out)


def smooth_path(points, steps=6):
    """折れ線を Catmull-Rom でなめらかにする。"""
    p = [np.asarray(q, float) for q in points]
    out = []
    for i in range(len(p) - 1):
        p0, p1, p2, p3 = p[max(i - 1, 0)], p[i], p[i + 1], p[min(i + 2, len(p) - 1)]
        for k in range(steps):
            t = k / steps
            out.append(.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    return np.array(out + [p[-1]])


class Gear(mk.Kit):
    """小物の部品。1 つずつ、元の平らな座標（local）と、骨への付け方（bind）を持つ。

    bind は、骨の名前（その骨だけに付く）、('skin', 身体の部品の名前…)（面の重みを写す）、('spot', 点, 身体の部品の名前…)
    （その点の重みを、部品の全体に付ける）、('chain', 骨の並び, 長さの始まりと終わり)（local の v に沿って順に受け持つ）。
    """

    def __init__(self):
        super().__init__()
        self.max_sides = 5
        self.bind = {}

    def put(self, bm, name, bind, mat, place=None, bevel=0.0, seg=0, step=0.0, density=1.0, **more):
        if name in self.bind:
            raise RuntimeError('同じ名前の部品: ' + name)
        seg = seg or (2 if bevel >= .0011 else 1)
        if step:
            cut(bm, step)
        p = self.add(bm, name, name, mat, bevel=bevel, seg=seg, density=density, **more)
        p.local = p.co.copy()
        if place is not None:
            co, n = place(p.co.astype(float), p.normal.astype(float), p.loop_vert)
            p.co, p.normal = co.astype(np.float32), n.astype(np.float32)
        self.bind[name] = bind
        return p

    def band(self, ring, name, bind, mat, s, half, thick, lift=0.0, n=80, span=None, rows=3, density=1.0, inner=.0012, edge=.0010):
        """輪の面に巻く帯。s は高さ（数か、向き a の関数）。span を渡すと、その向きの間だけ（端は閉じる）。"""
        full = span is None
        a = np.linspace(0, 360, n, endpoint=False) if full else np.linspace(span[0], span[1], n)
        at = np.array([s(q) if callable(s) else s for q in a], float)
        e = min(edge, half * .4)
        cross = [(-half, -inner), (-half, thick * .5), (-half + e, thick)] + [(-half + e + (2 * half - 2 * e) * k / rows, thick) for k in range(1, rows)] \
            + [(half - e, thick), (half, thick * .5), (half, -inner)]
        m = len(cross)
        table = ring.length(float(at.mean()))
        base = np.interp(0.0 if full else (span[0] + span[1]) / 2, *table)
        run = np.concatenate([[0], np.cumsum([math.dist(p, q) for p, q in zip(cross, cross[1:])])])
        v, local, flat = [], [], []
        for q, z in zip(a, at):
            for (dv, w), r in zip(cross, run):
                v.append(ring.at(q, z + dv, lift + w))
                local.append((np.interp(q, *table) - base, dv, w))
                flat.append((local[-1][0], r))
        f = []
        for i in range(n if full else n - 1):
            j = (i + 1) % n
            for k in range(m - 1):
                f.append((i * m + k, j * m + k, j * m + k + 1, i * m + k + 1))
        if not full:
            f += [tuple(range(m)), tuple(range((n - 1) * m, n * m))[::-1]]
        p = self.add(mk.bm_from([tuple(map(float, q)) for q in v], f), name, name, mat, density=density, angle=48.0, recalc=False)
        if len(p.co) != len(local):
            raise RuntimeError(f'{name}: 頂点の数が変わった')
        p.local, p.flat, p.turn = np.array(local, np.float32), np.array(flat, np.float32), float(np.ptp(table[1])) if full else None
        self.bind[name] = bind
        return p

    def bar(self, points, normals, half, thick, name, bind, mat, bevel=.0006, taper=None, density=1.0):
        """面に沿って走る角棒。"""
        bm, _ = rail(points, normals, half, thick, taper)
        p = self.add(bm, name, name, mat, bevel=bevel, density=density, angle=50.0)
        p.local = p.co.copy()
        self.bind[name] = bind
        return p

    def pipe(self, points, r, name, bind, mat, seg=8, cyclic=False, steps=0, density=.7):
        """点の列に沿った管。"""
        p = self.add(mk.tube([tuple(map(float, q)) for q in points], r, seg, cyclic, steps), name, name, mat, density=density, angle=50.0)
        p.local = p.co.copy()
        self.bind[name] = bind
        return p

    # 小物が付いて行かない骨（ももに押されて上着の裾がめくれても、ベルトは腰に留まる）と、代わりの骨
    FIRM = {'JacketHem.L': 'Hips', 'JacketHem.R': 'Hips'}

    def _firm(self, surface, w):
        for a, b in self.FIRM.items():
            if a in surface.names:
                w[:, surface.names.index(b)] += w[:, surface.names.index(a)]
                w[:, surface.names.index(a)] = 0
        return w

    def weights(self, part, surfaces, bones):
        """部品の頂点ごとの骨の重み（骨の名前 → 配列）。"""
        b = self.bind[part.name]
        n = len(part.co)
        if isinstance(b, str):
            return {b: np.ones(n)}
        kind = b[0]
        if kind == 'skin':
            s = surfaces(b[1:])
            w = self._firm(s, s.weights(part.co))
            return {g: w[:, k] for k, g in enumerate(s.names) if w[:, k].max() > 0}
        if kind == 'spot':
            s = surfaces(b[2:])
            w = self._firm(s, s.weights([b[1]]))[0]
            return {g: np.full(n, w[k]) for k, g in enumerate(s.names) if w[k] > 0}
        if kind == 'chain':
            names, (a, z) = b[1], b[2]
            t = np.clip((part.local[:, 1] - a) / (z - a), 0, 1) * (len(names) - 1)
            i = np.minimum(np.floor(t).astype(int), len(names) - 2)
            f = t - i
            f = f * f * (3 - 2 * f)
            out = {g: np.zeros(n) for g in names}
            for k, g in enumerate(names):
                out[g] = np.where(i == k, 1 - f, 0) + np.where(i + 1 == k, f, 0)
            return {g: w for g, w in out.items() if w.max() > 0}
        raise RuntimeError(f'{part.name}: 付け方が分からない: {b}')
