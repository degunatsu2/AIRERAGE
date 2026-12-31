using System.Collections.Generic;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 円形ゲージを世界の中に描く部品（すべての円形ゲージで同じ見た目。D-76。docs/15 6.86 で、平らな切り絵の絵 <see cref="RingBlade"/> に作り直した）。
    /// - ここが受け持つのは、いつ区切りが塗られた・外れたかを覚えることと、絵を 1 つのメッシュにすること。形・色・動きは RingBlade が決める。
    /// - 出る瞬間は刃が順に滑り込み、0 近くまで減って消えるときは輪が弾ける（それ以外で消えるときは、すぐ消える）。
    /// 頂点の色で塗る（材質は Sprites-Default。縁は画面の MSAA がなめらかにする）。持ち主のシーンに置き、持ち主が Destroy で片付ける。
    /// 見た目だけで、状態は読まない（呼ぶ側が割合を渡す）。
    /// </summary>
    public sealed class SlantedRingGauge
    {
        public const int Segments = RingBlade.Segments;
        private const float FinishFraction = 0.06f;

        // 描いている間だけ使う筆（どのゲージも、描いたらすぐ自分のメッシュへ写す）。
        private static readonly ShapeBrush Brush = new ShapeBrush();
        private static readonly Rect Everywhere = new Rect(-100f, -100f, 200f, 200f);

        private readonly GameObject _object;
        private readonly Mesh _mesh;
        private readonly MeshRenderer _renderer;
        private readonly List<Color> _colors = new List<Color>();

        // 区切りごとの、塗られた時刻と外れた時刻（まだなら無限大の昔・無限大の先）。描くときに秒へ直す。
        private readonly float[] _litAt = new float[Segments];
        private readonly float[] _goneAt = new float[Segments];
        private readonly float[] _sinceLit = new float[Segments];
        private readonly float[] _sinceGone = new float[Segments];
        private readonly bool[] _lit = new bool[Segments];

        private bool _showing;
        private float _shownAt = -10f;
        private float _burstAt = -10f;
        private float _lastFraction;
        private float _lastRadius;
        private float _lastWidth;
        private Color _lastColor = Color.white;

        /// <summary>ゲージを描くメッシュを、owner と同じシーンに作る（親は持たない。点は世界の座標）。</summary>
        public SlantedRingGauge(Component owner, string name, int sortingOrder)
        {
            _object = new GameObject(name);
            if (owner != null && owner.gameObject.scene.IsValid())
            {
                SceneManager.MoveGameObjectToScene(_object, owner.gameObject.scene);
            }
            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _object.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = Vfx.VfxKit.Load().Gauge;
            _renderer.sortingOrder = sortingOrder;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        /// <summary>ゲージ（または終わりの弾ける絵）を描いているか。</summary>
        public bool Visible => _renderer != null && _renderer.enabled;

        /// <summary>ゲージを出しているか（終わりの弾ける絵だけのときは false）。</summary>
        public bool Showing => _showing;

        /// <summary>縁（区切りごとの暗い縁）を描いているか（ゲージを出していれば、いつも描く）。</summary>
        public bool ShowsFrame => _showing && Visible;

        /// <summary>最後に描いた先端の位置。</summary>
        public Vector3 Tip { get; private set; }

        /// <summary>
        /// center の周りに、残りの割合 fraction（0〜1）のゲージを描く。radius は輪の半径、width は輪の太さ（m）、z は奥行き。
        /// countdown なら、残りが少ないときに赤で警告する（数え下げのゲージ）。毎フレーム呼ぶ。
        /// </summary>
        public void Draw(Vector3 center, float radius, float width, float fraction, Color color, float z, bool countdown = true)
        {
            float time = Time.time;
            fraction = Mathf.Clamp01(fraction);
            bool first = !_showing;
            if (first)
            {
                _showing = true;
                _shownAt = time;
                _burstAt = -10f;
            }
            Watch(fraction, time, first);
            _lastFraction = fraction;
            _lastRadius = radius;
            _lastWidth = width;
            _lastColor = color;
            _object.transform.position = new Vector3(center.x, center.y, z);
            float angle = fraction * Mathf.PI * 2f;
            Tip = new Vector3(center.x + Mathf.Sin(angle) * radius, center.y + Mathf.Cos(angle) * radius, z);

            Brush.Begin(0f, Everywhere);
            RingBlade.Paint(Brush, new RingBlade.Look
            {
                Radius = radius,
                Width = width,
                Fraction = fraction,
                Color = color,
                Countdown = countdown,
                Age = time - _shownAt,
                Flash = AccessibilitySettings.Current.Flash01,
                SinceLit = _sinceLit,
                SinceGone = _sinceGone,
            });
            Finish();
        }

        /// <summary>隠す。0 近くまで減ったゲージを隠すときは、終わりの弾ける絵を出す（Advance で進める）。</summary>
        public void Hide()
        {
            if (_showing && _lastFraction <= FinishFraction && Time.time - _shownAt > RingBlade.AppearSeconds)
            {
                _burstAt = Time.time;
            }
            _showing = false;
            // シーンを閉じるときは、ゲージの方が先に消えていることがある（OnDisable から呼ばれる）。
            if (!BurstActive() && _renderer != null)
            {
                _renderer.enabled = false;
            }
        }

        /// <summary>終わりの弾ける絵を、すぐに消す（巻き戻しなどで、終わったのではなく消えたとき）。</summary>
        public void Cancel()
        {
            _burstAt = -10f;
            if (!_showing && _renderer != null)
            {
                _renderer.enabled = false;
            }
        }

        /// <summary>隠した後の、終わりの弾ける絵を進める（ゲージを出していない間、毎フレーム呼ぶ）。</summary>
        public void Advance()
        {
            if (_showing)
            {
                return;
            }
            if (!BurstActive())
            {
                if (_renderer.enabled)
                {
                    _renderer.enabled = false;
                }
                return;
            }
            Brush.Begin(0f, Everywhere);
            RingBlade.PaintBurst(Brush, _lastRadius, _lastWidth, Time.time - _burstAt, _lastColor);
            Finish();
        }

        /// <summary>メッシュとその入れ物を片付ける。</summary>
        public void Destroy()
        {
            if (_object != null)
            {
                Object.Destroy(_object);
            }
            if (_mesh != null)
            {
                Object.Destroy(_mesh);
            }
        }

        private bool BurstActive()
        {
            return Time.time - _burstAt < RingBlade.BurstSeconds;
        }

        // 区切りが塗られた・外れた瞬間を覚える（出た瞬間は、初めから塗られている物として、動かさない）。
        private void Watch(float fraction, float time, bool first)
        {
            float filled = fraction * Segments;
            for (int i = 0; i < Segments; i++)
            {
                bool lit = filled > i;
                if (first)
                {
                    _litAt[i] = float.NegativeInfinity;
                    _goneAt[i] = float.PositiveInfinity;
                }
                else if (lit != _lit[i])
                {
                    if (lit)
                    {
                        _litAt[i] = time;
                        _goneAt[i] = float.PositiveInfinity;
                    }
                    else
                    {
                        _goneAt[i] = time;
                    }
                }
                _lit[i] = lit;
                _sinceLit[i] = time - _litAt[i];
                _sinceGone[i] = time - _goneAt[i];
            }
        }

        // 筆で描いた絵を、メッシュへ写す。頂点の色は画面の色（sRGB）なので、材質がそのまま使えるように線形に直す。
        private void Finish()
        {
            _colors.Clear();
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; i < Brush.VertexCount; i++)
            {
                Color color = Brush.Colors[i];
                _colors.Add(linear ? color.linear : color);
            }
            _mesh.Clear();
            _mesh.SetVertices(Brush.Vertices, 0, Brush.VertexCount);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(Brush.Indices, 0, Brush.IndexCount, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (_lastRadius + _lastWidth + 0.5f) * 5f);
            _renderer.enabled = true;
        }
    }
}
