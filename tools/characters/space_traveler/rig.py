"""骨と重み、確認用のポーズ（docs/30）。

- 骨の名前と並びは Unity の Humanoid に取り込める形。左右は本人の左（+x）を .L とする。
- 重みは、服のどの部品も「元の位置」から同じ式で決める。重なった部品（体・シャツ・コート・ズボン）が同じだけ動くので、突き抜けにくい。
- 揺れの骨: 前髪 2、横の房 4 × 2、後ろの長い髪 6 × 3、左右へ流れる束 5 × 2、コートのすそ 5 × 4 列 × 2（docs/27 の 7.6）。
  swing() は、この骨を「重力で元の形に垂れながら、脚・胴・腕に当たったら外へ逃げる」位置へ置く計算。確認のポーズで使う（VRM と Unity では、揺れの仕組みが同じことをする）。
Blender から独立した計算なので、python3 rig.py で重みの合計や 1 頂点の骨の数も確かめられる。
"""
import os

import numpy as np

from srkit import *
import balance as BL
import boots as BT
import coat as CO
import eyes as E
import hair as HR
import handmesh as HM
import pants as PT
from headspace import to_head, to_world

HERE = os.path.dirname(os.path.abspath(__file__))
SHO, ELB, WRI = CO.SHO, CO.ELB, HM.WRIST          # 肩（上腕の骨の頭）、ひじ、手首
HIP = np.array([.0700, -.0050, .9400])           # 股関節。高さは、大人の女性の 3D モデル 3 体の割合（足首から目までの .62）
KNE = np.array([.0846, .0050, .5350])            # ひざ
ANK = np.array([PT.AX, PT.AY, .1100])            # 足首
BALL, TOE = BT.place(np.array([0, -.1040, .0240])), BT.place(np.array([0, -.1700, .0200]))

# 指（素体の座標）: 付け根、第 2 関節、第 1 関節、先
_FINGERS = HM.JOINTS
_SEG = ('Proximal', 'Intermediate', 'Distal')
EYE = E.iris_plane(*E.IRIS_C) + E.NORMAL * .0550     # 目の骨: 虹彩の面から、面に垂直に 5.5 cm 奥（視線を振っても、虹彩がまぶたの面から離れない）


# ---------------------------------------------------------------- 揺れの骨の節

def _along(pts, f):
    """折れ線 pts の、長さの割合 f の点。"""
    c = spline(np.asarray(pts, float), 400)
    s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))] / np.linalg.norm(np.diff(c, axis=0), axis=1).sum()
    return np.stack([np.interp(f, s, c[:, k]) for k in range(3)], 1)


def _mid(e):
    """房の左右のふち（free で書いた 3 つ組の点）の真ん中の線。頭から離れた所だけ: 毛先からそろえて、両方のふちに free の点がある所まで。"""
    L, R = ([np.asarray(q, float) for q in e[k] if len(q) == 3][1:] for k in 'LR')                        # 1 つ目は頭のてっぺんの付け根
    n = min(len(L), len(R))
    return [(a + b) / 2 for a, b in zip(L[-n:], R[-n:])]


BACK_Z = (1.395, 1.300, 1.195, 1.090, .985, .885, .785)              # 後ろの長い髪の節（立ち絵の枠の高さ）。最後が毛先
BACK_TH = {'': 180, '.L': 122, '.R': 238}                            # 3 本の鎖の向き（度。hair.surf と同じ）
BANG_T = np.array([.46, .74, 1.0])                                   # 前髪の節（分け目からの長さの割合）
_bang = HR.lay(S=np.full((3, 1), .5), t=BANG_T, **HR._SWEEP)[:, 0]
# 鎖の名前 → (親の骨, 節の点（頭の枠。コートは立ち絵の枠）)
HAIR = {'HairBang': ('Head', _bang)}
for _s, _e in (('.L', HR._LEFT), ('.R', HR._RIGHT)):
    HAIR['HairSide' + _s] = ('Head', _along(_mid(_e), [0, .26, .51, .76, 1.0]))
for _s, _t in BACK_TH.items():
    HAIR['HairBack' + _s] = ('Head', np.array([HR.drape(_t, z, .92) for z in BACK_Z]))
for _s, _i in (('.L', 0), ('.R', HR.FLOW_L)):
    HAIR['HairFlow' + _s] = ('Head', _along(HR.FLOW[_i][0], [0, .15, .33, .52, .74, 1.0]))

COLS = ('CoatFront', 'CoatSide', 'CoatRear', 'CoatBack')             # すその 4 列（前のふち → 背中の割れ目）
COL_F = np.array([.05, .36, .67, .95])                               # 腰の線の上の位置（前の切り込み 0 → 背中の真ん中 1）
COAT_T = np.array([0, .19, .39, .59, .79, 1.0])                      # 節（腰の線からすそまでの長さの割合）


def _skirt():
    """すその骨の節: 表と裏地の間の面の上。"""
    S, f = CO.skirt(CO.body_rows())
    L = np.linalg.norm(np.diff(S, axis=0), axis=2).mean(1)
    t = np.r_[0, np.cumsum(L)] / L.sum()
    o = {}
    for n, k in zip(COLS, COL_F):
        col = np.array([[np.interp(k, f, S[r, :, a]) for a in range(3)] for r in range(len(S))])
        p = np.stack([np.interp(COAT_T, t, col[:, a]) for a in range(3)], 1)
        o[n] = p * [.985, .985, 1]
    return o


_COAT = _skirt()
COAT = {n + sd: ('JacketHem' + sd if n == 'CoatFront' else 'Hips', p * [x, 1, 1]) for n, p in _COAT.items() for sd, x in (('.L', 1), ('.R', -1))}
CHAINS = {**HAIR, **COAT}


def link(k, i):
    """鎖 k の i 番目（1 から）の骨の名前。HairSide.L → HairSide1.L。"""
    a, sd = (k[:-2], k[-2:]) if k.endswith(('.L', '.R')) else (k, '')
    return f'{a}{i}{sd}'


HINGE = np.array([.0880, -.0980, 1.0520])        # コートの前（短い先と腰のポケット）が持ち上がる軸

HEM_AXIS = (1.0, .4, -.5)                        # 回す軸（本人の左）。傾けると、ももの丸みに沿って、外側が高く・外へ開いて持ち上がる


def hem_axis(sd):
    return unit(np.array(HEM_AXIS) * ((1, 1, 1) if sd == '.L' else (1, -1, -1)))


