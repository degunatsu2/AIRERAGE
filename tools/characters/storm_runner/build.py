"""STORM RUNNER の全部の部品を作って Blender に置く。

使い方: blender -b --python-exit-code 1 -P build.py -- [--only 頭,髪…] [--save x.blend] [--shots 種類…] [--out フォルダ]
"""
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np          # noqa: E402
from srkit import *         # noqa: E402
import head as H            # noqa: E402
import eyes as E            # noqa: E402


def head_parts():
    body, I = H.face_mesh()
    ear = H.ear_mesh()
    body.join(ear)
    body.join(ear.mirrored())
    ey = Mesh('SR_Eyes')
    s = E.sclera()
    for side in (1, -1):
        tag = '_L' if side > 0 else '_R'
        for d in [s] + E.eye_parts(side):
            q = Mesh('x')
            q.join(d if side > 0 else d.mirrored())
            for k in ('Blink', 'EyeJoy'):                              # 閉じたまぶたから透けないように、少し奥へ
                q.keys[k + tag] = np.asarray(q.v) + (0, .014, 0)
            if d is not s:                                             # 驚いたときの小さなひとみ
                q.keys['IrisSmall'] = E.shrink(np.asarray(d.v), .74) * (1 if side > 0 else np.array([-1, 1, 1]))
            ey.join(q)
    # まつげと眉は表情で動く
    shapes = {'Blink': (H.CLOSE_TOP, H.CLOSE_TOP, 1.0), 'EyeJoy': (H.JOY, H.JOY, .45), 'EyeWide': (H.WIDE_TOP, H.EYE_BOT, 0.0)}
    lids = {'EyeAngry': (H.ANGRY_TOP, H.ANGRY_BOT, .12), 'EyeSad': (H.SAD_TOP, H.SAD_BOT, .12), 'EyeRelax': (H.RELAX_TOP, H.RELAX_BOT, .15)}
    BR = {'BrowUp': (-5.0, 0, 1.0), 'BrowSad': (.5, 9.0, -.8), 'BrowAngry': (4.0, -8.5, -2.4)}

    def lash(top, bot, drop):
        m = Mesh('lash')
        k = 1 - .9 * min(drop * 2.5, 1)                               # 閉じた目では、目尻の茶色を細く
        for q in [E.lash_band(top, drop)] + E.tufts(top, drop) + [E.lash_side(bot, k), E.lash_lower(bot, k)] + E.spikes_low(bot, k):
            m.join(q)
        return m
    base = lash(H.EYE_TOP, H.EYE_BOT, 0)
    shapes.update(lids)
    lk = {k: np.asarray(lash(*v).v) for k, v in shapes.items()}
    br = E.brow()
    bk = {k: np.asarray(E.brow(*v).v) for k, v in BR.items()}
    for side in (1, -1):
        tag = '_L' if side > 0 else '_R'
        for src, ks in ((base, lk), (br, bk)):
            m = Mesh('x')
            m.join(src)
            for k, p in ks.items():
                m.keys[k + (tag if src is base and k not in lids else '')] = p
            if side < 0:
                q = m.mirrored()
                q.keys = {k: np.asarray(p) * [-1, 1, 1] for k, p in m.keys.items()}
                m = q
            ey.join(m)
    ey.join(E.nose_mark())
    # 口のふちの線（基準は閉じた口）
    ln = E.mouth_line('Closed')
    for k in H.MOUTHS:
        if k != 'Closed':
            ln.keys['Mouth_' + k] = np.asarray(E.mouth_line(k).v)
    q = ln.mirrored()
    q.keys = {k: np.asarray(p) * [-1, 1, 1] for k, p in ln.keys.items()}
    ey.join(ln)
    ey.join(q)
    # 歯と舌。形ごとに (口の開きのうち上の歯の見える割合, 舌の山の頂の割合, 舌の幅の半分)。ない形（い・笑顔など）は、上下の歯をかみ合わせたまま
    te = Mesh('SR_Teeth')
    up, lo, tg = E.teeth(), E.teeth(True), E.tongue()
    for key, show, tip, wide in (('A', .22, .44, .0112), ('E', .30, .50, .0112), ('O', .13, .40, .0074), ('U', .0, .34, .0046),
                                 ('Joy', .20, .52, .0124), ('Sad', .0, .44, .0078), ('Surprise', .15, .36, .0084)):
        top, bot, drop = H.MOUTHS[key][:3]
        zt, zb = H.face_px(0.0, top[0][1])[2], H.face_px(0.0, bot[0][1])[2]
        k = 'Mouth_' + key
        up.keys[k] = np.asarray(up.v) + (0, 0, zt - show * (zt - zb) - E.TEETH_UP)
        lo.keys[k] = E.behind(np.asarray(lo.v) + (0, .0110, zb - .0050 - E.TEETH_LOW), drop, .0060)
        tg.keys[k] = E.tongue_shape(zb + tip * (zt - zb), wide, tip * (zt - zb) + .0040, drop=drop)
    # かみ合わせる形は、できた歯の位置をそのまま形にして、閉じた口では上下に離して唇の裏へ隠す（口の端のすき間から白がのぞかないように）
    for key in H.MOUTHS:
        if key != 'Closed' and 'Mouth_' + key not in up.keys:
            up.keys['Mouth_' + key], lo.keys['Mouth_' + key] = np.asarray(up.v), np.asarray(lo.v)
    up.v, lo.v = [tuple(p) for p in np.asarray(up.v) + (0, 0, .0045)], [tuple(p) for p in np.asarray(lo.v) + (0, .0050, -.0045)]
    for m in (up, lo, tg):
        te.join(m)
    return dict(SR_Body=body, SR_Eyes=ey, SR_Teeth=te)


