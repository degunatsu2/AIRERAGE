using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>
    /// 毎フレーム「今の様子」を描き直すための、使い回す部品の入れ物（docs/28 2 章）。Begin → Draw を必要なだけ → End。
    /// 使わなかった部品は End で隠れるので、状態が巻き戻っても（ロールバック）、前の絵が残らない。値は Block に入れてから Draw を呼ぶ。
    /// </summary>
    public sealed class VfxPool
    {
        private readonly List<Part> _parts = new List<Part>();
        private readonly string _name;
        private Transform _root;
        private int _used;
        private int _shown;
        private int _layer;

        /// <summary>次の Draw に渡す値。Draw が済むと空になる。</summary>
        public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        private struct Part
        {
            public GameObject Object;
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
        }

        public VfxPool(string name, int layer = 0)
        {
            _name = name;
            _layer = layer;
        }

        /// <summary>今出している部品の数。</summary>
        public int Shown => _shown;

        public void Begin()
        {
            _used = 0;
        }

        public void Draw(Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale, int order = 0)
        {
            if (_root == null)
            {
                // 親の大きさの影響を受けないように、だれの子にもしない。
                _root = new GameObject(_name).transform;
                _parts.Clear();
            }
            if (_used == _parts.Count)
            {
                _parts.Add(Create());
            }
            Part part = _parts[_used++];
            part.Transform.SetPositionAndRotation(position, rotation);
            part.Transform.localScale = scale;
            if (part.Filter.sharedMesh != mesh)
            {
                part.Filter.sharedMesh = mesh;
            }
            if (part.Renderer.sharedMaterial != material)
            {
                part.Renderer.sharedMaterial = material;
            }
            part.Renderer.sortingOrder = order;
            part.Renderer.SetPropertyBlock(Block);
            part.Renderer.enabled = true;
            Block.Clear();
        }

        public void End()
        {
            for (int i = _used; i < _shown && i < _parts.Count; i++)
            {
                // シーンを閉じるときは、部品の方が先に消えていることがある。
                if (_parts[i].Renderer != null)
                {
                    _parts[i].Renderer.enabled = false;
                }
            }
            _shown = _used;
        }

        /// <summary>全部隠す。</summary>
        public void Hide()
        {
            if (_shown == 0)
            {
                return;
            }
            Begin();
            End();
        }

        /// <summary>描く層を決める（試合と別のカメラだけに写すとき）。</summary>
        public void SetLayer(int layer)
        {
            _layer = layer;
            foreach (Part part in _parts)
            {
                if (part.Object != null)
                {
                    part.Object.layer = layer;
                }
            }
        }

        public void Dispose()
        {
            if (_root == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Object.Destroy(_root.gameObject);
            }
            else
            {
                Object.DestroyImmediate(_root.gameObject);
            }
            _root = null;
            _parts.Clear();
            _shown = 0;
        }

        private Part Create()
        {
            var part = new Part { Object = new GameObject("Part") { layer = _layer } };
            part.Transform = part.Object.transform;
            part.Transform.SetParent(_root, false);
            part.Filter = part.Object.AddComponent<MeshFilter>();
            part.Renderer = part.Object.AddComponent<MeshRenderer>();
            part.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            part.Renderer.receiveShadows = false;
            part.Renderer.lightProbeUsage = LightProbeUsage.Off;
            part.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return part;
        }
    }
}
