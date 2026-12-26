"""試合とタイトルの効果音（2026-12-25 の一新）。docs/18 4.22。

書き方は menu.py と同じ: SOUNDS[名前] = (作る関数, 聞こえの大きさ, 調に合わせるか, 当たる瞬間の秒)。
名前の終わりの数字は、同じ音の別の録り（順番に鳴らす。続けて鳴っても機械のように聞こえない）。
"""

import numpy as np

from airerage_audio import foley as f
from . import palette as p
from .palette import DRUMS, KENNEY, SONIC, VCSL, Mix, curve, cut, decay, room, take

HIT_SNARE = DRUMS + "Snare Drum, Modern 1/Snare2_HitNS_v6_rr{}_Mid.wav"
FRAME = DRUMS + "Frame Drum/HDrumL_Hit_v3_rr{}_Sum.wav"
FRAME_MUTED = DRUMS + "Frame Drum/HDrumS_HitMuted_v3_rr{}_Sum.wav"


# ---- 当たり ----------------------------------------------------------------------------------------------------------------

def swing(kind: int) -> np.ndarray:
    """振り: 速い風切り（0.06 秒に山）。3 種類で高さを変える。"""
    k = (1.0, 1.14, 0.88)[kind]
    m = Mix(0.26)
    m.add(p.gust(0.2, curve((0, 900 * k), (0.32, 3300 * k), (1, 1100 * k)), curve((0, 0.02), (0.30, 1), (0.6, 0.25), (1, 0)), -0.25, 0.25, 70 + kind, 1.0, -7), 0.0, 0, by_peak=False)
    m.add(decay(cut(take(SONIC + "perc_swoosh.flac", 5 * k), 900), 0.07), 0.062, -9)
    return m.out()


def hit(kind: int) -> np.ndarray:
    """命中: 平たい「パン」の頭・張った皮の中身・短く落ちる低い体。0.25 秒で終わる。"""
    semi = (0, 2, -2)[kind]
    m = Mix(0.45)
    m.add(decay(cut(take(VCSL + f"Slapstick/slapstick_rr{(1, 2, 3)[kind]}.wav", semi - 3), 700, 12000), 0.06), 0.004, 0)
    m.add(decay(cut(take(VCSL + "Claps/SoloClap_vl4.wav", semi - 5), 500), 0.07), 0.005, -4)
    m.add(decay(cut(take(HIT_SNARE.format(1 + kind % 2), semi - 4), 180, 9000), 0.10), 0.004, -5)
    m.add(decay(cut(take(FRAME_MUTED.format(1 + kind % 2), semi), 120, 4000), 0.10), 0.004, -7)
    m.add(p.thump(250, 88, 0.13, 0.02, 0.1), 0.004, -6)
    m.add(decay(cut(take(VCSL + "Anvil/Anvil_Hit3_v3_rr1_Mid.wav", 4 + semi), 2500), 0.05), 0.005, -11)
    m.add(f.air(0.16, curve((0, 3600), (1, 700)), curve((0, 1), (0.3, 0.45), (1, 0)), 1.6, 80 + kind), 0.004, -9, by_peak=False)
    return room(f.drive(m.out(), 3), 0.3, -21)


def heavy(kind: int) -> np.ndarray:
    """強い命中: 割れる頭（わずかにずれた 2 枚）・大きな皮・低い体・飛び散る金属の粉。"""
    semi = (0, -2)[kind]
    m = Mix(1.0)
    m.add(p.slap(0.5), 0.004, -2)
    m.add(decay(cut(take(VCSL + "Claps/Clap_rr2.wav", -5 + semi), 300), 0.10), 0.016, -7)
    m.add(p.body(0.85), 0.004, -1)
    m.add(decay(take(FRAME.format(1 + kind), -5 + semi), 0.34), 0.005, -4)
    m.add(decay(cut(take(VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -7 + semi), 500, 6000), 0.16), 0.006, -13)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_mp1.wav", -3 + semi), 1800), 0.24), 0.008, -15)
    m.add(f.air(0.34, curve((0, 3200), (1, 260)), curve((0, 1), (0.3, 0.5), (1, 0)), 1.6, 90 + kind), 0.004, -10, by_peak=False)
    return room(f.drive(f.punch(m.out(), 3, -1), 4), 0.4, -20)


def launch() -> np.ndarray:
    """吹き飛び始め（強い命中のヒットストップが終わる瞬間）: 溜めた空気が一気に抜ける「ボッ」と、遠ざかる風。頭の当たりは命中の音が持つので、硬い音は足さない。"""
    m = Mix(0.6)
    m.add(p.gust(0.42, curve((0, 2600), (0.12, 5200), (1, 900)), curve((0, 0.3), (0.05, 1), (0.3, 0.5), (1, 0)), 0.0, 0.0, 431, 1.1, -5), 0.0, 0, by_peak=False)
    m.add(p.thump(170, 58, 0.18, 0.03, 0.12), 0.002, -5)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_mp1.wav", 5), 4200), 0.12), 0.004, -17)
    return f.drive(m.out(), 2)


def fatal() -> np.ndarray:
    """FATAL: 一瞬の硬い割れ（0・0.03 秒の 2 発）→ 底まで落ちる低音と銅鑼 → 砕けたガラスが遅れて散る。"""
    m = Mix(2.2)
    m.add(p.slap(0.9), 0.004, -1)
    m.add(p.clamp(0.8, 0.012), 0.004, -4)
    m.add(p.slap(0.1), 0.034, -4)
    m.add(p.body(1.0), 0.005, 0)
    m.add(p.thump(150, 34, 0.95, 0.09, 0.0), 0.006, -1)
    m.add(decay(take(SONIC + "bd_boom.flac", 2), 0.9), 0.036, -5)
    m.add(decay(cut(take(VCSL + "Gong 1/gong_f.wav", -4), 60, 5000), 1.3), 0.008, -8)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", -4), 900), 0.7), 0.010, -12)
    for i, (file, at) in enumerate((("glass_002", 0.055), ("glass_004", 0.085), ("glass_001", 0.12), ("glass_005", 0.17))):
        m.add(cut(take(KENNEY + file + ".wav", 3 - i * 2), 1500), at, -13 - i * 1.5, (-0.5, 0.5, -0.2, 0.3)[i])
    m.add(p.shine(0.7, 8000), 0.06, -17, by_peak=False)
    return room(f.drive(m.out(), 4), 1.4, -14)


def knockout() -> np.ndarray:
    """撃破: 破裂（低い体と割れ）→ 遠くへ飛んで消える下がる線 → 光の粒。"""
    m = Mix(2.0)
    m.add(p.body(0.95), 0.004, -1)
    m.add(p.slap(0.7), 0.004, -4)
    m.add(decay(cut(take(SONIC + "perc_impact1.flac", 3), 50), 0.5), 0.006, -4)
    m.add(f.air(0.6, curve((0, 5200), (0.25, 2200), (1, 320)), curve((0, 1), (0.3, 0.55), (1, 0)), 1.7, 101), 0.004, -7, by_peak=False)
    fly = f.sweep(1650, 330, 0.62, 0.8, (1, 0.35, 0.2, 0.1))
    m.add(p.pan_path(f.envelope(fly, [(0, -14), (0.05, 0), (0.62, -34)]), -0.2, 0.6), 0.05, -14, by_peak=False)
    m.add(p.spark(("G6", "E6", "C7", "A6", "D7", "G7"), 0.035, 0.45, 1.2), 0.03, -13, by_peak=False)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", 0), 1500), 0.8), 0.008, -14)
    m.add(p.shine(0.8), 0.08, -18, by_peak=False)
    return room(f.drive(m.out(), 3), 1.3, -14)


def guard_up() -> np.ndarray:
    """構え: 光の膜が開く、ごく短い吸い込みと結晶 1 音。"""
    m = Mix(0.3)
    m.add(p.gust(0.10, curve((0, 1800), (1, 6200)), curve((0, 0.2), (0.7, 1), (1, 0)), -0.4, 0.4, 111, 1.1, -14), 0.0, -4, by_peak=False)
    m.add(p.crystal("E6", 0.16, 0.6), 0.03, -4, by_peak=False)
    m.add(p.crystal("A6", 0.14, 0.4), 0.045, -10, by_peak=False)
    return m.out()


