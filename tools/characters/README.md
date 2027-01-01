# キャラクターの 3D モデル（tools/characters）

キャラクターの形・絵・FBX を、Blender（4.0。背面実行）と Python のスクリプトだけで作る道具（`docs/13` 3.37）。画像生成や配布モデルは使っていない。動物は [`../animals`](../animals/README.md)。

| ファイル | 役割 |
|---|---|
| `modelkit.py` | 形の道具（面取り・加重法線・回転体・凸包・ボルト・部品の登録と左右の写し） |
| `bakekit.py` | 高精度の形から、位置・法線・遮蔽・角・くぼみを絵に焼く |
| `paintkit.py` | 絵を塗る道具（雑音・文字・なじませ・法線の合成） |
| `juggernaut/design.py` | 戦車の形。寸法はすべてここ（メートル。+X が前、+Z が上） |
| `juggernaut/bake.py` → `paint.py` | 焼く → 塗る（Base・Paint・Mask・Normal の 4 枚、2048 四方） |
| `juggernaut/render.py`・`look.py` | 形だけの下見・絵を貼った下見 |
| `juggernaut/export.py` | FBX を書く（履帯と車輪の動きは UV1〜3 に入れる） |
| `juggernaut_arms/` | JUGGERNAUT の砲弾・地雷・ヘリコプター。使い方は [`juggernaut_arms/README.md`](juggernaut_arms/README.md) |
| `storm_runner/` | STORM RUNNER（人型・アニメ調。Blender 4.5 LTS）。使い方は [`storm_runner/README.md`](storm_runner/README.md) |
| `kit/` | **人型を作るときの道具**（道具を入れる `setup.sh`、写す・撮る・測る・書き出すをまとめた `model.sh`、資料を測れる形にする `frames.py`、**写真と輪郭を比べる `refcheck.py`**〈OpenCV。乗り物や動物にも使う〉）。命令の一覧は [`docs/27`](../../docs/27_character_modeling_guide.md) 4 章 |

**人型を新しく作るときは、先に [`docs/27`](../../docs/27_character_modeling_guide.md) を読む。**

## 作り直す手順（JUGGERNAUT）

```bash
W=作業フォルダ
blender -b -noaudio --python-exit-code 1 -P tools/characters/juggernaut/bake.py -- $W 2048 32     # 約 40 秒
python3 tools/characters/juggernaut/paint.py $W $W/tex                                             # 約 50 秒
blender -b -noaudio --python-exit-code 1 -P tools/characters/juggernaut/export.py -- $W $W/Juggernaut.fbx
cp $W/Juggernaut.fbx $W/tex/*.png Assets/_Project/Models/Characters/Juggernaut/
```

Unity では `Airerage.Editor.Characters.JuggernautModelBuilder.Build` がプレハブを作る。部品の親子を変えたときは
`FlowSceneBuilder.BuildCharacterScenes`（キャラクターのいる全シーン）。見た目は `UiSnapshot.CaptureTank` と
`JuggernautPoseSnapshotTests`（PlayMode。描画が要るので xvfb-run と -force-glcore）で撮る。

## 決まり（JUGGERNAUT）

- 塗装の色は絵に焼かない。`Juggernaut_Paint.png` の R・G・B・A が、主の色・迷彩の色・印の色・プレイヤーの色の場所で、色はシェーダー
  `Airerage/CharacterLit` が塗る（色違いとプレイヤーの色のため）。
- 当たりの大きさ・砲弾の出る高さ・地上技の砲の先の判定に、形を合わせる（`JuggernautModelTests` が砲口の位置を確かめる）。
