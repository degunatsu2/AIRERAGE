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
EYE_DY, BROW_DY, NOSE_DY, MOUTH_DY = 7.5, 7.0, 1.6, 8.6
_mm = lambda px: -px * .974 / PX_PER_M                 # 画素の下がりを、顔の面での高さの差（m）に
EYE_DZ, BROW_DZ, NOSE_DZ, MOUTH_DZ = (_mm(q) for q in (EYE_DY, BROW_DY, NOSE_DY, MOUTH_DY))
# 目の横の位置と幅: 立ち絵のとおりに置くと、立体では目と目の間が目の幅の 1.42 倍も空いて見える（2026-12-24 の 5 回目の指摘）。
# HoYoverse などの近年の 3D モデル 10 体を正面から測った比率（目と目の間は目の幅の 1.04〜1.39 倍で、平均 1.2 倍。ひとみの間隔は目からあごまでの .9〜1.0）へ寄せた
# 大人の女性は、長身の女性の 3D モデルを目の高さのカメラで見て測り直した（2027-01-02。docs/30）: 目の幅は目からあごまでの .41〜.45、目と目の間は目の幅の 1.0〜1.3 倍、
# 開きの高さは幅の .34〜.40、眉は目の .30〜.33 上、二重の線は .16〜.18 上
EYE_IN_H, EYE_WX = 23.8, .985                          # 目頭の位置（中心線からの画素）と、幅の倍率
EYE_Y0, EYE_HY = 256.5, .86                            # 目の線の高さの倍率と、その動かない高さ（立ち絵の画素）
ex = lambda h: EYE_IN_H + (h - 32.0) * EYE_WX          # 立ち絵の目の中の横の位置 → 立体での位置
EYE_M = (ex(54.0), 255.6 + EYE_DY)                     # 目の開きの真ん中


def down(curve, dy):
    return [(a, b + dy) for a, b in curve]


def eye(*curve):
    """立ち絵の画素で書いた目の線を、立体での位置へ。"""
    return [(float(ex(a)), EYE_Y0 + (b - EYE_Y0) * EYE_HY + EYE_DY) for a, b in curve]


# 高さ z ごとの断面: 半分の幅、いちばん広い所の奥行き、前、後ろ
# あごの線は、近年の 3D モデルを何体も正面から見て決めた比率に合わせた: 口の高さで最大の幅の 7 割強、口とあご先の中間で半分、あご先は丸い弧。
# 口の下から V の字に絞ると、あごがとがって見える（2026-12-24 の指摘）
_W = [(1.3212, 0.0008), (1.3215, 0.0030), (1.3224, 0.0055), (1.3240, 0.0082), (1.3267, 0.0114), (1.3313, 0.0188), (1.3359, 0.0257), (1.3405, 0.0317), (1.3451, 0.0371), (1.3497, 0.0418), (1.3542, 0.0458), (1.3588, 0.0494),
      (1.3634, 0.0526), (1.3680, 0.0556), (1.3732, 0.0590), (1.3816, 0.0641), (1.3909, 0.0695), (1.4048, 0.0762), (1.4141, 0.0800), (1.4327, 0.0842), (1.4600, 0.0862), (1.4700, 0.0864), (1.5000, 0.0850), (1.5300, 0.0766),
      (1.5530, 0.0586), (1.5680, 0.0358), (1.5770, 0.0020)]
# 面は 3 つの層で作る（2026-12-24 の 6 回目の指摘。docs/26 の 2.7）:
#   壁 = ほおと目が載る、平らに近い面（_YF・_YM・_E）。 峰 = 額から鼻すじ・口もと・あごへ続く、真ん中の高まり（_MID・_DOME_W）。 鼻 = 峰の上の小さなくさび（_NOSE_H・_NOSE_W）
# 1 つの丸い面に目もほおも載せると、横顔で目が輪郭の線に触れるほど前に出て、斜めからは目のすぐ下が出っぱって見える。
# HoYoverse などの 3D モデル 6 体を、真横・75・60・45・30 度から見た輪郭の平均に合わせて、壁の数値を最小二乗で決めた
_YM = [(1.3212, -0.0750), (1.3262, -0.0706), (1.3310, -0.0699), (1.3380, -0.0656), (1.3455, -0.0611), (1.3560, -0.0612), (1.3675, -0.0571), (1.3800, -0.0463), (1.3900, -0.0371), (1.4000, -0.0371), (1.4130, -0.0281), (1.4240, -0.0199),
       (1.4330, -0.0131), (1.4440, -0.0087), (1.4560, -0.0058), (1.4690, -0.0040), (1.4850, -0.0059), (1.5050, -0.0046), (1.5300, -0.0040), (1.5530, -0.0040), (1.5680, -0.0040), (1.5770, -0.0040)]
_YF = [(1.3212, -0.0760), (1.3262, -0.0876), (1.3310, -0.0908), (1.3380, -0.0907), (1.3455, -0.0892), (1.3560, -0.0901), (1.3675, -0.0920), (1.3800, -0.0928), (1.3900, -0.0918), (1.4000, -0.0886), (1.4130, -0.0893), (1.4240, -0.0918),
       (1.4330, -0.0960), (1.4440, -0.0975), (1.4560, -0.0969), (1.4690, -0.0990), (1.4850, -0.1040), (1.5050, -0.0998), (1.5300, -0.0854), (1.5530, -0.0600), (1.5680, -0.0370), (1.5770, -0.0060)]
# 断面の角張り（超楕円の次数）
_E = [(1.3212, 2.00), (1.3262, 1.84), (1.3310, 1.86), (1.3380, 1.90), (1.3455, 1.96), (1.3560, 2.11), (1.3675, 2.23), (1.3800, 2.31), (1.3900, 2.34), (1.4000, 2.37), (1.4130, 2.44), (1.4240, 2.60),
      (1.4330, 2.71), (1.4440, 2.79), (1.4560, 2.82), (1.4690, 2.34), (1.4850, 2.25), (1.5050, 2.07), (1.5300, 2.00), (1.5530, 2.00), (1.5680, 2.00), (1.5770, 2.00)]