def bones():
    """名前 → (親, 頭, 尾, 回す面の向き)。"""
    b = {}
    f = (0, -1, 0)
    b['Hips'] = (None, (0, .0060, .9850), (0, .0080, 1.0400), f)
    b['Spine'] = ('Hips', (0, .0080, 1.0400), (0, .0080, 1.1200), f)
    b['Chest'] = ('Spine', (0, .0080, 1.1200), (0, .0160, 1.2050), f)
    b['UpperChest'] = ('Chest', (0, .0160, 1.2050), (0, .0300, 1.3200), f)
    b['Neck'] = ('UpperChest', (0, .0300, 1.3200), (0, .0140, 1.3880), f)
    b['Head'] = ('Neck', (0, .0140, 1.3880), (0, .01723, 1.6000), f)                  # 先（尾）だけ頭の枠（balance.settle）
    for sd, x in (('.L', 1), ('.R', -1)):
        m = lambda p: tuple(np.asarray(p, float) * (x, 1, 1))
        b['Shoulder' + sd] = ('UpperChest', m((.0170, .0090, 1.3040)), m(SHO), f)
        b['UpperArm' + sd] = ('Shoulder' + sd, m(SHO), m(ELB), f)
        # 二の腕の「振り」だけを受け取る補助の骨。ねじれは受け取らない（follow を参照）。肩の近くの布は、こちらに付ける
        b['ArmSwing' + sd] = ('Shoulder' + sd, m(SHO), m(ELB), f)
        b['LowerArm' + sd] = ('UpperArm' + sd, m(ELB), m(WRI), f)
        ax = unit(np.mean([_FINGERS[k][0] for k in HM.NAMES], 0) - WRI)
        b['Hand' + sd] = ('LowerArm' + sd, m(WRI), m(WRI + ax * .055), f)
        for k, q in _FINGERS.items():
            pr = 'Hand' + sd
            for i, s in enumerate(_SEG):
                n = f'{k}{s}{sd}'
                b[n] = (pr, m(q[i]), m(q[i + 1]), f)
                pr = n
        b['UpperLeg' + sd] = ('Hips', m(HIP), m(KNE), f)
        b['LowerLeg' + sd] = ('UpperLeg' + sd, m(KNE), m(ANK), f)
        b['Foot' + sd] = ('LowerLeg' + sd, m(ANK), m(BALL), (0, 0, 1))
        b['Toes' + sd] = ('Foot' + sd, m(BALL), m(TOE), (0, 0, 1))
        # コートの前（短い先と、すその前のふちの付け根）。ももを上げると、押し上げられる（follow を参照）
        a = hem_axis(sd)
        d = m((.012, -.008, -.115))
        d = d - a * (a @ d)                                           # 骨の X 軸が、回す軸と平行になるようにする（VRM は、この軸の回転だけを写す）
        b['JacketHem' + sd] = ('Hips', m(HINGE), tuple(np.array(m(HINGE)) + d), tuple(np.cross(-a, unit(d))))
        # 目: 凹んだ虹彩が白目の面に沿って動くように、回す中心を奥に置く
        b['Eye' + sd] = ('Head', m(EYE), m(EYE + np.array([0, -.030, 0])), (0, 0, 1))
    for k, (pr, q) in CHAINS.items():
        for i in range(len(q) - 1):
            n = link(k, i + 1)
            b[n] = (pr, tuple(q[i]), tuple(q[i + 1]), f)
            pr = n
    return b


BONES = bones()
HELPERS = ('JacketHem', 'ArmSwing')             # 人が回さない骨（ほかの骨の向きから follow が決める）


# ---------------------------------------------------------------- 重み

class W(dict):
    def __init__(self, n):
        super().__init__()
        self.n = n

    def add(self, k, w):
        self[k] = self.get(k, np.zeros(self.n)) + np.broadcast_to(w, self.n)

    def scale(self, w):
        for k in self:
            self[k] = self[k] * w
        return self

    def mix(self, o, w):
        """自分を 1 - w 倍して、o を w 倍で足す。"""
        self.scale(1 - w)
        for k, v in o.items():
            self.add(k, v * w)
        return self


def ramp(x, a, b):
    return smoothstep(a, b, x)


def spine(p, w=1.0, head=True, chin=False, skull=0.0):
    """胴と首: 高さで Hips → … → Head を渡す（立ち絵の枠の位置）。chin = あごの下を頭と動かす。skull = 頭に付いていく割合の下限（顔とあごと、首の上のほう）。"""
    z, y = p[:, 2], p[:, 1]
    o = W(len(p))
    s1, s2, s3 = ramp(z, 1.005, 1.075), ramp(z, 1.075, 1.165), ramp(z, 1.160, 1.250)
    nk = ramp(z, 1.303, 1.351) if head else 0 * z
    hd = ramp(z, 1.349, 1.398) if head else 0 * z
    if chin:
        hd = np.maximum(np.maximum(hd, ramp(y, -.027, -.051) * ramp(z, 1.350, 1.371)), skull)
        nk = np.maximum(nk, hd)
    o.add('Hips', (1 - s1) * w)
    o.add('Spine', s1 * (1 - s2) * w)
    o.add('Chest', s2 * (1 - s3) * w)
    o.add('UpperChest', s3 * (1 - nk) * w)
    o.add('Neck', nk * (1 - hd) * w)
    o.add('Head', hd * w)
    return o


def legs(p, o, amount=1.0):
    """腰から下を脚の骨へ渡す。o は腰から上の重み。"""
    x, z = p[:, 0], p[:, 2]
    up = 1 - ramp(z, .878, 1.004)
    lat = ramp(np.abs(x), -.004, .050)
    low = 1 - ramp(z, .842, .872)
    lg = up * (lat + (1 - lat) * low) * amount
    o.scale(1 - lg)
    kn = 1 - ramp(z, .480, .590)
    an = 1 - ramp(z, .134, .184)
    for sd, on in (('.L', x >= 0), ('.R', x < 0)):
        # 真ん中の近くは左右で分ける
        o.add('UpperLeg' + sd, lg * on * (1 - kn))
        o.add('LowerLeg' + sd, lg * on * kn * (1 - an))
        o.add('Foot' + sd, lg * on * kn * an)
    return o


def shoulder(p, o, amount=1.0):
    """肩の近くの胴を鎖骨へ。"""
    x, z = np.abs(p[:, 0]), p[:, 2]
    fr = ramp(-p[:, 1], .012, .056)                                  # 胸の前は、前の開きが寄らないように外から
    c = ramp(x, .017 + .042 * fr, .077 + .046 * fr) * ramp(z, 1.168, 1.288) * .85 * amount
    mv = o.get('UpperChest', 0 * x) * c
    o['UpperChest'] = o['UpperChest'] - mv
    for sd, on in (('.L', p[:, 0] >= 0), ('.R', p[:, 0] < 0)):
        o.add('Shoulder' + sd, mv * on)
    return o


# 肩を分ける面の向き: 鎖骨の向き（横）と上腕の向きの真ん中
ARM_DIR = unit(ELB - SHO)
SPLIT = unit(ARM_DIR + np.array([1.0, 0, 0]))


def arm_top(q):
    """肩の上の側の、腕の割合。関節の 5.5 cm 内側から 7.5 cm 外側までで、ゆっくり渡す（狭いと、上げたときに肩の線が段になる）。"""
    fr = ramp(-q[:, 1], .012, .056)
    return ramp((q - SHO) @ SPLIT, -.055, .076) * (1 - fr * (1 - ramp(q[:, 0], .066, .118)))


TWIST = (.10, .95)                              # 二の腕の長さのうち、ねじれを 0 から 1 へ渡す範囲


def arm(p, o, f, sd, x):
    """f の割合を腕へ。ひじは曲げの真ん中の面で分ける。

    二の腕は、肩からひじへ少しずつねじれを渡す。肩からいきなりねじると、手を腰に当てたとき（ねじれ 80 度あまり）に、わきの前の布が裏返って染みになる。
    """
    q = p * (x, 1, 1)
    n = unit(unit(ELB - SHO) + unit(WRI - ELB))
    e = ramp((q - ELB) @ n, -.045, .045)
    o.scale(1 - f)
    t = ramp((q - SHO) @ ARM_DIR / np.linalg.norm(ELB - SHO), *TWIST)
    o.add('ArmSwing' + sd, f * (1 - e) * (1 - t))
    o.add('UpperArm' + sd, f * (1 - e) * t)
    o.add('LowerArm' + sd, f * e)
    return o


