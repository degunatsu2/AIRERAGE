"""STORM RUNNER の小物（docs/26 9 章）。身体の網には混ぜず、別の 3D 資産として作る（指示書 3.2）。

    blender -b --factory-startup -P gear.py -- shape 作業フォルダ [見る向き…]     形だけを組んで撮る（色は仮の 1 色ずつ）
    blender -b --factory-startup -P gear.py -- bake 作業フォルダ                  絵の置き場所を決め、塗るための情報を焼く
    python3 paint_gear.py 作業フォルダ 絵のフォルダ                                絵を描く
    blender -b --factory-startup -P gear.py -- look 作業フォルダ 絵のフォルダ [見る向き…]
    blender -b --factory-startup -P gear.py -- fbx 作業フォルダ FBX の保存先                                             Unity 用（小物と骨と、ストックホルダーを付ける所の目印）
    blender -b --factory-startup -P gear.py -- wear 作業フォルダ 絵のフォルダ 身体の.blend .blend の保存先 VRM の保存先    確認用（身体に付けた物）

長さは m。向きは x = 本人の左、y = 後ろ、z = 上。平らに作る部品は u = 右、v = 上、w = 外（外から見た向き）。
"""
import math
import os
import pickle
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
sys.dont_write_bytecode = True
import bpy                                  # noqa: E402
import numpy as np                          # noqa: E402
from mathutils import Vector                # noqa: E402
import modelkit as mk                       # noqa: E402
from gearkit import At, Bend, Gear, Round, Surface, cut, frame2d, grow, loft, patch, ribbon, ring_path, slab, smooth_path, strip, unit   # noqa: E402

MM = .001
HOLDER_SCALE = 1.15                         # ストックホルダーの大きさ（前は 0.86）
HOLDER_FORWARD = 28.0                       # 外側の真横から前へ回す角度（度）
HOLDER_Z = .236                             # ストックホルダーのレールの真ん中の高さ（m）
RAIL = 10.0                                 # ストックホルダーの裏のレールの外の面（mm。design.py）
MOUNT = (-2.2, -9.8)                        # レールの真ん中（mm。design.py の CORE）

UP = np.array((0, 0, 1.0))
LEFT, BACK = np.array((1.0, 0, 0)), np.array((0, 1.0, 0))


def mm(points):
    return [(x * MM, y * MM) for x, y in points]


def rr(w, h, r, n=3, cx=0.0, cy=0.0):
    return [(x * MM, y * MM) for x, y in mk.rounded(w, h, r, n, cx, cy)]


def turned(profile, seg=28, closed=False, start=0.0):
    """(半径, 高さ) mm の線を w の軸のまわりに回した形。"""
    return mk.lathe([(r * MM, h * MM) for r, h in profile], (0, 0, 0), (0, 0, 1), seg, closed, start)


def hexagon(r, turn=0.0, k=6):
    return [(r * MM * math.cos(math.radians(turn + 360 / k * i)), r * MM * math.sin(math.radians(turn + 360 / k * i))) for i in range(k)]


def bolt(g, place, name, bind, r=3.4, h=2.2, mat='metal'):
    """六角の穴のあるねじの頭。"""
    g.put(turned([(r, 0), (r, h * .7), (r * .78, h), (r * .5, h), (r * .5, h * .45), (0, h * .45)], 14), name, bind, mat, place, density=.8, angle=40.0)


def webbing_end(g, place, name, bind, length=26.0, half=8.0, mat='web', tip='lime'):
    """帯の余った先（先端に色の付いた当て布）。"""
    g.put(slab(mm([(-half, 0), (half, 0), (half, -length), (-half, -length)][::-1]), 0, .0016), name, bind, mat, place, bevel=.0004, density=.8)
    g.put(slab(mm([(-half - .6, -length + 7), (half + .6, -length + 7), (half + .6, -length - 1), (-half - .6, -length - 1)][::-1]), -.0004, .0022), name + 'Tip', bind, tip,
          place, bevel=.0005, density=.8)


def buckle(g, place, name, bind, w=26.0, h=20.0, color='shell'):
    """帯を留めるバックル（横から押すと外れる形）。"""
    g.put(slab(rr(w, h, 2.6), 0, .0032), name, bind, 'metal', place, bevel=.0007)
    g.put(slab(mm([(-w * .32, -h * .34), (w * .32, -h * .34), (w * .24, h * .34), (-w * .24, h * .34)]), .0030, .0052), name + 'Face', bind, color, place, bevel=.0006)
    for s, t in ((-1, 'A'), (1, 'B')):
        g.put(slab([(s * x, y) for x, y in mm([(w * .42, -h * .22), (w * .54, -h * .16), (w * .54, h * .16), (w * .42, h * .22)])][::s], .0006, .0040), name + 'Tab' + t, bind, 'lime', place,
              bevel=.0005)


# ---------------------------------------------------------------- 頭: はね上げたバイザー・耳のユニット・髪の留め具

def head(g, P):
    hair = Surface(P, ['SR_Hair_Base', 'SR_Hair_Bangs', 'SR_Hair_Strands'], keep=lambda q: q[:, 2].min() > 1.405)
    t = math.radians(14)
    o = np.array((0, .004, 1.492))
    ring = Round(hair, o, o + np.array((0, math.sin(t), math.cos(t))), LEFT, -.070, .050, ds=.005, blur=(1.0, .8), hull=True)
    b = 'Head'
    # 頭のまわりのベルト（前はバイザーの下にもぐる）
    g.band(ring, 'HeadStrap', b, 'web', 0, .0085, .0024, .0014, n=42, span=(-44, 224), rows=1)
    for i, a in enumerate((58, 122)):
        g.put(frame2d(rr(15, 23, 2.4, 2), rr(8, 17.5, 1.2, 2), .0022, .0044), f'HeadSlider{i}', b, 'metal', Bend(ring, a, 0, lift=.0014), bevel=.0006, density=.8)
    # バイザー: 1 枚の大きなレンズを、髪の上へはね上げた形
    half = [(86, 0), (82, 7.5), (70, 15.5), (52, 21), (26, 23.8), (0, 23.4)]
    low = [(-83, -6.5), (-74, -13), (-60, -18.8), (-42, -22.4), (-24, -20.6), (-10, -14), (0, -11.6)]
    pts = half + [(-x, y) for x, y in half[:-1][::-1]] + low + [(-x, y) for x, y in low[:-1][::-1]]
    line = ring_path(mm(pts), 2)
    place = Bend(ring, -90, .004, lift=.0050, lean=32, stiff=True)
    g.put(frame2d(grow(line, .0030), grow(line, -.0014), 0, .0066), 'VisorFrame', b, 'shell', place, bevel=.0009, density=1.2)
    g.put(frame2d(grow(line, .0016), grow(line, -.0052), -.0050, .0004), 'VisorPad', b, 'rubber', place, density=.5)
    g.put(cut(slab(line, .0024, .0046), .014, 1), 'VisorLens', b, 'lens', place, step=.010, density=1.6)
    top = grow(line, .0030)
    k = [i for i in range(len(line)) if line[i][1] > 0 and abs(line[i][0]) < .050]
    k = k if line[k[0]][0] > line[k[-1]][0] else k[::-1]
    strip = [tuple(top[i] + (line[i] - top[i]) * .14) for i in k] + [tuple(top[i] + (line[i] - top[i]) * .62) for i in k[::-1]]
    g.put(slab(strip, .0058, .0074), 'VisorLight', b, 'light', place, step=.012, density=.6)
    for s, t in ((1, 'L'), (-1, 'R')):
        spot = place.spot(s * .0815, .0008, .0060)
        g.put(turned([(4.6, -1), (4.6, 2.4), (3.6, 3.4), (0, 3.4)], 6), 'VisorBolt' + t, b, 'metal', spot, density=.8)
        # 耳のユニットへ渡す腕
        a0 = ring.turn(-90, s * .085, .004)
        a1 = 6.0 if s > 0 else -186.0
        q = np.linspace(0, 1, 11)
        ease = q * q * (3 - 2 * q)
        a, z = a0 + (a1 - a0) * q, .002 + (-.044 - .002) * ease
        w = .0052 + .002 * np.sin(q * math.pi)
        way = ring.way(a)
        g.bar(ring.at(a, z, w), way, .0044, .0040, 'VisorArm' + t, b, 'shell', taper=1.15 - .3 * q)
        # 耳のユニット: 当て物・殻・光る輪・六角の軸
        c = At(ring.at(4.0 if s > 0 else 176.0, -.050, -.001), (s, -.05, .05), UP)
        g.put(turned([(0, -4), (22, -4), (25.5, -2), (26.5, 2), (24.5, 5), (0, 5)], 24), 'PodPad' + t, b, 'rubber', c, density=.6, angle=50.0)
        g.put(turned([(24.5, 3.5), (26, 5.5), (25.4, 11), (22, 14.4), (17.6, 14.8), (16.6, 13), (16.6, 8), (24.5, 3.6)], 28), 'PodShell' + t, b, 'shell', c, density=1.3)
        g.put(turned([(16.8, 9.5), (13, 8.4), (0, 8.4)], 20), 'PodDish' + t, b, 'rubber', c, density=.8, angle=60.0)
        g.put(turned([(15.2, 8.6), (15.2, 10.6), (14.4, 11.4), (12.6, 11.4), (11.8, 10.6), (11.8, 8.6)], 24, True), 'PodLight' + t, b, 'light', c, density=.6, angle=60.0)
        g.put(turned([(8.6, 8), (8.6, 12.4), (7.2, 13.8), (0, 13.8)], 6), 'PodHub' + t, b, 'metal', c, bevel=.0006, density=1.1)
        g.put(slab(mm([(-1.1, -4.6), (1.1, -4.6), (1.1, 4.6), (-1.1, 4.6)]), .0130, .0144), 'PodSlot' + t, b, 'lime', c.then(0, 0, 0, 30 * s), density=.6)
        # 羽の形のアンテナ（左は長く、右は短い）。外から見て、左の耳では右が後ろ、右の耳では左が後ろ
        long = 60.0 if s > 0 else 34.0
        fin = [(16, 6.5), (24, 13.5), (24 + long * .72, 13.5 + long * .66), (24 + long * .82, 13.5 + long * .62), (30, 4.5), (22, -3)]
        fin = [(s * x, y) for x, y in fin]
        g.put(slab(mm(fin if s < 0 else fin[::-1]), .0040, .0086), 'PodFin' + t, b, 'shell', c, bevel=.0009, density=1.1)
        tip = [(24 + long * .50, 13.0 + long * .455), (24 + long * .72, 13.5 + long * .66), (24 + long * .82, 13.5 + long * .62), (25.4 + long * .60, 10.7 + long * .47)]
        tip = [(s * x, y) for x, y in tip]
        g.put(slab(mm(tip if s < 0 else tip[::-1]), .0036, .0091), 'PodFinTip' + t, b, 'lime', c, bevel=.0006, density=.8)
    # ポニーテールの根元の留め具: 髪留めのゴムを包む筒と、風車のような 3 枚の羽
    d = unit((.1141, .6275, .7702))
    c = At(np.array((.0004, .0802, 1.5457)) + d * .001, d, UP)
    g.put(turned([(22.6, -10), (28.5, -10), (30.5, -8), (30.5, 5), (34.5, 10), (34.5, 12.5), (31.5, 13.5), (22.6, 6)], 30, True), 'PonyCuff', b, 'shell', c, density=1.3, angle=30.0)
    g.put(turned([(31.4, -4.4), (31.4, 1.0), (29.8, 1.0), (29.8, -4.4)], 30, True), 'PonyLight', b, 'light', c, density=.6)
    for i in range(3):
        a = 90 + 120 * i
        r = np.array([math.cos(math.radians(a)), math.sin(math.radians(a)), 0])
        side = np.array([-r[1], r[0], 0])
        blade = At(c.map(r * .0325 + np.array([0, 0, .002])), c.R @ side, c.R @ r)
        g.put(slab(mm([(-9, 0), (7, 0), (11, 9), (7.5, 21), (3.5, 21), (-6.5, 10)]), -.0018, .0018), f'PonyBlade{i}', b, 'lime' if i == 0 else 'shell', blade, bevel=.0007)
    # 前髪のピン 2 本（本人の左の前）
    front = Surface(P, ['SR_Hair_Bangs'])
    for i, (x, z, roll, mat) in enumerate(((.052, 1.486, 62, 'lime'), (.0615, 1.473, 62, 'shell'))):
        hit = front.ray((x, -.4, z), (0, 1, 0), 1.0)
        q = np.array((x, -.4 + hit, z))
        n = front.nearest(q)[1]
        n = unit(np.array(n) * np.sign(-n[1]) * .5 + unit((x * .6, -.12, .03)))
        g.put(slab(rr(27, 5.2, 1.4, 2), -.0012, .0022), f'Pin{i}', b, mat, At(q + n * .0016, n, UP, roll), bevel=.0006, density=.9)


