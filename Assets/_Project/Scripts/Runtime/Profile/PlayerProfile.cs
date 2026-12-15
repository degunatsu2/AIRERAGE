using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// プレイヤーのプロフィール（docs/23 T10-3。D-106【仮】: 初めは PC の中のファイル）。後の項目の置き場所:
    /// ポイントと持ち物（L-4 のショップ・V-14 の色違い・L-2 の札の模様・L-5 の曲）、タイムアタックの自己ベスト（M-4。T10-8）、戦績（U-4。T10-15）。
    /// 実績（L-1）・熟練度（L-3）は、その項目を作るときに足す（JsonUtility は知らない項目を飛ばし、ない項目は初めの値で読むので、足しても前のファイルを読める）。
    /// - 試合の結果には一切関わらない（シミュレーションは読まない。版の指紋 BuildFingerprint にも入れない）。
    /// - 値を変えるのはこのクラスのメソッドだけ（ポイントが負になる・同じ物を 2 回持つ、を防ぐ）。保存は ProfileStore。
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        /// <summary>この版のビルドが書く形式。項目を足すだけなら上げない（上げるのは意味を変えるときだけ。ProfileStore.Migrate）。</summary>
        public const int CurrentVersion = 1;

        /// <summary>ファイルの形式。</summary>
        public int Version = CurrentVersion;

        /// <summary>作った日時（UTC、ISO 8601。表示だけに使う）。</summary>
        public string Created = string.Empty;

        /// <summary>ポイント（L-4。ミッションの報酬でもらい、ショップで使う。0 以上）。</summary>
        public int Points;

        /// <summary>持っているコレクションの鍵（L-4・V-14・L-2・L-5。"color.storm.2" のような文字。重なりなし）。</summary>
        public List<string> Owned = new List<string>();

        /// <summary>タイムアタックの自己ベスト（M-4。ステージとキャラクターの組ごとに 1 件。RecordTimeAttack で変える）。</summary>
        public List<TimeAttackRecord> TimeAttack = new List<TimeAttackRecord>();

        /// <summary>自分の戦績（U-4。通算・試合の種類ごと・キャラクターごと・最近の試合・称号。CareerRecord.Record で足す）。</summary>
        public CareerRecord Career = new CareerRecord();

        /// <summary>この版より新しいビルドが書いたファイルだった（知らない項目を消さないように、保存しない。ProfileStore.Save）。</summary>
        [NonSerialized] public bool FromNewerVersion;

        /// <summary>key を持っているか。</summary>
        public bool Owns(string key)
        {
            return !string.IsNullOrEmpty(key) && Owned.Contains(key);
        }

        /// <summary>key をもらう（ミッションの報酬や初めから持っている物）。持っていたら false。</summary>
        public bool Grant(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("持ち物の鍵が空です", nameof(key));
            }
            if (Owned.Contains(key))
            {
                return false;
            }
            Owned.Add(key);
            return true;
        }

        /// <summary>ポイントを足す（amount は 0 以上。上限は int の最大で止める）。</summary>
        public void AddPoints(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "足すポイントが負です（使うときは TrySpend）");
            }
            Points = amount > int.MaxValue - Points ? int.MaxValue : Points + amount;
        }

        /// <summary>
        /// ポイント cost で key と交換する（ショップ）。ポイントが足りない・もう持っている・値がおかしいときは何も変えずに false。
        /// </summary>
        public bool TrySpend(int cost, string key)
        {
            if (cost < 0 || string.IsNullOrEmpty(key) || Owned.Contains(key) || Points < cost)
            {
                return false;
            }
            Points -= cost;
            Owned.Add(key);
            return true;
        }

        /// <summary>ステージ stage・キャラクター character の自己ベスト（なければ null。複製を返す）。</summary>
        public TimeAttackRecord BestTime(string stage, string character)
        {
            TimeAttackRecord found = TimeAttack.Find(record => record.SameCourse(stage, character));
            return found?.Clone();
        }

        /// <summary>ステージ stage の、どのキャラクターも含めたいちばん速い記録（なければ null。複製を返す）。</summary>
        public TimeAttackRecord BestTimeOfStage(string stage)
        {
            TimeAttackRecord best = null;
            foreach (TimeAttackRecord record in TimeAttack)
            {
                if (string.Equals(record.Stage, stage, StringComparison.Ordinal) && (best == null || record.Ticks < best.Ticks))
                {
                    best = record;
                }
            }
            return best?.Clone();
        }

        /// <summary>
        /// タイムアタックの結果を記録する。同じ組の自己ベストより速ければ（初めてなら）入れ替えて true（自己ベストの更新）。同じか遅ければ何も
        /// 変えずに false。値がおかしい結果（時間が 1 未満・組が空）は記録しない。
        /// </summary>
        public bool RecordTimeAttack(TimeAttackRecord run)
        {
            if (run == null || run.Ticks <= 0 || string.IsNullOrEmpty(run.Stage) || string.IsNullOrEmpty(run.Character))
            {
                return false;
            }
            int index = TimeAttack.FindIndex(record => record.SameCourse(run.Stage, run.Character));
            if (index >= 0 && TimeAttack[index].Ticks <= run.Ticks)
            {
                return false;
            }
            TimeAttackRecord copy = run.Clone();
            if (index >= 0)
            {
                TimeAttack[index] = copy;
            }
            else
            {
                TimeAttack.Add(copy);
            }
            return true;
        }

        /// <summary>読み込んだ値を正す（null の一覧・負のポイント・重なった持ち物。ファイルを手で書き換えられても壊れないように）。</summary>
        internal void Normalize()
        {
            Created = Created ?? string.Empty;
            Career = Career ?? new CareerRecord();
            Career.Normalize();
            if (Points < 0)
            {
                Points = 0;
            }
            if (Owned == null)
            {
                Owned = new List<string>();
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Owned.RemoveAll(key => string.IsNullOrEmpty(key) || !seen.Add(key));
            // タイムアタックの記録: 値のおかしい記録を外し、同じ組が 2 件あれば速い方だけ残す。
            if (TimeAttack == null)
            {
                TimeAttack = new List<TimeAttackRecord>();
            }
            TimeAttack.RemoveAll(record => record == null || record.Ticks <= 0 || string.IsNullOrEmpty(record.Stage)
                || string.IsNullOrEmpty(record.Character));
            var best = new List<TimeAttackRecord>();
            foreach (TimeAttackRecord record in TimeAttack)
            {
                record.Splits = record.Splits ?? new int[0];
                record.Date = record.Date ?? string.Empty;
                record.Build = record.Build ?? string.Empty;
                int index = best.FindIndex(other => other.SameCourse(record.Stage, record.Character));
                if (index < 0)
                {
                    best.Add(record);
                }
                else if (record.Ticks < best[index].Ticks)
                {
                    best[index] = record;
                }
            }
            TimeAttack = best;
        }
    }
}
