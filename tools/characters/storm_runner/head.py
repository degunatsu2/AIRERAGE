"""頭部: 顔・首・目・口・まつげ・眉・耳。

顔の面は「高さごとの断面」で決めた立体に、四角形の網（目と口のまわりは同心の輪）を投影して作る。
目・口・輪郭の位置は立ち絵、横顔の奥行きはターンテーブルの動画から読み取った。
"""
import numpy as np
from srkit import *

FACE_PX = 635.5                       # 立ち絵の顔の中心線
C = np.array([0.0, 0.0, 1.430])       # 投影の中心

# 顔の部品の高さ。輪郭の数字は立ち絵の画素のまま書き、ここの分だけまとめて動かす（画素。正が下）。
# 立ち絵のとおりに置くと、立体では目と口が上に寄り、鼻と口の間も詰まって見える（2026-12-24 の指摘）。
# 少女のキャラクターの 3D モデル 9 体を正面から測った比率（目からあごまでを 1 として、口は .57〜.60、鼻は .20〜.33。鼻と口の間は、ひとみの間隔の 3 割強）へ寄せた
EYE_DY, BROW_DY, NOSE_DY, MOUTH_DY = 10.3, 8.6, -2.6, 6.6
_mm = lambda px: -px * .974 / PX_PER_M                 # 画素の下がりを、顔の面での高さの差（m）に
EYE_DZ, BROW_DZ, NOSE_DZ, MOUTH_DZ = (_mm(q) for q in (EYE_DY, BROW_DY, NOSE_DY, MOUTH_DY))
# 目の横の位置と幅: 立ち絵のとおりに置くと、立体では目と目の間が目の幅の 1.42 倍も空いて見える（2026-12-24 の 5 回目の指摘）。
# HoYoverse などの近年の 3D モデル 10 体を正面から測った比率（目と目の間は目の幅の 1.04〜1.39 倍で、平均 1.2 倍。ひとみの間隔は目からあごまでの .9〜1.0）へ寄せた
EYE_IN_H, EYE_WX = 26.6, 1.065                         # 目頭の位置（中心線からの画素）と、立ち絵の目に対する幅の倍率
ex = lambda h: EYE_IN_H + (h - 32.0) * EYE_WX          # 立ち絵の目の中の横の位置 → 立体での位置
EYE_M = (ex(54.0), 252.6 + EYE_DY)                     # 目の開きの真ん中


def down(curve, dy):
    return [(a, b + dy) for a, b in curve]


def eye(*curve):
    """立ち絵の画素で書いた目の線を、立体での位置へ。"""
    return [(float(ex(a)), b + EYE_DY) for a, b in curve]


# 高さ z ごとの断面: 半分の幅、いちばん広い所の奥行き、前、後ろ
# あごの線は、近年の 3D モデルを何体も正面から見て決めた比率に合わせた: 口の高さで最大の幅の 7 割強、口とあご先の中間で半分、あご先は丸い弧。
# 口の下から V の字に絞ると、あごがとがって見える（2026-12-24 の指摘）
_W = [(1.3212, .0010), (1.3217, .0068), (1.3233, .0134), (1.3260, .0205), (1.3294, .0276), (1.3334, .0350), (1.3384, .0426), (1.3448, .0500),
      (1.3522, .0563), (1.3606, .0622), (1.3700, .0680), (1.3806, .0735), (1.3920, .0782), (1.4050, .0828), (1.4200, .0869), (1.4400, .0897),
      (1.4700, .0905), (1.5000, .0880), (1.5300, .0780), (1.5530, .0590), (1.5680, .0360), (1.5770, .0020)]
_YM = [(1.3212, -.0720), (1.3310, -.0640), (1.3455, -.0450), (1.3560, -.0330), (1.3675, -.0225), (1.3800, -.0130),
       (1.4000, -.0040), (1.4400, 0.0), (1.5300, -.0040), (1.5770, -.0040)]
# 正面の中心線の奥行き（鼻と唇を除いた、頬から続く面）。動画の横顔の線から
_YF = [(1.3212, -.0730), (1.3219, -.0772), (1.3240, -.0818), (1.3280, -.0857), (1.3325, -.0880), (1.3375, -.0893), (1.3440, -.0908), (1.3520, -.0932),
       (1.3600, -.0956), (1.3690, -.0975), (1.3770, -.0985), (1.3860, -.0986), (1.3970, -.0980), (1.4070, -.0985), (1.4220, -.1012),
       (1.4390, -.1056), (1.4630, -.1085), (1.4850, -.1078), (1.5050, -.1020), (1.5300, -.0858), (1.5530, -.0600), (1.5680, -.0370), (1.5770, -.0060)]
# 断面の角張り: 頬で大きく（斜めから見て頬がふくらむ）、目の高さで小さく（目尻が横へ回り込み、頬と眉の間がくぼむ）
_E = [(1.3212, 2.0), (1.3262, 3.0), (1.3399, 3.1), (1.3500, 3.1), (1.3610, 3.35), (1.3730, 3.6), (1.3820, 3.7), (1.3905, 3.5), (1.3965, 3.2),
      (1.4035, 2.85), (1.4130, 2.55), (1.4215, 2.56), (1.4320, 2.62), (1.4430, 2.62), (1.4560, 2.5), (1.4690, 2.35), (1.5000, 2.08), (1.5300, 2.0), (1.5770, 2.0)]
_YB = [(1.3212, -.0745), (1.3262, -.0560), (1.3310, -.0400), (1.3380, -.0200), (1.3455, -.0030), (1.3560, .0130), (1.3700, .0330),
       (1.3850, .0520), (1.4000, .0660), (1.4200, .0790), (1.4500, .0905), (1.4800, .0935), (1.5100, .0860),
       (1.5350, .0690), (1.5550, .0480), (1.5680, .0280), (1.5770, .0010)]


def _tab(t, z):
    a = np.array(t)
    return pchip(a[:, 0], a[:, 1], z)


def _exp(z):
    """断面の角張り（超楕円の次数）。"""
    return _tab(_E, z)


def _field(p):
    """断面の式。1 より小さければ中。"""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    zz = np.clip(z, 1.3212, 1.5770)
    w, ym, yf, yb = (_tab(t, zz) for t in (_W, _YM, _YF, _YB))
    front = y < ym
    dep = np.where(front, ym - yf, yb - ym)
    # 正面は少し平ら、額と後頭部は丸い
    e = np.where(front, _exp(zz), 2.0)
    r = (np.abs(x / w) ** e + np.abs((y - ym) / np.maximum(dep, 1e-4)) ** e) ** (1 / e)
    out = np.maximum(1.3212 - z, z - 1.5770)
    return np.where(out > 0, 1 + out * 100, r)


