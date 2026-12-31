# STORM RUNNER の 3D モデル（tools/characters/storm_runner）

形・絵・骨・表情・動きを、スクリプトだけで作る道具。設計と仮に決めたことは `docs/26`、作り方の決まりと数字は `docs/27`。Blender は **4.5 LTS**、Python は numpy・OpenCV・Pillow。
書き出し（`export.py`）には、Blender の追加の道具 **VRM Add-on for Blender**（saturday06、4.10.7 で確認。<https://github.com/saturday06/VRM-Addon-for-Blender>）も要る。
画面のない所では、アドオンのフォルダ `io_scene_vrm` を `<フォルダ>/addons/` に置き、`BLENDER_USER_SCRIPTS=<フォルダ>` を付けて動かす。
座標は x = 本人の左、y = 後ろ、z = 上（メートル）。立ち絵（1280 × 1920）の画素と座標は、`srkit.py` の透視カメラで結び付けている。

| ファイル | 役割 |
|---|---|
| `srkit.py` | 共通の道具（曲線・網・立ち絵の画素と座標の変換） |
| `head.py`・`eyes.py`・`hair.py` | 顔・首・表情 ／ 目・まつげ・眉・口の中 ／ 髪 |
| `jacket.py`・`bottoms.py`・`limbs.py`・`handmesh.py`・`shoes.py` | 上着と T シャツ ／ ショーツと靴下 ／ 脚と手の置き方 ／ 手の網 ／ 靴 |
| `rig.py` | 骨・重み・確認の姿勢・表情の組み合わせ |
| `balance.py` | 頭と靴の大きさ、頭のてっぺんの高さ、全体の身長（`HEIGHT`）を、近年の 3D モデルの比率へ合わせる（形と絵を作った後に、まとめて縮める） |
| `canvas.py`・`bake.py` | 絵を描く道具・網の UV から画素ごとの位置を求める道具 |
| `cloth.py` | 服の絵の道具（しわ `Folds`、2 枚組の絵 `Sheet`、画素の密度に合わせたふち `texel`・`band`） |
| `paint_face.py`・`paint_hair.py`・`paint_clothes.py`・`paint_jacket.py` | 絵を描く（`textures/` へ。Git には入れない）。上着は `paint_clothes.py` から `paint_jacket.py` を呼ぶ |
| `scene.py` | Blender の材質・輪郭線・光・カメラ |
| `build.py` | 組み立てて撮る（試すときに使う） |
| `export.py` | FBX・`.blend`・VRM を書き出す |
| `vrm.py` | VRM の設定（MToon の材質・表情の割り当て・視線・揺れ・すその連動・使い方の決まり）と、書き出した VRM の検査 |
| `gear.py`・`gearkit.py`・`paint_gear.py` | 小物 180 部品（`docs/26` 9 章）: 形と場所 ／ 体の面に沿わせる道具 ／ 絵（`T_SR_Gear_*`）。体とは別の FBX `StormRunnerGear.fbx` |
| `anklet.py` | **使っていない**（2026-12-26 から、左脚のストックホルダーは `gear.py` の装着具が持つ）。左足首の帯（ストックホルダーを付ける。網・絵・取り付けの目印 `SOCKET_StockHolder`）。`blender -b -P anklet.py -- 出力 [確認の絵の出力]` |
| `zones.py` | 色違いの塗り分けの絵 `T_SR_*_Zones.png`（絵を変えたら作り直す。`docs/26` 8.6） |
| `motions.py` | 動き 48 個（うち、メニューの主役の姿勢 7 個と、アニメ調の空中横 1 個。キーポーズを言葉と数字で書く。`docs/26` 8 章、書き方は `docs/27` 12.3） |
| `kit.json` | 共通の道具 `../kit` に渡す設定（体格・撮る点・確認の姿勢・突き抜けを調べる布） |
| `board.py` | 撮った画像を、名前入りの確認画像にまとめる |
| `ear_cc0.npz` | 耳の元の網（Blender Studio「Human Base Meshes」、CC0） |

## 作り直す手順