def seg_dist(p, line):
    line = np.asarray(line, float)
    best = np.full(len(p), 1e9)
    for a, b in zip(line[:-1], line[1:]):
        d = b - a
        t = np.clip(((p - a) @ d) / max(d @ d, 1e-12), 0, 1)
        best = np.minimum(best, np.linalg.norm(p - a - t[:, None] * d, axis=1))
    return best


def hand(p, sd, x, digit, thumb):
    """digit は指の番号（0 = 手のひら、1〜4 = 人さし指〜小指、5 = 親指）。指の面は、その指の骨だけで動く。thumb は親指の中手骨に付いて動く量（handmesh.thumb_share）。"""
    q = p * (x, 1, 1)
    o = W(len(p))
    ax = unit(WRI - ELB)
    h = ramp((q - WRI) @ ax, -.018, .014)
    o.add('LowerArm' + sd, 1 - h)
    D, F = [], []
    names = list(_FINGERS)
    J = _FINGERS
    for k in names:
        j = J[k]
        d = seg_dist(q, j)
        a = unit(j[1] - j[0])
        s = (q - j[0]) @ a
        if k == 'Thumb':
            D.append(np.zeros(len(q)))
            F.append(np.asarray(thumb, float))
        else:
            D.append(np.exp(-(d / .0048) ** 2))
            F.append(ramp(s, -.0054, .0126))
    D, F = np.array(D) + 1e-12, np.array(F)
    th = names.index('Thumb')
    D[th] = 0
    D = D / D.sum(0)
    F = D * F * (1 - F[th]) + np.eye(len(names))[th][:, None] * F[th]
    for i, k in enumerate(names):                    # 指の面は、その指の骨だけで動く
        g = digit == (5 if k == 'Thumb' else HM.NAMES.index(k) + 1)
        a = unit(J[k][1] - J[k][0])
        s = (q - J[k][0]) @ a
        F[:, g] = 0
        F[i, g] = 1.0 if k == 'Thumb' else ramp(s, -.0054, .0126)[g]
    o.add('Hand' + sd, h * (1 - F.sum(0)))
    for k, f in zip(names, F):
        j = J[k]
        n1 = unit(unit(j[1] - j[0]) + unit(j[2] - j[1]))
        n2 = unit(unit(j[2] - j[1]) + unit(j[3] - j[2]))
        a, b = ramp((q - j[1]) @ n1, -.0060, .0060), ramp((q - j[2]) @ n2, -.0050, .0050)
        o.add(k + 'Proximal' + sd, h * f * (1 - a))
        o.add(k + 'Intermediate' + sd, h * f * a * (1 - b))
        o.add(k + 'Distal' + sd, h * f * a * b)
    return o


def chain(s, n, head):
    """長さ s（付け根 → 先）を、節 n の鎖に渡す重みの並び（最初は親の骨の分）。節の前後 3 割ずつでなめらかに渡す。head = 付け根で渡す幅の半分。"""
    o, left = [], np.ones(len(s))
    for i in range(len(n) - 1):
        h = head if i == 0 else .30 * min(n[i] - n[i - 1], n[i + 1] - n[i])
        g = ramp(s, n[i] - h, n[i] + h)
        o.append(left * (1 - g))
        left = left * g
    return o + [left]


def along(p, q):
    """点 p の、折れ線 q に沿った長さ（いちばん近い点）と、節の長さ。両はしの外は、はしの向きへまっすぐ延ばす。"""
    q = np.asarray(q, float)
    n = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    best, s = np.full(len(p), 1e9), np.zeros(len(p))
    for i, (a, b) in enumerate(zip(q[:-1], q[1:])):
        d = b - a
        t = ((p - a) @ d) / (d @ d)
        t = np.clip(t, -9 if i == 0 else 0, 9 if i == len(q) - 2 else 1)
        e = np.linalg.norm(p - a - t[:, None] * d, axis=1)
        on = e < best
        best[on], s[on] = e[on], (n[i] + t * (n[i + 1] - n[i]))[on]
    return s, n


def strand(p, k, head=.022):
    """髪の束: 鎖 k の線に沿った長さで、節へ渡す（頭の枠の位置）。"""
    o = W(len(p))
    w = chain(*along(p, CHAINS[k][1]), head)
    o.add(CHAINS[k][0], w[0])
    for i, a in enumerate(w[1:]):
        o.add(link(k, i + 1), a)
    return o


def back_hair(p, flow):
    """後ろ髪: 大きな面は角度で 3 本の鎖へ、高さで節へ渡す。左右へ流れる束（flow = 束の番号 + 1）は、自分の鎖に付く。"""
    q = to_world(p, False)
    th = np.degrees(np.arctan2(q[:, 0], -(q[:, 1] - np.interp(q[:, 2], *np.array(HR._BM).T)))) % 360
    l, r = 1 - ramp(th, 122, 178), ramp(th, 182, 238)
    w = chain(-q[:, 2], [-z for z in BACK_Z], .026)
    o = W(len(p))
    o.add('Head', w[0])
    for sd, a in (('.L', l), ('.R', r), ('', 1 - l - r)):
        for i in range(len(BACK_Z) - 1):
            o.add(link('HairBack' + sd, i + 1), w[i + 1] * a)
    for sd, on in (('.L', (flow >= 1) & (flow <= HR.FLOW_L)), ('.R', flow > HR.FLOW_L)):
        o.mix(strand(p, 'HairFlow' + sd, .030), on * 1.0)
    return o


def side_hair(p):
    o = W(len(p))
    for sd, on in (('.L', p[:, 0] >= 0), ('.R', p[:, 0] < 0)):
        for k, v in strand(p, 'HairSide' + sd).items():
            o.add(k, v * on)
    return o


def bang_hair(p):
    """前髪: 額から下だけが揺れる。分け目から本人の左へ流れる房（耳の上）は、頭に付いたまま。"""
    o = strand(p, 'HairBang', .016)
    left = ramp(p[:, 0], .0185, .030)
    return o.mix(rigid(p, 'Head'), left)


def rigid(p, name):
    o = W(len(p))
    o.add(name, 1.0)
    return o


def merge(n, parts):
    """(頂点の番号, W) の並びを 1 つに。"""
    o = W(n)
    for i, w in parts:
        for k, v in w.items():
            a = o.get(k, np.zeros(n))
            a[i] = v
            o[k] = a
    return o


