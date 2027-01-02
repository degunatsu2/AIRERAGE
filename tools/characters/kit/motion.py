"""人の動きを、キーポーズの言葉で書いて、骨の回転にする道具（docs/27 の 12 章）。

動きの中身は、キャラクターのフォルダの motions.py に書く。ここには、書き方（Clip・K・leg・foot・arm・reach）と、姿勢の計算・確認・書き出しがある。

    bash tools/characters/kit/model.sh storm_runner motion strip 出力 [動き…]     横から見たコマを並べる（--turn 角度 で見る向きを変える）
    bash tools/characters/kit/model.sh storm_runner motion check [動き…]          関節・接地・なめらかさ・床と壁へのめり込みを数で調べる
    bash tools/characters/kit/model.sh storm_runner motion palm wall [コマ]       手のひらを壁に付ける腕 reach(…) の値を探す（20 秒ほど）
    bash tools/characters/kit/model.sh storm_runner motion joints 出力.json 動き  コマ打ちの動きの関節の位置（オバケの下見 shape_lab の smear に渡す）
    bash tools/characters/kit/model.sh storm_runner motion export                 Unity が読むファイル（<名前>Motion.bytes）を書く
    bash tools/characters/kit/model.sh storm_runner motion blend                  .blend にアクションとして入れ直す（actions.py）

言葉（角度は度、長さは身長 1.60 m の枠の m。1 コマ = 1/60 秒 = 試合の 1 ティック）:

- hip=(前, 上, 左): 腰の真ん中の、立ち姿からのずれ。tilt=(前かがみ, 左を向く, 左へ傾く): 腰の向き。
- spine=(前かがみ, 左を向く, 左へ傾く): 腰から胸までの合計。look=(下を向く, 左を向く, 左へ傾く): 顔の向き（体が傾いても変わらない）。
  head= は、胸に対する向き（宙返りのように、頭が体と一緒に回るとき）。
- L・R: 左右の脚。leg(前へ上げる, ひざ, 足首の底屈, 外へ開く, つま先を外へ, つま先の底屈) は関節の角度。
  foot(前, 上, かかとを上げる, 外, つま先を外へ, ひざを外へ) は、足の指の付け根の裏の位置（立ち姿の位置からのずれ）で決める。地面に着く足はこちら。
- LA・RA: 左右の腕。arm(前へ上げる, ひじ, 外へ開く, 内へひねる, 前腕を内へひねる, 手首を手のひらへ曲げる, 手首を親指の側へ曲げる) は胸に対する角度。
  reach(前, 上, 外, ひじを外へ上げる, …) は、手首の位置（前後は腰の真上から、上は地面から）。grip(…) は、同じことを胸に対して（胸が動けば付いていく）。
  aim(角度, 長さ, 外, …) は、肩から見て、前を 0・上を 90・後ろを 180 度とした方へ、手首を長さだけ離して置く。
- LH・RH: 手の形の名前（HANDS）。

アニメの絵のように、姿勢を 1 枚ずつ決めて、枚ごとに違う長さだけ見せる動き（コマ打ち。Clip(…, cells=True)。docs/26 8.8）では、キーポーズ 1 つが絵 1 枚で、
次のキーのコマまで止まったまま見せる（間は作らない）。絵には、次の 3 つを足せる:

- size={'LowerLeg.R': (長さの倍率, 太さの倍率), …}: 骨を伸ばす・太らせる（足の骨は全体の大きさ）。
- squash=(横の倍率, 縦の倍率): 体全体を、画面の中でつぶす・伸ばす。
- sweep=[sweep('R', 度, …), …]: 手足が通った跡のオバケ（SmearShape が描く）。度は、今の手足から見た尾の側の角度（上が正）。
"""
import argparse
import json
import os
import struct
import sys

import numpy as np

X, Y, Z = np.eye(3)
FPS = 60
LEG = dict(fwd=0, knee=0, ankle=0, out=2, roll=5, toe=0)
FOOT = dict(f=0, u=0, pitch=0, s=0, yaw=6, splay=4)
ARM = dict(fwd=0, elbow=12, out=8, roll=0, twist=0, wrist=0, dev=0)
REACH = dict(f=0, u=0, s=0, swing=15, twist=0, wrist=0, dev=0)
AIM = dict(theta=0, r=.43, s=0, swing=15, twist=0, wrist=0, dev=0)
BODY = ('hip', 'tilt', 'spine', 'look', 'head')
SPINE = (('Spine', .30), ('Chest', .35), ('UpperChest', .35))
REACH_LIMIT = .999
MIDDLE = .80                                                                     # 体の真ん中の高さ（m。試合の当たりの箱の真ん中）
SWEEPS = ('sheet', 'lines', 'ghost', 'rush')                                              # オバケの種類の番号（Unity の SmearKind と同じ順）
FAST = ('cloak', 'castle', 'walljump')                                          # 一瞬で姿勢が変わる技（コマの間の飛びを大目に見る）


# ---------------------------------------------------------------- 書き方

def _spec(kind, names, values, args, kw):
    d = dict(values)
    d.update(zip(names, args))
    for k in kw:
        if k not in d:
            raise TypeError(f'{kind} に {k} はない')
    d.update(kw)
    return kind, np.array([d[k] for k in values], float)


def leg(*a, **k):
    return _spec('leg', ('fwd', 'knee', 'ankle', 'out', 'roll', 'toe'), LEG, a, k)


def foot(*a, **k):
    return _spec('foot', ('f', 'u', 'pitch', 's', 'yaw', 'splay'), FOOT, a, k)


def arm(*a, **k):
    return _spec('arm', ('fwd', 'elbow', 'out', 'roll', 'twist', 'wrist', 'dev'), ARM, a, k)


def reach(*a, **k):
    return _spec('reach', ('f', 'u', 's', 'swing', 'twist', 'wrist', 'dev'), REACH, a, k)


def grip(*a, **k):
    return 'grip', reach(*a, **k)[1]


def aim(*a, **k):
    return _spec('aim', ('theta', 'r', 's', 'swing', 'twist', 'wrist', 'dev'), AIM, a, k)


def sweep(limb, degrees, kind='sheet', gone=0.0, reach=1.0, seed=0, flat=1.0):
    """手足 limb（L・R・LA・RA）が通った跡。gone は消えた割合（0〜1）、reach は太さと届く長さの倍率、seed は毛羽立ちの並び。

    kind: 'sheet' 振り抜いた 1 枚の面、'lines' 通った跡の弧、'ghost' 前の絵の手足から引き戻した跡、'rush' まっすぐな筋（度は、手足の向きから見た尾の向き。
    180 で手足をさかのぼる、0 で付け根から先の方へ）。flat: 弧の面の縦の割合（1 = 画面の面、0.2 くらい = 地面と平行に回る輪）。"""
    if limb not in ('L', 'R', 'LA', 'RA') or kind not in SWEEPS:
        raise ValueError(f'sweep {limb} {kind} はない')
    return dict(limb=limb, degrees=float(degrees), kind=kind, gone=float(gone), reach=float(reach), seed=int(seed), flat=float(flat))


def K(frame, **parts):
    """キーポーズ。書かなかった部分は、前後のキーの間をそのまま通る。"""
    known = BODY + ('L', 'R', 'LA', 'RA', 'LH', 'RH', 'size', 'squash', 'sweep', 'go', 'on', 'mid')
    for k in parts:
        if k not in known:
            raise TypeError(f'キーポーズに {k} はない')
    return frame, parts