def guard(kind: int) -> np.ndarray:
    """受けた: 光の膜に当たって跳ねる「キン」。硬い膜と、低い「コン」。"""
    semi = (0, 3)[kind]
    m = Mix(0.5)
    m.add(p.modes([(1180 * 2 ** (semi / 12), 1.0, 0.10), (1890 * 2 ** (semi / 12), 0.7, 0.085), (2760 * 2 ** (semi / 12), 0.55, 0.06), (4630 * 2 ** (semi / 12), 0.35, 0.04)], 0.4), 0.003, -3)
    m.add(decay(cut(take(VCSL + "Anvil/Anvil_Hit1_v3_rr1_Mid.wav", -3 + semi), 900), 0.12), 0.003, -5)
    m.add(p.thump(240, 120, 0.07, 0.02), 0.004, -5)
    m.add(decay(cut(take(VCSL + "Slapstick/slapstick_quiet_rr1.wav", 0), 800), 0.04), 0.003, -6)
    return room(m.out(), 0.35, -19)


def parry() -> np.ndarray:
    """ジャストガード: 時間が止まるような 1 発の澄んだ「キィン」。上がる 4 音が一息で開き、長く伸びる。"""
    m = Mix(1.9)
    m.add(decay(cut(take(VCSL + "Anvil/Anvil_Hit3_v3_rr1_Mid.wav", 5), 1500), 0.10), 0.003, -4)
    m.add(p.slap(0.9), 0.003, -9)
    m.add(p.thump(300, 90, 0.12, 0.02), 0.004, -8)
    for i, n in enumerate(("C6", "E6", "G6", "C7")):
        m.add(p.crystal(n, 0.9 - i * 0.1), 0.003 + i * 0.022, -4 - i, (-0.35, 0.35, -0.15, 0.15)[i], by_peak=False)
    m.add(decay(cut(take(VCSL + "Finger Cymbals/Fing_Cymb.wav", 0), 1500), 1.1), 0.006, -13)
    m.add(p.gust(0.34, curve((0, 7000), (1, 1500)), curve((0, 1), (1, 0)), 0, 0, 112), 0.004, -14, by_peak=False)
    m.add(p.shine(0.7), 0.05, -19, by_peak=False)
    return room(m.out(), 1.3, -12)


def bounce() -> np.ndarray:
    """壁や床に叩きつけられる: 鈍い体と、砕けた小石。"""
    m = Mix(0.6)
    m.add(p.body(0.6), 0.004, -1)
    m.add(p.slap(0.1), 0.004, -7)
    m.add(decay(cut(take(FRAME.format(2), -8), 60, 2500), 0.18), 0.005, -4)
    for i, at in enumerate((0.05, 0.09, 0.15, 0.2)):
        m.add(decay(cut(take(KENNEY + "drop_003.wav", 4 + i * 2), 900), 0.03), at, -19 - i, (-0.5, 0.4, -0.2, 0.5)[i])
    return room(m.out(), 0.4, -20)


# ---- 移動とワイヤー --------------------------------------------------------------------------------------------------------

def wire_cancel() -> np.ndarray:
    """ワイヤーキャンセル: 線が一瞬で巻き戻る「ジャッ」と、はじけるきらめき。"""
    m = Mix(0.6)
    m.add(p.reel(0.085, 1300, 560, 300, 420, 141), 0.0, -4, by_peak=False)
    m.add(p.clamp(0.1, 0.008), 0.078, -3)
    m.add(p.gust(0.2, curve((0, 1500), (1, 7000)), curve((0, 1), (0.2, 0.8), (1, 0)), 0, 0, 142), 0.075, -9, by_peak=False)
    m.add(p.spark(("G6", "D7", "G7"), 0.024, 0.3, 1.0), 0.080, -8, by_peak=False)
    return room(m.out(), 0.4, -19)


def jump_pad() -> np.ndarray:
    """ジャンプ台: 板ばねが縮んで跳ねる。低い「ドン」から、上へ抜ける線と風。"""
    m = Mix(0.8)
    m.add(p.body(0.35), 0.004, -3)
    m.add(p.pluck(p.note("C3"), 0.45, 0.6, 16.0, 0.16), 0.004, -2)
    m.add(p.pluck(p.note("G3"), 0.4, 0.5, 16.0, 0.16), 0.004, -8)
    m.add(p.gust(0.36, curve((0, 500), (0.6, 3600), (1, 5200)), curve((0, 0.2), (0.3, 1), (1, 0)), 0, 0, 151), 0.0, -9, by_peak=False)
    return room(m.out(), 0.35, -20)


def boost() -> np.ndarray:
    """加速リング: 輪を抜けた瞬間に、うなりと風が一気に上がって後ろへ流れる。"""
    m = Mix(0.8)
    m.add(p.gust(0.5, curve((0, 900), (0.18, 5200), (1, 1300)), curve((0, 0.1), (0.14, 1), (0.5, 0.35), (1, 0)), -0.5, 0.6, 161), 0.0, -1, by_peak=False)
    m.add(f.envelope(f.drive(f.sweep(260, 1050, 0.3, 0.7, (1, 0.5, 0.4, 0.3, 0.2)), 4), [(0, -20), (0.06, 0), (0.3, -40)]), 0.0, -8, by_peak=False)
    m.add(p.crystal("C6", 0.4), 0.065, -10, by_peak=False)
    m.add(p.crystal("G6", 0.4), 0.075, -13, by_peak=False)
    m.add(p.thump(170, 80, 0.12, 0.03), 0.06, -7)
    return room(m.out(), 0.4, -20)


# ---- 技 --------------------------------------------------------------------------------------------------------------------

def charge() -> np.ndarray:
    """撃破技のため: 線を引き絞るように上がる音。"""
    m = Mix(0.5)
    m.add(f.swell(f.drive(f.sweep(170, 680, 0.32, 1.4, (1, 0.6, 0.45, 0.35, 0.25, 0.2)), 5), 1.1, 0.03), 0.0, -4, by_peak=False)
    m.add(p.reel(0.32, 300, 1100, 40, 190, 171), 0.0, -8, by_peak=False)
    m.add(f.swell(f.air(0.32, curve((0, 700), (1, 6500)), curve((0, 0.1), (1, 1)), 1.3, 172), 1.4, 0.02), 0.0, -7, by_peak=False)
    return m.out()


def special() -> np.ndarray:
    """特殊攻撃: 鋭く上がる風と、開く結晶の 2 音、軽い踏み込み。"""
    m = Mix(0.7)
    m.add(p.gust(0.32, curve((0, 1300), (0.25, 5200), (1, 2400)), curve((0, 0.2), (0.16, 1), (0.6, 0.3), (1, 0)), -0.35, 0.35, 181), 0.0, -2, by_peak=False)
    m.add(p.crystal("D6", 0.24), 0.012, -7, -0.2, by_peak=False)
    m.add(p.crystal("A6", 0.4), 0.045, -8, 0.2, by_peak=False)
    m.add(p.thump(210, 90, 0.10, 0.025), 0.02, -6)
    m.add(decay(cut(take(VCSL + "Suspended Cymbal 1/susCymb1_scrape_1.wav", 7, 0.3), 3000), 0.09), 0.02, -15)
    return room(m.out(), 0.4, -19)


def super_start() -> np.ndarray:
    """必殺技: 世界が暗くなる一撃と吸い込み（〜0.3 秒）→ 開けた和音と、立ち上る光の粒。"""
    m = Mix(2.2)
    m.add(p.slap(0.3), 0.004, -6)
    m.add(p.thump(140, 36, 0.8, 0.07, 0.0), 0.004, -1)
    m.add(decay(cut(take(VCSL + "Gong 1/gong_f.wav", -7), 50, 3500), 1.1), 0.006, -8)
    m.add(p.rise(0.30, 191, 8000), 0.0, -8, by_peak=False)
    m.add(p.body(0.7), 0.31, -4)
    for i, (n, place) in enumerate((("C4", 0), ("G4", -0.3), ("C5", 0.2), ("D5", -0.2), ("G5", 0.3), ("D6", 0))):
        m.add(p.chime(n, 1.3), 0.308 + i * 0.013, -10 - i * 0.5, place)
        m.add(p.crystal(n, 0.9), 0.308 + i * 0.013, -14, place, by_peak=False)
    m.add(p.spark(("C6", "E6", "G6", "A6", "C7", "D7", "E7", "G7"), 0.05, 0.4, 1.0), 0.34, -14, by_peak=False)
    m.add(p.gust(0.7, curve((0, 700), (1, 6500)), curve((0, 0.4), (0.3, 1), (1, 0)), 0, 0, 192), 0.3, -13, by_peak=False)
    return room(m.out(), 1.5, -13)