def hit(d):
    """中心から d の向きに出した線が立体の表面に当たる点。"""
    d = unit(d)
    lo, hi = np.full(d.shape[:-1], .01), np.full(d.shape[:-1], .22)
    for _ in range(34):
        m = (lo + hi) / 2
        ins = _field(C + d * m[..., None]) < 1
        lo, hi = np.where(ins, m, lo), np.where(ins, hi, m)
    return C + d * lo[..., None]


def front_y(x, z):
    """正面から見た面の奥行き。"""
    x, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(z, float))
    zz = np.clip(z, 1.3212, 1.5770)
    w, ym, yf = (_tab(t, zz) for t in (_W, _YM, _YF))
    e = _exp(zz)
    return ym - (ym - yf) * np.maximum(1 - np.minimum(np.abs(x / w), 1) ** e, 0) ** (1 / e)


def face_px(h, py, back=0.0):
    """顔の上の点を、中心線からの画素の距離 h と縦の画素 py で指定する（本人の左の側）。"""
    h, py = np.broadcast_arrays(np.asarray(h, float), np.asarray(py, float))
    y = np.full(h.shape, -.1)
    for _ in range(12):
        k = (CAM_DIST + y) / CAM_DIST / PX_PER_M
        x, z = h * k, CAM_Z + (IMG_CY - py) * k
        y = front_y(x, z) + detail(x, z)
    return np.stack([x, y + back, z], -1)


# 鼻: 高さごとの、面からの出っぱりと幅の半分。眉間からなだらかに反って、先で小さくとがり、下は唇へ斜めに戻る
# 高さは、近年の 3D モデル 3 体の真横から測った比率（眉間と上唇を結んだ線からの出っぱりが、目からあごまでの .16 前後）に合わせた
_NOSE_H = [(1.3600, .0), (1.3640, .0007), (1.3690, .0028), (1.3730, .0056), (1.3770, .0090), (1.3810, .0126), (1.3838, .0149), (1.3860, .0160), (1.3880, .0157),
           (1.3908, .0132), (1.3942, .0094), (1.3980, .0060), (1.4028, .0034), (1.4085, .0018), (1.4160, .0008), (1.4250, .0)]
_NOSE_W = [(1.3600, .0050), (1.3730, .0060), (1.3820, .0074), (1.3860, .0079), (1.3942, .0072), (1.4028, .0070), (1.4150, .0082), (1.4250, .0095)]


def nose(x, z):
    """鼻の高さ。断面は、峰の細い三角のくさび。"""
    zz = np.clip(np.asarray(z, float) - NOSE_DZ, 1.3600, 1.4250)
    t = np.abs(x) / _tab(_NOSE_W, zz)
    r = np.sqrt(t * t + .15 ** 2) - .15
    return _tab(_NOSE_H, zz) * np.clip(1 - r, 0, 1) ** 1.45


def _detail0(x, z):
    """鼻・目のくぼみ・頬・唇・あご先。y への足し分（負が前）。目のふち（_socket）は入れない。"""
    ax = np.abs(x)
    d = -nose(x, z)
    # 目のくぼみ（眼窩）。中心は目の真ん中
    d = d + .0030 * np.exp(-(((ax - .0425) / .027) ** 2 + ((z - 1.4225 - EYE_DZ) / .017) ** 2))
    # 眉のうね
    d = d - .0012 * np.exp(-(((ax - .0370) / .026) ** 2 + ((z - 1.4480 - BROW_DZ) / .008) ** 2))
    # 唇: 上唇は少し前へ、口の線でへこみ、下唇、あご先（下唇の下のくぼみは、笑うと面が詰まって影の点になるので付けない）
    d = d - .0042 * np.exp(-((ax / .0165) ** 2 + ((z - 1.3655 - MOUTH_DZ) / .0062) ** 2))
    d = d - .0030 * np.exp(-((ax / .0150) ** 2 + ((z - 1.3472 - MOUTH_DZ) / .0055) ** 2))
    d = d - .0010 * np.exp(-((ax / .0150) ** 2 + ((z - 1.3262) / .0060) ** 2))
    return d


def detail(x, z):
    """面の細かな形の全部。y への足し分（負が前）。"""
    d = _detail0(x, z)
    w, off, e, _ = socket(x, z, front_y(x, z) + d)
    return d + w * off - LID * (1 - smoothstep(3, 20, e))


# ---------- 目と口の輪郭（中心線からの画素, 縦の画素） ----------

EYE_TOP = eye((32.0, 253.0), (34.0, 245.8), (39.7, 239.6), (48.5, 236.2), (58.6, 236.2), (67.4, 239.4), (73.4, 244.4), (76.6, 250.6))
EYE_BOT = eye((32.0, 253.0), (33.6, 259.8), (39.2, 266.2), (48.8, 269.6), (59.2, 269.4), (67.4, 265.2), (73.4, 258.4), (76.6, 250.6))
CLOSE_TOP = eye((32.0, 255.6), (37.2, 261.0), (43.8, 264.8), (51.4, 266.6), (59.6, 266.2), (67.4, 263.8), (73.6, 260.0), (78.2, 255.8))
JOY = eye((32.6, 256.5), (37.5, 248.8), (43.5, 244.6), (51.0, 242.4), (59.5, 242.8), (67.8, 246.4), (74.0, 251.6), (78.0, 256.5))
WIDE_TOP = eye((31.8, 251.0), (33.8, 241.8), (39.6, 234.2), (48.8, 230.0), (59.6, 230.4), (68.8, 234.6), (74.6, 241.6), (77.4, 249.8))
# 感情のまぶた。怒り: 目頭の側を下げて真っすぐに。悲しみ: 目尻の側を下げる。くつろぎ: 上を軽く下げ、下を少し上げる
ANGRY_TOP = eye((32.0, 256.6), (35.4, 250.8), (41.6, 246.2), (50.0, 242.4), (59.4, 240.0), (67.4, 240.8), (73.4, 244.6), (76.8, 250.4))
ANGRY_BOT = eye((32.0, 256.6), (34.4, 260.8), (40.0, 265.6), (49.0, 268.2), (59.5, 267.6), (67.4, 263.6), (73.2, 257.8), (76.8, 250.4))
SAD_TOP = eye((32.0, 252.0), (34.6, 245.0), (40.4, 240.2), (49.0, 238.8), (59.0, 240.8), (67.2, 245.2), (73.0, 250.0), (76.4, 254.6))
SAD_BOT = eye((32.0, 252.0), (33.8, 259.0), (39.6, 265.0), (49.0, 268.0), (59.5, 267.8), (67.0, 264.6), (72.8, 260.0), (76.4, 254.6))
RELAX_TOP = eye((32.0, 254.0), (34.8, 248.0), (40.6, 243.4), (49.2, 241.2), (59.2, 241.4), (67.4, 244.2), (73.4, 248.2), (76.8, 252.8))
RELAX_BOT = eye((32.0, 254.0), (34.2, 260.0), (40.0, 265.2), (49.0, 267.6), (59.5, 267.4), (67.2, 263.8), (73.2, 258.8), (76.8, 252.8))

