"""小物の絵 T_SR_Gear_{BaseColor,ShadeColor,Zones}.png を塗る（docs/26 9 章）。gear.py の bake の後に使う（Blender は要らない）。

    python3 paint_gear.py 作業フォルダ [絵のフォルダ]

絵は、部品ごとの元の平らな座標（u・v・w。mm。曲げて身体に付ける前の寸法）の式で塗る。UV の置き方が変わっても、模様は同じ所に出る。
- BaseColor は光の当たる面、ShadeColor は影の面の色。くぼみの線・角の明るい線・まわりの影も描き込む。
- Zones は色違いの塗り分け: R 白い殻（Light）、G 黒い布と樹脂（Dark）、B 差し色（Accent）、A 光と同じ色（Core）。どれでもない所（金属・真鍮・
  橙・紙）は 0 で、色違いでも同じ色のまま。模様は、塗った役の重みも一緒に書く。
"""
import math
import os
import sys

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
from paintkit import mix, project, save, smooth, text_mask                                                      # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
FOLDER = os.path.join(ROOT, 'Assets', '_Project', 'Models', 'Characters', 'StormRunner', 'Textures')
FONTS = os.path.join(ROOT, 'Assets', '_Project', 'Resources', 'Fonts')
BLACK, BOLD = os.path.join(FONTS, 'Orbitron-Black.ttf'), os.path.join(FONTS, 'Orbitron-Bold.ttf')

LIGHT, DARK, ACCENT, CORE = range(4)
# 材質: 光の当たる面の色、影の面の色、色違いの役（None は変えない）。Unity の StormRunnerModelBuilder の Zones["Gear"] と同じ値
PAINT = dict(shell=('F3F5FB', 'B9C1DC', LIGHT), web=('2B3040', '171A25', DARK), rubber=('20242F', '11131B', DARK), glove=('2A2F3E', '161924', DARK), patch=('232735', '141722', DARK),
             screen=('0F1822', '0B1118', DARK), lime=('C6F20A', '82C200', ACCENT), turq=('14D8C6', '0591A0', CORE), lens=('14CFC6', '067E94', CORE), bottle=('5FE0D6', '1C9FA6', CORE),
             metal=('8791A8', '474E66', None), gold=('E8BC62', '9A6A30', None), dial=('FAF6E8', 'CFC2A6', None), orange=('FF7A1A', 'C84A10', None), card=('FCFCFF', 'C8CDE4', None),
             cloth=('FFFFFF', 'CBD0E8', None), reflect=('DCE1EC', '98A1BC', None))
INK = 'rgb'


