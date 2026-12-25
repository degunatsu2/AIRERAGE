using System;
using System.Collections.Generic;
using System.Globalization;
using Airerage.Runtime.Data;
using Airerage.Runtime.Profile;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// キャラクターの色違い 1 つ（V-14。docs/23 6.28b）。衣装の部品の色を、色相・彩度・明度で別の色にする規則。
    /// 色のある部品（彩度 NeutralSaturation 以上）は、色相を回す（Shift）か、決まった色相へ寄せる（Target）。白・黒・灰色の部品は別の規則
    /// （明暗を反転する・暗くする・明るくする・薄く色を付ける）で、同じ色違いでも衣装のまとまりが崩れないようにする。
    /// </summary>
    public readonly struct CharacterPalette
    {
        public readonly string NameEn;
        public readonly string NameJa;
        /// <summary>色相を target へ寄せる（false なら hue だけ回す）。</summary>
        public readonly bool Target;
        public readonly float Hue;
        public readonly float SatScale;
        public readonly float SatAdd;
        public readonly float ValScale;
        public readonly float ValAdd;
        /// <summary>白・黒・灰色の部品の明度: value * NeutralValScale + NeutralValAdd（反転は負の倍率）。</summary>
        public readonly float NeutralValScale;
        public readonly float NeutralValAdd;
        /// <summary>白・黒・灰色の部品に付ける色（彩度 0 なら付けない）。</summary>
        public readonly float NeutralHue;
        public readonly float NeutralSat;

        public CharacterPalette(string nameEn, string nameJa, bool target, float hue, float satScale, float satAdd, float valScale, float valAdd,
            float neutralValScale, float neutralValAdd, float neutralHue, float neutralSat)
        {
            NameEn = nameEn;
            NameJa = nameJa;
            Target = target;
            Hue = hue;
            SatScale = satScale;
            SatAdd = satAdd;
            ValScale = valScale;
            ValAdd = valAdd;
            NeutralValScale = neutralValScale;
            NeutralValAdd = neutralValAdd;
            NeutralHue = neutralHue;
            NeutralSat = neutralSat;
        }

        // 役ごとの色 look から、部品の色の規則を作る（箱の衣装と戦車。どの部品がどの役かは分からないので、色のある部品は主な色か差し色の
        // 鮮やかな方の色相へ、白・黒・灰色の部品は look の黒と白の間へ移す）。元の部品の鮮やかさと明るさは、だいたい 0.8。
        internal CharacterPalette(string nameEn, string nameJa, CharacterLook look)
        {
            NameEn = nameEn;
            NameJa = nameJa;
            Color.RGBToHSV(look[ColorRole.Main], out float h, out float s, out float v);
            Color.RGBToHSV(look[ColorRole.Accent], out float accentH, out float accentS, out float accentV);
            if (accentS * accentV > s * v && s * v < 0.3f)
            {
                (h, s, v) = (accentH, accentS, accentV);
            }
            Color.RGBToHSV(look[ColorRole.Sub], out float subH, out float subS, out _);
            float dark = look[ColorRole.Dark].maxColorComponent;
            Target = true;
            Hue = h;
            SatScale = Mathf.Min(s / 0.8f, 1.25f);
            SatAdd = 0f;
            ValScale = Mathf.Min(v / 0.8f, 1.2f);
            ValAdd = 0f;
            NeutralValScale = look[ColorRole.Light].maxColorComponent - dark;
            NeutralValAdd = dark;
            NeutralHue = subH;
            NeutralSat = subS * 0.3f;
        }

        public string NameIn(bool japanese) => japanese ? NameJa : NameEn;
    }

    /// <summary>
    /// キャラクターの色違い（V-14。docs/23 6.28b）。どのキャラクターも 20 色: 0 番（いつもの色）と 1 番（同じキャラクター同士で見分ける対の色）は
    /// 初めから使え、2 番からはショップで交換する（キャラクターごと。鍵は "color.キャラクター.番号"）。
    /// - 人型の 3D モデルは、服・髪・目・肌・コアの色を役ごとに決めた表（CharacterLooks）で塗る。箱の衣装と戦車は、ここの規則（Apply）で塗る。
    /// - 色を変えるのは衣装の部品だけ（体の箱はプレイヤーの色のまま。だれかを見分ける色を変えない）。STANDARD は衣装がないので色違いはない【仮】。
    /// - 同じキャラクターで同じ色の人がいたら、後の人を別の色にする（Resolve。スマブラ・鉄拳のミラーマッチと同じ。まず対の色、次に空いている色）。
    /// 試合の状態にも入力にも入らない（表示だけ）。
    /// 手本: スト6・GGST の色（1・2 番は最初から、残りは遊んで解放）、Fantasy Strike の「1 番と 2 番の色は差が最大になるように」、スマブラの色替え。
    /// </summary>
    public static class CharacterPalettes
    {
        public const int Count = 20;

        /// <summary>初めから使える色の数（0 番と 1 番）。</summary>
        public const int FreeCount = 2;

        /// <summary>ショップの品の鍵の頭（"color.キャラクター.番号"）。</summary>
        public const string KeyPrefix = "color.";

        /// <summary>白・黒・灰色とみなす彩度。</summary>
        public const float NeutralSaturation = 0.18f;

        public static readonly CharacterPalette[] All =
        {
            new CharacterPalette("DEFAULT", "基本カラー", false, 0f, 1f, 0f, 1f, 0f, 1f, 0f, 0f, 0f),
            // 対の色: 色相を反対へ回し、白と黒を入れ替える（同じキャラクター同士でいちばん見分けやすい）。
            new CharacterPalette("RIVAL", "反転カラー", false, 0.5f, 1f, 0f, 1f, 0f, -0.8f, 0.92f, 0f, 0f),
            new CharacterPalette("MIDNIGHT", "真夜中", true, 0.63f, 0.85f, 0f, 0.55f, 0f, 0.45f, 0.04f, 0.63f, 0.35f),
            new CharacterPalette("SAKURA", "桜", true, 0.94f, 0.5f, 0.05f, 0.45f, 0.55f, 0.22f, 0.75f, 0.95f, 0.12f),
            new CharacterPalette("JADE", "翡翠", true, 0.44f, 1.05f, 0f, 0.92f, 0f, 1f, 0f, 0.44f, 0.08f),
            new CharacterPalette("INFERNO", "灼熱", true, 0.03f, 1.15f, 0.05f, 1f, 0f, 0.35f, 0f, 0.02f, 0.45f),
            FromLook(6, "LEMON POP", "レモンポップ"),
            FromLook(7, "MONOCHROME", "モノクローム"),
            FromLook(8, "ULTRAVIOLET", "ウルトラバイオレット"),
            FromLook(9, "TANGERINE", "タンジェリン"),
            FromLook(10, "ROYAL", "ロイヤル"),
            FromLook(11, "PHANTOM", "亡霊"),
            FromLook(12, "MINT CHOCO", "チョコミント"),
            FromLook(13, "GLACIER", "氷河"),
            FromLook(14, "DESERT", "砂漠"),
            FromLook(15, "NEON CITY", "ネオンシティ"),
            FromLook(16, "WINE", "ワイン"),
            FromLook(17, "RANGER", "レンジャー"),
            FromLook(18, "CHAMPAGNE", "シャンパンゴールド"),
            FromLook(19, "GRAVEYARD", "墓場"),
        };

        private static CharacterPalette FromLook(int palette, string nameEn, string nameJa)
        {
            return new CharacterPalette(nameEn, nameJa, CharacterLooks.All[palette]);
        }

        public static int Clamp(int palette)
        {
            return palette >= 0 && palette < Count ? palette : 0;
        }

        public static bool IsFree(int palette)
        {
            return palette >= 0 && palette < FreeCount;
        }

        /// <summary>衣装 costume に色違いがあるか（STANDARD は箱だけなのでない）。</summary>
        public static bool HasColors(CharacterCostume costume)
        {
            return costume != CharacterCostume.Standard;
        }

        /// <summary>役ごとの色の表（CharacterLooks）で塗る、人型の 3D モデルの衣装か。</summary>
        public static bool UsesLook(CharacterCostume costume)
        {
            return costume == CharacterCostume.StormRunner;
        }

        public static bool HasColors(CharacterConfigAsset character)
        {
            return character != null && HasColors(character.Costume);
        }

        /// <summary>色 color に色違い palette を当てる（透明度はそのまま）。</summary>
        public static Color Apply(Color color, int palette)
        {
            palette = Clamp(palette);
            if (palette == 0)
            {
                return color;
            }
            CharacterPalette p = All[palette];
            Color.RGBToHSV(color, out float h, out float s, out float v);
            if (s < NeutralSaturation)
            {
                v = Mathf.Clamp01(v * p.NeutralValScale + p.NeutralValAdd);
                if (p.NeutralSat > 0f)
                {
                    h = p.NeutralHue;
                    s = Mathf.Max(s, p.NeutralSat);
                }
            }
            else
            {
                h = p.Target ? p.Hue : Mathf.Repeat(h + p.Hue, 1f);
                s = Mathf.Clamp01(s * p.SatScale + p.SatAdd);
                v = Mathf.Clamp01(v * p.ValScale + p.ValAdd);
            }
            Color result = Color.HSVToRGB(h, s, v);
            result.a = color.a;
            return result;
        }

        /// <summary>ショップの品の鍵（2 番から）。</summary>
        public static string Key(string character, int palette)
        {
            return KeyPrefix + (character ?? string.Empty) + "." + palette.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>鍵 key が色違いの品なら、キャラクターと番号（初めから使える色は品ではない）。</summary>
        public static bool TryParseKey(string key, out string character, out int palette)
        {
            character = string.Empty;
            palette = 0;
            if (string.IsNullOrEmpty(key) || !key.StartsWith(KeyPrefix, StringComparison.Ordinal))
            {
                return false;
            }
            int dot = key.LastIndexOf('.');
            if (dot <= KeyPrefix.Length || !int.TryParse(key.Substring(dot + 1), NumberStyles.None, CultureInfo.InvariantCulture, out palette))
            {
                return false;
            }
            character = key.Substring(KeyPrefix.Length, dot - KeyPrefix.Length);
            return palette >= FreeCount && palette < Count && character.Length > 0;
        }

        /// <summary>profile がキャラクター character の色 palette を使えるか（0・1 番はいつでも）。</summary>
        public static bool Owns(PlayerProfile profile, string character, int palette)
        {
            if (palette < 0 || palette >= Count)
            {
                return false;
            }
            return IsFree(palette) || (profile != null && profile.Owns(Key(character, palette)));
        }

        /// <summary>使える色の中で、current から step（+1 / -1）進めた色（使える色が 1 つなら current のまま）。</summary>
        public static int Step(PlayerProfile profile, string character, int current, int step)
        {
            current = Clamp(current);
            if (step == 0)
            {
                return current;
            }
            int direction = step > 0 ? 1 : -1;
            for (int i = 1; i <= Count; i++)
            {
                int candidate = ((current + direction * i) % Count + Count) % Count;
                if (Owns(profile, character, candidate))
                {
                    return candidate;
                }
            }
            return current;
        }

        /// <summary>
        /// 同じキャラクターで同じ色の人がいないように、後ろの人の色を替える（試合に出る人の順。wanted は選んだ色）。替えるときは
        /// 対の色（1 番）、いつもの色（0 番）、2 番からの順で、まだ使われていない色。全部使われていたら選んだ色のまま。
        /// どの PC でも同じ結果（並びと選んだ色だけで決まる）。
        /// </summary>
        public static int[] Resolve(IReadOnlyList<string> characters, IReadOnlyList<int> wanted)
        {
            int count = characters?.Count ?? 0;
            var result = new int[count];
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                string character = characters[i] ?? string.Empty;
                int want = wanted != null && i < wanted.Count ? Clamp(wanted[i]) : 0;
                int chosen = want;
                if (used.Contains(character + "#" + want))
                {
                    foreach (int candidate in Fallbacks(want))
                    {
                        if (!used.Contains(character + "#" + candidate))
                        {
                            chosen = candidate;
                            break;
                        }
                    }
                }
                used.Add(character + "#" + chosen);
                result[i] = chosen;
            }
            return result;
        }

        private static IEnumerable<int> Fallbacks(int want)
        {
            yield return 1;
            yield return 0;
            for (int p = FreeCount; p < Count; p++)
            {
                yield return p;
            }
        }

        /// <summary>衣装 costume の、色違い palette での主な色（色の見本に並べる）。人型の 3D モデルは、髪・目・肌の色も出す。</summary>
        public static Color[] SwatchOf(CharacterCostume costume, int palette)
        {
            if (UsesLook(costume))
            {
                CharacterLook look = CharacterLooks.Of(palette);
                return new[] { look[ColorRole.Main], look[ColorRole.Accent], look[ColorRole.Sub], look[ColorRole.Hair], look[ColorRole.Eye], look[ColorRole.Skin] };
            }
            return Array.ConvertAll(SwatchOf(costume), color => Apply(color, palette));
        }

        /// <summary>衣装 costume の主な色（ショップとキャラクター選択の色の見本。CostumeBuilder の部品の色と同じ）。</summary>
        public static Color[] SwatchOf(CharacterCostume costume)
        {
            switch (costume)
            {
                case CharacterCostume.RiskTaker:
                    return new[] { new Color(1f, 0.78f, 0.16f), new Color(0.8f, 0.55f, 0.08f), new Color(0.16f, 0.09f, 0.05f), new Color(0.04f, 0.04f, 0.05f) };
                case CharacterCostume.StormRunner:
                    return new[] { new Color(0.03f, 0.86f, 0.8f), new Color(0.74f, 0.94f, 0.02f), new Color(0.13f, 0.2f, 0.35f), new Color(0.98f, 0.98f, 1f) };
                case CharacterCostume.SpaceTraveler:
                    return new[] { new Color(0.92f, 0.93f, 0.96f), new Color(0.35f, 0.8f, 1f), new Color(0.6f, 0.62f, 0.68f), new Color(0.75f, 0.77f, 0.82f) };
                case CharacterCostume.PastryChef:
                    return new[] { new Color(1f, 0.95f, 0.8f), new Color(1f, 0.6f, 0.68f), new Color(0.78f, 0.62f, 0.45f) };
                case CharacterCostume.Solderer:
                    return new[] { new Color(0.1f, 0.13f, 0.22f), new Color(0.36f, 0.88f, 1f), new Color(0.85f, 0.65f, 0.1f), new Color(1f, 0.7f, 0.15f) };
                case CharacterCostume.Thief:
                    return new[] { new Color(0.13f, 0.12f, 0.15f), new Color(0.72f, 0.12f, 0.12f), new Color(0.62f, 0.4f, 0.2f), new Color(0.36f, 0.22f, 0.1f) };
                case CharacterCostume.Juggernaut:
                    return new[] { new Color(0.37f, 0.47f, 0.23f), new Color(0.22f, 0.29f, 0.155f), new Color(0.3f, 0.3f, 0.28f), new Color(0.12f, 0.12f, 0.11f) };
                default:
                    return new Color[0];
            }
        }
    }
}