# ---------------------------------------------------------------- 腰: ベルト・配達バッグ・吹き流し・ポーチ・札

def waist(g, P, chains):
    jacket = Surface(P, ['SR_Jacket:trunk'])
    ring = Round(jacket, (0, -.012, .800), (0, -.012, 1.0), LEFT, .046, .240, blur=(1.4, 1.0), far=.19)
    skin = ('skin', 'SR_Jacket:trunk')
    # 高さ（z = .80 + s）。上着の裾の折り返しのすぐ上に締める（ももを上げると、裾だけがベルトの下でめくれる）。本人の右で少し下がる
    s = lambda a: .1075 - .0025 * math.cos(math.radians(a - 180))
    whole, ring = ring, ring.firm(.088, .126, .62)
    g.band(ring, 'Belt', skin, 'web', s, .0140, .0032, .0022, n=64, rows=2)
    g.band(ring, 'BeltRib', skin, 'rubber', s, .0046, .0042, .0022, n=64, rows=1, density=.7)
    # 前のバックル（少し本人の左へずらす）
    c = Bend(ring, -84, s(-84), lift=.0036, stiff=True)
    f = ('spot', tuple(c.spot().o), 'SR_Jacket:trunk')
    g.put(slab(rr(56, 37, 5, 2), 0, .0052), 'BuckleBase', f, 'metal', c, bevel=.0011, step=.014)
    g.put(slab(mm([(-17, -15), (17, -15), (21, 0), (17, 15), (-17, 15), (-21, 0)]), .0046, .0092), 'BuckleFace', f, 'shell', c, bevel=.0010, step=.014, density=1.4)
    g.put(frame2d(hexagon(8.4), hexagon(5.6), .0088, .0106), 'BuckleLight', f, 'light', c, density=.6)
    g.put(slab(hexagon(4.8), .0088, .0112), 'BuckleCore', f, 'metal', c, bevel=.0005, density=.8)
    for k, t in ((-1, 'A'), (1, 'B')):
        tab = [(k * 24, -11), (k * 31, -8), (k * 31, 8), (k * 24, 11)]
        g.put(slab(mm(tab if k > 0 else tab[::-1]), .0012, .0068), 'BuckleTab' + t, f, 'lime', c, bevel=.0008, density=.9)
    # ベルトの上の小さな通し輪（道具を掛ける所）
    for i, a in enumerate((-40, -22, -4, 14, 212, 232, 250)):
        g.put(slab(rr(5.2, 32, 1.6, 1), .0030, .0056), f'BeltLoop{i}', skin, 'web', Bend(ring, a, s(a), lift=.0022), bevel=.0006, density=.6)

    # 配達バッグ（資料の「配達用ショルダーバッグ」を、走っても揺れないように腰の後ろへ固定した形）
    b = 'Spine'
    bag = At((0, .0935, .946), (0, 1, .06), UP)
    body = [(rr(192, 112, 16, 3), .000), (rr(214, 132, 20, 3), .011), (rr(214, 132, 20, 3), .050), (rr(178, 96, 16, 3), .073)]
    g.put(loft(body), 'BagBody', b, 'shell', bag, bevel=.0016, density=1.1, angle=34.0)
    g.put(slab(rr(150, 100, 14, 3), -.010, .002), 'BagPad', b, 'rubber', bag, bevel=.0024, density=.5)
    flap = smooth_path([(.058, .006), (.0685, .022), (.0690, .044), (.0605, .064), (.046, .0752), (.018, .0765), (-.006, .0762)], 3)
    g.put(ribbon(flap, .078, .0030, np.interp(np.linspace(0, 1, len(flap)), [0, .5, 1], [.94, 1, .92])), 'BagFlap', b, 'web', bag, bevel=.0009, density=1.1)
    g.put(slab(mm([(-30, -13), (30, -13), (36, 0), (30, 13), (-30, 13), (-36, 0)]), .0755, .0815), 'BagPlate', b, 'lime', bag.then(0, .016, 0), bevel=.0012, density=1.5)
    for k, t in ((-1, 'A'), (1, 'B')):
        belt = [(q[0], q[1] + .0032) for q in flap[::2]] + [(-.022, .0752), (-.040, .0740), (-.052, .0670), (-.0665, .053), (-.0690, .036), (-.069, .016)]
        g.put(ribbon(belt, .0082, .0022), 'BagStrap' + t, b, 'rubber', At(bag.map(np.array([k * .056, 0, 0])), bag.R[:, 2], bag.R[:, 1]), bevel=.0005, density=.8)
        buckle(g, bag.then(k * .056, -.026, .0772), 'BagBuckle' + t, b, 25, 21)
        g.put(slab(mm([(k * 98, -34), (k * 101.5, -34), (k * 101.5, 34), (k * 98, 34)][::k]), .0575, .0600), 'BagLight' + t, b, 'light', bag, density=.6)
    grip = [bag.map(np.array(q)) for q in ((-.036, .066, .022), (-.034, .082, .022), (-.022, .091, .022), (0, .093, .022), (.022, .091, .022), (.034, .082, .022), (.036, .066, .022))]
    g.pipe(grip, .0042, 'BagGrip', b, 'rubber', 7, steps=2)
    # 本人の左: やわらかい水筒と、それを留める帯
    flask = At(bag.map(np.array([-.1275, -.066, .036])), bag.R[:, 1], -bag.R[:, 2])
    g.put(turned([(0, 0), (17, 0), (21.5, 4), (22, 60), (20.5, 78), (14, 90), (9, 94), (0, 94)], 18), 'Flask', b, 'bottle', flask, density=1.0, angle=50.0)
    g.put(turned([(10.5, 91), (12.5, 93), (12.5, 104), (10.5, 107), (5, 107), (5, 113), (0, 113)], 14), 'FlaskCap', b, 'lime', flask, density=.9)
    for i, h in enumerate((12, 47)):
        g.put(turned([(22, h), (24.4, h), (24.4, h + 13), (22, h + 13)], 20, True), f'FlaskBand{i}', b, 'web', flask, density=.6)
    # 本人の右: 走った距離を示す丸い計器
    dial = At(bag.map(np.array([.106, .012, .033])), bag.R[:, 0], bag.R[:, 1])
    g.put(turned([(0, -4), (28.5, -4), (28.5, 6), (26.5, 9.5), (23.5, 10.5), (22.5, 8.6), (22.5, 5.6), (0, 5.6)], 30), 'DialCase', b, 'gold', dial, density=1.2, angle=30.0)
    g.put(turned([(0, 5.4), (22.4, 5.4), (22.4, 6.2), (0, 6.2)], 24), 'DialFace', b, 'dial', dial, density=1.8)
    g.put(slab(mm([(-1.2, -5), (1.2, -5), (.35, 17), (-.35, 17)]), .0064, .0076), 'DialNeedle', b, 'orange', dial.then(0, 0, 0, -52), density=.6)
    g.put(turned([(3.4, 6), (3.4, 8.4), (0, 9)], 10), 'DialPin', b, 'metal', dial, density=.6)
    for i in range(4):
        q = math.radians(45 + 90 * i)
        bolt(g, dial.then(.0315 * math.cos(q), .0315 * math.sin(q), -.004), f'DialBolt{i}', b, 3.0, 5.0)
    g.put(slab(rr(66, 66, 9, 2), -.006, .0005), 'DialPlate', b, 'metal', dial, bevel=.0010, density=.7)
    # バッグとベルトをつなぐ、腰の当て布
    for k, t in ((1, 'L'), (-1, 'R')):
        wing = [(k * -30, -24), (k * 26, -16), (k * 40, -11), (k * 40, 11), (k * 20, 24), (k * -30, 40)]
        wing = wing[::-1] if k > 0 else wing
        a = 90 - k * 58
        g.put(slab(mm([(-x, y) for x, y in wing]), -.001, .0052), 'HipWing' + t, skin, 'web', Bend(whole, a, .112, lift=.0040), bevel=.0013, step=.012, density=.8)

    # バッグの下から下がる 2 本の吹き流し（面を真横へ向け、横から見ても幅が出るようにする）
    for t, u, long, half, turn, n, mat in (('A', .034, .470, .0225, 66, 5, 'lime'), ('B', -.030, .315, .0205, 116, 4, 'shell')):
        top = bag.map(np.array([u, -.066, .040]))
        g.put(slab(rr(30, 13, 3, 2), -.0030, .0030), 'StreamerClip' + t, b, 'metal', At(top + (0, 0, -.004), (math.sin(math.radians(turn)), -math.cos(math.radians(turn)), 0), UP), bevel=.0009, density=.7)
        top = top + (0, 0, -.010)
        q = np.arange(n + 1) / n
        way = np.stack([-.020 * q * (1 if t == 'A' else -1), .030 * q + .010 * np.sin(q * 5.0), -long * q], 1)
        chains['Streamer' + t] = ('Spine', [tuple(top + w) for w in way])
        flag(g, 'Streamer' + t, mat, top + way, half, turn, n)

    # 本人の右の腰のポーチ（小分けの荷物）
    a = 187.0
    c = Bend(ring, a, s(a) - .012, lift=.0040, stiff=True).spot()
    f = ('spot', tuple(c.o), 'SR_Jacket:trunk')
    g.put(loft([(rr(50, 62, 8, 2), 0), (rr(52, 64, 9, 2), .004), (rr(52, 64, 9, 2), .020), (rr(44, 56, 8, 2), .026)]), 'Pouch', f, 'shell', c, bevel=.0012, density=1.2, angle=26.0)
    lid = smooth_path([(.0035, .0268), (.012, .0272), (.024, .0262), (.0325, .020), (.0345, .010), (.034, .001)], 2)
    g.put(ribbon(lid, .0268, .0024), 'PouchLid', f, 'web', c, bevel=.0007, density=.9)
    g.put(slab(mm([(-6, -9), (6, -9), (4.4, 7), (-4.4, 7)]), .0275, .0305), 'PouchPull', f, 'orange', c.then(0, .003, 0), bevel=.0007, density=.8)

    # 右の前に下げる、陸上大会の参加証と小さな金属の札（カラビナで通し輪に掛ける）
    a = 222.0
    shorts = Surface(P, ['SR_Shorts', 'SR_Jacket:trunk'])
    hip = Round(shorts, (0, -.012, .740), (0, -.012, .920), LEFT, 0, .170, blur=(1.0, 1.0), hull=True, far=.19)
    out = float(max(hip.radius(a, z) for z in np.linspace(.050, .160, 10)))
    d = hip.way(np.array(a))
    # 高さは、前に作った位置からベルトを上げた分だけ上げる
    place = lambda z, w: np.array((0, -.012, 0)) + d * (out + w) + UP * (z + .034)
    chains['TagCord'] = ('Hips', [tuple(place(.868, .008)), tuple(place(.832, .009)), tuple(place(.776, .010))])
    ca = At(place(.848, .0085), d, UP)
    loop = [(-7, -15), (-9.5, -9), (-9.5, 8), (-6, 16), (2, 19), (9, 15), (9.5, 7), (8, -8), (5, -15), (-1, -18)]
    path = [ca.map(np.array([x * MM, y * MM, 0])) for x, y in loop]
    g.pipe(path, .0023, 'Carabiner', 'TagCord1', 'metal', 6, True, 2)
    g.bar([ca.map(np.array(q) * MM) for q in ((9.4, 8, 0), (8.7, 0, 0), (8.0, -8, 0))], [ca.R[:, 2]] * 3, .0030, .0040, 'CarabinerGate', 'TagCord1', 'lime')
    ta = At(place(.804, .0095), d, UP, 4)
    card = [(-17, -26), (17, -26), (17, 22), (12, 28), (-12, 28), (-17, 22)]
    g.put(slab(mm(card), -.0009, .0009), 'EntryCard', 'TagCord2', 'card', ta, bevel=.0004, density=1.9)
    g.put(frame2d(mm([(-6, 21.5), (6, 21.5), (6, 26), (-6, 26)]), mm([(-4, 22.6), (4, 22.6), (4, 24.6), (-4, 24.6)]), -.0013, .0013), 'EntryEye', 'TagCord2', 'metal', ta, density=.6)
    pl = At(place(.810, .0135) + ta.R[:, 0] * .010, d, UP, -14)
    g.put(slab(mm([(-6, -17), (6, -17), (6, 13), (3, 17), (-3, 17), (-6, 13)]), -.0008, .0008), 'MetalTag', 'TagCord2', 'metal', pl, bevel=.0004, density=1.2)

    # てるてる坊主のお守り（バッグの後ろの角に下げる）
    top = bag.map(np.array([.088, .000, .0640]))
    lo = top + (-.002, .010, -.032)
    chains['Charm'] = ('Spine', [tuple(top), tuple(lo), tuple(lo + (0, .001, -.050))])
    g.pipe([top, (top + lo) / 2 + (0, .001, 0), lo], .0010, 'CharmCord', 'Charm1', 'orange', 5)
    # 顔は、後ろの斜め右（外から見える側）へ向ける。u がその向き
    c = At(lo, UP, (-.80, -.60, 0))
    k = 1.22
    g.put(turned([(0, k), (6 * k, -.5 * k), (10.4 * k, -4.5 * k), (12 * k, -10 * k), (10.4 * k, -15.5 * k), (6.4 * k, -19.4 * k), (4.6 * k, -20.5 * k)], 14), 'CharmHead', 'Charm2', 'cloth', c,
          density=1.8, angle=70.0)
    q = np.linspace(0, 2 * math.pi, 16, endpoint=False)
    v = []
    for r, h in ((4.6, -20), (8, -24), (11.5, -31), (15, -40)):
        t = (r / 15) ** 2
        rad = r * k * (1 + .13 * t * np.cos(q * 4 + .5))
        v += list(np.stack([rad * np.cos(q), rad * np.sin(q), h * k + 1.8 * t * np.sin(q * 4)], 1) * MM)
    f = [(i * 16 + j, (i + 1) * 16 + j, (i + 1) * 16 + (j + 1) % 16, i * 16 + (j + 1) % 16) for i in range(3) for j in range(16)] + [tuple(range(48, 64))[::-1]]
    g.put(mk.bm_from([tuple(map(float, p)) for p in v], f), 'CharmSkirt', 'Charm2', 'cloth', c, density=1.0, angle=70.0)
    g.put(turned([(4.4 * k, -18.6 * k), (6.6 * k, -18.8 * k), (6.8 * k, -21.6 * k), (4.6 * k, -22 * k)], 12, True), 'CharmRibbon', 'Charm2', 'lime', c, density=.7, angle=60.0)
    return ring, bag


