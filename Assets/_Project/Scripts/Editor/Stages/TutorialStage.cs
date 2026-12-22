using System.Collections.Generic;
using Airerage.Core.Tutorial;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.Tutorial;
using UnityEngine;
using TerrainBox = Airerage.Editor.SandboxWireSceneBuilder.TerrainBox;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// チュートリアル専用の簡易なステージ（Stage_Tutorial。docs/23 6.30。2026-12-22 のユーザーの要望: 最初から目につく物が多すぎて集中できない）。
    /// ステージの一覧（StageCatalog）には入れない（ステージ選択・ランダム・ランキングに出ない）。
    /// - 初めは足場（谷を挟んだ 2 つの床）だけ。アンカーとオレンジの足場・コイン・拠点は、無効にして TutorialStageProps に渡し、手順が来たら
    ///   TutorialDirector が出す。場所は Core の TutorialCourse の値（自動テストが同じ値で、本当の動きで届くかを確かめる）。
    /// - ギミック・仕掛け・100 枚のコイン・背景の街は置かない。空と薄い雲だけの静かな背景にして、目印と新しく出た物が目立つようにする。
    /// </summary>
    internal static class TutorialStage
    {
        private const string LedgeName = "Ledge";

        // 床の上の面はどちらも y 0。オレンジの足場（Ledge）はワイヤーの手順で出す。
        private static readonly TerrainBox[] Terrain =
        {
            new TerrainBox("FloorEast", -8f, -2f, 22f, 0f),
            new TerrainBox("FloorWest", -26f, -2f, -14f, 0f),
            new TerrainBox(LedgeName, 10f, 5.4f, 16f, 6f, attachable: true),
        };

        public static StageLayout Create()
        {
            var theme = new StageTheme
            {
                Terrain = new Color(0.66f, 0.7f, 0.76f),
                Attachable = new Color(0.4f, 0.52f, 0.68f),
                SkyTint = new Color(0.42f, 0.6f, 0.88f),
                Ground = new Color(0.62f, 0.72f, 0.84f),
                Light = new Color(1f, 0.97f, 0.92f),
                LightIntensity = 1.25f,
                FogColor = new Color(0.76f, 0.85f, 0.95f),
                FogStart = 80f,
                FogEnd = 400f,
            };
            var coins = new List<(Vector2, int)>();
            foreach (System.Numerics.Vector2 spot in TutorialCourse.CoinSpots)
            {
                coins.Add((new Vector2(spot.X, spot.Y), 1));
            }
            return new StageLayout
            {
                Id = "Tutorial",
                DisplayName = "TUTORIAL",
                Description = "A practice ground for the basics.",
                DescriptionJa = "基本操作の練習場。",
                Color = new Color(0.3f, 0.9f, 1f),
                Terrain = Terrain,
                Anchors = new[] { ToUnity(TutorialCourse.WireAnchor) },
                Zones = new ZoneSpec[0],
                Coins = coins.ToArray(),
                Jackpots = new Vector2[0],
                Banks = new[] { ToUnity(TutorialCourse.BankSpot) },
                BoundsMin = new Vector2(-42f, -16f),
                BoundsMax = new Vector2(38f, 30f),
                Spawns = new[] { (Vector3)ToUnity(TutorialCourse.PlayerSpawn), (Vector3)ToUnity(TutorialCourse.DummySpawn) },
                Theme = theme,
                Look = StageLook.FromTheme("Tutorial", theme, StageMood.Day),
                Finish = HideProps,
            };
        }

        // 飾りつけ（StageDressing）の後: 手順に合わせて出す物をまとめて無効にする。
        private static void HideProps()
        {
            GameObject ledge = Child("Terrain", LedgeName);
            GameObject ledgeVisual = Child("TerrainVisuals", LedgeName);
            GameObject anchors = Root("AnchorPoints");
            GameObject coins = Root("CoinSpawns");
            GameObject banks = Root("BankSpots");
            GameObject glow = Object.FindFirstObjectByType<AttachableGlow>().gameObject;
            var anchorObjects = new List<GameObject> { ledge, ledgeVisual };
            var pops = new List<Transform> { ledgeVisual.transform };
            foreach (WireAnchorPoint anchor in anchors.GetComponentsInChildren<WireAnchorPoint>(true))
            {
                anchorObjects.Add(anchor.gameObject);
                pops.Add(anchor.transform);
            }
            var props = new GameObject("TutorialProps").AddComponent<TutorialStageProps>();
            props.Configure(new[]
            {
                new TutorialStageProps.Group
                {
                    Prop = TutorialProps.Anchors, Objects = anchorObjects.ToArray(), Pops = pops.ToArray(), Late = new[] { glow },
                },
                new TutorialStageProps.Group { Prop = TutorialProps.Coins, Objects = new[] { coins } },
                new TutorialStageProps.Group { Prop = TutorialProps.Bank, Objects = new[] { banks } },
            });
        }

        private static GameObject Root(string name)
        {
            GameObject root = GameObject.Find(name);
            if (root == null)
            {
                throw new System.InvalidOperationException($"チュートリアルのステージに {name} がない");
            }
            return root;
        }

        private static GameObject Child(string root, string name)
        {
            Transform child = Root(root).transform.Find(name);
            if (child == null)
            {
                throw new System.InvalidOperationException($"チュートリアルのステージの {root} に {name} がない");
            }
            return child.gameObject;
        }

        private static Vector2 ToUnity(System.Numerics.Vector2 v) => new Vector2(v.X, v.Y);
    }
}
