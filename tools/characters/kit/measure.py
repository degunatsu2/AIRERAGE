"""VRM の体・顔・手の比率を測り、目安から外れた所を知らせる（docs/27 の 3 章）。

python3 measure.py モデル.vrm [--body girl|boy|woman|man] [--picture 輪郭の絵.png] [--save-base 基準.json]

- 目安の幅は、市販の 3D モデルをビューワーの画面で見て測った比率（docs/27 の 3 章）。形や絵のデータは使っていない。
- 顔の輪郭は、完成した STORM RUNNER（自作）の輪郭 base_storm_runner.json と比べる。
- 向きは x = 本人の左、y = 上、z = 前（メートル）。VRM 1.0 と 0.x を読める。
"""
import argparse
import json
import os
import struct
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
BASE = os.path.join(HERE, 'base_storm_runner.json')
FINGERS = ('Thumb', 'Index', 'Middle', 'Ring', 'Little')
ANGLES = (0, 30, 45, 60, 75, 90)
LEVELS = np.round(np.arange(-.25, 1.0001, .05), 2)            # 輪郭を比べる高さ（目 = 0、あご先 = 1）
LEG_T = (.36, .55, .75, 1.0, 1.25, 1.5, 1.8)                  # 脚の太さを測る所（股関節 = 0、ひざ = 1、足首 = 2）

# 目安の幅（下限, 上限）。
#   girl  = 10 代の少女。完成した STORM RUNNER と、使ってよい見本の VRM（VRoid の見本・CC0）を、この道具で測った値から決めた。
#   ほか = 閲覧画面で正面から撮った画像を物差しで読んだ値（成人の女性 6 体・成人の男性 6 体・少年 5 体）。読めた項目だけがあり、ない項目は良し悪しを決めずに値だけを出す。
#         男性と少年の脚は、ズボンの上からの太さ。手は girl の値を使う（骨の作りは同じ）。
GIRL = {
    'heads': (5.9, 7.0), 'crown': (1.5, 2.1), 'mouth': (.59, .66), 'nose': (.32, .42), 'nose_out': (.10, .14), 'eye_gap': (1.02, 1.30), 'pupils': (.88, 1.00),
    'iris': (.58, .70), 'jaw_mouth': (.62, .74), 'jaw_half': (.42, .54), 'face_w': (1.80, 2.10), 'shoulder_z': (.765, .805), 'shoulder_w': (.15, .19), 'hip_z': (.555, .63),
    'leg0.36': (9.8, 11.4), 'leg1.0': (5.6, 6.6), 'calf': (6.2, 7.1), 'ankle': (3.0, 4.0), 'hand': (.092, .106), 'palm': (.36, .42), 'thumb_root': (.36, .41), 'thumb_len': (.66, .78), 'little': (.82, .90),
}
HAND = {k: GIRL[k] for k in ('palm', 'thumb_root', 'thumb_len', 'little')}
BODY = {
    'girl': GIRL,
    'woman': {**HAND, 'heads': (7.1, 8.1), 'crown': (1.4, 1.75), 'mouth': (.55, .63), 'eye_gap': (.95, 1.35), 'pupils': (.80, .95), 'iris': (.54, .70),
              'shoulder_z': (.78, .82), 'shoulder_w': (.12, .15), 'hip_z': (.625, .665), 'leg0.36': (8.6, 10.8), 'leg1.0': (5.2, 6.0), 'calf': (5.3, 6.3), 'ankle': (2.7, 3.7)},
    'man': {**HAND, 'heads': (7.5, 8.5), 'crown': (1.4, 1.75), 'mouth': (.58, .67), 'eye_gap': (.78, 1.10), 'pupils': (.75, .91), 'iris': (.38, .50),
            'shoulder_z': (.78, .81), 'shoulder_w': (.175, .22), 'hip_z': (.60, .63), 'leg1.0': (5.3, 6.6), 'calf': (5.4, 6.8)},
    'boy': {**HAND, 'heads': (6.7, 7.7), 'crown': (1.4, 1.9), 'mouth': (.57, .64), 'eye_gap': (1.0, 1.43), 'pupils': (.77, .97), 'iris': (.46, .70),
            'shoulder_z': (.765, .80), 'shoulder_w': (.155, .19), 'hip_z': (.57, .62), 'leg1.0': (5.8, 6.6), 'calf': (5.9, 6.7)},
}

