"""頭の枠と、立ち絵の枠の行き来。

立ち絵の体は、枠に合わせたまま（1 画素 = 1/1115 m）で 7.4 頭身ほどある。顔と髪は、目からあごまでが 101 画素の「頭の枠」
（STORM RUNNER と同じ。顔の網と目の道具がこの大きさで出来ている）で作り、最後に HEAD 倍して、立ち絵のあごの位置へ載せる。
"""
import numpy as np
from srkit import smoothstep, from_px

HEAD = .861                                      # 頭の枠 → 立ち絵の枠の倍率（1 / 1.161）
CHIN0, CHIN1 = 1.3212, 1.3700                    # あご先の高さ（頭の枠、立ち絵の枠）
YC = -.0060                                      # 縮めても動かない奥行き
CROWN, BROW, TOP = .0250, 1.4550, 1.6000         # 眉より上を下げる量（大人の手本 3 体は、目からてっぺんまでが目からあごまでの 1.74〜1.86 倍。立ち絵のままだと 2.1 倍で幼く見える）と、効かせる高さ


def to_world(p, crown=True):
    p = np.asarray(p, float)
    q = np.stack([p[..., 0] * HEAD, YC + (p[..., 1] - YC) * HEAD, CHIN1 + (p[..., 2] - CHIN0) * HEAD], -1)
    if crown:
        q[..., 2] -= CROWN * smoothstep(BROW, TOP, p[..., 2])
    return q


def to_head(p):
    """立ち絵の枠の点 → 頭の枠（あごより下の、垂れた髪を書くのに使う）。"""
    p = np.asarray(p, float)
    return np.stack([p[..., 0] / HEAD, YC + (p[..., 1] - YC) / HEAD, CHIN0 + (p[..., 2] - CHIN1) / HEAD], -1)


def ill(px, py):
    """立ち絵の顔のまわりの画素 → 頭の枠の画素。"""
    return 635.5 + (px - 635.0) / HEAD, 364.0 + (py - 311.0) / HEAD


def free(px, py, y):
    """立ち絵の画素と奥行き（立ち絵の枠）→ 頭の枠の点。"""
    return tuple(to_head(from_px(px, py, y)))
