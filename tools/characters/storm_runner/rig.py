"""骨と重み。どの部品も同じ式（位置 → 骨の重み）で決めるので、重なった服と身体が一緒に動いてめり込みにくい。

名前は Unity の Humanoid に当てはめやすい英語と .L / .R。左 = 本人の左（+x）。
"""
import os
import numpy as np
from srkit import *
import limbs as L
import handmesh as HM
import shoes as SH
import hair as HR
import head as H
import eyes as E
import balance as BL

HERE = os.path.dirname(os.path.abspath(__file__))
SHO = np.array([.1240, .0150, 1.2250])           # 肩（上腕の骨の頭。服の上の線から 4 cm ほど下、あごから 10 cm 下）
ELB = np.array([.2240, .0240, 1.0320])           # ひじ（肩と手首を結ぶ線より少し後ろ）
WRI = L.WRIST
HIP = np.array([.0800, .0000, .8000])            # 股関節
KNE = np.array([.0782, -.0120, .4870])           # ひざ（少し前）
ANK = np.array([SH.AX, SH.AY, .0880])            # 足首
BALL, TOE = SH.place(np.array([0, -.1180, .0220])), SH.place(np.array([0, -.2000, .0180]))

# 指（素体の座標）: 付け根、第 2 関節、第 1 関節、先
_FINGERS = HM.JOINTS
_SEG = ('Proximal', 'Intermediate', 'Distal')
PONY_N = 5
_PC = np.asarray(HR.pony_center(121))
_PS = np.r_[0, np.cumsum(np.linalg.norm(np.diff(_PC, axis=0), axis=1))]
EYE = E.iris_plane(*E.IRIS_C) + E.NORMAL * .0550     # 目の骨: 虹彩の面から、面に垂直に 5.5 cm 奥（視線を振っても、虹彩がまぶたの面から離れない）
SIDE_Z = (1.4350, 1.3860, 1.3400, 1.2960)        # 横髪（もみあげ）の揺れ骨の節。最後が毛先


def bones():
    """名前 → (親, 頭, 尾, 回す面の向き)。"""
    b = {}
    f = (0, -1, 0)
    b['Hips'] = (None, (0, .0080, .8500), (0, .0100, .9050), f)
    b['Spine'] = ('Hips', (0, .0100, .9050), (0, .0120, 1.0000), f)
    b['Chest'] = ('Spine', (0, .0120, 1.0000), (0, .0160, 1.0950), f)
    b['UpperChest'] = ('Chest', (0, .0160, 1.0950), (0, .0300, 1.2620), f)
    b['Neck'] = ('UpperChest', (0, .0300, 1.2620), (0, .0170, 1.3440), f)
    b['Head'] = ('Neck', (0, .0170, 1.3440), (0, .0170, 1.5980), f)
    for sd, x in (('.L', 1), ('.R', -1)):
        m = lambda p: tuple(np.asarray(p, float) * (x, 1, 1))
        b['Shoulder' + sd] = ('UpperChest', m((.0200, .0080, 1.2440)), m(SHO), f)
        b['UpperArm' + sd] = ('Shoulder' + sd, m(SHO), m(ELB), f)
        # 二の腕の「振り」だけを受け取る補助の骨。ねじれは受け取らない（follow を参照）。肩の近くの布は、こちらに付ける
        b['ArmSwing' + sd] = ('Shoulder' + sd, m(SHO), m(ELB), f)
        b['LowerArm' + sd] = ('UpperArm' + sd, m(ELB), m(WRI), f)
        ax = unit(np.mean([_FINGERS[k][0] for k in HM.NAMES], 0) - WRI)
        b['Hand' + sd] = ('LowerArm' + sd, m(WRI), m(WRI + ax * .055), f)
        for k, q in _FINGERS.items():
            j = q
            pr = 'Hand' + sd
            for i, s in enumerate(_SEG):
                n = f'{k}{s}{sd}'
                b[n] = (pr, m(j[i]), m(j[i + 1]), f)
                pr = n
        b['UpperLeg' + sd] = ('Hips', m(HIP), m(KNE), f)
        b['LowerLeg' + sd] = ('UpperLeg' + sd, m(KNE), m(ANK), f)
        b['Foot' + sd] = ('LowerLeg' + sd, m(ANK), m(BALL), (0, 0, 1))
        b['Toes' + sd] = ('Foot' + sd, m(BALL), m(TOE), (0, 0, 1))
        # 上着のすそ（前）。ももを上げると、すそが押し上げられる（follow を参照）
        b['JacketHem' + sd] = ('Hips', m((.0700, -.1180, .9060)), m((.0700, -.1180, .8430)), f)
        # 目: 凹んだ虹彩が白目の面に沿って動くように、回す中心を奥に置く
        b['Eye' + sd] = ('Head', m(EYE), m(EYE + np.array([0, -.030, 0])), (0, 0, 1))
        # 横髪
        pts = [np.array([[.0930, .0860, .0800, .0730][i], [-.0430, -.0440, -.0500, -.0615][i], z]) for i, z in enumerate(SIDE_Z)]
        pr = 'Head'
        for i in range(3):
            n = f'HairSide{i + 1}{sd}'
            b[n] = (pr, m(pts[i]), m(pts[i + 1]), f)
            pr = n
    pr = 'Head'
    for i in range(PONY_N):
        a, c = (np.array([np.interp(t * _PS[-1], _PS, _PC[:, k]) for k in range(3)]) for t in (i / PONY_N, (i + 1) / PONY_N))
        n = f'Ponytail{i + 1}'
        b[n] = (pr, tuple(a), tuple(c), f)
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


