using System;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using UnityEngine;

namespace Airerage.Editor
{
    /// <summary>
    /// キャラクターの仮の見た目（衣装。CostumeView。ユーザーの要望、2026-10-20）を、キャラクターの箱の子に作る。部品は箱の真ん中から
    /// の位置と大きさを m で書き、箱の大きさ（MovementTuning の初期値 0.8 × 1.8 × 0.8）で割って子の位置と大きさにする。向きで左右が
    /// 変わる部品（サングラス、背中の生命維持装置）は向きの印の子に作る。カメラは -Z 側にいるので、正面は z = -0.4。
    /// - RISK TAKER: アフロ、金色の服と襟、サングラス。
    /// - STORM RUNNER: 人型の 3D モデル（Characters/StormRunnerModelBuilder の試合用のプレハブ）。箱と向きの印は描かない（CostumeView）。
    /// - SPACE TRAVELER: 白い宇宙服と胸のパネル、首の輪、透明な宇宙帽、背中の生命維持装置。
    /// - PASTRY CHEF: クリーム色のコック帽（ふくらんだ上と帯）とコックコート（2 列のボタン、首のスカーフ）。
    /// - SOLDERER: 濃い紺の作業着と胸の稲妻の線（光る水色）、額のゴーグル、背中のバッテリーと端子。
    /// - THIEF: 黒い服とニット帽、目元の覆面、首の赤いスカーフ（後ろへなびく）、腰の茶色い巾着袋。
    /// - JUGGERNAUT: 戦車の 3D モデル（Characters/JuggernautModelBuilder のプレハブ）。箱と向きの印は描かない（CostumeView）。
    /// </summary>
    internal static class CostumeBuilder
    {
        private static readonly Vector3 Body = new Vector3(0.8f, 1.8f, 0.8f);

        // JUGGERNAUT の箱の大きさ（m。CharacterPresets の体の大きさ）。
        private static readonly Vector3 TankBox = ToUnity(Airerage.Core.Simulation.CharacterPresets.Juggernaut().Movement.HalfExtents) * 2f;

        private static Vector3 ToUnity(System.Numerics.Vector3 value)
        {
            return new Vector3(value.X, value.Y, value.Z);
        }

        public static void Add(CharacterView view, Transform facing)
        {
            SandboxWireSceneBuilder.SetReference(view, "_costume", Create(view.gameObject, facing, true));
        }

        /// <summary>
        /// 試合の仮の見た目（箱・向きの印・衣装）だけを作る（ショップの色のページ。docs/15 6.85）。3D モデルのあるキャラクターの分は作らない。
        /// </summary>
        public static CostumeView CreateLook(Transform parent)
        {
            GameObject body = SandboxWireSceneBuilder.CreateVisual(PrimitiveType.Cube, "Look", Lit("LookBody", new Color(0.95f, 0.8f, 0.68f)), Vector3.one);
            body.transform.SetParent(parent, false);
            CostumeView costume = Create(body, SandboxWireSceneBuilder.CreateFacing(body.transform), false);
            body.SetActive(false);
            return costume;
        }