def skill_ready() -> np.ndarray:
    """使えるようになった: 小さく明るい 2 音。"""
    m = Mix(0.5)
    m.add(p.crystal("G6", 0.12, 0.6), 0.002, -3, by_peak=False)
    m.add(p.crystal("C7", 0.3, 0.6), 0.05, 0, by_peak=False)
    m.add(p.tick(), 0.002, -14)
    return m.out()


# ---- コインと拠点 ----------------------------------------------------------------------------------------------------------

def coin_ring(seed: int, high: float = 1.0, seconds: float = 0.24) -> np.ndarray:
    """1 枚のコインの鳴り（非整数の倍音）。"""
    rng = np.random.default_rng(seed)
    base = 3950 * high * (1 + rng.uniform(-0.03, 0.03))
    return p.modes([(base, 1.0, seconds), (base * 1.52, 0.75, seconds * 0.8), (base * 2.09, 0.5, seconds * 0.55), (base * 2.86, 0.3, seconds * 0.4)], seconds * 1.6, 0.3, seed)


def coin(kind: int) -> np.ndarray:
    """コイン: 触れ合う 2 枚の「チャリン」に、上がる結晶の 2 音（G6 → C7。連鎖ではゲームが高さを上げる）。"""
    m = Mix(0.5)
    m.add(coin_ring(200 + kind, 1.0, 0.10), 0.002, -8, -0.15)
    m.add(coin_ring(210 + kind, 1.13, 0.17), 0.045, -6, 0.15)
    m.add(p.crystal("G6", 0.09, 0.5), 0.002, -5, by_peak=False)
    m.add(p.crystal("C7", 0.26, 0.5), 0.045, -2, by_peak=False)
    return m.out()


def coin_big() -> np.ndarray:
    """赤い 20 枚のコイン: 重い 3 枚の「ジャラッ」に、上がる 4 音（C6 E6 G6 C7）と、上へ舞う光の粒。"""
    m = Mix(1.1)
    for i, at in enumerate((0.002, 0.03, 0.058, 0.09)):
        m.add(coin_ring(230 + i, 0.72 + 0.1 * i, 0.2), at, -9 - i, (-0.3, 0.3, -0.15, 0.2)[i])
    m.add(p.clamp(0.35), 0.002, -13)
    for at, n, level in ((0.002, "C6", -4), (0.042, "E6", -4), (0.082, "G6", -3), (0.122, "C7", -1)):
        m.add(p.crystal(n, 0.42, 0.7), at, level, by_peak=False)
        m.add(p.glock(n, 0.4), at, level - 9)
    m.add(p.shine(0.7, 7000.0, 12), 0.1, -15, by_peak=False)
    return room(m.out(), 0.5, -18)


def combo_step() -> np.ndarray:
    """コンボが 1 つ伸びる: 短い結晶の音（C5。ゲームが 5 音の音階を 1 つずつ上げて鳴らす）。打撃の音に重なるので、低い所は持たない。"""
    m = Mix(0.4)
    m.add(p.crystal("C5", 0.2, 0.75), 0.002, -3, by_peak=False)
    m.add(p.crystal("C6", 0.12, 0.6), 0.002, -8, by_peak=False)
    m.add(p.glock("C6", 0.16), 0.002, -13)
    m.add(p.tick(), 0.001, -11)
    return f.cut(m.out(), 350)


def praise(stage: int) -> np.ndarray:
    """コンボの褒め言葉（PraiseAct。0〜4 = GOOD〜LEGENDARY）: 刃が引く小さな風 → 0.07 秒に札が突き出す当たり → 文字が打ち付けられる
    粒（0.12 秒から 0.022 秒おき）が五音の音階を上がり、最後の文字で和音が開く。段階が上がるほど、粒・和音・低い所・余韻が増える。"""
    m = Mix((0.9, 1.1, 1.5, 2.3, 3.4)[stage])
    launch, first = 0.07, 0.12
    letters = (4, 5, 9, 9, 9)[stage]
    end = first + 0.022 * (letters - 1) + 0.03
    # 突き出す風と当たり。
    m.add(p.gust(0.12 + 0.05 * stage, curve((0, 900), (0.6, 5200), (1, 2400)), curve((0, 0.2), (0.55, 1), (1, 0)), -0.7, -0.2 + 0.22 * stage, 671 + stage, 1.2, -10), 0.0, -9 + stage, by_peak=False)
    m.add(p.clamp(0.2 + 0.2 * stage, 0.004), launch, -7 + stage)
    m.add(p.slap(0.75), launch + 0.002, -9 + 1.5 * stage)
    if stage >= 2:
        m.add(p.body(0.4 + 0.2 * (stage - 1)), launch + 0.002, -9 + 3 * (stage - 1))
    # 文字の粒。
    run = (("C6", "E6"), ("C6", "E6", "G6"), ("G5", "C6", "D6", "E6", "G6"), ("C5", "E5", "G5", "C6", "D6", "E6", "G6", "C7"), ("C5", "D5", "E5", "G5", "C6", "D6", "E6", "G6", "C7"))[stage]
    for i, n in enumerate(run):
        at = first + (end - first) * i / max(1, len(run) - 1)
        last = i == len(run) - 1
        m.add(p.crystal(n, 0.16 if not last else 0.5 + 0.12 * stage), at, -6 + 2.0 * i / len(run), -0.4 + 0.8 * i / len(run), by_peak=False)
        if stage >= 1:
            m.add(p.harp(n, 0.2 if not last else 0.6), at, -11, -0.4 + 0.8 * i / len(run))
        m.add(p.tick(n, 1.0), at, -18, by_peak=False)
    # 最後の文字で開く和音。
    chord = ((), ("C5", "G5"), ("C5", "E5", "G5"), ("C4", "G4", "C5", "E5", "G5", "D6"), ("C4", "G4", "C5", "E5", "G5", "C6", "E6"))[stage]
    for i, n in enumerate(chord):
        m.add(p.chime(n, 0.7 + 0.35 * stage), end + 0.004 * i, -10 + 0.6 * stage, (0, -0.3, 0.3, -0.2, 0.2, -0.4, 0.4)[i])
    if stage >= 2:
        m.add(p.spark(("G6", "C7", "E7", "G7", "C8")[: stage + 1], 0.045, 0.4, 1.4), end + 0.06, -15 + stage, by_peak=False)
    if stage >= 3:
        m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", 0), 1400), 0.7 + 0.5 * (stage - 3)), end, -13)
        m.add(p.gust(0.55, curve((0, 700), (0.5, 5600), (1, 1600)), curve((0, 0.4), (0.4, 1), (1, 0)), -0.9, 0.9, 681, 1.5, -8), launch, -10, by_peak=False)
        m.add(p.shine(0.9 + 0.5 * (stage - 3)), end + 0.02, -17, by_peak=False)
    if stage == 4:
        # 金管のファンファーレ: 短い 2 音の後、最後の文字で和音が鳴り渡る。
        for n, at, seconds, place in (("G4", launch, 0.10, -0.2), ("C5", launch, 0.10, 0.2), ("C5", launch + 0.115, 0.10, -0.2), ("E5", launch + 0.115, 0.10, 0.2)):
            m.add(_horn(n, seconds), at, -8, place, by_peak=False)
        for n, place in (("C4", 0.0), ("G4", -0.4), ("C5", 0.4), ("E5", -0.2), ("G5", 0.2)):
            m.add(f.envelope(_horn(n, 1.3), [(0, 0), (0.25, -5), (0.7, -9), (1.3, -40)]), end, -8, place, by_peak=False)
        m.add(p.body(1.0), end, -3)
        m.add(decay(cut(take(VCSL + "Gong 1/gong_f.wav", -3), 60, 4500), 1.5), end, -11)
        m.add(p.spark(("C7", "E7", "G7", "C8", "G7", "E7", "G7", "C8"), 0.09, 0.5, 0.8), end + 0.3, -15, by_peak=False)
    return room(m.out(), (0.4, 0.5, 0.8, 1.3, 1.9)[stage], -17 + stage)


