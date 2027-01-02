using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Tutorial
{
    /// <summary>
    /// チュートリアル（docs/23 T10-19）のステージの中の目印（線で描く）。どこへ行けばよいかを、文ではなく動きで見せる:
    /// - 輪: 脈打つ輪と、外へ広がって消える波紋（目標の場所）。
    /// - 菱形: アンカーを囲んで脈打つ菱形と波紋（ここにつなぐ）。
    /// - 矢印: 自分から目標へ流れていく「›」の列（行く向き）。
    /// 状態は持たず、毎フレーム Set〜 で場所を渡し、渡さなかった目印は隠す（Begin〜End の間に渡す）。
    /// </summary>
    public sealed class TutorialMarkers
    {
        private const int RingSegments = 48;
        private const float Depth = -0.6f;
        private const int ChevronCount = 4;

        private readonly Transform _root;
        private readonly Material _material;
        private readonly List<LineRenderer> _lines = new List<LineRenderer>();
        private int _used;

        public TutorialMarkers(Transform parent, Material material)
        {
            _root = new GameObject("TutorialMarkers").transform;
            _root.SetParent(parent, false);
            _material = material;
        }

        /// <summary>このフレームに出している線の数（テスト用）。</summary>
        public int VisibleLines { get; private set; }

        public void Begin()
        {
            _used = 0;
        }

        public void End()
        {
            VisibleLines = _used;
            for (int i = _used; i < _lines.Count; i++)
            {
                if (_lines[i].enabled)
                {
                    _lines[i].enabled = false;
                }
            }
        }

        /// <summary>中心 center・半径 radius の輪（脈打つ）と、広がる波紋。</summary>
        public void Ring(Vector2 center, float radius, Color color, float time)
        {
            float pulse = 1f + 0.06f * Mathf.Sin(time * 6f);
            Circle(center, radius * pulse, 0.12f, color);
            float wave = Mathf.Repeat(time, 1.2f) / 1.2f;
            Circle(center, radius * (1f + 0.7f * wave), 0.07f, new Color(color.r, color.g, color.b, color.a * (1f - wave)));
        }

        /// <summary>
        /// 物が現れた所の光（k は 0〜1 の進み。1 回だけ）: 速く広がって細くなる輪と、少し遅れて追う輪。初めの一瞬は小さく明るい輪で目を引く。
        /// </summary>
        public void Burst(Vector2 center, float size, Color color, float k)
        {
            k = Mathf.Clamp01(k);
            float open = 1f - (1f - k) * (1f - k) * (1f - k);
            Circle(center, Mathf.Max(0.05f, size * open), Mathf.Lerp(0.28f, 0.03f, k), new Color(color.r, color.g, color.b, 1f - k));
            float late = Mathf.Clamp01((k - 0.18f) / 0.82f);
            if (late > 0f)
            {
                float follow = 1f - (1f - late) * (1f - late);
                Circle(center, Mathf.Max(0.05f, size * 0.7f * follow), Mathf.Lerp(0.14f, 0.02f, late),
                    new Color(1f, 1f, 1f, 0.8f * (1f - late)));
            }
        }

        /// <summary>中心 center を囲む菱形（脈打つ）と、広がる波紋。</summary>
        public void Diamond(Vector2 center, float size, Color color, float time)
        {
            float pulse = 1f + 0.12f * Mathf.Sin(time * 7f);
            Rhombus(center, size * pulse, 0.12f, color);
            float wave = Mathf.Repeat(time, 1f);
            Rhombus(center, size * (1f + 1.2f * wave), 0.06f, new Color(color.r, color.g, color.b, color.a * (1f - wave)));
        }

        /// <summary>from から to へ流れる「›」の列（近ければ出さない）。</summary>
        public void Chevrons(Vector2 from, Vector2 to, Color color, float time)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            const float start = 1.2f;
            float usable = Mathf.Min(length - 1.4f, 7f) - start;
            if (usable < 0.8f)
            {
                return;
            }
            Vector2 dir = delta / length;
            var side = new Vector2(-dir.y, dir.x);
            for (int i = 0; i < ChevronCount; i++)
            {
                float k = Mathf.Repeat(time * 0.9f + (float)i / ChevronCount, 1f);
                Vector2 tip = from + dir * (start + usable * k);
                float alpha = Mathf.Sin(k * Mathf.PI);
                LineRenderer line = Next(3, 0.09f, new Color(color.r, color.g, color.b, color.a * alpha), loop: false);
                line.SetPosition(0, At(tip - dir * 0.35f + side * 0.3f));
                line.SetPosition(1, At(tip));
                line.SetPosition(2, At(tip - dir * 0.35f - side * 0.3f));
            }
        }

        private void Circle(Vector2 center, float radius, float width, Color color)
        {
            LineRenderer line = Next(RingSegments, width, color, loop: true);
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                line.SetPosition(i, At(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius));
            }
        }

        private void Rhombus(Vector2 center, float size, float width, Color color)
        {
            LineRenderer line = Next(4, width, color, loop: true);
            line.SetPosition(0, At(center + new Vector2(0f, size)));
            line.SetPosition(1, At(center + new Vector2(size, 0f)));
            line.SetPosition(2, At(center + new Vector2(0f, -size)));
            line.SetPosition(3, At(center + new Vector2(-size, 0f)));
        }

        private static Vector3 At(Vector2 point) => new Vector3(point.x, point.y, Depth);

        private LineRenderer Next(int points, float width, Color color, bool loop)
        {
            LineRenderer line;
            if (_used < _lines.Count)
            {
                line = _lines[_used];
            }
            else
            {
                var go = new GameObject($"Marker{_lines.Count}");
                go.transform.SetParent(_root, false);
                line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = _material;
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.numCapVertices = 2;
                line.numCornerVertices = 2;
                _lines.Add(line);
            }
            _used++;
            line.enabled = true;
            line.loop = loop;
            line.positionCount = points;
            line.widthMultiplier = width;
            line.startColor = color;
            line.endColor = color;
            return line;
        }
    }
}
