"""動きの下見の絵（docs/27 の 12 章）。形の面にまいた点を骨で動かして、試合のカメラと同じ横から描く。Blender を使わないので、1 コマ 0.1 秒ほど。

形・重み・色は一度だけ組み立てて（約 20 秒）、作業フォルダに残す。形の元のファイルが変わったら、作り直す。
"""
import hashlib
import os
import sys

import cv2
import numpy as np

POINTS = 170000
LIGHT = np.array([-.38, .74, -.55])                                              # 光の来る方（画面の右・上・奥）。左上の手前から
EDGE = .22
BACK = (160, 172, 170)                                                           # 背景（BGR）


class Cloud:
    """面にまいた点: 元の位置・法線・明るい色・影の色・部品の番号・骨の重み。"""

    def __init__(s, d):
        s.p, s.n, s.lit, s.shade, s.part, s.W = (d[k] for k in ('p', 'n', 'lit', 'shade', 'part', 'W'))
        s.bones = [str(b) for b in d['bones']]

    @staticmethod
    def load(kit):
        """kit は kit.Kit。作業フォルダの下見用のファイルを読む（なければ作る）。"""
        src = sorted(f for f in os.listdir(kit.dir) if f.endswith(('.py', '.npz')) and f not in ('motions.py', 'export.py', 'vrm.py', 'scene.py'))
        h = hashlib.sha1()
        for f in src:
            with open(os.path.join(kit.dir, f), 'rb') as g:
                h.update(g.read())
        path = os.path.join(kit.work, f'cloud_{h.hexdigest()[:10]}.npz')
        if not os.path.exists(path):
            _build(kit, path)
        with np.load(path) as d:
            return Cloud({k: d[k] for k in d.files})

    def place(s, M):
        """骨の行列（元の位置 → 動いた位置の 4×4）で動かした、点と法線。"""
        A = np.stack([np.asarray(M[b])[:3].ravel() for b in s.bones]).astype(np.float32)
        T = (s.W @ A).reshape(-1, 3, 4)
        p = np.einsum('nij,nj->ni', T[:, :, :3], s.p) + T[:, :, 3]
        n = np.einsum('nij,nj->ni', T[:, :, :3], s.n)
        return p, n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def _build(kit, path):
    here = os.getcwd()
    os.chdir(kit.dir)
    sys.path.insert(0, kit.dir)
    try:
        import build
        import rig
        P = rig.apply(build.all_parts())
    finally:
        os.chdir(here)
    tex = os.path.join(os.path.dirname(kit.dir), '..', '..', kit.c['unity'], 'Textures')
    rng = np.random.default_rng(7)
    bones = list(rig.BONES)
    tris = []
    for k, m in P.items():
        v = np.asarray(m.v, float)
        q = [(f[0], f[t], f[t + 1], u[0], u[t], u[t + 1], g) for f, u, g in zip(m.f, m.uv, m.m) for t in range(1, len(f) - 1) if 'Cornea' not in m.mats[g]]
        T = np.array([x[:3] for x in q])
        U = np.array([x[3:6] for x in q], float)
        tris.append((k, m, v, T, U, np.array([x[6] for x in q]), np.linalg.norm(np.cross(v[T[:, 1]] - v[T[:, 0]], v[T[:, 2]] - v[T[:, 0]]), axis=1) / 2))
    total = sum(t[6].sum() for t in tris)
    out = {k: [] for k in ('p', 'n', 'lit', 'shade', 'part', 'W')}
    images = {}

    def image(mat, kind):
        f = os.path.join(tex, f"T_{mat[2:]}_{kind}.png")
        if f not in images:
            images[f] = cv2.imread(f) if os.path.exists(f) else None
        return images[f]
    for i, (k, m, v, T, U, G, A) in enumerate(tris):
        c = max(200, int(POINTS * A.sum() / total))
        t = rng.choice(len(T), c, p=A / A.sum())
        r1, r2 = np.sqrt(rng.random(c)), rng.random(c)
        b = np.stack([1 - r1, r1 * (1 - r2), r1 * r2], 1)
        n = np.asarray(m.normals() if m.n is None else m.n, float)
        w = np.zeros((len(v), len(bones)), np.float32)
        for j, x in m.groups.items():
            w[:, bones.index(j)] = x
        mix = lambda a: np.einsum('nk,nkj->nj', b, a[T[t]])
        uv = np.einsum('nk,nkj->nj', b, U[t])
        lit = np.full((c, 3), 200, np.uint8)
        shade = np.full((c, 3), 140, np.uint8)
        for g, name in enumerate(m.mats):
            on = G[t] == g
            for a, kind in ((lit, 'BaseColor'), (shade, 'ShadeColor')):
                im = image(name, kind)
                im = image(name, 'BaseColor') if im is None else im
                if im is not None and on.any():
                    H, Wd = im.shape[:2]
                    a[on] = im[np.clip(((1 - uv[on, 1]) * H).astype(int), 0, H - 1), np.clip((uv[on, 0] * Wd).astype(int), 0, Wd - 1)]
        for key, a in (('p', mix(v)), ('n', mix(n)), ('lit', lit), ('shade', shade), ('part', np.full(c, i, np.uint8)), ('W', mix(w))):
            out[key].append(a)
    d = {k: np.concatenate(a) for k, a in out.items()}
    d['p'], d['n'], d['W'] = (d[k].astype(np.float32) for k in ('p', 'n', 'W'))
    d['p'] = d['p'].astype(np.float32)
    np.savez(path, bones=np.array(bones), **d)


