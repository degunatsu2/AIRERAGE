"""AIRERAGE の効果音の素材（どの音もここから重ねて、同じ世界の物に聞こえるようにする。docs/18 4.22）。

- 留め具（clamp）: アンカーの金具が閉まる「カチャッ」。決定・固定・着地に。
- 結晶（crystal）: ストックホルダーの核の澄んだ音。高さのある音はすべてこれ。五音音階（C D E G A）。
- 線（wire・reel）: 張ったワイヤーをはじく・巻く・走らせる音。
- 風（gust）: 空中を切る風。画面の動く向きに左右へ動かす。
- 体（body）: 低い当たり。強い場面だけに使う。
"""

import functools
import os

import numpy as np
import soundfile as sf

from airerage_audio.foley import (DRUMS, KENNEY, SONIC, SR, STRINGS, VCSL, Mix, air, both, cut, curve, db, decay, drive, envelope, fade_out,
                                  finish, glass, glide, modes, normal, note, pan, pan_path, pluck, punch, room, swell, sweep, take, thump,
                                  times, widen)

GLOCK = {"G4": 67, "C5": 72, "G5": 79, "C6": 84, "C7": 96}
CHIME = {"C3": 48, "D3": 50, "E3": 52, "C4": 60, "D4": 62, "E4": 64, "A4": 69, "C5": 72, "D5": 74, "E5": 76, "C6": 84}
HARP = {"C3": 48, "E3": 52, "G3": 55, "B3": 59, "D4": 62, "F4": 65, "A4": 69, "C5": 72, "E5": 76, "G5": 79, "B5": 83, "D6": 86, "A6": 93}


def midi(name: str) -> int:
    return int(round(69 + 12 * np.log2(note(name) / 440.0)))


def _nearest(table, target):
    name = min(table, key=lambda n: abs(table[n] - target))
    return name, target - table[name]


def glock(name: str, seconds: float = 0.6, loud: str = "medium") -> np.ndarray:
    """鉄琴の録音（硬い頭）。"""
    near, semi = _nearest(GLOCK, midi(name))
    return decay(take(f"{VCSL}Glockenspiel/glock_{loud}_{near}_01.wav", semi), seconds)


def chime(name: str, seconds: float = 1.2) -> np.ndarray:
    """ハンドチャイムの録音（丸く伸びる）。"""
    near, semi = _nearest(CHIME, midi(name))
    return decay(take(f"{VCSL}Hand Chimes/sus_{near}_r01_main.wav", semi), seconds)


def harp(name: str, seconds: float = 0.9) -> np.ndarray:
    """ハープの録音（張った弦）。"""
    near, semi = _nearest(HARP, midi(name))
    return decay(take(f"{STRINGS}Concert Harp/KSHarp_{near}_{'f2' if near == 'C3' else 'f1'}.wav", semi), seconds)


@functools.lru_cache(maxsize=256)
def surge_bell(pitch: int, patch: str = "Plucks/Bell 2", seconds: float = 1.6) -> np.ndarray:
    """Surge XT の鐘 1 音（ユーザーが選んだ決定音の音色。docs/18 4.2〜4.3）。1 音ずつ鳴らして書き出し、次からはそれを使う。"""
    folder = os.path.join(os.environ.get("AIRERAGE_AUDIO_DIR", "/opt/airerage-audio"), "cache")
    path = os.path.join(folder, f"{patch.replace('/', '_').replace(' ', '')}_{pitch}.wav")
    if not os.path.exists(path):
        from airerage_audio.sfx import synth
        os.makedirs(folder, exist_ok=True)
        sf.write(path, synth(patch, [(0.0, 1.0, pitch, 108)], seconds), SR, subtype="FLOAT")
    a, rate = sf.read(path, always_2d=True)
    assert rate == SR
    quiet = np.abs(a).max(axis=1) < np.abs(a).max() * 0.02
    return normal(a[int(np.argmin(quiet)):])


