"""字体の文字の形を、多角形のまま使えるデータにする道具（docs/29 6 章）。

    python3 -I tools/fonts/glyph_shapes.py              Orbitron-Black.ttf から Orbitron-Black.glyphs.bytes を作る

画面いっぱいの大きな文字を動かす演出（ShapeBrush.Text）は、文字を絵（字体のテクスチャ）ではなく多角形で描く。どんな大きさでもぼやけず、
斜めに切る・割る・縁だけにする・1 文字ずつ動かすことができる。ゲームの中（GlyphShapes.cs）は、できたデータを読むだけ。
字体は同じフォルダの Orbitron（SIL Open Font License。OFL の文は Orbitron-OFL.txt）。fonttools が要る（pip install fonttools。ゲームには入らない）。

データ（小さい順のバイト列）: 印 'AGLF'、版、1 em の大きさ、大文字の高さ、文字の数、
  文字ごとに: 番号・送り幅・塗る形（凸の多角形。頂点と、どの辺が文字の外側の縁か）・縁の線（折れ線。閉じている）
  最後に: 詰める組（左の文字・右の文字・ずらす量）
"""
import os
import struct
import sys

from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.ttLib import TTFont

HERE = os.path.dirname(os.path.abspath(__file__))
FOLDER = os.path.join(HERE, '..', '..', 'Assets', '_Project', 'Resources', 'Fonts')
CHARS = [chr(c) for c in range(0x20, 0x7f)]
# 曲線を折れ線にする細かさ（1 em を 1000 としたときの、曲線からのずれ）。
TOLERANCE = 1.2


def flatten(points, tolerance):
    """制御点の並び（2 次か 3 次）を折れ線にする（始まりの点は含めない）。"""
    def at(t):
        q = list(points)
        while len(q) > 1:
            q = [(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t) for a, b in zip(q, q[1:])]
        return q[0]
    for count in range(1, 24):
        curve = [at(i / count) for i in range(count + 1)]
        worst = 0.0
        for i in range(count):
            m = at((i + 0.5) / count)
            a, b = curve[i], curve[i + 1]
            worst = max(worst, abs((b[0] - a[0]) * (m[1] - a[1]) - (b[1] - a[1]) * (m[0] - a[0])) / max(1e-6, ((b[0] - a[0]) ** 2 + (b[1] - a[1]) ** 2) ** 0.5))
        if worst <= tolerance:
            break
    return curve[1:]


def contours(font, char):
    glyphs, cmap = font.getGlyphSet(), font.getBestCmap()
    if ord(char) not in cmap:
        return None, 0
    name = cmap[ord(char)]
    pen = DecomposingRecordingPen(glyphs)
    glyphs[name].draw(pen)
    tolerance = TOLERANCE * font['head'].unitsPerEm / 1000
    out, now = [], []
    for op, args in pen.value:
        if op == 'moveTo':
            now = [args[0]]
        elif op == 'lineTo':
            now.append(args[0])
        elif op == 'curveTo':
            now += flatten([now[-1], *args], tolerance)
        elif op == 'qCurveTo':
            points = list(args)
            if points[-1] is None:
                raise ValueError(f'{char}: 始まりのない曲線')
            last = now[-1]
            for i in range(len(points) - 1):
                end = points[i + 1] if i == len(points) - 2 else ((points[i][0] + points[i + 1][0]) / 2, (points[i][1] + points[i + 1][1]) / 2)
                now += flatten([last, points[i], end], tolerance)
                last = end
        elif op in ('closePath', 'endPath'):
            clean = []
            for p in now:
                p = (round(p[0]), round(p[1]))
                if not clean or p != clean[-1]:
                    clean.append(p)
            if len(clean) > 1 and clean[0] == clean[-1]:
                clean.pop()
            # まっすぐ並んだ点を除く。
            i = 0
            while len(clean) > 3 and i < len(clean):
                a, b, c = clean[i - 1], clean[i], clean[(i + 1) % len(clean)]
                if abs((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])) < 1e-6:
                    clean.pop(i)
                else:
                    i += 1
            if len(clean) >= 3:
                out.append(clean)
    return out, glyphs[name].width


def trapezoids(outlines):
    """縁の線の中（重なりは塗る）を、上下の辺が水平な台形に分ける。左右の辺が同じ線なら上下につなぐ。"""
    edges = []
    for line in outlines:
        for a, b in zip(line, line[1:] + line[:1]):
            if a[1] != b[1]:
                low, high, turn = (a, b, 1) if a[1] < b[1] else (b, a, -1)
                edges.append((low, high, turn))
    levels = sorted({p[1] for line in outlines for p in line})
    # 途中で交わる線はない字体だが、念のため交わる高さも足す（Orbitron にはない）。
    def x_at(edge, y):
        (x0, y0), (x1, y1), _ = edge
        return x0 + (x1 - x0) * (y - y0) / (y1 - y0)
    open_, done = {}, []
    for y0, y1 in zip(levels, levels[1:]):
        middle = (y0 + y1) / 2
        crossing = sorted((e for e in edges if e[0][1] <= y0 and e[1][1] >= y1), key=lambda e: x_at(e, middle))
        spans, depth, left = [], 0, None
        for e in crossing:
            before = depth
            depth += e[2]
            if before == 0 and depth != 0:
                left = e
            elif before != 0 and depth == 0:
                spans.append((left, e))
        following = {}
        for left, right in spans:
            key = (left, right)
            if key in open_:
                following[key] = open_.pop(key)
            else:
                following[key] = y0
        done += [(key, start, y0) for key, start in open_.items()]
        open_ = following
    done += [(key, start, levels[-1]) for key, start in open_.items()]
    shapes = []
    for (left, right), y0, y1 in done:
        shapes.append([(x_at(left, y0), x_at(right, y0), y0), (x_at(left, y1), x_at(right, y1), y1)])
    return shapes


