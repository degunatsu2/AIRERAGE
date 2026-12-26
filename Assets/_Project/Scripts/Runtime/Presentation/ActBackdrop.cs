using System;
using Airerage.Runtime.Presentation.Vfx;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 図形の演出（UI/Shapes の Act）を、キャラクターのすぐ後ろ・地形と背景の手前に描く層（docs/15 6.81。命中の星がキャラクターを隠さない）。
    /// 使い方と座標は <see cref="ActLayer"/> と同じ（画面の真ん中が原点、高さが 1080、上が正）。持ち主が Update で <see cref="Draw"/> を呼んだ
    /// フレームだけ描く。色は不透明だけ（半分より薄い色は描かない）。
    /// 順番は、キャラクターの不透明の部品の sortingOrder（<see cref="CharacterOrder"/>）と、シェーダー Airerage/ActBehind の描く順で決まる。
    /// </summary>
    // カメラが動き終わった後に描く（試合の紹介・リプレイのカメラが 10000）。
    [DefaultExecutionOrder(11000)]
    public sealed class ActBackdrop : MonoBehaviour
    {
        /// <summary>キャラクターの不透明の部品の sortingOrder（ほかの物は 0。この層はその間に描かれる）。</summary>
        public const int CharacterOrder = 1;

        /// <summary>遊ぶ面から奥へ、この距離（m）の面の奥行きを書く（どのキャラクターの体の奥よりも後ろ）。</summary>
        private const float Depth = 1.6f;

        private readonly ShapeBrush _brush = new ShapeBrush();
        private Mesh _mesh;
        private Material _material;
        private Camera _camera;
        private Action<ShapeBrush, float> _painter;
        private int _drawn = -1;

        /// <summary>今のフレームに描いた頂点の数（テスト用）。</summary>
        public int VertexCount { get; private set; }

        public static ActBackdrop Create(Component owner, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(owner.transform, false);
            return go.AddComponent<ActBackdrop>();
        }

        /// <summary>parts のうち、不透明の部品だけを、この層より手前に描くようにする。</summary>
        public static void PutInFront(Renderer[] parts)
        {
            foreach (Renderer part in parts)
            {
                Material material = part != null ? part.sharedMaterial : null;
                if (material != null && material.renderQueue < (int)UnityEngine.Rendering.RenderQueue.GeometryLast)
                {
                    part.sortingOrder = CharacterOrder;
                }
            }
        }

        /// <summary>このフレームに、camera の画面へ painter で描く。</summary>
        public void Draw(Camera camera, Action<ShapeBrush, float> painter)
        {
            _camera = camera;
            _painter = painter;
            _drawn = Time.frameCount;
        }

        private void LateUpdate()
        {
            VertexCount = 0;
            if (_painter == null || _drawn != Time.frameCount || _camera == null)
            {
                return;
            }
            float width = ActLayer.ScreenWidth;
            // 縁は画面の MSAA がなめらかにする（ぼかしの帯は、後から描く空との境目に色が残る）。
            _brush.Begin(0f, new Rect(-width * 0.5f, -ShapeGraphic.Height * 0.5f, width, ShapeGraphic.Height));
            _painter(_brush, width);
            VertexCount = _brush.VertexCount;
            if (_brush.IndexCount == 0)
            {
                return;
            }
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "ActBackdrop", hideFlags = HideFlags.HideAndDontSave };
                _mesh.MarkDynamic();
                _material = VfxKit.Load().Behind;
            }
            _mesh.Clear();
            _mesh.SetVertices(_brush.Vertices, 0, _brush.VertexCount);
            _mesh.SetColors(_brush.Colors, 0, _brush.VertexCount);
            _mesh.SetTriangles(_brush.Indices, 0, _brush.IndexCount, 0, false);
            Transform eye = _camera.transform;
            // カメラの前 distance の所に立てた板に描く。板の上の 1 は、画面の高さの 1/1080。
            float distance = Mathf.Max(_camera.nearClipPlane * 2f, Vector3.Dot(OnPlane(eye) - eye.position, eye.forward));
            float unit = (_camera.orthographic ? 2f * _camera.orthographicSize : 2f * distance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad)) / ShapeGraphic.Height;
            Matrix4x4 board = Matrix4x4.TRS(eye.position + eye.forward * distance, eye.rotation, new Vector3(unit, unit, unit));
            var parameters = new RenderParams(_material)
            {
                camera = _camera,
                worldBounds = new Bounds(eye.position + eye.forward * distance, Vector3.one * 4000f),
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMesh(parameters, _mesh, 0, board);
        }

        // 画面の真ん中の先で、遊ぶ面の少し奥の面と交わる点。
        private static Vector3 OnPlane(Transform eye)
        {
            float along = Mathf.Abs(eye.forward.z) > 0.05f ? (Depth - eye.position.z) / eye.forward.z : -eye.position.z + Depth;
            return eye.position + eye.forward * Mathf.Max(along, 1f);
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }
    }
}