def ramp(x, a, b):
    return smoothstep(a, b, x)


def spine(p, w=1.0, head=True, skull=0.0):
    """胴と首: 高さで Hips → … → Head を渡す。skull = 頭に付いていく割合の下限（顔とあごと、首の上のほう）。"""
    z, y = p[:, 2], p[:, 1]
    o = W(len(p))
    s1, s2, s3 = ramp(z, .868, .940), ramp(z, .955, 1.045), ramp(z, 1.050, 1.140)
    nk = ramp(z, 1.246, 1.302) if head else 0 * z
    hd = ramp(z, 1.300, 1.356) if head else 0 * z
    if head:                                                          # あごの下は頭と動く
        hd = np.maximum(np.maximum(hd, ramp(y, -.030, -.058) * ramp(z, 1.300, 1.324)), skull)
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
    up = 1 - ramp(z, .742, .868)
    lat = ramp(np.abs(x), -.004, .050)
    low = 1 - ramp(z, .716, .744)
    lg = up * (lat + (1 - lat) * low) * amount
    o.scale(1 - lg)
    kn = 1 - ramp(z, .432, .542)
    an = 1 - ramp(z, .116, .168)
    for sd, on in (('.L', x >= 0), ('.R', x < 0)):
        # 真ん中の近くは左右で分ける
        o.add('UpperLeg' + sd, lg * on * (1 - kn))
        o.add('LowerLeg' + sd, lg * on * kn * (1 - an))
        o.add('Foot' + sd, lg * on * kn * an)
    return o


def shoulder(p, o, amount=1.0):
    """肩の近くの胴を鎖骨へ。"""
    x, z = np.abs(p[:, 0]), p[:, 2]
    fr = ramp(-p[:, 1], .015, .065)                                  # 胸の前は、前立てが寄らないように外から
    c = ramp(x, .020 + .050 * fr, .092 + .055 * fr) * ramp(z, 1.100, 1.225) * .85 * amount
    mv = o.get('UpperChest', 0 * x) * c
    o['UpperChest'] = o['UpperChest'] - mv
    for sd, on in (('.L', p[:, 0] >= 0), ('.R', p[:, 0] < 0)):
        o.add('Shoulder' + sd, mv * on)
    return o


# 肩を分ける面の向き: 鎖骨の向き（横）と上腕の向きの真ん中
ARM_DIR = unit(ELB - SHO)
SPLIT = unit(ARM_DIR + np.array([1.0, 0, 0]))