COLLECTIONS = [('00_REFERENCE', []), ('01_BODY', ['SR_Body', 'SR_Eyes', 'SR_Teeth']),
               ('02_HAIR', ['SR_Hair_Base', 'SR_Hair_Bangs', 'SR_Hair_Ponytail', 'SR_Hair_Strands']),
               ('03_CLOTHING', ['SR_Jacket', 'SR_Shirt', 'SR_Shorts', 'SR_CompressionShorts', 'SR_Socks']),
               ('04_FOOTWEAR', ['SR_Shoe_L', 'SR_Shoe_R']), ('05_RIG', []), ('06_ATTACH_POINTS', []), ('07_LIGHTS_CAMERAS', [])]
LINE = dict(SR_Eyes=0, SR_Teeth=0, SR_Body=.0013, SR_Jacket=.0019, SR_Shorts=.0017, SR_CompressionShorts=.0015, SR_Shoe_L=.0017, SR_Shoe_R=.0017, SR_Socks=.0015, SR_Shirt=.0012, SR_Gear=.0010)


def all_parts(only=None):
    P = {}
    makers = [('head', head_parts)]
    for mod, fn in (('hair', 'hair_parts'), ('jacket', 'jacket_parts'), ('bottoms', 'bottom_parts'), ('shoes', 'shoe_parts'), ('limbs', 'limb_parts')):
        if os.path.exists(os.path.join(HERE, mod + '.py')):
            makers.append((mod, lambda mod=mod, fn=fn: getattr(__import__(mod), fn)()))
    for name, fn in makers:
        if only and name not in only:
            continue
        t = time.time()
        for k, m in fn().items():
            if k in P:
                P[k].join(m)
            else:
                m.name = k
                P[k] = m
        print(f'{name}: {time.time() - t:.1f}s')
    if 'SR_Jacket' in P and 'SR_Body' in P and 'part' in P['SR_Body'].attrs and (not only or 'limbs' in only):
        import limbs
        limbs.fit_cuff(P['SR_Body'], P['SR_Jacket'])
    return P


