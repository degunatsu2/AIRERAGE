using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 動物の 3D モデル（docs/16 6.33。tools/animals の道具が書き出す）の骨を、モデルの向きを基準にした角度で動かす。モデルは頭が +X、上が +Y、
    /// 左が +Z。骨ごとの向きの違いは、作ったときの姿勢（Configure で覚える）から打ち消すので、動きのコードは「前足を前へ 20°」のように書ける。
    /// 表示だけ。角度を決めるのは OtterView・DeerView・HeronView。
    /// </summary>
    public sealed class AnimalRig : MonoBehaviour
    {
        [SerializeField] private Transform[] _bones = new Transform[0];
        [Tooltip("作ったときの、骨の回転（親から）")]
        [SerializeField] private Quaternion[] _rest = new Quaternion[0];
        [Tooltip("作ったときの、親の骨の回転（モデルから）")]
        [SerializeField] private Quaternion[] _frames = new Quaternion[0];
        [Tooltip("モデルの点を、作ったときの骨の中の点に直す行列")]
        [SerializeField] private Matrix4x4[] _binds = new Matrix4x4[0];

        private Dictionary<string, int> _index;

        /// <summary>骨の数（テスト用）。</summary>
        public int BoneCount => _bones.Length;

        /// <summary>今の姿勢を、作ったときの姿勢として覚える（プレハブのビルダー用）。</summary>
        public void Configure(Transform[] bones)
        {
            _bones = bones;
            _rest = new Quaternion[bones.Length];
            _frames = new Quaternion[bones.Length];
            _binds = new Matrix4x4[bones.Length];
            Quaternion toModel = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < bones.Length; i++)
            {
                _rest[i] = bones[i].localRotation;
                _frames[i] = toModel * bones[i].parent.rotation;
                _binds[i] = bones[i].worldToLocalMatrix * transform.localToWorldMatrix;
            }
            _index = null;
        }

        /// <summary>この名前の骨があるか。</summary>
        public bool Has(string bone)
        {
            return Index(bone) >= 0;
        }

        /// <summary>
        /// 骨を、作ったときの姿勢から回す（度。親の骨が動いていれば一緒に動く）。pitch は横から見た上げ下げ（+ で頭の側が上がる・足なら前へ出る）、
        /// yaw は上から見た向き（+ で頭の側がカメラの側 −Z を向く）、roll は体の軸のひねり（+ で左の側が下がる）。
        /// weight が 1 より小さければ、今の姿勢から、その割合だけ寄せる。
        /// </summary>
        public void Turn(string bone, float pitch, float yaw = 0f, float roll = 0f, float weight = 1f)
        {
            int i = Index(bone);
            if (i < 0 || _bones[i] == null)
            {
                return;
            }
            Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.forward) * Quaternion.AngleAxis(roll, Vector3.right);
            Quaternion frame = _frames[i];
            Quaternion target = Quaternion.Inverse(frame) * turn * frame * _rest[i];
            _bones[i].localRotation = weight >= 1f ? target : Quaternion.Slerp(_bones[i].localRotation, target, weight);
        }

        /// <summary>骨に付いた点（作ったときの姿勢の、モデルの中の位置）が、今どこにあるか（ワールド）。</summary>
        public Vector3 Point(string bone, Vector3 modelPoint)
        {
            int i = Index(bone);
            return i < 0 || _bones[i] == null ? transform.TransformPoint(modelPoint) : _bones[i].TransformPoint(_binds[i].MultiplyPoint3x4(modelPoint));
        }

        /// <summary>全部の骨を、作ったときの姿勢に戻す。</summary>
        public void Rest()
        {
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] != null)
                {
                    _bones[i].localRotation = _rest[i];
                }
            }
        }

        private int Index(string bone)
        {
            if (_index == null)
            {
                _index = new Dictionary<string, int>();
                for (int i = 0; i < _bones.Length; i++)
                {
                    if (_bones[i] != null)
                    {
                        _index[_bones[i].name] = i;
                    }
                }
            }
            return _index.TryGetValue(bone, out int found) ? found : -1;
        }
    }

    /// <summary>
    /// くり返しの動きの鍵の姿勢（歩き・跳ね。時刻 0〜1 と、関節ごとの角度）を、なめらかな曲線でつなぐ。1 の次は 0 へ続く。
    /// </summary>
    public sealed class GaitCurve
    {
        private readonly float[][] _keys;

        /// <summary>keys は (時刻, 角度, 角度, …) の並び。時刻は 0 から始め、1 より小さく、だんだん大きく。</summary>
        public GaitCurve(params float[][] keys)
        {
            _keys = keys;
        }

        /// <summary>時刻 t（何周目でもよい）の、joint 番目の角度。</summary>
        public float At(float t, int joint)
        {
            t = Mathf.Repeat(t, 1f);
            int n = _keys.Length;
            int b = 0;
            while (b < n && _keys[b][0] <= t)
            {
                b++;
            }
            int a = b - 1;
            float t0 = _keys[a][0];
            float t1 = b < n ? _keys[b][0] : 1f + _keys[0][0];
            float u = (t - t0) / Mathf.Max(1e-5f, t1 - t0);
            float va = _keys[a][joint + 1];
            float vb = _keys[b % n][joint + 1];
            // 前後の鍵から傾きを決める（行きすぎないように、山と谷では傾きを 0 にする）。
            float prevT = a > 0 ? _keys[a - 1][0] : _keys[n - 1][0] - 1f;
            float prevV = _keys[(a + n - 1) % n][joint + 1];
            int c = (b % n + 1) % n;
            float nextT = b + 1 < n ? _keys[b + 1][0] : 1f + _keys[c][0];
            float nextV = _keys[c][joint + 1];
            float ma = Slope(prevV, va, vb, t0 - prevT, t1 - t0) * (t1 - t0);
            float mb = Slope(va, vb, nextV, t1 - t0, nextT - t1) * (t1 - t0);
            float u2 = u * u;
            float u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * va + (u3 - 2f * u2 + u) * ma + (-2f * u3 + 3f * u2) * vb + (u3 - u2) * mb;
        }

        private static float Slope(float before, float at, float after, float dt0, float dt1)
        {
            float s0 = (at - before) / Mathf.Max(1e-5f, dt0);
            float s1 = (after - at) / Mathf.Max(1e-5f, dt1);
            return s0 * s1 <= 0f ? 0f : 2f * s0 * s1 / (s0 + s1);
        }
    }
}
