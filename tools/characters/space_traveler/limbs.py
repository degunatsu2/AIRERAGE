"""足首と手。肌が見えるのは、ズボンのすそとブーツの間と、そで口から先だけなので、そこだけを作る（服の中の体は作らない）。手は handmesh.py。"""
import numpy as np
from srkit import *
from handmesh import hand, WRIST, FORE, R as HAND_R
from pants import AX, AY

# 足首の断面: 高さ、中心 x、中心 y、幅の半分、前、後ろ（大人の女性の 3D モデル 3 体の割合。ブーツの中は、革から出ないように細くする）
_ANK = [(.100, .0910, .0385, .0190, .0240, .0230), (.130, .0910, .0390, .0200, .0240, .0240), (.155, .0910, .0395, .0220, .0262, .0270), (.175, .0910, .0398, .0244, .0290, .0305), (.195, .0910, .0400, .0258, .0300, .0320),
        (.215, .0911, .0403, .0274, .0312, .0336), (.240, .0913, .0410, .0302, .0336, .0364), (.270, .0918, .0418, .0340, .0370, .0402)]


def ankle_point(z, phi):
    z, phi = np.broadcast_arrays(np.asarray(z, float), np.asarray(phi, float))
    a = np.array(_ANK)
    cx, cy, w, f, b = np.moveaxis(pchip(a[:, 0], a[:, 1:], z.ravel()).reshape(*z.shape, 5), -1, 0)
    c, s = np.cos(phi), np.sin(phi)
    n = 2.08
    r = (np.abs(c) ** n + np.abs(s) ** n) ** (-1 / n)
    return np.stack([cx + w * c * r, cy - np.where(s > 0, f, b) * s * r, z], -1)


def ankle():
    m, K = Mesh('leg', 'M_ST_Skin'), 20
    zs = np.array([.262, .246, .230, .214, .198, .182, .166, .150, .134, .116])
    ph = np.linspace(0, 2 * np.pi, K, endpoint=False) + np.pi * 1.5
    P = np.array([ankle_point(z, ph) for z in zs])
    uv = np.stack([np.stack([.01 + .48 * np.linspace(0, 1, K + 1), np.full(K + 1, .01 + .98 * (z - zs[-1]) / (zs[0] - zs[-1]))], 1) for z in zs])
    m.grid(P, uv, close_u=True)
    if m.normals()[3 * K] @ (P[3, 0] - P[3].mean(0)) < 0:
        m.f, m.uv = [f[::-1] for f in m.f], [u[::-1] for u in m.uv]
    m.attrs['part'] = np.full(len(m.v), 1.0)
    m.attrs['outline'] = np.ones(len(m.v))
    return m


def forearm():
    """手の付け根から、袖の奥へ続く腕（広いそで口の中に見える分だけ）。"""
    m, K = Mesh('arm', 'M_ST_Skin'), 16
    t = np.linspace(0, 2 * np.pi, K, endpoint=False)
    e1, e2 = HAND_R, unit(np.cross(FORE, HAND_R))
    rows = []
    for l, a, b in ((-.0200, .0200, .0128), (-.0300, .0208, .0140), (-.0480, .0228, .0172), (-.0700, .0256, .0210), (-.0920, .0280, .0238), (-.0940, .0120, .0100)):
        c = WRIST + FORE * l + e2 * 0
        rows.append(c + np.cos(t)[:, None] * a * e1 + np.sin(t)[:, None] * b * e2)
    P = np.array(rows)
    uv = np.stack([np.stack([.01 + .2 * np.linspace(0, 1, K + 1), np.full(K + 1, .01 + .05 * k)], 1) for k in range(6)])
    m.grid(P, uv, close_u=True)
    if m.normals()[2 * K] @ (P[2, 0] - P[2].mean(0)) < 0:
        m.f, m.uv = [f[::-1] for f in m.f], [u[::-1] for u in m.uv]
    m.attrs['part'] = np.full(len(m.v), 3.0)
    m.attrs['outline'] = np.zeros(len(m.v))
    return m


def limb_parts():
    b = Mesh('ST_Body')
    for p in (ankle(), hand(), forearm()):
        b.join(p)
        b.join(p.mirrored())
    return dict(ST_Body=b)