@functools.lru_cache(maxsize=256)
def crystal(name: str, seconds: float = 0.6, bright: float = 1.0) -> np.ndarray:
    """結晶の 1 音: 計算の澄んだ芯に、Surge XT の鐘（ユーザーが選んだ音色）と、鉄琴の硬い頭を少し。"""
    m = Mix(seconds + 0.05)
    m.add(glass(note(name), seconds, bright), 0.0, 0, by_peak=False)
    m.add(decay(surge_bell(midi(name)), seconds * 0.9), 0.0, -7, by_peak=False)
    m.add(cut(glock(name, min(0.35, seconds)), 900), 0.0, -10, by_peak=False)
    return normal(m.out())


def clamp(weight: float = 0.0, gap: float = 0.026) -> np.ndarray:
    """留め具: ばねの小さな打音の後、gap 秒遅れて金具が噛み合う。weight を上げると重い金具になる。"""
    m = Mix(0.5)
    m.add(decay(cut(take(KENNEY + "switch_007.wav", 6 - weight * 8), 500, 9000), 0.06), 0.003, -5)
    m.add(decay(cut(take(VCSL + "Anvil/Anvil_Hit3_v3_rr1_Mid.wav", -2 - weight * 7), 1100 - weight * 500, 9500), 0.10 + weight * 0.12), 0.003 + gap, -4)
    m.add(decay(cut(take(VCSL + "Slapstick/slapstick_quiet_rr1.wav", 2 - weight * 5), 600), 0.05), 0.003 + gap, -5)
    if weight > 0:
        m.add(decay(cut(take(VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -9), 250, 5000), 0.18 * weight + 0.05), 0.003 + gap, -8 + weight * 3)
        m.add(thump(260, 95, 0.12 + weight * 0.08, 0.02), 0.004 + gap, -9 + weight * 4)
    return normal(punch(m.out(), 3, -2))


def tick(name: str = "", high: float = 0.0) -> np.ndarray:
    """小さな刻み 1 つ（文字が打たれる・目盛りが進む）。"""
    m = Mix(0.07)
    m.add(decay(cut(take(KENNEY + "tick_002.wav", 2 + high), 1200), 0.03), 0.002, 0)
    if name:
        m.add(glass(note(name), 0.05, 0.6), 0.002, -12)
    return normal(m.out())


def gust(seconds: float, hz, loud, start: float = 0.7, end: float = -0.7, seed: int = 1, width_oct: float = 1.3, body: float = -9.0) -> np.ndarray:
    """風: 2 つの帯域の空気（主と、1.6 倍高い細い風）に、録音の「シュッ」を少し。左右へ動く。"""
    m = Mix(seconds)
    main = air(seconds, hz, loud, width_oct, seed)
    thin = air(seconds, lambda u: np.asarray(hz(u)) * 1.9, lambda u: np.asarray(loud(u)) ** 1.4, 0.6, seed + 7)
    m.add(main, 0.0, 0, by_peak=False)
    m.add(thin, 0.0, -11, by_peak=False)
    low = air(seconds, lambda u: np.asarray(hz(u)) * 0.36, loud, 1.0, seed + 3)
    m.add(low, 0.0, body, by_peak=False)
    return normal(pan_path(m.out(), start, end))


def reel(seconds: float, start_hz: float, end_hz: float, rate0: float = 55.0, rate1: float = 170.0, seed: int = 2) -> np.ndarray:
    """ワイヤーが走る・巻かれる: 上がっていく線のうなりに、歯車の速い刻みを重ねる。"""
    n = int(seconds * SR)
    m = Mix(seconds + 0.1)
    hum = sweep(start_hz, end_hz, seconds, 1.2, (1.0, 0.55, 0.42, 0.3, 0.24, 0.18, 0.14, 0.1))
    hum = cut(drive(hum, 5), start_hz * 1.2, 7000)
    m.add(hum, 0.0, -7, by_peak=False)
    t = 0.0
    k = 0
    tooth = decay(cut(take(VCSL + "Ratchet/Ratchet2_Crank_v1_rr1_Mid.wav", 3), 1500), 0.02)[: int(0.02 * SR)]
    rng = np.random.default_rng(seed)
    while t < seconds:
        u = t / seconds
        m.add(tooth, t, -9 + 5 * u + rng.uniform(-1.5, 1.5), rng.uniform(-0.25, 0.25))
        t += 1.0 / (rate0 * (rate1 / rate0) ** u)
        k += 1
    m.add(air(seconds, curve((0, start_hz * 3), (1, end_hz * 4)), curve((0, 0.1), (0.8, 1), (1, 0.6)), 1.2, seed), 0.0, -12, by_peak=False)
    return normal(m.out()[: n + int(0.02 * SR)])


