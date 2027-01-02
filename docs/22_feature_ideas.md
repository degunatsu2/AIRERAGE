# 22. 新要素の案（面白さ・遊びやすさ・見映え）

ユーザーの要望（2026-12-14）: ほかの対戦ゲームやゲームクリエイターの記事を参考に、AIRERAGE をもっと面白く、遊びやすく、見映え良くする
新しい要素（機能・システム・モード・UI・演出など）を、思いつく限り出す。この章は案の一覧で、まだ何も作っていない。選んでもらった案から
小さく作る（作るものは判断事項として `docs/02` に記録する）。

## 0. 読み方

- 各案に **効果**（面＝面白さ、遊＝遊びやすさ、見＝見映え、長＝長く遊べる）、**重さ**（S: 数日、M: 1〜2 週間、L: それ以上）、
  **参考**（似た仕組みのあるゲームや記事。出典は 9 章）を付けた。
- ⚠️ は、確定している基本原則（1 つのアリーナ・1 つの戦闘・1 つのスコア。CLAUDE.md）とぶつかる、または判断が要る案。
  「別モードにしない」原則があるので、モードの案は **カスタムルール（いつもの試合のルールの組み合わせ）** として出すことを推奨する。
- このゲームは **決定論的ロールバック**（入力だけを送り合う）なので、**リプレイ・ハイライト・観戦・キルカム**は入力の列を保存して
  再生するだけで作れる（容量が小さく、ずれない）。ほかのゲームより安く作れる強みとして 2 章に多めに入れた。

## 1. 調べて分かった原則（案の土台）

| 原則 | 中身 | 出典 |
|---|---|---|
| 分かりやすさと奥深さの両立 | TowerFall は「一目で分かる読みやすさ」と「くせになる奥深さ」を両立させた。ルールは単純でも、上手い人は表現の幅が広い | Game Developer の TowerFall の記事 |
| 入口を広げる | Street Fighter 6 のモダン操作は、必殺技のコマンドを覚えなくても戦える入口。World Tour が仕組みと技を少しずつ教える | TechRadar・PlayStation の SF6 の記事 |
| リスクとリターン | 桜井政博氏: 近づくほど危険が増え、避けて初めて攻める機会が生まれる。攻撃の性質に差がなければ駆け引きは生まれない | 電ファミニコゲーマーの講演記事、GDC 2004 の講演 |
| ヒットストップと手ごたえ | 重い瞬間に画面を止めると手ごたえが伝わる（桜井氏の動画「ヒットストップの 8 つの技法」）。「Juice it or lose it」は、仕組みを足さずに反応（粒・揺れ・音・動き）を重ねて同じゲームを気持ちよくした | GoNintendo・GDC Vault |
| 反応は核の遊びに沿わせる | 演出は核の遊びを強めるものだけにする。やりすぎると没入感を損なう（「Don't Juice It or Lose It」） | GDC Vault・Game Developer |
| 逆転の仕組みは「公平に感じるか」 | マリオカートの青いこうらは、外すと何かが足りなく感じたので残した（ディレクターの矢吹氏）。ただし先頭が何もできずに抜かれるのはつらい。Burnout 3 のように、追いつかれた側にも反撃の手があると公平に感じる | Game Developer・AV Club・Chemeketa の教材 |
| 声なしで伝える | Apex Legends のピンは、ボイスチャットなしで正確に意思を伝える。開発中はボイスを禁止して試した。障害のある人や言葉の違う人にも届く | PC Gamer・GamesRadar・Game Developer |
| 動きの技術は学べる寛容さで | 勢いを溜める移動は、上達できる技術にしつつ、覚えやすい寛容さを残す。Apex は少数の達人が支配しないように自由な移動を抑えた | bugnet の記事・SI の Apex の記事 |
| チームの相乗り | MultiVersus のパーク（同じものを 2 人で付けると強くなる）は、2 対 2 の連携を促した | SI・MultiVersus wiki |
| 練習の仕組みが上達を支える | Rocket League の Custom Training（自分で作った場面を共有して練習）は、PC の改造ツールの人気から生まれた。空中の技の練習が特に人気 | Rocket League の公式ニュース・PC Gamer |
| 自動のハイライト | Overwatch の Play of the Game は、試合後に自動で名場面を見せる社交の機能。何を「名場面」とするかの判定が難しい | GameSpot・Game Developer |
| アクセシビリティ | Mortal Kombat 1 は 3 種類の色覚の補正（強さを変えられる）・入力の割り当て・字幕の大きさ。UFC は全画面の点滅を切れる | WB Games・EA の Accessibility |
| 実験の場を常設する | Brawlhalla は実験中の仕組みを専用の対戦の列で試し、人気なら正式にする | Brawlhalla の公式 |

