using System;
using Airerage.Core.Common;

namespace Airerage.Core.Match
{
    /// <summary>試合の段階（MatchRules.PhaseAt）。</summary>
    public enum MatchPhase : byte
    {
        /// <summary>始まる前のカウントダウン。入力を受け付けない。</summary>
        Countdown = 0,

        /// <summary>試合中。</summary>
        Playing = 1,

        /// <summary>時間切れで終わった。全員が止まる。</summary>
        Finished = 2,

        /// <summary>アディショナルタイム（時間切れのとき、逆転できる人がいれば。docs/12 4.2、T4-8）。試合中と同じく動ける。</summary>
        Overtime = 3,
    }

    /// <summary>試合の勝ち方（MatchRules.Game）。</summary>
    public enum MatchGame : byte
    {
        /// <summary>コインの争奪（確定コインの多い人が勝つ。今までの試合）。</summary>
        Coins = 0,

        /// <summary>ミッションサバイバル（M-10。docs/23 6.7。MissionRules）: ミッションを達成できなかった人が脱落し、最後の 1 人がポイントを得る。</summary>
        Missions = 1,

        /// <summary>
        /// タイムアタック（M-4。docs/23 6.8。TimeAttackRules）: 1 人用。ステージのコインは出直さず、全部を拾ったらクリア。クリアまでの時間を競う。
        /// </summary>
        TimeAttack = 2,
    }

    /// <summary>
    /// 試合のルール（docs/12_match_plan.md T4-1、T4-2、T4-4、T4-6、T4-7）。値はすべて【仮】（docs/01_game_design.md 1章、2章、6.8）。
    /// 試合の段階はティック数だけから決まる（状態を持たないので、巻き戻しても全員で同じになる）。
    /// オンラインでは、ホストが試合の開始のときに全員へ送る。
    /// </summary>
    [Serializable]
    public sealed class MatchRules
    {
        /// <summary>
        /// 始まる前のカウントダウン（ティック）。この間は入力を無視する。始まりの演出（空撮・ステージの名前と札・Loading・集中線とズーム・
        /// ON YOUR MARKS・GET READY）の長さに合わせて 6 秒（2026-11-17 に 3 → 5 秒〈D-98〉、2026-11-18 に呼び出しが 1 回増えて 6 秒）。
        /// </summary>
        public int CountdownTicks = 360;

        /// <summary>試合の長さ（ティック。カウントダウンの後から数える）。0 なら時間の制限はない。</summary>
        public int DurationTicks = 10800;

        /// <summary>アディショナルタイムの長さ（ティック。5 秒。20 秒から短くした。ユーザーの決定、2026-10-14）。</summary>
        public int OvertimeTicks = 300;

        /// <summary>撃破されてから復帰するまで（ティック）。この間は出現位置で待ち、動かず、攻撃も受けない。</summary>
        public int RespawnDelayTicks = 180;

        /// <summary>
        /// 復帰した後の無干渉（ティック。点滅する）。攻撃・投射物・置かれた物（ワープポータル、風、わたがし、クリームなど）・ステージの危険の
        /// 影響を受けず、自分の攻撃も相手に当たらない。動いたり技を出したりはできる（置かれた物でハメられないように。ユーザーの要望、
        /// 2026-10-21。前は 1.5 秒の無敵で、攻撃を出すと終わっていた）。CombatState.IsUntouchable。
        /// </summary>
        public int InvincibleTicks = 60;

        /// <summary>
        /// コインが拾われてから、同じ出現地点にまた出るまで（ティック。docs/12 T4-4）。試合が始まったときは全部の地点に出す。
        /// 拾われてから数える（ユーザーの要望、2026-10-13）。
        /// </summary>
        public int CoinSpawnIntervalTicks = 600;

        /// <summary>
        /// 100 枚のコイン（候補の地点の1つ）を予告する、試合の残り（ティック。残り 1 分 10 秒で予告して、残り 1 分に出す。ユーザーの要望、
        /// 2026-11-02。前は残り 1 分で予告して残り 50 秒に出していた）。時間の制限がなければ出ない。予告してから JackpotNoticeTicks の後に出る。
        /// </summary>
        public int JackpotTicksBeforeEnd = 4200;

        /// <summary>100 枚のコインを予告してから、出るまで（ティック。10 秒。ユーザーの要望、2026-10-14）。</summary>
        public int JackpotNoticeTicks = 600;

