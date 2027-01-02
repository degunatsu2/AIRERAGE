using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Profile
{
    /// <summary>プレイヤーの札の模様の形（L-2。CardPatterns が数式で描く）。</summary>
    public enum CardPatternShape : byte
    {
        Plain = 0,
        Stripes = 1,
        Chevrons = 2,
        Dots = 3,
        Grid = 4,
        Hex = 5,
        Waves = 6,
        Zigzag = 7,
        Checker = 8,
        Circuit = 9,
        Stars = 10,
        Rays = 11,
        Coins = 12,
        // ショップの模様（L-4。T10-28）。
        Seigaiha = 13,
        Sakura = 14,
        Plaid = 15,
        Triangles = 16,
    }

    /// <summary>称号 1 つ（L-2。実績と熟練度の報酬）。</summary>
    public sealed class TitleDef
    {
        public readonly string Key;
        public readonly string En;
        public readonly string Ja;

        public TitleDef(string key, string en, string ja)
        {
            Key = key;
            En = en;
            Ja = ja;
        }
    }

    /// <summary>札の模様 1 つ（L-2）。地の色と模様の色（試合の札・待機所では、札の色の上に模様の色だけを薄く重ねる）。</summary>
    public sealed class PatternDef
    {
        public readonly string Key;
        public readonly string NameEn;
        public readonly string NameJa;
        public readonly CardPatternShape Shape;

        /// <summary>地の色（0xRRGGBB）。</summary>
        public readonly int Base;

        /// <summary>模様の色（0xRRGGBB）。</summary>
        public readonly int Ink;

        /// <summary>熟練度の模様のキャラクター（CharacterConfigAsset の名前。なければ空）。</summary>
        public readonly string Character;

        public PatternDef(string key, string nameEn, string nameJa, CardPatternShape shape, int baseColor, int ink, string character = "")
        {
            Key = key;
            NameEn = nameEn;
            NameJa = nameJa;
            Shape = shape;
            Base = baseColor;
            Ink = ink;
            Character = character ?? string.Empty;
        }
    }

    /// <summary>
    /// 称号と札の模様の一覧（L-2。docs/23 T10-27）。ネットワーク対戦では、この一覧の番号で送る（版の指紋が同じ人どうししかつながらないので、
    /// 番号は同じ物を指す）。0 番は「称号なし」「無地」。プロフィールには鍵（文字）で残す（版が変わって番号がずれても読める）。
    /// </summary>
    public static class CardCatalog
    {
        public const string NoTitle = "";
        public const string PlainPattern = "pattern.plain";

        private static readonly List<TitleDef> TitleList = BuildTitles();
        private static readonly List<PatternDef> PatternList = BuildPatterns();

        public static IReadOnlyList<TitleDef> Titles => TitleList;

        public static IReadOnlyList<PatternDef> Patterns => PatternList;

        /// <summary>称号の番号（なければ 0 = 称号なし）。</summary>
        public static int TitleIndex(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return 0;
            }
            int index = TitleList.FindIndex(t => t.Key == key);
            return index < 0 ? 0 : index;
        }

        /// <summary>模様の番号（なければ 0 = 無地）。</summary>
        public static int PatternIndex(string key)
        {
            int index = string.IsNullOrEmpty(key) ? -1 : PatternList.FindIndex(p => p.Key == key);
            return index < 0 ? 0 : index;
        }

        public static TitleDef Title(int index)
        {
            return index > 0 && index < TitleList.Count ? TitleList[index] : TitleList[0];
        }

        public static TitleDef Title(string key)
        {
            return Title(TitleIndex(key));
        }

        public static PatternDef Pattern(int index)
        {
            return index > 0 && index < PatternList.Count ? PatternList[index] : PatternList[0];
        }

        public static PatternDef Pattern(string key)
        {
            return Pattern(PatternIndex(key));
        }

        private static List<TitleDef> BuildTitles()
        {
            var titles = new List<TitleDef>
            {
                new TitleDef(NoTitle, string.Empty, string.Empty),
                new TitleDef("title.rookie", "ROOKIE", "ルーキー"),
                new TitleDef("title.veteran", "VETERAN", "古参"),
                new TitleDef("title.winner", "WINNER", "勝者"),
                new TitleDef("title.conqueror", "CONQUEROR", "覇者"),
                new TitleDef("title.untouchable", "UNTOUCHABLE", "無傷の勝者"),
                new TitleDef("title.teamplayer", "TEAM PLAYER", "チームの要"),
                new TitleDef("title.survivor", "LAST ONE STANDING", "最後の1人"),
                new TitleDef("title.botbuster", "BOT BUSTER", "CPUキラー"),
                new TitleDef("title.mvp", "MVP", "MVP"),
                new TitleDef("title.destroyer", "DESTROYER", "破壊者"),
                new TitleDef("title.hattrick", "HAT TRICK", "ハットトリック"),
                new TitleDef("title.combomaster", "COMBO MASTER", "コンボの達人"),
                new TitleDef("title.ironwall", "IRON WALL", "鉄壁"),
                new TitleDef("title.speedstar", "SPEED STAR", "スピードスター"),
                new TitleDef("title.wirewalker", "WIRE WALKER", "ワイヤーウォーカー"),
                new TitleDef("title.tycoon", "TYCOON", "大富豪"),
                new TitleDef("title.magnate", "MAGNATE", "財界の大物"),
                new TitleDef("title.allrounder", "ALL-ROUNDER", "オールラウンダー"),
                new TitleDef("title.speedrunner", "SPEEDRUNNER", "タイムアタッカー"),
                new TitleDef("title.finisher", "FINISHER", "仕留め屋"),
                new TitleDef("title.sharpeye", "SHARP EYE", "見切り"),
                new TitleDef("title.skydancer", "SKY DANCER", "空の舞い手"),
                new TitleDef("title.skyborn", "SKYBORN", "天空の住人"),
                new TitleDef("title.devoted", "DEVOTED", "一途"),
                new TitleDef("title.legend", "LEGEND", "レジェンド"),
            };
            // 熟練度の称号（キャラクターごとに 4 段階。Overwatch のヒーローの称号の段階と同じ考え方）。
            foreach (Mastery.Epithet epithet in Mastery.Epithets)
            {
                for (int tier = 1; tier <= Mastery.TitleLevels.Length; tier++)
                {
                    titles.Add(new TitleDef(Mastery.TitleKey(epithet.Character, tier), Mastery.TierEnglish(tier, epithet.En),
                        Mastery.TierJapanese(tier, epithet.Ja)));
                }
            }
            // ショップの称号（L-4。ShopCatalog。番号はネットワーク対戦で送るので、足すときはいつも最後に）。
            titles.Add(new TitleDef("title.shop.skypirate", "SKY PIRATE", "空賊"));
            titles.Add(new TitleDef("title.shop.coincollector", "COIN COLLECTOR", "コイン収集家"));
            titles.Add(new TitleDef("title.shop.daredevil", "DAREDEVIL", "命知らず"));
            titles.Add(new TitleDef("title.shop.wireaddict", "WIRE ADDICT", "ワイヤー中毒"));
            titles.Add(new TitleDef("title.shop.nightowl", "NIGHT OWL", "夜更かし"));
            titles.Add(new TitleDef("title.shop.showboat", "SHOWBOAT", "目立ちたがり"));
            titles.Add(new TitleDef("title.shop.gentlesoul", "GENTLE SOUL", "紳士"));
            titles.Add(new TitleDef("title.shop.underdog", "UNDERDOG", "下克上"));
            return titles;
        }

        /// <summary>称号の表示の名前（言語の設定に合わせる。称号なしは空）。</summary>
        public static string TitleText(TitleDef title, bool japanese)
        {
            if (title == null || string.IsNullOrEmpty(title.Key))
            {
                return string.Empty;
            }
            return japanese && !string.IsNullOrEmpty(title.Ja) ? title.Ja : title.En;
        }

        /// <summary>模様の表示の名前。熟練度の模様はキャラクターの二つ名に「の模様」をつけずにそのまま。</summary>
        public static string PatternText(PatternDef pattern, bool japanese)
        {
            if (pattern == null)
            {
                return string.Empty;
            }
            return japanese && !string.IsNullOrEmpty(pattern.NameJa) ? pattern.NameJa : pattern.NameEn;
        }

        private static PatternDef MasteryPattern(string character, CardPatternShape shape, int baseColor, int ink)
        {
            Mastery.TryEpithet(character, out Mastery.Epithet epithet);
            return new PatternDef(Mastery.PatternKey(character), epithet.En ?? character, epithet.Ja ?? character, shape, baseColor, ink, character);
        }

        private static List<PatternDef> BuildPatterns()
        {
            var patterns = new List<PatternDef>
            {
                new PatternDef(PlainPattern, "PLAIN", "無地", CardPatternShape.Plain, 0x2A2C43, 0x3A3D5C),
                new PatternDef("pattern.stripes", "SLASH", "斜線", CardPatternShape.Stripes, 0x1F6FD1, 0x63B4FF),
                new PatternDef("pattern.chevrons", "CHEVRON", "山形", CardPatternShape.Chevrons, 0x0F8A7A, 0x4FE3C1),
                new PatternDef("pattern.rays", "SUNBURST", "光芒", CardPatternShape.Rays, 0xC9861A, 0xFFD45C),
                new PatternDef("pattern.zigzag", "THUNDER", "稲妻", CardPatternShape.Zigzag, 0x6A2BC2, 0xFFE14D),
                new PatternDef("pattern.grid", "GRID", "格子", CardPatternShape.Grid, 0x22313F, 0x00D2FF),
                new PatternDef("pattern.dots", "HALFTONE", "網点", CardPatternShape.Dots, 0xD63A6B, 0xFFB3CB),
                new PatternDef("pattern.waves", "SLIPSTREAM", "気流", CardPatternShape.Waves, 0x0C3B7A, 0x7FE7FF),
                new PatternDef("pattern.coins", "GOLD RUSH", "金貨", CardPatternShape.Coins, 0x7A4A0E, 0xFFC93C),
                new PatternDef("pattern.hex", "HONEYCOMB", "六角", CardPatternShape.Hex, 0x2E7D32, 0xB9F6CA),
                new PatternDef("pattern.circuit", "CIRCUIT", "回路", CardPatternShape.Circuit, 0x102A2E, 0x3DFFB0),
                new PatternDef("pattern.stars", "STARFIELD", "星空", CardPatternShape.Stars, 0x141A3C, 0xFFFFFF),
                new PatternDef("pattern.checker", "CHECKER", "市松", CardPatternShape.Checker, 0x37474F, 0xECEFF1),
            };
            // 熟練度の模様（キャラクターごと。そのキャラクターらしい形を、イメージカラーで）。
            patterns.Add(MasteryPattern("DefaultCharacter", CardPatternShape.Stripes, 0x26324A, 0xDBE8FF));
            patterns.Add(MasteryPattern("RiskTaker", CardPatternShape.Coins, 0x4A3A08, 0xFFD626));
            patterns.Add(MasteryPattern("StormRunner", CardPatternShape.Waves, 0x1E3A12, 0xADFF33));
            patterns.Add(MasteryPattern("SpaceTraveler", CardPatternShape.Stars, 0x1A0F3A, 0xA866FF));
            patterns.Add(MasteryPattern("PastryChef", CardPatternShape.Dots, 0x4A1F30, 0xFFB8D1));
            patterns.Add(MasteryPattern("Solderer", CardPatternShape.Zigzag, 0x0E2B3A, 0x5CE0FF));
            patterns.Add(MasteryPattern("Thief", CardPatternShape.Checker, 0x2E1D0E, 0xBD783D));
            patterns.Add(MasteryPattern("Juggernaut", CardPatternShape.Hex, 0x1F2A12, 0x80A34D));
            // ショップの模様（L-4。ShopCatalog。番号はネットワーク対戦で送るので、足すときはいつも最後に）。
            patterns.Add(new PatternDef("pattern.shop.seigaiha", "SEIGAIHA", "青海波", CardPatternShape.Seigaiha, 0x0B2E4F, 0x6FD3FF));
            patterns.Add(new PatternDef("pattern.shop.sakura", "SAKURA", "桜吹雪", CardPatternShape.Sakura, 0x4A1838, 0xFFB7D5));
            patterns.Add(new PatternDef("pattern.shop.tartan", "TARTAN", "タータン", CardPatternShape.Plaid, 0x5A1010, 0xFFC24A));
            patterns.Add(new PatternDef("pattern.shop.prism", "PRISM", "プリズム", CardPatternShape.Triangles, 0x1B1446, 0x9D8CFF));
            patterns.Add(new PatternDef("pattern.shop.neon", "NEON GRID", "ネオン格子", CardPatternShape.Grid, 0x1A0B2E, 0xFF3DF2));
            patterns.Add(new PatternDef("pattern.shop.aurora", "AURORA", "オーロラ", CardPatternShape.Waves, 0x0B1E2E, 0x7CFFB2));
            patterns.Add(new PatternDef("pattern.shop.magma", "MAGMA", "マグマ", CardPatternShape.Zigzag, 0x2A0A05, 0xFF5A1F));
            patterns.Add(new PatternDef("pattern.shop.carbon", "CARBON", "カーボン", CardPatternShape.Checker, 0x141414, 0x6A6A6A));
            patterns.Add(new PatternDef("pattern.shop.matrix", "MATRIX", "電脳", CardPatternShape.Circuit, 0x031A0A, 0x00FF66));
            patterns.Add(new PatternDef("pattern.shop.solar", "SOLAR FLARE", "太陽", CardPatternShape.Rays, 0x3A1400, 0xFF9E1F));
            return patterns;
        }
    }

    /// <summary>
    /// 人に見せる札（L-2）: 称号と模様の番号（CardCatalog の番号。ネットワーク対戦で送る形）。自分の分はプロフィールの選んだ物から作る。
    /// </summary>
    public readonly struct PlayerCard : IEquatable<PlayerCard>
    {
        public readonly ushort Title;
        public readonly byte Pattern;

        public PlayerCard(int title, int pattern)
        {
            Title = (ushort)(title > 0 && title < CardCatalog.Titles.Count ? title : 0);
            Pattern = (byte)(pattern > 0 && pattern < CardCatalog.Patterns.Count && pattern <= byte.MaxValue ? pattern : 0);
        }

        /// <summary>称号も模様もない札。</summary>
        public static PlayerCard None => default;

        public bool IsEmpty => Title == 0 && Pattern == 0;

        public TitleDef TitleDef => CardCatalog.Title(Title);

        public PatternDef PatternDef => CardCatalog.Pattern(Pattern);

        /// <summary>プロフィールで選んでいる札（持っていない物は外す）。</summary>
        public static PlayerCard Of(PlayerProfile profile)
        {
            if (profile == null)
            {
                return None;
            }
            string title = profile.Owns(profile.Title) ? profile.Title : CardCatalog.NoTitle;
            string pattern = profile.Owns(profile.Pattern) ? profile.Pattern : CardCatalog.PlainPattern;
            return new PlayerCard(CardCatalog.TitleIndex(title), CardCatalog.PatternIndex(pattern));
        }

        public bool Equals(PlayerCard other)
        {
            return Title == other.Title && Pattern == other.Pattern;
        }

        public override bool Equals(object obj)
        {
            return obj is PlayerCard other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Title * 397 ^ Pattern;
        }

        public override string ToString()
        {
            return $"card(title {Title}, pattern {Pattern})";
        }
    }
}