共通の道具 `../kit` を使うと、1 行で済む（Blender と VRM の道具も入れてくれる。くわしくは `docs/27` 4 章）:

```bash
bash tools/characters/kit/setup.sh                              # 初めの 1 回だけ
bash tools/characters/kit/model.sh storm_runner paint           # 絵を描く
bash tools/characters/kit/model.sh storm_runner check look1     # 仕上げの確認の一式（Logs/Models/ へ）
bash tools/characters/kit/model.sh storm_runner export          # .blend（動きも入る）・FBX・VRM・Unity の絵
bash tools/characters/kit/model.sh storm_runner gear            # 小物: 形 → 絵 → FBX → 確認の .blend と VRM（見るだけは gear look 出力 [向き…]）
bash tools/characters/kit/model.sh storm_runner motion check    # 動きを数で調べる（並べて見るのは motion strip 出力 動きの名前）
bash tools/characters/kit/model.sh storm_runner motion export   # 動きのデータ StormRunnerMotion.bytes（骨の位置を変えたら必ず）
```

1 つずつ動かすとき:

```bash
cd tools/characters/storm_runner; A=../../../Art/StormRunner; U=../../../Assets/_Project/Models/Characters/StormRunner
python3 paint_clothes.py textures; python3 paint_face.py textures; python3 paint_hair.py textures       # 合わせて数分
blender -b -noaudio --python-exit-code 1 -P export.py -- textures $A/StormRunner.blend $U/StormRunner.fbx $A/reference $A/StormRunner.vrm
cp textures/T_SR_*.png $U/Textures/
python3 zones.py                                                                                        # 色違いの塗り分け
```

Unity では、メニューの「Airerage > STORM RUNNER のモデルのプレハブを作り直す」（`StormRunnerModelBuilder`）が、見た目のプレハブと試合用のプレハブ（`StormRunnerMatch.prefab`。動き・髪の揺れ・色違い）を作り、`UiSnapshot.CaptureStormRunner` が昼と夜の
ステージの光で撮る。部品・骨・表情は `StormRunnerModelTests`、動きと髪は `HumanoidMotionTests`・`HumanoidModelViewTests` が確かめる。
試合での動きは `MotionFilmTests` で撮る（`docs/27` 12.7）。

確認画像（画面のない Linux では `xvfb-run -a` を付ける）:

```bash
blender -b -noaudio --python-exit-code 1 -P build.py -- --out $W --pose 1_A --follow --shots t0 t45 t90 t135 t180 t225 t270 t315 h45 h135 h180
blender -b -noaudio --python-exit-code 1 -P build.py -- --out $W --pose 1_A --shots ref face face34 faceside up34 up150 hips hipsback hand palm shoe shoein shoeside shoeback refshoe
blender -b -noaudio --python-exit-code 1 -P build.py -- --out $W --pose 1_A --shots eye eye60 chinlow eyelow dorsal2 volar       # 前の版との見比べ用
blender -b -noaudio --python-exit-code 1 -P build.py -- --out $W --only limbs --poses hand_rest hand_relax hand_v hand_fist --shots dorsal dorsal2 volar volar2       # 手だけ
blender -b -noaudio --python-exit-code 1 -P build.py -- --out $W --poses 1_A 2_arms_horizontal --shots p0       # 3〜7・9 と arms_front は p45、8 と run は p90、arms_up は q0 と q45
blender -b -noaudio --python-exit-code 1 -P build.py -- --out $W --faces all --shots expr
python3 board.py $W $A/reference $A/renders 動画のコマのフォルダ Unityの撮影のフォルダ 前の版を撮ったフォルダ      # 後ろの 3 つは省ける
```

`--pose 1_A` は、指をゆるく曲げた立ち絵の手で撮る（付けないと、指を伸ばした基本の姿勢）。`--follow` は、光をカメラと一緒に回す（ターンテーブル動画と同じ条件）。`SR_FAST=1` を付けて絵を描くと、粗いが速い。

## 形の判断と理由

指示書の「重大な形状判断を行った場合は、理由を README に記録する」に当たるもの。くわしくは `docs/26` の 1 章・3 章。