def rgb(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


class Face:
    """部品 1 つの、絵の点の列。u・v・w は元の平らな座標（mm）、side は絵の表と裏（裏から見る面では u を裏返して文字を読めるようにする）。"""

    def __init__(self, sheet, name):
        i = sheet.names.index(name)
        self.name, self.mat, self.at = name, sheet.mats[i], sheet.of[i]
        q = sheet.local[self.at] * 1000
        self.u, self.v, self.w = q[:, 0], q[:, 1], q[:, 2]
        self.side = sheet.side[self.at]
        self.pos, self.nor = sheet.pos[self.at], sheet.nor[self.at]
        self.ao, self.cav, self.edge = sheet.ao[self.at], sheet.cav[self.at], sheet.edge[self.at]
        self.fine, self.turn = sheet.fine[i], sheet.turn[i]             # 1 mm が何画素か、輪の帯の 1 周の長さ（mm。輪でなければ 0）
        self.rim = 1.0                                  # 角の明るい線の強さ
        self.aa = .5 / self.fine                        # ふちのぼかし（mm）
        a, b, self.role = PAINT[self.mat]
        n = len(self.at)
        self.lit, self.shade = np.tile(rgb(a), (n, 1)), np.tile(rgb(b), (n, 1))
        self.zone = np.zeros((n, 4), np.float32)
        if self.role is not None:
            self.zone[:, self.role] = 1

    # ---------------------------------------------------------------- 形（0〜1 のマスク）

    def inside(self, d):
        """境目までの距離 d（mm。内側が負）から、ふちをぼかしたマスク。"""
        return np.clip(.5 - d / (2 * self.aa), 0, 1)

    def line(self, d, half):
        return self.inside(np.abs(d) - half)

    def box(self, u, v, hu, hv):
        return self.inside(np.maximum(np.abs(u) - hu, np.abs(v) - hv))

    def hexagon(self, u, v, r):
        """左右がとがった六角形の、境目までの距離。r は角までの長さ。"""
        return np.maximum(np.abs(v), np.abs(v) * .5 + np.abs(u) * .8660254) - r * .8660254

    def chevron(self, u, v, tall, thick, lean=.7):
        """u の正の向きへとがった「>」。原点は先。"""
        return self.inside(np.maximum(np.abs(u + np.abs(v) * lean + thick * .5) - thick * .5, np.abs(v) - tall))

    def dash(self, along, length, gap):
        """破線の、線のある所。"""
        k = np.mod(along, length + gap)
        return self.inside(np.maximum(-k, k - length))

    def text(self, words, u, v, tall, font=BLACK, lean=0.0, turn=0.0, wide=None):
        """文字のマスク。(u, v) は文字の真ん中、tall は大文字の高さ（mm）。turn は左回り（度）、lean は傾き。裏の面では裏返す。"""
        x, y = (self.u - u) * self.side, self.v - v
        if turn:
            c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
            x, y = x * c + y * s, y * c - x * s
        x = x - y * lean
        px = max(10, int(round(tall * self.fine * 2 * 1.39)))                # Orbitron の大文字の高さは、字の大きさの 0.72 倍
        m = text_mask(words, font, px, 4)
        m = cv2.GaussianBlur(m, (0, 0), .75)
        scale = tall / (px * .72)                                           # 1 画素の大きさ（mm）
        h, w = m.shape
        return project(m, x, y, (w - 1) * scale if wide is None else wide * w / (w - 8), (h - 1) * scale)

    # ---------------------------------------------------------------- 塗る

    def fill(self, m, lit, shade=None, role=None, k=1.0):
        """マスク m の所を塗る。shade を省くと、影の側は暗く青くした色。role は色違いの役（None はどの役でもない）。"""
        a = rgb(lit) if isinstance(lit, str) else lit
        b = a * np.array((.70, .74, .84), np.float32) if shade is None else rgb(shade) if isinstance(shade, str) else shade
        m = np.asarray(m, np.float32) * k
        self.lit, self.shade = mix(self.lit, a, m[:, None]), mix(self.shade, b, m[:, None])
        z = np.zeros(4, np.float32)
        if role is not None:
            z[role] = 1
        self.zone = mix(self.zone, z, m[:, None])

    def tone(self, m, k):
        """マスク m の所の明るさを k 倍にする（色の役は変えない）。1 より大きければ白へ寄せる。"""
        m = np.asarray(m, np.float32)[:, None]
        for name in ('lit', 'shade'):
            c = getattr(self, name)
            to = c * k if k <= 1 else c + (1 - c) * (k - 1)
            setattr(self, name, mix(c, to, m))

    def accent(self, m, k=1.0):
        self.fill(m, *PAINT['lime'][:2], ACCENT, k)

    def core(self, m, k=1.0):
        self.fill(m, *PAINT['turq'][:2], CORE, k)

    def white(self, m, k=1.0):
        self.fill(m, *PAINT['shell'][:2], LIGHT, k)

    def dark(self, m, k=1.0):
        self.fill(m, *PAINT['web'][:2], DARK, k)

    def stitch(self, d, along, k=.75):
        """縫い目。d はふちからの距離（0 の所に縫う）。"""
        self.fill(self.line(d, .45) * self.dash(along, 4.2, 2.4), '7C869F', '4B5470', DARK, k)

    def finish(self):
        """くぼみの線・まわりの影・角の明るい線を、最後に重ねる。"""
        gap, soft, rim = smooth(.62, .20, self.cav), smooth(.92, .40, self.ao), smooth(.22, .55, self.edge)
        pale = self.lit.mean(1) > .55
        self.lit = mix(self.lit, self.shade, (.62 * soft)[:, None])
        ink = np.where(pale[:, None], self.shade * .62, self.shade * .55)
        self.lit, self.shade = mix(self.lit, ink, (.80 * gap)[:, None]), mix(self.shade, ink * .85, (.70 * gap)[:, None])
        up = np.where(pale, .75, .30) * rim * (1 - gap) * self.rim
        self.lit = mix(self.lit, 1.0, up[:, None])
        self.shade = mix(self.shade, self.lit, (rim * .40 * (1 - gap) * self.rim)[:, None])


class Sheet:
    def __init__(self, work):
        z = dict(np.load(os.path.join(work, 'gear_maps.npz')))
        self.names, self.mats, self.turn = [str(n) for n in z['names']], [str(m) for m in z['mats']], z['turn']
        self.size = z['pid'].shape[0]
        # 影の絵の粒をならす（部品のない所を数えない平均）
        ok = z['cover'].astype(np.float32)
        for key, r in (('ao', 2.2), ('cav', 1.0), ('edge', .7)):
            z[key] = cv2.GaussianBlur(z[key] * ok, (0, 0), r) / np.maximum(cv2.GaussianBlur(ok, (0, 0), r), 1e-3)
        self.pos, self.nor = z['pos'].reshape(-1, 3), z['nor'].reshape(-1, 3)
        self.ao, self.cav, self.edge = (z[k].ravel() for k in ('ao', 'cav', 'edge'))
        self.part, self.local, self.side, self.near = self._raster(z['tri_uv'], z['tri_local'], z['tri_part'])
        self.of = [np.nonzero(self.part == i)[0] for i in range(len(self.names))]
        # 部品ごとの細かさ: 絵の面積 ÷ 元の面積
        t, q, i, n = z['tri_uv'], z['tri_local'], z['tri_part'], len(self.names)
        d, e = t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]
        a = np.abs(d[:, 0] * e[:, 1] - d[:, 1] * e[:, 0]) * self.size ** 2
        b = np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]), axis=1) * 1e6
        self.fine = np.sqrt(np.bincount(i, a, n) / np.maximum(np.bincount(i, b, n), 1e-9))

    def _raster(self, uv, local, owner):
        """三角ごとに、中の画素へ元の座標を書く。"""
        n = self.size
        part = np.full((n, n), -1, np.int16)
        out = np.zeros((n, n, 3), np.float32)
        side = np.ones((n, n), np.float32)
        p = uv * n - .5
        d1, d2 = local[:, 1, :2] - local[:, 0, :2], local[:, 2, :2] - local[:, 0, :2]
        e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        # 絵の置き方は、裏返さないので、絵の上の回り方が面の表の向き
        turn = np.sign(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) * np.sign(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0])
        lo = np.maximum(np.floor(p.min(1)).astype(int), 0)
        hi = np.minimum(np.ceil(p.max(1)).astype(int), n - 1)
        for i in range(len(p)):
            (ax, ay), (bx, by), (cx, cy) = p[i]
            det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
            if abs(det) < 1e-6:
                continue
            (x0, y0), (x1, y1) = lo[i], hi[i]
            x, y = np.arange(x0, x1 + 1)[None], np.arange(y0, y1 + 1)[:, None]
            s = ((x - ax) * (cy - ay) - (cx - ax) * (y - ay)) / det
            t = ((bx - ax) * (y - ay) - (x - ax) * (by - ay)) / det
            pad = .75 / max(1.0, math.sqrt(abs(det)))
            ok = (s >= -pad) & (t >= -pad) & (s + t <= 1 + pad)
            if not ok.any():
                continue
            r = 1 - s - t
            q = local[i]
            view = np.s_[y0:y1 + 1, x0:x1 + 1]
            out[view][ok] = (r[ok][:, None] * q[0] + s[ok][:, None] * q[1] + t[ok][:, None] * q[2])
            part[view][ok] = owner[i]
            side[view][ok] = turn[i] or 1
        # 部品のない所は、いちばん近い画素の色を後で写す（絵の境目がにじんでも、ほかの色が出ないように）
        _, label = cv2.distanceTransformWithLabels((part < 0).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
        where = np.zeros(label.max() + 1, np.int64)
        inside = np.nonzero((part >= 0).ravel())[0]
        where[label.ravel()[inside]] = inside
        return part.ravel(), out.reshape(-1, 3), side.ravel(), where[label.ravel()]


# ---------------------------------------------------------------- 材質ごとの下地

def ground(f):
    m = f.mat
    if m in ('web', 'glove'):
        # 織り目: 帯に沿った細いうね
        f.tone(.5 + .5 * np.sin(f.v * 2 * math.pi / 3.2), 1.035)
    elif m in ('metal', 'gold'):
        # 金属の映り込み: 斜めの広い光と、その隣の細い光
        q = np.mod((f.pos @ np.array((.45, -.30, .84), np.float32)) * 1000 / 17, 1)
        f.tone(np.maximum(f.box(q * 17 - 5.0, 0 * q, 2.6, 9), .8 * f.box(q * 17 - 9.8, 0 * q, .6, 9)), 1.55 if m == 'gold' else 1.42)
        f.tone(smooth(.0, -1.0, f.nor[:, 2]), .80)
    elif m == 'shell':
        # 白い殻: 下へ行くほど、うすく青い
        f.tone(smooth(.25, -.9, f.nor[:, 2]), .93)
    elif m == 'bottle':
        glass(f)
    elif m == 'cloth':
        f.tone(smooth(-24, -50, f.w), .95)


def glass(f):
    """やわらかい水筒: 中の水と、縦の光。"""
    r = np.arctan2(f.v, f.u)
    air = smooth(70.0, 72.0, f.w + 1.6 * np.sin(r * 2))
    f.fill(air, 'C9FAF3', '63C6C8', CORE)
    f.fill(f.line(f.w + 1.6 * np.sin(r * 2) - 71, .7), 'FFFFFF', 'A8E8E6', CORE, .9)
    f.fill(f.line((np.mod(r + .5, 2 * math.pi) - math.pi) * 20, 2.2) * smooth(4, 14, f.w), 'E8FFFB', 'A8EDE8', CORE, .85)
    for i in range(5):
        f.fill(f.box((np.mod(r + 2.2, 2 * math.pi) - math.pi) * 20, f.w - 22 - 10 * i, 4.2 if i % 2 == 0 else 2.6, .6), 'FFFFFF', 'BFE9E8', CORE, .9)


# ---------------------------------------------------------------- 部品ごとの模様

def wrap(f):
    """輪の帯の u を、−半周〜半周に直す（0 が外側の真ん中）。"""
    return np.mod(f.u + f.turn / 2, f.turn) - f.turn / 2


def belt(f):
    for s in (-1, 1):
        f.stitch(f.v - s * 11.0, f.u)


def bands(f):
    s = 4.0 if f.name.startswith('Flask') else np.max(np.abs(f.v)) - 2.2
    for k in (-1, 1):
        f.stitch(f.v - k * s, f.u, .6)


def strap(f):
    """調節の穴のある樹脂の帯。"""
    f.fill(f.inside(np.hypot(np.mod(f.u, 13) - 6.5, f.v) - 1.7), '0A0C12', '07080C', DARK)
    f.fill(f.line(np.hypot(np.mod(f.u, 13) - 6.5, f.v) - 2.3, .4), '5A6379', '3A4158', DARK, .7)


def visor(f):
    """バイザーの透明な板: 上は深い青緑、下は黄緑へ。白い映り込みと、小さな照準の表示。"""
    t = np.clip((f.v * .9 + 14 + f.u * f.u * .0016) / 34, 0, 1)
    f.fill(smooth(.62, 1.05, t), '0A9FB4', '056A84', CORE)
    f.fill(smooth(.30, -.02, t), 'BDF01C', '6FB40A', ACCENT)
    d = f.u - f.v * .62
    fade = smooth(-20, 6, f.v)
    for at, half, k in ((-47, 9.5, .62), (-33.5, 1.6, .62), (36, 3.4, .42), (43, 1.0, .42)):
        f.fill(f.line(d - at, half) * (.35 + .65 * fade), 'FFFFFF', 'C9F4F4', CORE, k)
    u = f.u - 56
    f.fill(f.line(f.hexagon(u, f.v + 1, 8.5), .55), 'FFFFFF', 'D8FFFA', CORE, .85)
    f.fill(f.line(f.hexagon(u, f.v + 1, 4.0), .45), 'FFFFFF', 'D8FFFA', CORE, .7)
    f.fill(np.maximum(f.box(np.abs(u) - 12.2, f.v + 1, 2.2, .5), f.box(u, np.abs(f.v + 1) - 11.0, .5, 1.6)), 'FFFFFF', 'D8FFFA', CORE, .85)
    f.fill(f.box(np.mod(f.u, 6) - 3, f.v + 13.2 - .0011 * f.u ** 2, .5, 1.5) * (np.abs(f.u) < 40), 'FFFFFF', 'E4FFE0', ACCENT, .75)


def frame(f):
    """バイザーの枠: 上の縁の内側に細い灰色の線、こめかみに黄緑の印。"""
    f.accent(f.inside(np.abs(np.abs(f.u) - 80) * .9 + np.abs(f.v - 9) * .35 - 2.6))


def pod(f):
    r = np.hypot(f.u, f.v)
    a = np.degrees(np.arctan2(f.v, f.u))
    f.dark(f.line(r - 23.4, .55), .55)
    f.accent(f.line(r - 20.6, 1.6) * (np.abs(np.mod(a + 60, 360) - 180) < 24))
    f.dark(f.line(r - 20.6, 1.2) * (np.abs(np.mod(a - 40, 360) - 180) < 9))


def pony(f):
    """髪の根元の筒: 差し色の帯と、細い切れ目。"""
    a = np.degrees(np.arctan2(f.v, f.u))
    f.accent(f.line(f.w + 7.4, 1.2))
    f.dark(f.line((np.mod(a, 60) - 30) * .53, .6) * f.inside(np.abs(f.w - 9.5) - 3.0), .6)


def bag(f):
    """配達バッグの殻: 合わせ目、下の角の注意の縞、取り扱いの印、バーコード。"""
    f.dark(f.line(f.w - 38, .7) * (np.hypot(f.nor[:, 0], f.nor[:, 2]) > .3), .55)
    back = f.w > 60
    # 2 本の帯の間: 天地無用の矢印 2 本と線、割れ物の文字
    for k in (0, 11):
        u, v = f.u - 23 - k, f.v + 28
        arrow = np.maximum(f.inside(np.maximum(np.abs(u) * 1.25 + (v - 1) - 6, -(v - 1))), f.box(u, v + 4.0, 1.5, 5.4))
        f.dark(arrow * back, .9)
    f.dark(f.box(f.u - 28.5, f.v + 40, 11.5, .8) * back, .9)
    f.fill(f.text('FRAGILE', -13, -27.5, 6.4) * back, *PAINT['orange'][:2])
    bars = np.isin(np.floor((f.u + 34) / 1.5).astype(int) % 23, (0, 2, 3, 6, 8, 9, 12, 14, 17, 18, 21))
    f.dark(f.box(f.u + 13, f.v + 37.4, 20.5, 2.8) * bars * back)
    # 側面の下の、差し色の三角
    f.accent(f.inside((np.abs(f.v + 66) + np.abs(f.w - 11) * 1.0) - 17) * (np.abs(f.u) > 100))


def flap(f):
    edge = np.abs(np.abs(f.u) - 72.5)
    f.stitch(edge, f.v + f.w)
    f.accent(f.inside(f.v + 3.2) * (f.w > 60))


def plate(f):
    """バッグの札: 資料の言葉（徒歩で荷物を届ける）。"""
    top = f.w > 78
    f.dark(f.line(f.hexagon(f.u, f.v, 0) * 0 + np.maximum(np.abs(f.v) - 10.6, np.abs(f.u) + np.abs(f.v) * .46 - 32.6), .45) * top, .8)
    f.dark(f.text('DELIVERY', 0, 3.3, 6.6) * top)
    f.dark(f.text('ON FOOT', 5.2, -5.4, 4.0, BOLD) * top)
    for k in range(3):
        f.dark(f.chevron(f.u + 16.4 - 3.8 * k, f.v + 5.4, 2.2, 1.8) * top)


def dial(f):
    """走った距離の計器: 目盛り・数字・上がりきった所の橙。"""
    r, a = np.hypot(f.u, f.v), np.degrees(np.arctan2(f.u, f.v))                 # 上が 0、右回り
    face = f.w > 5.9
    f.fill(f.line(r - 19.4, 1.3) * ((a > 84) & (a < 135)) * face, *PAINT['orange'][:2])
    for i in range(28):
        q = math.radians(-135 + 10 * i)
        d = np.abs(f.u * math.cos(q) - f.v * math.sin(q))
        out = f.u * math.sin(q) + f.v * math.cos(q)
        big = i % 3 == 0
        f.fill(f.inside(np.maximum(d - (.55 if big else .3), np.abs(out - (17.2 if big else 18.0)) - (2.9 if big else 1.6))) * face, '2A2F40', '1B1F2C')
    for i in range(0, 10, 3):
        q = math.radians(-135 + 30 * i)
        f.fill(f.text(str(i), 11.2 * math.sin(q), 11.2 * math.cos(q), 3.6, BOLD) * face, '2A2F40', '1B1F2C')
    f.fill(f.text('km', 0, -11.5, 3.4, BOLD) * face, '2A2F40', '1B1F2C')


def gold(f):
    r, a = np.hypot(f.u, f.v), np.degrees(np.arctan2(f.v, f.u))
    f.fill(f.line(r - 27.6, .5) * (f.w < 7), '6E4518', '4A2E10')
    f.fill(f.line((np.mod(a, 12) - 6) * .5, .45) * (r > 27.9), '7E5420', '56370F', None, .8)


def streamer(f):
    """吹き流し: ふちの線と、先へ向かう山形。"""
    long = -f.v.min()
    k = -f.v / long
    lime = f.mat == 'lime'
    paint = f.dark if lime else f.core
    half = 22.5 if lime else 20.5
    f.tone(smooth(.0, .16, k) * 0 + smooth(.14, .0, k), .80)
    f.tone(smooth(.45, 1.0, k), .93)
    paint(f.line(np.abs(f.u) - (half - 4.4), .8) * (k > .05), .85)
    for i in range(4 if lime else 3):
        # 下（v の負）へとがった山形。先へ行くほど細い
        paint(f.chevron(-f.v - long * (.70 if lime else .60) - i * 17, f.u, half - 7.5, 8.5 - 1.7 * i, .62), .95)
    if lime:
        f.dark(f.text('STORM RUNNER', 0, -long * .34, 10.5, BLACK, .0, -90))
    else:
        f.dark(f.text('RUN', 0, -long * .30, 10.5, BLACK, .0, -90))


def pouch(f):
    out = f.w > 22
    f.accent(f.box(f.u, f.v + 21, 14, 1.3) * out)
    f.dark(f.box(f.u + 4, f.v + 25, 10, .6) * out, .55)
    f.dark(f.line(f.w - 12, .6) * (np.hypot(f.nor[:, 0], f.nor[:, 1]) > .3) * (np.abs(f.v) < 40), .4)


def entry(f):
    """陸上大会の参加証。"""
    f.fill(f.inside(16 - f.v), *PAINT['turq'][:2], CORE)
    f.fill(f.text('ENTRY', 0, 11.4, 5.4), '20242F', '11131B')
    for i in range(4):
        # 走路の線
        f.fill(f.line((f.u * f.side - (f.v + 2) * .7) + 8.5 - 5.6 * i, 1.05) * f.inside(np.abs(f.v + 3) - 8.2) * f.inside(np.abs(f.u) - 14.2), 'C6F20A' if i % 2 else '14D8C6', '82C200' if i % 2 else '0591A0', ACCENT if i % 2 else CORE)
    f.fill(f.text('TRACK', 0, -15.2, 3.0, BOLD), '20242F', '11131B')
    bars = np.isin(np.floor((f.u + 14) / 1.2).astype(int) % 21, (0, 1, 3, 5, 6, 9, 11, 14, 15, 17, 20))
    f.fill(f.box(f.u, f.v + 21.6, 13, 2.6) * bars, '20242F', '11131B')


def town(f):
    """腕の札入れの紙: 歩いて回る道の地図。"""
    f.fill(np.ones(len(f.u)), 'F4F1E6', 'C9C5CC')
    x, y = f.u + f.v * .16, f.v - f.u * .10
    for at, half in ((-13, 1.2), (-1, 1.8), (12, 1.0)):
        f.fill(f.line(x - at, half), 'FFFFFF', 'DDDEEA')
    for at, half in ((-19, 1.0), (-6, 1.6), (8, 1.0), (20, 1.4)):
        f.fill(f.line(y - at, half), 'FFFFFF', 'DDDEEA')
    f.fill(f.box(x - 6, y - 14, 4.2, 4.6), 'BFE8B0', '90BFA0', None, .9)
    f.core(f.line(y + 26 + 2.2 * np.sin(x * .22), 2.6), .75)
    way = np.array([(-13, -24), (-13, -6), (-1, -6), (-1, 8), (12, 8), (12, 19)], float)
    for a, b in zip(way, way[1:]):
        d = b - a
        t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / (d @ d), 0, 1)
        f.fill(f.inside(np.hypot(x - a[0] - d[0] * t, y - a[1] - d[1] * t) - 1.35), '20242F', '11131B', DARK)
        f.accent(f.inside(np.hypot(x - a[0] - d[0] * t, y - a[1] - d[1] * t) - .75))
    f.fill(f.inside(np.hypot(x - 12, y - 19) - 3.6), *PAINT['orange'][:2])
    f.fill(f.inside(np.hypot(x - 12, y - 19) - 1.4), 'FFFFFF', 'E8E8F4')
    f.fill(f.inside(np.hypot(x + 13, y + 24) - 2.4), '20242F', '11131B')


