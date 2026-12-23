"""ストックホルダーの絵を塗る（docs/25）。bake.py の情報から、材質ごとの色・粗さ・金属・傷・光り方を作る。
python3 paint.py 作業フォルダ 出力フォルダ

共鳴の色は絵に入れない（差し色と核は白で塗り、材質の色 1 つで染める）。出す絵:
- SH_BaseColor（色）、SH_ORM（R 影・G 粗さ・B 金属。glTF と同じ並び）、SH_Normal（OpenGL の向き）、SH_Glow（光る強さ。白黒）
"""
import os
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "characters"))
from paintkit import blend_normal, fbm, height_to_normal, mix, noise, save, smooth, srgb  # noqa: E402

CORE = np.array([-2.2, 0, -9.8], np.float32)
HINGE = np.array([25.0, 0, -13.5], np.float32)
GATE = np.array([4.55, 0, 31.2], np.float32) / np.linalg.norm([4.55, 0, 31.2])


def scratches(p, seed, count, freq, width, density):
    """細い傷。向きの違う平行な線を、雑音で途切れさせる。"""
    rng = np.random.default_rng(seed)
    out = np.zeros(len(p), np.float32)
    for k in range(count):
        d = rng.normal(size=3)
        d /= np.linalg.norm(d)
        c = p @ d.astype(np.float32) * freq * rng.uniform(0.6, 1.4) + noise(p, 0.12, seed + k) * 1.5
        i = np.floor(c)
        near = np.abs(c - i - 0.5) / freq
        # 線ごとに、出る所と濃さを変える。
        keep = noise(p + i[:, None] * 7.13, 0.16, seed + 31 + k)
        out = np.maximum(out, (1 - smooth(width * 0.4, width, near)) * smooth(1 - density, 1 - density + 0.08, keep))
    return out


def along(path, at, q):
    """点 q（n×2）の、折れ線 path に沿った長さと、線からの距離。"""
    best = np.full(len(q), 1e9, np.float32)
    s = np.zeros(len(q), np.float32)
    for a, b, s0, s1 in zip(path, path[1:], at, at[1:]):
        d = b - a
        t = np.clip((q - a) @ d / max(float(d @ d), 1e-9), 0, 1)
        r = q - a
        dist = np.hypot(r[:, 0] - d[0] * t, r[:, 1] - d[1] * t)
        near = dist < best
        best[near] = dist[near]
        s[near] = s0 + (s1 - s0) * t[near]
    return s, best


def polish(name, p, n, frame):
    """磨き目の向きに伸ばした雑音（0〜1）。輪は円に沿い、骨組みは線に沿い、門は棒のまわりに沿う。"""
    if frame is not None:
        s, off = frame
        q = np.stack([s * 0.10, off * 7.0, p[:, 1] * 7.0], -1)
    elif name.startswith(("Bezel", "Socket", "Case", "Well", "Plate", "Boss", "Pin", "Tongue")) and not name.startswith("TongueNeck"):
        c = HINGE if name.startswith(("Boss", "Pin", "Tongue")) else CORE
        d = p - c
        r = np.hypot(d[:, 0], d[:, 2])
        a = np.arctan2(d[:, 2], d[:, 0])
        q = np.stack([r * 8.0, np.cos(a) * r * 0.25, np.sin(a) * r * 0.25 + p[:, 1] * 8.0], -1)
    elif name.startswith(("Rod", "Sleeve", "Band")):
        h = (p - HINGE) @ GATE
        q = np.stack([h * 8.0, p[:, 0] * 0.35, p[:, 1] * 0.35], -1)
    elif name.startswith("Rail"):
        q = p * np.array([8.0, 8.0, 0.14], np.float32)
    else:
        q = p * np.array([1.2, 6.0, 1.2], np.float32)
    return fbm(q, 1.0, 3, 11)


