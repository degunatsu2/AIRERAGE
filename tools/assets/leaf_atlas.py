#!/usr/bin/env python3
"""秋の森の樹冠に貼る、紅葉の葉の房の絵（1024 × 1024、4 つの房。透明の背景）を描く（2026-12-02 の要望: 見た目がポリゴンすぎる）。

葉はイロハモミジのような手のひらの形（7 つの裂片。縁に細かいぎざぎざ、葉脈、柄）。1 枚ずつ色・大きさ・向きを変え、房の中心から外へ
向くように重ねる（後から描く葉ほど明るく、奥の葉は暗い）。房は 2 × 2 に並べる: 左上は赤、右上は橙、左下は黄、右下はまだ緑の葉（本物の紅葉の森は緑も混じる。針葉樹にも使う）。
2 つ目の出力を渡すと、舞い散る葉と地面に散る葉に使う「1 枚ずつの葉」の絵（2 × 2。赤・橙・黄・茶）も描く。
乱数の種を決めているので、何度描いても同じ絵になる。

使い方: python3 -I tools/assets/leaf_atlas.py [--scans 実写の葉のフォルダ] 房の絵.png [1枚ずつの葉の絵.png]
--scans を渡すと、手で描いた葉の代わりに実写の落ち葉（OpenGameArt「50 dry leaf textures」。CC0。*_DIFF.png）を色で 4 つの組
（赤・橙・黄・緑）に分けて房に並べる（2026-12-02 のユーザーの調達。葉の形と模様が本物になる）。
（numpy を使う。読み込みは ImageMagick の convert。PNG は自前で書く: ImageMagick は透明な所の色を黒にしてしまい、遠くで縮小された
葉が黒ずむ。）
"""
import math
import os
import struct
import subprocess
import sys
import zlib

import numpy as np

SIZE = 1024
TILE = SIZE // 2

PALETTES = [
    [(0.70, 0.07, 0.05), (0.82, 0.13, 0.07), (0.58, 0.04, 0.06), (0.90, 0.24, 0.09), (0.76, 0.10, 0.12)],
    [(0.93, 0.42, 0.09), (0.86, 0.30, 0.06), (0.97, 0.55, 0.14), (0.80, 0.22, 0.05), (0.95, 0.48, 0.20)],
    [(0.95, 0.74, 0.16), (0.90, 0.61, 0.10), (0.98, 0.84, 0.28), (0.85, 0.54, 0.09), (0.93, 0.80, 0.36)],
    [(0.22, 0.36, 0.12), (0.30, 0.42, 0.14), (0.40, 0.48, 0.16), (0.18, 0.30, 0.10), (0.50, 0.50, 0.18)],
]

# 1 枚ずつの葉の色（赤・橙・黄・茶）。
SINGLES = [(0.80, 0.12, 0.07), (0.93, 0.42, 0.09), (0.95, 0.74, 0.16), (0.55, 0.30, 0.12)]

# 裂片（真上から右回りの角度〈度〉と長さ）。左右は同じで、下の裂片ほど短い。
LOBES = [(0, 1.0), (38, 0.93), (-38, 0.93), (78, 0.78), (-78, 0.78), (122, 0.46), (-122, 0.46)]


def lobe_radius(theta):
    """角度 theta（ラジアン、真上が 0）の所の葉の縁までの半径（葉の大きさ 1 のとき）。"""
    r = np.full_like(theta, 0.26)
    for angle, length in LOBES:
        a = math.radians(angle)
        d = np.abs((theta - a + math.pi) % (2 * math.pi) - math.pi)
        width = 0.36 + 0.06 * length
        g = np.clip(1.0 - d / width, 0.0, 1.0) ** 0.85
        r = np.maximum(r, 0.26 + (length - 0.26) * g)
    # 縁の細かいぎざぎざ。
    return r * (1.0 + 0.035 * np.sin(theta * 46.0))