def flag(g, name, mat, path, half, turn, bones):
    """吹き流し 1 本。path は骨の節の位置。元の平らな座標の v は、付け根からの長さ（下へ負）。先は燕の尾の形に切る。"""
    p = smooth_path(path, 4)
    run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    total = run[-1]
    on = lambda z: np.array([np.interp(z, run, p[:, k]) for k in range(3)])
    a = math.radians(turn)
    d = np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    v, local = [], []
    cols = (-1, -.34, .34, 1)
    for i, (q, z) in enumerate(zip(p, run)):
        k = z / total
        w = half * (.72 + .28 * min(1, k / .18))
        twist = a + math.radians(16) * math.sin(k * 5.2)
        side = np.array([math.cos(twist), math.sin(twist), 0])
        side = unit(side - d[i] * (d[i] @ side))
        n = np.cross(side, d[i])
        for c in cols:
            # 先は真ん中を切り込む（真ん中の列は、その分だけ短くそろえる）
            at = z * (total - (1 - abs(c)) * .034) / total
            v.append(on(at) + side * w * c + n * (.0016 * math.cos(c * 2.4)))
            local.append((w * c, -at, 0))
    m = len(cols)
    f = [(i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j) for i in range(len(p) - 1) for j in range(m - 1)]
    bm = mk.bm_from([tuple(map(float, q)) for q in v], f)
    n = np.cross(v[1] - v[0], v[m] - v[0])
    import bmesh
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.0014)
    part = g.add(bm, name, name, mat, density=1.0, angle=50.0)
    base = np.array(v)
    near = np.array([np.argmin(((base - q) ** 2).sum(1)) for q in part.co])
    part.local = np.array(local, np.float32)[near]
    g.bind[name] = ('chain', tuple(f'{name}{i + 1}' for i in range(bones)), (0, -total))


# ---------------------------------------------------------------- 上着: 背中の当て布・缶バッジ