def mirrored(key, shift=0):
    """左右を入れ替えたキーポーズ。"""
    f, p = key
    q = {}
    for k, v in p.items():
        if k == 'hip':
            q[k] = (v[0], v[1], -v[2])
        elif k in BODY:
            q[k] = (v[0], -v[1], -v[2])
        elif k == 'size':
            q[k] = {b[:-1] + {'L': 'R', 'R': 'L'}[b[-1]] if b[-2:] in ('.L', '.R') else b: e for b, e in v.items()}
        elif k == 'sweep':
            q[k] = [dict(w, limb=w['limb'].translate(str.maketrans('LR', 'RL'))) for w in v]
        elif k in ('squash', 'go', 'on', 'mid'):
            q[k] = v
        else:
            q[{'L': 'R', 'R': 'L', 'LA': 'RA', 'RA': 'LA', 'LH': 'RH', 'RH': 'LH'}[k]] = v
    return f + shift, q


class Clip:
    """1 つの動き。

    n: 長さ（コマ）。loop: くり返す（n コマ目 = 0 コマ目）。half: 前の半分だけを書き、後ろの半分は左右を入れ替えて作る。
    turn: 体の正面を、カメラの側へ向けておく角度。marks: 名前 → コマ（判定の始まり hit0・終わり end0 など。試合の技のデータに合わせて伸び縮みさせる）。
    speed: くり返す歩きと走りで、1 周で進む長さ（m。身長 1.60 m の枠）。param: コマを時間でなく値で選ぶとき、(0 コマ目の値, 最後のコマの値)。
    face: [(コマ, 表情の名前)…]。lag: 腕・頭・手首を、胴より何コマ遅らせるか。curve: 'pchip'（行きすぎない）か 'cubic'（なめらかに通り抜ける。くり返す動き）。
    life: 止まって見える動きに足す、呼吸と体の揺らぎの強さ（1 で、ふつうに立っている人くらい）。step: 書き出すときに、何コマごとに持つか（ゆっくりした
    長い動きは 3〜4。間は Unity がつなぐ）。
    cells: キーポーズ 1 つを絵 1 枚として、次のキーまで止めて見せる（コマ打ち）。step・life・lag には使えない。
        ground も付けたら、つぶし・伸ばしは床を中心にする（足が浮いたり、めり込んだりしない）。
    on: コマ打ちの動きで、間の絵 1 枚を何コマ見せるか（0 = 間の絵を作らない）。キーごとに変えられる:
        on: このキーから次のキーまでの、間の絵 1 枚の長さ。
        go: 間の絵が、次のキーへどこまで近づくか（1 = 一定の割合で次へ。0.1 = ほとんど止まったまま、わずかに沈んで待つ。振る前のため・当てた後の止め）。
        mid: 間の絵を自分で決める {このキーから何コマ後: 次のキーへの割合}。
        長さ n のコマに置いたキーは、見せない（その前の間の絵の行き先だけになる）。
    ground: 足が地面にある動き（床へのめり込みを調べる）。wall: 背中の側の壁に触れる動き。体の中心から壁の面までの長さ（m。手足が壁に付いているかを調べる）。
    """

    def __init__(s, name, n, keys, loop=False, half=False, turn=22, marks=None, speed=0.0, param=None, face=None, lag=None, curve=None, ground=False, wall=0.0, note='', life=0.0, step=1, cells=False, on=0.0):
        s.name, s.n, s.loop, s.turn, s.marks, s.speed, s.param, s.face, s.ground, s.wall, s.note = name, n, loop, turn, dict(marks or {}), speed, param, list(face or []), ground, wall, note
        s.life, s.step, s.cells = life, step, cells
        if cells and (life or step != 1 or lag):
            raise ValueError(f'{name}: コマ打ちの動きには、life・step・lag を使えない')
        if not cells and (on or any(k in p for _, p in keys for k in CELL)):
            raise ValueError(f'{name}: {"・".join(CELL)} は、コマ打ちの動き（cells=True）だけ')
        if step > 1 and n % step:
            raise ValueError(f'{name}: 長さ {n} が step {step} で割り切れない')
        s.lag = dict(arm=0.0, head=0.0, hand=0.0)
        s.lag.update(lag or {})
        s.curve = curve or ('cubic' if loop else 'pchip')
        if half:
            keys = keys + [mirrored(k, n / 2) for k in keys]
        s.keys = sorted(keys, key=lambda k: k[0])
        s.drawings = list(s._drawings(on)) if cells else []

    def _drawings(s, on):
        """コマ打ちの絵を順に: (見せ始めるコマ, 姿勢を読むコマ, 絵に付ける物)。キーポーズの間に、間の絵（中割り）を入れる。

        絵を止めるだけだと、戻りや切り返しで手足が 1 枚に 30〜50 cm 飛んで、カクカクに見える。キーポーズと、振る瞬間の飛びは残して、そのほかを埋める。"""
        after = [k[0] for k in s.keys[1:]] + [s.n]
        for i, ((f, p), end) in enumerate(zip(s.keys, after)):
            if f >= s.n:
                continue
            own = {k: p[k] for k in ('size', 'squash', 'sweep') if k in p}
            yield f, f, own
            last = i + 1 == len(s.keys)
            long, each, go = end - f, p.get('on', on), p.get('go', 1.0)
            if 'mid' in p:
                mid = sorted(p['mid'].items())
            elif not each or (last and not s.loop):
                continue
            else:
                n = max(1, int(round(long / each)))
                mid = [(long * k / n, k / n if go == 1 else go * (1 - (1 - k / (n - 1)) ** 2)) for k in range(1, n)]
            then = s.keys[0 if last else i + 1][1]
            for at, w in mid:
                if not 0 < at < long or not 0 <= w <= 1:
                    raise ValueError(f'{s.name}: コマ {f} の間の絵 {at}: {w}')
                yield f + at, f + w * long, _between(own, then, at / long, w)

    @property
    def frames(s):
        return s.n if s.loop else s.n + 1

    def cell(s, t):
        """コマ打ちの動きで、コマ t に見せる絵。"""
        return s.drawings[max([i for i, k in enumerate(s.drawings) if k[0] <= t + 1e-6], default=0)]


CELL = ('size', 'squash', 'sweep', 'go', 'on', 'mid')


def _between(a, b, x, w):
    """間の絵に付ける物。手足の伸びは時間 x で、体のつぶしは姿勢の割合 w で次の絵へ移り、オバケは消えていく。"""
    mix2 = lambda p, q, t: tuple(u + (v - u) * t for u, v in zip(p, q))
    o, size, last = {}, a.get('size', {}), b.get('size', {})
    if size or last:
        o['size'] = {n: mix2(size.get(n, (1, 1)), last.get(n, (1, 1)), x) for n in {**size, **last}} if size else {}
    if 'squash' in a or 'squash' in b:
        o['squash'] = mix2(a.get('squash', (1, 1)), b.get('squash', (1, 1)), w)
    left = [dict(q, gone=q['gone'] + (1 - q['gone']) * min(1.0, x * 1.5)) for q in a.get('sweep', [])]
    o['sweep'] = [q for q in left if q['gone'] < .92]
    return o


# ---------------------------------------------------------------- 回転の計算

def rot(axis, deg):
    a = np.asarray(axis, float)
    a = a / np.linalg.norm(a)
    c, s = np.cos(np.radians(deg)), np.sin(np.radians(deg))
    k = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + s * k + (1 - c) * k @ k


def unit(v):
    return v / max(np.linalg.norm(v), 1e-12)


def arc(a, b):
    c = np.cross(a, b)
    s = np.linalg.norm(c)
    return np.eye(3) if s < 1e-9 else rot(c, np.degrees(np.arctan2(s, a @ b)))


def frame(d, h):
    """向き d と、それに直角にした h から作る枠（列）。"""
    d = unit(d)
    h = unit(h - d * (h @ d))
    return np.stack([d, h, np.cross(d, h)], 1)