# 虹彩（中心と半径。画素）。幅は目の開きの 6 割強。上は少しまつげに隠れ、下は下まぶたに触れる
IRIS_C, IRIS_R = (48.2, 252.4 + EYE_DY), (14.5, 17.7)
LID = .0012                                        # まぶたのふちは、目の面のこれだけ手前


def _eye_plane():
    """虹彩を載せる平らな面 y = a x + b z + c。顔の面（虹彩のふちと、その半分の所）にいちばん近い面。"""
    t = np.linspace(0, 2 * np.pi, 32, endpoint=False)
    h = np.r_[IRIS_C[0] + IRIS_R[0] * np.cos(t), IRIS_C[0] + IRIS_R[0] * .5 * np.cos(t)]
    py = np.r_[IRIS_C[1] + IRIS_R[1] * np.sin(t), IRIS_C[1] + IRIS_R[1] * .5 * np.sin(t)]
    y = np.full(h.shape, -.08)
    for _ in range(8):
        k = (CAM_DIST + y) / CAM_DIST / PX_PER_M
        x, z = h * k, CAM_Z + (IMG_CY - py) * k
        y = front_y(x, z) + _detail0(x, z)
    return np.linalg.lstsq(np.column_stack([x, z, np.ones(len(x))]), y, rcond=None)[0]


PLANE = _eye_plane()
_CT = spline(EYE_TOP, 60), spline(EYE_BOT, 60)
_CT = np.vstack([_CT[0], _CT[1][::-1][1:-1]]) - np.array(EYE_M)
_CA = np.arctan2(_CT[:, 1], _CT[:, 0])
_CO = np.argsort(_CA)
_CA, _CRR = _CA[_CO], np.hypot(*_CT.T)[_CO]


def socket(x, z, y):
    """目のふち。顔の丸みのままだと、目の真ん中のまぶたが虹彩の面から 9 mm も手前に離れ、横や下からすき間が見える（2026-12-24 の指摘）。
    まぶたのふちを目の面まで寄せる。戻り値は (効き具合 0〜1, 目の面までの差, 輪郭からの外向きの距離（画素）, 虹彩の半径を 1 とした距離)。"""
    x, z, y = np.broadcast_arrays(np.abs(np.asarray(x, float)), np.asarray(z, float), np.asarray(y, float))
    k = PX_PER_M * CAM_DIST / (CAM_DIST + y)
    h, py = x * k, IMG_CY - (z - CAM_Z) * k
    dx, dy = h - EYE_M[0], py - EYE_M[1]
    d = np.hypot(dx, dy) - np.interp(np.arctan2(dy, dx), _CA, _CRR, period=2 * np.pi)
    r = np.hypot((h - IRIS_C[0]) / IRIS_R[0], (py - IRIS_C[1]) / IRIS_R[1])
    off = (PLANE[0] * x + PLANE[1] * z + PLANE[2] - y) * (1 - smoothstep(1.15, 1.75, r))
    return 1 - smoothstep(0, 13, d), off, d, r


# 口。網は立ち絵の笑顔（MOUTH_TOP・MOUTH_BOT）で割り付けてから、閉じた口を基準の形にする（口の形は、どれも閉じた口からの動き）。
MOUTH_TOP = [(0, 314.4), (8.0, 314.2), (15.5, 313.3), (20.5, 312.9), (23.6, 315.0)]
MOUTH_BOT = [(0, 327.6), (7.5, 326.8), (14.0, 324.2), (19.5, 320.0), (23.6, 315.0)]
CLOSED = [(0, 318.0), (5.0, 317.8), (10.0, 317.2), (14.6, 316.2), (17.6, 315.2)]
_line = lambda q, o=.12: ([(a, b - o * (i < len(q) - 1)) for i, (a, b) in enumerate(q)], [(a, b + o * (i < len(q) - 1)) for i, (a, b) in enumerate(q)])
# 名前: (上の線, 下の線, あごの下がり, 唇の突き出し, 頬の持ち上がり, 口の線の太さ（上の真ん中, 口角, 下の真ん中。画素）)
MOUTHS = {
    'Closed': (*_line(CLOSED), 0, 0, 0, (.62, .20, .50)),
    'Smile': (MOUTH_TOP, MOUTH_BOT, 0, 0, .0006, (1.0, 2.5, .7)),                        # 立ち絵の笑顔
    'A': ([(0, 312.6), (6.4, 312.5), (12.0, 312.9), (16.4, 314.8), (18.4, 318.6)],
          [(0, 338.6), (6.0, 337.6), (11.4, 334.0), (15.8, 327.4), (18.4, 318.6)], .0080, 0, 0, (1.0, 1.5, .8)),
    'I': ([(0, 315.8), (8.0, 315.6), (15.0, 315.0), (20.0, 314.6), (22.4, 315.8)],
          [(0, 322.8), (7.6, 322.6), (14.4, 321.6), (19.4, 319.4), (22.4, 315.8)], .0004, 0, .0004, (.9, 1.9, .7)),
    'U': ([(0, 314.8), (2.6, 315.0), (4.8, 316.0), (6.3, 317.8), (6.8, 320.0)],
          [(0, 325.4), (2.6, 325.1), (4.8, 324.0), (6.3, 322.2), (6.8, 320.0)], .0012, .0022, 0, (.9, .9, .8)),
    'E': ([(0, 313.8), (6.6, 313.7), (12.6, 313.9), (17.4, 315.0), (19.8, 317.6)],
          [(0, 331.0), (6.6, 330.4), (12.4, 327.8), (17.0, 323.2), (19.8, 317.6)], .0040, 0, 0, (1.0, 1.6, .8)),
    'O': ([(0, 312.0), (4.2, 312.4), (7.8, 314.4), (10.2, 318.2), (11.0, 323.0)],
          [(0, 335.0), (4.2, 334.4), (7.8, 332.0), (10.2, 328.0), (11.0, 323.0)], .0062, .0018, 0, (1.0, 1.0, .8)),
    'Joy': ([(0, 313.8), (8.0, 313.4), (15.4, 311.8), (20.8, 309.8), (24.2, 311.2)],
            [(0, 339.0), (7.6, 337.8), (14.4, 332.6), (20.2, 322.8), (24.2, 311.2)], .0080, 0, .0016, (1.1, 2.3, .8)),
    'Angry': (*_line([(0, 316.2), (5.0, 316.5), (10.0, 317.8), (13.6, 319.8), (15.6, 321.8)]), 0, .0004, 0, (.70, .22, .55)),
    'Sad': ([(0, 315.6), (4.0, 315.9), (7.8, 317.4), (10.6, 319.8), (11.8, 322.2)],
            [(0, 323.4), (4.0, 323.2), (7.8, 322.8), (10.4, 322.6), (11.8, 322.2)], .0008, 0, 0, (.95, 1.0, .7)),
    'Relax': (*_line([(0, 319.4), (6.0, 319.1), (12.0, 317.8), (17.4, 315.6), (20.8, 313.2)]), 0, 0, .0010, (.62, .26, .50)),
    'Surprise': ([(0, 311.6), (4.8, 312.0), (9.0, 314.2), (12.0, 318.6), (13.0, 324.4)],
                 [(0, 337.0), (4.8, 336.4), (9.0, 334.0), (12.0, 329.8), (13.0, 324.4)], .0076, 0, 0, (1.0, 1.0, .8)),
}
MOUTH_TOP, MOUTH_BOT, CLOSED = (down(q, MOUTH_DY) for q in (MOUTH_TOP, MOUTH_BOT, CLOSED))
MOUTHS = {k: (down(q[0], MOUTH_DY), down(q[1], MOUTH_DY), *q[2:]) for k, q in MOUTHS.items()}