def polygons(outlines):
    """台形を、反時計回りの凸の多角形にする。水平な辺は、隣の台形と接する所で分けて、外側の縁かどうかを辺ごとに付ける。"""
    shapes = trapezoids(outlines)
    out = []
    for low, high in shapes:
        def split(x0, x1, y, others):
            """x0→x1 の水平な辺を、others（隣の台形の辺の範囲）で分ける。(点の並び, 外側か)。"""
            cuts = {x0, x1}
            lo, hi = min(x0, x1), max(x0, x1)
            for a, b in others:
                for x in (a, b):
                    if lo < x < hi:
                        cuts.add(x)
            line = sorted(cuts, reverse=x0 > x1)
            parts = []
            for a, b in zip(line, line[1:]):
                m = (a + b) / 2
                parts.append((a, not any(min(p, q) - 1e-6 <= m <= max(p, q) + 1e-6 for p, q in others)))
            return parts
        below = [(h[0], h[1]) for _, h in shapes if h[2] == low[2]]
        above = [(l[0], l[1]) for l, _ in shapes if l[2] == high[2]]
        points, flags = [], []
        if low[0] < low[1]:
            for x, outer in split(low[0], low[1], low[2], below):
                points.append((x, low[2])); flags.append(outer)
        points.append((low[1], low[2])); flags.append(True)
        if high[0] < high[1]:
            for x, outer in split(high[1], high[0], high[2], above):
                points.append((x, high[2])); flags.append(outer)
        points.append((high[0], high[2])); flags.append(True)
        clean, marks = [], []
        for p, f in zip(points, flags):
            if clean and abs(clean[-1][0] - p[0]) < 1e-6 and abs(clean[-1][1] - p[1]) < 1e-6:
                marks[-1] = f
                continue
            clean.append(p); marks.append(f)
        if len(clean) > 1 and abs(clean[0][0] - clean[-1][0]) < 1e-6 and abs(clean[0][1] - clean[-1][1]) < 1e-6:
            clean.pop(); marks.pop()
        if len(clean) >= 3:
            out.append((clean, marks))
    return out


def kerning(font):
    """大きく組むときに詰める組（GPOS の kern）。"""
    cmap = font.getBestCmap()
    names = {cmap[ord(c)]: c for c in CHARS if ord(c) in cmap}
    pairs = {}
    if 'GPOS' not in font:
        return pairs
    table = font['GPOS'].table
    wanted = {i for f in table.FeatureList.FeatureRecord if f.FeatureTag == 'kern' for i in f.Feature.LookupListIndex}
    for index in sorted(wanted):
        for sub in table.LookupList.Lookup[index].SubTable:
            sub = getattr(sub, 'ExtSubTable', sub)
            if sub.LookupType != 2:
                continue
            for i, first in enumerate(sub.Coverage.glyphs):
                if first not in names:
                    continue
                if sub.Format == 1:
                    for record in sub.PairSet[i].PairValueRecord:
                        if record.SecondGlyph in names and record.Value1 is not None:
                            pairs.setdefault((names[first], names[record.SecondGlyph]), getattr(record.Value1, 'XAdvance', 0))
                else:
                    row = sub.Class1Record[sub.ClassDef1.classDefs.get(first, 0)].Class2Record
                    for second, char in names.items():
                        value = row[sub.ClassDef2.classDefs.get(second, 0)].Value1
                        if value is not None and getattr(value, 'XAdvance', 0):
                            pairs.setdefault((names[first], char), value.XAdvance)
    return {k: v for k, v in pairs.items() if v}


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else 'Orbitron-Black'
    font = TTFont(os.path.join(FOLDER, name + '.ttf'))
    em, cap = font['head'].unitsPerEm, getattr(font['OS/2'], 'sCapHeight', 0) or 720
    body, count, shapes, points = b'', 0, 0, 0
    for char in CHARS:
        outlines, width = contours(font, char)
        if outlines is None:
            continue
        parts = polygons(outlines) if outlines else []
        body += struct.pack('<Hhh', ord(char), round(width), len(parts))
        for vertices, flags in parts:
            mask = sum(1 << i for i, f in enumerate(flags) if f)
            body += struct.pack('<BH', len(vertices), mask)
            for x, y in vertices:
                body += struct.pack('<ff', x, y)
            points += len(vertices)
        body += struct.pack('<h', len(outlines))
        for line in outlines:
            body += struct.pack('<h', len(line))
            for x, y in line:
                body += struct.pack('<hh', x, y)
        count += 1
        shapes += len(parts)
    pairs = kerning(font)
    tail = struct.pack('<h', len(pairs)) + b''.join(struct.pack('<HHh', ord(a), ord(b), v) for (a, b), v in sorted(pairs.items()))
    out = os.path.join(FOLDER, name + '.glyphs.bytes')
    with open(out, 'wb') as f:
        f.write(b'AGLF' + struct.pack('<hhhh', 1, em, cap, count) + body + tail)
    print(f'{os.path.relpath(out)}  文字 {count}、多角形 {shapes}（頂点 {points}）、詰める組 {len(pairs)}、{os.path.getsize(out)} バイト、1 em {em}・大文字 {cap}')


if __name__ == '__main__':
    main()
