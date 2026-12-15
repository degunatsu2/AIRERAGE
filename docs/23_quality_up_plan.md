# 23. クオリティアップの実装計画（新要素 51 件）

ユーザーの要望（2026-12-14）: `docs/22_feature_ideas.md` の案から選んだ 51 件を作る。ほかのゲームとクリエイターの記事・動画を調べてから、
質の高いものを作る。ゲームの進行に影響を出さず、バグを出さないように気をつける。メインメニューに項目を並べすぎないように、一人用のもの
（タイムアタックなど）は **SINGLE**、ネットワークに関わるもの（ランキング・ショップなど）は **NETWORK** の下にページを作る（ブレイブルー
CF とギルティギア ストライヴのメインメニューを参考に）。実装の順をフローチャートにまとめて、順に作る。

この章は計画と進捗。作ったものは 6 章に足していく。確認の手順は 8 章に章ごとに書きためる（ユーザーは古いステージの改修の後にまとめて
試す。2026-12-09）。

## 1. 選んでもらった案（ユーザーの指定のまとめ）

| 分類 | 案 | ユーザーの指定（`docs/22` から変えた所） |
|---|---|---|
| システム | S-3 コインの連鎖ボーナス、S-8 リスクのある大技の溜め | ― |
| ルール | M-1 カスタムルールの画面、M-2 ギミックの ON/OFF | ― |
| ルール | **M-4 タイムアタック** | 一人用のモード。マップのコインを全部取るとクリアで、クリアタイムを記録する。クリアタイムはネットワークのモードで見られるランキングで競う |
| ルール | **M-10 ミッションサバイバル** | コインの総獲得数を競うルールとは別の新しいルール。始めるとランダムに選んだミッション 1 つを全員に出す。制限時間の中で達成すればペナルティなし、達成できなかった人は脱落。時間が来たら次のミッション。最後の 1 人になるまで続け、残った人が 1 ポイントを得て振り出しに戻る（全員が復活）。だれかが規定のポイントに達したら終わり、そのときのポイントで順位。制限時間は初め 10 秒、2 問ごとに 1 秒短く、最低 5 秒。必要ポイント・初めの秒数・短くなるまでの問題数・最低の秒数は設定で変えられる |
| 遊びやすさ | A-1 チュートリアル、A-2 キャラクターの使い方の動画、A-3 練習場の機能、A-5 色覚の補正、A-6 点滅・揺れを弱める、A-7 文字の大きさ、A-8 ロード中のヒント、A-11 再戦の投票、A-12 切断からの復帰 | ― |
| UI | U-1 ピン、U-2 エモート、U-3 試合後の成績と称号、U-4 自分の戦績、U-6 拠点までの距離、U-7 ミニマップ、U-8 キーの表示の自動切り替え、U-9 ロビーの定型文 | ― |
| 演出 | V-1 最後の撃破のスロー、V-2 ハイライト、V-4 リプレイの保存と編集、V-7 大逆転の演出、V-8 画面の端の危険の色、V-9 速さの演出、V-10 当てた場所の反応、V-13 キャラクターの本番の見た目、V-14 色違い | V-5 勝ちポーズ・V-6 登場の演出は V-13（キャラクターのモデル）の後 |
| オンライン | O-1 公開の部屋の一覧、O-2 自動のマッチング、O-3 ランク、O-4 リプレイの共有、O-6 フレンドの招待 | ― |
| オンライン | **O-5 観戦の表示** | ただ大きくせず、邪魔にならないように本来スキルの札がある位置（画面の下）へ移し、横幅を使って大きく出す。観戦の人だけに、各プレイヤーの技のクールタイムやゲージも見せる（Eternal Return のリプレイの UI を参考に） |
| やり込み | L-1 実績、L-2 称号とプレイヤーの札、L-3 キャラクターの熟練度、L-5 サウンドテスト | ― |
| やり込み | **L-4 ミッションとショップ** | 日替わりのミッションの報酬でポイントがもらえ、ポイントでキャラクターの色・BGM・L-2 の札の模様などのコレクションをショップで交換できる |

## 2. ロールバック通信への影響（ユーザーの質問への答え）

このゲームの同期は **決定論的ロールバック**（全員が入力だけを送り合い、同じシミュレーションを同じ結果になるように動かす。D-14）。
「シミュレーション（Core）の結果を変えるもの」と「送るメッセージ・セッションの流れを変えるもの」が影響を受ける。

### 2.1 影響の分類

| 分類 | 案 | 何が起きるか | 気をつけること |
|---|---|---|---|
| **A. シミュレーションの中身が変わる**（全員が同じ版のビルドでないとずれる） | S-3、S-8、M-1、M-2、M-10、U-3 の成績の集計、（M-4 は一人用だが Core を使う） | 状態の形式（`StateCodec.FormatVersion`）が上がり、前の版との対戦・前の版のリプレイは使えなくなる | **版の照合を先に作る**（T10-1。違う版の人は部屋に入る前に断る）。ルールの値は開始のメッセージ（`StartSettings.Match`）でホストが全員へ送る（今の仕組みのまま）。乱数は試合の種だけ |
| **B. セッションの流れ・メッセージが変わる** | **A-12 切断からの復帰（最も大きい）**、A-11 再戦の投票、U-1 ピン、U-2 エモート、U-9 定型文、V-14 色違い、O-1・O-2・O-6（部屋に入る道）、O-3（結果の信頼）、O-5（観戦の人への送信） | A-12 は「抜けた人を同じ試合に戻す」ので、`RollbackSession.RemovePlayer` の逆（戻るティックを全員で決め、戻る人に確定した状態を渡す）が要る。ピン・エモート・定型文は **入力（`PlayerInput`）に入れず**、シミュレーションの外の見た目だけのメッセージにする（入れると巻き戻しで消えたり出たりし、入力の量も増える） | ピンなどは新しい `NetKind` で送り、試合の結果に一切触れない。A-12 は確定したティックの状態（`StateCodec`）と、その後の全員の入力を送る。O-3 のレートは確定したティックの結果（全員が同じ値）から計算し、ホストだけで決めない |
| **C. ロールバックの記録を読むだけ**（通信は変えない） | V-1、V-2、V-4、O-4、A-2、U-3 の表示、O-5 | 予測（まだ確定していない入力）で動いた結果を使うと、巻き戻しで消える「幻の名場面」や、二重に数えた成績が出る | **確定したティック・確定した入力だけ**を記録して使う（`RollbackSession.TickConfirmed` と同じ流れ）。V-1 のスローは見た目だけ（保存したティックの状態を遅く再生する）。シミュレーションの時間（60Hz）は遅くしない |
| **D. 影響なし** | A-1、A-3（オフライン）、A-5〜A-8、U-4、U-6〜U-8、V-7〜V-10、V-13、L-1〜L-5 | 画面・設定・保存だけ | 見た目の処理から状態を書き換えない |

### 2.2 守ること（バグとゲームの進行への影響を防ぐ）

1. **版の照合**: 接続の最初（Hello）に「シミュレーションの版」（状態の形式・入力の形式・ルールとキャラクターの値の指紋）を送り、ホストと違えば
   「バージョンが違います（ホスト X ／ あなた Y）」で断る。itch のアプリが更新していない友達とつながって、試合の途中でずれるのを防ぐ。
2. **ルールは 1 か所から**: 新しいルールの値（M-1・M-2・M-10・S-3・S-8）はすべて `MatchRules` に置き、ホストが開始のメッセージで送る。
   初めの値は今の遊び方と同じ（M-2 は ON、S-3・S-8 は【仮】の値で ON。どれも切れる）。
3. **成績は状態の中で数える**: U-3 の成績（撃破・最大コンボ・ワイヤーの回数など）は Core の状態に入れて、巻き戻しで一緒に戻す
   （見た目の処理で数えると、巻き戻しで二重に数える）。
4. **見た目だけのものは状態を書かない**: V-1・V-7〜V-10・U-6・U-7・O-5 は `ISimulationFeed` を読むだけ。
5. **リプレイは確定した入力から**: ネットワーク対戦は確定したティック、ローカル対戦とシングルモードは毎ティックの全員の入力（いつも確定）。
   リプレイの頭に版を書き、違う版のリプレイは「この版では再生できません」と出す（黙って違う結果を出さない）。
6. **テスト**: Core の変更はすべて dotnet のテスト（決定性・巻き戻しても同じ結果・前のルールのままなら前と同じ結果）、Unity の画面は
   EditMode・PlayMode のテスト。新しいルールを切った状態で、今までの決定性のテスト（`RollbackEvaluationTests` など）が変わらないこと。

## 3. メニューの組み立て（SINGLE と NETWORK の下のページ）

### 3.1 調べたこと

- **ギルティギア ストライヴ**: メインメニューは大きな分類（Offline・Network・Story・Profile・Collection・Settings など）だけを並べ、
  Offline の下に 1-Player（Arcade・Versus・Survival）・2-Player・Dojo（Tutorial・Mission・Training）・Combo を、Network の下に
  Online Match・Ranking・Quick Start を置く。Offline の項目には説明の小さな文が付く。分類が多すぎて目的の場所を探しにくいという指摘もある
  （patternfly の UX の記事）。
- **ブレイブルー セントラルフィクション**: キャラクター選択の後に Arcade・Score Attack・Sparring を選ぶなど、近いものを 1 つの入口の下に
  まとめる。Gallery・Library は別の入口。
- 原則として取り出したもの: **トップは 5〜7 個の大きな分類だけ**、下のページは「何ができるか」が 1 行で分かる説明つき、よく使うものを上に。
  分類の名前は今の項目（SINGLE・NETWORK）をそのまま使い、遊び方を覚え直させない。

### 3.2 組み立て【仮】（ユーザーが変えてよい）

```
MAIN MENU
├─ SINGLE ─────── VS CPU（今のシングルモード）
│                 TIME ATTACK（M-4）
│                 TUTORIAL（A-1）
│                 REPLAYS（V-4。保存したリプレイ）
├─ LOCAL（今のまま。カスタムルール M-1 は OPTIONS の RULES のプリセットを使う。ネットワーク対戦は待機所でホストが選ぶ）
├─ NETWORK ────── ONLINE MATCH（今の接続の画面: 参加コード・LAN）
│                 QUICK MATCH（O-2）・ROOM LIST（O-1）
│                 RANKING（M-4 のクリアタイム・O-3 のランク）
│                 PROFILE（U-4 戦績・L-1 実績・L-2 称号と札・L-3 熟練度）
│                 MISSIONS & SHOP（L-4・V-14 の色・L-5 で聞ける曲）
├─ TRAINING（今のまま。A-3 の機能は練習場の中）
├─ OPTIONS（RULES に M-1・M-2、ACCESSIBILITY に A-5〜A-7・U-8、SOUND TEST L-5 もここ）
└─ QUIT
```

- 下のページはメインメニューと同じ見た目（白い背景・斜めの札・››› と右の小さな説明・右の見出しの札と説明の札）で、戻るとメインメニューの
  その項目へ。まだ作っていない項目は出さない（作った順に足す）。

## 4. 実装の順（フローチャート）

```mermaid
flowchart TD
  subgraph S0[0. 土台と安全]
    T1[T10-1 版の照合<br/>Hello に版の指紋] --> T2[T10-2 SINGLE・NETWORK の下のページ]
    T2 --> T3[T10-3 プロフィールの保存<br/>戦績・ポイント・持ち物]
    T3 --> T4[T10-4 A-5 色覚・A-6 点滅と揺れ・A-7 文字の大きさ<br/>U-8 キーの表示の切り替え]
  end
  subgraph S1[1. ルールの層 Core]
    R1[T10-5 M-1 カスタムルール<br/>M-2 ギミックの ON/OFF] --> R2[T10-6 S-3 コインの連鎖<br/>S-8 撃破技の溜め]
    R2 --> R3[T10-7 M-10 ミッションサバイバル]
    R1 --> R4[T10-8 M-4 タイムアタック<br/>ローカルの記録]
  end
  subgraph S2[2. リプレイの共通部品]
    P1[T10-9 試合の記録 v3<br/>確定した入力・ルール・版] --> P2[T10-10 V-4 リプレイの保存・再生・編集]
    P2 --> P3[T10-11 V-2 ハイライト・V-1 最後の撃破のスロー]
    P2 --> P4[T10-12 O-4 リプレイの共有]
    P2 --> P5[T10-13 A-2 キャラクターの動画]
  end
  subgraph S3[3. 試合の見せ方と成績]
    M1[T10-14 U-3 成績と称号<br/>状態の中で数える] --> M2[T10-15 U-4 自分の戦績]
    M3[T10-16 V-7・V-8・V-9・V-10 演出] 
    M4[T10-17 U-6 拠点までの距離・U-7 ミニマップ]
  end
  subgraph S4[4. 練習と入口]
    L1[T10-18 A-3 練習場の機能] --> L2[T10-19 A-1 チュートリアル] --> L3[T10-20 A-8 ロード中のヒント]
  end
  subgraph S5[5. オンライン]
    N1[T10-21 A-11 再戦の投票<br/>U-1 ピン・U-2 エモート・U-9 定型文] --> N2[T10-22 O-5 観戦の表示]
    N2 --> N3[T10-23 A-12 切断からの復帰]
    N3 --> N4[T10-24 O-1 部屋の一覧・O-2 自動のマッチング]
    N4 --> N5[T10-25 O-3 ランク・M-4 のランキング]
    N5 --> N6[T10-26 O-6 フレンドの招待]
  end
  subgraph S6[6. やり込み]
    Y1[T10-27 L-1 実績・L-2 称号と札・L-3 熟練度] --> Y2[T10-28 L-4 ミッションとショップ<br/>V-14 色違い]
    Y2 --> Y3[T10-29 L-5 サウンドテスト]
  end
  subgraph S7[7. キャラクターの見た目]
    C1[T10-30 V-13 キャラクターの本番のモデル] --> C2[V-5 勝ちポーズ・V-6 登場]
  end
  S0 --> S1
  S0 --> S6
  S1 --> S2
  S1 --> S3
  S2 --> S3
  S3 --> S4
  S2 --> S5
  S3 --> S5
  M2 --> Y1
  R4 --> N5
  P1 --> N3
  Y2 --> C1
```