def draw_leaf(rgba, cx, cy, size, rot, color, shade, rng):
    """葉 1 枚を描く（中心 cx, cy、大きさ size〈画素〉、向き rot〈ラジアン。0 で上向き〉）。"""
    half = int(size * 1.15) + 2
    x0, x1 = max(0, int(cx - half)), min(SIZE, int(cx + half))
    y0, y1 = max(0, int(cy - half)), min(SIZE, int(cy + half))
    if x0 >= x1 or y0 >= y1:
        return
    ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float64)
    dx = xs + 0.5 - cx
    dy = -(ys + 0.5 - cy)
    # 葉の向きへ回す。
    c, s = math.cos(-rot), math.sin(-rot)
    u = dx * c - dy * s
    v = dx * s + dy * c
    dist = np.hypot(u, v)
    theta = np.arctan2(u, v)
    edge = lobe_radius(theta) * size
    inside = np.clip((edge - dist) + 0.5, 0.0, 1.0)
    # 柄（下へ伸びる細い線）。
    stem = np.clip(1.6 - np.abs(u) * 1.0, 0.0, 1.0) * ((v < 0) & (v > -size * 0.55))
    alpha = np.maximum(inside, stem * 0.95)
    if alpha.max() <= 0:
        return
    # 葉脈: 中心から各裂片の先への細い線を少し暗く。
    vein = np.zeros_like(dist)
    for angle, length in LOBES:
        a = math.radians(angle)
        tx, ty = math.sin(a), math.cos(a)
        along = u * tx + v * ty
        across = np.abs(-u * ty + v * tx)
        on = (along > 0) & (along < size * length * 0.92)
        vein = np.maximum(vein, np.clip(1.2 - across / max(1.0, size * 0.018), 0.0, 1.0) * on)
    # 色: 中心が明るく縁が暗い、葉脈は暗い、少しのむら。
    radial = np.clip(dist / np.maximum(edge, 1e-3), 0.0, 1.0)
    tone = (1.08 - 0.22 * radial) * (1.0 - 0.28 * vein) * shade
    noise = 1.0 + (rng.random(dist.shape) - 0.5) * 0.06
    col = np.empty(dist.shape + (3,))
    for k in range(3):
        col[..., k] = np.clip(color[k] * tone * noise, 0.0, 1.0)
    # 柄は茶色。
    stem_only = (stem > 0) & (inside <= 0)
    col[stem_only] = (0.32, 0.18, 0.08)
    dst = rgba[y0:y1, x0:x1]
    a = alpha[..., None]
    dst[..., :3] = dst[..., :3] * (1 - a) + col * a
    dst[..., 3:] = dst[..., 3:] + (1 - dst[..., 3:]) * a


def draw_twig(rgba, x0, y0, x1, y1, width):
    """房の中の細い小枝（葉の下に、中心から外へ）。"""
    lx, ly = int(min(x0, x1)) - 4, int(min(y0, y1)) - 4
    hx, hy = int(max(x0, x1)) + 4, int(max(y0, y1)) + 4
    ys, xs = np.mgrid[ly:hy, lx:hx].astype(np.float64)
    px, py = xs + 0.5 - x0, ys + 0.5 - y0
    vx, vy = x1 - x0, y1 - y0
    t = np.clip((px * vx + py * vy) / max(1e-6, vx * vx + vy * vy), 0, 1)
    d = np.hypot(px - vx * t, py - vy * t)
    a = np.clip(width * (1.0 - 0.6 * t) - d + 0.5, 0, 1)
    dst = rgba[ly:hy, lx:hx]
    col = np.array([0.24, 0.14, 0.07])
    dst[..., :3] = dst[..., :3] * (1 - a[..., None]) + col * a[..., None]
    dst[..., 3:] = dst[..., 3:] + (1 - dst[..., 3:]) * a[..., None]


def draw_cluster(rgba, ox, oy, palette, rng):
    cx, cy = ox + TILE / 2, oy + TILE / 2
    for _ in range(7):
        ang = rng.uniform(0, 2 * math.pi)
        length = rng.uniform(120, 200)
        draw_twig(rgba, cx, cy, cx + math.cos(ang) * length, cy + math.sin(ang) * length, 3.2)
    count = 46
    for i in range(count):
        # 房の中心ほど密に、外へ向く葉。
        r = TILE * 0.36 * math.sqrt(rng.random()) ** 0.9
        ang = rng.uniform(0, 2 * math.pi)
        px, py = cx + math.cos(ang) * r, cy + math.sin(ang) * r
        size = rng.uniform(52, 86) * (1.0 - 0.25 * r / (TILE * 0.36))
        # 外向き（画像の y は下向きなので、角度の向きを合わせる）にばらつきを足す。
        outward = math.atan2(math.cos(ang), -math.sin(ang)) if r > 8 else rng.uniform(-math.pi, math.pi)
        rot = outward + rng.normal(0, 0.45)
        color = palette[rng.integers(len(palette))]
        jitter = 1.0 + rng.normal(0, 0.05)
        color = tuple(min(1.0, c * jitter) for c in color)
        shade = 0.68 + 0.38 * (i / (count - 1))
        # 葉は房の内側に収める（隣の房へはみ出さない）。
        margin = size * 1.2
        px = min(max(px, ox + margin), ox + TILE - margin)
        py = min(max(py, oy + margin), oy + TILE - margin)
        draw_leaf(rgba, px, py, size, rot, color, shade, rng)


