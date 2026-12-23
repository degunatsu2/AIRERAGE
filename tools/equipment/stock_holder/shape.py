"""ストックホルダーの形の道具（docs/25）。単位は mm。+X が右、+Z が上、−Y が正面（Blender の正面）。

帯（sweep）は、2D の中心線に沿って断面を流した網。鍛造したカラビナのような、幅の変わる骨組みに使う。
"""
import math

import bmesh
import numpy as np
from mathutils import Matrix, Vector


def curve(points, step=1.0, closed=False, tension=0.5, fine=48):
    """点を通るなめらかな線（求心 Catmull-Rom）を、曲がりに合わせた間隔で並べ直す。points は (x, z, 半分の幅)。"""
    p = np.array(points, float)
    n = len(p)
    out = []
    count = n if closed else n - 1
    for i in range(count):
        p1, p2 = p[i], p[(i + 1) % n]
        p0 = p[(i - 1) % n] if closed or i > 0 else 2 * p1 - p2
        p3 = p[(i + 2) % n] if closed or i + 2 < n else 2 * p2 - p1
        t0 = 0.0
        t1 = t0 + max(1e-6, np.linalg.norm(p1[:2] - p0[:2])) ** tension
        t2 = t1 + max(1e-6, np.linalg.norm(p2[:2] - p1[:2])) ** tension
        t3 = t2 + max(1e-6, np.linalg.norm(p3[:2] - p2[:2])) ** tension
        for k in range(fine):
            t = t1 + (t2 - t1) * k / fine
            a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1
            a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2
            a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
            b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
            b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
            out.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    if not closed:
        out.append(p[-1])
    dense = np.array(out)
    ring = np.vstack([dense, dense[:1]]) if closed else dense
    seg = np.diff(ring[:, :2], axis=0)
    length = np.linalg.norm(seg, axis=1)
    angle = np.unwrap(np.arctan2(seg[:, 1], seg[:, 0]))
    bend = np.abs(np.gradient(angle)) / np.maximum(length, 1e-6)
    # 曲がる所ほど細かく刻む（まっすぐな所は step の 2.2 倍まで）。
    density = 1.0 / step * np.clip(0.45 + bend * 14.0, 0.45, 1.6)
    s = np.concatenate([[0], np.cumsum(length * density)])
    m = max(4, int(round(s[-1])))
    at = np.linspace(0, s[-1], m + 1)
    if closed:
        at = at[:-1]
    return np.stack([np.interp(at, s, ring[:, k]) for k in range(ring.shape[1])], 1)


def normals2(path, closed):
    """線の左手の向き（進む向きを 90° 反時計回り）。"""
    if closed:
        d = np.roll(path[:, :2], -1, 0) - np.roll(path[:, :2], 1, 0)
    else:
        d = np.gradient(path[:, :2], axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    return np.stack([-d[:, 1], d[:, 0]], 1), d


def sweep(path, section, closed=False, cap=True):
    """path の各点で section(i, 半分の幅) = [(横, 奥行き)] を並べて張る。横は線の左手が +。"""
    n, _ = normals2(path, closed)
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(path):
        ring = [bm.verts.new((p[0] + n[i, 0] * a, y, p[1] + n[i, 1] * a)) for a, y in section(i, p[2])]
        rings.append(ring)
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    for a, b in pairs:
        m = len(a)
        for k in range(m):
            j = (k + 1) % m
            bm.faces.new((a[k], a[j], b[j], b[k]))
    if not closed and cap:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def round_section(half_depth, r=1.6, seg=3):
    """角の丸い四角の断面。"""
    def f(i, w):
        c = min(r, w * 0.95, half_depth * 0.95)
        out = []
        for sx, sy, a0 in ((1, -1, -90), (1, 1, 0), (-1, 1, 90), (-1, -1, 180)):
            for k in range(seg + 1):
                a = math.radians(a0 + 90 * k / seg)
                out.append((sx * (w - c) + c * math.cos(a), sy * (half_depth - c) + c * math.sin(a)))
        return out
    return f


def front(x, z, y=0.0):
    return Vector((x, y, z))


def rot_y(angle, origin=(0, 0, 0)):
    o = Vector(origin)
    return Matrix.Translation(o) @ Matrix.Rotation(angle, 4, 'Y') @ Matrix.Translation(-o)
