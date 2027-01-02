using System;
using System.Collections.Generic;
using Airerage.Core.Common;
using Airerage.Core.Match;
using Airerage.Core.Movement;
using Airerage.Runtime.Settings;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>ヒントを出す遊び方（いくつかに当てはまってよい）。</summary>
    [Flags]
    public enum TipModes
    {
        None = 0,

        /// <summary>コインの試合（ローカル・シングル・ネットワーク対戦・リプレイ）。</summary>
        Match = 1,

        /// <summary>トレーニング。</summary>
        Training = 2,

        /// <summary>タイムアタック。</summary>
        TimeAttack = 4,

        /// <summary>チュートリアル。</summary>
        Tutorial = 8,
    }

    /// <summary>ロード中のヒント 1 つ（A-8）。Stage・Character が空でなければ、そのステージ・キャラクターのときだけ出す。</summary>
    public sealed class LoadingTip
    {
        public LoadingTip(string key, TipModes modes, string en, string ja, string stage = null, string character = null)
        {
            Key = key;
            Modes = modes;
            En = en;
            Ja = ja;
            Stage = stage;
            Character = character;
        }

        public string Key { get; }
        public TipModes Modes { get; }
        public string En { get; }
        public string Ja { get; }

        /// <summary>ステージのシーンの名前（空ならどのステージでも）。</summary>
        public string Stage { get; }

        /// <summary>キャラクターの表示の名前（空ならどのキャラクターでも）。</summary>
        public string Character { get; }

        /// <summary>ステージかキャラクターに限ったヒントか（選ぶときに出やすくする）。</summary>
        public bool Specific => !string.IsNullOrEmpty(Stage) || !string.IsNullOrEmpty(Character);

        public string Text(bool japanese)
        {
            return japanese ? Ja : En;
        }
    }

    /// <summary>
    /// ロード中のヒント（docs/23 T10-20。A-8）。試合へ入るゲート（ScreenCurtain）が閉じている間に 1 つ出す文。
    /// 作りの手本（docs/23 6.20）:
    /// - 行き先のステージ・自分のキャラクター・遊び方に合ったものを選ぶ（ほかのステージの話や、使わないキャラクターの話は出さない）。
    ///   関係の深いもの（ステージ・キャラクターに限ったもの）は 2 倍出やすい。
    /// - 操作の説明のくり返しではなく、知っていると得をするコツ（操作はチュートリアルで教える。Game Developer の「ロード画面の規則」）。
    /// - 同じものを続けない（最近出した RecentCount 個は避ける。PlayerPrefs に覚える）。
    /// - 数値はルールと調整値の初めの値から作る（値を変えてもヒントがずれない。カスタムルールで変えた試合では違うことがある）。
    /// 表示だけで、ゲームの進み・読み込みの長さには関わらない（ゲートが開くのを待たせない）。
    /// </summary>
    public static class LoadingTips
    {
        /// <summary>続けて出さない数（最近出したもの）。</summary>
        public const int RecentCount = 12;

        public const string RecentKey = "Airerage.LoadingTips.Recent";

        private static List<LoadingTip> _all;

        /// <summary>すべてのヒント。</summary>
        public static IReadOnlyList<LoadingTip> All => _all ?? (_all = Build());

        /// <summary>遊び方 mode・ステージ stageScene・キャラクター character で出せるヒント。</summary>
        public static List<LoadingTip> Candidates(TipModes mode, string stageScene, string character)
        {
            var list = new List<LoadingTip>();
            foreach (LoadingTip tip in All)
            {
                if ((tip.Modes & mode) == 0)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(tip.Stage) && tip.Stage != stageScene)
                {
                    continue;
                }
                if (!string.IsNullOrEmpty(tip.Character) && tip.Character != character)
                {
                    continue;
                }
                list.Add(tip);
            }
            return list;
        }

        /// <summary>
        /// 1 つ選ぶ（出せるものがなければ null）。recent にあるものは避ける（全部が recent なら避けない）。ステージ・キャラクターに限った
        /// ものは 2 倍出やすい。
        /// </summary>
        public static LoadingTip Pick(TipModes mode, string stageScene, string character, ICollection<string> recent, System.Random random)
        {
            List<LoadingTip> candidates = Candidates(mode, stageScene, character);
            if (candidates.Count == 0)
            {
                return null;
            }
            var fresh = new List<LoadingTip>();
            foreach (LoadingTip tip in candidates)
            {
                if (recent == null || !recent.Contains(tip.Key))
                {
                    fresh.Add(tip);
                }
            }
            List<LoadingTip> pool = fresh.Count > 0 ? fresh : candidates;
            int total = 0;
            foreach (LoadingTip tip in pool)
            {
                total += Weight(tip);
            }
            int roll = random.Next(total);
            foreach (LoadingTip tip in pool)
            {
                roll -= Weight(tip);
                if (roll < 0)
                {
                    return tip;
                }
            }
            return pool[pool.Count - 1];
        }

        private static int Weight(LoadingTip tip)
        {
            return tip.Specific ? 2 : 1;
        }

        /// <summary>最近出したヒントの鍵（古い順）。</summary>
        public static List<string> LoadRecent()
        {
            string saved = PlayerPrefs.GetString(RecentKey, string.Empty);
            var list = new List<string>();
            foreach (string key in saved.Split(','))
            {
                if (!string.IsNullOrEmpty(key))
                {
                    list.Add(key);
                }
            }
            return list;
        }

        /// <summary>出したヒントを覚える（最近の RecentCount 個だけ）。</summary>
        public static void Remember(string key)
        {
            List<string> recent = LoadRecent();
            recent.Remove(key);
            recent.Add(key);
            while (recent.Count > RecentCount)
            {
                recent.RemoveAt(0);
            }
            PlayerPrefs.SetString(RecentKey, string.Join(",", recent));
            PlayerPrefs.Save();
        }

        private static int Seconds(int ticks)
        {
            return Mathf.RoundToInt(ticks / (float)SimTime.TicksPerSecond);
        }

        private static List<LoadingTip> Build()
        {
            var r = new MatchRules();
            var m = new MovementTuning();
            const TipModes play = TipModes.Match | TipModes.Training;
            const TipModes any = TipModes.Match | TipModes.Training | TipModes.TimeAttack;
            int clingSeconds = Seconds(m.WallClingMaxTicks);
            int bankMove = Seconds(r.BankMoveIntervalTicks);
            int bankNotice = Seconds(r.BankNoticeTicks);
            int hotEvery = Seconds(r.HotAreaIntervalTicks);
            int jackpotNotice = Seconds(r.JackpotNoticeTicks);
            int invincible = Seconds(r.InvincibleTicks);
            string fruit = (r.HotAreaFruitGauge / 10).ToString();
            var tips = new List<LoadingTip>
            {
                // どこでも役に立つ動きのコツ。
                new LoadingTip("WireJump", any, "Releasing the wire restores your air jump.",
                    "ワイヤーを離すと空中ジャンプが回復する。"),
                new LoadingTip("WallJump", any,
                    $"A wall jump restores your air jump and attack cancel. You can cling for up to {clingSeconds} seconds.",
                    $"壁ジャンプで空中ジャンプと攻撃のキャンセルが回復する。壁に張り付けるのは合計{clingSeconds}秒まで。"),
                new LoadingTip("LandingJump", any,
                    $"Jumping right after landing keeps your speed. Top speed is {Mathf.RoundToInt(m.MaxAirSpeed)} m/s.",
                    $"着地の直後にジャンプすると速さを保てる。最高速度は {Mathf.RoundToInt(m.MaxAirSpeed)} m/s。"),
                new LoadingTip("WireCancel", play, "Attacks can be canceled with the wire. The ring gauge shows the cooldown.",
                    "攻撃はワイヤーでキャンセルできる。円形ゲージはそのクールタイム。"),
                new LoadingTip("JustGuard", play,
                    "A Just Guard resets your guard and leaves the attacker open.",
                    "ジャストガードに成功すると、ガードを続けて使える。攻撃した側には隙ができる。"),

                // コインの試合のルール。
                new LoadingTip("BankEarly", TipModes.Match, "Held coins are not part of your score until you bank them.",
                    "所持コインは、拠点で確定するまでスコアに入らない。"),
                new LoadingTip("BankMoves", TipModes.Match,
                    $"The bank moves every {bankMove} seconds. The next location is shown {bankNotice} seconds before.",
                    $"拠点は{bankMove}秒ごとに移動する。次の場所は{bankNotice}秒前に表示される。"),
                new LoadingTip("Drops", TipModes.Match,
                    $"You drop {r.HitDropPercent}% of your held coins on the first hit of a combo, and {r.KoDropPercent}% when knocked out.",
                    $"所持コインは、コンボの初撃で{r.HitDropPercent}%、撃破で{r.KoDropPercent}%を落とす。"),
                new LoadingTip("Wanted", TipModes.Match,
                    $"Holding {r.WantedHeldCoins}+ coins makes you WANTED: you drop {r.WantedHitDropMultiplier}x the coins when hit.",
                    $"所持コインが{r.WantedHeldCoins}枚以上になると WANTED。攻撃を受けたときに落とす枚数が{r.WantedHitDropMultiplier}倍になる。"),
                new LoadingTip("ComboCoins", TipModes.Match, "When a combo ends, you earn coins equal to its damage.",
                    "コンボが終わると、与えたダメージと同じ枚数のコインを獲得する。"),
                new LoadingTip("KoBonus", TipModes.Match,
                    $"A knockout earns {r.KoRewardBase} coins, and more against higher-ranked players.",
                    $"撃破の報酬は{r.KoRewardBase}枚。相手の順位が自分より高いほど増える。"),
                new LoadingTip("HotArea", TipModes.Match,
                    $"A Hot Area appears every {hotEvery} seconds, with a fruit worth {fruit}% gauge and {r.HotAreaCoins} coins.",
                    $"ホットエリアは{hotEvery}秒ごとに出現。ゲージが{fruit}%たまるフルーツと、コイン{r.HotAreaCoins}枚がある。"),
                new LoadingTip("Jackpot", TipModes.Match,
                    $"A 100-coin jackpot appears with one minute left. Its location is shown {jackpotNotice} seconds before.",
                    $"残り1分で100枚のコインが出現する。場所は{jackpotNotice}秒前に表示される。"),
                new LoadingTip("CatchUp", TipModes.Match, "Your gauge fills over time while you are 2nd or lower. The lower your rank, the faster.",
                    "2位以下の間はゲージが自動でたまる。順位が低いほど速い。"),
                new LoadingTip("Overtime", TipModes.Match,
                    "Overtime starts if held coins could change the lead. The first to reach the bank wins.",
                    "時間切れの時点で逆転できるプレイヤーがいると、アディショナルタイムに入る。"),
                new LoadingTip("Respawn", TipModes.Match,
                    $"For {invincible} second after respawning, you cannot hit or be hit.",
                    $"復帰後の{invincible}秒間は無敵。自分の攻撃も当たらない。"),

                // トレーニング。
                new LoadingTip("TrainingData", TipModes.Training, "F4 shows damage, startup, active frames and recovery.",
                    "F4 で、技のダメージ・発生・持続・後隙を表示する。"),
                new LoadingTip("TrainingSave", TipModes.Training, "1 saves the current state and 2 loads it (pad: SELECT + up / down).",
                    "1 で状態を保存、2 で呼び出し。ゲームパッドは SELECT＋↑↓。"),
                new LoadingTip("TrainingRecord", TipModes.Training, "3 records the nearest dummy while you control it. 4 plays it back.",
                    "3 で近くのダミーを操作して録画、4 で再生。"),
                new LoadingTip("TrainingLines", TipModes.Training, "5 shows the launch path, 6 shows hitboxes.",
                    "5 で吹き飛びの予測線、6 で当たり判定を表示する。"),

                // タイムアタック。
                new LoadingTip("TaRoute", TipModes.TimeAttack, "In Time Attack, coins do not reappear.",
                    "タイムアタックでは、取ったコインは再出現しない。"),
                new LoadingTip("TaRetry", TipModes.TimeAttack, "Restart with Backspace, or RETRY in the pause menu.",
                    "Backspace か、一時停止の RETRY で最初からやり直せる。"),

                // チュートリアル。
                new LoadingTip("TutorialStart", TipModes.Tutorial, "Hold Tab / SELECT to skip a step.",
                    "Tab ／ SELECT の長押しで、手順をスキップできる。"),
            };
            AddStageTips(tips, any);
            AddCharacterTips(tips, any);
            return tips;
        }

        // ステージのギミックのコツ（シーンの名前で選ぶ）。
        private static void AddStageTips(List<LoadingTip> tips, TipModes modes)
        {
            void Add(string key, string stage, string en, string ja)
            {
                tips.Add(new LoadingTip(key, modes, en, ja, stage: stage));
            }

            Add("AthleticPad", "Stage_Athletic", "The central jump pad launches you high into the air.",
                "中央のジャンプ台は、上空まで打ち上げる。");
            Add("AthleticRing", "Stage_Athletic", "Boost rings work from either side.",
                "加速リングは、どちら側から通っても加速する。");
            Add("CityDayWind", "Stage_CityDay", "Yellow stripes and \">\" marks show where the next gust will blow.",
                "屋上の強風は、黄色の斜線と「>」で向きを予告する。");
            Add("CityDayLane", "Stage_CityDay", "A running jump off a moving walkway reaches the next building.",
                "動く歩道から走ってジャンプすると、隣のビルまで届く。");
            Add("CityNightSign", "Stage_CityNight", "Neon signs bounce you. Use them to change direction in the air.",
                "ネオン看板は触れると弾かれる。空中での方向転換に使える。");
            Add("CityNightVent", "Stage_CityNight", "Subway vents between the buildings blow you upward.",
                "ビルの間の通風口に入ると、上へ吹き上げられる。");
            Add("VolcanoLava", "Stage_Volcano", "Yellow stripes mark where lava will erupt.",
                "黄色の斜線は、溶岩が噴き出す場所の予告。");
            Add("VolcanoBomb", "Stage_Volcano", "A warning mark on the ridge means a volcanic bomb will roll down.",
                "尾根に警告マークが出ると、噴石が転がり落ちてくる。");
            Add("SnowSeaBlizzard", "Stage_SnowSea", "Staying in the blizzard freezes you. Terrain blocks the snow.",
                "吹雪を浴び続けると凍結する。地形の陰では防げる。");
            Add("SnowSeaWater", "Stage_SnowSea", "You sink after a few seconds in the sea.",
                "海に浮いていられるのは数秒。過ぎると沈んで撃破になる。");
            Add("SpaceZeroG", "Stage_SpaceStation", "There is no gravity inside the ship. You keep moving at the same speed.",
                "宇宙船の中は無重力。速さがそのまま残る。");
            Add("SpaceCoil", "Stage_SpaceStation", "A coil gun fires you toward your aim after a short charge.",
                "コイルガンは、チャージ中に照準を向けた方向へ撃ち出す。");
            Add("SpacePlasma", "Stage_SpaceStation", "While hooked to a plasma globe, your rope shocks opponents who touch it.",
                "プラズマ球に接続している間、ロープに触れた相手は感電する。");
            Add("LabButton", "Stage_Lab", "Doors stay open only while a wire is hooked to the button above.",
                "扉は、上のボタンにワイヤーを接続している間だけ開く。");
            Add("LabTripwire", "Stage_Lab", "Touching an infrared beam launches a missile.",
                "赤外線に触れると、ミサイルが発射される。");
            Add("KitchenDrain", "Stage_Kitchen", "The sink drain leads up to the shelf.",
                "シンクの排水溝は、棚の上へ通じている。");
            Add("KitchenDonut", "Stage_Kitchen", "Wires attach to the donuts.",
                "ドーナツにはワイヤーを接続できる。");
            Add("ManorHand", "Stage_Manor", "A demon hand takes whoever it catches to a cage in the sky.",
                "悪魔の手に捕まると、上空の牢屋へ移される。");
            Add("ManorWisp", "Stage_Manor", "Passing through the wisp ring earns 30 coins.",
                "鬼火の輪をくぐると、コインを30枚獲得する。");
            Add("StadiumKo", "Stage_Stadium", "There is no pit. KOs happen only at the sides and the top.",
                "下へ落ちる場所はない。撃破できるのは左右と上だけ。");
            Add("StadiumBall", "Stage_Stadium", "Balls from the pitching machines bounce off walls and ceilings.",
                "ピッチングマシンの球は、壁と天井で跳ね返る。");
            Add("WharfBollard", "Stage_Wharf", "Wires attach to bollards. Some of them move.",
                "ボラードにはワイヤーを接続できる。動くボラードもある。");
            Add("WharfHoist", "Stage_Wharf", "The hoist stretches under your weight, then springs back up.",
                "吊り具にぶら下がると伸び、反動で上へ跳ね返る。");
            Add("AlleyFlood", "Stage_Alley", "The siren means the sewer is about to flood. Wires and ladders do not hold for long in the torrent.",
                "サイレンは下水道の放流の予告。激流の中では、ワイヤーも梯子も長くもたない。");
            Add("AlleyLadder", "Stage_Alley", "Press up or down on a ladder to climb.",
                "梯子の前で上下を入力すると、上り下りできる。");
            Add("ForestRopeway", "Stage_Forest", "Each ropeway car has an anchor in the middle.",
                "ロープウェイの中央はアンカー。接続すると一緒に移動する。");
            Add("ForestHeron", "Stage_Forest", "The band on the heron's leg is an anchor.",
                "アオサギの足輪には、ワイヤーを接続できる。");
            Add("AquariumBall", "Stage_Aquarium", "A warning appears before the sea lion throws its beach ball.",
                "アシカがビーチボールを飛ばす前には、予告が出る。");
            Add("AquariumPenguin", "Stage_Aquarium", "Penguins bounce you on contact.",
                "ペンギンに触れると弾かれる。");
            Add("YashikiDummy", "Stage_Yashiki", "A strong hit snaps a wooden dummy and sends it flying into others.",
                "木人は強い攻撃で折れて飛び、当たった相手にダメージを与える。");
            Add("YashikiKoi", "Stage_Yashiki", "A koi leaps over the arched bridge after a warning.",
                "池の鯉は、予告の後に太鼓橋を飛び越える。");
        }

        // キャラクターの技のコツ（表示の名前で選ぶ）。
        private static void AddCharacterTips(List<LoadingTip> tips, TipModes modes)
        {
            void Add(string key, string character, string en, string ja)
            {
                tips.Add(new LoadingTip(key, modes, en, ja, character: character));
            }

            Add("StandardKo", "STANDARD", "Your knockout move grows with your speed. At high speed it becomes a FATAL.",
                "撃破技は移動の速さで威力が上がる。一定以上の速さで FATAL になる。");
            Add("StandardRise", "STANDARD", "RISE (E) is also useful for climbing.", "ライズ（E）は上への移動にも使える。");
            Add("RiskMirror", "RISK TAKER", "Any player hooked to the mirror ball gains gauge.", "ミラーボールに接続している間、ゲージがたまる。相手にも有効。");
            Add("RiskSafe", "RISK TAKER", "Hold to deposit coins in the safety box. They scatter if it is destroyed.",
                "セーフティボックスは長押しでコインを預ける。壊されると散らばる。");
            Add("StormGust", "STORM RUNNER", "Press WIND CLOAK again during its effect to fire a gust.",
                "ウインドクロークの効果中にもう一度押すと、突風を撃てる。");
            Add("StormLane", "STORM RUNNER", "SKY ROCKET's wind lane also carries opponents.",
                "スカイロケットの風は、相手にも作用する。");
            Add("SpaceRay", "SPACE TRAVELER", "COSMIC RAY banks your held coins if the beam touches the bank.",
                "コズミックレイのビームが拠点に触れると、所持コインを確定する。");
            Add("SpacePortal", "SPACE TRAVELER", "Hold WARP PORTAL to enter the portal as you place it.",
                "ワープポータルは長押しで、設置と同時に中へ入る。");
            Add("PastryCream", "PASTRY CHEF", "SWEET TRAP's matcha cream slows you too.",
                "スイートトラップの抹茶は、自分の動きも遅くする。");
            Add("PastryBase", "PASTRY CHEF", "Cotton candy bounces everyone, including you.",
                "わたがしの足場は、自分も相手も弾く。");
            Add("SoldererStep", "SOLDERER", "INAZUMA STEP can be used three times in a row. Hold it to travel farther.",
                "イナズマステップは連続で3回まで使える。長押しで距離が延びる。");
            Add("SoldererInverter", "SOLDERER", "With INVERTER on, hooking a platform shocks everyone on it.",
                "インバータがオンの間は、接続した足場の上の相手が感電する。");
            Add("ThiefSnatch", "THIEF", "TALENT SNATCH also works on stage gimmicks.",
                "タレントスナッチは、ステージのギミックも奪える。");
            Add("ThiefHeist", "THIEF", "BANK HEIST pays more the longer you channel it.",
                "バンクハイストは、続けた時間が長いほど獲得コインが増える。");
            Add("JuggernautGuard", "JUGGERNAUT", "Hold guard to extend it. You can walk while guarding.",
                "ガードは長押しで延長できる。地上ではガード中も歩ける。");
            Add("JuggernautMayday", "JUGGERNAUT", "You cannot be hit during MAYDAY.",
                "メーデーの使用中は攻撃を受けない。");
        }

        /// <summary>今の言語の文。</summary>
        public static string TextOf(LoadingTip tip)
        {
            return tip == null ? string.Empty : tip.Text(Loc.Japanese);
        }
    }
}
