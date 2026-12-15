using System;
using Airerage.Core.Match;
using UnityEngine;

namespace Airerage.Runtime.Settings
{
    /// <summary>
    /// カスタムルール（M-1）とステージの危険の ON/OFF（M-2）のプリセット（docs/23_quality_up_plan.md 6.5）。オプションの RULES のページで選んで
    /// 変え、ローカル対戦・シングルモード・ネットワーク対戦のホストの試合に入れる（トレーニングは今のまま）。
    /// - プリセットは STANDARD（今の遊び方。変えられない）と CUSTOM 1〜3（自由に変えて保存）。手本はスマブラ SP のルールのプリセット
    ///   （名前つきで保存して選ぶ）と Brawlhalla のカスタムの部屋のルール（部屋の主が決める）。
    /// - STANDARD のときは試合のルールに何もしない（シーンの値のまま。今までと同じ試合になる）。
    /// - 保存は PlayerPrefs（GameSettings と同じ。CUSTOM の値は JSON）。
    /// </summary>
    public sealed class RuleSettings
    {
        /// <summary>プリセットの数（STANDARD と CUSTOM 1〜3）。</summary>
        public const int PresetCount = 4;

        private const string PresetKey = "Rules.Preset";
        private const string CustomKeyPrefix = "Rules.Custom";

        private readonly CustomRules[] _custom = new CustomRules[PresetCount];

        /// <summary>選んでいるプリセット（0 が STANDARD、1〜3 が CUSTOM 1〜3）。</summary>
        public int Preset { get; private set; }

        /// <summary>選んでいるプリセットの値（STANDARD なら今の遊び方の値）。</summary>
        public CustomRules Active => Values(Preset);

        /// <summary>選んでいるのが STANDARD か（値を変えられない）。</summary>
        public bool IsStandard => Preset == 0;

        /// <summary>プリセットの名前。</summary>
        public static string NameOf(int preset)
        {
            return preset <= 0 ? "STANDARD" : $"CUSTOM {preset}";
        }

        /// <summary>プリセット preset の値（写し）。</summary>
        public CustomRules Values(int preset)
        {
            return preset <= 0 || preset >= PresetCount ? CustomRules.Standard : _custom[preset].Clone();
        }

        /// <summary>保存した設定を読む（保存していない・読めないプリセットは今の遊び方の値。範囲の外の値は直す）。</summary>
        public static RuleSettings Load()
        {
            var settings = new RuleSettings { Preset = Mathf.Clamp(PlayerPrefs.GetInt(PresetKey, 0), 0, PresetCount - 1) };
            for (int p = 1; p < PresetCount; p++)
            {
                settings._custom[p] = ReadCustom(p);
            }
            return settings;
        }

        /// <summary>選ぶプリセットを変える（端から反対の端へ回る）。すぐに保存する。</summary>
        public void StepPreset(int delta)
        {
            Preset = ((Preset + delta) % PresetCount + PresetCount) % PresetCount;
            PlayerPrefs.SetInt(PresetKey, Preset);
            PlayerPrefs.Save();
        }

        /// <summary>選んでいる CUSTOM の項目 row を delta だけ変えて保存する（STANDARD なら何もしないで false）。</summary>
        public bool StepRow(int row, int delta)
        {
            if (IsStandard)
            {
                return false;
            }
            _custom[Preset].Step(row, delta);
            WriteCustom(Preset);
            return true;
        }

        /// <summary>選んでいる CUSTOM を今の遊び方の値に戻して保存する（STANDARD なら何もしない）。</summary>
        public void ResetPreset()
        {
            if (IsStandard)
            {
                return;
            }
            _custom[Preset] = CustomRules.Standard;
            WriteCustom(Preset);
        }

        /// <summary>
        /// 試合のルールに選んでいるプリセットを入れる（STANDARD なら何もしない。シーンの値のまま）。ローカル対戦・シングルモード・
        /// ネットワーク対戦のホストが、試合を始めるときに呼ぶ。
        /// </summary>
        public void ApplyTo(MatchRules rules)
        {
            if (!IsStandard)
            {
                Active.ApplyTo(rules);
            }
        }

        /// <summary>保存した設定を消す（テストで使う）。</summary>
        public static void DeleteSaved()
        {
            PlayerPrefs.DeleteKey(PresetKey);
            for (int p = 1; p < PresetCount; p++)
            {
                PlayerPrefs.DeleteKey(CustomKeyPrefix + p);
            }
            PlayerPrefs.Save();
        }

        private static CustomRules ReadCustom(int preset)
        {
            string json = PlayerPrefs.GetString(CustomKeyPrefix + preset, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return CustomRules.Standard;
            }
            try
            {
                var rules = CustomRules.Standard;
                JsonUtility.FromJsonOverwrite(json, rules);
                return rules.Normalized();
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning($"RuleSettings: {NameOf(preset)} の保存した値を読めないので、今の遊び方の値にします: {e.Message}");
                return CustomRules.Standard;
            }
        }

        private void WriteCustom(int preset)
        {
            PlayerPrefs.SetString(CustomKeyPrefix + preset, JsonUtility.ToJson(_custom[preset]));
            PlayerPrefs.Save();
        }
    }
}
