using System;
using UnityEngine;

namespace Airerage.Runtime.Audio
{
    /// <summary>効果音の種類。</summary>
    public enum SoundId
    {
        /// <summary>攻撃を出した（風を切る音）。</summary>
        Swing,

        /// <summary>攻撃が当たった。</summary>
        Hit,

        /// <summary>強い攻撃が当たった（大きく吹き飛んだ）。</summary>
        HeavyHit,

        /// <summary>ふつうのガードで受けた（金属音）。</summary>
        Guard,

        /// <summary>ジャストガードに成功した（明るいチャイム）。</summary>
        Parry,

        /// <summary>ガードを構えた。</summary>
        GuardUp,

        /// <summary>撃破技のチャージ（上がっていく音）。</summary>
        Charge,

        /// <summary>ジャンプした（息を吐くような柔らかい音。いちばんよく鳴るので小さく低く。ユーザーの要望、2026-10-28）。</summary>
        Jump,

        /// <summary>ワイヤーを撃った（すぐに丸くなる「シュッ」。よく鳴るので小さく低く。ユーザーの要望、2026-10-28）。</summary>
        WireFire,
        WireAttach,

        /// <summary>攻撃をワイヤーでキャンセルした。</summary>
        WireCancel,

        /// <summary>ステージの外に出た（撃破）。</summary>
        Knockout,

        /// <summary>FATAL（速く打った撃破技）が当たった（とても重い打撃音。ユーザーの要望、2026-10-13）。</summary>
        Fatal,

        /// <summary>のけぞり中に地形で跳ね返った（ドンという鈍い音）。</summary>
        Bounce,

        /// <summary>ジャンプ台で打ち上がった（ばねの音）。</summary>
        JumpPad,

        /// <summary>加速リングで加速した（風を切って加速する音）。</summary>
        Boost,

        /// <summary>始まる前の演出で、名前が滑り込む（風を切る柔らかい音）。今は鳴らさない（2026-11-18 の要望で消した。番号は保つ）。</summary>
        IntroWhoosh,

        /// <summary>試合の開始（黒い帯を切り裂く鋭い音。高い音が下がる）。今は鳴らさない（2026-11-18 の要望で消した。番号は保つ）。</summary>
        IntroSlash,

        /// <summary>試合の終了（FINISH!。下がっていく和音）。</summary>
        Finish,

        /// <summary>コインを拾った（「チャリン」）。</summary>
        CoinPickup,

        /// <summary>拠点で所持コインを確定した（上がっていく明るい和音と、コインの音）。</summary>
        Bank,

        /// <summary>拠点が 10 秒後に移る（呼び鈴の「ピンポーン」。ユーザーの要望、2026-10-14）。</summary>
        BankNotice,

        /// <summary>100 枚のコインの予告（警報。ユーザーの要望、2026-10-14）。</summary>
        JackpotAlarm,

        /// <summary>アディショナルタイムに入った（短く2回鳴る笛）。</summary>
        Overtime,

        /// <summary>
        /// ホットエリアのフルーツを取った（みずみずしい「ポン」と、上がっていく 2 音のきらめき。ユーザーの要望、2026-11-02）。前は COIN RUSH の
        /// ファンファーレだった（COIN RUSH はなくした）。
        /// </summary>
        HotFruit,

        /// <summary>残り 10 秒の、1 秒ごとの短い音（ユーザーの選択、2026-10-14）。</summary>
        CountdownTick,

        /// <summary>100 枚のコインを取った（派手な獲得音。ユーザーの要望、2026-10-15）。</summary>
        JackpotGet,

        /// <summary>特殊攻撃を出した（鋭く上がる風の音。docs/13 T5-4）。</summary>
        SpecialMove,

        /// <summary>必殺技を出した（暗転に合わせた、低い唸りと上がっていく光の音）。</summary>
        SuperStart,

        /// <summary>自分の特殊攻撃のクールタイムが終わった・必殺技のゲージがたまった（小さく明るい音）。</summary>
        SkillReady,

        /// <summary>ミラーボールを置いた（きらめく和音。RISK TAKER の Q）。</summary>
        MirrorBall,

        /// <summary>セーフティボックスを置いた（重い金属の音と、鍵の音）。</summary>
        SafePlace,

        /// <summary>セーフティボックスが壊れた・時間切れでばらまいた（割れる音と、たくさんのコインの音）。</summary>
        SafeBreak,

        /// <summary>コイントス（コインをはじく「キン」）。</summary>
        CoinToss,

        /// <summary>ためている技の段階が上がった（上がっていく短いきらめき。RISK TAKER のオールイン）。</summary>
        ChargeUp,

        /// <summary>ためている技が最後の段階（虹）になった（明るい和音のきらめき）。</summary>
        ChargeMax,

        /// <summary>ルーレットが回り始めた（速いカチカチという音。ルーレットスマッシュ）。</summary>
        RouletteSpin,

        /// <summary>ルーレットが止まった（「カチャン」と鐘の音）。</summary>
        RouletteStop,

        /// <summary>セーフティボックスにコインがチャージされた（コインの音と小さなチャイム）。</summary>
        SafeCharge,

        /// <summary>セーフティボックスが 150 枚に着いた（少し派手な上がっていく和音）。</summary>
        SafeGold,

        /// <summary>セーフティボックスが上限の 300 枚に着いた（とても派手なファンファーレとコインのきらめき）。</summary>
        SafeMax,

        /// <summary>突風を撃った（強く吹き抜ける風の音。STORM RUNNER のウインドクローク）。</summary>
        Gust,

        /// <summary>風の帯を置いた（吹き上がっていく風の音。STORM RUNNER のスカイロケット）。</summary>
        SkyRocket,

        /// <summary>ワープポータルを置いた（宇宙的な揺れる和音。SPACE TRAVELER）。</summary>
        PortalPlace,

        /// <summary>ワープポータルで移った（吸い込まれて飛び出す音）。</summary>
        Warp,

        /// <summary>スペースミサイルを撃った（低い噴射音）。</summary>
        MissileFire,

        /// <summary>スペースミサイルが爆発した（重い爆発音）。</summary>
        MissileExplode,

        /// <summary>コズミックレイを撃った（唸りながら伸びるビームの音）。</summary>
        CosmicRay,

        /// <summary>メニューのカーソルを動かした・項目にマウスを乗せた（短く軽い「ピッ」。docs/15 T6-1）。</summary>
        UiMove,

        /// <summary>メニューで決定した（上がる 2 音の「ピロン」）。</summary>
        UiConfirm,

        /// <summary>一時停止のメニューを開いた（下がる 2 音と、低い「トン」）。</summary>
        UiPause,

        /// <summary>溶岩流・つららの予告（低いうなりと、速い警告音。ユーザーの要望、2026-10-19）。</summary>
        HazardWarning,

        /// <summary>吹雪の予告（上下するサイレンと、強まる風）。</summary>
        BlizzardWarning,

        /// <summary>吹雪で凍った（パキッと割れるような高い音と、冷たいきらめき）。</summary>
        Freeze,

        /// <summary>間欠泉が噴き出した（強く噴き上がる蒸気の音）。</summary>
        Geyser,

        /// <summary>感電した（細かく弾けるノイズと、震える低いうなり。SOLDERER。ユーザーの案、2026-10-21）。</summary>
        Zap,

        /// <summary>雷が地面を伝い始めた（鋭い放電と、低く響く雷鳴。SOLDERER のインバータ）。</summary>
        Thunder,

        /// <summary>ボウルで上からの投射物を防いだ（高い金属の「カン」と弾く音。PASTRY CHEF の空中上）。</summary>
        ShieldBlock,

        /// <summary>水に飛び込んだ（低く砕ける水しぶきと、泡の音。ユーザーの要望、2026-10-26）。</summary>
        Splash,

        /// <summary>溺れた（ごぼごぼと沈んでいく泡の音）。</summary>
        Drown,

        /// <summary>悪魔の手に握られた（低いうなりと、握りつぶす音。ユーザーの要望、2026-10-26）。</summary>
        Grab,

        /// <summary>時空に吸い込まれる（下がっていくうねり）・牢屋に現れる。</summary>
        Vortex,

        /// <summary>赤外線に触れた（短い警報）。</summary>
        Alarm,

        /// <summary>ピッチャーマシンがボールを打ち出した（ポンという音）。</summary>
        Pitch,

        /// <summary>タイトルで決定した（音声ファイル。なければ UiConfirm と同じ合成の音。docs/18 4.3）。</summary>
        UiTitleStart,

        /// <summary>キャラクターを決定した（音声ファイル。なければ UiConfirm と同じ合成の音。docs/18 4.3）。</summary>
        UiCharacterDecide,

        /// <summary>煙が広がった（THIEF の煙球の着弾、分身が煙になって消えた。こもった「ボフッ」）。</summary>
        Smoke,

        /// <summary>タレントスナッチの弾を撃った（THIEF の Q。短く鋭い「ピュッ」）。</summary>
        Snatch,

        /// <summary>技やギミックを奪った（THIEF の Q が当たった。高い 2 音の「キラン」）。</summary>
        Steal,

        /// <summary>バンクハイストでコインを得た（THIEF の R。コインがざらざらと流れ込み、最後に高い音）。</summary>
        Heist,

        /// <summary>砲弾を撃った（JUGGERNAUT の空中横・フラック。低く重い「ドン」）。</summary>
        Cannon,

        /// <summary>地雷を撃った・張り付いた（JUGGERNAUT の E。金属の「カチッ」）。</summary>
        MineSet,

        /// <summary>ヘリコプターが来て飛び去る（JUGGERNAUT の R。前後 2 つのローターが交互に空気を打つ「バタバタ」とタービンの唸り）。</summary>
        Helicopter,

        /// <summary>選べない場所を選んだ（JUGGERNAUT の R の N/A。低い 2 回の「ブブッ」）。</summary>
        Denied,

        /// <summary>
        /// ホットエリアの予告が始まった（拠点の呼び鈴とは別の、高く弾む上がっていく音: 駆け上がる 4 音ときらめき。ユーザーの要望、2026-11-02）。
        /// </summary>
        HotAreaNotice,

        /// <summary>だれかが WANTED になった（警戒させる低めのサイレン: 上下する 2 音のうなり。ユーザーの要望、2026-11-02）。</summary>
        WantedSiren,

        /// <summary>アイテムを拾った（明るい 2 音の上がる音。docs/20_item_plan.md）。</summary>
        ItemPickup,

        /// <summary>アクティブアイテムを使った（短い光の音）。</summary>
        ItemUse,

        /// <summary>アイテムを捨てた（下がる短い音）。</summary>
        ItemDiscard,

        /// <summary>刀を振った（櫓落としの振り。短い風切り）。</summary>
        ItemSlash,

        /// <summary>メニューで次の画面へ進んだ（空へ吸い込まれる風。音声ファイル。2026-11-07。docs/18 4.19）。</summary>
        UiWhoosh,

        /// <summary>メニューで前の画面へ戻った（後ろへ遠ざかる風。音声ファイル。2026-11-07。docs/18 4.19）。</summary>
        UiWhooshBack,

        /// <summary>
        /// 恐怖の館の鬼火の輪をくぐった（精霊・妖精を思わせる澄んだ音: ガラスの鈴のような上がる 4 音と、細かいきらめき、小さなこだま。
        /// コインの音の代わり。2026-11-26 の要望）。
        /// </summary>
        WispChime,

        /// <summary>
        /// からくり屋敷のししおどしが石を打った（竹の「カコーン」: 乾いた打音と、中が空の竹の響き、庭に返る小さなこだま。
        /// 2026-11-30 の要望で作った新しいステージ）。
        /// </summary>
        BambooClack,

        /// <summary>
        /// 下水道の放流（路地裏。2026-12-01 の要望）: 一気に流れ込む水のごう音（低いうなりと、濁流が壁と梯子に当たって砕ける音）。
        /// </summary>
        FloodRoar,

        /// <summary>
        /// 秋の森の動物が出てきた（2026-12-02 の 2 回目の要望: 特殊な通知音）。木の拍子木のような 2 つの乾いた打音、森の鳥のさえずり
        /// （速く上がる短い 3 声）、明るい五音の笛の動機（レ・ミ・ラ）。ほかの告知音（拠点の呼び鈴・ホットエリア）と聞き分けられるように。
        /// </summary>
        AnimalNotice,

        /// <summary>
        /// からくり屋敷の木人を打った（2026-12-08 の要望）: 硬い木の柱を打つ鈍い「コッ」（短い打音と、詰まった木の低い響き。竹の
        /// ししおどしより低く短い）。
        /// </summary>
        DummyHit,