def weights(m):
    """部品 m（組み立てた後の網）の重み。"""
    p = np.asarray(m.v, float)
    n = len(p)
    name = m.name
    if name == 'ST_Eyes':                                             # 虹彩・瞳は目の骨、光は半分だけ付いていく。まぶた・白目・角膜は頭
        g = np.asarray(m.attrs['gaze'])
        o = rigid(p, 'Head')
        o.scale(1 - g)
        o.add('Eye.L', g * (p[:, 0] > 0)), o.add('Eye.R', g * (p[:, 0] <= 0))
        return o
    if name in ('ST_Teeth', 'ST_Hair_Base'):
        return rigid(p, 'Head')
    if name == 'ST_Hair_Bangs':
        return bang_hair(p)
    if name == 'ST_Hair_Sides':
        return side_hair(p)
    if name == 'ST_Hair_Back':
        return back_hair(p, np.asarray(m.attrs['flow']))
    if name == 'ST_Body':
        part = np.asarray(m.attrs['part'])
        out = []
        i = np.nonzero(part == 0)[0]
        if len(i):                                                    # 顔と首は頭の枠。立ち絵の枠の位置で決める
            out.append((i, spine(to_world(p[i], False), chin=True, skull=np.asarray(m.attrs.get('skull', np.zeros(n)))[i])))
        i = np.nonzero(part == 1)[0]
        out.append((i, legs(p[i], rigid(p[i], 'Hips'))))
        for sd, x in (('.L', 1), ('.R', -1)):
            i = np.nonzero((part == 2) & (p[:, 0] * x > 0))[0]
            out.append((i, hand(p[i], sd, x, np.asarray(m.attrs['digit'])[i], np.asarray(m.attrs['thumb'])[i])))
            i = np.nonzero((part == 3) & (p[:, 0] * x > 0))[0]
            out.append((i, rigid(p[i], 'LowerArm' + sd)))
        return merge(n, out)
    if name == 'ST_Jeans':
        return legs(p, spine(p, head=False))
    if name.startswith('ST_Boot'):
        sd, x = ('.L', 1) if name.endswith('L') else ('.R', -1)
        q = BT.local(p * (x, 1, 1))
        t = 1 - ramp(q[:, 1], -.1200, -.0880)
        sh = ramp(p[:, 2], .134, .184)                                # 筒は、足首の上ですねに付く（肌・ズボンと同じ式）
        o = W(n)
        o.add('Foot' + sd, (1 - t) * (1 - sh))
        o.add('Toes' + sd, t * (1 - sh))
        o.add('LowerLeg' + sd, sh)
        return o
    if name == 'ST_Shirt':
        return shoulder(p, legs(p, spine(p), .35))
    if name == 'ST_Coat':
        return coat(m, p)
    raise KeyError(name)


GY, GZ = (-.050, .010), (.975, 1.040)            # コートの前の骨（JacketHem）に付いていく範囲（前後、高さ）


def coat(m, p):
    """コート。表も裏地も、衿・ポケットのふたも、同じ式で決める（近い点から借りると、ひねったときにふちが波打つ）。

    腕の割合は、肩の上の側では関節からの位置、わきの下では袖ぐりの線からの距離で決め、その間を高さでつなぐ。
    腰の切り込みから下のすそは、左右 4 列の揺れの骨へ渡す。
    """
    info, ids = m._info, m._ids
    n = len(p)
    LOW = .45                                                         # わきの下の袖ぐりの線での、腕の割合
    ZT = (1.200, 1.268)
    src = np.arange(n)
    for i, j in info['inner'].items():                                # 裏地は、表の点と同じ重み
        src[j] = i
    q0 = p[src]
    f = {0: np.zeros(n), 1: np.zeros(n)}
    is_sl = np.zeros(n, bool)
    for mir in (0, 1):
        is_sl[info['sleeve'][mir][0]:info['sleeve'][mir][1]] = True

    def torso(q, ring):
        t = ramp(q[:, 2], *ZT)
        return t * arm_top(q) + (1 - t) * LOW * (1 - ramp(seg_dist(q, ring), -.012, .056))
    for mir, side in ((0, 1), (1, -1)):
        a, b, N = info['sleeve'][mir]
        s_ = np.array([side, 1, 1.0])
        ring = p[info['ring'][mir]] * s_
        f[mir] = np.where(~is_sl & (q0[:, 0] * side > .016), torso(q0 * s_, np.vstack([ring, ring[:1]])), 0)
        # 袖: 袖ぐりの線の割合から始めて、上の側はすぐ、わきの下は 6 cm ほどで腕だけにする。長さは、列ごとに袖ぐりの点から腕の向きに測る
        q = p[a:b] * s_
        k = np.arange(b - a) % N
        d = (q - ring[k]) @ ARM_DIR
        base = torso(ring, np.vstack([ring, ring[:1]]))[k]
        low = 1 - ramp(ring[:, 2], *ZT)[k]
        f[mir][a:b] = base + (1 - base) * ramp(d, -.004, .016 + .052 * low)
    o = legs(q0, spine(q0, head=False))                              # 腰では、下のズボンと同じ式で動く（ももを上げても、ズボンが突き抜けない）
    # 前は、補助の骨で押し上げる
    z, x, y = q0[:, 2], q0[:, 0], q0[:, 1]
    g = (1 - ramp(z, *GZ)) * (1 - ramp(y, *GY)) * ~is_sl
    o.scale(1 - g)
    lf = ramp(x, -.03, .03)
    o.add('JacketHem.L', g * lf)
    o.add('JacketHem.R', g * (1 - lf))
    o = shoulder(q0, o)
    for mir, sd, x_ in ((0, '.L', 1), (1, '.R', -1)):
        o = arm(q0, o, f[mir], sd, x_)
    # 衿: 上へ行くほど首に付いていく
    c0, c1, M = info['collar']
    co = np.zeros(n, bool)
    co[c0:c1] = True
    t = co * .42 * ramp(z, 1.318, 1.362)
    o.scale(1 - t)
    o.add('Neck', t)
    # すそ: 腰の線の点の重みから始めて、9 cm ほどで揺れの骨だけにする
    SK, sf = CO.skirt(CO.body_rows())
    L = np.linalg.norm(np.diff(SK, axis=0), axis=2).mean(1)
    tt = np.r_[0, np.cumsum(L)] / L.sum()
    at_ = {}
    for key, i in ids.items():
        if key[0] == 'q':
            at_[i] = key
    idx = np.array([i for i in range(n) if src[i] in at_])
    K = [at_[src[i]] for i in idx]
    r_, c_, mr = np.array([k[1] for k in K]), np.array([k[2] for k in K]), np.array([k[3] for k in K])
    top = np.array([ids[('b', 0, CO.KN + c, mi if CO.KN + c < CO.NF + CO.NS + CO.NB else 2)] for c, mi in zip(c_, np.where(mr == 2, 0, mr))])
    for k in list(o):                                                 # 腰の線の重みを、列ごとにそのまま下ろす
        o[k][idx] = o[k][top]
    t, fr = tt[r_], sf[c_]
    wc = ramp(t, .0, .125)
    for k in list(o):
        o[k][idx] *= 1 - wc
    nodes = chain(t, COAT_T, 1e-6)                                    # 最初の骨は付け根から。腰の線への渡しは wc が受け持つ
    nodes = [nodes[0] + nodes[1]] + nodes[2:]
    B = np.stack([np.interp(fr, COL_F, e) for e in np.eye(4)], 1)     # 列の割合
    B = smoothstep(0, 1, B)
    B /= B.sum(1, keepdims=True)
    both = .5 * ramp(fr, .80, 1.0) * (1 - ramp(r_, CO.VENT - 4, CO.VENT))               # 割れ目より上の背中の真ん中は、左右の骨で半分ずつ
    both = np.where(mr == 2, .5, both)
    for side in (0, 1):
        own = np.where(mr == 2, 0, mr) == side
        sh = np.where(own, 1 - both, both)
        sd = '.L' if side == 0 else '.R'
        for j, col in enumerate(COLS):
            for i, w in enumerate(nodes):
                v = np.zeros(n)
                v[idx] = wc * w * B[:, j] * sh
                o.add(link(col + sd, i + 1), v)
    return o


def limit(o, k=4):
    """1 頂点 4 本までにして、合計を 1 にそろえる。"""
    names = [n for n in BONES if n in o]
    a = np.stack([np.clip(o[n], 0, None) for n in names], 1)
    if len(names) > k:
        cut = np.sort(a, 1)[:, -k][:, None]
        a = np.where(a >= cut, a, 0)
        # 同じ値が並んだときも 4 本まで
        extra = (a > 0).sum(1) > k
        for i in np.nonzero(extra)[0]:
            a[i, np.argsort(a[i])[:-k]] = 0
    a[a < .004] = 0
    a /= a.sum(1, keepdims=True)
    return {n: a[:, i] for i, n in enumerate(names) if a[:, i].max() > 0}