# 峰: 正面の中心線の奥行き（鼻と唇を除く）と、幅の半分
_MID = [(1.3212, -0.0760), (1.3258, -0.0868), (1.3305, -0.0892), (1.3351, -0.0903), (1.3398, -0.0920), (1.3444, -0.0945), (1.3491, -0.0965), (1.3537, -0.0993), (1.3584, -0.1016), (1.3630, -0.1031), (1.3677, -0.1030), (1.3769, -0.1020),
        (1.3862, -0.1005), (1.3955, -0.0987), (1.4048, -0.0974), (1.4141, -0.0972), (1.4234, -0.0992), (1.4327, -0.1022), (1.4466, -0.1044), (1.4606, -0.1046), (1.4640, -0.1043), (1.4780, -0.1042)]
_DOME_W = [(1.3280, .027), (1.3450, .0255), (1.3560, .0250), (1.3700, .0262), (1.3820, .0272), (1.3940, .0262), (1.4080, .0255), (1.4250, .026), (1.4400, .029), (1.4550, .034), (1.4780, .040)]
_YB = [(1.3212, -.0745), (1.3262, -.0560), (1.3310, -.0400), (1.3380, -.0200), (1.3455, -.0030), (1.3560, .0130), (1.3700, .0330),
       (1.3850, .0520), (1.4000, .0660), (1.4200, .0790), (1.4500, .0905), (1.4800, .0935), (1.5100, .0860),
       (1.5350, .0690), (1.5550, .0480), (1.5680, .0280), (1.5770, .0010)]


# 陰影の向きを決めるための面（形には使わない）。壁と峰に分けた面の向きをそのまま使うと、ほおの影の境目が波打つので、1 つの丸い面の向きを写す
_YM_N = [(1.3212, -.0720), (1.3310, -.0640), (1.3455, -.0450), (1.3560, -.0330), (1.3675, -.0225), (1.3800, -.0130), (1.4000, -.0040), (1.4400, 0.0), (1.5300, -.0040), (1.5770, -.0040)]
_YF_N = [(1.3212, -.0730), (1.3219, -.0772), (1.3240, -.0818), (1.3280, -.0857), (1.3325, -.0880), (1.3375, -.0893), (1.3440, -.0908), (1.3520, -.0932),
         (1.3600, -.0956), (1.3690, -.0975), (1.3770, -.0985), (1.3860, -.0986), (1.3970, -.0980), (1.4070, -.0985), (1.4220, -.1012),
         (1.4390, -.1056), (1.4630, -.1085), (1.4850, -.1078), (1.5050, -.1020), (1.5300, -.0858), (1.5530, -.0600), (1.5680, -.0370), (1.5770, -.0060)]
_E_N = [(1.3212, 2.0), (1.3262, 3.0), (1.3399, 3.1), (1.3500, 3.1), (1.3610, 3.35), (1.3730, 3.6), (1.3820, 3.7), (1.3905, 3.5), (1.3965, 3.2),
        (1.4035, 2.85), (1.4130, 2.55), (1.4215, 2.56), (1.4320, 2.62), (1.4430, 2.62), (1.4560, 2.5), (1.4690, 2.35), (1.5000, 2.08), (1.5300, 2.0), (1.5770, 2.0)]


def _tab(t, z):
    a = np.array(t)
    return pchip(a[:, 0], a[:, 1], z)


def _exp(z):
    """断面の角張り（超楕円の次数）。"""
    return _tab(_E, z)


def _field(p, tabs=None):
    """断面の式。1 より小さければ中。"""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    zz = np.clip(z, 1.3212, 1.5770)
    tm, tf, te = tabs or (_YM, _YF, _E)
    w, ym, yf, yb = (_tab(t, zz) for t in (_W, tm, tf, _YB))
    front = y < ym
    dep = np.where(front, ym - yf, yb - ym)
    # 正面は少し平ら、額と後頭部は丸い
    e = np.where(front, _tab(te, zz), 2.0)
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


# 鼻: 峰からの出っぱりと、幅の半分。眉間からなだらかに反って、先で小さくとがり、下は唇へ斜めに戻る。
# 手本の 3D モデルでは、正面の絵に見える鼻の印（NOSE_DY で動かす）は鼻すじの横にあり、形としての鼻の先は、その 5 mm ほど下にある。
# 印の高さに鼻の先を作ると、横顔で鼻が目に近づき、鼻の下が間延びして見える（2026-12-24 の 6 回目の指摘）
NOSE_TIP = 1.3818
_NOSE_H = [(1.3600, 0.0000), (1.3620, 0.0000), (1.3649, 0.0008), (1.3677, 0.0025), (1.3723, 0.0076), (1.3769, 0.0126), (1.3804, 0.0164), (1.3820, 0.0174), (1.3834, 0.0163), (1.3862, 0.0137), (1.3909, 0.0085), (1.3955, 0.0046),
           (1.4002, 0.0017), (1.4048, 0.0004), (1.4090, 0.0000)]
_NOSE_W = [(1.3600, .0170), (1.3700, .0150), (1.3760, .0125), (1.3818, .0106), (1.3850, .0114), (1.3880, .0130), (1.3910, .0148), (1.3945, .0170), (1.3985, .0195), (1.4090, .0215)]


def dome(x, z):
    """峰の高さ（壁からの出っぱり）。真ん中が平らで、すそがなだらかな山。"""
    zz = np.clip(np.asarray(z, float), 1.3212, 1.4780)
    u = np.abs(x) / _tab(_DOME_W, np.clip(zz, 1.3280, 1.4780))
    return np.maximum(_tab(_YF, zz) - _tab(_MID, zz), 0) * np.maximum(1 - u * u, 0) ** 1.5


def nose(x, z):
    """鼻の高さ。断面は、先では背の細い三角のくさび、上の鼻すじではなだらかな山。"""
    zz = np.clip(np.asarray(z, float), 1.3600, 1.4090)
    t = np.abs(x) / _tab(_NOSE_W, zz)
    r = np.sqrt(t * t + .15 ** 2) - .15
    k = 1 - smoothstep(NOSE_TIP + .0030, NOSE_TIP + .0120, zz)
    return _tab(_NOSE_H, zz) * (k * np.clip(1 - r, 0, 1) ** 1.45 + (1 - k) * np.maximum(1 - t * t, 0) ** 2)