# ---- 実写の葉 ----

def load_scan(path, size):
    """実写の葉の絵を、長い辺が size 画素になるように縮めて読む（RGBA、0〜1。色は透明度を掛けた値）。"""
    raw = subprocess.run(["convert", path, "-resize", f"{size}x{size}", "-background", "none", "-gravity", "center",
                          "-extent", f"{size}x{size}", "-depth", "8", "rgba:-"], capture_output=True, check=True).stdout
    img = np.frombuffer(raw, np.uint8).reshape(size, size, 4).astype(np.float64) / 255.0
    img[..., :3] *= img[..., 3:]
    return img


def classify(img):
    """葉の平均の色から組を決める（0 赤・1 橙・2 黄・3 緑）。"""
    a = img[..., 3]
    if a.sum() < 1:
        return 1
    rgb = img[..., :3].sum(axis=(0, 1)) / a.sum()
    r, g, b = rgb
    if g >= r * 0.86:
        return 3
    if r > g * 1.75:
        return 0
    if g > r * 0.72:
        return 2
    return 1


def paste_scan(rgba, leaf, cx, cy, size, rot, shade):
    """実写の葉 1 枚を、中心 cx, cy・大きさ size 画素・向き rot（0 で葉先が上）で重ねる（後から描く葉が上）。"""
    src = leaf.shape[0]
    half = int(size * 0.75) + 2
    x0, x1 = max(0, int(cx - half)), min(SIZE, int(cx + half))
    y0, y1 = max(0, int(cy - half)), min(SIZE, int(cy + half))
    if x0 >= x1 or y0 >= y1:
        return
    ys, xs = np.mgrid[y0:y1, x0:x1].astype(np.float64)
    dx = xs + 0.5 - cx
    dy = ys + 0.5 - cy
    c, s_ = math.cos(rot), math.sin(rot)
    # 画面の座標を葉の絵の座標へ戻す（逆回転して縮尺を戻す）。
    u = (dx * c + dy * s_) / size * src + src / 2
    v = (-dx * s_ + dy * c) / size * src + src / 2
    inside = (u >= 0) & (u < src - 1) & (v >= 0) & (v < src - 1)
    u = np.clip(u, 0, src - 1.001)
    v = np.clip(v, 0, src - 1.001)
    iu, iv = u.astype(int), v.astype(int)
    fu, fv = (u - iu)[..., None], (v - iv)[..., None]
    sample = (leaf[iv, iu] * (1 - fu) * (1 - fv) + leaf[iv, iu + 1] * fu * (1 - fv)
              + leaf[iv + 1, iu] * (1 - fu) * fv + leaf[iv + 1, iu + 1] * fu * fv)
    sample = sample * inside[..., None]
    a = sample[..., 3:]
    col = sample[..., :3] * shade
    dst = rgba[y0:y1, x0:x1]
    dst[..., :3] = dst[..., :3] * (1 - a) + col
    dst[..., 3:] = dst[..., 3:] + (1 - dst[..., 3:]) * a


def scan_cluster(rgba, ox, oy, leaves, rng):
    cx, cy = ox + TILE / 2, oy + TILE / 2
    for _ in range(7):
        ang = rng.uniform(0, 2 * math.pi)
        length = rng.uniform(120, 200)
        draw_twig(rgba, cx, cy, cx + math.cos(ang) * length, cy + math.sin(ang) * length, 3.2)
    count = 58
    for i in range(count):
        r = TILE * 0.33 * math.sqrt(rng.random()) ** 0.9
        ang = rng.uniform(0, 2 * math.pi)
        px, py = cx + math.cos(ang) * r, cy + math.sin(ang) * r
        size = rng.uniform(118, 170) * (1.0 - 0.22 * r / (TILE * 0.33))
        # 葉先を房の外へ向ける（画像の y は下向き。rot は葉先が上の絵を時計回りに回す角度）。
        outward = math.atan2(math.cos(ang), -math.sin(ang)) if r > 8 else rng.uniform(-math.pi, math.pi)
        rot = outward + rng.normal(0, 0.45)
        shade = 0.62 + 0.42 * (i / (count - 1))
        margin = size * 0.42
        px = min(max(px, ox + margin), ox + TILE - margin)
        py = min(max(py, oy + margin), oy + TILE - margin)
        paste_scan(rgba, leaves[rng.integers(len(leaves))], px, py, size, rot, shade)


