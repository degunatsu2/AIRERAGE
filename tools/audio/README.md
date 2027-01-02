# tools/audio — BGM と効果音を「コードで書いた楽譜」から書き出す

計画と進捗は `docs/18_audio_plan.md`。ここは使い方だけ。

## 導入（クラウドのセッション・Linux）

```bash
bash tools/audio/install_audio_tools.sh        # 何度実行してもよい。音源は合わせて約 5GB（/opt/airerage-audio）
bash tools/audio/install_audio_tools.sh --se   # 効果音だけを作り直すとき（曲の音源の約 5GB を取らない）
```

入るもの: Surge XT 1.3.4（シンセ）、Dexed 0.9.8（DX7）、Dragonfly Reverb（残響）、sox・ffmpeg、Python の仮想環境
（`/opt/airerage-audio`。DawDreamer・pedalboard・pyloudnorm ほか。版は `requirements.txt`）、音源 4 つ
（Virtuosity Drums・Unruly Drums（シンバルとハイハットだけ）・Black And Blue Basses は CC0、jRhodes3d は「音楽を作るのに使うのは自由」）。音源は曲の書き出しにだけ使い、
ゲームには入れない（入るのは書き出した音だけ）。効果音の素材は VCSL・Sonic Pi の samples・Kenney の interface sounds（どれも CC0）で、
重ねて加工してから使う。

## 効果音（2026-12-25 から。`docs/18` 4.22）

```bash
cd tools/audio
/opt/airerage-audio/bin/python render_se.py UiConfirm Hit   # 名前の先頭で選んで out/se へ書き出す（聞き比べ・測る用）
/opt/airerage-audio/bin/python render_se.py --install       # 全部をゲームの Assets/_Project/Audio/Se へ入れ、一覧 se.json を書く（約 25 秒）
```

`--install` の後は、Unity のメニュー「Airerage/効果音の一覧を作り直す」（`SoundBankBuilder.Build`。バッチモードの `-executeMethod` でもよい）で、
ゲームが使う一覧 `Resources/Audio/SoundBank.asset` を作り直す。`SoundId` を足したときも、番号がずれるので作り直す。

音の足し方:

1. `sounds/match.py`（試合・タイトル）か `sounds/menu.py`（メニュー）に、作る関数と `SOUNDS` の 1 行（大きさ・曲の調に合わせるか・絵が当たる瞬間の秒）を足す。
2. `SoundId` と、合成の代わりの音（`ProceduralAudio.Synthesize`）と、サウンドテストの一覧（`SoundTestCatalog`）に足す。
3. 名前の終わりに 1・2・3 を付けた録りは、同じ音の別の録りになり、続けて同じ録りは鳴らない。
4. 音の高さのある音は、C・D・E・G・A だけで作る（鳴っている曲の調へ、ゲームがずらす）。

## 曲の書き出し

```bash
/opt/airerage-audio/bin/python tools/audio/render.py athletic          # ステージ ATHLETIC の BGM
/opt/airerage-audio/bin/python tools/audio/render.py athletic --rush   # 残り 1 分の版
/opt/airerage-audio/bin/python tools/audio/render.py athletic --stems  # 楽器ごとの音も書き出す
```

出力は `tools/audio/out/`（Git には入れない）: `<曲>_preview.wav`（試聴用。前奏＋本体＋少し、最後をフェードアウト）、
`<曲>_intro.ogg`（前奏。1 回だけ鳴らす）、`<曲>_loop.ogg`（本体。くり返す。つなぎ目なし）。楽器ごとの書き出しは
`out/cache/` に残し、音の並びが変わらない楽器は次から使い回す（混ぜ方だけ変えたときは速い）。

## 曲のループのタグ（Suno などで作った曲）

```bash
/opt/airerage-audio/bin/python tools/audio/music_loop.py 入力.ogg 出力.ogg               # 頭の無音を切り、くり返しの波形からループを作る
/opt/airerage-audio/bin/python tools/audio/music_loop.py 入力.ogg 出力.ogg --keep-tags   # タグ付きの曲の頭の無音だけを切る（ループの位置は同じ）
```

ループのタグはこちらで付ける（2026-10-27。`docs/18` 4.6）。
曲の後ろが前のくり返し（同じ波形がもう一度入っている）になっている曲に使う。頭の無音を切り、くり返しの周期をサンプルの単位で決め、
つなぎ目の差がいちばん小さい所をループの始まりにして、1 周の所で曲を終える（終わりの 30ms は始まりの直前の音へ重ねる）。
Vorbis の品質 10 で書き出し、LOOPSTART・LOOPLENGTH（そのファイルのサンプリング周波数の単位）を付ける。読み直して長さ・タグ・
つなぎ目の段差を表示する（`docs/18` 4.4、6 章）。

## 構成

| ファイル | 内容 |
|---|---|
| `airerage_audio/notation.py` | 旋律の書き方（`"e5:4 f#5:2 r:2 | ..."`。長さは 16 分音符の数、`|` で小節の長さを検査） |
| `airerage_audio/theory.py` | 和音の記号（`C#m9`、`B/D#` など）と声部の配置 |
| `airerage_audio/arrange.py` | 進行、ドラムのパターン、ベースの型、伴奏のリズム、パッド、アルペジオ、揺らぎ |
| `airerage_audio/sampler.py` | 録音された音源を鳴らす（ドラム・ベース・ローズ） |
| `airerage_audio/synth.py` | Surge XT を画面なしで鳴らす（音色の読み込み、MIDI のビブラート） |
| `airerage_audio/mix.py` | エフェクト、ラウドネス、残響、仕上げ（-16 LUFS、真のピーク -1 dBTP 以下）、書き出し |
| `airerage_audio/song.py` | 曲を書き出す（前奏＋本体 2 回を鳴らして 2 回目を切り出し、つなぎ目のないループにする。場面ごとの強弱） |
| `airerage_audio/sfx.py` | 前の効果音の部品（低いドン、帯域が動くノイズ） |
| `airerage_audio/foley.py` | 今の効果音の部品（録音の読み込みと切り出し、風、弦、ガラス、低いドン、包絡、残響、仕上げの大きさ） |
| `songs/` | 曲の楽譜（1 曲 1 ファイル） |
| `sounds/palette.py` | 効果音の材料（ワイヤー・錠・風・結晶・体・コイン）。どの音もここから組む |
| `sounds/menu.py`・`sounds/match.py` | 効果音の定義（メニュー／試合とタイトル）。`menu_se.py` は 2026-11-07 の案 |

耳では確かめられないので、書き出すたびにラウドネス・真のピーク・オクターブごとの強さを表示する。曲の聞こえ方はユーザーに確かめてもらう。
