using Airerage.Core.Simulation;
using Airerage.Runtime.Data;

namespace Airerage.Editor
{
    /// <summary>
    /// キャラクター選択に出す文（性能の種類のハッシュタグ、Q・E・R の技のカタカナの名前と説明。ユーザーの要望、2026-10-17。docs/15 6.6）。
    /// シーンのビルダーがキャラクターのアセットを作り直すときに設定する（値はここの 1 か所で決める）。クールタイム・スタック数・必要な
    /// ゲージは、キャラクターの調整値から画面が出す。説明は「何ができるか」を短く書き、調整で変わる数値は書かない。
    /// 説明には半角の空白を入れない（uGUI は空白で改行するので、「2 つ」の間で行が変わる）。
    /// 英語の文も持つ（オプションの LANGUAGE が ENGLISH のとき。2026-10-27）。名前は英語の大文字。
    /// </summary>
    internal static class CharacterProfiles
    {
        private const string AfterEffect = "効果の終了後";
        private const string AfterEffectEn = "after the effect ends";

        /// <summary>名前が displayName のキャラクターの文を設定する（知らないキャラクターなら何もしない）。</summary>
        public static void Apply(CharacterConfigAsset character, string displayName)
        {
            switch (displayName)
            {
                case CharacterPresets.StandardName:
                    character.SetProfile(new[] { "#スタンダード" }, new[] { "#Balanced" },
                        new SkillText("ダッシュ", "素早く前進して攻撃する。")
                            .English("DASH", "Lunge forward and strike."),
                        new SkillText("ライズ", "斜め上へ飛び上がりながら攻撃する。")
                            .English("RISE", "Fly up diagonally while striking."),
                        new SkillText("バースト", "力をためた後、周囲の相手を大きく吹き飛ばす。")
                            .English("BURST", "After a short charge, blast away everyone around you."));
                    character.SetCostume(CharacterCostume.Standard);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(new UnityEngine.Color(0.86f, 0.91f, 1f), LogoMotion.Hop);
                    break;
                case CharacterPresets.RiskTakerName:
                    character.SetProfile(new[] { "#コイン重視", "#大器晩成" }, new[] { "#CoinFocused", "#LateBloomer" },
                        new SkillText("ターンオンザライト", "ミラーボールを置く。ワイヤーを接続している間、ゲージがたまる。相手にも有効。")
                            .English("TURN ON THE LIGHT", "Place a mirror ball. Any player hooked to it gains gauge."),
                        new SkillText("セーフティボックス", "中のコインが増えていく金庫を置く。長押しで所持コインを預ける。破壊されると中のコインが散らばる。",
                            "破壊後")
                            .English("SAFETY BOX", "Place a safe that generates coins. Hold to deposit your held coins. The coins scatter if it is destroyed.",
                                "after it is destroyed"),
                        new SkillText("フィーバータイム", "一定時間、獲得するコインとゲージが増える。")
                            .English("FEVER TIME", "Earn more coins and gauge for a while."));
                    character.SetCostume(CharacterCostume.RiskTaker);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(CharacterLogoPainter.RiskTakerColor, LogoMotion.Flip);
                    break;
                case CharacterPresets.StormRunnerName:
                    character.SetProfile(new[] { "#高速", "#高機動", "#風" }, new[] { "#Fast", "#Agile", "#Wind" },
                        new SkillText("ウインドクローク", "一定時間、すべての行動が速くなる。効果中にもう一度押すと、照準の方向へ突風を撃つ。",
                            AfterEffect)
                            .English("WIND CLOAK", "Speeds up all actions for a while. Press again during the effect to fire a gust toward your aim.",
                                AfterEffectEn),
                        new SkillText("スカイロケット", "照準の方向へ飛び出し、同じ方向に吹く風を置く。中に入ると、相手も自分も風の向きへ運ばれる。")
                            .English("SKY ROCKET", "Dash toward your aim and leave a wind lane. It carries everyone inside, including you."),
                        new SkillText("キャッスルインジエアー", "一定時間、すべての行動が大幅に速くなり、空中を含むどこにでもワイヤーを接続できる。")
                            .English("CASTLE IN THE AIR", "Greatly speeds up all actions for a while. Your wire attaches anywhere, even to empty air."));
                    character.SetCostume(CharacterCostume.StormRunner);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(CharacterLogoPainter.StormRunnerColor, LogoMotion.Sway);
                    break;
                case CharacterPresets.SpaceTravelerName:
                    character.SetProfile(new[] { "#変則的", "#遠距離" }, new[] { "#Tricky", "#LongRange" },
                        new SkillText("ワープポータル", "ポータルを置く。2つ置くと、その間を移動できる。長押しで、置くと同時に中へ入る。")
                            .English("WARP PORTAL", "Place a portal. Two portals are linked. Hold to enter the portal as you place it."),
                        new SkillText("スペースミサイル", "長押しで狙い、離すとミサイルを撃つ。飛んだ距離が長いほど威力が上がる。")
                            .English("SPACE MISSILE", "Hold to aim, release to fire a missile. Damage rises with distance."),
                        new SkillText("コズミックレイ", "2つのポータルの間に、壁を貫通するビームを放つ。ビームが拠点に触れると、所持コインを確定する。")
                            .English("COSMIC RAY", "Fire a beam between your two portals. It pierces walls, and banks your held coins if it touches the bank."));
                    character.SetCostume(CharacterCostume.SpaceTraveler);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(CharacterLogoPainter.SpaceTravelerColor, LogoMotion.Orbit);
                    break;
                case CharacterPresets.PastryChefName:
                    character.SetProfile(new[] { "#設置", "#罠", "#お菓子" }, new[] { "#Setups", "#Traps", "#Sweets" },
                        new SkillText("フラッフィベイス", "触れた相手も自分も弾く、わたがしの足場を置く。長押しで照準の方向へ向けて置く。ワイヤーは接続できない。")
                            .English("FLUFFY BASE", "Place a cotton candy platform that bounces everyone, including you. Hold to face it toward your aim. Wires do not attach."),
                        new SkillText("スイートトラップ", "照準の方向へクリームを飛ばす。長押し中にワイヤーで加速のオレンジ、攻撃で減速の抹茶を選ぶ。抹茶にはワイヤーを接続できない。")
                            .English("SWEET TRAP", "Throw cream toward your aim. While holding, press Wire for orange (speeds up) or Attack for matcha (slows down, blocks wires)."),
                        new SkillText("ティーパーティ", "跳ね返るマカロンを上へ連続で投げる。色によって威力が異なり、虹色が最も強い。")
                            .English("TEA PARTY", "Toss a stream of bouncing macarons upward. Damage depends on the color. Rainbow is the strongest."));
                    character.SetCostume(CharacterCostume.PastryChef);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(new UnityEngine.Color(1f, 0.72f, 0.82f), LogoMotion.Puff);
                    break;
                case CharacterPresets.SoldererName:
                    character.SetProfile(new[] { "#高速", "#ヒット＆アウェイ", "#電気" }, new[] { "#Fast", "#HitAndRun", "#Electric" },
                        new SkillText("イナズマステップ", "照準の方向へ突進する。連続で3回まで使え、長押しで距離と威力が上がる。使った回数に応じてクールタイムが延びる。")
                            .English("INAZUMA STEP", "Dash toward your aim, up to three times in a row. Hold for more distance and damage. The cooldown grows with each use."),
                        new SkillText("インバータ", "オンの間、ワイヤーが短くなる代わりに電気を帯び、接続した足場の上の相手を感電させる（3秒に1回）。空中で長押しすると鞭になる。")
                            .English("INVERTER", "While on, your wire is shorter but electrified. Hooking a platform shocks opponents on it (every 3 s). Hold it in empty air to use it as a whip."),
                        new SkillText("ボールライトニング", "壁で跳ね返る電気の球を、照準の方向へ3つ撃つ。当たった相手は感電する。球は止まった後もしばらく残る。")
                            .English("BALL LIGHTNING", "Fire three electric balls toward your aim. They bounce off walls, linger after stopping, and shock the opponent they hit."));
                    character.SetCostume(CharacterCostume.Solderer);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(CharacterLogoPainter.SoldererColor, LogoMotion.Zap);
                    break;
                case CharacterPresets.ThiefName:
                    character.SetProfile(new[] { "#盗む", "#コイン重視", "#変則的" }, new[] { "#Steal", "#CoinFocused", "#Tricky" },
                        new SkillText("タレントスナッチ", "照準の方向へ弾を撃ち、当たった相手のQをコピーするか、ステージのギミックを奪う。もう一度押すと使用する。設置できるのは2つまで。",
                            "使用後か、外れた後")
                            .English("TALENT SNATCH", "Fire a shot toward your aim. It copies the Q of the opponent it hits, or steals a stage gimmick. Press again to use it. Up to two gimmicks can be placed.",
                                "after use or a miss"),
                        new SkillText("ミスディレクション", "分身を残し、透明になって照準の方向へ移動する。3秒経過、R以外の行動、再使用のいずれかで解除。分身は攻撃を受けると消える。")
                            .English("MISDIRECTION", "Leave a decoy and move toward your aim while invisible. Ends after 3 s, on any action except R, or when pressed again. The decoy vanishes when hit."),
                        new SkillText("バンクハイスト", "拠点の近くで詠唱し、もう一度押すと、詠唱時間に応じたコインを獲得する。長いほど枚数が増える。攻撃を受けると失敗する。")
                            .English("BANK HEIST", "Channel near the bank, then press again to gain coins. The longer the channel, the more coins. Fails if you are hit."));
                    character.SetCostume(CharacterCostume.Thief);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(CharacterLogoPainter.ThiefColor, LogoMotion.Peek);
                    break;
                case CharacterPresets.JuggernautName:
                    character.SetProfile(new[] { "#地上戦", "#鈍重" }, new[] { "#GroundFighter", "#Heavy" },
                        new SkillText("フラック", "地上で構え、もう一度押すと砲弾を撃つ。上下で弾道の強さを4段階に調整する。3発まで連続で撃て、Q以外の行動で構えを解く。")
                            .English("FLAK", "Brace on the ground, then press again to fire a shell. Up/down sets the power in 4 levels. Up to three shots. Any action except Q ends the stance."),
                        new SkillText("マイントラップ", "照準の方向へ地雷を撃つ。地形や相手に付着し、もう一度押すと爆発する。", "爆発後")
                            .English("MINE TRAP", "Lob a mine toward your aim. It sticks to terrain and characters. Press again to detonate it.", "after it detonates"),
                        new SkillText("メーデー", "ヘリコプターで離脱し、ステージ内の選んだ場所へ移動する。移動中は攻撃を受けない。")
                            .English("MAYDAY", "A helicopter carries you to any open spot you choose on the stage. You cannot be hit on the way."));
                    character.SetCostume(CharacterCostume.Juggernaut);
                    // キャラクター選択の色とロゴの動き（D-89 の C2・C3・C14）。
                    character.SetSelectLook(CharacterLogoPainter.JuggernautColor, LogoMotion.Recoil);
                    break;
            }
        }
    }
}