def apply(P):
    for m in P.values():
        m.groups = limit(weights(m))
    BL.settle(P, BONES)                                               # 頭の枠の部品と骨を、立ち絵の枠へ載せる
    return P


# ---------------------------------------------------------------- ポーズ

def _elbow(sd):
    x = 1 if sd == '.L' else -1
    u = unit((WRI - ELB) * (x, 1, 1))
    return unit(np.cross(u, (0, -1, 0)))


X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)


ARM_REST = float(np.degrees(np.arctan2(ELB[0] - SHO[0], SHO[2] - ELB[2])))      # A ポーズの上腕の、真下からの角度（約 27 度）


def raise_arms(deg_l, deg_r=None, share=.33):
    """腕を真下からの角度 deg まで横へ上げる。実際の肩と同じく、上腕 2 に対して鎖骨が 1 の割合で一緒に上がる。"""
    o = []
    for sd, s, d in (('.L', -1, deg_l), ('.R', 1, deg_l if deg_r is None else deg_r)):
        d = d - ARM_REST
        o += [('Shoulder' + sd, Y, s * d * share), ('UpperArm' + sd, Y, s * d * (1 - share))]
    return o


def fingers(sd, bends, thumb=(0, 0, 0), spread=0.0):
    """指の曲げ。bends は指ごとの (付け根, 第二, 第一関節) の角度、thumb は親指の 3 つの節を手のひらの側へたたむ角度、spread は開く角度。"""
    x = 1 if sd == '.L' else -1
    m = np.array((x, 1, 1))
    o = []
    for k, b in zip(HM.NAMES, bends):
        d = unit(_FINGERS[k][1] - _FINGERS[k][0])
        ax = unit(np.cross(d, -HM.N)) * m * (x, x, x)                            # 左右を写すと、回る向きも逆になる
        sp = spread * dict(Index=1.0, Middle=.25, Ring=-.45, Little=-1.1)[k]
        if sp:
            o.append((f'{k}Proximal{sd}', -HM.N * m, sp * x))
        o += [(f'{k}{s}{sd}', ax, a) for s, a in zip(_SEG, b)]
    j = _FINGERS['Thumb']
    ax = unit(np.cross(unit(j[3] - j[0]), -HM.THUMB_D)) * m * (x, x, x)
    o += [(f'Thumb{s}{sd}', ax, a) for s, a in zip(_SEG, thumb)]
    return o


def hand_rv(sd, rows):
    """指ごと・節ごとの回転を、手の局所の軸（指先 T・親指の側 R・甲 N）の回転ベクトル（度。左手）で渡す。VRM の動きから読んだ形をそのまま再現する。"""
    m = np.array((1 if sd == '.L' else -1, 1, 1))
    o = []
    for k, row in rows.items():
        for s, v in zip(_SEG, row):
            v = np.array(v, float) @ np.stack([HM.T, HM.R, HM.N])
            a = float(np.linalg.norm(v))
            if a > .5:
                ax = v / a
                o.append((f'{k}{s}{sd}', tuple(ax if sd == '.L' else ax * (1, -1, -1)), a))
    return o


def hand_motion(sd, rows):
    """VRM の動き（T ポーズから測った回転。書き方は hand_rv と同じ）を、作った形の手へ当てる。

    VRM の骨の回転は、T ポーズの向きで、親の骨の後に掛かる。ここの solve は作った形の向きで回すので、親の T ポーズの回転で挟み直す。"""
    T_ = {n: rot(ax, a) for n, ax, a in t_pose() if n.endswith('.L')}
    B_ = np.stack([HM.T, HM.R, HM.N])
    o = []
    for k, row in rows.items():
        G = np.eye(3)
        for s, v in zip(_SEG, row):
            r = T_.get(f'{k}{s}.L', np.eye(3))
            v = np.array(v, float) @ B_
            a = float(np.linalg.norm(v))
            q = G.T @ (rot(v / a, a) if a > .01 else np.eye(3)) @ G @ r
            G = G @ r
            c = np.array([q[2, 1] - q[1, 2], q[0, 2] - q[2, 0], q[1, 0] - q[0, 1]]) / 2
            a = float(np.degrees(np.arctan2(np.linalg.norm(c), (np.trace(q) - 1) / 2)))
            if a > .01:
                o.append((f'{k}{s}{sd}', tuple(unit(c) * ((1, 1, 1) if sd == '.L' else (1, -1, -1))), a))
    return o


def fist(sd, a=70):
    """こぶし。a は曲げの目安。"""
    return fingers(sd, [(a * .95, a * 1.20, a * .80)] * 4, (a * .30, a * .45, a * .60))


def relax(sd):
    """立ち絵の手: 人さし指は軽く伸ばし、小指へ向けて少しずつ深く曲げる。"""
    return fingers(sd, [(9, 11, 9), (20, 24, 16), (28, 30, 18), (33, 30, 18)], (0, 0, 0), -2) + hand_rv(sd, dict(Thumb=[(2, 0, 4), (3, 1, 5), (3, 1, 5)]))


def crouch(hip, knee, ankle, sides=('.L', '.R')):
    o = []
    for sd in sides:
        o += [('UpperLeg' + sd, X, -hip), ('LowerLeg' + sd, X, knee), ('Foot' + sd, X, -ankle)]
    return o


POSES = {
    '1_A': relax('.L') + relax('.R'),                                       # 立ち絵の姿勢（指をゆるく曲げる）
    'rest': [],                                                             # 骨の始めの姿勢（指は伸ばしてある）
    '2_arms_horizontal': raise_arms(90) + [(n + sd, Y, s * d) for sd, s in (('.L', 1), ('.R', -1)) for n, d in (('LowerArm', 12.5), ('Hand', 4))],
    '3_elbow_bend': raise_arms(60) + [('LowerArm.L', tuple(_elbow('.L')), 105), ('LowerArm.R', tuple(_elbow('.R')), 60)],
    '4_wrist_bend': [('LowerArm.L', tuple(_elbow('.L')), 45), ('LowerArm.R', tuple(_elbow('.R')), 45), ('Hand.L', tuple(_elbow('.L')), 45), ('Hand.R', tuple(_elbow('.R')), -45)] + fist('.R', 60),
    '5_hip_bend': crouch(62, 62, 0) + [('Spine', X, 10), ('Chest', X, 8)],
    '6_deep_knee': crouch(110, 124, 36) + [('Hips', X, 30), ('Spine', X, 12), ('Chest', X, 10), ('Neck', X, -14), ('Head', X, -16)] + raise_arms(48),
    '7_leg_forward': [('UpperLeg.L', X, -92), ('LowerLeg.L', X, 88), ('Foot.L', X, 10)],
    '8_toe_point': [('Foot.L', X, 42), ('Toes.L', X, 0), ('Foot.R', X, 34), ('Toes.R', X, -34)],
    '9_twist': [('Spine', Z, 14), ('Chest', Z, 14), ('UpperChest', Z, 12), ('Head', Z, 10), ('Hips', Z, -8)],
    'look_side': [('Eye.L', Z, 7), ('Eye.R', Z, 7)],
    'look_other': [('Eye.L', Z, -7), ('Eye.R', Z, -7)],
    'look_up': [('Eye.L', X, -5), ('Eye.R', X, -5)],
    'look_down': [('Eye.L', X, 6), ('Eye.R', X, 6)],
    'run': [('Hips', X, 6), ('Spine', X, 5), ('Chest', Z, 12), ('UpperChest', Z, 8), ('Head', X, -8), ('Head', Z, -14)]
           + [('UpperLeg.L', X, -68), ('LowerLeg.L', X, 82), ('Foot.L', X, -8), ('UpperLeg.R', X, 28), ('LowerLeg.R', X, 42), ('Foot.R', X, 34), ('Toes.R', X, -22)]
           + [('UpperArm.L', X, 46), ('LowerArm.L', tuple(_elbow('.L')), 88), ('UpperArm.R', X, -34), ('LowerArm.R', tuple(_elbow('.R')), 92)] + fist('.L', 55) + fist('.R', 55),
}
POSES['stand'] = raise_arms(15, share=.08) + [('LowerArm' + sd, Y, s_ * -5) for sd, s_ in (('.L', 1), ('.R', -1))]       # 立ち絵と同じ、腕を下ろした立ち姿
WIND = {'run': (0, .85, .10)}                                         # 走っている間に、髪とすそが受ける風（重さに対する強さ）
POSES['arms_front'] = [('Shoulder.L', Z, -8), ('UpperArm.L', X, 62), ('UpperArm.R', X, -34)]
POSES['arms_up'] = raise_arms(150) + [('LowerArm.L', Y, 8), ('LowerArm.R', Y, -8)]
for _n, _p in POSES.items():                                          # 手の形を決めていないポーズは、立ち絵のゆるく曲げた手にする
    if _n not in ('rest', '1_A') and not _n.startswith('look'):
        for _sd in ('.L', '.R'):
            if not any(b[0] == 'IndexProximal' + _sd for b in _p):
                _p += relax(_sd)


