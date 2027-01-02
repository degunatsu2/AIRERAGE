"""頭の大きさの、最後の仕上げ。

体と服は立ち絵の枠のまま（1 画素 = 1/1115 m。約 7.5 頭身）。顔と髪だけは「頭の枠」で作り、ここで立ち絵のあごの位置へ載せる（headspace）。
重みは、載せる前の位置で決める。身長は、全部を作った後に、全体へ HEIGHT を掛ける（docs/27 の 5 章）。
"""
import numpy as np
from srkit import smoothstep, unit
from headspace import to_world

HEIGHT = 1.68 / 1.587                           # 身長 168 cm【仮】 ÷ 作るときの枠での、髪の上からブーツの底まで
face = hair = to_world
PARTS = dict(ST_Body=None, ST_Eyes=face, ST_Teeth=face, ST_Hair_Base=hair, ST_Hair_Bangs=hair, ST_Hair_Sides=hair, ST_Hair_Back=hair)
_done = []


def _bone(n):
    return face if n.startswith(('Hair', 'Head', 'Eye')) else None


def settle(P, bones=None):
    """部品と骨へ一度だけ当てる。重みは縮める前の位置で決めるので、rig.apply の後に呼ぶ。"""
    for k, m in P.items():
        if getattr(m, 'settled', False):
            continue
        m.settled = True
        f = PARTS.get(k)
        if k == 'ST_Body':                                                       # 顔と首（part 0）だけを頭の枠から載せる
            on = (np.asarray(m.attrs['part']) == 0)[:, None] if 'part' in m.attrs else np.ones((len(m.v), 1), bool)
            f = lambda p, on=on: np.where(on, face(p), p)
        if f is None:
            m.v, m.keys = (np.asarray(m.v, float) * HEIGHT).tolist(), {q: np.asarray(p, float) * HEIGHT for q, p in m.keys.items()}
            continue
        v = np.asarray(m.v, float)
        e = 1e-5
        if getattr(m, 'n', None) is not None and len(m.n):                       # 作り付けの法線も、縮んだ向きに合わせる
            n = np.asarray(m.n, float)
            J = np.stack([(f(v + d) - f(v - d)) / (2 * e) for d in np.eye(3) * e], -1)          # ∂f/∂p
            t = np.einsum('nij,nj->ni', np.linalg.inv(J).transpose(0, 2, 1), n)
            m.n = np.where(np.linalg.norm(n, axis=1, keepdims=True) > 1e-6, unit(np.where(np.abs(t).sum(1, keepdims=True) > 0, t, (0, 0, 1))), n)
        m.keys = {q: f(p) * HEIGHT for q, p in m.keys.items()}
        m.v = (f(v) * HEIGHT).tolist()
    if bones is not None and id(bones) not in _done:
        _done.append(id(bones))
        for n, (pr, h, t, up) in list(bones.items()):
            f = _bone(n)
            if f:
                bones[n] = (pr, h if n == 'Head' else tuple(f(np.array(h))), tuple(f(np.array(t))), up)      # Head の付け根は体の枠で書いてある
        for n, (pr, h, t, up) in list(bones.items()):
            bones[n] = (pr, tuple(np.array(h) * HEIGHT), tuple(np.array(t) * HEIGHT), up)