def arm(f):
    """左の腕章: 前の側に、進む向きの山形 3 つ。"""
    for k in (-1, 1):
        f.stitch(f.v - k * 10.0, f.u)
    for i in range(3):
        f.accent(f.chevron(-(f.u + 31) - 7.5 * i + 7.5, f.v, 6.5, 4.0))


def reflect(f):
    """反射材: 細かな菱形の目と、斜めの帯。"""
    a, b = f.u + f.v, f.u - f.v
    f.tone(np.maximum(f.line(np.mod(a, 5) - 2.5, .35), f.line(np.mod(b, 5) - 2.5, .35)), .90)
    q = np.mod(f.u - np.abs(f.v) * .8, 30)
    f.accent(f.inside(np.abs(q - 7.5) - 5.2))
    f.dark(f.inside(np.abs(q - 15.6) - 1.5))


def emblem(f):
    """背中の当て布: 風を切る 3 本の斜線と名前。"""
    x = f.u * f.side
    lean = 12 / 54                                                     # 当て布の左右のふちの傾き
    d = np.maximum(np.abs(f.v) - 23.4, np.abs(x - f.v * lean) - 70.0)
    f.fill(f.line(d, .55), '6B7690', '434B64', DARK, .9)
    s = x - f.v * .42
    for i, (at, half) in enumerate(((-60.5, 3.6), (-51.5, 2.4), (-44.8, 1.3))):
        f.accent(f.line(s - at, half) * f.inside(np.abs(f.v) - 16.5))
    f.white(f.text('STORM', 11.5, 6.8, 13.2, BLACK, .22))
    f.accent(f.text('RUNNER', 7.6, -10.2, 9.4, BLACK, .22))


