using System.Collections.Generic;
using Airerage.Core.Items;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// アイテムの 3D モデル（docs/20 10 章）。Blender の道具（tools/items/item_models.py）が書き出した
    /// Resources/ItemModels/&lt;ItemId の名前&gt;.fbx を読み、材質（ItemLit.mat・ItemGlass.mat。エディタの ItemIconBaker が作る）を付けて出す。
    /// モデルは大きさ 1（いちばん長い辺）・真ん中が原点・正面が −Z（ステージのカメラの方）。
    /// モデルがまだないアイテムは null を返す（呼ぶ側は今までの絵で出す）。
    /// </summary>
    public static class ItemModels
    {
        public const string Folder = "ItemModels/";

        private static readonly Dictionary<ItemId, Mesh> Meshes = new Dictionary<ItemId, Mesh>();
        private static Material _lit;
        private static Material _glass;
        private static bool _materialsLoaded;

        /// <summary>アイテムのモデルの網（なければ null）。</summary>
        public static Mesh MeshOf(ItemId id)
        {
            if (!ItemCatalog.IsValid(id))
            {
                return null;
            }
            if (Meshes.TryGetValue(id, out Mesh mesh))
            {
                return mesh;
            }
            var model = Resources.Load<GameObject>(Folder + id);
            MeshFilter filter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
            mesh = filter != null ? filter.sharedMesh : null;
            Meshes[id] = mesh;
            return mesh;
        }

        /// <summary>不透明の部分の材質（なければ null）。</summary>
        public static Material Lit
        {
            get
            {
                LoadMaterials();
                return _lit;
            }
        }

        /// <summary>ガラスの部分の材質（なければ null）。</summary>
        public static Material Glass
        {
            get
            {
                LoadMaterials();
                return _glass;
            }
        }

        /// <summary>モデルを置く（モデルか材質がなければ null）。大きさ 1 を size にする。</summary>
        public static MeshRenderer Create(ItemId id, Transform parent, float size)
        {
            Mesh mesh = MeshOf(id);
            if (mesh == null || Lit == null)
            {
                return null;
            }
            var model = new GameObject($"Model{id}");
            model.transform.SetParent(parent, false);
            model.transform.localScale = Vector3.one * size;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = MaterialsFor(mesh);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>網の部分（サブメッシュ）ごとの材質。0 が不透明、1 がガラス（Blender の材質の枠の順）。</summary>
        public static Material[] MaterialsFor(Mesh mesh)
        {
            var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = i == 1 && Glass != null ? Glass : Lit;
            }
            return materials;
        }

        private static void LoadMaterials()
        {
            if (_materialsLoaded)
            {
                return;
            }
            _materialsLoaded = true;
            _lit = Resources.Load<Material>(Folder + "ItemLit");
            _glass = Resources.Load<Material>(Folder + "ItemGlass");
            if (_lit == null)
            {
                Debug.LogWarning($"ItemModels: Resources/{Folder}ItemLit.mat がない。アイテムは 3D モデルの代わりに絵で出す（エディタのメニュー Airerage/Items/Bake Item Icons で作る）。");
            }
        }
    }
}
