"""STORM RUNNER の動き（docs/26 の 8 章）。書き方は tools/characters/kit/motion.py の頭にある。

元陸上部の短距離選手らしく、走りは短距離走、空中はハードルと走り幅跳び、蹴りは脚の長さで見せる。右を向いて書く（左向きは試合で左右を入れ替える）。
手前に見えるのは右の手足、奥が左の手足。
"""
from math import cos, pi, radians, sin

from motion import Clip, K, aim, arm, foot, grip, leg, mirrored, reach, sweep

# 表情の組み合わせ（形の名前は rig.py の FACES と同じ）。
FACES = {
    'plain': {},
    'smile': dict(Mouth_Smile=1),
    'focus': dict(BrowAngry=.55, EyeAngry=.35),
    'shout': dict(BrowAngry=1, EyeAngry=.7, Mouth_A=.85),
    'grit': dict(BrowAngry=.9, EyeAngry=.6, Mouth_I=.8),
    'breath': dict(BrowAngry=.3, Mouth_O=.45),
    'happy': dict(EyeJoy_L=1, EyeJoy_R=1, Mouth_Joy=1, BrowUp=.5),
    'rest': dict(EyeRelax=1, Mouth_Relax=1, BrowUp=.25),
    'pain': dict(EyeJoy_L=.0, Blink_L=.85, Blink_R=.85, BrowSad=.8, Mouth_I=.7),
    'shock': dict(EyeWide_L=1, EyeWide_R=1, IrisSmall=.8, BrowUp=1, Mouth_Surprise=1),
    'worry': dict(EyeSad=.7, BrowSad=1, Mouth_O=.5),
    'calm': dict(Blink_L=1, Blink_R=1, Mouth_Smile=.5),
    'bright': dict(Mouth_Joy=.75, BrowUp=.45),
    'wink': dict(EyeJoy_L=1, Mouth_Joy=.9, BrowUp=.5),
}

# ---- 何度も使う姿勢
# 力を抜いて立つ。片足を少し後ろへ引き、ひじは軽く曲げて、いつでも動ける
STAND = dict(hip=(-.014, -.021, 0), tilt=(2, -1, 0), spine=(2, -9, 0), look=(1, -12, 0), L=foot(.075, 0, 0, .012, 2, 5), R=foot(-.095, 0, 0, .02, 14, 7),
             LA=arm(1, 25, 12, 14), RA=arm(-9, 27, 13, 14), LH='relax', RH='relax')
# 技の後などに戻る構え（ひじを曲げた、走り出せる姿勢）
READY = dict(tilt=(5, 0, 0), spine=(7, -10, 0), look=(1, -10, 0), hip=(0, -.050, 0),
             L=foot(.13, 0, 0, .01, 0, 6), R=foot(-.16, 0, 9, .02, 16, 8), LA=arm(30, 88, 14, 26), RA=arm(-14, 80, 20, 20), LH='run', RH='run')
# 空中（上がりきった所・落ち始め）。空中の技は、ここへ戻る
AIR_TOP = dict(tilt=(8, 0, 0), spine=(6, -12, 0), hip=(0, .0, 0), L=leg(78, 108, 20), R=leg(30, 92, 30), LA=arm(12, 44, 44), RA=arm(152, 24, 40), LH='claw', RH='claw')
AIR_FALL = dict(tilt=(6, 0, 0), spine=(4, -12, 0), hip=(0, .0, 0), L=leg(60, 88, 16), R=leg(16, 84, 30), LA=arm(52, 36, 56), RA=arm(146, 24, 50), LH='claw', RH='claw')

# STORM DASH の走りの 1 枚目（走り出しと向き直りの、行き先）
DASH_STEP = dict(hip=(.02, -.110, 0), tilt=(36, 0, 0), spine=(14, -2, 0), look=(5, -4, 0), L=foot(.36, 0, 10, -.06, -8, 2), R=leg(16, 142, 36, 3, 5),
                 LA=arm(-34, 74, 14, 12), RA=arm(10, 96, 12, 18), LH='blade', RH='blade')


def but(base, **kw):
    """元の姿勢の一部だけを変える。"""
    d = dict(base)
    d.update(kw)
    return d


def planted(turn, side, f=0, u=0, pitch=0, s=0, yaw=6, splay=4):
    """腰の軸のまわりに turn 度（左へが正）向きを変えて立った、片足の置き方。値は foot と同じ。"""
    k = 1 if side == 'L' else -1
    x, y = k * (.113 + s), .072 + f                                             # 足の指の付け根の、腰から見た（左, 前）
    q = radians(turn)
    return foot(-x * sin(q) + y * cos(q) - .072, u, pitch, k * (x * cos(q) + y * sin(q)) - .113, yaw + k * turn, splay)


def LUNGE(t):
    """左足を前へ出して、ひざに両手を置き、2 回沈む。t は始まりのコマ、終わりは t + 290。"""
    return [
        K(t + 26, hip=(-.02, -.040, 0), tilt=(5, 0, 0), spine=(5, -4, 0), look=(8, -4, 0), L=foot(.16, .055, 4, .004, 2, 5), R=foot(-.12, 0, 0, .004, 8, 5), LA=arm(16, 34, 14, 10), RA=arm(0, 34, 16, 10), LH='relax', RH='relax'),
        K(t + 52, hip=(.02, -.090, 0), tilt=(9, 0, 0), spine=(8, -2, 0), look=(10, -4, 0), L=foot(.31, 0, 0, .004, 2, 5), R=foot(-.21, 0, 6, .004, 6, 4), LA=reach(.24, .73, .08, 26), RA=reach(.24, .75, .00, 26)),
        K(t + 118, hip=(.085, -.185, 0), tilt=(17, 0, 0), spine=(13, -2, 0), look=(5, -4, 0), R=foot(-.26, 0, 10, .004, 6, 3), LA=reach(.335, .585, .060, 34, wrist=-30), RA=reach(.325, .600, -.030, 34, wrist=-30)),
        K(t + 160, hip=(.055, -.130, 0), tilt=(16, 0, 0), spine=(14, -2, 0), look=(4, -4, 0), R=foot(-.26, 0, 5, .004, 6, 3), LA=reach(.315, .605, .060, 34, wrist=-30), RA=reach(.305, .620, -.030, 34, wrist=-30)),
        K(t + 214, hip=(.100, -.215, 0), tilt=(16, 0, 0), spine=(11, -2, 0), look=(3, -4, 0), R=foot(-.26, 0, 13, .004, 6, 3), LA=reach(.350, .575, .060, 34, wrist=-30), RA=reach(.340, .590, -.030, 34, wrist=-30)),
        K(t + 236, hip=(.096, -.208, 0), tilt=(16, 0, 0), spine=(11, -2, 0), look=(3, -4, 0)),
        K(t + 276, hip=(.01, -.070, 0), tilt=(6, 0, 0), spine=(6, -4, 0), look=(6, -6, 0), L=foot(.27, 0, 0, .004, 2, 5), R=foot(-.19, .020, 20, .004, 7, 4), LA=arm(16, 40, 13, 10), RA=arm(4, 40, 15, 10)),
        K(t + 300, hip=(0, -.040, 0), tilt=(4, 0, 0), spine=(5, -6, 0), look=(4, -8, 0), L=foot(.12, .040, 6, .002, 3, 5), R=foot(-.06, 0, 0, .002, 9, 5)),
    ]


def JOG(t, steps, beat=23):
    """その場の駆け足。t から steps 歩。始めと終わりは、ひざを低く。"""
    o = []
    for i in range(steps):
        big = sin(pi * (i + .5) / steps) ** .6
        up, down = ('L', 'R') if i % 2 == 0 else ('R', 'L')
        side = 1 if up == 'L' else -1
        lift = leg(18 + 34 * big, 42 + 40 * big, 14, 2, 4)
        o.append(K(t + i * beat, hip=(0, -.052, .012 * -side), tilt=(4, 0, 0), spine=(5, -8 + 5 * side, 0), look=(1, -8, 0),
                   **{down: foot(0, 0, 5, .0, 5, 5), up: foot(-.03, .015 + .02 * big, 24, .0, 5, 5), up + 'A': arm(6, 78, 13, 22), down + 'A': arm(6, 78, 13, 22)}))
        o.append(K(t + i * beat + beat * .48, hip=(0, -.030 + .036 * big, .008 * -side), spine=(3, -8 - 7 * side * big, 0),
                   **{down: foot(0, 0, 12 + 16 * big, .0, 5, 5), up: lift, up + 'A': arm(-16 * big, 74, 15, 14), down + 'A': arm(12 + 26 * big, 88, 10, 26)}))
    return o


def SHAKE(t, times, beat=13):
    """立ったまま、両手をぶらぶら振って力を抜き、片足ずつ、つま先を立てて足首を回す。"""
    o = []
    for i in range(times):
        a = 1 if i % 2 == 0 else -1
        turn = 2 * pi * i / times
        o.append(K(t + i * beat, hip=(-.006, -.034, -.014), tilt=(3, 0, -1.5), spine=(5, -8, 1.5 + a * .6), look=(5, -10, 1), L=foot(.09 + .008 * cos(turn), 0, 34 + 8 * sin(turn), .016 + .012 * sin(turn), 4 + 10 * cos(turn), 7),
                   R=foot(-.07, 0, 0, .012, 12, 6), LA=arm(6, 30, 17, 10, 24 * a, 24 * a), RA=arm(-2, 30, 18, 10, -24 * a, -24 * a), LH='relax', RH='relax'))
    return o