| 判断 | 理由 |
|---|---|
| 顔の部品の位置・目の間隔・鼻の高さ・頭と靴の大きさは、立ち絵より近年の 3D モデルの比率に合わせた | 絵では自然な間隔も、立体にすると離れて見える（ユーザーの指示） |
| **脚は立ち絵より太くした** | 立ち絵の細さは資料の指定もれ。陸上の経験者らしい脚にする（ユーザーの指示） |
| 親指の付け根を手首から離し、手のひらの側へ下げた | 手首のすぐ先・手のひらと同じ面にあると、付け根が低く見え、曲げると皮膚がゆがむ |
| 指を伸ばした形を基本にした | 動きを付けやすく、VRM の動きとも合う。立ち絵の手は姿勢 `1_A` |
| もみあげは風のない形にした | 立ち絵は風に流れた形。揺れは骨で付ける（ユーザーの指示） |
| 服の下の身体は作らない | 見えない。作るのは顔・首・手・脚の見える所だけ |

## 直すときの手がかり

- **顔**: 高さごとの断面と、目・口の画素の表（`head.py`・`eyes.py`）。横から見た鼻の下と唇は `_LIPS`、口のまわりの網の輪は `mouth_rings`（`RING_*`。口の角で面が裏返ると、VRM で桃色の点になる）。
  顔の面の奥行きは、どこからでも `skin_y`（あごを下げたときは `jaw_skin`）で求める。目・口の中・前髪も、この面に合わせて置く。
- **脚の太さ**: `limbs.py` の `_LEG`（高さごとの外・内・前・後ろのふち）と、筋肉のふくらみ `_FORM`。変えたら `bottoms.py` のショーツとスパッツも合わせる。
- **服のしわ**: 濃さと端の溶け方は `cloth.py` の `KINDS`・`fold`・`paint`。細くとがらせたり、線や濃い芯を足したりすると、切り傷に見える。布の光の向きは `srkit.py` の `soft_normals`。
- **顔の部品の高さ**: `head.py` の `EYE_DY`・`BROW_DY`・`NOSE_DY`・`MOUTH_DY`（立ち絵の画素。＋が下）。形も絵も一緒に動く。
- **目の間隔と幅**: `head.py` の `EYE_IN_H`（目頭の位置）・`EYE_WX`（幅の倍率）。目の線・まつげ・虹彩が一緒に動く。
- **頭と靴の大きさ**: `balance.py` の `HEAD`・`CROWN`・`SHOE`。
- **表情**: 口の形は `head.py` の `MOUTHS`（上の線・下の線・あごの下がり・前への突き出し・ほおの持ち上がり・線の太さ）、まぶたは `CLOSE_TOP`・`JOY`・`ANGRY_TOP` など、眉と歯と舌は
  `build.py`。組み合わせは `rig.py` の `FACES`、VRM の名前への割り当ては `vrm.py` の `EXPRESSIONS`。
- **動き**: `motions.py`。姿勢の数字を直したら `motion strip` で見て、`motion check` → `motion export` → プレハブの作り直し。判定の出るコマは `marks` の `a`（技のデータの発生に重なる）。
- **揺れ・当たり**: VRM は `vrm.py` の `PONY`・`SIDE`・`COLLIDERS`、試合は `StormRunnerModelBuilder.Match` の `Hairs`・`Bodies`（同じ値にそろえる）。
- **目**: `eyes.py` の 4 層（白目・虹彩・角膜・ハイライト）。くぼみの深さは `DISH`。まぶたのふちを目の平らな面へ寄せる幅と深さは `head.py` の `socket`・`LID`。
  上まつげは 2 つの層: 層の境目の線は `MID`、上のふちは `TOP`、手前への張り出しは `_SEC_LOW`・`_SEC_UP`。手前へ伸びる束は `TUFTS`、目尻の先は `WING`、側面は `SIDE`。色は横にだけ変える（縦に変えると、丸い棒に見える）。虹彩・まつげの絵は `paint_face.py`。`--poses look_side --shots expr` で、瞳を動かした絵を撮れる。
