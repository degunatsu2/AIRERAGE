"""絵を描くための下ごしらえ: 網の UV を絵の平面に広げ、画素ごとの位置と向きを求める。"""
import cv2
import numpy as np


class Bake:
    """網 m の UV を size の絵に写し、画素ごとの位置 p・法線 n・部品の番号 part を持つ。"""

    def __init__(self, m, size, faces=None, up=1):
        n = size // up
        v, nr = np.asarray(m.v, float), m.normals()
        self.p = np.zeros((n, n, 3), np.float32)
        self.n = np.zeros((n, n, 3), np.float32)
        self.ok = np.zeros((n, n), bool)
        for i, f in enumerate(m.f):
            if faces is not None and not faces(i):
                continue
            uv = np.asarray(m.uv[i], float)
            q = np.stack([uv[:, 0] * n - .5, (1 - uv[:, 1]) * n - .5], 1)
            for t in range(1, len(f) - 1):
                self._tri(q[[0, t, t + 1]], v[[f[0], f[t], f[t + 1]]], nr[[f[0], f[t], f[t + 1]]], n)
        # ふちの外へ少し広げる
        inv = (~self.ok).astype(np.uint8)
        d, idx = cv2.distanceTransformWithLabels(inv, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
        ys, xs = np.nonzero(self.ok)
        ly, lx = np.zeros(idx.max() + 1, int), np.zeros(idx.max() + 1, int)
        ly[idx[ys, xs]], lx[idx[ys, xs]] = ys, xs
        near = d < 10
        self.p[near], self.n[near] = self.p[ly[idx[near]], lx[idx[near]]], self.n[ly[idx[near]], lx[idx[near]]]
        self.ok = near
        if up > 1:
            self.p = cv2.resize(self.p, (size, size), interpolation=cv2.INTER_LINEAR)
            self.n = cv2.resize(self.n, (size, size), interpolation=cv2.INTER_LINEAR)
            self.ok = cv2.resize(self.ok.astype(np.uint8), (size, size), interpolation=cv2.INTER_NEAREST) > 0
        self.n /= np.maximum(np.linalg.norm(self.n, axis=-1, keepdims=True), 1e-6)

    def _tri(self, q, p, nr, n):
        x0, y0 = np.floor(q.min(0)).astype(int)
        x1, y1 = np.ceil(q.max(0)).astype(int) + 1
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, n), min(y1, n)
        if x1 <= x0 or y1 <= y0:
            return
        (ax, ay), (bx, by), (cx, cy) = q
        d = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
        if abs(d) < 1e-9:
            return
        y, x = np.mgrid[y0:y1, x0:x1]
        w1 = ((x - ax) * (cy - ay) - (cx - ax) * (y - ay)) / d
        w2 = ((bx - ax) * (y - ay) - (x - ax) * (by - ay)) / d
        w0 = 1 - w1 - w2
        e = -.02
        k = (w0 >= e) & (w1 >= e) & (w2 >= e)
        if not k.any():
            return
        w = np.stack([w0[k], w1[k], w2[k]], 1)
        yy, xx = y[k], x[k]
        self.p[yy, xx], self.n[yy, xx], self.ok[yy, xx] = w @ p, w @ nr, True


def tone_lookup(lab, x, y, classes, soft=.55, s=1.0):
    """段の絵 lab を画素位置 (x, y) で読む。境目は soft 画素の幅でなめらかに。返すのは (…, 段の数) の割合。"""
    q = []
    for k in classes:
        a = cv2.GaussianBlur((lab == k).astype(np.float32), (0, 0), s)
        q.append(cv2.remap(a, x.astype(np.float32), y.astype(np.float32), cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE))
    q = np.stack(q, -1)
    e = np.exp((q - q.max(-1, keepdims=True)) * (6.0 / soft))
    return e / e.sum(-1, keepdims=True)


def poly_dist(p, line):
    """点の並び p（…, 3）から折れ線 line までの近さ。"""
    line = np.asarray(line, np.float32)
    sh = p.shape[:-1]
    q = p.reshape(-1, 3)
    best = np.full(len(q), 1e9, np.float32)
    for a, b in zip(line[:-1], line[1:]):
        d = b - a
        L = float(d @ d)
        if L < 1e-12:
            continue
        t = np.clip(((q - a) @ d) / L, 0, 1)
        r = q - a - t[:, None] * d
        best = np.minimum(best, np.einsum('ij,ij->i', r, r))
    return np.sqrt(best).reshape(sh)