GROUND = [
    # 立って待つ: 呼吸（4 秒に 1 回）をしながら、体の重みを後ろの脚から前の脚へゆっくり移す
    Clip('idle', 480, [
        K(0, **STAND),
        K(150, hip=(-.032, -.024, -.012), tilt=(2, 1, -2.0), spine=(3, -11, 2.0), look=(1, -13, 1), LA=arm(3, 27, 11, 15), RA=arm(-11, 26, 14, 13)),
        K(270, hip=(.014, -.022, .014), tilt=(3, -3, 2.0), spine=(2, -7, -2.0), look=(0, -9, -1), LA=arm(-2, 24, 13, 13), RA=arm(-6, 29, 12, 15)),
        K(390, hip=(.010, -.021, .012), tilt=(3, -2, 1.6), spine=(3, -8, -1.6), look=(2, -11, -1), LA=arm(-1, 24, 12, 13), RA=arm(-7, 28, 13, 14)),
    ], loop=True, turn=40, ground=True, life=1, step=4, lag=dict(arm=8, head=5, hand=6), face=[(0, 'smile')]),

    # 長く待っているとき その 1: 伸び。指を組んで両手を上げ、つま先立ちで息を吸いきり、体を横へ倒してから、吐きながら下ろす（8 秒）
    Clip('rest', 480, [
        K(0, **STAND),
        K(48, hip=(-.004, -.030, 0), tilt=(3, 0, 0), spine=(9, -6, 0), look=(12, -8, 0), L=foot(.05, 0, 0, .0, 4, 5), R=foot(-.05, 0, 0, .0, 10, 5),
          LA=reach(.17, .95, .030, 34, twist=20), RA=reach(.17, .945, .030, 34, twist=20), LH='relax', RH='relax'),
        K(96, hip=(.004, -.010, 0), tilt=(1, 0, 0), spine=(1, -6, 0), look=(-2, -8, 0), LA=reach(.33, 1.32, .030, 40, twist=60, wrist=-50), RA=reach(.33, 1.32, .030, 40, twist=60, wrist=-50), LH='grip', RH='grip'),
        K(156, hip=(.006, .018, 0), tilt=(-1, 0, 0), spine=(-7, -5, 0), look=(-13, -8, 0), L=foot(.05, 0, 16, .0, 4, 4), R=foot(-.05, 0, 18, .0, 10, 4),
          LA=reach(.03, 1.735, .034, 50, twist=80, wrist=-62), RA=reach(.03, 1.735, .034, 50, twist=80, wrist=-62)),
        K(214, hip=(.004, .034, 0), tilt=(-2, 0, 0), spine=(-10, -5, 0), look=(-17, -8, 0), L=foot(.05, 0, 25, .0, 4, 4), R=foot(-.05, 0, 27, .0, 10, 4),
          LA=reach(-.005, 1.765, .034, 50, twist=80, wrist=-64), RA=reach(-.005, 1.765, .034, 50, twist=80, wrist=-64)),
        K(272, hip=(.002, -.014, -.030), tilt=(0, 0, 3), spine=(-3, -5, 15), look=(-6, -8, 12), L=foot(.05, 0, 2, .0, 4, 5), R=foot(-.05, 0, 4, .0, 10, 5),
          LA=reach(.02, 1.655, .265, 50, twist=80, wrist=-60), RA=reach(.02, 1.700, -.195, 50, twist=80, wrist=-60)),
        K(306, hip=(.002, -.014, -.030), tilt=(0, 0, 3), spine=(-3, -5, 16), look=(-6, -8, 13),
          LA=reach(.02, 1.650, .275, 50, twist=80, wrist=-60), RA=reach(.02, 1.697, -.205, 50, twist=80, wrist=-60)),
        K(352, hip=(0, -.012, 0), tilt=(1, 0, 0), spine=(-3, -5, 0), look=(-4, -8, 0), L=foot(.05, 0, 0, .0, 4, 5), R=foot(-.05, 0, 0, .0, 10, 5),
          LA=reach(.06, 1.700, .10, 60, twist=40), RA=reach(.06, 1.700, .10, 60, twist=40), LH='open', RH='open'),
        K(410, hip=(-.002, -.022, 0), tilt=(2, 0, 0), spine=(3, -7, 0), look=(3, -10, 0), L=foot(.07, 0, 0, .0, 3, 5), R=foot(-.08, 0, 0, .01, 12, 6),
          LA=reach(.03, 1.02, .46, 60), RA=reach(.01, 1.02, .46, 60), LH='relax', RH='relax'),
        K(444, hip=(-.008, -.022, 0), tilt=(3, -1, 0), spine=(6, -8, 0), look=(4, -11, 0), L=foot(.075, 0, 0, .012, 2, 5), R=foot(-.09, 0, 0, .02, 13, 7),
          LA=arm(0, 18, 12), RA=arm(-8, 18, 14)),
        K(480, **STAND),
    ], turn=40, ground=True, life=.7, step=3, lag=dict(head=4, hand=5), face=[(0, 'smile'), (120, 'calm'), (330, 'smile')]),

    # その 2: 片足ずつ前へ出して、ひざに手を置き、ゆっくり 2 回沈む（屈伸とふくらはぎ伸ばし。左 → 右。12 秒）
    Clip('rest2', 720, [
        K(0, **STAND),
        *LUNGE(0),
        K(330, hip=(0, -.030, 0), tilt=(3, 0, 0), spine=(4, -8, 0), look=(2, -10, 0), L=foot(.02, 0, 0, .0, 4, 5), R=foot(-.03, 0, 0, .0, 10, 5), LA=arm(6, 30, 12), RA=arm(-2, 30, 14), LH='relax', RH='relax'),
        *[mirrored(k, 330) for k in LUNGE(0)],
        K(676, hip=(0, -.028, 0), tilt=(3, 0, 0), spine=(4, -8, 0), look=(2, -10, 0), L=foot(.06, 0, 0, .008, 3, 5), R=foot(-.07, 0, 0, .012, 12, 6), LA=arm(6, 34, 13), RA=arm(-4, 34, 14), LH='relax', RH='relax'),
        K(720, **STAND),
    ], turn=40, ground=True, life=.6, step=3, lag=dict(head=4, hand=3), face=[(0, 'smile'), (80, 'plain'), (640, 'smile')]),

    # その 3: その場で軽く駆け足（1 分に 160 歩くらい。だんだんひざを上げて、だんだん緩める）→ 手首と足首をほぐす（9 秒）
    Clip('rest3', 540, [
        K(0, **STAND),
        K(20, hip=(0, -.050, 0), tilt=(4, 0, 0), spine=(5, -8, 0), look=(1, -8, 0), L=foot(.04, 0, 2, .0, 3, 5), R=foot(-.03, 0, 6, .0, 8, 5), LA=arm(8, 74, 14, 22), RA=arm(2, 74, 15, 20), LH='run', RH='run'),
        *JOG(32, 14),
        K(372, hip=(0, -.050, 0), tilt=(4, 0, 0), spine=(6, -8, 0), look=(2, -9, 0), L=foot(.05, 0, 0, .0, 3, 5), R=foot(-.05, 0, 2, .0, 10, 5), LA=arm(14, 60, 14, 18), RA=arm(2, 60, 15, 16), LH='relax', RH='relax'),
        *SHAKE(396, 6),
        K(500, hip=(-.004, -.028, 0), tilt=(3, 0, 0), spine=(4, -8, 0), look=(1, -11, 0), L=foot(.09, 0, 0, .012, 2, 5), R=foot(-.10, 0, 0, .02, 13, 7), LA=arm(2, 22, 13, 8), RA=arm(-7, 22, 14, 8)),
        K(540, **STAND),
    ], turn=40, ground=True, step=2, lag=dict(head=2, hand=2), face=[(0, 'smile'), (32, 'plain'), (360, 'happy'), (450, 'smile')]),

    # 走り（短距離走。0 = 左足が着く、5 = 左足がけり終わる、14 = 右足が着く）
    Clip('run', 28, [
        K(0, hip=(.0, -.045, 0), tilt=(10, 0, 0), spine=(7, 0, 0), look=(2, -4, 0), L=foot(.27, 0, 10, -.055, -8, 2), R=leg(10, 120, 26, 3, 5),
          LA=arm(-14, 80, 12, 12), RA=arm(-6, 90, 12, 14), LH='run', RH='run'),
        K(2.5, hip=(.0, -.066, 0), tilt=(10, 5, 0), spine=(8, -12, 0), L=foot(-.08, 0, 9, -.055, -8, 2), R=leg(46, 124, 20, 2, 5)),
        K(5, hip=(.0, -.030, 0), tilt=(11, 11, 0), spine=(6, -28, 0), L=foot(-.43, .004, 58, -.055, -8, 2), R=leg(88, 98, 4, 2, 3),
          LA=arm(54, 98, 6, 30), RA=arm(-68, 84, 16, 8)),
        K(9.5, hip=(.0, .016, 0), tilt=(9, 7, 0), spine=(6, -18, 0), L=leg(-14, 80, 36, 3, 5), R=leg(70, 50, 6, 2, 2),
          LA=arm(38, 92, 8, 26), RA=arm(-50, 84, 14, 10)),
    ], loop=True, half=True, turn=18, speed=3.94, ground=True, lag=dict(head=1, hand=1), face=[(0, 'plain')]),

    # 地上技 STORM DASH（深く前へ倒れた全力の走り）
    Clip('dash', 22, [
        K(0, hip=(.02, -.080, 0), tilt=(22, 0, 0), spine=(14, 0, 0), look=(4, -4, 0), L=foot(.30, 0, 14, -.06, -8, 2), R=leg(26, 130, 28, 3, 5),
          LA=arm(-20, 78, 14, 12), RA=arm(-2, 92, 14, 16), LH='blade', RH='blade'),
        K(2.2, hip=(.02, -.100, 0), tilt=(22, 6, 0), spine=(15, -16, 0), L=foot(-.08, 0, 14, -.06, -8, 2), R=leg(70, 128, 18, 2, 5)),
        K(4.2, hip=(.02, -.066, 0), tilt=(23, 13, 0), spine=(13, -34, 0), L=foot(-.47, .004, 64, -.06, -8, 2), R=leg(112, 100, 0, 2, 3),
          LA=arm(78, 96, 4, 30), RA=arm(-78, 70, 18, 6)),
        K(7.8, hip=(.02, -.012, 0), tilt=(21, 9, 0), spine=(13, -24, 0), L=leg(-22, 58, 42, 3, 5), R=leg(98, 50, 2, 2, 2),
          LA=arm(60, 88, 6, 26), RA=arm(-66, 72, 16, 8)),
    ], loop=True, half=True, turn=16, speed=6.3, ground=True, lag=dict(head=.6, hand=.6), face=[(0, 'focus')]),

    # 地上技の走り出し: 沈んで（0）、後ろの脚で強くけり出す（4 = 判定の始まり）。10 で左足が着いて、dash の 0 コマ目へつながる
    Clip('dash0', 10, [
        K(0, hip=(-.03, -.200, 0), tilt=(40, -4, 0), spine=(18, 6, 0), look=(4, -4, 0), L=foot(.17, 0, 14, -.03, -4, 4), R=foot(-.36, 0, 46, -.02, -4, 4),
          LA=arm(-46, 60, 20, 8), RA=arm(62, 70, 14, 24), LH='blade', RH='blade'),
        K(4, hip=(.05, -.122, 0), tilt=(44, -12, 0), spine=(8, 30, 0), look=(6, -4, 0), L=leg(128, 104, 0, 2, 3), R=foot(-.545, .008, 68, -.04, -6, 2),
          LA=arm(-84, 50, 18, 6), RA=arm(98, 78, 6, 28)),
        K(7, hip=(.03, -.050, 0), tilt=(34, -6, 0), spine=(10, 14, 0), look=(5, -4, 0), L=leg(84, 44, 4, 2, 2), R=leg(-24, 62, 42, 3, 5), LA=arm(-60, 62, 18, 8), RA=arm(56, 86, 10, 24)),
        K(10, hip=(.02, -.080, 0), tilt=(22, 0, 0), spine=(14, 0, 0), look=(4, -4, 0), L=foot(.30, 0, 14, -.06, -8, 2), R=leg(26, 130, 28, 3, 5), LA=arm(-20, 78, 14, 12), RA=arm(-2, 92, 14, 16)),
    ], turn=16, marks=dict(a=4, next=0), face=[(0, 'focus')]),

    # 走り出しのアニメ調（docs/26 8.8）: 地面すれすれまで沈み、後ろの脚を伸ばしきって飛び出す（4 で、いちばん大きな一歩）
    Clip('dash0_anime', 10, [
        K(0, mid={1: .3}, hip=(-.10, -.290, 0), tilt=(66, -4, 0), spine=(20, 8, 0), look=(8, -4, 0), L=foot(.15, 0, 24, -.03, -4, 6), R=foot(-.42, 0, 58, -.02, -4, 6),
          LA=arm(-30, 24, 22, 8), RA=arm(44, 30, 14, 24), LH='claw', RH='claw', squash=(1.07, .92)),
        K(2, on=1, hip=(.10, -.130, 0), tilt=(58, -14, 0), spine=(-2, 34, 0), look=(8, -4, 0), L=leg(120, 128, 4, 2, 3), R=foot(-.560, .010, 76, -.04, -6, 2),
          LA=arm(-104, 24, 22, 6), RA=arm(120, 60, 6, 28), LH='blade', RH='blade', squash=(1.10, .93), sweep=[sweep('R', -53, 'rush', 0, 1.0, seed=11)]),
        K(4, on=1, hip=(.16, -.020, 0), tilt=(46, -12, 0), spine=(2, 30, 0), look=(6, -4, 0), L=leg(132, 92, -6, 2, 3), R=leg(-46, 6, 50, 3, 5), LA=arm(-112, 14, 24, 6), RA=arm(112, 74, 4, 28),
          size={'UpperLeg.R': (1.12, .96), 'LowerLeg.R': (1.26, .94), 'Foot.R': (1.18, 1.18)}, squash=(1.07, .95), sweep=[sweep('R', 2, 'rush', .1, 1.35, seed=12)]),
        K(7, on=1.5, hip=(.08, -.040, 0), tilt=(38, -4, 0), spine=(10, 10, 0), look=(5, -4, 0), L=leg(96, 34, 4, 2, 2), R=leg(-10, 96, 44, 3, 5), LA=arm(-50, 66, 18, 8), RA=arm(44, 90, 10, 24),
          sweep=[sweep('R', 60, 'lines', .45, .95, seed=13)]),
        K(10, **DASH_STEP),
    ], turn=16, cells=True, on=1.5, marks=dict(a=4, next=0), face=[(0, 'focus'), (3, 'shout')]),

    # STORM DASH のアニメ調: 絵 8 枚で 1 周。着く・けり切る・飛ぶ・入れ替わるの 4 枚ずつ。脚は、通った角度の絵を重ねる
    Clip('dash_anime', 22, [
        K(0, on=1, **DASH_STEP, squash=(1.04, .95), sweep=[sweep('R', 74, 'lines', .55, .95, seed=14)]),
        K(3, hip=(.06, -.085, 0), tilt=(38, 14, 0), spine=(10, -38, 0), look=(5, -4, 0), L=foot(-.525, .008, 74, -.06, -8, 2), R=leg(126, 112, -4, 2, 3), LA=arm(96, 92, 2, 30), RA=arm(-104, 46, 20, 6), squash=(1.06, .95)),
        K(6, hip=(.06, .0, 0), tilt=(36, 12, 0), spine=(10, -32, 0), look=(5, -4, 0), L=leg(-40, 40, 52, 3, 5), R=leg(116, 58, 0, 2, 2), LA=arm(80, 88, 4, 28), RA=arm(-92, 54, 18, 8),
          size={'LowerLeg.L': (1.10, .97), 'Foot.L': (1.10, 1.10)}, sweep=[sweep('L', 40, 'lines', .35, .92, seed=15)]),
        K(9, hip=(.03, -.020, 0), tilt=(35, 4, 0), spine=(12, -12, 0), look=(5, -4, 0), L=leg(-6, 104, 46, 3, 5), R=leg(78, 18, 2, 2, 2), LA=arm(30, 88, 8, 22), RA=arm(-40, 76, 14, 10),
          sweep=[sweep('L', 66, 'lines', .45, .95, seed=16)]),
    ], loop=True, half=True, turn=16, speed=6.3, cells=True, on=1.5, ground=True, face=[(0, 'focus')]),

    # 逆へ向き直って、すべりながら止まる（新しい向きを前にして書く。体は後ろへすべっている）
    Clip('skid', 12, [
        K(0, hip=(-.04, -.150, 0), tilt=(26, 0, 0), spine=(14, -14, 0), look=(4, -8, 0), L=foot(.32, 0, 0, .0, 0, 10), R=foot(-.40, 0, 26, .03, 24, 12),
          LA=reach(.40, .62, .10, 26), RA=arm(-78, 24, 34), LH='claw', RH='claw'),
        K(5, hip=(-.02, -.215, 0), tilt=(34, 0, 0), spine=(18, -16, 0), look=(4, -8, 0), L=foot(.34, 0, 2, .0, 0, 12), R=foot(-.43, 0, 32, .03, 24, 12),
          LA=reach(.42, .36, .10, 26), RA=arm(-88, 16, 38)),
        K(12, hip=(.03, -.190, 0), tilt=(36, 0, 0), spine=(16, -10, 0), look=(4, -6, 0), L=foot(.32, 0, 8, .0, 0, 10), R=foot(-.46, 0, 44, .02, 16, 8),
          LA=reach(.36, .52, .12, 24), RA=arm(-70, 40, 30)),
    ], turn=26, ground=True, face=[(0, 'grit')]),

    # 向き直りのアニメ調: 腰を落として滑り、いちばん低い絵で止まって、次の一歩へ
    Clip('skid_anime', 12, [
        K(0, hip=(-.08, -.200, 0), tilt=(14, 10, 0), spine=(10, -34, 0), look=(4, -8, 0), L=foot(.40, 0, -4, .0, 0, 10), R=foot(-.36, 0, 30, .03, 24, 12),
          LA=arm(96, 20, 50), RA=arm(-96, 18, 44), LH='claw', RH='claw', squash=(1.05, .95)),
        K(3, mid={2: .08, 3.5: .45}, hip=(-.04, -.300, 0), tilt=(40, 0, 0), spine=(22, -18, 0), look=(2, -8, 0), L=foot(.42, 0, 4, .0, 0, 14), R=foot(-.50, 0, 42, .03, 24, 14),
          LA=reach(.46, .10, .10, 26, wrist=-40), RA=arm(-124, 12, 40), squash=(1.08, .92)),
        K(8, hip=(.02, -.260, 0), tilt=(52, -4, 0), spine=(18, 6, 0), look=(4, -6, 0), L=foot(.30, 0, 18, .0, 0, 8), R=foot(-.52, 0, 56, .02, 12, 8), LA=arm(-40, 40, 26), RA=arm(40, 50, 16, 20)),
        K(12, **DASH_STEP),
    ], turn=22, ground=True, cells=True, on=1.5, face=[(0, 'grit')]),

    # 走りから止まる: 前の足で踏ん張って、上体を起こす
    Clip('stop', 18, [
        K(0, hip=(-.07, -.110, 0), tilt=(-8, 6, 0), spine=(4, -12, 0), look=(2, -8, 0), L=foot(.30, .032, -14, -.03, -4, 4), R=foot(-.15, 0, 30, -.02, 6, 6),
          LA=arm(-24, 56, 26), RA=arm(44, 70, 24, 10), LH='open', RH='open'),
        K(5, hip=(-.03, -.120, 0), tilt=(6, 3, 0), spine=(12, -12, 0), look=(4, -8, 0), L=foot(.30, 0, 0, -.02, -2, 6), R=foot(-.15, 0, 20, .0, 10, 8), LA=arm(10, 66, 28), RA=arm(20, 60, 28)),
        K(18, **READY),
    ], turn=32, ground=True, lag=dict(arm=1.5, head=1, hand=2), face=[(0, 'plain'), (10, 'smile')]),

    # 着地: 足が着き（0）、沈み（3）、起き上がる
    Clip('land', 18, [
        K(0, hip=(0, -.060, 0), tilt=(6, 0, 0), spine=(4, -12, 0), look=(8, -10, 0), L=foot(.12, 0, 6, .02, 0, 10), R=foot(-.13, 0, 16, .03, 14, 12), LA=arm(74, 30, 44), RA=arm(-46, 30, 46), LH='open', RH='open'),
        K(3.5, hip=(-.02, -.250, 0), tilt=(26, 0, 0), spine=(24, -12, 0), look=(8, -10, 0), L=foot(.12, 0, 6, .02, 0, 18), R=foot(-.13, 0, 24, .03, 14, 18), LA=arm(10, 30, 36), RA=arm(-40, 30, 40)),
        K(9, hip=(-.01, -.130, 0), tilt=(14, 0, 0), spine=(14, -11, 0), look=(4, -10, 0), L=foot(.12, 0, 0, .02, 0, 10), R=foot(-.14, 0, 12, .03, 15, 10), LA=arm(14, 66, 26, 10), RA=arm(-18, 60, 28, 10), LH='run', RH='run'),
        K(18, **READY),
    ], turn=36, ground=True, lag=dict(arm=1.5, head=1, hand=2), face=[(0, 'grit'), (9, 'smile')]),

    # ガード: 両腕を体の前に立てて踏ん張る（こぶしはあごの高さ。顔が見える）
    Clip('guard', 24, [
        K(0, hip=(-.01, -.070, 0), tilt=(8, 0, 0), spine=(8, -8, 0), look=(4, -6, 0), L=foot(.15, 0, 0, .01, 0, 8), R=foot(-.20, 0, 12, .02, 16, 10), LA=reach(.24, 1.10, .05, 8), RA=reach(.20, 1.06, .06, 10), LH='fist', RH='fist'),
        K(3, hip=(-.05, -.115, 0), tilt=(6, 0, 0), spine=(10, -4, 0), look=(6, -4, 0), L=foot(.15, 0, 0, .01, 0, 10), R=foot(-.24, 0, 16, .02, 16, 12), LA=reach(.31, 1.20, .02, 6, twist=20), RA=reach(.25, 1.14, .04, 10, twist=20)),
        K(8, hip=(-.04, -.105, 0), spine=(8, -4, 0), LA=reach(.295, 1.19, .02, 6, twist=20), RA=reach(.235, 1.13, .04, 10, twist=20)),
        K(24, hip=(-.04, -.108, 0), spine=(9, -4, 0), LA=reach(.297, 1.185, .02, 6, twist=20), RA=reach(.237, 1.125, .04, 10, twist=20)),
    ], turn=26, ground=True, face=[(0, 'grit')]),

    # はしご（カメラに背を向けて登る。1 周で登る高さが speed）
    Clip('climb', 20, [
        K(0, hip=(.03, -.050, .015), tilt=(4, 6, 4), spine=(2, -8, -6), look=(-14, 0, 0), L=foot(.22, .36, 12, .0, -4, 14), R=foot(.20, -.02, 30, .0, -4, 10),
          LA=reach(.26, 1.10, .17, 50), RA=reach(.27, 1.52, .16, 50), LH='grip', RH='grip'),
        K(5, hip=(.03, -.020, 0), tilt=(4, 0, 0), spine=(2, 0, 0), look=(-16, 0, 0), L=foot(.22, .14, 14, .0, -4, 12), R=foot(.16, .18, 36, .02, -4, 16),
          LA=reach(.18, 1.32, .20, 56), RA=reach(.26, 1.31, .17, 50)),
    ], loop=True, half=True, turn=-78, speed=2.9, face=[(0, 'plain')]),
]

