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

        // 絵の高さに写す長さ（m）と、足もとの高さ（絵の下から）。試合の大きさの人（1.8 m）が、画面の高さの 8 割になる。
        private const float ViewHeight = 2.22f;
        private const float FootLine = 0.1f;

        /// <summary>
        /// 舞台を作る（絵を出す RawImage は CharacterSelectUiBuilder と FlowSceneBuilder が作って渡す）。offset は、2 つ目の舞台を離して置くためのずれ、viewHeight は
        /// 絵の高さに写す長さ（m）、footLine は足もとの高さ（絵の下から。割合）。
        /// </summary>
        public static SelectModelStage Create(RawImage picture, string name = "SelectModelStage", Vector3 offset = default, float viewHeight = ViewHeight, float footLine = FootLine)
        {
            var root = new GameObject(name);
            root.transform.position = SelectModelStage.Origin + offset;
            var rig = new GameObject("Rig");
            rig.transform.SetParent(root.transform, false);
            Camera camera = CreateCamera(rig.transform);
            Light key = CreateLight(rig.transform);
            var stage = root.AddComponent<SelectModelStage>();
            stage.Configure(Models(), rig, camera, key, picture, viewHeight, footLine);
            rig.SetActive(false);
            picture.material = LoadOrCreateMaterial();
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

        private static Material LoadOrCreateMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Airerage/UiPremultiplied"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            return material;
        }
    }
}