# 唇: 口の線からの高さごとの、峰からの出入り（負が前）。上唇は縦の面で、口の線で 4 mm ほど引っ込み、下唇は 4 mm ほど縦に続いて、
# そのすぐ下で引っ込み、あごへゆるく流れる（手本 6 体の真横の輪郭に共通する形）
MOUTH_Z = 1.3531                                   # 閉じた口の線の、真ん中の高さ
_LIPS = [(-.0140, .0), (-.0105, .0003), (-.0072, .0004), (-.0050, -.0005), (-.0038, -.0012), (-.0026, -.0010), (-.0013, -.0002), (.0, .0006), (.0015, -.0012), (.0030, -.0021), (.0045, -.0020),
         (.0078, -.0011), (.0125, .0)]


def lips(x, r):
    """唇の出入り。r = 口の線からの高さ（上が正）。口角へ向けて消える。"""
    return _tab(_LIPS, np.clip(r, -.0140, .0125)) * (1 - smoothstep(.0050, .0165, np.abs(x)))


def lip_r(x, z):
    """閉じた口の線からの高さ。線は口角へ向けて上がる。"""
    return z - MOUTH_Z - .0030 * np.minimum(np.abs(x) / .0163, 1.2) ** 2


def _detail1(x, z):
    """峰と鼻とあご先。y への足し分（負が前）。"""
    return -dome(x, z) - nose(x, z) - .0010 * np.exp(-((np.abs(x) / .0150) ** 2 + ((z - 1.3262) / .0060) ** 2))


def _detail0(x, z):
    """峰・鼻・唇・あご先。目のふち（socket）は入れない。"""
    return _detail1(x, z) + lips(x, lip_r(x, z))


def skin_y(x, z):
    """顔の面の奥行き（目のふちを除く）。"""
    return front_y(x, z) + _detail0(x, z)


def jaw_weight(x, y, z):
    """あごの動きに付いていく割合（口の高さから下で、正面の側だけ）。"""
    return np.maximum(smoothstep(1.354 + MOUTH_DZ, 1.330 + MOUTH_DZ, z - .28 * np.abs(x)) * smoothstep(-.020, -.062, y) * smoothstep(.078, .030, np.abs(x)), 0)


def jaw_skin(x, z, drop):
    """あごを drop だけ下げたときの、高さ z の肌の奥行き（唇を除く）。下げる前の高さを逆にたどって、その高さの面から求める。"""
    z0 = np.array(z, float)
    for _ in range(12 if drop else 0):
        z0 = z + drop * jaw_weight(x, -.09, z0)
    return front_y(x, z0) + _detail1(x, z0) + .35 * (z0 - z)


def detail(x, z):
    """面の細かな形の全部。y への足し分（負が前）。"""
    d = _detail0(x, z)
    w, off, e, _, gap = socket(x, z, front_y(x, z) + d)
    return d + w * off - gap * (1 - smoothstep(3, 20, e))


# ---------- 目と口の輪郭（中心線からの画素, 縦の画素） ----------

EYE_TOP = eye((32.0, 258.2), (34.2, 254.6), (40.0, 249.8), (48.6, 246.2), (58.6, 244.8), (67.2, 245.8), (73.4, 248.4), (77.2, 252.0))
EYE_BOT = eye((32.0, 258.2), (34.0, 260.8), (39.6, 263.4), (48.8, 265.1), (59.2, 264.9), (67.4, 262.0), (73.6, 257.6), (77.2, 252.0))
# 閉じた目と笑った目。手本（VRM の見本 6 体と、公開のビューワーの 3D モデル。2026-12-25）の弧の高さは、どれも目の幅の .10〜.15 倍で、線は目の高さの真ん中か少し下にある。
# 前は .24（閉じた目）と .31（笑った目）で、引きつって見えた。笑った目は、山を真ん中より少し外に置き、目頭の側を長く下ろす
CLOSE_TOP = eye((32.0, 260.6), (37.2, 263.0), (43.8, 264.6), (51.4, 265.0), (59.6, 264.0), (67.4, 261.6), (73.6, 258.6), (78.4, 255.4))
JOY = eye((32.2, 260.0), (37.0, 257.4), (43.0, 255.0), (51.0, 253.4), (59.8, 252.8), (67.8, 253.4), (74.0, 254.8), (78.6, 256.8))
WIDE_TOP = eye((31.8, 256.8), (33.9, 250.4), (39.6, 244.0), (48.8, 239.6), (59.6, 238.0), (68.4, 239.4), (74.8, 243.2), (78.0, 249.0))
# 感情のまぶた。怒り: 目頭の側を下げて真っすぐに。悲しみ: 目尻の側を下げる。くつろぎ: 上を軽く下げ、下を少し上げる
ANGRY_TOP = eye((32.0, 259.6), (35.4, 256.6), (41.6, 253.4), (50.0, 250.0), (59.4, 246.8), (67.4, 245.8), (73.6, 247.4), (77.3, 251.4))
ANGRY_BOT = eye((32.0, 259.6), (34.4, 261.6), (40.0, 263.6), (49.0, 265.0), (59.5, 264.4), (67.4, 261.2), (73.4, 256.8), (77.3, 251.4))
SAD_TOP = eye((32.0, 257.0), (34.6, 252.8), (40.4, 249.2), (49.0, 247.4), (59.0, 247.8), (67.2, 250.2), (73.2, 253.2), (76.8, 256.2))
SAD_BOT = eye((32.0, 257.0), (33.9, 260.2), (39.6, 263.2), (49.0, 265.0), (59.5, 264.9), (67.0, 262.8), (73.0, 259.6), (76.8, 256.2))
RELAX_TOP = eye((32.0, 258.6), (34.8, 255.8), (40.6, 252.4), (49.2, 250.0), (59.2, 249.2), (67.4, 250.0), (73.6, 251.8), (77.3, 254.2))
RELAX_BOT = eye((32.0, 258.6), (34.2, 260.8), (40.0, 263.2), (49.0, 264.7), (59.5, 264.4), (67.2, 261.4), (73.4, 257.8), (77.3, 254.2))

