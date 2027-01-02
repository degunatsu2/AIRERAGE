"""効果音を、録音（CC0）と計算の音の重ね合わせで作る部品（docs/18 4.22）。

作り方の決まり（調べたことは docs/18 4.22）:
- 1 つの音は「低い体・中くらいの質感・高い頭」の 2〜4 枚の重ね。どれも乾いた音のまま重ね、最後に短い部屋の響きを少しだけ足す（芯を残す）。
- 録音はそのまま使わない。切る・高さと速さを変える・帯域を削る・減り方を作り直す・重ねる。
- 音の高さのある部分は C の五音音階（C D E G A）で書く。ゲームが、鳴っている曲の調に合わせてずらす（SoundBank の tuned）。
- 絵の「当たる瞬間」と音の山をそろえる。Mix.add(…, at=秒) は、重ねる音の山（いちばん大きい所）を at 秒に合わせる。
"""

import functools
import os
from typing import Callable, Dict, Iterable, List, Optional, Sequence, Tuple

import numpy as np
import scipy.signal as ss
import soundfile as sf
import soxr

from . import SAMPLE_RATE

SR = SAMPLE_RATE
ROOT = os.environ.get("AIRERAGE_SAMPLES", "/opt/airerage-audio/samples")
VCSL = "vcsl/Idiophones/Struck Idiophones/"
DRUMS = "vcsl/Membranophones/Struck Membranophones/"
STRINGS = "vcsl/Chordophones/Composite Chordophones/"
SONIC = "sonic-pi/etc/samples/"
KENNEY = "kenney-interface-sounds/addons/kenney_interface_sounds/"


def db(value: float) -> float:
    return 10.0 ** (value / 20.0)


def note(name: str) -> float:
    """音の名前（C4 = 261.6 Hz、F#5 など）の高さ（Hz）。"""
    semis = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
    letter, rest = name[0], name[1:]
    shift = 0
    while rest and rest[0] in "#b":
        shift += 1 if rest[0] == "#" else -1
        rest = rest[1:]
    midi = 12 * (int(rest) + 1) + semis[letter] + shift
    return 440.0 * 2.0 ** ((midi - 69) / 12.0)


def seconds_of(a: np.ndarray) -> float:
    return len(a) / SR


def times(seconds: float) -> np.ndarray:
    return np.arange(int(round(seconds * SR))) / SR


def both(x: np.ndarray) -> np.ndarray:
    """モノラルを左右に。"""
    return np.stack([x, x], axis=1).astype(np.float64)


def peak_index(a: np.ndarray, window: float = 0.003) -> int:
    """いちばん大きい所（3 ミリ秒の平均で見る）の位置。"""
    if len(a) == 0:
        return 0
    n = max(1, int(window * SR))
    energy = np.convolve((a ** 2).mean(axis=1), np.ones(n) / n, mode="same")
    return int(np.argmax(energy))


def normal(a: np.ndarray, peak: float = 1.0) -> np.ndarray:
    top = np.abs(a).max() if len(a) else 0.0
    return a if top < 1e-9 else a * (peak / top)


# ---- 録音 ----------------------------------------------------------------------------------------------------------------

@functools.lru_cache(maxsize=256)
def _load(path: str) -> np.ndarray:
    full = path if os.path.isabs(path) else os.path.join(ROOT, path)
    data, rate = sf.read(full, dtype="float64", always_2d=True)
    if data.shape[1] == 1:
        data = np.repeat(data, 2, axis=1)
    data = data[:, :2]
    if rate != SR:
        data = soxr.resample(data, rate, SR)
    data = data - data.mean(axis=0)
    top = np.abs(data).max()
    above = np.nonzero(np.abs(data).max(axis=1) > top * db(-38))[0]
    start = max(0, above[0] - int(0.0008 * SR)) if len(above) else 0
    data = data[start:].copy()
    data[: int(0.0004 * SR)] *= np.linspace(0, 1, int(0.0004 * SR))[:, None]
    return normal(data)