ITEMS = [
    ('heads', '頭身（身長 ÷ 頭の高さ）', '頭の大きさ。大きいときは頭ごと縮める（balance.py の HEAD）'),
    ('crown', '目から頭のてっぺん ÷ 目からあご', '頭のてっぺんが高い（balance.py の CROWN）'),
    ('mouth', '口の高さ（目 0・あご先 1）', '口の位置（head.py の MOUTH_DY）'),
    ('nose', '鼻の先の高さ（目 0・あご先 1）', '鼻の先の位置（head.py の NOSE_TIP）。高すぎると、横顔で鼻の下が間延びする'),
    ('nose_out', '鼻の出っぱり ÷ 目からあご', '鼻の高さ（head.py の _NOSE_H）'),
    ('eye_gap', '目と目の間 ÷ 目の幅', '目の間隔（head.py の EYE_IN_H・EYE_WX）'),
    ('pupils', 'ひとみの間隔 ÷ 目からあご', '目の間隔（head.py の EYE_IN_H）'),
    ('iris', '虹彩の幅 ÷ 目の幅', '黒目の大きさ（head.py の IRIS_R）'),
    ('jaw_mouth', '口の高さの顔の幅 ÷ いちばん広い所', 'あごの細さ（head.py の _W）。小さいと、とがって見える'),
    ('jaw_half', '口とあご先の中間の幅 ÷ いちばん広い所', 'あごの先（head.py の _W）。小さいと、とがって見える'),
    ('face_w', '顔のいちばん広い所 ÷ 目からあご', '顔の幅（head.py の _W）'),
    ('shoulder_z', '肩の関節の高さ ÷ 身長', '肩の関節（rig.py の SHO）。低いと、腕を上げたときに肩が下がって見える'),
    ('shoulder_w', '左右の肩の関節の間 ÷ 床から目', '肩幅（rig.py の SHO）'),
    ('hip_z', '股関節の高さ ÷ 床から目', '脚の長さ（rig.py の HIP）'),
    ('leg0.36', '太もも（すその下）の幅 [床から目 = 100]', '脚の太さ（limbs.py の _LEG）。細いと、脚が長く見える'),
    ('leg1.0', 'ひざの幅 [床から目 = 100]', '脚の太さ（limbs.py の _LEG）'),
    ('calf', 'ふくらはぎのいちばん太い所 [床から目 = 100]', '脚の太さ（limbs.py の _LEG）'),
    ('ankle', '足首の幅 [床から目 = 100]', '足首（limbs.py の _LEG）。靴下や靴で隠れていれば、気にしない'),
    ('hand', '手の長さ（手首から中指の先）÷ 床から目', '手の大きさ（handmesh.py の _J）'),
    ('palm', '手のひらの幅 ÷ 手の長さ', '手のひらの幅（handmesh.py の _bodies）'),
    ('thumb_root', '手首から親指の付け根の関節 ÷ 手の長さ', '親指の付け根（handmesh.py の _J）。小さいと、付け根が低く見える'),
    ('thumb_len', '手首から親指の先（骨に沿って）÷ 手の長さ', '親指の長さ（handmesh.py の _J）'),
    ('little', '手首から小指の先 ÷ 手の長さ', '小指の長さ（handmesh.py の _J）'),
]


