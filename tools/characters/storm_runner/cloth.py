"""服の絵を描く道具。

Art = ある平面（立ち絵の画素・足の横顔など）に描いた線と形を、表面の点の位置で読む。
Sheet = BaseColor と ShadeColor の 2 枚を、同じ手順で塗る。
Folds = 服のしわ。1 本を「道すじ・幅・影の側」で表す。道すじの側はくっきり、反対の側はぼかす（HoYoverse のモデルの服の塗り方。docs/26 の 2.6）。
"""
import os
import cv2
import numpy as np
from srkit import spline, smoothstep

FAST = bool(os.environ.get('SR_FAST'))
OFF = 3.5                                           # 上着の中心と、立ち絵の中心（630.5）の差


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


class Art:
    """ある平面（立ち絵の画素・足の横顔など）に描いた線と形を、表面の点の位置で読む。"""

    def __init__(self, x0, y0, x1, y1, scale):
        self.o, self.s = np.array([x0, y0], float), scale
        self.w, self.h = int((x1 - x0) * scale), int((y1 - y0) * scale)

    def _q(self, p):
        return np.round((np.asarray(p, float) - self.o) * self.s * 16).astype(np.int32)

    def blank(self):
        return np.zeros((self.h, self.w), np.uint8)

    def lines(self, ls, width, smooth=True):
        m = self.blank()
        for l in ls:
            l = np.asarray(l, float)
            if smooth and len(l) > 2:
                l = spline(l, 14 * len(l))
            cv2.polylines(m, [self._q(l)], False, 255, max(1, int(round(width * self.s))), cv2.LINE_AA, 4)
        return m

    def polys(self, ps, smooth=False):
        m = self.blank()
        for q in ps:
            q = np.asarray(q, float)
            if smooth:
                q = spline(q, 16 * len(q), closed=True)
            cv2.fillPoly(m, [self._q(q)], 255, cv2.LINE_AA, 4)
        return m

    def blur(self, m, w):
        """ふちを w 画素の幅でぼかす。"""
        return cv2.GaussianBlur(m, (0, 0), w * self.s / 2)

    def read(self, m, x, y):
        a = ((x - self.o[0]) * self.s).astype(np.float32)
        b = ((y - self.o[1]) * self.s).astype(np.float32)
        # 読む間隔が絵の細かさより広いと、ふちが階段になる。間隔に合わせて先にぼかす
        k = (a > 0) & (a < self.w) & (b > 0) & (b < self.h)
        k = k[:, 1:] & k[:, :-1]
        step = np.median(np.hypot(np.diff(a, axis=1), np.diff(b, axis=1))[k]) if k.any() else 0
        m = m.astype(np.float32)
        if step > 1:
            m = cv2.GaussianBlur(m, (0, 0), float(min(step, 12)) * .5)
        return cv2.remap(m / 255, a, b, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)


class Sheet:
    """BaseColor と ShadeColor を同じ手順で塗る。"""

    def __init__(self, size, base, shade):
        self.a = [np.empty((size, size, 3), np.float32) for _ in range(2)]
        self.a[0][:], self.a[1][:] = rgb(base), rgb(shade)
        self.size = size

    def put(self, m, base, shade=None, alpha=1.0):
        m = np.clip(m * alpha, 0, 1).astype(np.float32)[..., None]
        for i, c in enumerate((base, shade or base)):
            c = rgb(c) if isinstance(c, str) else c
            self.a[i] = self.a[i] * (1 - m) + c * m

    def mul(self, m, base, shade=None):
        """乗算（1 = そのまま）。"""
        for i, c in enumerate((base, shade or base)):
            c = rgb(c)
            self.a[i] *= 1 - np.clip(m, 0, 1)[..., None] * (1 - c)

    def save(self, out, name):
        for i, k in enumerate(('BaseColor', 'ShadeColor')):
            im = np.clip(self.a[i][:, :, ::-1] * 255 + .5, 0, 255).astype(np.uint8)
            cv2.imwrite(os.path.join(out, f'T_SR_{name}_{k}.png'), im, [cv2.IMWRITE_PNG_COMPRESSION, 3 if FAST else 9])


def texel(d):
    """隣の画素との差（大きい方）。ふちを 1 画素でなめらかにする幅を、絵の引き伸ばし方に合わせる。"""
    g = []
    for ax in (0, 1):
        e = np.abs(np.diff(d, axis=ax))
        z = np.zeros_like(np.take(d, [0], axis=ax))
        g.append(np.maximum(np.concatenate([e, z], ax), np.concatenate([z, e], ax)))
    return np.hypot(*g)


