using System;
using System.Collections.Generic;
using Airerage.Runtime.Presentation;

namespace Airerage.Runtime.Profile
{
    /// <summary>ショップの品の種類（L-4）。</summary>
    public enum ShopKind
    {
        Pattern,
        Title,
        MenuMusic,
        Color,
    }

    /// <summary>
    /// ショップ（L-4。docs/23 6.28）: ミッションでもらったポイントで、見た目だけのコレクションと交換する。品ぞろえはいつも同じ
    /// （入れ替わる品はない。「今買わないと消える」で急かさない）。値段は種類ごとに 1 つ【仮】。
    /// - 札の模様（ショップだけの物。CardCatalog の "pattern.shop." の物）、称号（"title.shop."）、メニューの曲（ステージの曲をタイトル・
    ///   メニューの曲にする。"music.menu.ステージのシーンの名前"）、キャラクターの色違い（V-14。T10-28b）。
    /// 交換は PlayerProfile.TrySpend（ポイントが足りない・持っている物は何も変えない）。
    /// </summary>
    public static class ShopCatalog
    {
        public const string PatternPrefix = "pattern.shop.";
        public const string TitlePrefix = "title.shop.";
        public const string MusicPrefix = "music.menu.";

        /// <summary>値段（ポイント。【仮】。ミッションを全部こなすと 1 日 600 P）。</summary>
        public const int PatternPrice = 800;
        public const int TitlePrice = 500;
        public const int MusicPrice = 300;
        public const int ColorPrice = 300;

        /// <summary>ショップの模様（CardCatalog の並び）。</summary>
        public static List<PatternDef> Patterns()
        {
            var list = new List<PatternDef>();
            foreach (PatternDef pattern in CardCatalog.Patterns)
            {
                if (pattern.Key.StartsWith(PatternPrefix, StringComparison.Ordinal))
                {
                    list.Add(pattern);
                }
            }
            return list;
        }

        /// <summary>ショップの称号（CardCatalog の並び）。</summary>
        public static List<TitleDef> Titles()
        {
            var list = new List<TitleDef>();
            foreach (TitleDef title in CardCatalog.Titles)
            {
                if (title.Key.StartsWith(TitlePrefix, StringComparison.Ordinal))
                {
                    list.Add(title);
                }
            }
            return list;
        }

        /// <summary>ステージ stageScene の曲をメニューの曲にする品の鍵。</summary>
        public static string MusicKey(string stageScene)
        {
            return MusicPrefix + (stageScene ?? string.Empty);
        }

        /// <summary>鍵 key がショップの品なら、その種類と値段。</summary>
        public static bool TryPrice(string key, out ShopKind kind, out int price)
        {
            kind = ShopKind.Pattern;
            price = 0;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }
            if (key.StartsWith(PatternPrefix, StringComparison.Ordinal) && CardCatalog.PatternIndex(key) > 0)
            {
                kind = ShopKind.Pattern;
                price = PatternPrice;
                return true;
            }
            if (key.StartsWith(TitlePrefix, StringComparison.Ordinal) && CardCatalog.TitleIndex(key) > 0)
            {
                kind = ShopKind.Title;
                price = TitlePrice;
                return true;
            }
            if (key.StartsWith(MusicPrefix, StringComparison.Ordinal) && key.Length > MusicPrefix.Length)
            {
                kind = ShopKind.MenuMusic;
                price = MusicPrice;
                return true;
            }
            if (CharacterPalettes.TryParseKey(key, out _, out _))
            {
                kind = ShopKind.Color;
                price = ColorPrice;
                return true;
            }
            return false;
        }

        /// <summary>key と交換する。ショップの品でない・ポイントが足りない・持っている、なら何も変えずに false。</summary>
        public static bool TryBuy(PlayerProfile profile, string key)
        {
            return profile != null && TryPrice(key, out _, out int price) && profile.TrySpend(price, key);
        }
    }
}
