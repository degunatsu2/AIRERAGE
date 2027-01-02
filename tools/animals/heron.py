"""アオサギの形（飛んでいる姿勢）。docs/16 6.33。

寸法は実物から（Animal Diversity Web・BTO: 全長 84〜102 cm、翼を広げて 155〜195 cm、体重 1〜2 kg）。ここでは翼を広げて約 1.85 m。
飛ぶときは首を S 字に縮めて頭を肩に引き寄せ、足を尾の後ろへまっすぐ伸ばし、翼を弓なりに曲げる。+X が頭、+Y が左、+Z が上。体の中心が原点。
羽は 1 枚ずつ板で並べる: 初列風切 10 枚（手の骨）・次列風切 17 枚（前腕の骨）・三列風切 5 枚（上腕）・雨おおい 4 段・小翼羽・尾羽 12 枚・飾り羽。
"""

import numpy as np

import sculpt as S
from sculpt import Ball, Tube

NAME = "Heron"
SHOULDER = np.array([0.085, 0.050, 0.050])
ELBOW = np.array([-0.045, 0.205, 0.078])
WRIST = np.array([0.085, 0.430, 0.088])
KNUCKLE = np.array([0.055, 0.545, 0.082])
FINGER = np.array([0.000, 0.640, 0.072])
BONES = {
    "Body": (None, (0, 0, 0), (0.13, 0, 0.01)),
    "NeckBase": ("Body", (0.135, 0, -0.010), (0.215, 0, -0.035)),
    "NeckTop": ("NeckBase", (0.215, 0, -0.035), (0.185, 0, 0.070)),
    "Head": ("NeckTop", (0.205, 0, 0.082), (0.33, 0, 0.075)),
    "Tail": ("Body", (-0.185, 0, 0.010), (-0.36, 0, 0.0)),
    "Leg": ("Body", (-0.110, 0.030, -0.030), (-0.36, 0.022, -0.035)),
    "Foot": ("Leg", (-0.530, 0.020, -0.040), (-0.66, 0.020, -0.045)),
    "Arm": ("Body", tuple(SHOULDER), tuple(ELBOW)),
    "Forearm": ("Arm", tuple(ELBOW), tuple(WRIST)),
    "Hand": ("Forearm", tuple(WRIST), tuple(KNUCKLE)),
    "Tip": ("Hand", tuple(KNUCKLE), tuple(FINGER)),
}
SIDED = ("Leg", "Foot", "Arm", "Forearm", "Hand", "Tip")
STEP = 0.0027
STRAND = 0.003
EYE = np.array([0.258, 0.0165, 0.0905])
EYE_R = 0.0052


