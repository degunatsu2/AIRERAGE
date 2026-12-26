"""図形で描く演出（ShapeBrush）の見本を、Unity なしで数秒で動画にする道具（docs/29 1.4）。

    python3 -I tools/video/shape_lab/shape_lab.py 場面 出力.mp4 [--from 0 --to 5] [--size 960x540] [--fps 60] [--audio 曲.ogg --audio-from 秒] [--extra 音.wav@秒 …]

ゲームの中の描く処理（Runtime/UI/Shapes）をそのまま呼ぶので、ここで見えた絵が、そのままゲームに出る（後ろの 3D の画面は平らな色）。
場面は Scenes.cs に並べてある。動画は watch.py（絵の動き）と listen.py sync（音との合い方）でそのまま測れる。.NET 8 の SDK と ffmpeg が要る。
"""
import argparse
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.join(HERE, '..', '..', '..', 'Assets', '_Project', 'Resources')


def main():
    parser = argparse.ArgumentParser(description='図形の演出の見本を撮る')
    parser.add_argument('scene')
    parser.add_argument('out', help='出力の動画（time と書くと、動画を作らずに、描く計算の重さだけを測る）')
    parser.add_argument('--from', dest='start', type=float, default=0.0)
    parser.add_argument('--to', dest='end', type=float, default=3.0)
    parser.add_argument('--size', default='960x540')
    parser.add_argument('--fps', type=float, default=60)
    parser.add_argument('--beat', type=float, default=1.0, help='場面の時刻の 1 が何秒か（拍で描く場面は 1 拍の秒数。--from と --to も拍になる）')
    parser.add_argument('--audio')
    parser.add_argument('--audio-from', type=float, help='動画の始まりが、曲の何秒目か（なければ --from と同じ）')
    parser.add_argument('--audio-gain', type=float, default=1.0)
    parser.add_argument('--extra', nargs='*', default=[], help='重ねる音（ファイル@動画の始まりからの秒[@大きさ]）')
    parser.add_argument('--work', default=os.environ.get('SHAPE_LAB_WORK', '/tmp/shape_lab'))
    args = parser.parse_args()
    width, height = (int(v) for v in args.size.split('x'))
    os.makedirs(args.work, exist_ok=True)
    build = subprocess.run(['dotnet', 'build', os.path.join(HERE, 'shape_lab.csproj'), '-c', 'Release', '-v', 'q', '--nologo', '-o', os.path.join(args.work, 'bin'),
                            f'-p:BaseIntermediateOutputPath={os.path.join(args.work, "obj")}/'], capture_output=True, text=True)
    if build.returncode != 0:
        print('\n'.join(sorted({line for line in build.stdout.split('\n') if 'error' in line})[:20]))
        sys.exit(1)
    raw = args.out if args.out == 'time' else os.path.join(args.work, f'{os.path.basename(args.out)}.rgb')
    drawn = subprocess.run(['dotnet', os.path.join(args.work, 'bin', 'shape_lab.dll'), args.scene, str(args.start), str(args.end), str(args.fps * args.beat), str(width), str(height), FONTS, raw],
                           capture_output=True, text=True)
    if drawn.returncode != 0:
        print('\n'.join(f'error: {line}' for line in drawn.stderr.strip().split('\n')[:8]))
        sys.exit(1)
    print(drawn.stdout.strip())
    if args.out == 'time':
        return
    command = ['ffmpeg', '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{width}x{height}', '-r', str(args.fps), '-i', raw]
    seconds, filters, mixed = (args.end - args.start) * args.beat, [], []
    if args.audio:
        at = args.start if args.audio_from is None else args.audio_from
        command += ['-ss', str(max(0.0, at)), '-t', str(seconds), '-i', args.audio]
        filters.append(f'[1:a]adelay={int(max(0.0, -at) * 1000)}:all=1,volume={args.audio_gain}[a1]')
        mixed.append('[a1]')
    for item in args.extra:
        parts = item.split('@')
        command += ['-i', parts[0]]
        n = len(mixed) + 1
        filters.append(f'[{n}:a]adelay={int(float(parts[1]) * 1000)}:all=1,volume={parts[2] if len(parts) > 2 else 1}[a{n}]')
        mixed.append(f'[a{n}]')
    if mixed:
        filters.append(f'{"".join(mixed)}amix=inputs={len(mixed)}:normalize=0:duration=longest,atrim=0:{seconds}[mix]')
        command += ['-filter_complex', ';'.join(filters), '-map', '0:v', '-map', '[mix]', '-c:a', 'aac', '-b:a', '192k']
    command += ['-c:v', 'libx264', '-crf', '14', '-preset', 'veryfast', '-pix_fmt', 'yuv420p', '-t', str(seconds), args.out]
    subprocess.run(command, check=True)
    os.remove(raw)
    print(args.out)


if __name__ == '__main__':
    main()