def respawn() -> np.ndarray:
    """復帰: 光の柱が降りて足もとで開く（当たる音と、開けた和音が上へ抜ける）。"""
    m = Mix(1.1)
    m.add(p.thump(190, 70, 0.16, 0.035), 0.0, -6)
    m.add(p.clamp(0.25), 0.003, -8)
    m.add(p.gust(0.5, curve((0, 5200), (0.2, 2600), (1, 7600)), curve((0, 1), (0.25, 0.4), (1, 0)), 0.0, 0.0, 391), 0.0, -8, by_peak=False)
    for at, n in ((0.004, "C5"), (0.05, "G5"), (0.1, "D6"), (0.15, "G6")):
        m.add(p.crystal(n, 0.55), at, -6, by_peak=False)
    m.add(p.shine(0.7), 0.05, -18, by_peak=False)
    return room(m.out(), 0.7, -15)


def appear() -> np.ndarray:
    """拠点・ホットエリア・100 枚のコインが現れる: 和音を逆から鳴らしながら空気が吸い込まれ、一瞬の無音の後に開く（山は 0.42 秒。AppearAct の現れる瞬間）。"""
    m = Mix(1.7)
    hit = 0.42
    for n, level in (("C5", -9), ("G5", -10), ("D6", -12)):
        back = p.crystal(n, 0.5, 0.7)[: int(0.36 * f.SR)][::-1]
        m.add(back, 0.0, level, by_peak=False)
    m.add(p.gust(0.36, curve((0, 700), (0.7, 2600), (1, 7200)), curve((0, 0), (0.6, 0.3), (0.96, 1), (1, 0)), 0.0, 0.0, 641), 0.0, -7, by_peak=False)
    m.add(p.thump(185, 62, 0.2, 0.04), hit, -2)
    m.add(p.clamp(0.55), hit, -7)
    for at, n, level in ((0.0, "C5", -4), (0.0, "G5", -4), (0.0, "D6", -5), (0.07, "G6", -7), (0.14, "C7", -9)):
        m.add(p.crystal(n, 0.7, 0.8), hit + at, level, by_peak=False)
    m.add(p.gust(0.5, curve((0, 7000), (1, 1500)), curve((0, 1), (0.3, 0.35), (1, 0)), 0.0, 0.0, 642), hit, -12, by_peak=False)
    m.add(p.shine(0.8, 7000.0, 21), hit + 0.04, -17, by_peak=False)
    return room(m.out(), 0.7, -15)


def mission_clear() -> np.ndarray:
    """ミッション達成（VerdictAct）: 帯が開く「パン」→ 文字が並ぶ 3 つの粒 → ✓ の線が跳ね上がって、2 音の和音で止まる（0.2 秒）。"""
    m = Mix(1.2)
    m.add(p.slap(0.7), 0.002, -8)
    m.add(p.clamp(0.3), 0.002, -8)
    for i, n in enumerate(("G5", "C6", "D6")):
        m.add(p.crystal(n, 0.16, 0.9), 0.045 + 0.035 * i, -8, by_peak=False)
        m.add(p.tick("", 2 + i), 0.045 + 0.035 * i, -14)
    m.add(p.gust(0.12, curve((0, 1800), (1, 8000)), curve((0, 0.2), (0.9, 1), (1, 0)), 0.0, 0.0, 651), 0.09, -12, by_peak=False)
    for n, level in (("E6", -3), ("G6", -4), ("C7", -7)):
        m.add(p.crystal(n, 0.55, 0.9), 0.2, level, by_peak=False)
    m.add(p.glock("G6", 0.5), 0.2, -9)
    m.add(p.shine(0.6, 7500.0, 23), 0.21, -19, by_peak=False)
    return room(m.out(), 0.5, -17)


def mission_fail() -> np.ndarray:
    """ミッション失敗（VerdictAct）: 落ちてきて（0.1 秒）止まり、割れる。和音は濁らせ（C と F#）、半音ずつ下がる。"""
    m = Mix(1.1)
    hit = 0.1
    m.add(p.gust(0.11, curve((0, 4200), (1, 700)), curve((0, 0.2), (0.95, 1), (1, 0)), 0.0, 0.0, 652), 0.0, -10, by_peak=False)
    m.add(p.thump(150, 50, 0.24, 0.05), hit, -1)
    m.add(p.clamp(0.8), hit, -6)
    m.add(decay(cut(take(VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -9), 220, 5000), 0.2), hit, -7)
    for i in range(6):
        # 割れて落ちるかけら。
        m.add(p.tick("", 5 - i), hit + 0.03 + 0.034 * i + 0.006 * (i % 2), -13 - i)
    for at, n, level in ((0.0, "C5", -9), (0.0, "F#4", -8), (0.13, "B4", -11), (0.13, "F4", -10)):
        m.add(p.crystal(n, 0.3, 0.5), hit + at, level, by_peak=False)
    return room(m.out(), 0.5, -18)


def coins(count: int, seconds: float, seed: int, up: float = 0.35) -> np.ndarray:
    """たくさんのコインが流れ込む（だんだん高く、最後に密に）。"""
    rng = np.random.default_rng(seed)
    m = Mix(seconds + 0.5)
    for i in range(count):
        u = (i / count) ** 0.8
        m.add(coin_ring(seed + i, 0.85 + up * u + rng.uniform(-0.05, 0.05), 0.12), u * seconds, -rng.uniform(0, 6), rng.uniform(-0.7, 0.7))
    return p.normal(m.out())


def bank() -> np.ndarray:
    """確定: 錠が下りる「ガチャン」→ コインが流れ込む → 開けた和音が 3 段に上がる。"""
    m = Mix(1.8)
    m.add(p.clamp(0.7), 0.004, -3)
    m.add(p.body(0.45), 0.03, -6)
    m.add(coins(16, 0.36, 300), 0.03, -10, by_peak=False)
    for step, (at, names) in enumerate(((0.05, ("C5", "G5")), (0.17, ("E5", "C6")), (0.29, ("G5", "D6", "G6")))):
        for n in names:
            m.add(p.crystal(n, 0.35 + step * 0.35), at, -7 + step, 0, by_peak=False)
            m.add(p.harp(n, 0.4 + step * 0.4), at, -12 + step, 0)
    m.add(p.shine(0.8), 0.29, -18, by_peak=False)
    return room(m.out(), 0.9, -15)


def _horn(name: str, seconds: float, gain: float = 9.0, low: float = 300, high: float = 6500, detune: float = 7.0) -> np.ndarray:
    """よく通る管の音（のこぎり波を歪ませる。耳がいちばん敏感な 1〜4 kHz に倍音の山を置く）。2 本を少しずらして左右へ。"""
    t = f.times(seconds)
    sides = []
    for cents in (-detune, detune):
        hz = p.note(name) * 2 ** (cents / 1200)
        sides.append(sum(np.sin(2 * np.pi * hz * k * t + 0.4 * k) / k ** 0.75 for k in range(1, 19) if hz * k < 15000))
    tone = np.stack(sides, axis=1)
    tone = f.bell(cut(f.drive(p.normal(tone), gain), low, high), 2400, 5.0, 0.8)
    return p.normal(f.envelope(tone, [(0, -36), (0.007, 0), (min(0.07, seconds * 0.5), -4), (seconds * 0.8, -6), (seconds, -50)]))


