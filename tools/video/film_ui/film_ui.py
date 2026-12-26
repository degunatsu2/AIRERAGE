"""ゲームの画面を、台本のとおりに操作しながら 1 コマずつ撮り、鳴った音も混ぜて mp4 にする道具（docs/29_motion_reference.md 1.3）。

    python3 -I tools/video/film_ui/film_ui.py prepare 写しのフォルダ            本体のプロジェクトを写し、時計と音の口を撮影用に差し替える
    python3 -I tools/video/film_ui/film_ui.py film 写し 台本.txt 出力のフォルダ   撮る（xvfb と Unity。1 コマ 0.1〜1 秒）
    python3 -I tools/video/film_ui/film_ui.py mix 写し 出力のフォルダ 場面 出力.mp4  撮った 1 場面を、音つきの mp4 にする

本体のプロジェクトは変えない（差し替えるのは写しだけ。写しは prepare をもう一度すれば本体と同じ所から作り直される）。
撮った mp4 は、watch.py（絵の動き）と listen.py sync（音との合い方）でそのまま測れる。

台本は 1 行に 1 つの命令（# から後ろは説明）:
    size 960 540 ／ every 2（何コマごとに残すか。1 秒は 60 コマ）／ hud on・off（OnGUI の表示も重ねるか）
    boot（ゲームを始める）／ menu（最初の画面が出るまで待つ）／ rec 名前・stop（残し始める・やめる）／ wait 秒 ／ loaded（読み込みが済むまで待つ）
    any（タイトルで何か押す）／ title ／ select 物の名前 ／ submit ／ cancel ／ move up・down・left・right ／ key キーの名前 ／ hold キーの名前 秒
    match ステージのシーン 人数（CPU だけの試合）／ play ステージのシーン 人数 キャラクターの番号（1 人目をキーボードで動かす）／ timeattack ステージのシーン キャラクターの番号 ／ tutorial
    until 部品 メンバー 値 [秒] ／ set 部品 メンバー 値 ／ call 部品 関数 値…
    試合の中: state 番号 名前=値…（状態を変える）／ coin 枚数 ／ sweep [残す枚数] ／ tobank 枚数 [連鎖] ／ skip 秒 ／ ends 秒 ／ click [キー] ／ camera x y 距離 ／ rules 番号
    知らせ: toast 種類 数 名前 ／ social emote・ping・vote 人 番号 [x y]（ネットワークにつながずに、描くところだけ）
絵は、エディタの Game ビューと同じ描き方（カメラ → 画面に重ねる uGUI → OnGUI）で撮るので、遊んでいるときの見え方と同じになる。
"""
import argparse
import os
import re
import shutil
import subprocess
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
UNITY = os.environ.get('UNITY_EDITOR', '/opt/unity/6000.3.27f2/Editor/Unity')
CLOCK = 'global::Airerage.Runtime.FilmClock'
SWAPS = ((re.compile(r'(?:UnityEngine\.)?\bTime\.unscaledTime\b'), CLOCK + '.Now'), (re.compile(r'(?:UnityEngine\.)?\bTime\.unscaledDeltaTime\b'), CLOCK + '.Delta'),
         (re.compile(r'(?:UnityEngine\.)?\bAudioSettings\.dspTime\b'), CLOCK + '.Dsp'))
