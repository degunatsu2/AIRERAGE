"""身体の比率を、HoYoverse の 3D モデルに合わせる最後の仕上げ（頭と靴の大きさ、頭のてっぺんの高さ）。

顔・髪・靴は、立ち絵に合わせた大きさのまま作って色を塗り、最後にここでまとめて縮める（絵の位置合わせを崩さないため）。
比べたのは、同じ年ごろのモデル 14 体（docs/26 の 2.6）。立ち絵のままだと 5.8 頭身・靴の長さ 29 cm で、正面から見ると頭と靴が大きすぎる。

- 頭: 首の付け根から上を HEAD 倍。首では少しずつ効かせる。髪は首より下へ垂れる所も同じ割合。
- てっぺん: 眉より上を CROWN だけ下げる（目から頭のてっぺんまで ÷ 目からあごまで が、立ち絵のままだと 2.2。見本は 1.6〜2.2、平均 1.8）。
- 靴: 足首の真下の床を中心に SHOE 倍。靴下の、靴に入る所も同じ割合。
- 身長: 全部を作った後に、全体へ HEIGHT を掛ける。作るときの枠（床 0・頭のてっぺん 1.60 m）は、どのキャラクターでも変えない（docs/27 の 5 章）。カメラ（scene.camera）も同じ倍率で動く。
"""
import numpy as np
from srkit import smoothstep, unit
import shoes as SH

HEAD, CROWN, SHOE = .945, .0125, .90
HEIGHT = 1.0
CENTER = np.array([0, -.0060, 1.3000])           # 縮める中心（あごの奥の首）
NECK = (1.2620, 1.3260)                          # 首で少しずつ効かせる高さ
BROW, TOP = 1.4550, 1.6000                       # てっぺんを下げ始める高さと、下げきる高さ
ANKLE = np.array([SH.AX, SH.AY, 0.0])


def _crown(z):
    return CROWN * smoothstep(BROW, TOP, z)


def face(p):
    """首から上（肌・目・歯・骨）。"""
    p = np.asarray(p, float)
    w = smoothstep(*NECK, p[..., 2])[..., None]
    q = p + (HEAD - 1) * w * (p - CENTER)
    q[..., 2] -= _crown(p[..., 2])
    return q


def hair(p):
    """髪。首より下へ垂れた毛先も、同じ割合で縮める（首の式のままだと、毛先だけ外へ広がる）。"""
    p = np.asarray(p, float)
    q = CENTER + HEAD * (p - CENTER)
    q[..., 2] -= _crown(p[..., 2])
    return q


def pony(p):
    """後ろで結んだ髪は、結び目といっしょに動かし、形はそのまま縮める。"""
    from hair import TIE
    return hair(TIE) + HEAD * (np.asarray(p, float) - TIE)


def shoe(p):
    p = np.asarray(p, float)
    a = ANKLE * np.where(p[..., :1] >= 0, 1, -1) * (1, 0, 0) + ANKLE * (0, 1, 0)
    return a + SHOE * (p - a)


def sock(p):
    p = np.asarray(p, float)
    w = 1 - smoothstep(.1000, .1550, p[..., 2])[..., None]
    return p + (shoe(p) - p) * w


PARTS = dict(SR_Body=face, SR_Eyes=face, SR_Teeth=face, SR_Hair_Base=hair, SR_Hair_Bangs=hair, SR_Hair_Strands=hair, SR_Hair_Ponytail=pony, SR_Shoe_L=shoe, SR_Shoe_R=shoe, SR_Socks=sock)
_done = []


def _bone(n):
    if n.startswith('Ponytail'):
        return pony
    if n.startswith('HairSide'):
        return hair
    if n.startswith(('Head', 'Eye', 'Neck')):
        return face
    return shoe if n.startswith('Toes') else None


def settle(P, bones=None):
    """部品と骨へ一度だけ当てる。重みは縮める前の位置で決めるので、rig.apply の後に呼ぶ。"""
    for k, m in P.items():
        if getattr(m, 'settled', False):
            continue
        m.settled = True
        f = PARTS.get(k)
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
            if n.startswith('Foot'):                                             # 足首はすねのまま、先は靴に合わせる
                bones[n] = (pr, h, tuple(shoe(np.array(t))), up)
            elif f:
                bones[n] = (pr, tuple(f(np.array(h))), tuple(f(np.array(t))), up)
        for n, (pr, h, t, up) in list(bones.items()):
            bones[n] = (pr, tuple(np.array(h) * HEIGHT), tuple(np.array(t) * HEIGHT), up)
