"""顔の部品の位置・輪郭・影を、絵の上で測って、手本の画面と自分のモデルを同じ物差しで比べる（docs/27 4.7）。

手本の画面は reference_face.js で、自分のモデルは `model.sh <名前> face2 出力`（同じカメラの条件）で撮る。手本の画像はリポジトリに入れない（測った比だけを使う）。

python3 facecheck.py grid 絵.png 出力.png x0,y0,x1,y1 [--zoom 2] [--step 20]    拡大して目盛りを付ける（点の位置を読むため）
python3 facecheck.py ratio 点.json [--own 名前] [--body woman]                   点の表から、部品の位置と大きさの比を出す（手本の真ん中と幅、自分の値と差）
python3 facecheck.py outline 点.json [--own 名前] [--out 絵.png]                 正面の輪郭（あごの線）の幅を、目からあごまでを 1 とした高さごとに測る
python3 facecheck.py side 点.json 角度 [--own 名前] [--out 絵.png]               真横の、額から鼻・口・あごまでの線を重ねて比べる（鼻の先を 0、鼻の先からあご先までを 1 とする）
python3 facecheck.py shade 点.json [--own 名前]                                  肌の明るい所・影・ほお・首の影の色と、影の境目のぼけ（画素 ÷ 目からあご）を測る

点.json: {"名前": {"image": "絵の頭", "eye": [[右の目頭x,y],[右の目尻x,y],[左の目頭],[左の目尻]], "iris": [[右の左端x,右端x],[左の左端x,右端x]], "lid": [上のふちy,下のふちy],
          "brow": [眉の真ん中y], "nose": [x,y], "mouth": [[右の口角],[左の口角]], "chin": [x,y], "top": [x,y], "side": {"45": {"eye": [x,y], "chin": [x,y]}, …}}}
"""
import argparse
import json
import os
import sys

import cv2
import numpy as np


def read(path):
    im = cv2.imread(path, cv2.IMREAD_COLOR)
    if im is None:
        sys.exit(f'読めない: {path}')
    return im


