"""効果音を書き出す（docs/18 4.22）。

    /opt/airerage-audio/bin/python tools/audio/render_se.py                 … 全部を tools/audio/out/se へ（聞き比べ・測る用。Git に入れない）
    /opt/airerage-audio/bin/python tools/audio/render_se.py UiConfirm Hit    … 名前の先頭で選ぶ
    /opt/airerage-audio/bin/python tools/audio/render_se.py --install        … ゲームの Assets/_Project/Audio/Se へ入れ、一覧 se.json を書く

--install の後は、Unity のメニュー「Airerage/効果音の一覧を作り直す」（SoundBankBuilder）で、ゲームが使う一覧（SoundBank）に反映する。
音ごとの作り方は sounds/menu.py（メニュー）と sounds/match.py（試合・タイトル）。sounds/menu_se.py は前の案（--old で書き出す）。
"""

import argparse
import json
import os
import sys

import soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from airerage_audio import foley, mix  # noqa: E402

GAME = os.path.join(HERE, "..", "..", "Assets", "_Project", "Audio", "Se")
# 音のファイルの名前と、ゲームの SoundId が違うもの（ほかは、名前の終わりの数字を取ったもの）。
IDS = {"UiCursor": "UiMove", "TitleStart": "UiTitleStart", "CharacterDecide": "UiCharacterDecide"}


def recipes():
    from sounds import match, menu
    return {**menu.SOUNDS, **match.SOUNDS}


def id_of(name: str) -> str:
    base = name.rstrip("0123456789")
    return IDS.get(base, base)


def write_table(sounds, path: str) -> None:
    """ゲームが読む一覧（SoundId ごとの録りの並びと、曲の調に合わせるか）。"""
    table = {}
    for name, (_, _, tuned, _) in sounds.items():
        entry = table.setdefault(id_of(name), {"id": id_of(name), "clips": [], "tuned": tuned})
        entry["clips"].append(name)
    with open(path, "w", encoding="utf-8") as f:
        json.dump({"sounds": list(table.values())}, f, ensure_ascii=False, indent=1)
        f.write("\n")


def old(names, out: str) -> None:
    from sounds.menu_se import SOUNDS
    for name, build in SOUNDS.items():
        if not names or any(name.startswith(n) for n in names):
            mix.write(os.path.join(out, name + ".wav"), build())


def main() -> None:
    parser = argparse.ArgumentParser(description="AIRERAGE の効果音を書き出す")
    parser.add_argument("names", nargs="*", help="書き出す音の名前の先頭（省くと全部）")
    parser.add_argument("--out", default=os.path.join(HERE, "out", "se"))
    parser.add_argument("--install", action="store_true", help="ゲームのフォルダへ入れる")
    parser.add_argument("--old", action="store_true", help="前の案（sounds/menu_se.py）を書き出す")
    args = parser.parse_args()
    out = GAME if args.install else args.out
    os.makedirs(out, exist_ok=True)
    if args.old:
        old(args.names, args.out)
        return
    sounds = recipes()
    for name, (build, level, tuned, hit) in sounds.items():
        if args.names and not any(name.startswith(n) for n in args.names):
            continue
        if level is None:
            mix.write(os.path.join(out, name + ".wav"), build())
            print(f"{name:20s} 前の音のまま", flush=True)
            continue
        a = foley.finish(build(), level)
        sf.write(os.path.join(out, name + ".wav"), a, foley.SR, subtype="PCM_16")
        print(f"{name:20s} {len(a) / foley.SR:5.2f} 秒  大きさ {foley.loudness(a):6.1f}  山 {foley.peak_index(a) / foley.SR * 1000:4.0f} ms（当たる瞬間 {hit * 1000:4.0f} ms）", flush=True)
    if args.install:
        write_table(sounds, os.path.join(out, "se.json"))


if __name__ == "__main__":
    main()
