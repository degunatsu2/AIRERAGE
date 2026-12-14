"""アクティブアイテム（23・25・26・28〜35・37〜40）の 3D モデルの形（tools/items/item_models.py が使う。docs/20 10 章）。

座標: X が右、Z が上、正面は −Y（カメラの方）。prism の平らな形は XZ の面で、Y の向きに押し出す。
飛んでいく物（エネルギーショット・グラップリングボム・チェーンフック）は、進む向きを +Z にする（試合では進む向きへ回す）。
"""
import math

from mathutils import Euler, Vector

from itemlib import Mat
from palette import GOLD, GOLD_DARK, IRON, MPLUS, ORBITRON, RUBBER, SILVER, STEEL, WHITE, WOOD, WOOD_DARK, arc_points, rounded_rect


# ---------------------------------------------------------------------------------------------------------------------------------
# 23 エネルギーショット: 白く光る芯（+Z が進む向き）と、後ろへ流れる青い炎の舌（らせんにねじれ、先ほど細く暗い青）。
# ---------------------------------------------------------------------------------------------------------------------------------

def energy_shot(b):
    b.sphere(0.3, Mat((0.85, 0.95, 1.0), smooth=0.9, glow=1.0), loc=(0, 0, 0.35), seg=32, rings=16)
    b.sphere(0.4, Mat((0.3, 0.6, 1.0), smooth=0.8, glow=0.7), loc=(0, 0, 0.32), scale=(1, 1, 1.05), seg=32, rings=16)
    flame = Mat((0.55, 0.8, 1.0), smooth=0.7, glow=0.85, grad=('z', (0.1, 0.25, 0.95), 0.3, -0.9))
    for k in range(6):
        a0 = 2 * math.pi * k / 6
        pts, radii = [], []
        n = 14
        length = 1.15 if k % 2 == 0 else 0.85
        for i in range(n + 1):
            t = i / n
            a = a0 + t * 1.6
            r = 0.3 * (1 - t) + 0.08 * math.sin(t * math.pi)
            pts.append((r * math.cos(a), r * math.sin(a), 0.32 - length * t))
            radii.append(0.15 * (1 - t) ** 1.2 + 0.01)
        b.tube(pts, 0.1, flame, radii=radii, sides=10)


# ---------------------------------------------------------------------------------------------------------------------------------
# 25 イヤーボーン: 耳の形に曲がった骨（耳の縁＝ヘリックスの C の字と、内側の巻き＝アンチヘリックス、耳たぶ）。
# 両端は骨の関節の 2 つのこぶ。右へ広がる光る音の輪（周りを押しのける効果）。
# ---------------------------------------------------------------------------------------------------------------------------------

def ear_bone(b):
    bone = Mat((0.94, 0.89, 0.76), smooth=0.5, grad=('z', (0.98, 0.95, 0.86), -0.6, 0.6))
    helix = []
    n = 26
    for i in range(n + 1):
        t = i / n
        a = math.radians(-60 + 260 * t)
        r = 0.55 - 0.12 * t
        helix.append((-0.05 + r * math.cos(a) * 0.82, 0.0, 0.05 + r * math.sin(a)))
    radii = [0.11 + 0.03 * math.sin(math.pi * i / n) for i in range(n + 1)]
    b.tube(helix, 0.11, bone, radii=radii, sides=14)
    inner = []
    for i in range(15):
        t = i / 14
        a = math.radians(20 + 200 * t)
        r = 0.26 - 0.06 * t
        inner.append((-0.02 + r * math.cos(a) * 0.8, -0.02, 0.06 + r * math.sin(a)))
    b.tube(inner, 0.07, bone, radii=[0.075 - 0.02 * i / 14 for i in range(15)], sides=12)
    # 耳たぶ。
    b.sphere(0.16, bone, loc=(0.06, 0.0, -0.52), scale=(1, 0.6, 1.2), seg=20, rings=12)
    # 関節のこぶ（両端に 2 つずつ）。
    for end in (helix[0], helix[-1]):
        for dx, dz in ((0.08, 0.06), (-0.06, -0.08)):
            b.sphere(0.12, bone, loc=(end[0] + dx, 0.0, end[2] + dz), seg=16, rings=10)
    # 音の輪（光る弧を 2 本）。
    wave = Mat((0.55, 0.95, 1.0), smooth=0.8, glow=0.85)
    for k, r in enumerate((0.75, 0.95)):
        b.torus(r, 0.025 - 0.005 * k, wave, loc=(-0.1, 0, 0.02), rot=(90, 0, 0), major=40, minor=8, arc=70)