def grid(a):
    x0, y0, x1, y1 = a.box
    im = read(a.picture)[y0:y1, x0:x1]
    z = a.zoom
    im = cv2.resize(im, None, fx=z, fy=z, interpolation=cv2.INTER_CUBIC)
    for x in range((x0 + a.step - 1) // a.step * a.step, x1, a.step):
        big = x % (a.step * 5) == 0
        cv2.line(im, (int((x - x0) * z), 0), (int((x - x0) * z), im.shape[0]), (0, 0, 255) if big else (160, 160, 160), 1)
        if big:
            cv2.putText(im, str(x), (int((x - x0) * z) + 2, 12), cv2.FONT_HERSHEY_SIMPLEX, .42, (0, 0, 255), 1, cv2.LINE_AA)
    for y in range((y0 + a.step - 1) // a.step * a.step, y1, a.step):
        big = y % (a.step * 5) == 0
        cv2.line(im, (0, int((y - y0) * z)), (im.shape[1], int((y - y0) * z)), (255, 0, 0) if big else (160, 160, 160), 1)
        if big:
            cv2.putText(im, str(y), (2, int((y - y0) * z) - 2), cv2.FONT_HERSHEY_SIMPLEX, .42, (255, 0, 0), 1, cv2.LINE_AA)
    cv2.imwrite(a.out, im)


def ratios(p):
    """正面の点から、部品の位置と大きさの比。長さの基準は「目からあご」（目の中心からあご先）。"""
    e = np.array(p['eye'], float)
    w = [abs(e[1][0] - e[0][0]), abs(e[3][0] - e[2][0])]
    gap = abs(e[2][0] - e[0][0])
    iris = np.array(p['iris'], float)
    c = iris.mean(1)
    eye_y = float(np.mean(p['lid']))
    U = p['chin'][1] - eye_y
    m = np.array(p['mouth'], float)
    out = {
        '目の幅 ÷ 目からあご': np.mean(w) / U,
        '目の高さ ÷ 目の幅': (p['lid'][1] - p['lid'][0]) / np.mean(w),
        '目と目の間 ÷ 目の幅': gap / np.mean(w),
        'ひとみの間 ÷ 目からあご': abs(c[1] - c[0]) / U,
        '虹彩の幅 ÷ 目の幅': np.mean(np.abs(iris[:, 1] - iris[:, 0])) / np.mean(w),
        '目の傾き（度。目尻が上なら正）': np.degrees(np.mean([np.arctan2(e[0][1] - e[1][1], w[0]), np.arctan2(e[2][1] - e[3][1], w[1])])),
        '鼻の印の高さ（目 0・あご 1）': (p['nose'][1] - eye_y) / U,
        '口の高さ（目 0・あご 1）': (m[:, 1].mean() - eye_y) / U,
        '口の幅 ÷ 目の幅': abs(m[1][0] - m[0][0]) / np.mean(w),
    }
    if 'brow' in p:
        out['眉の高さ（目 0・あご 1。上は負）'] = (p['brow'][0] - eye_y) / U
    if 'top' in p:
        out['目から頭のてっぺん ÷ 目からあご'] = (eye_y - p['top'][1]) / U
    return out


def ratio(a):
    d = json.load(open(a.points))
    ref = {k: ratios(v) for k, v in d.items() if k != a.own and v.get('eye')}
    own = ratios(d[a.own]) if a.own in d else {}
    keys = list(next(iter(ref.values())))
    print('測る所'.ljust(26), *[k[:8].ljust(8) for k in ref], '真ん中   下〜上        自分    差')
    for k in keys:
        v = [r.get(k, np.nan) for r in ref.values()]
        g = [q for q in v if q == q]
        mid, lo, hi = np.median(g), min(g), max(g)
        o = own.get(k)
        tail = '' if o is None else f'{o:7.3f} {o - mid:+.3f}' + ('' if lo <= o <= hi else '  ← 外')
        print(k.ljust(26), *[f'{q:8.3f}' for q in v], f'{mid:7.3f} {lo:6.3f}〜{hi:6.3f}', tail)


def skin(im, p, eye_y, U):
    """肌の色（Lab）: 目の下のほおの、左右の小さな四角の真ん中の値。"""
    lab = cv2.cvtColor(im, cv2.COLOR_BGR2Lab).astype(np.float32)
    cx, got = p['chin'][0], []
    for s in (-1, 1):
        x, y = int(cx + s * .30 * U), int(eye_y + .52 * U)
        r = int(.04 * U)
        got.append(lab[y - r:y + r, x - r:x + r].reshape(-1, 3))
    return lab, np.median(np.concatenate(got), 0)


def edge(row, base, start, step, tol, need=3):
    """start から step の向きへ、肌の色から離れる所（輪郭の線・髪・背景）までの画素数。"""
    run, x = 0, start
    while 0 <= x < len(row):
        run = run + 1 if np.linalg.norm((row[x] - base) * (1, 1.3, 1.3)) > tol else 0
        if run >= need:
            return abs(x - start) - need + 1
        x += step
    return np.nan


LEVEL = np.round(np.arange(0, 1.001, .05), 2)


def outline_of(im, p, tol=26):
    eye_y = float(np.mean(p['lid']))
    U = p['chin'][1] - eye_y
    lab, base = skin(im, p, eye_y, U)
    lab = cv2.GaussianBlur(lab, (3, 3), 0)
    cx = int(round(p['chin'][0]))
    out = []
    for t in LEVEL:
        y = int(round(eye_y + t * U))
        if t < .30:                                      # 目の高さでは、目より外から測り始める
            o = [abs(p['eye'][1][0] - cx) + .06 * U, abs(p['eye'][3][0] - cx) + .06 * U]
        else:
            o = [.17 * U if t < .72 else 0] * 2          # 口の上は、口の外から
        out.append([(edge(lab[y], base, int(cx + s * o[i]), s, tol) + o[i]) / U for i, s in enumerate((-1, 1))])
    return np.array(out)


def outline(a):
    d = json.load(open(a.points))
    R = {}
    for k, p in d.items():
        if p.get('eye'):
            R[k] = outline_of(read(p['image'] + '_0.png'), p)
    ref = [k for k in R if k != a.own]
    print('高さ ', *[k[:11].ljust(11) for k in ref], '真ん中', '自分（右 左）' if a.own in R else '')
    for i, t in enumerate(LEVEL):
        v = np.array([R[k][i] for k in ref])
        mid = np.nanmedian(v)
        print(f'{t:4.2f} ', *[f'{q[0]:5.2f} {q[1]:5.2f}' for q in v], f'{mid:6.3f}', f'{R[a.own][i][0]:6.3f} {R[a.own][i][1]:6.3f}' if a.own in R else '')


def contour(im, box, tol=30):
    """横顔の、いちばん前の線: 行ごとの、背景から肌（または肌の輪郭線）へ変わる所の x。背景の色は box の左の端の列から取る。顔は絵の左を向いていること。"""
    x0, y0, x1, y1 = box
    lab = cv2.cvtColor(cv2.GaussianBlur(im, (3, 3), 0), cv2.COLOR_BGR2Lab).astype(np.float32)[y0:y1, x0:x1]
    out = np.full(y1 - y0, np.nan)
    for i, row in enumerate(lab):
        bg = np.median(row[:6], 0)
        d = np.linalg.norm(row - bg, axis=1) > tol
        # 星のような小さな点を飛ばす: 続けて 12 画素以上、背景と違う所の始まり
        run = np.convolve(d, np.ones(12), 'valid') >= 12
        if run.any():
            out[i] = x0 + int(np.argmax(run))
    return out


def profile_of(im, q):
    """横顔の線を、鼻の先を (0, 0)、鼻の先からあご先までの高さを 1 とした表にする（x は後ろが正）。q: {"box": [x0,y0,x1,y1], "chin": あご先の y}"""
    x0, y0, x1, y1 = q['box']
    x = contour(im, q['box'], q.get('tol', 30))
    n = q.get('nose')
    i = int(n - y0) if n else int(np.nanargmin(x))
    L = q['chin'] - (y0 + i)
    T = np.round(np.arange(-.80, 1.001, .05), 2)
    rows = np.clip(np.round(i + T * L).astype(int), 0, len(x) - 1)
    v = np.where((i + T * L >= 0) & (i + T * L < len(x)), (x[rows] - x[i]) / L, np.nan)
    return T, v, L


def side(a):
    """真横（90 度）の輪郭。点.json の "side" に box と chin のある人だけを比べる。"""
    d = json.load(open(a.points))
    R = {k: profile_of(read(f"{p['image']}_{a.deg}.png"), p['side']) for k, p in d.items() if p.get('side')}
    ref = [k for k in R if k != a.own]
    print('高さ  ', *[k[:8].ljust(7) for k in ref], '真ん中  自分   差')
    T = next(iter(R.values()))[0]
    for i, t in enumerate(T):
        v = np.array([R[k][1][i] for k in ref])
        m = np.nanmedian(v) if np.isfinite(v).any() else np.nan
        o = R[a.own][1][i] if a.own in R else np.nan
        print(f'{t:5.2f} ', *[f'{q:7.3f}' for q in v], f'{m:7.3f} {o:7.3f} {o - m:+.3f}')
    if a.out:
        W = np.full((900, 700, 3), 255, np.uint8)
        for k in R:
            pts = np.array([(160 + 420 * x, 400 + 420 * t) for t, x in zip(T, R[k][1]) if x == x], np.int32)
            cv2.polylines(W, [pts], False, (0, 0, 230) if k == a.own else (170, 170, 170), 3 if k == a.own else 1, cv2.LINE_AA)
        cv2.imwrite(a.out, W)


def shade(a):
    """肌の色を、正面の絵の決まった場所で測る（明るい肌・額・ほおの外・首）。値は sRGB の 16 進と、明るい肌との Lab の差。"""
    d = json.load(open(a.points))
    for k, p in d.items():
        if not p.get('eye'):
            continue
        im = read(p['image'] + '_0.png')
        y = float(np.mean(p['lid']))
        U, cx = p['chin'][1] - y, p['chin'][0]
        lab, base = skin(im, p, y, U)
        out = []
        for name, (h, t) in {'明るい肌': (.30, .52), 'ほおの赤み': (.45, .27), 'あごの先': (0, .90), 'あごの横': (.36, .74), '首': (.10, 1.10)}.items():
            r, v = int(.025 * U), []
            for s_ in (-1, 1):
                x_, y_ = int(cx + s_ * h * U), int(y + t * U)
                v.append(im[y_ - r:y_ + r, x_ - r:x_ + r].reshape(-1, 3))
            c = np.median(np.concatenate(v), 0)
            L_ = cv2.cvtColor(np.uint8([[c]]), cv2.COLOR_BGR2Lab)[0, 0].astype(float)
            out.append(f"{name} {int(c[2]):02X}{int(c[1]):02X}{int(c[0]):02X} ({(L_[0] - base[0]) / 2.55:+.0f},{L_[1] - base[1]:+.0f},{L_[2] - base[2]:+.0f})")
        print(k.ljust(10), '  '.join(out))


def main():
    p = argparse.ArgumentParser()
    s = p.add_subparsers(dest='cmd', required=True)
    nums = lambda t: [int(q) for q in t.split(',')]
    q = s.add_parser('grid'); q.add_argument('picture'); q.add_argument('out'); q.add_argument('box', type=nums); q.add_argument('--zoom', type=float, default=2); q.add_argument('--step', type=int, default=20)
    for n in ('ratio', 'outline', 'shade'):
        q = s.add_parser(n); q.add_argument('points'); q.add_argument('--own'); q.add_argument('--out')
    q = s.add_parser('side'); q.add_argument('points'); q.add_argument('deg'); q.add_argument('--own'); q.add_argument('--out')
    a = p.parse_args()
    globals()[a.cmd](a)


if __name__ == '__main__':
    main()
