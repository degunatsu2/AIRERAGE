"""JUGGERNAUT の絵を塗る（bake.py の結果から）。python3 paint.py 作業フォルダ 出力フォルダ

出力（どれも PNG。docs/13 3.37）:
- Juggernaut_Base: RGB = 色。塗装の所は、塗る色に掛ける明るさ（0.5 = そのままの色。リニア）。
- Juggernaut_Paint: R = 主の塗装、G = 副の塗装、B = 印（差し色）、A = プレイヤーの色。色違い（V-14）とプレイヤーの色は、この絵の所だけを塗り替える。
- Juggernaut_Mask: R = 金属、G = くぼみの影、B = 発光、A = なめらかさ。
- Juggernaut_Normal: 細かな凹凸（接空間）。
塗りの順（下から）: 部品ごとの地の色 → 迷彩 → 印と文字 → 色むら → 角の明るみ → 塗装のはがれ → くぼみの汚れ → 雨だれ → 土ぼこり。
"""
import math
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
from paintkit import (blend_normal, fbm, height_to_normal, linear, mix, noise, project, save, smooth, srgb, text_mask)  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
FONTS = os.path.join(ROOT, "Assets/_Project/Resources/Fonts")

# いつもの色（sRGB）。Unity の材質の初めの値と同じ（CharacterPalettes が別の色へ替える）。
PAINT_MAIN = (0.37, 0.47, 0.23)
PAINT_SUB = (0.22, 0.29, 0.155)
PAINT_MARK = (0.94, 0.88, 0.70)
IDENT = (0.25, 0.75, 1.0)

# 材質ごとの (色 sRGB, 金属, なめらかさ, 発光)。塗装の 3 つ（paint・paint_dark・accent）と ident は、色を別の絵で持つ。
MATS = {
    "paint": ((0, 0, 0), 0.0, 0.40, 0), "paint_dark": ((0, 0, 0), 0.0, 0.36, 0), "accent": ((0, 0, 0), 0.0, 0.42, 0),
    "ident": ((0, 0, 0), 0.0, 0.85, 1.0), "ident_cloth": ((0, 0, 0), 0.0, 0.12, 0.10),
    "steel": ((0.36, 0.355, 0.35), 0.85, 0.46, 0), "gunmetal": ((0.17, 0.175, 0.19), 0.75, 0.50, 0), "track": ((0.255, 0.235, 0.215), 0.70, 0.36, 0),
    "rubber": ((0.105, 0.103, 0.105), 0.0, 0.22, 0), "lamp": ((0.98, 0.96, 0.88), 0.0, 0.92, 0.85), "amber": ((1.0, 0.50, 0.05), 0.0, 0.88, 0.55),
    "redlamp": ((0.95, 0.09, 0.05), 0.0, 0.88, 0.75), "optic": ((0.10, 0.05, 0.20), 0.35, 0.95, 0.04), "void": ((0.02, 0.02, 0.02), 0.0, 0.10, 0),
    "exhaust": ((0.33, 0.215, 0.15), 0.55, 0.28, 0), "rope": ((0.45, 0.44, 0.41), 0.60, 0.40, 0), "wood": ((0.60, 0.42, 0.24), 0.0, 0.30, 0),
    "redpaint": ((0.62, 0.11, 0.07), 0.0, 0.45, 0), "leather": ((0.40, 0.24, 0.14), 0.0, 0.38, 0), "canvas": ((0.63, 0.57, 0.42), 0.0, 0.10, 0),
    "brass": ((0.80, 0.62, 0.28), 0.92, 0.62, 0), "interior": ((0.86, 0.83, 0.73), 0.0, 0.42, 0), "screen": ((0.10, 0.85, 0.72), 0.0, 0.90, 0.80),
}


