"""資料の動画と絵を、測れる形にする（docs/27 の 5 章の最初の手順）。

python3 frames.py turn 動画.mp4 出力フォルダ [枚数]        1 周する動画から、同じ間隔のコマを取り出す（初めは 24 枚）。並べた 1 枚は sheet.png
python3 frames.py fit 絵.png 出力.png body 点 点            絵を、作るときの枠（1280 × 1920。床 1845・頭のてっぺん 61）に合わせて置き直す
python3 frames.py grid 絵.png 出力.png x0,y0,x1,y1 目盛り [body|face 点 点]
                                                           絵の一部を拡大して、画素の目盛りを重ねる。後ろの 3 つを付けると、範囲も目盛りも枠の画素になる（読んだ数字を、そのまま表に書ける）

点は x,y（元の絵の画素）。body = 頭のてっぺん（結んだ髪・帽子は入れない）と、靴の底の真ん中。face = 両目の真ん中と、あごの先。
"""
import os
import sys

import cv2
import numpy as np

# 作るときの枠（srkit.py のカメラ）の中で、2 つの点を置く所
FRAME = dict(body=((634.0, 61.0), (634.0, 1845.0)), face=((635.5, 252.6), (635.5, 364.4)))
SIZE = (1280, 1920)


def turn(path, out, n=24):
    os.makedirs(out, exist_ok=True)
    v = cv2.VideoCapture(path)
    total, fps = int(v.get(cv2.CAP_PROP_FRAME_COUNT)), v.get(cv2.CAP_PROP_FPS)
    small, i = [], 0
    while True:
        ok, im = v.read()
        if not ok:
            break
        small.append(cv2.resize(cv2.cvtColor(im, cv2.COLOR_BGR2GRAY), (96, 96)).astype(np.float32))
        i += 1
    s = np.stack(small)
    # 1 周の長さ: 最初のコマにいちばん似たコマ（動画の後ろ 3 分の 1 から探す。1 周ちょうどの動画なら、最後のコマ）
    a = max(len(s) * 2 // 3, 1)
    d = np.abs(s[a:] - s[0]).mean((1, 2))
    loop = a + int(np.argmin(d)) if d.min() < 6 else len(s)
    print(f'{os.path.basename(path)}: {total} コマ・{fps:.1f} fps・{int(v.get(3))} x {int(v.get(4))}。1 周 = {loop} コマ（最初のコマとの差 {d.min():.1f}。6 より大きいときは、動画の全部を 1 周とみなす）')
    print('回る速さは一定でないことが多い。書いてある割合は時間の割合で、角度ではない。正面・45・90・135・180 度…のコマは、目で選ぶ')
    pick = [round(loop * k / n) % len(s) for k in range(n)]
    tiles = []
    v.set(cv2.CAP_PROP_POS_FRAMES, 0)
    i, got = 0, {}
    while len(got) < len(set(pick)):
        ok, im = v.read()
        if not ok:
            break
        if i in pick:
            got[i] = im
        i += 1
    tall = 760 if n <= 12 else 470
    for k, q in enumerate(pick):
        cv2.imwrite(os.path.join(out, f'turn_{q:04d}.png'), got[q])
        im = cv2.resize(got[q], (round(got[q].shape[1] * tall / got[q].shape[0]), tall), interpolation=cv2.INTER_AREA)
        cv2.putText(im, f'frame {q} ({100 * k // n}%)', (8, 24), 0, .6, (0, 0, 255), 2, cv2.LINE_AA)
        tiles.append(im)
    h = 8 if n > 12 else (n + 1) // 2 if n > 4 else n
    rows = [np.hstack(tiles[i:i + h]) for i in range(0, n, h)]
    w = max(r.shape[1] for r in rows)
    cv2.imwrite(os.path.join(out, 'sheet.png'), np.vstack([np.pad(r, ((0, 0), (0, w - r.shape[1]), (0, 0))) for r in rows]))


def place(kind, a, b):
    """元の絵の画素 → 枠の画素の、倍率とずれ（回転はしない）。"""
    p, q = ([float(x) for x in s.split(',')] for s in (a, b))
    (x0, y0), (x1, y1) = FRAME[kind]
    k = (y1 - y0) / (q[1] - p[1])
    print(f'元の絵の {k:.4f} 倍。元の絵の 1 画素 = {k / 1.115:.2f} mm')
    return k, (x0 + x1) / 2 - k * (p[0] + q[0]) / 2, y0 - k * p[1]


def fit(path, out, kind, a, b):
    k, tx, ty = place(kind, a, b)
    im = cv2.imread(path)
    if k < 1:
        im = cv2.GaussianBlur(im, (0, 0), .45 / k)                               # 縮めるときの、ちらつき止め
    im = cv2.warpAffine(im, np.float32([[k, 0, tx], [0, k, ty]]), SIZE, flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    cv2.imwrite(out, im)
    print(out, *SIZE)


def grid(path, out, box, step, *cal):
    x0, y0, x1, y1 = (float(q) for q in box.split(','))
    step = float(step)
    k, tx, ty = place(*cal) if cal else (1.0, 0.0, 0.0)
    z = 1300 / (y1 - y0)                                                         # 枠の 1 画素を、何画素で見せるか
    M = np.float32([[k * z, 0, (tx - x0) * z], [0, k * z, (ty - y0) * z]])
    im = cv2.warpAffine(cv2.imread(path), M, (round((x1 - x0) * z), 1300), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    for i in range(int(np.ceil(y0 / step)), int(np.floor(y1 / step)) + 1):
        q = round((i * step - y0) * z)
        cv2.line(im, (0, q), (im.shape[1], q), (90, 90, 255) if i % 5 == 0 else (90, 200, 90), 1)
        cv2.putText(im, f'{i * step:g}', (3, q - 4), 0, .45, (0, 220, 255), 1, cv2.LINE_AA)
    for i in range(int(np.ceil(x0 / step)), int(np.floor(x1 / step)) + 1):
        q = round((i * step - x0) * z)
        cv2.line(im, (q, 0), (q, im.shape[0]), (60, 130, 60), 1)
        cv2.putText(im, f'{i * step:g}', (q + 3, 14), 0, .45, (0, 220, 255), 1, cv2.LINE_AA)
    cv2.imwrite(out, im)
    print(out, im.shape[1], im.shape[0])


if __name__ == '__main__':
    a = sys.argv[2:]
    if len(a) >= 2 and sys.argv[1] == 'turn':
        turn(a[0], a[1], int(a[2]) if len(a) > 2 else 24)
    elif len(a) == 5 and sys.argv[1] == 'fit':
        fit(*a)
    elif len(a) in (4, 7) and sys.argv[1] == 'grid':
        grid(*a)
    else:
        raise SystemExit(__doc__)