def bank_notice() -> np.ndarray:
    """拠点が移る予告: 低い当たりと鐘で始まり、上がる 3 音の呼び出しを 2 回（2 回目は高く、最後の音を長く伸ばす）。
    管と鐘と結晶を重ね、試合の音と曲の上に抜ける（2026-12-26 の要望: もっと目立つ音に）。"""
    m = Mix(2.6)
    m.add(p.body(0.9), 0.004, -1)
    m.add(p.clamp(0.9, 0.012), 0.004, -4)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", 2), 2500), 0.8), 0.006, -13)
    calls = ((0.02, (("C5", 0.1), ("E5", 0.1), ("G5", 0.24)), -5.5), (0.60, (("E5", 0.1), ("G5", 0.1), ("C6", 0.85)), -3.5))
    for turn, (start, notes, loud) in enumerate(calls):
        if turn:
            m.add(p.body(0.7), start, -3)
            m.add(p.slap(0.5), start, -9)
        for i, (n, seconds) in enumerate(notes):
            at = start + i * 0.115
            up = n[0] + str(int(n[1]) + 1)
            m.add(_horn(n, seconds), at, loud, by_peak=False)
            m.add(p.chime(n, 1.2), at, loud - 2, -0.25 + i * 0.25)
            m.add(p.glock(up, 0.8), at, loud - 5, 0.25 - i * 0.25)
            m.add(p.crystal(up, 0.5), at, loud - 8, by_peak=False)
    m.add(p.shine(0.9), 0.84, -18, by_peak=False)
    return room(m.out(), 1.1, -14)


def jackpot_alarm() -> np.ndarray:
    """100 枚のコインの予告: 金属を打って始まる、2 音が 3 回行き来する警報。"""
    m = Mix(2.0)
    m.add(p.clamp(0.9), 0.004, -2)
    m.add(p.body(0.7), 0.005, -3)
    for i in range(6):
        hz = p.note("G4") if i % 2 == 0 else p.note("C5")
        t = f.times(0.27)
        tone = sum(a * np.sin(2 * np.pi * hz * k * t + 0.3 * k) for k, a in ((1, 1), (2, 0.6), (3, 0.55), (4, 0.3), (5, 0.32), (7, 0.18)))
        tone *= 0.75 + 0.25 * np.sign(np.sin(2 * np.pi * 26 * t))
        horn = f.envelope(cut(f.drive(f.both(tone), 7), 260, 4200), [(0, -30), (0.008, 0), (0.2, -3), (0.265, -40)])
        m.add(horn, 0.02 + i * 0.29, -9 - (0 if i % 2 == 0 else 0), 0.25 if i % 2 else -0.25, by_peak=False)
        if i % 2 == 0:
            m.add(p.thump(150, 60, 0.18, 0.03), 0.02 + i * 0.29, -6)
    m.add(p.rise(1.6, 311, 7000), 0.1, -19, by_peak=False)
    return room(m.out(), 0.9, -15)


def jackpot_get() -> np.ndarray:
    """100 枚のコイン: 一撃 → 五音の駆け上がりとコインの滝 → いちばん上で開く和音と光。"""
    m = Mix(3.0)
    m.add(p.body(0.8), 0.004, -2)
    m.add(p.slap(0.6), 0.004, -5)
    names = ("C5", "D5", "E5", "G5", "A5", "C6", "D6", "E6", "G6", "A6")
    for i, n in enumerate(names):
        m.add(p.crystal(n, 0.3), 0.02 + i * 0.038, -10 + i * 0.35, -0.6 + i * 0.13, by_peak=False)
        m.add(p.harp(n, 0.3), 0.02 + i * 0.038, -13, -0.6 + i * 0.13)
    top = 0.02 + len(names) * 0.038 + 0.01
    m.add(p.body(0.6), top, -4)
    for i, (n, place) in enumerate((("C4", 0), ("G4", -0.3), ("C5", 0.3), ("E5", -0.2), ("G5", 0.2), ("D6", -0.1), ("G6", 0.1))):
        m.add(p.chime(n, 1.6), top + i * 0.006, -9 - i * 0.4, place)
        m.add(p.crystal(n, 1.2), top + i * 0.006, -12 - i * 0.4, place, by_peak=False)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", 0), 1500), 1.3), top, -13)
    m.add(coins(40, 1.1, 320, 0.5), 0.05, -11, by_peak=False)
    m.add(p.shine(1.6), top, -15, by_peak=False)
    return room(m.out(), 1.4, -13)


def fruit() -> np.ndarray:
    """フルーツ: みずみずしい「ポン」と、上がる 2 音。"""
    m = Mix(0.8)
    m.add(f.envelope(f.sweep(260, 980, 0.055, 0.8, (1, 0.25)), [(0, 0), (0.03, 0), (0.055, -40)]), 0.0, -2, by_peak=False)
    m.add(decay(cut(take(KENNEY + "drop_003.wav", 5), 300), 0.08), 0.03, -7)
    m.add(p.crystal("E6", 0.2), 0.05, -5, -0.2, by_peak=False)
    m.add(p.crystal("A6", 0.45), 0.10, -4, 0.2, by_peak=False)
    m.add(p.spark(("C7", "E7", "G7"), 0.03, 0.25, 2), 0.13, -15, by_peak=False)
    return room(m.out(), 0.5, -18)


# ---- 知らせ ----------------------------------------------------------------------------------------------------------------

def hot_area() -> np.ndarray:
    """ホットエリアの予告: 弾んで駆け上がる 4 音ときらめき。"""
    m = Mix(1.4)
    for i, n in enumerate(("G5", "A5", "C6", "E6")):
        m.add(p.crystal(n, 0.18 if i < 3 else 0.7), 0.003 + i * 0.075, -4 + i * 0.6, -0.3 + i * 0.2, by_peak=False)
        m.add(p.harp(n, 0.25 if i < 3 else 0.6), 0.003 + i * 0.075, -9, -0.3 + i * 0.2)
    m.add(p.spark(("G6", "C7", "E7", "G7"), 0.04, 0.4, 1.5), 0.26, -14, by_peak=False)
    return room(m.out(), 0.8, -16)


def wanted() -> np.ndarray:
    """WANTED: 落ちてくる判の風（0.1 秒）→ 手配書に押す「ダンッ」と張りつめた和音 → よく通る高いサイレンが 3 回うねる。
    サイレンは、遠くまで届く本物と同じ 0.6〜1.5 kHz を上下し、強い倍音で曲の上に抜ける（2026-12-26 の要望: もっと目立つ音に）。"""
    m = Mix(2.8)
    hit = 0.1
    m.add(p.gust(0.11, curve((0, 900), (1, 6200)), curve((0, 0.15), (0.95, 1), (1, 0)), 0.0, 0.0, 661), 0.0, -6, by_peak=False)
    m.add(p.slap(0.2), hit, 0)
    m.add(p.body(0.9), hit, 0)
    m.add(p.clamp(1.0), hit, -5)
    m.add(decay(cut(take(VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -3), 300, 9000), 0.35), hit, -5)
    for n, place in (("C5", -0.3), ("G5", 0.3), ("D#5", 0.0)):
        m.add(_horn(n, 0.34), hit + 0.004, -8, place, by_peak=False)
    seconds = 2.05
    t = f.times(seconds)
    turn = 0.62
    # 速く上がって、ゆっくり下がる（警察の車のサイレンと同じ形）。
    x = (t % turn) / turn
    shape = np.where(x < 0.42, np.sin(np.pi * 0.5 * x / 0.42), np.cos(np.pi * 0.5 * (x - 0.42) / 0.58))
    hz = 620 * 2 ** (1.2 * shape)
    phase = 2 * np.pi * np.cumsum(hz) / f.SR
    voices = [sum(a * np.sin(k * phase * r) for k, a in ((1, 1), (2, 0.8), (3, 0.62), (4, 0.42), (5, 0.33), (6, 0.24), (7, 0.18))) for r in (0.997, 1.003)]
    siren = p.normal(f.bell(cut(f.drive(p.normal(np.stack(voices, axis=1)), 8), 400, 7000), 2600, 4.0, 0.8))
    siren = f.envelope(siren, [(0, -40), (0.05, -2), (0.2, 0), (1.45, -1), (seconds, -45)])
    m.add(siren, hit + 0.05, -5, by_peak=False)
    # 2 つ目のサイレン（少し遅れて、低く。街に響く感じ）。
    m.add(f.glide(siren, -5, -5, 1.0)[: int(1.8 * f.SR)], hit + 0.16, -14, 0.5, by_peak=False)
    for i in range(3):
        m.add(p.thump(140, 55, 0.2, 0.04), hit + 0.05 + i * turn, -5)
    return room(m.out(), 1.0, -15)