def button(f):
    """缶バッジ 1: 風の渦。"""
    top = f.w > 1.6
    for r0, a0, sweep, half in ((6.6, 20, 250, .95), (3.6, 200, 230, .85)):
        r, a = np.hypot(f.u, f.v), np.degrees(np.arctan2(f.v, f.u))
        k = np.mod(a - a0, 360) / sweep
        f.dark(f.line(r - r0 + 1.6 * k, half * (1.15 - .5 * np.clip(k, 0, 1))) * (k < 1) * top)
    f.dark(f.line(np.hypot(f.u, f.v) - 10.3, .4) * top, .7)


def pin(f):
    """缶バッジ 2: 六角の核。"""
    d = np.maximum(np.abs(f.u), np.abs(f.u) * .5 + np.abs(f.v) * .8660254)
    f.core(f.line(d - 6.0, 1.1) * (f.w > 1.6))
    f.dark(f.inside(d - 2.6) * (f.w > 1.6))


def watch(f):
    f.fill(f.text('10:28', 0, 3.6, 6.2, BLACK), 'EFFFFB', 'BFEDE8', LIGHT)
    f.fill(f.text('RUN', -8.2, -4.6, 2.6, BOLD), 'C6F20A', '82C200', ACCENT)
    beat = np.interp(f.u, [-13, -3, -1.2, 1, 3, 5, 6.4, 8, 13], [-9, -9, -6.8, -11.5, -4.2, -11, -8, -9, -9])
    f.fill(f.line(f.v - beat, .55) * (np.abs(f.u) < 12.6), '2FF5DF', '18A8A0', CORE)
    f.fill(f.line(f.v + 1.0, .25) * (np.abs(f.u) < 12.6), '3A5266', '283A4A', DARK)


