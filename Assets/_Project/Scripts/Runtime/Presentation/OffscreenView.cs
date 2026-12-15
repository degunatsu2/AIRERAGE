using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 画面ではなく絵（RenderTexture）に写すカメラの表示（キャラクター選択の技の見本。docs/23 T10-13）。OnGUI で画面に直接描く文字と閃光は、
    /// 絵の中の位置を画面の位置として描いてしまうので出さない。画面全体の処理（ScreenShockwaves）も、画面のカメラに掛かるので出さない。
    /// </summary>
    public static class OffscreenView
    {
        /// <summary>camera が絵に写すカメラなら true（そのカメラで位置を求める画面の文字・閃光は出さない）。</summary>
        public static bool Skips(Camera camera)
        {
            return camera != null && camera.targetTexture != null;
        }
    }
}