        /// <summary>
        /// 木人が根元から折れた（2026-12-08 の要望）: 木が裂ける「バキッ」（鋭い割れの音と、繊維がちぎれるパチパチ、幹が倒れる低い音）。
        /// </summary>
        DummyBreak,

        /// <summary>
        /// 折れた木人が直った（2026-12-08 の要望）: 木を組み直す「コトン」と、明るい木琴の 3 音（レ・ラ・レ）。
        /// </summary>
        DummyRepair,

        /// <summary>
        /// 池の鯉が跳ねた・着水した（2026-12-08 の要望）: 水面を割る「パシャッ」（低い水音と、細かいしぶきのノイズ、泡の小さな音）。
        /// </summary>
        KoiSplash,

        /// <summary>
        /// 首位が替わった（V-7。docs/23 T10-16）: 短く上がる明るい 4 音（C6・E6・G6・C7）と、下から上がる小さな風の音。3 位以下からの
        /// 大逆転（COMEBACK!）は、同じ音を少し高く鳴らす（NoticeHud）。
        /// </summary>
        LeadChange,

        /// <summary>
        /// 速さの風（V-9。docs/23 T10-16）: 継ぎ目なく繰り返す風の音（2 秒。低いうなり・中くらいの帯の風・高い笛のような風の 3 つの帯と、
        /// ゆっくりした強弱）。速いほど大きく高く鳴らす（MatchScreenFx。耳もとを切る風の音で速さを感じさせる。レースゲームの作り方）。
        /// </summary>
        SpeedWind,

        /// <summary>
        /// 味方のピン（U-1。docs/23 T10-21）: 澄んだ 2 音（E6・B6）の「ピコッ」。Apex Legends・Overwatch 2 のピンの音のように短く高く、
        /// 戦いの音に埋もれない（矩形波の芯と正弦波の倍音）。助けを求めるピンは、同じ音を低くして鳴らす（OnlineRunner）。
        /// </summary>
        Ping,

        /// <summary>エモートの吹き出しが出た（U-2）: 丸くはずむ「ポン」（下から上がる正弦波と、ごく短い木の打音）。</summary>
        EmotePop,

        /// <summary>待機所の定型文が届いた（U-9）: 小さく短い 2 音の「ピロッ」（三角波。メニューのカーソルの音より柔らかい）。</summary>
        ChatBlip,

        /// <summary>
        /// 実績を達成した・報酬をもらった（L-1。docs/23 T10-27）: 上がる 3 音（G5・D6・G6）の柔らかい鐘（三角波の芯と、少しずらした倍音）と、
        /// きらめく高い音の粒。試合の結果の画面の上で鳴るので、ほかの効果音より短く控えめに。
        /// </summary>
        AchievementUnlock,

        /// <summary>
        /// モードを決めて次の画面へ（CascadeCut。2026-12-25。docs/18 4.22）: 札がワイヤーのように走って伸び、上下に開いて画面を覆い（0.30 秒）、
        /// 文字が打ち込まれ、柱に切れて順に抜ける。ここから下の音は録音と計算で作ったもの（SoundBank）。合成の音は、似た音で代わりをする。
        /// </summary>
        UiCascade,

        /// <summary>モードの画面から戻る（CascadeCut の逆向き）。</summary>
        UiCascadeBack,

        /// <summary>できない・足りない（失敗演出。留め具が噛み合わない低い「ガッ・ガッ」）。</summary>
        UiRefused,

        /// <summary>試合へ入る扉が閉じる（ScreenCurtain。0.32 秒でぶつかり、合わせ目の札が噛む）。</summary>
        UiGateClose,

        /// <summary>扉が開く（錠が外れ、重い扉が左右へ滑って止まる）。</summary>
        UiGateOpen,

        /// <summary>始まりの合図「ON YOUR MARKS」。</summary>
        CallMarks = 103,    // 前の 2 つ（題字の音）は 2027-01-01 に消した。後ろの番号は変えない。

        /// <summary>始まりの合図「GET READY」。</summary>
        CallReady,

        /// <summary>始まりへ向けて吸い込まれる音（0.86 秒ちょうどで切れる。終わりを「ROLL!」に合わせて鳴らす）。</summary>
        CallRise,

        /// <summary>始まりの合図「ROLL!」。</summary>
        CallGo,

        /// <summary>結果: 1 位の札が叩きつけられる。</summary>
        ResultSlam,

        /// <summary>結果: 順位の札が滑り込んで止まる。</summary>
        ResultRow,

        /// <summary>結果: 称号の印が押される。</summary>
        ResultStamp,

        /// <summary>コンボが 1 つ伸びた（曲の調の音階を 1 つずつ上げて鳴らす。ComboHud）。</summary>
        ComboStep,

        /// <summary>コンボの褒め言葉（PraiseAct。段階の順に GOOD・GREAT・EXCELLENT・WONDERFUL・LEGENDARY。並びを変えない）。</summary>
        PraiseGood,
        PraiseGreat,
        PraiseExcellent,
        PraiseWonderful,
        PraiseLegendary,

        /// <summary>撃破された人が戻ってきた（光の柱が降りる）。</summary>
        Respawn,

        /// <summary>強い攻撃のヒットストップが終わって、吹き飛び始めた（HitAct の解放に合わせる）。</summary>
        Launch,

        /// <summary>赤い 20 枚のコインなど、一度に多くのコインを得た。</summary>
        CoinBig,

        /// <summary>拠点・ホットエリア・100 枚のコインが現れる（吸い込まれる音から始まり、現れる瞬間が山。AppearSignal が前もって鳴らす）。</summary>
        Appear,

        /// <summary>自分のミッションを達成した・失敗した（札 VerdictAct の動きに合わせる）。</summary>
        MissionClear,
        MissionFail,
    }

    /// <summary>
    /// 仮の効果音と BGM を、音声ファイルを使わずにその場で合成する（ユーザーの要望、2026-10-13）。
    /// 簡単な波形（正弦波、矩形波、三角波、のこぎり波、ノイズ）と減衰の組み合わせで作る。乱数は種を固定するので、毎回同じ音になる。
    /// 表示（演出）のためのもので、シミュレーションには関係しない。本番の音ができたら GameAudio の差し替えで置き換える。
    /// </summary>
    public static class ProceduralAudio
    {
        public const int SeSampleRate = 44100;
        public const int BgmSampleRate = 22050;

        /// <summary>BGM のテンポ（拍/分）と長さ（小節。4/4 拍子）。</summary>
        public const float BgmTempo = 140f;
        public const int BgmBars = 8;

        private enum Wave
        {
            Sine,
            Square,
            Pulse25,
            Triangle,
            Saw,
        }

        public static AudioClip CreateClip(SoundId id)
        {
            return ToClip("SE_" + id, Synthesize(id), SeSampleRate);
        }

        public static AudioClip CreateBgm()
        {
            return ToClip("BGM_Temporary", SynthesizeBgm(), BgmSampleRate);
        }

        /// <summary>緊張感のある BGM（100 枚のコインの予告から試合の終わりまで。ユーザーの要望、2026-10-14）。</summary>
        public static AudioClip CreateTenseBgm()
        {
            return ToClip("BGM_Tense_Temporary", SynthesizeTenseBgm(), BgmSampleRate);
        }

        /// <summary>緊張感のある BGM のテンポ（拍/分）。</summary>
        public const float TenseBgmTempo = 168f;