def coat(g, P):
    jacket = Surface(P, ['SR_Jacket:trunk'])
    skin = ('skin', 'SR_Jacket:trunk')
    hit = jacket.ray((0, .5, 1.142), (0, -1, 0), 1.0)
    back = At((0, .5 - hit, 1.142), (0, 1, .02), UP)
    g.put(patch(P, 'SR_Jacket', back, mm([(-80, -27), (68, -27), (80, 27), (-68, 27)]), .0011), 'BackPatch', skin, 'patch', back.whole, density=1.5, recalc=False, angle=48.0, weighted=False)
    for i, (x, z, mat, form) in enumerate(((-.094, 1.196, 'lime', 24), (-.103, 1.166, 'shell', 6))):
        hit = jacket.ray((x, -.5, z), (0, 1, 0), 1.0)
        q = np.array((x, -.5 + hit, z))
        n = jacket.nearest(q)[1]
        n = n if n[1] < 0 else -n
        c = At(q + n * .0004, n, UP)
        f = ('spot', tuple(q), 'SR_Jacket:trunk')
        r = 11.5 if form == 24 else 10.5
        g.put(turned([(0, -.6), (r, -.6), (r, 1.4), (r - 1.6, 2.6), (0, 3.0)], form, start=.5), f'Badge{i}', f, mat, c, density=1.8, angle=24.0)


# ---------------------------------------------------------------- 腕: 腕章・腕時計・手袋

def cloth(g, P, name, mat, p0, p1, s, half, lift, seed, density=1.0):
    """そでに巻いた布。そでの面から、腕の軸に沿った高さ s の前後 half を切り出す。元の座標は u = まわりの長さ、v = 軸に沿った高さ。"""
    ax = unit(p1 - p0)
    # そでは脇で胴とつながっているので、内側の下は切り落とす（縫い付けた布が、脇の縫い目で終わる形）
    under = np.array((-np.sign(p0[0]), 0, 0.0))
    under = unit(under - ax * (under @ ax))
    m = strip(P, 'SR_Jacket', ((p0 + ax * (s + half), ax), (p0 + ax * (s - half), -ax), (p0 + ax * s + under * .034, under)), seed, lift)
    p = g.put(m, name, ('skin', 'SR_Jacket'), mat, None, density=density, recalc=False, angle=50.0, weighted=False)
    out = seed - p0 - ax * ((seed - p0) @ ax)
    r = np.linalg.norm(out)
    x = out / r
    y = np.cross(ax, x)
    q = p.co - p0
    p.local = np.stack([np.arctan2(q @ y, q @ x) * r, q @ ax - s, np.zeros(len(q))], 1).astype(np.float32)

def arms(g, P):
    left = Surface(P, ['SR_Jacket'], keep=lambda q: q[:, 0].min() > .10)
    # 左の二の腕: 札入れの付いた腕章
    e, sh = np.array((.224, .024, 1.032)), np.array((.124, .015, 1.225))
    ring = Round(left, e, sh, (1, -.25, .2), .060, .180, blur=(1.6, 1.4), hull=True, far=.12)
    skin = ('skin', 'SR_Jacket')
    cloth(g, P, 'ArmBand', 'web', e, sh, .118, .0125, .0026, ring.at(0, .118))
    c = Bend(ring, -8, .114, lift=.0036, stiff=True)
    f = ('spot', tuple(c.spot().o), 'SR_Jacket')
    g.put(slab(rr(50, 66, 6, 2), 0, .0040), 'CardCase', f, 'rubber', c, bevel=.0010, step=.013, density=.8)
    g.put(slab(rr(42, 57, 3, 2), .0036, .0046), 'Card', f, 'card', c, step=.011, density=1.8)
    g.put(frame2d(rr(50, 66, 6, 2), rr(40, 55, 3, 2), .0036, .0060), 'CardFrame', f, 'shell', c, bevel=.0007, step=.013)
    g.put(slab(mm([(-9, 31), (9, 31), (7, 41), (-7, 41)]), .0008, .0044), 'CardTab', f, 'lime', c, bevel=.0008, step=.013, density=.8)
    # 左の手首: そで口の上から着けた腕時計（面は手の甲の側）
    w = np.array((.3332, .004, .8332))
    ax = unit(np.array((.224, .024, 1.032)) - w)
    ring = Round(left, w, w + ax, (.6157, 0, .788), -.022, .070, blur=(1.6, 1.2), hull=True, far=.09)
    at = .010
    g.band(ring, 'WatchBand', skin, 'lime', at, .0095, .0026, .0010, n=32, rows=1)
    c = Bend(ring, 0, at, lift=.0024).spot()
    f = ('spot', tuple(c.o), 'SR_Jacket')
    case = mm([(-15, -19), (15, -19), (20, -13), (20, 13), (15, 19), (-15, 19), (-20, 13), (-20, -13)])
    g.put(slab(case, -.0030, .0068), 'WatchCase', f, 'rubber', c, bevel=.0011, density=1.0)
    g.put(frame2d(grow(case, -.0016), grow(case, -.0052), .0064, .0088), 'WatchBezel', f, 'shell', c, bevel=.0006)
    g.put(slab(grow(case, -.0050), .0064, .0074), 'WatchFace', f, 'screen', c, density=2.2)
    for i, y in enumerate((-9, 9)):
        g.put(slab(rr(3.6, 7, 1.2, 1, 21.4, y), -.0006, .0040), f'WatchKey{i}', f, 'lime', c, bevel=.0005, density=.6)

    # 右の二の腕: 反射材の腕章
    right = Surface(P, ['SR_Jacket'], keep=lambda q: q[:, 0].max() < -.10)
    ring = Round(right, e * (-1, 1, 1), sh * (-1, 1, 1), (-1, -.25, .2), .060, .180, blur=(1.6, 1.4), hull=True, far=.12)
    e2, sh2 = e * (-1, 1, 1), sh * (-1, 1, 1)
    cloth(g, P, 'ArmReflect', 'reflect', e2, sh2, .112, .0190, .0024, ring.at(0, .112), 1.3)
    for i, h in enumerate((.0918, .1322)):
        cloth(g, P, f'ArmReflectHem{i}', 'web', e2, sh2, h, .0028, .0034, ring.at(0, h), .6)
    buckle(g, Bend(ring, 78, .112, lift=.0046).spot(), 'ArmBuckle', ('spot', tuple(Bend(ring, 78, .112).spot().o), 'SR_Jacket'), 24, 28)

    # 右手: 指先の出る手袋と、甲の当て物
    import rig
    b = P['SR_Body']
    v = np.asarray(b.v, float)
    dig = np.round(np.asarray(b.attrs['digit'])).astype(int)
    hand = v[:, 0] < -.30
    M = np.array((-1.0, 1, 1))
    T, N, W = np.array((.788, 0, -.6157)) * M, np.array((.6157, 0, .788)) * M, np.array((.3332, .004, .8332)) * M
    ok = hand & ((v - W) @ T > -.012)
    for k, (n, bone, end) in enumerate((('Index', 'Proximal', .66), ('Middle', 'Proximal', .66), ('Ring', 'Proximal', .66), ('Little', 'Proximal', .66), ('Thumb', 'Intermediate', .62)), 1):
        p0, p1 = np.array(rig.BONES[n + bone + '.R'][1]), np.array(rig.BONES[n + bone + '.R'][2])
        t = (v - p0) @ (p1 - p0) / ((p1 - p0) @ (p1 - p0))
        ok &= (dig != k) | (t < end)
    from gearkit import skin as shell
    g.put(shell(P, 'SR_Body', lambda f: ok[f].all(), .0013), 'Glove', ('skin', 'SR_Body'), 'glove', None, density=1.2, recalc=False, angle=60.0, weighted=False)
    glove = Surface(P, ['SR_Body'], keep=lambda q: q[:, 0].max() < -.30)
    ring = Round(glove, W, W + T, N, -.002, .040, blur=(1.0, 1.0), hull=True, far=.05)
    g.band(ring, 'GloveStrap', 'Hand.R', 'web', .0165, .0062, .0020, .0018, n=30, rows=1, density=.8)
    g.put(slab(rr(13, 13.5, 2, 2), 0, .0026), 'GloveTab', 'Hand.R', 'lime', Bend(ring, 28, .0165, lift=.0030).spot(), bevel=.0006, density=.8)

    def on_back(p, depth=.05):
        hit = glove.ray(p + N * depth, -N, depth * 1.4)
        return p + N * (depth - hit)
    for k, n in enumerate(('Index', 'Middle', 'Ring', 'Little')):
        p = on_back(np.array(rig.BONES[n + 'Proximal.R'][1]) + T * .001)
        q = on_back(np.array(rig.BONES[n + 'Proximal.R'][1]) - T * .010)
        up = unit(p - q)
        out = unit(N - up * (N @ up))
        w = 10.4 if n != 'Little' else 9.2
        g.put(loft([(rr(w, 14.5, 2.2, 2), 0), (rr(w, 14.5, 2.2, 2), .0020), (rr(w - 3, 10.5, 1.6, 2), .0044)]), 'Knuckle' + n, 'Hand.R', 'lime', At(p + out * .0010, out, up), density=.9, angle=24.0)
    p = on_back(W + T * .031 + np.array((0, -.001, 0)))
    q = on_back(W + T * .021 + np.array((0, -.001, 0)))
    up = unit(p - q)
    out = unit(N - up * (N @ up))
    g.put(loft([(mm([(-10, -11), (10, -11), (14, 0), (9, 11), (-9, 11), (-14, 0)]), 0), (mm([(-10, -11), (10, -11), (14, 0), (9, 11), (-9, 11), (-14, 0)]), .0024),
                (mm([(-8, -8.6), (8, -8.6), (11, 0), (7, 8.6), (-7, 8.6), (-11, 0)]), .0042)]), 'GlovePlate', 'Hand.R', 'shell', At(p + out * .0010, out, up), density=1.4, angle=24.0)


