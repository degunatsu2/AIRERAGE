using System;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// タイムアタック（M-4。docs/23 T10-8）の自己ベスト 1 件（ステージとキャラクターの組ごとに 1 件。PlayerProfile.TimeAttack）。
    /// 時間はティック（60 分の 1 秒）で持つ（シミュレーションの数え方と同じ。読み込みの時間は入らないので PC が違っても比べられる）。
    /// 後のネットワークのランキング（T10-25）が送る値の元になる。
    /// </summary>
    [Serializable]
    public sealed class TimeAttackRecord
    {
        /// <summary>途中の区切り（集めたコインの地点の 25%・50%・75%・100%）の数。</summary>
        public const int SplitCount = 4;

        /// <summary>ステージ（StageDefinition.SceneName）。</summary>
        public string Stage = string.Empty;

        /// <summary>キャラクター（CharacterConfigAsset の名前。表示の名前ではなくアセットの名前）。</summary>
        public string Character = string.Empty;

        /// <summary>クリアの時間（ティック。1 以上）。</summary>
        public int Ticks;

        /// <summary>途中の区切りの時間（ティック。SplitCount 個。届かなかった区切りは -1）。</summary>
        public int[] Splits = new int[0];

        /// <summary>出した日時（UTC、ISO 8601。表示だけ）。</summary>
        public string Date = string.Empty;

        /// <summary>出したビルドの版の指紋（BuildFingerprint。ステージやキャラクターの値が変わった版の記録を見分ける）。</summary>
        public string Build = string.Empty;

        /// <summary>
        /// 今のコインの配置の番号。全ステージのコインを置き直して、前の時間と比べられなくなったら 1 増やす（2: 導線に沿った配置、2026-12-22。
        /// docs/16 6.32）。前の配置の記録は残すが、自己ベストとランキングには使わない。表の番号（RankingBoards.TimeBoard）にも入るので、増やしたら
        /// Online/Leaderboards の .lb の名前も変えて、Deployment から置き直す。
        /// </summary>
        public const int CurrentCourse = 2;

        /// <summary>記録を出したときのコインの配置の番号（書いていない記録は、最初の配置 1）。</summary>
        public int Course = 1;

        /// <summary>今の配置の記録か。</summary>
        public bool IsCurrent => Course == CurrentCourse;

        /// <summary>同じ組（ステージとキャラクターとコインの配置）か。</summary>
        public bool SameCourse(string stage, string character, int course)
        {
            return Course == course && string.Equals(Stage, stage, StringComparison.Ordinal) && string.Equals(Character, character, StringComparison.Ordinal);
        }

        /// <summary>区切り index の時間（なければ -1）。</summary>
        public int SplitAt(int index)
        {
            return Splits != null && index >= 0 && index < Splits.Length ? Splits[index] : -1;
        }

        /// <summary>複製（保存した一覧を外から書き換えられないように）。</summary>
        public TimeAttackRecord Clone()
        {
            return new TimeAttackRecord
            {
                Stage = Stage,
                Character = Character,
                Ticks = Ticks,
                Splits = Splits != null ? (int[])Splits.Clone() : new int[0],
                Date = Date,
                Build = Build,
                Course = Course,
            };
        }

        /// <summary>ティックを「分:秒.百分の一」の文字にする（1:02.35。1 時間を超えても分で数える）。</summary>
        public static string Format(int ticks)
        {
            if (ticks < 0)
            {
                return "-:--.--";
            }
            // 百分の一秒は切り捨て（59 ティック = 0.98 秒。速く見せない）。
            long hundredths = (long)ticks * 100 / 60;
            long minutes = hundredths / 6000;
            long seconds = hundredths / 100 % 60;
            long rest = hundredths % 100;
            return $"{minutes}:{seconds:00}.{rest:00}";
        }

        /// <summary>差（ティック）を「-0.42」「+1.10」「±0.00」の文字にする（速いは -、遅いは +、同じは ±）。</summary>
        public static string FormatDelta(int ticks)
        {
            long hundredths = Math.Abs((long)ticks) * 100 / 60;
            string sign = ticks > 0 ? "+" : ticks < 0 ? "-" : "±";
            return hundredths >= 6000
                ? $"{sign}{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}"
                : $"{sign}{hundredths / 100}.{hundredths % 100:00}";
        }
    }
}