        /// <summary>効果音の波形（SeSampleRate、モノラル、-1〜1）。</summary>
        public static float[] Synthesize(SoundId id)
        {
            var rng = new System.Random(1000 + (int)id);
            const int r = SeSampleRate;
            float[] b;
            switch (id)
            {
                case SoundId.Swing:
                    b = new float[Samples(0.16f, r)];
                    AddNoise(b, r, rng, 0f, 0.16f, 0.5f, 0.05f, 0.05f, 900f, 3500f, 400f);
                    break;
                case SoundId.Hit:
                    b = new float[Samples(0.22f, r)];
                    AddNoise(b, r, rng, 0f, 0.12f, 0.9f, 0.001f, 0.03f, 5000f, 5000f, 200f);
                    AddTone(b, r, 0f, 0.2f, 190f, 55f, Wave.Sine, 0.9f, 0.002f, 0.07f);
                    AddTone(b, r, 0f, 0.03f, 1400f, 900f, Wave.Square, 0.15f, 0.001f, 0.01f);
                    break;
                case SoundId.HeavyHit:
                    b = new float[Samples(0.5f, r)];
                    AddNoise(b, r, rng, 0f, 0.35f, 1f, 0.001f, 0.08f, 3500f, 1200f, 60f);
                    AddTone(b, r, 0f, 0.45f, 140f, 38f, Wave.Sine, 1f, 0.002f, 0.16f);
                    AddTone(b, r, 0f, 0.05f, 900f, 300f, Wave.Saw, 0.25f, 0.001f, 0.02f);
                    break;
                case SoundId.Guard:
                    b = new float[Samples(0.3f, r)];
                    AddTone(b, r, 0f, 0.3f, 1250f, 1250f, Wave.Sine, 0.45f, 0.001f, 0.07f);
                    AddTone(b, r, 0f, 0.3f, 1873f, 1873f, Wave.Sine, 0.35f, 0.001f, 0.06f);
                    AddTone(b, r, 0f, 0.3f, 2461f, 2461f, Wave.Sine, 0.25f, 0.001f, 0.05f);
                    AddNoise(b, r, rng, 0f, 0.03f, 0.6f, 0.001f, 0.008f, 8000f, 8000f, 2000f);
                    break;
                case SoundId.Parry:
                    b = new float[Samples(0.9f, r)];
                    int[] notes = { 88, 92, 95, 100 }; // E6 G#6 B6 E7
                    for (int i = 0; i < notes.Length; i++)
                    {
                        float f = NoteFrequency(notes[i]);
                        AddTone(b, r, i * 0.05f, 0.7f, f, f, Wave.Sine, 0.45f, 0.002f, 0.22f);
                        AddTone(b, r, i * 0.05f, 0.5f, f * 2f, f * 2f, Wave.Sine, 0.12f, 0.002f, 0.12f);
                    }
                    AddNoise(b, r, rng, 0f, 0.5f, 0.25f, 0.005f, 0.15f, 12000f, 12000f, 6000f);
                    break;
                case SoundId.GuardUp:
                    b = new float[Samples(0.12f, r)];
                    AddNoise(b, r, rng, 0f, 0.1f, 0.35f, 0.005f, 0.03f, 9000f, 9000f, 3000f);
                    AddTone(b, r, 0f, 0.1f, 900f, 1100f, Wave.Sine, 0.3f, 0.003f, 0.04f);
                    break;
                case SoundId.Charge:
                    // 撃破技のチャージ（16 ティック = 約 0.27 秒）に合わせて上がっていく音。
                    b = new float[Samples(0.3f, r)];
                    AddTone(b, r, 0f, 0.3f, 220f, 1100f, Wave.Pulse25, 0.35f, 0.02f, 0.5f);
                    AddTone(b, r, 0f, 0.3f, 440f, 2200f, Wave.Sine, 0.2f, 0.02f, 0.5f);
                    ApplyTremolo(b, r, 28f, 0.5f);
                    break;
                case SoundId.Jump:
                    // 4 人分が重なっても耳に響かないよう、矩形波をやめて、低く絞ったノイズの「フッ」と低い正弦波の小さな「ポン」に
                    // した（ユーザーの要望、2026-10-28。前より聞こえの大きさで約 10 dB 小さく、音の中心は約 950 → 450Hz）。
                    b = new float[Samples(0.16f, r)];
                    AddNoise(b, r, rng, 0f, 0.16f, 0.6f, 0.008f, 0.04f, 1400f, 500f, 150f);
                    AddTone(b, r, 0f, 0.1f, 170f, 300f, Wave.Sine, 0.5f, 0.004f, 0.03f);
                    break;
                case SoundId.WireFire:
                    // のこぎり波と明るいノイズをやめて、すぐに丸くなるノイズの「シュッ」と下がる正弦波にした（ユーザーの要望、
                    // 2026-10-28。前より約 8 dB 小さく、音の中心は約 3800 → 1300Hz）。
                    b = new float[Samples(0.14f, r)];
                    AddNoise(b, r, rng, 0f, 0.13f, 0.7f, 0.004f, 0.04f, 2000f, 600f, 300f);
                    AddTone(b, r, 0f, 0.1f, 420f, 180f, Wave.Sine, 0.35f, 0.002f, 0.03f);
                    break;
                case SoundId.WireAttach:
                    b = new float[Samples(0.12f, r)];
                    AddTone(b, r, 0f, 0.12f, 260f, 110f, Wave.Sine, 0.7f, 0.001f, 0.035f);
                    AddNoise(b, r, rng, 0f, 0.02f, 0.5f, 0.001f, 0.006f, 7000f, 7000f, 1500f);
                    break;
                case SoundId.WireCancel:
                    b = new float[Samples(0.3f, r)];
                    AddNoise(b, r, rng, 0f, 0.15f, 0.45f, 0.01f, 0.05f, 2000f, 7000f, 600f);
                    AddTone(b, r, 0.03f, 0.25f, NoteFrequency(79), NoteFrequency(79), Wave.Pulse25, 0.2f, 0.002f, 0.06f);
                    AddTone(b, r, 0.09f, 0.2f, NoteFrequency(86), NoteFrequency(86), Wave.Pulse25, 0.2f, 0.002f, 0.06f);
                    break;
                case SoundId.Knockout:
                    b = new float[Samples(1.1f, r)];
                    AddTone(b, r, 0f, 0.8f, 900f, 70f, Wave.Square, 0.35f, 0.005f, 0.4f);
                    AddNoise(b, r, rng, 0.25f, 0.85f, 0.9f, 0.01f, 0.25f, 1500f, 300f, 40f);
                    AddTone(b, r, 0.25f, 0.8f, 90f, 35f, Wave.Sine, 0.9f, 0.005f, 0.3f);
                    break;
                case SoundId.Fatal:
                    // 鋭い当たりの瞬間、深く長い低音、割れたような中音、重いノイズを重ねる。
                    b = new float[Samples(1.4f, r)];
                    AddNoise(b, r, rng, 0f, 0.06f, 1f, 0.0005f, 0.015f, 12000f, 12000f, 3000f);
                    AddTone(b, r, 0f, 1.3f, 130f, 24f, Wave.Sine, 1f, 0.002f, 0.45f);
                    AddTone(b, r, 0f, 0.5f, 420f, 70f, Wave.Saw, 0.45f, 0.002f, 0.15f);
                    AddTone(b, r, 0f, 0.35f, 2600f, 1900f, Wave.Sine, 0.25f, 0.001f, 0.08f);
                    AddNoise(b, r, rng, 0f, 1.2f, 1f, 0.002f, 0.3f, 2500f, 150f, 30f);
                    break;
                case SoundId.Bounce:
                    b = new float[Samples(0.3f, r)];
                    AddTone(b, r, 0f, 0.28f, 95f, 45f, Wave.Sine, 1f, 0.001f, 0.09f);
                    AddNoise(b, r, rng, 0f, 0.08f, 0.6f, 0.001f, 0.025f, 1800f, 600f, 80f);
                    AddTone(b, r, 0f, 0.04f, 600f, 300f, Wave.Triangle, 0.3f, 0.001f, 0.012f);
                    break;
                case SoundId.JumpPad:
                    // 低い音から一気に上がる「ビョン」に、揺れ（ばねの震え）を加える。
                    b = new float[Samples(0.4f, r)];
                    AddTone(b, r, 0f, 0.38f, 140f, 900f, Wave.Triangle, 0.6f, 0.002f, 0.15f);
                    AddTone(b, r, 0f, 0.3f, 280f, 1800f, Wave.Sine, 0.25f, 0.002f, 0.1f);
                    ApplyTremolo(b, r, 18f, 0.35f);
                    AddTone(b, r, 0f, 0.05f, 90f, 60f, Wave.Sine, 0.7f, 0.001f, 0.02f);
                    break;
                case SoundId.Boost:
                    // 風（帯域が上がるノイズ）と、上がっていく明るい音。
                    b = new float[Samples(0.45f, r)];
                    AddNoise(b, r, rng, 0f, 0.42f, 0.6f, 0.01f, 0.18f, 800f, 6000f, 500f);
                    AddTone(b, r, 0f, 0.35f, NoteFrequency(72), NoteFrequency(84), Wave.Pulse25, 0.18f, 0.005f, 0.12f);
                    AddTone(b, r, 0.06f, 0.3f, NoteFrequency(79), NoteFrequency(91), Wave.Pulse25, 0.14f, 0.005f, 0.1f);
                    break;
                case SoundId.IntroWhoosh:
                    b = new float[Samples(0.4f, r)];
                    AddNoise(b, r, rng, 0f, 0.38f, 0.45f, 0.06f, 0.14f, 500f, 3200f, 300f);
                    AddTone(b, r, 0f, 0.3f, 180f, 260f, Wave.Sine, 0.25f, 0.05f, 0.12f);
                    break;
                case SoundId.IntroSlash:
                    b = new float[Samples(0.6f, r)];
                    AddNoise(b, r, rng, 0f, 0.22f, 0.9f, 0.001f, 0.06f, 9000f, 4000f, 2500f);
                    AddTone(b, r, 0f, 0.5f, 2600f, 1700f, Wave.Sine, 0.25f, 0.001f, 0.18f);
                    AddTone(b, r, 0f, 0.35f, 110f, 60f, Wave.Sine, 0.6f, 0.002f, 0.12f);
                    break;
                case SoundId.Finish:
                    b = new float[Samples(1.3f, r)];
                    int[] chord = { 84, 79, 76, 72 }; // C6 G5 E5 C5 を順に下がる
                    for (int i = 0; i < chord.Length; i++)
                    {
                        float f = NoteFrequency(chord[i]);
                        AddTone(b, r, i * 0.12f, 0.9f, f, f, Wave.Triangle, 0.4f, 0.003f, 0.35f);
                        AddTone(b, r, i * 0.12f, 0.6f, f * 2f, f * 2f, Wave.Pulse25, 0.1f, 0.003f, 0.2f);
                    }
                    break;
                case SoundId.CoinPickup:
                    b = new float[Samples(0.35f, r)];
                    AddTone(b, r, 0f, 0.12f, NoteFrequency(88), NoteFrequency(88), Wave.Square, 0.22f, 0.001f, 0.04f);
                    AddTone(b, r, 0.06f, 0.28f, NoteFrequency(95), NoteFrequency(95), Wave.Sine, 0.4f, 0.001f, 0.1f);
                    AddTone(b, r, 0.06f, 0.2f, NoteFrequency(107), NoteFrequency(107), Wave.Sine, 0.12f, 0.001f, 0.06f);
                    break;
                case SoundId.Bank:
                    // C5 E5 G5 C6 を速く上がり、最後に高いコインの音を重ねる。
                    b = new float[Samples(0.8f, r)];
                    int[] rise = { 72, 76, 79, 84 };
                    for (int i = 0; i < rise.Length; i++)
                    {
                        float f = NoteFrequency(rise[i]);
                        AddTone(b, r, i * 0.06f, 0.5f, f, f, Wave.Triangle, 0.35f, 0.002f, 0.18f);
                        AddTone(b, r, i * 0.06f, 0.3f, f * 2f, f * 2f, Wave.Pulse25, 0.08f, 0.002f, 0.1f);
                    }
                    AddTone(b, r, 0.24f, 0.4f, NoteFrequency(96), NoteFrequency(96), Wave.Sine, 0.3f, 0.001f, 0.14f);
                    AddTone(b, r, 0.24f, 0.3f, NoteFrequency(103), NoteFrequency(103), Wave.Sine, 0.12f, 0.001f, 0.08f);
                    break;
                case SoundId.BankNotice:
                    // 「ピン」（E5）、「ポーン」（C5）。鐘のように、少しずれた倍音を重ねて長く残す。
                    b = new float[Samples(1.6f, r)];
                    int[] bell = { 76, 72 };
                    for (int i = 0; i < bell.Length; i++)
                    {
                        float f = NoteFrequency(bell[i]);
                        float start = i * 0.42f;
                        AddTone(b, r, start, 1.1f, f, f, Wave.Sine, 0.6f, 0.003f, 0.45f);
                        AddTone(b, r, start, 0.8f, f * 2f, f * 2f, Wave.Sine, 0.18f, 0.003f, 0.25f);
                        AddTone(b, r, start, 0.4f, f * 2.76f, f * 2.76f, Wave.Sine, 0.08f, 0.002f, 0.1f);
                    }
                    break;
                case SoundId.JackpotAlarm:
                    // 高い音と低い音を交互に速く鳴らす警報（4 往復）と、下から上がるうなり。
                    b = new float[Samples(1.8f, r)];
                    for (int i = 0; i < 8; i++)
                    {
                        float f = i % 2 == 0 ? 988f : 740f;
                        AddTone(b, r, i * 0.2f, 0.2f, f, f, Wave.Square, 0.22f, 0.004f, 0.2f);
                        AddTone(b, r, i * 0.2f, 0.2f, f * 0.5f, f * 0.5f, Wave.Saw, 0.14f, 0.004f, 0.2f);
                    }
                    AddTone(b, r, 0f, 1.7f, 110f, 330f, Wave.Saw, 0.2f, 0.05f, 1.2f);
                    break;
                case SoundId.Overtime:
                    // 笛（高い正弦波を少し揺らす）を短く2回、最後に下の和音。
                    b = new float[Samples(1f, r)];
                    for (int i = 0; i < 2; i++)
                    {
                        AddTone(b, r, i * 0.22f, 0.18f, 2350f, 2250f, Wave.Sine, 0.4f, 0.005f, 0.12f);
                        AddNoise(b, r, rng, i * 0.22f, 0.18f, 0.12f, 0.005f, 0.1f, 6000f, 6000f, 2000f);
                    }
                    AddTone(b, r, 0.44f, 0.5f, NoteFrequency(62), NoteFrequency(62), Wave.Saw, 0.25f, 0.005f, 0.3f);
                    AddTone(b, r, 0.44f, 0.5f, NoteFrequency(69), NoteFrequency(69), Wave.Saw, 0.2f, 0.005f, 0.3f);
                    break;
                case SoundId.HotFruit:
                    // 弾けて上がる「ポン」（はじける実）、上がっていく E6・B6 のきらめき、短い水しぶき。
                    b = new float[Samples(0.6f, r)];
                    AddTone(b, r, 0f, 0.12f, 520f, 1250f, Wave.Sine, 0.45f, 0.002f, 0.08f);
                    AddTone(b, r, 0f, 0.12f, 260f, 620f, Wave.Triangle, 0.2f, 0.002f, 0.07f);
                    AddNoise(b, r, rng, 0f, 0.1f, 0.12f, 0.002f, 0.06f, 7000f, 3000f, 1500f);
                    AddTone(b, r, 0.08f, 0.25f, NoteFrequency(88), NoteFrequency(88), Wave.Sine, 0.2f, 0.002f, 0.18f);
                    AddTone(b, r, 0.16f, 0.4f, NoteFrequency(95), NoteFrequency(95), Wave.Sine, 0.18f, 0.002f, 0.3f);
                    break;
                case SoundId.CountdownTick:
                    // 短く高い「ピッ」。
                    b = new float[Samples(0.15f, r)];
                    AddTone(b, r, 0f, 0.1f, 1760f, 1760f, Wave.Square, 0.25f, 0.002f, 0.05f);
                    AddTone(b, r, 0f, 0.1f, 880f, 880f, Wave.Sine, 0.2f, 0.002f, 0.06f);
                    break;
                case SoundId.JackpotGet:
                    // 2 オクターブを駆け上がるアルペジオ、明るい和音の伸ばし、たくさんのコインのきらめき。
                    b = new float[Samples(2f, r)];
                    int[] climb = { 72, 76, 79, 84, 88, 91, 96, 100 };
                    for (int i = 0; i < climb.Length; i++)
                    {
                        float f = NoteFrequency(climb[i]);
                        AddTone(b, r, i * 0.05f, 0.18f, f, f, Wave.Pulse25, 0.2f, 0.002f, 0.08f);
                        AddTone(b, r, i * 0.05f, 0.18f, f * 0.5f, f * 0.5f, Wave.Triangle, 0.2f, 0.002f, 0.08f);
                    }
                    int[] shine = { 84, 88, 91, 96 };
                    foreach (int note in shine)
                    {
                        float f = NoteFrequency(note);
                        AddTone(b, r, 0.42f, 1.4f, f, f, Wave.Square, 0.12f, 0.01f, 0.9f);
                        AddTone(b, r, 0.42f, 1.4f, f * 1.003f, f * 1.003f, Wave.Triangle, 0.18f, 0.01f, 0.9f);
                    }
                    for (int i = 0; i < 10; i++)
                    {
                        float f = NoteFrequency(98 + (i * 5) % 12);
                        AddTone(b, r, 0.45f + i * 0.09f, 0.25f, f, f, Wave.Sine, 0.14f, 0.001f, 0.1f);
                    }
                    break;
                case SoundId.SpecialMove:
                    // 風を切る音（通常攻撃より強く、高く上がる）に、短い電子音の上昇を重ねる。
                    b = new float[Samples(0.32f, r)];
                    AddNoise(b, r, rng, 0f, 0.28f, 0.7f, 0.01f, 0.09f, 1200f, 7000f, 500f);
                    AddTone(b, r, 0f, 0.22f, 330f, 1320f, Wave.Saw, 0.22f, 0.003f, 0.08f);
                    AddTone(b, r, 0.04f, 0.2f, 660f, 1980f, Wave.Pulse25, 0.12f, 0.003f, 0.07f);
                    break;
                case SoundId.SuperStart:
                    // 暗転の間（約 0.3 秒）に低い唸りが上がり、最後に明るい和音で光る。
                    b = new float[Samples(1.1f, r)];
                    AddTone(b, r, 0f, 0.45f, 55f, 220f, Wave.Saw, 0.45f, 0.01f, 0.3f);
                    AddTone(b, r, 0f, 0.45f, 110f, 440f, Wave.Square, 0.18f, 0.01f, 0.3f);
                    AddNoise(b, r, rng, 0f, 0.4f, 0.4f, 0.05f, 0.2f, 400f, 6000f, 200f);
                    ApplyTremolo(b, r, 18f, 0.35f);
                    int[] flash = { 79, 83, 86, 91 };
                    foreach (int note in flash)
                    {
                        float f = NoteFrequency(note);
                        AddTone(b, r, 0.3f, 0.8f, f, f, Wave.Triangle, 0.2f, 0.004f, 0.4f);
                        AddTone(b, r, 0.3f, 0.6f, f * 2f, f * 2f, Wave.Sine, 0.08f, 0.004f, 0.25f);
                    }
                    AddNoise(b, r, rng, 0.3f, 0.12f, 0.6f, 0.001f, 0.05f, 9000f, 9000f, 2000f);
                    break;
                case SoundId.SkillReady:
                    b = new float[Samples(0.25f, r)];
                    AddTone(b, r, 0f, 0.12f, NoteFrequency(88), NoteFrequency(88), Wave.Sine, 0.35f, 0.002f, 0.05f);
                    AddTone(b, r, 0.06f, 0.18f, NoteFrequency(95), NoteFrequency(95), Wave.Sine, 0.35f, 0.002f, 0.07f);
                    break;
                case SoundId.MirrorBall:
                    b = new float[Samples(0.8f, r)];
                    int[] sparkle = { 84, 88, 91, 95, 100 };
                    for (int i = 0; i < sparkle.Length; i++)
                    {
                        float f = NoteFrequency(sparkle[i]);
                        AddTone(b, r, i * 0.04f, 0.5f, f, f, Wave.Sine, 0.25f, 0.002f, 0.2f);
                        AddTone(b, r, i * 0.04f, 0.3f, f * 2f, f * 2f, Wave.Sine, 0.08f, 0.002f, 0.1f);
                    }
                    ApplyTremolo(b, r, 12f, 0.3f);
                    break;
                case SoundId.SafePlace:
                    b = new float[Samples(0.45f, r)];
                    AddTone(b, r, 0f, 0.3f, 110f, 70f, Wave.Sine, 0.9f, 0.001f, 0.12f);
                    AddNoise(b, r, rng, 0f, 0.06f, 0.6f, 0.001f, 0.02f, 3000f, 1200f, 200f);
                    AddTone(b, r, 0.18f, 0.08f, 2400f, 2400f, Wave.Square, 0.12f, 0.001f, 0.02f);
                    AddTone(b, r, 0.26f, 0.08f, 1800f, 1800f, Wave.Square, 0.12f, 0.001f, 0.02f);
                    break;
                case SoundId.SafeBreak:
                    b = new float[Samples(1.2f, r)];
                    AddNoise(b, r, rng, 0f, 0.3f, 1f, 0.001f, 0.1f, 6000f, 1500f, 300f);
                    AddTone(b, r, 0f, 0.4f, 160f, 50f, Wave.Saw, 0.5f, 0.002f, 0.15f);
                    for (int i = 0; i < 14; i++)
                    {
                        float f = NoteFrequency(93 + (i * 7) % 12);
                        AddTone(b, r, 0.15f + i * 0.05f, 0.2f, f, f, Wave.Sine, 0.16f, 0.001f, 0.08f);
                    }
                    break;
                case SoundId.CoinToss:
                    b = new float[Samples(0.3f, r)];
                    AddTone(b, r, 0f, 0.25f, NoteFrequency(98), NoteFrequency(98), Wave.Sine, 0.4f, 0.001f, 0.1f);
                    AddTone(b, r, 0f, 0.2f, NoteFrequency(105), NoteFrequency(105), Wave.Sine, 0.2f, 0.001f, 0.07f);
                    break;
                case SoundId.ChargeUp:
                    b = new float[Samples(0.35f, r)];
                    AddTone(b, r, 0f, 0.2f, 520f, 1040f, Wave.Triangle, 0.35f, 0.003f, 0.08f);
                    AddTone(b, r, 0.08f, 0.25f, NoteFrequency(91), NoteFrequency(91), Wave.Sine, 0.25f, 0.002f, 0.12f);
                    AddTone(b, r, 0.12f, 0.2f, NoteFrequency(96), NoteFrequency(96), Wave.Sine, 0.15f, 0.002f, 0.1f);
                    break;
                case SoundId.ChargeMax:
                {
                    b = new float[Samples(1.1f, r)];
                    AddTone(b, r, 0f, 0.4f, 300f, 1500f, Wave.Saw, 0.12f, 0.005f, 0.1f);
                    int[] maxChord = { 84, 88, 91, 96, 100 };
                    for (int i = 0; i < maxChord.Length; i++)
                    {
                        float f = NoteFrequency(maxChord[i]);
                        AddTone(b, r, i * 0.04f, 0.8f, f, f, Wave.Sine, 0.18f, 0.002f, 0.35f);
                        AddTone(b, r, i * 0.04f, 0.4f, f * 2f, f * 2f, Wave.Sine, 0.05f, 0.002f, 0.15f);
                    }
                    ApplyTremolo(b, r, 16f, 0.35f);
                    break;
                }
                case SoundId.RouletteSpin:
                    b = new float[Samples(0.4f, r)];
                    for (int i = 0; i < 12; i++)
                    {
                        AddTone(b, r, i * 0.028f, 0.012f, 2600f, 2200f, Wave.Square, 0.16f, 0.0005f, 0.006f);
                    }
                    AddNoise(b, r, rng, 0f, 0.35f, 0.12f, 0.02f, 0.15f, 1800f, 900f, 300f);
                    break;
                case SoundId.RouletteStop:
                    b = new float[Samples(0.8f, r)];
                    AddNoise(b, r, rng, 0f, 0.05f, 0.5f, 0.001f, 0.02f, 4000f, 1500f, 400f);
                    AddTone(b, r, 0f, 0.05f, 180f, 90f, Wave.Sine, 0.6f, 0.001f, 0.03f);
                    AddTone(b, r, 0.05f, 0.7f, NoteFrequency(91), NoteFrequency(91), Wave.Sine, 0.35f, 0.002f, 0.4f);
                    AddTone(b, r, 0.05f, 0.5f, NoteFrequency(103), NoteFrequency(103), Wave.Sine, 0.1f, 0.002f, 0.25f);
                    break;
                case SoundId.SafeCharge:
                    b = new float[Samples(0.4f, r)];
                    AddTone(b, r, 0f, 0.15f, NoteFrequency(98), NoteFrequency(98), Wave.Sine, 0.3f, 0.001f, 0.08f);
                    AddTone(b, r, 0.06f, 0.2f, NoteFrequency(103), NoteFrequency(103), Wave.Sine, 0.25f, 0.001f, 0.1f);
                    AddTone(b, r, 0.12f, 0.25f, NoteFrequency(91), NoteFrequency(91), Wave.Triangle, 0.15f, 0.002f, 0.12f);
                    break;
                case SoundId.SafeGold:
                {
                    b = new float[Samples(1f, r)];
                    int[] goldRise = { 79, 84, 88, 91, 96 };
                    for (int i = 0; i < goldRise.Length; i++)
                    {
                        float f = NoteFrequency(goldRise[i]);
                        float length = i == goldRise.Length - 1 ? 0.6f : 0.1f;
                        AddTone(b, r, i * 0.07f, length, f, f, Wave.Pulse25, 0.18f, 0.002f, i == goldRise.Length - 1 ? 0.35f : 0.05f);
                        AddTone(b, r, i * 0.07f, length, f * 0.5f, f * 0.5f, Wave.Triangle, 0.2f, 0.002f, i == goldRise.Length - 1 ? 0.35f : 0.05f);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        float f = NoteFrequency(98 + (i * 5) % 9);
                        AddTone(b, r, 0.35f + i * 0.06f, 0.15f, f, f, Wave.Sine, 0.12f, 0.001f, 0.06f);
                    }
                    break;
                }
                case SoundId.SafeMax:
                {
                    // 低い打撃、3 オクターブを駆け上がるアルペジオ、長い和音の伸ばし、降り注ぐコインのきらめき。
                    b = new float[Samples(2.4f, r)];
                    AddTone(b, r, 0f, 0.3f, 120f, 60f, Wave.Sine, 0.7f, 0.001f, 0.15f);
                    AddNoise(b, r, rng, 0f, 0.15f, 0.4f, 0.001f, 0.08f, 5000f, 2000f, 300f);
                    int[] safeClimb = { 67, 72, 76, 79, 84, 88, 91, 96, 100, 103 };
                    for (int i = 0; i < safeClimb.Length; i++)
                    {
                        float f = NoteFrequency(safeClimb[i]);
                        AddTone(b, r, 0.1f + i * 0.045f, 0.16f, f, f, Wave.Pulse25, 0.16f, 0.002f, 0.07f);
                    }
                    int[] safeChord = { 72, 76, 79, 84, 88 };
                    foreach (int note in safeChord)
                    {
                        float f = NoteFrequency(note);
                        AddTone(b, r, 0.6f, 1.6f, f, f, Wave.Triangle, 0.12f, 0.01f, 0.9f);
                        AddTone(b, r, 0.6f, 1.6f, f * 1.005f, f * 1.005f, Wave.Sine, 0.08f, 0.01f, 0.9f);
                    }
                    for (int i = 0; i < 22; i++)
                    {
                        float f = NoteFrequency(91 + (i * 7) % 15);
                        AddTone(b, r, 0.6f + i * 0.07f, 0.18f, f, f, Wave.Sine, 0.1f, 0.001f, 0.07f);
                    }
                    break;
                }
                case SoundId.Gust:
                    b = new float[Samples(0.6f, r)];
                    AddNoise(b, r, rng, 0f, 0.55f, 0.8f, 0.03f, 0.3f, 1200f, 5000f, 300f);
                    AddTone(b, r, 0f, 0.4f, 300f, 900f, Wave.Sine, 0.12f, 0.02f, 0.2f);
                    break;
                case SoundId.SkyRocket:
                    b = new float[Samples(0.9f, r)];
                    AddNoise(b, r, rng, 0f, 0.85f, 0.6f, 0.08f, 0.4f, 600f, 4500f, 200f);
                    AddTone(b, r, 0.05f, 0.7f, 200f, 1100f, Wave.Triangle, 0.15f, 0.05f, 0.3f);
                    AddTone(b, r, 0.3f, 0.5f, NoteFrequency(88), NoteFrequency(95), Wave.Sine, 0.1f, 0.02f, 0.25f);
                    break;
                case SoundId.PortalPlace:
                {
                    b = new float[Samples(0.9f, r)];
                    int[] portalChord = { 72, 79, 83, 88 };
                    for (int i = 0; i < portalChord.Length; i++)
                    {
                        float f = NoteFrequency(portalChord[i]);
                        AddTone(b, r, i * 0.03f, 0.75f, f * 0.98f, f * 1.02f, Wave.Sine, 0.18f, 0.02f, 0.4f);
                    }
                    ApplyTremolo(b, r, 7f, 0.5f);
                    break;
                }
                case SoundId.Warp:
                    b = new float[Samples(0.5f, r)];
                    AddTone(b, r, 0f, 0.2f, 1400f, 200f, Wave.Sine, 0.35f, 0.005f, 0.05f);
                    AddTone(b, r, 0.18f, 0.25f, 220f, 1600f, Wave.Triangle, 0.3f, 0.005f, 0.1f);
                    AddNoise(b, r, rng, 0.15f, 0.12f, 0.2f, 0.01f, 0.06f, 5000f, 2000f, 600f);
                    break;
                case SoundId.MissileFire:
                    b = new float[Samples(0.6f, r)];
                    AddNoise(b, r, rng, 0f, 0.5f, 0.55f, 0.01f, 0.3f, 900f, 2500f, 120f);
                    AddTone(b, r, 0f, 0.35f, 140f, 260f, Wave.Saw, 0.2f, 0.01f, 0.2f);
                    break;
                case SoundId.MissileExplode:
                    b = new float[Samples(1.1f, r)];
                    AddNoise(b, r, rng, 0f, 0.9f, 1f, 0.001f, 0.5f, 3000f, 300f, 40f);
                    AddTone(b, r, 0f, 0.6f, 120f, 35f, Wave.Sine, 0.9f, 0.001f, 0.35f);
                    break;
                case SoundId.CosmicRay:
                {
                    b = new float[Samples(1.4f, r)];
                    AddTone(b, r, 0f, 1.3f, 110f, 220f, Wave.Saw, 0.22f, 0.05f, 0.4f);
                    AddTone(b, r, 0f, 1.3f, 440f, 880f, Wave.Sine, 0.18f, 0.05f, 0.4f);
                    int[] rayNotes = { 84, 91, 96 };
                    foreach (int note in rayNotes)
                    {
                        float f = NoteFrequency(note);
                        AddTone(b, r, 0.1f, 1.1f, f, f, Wave.Sine, 0.08f, 0.05f, 0.4f);
                    }
                    ApplyTremolo(b, r, 18f, 0.35f);
                    break;
                }
                case SoundId.UiMove:
                    b = new float[Samples(0.08f, r)];
                    AddTone(b, r, 0f, 0.06f, NoteFrequency(86), NoteFrequency(88), Wave.Triangle, 0.35f, 0.001f, 0.02f);
                    AddTone(b, r, 0f, 0.03f, NoteFrequency(98), NoteFrequency(98), Wave.Sine, 0.08f, 0.001f, 0.01f);
                    break;
                case SoundId.UiConfirm:
                case SoundId.UiTitleStart:
                case SoundId.UiCharacterDecide:
                    b = new float[Samples(0.3f, r)];
                    AddTone(b, r, 0f, 0.1f, NoteFrequency(79), NoteFrequency(79), Wave.Pulse25, 0.22f, 0.002f, 0.05f);
                    AddTone(b, r, 0.07f, 0.2f, NoteFrequency(86), NoteFrequency(86), Wave.Pulse25, 0.22f, 0.002f, 0.08f);
                    AddTone(b, r, 0.07f, 0.2f, NoteFrequency(98), NoteFrequency(98), Wave.Sine, 0.1f, 0.002f, 0.08f);
                    break;
                case SoundId.UiWhoosh:
                    // 音声ファイルがないときの仮の音: 上がる風。
                    b = new float[Samples(0.4f, r)];
                    AddNoise(b, r, rng, 0f, 0.36f, 0.25f, 0.13f, 0.04f, 900f, 7000f, 400f);
                    break;
                case SoundId.UiWhooshBack:
                    // 音声ファイルがないときの仮の音: 下がって消える風。
                    b = new float[Samples(0.45f, r)];
                    AddNoise(b, r, rng, 0f, 0.42f, 0.25f, 0.01f, 0.3f, 7000f, 900f, 300f);
                    break;
                case SoundId.UiPause:
                    b = new float[Samples(0.32f, r)];
                    AddTone(b, r, 0f, 0.1f, NoteFrequency(88), NoteFrequency(88), Wave.Triangle, 0.3f, 0.002f, 0.05f);
                    AddTone(b, r, 0.08f, 0.2f, NoteFrequency(76), NoteFrequency(76), Wave.Triangle, 0.3f, 0.002f, 0.08f);
                    AddTone(b, r, 0f, 0.15f, 160f, 90f, Wave.Sine, 0.35f, 0.001f, 0.05f);
                    break;
                case SoundId.HazardWarning:
                    // 地鳴り（低い正弦波を揺らす）と、速く 3 回鳴る警告音。
                    b = new float[Samples(1.1f, r)];
                    AddTone(b, r, 0f, 1.05f, 55f, 70f, Wave.Saw, 0.3f, 0.1f, 0.8f);
                    AddNoise(b, r, rng, 0f, 1f, 0.35f, 0.15f, 0.6f, 300f, 500f, 30f);
                    for (int i = 0; i < 3; i++)
                    {
                        AddTone(b, r, 0.1f + i * 0.22f, 0.14f, 880f, 880f, Wave.Square, 0.16f, 0.003f, 0.12f);
                    }
                    break;
                case SoundId.BlizzardWarning:
                    // 上下するサイレン（2 往復）と、だんだん強まる風。
                    b = new float[Samples(2.2f, r)];
                    for (int i = 0; i < 2; i++)
                    {
                        AddTone(b, r, i * 1f, 0.5f, 520f, 880f, Wave.Triangle, 0.22f, 0.02f, 0.6f);
                        AddTone(b, r, i * 1f + 0.5f, 0.5f, 880f, 520f, Wave.Triangle, 0.22f, 0.02f, 0.6f);
                    }
                    AddNoise(b, r, rng, 0f, 2.1f, 0.4f, 1.2f, 1.5f, 800f, 3500f, 250f);
                    break;
                case SoundId.Freeze:
                    b = new float[Samples(0.7f, r)];
                    AddNoise(b, r, rng, 0f, 0.08f, 0.7f, 0.001f, 0.03f, 9000f, 6000f, 2500f);
                    AddTone(b, r, 0f, 0.5f, NoteFrequency(96), NoteFrequency(103), Wave.Sine, 0.18f, 0.003f, 0.25f);
                    AddTone(b, r, 0.06f, 0.5f, NoteFrequency(100), NoteFrequency(108), Wave.Sine, 0.12f, 0.003f, 0.2f);
                    AddTone(b, r, 0f, 0.3f, 300f, 120f, Wave.Triangle, 0.25f, 0.002f, 0.1f);
                    break;
                case SoundId.Geyser:
                    b = new float[Samples(0.9f, r)];
                    AddNoise(b, r, rng, 0f, 0.85f, 0.85f, 0.01f, 0.45f, 2500f, 6000f, 350f);
                    AddTone(b, r, 0f, 0.4f, 120f, 60f, Wave.Sine, 0.4f, 0.005f, 0.2f);
                    break;
                case SoundId.Zap:
                    // 震える矩形波（50 Hz の揺れ）と、弾けるノイズ。
                    b = new float[Samples(0.55f, r)];
                    AddTone(b, r, 0f, 0.5f, 95f, 80f, Wave.Square, 0.2f, 0.005f, 0.3f);
                    AddNoise(b, r, rng, 0f, 0.5f, 0.6f, 0.002f, 0.3f, 7000f, 4000f, 1500f);
                    for (int i = 0; i < 5; i++)
                    {
                        AddNoise(b, r, rng, 0.03f + i * 0.09f, 0.03f, 0.5f, 0.001f, 0.02f, 9000f, 9000f, 2500f);
                    }
                    ApplyTremolo(b, r, 50f, 0.6f);
                    break;
                case SoundId.Thunder:
                    b = new float[Samples(1f, r)];
                    AddNoise(b, r, rng, 0f, 0.12f, 0.9f, 0.001f, 0.05f, 9000f, 5000f, 1200f);
                    AddTone(b, r, 0f, 0.15f, 1800f, 300f, Wave.Saw, 0.18f, 0.001f, 0.08f);
                    AddNoise(b, r, rng, 0.05f, 0.9f, 0.7f, 0.02f, 0.6f, 700f, 150f, 30f);
                    AddTone(b, r, 0.03f, 0.6f, 90f, 40f, Wave.Sine, 0.5f, 0.01f, 0.35f);
                    break;
                case SoundId.ShieldBlock:
                    b = new float[Samples(0.5f, r)];
                    AddTone(b, r, 0f, 0.45f, 1650f, 1600f, Wave.Sine, 0.3f, 0.001f, 0.2f);
                    AddTone(b, r, 0f, 0.4f, 2470f, 2450f, Wave.Sine, 0.16f, 0.001f, 0.15f);
                    AddNoise(b, r, rng, 0f, 0.05f, 0.6f, 0.001f, 0.02f, 8000f, 6000f, 2000f);
                    AddTone(b, r, 0f, 0.12f, 500f, 900f, Wave.Triangle, 0.2f, 0.002f, 0.05f);
                    break;
                case SoundId.Splash:
                    // 砕ける水（低めのノイズ）と、上がっていく泡の音。
                    b = new float[Samples(0.7f, r)];
                    AddNoise(b, r, rng, 0f, 0.5f, 0.85f, 0.002f, 0.35f, 1800f, 5000f, 400f);
                    AddTone(b, r, 0f, 0.15f, 220f, 90f, Wave.Sine, 0.35f, 0.002f, 0.1f);
                    for (int i = 0; i < 4; i++)
                    {
                        float start = 0.12f + i * 0.09f;
                        AddTone(b, r, start, 0.06f, 500f + i * 140f, 900f + i * 160f, Wave.Sine, 0.14f, 0.002f, 0.04f);
                    }
                    break;
                case SoundId.Drown:
                    // ごぼごぼ（下がっていく泡の音の連なり）。
                    b = new float[Samples(1.1f, r)];
                    for (int i = 0; i < 9; i++)
                    {
                        float start = i * 0.11f;
                        AddTone(b, r, start, 0.08f, 420f - i * 25f, 640f - i * 30f, Wave.Sine, 0.2f, 0.003f, 0.05f);
                    }
                    AddNoise(b, r, rng, 0f, 1f, 0.3f, 0.01f, 0.6f, 900f, 600f, 200f);
                    break;
                case SoundId.Grab:
                    // 低いうなりと、ぎゅっと握る音。
                    b = new float[Samples(0.6f, r)];
                    AddTone(b, r, 0f, 0.5f, 90f, 60f, Wave.Saw, 0.3f, 0.01f, 0.3f);
                    AddNoise(b, r, rng, 0.05f, 0.2f, 0.5f, 0.002f, 0.12f, 700f, 300f, 200f);
                    AddTone(b, r, 0.08f, 0.12f, 160f, 80f, Wave.Square, 0.25f, 0.002f, 0.08f);
                    break;
                case SoundId.Vortex:
                    // 下がっていくうねり（時空に吸い込まれる）。
                    b = new float[Samples(1.1f, r)];
                    for (int i = 0; i < 3; i++)
                    {
                        AddTone(b, r, i * 0.05f, 1f, 900f - i * 120f, 120f, Wave.Sine, 0.18f, 0.05f, 0.4f);
                    }
                    AddNoise(b, r, rng, 0f, 1f, 0.2f, 0.2f, 0.5f, 2500f, 400f, 300f);
                    break;
                case SoundId.Alarm:
                    // ピピッ（短い警報）。
                    b = new float[Samples(0.45f, r)];
                    for (int i = 0; i < 3; i++)
                    {
                        AddTone(b, r, i * 0.14f, 0.09f, 1600f, 1600f, Wave.Square, 0.22f, 0.002f, 0.02f);
                    }
                    break;
                case SoundId.Pitch:
                    // ポン（空気で打ち出す音）。
                    b = new float[Samples(0.35f, r)];
                    AddNoise(b, r, rng, 0f, 0.2f, 0.7f, 0.001f, 0.12f, 1200f, 400f, 300f);
                    AddTone(b, r, 0f, 0.15f, 260f, 120f, Wave.Sine, 0.45f, 0.001f, 0.1f);
                    break;
                case SoundId.Smoke:
                    // ボフッ（低く絞ったノイズが広がって消える）。
                    b = new float[Samples(0.6f, r)];
                    AddNoise(b, r, rng, 0f, 0.55f, 0.9f, 0.004f, 0.3f, 900f, 300f, 120f);
                    AddTone(b, r, 0f, 0.18f, 150f, 70f, Wave.Sine, 0.4f, 0.002f, 0.1f);
                    break;
                case SoundId.Snatch:
                    // ピュッ（上がっていく短い音と、細いノイズ）。
                    b = new float[Samples(0.16f, r)];
                    AddTone(b, r, 0f, 0.12f, 700f, 2400f, Wave.Triangle, 0.3f, 0.001f, 0.04f);
                    AddNoise(b, r, rng, 0f, 0.08f, 0.35f, 0.001f, 0.03f, 6000f, 9000f, 2000f);
                    break;
                case SoundId.Steal:
                    // キラン（高い 2 音）。
                    b = new float[Samples(0.45f, r)];
                    AddTone(b, r, 0f, 0.12f, NoteFrequency(91), NoteFrequency(91), Wave.Sine, 0.35f, 0.001f, 0.05f);
                    AddTone(b, r, 0.07f, 0.35f, NoteFrequency(98), NoteFrequency(98), Wave.Sine, 0.4f, 0.001f, 0.14f);
                    AddTone(b, r, 0.07f, 0.25f, NoteFrequency(110), NoteFrequency(110), Wave.Sine, 0.1f, 0.001f, 0.08f);
                    break;
                case SoundId.Heist:
                {
                    // コインがざらざらと流れ込み（高いコインの音を不規則に重ねる）、最後に高い音で締める。
                    b = new float[Samples(1.2f, r)];
                    for (int i = 0; i < 14; i++)
                    {
                        float start = i * 0.05f + (float)rng.NextDouble() * 0.03f;
                        float f = NoteFrequency(88 + rng.Next(0, 3) * 4);
                        AddTone(b, r, start, 0.12f, f, f, Wave.Square, 0.1f, 0.001f, 0.04f);
                        AddTone(b, r, start, 0.18f, f * 1.5f, f * 1.5f, Wave.Sine, 0.12f, 0.001f, 0.06f);
                    }
                    float top = NoteFrequency(100);
                    AddTone(b, r, 0.72f, 0.45f, top, top, Wave.Sine, 0.4f, 0.002f, 0.2f);
                    AddTone(b, r, 0.72f, 0.3f, top * 2f, top * 2f, Wave.Sine, 0.1f, 0.002f, 0.12f);
                    break;
                }
                case SoundId.Cannon:
                    // ドン（低い正弦波の落ち込みと、短い爆風のノイズ）。
                    b = new float[Samples(0.6f, r)];
                    AddTone(b, r, 0f, 0.35f, 140f, 45f, Wave.Sine, 0.7f, 0.001f, 0.25f);
                    AddNoise(b, r, rng, 0f, 0.4f, 0.8f, 0.001f, 0.2f, 1800f, 300f, 150f);
                    break;
                case SoundId.MineSet:
                    // カチッ（高い 2 つの短い音）。
                    b = new float[Samples(0.18f, r)];
                    AddTone(b, r, 0f, 0.03f, 2600f, 2400f, Wave.Square, 0.25f, 0.0005f, 0.01f);
                    AddTone(b, r, 0.05f, 0.04f, 1800f, 1700f, Wave.Square, 0.2f, 0.0005f, 0.015f);
                    AddNoise(b, r, rng, 0f, 0.05f, 0.25f, 0.0005f, 0.02f, 5000f, 7000f, 2500f);
                    break;
                case SoundId.Helicopter:
                {
                    // バタバタバタ…（羽が空気を打つ低い「ドッ」と、羽の風切りの「バッ」。前のローターの拍の間に、後ろのローターの弱い拍。
                    // 近づいて、真上で大きくなり、遠ざかると拍が遅くなる）。その下に、タービンの細い唸りと吹き下ろす風。
                    const float length = 2.1f;
                    b = new float[Samples(length, r)];
                    float at = 0f;
                    for (int beat = 0; at < length - 0.12f; beat++)
                    {
                        float near = Mathf.Sin(Mathf.Clamp01(at / length) * Mathf.PI);
                        float level = (0.25f + 0.75f * near) * (beat % 2 == 0 ? 1f : 0.62f);
                        AddTone(b, r, at, 0.1f, beat % 2 == 0 ? 118f : 138f, 44f, Wave.Sine, 0.62f * level, 0.004f, 0.038f);
                        AddNoise(b, r, rng, at, 0.075f, 0.5f * level, 0.003f, 0.022f, 1500f, 420f, 130f);
                        AddNoise(b, r, rng, at + 0.004f, 0.03f, 0.16f * level, 0.001f, 0.009f, 4200f, 2200f, 1400f);
                        at += Mathf.Lerp(0.046f, 0.054f, at / length);
                    }
                    AddTone(b, r, 0f, length, 1180f, 1060f, Wave.Sine, 0.028f, 0.7f, 0.7f);
                    AddTone(b, r, 0f, length, 590f, 530f, Wave.Triangle, 0.03f, 0.7f, 0.7f);
                    AddNoise(b, r, rng, 0f, length, 0.13f, 0.8f, 0.6f, 900f, 600f, 200f);
                    break;
                }
                case SoundId.Denied:
                    // ブブッ（低い矩形波を 2 回）。
                    b = new float[Samples(0.4f, r)];
                    AddTone(b, r, 0f, 0.12f, 180f, 170f, Wave.Square, 0.3f, 0.002f, 0.03f);
                    AddTone(b, r, 0.17f, 0.15f, 150f, 140f, Wave.Square, 0.3f, 0.002f, 0.04f);
                    break;
                case SoundId.HotAreaNotice:
                    // G5・C6・E6・G6 を跳ねるように駆け上がり（矩形波と三角波）、最後に C7 のきらめきを伸ばす。
                    b = new float[Samples(1.0f, r)];
                    int[] hop = { 79, 84, 88, 91 };
                    for (int i = 0; i < hop.Length; i++)
                    {
                        float f = NoteFrequency(hop[i]);
                        float start = i * 0.075f;
                        AddTone(b, r, start, 0.14f, f * 0.98f, f, Wave.Pulse25, 0.2f, 0.002f, 0.07f);
                        AddTone(b, r, start, 0.16f, f, f, Wave.Triangle, 0.28f, 0.002f, 0.09f);
                    }
                    for (int i = 0; i < 3; i++)
                    {
                        float f = NoteFrequency(96 + i * 4);
                        AddTone(b, r, 0.3f + i * 0.06f, 0.5f, f, f, Wave.Sine, 0.14f, 0.002f, 0.32f);
                    }
                    break;
                case SoundId.WantedSiren:
                    // 低めのサイレン: 330 Hz と 247 Hz を 0.3 秒ずつ 2 回往復する（のこぎり波を少しこもらせる）。
                    b = new float[Samples(1.35f, r)];
                    for (int i = 0; i < 4; i++)
                    {
                        bool high = i % 2 == 0;
                        float from = high ? 247f : 330f;
                        float to = high ? 330f : 247f;
                        AddTone(b, r, i * 0.3f, 0.34f, from, to, Wave.Saw, 0.22f, 0.02f, 0.06f);
                        AddTone(b, r, i * 0.3f, 0.34f, from * 0.5f, to * 0.5f, Wave.Triangle, 0.3f, 0.02f, 0.06f);
                    }
                    break;
                case SoundId.ItemPickup:
                    // 拾った: 明るい 2 音（ソ → 上のド）と、きらきらした高い音。
                    b = new float[Samples(0.45f, r)];
                    AddTone(b, r, 0f, 0.12f, NoteFrequency(79), NoteFrequency(79), Wave.Pulse25, 0.22f, 0.002f, 0.06f);
                    AddTone(b, r, 0.08f, 0.22f, NoteFrequency(84), NoteFrequency(84), Wave.Pulse25, 0.24f, 0.002f, 0.14f);
                    AddTone(b, r, 0.08f, 0.3f, NoteFrequency(96), NoteFrequency(96), Wave.Sine, 0.12f, 0.002f, 0.24f);
                    break;
                case SoundId.ItemUse:
                    // 使った: 上がる光の音（三角波のスイープ）。
                    b = new float[Samples(0.3f, r)];
                    AddTone(b, r, 0f, 0.22f, 440f, 1320f, Wave.Triangle, 0.3f, 0.003f, 0.12f);
                    AddTone(b, r, 0f, 0.18f, 880f, 2200f, Wave.Sine, 0.12f, 0.003f, 0.1f);
                    break;
                case SoundId.ItemDiscard:
                    // 捨てた: 下がる短い音。
                    b = new float[Samples(0.25f, r)];
                    AddTone(b, r, 0f, 0.2f, 660f, 220f, Wave.Triangle, 0.28f, 0.003f, 0.1f);
                    break;
                case SoundId.ItemSlash:
                    // 刀の振り: 短い風切り（高いノイズの代わりに、速く下がるのこぎり波）。
                    b = new float[Samples(0.16f, r)];
                    AddTone(b, r, 0f, 0.12f, 2600f, 900f, Wave.Saw, 0.12f, 0.002f, 0.08f);
                    AddTone(b, r, 0f, 0.1f, 1300f, 500f, Wave.Triangle, 0.16f, 0.002f, 0.06f);
                    break;
                case SoundId.FloodRoar:
                    // 流れ込む瞬間のどっという音、4 秒続く濁流のごう音（低めの帯のノイズ）、低いうなり、ときどき砕ける白波の音。
                    b = new float[Samples(4.6f, r)];
                    AddNoise(b, r, rng, 0f, 0.5f, 0.9f, 0.01f, 0.35f, 2200f, 900f, 120f);
                    AddNoise(b, r, rng, 0.05f, 4.4f, 0.75f, 0.25f, 1.1f, 1100f, 1500f, 70f);
                    AddTone(b, r, 0f, 4.4f, 52f, 44f, Wave.Sine, 0.32f, 0.2f, 1.2f);
                    for (int i = 0; i < 7; i++)
                    {
                        AddNoise(b, r, rng, 0.4f + i * 0.55f, 0.25f, 0.22f, 0.02f, 0.18f, 4800f, 2600f, 900f);
                    }
                    ApplyTremolo(b, r, 7f, 0.18f);
                    break;
                case SoundId.AnimalNotice:
                    b = new float[Samples(1.25f, r)];
                    // 木の打音 2 つ（乾いた高いノイズと、木の胴の短い響き）。
                    for (int k = 0; k < 2; k++)
                    {
                        float at = k * 0.13f;
                        AddNoise(b, r, rng, at, 0.025f, 0.42f, 0.0005f, 0.01f, 6500f, 2500f, 1500f);
                        AddTone(b, r, at, 0.12f, k == 0 ? 980f : 1180f, k == 0 ? 940f : 1130f, Wave.Triangle, 0.3f, 0.001f, 0.05f);
                    }
                    // 笛の動機（三角波に少し正弦波を重ねて柔らかく）。
                    int[] motif = { 86, 88, 93 };
                    for (int k = 0; k < motif.Length; k++)
                    {
                        float at = 0.3f + k * 0.13f;
                        float f = NoteFrequency(motif[k]);
                        float length = k == motif.Length - 1 ? 0.5f : 0.14f;
                        AddTone(b, r, at, length, f, f, Wave.Triangle, 0.2f, 0.01f, k == motif.Length - 1 ? 0.3f : 0.06f);
                        AddTone(b, r, at, length, f * 2f, f * 2f, Wave.Sine, 0.05f, 0.01f, 0.05f);
                    }
                    // 鳥のさえずり（短く速く上がる 3 声）。
                    for (int k = 0; k < 3; k++)
                    {
                        float at = 0.78f + k * 0.075f;
                        AddTone(b, r, at, 0.05f, 2700f + k * 180f, 3900f + k * 220f, Wave.Sine, 0.13f, 0.003f, 0.025f);
                    }
                    break;
                case SoundId.DummyHit:
                    // 硬い木の柱を打つ: ごく短い打音（中くらいのノイズ）と、詰まった木の低い響き（約 260 Hz と 2.6 倍の倍音。すぐ減る）。
                    b = new float[Samples(0.3f, r)];
                    AddNoise(b, r, rng, 0f, 0.025f, 0.55f, 0.0005f, 0.01f, 4200f, 1600f, 500f);
                    AddTone(b, r, 0f, 0.22f, 270f, 240f, Wave.Sine, 0.42f, 0.001f, 0.06f);
                    AddTone(b, r, 0f, 0.12f, 690f, 650f, Wave.Triangle, 0.12f, 0.001f, 0.03f);
                    break;
                case SoundId.DummyBreak:
                    // 木が裂ける: 鋭い割れ（高いノイズの強い立ち上がり）、繊維がちぎれるパチパチ（短いノイズを不規則に）、幹が倒れる低い音。
                    b = new float[Samples(0.9f, r)];
                    AddNoise(b, r, rng, 0f, 0.12f, 0.9f, 0.0005f, 0.04f, 9000f, 2500f, 900f);
                    AddTone(b, r, 0f, 0.3f, 180f, 70f, Wave.Triangle, 0.45f, 0.002f, 0.12f);
                    for (int i = 0; i < 9; i++)
                    {
                        float at = 0.03f + i * 0.035f + (float)rng.NextDouble() * 0.02f;
                        AddNoise(b, r, rng, at, 0.02f, 0.35f * (1f - i / 10f), 0.0005f, 0.008f, 7000f, 3500f, 1500f);
                    }
                    AddTone(b, r, 0.12f, 0.5f, 95f, 60f, Wave.Sine, 0.3f, 0.01f, 0.25f);
                    break;
                case SoundId.DummyRepair:
                    // 木を組み直す「コトン」と、明るい木琴の 3 音（D6・A6・D7。三角波を短く）。
                    b = new float[Samples(0.8f, r)];
                    AddNoise(b, r, rng, 0f, 0.02f, 0.4f, 0.0005f, 0.008f, 4000f, 1800f, 600f);
                    AddTone(b, r, 0f, 0.18f, 330f, 300f, Wave.Sine, 0.3f, 0.001f, 0.05f);
                    int[] mallet = { 86, 93, 98 };
                    for (int i = 0; i < mallet.Length; i++)
                    {
                        float f = NoteFrequency(mallet[i]);
                        AddTone(b, r, 0.1f + i * 0.09f, 0.35f, f, f, Wave.Triangle, 0.22f, 0.001f, 0.1f);
                        AddTone(b, r, 0.1f + i * 0.09f, 0.2f, f * 3.9f, f * 3.9f, Wave.Sine, 0.04f, 0.001f, 0.03f);
                    }
                    break;
                case SoundId.KoiSplash:
                    // 水面を割る: 低い水音（下がる正弦）と、細かいしぶき（広い帯のノイズがゆっくり減る）、泡の小さな音（短く上がる正弦）。
                    b = new float[Samples(0.8f, r)];
                    AddTone(b, r, 0f, 0.18f, 260f, 110f, Wave.Sine, 0.4f, 0.002f, 0.06f);
                    AddNoise(b, r, rng, 0f, 0.5f, 0.55f, 0.004f, 0.18f, 6000f, 1200f, 300f);
                    for (int i = 0; i < 6; i++)
                    {
                        float at = 0.08f + i * 0.06f + (float)rng.NextDouble() * 0.03f;
                        float f = 700f + (float)rng.NextDouble() * 900f;
                        AddTone(b, r, at, 0.05f, f, f * 1.6f, Wave.Sine, 0.08f, 0.002f, 0.02f);
                    }
                    break;
                case SoundId.BambooClack:
                    // 竹が石を打つ: ごく短い乾いた打音（高いノイズ）と、中が空の竹の響き（約 820 Hz と、少しずれた倍音）。0.22 秒後に
                    // 小さなこだま（庭の塀に返る）。
                    b = new float[Samples(0.9f, r)];
                    for (int echo = 0; echo < 2; echo++)
                    {
                        float at = echo * 0.22f;
                        float level = echo == 0 ? 1f : 0.28f;
                        AddNoise(b, r, rng, at, 0.03f, 0.5f * level, 0.0005f, 0.012f, 7000f, 3000f, 1800f);
                        AddTone(b, r, at, 0.45f, 840f, 800f, Wave.Sine, 0.34f * level, 0.001f, 0.16f);
                        AddTone(b, r, at, 0.3f, 1720f, 1660f, Wave.Sine, 0.12f * level, 0.001f, 0.08f);
                        AddTone(b, r, at, 0.2f, 2950f, 2900f, Wave.Triangle, 0.04f * level, 0.0005f, 0.04f);
                    }
                    break;
                case SoundId.WispChime:
                    // 澄んだ鈴: E6・G#6・B6・E7 を上へ（正弦波に、鈴の響きの 2.76 倍の倍音と、3Hz ずらした音を重ねて揺らぎ）。
                    // そのあと高いきらめき（ペンタトニックの短い音を不規則に）と、0.24 秒遅れの小さなこだま、空気の「さらっ」。
                    b = new float[Samples(1.6f, r)];
                    int[] chime = { 88, 92, 95, 100 };
                    for (int echo = 0; echo < 2; echo++)
                    {
                        float delay = echo * 0.24f;
                        float level = echo == 0 ? 1f : 0.3f;
                        for (int i = 0; i < chime.Length; i++)
                        {
                            float f = NoteFrequency(chime[i]);
                            float start = delay + i * 0.065f;
                            AddTone(b, r, start, 0.95f, f, f, Wave.Sine, 0.2f * level, 0.003f, 0.55f);
                            AddTone(b, r, start, 0.95f, f + 3f, f + 3f, Wave.Sine, 0.12f * level, 0.003f, 0.5f);
                            AddTone(b, r, start, 0.35f, f * 2.76f, f * 2.76f, Wave.Sine, 0.05f * level, 0.001f, 0.12f);
                        }
                    }
                    int[] twinkle = { 100, 103, 105, 107, 110, 112 };
                    for (int i = 0; i < 14; i++)
                    {
                        float f = NoteFrequency(twinkle[rng.Next(twinkle.Length)]);
                        float start = 0.22f + (float)rng.NextDouble() * 0.9f;
                        AddTone(b, r, start, 0.18f, f, f, Wave.Sine, 0.035f + 0.03f * (float)rng.NextDouble(), 0.001f, 0.08f);
                    }
                    AddNoise(b, r, rng, 0f, 0.6f, 0.05f, 0.04f, 0.3f, 12000f, 9000f, 5000f);
                    break;
                case SoundId.LeadChange:
                    b = new float[Samples(0.75f, r)];
                    // 下から上がる小さな風（ノイズの帯が上がる）。
                    AddNoise(b, r, rng, 0f, 0.28f, 0.18f, 0.12f, 0.08f, 1200f, 6500f, 600f);
                    int[] leadNotes = { 84, 88, 91, 96 }; // C6 E6 G6 C7
                    for (int i = 0; i < leadNotes.Length; i++)
                    {
                        float f = NoteFrequency(leadNotes[i]);
                        float at = 0.04f + i * 0.055f;
                        bool last = i == leadNotes.Length - 1;
                        AddTone(b, r, at, last ? 0.6f : 0.16f, f, f, Wave.Triangle, last ? 0.32f : 0.26f, 0.002f, last ? 0.22f : 0.06f);
                        AddTone(b, r, at, last ? 0.5f : 0.12f, f * 2f, f * 2f, Wave.Sine, 0.07f, 0.002f, last ? 0.14f : 0.04f);
                    }
                    break;
                case SoundId.Ping:
                    b = new float[Samples(0.42f, r)];
                    // E6 → B6 の 2 音（矩形波の芯に正弦波の 2 倍の倍音を少し）。
                    AddTone(b, r, 0f, 0.09f, NoteFrequency(88), NoteFrequency(88), Wave.Pulse25, 0.16f, 0.002f, 0.04f);
                    AddTone(b, r, 0f, 0.09f, NoteFrequency(100), NoteFrequency(100), Wave.Sine, 0.06f, 0.002f, 0.04f);
                    AddTone(b, r, 0.085f, 0.3f, NoteFrequency(95), NoteFrequency(95), Wave.Pulse25, 0.16f, 0.002f, 0.16f);
                    AddTone(b, r, 0.085f, 0.3f, NoteFrequency(107), NoteFrequency(107), Wave.Sine, 0.06f, 0.002f, 0.14f);
                    break;
                case SoundId.EmotePop:
                    b = new float[Samples(0.3f, r)];
                    // 下から上がる丸い正弦波（420 → 880 Hz）と、ごく短い打音。
                    AddTone(b, r, 0f, 0.16f, 420f, 880f, Wave.Sine, 0.42f, 0.002f, 0.08f);
                    AddTone(b, r, 0f, 0.12f, 840f, 1760f, Wave.Sine, 0.08f, 0.002f, 0.05f);
                    AddNoise(b, r, rng, 0f, 0.02f, 0.16f, 0.0005f, 0.01f, 4200f, 2200f, 1200f);
                    break;
                case SoundId.ChatBlip:
                    b = new float[Samples(0.26f, r)];
                    // A5 → D6 の短い 2 音（三角波）。
                    AddTone(b, r, 0f, 0.07f, NoteFrequency(81), NoteFrequency(81), Wave.Triangle, 0.26f, 0.002f, 0.03f);
                    AddTone(b, r, 0.065f, 0.16f, NoteFrequency(86), NoteFrequency(86), Wave.Triangle, 0.26f, 0.002f, 0.08f);
                    break;
                case SoundId.AchievementUnlock:
                {
                    b = new float[Samples(1.1f, r)];
                    int[] unlockChime = { 79, 86, 91 }; // G5 D6 G6
                    for (int i = 0; i < unlockChime.Length; i++)
                    {
                        float f = NoteFrequency(unlockChime[i]);
                        float at = i * 0.07f;
                        bool last = i == unlockChime.Length - 1;
                        AddTone(b, r, at, last ? 0.95f : 0.3f, f, f, Wave.Triangle, last ? 0.3f : 0.24f, 0.002f, last ? 0.4f : 0.1f);
                        // 鐘らしさ: 整数倍から少しずれた倍音を、早く減衰させる。
                        AddTone(b, r, at, last ? 0.7f : 0.22f, f * 2.76f, f * 2.76f, Wave.Sine, 0.06f, 0.001f, last ? 0.18f : 0.06f);
                    }
                    // きらめく高い音の粒（決まった乱数で同じ並び）。
                    for (int i = 0; i < 7; i++)
                    {
                        float f = 3800f + (float)rng.NextDouble() * 2600f;
                        float start = 0.16f + i * 0.07f + (float)rng.NextDouble() * 0.03f;
                        AddTone(b, r, start, 0.12f, f, f, Wave.Sine, 0.03f + 0.02f * (float)rng.NextDouble(), 0.001f, 0.05f);
                    }
                    break;
                }
                case SoundId.SpeedWind:
                    // 継ぎ目なく繰り返すので、終わりを消していく Finish を通さない。
                    return WindLoop(rng, r);
                // SoundBank の録音がない（音声ファイルを取り込めていない）ときの代わり。
                case SoundId.UiCascade:
                    return Synthesize(SoundId.UiWhoosh);
                case SoundId.UiCascadeBack:
                    return Synthesize(SoundId.UiWhooshBack);
                case SoundId.UiRefused:
                    return Synthesize(SoundId.Denied);
                case SoundId.UiGateClose:
                case SoundId.ResultSlam:
                    return Synthesize(SoundId.HeavyHit);
                case SoundId.UiGateOpen:
                    return Synthesize(SoundId.UiWhoosh);
                case SoundId.ResultRow:
                    return Synthesize(SoundId.Swing);
                case SoundId.CallMarks:
                case SoundId.CallReady:
                    return Synthesize(SoundId.CountdownTick);
                case SoundId.CallRise:
                case SoundId.Launch:
                    return Synthesize(SoundId.UiWhoosh);
                case SoundId.CoinBig:
                    return Synthesize(SoundId.CoinPickup);
                case SoundId.ResultStamp:
                    return Synthesize(SoundId.UiConfirm);
                case SoundId.PraiseGood:
                case SoundId.PraiseGreat:
                    return Synthesize(SoundId.CoinPickup);
                case SoundId.PraiseExcellent:
                case SoundId.PraiseWonderful:
                case SoundId.PraiseLegendary:
                    return Synthesize(SoundId.AchievementUnlock);
                case SoundId.ComboStep:
                case SoundId.Respawn:
                case SoundId.Appear:
                case SoundId.MissionClear:
                    return Synthesize(SoundId.SkillReady);
                case SoundId.MissionFail:
                    return Synthesize(SoundId.Denied);
                case SoundId.CallGo:
                    return Synthesize(SoundId.SuperStart);
                default:
                    throw new ArgumentOutOfRangeException(nameof(id), id, "合成の仕方がない効果音");
            }
            Finish(b, 0.9f);
            return b;
        }

