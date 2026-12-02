# 秋の森の葉の絵

| ファイル | 中身 |
|---|---|
| `AutumnLeafAtlas.png` | 樹冠の葉の房（2 × 2。赤・橙・黄・緑）。樹冠・奥の木・茂みの葉の板に貼る（`Editor/Stages/ForestFoliage`） |
| `AutumnLeafSingles.png` | 1 枚ずつの葉（2 × 2。赤・橙・黄・茶）。地面に散る葉と舞い散る葉 |

どちらも `tools/assets/leaf_atlas.py --scans <フォルダ> AutumnLeafAtlas.png AutumnLeafSingles.png` が作る。葉は実写の落ち葉の絵
（OpenGameArt「50 dry leaf textures」、https://opengameart.org/content/50-dry-leaf-textures 。ライセンスは CC0 1.0
〈https://creativecommons.org/publicdomain/zero/1.0/ 。商用も改変も自由で、出典の表示もいらない〉）。元の zip は
`ThirdParty/Inbox/50_dry_leaf_textures.zip`（2026-12-02 にユーザーが調達）。取り出したフォルダ `50_dry_leaf_textures/` を `--scans` に渡す。
