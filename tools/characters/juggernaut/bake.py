"""形を組み立て、絵の置き場所と、塗るための情報（作業用のファイル）を作る。
blender -b -noaudio --python-exit-code 1 -P bake.py -- 作業フォルダ [絵の大きさ] [影の細かさ]"""
import math
import os
import pickle
import sys
import time

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, ".."))
import bakekit  # noqa: E402
import design  # noqa: E402
import modelkit as mk  # noqa: E402


def open_hatch(part):
    # 影を焼く間はハッチを開けておく（閉めたままだと、中とふたの裏が真っ黒になる）。
    if part.node != "Hatch":
        return None
    a = math.radians(108)
    h = np.array(design.HATCH_HINGE, np.float32)
    r = np.array([[math.cos(a), 0, -math.sin(a)], [0, 1, 0], [math.sin(a), 0, math.cos(a)]], np.float32)
    m = np.eye(4, dtype=np.float32)
    m[:3, :3] = r
    m[:3, 3] = h - r @ h
    return m


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    work = argv[0]
    size = int(argv[1]) if len(argv) > 1 else 2048
    samples = int(argv[2]) if len(argv) > 2 else 48
    os.makedirs(work, exist_ok=True)
    t = time.time()
    mk.reset()
    kit = mk.Kit()
    path = design.build(kit)
    scale = bakekit.unwrap(kit)
    print(f"UNWRAP {time.time() - t:.1f}s", flush=True)
    with open(os.path.join(work, "kit.pickle"), "wb") as f:
        pickle.dump({"parts": [(p.name, p.uv) for p in kit.parts], "scale": scale}, f)
    maps = bakekit.bake(kit, size, samples, open_hatch)
    np.savez(os.path.join(work, "maps.npz"), scale=scale, **{k: np.array(v) for k, v in maps.items()})
    print(f"DONE {time.time() - t:.1f}s", flush=True)