# VRM のビューワーの標準の動き（VRoid プロジェクトの「V サイン」）で、指の骨が回っていた角度。親指の付け根が 38 度も内側へ倒れる
MOTION_V = dict(Thumb=[(17.4, -17.8, 28.6), (11.2, 1.3, 12.0), (10.7, 2.1, 13.1)], Index=[(-.7, 2.3, -.8), (.9, -12.9, -1.7), (0, 1.2, .2)],
                Middle=[(3.7, -5.6, 3.1), (-.2, -16.2, -1.3), (-.1, -15.9, -1.1)], Ring=[(-9.0, -25.2, 5.6), (-4.9, -60.7, -1.6), (-2.6, -31.8, -.7)],
                Little=[(-20.2, -29.9, 14.2), (-9.1, -56.3, 1.6), (-5.7, -35.4, 1.1)])
MOTION_IDLE = dict(Thumb=[(5.5, 15.5, 14.9), (-3.1, -2.2, -5.4), (0, 0, 0)], Index=[(2.4, -6.6, 2.4), (1.1, -15.8, -2.1), (1.3, -17.8, -2.3)],
                   Middle=[(-.9, -6.6, -2.0), (-.2, -15.0, -1.2), (-.1, -18.0, -1.3)], Ring=[(-4.0, -6.6, -6.0), (-1.3, -14.9, -.5), (-1.4, -17.9, -.4)],
                   Little=[(-7.4, -6.7, -10.4), (-2.5, -14.8, .3), (-2.9, -17.8, .6)])


GROUND = ('5_hip_bend', '6_deep_knee', '8_toe_point', 'run')          # 足が地面に着く高さまで下げるポーズ


# 表情の確認（シェイプキーの組み合わせ）
# 表情。値は形（シェイプキー）の強さ。VRM の表情（vrm.py）も、この組み合わせをそのまま使う
FACES = {
    'neutral': {},
    'smile': dict(Mouth_Smile=1),                                                  # 立ち絵の表情
    'A': dict(Mouth_A=1), 'I': dict(Mouth_I=1), 'U': dict(Mouth_U=1), 'E': dict(Mouth_E=1), 'O': dict(Mouth_O=1),
    'happy': dict(EyeJoy_L=1, EyeJoy_R=1, Mouth_Joy=1, BrowUp=.5),
    'angry': dict(EyeAngry=1, BrowAngry=1, Mouth_Angry=1),
    'sad': dict(EyeSad=1, BrowSad=1, Mouth_Sad=1),
    'relaxed': dict(EyeRelax=1, Mouth_Relax=1, BrowUp=.25),
    'surprised': dict(EyeWide_L=1, EyeWide_R=1, IrisSmall=1, BrowUp=1, Mouth_Surprise=1),
    'blink': dict(Blink_L=1, Blink_R=1),
    'wink': dict(EyeJoy_L=1, BrowUp=.3, Mouth_Smile=1),
}


def rest(name):
    """骨の向きの行列（列 = x, y, z）。y は頭から尾、z は「面の向き」に近い側。Blender の align_roll と同じ。"""
    _, h, t, up = BONES[name]
    y = unit(np.subtract(t, h))
    z = unit(np.asarray(up, float) - y * np.dot(up, y))
    return np.stack([np.cross(y, z), y, z], 1)


def rot(axis, deg):
    a, c, s = unit(np.asarray(axis, float)), np.cos(np.radians(deg)), np.sin(np.radians(deg))
    K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + s * K + (1 - c) * K @ K


HEM = (8.0, 115.0, 122.0)                        # ももを前へ上げた角度がこの間のとき、コートの前を 0 度から 3 つ目の角度まで上げる


def arc(a, b):
    """向き a を b へ、いちばん短く回す回転。"""
    c = np.cross(a, b)
    s = np.linalg.norm(c)
    return np.eye(3) if s < 1e-9 else rot(c / s, np.degrees(np.arctan2(s, np.dot(a, b))))


def follow(R):
    """補助の骨の回し方。すそはももを上げた角度から、二の腕の振りはひじの向きから決まる。"""
    o = {}
    for sd in ('.L', '.R'):
        a = unit(np.subtract(BONES['UpperArm' + sd][2], BONES['UpperArm' + sd][1]))
        o['ArmSwing' + sd] = arc(a, R.get('UpperArm' + sd, np.eye(3)) @ a)
    for sd in ('.L', '.R'):
        d = R.get('UpperLeg' + sd, np.eye(3)) @ np.array([0, 0, -1.0])
        th = np.degrees(np.arctan2(-d[1], -d[2]))
        if th < -90:
            th += 360
        o['JacketHem' + sd] = rot(hem_axis(sd), -np.clip((th - HEM[0]) / (HEM[1] - HEM[0]), 0, 1) * HEM[2])
    return o


# 揺れの骨: 鎖の名前 → (親の向きに付いていく割合（付け根, 先）, 当たりの半径, 当たる相手)
SWING = {'HairBang': ((.95, .80), .006, 'head'), 'HairSide': ((.60, .20), .012, 'upper'), 'HairBack': ((.45, .10), .012, 'upper'), 'HairFlow': ((.45, .10), .012, 'upper'),
         'CoatFront': ((.30, .10), .010, 'legs'), 'CoatSide': ((.40, .12), .010, 'legs'), 'CoatRear': ((.40, .12), .010, 'legs'), 'CoatBack': ((.40, .12), .010, 'legs')}


