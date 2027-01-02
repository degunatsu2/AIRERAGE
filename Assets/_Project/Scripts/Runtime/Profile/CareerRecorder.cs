using System;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// 戦績（U-4）に数える試合を進める物（LocalMatchRunner・OnlineRunner）。CareerRecorder が、結果の画面が出たときに読む。
    /// </summary>
    public interface ICareerSource
    {
        /// <summary>戦績に数える、この PC の自分の番号（数えない試合は -1: 観戦・タイムアタック・CPU だけの試合）。</summary>
        int CareerPlayer { get; }

        /// <summary>試合の種類（VS CPU・LOCAL・NETWORK）。</summary>
        CareerMode CareerMode { get; }

        /// <summary>ステージ（StageDefinition.SceneName）。</summary>
        string CareerStage { get; }

        /// <summary>戦績を書くプロフィール（テストで一時的なフォルダにする）。</summary>
        ProfileStore CareerStore { get; }
    }

    /// <summary>
    /// 自分の戦績を数える（U-4。docs/23_quality_up_plan.md 6.15）: 結果の画面（MatchHud.ShowingResults）が出たときに 1 回だけ、結果の画面と同じ
    /// 順位（MatchHud.Ranking）・称号（MatchHud.Awards）と、試合の最後の状態・成績（U-3）から MatchSummary を作り、プロフィールに足す。
    /// - 数えない: 結果の画面まで進まなかった試合（途中で抜けた）・観戦・タイムアタック・CPU だけの試合（ICareerSource.CareerPlayer が -1）。
    /// - 再戦（結果の画面が消える）で次の試合を数えられるようにする。
    /// - 試合には一切関わらない（読むだけ。書くのはプロフィールのファイルだけ。保存に失敗しても試合は続く）。
    /// </summary>
    public sealed class CareerRecorder : MonoBehaviour
    {
        [Tooltip("試合を進める物（ISimulationFeed と ICareerSource。LocalMatchRunner・OnlineRunner）")]
        [SerializeField] private MonoBehaviour _source;
        [Tooltip("結果の画面（ShowingResults・Ranking・Awards を読む）")]
        [SerializeField] private MatchHud _hud;

        private ISimulationFeed _feed;
        private ICareerSource _career;
        private bool _recorded;

        /// <summary>最後に数えた試合（数えていなければ null。テスト用）。</summary>
        public MatchSummary LastRecorded { get; private set; }

        /// <summary>最後に数えた試合の熟練度と報酬（数えていなければ null。テスト用）。</summary>
        public MatchRewards LastRewards { get; private set; }

        /// <summary>試合を数えた。</summary>
        public event Action<MatchSummary> Recorded;

        private void Awake()
        {
            _feed = _source as ISimulationFeed;
            _career = _source as ICareerSource;
            if (_hud == null || _feed == null)
            {
                Debug.LogError($"{name}: 結果の画面か試合の読み取り口が設定されていません", this);
                enabled = false;
                return;
            }
            if (_career == null)
            {
                // 戦績に数えない試合のシーン（検証用のシーン・リプレイの再生）。
                enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (!_hud.ShowingResults)
            {
                _recorded = false;
                return;
            }
            if (_recorded)
            {
                return;
            }
            _recorded = true;
            Record();
        }

        private void Record()
        {
            int me = _career.CareerPlayer;
            MatchRules rules = _feed.Rules;
            int count = _feed.CharacterCount;
            if (me < 0 || me >= count || rules == null || rules.IsTimeAttack || _hud.Ranking == null)
            {
                return;
            }
            var states = new CharacterState[count];
            var stats = new PlayerStats[count];
            for (int i = 0; i < count; i++)
            {
                states[i] = _feed.GetState(i);
                stats[i] = _feed.StatsOf(i);
            }
            CharacterConfigAsset character = _feed.CharacterOf(me);
            MatchSummary summary = MatchSummary.From(states, stats, _hud.Ranking, _hud.Awards, me, _career.CareerMode, rules.IsMissions,
                _career.CareerStage, character != null ? character.name : string.Empty, PlayedTicks(rules, _feed.Match), DateTime.UtcNow);
            if (summary == null)
            {
                Debug.LogWarning($"{name}: 戦績に数える試合のまとめを作れませんでした（自分 {me}、{count} 人）", this);
                return;
            }
            // 戦績に足し、熟練度（L-3）・実績（L-1）の報酬を確かめる（docs/23 6.27）。知らせは App の RewardToastHud が出す。
            MatchRewards rewards = null;
            ProfileStore store = _career.CareerStore ?? ProfileStore.Default;
            string characterName = character != null ? character.DisplayName : string.Empty;
            store.Update(profile => rewards = ProfileRewards.RecordMatch(profile, summary, Tutorial.TutorialRecord.Completed, DateTime.UtcNow,
                characterName));
            if (rewards != null && rewards.Recorded)
            {
                LastRecorded = summary;
                LastRewards = rewards;
                Recorded?.Invoke(summary);
                if (rewards.Notices.Count > 0)
                {
                    RewardToastHud.Find().Show(rewards.Notices);
                }
            }
        }

        /// <summary>試合の時間（ティック）: 始まってから終わるまで（カウントダウンと結果の画面は入れない）。</summary>
        public static int PlayedTicks(MatchRules rules, in MatchState match)
        {
            int end = match.HasEnded ? match.EndTick : rules.HasTimeLimit ? rules.CountdownTicks + rules.DurationTicks : rules.CountdownTicks;
            return Math.Max(0, end - rules.CountdownTicks);
        }
    }
}