        /// <summary>
        /// ホットエリア（ユーザーの要望、2026-11-02。COIN RUSH の代わり。HotAreaRules）: 試合が始まってからこの間隔（ティック。30 秒）ごとに、
        /// 100 枚のコインの候補の地点のどれかに、ゲージを回復するフルーツと、その周りのコインを出す。時間の制限がなければ出ない。
        /// </summary>
        public int HotAreaIntervalTicks = 1800;

        /// <summary>ホットエリアの場所を予告してから、出るまで（ティック。10 秒。表示だけに使う）。</summary>
        public int HotAreaNoticeTicks = 600;

        /// <summary>
        /// ホットエリアが残る長さ（ティック。30 秒）【仮】。過ぎると、拾われていないフルーツとコインは消える（コインは消える前に点滅する）。
        /// HotAreaIntervalTicks より長くできない（同時に出ているホットエリアは 1 つまで）。
        /// </summary>
        public int HotAreaLifetimeTicks = 1800;

        /// <summary>ホットエリアのコインの数（1 つずつが HotAreaCoinValue 枚。ユーザーの要望で 30 枚の通常コイン）。</summary>
        public int HotAreaCoins = 30;

        /// <summary>ホットエリアのコイン 1 つの枚数（通常のコイン）。</summary>
        public int HotAreaCoinValue = 1;

        /// <summary>フルーツで回復するゲージ（0.1% 単位。300 で 30%。ユーザーの要望）。</summary>
        public int HotAreaFruitGauge = 300;

        /// <summary>ホットエリアのコインを並べる 2 つの輪の半径（m。内側・外側）【仮】。内側に 2/5、外側に残りを並べる。</summary>
        public float HotAreaInnerRadius = 1.4f;
        public float HotAreaOuterRadius = 2.4f;

        /// <summary>被弾ドロップ（docs/12 T4-6）: コンボの最初の被弾で落とす、所持コインの割合（%）【仮】。少なくとも 1 枚。</summary>
        public int HitDropPercent = 10;

        /// <summary>被弾ドロップの上限（枚）【仮】。</summary>
        public int HitDropMax = 10;

        /// <summary>
        /// WANTED（ユーザーの要望、2026-11-02。CatchUpRules）: 所持コインがこの枚数以上の人は WANTED（指名手配）で、攻撃されたときの被弾ドロップが
        /// WantedHitDropMultiplier 倍になる（拠点に入れずに持ち歩くのを不利にする）。所持コインがこれより少なくなったら外れる。
        /// </summary>
        public int WantedHeldCoins = 100;

        /// <summary>WANTED の人の被弾ドロップの倍率（所持コインより多くは落とさない）。撃破ドロップとギミックのドロップは変えない【仮】。</summary>
        public int WantedHitDropMultiplier = 2;

        /// <summary>
        /// 逆転の恩恵（ユーザーの要望、2026-11-02。CatchUpRules）: 確定コインの順位が 2 位・3 位・4 位以下の人が、1 秒ごとに得るゲージ（0.1% 単位。
        /// 5 で 0.5%）。1 位は 0。同じ確定コインの人は同じ順位（上に何人いるかで決める）。
        /// </summary>
        public int CatchUpGaugeRank2 = 5;
        public int CatchUpGaugeRank3 = 10;
        public int CatchUpGaugeRank4 = 20;

        /// <summary>撃破ドロップ: 撃破されたときに落とす、所持コインの割合（%。端数は切り上げ）【仮】。自滅も同じ（D-44）。</summary>
        public int KoDropPercent = 50;

        /// <summary>撃破ドロップを落とす位置: ステージの外に出た位置を、ステージの範囲のこれだけ内側（m）に入れる【仮】。</summary>
        public float KoDropInset = 4f;

        /// <summary>ドロップしたコインを、だれも拾えない時間（ティック。1 秒。戦っている2人が攻撃の途中に拾わないように 0.5 秒から延ばした）【仮】。</summary>
        public int DropPickableDelayTicks = 60;

        /// <summary>ドロップしたコインの寿命（ティック。10 秒）【仮】。過ぎると消える。</summary>
        public int DropLifetimeTicks = 600;

        /// <summary>
        /// ダメージ報酬（docs/12 T4-5。ユーザーの決定、2026-10-14）: コンボが終わったときに、そのコンボのダメージのこの割合（%。端数は
        /// 切り捨て、少なくとも 1 枚）を、当てた人の所持コインに加える。0 なら払わない。同じ相手からの上限と減衰はない。
        /// 威力とコインは等価（100%。計算しなくてよいように。攻撃の威力を前の 30% に合わせて直した。ユーザーの要望、2026-10-22）。
        /// </summary>
        public int DamageRewardPercent = 100;