        // 箱 body に、衣装ごとの部品と CostumeView を付ける。models が false なら、3D モデルの衣装は空にする。
        private static CostumeView Create(GameObject view, Transform facing, bool models)
        {
            int count = Enum.GetValues(typeof(CharacterCostume)).Length;
            var bodySets = new GameObject[count];
            var facingSets = new GameObject[count];
            Renderer[] facingMarks = facing.GetComponentsInChildren<Renderer>(true);
            Material black = Lit("CostumeBlack", new Color(0.04f, 0.04f, 0.05f));

            // RISK TAKER: アフロ、金色の服、サングラス。
            Transform risk = Set(view.transform, "CostumeRiskTaker");
            bodySets[(int)CharacterCostume.RiskTaker] = risk.gameObject;
            Part(risk, PrimitiveType.Sphere, "Afro", new Vector3(0f, 0.95f, 0.05f), new Vector3(1.25f, 0.82f, 1.15f), Lit("CostumeAfro", new Color(0.16f, 0.09f, 0.05f)));
            Material gold = Lit("CostumeGold", new Color(1f, 0.78f, 0.16f));
            Part(risk, PrimitiveType.Cube, "GoldSuit", new Vector3(0f, -0.2f, 0f), new Vector3(0.86f, 0.98f, 0.86f), gold);
            Part(risk, PrimitiveType.Cube, "GoldCollar", new Vector3(0f, 0.31f, 0f), new Vector3(0.92f, 0.07f, 0.92f), Lit("CostumeGoldDark", new Color(0.8f, 0.55f, 0.08f)));
            Transform riskFacing = Set(facing, "CostumeRiskTakerFacing");
            facingSets[(int)CharacterCostume.RiskTaker] = riskFacing.gameObject;
            Part(riskFacing, PrimitiveType.Cube, "LensBack", new Vector3(0.02f, 0.5f, -0.435f), new Vector3(0.22f, 0.14f, 0.03f), black);
            Part(riskFacing, PrimitiveType.Cube, "LensFront", new Vector3(0.3f, 0.5f, -0.435f), new Vector3(0.22f, 0.14f, 0.03f), black);
            Part(riskFacing, PrimitiveType.Cube, "Bridge", new Vector3(0.16f, 0.53f, -0.435f), new Vector3(0.08f, 0.03f, 0.03f), black);

            // STORM RUNNER: 人型の 3D モデル（docs/26）。
            if (models)
            {
                GameObject stormModel = LoadOrBuild(Characters.StormRunnerModelBuilder.MatchPrefabPath, () => Characters.StormRunnerModelBuilder.Build());
                bodySets[(int)CharacterCostume.StormRunner] = ModelSet(view.transform, "CostumeStormRunner", stormModel, Body);
            }

            // SPACE TRAVELER: 宇宙服と宇宙帽。
            Transform space = Set(view.transform, "CostumeSpaceTraveler");
            bodySets[(int)CharacterCostume.SpaceTraveler] = space.gameObject;
            Part(space, PrimitiveType.Cube, "Suit", new Vector3(0f, -0.2f, 0f), new Vector3(0.86f, 1.06f, 0.86f), Lit("CostumeSuit", new Color(0.92f, 0.93f, 0.96f)));
            Part(space, PrimitiveType.Cube, "ChestPanel", new Vector3(0f, 0.04f, -0.44f), new Vector3(0.3f, 0.16f, 0.02f),
                SandboxWireSceneBuilder.LoadOrCreateMaterial("CostumePanel", new Color(0.35f, 0.8f, 1f), unlit: true));
            Part(space, PrimitiveType.Cube, "NeckRing", new Vector3(0f, 0.33f, 0f), new Vector3(0.92f, 0.07f, 0.92f), Lit("CostumeRing", new Color(0.6f, 0.62f, 0.68f)));
            Part(space, PrimitiveType.Sphere, "Helmet", new Vector3(0f, 0.62f, 0f), new Vector3(1.1f, 0.8f, 1.1f),
                SandboxWireSceneBuilder.LoadOrCreateTransparentMaterial("CostumeHelmet", new Color(0.6f, 0.85f, 1f, 0.45f)));
            Transform spaceFacing = Set(facing, "CostumeSpaceTravelerFacing");
            facingSets[(int)CharacterCostume.SpaceTraveler] = spaceFacing.gameObject;
            Part(spaceFacing, PrimitiveType.Cube, "Backpack", new Vector3(-0.52f, 0f, 0f), new Vector3(0.24f, 0.78f, 0.62f), Lit("CostumePack", new Color(0.75f, 0.77f, 0.82f)));

            // PASTRY CHEF: クリーム色のコック帽とコックコート。
            Transform chef = Set(view.transform, "CostumePastryChef");
            bodySets[(int)CharacterCostume.PastryChef] = chef.gameObject;
            Material cream = Lit("CostumeCream", new Color(1f, 0.95f, 0.8f));
            Part(chef, PrimitiveType.Cube, "ChefCoat", new Vector3(0f, -0.18f, 0f), new Vector3(0.88f, 1.06f, 0.88f), cream);
            Material button = Lit("CostumeChefButton", new Color(0.78f, 0.62f, 0.45f));
            for (int row = 0; row < 3; row++)
            {
                float y = 0.12f - row * 0.2f;
                Part(chef, PrimitiveType.Sphere, $"ButtonLeft{row}", new Vector3(-0.12f, y, -0.445f), new Vector3(0.07f, 0.07f, 0.03f), button);
                Part(chef, PrimitiveType.Sphere, $"ButtonRight{row}", new Vector3(0.12f, y, -0.445f), new Vector3(0.07f, 0.07f, 0.03f), button);
            }
            Part(chef, PrimitiveType.Cube, "Scarf", new Vector3(0f, 0.32f, 0f), new Vector3(0.94f, 0.08f, 0.94f), Lit("CostumeChefScarf", new Color(1f, 0.6f, 0.68f)));
            Part(chef, PrimitiveType.Cylinder, "HatBand", new Vector3(0f, 1.0f, 0f), new Vector3(0.74f, 0.11f, 0.74f), cream);
            Part(chef, PrimitiveType.Sphere, "HatPuff", new Vector3(0f, 1.3f, 0f), new Vector3(1.0f, 0.62f, 1.0f), cream);

            // SOLDERER: 作業着、稲妻の線、ゴーグル、バッテリー。
            Transform solderer = Set(view.transform, "CostumeSolderer");
            bodySets[(int)CharacterCostume.Solderer] = solderer.gameObject;
            Part(solderer, PrimitiveType.Cube, "WorkSuit", new Vector3(0f, -0.2f, 0f), new Vector3(0.87f, 1.04f, 0.87f), Lit("CostumeWorkSuit", new Color(0.1f, 0.13f, 0.22f)));
            Material spark = SandboxWireSceneBuilder.LoadOrCreateMaterial("CostumeSpark", new Color(0.36f, 0.88f, 1f), unlit: true);
            // 胸の稲妻（斜めの 3 本の帯で Z の形）。
            PartRotated(solderer, PrimitiveType.Cube, "BoltTop", new Vector3(0.06f, 0.14f, -0.442f), new Vector3(0.07f, 0.26f, 0.02f), new Vector3(0f, 0f, -28f), spark);
            PartRotated(solderer, PrimitiveType.Cube, "BoltMiddle", new Vector3(0f, 0.01f, -0.442f), new Vector3(0.24f, 0.06f, 0.02f), new Vector3(0f, 0f, 18f), spark);
            PartRotated(solderer, PrimitiveType.Cube, "BoltBottom", new Vector3(-0.06f, -0.14f, -0.442f), new Vector3(0.07f, 0.26f, 0.02f), new Vector3(0f, 0f, -28f), spark);
            Part(solderer, PrimitiveType.Cube, "Belt", new Vector3(0f, -0.42f, 0f), new Vector3(0.9f, 0.08f, 0.9f), Lit("CostumeBelt", new Color(0.3f, 0.24f, 0.16f)));
            Material goggleFrame = Lit("CostumeGoggleFrame", new Color(0.2f, 0.2f, 0.22f));
            Part(solderer, PrimitiveType.Cube, "GoggleBand", new Vector3(0f, 0.72f, 0f), new Vector3(0.84f, 0.08f, 0.84f), goggleFrame);
            Material lens = SandboxWireSceneBuilder.LoadOrCreateMaterial("CostumeGoggleLens", new Color(1f, 0.7f, 0.15f), unlit: true);
            PartRotated(solderer, PrimitiveType.Cylinder, "GoggleLeft", new Vector3(-0.17f, 0.74f, -0.43f), new Vector3(0.2f, 0.03f, 0.2f), new Vector3(90f, 0f, 0f), lens);
            PartRotated(solderer, PrimitiveType.Cylinder, "GoggleRight", new Vector3(0.17f, 0.74f, -0.43f), new Vector3(0.2f, 0.03f, 0.2f), new Vector3(90f, 0f, 0f), lens);
            Transform soldererFacing = Set(facing, "CostumeSoldererFacing");
            facingSets[(int)CharacterCostume.Solderer] = soldererFacing.gameObject;
            Part(soldererFacing, PrimitiveType.Cube, "Battery", new Vector3(-0.5f, -0.05f, 0f), new Vector3(0.2f, 0.62f, 0.5f), Lit("CostumeBattery", new Color(0.85f, 0.65f, 0.1f)));
            Part(soldererFacing, PrimitiveType.Cube, "TerminalTop", new Vector3(-0.5f, 0.3f, -0.12f), new Vector3(0.1f, 0.1f, 0.1f), spark);
            Part(soldererFacing, PrimitiveType.Cube, "TerminalBottom", new Vector3(-0.5f, 0.3f, 0.12f), new Vector3(0.1f, 0.1f, 0.1f), black);

            // THIEF: 黒い服、目元の覆面、赤いスカーフ（後ろへなびく）、腰の茶色い巾着袋。
            Transform thief = Set(view.transform, "CostumeThief");
            bodySets[(int)CharacterCostume.Thief] = thief.gameObject;
            Part(thief, PrimitiveType.Cube, "ThiefSuit", new Vector3(0f, -0.2f, 0f), new Vector3(0.87f, 1.04f, 0.87f), Lit("CostumeThiefSuit", new Color(0.13f, 0.12f, 0.15f)));
            // ニット帽（頭の上を覆う帯と、丸い上）。
            Material cap = Lit("CostumeThiefHood", new Color(0.18f, 0.16f, 0.2f));
            Part(thief, PrimitiveType.Cube, "CapBand", new Vector3(0f, 0.8f, 0f), new Vector3(0.86f, 0.22f, 0.86f), cap);
            Part(thief, PrimitiveType.Sphere, "CapTop", new Vector3(0f, 0.9f, 0f), new Vector3(0.84f, 0.32f, 0.84f), cap);
            Part(thief, PrimitiveType.Cube, "Mask", new Vector3(0f, 0.5f, 0f), new Vector3(0.86f, 0.13f, 0.86f), black);
            Material scarf = Lit("CostumeThiefScarf", new Color(0.72f, 0.12f, 0.12f));
            Part(thief, PrimitiveType.Cube, "Scarf", new Vector3(0f, 0.32f, 0f), new Vector3(0.94f, 0.09f, 0.94f), scarf);
            Material leather = Lit("CostumeThiefLeather", new Color(0.36f, 0.22f, 0.1f));
            Part(thief, PrimitiveType.Cube, "ThiefBelt", new Vector3(0f, -0.38f, 0f), new Vector3(0.9f, 0.07f, 0.9f), leather);
            Material pouch = Lit("CostumeThiefPouch", new Color(0.62f, 0.4f, 0.2f));
            Part(thief, PrimitiveType.Sphere, "Pouch", new Vector3(0.22f, -0.5f, -0.44f), new Vector3(0.24f, 0.24f, 0.14f), pouch);
            Part(thief, PrimitiveType.Cube, "PouchTie", new Vector3(0.22f, -0.38f, -0.46f), new Vector3(0.1f, 0.06f, 0.04f), leather);
            Transform thiefFacing = Set(facing, "CostumeThiefFacing");
            facingSets[(int)CharacterCostume.Thief] = thiefFacing.gameObject;
            PartRotated(thiefFacing, PrimitiveType.Cube, "ScarfTail", new Vector3(-0.56f, 0.24f, 0f), new Vector3(0.42f, 0.08f, 0.2f), new Vector3(0f, 0f, 18f), scarf);

            // JUGGERNAUT: 戦車の 3D モデル（docs/13 3.37）。
            if (models)
            {
                GameObject tankModel = LoadOrBuild(Characters.JuggernautModelBuilder.PrefabPath, () => Characters.JuggernautModelBuilder.Build());
                bodySets[(int)CharacterCostume.Juggernaut] = ModelSet(view.transform, "CostumeJuggernaut", tankModel, TankBox);
            }

            var hides = new bool[count];
            hides[(int)CharacterCostume.StormRunner] = true;
            hides[(int)CharacterCostume.Juggernaut] = true;
            var costume = view.AddComponent<CostumeView>();
            // 向きの印（衣装の部品より前に作った、facing のすぐ下の表示）。
            costume.Configure(bodySets, facingSets, view.GetComponent<Renderer>(), hides, facingMarks);
            return costume;
        }