def take(path: str, semi: float = 0.0, seconds: Optional[float] = None, start: float = 0.0) -> np.ndarray:
    """録音 1 つ。頭の無音を切り、大きさを 1 にそろえる。semi は音の高さ（半音。上げると短くなる）。"""
    a = _load(path)
    if start > 0:
        a = a[int(start * SR):]
    if semi:
        a = soxr.resample(a, SR * 2.0 ** (semi / 12.0), SR)
    if seconds is not None:
        a = a[: int(seconds * SR)].copy()
        fade_out(a, min(0.02, seconds * 0.3))
    return a.copy()


def fade_out(a: np.ndarray, seconds: float) -> np.ndarray:
    n = min(len(a), max(1, int(seconds * SR)))
    a[-n:] *= np.cos(np.linspace(0, np.pi / 2, n))[:, None]
    return a


# ---- 減り方・帯域・ひずみ ------------------------------------------------------------------------------------------------

def decay(a: np.ndarray, seconds: float, hold: float = 0.0) -> np.ndarray:
    """hold 秒そのまま鳴らし、そこから seconds 秒で 60 dB 減らす（余韻を短くする）。"""
    t = np.arange(len(a)) / SR
    gain = 10.0 ** (-3.0 * np.maximum(0.0, t - hold) / seconds)
    out = a * gain[:, None]
    end = int((hold + seconds * 1.1) * SR)
    return out[:end]


def swell(a: np.ndarray, power: float = 2.0, release: float = 0.012) -> np.ndarray:
    """だんだん大きくなって、終わりで切れる（吸い込む音）。"""
    n = len(a)
    gain = np.linspace(0, 1, n) ** power
    r = min(n, max(1, int(release * SR)))
    gain[-r:] *= np.cos(np.linspace(0, np.pi / 2, r))
    return a * gain[:, None]


def envelope(a: np.ndarray, points: Sequence[Tuple[float, float]]) -> np.ndarray:
    """(秒, dB) の折れ線で大きさを変える（最初の点より前と最後の点より後は、端の値）。"""
    t = np.arange(len(a)) / SR
    gain = np.interp(t, [p[0] for p in points], [p[1] for p in points])
    return a * (10.0 ** (gain / 20.0))[:, None]


def cut(a: np.ndarray, low: Optional[float] = None, high: Optional[float] = None, order: int = 2) -> np.ndarray:
    """low Hz より下と、high Hz より上を削る。"""
    out = a
    if low:
        out = ss.sosfilt(ss.butter(order, low / (SR / 2), "high", output="sos"), out, axis=0)
    if high and high < SR / 2 * 0.98:
        out = ss.sosfilt(ss.butter(order, high / (SR / 2), "low", output="sos"), out, axis=0)
    return out


def bell(a: np.ndarray, hz: float, gain_db: float, q: float = 1.0) -> np.ndarray:
    """hz のまわりを持ち上げる・削る。"""
    amp = 10.0 ** (gain_db / 40.0)
    w = 2 * np.pi * hz / SR
    alpha = np.sin(w) / (2 * q)
    b = np.array([1 + alpha * amp, -2 * np.cos(w), 1 - alpha * amp])
    d = np.array([1 + alpha / amp, -2 * np.cos(w), 1 - alpha / amp])
    return ss.lfilter(b / d[0], d / d[0], a, axis=0)


def drive(a: np.ndarray, gain_db: float) -> np.ndarray:
    """柔らかくひずませて厚くする（4 倍の細かさで計算して、高い所の濁りを防ぐ）。大きさは変えない。"""
    top = np.abs(a).max() + 1e-9
    up = ss.resample_poly(a / top, 4, 1, axis=0)
    up = np.tanh(up * db(gain_db)) / np.tanh(db(gain_db))
    return ss.resample_poly(up, 1, 4, axis=0)[: len(a)] * top


def punch(a: np.ndarray, attack_db: float = 4.0, sustain_db: float = -4.0, fast: float = 0.002, slow: float = 0.03) -> np.ndarray:
    """頭を立て、余韻を引っ込める（トランジェントの強調）。"""
    level = np.abs(a).max(axis=1)
    quick = _follow(level, fast)
    late = _follow(level, slow)
    rise = np.clip((quick - late) / (quick + 1e-6), 0, 1)
    gain = attack_db * rise + sustain_db * (1 - rise)
    return a * (10.0 ** (gain / 20.0))[:, None]


