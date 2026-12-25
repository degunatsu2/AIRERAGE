"""
撮った動き（MotionFilmTests）の絵に、技の判定の箱を赤い線で重ねる（docs/28 5 章）。見た目と判定がそろっているかを目で比べる。

  python hitbox_overlay.py FILM PRESET TAKE SLOT OUT.png [--height 3.4] [--zoom 0.6] [--cols 6] [--scale 0.65]

FILM    撮った絵のフォルダ（Logs/Film。TAKE/0000.png と log.txt がある所）
PRESET  CharacterPresets のメソッドの名前（例 StormRunner）。箱の値はソースから読む
TAKE    場面の名前（side・up・neutral・down・dash …）、SLOT は AirSide・AirUp・AirNeutral・AirDown・Ground
height  その場面の Height（MotionFilmTests の Take。初めは 3.4、down は 5）、zoom は AIRERAGE_FILM_ZOOM の値

要る物: Python の Pillow。撮った絵は記録（log.txt）より 1 コマ遅れて写るので、箱も 1 コマ遅らせて重ねる。
"""
import argparse
import math
import re
import sys
from pathlib import Path

from PIL import Image, ImageDraw

PRESETS = Path(__file__).resolve().parents[3] / 'Assets/_Project/Scripts/Core/Simulation/CharacterPresets.cs'
# 撮るときに、体の真ん中より上を画面の真ん中にしている分（m）
CAMERA_UP = 0.1


def read_hits(preset, slot):
    source = PRESETS.read_text(encoding='utf-8')
    start = source.index(f'public static CharacterConfig {preset}()')
    end = source.find('public static CharacterConfig ', start + 10)
    body = source[start:end if end > 0 else None]
    at = body.index(f'combat.{slot} = new AttackData')
    body = body[at:body.index('\n            };', at)]
    hits = []
    for match in re.finditer(r'new AttackHit\s*\{(.*?)\n\s*\}', body, re.S):
        values = dict(re.findall(r'(\w+) = (-?[\d.]+f?|true)', match[1]))

        def number(key):
            return float(values.get(key, '0').rstrip('f'))
        hits.append(dict(start=number('StartTick'), active=number('ActiveTicks'), forever='UntilEnd' in values, x=number('OffsetX'), y=number('OffsetY'),
                         w=number('HalfWidth'), h=number('HalfHeight'), angle=math.radians(number('AngleDeg'))))
    return hits


def main():
    args = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    for name in ('film', 'preset', 'take', 'slot', 'out'):
        args.add_argument(name)
    args.add_argument('--height', type=float, default=3.4)
    args.add_argument('--zoom', type=float, default=0.6)
    args.add_argument('--cols', type=int, default=6)
    args.add_argument('--scale', type=float, default=0.65)
    a = args.parse_args()
    hits = read_hits(a.preset, a.slot)
    film = Path(a.film)
    pictures = []
    for line in (film / 'log.txt').read_text(encoding='utf-8').splitlines():
        match = re.match(rf'{re.escape(a.take)} (\d+) .* f(-?1) Attack/{a.slot}/(\d+) ', line)
        if not match:
            continue
        frame, facing, tick = int(match[1]) + 1, int(match[2]), int(match[3])
        path = film / a.take / f'{frame:04d}.png'
        live = [hit for hit in hits if tick >= hit['start'] and (hit['forever'] or tick < hit['start'] + hit['active'])]
        if not live or not path.exists():
            continue
        image = Image.open(path).convert('RGB')
        width, height = image.size
        pixels = height * a.zoom / a.height
        draw = ImageDraw.Draw(image)
        for hit in live:
            corners = []
            for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                x, y = sx * hit['w'], sy * hit['h']
                cos, sin = math.cos(hit['angle']), math.sin(hit['angle'])
                x, y = x * cos - y * sin + hit['x'], x * sin + y * cos + hit['y']
                corners.append((width / 2 + x * facing * pixels, height / 2 - (y - CAMERA_UP) * pixels))
            draw.line(corners + corners[:1], fill=(255, 40, 40), width=3)
        draw.text((6, 6), f'frame {frame} tick {tick}', fill=(255, 255, 0))
        pictures.append(image.resize((int(width * a.scale), int(height * a.scale)), Image.LANCZOS))
    if not pictures:
        sys.exit('判定の出ている絵がない（場面と技の名前、撮る間隔を確かめる）')
    width, height = pictures[0].size
    rows = (len(pictures) + a.cols - 1) // a.cols
    sheet = Image.new('RGB', (width * a.cols, height * rows))
    for i, picture in enumerate(pictures):
        sheet.paste(picture, (i % a.cols * width, i // a.cols * height))
    sheet.save(a.out)
    print(f'{a.out}: {len(pictures)} 枚')


if __name__ == '__main__':
    main()
