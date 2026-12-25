"""メニューの効果音（2026-12-25 の一新。画面の切り替え ScreenCuts の時刻に合わせる）。docs/18 4.22。

書き方: SOUNDS[名前] = (作る関数, 聞こえの大きさ, 調に合わせるか, 当たる瞬間の秒)。当たる瞬間は、絵の側の定数と合っているかを調べるのに使う。
"""

import numpy as np

from airerage_audio import foley as f
from . import palette as p
from .palette import Mix, curve, cut, decay, pan, room


def cursor(name: str, high: float) -> np.ndarray:
    """カーソル: ダイヤルの爪が溝に落ちる短いカチッ（前からの音の性格はそのまま）に、ごく小さな結晶の音。3 種類を順に鳴らす。"""
    m = Mix(0.09)
    m.add(decay(cut(p.take(p.KENNEY + "tick_001.wav", 1 + high), 1800, 13000), 0.028), 0.0015, 0)
    m.add(p.modes([(3400 * 2 ** (high / 12), 1.0, 0.030), (5150 * 2 ** (high / 12), 0.5, 0.022), (900, 0.5, 0.020)], 0.05), 0.0015, -6)
    m.add(p.glass(p.note(name), 0.075, 0.5), 0.002, -9)
    return m.out()


def confirm() -> np.ndarray:
    """決定: 留め具が閉まるカチャッと、上がる 2 音の結晶（G5 → C6）、遅れて高いきらめき 1 音。短い部屋の響き。"""
    m = Mix(0.8)
    m.add(p.clamp(0.0), 0.004, -7)
    m.add(p.thump(330, 150, 0.07, 0.018), 0.004, -12)
    m.add(p.crystal("G5", 0.26), 0.003, -5, -0.15, by_peak=False)
    m.add(p.crystal("C6", 0.5), 0.036, -2, 0.15, by_peak=False)
    m.add(p.crystal("E7", 0.28, 0.5), 0.075, -16, 0.4, by_peak=False)
    return room(m.out(), 0.5, -17)


def whoosh() -> np.ndarray:
    """進む風（GustCut。0.34 秒）: 斜めの帯が画面の真ん中を通る 0.11 秒に山。右から左へ抜ける。札が並ぶ小さな当たりを 2 つ。"""
    m = Mix(0.5)
    m.add(p.gust(0.36, curve((0, 1200), (0.3, 4300), (1, 1500)), curve((0, 0.03), (0.30, 1), (0.55, 0.32), (1, 0.0)), 0.8, -0.8, 21), 0.0, 0, by_peak=False)
    m.add(decay(cut(p.take(p.SONIC + "perc_swash.flac", 7), 500), 0.12), 0.11, -12)
    m.add(p.tick("G6"), 0.235, -19, -0.35)
    m.add(p.tick("C7"), 0.285, -20, -0.1)
    return m.out()


def whoosh_back() -> np.ndarray:
    """戻る風: 左から右へ、高い所から低い所へ下がって遠ざかる。"""
    m = Mix(0.5)
    m.add(p.gust(0.38, curve((0, 4200), (0.28, 2600), (1, 600)), curve((0, 0.1), (0.24, 1), (0.6, 0.3), (1, 0.0)), -0.8, 0.8, 22), 0.0, 0, by_peak=False)
    m.add(decay(cut(p.take(p.SONIC + "perc_swash.flac", 3), 400), 0.12), 0.10, -13)
    m.add(p.tick("C7"), 0.235, -20, 0.35)
    m.add(p.tick("G6"), 0.285, -19, 0.1)
    return m.out()


def cascade(forward: bool) -> np.ndarray:
    """モードの決定（CascadeCut。0.9 秒）: 札がワイヤーのように走って伸び（〜0.17）、上下に開いて画面を覆い（0.30 でドン）、文字が打ち込まれ、
    0.50 で柱に切れ、0.52 から 6 本が順に抜ける。"""
    m = Mix(1.25)
    d = 1 if forward else -1
    up = 1.0 if forward else 0.84
    # 走って伸びる（ワイヤーの巻き取り）と、開くときの吸い込み。
    m.add(p.pan_path(p.reel(0.17, 420 * up, 1250 * up, 80, 240), -0.5 * d, 0.5 * d), 0.0, -9, by_peak=False)
    m.add(p.rise(0.27, 31, 6500 * up), 0.02, -10, by_peak=False)
    # 覆う: 低い当たりと、平たい「パン」。
    m.add(p.body(0.55), 0.295, -2)
    m.add(p.slap(0.6), 0.292, -8)
    # 文字が打ち込まれる刻み（14 文字。0.014 秒おき）。
    for i in range(14):
        m.add(p.tick(high=(i % 3) * 1.5), 0.145 + i * 0.0155, -19 - (i % 2) * 3, (-0.6 + i * 0.09) * d)
    # 行き先の名前がそろう（結晶の和音）。
    for i, n in enumerate(("C5", "G5", "D6", "E6") if forward else ("A4", "E5", "C6", "D6")):
        m.add(p.crystal(n, 0.7 - i * 0.07), 0.30 + i * 0.012, -13 - i * 1.5, (-0.4, 0.2, 0.45, -0.2)[i], by_peak=False)
    # 切れる: 金属の「シャキッ」。
    m.add(decay(cut(p.take(p.VCSL + "Suspended Cymbal 1/susCymb1_scrape_1.wav", 9, 0.4), 2500), 0.11), 0.492, -14)
    m.add(p.clamp(0.15, 0.018), 0.495, -11)
    # 柱が順に抜ける（上へ行く柱は高く、下へ行く柱は低い）。
    for i in range(6):
        hz = 3000 if i % 2 == 0 else 1500
        end = 5200 if i % 2 == 0 else 700
        place = (-0.75 + i * 0.3) * d
        m.add(p.gust(0.20, curve((0, hz), (1, end)), curve((0, 0.1), (0.55, 1), (1, 0)), place, place, 40 + i, 1.1, -6), 0.52 + i * 0.026, -11 - i * 0.7, by_peak=False)
    return room(m.out(), 0.45, -18)