- **なぜこの順か**: 版の照合（T10-1）はシミュレーションを変える作業の前に要る（変えた後の版と前の版がつながるとずれる）。下のページ
  （T10-2）とプロフィール（T10-3）は、後のほとんどの項目の置き場所。リプレイの記録（T10-9）は V-1・V-2・V-4・O-4・A-2・A-12 の共通の部品
  なので先に作る。成績を状態の中で数える仕組み（T10-14）は、U-4・L-1〜L-4・O-3 の材料。オンラインのサービスを使うもの（T10-24〜26）と
  キャラクターのモデル（T10-30）は、判断が要るので後ろに置く（5 章）。
- 各項目の前に、ほかのゲーム・記事・動画を調べて、調べたことと出典を 6 章のその項目に書く。

## 5. 判断が要ること（`docs/02` の D-102〜）

| No | 内容 | 推奨 | 状態 |
|---|---|---|---|
| D-102 | ランキング（M-4 のクリアタイム・O-3 のランク）を置く所 | Unity Gaming Services の Leaderboards（パッケージ `com.unity.services.leaderboards` の追加が要る。ダッシュボードでの有効化はユーザー）。友達の間のゲームなので、記録はクライアントから送る（不正の対策は「ありえない記録」をはじく程度） | 未決定（パッケージの追加の承認待ち） |
| D-103 | 公開の部屋の一覧（O-1）と自動のマッチング（O-2） | 入っている Multiplayer Services 2.3.3 の Lobby を使う（追加のパッケージは要らない）。部屋の一覧は Lobby の検索、自動のマッチングは「空いている公開の部屋に入り、なければ自分が公開の部屋を立てる」（人が少ないうちはマッチメイカーより待たない）。参加コードだけを使う決定（D-16）を変えることになる | 未決定 |
| D-104 | フレンドの招待（O-6） | itch のアプリには招待の仕組みがない。Unity の Friends（パッケージの追加が要る）か、「招待の文（参加コードつき）をコピー」してチャットに貼る | 未決定 |
| D-105 | キャラクターの本番の見た目（V-13）の作り方 | アイテムと同じ Blender のスクリプトで、体の部品を組み合わせた 3D モデルとアニメーション（ロボット・メカの寄りの見た目なら作りやすい）。または CC0 の人型のパックを使う（ユーザーが zip を push） | 未決定 |
| D-106 | ポイント・持ち物（L-4）の保存 | 初めはローカル（PC の中。プロフィールのファイル）。ランキングと同じ時に Cloud Save（パッケージの追加が要る）へ同期 | 推奨で仮に作る |
| D-107 | メニューの組み立て（3.2） | 3.2 のとおり | 推奨で仮に作る |
| D-108 | M-10 の細かい規則 | 全員が失敗したら、だれも脱落しない（次の問題へ）。脱落した人は観戦（カメラがステージ全体を見せる）。ミッションは 6.7 に一覧 | 推奨で仮に作った（T10-7。6.7） |
| D-109 | M-4 のランキングの単位 | ステージごと（キャラクターは問わない。記録にキャラクターを出す）。コインは出直さない（取ったら消える） | 推奨で仮に作る（T10-8: 手もとの自己ベストはステージ × キャラクターで持ち、ステージ全体のいちばん速い記録も出せる。6.8） |

## 6. 進捗と作ったもの

### 6.1 T10-1 版の照合（2026-12-14）

- **指紋** `BuildFingerprint`（`Runtime/Flow`）: 試合の結果に関わるコード（`Scripts/` の `Core`・`Net`・`Runtime/Simulation`・`Runtime/Input`・
  `Runtime/Data`・`Runtime/Flow`・`Editor/Stages` の .cs）の中身から作る SHA-256 の先頭 16 文字。改行は LF に、BOM は除いてから作るので、
  Windows の checkout の改行では変わらない。画面のコード（`Runtime/UI` など）は入れない（見た目の直しでは版が変わらない）。
  - エディタではその場でソースから作る（Multiplayer Play Mode の仮想のプレイヤーも同じ値）。ビルドでは、ビルドの前にエディタの
    `BuildFingerprintWriter` が作って `Resources/Generated/BuildFingerprint.txt` に置いた値を読み、ビルドの後に消す（Git には入れない）。
    指紋のないビルド（ビルダーを通らない作り方）は、どの版ともつながらない。
- **接続の最初の照合**（`OnlineSession`・`NetMessages`）:
  - ホストの `Welcome` にホストの指紋を付ける。クライアントは自分と違えば、参加する前に抜けて「ゲームのバージョンが違います（ホスト: xxxxxxxx、
    あなた: yyyyyyyy）。全員が同じ版に更新してください」を出す（前の版のホストは指紋を付けないので「前の版」と出す）。
  - クライアントは `Hello` の前に新しいメッセージ `Version`（`NetKind` 18）で自分の指紋を送る。ホストは違えば `Refused`（理由
    `VersionMismatch` とホストの指紋）で断る。`Version` を送らずに `Hello` を送ってきた人（前の版のクライアント）も断る。
  - `Refused` に理由の 1 バイトを足した（前の版の理由のない `Refused` は満員とみなす）。断られた後の「接続が切れました」で理由の表示を
    上書きしないようにした。
- テスト: `BuildFingerprintTests`（改行・BOM・画面のコードで変わらず、シミュレーションのコードとファイルの名前で変わる。エディタの値はソースの値）、
  `NetMessagesTests.VersionMessages_RoundTrip_AndOldMessagesStillRead`、`OnlineSessionTests.AClientWithAnotherBuild_LeavesBeforeJoining_AndTheRoomStaysOpen`・
  `AnOldClientThatSendsNoVersion_IsRefused`（通信路を直接使って前の版のクライアントを装う）。

### 6.2 T10-2 SINGLE・NETWORK の下のページ（2026-12-15）

- **下のページ** `SubMenuScreen`（`Runtime/UI`）: メインメニューと同じ見た目（白い背景・斜めの札・››› と右の小さな説明・項目の絵・右の見出しの札と
  説明の札。`FlowSceneBuilder.CreateSubMenu`。背景の組み立てはメインメニューと共通の `CreateMenuBackdrop` に切り出した）。項目は鍵
  （`VS_CPU`・`ONLINE_MATCH` など）で見分け、決定で `Chosen(鍵)`、戻る操作で `Cancelled`。
  - SINGLE の下: VS CPU（今のシングルモード。絵はロボットの顔 `MenuIcon` の Robot）。NETWORK の下: ONLINE MATCH（今の参加コード・LAN の
    接続の画面。絵は電波 Signal）。後の項目（TIME ATTACK・RANKING など）は作った順にビルダーの `SingleEntries`・`NetworkEntries` に足す。
  - **項目が 1 つのうちはページを飛ばす**（`MenuScreens.UsesPage`）: SINGLE はそのままキャラクター選択、NETWORK はそのまま接続の画面へ
    （今までと同じ操作）。2 つ目の項目を足した時から、ページが出る。
  - 戻る先: ページから戻るとメインメニューのその項目へ。ページから入ったキャラクター選択（VS CPU）から戻るとページの VS CPU へ
    （斜めの札の文字は SINGLE）、接続の画面から戻るとページの ONLINE MATCH へ。
- メニューのシーンだけを作り直す近道 `FlowSceneBuilder.BuildMenuOnly`（ステージのシーンは作り直さない）。作り直しで、水族館・秋の森・からくり屋敷の
  ステージ選択の説明（`StageDefinition`）が今の配置の文に更新された。
- テスト: メニューの PlayMode のテスト（`GameFlowTests`・`NetworkFlowTests`・`SingleModeTests`・`MenuMotionTests`・`OptionsTests`・
  `QuitDialogTests`・`ResultsFlowTests`・`LocalVsTests`）がそのまま通る（項目が 1 つのうちは操作が変わらないこと）。ページが出るときのテストは、
  2 つ目の項目（T10-8 の TIME ATTACK）と一緒に足す。

### 6.3 T10-3 プロフィールの保存（2026-12-15）

- 調べたこと: セーブが消える原因の多くは、書いている途中で落ちること・壊れたファイルを黙って上書きすること・版を上げたときの読み違い。
  対策は「一時ファイルに書いてから置き換える（`File.Replace` で前のファイルを .bak に残す）」「読めなければ前の版から読む」「形式の版を書いて、
  古い形式を直してから読む」（出典は 7 章）。
- **`PlayerProfile`**（`Runtime/Profile`。D-106【仮】）: 形式の版、作った日時、ポイント（L-4）、持っているコレクションの鍵（L-4・V-14・L-2・L-5）。
  値を変えるのはクラスのメソッドだけ（`AddPoints`・`Grant`・`TrySpend`。ポイントが負になる・同じ物を 2 回買う・上限を超えて負に戻る、を防ぐ）。
  戦績（U-4）・タイムアタックの記録（M-4）・実績（L-1）・熟練度（L-3）は、その項目を作るときに足す（`JsonUtility` はファイルにない項目を初めの値の
  まま読むので、足しても前のファイルを読める）。
- **`ProfileStore`**: `persistentDataPath/Profile/profile.json`（Windows では AppData\LocalLow の中。itch のアプリの更新でも消えない）。
  - 書くときは `profile.json.tmp` に書いてから置き換え、前のファイルを `profile.json.bak` に残す。
  - 読めないファイルは消さずに `profile.bad-日時.json` へ移し、`.bak` から読む（警告）。どちらも読めなければ新しく作る（エラー）。
  - この版より新しいビルドが書いたファイル（形式の版が大きい）は、読めても保存しない（新しい版の項目を消さないように）。
  - 手で書き換えた値（負のポイント・重なった持ち物）は読むときに正す。
  - シミュレーションは読まない（試合の結果に関わらない）。`Runtime/Profile` は版の指紋（T10-1）に入れない。
- テスト: `ProfileStoreTests`（7 件。ファイルがなければ新しく・保存して読み直す・切れたファイルは残して前の版から・どれも読めなければ新しく・
  新しい版のファイルは上書きしない・手で書き換えた値を正す・ポイントの規則）。

### 6.4 T10-4 色覚・揺れと光・表示の大きさ・操作の説明の機器（2026-12-15）

- 調べたこと（出典は 7 章）:
  - **色覚**: IGDA の GA-SIG は「画面全体に色のフィルターを掛ける色覚モードは作らない」を勧める（全部の色がずれてほかの人と同じ物が見えなくなり、
    色覚の型と重さが人ごとに違うので合わない）。代わりに、見分けに使う色（人・チーム・良い ／ 悪い）だけを見分けやすい組に入れ替え、色だけで
    伝えない（形・文字・位置を添える。Game Accessibility Guidelines）。Baldur's Gate 3 のフィルターの不評（PC Gamer）も同じ指摘。
  - **揺れと光**: Xbox Accessibility Guidelines の 117（画面の揺れ・ぼかしを弱める・切る設定）と 118（光過敏の発作。強い点滅を減らす）。
  - **文字と表示の大きさ**: XAG 101（文字を大きくできる。目安は 200% まで）。この作品の試合の表示は OnGUI の画素で描いているので、表示の部品ごとに
    画面の端を軸に大きくする（文字だけを大きくすると札からはみ出す）。
  - **操作の説明の機器**: Android と ChromeOS のゲームコントローラーの指針（最後に触った機器に合わせて、設定を開かずにすぐ説明を切り替える）、
    マルチプラットフォームの UI の記事（入力の種類ごとに説明を出し分ける）。スティックを倒しただけでは切り替えない（ちらつかないように、ボタンを押したとき）。
