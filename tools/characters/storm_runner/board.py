"""撮った画像と参考の絵を、名前入りの確認画像（JPEG）にまとめる（docs/26）。
python3 board.py 撮った画像のフォルダ 参考の絵のフォルダ 出力フォルダ [ターンテーブル動画のコマのフォルダ [Unity の撮影のフォルダ [前の版を撮ったフォルダ]]]

撮った画像の名前は build.py の SHOTS（ポーズは「名前_向き」、表情は「face_名前_expr」）。動画のコマ（turn_0.png 〜 turn_315.png）を渡すと、
参考の 8 方向の一覧 contact_sheet.jpg と、モデルと並べた compare_turntable.jpg も作る。
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

FONTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'Assets', '_Project', 'Resources', 'Fonts')
INK, PAPER, SOFT = (24, 27, 31), (147, 160, 158), (58, 66, 68)
ANGLES = [(0, '正面'), (45, '左斜め前'), (90, '左'), (135, '左斜め後ろ'), (180, '背面'), (225, '右斜め後ろ'), (270, '右'), (315, '右斜め前')]
POSES = [('1_A', 'p0', '1  A ポーズ'), ('2_arms_horizontal', 'p0', '2  腕を水平'), ('3_elbow_bend', 'p45', '3  肘を曲げる'), ('4_wrist_bend', 'p45', '4  手首を曲げる・拳'),
         ('5_hip_bend', 'p45', '5  股関節を曲げる'), ('6_deep_knee', 'p45', '6  深くしゃがむ'), ('7_leg_forward', 'p45', '7  足を前へ'), ('8_toe_point', 'p90', '8  つま先を伸ばす'),
         ('9_twist', 'p45', '9  上半身をひねる'), ('run', 'p90', '走る（おまけ）'), ('arms_up', 'q0', '腕を上げる'), ('arms_up', 'q45', '腕を上げる（斜め）'), ('arms_front', 'p45', '腕を前後に振る')]
FACES = [('smile', '笑顔（立ち絵） smile'), ('neutral', '基本 neutral'), ('blink', 'まばたき blink'), ('wink', 'ウインク wink'),
         ('happy', '喜 happy'), ('angry', '怒 angry'), ('sad', '哀 sad'), ('relaxed', 'おだやか relaxed'),
         ('surprised', '驚き surprised'), ('A', 'あ aa'), ('I', 'い ih'), ('U', 'う ou'), ('E', 'え ee'), ('O', 'お oh')]
GAZE = [('look_side', 'expr', '目を横へ'), ('look_side', 'expr40', '目を横へ（斜め）'), ('look_up', 'expr', '目を上へ'), ('look_up', 'expr40', '目を上へ（斜め）')]
# 作り直す前と後: 名前 → (画像, 全身の画像から切り出す所。上の端の高さの割合。None は画像の全体)
BEFORE = [('全身の脚', 't0', .42), ('脚（横）', 't90', .42), ('顔（斜め）', 'face34', None), ('顔（横）', 'faceside', None),
          ('目（ほぼ横）', 'eye60', None), ('手のひら', 'volar', None), ('上着のしわ', 'up34', None), ('上着のしわ（後ろ）', 'up150', None)]
DETAILS = [('face34', '顔（斜め）'), ('faceside', '顔（左）'), ('h45', '髪（左斜め前）'), ('h180', '髪（後ろ）'), ('up34', '上着（斜め前）'), ('up150', '上着（斜め後ろ）'),
           ('hips', 'ショーツ・インナー'), ('hipsback', 'ショーツ（斜め後ろ）'), ('shoe', '靴（斜め前）'), ('shoeside', '靴（外側）'), ('shoein', '靴（内側）'), ('shoeback', '靴（斜め後ろ）'), ('hand', '手の甲'), ('palm', '手のひら'), ('eye', '目'), ('refshoe', '靴（立ち絵と同じカメラ）')]


def font(size, bold=True):
    return ImageFont.truetype(os.path.join(FONTS, 'MPLUS1-ExtraBold.ttf' if bold else 'MPLUS1-Regular.ttf'), size)


def board(path, title, note, cells, cols, width):
    """cells = [(画像, 名前)]。どの画像も、いちばん横長の画像の縦横比に真ん中で切りそろえて並べる。"""
    h = min(im.height * width // im.width for im, _ in cells)
    rows = (len(cells) + cols - 1) // cols
    m, top, cap = 28, 132, 52
    out = Image.new('RGB', (cols * width + (cols + 1) * m, top + rows * (h + cap + m)), PAPER)
    d = ImageDraw.Draw(out)
    d.rectangle((0, 0, out.width, top - m), fill=INK)
    d.text((m, 12), title, font=font(42), fill='white')
    d.text((m, 66), note, font=font(22, False), fill=(200, 208, 212))
    for i, (im, name) in enumerate(cells):
        x, y = m + (i % cols) * (width + m), top + (i // cols) * (h + cap + m)
        im = im.resize((width, im.height * width // im.width), Image.LANCZOS)
        out.paste(im.crop((0, (im.height - h) // 2, width, (im.height - h) // 2 + h)), (x, y))
        d.rectangle((x, y + h, x + width, y + h + cap - 8), fill=SOFT)
        d.text((x + 14, y + h + 5), name, font=font(24), fill='white')
    out.save(path, quality=90, subsampling=0)
    print(path, out.size)


def main():
    shots, ref, out = sys.argv[1:4]
    os.makedirs(out, exist_ok=True)
    im = lambda n: Image.open(os.path.join(shots, n + '.png')).convert('RGB')
    r = lambda n: Image.open(os.path.join(ref, n + '.png')).convert('RGB')
    go = lambda name, *a: board(os.path.join(out, name + '.jpg'), *a)
    go('turnaround', 'STORM RUNNER 8 方向', '身長 160 cm。トゥーン調の材質と輪郭線つき', [(im(f't{a}'), n) for a, n in ANGLES], 4, 620)
    go('compare_illustration', '立ち絵との比較', '同じカメラ（正面 3.9 m）で撮ったもの。左右の足と手の置き方は、動かしやすいように左右対称にした', [(r('illustration'), '立ち絵（参考）'), (im('ref'), '3D モデル')], 2, 1100)
    go('compare_face', 'フェイスアップとの比較', '左が参考、右が 3D モデル', [(r('face'), 'フェイスアップ（参考）'), (im('face'), '3D モデル')], 2, 1000)
    go('details', '細部', '光は左上の手前から 1 つ', [(im(n), t) for n, t in DETAILS], 4, 640)
    go('poses', '確認のポーズ', '骨だけで曲げた。補正の形は使っていない', [(im(f'{p}_{s}'), n) for p, s, n in POSES], 5, 520)
    go('expressions', '表情', 'シェイプキーの組み合わせ。英字は VRM の表情の名前。最後の 4 枚は目の骨だけを動かした', [(im(f'face_{n}_expr'), t) for n, t in FACES] + [(im(f'{p}_{s}'), t) for p, s, t in GAZE], 6, 480)
    if len(sys.argv) > 4:
        v = lambda a: Image.open(os.path.join(sys.argv[4], f'turn_{a}.png')).convert('RGB')
        board(os.path.join(ref, 'contact_sheet.jpg'), 'ターンテーブル動画の 8 方向', '角度は、同じ向きに見えるコマから選んだおおよその値', [(v(a), n) for a, n in ANGLES], 4, 620)
        cells = []
        for a, n in ANGLES[:5]:
            cells.append((v(a), n + '（動画）'))
        cells += [(im(f't{a}'), n + '（3D モデル）') for a, n in ANGLES[:5]]
        go('compare_turntable', 'ターンテーブル動画との比較', '胸のロゴ・ショーツの「06」・靴のかかとの白線は、動画だけにあるので入れていない（立ち絵を優先）', cells, 5, 560)

    if len(sys.argv) > 5:
        u = lambda n: Image.open(os.path.join(sys.argv[5], f'StormRunner_{n}.png')).convert('RGB')
        both = lambda shots: [(u(f'{t}_{n}'), f'{d}・{c}') for t, d in (('Day', '昼'), ('Night', '夜')) for n, c in shots]
        note = 'ゲームのステージの光（上は昼、下は夜のビル街）で撮った'
        go('unity', 'Unity での見た目', note, both((('Front', '正面'), ('Quarter', '斜め'), ('Side', '横'), ('Run', '走る'), ('ArmsUp', '腕を上げる'), ('CrouchSide', 'しゃがむ'))), 6, 520)
        go('unity_face', 'Unity での顔', note, both((('Face', '正面'), ('FaceQuarter', '斜め'), ('FaceSide', '横'), ('Look', '目を横へ'), ('Joy', '喜び'), ('Angry', '怒り'), ('Sad', '悲しみ'), ('Talk', 'あ'))), 8, 440)
    if len(sys.argv) > 6:
        old = lambda n: Image.open(os.path.join(sys.argv[6], n + '.png')).convert('RGB')
        cut = lambda q, at: q if at is None else q.crop((0, int(q.height * at), q.width, int(q.height * at) + q.width * 46 // 56))      # 目の画像と同じ縦横比に
        go('before_after', '直す前と後（2026-12-25 の 6 回目）', '上が前の版、下が今の版。同じカメラで撮った', [(cut(old(n), at), t + '・前') for t, n, at in BEFORE] + [(cut(im(n), at), t + '・後') for t, n, at in BEFORE], len(BEFORE), 460)


if __name__ == '__main__':
    main()