def arm_top(q):
    """肩の上の側の、腕の割合。関節の 6 cm 内側から 9 cm 外側までで、ゆっくり渡す。

    狭いと、上げたときに肩の線が段になる（肩の線の点を 60・90・130 度まで動かして、折れがいちばん小さい幅を選んだ）。
    """
    fr = ramp(-q[:, 1], .015, .065)
    return ramp((q - SHO) @ SPLIT, -.062, .087) * (1 - fr * (1 - ramp(q[:, 0], .078, .140)))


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


def pony(p):
    """いちばん近い芯の位置で 5 本に渡す。"""
    d = ((p[:, None] - _PC[None]) ** 2).sum(-1)
    s = _PS[d.argmin(1)] / _PS[-1] * PONY_N
    # 下へ垂れた先は、芯の終わりより先も最後の骨
    o = W(len(p))
    left = np.ones(len(p))
    a = ramp(s, -.05, .45)
    o.add('Head', 1 - a)
    left = a
    for i in range(PONY_N):
        g = ramp(s, i + .62, i + 1.38) if i < PONY_N - 1 else 0 * s
        o.add(f'Ponytail{i + 1}', left * (1 - g))
        left = left * g
    return o


def side_hair(p):
    x, z = p[:, 0], p[:, 2]
    o = W(len(p))
    a = (1 - ramp(z, SIDE_Z[1] + .025, SIDE_Z[0] + .010)) * (np.abs(x) > .04)
    b = 1 - ramp(z, SIDE_Z[1] - .035, SIDE_Z[1] + .025)
    c = 1 - ramp(z, SIDE_Z[2] - .030, SIDE_Z[2] + .025)
    o.add('Head', 1 - a)
    for sd, on in (('.L', x >= 0), ('.R', x < 0)):
        o.add('HairSide1' + sd, a * on * (1 - b))
        o.add('HairSide2' + sd, a * on * b * (1 - c))
        o.add('HairSide3' + sd, a * on * b * c)
    return o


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
    if name == 'SR_Eyes':                                             # 虹彩・瞳は目の骨、光は半分だけ付いていく。まぶた・白目・角膜は頭
        g = np.asarray(m.attrs['gaze'])
        o = rigid(p, 'Head')
        o.scale(1 - g)
        o.add('Eye.L', g * (p[:, 0] > 0)), o.add('Eye.R', g * (p[:, 0] <= 0))
        return o
    if name in ('SR_Teeth', 'SR_Hair_Base', 'SR_Hair_Bangs'):
        return rigid(p, 'Head')
    if name == 'SR_Hair_Strands':
        return side_hair(p)
    if name == 'SR_Hair_Ponytail':
        return pony(p)
    if name == 'SR_Body':
        part = np.asarray(m.attrs['part'])
        out = []
        i = np.nonzero(part == 0)[0]
        w = spine(p[i], skull=np.asarray(m.attrs.get('skull', np.zeros(len(p))))[i])   # 頭を作らずに手足だけを組み立てたときは、ない
        out.append((i, w))
        i = np.nonzero(part == 1)[0]
        w = W(len(i))
        w.add('Hips', 1.0)
        out.append((i, legs(p[i], w)))
        for sd, x in (('.L', 1), ('.R', -1)):
            i = np.nonzero((part == 2) & (p[:, 0] * x > 0))[0]
            out.append((i, hand(p[i], sd, x, np.asarray(m.attrs['digit'])[i], np.asarray(m.attrs['thumb'])[i])))
        return merge(n, out)
    if name in ('SR_Shorts', 'SR_CompressionShorts', 'SR_Socks'):
        return legs(p, spine(p, head=False))
    if name.startswith('SR_Shoe'):
        sd, x = ('.L', 1) if name.endswith('L') else ('.R', -1)
        q = p * (x, 1, 1) - (SH.AX, SH.AY, 0)
        c, s = np.cos(SH.TOE_OUT), np.sin(SH.TOE_OUT)
        fy = -q[:, 0] * s + q[:, 1] * c
        t = 1 - ramp(fy, -.1360, -.1010)
        o = W(n)
        o.add('Foot' + sd, 1 - t)
        o.add('Toes' + sd, t)
        return o
    if name == 'SR_Shirt':
        return shoulder(p, legs(p, spine(p, head=False), .35))
    if name == 'SR_Jacket':
        return jacket(m, p)
    raise KeyError(name)