# ---------------------------------------------------------------------------------------------------------------------------------
# 26 イカロスウイング: 木の骨組み（腕の骨にあたる弧）に、羽根を 3 段（長い初列風切・中の次列・短い雨覆）に並べ、蝋で留めた片翼。
# 蝋は琥珀色のつやのある滴で、骨組みからいくつか垂れる。
# ---------------------------------------------------------------------------------------------------------------------------------

def _feather(b, base, angle, length, width, m, y):
    ang = math.radians(angle)
    tx, tz = math.cos(ang), math.sin(ang)
    nx, nz = -tz, tx
    pts = []
    k = 10
    for i in range(k + 1):
        t = i / k
        w = width * math.sin(math.pi * min(1.0, 0.1 + t * 0.95)) ** 0.6
        pts.append((base[0] + tx * length * t + nx * w * 0.55, base[1] + tz * length * t + nz * w * 0.55))
    for i in range(k, -1, -1):
        t = i / k
        w = width * math.sin(math.pi * min(1.0, 0.1 + t * 0.95)) ** 0.6
        pts.append((base[0] + tx * length * t - nx * w * 0.45, base[1] + tz * length * t - nz * w * 0.45))
    b.prism(pts[:-1], 0.03, m, loc=(0, y, 0), bevel=0.01)


def icarus_wing(b):
    frame = Mat((0.62, 0.42, 0.22), smooth=0.4)
    shoulder, wrist, tip = (0.62, -0.25), (0.05, 0.45), (-0.55, 0.62)
    arm = []
    for i in range(13):
        t = i / 12
        if t < 0.55:
            k = t / 0.55
            x = shoulder[0] + (wrist[0] - shoulder[0]) * k
            z = shoulder[1] + (wrist[1] - shoulder[1]) * k + 0.1 * math.sin(k * math.pi)
        else:
            k = (t - 0.55) / 0.45
            x = wrist[0] + (tip[0] - wrist[0]) * k
            z = wrist[1] + (tip[1] - wrist[1]) * k + 0.03 * math.sin(k * math.pi)
        arm.append((x, 0.06, z))
    b.tube(arm, 0.055, frame, radii=[0.065 - 0.03 * i / 12 for i in range(13)], sides=10)
    feather = Mat((0.99, 0.96, 0.88), smooth=0.45, grad=('x', (0.98, 0.82, 0.5), 0.5, -0.8))
    covert = Mat((0.96, 0.88, 0.7), smooth=0.5)
    # 初列風切（手首から先。外ほど長く、左へ寝る）。
    for k in range(6):
        t = k / 5
        bx, _, bz = arm[6 + k]
        _feather(b, (bx, bz), -112 - 52 * t, 0.85 + 0.3 * t, 0.2, feather, 0.03 - 0.008 * k)
    # 次列風切（肩から手首。下へ）。
    for k in range(6):
        t = k / 5
        bx, _, bz = arm[k]
        _feather(b, (bx, bz), -95 - 18 * t, 0.62 + 0.2 * t, 0.2, feather, 0.04 - 0.006 * k)
    # 雨覆（腕の近くの短い羽根。2 段目）。
    for k in range(11):
        bx, _, bz = arm[k]
        _feather(b, (bx, bz - 0.04), -100 - 40 * k / 10, 0.32, 0.15, covert, -0.04)
    # 蝋（腕に沿った塊と、垂れる滴）。
    wax = Mat((1.0, 0.72, 0.25), smooth=0.92, glow=0.12)
    for i in (2, 6, 10):
        x, _, z = arm[i]
        b.sphere(0.075, wax, loc=(x, -0.06, z + 0.02), scale=(1.4, 0.7, 0.8), seg=14, rings=8)
    for i, h in ((4, 0.22), (8, 0.3)):
        x, _, z = arm[i]
        b.lathe([(0.0, -h), (0.045, -h + 0.04), (0.03, -h * 0.4), (0.02, 0.0), (0.0, 0.02)], wax, loc=(x, -0.09, z), seg=12)


# ---------------------------------------------------------------------------------------------------------------------------------
# 28 グラップリングボム: 黒い丸い爆弾（つやのある鋳物、真ん中の帯）。進む向き（+Z）に 3 本の鉤爪を付けた輪、後ろに導火線と火花。
# ---------------------------------------------------------------------------------------------------------------------------------