def knee(f):
    """ひざの支え: 編み目のうね、外側に縦の文字、両わきに細い線。"""
    u = wrap(f)
    f.tone(.5 + .5 * np.sin(u * 2 * math.pi / 4.4), 1.06)
    f.fill(f.line(np.abs(u) - 22, .9), *PAINT['turq'][:2], CORE, .9)
    x = f.u
    f.u = u
    f.white(f.text('RUNNER', 0, 0, 13.0, BLACK, 0, 90), .92)
    f.u = x


def sleeve(f):
    """装着具の下の筒: 編み目と、内側の縦の文字。"""
    u = wrap(f)
    f.tone(.5 + .5 * np.sin(u * 2 * math.pi / 4.4), 1.06)
    v = f.v + 113
    f.accent(f.line(np.abs(u) - 41, .8) * smooth(20, 40, v) * smooth(206, 180, v), .9)


def dock(f):
    """装着具の殻: 合わせ目の線、受けの向きの印、角の注意の縞。"""
    top = f.w > 3.5
    f.dark(f.line(np.maximum(np.abs(f.u) - 25, np.abs(f.v + 2) - 36) - np.clip(28 - np.abs(f.u), 0, 6) * 0, .5) * top, .55)
    f.dark(f.line(np.abs(f.u) * .55 + f.v - 60, .5) * top * (np.abs(f.u) > 6), .55)
    f.core(f.box(np.abs(f.u) - 32.5, f.v + 4, 1.1, 21) * top)
    stripes = f.line(np.mod(f.u + f.v, 7) - 3.5, 1.6)
    f.dark(stripes * f.box(f.u, f.v + 53, 22, 3.4) * top)
    for k in (-1, 1):
        f.accent(f.inside(np.maximum(np.abs(f.u - k * 14) * 1.2 + (f.v - 45) - 4, -(f.v - 45))) * top)


