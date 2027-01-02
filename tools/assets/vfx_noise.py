#!/usr/bin/env python3
"""エフェクト（docs/28）で使う、くり返せる雑音の絵を作る。

    python3 tools/assets/vfx_noise.py Assets/_Project/Resources/Vfx/VfxNoise.png

横（u）が流れの向き。4 つの絵を R・G・B・A に入れる:
  R 筆の跡: 先が鋭く、尾が長く細くなる線を、太さと長さを変えて重ねた絵（風の筋。はっきりした形になる）
  G 流れのむら: 横に引き伸ばした、なめらかな雑音（筋の間の濃淡）
  B 細い線: まばらな細い線（速さを示す白い線）
  A ちぎれ: どの向きにも同じ、少し粗い雑音（消えるときのちぎれ方）
"""
import sys

import numpy as np
from PIL import Image

N = 512


def value_noise(rng, cells_u, cells_v):
    """端がつながる値の雑音（0〜1）。"""
    grid = rng.random((cells_v, cells_u))
    u = np.arange(N) / N * cells_u
    v = np.arange(N) / N * cells_v
    iu, iv = u.astype(int), v.astype(int)
    fu, fv = u - iu, v - iv
    fu = fu * fu * fu * (fu * (fu * 6 - 15) + 10)
    fv = (fv * fv * fv * (fv * (fv * 6 - 15) + 10))[:, None]
    a = grid[iv % cells_v][:, iu % cells_u]
    b = grid[iv % cells_v][:, (iu + 1) % cells_u]
    c = grid[(iv + 1) % cells_v][:, iu % cells_u]
    d = grid[(iv + 1) % cells_v][:, (iu + 1) % cells_u]
    return (a * (1 - fu) + b * fu) * (1 - fv) + (c * (1 - fu) + d * fu) * fv


def layered(rng, cells_u, cells_v, octaves):
    total = np.zeros((N, N))
    weight = 0.0
    for o in range(octaves):
        w = 0.55 ** o
        total += value_noise(rng, cells_u << o, cells_v << o) * w
        weight += w
    total /= weight
    return stretch(total)


def stretch(image):
    low, high = np.percentile(image, [1, 99])
    return np.clip((image - low) / (high - low), 0, 1)


def strokes(rng, count, width, length, bend):
    """先（u の大きい側）が鋭く、尾が細くなる線を重ねる。端はつながる。"""
    image = np.zeros((N, N))
    u = np.arange(N) / N
    v = (np.arange(N) / N)[:, None]
    for _ in range(count):
        head = rng.random()
        size = rng.uniform(*length)
        half = rng.uniform(*width)
        along = (head - u) % 1.0 / size                     # 先が 0、尾が 1
        inside = along < 1.0
        taper = np.minimum(along * 5.0, 1.0) ** 0.7 * np.clip(1.0 - along, 0, 1) ** 0.8
        phase = rng.random()
        centre = rng.random() + bend * np.sin(2 * np.pi * (u + phase))
        across = np.abs((v - centre + 0.5) % 1.0 - 0.5)
        shape = np.clip(1.0 - across / np.maximum(half * taper, 1e-6), 0, 1) ** 0.6
        image = np.maximum(image, np.where(inside, shape, 0) * rng.uniform(0.55, 1.0) * np.clip(taper * 1.6, 0, 1))
    return image


def main():
    out = sys.argv[1]
    rng = np.random.default_rng(20261225)
    brush = strokes(rng, 95, (0.010, 0.036), (0.22, 0.75), 0.012)
    flow = layered(rng, 3, 14, 4)
    fine = strokes(rng, 26, (0.0035, 0.007), (0.30, 0.85), 0.008)
    torn = layered(rng, 7, 7, 4)
    image = np.stack([brush, flow, fine, torn], axis=-1)
    Image.fromarray((image * 255 + 0.5).astype(np.uint8), "RGBA").save(out, optimize=True)


if __name__ == "__main__":
    main()
