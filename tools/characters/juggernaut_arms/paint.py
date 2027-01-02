"""JUGGERNAUT の砲弾・地雷・ヘリコプターの絵を塗る（bake.py の結果から）。python3 paint.py 作業フォルダ 出力フォルダ

出力は戦車と同じ 4 枚（JuggernautArms_Base・Paint・Mask・Normal。意味は juggernaut/paint.py）。塗装・印・プレイヤーの色は、別の絵に重みで
持つので、色違いとプレイヤーの色に合わせて塗り替えられる。
"""
import math
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
from paintkit import (blend_normal, fbm, height_to_normal, linear, mix, noise, project, save, smooth, srgb, text_mask)  # noqa: E402

FONTS = os.path.join(HERE, "..", "..", "..", "Assets/_Project/Resources/Fonts")
# design.py の PLACE と同じ（Blender を使わずに読むため、ここにも書く）。
SHELL, FLAK, MINE = (0.0, -6.0), (2.0, -6.0), (4.0, -6.0)
FRONT_HUB, REAR_HUB = (1.78, 3.13), (-1.86, 3.60)

# (色 sRGB, 金属, なめらかさ, 発光)。paint・paint_dark・accent・ident は、色を別の絵で持つ。
MATS = {
    "paint": ((0, 0, 0), 0.0, 0.36, 0), "paint_dark": ((0, 0, 0), 0.0, 0.33, 0), "accent": ((0, 0, 0), 0.0, 0.46, 0), "ident": ((0, 0, 0), 0.0, 0.85, 0.9),
    "steel": ((0.47, 0.465, 0.46), 0.85, 0.52, 0), "gunmetal": ((0.20, 0.205, 0.22), 0.70, 0.48, 0), "rubber": ((0.115, 0.113, 0.115), 0.0, 0.24, 0),
    "lamp": ((0.98, 0.96, 0.88), 0.0, 0.92, 0.8), "redlamp": ((1.0, 0.10, 0.06), 0.0, 0.90, 1.0), "greenlamp": ((0.15, 0.95, 0.42), 0.0, 0.90, 0.9),
    "deadlamp": ((0.36, 0.035, 0.03), 0.0, 0.94, 0), "optic": ((0.12, 0.06, 0.26), 0.35, 0.95, 0.04), "void": ((0.035, 0.035, 0.037), 0.0, 0.12, 0),
    "exhaust": ((0.46, 0.36, 0.28), 0.75, 0.46, 0), "redpaint": ((0.74, 0.10, 0.07), 0.0, 0.52, 0), "brass": ((0.84, 0.66, 0.32), 0.95, 0.64, 0),
    "screen": ((0.10, 0.90, 0.60), 0.0, 0.90, 1.0), "copper": ((0.80, 0.44, 0.27), 0.95, 0.62, 0), "shellsteel": ((0.215, 0.235, 0.215), 0.35, 0.50, 0),
    "tracer": ((1.0, 0.62, 0.22), 0.0, 0.40, 1.0), "glass": ((0.10, 0.17, 0.21), 0.10, 0.96, 0), "screenmesh": ((0.30, 0.295, 0.29), 0.75, 0.42, 0),
    "amberpaint": ((0.93, 0.50, 0.08), 0.0, 0.48, 0), "hazard": ((0.95, 0.74, 0.12), 0.0, 0.44, 0), "webbing": ((0.66, 0.58, 0.36), 0.0, 0.10, 0), "blade": ((0.185, 0.195, 0.185), 0.0, 0.34, 0),
}


