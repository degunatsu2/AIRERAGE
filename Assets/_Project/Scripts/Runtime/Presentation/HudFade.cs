using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// HUD の部品を透かして描く範囲（HudOcclusion。キャラクターと重なった HUD を透かす）。IMGUI の GUI.color と同じく、OnGUI で描く間だけの値:
    /// Begin(alpha) から End までの間は、GUI.color を (1, 1, 1, alpha) から始め、描く側は新しい色を入れるときに Apply を通す（不透明さに alpha を
    /// 掛ける）。前の GUI.color に戻すだけのところは、そのままでよい（範囲の初めの色が透けた白なので）。
    /// 試合中の表示の全体の出し具合 Reveal も掛ける（試合の始まりの演出の間は 0 で隠し、演出の後にタイマーと一緒にフェードインで出す。
    /// 2026-11-18 のユーザーの要望。値を決めるのは MatchHud）。範囲の外では、Apply は Reveal だけを掛ける。
    /// </summary>
    public static class HudFade
    {
        // 今描いている部品の不透明さ（範囲の中だけ）。IMGUI は 1 つのスレッドで順に描くので、範囲は入れ子にしない。
        private static float s_alpha = 1f;
        private static bool s_inRange;
        private static Color s_savedColor = Color.white;
        private static float s_reveal = 1f;
        private static float s_cover;

        /// <summary>
        /// 試合中の表示の全体の出し具合（0〜1。ふだんは 1）。試合の始まりの演出の間は 0 にして隠し、演出の後にフェードインする
        /// （MatchHud が毎フレーム決め、外れるときに 1 に戻す）。試合へ入るゲートが画面を覆っている間も 0（SetCover）。
        /// </summary>
        public static float Reveal => s_reveal * (1f - s_cover);

        /// <summary>試合中の表示を出しているか（出し具合が 0 より大きいか）。0 の間は、描く側は描かなくてよい。</summary>
        public static bool Revealed => Reveal > 0f;

        /// <summary>
        /// キャラクターのそばの札と文字（ゲージの名前・「FATAL!」など）を出してよいか。決着の札と結果の画面の間は false（MatchHud が決める。
        /// 画面を覆う図形の上に残らないように）。試合の後のリプレイの間は出す。
        /// </summary>
        public static bool WorldLabels { get; private set; } = true;

        /// <summary>キャラクターのそばの札と文字を出してよいかを決める（MatchHud）。</summary>
        public static void SetWorldLabels(bool shown)
        {
            WorldLabels = shown;
        }

        /// <summary>体の周りの円形ゲージに、名前の札を付けるか。試合の後のリプレイの間は、場面を見せるために付けない（InstantReplayView が決める）。</summary>
        public static bool GaugeNames { get; private set; } = true;

        /// <summary>円形ゲージに名前の札を付けるかを決める（InstantReplayView）。</summary>
        public static void SetGaugeNames(bool shown)
        {
            GaugeNames = shown;
        }

        // 画面を横切る帯（真ん中・半分の幅と高さ・傾き・出したフレーム）。同時に出るのは 4 つまで（OVERTIME の帯・その説明の札・知らせの帯・必殺技の帯）。
        private struct Cover
        {
            public Vector2 Center;
            public float HalfWidth;
            public float HalfHeight;
            public float Slope;
            public int Frame;
        }

        private static readonly Cover[] s_covers = { new Cover { Frame = -10 }, new Cover { Frame = -10 }, new Cover { Frame = -10 }, new Cover { Frame = -10 } };

        /// <summary>
        /// このフレームに、画面を横切る帯（uGUI の図形）が center（OnGUI の座標）を真ん中に出ている。OnGUI の頭上の札と数は帯の手前に描かれて
        /// 題の文字に重なるので、帯の中にある物は出さない（<see cref="ShowsLabelAt"/>）。tilt は右が上がる傾き（度）。
        /// </summary>
        public static void CoverLabels(Vector2 center, float halfWidth, float halfHeight, float tilt = 0f)
        {
            int slot = 0;
            while (slot < s_covers.Length - 1 && s_covers[slot].Frame == Time.frameCount)
            {
                slot++;
            }
            s_covers[slot] = new Cover
            {
                Center = center, HalfWidth = halfWidth, HalfHeight = halfHeight, Slope = Mathf.Tan(tilt * Mathf.Deg2Rad), Frame = Time.frameCount,
            };
        }

        /// <summary>画面の幅いっぱいの帯（お知らせ・決着）が出ているか（このフレームか、直前のフレーム）。</summary>
        public static bool BandOpen
        {
            get
            {
                foreach (Cover cover in s_covers)
                {
                    if (Time.frameCount - cover.Frame <= 1 && cover.HalfWidth >= Screen.width * 0.5f)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>このフレームに、結果の札（VerdictAct。CLEAR! など）が出ている。below は札の下に添える文の高さ（1080 の画面で）。</summary>
        public static void CoverVerdict(string text, float below = 0f)
        {
            float unit = Screen.height / ShapeGraphic.Height;
            float half = ShapeBrush.Width(text, VerdictAct.Size, 0.02f) * 0.5f + 190f;
            CoverLabels(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f + (below * 0.5f - VerdictAct.Y) * unit), half * unit,
                ((VerdictAct.Height + below) * 0.5f + 16f) * unit);
        }

        /// <summary>at（OnGUI の座標）にある、キャラクターのそばの札・数・文字を出してよいか（WorldLabels と、画面を横切る帯）。</summary>
        public static bool ShowsLabelAt(Vector2 at) => WorldLabels && !InBand(at);

        /// <summary>at（OnGUI の座標）が、画面を横切る帯の中か。</summary>
        public static bool InBand(Vector2 at) => Covered(at, 0f);

        /// <summary>box（OnGUI の座標）の真ん中の、上・中・下のどこかに、画面を横切る帯がかかっているか。</summary>
        public static bool InBand(Rect box) => InBand(new Vector2(box.center.x, box.yMin)) || InBand(box.center) || InBand(new Vector2(box.center.x, box.yMax));

        /// <summary>at（OnGUI の座標）に、画面の幅いっぱいの帯（お知らせ・決着）がかかっているか。必殺技の名前の帯は含めない。</summary>
        public static bool InNotice(Vector2 at) => Covered(at, Screen.width * 0.5f);

        private static bool Covered(Vector2 at, float widerThan)
        {
            foreach (Cover cover in s_covers)
            {
                float dx = at.x - cover.Center.x;
                if (Time.frameCount - cover.Frame <= 1 && cover.HalfWidth >= widerThan && Mathf.Abs(dx) < cover.HalfWidth
                    && Mathf.Abs(at.y - cover.Center.y + cover.Slope * dx) < cover.HalfHeight)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>今の不透明さ（範囲の外は Reveal）。</summary>
        public static float Alpha => s_inRange ? s_alpha : Reveal;

        /// <summary>試合中の表示の全体の出し具合を決める（MatchHud。試合の始まりの演出）。</summary>
        public static void SetReveal(float reveal)
        {
            s_reveal = Mathf.Clamp01(reveal);
        }

        /// <summary>
        /// 試合へ入るゲートが画面を覆っている具合（0〜1）を決める（ScreenCurtain）。OnGUI の表示は uGUI のゲートの手前に出るので、覆っている間は
        /// 隠し、開ききってからフェードインする。
        /// </summary>
        public static void SetCover(float cover)
        {
            s_cover = Mathf.Clamp01(cover);
        }

        /// <summary>不透明さ alpha で描く範囲を始める（End で終える）。全体の出し具合 Reveal も掛ける。</summary>
        public static void Begin(float alpha)
        {
            s_savedColor = GUI.color;
            s_alpha = Mathf.Clamp01(alpha) * Reveal;
            s_inRange = true;
            GUI.color = new Color(1f, 1f, 1f, s_alpha);
        }

        /// <summary>
        /// 全体の出し具合 Reveal に関係なく、いつもの濃さで描く範囲を始める（End で終える）。決着の札やリプレイの間にも残す知らせ（実績）に使う。
        /// </summary>
        public static void BeginAlways()
        {
            s_savedColor = GUI.color;
            s_alpha = 1f;
            s_inRange = true;
        }

        /// <summary>範囲を終え、GUI.color を始める前に戻す。</summary>
        public static void End()
        {
            s_alpha = 1f;
            s_inRange = false;
            GUI.color = s_savedColor;
        }

        /// <summary>色 color の不透明さに、今の範囲の不透明さ（範囲の外は Reveal）を掛けた色。</summary>
        public static Color Apply(Color color)
        {
            color.a *= Alpha;
            return color;
        }
    }
}