def title_start() -> np.ndarray:
    """タイトルの決定（DiveCut）: 留め具と結晶 1 音ですぐ応え、アンカーへ吸い込まれ（〜0.28）、菱形の白が画面を覆う瞬間に、開けた和音と低い当たり。
    白い紙が左へ寄っていく間（〜0.84）は、風ときらめきが抜けていく。"""
    m = Mix(2.2)
    m.add(p.clamp(0.1), 0.004, -12)
    m.add(p.crystal("G6", 0.2), 0.003, -13, by_peak=False)
    m.add(p.rise(0.275, 51, 9000), 0.005, -6, by_peak=False)
    m.add(p.sweep(180, 900, 0.27, 1.6, (1, 0.4, 0.2)), 0.005, -17, by_peak=False)
    # 0.28: 開ける。
    m.add(p.body(0.75), 0.283, -3)
    for i, (n, place) in enumerate((("C4", 0), ("G4", -0.3), ("D5", 0.3), ("E5", -0.2), ("G5", 0.25), ("C6", 0))):
        m.add(p.chime(n, 1.5), 0.283 + i * 0.011, -9 - i * 0.6, place)
        m.add(p.harp(n, 1.0), 0.283 + i * 0.011, -14, place)
    m.add(p.spark(("E6", "G6", "C7", "D7", "E7", "G7"), 0.042, 0.5, 1.5), 0.33, -14, by_peak=False)
    m.add(p.shine(0.9), 0.30, -21, by_peak=False)
    m.add(p.gust(0.62, curve((0, 5200), (1, 900)), curve((0, 0.8), (0.12, 1), (1, 0)), 0.1, -0.7, 53), 0.285, -13, by_peak=False)
    return room(m.out(), 1.1, -13)


def character_decide() -> np.ndarray:
    """キャラクターの決定: 上がる 3 音の結晶（G5・C6・E6）と小さな風、判が押される 0.37 秒に「パン」と低い当たり。"""
    m = Mix(1.4)
    m.add(p.gust(0.16, curve((0, 6000), (1, 2200)), curve((0, 1), (1, 0)), -0.3, 0.3, 61), 0.0, -17, by_peak=False)
    m.add(p.clamp(0.0), 0.004, -11)
    for i, n in enumerate(("G5", "C6", "E6")):
        m.add(p.crystal(n, 0.22 if i < 2 else 0.8), 0.003 + i * 0.06, -5 + i, (-0.2, 0.2, 0)[i], by_peak=False)
    m.add(p.chime("C5", 0.8), 0.125, -10)
    m.add(p.chime("G5", 0.8), 0.125, -13)
    m.add(p.slap(0.4), 0.37, -4)
    m.add(p.body(0.4), 0.372, -7)
    m.add(p.crystal("C7", 0.5, 0.5), 0.375, -16, 0.3, by_peak=False)
    return room(m.out(), 0.7, -15)


def pause() -> np.ndarray:
    """一時停止: 線をゆるめる低い弦と、下がる 2 音の結晶（E6 → A5）、柔らかい「トン」。"""
    m = Mix(0.8)
    m.add(p.pluck(p.note("A3"), 0.4, 0.35, -2.0, 0.06), 0.002, -8)
    m.add(p.thump(180, 80, 0.14, 0.03), 0.004, -7)
    m.add(p.crystal("E6", 0.25), 0.003, -8, -0.2, by_peak=False)
    m.add(p.crystal("A5", 0.5), 0.07, -5, 0.2, by_peak=False)
    return room(m.out(), 0.5, -17)


def refused() -> np.ndarray:
    """できない: 留め具が噛み合わない「ガッ・ガッ」（2 回。音の高さは低く、和音にしない）。"""
    m = Mix(0.45)
    for i in (0, 1):
        m.add(decay(cut(p.take(p.VCSL + "Brake Drum/BrakeDrum2_Hammer3_v3_rr1_Mid.wav", -14), 160, 2600), 0.09), 0.004 + i * 0.085, -3 - i * 2)
        m.add(p.thump(150, 98, 0.09, 0.02), 0.004 + i * 0.085, -4 - i * 2)
    return m.out()


SOUNDS = {
    "UiCursor": (lambda: cursor("G6", 0.0), -26.0, True, 0.0),
    "UiCursor2": (lambda: cursor("A6", 0.7), -26.0, True, 0.0),
    "UiCursor3": (lambda: cursor("E6", -0.7), -26.0, True, 0.0),
    "UiConfirm": (confirm, -12.0, True, 0.0),
    "UiWhoosh": (whoosh, -17.0, False, 0.11),
    "UiWhooshBack": (whoosh_back, -17.0, False, 0.10),
    "UiCascade": (lambda: cascade(True), -11.0, True, 0.295),
    "UiCascadeBack": (lambda: cascade(False), -12.0, True, 0.295),
    "TitleStart": (title_start, -8.5, True, 0.283),
    "CharacterDecide": (character_decide, -9.0, True, 0.37),
    "UiPause": (pause, -14.0, True, 0.0),
    "UiRefused": (refused, -15.0, False, 0.0),
}