## 2. 新しいゲームシステム（面白さ）

| No | 案 | 中身 | 効果 | 重さ | 参考 |
|---|---|---|---|---|---|
| S-1 | **空中の受け身（テクニカル）** | 吹き飛んで壁や天井に当たる直前にガードを押すと、跳ね返らずに張り付いて体勢を立て直す。成功は 10F の受付【仮】 | 面・長 | M | スマブラの受け身、GG Strive の壁 |
| S-2 | **壁割り（ステージの区切りを壊す）** | 壁際で強く吹き飛ばすと、薄い壁が割れて隣の区画へ。割った人にゲージ | 面・見 | L | GG Strive の Wall Break |
| S-3 | **コインの連鎖ボーナス** | 3 秒以内に続けてコインを拾うと、1 枚ごとに +1・+2…（拾う道筋を考える楽しさ） | 面 | S | ソニックのリング、スプラトゥーンの塗り |
| S-4 | **ワイヤーのスイングの勢いボーナス** | ワイヤーで最速に達した瞬間に攻撃を当てると威力 +（今は撃破技だけの「速さで強くなる」を、空中戦の核として全体に薄く） | 面 | S | Titanfall のスリングショット |
| S-5 | ⚠️ **ワイヤーの綱引き** | 2 人が同じアンカーにつないだり、相手につないだら引っ張り合い（連打か長押し）。勝った方が相手を引き寄せる | 面 | M | ― |
| S-6 | **バンクの奪い合いの時間** | 拠点に 2 人以上いる間は確定が止まり、ゲージが伸びる（「目標争奪」を濃く）。今は「敵がいても止まらない」 | 面 | S | Overwatch の拠点争奪 |
| S-7 | **確定の連鎖（コンボ確定）** | 拠点に 1 秒ごとに少しずつ確定。途中で攻撃を受けると残りは落とす（今の「触れたら全部」との比較で選ぶ） | 面 | S | ― |
| S-8 | **リスクのある大技の溜め** | 撃破技を長押しで溜めると、溜めた分だけ威力と FATAL の閾値が下がる。溜めている間は光って目立つ | 面 | M | スマブラのスマッシュ攻撃の溜め |
| S-9 | **逆転のコイン袋（ボーナスの見える化）** | 首位から最下位へ、試合の途中に「税」として少しコインが流れる演出（逆転の恩恵を見える形に） | 面・見 | S | マリオパーティのボーナス |
| S-10 | **場外復帰の技（リカバリー）** | 撃破の線の近くで一度だけ使える上向きの非常ワイヤー（クールタイム長め）。落とされた人の最後の抵抗 | 面・遊 | M | スマブラの復帰技 |
| S-11 | **パリィの強化（ジャストガードの報酬）** | ジャストガードで相手を 0.3 秒ひるませ、確定の反撃を作る（今はクールタイムが戻る） | 面 | S | SF6 のパリィ、ストIII のブロッキング |
| S-12 | **天候の変化（試合中）** | 試合の途中で雨・風・夜になり、ギミックの強さが変わる。予告つき | 面・見 | M | Fall Guys のラウンドの変化 |
| S-13 | **ステージの崩落（終盤）** | 残り 30 秒で足場が少しずつ崩れて空中戦が濃くなる（テーマに合う） | 面・見 | M | ― |
| S-14 | **チームの合体技** | チーム対戦で、2 人が近くで同時に R を押すと合体の必殺技（ゲージを 2 人分使う） | 面・見 | L | MultiVersus のチームの連携 |
| S-15 | **チームのパーク** | チーム対戦で同じアイテムを 2 人が持つと強い版になる | 面 | S | MultiVersus のパークの重ね |
| S-16 | **賞金首の連鎖（WANTED の発展）** | WANTED の人を撃破すると賞金（所持の一部）。賞金首が撃破し返すと賞金が増える | 面 | S | Splatoon のガチホコの目立ち |