# ---------------------------------------------------------------- 脚: ストックホルダーの装着具・ひざの支え・テーピング・靴の留め具

def legs(g, P):
    left = Surface(P, ['SR_Socks', 'SR_Body'], keep=lambda q: q[:, 0].min() > 0 and q[:, 2].max() < .60)
    p0, p1 = np.array((.0905, .040, .088)), np.array((.0782, -.012, .487))
    ring = Round(left, p0, p1, LEFT, .024, .290, blur=(1.6, 1.6), far=.12)
    b = 'LowerLeg.L'
    fwd = -HOLDER_FORWARD
    # 下に着ける筒と、上下のふち
    top, low = .262, .036
    g.band(ring, 'DockSleeve', b, 'web', (top + low) / 2, (top - low) / 2, .0024, .0010, n=40, rows=11, edge=.0016)
    for i, z in enumerate((low + .004, top - .004)):
        g.band(ring, f'DockHem{i}', b, 'rubber', z, .0052, .0040, .0006, n=40, rows=1, density=.6)
        a = np.arange(0, 360, 9)
        g.pipe(ring.at(a, z + (.0088 if i == 0 else -.0088), .0036), .0016, f'DockLight{i}', b, 'light', 5, True, density=.4)
    # 外側の殻（上と下は帯の色の板）
    shell = Bend(ring, fwd, .150, lift=.0030)
    outline = mm([(-30, -72), (30, -72), (43, -58), (46, -10), (43, 34), (30, 66), (12, 80), (-12, 80), (-30, 66), (-43, 34), (-46, -10), (-43, -58)])
    g.put(cut(slab(outline, -.0004, .0052), .036, 1), 'DockShell', b, 'shell', shell, bevel=.0012, step=.011, density=1.5)
    g.put(slab(mm([(-20, 62), (20, 62), (26, 74), (8, 94), (-8, 94), (-26, 74)]), .0030, .0084), 'DockCrest', b, 'lime', shell, bevel=.0011, step=.011)
    g.put(slab(mm([(-24, -88), (24, -88), (32, -76), (26, -62), (-26, -62), (-32, -76)]), .0030, .0082), 'DockToe', b, 'metal', shell, bevel=.0011, step=.011)
    for i, (u, v) in enumerate(((-36, -46), (36, -46), (-34, 40), (34, 40))):
        bolt(g, shell.spot(u * MM, v * MM, .0050), f'DockBolt{i}', b, 3.4, 2.4)
    # レールを受ける台と、ストックホルダーを置く向き（表は水平に外へ、上はまっすぐ上へ向ける）
    t = math.radians(HOLDER_FORWARD)
    d = np.array((math.cos(t), -math.sin(t), 0))
    zc = HOLDER_Z
    sc = (zc - p0[2]) / ring.z[2]
    near = [ring.at(ring.turn(fwd, u, sc), sc + v, .0052 + .0030) @ d for u in (-.013, 0, .013) for v in (-.014, 0, .014)]
    face = max(near)
    k = HOLDER_SCALE * MM
    axis = ring.o + ring.z * sc
    base = axis + d * (face - axis @ d)
    base[2] = zc
    seat = At(base, d, UP)
    g.put(slab(rr(35 * HOLDER_SCALE, 31 * HOLDER_SCALE, 4, 2), -.0085, .0034), 'DockBase', b, 'metal', seat, bevel=.0012)
    g.put(frame2d(rr(48 * HOLDER_SCALE, 44 * HOLDER_SCALE, 7, 2), rr(38 * HOLDER_SCALE, 34 * HOLDER_SCALE, 4, 2), -.0085, -.0004), 'DockSeat', b, 'rubber', seat, bevel=.0010, density=.8)
    x = np.cross(UP, d)
    at = base + d * (.0034 - .0016 + RAIL * k) + x * (-MOUNT[0] * k) - UP * (MOUNT[1] * k)
    socket = np.eye(4)
    socket[:3, :4] = np.stack([x, UP, d, at], 1)
    # 後ろへ回す帯と留め具
    for i, z in enumerate((.074, .222)):
        g.band(ring, f'DockStrap{i}', b, 'rubber', z, .0085, .0024, .0024, n=40, rows=1, density=.8)
        buckle(g, Bend(ring, 78, z, lift=.0044).spot(), f'DockBuckle{i}', b, 25, 21)
        webbing_end(g, Bend(ring, 108, z, roll=90, lift=.0050).spot(), f'DockEnd{i}', b, 24, 7.4)
    # ふくらはぎの後ろの放熱のひれと、そこへ走る 2 本の線
    fin = Bend(ring, 90, .150, lift=.0036, stiff=True).spot()
    g.put(slab(rr(32, 74, 6, 2), -.004, .0070), 'DockVent', b, 'rubber', fin, bevel=.0014)
    for i in range(5):
        g.put(slab(mm([(-13, -26 + 13 * i - 2.6), (13, -26 + 13 * i - 2.6), (13, -26 + 13 * i + 2.0), (-13, -26 + 13 * i + 2.0)]), .0060, .0125), f'DockFin{i}', b, 'metal', fin, bevel=.0007, density=.7)
    g.put(slab(rr(3.2, 62, 1.2, 1), .0066, .0138), 'DockVentLight', b, 'light', fin, density=.5)
    for i, (z0, z1, lift, mat) in enumerate(((.170, .182, .0088, 'lime'), (.156, .168, .0080, 'rubber'))):
        q = np.linspace(0, 1, 12)
        a = -2 + (76 + 2) * q
        z = z0 + (z1 - z0) * q + .010 * np.sin(q * math.pi)
        g.pipe(ring.at(a, z, lift + .003 * np.sin(q * math.pi)), .0027, f'DockCable{i}', b, mat, 7, density=.6)

    # 右のひざの支え
    right = Surface(P, ['SR_Body'], keep=lambda q: q[:, 0].max() < 0 and q[:, 2].max() < .72)
    knee = Round(right, (-.0790, -.006, .400), (-.0790, -.008, .600), -LEFT, .010, .190, blur=(1.4, 1.4), far=.10)
    skin = ('skin', 'SR_Body')
    lo, hi = .036, .146
    g.band(knee, 'KneeSleeve', skin, 'web', (lo + hi) / 2, (hi - lo) / 2, .0020, .0006, n=40, rows=10, edge=.0014)
    for i, z in enumerate((lo + .004, hi - .004)):
        g.band(knee, f'KneeHem{i}', skin, 'lime', z, .0046, .0034, .0008, n=40, rows=1, density=.6)
    front = 62.0
    plate = Bend(knee, front, .090, lift=.0032)
    f = ('spot', tuple(plate.spot().o), 'SR_Body')
    g.put(slab(mm([(-20, -34), (20, -34), (31, -20), (31, 16), (18, 36), (-18, 36), (-31, 16), (-31, -20)]), -.0004, .0060), 'KneePlate', f, 'shell', plate, bevel=.0014, step=.011, density=1.5)
    g.put(slab(mm([(-13, -22), (0, -14), (13, -22), (13, -13), (0, -5), (-13, -13)]), .0056, .0080), 'KneeMark0', f, 'lime', plate, bevel=.0005, step=.013, density=.8)
    g.put(slab(mm([(-13, -6), (0, 2), (13, -6), (13, 3), (0, 11), (-13, 3)]), .0056, .0080), 'KneeMark1', f, 'rubber', plate, bevel=.0005, step=.013, density=.8)
    for i, (u, v) in enumerate(((-23, -18), (23, -18), (0, 27))):
        bolt(g, plate.spot(u * MM, v * MM, .0058), f'KneeBolt{i}', f, 2.8, 1.8)

    # 右のふくらはぎのテーピング（貼った布なので、とても薄い）
    calf = Round(right, (-.0905, .040, .088), (-.0782, -.012, .487), -LEFT, .100, .360, da=3.0, ds=.004, blur=(0, 0), far=.12)
    for i, (a, z, roll, mat) in enumerate(((-34, .232, 15, 'turq'), (-20, .226, -15, 'lime'))):
        g.put(cut(slab(rr(25, 150, 9, 3), 0, .0005), .012, 1), f'Tape{i}', skin, mat, Bend(calf, a, z, roll=roll, lift=.0010 + .0006 * i), step=.0085, density=.9)

    # 靴: かかとの留め具と、ひもに通した計測チップ
    for side, sg in (('L', 1), ('R', -1)):
        shoe = Surface(P, ['SR_Shoe_' + side])
        heel = Round(shoe, (sg * .0850, .056, .010), (sg * .0850, .056, .090), BACK, .004, .070, blur=(1.4, 1.2), hull=True, far=.10)
        fb = 'Foot.' + side
        g.band(heel, 'HeelClip' + side, fb, 'shell', lambda a: .034 + .010 * math.cos(math.radians(a)), .0085, .0034, .0008, n=17, span=(-82, 82), rows=1, density=1.1)
        g.put(slab(mm([(-5, -9), (5, -9), (6.5, 6), (0, 13), (-6.5, 6)]), 0, .0044), 'HeelMark' + side, fb, 'orange', Bend(heel, 0, .043, lift=.0040).spot(), bevel=.0009, density=.9)
    shoe = Surface(P, ['SR_Shoe_R'])
    q = np.array((-.1000, -.050, .30))
    hit = shoe.ray(q, (0, 0, -1), .3)
    q = q - UP * hit
    n = unit((-.10, -.42, 1.0))
    chip = At(q + n * .0030, n, (0, 1, .5), 0)
    g.put(slab(mm([(-13, -7), (-10, -10), (10, -10), (13, -7), (13, 7), (10, 10), (-10, 10), (-13, 7)]), -.0020, .0036), 'LaceChip', 'Foot.R', 'rubber', chip, bevel=.0010, density=1.4)
    g.put(slab(rr(16, 10, 2, 2), .0034, .0046), 'LaceChipFace', 'Foot.R', 'lime', chip, density=1.2)
    return socket