def grapple_bomb(b):
    body = Mat((0.1, 0.11, 0.16), metal=0.4, smooth=0.75)
    b.sphere(0.5, body, seg=40, rings=24)
    b.torus(0.5, 0.035, Mat((0.75, 0.2, 0.15), smooth=0.6), major=48, minor=8)
    # 鉤爪の輪（上）と 3 本の鉤爪（外へ曲がり、先は内へ向く）。
    claw_mat = Mat((0.7, 0.72, 0.78), metal=1.0, smooth=0.7)
    b.torus(0.32, 0.05, claw_mat, loc=(0, 0, 0.4), major=36, minor=10)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        pts = []
        n = 12
        for i in range(n + 1):
            t = i / n
            r = 0.32 + 0.3 * math.sin(t * math.pi * 0.7)
            z = 0.42 + 0.5 * t
            if t > 0.7:
                r -= (t - 0.7) * 0.6
            pts.append((r * math.cos(a), r * math.sin(a), z))
        b.tube(pts, 0.05, claw_mat, radii=[0.06 - 0.045 * i / n for i in range(n + 1)], sides=10)
    # 導火線の口金と導火線（後ろ）、火花。
    b.cyl(0.12, 0.12, Mat((0.55, 0.45, 0.25), metal=1.0, smooth=0.6), loc=(0, 0, -0.52), verts=24, bevel=0.02)
    fuse = [(0, 0, -0.58), (0.05, 0, -0.7), (0.16, 0, -0.78), (0.26, 0, -0.8)]
    b.tube(fuse, 0.03, Mat((0.85, 0.75, 0.5), smooth=0.3), sides=8)
    spark = Mat((1.0, 0.85, 0.35), glow=1.0)
    for k in range(8):
        a = 2 * math.pi * k / 8
        length = 0.16 if k % 2 == 0 else 0.1
        b.tube([(0.27, 0, -0.8), (0.27 + length * math.cos(a), 0.0, -0.8 + length * math.sin(a))], 0.018, spark, sides=6)
    b.sphere(0.05, Mat((1.0, 1.0, 0.85), glow=1.0), loc=(0.27, 0, -0.8), seg=12, rings=8)
    b.rotate_all = (0, -20, 0)


# ---------------------------------------------------------------------------------------------------------------------------------
# 29 反射板: 銀色の六角の鏡の板（よく磨いた面）に、暗い鋼の枠と角の留めのねじ、内側の縁に水色の光る線。裏に握り。
# ---------------------------------------------------------------------------------------------------------------------------------

def reflector(b):
    hexagon = [(0.62 * math.cos(math.radians(60 * k)), 0.62 * math.sin(math.radians(60 * k))) for k in range(6)]
    frame = Mat((0.24, 0.27, 0.32), metal=1.0, smooth=0.55)
    b.prism([(x * 1.12, z * 1.12) for (x, z) in hexagon], 0.12, frame, bevel=0.03)
    b.prism(hexagon, 0.04, Mat((0.95, 0.97, 1.0), metal=1.0, smooth=0.98), loc=(0, -0.055, 0), bevel=0.008)
    edge = [(x * 1.03, -0.08, z * 1.03) for (x, z) in hexagon]
    b.tube(edge, 0.018, Mat((0.45, 0.95, 1.0), glow=0.9), sides=6, closed=True)
    for (x, z) in hexagon:
        b.cyl(0.045, 0.03, SILVER, loc=(x * 1.07, -0.07, z * 1.07), rot=(90, 0, 0), verts=12, bevel=0.01)
    # 映り込みの斜めの光の帯（鏡に見せる）。
    for (offset, width, glow) in ((-0.12, 0.14, 0.3), (0.16, 0.06, 0.22)):
        c, s_ = math.cos(math.radians(45)), math.sin(math.radians(45))
        half = 0.42 - abs(offset) * 0.6
        px, pz = -s_ * offset, c * offset
        poly = [(px - c * half - s_ * width / 2, pz - s_ * half + c * width / 2), (px + c * half - s_ * width / 2, pz + s_ * half + c * width / 2),
                (px + c * half + s_ * width / 2, pz + s_ * half - c * width / 2), (px - c * half + s_ * width / 2, pz - s_ * half - c * width / 2)]
        b.prism(poly, 0.004, Mat((1.0, 1.0, 1.0), glow=glow), loc=(0, -0.078, 0))
    b.box((0.5, 0.1, 0.1), RUBBER, loc=(0, 0.14, 0), bevel=0.03)
    b.rotate_all = (8, 0, -22)


# ---------------------------------------------------------------------------------------------------------------------------------
# 30 折りたたみの足場: 黄色い板 3 枚を蝶番でつないだジグザグ（半分たたんだ状態）。縁は黒と黄の警告の縞、蝶番は銀の筒。
# ---------------------------------------------------------------------------------------------------------------------------------

