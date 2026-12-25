using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// タイトルロゴ「AIRERAGE」を描く（形は <see cref="TitleLogoShape"/>、出すときの時間の流れは <see cref="TitleLogoTimeline"/>。docs/15 6.44・6.80）。
    /// - 出すとき: 文字が字の下の線から 1 文字ずつせり上がり（線の下は切り抜く）、ワイヤーが角ごとに止まりながら伸びて、アンカーにつながる。
    /// - 出した後: 曲の拍に合わせて、アンカーの中の菱形が拍ごとに小さく膨らみ、小節の頭で枠から輪が広がる。2 小節に 1 回、光がワイヤーを
    ///   伝って、小節の頭でアンカーに届く（届いたときの輪は大きい）。
    /// 座標はロゴのもの（字の高さ 100、y は下向き）。呼ぶ側で、置く場所と大きさ（上下の反転を含む）を決めておく。
    /// </summary>
    public sealed class TitleLogoPainter
    {
        /// <summary>光がワイヤーを伝う間隔（拍）と、伝うのにかかる拍。</summary>
        private const float LightEvery = 8f;
        private const float LightBeats = 1.5f;
        private const float LightLength = 120f;

        private readonly ShapeBrush _brush;
        private readonly TitleLetters _letters;
        private readonly List<Vector2> _wire = new List<Vector2>(16);

        public TitleLogoPainter(ShapeBrush brush)
        {
            _brush = brush;
            _letters = new TitleLetters(brush);
        }

        /// <summary>出し始めてから t 秒の形を描く。beat は曲の拍（負なら、拍に合わせた動きをしない）。</summary>
        public void Paint(float t, float beat, Color ink, Color accent)
        {
            float length = TitleLogoTimeline.WireLength(t);
            if (length > 0f)
            {
                TitleLogoShape.WireUpTo(length, _wire);
                _brush.Bevel(_wire, _wire.Count, TitleLogoShape.WireWidth, accent);
            }
            bool settled = t >= TitleLogoTimeline.Duration;
            float light = settled && beat >= 0f ? Mathf.Repeat(beat, LightEvery) - (LightEvery - LightBeats) : -1f;
            if (light >= 0f)
            {
                Light(UiEase.InCubic(light / LightBeats) * 0.6f + light / LightBeats * 0.4f);
            }
            for (int i = 0; i < TitleLogoShape.LetterCount; i++)
            {
                Letter(t, i, ink);
            }
            Anchor(t, settled ? beat : -1f, ink, accent);
        }

        // 文字 i: 字の下の線の下から、せり上がる。
        private void Letter(float t, int i, Color ink)
        {
            TitleLogoTimeline.Letter(t, i, out float rise, out float shift);
            if (rise <= 0f)
            {
                return;
            }
            if (rise >= 1f)
            {
                _letters.Draw(i, TitleLogoShape.StrokeWidth, 1f, ink);
                return;
            }
            _brush.Save();
            _brush.ClipHalf(new Vector2(0f, TitleLogoShape.Cap), Vector2.down);
            _brush.Move(shift * 0.6f, (1f - rise) * TitleLogoShape.Cap * 1.1f);
            _letters.Draw(i, TitleLogoShape.StrokeWidth, 1f, ink);
            _brush.Restore();
        }

        private void Anchor(float t, float beat, Color ink, Color accent)
        {
            Vector2 center = TitleLogoShape.AnchorCenter;
            float pulse = beat >= 0f ? Mathf.Exp(-5f * (beat - Mathf.Floor(beat))) : 0f;
            TitleLogoTimeline.Frame(t, out float grown, out float scale);
            if (grown > 0f)
            {
                _brush.Ring(center, TitleLogoShape.AnchorHalf * scale * grown * (1f + 0.02f * pulse), TitleLogoShape.FrameWidth * grown, 4, 90f + 90f * (1f - grown), ink);
            }
            float inner = TitleLogoTimeline.InnerScale(t);
            if (inner > 0f)
            {
                _brush.Diamond(center, TitleLogoShape.InnerHalf * inner * (1f + 0.17f * pulse), accent);
            }
            for (int k = 0; k < TitleLogoTimeline.CornerCount; k++)
            {
                if (TitleLogoTimeline.CornerPulse(t, k, out float half, out float left))
                {
                    _brush.Ring(TitleLogoShape.WirePoint(k + 1), half * 1.5f, TitleLogoShape.PulseWidth * 2f * left, 4, 90f, ink);
                }
            }
            if (TitleLogoTimeline.ConnectRing(t, out float ring, out float ringLeft))
            {
                _brush.Ring(center, TitleLogoShape.AnchorHalf * ring, TitleLogoShape.PulseWidth * 4f * ringLeft, 4, 90f, accent);
            }
            if (beat >= 0f)
            {
                // 小節の頭の輪。光が届いた小節は大きい。
                float bar = Mathf.Repeat(beat, 4f);
                bool lit = Mathf.Repeat(beat, LightEvery) < 4f && beat >= LightEvery;
                float p = UiEase.Span(bar, 0f, lit ? 1.4f : 1f);
                if (p < 1f)
                {
                    float far = lit ? 1.9f : 1.32f;
                    _brush.Ring(center, TitleLogoShape.AnchorHalf * Mathf.Lerp(1f, far, UiEase.Expo(p)), (lit ? 9f : 5f) * (1f - p), 4, 90f, accent);
                    if (lit)
                    {
                        _brush.Diamond(center, TitleLogoShape.InnerHalf * (1f - UiEase.OutCubic(p)), ink);
                    }
                }
            }
        }

        // ワイヤーを伝う光（先が p の所。後ろほど細い）。
        private void Light(float p)
        {
            float head = TitleLogoShape.WireTotal * p;
            const int Steps = 6;
            for (int i = 0; i < Steps; i++)
            {
                float to = head - LightLength * i / Steps;
                float from = head - LightLength * (i + 1) / Steps;
                if (to <= 0f)
                {
                    break;
                }
                TitleLogoShape.WireUpTo(Mathf.Max(0.01f, to), _wire);
                Vector2 b = _wire[_wire.Count - 1];
                Vector2 corner = _wire.Count > 1 ? _wire[_wire.Count - 2] : b;
                TitleLogoShape.WireUpTo(Mathf.Max(0.01f, from), _wire);
                Vector2 a = _wire[_wire.Count - 1];
                float width = TitleLogoShape.WireWidth * 0.62f * (1f - i / (float)Steps);
                // 角をまたぐ所は、角で折る。
                if (_wire.Count > 1 && (corner - _wire[_wire.Count - 2]).sqrMagnitude > 0.01f)
                {
                    _brush.Line(a, corner, width, Color.white);
                    a = corner;
                }
                _brush.Line(a, b, width, Color.white);
            }
        }
    }
}
