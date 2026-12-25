"""服の中の物（ショーツ・T シャツなど）が、上の布の外へ出ていないかを、姿勢ごとに測る。

bash tools/characters/kit/model.sh storm_runner poke [姿勢…]      調べる組は kit.json の cover（外の布・中の物・高さの範囲・横の範囲）

姿勢は、確認の姿勢 rig.POSES の全部と、腰・ひねり・横曲げ・肩を少しずつ動かした姿勢。0 mm を超えたら、布の外へ出ている。
"""
import json
import os
import sys

import numpy as np
from scipy.spatial import cKDTree

NEAR = .012                                                                      # 布の面から、この距離より近い所だけを数える（遠い点は、別の所の面と比べてしまう）
POINTS = 3                                                                       # これより少ない点は、前の開きなどの見間違いが多いので、絵で確かめる


def triangles(F):
    return np.array([(q[0], q[t], q[t + 1]) for q in map(list, F) for t in range(1, len(q) - 1)])


def normals(v, T):
    n = np.cross(v[T[:, 1]] - v[T[:, 0]], v[T[:, 2]] - v[T[:, 0]])
    return n / np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]


class Cover:
    """外の布の、外を向いた面と、中の物の点。"""

    def __init__(s, P, c, rig):
        s.rig, s.P, s.c = rig, P, c
        m = P[c['outer']]
        v, T = np.asarray(m.v, float), triangles(m.f)
        mid, n = v[T].mean(1), normals(v, T)
        lo, hi = c['z']
        s.inner = {}
        for k in c['inner']:
            q = np.asarray(P[k].v, float)
            s.inner[k] = np.nonzero((q[:, 2] > lo) & (q[:, 2] < hi) & (np.abs(q[:, 0]) < c.get('x', 9)))[0]
        core = np.vstack([np.asarray(P[k].v, float)[i] for k, i in s.inner.items()])
        d, i = cKDTree(core).query(mid)
        out = (n * (mid - core[i])).sum(1) > .3 * np.maximum(d, 1e-6)             # 中の物から外を向いた面だけ（裏地や折り返しの内側を除く）
        s.T = T[out & (d < .06) & (np.abs(mid[:, 0]) < c.get('x', 9) + .02) & (mid[:, 2] < hi + .03)]

    def out(s, pose, k):
        """中の点の、布の面からの出っぱり（m。負なら内側）と、面までの横の距離。"""
        M, _ = s.rig.solve(pose)
        t = s.rig.deform(s.P[s.c['outer']], M)
        q = s.rig.deform(s.P[k], M)[s.inner[k]]
        mid, n = t[s.T].mean(1), normals(t, s.T)
        _, i = cKDTree(mid).query(q, k=6)
        o = q[:, None] - mid[i]
        g = (o * n[i]).sum(2)
        a = np.linalg.norm(o - g[..., None] * n[i], axis=2)
        b = np.argmin(a, 1)
        return g[np.arange(len(q)), b], a.min(1)


def sweeps(rig):
    X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
    P = {}
    for d in range(-25, 111, 15):
        P[f'左もも {d}'] = [('UpperLeg.L', X, -d), ('LowerLeg.L', X, max(d, 0) * .8)]
        P[f'右もも {d}・左 {-d // 3}'] = [('UpperLeg.R', X, -d), ('LowerLeg.R', X, max(d, 0) * .8), ('UpperLeg.L', X, d / 3)]
    for d in (-40, -20, 20, 40):
        P[f'ひねり {d}'] = [('Spine', Z, d / 3), ('Chest', Z, d / 3), ('UpperChest', Z, d / 3)]
        P[f'横曲げ {d // 2}'] = [('Spine', Y, d / 5), ('Chest', Y, d / 5)]
        P[f'前後 {d}'] = [('Spine', X, d / 2.5), ('Chest', X, d / 2.5)]
    for d in (30, 60, 90, 120, 150):
        P[f'両腕 {d}'] = rig.raise_arms(d)
    return P


def main():
    folder = os.path.abspath(sys.argv[1])
    os.chdir(folder)
    sys.path.insert(0, folder)
    import build
    import rig
    with open('kit.json') as f:
        cover = json.load(f)['cover']
    P = rig.apply(build.all_parts())
    H = getattr(__import__('balance'), 'HEIGHT', 1)                           # kit.json の範囲は、作るときの枠（身長 1.60 m）で書く
    cover = [dict(c, z=[q * H for q in c['z']], x=c.get('x', 9) * H) for c in cover]
    poses = {n: rig.POSES[n] for n in sys.argv[2:]} or {**{n: p for n, p in rig.POSES.items() if not n.startswith(('look', 'hand_'))}, **sweeps(rig)}
    bad = 0
    for c in cover:
        m = Cover(P, c, rig)
        for k in m.inner:
            r = []
            for n, p in poses.items():
                e, a = m.out(p, k)
                e = np.where(a < NEAR, e, -1)
                i = int(np.argmax(e))
                r.append((e[i] * 1000, n, int((e > 0).sum()), np.asarray(P[k].v)[m.inner[k][i]].round(3).tolist()))
            r.sort(reverse=True)
            n = sum(q[2] >= POINTS for q in r)
            bad += n
            few = sum(0 < q[2] < POINTS for q in r)
            print(f"{c['outer']} の外へ {k} が出る姿勢: {n} / {len(r)}" + (f'（ほかに、{POINTS - 1} 点以下だけの姿勢 {few}。絵で確かめる）' if few else ''))
            for q in r[:max(3, min(n, 10))]:
                print(f'   {q[1]:16s} {q[0]:6.1f} mm  {q[2]:4d} 点  元の位置 {q[3]}')
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