def overtime() -> np.ndarray:
    """アディショナルタイム: 2 発の重い鐘の間に、張りつめた低い金管のような唸り。"""
    m = Mix(2.2)
    for i, at in enumerate((0.004, 0.23)):
        m.add(p.body(0.8 + i * 0.2), at, -2 + i)
        m.add(p.clamp(0.9, 0.01), at, -5 + i)
        m.add(decay(cut(take(VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -5), 300, 7000), 0.5), at, -9 + i)
    t = f.times(1.35)
    tone = np.zeros_like(t)
    for semis in (0, 7, 12):
        for cents in (-7, 0, 6):
            hz = p.note("C3") * 2 ** ((semis + cents / 100) / 12)
            tone += sum(np.sin(2 * np.pi * hz * k * t + k * cents) / k ** 0.8 for k in range(1, 15)) * (0.6 if semis else 1)
    brass = f.both(tone)
    bright = f.envelope(cut(brass, 500, 5200), [(0, -40), (0.05, 0), (0.4, -7), (1.35, -50)])
    dark = f.envelope(cut(brass, 90, 700), [(0, -30), (0.03, 0), (0.7, -5), (1.35, -45)])
    m.add(f.drive(p.normal(bright + dark), 5), 0.23, -6, by_peak=False)
    m.add(p.rise(0.22, 331, 6000), 0.005, -11, by_peak=False)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", -2), 1500), 1.0), 0.235, -14)
    return room(m.out(), 1.2, -15)


def finish() -> np.ndarray:
    """FINISH: 鐘 1 つと低い当たりで止まり、開けた和音がゆっくり消える。"""
    m = Mix(3.0)
    m.add(p.body(1.0), 0.004, -1)
    m.add(p.slap(0.5), 0.004, -4)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", -1), 900), 1.6), 0.006, -10)
    for i, (n, place) in enumerate((("C3", 0), ("G3", -0.2), ("C4", 0.2), ("G4", -0.35), ("D5", 0.35), ("E5", -0.15), ("G5", 0.15), ("C6", 0))):
        if n not in ("G3",):
            m.add(p.chime(n, 2.0), 0.006 + i * 0.008, -8 - i * 0.4, place)
        m.add(p.harp(n, 1.5), 0.006 + i * 0.008, -11 - i * 0.3, place)
    for i, n in enumerate(("G6", "E6", "D6", "C6")):
        m.add(p.crystal(n, 0.8), 0.16 + i * 0.13, -11 - i, (0.4, -0.3, 0.2, 0)[i], by_peak=False)
    return room(m.out(), 1.8, -12)


def lead_change() -> np.ndarray:
    """首位が替わった: 一息で上がる 4 音（C6 E6 G6 C7）と、下から抜ける風。"""
    m = Mix(1.1)
    m.add(p.gust(0.26, curve((0, 900), (1, 5600)), curve((0, 0.2), (0.7, 1), (1, 0)), -0.6, 0.6, 341), 0.0, -9, by_peak=False)
    for i, n in enumerate(("C6", "E6", "G6", "C7")):
        m.add(p.crystal(n, 0.16 if i < 3 else 0.6), 0.003 + i * 0.052, -5 + i, -0.3 + i * 0.2, by_peak=False)
    m.add(p.thump(220, 110, 0.10, 0.025), 0.16, -8)
    return room(m.out(), 0.6, -17)


def countdown() -> np.ndarray:
    """残り 10 秒の 1 秒ごと: 硬い木の「コッ」と、短い結晶 1 音。"""
    m = Mix(0.35)
    m.add(decay(cut(take(VCSL + "Slapstick/slapstick_quiet_rr1.wav", -5), 400), 0.05), 0.003, -5)
    m.add(p.modes([(1046.5, 1.0, 0.06), (2093, 0.35, 0.05), (3480, 0.2, 0.03)], 0.2), 0.003, -2)
    m.add(p.thump(190, 100, 0.09, 0.02), 0.004, -4)
    return m.out()


def call_marks() -> np.ndarray:
    """ON YOUR MARKS: 重い一撃と、低い開いた 5 度。"""
    m = Mix(1.4)
    m.add(p.body(0.9), 0.004, -1)
    m.add(p.slap(0.4), 0.004, -4)
    m.add(p.clamp(0.8, 0.01), 0.004, -6)
    for n in ("C3", "D4", "C4"):
        m.add(p.chime(n, 0.9), 0.006, -9)
    m.add(p.crystal("G5", 0.5), 0.006, -13, by_peak=False)
    return room(m.out(), 0.8, -15)


def call_ready() -> np.ndarray:
    """GET READY: 一撃（1 音上がる）。この後の吸い込みは call_rise。"""
    m = Mix(1.2)
    m.add(p.body(0.7), 0.004, -2)
    m.add(p.slap(0.6), 0.004, -5)
    m.add(p.clamp(0.4, 0.01), 0.004, -7)
    for n in ("D4", "E4", "A4"):
        m.add(p.chime(n, 0.6), 0.006, -9)
    m.add(p.crystal("A5", 0.4), 0.006, -13, by_peak=False)
    return room(m.out(), 0.5, -18)


RISE = 0.86


def call_rise() -> np.ndarray:
    """始まりへ向けて吸い込まれていく。ちょうど RISE 秒で切れる（終わりを ROLL! の頭に合わせて鳴らす。曲の速さで合図の間が変わっても合う）。"""
    m = Mix(RISE)
    m.add(p.rise(RISE, 351, 9500), 0.0, -5, by_peak=False)
    m.add(f.swell(f.drive(f.sweep(110, 440, RISE, 1.7, (1, 0.5, 0.4, 0.3, 0.2)), 4), 1.8, 0.01), 0.0, -10, by_peak=False)
    t = 0.12
    gap = 0.15
    while t < RISE - 0.03:
        m.add(p.tick("", 2 + 6 * (t - 0.12)), t, -16 + 8 * (t - 0.12))
        t += gap
        gap *= 0.86
    return m.out()[:int(RISE * f.SR)]


def call_go() -> np.ndarray:
    """ROLL!: すべてが開く。最大の一撃・開けた和音・シンバル・前へ抜ける風。"""
    m = Mix(2.6)
    m.add(p.body(1.0), 0.004, 0)
    m.add(p.slap(0.9), 0.004, -2)
    m.add(p.clamp(0.7, 0.008), 0.004, -7)
    for i, (n, place) in enumerate((("C4", 0), ("G4", -0.3), ("C5", 0.3), ("E5", -0.2), ("G5", 0.2), ("D6", 0))):
        m.add(p.chime(n, 1.5), 0.006 + i * 0.004, -8 - i * 0.4, place)
        m.add(p.harp(n, 1.0), 0.006 + i * 0.004, -11, place)
        m.add(p.crystal(n, 0.9), 0.006 + i * 0.004, -12, place, by_peak=False)
    m.add(decay(cut(take(VCSL + "Clash Cymbals 1/cymbal_crash1_ff3.wav", 1), 1200), 1.2), 0.006, -8)
    m.add(p.gust(0.8, curve((0, 6200), (1, 700)), curve((0, 1), (0.25, 0.6), (1, 0)), 0, 0, 361), 0.005, -9, by_peak=False)
    m.add(p.spark(("G6", "C7", "D7", "G7"), 0.04, 0.4, 1.0), 0.05, -14, by_peak=False)
    return room(m.out(), 1.2, -14)


def result_slam() -> np.ndarray:
    """結果の札が叩きつけられる: 判を押す「ダンッ」に、短い和音。"""
    m = Mix(1.5)
    m.add(p.slap(0.5), 0.004, -2)
    m.add(p.body(0.7), 0.004, -2)
    for i, n in enumerate(("C5", "G5", "E6")):
        m.add(p.crystal(n, 0.7), 0.006 + i * 0.01, -9 - i, (0, -0.3, 0.3)[i], by_peak=False)
        m.add(p.harp(n, 0.7), 0.006 + i * 0.01, -11 - i, (0, -0.3, 0.3)[i])
    return room(m.out(), 0.8, -16)


