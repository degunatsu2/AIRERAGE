using UnityEditor;
using UnityEngine;

namespace Airerage.Editor.Items
{
    /// <summary>
    /// アイテムの 3D モデル（Resources/ItemModels の FBX。tools/items/item_models.py が書き出す。docs/20 10 章）の取り込みの設定。
    /// 材質は FBX から作らない（ItemModels が ItemLit.mat・ItemGlass.mat を付ける）。法線は Blender が面取りで整えたものをそのまま使う。
    /// 頂点の色（色と発光）と UV（金属・滑らかさ）は網に残る。動き・カメラ・光・形の変化（ブレンドシェイプ）は取り込まない。
    /// モデルから焼いたアイコン（Resources/ItemIcons。ItemIconBaker）は、透明のある 256 ピクセルの絵として取り込む（縮小の段を作る）。
    /// </summary>
    public sealed class ItemModelImport : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/_Project/Resources/ItemModels/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder))
            {
                return;
            }
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = false;
            importer.addCollider = false;
            importer.generateSecondaryUV = false;
            importer.globalScale = 1f;
            importer.useFileScale = true;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ItemIconBaker.IconFolder))
            {
                return;
            }
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = ItemIconBaker.IconSize;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
        }
    }
}