AIR = [
    # 空中の姿勢を、縦の速さで選ぶ（上がる 12 m/s 〜 落ちる 20 m/s）
    Clip('air', 16, [
        K(0, hip=(0, .0, 0), tilt=(4, 10, 0), spine=(-6, -30, 0), look=(-12, -10, 0), L=leg(92, 106, 18, 2, 4), R=leg(-20, 10, 48, 2, 4), LA=arm(-42, 44, 22), RA=arm(158, 26, 12, 10), LH='run', RH='fist'),
        K(3, hip=(0, .0, 0), tilt=(6, 6, 0), spine=(-2, -22, 0), look=(-8, -10, 0), L=leg(88, 110, 20), R=leg(2, 52, 42), LA=arm(-24, 48, 32), RA=arm(156, 24, 24, 6), LH='claw', RH='claw'),
        K(5, look=(-2, -10, 0), **AIR_TOP),
        K(7, look=(2, -10, 0), **AIR_FALL),
        K(11, hip=(0, .0, 0), tilt=(4, 0, 0), spine=(-2, -10, 0), look=(8, -10, 0), L=leg(40, 58, 20), R=leg(-8, 52, 34), LA=arm(84, 30, 64), RA=arm(142, 24, 60), LH='open', RH='open'),
        K(16, hip=(0, .0, 0), tilt=(12, 0, 0), spine=(-8, -10, 0), look=(14, -10, 0), L=leg(30, 40, 34), R=leg(-20, 46, 40), LA=arm(126, 30, 46), RA=arm(146, 28, 40), LH='open', RH='open'),
    ], turn=26, param=(12, -20), face=[(0, 'plain')]),

    # 空中ジャンプ: 前へ 1 回転（かかえ込み宙返り）
    Clip('flip', 21, [
        K(0, hip=(0, -.02, 0), tilt=(16, 0, 0), spine=(4, -8, 0), head=(-6, 0, 0), L=leg(74, 100, 20), R=leg(30, 84, 30), LA=arm(150, 20, 20), RA=arm(158, 20, 18), LH='open', RH='open'),
        K(4, hip=(0, .02, 0), tilt=(74, 0, 0), spine=(30, 0, 0), head=(18, 0, 0), L=leg(118, 134, 24), R=leg(108, 136, 26), LA=arm(78, 74, 12, 18), RA=arm(74, 76, 12, 18), LH='claw', RH='claw'),
        K(11, hip=(0, .02, 0), tilt=(226, 0, 0), spine=(36, 0, 0), head=(22, 0, 0), L=leg(122, 138, 24), R=leg(114, 140, 26), LA=arm(70, 84, 10, 18), RA=arm(66, 86, 10, 18)),
        K(16, hip=(0, .0, 0), tilt=(326, 0, 0), spine=(18, -6, 0), head=(4, 0, 0), L=leg(94, 110, 22), R=leg(58, 96, 30), LA=arm(20, 50, 48), RA=arm(70, 50, 40)),
        K(21, head=(-14, 0, 0), **but(AIR_TOP, tilt=(368, 0, 0))),
    ], turn=22, face=[(0, 'smile')]),

    # 壁に張り付く: 背中の側の壁に、手のひらと足の裏を付けて、外を見ながらずり落ちる。
    # 壁の面は、体の中心から当たりの幅の半分（0.4 m）÷ 試合の倍率（1.125）だけ後ろ。手の値は motion palm で探した
    Clip('wall', 48, [
        K(0, hip=(-.05, -.120, 0), tilt=(14, -10, 0), spine=(6, -16, 0), look=(10, -6, 0), L=foot(-.45, .05, 80, .03, 4, 8), R=foot(-.365, .36, 82, .02, 0, 12),
          LA=arm(38, 62, 26, 10), RA=reach(-.248, 1.160, .216, 28, twist=75, dev=-4), LH='claw', RH='open'),
        K(24, hip=(-.05, -.132, 0), tilt=(15, -10, 0), spine=(8, -16, 0), look=(12, -6, 0), LA=arm(34, 66, 28, 10), RA=reach(-.248, 1.152, .216, 28, twist=75, dev=-4)),
    ], loop=True, turn=30, wall=.4 / 1.125, face=[(0, 'focus')]),

    # 壁ジャンプ: 壁を両足でけって、斜め上へ伸びる。奥の腕を行き先へ伸ばし、手前の腕は後ろへ残してから外回りで上げる（前を通すと顔が隠れる）
    Clip('walljump', 16, [
        K(0, hip=(-.08, -.140, 0), tilt=(30, -6, 0), spine=(20, -10, 0), look=(-4, -6, 0), L=foot(-.41, .12, 82, .02, 2, 8), R=foot(-.375, .36, 84, .02, 0, 10), LA=arm(-52, 58, 22), RA=arm(-34, 62, 22), LH='run', RH='run'),
        K(3, hip=(.04, .02, 0), tilt=(44, -4, 0), spine=(-10, -14, 0), look=(-14, -8, 0), L=leg(-6, 12, 46), R=leg(-20, 8, 50), LA=arm(166, 12, 12), RA=arm(-44, 24, 30), LH='blade', RH='blade'),
        K(8, hip=(.02, .0, 0), tilt=(26, 4, 0), spine=(-6, -22, 0), look=(-10, -10, 0), L=leg(74, 96, 22), R=leg(-16, 34, 46), LA=arm(122, 30, 18), RA=arm(-34, 26, 58)),
        K(12, LA=arm(60, 46, 34), RA=arm(60, 36, 96)),
        K(16, look=(-2, -10, 0), **AIR_TOP),
    ], turn=24, face=[(0, 'grit'), (8, 'plain')]),

    # 泳ぐ（平泳ぎ。0 = 伸びて進む）
    Clip('swim', 44, [
        K(0, hip=(0, .0, 0), tilt=(52, 0, 0), spine=(6, -4, 0), look=(-6, -8, 0), L=leg(-10, 18, 44), R=leg(-14, 18, 46), LA=arm(150, 12, 6), RA=arm(154, 12, 6), LH='blade', RH='blade'),
        K(14, hip=(0, .0, 0), tilt=(44, 0, 0), spine=(-2, -4, 0), look=(-10, -8, 0), L=leg(-4, 22, 40), R=leg(-8, 24, 42), LA=arm(96, 34, 68), RA=arm(100, 34, 66)),
        K(23, hip=(0, .02, 0), tilt=(36, 0, 0), spine=(2, -4, 0), look=(-10, -8, 0), L=leg(56, 112, 6, 14), R=leg(50, 112, 8, 14), LA=arm(58, 112, 12, 34), RA=arm(60, 112, 12, 34)),
        K(31, hip=(0, .01, 0), tilt=(46, 0, 0), spine=(8, -4, 0), look=(-4, -8, 0), L=leg(26, 40, 4, 26), R=leg(22, 40, 6, 26), LA=arm(126, 48, 10, 10), RA=arm(130, 48, 10, 10)),
    ], loop=True, turn=20, face=[(0, 'plain'), (12, 'breath'), (28, 'plain')]),

    # おぼれて沈む
    Clip('drown', 48, [
        K(0, hip=(0, .0, 0), tilt=(-8, 0, 0), spine=(-4, -8, 2), look=(-20, -8, 0), L=leg(34, 54, 30), R=leg(4, 40, 38), LA=arm(146, 26, 30), RA=arm(112, 50, 48), LH='claw', RH='claw'),
        K(16, hip=(0, .0, 0), tilt=(-4, 0, 3), spine=(-6, -8, -2), look=(-16, -8, 0), L=leg(12, 40, 36), R=leg(30, 58, 32), LA=arm(116, 48, 46), RA=arm(150, 24, 30)),
        K(32, hip=(0, .0, 0), tilt=(-8, 0, -3), spine=(-2, -8, 0), look=(-20, -8, 0), L=leg(26, 48, 32), R=leg(12, 46, 36), LA=arm(138, 36, 36), RA=arm(128, 40, 40)),
    ], loop=True, turn=30, face=[(0, 'worry')]),
]


def H(theta):
    """ワイヤーの向き（前 0・上 90・後ろ 180 度）→ コマ。"""
    return (theta + 180) / 22.5


WIRE = [
    # つないだワイヤーに引かれる: 握った手に体が引かれて流れる。コマ = ワイヤーの向き
    # 前と上は奥の手（左）、後ろは手前の手（右）で握る。手前の腕が前や上にあると、顔が隠れる。真上では両手で握り替える
    Clip('hang', 16, [
        K(H(-180), tilt=(-64, 0, 0), spine=(-10, -14, 0), look=(-52, -20, 0), L=leg(44, 62, 26), R=leg(10, 40, 36), RA=aim(180, .43, .02), LA=arm(30, 40, 50), LH='claw', RH='grip'),
        K(H(-135), tilt=(-10, 0, 0), spine=(4, -40, 0), look=(10, -40, 0), L=leg(66, 86, 22), R=leg(28, 70, 30), RA=aim(-135, .42, .10), LA=arm(60, 40, 40)),
        K(H(-90), tilt=(46, 0, 0), spine=(24, -10, 0), look=(44, -8, 0), L=leg(54, 84, 26), R=leg(18, 70, 34), RA=aim(-90, .42, .02), LA=arm(-40, 40, 50)),
        K(H(-45), tilt=(74, 0, 0), spine=(14, -12, 0), look=(44, -8, 0), L=leg(34, 64, 30), R=leg(-6, 44, 38), LA=aim(-45, .43, .0), RA=arm(-46, 30, 36), LH='grip', RH='claw'),
        K(H(0), tilt=(62, 0, 0), spine=(4, -26, 0), look=(6, -10, 0), L=leg(26, 52, 32), R=leg(-16, 34, 42), LA=aim(0, .43, .0), RA=arm(-52, 28, 32)),
        K(H(45), tilt=(30, 0, 0), spine=(2, -30, 0), look=(-22, -12, 0), L=leg(44, 70, 28), R=leg(-18, 42, 40), LA=aim(45, .43, .0), RA=arm(-50, 34, 34)),
        K(H(67.5), RA=arm(-38, 42, 38)),
        K(H(90), tilt=(4, 0, 0), spine=(-8, -26, 0), look=(-24, -14, 0), L=leg(56, 82, 24), R=leg(-10, 46, 38), LA=aim(90, .43, -.09), RA=aim(92, .37, -.07), RH='grip'),
        K(H(112.5), tilt=(-12, 0, 0), spine=(-9, -20, 0), look=(-32, -14, 0), L=leg(60, 80, 23), R=leg(2, 44, 36), LA=aim(110, .38, -.10), RA=aim(112, .43, -.05), LH='grip'),
        K(H(135), tilt=(-30, 0, 0), spine=(-8, -14, 0), look=(-40, -16, 0), L=leg(62, 72, 22), R=leg(14, 40, 34), RA=aim(135, .43, .04), LA=arm(24, 44, 50), LH='claw'),
    ], loop=True, turn=24, curve='pchip', param=(-180, 180), face=[(0, 'focus')]),

    # 照準の向きを指す（ワイヤーを撃つ・技の狙い）。上半身だけを、立つ・走る・空中の姿勢に重ねる。コマ = 向き。
    # 前と上は奥の腕（左）、後ろと下は手前の腕（右）で指して、顔を隠さない
    Clip('aim', 16, [
        K(H(-180), tilt=(0, 0, 0), spine=(0, -52, 0), look=(0, -58, 0), RA=aim(180, .42, .06, 60), LA=arm(18, 74, 22, 16), hip=(0, -.05, 0), L=foot(.13, 0, 0, .01, 2, 6), R=foot(-.15, 0, 9, .02, 16, 8), LH='run', RH='open'),
        K(H(-135), spine=(6, -46, 0), look=(20, -52, 0), RA=aim(-135, .42, .10, 40), LA=arm(22, 74, 22, 16)),
        K(H(-90), spine=(14, -14, 0), look=(40, -10, 0), RA=aim(-90, .43, .06, 60), LA=arm(-20, 60, 34)),
        K(H(-45), spine=(12, -18, 0), look=(24, -8, 0), LA=aim(-45, .43, .0, 60), RA=arm(-40, 60, 24), LH='open', RH='run'),
        K(H(0), spine=(4, -24, 0), look=(0, -8, 0), LA=aim(0, .43, .0, 60), RA=arm(-44, 66, 20)),
        K(H(45), spine=(-6, -26, 0), look=(-24, -10, 0), LA=aim(45, .43, .0, 60), RA=arm(-38, 62, 24)),
        K(H(90), spine=(-12, -22, 0), look=(-34, -14, 0), LA=aim(90, .43, .02, 60), RA=arm(-20, 60, 30)),
        K(H(112.5), spine=(-15, -8, 0), look=(-38, -14, 0), LA=aim(112, .42, .04, 60), RA=arm(-10, 62, 32)),
        K(H(135), spine=(-10, -40, 0), look=(-28, -44, 0), RA=aim(135, .43, .08, 60), LA=arm(10, 68, 28), LH='run', RH='open'),
        K(H(157.5), LA=arm(14, 71, 25, 8)),
    ], loop=True, turn=20, curve='pchip', param=(-180, 180), face=[(0, 'focus')]),
]

