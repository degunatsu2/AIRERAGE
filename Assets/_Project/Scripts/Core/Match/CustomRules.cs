using System;

namespace Airerage.Core.Match
{
    /// <summary>
    /// カスタムルール（M-1）とステージの危険の ON/OFF（M-2）、コインの連鎖（S-3）と撃破技の溜め（S-8）の ON/OFF、勝ち方とミッションサバイバル（M-10）の
    /// 値の 1 組（docs/23_quality_up_plan.md 6.5〜6.7）。どの項目も、決まった選び方の
    /// 番号（Options の番号）だけを持ち、ApplyTo で試合のルール（MatchRules）に入れる。初めの値（Standard）は今の遊び方と同じ値。
    /// ルールの値は、ネットワーク対戦では今までどおりホストが試合の開始のメッセージ（MatchRules）で全員へ送る（全員が同じ値で進める）。
    /// </summary>
    [Serializable]
    public sealed class CustomRules : IEquatable<CustomRules>
    {
        /// <summary>項目の数（Value・Step・Label の番号）。</summary>
        public const int RowCount = 15;

        /// <summary>制限時間の選び方（分）。</summary>
        public static readonly int[] TimeMinutes = { 2, 3, 4, 5, 7, 10 };

        /// <summary>撃破されてから復帰するまでの選び方（秒）。</summary>
        public static readonly int[] RespawnSeconds = { 2, 3, 5 };

        /// <summary>コインが拾われてから同じ地点にまた出るまでの選び方（秒。FAST・NORMAL・SLOW）。</summary>
        public static readonly int[] CoinRespawnSeconds = { 6, 10, 15 };

        /// <summary>撃破報酬の強さ（OFF・LOW・NORMAL・HIGH）: 基本の枚数・1 つ上の順位ごとの上乗せ・上乗せの上限。</summary>
        public static readonly int[] KoBase = { 0, 10, 20, 40 };
        public static readonly int[] KoPerRank = { 0, 5, 10, 20 };
        public static readonly int[] KoMaxBonus = { 0, 15, 30, 60 };

        /// <summary>被弾ドロップの強さ（OFF・LOW・NORMAL・HIGH）: 所持の割合（%）と上限（枚）。</summary>
        public static readonly int[] DropPercent = { 0, 5, 10, 20 };
        public static readonly int[] DropMax = { 0, 5, 10, 20 };

        /// <summary>逆転の恩恵の強さ（OFF・LOW・NORMAL・HIGH）: 2 位・3 位・4 位以下が毎秒得るゲージ（0.1% 単位）。</summary>
        public static readonly int[] CatchUp2 = { 0, 3, 5, 10 };
        public static readonly int[] CatchUp3 = { 0, 5, 10, 20 };
        public static readonly int[] CatchUp4 = { 0, 10, 20, 40 };

        /// <summary>ミッションサバイバル（M-10）の勝ちになるポイントの選び方。</summary>
        public static readonly int[] MissionPoints = { 1, 2, 3, 4, 5, 7, 10 };

        /// <summary>ミッションサバイバルの 1 問目の制限時間の選び方（秒）。</summary>
        public static readonly int[] MissionStartSeconds = { 5, 6, 7, 8, 9, 10, 12, 15, 20 };

        /// <summary>ミッションサバイバルで制限時間が 1 秒短くなる問題数の選び方（最後の 0 は短くならない OFF）。</summary>
        public static readonly int[] MissionShortenEvery = { 1, 2, 3, 4, 5, 0 };

        /// <summary>ミッションサバイバルの制限時間のいちばん短い値の選び方（秒。1 問目の秒数より長くはしない）。</summary>
        public static readonly int[] MissionMinSeconds = { 3, 4, 5, 6, 7, 8, 10 };

        /// <summary>短くならない（OFF）ときに MatchRules.MissionShortenEvery に入れる値（どれだけ続けても短くならない大きさ）。</summary>
        public const int NeverShorten = 100000;

        private static readonly string[] Levels = { "OFF", "LOW", "NORMAL", "HIGH" };
        private static readonly string[] CoinPaces = { "FAST", "NORMAL", "SLOW" };

        /// <summary>制限時間（TimeMinutes の番号。1 = 3 分）。</summary>
        public int Time = 1;