        /// <summary>撃破報酬（T4-5）: 撃破した人の所持コインに加える、基本の枚数【仮】。自滅（手柄なし）では払わない。</summary>
        public int KoRewardBase = 20;

        /// <summary>撃破報酬の上乗せ: 撃破した相手が、撃破した人より 1 つ上の順位（確定コイン）にいるごとに加える枚数【仮】。</summary>
        public int KoRewardPerRank = 10;

        /// <summary>撃破報酬の上乗せの上限（枚）【仮】。4 人なら、最下位が首位を撃破すると 20 + 30 = 50 枚。同じ相手への減りはない。</summary>
        public int KoRewardMaxBonus = 30;

        /// <summary>拠点（バンク。docs/12 T4-7）が次の地点へ移る間隔（ティック。40 秒）【仮】。試合が始まってから数える。</summary>
        public int BankMoveIntervalTicks = 2400;

        /// <summary>拠点が移る何ティック前から、次の地点を予告するか（10 秒）【仮】。表示だけに使う。</summary>
        public int BankNoticeTicks = 600;

        /// <summary>拠点の円の半径（m）【仮】。キャラクターの箱が触れていれば、所持コインを確定する（2m から少し小さくした。ユーザーの要望、2026-10-14）。</summary>
        public float BankRadius = 1.7f;

        /// <summary>試合ごとの乱数の種（100 枚のコインとホットエリアの場所、拠点の移動先を選ぶ。ホストが試合を始めるたびに決めて全員へ送る）。</summary>
        public int Seed;

        /// <summary>コインを拾える距離（m。キャラクターの箱をこれだけ広げて、コインの中心が入れば拾う）。</summary>
        public float CoinPickupRadius = 0.7f;

        /// <summary>
        /// アイテムのモード（ユーザーの要望、2026-11-05。docs/20_item_plan.md）: デフォルト（なし）・アイテムドロップ・プリアイテム。ローカル
        /// 対戦はオプションで、ネットワーク対戦は待機所でホストが選ぶ。
        /// </summary>
        public Items.ItemMode ItemMode = Items.ItemMode.Default;

        /// <summary>プリアイテム: 持っていけるアイテムの数（1〜3）。</summary>
        public int StartItemCount = 3;

        /// <summary>アイテムドロップ: 落ちてくる頻度（0: 少・1: 中・2: 多。30 秒に 4・8・12 個ほど。ItemTuning.DropIntervalTicks）。</summary>
        public int ItemDropRate = 1;

        /// <summary>アイテムドロップ: 落ちてくるアイテム（ItemCatalog.Bit のビット。0 なら落ちてこない）。</summary>
        public long ItemDropPool = (long)Items.ItemCatalog.AllMask;

        /// <summary>
        /// ステージの危険（M-2。溶岩・落雷・つらら・吹雪・悪魔の手・放流・攻撃してくる仕掛けと動物）を効かせるか（docs/23 6.5）。false なら、
        /// SimWorld が作るときにステージの危険を除く（StageHazardRules）。足場・風・ジャンプ台・水などの移動のギミックはそのまま。
        /// </summary>
        public bool StageHazards = true;

        /// <summary>
        /// コインの連鎖（S-3。docs/23 6.6）: ステージに浮かんでいるコイン（ふつうの出現地点のコイン）を、前に拾ってから CoinChainWindowTicks
        /// 以内に続けて拾うと、連鎖の数が増える。連鎖が続いている間に拠点へ着くと、連鎖の数 × CoinChainBankBonus 枚のボーナスを受け取る
        /// （ユーザーの決定、2026-12-22。拾った時点では何も付かない）。間があいて切れたら 0。取引は CoinEventKind.ChainBonus（BankRules）。
        /// ドロップ・ホットエリア・100 枚のコインは数えない（固まって出るので、ボーナスが大きくなりすぎる）【仮】。
        /// </summary>
        public bool CoinChain = true;
        public int CoinChainWindowTicks = 3 * SimTime.TicksPerSecond;
        public int CoinChainBankBonus = 1;

        /// <summary>コインの連鎖を数える試合か（コインの試合だけ。拠点で確定しないミッションサバイバルとタイムアタックでは数えない）。</summary>
        public bool UsesCoinChain => CoinChain && Game == MatchGame.Coins;

        /// <summary>撃破技の溜め（S-8。CombatTuning.KoChargeMaxTicks）を使えるか。false なら、SimWorld が全員の溜めの長さを 0 にする。</summary>
        public bool KoCharge = true;