## 3. 試合のルールとモード（⚠️ 原則: 別モードにしない → カスタムルールとして）

| No | 案 | 中身 | 効果 | 重さ | 参考 |
|---|---|---|---|---|---|
| M-1 | **カスタムルールの画面** | 制限時間・コインの量・撃破の報酬・ギミックの有無・アイテム・逆転の恩恵の強さなどを細かく変えて保存（プリセット） | 遊・長 | M | スマブラのルール、Brawlhalla のカスタム |
| M-2 | **ギミックの ON/OFF** | ステージの危険だけを切る（大会向け）。スマブラは危険を切れる | 遊 | S | スマブラ SP |
| M-3 | ⚠️ **ストック制** | コインではなく残機で戦う（純粋な戦闘を練習したい人に） | 遊 | S | スマブラ |
| M-4 | ⚠️ **コインラッシュだけ** | 戦闘なしでコイン集めのタイムアタック（ワイヤーの練習を兼ねる） | 遊・長 | S | Rocket League の Free Play |
| M-5 | **ハンディキャップ** | 人ごとに吹き飛びにくさ・ゲージの増え方を変えて、腕前の差を埋める | 遊 | S | スマブラのハンデ |
| M-6 | **ボス戦（協力）** | 4 人で巨大なボス（ステージのギミックの親玉）と戦い、コインの合計を競う | 面・長 | L | Splatoon のサーモンラン |
| M-7 | **フェス（期間のイベント）** | 2〜3 陣営に分かれ、期間中の勝ち数で陣営が競う。ネットワークの人数が少なくても成り立つように、ローカルの勝ちも数える | 長 | L | Splatoon のフェス（三つ巴） |
| M-8 | **週替わりの実験ルール** | 低重力・巨大化・ワイヤー 2 本など、変わったルールを週ごとに入れ替えて試す（人気なら正式に） | 面・長 | M | Brawlhalla の Experimental・Brawl of the Week |
| M-9 | **トーナメントの表** | ローカルで 8 人までのトーナメントの表を自動で作る（友達の集まり向け） | 遊 | M | スマブラのトーナメント |
| M-10 | **ミッション（一人用）** | 「ワイヤー 3 回で中央の島へ」「3 秒以内に 2 人撃破」など、短い課題を並べる。キャラクターの使い方を覚える | 遊・長 | M | Rocket League のトレーニングパック |
| M-11 | **CPU のチャレンジのはしご** | CPU と 1 戦ずつ勝ち上がり、最後に強い相手（HELL＋特別なルール） | 長 | M | スマブラのクラシック |

## 4. 遊びやすさ（入口・練習・アクセシビリティ）