        /// <summary>復帰までの時間（RespawnSeconds の番号。1 = 3 秒）。</summary>
        public int Respawn = 1;

        /// <summary>コインの出直し（CoinRespawnSeconds の番号。1 = 10 秒）。</summary>
        public int CoinRespawn = 1;

        /// <summary>撃破報酬（0 OFF・1 LOW・2 NORMAL・3 HIGH）。</summary>
        public int KoReward = 2;

        /// <summary>被弾ドロップ（0 OFF・1 LOW・2 NORMAL・3 HIGH）。</summary>
        public int HitDrop = 2;

        /// <summary>逆転の恩恵（0 OFF・1 LOW・2 NORMAL・3 HIGH）。</summary>
        public int CatchUp = 2;

        /// <summary>WANTED（所持 100 枚以上で被弾ドロップ 2 倍）を使うか。</summary>
        public bool Wanted = true;

        /// <summary>ステージの危険（M-2。StageHazardRules）を効かせるか。</summary>
        public bool Hazards = true;

        /// <summary>コインの連鎖（S-3。MatchRules.CoinChain）を使うか。</summary>
        public bool CoinChain = true;

        /// <summary>撃破技の溜め（S-8。MatchRules.KoCharge）を使えるか。</summary>
        public bool KoCharge = true;

        /// <summary>勝ち方がミッションサバイバル（M-10。MatchRules.Game）か。false ならコインの争奪。</summary>
        public bool Missions;

        /// <summary>ミッションサバイバルの勝ちになるポイント（MissionPoints の番号。2 = 3 ポイント）。</summary>
        public int MissionTarget = 2;

        /// <summary>1 問目の制限時間（MissionStartSeconds の番号。5 = 10 秒）。</summary>
        public int MissionStart = 5;

        /// <summary>制限時間が短くなる問題数（MissionShortenEvery の番号。1 = 2 問ごと）。</summary>
        public int MissionShorten = 1;

        /// <summary>制限時間のいちばん短い値（MissionMinSeconds の番号。2 = 5 秒）。</summary>
        public int MissionMin = 2;

        /// <summary>今の遊び方と同じ値（STANDARD）。</summary>
        public static CustomRules Standard => new CustomRules();

        /// <summary>同じ値の写し。</summary>
        public CustomRules Clone()
        {
            return (CustomRules)MemberwiseClone();
        }

        /// <summary>範囲の外の番号を直す（保存したファイルを手で書き換えた・前の版の値など）。</summary>
        public CustomRules Normalized()
        {
            CustomRules copy = Clone();
            copy.Time = Clamp(Time, TimeMinutes.Length);
            copy.Respawn = Clamp(Respawn, RespawnSeconds.Length);
            copy.CoinRespawn = Clamp(CoinRespawn, CoinRespawnSeconds.Length);
            copy.KoReward = Clamp(KoReward, KoBase.Length);
            copy.HitDrop = Clamp(HitDrop, DropPercent.Length);
            copy.CatchUp = Clamp(CatchUp, CatchUp2.Length);
            copy.MissionTarget = Clamp(MissionTarget, MissionPoints.Length);
            copy.MissionStart = Clamp(MissionStart, MissionStartSeconds.Length);
            copy.MissionShorten = Clamp(MissionShorten, MissionShortenEvery.Length);
            copy.MissionMin = Clamp(MissionMin, MissionMinSeconds.Length);
            return copy;
        }

