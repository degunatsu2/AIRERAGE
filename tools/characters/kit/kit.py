"""キャラクターの 3D モデルを、作る・撮る・確かめる入口（docs/27 の 4 章）。

bash tools/characters/kit/model.sh キャラクターのフォルダ 命令 [引数]

  new "英語の名前" --prefix XX [--body girl|boy|woman|man]
                             新しいキャラクターを始める。storm_runner を写し、名前と印を替えたフォルダを作る（そのまま組み立てられる）
  paint                      絵を全部描く（並べて動かすので 1〜2 分）。 --fast で粗く速く
  shot 出力 build.pyの引数…   組み立てて撮る（向きの名前は build.py の SHOTS）
  face 出力 [角度…]          顔を横へ回して撮る（初めは 0 30 45 60 75 90 度）。 --face 表情  --el 上からの角度  --bald 髪なし
  mouth 出力 [表情…]         口もとを 4 つの向きから拡大する
  faces 出力                 表情を全部
  turn 出力                  まわりから 8 つの向き
  poses 出力                 確認の姿勢を全部
  hands 出力                 手だけ、4 つの形 × 4 つの向き
  measure [measure.pyの引数]  書き出した VRM の比率を目安と比べる
  poke [姿勢…]               服の中の物が布の外へ出ていないかを、姿勢ごとに測る（poke.py）
  export                     .blend・FBX・VRM を書き出し、絵を Unity のフォルダへ写す（約 2 分）
  gear                       小物（gear.py があるキャラクターだけ）を作り直し、Unity と Art へ書き出す（約 2 分）
  gear look 出力 [向き…]      小物を付けて撮る（向きの名前は gear.py の VIEWS。姿勢:向き とも書ける）。形を変えたら先に gear bake
  viewer 出力 [ファイル.vrm]  VRM ビューワーで、V サイン・手を振る・あいさつの動きをさせて撮る
  motion strip 出力 [動き…]  動き（motions.py）を、試合と同じ横から見たコマに並べる。 --turn 角度  --every コマ  --wide
  motion check [動き…]       動きを数で調べる（届かない足・曲げすぎ・飛び・床と壁へのめり込み）
  motion palm 動き [コマ]    手のひらを壁に付ける腕の値を探す
  motion export              Unity が読む動きのファイルを書く
  check 出力                 仕上げの確認（measure・poke と、上の絵の一式）。約 5 分半

出力はフォルダの名前。Logs/Models/<キャラクター>/ の下に絵ができ、並べた 1 枚は <出力>.png。キャラクターごとの設定は、そのフォルダの kit.json。
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
BLENDER = os.environ.get('AIRERAGE_BLENDER', 'blender')
NOISE = ('Fra:', 'Saved', 'Time:', 'Blender ', 'Read ')


class Kit:
    def __init__(self, name):
        self.dir = os.path.join(HERE, '..', name)
        if not os.path.exists(os.path.join(self.dir, 'kit.json')):
            raise SystemExit(f'{name}/kit.json がない')
        with open(os.path.join(self.dir, 'kit.json')) as f:
            self.c = json.load(f)
        self.work = os.environ.get('AIRERAGE_MODEL_WORK') or os.path.join(REPO, 'Logs', 'Models', name)
        os.makedirs(self.work, exist_ok=True)
        self.vrm = os.path.join(REPO, self.c['art'], self.c['name'] + '.vrm')

    def out(self, o):
        d = os.path.join(self.work, o)
        os.makedirs(d, exist_ok=True)
        return d

    def blender(self, script, args, log, spot=''):
        env = dict(os.environ, SR_SPOT=spot) if spot else dict(os.environ)
        cmd = [BLENDER, '-b', '-noaudio', '--python-exit-code', '1', '-P', script, '--', *map(str, args)]
        if shutil.which('xvfb-run') and not os.environ.get('DISPLAY'):
            cmd = ['xvfb-run', '-a', *cmd]
        r = subprocess.run(cmd, cwd=self.dir, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        with open(log, 'w') as f:
            f.write(r.stdout)
        if r.returncode:
            print('\n'.join(q for q in r.stdout.splitlines() if q.strip() and not q.startswith(NOISE))[-3000:])
            raise SystemExit(f'失敗した（{log}）')
        return r.stdout

    def build(self, o, args, spot='', tag=''):
        d = self.out(o)
        return self.blender('build.py', ['--out', d, *args], os.path.join(d, f'log{tag}.txt'), spot)


def sheet(path, rows, height, names=None):
    """絵を並べて 1 枚にする。rows = [[ファイル, …], …]。左下に名前を書く。"""
    from PIL import Image, ImageDraw, ImageFont
    font = ImageFont.truetype(os.path.join(REPO, 'Assets/_Project/Resources/Fonts/MPLUS1-Regular.ttf'), 17) if os.path.exists(os.path.join(REPO, 'Assets/_Project/Resources/Fonts/MPLUS1-Regular.ttf')) else None
    strips = []
    for r in rows:
        ims = []
        for f in r:
            im = Image.open(f).convert('RGB')
            im = im.resize((max(1, round(im.width * height / im.height)), height), Image.LANCZOS)
            t = (names or {}).get(f, os.path.basename(f)[:-4])
            d = ImageDraw.Draw(im)
            w = d.textlength(t, font=font) + 10
            d.rectangle((0, height - 24, w, height), fill=(30, 34, 38))
            d.text((5, height - 23), t, fill=(240, 240, 240), font=font)
            ims.append(im)
        s = Image.new('RGB', (sum(i.width for i in ims), height), (147, 160, 158))
        x = 0
        for i in ims:
            s.paste(i, (x, 0))
            x += i.width
        strips.append(s)
    im = Image.new('RGB', (max(s.width for s in strips), height * len(strips)), (147, 160, 158))
    for n, s in enumerate(strips):
        im.paste(s, (0, n * height))
    im.save(path)
    print('並べた絵', path, im.size)


def new(folder, a):
    """完成している storm_runner の写しから始める。形も骨も VRM も通る状態で始めて、表を 1 つずつ書き替えていく。"""
    p = argparse.ArgumentParser(prog='new')
    p.add_argument('title', help='英語の名前（例: "RISK TAKER"）')
    p.add_argument('--prefix', required=True, help='部品・材質・絵の名前に付ける印（例: RT）。ほかのキャラクターと重ねない')
    p.add_argument('--body', default='girl', choices=('girl', 'boy', 'woman', 'man'))
    a = p.parse_args(a)
    src, dst = os.path.join(HERE, '..', 'storm_runner'), os.path.join(HERE, '..', folder)
    if os.path.exists(dst):
        raise SystemExit(f'{folder} は、もうある')
    camel = ''.join(q.capitalize() for q in a.title.split())
    swap = [(r'(?<![A-Za-z0-9])SR_(?!SPOT|FAST)', a.prefix + '_'), ('StormRunner', camel), ('STORM RUNNER', a.title), ('STORM_RUNNER', a.title.replace(' ', '_')), ('storm_runner', folder)]
    os.makedirs(dst)
    for f in sorted(os.listdir(src)):
        if f.endswith('.npz') or f == '.gitignore':
            shutil.copy2(os.path.join(src, f), os.path.join(dst, f))
        elif f.endswith('.py') or f == 'kit.json':
            with open(os.path.join(src, f), encoding='utf-8') as g:
                t = g.read()
            for x, y in swap:
                t = re.sub(x, y, t)
            if f == 'kit.json':
                t = t.replace('"body": "girl"', f'"body": "{a.body}"')
            with open(os.path.join(dst, f), 'w', encoding='utf-8') as g:
                g.write(t)
    with open(os.path.join(dst, 'README.md'), 'w', encoding='utf-8') as g:
        g.write(README.format(title=a.title, folder=folder, camel=camel))
    print(f"""作った: tools/characters/{folder}（まだ STORM RUNNER の形のまま）