def main(work, out):
    t0 = time.time()
    data = np.load(os.path.join(work, "maps.npz"))
    size = data["mi"].shape[0]
    cover = data["cover"]
    texel = 1.0 / (float(data["scale"]) * size)
    P, N = data["pos"][cover], data["nor"][cover]
    ao, cav, edge, mi, pid = (data[k][cover] for k in ("ao", "cav", "edge", "mi", "pid"))
    names = [str(v) for v in data["names"]]
    mats = [str(v) for v in data["mats"]]
    n = len(P)
    rng = np.random.default_rng(12)
    part_shade = rng.uniform(-1, 1, len(names)).astype(np.float32)[pid]
    starts = {}

    def of(*wanted):
        """名前がこれで始まる部品。"""
        if wanted not in starts:
            starts[wanted] = np.isin(pid, [k for k, b in enumerate(names) if b.startswith(wanted)])
        return starts[wanted]

    def mat(*wanted):
        return np.isin(mi, [mats.index(w) for w in wanted if w in mats])

    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    shell, flak, mine = of("Shell"), of("Flak", "Fuze"), of("Mine", "Leg")
    shell &= ~of("Shield")
    small = shell | flak | mine
    air = ~small
    # 砲弾・地雷は、自分の原点からの位置（軸の方向・半径・角度）も使う。
    Q = P.copy()
    for w, (px, py) in ((shell, SHELL), (flak, FLAK), (mine, MINE)):
        Q[w, 0] -= px
        Q[w, 1] -= py
    round_r = np.where(mine, np.hypot(Q[:, 0], Q[:, 1]), np.hypot(Q[:, 1], Q[:, 2]))
    turn = np.where(mine, np.arctan2(Q[:, 1], Q[:, 0]), np.arctan2(Q[:, 2], -Q[:, 1]))       # 砲弾: 右の横（カメラの側）が 0、上が 90 度

    color = np.zeros((n, 3), np.float32)
    metal, gloss, glow = (np.zeros(n, np.float32) for _ in range(3))
    for k, name in enumerate(mats):
        m = mi == k
        c, me, sm, gl = MATS[name]
        color[m] = linear(c)
        metal[m], gloss[m], glow[m] = me, sm, gl
    main_w, sub_w = mat("paint").astype(np.float32), mat("paint_dark").astype(np.float32)
    mark_w, ident_w = mat("accent").astype(np.float32), mat("ident").astype(np.float32)
    painted = (main_w + sub_w + mark_w) > 0
    color[painted | (ident_w > 0)] = 0.5
    height = np.zeros(n, np.float32)

    # ---- 迷彩: 戦車と同じ、折れ線の縁のはっきりした大きな形（ヘリは大きいので、模様も大きく）。
    side = np.where(y < 0, 0.0, 0.83)
    u = x + side
    saw = 0.13 * np.abs(((z * 2.3 + np.floor(u * 0.75) * 0.31) % 1.0) * 2 - 1)
    band = ((u + 0.62 * z + saw + 0.24 * np.floor(z * 1.35 + 0.4)) * 0.50) % 1.0
    camo = smooth(0.0, 0.006, band - 0.60) * smooth(0.0, 0.006, 0.94 - band)
    camo *= (main_w > 0) & air
    sub_w = np.maximum(sub_w, camo)
    main_w = np.clip(main_w - camo, 0, 1)

    # ---- 印と文字（差し色）と、プレイヤーの色の帯
    marks, owner = np.zeros(n, np.float32), np.zeros(n, np.float32)
    stain = np.zeros(n, np.float32)                     # 塗装でない所へ描く印（羽・鋼）
    stain_c = np.zeros((n, 3), np.float32)
    right, left = N[:, 1] < -0.3, N[:, 1] > 0.3
    flip = np.where(y < 0, 1.0, -1.0)
    read_x = x * flip

    def text(target, where, words, u, v, h, font="Orbitron-Black.ttf"):
        m = text_mask(words, os.path.join(FONTS, font), 256, 0)
        target[where] = np.maximum(target[where], project(m, u[where], v[where], h * m.shape[1] / m.shape[0], h))

    def ring(target, where, a, b, v, soft=0.003):
        target[where] = np.maximum(target[where], (smooth(a - soft, a + soft, v) * smooth(b + soft, b - soft, v))[where])

    sides = right | left
    fuse, rear, front, spon = of("Fuselage") | of("Door1", "Door-1", "Hatch"), of("RearPylon"), of("FrontPylon"), of("Sponson")
    # ヘリ: 後ろの塔の帯（斜め）・張り出しの先・エンジンの先の輪 = プレイヤーの色。塔の番号、胴の名前、印章。
    lean = x * 0.16
    ring(owner, rear, 3.235, 3.375, z + lean + 0.30)
    ring(marks, rear, 3.405, 3.425, z + lean + 0.30)
    ring(owner, spon, 1.02, 1.12, x + (z - 1.63) * 0.5)
    ring(marks, spon, 0.972, 0.988, x + (z - 1.63) * 0.5)
    ring(owner, front, 2.935, 3.005, z)
    ring(owner, of("Nacelle"), -1.345, -1.275, x)
    text(marks, rear & sides, "08", read_x - -1.62 * flip, z - 3.112, 0.118)
    text(marks, fuse & sides & (z > 2.0), "JUGGERNAUT", read_x - -0.34 * flip, z - 2.255, 0.120)
    text(marks, spon & sides, "J-08", read_x - -1.36 * flip, z - 1.655, 0.105, "Orbitron-Bold.ttf")
    seal = _seal(512)
    s = front & sides
    marks[s] = np.maximum(marks[s], project(seal, (x[s] - 1.72) * flip[s], z[s] - 2.550, 0.165, 0.165))
    # 丸窓の四隅のかぎ（救助のとき切り開く所の印）。
    for px in (-1.02, -0.38, 0.26):
        a, b = np.abs(x - px), np.abs(z - 2.035)
        outer = np.maximum(a, b)
        ring(marks, fuse & sides & (np.minimum(a, b) > 0.085), 0.136, 0.150, outer, 0.002)
    text(marks, of("Door") & sides, "RESCUE", read_x - 1.01 * flip, z - 1.930, 0.045, "Orbitron-Bold.ttf")
    # 砲弾: 胴のまわりの文字（2 か所）、弾種の帯。被帽は差し色、その付け根がプレイヤーの色。
    along = Q[:, 0]
    for w, body, words, h, c in ((shell, "ShellBody", "J-08", 0.055, -0.076), (flak, "FlakBody", "FLAK", 0.048, -0.110)):
        b = of(body)
        arc = ((turn + math.pi / 2) % math.pi - math.pi / 2) * 0.205
        # 上を左、下を右から読むと逆さになるので、弾の前を右にして読む向きにそろえる。
        text(marks, b, words, along - c, arc, h)
    b = of("ShellBody")
    ring(marks, b, 0.040, 0.050, along, 0.0015)
    ring(owner, of("ShellCap"), 0.20, 0.300, along, 0.002)
    ring(owner, of("ShellOgive"), 0.262, 0.320, along, 0.002)
    b = of("FlakBody")
    ring(owner, b, 0.085, 0.145, along, 0.002)
    ring(marks, b, 0.160, 0.172, along, 0.0015)
    ring(marks, b, 0.268, 0.300, along, 0.0015)
    lozenge = np.abs(((turn * 8 / (2 * math.pi)) % 1) - 0.5) * 2 + np.abs(along - 0.215) / 0.030
    marks[b] = np.maximum(marks[b], smooth(0.64, 0.58, lozenge)[b])
    # 地雷: 横の輪と圧力板の縁 = プレイヤーの色と縞、上の皿の文字。
    up_r = of("MineUpper")
    ring(owner, up_r, 0.022, 0.042, Q[:, 2], 0.0015)
    plate = of("MinePlate")
    stripe = smooth(0.46, 0.54, np.abs(((turn * 20 / (2 * math.pi) + (round_r - 0.13) * 14) % 1) - 0.5) * 2)
    marks[plate] = np.maximum(marks[plate], (stripe * smooth(0.1455, 0.1475, round_r))[plate])
    for k in range(4):
        a = math.radians(90 * k)
        ux, uy = math.cos(a), math.sin(a)
        text(marks, up_r & (N[:, 2] > 0.4), ("08", "MINE")[k % 2], Q[:, 0] * -uy + Q[:, 1] * ux, Q[:, 0] * -ux + Q[:, 1] * -uy + 0.222, 0.026, "Orbitron-Black.ttf")

    worn = smooth(0.30, 0.44, fbm(P, 30, 3, 5))
    base_w = np.maximum(main_w + sub_w, mat("accent"))
    plain = of("ShellBody", "ShellOgive")                 # 塗装のない鋼の上の印
    base_w[plain] = 1
    owner *= base_w * (0.78 + 0.22 * worn)
    marks *= base_w * (0.62 + 0.38 * worn) * (1 - owner)
    keep = 1 - np.maximum(marks, owner)
    main_w, sub_w = main_w * keep, sub_w * keep
    mark_w = np.maximum(mark_w * (1 - owner), marks)
    hit = np.maximum(marks, owner) * plain
    color = mix(color, 0.5, hit)
    metal *= 1 - hit
    paint_w = np.clip(main_w + sub_w + mark_w + owner, 0, 1)
    is_paint = paint_w > 0.5

    # ---- 色むら
    scale = np.where(small, 3.0, 1.0)[:, None].astype(np.float32)
    big = fbm(P * scale, 1.3, 3, 11) - 0.5
    mid = fbm(P * scale, 7, 3, 23) - 0.5
    fine = noise(P * scale, 170, 31) - 0.5
    up, down = np.clip(N[:, 2], 0, 1), np.clip(-N[:, 2], 0, 1)
    tone = 1 + 0.07 * part_shade + 0.30 * big + 0.16 * mid + 0.05 * fine
    tone *= 1 + np.where(air | mine, 0.14 * up - 0.20 * down, 0)
    color[is_paint] *= tone[is_paint, None]
    other = ~is_paint & (glow < 0.3) & ~mat("glass")
    color[other] *= (1 + 0.28 * mid + 0.10 * part_shade + 0.06 * fine)[other, None]
    gloss += 0.10 * mid
    color[is_paint] = mix(color[is_paint], color[is_paint] * np.array([1.12, 1.06, 0.98], np.float32), up[is_paint])

    # ---- 板の継ぎ目とリベット（胴・塔・張り出し・エンジン）
    groove, rivets = np.zeros(n, np.float32), np.zeros(n, np.float32)

    def seam(where, dist, run, pitch=0.055, width=0.0060, gap=0.020, dots=True):
        """dist = 継ぎ目までの距離、run = 継ぎ目に沿った長さ。両側にリベットの列。"""
        g = smooth(width, width * 0.35, np.abs(dist)) * where
        np.maximum(groove, g, out=groove)
        if dots:
            d = np.hypot(np.abs(dist) - gap, ((run / pitch) % 1 - 0.5) * pitch)
            np.maximum(rivets, smooth(0.0085, 0.0050, d) * where, out=rivets)
    hull = of("Fuselage")
    for v in (-2.22, -1.62, -1.22, -0.70, -0.06, 0.56, 1.46):
        seam(hull, x - v, z * 1.0 + np.abs(y))
    for v in (2.15, 2.47):
        seam(hull & (x < 1.55), z - v, x)
    seam(hull & (x > 1.5) & (x < 2.5), np.abs(y) - 0.010, x, dots=False)
    seam(hull & (N[:, 2] < -0.5), np.abs(y) - 0.30, x)
    for v in (-1.42, -0.96, -0.46, 0.26, 0.62):
        seam(spon, x - v, z, dots=v not in (-0.96,))
    seam(spon, z - 1.505, x)
    for v in (2.56, 2.86, 3.17):
        seam(rear, z - v, x + y)
        seam(front, z - v + 0.03, x + y)
    for v in (-2.34, -1.86, -1.50):
        seam(rear, x - v, z)
    for v in (1.38, 1.96):
        seam(front, x - v, z)
    seam(of("DriveTunnel"), np.abs(y) - 0.085, x, dots=False)
    seam(of("Ramp"), y, x)
    nac = of("Nacelle") & ~of("NacelleBand")
    seam(nac, x - -1.515, np.arctan2(z - 2.835, np.abs(y) - 0.615) * 0.2, 0.045)
    hatch = of("Hatch")
    frame = smooth(0.25, 0.75, edge) * hatch
    groove = np.maximum(groove, frame * 0.5)
    # 扉・点検口・窓の枠のまわりの影は、くぼみの絵（cav）で出る。
    height -= groove * 0.0030
    height += rivets * 0.0022
    color = mix(color, color * 0.34, groove * 0.9)
    color = mix(color, color * 1.18, rivets)
    bolts = of("FlakBody", "ShellBody")
    height[bolts] += 0.0

    # ---- 角のすれと、塗装のはがれ
    e = smooth(0.10, 0.55, edge)
    thin = of("FrontLouver", "RearLouver", "TankBand", "NacelleBand", "TunnelRib", "Shield", "Brow", "Side", "Quarter", "Chin", "DoorWindow", "Port", "BladeAerial", "MineRib", "ShellBand", "FlakBand", "RampCleat")
    plates = of("Hatch", "Door1", "Door-1", "LegArm")                      # 薄い板は、面の全体が角と測られる
    e[plates] *= 0.12
    color[is_paint] *= (1 + 0.38 * e[is_paint] * np.where(thin, 0.45, 1.0)[is_paint])[:, None]
    chip_noise, spots = fbm(P * scale, 15, 4, 41, 0.6), fbm(P * scale, 55, 2, 47)
    wear = np.where(thin, 0.25, 0.9)
    wear[of("Ramp", "FrontOleo", "RearOleo", "MineUpper", "MineLower", "LegArm")] = 1.15
    amount = e * 0.50 * wear + 0.02 + (chip_noise - 0.5) * 0.9 + (spots - 0.5) * 0.35
    primer, bare = smooth(0.0, 0.05, amount - 0.49) * is_paint, smooth(0.0, 0.05, amount - 0.56) * is_paint
    chip = mix(np.broadcast_to(linear((0.52, 0.50, 0.30)), (n, 3)), np.broadcast_to(linear((0.60, 0.60, 0.60)), (n, 3)), bare)       # 機体は黄緑の下塗り → アルミ
    rusty = mix(np.broadcast_to(linear((0.33, 0.20, 0.13)), (n, 3)), np.broadcast_to(linear((0.45, 0.44, 0.43)), (n, 3)), bare)     # 鋼の砲弾・地雷は赤い下塗り → 鋼
    color = mix(color, np.where(small[:, None], rusty, chip), primer)
    metal, gloss = mix(metal, 0.8, bare), mix(gloss, 0.46, primer)
    for w in (main_w, sub_w, mark_w, owner):
        w *= 1 - primer
    height -= primer * 0.0008
    st = mat("steel", "gunmetal", "copper", "brass", "shellsteel")
    shine = np.where(st, e * (0.5 + 0.5 * chip_noise), 0)
    color = mix(color, color * 1.7 + 0.03, shine * 0.7)
    gloss = np.where(st, gloss + 0.14 * shine, gloss)

    # ---- 材質ごとの模様
    gl = mat("glass")
    # 窓: 上は空の映り込み（淡い青）、下は暗く。斜めの光の帯を 1 本。
    sky = smooth(-0.2, 0.9, N[gl, 2] * 0.8 + (z[gl] - 1.9) * 0.5)
    streak = smooth(0.06, 0.0, np.abs(((x[gl] * flip[gl] * 0.9 + z[gl] * 0.75) * 1.7 % 1) - 0.5) - 0.05)
    color[gl] = mix(np.broadcast_to(linear((0.075, 0.125, 0.155)), (gl.sum(), 3)), np.broadcast_to(linear((0.36, 0.53, 0.62)), (gl.sum(), 3)), 0.62 * sky + 0.20 * streak)
    frame_dirt = smooth(0.5, 0.95, 1 - cav[gl])
    color[gl] *= (1 - 0.5 * frame_dirt)[:, None]
    hz = mat("hazard")
    st_ = smooth(0.47, 0.53, np.abs(((x[hz] + y[hz] + z[hz]) / 0.16 % 1) - 0.5) * 2)
    color[hz] = mix(color[hz], np.broadcast_to(linear((0.10, 0.10, 0.11)), (hz.sum(), 3)), st_)
    wb = mat("webbing")
    weave = 0.5 + 0.5 * np.sin(z[wb] * 2 * math.pi / 0.022)
    color[wb] *= (0.72 + 0.34 * weave)[:, None]
    height[wb] += weave * 0.0015
    ms = mat("screenmesh")
    ang = np.arctan2(z[ms] - 2.835, np.abs(y[ms]) - 0.615)
    rad = np.hypot(z[ms] - 2.835, np.abs(y[ms]) - 0.615)
    grid = np.maximum(smooth(0.55, 0.85, np.abs(np.sin(ang * 14))), smooth(0.55, 0.85, np.abs(np.sin(rad * math.pi / 0.024 + x[ms] * 60))))
    color[ms] *= (0.24 + 0.95 * grid)[:, None]
    height[ms] += grid * 0.002
    ex = mat("exhaust")
    heat = smooth(-2.00, -2.26, x[ex])
    tint = mix(np.broadcast_to(linear((0.56, 0.45, 0.34)), (ex.sum(), 3)), np.broadcast_to(linear((0.40, 0.33, 0.44)), (ex.sum(), 3)), smooth(0.15, 0.55, heat))
    tint = mix(tint, np.broadcast_to(linear((0.10, 0.09, 0.09)), (ex.sum(), 3)), smooth(0.55, 1.0, heat + 0.3 * mid[ex]))
    color[ex] = tint * (0.8 + 0.5 * fbm(P[ex], 18, 3, 73))[:, None]
    bl = mat("blade")
    for hub in (FRONT_HUB, REAR_HUB):
        r = np.hypot(x - hub[0], y)
        w = bl & (np.abs(z - hub[1]) < 0.25)
        # 先の帯（プレイヤーの色）と先端の黄色、前縁のすれ。
        tip = smooth(2.36, 2.37, r) * w
        color = mix(color, np.broadcast_to(linear((0.95, 0.76, 0.14)), (n, 3)), tip)
        o = smooth(2.10, 2.11, r) * smooth(2.30, 2.29, r) * w
        owner = np.maximum(owner, o)
        color = mix(color, 0.5, o)
    cp = mat("copper")
    rifle = smooth(0.35, 0.75, np.sin(turn[cp] * 30 + Q[cp, 0] * 26) * 0.5 + 0.5)
    height[cp] -= rifle * 0.0032
    color[cp] *= (1 - 0.42 * rifle)[:, None]
    fr = of("FuzeRing") & ~of("FuzeRing2")
    tick = (turn[fr] * 60 / (2 * math.pi)) % 1
    five = ((np.floor(turn[fr] * 60 / (2 * math.pi)) % 5) == 0)
    line = smooth(0.16, 0.08, np.abs(tick - 0.5)) * (Q[fr, 0] < np.where(five, 0.414, 0.398)) * (Q[fr, 0] > 0.383)
    color[fr] *= (1 - 0.85 * line)[:, None]
    metal[fr] *= 1 - 0.6 * line
    fr2 = of("FuzeRing2")
    knurl = np.maximum(np.sin(turn[fr2] * 46 + Q[fr2, 0] * 260), np.sin(turn[fr2] * 46 - Q[fr2, 0] * 260))
    height[fr2] += smooth(0.2, 0.9, knurl) * 0.0012
    color[fr2] *= (0.80 + 0.25 * smooth(0.2, 0.9, knurl))[:, None]
    turned = of("ShellBody", "ShellOgive", "FlakBourrelet", "ShellBourrelet")
    height[turned] += (np.sin(Q[turned, 0] * 2 * math.pi / 0.0065) * 0.5 + 0.5) * 0.00018               # 旋盤の挽き目
    rp = mat("redpaint")
    color[rp] *= (1 + 0.5 * e[rp])[:, None]
    tr = mat("tracer")
    core = smooth(0.072, 0.0, round_r[tr])
    color[tr] = mix(np.broadcast_to(linear((0.95, 0.30, 0.06)), (tr.sum(), 3)), np.broadcast_to(linear((1.0, 0.90, 0.62)), (tr.sum(), 3)), core)
    for lamp in ("redlamp", "greenlamp"):
        w = mat(lamp)
        color[w] *= (0.75 + 0.5 * smooth(0.4, 1.0, np.abs(N[w, 2])))[:, None]

    # ---- くぼみの汚れ・雨だれ・すす・ほこり
    grime_c = linear((0.17, 0.145, 0.105))
    pit = np.clip(smooth(0.12, 0.75, 1 - cav) * (0.55 + 0.9 * (fbm(P * scale, 10, 3, 91) - 0.3)), 0, 1) * np.where(glow > 0.3, 0, 1) * np.where((ident_w > 0) | gl, 0.2, 1)
    amount = np.where(is_paint, 0.55, 0.42) * pit
    color = mix(color, np.where(is_paint[:, None], grime_c * 1.6, grime_c), amount)
    gloss = mix(gloss, 0.16, amount)
    wall = 1 - np.abs(N[:, 2])
    drip = smooth(0.58, 0.82, fbm(P, (24, 24, 1.3), 3, 97)) * smooth(0.35, 0.9, wall) * is_paint * air * smooth(0.3, 0.55, fbm(P, 1.5, 2, 99))
    color = mix(color, color * 0.62 + grime_c * 0.22, drip * 0.45)
    # エンジンの排気が当たる所（塔の後ろ寄りと、胴の後ろの上）のすす。腹の油じみ。
    plume = smooth(-2.18, -2.52, x) * smooth(0.50, 0.10, np.abs(z - 2.88)) * of("RearPylon", "RearLouver") * 0.55
    plume += smooth(-2.15, -2.50, x) * smooth(0.40, 0.05, np.abs(z - 2.60)) * hull * 0.4
    oil = smooth(0.50, 0.75, fbm(P, (1.2, 9, 9), 4, 107)) * smooth(0.3, 0.9, down) * air
    soot = np.clip(plume * (0.6 + 0.7 * fbm(P, 5, 3, 77)) + oil * 0.6, 0, 1) * np.where(glow > 0.3, 0, 1)
    color = mix(color, np.broadcast_to(linear((0.075, 0.07, 0.065)), (n, 3)), soot * 0.72)
    dust_c = linear((0.62, 0.54, 0.40))
    dn = fbm(P * scale, 3.6, 4, 103)
    tyre = mat("rubber") & of("FrontInTyre", "FrontOutTyre", "RearTyre")
    dust = smooth(0.90, 1.0, up) * smooth(0.45, 0.75, dn) * 0.14 * np.where(air, 1, 0.8) + tyre * 0.35 * smooth(0.3, 0.7, dn)
    dust = np.clip(dust, 0, 1) * np.where((glow > 0.3) | gl, 0.1, 1)
    color = mix(color, np.broadcast_to(dust_c, (n, 3)) * (0.80 + 0.4 * dn)[:, None], dust)
    gloss, metal = mix(gloss, 0.08, dust), metal * (1 - 0.8 * dust)
    keep = 1 - np.clip(amount * 0.75 + dust + soot * 0.72, 0, 1)
    main_w, sub_w, mark_w = main_w * keep, sub_w * keep, mark_w * keep
    ident_w = np.maximum(ident_w, owner) * keep
    # プレイヤーの色の帯は、暗いステージでも読めるように、ほんの少し光る。
    glow = np.maximum(glow, owner * 0.12) * (0.92 + 0.16 * mid)
    # 板の小さなうねり。
    skin = is_paint & air
    height[skin] += (fbm(P[skin], 40, 2, 83) - 0.5) * 0.0010
    cast = mine & is_paint
    height[cast] += (fbm(P[cast], 190, 3, 81) - 0.5) * 0.0011

    # ---- 書き出し
    def image(values, background):
        im = np.empty((size, size) + values.shape[1:], np.float32)
        im[...] = background
        im[cover] = values
        return im
    sx, sy = height_to_normal(image(height, 0.0), texel)
    sx[~cover] = sy[~cover] = 0
    normal = blend_normal(data["tan"].astype(np.float32), np.clip(sx, -1.2, 1.2), np.clip(sy, -1.2, 1.2))
    normal[~cover] = (0, 0, 1)
    occlusion = np.clip(0.14 + 0.86 * smooth(0.0, 0.92, ao) * (0.50 + 0.50 * cav), 0, 1)
    os.makedirs(out, exist_ok=True)
    save(os.path.join(out, "JuggernautArms_Base.png"), srgb(image(np.clip(color, 0, 1), 0.2)))
    save(os.path.join(out, "JuggernautArms_Paint.png"), image(np.stack([main_w, sub_w, mark_w], -1), 0), image(ident_w, 0))
    save(os.path.join(out, "JuggernautArms_Mask.png"), image(np.stack([np.clip(metal, 0, 1), occlusion, np.clip(glow, 0, 1)], -1), (0, 1, 0)), image(np.clip(gloss, 0.02, 0.98), 0.3))
    save(os.path.join(out, "JuggernautArms_Normal.png"), normal * 0.5 + 0.5)
    print(f"PAINT {time.time() - t0:.1f}s", flush=True)


def _seal(px):
    """戦車と同じ印章（丸に砲口と楔形の装甲）。"""
    import importlib.util
    spec = importlib.util.spec_from_file_location("tank_paint", os.path.join(HERE, "..", "juggernaut", "paint.py"))
    tank = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(tank)
    return tank._seal(px)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