        /// <summary>速さの風のループの長さ（秒）。</summary>
        public const float WindLoopSeconds = 2f;

        // 速さの風（SoundId.SpeedWind）: 3 つの帯のノイズを、ループの長さで割り切れる周期の強弱で揺らし、終わりの続きを頭に重ねて
        // （等しい力のクロスフェード）継ぎ目をなくす。
        private static float[] WindLoop(System.Random rng, int rate)
        {
            int length = Samples(WindLoopSeconds, rate);
            int fade = Samples(0.3f, rate);
            var raw = new float[length + fade];
            float low = 0f, lowHigh = 0f, mid = 0f, midHigh = 0f, top = 0f, topHigh = 0f;
            float lowA = OnePole(260f, rate), lowB = OnePole(70f, rate);
            float midB = OnePole(320f, rate);
            float topB = OnePole(1600f, rate);
            for (int i = 0; i < raw.Length; i++)
            {
                float t = (float)i / rate;
                // 強弱（周期はループの長さの 1/1・1/3・1/4。ループの頭と終わりでつながる）。
                float gust = 0.72f + 0.18f * Mathf.Sin(2f * Mathf.PI * t / WindLoopSeconds) + 0.1f * Mathf.Sin(2f * Mathf.PI * 3f * t / WindLoopSeconds + 1.1f);
                float whistle = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 4f * t / WindLoopSeconds + 0.4f);
                float midCut = 900f + 350f * Mathf.Sin(2f * Mathf.PI * 2f * t / WindLoopSeconds + 2.2f);
                float topCut = 3800f + 900f * Mathf.Sin(2f * Mathf.PI * 3f * t / WindLoopSeconds);
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (x - low) * lowA;
                lowHigh += (low - lowHigh) * lowB;
                mid += (x - mid) * OnePole(midCut, rate);
                midHigh += (mid - midHigh) * midB;
                top += (x - top) * OnePole(topCut, rate);
                topHigh += (top - topHigh) * topB;
                raw[i] = (low - lowHigh) * 0.9f * gust + (mid - midHigh) * 0.75f * gust + (top - topHigh) * 0.32f * whistle * gust;
            }
            var b = new float[length];
            for (int i = 0; i < length; i++)
            {
                b[i] = raw[i];
            }
            for (int i = 0; i < fade; i++)
            {
                float k = (float)i / fade;
                b[i] = raw[i] * Mathf.Sin(k * Mathf.PI * 0.5f) + raw[length + i] * Mathf.Cos(k * Mathf.PI * 0.5f);
            }
            Normalize(b, 0.9f);
            return b;
        }