- **`AccessibilitySettings`**（`Runtime/Settings`）: COLOR VISION（OFF ／ RED-GREEN ／ BLUE-YELLOW）、SCREEN SHAKE と FLASH（0〜100% を 10% ずつ）、
  HUD SIZE（100・115・130・150%）、BUTTON PROMPTS（AUTO ／ KEYBOARD ／ GAMEPAD）。PlayerPrefs に保存（`Options.ColorVision` など）。描く処理は
  毎フレーム読むので `Current` に読んだ値を持つ。**どれも見た目だけ**（シミュレーション・入力・試合の結果に関わらない。ネットワーク対戦でも人ごとに
  違ってよい）。初めの値は今までと同じ見え方。
- **オプションの ACCESSIBILITY のページ**（`OptionsScreen.PageKind.Access`。PAGE の左右の 4 ページ目。GENERAL の左）: 5 つの項目と RESET ACCESSIBILITY、
  下に項目の意味の説明（日本語 ／ 英語）。
- **A-5 色覚** `ColorVisionPalette`（`Runtime/Presentation`）: 人の 8 色・チームの 4 色・キルログの 2 色（撃破した人 ／ された人）を、型ごとの組に入れ替える。
  色は、色覚のシミュレーション（Machado ほか 2009、重さ 1.0）の下の CIEDE2000 の色差の最小が大きくなるように選んだ（色差が 10 くらいから見分けやすい）。

  | 組 | 今の色の色差の最小 | 補正の色の色差の最小 |
  |---|---|---|
  | 人 8 色（RED-GREEN） | 1 型 0.1・2 型 3.7 | 1 型 16.8・2 型 17.2（普通の見え方 16.6） |
  | 人 8 色（BLUE-YELLOW） | 3 型 8.5 | 3 型 20.3 |
  | チーム 4 色（RED-GREEN） | 1 型 5.9・2 型 11.3 | 1 型 25.2・2 型 28.5 |
  | チーム 4 色（BLUE-YELLOW） | 3 型 19.7 | 3 型 35.0 |
  | キルログ（RED-GREEN） | 2 型 15.5 | 2 型 58.0（緑と赤 → 空色と橙） |

  - 人の色は `TeamColors.Player`、チームの色は `TeamColors.Of` を通すので、右上の札・頭上の札・誘導の札・照準・キャラクター選択の印・待機所の名前の色に
    まとめて効く。チームの名前（RED・BLUE…）はそのまま（色の名前を文字でも出しているので、色だけに頼らない）。
  - キャラクターの 3D の体の材質の色は、シーンを作るときに焼いた色のまま（V-13 でキャラクターのモデルを作るときに、同じ組を使う）。
- **A-6 揺れと光**: SCREEN SHAKE は FATAL の空気の波の揺れ・押し・色収差（`ScreenShockwaves.Submit`）に掛ける（ほかに画面を揺らす処理はない）。
  FLASH は全画面の白い光（`BurstEffectView`・始まりの演出の白い光 `MatchHud`）、爆発の閃光（`LayeredExplosionView`）、コイルガンの閃光
  （`CoilDischargeView`）、落雷の空の光（`LightningStrikeView`。稲妻の線はそのまま）、空気の波の縁の光、必殺技の暗転（0% でも 55% は暗くする。
  必殺技の名前の文字は薄くしない。`SuperFlashHud`）に掛ける。
- **A-7 表示の大きさ** `HudScale`（`Runtime/Presentation`）: OnGUI の初めに `GUIUtility.ScaleAroundPivot` で、部品ごとの画面の端を軸に大きくする。
  右上の札（右上の角）、下の技の札（下の真ん中。ローカル対戦は自分の場所に収まる大きさまで）、タイマーとお知らせの札（上の真ん中。お知らせは
  大きくした中で見えている幅で並べ直すので、タイマーの右・右の札の左に収まる）、コンボ（左上）、トレーニングの表示（右下）。キャラクターと重なったら
  透かす処理（`HudOcclusion`）へは、大きくした後の画面の四角を渡す（`HudScale.ToScreen`）。始まりの演出・結果の画面・頭上の小さな表示は大きくしない。
- **U-8 操作の説明の機器** `InputPrompts`（`Runtime/UI`）: 最後にボタンを押した機器（`InputSystem.onAnyButtonPress`）を覚えて、操作の説明の
  「キー ／ ボタン」の組（「Enter ／ A: 決定」）を、その機器の方だけにする（キーボード「Enter: 決定」、ゲームパッド「A: 決定」）。
  - 左がキーボードのキーの名前、右がゲームパッドのボタンの名前（A・B・X・Y・LB・RB・LT・RT・START・SELECT など）の組だけを入れ替える
    （「個人戦 ／ チーム対戦」「ALL / TEAM」は変えない）。
  - 当てた所: 各画面の右下の操作の説明（`MenuUiBuilder.CreateHint`。`LocalizedText.DevicePrompts`）、一時停止の説明、キャラクター選択の説明
    （ローカル対戦は人ごとに機器が違うので組のまま）と F1 の技の説明を閉じる文、観戦の説明、下の技の札のキー（Q ／ LT。ローカル対戦は組のまま）。
  - キーの割り当てを変えた後の名前には、まだ合わせていない（技の札は Q・E・R ／ LT・RT・Y の決まった名前。残り）。
- 版の指紋（T10-1）に入らない `Runtime/Settings`・`Runtime/Presentation`・`Runtime/UI` と、指紋に入る `Net/OnlineRunner`・`Net/OnlineMenu`・
  `Runtime/Simulation/LocalMatchRunner`（人の色を `TeamColors.Player` に通しただけ）を変えたので、この版から版の指紋が変わる（前の版とはつながらない）。
- 近道: 試合のシーンとメニューだけを作り直す `FlowSceneBuilder.BuildMatchesAndMenu`（ステージは作らない）。
- テスト: `AccessibilityTests`（EditMode。初めの値は今までどおり、保存と範囲の外の値、組の入れ替え 7 例、設定が最後の機器より優先、
  補正の色の色差の最小〈Python と同じ式を C# で〉、今の色が 2 型で見分けにくいこと）、`OptionsTests.Accessibility_RowsAreSaved_AndPromptsFollowTheDevice`
  （PlayMode。ページの値の変更・保存・描く処理の値・右下の説明がゲームパッドのボタンだけになる・RESET）。

### 6.5 T10-5 カスタムルールとステージの危険の ON/OFF（M-1・M-2。2026-12-15）

- 調べたこと（出典は 7 章）:
  - **スマブラ SP**: 「ルール」の画面で時間・ストック・アイテム・ステージギミックなどを変え、名前を付けたプリセットとして保存して選ぶ（30 個まで）。
    大会のルールでは**ステージギミックを切る**のがふつう（危険で試合が決まらないように）。
  - **Brawlhalla のカスタムの部屋**: 部屋の主（ホスト）が Game Rules（形式・時間・ストック・ダメージの倍率・ギミック）を決め、入った人には
    決まったルールが見える。大会用の決まったプリセットは変えられない。
  - 取り出した原則: **今の遊び方を「STANDARD」として固定**し、変えたいときは別のプリセットに保存する（いつもの遊び方が壊れない）。**変えた所が
    一目で分かる**（値に印）。ネットワーク対戦は**ホストが決めて全員に見せる**。危険を切っても、動きのギミック（足場・風・ジャンプ台・水）は残す
    （ステージの個性は残す）。
- **`CustomRules`**（`Core/Match`）: 8 つの項目を「選び方の番号」で持つ。初めの値（`Standard`）は今の遊び方と同じ値。`ApplyTo` で `MatchRules` に入れる。

  | 項目 | 選び方 | 入れる `MatchRules` の値 |
  |---|---|---|
  | TIME LIMIT | 2・**3**・4・5・7・10 分 | `DurationTicks`（時間の制限なしの試合〈ネットワーク対戦の TIME LIMIT: OFF〉は制限なしのまま） |
  | RESPAWN TIME | 2・**3**・5 秒 | `RespawnDelayTicks` |
  | COIN RESPAWN | FAST 6・**NORMAL 10**・SLOW 15 秒 | `CoinSpawnIntervalTicks` |
  | KO REWARD | OFF・LOW・**NORMAL**・HIGH | `KoRewardBase` 0・10・**20**・40、`KoRewardPerRank` 0・5・**10**・20、`KoRewardMaxBonus` 0・15・**30**・60 |
  | HIT DROP | OFF・LOW・**NORMAL**・HIGH | `HitDropPercent` 0・5・**10**・20%、`HitDropMax` 0・5・**10**・20 枚 |
  | CATCH-UP | OFF・LOW・**NORMAL**・HIGH | 2・3・4 位以下の毎秒のゲージ（0.1% 単位）: 0/0/0・3/5/10・**5/10/20**・10/20/40 |
  | WANTED | **ON**・OFF | OFF は `WantedHeldCoins` を `int.MaxValue`（だれも WANTED にならない） |
  | STAGE HAZARDS | **ON**・OFF | 新しい `MatchRules.StageHazards`（M-2） |

  （太字が STANDARD。）値は試合の開始のメッセージの `MatchRules` で全員へ届く（今までの仕組みのまま。新しい通信の形は待機所の表示だけ）。
- **M-2 ステージの危険の ON/OFF** `StageHazardRules`（`Core/Simulation`）: `StageHazards` が OFF の試合では、`SimWorld` を作るときに危険を
  ワールドに入れない（全員が同じルールで同じように除くので決定論は保つ）。
  - 除く: 危険（溶岩の噴泉・落雷・つらら・噴石・オーブンの炎・プラズマ球・レーザーの網など `Hazard`）、吹雪、悪魔の手、周期で満ちる水と激流（下水道の放流）。
  - 除く仕掛け: 赤外線とミサイル、ピッチャーマシン、ドーナツフライヤー、カワウソ・鹿・ペンギン・ビーチボール・鯉。
  - 残す: 足場・風・ジャンプ台・発射台・加速リング・コイルガン・梯子・ワープ・いつもある水（海・池）。アオサギ（足のアンカー）・鬼火の輪
    （コインをくれる）・木人（攻撃したときだけ動く）。THIEF はワールドにないギミックは奪えない。
  - 見た目と音: `StageHazardVisibility`（`Runtime/Presentation`）が、試合のワールドを作ったときに、除いた危険の置き場の子を隠し、描画と見た目の
    部品を止める（置き場の物体そのものは消さない。ステージのギミックを集める処理が動いていない物体を数えないので）。危険を入れる試合では元に戻す。
    危険の音はワールドにある危険だけを鳴らすので、除けば鳴らない。
- **オプションの RULES のページ**（`OptionsScreen.PageKind.Rules`。ITEMS と ACCESSIBILITY の間。GENERAL から左 2 回）: PRESET（STANDARD ／
  CUSTOM 1〜3）、8 つの値、RESET PRESET。STANDARD の値は変えられず、変えようとすると「PRESET で CUSTOM 1〜3 を選んでください」と案内する。
  STANDARD と違う値には「*」、PRESET には変えた項目の数（`CUSTOM 1 (2)`）。保存は `RuleSettings`（`Runtime/Settings`。PlayerPrefs の
  `Rules.Preset` と `Rules.Custom1〜3` の JSON。読めない値は STANDARD の値に戻して警告を出す）。
- 当てる所: ローカル対戦とシングルモード（`LocalMatchRunner.StartMatch`）、ネットワーク対戦（ホストの部屋の初めの値がオプションのプリセット。
  待機所の **RULES** の項目〈だれでも見える・変えられるのはホスト〉でプリセットを回す。`OnlineSession.Rules`、ロビーのメッセージの最後に
  プリセットの番号と 8 バイト `LobbyRules`。試合の開始のときにホストが入れる）。トレーニングは今のまま。
- 版の指紋に入る Core・Net を変えたので、この版から版の指紋が変わる（状態の形式は変えていない。`MatchRules` の新しい値は開始のメッセージの JSON に乗る）。
- テスト: `CustomRulesTests`（dotnet。STANDARD は今のルールのまま、全部の項目が入る、時間の制限なしはそのまま、回る、バイトの往復と壊れた値、
  保存した範囲の外の値、危険を切ると危険と仕掛けだけ除く、友好的な仕掛けは残す、危険を切っても決定論）、`NetMessagesTests.Lobby_CarriesTheMatchRules`、
  `OnlineSessionTests.ClientsSeeTheHostsCustomRules_AndPlayTheMatchWithThem`（ホストのプリセットがクライアントに見え、試合の値になり、ずれない）、
  `OptionsTests.Rules_CustomPreset_IsSaved_AndReachesTheLocalMatch`（PlayMode。STANDARD は変わらず案内、CUSTOM 1 の保存、火口のシングルモードの
  試合に制限時間と危険の OFF が入り、危険の見た目が止まる）。
  - 結果: ✅ dotnet 807 件すべて成功、✅ Unity のバッチモードの EditMode（Net・指紋など）75 件と PlayMode（オプション・ネットワーク・シングル・
    ローカル・流れ・結果・ギミック）25 件が成功（待機所の項目の短い表記の一覧に `RULES: ` を足した）。

