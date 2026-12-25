using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// タイトルロゴの演出の時間の流れ（秒）。ワイヤーは角（キーフレーム）ごとにイーズアウトし、直線では速く、角で急に止まる
    /// （ユーザーの要望、2026-11-16）。
    /// </summary>
    public static class TitleLogoTimeline
    {
        public const float LetterStagger = 0.045f;
        public const float LetterSeconds = 0.42f;
        public const float LetterSlide = 22f;
        public const float FrameDelay = 0.28f;
        public const float FrameSeconds = 0.4f;
        public const float WireStart = 0.4f;
        /// <summary>区間の時間 = 基本 + 長さ × 係数（長い区間ほど少し長いが、速さは長い区間ほど速い）。</summary>
        public const float SegmentBase = 0.09f;
        public const float SegmentPerUnit = 0.00042f;
        /// <summary>角で止まっている時間。</summary>
        public const float CornerHold = 0.035f;
        public const float PulseSeconds = 0.3f;
        public const float PopSeconds = 0.34f;
        public const float RingSeconds = 0.46f;

        private static readonly float[] Starts = BuildStarts();

        /// <summary>曲がる角の数（ワイヤーの点のうち始まりとアンカーの中心を除く）。</summary>
        public static int CornerCount => TitleLogoShape.WirePointCount - 2;

        /// <summary>区間 k（k 番目の点から k+1 番目の点まで）の始まりの時刻と長さ。</summary>
        public static float SegmentStart(int k) => Starts[k];
        public static float SegmentSeconds(int k) =>
            SegmentBase + SegmentPerUnit * (TitleLogoShape.WireLengthTo(k + 1) - TitleLogoShape.WireLengthTo(k));

        /// <summary>k 番目の点に着く時刻（1 は最初の角、最後はアンカーにつながる時刻）。</summary>
        public static float ArriveAt(int point) => Starts[point - 1] + SegmentSeconds(point - 1);

        /// <summary>アンカーにつながる時刻。</summary>
        public static float ConnectAt => ArriveAt(TitleLogoShape.WirePointCount - 1);

        /// <summary>演出が終わる時刻。</summary>
        public static float Duration => ConnectAt + Mathf.Max(PopSeconds, RingSeconds);

        /// <summary>時刻 t に描くワイヤーの長さ。</summary>
        public static float WireLength(float t)
        {
            int segments = TitleLogoShape.WirePointCount - 1;
            if (t >= ConnectAt)
            {
                return TitleLogoShape.WireTotal;
            }
            for (int k = segments - 1; k >= 0; k--)
            {
                if (t < Starts[k])
                {
                    continue;
                }
                float p = Mathf.Clamp01((t - Starts[k]) / SegmentSeconds(k));
                float from = TitleLogoShape.WireLengthTo(k);
                float to = TitleLogoShape.WireLengthTo(k + 1);
                return Mathf.Lerp(from, to, OutQuart(p));
            }
            return 0f;
        }

        /// <summary>文字 i の濃さと、左からのずれ。</summary>
        public static void Letter(float t, int i, out float alpha, out float shift)
        {
            float p = Mathf.Clamp01((t - i * LetterStagger) / LetterSeconds);
            alpha = UiEase.OutCubic(p);
            shift = -LetterSlide * (1f - UiEase.OutCubic(p));
        }

        /// <summary>アンカーの枠の濃さと大きさ（出てくるときと、つながったときのふくらみ）。</summary>
        public static void Frame(float t, out float alpha, out float scale)
        {
            float p = Mathf.Clamp01((t - FrameDelay) / FrameSeconds);
            alpha = UiEase.OutCubic(p);
            scale = Mathf.LerpUnclamped(0.82f, 1f, UiEase.OutBack(p, 1.6f));
            float c = t - ConnectAt;
            if (c >= 0f && c < PopSeconds)
            {
                // つながった瞬間に 6% ふくらんで戻る。
                float q = c / PopSeconds;
                scale *= 1f + 0.06f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(q * 1.6f)) * (1f - q);
            }
        }

        /// <summary>中の菱形の大きさ（つながるまで 0。つながるとはねて 1）。</summary>
        public static float InnerScale(float t)
        {
            float c = t - ConnectAt;
            if (c < 0f)
            {
                return 0f;
            }
            return Mathf.Max(0f, UiEase.OutBack(Mathf.Clamp01(c / PopSeconds), 2.2f));
        }

        /// <summary>角 k（0 が最初の角）の小さな菱形の輪（出ていれば true。中心から角までと濃さ）。</summary>
        public static bool CornerPulse(float t, int k, out float half, out float alpha)
        {
            float c = t - ArriveAt(k + 1);
            if (c < 0f || c >= PulseSeconds)
            {
                half = 0f;
                alpha = 0f;
                return false;
            }
            float p = c / PulseSeconds;
            half = Mathf.Lerp(6f, 21f, UiEase.OutCubic(p));
            alpha = 0.85f * (1f - p);
            return true;
        }

        /// <summary>つながったときに枠から広がる輪（出ていれば true。枠に対する大きさと濃さ）。</summary>
        public static bool ConnectRing(float t, out float scale, out float alpha)
        {
            float c = t - ConnectAt;
            if (c < 0f || c >= RingSeconds)
            {
                scale = 0f;
                alpha = 0f;
                return false;
            }
            float p = c / RingSeconds;
            scale = Mathf.Lerp(1f, 1.38f, UiEase.OutCubic(p));
            alpha = 0.6f * (1f - p);
            return true;
        }

        public static float OutQuart(float p)
        {
            float q = 1f - Mathf.Clamp01(p);
            return 1f - q * q * q * q;
        }

        private static float[] BuildStarts()
        {
            int segments = TitleLogoShape.WirePointCount - 1;
            var starts = new float[segments];
            float t = WireStart;
            for (int k = 0; k < segments; k++)
            {
                starts[k] = t;
                t += SegmentBase + SegmentPerUnit * (TitleLogoShape.WireLengthTo(k + 1) - TitleLogoShape.WireLengthTo(k)) + CornerHold;
            }
            return starts;
        }
    }
}