def _follow(level: np.ndarray, seconds: float) -> np.ndarray:
    k = 1.0 - np.exp(-1.0 / (seconds * SR))
    return ss.lfilter([k], [1, -(1 - k)], level)


def limit(a: np.ndarray, ceiling_db: float = -1.0, release: float = 0.05) -> np.ndarray:
    """山だけを押さえる（先読み 2 ミリ秒）。"""
    top = db(ceiling_db)
    level = np.abs(a).max(axis=1)
    need = np.minimum(1.0, top / np.maximum(level, 1e-9))
    ahead = int(0.002 * SR)
    lowest = np.minimum.reduce([np.concatenate([need[i:], np.ones(i)]) for i in range(0, ahead, 8)])
    k = np.exp(-1.0 / (release * SR))
    gain = np.empty_like(lowest)
    g = 1.0
    for i, want in enumerate(lowest):
        g = want if want < g else 1.0 - (1.0 - g) * k
        if g > want:
            g = want
        gain[i] = g
    smooth = np.ones(ahead // 2) / (ahead // 2)
    gain = np.minimum(gain, np.convolve(np.pad(gain, (ahead // 2, 0), constant_values=gain[0]), smooth, mode="valid")[: len(gain)])
    return a * gain[:, None]


# ---- 高さ・左右の動き ----------------------------------------------------------------------------------------------------

def glide(a: np.ndarray, start_semi: float, end_semi: float, seconds: Optional[float] = None, power: float = 1.0) -> np.ndarray:
    """再生の速さを変えながら鳴らす（start_semi から end_semi へ、seconds 秒かけて。レコードの速さを変えるのと同じ）。"""
    seconds = seconds or seconds_of(a)
    n = int(len(a) * 2.5) + 1
    t = np.arange(n) / SR
    u = np.clip(t / seconds, 0, 1) ** power
    speed = 2.0 ** ((start_semi + (end_semi - start_semi) * u) / 12.0)
    at = np.concatenate([[0.0], np.cumsum(speed)[:-1]])
    keep = at < len(a) - 1
    at = at[keep]
    index = np.arange(len(a))
    return np.stack([np.interp(at, index, a[:, c]) for c in range(2)], axis=1)


def pan(a: np.ndarray, position: float) -> np.ndarray:
    """左右の置き場所（-1 左 〜 1 右。大きさは変わらない）。"""
    angle = (position + 1) * np.pi / 4
    mono = a.mean(axis=1)
    wide = a - mono[:, None]
    return np.stack([mono * np.cos(angle), mono * np.sin(angle)], axis=1) * np.sqrt(2) + wide * (1 - abs(position))


def pan_path(a: np.ndarray, start: float, end: float, power: float = 1.0) -> np.ndarray:
    """左右の置き場所を start から end へ動かす。"""
    u = np.linspace(0, 1, len(a)) ** power
    angle = ((start + (end - start) * u) + 1) * np.pi / 4
    mono = a.mean(axis=1)
    wide = (a - mono[:, None]) * 0.5
    return np.stack([mono * np.cos(angle), mono * np.sin(angle)], axis=1) * np.sqrt(2) + wide


def widen(a: np.ndarray, amount: float) -> np.ndarray:
    """左右の差を amount 倍にする（0 で真ん中だけ）。"""
    mid = a.mean(axis=1, keepdims=True)
    return mid + (a - mid) * amount


# ---- 計算で作る音 --------------------------------------------------------------------------------------------------------

def thump(start_hz: float, end_hz: float, seconds: float, fall: float = 0.035, click: float = 0.0) -> np.ndarray:
    """低い体: 高さが start_hz から end_hz へ fall 秒で落ちる正弦波（ドン）。click を足すと頭が硬くなる。"""
    t = times(seconds * 1.05)
    hz = end_hz + (start_hz - end_hz) * np.exp(-t / fall)
    phase = 2 * np.pi * np.cumsum(hz) / SR
    x = np.sin(phase) * 10.0 ** (-3.0 * t / seconds) * np.minimum(1.0, t / 0.0012)
    if click:
        x += click * np.sin(2 * np.pi * 1800 * t) * np.exp(-t / 0.0016)
    out = both(x)
    return normal(fade_out(out, 0.01))


def modes(partials: Iterable[Tuple[float, float, float]], seconds: float, spread: float = 0.0, seed: int = 1, attack: float = 0.0006) -> np.ndarray:
    """固有の響きの重ね（ガラス・金属・木）: (高さ Hz, 大きさ, 60 dB 減る秒) の並び。spread は左右の高さの差（割合）。"""
    t = times(seconds)
    rng = np.random.default_rng(seed)
    left = np.zeros(len(t))
    right = np.zeros(len(t))
    for hz, amp, fall in partials:
        if hz >= SR * 0.46:
            continue
        env = amp * 10.0 ** (-3.0 * t / fall)
        phase = rng.uniform(0, 2 * np.pi)
        left += env * np.sin(2 * np.pi * hz * (1 - spread) * t + phase)
        right += env * np.sin(2 * np.pi * hz * (1 + spread) * t + phase)
    out = np.stack([left, right], axis=1) * np.minimum(1.0, t / attack)[:, None]
    return normal(fade_out(out, 0.01))


def glass(hz: float, seconds: float = 0.6, bright: float = 1.0) -> np.ndarray:
    """結晶の音: 澄んだ芯に、少しずれた高い響き（ワイングラスと鉄琴の間）。"""
    return modes([
        (hz, 1.0, seconds), (hz * 2.0, 0.28 * bright, seconds * 0.6), (hz * 2.756, 0.32 * bright, seconds * 0.34),
        (hz * 4.07, 0.12 * bright, seconds * 0.22), (hz * 5.404, 0.16 * bright, seconds * 0.15), (hz * 8.93, 0.06 * bright, seconds * 0.07),
    ], seconds, 0.0006, seed=int(hz))


def pluck(hz: float, seconds: float = 0.5, bright: float = 0.6, bend: float = 0.0, bend_seconds: float = 0.05, seed: int = 3) -> np.ndarray:
    """張った線をはじく音（弦の計算）。bend は、はじいた瞬間からの高さの変化（半音。張りが強まる・ゆるむ）。"""
    n = int(seconds * SR)
    rng = np.random.default_rng(seed)
    t = np.arange(n) / SR
    speed = 2.0 ** ((bend * (1 - np.exp(-t / bend_seconds))) / 12.0)
    period = SR / (hz * speed)
    size = int(period.max()) + 4
    line = np.zeros(size)
    burst = rng.uniform(-1, 1, size)
    b, a = ss.butter(1, min(0.95, 0.12 + bright * 0.8))
    line[:] = ss.lfilter(b, a, burst)
    loss = 10.0 ** (-3.0 / (seconds * hz))
    keep = 0.5 + 0.5 * bright
    out = np.empty(n)
    write = 0
    last = 0.0
    for i in range(n):
        read = write - period[i]
        while read < 0:
            read += size
        j = int(read)
        f = read - j
        value = line[j] * (1 - f) + line[(j + 1) % size] * f
        value = keep * value + (1 - keep) * last
        last = value
        out[i] = value
        line[write] = value * loss
        write = (write + 1) % size
    out = both(out * np.minimum(1.0, t / 0.0004))
    return normal(fade_out(out, 0.01))


def air(seconds: float, hz: Callable[[np.ndarray], np.ndarray], loud: Callable[[np.ndarray], np.ndarray], width_oct: float = 1.0,
        seed: int = 0, grain: float = 0.0) -> np.ndarray:
    """風: 帯域の中心 hz(u) と大きさ loud(u)（u は 0〜1 の進み）が動くノイズ。grain を足すと布のようにざらつく。"""
    rng = np.random.default_rng(seed)
    n = int(seconds * SR)
    size = 512
    out = []
    for _ in range(2):
        x = rng.standard_normal(n + size)
        f, t, z = ss.stft(x, SR, nperseg=size, noverlap=size * 3 // 4)
        centers = np.maximum(30.0, hz(np.clip(t / seconds, 0, 1)))
        logf = np.log2(np.maximum(f, 20.0))[:, None]
        mask = np.exp(-0.5 * ((logf - np.log2(centers)[None, :]) / (width_oct / 2)) ** 2)
        _, y = ss.istft(z * mask, SR, nperseg=size, noverlap=size * 3 // 4)
        # 帯域が高いほど大きくなる分をならす。
        y = y[:n] / np.interp(np.arange(n) / SR, t, np.sqrt((mask ** 2).sum(axis=0) + 1e-9))
        out.append(y)
    a = np.stack(out, axis=1)
    u = np.linspace(0, 1, n)
    gain = np.asarray(loud(u), dtype=np.float64)
    if grain:
        rough = ss.lfilter([1], [1, -0.97], rng.standard_normal(n))
        rough = rough / (np.abs(rough).max() + 1e-9)
        gain = gain * (1 - grain + grain * np.abs(rough) * 2)
    return normal(a * gain[:, None])


def curve(*points: Tuple[float, float]) -> Callable[[np.ndarray], np.ndarray]:
    """(進み, 値) の折れ線（air の hz・loud に渡す）。値は掛け算の割合でなめらかに変える（0 はそのまま）。"""
    xs = np.array([p[0] for p in points], dtype=float)
    ys = np.array([p[1] for p in points], dtype=float)
    if (ys > 0).all():
        return lambda u: np.exp(np.interp(u, xs, np.log(ys)))
    return lambda u: np.interp(u, xs, ys)


def sweep(start_hz: float, end_hz: float, seconds: float, power: float = 1.0, harmonics: Sequence[float] = (1.0,)) -> np.ndarray:
    """高さの動く芯のある音（倍音の大きさを harmonics で並べる）。"""
    t = times(seconds)
    u = (t / seconds) ** power
    hz = start_hz * (end_hz / start_hz) ** u
    phase = 2 * np.pi * np.cumsum(hz) / SR
    x = sum(amp * np.sin(phase * (k + 1)) * (hz * (k + 1) < SR * 0.45) for k, amp in enumerate(harmonics))
    out = both(x)
    edge = np.minimum(1.0, np.minimum(t / 0.002, (seconds - t) / 0.004))
    return normal(out * np.clip(edge, 0, 1)[:, None])


# ---- 響き ----------------------------------------------------------------------------------------------------------------

@functools.lru_cache(maxsize=32)
def _impulse(seconds: float, low: float, high: float, seed: int) -> np.ndarray:
    n = int(seconds * 1.1 * SR)
    t = np.arange(n) / SR
    rng = np.random.default_rng(seed)
    tail = rng.standard_normal((n, 2)) * (10.0 ** (-3.0 * t / seconds))[:, None]
    tail[: int(0.004 * SR)] = 0
    # 高い所ほど早く消える（空気と壁が吸う）。
    dull = cut(tail, None, high * 0.45)
    mix_in = np.clip(t / (seconds * 0.5), 0, 1)[:, None]
    tail = tail * (1 - mix_in) + dull * mix_in
    early = np.zeros((n, 2))
    for k in range(9):
        at = int((0.0035 + 0.0042 * k + rng.uniform(0, 0.0035)) * SR)
        early[at, k % 2] += rng.choice([-1, 1]) * 0.8 ** k * 9
        early[at + int(rng.uniform(4, 40)), 1 - k % 2] += rng.choice([-1, 1]) * 0.8 ** k * 5
    ir = cut(early + tail, low, high)
    return ir / np.sqrt((ir ** 2).sum(axis=0).mean())


def room(a: np.ndarray, seconds: float = 0.5, wet_db: float = -14.0, low: float = 250.0, high: float = 9000.0, seed: int = 5) -> np.ndarray:
    """部屋の響きを足す（元の音はそのまま。芯を残す）。wet_db は、元の音に対する響きの大きさ。"""
    ir = _impulse(seconds, low, high, seed)
    wet = np.stack([ss.fftconvolve(a[:, c], ir[:, c]) for c in range(2)], axis=1)
    out = np.zeros((len(wet), 2))
    out[: len(a)] = a
    scale = np.sqrt((a ** 2).sum() / ((wet ** 2).sum() + 1e-12))
    return out + wet * scale * db(wet_db)


# ---- 重ね合わせ ----------------------------------------------------------------------------------------------------------

class Mix:
    """音の重ね合わせ。"""

    def __init__(self, seconds: float):
        self.a = np.zeros((int(seconds * SR), 2))

    def add(self, a: np.ndarray, at: float = 0.0, gain_db: float = 0.0, place: float = 0.0, by_peak: bool = True) -> "Mix":
        """a の山（by_peak でなければ頭）を at 秒に合わせて足す。place は左右の置き場所。始まりが 0 秒より前になる分は切る。"""
        if place:
            a = pan(a, place)
        s = int(round(at * SR)) - (peak_index(a) if by_peak else 0)
        head = max(0, -s)
        s = max(0, s)
        part = a[head: head + len(self.a) - s]
        if head and len(part):
            n = min(len(part), int(0.002 * SR))
            part = part.copy()
            part[:n] *= np.linspace(0, 1, n)[:, None]
        self.a[s: s + len(part)] += part * db(gain_db)
        return self

    def out(self) -> np.ndarray:
        return self.a.copy()


# ---- 仕上げと測り方 ------------------------------------------------------------------------------------------------------

def _k_weight(a: np.ndarray) -> np.ndarray:
    # ITU-R BS.1770 の重み（48 kHz）。
    a = ss.lfilter([1.53512485958697, -2.69169618940638, 1.19839281085285], [1.0, -1.69065929318241, 0.73248077421585], a, axis=0)
    return ss.lfilter([1.0, -2.0, 1.0], [1.0, -1.99004745483398, 0.99007225036621], a, axis=0)


def loudness(a: np.ndarray, window: float = 0.1) -> float:
    """聞こえの大きさ: 重みを掛けた 0.1 秒の平均のうち、いちばん大きい所（LUFS と同じ目盛り）。"""
    k = (_k_weight(a) ** 2).sum(axis=1)
    n = int(window * SR)
    if len(k) < n:
        k = np.pad(k, (0, n - len(k)))
    level = np.convolve(k, np.ones(n) / n, mode="valid").max()
    return -0.691 + 10 * np.log10(level + 1e-12)


def clip(a: np.ndarray, ceiling_db: float = -1.0, knee_db: float = 7.0) -> np.ndarray:
    """山を丸く押さえる（knee_db だけ手前から曲げ、天井を越えない）。当たりの音を、割れたように聞こえない範囲で厚くする。"""
    top, start = db(ceiling_db), db(ceiling_db - knee_db)
    up = ss.resample_poly(a, 4, 1, axis=0)
    size = np.abs(up)
    bent = start + (top - start) * np.tanh((size - start) / (top - start))
    up = np.where(size > start, np.sign(up) * bent, up)
    return ss.resample_poly(up, 1, 4, axis=0)[: len(a)]


def finish(a: np.ndarray, level: float = -20.0, ceiling_db: float = -1.0, tail: float = 0.06, floor_db: float = -66.0) -> np.ndarray:
    """仕上げ: 聞こえの大きさを level にそろえ、山を ceiling_db までに丸く押さえ、最後の聞こえない所を切ってなめらかに消す。
    山の鋭い音（当たりなど）は、押さえると小さくなるので、上げては押さえるのを繰り返して近づける（合わせて 8 dB まで）。"""
    a = a * db(level - loudness(a))
    pushed = 0.0
    for _ in range(6):
        if np.abs(a).max() > db(ceiling_db - 0.5):
            a = clip(a, ceiling_db)
        short = level - loudness(a)
        if short < 0.25 or pushed >= 8.0:
            break
        step = min(short * 1.2, 8.0 - pushed)
        pushed += step
        a = a * db(step)
    if np.abs(a).max() > db(ceiling_db):
        a = clip(a, ceiling_db)
        a *= min(1.0, db(ceiling_db) / np.abs(a).max())
    above = np.nonzero(np.abs(a).max(axis=1) > np.abs(a).max() * db(floor_db))[0]
    end = min(len(a), above[-1] + int(0.01 * SR)) if len(above) else len(a)
    a = a[:end].copy()
    fade_out(a, min(tail, seconds_of(a) * 0.4))
    return a.astype(np.float32)
