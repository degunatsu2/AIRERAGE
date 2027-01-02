"""彫って、網と場を保存する: python carve.py 動物 作業フォルダ"""
import importlib
import os
import pickle
import sys
import time

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

if __name__ == "__main__":
    name, work = sys.argv[1:3]
    os.makedirs(work, exist_ok=True)
    at = time.time()
    design = importlib.import_module(name)
    sc = design.sculpt()
    v, t, _ = sc.mesh()
    parts, ev, et, en, ep = ["Body"], [], [], [], []
    count = 0
    for label, (pv, pt, pn) in design.extras():
        parts.append(label)
        ev.append(pv)
        et.append(pt + count)
        en.append(pn)
        ep.append(np.full(len(pt), len(parts) - 1))
        count += len(pv)
    ends = np.cumsum([0] + [len(a) for a in ev])
    extras = {"n": np.concatenate(en + [np.zeros((0, 3))]), "v": np.concatenate(ev + [np.zeros((0, 3))]), "range": [(parts[i + 1], ends[i], ends[i + 1]) for i in range(len(ev))]}
    np.savez(os.path.join(work, "body.npz"), v=v, t=t, extra_v=extras["v"], extra_t=np.concatenate(et + [np.zeros((0, 3), int)]), extra_part=np.concatenate(ep + [np.zeros(0, int)]))
    with open(os.path.join(work, "sculpt.pickle"), "wb") as f:
        pickle.dump((sc, parts, extras), f)
    print(f"CARVE {name} {time.time() - at:.1f}s 体の三角形 {len(t)} 部品 {len(ev)}", flush=True)