def sculpt(step=STEP):
    m = S.Sculpt((-0.72, 0, -0.13), (0.44, 0.68, 0.15), step)
    # 胴: 胸が深く、後ろへ細くなる。
    m.add(Tube([(0.150, 0, -0.012, 0.030, 0.034, 0.036), (0.110, 0, -0.006, 0.058, 0.054, 0.064), (0.040, 0, 0.000, 0.073, 0.058, 0.078), (-0.050, 0, 0.004, 0.071, 0.052, 0.070),
                (-0.130, 0, 0.008, 0.054, 0.038, 0.050), (-0.200, 0, 0.010, 0.035, 0.022, 0.029), (-0.245, 0, 0.008, 0.020, 0.012, 0.015)],
               "Body", 0.02, count=34))
    # 首: 胸から前下へふくらんで折り返し、頭を肩の上へ引き寄せる（S 字）。
    m.add(Tube([(0.095, 0, 0.005, 0.036, 0.036), (0.150, 0, -0.018, 0.034, 0.038), (0.200, 0, -0.040, 0.0275, 0.0330), (0.236, 0, -0.030, 0.0235, 0.0290), (0.238, 0, 0.002, 0.0215, 0.0255),
                (0.212, 0, 0.034, 0.0200, 0.0230), (0.188, 0, 0.060, 0.0190, 0.0210), (0.192, 0, 0.080, 0.0195, 0.0205)],
               ["Body", "NeckBase", "NeckBase", "NeckBase", {"NeckBase": .5, "NeckTop": .5}, "NeckTop", "NeckTop", {"NeckTop": .5, "Head": .5}], 0.012, count=40))
    # 頭とくちばし。
    m.add(Tube([(0.185, 0, 0.084, 0.0170, 0.0170, 0.0175), (0.212, 0, 0.088, 0.0205, 0.0190, 0.0190), (0.240, 0, 0.088, 0.0190, 0.0170, 0.0175), (0.266, 0, 0.084, 0.0140, 0.0125, 0.0125),
                (0.284, 0, 0.081, 0.0105, 0.0100, 0.0095)], "Head", 0.010))
    m.add(Tube([(0.276, 0, 0.0815, 0.0100, 0.0095, 0.0090), (0.310, 0, 0.0795, 0.0078, 0.0085, 0.0078), (0.355, 0, 0.0770, 0.0052, 0.0062, 0.0055), (0.395, 0, 0.0745, 0.0027, 0.0030, 0.0028),
                (0.408, 0, 0.0738, 0.0010, 0.0010, 0.0010)], "Head", 0.004))
    m.cut(Tube([(0.404, 0.006, 0.0738, 0.004, 0.0004), (0.340, 0.011, 0.0765, 0.005, 0.0006), (0.272, 0.014, 0.0790, 0.004, 0.0005)], "Head", 0.0015, side=(0, 1, 0)))   # くちばしの合わせ目
    out = np.array([0.30, 0.90, 0.22])
    out /= np.linalg.norm(out)
    EYE[:] = m.surface((0.258, 0, 0.0885), (0.10, 0.9, 0.18)) - out * EYE_R * 0.55
    m.add(Ball(EYE, EYE_R * 1.16, "Head", 0.004))
    m.cut(Ball(EYE + out * 0.0048, (0.0050, 0.0042, 0.0044), "Head", 0.0010, yaw=-20))
    # 足: すねの羽毛 → かかと → 細い足（後ろへまっすぐ）。
    m.add(Tube([(-0.080, 0.032, -0.030, 0.026, 0.028), (-0.150, 0.030, -0.030, 0.0190, 0.0190), (-0.230, 0.026, -0.032, 0.0105, 0.0105), (-0.290, 0.024, -0.034, 0.0060, 0.0060), (-0.345, 0.022, -0.035, 0.0058, 0.0060),
                (-0.365, 0.022, -0.035, 0.0066, 0.0070), (-0.390, 0.022, -0.036, 0.0046, 0.0052), (-0.460, 0.021, -0.038, 0.0042, 0.0048), (-0.520, 0.020, -0.040, 0.0046, 0.0050), (-0.535, 0.020, -0.040, 0.0058, 0.0056)],
               ["Body", "Leg", "Leg", "Leg", "Leg", "Leg", "Leg", "Leg", {"Leg": .5, "Foot": .5}, "Foot"], 0.012, count=40))
    for a, length in ((-0.20, 0.100), (0.02, 0.118), (0.24, 0.096)):       # 前の 3 本の指（後ろへそろえて伸ばす）
        d = np.array([-np.cos(a), np.sin(a) * 0.7, -0.05])
        b = np.array([-0.533, 0.020 + a * 0.010, -0.0405])
        m.add(Tube([(*(b + d * length * t), r, r) for t, r in ((0, 0.0042), (0.3, 0.0031), (0.34, 0.0036), (0.62, 0.0027), (0.66, 0.0032), (0.9, 0.0024), (1.0, 0.0008))], "Foot", 0.002, count=20))
    m.add(Tube([(-0.533, 0.020, -0.043, 0.0038, 0.0038), (-0.505, 0.018, -0.056, 0.0028, 0.0028), (-0.480, 0.017, -0.063, 0.0008, 0.0008)], "Foot", 0.002, count=12))   # 後ろの指
    # 翼の骨と肉（羽の下に隠れる芯）。前の縁は皮の膜（前翼膜）でつながる。
    m.add(Tube([(*(SHOULDER * (0.5, 0.5, 0.7)), 0.030, 0.034), (*SHOULDER, 0.026, 0.032), (*((SHOULDER + ELBOW) / 2), 0.0180, 0.0250), (*ELBOW, 0.0130, 0.0170)],
               ["Body", "Arm", "Arm", {"Arm": .5, "Forearm": .5}], 0.025, side=(1, 0, 0)))
    m.add(Tube([(*ELBOW, 0.0130, 0.0170), (*((ELBOW * 2 + WRIST) / 3), 0.0130, 0.0160), (*WRIST, 0.0085, 0.0100)], ["Forearm", "Forearm", "Hand"], 0.012, side=(1, 0, 0)))
    m.add(Tube([(*WRIST, 0.0085, 0.0100), (*KNUCKLE, 0.0060, 0.0060), (*(KNUCKLE * 0.4 + FINGER * 0.6), 0.0035, 0.0035)], ["Hand", "Tip", "Tip"], 0.010, side=(1, 0, 0)))
    m.soften(0.005, lambda x, z: (x < 0.13) & (x > -0.20))
    return m