| No | 案 | 中身 | 効果 | 重さ | 参考 |
|---|---|---|---|---|---|
| A-1 | **はじめてのチュートリアル** | 動く → 跳ぶ → ワイヤー → 攻撃 → コイン → 拠点 を、1 つずつ短い課題で（文字より動きで見せる） | 遊 | M | SF6 の World Tour |
| A-2 | **キャラクターの使い方の動画** | キャラクター選択の F1 の説明に、技を出している短い動き（ゲームの中で自動で再生するリプレイ） | 遊 | M | スマブラの技の説明の動画 |
| A-3 | **練習場の機能の追加** | 位置の保存と呼び出し、CPU の行動の録画と再生、吹き飛ばされた後の線、当たり判定の表示 | 遊・長 | M | Rivals of Aether の練習モード |
| A-4 | **かんたん操作（モダン）** | 攻撃ボタン 1 つで方向に合わせた技、技は 1 ボタンで出る。上級者との差は小さく | 遊 | M | SF6 のモダン操作 |
| A-5 | **色覚の補正** | 3 種類の色覚の補正（強さを変えられる）。プレイヤーの色・チームの色に模様（縞・点）を足す | 遊 | S | Mortal Kombat 1 |
| A-6 | **点滅・揺れを弱める設定** | 画面の揺れ・FATAL の空気の波・全画面の光を弱める・切る | 遊 | S | UFC 3 |
| A-7 | **文字の大きさ** | HUD とメニューの文字の大きさを 3 段階 | 遊 | S | Mortal Kombat 1 の字幕 |
| A-8 | **ヒント（ロード中）** | ゲートが閉じている間に、技やギミックのコツを 1 つ表示 | 遊 | S | 多くのゲーム |
| A-9 | **最初の数戦のアシスト** | 初めての人は、エイムアシストを少し広く・場外の線を少し広く（自分だけ。本人に知らせる） | 遊 | S | ― |
| A-10 | **操作の説明を画面に** | 試合中の左下に、今できる操作（ワイヤー中なら「攻撃: 接続中だけ」）を小さく出す（設定で消せる） | 遊 | S | ― |
| A-11 | **再戦の投票** | 結果の画面で全員が「もう一回」を押すと自動で再戦（ホストを待たない） | 遊 | S | 多くのオンラインゲーム |
| A-12 | **切断からの復帰** | ネットワークが一瞬切れた人が、同じ試合に戻れる（今は抜けたら外れる） | 遊 | L | ― |

## 5. UI・UX

| No | 案 | 中身 | 効果 | 重さ | 参考 |
|---|---|---|---|---|---|
| U-1 | **ピン（合図）** | ホイールの押し込みで「ここ！」「コイン」「拠点へ」「助けて」の印を味方に。ボイスなしでチームが連携 | 遊・面 | M | Apex Legends のピン |
| U-2 | **エモート** | 十字キーで短い動き・吹き出し（勝った後・待機所）。煽りにならないように回数の制限 | 面・見 | M | 多くの対戦ゲーム |
| U-3 | **試合後の成績の表** | 撃破・被撃破・最大コンボ・ワイヤーの回数・拠点の確定・最高速度。「MVP」「最速」「コイン王」などの称号 | 面・長 | S | Splatoon の結果、Overwatch のカード |
| U-4 | **自分の戦績** | 通算の勝ち・キャラクターごとの勝率・よく使う技（ローカルに保存） | 長 | M | スマブラの記録 |
| U-5 | **コインの流れの見える化** | コインを拾った・落とした・確定したときに、数字が右上の札へ飛んでいく | 遊・見 | S | ― |
| U-6 | **拠点までの距離** | 誘導の札に、拠点までの距離と「今の所持なら何位になるか」を出す | 遊 | S | ― |
| U-7 | **ミニマップ（任意）** | 画面の端に、全員とコインと拠点の位置の小さな地図（設定で ON/OFF） | 遊 | M | ― |
| U-8 | **キーの表示の自動切り替え** | 最後に触った機器（キーボード／ゲームパッド）に合わせて、画面のボタンの絵を切り替える | 遊 | S | 多くのゲーム |
| U-9 | **ロビーのチャットの定型文** | 待機所で「よろしく」「もう一回」などの定型文（打たなくて済む・荒れない） | 遊 | S | ― |
| U-10 | **キャラクター選択の比較** | 2 体の技の数値を並べる（性能表 `docs/17` をゲームの中で） | 遊・長 | S | ― |

## 6. 演出・見映え