# ---------- 網の割り付け（左半分） ----------

XC = [0.0, .0014, .0034, .0060, .0092, .0124, .0158]   # 中央〜目頭の側（鼻の峰と側面を細かく）
EYE_COLS, EYE_ROWS = 10, 7
N_SIDE, N_BACK = 5, 8                              # 目尻〜耳、耳〜後頭部
ZR_TOP = [1.5745, 1.566, 1.549, 1.528, 1.507, 1.486, 1.466, 1.4490]   # 頭の上〜目の上の輪の外
ZR_EYE = (1.4480 + EYE_DZ, 1.3966 + EYE_DZ)        # 目の区画の上と下
ZR_NOSE = [q + NOSE_DZ for q in (1.3938, 1.3912, 1.3890, 1.3872, 1.3856, 1.3838, 1.3814, 1.3784, 1.3740)]
ZR_MOUTH = (1.3728 + MOUTH_DZ, 1.3405 + MOUTH_DZ)
MOUTH_ROWS, MOUTH_COLS = 6, 7
ZR_CHIN = [1.3302, 1.3266, 1.3240, 1.3222]


def neck_ring(th, k):
    """首の輪。k=0 があごの付け根、1 が襟の中へ隠れる下の端。"""
    s, c = np.sin(th), -np.cos(th)
    z0 = 1.3345 + .0335 * (1 + c) / 2 + .0090 * np.abs(s)      # あごの裏は、真横から見てほぼ水平に首まで続く
    z = z0 + (1.216 - z0) * k
    # 首から肩へ広がる（立ち絵の首のふちと、襟ぐりの中の肌）
    rx = pchip([1.216, 1.262, 1.280, 1.292, 1.302, 1.313, 1.330, 1.3475, 1.380], [.0760, .0665, .0590, .0490, .0395, .0340, .0312, .0298, .0296], z)
    ryf = pchip([1.216, 1.262, 1.280, 1.300, 1.3475, 1.380], [.0600, .0470, .0412, .0348, .0310, .0306], z)
    ryb = pchip([1.216, 1.262, 1.290, 1.310, 1.3475, 1.380], [.0750, .0660, .0510, .0394, .0318, .0318], z)
    yc = -.0030 + .010 * np.clip(k, 0, .7)
    y = np.where(c < 0, yc + c * ryf, yc + c * ryb)
    return np.stack([rx * s, y, z], -1)