def result_row(kind: int) -> np.ndarray:
    """順位の札が滑り込んで止まる: 小さな風と「タッ」。"""
    k = (1.0, 1.12, 1.26)[kind]
    m = Mix(0.35)
    m.add(p.gust(0.12, curve((0, 1500 * k), (1, 4200 * k)), curve((0, 0.1), (0.8, 1), (1, 0)), 0.6, 0.1, 371 + kind), 0.0, -6, by_peak=False)
    m.add(p.clamp(0.0, 0.004), 0.115, -3)
    m.add(p.crystal(("G5", "A5", "C6")[kind], 0.14, 0.6), 0.115, -9, by_peak=False)
    return m.out()


def result_stamp(kind: int) -> np.ndarray:
    """称号の印: 判が紙を打つ低い「トッ」に、硬い縁の「カッ」と、結晶の短い余韻。"""
    m = Mix(0.5)
    m.add(p.thump(210 + 14 * kind, 95, 0.09, 0.02), 0.002, -3)
    m.add(p.slap(0.35), 0.003, -9)
    m.add(p.clamp(0.1, 0.003), 0.002, -6)
    m.add(p.crystal(("C6", "D6", "E6")[kind], 0.24, 0.6), 0.004, -8, by_peak=False)
    m.add(p.crystal(("G6", "A6", "C7")[kind], 0.3, 0.6), 0.03, -12, by_peak=False)
    return room(m.out(), 0.35, -20)


# ---- 小さな知らせ ----------------------------------------------------------------------------------------------------------

def item_pickup() -> np.ndarray:
    m = Mix(0.7)
    m.add(p.clamp(0.0, 0.01), 0.002, -8)
    m.add(p.crystal("C6", 0.14), 0.003, -4, -0.15, by_peak=False)
    m.add(p.crystal("G6", 0.38), 0.065, -2, 0.15, by_peak=False)
    m.add(p.spark(("D7", "G7"), 0.03, 0.2, 2), 0.09, -16, by_peak=False)
    return room(m.out(), 0.45, -18)


def item_use() -> np.ndarray:
    m = Mix(0.6)
    m.add(p.clamp(0.1, 0.01), 0.002, -4)
    m.add(p.gust(0.24, curve((0, 900), (1, 4800)), curve((0, 0.3), (0.5, 1), (1, 0)), -0.3, 0.3, 381), 0.01, -6, by_peak=False)
    m.add(p.crystal("A5", 0.14), 0.012, -7, by_peak=False)
    m.add(p.crystal("D6", 0.34), 0.06, -5, by_peak=False)
    return room(m.out(), 0.4, -19)


def item_discard() -> np.ndarray:
    m = Mix(0.45)
    m.add(p.pluck(p.note("A4"), 0.12, 0.4, -2, 0.05), 0.002, -3)
    m.add(p.pluck(p.note("D4"), 0.2, 0.35, -3, 0.06), 0.06, -2)
    m.add(p.thump(150, 80, 0.07, 0.02), 0.062, -6)
    return m.out()


def denied() -> np.ndarray:
    m = Mix(0.5)
    for i in (0, 1):
        t = f.times(0.09)
        buzz = sum(a * np.sin(2 * np.pi * 146.8 * k * t) for k, a in ((1, 1), (2, 0.7), (3, 0.6), (5, 0.4), (7, 0.25)))
        m.add(f.envelope(cut(f.drive(f.both(buzz), 6), 110, 2600), [(0, -30), (0.004, 0), (0.07, -4), (0.09, -40)]), i * 0.115, -5 - i, by_peak=False)
        m.add(decay(cut(take(VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -12), 160, 2200), 0.06), 0.003 + i * 0.115, -6 - i)
    return m.out()


def ping() -> np.ndarray:
    m = Mix(0.6)
    for at, n in ((0.0, "E6"), (0.07, "A6")):
        m.add(p.crystal(n, 0.12 if at == 0 else 0.4, 1.3), at + 0.002, -2, by_peak=False)
        m.add(p.tick("", 3), at + 0.002, -10)
    return room(m.out(), 0.5, -17)


def emote() -> np.ndarray:
    m = Mix(0.4)
    m.add(f.envelope(f.sweep(340, 760, 0.09, 0.7, (1, 0.2)), [(0, -6), (0.02, 0), (0.09, -36)]), 0.0, -1, by_peak=False)
    m.add(p.modes([(620, 1, 0.05), (1530, 0.4, 0.03)], 0.15), 0.05, -8)
    m.add(p.crystal("C6", 0.16, 0.5), 0.05, -9, by_peak=False)
    return m.out()


def chat() -> np.ndarray:
    m = Mix(0.35)
    m.add(p.crystal("G5", 0.08, 0.4), 0.002, -3, by_peak=False)
    m.add(p.crystal("C6", 0.18, 0.4), 0.06, -2, by_peak=False)
    return m.out()


def achievement() -> np.ndarray:
    """実績: 上がる 3 音（G5 D6 G6）の柔らかい鐘と、光の粒。"""
    m = Mix(1.8)
    for i, n in enumerate(("G5", "D6", "G6")):
        m.add(p.crystal(n, 0.35 + i * 0.3), 0.003 + i * 0.075, -5 + i * 0.5, -0.25 + i * 0.25, by_peak=False)
        m.add(p.chime(n if n != "G6" else "C6", 0.8), 0.004 + i * 0.075, -11, -0.25 + i * 0.25) if n != "G6" else None
    m.add(p.shine(0.9), 0.15, -15, by_peak=False)
    return room(m.out(), 0.9, -14)


# ---- タイトル（TitleOpening。約 1 秒の絵に合わせた 2 つの音。曲の前奏が鳴っているので、低い所は空けておく） ------------------

