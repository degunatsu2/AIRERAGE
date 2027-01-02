# コインの導線（tools/coins）

ステージのコインの置き場所を、**本物のシミュレーションでキャラクターを動かした軌道**から作る道具（`docs/16` 6.32）。

1. `routes/Stage_*.txt` に、動き（走る・跳ぶ・ワイヤー・ギミック）の台本を書く。
2. 道具が Core の `SimWorld` で STANDARD のキャラクターをそのとおりに動かす。
3. 通った軌道の上に、同じ間隔でコインを置く。台本の印の所を 3 枚・赤い 20 枚にする。
4. 地形の中・拠点の輪の中・ほかのコインに近すぎる・左右の撃破の線に近い所を検査し、`Editor/Stages/StageCoins.cs` に表を書く。

## 使い方

```bash
# 1 つのステージを動かして、地図の絵を Logs/CoinRoutes/ に描く
bash tools/coins/build.sh plan Stage_Lab
# 全ステージの表（StageCoins.cs）を書く
bash tools/coins/build.sh
# シーンのコインを差し替える
Unity -batchmode -nographics -quit -projectPath . -executeMethod Airerage.Editor.FlowSceneBuilder.RefreshCoins
```

- 足場・アンカー・ギミック・拠点を変えたら、先に `-executeMethod Airerage.Editor.StageGeometryExport.Export` で `Logs/StageGeometry/` を書き直す。
- コインを大きく置き直したら、タイムアタックの前の記録と比べられない。`TimeAttackRecord.CurrentCourse` を 1 増やし、
  `Online/Leaderboards` の `.lb` の名前の番号も変える。

## 台本の書き方

```
mirror 0                      この先の導線は x = 0 で左右に写して、両側に置く（mirror off で終わる）
line 棚から外へ                導線の名前
run -38,8.5 R@x-36 ( JR@apex W(-28,16)U@y15 JL@land ) | 2.7 3@-32,14 R@-28,18
    始める位置  前の動き （コインを置く動き）          | 間隔(m)  印（3 枚・赤い 20 枚。いちばん近いコインが変わる）
row 0,3 0,20 | 2.8 R@0,20     動かさずに、折れ線の上に置く（梯子・昇降台・川の底など）
```

- 動き 1 つは「押すキー」＋「いつまで」。キーは `L` `R` `U` `D` `J`（ジャンプ）`N`（何も押さない）`W(x,y)`（ワイヤーを x,y へ）。
  いつまでかは `:12`（ティック）か `@x12` `@y5`（そこを越えるまで）`@land` `@apex` `@air` `@wall`。
- `hop(x,y)` は x,y へ跳ぶ、`to(x,y)` は x,y へ着地するまで動く。始める位置に速さを付けるときは `run x,y,vx,vy`。
- `-@x,y` はそこに置かない。`#` の後は説明。