まず動くことを確かめる:
  bash tools/characters/kit/model.sh {folder} paint --fast
  bash tools/characters/kit/model.sh {folder} turn start
立ち絵は、作るときの枠（1280 × 1920。頭のてっぺん 61・靴の底 1845）に合わせてから置く。顔の拡大はそのまま置く:
  python3 tools/characters/kit/frames.py fit 立ち絵.png Art/{camel}/reference/illustration.png body 頭のてっぺんのx,y 靴の底のx,y
  （Art/{camel}/reference/face.png。どちらも、書き出しが .blend へ入れる）
頭身と身長は、形ではなく balance.py の HEAD（首から上の割合）と HEIGHT（全体の割合）で決める。
それから、docs/27 の 5 章の順に表を書き替える。kit.json の face_at・mouth_at・cover も、形に合わせて直す。""")


README = """# {title} の 3D モデル（tools/characters/{folder}）

作り方は [`docs/27`](../../../docs/27_character_modeling_guide.md)。ファイルの役割と、直すときの手がかりは [`storm_runner/README.md`](../storm_runner/README.md) と同じ。

```bash
bash tools/characters/kit/model.sh {folder} paint      # 絵
bash tools/characters/kit/model.sh {folder} export     # Art/{camel}/ と Assets/_Project/Models/Characters/{camel}/ へ
bash tools/characters/kit/model.sh {folder} check final   # 仕上げの確認
```

