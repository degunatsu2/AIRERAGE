using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// スタンドの観客（2026-11-30 の要望: 競技場の奥の観客を Kenney の Mini Characters で精巧に）。人と姿勢ごとに焼き込んだ網
    /// （エディタの CrowdBaker が作る）を、1 人ずつの物体にせず GPU のインスタンシングでまとめて描く（千人を超えても描く回数は
    /// 網の数だけ）。盛り上がっている人（_cheer が 0 より大きい人）は、ときどき跳ねる。見た目だけ（試合の状態は読まない。巻き戻しとも
    /// 関係ない）。カメラごとに描く（RenderPipelineManager.beginCameraRendering。メニューの背景のカメラにも映る）。エディタでも描く
    /// （シーンを開いたときと撮影で見えるように）。
    /// </summary>
    [ExecuteAlways]
    public sealed class CrowdView : MonoBehaviour
    {
        // 1 回の描画で送る人数の上限（インスタンシングの 1 回の上限 1023 より少なく）。
        private const int Chunk = 1000;

        [Tooltip("人と姿勢ごとの網（足もとが原点、前は +Z）")]
        [SerializeField] private Mesh[] _meshes = new Mesh[0];
        [Tooltip("観客の材質（インスタンシングを有効にしたもの）")]
        [SerializeField] private Material _material;
        [Tooltip("1 人ずつの足もとの位置（xyz）と向き（w。度）")]
        [SerializeField] private Vector4[] _placements = new Vector4[0];
        [Tooltip("1 人ずつの網の番号")]
        [SerializeField] private int[] _meshIndex = new int[0];
        [Tooltip("1 人ずつの跳ねる高さ（m。0 なら跳ねない）")]
        [SerializeField] private float[] _cheer = new float[0];
        [Tooltip("網の大きさの倍率")]
        [SerializeField] private float _scale = 1f;
        [Tooltip("跳ねる速さ（回/秒）")]
        [SerializeField] private float _cheerRate = 1.6f;

        private Matrix4x4[][] _matrices;
        private int[] _counts;
        // 網ごとの、跳ねる人の（並びの中の番号, 1 人ずつの番号）。
        private int[][] _cheerSlots;
        private Bounds _bounds;
        private int _builtFrame = -1;

        /// <summary>観客の人数（テスト用）。</summary>
        public int Count => _placements.Length;

        /// <summary>網の数（テスト用）。</summary>
        public int MeshCount => _meshes.Length;

        /// <summary>材質（テスト用）。</summary>
        public Material Material => _material;

        /// <summary>網（テスト用）。</summary>
        public Mesh MeshAt(int index) => _meshes[index];

        /// <summary>観客の位置と向き（x・y・z と、y 軸まわりの向きの度。テスト用）。</summary>
        public Vector4 PlacementAt(int index) => _placements[index];

        /// <summary>観客を並べる（シーンのビルダー用）。</summary>
        public void Configure(Mesh[] meshes, Material material, Vector4[] placements, int[] meshIndex, float[] cheer, float scale)
        {
            if (placements.Length != meshIndex.Length || placements.Length != cheer.Length)
            {
                throw new System.ArgumentException("観客の位置・網の番号・跳ねる高さの数がそろっていない");
            }
            _meshes = meshes;
            _material = material;
            _placements = placements;
            _meshIndex = meshIndex;
            _cheer = cheer;
            _scale = scale;
            _matrices = null;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
        }

        private void Build()
        {
            int meshes = _meshes.Length;
            _counts = new int[meshes];
            for (int i = 0; i < _meshIndex.Length; i++)
            {
                _counts[_meshIndex[i]]++;
            }
            _matrices = new Matrix4x4[meshes][];
            var cheerCounts = new int[meshes];
            for (int m = 0; m < meshes; m++)
            {
                _matrices[m] = new Matrix4x4[_counts[m]];
            }
            var fill = new int[meshes];
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < _placements.Length; i++)
            {
                int m = _meshIndex[i];
                _matrices[m][fill[m]++] = MatrixOf(i, 0f);
                if (_cheer[i] > 0f)
                {
                    cheerCounts[m]++;
                }
                var p = (Vector3)_placements[i];
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            _cheerSlots = new int[meshes][];
            var slotFill = new int[meshes];
            for (int m = 0; m < meshes; m++)
            {
                _cheerSlots[m] = new int[cheerCounts[m] * 2];
                fill[m] = 0;
            }
            for (int i = 0; i < _placements.Length; i++)
            {
                int m = _meshIndex[i];
                int slot = fill[m]++;
                if (_cheer[i] > 0f)
                {
                    _cheerSlots[m][slotFill[m]++] = slot;
                    _cheerSlots[m][slotFill[m]++] = i;
                }
            }
            _bounds = new Bounds();
            _bounds.SetMinMax(min - Vector3.one * 3f * _scale, max + Vector3.one * 3f * _scale);
        }

        private Matrix4x4 MatrixOf(int i, float lift)
        {
            Vector4 p = _placements[i];
            return Matrix4x4.TRS(new Vector3(p.x, p.y + lift, p.z), Quaternion.Euler(0f, p.w, 0f), Vector3.one * _scale);
        }

        // 跳ねる人の高さを、このフレームの時刻に合わせる（1 フレームに 1 回）。
        private void Animate()
        {
            if (_builtFrame == Time.frameCount)
            {
                return;
            }
            _builtFrame = Time.frameCount;
            float t = Time.time * _cheerRate * Mathf.PI * 2f;
            for (int m = 0; m < _cheerSlots.Length; m++)
            {
                int[] slots = _cheerSlots[m];
                for (int k = 0; k < slots.Length; k += 2)
                {
                    int i = slots[k + 1];
                    // 位相は位置から（人ごとにずらす）。跳ねるのは周期の半分だけ（座り直す間がある）。
                    float phase = _placements[i].x * 0.37f + _placements[i].z * 1.3f;
                    float lift = Mathf.Max(0f, Mathf.Sin(t + phase)) * _cheer[i];
                    _matrices[m][slots[k]] = MatrixOf(i, lift);
                }
            }
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (_material == null || _meshes.Length == 0 || _placements.Length == 0)
            {
                return;
            }
            if (_matrices == null)
            {
                Build();
            }
            Animate();
            var parameters = new RenderParams(_material)
            {
                camera = camera,
                layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = _bounds,
            };
            for (int m = 0; m < _meshes.Length; m++)
            {
                Mesh mesh = _meshes[m];
                if (mesh == null)
                {
                    continue;
                }
                for (int start = 0; start < _counts[m]; start += Chunk)
                {
                    Graphics.RenderMeshInstanced(parameters, mesh, 0, _matrices[m], Mathf.Min(Chunk, _counts[m] - start), start);
                }
            }
        }
    }
}