# (ファイル, 元の文, 差し替え)。差し替えの {0} は撮影用の時計、{1} は元の文。元の文が見つからなければ止まる（本体の書き方が変わったら、ここを直す）。
# 動画では絵と音の遅れがないので、曲の時計の「耳に届くまでの遅れ」も 0 にする。
HOOKS = (
    ('Runtime/Audio/SoundBank.cs', 'source.PlayOneShot(clip, volume);', '{1} {0}.Sound(clip.name, clip, volume, pitch, {0}.Now);'),
    ('Runtime/Audio/SoundBank.cs', 'source.PlayScheduled(at);', '{1} {0}.Sound(clip.name, clip, volume, pitch, at);'),
    ('Runtime/Audio/SoundBank.cs', 'double now = AudioSettings.dspTime;\n            for (int i = 0; i < _sources.Length; i++)\n            {\n                if (_sources[i].clip != null',
     '{0}.SoundCancel(_sources.Length); {1}'),
    ('Runtime/Audio/MusicClock.cs', 'double heard = playhead - _latency * speed;', 'double heard = playhead;'),
    ('Runtime/Audio/MusicClock.cs', 'public double Latency => _latency;', 'public double Latency => _latency * 0.0;'),
    ('Runtime/Audio/LoopingMusic.cs', 'source.SetScheduledEndTime(part.End);', '{1} {0}.Music(GetHashCode(), index, clip.name, part.Start, part.End, from, _speed);'),
    ('Runtime/Audio/LoopingMusic.cs', 'float volume = _volume * (Cue != null ? Cue.Volume : 1f);', '{1} {0}.MusicVolume(GetHashCode(), volume);'),
    ('Runtime/Audio/LoopingMusic.cs', '_queued = false;\n            Cue = null;', '{0}.MusicStop(GetHashCode()); {1}'),
)


def copy(clone):
    """本体を写す（変わった所だけ）。最初の 1 回は Library も写す。"""
    first = not os.path.isdir(os.path.join(clone, 'Library'))
    count = 0
    for top in ['Assets', 'Packages', 'ProjectSettings'] + (['Library'] if first else []):
        keep = set()
        for root, _, files in os.walk(os.path.join(PROJECT, top)):
            rel = os.path.relpath(root, PROJECT)
            os.makedirs(os.path.join(clone, rel), exist_ok=True)
            keep.add(rel)
            for name in files:
                a, b = os.path.join(root, name), os.path.join(clone, rel, name)
                keep.add(os.path.join(rel, name))
                if os.path.islink(a):
                    continue
                stat = os.stat(a)
                if os.path.exists(b) and os.stat(b).st_size == stat.st_size and abs(os.stat(b).st_mtime - stat.st_mtime) < 0.001:
                    continue
                shutil.copy2(a, b)
                count += 1
        if top != 'Library':
            for root, _, files in os.walk(os.path.join(clone, top), topdown=False):
                rel = os.path.relpath(root, clone)
                for name in files:
                    if os.path.join(rel, name) not in keep:
                        os.remove(os.path.join(root, name))
                if rel not in keep and not os.listdir(root):
                    os.rmdir(root)
    return count


def write(path, text):
    if not os.path.exists(path) or open(path, encoding='utf-8').read() != text:
        with open(path, 'w', encoding='utf-8') as f:
            f.write(text)


def prepare(clone):
    if os.path.realpath(clone) == os.path.realpath(PROJECT):
        sys.exit('本体のフォルダは使えない（写しのフォルダを渡す）')
    scripts = os.path.join(PROJECT, 'Assets', '_Project', 'Scripts')
    changed = {}
    for root, _, files in os.walk(scripts):
        for name in files:
            if name.endswith('.cs') and os.path.sep + 'Editor' not in root:
                path = os.path.join(root, name)
                text = open(path, encoding='utf-8-sig').read()
                new = text
                for where, old, put in HOOKS:
                    if path.replace(os.path.sep, '/').endswith(where):
                        if old not in new:
                            sys.exit(f'{where} の「{old}」が見つからない（film_ui.py の HOOKS を直す）')
                        new = new.replace(old, put.replace('{0}', CLOCK).replace('{1}', old))
                for pattern, to in SWAPS:
                    new = pattern.sub(to, new)
                if new != text:
                    changed[os.path.relpath(path, PROJECT)] = new
    count = copy_except(clone, changed)
    for rel, text in changed.items():
        write(os.path.join(clone, rel), text)
    write(os.path.join(clone, 'Assets', '_Project', 'Scripts', 'Runtime', 'FilmClock.cs'), open(os.path.join(HERE, 'FilmClock.cs'), encoding='utf-8').read())
    write(os.path.join(clone, 'Assets', '_Project', 'Tests', 'PlayMode', 'FilmUi.cs'), open(os.path.join(HERE, 'FilmUi.cs'), encoding='utf-8').read())
    print(f'写した {count} 個、差し替えた {len(changed)} 個')


