using UnityEngine;

namespace Airerage.Runtime.Tutorial
{
    /// <summary>
    /// チュートリアル（docs/23 T10-19。A-1）を最後まで終えたかの記録（PlayerPrefs）。メニューの SINGLE の下のページが、まだ終えていなければ
    /// TUTORIAL を選んだ状態で開く。ゲームの進み・記録・ネットワークには関係しない。
    /// </summary>
    public static class TutorialRecord
    {
        public const string CompletedKey = "Airerage.Tutorial.Completed";

        /// <summary>最後まで終えたか（飛ばした手順があっても、最後まで進めば終えたことにする）。</summary>
        public static bool Completed
        {
            get => PlayerPrefs.GetInt(CompletedKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(CompletedKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