# ---- 羽 ----------------------------------------------------------------------------------------------------------------------

# 羽の絵（atlas）の中の場所: 名前 → (左, 下, 幅, 高さ)。上が先。
ATLAS = {"primary": (0.00, 0.50, 0.125, 0.50), "secondary": (0.125, 0.50, 0.15, 0.50), "tail": (0.275, 0.50, 0.15, 0.50), "greater": (0.425, 0.50, 0.14, 0.50),
         "covert": (0.565, 0.50, 0.14, 0.50), "lining": (0.705, 0.50, 0.14, 0.50), "edge": (0.845, 0.50, 0.14, 0.50), "plume": (0.00, 0.00, 0.06, 0.50), "crest": (0.06, 0.00, 0.05, 0.50), "back": (0.11, 0.00, 0.14, 0.50)}


def feather(root, tip, width, up, kind, bone, droop=0.0, camber=0.12, rows=6, cols=3, twist=0.0, sweep=0.0):
    """羽 1 枚: root から tip へ、幅 width（m）。up は表の向き、droop は先の垂れ（長さに対する割合）、camber は横の反り、sweep は先の後ろへのしなり。"""
    root, tip, up = (np.asarray(a, float) for a in (root, tip, up))
    axis = tip - root
    length = np.linalg.norm(axis)
    axis /= length
    up = up - axis * (up @ axis)
    up /= np.linalg.norm(up)
    side = np.cross(up, axis)
    g = np.zeros((rows + 1, cols, 3))
    uv = np.zeros((rows + 1, cols, 2))
    x0, y0, w, h = ATLAS[kind]
    for i in range(rows + 1):
        t = i / rows
        c = root + axis * (length * t) - up * (droop * length * t ** 2) - side * (sweep * length * t ** 2)
        tw = np.radians(twist) * t
        s = side * np.cos(tw) + up * np.sin(tw)
        for j in range(cols):
            a = j / (cols - 1) * 2 - 1
            g[i, j] = c + s * (a * width / 2) - up * (camber * width * a * a)
            uv[i, j] = (x0 + w * (0.04 + 0.92 * (a + 1) / 2), y0 + h * (0.01 + 0.98 * t))
    v, t, n = S.sheet_mesh(g)
    if (n @ up).mean() < 0:
        t, n = t[:, ::-1], -n
    return {"v": v, "t": t, "n": n, "uv": uv.reshape(-1, 2), "bone": bone, "kind": kind}