### 6.6 T10-6 コインの連鎖と撃破技の溜め（S-3・S-8。2026-12-15）

- 調べたこと（出典は 7 章）:
  - **スマブラのスマッシュ攻撃の溜め**: ボタンを押し続けると、技ごとに決まった所で止まって最長 60 フレーム（1 秒）ためられ、最後までためると
    威力が 1.4 倍（Brawl・for・SP。DX は約 1.367 倍）。ためている間は光って揺れ、無防備になる（読まれると打たれる）。ためる所は判定の前。
  - **コインを続けて拾う音**: 続けて拾うたびに音の高さが上がり、少し間があくと元に戻る（マリオのコインは高い価値ほど高い音、Godot・Roblox の
    作り方の記事は「1 枚ごとに半音か音階で上げ、1 オクターブで止める」「1〜数秒あいたら戻す」）。拾う道筋がそのまま音階になって気持ちよい。
  - 取り出した原則: 溜めは**判定の直前で止めて**、離せばすぐ出る（いつもの発生を変えない。軽く押しただけなら今までどおり）。溜めの**強さは段階で
    見える**（色と音）。連鎖は**ボーナスに上限**を付け、**固まって出るコイン（ホットエリア・ドロップ・100 枚）は数えない**（一度に大きくなりすぎない）。
- **S-3 コインの連鎖**（`FieldCoinRules`。`MatchRules.CoinChain`・`CoinChainWindowTicks` 3 秒・`CoinChainMaxBonus` 5【仮】）:
  ステージに浮かんでいるコイン（ふつうの出現地点のコイン `FieldCoinRules.IsStageCoin`）を、前に拾ってから 3 秒以内に続けて拾うと、2 枚目から
  +1・+2…（+5 まで）のボーナスのコイン。ボーナスは台帳の新しい取引 `CoinEventKind.ChainBonus`（拾ったコインの番号で 1 回だけ。総量に「生成」として
  数える）。連鎖の数と最後に拾ったティックは `CharacterState.CoinChain`・`CoinChainTick`（状態の形式は版 40）。
  - 表示（`CoinHud`）: 2 枚目からは「+n」の下に「CHAIN ×k」（金 → 橙 → 赤み）。連鎖が続いている間は、頭の上の所持コインの数の下に、次を
    つなげられる残りの時間の細い線。音（`CombatSoundEvents.ChainPitch`）: つなぐたびに長音階で 1 つずつ高く、8 枚目からは 1 オクターブ上
    （`GameAudio.PlayPitched`）。
- **S-8 撃破技の溜め**（`CombatTuning.KoChargeMaxTicks` 60・`KoChargeBonusPercent` 40・`KoChargeFatalDropPercent` 50【仮】。`MatchRules.KoCharge`）:
  撃破技を出して攻撃ボタンを押し続けると、判定（技の効果）が出る 1 ティック前で止まってためる（`ActionController` の `HoldKoCharge`。最長 1 秒、
  離すとすぐ出る）。ためている間は技の動きを止め、慣性と重力のまま（`ActionController.ApplyMotion`）。攻撃されたら、ためた分は消える。
  - 強さ（`AttackPower.Of`。`PowerSource.KoCharge`）: ためた長さに比例して威力と吹き飛びに +40% まで。打つ直前の速さで強くなる撃破技（STANDARD）は
    FATAL になる速さが最大で半分（14 → 7 m/s）まで下がり、ほかの撃破技は最後までためると FATAL。
  - ためられる撃破技: 判定のある撃破技（STANDARD・RISK TAKER・STORM RUNNER・SPACE TRAVELER・SOLDERER・THIEF）。JUGGERNAUT の地上技（押し続けて
    回る技）と PASTRY CHEF のスケール（判定のない技）は、その技の決まりのまま（`CombatTuning.KoChargeTick` が -1）。行動の速さの強化で
    フレームを飛ばしても、ためる所は飛ばさない。CPU はためない（攻撃を続けて押さない）。
  - 状態: `ActionState.KoCharge`（ためた長さ）・`KoCharging`（このティックにためていたか）。
  - 表示と音（`ChargeAuraView`）: ALL IN と同じオーラで、ためた長さの 1/4 ごとに白 → 緑 → 青 → 紫、最後までためたら虹。段階が上がるたびに光と
    音（`ChargeUp`、最後は `ChargeMax`）。技の出る側に流れる矢印。当たったときは、いつもの命中・FATAL の演出。
- **カスタムルール**（T10-5 の RULES）に **COIN CHAIN**・**KO CHARGE**（ON ／ OFF）を足した（`CustomRules.RowCount` 10。待機所のルールのメッセージも
  10 バイト）。OFF の試合は、`SimWorld` が全員の調整値の溜めの長さを 0 にした写しを使う（もとの調整値は書き換えない）。
- ついでに直した不具合: 金庫の鍵（アイテム。拠点で確定した枚数の 10% のボーナス）が、台帳に「報酬の種類ではない」と断られて一度も足されていなかった
  （`CoinLedger.Reward` が `ItemBonus` を受け付けるようにした）。
- テスト: `CoinChainTests`（2 枚目から +1…+5、3 秒を過ぎたら数え直す、OFF ならボーナスなし、ステージのコインだけ数える、同じ入力で同じ結果、
  金庫の鍵のボーナスが確定する）、`KoChargeTests`（判定の前で止まって最長までためる、離すとすぐ出る、軽く押すといつもの発生、ふつうの攻撃は
  ためない、威力と FATAL の速さ、速さで強くならない撃破技は最後までためて FATAL、ためられる技、ルールを切ると止まらない、同じ入力で同じ結果）、
  `CustomRulesTests`（10 の項目）。コインを続けて拾う前からのテスト（`FieldCoinTests`・オールインのフィーバー）は連鎖を切って調べる。
- ついでに直した不具合（2 つ目）: 試合の開始の演出の途中でシーンを閉じると、カメラが先に壊されて `MatchIntroCamera` が例外を出していた
  （オプションの PlayMode のテストで見つかった。戻すカメラがなければ何もしない）。
- 結果: ✅ dotnet 822 件、✅ Unity の EditMode 87 件（`NetMessagesTests`・`OnlineSessionTests`・`CoinChainTests`・`KoChargeTests`・`CustomRulesTests`・
  `FieldCoinTests`）、✅ PlayMode（オプション・シングル・ローカル・ネットワーク・トレーニングの流れ）。オーラ・音・表示の見え方は ⚠️ 未検証（8.6）。

### 6.7 T10-7 ミッションサバイバル（M-10。2026-12-15）

- 調べたこと（出典は 7 章）:
  - **メイド イン ワリオ**: 指示は 1 語か 2 語で大きく出し（「よけろ！」）、数秒で決着し、成功・失敗はその場ですぐ分かる。何問かごとに速くなり
    （Speed Up!）、ボスの後で速さが戻る。→ 文は短く大きく、制限時間は 2 問ごとに短く、ラウンドの初めで元に戻す。
  - **Roblox の In This World（サイモンセッズ）**: 「Get Ready」の数秒の後に命令を出し、命令ごとに短い制限時間、脱落した人は画面に名前が出る。
  - **Fall Guys**: 脱落した人も楽しめるように、観戦して面白いラウンドを作った（開発者の Q&A）。一方で、観戦する相手を毎回選び直すのが不評だった。
    → 脱落した人はカメラが自動でステージ全体を見せる。だれがクリア・失敗・脱落したかを全員の札で見せる。
  - **パーティーゲームの脱落**: 長く待たされる脱落はつまらない（TV Tropes・Wikipedia のパーティーゲーム）。→ ラウンドは短く、最後の 1 人が
    決まったら全員がすぐ復活する。全員が失敗したらだれも脱落しない。
- 規則（`Core/Match/MissionRules.cs`。`MatchRules.Game`・`MissionTargetPoints` 3・`MissionStartSeconds` 10・`MissionShortenEvery` 2・`MissionMinSeconds` 5）:
  - 試合が始まると、試合の種から選んだミッションを 1 つ全員に出す（同じミッションは続けて出ない。拠点のないステージと 7 秒より短いときは「拠点に触れろ」を
    出さない）。制限時間は初め 10 秒、2 問ごとに 1 秒短く、5 秒まで。判定は制限時間の終わり。
  - 達成できなかった人は脱落（`CombatState.Eliminated`。復帰を待つ人と同じく見えず、触れない）。残りが 1 人（チーム対戦は 1 チーム）になったら、
    その人（チームの全員）に 1 ポイント、全員が出現位置から復活して次のラウンド（制限時間も 10 秒に戻る）。だれかが決めたポイントに届いたら、
    2 秒後に試合が終わり、ポイントの順で順位。
  - ミッション 14 種（`MissionKind`。`MissionRules.Catalog`）: 達成（コインを 3 枚増やせ・ワイヤーを 3 回つなげ・だれかに攻撃を当てろ・8m 上へのぼれ・
    拠点に触れろ・スタートから 20m はなれろ・攻撃を 4 回出せ）、回避（地面に触れるな・攻撃を受けるな・ワイヤー禁止・止まるな。初めの 1 秒は数えない）、
    終わり方（左側で・右側で・空中で終われ）。
  - 状態: 人ごとの `CharacterState.Mission`（`MissionStatus`: ポイント・結果・数・始まりの位置など）、試合の `MatchState` のミッションの欄
    （何問目・種類・始まり・制限時間・次のミッション・ラウンド・ラウンドの勝者・全員失敗）。状態の形式は版 41（`StateCodec`）。順位は
    `TeamRules.ScoreOf(states, i, rules)`（ミッションの試合はポイント）。
- 仮に決めたこと【仮】（D-108。変えてよい）:
  - 全員が失敗したら、だれも脱落しない（次の問題へ進み、2 問ごとの短縮は続く）。
  - ミッションの途中で撃破されたら失敗（クリアした後なら失敗にしない）。脱落は判定のときに決める（クリア・失敗は決まった瞬間にその場で見せる）。
  - ミッションの試合では拠点でコインを確定しない（ミッションの「拠点に触れろ」の目印として残す）。制限時間はなし（ポイントで終わる）。
  - チーム対戦は、最後に残ったチームの全員に 1 ポイント、チームの点はチームのいちばん多い人。
  - CPU はミッションを知らない（いつもどおりに動く）。シングルモードで遊ぶとき CPU が早く脱落しやすい（残課題）。
- オプションの **RULES**: プリセットに **MISSION**（決まった値のミッションの試合）を足した（STANDARD・MISSION・CUSTOM 1〜3。`RuleSettings.MissionPreset`）。
  CUSTOM には **GAME**（COINS ／ MISSION）・**MISSION POINTS**（1〜10）・**MISSION TIME**（初めの秒数 5〜20）・**SHORTEN EVERY**（何問ごとに 1 秒短く。
  1〜5 ／ OFF）・**MISSION MIN TIME**（最低の秒数 3〜10）の 5 つ（`CustomRules.RowCount` 15。待機所のルールのメッセージも 15 バイト）。
  項目が増えたので RULES のページはスクロールする。前の保存（CUSTOM 1〜3 が 1〜3）は新しい番号へ移す。
- 表示（`MissionHud`。試合の HUD を作るビルダー `SandboxWireSceneBuilder.CreateMatchHud` がどの試合のシーンにも置く。ミッションの試合のときだけ描く）:
  - ミッションが出た瞬間に、画面を横切る帯へミッションの文を大きく（達成は水色・回避は橙・終わり方は紫。下に「時間内に」「時間切れまで」
    「時間切れの瞬間に」）と告知の音。その後はタイマーの下の札にミッションの文・ラウンドと何問目か・先取のポイント、右に自分の進み具合
    （「2 / 3」「5 / 8m」、終わり方のミッションは今の状態で OK ／ NG）。その下に全員の札（クリアは緑・失敗は赤・脱落は灰色と OUT）。
  - タイマー（`MatchHud`）は「MISSION」と残りの秒、バーはミッションの制限時間に対する残り、残り 3 秒から赤く脈打って 1 秒ごとに音。判定から次の
    ミッションまでは「NEXT」。
  - 自分の結果は決まった瞬間に画面の真ん中の上へ大きく「CLEAR!」（音）／「FAILED」（音）、判定で脱落したら「OUT」と「次のラウンドで復活」。
    判定の後は札に「OUT: 名前」「全員クリア！」「全員失敗 —— 脱落なし」。ラウンドの勝者が決まったら帯に「名前 +1 POINT」と「ラウンド n · 2 / 3 ポイント」。
  - 脱落している間はカメラがステージ全体を見せ（`CameraZoom.SetSpectatorOverview`。JUGGERNAUT の構えの全体表示とは別の頼みにして、ぶつからない
    ようにした）、下に「脱落 —— 次のラウンドまで観戦」。
  - 右上の札・結果・競技場の電光掲示板は、ミッションの試合では確定コインの代わりにポイント（星の印と「PT」。`PlayerStatusPlate.Look.Points`）、
    脱落した人は灰色に「OUT」。試合の終わりは「名前 WINS!」と「3 ポイント先取」。