## 参考の優先順位と、資料の食い違い

| 場所 | 立ち絵 | 動画 | モデル |
|---|---|---|---|

## 形の判断と理由

| 判断 | 理由 |
|---|---|
"""


def paint(k, a):
    env = dict(os.environ, **({'SR_FAST': '1'} if '--fast' in a else {}))
    tex = os.path.join(k.dir, 'textures')
    os.makedirs(tex, exist_ok=True)

    def run(job):
        r = subprocess.run([sys.executable, job[0], 'textures', *job[1:]], cwd=k.dir, env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        return job, r
    with ThreadPoolExecutor(4) as ex:
        for job, r in ex.map(run, k.c['paint']):
            print('  描いた' if not r.returncode else '  失敗', ' '.join(job))
            if r.returncode:
                raise SystemExit(r.stdout[-3000:])


def face(k, a):
    p = argparse.ArgumentParser(prog='face')
    p.add_argument('out')
    p.add_argument('angles', nargs='*', default=[])
    p.add_argument('--face', default='neutral')
    p.add_argument('--el', default='0')
    p.add_argument('--at', default=k.c['face_at'], help='見る点 x,y,z と、1 m あたりの画素')
    p.add_argument('--dist', default='', help='カメラの距離（m）。手本の画面（reference_face.js）と同じ見え方で比べるときに、目からあごの長さの 16 倍ほどを入れる')
    p.add_argument('--bald', action='store_true')
    a = p.parse_args(a)
    ang = a.angles or ['0', '30', '45', '60', '75', '90']
    shots = ['spot' + (str(i) if i else '') for i in range(len(ang))]
    k.build(a.out, ['--only', ('head,' if a.bald else 'head,hair,') + k.c.get('neck', 'jacket'), '--faces', a.face, '--shots', *shots], ';'.join(f'{q},{a.el},{a.at}' + (f',{a.dist}' if a.dist else '') for q in ang))
    f = [os.path.join(k.work, a.out, f'face_{a.face}_{s}.png') for s in shots]
    n = (len(f) + 1) // 2 if len(f) > 4 else len(f)
    sheet(os.path.join(k.work, a.out + '.png'), [f[i:i + n] for i in range(0, len(f), n)], 620, {q: f'{d}°' for q, d in zip(f, ang)})


def mouth(k, a):
    o, fs = a[0], a[1:] or ['neutral', 'smile', 'A', 'I', 'U', 'E', 'O']
    k.build(o, ['--only', 'head', '--faces', *fs, '--shots', 'spot', 'spot1', 'spot2', 'spot3'], ';'.join(f"{q},0,{k.c['mouth_at']}" for q in (0, 45, 75, 90)))
    sheet(os.path.join(k.work, o + '.png'), [[os.path.join(k.work, o, f'face_{f}_{s}.png') for s in ('spot', 'spot1', 'spot2', 'spot3')] for f in fs], 380)


def faces(k, a):
    out = k.build(a[0], ['--faces', 'all', '--shots', 'expr'])
    f = sorted((os.path.join(k.work, a[0], q) for q in os.listdir(k.out(a[0])) if q.startswith('face_') and q.endswith('_expr.png')), key=os.path.getmtime)
    sheet(os.path.join(k.work, a[0] + '.png'), [f[i:i + 5] for i in range(0, len(f), 5)], 440)
    return out


def turn(k, a):
    s = [f't{q}' for q in range(0, 360, 45)]
    k.build(a[0], ['--pose', k.c['rest'], '--follow', '--shots', *s])
    f = [os.path.join(k.work, a[0], q + '.png') for q in s]
    sheet(os.path.join(k.work, a[0] + '.png'), [f[:4], f[4:]], 860)


def poses(k, a):
    jobs = k.c['poses']                                                          # [[姿勢, 向き, …], …]
    by = {}
    for q in jobs:
        by.setdefault(tuple(q[1:]), []).append(q[0])
    with ThreadPoolExecutor(2) as ex:
        list(ex.map(lambda q: k.build(a[0], ['--poses', *q[1][1], '--shots', *q[1][0]], tag=str(q[0])), enumerate(by.items())))
    f = [os.path.join(k.work, a[0], f'{q[0]}_{s}.png') for q in jobs for s in q[1:]]
    sheet(os.path.join(k.work, a[0] + '.png'), [f[i:i + 5] for i in range(0, len(f), 5)], 620)


def hands(k, a):
    p, s = ['hand_rest', 'hand_relax', 'hand_v', 'hand_fist'], ['hback', 'hbackr', 'hpalm', 'hpalmr']
    with ThreadPoolExecutor(2) as ex:                                            # 組み立てより撮るほうが長いので、半分ずつ
        list(ex.map(lambda i: k.build(a[0], ['--only', 'limbs', '--poses', *p[i::2], '--shots', *s], tag=str(i)), (0, 1)))
    sheet(os.path.join(k.work, a[0] + '.png'), [[os.path.join(k.work, a[0], f'{q}_{v}.png') for v in s] for q in p], 420)


def parts(k, a):
    k.build(a[0], ['--pose', k.c['rest'], '--shots', *k.c['parts']])
    f = [os.path.join(k.work, a[0], q + '.png') for q in k.c['parts']]
    sheet(os.path.join(k.work, a[0] + '.png'), [f[i:i + 6] for i in range(0, len(f), 6)], 420)


def measure(k, a):
    vrm = [q for q in a if q.endswith('.vrm')] or [k.vrm]
    subprocess.run([sys.executable, os.path.join(HERE, 'measure.py'), *vrm, '--body', k.c.get('body', 'girl'), *[q for q in a if not q.endswith('.vrm')]])


def poke(k, a):
    subprocess.run([sys.executable, os.path.join(HERE, 'poke.py'), k.dir, *a])


def export(k, a):
    art, uni, n = os.path.join(REPO, k.c['art']), os.path.join(REPO, k.c['unity']), k.c['name']
    for f, t in (('illustration.png', '立ち絵。1280×1920'), ('face.png', '顔の拡大')):
        if not os.path.exists(os.path.join(art, 'reference', f)):
            raise SystemExit(f"{k.c['art']}/reference/{f}（{t}）がない。.blend の参考の絵に使う")
    if not os.path.isdir(os.path.join(k.dir, 'textures')):
        raise SystemExit('絵がない。先に paint')
    os.makedirs(art, exist_ok=True)
    os.makedirs(os.path.join(uni, 'Textures'), exist_ok=True)
    log = os.path.join(k.work, 'export.txt')
    o = k.blender('export.py', ['textures', os.path.join(art, n + '.blend'), os.path.join(uni, n + '.fbx'), os.path.join(art, 'reference'), k.vrm], log)
    print('\n'.join(q for q in o.splitlines() if q.strip() and not q.startswith(NOISE))[-1800:])
    for f in sorted(os.listdir(os.path.join(k.dir, 'textures'))):
        if f.startswith('T_'):
            shutil.copy2(os.path.join(k.dir, 'textures', f), os.path.join(uni, 'Textures', f))
    if os.path.exists(os.path.join(k.dir, 'motions.py')):
        actions(k)


def actions(k):
    """動き（motions.py）を、書き出した .blend にアクションとして入れる。"""
    import motion as m
    blend, data = os.path.join(REPO, k.c['art'], k.c['name'] + '.blend'), os.path.join(k.work, 'actions.npz')
    m.samples(*m.load(k), data)
    o = k.blender(os.path.join(HERE, 'actions.py'), [blend, data, k.dir], os.path.join(k.work, 'actions.txt'))
    print('\n'.join(q for q in o.splitlines() if q.startswith('アクション')), f'{os.path.getsize(blend) // 1024} KB')


def motion(k, a):
    import motion as m
    sys.exit(m.main(k, a))


def gear(k, a):
    """小物（gear.py・paint_gear.py）: 形と焼き込み → 絵 → FBX・.blend・VRM。身体を先に export しておく。"""
    step, work = a[0] if a else 'all', k.out('gear')
    tex, log = os.path.join(work, 'tex'), lambda n: os.path.join(work, n + '.txt')
    os.makedirs(tex, exist_ok=True)
    art, uni, n = os.path.join(REPO, k.c['art']), os.path.join(REPO, k.c['unity']), k.c['name'] + 'Gear'
    if step in ('all', 'bake'):
        for f in ('P.pkl', 'gear.pkl', 'gear_maps.npz'):                         # 前の身体・前の形の控えを使わない
            if os.path.exists(os.path.join(work, f)):
                os.remove(os.path.join(work, f))
        k.blender('gear.py', ['bake', work], log('bake'))
        r = subprocess.run([sys.executable, 'paint_gear.py', work, tex], cwd=k.dir, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        print(r.stdout[-600:].strip())
        if r.returncode:
            raise SystemExit('小物の絵を描けなかった')
    if step == 'look':
        o = k.blender('gear.py', ['look', work, tex, *a[2:]], log('look'))
        f = [q.split(' ', 1)[1] for q in o.splitlines() if q.startswith('撮った ')]
        for q in f:
            shutil.copy2(q, k.out(a[1]))
        sheet(os.path.join(k.work, a[1] + '.png'), [f[i:i + 5] for i in range(0, len(f), 5)], 620)
    if step == 'all':
        jobs = (['fbx', work, os.path.join(uni, n + '.fbx')],
                ['wear', work, tex, os.path.join(art, k.c['name'] + '.blend'), os.path.join(art, n + '.blend'), os.path.join(art, n + '.vrm')])
        for q in jobs:
            o = k.blender('gear.py', q, log(q[0]))
            print('\n'.join(x for x in o.splitlines() if x.startswith(('   SR_', 'VRM', 'EXPORT'))))
        for f in sorted(os.listdir(tex)):
            shutil.copy2(os.path.join(tex, f), os.path.join(uni, 'Textures', f))


def viewer(k, a):
    vrm = ([q for q in a[1:] if q.endswith('.vrm')] or [k.vrm])[0]
    d = k.out(a[0])
    root = subprocess.run(['npm', 'root', '-g'], stdout=subprocess.PIPE, text=True).stdout.strip()
    env = dict(os.environ, NODE_PATH=root)
    jobs = k.c['viewer']                                                         # [[名前, 動き, "高さ,距離", 向き, "秒,秒"], …]

    def run(q):
        return subprocess.run(['node', os.path.join(HERE, 'viewer.js'), os.path.join(d, q[0]), vrm, *q[1:]], env=env, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    with ThreadPoolExecutor(2) as ex:
        for q, r in zip(jobs, ex.map(run, jobs)):
            if r.returncode:
                print('  撮れなかった', q[0], r.stdout[-400:])
    f = [os.path.join(d, f"{q[0]}_{s.replace('.', 'p')}.png") for q in jobs for s in q[4].split(',')]
    f = [q for q in f if os.path.exists(q)]
    sheet(os.path.join(k.work, a[0] + '.png'), [f[i:i + 4] for i in range(0, len(f), 4)], 560)


def check(k, a):
    o, t = a[0], time.time()
    measure(k, ['--picture', os.path.join(k.work, o + '_contour.png')])
    with ThreadPoolExecutor(2) as ex:                                            # 描画が重いので、2 つずつ
        q = [ex.submit(f, k, [o + '_' + n, *x]) for n, f, x in (('turn', turn, []), ('face', face, []), ('faces', faces, []), ('parts', parts, []), ('hands', hands, []))]
        [x.result() for x in q]
    poses(k, [o + '_poses'])
    poke(k, [])
    print(f'{time.time() - t:.0f} 秒。docs/27 の「仕上げの確認」の表を、この絵で上から見ていく')


COMMANDS = dict(paint=paint, face=face, mouth=mouth, faces=faces, turn=turn, poses=poses, hands=hands, parts=parts, measure=measure, poke=poke, export=export, gear=gear, viewer=viewer, motion=motion, check=check,
                shot=lambda k, a: k.build(a[0], a[1:]))

if __name__ == '__main__':
    if len(sys.argv) > 3 and sys.argv[2] == 'new':
        new(sys.argv[1], sys.argv[3:])
        sys.exit(0)
    if len(sys.argv) < 3 or sys.argv[2] not in COMMANDS:
        print(__doc__)
        sys.exit(1)
    q = COMMANDS[sys.argv[2]](Kit(sys.argv[1]), sys.argv[3:])
    if sys.argv[2] == 'shot':
        print('\n'.join(x for x in q.splitlines() if x.strip() and not x.startswith(NOISE))[-1500:])
