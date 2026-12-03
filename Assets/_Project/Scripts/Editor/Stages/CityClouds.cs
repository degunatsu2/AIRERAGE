using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// ビル街（SKYLINE の昼夜）の雲海（2026-11-25 の要望: ステージは非常に高い高層ビルの上。足場のビルの根元を雲で隠し、遥か下に大通りが
    /// 見えるように。docs/15 6.71）。
    /// 2026-12-03 の要望（雲の輪郭がまだ残っていて気になる。世の中の 3D ゲームの雲の描き方を調べて、違和感のない 3D の背景に）で、網の
    /// かたまり（積雲の形の網を並べ、縁をぼかしたもの）をやめ、体積の雲にした（Horizon Zero Dawn の Nubis、Unreal Engine の Volumetric Cloud
    /// と同じ考え方。シェーダー Airerage/VolumeClouds）: 雲の層を 1 つの箱にして、箱の中の濃さを 3D の雑音（CloudNoise）から作り、視線に
    /// 沿って進みながら光と透け方を足し合わせる。形に網の面がないので、縁は自然に薄れて輪郭が出ない。
    /// - 配置（雲の量の地図。シェーダーの Coverage）: 手前（足場のビルのまわりより奥まで）は切れ間の多い雲（遥か下の大通りがのぞく）、奥へ
    ///   行くほどほぼ一面の雲海。広い範囲の雑音のむらで、かたまりと切れ間を全体に散らす。足場のビルのまわりは少し多め（根元を隠す）。
    ///   雲の多い所ほど雲のてっぺんが高い（もこもこと盛り上がる）。層の天井は足場のまわり（奥行き 120m まで）が撃破の線より下の
    ///   TopLimit、奥へ行くほど FarTop まで高い（遠くの雲だけ大きく盛り上がり、地平線の雲の縁が平らな線にならない）。
    /// - 高層ビル（足場のビル・西新宿・遠くの地区）は雲海を突き抜けて立つ（シェーダーが不透明な物の手前で止まる）。
    /// - 昼は日の当たる上が白く、陰が青みの灰色、太陽の側の縁が明るく光る。夜は月明かりの淡い紫と、下から街の明かり（ネオンのピンク）。
    /// 表示だけ（当たりはない。撃破の線より下）。
    /// </summary>
    internal static class CityClouds
    {
        /// <summary>雲海のだいたいの上の高さ（撃破の線 −22 のすぐ下。ワールドの y）。</summary>
        public const float SeaTop = -27f;

        /// <summary>足場のまわり（奥行き NearCoverageZ まで）の雲のてっぺんの上限（撃破の線 −22 より下。落ちかけのプレイヤーを雲で隠さない）。</summary>
        public const float TopLimit = -24f;

        /// <summary>遠くの雲のてっぺんの上限（奥へ行くほど TopLimit からここまで高くなる。地平線の雲が大きく盛り上がる）。</summary>
        public const float FarTop = -6f;

        /// <summary>この奥行きまでは雲のてっぺんが TopLimit より下（ワールドの z。遊ぶ面は z 0）。</summary>
        public const float NearCoverageZ = 120f;

        /// <summary>雲の層の底（ワールドの y）。</summary>
        public const float Bottom = -58f;

        // 雲の層の箱の横と奥行き（遠くは霧に溶ける）。
        private const float HalfWidth = 1300f;
        private const float NearZ = -80f;
        private const float FarZ = 1000f;

        public static void Build(StageDecor decor, bool night)
        {
            Texture3D noise = CloudNoise.LoadOrCreate();
            var boxMin = new Vector3(-HalfWidth, Bottom, NearZ);
            var boxMax = new Vector3(HalfWidth, FarTop, FarZ);
            Material material = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("VolumeClouds", "Airerage/VolumeClouds", m =>
            {
                m.SetTexture("_NoiseTex", noise);
                m.SetVector("_BoxMin", boxMin);
                m.SetVector("_BoxMax", boxMax);
                m.SetFloat("_NearTop", TopLimit);
                // 形: 1 つのかたまりが数十 m（縦は 2 倍の細かさ。層の厚さ 34m の中で盛り上がる）。縁を削る細かい雑音は数 m。
                m.SetFloat("_ShapeScale", 1f / 240f);
                m.SetFloat("_ShapeStretch", 2f);
                m.SetFloat("_DetailScale", 1f / 60f);
                // 雲の量の地図（かたまりと切れ間のむらは数百 m）。
                m.SetFloat("_WeatherScale", 1f / 1600f);
                m.SetFloat("_CoverageNear", 0.55f);
                m.SetFloat("_CoverageFar", 0.8f);
                m.SetFloat("_CoverageNearZ", NearCoverageZ);
                m.SetFloat("_CoverageFarZ", 520f);
                m.SetFloat("_PatchStrength", 0.8f);
                m.SetFloat("_CenterBoost", 0.15f);
                // 濃さ（1m あたりの光の減り方）。雲の中は不透明に近く、縁だけが薄い。
                m.SetFloat("_Density", 0.35f);
                m.SetFloat("_Erosion", 0.45f);
                // 光（昼は太陽、夜は月が主の光）。空からの光は日の光より弱く（陰が青みの灰色になり、立体に見える）。
                m.SetFloat("_SunScale", night ? 0.9f : 1.05f);
                m.SetColor("_AmbientTop", night ? new Color(0.12f, 0.12f, 0.24f) : new Color(0.5f, 0.6f, 0.78f));
                m.SetColor("_AmbientBottom", night ? new Color(0.05f, 0.04f, 0.1f) : new Color(0.22f, 0.27f, 0.38f));
                // 夜は下の街の明かり（ネオンのピンクと紫）が薄い雲を透ける。
                m.SetColor("_GlowColor", night ? new Color(0.85f, 0.22f, 0.62f) : Color.black);
                m.SetFloat("_GlowReach", 14f);
                m.SetFloat("_PhaseG", 0.6f);
                m.SetFloat("_PhaseBack", -0.25f);
                m.SetVector("_Wind", new Vector4(2.5f, 0f, 0.8f, 0f));
                // 歩み（近くは 1.2m、遠いほど長く。最大 96 歩）。
                m.SetFloat("_Steps", 96f);
                m.SetFloat("_MinStep", 1.2f);
                m.SetFloat("_StepGrowth", 0.03f);
                m.SetFloat("_EdgeFade", 150f);
                m.SetFloat("_NearFade", 14f);
                m.SetFloat("_FogAmount", 1f);
            }, decor.Folder);
            GameObject box = decor.Box("CloudSea", (boxMin + boxMax) * 0.5f, boxMax - boxMin, material);
            var renderer = box.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}
