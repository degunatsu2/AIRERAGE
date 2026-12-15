using System.Collections.Generic;

namespace Airerage.Core.Simulation
{
    /// <summary>
    /// ステージの危険の ON/OFF（M-2。docs/23_quality_up_plan.md 6.5）: MatchRules.StageHazards が false の試合では、ステージの危険を
    /// 試合のワールドに入れない（SimWorld が作るときに除く。足場・風・ジャンプ台・水・梯子・コイルガンなどの移動のギミックはそのまま）。
    /// 手本: スマブラ SP の「ステージギミック」の切り替え（大会のルールでは切るのがふつう）。
    /// - 危険: 危険（溶岩・落雷・つらら・噴石・オーブンの炎・プラズマ球）、吹雪、悪魔の手、放流（周期で満ちる水と激流）。
    /// - 攻撃してくる仕掛け: 赤外線とミサイル、ピッチャーマシン、ドーナツフライヤー、カワウソ・鹿・ペンギン・ビーチボール・鯉。
    ///   アオサギ（足のアンカー）・鬼火の輪（コインをくれる）・木人（攻撃したときだけ動く）は残す。
    /// - THIEF が奪って置いたギミック（置いた人の技）は、そもそも切ったステージの危険を奪えないので、ここでは扱わない。
    /// </summary>
    public static class StageHazardRules
    {
        /// <summary>ステージのギミック zone が危険か（危険を切った試合では除く）。</summary>
        public static bool IsHazard(StageZone zone)
        {
            switch (zone.Kind)
            {
                case StageZoneKind.Hazard:
                case StageZoneKind.Blizzard:
                case StageZoneKind.Grab:
                    return true;
                case StageZoneKind.Water:
                    // 周期で満ちる水（下水道の放流）。いつもある水（海・池・排水溝）は地形なので残す。
                    return zone.Period > 0;
                default:
                    return zone.Torrent;
            }
        }

        /// <summary>ステージの仕掛けの種類 kind が人を攻撃する・弾くか（危険を切った試合では除く）。</summary>
        public static bool IsHazard(StageTrapKind kind)
        {
            switch (kind)
            {
                case StageTrapKind.Tripwire:
                case StageTrapKind.Pitcher:
                case StageTrapKind.DonutFryer:
                case StageTrapKind.Otter:
                case StageTrapKind.Deer:
                case StageTrapKind.Penguin:
                case StageTrapKind.BeachBall:
                case StageTrapKind.Koi:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>zones から危険を除いた一覧（hazards が true ならそのままの写し）。</summary>
        public static List<StageZone> Keep(IEnumerable<StageZone> zones, bool hazards)
        {
            var kept = new List<StageZone>();
            if (zones == null)
            {
                return kept;
            }
            foreach (StageZone zone in zones)
            {
                if (hazards || !IsHazard(zone))
                {
                    kept.Add(zone);
                }
            }
            return kept;
        }

        /// <summary>traps から人を攻撃する仕掛けを除いた一覧（hazards が true ならそのままの写し）。</summary>
        public static List<StageTrap> Keep(IEnumerable<StageTrap> traps, bool hazards)
        {
            var kept = new List<StageTrap>();
            if (traps == null)
            {
                return kept;
            }
            foreach (StageTrap trap in traps)
            {
                if (hazards || !IsHazard(trap.Kind))
                {
                    kept.Add(trap);
                }
            }
            return kept;
        }
    }
}