| No | 案 | 中身 | 効果 | 重さ | 参考 |
|---|---|---|---|---|---|
| V-1 | **最後の撃破のスロー** | 試合の最後の撃破（とアディショナルタイムの決着）を 0.5 秒スローとズーム、白い光で FINISH | 見 | S | スマブラの決着のスロー |
| V-2 | **今日の名場面（ハイライト）** | 試合後に、いちばん大きなコンボ・FATAL・逆転の場面を自動で 5〜8 秒再生（ロールバックの入力の列から） | 見・面 | M | Overwatch の Play of the Game |
| V-3 | **キルカム** | 撃破された人の画面に、撃破された瞬間の 2 秒のリプレイ（復帰待ちの 3 秒の間に） | 見・遊 | M | 多くの FPS |
| V-4 | **リプレイの保存と編集** | 試合を保存して、カメラを動かして見られる（決定論なので数 KB）。スロー・停止・視点の切り替え | 見・長 | M | スマブラのリプレイ編集 |
| V-5 | **勝利の演出（勝ちポーズ）** | 結果の画面の前に、勝者のキャラクターの短い勝ちポーズとカメラ | 見 | M | 格闘ゲーム全般 |
| V-6 | **登場の演出** | 開始の空撮のときに、キャラクターがそれぞれの方法で登場（宇宙なら転送、泥棒なら煙から） | 見 | M | スマブラの登場 |
| V-7 | **大逆転の演出** | 確定コインの順位が入れ替わった瞬間、右上の札が入れ替わる動きと短い告知 | 見 | S | ― |
| V-8 | **画面の端の危険の色** | 撃破の線に近づくほど、画面の端がうっすら赤くなる | 遊・見 | S | ― |
| V-9 | **速さの演出** | ワイヤーで最高速に近いとき、速さの線（メニューのスカイダイブと同じ）と風の音 | 見 | S | Titanfall の勢いの感覚 |
| V-10 | **当てた場所の反応** | 地形に叩きつけたときにひびと砂ぼこり、水に落とすとしぶき | 見 | S | Juice it or lose it |
| V-11 | **カメラの寄りと引き** | 大技の瞬間だけ一瞬寄る（全体を映すローカル対戦では控えめに） | 見 | S | GG Strive のカメラ |
| V-12 | **フォトモード** | 一時停止中にカメラを自由に動かして撮る（ステージの作り込みを見せられる） | 見・長 | S | 多くのゲーム |
| V-13 | **キャラクターの見た目（本番）** | 今は仮の見た目（`CostumeView`）。8 体の本番の 3D モデルとアニメーション（作るなら最大の見映えの改善） | 見 | L | ― |
| V-14 | **色違い（カラー）** | キャラクターごとに 4〜8 色の色違い。同じキャラクターが並んでも見分けられる | 見・遊 | S〜M | 格闘ゲーム全般 |
| V-15 | **ステージの時間帯の切り替え** | 同じステージの夕方・夜の版（光の台本 `StageLook` の切り替え） | 見 | M | ― |

## 7. オンライン・コミュニティ

| No | 案 | 中身 | 効果 | 重さ | 参考 |
|---|---|---|---|---|---|
| O-1 | **公開の部屋の一覧** | コードを知らなくても、公開にした部屋の一覧から入れる（Unity の Lobby） | 遊 | M | 多くのゲーム |
| O-2 | **自動のマッチング** | 人数がそろったら自動で試合（人が少ないうちは CPU で埋める） | 遊 | L | Nintendo Life の Rivals の記事（待ち時間） |
| O-3 | **ランク（レート）** | 勝ち負けで上下する段位。シーズンでリセット | 長 | L | Apex の GDC 2020 のランクの講演 |
| O-4 | **リプレイの共有** | 保存したリプレイをコードで友達と交換（入力の列なので小さい） | 長 | M | スマブラのリプレイの共有 |
| O-5 | **観戦の配信向けの表示** | 観戦の人に、全員の札と所持・最大コンボの表を大きく（大会・配信向け） | 見 | M | ― |
| O-6 | **フレンドの招待** | itch のアプリや Steam の招待から直接部屋に入る（今はコードのコピー） | 遊 | M | ― |