def main(work, out):
    t0 = time.time()
    z = np.load(os.path.join(work, "maps.npz"), allow_pickle=False)
    size = z["mi"].shape[0]
    cover = z["cover"]
    idx = np.nonzero(cover.ravel())[0]

    def take(k):
        v = z[k]
        return v.reshape(-1, v.shape[-1])[idx] if v.ndim == 3 else v.ravel()[idx]
    p, nor, ao, cav, edge, mi, pid = (take(k) for k in ("pos", "nor", "ao", "cav", "edge", "mi", "pid"))
    names, mats = [str(v) for v in z["names"]], [str(v) for v in z["mats"]]
    texel = 1.0 / (float(z["scale"]) * size)
    print(f"{size}×{size}、1 画素 {texel:.3f} mm", flush=True)
    m = {k: mi == mats.index(k) for k in mats}
    n = len(idx)
    base = np.zeros((n, 3), np.float32)
    rough = np.full(n, 0.5, np.float32)
    metal = np.zeros(n, np.float32)
    glow = np.zeros(n, np.float32)
    height = np.zeros(n, np.float32)

    grain = noise(p, 5.5, 3)
    cloud = fbm(p, 0.10, 4, 5)
    fine = fbm(p, 0.9, 3, 8)
    line = np.full(n, 0.5, np.float32)
    pocket = np.zeros(n, np.float32)
    for k, name in enumerate(names):
        at = np.nonzero(pid == k)[0]
        if len(at) == 0:
            continue
        frame = None
        if name == "Frame":
            frame = along(z["path"][:, :2].astype(np.float32), z["at"].astype(np.float32), p[at][:, [0, 2]])
            dist = frame[1]
            # くぼみの底と壁。
            pocket[at] = smooth(4.75, 4.2, np.abs(p[at][:, 1])) * smooth(0.55, 0.85, np.abs(nor[at][:, 1])) * (dist < 3.2)
        line[at] = polish(name, p[at], nor[at], frame)

    # 明るい金属: つや消しに磨いた銀。骨組みのくぼみは、粒を吹き付けた暗めの面。
    sel = m["light"]
    tone = 0.52 + (line - 0.5) * 0.065 + (cloud - 0.5) * 0.06
    c = np.stack([tone * 0.985, tone * 0.995, tone * 1.02], -1)
    r = 0.29 + (line - 0.5) * 0.15 + (cloud - 0.5) * 0.12
    blast = 0.285 + (grain - 0.5) * 0.05 + (cloud - 0.5) * 0.05
    c = mix(c, np.stack([blast * 0.96, blast * 0.99, blast * 1.05], -1), pocket)
    r = mix(r, 0.47 + (grain - 0.5) * 0.10, pocket)
    base[sel], rough[sel], metal[sel] = c[sel], r[sel], 1.0
    height += np.where(sel, (line - 0.5) * 0.0030 * (1 - pocket) + (grain - 0.5) * 0.010 * pocket, 0)

    # 暗い金属: 硬い酸化の膜。角は擦れて地金が見える。
    sel = m["dark"]
    tone = 0.040 + (cloud - 0.5) * 0.014 + (line - 0.5) * 0.010
    c = np.stack([tone * 0.93, tone * 1.0, tone * 1.17], -1)
    r = 0.40 + (grain - 0.5) * 0.10 + (cloud - 0.5) * 0.14
    worn = smooth(0.30, 0.62, edge + (fine - 0.5) * 0.55) * smooth(0.35, 0.6, cloud + 0.12)
    c = mix(c, np.full((n, 3), 0.34, np.float32), worn * 0.72)
    r = mix(r, np.full(n, 0.30, np.float32), worn)
    base[sel], rough[sel], metal[sel] = c[sel], r[sel], 1.0
    height += np.where(sel, (grain - 0.5) * 0.006 - worn * 0.004, 0)

    # 井戸: 光を返しにくい黒に、放射の細い筋。
    well = np.isin(pid, [k for k, v in enumerate(names) if v == "Well"])
    a = np.arctan2(p[:, 2] - CORE[2], p[:, 0] - CORE[0])
    sun = noise(np.stack([a * 38.0, a * 0, a * 0], -1), 1.0, 77)
    base[well] = (np.stack([0.0085 + 0.006 * sun] * 3, -1) * np.array([0.9, 1.0, 1.2], np.float32))[well]
    rough[well], metal[well] = (0.36 + 0.10 * sun)[well], 0.6
    height[well] = ((sun - 0.5) * 0.004)[well]

    # ゴム。
    sel = m["rubber"]
    tone = 0.017 + (cloud - 0.5) * 0.007 + smooth(0.35, 0.7, edge) * 0.012
    base[sel], rough[sel] = np.stack([tone] * 3, -1)[sel], (0.70 + (grain - 0.5) * 0.12)[sel]
    height += np.where(sel, (grain - 0.5) * 0.016, 0)

    # 使った跡: 広い面の細い傷と、角の当たり、くぼみの汚れ。
    metalish = (m["light"] | m["dark"]) & ~well
    hair = scratches(p, 71, 7, 0.55, 0.045, 0.34)
    deep = scratches(p, 137, 3, 0.16, 0.075, 0.24)
    base = mix(base, np.where(m["dark"][:, None], 0.20, base * 1.16), (hair * 0.28 + deep * 0.32) * metalish * np.where(m["dark"], 0.45, 1.0))
    rough = rough + (hair * 0.05 - deep * 0.06) * metalish
    height -= (hair * 0.002 + deep * 0.006) * metalish
    nick = smooth(0.42, 0.6, edge) * smooth(0.60, 0.72, fbm(p, 1.6, 2, 41))
    base = mix(base, np.full((n, 3), 0.70, np.float32), nick * 0.6 * m["light"])
    height -= nick * 0.02 * metalish
    dirt = np.clip((1 - smooth(0.25, 0.85, cav)) * 0.75 + (1 - ao) * 0.35, 0, 1) * smooth(0.25, 0.65, fine + 0.18)
    solid = metalish | m["rubber"]
    base = mix(base, base * 0.42, dirt * solid)
    rough = mix(rough, np.full(n, 0.62, np.float32), dirt * 0.55 * solid)

    # 差し色: 中を光が通る樹脂。真ん中が明るく、縁は暗い。
    sel = m["accent"]
    base[sel] = 0.86
    rough[sel] = (0.24 + (cloud - 0.5) * 0.10)[sel]
    glow = np.where(sel, 0.22 + 0.78 * smooth(0.45, 0.05, edge) * (0.82 + 0.36 * (cloud - 0.5)), glow)

    # 核の結晶: 面ごとに明るさが違い、奥（真ん中）ほど強く光る。中に細い筋。
    k = names.index("Crystal")
    at = np.nonzero(pid == k)[0]
    q, g = p[at], nor[at]
    face = np.round(g * 24) @ np.array([12.9, 78.2, 37.7], np.float32)
    shade = np.abs(np.sin(face * 1.37) * 43758.5) % 1.0
    d = np.hypot((q[:, 0] - CORE[0]) / 4.75, (q[:, 2] - CORE[2]) / 7.9)
    vein = 1 - smooth(0.0, 0.10, np.abs(fbm(q * np.array([1, 1, 0.35], np.float32), 0.55, 3, 90) - 0.5))
    heart = smooth(0.85, 0.0, d)
    glow[at] = np.clip(0.05 + 0.46 * shade + 0.55 * heart ** 1.7 + 0.12 * vein * (1 - d), 0, 1)
    base[at] = (0.45 + 0.4 * shade)[:, None]
    rough[at] = 0.07
    height[at] = 0
    k = names.index("Halo")
    at = pid == k
    base[at], rough[at], glow[at] = 0.8, 0.35, 0.30

    # 刻印と窓は、絵を使わない材質（assemble.py）。

    # 影は、金属の映り込みを消しすぎない強さで。
    shadow = np.clip(0.25 + 0.75 * ao, 0, 1) * np.clip(0.55 + 0.45 * smooth(0.1, 0.9, cav), 0, 1)
    shadow[m["core"] | m["accent"] | m["glass"]] = 1.0

    def full(v, fill):
        a = np.full((size * size,) + v.shape[1:], fill, np.float32)
        a[idx] = v
        return a.reshape((size, size) + v.shape[1:])
    h = full(height, 0.0)
    sx, sy = height_to_normal(h, texel)
    normal = blend_normal(z["tan"], np.clip(sx, -0.5, 0.5), np.clip(sy, -0.5, 0.5))
    normal[~cover] = (0, 0, 1)
    os.makedirs(out, exist_ok=True)
    maps = {"SH_BaseColor": srgb(full(np.clip(base, 0, 1), 0.2)), "SH_Normal": normal * 0.5 + 0.5,
            "SH_ORM": np.stack([full(shadow, 1.0), full(np.clip(rough, 0.04, 1), 0.5), full(metal, 0.0)], -1)}
    for name, v in maps.items():
        save(os.path.join(out, name + ".png"), v)
    save(os.path.join(out, "SH_Glow.png"), np.repeat(full(np.clip(glow, 0, 1), 0.0)[..., None], 3, -1))
    print(f"PAINT {time.time() - t0:.1f}s", flush=True)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