        /// <summary>
        /// 試合の勝ち方（M-10。docs/23 6.7）。ミッションサバイバルでは、時間の制限を使わず（DurationTicks は 0）、拠点はコインを確定しない
        /// （拠点に触れるミッションの目印になる）。順位はミッションのポイント（TeamRules.ScoreOf の rules つき）。
        /// </summary>
        public MatchGame Game = MatchGame.Coins;

        /// <summary>ミッションサバイバル: 勝ちになるポイント（最後の 1 人に残るたびに 1 ポイント）【仮】。</summary>
        public int MissionTargetPoints = 3;

        /// <summary>ミッションサバイバル: 1 問目の制限時間（秒。ユーザーの指定で 10 秒）。</summary>
        public int MissionStartSeconds = 10;

        /// <summary>ミッションサバイバル: この問題数ごとに制限時間が 1 秒短くなる（ユーザーの指定で 2 問ごと）。</summary>
        public int MissionShortenEvery = 2;

        /// <summary>ミッションサバイバル: 制限時間のいちばん短い値（秒。ユーザーの指定で 5 秒）。</summary>
        public int MissionMinSeconds = 5;

        /// <summary>ミッションの判定から次のミッションまで（ティック。だれが脱落したかを見せる間）【仮】。</summary>
        public int MissionGapTicks = 90;

        /// <summary>最後の 1 人が決まってから、全員が復活して次のラウンドが始まるまで（ティック）【仮】。</summary>
        public int MissionRoundGapTicks = 180;

        /// <summary>
        /// 「〜するな」のミッション（地面に触れるな・ワイヤー禁止・止まるな）を、ミッションが出てから調べ始めるまで（ティック。出た瞬間に
        /// 地面にいた・つないでいた人が、すぐ失敗にならないように）【仮】。
        /// </summary>
        public int MissionGraceTicks = 60;

        /// <summary>だれかが勝ちのポイントに届いてから、試合が終わるまで（ティック。+1 を見せる間）【仮】。</summary>
        public int MissionEndDelayTicks = 120;

        /// <summary>ミッションサバイバルの試合か。</summary>
        public bool IsMissions => Game == MatchGame.Missions;

        /// <summary>タイムアタック（M-4）で、全部のコインを拾ってから試合が終わるまで（ティック。CLEAR! を見せる間）【仮】。</summary>
        public int TimeAttackEndDelayTicks = 120;

        /// <summary>タイムアタックの試合か。</summary>
        public bool IsTimeAttack => Game == MatchGame.TimeAttack;

        /// <summary>時間の制限もカウントダウンもない（検証用のシーン、入力の記録の再生）。撃破と復帰のルールは同じ。</summary>
        public static MatchRules FreePlay()
        {
            return new MatchRules { CountdownTicks = 0, DurationTicks = 0 };
        }

        /// <summary>同じ値の写し（ホストが種や時間の制限だけを変えて送るときに使う）。</summary>
        public MatchRules Clone()
        {
            return (MatchRules)MemberwiseClone();
        }

        /// <summary>時間の制限があるか。</summary>
        public bool HasTimeLimit => DurationTicks > 0;

        /// <summary>
        /// ティック tick（それまでに進めたティック数）からの1ティックが、試合のどの段階か（アディショナルタイムを考えない、時間だけの
        /// 段階。アディショナルタイムを含めた段階は MatchFlow.PhaseAt）。
        /// </summary>
        public MatchPhase PhaseAt(int tick)
        {
            if (tick < CountdownTicks)
            {
                return MatchPhase.Countdown;
            }
            if (HasTimeLimit && tick >= CountdownTicks + DurationTicks)
            {
                return MatchPhase.Finished;
            }
            return MatchPhase.Playing;
        }

        /// <summary>
        /// 今の段階の残り（ティック）: カウントダウン中は始まるまで、試合中は終わるまで（時間の制限がなければ -1）、終わった後は 0。
        /// </summary>
        public int TicksLeftAt(int tick)
        {
            switch (PhaseAt(tick))
            {
                case MatchPhase.Countdown:
                    return CountdownTicks - tick;
                case MatchPhase.Playing:
                    return HasTimeLimit ? CountdownTicks + DurationTicks - tick : -1;
                default:
                    return 0;
            }
        }