def quat(m):
    """回転の行列 → (x, y, z, w)。"""
    m = np.asarray(m)
    q = np.array([1 + m[0, 0] - m[1, 1] - m[2, 2], 1 - m[0, 0] + m[1, 1] - m[2, 2], 1 - m[0, 0] - m[1, 1] + m[2, 2], 1 + m[0, 0] + m[1, 1] + m[2, 2]])
    i = int(np.argmax(q))
    r = np.array([[q[0], m[0, 1] + m[1, 0], m[0, 2] + m[2, 0], m[2, 1] - m[1, 2]], [m[0, 1] + m[1, 0], q[1], m[1, 2] + m[2, 1], m[0, 2] - m[2, 0]],
                  [m[0, 2] + m[2, 0], m[1, 2] + m[2, 1], q[2], m[1, 0] - m[0, 1]], [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], q[3]]])[i]
    r = r / np.linalg.norm(r)
    return r if r[3] >= 0 else -r


def matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def rotvec(m):
    q = quat(m)
    s = np.linalg.norm(q[:3])
    return np.zeros(3) if s < 1e-9 else q[:3] / s * 2 * np.arctan2(s, q[3])


def expm(v):
    a = np.linalg.norm(v)
    return np.eye(3) if a < 1e-9 else rot(v, np.degrees(a))


def mix(a, b, t):
    """回転 a から b へ t の割合。"""
    return a if t <= 0 else b if t >= 1 else a @ expm(rotvec(a.T @ b) * t)


def ypr(v):
    """(前かがみ, 左を向く, 左へ傾く) → 行列。"""
    return rot(Z, v[1]) @ rot(X, v[0]) @ rot(Y, v[2])


FLIP = np.diag([-1.0, 1, 1])


def twist_about(m, axis):
    """回転 m のうち、軸 axis のまわりの角度（度）。"""
    q = quat(m)
    return float(np.degrees(2 * np.arctan2(q[:3] @ axis, q[3])))


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- 体

class Body:
    """骨の長さと元の向き。手足の計算は左で行い、右は左右を入れ替えて使う。"""

    def __init__(s, rig):
        import balance
        balance.settle({}, rig.BONES)                                            # 頭と靴を縮めた後の骨
        s.rig, s.B = rig, rig.BONES
        s.head = {n: np.array(b[1], float) for n, b in rig.BONES.items()}
        P = s.head
        s.hip, s.knee, s.ankle = P['UpperLeg.L'], P['LowerLeg.L'], P['Foot.L']
        s.ball = P['Toes.L']
        s.sole = np.array([s.ball[0], s.ball[1], 0.0])
        s.L1, s.L2 = np.linalg.norm(s.knee - s.hip), np.linalg.norm(s.ankle - s.knee)
        s.clav, s.sho, s.elb, s.wri = P['Shoulder.L'], P['UpperArm.L'], P['LowerArm.L'], P['Hand.L']
        s.A1, s.A2 = np.linalg.norm(s.elb - s.sho), np.linalg.norm(s.wri - s.elb)
        s.a0, s.u0 = unit(s.elb - s.sho), unit(s.wri - s.elb)
        s.e0 = np.array(rig._elbow('.L'), float)                                 # ひじを曲げる軸（正で前腕が前へ）
        s.down = arc(s.a0, -Z)
        s.hang = np.degrees(np.arccos(-s.a0[2]))                                 # 立ち姿の腕の、真下からの角度
        import handmesh as HM
        s.T, s.RR, s.N = HM.T, HM.R, HM.N
        s.names = [n for n in rig.BONES if not n.startswith(rig.HELPERS)]
        s.moving = [n for n in s.names if not n.startswith(('Hair', 'Ponytail', 'Eye'))]
        s.hands = {k: s._hand(f('.L')) for k, f in hands(rig).items()}

    def stretch(s, bone, along, thick):
        """骨を、先の骨の向きへ along 倍に伸ばし、太さを thick 倍にする行列（元の姿勢の座標）。先の骨がない足は、全体の大きさ。"""
        name, sd = bone.split('.')
        end = dict(UpperLeg='LowerLeg', LowerLeg='Foot', UpperArm='LowerArm', LowerArm='Hand').get(name)
        if end is None:
            return np.eye(3) * along
        d = unit(s.head[f'{end}.{sd}'] - s.head[bone])
        return np.eye(3) * thick + (along - thick) * np.outer(d, d)

    def _hand(s, pose):
        o = {}
        for n, ax, d in pose:
            o[n[:-2]] = s.rig.rot(ax, d) @ o.get(n[:-2], np.eye(3))
        return o

    # ---- 脚

    def leg_fk(s, v):
        f, knee, ankle, out, roll, toe = v
        return rot(X, -f) @ rot(Y, -out) @ rot(Z, roll), rot(X, knee), rot(X, ankle), rot(X, toe)

    def leg_ik(s, G, hip, v, over):
        """腰の回転 G と股関節の位置 hip から、足の置き方 v に届く脚。"""
        f, u, pitch, side, yaw, splay = v
        F = rot(Z, yaw) @ rot(X, pitch)
        ball = s.sole + np.array([side, -f, u])
        a = ball + F @ (s.ankle - s.sole)
        w = a - hip
        d = np.linalg.norm(w)
        top = (s.L1 + s.L2) * REACH_LIMIT
        over.append(max(0.0, d - top))
        d = min(d, top)
        n = unit(w)
        yaw_h = np.degrees(np.arctan2(G[0, 0] * 0 - G[0, 1], G[1, 1]))           # 腰が向いている方（真上から見た角度）
        h = rot(Z, yaw_h + splay) @ X
        h = unit(h - n * (h @ n))
        al = np.degrees(np.arccos(np.clip((s.L1 ** 2 + d * d - s.L2 ** 2) / (2 * s.L1 * d), -1, 1)))
        d1 = rot(h, -al) @ n
        k = hip + s.L1 * d1
        d2 = unit(hip + n * d - k)
        A = frame(d1, h) @ frame(s.knee - s.hip, X).T
        B = frame(d2, h) @ frame(s.ankle - s.knee, X).T
        toe = -np.clip(pitch, 0, 55) * (1 - smooth(.01, .06, u))
        return G.T @ A, A.T @ B, B.T @ F, rot(X, toe)

    def leg_read(s, R):
        """関節の回転 → leg の値。"""
        t = R[0]
        b = np.degrees(np.arcsin(np.clip(t[0, 2], -1, 1)))
        a, c = np.degrees(np.arctan2(-t[1, 2], t[2, 2])), np.degrees(np.arctan2(-t[0, 1], t[0, 0]))
        x = [float(np.degrees(np.arctan2(m[2, 1], m[1, 1]))) for m in R[1:]]
        return np.array([-a, x[0], x[1], -b, c, x[2]])

    def leg_place(s, G, hip, R):
        """関節の回転 → foot の値（足の裏の位置と傾き）。"""
        A = G @ R[0]
        k = hip + A @ (s.knee - s.hip)
        B = A @ R[1]
        a = k + B @ (s.ankle - s.knee)
        F = B @ R[2]
        ball = a + F @ (s.sole - s.ankle)
        q = ball - s.sole
        toe = F @ -Y
        yaw = np.degrees(np.arctan2(toe[0], -toe[1]))
        pitch = np.degrees(np.arctan2(-toe[2], np.hypot(toe[0], toe[1])))
        return np.array([-q[1], q[2], pitch, q[0], yaw, s.leg_read(R)[4]])

    # ---- 腕

    def clavicle(s, d):
        """腕の向き d（胸に対して）に合わせた鎖骨の回し方。腕を上げると肩も上がり、前へ出すと肩も前へ出る。"""
        up = np.degrees(np.arccos(np.clip(-d[2], -1, 1)))
        r = np.hypot(d[0], d[1])
        side = 1.0 if r < 1e-6 else np.clip(d[0] / r, -1, 1) ** 2
        side = side + (1 - side) * smooth(110, 170, up)
        raise_ = .33 * max(0.0, up - s.hang) * (side + (1 - side) * .42)
        return rot(Z, -14 * np.clip(-d[1], -1, 1) * (1 - .5 * smooth(110, 170, up))) @ rot(Y, -raise_)

    def arm_fk(s, v):
        f, elbow, out, roll, tw, wrist, dev = v
        t = rot(X, -f) @ rot(Y, -out) @ rot(Z, -roll) @ s.down
        C = s.clavicle(t @ s.a0)
        return C, C.T @ t, rot(s.e0, elbow) @ rot(s.u0, tw * .5), s.wrist(tw, wrist, dev)

    def wrist(s, tw, wrist, dev):
        return rot(s.u0, tw * .5) @ rot(-s.RR, wrist) @ rot(-s.N, dev)

    def arm_ik(s, G, chest, v, over, local):
        """胸の回転 G と、胸の骨の動き chest（元の位置 → 動いた位置）から、手首を置いた腕。local なら v の位置は胸に対して。"""
        f, u, side, swing, tw, wrist, dev = v
        w = np.array([side, s.head['Hips'][1] - f, u])
        if local:
            w = chest(w)
        C = np.eye(3)
        for _ in range(3):
            sho = chest(s.clav + C @ (s.sho - s.clav))
            C = s.clavicle(G.T @ unit(w - sho))
        sho = chest(s.clav + C @ (s.sho - s.clav))
        q = w - sho
        d = np.linalg.norm(q)
        top = (s.A1 + s.A2) * REACH_LIMIT
        over.append(max(0.0, d - top))
        d = min(d, top)
        n = unit(q)
        pole = G @ np.array([np.sin(np.radians(swing)), .45, -np.cos(np.radians(swing))])
        pole = unit(pole - n * (pole @ n))
        al = np.arccos(np.clip((s.A1 ** 2 + d * d - s.A2 ** 2) / (2 * s.A1 * d), -1, 1))
        d1 = np.cos(al) * n + np.sin(al) * pole
        e = sho + s.A1 * d1
        d2 = unit(sho + n * d - e)
        h = np.cross(d1, d2)
        h = unit(h) if np.linalg.norm(h) > 1e-4 else unit(np.cross(d1, -pole))
        A = frame(d1, h) @ frame(s.a0, s.e0).T
        B = frame(d2, h) @ frame(s.u0, s.e0).T
        return C, (G @ C).T @ A, A.T @ B @ rot(s.u0, tw * .5), s.wrist(tw, wrist, dev)

    def arm_read(s, R, tail):
        t = R[0] @ R[1] @ s.down.T
        b = np.degrees(np.arcsin(np.clip(t[0, 2], -1, 1)))
        a, c = np.degrees(np.arctan2(-t[1, 2], t[2, 2])), np.degrees(np.arctan2(-t[0, 1], t[0, 0]))
        return np.array([-a, twist_about(R[2], s.e0), -b, -c, *tail])

    def arm_place(s, G, chest, R, tail, local):
        sho = chest(s.clav + R[0] @ (s.sho - s.clav))
        A = G @ R[0] @ R[1]
        e = sho + A @ (s.elb - s.sho)
        w = e + A @ R[2] @ (s.wri - s.elb)
        n = unit(w - sho)
        p = G.T @ unit((e - sho) - n * ((e - sho) @ n))
        if local:
            w = s.head['UpperChest'] + G.T @ (w - chest(s.head['UpperChest']))
        return np.array([s.head['Hips'][1] - w[1], w[2], w[0], np.degrees(np.arctan2(p[0], -p[2])), *tail])