def main(work, out):
    t0 = time.time()
    data = np.load(os.path.join(work, "maps.npz"))
    size = data["mi"].shape[0]
    cover = data["cover"]
    texel = 1.0 / (float(data["scale"]) * size)
    P = data["pos"][cover]
    N = data["nor"][cover]
    ao = data["ao"][cover]
    cav = data["cav"][cover]
    edge = data["edge"][cover]
    mi = data["mi"][cover]
    pid = data["pid"][cover]
    names = [str(n) for n in data["names"]]
    mats = [str(n) for n in data["mats"]]
    base_name = [n.replace("_L", "") for n in names]
    n = len(P)
    rng = np.random.default_rng(8)
    part_shade = rng.uniform(-1, 1, len(names)).astype(np.float32)[pid]

    def of(*wanted):
        return np.isin(pid, [k for k, b in enumerate(base_name) if b in wanted])

    def mat(*wanted):
        return np.isin(mi, [mats.index(w) for w in wanted if w in mats])

    color = np.zeros((n, 3), np.float32)
    metal = np.zeros(n, np.float32)
    gloss = np.zeros(n, np.float32)
    glow = np.zeros(n, np.float32)
    for k, name in enumerate(mats):
        m = mi == k
        c, me, sm, gl = MATS[name]
        color[m] = linear(c)
        metal[m], gloss[m], glow[m] = me, sm, gl
    main_w = mat("paint").astype(np.float32)
    sub_w = mat("paint_dark").astype(np.float32)
    mark_w = mat("accent").astype(np.float32)
    ident_w = mat("ident", "ident_cloth").astype(np.float32)
    painted = (main_w + sub_w + mark_w) > 0
    color[painted | (ident_w > 0)] = 0.5
    height = np.zeros(n, np.float32)

    # ---- 迷彩: 斜めの帯を折れ線で切った、縁のはっきりした大きな形（主の塗装の上に副の色）。
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    side = np.where(y < 0, 0.0, 0.37)
    u = x + side
    saw = 0.055 * np.abs(((z * 5.2 + np.floor(u * 1.7) * 0.31) % 1.0) * 2 - 1)
    band = ((u + 0.62 * z + saw + 0.10 * np.floor(z * 3.1 + 0.4)) * 1.12) % 1.0
    camo = smooth(0.0, 0.012, band - 0.62) * smooth(0.0, 0.012, 0.93 - band)
    camo = np.where(main_w > 0, camo, 0)
    camo[of("Lid", "Cupola", "DeckLid", "SkirtRib")] = 0
    sub_w = np.maximum(sub_w, camo)
    main_w = np.clip(main_w - camo, 0, 1)

    # ---- 印と文字（差し色）
    marks = np.zeros(n, np.float32)
    # プレイヤーの色で塗る線（砲塔の太い帯・司令塔の帯・砲身の輪・正面の板の線・車幅の印。遠くからだれの戦車かが分かるように）。
    owner = mark_w.copy()
    mark_w[:] = 0
    right = N[:, 1] < -0.3
    left = N[:, 1] > 0.3
    # 横から見て読める向きの横の座標（右側はそのまま、左側は裏返す）。
    read_x = np.where(y < 0, x, -x)
    flip = np.where(y < 0, 1.0, -1.0)

    def side_text(where, text, cx, cz, h, font="Orbitron-Black.ttf", spacing=1.0):
        m = text_mask(text, os.path.join(FONTS, font), 256, 0)
        w = h * m.shape[1] / m.shape[0] * spacing
        s = where & (right | left)
        marks[s] = np.maximum(marks[s], project(m, read_x[s] - cx * flip[s], z[s] - cz, w, h))

    side_text(of("Cheek"), "08", 0.066, 1.378, 0.108)
    side_text(of("SidePlate"), "JUGGERNAUT", -0.318, 1.262, 0.026, "Orbitron-Bold.ttf")
    side_text(of("SkirtD"), "J-08", -0.580, 0.765, 0.030, "Orbitron-Bold.ttf")
    # 頬の前の斜めの面: 平行な 2 本の線。
    ch = of("Cheek") & (N[:, 0] > 0.35)
    along = (x - 0.215) / 0.375 + np.abs(z - 1.225) * 0.55
    for target, c, w in ((owner, 0.285, 0.105), (marks, 0.42, 0.020)):
        target[ch] = np.maximum(target[ch], smooth(0, 0.006, w / 2 - np.abs(along[ch] - c)))
    # 司令塔の帯と、ふたの三角の印（ハッチの開く向き）。
    cu = of("Cupola") & (np.abs(z - 1.549) < 0.013)
    owner[cu] = 1
    # 車幅の印（前の泥よけの角・後ろ）と、正面の板の縁の斜線。
    owner[of("Mudguard") & (np.abs(y) > 0.586) & (x > 0.70)] = 1
    wp = of("WinchPlate")
    marks[wp] = 0
    gc = of("GlacisCenter")
    d = np.abs(np.abs(y) - 0.137)
    owner[gc & (d < 0.014)] = 1
    # 印章（丸に砲の印。車体の後ろの板と、砲塔の横の下の面）。
    seal = _seal(512)
    sp = of("SidePlate") & (z < 1.2) & (right | left)
    marks[sp] = np.maximum(marks[sp], project(seal, (x[sp] + 0.300) * flip[sp], (z[sp] - 1.105) * 1.03, 0.150, 0.150))
    rp = of("RearPlate") & (N[:, 0] < -0.8)
    marks[rp] = np.maximum(marks[rp], project(seal, -y[rp], z[rp] - 0.690, 0.120, 0.120))
    # 塗装の上だけ。刷毛とかすれ。
    worn = smooth(0.30, 0.44, fbm(P, 46, 3, 5))
    base_w = np.maximum(main_w + sub_w, mat("accent"))
    owner *= base_w * (0.72 + 0.28 * worn)
    marks *= base_w * (0.55 + 0.45 * worn) * (1 - owner)
    mark_w = np.maximum(mark_w, marks)
    main_w *= 1 - np.maximum(marks, owner)
    sub_w *= 1 - np.maximum(marks, owner)
    paint_w = main_w + sub_w + mark_w + owner

    # ---- 色むら
    big = fbm(P, 2.6, 3, 11) - 0.5
    mid = fbm(P, 14, 3, 23) - 0.5
    fine = noise(P, 420, 31) - 0.5
    up = np.clip(N[:, 2], 0, 1)
    down = np.clip(-N[:, 2], 0, 1)
    tone = 1 + 0.10 * part_shade + 0.34 * big + 0.16 * mid + 0.05 * fine
    tone *= 1 + 0.16 * up - 0.18 * down
    is_paint = paint_w > 0.5
    color[is_paint] *= tone[is_paint, None]
    other = ~is_paint & (glow < 0.3)
    color[other] *= (1 + 0.30 * mid + 0.10 * part_shade + 0.06 * fine)[other, None]
    gloss += 0.10 * mid
    # 日に焼けて、上の面は少し黄色く淡い。
    color[is_paint] = mix(color[is_paint], color[is_paint] * np.array([1.12, 1.06, 0.98], np.float32), up[is_paint])

    # ---- 角
    # 細い物（筋・枠・金具）は、全体が角なので、はがれを控えめに。大きな板の角だけに目立つはがれを置く。
    big_plate = of("Cheek", "SidePlate", "Shell", "Upper", "GlacisTile", "GlacisCenter", "SkirtA", "SkirtB", "SkirtC", "SkirtD", "SkirtPlate", "Mudguard", "Cupola", "Lid", "Mantlet", "BarrelTube",
                   "RearPlate", "Tub", "PanoramaHead", "GunnerSight", "GunnerHood", "SpareBar", "NoseBar")
    wear = np.where(big_plate, 1.0, 0.55).astype(np.float32)
    wear[of("Louver", "GrilleFrame", "RackFloor", "ExhaustShield", "Scope")] = 0.25
    wear[of("GunnerSight", "GunnerHood", "PanoramaHead")] = 0.35
    e = smooth(0.10, 0.55, edge)
    # 司令塔の内側は、肉厚が薄いので全体が角と測られる。はがれを付けない。
    inside = of("Cupola") & (np.hypot(x - -0.15, y) < 0.247)
    e[inside | of("Lining")] = 0
    # 塗装の角は、すれて明るい（遠くからでも形の縁が読めるように）。
    color[is_paint] *= (1 + 0.42 * e[is_paint] * np.where(big_plate, 1, 0.7)[is_paint])[:, None]
    # 塗装のはがれ: 角の近くだけ、雑音でまばらに。縁は下塗りの赤茶、中は鋼。
    chip_noise = fbm(P, 34, 4, 41, 0.6)
    spots = fbm(P, 120, 2, 47)
    amount = e * 0.50 * wear + 0.05 * smooth(0.60, 0.40, z)
    primer = smooth(0.0, 0.05, amount + (chip_noise - 0.5) * 0.9 + (spots - 0.5) * 0.35 - 0.47) * is_paint
    bare = smooth(0.0, 0.05, amount + (chip_noise - 0.5) * 0.9 + (spots - 0.5) * 0.35 - 0.55) * is_paint
    interior = mat("interior")
    primer = np.maximum(primer, interior * smooth(0.0, 0.05, e * 0.6 + (chip_noise - 0.5) * 0.9 - 0.50))
    chip_color = mix(np.broadcast_to(linear((0.30, 0.20, 0.13)), (n, 3)), np.broadcast_to(linear((0.42, 0.41, 0.40)), (n, 3)), bare)
    color = mix(color, chip_color, primer)
    metal = mix(metal, 0.8, bare)
    gloss = mix(gloss, 0.44, primer)
    for w in (main_w, sub_w, mark_w, owner):
        w *= 1 - primer
    height -= primer * 0.00035
    # 鋼と履帯の角は、こすれて光る。
    st = mat("steel", "track", "gunmetal")
    shine = np.where(st, e * (0.5 + 0.5 * chip_noise), 0)
    color = mix(color, np.broadcast_to(linear((0.62, 0.61, 0.60)), (n, 3)), shine * 0.75)
    gloss = np.where(st, gloss + 0.16 * shine, gloss)
    metal = np.where(st, np.clip(metal + 0.2 * shine, 0, 1), metal)

    # ---- 材質ごとの模様
    cv = mat("canvas")
    weave = 0.5 + 0.25 * np.sin(P[cv, 1] * 2200) + 0.25 * np.sin(np.arctan2(P[cv, 2] - 1.448, P[cv, 0] + 0.735) * 170)
    folds = fbm(P[cv], (10, 24, 10), 3, 61) - 0.5
    color[cv] *= (0.82 + 0.20 * weave + 0.9 * folds)[:, None]
    height[cv] += weave * 0.0006 + folds * 0.012
    wd = mat("wood")
    grain = fbm(P[wd], (7, 60, 60), 4, 67)
    ring = 0.5 + 0.5 * np.sin(grain * 40)
    color[wd] *= (0.62 + 0.55 * grain + 0.14 * ring)[:, None]
    height[wd] += grain * 0.0008
    rp_ = mat("rope")
    twist = np.sin((P[rp_, 0] * 1.0) * 2 * math.pi / 0.016 + np.arctan2(P[rp_, 2] - 0.868, P[rp_, 1] + 0.550) * 2)
    color[rp_] *= (0.72 + 0.34 * twist)[:, None]
    height[rp_] += twist * 0.0011
    lt = mat("leather")
    crease = fbm(P[lt], 55, 3, 71)
    color[lt] *= (0.72 + 0.6 * crease)[:, None]
    height[lt] += crease * 0.0012
    ex = mat("exhaust")
    rust = fbm(P[ex], 26, 4, 73)
    heat = smooth(0.80, 0.90, P[ex, 2])
    color[ex] = mix(color[ex], np.broadcast_to(linear((0.46, 0.24, 0.12)), (ex.sum(), 3)), smooth(0.42, 0.62, rust))
    color[ex] = mix(color[ex], np.broadcast_to(linear((0.10, 0.09, 0.10)), (ex.sum(), 3)), heat * 0.8)
    height[ex] += rust * 0.0010
    br = mat("gunmetal") & of("MuzzleBrake")
    soot = smooth(1.28, 1.46, P[br, 0]) * (0.5 + 0.8 * (fbm(P[br], 9, 3, 77) - 0.2))
    color[br] *= (1 - 0.55 * np.clip(soot, 0, 1))[:, None]
    fl = of("Floor")
    tread = np.maximum(np.sin((P[fl, 0] + P[fl, 1]) * 260), np.sin((P[fl, 0] - P[fl, 1]) * 260))
    height[fl] += smooth(0.7, 0.95, tread) * 0.0012
    sc = mat("screen")
    lines = 0.75 + 0.25 * np.sin(P[sc, 2] * 1400)
    color[sc] *= lines[:, None]
    op = mat("optic")
    color[op] = mix(color[op], np.broadcast_to(linear((0.55, 0.20, 0.62)), (op.sum(), 3)), smooth(-0.02, 0.05, (P[op, 2] - 1.60) + 0.4 * P[op, 1] + 0.12) * 0.5)

    # ---- 鋳物・圧延の肌
    cast = of("Mantlet", "Rotor", "Cupola", "BarrelTube", "Sprocket", "Link", "TowLug", "Hitch") | mat("track")
    height[cast] += (fbm(P[cast], 190, 3, 81) - 0.5) * 0.0011
    plate = is_paint & ~cast
    height[plate] += (fbm(P[plate], 300, 2, 83) - 0.5) * 0.00028

    # ---- 板の継ぎ目（溝）と溶接
    groove = np.zeros(n, np.float32)

    def line(where, dist, width=0.0022, depth=0.0014):
        g = smooth(width, width * 0.35, np.abs(dist)) * where
        np.maximum(groove, g, out=groove)
        height[:] -= g * depth

    ck = of("Cheek")
    line(ck & (N[:, 2] > 0.30) & (N[:, 0] > 0.2), (x - 0.215) / 0.375 + np.abs(z - 1.225) * 0.55 - 0.62, 0.006, 0.0014)
    line(ck, x + 0.080)
    line(of("SidePlate"), x + 0.505)
    line(of("SidePlate") & (N[:, 1] * np.sign(y) > 0.4), z - 1.030)
    up_ = of("Upper")
    line(up_ & (N[:, 2] > 0.8), x + 0.425)
    line(up_ & (N[:, 2] > 0.8), x - 0.245)
    line(up_ & (N[:, 0] < -0.5), np.abs(y) - 0.42)
    line(of("BarrelTube"), x - TRUN_X - 0.665, 0.0018, 0.0012)
    color[groove > 0] = mix(color, color * 0.35, groove)[groove > 0]
    weld = up_ & (N[:, 2] > 0.8)
    for d in (np.abs(y) - 0.505,):
        bead = np.exp(-(d / 0.0045) ** 2) * weld
        ripple = 0.6 + 0.4 * np.sin(x * 2 * math.pi / 0.0085)
        height += bead * ripple * 0.0022
        color *= (1 - 0.25 * bead * (1 - ripple))[:, None]

    # ---- くぼみの汚れ・雨だれ・土ぼこり
    grime_c = linear((0.17, 0.145, 0.105))
    pit = smooth(0.12, 0.75, 1 - cav) * (0.55 + 0.9 * (fbm(P, 20, 3, 91) - 0.3))
    dirty = np.clip(pit, 0, 1) * np.where(glow > 0.3, 0, 1) * np.where(ident_w > 0, 0.25, 1)
    amount = np.where(is_paint, 0.62, 0.45) * dirty
    color = mix(color, np.where(is_paint[:, None], grime_c * 1.6, grime_c), amount)
    gloss = mix(gloss, 0.16, amount)
    wall = 1 - np.abs(N[:, 2])
    streak = smooth(0.60, 0.82, fbm(P, (52, 52, 2.2), 3, 97)) * smooth(0.35, 0.9, wall) * is_paint
    streak *= smooth(0.3, 0.55, fbm(P, 3.1, 2, 99))
    color = mix(color, color * 0.62 + grime_c * 0.25, streak * 0.42)
    dust_c = linear((0.60, 0.50, 0.35))
    low = smooth(0.62, 0.05, z)
    dn = fbm(P, 7.5, 4, 103)
    dust = low * smooth(0.28, 0.72, dn + 0.18 * (1 - cav)) * 0.50
    dust += smooth(0.86, 1.0, up) * smooth(0.45, 0.75, dn) * 0.16 * (z > 0.5)
    under = of("Lining", "Footwell", "SeatCushion", "SeatBack", "Floor", "SeatPost", "Stick", "StickGrip", "Pedal", "ScreenGlass", "Screen", "Round")
    dust = np.clip(dust, 0, 1) * np.where(glow > 0.3, 0.15, 1) * np.where(under, 0.12, 1)
    dust_col = np.broadcast_to(dust_c, (n, 3)) * (0.80 + 0.4 * dn)[:, None]
    # 履帯のくり返しの部品は、どこに置かれても同じ絵なので、弱めにそろえる。
    rep = of("Link", "LinkEnd", "LinkPad")
    dust = np.where(rep, 0.30 * smooth(0.35, 0.7, dn + 0.25 * (1 - cav)), dust)
    color = mix(color, dust_col, dust)
    gloss = mix(gloss, 0.08, dust)
    metal = metal * (1 - 0.8 * dust)
    keep = 1 - np.clip(amount * 0.75 + dust, 0, 1)
    main_w, sub_w, mark_w = main_w * keep, sub_w * keep, mark_w * keep
    # 塗装の重みが減った所（汚れ・はがれ）は、そのままの色で出す。色は (1 + 重み) 倍で戻すので、減った分を合わせる。
    paint_w = np.clip(main_w + sub_w + mark_w, 0, 1)
    ident_w = np.maximum(ident_w, owner) * (1 - dust * 0.5)
    # プレイヤーの色の線は、暗いステージでも読めるように、ほんの少し光る。
    glow = np.maximum(glow, owner * 0.10)
    glow *= (0.92 + 0.16 * mid)

    # ---- 書き出し
    def image(values, background):
        im = np.empty((size, size) + values.shape[1:], np.float32)
        im[...] = background
        im[cover] = values
        return im

    tangent = data["tan"].astype(np.float32)
    h = image(height, 0.0)
    sx, sy = height_to_normal(h, texel)
    sx[~cover] = 0
    sy[~cover] = 0
    limit = 1.2
    normal = blend_normal(tangent, np.clip(sx, -limit, limit), np.clip(sy, -limit, limit))
    normal[~cover] = (0, 0, 1)
    occlusion = np.clip(0.12 + 0.88 * smooth(0.0, 0.92, ao) * (0.45 + 0.55 * cav), 0, 1)
    os.makedirs(out, exist_ok=True)
    save(os.path.join(out, "Juggernaut_Base.png"), srgb(image(np.clip(color, 0, 1), 0.2)))
    save(os.path.join(out, "Juggernaut_Paint.png"), image(np.stack([main_w, sub_w, mark_w], -1), 0), image(ident_w, 0))
    save(os.path.join(out, "Juggernaut_Mask.png"), image(np.stack([np.clip(metal, 0, 1), occlusion, np.clip(glow, 0, 1)], -1), (0, 1, 0)), image(np.clip(gloss, 0.02, 0.98), 0.3))
    save(os.path.join(out, "Juggernaut_Normal.png"), normal * 0.5 + 0.5)
    print(f"PAINT {time.time() - t0:.1f}s", flush=True)