        /// <summary>
        /// 試合のルールに入れる。時間の制限がない試合（rules.DurationTicks が 0。ネットワーク対戦の TIME LIMIT: OFF など）は、制限時間を入れない。
        /// ミッションサバイバルは、時間の制限を使わない（だれかが勝ちのポイントに届くまで続く）。
        /// </summary>
        public void ApplyTo(MatchRules rules)
        {
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }
            CustomRules r = Normalized();
            if (rules.DurationTicks > 0)
            {
                rules.DurationTicks = TimeMinutes[r.Time] * 60 * Common.SimTime.TicksPerSecond;
            }
            rules.RespawnDelayTicks = RespawnSeconds[r.Respawn] * Common.SimTime.TicksPerSecond;
            rules.CoinSpawnIntervalTicks = CoinRespawnSeconds[r.CoinRespawn] * Common.SimTime.TicksPerSecond;
            rules.KoRewardBase = KoBase[r.KoReward];
            rules.KoRewardPerRank = KoPerRank[r.KoReward];
            rules.KoRewardMaxBonus = KoMaxBonus[r.KoReward];
            rules.HitDropPercent = DropPercent[r.HitDrop];
            rules.HitDropMax = DropMax[r.HitDrop];
            rules.CatchUpGaugeRank2 = CatchUp2[r.CatchUp];
            rules.CatchUpGaugeRank3 = CatchUp3[r.CatchUp];
            rules.CatchUpGaugeRank4 = CatchUp4[r.CatchUp];
            rules.WantedHeldCoins = r.Wanted ? new MatchRules().WantedHeldCoins : int.MaxValue;
            rules.StageHazards = r.Hazards;
            rules.CoinChain = r.CoinChain;
            rules.KoCharge = r.KoCharge;
            rules.Game = r.Missions ? MatchGame.Missions : MatchGame.Coins;
            rules.MissionTargetPoints = MissionPoints[r.MissionTarget];
            rules.MissionStartSeconds = MissionStartSeconds[r.MissionStart];
            int every = MissionShortenEvery[r.MissionShorten];
            rules.MissionShortenEvery = every > 0 ? every : NeverShorten;
            rules.MissionMinSeconds = Math.Min(MissionMinSeconds[r.MissionMin], rules.MissionStartSeconds);
            if (r.Missions)
            {
                rules.DurationTicks = 0;
            }
        }

        /// <summary>項目 row（0〜RowCount-1）の番号を delta だけ変える（端から反対の端へ回る）。</summary>
        public void Step(int row, int delta)
        {
            switch (row)
            {
                case 0: Time = Cycle(Time, delta, TimeMinutes.Length); break;
                case 1: Respawn = Cycle(Respawn, delta, RespawnSeconds.Length); break;
                case 2: CoinRespawn = Cycle(CoinRespawn, delta, CoinRespawnSeconds.Length); break;
                case 3: KoReward = Cycle(KoReward, delta, KoBase.Length); break;
                case 4: HitDrop = Cycle(HitDrop, delta, DropPercent.Length); break;
                case 5: CatchUp = Cycle(CatchUp, delta, CatchUp2.Length); break;
                case 6: Wanted = delta % 2 == 0 ? Wanted : !Wanted; break;
                case 7: Hazards = delta % 2 == 0 ? Hazards : !Hazards; break;
                case 8: CoinChain = delta % 2 == 0 ? CoinChain : !CoinChain; break;
                case 9: KoCharge = delta % 2 == 0 ? KoCharge : !KoCharge; break;
                case 10: Missions = delta % 2 == 0 ? Missions : !Missions; break;
                case 11: MissionTarget = Cycle(MissionTarget, delta, MissionPoints.Length); break;
                case 12: MissionStart = Cycle(MissionStart, delta, MissionStartSeconds.Length); break;
                case 13: MissionShorten = Cycle(MissionShorten, delta, MissionShortenEvery.Length); break;
                case 14: MissionMin = Cycle(MissionMin, delta, MissionMinSeconds.Length); break;
                default: throw new ArgumentOutOfRangeException(nameof(row), row, "ルールの項目の番号が範囲の外です");
            }
        }

        /// <summary>項目 row の値の文字（英字。画面とネットワーク対戦の待機所に出す）。</summary>
        public string Label(int row)
        {
            CustomRules r = Normalized();
            switch (row)
            {
                case 0: return $"{TimeMinutes[r.Time]}:00";
                case 1: return $"{RespawnSeconds[r.Respawn]}s";
                case 2: return CoinPaces[r.CoinRespawn];
                case 3: return Levels[r.KoReward];
                case 4: return Levels[r.HitDrop];
                case 5: return Levels[r.CatchUp];
                case 6: return r.Wanted ? "ON" : "OFF";
                case 7: return r.Hazards ? "ON" : "OFF";
                case 8: return r.CoinChain ? "ON" : "OFF";
                case 9: return r.KoCharge ? "ON" : "OFF";
                case 10: return r.Missions ? "MISSION" : "COINS";
                case 11: return $"{MissionPoints[r.MissionTarget]} PTS";
                case 12: return $"{MissionStartSeconds[r.MissionStart]}s";
                case 13: return MissionShortenEvery[r.MissionShorten] > 0 ? $"EVERY {MissionShortenEvery[r.MissionShorten]}" : "OFF";
                case 14: return $"{MissionMinSeconds[r.MissionMin]}s";
                default: throw new ArgumentOutOfRangeException(nameof(row), row, "ルールの項目の番号が範囲の外です");
            }
        }

