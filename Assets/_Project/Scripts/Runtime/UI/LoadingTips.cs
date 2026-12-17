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
                new LoadingTip("WireJump", any, "Letting go of the wire gives your air jump back. Hook, let go, jump, hook again.",
                    "ワイヤーを外すと空中ジャンプが戻る。つないで、外して、跳んで、またつなごう。"),
                new LoadingTip("WallJump", any,
                    $"A wall jump gives back your air jump and attack cancel. You can cling for {clingSeconds} seconds in total.",
                    $"壁ジャンプで、空中ジャンプと攻撃のキャンセルが戻る。壁には合わせて {clingSeconds} 秒まで張り付ける。"),
                new LoadingTip("LandingJump", any,
                    $"Jump right after landing to keep your momentum. Top speed is {Mathf.RoundToInt(m.MaxAirSpeed)} m/s.",
                    $"着地の直後に跳ぶと勢いを保てる。速さの上限は {Mathf.RoundToInt(m.MaxAirSpeed)} m/s。"),
                new LoadingTip("WireCancel", play, "You can cancel an attack with your wire. The ring around you shows when you can do it again.",
                    "攻撃はワイヤーでキャンセルできる。体の周りの円形ゲージが、次に使えるまでの時間。"),
                new LoadingTip("JustGuard", play,
                    "Guard right before the hit for a Just Guard: your guard is ready again and the attacker is left open.",
                    "当たる直前のガードはジャストガード。ガードがすぐ使えるようになり、相手に隙ができる。"),

                // コインの試合のルール。
                new LoadingTip("BankEarly", TipModes.Match, "Held coins don't count until you touch the bank. Bank them before someone knocks them loose.",
                    "所持コインは拠点に触れるまでスコアにならない。落とす前に確定しよう。"),
                new LoadingTip("BankMoves", TipModes.Match,
                    $"The bank moves every {bankMove} seconds, announced {bankNotice} seconds ahead. Get there first.",
                    $"拠点は {bankMove} 秒ごとに移り、{bankNotice} 秒前に次の場所を予告する。先回りしよう。"),
                new LoadingTip("Drops", TipModes.Match,
                    $"You drop {r.HitDropPercent}% of your held coins on the first hit of a combo, and {r.KoDropPercent}% when knocked out.",
                    $"コンボの最初の 1 発で所持の {r.HitDropPercent}%、撃破されると {r.KoDropPercent}% を落とす。"),
                new LoadingTip("Wanted", TipModes.Match,
                    $"Holding {r.WantedHeldCoins}+ coins makes you WANTED: you drop {r.WantedHitDropMultiplier}x the coins when hit.",
                    $"所持が {r.WantedHeldCoins} 枚以上で WANTED。攻撃を受けたときに落とすコインが {r.WantedHitDropMultiplier} 倍になる。"),
                new LoadingTip("ComboCoins", TipModes.Match, "The damage of your combo turns into coins when the combo ends.",
                    "コンボの威力の合計が、コンボが終わったときにコインになる。"),
                new LoadingTip("KoBonus", TipModes.Match,
                    $"A knockout earns {r.KoRewardBase} coins, plus a bonus if the player you knocked out ranks above you.",
                    $"撃破すると {r.KoRewardBase} 枚。自分より上の順位の相手なら、さらに上乗せ。"),
                new LoadingTip("HotArea", TipModes.Match,
                    $"Every {hotEvery} seconds a Hot Area appears: a fruit worth {fruit}% gauge and {r.HotAreaCoins} coins.",
                    $"{hotEvery} 秒ごとにホットエリア。ゲージ {fruit}% のフルーツと {r.HotAreaCoins} 枚のコインが出る。"),
                new LoadingTip("Jackpot", TipModes.Match,
                    $"With one minute left, a 100-coin jackpot appears. It's announced {jackpotNotice} seconds before.",
                    $"残り 1 分で 100 枚のコインが出る。{jackpotNotice} 秒前に予告がある。"),
                new LoadingTip("CatchUp", TipModes.Match, "Behind in banked coins? Your gauge slowly fills, faster the lower you rank.",
                    "確定コインで 2 位以下なら、ゲージが少しずつたまる。順位が低いほど速い。"),
                new LoadingTip("Overtime", TipModes.Match,
                    "If someone could take the lead by banking at time-up, overtime starts. Race to the bank!",
                    "時間切れのとき、確定すれば逆転できる人がいればアディショナルタイム。拠点へ急げ。"),
                new LoadingTip("Respawn", TipModes.Match,
                    $"For {invincible} second after respawning you blink: nothing touches you, and your attacks don't hit.",
                    $"リスポーンの後 {invincible} 秒は点滅し、攻撃も危険も当たらない（自分の攻撃も当たらない）。"),

                // トレーニング。
                new LoadingTip("TrainingData", TipModes.Training, "Press F4 to show move data: damage, startup, active frames and recovery.",
                    "F4 で技の数値（ダメージ・発生・持続・後隙）を出せる。"),
                new LoadingTip("TrainingSave", TipModes.Training, "1 saves the moment and 2 loads it (pad: SELECT + up / down). Try a spot again and again.",
                    "1 で場面を保存、2 で呼び出し（パッドは SELECT＋↑↓）。同じ場面を何度でも試せる。"),
                new LoadingTip("TrainingRecord", TipModes.Training, "3 records the nearest dummy under your control, 4 plays it back.",
                    "3 でいちばん近い的を操作して録画、4 で再生。苦手な動きの練習に。"),
                new LoadingTip("TrainingLines", TipModes.Training, "5 shows where a hit sends you, 6 shows the hitboxes.",
                    "5 で吹っ飛びの予測線、6 で当たり判定を出せる。"),

                // タイムアタック。
                new LoadingTip("TaRoute", TipModes.TimeAttack, "In Time Attack, coins don't come back. Plan your route.",
                    "タイムアタックでは取ったコインはもう出ない。通る順番を考えよう。"),
                new LoadingTip("TaRetry", TipModes.TimeAttack, "Backspace or RETRY in the pause menu starts over right away.",
                    "Backspace か一時停止の RETRY で、すぐ最初からやり直せる。"),

                // チュートリアル。
                new LoadingTip("TutorialStart", TipModes.Tutorial, "First, how to move in the air. Hold Tab / SELECT to skip a step you already know.",
                    "まずは空中での動き方から。知っている手順は Tab ／ SELECT の長押しで飛ばせる。"),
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

            Add("AthleticPad", "Stage_Athletic", "The jump pad in the middle of the island launches you through a column of coins.",
                "島の真ん中のジャンプ台に乗ると、縦に並んだコインの中を打ち上がる。");
            Add("AthleticRing", "Stage_Athletic", "Boost rings speed you up whichever way you fly through them.",
                "加速リングは、どちらの向きから通っても速くなる。");
            Add("CityDayWind", "Stage_CityDay", "Gusts above the roofs are announced by yellow stripes and \">\" marks pointing the way they'll blow.",
                "屋上の上の風は、吹く前に黄色の斜線と「>」で向きを予告する。");
            Add("CityDayLane", "Stage_CityDay", "Moving walkways speed you up. Jump off one at a run to reach the next building.",
                "動く歩道の上は速く走れる。走ったまま跳べば、その勢いで隣のビルへ渡れる。");
            Add("CityNightSign", "Stage_CityNight", "Neon signs bounce you off. Hit one on purpose to change direction.",
                "ネオン看板に触れると弾かれる。わざと当たって向きを変えよう。");
            Add("CityNightVent", "Stage_CityNight", "Subway vents between the buildings blow you upward.",
                "ビルの谷間の地下鉄の通風口が、上へ吹き上げる。");
            Add("VolcanoLava", "Stage_Volcano", "Lava eruptions are announced by yellow stripes. Get up high when you see them.",
                "溶岩の噴き出しは黄色の斜線で予告される。見えたら上へ逃げよう。");
            Add("VolcanoBomb", "Stage_Volcano", "A warning sign on the ridge means a volcanic bomb is about to roll down.",
                "奥の尾根に警告の記号が出たら、噴石が転がってくる合図。");
            Add("SnowSeaBlizzard", "Stage_SnowSea", "Staying in the blizzard freezes you. Hide behind terrain to stay out of the snow.",
                "吹雪の中にいると凍る。地形の陰に入れば雪は当たらない。");
            Add("SnowSeaWater", "Stage_SnowSea", "You can only float in the sea for a few seconds before you sink. Get back to the ice.",
                "海には数秒しか浮いていられない。沈む前に氷の上へ。");
            Add("SpaceZeroG", "Stage_SpaceStation", "Inside the ship there's no gravity. Push off and drift.",
                "宇宙船の中は無重力。勢いをつけて漂おう。");
            Add("SpaceCoil", "Stage_SpaceStation", "Enter a coil gun, aim while it charges, and it fires you out at high speed.",
                "コイルガンに入ると、ためている間に照準で向きを決めて、その向きへ撃ち出される。");
            Add("SpacePlasma", "Stage_SpaceStation", "Hook a plasma globe and your rope carries electricity: opponents who touch it get shocked.",
                "プラズマ球につなぐとロープが電気を帯び、ロープに触れた相手が感電する。");
            Add("LabButton", "Stage_Lab", "A door stays open only while someone's wire is hooked to its button.",
                "扉は、上のボタンにワイヤーをつないでいる間だけ開く。");
            Add("LabTripwire", "Stage_Lab", "Touch an infrared beam and a missile comes flying.",
                "赤外線に触れるとミサイルが飛んでくる。");
            Add("KitchenDrain", "Stage_Kitchen", "Dive into the sink drain and the pipe carries you up to the shelf.",
                "シンクの排水溝に飛び込むと、管を流されて棚の上へ出る。");
            Add("KitchenDonut", "Stage_Kitchen", "You can hook your wire onto the bouncing donuts.",
                "跳ねてくるドーナツにもワイヤーがつながる。");
            Add("ManorHand", "Stage_Manor", "Get caught by a demon hand and you're dragged to a cage in the sky.",
                "悪魔の手に捕まると、上空の牢屋へ引きずり込まれる。");
            Add("ManorWisp", "Stage_Manor", "Fly through the ring of will-o'-wisps to receive 30 coins.",
                "飛び回る鬼火の輪をくぐると、30 枚のコインがもらえる。");
            Add("StadiumKo", "Stage_Stadium", "There's no pit. Knock opponents out to the sides or over the scoreboard.",
                "下に落ちる場所はない。左右か得点板の上へ吹き飛ばして撃破。");
            Add("StadiumBall", "Stage_Stadium", "Pitching machine balls bounce off walls and the ceiling.",
                "ピッチャーマシンのボールは、壁と天井で跳ね返る。");
            Add("WharfBollard", "Stage_Wharf", "Bollards take your wire, and some of them move.",
                "ボラードにはワイヤーがつながる。動くボラードもある。");
            Add("WharfHoist", "Stage_Wharf", "Hang from a hoist and it stretches like a bungee, then flings you back up.",
                "吊り具にぶら下がると、バンジーのように沈んで跳ね返る。");
            Add("AlleyFlood", "Stage_Alley", "When the siren sounds, get out of the sewer. In the torrent, your wire and the ladders hold only for a moment.",
                "サイレンが鳴ったら下水道から上へ。放流の激流の中では、ワイヤーも梯子も一瞬しかもたない。");
            Add("AlleyLadder", "Stage_Alley", "Overlap a ladder and push up or down to climb fast.",
                "梯子に重なって上下を押すと、速く上り下りできる。");
            Add("ForestRopeway", "Stage_Forest", "The middle of each ropeway car is an anchor. Hook it and ride along.",
                "ロープウェイの搬器の真ん中はアンカー。つないで一緒に運ばれよう。");
            Add("ForestHeron", "Stage_Forest", "The accessory on the heron's leg is an anchor you can hook.",
                "アオサギの足のアクセサリには、ワイヤーがつながる。");
            Add("AquariumBall", "Stage_Aquarium", "The sea lion's beach ball is announced before it bounces your way.",
                "アシカのビーチボールは、予告の後に跳ねてくる。");
            Add("AquariumPenguin", "Stage_Aquarium", "Touching a penguin bounces you away.",
                "ペンギンに触れると弾かれる。");
            Add("YashikiDummy", "Stage_Yashiki", "Hit a wooden dummy hard enough and it snaps and flies, hitting whoever is near.",
                "木人を強く吹き飛ばすと折れて飛び、近くの人に当たる。");
            Add("YashikiKoi", "Stage_Yashiki", "After a warning, a koi leaps over the arched bridge.",
                "予告の後、池の鯉が太鼓橋を越えて跳ねる。");
        }

        // キャラクターの技のコツ（表示の名前で選ぶ）。
        private static void AddCharacterTips(List<LoadingTip> tips, TipModes modes)
        {
            void Add(string key, string character, string en, string ja)
            {
                tips.Add(new LoadingTip(key, modes, en, ja, character: character));
            }

            Add("StandardKo", "STANDARD", "Your knockout move gets stronger the faster you're moving. Hit it at full speed for a FATAL.",
                "撃破技は打つ直前の速さで強くなる。速く打つと FATAL。");
            Add("StandardRise", "STANDARD", "RISE (E) is also a way to climb.", "ライズ（E）は上への移動にも使える。");
            Add("RiskMirror", "RISK TAKER", "Anyone hooked to the mirror ball fills their gauge.", "ミラーボールにつないでいる人はゲージがたまる。");
            Add("RiskSafe", "RISK TAKER", "Hold to deposit your coins in the safety box. If it's destroyed, they scatter.",
                "セーフティボックスは長押しでコインを預けられる。壊されると散らばる。");
            Add("StormGust", "STORM RUNNER", "During WIND CLOAK, press it again to fire a gust toward your aim.",
                "ウインドクロークの効果中にもう一度押すと、照準の向きへ突風を撃つ。");
            Add("StormLane", "STORM RUNNER", "SKY ROCKET's wind lane carries anything inside it, opponents included.",
                "スカイロケットの風の帯は、相手も一緒に運ぶ。");
            Add("SpaceRay", "SPACE TRAVELER", "If COSMIC RAY's beam touches the bank, your held coins are banked. Place portals with that in mind.",
                "コズミックレイのビームが拠点に触れると、所持コインを確定できる。ポータルの置き場所を考えよう。");
            Add("SpacePortal", "SPACE TRAVELER", "Hold WARP PORTAL to step right into the portal you place.",
                "ワープポータルは長押しすると、置いたポータルにそのまま入る。");
            Add("PastryCream", "PASTRY CHEF", "While holding SWEET TRAP: Wire picks orange (faster), Attack picks matcha (slower). Matcha slows you too.",
                "スイートトラップの長押し中、ワイヤーでオレンジ（速く）、攻撃で抹茶（遅く）。抹茶は自分にも効く。");
            Add("PastryBase", "PASTRY CHEF", "Wires can't attach to cotton candy, but it bounces anyone who touches it.",
                "わたがしの足場にはワイヤーがつながらない。触れた人は弾き飛ぶ。");
            Add("SoldererStep", "SOLDERER", "INAZUMA STEP works twice in a row. Hold it to wrap yourself in lightning and go farther.",
                "イナズマステップは続けて 2 回まで。長押しで強い雷をまとって遠くへ。");
            Add("SoldererInverter", "SOLDERER", "With INVERTER on, a platform you hook shocks anyone standing on it.",
                "インバータがオンの間、つないだ足場の上の相手を感電させる。");
            Add("ThiefSnatch", "THIEF", "TALENT SNATCH can also steal stage gimmicks and traps to place them yourself.",
                "タレントスナッチは、ステージのギミックや仕掛けも奪って自分で置ける。");
            Add("ThiefHeist", "THIEF", "BANK HEIST works only near the bank. The longer you keep stealing, the bigger the haul.",
                "バンクハイストは拠点の近くでだけ。長く続けるほど多くのコイン。");
            Add("JuggernautGuard", "JUGGERNAUT", "Hold guard to keep it up, and walk while guarding on the ground.",
                "ガードは押し続けると延ばせて、地上なら構えたまま歩ける。");
            Add("JuggernautMayday", "JUGGERNAUT", "During MAYDAY you can't be hit. Pick an open spot anywhere on the stage.",
                "メーデーの間は攻撃を受けない。ステージのどこでも空いた場所を選べる。");
        }

        /// <summary>今の言語の文。</summary>
        public static string TextOf(LoadingTip tip)
        {
            return tip == null ? string.Empty : tip.Text(Loc.Japanese);
        }
    }
}
