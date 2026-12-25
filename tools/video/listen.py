"""音を「読む」道具（docs/29_motion_reference.md 1.4）。曲の拍・太鼓・音の高さ・区切りを数字と絵にし、動画の絵が音のどこに合っているか（音ハメ）を測る。

    python3 -I tools/video/listen.py beats 音か動画 [出力.png]                    速さ（BPM）・1 拍目・小節の頭・区切り・音の大きさ
    python3 -I tools/video/listen.py map   音か動画 出力.png --from 0 --to 12     波形・太鼓・音の高さを、拍の目盛りの上に並べる
    python3 -I tools/video/listen.py sync  動画 出力.png [--from --to]            場面の切り替わり・光・動きの始まりと着地が、どの音から何コマずれているか
    python3 -I tools/video/listen.py grid  音か動画                               拍の時刻を JSON で出す（ゲームの曲の拍のデータを作る）

--bpm で速さを、--first で 1 拍目を決め打ちできる（自動の答えが倍・半分のとき）。--audio で、動画と別の音のファイルを使う。
ffmpeg と、numpy・scipy・Pillow・OpenCV（opencv-python-headless）が要る。分かるのは「いつ・どの高さで・どれくらい強く」鳴ったか。
音色の良し悪しや、曲の気持ちは分からない。
"""
import argparse
import json
import os
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage, signal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import watch  # noqa: E402  同じフォルダの道具
from watch import AMBER, CYAN, GREY, INK, LIME, PINK, WHITE, font  # noqa: E402

RATE = 44100
HOP = 256
WINDOW = 1024
# 太鼓の帯。(名前, 帯, 色)。低い音・中くらいの音・高い音で、キック・スネア・ハイハットをおおよそ分ける。
DRUMS = (('低', (35, 130), PINK), ('中', (180, 2500), AMBER), ('高', (6500, 15000), CYAN))
NAMES = ('C', 'C#', 'D', 'D#', 'E', 'F', 'F#', 'G', 'G#', 'A', 'A#', 'B')