def design(P):
    g = Gear()
    chains = {}
    head(g, P)
    waist(g, P, chains)
    coat(g, P)
    arms(g, P)
    socket = legs(g, P)
    return g, dict(socket=socket, chains=chains)


def add_bones(chains):
    """吹き流しなどの揺れる骨を、rig.BONES に足す（この作業の中だけ）。"""
    import rig
    for name, (parent, points) in chains.items():
        for i in range(len(points) - 1):
            h, t = np.array(points[i], float), np.array(points[i + 1], float)
            up = np.array((0, -1.0, 0)) if abs(unit(t - h)[1]) < .8 else UP
            rig.BONES[f'{name}{i + 1}'] = (parent if i == 0 else f'{name}{i}', tuple(h), tuple(t), tuple(up))


# ---------------------------------------------------------------- 仮の色で撮る（形を決めるとき）

COLORS = dict(shell=('F2F4FA', 'B4BCDA'), web=('30354A', '181B2A'), rubber=('20232C', '101218'), metal=('8A93A8', '454C66'), gold=('E8BE6A', '9A6A34'), lime=('C6F20C', '78B80A'),
              turq=('10D8C8', '0592A2'), lens=('16C8D0', '0A7E9A'), light=('66FFF0', '66FFF0'), orange=('FF7A1C', 'C04810'), card=('FFFFFF', 'C8CCE4'), bottle=('8CEFE6', '2FA8B0'),
              dial=('FBF8EE', 'C8C2C0'), screen=('10202C', '10202C'), cloth=('FFFFFF', 'CBCFE8'), patch=('2A2F42', '161926'), reflect=('EEF2F8', 'AEB8D2'), glove=('2C3142', '171A28'))


def body(P, tex):
    """身体の部品と骨組み（確認の撮影用）。"""
    import build
    import scene as S
    S.reset()
    S.toon_group()
    cols, objs = {}, []
    for cn, names in build.COLLECTIONS:
        cols[cn] = S.collection(cn)
        for n in names:
            if n in P:
                objs.append(S.to_object(P[n], cols[cn], tex, build.LINE.get(n, .0011)))
    light = S.lights(cols['07_LIGHTS_CAMERAS'])
    S.key_dir(light, 16, 38)
    S.setup((640, 640), 6)
    import rig
    for o in objs:
        for k in (o.data.shape_keys.key_blocks if o.data.shape_keys else []):
            if k.name != 'Basis':
                k.value = rig.FACES['smile'].get(k.name, 0)
    return S, cols, objs, light


def plain(g, S):
    """部品を、材質ごとの仮の 1 色で見せる物にする。"""
    o = g.to_object(g.parts, 'SR_Gear', uv=False)
    me = o.data
    line = bpy.data.materials.new('G_line')
    line.use_nodes = True
    line.node_tree.nodes.clear()
    e, out = line.node_tree.nodes.new('ShaderNodeEmission'), line.node_tree.nodes.new('ShaderNodeOutputMaterial')
    e.inputs['Color'].default_value = S.lin('14161F')
    line.node_tree.links.new(e.outputs[0], out.inputs[0])
    line.use_backface_culling = True
    for n in g.mats:
        m = bpy.data.materials.new('G_' + n)
        m.use_nodes = True
        N, L = m.node_tree.nodes, m.node_tree.links
        N.clear()
        q, out, geo = N.new('ShaderNodeGroup'), N.new('ShaderNodeOutputMaterial'), N.new('ShaderNodeNewGeometry')
        q.node_tree = S.toon_group()
        q.inputs['Base'].default_value, q.inputs['Shade'].default_value = S.lin(COLORS[n][0]), S.lin(COLORS[n][1])
        q.inputs['Edge'].default_value, q.inputs['Soft'].default_value = (-1.0 if n in ('light', 'screen') else .30), .03
        L.new(geo.outputs['Normal'], q.inputs['Normal'])
        L.new(q.outputs[0], out.inputs[0])
        m.use_backface_culling = True
        me.materials.append(m)
    me.materials.append(line)
    me.polygons.foreach_set('material_index', np.concatenate([p.mi for p in g.parts]))
    md = o.modifiers.new('Line', 'SOLIDIFY')
    md.thickness, md.offset, md.use_flip_normals, md.use_rim, md.material_offset = .0010, 1, True, False, len(g.mats)
    md.use_quality_normals = False
    return o


def attach(o, g, parts, P, arm):
    """部品 parts の骨の重みを付けて、骨組みにつなぐ。"""
    cache = {}

    def surfaces(names):
        if names not in cache:
            cache[names] = Surface(P, names)
        return cache[names]
    total, at = {}, 0
    n = len(o.data.vertices)
    for p in parts:
        for b, w in g.weights(p, surfaces, None).items():
            total.setdefault(b, np.zeros(n))[at:at + len(p.co)] = w
        at += len(p.co)
    for b, w in total.items():
        q = o.vertex_groups.new(name=b)
        for x in np.unique(np.round(w[w > 1e-3], 3)):
            q.add(np.nonzero(np.abs(np.round(w, 3) - x) < 1e-6)[0].tolist(), float(x), 'REPLACE')
    md = o.modifiers.new('Armature', 'ARMATURE')
    md.object = arm
    o.modifiers.move(len(o.modifiers) - 1, 0)
    o.parent = arm


def holder(socket, arm):
    """確認の撮影用に、ストックホルダーを置く所へ置く。"""
    from mathutils import Matrix
    with bpy.data.libraries.load(HOLDER) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith('SH_') or n == 'StockHolder']
    world = Matrix(np.asarray(socket).tolist()) @ Matrix.Scale(HOLDER_SCALE / 1000, 4) @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
    root = bpy.data.objects.new('HolderRoot', None)
    bpy.context.scene.collection.objects.link(root)
    for q in dst.objects:
        if q is not None:
            bpy.context.scene.collection.objects.link(q)
    for q in dst.objects:
        if q is not None and q.parent is None:
            q.matrix_world = world @ q.matrix_world
            q.parent = root
            q.matrix_parent_inverse.identity()
    root.parent, root.parent_type, root.parent_bone = arm, 'BONE', 'LowerLeg.L'
    bpy.context.view_layer.update()
    b = arm.data.bones['LowerLeg.L']
    root.matrix_parent_inverse = (arm.matrix_world @ b.matrix_local @ Matrix.Translation((0, b.length, 0))).inverted()


VIEWS = {n: (a, .84, 760, (820, 1300), 1.0, 0, 0) for n, a in (('t0', 0), ('t45', 45), ('t90', 90), ('t135', 135), ('t180', 180), ('t225', 225), ('t270', 270), ('t315', 315))}
VIEWS |= dict(h0=(0, 1.47, 2300, (800, 720), 1.47, 0, 0), h45=(45, 1.47, 2300, (800, 720), 1.5, 0, 0), h90=(90, 1.47, 2300, (800, 720), 1.47, 0, 0), h135=(135, 1.47, 2300, (800, 720), 1.5, 0, 0),
              h180=(180, 1.47, 2300, (800, 720), 1.47, 0, 0), h270=(270, 1.47, 2300, (800, 720), 1.47, 0, 0), h315=(315, 1.47, 2300, (800, 720), 1.5, 0, 0),
              b0=(0, .90, 2100, (900, 720), 1.0, 0, 0), b90=(90, .92, 2100, (900, 720), 1.0, 0, 0), b150=(150, .92, 2100, (900, 720), 1.05, 0, 0), b180=(180, .92, 2100, (900, 720), 1.0, 0, 0),
              b225=(225, .92, 2100, (900, 720), 1.05, 0, 0), b270=(270, .92, 2100, (900, 720), 1.0, 0, 0), b315=(315, .90, 2100, (900, 720), 1.0, 0, 0),
              d0=(0, .21, 2700, (720, 900), .3, .085, 0), d62=(62, .21, 2700, (720, 900), .3, .085, .02), d90=(90, .21, 2700, (720, 900), .3, .085, .02), d160=(160, .21, 2700, (720, 900), .3, .085, .02),
              d250=(250, .21, 2700, (720, 900), .3, .085, .02),
              k270=(270, .42, 1900, (800, 900), .5, -.08, 0), k330=(330, .42, 1900, (800, 900), .5, -.08, 0), k220=(220, .42, 1900, (800, 900), .5, -.08, 0),
              w0=(0, .76, 1900, (900, 720), .85, 0, 0), w45=(45, .76, 1900, (900, 720), .85, 0, 0), w90=(90, .76, 1900, (900, 720), .85, 0, 0), w270=(270, .76, 1900, (900, 720), .85, 0, 0),
              w315=(315, .76, 1900, (900, 720), .85, 0, 0), a40=(40, .98, 2100, (900, 900), 1.0, .24, 0), a80=(80, .98, 2100, (900, 900), 1.0, .24, 0), a320=(320, .86, 2100, (900, 900), .95, -.3, 0))


def shots(S, out, names, prefix='', light=None):
    for n in names:
        a, z, ppm, res, cz, cx, cy = VIEWS[n]
        if light is not None:
            S.key_dir(light, 16 - a, 38)
        S.render(os.path.join(out, f'{prefix}{n}.png'), S.turn_camera(a, z, ppm, res, cz=cz, cx=cx, cy=cy), res, 6)
        print('撮った', os.path.join(out, f'{prefix}{n}.png'), flush=True)


def parts_of(work):
    """仕上がった身体の部品（1 回作ったら、作業フォルダに残して使い回す）。"""
    p = os.path.join(work, 'P.pkl')
    if not os.path.exists(p):
        import build
        import rig
        P = build.all_parts()
        rig.apply(P)
        with open(p, 'wb') as f:
            pickle.dump(P, f)
    with open(p, 'rb') as f:
        P = pickle.load(f)
    import balance
    import rig
    balance.settle(P, rig.BONES)            # 部品は仕上げ済み。骨だけを、仕上げの比率（頭・靴）に合わせる
    return P


