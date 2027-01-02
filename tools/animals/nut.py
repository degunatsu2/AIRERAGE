"""カワウソが投げる木の実（オニグルミ）の形。docs/16 6.33。

実物の殻は、先のとがった卵形で、合わせ目の稜線が縦に 1 周し、表面に不規則な縦のしわが走る。長さ 3.5 cm（ゲームでは見やすいように大きくする）。
"""

import numpy as np

import sculpt as S
from sculpt import Ball, Tube

NAME = "Nut"
BONES = {"Nut": (None, (0, 0, 0), (0.01, 0, 0))}
SIDED = ()
STEP = 0.0006
STRAND = 0.003
BLEND = 0.01
ATTACH = {}


def _wrinkle(q):
    """縦のしわ（深い溝ほど暗い）: 0 = 山、1 = 溝。"""
    a = np.arctan2(q[:, 1], q[:, 2])
    p = np.c_[q[:, 0] / 2.6, np.cos(a) * 0.016, np.sin(a) * 0.016]
    r = np.abs(S.noise(p, 0.0042, 3)) + 0.5 * np.abs(S.noise(p, 0.0021, 5))
    return np.clip(1 - r / 0.34, 0, 1) ** 1.5


def sculpt(step=STEP):
    m = S.Sculpt((-0.021, 0, -0.019), (0.024, 0.019, 0.019), step)
    m.add(Ball((-0.001, 0, 0), (0.0172, 0.0152, 0.0158), "Nut", 0.0))
    m.add(Tube([(0.006, 0, 0, 0.0110, 0.0112), (0.0145, 0, 0, 0.0060, 0.0060), (0.0195, 0, 0, 0.0014, 0.0014)], "Nut", 0.006))
    a = np.linspace(0, 2 * np.pi, 41)
    m.add(Tube([(0.0168 * np.cos(x) + (0.0016 if np.cos(x) > 0.9 else 0), 0, 0.0158 * np.sin(x), 0.0012, 0.0012) for x in a], "Nut", 0.0022, count=80))
    m.swell(lambda q: -0.0011 * _wrinkle(q) * np.clip((np.abs(q[:, 1]) - 0.0010) / 0.0025, 0, 1))
    return m


def extras():
    return []


def flow(v, n, w, bones):
    return np.tile(np.array([-1.0, 0, 0]), (len(v), 1))


def fur(v, n, w, bones):
    return np.zeros(len(v))


def paint(c, P):
    groove = _wrinkle(c.q) * np.clip((np.abs(c.q[:, 1]) - 0.0010) / 0.0025, 0, 1)
    c.put((168, 126, 78))
    c.put((198, 158, 106), 0.55 * P.smooth(-0.3, 0.9, S.noise(c.q, 0.006, 8)))
    c.put((84, 56, 34), 0.85 * groove)
    c.put((206, 168, 116), 0.6 * (1 - P.smooth(0.0006, 0.0018, np.abs(c.q[:, 1]))))
    c.times(1 + 0.05 * P.strands(c.q, c.flow, 0.0004, 0.003))
    c.gloss[:] = 0.34