ATTACK = [
    # 空中・横 GALE SLASH: 2 段蹴り。両ひざを抱えて腰をひねり、右脚を少し斜め上へ伸ばし切る → 腰を返して脚を入れ替え、左脚を少し斜め下へ、もっと遠くまで伸ばし切る。
    # 蹴る間は、反対の脚をしっかりたたみ、上体を蹴りと反対へ大きく倒し、腕を広げて釣り合いを取る（対戦格闘の空中の 2 段蹴りに共通する形。docs/26 の 8 章）
    Clip('gale', 34, [
        K(0, hip=(-.02, .0, 0), tilt=(4, 8, 0), spine=(10, 10, 0), look=(2, -4, 0), R=leg(70, 108, 12), L=leg(40, 92, 24), RA=arm(64, 80, 18, 16), LA=arm(-24, 70, 24), LH='run', RH='run'),
        K(3, hip=(-.07, .03, 0), tilt=(-4, 24, 0), spine=(24, 20, 0), look=(4, -4, 0), R=leg(112, 142, 4), L=leg(62, 124, 28), RA=arm(60, 104, 10, 26), LA=arm(26, 108, 12, 26)),
        K(5, hip=(.12, .04, 0), tilt=(-46, -6, 6), spine=(12, -22, 0), look=(4, -6, 0), R=leg(66, 4, 36, -2, 0), L=leg(44, 130, 34), RA=arm(-58, 24, 46), LA=arm(66, 40, 40, 10), LH='blade', RH='blade'),
        K(8.4, hip=(.14, .05, 0), tilt=(-48, -8, 6), spine=(10, -24, 0), look=(4, -6, 0), R=leg(70, 3, 38, -2, 0), L=leg(46, 132, 34), RA=arm(-66, 20, 50), LA=arm(62, 36, 46, 10)),
        K(11, hip=(.04, .04, 0), tilt=(-18, -30, -4), spine=(24, -4, 0), look=(6, -6, 0), R=leg(76, 116, 24, 4, 2), L=leg(100, 140, 16, 8), RA=arm(20, 92, 20, 20), LA=arm(16, 96, 18, 22), LH='run', RH='run'),
        K(13, hip=(.24, .0, 0), tilt=(-48, -36, -16), spine=(8, 20, 6), look=(8, -4, 0), R=leg(64, 134, 34, 6), L=leg(32, 2, 34, 16, 4), RA=arm(72, 30, 46, 10), LA=arm(-58, 20, 58), LH='blade', RH='blade'),
        K(19, hip=(.26, -.02, 0), tilt=(-50, -38, -16), spine=(6, 20, 6), look=(10, -4, 0), R=leg(62, 136, 34, 6), L=leg(30, 3, 36, 16, 4), RA=arm(68, 26, 50, 10), LA=arm(-64, 16, 62)),
        K(25, hip=(.08, .0, 0), tilt=(-10, -20, -4), spine=(8, -4, 0), look=(6, -8, 0), R=leg(34, 104, 28), L=leg(66, 92, 20), RA=arm(40, 62, 42), LA=arm(-6, 60, 50), LH='claw', RH='claw'),
        K(34, look=(2, -10, 0), **AIR_FALL),
    ], turn=20, marks=dict(a=5, b=19, c=30), face=[(0, 'focus'), (4, 'shout'), (9, 'grit'), (12, 'shout'), (22, 'plain')]),

    # 空中・横のアニメ調（docs/26 8.8）: 同じ 2 段蹴りを、絵 13 枚のコマ打ちで。ためは長く、振りは 1 コマのオバケ、当たる絵は伸ばした脚で止める。
    # 判定の出るコマ（5 と 13）で、いちばん伸びた絵に切り替わる。
    Clip('gale_anime', 28, [
        K(0, hip=(-.06, -.05, 0), tilt=(18, 14, 0), spine=(34, 16, 0), look=(6, -6, 0), R=leg(96, 138, 10), L=leg(86, 130, 24), RA=arm(66, 112, 6, 30), LA=arm(48, 116, 6, 30), LH='fist', RH='fist'),
        K(2, hip=(-.10, .05, 0), tilt=(26, 30, 6), spine=(16, 34, 0), look=(-4, -10, 0), R=leg(-44, 104, 40, 4, 0), L=leg(78, 128, 30), RA=arm(-86, 40, 40), LA=arm(92, 40, 20, 10), LH='open', RH='fist'),
        K(4, hip=(.06, .05, 0), tilt=(-34, 4, 4), spine=(2, -8, 0), look=(4, -6, 0), R=leg(48, 6, 46, -2, 0), L=leg(58, 136, 36), RA=arm(-52, 30, 40), LA=arm(30, 34, 46), LH='blade', RH='blade',
          size={'UpperLeg.R': (1.16, .95), 'LowerLeg.R': (1.26, .92), 'Foot.R': (1.16, 1.16)}, squash=(1.08, .95), sweep=[sweep('R', -112, seed=1)]),
        K(5, hip=(.20, .06, 0), tilt=(-60, -14, 10), spine=(-6, -34, 0), look=(8, -4, 0), R=leg(50, 0, 46, -2, 0), L=leg(64, 146, 42), RA=arm(-112, 12, 40), LA=arm(74, 14, 60), LH='open', RH='open',
          size={'UpperLeg.R': (1.12, .97), 'LowerLeg.R': (1.26, .96), 'Foot.R': (1.36, 1.36)}, squash=(1.05, .97), sweep=[sweep('R', -128, 'lines', .25, seed=1)]),
        K(7, hip=(.19, .05, 0), tilt=(-54, -12, 8), spine=(-2, -30, 0), look=(6, -4, 0), R=leg(46, 3, 42, -2, 0), L=leg(60, 140, 38), RA=arm(-124, 16, 36), LA=arm(86, 18, 54),
          size={'LowerLeg.R': (1.06, 1.0), 'Foot.R': (1.14, 1.14)}, sweep=[sweep('R', -132, 'lines', .75, seed=1)]),
        K(10, hip=(.08, .05, 0), tilt=(-8, -52, -8), spine=(34, -12, 0), look=(8, -6, 0), R=leg(86, 132, 26), L=leg(112, 146, 20), RA=arm(40, 108, 8, 30), LA=arm(30, 110, 8, 30), LH='fist', RH='fist',
          sweep=[sweep('R', 0, 'ghost', .3, seed=2)]),
        K(11, hip=(-.02, .12, 0), tilt=(-40, -16, -6), spine=(26, -20, 0), look=(2, -4, 0), R=leg(34, 126, 34), L=leg(148, 34, 24, 2, 0), RA=arm(-88, 34, 40), LA=arm(70, 60, 24, 12), LH='claw', RH='claw'),
        K(12, hip=(.22, .05, 0), tilt=(-48, -52, -18), spine=(2, 18, 4), look=(12, 0, 0), R=leg(72, 148, 40), L=leg(58, 5, 46, 12, 2), RA=arm(60, 24, 40), LA=arm(-30, 20, 40), LH='blade', RH='blade',
          size={'UpperLeg.L': (1.20, .95), 'LowerLeg.L': (1.32, .92), 'Foot.L': (1.24, 1.24)}, squash=(1.10, .93), sweep=[sweep('L', 118, seed=3)]),
        K(13, hip=(.36, -.03, 0), tilt=(-60, -46, -22), spine=(-6, 26, 6), look=(14, -2, 0), R=leg(70, 150, 44, 8), L=leg(14, 0, 46, 14, 4), RA=arm(136, 10, 34, 10), LA=arm(-82, 10, 30), LH='open', RH='open',
          size={'UpperLeg.L': (1.16, .97), 'LowerLeg.L': (1.32, .96), 'Foot.L': (1.46, 1.46)}, squash=(1.07, .96), sweep=[sweep('L', 138, 'lines', .2, seed=3)]),
        K(15, hip=(.35, -.04, 0), tilt=(-54, -42, -18), spine=(-2, 22, 6), look=(12, -2, 0), R=leg(66, 142, 40, 8), L=leg(15, 3, 42, 14, 4), RA=arm(148, 16, 30, 10), LA=arm(-94, 14, 28),
          size={'LowerLeg.L': (1.08, 1.0), 'Foot.L': (1.18, 1.18)}, sweep=[sweep('L', 142, 'lines', .72, seed=3)]),
        K(19, hip=(.22, -.03, 0), tilt=(-34, -32, -10), spine=(8, 10, 2), look=(8, -6, 0), R=leg(52, 122, 32, 6), L=leg(34, 30, 36, 10), RA=arm(96, 48, 40), LA=arm(-52, 48, 40), LH='claw', RH='claw'),
        K(22, hip=(.10, -.03, 0), tilt=(-6, -18, -4), spine=(16, -4, 0), look=(6, -8, 0), R=leg(36, 104, 28), L=leg(70, 96, 22), RA=arm(48, 66, 40), LA=arm(6, 66, 46)),
        K(25, hip=(.03, .0, 0), tilt=(6, -4, 0), spine=(8, -10, 0), look=(4, -10, 0), R=leg(22, 90, 30), L=leg(64, 92, 18), RA=arm(108, 40, 48), LA=arm(36, 48, 52)),
    ], turn=20, cells=True, marks=dict(a=5, b=19, c=28), face=[(0, 'focus'), (4, 'shout'), (10, 'grit'), (12, 'shout'), (19, 'grit'), (22, 'plain')]),

    # 空中・上: 後ろへ回りながら、脚で頭の上をけり上げる（サマーソルト）
    Clip('rise', 26, [
        K(0, hip=(0, -.02, 0), tilt=(16, 0, 0), spine=(18, -6, 0), head=(-10, 0, 0), L=leg(66, 98, 22), R=leg(56, 104, 20), LA=arm(-40, 34, 24), RA=arm(-46, 34, 24), LH='run', RH='run'),
        K(3, hip=(0, .0, 0), tilt=(4, 0, 0), spine=(4, -8, 0), head=(-14, 0, 0), L=leg(60, 104, 24), R=leg(72, 112, 14), LA=arm(60, 40, 34), RA=arm(66, 40, 34), LH='open', RH='open'),
        K(6, hip=(0, .04, 0), tilt=(-42, 0, 0), spine=(-14, -10, 0), head=(-10, 0, 0), L=leg(30, 100, 30), R=leg(88, 4, 34, -1, 0), LA=arm(150, 24, 30), RA=arm(136, 24, 40)),
        K(8, hip=(0, .05, 0), tilt=(-88, 0, 0), spine=(-14, -10, 0), head=(-10, 0, 0), L=leg(34, 106, 30), R=leg(94, 2, 38, -1, 0), LA=arm(158, 20, 34), RA=arm(142, 20, 44)),
        K(10, hip=(0, .05, 0), tilt=(-138, 0, 0), spine=(-8, -10, 0), head=(-6, 0, 0), L=leg(44, 112, 30), R=leg(92, 6, 38, -1, 0), LA=arm(150, 24, 36), RA=arm(136, 24, 44)),
        K(15, hip=(0, .03, 0), tilt=(-254, 0, 0), spine=(20, -6, 0), head=(12, 0, 0), L=leg(98, 124, 24), R=leg(92, 118, 26), LA=arm(70, 70, 24, 10), RA=arm(66, 70, 24, 10), LH='claw', RH='claw'),
        K(20, hip=(0, .0, 0), tilt=(-332, 0, 0), spine=(14, -10, 0), head=(0, 0, 0), L=leg(78, 100, 22), R=leg(40, 92, 30), LA=arm(20, 54, 48), RA=arm(60, 54, 42)),
        K(26, head=(-8, 0, 0), **but(AIR_FALL, tilt=(-354, 0, 0))),
    ], turn=16, marks=dict(a=6, b=10, c=24), face=[(0, 'focus'), (4, 'shout'), (14, 'plain')]),

    # 空中・上のアニメ調: 縮む → 反って伸びる → 1 コマのオバケ → 真上へ伸ばしきった脚で止まる → 丸まって回る
    Clip('rise_anime', 24, [
        K(0, mid={1: .4}, hip=(0, -.05, 0), tilt=(36, 8, 0), spine=(32, -8, 0), head=(2, 0, 0), L=leg(96, 134, 22), R=leg(74, 138, 26), LA=arm(-70, 30, 28), RA=arm(-82, 26, 28), LH='fist', RH='fist', squash=(1.06, .93)),
        K(2, go=.1, hip=(0, .04, 0), tilt=(-14, -10, 0), spine=(-14, -14, 0), head=(-18, 0, 0), L=leg(66, 112, 34), R=leg(-38, 34, 50, 2, 2), LA=arm(150, 18, 22), RA=arm(164, 14, 26), LH='open', RH='open', squash=(.94, 1.07)),
        K(5, hip=(0, .05, 0), tilt=(-60, 4, 0), spine=(-10, -6, 0), head=(-6, 0, 0), L=leg(58, 138, 38), R=leg(50, 4, 48, -2, 0), LA=arm(110, 24, 52), RA=arm(-40, 30, 46), LH='blade', RH='blade',
          size={'UpperLeg.R': (1.16, .95), 'LowerLeg.R': (1.26, .92), 'Foot.R': (1.20, 1.20)}, squash=(1.06, .96), sweep=[sweep('R', -124, seed=21)]),
        K(6, hip=(0, .08, 0), tilt=(-94, -10, 6), spine=(-16, -20, 0), head=(-14, 0, 0), L=leg(46, 146, 44), R=leg(92, 0, 48, -3, 0), LA=arm(150, 10, 56), RA=arm(-84, 10, 46), LH='open', RH='open',
          size={'UpperLeg.R': (1.14, .97), 'LowerLeg.R': (1.30, .95), 'Foot.R': (1.42, 1.42)}, squash=(.96, 1.06), sweep=[sweep('R', -150, 'lines', .12, seed=21)]),
        K(9, hip=(0, .07, 0), tilt=(-110, -8, 4), spine=(-12, -18, 0), head=(-10, 0, 0), L=leg(52, 140, 40), R=leg(96, 4, 44, -3, 0), LA=arm(162, 16, 50), RA=arm(-96, 16, 42),
          size={'LowerLeg.R': (1.10, 1.0), 'Foot.R': (1.18, 1.18)}, sweep=[sweep('R', -156, 'lines', .6, seed=21)]),
        K(12, hip=(0, .05, 0), tilt=(-196, 0, 0), spine=(30, -4, 0), head=(18, 0, 0), L=leg(112, 142, 24), R=leg(104, 138, 24), LA=arm(62, 104, 6, 20), RA=arm(56, 108, 6, 20), LH='fist', RH='fist', squash=(1.05, .95),
          sweep=[sweep('R', 0, 'ghost', .25, seed=22)]),
        K(15, hip=(0, .03, 0), tilt=(-272, 0, 0), spine=(28, -6, 0), head=(14, 0, 0), L=leg(106, 134, 24), R=leg(92, 128, 28), LA=arm(50, 90, 14, 14), RA=arm(40, 92, 16, 14)),
        K(18, hip=(0, .0, 0), tilt=(-334, 0, 0), spine=(12, -10, 0), head=(-2, 0, 0), L=leg(82, 104, 22), R=leg(26, 78, 34), LA=arm(16, 40, 52), RA=arm(92, 34, 48), LH='claw', RH='claw'),
        K(21, head=(-8, 0, 0), **but(AIR_FALL, tilt=(-356, 0, 0))),
    ], turn=16, cells=True, on=1.5, marks=dict(a=6, b=12, c=24), face=[(0, 'focus'), (5, 'shout'), (12, 'grit'), (18, 'plain')]),

    # 空中・下 DOWNBURST（撃破技）: 浮き上がって体をたたみ（ためは hold で止まる）、斜め下へ一直線にけり落とす
    Clip('burst', 38, [
        K(0, hip=(0, .0, 0), tilt=(6, 0, 0), spine=(10, -10, 0), look=(8, -8, 0), L=leg(78, 104, 20), R=leg(60, 104, 22), LA=arm(60, 60, 34), RA=arm(20, 70, 36), LH='claw', RH='claw'),
        K(5, hip=(-.05, .09, 0), tilt=(20, -14, 0), spine=(26, -22, 0), look=(26, -10, 0), L=leg(112, 132, 24), R=leg(120, 138, 16), LA=arm(84, 72, 20, 14), RA=arm(-70, 72, 32), LH='claw', RH='fist'),
        K(11, hip=(-.07, .12, 0), tilt=(26, -18, 0), spine=(28, -26, 0), look=(30, -10, 0), L=leg(116, 136, 24), R=leg(126, 142, 14), LA=arm(92, 70, 18, 14), RA=arm(-80, 74, 32)),
        K(12.6, hip=(.06, -.05, 0), tilt=(-28, 0, 0), spine=(-8, -14, 0), look=(26, -10, 0), L=leg(84, 128, 26), R=leg(12, 2, 28, -2, 0), LA=arm(168, 22, 24), RA=arm(-52, 24, 44), LH='blade', RH='blade'),
        K(22, hip=(.07, -.05, 0), tilt=(-30, 0, 0), spine=(-8, -14, 0), look=(26, -10, 0), L=leg(86, 130, 26), R=leg(11, 4, 28, -2, 0), LA=arm(174, 18, 24), RA=arm(-60, 20, 44)),
        K(28, hip=(.02, .0, 0), tilt=(-4, 0, 0), spine=(10, -14, 0), look=(16, -10, 0), L=leg(74, 110, 24), R=leg(34, 70, 28), LA=arm(96, 50, 46), RA=arm(10, 50, 54), LH='claw', RH='claw'),
        K(38, look=(4, -10, 0), **AIR_FALL),
    ], turn=22, marks=dict(hold=11, a=12.6, b=22, c=36), face=[(0, 'focus'), (11, 'shout'), (24, 'plain')]),

    # DOWNBURST のアニメ調: 伸び上がって → 小さく丸まり（ためはこの絵で止まる）→ 1 コマで伸ばしきって落ちる
    Clip('burst_anime', 36, [
        K(0, mid={1: .4}, hip=(0, .05, 0), tilt=(-14, 0, 0), spine=(-14, -14, 0), look=(-6, -10, 0), L=leg(40, 62, 44), R=leg(-16, 18, 52), LA=arm(166, 18, 18), RA=arm(150, 18, 28), LH='open', RH='open', squash=(.93, 1.08)),
        K(2, on=1, hip=(-.04, .11, 0), tilt=(20, -14, 0), spine=(22, -22, 0), look=(22, -10, 0), L=leg(104, 122, 30), R=leg(96, 130, 26), LA=arm(110, 84, 10, 20), RA=arm(84, 90, 12, 20), LH='claw', RH='claw'),
        K(4, go=.1, hip=(-.07, .13, 0), tilt=(34, -20, 0), spine=(36, -24, 0), look=(32, -10, 0), L=leg(122, 148, 30), R=leg(134, 152, 20), LA=arm(58, 118, -8, 36), RA=arm(66, 124, -12, 36), LH='fist', RH='fist', squash=(1.07, .92)),
        K(11, hip=(.02, .0, 0), tilt=(-18, 0, 0), spine=(4, -18, 0), look=(30, -10, 0), L=leg(96, 146, 38), R=leg(30, 8, 46, -2, 0), LA=arm(140, 30, 30), RA=arm(-70, 30, 40), LH='blade', RH='blade',
          size={'UpperLeg.R': (1.14, .95), 'LowerLeg.R': (1.24, .92), 'Foot.R': (1.18, 1.18)}, squash=(.95, 1.06), sweep=[sweep('R', 104, seed=23)]),
        K(12, hip=(.10, -.08, 0), tilt=(-36, -8, 6), spine=(-10, -22, 0), look=(30, -8, 0), L=leg(96, 154, 46), R=leg(8, 0, 50, -3, 0), LA=arm(172, 10, 30), RA=arm(-118, 10, 40), LH='open', RH='open',
          size={'UpperLeg.R': (1.14, .97), 'LowerLeg.R': (1.32, .95), 'Foot.R': (1.46, 1.46)}, squash=(.96, 1.07), sweep=[sweep('R', 180, 'rush', 0, 1.25, seed=24), sweep('R', 118, 'lines', .3, seed=23)]),
        K(16, on=1.5, hip=(.09, -.07, 0), tilt=(-34, -6, 5), spine=(-8, -20, 0), look=(30, -8, 0), L=leg(92, 148, 42), R=leg(8, 2, 48, -3, 0), LA=arm(158, 18, 38), RA=arm(-130, 18, 34),
          size={'UpperLeg.R': (1.06, 1.0), 'LowerLeg.R': (1.18, .98), 'Foot.R': (1.28, 1.28)}, squash=(.97, 1.04), sweep=[sweep('R', 180, 'rush', .2, 1.25, seed=25)]),
        K(19, on=1, hip=(.09, -.07, 0), tilt=(-34, -6, 5), spine=(-9, -22, 0), look=(30, -8, 0), L=leg(94, 152, 44), R=leg(8, 1, 48, -3, 0), LA=arm(168, 12, 32), RA=arm(-120, 12, 42),
          size={'UpperLeg.R': (1.06, 1.0), 'LowerLeg.R': (1.16, .98), 'Foot.R': (1.26, 1.26)}, squash=(.97, 1.04), sweep=[sweep('R', 180, 'rush', .3, 1.2, seed=26)]),
        K(22, on=1.5, hip=(.0, .03, 0), tilt=(24, -10, 0), spine=(26, -18, 0), look=(18, -10, 0), L=leg(108, 138, 26), R=leg(92, 140, 30), LA=arm(70, 96, 8, 24), RA=arm(40, 100, 14, 20), LH='fist', RH='fist', squash=(1.04, .96)),
        K(25, hip=(.0, .02, 0), tilt=(12, -4, 0), spine=(16, -14, 0), look=(12, -10, 0), L=leg(92, 118, 24), R=leg(58, 112, 30), LA=arm(60, 60, 40), RA=arm(20, 60, 48), LH='claw', RH='claw'),
        K(29, hip=(.0, .0, 0), tilt=(2, 0, 0), spine=(4, -14, 0), look=(8, -10, 0), L=leg(66, 96, 22), R=leg(20, 78, 34), LA=arm(76, 32, 58), RA=arm(120, 28, 54)),
        K(33, look=(4, -10, 0), **AIR_FALL),
    ], turn=22, cells=True, on=2, marks=dict(hold=10.9, a=12, b=22, c=36), face=[(0, 'focus'), (4, 'grit'), (11, 'shout'), (22, 'grit'), (29, 'plain')]),

    # DOWNBURST のまま地面に着いたとき: 片ひざと片手をついて止まり、起き上がる
    Clip('slam', 26, [
        K(0, hip=(-.02, -.330, 0), tilt=(30, 0, 0), spine=(22, -16, 0), look=(14, -10, 0), L=foot(.20, 0, 0, .04, 4, 22), R=foot(-.30, .0, 58, .05, 10, 20), LA=reach(.38, .28, .06, 34), RA=arm(-84, 14, 44), LH='open', RH='blade'),
        K(3, hip=(-.02, -.395, 0), tilt=(38, 0, 0), spine=(28, -18, 0), look=(12, -10, 0), L=foot(.20, 0, 0, .04, 4, 26), R=foot(-.32, .014, 62, .05, 10, 24), LA=reach(.38, .095, .06, 30, wrist=-58), RA=arm(-92, 10, 48)),
        K(12, hip=(-.02, -.375, 0), tilt=(35, 0, 0), spine=(24, -16, 0), look=(4, -10, 0), L=foot(.20, 0, 0, .04, 4, 24), R=foot(-.31, .012, 60, .05, 10, 22), LA=reach(.38, .10, .06, 30, wrist=-58), RA=arm(-84, 16, 46)),
        K(26, **READY),
    ], turn=32, ground=True, marks=dict(c=14), lag=dict(arm=1, head=1, hand=1), face=[(0, 'shout'), (6, 'focus'), (18, 'smile')]),

    # 着地のアニメ調: つぶれる → はね返る → 低い姿勢で止まる → 立つ
    Clip('slam_anime', 26, [
        K(0, on=1, hip=(-.02, -.420, 0), tilt=(46, 0, 0), spine=(30, -18, 0), look=(14, -10, 0), L=foot(.24, 0, 0, .05, 4, 30), R=foot(-.40, .004, 64, .06, 10, 26), LA=reach(.42, .10, .08, 30, wrist=-58), RA=arm(-124, 10, 46),
          LH='open', RH='blade', size={'Hand.L': (1.25, 1.25)}, squash=(1.12, .87)),
        K(2, hip=(-.02, -.350, 0), tilt=(34, 0, 0), spine=(22, -18, 0), look=(8, -10, 0), L=foot(.22, 0, 0, .04, 4, 26), R=foot(-.36, .008, 58, .05, 10, 24), LA=reach(.40, .10, .06, 30, wrist=-58), RA=arm(-104, 10, 50), squash=(.97, 1.04)),
        K(4, mid={3: .06, 5: .3, 6.5: .65}, hip=(-.02, -.390, 0), tilt=(38, 0, 0), spine=(26, -18, 0), look=(0, -10, 0), L=foot(.22, 0, 0, .04, 4, 26), R=foot(-.36, .010, 62, .05, 10, 24), LA=reach(.40, .10, .06, 30, wrist=-58), RA=arm(-114, 12, 48)),
        K(12, hip=(-.02, -.260, 0), tilt=(26, 0, 0), spine=(18, -14, 0), look=(2, -10, 0), L=foot(.18, 0, 0, .03, 3, 16), R=foot(-.26, .004, 40, .04, 12, 16), LA=arm(20, 40, 30), RA=arm(-60, 40, 40), LH='claw', RH='claw'),
        K(16, hip=(-.01, -.110, 0), tilt=(10, 0, 0), spine=(10, -11, 0), look=(1, -10, 0), L=foot(.15, 0, 0, .02, 1, 9), R=foot(-.19, 0, 18, .03, 15, 11), LA=arm(26, 74, 22, 14), RA=arm(-24, 66, 28, 10), LH='run', RH='run'),
        K(20, **READY),
    ], turn=32, ground=True, cells=True, on=2, marks=dict(c=14), face=[(0, 'shout'), (4, 'focus'), (16, 'smile')]),

    # 空中・ニュートラル WHIRLWIND: 片脚を水平に伸ばして回る（回転は試合の側が、判定 1 つにつき 1 回転させる）
    Clip('whirl', 28, [
        K(0, hip=(0, .0, 0), tilt=(6, 0, 0), spine=(8, 14, 0), look=(4, 4, 0), R=leg(64, 112, 14), L=leg(20, 76, 30), RA=arm(40, 100, 6, 40), LA=arm(30, 100, 6, 40), LH='run', RH='run'),
        K(4, hip=(0, .02, 0), tilt=(-10, 0, 0), spine=(4, -10, 0), look=(4, -10, 0), R=leg(74, 4, 34, 6), L=leg(-4, 74, 40, 2), RA=arm(6, 14, 82), LA=arm(16, 14, 84), LH='blade', RH='blade'),
        K(20, hip=(0, .02, 0), tilt=(-10, 0, 0), spine=(4, -10, 0), look=(4, -10, 0), R=leg(72, 6, 34, 6), L=leg(0, 78, 40, 2), RA=arm(0, 12, 86), LA=arm(10, 12, 88)),
        K(24, hip=(0, .0, 0), tilt=(2, 0, 0), spine=(6, -12, 0), look=(4, -10, 0), R=leg(50, 78, 26), L=leg(36, 92, 28), RA=arm(40, 50, 54), LA=arm(20, 50, 58)),
        K(28, look=(2, -10, 0), **AIR_FALL),
    ], turn=14, marks=dict(a=4, b=20, c=26), face=[(0, 'focus'), (4, 'shout'), (22, 'plain')]),

    # WHIRLWIND のアニメ調: 回転も絵で描く（試合の側は回さない）。判定の 4・10・16 で脚が前へ来る。間の絵は脚をたたむ
    Clip('whirl_anime', 26, [
        K(0, mid={1: .4}, hip=(0, -.02, 0), tilt=(20, 50, 0), spine=(20, 36, 0), head=(-6, -50, 0), R=leg(70, 128, 22), L=leg(54, 124, 28), RA=arm(74, 110, -4, 40), LA=arm(56, 116, -4, 40), LH='fist', RH='fist', squash=(1.05, .94)),
        K(2, mid={1: .35}, hip=(0, .02, 0), tilt=(-4, 104, 0), spine=(2, 20, 0), head=(0, -60, 0), R=leg(60, 60, 40, 4), L=leg(20, 100, 40), RA=arm(56, 60, 36), LA=arm(-40, 24, 66), LH='blade', RH='blade'),
        K(4, mid={1: .4}, hip=(.04, .03, 0), tilt=(-34, 6, 8), spine=(-2, -34, 0), head=(18, 20, 0), R=leg(78, 0, 48, 0, 0), L=leg(38, 138, 44), RA=arm(-96, 12, 48), LA=arm(64, 14, 70), LH='open', RH='open',
          size={'UpperLeg.R': (1.14, .96), 'LowerLeg.R': (1.30, .94), 'Foot.R': (1.36, 1.36)}, squash=(1.08, .95), sweep=[sweep('R', 178, 'sheet', flat=.20, seed=31)]),
        K(6, hip=(0, .03, 0), tilt=(4, -112, 0), spine=(8, -20, 0), head=(4, -40, 0), R=leg(74, 116, 30), L=leg(46, 126, 34), RA=arm(16, 20, 84), LA=arm(20, 20, 84), LH='blade', RH='blade'),
        K(8, mid={1: .4}, hip=(0, .03, 0), tilt=(-10, -236, 8), spine=(6, -30, 0), head=(4, -50, 0), R=leg(40, 120, 36), L=leg(64, 88, 36, 6), RA=arm(120, 40, 40), LA=arm(-30, 26, 70)),
        K(10, mid={1: .4}, hip=(.04, .02, 0), tilt=(-22, -350, -8), spine=(2, 34, 0), head=(12, -16, 0), L=leg(58, 0, 48, 0, 0), R=leg(52, 142, 42), LA=arm(-88, 12, 52), RA=arm(76, 14, 66), LH='open', RH='open',
          size={'UpperLeg.L': (1.14, .96), 'LowerLeg.L': (1.30, .94), 'Foot.L': (1.36, 1.36)}, squash=(1.08, .95), sweep=[sweep('L', 178, 'sheet', flat=.18, seed=32)]),
        K(12, hip=(0, .03, 0), tilt=(6, -478, 0), spine=(10, -14, 0), head=(4, -40, 0), R=leg(80, 122, 28), L=leg(52, 128, 32), RA=arm(20, 24, 80), LA=arm(14, 24, 82), LH='blade', RH='blade'),
        K(14, mid={1: .35}, hip=(0, .04, 0), tilt=(8, -600, -10), spine=(18, 30, 0), head=(4, -50, 0), R=leg(74, 118, 38, 4), L=leg(34, 124, 38), RA=arm(66, 84, 20, 20), LA=arm(-30, 60, 46)),
        K(16, on=0, hip=(.06, .06, 0), tilt=(-56, -714, 12), spine=(-8, -40, 0), head=(26, 24, 0), R=leg(80, 0, 50, 0, 0), L=leg(50, 148, 46), RA=arm(-116, 10, 46), LA=arm(82, 12, 70), LH='open', RH='open',
          size={'UpperLeg.R': (1.18, .96), 'LowerLeg.R': (1.34, .94), 'Foot.R': (1.50, 1.50)}, squash=(1.09, .94), sweep=[sweep('R', 184, 'sheet', reach=1.03, flat=.24, seed=33)]),
        K(18, hip=(.05, .05, 0), tilt=(-50, -716, 10), spine=(-4, -34, 0), head=(22, 22, 0), R=leg(78, 3, 46, 0, 0), L=leg(48, 142, 42), RA=arm(-126, 16, 40), LA=arm(94, 18, 62),
          size={'LowerLeg.R': (1.10, 1.0), 'Foot.R': (1.18, 1.18)}, sweep=[sweep('R', 196, 'lines', .5, flat=.24, seed=33)]),
        K(20, on=1.5, hip=(.0, .02, 0), tilt=(10, -742, 0), spine=(16, -10, 0), head=(6, 10, 0), R=leg(84, 128, 26), L=leg(60, 120, 30), RA=arm(30, 70, 34), LA=arm(40, 70, 34), LH='claw', RH='claw'),
        K(23, head=(0, -4, 0), **but(AIR_FALL, tilt=(6, -720, 0))),
    ], turn=20, cells=True, on=1, marks=dict(a=4, b=20, c=26), face=[(0, 'focus'), (4, 'shout'), (12, 'grit'), (16, 'shout'), (20, 'plain')]),
]