class Model:
    """VRM を読み、元の姿勢の点（世界の座標）・面・材質・骨ごとの重みを持つ。"""

    def __init__(self, path):
        with open(path, 'rb') as f:
            magic, _, _, n, _ = struct.unpack('<4sIIII', f.read(20))
            if magic != b'glTF':
                raise SystemExit('VRM（glb）ではない: ' + path)
            g = self.g = json.loads(f.read(n))
            size, _ = struct.unpack('<II', f.read(8))
            self.bin = f.read(size)
        self.nodes = g['nodes']
        self.parent = {c: i for i, q in enumerate(self.nodes) for c in q.get('children', [])}
        self.world = {}
        x = g['extensions']
        self.old = 'VRMC_vrm' not in x
        hb = (x.get('VRMC_vrm') or x['VRM'])['humanoid']['humanBones']
        if self.old:
            hb = {b['bone']: b for b in hb}
            for s in ('left', 'right'):                                        # 0.x の親指は、名前が 1 つずつずれている
                for a, b in (('ThumbMetacarpal', 'ThumbProximal'), ('ThumbProximal', 'ThumbIntermediate')):
                    if s + b in hb:
                        hb.setdefault('_' + s + a, hb[s + b])
                for a in ('ThumbMetacarpal', 'ThumbProximal'):
                    if '_' + s + a in hb:
                        hb[s + a] = hb.pop('_' + s + a)
        self.bone = {k: b['node'] for k, b in hb.items()}
        self.turn = np.diag([-1.0, 1.0, -1.0]) if self.old else np.eye(3)       # 0.x は後ろ向き
        self.part = []                                                          # (材質, 点, 三角, 骨の番号, 重み)
        for i, q in enumerate(self.nodes):
            if 'mesh' in q:
                self._mesh(q, i)

    def _matrix(self, i):
        if i not in self.world:
            q = self.nodes[i]
            if 'matrix' in q:
                m = np.array(q['matrix'], float).reshape(4, 4).T
            else:
                x, y, z, w = q.get('rotation', (0, 0, 0, 1))
                r = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                              [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
                m = np.eye(4)
                m[:3, :3], m[:3, 3] = r * np.array(q.get('scale', (1, 1, 1))), q.get('translation', (0, 0, 0))
            self.world[i] = (self._matrix(self.parent[i]) if i in self.parent else np.eye(4)) @ m
        return self.world[i]

    def _read(self, i):
        a = self.g['accessors'][i]
        t = {5120: 'i1', 5121: 'u1', 5122: 'i2', 5123: 'u2', 5125: 'u4', 5126: 'f4'}[a['componentType']]
        n = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]
        if 'bufferView' not in a:
            return np.zeros((a['count'], n))
        v = self.g['bufferViews'][a['bufferView']]
        o, w = v.get('byteOffset', 0) + a.get('byteOffset', 0), np.dtype(t).itemsize * n
        s = v.get('byteStride', w)
        raw = np.frombuffer(self.bin, 'u1', s * (a['count'] - 1) + w, o)
        d = np.lib.stride_tricks.as_strided(raw, (a['count'], w), (s, 1)).copy().view(t).reshape(a['count'], n)
        return d.astype(float) / np.iinfo(t).max if a.get('normalized') else d

    def _mesh(self, q, i):
        skin = self.g['skins'][q['skin']] if 'skin' in q else None
        if skin:
            ibm = self._read(skin['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)
            M = np.stack([self._matrix(j) @ b for j, b in zip(skin['joints'], ibm)])
            joint = np.array(skin['joints'])
        for p in self.g['meshes'][q['mesh']]['primitives']:
            v = self._read(p['attributes']['POSITION']).astype(float)
            h = np.c_[v, np.ones(len(v))]
            if skin:
                J, W = self._read(p['attributes']['JOINTS_0']).astype(int), self._read(p['attributes']['WEIGHTS_0']).astype(float)
                W = W / np.maximum(W.sum(1, keepdims=True), 1e-9)
                v = np.einsum('nk,nkij,nj->ni', W, M[J], h)[:, :3]
                J = joint[J]
            else:
                v, J, W = (h @ self._matrix(i).T)[:, :3], np.full((len(v), 1), i), np.ones((len(v), 1))
            f = self._read(p['indices']).reshape(-1, 3).astype(int)
            f = f[np.any(f != f[:, :1], 1)]
            used, k = np.unique(f, return_inverse=True)                         # 頂点の配列を材質どうしで共有しているモデルがある
            v, J, W, f = v[used], J[used], W[used], k.reshape(-1, 3)
            name = self.g['materials'][p['material']]['name'] if 'material' in p else ''
            self.part.append((name, v @ self.turn.T, f, J, W))

    def at(self, bone):
        return self.turn @ self._matrix(self.bone[bone])[:3, 3]

    def below(self, *bones):
        """骨と、その下に付く人型でない骨の番号（髪の揺れ骨などの、ほかの人型の骨は含めない）。"""
        stop = set(self.bone.values())
        out, todo = set(), [self.bone[b] for b in bones if b in self.bone]
        while todo:
            i = todo.pop()
            out.add(i)
            todo += [c for c in self.nodes[i].get('children', []) if c not in stop]
        return out

    def share(self, part, nodes):
        """点ごとの、指定した骨に付いて動く割合。"""
        return (np.isin(part[3], list(nodes)) * part[4]).sum(1)


def weld(v, f):
    """同じ位置の点をまとめる。"""
    _, i, k = np.unique(np.round(v / 2e-5).astype(np.int64), axis=0, return_index=True, return_inverse=True)
    k = k.ravel()[f]
    return v[i], k[(k[:, 0] != k[:, 1]) & (k[:, 1] != k[:, 2]) & (k[:, 2] != k[:, 0])]


def holes(v, f):
    """面の片側にしかない辺をたどった輪（目と口の穴）。"""
    e = np.sort(np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1)
    u, n = np.unique(e, axis=0, return_counts=True)
    nb = {}
    for a, b in u[n == 1]:
        nb.setdefault(a, []).append(b)
        nb.setdefault(b, []).append(a)
    seen, out = set(), []
    for s in nb:
        if s in seen:
            continue
        todo, ring = [s], []
        while todo:
            a = todo.pop()
            if a in seen:
                continue
            seen.add(a)
            ring.append(a)
            todo += nb[a]
        if len(ring) > 7:
            out.append(np.array(ring))
    return out


def cut(v, f, y):
    """水平に切った線分 (n, 2 端, 3)。"""
    p = v[f]
    q = p[(p[..., 1].min(1) < y) & (p[..., 1].max(1) > y)]
    out = []
    for a, b in ((0, 1), (1, 2), (2, 0)):
        d = q[:, b, 1] - q[:, a, 1]
        t = np.where(np.abs(d) > 1e-12, (y - q[:, a, 1]) / np.where(np.abs(d) > 1e-12, d, 1), -1)
        out.append(np.where(((t >= 0) & (t <= 1))[:, None], q[:, a] + (q[:, b] - q[:, a]) * t[:, None], np.nan))
    return np.stack(out, 1)


def measure(m):
    r, eyes_ = {}, {}
    head = m.below('head')
    allv = np.vstack([p[1] for p in m.part])
    floor = allv[:, 1].min()
    eye0 = (m.at('leftEye') + m.at('rightEye')) / 2 if 'leftEye' in m.bone else m.at('head') + (0, .07, .05)
    # 顔の肌: 目の骨の近くに穴のある、頭に付いた材質（線のない材質 _NoLine は、元の材質とまとめる）
    best = None
    names = {p[0].replace('_NoLine', '') for p in m.part}
    for n in names:
        q = [p for p in m.part if p[0].replace('_NoLine', '') == n]
        v, f, k, s = [], [], 0, []
        for p in q:
            v.append(p[1])
            f.append(p[2] + k)
            s.append(m.share(p, head))
            k += len(p[1])
        v, f, s = np.vstack(v), np.vstack(f), np.concatenate(s)
        if s.max() < .9:
            continue
        w, g = weld(v, f)
        for h in holes(w, g):
            c = (w[h].min(0) + w[h].max(0)) / 2
            wd = np.ptp(w[h][:, 0])
            if abs(c[1] - eye0[1]) < .035 and .015 < abs(c[0]) < .07 and .015 < wd < .06 and c[2] > eye0[2] - .02:
                eyes_.setdefault(n, []).append(w[h])
        tall = np.ptp(v[s > .6][:, 1])                                          # 目のまわりの部品（まつげなど）と取り違えないように、いちばん縦に大きい物を選ぶ
        if n in eyes_ and (best is None or tall > best[-1]):
            best = (v, f, s, n, w, g, tall)
    if best is None:
        raise SystemExit('顔の網（目の穴のある材質）が見つからない')
    v, f, s, name, w, g, _ = best
    hole = max((h for h in eyes_[name] if h[:, 0].mean() > 0), key=lambda h: np.ptp(h[:, 0]))
    lo, hi = hole.min(0), hole.max(0)
    eye = np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, hi[2]])
    skull = v[s > .60]
    fr = skull[np.abs(skull[:, 0]) < .004]
    fr = fr[(fr[:, 2] > eye[2] - .035) & (fr[:, 1] < eye[1])]
    chin = fr[np.argmin(fr[:, 1])]                                               # 正面から見た、あごのいちばん下
    U = eye[1] - chin[1]
    only = {m.bone['head']}                                                      # 揺れる髪（ポニーテールなど）は、頭の高さに入れない
    top = max(p[1][m.share(p, only) > .5][:, 1].max() for p in m.part if (m.share(p, only) > .5).any())
    r['crown'], r['heads'] = (top - eye[1]) / U, (top - floor) / (top - chin[1])
    mouths = [h for h in (w[q] for q in holes(w, g)) if abs((h[:, 0].min() + h[:, 0].max()) / 2) < .004 and chin[1] < h[:, 1].mean() < eye[1] - .2 * U and .012 < np.ptp(h[:, 0]) < .08]
    mid = [h[np.argsort(np.abs(h[:, 0]))[:4], 1].mean() for h in mouths]
    r['mouth'] = (eye[1] - mid[0]) / U if mid else np.nan
    ns = fr[(fr[:, 1] < eye[1] - .15 * U) & (fr[:, 1] > eye[1] - .55 * U)]
    tip = ns[np.argmax(ns[:, 2])]
    r['nose'] = (eye[1] - tip[1]) / U
    my = mid[0] if mid else eye[1] - .59 * U
    lip = fr[np.abs(fr[:, 1] - (my + .10 * U)) < .06 * U]
    r['nose_out'] = (tip[2] - np.interp(tip[1], *zip(*sorted([(eye[1] + .10 * U, fr_z(skull, eye[1] + .10 * U)), (my + .10 * U, lip[:, 2].max() if len(lip) else tip[2])])))) / U
    ew = hi[0] - lo[0]
    r['eye_gap'], r['eye_w'] = 2 * lo[0] / ew, ew / U
    look = m.below('leftEye') if 'leftEye' in m.bone else set()
    clear = {q['name'] for q in m.g['materials'] if q.get('alphaMode') == 'BLEND'}     # 透明な角膜は、虹彩より一回り大きい
    ir = [p[1][m.share(p, look) > .75] for p in m.part if look and p[0] not in clear and (m.share(p, look) > .75).any()]
    if ir:
        q = np.vstack(ir)
        q = q[np.abs(q[:, 1] - eye[1]) < .003]
        r['pupils'] = 2 * (q[:, 0].min() + q[:, 0].max()) / 2 / U
        r['iris'] = np.ptp(q[:, 0]) / ew
    wide = lambda y: np.nanmax(np.abs(cut(v, f, y)[..., 0]))
    ys = np.linspace(chin[1] + .1 * U, eye[1] + .25 * U, 24)
    ears = lambda y: half_width(v, f, y, chin[2])
    W = max(ears(y) for y in ys)
    r['jaw_mouth'], r['jaw_half'], r['face_w'] = ears(my) / W, ears((my + chin[1]) / 2) / W, 2 * W / U
    # 体
    E = eye[1] - floor
    r['_height'], r['_eye'], r['_U'] = top - floor, E, U
    sh, hip, kn, an = (m.at(k) for k in ('leftUpperArm', 'leftUpperLeg', 'leftLowerLeg', 'leftFoot'))
    r['shoulder_z'], r['shoulder_w'], r['hip_z'] = (sh[1] - floor) / (top - floor), 2 * abs(sh[0]) / E, (hip[1] - floor) / E
    leg = m.below('leftUpperLeg', 'leftLowerLeg', 'leftFoot')
    L = []
    for p in m.part:
        k = m.share(p, leg) > .5
        t = p[2][k[p[2]].all(1)]
        if len(t):
            L.append((p[1], t))
    def leg_w(t):
        y = hip[1] + (kn[1] - hip[1]) * t if t <= 1 else kn[1] + (an[1] - kn[1]) * (t - 1)
        c = np.vstack([cut(a, b, y) for a, b in L]).reshape(-1, 3) if L else np.zeros((0, 3))
        c = c[np.isfinite(c[:, 0])]
        return np.ptp(c[:, 0]) / E * 100 if len(c) else np.nan
    for t in LEG_T:
        r[f'leg{t}'] = leg_w(t)
    r['calf'], r['ankle'] = np.nanmax([leg_w(t) for t in np.linspace(1.15, 1.6, 10)]), leg_w(1.8)
    # 手
    side = 'left'
    hand = m.at(side + 'Hand')
    tips = {}
    for k in FINGERS:
        last = m.below(side + k + 'Distal')
        joint = m.at(side + k + 'Distal') if side + k + 'Distal' in m.bone else None
        if joint is None:
            continue
        q = np.vstack([p[1][m.share(p, last) > .6] for p in m.part if (m.share(p, last) > .6).any()] or [joint[None]])
        prev = m.at(side + k + ('Proximal' if k == 'Thumb' else 'Intermediate'))
        d = (joint - prev) / np.linalg.norm(joint - prev)
        tips[k] = joint + d * max(((q - joint) @ d).max(), 0)
    if 'Middle' in tips:
        H = np.linalg.norm(tips['Middle'] - hand)
        r['hand'], r['little'] = H / E, np.linalg.norm(tips['Little'] - hand) / H
        ax = (tips['Middle'] - hand) / H
        flesh = m.below(side + 'Hand', side + 'IndexProximal', side + 'LittleProximal', side + 'MiddleProximal', side + 'RingProximal')
        q = np.vstack([p[1][m.share(p, flesh) > .7] for p in m.part if (m.share(p, flesh) > .7).any()])
        t = (q - hand) @ ax / H
        across = m.at(side + 'IndexProximal') - m.at(side + 'LittleProximal')
        across = across - ax * (across @ ax)
        across /= np.linalg.norm(across)
        q = q[(t > .40) & (t < .48)]
        r['palm'] = np.ptp(q @ across) / H if len(q) else np.nan
        a, b, c = (m.at(side + 'Thumb' + k) for k in ('Metacarpal', 'Proximal', 'Distal'))
        r['thumb_root'] = np.linalg.norm(b - hand) / H
        r['thumb_len'] = (np.linalg.norm(a - hand) + np.linalg.norm(b - a) + np.linalg.norm(c - b) + np.linalg.norm(tips['Thumb'] - c)) / H
    r['_contour'] = contour(v[:], f[(s[f] > .6).all(1)], eye, chin, U)
    r['_leg'] = [leg_w(t) for t in np.linspace(.3, 1.8, 16)]
    return r