def crest(f):
    f.dark(f.text('LOCK', 0, 79, 5.4) * (f.w > 6))


def kneeplate(f):
    f.dark(f.line(np.maximum(np.abs(f.u) + np.maximum(np.abs(f.v) - 14, 0) * .85 - 26, np.abs(f.v) - 30.5), .5) * (f.w > 4), .5)


def wing(f):
    """腰の当て布: ふちの縫い目と、後ろへ流れる山形。"""
    top = f.w > 3.5
    s = 1 if f.name.endswith('L') else -1
    f.stitch((np.abs(f.v - 2) - 15) + np.clip(np.abs(f.u) - 26, 0, 40) * .4, f.u, .8 * top)
    for i in range(3):
        f.accent(f.chevron(s * f.u + 8 - 8 * i, f.v - 1, 6.0, 3.6) * top, 1 - .28 * i)


def tape(f):
    """テーピングの布: 斜めの織り目と、貼る向きの印。"""
    f.rim = 0.0
    f.tone(f.line(np.mod(f.u + f.v, 3.4) - 1.7, .5), .95)
    for i in range(3):
        f.fill(f.chevron(f.v - 50 + 9 * i, f.u, 6.0, 3.0), 'FFFFFF', 'D6F2EE', None, .72)


def heel(f):
    f.dark(f.line(f.v, .5) * (np.abs(f.u) > 14), .45)