SKILL = [
    # Q CLOAK: 胸の前で組んだ腕を、体の外へ振り払って風をまとう（上半身）
    Clip('cloak', 24, [
        K(0, hip=(0, -.090, 0), tilt=(8, 0, 0), spine=(20, 4, 0), look=(12, -6, 0), L=foot(.10, 0, 0, .02, 2, 8), R=foot(-.12, 0, 6, .03, 14, 8), LA=reach(.18, 1.00, -.08, 26), RA=reach(.20, 1.06, -.10, 26), LH='run', RH='run'),
        K(2, hip=(0, -.105, 0), spine=(22, 16, 0), look=(12, -6, 0), LA=reach(.15, .98, -.10, 26), RA=reach(.19, 1.05, -.12, 26)),
        K(6, hip=(0, .010, 0), tilt=(0, 0, 0), spine=(-12, -26, 0), look=(-6, -12, 0), L=foot(.12, 0, 14, .02, 2, 4), R=foot(-.14, 0, 20, .03, 14, 4), LA=arm(122, 18, 30), RA=arm(-58, 14, 40), LH='open', RH='open'),
        K(12, hip=(0, .0, 0), spine=(-10, -26, 0), look=(-6, -12, 0), LA=arm(112, 24, 36), RA=arm(-66, 16, 44)),
        K(24, **READY),
    ], turn=36, marks=dict(c=10), lag=dict(head=1, hand=1), face=[(0, 'focus'), (4, 'happy'), (16, 'smile')]),

    # Q のアニメ調（10 コマ）: 小さく縮む → 1 コマで振り開く → 開ききった絵で止まる
    Clip('cloak_anime', 12, [
        K(0, mid={1: .25}, hip=(0, -.120, 0), tilt=(14, 6, 0), spine=(28, 14, 0), look=(18, -6, 0), L=foot(.10, 0, 0, .02, 2, 10), R=foot(-.12, 0, 6, .03, 14, 10), LA=reach(.16, .96, -.14, 30), RA=reach(.20, 1.02, -.16, 30), LH='fist', RH='fist', squash=(1.05, .94)),
        K(2, hip=(0, -.010, 0), tilt=(2, 0, 0), spine=(-6, -20, 0), look=(-4, -12, 0), L=foot(.13, 0, 14, .03, 2, 4), R=foot(-.15, 0, 22, .04, 14, 4), LA=arm(96, 10, 40), RA=arm(-30, 10, 50), LH='blade', RH='blade',
          size={'UpperArm.L': (1.12, .96), 'LowerArm.L': (1.18, .95), 'UpperArm.R': (1.12, .96), 'LowerArm.R': (1.18, .95)}, sweep=[sweep('LA', -96, seed=41), sweep('RA', 96, seed=42)]),
        K(3, hip=(0, .020, 0), tilt=(-6, 0, 0), spine=(-18, -30, 0), look=(-10, -14, 0), L=foot(.14, 0, 20, .03, 2, 4), R=foot(-.17, 0, 30, .04, 14, 4), LA=arm(136, 6, 36), RA=arm(-66, 6, 46), LH='open', RH='open',
          size={'UpperArm.L': (1.10, 1.0), 'LowerArm.L': (1.12, 1.0), 'Hand.L': (1.18, 1.18), 'UpperArm.R': (1.10, 1.0), 'LowerArm.R': (1.12, 1.0), 'Hand.R': (1.22, 1.22)}, squash=(1.03, 1.03),
          sweep=[sweep('LA', -116, 'lines', .25, seed=41), sweep('RA', 116, 'lines', .25, seed=42)]),
        K(7, on=1.7, hip=(0, .005, 0), tilt=(-3, 0, 0), spine=(-12, -26, 0), look=(-6, -12, 0), L=foot(.12, 0, 12, .02, 2, 4), R=foot(-.14, 0, 20, .03, 14, 4), LA=arm(122, 16, 34), RA=arm(-56, 14, 44)),
        K(12, **READY),
    ], turn=36, cells=True, on=2, marks=dict(c=10), ground=True, face=[(0, 'focus'), (2, 'happy')]),

    # Q をもう一度 GUST: 両手を腰の横に引いて溜め（10 で撃つ）、手のひらで突き出し、反動で下がる。手前の手は低くして、顔を隠さない
    Clip('gust', 26, [
        K(0, hip=(-.02, -.070, 0), tilt=(6, -10, 0), spine=(8, -20, 0), look=(2, -6, 0), L=foot(.20, 0, 0, .0, 0, 8), R=foot(-.22, 0, 6, .02, 20, 10), LA=reach(.12, 1.00, -.02, 24), RA=reach(-.02, .96, .16, 24), LH='claw', RH='claw'),
        K(8, hip=(-.08, -.130, 0), tilt=(4, -22, 0), spine=(12, -34, 0), look=(2, -8, 0), L=foot(.20, 0, 0, .0, 0, 10), R=foot(-.22, 0, 2, .02, 22, 14), LA=reach(-.02, .92, -.10, 24), RA=reach(-.18, .88, .14, 24)),
        K(10, hip=(-.09, -.135, 0), spine=(12, -36, 0), LA=reach(-.03, .915, -.10, 24), RA=reach(-.19, .875, .14, 24)),
        K(11.4, hip=(.10, -.150, 0), tilt=(20, 2, 0), spine=(8, -8, 0), look=(2, -8, 0), L=foot(.20, 0, 0, .0, 0, 8), R=foot(-.24, 0, 34, .02, 12, 6), LA=reach(.63, 1.08, .02, 30, wrist=-66), RA=reach(.54, .92, -.04, 24, wrist=-62), LH='open', RH='open'),
        K(15, hip=(-.04, -.090, 0), tilt=(-4, 0, 0), spine=(-2, -10, 0), look=(2, -8, 0), L=foot(.20, 0, -6, .0, 0, 6), R=foot(-.22, 0, 16, .02, 14, 8), LA=reach(.42, 1.22, .04, 30, wrist=-60), RA=reach(.36, 1.04, -.02, 24, wrist=-58)),
        K(26, **READY),
    ], turn=20, marks=dict(hold=10, a=11.4, c=24), face=[(0, 'focus'), (10, 'shout'), (18, 'smile')]),

    # GUST のアニメ調: 深く引いて溜める（絵 3 枚）→ 1 コマ → 手を大きく突き出して止まる → 反動
    Clip('gust_anime', 24, [
        K(0, hip=(-.05, -.090, 0), tilt=(4, -16, 0), spine=(10, -26, 0), look=(2, -6, 0), L=foot(.22, 0, 0, .0, 0, 8), R=foot(-.24, 0, 4, .02, 20, 12), LA=reach(.06, .98, -.06, 26), RA=reach(-.08, .94, .16, 26), LH='claw', RH='claw'),
        K(3, hip=(-.13, -.180, 0), tilt=(-4, -30, 0), spine=(16, -40, 0), look=(4, -8, 0), L=foot(.24, 0, 0, .0, 0, 12), R=foot(-.24, 0, 0, .02, 24, 18), LA=reach(-.10, .84, -.10, 26), RA=reach(-.28, .80, .14, 26), squash=(1.04, .95)),
        K(6, go=.06, hip=(-.15, -.200, 0), tilt=(-6, -32, 0), spine=(18, -44, 0), look=(5, -8, 0), L=foot(.24, 0, 0, .0, 0, 12), R=foot(-.24, 0, 0, .02, 24, 20), LA=reach(-.12, .82, -.10, 26), RA=reach(-.30, .78, .14, 26), squash=(1.05, .94)),
        K(9, hip=(.06, -.170, 0), tilt=(16, -6, 0), spine=(10, 0, 0), look=(2, -8, 0), L=foot(.24, 0, 0, .0, 0, 10), R=foot(-.28, 0, 30, .02, 12, 8), LA=aim(6, .47, .0, 40), RA=aim(-6, .47, .0, 30), LH='blade', RH='blade',
          size={'UpperArm.L': (1.16, .95), 'LowerArm.L': (1.30, .92), 'UpperArm.R': (1.16, .95), 'LowerArm.R': (1.30, .92)}, squash=(1.08, .95), sweep=[sweep('RA', 180, 'rush', 0, 1.0, seed=43)]),
        K(10, mid={1.5: .05, 3: .45}, hip=(.16, -.190, 0), tilt=(26, 6, 0), spine=(8, 4, 0), look=(2, -8, 0), L=foot(.24, 0, 0, .0, 0, 10), R=foot(-.34, 0, 50, .02, 10, 6), LA=aim(10, .47, .02, 40, wrist=-64), RA=aim(-10, .47, .02, 30, wrist=-60), LH='open', RH='open',
          size={'UpperArm.L': (1.12, 1.0), 'LowerArm.L': (1.20, 1.0), 'Hand.L': (1.45, 1.45), 'UpperArm.R': (1.12, 1.0), 'LowerArm.R': (1.20, 1.0), 'Hand.R': (1.40, 1.40)}, squash=(1.07, .96), sweep=[sweep('RA', 180, 'rush', .25, 1.1, seed=44)]),
        K(14, hip=(-.10, -.060, 0), tilt=(-14, -4, 0), spine=(-10, -12, 0), look=(2, -8, 0), L=foot(.22, .030, -16, .0, 0, 6), R=foot(-.22, 0, 6, .02, 14, 8), LA=aim(34, .40, .06, 40, wrist=-54), RA=aim(14, .38, .08, 30, wrist=-54), squash=(.98, 1.03)),
        K(17, on=2, hip=(-.07, -.100, 0), tilt=(-4, -2, 0), spine=(0, -12, 0), look=(2, -8, 0), L=foot(.20, 0, -4, .0, 0, 6), R=foot(-.20, 0, 8, .02, 14, 10), LA=arm(70, 60, 24, 10), RA=arm(48, 66, 28, 10), LH='relax', RH='relax'),
        K(21, **READY),
    ], turn=20, cells=True, on=1.5, marks=dict(hold=9, a=10, c=24), ground=True, face=[(0, 'focus'), (3, 'grit'), (9, 'shout'), (17, 'smile')]),

    # E SKY ROCKET: 指していた奥の手を一度引いて、手のひらで風の帯を押し出す（2 で出る。前へ押す形で書き、試合の側が照準の向きへ回す）
    Clip('rocket', 20, [
        K(0, hip=(-.02, -.060, 0), tilt=(2, -2, 0), spine=(2, -4, 0), look=(2, -6, 0), L=foot(.18, 0, 0, .0, 0, 6), R=foot(-.20, 0, 6, .02, 18, 8), LA=aim(8, .27, .0, 54), RA=arm(-26, 74, 30), LH='open', RH='claw'),
        K(2, hip=(.05, -.070, 0), tilt=(10, -4, 0), spine=(8, -30, 0), look=(2, -8, 0), R=foot(-.22, 0, 34, .02, 10, 6), LA=aim(6, .435, .0, 60, wrist=-40), RA=arm(-56, 52, 30)),
        K(7, hip=(.04, -.075, 0), tilt=(8, -4, 0), spine=(6, -34, 0), look=(2, -8, 0), LA=aim(10, .42, .0, 56, wrist=-46), RA=arm(-60, 48, 32)),
        K(20, **READY),
    ], turn=20, marks=dict(a=2, c=14), face=[(0, 'focus'), (2, 'shout'), (12, 'smile')]),

    # E のアニメ調（14 コマ）: 奥の手を引く → 伸びた腕で押し出して止まる → 戻る
    Clip('rocket_anime', 14, [
        K(0, mid={1: .2}, hip=(-.08, -.090, 0), tilt=(-6, -20, 0), spine=(4, -34, 0), look=(2, -6, 0), L=foot(.20, 0, 0, .0, 0, 8), R=foot(-.22, 0, 2, .02, 20, 12), LA=aim(30, .20, .06, 60), RA=arm(20, 90, 20), LH='claw', RH='claw', squash=(1.03, .97)),
        K(2, hip=(.12, -.110, 0), tilt=(20, 6, 0), spine=(8, -44, 0), look=(2, -8, 0), L=foot(.22, 0, 0, .0, 0, 8), R=foot(-.30, 0, 46, .02, 10, 6), LA=aim(2, .47, .0, 50, wrist=-62), RA=arm(-96, 20, 34), LH='open', RH='blade',
          size={'UpperArm.L': (1.16, .98), 'LowerArm.L': (1.30, .97), 'Hand.L': (1.50, 1.50)}, squash=(1.07, .96), sweep=[sweep('LA', 180, 'rush', 0, 1.2, seed=45)]),
        K(5, on=2, hip=(.10, -.105, 0), tilt=(17, 4, 0), spine=(8, -40, 0), look=(2, -8, 0), L=foot(.22, 0, 0, .0, 0, 8), R=foot(-.29, 0, 42, .02, 10, 6), LA=aim(4, .46, .0, 50, wrist=-56), RA=arm(-104, 24, 30),
          size={'UpperArm.L': (1.06, 1.0), 'LowerArm.L': (1.14, 1.0), 'Hand.L': (1.28, 1.28)}, squash=(1.03, .98), sweep=[sweep('LA', 180, 'rush', .4, 1.2, seed=46)]),
        K(9, hip=(-.02, -.070, 0), tilt=(2, 0, 0), spine=(2, -18, 0), look=(2, -8, 0), L=foot(.18, 0, 0, .0, 0, 6), R=foot(-.20, 0, 14, .02, 14, 8), LA=arm(76, 44, 14), RA=arm(-40, 54, 34), LH='relax', RH='relax'),
        K(12, **READY),
    ], turn=20, cells=True, on=1.5, marks=dict(a=2, c=14), ground=True, face=[(0, 'focus'), (2, 'shout'), (9, 'smile')]),

    # R CASTLE: 体を縮めて力をため、一気に開いて風を爆発させる
    Clip('castle', 38, [
        K(0, hip=(0, -.120, 0), tilt=(14, 0, 0), spine=(26, -4, 0), look=(26, -6, 0), L=foot(.10, 0, 0, .04, 6, 14), R=foot(-.12, 0, 4, .05, 14, 14), LA=reach(.20, 1.02, -.08, 24), RA=reach(.17, .98, -.08, 24), LH='fist', RH='fist'),
        K(5, hip=(0, -.180, 0), tilt=(18, 0, 0), spine=(32, -4, 0), look=(32, -6, 0), LA=reach(.20, .92, -.10, 24), RA=reach(.17, .88, -.10, 24)),
        K(7, hip=(0, -.090, 0), tilt=(4, 0, 0), spine=(4, -8, 0), look=(0, -10, 0), LA=arm(66, 86, 48), RA=arm(20, 86, 62), LH='open', RH='open'),
        K(9, hip=(0, -.014, 0), tilt=(-6, 0, 0), spine=(-18, -10, 0), look=(-26, -12, 0), L=foot(.20, 0, 14, .04, 6, 6), R=foot(-.23, 0, 22, .05, 14, 6), LA=arm(140, 14, 44, -10), RA=arm(162, 14, 42, -10), LH='open', RH='open'),
        K(22, hip=(0, -.016, 0), tilt=(-6, 0, 0), spine=(-19, -10, 0), look=(-24, -12, 0), LA=arm(134, 16, 48, -10), RA=arm(156, 16, 46, -10)),
        K(30, hip=(0, -.030, 0), tilt=(0, 0, 0), spine=(-6, -10, 0), look=(-10, -12, 0), LA=arm(64, 44, 46), RA=arm(-30, 40, 56), LH='relax', RH='relax'),
        K(38, **READY),
    ], turn=38, marks=dict(c=20), lag=dict(head=1, hand=1), face=[(0, 'calm'), (7, 'shout'), (24, 'happy')]),

    # CASTLE のアニメ調（20 コマ）: 2 段に縮む → 1 コマで伸び上がる → 大の字で止まる
    Clip('castle_anime', 22, [
        K(0, on=1.5, hip=(0, -.140, 0), tilt=(16, 0, 0), spine=(28, -4, 0), look=(28, -6, 0), L=foot(.10, 0, 0, .04, 6, 16), R=foot(-.12, 0, 4, .05, 14, 16), LA=reach(.20, .98, -.10, 26), RA=reach(.17, .94, -.10, 26), LH='fist', RH='fist'),
        K(3, go=.07, hip=(0, -.260, 0), tilt=(26, 0, 0), spine=(38, -4, 0), look=(38, -6, 0), L=foot(.10, 0, 2, .05, 6, 24), R=foot(-.12, 0, 12, .06, 14, 24), LA=reach(.24, .72, -.10, 26), RA=reach(.20, .68, -.10, 26), squash=(1.08, .91)),
        K(7, hip=(0, .020, 0), tilt=(-2, 0, 0), spine=(-6, -8, 0), look=(-10, -10, 0), L=foot(.12, .02, 40, .03, 6, 4), R=foot(-.14, .02, 46, .04, 14, 4), LA=arm(150, 10, 14, -10), RA=arm(160, 10, 14, -10), LH='blade', RH='blade',
          size={'UpperArm.L': (1.12, .96), 'LowerArm.L': (1.20, .94), 'UpperArm.R': (1.12, .96), 'LowerArm.R': (1.20, .94)}, squash=(.92, 1.09), sweep=[sweep('LA', -120, seed=47), sweep('RA', 120, seed=48)]),
        K(8, hip=(0, .040, 0), tilt=(-10, 0, 0), spine=(-22, -12, 0), look=(-28, -12, 0), L=foot(.26, .03, 34, .05, 6, 6), R=foot(-.30, .03, 44, .06, 14, 6), LA=arm(128, 0, 58, -10), RA=arm(150, 0, 60, -10), LH='open', RH='open',
          size={'UpperArm.L': (1.12, 1.0), 'LowerArm.L': (1.18, 1.0), 'Hand.L': (1.30, 1.30), 'UpperArm.R': (1.12, 1.0), 'LowerArm.R': (1.18, 1.0), 'Hand.R': (1.34, 1.34)}, squash=(1.02, 1.06),
          sweep=[sweep('LA', -96, 'lines', .3, seed=47), sweep('RA', 96, 'lines', .3, seed=48)]),
        K(14, hip=(0, .0, 0), tilt=(-6, 0, 0), spine=(-18, -10, 0), look=(-22, -12, 0), L=foot(.20, 0, 14, .04, 6, 6), R=foot(-.23, 0, 22, .05, 14, 6), LA=arm(124, 10, 54, -10), RA=arm(146, 10, 54, -10)),
        K(18, hip=(0, -.030, 0), tilt=(0, 0, 0), spine=(-4, -10, 0), look=(-8, -12, 0), L=foot(.15, 0, 4, .02, 3, 6), R=foot(-.18, 0, 14, .03, 15, 8), LA=arm(64, 44, 46), RA=arm(-20, 40, 56), LH='relax', RH='relax'),
        K(22, **READY),
    ], turn=38, cells=True, on=2, marks=dict(c=20), ground=True, face=[(0, 'calm'), (7, 'shout'), (14, 'happy')]),

    # 自分に使うアイテムを、奥の手で掲げる
    Clip('item', 20, [
        K(0, hip=(0, -.050, 0), tilt=(4, 0, 0), spine=(8, -12, 0), look=(4, -10, 0), L=foot(.13, 0, 0, .01, 2, 6), R=foot(-.15, 0, 8, .02, 16, 8), LA=reach(.20, 1.02, .10, 24), RA=arm(-10, 76, 20, 16), LH='grip', RH='run'),
        K(3, spine=(0, -16, 0), LA=aim(54, .38, .04, 50)),
        K(6, spine=(-8, -20, 0), look=(-16, -14, 0), LA=aim(84, .425, .03, 60), RA=arm(-24, 66, 28, 14)),
        K(12, spine=(-7, -20, 0), look=(-14, -14, 0), LA=aim(87, .43, .03, 60), RA=arm(-26, 64, 28, 14)),
        K(20, **READY),
    ], turn=36, face=[(0, 'smile'), (4, 'happy'), (14, 'smile')]),

    # 照準の方向へアイテムを投げる（投げた物はすぐに出るので、振りかぶりは短い。前へ投げる形で書き、試合の側が照準の向きへ回す）
    Clip('throw', 20, [
        K(0, hip=(-.02, -.055, 0), tilt=(0, -2, 0), spine=(-4, 6, 0), look=(2, -6, 0), L=foot(.16, 0, 0, .0, 0, 6), R=foot(-.18, 0, 8, .02, 18, 8), LA=aim(52, .26, .06, 60), RA=arm(-12, 74, 28), LH='grip', RH='run'),
        K(2, hip=(.04, -.060, 0), tilt=(10, -4, 0), spine=(10, -28, 0), look=(4, -8, 0), R=foot(-.20, 0, 30, .02, 12, 6), LA=aim(4, .435, .0, 50), RA=arm(-48, 58, 28), LH='open'),
        K(7, hip=(.05, -.070, 0), tilt=(12, -4, 0), spine=(18, -36, 0), look=(4, -8, 0), LA=reach(.40, .82, -.10, 30), RA=arm(-56, 52, 30), LH='relax'),
        K(20, **READY),
    ], turn=24, marks=dict(a=2), face=[(0, 'focus'), (2, 'shout'), (12, 'smile')]),

    # アイテムの詠唱（上半身。両手を胸の前にそろえて集中する）
    Clip('cast', 48, [
        K(0, hip=(0, -.040, 0), tilt=(3, 0, 0), spine=(8, -6, 0), look=(14, -8, 0), L=foot(.08, 0, 0, .0, 4, 6), R=foot(-.09, 0, 4, .0, 12, 6), LA=reach(.24, 1.08, -.01, 36), RA=reach(.23, 1.08, -.01, 36), LH='claw', RH='claw'),
        K(24, spine=(5, -6, 0), look=(12, -8, 0), LA=reach(.25, 1.10, .0, 36), RA=reach(.24, 1.10, .0, 36)),
    ], loop=True, turn=36, face=[(0, 'calm')]),
]

