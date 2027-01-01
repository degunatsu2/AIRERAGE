"""形を組み立て、絵の置き場所と、塗るための情報（作業用のファイル）を作る。
blender -b -noaudio --python-exit-code 1 -P bake.py -- 作業フォルダ [絵の大きさ] [影の細かさ]"""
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

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    work = argv[0]
    size = int(argv[1]) if len(argv) > 1 else 2048
    samples = int(argv[2]) if len(argv) > 2 else 32
    os.makedirs(work, exist_ok=True)
    t = time.time()
    mk.reset()
    kit = mk.Kit()
    design.build(kit)
    scale = bakekit.unwrap(kit)
    print(f"UNWRAP {time.time() - t:.1f}s", flush=True)
    with open(os.path.join(work, "kit.pickle"), "wb") as f:
        pickle.dump({"parts": [(p.name, p.uv) for p in kit.parts], "scale": scale}, f)
    maps = bakekit.bake(kit, size, samples, lo=(-4.6, -6.6, -1.5), span=9.4, reach=(0.60, 0.045, 0.018), corner=0.004)
    np.savez(os.path.join(work, "maps.npz"), scale=scale, **{k: np.array(v) for k, v in maps.items()})
    print(f"DONE {time.time() - t:.1f}s", flush=True)
