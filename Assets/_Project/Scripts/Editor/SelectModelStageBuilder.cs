using System.Collections.Generic;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.UI;
using UnityEditor;
using UnityEngine;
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
        // ショップの色のページ: 頭が右上の見出しの札の下に収まる大きさ。
        private const float ShopViewHeight = 2.36f;
        private const float ShopFootLine = 0.05f;

        private const string HudPath = "Assets/_Project/Materials/HudPicture.mat";
        private const string SetPath = "Assets/_Project/Resources/" + CharacterModelSet.ResourcePath + ".asset";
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

        /// <summary>
        /// ショップの色のページの舞台を作る（docs/15 6.85）。3D モデルのないキャラクターも、色を確かめられるように試合の仮の見た目で出す。
        /// </summary>
        public static SelectModelStage CreateShop(RawImage picture) =>
            Create(picture, null, "ShopModelStage", new Vector3(120f, 0f, 0f), 90f, true, true, ShopViewHeight, ShopFootLine);

        private static SelectModelStage Create(RawImage picture, RawImage shadow, string name, Vector3 offset, float enterTravel, bool fadesIn, bool look = false,
            float viewHeight = ViewHeight, float footLine = FootLine)
        {
            var root = new GameObject(name);
            root.transform.position = SelectModelStage.Origin + offset;
            GameObject rig = SelectModelStage.CreateRig(root.transform, out Camera camera, out Light key);
            var stage = root.AddComponent<SelectModelStage>();
            stage.Configure(BuildSet(), rig, camera, key, picture, viewHeight, footLine, shadow, enterTravel, fadesIn,
                look ? CostumeBuilder.CreateLook(rig.transform) : null);
            rig.SetActive(false);
            picture.material = LoadOrCreateMaterial(MaterialPath, 0f);
            if (shadow != null)
            {
                shadow.material = LoadOrCreateMaterial(SilhouettePath, 1f);
            }
            return stage;
        }

        /// <summary>3D モデルの一覧（Resources/CharacterModels）を作り直す。</summary>
        [MenuItem("Airerage/Characters/Build Model Set")]
        public static CharacterModelSet BuildSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterModelSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<CharacterModelSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            var hud = AssetDatabase.LoadAssetAtPath<Material>(HudPath);
            if (hud == null)
            {
                hud = new Material(Shader.Find("Airerage/HudPicture"));
                AssetDatabase.CreateAsset(hud, HudPath);
            }
            set.Configure(Models(), hud);
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
            return set;
        }

        private static CharacterModelSet.Entry[] Models()
        {
            var models = new List<CharacterModelSet.Entry>();
            void Add(CharacterCostume costume, string path, float turn, float scale)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<CharacterModelView>(path);
                if (prefab == null)
                {
                    Debug.LogError($"[SelectModelStage] {costume} の 3D モデルのプレハブがない: {path}");
                    return;
                }
                models.Add(new CharacterModelSet.Entry { Costume = costume, Prefab = prefab, Turn = turn, Scale = scale });
            }
            Add(CharacterCostume.StormRunner, Characters.StormRunnerModelBuilder.MatchPrefabPath, 60f, 1f);
            Add(CharacterCostume.Juggernaut, Characters.JuggernautModelBuilder.PrefabPath, 34f, 0.76f);
            return models.ToArray();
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