HURT = [
    # 打たれた瞬間（ヒットストップの間）: のけぞって手足が跳ねる
    Clip('hit', 8, [
        K(0, hip=(-.05, .0, 0), tilt=(-20, 0, 0), spine=(-24, -14, 4), look=(-34, -26, 6), L=leg(34, 56, 26), R=leg(12, 40, 36), LA=arm(66, 34, 56), RA=arm(84, 40, 60), LH='open', RH='open'),
        K(8, hip=(-.06, .0, 0), tilt=(-22, 0, 0), spine=(-26, -14, 4), look=(-36, -26, 6), LA=arm(70, 30, 60), RA=arm(88, 36, 64)),
    ], turn=30, face=[(0, 'pain')]),

    # 後ろへ吹き飛ぶ: 腰から折れて、手足が前へ残る
    Clip('fly', 30, [
        K(0, hip=(-.06, .0, 0), tilt=(-34, 0, 0), spine=(30, -10, 0), look=(10, -16, 4), L=leg(70, 34, 24), R=leg(56, 50, 30), LA=arm(94, 24, 26), RA=arm(48, 26, 30), LH='open', RH='open'),
        K(10, hip=(-.06, .01, 0), tilt=(-38, 0, 2), spine=(34, -12, 0), look=(12, -18, 0), L=leg(62, 46, 28), R=leg(66, 36, 26), LA=arm(82, 34, 32), RA=arm(60, 20, 26)),
        K(20, hip=(-.06, .0, 0), tilt=(-32, 0, -2), spine=(28, -8, 0), look=(8, -16, -4), L=leg(66, 28, 24), R=leg(60, 54, 32), LA=arm(98, 28, 28), RA=arm(44, 32, 32)),
    ], loop=True, turn=26, face=[(0, 'pain')]),

    # 前へ吹き飛ぶ（後ろから打たれた）: 胸から反って、手足が後ろへ残る
    Clip('flyf', 30, [
        K(0, hip=(.05, .0, 0), tilt=(46, 0, 0), spine=(-28, -10, 0), look=(-8, -14, 0), L=leg(-16, 32, 36), R=leg(4, 60, 32), LA=arm(-40, 24, 34), RA=arm(-52, 20, 40), LH='open', RH='open'),
        K(15, hip=(.05, .01, 0), tilt=(50, 0, 0), spine=(-32, -10, 0), look=(-12, -14, 0), L=leg(2, 56, 32), R=leg(-14, 34, 38), LA=arm(-52, 20, 40), RA=arm(-42, 26, 36)),
    ], loop=True, turn=26, face=[(0, 'pain')]),

    # しびれる（感電）: 手足を突っ張って細かくふるえる
    Clip('stun', 12, [
        K(0, hip=(0, .01, 0), tilt=(-4, 0, 0), spine=(-12, -10, 0), look=(-14, -12, 4), L=leg(20, 34, 30, 8), R=leg(-2, 28, 36, 8), LA=arm(74, 50, 38, 6), RA=arm(-34, 54, 52, 6), LH='claw', RH='claw'),
        K(3, hip=(.012, .0, 0), tilt=(0, 3, 2), spine=(-8, -14, -3), look=(-10, -16, -4), L=leg(26, 42, 28, 8), R=leg(4, 34, 34, 8), LA=arm(82, 58, 34, 6), RA=arm(-42, 46, 56, 6)),
        K(6, hip=(-.010, .012, 0), tilt=(-6, -3, -1), spine=(-14, -8, 3), look=(-16, -10, 5), L=leg(16, 30, 32, 8), R=leg(-6, 24, 38, 8), LA=arm(68, 44, 44, 6), RA=arm(-28, 62, 48, 6)),
        K(9, hip=(.008, .004, 0), tilt=(-2, 2, 1), spine=(-10, -12, -2), look=(-12, -14, -2), L=leg(24, 38, 30, 8), R=leg(0, 32, 36, 8), LA=arm(80, 56, 36, 6), RA=arm(-38, 50, 54, 6)),
    ], loop=True, turn=34, face=[(0, 'pain')]),

    # 握られている（悪魔の手）: 腕を体に付けられ、脚だけでもがく
    Clip('caught', 28, [
        K(0, hip=(0, .0, 0), tilt=(2, 0, 3), spine=(-4, -8, 3), look=(-10, -14, 4), L=leg(48, 70, 24), R=leg(-4, 36, 36), LA=arm(6, 34, -2, 20), RA=arm(2, 34, -2, 20), LH='fist', RH='fist'),
    ], loop=True, half=True, turn=30, face=[(0, 'worry')]),

    # 丸まる（コイルガンの中）
    Clip('ball', 2, [
        K(0, hip=(0, .02, 0), tilt=(34, 0, 0), spine=(38, -4, 0), look=(30, -8, 0), L=leg(118, 136, 24), R=leg(110, 138, 26), LA=arm(58, 92, 12, 18), RA=arm(54, 94, 12, 18), LH='claw', RH='claw'),
    ], loop=True, turn=24, face=[(0, 'focus')]),
]