def lerp(a, b, t):
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def wing():
    """左の翼の羽（右は写す）。下の段から上の段へ重ねる。"""
    out = []
    rng = np.random.default_rng(11)
    up = np.array([0.0, 0.0, 1.0])
    back = np.array([-1.0, 0.0, -0.05])
    # 初列風切 10 枚: 手の骨から扇の形に開く。外の 4 枚は先が離れて指のように見える。
    for i in range(10):
        t = i / 9
        root = lerp(WRIST + (-0.006, 0.010, -0.002), FINGER + (0, -0.012, 0), t ** 0.9)
        a = np.radians(np.interp(t, [0, 0.35, 0.7, 1], [8, 26, 47, 66]))
        d = np.array([-np.cos(a), np.sin(a), 0.01 - 0.02 * t])
        length = np.interp(t, [0, 0.3, 0.6, 0.85, 1], [0.290, 0.325, 0.345, 0.335, 0.300])
        bone = {"Hand": 1.0} if t < 0.4 else {"Hand": 1 - (t - 0.4) / 0.6, "Tip": (t - 0.4) / 0.6}
        out.append(feather(root, root + d * length, np.interp(t, [0, 0.5, 1], [0.056, 0.050, 0.036]), up + (0, 0, 0), "primary", bone, droop=-0.03, camber=0.10, rows=8, twist=-8, sweep=0.03 * t))
    # 次列風切 17 枚: 前腕から後ろへ。
    for i in range(17):
        t = i / 16
        root = lerp(ELBOW + (-0.004, 0.006, -0.003), WRIST + (-0.008, 0.002, -0.003), t)
        a = np.radians(np.interp(t, [0, 0.5, 1], [-7, -1, 7]) + rng.normal(0, 0.8))
        length = np.interp(t, [0, 0.4, 1], [0.235, 0.245, 0.285])
        out.append(feather(root, root + np.array([-np.cos(a), np.sin(a), -0.035]) * length, 0.050, up, "secondary", {"Forearm": 1.0}, droop=0.05, camber=0.10, rows=6))
    # 三列風切と肩羽: 上腕から後ろへ（体とのすき間を埋める）。
    for i in range(8):
        t = i / 7
        root = lerp(SHOULDER + (-0.035, -0.012, 0.006), ELBOW + (-0.004, 0, -0.001), t)
        length = np.interp(t, [0, 0.5, 1], [0.200, 0.215, 0.230])
        out.append(feather(root, root + np.array([-1, -0.10 + 0.05 * t, -0.07]) * length, 0.058, up, "secondary" if t > 0.55 else "back", {"Arm": 0.75, "Body": 0.25} if t < 0.3 else {"Arm": 1.0}, droop=0.05, rows=5))
    # 雨おおい: 大・中・小の段。前の縁ほど小さく、白っぽい。
    arm = [(SHOULDER, ELBOW, "Arm", 8), (ELBOW, WRIST, "Forearm", 14), (WRIST, KNUCKLE * 0.35 + FINGER * 0.65, "Hand", 8)]
    rows = [("greater", 0.000, 0.0060, 0.125, 0.046), ("covert", 0.006, 0.0095, 0.085, 0.040), ("covert", 0.013, 0.0120, 0.058, 0.034), ("edge", 0.021, 0.0125, 0.040, 0.028)]
    for k, (kind, ahead, high, length, width) in enumerate(rows):
        for s, (a, b, bone, count) in enumerate(arm):
            for i in range(count):
                t = (i + (0.5 if k % 2 else 0.1)) / count
                root = lerp(a, b, t) + (ahead, 0, high)
                out_angle = {"Arm": -6, "Forearm": np.interp(t, [0, 1], [-5, 10]), "Hand": np.interp(t, [0, 1], [14, 62])}[bone] + rng.normal(0, 1.2)
                r = np.radians(out_angle)
                scale = {"Arm": 1.0, "Forearm": 1.0, "Hand": np.interp(t, [0, 1], [1.0, 0.62])}[bone]
                out.append(feather(root, root + np.array([-np.cos(r), np.sin(r), -0.055]) * length * scale, width * scale, up, kind, {bone: 1.0}, droop=0.05, rows=3))
    # 翼の下の面の雨おおい（灰色）。
    for k, (ahead, low, length) in enumerate(((0.004, -0.0085, 0.110), (0.014, -0.0110, 0.065))):
        for a, b, bone, count in arm:
            for i in range(count):
                t = (i + (0.5 if k else 0.1)) / count
                root = lerp(a, b, t) + (ahead, 0, low)
                r = np.radians({"Arm": -6, "Forearm": np.interp(t, [0, 1], [-5, 10]), "Hand": np.interp(t, [0, 1], [14, 62])}[bone])
                scale = np.interp(t, [0, 1], [1.0, 0.62]) if bone == "Hand" else 1.0
                out.append(feather(root, root + np.array([-np.cos(r), np.sin(r), 0.045]) * length * scale, 0.044 * scale, -up, "lining", {bone: 1.0}, droop=0.03, rows=3))
    # 小翼羽（手首の先の 3 枚）。
    for i in range(3):
        root = WRIST + (0.006, 0.012 + 0.006 * i, 0.009 - 0.001 * i)
        out.append(feather(root, root + np.array([-0.62, 0.78, 0.02]) * (0.085 - 0.014 * i), 0.024, up, "greater", {"Hand": 1.0}, rows=3))
    return out