def _bodies():
    """当たる物: (組, 骨, はしの点 2 つ（元の姿勢の位置）, 半径 2 つ)。大きさは、服の外側の断面を測った値（胴はコートの背中の面、脚はズボンとブーツの面）。"""
    o = [('head', 'Head', (0, -.004, 1.455), (0, .010, 1.490), .078, .084), ('upper', 'Head', (0, .002, 1.440), (0, .010, 1.490), .078, .086), ('upper', 'Neck', (0, .010, 1.330), (0, .004, 1.370), .056, .046),
         ('upper', 'UpperChest', (-.060, .018, 1.275), (.060, .018, 1.275), .072, .072), ('upper', 'UpperChest', (-.036, .002, 1.225), (.036, .002, 1.225), .092, .092), ('upper', 'UpperChest', (-.040, -.036, 1.190), (.040, -.036, 1.190), .078, .078),
         ('upper', 'Chest', (-.030, .000, 1.150), (.030, .000, 1.150), .081, .081), ('upper', 'Spine', (-.028, .000, 1.080), (.028, .000, 1.080), .076, .076),
         ('upper', 'Hips', (-.045, .010, 1.000), (.045, .010, 1.000), .084, .084), ('upper', 'Hips', (-.058, .020, .920), (.058, .020, .920), .086, .086),
         ('legs', 'Hips', (-.062, .016, .905), (.062, .016, .905), .074, .074)]
    for sd, x in (('.L', 1), ('.R', -1)):
        m = lambda p: np.asarray(p, float) * (x, 1, 1)
        o += [('upper', 'UpperArm' + sd, m(SHO), m(ELB), .046, .043), ('upper', 'LowerArm' + sd, m(ELB), m(WRI), .042, .052),
              # すその背中側の面。髪は、この上に垂れる（すそを先に計算する）
              ('upper', 'CoatBack1' + sd, m((.012, .066, .865)), m((.090, .052, .865)), .046, .046), ('upper', 'CoatBack2' + sd, m((.012, .084, .750)), m((.098, .064, .750)), .046, .046),
              ('legs', 'UpperLeg' + sd, m((.074, .000, .880)), m((.0790, .000, .760)), .071, .064), ('legs', 'UpperLeg' + sd, m((.0790, .000, .760)), m((.0840, .002, .560)), .064, .047), ('legs', 'LowerLeg' + sd, m((.0870, .012, .520)), m((.0910, .037, .410)), .046, .046),
              ('legs', 'LowerLeg' + sd, m((.0910, .037, .410)), m((.0920, .042, .170)), .046, .044), ('legs', 'Foot' + sd, m((.0880, .050, .075)), m((.0880, .050, .050)), .048, .050), ('legs', 'Foot' + sd, m(BALL), m(BALL), .042, .042)]
    h = BL.HEIGHT                                                     # 骨は、身長を掛けた後の位置になっている
    return [(g, b, np.asarray(p, float) * h, np.asarray(q, float) * h, ra * h, rb * h) for g, b, p, q, ra, rb in o]


BODIES = _bodies()
_NEAR = (1.0, .7, .4)                            # 骨の上の、当たりを調べる所（先から付け根へ）


def _gap(x, a, b, ra, rb):
    """点 x から、両はしの半径が違うカプセルの面までの距離と、外の向き。"""
    d = b - a
    t = min(max((x - a) @ d / max(d @ d, 1e-12), 0.0), 1.0)
    v = x - a - t * d
    l = np.linalg.norm(v)
    return l - (ra + (rb - ra) * t), v / max(l, 1e-9)


SHEETS = [[c + sd for c in COLS] for sd in ('.L', '.R')]              # となり合う鎖。間の布も面として当たりを調べる
HAIR_SHEET = ['HairBack.L', 'HairBack', 'HairBack.R']


def _mixes(n):
    """調べる所（列の割合）: 列の上と、となりとの間の 2 か所。"""
    o = [np.eye(n)[c] * (1 - u) + np.eye(n)[c + 1] * u for c in range(n - 1) for u in (0, 1 / 3, 2 / 3)]
    return np.array(o + [np.eye(n)[-1]])




def _gaps(x, a, b, ra, rb):
    """_gap の、点の並び x（…, 3）版。"""
    d = b - a
    t = np.clip((x - a) @ d / max(d @ d, 1e-12), 0, 1)
    v = x - a - t[..., None] * d
    l = np.linalg.norm(v, axis=-1)
    return l - (ra + (rb - ra) * t), v / np.maximum(l, 1e-9)[..., None]


def _rests():
    """組ごとに (鎖の名前, 節の点（列 × 節 × 3）, 当たる物)。当たる物の半径は、立っているときに食い込まない大きさまで縮める。"""
    o = []
    for ks in SHEETS + [HAIR_SHEET] + [[k] for k in HAIR if k not in HAIR_SHEET]:            # すそを先に（髪は、すその上に垂れる）
        n = len(CHAINS[ks[0]][1]) - 1
        P = np.array([[BONES[link(k, i + 1)][1] for i in range(n)] + [BONES[link(k, n)][2]] for k in ks], float)
        _, rad, grp = SWING[ks[0].split('.')[0]]
        rad *= BL.HEIGHT
        mix = _mixes(len(ks)) if len(ks) > 1 else np.ones((1, 1))
        x = np.einsum('sc,cux->sux', mix, np.concatenate([P[:, :-1] + (P[:, 1:] - P[:, :-1]) * u for u in _NEAR], 1))
        col = []
        for g, b, p, q, ra, rb in BODIES:
            if g == grp:
                cut = max(rad - (_gaps(x, p, q, ra, rb)[0].min() - .0005), 0.0)
                if min(ra, rb) - cut > .004:
                    col.append((b, p, q, ra - cut, rb - cut, rad))
        o.append((ks, P, col, mix))
    return o


_REST = []


def _push(p, e, L, C, mix, gap0=None):
    """となり合う鎖の、この段の骨（p → e、長さ L）を、当たりの外へ出す。mix = 調べる所の列の割合、gap0 = となりとの元の間。"""
    U = np.array(_NEAR)
    for _ in range(10):
        bone = p + (e - p) * U[:, None, None]                          # 所 × 列 × 3
        x = np.einsum('sc,ucx->usx', mix, bone)
        move, size, hit = np.zeros_like(e), np.zeros(len(e)), False
        for a, q, ra, rb, rad in C:
            g, o = _gaps(x, a, q, ra, rb)
            deep = rad - g
            if deep.max() < 1e-5:
                continue
            hit = True
            for c in range(len(e)):                                    # 列ごとに、いちばん深い所に合わせて動かす
                w = np.where(mix[None, :, c] > .2, deep / U[:, None], 0)
                u_, s_ = np.unravel_index(int(np.argmax(w)), w.shape)
                if w[u_, s_] > size[c]:
                    size[c] = w[u_, s_]
                    move[c] = o[u_, s_] * w[u_, s_]
        e = p + unit(e + move - p) * L[:, None]
        if gap0 is not None:                                           # 布は、となりの列との間が元の 1.25 倍より広がらない
            for c in range(len(e) - 1):
                d = e[c + 1] - e[c]
                l = np.linalg.norm(d)
                if l > gap0[c] * 1.25:
                    d = d * (.5 * (l - gap0[c] * 1.25) / l)
                    e[c], e[c + 1] = e[c] + d, e[c + 1] - d
            e = p + unit(e - p) * L[:, None]
        if not hit:
            break
    return e