# ---- キャラクター選択で決めたとき。正面（カメラの方）を向いて書く: turn=90
# 右手でピース。ひじを外へ張って、手をこめかみの横へ（肩も上がる）。頭を手の側へかしげ、体重は左足に乗せ、左手は腰
PEACE = dict(hip=(-.01, -.022, .044), tilt=(2, 0, -6), spine=(3, 8, 12), head=(3, -6, -14), L=foot(-.03, 0, 0, -.02, 10, 5), R=foot(.07, 0, 0, .045, 24, 10),
             RA=reach(.200, 1.425, .135, 86, twist=-10, wrist=-12, dev=-12), RH='v', LA=reach(-.05, .950, .165, 88, twist=40, wrist=52), LH='relax')

SHOW = [
    # 風を集めて沈み、その場で後ろへ 1 回転（かかえ込み）して、ひざで受けて着地し、正面を向いてピース（1.7 秒）
    Clip('decide', 100, [
        K(0, hip=(0, -.030, 0), tilt=(4, 34, 0), spine=(5, -6, 0), head=(-6, -10, 0), L=planted(34, 'L', .03), R=planted(34, 'R', -.05, pitch=2), LA=arm(6, 30, 14, 12), RA=arm(0, 30, 16, 12), LH='relax', RH='relax'),
        K(13, hip=(.0, -.205, 0), tilt=(30, 46, 0), spine=(14, -4, 0), head=(-24, -8, 0), L=planted(46, 'L', .03), R=planted(46, 'R', -.02, pitch=2), LA=arm(-52, 24, 24, 8), RA=arm(-56, 24, 26, 8), LH='claw', RH='claw'),
        K(18, hip=(.0, -.215, 0), tilt=(31, 52, 0), spine=(14, -2, 0), head=(-26, -8, 0), L=planted(50, 'L', .03), R=planted(50, 'R', -.02, pitch=2), LA=arm(-56, 22, 26, 8), RA=arm(-60, 22, 28, 8)),
        K(25, hip=(0, .030, 0), tilt=(-4, 62, 0), spine=(-8, 0, 0), head=(-6, 0, 0), L=planted(60, 'L', .02, .012, 52), R=planted(60, 'R', -.01, .012, 54), LA=arm(146, 18, 16), RA=arm(152, 18, 16), LH='open', RH='open'),
        K(32, hip=(0, .36, 0), tilt=(-52, 68, 0), spine=(2, 0, 0), head=(-14, 0, 0), L=leg(60, 78, 34), R=leg(46, 70, 34), LA=arm(140, 40, 18), RA=arm(146, 40, 18)),
        K(39, hip=(0, .56, 0), tilt=(-140, 70, 0), spine=(28, 0, 0), head=(14, 0, 0), L=leg(118, 128, 26), R=leg(110, 128, 26), LA=arm(76, 70, 12, 18), RA=arm(72, 72, 12, 18), LH='claw', RH='claw'),
        K(46, hip=(0, .56, 0), tilt=(-236, 70, 0), spine=(30, 0, 0), head=(10, 0, 0), L=leg(120, 130, 26), R=leg(112, 130, 26), LA=arm(72, 76, 12, 18), RA=arm(68, 78, 12, 18)),
        K(53, hip=(0, .30, 0), tilt=(-316, 66, 0), spine=(14, 0, 0), head=(16, 0, 0), L=leg(72, 78, 20), R=leg(54, 74, 26), LA=arm(40, 40, 50), RA=arm(40, 44, 50), LH='open', RH='open'),
        K(59, hip=(-.02, -.030, 0), tilt=(-342, 60, 0), spine=(8, 0, 0), head=(4, -6, 0), L=planted(58, 'L', .05, 0, 10), R=planted(58, 'R', -.02, 0, 16), LA=arm(34, 34, 58), RA=arm(20, 34, 60)),
        K(64, hip=(-.02, -.215, 0), tilt=(-334, 52, 0), spine=(14, -2, 0), head=(-22, -10, 0), L=planted(54, 'L', .05, 0, 0), R=planted(54, 'R', -.02, 0, 6), LA=arm(4, 40, 46), RA=arm(-20, 40, 50)),
        K(69, hip=(-.02, -.200, 0), tilt=(-337, 44, 0), spine=(12, -4, 0), head=(-20, -10, 0), L=planted(46, 'L', .04, 0, 0), R=planted(46, 'R', -.01, .0, 8)),
        K(78, hip=(0, -.040, .022), tilt=(-358, 8, -2), spine=(1, -4, 2), head=(-2, 0, 0), L=planted(12, 'L', 0, 0, 2), R=planted(6, 'R', .03, .040, 4), RA=reach(.25, 1.18, .15, 66, twist=50), LA=reach(.06, .96, .24, 70, twist=10), RH='fist'),
        # 右足をかかとから着く（ここでウィンク）→ つま先まで下ろして体重が乗る → 伸び上がってから落ち着く
        K(85, hip=(-.01, -.020, .036), tilt=(-360, 1, -4), spine=(-2, 3, 6), head=(0, -4, -8), L=planted(10, 'L', 0, 0, 0), R=foot(.07, .030, -14, .045, 22, 10), RA=reach(.215, 1.40, .15, 80, twist=0, wrist=-4, dev=-8), RH='v'),
        K(91, **but(PEACE, hip=(-.01, -.034, .050), tilt=(-358, 0, -7), spine=(5, 8, 14), head=(4, -6, -18), RA=reach(.200, 1.405, .130, 86, twist=-10, wrist=-16, dev=-15))),
        K(100, **but(PEACE, tilt=(-358, 0, -6))),
    ], turn=90, face=[(0, 'smile'), (8, 'focus'), (54, 'plain'), (70, 'bright'), (82, 'wink'), (89, 'bright')]),

    # ピースのまま立っている（くり返す）
    Clip('decided', 240, [
        K(0, **PEACE),
        K(120, hip=(-.008, -.022, .030), tilt=(0, 1, -3.6), spine=(-2, 3, 6), head=(2, -2, -5)),
    ], loop=True, turn=90, ground=True, life=1, step=4, lag=dict(arm=5, head=4, hand=4), face=[(0, 'bright')]),
]

