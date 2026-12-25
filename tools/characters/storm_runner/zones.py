"""色違いの塗り分けの絵 T_SR_*_Zones.png を作る（docs/26 8 章・docs/23 6.28b）。

    python3 zones.py [絵のフォルダ]

どの画素を、どの役の色（上着の主な色・差し色・白い所・髪・目・肌など）で塗り替えるかを、R・G・B・A の 4 つの重み（合わせて 1 まで。どれも 0 の所は塗り替えない）で持つ。
役の元の色は Unity の StormRunnerModelBuilder（Zones）にあり、ここではその色との近さで分ける。目の絵だけは、区画の場所で分ける（eyes.ATLAS）。
"""
import os
import sys

import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.abspath(os.path.join(HERE, '..', '..', '..', 'Assets', '_Project', 'Models', 'Characters', 'StormRunner', 'Textures'))

# 材質ごとの元の色（R・G・B・A の順。Unity の側と同じ並び）
SOURCES = dict(
    Jacket=('08DEC8', 'C6F808'),                    # 主な色、差し色
    Shirt=('F8F9FE', '1F3258'),                     # 白、えりの紺
    Shorts=('1F3059', 'E4E6EE'),                    # 紺、白い線
    Compression=('16181E',),                        # 黒
    Socks=('F8F9FE', '0AC8C6'),                     # 白、線
    Shoes=('BDF20A', '1B2142', 'F0F1F8'),           # 差し色、紺、白
    Hair=('4A3A38', '14D0C0'),                      # 髪、髪留め
    Face=('FFDCC5',), Skin=('FFDCC5',),             # 肌（面の全部）
    Anklet=('14D8C6',),                             # 足首の帯の線
)
WHOLE = ('Compression', 'Face', 'Skin')


def oklab(rgb):
    c = np.asarray(rgb, float) / 255
    c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    lms = c @ np.array([[.4122214708, .5363325363, .0514459929], [.2119034982, .6806995451, .1073969566], [.0883024619, .2817188376, .6299787005]]).T
    return np.cbrt(lms) @ np.array([[.2104542553, .7936177850, -.0040720468], [1.9779984951, -2.4285922050, .4505937099], [.0259040371, .7827717662, -.8086757660]]).T


def hexa(h):
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float)


def split(part, im):
    """画素ごとの重み。色みの差を主に見て、明るさの差は少しだけ見る（影の付いた所も同じ役にする）。"""
    lab = oklab(im)
    far = []
    for h in SOURCES[part]:
        s = oklab(hexa(h))
        # 暗くなるほど色みも薄くなる: 同じ明るさでの色みと比べる
        k = np.clip(lab[..., :1] / s[0], 0, 1.15)
        neutral = np.hypot(s[1], s[2]) < .05
        dl = (lab[..., 0] - s[0]) * (.55 if neutral else .16)
        far.append(((lab[..., 1:] - s[1:] * k) ** 2).sum(-1) + dl ** 2)
    far = np.stack(far, -1)
    if part == 'Hair':
        # 髪のつや（明るい茶）を髪留めにしない: 髪留めは、青緑の色みがはっきりある所だけ
        far[..., 1] += np.where(lab[..., 1] < -.05, 0, .1)
    w = 1 / (far + 2e-4) ** 3
    w = w / w.sum(-1, keepdims=True)
    if part == 'Anklet':
        # 帯は、光る線だけを替える（地の紺はそのまま）
        w *= np.clip((-lab[..., 1:2] - .035) / .03, 0, 1)
    return w


def eyes(shape):
    sys.path.insert(0, HERE)
    import eyes as E
    w = np.zeros((*shape, 4))
    roles = dict(iris=0, lash=1, lash_low=1, spike=1, lash_side=1, brow=2, lid=3, line=3)
    for name, i in roles.items():
        x0, y0, x1, y1 = E.ATLAS[name]
        p = .004
        w[int((y0 - p) * shape[0]):int((y1 + p) * shape[0]), int((x0 - p) * shape[1]):int((x1 + p) * shape[1]), i] = 1
    # 目頭の赤み（白目の区画の左の端。肌の色に合わせる）
    x0, y0, x1, y1 = E.ATLAS['sclera']
    a, b = int((x0 - .004) * shape[1]), int((x0 + (x1 - x0) * .20) * shape[1])
    ramp = np.clip((b - np.arange(a, b)) / (b - a) * 2.4, 0, 1)
    w[int((y0 - .004) * shape[0]):int((y1 + .004) * shape[0]), a:b, 3] = ramp
    return w


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else FOLDER
    for part in [*SOURCES, 'Eyes']:
        if part in WHOLE:
            continue
        im = cv2.imread(os.path.join(folder, f'T_SR_{part}_BaseColor.png'))[..., ::-1]
        half = (im.shape[0] // 2, im.shape[1] // 2)
        if part == 'Eyes':
            w = eyes(half)
        else:
            w = np.zeros((*im.shape[:2], 4))
            q = split(part, im)
            w[..., :q.shape[-1]] = q
            w = cv2.resize(w, half[::-1], interpolation=cv2.INTER_AREA)
        out = np.round(np.clip(w, 0, 1) * 255).astype(np.uint8)
        cv2.imwrite(os.path.join(folder, f'T_SR_{part}_Zones.png'), out[..., [2, 1, 0, 3]], [cv2.IMWRITE_PNG_COMPRESSION, 9])
        print(part, out.shape, [round(float(x), 3) for x in w.reshape(-1, 4).mean(0)])


if __name__ == '__main__':
    main()
