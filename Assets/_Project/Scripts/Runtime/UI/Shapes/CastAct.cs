using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.UI.Shapes
{
    /// <summary>
    /// キャラクター選択の後ろの絵（docs/15 6.80。白い背景の右、3D モデルと技の札の後ろ）。今の時刻だけから描く。
    /// - 選んでいる間: キャラクターの色の斜めの帯（モデルの後ろ）と、キャラクターの名前の大きな縁だけの文字が、3 段でゆっくり流れる。
    /// - 選ぶキャラクターが変わったとき: 斜めの縁が左から右へ走り、通った所から新しい名前になる。帯は下から新しい色が押し上げる。
    /// - 決めたとき: 帯が細く縮んでから、画面いっぱいに開く。名前の単語が、幅いっぱいの大きさで 1 つずつ叩きつけられる（最後の単語は <see cref="SecondHit"/>。
    ///   音 CharacterDecide の判の音と「READY!」の判）。その後、帯に戻って、文字は塗った文字になる。
    /// </summary>
    public sealed class CastAct
    {
        /// <summary>決めてから、最後の単語が叩きつけられるまで（秒）。</summary>
        public const float SecondHit = 0.37f;

        /// <summary>決めた演出の長さ（秒）。</summary>
        public const float DecideSeconds = 1.05f;

        /// <summary>変わったときの演出の長さ（秒）。</summary>
        public const float ChangeSeconds = 0.4f;

        private const float FirstHit = 0.16f;
        private const float Squeeze = 0.05f;
        private const float Leave = 0.72f;

        /// <summary>帯の真ん中（モデルの真ん中）と幅。</summary>
        public const float BandX = 88f;
        private const float BandWidth = 330f;

        // 決めたときの単語を収める範囲（白い背景の右から、画面の右の端まで）。
        private const float WordsLeft = -290f;

        public struct Look
        {
            public string Name;
            public string Before;
            public Color Color;
            public Color ColorBefore;

            /// <summary>キャラクターが変わってから・決めてから（決めていなければ負）・通しの時刻（秒）。</summary>
            public float Since;
            public float Decide;
            public float Time;

            /// <summary>光の強さ（A-6 の設定。0〜1）。</summary>
            public float Flash;
        }

        private readonly List<string> _words = new List<string>();
        private string _split = string.Empty;

        public void Paint(ShapeBrush b, float width, in Look look)
        {
            float half = width * 0.5f + 20f;
            float slant = ScreenCuts.Slant;
            bool deciding = look.Decide >= 0f && look.Decide < DecideSeconds;
            // 名前の文字: 斜めの縁が左から右へ走り、通った所から新しい名前になる。
            float wipe = UiEase.Glide(UiEase.Span(look.Since, 0f, 0.26f));
            float edge = Mathf.Lerp(-half - 500f, half + 420f, wipe);
            var normal = new Vector2(1f, -slant).normalized;
            float speed = look.Decide >= 0f ? Rush(look.Decide) : 0f;
            if (wipe < 1f)
            {
                b.Save();
                b.ClipHalf(new Vector2(edge, 0f), normal);
                Wall(b, half, look.Before, look.ColorBefore, look.Time, 0f, 0f, false);
                b.Restore();
                b.Save();
                b.ClipHalf(new Vector2(edge, 0f), -normal);
                Wall(b, half, look.Name, look.Color, look.Time, (1f - UiEase.Expo(UiEase.Span(look.Since, 0f, ChangeSeconds))) * 520f, 0f, false);
                b.Restore();
                b.Slant(edge, 0f, 10f, 1120f, slant, look.Color);
                b.Slant(edge + 26f, 0f, 4f, 1120f, slant, Color.white);
            }
            else
            {
                Wall(b, half, look.Name, look.Color, look.Time, 0f, speed, look.Decide >= 0f);
            }

            // 帯: 新しい色が、前の色を下から押し上げる。
            float push = UiEase.Expo(UiEase.Span(look.Since, 0.02f, 0.24f));
            float line = Mathf.Lerp(-580f, 580f, push);
            float w = BandWidth;
            if (deciding)
            {
                float open = UiEase.Expo(UiEase.Span(look.Decide, Squeeze, 0.13f));
                float close = UiEase.InOutCubic(UiEase.Span(look.Decide, Leave, DecideSeconds - Leave));
                w = Mathf.Lerp(Mathf.Lerp(BandWidth, BandWidth * 0.45f, UiEase.OutCubic(UiEase.Span(look.Decide, 0f, Squeeze))), width + 1200f, open);
                w = Mathf.Lerp(w, BandWidth, close);
            }
            if (push < 1f)
            {
                Band(b, line, 580f, w, look.ColorBefore, look.Time);
            }
            Band(b, -580f, line, w, look.Color, look.Time);
            if (push > 0f && push < 1f)
            {
                b.Rect(BandX + line * slant, line, w + 60f, 14f, Color.white);
            }
            if (deciding)
            {
                Decide(b, width, look);
            }
        }

        // 決めた後の文字の流れの、足す分（決めた瞬間に速く流れて、止まりながらいつもの速さへ）。
        private static float Rush(float decide) => 2600f * (1f - Mathf.Pow(1f - UiEase.Clamp01(decide / 1.1f), 3f)) / 3f;

        // 名前の大きな文字の 3 段。enter は横のずれ（新しい名前が入ってくる）、rush は決めたときに足す流れ、filled なら塗った文字。
        private static void Wall(ShapeBrush b, float half, string name, Color color, float time, float enter, float rush, bool filled)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }
            const float Size = 236f;
            const float Tracking = 0.05f;
            float step = ShapeBrush.Width(name, Size, Tracking) + 190f;
            for (int row = 0; row < 3; row++)
            {
                float y = 338f - row * 338f;
                int dir = row == 1 ? -1 : 1;
                float shift = Mathf.Repeat(time * 44f + rush + row * step * 0.37f, step);
                float x = (dir > 0 ? -half - step : -half - step * 2f) + shift * dir + (dir < 0 ? step : 0f) + enter * dir;
                Color tone = row == 1 ? ActParts.Fade(Color.Lerp(color, Color.white, 0.25f), 0.62f) : ActParts.Fade(Color.white, 0.46f);
                b.Save();
                b.Move(0f, y);
                b.Lean(ScreenCuts.Slant);
                while (x < half + 200f)
                {
                    if (x + step > -half - 100f)
                    {
                        if (filled && row == 1)
                        {
                            b.Text(name, x, -Size * 0.5f, Size, 0f, ActParts.Fade(color, 0.55f), Tracking);
                        }
                        else
                        {
                            b.TextOutline(name, x, -Size * 0.5f, Size, 0f, 4f, tone, Tracking);
                        }
                    }
                    x += step;
                }
                b.Restore();
            }
        }

        // 色の帯（bottom から top まで）。左に網点のぼかし、右に白い細い線。
        private static void Band(ShapeBrush b, float bottom, float top, float w, Color color, float time)
        {
            if (top - bottom < 1f)
            {
                return;
            }
            float slant = ScreenCuts.Slant;
            float mid = (top + bottom) * 0.5f;
            float x = BandX + mid * slant;
            float h = top - bottom;
            b.Slant(x, mid, w, h, slant, ActParts.Fade(color, 0.94f));
            // 中の細い縞（流れる）。
            b.Save();
            b.ClipRect(0f, mid, 4000f, h);
            Color shade = Color.Lerp(color, ActParts.Ink, 0.12f);
            float left = BandX - w * 0.5f;
            int count = Mathf.CeilToInt(w / 60f);
            for (int i = 0; i < count; i++)
            {
                float s = i * 60f + Mathf.Repeat(time * 14f, 60f);
                float cut = Mathf.Min(s + 16f, w) - s;
                if (cut > 0f)
                {
                    b.Slant(left + s + cut * 0.5f, 0f, cut, 1180f, slant, shade);
                }
            }
            // 左の縁の外に、だんだん小さくなる点の列。
            for (int column = 0; column < 4; column++)
            {
                float dot = 11f - column * 2.6f;
                for (int i = 0; i < 26; i++)
                {
                    float y = -560f + i * 44f + (column % 2) * 22f;
                    b.Diamond(new Vector2(left - 20f - column * 24f + y * slant, y), dot, ActParts.Fade(color, 0.94f));
                }
            }
            b.Slant(BandX + w * 0.5f + 16f, 0f, 9f, 1180f, slant, Color.white);
            b.Slant(BandX + w * 0.5f + 32f, 0f, 3f, 1180f, slant, ActParts.Fade(color, 0.94f));
            b.Restore();
        }

        private void Decide(ShapeBrush b, float width, in Look look)
        {
            float t = look.Decide;
            float right = width * 0.5f;
            float slant = ScreenCuts.Slant;
            float shake = Hit(t, FirstHit, 7f) + Hit(t, SecondHit, 15f);
            float gone = UiEase.InCubic(UiEase.Span(t, Leave - 0.04f, 0.2f));
            b.Save();
            b.Move(ActParts.Noise(7, (int)(t * 60f)) * shake - shake * 0.5f, ActParts.Noise(9, (int)(t * 60f)) * shake - shake * 0.5f);
            // 叩きつけるたびに走る、斜めの向きの速さの線。
            float streak = t < SecondHit ? UiEase.Span(t, Squeeze, 0.3f) : UiEase.Span(t, SecondHit - 0.02f, 0.4f);
            if (streak > 0f && streak < 1f)
            {
                var along = new Vector2(slant, 1f).normalized;
                for (int i = 0; i < 26; i++)
                {
                    float n = ActParts.Noise(t < SecondHit ? 3 : 5, i * 2);
                    float m = ActParts.Noise(t < SecondHit ? 3 : 5, i * 2 + 1);
                    float x = Mathf.Lerp(-700f, right + 200f, n);
                    float at = Mathf.Lerp(-1300f, 1300f, UiEase.Clamp01(streak * 1.5f - m * 0.5f));
                    float length = 260f + 420f * m;
                    float thick = 3f + 9f * n * (1f - streak);
                    Vector2 mid = new Vector2(x, 0f) + along * at;
                    b.Quad(mid - along * length * 0.5f, mid + new Vector2(-thick, 0f), mid + along * length * 0.5f, mid + new Vector2(thick, 0f),
                        i % 3 == 0 ? Color.white : Color.Lerp(look.Color, ActParts.Ink, 0.22f));
                }
            }
            // 2 回目の当たり: 星形の爆発と、広がる斜めの枠。
            float s = t - SecondHit;
            if (s >= 0f)
            {
                float burst = UiEase.Expo(UiEase.Span(s, 0f, 0.3f));
                float fade = 1f - UiEase.InCubic(UiEase.Span(s, 0.1f, 0.26f));
                if (fade > 0f)
                {
                    ActParts.Star(b, new Vector2(300f, -40f), (520f + 420f * burst) * fade, 5, Color.white, 13);
                    ActParts.Star(b, new Vector2(300f, -40f), (430f + 300f * burst) * fade, 11, Color.Lerp(look.Color, Color.white, 0.35f), 13);
                }
                for (int i = 0; i < 3; i++)
                {
                    float p = UiEase.Span(s, i * 0.05f, 0.5f);
                    float thin = (1f - p) * (1f - p);
                    if (p > 0f && thin > 0.01f)
                    {
                        b.Ring(new Vector2(300f, -40f), 260f + (900f + 260f * i) * UiEase.Expo(p), 46f * thin, 4, 0f, i == 1 ? Color.white : ActParts.Ink);
                    }
                }
                ActParts.Shards(b, new Vector2(300f, -40f), 21, 22, 90f, 180f, 200f, 1000f, 62f, UiEase.Span(s, 0f, 0.6f), Color.white, ActParts.Ink, look.Color);
            }
            Words(b, look, right - 40f, gone);
            b.Restore();
            // 当たった 2 コマだけ白く。
            float white = Mathf.Max(Flash(t, FirstHit) * 0.45f, Flash(t, SecondHit) * 0.85f) * look.Flash;
            if (white > 0f)
            {
                b.Rect(0f, 0f, width + 40f, 1120f, ActParts.Fade(Color.white, white));
            }
        }

        // 名前の単語を、幅いっぱいの大きさで上から並べて叩きつける。
        private void Words(ShapeBrush b, in Look look, float right, float gone)
        {
            if (_split != look.Name)
            {
                _split = look.Name ?? string.Empty;
                _words.Clear();
                foreach (string word in _split.Split(' '))
                {
                    if (word.Length > 0)
                    {
                        _words.Add(word);
                    }
                }
            }
            if (_words.Count == 0 || gone >= 1f)
            {
                return;
            }
            float room = right - WordsLeft - 150f;
            float total = 0f;
            for (int i = 0; i < _words.Count; i++)
            {
                total += SizeOf(_words[i], room);
            }
            total += 46f * (_words.Count - 1);
            float y = total * 0.5f - 30f;
            for (int i = 0; i < _words.Count; i++)
            {
                float size = SizeOf(_words[i], room);
                float mid = y - size * 0.5f;
                y -= size + 46f;
                float hit = _words.Count == 1 ? SecondHit : Mathf.Lerp(FirstHit, SecondHit, i / (float)(_words.Count - 1));
                float land = look.Decide - (hit - 0.07f);
                if (land <= 0f)
                {
                    continue;
                }
                // 大きい所から当たって、少し沈んで戻る。
                float p = UiEase.Clamp01(land / 0.07f);
                float scale = p < 1f ? Mathf.Lerp(2.6f, 0.96f, UiEase.InCubic(p)) : 1f - 0.04f * UiEase.Spring(UiEase.Clamp01((land - 0.07f) / 0.3f), 1.5f, 5f);
                float x = (WordsLeft + right) * 0.5f + mid * ScreenCuts.Slant;
                b.Save();
                b.Move(x + gone * 1500f * (i % 2 == 0 ? 1f : -1f), mid);
                b.Lean(ScreenCuts.Slant);
                b.Scale(scale);
                b.Alpha *= p;
                b.Text(_words[i], 13f, -size * 0.5f - 13f, size, 0.5f, ActParts.Ink, 0.05f);
                b.TextOutline(_words[i], 0f, -size * 0.5f, size, 0.5f, 16f, ActParts.Ink, 0.05f);
                b.Text(_words[i], 0f, -size * 0.5f, size, 0.5f, Color.white, 0.05f);
                b.Restore();
            }
        }

        // 単語が room の幅に収まる、いちばん大きい字の高さ。
        private static float SizeOf(string word, float room) => Mathf.Min(300f, room / Mathf.Max(0.1f, ShapeBrush.Width(word, 1f, 0.05f)));

        private static float Hit(float t, float at, float size) => t < at ? 0f : size * Mathf.Pow(1f - UiEase.Clamp01((t - at) / 0.26f), 2f);

        private static float Flash(float t, float at) => t >= at && t < at + 0.034f ? 1f : 0f;
    }
}
