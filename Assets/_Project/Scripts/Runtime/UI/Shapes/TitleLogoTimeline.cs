using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// タイトルロゴを出すときの時間の流れ（秒）。文字とアンカーの枠が並ぶのとほぼ同時に、ワイヤーが加速しながら一息で走り抜けて、アンカーに
    /// 刺さる。角では止まらない（前は角ごとに止まっていたが、長く感じるので短くした。2026-12-26 のユーザーの要望。docs/15 6.82）。
    /// </summary>
    public static class TitleLogoTimeline
    {
        public const float LetterStagger = 0.02f;
        public const float LetterSeconds = 0.24f;
        public const float LetterSlide = 22f;
        public const float FrameDelay = 0.08f;
        public const float FrameSeconds = 0.26f;
        /// <summary>ワイヤーが走り出す時刻と、アンカーに刺さるまでの長さ。</summary>
        public const float WireStart = 0.24f;
        public const float WireSeconds = 0.2f;
        // 走る速さの伸び（大きいほど、後ろほど速い）。
        private const float Rush = 1.6f;
        public const float PulseSeconds = 0.3f;
        public const float PopSeconds = 0.34f;
        public const float RingSeconds = 0.46f;

        /// <summary>曲がる角の数（ワイヤーの点のうち始まりとアンカーの中心を除く）。</summary>
        public static int CornerCount => TitleLogoShape.WirePointCount - 2;

        /// <summary>アンカーにつながる時刻。</summary>
        public const float ConnectAt = WireStart + WireSeconds;

        /// <summary>演出が終わる時刻。</summary>
        public static float Duration => ConnectAt + Mathf.Max(PopSeconds, RingSeconds);

        /// <summary>走った時間の割合 p（0〜1）で、道のりのどこまで進んだか（0〜1）。</summary>
        public static float Run(float p) => Mathf.Pow(Mathf.Clamp01(p), Rush);

        /// <summary>道のりの割合 way を通る、走った時間の割合（<see cref="Run"/> の逆）。</summary>
        public static float WhenAt(float way) => Mathf.Pow(Mathf.Clamp01(way), 1f / Rush);

        /// <summary>k 番目の点を通る時刻（最後はアンカーにつながる時刻）。</summary>
        public static float ArriveAt(int point) => WireStart + WireSeconds * WhenAt(TitleLogoShape.WireLengthTo(point) / TitleLogoShape.WireTotal);

        /// <summary>時刻 t に描くワイヤーの長さ。</summary>
        public static float WireLength(float t) => TitleLogoShape.WireTotal * Run((t - WireStart) / WireSeconds);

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
    }
}