def title_rush() -> np.ndarray:
    """色の柱が 9 本、左から右へ 0.03 秒おきに差し込んで止まり（0.08〜0.32 秒）、ワイヤーが加速しながら走り抜ける（0.45〜0.63 秒）。"""
    m = Mix(0.9)
    m.add(p.gust(0.36, curve((0, 700), (0.7, 4200), (1, 2600)), curve((0, 0.15), (0.7, 1), (1, 0)), -0.8, 0.8, 401, 1.4, -10), 0.0, -7, by_peak=False)
    for i in range(9):
        at = 0.075 + 0.03 * i
        place = -0.8 + 0.2 * i
        # 上から来る柱は高く、下から来る柱は低い。後ろほど少し強い。
        up = i % 2 == 0
        m.add(p.clamp(0.35 if up else 0.7, 0.004), at, -7 + i * 0.4, place)
        m.add(p.slap(0.85 if up else 0.5), at + 0.004, -8 + i * 0.4, place)
        m.add(p.tick("G5" if up else "D5", 2.0 * (i // 2)), at, -15, place, by_peak=False)
    # ワイヤー: 上がっていく線のうなりと、切り裂く細い風。0.63 で切れる。
    m.add(f.swell(p.reel(0.185, 420, 2600, 70, 330, 402), 1.5, 0.006), 0.445, -4, by_peak=False)
    m.add(f.swell(f.air(0.185, curve((0, 1400), (1, 8200)), curve((0, 0.2), (1, 1)), 0.9, 403), 1.7, 0.006), 0.445, -5, by_peak=False)
    return room(cut(m.out(), 150), 0.35, -20)


def title_connect() -> np.ndarray:
    """アンカーに刺さる: 重い金具の「ガキンッ」と、開けた結晶の和音、柱が割れて空が開く風。"""
    m = Mix(3.0)
    m.add(p.clamp(1.0, 0.004), 0.003, -1)
    m.add(decay(cut(take(VCSL + "Anvil/Anvil_Hit1_v3_rr1_Mid.wav", -5), 400), 0.9), 0.005, -7)
    m.add(p.body(0.9), 0.005, -2)
    for i, (n, place) in enumerate((("C4", 0), ("G4", -0.3), ("D5", 0.3), ("E5", -0.2), ("G5", 0.2), ("C6", -0.1), ("E6", 0.1), ("G6", 0))):
        if i < 6:
            m.add(p.chime(n, 1.6), 0.006 + i * 0.012, -9 - i * 0.4, place)
        m.add(p.crystal(n, 1.3), 0.006 + i * 0.012, -11 - i * 0.4, place, by_peak=False)
    m.add(p.gust(0.9, curve((0, 600), (0.4, 4800), (1, 1500)), curve((0, 0.3), (0.3, 1), (1, 0)), -0.5, 0.5, 431), 0.01, -13, by_peak=False)
    m.add(p.spark(("C7", "D7", "E7", "G7", "A7"), 0.05, 0.5, 1.2), 0.1, -15, by_peak=False)
    m.add(p.shine(1.2), 0.03, -17, by_peak=False)
    return room(m.out(), 1.6, -12)


# ---- 試合へのゲート（ScreenCurtain） ----------------------------------------------------------------------------------------

def gate_close() -> np.ndarray:
    """扉が閉じる（0.32 秒でぶつかる）: 走ってくる重さと風 → 「ゴンッ」→ 合わせ目の札が噛む（0.46 秒）。"""
    m = Mix(1.6)
    m.add(f.swell(f.air(0.32, curve((0, 180), (1, 1500)), curve((0, 0.1), (1, 1)), 1.5, 441), 1.3, 0.02), 0.0, -6, by_peak=False)
    m.add(p.reel(0.31, 90, 230, 34, 70, 442), 0.0, -10, by_peak=False)
    m.add(p.body(1.0), 0.322, 0)
    m.add(p.clamp(1.0, 0.006), 0.32, -3)
    m.add(decay(cut(take(VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -12), 120, 4000), 0.7), 0.322, -6)
    m.add(p.clamp(0.3, 0.02), 0.452, -6)
    m.add(p.crystal("G5", 0.4), 0.47, -14, by_peak=False)
    m.add(p.crystal("D6", 0.4), 0.482, -16, by_peak=False)
    return room(m.out(), 1.0, -14)


def gate_open() -> np.ndarray:
    """扉が開く: 錠が外れ、息を吐き、重い扉が左右へ滑って止まる（0.56 秒）。"""
    m = Mix(1.4)
    m.add(p.clamp(0.6, 0.03), 0.004, -2)
    m.add(f.air(0.5, curve((0, 7000), (0.3, 3800), (1, 1200)), curve((0, 0.2), (0.1, 1), (0.5, 0.4), (1, 0)), 1.3, 451), 0.05, -8, by_peak=False)
    m.add(f.widen(f.envelope(p.reel(0.46, 240, 100, 80, 40, 452), [(0, -8), (0.1, 0), (0.46, -14)]), 1.4), 0.06, -8, by_peak=False)
    m.add(p.crystal("C5", 0.5), 0.07, -12, by_peak=False)
    m.add(p.crystal("G5", 0.6), 0.09, -13, by_peak=False)
    m.add(p.body(0.4), 0.545, -7)
    return room(m.out(), 0.9, -15)


SOUNDS = {
    "Swing1": (lambda: swing(0), -13.0, False, 0.06),
    "Swing2": (lambda: swing(1), -13.0, False, 0.06),
    "Swing3": (lambda: swing(2), -13.0, False, 0.06),
    "Hit1": (lambda: hit(0), -7.5, False, 0.0),
    "Hit2": (lambda: hit(1), -7.5, False, 0.0),
    "Hit3": (lambda: hit(2), -7.5, False, 0.0),
    "HeavyHit1": (lambda: heavy(0), -5.5, False, 0.0),
    "HeavyHit2": (lambda: heavy(1), -5.5, False, 0.0),
    "Launch": (launch, -12.0, False, 0.02),
    "Fatal": (fatal, -4.0, False, 0.0),
    "Knockout": (knockout, -5.0, True, 0.0),
    "GuardUp": (guard_up, -14.0, True, 0.0),
    "Guard1": (lambda: guard(0), -8.5, False, 0.0),
    "Guard2": (lambda: guard(1), -8.5, False, 0.0),
    "Parry": (parry, -6.0, True, 0.0),
    "Bounce": (bounce, -8.0, False, 0.0),
    "WireCancel": (wire_cancel, -8.5, True, 0.08),
    "JumpPad": (jump_pad, -9.0, True, 0.0),
    "Boost": (boost, -9.0, True, 0.065),
    "Charge": (charge, -9.0, False, 0.3),
    "SpecialMove": (special, -8.5, True, 0.0),
    "SuperStart": (super_start, -6.0, True, 0.0),
    "SkillReady": (skill_ready, -10.0, True, 0.0),
    "CoinPickup1": (lambda: coin(0), -9.0, True, 0.0),
    "CoinPickup2": (lambda: coin(1), -9.0, True, 0.0),
    "CoinBig": (coin_big, -7.5, True, 0.0),
    "ComboStep": (combo_step, -15.0, True, 0.0),
    "PraiseGood": (lambda: praise(0), -13.0, True, 0.07),
    "PraiseGreat": (lambda: praise(1), -11.5, True, 0.07),
    "PraiseExcellent": (lambda: praise(2), -9.5, True, 0.07),
    "PraiseWonderful": (lambda: praise(3), -8.0, True, 0.07),
    "PraiseLegendary": (lambda: praise(4), -6.0, True, 0.07),
    "Respawn": (respawn, -10.5, True, 0.0),
    "Appear": (appear, -9.5, True, 0.42),
    "MissionClear": (mission_clear, -9.5, True, 0.2),
    "MissionFail": (mission_fail, -9.0, True, 0.1),
    "Bank": (bank, -6.5, True, 0.0),
    "BankNotice": (bank_notice, -5.0, True, 0.0),
    "JackpotAlarm": (jackpot_alarm, -8.0, True, 0.0),
    "JackpotGet": (jackpot_get, -6.0, True, 0.41),
    "HotFruit": (fruit, -9.0, True, 0.05),
    "HotAreaNotice": (hot_area, -9.0, True, 0.0),
    "WantedSiren": (wanted, -5.0, True, 0.1),
    "Overtime": (overtime, -5.5, True, 0.23),
    "Finish": (finish, -5.5, True, 0.0),
    "LeadChange": (lead_change, -9.0, True, 0.16),
    "CountdownTick": (countdown, -10.0, True, 0.0),
    "CallMarks": (call_marks, -6.5, True, 0.0),
    "CallReady": (call_ready, -7.0, True, 0.0),
    "CallRise": (call_rise, -10.0, False, RISE),
    "CallGo": (call_go, -4.5, True, 0.0),
    "ResultSlam": (result_slam, -7.5, True, 0.0),
    "ResultRow1": (lambda: result_row(0), -14.0, True, 0.115),
    "ResultRow2": (lambda: result_row(1), -14.0, True, 0.115),
    "ResultRow3": (lambda: result_row(2), -14.0, True, 0.115),
    "ResultStamp1": (lambda: result_stamp(0), -13.0, True, 0.0),
    "ResultStamp2": (lambda: result_stamp(1), -13.0, True, 0.0),
    "ResultStamp3": (lambda: result_stamp(2), -13.0, True, 0.0),
    "ItemPickup": (item_pickup, -9.5, True, 0.0),
    "ItemUse": (item_use, -10.0, True, 0.0),
    "ItemDiscard": (item_discard, -13.0, True, 0.0),
    "Denied": (denied, -10.0, False, 0.0),
    "Ping": (ping, -8.0, True, 0.0),
    "EmotePop": (emote, -10.0, True, 0.0),
    "ChatBlip": (chat, -13.0, True, 0.0),
    "AchievementUnlock": (achievement, -10.0, True, 0.0),
    "TitleRush": (title_rush, -11.0, False, 0.0),
    "TitleConnect": (title_connect, -7.0, True, 0.0),
    "UiGateClose": (gate_close, -7.5, True, 0.322),
    "UiGateOpen": (gate_open, -10.0, True, 0.0),
}
