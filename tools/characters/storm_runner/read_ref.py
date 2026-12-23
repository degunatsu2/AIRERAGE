"""立ち絵（正面）と動画（後ろ）から、上着とショーツの陰影の段階だけを読み取って tones.npz にする。1 回だけ使う道具。

使い方: python read_ref.py <立ち絵.png> <動画の後ろのコマ.png> <動画の左横のコマ.png>
絵そのものは写さず、「明るい・中間・暗い・いちばん暗い」の 4 段の領域だけを取り出す。
"""
import sys
import cv2
import numpy as np


def classify(im, kind):
    h = cv2.cvtColor(im, cv2.COLOR_RGB2HSV).astype(int)
    H, S, V = h[..., 0], h[..., 1], h[..., 2]
    o = np.zeros(H.shape, np.uint8)
    if kind == 'jacket':
        ok = (H > 78) & (H < 104) & (S > 135)
        for k, (a, b) in enumerate(((207, 256), (180, 207), (138, 180), (92, 138)), 1):
            o[ok & (V >= a) & (V < b)] = k
    elif kind == 'jacket_back':
        ok = (H > 78) & (H < 106) & (S > 135)
        for k, (a, b) in enumerate(((198, 256), (172, 198), (133, 172), (100, 133)), 1):
            o[ok & (V >= a) & (V < b)] = k
    elif kind in ('shorts', 'shorts_back'):
        ok = (H > 100) & (H < 125) & (S > 110)
        t = ((68, 110), (30, 68)) if kind == 'shorts' else ((52, 100), (24, 52))
        for k, (a, b) in enumerate(t, 1):
            o[ok & (V >= a) & (V < b)] = k
    return o


def clean(o, s=1.5, thin=1):
    """線と小さなごみを取り、空いた所を近い段で埋める。"""
    ks = [k for k in np.unique(o) if k]
    q = np.stack([cv2.GaussianBlur((o == k).astype(np.float32), (0, 0), s) for k in ks])
    tot = q.sum(0)
    lab = np.array(ks, np.uint8)[q.argmax(0)]
    lab[tot < .45] = 0
    _, idx = cv2.distanceTransformWithLabels((lab == 0).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    ys, xs = np.nonzero(lab)
    lut = np.zeros(idx.max() + 1, np.uint8)
    lut[idx[ys, xs]] = lab[ys, xs]
    lab = lut[idx]
    for _ in range(2):
        q = np.stack([cv2.GaussianBlur((lab == k).astype(np.float32), (0, 0), s) for k in ks])
        lab = np.array(ks, np.uint8)[q.argmax(0)]
    return lab


if __name__ == '__main__':
    a = cv2.imread(sys.argv[1])[:, :, ::-1]
    b = cv2.imread(sys.argv[2])[:, :, ::-1]
    out = {}
    j = classify(a, 'jacket')
    j[:, :230] = j[:, 1035:] = 0
    # 髪の毛先と T シャツの中の青緑は除く
    out['front_jacket'] = clean(j)
    s = classify(a, 'shorts')
    s[:880] = s[1045:] = 0
    s[:, :430] = s[:, 812:] = 0
    out['front_shorts'] = clean(s, 1.2)
    j = classify(b, 'jacket_back')
    j[:, :240] = j[:, 640:] = 0
    # 左の肩は髪に隠れているので、右の半分を鏡に映して使う
    c = 405
    m = j[:, c:c + 160]
    top = slice(0, 352)
    j[top, c - 160:c] = m[top][:, ::-1]
    out['back_jacket'] = clean(j, 1.3)
    s = classify(b, 'shorts_back')
    s[:578] = s[688:] = 0
    s[:, :290] = s[:, 525:] = 0
    out['back_shorts'] = clean(s, 1.2)
    w = cv2.imread(sys.argv[3])[:, :, ::-1]
    j = classify(w, 'jacket_back')
    j[:, :397] = j[:, 507:] = 0
    out['side_sleeve'] = clean(j, 1.4)
    np.savez_compressed('tones.npz', **out)
    print({k: (v.shape, np.bincount(v.ravel()).tolist()) for k, v in out.items()})
