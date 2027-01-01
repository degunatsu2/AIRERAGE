"""資料の写真と、作った形の絵を、OpenCV で測って比べる（docs/27 4.6）。

目で見るだけでは「なんとなく違う」で止まる所を、どこが・どちらへ・何 % ずれているかの数字と、重ねた絵にする。
人型・乗り物・動物・道具のどれにも使える。資料の写真はリポジトリに入れない（測った数字だけを使う）。

python3 refcheck.py cut 写真 出力.png x0,y0,x1,y1 [--keep x,y …] [--drop x,y …] [--flat]
        写真から物を切り抜く（GrabCut。四角は物を囲む範囲）。--keep は必ず物の点、--drop は必ず背景の点。--flat は、空や白い紙のような
        なめらかな背景のとき（縁からつながる似た色を背景にする）。結果は、透明な背景の PNG（ほかの命令はこの形を受け取る）
python3 refcheck.py square 写真 出力.png 幅x高さ x,y x,y x,y x,y
        斜めから撮った平らな面（側面・看板・図面）を、正面から見た形に直す（左上・右上・右下・左下の順）
python3 refcheck.py compare 資料.png 作った物.png 出力.png [--flip] [--wide 実寸m] [--top 数] [--no-turn]
        2 つの輪郭を、大きさ・位置・傾きをそろえて重ねる。重なりの割合（IoU）、輪郭のずれの平均と 95%、大きくずれている所の一覧
        （作った物の全長を 100 とした % と、--wide があれば m）。出力は重ねた絵: 赤 = 作った物が足りない、青 = 作った物がはみ出す
python3 refcheck.py profile 資料.png [作った物.png] [--flip] [--n 数] [--along x|y]
        長さに沿って切った所ごとの、上の端・下の端・太さ（全長に対する %）。作った物もあれば、差も出す
python3 refcheck.py ratio 写真 長さの基準x,y,x,y 測る線x,y,x,y …
        写真の中の線の長さを、基準の線を 1 とした比で出す（比率の表を作るとき）
python3 refcheck.py color 写真 [数]                     透明でない所の色を、似た色ごとに分けて割合と一緒に出す（Lab で k-means）
python3 refcheck.py camera 点の表.json 出力.json        写真の点（画素）と形の点（m）の組 6 つ以上から、写真を撮ったカメラの位置・向き・画角を求める
                                                        （solvePnP。Blender で同じ所から写して compare に渡すと、斜めの写真とも比べられる）
python3 refcheck.py edges 資料.png 作った物.png 出力.png [--flip]   そろえた上で、資料の中の線（窓・継ぎ目・模様）を作った物の絵に重ねる
python3 refcheck.py selftest                            道具が正しく測れるかを、答えの分かっている形で確かめる
"""
import argparse
import json
import sys

import cv2
import numpy as np


def read(path):
    im = cv2.imread(path, cv2.IMREAD_UNCHANGED)
    if im is None:
        sys.exit(f'読めない: {path}')
    return im


def mask_of(im):
    """絵から、物の所だけの白黒を作る。透明があれば透明で、なければ縁の色と違う所。"""
    if im.ndim == 3 and im.shape[2] == 4 and im[..., 3].min() < 250:
        m = (im[..., 3] > 127).astype(np.uint8)
    elif im.ndim == 2:
        m = (im > 127).astype(np.uint8)
    else:
        m = flat(im[..., :3])
    n, lab, st, _ = cv2.connectedComponentsWithStats(m)
    if n <= 1:
        sys.exit('物が見つからない（背景と同じ色?）')
    # ごみを捨てる（いちばん大きい塊の 1% より小さい塊）
    big = st[1:, cv2.CC_STAT_AREA].max()
    for k in range(1, n):
        if st[k, cv2.CC_STAT_AREA] < big * 0.01:
            m[lab == k] = 0
    return m