def fr_z(skull, y):
    q = skull[(np.abs(skull[:, 1] - y) < .004) & (np.abs(skull[:, 0]) < .006)]
    return q[:, 2].max() if len(q) else np.nan


def half_width(v, f, y, front):
    """顔の幅の半分。耳を除くため、前半分の、奥へ向かって広がりきった所まで。"""
    c = cut(v, f, y).reshape(-1, 3)
    c = c[np.isfinite(c[:, 0])]
    c = c[(c[:, 2] > front - .078) & (c[:, 0] > 0)]
    return c[:, 0].max() if len(c) else np.nan


def contour(v, f, eye, chin, U):
    """斜めから見た奥の側の輪郭（0 度は、本人の左の輪郭）。目 = 0・あご先 = 1 の高さごとの出っぱりを、目からあごの長さで割る。"""
    out = {}
    for a in ANGLES:
        c, s = np.cos(np.radians(a)), np.sin(np.radians(a))
        q = np.stack([v[:, 2] * s + (v[:, 0] if a == 0 else -v[:, 0]) * c, v[:, 1]], 1)
        row = []
        for t in LEVELS:
            y = eye[1] - t * U
            p = q[f]
            p = p[(p[..., 1].min(1) <= y) & (p[..., 1].max(1) >= y)]
            b = -1e9
            for i, j in ((0, 1), (1, 2), (2, 0)):
                d = p[:, j, 1] - p[:, i, 1]
                k = np.abs(d) > 1e-12
                w = (y - p[k, i, 1]) / d[k]
                ok = (w >= 0) & (w <= 1)
                if ok.any():
                    b = max(b, (p[k][ok, i, 0] + (p[k][ok, j, 0] - p[k][ok, i, 0]) * w[ok]).max())
            row.append(b)
        row = np.array(row)
        row = np.where(row < -1, np.nan, row)
        ref = np.interp(.85, LEVELS, row)
        out[str(a)] = ((row - ref) / U).round(4).tolist()
    return out


