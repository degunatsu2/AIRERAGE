using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>
    /// 光のワイヤーの描き方（docs/28 4 章）: 手のひらの先に魔法陣が開き、その真ん中から光の線が伸びる。つながった所には小さな陣が締まる。
    /// 離すと、線は細くちぎれ、陣は少し広がって消える。WireView（本人）と CharacterView（THIEF の分身）が同じ物を使うので、見分けがつかない。
    /// 毎フレーム、出している間は Show、出していない間は Release を呼ぶ。消える途中の絵は、最後に出した所に残る。
    /// </summary>
    public sealed class WireLight
    {
        /// <summary>魔法陣の半径（m）。</summary>
        public const float CircleRadius = 0.6f;

        // 陣が開く時間、離してから線・陣が消える時間（秒）。
        private const float OpenSeconds = 0.16f;
        private const float LineFadeSeconds = 0.13f;
        private const float CircleFadeSeconds = 0.24f;
        private const float LockSeconds = 0.18f;
        private const float LockRadius = 0.42f;

        private static readonly int WidthId = Shader.PropertyToID("_Width");

        private readonly LineRenderer _line;
        private readonly VfxPool _pool;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private VfxKit _kit;
        private bool _out;
        private bool _attached;
        private float _firedAt = -10f;
        private float _lockedAt = -10f;
        private float _releasedAt = -10f;
        private Vector3 _center;
        private Vector3 _tip;
        private Quaternion _facing = Quaternion.identity;
        private Quaternion _lockFacing = Quaternion.identity;
        private Color _color = Color.white;
        private Color _head = Color.white;
        private Color _tail = Color.white;

        /// <summary>線の点（手 → 支点 → 先）。Show の前に入れる。</summary>
        public readonly List<Vector3> Points = new List<Vector3>();

        public WireLight(LineRenderer line, string name)
        {
            _line = line;
            _line.useWorldSpace = true;
            _line.enabled = false;
            _pool = new VfxPool(name);
        }

        /// <summary>魔法陣を出しているか。</summary>
        public bool ShowsCircle => _pool.Shown > 0 && _out;

        /// <summary>魔法陣の真ん中（線の始まり）。</summary>
        public Vector3 CircleCenter => _center;

        /// <summary>
        /// ワイヤーを出す。reach は手から魔法陣までの距離（m）、attached は先がつながっているか、width は帯の幅の倍率。
        /// 線の色は head（手の側）から tail（先の側）、陣の色は color。
        /// </summary>
        public void Show(bool attached, float reach, Color color, Color head, Color tail, float width = 1f)
        {
            _kit = _kit != null ? _kit : VfxKit.Load();
            float time = Time.time;
            if (!_out)
            {
                _out = true;
                _firedAt = time;
                _attached = false;
            }
            if (attached && !_attached)
            {
                _lockedAt = time;
            }
            _attached = attached;
            _color = color;
            _head = head;
            _tail = tail;

            // 線は、手のひらの先の陣の真ん中から始める。
            Vector3 toward = Points[1] - Points[0];
            float length = toward.magnitude;
            Vector2 along = length > 1e-3f ? new Vector2(toward.x, toward.y).normalized : Vector2.right;
            _center = Points[0] + toward * (length > 1e-3f ? Mathf.Min(reach, length * 0.6f) / length : 0f);
            Points[0] = _center;
            _tip = Points[Points.Count - 1];
            _facing = ResonancePainter.Facing(along);
            Vector3 last = _tip - Points[Points.Count - 2];
            _lockFacing = ResonancePainter.Facing(last.sqrMagnitude > 1e-6f ? new Vector2(last.x, last.y) : along, 1.1f);

            _line.positionCount = Points.Count;
            for (int i = 0; i < Points.Count; i++)
            {
                _line.SetPosition(i, Points[i]);
            }
            DrawLine(1f, width);

            _pool.Begin();
            float open = Mathf.Clamp01((time - _firedAt) / OpenSeconds);
            float kick = Mathf.Clamp01(1f - (time - _firedAt) / 0.22f);
            ResonancePainter.Circle(_pool, _kit, _center, _facing, CircleRadius, open, 1f, time - _firedAt, color);
            // 撃った瞬間の光（陣の真ん中）。
            ResonancePainter.Glow(_pool, _kit, _center, Quaternion.identity, 0.42f + 0.4f * kick, 0.6f + 0.8f * kick, 0.3f + 0.7f * kick, color, 0.6f, 3);
            if (attached)
            {
                float locked = Mathf.Clamp01((time - _lockedAt) / LockSeconds);
                float flash = Mathf.Clamp01(1f - (time - _lockedAt) / 0.25f);
                // 広い所から締まる小さな陣（外の輪と結晶だけ）。
                ResonancePainter.Circle(_pool, _kit, _tip, _lockFacing, LockRadius * Mathf.Lerp(2.1f, 1f, ResonancePainter.EaseOut(locked)), Mathf.Max(0.4f, locked), 1f,
                    -(time - _lockedAt) * 0.8f, color, 2);
                ResonancePainter.Glow(_pool, _kit, _tip, Quaternion.identity, 0.36f + 0.7f * flash, 0.7f + 0.9f * flash, 0.25f + 0.75f * flash, color, 0.6f, 3);
            }
            else
            {
                // 飛んでいく先: 十字にきらめく光の玉。
                ResonancePainter.Glow(_pool, _kit, _tip, Quaternion.Euler(0f, 0f, time * 240f), 0.5f, 1.1f, 1f, color, 0.6f, 3);
            }
            _pool.End();
        }

        /// <summary>ワイヤーを出していない（離した直後は、消えていく絵を描く）。</summary>
        public void Release()
        {
            float time = Time.time;
            if (_out)
            {
                _out = false;
                _releasedAt = time;
            }
            float age = time - _releasedAt;
            if (age >= CircleFadeSeconds)
            {
                Hide();
                return;
            }
            DrawLine(1f - age / LineFadeSeconds, 1f);
            float gone = age / CircleFadeSeconds;
            _pool.Begin();
            ResonancePainter.Circle(_pool, _kit, _center, _facing, CircleRadius * (1f + 0.35f * gone), 1f, 1f - gone, time - _firedAt, _color);
            if (_attached)
            {
                ResonancePainter.Circle(_pool, _kit, _tip, _lockFacing, LockRadius * (1f + 0.6f * gone), 1f, 1f - gone, -(time - _lockedAt) * 0.8f, _color, 2);
            }
            _pool.End();
        }

        /// <summary>すぐに全部消す。</summary>
        public void Hide()
        {
            _out = false;
            _releasedAt = -10f;
            if (_line != null)
            {
                _line.enabled = false;
            }
            _pool.Hide();
        }

        public void Dispose()
        {
            _pool.Dispose();
            if (_line != null)
            {
                Object.Destroy(_line.gameObject);
            }
        }

        private void DrawLine(float strength, float width)
        {
            if (strength <= 0f)
            {
                _line.enabled = false;
                return;
            }
            if (_line.sharedMaterial != _kit.Wire)
            {
                _line.sharedMaterial = _kit.Wire;
                _line.textureMode = LineTextureMode.Tile;
                _line.alignment = LineAlignment.View;
                _line.numCornerVertices = 3;
                _line.numCapVertices = 0;
                _line.sortingOrder = 2;
            }
            float band = _kit.Wire.GetFloat(WidthId) * width;
            _line.widthMultiplier = band;
            _line.GetPropertyBlock(_block);
            _block.SetFloat(WidthId, band);
            _line.SetPropertyBlock(_block);
            _line.startColor = new Color(_head.r, _head.g, _head.b, strength);
            _line.endColor = new Color(_tail.r, _tail.g, _tail.b, strength);
            _line.enabled = true;
        }
    }
}