# 虹彩（中心と半径。画素）。幅は目の開きの 6 割強。上は少しまつげに隠れ、下は下まぶたに触れる
IRIS_C, IRIS_R = (45.0, 250.6 + EYE_DY), (13.6, 15.5)
LID = .0012                                        # まぶたのふちは、目の面のこれだけ手前（目頭では 0。下の lid_gap）
# 目の面の向き: 外へ 20 度、上のほうが手前へ 9 度。手本の 3D モデル 6 体を真横から見ると、虹彩の幅は正面の 3 割ほどで、白目の前のふちは上が手前へ 10 度ほど傾く
EYE_TURN, EYE_LEAN = np.tan(np.radians(20)), -np.tan(np.radians(9))


def _eye_plane():
    """虹彩と白目を載せる平らな面 y = a x + b z + c。奥行き c は、虹彩のふちの所の顔の面の平均に合わせる。"""
    t = np.linspace(0, 2 * np.pi, 32, endpoint=False)
    h, py = IRIS_C[0] + IRIS_R[0] * np.cos(t), IRIS_C[1] + IRIS_R[1] * np.sin(t)
    y = np.full(h.shape, -.08)
    for _ in range(8):
        k = (CAM_DIST + y) / CAM_DIST / PX_PER_M
        x, z = h * k, CAM_Z + (IMG_CY - py) * k
        y = skin_y(x, z)
    return np.array([EYE_TURN, EYE_LEAN, np.mean(y - EYE_TURN * x - EYE_LEAN * z)])


PLANE = _eye_plane()
_CT = spline(EYE_TOP, 60), spline(EYE_BOT, 60)
_CT = np.vstack([_CT[0], _CT[1][::-1][1:-1]]) - np.array(EYE_M)
_CA = np.arctan2(_CT[:, 1], _CT[:, 0])
_CO = np.argsort(_CA)
_CA, _CRR = _CA[_CO], np.hypot(*_CT.T)[_CO]


def _toward(dx, dy, inner, outer, up, low):
    """目の真ん中から見た向きごとの値（目頭の側・目尻の側・上・下）を、向きで滑らかにつなぐ。"""
    r = np.maximum(np.hypot(dx, dy), 1e-6)
    c, s_ = dx / r, dy / r
    return np.where(c < 0, inner, outer) * c * c + np.where(s_ < 0, up, low) * s_ * s_


def lid_gap(dx, dy):
    """まぶたのふちと目の面の間（m）。目頭では 0 にして、白目と肌を同じ面でつなぐ（段があると、横から見たときに境目が溝に見える。2026-12-24 の指摘）。"""
    return LID * np.clip(_toward(dx, dy, -.55, .75, 1.25, .45), 0, 1)


def socket(x, z, y):
    """目のふち。顔の面を、目のまわりで目の面まで寄せる（離れていると、横や下からすき間や段が見える。2026-12-24 の指摘）。
    戻り値は (効き具合 0〜1, 目の面までの差, 輪郭からの外向きの距離（画素）, 虹彩の半径を 1 とした距離, まぶたのふちの浮き)。"""
    x, z, y = np.broadcast_arrays(np.abs(np.asarray(x, float)), np.asarray(z, float), np.asarray(y, float))
    k = PX_PER_M * CAM_DIST / (CAM_DIST + y)
    h, py = x * k, IMG_CY - (z - CAM_Z) * k
    dx, dy = h - EYE_M[0], py - EYE_M[1]
    d = np.hypot(dx, dy) - np.interp(np.arctan2(dy, dx), _CA, _CRR, period=2 * np.pi)
    r = np.hypot((h - IRIS_C[0]) / IRIS_R[0], (py - IRIS_C[1]) / IRIS_R[1])
    reach = _toward(dx, dy, 11, 28, 20, 20)
    return 1 - smoothstep(0, 1, d / reach), PLANE[0] * x + PLANE[1] * z + PLANE[2] - y, d, r, lid_gap(dx, dy)