        /// <summary>
        /// BGM の波形（BgmSampleRate、モノラル、-1〜1。繰り返して鳴らす）。140 拍/分、8 小節のチップチューン風:
        /// ベース（三角波）、和音のアルペジオ（細い矩形波）、後半のメロディ（矩形波）、ドラム（キック、スネア、ハイハット）。
        /// </summary>
        public static float[] SynthesizeBgm()
        {
            const int r = BgmSampleRate;
            float step = 60f / BgmTempo / 4f; // 16 分音符
            int steps = BgmBars * 16;
            var b = new float[Samples(step * steps, r)];
            var rng = new System.Random(7);

            // コード（ルートの MIDI 番号と、短調・長調）: Am F C G | Am F G E。
            int[] roots = { 57, 53, 60, 55, 57, 53, 55, 52 };
            bool[] minor = { true, false, false, false, true, false, false, false };
            // 後半 4 小節のメロディ（4 分音符。0 は休み）。
            int[] melody =
            {
                76, 72, 69, 72,
                77, 76, 72, 69,
                79, 76, 72, 74,
                71, 74, 76, 0,
            };

            for (int s = 0; s < steps; s++)
            {
                int bar = s / 16;
                int inBar = s % 16;
                float t = s * step;
                int root = roots[bar];
                int third = root + (minor[bar] ? 3 : 4);
                int fifth = root + 7;

                // ベース: 8 分音符でルート（裏はオクターブ上）。
                if (inBar % 2 == 0)
                {
                    int note = root - 24 + (inBar % 4 == 2 ? 12 : 0);
                    AddTone(b, r, t, step * 2f, NoteFrequency(note), NoteFrequency(note), Wave.Triangle, 0.32f, 0.003f, 0.12f);
                }

                // アルペジオ: 16 分音符で和音の音を上がっていく。
                int[] arp = { root + 12, third + 12, fifth + 12, root + 24 };
                int arpNote = arp[inBar % 4];
                AddTone(b, r, t, step, NoteFrequency(arpNote), NoteFrequency(arpNote), Wave.Pulse25, 0.07f, 0.002f, 0.05f);

                // メロディ（後半）。
                if (bar >= 4 && inBar % 4 == 0)
                {
                    int note = melody[(bar - 4) * 4 + inBar / 4];
                    if (note > 0)
                    {
                        AddTone(b, r, t, step * 4f, NoteFrequency(note), NoteFrequency(note), Wave.Square, 0.1f, 0.005f, 0.25f);
                    }
                }

                // ドラム。
                bool kick = inBar == 0 || inBar == 8 || (bar % 2 == 1 && inBar == 10);
                if (kick)
                {
                    AddTone(b, r, t, 0.16f, 150f, 45f, Wave.Sine, 0.7f, 0.001f, 0.06f);
                }
                if (inBar == 4 || inBar == 12)
                {
                    AddNoise(b, r, rng, t, 0.14f, 0.3f, 0.001f, 0.04f, 6000f, 6000f, 900f);
                    AddTone(b, r, t, 0.08f, 200f, 170f, Wave.Triangle, 0.2f, 0.001f, 0.03f);
                }
                if (inBar % 2 == 0)
                {
                    float open = inBar == 14 ? 0.05f : 0.012f;
                    AddNoise(b, r, rng, t, 0.08f, 0.09f, 0.001f, open, 11000f, 11000f, 7000f);
                }
            }
            Finish(b, 0.8f);
            return b;
        }