def jacket(m, p):
    """上着。本体もファスナーも裏地も、同じ式で決める（近い点から借りると、ひねったときにふちが波打つ）。

    腕の割合は、肩の上の側では関節からの位置、わきの下では袖ぐりの線からの距離で決め、その間を高さでつなぐ。
    """
    info = m._info
    n = len(p)
    LOW = .45                                                         # わきの下の袖ぐりの線での、腕の割合
    f = {0: np.zeros(n), 1: np.zeros(n)}
    is_sl = np.zeros(n, bool)
    for mir in (0, 1):
        is_sl[info['sleeve'][mir][0]:info['sleeve'][mir][1]] = True

    def torso(q, ring):
        t = ramp(q[:, 2], 1.128, 1.205)
        return t * arm_top(q) + (1 - t) * LOW * (1 - ramp(seg_dist(q, ring), -.012, .062))
    for mir, side in ((0, 1), (1, -1)):
        a, b, N = info['sleeve'][mir]
        s_ = np.array([side, 1, 1.0])
        ring = p[info['ring'][mir]] * s_
        f[mir] = np.where(~is_sl & (p[:, 0] * side > .02), torso(p * s_, ring), 0)
        # 袖: 袖ぐりの線の割合から始めて、上の側はすぐ、わきの下は 6 cm ほどで腕だけにする
        sq = np.asarray(info['sq'][mir])
        r = np.minimum(np.arange(b - a) // N, len(sq) - 2)
        k = np.arange(b - a) % N
        base = torso(ring[:N], ring)[k]
        low = 1 - ramp(ring[:N, 2], 1.128, 1.205)[k]
        f[mir][a:b] = base + (1 - base) * ramp(sq[r + 1, k], -.3, 1.0 + 1.4 * low)
    o = spine(p, head=False)
    # すその前は、補助の骨で押し上げる
    z, x, y = p[:, 2], p[:, 0], p[:, 1]
    g = (1 - ramp(z, *GZ)) * (1 - ramp(y, *GY)) * ~is_sl
    o.scale(1 - g)
    lf = ramp(x, -.035, .035)
    o.add('JacketHem.L', g * lf)
    o.add('JacketHem.R', g * (1 - lf))
    o = shoulder(p, o)
    for mir, sd, x_ in ((0, '.L', 1), (1, '.R', -1)):
        o = arm(p, o, f[mir], sd, x_)
    # 襟: 上へ行くほど首に付いていく
    ring = p[info['neck']]
    co = np.zeros(n, bool)
    for row in m._coll:
        co[np.array(row)] = True
    co[info['total']:] = True                                         # ファスナー
    for rw in info['flap'].values():                                  # 前立て（上の端は、襟の布のすぐ裏に重なっている）
        co[np.concatenate(rw)] = True
    # 襟・前立て・ファスナーは同じ式で決める（ずれると、首をかしげたとき前立てが襟の布を突き抜ける）
    t = co * .45 * np.clip(seg_dist(p, ring) / .052, 0, 1) * ramp(z, 1.222, 1.252)
    o.scale(1 - t)
    o.add('Neck', t)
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
    BL.settle(P, BONES)                                               # 頭と靴を縮める（骨も一緒に）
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
           + [('UpperArm.L', X, 46), ('LowerArm.L', tuple(_elbow('.L')), 88), ('UpperArm.R', X, -34), ('LowerArm.R', tuple(_elbow('.R')), 92)] + fist('.L', 55) + fist('.R', 55)
           + [(f'Ponytail{i}', X, 12 - 2 * i) for i in range(1, 6)],
}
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


HEM = (10.0, 120.0, 140.0)                       # ももを前へ上げた角度がこの間のとき、すそを 0 度から 3 つ目の角度まで上げる
GY, GZ = (-.088, -.020), (.868, .908)            # すその骨に付いていく範囲（前後、高さ）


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
        o['JacketHem' + sd] = rot(X, -np.clip((th - HEM[0]) / (HEM[1] - HEM[0]), 0, 1) * HEM[2])
    return o


def solve(pose):
    """ポーズの骨の行列（元の位置 → 動いた位置の 4×4）。"""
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