# 口。網は立ち絵の笑顔（MOUTH_TOP・MOUTH_BOT）で割り付けてから、閉じた口を基準の形にする（口の形は、どれも閉じた口からの動き）。
MOUTH_TOP = [(0, 314.4), (8.0, 314.2), (15.5, 313.3), (20.5, 312.9), (23.6, 315.0)]
MOUTH_BOT = [(0, 327.6), (7.5, 326.8), (14.0, 324.2), (19.5, 320.0), (23.6, 315.0)]
CLOSED = [(0, 318.2), (5.3, 318.0), (10.6, 317.2), (15.4, 315.8), (18.6, 314.4)]
_line = lambda q, o=.12: ([(a, b - o * (i < len(q) - 1)) for i, (a, b) in enumerate(q)], [(a, b + o * (i < len(q) - 1)) for i, (a, b) in enumerate(q)])
# 名前: (上の線, 下の線, あごの下がり, 唇の突き出し, 頬の持ち上がり, 口の線の太さ（上の真ん中, 口角, 下の真ん中。画素）)
MOUTHS = {
    'Closed': (*_line(CLOSED), 0, 0, 0, (.50, .16, .40)),
    # 笑った口。手本では、上の線の反りは幅の .03〜.08 倍でほぼまっすぐ、下の線が丸い弓形で、口角は細くとがる（口角を太く四角く閉じると、引きつって見える）
    'Smile': (*_line([(0, 319.0), (6.5, 318.8), (12.6, 318.0), (17.4, 316.5), (20.6, 314.8)]), 0, 0, .0006, (.50, .16, .40)),      # 閉じた口のほほえみ（立ち絵）
    'A': ([(0, 312.6), (6.4, 312.5), (12.0, 312.9), (16.4, 314.8), (18.4, 318.6)],
          [(0, 338.6), (6.0, 337.6), (11.4, 334.0), (15.8, 327.4), (18.4, 318.6)], .0080, 0, 0, (1.0, 1.5, .8)),
    'I': ([(0, 316.0), (8.0, 315.8), (15.0, 315.1), (19.8, 314.4), (22.2, 313.9)],
          [(0, 322.8), (7.6, 322.5), (14.2, 321.2), (18.9, 318.2), (22.2, 313.9)], .0004, 0, .0004, (.9, 1.1, .7)),
    'U': ([(0, 314.8), (2.6, 315.0), (4.8, 316.0), (6.3, 317.8), (6.8, 320.0)],
          [(0, 325.4), (2.6, 325.1), (4.8, 324.0), (6.3, 322.2), (6.8, 320.0)], .0012, .0022, 0, (.9, .9, .8)),
    'E': ([(0, 313.8), (6.6, 313.7), (12.6, 313.9), (17.4, 315.0), (19.8, 317.6)],
          [(0, 331.0), (6.6, 330.4), (12.4, 327.8), (17.0, 323.2), (19.8, 317.6)], .0040, 0, 0, (1.0, 1.6, .8)),
    'O': ([(0, 312.0), (4.2, 312.4), (7.8, 314.4), (10.2, 318.2), (11.0, 323.0)],
          [(0, 335.0), (4.2, 334.4), (7.8, 332.0), (10.2, 328.0), (11.0, 323.0)], .0062, .0018, 0, (1.0, 1.0, .8)),
    'Joy': ([(0, 315.0), (7.6, 314.8), (14.6, 314.1), (19.6, 313.2), (22.4, 312.4)],
            [(0, 335.4), (7.8, 334.2), (14.6, 329.8), (19.6, 322.2), (22.4, 312.4)], .0066, 0, .0014, (1.0, 1.2, .8)),
    'Angry': (*_line([(0, 316.2), (5.0, 316.5), (10.0, 317.8), (13.6, 319.8), (15.6, 321.8)]), 0, .0004, 0, (.70, .22, .55)),
    'Sad': ([(0, 315.6), (4.0, 315.9), (7.8, 317.4), (10.6, 319.8), (11.8, 322.2)],
            [(0, 323.4), (4.0, 323.2), (7.8, 322.8), (10.4, 322.6), (11.8, 322.2)], .0008, 0, 0, (.95, 1.0, .7)),
    'Relax': (*_line([(0, 318.8), (6.0, 318.6), (11.8, 317.7), (16.6, 316.3), (19.8, 314.8)]), 0, 0, .0010, (.62, .24, .50)),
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
ZR_NOSE = [NOSE_TIP + q for q in (.0100, .0070, .0045, .0023, .0005, -.0018, -.0048, -.0082, -.0116)]
# 口の区画の行。真ん中の行は、閉じた口の口角のすぐ下に合わせる（離れると、口角のまわりで網が裏返る）
ZR_MOUTH = [1.3728 + MOUTH_DZ - .0323 * q for q in (0, .11, .23, .383, .58, .79, 1)]
MOUTH_ROWS, MOUTH_COLS = 6, 7
RING_OUT, RING_CORNER, RING_MIN, RING_OVER, RING_STEP = .5, .35, .008, .005, .5
MOUTH_CORNER = MOUTH_COLS + MOUTH_ROWS // 2         # 口のふちの点のうち、口角の番号
# 口のまわりの輪の割合（0 = 区画のふち、1 = 口のふち）。上唇の角・口の線の上の斜めの面・下唇の縦の面・その下のくぼみに、1 本ずつ通す（粗いと、横顔の唇が多角形に見える）
MOUTH_T = (.22, .42, .60, .72, .80, .89, 1.0)
# 口の動きに付いていく割合（区画のふちは MB_FOLLOW）と、あごの動きに付いていく割合
MB_FOLLOW = .24
mouth_follow = lambda t: np.interp(t, [0, .45, .78], [MB_FOLLOW, .72, 1.0])
jaw_follow = lambda t: np.interp(t, [0, .45], [1.0, 0])


def mouth_rings(outer, inner):
    """口のまわりの輪の位置（正面から見た x, z）。outer = 区画のふち、inner = 口のふち（真ん中の上 → 口角 → 真ん中の下）。
    まっすぐな線で結ぶと、口角のとなりの線が口角の線と交わって網が裏返る（VRM の両面の材質では、口角の外に影色の点が出る）。
    唇から垂直に出て、だんだん区画のふちへ曲がる線（2 次のベジエ）の上に置く。"""
    a, b = np.asarray(inner)[:, [0, 2]], np.asarray(outer)[:, [0, 2]]
    e = np.diff(a, axis=0)
    e = e / np.maximum(np.linalg.norm(e, axis=1, keepdims=True), 1e-9)
    n = np.stack([-e[:, 1], e[:, 0]], 1)                                 # 上の線は上向き、下の線は下向き
    n = unit(np.vstack([[[0, 1]], n[:-1] + n[1:], [[0, -1]]]))
    k = MOUTH_CORNER                                                     # 口角は、口の線の延びる向きへ短く出てから、すぐ区画のふちへ向かう
    n[k] = unit(unit(a[k] - a[k - 1]) - unit(a[k + 1] - a[k]))
    L = np.maximum(np.linalg.norm(b - a, axis=1), RING_MIN) * RING_OUT
    L[k] *= RING_CORNER
    c = a + n * L[:, None]
    # 口角のほうが高い（低い）口では、となりの線が口角を越えて上（下）を回るように
    i = np.arange(len(a))
    over = RING_OVER * (1 + RING_STEP * (np.abs(i - k) - 1))
    c[:, 1] += np.where(i < k, smoothstep(k - 5, k - 1, i) * np.maximum(a[k, 1] + over - c[:, 1], 0), 0)
    c[:, 1] -= np.where(i > k, smoothstep(k + 5, k + 1, i) * np.maximum(c[:, 1] - a[k, 1] + over, 0), 0)
    return [(1 - s) ** 2 * a + 2 * s * (1 - s) * c + s * s * b for s in 1 - np.array(MOUTH_T)]


ZR_CHIN = [1.3334, 1.3302, 1.3266, 1.3240, 1.3222]


def neck_ring(th, k):
    """首の輪。k=0 があごの付け根、1 が襟の中へ隠れる下の端。"""
    s, c = np.sin(th), -np.cos(th)
    z0 = 1.3345 + .0335 * (1 + c) / 2 + .0090 * np.abs(s)      # あごの裏は、真横から見てほぼ水平に首まで続く
    z = z0 + (1.216 - z0) * k
    # タートルネックの中へまっすぐ入る（見えるのは、あごの下の 1〜2 cm だけ）
    rx = pchip([1.216, 1.262, 1.292, 1.313, 1.330, 1.3475, 1.380], [.0360, .0345, .0328, .0318, .0308, .0298, .0296], z)
    ryf = pchip([1.216, 1.262, 1.300, 1.3475, 1.380], [.0345, .0335, .0325, .0310, .0306], z)
    ryb = pchip([1.216, 1.262, 1.310, 1.3475, 1.380], [.0360, .0345, .0325, .0318, .0318], z)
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
    zr = np.r_[ZR_TOP, np.linspace(*ZR_EYE, EYE_ROWS + 1), np.linspace(ZR_EYE[1], ZR_MOUTH[0], len(ZR_NOSE) + 2)[1:-1], ZR_MOUTH, ZR_CHIN]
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
    nt = MOUTH_CORNER

    def mouth_curve(top, bot):
        a = spline(top, nt + 1)
        b = spline(bot, nm - nt)
        return np.vstack([a, b[::-1][1:]])

    mc = mouth_curve(MOUTH_TOP, MOUTH_BOT)
    mp = face_px(mc[:, 0], mc[:, 1])
    prev = mb
    m_rings = []
    for t in MOUTH_T:
        ids = [new(np.asarray(pts[mb[k]]) * (1 - t) + mp[k] * t, t == 1 or k in (0, nm - 1)) for k in range(nm)]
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
    # 口の輪も、ふちに近いほど狭く、等しい割合で並べる（ならすだけだと、真ん中の列だけがずれて、唇に縦の折れ目ができる）
    for ids, p in zip(m_rings[:-1], mouth_rings(X[mb], mp)):
        X[ids, 0], X[ids, 2] = p.T
        X[ids, 1] = front_y(X[ids, 0], X[ids, 2])
    # 鼻すじの付け根は曲がりが急なので、正中の近くの行をそこへ寄せる（等しい間だと、横顔の線が多角形に見える）
    ns = np.nonzero((X[:, 0] < .0124) & (X[:, 1] < -.05) & (X[:, 2] > 1.3888) & (X[:, 2] < 1.4398))[0]
    X[ns, 2] += np.interp(X[ns, 2], [1.3888, 1.3918, 1.3944, 1.4008, 1.4071, 1.4141, 1.4216, 1.4299, 1.4398], [0, -.0006, -.0006, -.0029, -.0041, -.0041, -.0031, -.0014, 0]) * (1 - smoothstep(.0014, .0124, X[ns, 0]))
    X[ns, 1] = front_y(X[ns, 0], X[ns, 2])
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
                nrow=nrow, ne=ne, nm=nm, eye_curve=eye_curve, mouth_curve=mouth_curve, base=base, top_n=top_n, neck=neck_rows, under=under)
    return X, quads, info