def copy_except(clone, changed):
    """差し替えるファイルは写さない（毎回コンパイルし直しにならないように、中身が同じなら触らない）。撮影用に足したファイルも消さない。"""
    saved = {}
    extra = [os.path.join('Assets', '_Project', 'Scripts', 'Runtime', 'FilmClock.cs'), os.path.join('Assets', '_Project', 'Tests', 'PlayMode', 'FilmUi.cs')]
    for rel in list(changed) + extra + [e + '.meta' for e in extra]:
        path = os.path.join(clone, rel)
        if os.path.exists(path):
            stat = os.stat(path)
            saved[rel] = (open(path, 'rb').read(), stat.st_atime, stat.st_mtime)
    count = copy(clone)
    for rel, (data, atime, mtime) in saved.items():
        path = os.path.join(clone, rel)
        with open(path, 'wb') as f:
            f.write(data)
        os.utime(path, (atime, mtime))
    return count


def film(clone, script, out):
    os.makedirs(out, exist_ok=True)
    env = dict(os.environ, AIRERAGE_FILM_SCRIPT=os.path.abspath(script), AIRERAGE_FILM_OUT=os.path.abspath(out))
    log, results = os.path.join(out, 'unity.log'), os.path.join(out, 'results.xml')
    if os.path.exists(results):
        os.remove(results)
    subprocess.run(['xvfb-run', '-a', '-s', '-screen 0 1280x720x24', UNITY, '-batchmode', '-force-glcore', '-projectPath', clone, '-runTests', '-testPlatform', 'PlayMode',
                    '-testFilter', 'Airerage.PlayMode.Tests.FilmUi.Run', '-testResults', os.path.abspath(results), '-logFile', os.path.abspath(log)], env=env, stderr=subprocess.DEVNULL)
    text = open(log, encoding='utf-8', errors='replace').read()
    for line in sorted(set(re.findall(r'^.*error CS\d+.*$', text, re.M)))[:12]:
        print(line)
    if os.path.exists(results):
        import xml.etree.ElementTree as ET
        for case in ET.parse(results).getroot().iter('test-case'):
            print(case.get('name'), case.get('result'), (case.findtext('failure/message') or '')[:800], (case.findtext('failure/stack-trace') or '')[:700])
    else:
        print('結果がない（コンパイルの失敗など。', log, '）')
    for line in re.findall(r'^FILM .*$', text, re.M):
        print(line)