TRUN_X = 0.27


def _seal(px):
    """丸の中に、正面から見た砲口と、左右の楔形の装甲を図案にした印（この戦車だけの印）。"""
    from PIL import Image, ImageDraw
    k = 4
    s = px * k
    im = Image.new("L", (s, s), 0)
    d = ImageDraw.Draw(im)

    def p(x, y):
        return (s * (0.5 + x / 2), s * (0.5 - y / 2))
    d.ellipse([p(-0.96, 0.96), p(0.96, -0.96)], fill=255)
    d.ellipse([p(-0.84, 0.84), p(0.84, -0.84)], fill=0)
    for m in (-1, 1):
        d.polygon([p(m * 0.30, 0.42), p(m * 0.74, 0.10), p(m * 0.74, -0.10), p(m * 0.30, -0.42)], fill=255)
    d.ellipse([p(-0.24, 0.24), p(0.24, -0.24)], fill=255)
    d.ellipse([p(-0.12, 0.12), p(0.12, -0.12)], fill=0)
    d.polygon([p(-0.30, 0.62), p(0.30, 0.62), p(0.18, 0.50), p(-0.18, 0.50)], fill=255)
    d.polygon([p(-0.46, -0.56), p(0.46, -0.56), p(0.34, -0.68), p(-0.34, -0.68)], fill=255)
    return np.asarray(im.resize((px, px), Image.LANCZOS), np.float32) / 255


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
