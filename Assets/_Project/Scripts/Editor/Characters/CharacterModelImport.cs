using UnityEditor;
using UnityEngine;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// キャラクターと身に付ける装置の 3D モデル（Models/Characters・Models/Equipment の FBX と絵。tools/characters・tools/equipment の道具が書き出す。
    /// docs/13 3.37、docs/25）の取り込みの設定。
    /// - 形: 材質は FBX から作らない（装置は、同じ名前の材質をビルダーが割り当てる）。法線は書き出したもの、接線は絵を焼いた道具と同じ MikkTSpace。履帯の動きの UV（2〜4 組目）を残す。
    ///   遠くで粗い形に替わる段（Mesh LOD）を作る。
    /// - 人のモデル（HumanModels。docs/26）は、骨を Humanoid として、表情（ブレンドシェイプ）も取り込む。表情で法線は変えない（塗り分けの影が動かないように）。
    /// - 人の小物（GearModels）は、骨の重みだけを取り込む（人の骨へつなぎ直すので、アバターは作らない）。
    /// - 動物（Models/Animals。docs/16 6.33）は、骨の重みだけを取り込む。毛の層の網なので、粗い形と接線は作らない。
    /// - 絵: 名前の終わりで見分ける（_Base・Color・_Feather は色、_Normal は法線、ほかは数値の絵）。どれも縮小の段を作る。
    /// </summary>
    public sealed class CharacterModelImport : AssetPostprocessor
    {
        public const string ModelFolder = "Assets/_Project/Models/Characters/";
        public const string EquipmentFolder = "Assets/_Project/Models/Equipment/";
        public const string AnimalFolder = "Assets/_Project/Models/Animals/";

        // 骨と表情のある、人のモデル（ファイルの名前）と、同じ骨に付ける小物（ビルダーが人の骨へつなぎ直す）。
        private static readonly string[] HumanModels = { "StormRunner", "SpaceTraveler" };
        private static readonly string[] GearModels = { "StormRunnerGear" };

        private bool IsHuman => System.Array.IndexOf(HumanModels, System.IO.Path.GetFileNameWithoutExtension(assetPath)) >= 0;

        private bool IsGear => System.Array.IndexOf(GearModels, System.IO.Path.GetFileNameWithoutExtension(assetPath)) >= 0;

        private bool IsEquipment => assetPath.StartsWith(EquipmentFolder);

        private bool IsAnimal => assetPath.StartsWith(AnimalFolder);

        private bool IsTarget => assetPath.StartsWith(ModelFolder) || IsEquipment || IsAnimal;

        private void OnPreprocessModel()
        {
            if (!IsTarget)
            {
                return;
            }
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = IsEquipment || IsHuman ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = IsHuman ? ModelImporterAnimationType.Human : IsGear || IsAnimal ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (IsGear || IsAnimal)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            }
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = IsHuman;
            importer.importBlendShapeNormals = ModelImporterNormals.None;
            importer.importVisibility = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = IsAnimal ? ModelImporterTangents.None : ModelImporterTangents.CalculateMikk;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.weldVertices = true;
            importer.isReadable = false;
            importer.addCollider = false;
            importer.generateSecondaryUV = false;
            importer.preserveHierarchy = true;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            // 毛の層は、同じ網を何枚も重ねた形。遠くで粗い形に替えると層がずれるので作らない。
            importer.generateMeshLods = !IsAnimal;
        }

        private void OnPreprocessTexture()
        {
            if (!IsTarget)
            {
                return;
            }
            var importer = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool normal = name.EndsWith("_Normal");
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = name.EndsWith("_Base") || name.EndsWith("Color") || name.EndsWith("_Feather");
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = name.EndsWith("Strand") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.isReadable = false;
        }
    }
}