- テスト: `MissionRulesTests`（制限時間の短くなり方・選び方が決まっていて続けて同じものが出ない・拠点のないときの除外・試合の始まりで最初の
  ミッション・左で終われで脱落とポイントと次のラウンドの復活・全員失敗でだれも脱落しない・決めたポイントで終わってポイントの順・地面に触れるなの
  猶予・撃破で失敗・攻撃 4 回でクリア・チームの全員にポイント・撃破されてもポイントは残る・同じ入力で同じ結果・コインの試合にはミッションなし）、
  `CustomRulesTests`（15 の項目・MISSION の値・壊れたバイト）、`StateCodecTests`（版 41 のチェックサム）、PlayMode の `OptionsTests`（MISSION の
  プリセットは変えられない・RULES のスクロール）と `MissionModeTests`（MISSION のプリセットでシングルモードの試合 → 最初のミッションの文・帯・
  タイマー → 判定の結果の行と NEXT → 次のミッション）。
- 結果: ✅ dotnet 836 件、✅ Unity の EditMode 73 件（`MissionRulesTests`・`CustomRulesTests`・`NetMessagesTests`・`OnlineSessionTests`・`StateCodecTests`）、
  ✅ PlayMode 26 件（`MissionModeTests`・オプション・シングル・ローカル・ネットワーク・流れ・右上の札・アディショナルタイム・JUGGERNAUT の表示）。
  帯・札・音・観戦のカメラの見え方は ⚠️ 未検証（8.7）。

### 6.8 T10-8 タイムアタック（M-4。ローカルの記録。2026-12-15）

- 調べたこと（出典は 7 章）:
  - **Polytrack・トラックマニア**: 何度もやり直すゲームでは、やり直しが一瞬なことがいちばん大事（キー 1 つで始めからやり直せる。読み込みを
    待たせない）。トラックマニアはチェックポイントごとに時間と自己ベストとの差を出す（Openplanet の Split Times は速い 青・遅い 赤・同じ 灰色）。
  - **Celeste**: 速さを競う人のためにゲームの中にタイマーを持ち、読み込みの時間を入れない（PC の速さで記録が変わらない。speedrun.com の
    「ゲームの中の時間」の考えも同じ）。面ごとの記録を残す。
  - **TV Tropes の Time Trial・Racing Ghost**: 1 人で同じコースを走り、前の自分と比べる遊び。比べる相手（自己ベスト・区切りの差）があるほど
    続けたくなる。→ 自分の幽霊（ゴースト）はリプレイ（T10-10 V-4）ができてから考える。
- 規則（Core。`Core/Match/TimeAttackRules.cs`、`MatchRules.Game = TimeAttack`・`TimeAttackEndDelayTicks` 120、`MatchState.ClearTick`）:
  - ステージのふつうの出現地点（`CoinSpawnKind.Regular`）に、試合の始まりに 1 枚ずつ出る。拾った地点には出直さない（`FieldCoinRules` が
    拾った地点に「もう出ない」印を付ける）。全部の地点のコインを拾ったティックがクリアで、2 秒後に試合が終わる。落としたコイン・技で出た
    コインは数えない。撃破されたらいつもどおり復帰を待つ（その間も時間は進む。落ちるのが罰になる）。
  - クリアの時間は、カウントダウンの後（ROLL! のティック）からクリアのティックまでのティック数（`TimeAttackRules.ElapsedTicks`）。読み込みの
    時間は入らないので、PC が違っても同じ入力なら同じ時間（記録とランキングで比べられる）。
  - チェックサムは `ClearTick` を、クリアしたときだけ混ぜる（コインの試合のチェックサムは変わらない。状態の形式は版 41 のまま）。
    ロールバックへの影響はない（1 人用で、ネットワーク対戦では使わない）。
- 試合（`LocalMatchRunner`）: SINGLE の下の **TIME ATTACK** → キャラクター選択 → ステージ選択（CPU の強さは出ない）→ 1 人の試合（`GameFlow.StartLocal` の
  `timeAttack`。`GameFlow.LocalTimeAttack`）。
  - ルールは決まったもの（オプションの RULES・ITEMS は当てない。アイテムなし・ステージの危険あり）、時間の制限なし（ホットエリア・100 枚のコインも
    出ない）、拠点を置かない、WANTED を出さない（集めたコインを持ち歩くのが前提）。CPU は入れない。
  - **すぐやり直す**: Backspace（トレーニングの位置のリセットと同じキー）と、一時停止の **RETRY**（ゲームパッドはこちら）。2 回目からは
    カウントダウンを 2.5 秒に縮め、始まりの演出は終わりの方（突進の終わり → ON YOUR MARKS → GET READY…… → ROLL!）だけを等速で見せる
    （`MatchIntroTimeline.DesignTime`）。初めの挑戦はいつもの演出（ステージの名前を見せる）。
  - クリアしたら記録をプロフィールに保存する（`PlayerProfile.TimeAttack`・`TimeAttackRecord`。ステージとキャラクターの組ごとの自己ベスト。
    時間・4 つの区切り・日時・版の指紋。`RecordTimeAttack` は速いときだけ入れ替える）。
- 表示:
  - タイマー（`MatchHud`）は「TIME」と始まってからの時間（分:秒.百分の一。百分の一は切り捨て）、バーは残りのコイン。クリアしたら止まる。
  - タイマーの下の札（`TimeAttackHud`）: コインの印と集めた数「12 / 40」、右に自己ベスト、下に集めた割合のバーと 3 つの区切りの目盛り（届いたら金色）。
  - 区切り（集めた地点の 25%・50%・75%）に届いたら、札の下に「50%  -0.42」（自己ベストより速い 青・遅い 赤・同じ 灰色）と短い音。
  - 残りが 5 枚以下になったら、残りのコインへ画面の端の誘導表示（「COIN」、最後の 1 枚は「ラスト」で光る）。取り残しを探す時間を減らす。
  - カウントダウンの間は、下に「Backspace ／ 一時停止の RETRY: やり直す」。
  - 終わり: 帯に「CLEAR!」とクリアの時間。結果はクリアの時間・「NEW RECORD!」（虹色。自己ベストの更新。音）か「BEST 1:00.12 (+2.23)」・
    区切りごとの時間と差。結果の画面のボタンは **RETRY**・CHARACTER SELECT（タイムアタックのキャラクター選択へ戻る）・MAIN MENU。
  - ステージ選択では、案内の所に選んだキャラクターの自己ベスト（「自己ベスト  1:02.35」。`StageSelectScreen.SetStageNote`）。
  - メニューの絵はストップウォッチ（`MenuIcon.Shape.Stopwatch`。選ぶと針が回り、竜頭が押し込まれる）。
- 仮に決めたこと【仮】（変えてよい）:
  - 記録の単位は、手もとではステージ × キャラクター（キャラクターごとに比べられる）。ステージ全体のいちばん速い記録も出せる
    （`BestTimeOfStage`）。ネットワークのランキング（T10-25）の単位は D-109（ステージごと）。
  - 区切りは集めた地点の数の 4 等分（コインを取る順番は自由なので、場所ではなく数で区切る）。
  - やり直しのカウントダウン 2.5 秒（`LocalMatchRunner._timeAttackRetryCountdownTicks` 150）、終わりの余韻 2 秒、誘導表示は残り 5 枚から。
- テスト: `TimeAttackRulesTests`（始まりに全部の地点に出て拾った地点には出直さない・全部拾うとクリアして 2 秒後に終わる・数えるのはふつうの地点だけ・
  コインのないステージはクリアしない・同じ入力で同じクリアの時間とチェックサム・コインの試合は今までどおり・巻き戻しでクリアが戻る）、
  `ProfileStoreTests`（組ごとに速い記録だけ残す・保存して読める・手で書き換えた一覧を直す・時間の書き方）、PlayMode の `TimeAttackTests`
  （SINGLE → TIME ATTACK → キャラクター → ステージ（自己ベストの案内）→ 1 人・拠点なし・制限なし → コインを全部集めてクリア → 記録を保存・
  NEW RECORD!・RETRY → 短いカウントダウンで前の記録と比べる → 一時停止の RETRY → キャラクター選択へ戻ってステージ選択へ）、
  `SingleModeTests`（SINGLE の下のページから VS CPU）。
- 結果: ✅ 自動テスト済み（dotnet。843 件すべて成功）。✅ Unity のバッチモードで確認済み（クラウド。EditMode 49/49: `TimeAttackRulesTests` 7 件〈コインが出直さない・クリアと終わり・数えるのは普通の地点だけ・コインのないステージ・同じ入力で同じ結果・コインの試合は今までどおり・巻き戻しで ClearTick を保つ〉と `ProfileStoreTests` の 3 件〈速い記録だけ残す・保存と手で書き換えた一覧の直し・時間の書き方〉、PlayMode 19/19: `TimeAttackTests`〈メニューから全部集めて記録・保存・RETRY・Backspace・キャラクター選択へ戻る〉、`SingleModeTests` ほか）。シーン（Menu・Match_Local・Match_Online）はビルダーで作り直した。⚠️ 未検証: 見た目・音・操作感（8.8 の手順）

### 6.9 T10-9 試合の記録 v3（確定した入力・ルール・版。2026-12-15）

- 調べたこと（出典は 7 章）:
  - **決定論のリプレイ（Riot の決定論の連載・Gaffer On Games・Factorio）**: 同じ入力から同じ結果を出すゲームは、試合の始まりの条件と
    全員の入力だけを残せば試合を作り直せる（記録はとても小さい）。ただし、シミュレーションのコードが 1 か所でも変わると同じ入力から別の
    結果になり、記録は役に立たなくなる。Factorio は「リプレイはまったく同じ版でしか再生できない」と割り切り、StarCraft II は版が上がるたびに
    古いリプレイが再生できなくなる問題を抱えている（古い版の実行ファイルを残して再生する）。→ 記録には版の指紋と状態の形式の版を入れ、
    違う版では再生を断る（黙ってずれた試合を見せない）。
  - **ずれの検出（Riot・Factorio の desync・GDC 2024 のクロスプラットフォームの決定論）**: 入力だけでは、ずれたことに気づけない。一定の
    間隔で状態のチェックサムを記録して、再生しながら比べると、どこからずれたかが分かる。
  - **巻き戻しと早送り（USPTO の特許 6699127・GDC の Overwatch のリプレイの講演）**: 入力だけの記録は「始めから進める」しかできないので、
    途中へ飛ぶには一定の間隔で状態の写し（キーフレーム）を取り、いちばん近い写しから進める。Overwatch は試合中の状態の差分を保存して
    巻き戻している。→ 再生する側で、進めながら 5 秒ごとに状態の写しを取る（ファイルには入れない。ファイルを小さく保つ）。
  - **何を記録するか（ロールバックの対戦）**: 予測した入力は外れることがあるので、全員の入力がそろって確定したティックの入力だけを残す。
- 形式（Core。`Core/Replay/MatchRecording.cs`。形式の版 3）:
  - 頭に「AIRREPLY」と形式の版（圧縮しない。版が違えば中身を読む前に断れる）。続きは Deflate で圧縮した本体: 状態の形式の版（今は 41）・
    ティックの速さ・**版の指紋**（`BuildFingerprint`。T10-1 と同じ）・**試合の設定**（`ReplaySetup` の JSON）・人数・始まりのティック・
    ティック数・人ごとの入力（同じ入力が続く所は回数でまとめる）・**チェックサム**（60 ティックごと）・終わりの印・本体の FNV-1a のハッシュ。
  - 壊れたファイル・別の物・新しい版・古い状態の形式は、それぞれ理由つきの例外（`MatchRecordingException.Problem`: NotARecording ／
    NewerFormat ／ OlderFormat ／ Corrupt）。展開は 64MB まで（壊れたファイルで止まらない）。長さは 1 時間まで。
  - 4 人・15 秒の試合で 40KB より小さい（テストで確かめる）。