def plumage():
    """翼のほかの羽（左右そろえて返す）: 尾羽・背の長い飾り羽・胸の飾り羽・冠羽。"""
    out = []
    rng = np.random.default_rng(4)
    up = np.array([0.0, 0.0, 1.0])
    for i in range(12):
        t = i / 11 * 2 - 1
        root = np.array([-0.205, 0.016 * t, 0.006 - 0.003 * abs(t)])
        a = np.radians(13 * t)
        out.append(feather(root, root + np.array([-np.cos(a), np.sin(a), -0.03]) * (0.172 - 0.012 * abs(t)), 0.040, up, "tail", {"Tail": 1.0}, droop=0.03, rows=4))
    for s in (1, -1):
        for i in range(9):      # 背の長い飾り羽（肩から腰の上へ垂れる銀灰色）
            t = i / 8
            root = np.array([0.030 - 0.060 * t, s * (0.018 + 0.040 * t), 0.058 - 0.014 * t])
            d = np.array([-1, s * (0.02 + 0.10 * t) + rng.normal(0, 0.02), -0.13 - 0.05 * t])
            out.append(feather(root, root + d * (0.215 - 0.030 * t), 0.030, up + (0, s * 0.5 * t, 0), "plume", {"Body": 1.0}, droop=0.06, rows=5))
        for i in range(3):      # 冠羽（目の後ろから伸びる黒い 2 本ずつの長い羽）
            root = np.array([0.196 - 0.006 * i, s * (0.0125 - 0.002 * i), 0.099 + 0.002 * i])
            d = np.array([-1, s * (0.10 - 0.05 * i), 0.05 + 0.03 * i])
            out.append(feather(root, root + d * (0.125 - 0.030 * i), 0.0085, up + (0, s * 0.6, 0), "crest", {"Head": 1.0}, droop=0.16, camber=0.2, rows=6))
        for i in range(6):      # 胸の下へ垂れる白い飾り羽
            t = i / 5
            root = np.array([0.150 - 0.014 * t, s * (0.005 + 0.024 * t), -0.050 + 0.007 * t])
            d = np.array([-0.97, s * 0.05 * (t - 0.3), -0.20 + 0.05 * t + rng.normal(0, 0.015)])
            out.append(feather(root, root + d * (0.120 - 0.02 * t), 0.014, np.array([0.1, s * (0.3 + 0.5 * t), -1.0]), "plume", {"NeckBase": 0.5, "Body": 0.5}, droop=-0.06, rows=5))
    return out


def feathers():
    left = wing()
    right = []
    for f in left:
        g = dict(f)
        g["v"], g["n"] = f["v"] * (1, -1, 1), f["n"] * (1, -1, 1)
        g["t"] = f["t"][:, ::-1]
        g["bone"] = {(b + ".R" if b in SIDED else b): w for b, w in f["bone"].items()}
        right.append(g)
    for f in left:
        f["bone"] = {(b + ".L" if b in SIDED else b): w for b, w in f["bone"].items()}
    return left + right + plumage()