def build_face():
    nc0 = len(XC) - 1
    ncol = nc0 + EYE_COLS + N_SIDE + N_BACK + 1
    r_eye0 = len(ZR_TOP)
    r_eye1 = r_eye0 + EYE_ROWS
    r_m0 = r_eye1 + len(ZR_NOSE) + 1
    r_m1 = r_m0 + MOUTH_ROWS
    # 行の高さ。目の下のふちは鼻先より下に来るので、鼻の列（顔の真ん中）と目の列で、行の高さを変えて滑らかに渡す
    zr = np.r_[ZR_TOP, np.linspace(*ZR_EYE, EYE_ROWS + 1), np.linspace(ZR_EYE[1], ZR_MOUTH[0], len(ZR_NOSE) + 2)[1:-1], np.linspace(*ZR_MOUTH, MOUTH_ROWS + 1), ZR_CHIN]
    zm = np.r_[ZR_TOP, np.linspace(ZR_EYE[0], ZR_NOSE[0] + .0026, EYE_ROWS + 1), ZR_NOSE, zr[r_m0:]]
    nrow = len(zr)
    # 列の角度
    xs = np.r_[XC, np.linspace(XC[-1], .0692, EYE_COLS + 1)[1:]]
    th = np.arctan2(xs, -(front_y(xs, 1.421) - C[1]))
    th = np.r_[th, np.linspace(th[-1], np.pi / 2, N_SIDE + 1)[1:], np.linspace(np.pi / 2, np.pi, N_BACK + 1)[1:]]
    # 行の仰角: 正面は高さから、横と後ろは表で
    zc = zr[:, None] + (zm - zr)[:, None] * (1 - smoothstep(.0085, .0200, np.r_[xs, np.full(len(th) - len(xs), 1.0)]))[None]
    ph_ = np.arctan2(zc - C[2], -(front_y(0, zc) - C[1]))
    ph0 = ph_[:, -1]
    q = np.linspace(0, 1, nrow)
    top, jaw_s, jaw_b = ph0[0], np.radians(-39), np.radians(-31)
    f = (ph0 - ph0[0]) / (ph0[-1] - ph0[0])
    ph_s = top + (jaw_s - top) * (.35 * f + .65 * q)
    ph_b = top + (jaw_b - top) * q
    w1 = np.where(th <= np.pi / 2, smoothstep(np.radians(26), np.radians(92), th), 1.0)
    w2 = smoothstep(np.pi / 2, np.pi, th)
    ph = (ph_ * (1 - w1) + ph_s[:, None] * w1) * (1 - w2) + ph_b[:, None] * w2
    # あごの線は、正面のあご先から耳の下へ
    d = np.stack([np.sin(th) * np.cos(ph), -np.cos(th) * np.cos(ph), np.sin(ph)], -1)
    P = hit(d)

    # 番号
    vid = -np.ones((nrow, ncol), int)
    pts, fixed = [], []

    def new(p, fx=False):
        pts.append(np.asarray(p, float))
        fixed.append(fx)
        return len(pts) - 1

    in_eye = lambda i, j: r_eye0 < i < r_eye1 and nc0 < j < nc0 + EYE_COLS
    in_mouth = lambda i, j: r_m0 < i < r_m1 and j < MOUTH_COLS
    for i in range(nrow):
        for j in range(ncol):
            if in_eye(i, j) or in_mouth(i, j):
                continue
            nose = j <= 4 and r_eye1 - 1 <= i < r_m0
            vid[i, j] = new(P[i, j], i in (0, nrow - 1) or nose)
    quads, tags = [], []

    def quad(a, tag):
        quads.append(a)
        tags.append(tag)

    for i in range(nrow - 1):
        for j in range(ncol - 1):
            if r_eye0 <= i < r_eye1 and nc0 <= j < nc0 + EYE_COLS:
                continue
            if r_m0 <= i < r_m1 and j < MOUTH_COLS:
                continue
            quad([vid[i, j], vid[i + 1, j], vid[i + 1, j + 1], vid[i, j + 1]], 0)

    # 目の区画のふち（目頭の側の上の角から、上 → 目尻 → 下 → 目頭）
    bd = [vid[r_eye0, nc0 + k] for k in range(EYE_COLS)] + [vid[r_eye0 + k, nc0 + EYE_COLS] for k in range(EYE_ROWS)] \
        + [vid[r_eye1, nc0 + EYE_COLS - k] for k in range(EYE_COLS)] + [vid[r_eye1 - k, nc0] for k in range(EYE_ROWS)]
    ne = len(bd)
    half = ne // 2
    # 輪郭の割り当て: 目頭は左の辺の真ん中、目尻は右の辺の真ん中
    n_in, n_out = 3, 3
    top_n = n_in + EYE_COLS + n_out                 # 目頭→上→目尻の区間の数
    bot_n = ne - top_n
    shift = -n_in                                   # 目頭 = bd[-n_in]

    def eye_curve(top, bot):
        a = spline(top, top_n + 1)
        b = spline(bot, bot_n + 1)
        return np.vstack([a[:-1], b[::-1][:-1]])     # 目頭→上→目尻→下→目頭の手前

    ring_ids = []
    con = eye_curve(EYE_TOP, EYE_BOT)
    cp = face_px(con[:, 0], con[:, 1])
    order = [bd[(k + shift) % ne] for k in range(ne)]
    prev = order
    KR = 4
    for r in range(1, KR + 1):
        t = r / KR
        ids = [new(np.asarray(pts[order[k]]) * (1 - t) + cp[k] * t, r == KR) for k in range(ne)]
        ring_ids.append(ids)
        for k in range(ne):
            k2 = (k + 1) % ne
            quad([prev[k], ids[k], ids[k2], prev[k2]], 0)
        prev = ids
    eye_ids = ring_ids[-1]

    # 口の区画（半分）: 上の中央 → 右の角 → 下の中央
    mb = [vid[r_m0, k] for k in range(MOUTH_COLS + 1)] + [vid[r_m0 + k, MOUTH_COLS] for k in range(1, MOUTH_ROWS + 1)] \
        + [vid[r_m1, MOUTH_COLS - k] for k in range(1, MOUTH_COLS + 1)]
    nm = len(mb)
    nt = MOUTH_COLS + MOUTH_ROWS // 2

    def mouth_curve(top, bot):
        a = spline(top, nt + 1)
        b = spline(bot, nm - nt)
        return np.vstack([a, b[::-1][1:]])

    mc = mouth_curve(MOUTH_TOP, MOUTH_BOT)
    mp = face_px(mc[:, 0], mc[:, 1])
    prev = mb
    m_rings = []
    KM = 3
    for r in range(1, KM + 1):
        t = r / KM
        ids = [new(np.asarray(pts[mb[k]]) * (1 - t) + mp[k] * t, r == KM or k in (0, nm - 1)) for k in range(nm)]
        m_rings.append(ids)
        for k in range(nm - 1):
            quad([prev[k], ids[k], ids[k + 1], prev[k + 1]], 0)
        prev = ids
    mouth_ids = m_rings[-1]

    # ならす（目・口・中心線は固定、面の上をすべらせる）
    X = np.array(pts)
    fx = np.array(fixed)
    nb = [set() for _ in X]
    for q4 in quads:
        for k in range(4):
            nb[q4[k]].add(q4[(k + 1) % 4])
            nb[q4[(k + 1) % 4]].add(q4[k])
    nb = [np.array(sorted(s)) for s in nb]
    free = np.nonzero(~fx)[0]
    mid = np.nonzero(np.abs(X[:, 0]) < 1e-9)[0]
    X0 = X.copy()
    keep = np.zeros(len(X))
    # 目の区画の下のふちは、目の輪郭から決まった間を空けて置く（行は横へ行くほど上がるので、そのままだと目の輪郭の中へ入り込む）
    out = unit(con - np.array(EYE_M))
    k_ = np.arange(ne)
    ww = smoothstep(17, 20, k_) * smoothstep(ne + .5, ne - 3.5, k_)
    tg = con + out * 7.0
    X0[order] = X0[order] * (1 - ww[:, None]) + face_px(tg[:, 0], tg[:, 1]) * ww[:, None]
    X[order] = X0[order]
    keep[order] = .2 + .8 * ww
    for it in range(26):
        Y = X.copy()
        for i in free:
            Y[i] = X[i] * .45 + X[nb[i]].mean(0) * .55
            if keep[i]:
                Y[i] = Y[i] * (1 - keep[i]) + X0[i] * keep[i]
        Y[mid, 0] = 0
        d2 = Y[free] - C
        X[free] = hit(d2)
    # 目の輪は、輪郭に近いほど狭く
    for r, ids in enumerate(ring_ids[:-1]):
        t = [.42, .70, .885][r]
        for k in range(ne):
            a, b = X[order[k]], cp[k]
            X[ids[k]] = X[ids[k]] * .35 + (a * (1 - t) + b * t) * .65
        X[ids, 1] = front_y(X[ids, 0], X[ids, 2])               # 弦のままだと、眉の下に四角い段が見える
    base = X.copy()
    fr = X[:, 1] < 0
    X[:, 1] += np.where(fr, detail(X[:, 0], X[:, 2]), 0) * smoothstep(0.0, -.045, X[:, 1])
    X[eye_ids] = cp
    X[mouth_ids] = mp

    # 下あご〜首
    jaw = vid[nrow - 1]
    neck0 = neck_ring(th, 0.0)
    prev = jaw
    under = []
    for r, t in enumerate((.30, .62)):
        p = X[jaw] * (1 - t) + neck0 * t
        p[:, 2] = X[jaw, 2] + (neck0[:, 2] - X[jaw, 2]) * t ** 1.5     # あご先のすぐ後ろは水平に
        ids = np.arange(len(X), len(X) + ncol)
        X = np.vstack([X, p])
        under.append(ids)
        for j in range(ncol - 1):
            quad([prev[j], ids[j], ids[j + 1], prev[j + 1]], 0)
        prev = ids
    neck_rows = []
    for t in (0, .11, .22, .32, .40, .47, .54, .62, .73, .86):
        ids = np.arange(len(X), len(X) + ncol)
        X = np.vstack([X, neck_ring(th, t)])
        neck_rows.append(ids)
        for j in range(ncol - 1):
            quad([prev[j], ids[j], ids[j + 1], prev[j + 1]], 0)
        prev = ids
    # 首の付け根のとがりをならす
    for _ in range(3):
        for a, b, c in ((jaw, under[0], under[1]), (under[0], under[1], neck_rows[0]), (under[1], neck_rows[0], neck_rows[1])):
            X[b] = X[b] * .5 + (X[a] + X[c]) * .25

    info = dict(eye=eye_ids, rings=ring_ids, order=order, mouth=mouth_ids, mrings=m_rings, mb=mb, vid=vid, th=th, ncol=ncol,
                nrow=nrow, ne=ne, nm=nm, eye_curve=eye_curve, mouth_curve=mouth_curve, base=base, top_n=top_n, neck=neck_rows)
    return X, quads, info