def folding_platform(b):
    yellow = Mat((1.0, 0.78, 0.12), smooth=0.55)
    stripe = Mat((0.08, 0.08, 0.1), smooth=0.4)
    length = 0.62
    angles = (40, -40, 40)
    x, z = -0.95, -0.3
    joints = [(x, z)]
    for ang in angles:
        a = math.radians(ang)
        cx, cz = x + math.cos(a) * length / 2, z + math.sin(a) * length / 2
        b.box((length, 0.56, 0.07), yellow, loc=(cx, 0, cz), rot=(0, -ang, 0), bevel=0.015)
        # 上の面の手前の縁の警告の縞（斜めの黒い帯）。板の向きの回りに 35° 傾けて板の上の面に貼る。
        turn = Euler((0, math.radians(-ang), 0), 'XYZ').to_matrix()
        stripe_rot = [math.degrees(v) for v in (turn @ Euler((0, 0, math.radians(35)), 'XYZ').to_matrix()).to_euler('XYZ')]
        for k in range(4):
            local = Vector(((-0.375 + k * 0.25) * length, -0.19, 0.037))
            p = Vector((cx, 0, cz)) + turn @ local
            b.box((0.06, 0.2, 0.006), stripe, loc=tuple(p), rot=tuple(stripe_rot))
        x, z = x + math.cos(a) * length, z + math.sin(a) * length
        joints.append((x, z))
    hinge = Mat((0.8, 0.82, 0.86), metal=1.0, smooth=0.7)
    for (jx, jz) in joints[1:-1]:
        b.cyl(0.055, 0.6, hinge, loc=(jx, 0, jz), rot=(90, 0, 0), verts=16)
        for side in (-1, 1):
            b.cyl(0.065, 0.06, IRON, loc=(jx, side * 0.32, jz), rot=(90, 0, 0), verts=16)
    # 正面からだと板の縁しか見えないので、上から見下ろすように手前へ倒して板の面を見せる。
    b.rotate_all = (30, 0, -18)


# ---------------------------------------------------------------------------------------------------------------------------------
# 31 大きな磁石: 赤く塗った太い U 字の磁石（角の丸い四角の断面）、先は銀の磁極で、前の面に N（白）と S（青）の字。
# ---------------------------------------------------------------------------------------------------------------------------------

def _rect_profile(w, h, r=0.3, k=3):
    pts = []
    for (cx, cy, a0) in ((w - r, h - r, 0), (-w + r, h - r, 90), (-w + r, -h + r, 180), (w - r, -h + r, 270)):
        for i in range(k + 1):
            a = math.radians(a0 + 90 * i / k)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def big_magnet(b):
    red = Mat((0.9, 0.12, 0.1), smooth=0.72)
    path = [(-0.42, 0, -0.5), (-0.42, 0, -0.25)] + arc_points(0, -0.05, 0.42, 180, 0, 18) + [(0.42, 0, -0.25), (0.42, 0, -0.5)]
    b.tube(path, 0.24, red, profile=_rect_profile(1.0, 0.85))
    for s, letter, color in ((-1, "N", (0.95, 0.95, 0.98)), (1, "S", (0.3, 0.55, 1.0))):
        b.box((0.5, 0.44, 0.26), Mat((0.78, 0.8, 0.86), metal=1.0, smooth=0.75), loc=(s * 0.42, 0, -0.66), bevel=0.04)
        b.text(letter, ORBITRON, 0.22, 0.04, Mat(color, smooth=0.7, glow=0.2), loc=(s * 0.42, -0.24, -0.66))
    # 塗りのつやの白い線（上の弧）。
    b.torus(0.42, 0.02, Mat((1.0, 0.7, 0.65), smooth=0.9, glow=0.15), loc=(0, -0.2, -0.05), rot=(90, 0, 0), major=40, minor=6, arc=150,
            scale=(1, 1, 1))
    b.rotate_all = (0, 20, 0)


# ---------------------------------------------------------------------------------------------------------------------------------
# 32 帰還のリモコン: 黒っぽい角の丸い箱、上に光る小さな画面（帰る印の弧の矢印）、十字のボタン、色つきの丸いボタン、
# 大きな赤い「帰還」のボタン。伸ばしたアンテナ（太さの違う 3 段の銀の棒）の先に光る玉。
# ---------------------------------------------------------------------------------------------------------------------------------