def lid_shift(info, top, bot):
    """目の輪郭を別の形にしたときの、顔の頂点の動き（輪ごとに弱まる）。"""
    con = info['eye_curve'](top, bot)
    return face_px(con[:, 0], con[:, 1]) - face_px(*info['eye_curve'](EYE_TOP, EYE_BOT).T)




class Front:
    """できあがった顔の網を正面から見た、いちばん手前の面の奥行き。細い帯や白目を、本物の面に合わせて置くときに使う。"""

    def __init__(self, v, faces):
        v = np.asarray(v, float)
        T = np.array([(q[0], q[t], q[t + 1]) for q in map(list, faces) for t in range(1, len(q) - 1)])
        c = v[T].mean(1)
        self.t = v[T[(c[:, 1] < -.030) & (np.abs(c[:, 0]) < .078) & (c[:, 2] > 1.36)]]

    def __call__(self, x, z):
        """(x, z) の所の y。面がない所（目や口の開いた所）は +1。"""
        x, z = (np.asarray(q, float).ravel()[:, None] for q in (x, z))
        a, b, c = self.t[:, 0], self.t[:, 1], self.t[:, 2]
        d = (b[:, 2] - c[:, 2]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 2] - c[:, 2])
        d = np.where(np.abs(d) < 1e-12, 1e-12, d)
        u = ((b[:, 2] - c[:, 2]) * (x - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z - c[:, 2])) / d
        w = ((c[:, 2] - a[:, 2]) * (x - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z - c[:, 2])) / d
        e = -1e-6
        y = np.where((u >= e) & (w >= e) & (u + w <= 1 - e), u * a[:, 1] + w * b[:, 1] + (1 - u - w) * c[:, 1], 1.0)
        return y.min(1)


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
    """陰影の境目をきれいにするための、鼻や目のくぼみを含まない丸い面の法線。断面に沿った角度が同じ、丸い面の上の点へ移してから向きを求める。"""
    zz = np.clip(p[:, 2], 1.3212, 1.5770)
    w, ym, yb, m, f = (_tab(t, zz) for t in (_W, _YM, _YB, _YM_N, _YF_N))
    e, en = _exp(zz), _tab(_E_N, zz)
    t = np.arcsin(np.minimum(np.abs(p[:, 0] / w), .9999) ** (e / 2))              # 断面の角度: 0 = 正面、90 度 = 真横
    front = p[:, 1] < ym
    q = p.copy()
    q[:, 0] = np.where(front, np.sign(p[:, 0]) * w * np.sin(t) ** (2 / en), p[:, 0])
    q[:, 1] = np.where(front, m - (m - f) * np.cos(t) ** (2 / en), m + (p[:, 1] - ym) / np.maximum(yb - ym, 1e-4) * (yb - m))
    d = 1.5e-3
    g = np.stack([(_field(q + k, (_YM_N, _YF_N, _E_N)) - _field(q - k, (_YM_N, _YF_N, _E_N))) for k in np.eye(3) * d], -1)
    return unit(g)


# ---------- 組み立て ----------

def neck_zeff(X, I):
    """首の UV の縦は、あごの線からの長さで下へ続ける。首の段の並び（あごの線から下へ）と一緒に返す。"""
    zeff = X[:, 2].copy()
    chain = [I['vid'][I['nrow'] - 1], *I['under'], *I['neck']]
    for a, b in zip(chain[:-1], chain[1:]):
        zeff[b] = zeff[a] - np.linalg.norm(X[b] - X[a], axis=1) * .92
    return zeff, chain


def neck_band(front, side):
    """あごの下の、いつも影にする所のふち（UV）。上は、あごの裏の 1 段目。下は、高さ front（正面）〜 side（横から後ろ）の線。"""
    X, _, I = build_face()
    zeff, chain = neck_zeff(X, I)
    ids = np.array(chain[3:])                                              # 首の段だけ: 段 × 列
    th = I['th']
    zl = front + (side - front) * smoothstep(.15, 1.0, np.abs(np.sin(th)) + (np.cos(th) < 0))
    low = np.array([np.interp(-zl[j], -X[ids[:, j], 2], zeff[ids[:, j]]) for j in range(len(th))])
    a, b = (face_uv(np.stack([np.sin(th), -np.cos(th), z], 1)) for z in (zeff[chain[1]], low))
    return a, b


