"""毛の粒の絵（毛の層 = シェルで、どの高さまで毛があるか）: python strand.py 出力.png

64×64 本の毛（1 本ずつ場所・太さ・長さが違う）。赤 = 毛の高さ（層の高さがこの値より高い所は透ける）、緑 = 1 本ごとの明るさ。端でつながる。
"""
import sys

import numpy as np
from PIL import Image

CELLS, SIZE = 64, 512

if __name__ == "__main__":
    rng = np.random.default_rng(9)
    px = SIZE // CELLS
    jitter = rng.uniform(0.15, 0.85, (CELLS, CELLS, 2))
    tall = rng.uniform(0.0, 1.0, (CELLS, CELLS)) ** 0.7 * 0.62 + 0.38
    wide = rng.uniform(0.62, 0.95, (CELLS, CELLS))
    tone = rng.uniform(0.0, 1.0, (CELLS, CELLS))
    y, x = np.meshgrid((np.arange(SIZE) + 0.5) / px, (np.arange(SIZE) + 0.5) / px, indexing="ij")
    height, shade = np.zeros((SIZE, SIZE)), np.zeros((SIZE, SIZE))
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            cy, cx = np.floor(y).astype(int) + dy, np.floor(x).astype(int) + dx
            i, j = cy % CELLS, cx % CELLS
            d = np.hypot(y - cy - jitter[i, j, 0], x - cx - jitter[i, j, 1]) / wide[i, j]
            h = tall[i, j] * np.clip(1 - d ** 1.6, 0, 1)
            shade = np.where(h > height, tone[i, j], shade)
            height = np.maximum(height, h)
    img = np.stack([height, shade, np.zeros_like(height)], -1)
    Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)).save(sys.argv[1], optimize=True)
    print("STRAND", sys.argv[1], "平均の高さ", round(float(height.mean()), 3))