HOLDER = os.path.abspath(os.path.join(HERE, '..', '..', '..', 'Art', 'StockHolder', 'StockHolder.blend'))
TEX = os.path.abspath(os.path.join(HERE, '..', '..', '..', 'Assets', '_Project', 'Models', 'Characters', 'StormRunner', 'Textures'))


SIZE = 2048
SWING = ('Streamer', 'Charm', 'Carabiner', 'Entry', 'MetalTag')        # 揺れる部品（ほかの部品の面を隠すと考えない）
# 絵の細かさの倍率。文字や目盛りを描く部品は細かく、模様のない部品は粗く
FINE = dict(BagPlate=1.7, EntryCard=1.7, Card=1.6, WatchFace=2.0, DialFace=1.6, VisorLens=1.15, Badge0=1.4, Badge1=1.4, CharmHead=1.3,
            KneeSleeve=.8, DockSleeve=.8, BagPad=.4, VisorPad=.5, PodPadL=.5, PodPadR=.5, DockSeat=.6, DockVent=.8, Glove=.8)


def triangles(p):
    """面を三角に割って、角ごとの、絵の座標と元の座標（m）を返す。輪をまたぐ面は、元の座標も 1 周ぶん先へ送る。"""
    local = p.local[p.loop_vert].copy()
    if getattr(p, 'turn', None):
        local[:, 0] += np.where(np.abs(p.uv_flat - local[:, 0]) > p.turn / 2, p.turn, 0) if hasattr(p, 'uv_flat') else 0
    ids = []
    for s, t in zip(p.poly_start, p.poly_total):
        ids += [(s, s + k, s + k + 1) for k in range(1, t - 1)]
    ids = np.array(ids)
    return p.uv[ids], local[ids]


def bake(work, P):
    """形を組み、見えない面を消し、絵の置き場所を決めて、塗るための情報を作業フォルダに書く。"""
    import bakekit
    mk.reset()
    g, info = design(P)
    before = g.triangles()
    g.cull(clear=[p.name for p in g.parts if p.name.startswith(SWING)], rays=24)
    print('三角', before, '→', g.triangles(), '部品', len(g.parts), flush=True)
    for p in g.parts:
        p.density *= FINE.get(p.name, 1.0)
        if getattr(p, 'turn', None):
            p.uv_flat = bakekit._strip(p)[:, 0]
    scale = bakekit.unwrap(g, margin=.0015, angle=58.0)
    maps = bakekit.bake(g, SIZE, 20, lo=(-.6, -.6, -.1), span=1.8, reach=(.045, .0050, .0016), corner=.0008, apart=.5)
    uv, local, owner = [], [], []
    for i, p in enumerate(g.parts):
        a, b = triangles(p)
        uv.append(a)
        local.append(b)
        owner.append(np.full(len(a), i, np.int16))
    np.savez(os.path.join(work, 'gear_maps.npz'), names=[p.name for p in g.parts], turn=[(getattr(p, 'turn', None) or 0) * 1000 for p in g.parts], mats=[g.mats[int(p.mi[0])] for p in g.parts], scale=scale,
             tri_uv=np.concatenate(uv), tri_local=np.concatenate(local), tri_part=np.concatenate(owner),
             **{k: maps[k] for k in ('pid', 'cover', 'pos', 'nor', 'ao', 'cav', 'edge')})
    with open(os.path.join(work, 'gear.pkl'), 'wb') as f:
        pickle.dump(dict(parts=g.parts, mats=g.mats, bind=g.bind, info=info, scale=scale), f)


def load(work):
    with open(os.path.join(work, 'gear.pkl'), 'rb') as f:
        d = pickle.load(f)
    g = Gear()
    g.parts, g.mats, g.bind = d['parts'], d['mats'], d['bind']
    return g, d['info']


def is_light(p, g):
    return g.mats[int(p.mi[0])] == 'light'


def dressed(g, S, tex):
    """絵を貼った小物（光る線は別の物）。"""
    made = []
    for name, parts in (('SR_Gear', [p for p in g.parts if not is_light(p, g)]), ('SR_GearLight', [p for p in g.parts if is_light(p, g)])):
        o = g.to_object(parts, name)
        o['parts'] = [p.name for p in parts]
        for q in (finish(S, name, tex), line(S)):
            o.data.materials.append(q)
        if name == 'SR_Gear':
            md = o.modifiers.new('Line', 'SOLIDIFY')
            md.thickness, md.offset, md.use_flip_normals, md.use_rim, md.material_offset, md.use_quality_normals = .0010, 1, True, False, 1, False
        made.append((o, parts))
    return made


def line(S):
    m = bpy.data.materials.get('M_SR_Line_Gear')
    if m is None:
        m = bpy.data.materials.new('M_SR_Line_Gear')
        m.use_nodes = True
        N = m.node_tree.nodes
        N.clear()
        e, out = N.new('ShaderNodeEmission'), N.new('ShaderNodeOutputMaterial')
        e.inputs['Color'].default_value = S.lin('14161F')
        m.node_tree.links.new(e.outputs[0], out.inputs[0])
        m.use_backface_culling = True
    return m


def finish(S, name, tex):
    m = bpy.data.materials.new('M_' + name)
    m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    N.clear()
    q, out, geo = N.new('ShaderNodeGroup'), N.new('ShaderNodeOutputMaterial'), N.new('ShaderNodeNewGeometry')
    q.node_tree = S.toon_group()
    L.new(geo.outputs['Normal'], q.inputs['Normal'])
    L.new(q.outputs[0], out.inputs[0])
    if name == 'SR_GearLight':
        q.inputs['Base'].default_value = q.inputs['Shade'].default_value = S.lin('66FFF0')
        q.inputs['Edge'].default_value = -1.0
    else:
        for suffix, socket in (('BaseColor', 'Base'), ('ShadeColor', 'Shade')):
            t = N.new('ShaderNodeTexImage')
            t.image = bpy.data.images.load(os.path.join(tex, f'T_SR_Gear_{suffix}.png'), check_existing=True)
            L.new(t.outputs['Color'], q.inputs[socket])
        q.inputs['Edge'].default_value, q.inputs['Soft'].default_value = .30, .03
    m.use_backface_culling = True
    return m


# ---------------------------------------------------------------- 書き出す

SOCKET = 'SOCKET_StockHolder'
# 揺れ: かたさ, 重力, 抵抗, 当たりの半径, 基準の骨。試合での値（StormRunnerModelBuilder の Match.Hairs）と同じ
SWAY = dict(StreamerA=(.25, .55, .35, .006, 'Hips'), StreamerB=(.30, .50, .35, .006, 'Hips'), TagCord=(.30, .60, .35, .006, 'Hips'), Charm=(.45, .45, .35, .012, 'Hips'))
# 吹き流しと札が入り込まない所（骨, 骨の付け根からの両端（m）, 半径）: 腰・もも・ふくらはぎ・かばん
BODIES = [('Hips', (.050, 0, .020), (-.050, 0, .020), .118)] \
    + [('UpperLeg' + s, (0, 0, -.020), (0, -.010, -.290), .082) for s in ('.L', '.R')] + [('LowerLeg' + s, (0, 0, 0), (0, .040, -.330), .056) for s in ('.L', '.R')] \
    + [('Spine', (.060, .148, .062), (-.060, .148, .062), .052)]


def triangulate(o):
    """三角の網に作り直す（角ごとの法線と絵の座標はそのまま）。"""
    me = o.data
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    pick, vert = np.empty(n * 3, np.int32), np.empty(len(me.loops), np.int32)
    me.loop_triangles.foreach_get('loops', pick)
    me.loops.foreach_get('vertex_index', vert)
    co, nn, uv = np.empty(len(me.vertices) * 3, np.float32), np.empty(len(me.loops) * 3, np.float32), np.empty(len(me.loops) * 2, np.float32)
    me.vertices.foreach_get('co', co)
    me.corner_normals.foreach_get('vector', nn)
    me.uv_layers['UVMap'].data.foreach_get('uv', uv)
    t = bpy.data.meshes.new(me.name)
    t.from_pydata(co.reshape(-1, 3).tolist(), [], vert[pick].reshape(-1, 3).tolist())
    t.uv_layers.new(name='UVMap').data.foreach_set('uv', uv.reshape(-1, 2)[pick].ravel())
    t.polygons.foreach_set('use_smooth', np.ones(n, bool))
    t.update()
    t.normals_split_custom_set(nn.reshape(-1, 3)[pick].tolist())
    name = me.name
    o.data = t
    bpy.data.meshes.remove(me)
    t.name = name
    return n


def thickness(p):
    """輪郭線の太さの割合。小さな部品ほど細くする（離れて見たときに、線だけで黒くつぶれないように）。"""
    return float(np.clip(.30 + .70 * np.sort(np.ptp(p.local, axis=0))[1] / .040, .30, 1))


def worn(g, P, arm, col):
    """小物の網 2 つ（本体と、光る線）を作り、骨組みにつなぐ。頂点の色は、赤 = 輪郭線の太さ、緑 = 影の出にくさ（身体の部品と同じ）。"""
    objs = []
    for name in ('SR_Gear', 'SR_GearLight'):
        parts = [p for p in g.parts if is_light(p, g) == (name == 'SR_GearLight')]
        o = g.to_object(parts, name)
        for c in list(o.users_collection):
            c.objects.unlink(o)
        col.objects.link(o)
        n = triangulate(o)
        me = o.data
        me.materials.append(bpy.data.materials.get('M_' + name) or bpy.data.materials.new('M_' + name))
        thick = np.concatenate([np.full(len(p.co), 0 if name == 'SR_GearLight' else thickness(p)) for p in parts])
        vert = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get('vertex_index', vert)
        vc = np.stack([thick, np.zeros_like(thick), np.zeros_like(thick), np.ones_like(thick)], 1).astype(np.float32)
        me.color_attributes.new('SR_Mask', 'FLOAT_COLOR', 'CORNER').data.foreach_set('color', vc[vert].ravel())
        attach(o, g, parts, P, arm)
        print('  ', name, '部品', len(parts), '頂点', len(me.vertices), '三角', n)
        objs.append(o)
    return objs