def mix(clone, folder, take, out):
    """撮った場面 take と、記録した音から mp4 を作る。"""
    rate = 48000
    frames = sorted(f for f in os.listdir(os.path.join(folder, take)) if f.endswith('.jpg'))
    every = 2
    script = os.path.join(folder, 'every')
    if os.path.exists(script):
        every = int(open(script).read())
    fps = 60 / every
    total = np.zeros(int((len(frames) / fps + 0.1) * rate), np.float32)
    rows = [line.rstrip('\n').split('\t') for line in open(os.path.join(folder, 'events.tsv'), encoding='utf-8')]
    # 音の時刻は、場面 take の始まりを 0 秒に数え直す（1 つの台本で何場面撮っても、それぞれに音が付く）。
    start = next((float(row[1]) for row in reversed(rows) if row[0] == 'take' and row[2] == take), 0.0)
    for row in rows:
        for column in {'sound': (1, 5), 'music': (1, 5, 6)}.get(row[0], (1,)):
            row[column] = str(float(row[column]) - start)
    songs = {}
    for root, _, files in os.walk(os.path.join(clone, 'Assets')):
        for name in files:
            if name.endswith(('.ogg', '.wav')):
                songs[os.path.splitext(name)[0]] = os.path.join(root, name)

    def put(samples, at, gain):
        a = int(round(at * rate))
        s, e = max(0, a), min(len(total), a + len(samples))
        if e > s:
            total[s:e] += samples[s - a:e - a] * (gain if np.isscalar(gain) else gain[s:e])

    cancelled = [float(row[1]) for row in rows if row[0] == 'cancel']
    for row in rows:
        # 予約した音のうち、鳴る前に取り消されたものは混ぜない。
        if row[0] == 'sound' and any(float(row[5]) <= at < float(row[1]) for at in cancelled):
            continue
        if row[0] == 'sound':
            raw = open(os.path.join(folder, 'sounds', row[2] + '.f32'), 'rb').read()
            clip, own = np.frombuffer(raw[4:], np.float32), int(np.frombuffer(raw[:4], np.int32)[0])
            step = own * float(row[4]) / rate
            at = np.arange(int(len(clip) / step)) * step
            put(np.interp(at, np.arange(len(clip)), clip).astype(np.float32), float(row[1]), float(row[3]))
    volumes, parts = {}, []
    for row in rows:
        if row[0] == 'volume':
            volumes.setdefault(row[2], []).append((float(row[1]), float(row[3])))
        elif row[0] == 'stop':
            for part in parts:
                if part['host'] == row[2]:
                    part['end'] = min(part['end'], float(row[1]))
        elif row[0] == 'music':
            for part in parts:
                if part['host'] == row[2] and part['source'] == row[3]:
                    part['end'] = min(part['end'], float(row[1]))
                elif part['host'] == row[2] and part['end'] > float(row[5]):
                    part['end'] = float(row[5])
            parts.append(dict(host=row[2], source=row[3], clip=row[4], at=float(row[5]), end=float(row[6]), start=int(row[7]), speed=float(row[8])))
    for part in parts:
        if part['end'] <= max(0, part['at']) or part['at'] > len(total) / rate:
            continue
        own = int(subprocess.run(['ffprobe', '-v', 'error', '-select_streams', 'a:0', '-show_entries', 'stream=sample_rate', '-of', 'csv=p=0', songs[part['clip']]], capture_output=True, text=True).stdout)
        need = (min(part['end'], len(total) / rate) - part['at']) * part['speed']
        raw = subprocess.run(['ffmpeg', '-v', 'error', '-ss', f"{part['start'] / own:.6f}", '-i', songs[part['clip']], '-t', f'{need:.4f}', '-ac', '1', '-ar', str(int(rate / part['speed'])), '-f', 'f32le', '-'], capture_output=True).stdout
        marks = sorted(volumes.get(part['host'], [(0, 1)]))
        gain = np.interp(np.arange(len(total)) / rate, [m[0] for m in marks], [m[1] for m in marks]).astype(np.float32)
        put(np.frombuffer(raw, np.float32), part['at'], gain)
    total = np.tanh(total * 1.0)
    wave = os.path.join(folder, take + '.f32')
    total.astype('<f4').tofile(wave)
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', f'{fps}', '-i', os.path.join(folder, take, '%05d.jpg'), '-f', 'f32le', '-ar', str(rate), '-ac', '1', '-i', wave,
                    '-c:v', 'libx264', '-preset', 'medium', '-crf', '17', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-b:a', '192k', '-shortest', '-movflags', '+faststart', out], check=True)
    os.remove(wave)
    print(out, f'{len(frames)} コマ / {len(frames) / fps:.2f} 秒 / {fps:g} コマ毎秒')


def main():
    parser = argparse.ArgumentParser(description='ゲームの画面の動きを撮る')
    commands = parser.add_subparsers(dest='command', required=True)
    p = commands.add_parser('prepare')
    p.add_argument('clone')
    p = commands.add_parser('film')
    p.add_argument('clone')
    p.add_argument('script')
    p.add_argument('out')
    p = commands.add_parser('mix')
    p.add_argument('clone')
    p.add_argument('folder')
    p.add_argument('take')
    p.add_argument('out')
    args = parser.parse_args()
    if args.command == 'prepare':
        prepare(os.path.abspath(args.clone))
    elif args.command == 'film':
        lines = [line.split('#')[0].split() for line in open(args.script, encoding='utf-8')]
        os.makedirs(args.out, exist_ok=True)
        with open(os.path.join(args.out, 'every'), 'w') as f:
            f.write(next((line[1] for line in lines if line and line[0] == 'every'), '2'))
        film(os.path.abspath(args.clone), args.script, args.out)
    else:
        mix(os.path.abspath(args.clone), args.folder, args.take, args.out)


if __name__ == '__main__':
    main()
