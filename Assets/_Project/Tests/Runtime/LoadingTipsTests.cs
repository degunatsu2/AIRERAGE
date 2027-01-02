using System.Collections.Generic;
using System.Linq;
using Airerage.Runtime.Data;
using Airerage.Runtime.Flow;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// ロード中のヒント（docs/23 T10-20。A-8）: どのステージ・キャラクターにもヒントがあり、名前の書き間違いがない。選ぶときは行き先と
    /// 遊び方に合うものだけで、最近出したものを避ける。文は両方の言語でゲートの帯の 2 行に収まる。
    /// </summary>
    public sealed class LoadingTipsTests
    {
        private const string RosterPath = "Assets/_Project/Data/Characters/CharacterRoster.asset";
        private const string CatalogPath = "Assets/_Project/Data/Stages/StageCatalog.asset";

        // ゲートの帯の文の枠（FlowSceneBuilder.CreateLoadingTip の Body。少し狭くして余裕を見る）。
        private const float BodyWidth = 1000f;
        private const int BodySize = 28;
        private const int MaxLines = 2;

        private string _recentBefore;
        private bool _hadRecent;

        [SetUp]
        public void RememberRecent()
        {
            _hadRecent = PlayerPrefs.HasKey(LoadingTips.RecentKey);
            _recentBefore = PlayerPrefs.GetString(LoadingTips.RecentKey, string.Empty);
        }

        [TearDown]
        public void RestoreRecent()
        {
            if (_hadRecent)
            {
                PlayerPrefs.SetString(LoadingTips.RecentKey, _recentBefore);
            }
            else
            {
                PlayerPrefs.DeleteKey(LoadingTips.RecentKey);
            }
            PlayerPrefs.Save();
        }

        [Test]
        public void EveryStageAndCharacter_HasATip_AndEveryTipNamesARealOne()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<StageCatalog>(CatalogPath);
            var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(RosterPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(roster, Is.Not.Null);
            var stages = new HashSet<string>(catalog.Stages.Select(s => s.SceneName));
            var characters = new HashSet<string>();
            for (int i = 0; i < roster.Count; i++)
            {
                characters.Add(roster.Get(i).DisplayName);
            }
            foreach (string stage in stages)
            {
                Assert.That(LoadingTips.All.Any(t => t.Stage == stage), Is.True, $"ステージ {stage} のヒントがない");
            }
            foreach (string character in characters)
            {
                Assert.That(LoadingTips.All.Any(t => t.Character == character), Is.True, $"キャラクター {character} のヒントがない");
            }
            foreach (LoadingTip tip in LoadingTips.All)
            {
                if (!string.IsNullOrEmpty(tip.Stage))
                {
                    Assert.That(stages.Contains(tip.Stage), Is.True, $"{tip.Key} のステージ {tip.Stage} がない");
                }
                if (!string.IsNullOrEmpty(tip.Character))
                {
                    Assert.That(characters.Contains(tip.Character), Is.True, $"{tip.Key} のキャラクター {tip.Character} がいない");
                }
            }
            Assert.That(LoadingTips.All.Select(t => t.Key).Distinct().Count(), Is.EqualTo(LoadingTips.All.Count), "ヒントの鍵が重なっている");
            foreach (TipModes mode in new[] { TipModes.Match, TipModes.Training, TipModes.TimeAttack, TipModes.Tutorial })
            {
                Assert.That(LoadingTips.Candidates(mode, null, null), Is.Not.Empty, $"{mode} で出せるヒントがない");
            }
        }

        [Test]
        public void Pick_OnlyChoosesTipsForThatStageCharacterAndMode()
        {
            var random = new System.Random(7);
            for (int i = 0; i < 400; i++)
            {
                LoadingTip tip = LoadingTips.Pick(TipModes.TimeAttack, "Stage_Volcano", "THIEF", null, random);
                Assert.That(tip, Is.Not.Null);
                Assert.That(tip.Modes & TipModes.TimeAttack, Is.Not.EqualTo(TipModes.None), $"{tip.Key} はタイムアタックのヒントでない");
                Assert.That(string.IsNullOrEmpty(tip.Stage) || tip.Stage == "Stage_Volcano", Is.True, $"{tip.Key} はほかのステージのヒント");
                Assert.That(string.IsNullOrEmpty(tip.Character) || tip.Character == "THIEF", Is.True, $"{tip.Key} はほかのキャラクターのヒント");
            }
            // チュートリアルではチュートリアルのヒントだけ。
            Assert.That(LoadingTips.Pick(TipModes.Tutorial, "Stage_Athletic", "STANDARD", null, random).Key, Is.EqualTo("TutorialStart"));
            // 試合のルールのヒントはトレーニングで出さない（拠点の移動・時間の話）。
            Assert.That(LoadingTips.Candidates(TipModes.Training, "Stage_Athletic", "STANDARD").Any(t => t.Key == "BankMoves"), Is.False);
        }

        [Test]
        public void Pick_AvoidsRecentTips_UntilEveryTipIsRecent()
        {
            List<LoadingTip> candidates = LoadingTips.Candidates(TipModes.Match, "Stage_Lab", "SOLDERER");
            Assert.That(candidates.Count, Is.GreaterThan(2));
            var recent = new HashSet<string>(candidates.Select(t => t.Key));
            recent.Remove(candidates[1].Key);
            var random = new System.Random(3);
            for (int i = 0; i < 50; i++)
            {
                Assert.That(LoadingTips.Pick(TipModes.Match, "Stage_Lab", "SOLDERER", recent, random).Key, Is.EqualTo(candidates[1].Key));
            }
            recent.Add(candidates[1].Key);
            Assert.That(LoadingTips.Pick(TipModes.Match, "Stage_Lab", "SOLDERER", recent, random), Is.Not.Null, "全部が最近でも出す");

            PlayerPrefs.DeleteKey(LoadingTips.RecentKey);
            for (int i = 0; i < LoadingTips.RecentCount + 5; i++)
            {
                LoadingTips.Remember(LoadingTips.All[i].Key);
            }
            LoadingTips.Remember(LoadingTips.All[LoadingTips.RecentCount + 2].Key);
            List<string> saved = LoadingTips.LoadRecent();
            Assert.That(saved.Count, Is.EqualTo(LoadingTips.RecentCount));
            Assert.That(saved[saved.Count - 1], Is.EqualTo(LoadingTips.All[LoadingTips.RecentCount + 2].Key), "最後に出したものが最後");
            Assert.That(saved.Distinct().Count(), Is.EqualTo(saved.Count), "同じ鍵が 2 つある");
        }

        [Test]
        public void EveryTip_FitsInTwoLines_InBothLanguages()
        {
            var go = new GameObject("TipMeasure", typeof(RectTransform));
            try
            {
                var text = go.AddComponent<Text>();
                text.fontSize = BodySize;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                ((RectTransform)go.transform).sizeDelta = new Vector2(BodyWidth, 400f);
                foreach (LoadingTip tip in LoadingTips.All)
                {
                    foreach (bool japanese in new[] { false, true })
                    {
                        string value = tip.Text(japanese);
                        Assert.That(value, Is.Not.Empty, $"{tip.Key} の文が空");
                        text.font = japanese ? GameFonts.JapaneseBold : GameFonts.Japanese;
                        TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(BodyWidth, 400f));
                        var generator = new TextGenerator();
                        generator.Populate(value, settings);
                        Assert.That(generator.lineCount, Is.LessThanOrEqualTo(MaxLines),
                            $"{tip.Key}（{(japanese ? "日本語" : "英語")}）が {generator.lineCount} 行: {value}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