- 記録する物（`Core/Replay/MatchRecorder.cs`）と再生（`Core/Replay/MatchPlayback.cs`）:
  - 記録はティックの順に、そのティックの全員の入力を足す（飛ばしたティック・2 回目のティックは例外）。60 ティックごとにワールドの
    チェックサムを足す。**記録はシミュレーションに書き込まない**（読むだけ）。
  - 再生は `SimWorld` を設定から作り直し、入力を 1 ティックずつ与えてチェックサムを比べる（`DivergedAt`）。300 ティックごとに状態の写しを取り、
    `SeekTo` で前後へ飛ぶ（前へ戻るときと、先の写しがあるときは、いちばん近い写しから進める）。
- 試合の設定（`Runtime/Simulation/ReplaySetup.cs`）: モード（LOCAL ／ SINGLE ／ TIME ATTACK ／ ONLINE）・ステージのシーンと番号・
  ルール（`MatchRules` 全部）・キャラクターの調整値（使う分だけ）と人ごとの選び・名前・出現位置・向き・チーム・持って始めるアイテム・
  CPU の強さ・拠点なし・日時。読み込みでは数・範囲・調整値・ルールを検査する（`Validate`）。
  - **ローカルの試合は、設定を JSON にして読み直した物からワールドを作る**（`MatchWorldFactory.FromStored`）。記録と試合が同じ設定から
    できていることが作り方で保証される（書き忘れた値があっても、記録と試合がずれるのではなく、試合の方もその値で動く）。
  - ステージの地形・ギミック・コインの地点などはシーンから読む（`MatchStage.FromScene`）。記録には入れない（版の指紋が同じならシーンも同じ）。
