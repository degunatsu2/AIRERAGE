"""動物の絵を塗る: 毛並みの向きに沿った毛の筋を、形の上（3D の位置）で描く。

python paint.py 動物 作業フォルダ 出力フォルダ [大きさ]
出力: T_<動物>_Base.png（色。不透明度 = 毛の長さ）、T_<動物>_Mask.png（赤 = くぼみの影、緑 = つや、青 = 毛の筋の明るさ）。作業フォルダの painted.npz に頂点ごとの毛の長さ・毛の向き。
"""
import importlib
import os
import pickle
import sys
import time

import numpy as np
from PIL import Image
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bones as B  # noqa: E402
import sculpt as S  # noqa: E402

F = np.float32
_rng = np.random.default_rng(7)
VOLUME = ndimage.gaussian_filter(_rng.standard_normal((96, 96, 96)).astype(F), 0.45, mode="wrap")
VOLUME /= VOLUME.std()


def grain(q, size):
    """細かい雑音（平均 0・ばらつき 1）。size は粒の大きさ（m）。"""
    return ndimage.map_coordinates(VOLUME, (q / size % 96).T, order=1, mode="grid-wrap")


def strands(q, flow, width, length, steps=11, seed=0.0):
    """毛の筋: 毛の向きに沿って雑音を引き伸ばす（平均 0・ばらつき 1）。"""
    total = np.zeros(len(q), F)
    for s in np.linspace(-0.5, 0.5, steps):
        total += grain(q + flow * (s * length) + seed, width)
    return total / max(total.std(), 1e-6)