def return_remote(b):
    body = Mat((0.16, 0.17, 0.2), metal=0.2, smooth=0.6)
    b.prism(rounded_rect(0.56, 1.2, 0.18), 0.18, body, bevel=0.05)
    b.prism(rounded_rect(0.42, 0.26, 0.05), 0.02, Mat((0.3, 0.95, 0.75), smooth=0.9, glow=0.7), loc=(0, -0.095, 0.38))
    arrow = arc_points(0.0, 0.38, 0.08, 200, -60, 10, y=-0.11)
    b.tube(arrow, 0.012, Mat((0.05, 0.25, 0.15), glow=0.2), sides=6)
    b.box((0.06, 0.02, 0.18), Mat((0.35, 0.36, 0.4), metal=0.5, smooth=0.6), loc=(0, -0.1, 0.06), bevel=0.01)
    b.box((0.18, 0.02, 0.06), Mat((0.35, 0.36, 0.4), metal=0.5, smooth=0.6), loc=(0, -0.1, 0.06), bevel=0.01)
    for (x, z, c) in ((-0.15, -0.16, (0.3, 0.6, 1.0)), (0.0, -0.16, (0.3, 0.9, 0.4)), (0.15, -0.16, (1.0, 0.85, 0.2))):
        b.cyl(0.045, 0.04, Mat(c, smooth=0.7, glow=0.2), loc=(x, -0.1, z), rot=(90, 0, 0), verts=16, bevel=0.01)
    b.cyl(0.12, 0.06, Mat((0.95, 0.15, 0.15), smooth=0.8, glow=0.25), loc=(0, -0.11, -0.38), rot=(90, 0, 0), verts=32, bevel=0.02)
    # アンテナ。
    for k, (r, h) in enumerate(((0.035, 0.3), (0.026, 0.3), (0.018, 0.3))):
        b.cyl(r, h, SILVER, loc=(0.18, 0, 0.6 + h / 2 + k * 0.28), verts=12)
    b.sphere(0.06, Mat((0.4, 1.0, 0.8), smooth=0.8, glow=0.9), loc=(0.18, 0, 1.46), seg=16, rings=8)
    b.rotate_all = (0, 15, 0)


# ---------------------------------------------------------------------------------------------------------------------------------
# 33 砂時計: 上下の木の台（ろくろで挽いた円盤）、3 本の挽き物の柱、ガラスの 2 つのふくらみ。中の青い砂は下に山、上に残り、
# 細い流れでつながる。
# ---------------------------------------------------------------------------------------------------------------------------------

def hourglass(b):
    for z in (-0.7, 0.7):
        b.lathe([(0.0, -0.06), (0.46, -0.06), (0.5, -0.02), (0.5, 0.02), (0.46, 0.06), (0.0, 0.06)], WOOD, loc=(0, 0, z), seg=48,
                bevel=0.0)
        b.lathe([(0.0, -0.03), (0.38, -0.03), (0.4, 0.0), (0.38, 0.03), (0.0, 0.03)], WOOD_DARK, loc=(0, 0, z + (0.08 if z > 0 else -0.08)),
                seg=48)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        x, y = 0.4 * math.cos(a), 0.4 * math.sin(a)
        b.lathe([(0.0, -0.64), (0.035, -0.64), (0.05, -0.58), (0.03, -0.5), (0.03, -0.12), (0.05, -0.05), (0.05, 0.05), (0.03, 0.12),
                 (0.03, 0.5), (0.05, 0.58), (0.035, 0.64), (0.0, 0.64)], WOOD_DARK, loc=(x, y, 0), seg=16)
    glass = Mat((0.85, 0.95, 1.0), glass=True, alpha=0.18)
    profile = [(0.0, -0.64), (0.22, -0.62), (0.3, -0.48), (0.28, -0.28), (0.12, -0.1), (0.04, 0.0), (0.12, 0.1), (0.28, 0.28),
               (0.3, 0.48), (0.22, 0.62), (0.0, 0.64)]
    b.lathe(profile, glass, seg=48)
    sand = Mat((0.3, 0.6, 1.0), smooth=0.3, glow=0.35)
    b.lathe([(0.0, -0.62), (0.22, -0.6), (0.27, -0.5), (0.18, -0.4), (0.0, -0.32)], sand, seg=40)
    b.lathe([(0.0, 0.12), (0.13, 0.12), (0.24, 0.26), (0.27, 0.36), (0.0, 0.36)], sand, seg=40)
    b.cyl(0.012, 0.44, sand, loc=(0, 0, -0.1), verts=8)