def lace(f):
    f.dark(f.text('LAP', 0, 0, 4.6, BLACK))


def doll(f):
    """てるてる坊主の顔（u の正の向き）。"""
    if f.name != 'CharmHead':
        return
    k = 1.22
    x, y = f.v, f.w / k + 11.0
    face = f.u > 2
    for s in (-1, 1):
        f.fill(f.inside(np.hypot((x - s * 4.6) * 1.0, (y - .6) * .72) - 1.35) * face, '20242F', '11131B')
        f.fill(f.inside(np.hypot((x - s * 7.6) * .8, (y + 2.6) * 1.2) - 1.7) * face, 'FFB3B0', 'E08F9C', None, .85)
    f.fill(f.line(y + 2.9 - np.abs(x) ** 2 * .10, .45) * (np.abs(x) < 3.0) * face, '20242F', '11131B')


def slot(f):
    """六角のねじの穴。"""
    f.fill(f.inside(f.hexagon(f.u, f.v, np.max(np.abs(f.u)) * .50)) * (f.w > 1.0), '1B1F2C', '11141C')


def core(f):
    f.core(f.inside(f.hexagon(f.u, f.v, 2.6)) * (f.w > 10.5))


def tag(f):
    """金属の札: 打ち出した線。"""
    f.fill(f.inside(np.hypot(f.u, f.v - 13) - 1.5), '20242F', '11131B')
    for i in range(4):
        f.fill(f.box(f.u, f.v - 5 + 4.4 * i, 3.6 - .7 * (i % 2), .55), '4A5168', '2C3146')


