"""絵を塗る道具（numpy だけ）。模様は点の位置（m）から作るので、部品の継ぎ目でも途切れない。"""
import numpy as np


def _hash(x, y, z, seed):
    h = (x.astype(np.uint32) * np.uint32(374761393) + y.astype(np.uint32) * np.uint32(668265263) + z.astype(np.uint32) * np.uint32(2147483647) + np.uint32((seed * 1274126177) & 0xFFFFFFFF))
    h = (h ^ (h >> np.uint32(13))) * np.uint32(1274126177)
    h = (h ^ (h >> np.uint32(16))) * np.uint32(2246822519)
    return ((h ^ (h >> np.uint32(15))) & np.uint32(0xFFFFFF)).astype(np.float32) / np.float32(0xFFFFFF)


def noise(p, freq, seed=0):
    """なめらかな 3D の雑音（0〜1）。freq は 1m あたりの山の数（数か、軸ごとの 3 つ）。"""
    q = p * np.asarray(freq, np.float32) + 137.0
    i = np.floor(q).astype(np.int32)
    f = q - i
    f = f * f * f * (f * (f * 6 - 15) + 10)
    out = 0
    for dx in (0, 1):
        wx = f[..., 0] if dx else 1 - f[..., 0]
        for dy in (0, 1):
            wy = f[..., 1] if dy else 1 - f[..., 1]
            for dz in (0, 1):
                wz = f[..., 2] if dz else 1 - f[..., 2]
                out = out + _hash(i[..., 0] + dx, i[..., 1] + dy, i[..., 2] + dz, seed) * wx * wy * wz
    return out


def fbm(p, freq, octaves=4, seed=0, gain=0.5):
    out, amp, total = 0, 1.0, 0.0
    freq = np.asarray(freq, np.float32)
    for k in range(octaves):
        out = out + noise(p, freq * (2.03 ** k), seed + k * 17) * amp
        total += amp
        amp *= gain
    return out / total


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    """a と b を t で混ぜる。色（n×3）なら、点ごとの t（n）を色の軸へ広げる。"""
    if np.ndim(t) == 1 and max(np.ndim(a), np.ndim(b)) == 2:
        t = t[..., None]
    return a + (b - a) * t


def srgb(linear):
    linear = np.clip(linear, 0, 1)
    return np.where(linear <= 0.0031308, linear * 12.92, 1.055 * np.power(linear, 1 / 2.4) - 0.055)


def linear(c):
    c = np.asarray(c, np.float32)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def height_to_normal(h, meters_per_texel):
    """高さ（m）の絵から、接空間の傾き。行は下から上。"""
    dx = np.zeros_like(h)
    dy = np.zeros_like(h)
    dx[:, 1:-1] = (h[:, 2:] - h[:, :-2]) / 2
    dy[1:-1, :] = (h[2:, :] - h[:-2, :]) / 2
    return -dx / meters_per_texel, -dy / meters_per_texel


def blend_normal(base, sx, sy):
    """焼いた法線 base に、細かな傾きを重ねる（whiteout）。"""
    n = np.stack([base[..., 0] + sx, base[..., 1] + sy, np.clip(base[..., 2], 0.05, 1)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def save(path, rgb, alpha=None):
    from PIL import Image
    a = np.clip(rgb * 255 + 0.5, 0, 255).astype(np.uint8)
    if alpha is not None:
        a = np.concatenate([a, np.clip(alpha * 255 + 0.5, 0, 255).astype(np.uint8)[..., None]], -1)
    Image.fromarray(a[::-1]).save(path, optimize=True)


def text_mask(text, font_path, height_px, pad=8):
    """文字を白で描いた絵（0〜1）。"""
    from PIL import Image, ImageDraw, ImageFont
    font = ImageFont.truetype(font_path, height_px)
    box = font.getbbox(text)
    w, h = box[2] - box[0] + pad * 2, box[3] - box[1] + pad * 2
    im = Image.new("L", (w, h), 0)
    ImageDraw.Draw(im).text((pad - box[0], pad - box[1]), text, fill=255, font=font)
    return np.asarray(im, np.float32) / 255


def project(mask, u, v, width, height):
    """u・v（m。絵の真ん中が 0）の所の mask の値（外は 0）。width × height は貼る大きさ（m）。"""
    h, w = mask.shape
    x = (u / width + 0.5) * (w - 1)
    y = (0.5 - v / height) * (h - 1)
    inside = (x >= 0) & (x <= w - 1.001) & (y >= 0) & (y <= h - 1.001)
    x = np.clip(x, 0, w - 1.001)
    y = np.clip(y, 0, h - 1.001)
    x0, y0 = x.astype(np.int32), y.astype(np.int32)
    fx, fy = x - x0, y - y0
    out = (mask[y0, x0] * (1 - fx) + mask[y0, x0 + 1] * fx) * (1 - fy) + (mask[y0 + 1, x0] * (1 - fx) + mask[y0 + 1, x0 + 1] * fx) * fy
    return np.where(inside, out, 0)