def smooth(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def near(q, center, radius, soft=0.5):
    """点のまわりの 1 → 0（radius は 1 つか軸ごと。左右とも）。"""
    d = (np.c_[q[:, 0], np.abs(q[:, 1]), q[:, 2]] - np.asarray(center, float)) / np.asarray(radius, float)
    return 1 - smooth(1 - soft, 1, np.sqrt((d ** 2).sum(1)))


class Canvas:
    """塗る面: 点ごとの位置 q・向き n・毛の向き flow・部品 part・影 ao、塗る物 rgb・fur（m）・gloss・streak。"""

    def __init__(self, q, n, flow, part, fur, ao, names):
        self.q, self.n, self.flow, self.part, self.fur, self.ao, self.names = q, n, flow, part, fur, ao, names
        self.rgb = np.zeros((len(q), 3), F)
        self.gloss = np.full(len(q), 0.25, F)
        self.streak = np.zeros(len(q), F)

    def of(self, name):
        """部品の所だけ 1（体は 'Body'）。"""
        ids = [i for i, n in enumerate(self.names) if n == name]
        return np.isin(self.part, ids)

    def put(self, color, mask=1.0):
        """色（sRGB 0〜255）を、mask の濃さで重ねる。"""
        m = (np.ones(len(self.q)) * mask)[:, None].astype(F)
        self.rgb = self.rgb * (1 - m) + np.asarray(color, F) / 255 * m

    def times(self, k):
        self.rgb *= np.asarray(k, F)[:, None] if np.ndim(k) else k


def raster(uv, t, size):
    """絵の点ごとの、三角形の番号と重心の座標。"""
    tri = np.full((size, size), -1, np.int32)
    bary = np.zeros((size, size, 3), F)
    p = uv * size - 0.5
    for i, a in enumerate(p):
        x0, y0 = np.maximum(np.floor(a.min(0)).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(a.max(0)).astype(int) + 1, size)
        if x1 <= x0 or y1 <= y0:
            continue
        d = (a[1, 1] - a[2, 1]) * (a[0, 0] - a[2, 0]) + (a[2, 0] - a[1, 0]) * (a[0, 1] - a[2, 1])
        if abs(d) < 1e-9:
            continue
        x, y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
        b0 = ((a[1, 1] - a[2, 1]) * (x - a[2, 0]) + (a[2, 0] - a[1, 0]) * (y - a[2, 1])) / d
        b1 = ((a[2, 1] - a[0, 1]) * (x - a[2, 0]) + (a[0, 0] - a[2, 0]) * (y - a[2, 1])) / d
        b2 = 1 - b0 - b1
        edge = -0.6 / max(np.sqrt(abs(d)), 1.0)
        m = (b0 >= edge) & (b1 >= edge) & (b2 >= edge)
        if m.any():
            ys, xs = y[m], x[m]
            tri[ys, xs] = i
            bary[ys, xs] = np.stack([b0[m], b1[m], b2[m]], 1)
    return tri, bary


def occlusion(sc, q, n):
    """形の場から求めるくぼみの影（1 = 開けている）。"""
    o = np.zeros(len(q), F)
    for d, w in ((0.006, 0.30), (0.016, 0.28), (0.040, 0.24), (0.090, 0.18)):
        o += w * np.clip((d - sc.sample(q + n * d)) / d, 0, 1)
    return np.clip(1 - 1.15 * o, 0, 1)


def save(path, rgba, mask, size):
    """塗っていない所を、いちばん近い色で埋めて保存する（上の行が絵の上）。"""
    full = np.zeros((size, size, rgba.shape[1]), F)
    full[mask] = rgba
    i = ndimage.distance_transform_edt(~mask, return_distances=False, return_indices=True)
    full = full[i[0], i[1]]
    Image.fromarray((np.clip(full, 0, 1) * 255 + 0.5).astype(np.uint8)[::-1]).save(path, optimize=True)


if __name__ == "__main__":
    name, work, out = sys.argv[1:4]
    size = int(sys.argv[4]) if len(sys.argv) > 4 else 2048
    at = time.time()
    design = importlib.import_module(name)
    with open(os.path.join(work, "sculpt.pickle"), "rb") as f:
        sc, parts, extras = pickle.load(f)
    data = np.load(os.path.join(work, "mesh.npz"))
    v, t, part, uv = data["v"], data["t"], data["part"], data["uv"]
    body = np.zeros(len(v), bool)
    body[t[part == 0]] = True
    n = np.zeros_like(v)
    n[body] = sc.normals(v[body])
    n[~body] = extras["n"]
    bones, mirror = B.load(name)
    weight = S.skin(design, sc, v, body, extras, bones, mirror)
    flow = design.flow(v, n, weight, bones)
    flow -= n * np.einsum("ij,ij->i", flow, n)[:, None]
    flow /= np.maximum(np.linalg.norm(flow, axis=1, keepdims=True), 1e-9)
    fur = design.fur(v, n, weight, bones) * body
    tri, bary = raster(uv, t, size)
    mask = tri >= 0
    i, b = tri[mask], bary[mask]

    def mix(a):
        return np.einsum("ijk,ij->ik", a[t[i]], b) if a.ndim == 2 else (a[t[i]] * b).sum(1)
    q, nn, fl = (mix(a).astype(F) for a in (v, n, flow))
    nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
    c = Canvas(q, nn, fl, part[i], mix(fur).astype(F), occlusion(sc, q, nn), parts)
    design.paint(c, sys.modules["__main__"])
    os.makedirs(out, exist_ok=True)
    longest = max(float(fur.max()), 1e-6)
    save(os.path.join(out, f"T_{design.NAME}_Base.png"), np.c_[c.rgb, np.clip(c.fur / longest, 0, 1)], mask, size)
    save(os.path.join(out, f"T_{design.NAME}_Mask.png"), np.c_[c.ao, c.gloss, np.clip(0.5 + c.streak * 0.18, 0, 1)], mask, size)
    if hasattr(design, "feather_sheet"):
        # 羽（1 枚ずつの板）は、自分の絵と骨を持つ。
        Image.fromarray((design.feather_sheet() * 255 + 0.5).astype(np.uint8)[::-1]).save(os.path.join(out, f"T_{design.NAME}_Feather.png"), optimize=True)
        sheets = design.feathers()
        names = list(bones)
        fw = np.zeros((sum(len(f["v"]) for f in sheets), len(names)))
        ft, count = [], 0
        for f in sheets:
            for k, x in f["bone"].items():
                fw[count:count + len(f["v"]), names.index(k)] = x
            ft.append(f["t"] + count)
            count += len(f["v"])
        np.savez(os.path.join(work, "feathers.npz"), v=np.concatenate([f["v"] for f in sheets]), n=np.concatenate([f["n"] for f in sheets]), uv=np.concatenate([f["uv"] for f in sheets]),
                 t=np.concatenate(ft), weight=fw)
    np.savez(os.path.join(work, "painted.npz"), n=n, weight=weight, flow=flow, fur=fur, bones=bones, longest=longest)
    print(f"PAINT {name} {time.time() - at:.1f}s 塗った割合 {mask.mean():.2f} いちばん長い毛 {longest * 1000:.0f} mm", flush=True)
