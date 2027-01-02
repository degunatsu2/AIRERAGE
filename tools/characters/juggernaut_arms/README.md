# JUGGERNAUT の砲弾・地雷・ヘリコプター（tools/characters/juggernaut_arms）

空中横の砲弾・フラックの砲弾・地雷・メーデーの重輸送ヘリコプターを作る道具（`docs/13` 3.42）。戦車（`../juggernaut/`）と同じ流れと、同じ 4 枚の絵。

```bash
W=作業フォルダ
blender -b -noaudio --python-exit-code 1 -P tools/characters/juggernaut_arms/bake.py -- $W 2048 24
blender -b -noaudio --python-exit-code 1 -P tools/characters/juggernaut_arms/export.py -- $W $W/JuggernautArms.fbx
python3 tools/characters/juggernaut_arms/paint.py $W $W
cp $W/JuggernautArms.fbx $W/JuggernautArms_*.png Assets/_Project/Models/Characters/JuggernautArms/
```

- 形と寸法は `design.py`。下見は `render.py`（`shells`・`mine`・`heli`。`SILHOUETTE=1` で影絵にして、`../kit/refcheck.py compare` で写真の輪郭と比べる）。
- Unity では `Airerage.Editor.Characters.JuggernautArmsBuilder.Build` がプレハブを作る。シーンは `FlowSceneBuilder.BuildCharacterScenes`。
  見た目は `UiSnapshot.CaptureArms`。
- ローターの中心・吊り具・地雷の足の付け根の位置は、`JuggernautArmsBuilder` と `CarrierHelicopterView` にも同じ値がある。片方を変えたら、もう片方も合わせる。