# ---------------------------------------------------------------------------------------------------------------------------------
# 34 チェーンフック: 進む向き（+Z）に開いた 3 本の鉤爪（真ん中の軸の玉から外へ曲がって先が内へ）、後ろへ鎖の輪がつながる。
# ---------------------------------------------------------------------------------------------------------------------------------

def chain_hook(b):
    claw = Mat((0.72, 0.75, 0.8), metal=1.0, smooth=0.72)
    b.sphere(0.16, claw, loc=(0, 0, 0.0), seg=24, rings=12)
    b.cyl(0.11, 0.2, IRON, loc=(0, 0, -0.14), verts=20, bevel=0.02)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        pts = []
        n = 12
        for i in range(n + 1):
            t = i / n
            r = 0.1 + 0.42 * math.sin(t * math.pi * 0.75)
            z = 0.05 + 0.55 * t
            if t > 0.65:
                r -= (t - 0.65) * 0.9
            pts.append((r * math.cos(a), r * math.sin(a), z))
        b.tube(pts, 0.06, claw, radii=[0.07 - 0.055 * i / n for i in range(n + 1)], sides=10)
    link = Mat((0.55, 0.58, 0.63), metal=1.0, smooth=0.6)
    for k in range(5):
        z = -0.32 - k * 0.2
        b.torus(0.08, 0.028, link, loc=(0, 0, z), rot=(90, 0, 90 * (k % 2)), major=20, minor=8,
                scale=(1, 1.6, 1))
    b.rotate_all = (0, -25, 0)


# ---------------------------------------------------------------------------------------------------------------------------------
# 35 シャボンのバリア: 虹色に光る大きなシャボン玉（ガラス。縁ほど虹色）と、小さな玉が 2 つ。下にシャボン玉を作る輪の付いた棒。
# ---------------------------------------------------------------------------------------------------------------------------------

def bubble_barrier(b):
    film = Mat((0.85, 0.95, 1.0), metal=1.0, glass=True, alpha=0.2)
    b.sphere(0.55, film, loc=(0.05, 0, 0.18), seg=48, rings=24)
    b.sphere(0.16, film, loc=(-0.55, 0, 0.6), seg=24, rings=12)
    b.sphere(0.1, film, loc=(0.6, 0, 0.75), seg=20, rings=10)
    # 光の映り込み: 左上の三日月（球の手前の面に沿う弧）と白い点。暗い背景でも玉の形が読めるように。
    shine = Mat((1.0, 1.0, 1.0), glow=0.9)
    b.torus(0.44, 0.022, shine, loc=(0.05, -0.33, 0.18), rot=(90, -105, 0), major=24, minor=6, arc=62)
    b.sphere(0.06, shine, loc=(-0.2, -0.48, 0.47), scale=(1.2, 0.3, 0.9), seg=12, rings=6)
    for (cx, cz, r) in ((-0.55, 0.6, 0.16), (0.6, 0.75, 0.1)):
        b.sphere(r * 0.28, shine, loc=(cx - r * 0.42, -r * 0.75, cz + r * 0.42), scale=(1.2, 0.3, 0.9), seg=10, rings=6)
    wand = Mat((1.0, 0.55, 0.75), smooth=0.7)
    b.torus(0.17, 0.03, wand, loc=(-0.42, -0.05, -0.38), rot=(70, 0, 20), major=32, minor=8)
    b.tube([(-0.36, -0.05, -0.52), (-0.18, -0.05, -0.78), (-0.02, -0.05, -0.98)], 0.035, wand, sides=10)
    b.sphere(0.05, wand, loc=(-0.02, -0.05, -0.98), seg=12, rings=8)


# ---------------------------------------------------------------------------------------------------------------------------------
# 37 携帯トランポリン: 丸い枠（青い詰め物のカバー）、黒い跳ねる布、布と枠をつなぐばね、曲がった脚 4 本。上の面が見えるように傾ける。
# ---------------------------------------------------------------------------------------------------------------------------------

