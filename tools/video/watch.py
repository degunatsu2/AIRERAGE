"""動画を「見る」道具（docs/29_motion_reference.md）。動画を、場面の一覧・1 コマずつの並び・動きの大きさの線・動きの曲線にして、絵と数字で読む。

    python3 -I tools/video/watch.py info   動画
    python3 -I tools/video/watch.py shots  動画 出力.png                     場面ごとの始め・真ん中・終わり（切り替わりの時刻と、動きの大きさ・止めの割合）
    python3 -I tools/video/watch.py strip  動画 出力.png --from 3.2 --to 4.0 [--step 1] [--cols 6] [--crop x,y,w,h]   1 コマずつ
    python3 -I tools/video/watch.py motion 動画 出力.png                     動き・明るさ・音の大きさを、時間の線にする（場面の切り替わりも）
    python3 -I tools/video/watch.py flow   動画 出力.png --from 3.2 --to 4.0  どこが、どちらへ動いたか（矢印）
    python3 -I tools/video/watch.py track  動画 出力.png --from 3.2 --to 4.0 --at x,y   1 点の動きを追い、緩急の曲線（cubic-bezier）に当てはめる

ffmpeg と、numpy・Pillow・OpenCV（opencv-python-headless）が要る。見る動画と作った絵は参考の資料なので、リポジトリに入れない。
"""
import argparse
import json
import math
import os
import subprocess
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

INK, WHITE, GREY = (16, 20, 28), (240, 244, 250), (140, 152, 170)
LIME, CYAN, AMBER, PINK = (190, 232, 40), (70, 210, 235), (255, 190, 60), (255, 110, 160)


def font(size):
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/_Project/Resources/Fonts/MPLUS1-ExtraBold.ttf')
    return ImageFont.truetype(path, size) if os.path.exists(path) else ImageFont.load_default()


def probe(path):
    raw = subprocess.run(['ffprobe', '-v', 'error', '-show_streams', '-show_format', '-of', 'json', path], capture_output=True, text=True, check=True).stdout
    data = json.loads(raw)
    video = next(s for s in data['streams'] if s['codec_type'] == 'video')
    top, bottom = video['avg_frame_rate'].split('/')
    return {'w': int(video['width']), 'h': int(video['height']), 'fps': float(top) / float(bottom), 'seconds': float(data['format']['duration']),
            'codec': video['codec_name'], 'audio': any(s['codec_type'] == 'audio' for s in data['streams'])}


