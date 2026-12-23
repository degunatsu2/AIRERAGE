# ストックホルダーの 3D モデル（tools/equipment/stock_holder）

全キャラクター共通の装置（`docs/25`）の形・絵・Blender のファイル・GLB・FBX を、スクリプトだけで作る道具。Blender は **4.5 LTS**（<https://download.blender.org/release/Blender4.5/>。
雑音の除去つきの公式の版）、Python は numpy と Pillow。形の道具は `tools/characters/modelkit.py`・`bakekit.py` を戦車と共有する。

| ファイル | 役割 |
|---|---|
| `design.py`（`shape.py`） | 本体の形。寸法はすべてここ（mm。+X が右、+Z が上、−Y が正面） |
| `blockout.py`・`preview.py` | 案 3 つの比較・形だけの下見 |
| `bake.py` → `paint.py` | 位置・法線・遮蔽・角を絵に焼く → 塗る |
| `adapters.py`・`studio.py` → `assemble.py` | 仮のアダプターと装着テスト・ライトとカメラ → `.blend` に組み立てる |
| `shots.py` → `board.py` | 撮る → 名前入りの確認画像にまとめる |
| `pack.py` → `export.py` | 2048 の絵と Unity 用の絵 → GLB と FBX |

## 作り直す手順

```bash
W=作業フォルダ; T=tools/equipment/stock_holder; B="blender -b -noaudio --python-exit-code 1"
$B -P $T/bake.py -- $W 4096 48                          # 焼く
python3 $T/paint.py $W $W/tex                           # 塗る（4096）
$B -P $T/assemble.py -- $W $W/tex $W/StockHolder.blend  # 組み立てる
python3 $T/pack.py $W/tex $W/tex2k 2048
blender -b $W/StockHolder.blend -noaudio --python-exit-code 1 -P $T/export.py -- $W/tex2k $W/out
blender -b $W/StockHolder.blend -noaudio --python-exit-code 1 -P $T/shots.py -- $W/r/v 48 1400 front back side quarter
python3 $T/board.py $W/r Art/StockHolder/renders        # 使う画像の名前は board.py の BOARDS
cp $W/out/StockHolder.fbx $W/tex2k/StockHolder_*.png Assets/_Project/Models/Equipment/StockHolder/
cp $W/StockHolder.blend $W/out/StockHolder.glb Art/StockHolder/
```

試すときは、焼く大きさを 1024〜2048、標本を 16〜32 にすると速い。Unity では `Airerage.Editor.Characters.StockHolderBuilder.Build` がプレハブを作り、`UiSnapshot.CaptureStockHolder` が昼と夜のステージの光で撮る。