# ピース: 人さし指と中指は伸ばして開き、薬指と小指はたたんで、親指で押さえる。
# ピース（docs/27 12.12）: 伸ばす 2 本は、付け根も先の節も手の甲の側へ少し反らす（0 度では、丸まって見える）。薬指と小指は深く折り、親指を手のひらの前で薬指の上へ渡して押さえる
V_SIGN = [(-9, -3, -3), (-7, -2, -3), (78, 96, 56), (80, 96, 56)]
V_THUMB = (34, 42, 38)
V_OPEN = (13, -28)                    # 人さし指・中指を開く角度（fingers の spread）
V_CROSS = (-12, -10)                  # 親指を小指の側へ寄せる角度（甲の軸のまわり・指先の軸のまわり）


def _v_sign(rig, sd):
    x = 1 if sd == '.L' else -1
    m = np.array((x, 1, 1))
    f = lambda spread, *names: _fingers(rig.fingers(sd, V_SIGN, V_THUMB, spread), *names)
    cross = [(f'ThumbProximal{sd}', -rig.HM.N * m, V_CROSS[0] * x), (f'ThumbProximal{sd}', rig.HM.T * m, V_CROSS[1] * x)]
    return f(V_OPEN[0], 'Index') + f(V_OPEN[1], 'Middle') + f(3, 'Ring', 'Little') + cross + f(3, 'Thumb')


def _fingers(pose, *names):
    return [r for r in pose if r[0].startswith(names)]


def hands(rig):
    f = rig.fingers
    return {
        'flat': lambda sd: [],
        'relax': rig.relax,
        'fist': lambda sd: rig.fist(sd, 74),
        'open': lambda sd: f(sd, [(-5, 0, 0)] * 4, (-8, -4, 0), 9),
        'run': lambda sd: f(sd, [(34, 44, 26), (38, 48, 28), (42, 50, 28), (44, 50, 28)], (12, 18, 18), -2),       # 走るときの、軽く丸めた手
        'grip': lambda sd: f(sd, [(56, 74, 44), (58, 76, 44), (60, 76, 44), (62, 76, 44)], (26, 34, 32)),
        'claw': lambda sd: f(sd, [(8, 34, 26)] * 4, (0, 12, 16), 8),                                                # 風をつかむ・壁に付く手
        'point': lambda sd: f(sd, [(0, 2, 2), (66, 84, 52), (68, 84, 52), (68, 82, 52)], (24, 36, 38)),
        'v': lambda sd: _v_sign(rig, sd),                                                                            # ピース
        'blade': lambda sd: f(sd, [(2, 4, 3), (3, 5, 4), (4, 6, 4), (5, 6, 4)], (10, 16, 10), -3),                  # 指をそろえて伸ばした手
    }


# ---------------------------------------------------------------- 動き → 骨の回転

class Track:
    """1 つの部分の値の線。キーのない動きでは、いつも同じ値。"""

    def __init__(s, keys, n, loop, curve):
        t = np.array([k[0] for k in keys], float)
        y = np.array([k[1] for k in keys], float)
        s.one = y[0] if len(t) == 1 else None
        if s.one is not None:
            return
        if loop:
            m = min(3, len(t))
            t, y = np.r_[t[-m:] - n, t, t[:m] + n], np.vstack([y[-m:], y, y[:m]])
        s.lo, s.hi = t[0], t[-1]
        from scipy.interpolate import CubicSpline, PchipInterpolator
        s.f = CubicSpline(t, y, axis=0) if curve == 'cubic' and loop else PchipInterpolator(t, y, axis=0)

    def __call__(s, t):
        return s.one if s.one is not None else s.f(np.clip(t, s.lo, s.hi))