## 8. 長く遊べる仕組み

| No | 案 | 中身 | 効果 | 重さ | 参考 |
|---|---|---|---|---|---|
| L-1 | **実績（チャレンジ）** | 「FATAL を 10 回」「ワイヤーだけで 1 分落ちない」など。達成で称号やロゴの枠 | 長 | M | 多くのゲーム |
| L-2 | **称号とプレイヤーの札** | 名前の札の模様・称号を選んで、待機所と右上の札に出す | 長・見 | M | Apex のバナー |
| L-3 | **キャラクターの熟練度** | キャラクターごとに遊ぶほど上がり、色違い・勝ちポーズが増える | 長 | M | Fall Guys・Apex |
| L-4 | **日替わりの課題** | 毎日 3 つの小さな課題（ローカルの時計） | 長 | S | Fall Guys のチャレンジ |
| L-5 | **サウンドテスト** | 作った曲を聞ける部屋（Suno の曲が多くなったので） | 長 | S | スマブラのサウンドテスト |
| L-6 | **図鑑** | アイテム・ギミック・キャラクターの説明と 3D の模型を回して見る（アイテムの 3D 化と合わせて） | 長・見 | M | スマブラのフィギュア |

## 9. おすすめの順（Claude の推奨）

ロールバックの強み・今の仕組みの再利用・効果の大きさから、次の順を推奨する。

1. **V-1 最後の撃破のスロー**（S。決着の気持ちよさが大きく上がる）
2. **U-3 試合後の成績の表と称号**（S。負けても見せ場がある。友達と盛り上がる）
3. **V-2 今日の名場面**・**V-3 キルカム**・**V-4 リプレイ**（M。決定論の入力の列を保存して再生する共通の部品を 1 つ作れば 3 つとも作れる）
4. **A-1 チュートリアル**・**M-10 ミッション**（M。ワイヤーの空中戦は独特なので、友達を誘うときの入口になる）
5. **U-1 ピン**（M。チーム対戦の連携）
6. **A-5〜A-7 アクセシビリティの設定**（S。まとめて作れる）
7. **M-1 カスタムルールと M-2 ギミックの ON/OFF**（M。友達との遊び方が広がる）
8. **S-6 拠点の奪い合い**・**S-3 コインの連鎖**（S。目標争奪とコイン争奪の濃さを上げる。数値はプレイテストで）
9. **V-14 色違い**（S〜M。同じキャラクター同士の見分け）
10. **V-13 キャラクターの本番の見た目**（L。見映えで最大の改善。アイテムの 3D 化 `docs/20` 10 章の道具を使い回せる）

## 10. 出典

