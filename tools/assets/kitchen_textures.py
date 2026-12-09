#!/usr/bin/env python3
"""キッチン（SWEET KITCHEN）の足場に貼る、式から描く写真風の絵（2026-12-09。古いステージの足場の作り直しの第 8 弾。docs/16 6.28）。

Poly Haven には天板に合う絵がない（marble_01 は四角いタイルの目地入り）ので、次の 2 つをここで描く。どちらも 1024 × 1024 の
くり返せる絵（端が反対の端へつながる。FFT で畳み込むので継ぎ目がない）で、色の絵（*_diff_1k.jpg）と法線の絵（OpenGL 形式
*_nor_gl_1k.jpg）を書く。シェーダー Airerage/TerrainRock は色の絵の明暗と凹凸だけを使い、色は台本の色のまま。

- hairline_steel: ステンレスのヘアライン仕上げ（一方向に研磨した細い筋）。筋は絵の横（u）方向。世界の x の向きに並ぶ
  （TerrainRock の三方向の投影は、正面が xy・上の面が xz なので、どちらの面でも筋は x の向き）。
- engineered_stone: 人工大理石（樹脂に石の粉を混ぜた天板）。白い地に細かい粒と、ごく淡い雲のむら。

乱数の種を決めているので、何度描いても同じ絵になる。
使い方: python3 -I tools/assets/kitchen_textures.py 出力のフォルダ（Assets/_Project/Textures/Procedural）
（numpy と Pillow を使う。）
"""
import os
import sys

import numpy as np
from PIL import Image

SIZE = 1024


def periodic_blur(field, sx, sy):
    """くり返しの境目をまたいで、横 sx・縦 sy ピクセルのガウスでぼかす（FFT）。"""
    fy = np.fft.fftfreq(field.shape[0])[:, None]
    fx = np.fft.fftfreq(field.shape[1])[None, :]
    kernel = np.exp(-2.0 * (np.pi ** 2) * ((fx * sx) ** 2 + (fy * sy) ** 2))
    return np.real(np.fft.ifft2(np.fft.fft2(field) * kernel))


def normalize(field):
    field = field - field.mean()
    return field / (np.abs(field).max() + 1e-9)


def normal_map(height, strength):
    """高さから OpenGL 形式の法線の絵（緑が上）を作る。境目はくり返しでつなぐ。"""
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    # 絵の行は上から下へ並ぶので、OpenGL（v は上向き）の傾きは符号を返す。
    n = np.stack([-dx, dy, np.ones_like(height)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return ((n * 0.5 + 0.5) * 255.0).clip(0, 255).astype(np.uint8)


def save(folder, name, color, normal):
    os.makedirs(os.path.join(folder, name), exist_ok=True)
    Image.fromarray(color).save(os.path.join(folder, name, f"{name}_diff_1k.jpg"), quality=92)
    Image.fromarray(normal).save(os.path.join(folder, name, f"{name}_nor_gl_1k.jpg"), quality=95)


def hairline(rng):
    # 筋: 横に長く（数百ピクセル）縦にはほとんどぼかさない雑音を、太さの違う 3 つ重ねる。
    fine = normalize(periodic_blur(rng.standard_normal((SIZE, SIZE)), 180.0, 0.45))
    mid = normalize(periodic_blur(rng.standard_normal((SIZE, SIZE)), 320.0, 1.4))
    broad = normalize(periodic_blur(rng.standard_normal((SIZE, SIZE)), 60.0, 40.0))
    streak = fine * 0.55 + mid * 0.35 + broad * 0.18
    # 細い傷（研磨の目より深い筋）をところどころに。
    scratches = np.zeros((SIZE, SIZE))
    for _ in range(90):
        y = rng.integers(0, SIZE)
        x0 = rng.integers(0, SIZE)
        length = rng.integers(60, 420)
        xs = (x0 + np.arange(length)) % SIZE
        scratches[y, xs] += rng.uniform(0.4, 1.0)
    scratches = periodic_blur(scratches, 1.5, 0.6)
    value = 0.74 + streak * 0.06 - scratches * 0.12
    gray = (value.clip(0, 1) * 255.0).astype(np.uint8)
    color = np.stack([gray, gray, (gray * 1.01).clip(0, 255).astype(np.uint8)], axis=-1)
    return color, normal_map(streak * 0.6 - scratches, 2.2)


def engineered_stone(rng):
    # 淡い雲のむら（大きい）と、細かい粒（明るい粒と灰色の粒と、まれに暗い粒）。
    clouds = normalize(periodic_blur(rng.standard_normal((SIZE, SIZE)), 70.0, 70.0))
    clouds2 = normalize(periodic_blur(rng.standard_normal((SIZE, SIZE)), 18.0, 18.0))
    grain = normalize(periodic_blur(rng.standard_normal((SIZE, SIZE)), 0.8, 0.8))
    value = 0.9 + clouds * 0.025 + clouds2 * 0.012 + grain * 0.02
    flecks = np.zeros((SIZE, SIZE))
    for count, size, depth in ((5200, 0.9, -0.16), (1400, 1.6, -0.24), (260, 2.4, -0.38), (2600, 1.0, 0.05)):
        ys = rng.integers(0, SIZE, count)
        xs = rng.integers(0, SIZE, count)
        layer = np.zeros((SIZE, SIZE))
        np.add.at(layer, (ys, xs), rng.uniform(0.6, 1.0, count))
        layer = periodic_blur(layer, size, size)
        layer /= layer.max() + 1e-9
        flecks += layer * depth
    value = value + flecks
    gray = (value.clip(0, 1) * 255.0)
    color = np.stack([gray * 1.0, gray * 0.995, gray * 0.985], axis=-1).clip(0, 255).astype(np.uint8)
    return color, normal_map(flecks * 0.5 + grain * 0.02, 1.2)


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        sys.exit(2)
    folder = sys.argv[1]
    color, normal = hairline(np.random.default_rng(20261209))
    save(folder, "hairline_steel", color, normal)
    color, normal = engineered_stone(np.random.default_rng(20261210))
    save(folder, "engineered_stone", color, normal)
    for name in ("hairline_steel", "engineered_stone"):
        a = np.asarray(Image.open(os.path.join(folder, name, f"{name}_diff_1k.jpg")).convert("RGB")).astype(np.float64) / 255.0
        lin = np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
        lum = lin @ np.array([0.2126, 0.7152, 0.0722])
        print(f"{name}: 明るさの逆数（TerrainSculpt.Photos.Gain に書く）= {1.0 / lum.mean():.2f}")


if __name__ == "__main__":
    main()
