"""撮った画像を、名前入りの確認画像（JPEG）にまとめる（docs/25）。
python3 board.py 撮った画像のフォルダ 出力フォルダ

- views.jpg（正面・側面・背面・斜め前）、colors.jpg（共鳴の色違い）、details.jpg（核・門・裏のレール・斜め後ろ）、parts.jpg（部品の分かれ方）、
  wear.jpg（装着テスト）、adapters.jpg（仮のアダプター）。1 枚ずつの画像も JPEG にして single/ に置く。
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "Assets", "_Project", "Resources", "Fonts")
INK, PAPER, SOFT = (24, 27, 31), (139, 143, 148), (52, 57, 63)
BOARDS = {
    "views": (4, 900, "ストックホルダー 共通本体", "幅 66.0 × 高さ 82.7 × 厚み 23.9 mm", [("v_front", "正面"), ("v_side", "側面（右）"), ("v_back", "背面"), ("v_quarter", "斜め前")]),
    "colors": (3, 760, "共鳴の色違い", "変えたのは色 1 つだけ（形・金属の色・絵は同じ）",
               [("c_quarter_blue", "青（仮の標準）"), ("c_quarter_red", "赤"), ("c_quarter_yellow", "黄"), ("c_quarter_green", "緑"), ("c_quarter_violet", "紫"), ("c_quarter_orange", "橙")]),
    "details": (2, 1200, "細部", "核の窓・ねじ込み式の門・裏の共通マウント", [("v_core", "共鳴コア"), ("v_gate_open", "門を開いたところ"), ("v_mount", "裏のレール（あり溝・ねじ穴・端子）"), ("v_back_quarter", "斜め後ろ")]),
    "wear": (4, 900, "装着テスト（位置とアダプターは仮）", "同じ本体を、共通の受け金具で 3 か所に付けた。人体は身長約 180 cm の模型", [("w_wear", "全体"), ("w_wear_chest", "胸"), ("w_wear_waist", "腰"), ("w_wear_wrist", "手首")]),
    "adapters": (3, 800, "仮のアダプター", "どれも同じ受け金具で、裏のレールに上から差し込む", [("a_adapter_wrist", "手首・前腕"), ("a_adapter_waist", "腰のベルト"), ("a_adapter_chest", "胸の帯")]),
}
PARTS = ("部品の分かれ方", "左から SH_Back_Mount・SH_Details・SH_Core_Housing・SH_Body_Frame と SH_Lock_Gate・\nSH_Accent_Line・SH_Hinge・SH_Core_Inner・SH_Accent_Ring・SH_Core_Glass")


def font(size, bold=True):
    return ImageFont.truetype(os.path.join(FONTS, "MPLUS1-ExtraBold.ttf" if bold else "MPLUS1-Regular.ttf"), size)


def head(im, title, note):
    d = ImageDraw.Draw(im)
    d.text((48, 34), title, INK, font(46))
    d.text((48, 98), note, SOFT, font(26, False))
    return d


def board(src, out, name, columns, cell, title, note, items):
    rows = -(-len(items) // columns)
    im = Image.new("RGB", (columns * cell, 150 + rows * cell), PAPER)
    for i, (file, label) in enumerate(items):
        x, y = i % columns * cell, 150 + i // columns * cell
        im.paste(Image.open(os.path.join(src, file + ".png")).convert("RGB").resize((cell, cell), Image.LANCZOS), (x, y))
        ImageDraw.Draw(im).text((x + 48, y + cell - 62), label, INK, font(32))
    head(im, title, note)
    im.save(os.path.join(out, name + ".jpg"), quality=92, subsampling=0)


def main(src, out):
    os.makedirs(os.path.join(out, "single"), exist_ok=True)
    for name, (columns, cell, title, note, items) in BOARDS.items():
        board(src, out, name, columns, cell, title, note, items)
    wide = Image.open(os.path.join(src, "v_parts.png")).convert("RGB")
    w = wide.width
    wide = wide.crop((0, w // 5, w, w - w // 5))
    im = Image.new("RGB", (wide.width, wide.height + 170), PAPER)
    im.paste(wide, (0, 170))
    head(im, *PARTS)
    im.save(os.path.join(out, "parts.jpg"), quality=92, subsampling=0)
    for f in sorted(os.listdir(src)):
        if f.endswith(".png"):
            Image.open(os.path.join(src, f)).convert("RGB").save(os.path.join(out, "single", f[:-4] + ".jpg"), quality=92, subsampling=0)


if __name__ == "__main__":
    main(*sys.argv[1:3])
