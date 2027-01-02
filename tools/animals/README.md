# 動物の 3D モデル（tools/animals）

秋の森のカワウソ・ニホンジカ・アオサギと、木の実（オニグルミ）を、Python と Blender（4.0。背面実行）のスクリプトだけで作る道具（`docs/16` 6.33）。
画像生成と配布モデルは使っていない。Python には `numpy`・`scipy`・`scikit-image`・`Pillow` が要る（プロジェクトの依存には足さない）。

| ファイル | 役割 |
|---|---|
| `sculpt.py` | 粘土の道具: 管と玉をなめらかにつなぎ（距離の関数の、なだらかな最小）、面を取り出す。骨の重みと毛の向きも同じ形から決める |
| `deer.py`・`otter.py`・`heron.py`・`nut.py` | 1 種類ずつの設計。骨の位置・体の断面・目と耳と角・毛の流れと長さ・色。**寸法はすべてここ**（m。+X が前、+Y が左、+Z が上） |
| `carve.py` → `mesh.py` | 彫る → 面を減らして、絵の置き場所を決める |
| `paint.py` | 毛を 1 本ずつ、流れに沿って塗る。くぼみの影・つや・毛の長さの絵も作る。アオサギは羽 1 枚ずつの絵も |
| `rig.py` | 骨を入れ、皮の上に毛の層を 9 枚重ねて FBX を書く（`bones.py` が設計のファイルから骨を読む） |
| `strand.py` | 毛の粒の絵（毛の層のどこが毛で、どこが透けるか。3 匹で共通） |
| `check.py` | 下見（粘土のまま・絵を貼って） |
| `build.sh` | 上の順に全部動かして、Unity のフォルダへ写す |

## 作り直す手順

```bash
W=作業フォルダ; PY=~/.cache/airerage-model/venv/bin/python       # docs/27 4.1 の setup.sh が入れる Python
bash tools/animals/build.sh deer $W/deer $PY                     # 鹿 約 2 分、カワウソ 約 2 分、アオサギ 約 1 分、木の実 30 秒
bash tools/animals/build.sh deer $W/deer $PY paint               # 色だけ直したとき（形はそのまま）
```

下見（網のまま ／ 絵を貼って。向きは `side`・`front34`・`front`・`back34`・`top`・`head`・`headside`・`headfront`・`foot`・`under`）:

```bash
blender -b -noaudio -P tools/animals/check.py -- $W/deer/mesh.npz $W/deer/look side,front34
blender -b -noaudio -P tools/animals/check.py -- $W/deer/mesh.npz $W/deer/look side,head $W/deer/out/T_Deer_Base.png
```

Unity では `Airerage.Editor.Characters.AnimalModelBuilder.Build` が材質とプレハブを作る。シーンは、環境変数 `AIRERAGE_BUILD_STAGES=Forest` で
`Airerage.Editor.Stages.StageSceneBuilder.BuildNamed`。見た目は `UiSnapshot.CaptureAnimals`（`AIRERAGE_SNAPSHOT_SET=stage` なら、ステージの中の動き）。

## 新しい動物を足すとき

1. 実物の体の寸法と写真を調べ、`deer.py` を手本に設計のファイルを書く（`BONES`・`sculpt()`・`extras()`・`flow()`・`fur()`・`paint()`）。
2. 粘土の下見で、横の輪郭を写真と比べる（`tools/characters/kit/refcheck.py compare`。`docs/27` 4.6）。**絵を塗る前に、形を合わせ終える。**
3. `build.sh` の表に、面の数を足す。