        /// <summary>
        /// 緊張感のある BGM の波形（BgmSampleRate、モノラル、繰り返して鳴らす）。168 拍/分、8 小節。短調（Dm B♭ Gm A）で、
        /// 16 分音符で刻むベース（のこぎり波）、裏拍の和音、上がっていくアルペジオ、4 つ打ちのキック、16 分のハイハット、
        /// 4 小節ごとのうなり（警報の名残）。
        /// </summary>
        public static float[] SynthesizeTenseBgm()
        {
            const int r = BgmSampleRate;
            float step = 60f / TenseBgmTempo / 4f; // 16 分音符
            int steps = BgmBars * 16;
            var b = new float[Samples(step * steps, r)];
            var rng = new System.Random(11);

            int[] roots = { 50, 46, 43, 45, 50, 46, 43, 45 }; // D B♭ G A（2 回）
            bool[] minor = { true, false, true, false, true, false, true, false };

            for (int s = 0; s < steps; s++)
            {
                int bar = s / 16;
                int inBar = s % 16;
                float t = s * step;
                int root = roots[bar];
                int third = root + (minor[bar] ? 3 : 4);
                int fifth = root + 7;

                // ベース: 16 分音符で刻む（拍の頭はオクターブ下を強く）。
                int bassNote = root - 12 - (inBar % 4 == 0 ? 12 : 0);
                AddTone(b, r, t, step, NoteFrequency(bassNote), NoteFrequency(bassNote), Wave.Saw, inBar % 4 == 0 ? 0.26f : 0.16f, 0.002f, 0.06f);

                // 裏拍の和音（短く切る）。
                if (inBar % 4 == 2)
                {
                    foreach (int note in new[] { root + 12, third + 12, fifth + 12 })
                    {
                        AddTone(b, r, t, step * 1.5f, NoteFrequency(note), NoteFrequency(note), Wave.Pulse25, 0.06f, 0.002f, 0.05f);
                    }
                }

                // 上がっていくアルペジオ（後半 4 小節は 1 オクターブ上）。
                int[] arp = { root + 24, third + 24, fifth + 24, root + 36 };
                int arpNote = arp[inBar % 4] + (bar >= 4 ? 12 : 0);
                AddTone(b, r, t, step * 0.8f, NoteFrequency(arpNote), NoteFrequency(arpNote), Wave.Square, 0.045f, 0.002f, 0.04f);

                // ドラム: 4 つ打ちのキック、2・4 拍のスネア、16 分のハイハット（裏を強く）。
                if (inBar % 4 == 0)
                {
                    AddTone(b, r, t, 0.14f, 160f, 45f, Wave.Sine, 0.75f, 0.001f, 0.05f);
                }
                if (inBar == 4 || inBar == 12)
                {
                    AddNoise(b, r, rng, t, 0.12f, 0.32f, 0.001f, 0.035f, 7000f, 7000f, 1200f);
                }
                AddNoise(b, r, rng, t, 0.05f, inBar % 2 == 1 ? 0.1f : 0.05f, 0.001f, 0.01f, 11000f, 11000f, 7500f);

                // 4 小節ごとに、下から上がるうなり。
                if (inBar == 0 && bar % 4 == 0)
                {
                    AddTone(b, r, t, step * 16f, NoteFrequency(root), NoteFrequency(root + 12), Wave.Saw, 0.06f, 0.2f, 1.5f);
                }
            }
            Finish(b, 0.8f);
            return b;
        }