def main():
    import argparse
    a = argparse.ArgumentParser()
    a.add_argument('--only', default='')
    a.add_argument('--save', default='')
    a.add_argument('--shots', nargs='*', default=[])
    a.add_argument('--out', default='.')
    a.add_argument('--tex', default=os.path.join(HERE, 'textures'))
    a.add_argument('--key', nargs='*', default=[])
    a.add_argument('--samples', type=int, default=6)
    a.add_argument('--poses', nargs='*', default=None, help='rig.POSES の名前（all で全部）。--shots の向きで、名前_向き.png に描く')
    a.add_argument('--pose', default='', help='この姿勢のまま、ふつうの名前で撮る（1_A で、立ち絵と同じゆるく曲げた手）')
    a.add_argument('--faces', nargs='*', default=[], help='rig.FACES の名前（all で全部）')
    a.add_argument('--rig', action='store_true')
    a.add_argument('--follow', action='store_true', help='まわりから撮る向き（t・h）では、光もカメラと一緒に回す（ターンテーブル動画と同じ）')
    a = a.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
    import scene as S
    S.reset()
    P = all_parts([x for x in a.only.split(',') if x])
    cols, objs = {}, []
    a.rig = a.rig or bool(a.pose)
    if a.rig or a.poses is not None:
        import rig
        rig.apply(P)
    else:
        import balance
        balance.settle(P)
    for cn, names in COLLECTIONS:
        cols[cn] = S.collection(cn)
        for n in names:
            if n in P:
                o = S.to_object(P[n], cols[cn], a.tex, LINE.get(n, .0011))
                objs.append(o)
                e = P[n].edges_open()
                print(f'  {n}: 頂点 {len(P[n].v)} 面 {len(P[n].f)} 三角 {sum(len(q) - 2 for q in P[n].f)} 開いた辺 {e[0]} 3 面以上の辺 {e[1]}')
                for k in a.key:
                    nm, v = k.split('=')
                    if o.data.shape_keys and nm in o.data.shape_keys.key_blocks:
                        o.data.shape_keys.key_blocks[nm].value = float(v)
    L = S.lights(cols['07_LIGHTS_CAMERAS'])
    a.light = L
    S.key_dir(L, 16, 38)
    S.setup((640, 640), a.samples)
    import rig
    def face(n):
        for o in objs:
            for k in (o.data.shape_keys.key_blocks if o.data.shape_keys else []):
                if k.name != 'Basis':
                    k.value = rig.FACES[n].get(k.name, 0)
    if not a.key:
        face('smile')                                                 # 立ち絵と比べられるように、ふだんは立ち絵の笑顔で撮る
    if a.rig or a.poses is not None:
        arm = S.armature(cols['05_RIG'], objs)
        arm.hide_render = True
        for p in (list(rig.POSES) if a.poses == ['all'] else a.poses or []):
            S.pose(arm, P, p)
            shots(S, a, p + '_')
        S.pose(arm, P, a.pose or '1_A')
    if a.poses is None and not a.faces:
        shots(S, a)
    for n in (list(rig.FACES) if a.faces == ['all'] else a.faces):
        face(n)
        shots(S, a, 'face_' + n + '_')
    if a.save:
        bpy_save(a.save)


# 気になる所を拡大して見る（'spot'・'spot1'・…）: 横の角度, 上の角度, 見る点 x, y, z, 1 m あたりの画素[, カメラの距離 m]。「;」で区切って並べる
SPOTS = [[float(q) for q in s.split(',')] for s in os.environ.get('SR_SPOT', '30,0,.062,-.100,1.205,20000').split(';')]


def around(S, az, el, target, px_per_m, res, dist=CAM_DIST):
    """target のまわりを横へ az 度、上へ el 度まわった所から見る（el が負なら下から）。"""
    a, e = np.radians(az), np.radians(el)
    t = np.array(target, float)
    p = t + dist * np.array([np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e)])
    return S.camera(f'around_{az}_{el}', tuple(p), tuple(t), res, px_per_m, dist), res


def hand_camera(S, v, size=760, ppm=4300):
    """左手の局所の向き v（指先 T・親指の側 R・甲 N）から、指先を上にして見る。明かりは見る側の左上から当てる。"""
    import handmesh as HM
    from mathutils import Matrix, Vector
    B = np.stack([HM.T, HM.R, HM.N])
    z = np.array(v, float) @ B
    z /= np.linalg.norm(z)
    y = HM.T - z * (HM.T @ z)
    y /= np.linalg.norm(y)
    x = np.cross(y, z)
    c = HM.WRIST + np.array([.052, .008, 0]) @ B
    o = S.camera('hand_' + '_'.join(map(str, v)), tuple(c + z * CAM_DIST), tuple(c), (size, size), ppm, CAM_DIST)
    m = Matrix(np.stack([x, y, z], 1).tolist()).to_4x4()
    m.translation = Vector(((c + z * CAM_DIST) * S.HEIGHT).tolist())
    o.matrix_world = m
    o.data.clip_start, o.data.clip_end = (CAM_DIST - .11) * S.HEIGHT, (CAM_DIST + .11) * S.HEIGHT             # 手前の脚を写さない
    return o, (size, size)