class Player:
    """Clip を読んで、コマごとの骨の回転を出す。"""

    def __init__(s, body, clip):
        s.b, s.c = body, clip
        s.over = []
        s.alive = False                                                          # キーを読む間は、呼吸と揺らぎを足さない（足と手の位置を、書いたとおりに読む）
        keys = clip.keys
        T = lambda k, default, curve=None: Track([(f, p[k]) for f, p in keys if k in p] or [(0, default)], clip.n, clip.loop, curve or clip.curve)
        s.body = {k: T(k, (0, 0, 0)) for k in BODY}
        s.relative = any('head' in p for _, p in keys)
        if s.relative and any('look' in p for _, p in keys):
            raise ValueError(f'{clip.name}: look と head は一緒に使えない')
        s.legs, s.arms, s.hand = {}, {}, {}
        for sd in 'LR':
            fk, ik, on = [], [], []
            for f, p in keys:
                if sd not in p:
                    continue
                kind, v = p[sd]
                G, hip = s._hip(s._values(f), sd)
                if kind == 'leg':
                    R = body.leg_fk(v)
                    fk.append((f, v)), ik.append((f, body.leg_place(G, hip, R)))
                else:
                    R = body.leg_ik(G, hip, v, [])
                    ik.append((f, v)), fk.append((f, body.leg_read(R)))
                on.append((f, [kind == 'foot']))
            if not fk:
                raise ValueError(f'{clip.name}: {sd} の脚のキーがない')
            s.legs[sd] = [Track(k, clip.n, clip.loop, c) for k, c in ((fk, clip.curve), (ik, 'pchip'), (on, 'pchip'))]
            a = sd + 'A'
            kinds = {p[a][0] for _, p in keys if a in p}
            if {'reach', 'grip'} <= kinds:
                raise ValueError(f'{clip.name}: reach と grip は一緒に使えない')
            local = 'grip' in kinds
            fk, ik, on = [], [], []
            for f, p in keys:
                if a not in p:
                    continue
                kind, v = p[a]
                G, chest = s._chest(s._values(f), sd)
                if kind == 'aim':
                    q = np.radians(v[0])
                    d = np.array([0, -np.cos(q), np.sin(q)])
                    C = body.clavicle(G.T @ d)                                   # 腕を上げた分だけ動いた肩から測る
                    w = chest(body.clav + C @ (body.sho - body.clav)) + d * v[1] + X * v[2]
                    v = np.array([body.head['Hips'][1] - w[1], w[2], w[0], *v[3:]])
                if kind == 'arm':
                    R = body.arm_fk(v)
                    fk.append((f, v)), ik.append((f, body.arm_place(G, chest, R, v[4:], local)))
                else:
                    R = body.arm_ik(G, chest, v, [], local)
                    ik.append((f, v)), fk.append((f, body.arm_read(R, v[4:])))
                on.append((f, [kind != 'arm']))
            if not fk:
                raise ValueError(f'{clip.name}: {a} の腕のキーがない')
            s.arms[sd] = [Track(k, clip.n, clip.loop, c) for k, c in ((_unwrap(fk), clip.curve), (ik, clip.curve), (on, 'pchip'))] + [local]
            h = sd + 'H'
            s.hand[sd] = sorted((f, p[h]) for f, p in keys if h in p) or [(0, 'relax')]
        s.alive = True

    def _values(s, f, head_lag=0.0):
        v = {k: (t(s._wrap(f - head_lag)) if k in ('look', 'head') else t(f)) for k, t in s.body.items()}
        if s.c.life and s.alive:
            breath, sway = s._life(f)
            v['hip'] = v['hip'] + np.array([.005 * sway[0], .003 * breath, .004 * sway[1]])
            v['tilt'] = v['tilt'] + np.array([.3 * sway[1], .7 * sway[2], .5 * sway[0]])
            v['spine'] = v['spine'] + np.array([-1.7 * breath + .4 * sway[0], -.8 * sway[2], -.5 * sway[0]])
            if not s.relative:
                v['look'] = v['look'] + np.array([.8 * sway[2] - .5 * breath, 1.6 * sway[1], .7 * sway[2]])
        return v

    def _life(s, f):
        """呼吸（吸うのは速く、吐くのは長い。1 回 4 秒ほど）と、体の揺らぎ 3 本。繰り返す動きでは 1 周でつながる。それ以外は、始めと終わりで 0。"""
        n, w = s.c.n, s.c.life
        if s.c.loop:
            turns = max(1, round(n / 240))
            cycle = [max(1, round(n * q / 60)) for q in (.13, .19, .29)]
            u = [2 * np.pi * k * f / n for k in cycle]
        else:
            turns = n / 240
            u = [2 * np.pi * q * f / 60 for q in (.13, .19, .29)]
            w = w * float(smooth(0, 40, f) * (1 - smooth(n - 40, n, f)))
        b = (turns * f / n) % 1
        breath = np.sin(np.pi * smooth(0, 1, b / .40) / 2) if b < .40 else 1 - smooth(0, 1, (b - .40) / .60)
        return w * float(breath), [w * float(np.sin(a + i * 2.1) * .7 + np.sin(a * 2 + i) * .3) for i, a in enumerate(u)]

    def _wrap(s, t):
        return t % s.c.n if s.c.loop else t

    def _hip(s, v, sd):
        """腰の回転と、股関節の位置（右は左右を入れ替えた座標）。"""
        b = s.b
        G = ypr(v['tilt'])
        at = b.head['Hips'] + np.array([v['hip'][2], -v['hip'][0], v['hip'][1]])
        if sd == 'R':
            G, at = FLIP @ G @ FLIP, at * (-1, 1, 1)
        return G, at + G @ (b.hip - b.head['Hips'])

    def _spine(s, v):
        """骨ごとの回転と、胸の骨の動き（元の位置 → 動いた位置）。"""
        b = s.b
        R = {'Hips': ypr(v['tilt'])}
        for n, w in SPINE:
            R[n] = ypr(np.asarray(v['spine']) * w)
        G, at = np.eye(3), np.zeros(3)
        off = np.array([v['hip'][2], -v['hip'][0], v['hip'][1]])
        pr = None
        for n in ('Hips', 'Spine', 'Chest', 'UpperChest'):
            at = b.head[n] + off if pr is None else at + G @ (b.head[n] - b.head[pr])
            G, pr = G @ R[n], n
        return R, G, at

    def _chest(s, v, sd):
        b = s.b
        _, G, at = s._spine(v)
        if sd == 'R':
            G, at = FLIP @ G @ FLIP, at * (-1, 1, 1)
        return G, lambda p: at + G @ (p - b.head['UpperChest'])

    def pose(s, t):
        """コマ t の (骨 → 親に対する回転, 腰のずれ)。"""
        b, c = s.b, s.c
        t, held = c.cell(t)[1:] if c.cells else (t, {})
        v = s._values(s._wrap(t), c.lag['head'])
        R, G, _ = s._spine(v)
        if s.relative:
            rel = ypr(v['head'])
        else:
            rel = G.T @ ypr(v['look'])
        r = rotvec(rel)
        a = np.linalg.norm(r)
        r = r * min(1.0, np.radians(78) / max(a, 1e-9))
        R['Neck'], R['Head'] = expm(r * .4), expm(r * .6)
        for sd in 'LR':
            fk, ik, on = (q(s._wrap(t)) for q in s.legs[sd])
            g = float(np.clip(on[0], 0, 1))
            H, hip = s._hip(v, sd)
            q = b.leg_fk(fk) if g < 1 else None
            if g > 0:
                o = []
                k = b.leg_ik(H, hip, ik, o)
                if g > .98:
                    s.over.append((t, sd, o[0]))
                q = k if q is None else tuple(mix(x, y, g) for x, y in zip(q, k))
            s._put(R, sd, ('UpperLeg', 'LowerLeg', 'Foot', 'Toes'), q)
            ta = s._wrap(t - c.lag['arm'])
            fk, ik, on = (q(ta) for q in s.arms[sd][:3])
            tw = s._wrap(t - c.lag['arm'] - c.lag['hand'])
            tail = s.arms[sd][0](tw)[4:]
            fk, ik = np.r_[fk[:4], tail], np.r_[ik[:4], tail]
            g = float(np.clip(on[0], 0, 1))
            H, chest = s._chest(v, sd)
            q = b.arm_fk(fk) if g < 1 else None
            if g > 0:
                o = []
                k = b.arm_ik(H, chest, ik, o, s.arms[sd][3])
                q = k if q is None else tuple(mix(x, y, g) for x, y in zip(q, k))
            s._put(R, sd, ('Shoulder', 'UpperArm', 'LowerArm', 'Hand'), q)
            A, B, w = s._hand_at(sd, ta)
            for n in set(A) | set(B):
                m = mix(A.get(n, np.eye(3)), B.get(n, np.eye(3)), w)
                R[f'{n}.{sd}'] = m if sd == 'L' else FLIP @ m @ FLIP
        h = v['hip']
        up = h[1]
        squash = held.get('squash') if c.ground else None
        if squash:                                                               # 体の真ん中を中心につぶすので、床が動かないように腰をずらしておく
            up += MIDDLE - MIDDLE / squash[1]
        return R, np.array([h[2], -h[0], up])

    def _put(s, R, sd, names, q):
        for n, m in zip(names, q):
            R[f'{n}.{sd}'] = m if sd == 'L' else FLIP @ m @ FLIP

    def _hand_at(s, sd, t):
        """手の形: キーの間を、なめらかに移る（(前の形, 次の形, 割合)）。"""
        k = s.hand[sd]
        i = max([j for j, q in enumerate(k) if q[0] <= t + 1e-6], default=len(k) - 1 if s.c.loop else 0)
        a = k[i]
        if i + 1 < len(k):
            n = k[i + 1]
        elif s.c.loop:
            n = (k[0][0] + s.c.n, k[0][1])
        else:
            n = (a[0] + 1, a[1])
        t = t + s.c.n if t < a[0] else t
        return s.b.hands[a[1]], s.b.hands[n[1]], float(smooth(0, 1, (t - a[0]) / max(n[0] - a[0], 1e-6)))

    def matrices(s, t):
        """コマ t の、骨ごとの行列（元の位置 → 動いた位置）。補助の骨も入る。"""
        R, off = s.pose(t)
        R.update(s.b.rig.follow(R))
        held = s.c.cell(t)[2] if s.c.cells else {}
        size = held.get('size', {})
        M = {}
        for n, (pr, h, _, _) in s.b.B.items():
            a = np.eye(4)
            a[:3, :3] = R.get(n, np.eye(3)) @ s.b.stretch(n, *size[n]) if n in size else R.get(n, np.eye(3))
            h = np.asarray(h, float)
            a[:3, 3] = h - a[:3, :3] @ h + (off if pr is None else 0)
            M[n] = (M[pr] if pr else np.eye(4)) @ a
        squash = held.get('squash')
        if squash:                                                               # 画面の中で、体の真ん中を中心につぶす（Unity の _pose.localScale）
            import film
            V = film.view(np.eye(3), s.c.turn).T
            S, mid = np.linalg.inv(V) @ np.diag((*squash, 1.0)) @ V, np.array([0, 0, MIDDLE])
            Q = np.eye(4)
            Q[:3, :3], Q[:3, 3] = S, mid - S @ mid
            M = {n: Q @ m for n, m in M.items()}
        return M