def lid_shift(info, top, bot):
    """目の輪郭を別の形にしたときの、顔の頂点の動き（輪ごとに弱まる）。"""
    con = info['eye_curve'](top, bot)
    return face_px(con[:, 0], con[:, 1]) - face_px(*info['eye_curve'](EYE_TOP, EYE_BOT).T)




# ---------- UV ----------

def face_uv(p, zeff=None):
    """顔の UV。横は首の軸まわりの角度（正面を広く）、縦は高さ。"""
    p = np.asarray(p, float)
    th = np.arctan2(p[..., 0], -p[..., 1])
    a = np.abs(th)
    g = np.where(a < np.pi / 2, .36 * a / (np.pi / 2), .36 + .13 * (a - np.pi / 2) / (np.pi / 2))
    z = p[..., 2] if zeff is None else zeff
    return np.stack([.5 + np.sign(th) * g, (z - 1.140) / .440], -1)


def proxy_normal(p):
    """陰影の境目をきれいにするための、鼻や目のくぼみを含まない面の法線。"""
    e = 1.5e-3
    g = np.stack([(_field(p + d) - _field(p - d)) for d in np.eye(3) * e], -1)
    return unit(g)


# ---------- 組み立て ----------

def face_mesh():
    X, Q, I = build_face()
    n0 = len(X)
    ne, nm = I['ne'], I['nm']
    vid, ncol, nrow = I['vid'], I['ncol'], I['nrow']
    # 首の UV の縦は、あごの線からの長さで下へ続ける
    zeff = X[:, 2].copy()
    jaw = vid[nrow - 1]
    chain = [jaw]
    k = n0 - 12 * ncol
    for r in range(12):
        chain.append(np.arange(k + r * ncol, k + (r + 1) * ncol))
    for a, b in zip(chain[:-1], chain[1:]):
        zeff[b] = zeff[a] - np.linalg.norm(X[b] - X[a], axis=1) * .92
    uv = face_uv(X, zeff)
    uv[:, 0] = np.where(X[:, 0] < 1e-7, np.where(X[:, 1] < 0, .5, .99), uv[:, 0])

    keys = {}

    def eye_key(top, bot):
        d = np.zeros_like(X)
        s = lid_shift(I, top, bot)
        for r, ids in enumerate(I['rings']):
            w = [.05, .28, .62, 1.0][r]
            for j in range(ne):
                d[ids[j]] += s[j] * w
        return d

    def cheek(up):
        """笑ったときの頬の持ち上がり。"""
        d = np.zeros_like(X)
        w = np.exp(-(((np.abs(X[:, 0]) - .0435) / .020) ** 2 + ((X[:, 2] - 1.391 - .8 * EYE_DZ) / .012) ** 2)) * (X[:, 1] < -.02)
        d[:, 2] += up * w
        d[:, 1] -= up * .5 * w
        return d

    def mouth_key(top, bot, jaw_drop, pout, smile, _):
        """網を割り付けた形（立ち絵の笑顔）からの動き。"""
        d = np.zeros_like(X)
        a, b = I['mouth_curve'](top, bot), I['mouth_curve'](MOUTH_TOP, MOUTH_BOT)
        pa, pb = face_px(a[:, 0], a[:, 1]), face_px(b[:, 0], b[:, 1])
        pa[:, 1] -= pout
        s = pa - pb
        for r, ids in enumerate(I['mrings']):
            w = [.72, 1.0, 1.0][r]
            for j in range(nm):
                d[ids[j]] += s[j] * w
        for j in range(nm):
            d[I['mb'][j]] += s[j] * .24
        if jaw_drop:
            z, y, x = X[:, 2], X[:, 1], np.abs(X[:, 0])
            w = smoothstep(1.354 + MOUTH_DZ, 1.330 + MOUTH_DZ, z - .28 * x) * smoothstep(-.020, -.062, y) * smoothstep(.078, .030, x)
            for ids in I['mrings']:
                w[ids] = 0
            w = np.maximum(w, 0)
            d[:, 2] -= jaw_drop * w
            d[:, 1] += jaw_drop * .35 * w
        return d + (cheek(smile) if smile else 0)

    keys['Blink'] = eye_key([(a, b + .5) for a, b in CLOSE_TOP], [(a, b - .5) for a, b in CLOSE_TOP])                # 少し重ねて、すき間を作らない
    keys['EyeJoy'] = eye_key([(a, b + .5) for a, b in JOY], [(a, b - .7) for a, b in JOY]) + cheek(.0018)
    keys['EyeWide'] = eye_key(WIDE_TOP, [(a, b + (1.0 if 0 < i < 7 else 0)) for i, (a, b) in enumerate(EYE_BOT)])
    keys['EyeAngry'] = eye_key(ANGRY_TOP, ANGRY_BOT)
    keys['EyeSad'] = eye_key(SAD_TOP, SAD_BOT)
    keys['EyeRelax'] = eye_key(RELAX_TOP, RELAX_BOT) + cheek(.0008)
    # 閉じた口を基準の形にして、ほかの口の形はそこからの動きにする
    closed = mouth_key(*MOUTHS['Closed'])
    for k_, v_ in MOUTHS.items():
        if k_ != 'Closed':
            keys['Mouth_' + k_] = mouth_key(*v_) - closed
    X = X + closed

    half = Mesh('SR_Body', 'M_SR_Face')
    half.add(X, Q, uv)

    # まぶたの厚み（輪郭から奥へ 2 段）
    def rim(ids, closed, steps, mat, uvf, flip=False):
        src = np.array(ids)
        cen = X[src].mean(0) if closed else np.array([0, X[src, 1].mean(), X[src, 2].mean()])
        # 縁の頂点は面と分ける（縁の奥向きの面が、まぶたや唇の法線を引っ張らないように）
        prev = np.arange(len(half.v), len(half.v) + len(src))
        half.v.extend(X[src].tolist())
        for k_, dk in keys.items():
            more.setdefault(k_, []).append(dk[src])
        for scale, back, dz in steps:
            def f(P):
                c = P.mean(0) if closed else np.array([0, P[:, 1].mean(), P[:, 2].mean()])
                q = P.copy()
                q[:, 0] = c[0] + (P[:, 0] - c[0]) * scale
                q[:, 2] = c[2] + (P[:, 2] - c[2]) * scale + dz
                q[:, 1] = P[:, 1] + back
                if not closed:
                    q[[0, -1], 0] = 0
                return q
            p = f(X[src])
            base = len(half.v)
            nn = len(src)
            ii = np.arange(base, base + nn)
            half.v.extend(p.tolist())
            for k_, dk in keys.items():
                more.setdefault(k_, []).append(f(X[src] + dk[src]) - p)
            for j in range(nn if closed else nn - 1):
                j2 = (j + 1) % nn
                q = [prev[j], ii[j], ii[j2], prev[j2]]
                half.f.append([int(i) for i in (q if not flip else q[::-1])])
                cs = [uvf(prev[j], j, 0), uvf(ii[j], j, 1), uvf(ii[j2], j2, 1), uvf(prev[j2], j2, 0)]
                half.uv.append([tuple(c) for c in (cs if not flip else cs[::-1])])
                half.m.append(half.mat(mat))
            prev = ii
        return prev

    more = {}
    import eyes as E_
    # まぶたの厚み: ふちから目の面までは 1 mm あまり。上はまつげの色、下は影になった肌の色（肌の色のままだと、下や横から見たときに段が見える）
    lid = lambda i, j, s: tuple(E_.at_uv('lash', .5, .95) if 3 < j % ne < I['top_n'] else E_.at_uv('lid', .5, .5))
    rim(I['eye'], True, [(.997, LID + .0004, 0), (1.06, .0075, 0)], 'M_SR_Eyes', lid)
    # 唇の縁は、口の線と同じ色（肌の色のままだと、口の中との間に明るい線が出る）
    lip = lambda i, j, s: tuple(E_.at_uv('lash_low', .10, .5))
    e1 = rim(I['mouth'], False, [(.985, .0012, 0)], 'M_SR_Eyes', lip)
    # 口の中（袋）
    src = np.array(I['mouth'])
    prev = e1
    nn = len(src)
    # (高さの倍率, 幅の倍率, 奥行き)。幅は奥ほど狭くする（同じ幅で奥へ伸ばすと、横の面が正面から厚みゼロに見えて、描画の誤差で肌の上に点が漏れる）
    prof = [(1.14, 1.03, .0032), (1.26, .99, .0100), (1.30, .92, .0200), (1.10, .78, .0290), (.60, .50, .0350), (.02, .0, .0365)]
    for r, (sc, wx, back) in enumerate(prof):
        def f(P, sc=sc, wx=wx, back=back):
            c = np.array([0, P[:, 1].mean() * .5 - .05, P[:, 2].mean()])
            q = P.copy()
            hh = np.maximum(sc, .02)
            q[:, 0] = P[:, 0] * wx
            zc = 1.3585
            e = P[:, 2] - c[2]
            lim = np.cos(np.linspace(0, np.pi, nn)) * .010 * min(sc, 1.2)                        # 真ん中の上下にふくらませ、口角では 0
            q[:, 2] = c[2] + e * hh * .8 + lim * .55
            q[:, 1] = P[:, 1] * (1 - .25 * min(back / .02, 1)) + back * .9 - .025 * min(back / .02, 1) * 0
            q[[0, -1], 0] = 0
            return q
        p = f(X[src])
        base = len(half.v)
        half.v.extend(p.tolist())
        ii = np.arange(base, base + nn)
        for k_, dk in keys.items():
            more.setdefault(k_, []).append(f(X[src] + dk[src]) - p)
        for j in range(nn - 1):
            half.f.append([int(i) for i in (prev[j], ii[j], ii[j + 1], prev[j + 1])])
            v0, v1 = r / len(prof), (r + 1) / len(prof)
            ang = lambda q: (q / (nn - 1)) * np.pi
            c = lambda q, v: tuple(E_.at_uv('mouth', .5 + .48 * (1 - v * .9) * np.sin(ang(q)), .5 - .48 * (1 - v * .9) * np.cos(ang(q))))
            half.uv.append([c(j, v0), c(j, v1), c(j + 1, v1), c(j + 1, v0)])
            half.m.append(half.mat('M_SR_Eyes'))
        prev = ii

    V = np.asarray(half.v)
    nn_ = half.normals()
    w = np.zeros(len(V))
    w[:n0] = smoothstep(1.322, 1.337, X[:, 2]) * .85
    for r, ids in enumerate(I['rings']):                              # まぶたは表情で動くので、面のとおりの法線に近づける
        w[np.array(ids)] = 0
    w[chain[1]] = 0
    for c_ in chain[1:]:
        w[c_] = 0
    pn = proxy_normal(np.asarray(V))
    pn[:, 0] = np.where(np.abs(V[:, 0]) < 1e-7, 0, pn[:, 0])
    pn = unit(pn + np.array([0, -.55, 0]) * smoothstep(.25, -.35, pn[:, 1])[:, None])          # 正面の影を浅く（立ち絵の顔は全体が明るい）
    half.n = unit(nn_ * (1 - w[:, None]) + pn * w[:, None])
    half.n[np.abs(V[:, 0]) < 1e-7, 0] = 0
    half.n = unit(half.n)
    # 影を出しにくくする度合い（目のまわりと鼻の下。小さな面の向きの乱れが影のしみに見えるため）
    lit = np.zeros(len(V))
    for r, ids in enumerate(I['rings']):
        lit[np.array(ids)] = (.25, .6, .7, .7)[r]
    for ids, k_ in ((I['mb'], .45), (I['mrings'][0], .7), (I['mrings'][1], .8), (I['mrings'][2], .8)):      # 口は大きく動くので、口のまわりも
        lit[np.array(ids)] = k_
    lit[n0:] = .7
    zn = face_px(0.0, 291.0 + NOSE_DY)[2]
    lit[:n0] = np.maximum(lit[:n0], .7 * smoothstep(.016, .010, np.hypot(X[:, 0], (X[:, 2] - zn) * .8)) * (X[:, 1] < -.05))
    chin = X[(X[:, 0] < 1e-6) & (X[:, 1] < -.05), 2].min()                    # あごの先: 正面の陰影と下の面の境目に、小さな影の点が出るため
    lit[:n0] = np.maximum(lit[:n0], .9 * smoothstep(.034, .022, np.hypot(X[:, 0], (X[:, 2] - chin - .012) * 1.3)) * (X[:, 1] < -.05))
    half.attrs['lit'] = lit
    # 目と口のふちには輪郭線を出さない（まつげと、絵に描いた口の線がある）
    thin = np.ones(len(V))
    thin[n0:] = 0
    for ids in list(I['rings']) + list(I['mrings']) + [I['eye'], I['mouth'], I['mb']]:
        thin[np.array(ids)] = 0
    # 目のまわりのくぼみのふちも、下や横から見ると、線の殻がはみ出して余分な線になる
    _, _, d_, _ = socket(X[:, 0], X[:, 2], X[:, 1])
    thin[:n0] *= np.where(X[:, 1] < -.045, smoothstep(26, 40, d_), 1)
    # 口のまわりは、口の形が変わると面がうねって余分な線が出るので消す
    q, zm = X, X[I['mouth'], 2].mean()
    thin[:n0] *= smoothstep(.80, 1.10, np.hypot(q[:, 0] / .036, (q[:, 2] - zm) / .026)) * (q[:, 1] < -.03) + (q[:, 1] >= -.03)
    # 鼻の横のくぼみ: ほおの、鼻のほうを向いた面。真横から見ると、線の殻が鼻に重なって縦の線になる
    thin[:n0] *= np.maximum(smoothstep(.04, .20, nn_[:n0, 0]), 1 - smoothstep(.005, .009, q[:, 0]) * (q[:, 1] < -.035) * (q[:, 2] > zm))
    # 鼻の下: 斜め上から見ると、鼻の下の面の陰から線がはみ出して、鼻と口をつなぐ余分な線になる
    zt = 1.3860 + NOSE_DZ
    thin[:n0] *= 1 - smoothstep(zt - .0010, zt - .0040, q[:, 2]) * (q[:, 2] > zm) * smoothstep(.016, .011, np.abs(q[:, 0])) * (q[:, 1] < -.05)
    half.attrs['outline'] = thin
    half.keys = {k_: V + np.vstack([d] + more[k_]) for k_, d in keys.items()}
    full = half
    mir = half.mirrored()
    # 左右で別の表情（まばたき）にできるように分ける
    zero = np.asarray(mir.v)
    L, R = dict(half.keys), dict(mir.keys)
    half.keys, mir.keys = {}, {}
    for k_ in L:
        if k_.startswith(('Blink', 'EyeJoy', 'EyeWide')):
            half.keys[k_ + '_L'], half.keys[k_ + '_R'] = L[k_], V
            mir.keys[k_ + '_L'], mir.keys[k_ + '_R'] = zero, R[k_]
        else:
            half.keys[k_], mir.keys[k_] = L[k_], R[k_]
    full.join(mir)
    full.weld(2e-6)
    return full, I