def band(d, lo, hi, dens=None):
    """距離 d が lo〜hi の帯（ふちは 1 画素でなめらかに）。dens = 1 m あたりの画素。渡さなければ d の変わり方から求める。"""
    k = 1 / np.clip(texel(d), 1e-5, .003) if dens is None else dens
    return np.clip(.5 + (d - lo) * k, 0, 1) * np.clip(.5 + (hi - d) * k, 0, 1)


def mirror(ls, c=630.5):
    return [[(2 * c - x, y) for x, y in l] for l in ls]


KINDS = {
    'leaf': lambda t: np.maximum(np.sin(np.pi * t), 0) ** .85,                                     # 両端が細い
    'spike': lambda t: np.maximum(1 - t, 0) ** .85,                                               # 付け根が広く、先がとがる
    'drop': lambda t: np.where(t < .16, np.sqrt(np.clip(t / .16, 0, 1)), 1 - .92 * smoothstep(.16, 1, t)),   # しずく: 頭が丸く、尾が細い
}


class Folds:
    def __init__(self, shape):
        self.soft, self.dark, self.deep, self.lite, self.line = (np.zeros(shape, np.float32) for _ in range(5))

    def _near(self, X, Y, ok, pts, pad):
        """道すじの近くの画素と、そこでの進み t・向き付きの距離 d（道すじの左が正）。"""
        c = spline(np.asarray(pts, float), 40) if len(pts) > 2 else np.linspace(pts[0], pts[1], 24)
        lo, hi = c.min(0) - pad, c.max(0) + pad
        ys, xs = np.nonzero(ok & (X > lo[0]) & (X < hi[0]) & (Y > lo[1]) & (Y < hi[1]))
        q = np.stack([X[ys, xs], Y[ys, xs]], 1).astype(np.float32)
        a, b = c[:-1].astype(np.float32), c[1:].astype(np.float32)
        s = np.r_[0, np.cumsum(np.linalg.norm(b - a, axis=1))].astype(np.float32)
        best, t, d = np.full(len(q), 1e9, np.float32), np.zeros(len(q), np.float32), np.zeros(len(q), np.float32)
        for i in range(len(a)):
            e = b[i] - a[i]
            L2 = float(e @ e)
            u = np.clip(((q - a[i]) @ e) / max(L2, 1e-12), 0, 1)
            r = q - a[i] - u[:, None] * e
            g = np.einsum('ij,ij->i', r, r)
            k = g < best
            best[k] = g[k]
            t[k] = np.clip((s[i] + u[k] * (s[i + 1] - s[i])) / s[-1], 0, 1)
            d[k] = np.sqrt(g[k]) * np.sign(e[0] * r[k, 1] - e[1] * r[k, 0])
        return ys, xs, t, d

    def fold(self, X, Y, ok, pts, w, kind='leaf', side=1, k=1.0, soft=.72, line=.55, lite=.5, aa=.0005, lw=.00075):
        """しわ 1 本。w = いちばん広い所の影の幅、side = 影が付く側（道すじの進む向きに対して 1 = 左、-1 = 右）。"""
        ys, xs, t, d = self._near(X, Y, ok, pts, w * 1.7 + .003)
        if not len(ys):
            return
        e = d * side
        W = np.maximum(w * KINDS[kind](t), 1e-5)
        body = smoothstep(-aa, aa, e) * (1 - smoothstep(W * (1 - soft), W, e))
        core = smoothstep(-aa, aa, e) * (1 - smoothstep(0, W * .42, e)) * smoothstep(.0012, .0050, W)
        lw_ = lw * np.clip(W / (w * .5), 0, 1)
        vale = line * (1 - smoothstep(lw_ * .5, lw_ + .0004, np.abs(e))) * (lw_ > lw * .12)
        ridge = smoothstep(0, -.35 * W, e) * (1 - smoothstep(.35 * W, 1.25 * W, -e))
        for a, x in ((self.dark, k * body), (self.deep, k * .8 * core), (self.line, vale), (self.lite, lite * ridge)):
            a[ys, xs] = np.maximum(a[ys, xs], x)

    def shade(self, m):
        """広くやわらかい影（0〜1）を重ねる。"""
        self.soft = 1 - (1 - self.soft) * (1 - np.clip(m, 0, 1).astype(np.float32))

    def paint(self, s, mid, dark, deep, lite, line=None):
        """地の色の上に重ねる。色はどれも (光, 影)。"""
        s.put(self.soft, *mid, alpha=.92)
        s.put(self.lite * (1 - self.dark), *lite, alpha=.50)
        s.put(self.dark, *dark, alpha=.92)
        s.put(self.deep, *deep, alpha=.80)
        if line:
            s.put(self.line, *line, alpha=.85)
