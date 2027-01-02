"""服の絵を描く道具。

Art = ある平面（立ち絵の画素・足の横顔など）に描いた線と形を、表面の点の位置で読む。
Sheet = BaseColor と ShadeColor の 2 枚を、同じ手順で塗る。
Folds = 服のしわ。1 本を「道すじ・幅・影の側」で表す。道すじの側にほどほどの境目があり、反対の側へ広く溶ける、うすい影（docs/26 の 2.7）。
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
            cv2.imwrite(os.path.join(out, f'T_ST_{name}_{k}.png'), im, [cv2.IMWRITE_PNG_COMPRESSION, 3 if FAST else 9])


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


# しわの濃さと幅の、道すじに沿った変わり方: 名前 → (濃さ, 幅)。先を細くとがらせず、濃さを薄くして布へ溶かす（とがらせると切り傷に見える）
KINDS = {
    'leaf': lambda t: (np.maximum(np.sin(np.pi * t), 0) ** 1.1, .60 + .40 * np.sin(np.pi * t)),                                 # 両端が溶ける
    'spike': lambda t: (smoothstep(0, .10, t) * (1 - smoothstep(.30, 1, t)), 1 - .45 * t),                                      # 縫い目から出て、先が溶ける
    'drop': lambda t: (smoothstep(0, .22, t) * (1 - smoothstep(.45, 1, t)), .70 + .30 * np.sin(np.pi * np.clip(t * 1.4, 0, 1))),   # しずく: 上寄りがいちばん濃い
}


class Folds:
    def __init__(self, shape):
        self.soft, self.dark, self.lite = (np.zeros(shape, np.float32) for _ in range(3))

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

    def fold(self, X, Y, ok, pts, w, kind='leaf', side=1, k=1.0, lite=.6, edge=.0016):
        """しわ 1 本。w = 影が消えるまでの幅、side = 影が付く側（道すじの進む向きに対して 1 = 左、-1 = 右）、edge = 道すじの側の境目のぼけ。"""
        ys, xs, t, d = self._near(X, Y, ok, pts, w * 1.3 + .004)
        if not len(ys):
            return
        e = d * side
        f, g = KINDS[kind](t)
        W = w * g
        aa = edge + .10 * W * (1 - f)                                  # 端へ行くほど境目もぼける
        dark = smoothstep(-aa, aa, e) * np.clip(1 - e / W, 0, 1) ** 1.35 * f
        ridge = smoothstep(aa, -aa, e) * np.clip(1 + e / (1.1 * W), 0, 1) ** 1.6 * f
        for a, x in ((self.dark, k * dark), (self.lite, k * lite * ridge)):
            a[ys, xs] = 1 - (1 - a[ys, xs]) * (1 - np.clip(x, 0, 1))

    def shade(self, m):
        """広くやわらかい影（0〜1）を重ねる。"""
        self.soft = 1 - (1 - self.soft) * (1 - np.clip(m, 0, 1).astype(np.float32))

    def paint(self, s, mid, dark, deep, lite):
        """地の色の上に重ねる。色はどれも (光, 影)。deep は、影の濃い所だけにうすく乗る。"""
        s.put(self.soft, *mid, alpha=.90)
        s.put(self.lite * (1 - self.dark), *lite, alpha=.50)
        s.put(self.dark, *dark, alpha=.95)
        s.put(smoothstep(.55, 1.0, self.dark), *deep, alpha=.55)


def run(table):
    """描く絵の表（名前 → (関数, 大きさ)）を、引数の名前だけ描く。python paint_xxx.py <出力フォルダ> [名前…]"""
    import sys
    import time
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for k in sys.argv[2:] or list(table):
        t0 = time.time()
        f, n = table[k]
        f(out, n // 2 if FAST and n > 1024 else n)
        print(k, round(time.time() - t0, 1), flush=True)