def _unwrap(keys):
    """角度の線が ±180 度をまたいで一周しないように、前のキーに近いほうへ直す（腕の、関節から読んだ値だけに要る）。"""
    out = []
    for f, v in keys:
        v = np.array(v, float)
        if out:
            for i in (0, 3):
                v[i] = out[-1][1][i] + (v[i] - out[-1][1][i] + 180) % 360 - 180
        out.append((f, v))
    return out


# ---------------------------------------------------------------- 絵

def strip(kit, body, clips, out, turn=None, every=None, wide=False, span=None):
    import cv2
    import film
    cloud = film.Cloud.load(kit)
    d = kit.out(out)
    size, ppm, mid = ((420, 400), 150, (0, .78)) if wide else ((290, 330), 165, (.02, .80))
    for c in clips:
        p = Player(body, c)
        n = c.frames
        under = _smears(kit, body, c, size, ppm, mid) if c.cells else {}
        step = every or max(1, int(np.ceil(n / 14)))
        at = sorted(set(range(0, n, step)) | {int(round(m)) for m in c.marks.values() if m < n} | ({n - 1} if not c.loop else set()))
        if c.cells:                                                              # コマ打ち: 絵を 1 枚ずつ。数字は「始まりのコマ×見せる長さ」
            at = [k[0] for k in c.drawings]
            held = dict(zip(at, np.diff(at + [c.n])))
        if span:
            at = [t for t in range(span[0], min(span[1], n - 1) + 1, every or 1)]
        ims = []
        for t in at:
            im = film.picture(cloud, p.matrices(t), c.turn if turn is None else turn, size, ppm, mid, back=under.get(t))
            y = int(size[1] / 2 + mid[1] * ppm)
            cv2.line(im, (0, y), (size[0], y), (110, 120, 118), 1)
            x = int(size[0] / 2 - mid[0] * ppm)
            cv2.line(im, (x, y - 4), (x, y + 6), (60, 60, 200), 1)
            film.text(im, (f'{t:g} x{held[t]:g}' if c.cells and t in held else f'{t}') + ''.join(f' {k}' for k, m in c.marks.items() if int(round(m)) == t), (6, 16))
            ims.append(im)
        im = film.rows(ims, 7 if not wide else 5)
        cv2.imwrite(os.path.join(d, c.name + '.png'), im)
        print('並べた', c.name, im.shape[1], 'x', im.shape[0])


def _smears(kit, body, clip, size, ppm, mid, up=2):
    """コマ打ちの動きのオバケの絵（絵の始まりのコマ → 画像）。ゲームの中の描く処理（SmearShape）を、shape_lab で動かして描く。"""
    import subprocess
    if not any(p.get('sweep') for _, _, p in clip.drawings):
        return {}
    lab = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'video', 'shape_lab')
    work = os.path.join(kit.work, 'shape_lab')
    os.makedirs(work, exist_ok=True)
    path, raw = os.path.join(work, 'joints.json'), os.path.join(work, 'smear.rgb')
    joints(body, clip, path, (*mid, size[1] / ppm))
    built = subprocess.run(['dotnet', 'build', os.path.join(lab, 'shape_lab.csproj'), '-c', 'Release', '-v', 'q', '--nologo', '-o', os.path.join(work, 'bin'),
                            f'-p:BaseIntermediateOutputPath={os.path.join(work, "obj")}/'], capture_output=True, text=True)
    if built.returncode:
        raise SystemExit('\n'.join(sorted({q for q in built.stdout.split('\n') if 'error' in q})[:20]))
    n, W, H = len(clip.drawings), size[0] * up, size[1] * up
    fonts = os.path.join(lab, '..', '..', '..', 'Assets', '_Project', 'Resources')
    subprocess.run(['dotnet', os.path.join(work, 'bin', 'shape_lab.dll'), 'smear', '0', str(n / 60), '60', str(W), str(H), fonts, raw],
                   check=True, capture_output=True, env={**os.environ, 'SHAPE_LAB_SMEAR': path})
    im = np.fromfile(raw, np.uint8).reshape(n, H, W, 3)[..., ::-1].copy()
    ground = np.array([148, 115, 92])                                            # shape_lab の何も描いていない所の色（BGR）
    import film
    im[(np.abs(im.astype(int) - ground).max(-1) <= 1)] = film.BACK
    return {k[0]: q for k, q in zip(clip.drawings, im)}


# ---------------------------------------------------------------- 確認