- [The magic of TowerFall: depth, simplicity, community（Game Developer）](https://www.gamedeveloper.com/design/the-magic-of-i-towerfall-i-depth-simplicity-community)
- [The challenges and rewards of designing local multiplayer games（Game Developer）](https://gamedeveloper.com/design/the-challenges-and-rewards-of-designing-local-multiplayer-games)
- [Street Fighter 6 review（TechRadar）](https://www.techradar.com/reviews/street-fighter-6-review)
- [Everything you need to know about Street Fighter 6（PlayStation）](https://www.playstation.com/en-id/games/street-fighter-6/everything-you-need-to-know-about-street-fighter-6/)
- [Masahiro Sakurai breaks down risk and reward in games（Nintendo Life）](https://nintendolife.com/news/2022/08/video-masahiro-sakurai-breaks-down-risk-and-reward-in-games)
- [Postcard from the GDC 2004: Masahiro Sakurai on risk and reward（Game Developer）](https://gamedeveloper.com/marketing/postcard-from-the-gdc-2004-masahiro-sakurai-on-risk-and-reward)
- [桜井政博氏の講演記事（電ファミニコゲーマー）](https://news.denfaminicogamer.jp/kikakuthetower/171130b)
- [Sakurai's latest game dev video features 8 'hit stop' techniques（GoNintendo）](https://www.gonintendo.com/contents/13581-sakurai-s-latest-game-dev-video-features-8-hit-stop-techniques)
- [Juice It or Lose It（GDC Vault）](https://gdcvault.com/play/1016487/contactUs)
- [Don't Juice It or Lose It（GDC Vault）](https://gdcvault.com/play/1020861/Don-t-Juice-It-or)
- ['Sometimes life isn't fair': Mario Kart director defends blue shell（Game Developer）](https://gamedeveloper.com/design/-sometimes-life-isn-t-fair-i-mario-kart-i-director-defends-blue-shell-game-design)
- [Rubber banding as a design requirement（Game Developer）](https://gamedeveloper.com/design/rubber-banding-as-a-design-requirement)
- [Feedback Loops（Chemeketa の教材）](https://computerscience.chemeketa.edu/cis125greader/MechanicsDynamics/FeedbackLoops.html)
- [Respawn played with muted mics to get Apex Legends' smart comms system just right（Game Developer）](https://gamedeveloper.com/design/respawn-played-with-muted-mics-to-get-i-apex-legends-i-smart-comms-system-just-right)
- [Apex Legends' ping system is a tiny miracle（PC Gamer）](https://www.pcgamer.com/apex-legends-ping-system-is-a-tiny-miracle-for-fps-teamwork-and-communication)
- [How to design a momentum based movement system（bugnet）](https://bugnet.io/blog/how-to-design-a-momentum-based-movement-system)
- [The making of Apex Legends（SI）](https://videogames.si.com/features/apex-legends-making)
- [Titanfall 2 interview（PC Gamer）](https://www.pcgamer.com/titanfall-2-interview-on-mechs-modes-and-the-new-campaign)
- [How Perks Work in MultiVersus（SI）](https://www.si.com/esports/fgc/perks-explained)
- [Rocket League lines up customised training mode（PC Gamer）](https://pcgamer.com/rocket-league-lines-up-customised-training-mode)
- [Training Packs from Battle-Car Veterans（Rocket League）](https://www.rocketleague.com/news/training-packs-from-battle-car-veterans)
- [Designing and improving Overwatch's Play of the Game highlights（Game Developer）](https://gamedeveloper.com/design/designing-and-improving-i-overwatch-i-s-play-of-the-game-highlights)
- [How Overwatch Picks Play of the Game Moments（GameSpot）](https://www.gamespot.com/articles/how-overwatch-picks-play-of-the-game-moments/1100-6440308/)
- [Mortal Kombat 1 Accessibility Features（WB Games）](https://mortalkombatgamessupport.wbgames.com/hc/articles/19435787154963)
- [EA Sports UFC 3 accessibility（EA）](https://ea.com/able/resources/ufc/ufc-3/ps4/features)
- [Test Features（Brawlhalla）](https://brawlhalla.com/test-features)
- [Casual Matchmaking（Brawlhalla wiki）](https://brawlhalla.wiki.gg/wiki/Casual_Matchmaking)
- [How Guilty Gear Strive hits an ultra combo（Unreal Engine）](https://www.unrealengine.com/en-US/developer-interviews/how-guilty-gear--strive--hits-an-ultra-combo-with-groundbreaking-visuals-and-gameplay)
- [Super Smash Bros. Ultimate（Wikipedia。リプレイの編集・必殺技のゲージ・危険の OFF）](https://www.wikipedia.com/wiki/SSB_6)
- [Splatoon 3 Splatfest（TechRadar）](https://www.techradar.com/how-to/splatoon-3-splatfest)
- [Rivals of Aether II review（AV Club）](https://www.avclub.com/rivals-of-aether-ii-review)
- [Rivals of Aether review（Nintendo Life）](https://nintendolife.com/reviews/switch-eshop/rivals_of_aether)
- [How did Fall Guys get it so right?（Game Developer）](https://www.gamedeveloper.com/business/how-did-fall-guys-get-it-so-right-)