def extras():
    """(名前, 網) の並び。"""
    return [("Eye", S.ball_mesh(EYE * (1, s, 1), EYE_R, 10, 14, axis=(0.3, s, 0.2))) for s in (1, -1)]


# ---- 色 ----------------------------------------------------------------------------------------------------------------------

BLEND = 0.020
ATTACH = {"Eye": {"Head": 1.0}}
LAY = {"Body": (-1, 0, -0.05), "NeckBase": (-0.3, 0, -0.95), "NeckTop": (-0.25, 0, -0.95), "Head": (-1, 0, 0.05), "Tail": (-1, 0, 0), "Leg": (-1, 0, -0.05), "Foot": (-1, 0, 0),
       "Arm": (-1, 0.1, 0), "Forearm": (-1, 0.1, 0), "Hand": (-0.8, 0.5, 0), "Tip": (-0.6, 0.8, 0)}


def flow(v, n, w, bones):
    """羽毛の向き。首は中心線に沿って、頭から胸へ（S 字に折り返す）。"""
    table = np.array([np.multiply(LAY[b.split(".")[0]], (1, -1 if b.endswith(".R") else 1, 1)) for b in bones], float)
    table /= np.linalg.norm(table, axis=1, keepdims=True)
    return w @ table


def fur(v, n, w, bones):
    return np.zeros(len(v))