        public TuningValidator Validate()
        {
            var v = new TuningValidator(nameof(MatchRules));
            v.NonNegative(nameof(CountdownTicks), CountdownTicks);
            v.NonNegative(nameof(DurationTicks), DurationTicks);
            v.NonNegative(nameof(RespawnDelayTicks), RespawnDelayTicks);
            v.NonNegative(nameof(InvincibleTicks), InvincibleTicks);
            v.Positive(nameof(CoinSpawnIntervalTicks), CoinSpawnIntervalTicks);
            v.Positive(nameof(CoinPickupRadius), CoinPickupRadius);
            v.Positive(nameof(CoinChainWindowTicks), CoinChainWindowTicks);
            v.NonNegative(nameof(CoinChainBankBonus), CoinChainBankBonus);
            v.NonNegative(nameof(JackpotTicksBeforeEnd), JackpotTicksBeforeEnd);
            v.NonNegative(nameof(JackpotNoticeTicks), JackpotNoticeTicks);
            v.InRange(nameof(HitDropPercent), HitDropPercent, 0f, 100f);
            v.NonNegative(nameof(HitDropMax), HitDropMax);
            v.InRange(nameof(KoDropPercent), KoDropPercent, 0f, 100f);
            v.Positive(nameof(WantedHeldCoins), WantedHeldCoins);
            v.Positive(nameof(WantedHitDropMultiplier), WantedHitDropMultiplier);
            v.NonNegative(nameof(CatchUpGaugeRank2), CatchUpGaugeRank2);
            v.NonNegative(nameof(CatchUpGaugeRank3), CatchUpGaugeRank3);
            v.NonNegative(nameof(CatchUpGaugeRank4), CatchUpGaugeRank4);
            v.NonNegative(nameof(DropPickableDelayTicks), DropPickableDelayTicks);
            v.Positive(nameof(DropLifetimeTicks), DropLifetimeTicks);
            v.NonNegative(nameof(OvertimeTicks), OvertimeTicks);
            v.Positive(nameof(HotAreaIntervalTicks), HotAreaIntervalTicks);
            v.NonNegative(nameof(HotAreaNoticeTicks), HotAreaNoticeTicks);
            v.InRange(nameof(HotAreaLifetimeTicks), HotAreaLifetimeTicks, 1f, HotAreaIntervalTicks);
            v.NonNegative(nameof(HotAreaCoins), HotAreaCoins);
            v.Positive(nameof(HotAreaCoinValue), HotAreaCoinValue);
            v.NonNegative(nameof(HotAreaFruitGauge), HotAreaFruitGauge);
            v.NonNegative(nameof(HotAreaInnerRadius), HotAreaInnerRadius);
            v.NonNegative(nameof(HotAreaOuterRadius), HotAreaOuterRadius);
            v.NonNegative(nameof(KoDropInset), KoDropInset);
            v.InRange(nameof(DamageRewardPercent), DamageRewardPercent, 0f, 1000f);
            v.NonNegative(nameof(KoRewardBase), KoRewardBase);
            v.NonNegative(nameof(KoRewardPerRank), KoRewardPerRank);
            v.NonNegative(nameof(KoRewardMaxBonus), KoRewardMaxBonus);
            v.Positive(nameof(BankMoveIntervalTicks), BankMoveIntervalTicks);
            v.NonNegative(nameof(BankNoticeTicks), BankNoticeTicks);
            v.Positive(nameof(BankRadius), BankRadius);
            v.InRange(nameof(StartItemCount), StartItemCount, 1f, Items.ItemCatalog.BagSlots);
            v.InRange(nameof(ItemDropRate), ItemDropRate, 0f, 2f);
            v.InRange(nameof(ItemMode), (int)ItemMode, 0f, 2f);
            v.InRange(nameof(Game), (int)Game, 0f, 2f);
            v.Positive(nameof(MissionTargetPoints), MissionTargetPoints);
            v.Positive(nameof(MissionMinSeconds), MissionMinSeconds);
            v.InRange(nameof(MissionStartSeconds), MissionStartSeconds, MissionMinSeconds, 600f);
            v.Positive(nameof(MissionShortenEvery), MissionShortenEvery);
            v.Positive(nameof(MissionGapTicks), MissionGapTicks);
            v.Positive(nameof(MissionRoundGapTicks), MissionRoundGapTicks);
            v.NonNegative(nameof(MissionGraceTicks), MissionGraceTicks);
            v.Positive(nameof(MissionEndDelayTicks), MissionEndDelayTicks);
            v.Positive(nameof(TimeAttackEndDelayTicks), TimeAttackEndDelayTicks);
            return v;
        }
    }
}