def view(p, turn):
    """右を向いて turn 度だけカメラの側へ向いたときの、画面の (右, 上, 奥)。"""
    t = np.radians(turn)
    return np.stack([-p[:, 1] * np.cos(t) + p[:, 0] * np.sin(t), p[:, 2], p[:, 1] * np.sin(t) + p[:, 0] * np.cos(t)], 1)


def picture(cloud, M, turn=20, size=(300, 340), ppm=165, at=(0, .80), up=2, spin=0.0, back=None):
    """1 コマの絵（BGR）。at は絵の真ん中に来る所（画面の右・上の m）、ppm は 1 m あたりの画素、spin は画面の上での回転（度。反時計回り）。"""
    p, n = cloud.place(M)
    p, n = view(p, turn), view(n, turn)
    if spin:
        c, q = np.cos(np.radians(spin)), np.sin(np.radians(spin))
        R = np.array([[c, -q], [q, c]])
        o = np.array([0, .80])
        p[:, :2] = (p[:, :2] - o) @ R.T + o
        n[:, :2] = n[:, :2] @ R.T
    k = ppm * up
    W, H = size[0] * up, size[1] * up
    x = np.floor(W / 2 + (p[:, 0] - at[0]) * k).astype(int)
    y = np.floor(H / 2 - (p[:, 1] - at[1]) * k).astype(int)
    on = (n[:, 2] < .12) & (x > 0) & (y > 0) & (x < W - 2) & (y < H - 2)
    x, y, z = x[on], y[on], p[on, 2]
    lit = (n[on] @ (LIGHT / np.linalg.norm(LIGHT))) > EDGE
    col = np.where(lit[:, None], cloud.lit[on], cloud.shade[on])
    o = np.argsort(-z, kind='stable')
    im = np.empty((H, W, 3), np.uint8)
    im[:] = BACK if back is None else back                                       # back は、体の後ろに置く絵（up 倍の大きさ）
    far = np.full((H, W), 9.0, np.float32)
    x, y, z, col = x[o], y[o], z[o], col[o]
    # 点の間の穴をふさぐため、2×2 画素に置く（奥から順に書くので、手前が残る）
    i = (y[:, None] + np.array([0, 0, 1, 1])) * W + x[:, None] + np.array([0, 1, 0, 1])
    im.reshape(-1, 3)[i.ravel()] = np.repeat(col, 4, 0)
    far.reshape(-1)[i.ravel()] = np.repeat(z, 4)
    # 点の間から奥が見えている画素（まわりのほとんどが手前）を、いちばん手前の隣で埋める
    for _ in range(2):
        q = np.pad(far, 1, constant_values=9.0)
        N = np.stack([q[1 + a:H + 1 + a, 1 + b:W + 1 + b] for a in (-1, 0, 1) for b in (-1, 0, 1) if a or b])
        near = N.min(0)
        hole = (far - near > .02) & ((N < near + .05).sum(0) >= 5)
        j = N.argmin(0)
        o = np.array([(a, b) for a in (-1, 0, 1) for b in (-1, 0, 1) if a or b])
        hy, hx = np.nonzero(hole)
        k = o[j[hy, hx]]
        im[hy, hx], far[hy, hx] = im[hy + k[:, 0], hx + k[:, 1]], near[hy, hx]
    # 奥行きが飛ぶ所に線を引く
    g = np.zeros((H, W), bool)
    for ax in (0, 1):
        d = np.abs(np.diff(far, axis=ax)) > .045
        g[(slice(None, -1), slice(None)) if ax == 0 else (slice(None), slice(None, -1))] |= d
    im[g] = (im[g] * .25).astype(np.uint8)
    return cv2.resize(im, size, interpolation=cv2.INTER_AREA)


def text(im, s, at, color=(40, 40, 40), size=.42):
    cv2.putText(im, s, at, cv2.FONT_HERSHEY_SIMPLEX, size, color, 1, cv2.LINE_AA)


def rows(ims, per):
    """絵を per 枚ずつ折り返して 1 枚に。"""
    h, w = ims[0].shape[:2]
    out = np.full((h * ((len(ims) + per - 1) // per), w * min(per, len(ims)), 3), 255, np.uint8)
    for i, im in enumerate(ims):
        out[i // per * h:i // per * h + h, i % per * w:i % per * w + w] = im
    return out