def pocket_trampoline(b):
    b.torus(0.7, 0.08, Mat((0.2, 0.55, 1.0), smooth=0.55), loc=(0, 0, 0.0), major=64, minor=14, scale=(1, 1, 0.8))
    b.cyl(0.5, 0.02, Mat((0.08, 0.08, 0.1), smooth=0.3), loc=(0, 0, -0.02), verts=48)
    b.torus(0.5, 0.012, Mat((0.9, 0.9, 0.95), smooth=0.4), loc=(0, 0, -0.01), major=48, minor=6)
    spring = Mat((0.85, 0.87, 0.9), metal=1.0, smooth=0.7)
    for k in range(16):
        a = 2 * math.pi * k / 16
        pts = []
        for i in range(25):
            t = i / 24
            r = 0.51 + 0.14 * t
            ang = a + 0.035 * math.cos(t * 2 * math.pi * 5)
            pts.append((r * math.cos(ang), r * math.sin(ang), -0.015 + 0.02 * math.sin(t * 2 * math.pi * 5)))
        b.tube(pts, 0.01, spring, sides=6)
    leg = Mat((0.3, 0.32, 0.36), metal=0.9, smooth=0.55)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        pts = [(0.66 * math.cos(a), 0.66 * math.sin(a), -0.05), (0.74 * math.cos(a), 0.74 * math.sin(a), -0.22),
               (0.8 * math.cos(a), 0.8 * math.sin(a), -0.34)]
        b.tube(pts, 0.035, leg, sides=10)
        b.sphere(0.05, RUBBER, loc=(0.8 * math.cos(a), 0.8 * math.sin(a), -0.36), seg=12, rings=8)
    b.rotate_all = (28, 0, 0)


# ---------------------------------------------------------------------------------------------------------------------------------
# 38 身代わり爆弾: わら人形（わらの束の筋のある胴・頭・腕・脚。首・腰・手首を赤い紐で縛る）。胸に白いお札（朱の字）、
# 頭のてっぺんのわらの房から導火線が出て火花。
# ---------------------------------------------------------------------------------------------------------------------------------

def _straw_profile(n=28):
    return [((1 + 0.06 * math.cos(9 * 2 * math.pi * j / n)) * math.cos(2 * math.pi * j / n),
             (1 + 0.06 * math.cos(9 * 2 * math.pi * j / n)) * math.sin(2 * math.pi * j / n)) for j in range(n)]


def decoy_doll(b):
    straw = Mat((0.92, 0.77, 0.42), smooth=0.3, grad=('z', (0.98, 0.86, 0.55), -0.8, 0.8))
    prof = _straw_profile()
    b.tube([(0, 0, -0.35), (0, 0, 0.25)], 0.27, straw, profile=prof, radii=None)
    b.sphere(0.29, straw, loc=(0, 0, 0.5), scale=(1, 0.9, 1.05), seg=28, rings=14)
    b.tube([(0, 0, 0.68), (0, 0, 0.84)], 0.08, straw, profile=prof, radii=[0.12, 0.04])
    b.tube([(-0.66, 0, 0.1), (0.66, 0, 0.1)], 0.09, straw, profile=prof, radii=[0.07, 0.07])
    for side in (-1, 1):
        b.tube([(side * 0.1, 0, -0.32), (side * 0.27, 0, -0.85)], 0.1, straw, profile=prof, radii=[0.12, 0.08])
    cord = Mat((0.85, 0.12, 0.12), smooth=0.4)
    b.torus(0.17, 0.035, cord, loc=(0, 0, 0.26), major=24, minor=8)
    b.torus(0.275, 0.04, cord, loc=(0, 0, -0.22), major=32, minor=8)
    for side in (-1, 1):
        b.torus(0.1, 0.03, cord, loc=(side * 0.52, 0, 0.1), rot=(0, 90, 0), major=16, minor=6)
    # お札。
    b.box((0.26, 0.02, 0.4), Mat((0.97, 0.95, 0.88), smooth=0.2), loc=(0, -0.285, -0.0), bevel=0.004)
    b.text("爆", MPLUS, 0.19, 0.012, Mat((0.85, 0.1, 0.08), smooth=0.4), loc=(0, -0.3, 0.05))
    b.box((0.16, 0.014, 0.025), Mat((0.85, 0.1, 0.08), smooth=0.4), loc=(0, -0.3, -0.12))
    # 導火線と火花。
    b.tube([(0, 0, 0.82), (0.06, 0, 0.96), (0.16, 0, 1.02)], 0.026, Mat((0.4, 0.3, 0.2), smooth=0.3), sides=8)
    spark = Mat((1.0, 0.8, 0.3), glow=1.0)
    for k in range(8):
        a = 2 * math.pi * k / 8
        length = 0.13 if k % 2 == 0 else 0.08
        b.tube([(0.17, 0, 1.02), (0.17 + length * math.cos(a), 0, 1.02 + length * math.sin(a))], 0.016, spark, sides=6)
    b.sphere(0.045, Mat((1.0, 1.0, 0.85), glow=1.0), loc=(0.17, 0, 1.02), seg=12, rings=8)