- **靴**: 帯と当て布の線は、立ち絵の画素（`shoes.py` の表）と、横の絵の座標（`paint_clothes.py` の `SV`）で決めている。靴下は `keep_inside` で革の内側に収める。
- **前髪と横の房の絵**: 1 本ずつ縦の帯に描く（`hair.py` の `strips`・`BANG_UV`・`SIDE_UV`）。房を足したら帯の割り付けは自動で変わるので、`paint_hair.py` を描き直す。
  光の輪の高さは `paint_hair.py` の `RING`（立ち絵の画素）、光の形は `shine`（上のふちの弧・下のふちのとがり・明るい芯）と `drips`（とがりの数と長さ）、色は `GLOW`・`CORE`。帯と割れ目の線は `plate`。
- **髪の板の形**: 断面は `hair.py` の `SEC`・`SEC_THICK`、厚みは `FLAT`、輪郭線の細さは `THIN`。
  もみあげと後ろの横髪は `side_locks` の薄い板 `panel`（左だけを書き、右は鏡にして長さを変える）。付け根は分け目の線 `RIDGE` でそろえる。
- **手**: 基本の形は、指を伸ばした `handmesh.py` の `_chain`。曲げた形は骨で作る（`rig.py` の `fingers`・`relax`・`fist`。V サインは姿勢 `hand_v`）。骨と肉のふくらみは `handmesh.py` の `_bodies`、指の太さは `_RAD`・`_RAD_T`、手首の反りは `HAND_ANG`。
  **手首と袖口**: `limbs.py` の `fit_cuff` が、袖口の中の手首を布の内側へ寄せる。効く範囲（袖口から 8 mm 先まで）を広げない。親指の付け根がつぶれる。手首や袖口（`jacket.py` の `SY`・`SD`）を変えて「押しつぶしている」と止まったら、
  手首を細くするか袖口を広げる。親指に付いて動く量は `handmesh.py` の `thumb_share`、関節の輪の置き方は `ring_u`。近くで見るときは `--shots dorsal dorsal2 volar handfront` など。
- **スパッツ**: 肌からの浮きは `bottoms.py` の `CP_GROW`、すその高さは `CP_HEM`。左右の脚で同じ絵を使う（`share`）。つやと縫い目は `paint_clothes.py` の `compression`。
- **ポニーテール**: `hair.py` の `PONY`。`I`・`O` が正面のふち、`side` が横から見た奥行き。
- **上着のしわ**: 袖の谷の位置は `paint_jacket.py` と `jacket.py` で同じ線を使う（網の節が谷に乗る）。しわ 1 本ずつの向き・幅・くっきりする側は `paint_jacket.py`。
- **影の出る境目とぼかし**: `scene.py` の `EDGE`・`SOFT`。Unity の `StormRunnerModelBuilder` の表と同じ値にする。
- **輪郭線の色**: `scene.py` の `LINES`。Unity の表 `MaterialList` の色と同じ値にする。影を落とさない部品は `NO_SHADOW`（Unity は `NoShadow`）。
- **輪郭線の太さ**: `build.py` の `LINE`。これも Unity の表と同じ値にする。部品の中での強弱は、頂点の色の R（`attrs['outline']`）。
- **両面で描く材質**: `scene.py` の `BOTH_SIDES`。Unity の `_Cull` も合わせる。
- **すその動き**: `rig.py` の `HEM` と `StormRunnerModelBuilder` の `HemFrom`・`HemTo` を同じ値にする。VRM だけの割合は `vrm.py` の `HEM_WEIGHT`。
- **肩まわりの補助の骨**: `ArmSwing.L`・`.R`（上腕の向きだけを追う）。Blender と VRM は `rig.py`・`vrm.py` の拘束、Unity は `HelperBoneFollow` の `Swing`。
- **気になる所を拡大する**: `SR_SPOT="横の角度,上の角度,x,y,z,1 m あたりの画素"` を付けて `--shots spot`。
- 面の裏表を間違えると、黒い板（輪郭線の内側）に見える。
