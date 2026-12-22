using Airerage.Core.Items;
using Airerage.Runtime.Settings;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// アイテムの名前と効果の説明（ユーザーの案。docs/20_item_plan.md）。オプションの LANGUAGE に合わせて日本語か英語にする（Loc）。
    /// 数はアイテムの値（ItemTuning の初めの値）に合わせて書く。
    /// </summary>
    public static class ItemTexts
    {
        /// <summary>アイテム id の名前（なしは空）。</summary>
        public static string Name(ItemId id)
        {
            switch (id)
            {
                case ItemId.QuickBooster:
                    return Loc.T("QUICK BOOSTER", "クイックブースター");
                case ItemId.EnergyBooster:
                    return Loc.T("ENERGY BOOSTER", "エナジーブースター");
                case ItemId.UltimateBooster:
                    return Loc.T("ULTIMATE BOOSTER", "アルティメットブースター");
                case ItemId.QuickBoosterEx:
                    return Loc.T("QUICK BOOSTER EX", "クイックブースター極");
                case ItemId.EnergyBoosterEx:
                    return Loc.T("ENERGY BOOSTER EX", "エナジーブースター極");
                case ItemId.UltimateBoosterEx:
                    return Loc.T("ULTIMATE BOOSTER EX", "アルティメットブースター極");
                case ItemId.PhotonShield:
                    return Loc.T("PHOTON SHIELD", "光子の盾");
                case ItemId.MagazineMagazine:
                    return Loc.T("MAGAZINE MAGAZINE", "マガジンマガジン");
                case ItemId.GreenBanana:
                    return Loc.T("GREEN BANANA", "グリーンバナナ");
                case ItemId.DiamondDumbbell:
                    return Loc.T("DIAMOND DUMBBELL", "ダイアモンドアレイ");
                case ItemId.EnergyShot:
                    return Loc.T("ENERGY SHOT", "エネルギーショット");
                case ItemId.Yaguraotoshi:
                    return Loc.T("YAGURAOTOSHI", "名刀『櫓落とし』");
                case ItemId.EarBone:
                    return Loc.T("EAR BONE", "イヤーボーン");
                case ItemId.IcarusWing:
                    return Loc.T("ICARUS WING", "イカロスウイング");
                case ItemId.SandstoneBall:
                    return Loc.T("SANDSTONE BALL", "砂岩ボール");
                case ItemId.SkyBoots:
                    return Loc.T("SKY BOOTS", "スカイブーツ");
                case ItemId.GoldMagnet:
                    return Loc.T("GOLD MAGNET", "ゴールドマグネット");
                case ItemId.VaultKey:
                    return Loc.T("VAULT KEY", "金庫の鍵");
                case ItemId.IronBoots:
                    return Loc.T("IRON BOOTS", "鉄の長靴");
                case ItemId.SteelWire:
                    return Loc.T("STEEL WIRE", "鋼のワイヤー");
                case ItemId.LongHook:
                    return Loc.T("LONG HOOK", "ロングフック");
                case ItemId.SpareBattery:
                    return Loc.T("SPARE BATTERY", "予備電池");
                case ItemId.GoldBell:
                    return Loc.T("GOLD BELL", "金の鈴");
                case ItemId.PhoenixFeather:
                    return Loc.T("PHOENIX FEATHER", "不死鳥の羽根");
                case ItemId.AdversityCharm:
                    return Loc.T("ADVERSITY CHARM", "逆境のお守り");
                case ItemId.SpikeSoles:
                    return Loc.T("SPIKE SOLES", "スパイクの靴底");
                case ItemId.FeatherHat:
                    return Loc.T("FEATHER HAT", "羽毛の帽子");
                case ItemId.GrappleBomb:
                    return Loc.T("GRAPPLE BOMB", "グラップリングボム");
                case ItemId.Reflector:
                    return Loc.T("REFLECTOR", "反射板");
                case ItemId.FoldingPlatform:
                    return Loc.T("FOLDING PLATFORM", "折りたたみの足場");
                case ItemId.BigMagnet:
                    return Loc.T("BIG MAGNET", "大きな磁石");
                case ItemId.ReturnRemote:
                    return Loc.T("RETURN REMOTE", "帰還のリモコン");
                case ItemId.Hourglass:
                    return Loc.T("HOURGLASS", "砂時計");
                case ItemId.ChainHook:
                    return Loc.T("CHAIN HOOK", "チェーンフック");
                case ItemId.BubbleBarrier:
                    return Loc.T("BUBBLE BARRIER", "シャボンのバリア");
                case ItemId.PocketRocket:
                    return Loc.T("POCKET ROCKET", "ポケットロケット");
                case ItemId.PocketTrampoline:
                    return Loc.T("POCKET TRAMPOLINE", "携帯トランポリン");
                case ItemId.DecoyDoll:
                    return Loc.T("DECOY BOMB", "身代わり爆弾");
                case ItemId.BottledThunder:
                    return Loc.T("BOTTLED THUNDER", "瓶詰めの雷雲");
                case ItemId.BankSeal:
                    return Loc.T("BANK SEAL", "確定の印鑑");
                default:
                    return string.Empty;
            }
        }

        /// <summary>パッシブかアクティブか（と、アクティブのクールタイム）の短い札。</summary>
        public static string Kind(ItemId id)
        {
            if (!ItemCatalog.IsValid(id))
            {
                return string.Empty;
            }
            if (!ItemCatalog.IsActive(id))
            {
                return Loc.T("PASSIVE", "パッシブ");
            }
            int seconds = new ItemTuning().CooldownOf(id) / 60;
            return Loc.T($"ACTIVE  CT {seconds}s", $"アクティブ　CT {seconds}秒");
        }

        /// <summary>アイテム id の効果の説明（なしは空）。</summary>
        public static string Description(ItemId id)
        {
            switch (id)
            {
                case ItemId.QuickBooster:
                    return Loc.T("Q cooldown -20%", "Q のクールタイム -20%");
                case ItemId.EnergyBooster:
                    return Loc.T("E cooldown -20%", "E のクールタイム -20%");
                case ItemId.UltimateBooster:
                    return Loc.T("R gauge cost -20%", "R の消費ゲージ -20%");
                case ItemId.QuickBoosterEx:
                    return Loc.T("Q cooldown -40%, E cooldown +20%", "Q のクールタイム -40%、E のクールタイム +20%");
                case ItemId.EnergyBoosterEx:
                    return Loc.T("E cooldown -40%, Q cooldown +20%", "E のクールタイム -40%、Q のクールタイム +20%");
                case ItemId.UltimateBoosterEx:
                    return Loc.T("R gauge cost -40%, but Q and E cooldowns +10% each.",
                        "R の消費ゲージ -40%、Q と E のクールタイム +10%");
                case ItemId.PhotonShield:
                    return Loc.T("Guard cooldown -20%", "ガードのクールタイム -20%");
                case ItemId.MagazineMagazine:
                    return Loc.T("Projectile skills and items: +1 stack", "投射物の技とアイテムのスタック数 +1");
                case ItemId.GreenBanana:
                    return Loc.T("Placed skills and items: size x1.5", "設置物の技とアイテムの大きさ 1.5倍");
                case ItemId.DiamondDumbbell:
                    return Loc.T("Direct-hit skills and items: damage x1.5", "直接攻撃の技とアイテムの威力 1.5倍");
                case ItemId.EnergyShot:
                    return Loc.T("Fires a bolt toward your aim. Damage 10.",
                        "照準の方向へ光弾を撃つ。威力10。");
                case ItemId.Yaguraotoshi:
                    return Loc.T("Three slashes (5 each), then a dash slash after a 0.5 s cast. The dash deals 30 and is FATAL.",
                        "照準の方向へ3回斬り（威力5）、0.5秒の詠唱後に突進して斬る（威力30）。突進は FATAL になる。");
                case ItemId.EarBone:
                    return Loc.T("After a 0.2 s cast, wind pushes away everything around you. No damage.",
                        "0.2秒の詠唱後、周囲の相手と物を風で押し出す。ダメージはない。");
                case ItemId.IcarusWing:
                    return Loc.T("After a 0.2 s cast, fly freely for 1 s.",
                        "0.2秒の詠唱後、1秒間空中を自由に移動できる。");
                case ItemId.SandstoneBall:
                    return Loc.T("Places a sandstone ball. Attack it to launch it. The faster it moves, the more damage it deals. Lasts 5 s.",
                        "砂岩のボールを置く。攻撃すると飛び、速いほど威力が上がる。5秒で消滅し、その後クールタイムに入る。");
                case ItemId.SkyBoots:
                    return Loc.T("Air jumps +1",
                        "空中ジャンプ +1回");
                case ItemId.GoldMagnet:
                    return Loc.T("Coin pickup range x2",
                        "コインを拾う範囲 2倍");
                case ItemId.VaultKey:
                    return Loc.T("Banking bonus: +10% coins",
                        "拠点で確定する枚数 +10%");
                case ItemId.IronBoots:
                    return Loc.T("Knockback taken -20%, gravity +30%",
                        "受ける吹き飛び -20%、重力 +30%");
                case ItemId.SteelWire:
                    return Loc.T("Wire cancel cooldown -50%",
                        "ワイヤーキャンセルのクールタイム -50%");
                case ItemId.LongHook:
                    return Loc.T("Wire range +25%",
                        "ワイヤーの射程 +25%");
                case ItemId.SpareBattery:
                    return Loc.T("Gauge from attacks +25%",
                        "攻撃で得るゲージ +25%");
                case ItemId.GoldBell:
                    return Loc.T("Just Guard window x1.5",
                        "ジャストガードの受付時間 1.5倍");
                case ItemId.PhoenixFeather:
                    return Loc.T("Respawn time -1 s, coins dropped on KO -50%",
                        "復帰までの時間 -1秒、撃破時に落とすコイン -50%");
                case ItemId.AdversityCharm:
                    return Loc.T("While in last place: damage, gauge and coins +20%. Always: damage and knockback taken x1.5, and a KO drops all held coins.",
                        "最下位の間、威力・ゲージ・獲得コイン +20%。順位に関係なく、受けるダメージと吹き飛びは1.5倍、撃破時は所持コインをすべて落とす。");
                case ItemId.SpikeSoles:
                    return Loc.T("Wall cling +2 s, no slipping on ice. The wall you cling to freezes for 10 s and freezes opponents for 1 s.",
                        "壁の張り付き +2秒、氷の上で滑らない。張り付いた壁は10秒間凍り、触れた相手は1秒間凍結する。");
                case ItemId.FeatherHat:
                    return Loc.T("Gravity -30%, knockback taken +20%",
                        "重力 -30%、受ける吹き飛び +20%");
                case ItemId.GrappleBomb:
                    return Loc.T("Throws a sticky bomb toward your aim. Explodes after 1.5 s. Damage 15.",
                        "照準の方向へ爆弾を投げる。地形や相手に付着し、1.5秒後に爆発する。威力15。");
                case ItemId.Reflector:
                    return Loc.T("Reflects projectiles from the front for 1 s.",
                        "1秒間、正面からの投射物を跳ね返す。");
                case ItemId.FoldingPlatform:
                    return Loc.T("Places a platform toward your aim for 4 s. Wires attach to it.",
                        "照準の方向に足場を置く。4秒で消滅する。ワイヤーを接続できる。");
                case ItemId.BigMagnet:
                    return Loc.T("Pulls in coins within 8 m for 3 s.",
                        "3秒間、半径8m以内のコインを引き寄せる。");
                case ItemId.ReturnRemote:
                    return Loc.T("Marks your position. Use again within 10 s to return to it.",
                        "現在地に印を付ける。10秒以内にもう一度使うと、印の位置へ戻る。");
                case ItemId.Hourglass:
                    return Loc.T("After a 0.3 s cast, slows opponents within 5 m by half for 1.5 s.",
                        "0.3秒の詠唱後、半径5m以内の相手を1.5秒間、半分の速さにする。");
                case ItemId.ChainHook:
                    return Loc.T("Throws a chain toward your aim and pulls in the opponent it hits. Damage 3.",
                        "照準の方向へ鎖を飛ばし、当たった相手を引き寄せる。威力3。");
                case ItemId.BubbleBarrier:
                    return Loc.T("Blocks one hit within 3 s.",
                        "3秒間、攻撃を1回だけ無効にする。");
                case ItemId.PocketRocket:
                    return Loc.T("Rushes toward your aim for 0.4 s. No damage.",
                        "照準の方向へ0.4秒間、高速で移動する。ダメージはない。");
                case ItemId.PocketTrampoline:
                    return Loc.T("Places a jump pad at your feet for 5 s. Opponents can use it too.",
                        "足元にジャンプ台を置く。5秒で消滅する。相手も使用できる。");
                case ItemId.DecoyDoll:
                    return Loc.T("Places a bomb that absorbs damage, including yours, and gains power from it. Explodes after 5 s, 3 hits, or when used again.",
                        "攻撃を受けるほど威力が上がる爆弾を置く。自分の攻撃も有効。5秒後、3回被弾、再使用のいずれかで爆発し、その後クールタイムに入る。");
                case ItemId.BottledThunder:
                    return Loc.T("Creates a thundercloud toward your aim for 3 s. Strikes 3 times, shocking opponents below. Damage 2 each.",
                        "照準の先に雷雲を3秒間出し、下の相手へ3回落雷する。当たると感電する。威力は各2。");
                case ItemId.BankSeal:
                    return Loc.T("After a 2 s cast, banks half of your held coins anywhere. Canceled if you are hit.",
                        "2秒の詠唱後、所持コインの半分をその場で確定する。詠唱中に攻撃を受けると中断する。");
                default:
                    return string.Empty;
            }
        }
    }
}