EAR_Y = .0085                         # 耳の真ん中の奥行き（動画の横顔）


def ear_mesh():
    """耳（CC0 の Blender Studio の基本の人体の部品を、位置と傾きを合わせて使う）。"""
    import os
    d = np.load(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'ear_cc0.npz'))
    v, f = d['v'].astype(float), d['f']
    lo, hi = v.min(0), v.max(0)
    v = (v - (lo + hi) / 2) / (hi - lo)
    v = v * np.array([.019, .0300, .0560])
    a = np.radians(24)                       # 後ろのふちを外へ開く
    x, y = v[:, 0].copy(), v[:, 1].copy()
    v[:, 0], v[:, 1] = x * np.cos(a) + y * np.sin(a), -x * np.sin(a) + y * np.cos(a)
    b = np.radians(13)                       # 上を外へ、下は顔に付ける
    x, z = v[:, 0].copy(), v[:, 2].copy()
    v[:, 0], v[:, 2] = x * np.cos(b) + z * np.sin(b), -x * np.sin(b) + z * np.cos(b)
    c = np.radians(-8)                       # 横から見て少し後ろへ倒す
    y, z = v[:, 1].copy(), v[:, 2].copy()
    v[:, 1], v[:, 2] = y * np.cos(c) - z * np.sin(c), y * np.sin(c) + z * np.cos(c)
    v += np.array([.0885, EAR_Y, 1.4090])
    m = Mesh('ear', 'M_SR_Face')
    uv = np.stack([.905 + (v[:, 1] - EAR_Y) * 1.9, .10 + (v[:, 2] - 1.38) * 1.9], 1)
    m.add(v, f, uv)
    m.attrs['outline'] = smoothstep(EAR_Y - .0085, EAR_Y - .0025, v[:, 1])             # 前のふちは顔に埋まる。線を出すと、付け根に点線が見える
    return m