def face_mesh():
    X, Q, I = build_face()
    n0 = len(X)
    ne, nm = I['ne'], I['nm']
    vid, ncol, nrow = I['vid'], I['ncol'], I['nrow']
    jaw = vid[nrow - 1]
    zeff, chain = neck_zeff(X, I)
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

    # 唇の厚みは、閉じた口での線からの高さで決めて、口の形が変わっても唇に付いていく
    a0, b0 = I['mouth_curve'](*MOUTHS['Closed'][:2]), I['mouth_curve'](MOUTH_TOP, MOUTH_BOT)
    s0 = face_px(a0[:, 0], a0[:, 1]) - face_px(b0[:, 0], b0[:, 1])
    rel = np.zeros(len(X))
    rings = [(np.array(ids), t) for ids, t in zip((I['mb'], *I['mrings']), (0, *MOUTH_T))]
    mb, mr = rings[0][0], rings[-1][0]

    def ring_xz(s, d):
        """口のふちを s だけ動かしたときの、輪ごとの (x, z)。区画のふちは、あごの動き d に、口の動きの 4 分の 1 を足した所。"""
        out = X[mb] + d[mb] + s * MB_FOLLOW
        return [out[:, [0, 2]], *mouth_rings(out, X[mr] + s)]

    for (ids, _), q in zip(rings, ring_xz(s0, np.zeros_like(X))):
        rel[ids] = lip_r(*q.T)

    def mouth_key(top, bot, jaw_drop, pout, smile, _):
        """網を割り付けた形（立ち絵の笑顔）からの動き。"""
        d = np.zeros_like(X)
        a, b = I['mouth_curve'](top, bot), I['mouth_curve'](MOUTH_TOP, MOUTH_BOT)
        s = face_px(a[:, 0], a[:, 1]) - face_px(b[:, 0], b[:, 1])
        s[:, 1] = 0
        if jaw_drop:
            w = jaw_weight(*X.T)
            for ids, t in rings:
                w[ids] *= jaw_follow(t)
            d[:, 2] -= jaw_drop * w
            d[:, 1] += jaw_drop * .35 * w
        # 口のまわりの輪は、正面から見た位置を動かしてから、その高さの肌の面へ載せ直す（奥行きも一緒に動かすと、横顔で唇がくちばしのように飛び出す。2026-12-24 の指摘）
        for (ids, t), q in zip(rings, ring_xz(s, d)):
            d[ids, 0], d[ids, 2] = (q - X[ids][:, [0, 2]]).T
            d[ids, 1] = jaw_skin(*q.T, jaw_drop) + lips(q[:, 0], rel[ids]) - pout * mouth_follow(t) - X[ids, 1]
        return d + (cheek(smile) if smile else 0)

    def crease(dy):
        """目を閉じると、二重の線は両端だけがまぶたに引かれて「へ」の字に反る。真ん中も dy（画素）だけ下ろして、浅い弧に保つ。"""
        d = np.zeros_like(X)
        q = to_px(X) - (IMG_CX, 0)
        u, v = (q[:, 0] - 52) ** 2, q[:, 1] - 237.0 - EYE_DY              # 線の真ん中（eyes.FOLD_C）。上は眉の下までで消す
        d[:, 2] = _mm(dy) * (np.exp(-u / 13 ** 2) + .9 * np.exp(-u / 27 ** 2)) * np.exp(-(v / np.where(v < 0, 6.0, 9.0)) ** 2) * (X[:, 1] < -.03)
        return d

    keys['Blink'] = eye_key([(a, b + .5) for a, b in CLOSE_TOP], [(a, b - .5) for a, b in CLOSE_TOP]) + crease(2.8)                # 少し重ねて、すき間を作らない
    keys['EyeJoy'] = eye_key([(a, b + .5) for a, b in JOY], [(a, b - .7) for a, b in JOY]) + crease(1.9) + cheek(.0018)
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

    half = Mesh('ST_Body', 'M_ST_Face')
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
    # 目頭のまわりは、ふちと目の面の差がないので、肌の色へ移す
    near = lambda j: float(np.clip(1.25 - min(j % ne, ne - j % ne) / 3.2, 0, 1))
    lid = lambda i, j, s: tuple(E_.at_uv('lash', .5, .95) if 3 < j % ne < I['top_n'] else E_.at_uv('lid', .12 + .76 * near(j), .5))
    con = I['eye_curve'](EYE_TOP, EYE_BOT) - np.array(EYE_M)
    rim(I['eye'], True, [(.997, lid_gap(con[:, 0], con[:, 1]) + .0004, 0), (1.06, .0075, 0)], 'M_ST_Eyes', lid)
    # 唇の縁は、口の線と同じ色（肌の色のままだと、口の中との間に明るい線が出る）
    lip = lambda i, j, s: tuple(E_.at_uv('line', .10, .5))
    e1 = rim(I['mouth'], False, [(.985, .0012, 0)], 'M_ST_Eyes', lip)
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
            half.m.append(half.mat('M_ST_Eyes'))
        prev = ii

    V = np.asarray(half.v)
    nn_ = half.normals()
    w = np.zeros(len(V))
    w[:n0] = smoothstep(1.322, 1.337, X[:, 2]) * .85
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
    for ids, t in rings:                                                                                  # 口は大きく動くので、口のまわりも
        lit[ids] = np.interp(t, [0, .45, .78], [.45, .7, .8])
    lit[n0:] = .7
    zn = NOSE_TIP
    lit[:n0] = np.maximum(lit[:n0], .7 * smoothstep(.016, .010, np.hypot(X[:, 0], (X[:, 2] - zn) * .8)) * (X[:, 1] < -.05))
    chin = X[(X[:, 0] < 1e-6) & (X[:, 1] < -.05), 2].min()                    # あごの先: 正面の陰影と下の面の境目に、小さな影の点が出るため
    lit[:n0] = np.maximum(lit[:n0], .9 * smoothstep(.034, .022, np.hypot(X[:, 0], (X[:, 2] - chin - .012) * 1.3)) * (X[:, 1] < -.05))
    # 顔の前とほおは、いつも明るい面にする。影は、ほおの後ろ（正面から 58 度より先）から耳へ向けて、ゆっくり出る。
    # 手本の長身の女性は、どの向きから見ても額とほおに影のふちがなく、耳と首へ向けてだけ、やわらかく暗くなる（2027-01-02 の指摘）
    az_ = np.degrees(np.arctan2(np.abs(X[:, 0]), -(X[:, 1] + .010)))
    side = 1 - smoothstep(58, 96, az_)
    face_ = np.ones(n0)
    face_[np.array([c_ for q_ in chain[1:] for c_ in q_])] = 0                                                # あごの裏と首は、今までどおり影
    lit[:n0] = np.maximum(lit[:n0], 1.05 * side * face_)
    half.attrs['lit'] = lit
    # 目と口のふちには輪郭線を出さない（まつげと、絵に描いた口の線がある）
    thin = np.ones(len(V))
    thin[n0:] = 0
    for ids in list(I['rings']) + list(I['mrings']) + [I['eye'], I['mouth'], I['mb']]:
        thin[np.array(ids)] = 0
    # 目のまわりのくぼみのふちも、下や横から見ると、線の殻がはみ出して余分な線になる
    d_ = socket(X[:, 0], X[:, 2], X[:, 1])[2]
    thin[:n0] *= np.where(X[:, 1] < -.045, smoothstep(26, 40, d_), 1)
    # 口のまわりは、口の形が変わると面がうねって余分な線が出るので消す
    q, zm = X, X[I['mouth'], 2].mean()
    thin[:n0] *= smoothstep(.80, 1.10, np.hypot(q[:, 0] / .036, (q[:, 2] - zm) / .026)) * (q[:, 1] < -.03) + (q[:, 1] >= -.03)
    # 鼻の横のくぼみ: ほおの、鼻のほうを向いた面。真横から見ると、線の殻が鼻に重なって縦の線になる
    thin[:n0] *= np.maximum(smoothstep(.04, .20, nn_[:n0, 0]), 1 - smoothstep(.005, .009, q[:, 0]) * (q[:, 1] < -.035) * (q[:, 2] > zm))
    # ほおは、前を向いた面（22 度）から横を向いた面（38 度）へ、ゆっくり太くする。口のまわりの 0 から急に太くすると、線の殻の面が傾いて、
    # 真横から見たときに口の横へ三日月の線が浮く（斜めの輪郭になるのは、向き 30 度以上の面）
    az = np.degrees(np.arctan2(nn_[:n0, 0], -nn_[:n0, 1]))
    thin[:n0] *= 1 - smoothstep(38, 22, az) * smoothstep(.017, .021, q[:, 0]) * smoothstep(zm - .030, zm - .018, q[:, 2]) * (1 - smoothstep(NOSE_TIP + .012, NOSE_TIP + .020, q[:, 2])) * (q[:, 1] < -.03)
    # 鼻の下: 斜め上から見ると、鼻の下の面の陰から線がはみ出して、鼻と口をつなぐ余分な線になる
    zt = NOSE_TIP
    thin[:n0] *= 1 - smoothstep(zt - .0010, zt - .0040, q[:, 2]) * (q[:, 2] > zm) * smoothstep(.016, .011, np.abs(q[:, 0])) * (q[:, 1] < -.05)
    # 横顔の線は、鼻の下からあごまで途切れないように、正中の帯にだけ出す（口のふちは半分の太さ、鼻すじは上へ行くほど細く）。
    # 帯は、下唇より下で少し広くする（狭いと 75 度の向きであごの線が切れ、下唇から広いと 60 度の向きで口の横に二重の線が出る）
    low = smoothstep(zm - .003, zm - .014, q[:, 2])
    lower = smoothstep(zm + .0005, zm - .0010, q[:, 2]) * (1 - low)                                        # 下唇の丸みは、60 度の向きで自分の輪郭を持つ
    prof = smoothstep(.0050 + .0085 * low - .0026 * lower, .0016 + .0080 * low - .0012 * lower, q[:, 0]) * (q[:, 1] < -.05) * np.where(np.isin(np.arange(n0), I['mouth']), .45, .80)
    thin[:n0] = np.where(q[:, 2] < zt + .0015, np.maximum(thin[:n0], prof), thin[:n0])
    # 鼻すじから額へは、正中の細い帯だけに細く出す。鼻すじの横に出すと、斜めから見た鼻の線が「く」の字に折れる（手本では、鼻の先から下へ流れる 1 本だけ）
    up = smoothstep(zt - .0004, zt + .0022, q[:, 2]) * smoothstep(1.4600, 1.4440, q[:, 2]) * smoothstep(.028, .020, q[:, 0]) * (q[:, 1] < -.05)
    thin[:n0] = thin[:n0] * (1 - up) + up * (.30 + .20 * smoothstep(zt + .010, zt + .020, q[:, 2])) * smoothstep(.0048, .0014, q[:, 0])
    # あごの裏と首の谷: 太いままだと、となりの面の殻どうしが交わって、首の内側へ小さなトゲが飛び出す
    for ids, k_ in ((I['under'][1], .50), (I['neck'][0], .0), (I['neck'][1], .45)):
        thin[np.array(ids)] *= k_
    half.attrs['outline'] = thin
    # 頭の骨に付いていく割合。あごの裏までは頭と一緒に動かし、曲がりは首の上のほうの段で受ける（あごの線が首の骨に引かれると、首をかしげたときに輪郭がぎざぎざに折れる）
    half.attrs['skull'] = np.ones(len(V))
    for ids, k_ in zip(I['neck'], (.92, .72, .50, .31, .17, .08, .03, 0, 0, 0)):
        half.attrs['skull'][np.array(ids)] = k_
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
    m = Mesh('ear', 'M_ST_Face')
    uv = np.stack([.905 + (v[:, 1] - EAR_Y) * 1.9, .10 + (v[:, 2] - 1.38) * 1.9], 1)
    m.add(v, f, uv)
    m.attrs['outline'] = smoothstep(EAR_Y - .0085, EAR_Y - .0025, v[:, 1])             # 前のふちは顔に埋まる。線を出すと、付け根に点線が見える
    return m