def flat(im, tol=10):
    """なめらかな背景（空・白い紙・1 色）: 縁からつながる似た色を、背景として塗りつぶしていく。"""
    lab = cv2.cvtColor(im, cv2.COLOR_BGR2Lab)
    h, w = lab.shape[:2]
    fill = np.zeros((h + 2, w + 2), np.uint8)
    step = max(4, min(h, w) // 60)
    seeds = [(x, y) for x in range(0, w, step) for y in (0, h - 1)] + [(x, y) for y in range(0, h, step) for x in (0, w - 1)]
    for x, y in seeds:
        if not fill[y + 1, x + 1]:
            cv2.floodFill(lab, fill, (x, y), 0, (tol, tol, tol), (tol, tol, tol), 4 | (1 << 8) | cv2.FLOODFILL_MASK_ONLY)
    return (fill[1:-1, 1:-1] == 0).astype(np.uint8)


def cut(a):
    im = read(a.photo)[..., :3]
    if a.flat:
        m = flat(im)
        if a.box:
            x0, y0, x1, y1 = a.box
            keep = np.zeros_like(m)
            keep[y0:y1, x0:x1] = 1
            m &= keep
    else:
        g = np.full(im.shape[:2], cv2.GC_BGD, np.uint8)
        x0, y0, x1, y1 = a.box
        g[y0:y1, x0:x1] = cv2.GC_PR_FGD
        r = max(3, min(im.shape[:2]) // 90)
        for x, y in a.keep:
            cv2.circle(g, (x, y), r, cv2.GC_FGD, -1)
        for x, y in a.drop:
            cv2.circle(g, (x, y), r, cv2.GC_BGD, -1)
        cv2.grabCut(im, g, None, np.zeros((1, 65)), np.zeros((1, 65)), 6, cv2.GC_INIT_WITH_MASK)
        m = np.isin(g, (cv2.GC_FGD, cv2.GC_PR_FGD)).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    cv2.imwrite(a.out, np.dstack([im, m * 255]))
    ys, xs = np.nonzero(m)
    print(f'切り抜いた範囲 {xs.min()},{ys.min()} - {xs.max()},{ys.max()}（{m.mean() * 100:.1f}% ）→ {a.out}')


def square(a):
    w, h = a.size
    p = np.float32(a.points)
    m = cv2.getPerspectiveTransform(p, np.float32([(0, 0), (w, 0), (w, h), (0, h)]))
    cv2.imwrite(a.out, cv2.warpPerspective(read(a.photo), m, (w, h), flags=cv2.INTER_AREA))
    print(a.out)


def box(m):
    ys, xs = np.nonzero(m)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


N = 720     # 比べるときの、物の長い方の辺（画素）


def put(im, m2x3, size, flags=cv2.INTER_LINEAR):
    return cv2.warpAffine(im, m2x3, size, flags=flags)


def align(ref, mod, turn=True):
    """作った物の輪郭を枠に置き、資料の輪郭を、大きさ・位置・傾きを変えて、いちばん重なる所へ動かす。2 つの変換を返す。"""
    from scipy.optimize import minimize
    x0, y0, x1, y1 = box(mod)
    s = N / max(x1 - x0, y1 - y0)
    pad = 110
    size = (int((x1 - x0) * s) + pad * 2, int((y1 - y0) * s) + pad * 2)
    mm = np.float64([[s, 0, pad - x0 * s], [0, s, pad - y0 * s]])
    M = put(mod * 255, mm, size)
    X0, Y0, X1, Y1 = box(ref)
    c0 = ((X0 + X1) / 2, (Y0 + Y1) / 2)
    c1 = (size[0] / 2, size[1] / 2)
    k0 = np.sqrt((mod.sum() * s * s) / ref.sum())

    def matrix(q):
        k, t, dx, dy = k0 * np.exp(q[0]), np.radians(q[1]) if turn else 0.0, q[2] * 100, q[3] * 100
        c, n = np.cos(t) * k, np.sin(t) * k
        return np.float64([[c, -n, c1[0] + dx - c * c0[0] + n * c0[1]], [n, c, c1[1] + dy - n * c0[0] - c * c0[1]]])

    # 小さくぼかした絵で探してから、細かい絵で合わせる
    best = None
    R = ref * 255
    for small, blur in ((6, 2.4), (3, 1.4), (1, 1.2)):
        half = (size[0] // small, size[1] // small)
        soft = lambda z: cv2.GaussianBlur(z, (0, 0), blur).astype(np.float32)
        mt = soft(cv2.resize(M, half, interpolation=cv2.INTER_AREA))

        def cost(q):
            t = matrix(q)
            t = np.float64([[t[0, 0], t[0, 1], t[0, 2]], [t[1, 0], t[1, 1], t[1, 2]]]) / small
            rt = soft(put(R, t, half, cv2.INTER_AREA if small > 1 else cv2.INTER_LINEAR))
            return 1 - np.minimum(rt, mt).sum() / np.maximum(rt, mt).sum()
        starts = [best] if best is not None else [np.array([a, b, 0.0, 0.0]) for a in (-0.12, 0.0, 0.12) for b in ((-6, 0, 6) if turn else (0,))]
        found = [minimize(cost, q, method='Nelder-Mead', options=dict(maxiter=90 if small > 1 else 45, initial_simplex=np.vstack(
            [q] + [q + d for d in np.diag([0.05, 2.5, 0.12, 0.12]) * (1 if small == 6 else 0.3)]))) for q in starts]
        best = min(found, key=lambda r: r.fun).x
    return matrix(best), mm, size, best


def worst(R, M, top, scale, wide):
    """輪郭のずれの大きい所を、近い所どうしでまとめて返す。"""
    dr, dm = (cv2.distanceTransform((1 - z).astype(np.uint8), cv2.DIST_L2, 5) for z in (edge(R), edge(M)))
    diff = (R != M).astype(np.uint8)
    n, lab, st, cen = cv2.connectedComponentsWithStats(cv2.morphologyEx(diff, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)))
    out = []
    for k in range(1, n):
        here = lab == k
        less = R[here].mean() > 0.5
        # 厚み = その塊の中で、もう片方の輪郭からいちばん遠い所
        far = np.where(here, dm if less else dr, 0)
        i = np.unravel_index(np.argmax(far), far.shape)
        out.append((float(far[i]), less, i[1], i[0], int(st[k, cv2.CC_STAT_AREA])))
    out.sort(reverse=True)
    return out[:top], dr, dm


def edge(m):
    return m - cv2.erode(m, np.ones((3, 3), np.uint8))


def name(x, y, w, h):
    return ('左' if x < w / 3 else '右' if x > w * 2 / 3 else '中') + ('上' if y < h / 3 else '下' if y > h * 2 / 3 else '央')


def compare(a):
    ref, mod = read(a.ref), read(a.mod)
    if a.flip:
        ref = cv2.flip(ref, 1)
    r, m = mask_of(ref), mask_of(mod)
    tr, tm, size, q = align(r, m, not a.no_turn)
    R, M = (put(z * 255, t, size) > 127 for z, t in ((r, tr), (m, tm)))
    R, M = R.astype(np.uint8), M.astype(np.uint8)
    iou = (R & M).sum() / (R | M).sum()
    x0, y0, x1, y1 = box(M)
    unit = 100.0 / max(x1 - x0, y1 - y0)
    top, dr, dm = worst(R, M, a.top, unit, a.wide)
    d = np.concatenate([dr[edge(M) > 0], dm[edge(R) > 0]]) * unit
    print(f'重なり（IoU） {iou:.3f}   輪郭のずれ 平均 {d.mean():.2f}%・95% は {np.percentile(d, 95):.2f}% 以内（全長 = 100%）   そろえるために回した角度 {q[1] if not a.no_turn else 0:+.1f} 度')
    print('大きくずれている所（左上 = 0,0、右下 = 100,100。作った物の四角の中での位置）')
    im = np.full((*M.shape, 3), 250, np.uint8)
    im[(R & M) > 0] = (205, 205, 205)
    im[(R > 0) & (M == 0)] = (70, 70, 235)
    im[(R == 0) & (M > 0)] = (235, 150, 60)
    for i, (t, less, x, y, _) in enumerate(top):
        if t * unit < 0.4:
            break
        px, py = (x - x0) / (x1 - x0) * 100, (y - y0) / (y1 - y0) * 100
        real = f'（{t * unit / 100 * a.wide * 100:.1f} cm）' if a.wide else ''
        print(f'  {i + 1}. {name(px, py, 100, 100)} ({px:.0f},{py:.0f}): 作った物が{"足りない" if less else "はみ出す"} {t * unit:.1f}%{real}')
        cv2.circle(im, (int(x), int(y)), 15, (0, 0, 0), 2, cv2.LINE_AA)
        cv2.putText(im, str(i + 1), (int(x) + 17, int(y) - 8), 0, 0.7, (0, 0, 0), 2, cv2.LINE_AA)
    # 右に、そろえた資料と作った物をそのまま並べる（数字だけで決めない）
    pair = [over(put(z, t, size, cv2.INTER_AREA)) for z, t in ((ref, tr), (mod, tm))]
    cv2.imwrite(a.out, np.hstack([im] + pair))
    return iou, d


def over(im):
    if im.ndim == 3 and im.shape[2] == 4:
        k = im[..., 3:].astype(np.float32) / 255
        return (im[..., :3] * k + 250 * (1 - k)).astype(np.uint8)
    return im if im.ndim == 3 else cv2.cvtColor(im, cv2.COLOR_GRAY2BGR)


def stations(m, n, along):
    if along == 'y':
        m = m.T
    x0, y0, x1, y1 = box(m)
    m = m[y0:y1, x0:x1]
    L = m.shape[1]
    rows = []
    for k in range(n):
        x = min(L - 1, int((k + 0.5) / n * L))
        ys = np.nonzero(m[:, max(0, x - 1):x + 2].any(1))[0]
        rows.append((ys.min() / L * 100, (ys.max() + 1) / L * 100, m[:, x].sum() / L * 100) if len(ys) else (np.nan,) * 3)
    return np.array(rows), m.shape[0] / L * 100


def profile(a):
    ref = read(a.ref)
    R, hr = stations(mask_of(cv2.flip(ref, 1) if a.flip else ref), a.n, a.along)
    M, hm = stations(mask_of(read(a.mod)), a.n, a.along) if a.mod else (None, 0)
    print(f'高さ / 長さ: 資料 {hr:.1f}%' + (f'・作った物 {hm:.1f}%' if a.mod else ''))
    print('位置%   資料の上・下・中身の太さ' + ('      作った物の上・下・太さ      差（太さ）' if a.mod else ''))
    for k in range(a.n):
        s = f'{(k + 0.5) / a.n * 100:5.0f}   {R[k][0]:6.1f} {R[k][1]:6.1f} {R[k][2]:6.1f}'
        if a.mod:
            s += f'      {M[k][0]:6.1f} {M[k][1]:6.1f} {M[k][2]:6.1f}      {M[k][2] - R[k][2]:+6.1f}'
        print(s)


def ratio(a):
    L = [np.hypot(x1 - x0, y1 - y0) for x0, y0, x1, y1 in a.lines]
    for i, v in enumerate(L[1:], 1):
        print(f'{i}: {v:.0f} 画素 = 基準の {v / L[0]:.3f} 倍')


def color(a):
    im = read(a.photo)
    m = mask_of(im) > 0 if im.ndim == 3 and im.shape[2] == 4 else np.ones(im.shape[:2], bool)
    lab = cv2.cvtColor(im[..., :3].astype(np.float32) / 255, cv2.COLOR_BGR2Lab)[m]
    lab = lab[np.random.default_rng(1).choice(len(lab), min(len(lab), 60000), replace=False)]
    cv2.setRNGSeed(1)
    _, lbl, cen = cv2.kmeans(lab, a.k, None, (3, 60, 0.2), 4, cv2.KMEANS_PP_CENTERS)
    share = np.bincount(lbl.ravel(), minlength=a.k) / len(lbl)
    for k in np.argsort(-cen[:, 0]):
        b = cv2.cvtColor(cen[k].reshape(1, 1, 3), cv2.COLOR_Lab2BGR)[0, 0]
        r, g, bl = (int(round(float(np.clip(v, 0, 1)) * 255)) for v in b[::-1])
        print(f'#{r:02X}{g:02X}{bl:02X}  ({r / 255:.2f}, {g / 255:.2f}, {bl / 255:.2f})  明るさ {cen[k][0]:4.0f}  {share[k] * 100:4.1f}%')


def camera(a):
    j = json.load(open(a.table, encoding='utf-8'))
    w, h = j['size']
    img, obj = np.float64(j['image']), np.float64(j['object'])
    if len(img) < 6 or len(img) != len(obj):
        sys.exit('点の組は 6 つ以上、同じ数だけ要る')
    best = None
    # 画角は写真からは分からないので、いちばんずれの小さい画角を探す
    for f in np.geomspace(0.8, 12, 60) * w:
        K = np.float64([[f, 0, w / 2], [0, f, h / 2], [0, 0, 1]])
        ok, rv, tv = cv2.solvePnP(obj, img, K, None, flags=cv2.SOLVEPNP_SQPNP)
        if not ok:
            continue
        rv, tv = cv2.solvePnPRefineLM(obj, img, K, None, rv, tv)
        e = np.sqrt((np.square(cv2.projectPoints(obj, rv, tv, K, None)[0][:, 0] - img)).sum(1).mean())
        if best is None or e < best[0]:
            best = (e, f, rv, tv)
    e, f, rv, tv = best
    rot = cv2.Rodrigues(rv)[0]
    # Blender のカメラ（-Z を見て +Y が上）の行列
    world = np.eye(4)
    world[:3, :3] = rot.T @ np.diag([1, -1, -1])
    world[:3, 3] = (-rot.T @ tv).ravel()
    json.dump(dict(matrix=world.tolist(), lens=36 * f / w, size=[w, h], error=e), open(a.out, 'w'), indent=1)
    print(f'カメラの位置 {np.round(world[:3, 3], 2)}・焦点距離 {36 * f / w:.0f} mm（35 mm 換算）・点のずれの平均 {e:.1f} 画素 → {a.out}')
    return world, f, e


def edges(a):
    ref, mod = read(a.ref), read(a.mod)
    if a.flip:
        ref = cv2.flip(ref, 1)
    r, m = mask_of(ref), mask_of(mod)
    tr, tm, size, _ = align(r, m)
    g = cv2.bilateralFilter(cv2.cvtColor(over(put(ref, tr, size, cv2.INTER_AREA)), cv2.COLOR_BGR2GRAY), 7, 40, 7)
    med = float(np.median(g[put(r * 255, tr, size) > 127]))
    e = cv2.Canny(g, max(10, med * 0.35), max(30, med * 0.8))
    im = over(put(mod, tm, size, cv2.INTER_AREA))
    im = cv2.addWeighted(im, 0.75, np.full_like(im, 255), 0.25, 0)
    im[cv2.dilate(e, np.ones((2, 2), np.uint8)) > 0] = (40, 40, 230)
    cv2.imwrite(a.out, im)
    print(a.out)


def selftest(_):
    import os
    import tempfile
    d = tempfile.mkdtemp()
    a = np.zeros((500, 900, 4), np.uint8)
    cv2.ellipse(a, (430, 260), (300, 90), 0, 0, 360, (60, 90, 60, 255), -1)
    cv2.rectangle(a, (200, 90), (270, 240), (60, 90, 60, 255), -1)
    # 同じ形を 0.6 倍・5 度回して、背びれを 20 画素（全長 600 の 3.3%）高くした物
    b = np.zeros_like(a)
    cv2.ellipse(b, (430, 260), (300, 90), 0, 0, 360, (60, 90, 60, 255), -1)
    cv2.rectangle(b, (200, 70), (270, 240), (60, 90, 60, 255), -1)
    b = cv2.warpAffine(b, cv2.getRotationMatrix2D((450, 250), 5, 0.6), (900, 500))
    cv2.imwrite(d + '/a.png', a)
    cv2.imwrite(d + '/b.png', b)
    n = argparse.Namespace
    iou, e = compare(n(ref=d + '/a.png', mod=d + '/b.png', out=d + '/c.png', flip=False, wide=None, top=4, no_turn=False))
    assert iou > 0.96 and e.mean() < 0.6, (iou, e.mean())
    same, e = compare(n(ref=d + '/a.png', mod=d + '/a.png', out=d + '/c.png', flip=False, wide=None, top=4, no_turn=False))
    assert same > 0.99, same
    # カメラ: 知っている所から写した点から、位置を当てる
    rng = np.random.default_rng(3)
    obj = rng.uniform(-1, 1, (9, 3))
    K = np.float64([[2000, 0, 500], [0, 2000, 400], [0, 0, 1]])
    rv, tv = np.float64([0.4, -0.8, 0.2]), np.float64([0.1, -0.2, 9])
    img = cv2.projectPoints(obj, rv, tv, K, None)[0][:, 0]
    json.dump(dict(size=[1000, 800], image=img.tolist(), object=obj.tolist()), open(d + '/p.json', 'w'))
    w, f, e = camera(n(table=d + '/p.json', out=d + '/cam.json'))
    true = -cv2.Rodrigues(rv)[0].T @ tv
    assert np.linalg.norm(w[:3, 3] - true) < 0.5 and e < 1, (w[:3, 3], true)
    for x in os.listdir(d):
        os.remove(os.path.join(d, x))
    os.rmdir(d)
    print('OK')


def nums(n):
    def f(s):
        v = tuple(int(float(x)) for x in s.replace('x', ',').split(','))
        if len(v) != n:
            raise argparse.ArgumentTypeError(s)
        return v
    return f


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    s = p.add_subparsers(dest='cmd', required=True)
    c = s.add_parser('cut')
    c.add_argument('photo'), c.add_argument('out'), c.add_argument('box', type=nums(4), nargs='?')
    c.add_argument('--keep', type=nums(2), nargs='*', default=[]), c.add_argument('--drop', type=nums(2), nargs='*', default=[]), c.add_argument('--flat', action='store_true')
    c = s.add_parser('square')
    c.add_argument('photo'), c.add_argument('out'), c.add_argument('size', type=nums(2)), c.add_argument('points', type=nums(2), nargs=4)
    c = s.add_parser('compare')
    c.add_argument('ref'), c.add_argument('mod'), c.add_argument('out'), c.add_argument('--flip', action='store_true')
    c.add_argument('--wide', type=float), c.add_argument('--top', type=int, default=8), c.add_argument('--no-turn', action='store_true')
    c = s.add_parser('profile')
    c.add_argument('ref'), c.add_argument('mod', nargs='?'), c.add_argument('--flip', action='store_true'), c.add_argument('--n', type=int, default=20)
    c.add_argument('--along', choices='xy', default='x')
    c = s.add_parser('ratio')
    c.add_argument('photo'), c.add_argument('lines', type=nums(4), nargs='+')
    c = s.add_parser('color')
    c.add_argument('photo'), c.add_argument('k', type=int, nargs='?', default=6)
    c = s.add_parser('camera')
    c.add_argument('table'), c.add_argument('out')
    c = s.add_parser('edges')
    c.add_argument('ref'), c.add_argument('mod'), c.add_argument('out'), c.add_argument('--flip', action='store_true')
    s.add_parser('selftest')
    a = p.parse_args()
    if a.cmd == 'cut' and not a.flat and not a.box:
        p.error('cut には、物を囲む四角が要る（--flat のときは省ける）')
    globals()[a.cmd](a)


if __name__ == '__main__':
    main()