def png_bytes(rgba8):
    """RGBA 8 ビットの配列を PNG にする（透明な所の色もそのまま残す）。"""
    height, width, _ = rgba8.shape
    raw = b"".join(b"\x00" + rgba8[y].tobytes() for y in range(height))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)

    header = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def write(rgba, path):
    # 透明な所の色は、その房（2 × 2 の 1 区画）の葉の平均の色にする（縮小したときに縁が黒くにじまない。遠くの葉が黒ずまない）。
    alpha = rgba[..., 3:]
    color = np.where(alpha > 0.002, rgba[..., :3] / np.maximum(alpha, 1e-6), 0.0)
    out = np.empty_like(rgba)
    for ty in range(2):
        for tx in range(2):
            ys, xs = slice(ty * TILE, (ty + 1) * TILE), slice(tx * TILE, (tx + 1) * TILE)
            a = alpha[ys, xs]
            mean = (color[ys, xs] * a).sum(axis=(0, 1)) / max(1e-6, a.sum())
            out[ys, xs, :3] = np.where(a > 0.002, color[ys, xs], mean)
            out[ys, xs, 3:] = a
    out = np.clip(out, 0, 1)
    with open(path, "wb") as f:
        f.write(png_bytes((out * 255 + 0.5).astype(np.uint8)))


def main():
    args = sys.argv[1:]
    scans = None
    if len(args) >= 2 and args[0] == "--scans":
        scans = args[1]
        args = args[2:]
    if len(args) not in (1, 2):
        print(__doc__)
        sys.exit(2)
    rng = np.random.default_rng(20261202)
    rgba = np.zeros((SIZE, SIZE, 4))
    origins = [(0, 0), (TILE, 0), (0, TILE), (TILE, TILE)]
    groups = None
    if scans is not None:
        names = sorted(n for n in os.listdir(scans) if n.endswith("_DIFF.png"))
        if not names:
            raise SystemExit(f"実写の葉の絵（*_DIFF.png）がない: {scans}")
        groups = [[], [], [], []]
        for name in names:
            leaf = load_scan(os.path.join(scans, name), 192)
            groups[classify(leaf)].append(leaf)
        # 組が空なら、となりの組の葉を借りる（赤がなければ橙など）。
        for k in range(4):
            if not groups[k]:
                groups[k] = groups[(k + 1) % 4] or groups[(k + 3) % 4]
        print("組ごとの枚数（赤・橙・黄・緑）:", [len(g) for g in groups])
        for (ox, oy), leaves in zip(origins, groups):
            scan_cluster(rgba, ox, oy, leaves, rng)
    else:
        for (ox, oy), palette in zip(origins, PALETTES):
            draw_cluster(rgba, ox, oy, palette, rng)
    write(rgba, args[0])
    if len(args) == 2:
        singles = np.zeros((SIZE, SIZE, 4))
        for k, ((ox, oy), color) in enumerate(zip(origins, SINGLES)):
            if groups is not None:
                # 赤・橙・黄・茶: 全部の葉から、いちばん赤い葉・橙の葉・いちばん黄色い葉・いちばん暗い葉を選ぶ（重ならないように）。
                every = [l for g in groups for l in g]

                def mean(l):
                    return l[..., :3].sum(axis=(0, 1)) / max(1.0, l[..., 3].sum())

                keys = [lambda m: m[0] - m[1] * 1.2, lambda m: -abs(m[1] / max(m[0], 1e-3) - 0.55) + m[0] * 0.3,
                        lambda m: m[1] / max(m[0], 1e-3) + m[0] - m[2] * 2, lambda m: (-m.sum() if m[0] > m[1] * 1.15 else -99.0)]
                used = getattr(main, "_used", set())
                order = sorted(range(len(every)), key=lambda i: -keys[k](mean(every[i])))
                pick = next(i for i in order if i not in used)
                used.add(pick)
                main._used = used
                paste_scan(singles, every[pick], ox + TILE / 2, oy + TILE / 2, TILE * 0.92, rng.uniform(-0.3, 0.3), 1.0)
            else:
                draw_leaf(singles, ox + TILE / 2, oy + TILE / 2 + 30, TILE * 0.36, rng.uniform(-0.3, 0.3), color, 1.0, rng)
        write(singles, args[1])


if __name__ == "__main__":
    main()