        /// <summary>MIDI のノート番号の周波数（69 = A4 = 440Hz）。</summary>
        public static float NoteFrequency(int note)
        {
            return 440f * Mathf.Pow(2f, (note - 69) / 12f);
        }

        private static int Samples(float seconds, int rate)
        {
            return Mathf.Max(1, Mathf.CeilToInt(seconds * rate));
        }

        private static AudioClip ToClip(string name, float[] samples, int rate)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        // 周波数を f0 から f1 へ指数的に変えながら鳴らす。音量は attack 秒で立ち上がり、時定数 decay 秒で減っていく。
        private static void AddTone(float[] b, int rate, float start, float duration, float f0, float f1, Wave wave, float amp,
            float attack, float decay)
        {
            int from = Mathf.Max(0, (int)(start * rate));
            int to = Mathf.Min(b.Length, from + Samples(duration, rate));
            double phase = 0;
            for (int i = from; i < to; i++)
            {
                float t = (float)(i - from) / rate;
                float k = duration > 0f ? t / duration : 0f;
                float f = f0 * Mathf.Pow(f1 / f0, k);
                phase += f / rate;
                float p = (float)(phase - Math.Floor(phase));
                b[i] += WaveValue(wave, p) * amp * Envelope(t, attack, decay);
            }
        }

