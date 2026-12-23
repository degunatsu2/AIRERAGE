"""塗った絵（大きい版）から、配る版（2048）と Unity の版を作る。
python3 pack.py 絵のフォルダ 出力フォルダ [大きさ]

- GLB・FBX 用: SH_BaseColor・SH_ORM・SH_Normal・SH_Glow（元と同じ並び）。
- Unity 用（シェーダー Airerage/CharacterLit）: StockHolder_Base（共鳴の色で染める所は半分の明るさ）、StockHolder_Paint（R = 共鳴の色で染める所）、
  StockHolder_Mask（R 金属・G 影・B 光・A なめらかさ）、StockHolder_Normal。
"""
import os
import sys

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None


def linear(v):
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


def srgb(v):
    return np.where(v <= 0.0031308, v * 12.92, 1.055 * np.clip(v, 0.0031308, 1) ** (1 / 2.4) - 0.055)


def main(source, out, size=2048):
    os.makedirs(out, exist_ok=True)

    def load(name):
        im = np.asarray(Image.open(os.path.join(source, name + ".png")).convert("RGB"), np.float32) / 255
        if name == "SH_BaseColor":
            im = linear(im)
        k = im.shape[0] // size
        return im.reshape(size, k, size, k, 3).mean((1, 3)) if k > 1 else im

    def save(name, v):
        mode = "RGBA" if v.shape[-1] == 4 else "RGB"
        Image.fromarray(np.round(np.clip(v, 0, 1) * 255).astype(np.uint8), mode).save(os.path.join(out, name + ".png"), optimize=True)
    base, orm, normal, glow = (load(n) for n in ("SH_BaseColor", "SH_ORM", "SH_Normal", "SH_Glow"))
    n = normal * 2 - 1
    normal = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6) * 0.5 + 0.5
    for name, v in (("SH_BaseColor", srgb(base)), ("SH_ORM", orm), ("SH_Normal", normal), ("SH_Glow", glow)):
        save(name, v)
    # 光る所 = 共鳴の色で染める所。
    tint = np.clip(glow[..., :1] / 0.04, 0, 1)
    save("StockHolder_Base", srgb(base * (1 - 0.5 * tint)))
    save("StockHolder_Paint", np.concatenate([tint, np.zeros_like(tint), np.zeros_like(tint), np.zeros_like(tint)], -1))
    save("StockHolder_Mask", np.concatenate([orm[..., 2:3], orm[..., :1], glow[..., :1], 1 - orm[..., 1:2]], -1))
    save("StockHolder_Normal", normal)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 2048)
