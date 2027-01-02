"""形を組み立て、絵の置き場所（UV）と、塗るための情報を作る（docs/25）。
blender -b -noaudio --python-exit-code 1 -P bake.py -- 作業フォルダ [絵の大きさ] [影の細かさ]"""
import os
import pickle
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "..", "characters"))
import bakekit  # noqa: E402
import design  # noqa: E402
import modelkit as mk  # noqa: E402

def check(kit, maps):
    """面の真ん中の画素に、その部品の情報が焼けているか。足りない部品（面積の 2% より多い）を知らせる。刻印と窓は絵を使わない。"""
    size = maps["pid"].shape[0]
    names = list(maps["names"])
    bad = 0
    for p in kit.parts:
        if p.node in ("SH_Core_Glass", "SH_Engraving"):
            continue
        k = names.index(p.name)
        area, miss = 0.0, 0.0
        for s, n in zip(p.poly_start, p.poly_total):
            v = p.co[p.loop_vert[s:s + n]]
            a = float(np.linalg.norm(np.cross(v[1:-1] - v[0], v[2:] - v[0]).sum(0))) / 2
            u = p.uv[s:s + n].mean(0) * size
            x, y = np.clip(u.astype(int), 0, size - 1)
            area += a
            miss += a * (not maps["cover"][y, x] or maps["pid"][y, x] != k)
        if miss > area * 0.02:
            bad += 1
            print(f"  足りない: {p.name} {miss / area:.0%}（{miss:.2f} mm²）", flush=True)
    print(f"CHECK 絵の足りない部品 {bad}", flush=True)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    work = argv[0]
    size = int(argv[1]) if len(argv) > 1 else 2048
    samples = int(argv[2]) if len(argv) > 2 else 48
    os.makedirs(work, exist_ok=True)
    t = time.time()
    mk.reset()
    kit = design.build(mk.Kit())
    print(f"BUILD {time.time() - t:.1f}s 三角形 {kit.triangles()}", flush=True)
    scale = bakekit.unwrap(kit, margin=0.0014)
    print(f"UNWRAP {time.time() - t:.1f}s 三角形 {kit.triangles()}", flush=True)
    path, at = kit.frame_line
    with open(os.path.join(work, "kit.pickle"), "wb") as f:
        pickle.dump({"parts": kit.parts, "nodes": {k: (tuple(v[0]), v[1]) for k, v in kit.nodes.items()}, "mats": kit.mats, "scale": scale}, f)
    # 窓は中に影を落とさないように、刻印は下の面に文字の影を残さないように（後で文字を替えられる）、焼く間だけ遠くへ置く。
    away = {}
    for node, y in (("SH_Core_Glass", 300), ("SH_Engraving", 200)):
        away[node] = np.eye(4, dtype=np.float32)
        away[node][:3, 3] = (0, y, 0)
    maps = bakekit.bake(kit, size, samples, lambda p: away.get(p.node), lo=(-45, -45, -60), span=400.0, reach=(26.0, 2.2, 0.75), corner=0.12, apart=260.0)
    np.savez(os.path.join(work, "maps.npz"), scale=scale, path=path, at=at, **{k: np.array(v) for k, v in maps.items()})
    check(kit, maps)
    print(f"DONE {time.time() - t:.1f}s", flush=True)