HAND_VIEWS = dict(hpalm=(0, 0, -1), hpalmr=(0, .62, -1), hpalml=(0, -.62, -1), hback=(0, 0, 1), hbackr=(0, .8, 1), hrad=(0, 1, -.05), hulna=(0, -1, 0))
SHOTS = {
    'face': lambda S: (S.camera('c_face', (0, -CAM_DIST, 1.42), (0, 0, 1.42), (900, 900), 3300, CAM_DIST), (900, 900)),
    'face34': lambda S: (S.turn_camera(38, 1.43, 3300, (900, 900)), (900, 900)),
    'faceside': lambda S: (S.turn_camera(90, 1.43, 3000, (900, 900)), (900, 900)),
    'faceback': lambda S: (S.turn_camera(180, 1.43, 3000, (900, 900)), (900, 900)),
    'shoe': lambda S: (S.turn_camera(40, .075, 2700, (900, 700), cz=.45, cx=.10, cy=-.02), (900, 700)),
    'shoeside': lambda S: (S.turn_camera(90, .075, 2700, (900, 700), cx=.10, cy=-.02), (900, 700)),
    'shoein': lambda S: (S.turn_camera(-55, .075, 2700, (900, 700), cz=.45, cx=.10, cy=-.02), (900, 700)),
    'refshoe': lambda S: (S.camera('c_rs', (0, -S.CAM_DIST, S.CAM_Z), (0, 0, S.CAM_Z), (800, 1080), S.PX_PER_M * 4.65, S.CAM_DIST, ((768 - S.IMG_CX) * 4.65, -(1784 - S.IMG_CY) * 4.65)), (800, 1080)),
    'shoezoom': lambda S: (S.turn_camera(40, .075, 8000, (1100, 900), cz=.45, cx=-.07, cy=-.02), (1100, 900)),
    'shoeback': lambda S: (S.turn_camera(200, .075, 2700, (900, 700), cz=.40, cx=.10, cy=-.02), (900, 700)),
    'shoefront': lambda S: (S.camera('c_sf', (.10, -CAM_DIST, 1.0), (.10, 0, 1.0), (900, 700), 2700, CAM_DIST, (0, (.09 - 1.0) * 2700)), (900, 700)),
    'hips': lambda S: (S.turn_camera(30, .78, 1900, (900, 760), cz=.9), (900, 760)),
    'hipsside': lambda S: (S.turn_camera(90, .78, 1900, (900, 760), cz=.9), (900, 760)),
    'hand': lambda S: (S.turn_camera(50, .79, 4000, (900, 760), cz=.9, cx=.37, cy=0), (900, 760)),
    'handfar': lambda S: (S.turn_camera(20, 1.0, 1500, (900, 760), cz=1.1, cx=.42, cy=0), (900, 760)),
    'vback': lambda S: (S.camera('c_vb', (0, CAM_DIST, 1.0), (0, 0, 1.0), (832, 1248), 747.6, CAM_DIST, (416 - 405.5, -(624 - 487))), (832, 1248)),
    'up0': lambda S: (S.turn_camera(0, 1.10, 1600, (1000, 1000), cz=1.1), (1000, 1000)),
    'up34': lambda S: (S.turn_camera(38, 1.10, 1600, (1000, 1000), cz=1.1), (1000, 1000)),
    'up90': lambda S: (S.turn_camera(90, 1.10, 1600, (1000, 1000), cz=1.1), (1000, 1000)),
    'up150': lambda S: (S.turn_camera(150, 1.10, 1600, (1000, 1000), cz=1.1), (1000, 1000)),
    'hipsback': lambda S: (S.turn_camera(150, .78, 1900, (900, 760), cz=.9), (900, 760)),
    'palm': lambda S: (S.turn_camera(-62, .76, 4200, (900, 900), cz=.76, cx=.36), (900, 900)),
    'knee45': lambda S: (S.turn_camera(50, .62, 1500, (1000, 1000), cz=.8), (1000, 1000)),
    'knee90': lambda S: (S.turn_camera(90, .62, 1500, (1000, 1000), cz=.8), (1000, 1000)),
    'lap': lambda S: (S.turn_camera(12, .74, 1500, (1000, 1000), cz=1.1), (1000, 1000)),
    'seat': lambda S: (S.turn_camera(150, .74, 1500, (1000, 1000), cz=.8), (1000, 1000)),
    'arm34': lambda S: (S.turn_camera(30, 1.12, 1300, (1000, 1000), cz=1.1), (1000, 1000)),
    'arm120': lambda S: (S.turn_camera(140, 1.12, 1300, (1000, 1000), cz=1.1), (1000, 1000)),
    'expr': lambda S: (S.camera('c_ex', (0, -CAM_DIST, 1.43), (0, 0, 1.43), (640, 640), 2700, CAM_DIST), (640, 640)),
    'expr40': lambda S: (S.turn_camera(40, 1.43, 2700, (640, 640)), (640, 640)),
    'eye': lambda S: (S.camera('c_ey', (.036, -CAM_DIST, 1.407), (.036, 0, 1.407), (560, 460), 6500, CAM_DIST), (560, 460)),
    'lid': lambda S: (S.camera('c_ld', (.044, -CAM_DIST, 1.406), (.044, 0, 1.406), (560, 460), 26000, CAM_DIST), (560, 460)),
    'lid2': lambda S: (S.camera('c_ld2', (.044 + 2.4, -CAM_DIST + .8, .706), (.044, -.09, 1.406), (560, 460), 26000, CAM_DIST), (560, 460)),
    'low': lambda S: (S.camera('c_lw', (.062, -CAM_DIST, 1.412), (.062, 0, 1.412), (560, 460), 20000, CAM_DIST), (560, 460)),
    'eye60': lambda S: around(S, 60, 0, (.046, -.080, 1.405), 7000, (560, 460)),
    'eye85': lambda S: around(S, 85, 0, (.046, -.080, 1.405), 7000, (560, 460)),
    'eyelow': lambda S: around(S, 0, -38, (.046, -.080, 1.405), 7000, (560, 460)),
    'ear': lambda S: around(S, 82, 0, (.0885, .0085, 1.409), 9000, (560, 640)),
    'ear40': lambda S: around(S, 40, 0, (.0885, .0085, 1.409), 9000, (560, 640)),
    'lips': lambda S: around(S, 88, 0, (0, -.086, 1.362), 14000, (560, 640)),
    'lips60': lambda S: around(S, 60, 0, (0, -.086, 1.362), 14000, (560, 640)),
    'eyelow40': lambda S: around(S, 42, -32, (.046, -.080, 1.405), 7000, (560, 460)),
    'eyehigh': lambda S: around(S, 30, 35, (.046, -.080, 1.405), 7000, (560, 460)),
    'chinlow': lambda S: around(S, 0, -28, (0, -.040, 1.385), 2900, (700, 640)),
    'chinlow40': lambda S: around(S, 40, -28, (0, -.040, 1.385), 2900, (700, 640)),
    'high40': lambda S: around(S, 40, 28, (0, -.040, 1.385), 2900, (700, 640)),
    'chin20': lambda S: around(S, 20, 0, (0, -.040, 1.385), 2900, (700, 640)),
    'neckline': lambda S: around(S, 0, 8, (0, -.05, 1.27), 6000, (900, 700)),
    'neckline40': lambda S: around(S, 40, 8, (0, -.05, 1.27), 6000, (900, 700)),
    'collar30': lambda S: around(S, 30, 0, (.045, -.05, 1.25), 7000, (900, 900)),
    **{f'spot{i or ""}': lambda S, q=q: around(S, *q[:2], q[2:5], q[5], (900, 900), *q[6:7]) for i, q in enumerate(SPOTS)},
    'collar-30': lambda S: around(S, -30, 0, (-.045, -.05, 1.25), 7000, (900, 900)),
    'mouth': lambda S: around(S, 0, 0, (0, -.09, 1.367), 24000, (900, 700)),
    'hem': lambda S: around(S, 20, 4, (.028, -.09, .738), 11000, (900, 700)),
    'thigh': lambda S: around(S, 20, 4, (.080, -.03, .700), 4600, (900, 620)),
    'thighside': lambda S: around(S, 80, 0, (.080, -.02, .715), 4600, (900, 620)),
    'thighback': lambda S: around(S, 200, 4, (.080, 0, .700), 4600, (900, 620)),
    'dorsal': lambda S: around(S, 90, 58, (.377, -.006, .806), 4300, (760, 760)),
    'dorsal2': lambda S: around(S, 50, 40, (.377, -.006, .806), 4300, (760, 760)),
    'dorsal3': lambda S: around(S, 130, 45, (.377, -.006, .806), 4300, (760, 760)),
    'dorsal4': lambda S: around(S, 90, 12, (.377, -.006, .806), 4300, (760, 760)),
    'volar': lambda S: around(S, -115, -20, (.377, -.006, .806), 4300, (760, 760)),
    'volar2': lambda S: around(S, -40, -20, (.377, -.006, .806), 4300, (760, 760)),
    'handfront': lambda S: around(S, 0, 0, (.377, -.006, .806), 4300, (760, 760)),
    'handrear': lambda S: around(S, 180, 0, (.377, -.006, .806), 4300, (760, 760)),
    'lip': lambda S: (S.camera('c_li', (0, -CAM_DIST, 1.359), (0, 0, 1.359), (560, 460), 32000, CAM_DIST), (560, 460)),
    'corner': lambda S: (S.camera('c_mc', (.021, -CAM_DIST, 1.3625), (.021, 0, 1.3625), (560, 460), 32000, CAM_DIST), (560, 460)),
    'mouth': lambda S: (S.camera('c_mo', (0, -CAM_DIST, 1.358), (0, 0, 1.358), (560, 460), 8000, CAM_DIST), (560, 460)),
    'arm90': lambda S: (S.turn_camera(88, 1.05, 1900, (900, 900), cz=1.05), (900, 900)),
    'arm180': lambda S: (S.turn_camera(180, 1.12, 1100, (1100, 800), cz=1.1), (1100, 800)),
    'arm0': lambda S: (S.turn_camera(0, 1.12, 1100, (1100, 800), cz=1.1), (1100, 800)),
    'chest': lambda S: around(S, 0, 0, (0, -.06, 1.180), 3000, (1100, 1000)),
    'chest40': lambda S: around(S, 40, 0, (.03, -.06, 1.180), 3000, (1100, 1000)),
    'chestback': lambda S: around(S, 180, 0, (0, .06, 1.150), 3000, (1100, 1000)),
    'armhole': lambda S: around(S, 0, 0, (.125, -.06, 1.120), 5000, (900, 900)),
    'tips': lambda S: around(S, 0, 0, (.190, .15, 1.330), 3000, (900, 900)),                   # ポニーテールの毛先
    'tips90': lambda S: around(S, 90, 0, (.190, .22, 1.330), 3000, (900, 900)),
    'tips180': lambda S: around(S, 180, 0, (.190, .15, 1.330), 3000, (900, 900)),
    'ref': lambda S: (S.ref_camera(), (IMG_W, IMG_H)),
}
for _a in (0, 45, 90, 135, 180, 225, 270, 315):
    SHOTS[f'h{_a}'] = lambda S, _a=_a: (S.turn_camera(_a, 1.455, 1450, (900, 760)), (900, 760))
    SHOTS[f'p{_a}'] = lambda S, _a=_a: (S.turn_camera(_a, .84, 600, (1000, 1150), cz=1.0), (1000, 1150))
    SHOTS[f'q{_a}'] = lambda S, _a=_a: (S.turn_camera(_a, .89, 560, (1000, 1150), cz=1.0), (1000, 1150))       # 腕を上げた姿勢用。少し引いて、手の先まで入れる
    SHOTS[f't{_a}'] = lambda S, _a=_a: (S.turn_camera(_a, .80, 700, (840, 1248), cz=1.0), (840, 1248))


for _n, _v in HAND_VIEWS.items():
    SHOTS[_n] = lambda S, _v=_v: hand_camera(S, _v)


def shots(S, a, prefix=''):
    for n in a.shots:
        t = time.time()
        cam, res = SHOTS[n](S)
        S.key_dir(a.light, 16 - (float(n[1:]) if a.follow and n[0] in 'th' and n[1:].isdigit() else 0), 38)
        S.render(os.path.join(a.out, prefix + n + '.png'), cam, res, a.samples)
        print(f'shot {n}: {time.time() - t:.1f}s')


def bpy_save(p):
    import bpy
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(p), compress=True)


if __name__ == '__main__':
    main()
