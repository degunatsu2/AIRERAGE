using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// プレイヤーのプロフィール（docs/23 T10-3。D-106【仮】: 初めは PC の中のファイル）。後の項目の置き場所:
    /// ポイントと持ち物（L-4 のショップ・V-14 の色違い・L-2 の札の模様・L-5 の曲）。戦績（U-4）・タイムアタックの記録（M-4）・実績（L-1）・
    /// 熟練度（L-3）は、その項目を作るときに足す（JsonUtility は知らない項目を飛ばし、ない項目は初めの値で読むので、足しても前のファイルを読める）。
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

        /// <summary>読み込んだ値を正す（null の一覧・負のポイント・重なった持ち物。ファイルを手で書き換えられても壊れないように）。</summary>
        internal void Normalize()
        {
            Created = Created ?? string.Empty;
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
        }
    }
}