def paint(c, P):
    q, n = c.q, c.n
    a = np.abs(q[:, 1])
    s = P.smooth
    fine = P.strands(q, c.flow, 0.0016, 0.014)
    clump = P.strands(q, c.flow, 0.0060, 0.030, seed=0.37)
    # 羽毛のうろこ状の重なり（体の丸い羽）。
    along = q[:, 0] / 0.020 + 0.25 * clump
    across = np.arctan2(q[:, 1], q[:, 2]) * 0.070 / 0.018
    row = np.floor(along)
    cell = np.abs((across + 0.5 * (row % 2)) % 1 - 0.5) * 2
    scale = s(0.0, 0.45, (along - row) - 0.42 * cell ** 2)
    c.put((138, 148, 160))                                                    # 背・脇: 青灰色
    c.put((116, 127, 140), 0.6 * s(0.2, 0.9, n[:, 2]))
    c.put((226, 228, 230), 0.92 * s(0.30, 0.70, -n[:, 2] + 0.10 * clump) * (1 - s(0.10, 0.14, q[:, 0])))
    side = s(0.030, 0.042, a) * (1 - s(0.058, 0.070, a)) * s(0.25, 0.55, -n[:, 2]) * s(-0.16, -0.06, q[:, 0]) * (1 - s(0.05, 0.10, q[:, 0]))
    c.put((34, 36, 42), 0.95 * side)                                          # 腹の両脇の黒い帯
    wing = s(0.075, 0.095, a) * s(0.02, 0.05, q[:, 2])
    c.put((176, 184, 192), 0.8 * wing)
    c.put((238, 238, 236), 0.9 * wing * s(0.35, 0.8, n[:, 0]))                # 翼の前の縁は白い
    c.put((30, 32, 38), 0.95 * s(0.045, 0.06, a) * (1 - s(0.080, 0.10, a)) * s(0.060, 0.085, q[:, 0]) * s(0.2, 0.7, n[:, 0]))   # 翼の曲がり目の黒い斑
    # 首: 白っぽい灰色、前に黒い筋の点線。
    neck = s(0.128, 0.150, q[:, 0])
    c.put((222, 222, 222), neck)
    c.put((196, 194, 196), 0.6 * neck * s(-0.2, 0.7, -n[:, 0] + 0.3 * n[:, 2]))
    dash = s(0.30, 0.62, np.sin(np.arctan2(q[:, 2] - 0.005, q[:, 0] - 0.175) * 26 + np.sign(q[:, 1]) * 1.4 + 0.5 * clump))
    line = (1 - s(0.0030, 0.0062, np.abs(a - 0.0068) + 0.0010 * clump)) * s(0.35, 0.75, n[:, 0] * 0.9 - n[:, 2] * 0.55) * (1 - s(0.040, 0.055, q[:, 2]))
    c.put((28, 29, 34), 0.95 * neck * line * dash)
    # 頭: 白い額とほお、目の上から後ろへ黒い帯（冠羽につながる）。
    head = s(0.056, 0.068, q[:, 2]) * s(0.160, 0.176, q[:, 0])
    c.put((240, 240, 238), head)
    band = s(0.0945, 0.0985, q[:, 2] + 0.06 * (0.245 - q[:, 0])) * s(0.0045, 0.0080, a) * (1 - s(0.246, 0.262, q[:, 0]))
    c.put((26, 27, 32), head * band)
    c.times(1 + 0.045 * np.clip(fine, -2, 2) + 0.05 * np.clip(clump, -2, 2))
    c.times(np.where((q[:, 0] < 0.13) & (a < 0.085), 0.86 + 0.14 * scale, 1))
    # くちばし: 黄〜だいだい、上の縁は褐色。目の前の皮は黄緑。
    bill = s(0.279, 0.284, q[:, 0] - 0.10 * np.clip(0.081 - q[:, 2], -0.01, 0.01)) * (q[:, 2] > 0.05)
    c.put((224, 158, 62), bill)
    c.put((150, 104, 54), 0.65 * bill * s(0.35, 0.9, n[:, 2]))
    c.put((232, 176, 92), 0.5 * bill * s(0.2, 0.8, -n[:, 2]))
    c.put((196, 186, 96), 0.85 * P.near(q, (0.271, 0.010, 0.0845), (0.011, 0.012, 0.0055), 0.5))
    c.put((70, 48, 30), 0.7 * bill * s(0.25, 0.6, 1 - c.ao))
    c.gloss[bill > 0.5] = 0.55
    c.put((30, 28, 28), P.near(q, EYE, (0.0068, 0.009, 0.0066), 0.25))
    # 足: すねは白灰の羽毛、かかとから先は黄褐色の鱗。
    leg = s(0.075, 0.150, -q[:, 0]) * s(0.004, 0.022, -q[:, 2]) * s(0.004, 0.012, a)
    c.put((206, 208, 210), 0.8 * leg * (q[:, 0] > -0.30))
    bare = s(0.275, 0.300, -q[:, 0]) * (q[:, 2] < 0.0)
    c.put((126, 108, 74), bare)
    c.put((92, 78, 56), 0.55 * bare * s(0.3, 0.9, n[:, 2]))
    c.put((84, 70, 50), 0.5 * bare * s(0.5, 0.9, np.sin(q[:, 0] * 900)))
    c.gloss[bare > 0.5] = 0.35
    y = c.of("Eye")
    look = np.array([0.30, 0.90, 0.22]) / np.linalg.norm([0.30, 0.90, 0.22])
    facing = np.c_[n[:, 0], np.abs(n[:, 1]), n[:, 2]] @ look
    c.put((236, 200, 60), y)
    c.put((210, 150, 40), y * s(0.80, 0.70, facing) * 0.0)
    c.put((12, 11, 12), y * s(0.905, 0.925, facing))
    c.gloss[y] = 0.95