def frames(path, meta, width, start=0.0, end=None, crop=None):
    """(番号, 時刻, RGB の配列) を順に返す。"""
    w, h = meta['w'], meta['h']
    chain = []
    if crop:
        x, y, w, h = crop
        chain.append(f'crop={w}:{h}:{x}:{y}')
    height = int(round(h * width / w / 2)) * 2
    chain.append(f'scale={width}:{height}:flags=area')
    command = ['ffmpeg', '-v', 'error', '-ss', f'{start:.4f}', '-i', path] + (['-t', f'{end - start:.4f}'] if end else [])
    command += ['-vf', ','.join(chain), '-fps_mode', 'passthrough', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-']
    pipe = subprocess.Popen(command, stdout=subprocess.PIPE)
    size, index = width * height * 3, 0
    while True:
        raw = pipe.stdout.read(size)
        if len(raw) < size:
            break
        yield index, start + index / meta['fps'], np.frombuffer(raw, np.uint8).reshape(height, width, 3)
        index += 1
    pipe.wait()


def measure(path, meta):
    """コマごとの、前のコマとの差・明るさ。場面の切り替わりも探す。"""
    previous, change, light, histogram = None, [], [], []
    for _, _, image in frames(path, meta, 128):
        small = image.astype(np.float32) / 255
        change.append(0.0 if previous is None else float(np.abs(small - previous).mean()))
        light.append(float(small.mean()))
        bins = np.histogramdd(image.reshape(-1, 3), bins=(6, 6, 6), range=((0, 256),) * 3)[0].ravel()
        histogram.append(bins / bins.sum())
        previous = small
    change, light = np.array(change), np.array(light)
    jump = np.array([0.0] + [0.5 * np.abs(histogram[i] - histogram[i - 1]).sum() for i in range(1, len(histogram))])
    cuts = [0]
    for i in range(1, len(change)):
        near = np.r_[change[max(0, i - 6):i], change[i + 1:i + 7]]
        usual = np.median(near) if len(near) else 0
        if change[i] > 0.07 and jump[i] > 0.28 and change[i] > 2.6 * usual + 0.02 and i - cuts[-1] >= 3:
            cuts.append(i)
    return change, light, cuts


def loudness(path, meta, count):
    if not meta['audio']:
        return None
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-ac', '1', '-ar', '12000', '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    wave = np.frombuffer(raw, np.float32)
    step = 12000 / meta['fps']
    return np.array([math.sqrt(float(np.mean(wave[int(i * step):int((i + 1) * step)] ** 2)) if int((i + 1) * step) <= len(wave) else 0.0) for i in range(count)])


def grid(cells, cols, out, title):
    """cells = [(画像, 文字, 色)]。"""
    if not cells:
        sys.exit('コマがない（時刻の範囲を確かめる）')
    w, h = cells[0][0].size
    rows = math.ceil(len(cells) / cols)
    sheet = Image.new('RGB', (cols * (w + 4) + 4, rows * (h + 26) + 40), INK)
    draw = ImageDraw.Draw(sheet)
    draw.text((8, 6), title, font=font(18), fill=LIME)
    for i, (image, text, color) in enumerate(cells):
        x, y = 4 + i % cols * (w + 4), 36 + i // cols * (h + 26)
        sheet.paste(image, (x, y))
        draw.text((x + 4, y + h + 2), text, font=font(15), fill=color)
    sheet.save(out)
    print(out, sheet.size)


def shots(path, out, args):
    meta = probe(path)
    change, light, cuts = measure(path, meta)
    ends = cuts[1:] + [len(change)]
    wanted, rows = {}, []
    for number, (a, b) in enumerate(zip(cuts, ends), 1):
        inside = change[a + 1:b]
        held = float((inside < 0.004).mean()) if len(inside) else 1.0
        rows.append((number, a, b, float(inside.mean()) if len(inside) else 0.0, held))
        for part, at in enumerate((a, (a + b) // 2, b - 1)):
            wanted.setdefault(at, []).append((number, part))
    print(f'{len(cuts)} 場面 / {len(change)} コマ / {len(change) / meta["fps"]:.1f} 秒')
    for number, a, b, amount, held in rows:
        print(f'  {number:3d}  {a / meta["fps"]:6.2f} → {b / meta["fps"]:6.2f} 秒  {b - a:4d} コマ  動き {amount * 100:4.1f}  止め {held * 100:3.0f}%')
    pictures = {}
    for index, _, image in frames(path, meta, args.width):
        for key in wanted.get(index, []):
            pictures[key] = Image.fromarray(image)
    cells = [(pictures[(n, p)], f'#{n}  {(a, (a + b) // 2, b - 1)[p] / meta["fps"]:.2f}s', (LIME, WHITE, GREY)[p])
             for n, a, b, _, _ in rows for p in range(3) if (n, p) in pictures]
    for page in range(0, len(cells), args.cols * 8):
        name = out if page == 0 else f'{os.path.splitext(out)[0]}_{page // (args.cols * 8) + 1}.png'
        grid(cells[page:page + args.cols * 8], args.cols, name, f'場面の一覧  {os.path.basename(path)}')


def strip(path, out, args):
    meta = probe(path)
    cells = [(Image.fromarray(image), f'{time:.3f}s  f{index}', WHITE) for index, time, image in frames(path, meta, args.width, args.start, args.end, args.crop)
             if index % args.step == 0]
    grid(cells, args.cols, out, f'{args.start:.2f}〜{args.end:.2f} 秒  {meta["fps"]:.3g} コマ/秒（{args.step} コマごと）')


def motion(path, out, args):
    meta = probe(path)
    change, light, cuts = measure(path, meta)
    sound = loudness(path, meta, len(change))
    w, h, left = 1800, 640, 90
    image = Image.new('RGB', (w, h), INK)
    draw = ImageDraw.Draw(image)
    count = max(1, len(change) - 1)
    lanes = [('動き', change / max(1e-6, np.percentile(change, 99)), LIME), ('明るさ', light, AMBER)]
    if sound is not None:
        lanes.append(('音', sound / max(1e-6, sound.max()), CYAN))
    tall = (h - 60) / len(lanes)
    for i in cuts[1:]:
        x = left + (w - left - 10) * i / count
        draw.line((x, 10, x, h - 40), fill=(70, 78, 96))
    for k, (name, values, color) in enumerate(lanes):
        base = 10 + tall * (k + 1) - 8
        draw.text((10, base - tall * 0.6), name, font=font(20), fill=color)
        points = [(left + (w - left - 10) * i / count, base - (tall - 24) * min(1.0, float(v))) for i, v in enumerate(values)]
        draw.line(points, fill=color, width=2)
    seconds = len(change) / meta['fps']
    step = next(s for s in (0.5, 1, 2, 5, 10, 20, 60) if seconds / s <= 24)
    for i in range(int(seconds / step) + 1):
        x = left + (w - left - 10) * i * step / seconds
        draw.text((x, h - 34), f'{i * step:g}', font=font(16), fill=GREY)
    image.save(out)
    lengths = np.diff(cuts + [len(change)]) / meta['fps']
    print(f'{out}  場面 {len(cuts)}、1 場面の長さ 中央値 {np.median(lengths):.2f} 秒（{lengths.min():.2f}〜{lengths.max():.2f}）、止めのコマ {(change[1:] < 0.004).mean() * 100:.0f}%')


def flow(path, out, args):
    meta = probe(path)
    cells, previous = [], None
    for index, time, image in frames(path, meta, args.width, args.start, args.end, args.crop):
        if index % args.step:
            continue
        grey = cv2.cvtColor(image, cv2.COLOR_RGB2GRAY)
        picture = Image.fromarray(image)
        if previous is not None:
            field = cv2.calcOpticalFlowFarneback(previous, grey, None, 0.5, 4, 21, 3, 7, 1.5, 0)
            draw = ImageDraw.Draw(picture)
            for y in range(12, grey.shape[0], 24):
                for x in range(12, grey.shape[1], 24):
                    dx, dy = field[y, x]
                    if math.hypot(dx, dy) > 1.0:
                        draw.line((x, y, x + dx * 2, y + dy * 2), fill=PINK, width=2)
                        draw.ellipse((x + dx * 2 - 2, y + dy * 2 - 2, x + dx * 2 + 2, y + dy * 2 + 2), fill=LIME)
        cells.append((picture, f'{time:.3f}s', WHITE))
        previous = grey
    grid(cells, args.cols, out, '動きの向き（前のコマからの移動の 2 倍）')


def bezier(p, t):
    x1, y1, x2, y2 = p
    low, high = np.zeros_like(t), np.ones_like(t)
    for _ in range(30):
        s = (low + high) / 2
        x = 3 * (1 - s) ** 2 * s * x1 + 3 * (1 - s) * s * s * x2 + s ** 3
        low, high = np.where(x < t, s, low), np.where(x < t, high, s)
    s = (low + high) / 2
    return 3 * (1 - s) ** 2 * s * y1 + 3 * (1 - s) * s * s * y2 + s ** 3


def track(path, out, args):
    meta = probe(path)
    point, previous, places, cells = None, None, [], []
    scale = args.width / (args.crop[2] if args.crop else meta['w'])
    for index, time, image in frames(path, meta, args.width, args.start, args.end, args.crop):
        grey = cv2.cvtColor(image, cv2.COLOR_RGB2GRAY)
        if point is None:
            point = np.array([[[args.at[0] * scale, args.at[1] * scale]]], np.float32)
        else:
            moved, found, _ = cv2.calcOpticalFlowPyrLK(previous, grey, point, None, winSize=(31, 31), maxLevel=4)
            if not found[0][0]:
                print(f'{time:.3f} 秒で見失った')
                break
            point = moved
        x, y = point[0][0]
        places.append((time, x / scale, y / scale))
        picture = Image.fromarray(image)
        ImageDraw.Draw(picture).ellipse((x - 6, y - 6, x + 6, y + 6), outline=PINK, width=3)
        cells.append((picture, f'{time:.3f}s ({x / scale:.0f},{y / scale:.0f})', WHITE))
        previous = grey
    grid(cells, args.cols, out, '追った点')
    data = np.array(places)
    along = data[-1, 1:] - data[0, 1:]
    if len(data) < 4 or np.linalg.norm(along) < 4:
        print('動きが小さいので、曲線には当てはめない')
        return
    value = (data[:, 1:] - data[0, 1:]) @ along / (along @ along)
    t = (data[:, 0] - data[0, 0]) / (data[-1, 0] - data[0, 0])
    random, best = np.random.default_rng(1), (9.0, None)
    centre, spread = np.array([0.4, 0.4, 0.4, 1.0]), np.array([0.4, 0.8, 0.4, 0.8])
    for _ in range(5):
        for p in centre + (random.random((400, 4)) * 2 - 1) * spread:
            p[[0, 2]] = np.clip(p[[0, 2]], 0, 1)
            error = float(np.abs(bezier(p, t) - value).mean())
            if error < best[0]:
                best = (error, p)
        centre, spread = best[1], spread * 0.4
    print(f'移動 {np.linalg.norm(along):.0f} px、{data[-1, 0] - data[0, 0]:.3f} 秒。cubic-bezier({", ".join(f"{v:.2f}" for v in best[1])})（ずれの平均 {best[0] * 100:.1f}%）')
    print('進み具合:', ' '.join(f'{v:.2f}' for v in value))


def main():
    numbers = lambda text: [int(v) for v in text.split(',')]
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('mode', choices=['info', 'shots', 'strip', 'motion', 'flow', 'track'])
    parser.add_argument('video')
    parser.add_argument('out', nargs='?')
    parser.add_argument('--from', dest='start', type=float, default=0.0)
    parser.add_argument('--to', dest='end', type=float)
    parser.add_argument('--step', type=int, default=1)
    parser.add_argument('--cols', type=int, default=6)
    parser.add_argument('--width', type=int, default=300)
    parser.add_argument('--crop', type=numbers)
    parser.add_argument('--at', type=numbers)
    args = parser.parse_args()
    if args.mode == 'info':
        print(probe(args.video))
        return
    if not args.out:
        parser.error('出力の PNG の名前が要る')
    if args.mode in ('strip', 'flow', 'track') and args.end is None:
        args.end = min(probe(args.video)['seconds'], args.start + 1.0)
    if args.mode == 'track' and not args.at:
        parser.error('--at x,y（追う点。元の動画の画素）が要る')
    globals()[args.mode](args.video, args.out, args)


if __name__ == '__main__':
    main()
