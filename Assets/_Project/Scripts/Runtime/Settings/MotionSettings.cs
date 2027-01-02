using UnityEngine;

namespace Airerage.Runtime.Settings
{
    /// <summary>
    /// 技の動きの見せ方の好み（docs/26 8.8。PlayerPrefs）。見た目だけで、判定・速さ・試合の結果は変わらない（ネットワーク対戦でも人ごとに違ってよい）。
    /// </summary>
    public static class MotionSettings
    {
        private const string AnimeKey = "Airerage.Motion.Anime";

        private static bool? _anime;

        /// <summary>アニメ調の動き（1 枚の絵を数コマずつ見せる）を持つ技で、それを見せるか。false なら、なめらかに動く動きを見せる。</summary>
        public static bool Anime
        {
            get => _anime ?? (_anime = PlayerPrefs.GetInt(AnimeKey, 1) != 0).Value;
            set
            {
                _anime = value;
                PlayerPrefs.SetInt(AnimeKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        // ドメインの再読み込みなしで再生を始めたとき（エディタの設定）に、前の再生で読んだ値を残さない。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _anime = null;
        }
    }
}