def load(path, start=0.0, end=None):
    command = ['ffmpeg', '-v', 'error', '-ss', f'{start:.4f}', '-i', path] + (['-t', f'{end - start:.4f}'] if end else [])
    raw = subprocess.run(command + ['-vn', '-ac', '1', '-ar', str(RATE), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
    wave = np.frombuffer(raw, np.float32).copy()
    if len(wave) < RATE // 2:
        sys.exit('音が入っていない（--audio で音のファイルを渡す）')
    return wave


def spectrum(wave, window=WINDOW, hop=HOP):
    """縦が周波数、横が時刻の大きさ。k 番目の列は時刻 k * hop / RATE を真ん中に見る。"""
    padded = np.pad(wave, window // 2)
    _, _, z = signal.stft(padded, RATE, 'hann', window, window - hop, boundary=None, padded=False)
    return np.abs(z).astype(np.float32)


def percussive(mag):
    """太鼓の成分（時刻の向きに鋭い）だけを残す。中央値の比べ合い（HPSS）。"""
    steady = ndimage.median_filter(mag, (1, 31))
    sudden = ndimage.median_filter(mag, (17, 1))
    return mag * (sudden ** 2 / (sudden ** 2 + steady ** 2 + 1e-12))


def novelty(mag, low, high):
    """帯の中で、音が急に大きくなった量。"""
    bins = np.fft.rfftfreq(WINDOW, 1 / RATE)
    part = np.log1p(200 * mag[(bins >= low) & (bins < high)])
    rise = np.maximum(0, part[:, 2:] - part[:, :-2])
    flux = np.concatenate([[0, 0], rise.mean(0)])
    flux = np.maximum(0, flux - ndimage.uniform_filter1d(flux, 87))
    return flux / max(1e-9, np.percentile(flux, 99.5))


def onsets(wave, band, flux, floor=0.18):
    """音の立ち上がりの時刻と強さ。だいたいの場所を絵の列で見つけ、帯だけを通した波の包絡で 1 ms ほどまで詰める。"""
    peaks, _ = signal.find_peaks(flux, height=floor, distance=int(0.05 * RATE / HOP))
    sos = signal.butter(2, [band[0], min(band[1], RATE / 2 * 0.95)], 'bandpass', fs=RATE, output='sos')
    envelope = np.abs(signal.sosfilt(sos, wave))
    smooth = max(1, int(RATE * (0.004 if band[0] < 100 else 0.0015)))
    envelope = ndimage.maximum_filter1d(envelope, smooth * 2 + 1, origin=smooth)
    out = []
    for p in peaks:
        a, b = int(max(0, p * HOP - 0.035 * RATE)), int(min(len(wave), p * HOP + 0.045 * RATE))
        piece = envelope[a:b]
        if len(piece) < 32:
            continue
        top = int(np.argmax(piece))
        base = piece[:top + 1].min()
        under = np.nonzero(piece[:top + 1] < base + 0.2 * (piece[top] - base))[0]
        out.append(((a + (under[-1] if len(under) else top)) / RATE, float(flux[p])))
    return out


def tempo(flux, forced=None):
    """速さと 1 拍目。候補の速さごとに、同じ間の目盛りをずらして、立ち上がりがいちばんよく乗る所を探す。"""
    step = HOP / RATE
    if forced:
        rough = [60 / forced]
    else:
        centred = flux - flux.mean()
        size = 1 << int(np.ceil(np.log2(2 * len(centred))))
        power = np.abs(np.fft.rfft(centred, size)) ** 2
        same = np.fft.irfft(power)[:int(2.2 / step)]
        lag = np.arange(len(same)) * step
        weight = np.exp(-0.5 * (np.log2(np.maximum(lag, 1e-3) / 0.46) / 0.7) ** 2)
        peaks, _ = signal.find_peaks(same * weight, distance=5)
        peaks = peaks[(lag[peaks] > 0.27) & (lag[peaks] < 1.0)]
        rough = [lag[p] for p in peaks[np.argsort(-(same * weight)[peaks])][:5]]
    if not rough:
        sys.exit('拍が見つからない（--bpm で速さを渡す）')
    blurred = ndimage.gaussian_filter1d(flux, 1.2)
    seconds = len(flux) * step
    best = None
    for guess in rough:
        span = 0.0 if forced else 0.02
        fine = guess * step * 0.5 / seconds + 1e-7
        periods = np.arange(guess * (1 - span), guess * (1 + span) + fine, max(fine, guess * 2e-5)) if span else np.array([guess])
        for period in periods:
            count = int(seconds / period)
            phases = np.arange(0, period, step)
            at = (phases[:, None] + np.arange(count)[None] * period) / step
            score = blurred[np.minimum(at.astype(int), len(flux) - 1)].mean(1)
            k = int(np.argmax(score))
            prior = np.exp(-0.5 * (np.log2(period / 0.46) / 0.9) ** 2)
            value = float(score[k] / (score.mean() + 1e-9)) * prior
            if best is None or value > best[0]:
                best = (value, period, float(phases[k]))
    return best[1], best[2]


def settle(times, weights, period, first):
    """立ち上がりの時刻そのものに、目盛りを最小二乗で合わせ直す（列の幅より細かく）。"""
    for reach in (0.18, 0.10, 0.06):
        number = np.round((times - first) / period)
        off = times - first - number * period
        near = np.abs(off) < reach * period
        if near.sum() < 6:
            break
        middle = np.median(off[near])
        near &= np.abs(off - middle) < 0.03
        design = np.stack([np.ones(near.sum()), number[near]], 1)
        weight = np.sqrt(weights[near])
        answer, *_ = np.linalg.lstsq(design * weight[:, None], times[near] * weight, rcond=None)
        first, period = float(answer[0]), float(answer[1])
    return period, first % period


def chroma(wave):
    """12 の音の高さの強さ。長い窓で細かく見る。"""
    window, hop = 8192, 2048
    mag = spectrum(wave, window, hop)
    bins = np.fft.rfftfreq(window, 1 / RATE)
    use = (bins > 110) & (bins < 2200)
    pitch = 69 + 12 * np.log2(bins[use] / 440)
    near = np.exp(-0.5 * ((pitch - np.round(pitch)) / 0.22) ** 2)
    out = np.zeros((12, mag.shape[1]), np.float32)
    np.add.at(out, np.round(pitch).astype(int) % 12, np.log1p(50 * mag[use]) * near[:, None])
    return out / np.maximum(1e-6, out.max(0)), hop / RATE


def melody(wave):
    """いちばん目立つ高さ（倍音を足し合わせて選ぶ）。(時刻, 半音の番号, はっきり度)。"""
    window, hop = 4096, 1024
    mag = np.log1p(100 * spectrum(wave, window, hop))
    bins = np.fft.rfftfreq(window, 1 / RATE)
    notes = np.arange(52, 92, 0.5)
    total = np.zeros((len(notes), mag.shape[1]), np.float32)
    for k, weight in enumerate((1.0, 0.8, 0.6, 0.45), 1):
        where = 440 * 2 ** ((notes - 69) / 12) * k / bins[1]
        low = np.minimum(where.astype(int), len(bins) - 2)
        part = (where - low)[:, None]
        total += weight * (mag[low] * (1 - part) + mag[low + 1] * part)
    best = total.argmax(0)
    clear = (total.max(0) - np.median(total, 0)) / np.maximum(1e-6, total.max(0))
    return np.arange(mag.shape[1]) * hop / RATE, notes[best], clear


def level(wave, step=0.1):
    size = int(step * RATE)
    count = len(wave) // size
    power = (wave[:count * size].reshape(count, size) ** 2).mean(1)
    return 10 * np.log10(ndimage.uniform_filter1d(power, 4) + 1e-9), step


class Song:
    """1 曲ぶんの読み取り。"""

    def __init__(self, wave, bpm=None, first=None):
        self.wave, self.seconds = wave, len(wave) / RATE
        mag = percussive(spectrum(wave))
        self.flux = {name: novelty(mag, *band) for name, band, _ in DRUMS}
        self.hits = {name: onsets(wave, band, self.flux[name]) for name, band, _ in DRUMS}
        mixed = self.flux['低'] + self.flux['中'] + 0.5 * self.flux['高']
        self.period, self.first = tempo(mixed, bpm)
        every = np.array([(t, s) for name in ('低', '中') for t, s in self.hits[name]])
        if len(every) >= 8:
            period, start = settle(every[:, 0], every[:, 1], self.period, self.first)
            if abs(period / self.period - 1) < 0.004:
                self.period, self.first = (60 / bpm if bpm else period), start
        if first is not None:
            self.first = first % self.period
        self.drift = self._drift(every)
        self.fit = self._fit(every)
        self.bar, self.sure = self._bar() if first is None else (int(round((first - self.first) / self.period)) % 4, 1.0)

    @property
    def bpm(self):
        return 60 / self.period

    def _drift(self, every):
        """曲の途中の速さの揺れ。8 拍ごとに、強い立ち上がりが目盛りからどれだけずれるかを見て、拍の時刻を直す（ずれの一覧を ms で返す）。"""
        even = np.arange(self.first, self.seconds, self.period)
        self.beats, marks, shift = even, [], []
        strong = every[every[:, 1] > 0.35][:, 0] if len(every) else np.zeros(0)
        for a in np.arange(0, self.seconds, 8 * self.period):
            near = strong[(strong >= a - 4 * self.period) & (strong < a + 12 * self.period)]
            off = self.off(near, 2) if len(near) else np.zeros(0)
            off = off[np.abs(off) < min(0.075, self.period / 6)]
            if len(off) >= 8:
                marks.append(a + 4 * self.period)
                shift.append(float(np.median(off)))
        if len(marks) >= 3:
            shift = np.array(shift)
            self.beats = even + np.interp(even, marks, ndimage.median_filter(shift, 3, mode='nearest'))
            return shift * 1000
        return np.zeros(1)

    def _fit(self, every):
        """強い立ち上がりのうち、16 分の目盛りから 20 ms 以内にある割合と、ずれの中央値（ms）。"""
        if not len(every):
            return 0.0, 0.0
        strong = every[every[:, 1] > 0.4]
        off = self.off(strong[:, 0], 4)
        return float((np.abs(off) < 0.02).mean()), float(np.median(off) * 1000)

    def off(self, times, split=1):
        rest = self.beat(times) * split
        return (rest - np.round(rest)) * self.period / split

    def beat(self, times):
        """時刻が、最初の拍から数えて何拍目か（揺れを含む）。"""
        times, count = np.asarray(times, float), len(self.beats)
        inside = np.interp(times, self.beats, np.arange(count))
        return np.where(times < self.beats[0], (times - self.beats[0]) / self.period, np.where(times > self.beats[-1], count - 1 + (times - self.beats[-1]) / self.period, inside))

    def _strength(self, name, at, reach=0.04):
        hits = self.hits[name]
        return max((s for t, s in hits if abs(t - at) < reach), default=0.0)

    def _bar(self):
        """4 拍子として、どの拍が小節の頭か。頭は低い音が強く、和音が変わり、2 拍目と 4 拍目に中くらいの音（スネア）が来る。"""
        tone, step = chroma(self.wave)
        score = np.zeros(4)
        for i, at in enumerate(self.beats[1:-1], 1):
            a, b, c = (int(max(0, t) / step) for t in (at - self.period, at, at + self.period))
            before, after = tone[:, a:max(a + 1, b)].mean(1), tone[:, b:max(b + 1, c)].mean(1)
            change = 1 - float(before @ after / (np.linalg.norm(before) * np.linalg.norm(after) + 1e-9))
            score[i % 4] += 1.2 * self._strength('低', at) + 6 * change
            snare = self._strength('中', at)
            score[(i - 1) % 4] += 0.6 * snare
            score[(i - 3) % 4] += 0.6 * snare
        order = np.argsort(-score)
        return int(order[0]), float(score[order[0]] / max(1e-9, score[order[1]]))

    def sections(self):
        """小節ごとの音の様子が大きく変わる所で区切る。[(始まり, 終わり, 大きさ dB, 太鼓の量)]"""
        starts = self.beats[self.bar::4]
        if len(starts) < 6:
            return [(0.0, self.seconds, float(level(self.wave)[0].mean()), 0.0)]
        mag = np.log1p(100 * spectrum(self.wave, 2048, 1024))
        edges = np.unique(np.geomspace(2, mag.shape[0] - 1, 25).astype(int))
        bands = np.stack([mag[a:b].mean(0) for a, b in zip(edges, edges[1:])])
        step = 1024 / RATE
        bars = np.stack([bands[:, int(t / step):max(int(t / step) + 1, int((t + self.period * 4) / step))].mean(1) for t in starts])
        bars = (bars - bars.mean(0)) / (bars.std(0) + 1e-6)
        alike = -((bars[:, None] - bars[None]) ** 2).mean(2)
        reach, change = 4, np.zeros(len(bars))
        for i in range(2, len(bars) - 1):
            a, b = max(0, i - reach), min(len(bars), i + reach)
            change[i] = alike[a:i, a:i].mean() + alike[i:b, i:b].mean() - 2 * alike[a:i, i:b].mean()
        peaks, _ = signal.find_peaks(change, height=np.mean(change) + 0.4 * np.std(change), distance=3)
        marks = [0.0] + [float(starts[p]) for p in peaks] + [self.seconds]
        loud, unit = level(self.wave)
        out = []
        for a, b in zip(marks, marks[1:]):
            hits = sum(1 for name in ('低', '中') for t, s in self.hits[name] if a <= t < b and s > 0.3)
            out.append((a, b, float(loud[int(a / unit):max(int(a / unit) + 1, int(b / unit))].mean()), hits / max(1e-6, (b - a) / self.period)))
        return out

    def where(self, at):
        """時刻を「小節.拍」で言う（1 から数える。1 拍目より前は 0 小節）。"""
        beat = float(self.beat(at)) - self.bar
        return f'{int(np.floor(beat / 4)) + 1}.{beat % 4 + 1:.2f}'


def describe(song):
    print(f'速さ {song.bpm:.3f} BPM（1 拍 {song.period * 1000:.2f} ms）、最初の拍 {song.first:.4f} 秒、小節の頭 {song.beats[song.bar]:.4f} 秒（確かさ {song.sure:.2f}）')
    print(f'拍の目盛りへの乗り方: 強い音の {song.fit[0] * 100:.0f}% が 16 分の目盛りから 20 ms 以内、ずれの中央値 {song.fit[1]:+.1f} ms')
    print(f'速さの揺れ: {song.drift.min():+.0f}〜{song.drift.max():+.0f} ms' + ('（揺れが大きい。拍の時刻の一覧で合わせる）' if np.ptp(song.drift) > 25 else '（同じ間の目盛りで合わせられる）'))
    print('太鼓: ' + '、'.join(f'{name} {len(song.hits[name])} 回' for name, _, _ in DRUMS))
    print('区切り（小節の頭で切った場所）:')
    for a, b, loud, busy in song.sections():
        print(f'  {a:7.2f} → {b:7.2f} 秒  {round((b - a) / song.period / 4):3d} 小節  大きさ {loud:6.1f} dB  太鼓 {busy:.1f} 回/拍')


def ruler(draw, song, a, b, left, width, top, bottom, label):
    for i, at in enumerate(song.beats):
        if a <= at <= b:
            x, head = left + width * (at - a) / (b - a), (i - song.bar) % 4 == 0
            draw.line((x, top, x, bottom), fill=(92, 104, 130) if head else (44, 52, 70), width=2 if head else 1)
            if head and label:
                draw.text((x + 3, bottom + 2), song.where(at).split('.')[0], font=font(15), fill=GREY)


def chart(song, out, a, b):
    left, width, image = 70, 1720, Image.new('RGB', (1810, 720), INK)
    draw = ImageDraw.Draw(image)
    ruler(draw, song, a, b, left, width, 10, 690, True)
    piece = song.wave[int(a * RATE):int(b * RATE)]
    size = max(1, len(piece) // width)
    tall = np.abs(piece[:size * (len(piece) // size)].reshape(-1, size)).max(1)
    for i, v in enumerate(tall / max(1e-6, tall.max())):
        draw.line((left + i, 70 - 55 * v, left + i, 70 + 55 * v), fill=(110, 124, 152))
    draw.text((8, 58), '波形', font=font(18), fill=WHITE)
    for k, (name, _, color) in enumerate(DRUMS):
        base = 200 + k * 62
        draw.text((8, base - 30), name, font=font(18), fill=color)
        for t, s in song.hits[name]:
            if a <= t <= b:
                x = left + width * (t - a) / (b - a)
                draw.line((x, base, x, base - 52 * min(1, s)), fill=color, width=3)
    times, notes, clear = melody(piece)
    draw.text((8, 470), '高さ', font=font(18), fill=LIME)
    for t, n, c in zip(times, notes, clear):
        if c > 0.34:
            x, y = left + width * t / (b - a), 670 - (n - 52) / 40 * 300
            draw.rectangle((x - 1, y - 2, x + 3, y + 2), fill=tuple(int(v * min(1, 0.3 + c)) for v in LIME))
    for n in range(52, 92, 12):
        draw.text((36, 660 - (n - 52) / 40 * 300), NAMES[n % 12] + str(n // 12 - 1), font=font(12), fill=GREY)
    image.save(out)
    print(out)


def events(path, meta, start, end):
    """絵の出来事: 切り替わり・光（急に明るい）・動きの始まり・着地（速い動きが止まる）。時刻は、そのコマが画面に出る時刻。"""
    change, light, cuts = watch.measure(path, meta)
    fps, out = meta['fps'], []
    out += [('切替', c / fps, 1.0) for c in cuts[1:]]
    taken = set(cuts)
    for i in range(2, len(light) - 2):
        if light[i] - light[i - 1] > 0.09 and light[i] >= light[i + 1] - 0.01 and not taken & {i - 1, i, i + 1}:
            out.append(('光', i / fps, float(light[i] - light[i - 1])))
    calm = change.copy()
    for c in cuts[1:]:
        calm[c] = min(calm[c - 1], calm[min(len(calm) - 1, c + 1)])
    top = max(1e-4, np.percentile(calm, 98))
    smooth = ndimage.gaussian_filter1d(calm / top, 0.8)
    peaks, _ = signal.find_peaks(smooth, height=0.22, distance=max(2, int(fps * 0.12)), prominence=0.15)
    for p in peaks:
        rise = p
        while rise > 0 and smooth[rise - 1] < smooth[rise] and smooth[rise] > 0.18 * smooth[p]:
            rise -= 1
        fall = p
        while fall < len(smooth) - 1 and smooth[fall + 1] < smooth[fall] and smooth[fall] > 0.25 * smooth[p]:
            fall += 1
        out.append(('始動', rise / fps, float(smooth[p])))
        out.append(('頂点', p / fps, float(smooth[p])))
        out.append(('着地', fall / fps, float(smooth[p])))
    return sorted((e for e in out if start <= e[1] <= (end or 1e9)), key=lambda e: e[1]), change


def sync(path, out, args):
    meta = watch.probe(path)
    song = Song(load(args.audio or path), args.bpm, args.first)
    describe(song)
    found, change = events(path, meta, args.start, args.end)
    frame = 1 / meta['fps']
    every = np.array(sorted((t, k) for k, (name, _, _) in enumerate(DRUMS) for t, s in song.hits[name] if s > 0.3))
    print(f'\n{"出来事":<6}{"数":>4}  {"拍から（中央値・±1 コマの割合・偶然なら）":<38}{"8 分から":<22}{"いちばん近い太鼓から（偶然なら）"}')
    anywhere = np.random.default_rng(1).uniform(args.start, min(args.end or 1e9, song.seconds, len(change) / meta['fps']), 2000)
    chance = float((np.abs(every[:, 0][None] - anywhere[:, None]).min(1) < 1.5 * frame).mean()) if len(every) else 0.0
    for kind in ('切替', '光', '始動', '頂点', '着地'):
        times = np.array([t for k, t, _ in found if k == kind])
        if len(times) < 2:
            continue
        words = []
        for split in (1, 2):
            off = song.off(times, split)
            luck = min(1.0, 3 * frame / (song.period / split))
            words.append(f'{np.median(off) / frame:+5.1f} コマ {(np.abs(off) < 1.5 * frame).mean() * 100:3.0f}%（{luck * 100:.0f}%）')
        near = np.array([every[np.argmin(np.abs(every[:, 0] - t))] for t in times]) if len(every) else np.zeros((len(times), 2))
        off = times - near[:, 0]
        close = np.abs(off) < 1.5 * frame
        which = '・'.join(f'{DRUMS[k][0]}{int(((near[:, 1] == k) & close).sum())}' for k in range(3))
        print(f'{kind:<6}{len(times):>4}  {words[0]:<38}{words[1]:<22}{np.median(off) / frame:+5.1f} コマ {close.mean() * 100:3.0f}%（{chance * 100:.0f}%）  {which}')
    if args.list:
        for kind, t, size in found:
            k = int(np.argmin(np.abs(every[:, 0] - t))) if len(every) else 0
            print(f'  {t:7.3f} 秒  {song.where(t):>8}  {kind}  強さ {size:.2f}  拍から {song.off([t])[0] / frame:+5.1f} コマ  太鼓（{DRUMS[int(every[k, 1])][0]}）から {(t - every[k, 0]) / frame:+5.1f} コマ')
    a, b = args.start, min(args.end or 1e9, song.seconds, len(change) / meta['fps'])
    rows = max(1, int(np.ceil((b - a) / 12)))
    rows = min(rows, 6)
    left, width, tall = 70, 1720, 170
    image = Image.new('RGB', (1810, rows * tall + 20), INK)
    draw = ImageDraw.Draw(image)
    tint = {'切替': WHITE, '光': AMBER, '着地': LIME}
    for r in range(rows):
        s, e, y = a + (b - a) * r / rows, a + (b - a) * (r + 1) / rows, 10 + r * tall
        ruler(draw, song, s, e, left, width, y, y + 138, True)
        for k, (name, _, color) in enumerate(DRUMS):
            for t, power in song.hits[name]:
                if s <= t <= e:
                    x = left + width * (t - s) / (e - s)
                    draw.line((x, y + 30 + k * 14, x, y + 30 + k * 14 - 12 * min(1, power)), fill=color, width=2)
        top = max(1e-4, np.percentile(change, 98))
        line = [(left + width * (i / meta['fps'] - s) / (e - s), y + 136 - 60 * min(1.2, change[i] / top)) for i in range(int(s * meta['fps']), min(len(change), int(e * meta['fps']) + 1))]
        if len(line) > 1:
            draw.line(line, fill=(120, 134, 160), width=2)
        for kind, t, _ in found:
            if kind in tint and s <= t <= e:
                x = left + width * (t - s) / (e - s)
                good = abs(song.off([t], 2)[0]) < 1.5 * frame
                draw.line((x, y + 66, x, y + 78), fill=tint[kind], width=4)
                if good:
                    draw.ellipse((x - 4, y + 54, x + 4, y + 62), fill=tint[kind])
        draw.text((6, y + 10), f'{s:.1f}s', font=font(15), fill=GREY)
    image.save(out)
    print(f'{out}  上から 低・中・高の太鼓、白＝切り替わり・黄＝光・緑＝着地（丸は 8 分の目盛りから 1 コマ以内）、下の線＝動きの大きさ')


def main():
    parser = argparse.ArgumentParser(description='音を読む道具')
    parser.add_argument('command', choices=('beats', 'map', 'sync', 'grid'))
    parser.add_argument('path')
    parser.add_argument('out', nargs='?')
    parser.add_argument('--from', dest='start', type=float, default=0.0)
    parser.add_argument('--to', dest='end', type=float)
    parser.add_argument('--bpm', type=float)
    parser.add_argument('--first', type=float, help='小節の頭にしたい拍の時刻（秒）')
    parser.add_argument('--audio', help='動画と別の音のファイル')
    parser.add_argument('--list', action='store_true', help='出来事を 1 つずつ書く')
    args = parser.parse_args()
    if args.command == 'sync':
        return sync(args.path, args.out or sys.exit('出力の絵の名前が要る'), args)
    song = Song(load(args.path), args.bpm, args.first)
    if args.command == 'grid':
        print(json.dumps({'bpm': round(song.bpm, 4), 'firstBar': round(float(song.beats[song.bar]), 4), 'fit': round(song.fit[0], 3), 'drift': [round(float(v), 1) for v in (song.drift.min(), song.drift.max())],
                          'beats': [round(float(t), 4) for t in song.beats[song.bar::4]], 'barSure': round(song.sure, 2),
                          'sections': [[round(a, 3), round(loud, 1), round(busy, 2)] for a, _, loud, busy in song.sections()]}, ensure_ascii=False))
        return None
    describe(song)
    if args.out:
        chart(song, args.out, args.start, min(args.end or args.start + 12, song.seconds))
    return None


if __name__ == '__main__':
    main()