def swing(M, wind=(0, 0, 0)):
    """揺れの骨を、体の骨の行列 M に合わせて垂らす。重力で元の形へ戻りながら、少し親の向きに付いていき、当たったら外へ逃げる。"""
    if not _REST:
        _REST.extend(_rests())
    wind = np.asarray(wind, float)
    for ks, P, col, mix in _REST:
        pr = [BONES[link(k, 1)][0] for k in ks]
        st = np.array([SWING[k.split('.')[0]][0] for k in ks])
        R = np.array([M[b][:3, :3] for b in pr])
        p = np.einsum('cij,cj->ci', R, P[:, 0]) + np.array([M[b][:3, 3] for b in pr])
        C = [(M[b][:3, :3] @ a + M[b][:3, 3], M[b][:3, :3] @ q + M[b][:3, 3], ra, rb, rad) for b, a, q, ra, rb, rad in col]
        n, sheet = P.shape[1] - 1, len(ks) > 1
        for i in range(n):
            v = P[:, i + 1] - P[:, i]
            L = np.linalg.norm(v, axis=1)
            s_ = (st[:, 0] + (st[:, 1] - st[:, 0]) * min(i / max(n - 1, 1) * 1.6, 1))[:, None]
            own = np.einsum('cij,cj->ci', R, v) / L[:, None]
            e = p + unit(s_ * own + (1 - s_) * (v / L[:, None] + wind * (.35 + .65 * (i + 1) / n))) * L[:, None]
            e = _push(p, e, L, C, mix, np.linalg.norm(np.diff(P[:, i + 1], axis=0), axis=1) if sheet else None)
            for c, k in enumerate(ks):
                R[c] = arc(own[c], unit(e[c] - p[c])) @ R[c]
                b = np.eye(4)
                b[:3, :3], b[:3, 3] = R[c], p[c] - R[c] @ P[c, i]
                M[link(k, i + 1)] = b
            p = e
    return M


def solve(pose, wind=(0, 0, 0)):
    """ポーズの骨の行列（元の位置 → 動いた位置の 4×4）と、骨ごとの回転（親の骨から見た、元の姿勢の向きの軸）。"""
    R = {}
    for n, ax, d in pose:
        R[n] = rot(ax, d) @ R.get(n, np.eye(3))
    R.update(follow(R))
    M = {}
    for n, (pr, h, t, up) in BONES.items():
        a = np.eye(4)
        a[:3, :3] = R.get(n, np.eye(3))
        h = np.asarray(h, float)
        a[:3, 3] = h - a[:3, :3] @ h
        M[n] = (M[pr] if pr else np.eye(4)) @ a
    swing(M, wind)
    for k in CHAINS:
        for i in range(len(CHAINS[k][1]) - 1):
            n = link(k, i + 1)
            R[n] = M[BONES[n][0]][:3, :3].T @ M[n][:3, :3]
    return M, R


def t_pose():
    """VRM の書き出しで使う T ポーズ: 腕は水平、脚は真下、手のひらは下。

    アドオンの自動の T ポーズは、指を 4 本とも平行にそろえてしまう。動きの多くは、指が扇に開いた手（人さし指 9 度・親指 46 度）を前提に作られているので、
    指は曲げだけを伸ばして、開きは残す。親指は、手のひらの面の上で 46 度に開く（作った形は 35 度で、手のひらの側へ下がっている）。"""
    o = []
    for sd, x in (('.L', 1.0), ('.R', -1.0)):
        m = np.array((x, 1, 1))
        turn, G = {}, {}

        def aim(n, pr, a, b):
            """骨 n を、親の回転の上で、向き a が b になるように回す（いちばん小さい回転）。"""
            up = G.get(pr, np.eye(3))
            a, b = unit(a), up.T @ unit(b)
            c = np.cross(a, b)
            q = float(np.degrees(np.arctan2(np.linalg.norm(c), a @ b)))
            turn[n] = rot(tuple(unit(c)), q) if q > .01 else np.eye(3)
            G[n] = up @ turn[n]
        h = lambda n: np.asarray(BONES[n + sd][1], float)
        aim('UpperArm', None, h('LowerArm') - h('UpperArm'), (x, 0, 0))
        aim('LowerArm', 'UpperArm', h('Hand') - h('LowerArm'), (x, 0, 0))
        full = np.stack([(x, 0, 0), (0, -1, 0), (0, 0, 1)], 1) @ np.linalg.inv(np.stack([HM.T * m, HM.R * m, HM.N * m], 1))
        turn['Hand'], G['Hand'] = G['LowerArm'].T @ full, full
        for k in HM.NAMES:
            j = [np.asarray(q, float) * m for q in _FINGERS[k]]
            s_ = [unit(b - a) for a, b in zip(j[:-1], j[1:])]
            d = s_[0] - (HM.N * m) * (s_[0] @ (HM.N * m))                        # 曲げ（甲の向きの成分）だけを除く
            pr = 'Hand'
            for q, e in zip(_SEG, s_):
                aim(k + q, pr, e, full @ d)
                pr = k + q
        j = [np.asarray(q, float) * m for q in _FINGERS['Thumb']]
        pr = 'Hand'
        for q, a, b, (deg, dn) in zip(_SEG, j[:-1], j[1:], ((46, .06), (42, .05), (40, .05))):
            d = HM.T * np.cos(np.radians(deg)) + HM.R * np.sin(np.radians(deg)) - HM.N * dn
            aim('Thumb' + q, pr, b - a, full @ (d * m))
            pr = 'Thumb' + q
        aim('UpperLeg', None, h('LowerLeg') - h('UpperLeg'), (0, 0, -1))
        aim('LowerLeg', 'UpperLeg', h('Foot') - h('LowerLeg'), (0, 0, -1))
        turn['Foot'] = G['LowerLeg'].T
        for n, r in turn.items():
            c = np.array([r[2, 1] - r[1, 2], r[0, 2] - r[2, 0], r[1, 0] - r[0, 1]]) / 2
            a = float(np.degrees(np.arctan2(np.linalg.norm(c), (np.trace(r) - 1) / 2)))
            if a > .01:
                o.append((n + sd, tuple(unit(c)), a))
    return o


POSES['T'] = t_pose()
for _n, _h in (('hand_rest', lambda sd: []), ('hand_relax', relax), ('hand_fist', fist), ('hand_wave', lambda sd: fingers(sd, [(-6, 0, 0)] * 4, (-6, -4, 0), 8)),
               ('hand_v', lambda sd: hand_motion(sd, MOTION_V)), ('hand_mi', lambda sd: hand_motion(sd, MOTION_IDLE)),
               ('hand_t', lambda sd: [b for b in t_pose() if b[0].endswith(sd) and b[0].startswith(tuple(_FINGERS))])):
    POSES[_n] = _h('.L') + _h('.R')


def deform(m, M):
    """頂点を骨で動かす（確かめる用の計算）。"""
    p = np.c_[np.asarray(m.v, float), np.ones(len(m.v))]
    o = np.zeros((len(p), 3))
    for k, w in m.groups.items():
        i = np.nonzero(w > 0)[0]
        o[i] += w[i, None] * (p[i] @ M[k].T)[:, :3]
    return o


if __name__ == '__main__':
    import build
    P = apply(build.all_parts())
    for k, m in P.items():
        t = np.sum(list(m.groups.values()), 0)
        c = np.sum([w > 0 for w in m.groups.values()], 0)
        print(f'{k}: 骨 {len(m.groups)}、重みの合計 {t.min():.3f}〜{t.max():.3f}、1 頂点の骨 {c.max()} 本まで')
    print('骨', len(BONES), '（揺れ', sum(len(q[1]) - 1 for q in CHAINS.values()), '）')