# ---- メインメニューの右で、選んでいる項目ごとに見せる姿（docs/15 6.84）。どれもくり返す。走り（run）・ピース（decided）・準備運動（rest3）は、上の動きを使う
# こぶしを上げた構え。軽く弾む
FIGHT = dict(hip=(-.02, -.082, 0), tilt=(6, 0, 0), spine=(8, -20, 0), look=(2, -26, 0), L=foot(.17, 0, 0, .02, 2, 8), R=foot(-.19, 0, 16, .03, 20, 10),
             LA=reach(.32, 1.17, .10, 18, twist=36), RA=reach(.21, 1.10, .10, 22, twist=36), LH='fist', RH='fist')
# ワイヤーで斜め上へ飛ぶ。奥の腕でワイヤーをつかみ、手前の腕は後ろへ流す
SOAR = dict(tilt=(46, -6, 0), spine=(-4, -30, 0), look=(-8, -44, 4), hip=(0, .0, 0), L=leg(62, 88, 26), R=leg(-14, 38, 40), LA=aim(38, .43, .0), RA=arm(-58, 26, 40), LH='grip', RH='open')
# 左の手首の時計を見て、右の人さし指で触る
WATCH = dict(hip=(-.012, -.022, -.024), tilt=(2, 0, 3), spine=(6, -4, -4), look=(20, 4, -4), L=foot(.05, 0, 0, .02, 10, 5), R=foot(-.03, 0, 0, .0, 14, 6),
             LA=reach(.255, 1.060, -.050, 62, twist=-24, wrist=-4), RA=reach(.285, 1.115, .060, 100, twist=34, wrist=40), LH='relax', RH='point')
# 振り返って、手前の手を振る
BYE = dict(hip=(0, -.018, .020), tilt=(1, -10, -3), spine=(-2, -34, 3), look=(-2, -96, -6), L=foot(.02, 0, 0, .0, 4, 5), R=foot(-.06, 0, 6, .02, 16, 7),
           RA=reach(.150, 1.400, .230, 30, twist=-40), RH='open', LA=arm(2, 22, 12, 12), LH='relax')
# 手前の手で、画面の左（項目の並び）を指す。もう片方は腰
POINT = dict(hip=(-.008, -.022, -.036), tilt=(1, 4, 5), spine=(1, 4, -9), head=(2, -4, 10), L=foot(.05, 0, 0, .04, 20, 8), R=foot(-.02, 0, 0, -.01, 10, 5),
             RA=reach(.10, 1.225, .490, 12, twist=0, wrist=-4), RH='point', LA=reach(-.05, .950, .165, 88, twist=40, wrist=52), LH='relax')
# こぶしを突き上げる
WIN = dict(hip=(0, -.014, .030), tilt=(-2, 0, -4), spine=(-8, -4, 8), look=(-10, -14, -8), L=foot(.03, 0, 0, .0, 6, 5), R=foot(-.05, 0, 14, .05, 20, 9),
           RA=reach(.04, 1.690, .140, 20, twist=20), RH='fist', LA=reach(.10, 1.02, .150, 40, twist=40), LH='fist')
# 両手を腰に当てて、胸を張る
PROUD = dict(hip=(0, -.018, .018), tilt=(-1, 0, -2), spine=(-5, 0, 4), head=(-2, -2, -5), L=foot(.02, 0, 0, .04, 16, 6), R=foot(.0, 0, 0, .05, 18, 7),
             LA=reach(-.05, .955, .170, 88, twist=40, wrist=52), RA=reach(-.05, .955, .170, 88, twist=40, wrist=52), LH='relax', RH='relax')


def WAVE(n, times, base):
    """手前の手を times 回振る（ひじから先を左右へ）。間は少し休む。"""
    o = []
    span = n * .66 / times
    for i in range(times * 2 + 1):
        side = 1 if i % 2 == 0 else -1
        o.append(K(i * span * .5, **but(base, RA=reach(.150 + .044 * side, 1.400 - .010 * side, .230, 30, twist=-40, dev=10 * side))))
    return o


MENU = [
    Clip('menu_fight', 56, [
        K(0, **FIGHT), K(12, hip=(-.012, -.050, .004), LA=reach(.33, 1.20, .10, 18, twist=36), RA=reach(.22, 1.135, .10, 22, twist=36), R=foot(-.19, 0, 24, .03, 20, 10)),
        K(28, hip=(-.024, -.088, -.004), LA=reach(.31, 1.16, .10, 18, twist=36), RA=reach(.22, 1.10, .10, 22, twist=36), R=foot(-.19, 0, 15, .03, 20, 10)),
        K(40, hip=(-.014, -.054, .0), LA=reach(.325, 1.195, .10, 18, twist=36), RA=reach(.21, 1.13, .10, 22, twist=36), R=foot(-.19, 0, 23, .03, 20, 10)),
    ], loop=True, turn=46, ground=True, step=2, lag=dict(head=2, hand=2), face=[(0, 'focus')]),

    Clip('menu_wire', 240, [
        K(0, **SOAR),
        K(60, tilt=(43, -5, 2), spine=(-6, -31, -2), L=leg(68, 96, 24), R=leg(-8, 46, 38), RA=arm(-52, 30, 46)),
        K(130, tilt=(49, -7, -1), spine=(-2, -29, 1), L=leg(56, 80, 28), R=leg(-20, 30, 42), RA=arm(-62, 22, 36)),
        K(190, tilt=(47, -6, 1), L=leg(60, 84, 26), R=leg(-16, 36, 40), RA=arm(-60, 24, 38)),
    ], loop=True, turn=34, step=4, lag=dict(head=4, hand=4), face=[(0, 'bright')]),

    Clip('menu_watch', 240, [
        K(0, **WATCH),
        K(40, RA=reach(.284, 1.104, .054, 100, twist=34, wrist=46)), K(52, RA=reach(.286, 1.118, .062, 100, twist=34, wrist=38)),
        K(120, hip=(-.010, -.021, -.018), spine=(5, -4, -3), look=(18, 4, -3), RA=reach(.286, 1.120, .062, 100, twist=34, wrist=40)),
        K(160, RA=reach(.284, 1.106, .054, 100, twist=34, wrist=46)), K(172, RA=reach(.286, 1.120, .062, 100, twist=34, wrist=38)),
    ], loop=True, turn=62, ground=True, life=.8, step=4, lag=dict(head=4), face=[(0, 'smile')]),

    Clip('menu_bye', 240, [
        *WAVE(240, 3, BYE),
        K(200, **but(BYE, hip=(0, -.020, .014), spine=(-1, -33, 2), look=(0, -94, -4))),
    ], loop=True, turn=-34, ground=True, life=.8, step=3, lag=dict(head=4), face=[(0, 'bright')]),

    Clip('menu_point', 240, [
        K(0, **POINT),
        K(120, hip=(-.006, -.022, -.028), tilt=(0, 4, 4), spine=(0, 4, -7), head=(2, -4, 8), RA=reach(.10, 1.237, .492, 12, twist=0, wrist=-4)),
    ], loop=True, turn=82, ground=True, life=1, step=4, lag=dict(arm=5, head=4, hand=4), face=[(0, 'bright')]),

    Clip('menu_win', 240, [
        K(0, **WIN),
        K(120, hip=(0, -.018, .022), tilt=(-1, 0, -3), spine=(-6, -4, 6), look=(-8, -14, -6), RA=reach(.045, 1.680, .140, 20, twist=20)),
    ], loop=True, turn=66, ground=True, life=1, step=4, lag=dict(arm=5, head=4, hand=4), face=[(0, 'happy')]),

    Clip('menu_proud', 240, [
        K(0, **PROUD),
        K(120, hip=(0, -.019, .008), tilt=(0, 0, -1), spine=(-3, 0, 2), head=(-1, -2, -2)),
    ], loop=True, turn=74, ground=True, life=1, step=4, lag=dict(arm=5, head=4, hand=4), face=[(0, 'smile')]),
]

CLIPS = GROUND + AIR + WIRE + ATTACK + SKILL + HURT + SHOW + MENU
