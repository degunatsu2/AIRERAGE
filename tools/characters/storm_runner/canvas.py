"""テクスチャを描くための小さな道具（numpy と OpenCV）。座標はすべて UV（左下が原点）か画素で渡す。"""
import os
import cv2
import numpy as np
from srkit import spline


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


class Canvas:
    SS = 1 if os.environ.get('SR_FAST') else 2      # SR_FAST=1 で試し描き（粗いが速い）

    def __init__(self, size, color='FFFFFF'):
        self.n = size
        self.w = size * self.SS
        self.a = np.empty((self.w, self.w, 3), np.float32)
        self.a[:] = rgb(color) if isinstance(color, str) else color

    # --- 覆い（0〜1 の絵） ---
    def _p(self, uv):
        uv = np.asarray(uv, float)
        return np.stack([uv[..., 0] * self.w, (1 - uv[..., 1]) * self.w], -1)

    def poly(self, uv, smooth=False, closed=True):
        uv = np.asarray(uv, float)
        if smooth:
            uv = spline(uv, max(60, 12 * len(uv)), closed=closed)
        m = np.zeros((self.w, self.w), np.uint8)
        cv2.fillPoly(m, [np.round(self._p(uv) * 16).astype(np.int32)], 255, cv2.LINE_AA, 4)
        return m.astype(np.float32) / 255

    def line(self, uv, width, smooth=False, taper=(1, 1)):
        """幅 width（画素、できあがりの大きさで）の線。taper は両端の太さの割合。"""
        uv = np.asarray(uv, float)
        if smooth:
            uv = spline(uv, max(40, 10 * len(uv)))
        p = self._p(uv)
        t = np.gradient(p, axis=0)
        t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
        k = np.linspace(0, 1, len(p))
        w = np.asarray(width, float) * self.SS / 2
        w = np.interp(k, np.linspace(0, 1, len(w)), w) if w.ndim else np.full(len(p), w)
        w = w * np.minimum(1, taper[0] + (1 - taper[0]) * k * 4) * np.minimum(1, taper[1] + (1 - taper[1]) * (1 - k) * 4)
        n = np.stack([-t[:, 1], t[:, 0]], 1) * w[:, None]
        m = np.zeros((self.w, self.w), np.uint8)
        q = np.vstack([p + n, (p - n)[::-1]])
        # 自分と交わる線でも欠けないように、区間ごとに塗る
        for i in range(len(p) - 1):
            s = np.array([p[i] + n[i], p[i + 1] + n[i + 1], p[i + 1] - n[i + 1], p[i] - n[i]])
            cv2.fillConvexPoly(m, np.round(s * 16).astype(np.int32), 255, cv2.LINE_8, 4)
        cv2.polylines(m, [np.round(q * 16).astype(np.int32)], True, 255, 1, cv2.LINE_AA, 4)
        return m.astype(np.float32) / 255

    def ellipse(self, c, r, ang=0):
        t = np.linspace(0, 2 * np.pi, 96, endpoint=False)
        a = np.radians(ang)
        x, y = np.cos(t) * r[0], np.sin(t) * r[1]
        return self.poly(np.stack([c[0] + x * np.cos(a) - y * np.sin(a), c[1] + x * np.sin(a) + y * np.cos(a)], 1))

    def blur(self, m, px):
        k = px * self.SS
        return cv2.GaussianBlur(m, (0, 0), k)

    def ramp(self, a, b):
        """UV の点 a で 0、b で 1 になる直線の濃さ。"""
        y, x = np.mgrid[0:self.w, 0:self.w].astype(np.float32)
        u, v = (x + .5) / self.w, 1 - (y + .5) / self.w
        a, b = np.asarray(a, float), np.asarray(b, float)
        d = b - a
        return np.clip(((u - a[0]) * d[0] + (v - a[1]) * d[1]) / (d @ d), 0, 1).astype(np.float32)

    # --- 狭い範囲だけを塗る（線や小さな形をたくさん描くとき） ---
    def _box(self, p, pad):
        x0, y0 = np.floor(p.min(0) - pad).astype(int)
        x1, y1 = np.ceil(p.max(0) + pad).astype(int)
        return max(x0, 0), max(y0, 0), min(x1, self.w), min(y1, self.w)

    def _blend(self, b, m, color, alpha, blur, mode):
        x0, y0, x1, y1 = b
        if blur:
            m = cv2.GaussianBlur(m, (0, 0), blur * self.SS)
        m = (m * alpha)[..., None]
        a = self.a[y0:y1, x0:x1]
        c = rgb(color) if isinstance(color, str) else np.asarray(color, np.float32)
        if mode == 'multiply':
            c = a * c
        self.a[y0:y1, x0:x1] = a * (1 - m) + c * m

    def stroke(self, uv, width, color, alpha=1.0, smooth=True, taper=(.25, .1), blur=0, mode='normal'):
        uv = np.asarray(uv, float)
        if smooth:
            uv = spline(uv, max(30, 8 * len(uv)))
        p = self._p(uv)
        w = np.asarray(width, float) * self.SS / 2
        b = self._box(p, w.max() + blur * self.SS * 3 + 2)
        if b[2] <= b[0] or b[3] <= b[1]:
            return self
        p = p - np.array(b[:2])
        t = np.gradient(p, axis=0)
        t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9)
        k = np.linspace(0, 1, len(p))
        w = np.interp(k, np.linspace(0, 1, len(w)), w) if w.ndim else np.full(len(p), float(w))
        w = w * np.minimum(1, taper[0] + (1 - taper[0]) * k * 4) * np.minimum(1, taper[1] + (1 - taper[1]) * (1 - k) * 4)
        n = np.stack([-t[:, 1], t[:, 0]], 1) * w[:, None]
        m = np.zeros((b[3] - b[1], b[2] - b[0]), np.uint8)
        for i in range(len(p) - 1):
            s = np.array([p[i] + n[i], p[i + 1] + n[i + 1], p[i + 1] - n[i + 1], p[i] - n[i]])
            cv2.fillConvexPoly(m, np.round(s * 16).astype(np.int32), 255, cv2.LINE_AA, 4)
        self._blend(b, m.astype(np.float32) / 255, color, alpha, blur, mode)
        return self

    def fill(self, uv, color, alpha=1.0, smooth=False, blur=0, mode='normal'):
        uv = np.asarray(uv, float)
        if smooth:
            uv = spline(uv, max(60, 12 * len(uv)), closed=True)
        p = self._p(uv)
        b = self._box(p, blur * self.SS * 3 + 2)
        if b[2] <= b[0] or b[3] <= b[1]:
            return self
        m = np.zeros((b[3] - b[1], b[2] - b[0]), np.uint8)
        cv2.fillPoly(m, [np.round((p - np.array(b[:2])) * 16).astype(np.int32)], 255, cv2.LINE_AA, 4)
        self._blend(b, m.astype(np.float32) / 255, color, alpha, blur, mode)
        return self

    # --- 塗る ---
    def put(self, m, color, alpha=1.0, mode='normal'):
        m = (m * alpha)[..., None]
        c = rgb(color) if isinstance(color, str) else color
        if mode == 'multiply':
            c = self.a * c
        elif mode == 'screen':
            c = 1 - (1 - self.a) * (1 - c)
        self.a = self.a * (1 - m) + c * m
        return self

    def grad(self, m, c0, c1, a, b, alpha=1.0):
        t = self.ramp(a, b)[..., None]
        return self.put(m, rgb(c0) * (1 - t) + rgb(c1) * t, alpha)

    def image(self):
        return cv2.resize(self.a, (self.n, self.n), interpolation=cv2.INTER_AREA)

    def save(self, path):
        im = np.clip(self.image()[:, :, ::-1] * 255 + .5, 0, 255).astype(np.uint8)
        cv2.imwrite(path, im, [cv2.IMWRITE_PNG_COMPRESSION, 9])