        // ノイズを鳴らす。ローパスのカットオフは lowpass0 から lowpass1 へ変わる。highpass より低い音を削る。
        private static void AddNoise(float[] b, int rate, System.Random rng, float start, float duration, float amp,
            float attack, float decay, float lowpass0, float lowpass1, float highpass)
        {
            int from = Mathf.Max(0, (int)(start * rate));
            int to = Mathf.Min(b.Length, from + Samples(duration, rate));
            float low = 0f;
            float lowForHigh = 0f;
            float highCoefficient = OnePole(highpass, rate);
            for (int i = from; i < to; i++)
            {
                float t = (float)(i - from) / rate;
                float k = duration > 0f ? t / duration : 0f;
                float cutoff = Mathf.Lerp(lowpass0, lowpass1, k);
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (x - low) * OnePole(cutoff, rate);
                lowForHigh += (low - lowForHigh) * highCoefficient;
                b[i] += (low - lowForHigh) * amp * Envelope(t, attack, decay);
            }
        }

        private static void ApplyTremolo(float[] b, int rate, float hz, float depth)
        {
            for (int i = 0; i < b.Length; i++)
            {
                float t = (float)i / rate;
                b[i] *= 1f - depth * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * hz * t));
            }
        }

        // 1 次のローパスの係数（カットオフ周波数から）。
        private static float OnePole(float cutoff, int rate)
        {
            return 1f - Mathf.Exp(-2f * Mathf.PI * Mathf.Clamp(cutoff, 10f, rate * 0.45f) / rate);
        }

        private static float Envelope(float t, float attack, float decay)
        {
            if (t < attack)
            {
                return attack > 0f ? t / attack : 1f;
            }
            return decay > 0f ? Mathf.Exp(-(t - attack) / decay) : 0f;
        }

        private static float WaveValue(Wave wave, float p)
        {
            switch (wave)
            {
                case Wave.Sine: return Mathf.Sin(2f * Mathf.PI * p);
                case Wave.Square: return p < 0.5f ? 0.8f : -0.8f;
                case Wave.Pulse25: return p < 0.25f ? 0.8f : -0.8f;
                case Wave.Triangle: return p < 0.5f ? 4f * p - 1f : 3f - 4f * p;
                default: return 2f * p - 1f;
            }
        }

        // 大きさを peak にそろえ、やわらかく丸める（音割れを防ぐ）。終わりの数ミリ秒を消していく（ぷつっと鳴らないように）。
        private static void Finish(float[] b, float peak)
        {
            Normalize(b, peak);
            int fade = Mathf.Min(b.Length, 64);
            for (int i = b.Length - fade; i < b.Length; i++)
            {
                b[i] *= (float)(b.Length - 1 - i) / fade;
            }
        }

        // 大きさを peak にそろえ、やわらかく丸める（音割れを防ぐ）。
        private static void Normalize(float[] b, float peak)
        {
            float max = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                max = Mathf.Max(max, Mathf.Abs(b[i]));
            }
            float gain = max > 1e-6f ? 1.4f / max : 0f;
            float norm = peak / (float)Math.Tanh(1.4);
            for (int i = 0; i < b.Length; i++)
            {
                b[i] = (float)Math.Tanh(b[i] * gain) * norm;
            }
        }
    }
}
