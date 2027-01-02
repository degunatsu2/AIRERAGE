using System.Collections.Generic;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 上の中央のタイマー（docs/15 6.84。ユーザーの選択、2026-10-14 の案 T1 ＋ 細い流れのバーを、演出と同じ平らな図形に）: 画面の上の辺から
    /// 下がる墨の台形（後ろに画面の色の台形）に、小さな見出し（TIME / OVERTIME）と大きな数字、下の縁に試合全体の残り。その下に試合の流れの
    /// バー（試合の始まりから終わりまでを 1 本の線にして、今の位置、拠点が移る時刻の ◆、100 枚のコインが出る時刻の虹色の点）。
    /// 図形は HudCanvas で毎フレーム描く（画像は持たない）。座標は OnGUI の座標。
    /// </summary>
    public sealed class TimerPlate
    {
        public const int Width = 250;
        public const int Height = 92;
        public const float TimelineWidth = 300f;
        /// <summary>台形の下の辺の両端が、上の辺より内側に入る割合（幅に対して）。</summary>
        public const float Slant = 0.12f;

        /// <summary>台形の右の斜めの縁が、1 ピクセル下がるごとに左へ寄る量（ピクセル）。お知らせの札の斜めの縁を合わせる。</summary>
        public const float EdgeSlope = Width * Slant / Height;

        /// <summary>いつもの色（注意の色でないとき。後ろの台形と残りの線）。</summary>
        public static readonly Color Accent = new Color(0.31f, 0.84f, 1f);

        /// <summary>試合の流れのバーに置く印（試合の始まり 0 から時間切れ 1 までの位置）。</summary>
        public struct Timeline
        {
            /// <summary>今の位置（0〜1。負なら流れのバーを出さない）。</summary>
            public float Progress;

            /// <summary>100 枚のコインが出る位置（0〜1。負ならない）。</summary>
            public float Jackpot;

            /// <summary>拠点が移る位置（0〜1）。</summary>
            public List<float> BankMoves;
        }

        /// <summary>試合の流れのバーの印を、ルールから求める（時間の制限がなければ Progress が負）。</summary>
        public static Timeline TimelineOf(MatchRules rules, int tick, List<float> bankMoves)
        {
            bankMoves.Clear();
            var timeline = new Timeline { Progress = -1f, Jackpot = -1f, BankMoves = bankMoves };
            if (rules == null || !rules.HasTimeLimit)
            {
                return timeline;
            }
            float duration = rules.DurationTicks;
            timeline.Progress = Mathf.Clamp01((tick - rules.CountdownTicks) / duration);
            int jackpot = FieldCoinRules.JackpotSpawnTick(rules);
            if (jackpot >= 0)
            {
                timeline.Jackpot = Mathf.Clamp01((jackpot - rules.CountdownTicks) / duration);
            }
            for (int move = rules.BankMoveIntervalTicks; move < rules.DurationTicks; move += rules.BankMoveIntervalTicks)
            {
                bankMoves.Add(move / duration);
            }
            return timeline;
        }

        /// <summary>上の辺の中央が centerX のときの、高さ y（OnGUI の座標）での台形の右の縁の x。</summary>
        public static float RightEdgeAt(float centerX, float y)
        {
            return centerX + Width * 0.5f - EdgeSlope * Mathf.Clamp(y, 0f, Height);
        }

        /// <summary>
        /// 札を、上の辺の中央 centerX に描く。label は見出し、digits は数字、remaining は試合全体の残り（0〜1。負なら線を出さない）、
        /// scale は数字の脈打ち（1 がふつう）。返り値は札（と流れのバー）の下の y。
        /// </summary>
        public float Draw(float centerX, string label, string digits, Color digitsColor, float remaining, float scale, Timeline timeline)
        {
            Color accent = digitsColor == Color.white ? Accent : digitsColor;
            bool line = timeline.Progress >= 0f;
            if (HudCanvas.Painting)
            {
                ShapeBrush b = HudCanvas.Begin(new Vector2(centerX, 0f));
                HudSkin.Timer(b, Width, Height, Width * Slant, label, digits, digitsColor, accent, remaining, scale);
                if (line)
                {
                    b.Save();
                    b.Move(0f, -Height - 15f);
                    PaintTimeline(b, timeline);
                    b.Restore();
                }
                HudCanvas.End();
            }
            return Height + (line ? 24f : 6f);
        }

        // 試合の流れのバー（原点はバーの真ん中）。
        private static void PaintTimeline(ShapeBrush b, Timeline timeline)
        {
            const float left = -TimelineWidth * 0.5f;
            b.Slant(0f, 0f, TimelineWidth + 8f, 8f, Skin.Lean, Skin.Ink);
            float run = TimelineWidth * timeline.Progress;
            b.Slant(left + run * 0.5f, 0f, run, 4f, Skin.Lean, Color.white);
            if (timeline.BankMoves != null)
            {
                foreach (float move in timeline.BankMoves)
                {
                    var at = new Vector2(left + TimelineWidth * move, 0f);
                    b.Diamond(at, 9f, Skin.Ink);
                    b.Diamond(at, 6f, move <= timeline.Progress ? Color.Lerp(Accent, Skin.Ink, 0.55f) : Accent);
                }
            }
            if (timeline.Jackpot >= 0f)
            {
                var at = new Vector2(left + TimelineWidth * timeline.Jackpot, 0f);
                b.Regular(at, 9f, 16, 0f, Skin.Ink);
                b.Regular(at, 6.5f, 16, 0f, Color.HSVToRGB(Mathf.Repeat(Time.time / 1.6f, 1f), 0.7f, 1f));
            }
            b.Slant(left + run, 0f, 9f, 21f, Skin.Lean, Skin.Ink);
            b.Slant(left + run, 0f, 5f, 17f, Skin.Lean, Color.white);
        }

        internal static Texture2D Create(string name, int width, int height, System.Func<int, int, float> alpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[width * height];
            for (int yFromTop = 0; yFromTop < height; yFromTop++)
            {
                int row = (height - 1 - yFromTop) * width;
                for (int x = 0; x < width; x++)
                {
                    pixels[row + x] = new Color(1f, 1f, 1f, alpha(x, yFromTop));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