def body(weight: float = 0.5) -> np.ndarray:
    """低い当たり。weight 0〜1。底の「ドン」（落ちる正弦波）だけでは小さなスピーカーで聞こえないので、100〜250 Hz の「ドッ」と、皮の質感を必ず重ねる。"""
    m = Mix(1.0)
    m.add(drive(thump(185 - weight * 40, 74 - weight * 20, 0.15 + weight * 0.32, 0.03 + weight * 0.02, 0.0), 5), 0.004, -3)
    m.add(thump(420 - weight * 80, 128 - weight * 18, 0.10 + weight * 0.10, 0.020, 0.14), 0.004, -2)
    m.add(decay(cut(take(VCSL + "Cajon/Cajon_hit1_f_rr2.wav", -1 - weight * 3), 110, 7000), 0.10 + weight * 0.14), 0.005, -5)
    m.add(decay(cut(take(DRUMS + "Frame Drum/HDrumL_Hit_v3_rr1_Sum.wav", -3 - weight * 3), 90, 5000), 0.12 + weight * 0.2), 0.005, -6)
    if weight > 0.6:
        m.add(decay(take(DRUMS + "Bass Drum 1/BDrumNew_hit_v7_rr1_Sum.wav", 1), 0.6), 0.006, -7)
    return normal(drive(punch(m.out(), 2, -1), 3 + weight * 4))


def slap(bright: float = 0.5) -> np.ndarray:
    """平たい物が叩きつけられる「パン」（判・札・柱）。"""
    m = Mix(0.4)
    m.add(decay(cut(take(VCSL + "Slapstick/slapstick_rr3.wav", -4 + bright * 3), 350, 11000), 0.12), 0.003, -2)
    m.add(decay(cut(take(VCSL + "Claps/SoloClap_vl4.wav", -3), 300), 0.09), 0.003, -4)
    m.add(decay(cut(take(VCSL + "Cajon/Cajon_hit1_f_rr2.wav", 3), 110, 5000), 0.09), 0.004, -5)
    return normal(punch(m.out(), 3, -3))


def spark(names, gap: float = 0.03, seconds: float = 0.4, fall: float = 0.0) -> np.ndarray:
    """高いきらめきの列（names の順に gap 秒おき。fall は後の音ほど小さくする dB）。"""
    m = Mix(gap * len(names) + seconds + 0.05)
    for i, name in enumerate(names):
        m.add(crystal(name, seconds, 0.7), 0.002 + i * gap, -fall * i, (-1) ** i * 0.35)
    return normal(m.out())


def shine(seconds: float = 0.8, high: float = 7000.0, seed: int = 4) -> np.ndarray:
    """光の粒: ウインドチャイムの録音の高い所だけ。"""
    a = take(VCSL + "Mark Trees/Legacy/windchimes_fastAsc1.wav", 0, seconds)
    return normal(cut(envelope(a, [(0, -4), (seconds * 0.4, 0), (seconds, -30)]), high * 0.7))


def rise(seconds: float, seed: int = 9, top: float = 9000.0) -> np.ndarray:
    """吸い込む音: シンバルの録音の逆回しと、上がっていく風。終わりで切れる。"""
    m = Mix(seconds + 0.02)
    cymbal = cut(take(VCSL + "Suspended Cymbal 1/susCymb1_hit_bell_mf1.wav", 3), 500)[: int(seconds * SR)][::-1].copy()
    m.add(swell(cymbal, 1.6), 0.0, -4, by_peak=False)
    m.add(swell(air(seconds, curve((0, 400), (1, top)), curve((0, 0.05), (1, 1)), 1.5, seed), 1.2), 0.0, -3, by_peak=False)
    return normal(m.out())