        /// <summary>今の遊び方（Standard）と違う項目の数。</summary>
        public int ChangedCount()
        {
            CustomRules standard = Standard;
            int changed = 0;
            for (int row = 0; row < RowCount; row++)
            {
                changed += Label(row) == standard.Label(row) ? 0 : 1;
            }
            return changed;
        }

        /// <summary>ネットワーク対戦の待機所で送る形（RowCount バイト。項目の順）。</summary>
        public byte[] ToBytes()
        {
            CustomRules r = Normalized();
            return new[]
            {
                (byte)r.Time, (byte)r.Respawn, (byte)r.CoinRespawn, (byte)r.KoReward, (byte)r.HitDrop, (byte)r.CatchUp,
                (byte)(r.Wanted ? 1 : 0), (byte)(r.Hazards ? 1 : 0), (byte)(r.CoinChain ? 1 : 0), (byte)(r.KoCharge ? 1 : 0),
                (byte)(r.Missions ? 1 : 0), (byte)r.MissionTarget, (byte)r.MissionStart, (byte)r.MissionShorten, (byte)r.MissionMin,
            };
        }

        /// <summary>ToBytes の形から読む（範囲の外の番号は FormatException。違うビルドどうしなど）。</summary>
        public static CustomRules FromBytes(byte[] data, int offset)
        {
            if (data == null || offset < 0 || offset + RowCount > data.Length)
            {
                throw new FormatException("ルールのメッセージが途中で切れています");
            }
            var rules = new CustomRules
            {
                Time = data[offset],
                Respawn = data[offset + 1],
                CoinRespawn = data[offset + 2],
                KoReward = data[offset + 3],
                HitDrop = data[offset + 4],
                CatchUp = data[offset + 5],
                Wanted = data[offset + 6] != 0,
                Hazards = data[offset + 7] != 0,
                CoinChain = data[offset + 8] != 0,
                KoCharge = data[offset + 9] != 0,
                Missions = data[offset + 10] != 0,
                MissionTarget = data[offset + 11],
                MissionStart = data[offset + 12],
                MissionShorten = data[offset + 13],
                MissionMin = data[offset + 14],
            };
            bool flagsValid = data[offset + 6] <= 1 && data[offset + 7] <= 1 && data[offset + 8] <= 1 && data[offset + 9] <= 1
                && data[offset + 10] <= 1;
            if (!rules.Equals(rules.Normalized()) || !flagsValid)
            {
                throw new FormatException("ルールのメッセージの値が範囲の外です");
            }
            return rules;
        }

        public bool Equals(CustomRules other)
        {
            return other != null && Time == other.Time && Respawn == other.Respawn && CoinRespawn == other.CoinRespawn && KoReward == other.KoReward
                && HitDrop == other.HitDrop && CatchUp == other.CatchUp && Wanted == other.Wanted && Hazards == other.Hazards
                && CoinChain == other.CoinChain && KoCharge == other.KoCharge && Missions == other.Missions && MissionTarget == other.MissionTarget
                && MissionStart == other.MissionStart && MissionShorten == other.MissionShorten && MissionMin == other.MissionMin;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as CustomRules);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(HashCode.Combine(Time, Respawn, CoinRespawn, KoReward), HashCode.Combine(HitDrop, CatchUp, Wanted, Hazards),
                HashCode.Combine(CoinChain, KoCharge, Missions, MissionTarget, MissionStart, MissionShorten, MissionMin));
        }

        private static int Clamp(int value, int count)
        {
            return Math.Max(0, Math.Min(count - 1, value));
        }

        private static int Cycle(int value, int delta, int count)
        {
            return ((Clamp(value, count) + delta) % count + count) % count;
        }
    }
}