def picture(path, r, base):
    """輪郭を、基準（赤）と重ねて描く。"""
    import cv2
    K, W, H = 330, 300, 470
    tiles = []
    for a in ANGLES:
        im = np.full((H, W, 3), 245, np.uint8)
        for q, col, th in ((base['_contour'][str(a)], (90, 90, 230), 2), (r['_contour'][str(a)], (40, 40, 40), 2)):
            p = [(int(70 + x * K), int(60 + (t + .25) * K * .95)) for x, t in zip(q, LEVELS) if x is not None and np.isfinite(x)]
            cv2.polylines(im, [np.array(p, np.int32)], False, col, th, cv2.LINE_AA)
        cv2.putText(im, f'{a} deg', (10, 28), 0, .7, (60, 60, 60), 2, cv2.LINE_AA)
        tiles.append(im)
    cv2.imwrite(path, np.hstack(tiles))


def main():
    a = argparse.ArgumentParser()
    a.add_argument('vrm')
    a.add_argument('--body', default='girl', choices=list(BODY))
    a.add_argument('--picture', default='')
    a.add_argument('--save-base', default='')
    a = a.parse_args()
    r = measure(Model(a.vrm))
    if a.save_base:
        keep = {k: (round(float(x), 4) if not isinstance(x, (dict, list)) else x) for k, x in r.items()}
        with open(a.save_base, 'w') as f:
            json.dump(keep, f, indent=0)
        print('基準を書いた', a.save_base)
    base = json.load(open(BASE)) if os.path.exists(BASE) else None
    lim = BODY[a.body]
    print(f"{os.path.basename(a.vrm)}  身長 {r['_height']:.3f} m・床から目 {r['_eye']:.3f} m・目からあご {r['_U'] * 1000:.1f} mm   目安: {a.body}")
    bad = 0
    pad = lambda t, n: t + ' ' * max(n - sum(2 if ord(c) > 0x2000 else 1 for c in t), 0)
    for k, name, hint in ITEMS:
        x = r.get(k, np.nan)
        ref = f"  STORM RUNNER {base[k]:.3f}" if base and k in base else ''
        if k not in lim:
            print('   - ' + pad(name, 48) + f'{x:8.3f}   目安なし{ref}')
            continue
        lo, hi = lim[k]
        ok = np.isfinite(x) and lo <= x <= hi
        bad += not ok
        print('  ' + ('OK ' if ok else '外 ') + pad(name, 48) + f'{x:8.3f}   目安 {lo:g}〜{hi:g}{ref}' + ('' if ok else '   → ' + hint))
    if base:
        print('顔の輪郭（STORM RUNNER との差。目からあごの長さを 1 として、いちばん大きい差と、その高さ）')
        for q in ANGLES:
            d = np.array(r['_contour'][str(q)], float) - np.array([np.nan if x is None else x for x in base['_contour'][str(q)]], float)
            i = int(np.nanargmax(np.abs(d)))
            print(f'  {q:3d} 度: 平均 {np.nanmean(np.abs(d)):.3f}・最大 {d[i]:+.3f}（高さ {LEVELS[i]:.2f}）' + ('' if np.nanmax(np.abs(d)) < .06 else '   ← 形が大きく違う。絵（--picture）で確かめる'))
        if a.picture:
            picture(a.picture, r, base)
    print(f'目安の外: {bad} 項目')
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