        private static Material Lit(string name, Color color)
        {
            return SandboxWireSceneBuilder.LoadOrCreateMaterial(name, color);
        }

        // 衣装 1 つの部品の親（最初は隠す）。
        private static Transform Set(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.SetActive(false);
            return go.transform;
        }

        // 3D モデルの衣装。箱の大きさ box で歪まないように、入れ物で打ち消す。
        private static GameObject ModelSet(Transform parent, string name, GameObject model, Vector3 box)
        {
            Transform set = Set(parent, name);
            set.localScale = new Vector3(1f / box.x, 1f / box.y, 1f / box.z);
            UnityEditor.PrefabUtility.InstantiatePrefab(model, set);
            return set.gameObject;
        }

        private static GameObject LoadOrBuild(string path, Action build)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                return prefab;
            }
            build();
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        // 部品 1 つ（center と size は箱の真ん中からの m）。
        private static void Part(Transform parent, PrimitiveType type, string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject go = SandboxWireSceneBuilder.CreateVisual(type, name, material, Divide(size));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Divide(center);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 回した部品 1 つ（rotation 度）。箱の大きさで歪まないように、入れ物で箱の大きさを打ち消してから回す。
        private static void PartRotated(Transform parent, PrimitiveType type, string name, Vector3 center, Vector3 size, Vector3 rotation,
            Material material)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = Divide(center);
            holder.transform.localScale = Divide(Vector3.one);
            holder.transform.localEulerAngles = rotation;
            GameObject go = SandboxWireSceneBuilder.CreateVisual(type, name + "Part", material, size);
            go.transform.SetParent(holder.transform, false);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Vector3 Divide(Vector3 value)
        {
            return new Vector3(value.x / Body.x, value.y / Body.y, value.z / Body.z);
        }
    }
}
