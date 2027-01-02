using UnityEditor;
using UnityEngine;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// SPACE TRAVELER の 3D モデルのプレハブを作る（docs/30）: 材質・骨の割り当て・補助の骨（コートの前・二の腕の振り）は HumanoidLookBuilder が付け、
    /// ここでは表だけを持つ。正面は +Z、足もとが原点、背の高さは約 1.68 m。
    /// 試合用のプレハブ（動き・揺れる髪とコート）は、動きを作ってから HumanoidModelBuilder で作る。
    /// </summary>
    internal static class SpaceTravelerModelBuilder
    {
        // 見た目の表。値は tools/characters/space_traveler の scene.py と build.py と同じ。
        private static readonly HumanoidLookBuilder.Spec Look = new HumanoidLookBuilder.Spec
        {
            Title = "SPACE TRAVELER", Name = "SpaceTraveler", Prefix = "ST", Folder = CharacterModelImport.ModelFolder + "SpaceTraveler/",
            Paints = new[]
            {
                new HumanoidLookBuilder.Paint("Face", 0.04f, 0.16f, 0.0010f, "#8C5058", bothSides: true),
                new HumanoidLookBuilder.Paint("Skin", 0.24f, 0.022f, 0.0010f, "#8C5058", bothSides: true),
                new HumanoidLookBuilder.Paint("Eyes", -1f, 0.022f, 0f, null),
                new HumanoidLookBuilder.Paint("Hair", 0.30f, 0.022f, 0.0011f, "#0D0B14"),
                new HumanoidLookBuilder.Paint("Coat", 0.32f, 0.07f, 0.0019f, "#343A5C", bothSides: true),
                new HumanoidLookBuilder.Paint("Trim", 0.30f, 0.06f, 0.0019f, "#241C48"),
                new HumanoidLookBuilder.Paint("Shirt", 0.30f, 0.06f, 0.0012f, "#120C2A"),
                new HumanoidLookBuilder.Paint("Jeans", 0.32f, 0.05f, 0.0017f, "#0B1830", bothSides: true),
                new HumanoidLookBuilder.Paint("Boots", 0.30f, 0.022f, 0.0017f, "#08041A"),
            },
            // 顔へ落ちる髪の影は絵に描いてある。
            NoShadow = new[] { "ST_Hair_Bangs", "ST_Hair_Sides", "ST_Eyes", "ST_Teeth" },
            // コートの前: ももが 8 → 115 度上がる間に、0 → 122 度まで押し上げる（rig.py の HEM と同じ。軸は骨の向きに入っている）。
            HemFrom = new Vector2(8f, 115f), HemTo = 122f,
            EyeMin = new Vector3(0f, -7f, -6f), EyeMax = new Vector3(0f, 7f, 5f),
        };

        public static string PrefabPath => Look.PrefabPath;

        [MenuItem("Airerage/SPACE TRAVELER のモデルのプレハブを作り直す")]
        private static void BuildFromMenu()
        {
            Build();
        }

        /// <summary>見た目のプレハブを作り直す。</summary>
        public static GameObject Build()
        {
            return HumanoidLookBuilder.Build(Look, HumanoidLookBuilder.Materials(Look));
        }
    }
}