def mark(socket):
    """ストックホルダーを付ける所の目印（Z = 表、Y = 上）。"""
    from mathutils import Matrix
    e = bpy.data.objects.new(SOCKET, None)
    e.empty_display_type, e.empty_display_size = 'ARROWS', .04
    bpy.context.scene.collection.objects.link(e)
    e.matrix_world = Matrix(np.asarray(socket).tolist())
    return e


def export_fbx(work, P, path):
    """Unity 用: 身体と同じ骨組みに小物だけを付けた FBX。"""
    import export as X
    import scene as S
    S.reset()
    g, info = load(work)
    arm = S.armature(S.collection('05_RIG'), [])
    objs = worn(g, P, arm, S.collection('05_GEAR'))
    for pb in arm.pose.bones:
        for c in list(pb.constraints):
            pb.constraints.remove(c)
        pb.matrix_basis.identity()
    mark(info['socket'])
    X.upright(arm, objs)
    X.fbx(path, arm, objs, SOCKET)


def toon_holder(socket, col, arm, tex):
    """VRM 用のストックホルダー: 1 つの網にまとめ、金属も塗り分けの絵にする（ビューワーには金属が映す景色がなく、黒く見えるため）。"""
    from mathutils import Matrix
    with bpy.data.libraries.load(HOLDER) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith('SH_') and n != 'SH_Core_Glass']
    for q in dst.objects:
        col.objects.link(q)
    bpy.context.view_layer.update()
    world = Matrix(np.asarray(socket).tolist()) @ Matrix.Scale(HOLDER_SCALE / 1000, 4) @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
    deps = bpy.context.evaluated_depsgraph_get()
    co, nn, uv, tri, at = [], [], [], [], 0
    for q in dst.objects:
        me = bpy.data.meshes.new_from_object(q.evaluated_get(deps), depsgraph=deps)
        me.transform(world @ q.matrix_world)
        me.calc_loop_triangles()
        n = len(me.loop_triangles)
        pick, vert = np.empty(n * 3, np.int32), np.empty(len(me.loops), np.int32)
        me.loop_triangles.foreach_get('loops', pick)
        me.loops.foreach_get('vertex_index', vert)
        a, b, c = np.empty(len(me.vertices) * 3, np.float32), np.empty(len(me.loops) * 3, np.float32), np.empty(len(me.loops) * 2, np.float32)
        me.vertices.foreach_get('co', a)
        me.corner_normals.foreach_get('vector', b)
        me.uv_layers[0].data.foreach_get('uv', c)
        co.append(a.reshape(-1, 3))
        nn.append(b.reshape(-1, 3)[pick])
        uv.append(c.reshape(-1, 2)[pick])
        tri.append(vert[pick] + at)
        at += len(co[-1])
        bpy.data.meshes.remove(me)
    for q in dst.objects:
        bpy.data.objects.remove(q)
    me = bpy.data.meshes.new('SR_Holder')
    me.from_pydata(np.concatenate(co).tolist(), [], np.concatenate(tri).reshape(-1, 3).tolist())
    me.uv_layers.new(name='UVMap').data.foreach_set('uv', np.concatenate(uv).ravel())
    me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool))
    me.update()
    me.normals_split_custom_set(np.concatenate(nn).tolist())
    me.materials.append(bpy.data.materials.new('M_SR_Holder'))
    o = bpy.data.objects.new('SR_Holder', me)
    col.objects.link(o)
    o.vertex_groups.new(name='LowerLeg.L').add(range(len(me.vertices)), 1.0, 'REPLACE')
    md = o.modifiers.new('Armature', 'ARMATURE')
    md.object, o.parent = arm, arm
    return o


def holder_paint(size=1024):
    """ストックホルダーの塗り分けの絵（明るい面・影の面・光る所）。元の絵は Unity の物と同じ。"""
    folder = os.path.abspath(os.path.join(TEX, '..', '..', '..', 'Equipment', 'StockHolder'))

    def read(kind):
        im = bpy.data.images.load(os.path.join(folder, f'StockHolder_{kind}.png'))
        im.colorspace_settings.name = 'Non-Color'
        im.scale(size, size)
        px = np.empty(size * size * 4, np.float32)
        im.pixels.foreach_get(px)
        bpy.data.images.remove(im)
        return px.reshape(size, size, 4)
    base, paint, mask = read('Base')[..., :3], read('Paint')[..., :1], read('Mask')
    core = np.array([int('14D8C6'[q:q + 2], 16) for q in (0, 2, 4)]) / 255
    lit = base * (1 - paint) + core * paint
    lit = np.clip(lit * (1.18 + .10 * mask[..., :1]) + .04, 0, 1)
    out = dict(BaseColor=lit, ShadeColor=lit * np.array((.58, .61, .74)), Glow=lit * mask[..., 2:3])
    made = {}
    for kind, rgb in out.items():
        im = bpy.data.images.new('T_SR_Holder_' + kind, size, size)
        im.pixels.foreach_set(np.concatenate([rgb, np.ones((size, size, 1))], 2).astype(np.float32).ravel())
        im.pack()
        made[kind] = im
    return made


def wear(work, P, tex, source, blend, vrm_out):
    """確認用: 身体の .blend に小物とストックホルダーを付けて、.blend と VRM を書き出す。"""
    import rig
    import scene as S
    import vrm
    from mathutils import Vector as V
    g, info = load(work)
    vrm.enable()
    bpy.ops.wm.open_mainfile(filepath=source)
    arm = bpy.data.objects['SR_Armature']
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    chains = []
    for name, (parent, points) in info['chains'].items():
        bones = [f'{name}{i + 1}' for i in range(len(points) - 1)]
        for n in bones:
            pr, h, t, up = rig.BONES[n]
            b = eb.new(n)
            b.head, b.tail = V(h), V(t)
            b.align_roll(V(up))
            b.parent, b.use_connect = eb[pr], pr in bones
        e = eb.new(name + '_End')
        last = eb[bones[-1]]
        e.head, e.tail = last.tail, last.tail + (last.tail - last.head).normalized() * .02
        e.parent, e.use_connect, e.use_deform = last, True, False
        chains.append((bones + [name + '_End'], SWAY[name]))
    bpy.ops.object.mode_set(mode='OBJECT')
    col = S.collection('05_GEAR')
    gear, light = worn(g, P, arm, col)
    vrm.materials([gear], tex)
    case = toon_holder(info['socket'], col, arm, tex)
    paint = holder_paint()
    for o, glow in ((light, None), (case, paint['Glow'])):
        m = o.data.materials[0]
        t = m.vrm_addon_extension.mtoon1
        t.enabled = True
        x = t.extensions.vrmc_materials_mtoon
        x.shading_toony_factor, x.shading_shift_factor, x.gi_equalization_factor, x.parametric_rim_color_factor = .95, -.25, .9, (0, 0, 0)
        x.outline_width_mode = 'none'
        if glow is None:
            t.pbr_metallic_roughness.base_color_factor = S.lin('66FFF0')
            x.shade_color_factor, t.emissive_factor = S.lin('30D8C8')[:3], S.lin('30B8AC')[:3]
        else:
            t.pbr_metallic_roughness.base_color_texture.index.source = paint['BaseColor']
            x.shade_color_factor = (1, 1, 1)
            x.shade_multiply_texture.index.source = paint['ShadeColor']
            t.emissive_texture.index.source, t.emissive_factor = glow, (1, 1, 1)
    vrm.sway(arm, chains, BODIES)
    for im in bpy.data.images:
        if im.filepath and not im.packed_file:
            im.pack()
    bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=False, do_recursive=True)
    bpy.context.view_layer.objects.active = arm
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
    vrm.export(vrm_out, arm, 3 + len(chains))
    for f in (blend, vrm_out):
        print('EXPORT', os.path.basename(f), os.path.getsize(f) // 1024, 'KB')


def main():
    args = sys.argv[sys.argv.index('--') + 1:]
    step, work = args[0], os.path.abspath(args[1])
    P = parts_of(work)
    if step == 'bake':
        bake(work, P)
    if step in ('fbx', 'wear'):
        add_bones(load(work)[1]['chains'])
        if step == 'fbx':
            export_fbx(work, P, os.path.abspath(args[2]))
        else:
            wear(work, P, *(os.path.abspath(q) for q in args[2:6]))
    if step in ('shape', 'look'):
        S, cols, objs, light = body(P, TEX)
        if step == 'shape':
            g, info = design(P)
            print('部品', len(g.parts), '三角', g.triangles(), flush=True)
            made, names = [(plain(g, S), g.parts)], args[2:]
        else:
            g, info = load(work)
            made, names = dressed(g, S, os.path.abspath(args[2])), args[3:]
        add_bones(info['chains'])
        arm = S.armature(cols['05_RIG'], objs)
        holder(info['socket'], arm)
        for o, parts in made:
            attach(o, g, parts, P, arm)
        arm.hide_render = True
        out = os.path.join(work, 'out')
        os.makedirs(out, exist_ok=True)
        views = {}
        for q in names or ['t45', 't225']:
            name, _, view = q.rpartition(':')
            views.setdefault(name or '1_A', []).append(view)
        for name, some in views.items():
            S.pose(arm, P, name)
            shots(S, out, some, step[0] + '_' + ('' if name == '1_A' else name + '_'), light)


if __name__ == '__main__':
    main()