def check(body, clips, cloud=None):
    """数で分かる誤り: 届かない足、関節の曲げすぎ、コマの間の飛び、床へのめり込み、接地した足の滑り。"""
    bad = 0
    for c in clips:
        p = Player(body, c)
        n = c.frames
        P = [p.pose(t) for t in range(n)]
        note = []
        over = max((o for _, _, o in p.over), default=0)
        if over > .012:
            t, sd, o = max(p.over, key=lambda q: q[2])
            note.append(f'{sd} の足が {o * 1000:.0f} mm 届かない（コマ {t}）')
        for sd in 'LR':
            for t, (R, _) in enumerate(P):
                S = FLIP if sd == 'R' else np.eye(3)
                k = np.degrees(np.arctan2(*(S @ R[f'LowerLeg.{sd}'] @ S)[[2, 1], [1, 1]]))
                e = twist_about(S @ R[f'LowerArm.{sd}'] @ S, body.e0)
                if k < -3 or k > 158:
                    note.append(f'{sd} のひざ {k:.0f} 度（コマ {t}）')
                    break
                if e < -8 or e > 152:
                    note.append(f'{sd} のひじ {e:.0f} 度（コマ {t}）')
                    break
        jump = []
        for t in range(n if c.loop else n - 1):
            A, B = P[t][0], P[(t + 1) % n][0]
            for q in ('Hips', 'UpperChest', 'Head', 'UpperArm.L', 'UpperArm.R', 'LowerArm.L', 'LowerArm.R', 'UpperLeg.L', 'UpperLeg.R', 'LowerLeg.L', 'LowerLeg.R'):
                jump.append((np.degrees(np.linalg.norm(rotvec(A[q].T @ B[q]))), q, t))
        a, q, t = max(jump)
        if not c.cells and a > (130 if c.param else 115 if 'a' in c.marks or c.name in FAST else 70):        # param のコマは時間ではなく向き（22.5 度ごと）
            note.append(f'{q} が 1 コマで {a:.0f} 度回る（コマ {t}）')
        if cloud is not None and c.ground:
            low = (0.0, 0, 0)
            for t in range(0, n, max(1, n // 16)):
                z = cloud.place(p.matrices(t))[0][:, 2]
                low = min(low, (float(z.min()), t, int(z.argmin())))
            if low[0] < -.012:
                note.append(f'{cloud.bones[int(np.argmax(cloud.W[low[2]]))]} が床へ {-low[0] * 1000:.0f} mm めり込む（コマ {low[1]}）')
        if cloud is not None and c.wall:
            owner = np.argmax(cloud.W, 1)
            for t in range(0, n, max(1, n // 8)):
                x = cloud.place(p.matrices(t))[0] @ _outward(c.turn) + c.wall                  # 壁の面から離れた長さ（負 = 入っている）
                i = int(np.argmin(x))
                if x[i] < -.015:
                    note.append(f'{cloud.bones[owner[i]]} が壁へ {-x[i] * 1000:.0f} mm めり込む（コマ {t}）')
                    break
                far = [q for q, m in _limbs(cloud, owner).items() if q in ('Hand.R', 'Foot.R') and x[m].min() > .03]
                if far:
                    note.append(f'{"・".join(far)} が壁から離れている（コマ {t}）')
                    break
        bad += len(note)
        print(f'{c.name:14s} {n:4d} コマ  いちばん速い関節 {a:4.0f} 度/コマ（{q} {t}）' + ('' if not note else '\n    ⚠ ' + '\n    ⚠ '.join(note)))
    return bad


def _outward(turn):
    """試合の画面の、体の前の向き（壁から離れる向き）。turn は、体をカメラの側へ向けた角度。"""
    a = np.radians(turn)
    return np.array([np.sin(a), -np.cos(a), 0])


def _limbs(cloud, owner):
    """手（指まで）と足（つま先まで）の点。"""
    end = dict(Hand=('Hand', 'Proximal', 'Intermediate', 'Distal'), Foot=('Foot', 'Toes'))
    return {f'{k}.{sd}': np.isin(owner, [i for i, b in enumerate(cloud.bones) if b.endswith('.' + sd) and any(q in b for q in v)]) for k, v in end.items() for sd in 'LR'}


def palm(body, clip, cloud, frame=0, sd='R'):
    """手のひらを壁（clip.wall）に付ける腕を探して、reach(…) の値を書く。手のひらは壁を向き、指は上を向き、手のいちばん奥の点が壁の面に乗る。

    手首の位置だけを決めると、手のひらが横や下を向いたまま、指が壁の中へ入る。位置と向きは一緒に解く。
    """
    from scipy.optimize import minimize
    pose = {}
    for f, parts in clip.keys:
        if f <= frame:
            pose.update(parts)
    out = _outward(clip.turn)
    hand = np.where(_limbs(cloud, np.argmax(cloud.W, 1))['Hand.' + sd])[0]
    h, i, m, l, tip = (body.head[b + '.' + sd] for b in ('Hand', 'IndexProximal', 'MiddleProximal', 'LittleProximal', 'MiddleDistal'))
    along = unit(m - h)
    face = unit(np.cross(i - h, l - h))
    face = face * np.sign(((tip - h) - along * np.linalg.norm(tip - h)) @ face)      # 休んだ手は、手のひらの側へ少し曲がっている
    low, high = np.array([[-.55, .7, .05, -120, -85, -75, -25], [.1, 1.5, .5, 120, 85, 75, 25]])
    first = np.array([.12 - clip.wall, 1.16, .22])                               # 肩の高さ・体の少し外。ここからあまり離れない答えを選ぶ

    def cost(v, tell=False):
        w = np.clip(v, low, high)
        p = Player(body, Clip('palm', 2, [K(0, **{**pose, sd + 'A': reach(*w)})], turn=clip.turn))
        M = p.matrices(0)
        R = M['Hand.' + sd][:3, :3]
        near = float((cloud.place(M)[0][hand] @ out).min()) + clip.wall
        over = max((o for _, _, o in p.over), default=0)
        if tell:
            return near, R @ face @ out, (R @ along)[2], over
        return (1 + R @ face @ out) + (1 - (R @ along)[2]) * .5 + (near / .02) ** 2 * .3 + over * 50 + ((v - w) ** 2).sum() * .01 + (w[4] / 90) ** 2 * .04 + (w[6] / 25) ** 2 * .02 + ((w[:3] - first) ** 2).sum() * 4

    step = np.array([.05, .05, .05, 25, 30, 25, 8])
    best = None
    for twist in (30, 60):
        v = np.array([*first, 30, twist, 0, 0])
        r = minimize(cost, v, method='Nelder-Mead', options=dict(maxiter=260, xatol=1e-3, fatol=1e-5, initial_simplex=np.vstack([v, v + np.diag(step)])))
        best = r if best is None or r.fun < best.fun else best
    v = np.clip(best.x, low, high)
    near, turned, up, over = cost(v, True)
    print('%sA=reach(%.3f, %.3f, %.3f, %.0f, twist=%.0f, wrist=%.0f, dev=%.0f)' % (sd, *v))
    print(f'手のひらと壁の向きのずれ {np.degrees(np.arccos(np.clip(-turned, -1, 1))):.0f} 度・指と真上のずれ {np.degrees(np.arccos(np.clip(up, -1, 1))):.0f} 度・壁までのすき間 {near * 1000:.0f} mm・届かない長さ {over * 1000:.0f} mm')


# ---------------------------------------------------------------- 書き出し

def unity_q(m):
    """この道具の軸（x 左・y 後ろ・z 上）の回転 → Unity の軸（−x・z・−y）の四元数。"""
    x, y, z, w = quat(m)
    return np.array([x, -z, y, w])


def export(kit, body, module, path):
    """Unity（HumanoidMotion）が読むファイルを書く。骨ごとに、動かない・ずっと同じ・コマごと、の 3 通りで持つ。"""
    clips = module.CLIPS
    o = bytearray(b'AMOT')
    s = lambda t: struct.pack('<B', len(t.encode())) + t.encode()
    names = body.moving
    o += struct.pack('<HH', 4, len(names))
    for n in names:
        o += s(n)
    o += struct.pack('<fff', *(body.head['Hips'] * (-1, 1, 1))[[0, 2, 1]] * (1, 1, -1))
    faces = module.FACES
    o += struct.pack('<H', len(faces))
    for k, f in faces.items():
        o += s(k) + struct.pack('<B', len(f))
        for q, w in f.items():
            o += s(q) + struct.pack('<f', w)
    o += struct.pack('<H', len(clips))
    for c in clips:
        p = Player(body, c)
        n = c.frames
        P = [p.pose(t) for t in ([k[0] for k in c.drawings] if c.cells else range(0, n, c.step))]
        o += s(c.name) + struct.pack('<HBBffff', len(P), c.step, 1 if c.loop else 0, c.turn, c.speed, *(c.param or (0, 0)))
        o += struct.pack('<H', c.n if c.cells else 0) + (_cells(c, names, s) if c.cells else b'')
        o += struct.pack('<B', len(c.marks))
        for k, m in c.marks.items():
            o += s(k) + struct.pack('<f', m)
        o += struct.pack('<B', len(c.face))
        for t, k in c.face:
            if k not in faces:
                raise ValueError(f'{c.name}: 表情 {k} がない')
            o += struct.pack('<f', t) + s(k)
        for _, off in P:
            o += struct.pack('<fff', -off[0], off[2], -off[1])
        for b in names:
            q = np.array([unity_q(R.get(b, np.eye(3))) for R, _ in P])
            for i in range(1, len(P)):
                if q[i] @ q[i - 1] < 0:
                    q[i] = -q[i]
            v = np.round(q * 32767).astype('<i2')
            if np.abs(q - [0, 0, 0, 1]).max() < 1e-4:
                o += b'\0'
            elif np.abs(q - q[0]).max() < 1e-4:
                o += b'\1' + v[0].tobytes()
            else:
                o += b'\2' + v.tobytes()
    with open(path, 'wb') as f:
        f.write(o)
    print(f'書いた {os.path.relpath(path)}  動き {len(clips)}、{sum(c.frames for c in clips)} コマ（持つのは {sum((c.frames + c.step - 1) // c.step for c in clips)} コマ）、{len(o) // 1024} KB')


def _cells(c, names, text):
    """コマ打ちの動きの、絵ごとの始まりのコマ・体のつぶし・骨の大きさ・オバケ。"""
    o = bytearray()
    for f, _, p in c.drawings:
        size, sweeps = p.get('size', {}), p.get('sweep', [])
        o += struct.pack('<fffBB', f, *p.get('squash', (1, 1)), len(size), len(sweeps))
        for b, (along, thick) in size.items():
            o += struct.pack('<Bff', names.index(b), along, thick)
        for w in sweeps:
            o += struct.pack('<BBffffB', ('L', 'R', 'LA', 'RA').index(w['limb']), SWEEPS.index(w['kind']), w['degrees'], w['gone'], w['reach'], w['flat'], w['seed'])
    return bytes(o)


def joints(body, clip, out, view=(0, .78, 2.667)):
    """コマ打ちの動きの、絵ごとの手足の関節の位置を、画面の（右, 上）で JSON に書く（オバケの形を Unity なしで試す shape_lab の smear のため）。"""
    import film
    p = Player(body, clip)
    ends = {}
    for sd in 'LR':
        side = np.array([1 if sd == 'L' else -1, 1, 1])
        ends[sd] = [(f'UpperLeg.{sd}', body.head[f'UpperLeg.{sd}']), (f'LowerLeg.{sd}', body.head[f'LowerLeg.{sd}']), (f'Foot.{sd}', body.head[f'Foot.{sd}']),
                    (f'Toes.{sd}', (body.sole + [0, -.075, .02]) * side), (f'Foot.{sd}', (body.sole + [0, .155, .02]) * side)]
        ends[sd + 'A'] = [(f'UpperArm.{sd}', body.head[f'UpperArm.{sd}']), (f'LowerArm.{sd}', body.head[f'LowerArm.{sd}']), (f'Hand.{sd}', body.head[f'Hand.{sd}']),
                          (f'Hand.{sd}', body.head[f'MiddleDistal.{sd}']), (f'Hand.{sd}', body.head[f'ThumbProximal.{sd}'])]
    cells = []
    for (f, _, parts), after in zip(clip.drawings, [k[0] for k in clip.drawings[1:]] + [clip.n]):
        M = p.matrices(f)
        at = {k: [[round(float(x), 4) for x in film.view((M[b] @ np.r_[q, 1])[None, :3], clip.turn)[0]] for b, q in v] for k, v in ends.items()}
        cells.append(dict(at=f, hold=after - f, limbs=at, sweep=parts.get('sweep', [])))
    with open(out, 'w') as f:
        json.dump(dict(name=clip.name, view=view, cells=cells), f)


def samples(body, module, path):
    """Blender のアクション（actions.py）のために、骨の元の向きから見た回転（w, x, y, z）と腰のずれを、コマごとに書く。"""
    rest = {b: np.asarray(body.rig.rest(b), float)[:3, :3] for b in body.moving}
    clips, o = [], {}
    for i, c in enumerate(module.CLIPS):
        p = Player(body, c)
        n = c.frames + (1 if c.loop else 0)                                      # 繰り返す動きは、つなぎ目のコマまで
        P = [p.pose(t) for t in range(n)]
        names, Q = [], []
        for b in body.moving:
            q = np.array([quat(rest[b].T @ R.get(b, np.eye(3)) @ rest[b]) for R, _ in P])[:, [3, 0, 1, 2]]
            for k in range(1, n):
                if q[k] @ q[k - 1] < 0:
                    q[k] = -q[k]
            if np.abs(q - [1, 0, 0, 0]).max() > 1e-4:
                names.append(b)
                Q.append(q)
        o[f'q{i}'], o[f'h{i}'] = np.array(Q, np.float32), np.array([rest['Hips'].T @ off for _, off in P], np.float32)
        clips.append(dict(name=c.name, frames=n, loop=bool(c.loop), marks={k: float(v) for k, v in c.marks.items()}, bones=names))
    np.savez_compressed(path, clips=json.dumps(clips), **o)


def load(kit):
    """キャラクターのフォルダの骨と動きを読む。"""
    sys.path.insert(0, kit.dir)
    here = os.getcwd()
    os.chdir(kit.dir)
    import rig
    import motions
    os.chdir(here)
    return Body(rig), motions


def main(kit, a):
    p = argparse.ArgumentParser(prog='motion')
    p.add_argument('what', choices=('strip', 'check', 'palm', 'joints', 'export', 'blend'))
    p.add_argument('names', nargs='*')
    p.add_argument('--turn', type=float)
    p.add_argument('--every', type=int)
    p.add_argument('--wide', action='store_true')
    p.add_argument('--span', help='始めのコマ,終わりのコマ（1 コマずつ並べる）')
    a = p.parse_args(a)
    if a.what == 'blend':
        import kit as K
        return K.actions(kit)
    body, motions = load(kit)
    if a.what == 'palm':
        import film
        return palm(body, next(c for c in motions.CLIPS if c.name == a.names[0]), film.Cloud.load(kit), int(a.names[1]) if len(a.names) > 1 else 0)
    if a.what == 'joints':
        return joints(body, next(c for c in motions.CLIPS if c.name == a.names[1]), a.names[0])
    out = a.names.pop(0) if a.what == 'strip' else None
    clips = [c for c in motions.CLIPS if not a.names or any(c.name == n or (n.endswith('*') and c.name.startswith(n[:-1])) for n in a.names)]
    if not clips:
        raise SystemExit('その名前の動きはない: ' + ' '.join(a.names))
    if a.what == 'strip':
        strip(kit, body, clips, out, a.turn, a.every, a.wide, a.span and [int(q) for q in a.span.split(',')])
    elif a.what == 'check':
        import film
        return check(body, clips, film.Cloud.load(kit))
    else:
        uni = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', kit.c['unity'])
        export(kit, body, motions, os.path.normpath(os.path.join(uni, kit.c['name'] + 'Motion.bytes')))
    return 0
