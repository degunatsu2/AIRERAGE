using System;
using System.Collections.Generic;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Objects;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using UnityEngine;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// 表示と効果音のための、シミュレーションの状態の読み取り口。オフライン（SimulationRunner）とオンライン（OnlineRunner）の
    /// どちらでも、同じ表示（ComboHud）と効果音（CombatSoundEvents）を使えるようにする（docs/11_combat_plan.md T3-8）。
    /// 読むだけで、状態は書き換えられない。
    /// </summary>
    public interface ISimulationFeed
    {
        /// <summary>状態を読めるキャラクターの数（始まっていなければ 0）。番号はワールドの番号（CombatState.LastAttacker と同じ）。</summary>
        int CharacterCount { get; }

        /// <summary>この PC で操作しているキャラクターの番号（いなければ -1）。</summary>
        int LocalCharacter { get; }

        CharacterState GetState(int index);

        CharacterConfig GetConfig(int index);

        /// <summary>キャラクターのアセット（表示用の名前と技の絵。分からなければ null。docs/13 T5-5）。</summary>
        CharacterConfigAsset CharacterOf(int index);

        /// <summary>表示用の名前（"DUMMY 1"、"P2" など）。</summary>
        string LabelOf(int index);

        /// <summary>表示用の色（プレイヤーの色）。</summary>
        Color ColorOf(int index);

        /// <summary>これまでに進めたティック数（試合の段階と残り時間を、Rules から求めるのに使う）。</summary>
        int CurrentTick { get; }

        /// <summary>試合のルール（始まっていなければ null）。</summary>
        MatchRules Rules { get; }

        /// <summary>アディショナルタイムと勝者（docs/12 T4-8。始まっていなければ MatchState.None）。段階は MatchFlow.PhaseAt で求める。</summary>
        MatchState Match { get; }

        /// <summary>フィールドのコイン（始まっていなければ null）。</summary>
        CoinField Coins { get; }

        /// <summary>ワールドに置かれた物と投射物（始まっていなければ null。docs/13 T5-6）。</summary>
        WorldObjects Objects { get; }

        /// <summary>動く足場と扉（番号の順。始まっていなければ null。ユーザーの要望、2026-10-26）。</summary>
        IReadOnlyList<StagePlatform> Platforms { get; }

        /// <summary>ステージの仕掛け（赤外線とミサイル、ピッチャーマシン。ユーザーの要望、2026-10-26。表示が状態を読む）。試合がなければ null。</summary>
        IReadOnlyList<StageTrap> Traps { get; }

        /// <summary>扉の開き具合（始まっていなければ null）。</summary>
        StageState Stage { get; }

        /// <summary>ステージのギミック（SimWorld.Zones。THIEF が置いたギミックの元。始まっていなければ null）。</summary>
        IReadOnlyList<StageZone> Zones { get; }

        /// <summary>
        /// 効かせているギミックの一覧（SimWorld.ActiveZones: ステージのギミックの後に THIEF が置いたギミック。CombatState.CaptureZone は
        /// この一覧の番号）。悪魔の手とコイルガンのどちらに収まっているかの区別（表示と効果音）に使う。始まっていなければ null。
        /// </summary>
        IReadOnlyList<StageZone> ActiveZones { get; }

        /// <summary>キャラクター index の分身（THIEF の E）が出ていれば、その状態（SimWorld.GetClone）。</summary>
        bool TryGetClone(int index, out CharacterState clone);

        /// <summary>キャラクター index の試合の成績（U-3。SimWorld.GetStats。始まっていなければ 0 の成績）。</summary>
        PlayerStats StatsOf(int index);

        /// <summary>コインの出現地点（番号の順。CoinField.SpawnReadyTick と FieldCoin.Source の番号。始まっていなければ空）。</summary>
        IReadOnlyList<CoinSpawnPoint> CoinSpawns { get; }

        /// <summary>拠点の候補の地点（番号の順。始まっていなければ空）。今の拠点は BankRules.SpotAt(Rules, BankSpots.Count, CurrentTick)。</summary>
        IReadOnlyList<BankSpot> BankSpots { get; }

        /// <summary>キャラクター index の表示（補間した位置・手・共鳴の色を読む）。なければ null（表示を持たないもの。テストなど）。</summary>
        CharacterView ViewOf(int index) => null;

        /// <summary>
        /// シミュレーションが進んだときに通知する。1回の通知で進んだティックの数は決まっていない（オンラインでは、
        /// 1フレームで複数のティックを進めたり、巻き戻して計算し直したりする）。状態の比べ方はそれに耐えるようにする。
        /// </summary>
        event Action Ticked;
    }
}