def glove(f):
    f.tone(smooth(.2, -.6, f.nor[:, 2]), .86)


def ribs(f):
    f.tone(f.line(np.mod(f.u, 5) - 2.5, .7), .82)


MARKS = dict(Belt=belt, HeadStrap=bands, GloveStrap=bands, FlaskBand0=bands, FlaskBand1=bands, ArmReflectHem0=None, DockStrap0=strap, DockStrap1=strap, WatchBand=strap, VisorLens=visor, VisorFrame=frame,
             PodShellL=pod, PodShellR=pod, PonyCuff=pony, BagBody=bag, BagFlap=flap, BagPlate=plate, DialFace=dial, DialCase=gold, StreamerA=streamer, StreamerB=streamer, Pouch=pouch,
             EntryCard=entry, Card=town, ArmBand=arm, ArmReflect=reflect, BackPatch=emblem, Badge0=button, Badge1=pin, WatchFace=watch, KneeSleeve=knee, DockSleeve=sleeve, DockShell=dock,
             DockCrest=crest, KneePlate=kneeplate, Tape0=tape, Tape1=tape, HeelClipL=heel, HeelClipR=heel, LaceChipFace=lace, CharmHead=doll, BuckleCore=core, MetalTag=tag, Glove=glove,
             KneeHem0=ribs, HipWingL=wing, HipWingR=wing, KneeHem1=ribs, DockHem0=ribs, DockHem1=ribs, BeltRib=ribs)


def main():
    work = os.path.abspath(sys.argv[1])
    folder = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else FOLDER
    s = Sheet(work)
    n = s.size
    lit, shade, zone = np.zeros((n * n, 3), np.float32), np.zeros((n * n, 3), np.float32), np.zeros((n * n, 4), np.float32)
    for name, mat in zip(s.names, s.mats):
        if mat == 'light':
            continue
        f = Face(s, name)
        if not len(f.at):
            print('絵のない部品', name)
            continue
        ground(f)
        mark = MARKS.get(name) or (slot if 'Bolt' in name else None)
        if mark:
            mark(f)
        f.finish()
        lit[f.at], shade[f.at], zone[f.at] = f.lit, f.shade, f.zone
    for suffix, a in (('BaseColor', lit), ('ShadeColor', shade)):
        save(os.path.join(folder, f'T_SR_Gear_{suffix}.png'), np.clip(a[s.near], 0, 1).reshape(n, n, 3))
    z = np.clip(zone[s.near], 0, 1).reshape(n, n, 4)
    save(os.path.join(folder, 'T_SR_Gear_Zones.png'), z[..., :3], z[..., 3])
    # 光る線の材質（Airerage/CharacterLit）に渡す、1 色だけの絵: 全部が塗装で、全部が光る
    for suffix, rgb, a in (('Base', (.737, .737, .737), 1), ('Paint', (1, 0, 0), 0), ('Mask', (0, 1, 1), .5)):
        save(os.path.join(folder, f'T_SR_GearLight_{suffix}.png'), np.full((4, 4, 3), rgb, np.float32), np.full((4, 4), a, np.float32))
    print('塗った点', round(float((s.part >= 0).mean()), 3), '1mm の画素', round(float(np.median(s.fine)), 2))


if __name__ == '__main__':
    main()