- いつ・どこに残すか（`Runtime/Simulation/ReplayCapture.cs`・`Runtime/Profile/ReplayStore.cs`）:
  - ローカル・シングル: 全員の入力（CPU の入力も。CPU は `CpuPlayer.Think` が決めた入力を、人と同じに記録する）。
  - ネットワーク対戦: 全員の入力が確定したティックだけ（`RollbackSession.TickConfirmed`）。チェックサムは確定したティックの物
    （`TryGetConfirmedChecksum`）。観戦の人はホストから届いた確定した入力（`SpectatorSession.LastInputs`）。だれの PC でも同じ記録になる。
  - 試合が終わってから 2 秒（`TailTicks` 120）記録を続けたら（結果の前の決着の場面まで）、**最近の試合**（`Replays/Recent`。新しい順に
    20 個まで。古い物から消す）に保存する。終わる前に抜けた試合は、30 秒以上なら保存する。再戦・メニューへ戻る・ゲームを終えるときにも
    途中までを保存する。
  - タイムアタックは最近の試合に入れず、自己ベストを更新した走りだけ `Replays/TimeAttack/{ステージ}__{キャラクター}` に残す（やり直しの
    たびに増えない。ゴーストとランキングの材料）。
  - 保存に失敗しても（ディスクがいっぱい・書けない）ログに書くだけで、試合は止めない。書き込みは一時ファイルに書いてから入れ替える
    （途中で止まっても壊れたファイルを残さない）。
  - 保存先: Windows では `%USERPROFILE%\AppData\LocalLow\<会社名>\AIRERAGE\Replays\`（Unity の `persistentDataPath`）。
- ロールバックへの影響: ない。記録は確定した入力を読むだけで、送る物・状態・チェックサムは変えていない（状態の形式は版 41 のまま）。
  ネットワークのメッセージも変えていない。
- 仮に決めたこと【仮】（変えてよい）: チェックサムの間隔 60 ティック、再生の状態の写しの間隔 300 ティック、終わりの後の 2 秒、
  最近の試合 20 個、途中で抜けた試合は 30 秒から残す、長さの上限 1 時間。
- テスト: `MatchRecordingTests`（Core。HELL の CPU 4 体の 15 秒の試合を記録 → 書き出し → 読み込み → 再生してチェックサムがすべて合う・
  40KB より小さい／入力を書き換えるとずれたティックが分かる／前後へ飛んでも同じ状態／壊れたファイル・別の物・新しい版・古い状態の形式を
  理由つきで断る／記録の上限と順番／ストリーム）、`OnlineSessionTests`（3 人のネットワーク対戦〈遅延・ゆらぎ・欠落あり〉で、全員の記録の
  入力とチェックサムが同じで、記録から試合を作り直すと終わりまでずれない）、PlayMode の `ReplayRecordingTests`（CPU 4 体のシングルの試合を
  記録し、記録から作り直したワールドが試合と同じチェックサムと状態になる・メニューへ戻ると最近の試合に残る・短すぎる試合は残さない）、
  `TimeAttackTests`（自己ベストの走りを残し、最近の試合には入れない）。
- 結果: ✅ 自動テスト済み（dotnet。850 件すべて成功。`MatchRecordingTests` 7 件を含む）。✅ Unity のバッチモードで確認済み（クラウド。
  EditMode 78/78: `MatchRecordingTests`・`OnlineSessionTests`〈3 人のネットワーク対戦の記録が全員で同じで、記録から終わりまでずれずに作り直せる〉・
  `ProfileStoreTests`・`StateCodecTests`・`InputRecordingTests`・`TimeAttackRulesTests`、PlayMode 14/14: `ReplayRecordingTests`〈CPU 4 体の
  シングルの試合を記録して作り直すと同じチェックサムと状態〉・`TimeAttackTests`・`SingleModeTests`・`LocalVsTests`・`MissionModeTests`・
  `ResultsFlowTests`・`NetworkFlowTests`・`GameFlowTests`）。シーンはビルダーで作り直したが、並びと ID だけの差だったので戻した。
  ⚠️ 未検証: 手もとの PC でファイルができるか・重さ（8.9 の手順）

### 6.10 T10-10 リプレイの一覧・再生・編集（V-4。2026-12-15）

- 調べたこと（出典は 7 章）:
  - **一覧（Smash Bros. Ultimate・Street Fighter 6）**: 試合の後に残したリプレイを、日時・ステージ・キャラクター・長さで並べる。SF6 は
    最近の試合を自動で残し、残したい物を別に保存する。Smash は版が上がると古いリプレイを再生できなくなり（動画に書き出して残すよう案内する）、
    再生できない物も一覧に出して理由を見せる。→ RECENT（自動の 20 試合）・SAVED（自分で残した物と切り抜き）・TIME ATTACK（自己ベストの走り）の
    タブにし、読めない・この版で再生できない記録も理由つきで並べる（消せる）。
  - **見る操作（StarCraft II・Heroes of the Storm・PUBG）**: 速さを段階で変える（SC2 は 1/8〜8 倍）、止める、タイムラインをクリックして飛ぶ、
    ステージ全体と 1 人を追うカメラを切り替える（数字のキーで人を選ぶ）、表示を隠す。PUBG はタイムラインに撃破の印を出し、印へ飛べる。
    Tekken 8 は「見どころ」の印へ飛んで学べる。→ タイムラインに撃破（撃破した人の色の外側・撃破された人の色の内側の菱形）・始まり・
    アディショナルタイム・終わりの印を出し、Q ／ E で前後の撃破の 2 秒前へ飛ぶ。
  - **前後へ飛ぶ速さ**: 入力だけの記録は始めから進めるしかないので、遠くへ飛ぶと止まる。SC2 のリプレイは飛ぶときに読み込みを待たせる。
    → 別のワールドで記録を先に読み進め（1 フレーム 3ms まで）、2 秒ごとに状態の写しを再生のワールドへ渡す。飛ぶときは 1 フレーム 8ms までずつ
    進める（止まらない）。
  - **切り抜き（Smash の Video Editor・SF6）**: 始めと終わりを決めて、その範囲だけを残す。→ 動画ではなく、始めからその終わりまでの入力と
    「見始めの位置」を持つ新しいリプレイとして SAVED に残す（入力だけのリプレイは途中から作り直せないので、始めからの入力は要る。
    それでも数十 KB）。
  - **別の版の記録（Smash・SC2・Saber Interactive のリプレイの案内）**: 版が変わると同じ入力から別の結果になる。→ 状態の形式やティックの速さが
    違う記録は再生しない（理由を出す）。版の指紋だけが違う記録は再生するが、「別の版の記録」と出し、チェックサムがずれたらその位置を
    タイムラインに赤い線で出して知らせる（黙ってずれた試合を見せない）。
- 一覧（`Runtime/UI/ReplayListScreen.cs`。シーンは `Editor/ReplayUiBuilder.cs`）: SINGLE の下のページの REPLAYS（フィルムの絵 `MenuIcon.Shape.Film`）から。
  左に白い背景と見出し「REPLAYS」・タブ（← → ／ LB RB とクリック）・行（新しい順。「月/日 時:分  ステージ」、切り抜きは ✂、再生できない物は ×。
  札の右にモードと長さ、タイムアタックは自己ベストの時間）。右にステージの名前の見出しの札と、モード・長さ・日時・人とキャラクター
  （チーム）・ルール・再生できるかの説明の札。カーソルの行のステージをメニューの背景に映し、帯をステージの色に。
  Enter ／ A で再生、S ／ Y で SAVED に残す、Del ／ X を 3 秒以内に 2 回で消す（タイムアタックの走りは新しい記録で置き換わるので消せない）。
- 再生（`Runtime/Simulation/ReplayRunner.cs`・シーン `Match_Replay`）: 記録のステージのシーンに重ねる（`GameFlow.StartReplay`）。記録の設定
  （`ReplaySetup`）とシーンのステージからワールドを作り（試合と同じ `MatchWorldFactory`）、記録の入力で進める。試合と同じ表示（コイン・拠点・
  コンボ・右上の札・頭上の札・告知）に、タイムライン（`Runtime/Presentation/ReplayHud.cs`）を足す。カメラ（`ReplayCamera`）は初めはステージ全体
  （ネットワーク対戦の記録は自分）、Tab ／ Y で順に、1〜8 でその人、0 でステージ全体。ホイールで追うときの距離。
  - 操作: Space ／ A 止める・再生、← → ／ LB RB 5 秒戻る・進む、Q ／ E と LT ／ RT 前・次の撃破、↑ ↓ と十字キーの上下で速さ（×0.25・×0.5・×1・
    ×2・×4）、, ／ . と十字キーの左右で 1 コマ（押し続けると連続）、Home 見始めへ、I ／ O と L3 ／ R3 切り抜きの始め・終わり、Backspace ／ B
    切り抜きを取り消す、S ／ X 保存（切り抜きを決めていればその範囲を、なければこのリプレイを SAVED へ）、H ／ Select 表示を隠す、
    Esc ／ Start 一時停止（REPLAYS で一覧へ）。タイムラインはクリック・ドラッグで飛ぶ（ドラッグの間は止める）。
  - 終わりまで見ると止まる。試合の結果まで記録したリプレイでは結果の画面が出て、WATCH AGAIN（見始めから）と REPLAYS（一覧へ）。
  - 飛んだ直後の 1 回は効果音を鳴らさない（飛んだ先までの音がまとめて鳴らないように）。
  - 抜けると一覧の、見ていたリプレイのタブと行へ戻る（`GameFlow.ConsumeReplaysReturn`）。
- Core（`Core/Replay`）: 記録の形式を版 4 に（見始めの位置 `ViewStart` を足した。版 3 も読める）。`MatchRecording.Clip`（始めから end までの入力と、
  見始めの位置）。`MatchPlayback.SeekStep`（決めた回数ずつ進めて飛ぶ）・`AddKeyframe`（ほかのワールドの状態を写しにする）。
  `ReplayTimelineScan`（先読みで印を集め、再生のワールドへ写しを渡す）。どれも状態・入力・送る物は変えていない。
- 保存（`Runtime/Profile/ReplayStore.cs`）: `SaveClip`（SAVED へ「元の名前_clip」）、`Delete`（置き場所の中のファイルだけ）、`KindOf`。
  一覧の 1 行は `ReplayEntry`（読めない理由を例外にせず持つ）。
- ロールバックへの影響: ない（記録を読むだけ。再生は自分のワールドだけで進め、ネットワークには何も送らない）。状態の形式は版 41 のまま。
- 仮に決めたこと【仮】（変えてよい）: 速さの段階（×0.25〜×4）、飛ぶ秒数 5 秒、撃破の 2 秒前へ飛ぶ、状態の写しの間隔 2 秒、飛ぶときの 1 フレームの
  上限 8ms・先読み 3ms、消すときの 2 回押しの 3 秒、追うカメラの距離 30m（12〜60m）、ネットワーク対戦の記録は自分を追って始める。
- テスト: `MatchRecordingTests`（Core。別の状態の形式の記録も一覧には出せる／切り抜き／少しずつ飛んでも同じ状態／先読みが始まりの印を見つけて
  再生のワールドに写しを渡す／撃破の印に撃破された人）、PlayMode の `ReplayViewerTests`（CPU 4 体の試合を抜けて SINGLE → REPLAYS の一覧に出る・
  SAVED に残す・2 回押しで消す／再生して終わりまで飛ぶと抜けたときと同じ状態でずれなし・先読みが終わる・前へ戻っても同じ状態・止める・速さ・
  切り抜きを SAVED に見始めの位置つきで／抜けると一覧の同じ行へ）。
- 結果: ✅ 自動テスト済み（dotnet。855 件）、✅ Unity のバッチモードで確認済み（EditMode の記録・プロフィール・状態の形式・入力の記録 38 件、
  PlayMode の `ReplayViewerTests` と、タイムアタック・シングル・結果・ゲームの流れ・ネットワーク・ローカル対戦の 14 件。一覧の画面は
  `UiSnapshot.CaptureReplays` で撮って配置を確かめた。TIME ATTACK のタブが白い背景の帯にかかっていたので字を小さく詰め、タブの線が
  文字を横切っていたので文字の下へ）。⚠️ 未検証: 見た目・操作感・音（手順は 8.10）。

## 7. 出典（全体）

- [Guilty Gear -Strive-（Guilty Gear Wiki。モードの一覧）](https://guiltygear.fandom.com/wiki/Guilty_Gear_-Strive-)
- [Fighting games' UX holds the genre back: a case study into Guilty Gear Strive's UX（patternfly、Medium）](https://medium.com/patternfly/fighting-games-ux-holds-the-genre-back-a-case-study-into-guilty-gear-strive-s-ux-e0c5e24eae0f)
- [BLAZBLUE CENTRALFICTION マニュアル（Game Mode）](https://www.blazblue.jp/tag/manual-ps4/en/game_mode)
- [BlazBlue: Central Fiction video shows its new arcade mode and other features（Siliconera）](https://www.siliconera.com/blazblue-central-fiction-video-shows-its-new-arcade-mode-and-other-features/)
- [BlazBlue Central Fiction modes detailed in new trailer（KeenGamer）](https://www.keengamer.com/articles/news/blazblue-central-fiction-modes-detailed-in-new-trailer/)
- [【Unity】「セーブが消えた」を防ぐ: 安全な書き込み・バックアップ・バージョン移行（uhiyama-lab）](https://uhiyama-lab.com/ja/notes/unity/unity-save-data-versioning-migration/)
- [How to prevent save file corruption bugs in your game（Bugnet）](https://bugnet.io/blog/how-to-prevent-save-file-corruption-bugs-in-your-game)
- [Testing Game Save Systems: Corruption, Migration, and Edge Cases（HelpMeTest）](https://helpmetest.com/blog/game-save-system-testing/)
- [Do not implement colorblind filters（IGDA GA-SIG）](https://igda-gasig.org/how/platform-level-accessibility-recommendations/do-not-implement-colorblind-filters/)
- [Ensure no essential information is conveyed by a fixed colour alone（Game Accessibility Guidelines）](https://gameaccessibilityguidelines.com/ensure-no-essential-information-is-conveyed-by-a-fixed-colour-alone/)
- [Baldur's Gate 3's color filters are a sore reminder…（PC Gamer）](https://www.pcgamer.com/baldurs-gate-3s-color-filters-are-a-sore-reminder-that-most-color-blind-accessibility-options-are-still-a-total-mess-in-games/)
- [色覚の型のシミュレーションと評価（GRID 2022 の論文。Machado ほかの行列と色差の評価）](https://www.grid.uns.ac.rs/symposium/download/2022/30.pdf)
- [Xbox Accessibility Guideline 117: Visual distractions and motion settings](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/117)
- [Xbox Accessibility Guideline 118: Photosensitivity](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/118)
- [Xbox Accessibility Guideline 101: Text display](https://devdocs.xbox.com/gaming/accessibility/xbox-accessibility-guidelines/101)
- [Essential design considerations for game controllers（Android Developers）](https://developer.android.com/games/sdk/game-controller/essential-design-considerations)
- [Handling input changes（ChromeOS.dev）](https://chromeos.dev/en/games/handling-input-changes)
- [Secretly console-first: a better approach to multi-platform game UI design（Game Developer）](https://www.gamedeveloper.com/design/secretly-console-first-a-better-approach-to-multi-platform-game-ui-design)
- [Input prompts（Inglo Games）](https://inglo-games.github.io/2025/06/03/input-prompts.html)
- [Tournament rulesets（SSBU）（SmashWiki。ステージギミックを切る・ルールのプリセット）](https://www.ssbwiki.com/Tournament_rulesets_(SSBU))
- [Super Smash Bros. Ultimate tournament rules（esports.net）](https://www.esports.net/news/super-smash-bros/ultimate-tournament-rules/)
- [Custom Online（Brawlhalla Wiki。ホストが決める Game Rules と Lobby Settings）](https://brawlhalla.wiki.gg/wiki/Custom_Online)
- [Brawlhalla online tournament rules（Brawlhalla）](https://www.brawlhalla.com/online-tournament-rules)
- [Smash attack（SmashWiki。最長 60 フレームの溜めと 1.4 倍）](https://www.ssbwiki.com/Smash_attack)
- [Charge（SmashWiki）](https://www.ssbwiki.com/Charge)
- [Coin (sound effect)（Super Mario Wiki）](https://www.mariowiki.com/Coin_(sound_effect))
- ["Coin" sound effect should get a bit faster if you collect multiple in a straight row（Roblox DevForum）](https://devforum.roblox.com/t/coin-sound-effect-should-get-a-bit-faster-if-you-collect-multiple-in-a-straight-row/2128658)
- [Coin pickups in Godot 4: rising pitch combo sounds（Procedural Pixel Works）](https://www.getly.store/store/procedural-pixel-works-mwgcav1z/posts/coin-pickups-in-godot-4-bobbing-magnet-pull-collect-burst-and-rising-pitch-combo-sounds)
- [Coin pickup sound effect（Godot 4。vinzius）](https://www.vinzius.com/snippets/coin-pickup-sound-effect-godot-4/)
- [Microgame（Super Mario Wiki。メイド イン ワリオのプチゲーム）](https://www.mariowiki.com/Microgame)
- [Speed Up!（Super Mario Wiki）](https://www.mariowiki.com/Speed_Up!)
- [Player Elimination（TV Tropes）](https://tvtropes.org/pmwiki/pmwiki.php/Main/PlayerElimination)
- [Party game（Wikipedia）](https://en.wikipedia.org/wiki/Party_game)
- [Fall Guys developers answer questions（Gamepur。観戦して楽しいラウンド）](https://www.gamepur.com/?p=84813)
- [Fall Guys has 6 problems（TechRaptor。観戦の相手を選び直す不満）](https://techraptor.net/gaming/opinions/fall-guys-has-6-problems)
- [Fall Guys: playing with friends（Epic Games のヘルプ）](https://help.epicgames.com/help/en-US/c-Category_FallGuys/c-Trending_0/how-do-i-play-fall-guys-with-friends-a000085440)
- [Roblox In This World guide（allthings.how。Get Ready と命令ごとの制限時間）](https://allthings.how/roblox-in-this-world-guide-every-world-and-how-to-survive-it/)

- [Polytrack（すぐやり直せることと自己ベストとの差）](https://sortthecourtgame-online.pages.dev/games/polytrack)
- [Split Times（Openplanet。チェックポイントの差を 青・赤・灰色で）](https://openplanet.dev/plugin/splittimes)
- [Split Deltas（Openplanet）](https://openplanet.dev/plugin/splitdeltas)
- [Best Checkpoints（Openplanet）](https://openplanet.dev/plugin/bestcheckpoints)
- [How Celeste was designed with speedrunning in mind（USgamer）](https://www.usgamer.net/articles/how-celeste-was-designed-with-speedrunning-in-mind)
- [In-game timer and load removal（speedrun.com）](https://www.speedrun.com/post/zslbd)
- [Time Trial（TV Tropes）](https://tvtropes.org/pmwiki/pmwiki.php/Main/TimeTrial)
- [Racing Ghost（TV Tropes）](https://tvtropes.org/pmwiki/pmwiki.php/Main/RacingGhost)

- [Determinism in League of Legends: Introduction（Riot Games Technology）](https://technology.riotgames.com/node/67)
- [Determinism in League of Legends: Implementation（Riot Games Technology）](https://technology.riotgames.com/node/84)
- [Deterministic Lockstep（Gaffer On Games）](https://gafferongames.com/post/deterministic_lockstep/)
- [Floating Point Determinism（Gaffer On Games）](https://gafferongames.com/post/floating_point_determinism)
- [Desynchronization（Factorio Wiki）](https://wiki.factorio.com/Desynchronization)
- [Replays only work on the exact same version（Factorio Forums）](https://forums.factorio.com/viewtopic.php?p=509526)
- [StarCraft II 2.0.10 のリプレイの機能の更新（Blizzard News）](https://news.blizzard.com/en-us/article/10495761)
- [Old 5.0.12 version replays are broken after 5.0.13 patch（Blizzard Forums）](https://us.forums.blizzard.com/en/sc2/t/old-5012-version-replays-are-broken-after-5013-patch/28404)
- [Replay Technology in Overwatch（GDC Vault）](https://www.gdcvault.com/play/1024053)
- [Overwatch のリプレイ（Blizzard）](https://overwatch.blizzard.com/en-us/news/23000187)
- [US Patent 6699127: Real-time replay system for video games（キーフレームと入力の記録）](https://patents.google.com/patent/US6699127)
- [Cross-Platform Determinism（GDC 2024 の資料）](https://media.gdcvault.com/gdc2024/Slides/GDC+slide+presentations/Pollard_Bradley_CrossPlatformDeterminism+2024-03-26+09.34.19.pdf)

- [Observer and Replay Interface Guide（Heroes of the Storm。Icy Veins）](https://www.icy-veins.com/heroes/observer-and-replay-interface-guide)
- [Replay Features（StarCraft II。Liquipedia）](https://liquipedia.net/starcraft2/Replay_Features)
- [Video Editor（Smash Bros. Ultimate。SmashWiki）](https://ssbwiki.com/Video_Editor)
- [How to save and view replays in Super Smash Bros. Ultimate（iMore）](https://www.imore.com/how-save-and-view-replays-super-smash-bros-ultimate)
- [Replays can't be played after an update（Nintendo Support）](https://en-americas-support.nintendo.com/app/answers/detail/a_id/42809)
- [Smash Ultimate の更新とリプレイ（Nintendo Everything）](https://nintendoeverything.com/?p=606171)
- [How to watch replays in Street Fighter 6（WePC）](https://www.wepc.com/gaming/how-to-watch-replays-sf6/)
- [Street Fighter 6 replay review: how to use（Kotaku）](https://kotaku.com/street-fighter-6-replay-review-how-to-use-1851667802)
- [Street Fighter 6 M. Bison update makes changes to replay mode（Final Weapon）](https://finalweapon.net/2024/06/23/street-fighter-6-m-bison-update-makes-changes-to-replay-mode)
- [Tekken 8 teaches you how to learn from mistakes with new interactive replays（Prima Games）](https://primagames.com/news/tekken-8-teaches-you-how-to-learn-from-mistakes-with-new-interactive-replays)
- [Tekken 8 overhauls My Replay and Tips（GamingBolt）](https://gamingbolt.com/tekken-8-overhauls-my-replay-and-tips-allows-for-real-time-practice/amp)
- [Understanding the Replay System（Saber Interactive のサポート）](https://support.saber.games/hc/en-us/articles/22304028093073-Understanding-the-Replay-System)
- [How to use PUBG's replay controls（GameSkinny）](https://www.gameskinny.com/tips/how-to-use-pubgs-replay-controls/)

## 8. 確認の手順

### 8.1 版の照合（T10-1）

1. 同じコミットから作ったビルド（または同じコミットのエディタと Multiplayer Play Mode）で、今までどおりネットワーク対戦に入れるか。
2. 片方だけ古いビルド（itch のアプリで更新していない友達など）でつなぐと、参加する前に「ゲームのバージョンが違います（ホスト: …、あなた: …）」と
   出て、待機所に入らないか。ホストの待機所に、その人が残らないか。
3. エディタのホストと、同じコミットから作った友達のビルドがつながるか（エディタはソースから、ビルドはビルドの前に作った指紋を使う。同じソースなら
   同じ値になるはず。つながらないときは、両方の画面に出る 8 文字を教えてほしい）。

### 8.2 SINGLE・NETWORK の下のページ（T10-2）

1. メインメニューの SINGLE を決定すると、今までどおりキャラクター選択（シングルモード）へ進むか。NETWORK を決定すると、今までどおり参加コード・
   LAN の画面へ進むか（下のページは、項目が 2 つ以上になってから出る。今は項目が 1 つずつ）。
2. タイムアタック（T10-8）を作った後で: SINGLE の下のページが白い背景と斜めの札で出て、戻るとメインメニューの SINGLE に戻るか。

### 8.3 プロフィールの保存（T10-3）

- 画面で確かめる所はまだない（タイムアタックの記録・戦績・ショップを作ったときに、その確認の手順に入れる）。

### 8.4 色覚・揺れと光・表示の大きさ・操作の説明の機器（T10-4）

1. オプションの PAGE で左を押すと ACCESSIBILITY のページになり、5 つの項目が左右（とクリックの < >）で変わるか。下の説明が読めて、枠からはみ出さないか。
2. COLOR VISION を RED-GREEN にして試合（ローカル対戦の 4 人か CPU 3 体）に入ると、右上の札・頭上の札・誘導の札の人の色が入れ替わるか。
   チーム対戦ではチームの色が入れ替わるか。キルログの名前の色が空色と橙になるか。OFF で元の色に戻るか。
3. SCREEN SHAKE を 0% にして FATAL を当てると、画面の揺れと歪みが出ないか。FLASH を 0% にすると、始まりの白い光・爆発の閃光・落雷の空の光が
   出ず、必殺技の暗転が軽くなるか（必殺技の名前の文字は読めるか）。
4. HUD SIZE を 150% にして、右上の札・下の技の札・タイマーとお知らせ・コンボ・トレーニングの表示（F4）が大きくなり、画面からはみ出さないか。
   お知らせの札がタイマーや右上の札と重ならないか。キャラクターと重なったときに透けるか。ローカル対戦（4 人）で技の札が隣の人の場所にはみ出さないか。
5. BUTTON PROMPTS が AUTO のまま、ゲームパッドのボタンを押すと右下の操作の説明が「A: 決定」のようにゲームパッドだけになり、キーボードを押すと
   「Enter: 決定」に戻るか（スティックを倒しただけでは変わらない）。トレーニングの下の技の札のキーも Q ／ LT が切り替わるか。

### 8.5 カスタムルールとステージの危険の ON/OFF（T10-5）

1. オプションの PAGE で左を 2 回押すと RULES のページになるか。PRESET が STANDARD のまま値を左右に動かすと、値は変わらず下に案内が出るか。
2. PRESET を CUSTOM 1 にして、TIME LIMIT を 2:00、STAGE HAZARDS を OFF にすると、値に「*」、PRESET に「CUSTOM 1 (2)」と出るか。オプションを
   閉じて開き直しても残っているか。RESET PRESET で STANDARD の値に戻るか。
3. CUSTOM 1（STAGE HAZARDS: OFF）で、火口（VOLCANO CRATER）・研究所・キッチン・下水道（BACK ALLEY）・森・からくり屋敷のどれかでシングルモードか
   ローカル対戦をすると、溶岩の噴泉・赤外線・オーブンの炎・放流・動物・鯉などが出ず、触れても何も起きないか。足場・風・ジャンプ台・水・コイルガン・
   梯子・アオサギ・鬼火の輪・木人は今までどおりか。制限時間が 2:00 か。
4. 続けて REMATCH ではなく、オプションで STANDARD に戻してから同じステージで遊ぶと、危険が元どおり出るか。
5. ネットワーク対戦（Multiplayer Play Mode で 2 人）: ホストの待機所に「RULES: STANDARD」が出て、決定で CUSTOM 1〜3 と回るか。クライアントの
   待機所にも同じ名前が出て、クライアントは押せない（HOST）か。CUSTOM で始めた試合で、両方の画面で危険が出ず（OFF のとき）、制限時間が同じか。
   TIME LIMIT: OFF のときは CUSTOM の制限時間でも制限なしか。

### 8.6 コインの連鎖と撃破技の溜め（T10-6）

1. 浮かんでいるコインを 3 秒以内に続けて拾うと、2 枚目から「+2」「+3」…と増え、下に「CHAIN ×2」「×3」…が出るか（+5 で止まる）。頭の上の
   所持コインの数の下に短くなっていく線が出て、消えた後に拾うと「+1」に戻るか。拾う音がド・レ・ミ…と上がり、間があくと元の高さに戻るか。
2. ホットエリアのコイン・撃破や被弾で落ちたコイン・100 枚のコインでは「CHAIN」が出ないか。
3. 撃破技（STANDARD なら空中で下＋攻撃）を押し続けると、出る直前で止まり、オーラが白 → 緑 → 青 → 紫 → 虹と変わって音が鳴るか。離すとすぐ出るか。
   1 秒で虹になり、押したままでも出るか。軽く押したときは今までどおりの速さで出るか。
4. 最後までためて当てると FATAL が出やすいか（STANDARD は遅い速さでも FATAL、ほかのキャラクターは虹まで溜めて当てれば FATAL）。ためている間に
   攻撃されると、ためたのが消えるか。JUGGERNAUT・PASTRY CHEF の撃破技は今までどおりか。
5. オプションの RULES で CUSTOM にして COIN CHAIN・KO CHARGE を OFF にすると、連鎖のボーナスが付かず、撃破技を押し続けても止まらないか。
6. 金庫の鍵（アイテム）を持って拠点に触れると、確定コインが 10% 多く増えるか（今までは増えていなかった）。

### 8.7 ミッションサバイバル（T10-7）

1. オプションの RULES の PRESET を MISSION にして、シングルモード（またはローカル対戦）を始める。カウントダウンの後、画面を横切る帯に
   ミッションの文が大きく出て、告知の音が鳴るか。帯が去った後、タイマーの下にミッションの文・「ラウンド 1 · 1 問目 · 3 ポイント先取」と
   全員の札が出るか。タイマーが「MISSION 10」から減り、残り 3 秒で赤く脈打って音が鳴るか。
2. 数えるミッション（ワイヤーを 3 回つなげ など）で、札の右に「1 / 3」→「2 / 3」と進み具合が出て、達成した瞬間に真ん中の上へ「CLEAR!」と
   音、自分の札が緑になるか。回避のミッション（ワイヤー禁止 など）で破った瞬間に「FAILED」と音、札が赤になるか。終わり方のミッションで
   「OK」「NG」が今の位置に合わせて変わるか。
3. 時間切れで、失敗した人が消えて「OUT」になり、札に「OUT: 名前」が出るか。自分が脱落したら「OUT」「次のラウンドで復活」と、カメラが
   ステージ全体を見せて「脱落 —— 次のラウンドまで観戦」が出るか（ネットワーク対戦で確かめる。ローカル対戦は元から全体のカメラ）。
4. 全員が失敗したときは、だれも消えずに「全員失敗 —— 脱落なし」が出るか。
5. 最後の 1 人になったら、帯に「名前 +1 POINT」と「ラウンド n · 1 / 3 ポイント」が出て、少し後に全員が出現位置から復活し、制限時間が
   10 秒に戻るか。2 問ごとに 1 秒ずつ短くなり、5 秒より短くならないか。
6. だれかが 3 ポイントに届いたら、2 秒後に「名前 WINS!」「3 ポイント先取」、結果がポイントの順（札の大きな欄が星の印と「PT」）になるか。
   右上の札と、競技場の電光掲示板もポイントの順になるか。
7. RULES の CUSTOM で GAME を MISSION にし、MISSION POINTS・MISSION TIME・SHORTEN EVERY（OFF も）・MISSION MIN TIME を変えると、その値で
   試合が進むか。RULES のページが下までスクロールするか。ネットワーク対戦で、ホストが待機所の RULES で MISSION を選ぶと全員がミッションの試合になるか。
8. チーム対戦で、最後に残ったチームの全員に 1 ポイントが入るか。

### 8.8 タイムアタック（T10-8）

1. メインメニューの SINGLE を開くと、VS CPU の下に TIME ATTACK（ストップウォッチの絵。選ぶと針が回る）が出るか。TIME ATTACK → キャラクター選択 →
   ステージ選択と進み（CPU の強さは出ない）、ステージ選択の案内に「自己ベスト  -:--.--」（記録があればその時間）が出るか。
2. 試合が 1 人で始まり、拠点・ホットエリア・100 枚のコインが出ないか。タイマーが「TIME 0:00.00」から百分の一秒で増え、バーが残りのコインで
   短くなるか。タイマーの下の札に「0 / 総数」と自己ベストが出るか。カウントダウンの間、下に「Backspace ／ 一時停止の RETRY: やり直す」が出るか。
3. コインを拾うと数が増え、拾った所にコインが出直さないか。25%・50%・75% に届いたとき、札の下に「25%  0:12.30」（2 回目からは「-0.42」の青か
   「+1.10」の赤）が出て短い音が鳴るか。残り 5 枚から画面の外のコインに「COIN」の札、最後の 1 枚は「ラスト」で光るか。
4. 全部集めると帯に「CLEAR!」と時間、2 秒ほどで結果（時間・NEW RECORD! の虹色と音・区切りごとの時間と差）と、RETRY・CHARACTER SELECT・
   MAIN MENU が出るか。
5. RETRY ですぐやり直し、カウントダウンが短く（ON YOUR MARKS から）なるか。札の自己ベストが今の記録になるか。遅い記録では結果が
   「BEST … (+…)」になり、自己ベストが変わらないか。試合中の Backspace と一時停止の RETRY でも、すぐやり直せるか。
6. 落ちて撃破されたとき、復帰を待つ間も時間が進むか。
7. CHARACTER SELECT でタイムアタックのキャラクター選択へ戻り、別のキャラクターでは別の自己ベスト（初めは -:--.--）になるか。戻る操作で
   SINGLE のページの TIME ATTACK に戻るか。
8. ゲームを終えてもう一度起動しても、ステージ選択の自己ベストが残っているか（プロフィールのファイル）。

### 8.9 試合の記録（T10-9）

1. シングル（VS CPU）・ローカル対戦・ネットワーク対戦を最後まで遊んだ後、`%USERPROFILE%\AppData\LocalLow\` の下の AIRERAGE の
   `Replays\Recent` に「日時_single_ステージ.airreplay」などのファイルができるか（試合ごとに 1 つ。数十 KB ほど）。
2. 30 秒より短い試合を一時停止からメニューへ戻ったときは、ファイルが増えないか。30 秒より長い試合を途中でやめたときは増えるか。
3. 試合を 21 回以上すると、古いファイルから消えて 20 個に保たれるか。
4. タイムアタックで自己ベストを更新したときだけ `Replays\TimeAttack` に「ステージ__キャラクター.airreplay」ができ、遅い走りでは変わらないか。
   Recent には増えないか。
5. 記録を残すようになっても、試合の重さ（カクつき）・試合の終わりからメニューへの戻りの速さが変わらないか。
   （記録の再生は T10-10 で作る。それまではファイルができるかだけを確かめる。）

### 8.10 リプレイの一覧・再生・編集（T10-10）

1. SINGLE → REPLAYS で一覧が出るか。最近の試合が新しい順に、日時・ステージ・モード・長さで並ぶか。カーソルを動かすと、右の見出しと説明
   （人とキャラクター・ルール）と、背景のステージが変わるか。← → ／ LB RB とタブのクリックで RECENT ・ SAVED ・ TIME ATTACK が切り替わるか。
2. Enter ／ A で再生が始まるか。試合と同じ見た目（コイン・拠点・右上の札・頭上の札）で、下にタイムラインと操作の案内が出るか。
3. Space ／ A で止まる・動く、↑ ↓ で速さ（×0.25〜×4）、← → で 5 秒ずつ、, ／ . で 1 コマ、タイムラインのクリックとドラッグで飛べるか。
   遠くへ飛んでも画面が固まらないか（少しの間 SEEKING と出るだけか）。
4. タイムラインに撃破の菱形が出るか（先読みが進むと右へ増える）。Q ／ E（LT ／ RT）で撃破の少し前へ飛べるか。
5. Tab ／ Y と 1〜8・0 で、カメラがステージ全体と 1 人を追うのを切り替えられるか。追っているときにホイールで寄れるか。H ／ Select で表示が消えるか。
6. I と O で範囲を決めて S を押すと「切り抜きを SAVED に保存しました」と出て、一覧の SAVED に ✂ つきで出るか。それを再生すると、決めた始めの所から
   始まるか（タイムラインの前は灰色）。
7. 一覧で S ／ Y を押すと SAVED に残り、Del ／ X を 2 回押すと消えるか（1 回目は「もう一度 Del ／ X で消します」と出るだけか）。
8. 再生から Esc → REPLAYS で、一覧の同じリプレイの行に戻るか。結果まで記録した試合を最後まで見ると、結果の画面に WATCH AGAIN と REPLAYS が出るか。
9. 別のビルドで作った記録（友達のビルドの記録など）を `Replays\Recent` に入れると、「別の版の記録」と出て再生でき、ずれたら赤い線と知らせが出るか。
10. ネットワーク対戦の記録を再生すると、初めは自分を追うカメラで、名前が出るか。