def feather_sheet(size=1024):
    """羽の絵（atlas）: 羽軸・羽枝の筋・先の丸み・ところどころの割れ目。戻り値は RGBA（0〜1。下の行が先頭）。"""
    out = np.zeros((size, size, 4), np.float32)
    rng = np.random.default_rng(21)
    look = {  # (羽軸の側の色, 先の色, 内側の縁の色, 先のとがり, 羽軸の位置, 割れ目の数)
        "primary": ((52, 56, 66), (28, 30, 37), (78, 84, 96), 0.62, 0.40, 2), "secondary": ((70, 77, 89), (36, 39, 47), (122, 132, 145), 0.35, 0.44, 2),
        "tail": ((150, 160, 172), (112, 122, 136), (176, 185, 195), 0.35, 0.5, 2), "greater": ((134, 145, 158), (152, 163, 175), (176, 185, 195), 0.30, 0.5, 1),
        "covert": ((138, 149, 162), (160, 170, 181), (188, 196, 204), 0.28, 0.5, 1), "lining": ((122, 131, 143), (142, 151, 162), (160, 168, 178), 0.28, 0.5, 1),
        "edge": ((196, 200, 204), (232, 233, 232), (238, 238, 236), 0.25, 0.5, 1), "plume": ((196, 203, 210), (224, 228, 231), (214, 220, 225), 1.0, 0.5, 4),
        "crest": ((26, 27, 32), (20, 21, 25), (40, 42, 48), 1.0, 0.5, 0), "back": ((140, 150, 163), (168, 177, 187), (186, 194, 202), 0.45, 0.5, 2)}
    for kind, (base, tip, rim, point, shaft, splits) in look.items():
        x0, y0, w, h = (int(round(x * size)) for x in ATLAS[kind])
        u, t = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
        side = np.where(u > shaft, (u - shaft) / (1 - shaft), (shaft - u) / shaft)
        # 羽の幅: 根元は細い軸、すぐ広がり、先は丸く（point が大きいほどとがる）。
        wide = np.clip((t - 0.005) / 0.10, 0, 1) ** 0.6 * np.sqrt(np.clip(1 - ((t - (1 - 0.20 - 0.55 * point)) / (0.20 + 0.55 * point)).clip(0, 1) ** (2.2 - 0.9 * point), 0, 1)) * 0.95
        # 羽枝は軸から斜め前へ伸びる。
        barb = t * h / w * 1.0 - side * (0.55 if kind in ("primary", "secondary") else 0.85)
        lines = np.sin(barb * 190) * 0.5 + np.sin(barb * 83 + 1.3) * 0.5
        rough = np.interp(barb.ravel(), np.linspace(barb.min(), barb.max(), 400), rng.normal(0, 1, 400)).reshape(barb.shape)
        gap = np.zeros_like(t)
        for _ in range(splits):
            at, which, deep = rng.uniform(0.35, 0.92) * h / w, rng.integers(0, 2), rng.uniform(0.35, 0.75)
            on = (u > shaft) == bool(which)
            gap = np.maximum(gap, on * (np.abs(barb - at + 0.3) < 0.030 * np.clip((side - deep) / (1 - deep), 0, 1)))
        alpha = np.clip((wide - side + 0.020 * rough) * w * 0.5, 0, 1) * (1 - gap)
        quill = np.clip(1 - np.abs(u - shaft) * w / np.interp(t, [0, 1], [2.6, 0.8]), 0, 1)
        alpha = np.maximum(alpha, quill * (t < 0.97))
        mixv = np.clip(t ** 1.3, 0, 1)[..., None]
        rgb = np.array(base) * (1 - mixv) + np.array(tip) * mixv
        r = (np.clip((side / np.maximum(wide, 0.05) - 0.72) / 0.28, 0, 1) * (0.8 if kind in ("covert", "greater", "edge", "back", "lining") else 0.45))[..., None]
        rgb = rgb * (1 - r) + np.array(rim) * r
        rgb = rgb * (1 + 0.055 * lines + 0.035 * rough)[..., None]
        light = 1.25 if kind in ("primary", "secondary", "crest") else 0.80
        rgb = rgb * (1 - quill[..., None]) + np.clip(np.array(base) * light + 14, 0, 255) * quill[..., None]
        rgb *= (0.80 + 0.20 * np.clip(t / 0.35, 0, 1))[..., None]             # 根元は上の羽の影
        out[y0:y0 + h, x0:x0 + w, :3] = np.clip(rgb / 255, 0, 1)
        out[y0:y0 + h, x0:x0 + w, 3] = alpha
    # 透けた所の色を、いちばん近い羽の色で埋める（縁が黒くにじまないように）。
    i = S.ndimage.distance_transform_edt(out[..., 3] < 0.5, return_distances=False, return_indices=True)
    out[..., :3] = out[i[0], i[1], :3]
    return out
