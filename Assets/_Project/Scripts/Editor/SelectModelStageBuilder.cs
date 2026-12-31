using System.Collections.Generic;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Airerage.Editor
{
    /// <summary>
    /// キャラクター選択の大きな 3D モデルの舞台（SelectModelStage。docs/15 6.78）を作る: 画面から離れた所に、専用のカメラと光を置く。
    /// モデルは、試合と同じプレハブを使う（3D モデルのあるキャラクターだけ）。
    /// </summary>
    internal static class SelectModelStageBuilder
    {
        private const string MaterialPath = "Assets/_Project/Materials/UiPremultiplied.mat";
        private const string SilhouettePath = "Assets/_Project/Materials/UiSilhouette.mat";

        // 絵の高さに写す長さ（m）と、足もとの高さ（絵の下から）。試合の大きさの人（1.8 m）が、画面の高さの 8 割になる。
        private const float ViewHeight = 2.22f;
        private const float FootLine = 0.1f;

        /// <summary>
        /// キャラクター選択の舞台を作る（絵を出す RawImage は CharacterSelectUiBuilder が作って渡す）。
        /// </summary>
        public static SelectModelStage Create(RawImage picture) => Create(picture, null, "SelectModelStage", Vector3.zero, 90f, true);

        /// <summary>
        /// メインメニューの主役の舞台を作る（docs/15 6.84。キャラクター選択の舞台から離して置く）。shadow は、後ろへずらして敷く切り絵の影。右から滑り込む（薄くはしない）。
        /// </summary>
        public static SelectModelStage CreateHero(RawImage picture, RawImage shadow) =>
            Create(picture, shadow, "MenuHeroStage", new Vector3(60f, 0f, 0f), 420f, false);

        private static SelectModelStage Create(RawImage picture, RawImage shadow, string name, Vector3 offset, float enterTravel, bool fadesIn)
        {
            var root = new GameObject(name);
            root.transform.position = SelectModelStage.Origin + offset;
            var rig = new GameObject("Rig");
            rig.transform.SetParent(root.transform, false);
            Camera camera = CreateCamera(rig.transform);
            Light key = CreateLight(rig.transform);
            var stage = root.AddComponent<SelectModelStage>();
            stage.Configure(Models(), rig, camera, key, picture, ViewHeight, FootLine, shadow, enterTravel, fadesIn);
            rig.SetActive(false);
            picture.material = LoadOrCreateMaterial(MaterialPath, 0f);
            if (shadow != null)
            {
                shadow.material = LoadOrCreateMaterial(SilhouettePath, 1f);
            }
            return stage;
        }

        private static SelectModelStage.Entry[] Models()
        {
            var models = new List<SelectModelStage.Entry>();
            void Add(CharacterCostume costume, string path, float turn, float scale)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CharacterModelView>(path);
                if (prefab == null)
                {
                    Debug.LogError($"[SelectModelStage] {costume} の 3D モデルのプレハブがない: {path}");
                    return;
                }
                models.Add(new SelectModelStage.Entry { Costume = costume, Prefab = prefab, Turn = turn, Scale = scale });
            }
            Add(CharacterCostume.StormRunner, Characters.StormRunnerModelBuilder.MatchPrefabPath, 60f, 1f);
            Add(CharacterCostume.Juggernaut, Characters.JuggernautModelBuilder.PrefabPath, 34f, 0.76f);
            return models.ToArray();
        }

        private static Camera CreateCamera(Transform parent)
        {
            var go = new GameObject("ModelCamera");
            go.transform.SetParent(parent, false);
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = 20f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 30f;
            camera.depth = -11f;
            // 透明な背景（不透明度）を絵に残すため、HDR と画面処理は使わない。
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.enabled = false;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            return camera;
        }

        // 左上の手前からの光（顔の正面が影にならない向き）。舞台を写す間だけ SelectModelStage が点ける。
        private static Light CreateLight(Transform parent)
        {
            var go = new GameObject("ModelLight");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(34f, 24f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.985f, 0.96f);
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            return light;
        }

        private static Material LoadOrCreateMaterial(string path, float flat)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Airerage/UiPremultiplied"));
                material.SetFloat("_Flat", flat);
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }
    }
}