# ---------------------------------------------------------------------------------------------------------------------------------
# 39 瓶詰めの雷雲: ガラスの瓶（肩と首のある形）とコルクの栓、首に巻いた麻ひも。中に黒い雷雲と、光る黄色の稲妻。
# ---------------------------------------------------------------------------------------------------------------------------------

def bottled_thunder(b):
    glass = Mat((0.75, 0.85, 1.0), glass=True, alpha=0.16)
    b.lathe([(0.0, -0.7), (0.38, -0.7), (0.44, -0.62), (0.45, 0.1), (0.4, 0.3), (0.24, 0.44), (0.2, 0.52), (0.21, 0.58),
             (0.0, 0.58)], glass, seg=48)
    b.lathe([(0.0, 0.5), (0.18, 0.5), (0.2, 0.62), (0.22, 0.76), (0.0, 0.76)], Mat((0.72, 0.52, 0.32), smooth=0.25), seg=32)
    b.torus(0.215, 0.02, Mat((0.85, 0.72, 0.48), smooth=0.25), loc=(0, 0, 0.5), major=32, minor=6)
    b.torus(0.215, 0.02, Mat((0.85, 0.72, 0.48), smooth=0.25), loc=(0, 0, 0.46), major=32, minor=6)
    cloud = Mat((0.24, 0.25, 0.32), smooth=0.2, grad=('z', (0.42, 0.44, 0.52), -0.1, 0.25))
    for (x, z, r) in ((0.0, 0.08, 0.2), (-0.17, 0.02, 0.15), (0.17, 0.03, 0.16), (-0.08, 0.18, 0.15), (0.1, 0.17, 0.14),
                      (0.0, -0.06, 0.14)):
        b.sphere(r, cloud, loc=(x, 0.0, z), seg=20, rings=10)
    bolt = [(0.05, -0.1), (-0.1, -0.36), (0.0, -0.36), (-0.06, -0.62), (0.13, -0.3), (0.03, -0.3), (0.12, -0.1)]
    b.prism(bolt, 0.05, Mat((1.0, 0.92, 0.3), glow=1.0), loc=(0, -0.05, 0.0))


# ---------------------------------------------------------------------------------------------------------------------------------
# 40 確定の印鑑: 朱色の漆の印鑑（少しくびれた円柱・金の帯・丸い頭）を、白い紙の上に立てる。紙には朱の丸と「確」の印影。
# 上の面と紙が見えるように手前へ傾ける。
# ---------------------------------------------------------------------------------------------------------------------------------

def bank_seal(b):
    paper = Mat((0.97, 0.96, 0.92), smooth=0.25)
    b.box((1.3, 0.9, 0.03), paper, loc=(0, 0, -0.65), rot=(0, 0, 8), bevel=0.005)
    vermilion = Mat((0.88, 0.22, 0.1), smooth=0.85, grad=('z', (0.95, 0.35, 0.16), -0.5, 0.6))
    b.lathe([(0.0, -0.62), (0.24, -0.62), (0.25, -0.58), (0.22, -0.2), (0.21, 0.1), (0.23, 0.35), (0.26, 0.48), (0.22, 0.6),
             (0.12, 0.66), (0.0, 0.67)], vermilion, loc=(0.3, 0.12, 0.0), seg=48)
    b.torus(0.235, 0.025, GOLD, loc=(0.3, 0.12, 0.32), major=48, minor=8)
    b.torus(0.215, 0.015, GOLD_DARK, loc=(0.3, 0.12, -0.5), major=48, minor=6)
    # 印影（朱の丸の枠と字）。
    ink = Mat((0.85, 0.12, 0.1), smooth=0.4)
    b.torus(0.2, 0.02, ink, loc=(-0.3, -0.15, -0.63), major=40, minor=6, scale=(1, 1, 0.3))
    b.text("確", MPLUS, 0.26, 0.012, ink, loc=(-0.3, -0.15, -0.628), rot=(0, 0, 0))
    b.rotate_all = (35, 0, -10)


ITEMS = {
    "EnergyShot": energy_shot,
    "EarBone": ear_bone,
    "IcarusWing": icarus_wing,
    "GrappleBomb": grapple_bomb,
    "Reflector": reflector,
    "FoldingPlatform": folding_platform,
    "BigMagnet": big_magnet,
    "ReturnRemote": return_remote,
    "Hourglass": hourglass,
    "ChainHook": chain_hook,
    "BubbleBarrier": bubble_barrier,
    "PocketTrampoline": pocket_trampoline,
    "DecoyDoll": decoy_doll,
    "BottledThunder": bottled_thunder,
    "BankSeal": bank_seal,
}
