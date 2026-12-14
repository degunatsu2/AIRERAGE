"""アイテムの 3D モデルの共通の材質と形の道具（tools/items。docs/20 10 章）。"""
import math
import os

from itemlib import Mat

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
FONTS = os.path.join(ROOT, "Assets", "_Project", "Resources", "Fonts")
ORBITRON = os.path.join(FONTS, "Orbitron-Black.ttf")
MPLUS = os.path.join(FONTS, "MPLUS1-ExtraBold.ttf")

# よく使う材質。
GOLD = Mat((1.0, 0.78, 0.3), metal=1.0, smooth=0.82)
GOLD_DARK = Mat((0.78, 0.55, 0.16), metal=1.0, smooth=0.7)
SILVER = Mat((0.86, 0.88, 0.92), metal=1.0, smooth=0.78)
STEEL = Mat((0.62, 0.65, 0.7), metal=1.0, smooth=0.6)
IRON = Mat((0.32, 0.33, 0.36), metal=0.9, smooth=0.42)
DARK = Mat((0.09, 0.1, 0.14), metal=0.3, smooth=0.55)
BLACK = Mat((0.04, 0.04, 0.05), metal=0.0, smooth=0.35)
WHITE = Mat((0.95, 0.95, 0.96), smooth=0.45)
WOOD = Mat((0.55, 0.33, 0.17), smooth=0.4)
WOOD_DARK = Mat((0.33, 0.19, 0.1), smooth=0.35)
RUBBER = Mat((0.12, 0.12, 0.13), smooth=0.25)


def arc_points(cx, cz, r, a0, a1, n, y=0.0):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), y, cz + r * math.sin(math.radians(a0 + (a1 - a0) * i / n)))
            for i in range(n + 1)]


def rounded_rect(w, h, r, n=6):
    """XZ の面の角の丸い四角（真ん中が原点）。"""
    pts = []
    for cx, cz, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + r * math.cos(a), cz + r * math.sin(a)))
    return pts


def circle2d(r, n=32, cx=0.0, cz=0.0):
    return [(cx + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n)) for i in range(n)]
