using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 水族館の生き物の仕掛け（2026-12-02 の要望）の見た目: 屋外の氷を歩くキングペンギンと、奥の岩の上でビーチボールを跳ね飛ばす
    /// カリフォルニアアシカ。図形を組み合わせた低ポリの模型で、関節ごとに回せるように親子にする（動きは PenguinView・SeaLionView）。
    /// 頭はどれも +X を向く（左は +Z、右は -Z）。手本は docs/16 6.17。
    /// </summary>
    internal static class AquariumAnimals
    {
        private static Transform Pivot(string name, Transform parent, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        private static GameObject Part(GameObject go, bool shadows = true)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static Material Glossy(StageDecor decor, string name, Color color, float smoothness)
        {
            Material material = decor.Lit(name, color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---- キングペンギン ----

        /// <summary>
        /// キングペンギン（背丈約 1.1m。灰色の背・白い腹・胸の上の黄色からだいだい・黒い頭と耳のだいだいの斑・長いくちばしの下のだいだいの筋）。
        /// 足元が原点（体の傾きは足元が中心）。
        /// </summary>
        public static void CreatePenguin(Transform trap, StageTrapAuthoring authoring, TrapSpec spec, StageDecor decor)
        {
            Material back = Glossy(decor, "PenguinBack", new Color(0.36f, 0.4f, 0.45f), 0.55f);
            Material black = Glossy(decor, "PenguinBlack", new Color(0.05f, 0.05f, 0.06f), 0.6f);
            Material belly = Glossy(decor, "PenguinBelly", new Color(0.95f, 0.94f, 0.9f), 0.4f);
            Material chest = Glossy(decor, "PenguinChest", new Color(1f, 0.72f, 0.24f), 0.45f);
            Material patch = Glossy(decor, "PenguinEarPatch", new Color(1f, 0.55f, 0.1f), 0.45f);
            Material bill = Glossy(decor, "PenguinBillStripe", new Color(0.98f, 0.45f, 0.2f), 0.5f);
            Material foot = decor.Lit("PenguinFoot", new Color(0.12f, 0.11f, 0.12f));
            Material eye = Glossy(decor, "PenguinEye", new Color(0.02f, 0.02f, 0.02f), 0.95f);

            float height = Mathf.Max(0.6f, spec.BodySize.y);
            float S = height / 1.1f;
            var root = Pivot("Penguin", trap, Vector3.zero);
            var pose = Pivot("Pose", root, Vector3.zero);
            var body = Pivot("Body", pose, Vector3.zero);
            // 胴（洋梨の形: 下がふくらみ、肩へ細くなる）。背は灰色、前は白い腹。
            Part(decor.Sphere("Back", body, new Vector3(-0.02f, 0.46f, 0f) * S, new Vector3(0.5f, 0.86f, 0.48f) * S, back));
            Part(decor.Sphere("Hips", body, new Vector3(0f, 0.26f, 0f) * S, new Vector3(0.52f, 0.5f, 0.5f) * S, back));
            Part(decor.Sphere("Belly", body, new Vector3(0.06f, 0.42f, 0f) * S, new Vector3(0.44f, 0.8f, 0.44f) * S, belly), false);
            Part(decor.Sphere("BellyLow", body, new Vector3(0.05f, 0.26f, 0f) * S, new Vector3(0.48f, 0.46f, 0.46f) * S, belly), false);
            // 胸の上の黄色からだいだい（のどへ濃くなる）と、黒い頭へつながる首。
            Part(decor.Sphere("Chest", body, new Vector3(0.1f, 0.74f, 0f) * S, new Vector3(0.3f, 0.28f, 0.34f) * S, chest), false);
            Part(decor.Sphere("Throat", body, new Vector3(0.1f, 0.84f, 0f) * S, new Vector3(0.22f, 0.2f, 0.26f) * S, patch), false);
            Part(decor.Sphere("Neck", body, new Vector3(0f, 0.86f, 0f) * S, new Vector3(0.3f, 0.26f, 0.3f) * S, black));
            // 尾（短く、後ろの下へ）。
            GameObject tail = decor.Box("Tail", body, new Vector3(-0.24f, 0.08f, 0f) * S, new Vector3(0.14f, 0.04f, 0.16f) * S, black);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            Part(tail, false);

            // 頭（首の上で回す）: 黒い頭、耳の斑、長く少し下へ曲がるくちばし（下のだいだいの筋）、目。
            Transform head = Pivot("Head", body, new Vector3(0.02f, 0.96f, 0f) * S);
            Part(decor.Sphere("Skull", head, new Vector3(0.02f, 0.04f, 0f) * S, new Vector3(0.22f, 0.2f, 0.19f) * S, black));
            GameObject upper = decor.Cylinder("Bill", head, new Vector3(0.18f, 0.02f, 0f) * S, new Vector3(0.045f, 0.1f, 0.04f) * S, black);
            upper.transform.localRotation = Quaternion.Euler(0f, 0f, -98f);
            Part(upper, false);
            GameObject stripe = decor.Box("BillStripe", head, new Vector3(0.17f, -0.005f, 0f) * S, new Vector3(0.12f, 0.016f, 0.035f) * S, bill);
            stripe.transform.localRotation = Quaternion.Euler(0f, 0f, -8f);
            Part(stripe, false);
            foreach (float z in new[] { -1f, 1f })
            {
                GameObject ear = decor.Sphere("EarPatch", head, new Vector3(-0.03f, 0.0f, z * 0.085f) * S, new Vector3(0.1f, 0.12f, 0.04f) * S, patch);
                ear.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
                Part(ear, false);
                Part(decor.Sphere("Eye", head, new Vector3(0.07f, 0.06f, z * 0.08f) * S, Vector3.one * 0.03f * S, eye), false);
            }

            // 翼（肩で回す。外は灰色がかった黒、内側は白）。0 が左（+Z）、1 が右（-Z）。
            var flippers = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? 1f : -1f;
                flippers[i] = Pivot(i == 0 ? "FlipperLeft" : "FlipperRight", body, new Vector3(-0.01f, 0.76f, z * 0.23f) * S);
                GameObject arm = decor.Box("Flipper", flippers[i], new Vector3(-0.02f, -0.2f, z * 0.01f) * S, new Vector3(0.11f, 0.42f, 0.03f) * S, back);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, 6f);
                Part(arm);
                GameObject edge = decor.Box("FlipperUnder", flippers[i], new Vector3(-0.01f, -0.2f, -z * 0.008f) * S, new Vector3(0.09f, 0.38f, 0.02f) * S, belly);
                edge.transform.localRotation = Quaternion.Euler(0f, 0f, 6f);
                Part(edge, false);
            }
            // 足（足首で回す。短い指が前へ）。
            var feet = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? 1f : -1f;
                feet[i] = Pivot(i == 0 ? "FootLeft" : "FootRight", body, new Vector3(0.04f, 0.03f, z * 0.1f) * S);
                Part(decor.Box("Foot", feet[i], new Vector3(0.07f, -0.01f, 0f) * S, new Vector3(0.18f, 0.035f, 0.1f) * S, foot), false);
            }

            // 滑るときにけり上げる氷の粉。
            ParticleSystem spray = new ParticleFx
            {
                Name = "PenguinSpray", LifetimeMin = 0.3f, LifetimeMax = 0.7f, SpeedMin = 1.2f, SpeedMax = 2.6f, SizeMin = 0.06f, SizeMax = 0.16f, Gravity = 0.9f,
                ConeAngle = 40f, ConeRadius = 0.15f, Colors = ParticleFx.Ramp(new[] { (new Color(0.95f, 0.98f, 1f), 0f), (new Color(0.8f, 0.9f, 1f), 1f) },
                    new[] { (0.85f, 0f), (0f, 1f) }), MaxParticles = 80,
            }.Build(trap, Vector3.zero, Quaternion.Euler(-60f, 0f, 0f), decor.Folder);
            var view = trap.gameObject.AddComponent<PenguinView>();
            view.Configure(root, pose, body, head, flippers, feet, spray);
        }

        // ---- カリフォルニアアシカとビーチボール ----

        /// <summary>
        /// 奥の岩の上に座るカリフォルニアアシカ（体長約 2m。ぬれた焦げ茶の毛・耳たぶ・長いひげ）と、ボール（仕掛けの半径）・ボールの入ったかご。
        /// アシカは物体の位置（鼻。奥行き spec.Depth）の下の岩の上に置く。岩そのものは水族館の飾り（AquariumStage）が置く。
        /// </summary>
        /// <summary>アシカの大きさ（1 で体の長さ約 2.3m）と、体の付け根から鼻までの高さ（m。仕掛けの鼻の位置から岩の高さを決める）。</summary>
        public const float SeaLionScale = 1.3f;
        public const float NoseHeight = 1.8f * SeaLionScale;

        public static void CreateSeaLion(Transform trap, StageTrapAuthoring authoring, TrapSpec spec, StageDecor decor, Material warningMaterial)
        {
            // 乾いたカリフォルニアアシカの明るい茶色（濡れると黒っぽいが、岩の上で乾いている。夕方の暗い所でも体の形が見える明るさ）。
            Material fur = Glossy(decor, "SeaLionFur", new Color(0.4f, 0.28f, 0.17f), 0.7f);
            Material muzzle = Glossy(decor, "SeaLionMuzzle", new Color(0.5f, 0.38f, 0.26f), 0.65f);
            Material dark = Glossy(decor, "SeaLionDark", new Color(0.03f, 0.025f, 0.02f), 0.95f);
            Material whisker = decor.Lit("SeaLionWhisker", new Color(0.9f, 0.88f, 0.82f));
            Material basket = decor.Lit("BallBasket", new Color(0.2f, 0.5f, 0.85f));
            Material basketRim = decor.Lit("BallBasketRim", new Color(0.95f, 0.95f, 0.95f));

            // 体の長さ約 3m（オスのカリフォルニアアシカは 2〜2.5m。奥の岩の上でも形が分かるよう少し大きく）。
            const float S = SeaLionScale;
            // 鼻が仕掛けの位置に来るように、体の付け根を鼻の NoseHeight 下に置く。
            var root = Pivot("SeaLion", trap, new Vector3(0f, -NoseHeight, spec.Depth));
            var pose = Pivot("Pose", root, Vector3.zero);
            // 胴: 後ろへ寝かせた腰と、起こした胸（前足で支える）。
            GameObject hips = decor.Sphere("Hips", pose, new Vector3(-0.75f, 0.28f, 0f) * S, new Vector3(1.1f, 0.48f, 0.56f) * S, fur);
            hips.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            Part(hips);
            GameObject torso = decor.Sphere("Torso", pose, new Vector3(-0.15f, 0.55f, 0f) * S, new Vector3(0.95f, 0.9f, 0.66f) * S, fur);
            torso.transform.localRotation = Quaternion.Euler(0f, 0f, 40f);
            Part(torso);
            Part(decor.Sphere("Chest", pose, new Vector3(0.12f, 0.8f, 0f) * S, new Vector3(0.56f, 0.7f, 0.6f) * S, fur));
            // 後ろ足（尾の先で左右へ開く）。
            foreach (float z in new[] { -1f, 1f })
            {
                GameObject hind = decor.Box("HindFlipper", pose, new Vector3(-1.32f, 0.08f, z * 0.2f) * S, new Vector3(0.42f, 0.04f, 0.2f) * S, dark);
                hind.transform.localRotation = Quaternion.Euler(0f, z * 28f, 0f);
                Part(hind, false);
            }
            // 首（胸の上で回す）と頭（首の先で回す）。
            Transform neck = Pivot("Neck", pose, new Vector3(0.16f, 1.05f, 0f) * S);
            GameObject neckPart = decor.Cylinder("NeckPart", neck, new Vector3(0.04f, 0.2f, 0f) * S, new Vector3(0.36f, 0.24f, 0.34f) * S, fur);
            neckPart.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            Part(neckPart);
            Transform head = Pivot("Head", neck, new Vector3(0.08f, 0.46f, 0f) * S);
            Part(decor.Sphere("Skull", head, new Vector3(0.02f, 0.02f, 0f) * S, new Vector3(0.3f, 0.26f, 0.26f) * S, fur));
            Part(decor.Sphere("Snout", head, new Vector3(0.2f, -0.02f, 0f) * S, new Vector3(0.22f, 0.15f, 0.16f) * S, muzzle));
            Transform nose = Pivot("NoseTip", head, new Vector3(0.32f, 0.0f, 0f) * S);
            Part(decor.Sphere("Nose", nose, Vector3.zero, new Vector3(0.06f, 0.05f, 0.08f) * S, dark), false);
            Transform jaw = Pivot("Jaw", head, new Vector3(0.06f, -0.07f, 0f) * S);
            Part(decor.Sphere("LowerJaw", jaw, new Vector3(0.12f, -0.02f, 0f) * S, new Vector3(0.22f, 0.07f, 0.12f) * S, muzzle), false);
            foreach (float z in new[] { -1f, 1f })
            {
                Part(decor.Sphere("Eye", head, new Vector3(0.1f, 0.07f, z * 0.1f) * S, new Vector3(0.05f, 0.05f, 0.04f) * S, dark), false);
                GameObject ear = decor.Box("EarFlap", head, new Vector3(-0.06f, 0.06f, z * 0.13f) * S, new Vector3(0.05f, 0.02f, 0.02f) * S, dark);
                ear.transform.localRotation = Quaternion.Euler(0f, 0f, -30f);
                Part(ear, false);
                for (int w = 0; w < 4; w++)
                {
                    GameObject hair = decor.Box("Whisker", head, new Vector3(0.24f, -0.03f + w * 0.012f, z * 0.09f) * S, new Vector3(0.005f, 0.005f, 0.16f) * S,
                        whisker);
                    hair.transform.localRotation = Quaternion.Euler(0f, z * (14f + w * 8f), (w - 1.5f) * 7f);
                    Part(hair, false);
                }
            }
            // 前足（肩で回す。岩に突いて体を支える）。0 が左（+Z）、1 が右（-Z）。
            var flippers = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? 1f : -1f;
                flippers[i] = Pivot(i == 0 ? "ForeLeft" : "ForeRight", pose, new Vector3(0.22f, 0.66f, z * 0.26f) * S);
                GameObject arm = decor.Box("ForeFlipper", flippers[i], new Vector3(0.1f, -0.32f, 0f) * S, new Vector3(0.16f, 0.62f, 0.06f) * S, fur);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
                Part(arm);
                GameObject hand = decor.Box("Palm", flippers[i], new Vector3(0.26f, -0.62f, 0f) * S, new Vector3(0.32f, 0.03f, 0.16f) * S, dark);
                Part(hand, false);
            }

            // ボール（Airerage/StreetActor の頂点の色で塗り分け、手前へ消えるときは網目で薄くする）と、かご（受け取る所）・かごの中の予備のボール。
            Mesh ballMesh = BeachBallMesh();
            Material ballMaterial = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("BeachBall", "Airerage/StreetActor", m =>
            {
                m.SetFloat("_Smoothness", 0.62f);
                m.SetFloat("_Fade", 1f);
                m.SetFloat("_StepRate", 0f);
                m.SetFloat("_Lights", 0f);
            }, decor.Folder);
            float r = spec.Radius;
            GameObject ball = ProceduralMesh.Place("BeachBall", trap, ballMesh, Vector3.zero, Quaternion.identity, Vector3.one * r, ballMaterial);
            ball.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // かごは低い網のかご（ボールが半分見える）。予備のボールを 2 つ。
            Transform bucket = Pivot("BallBasket", root, new Vector3(1.1f, 0f, 0.8f) * S);
            float tubRadius = r * 2.1f;
            Part(decor.Cylinder("Tub", bucket, new Vector3(0f, 0.18f, 0f), new Vector3(tubRadius * 2f, 0.18f, tubRadius * 2f), basket));
            Part(decor.Cylinder("Rim", bucket, new Vector3(0f, 0.37f, 0f), new Vector3(tubRadius * 2.06f, 0.025f, tubRadius * 2.06f), basketRim), false);
            for (int i = 0; i < 2; i++)
            {
                GameObject spare = ProceduralMesh.Place("SpareBall", bucket, ballMesh, new Vector3((i - 0.5f) * r * 1.9f, 0.3f + r * 0.6f, (i - 0.5f) * r * 0.4f),
                    Quaternion.Euler(i * 40f + 15f, i * 70f, i * 25f), Vector3.one * r, ballMaterial);
                spare.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // 着地で舞う氷の粉。
            ParticleSystem impact = new ParticleFx
            {
                Name = "BallImpact", LifetimeMin = 0.35f, LifetimeMax = 0.8f, SpeedMin = 2f, SpeedMax = 5f, SizeMin = 0.1f, SizeMax = 0.28f, Gravity = 1.1f,
                ConeAngle = 70f, ConeRadius = 0.5f, GrowFrom = 0.7f, GrowTo = 1.3f, Colors = ParticleFx.Ramp(new[] { (new Color(0.96f, 0.99f, 1f), 0f),
                    (new Color(0.82f, 0.92f, 1f), 1f) }, new[] { (0.8f, 0f), (0f, 1f) }), MaxParticles = 90,
            }.Build(trap, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            var view = trap.gameObject.AddComponent<SeaLionView>();
            view.Configure(root, pose, neck, head, jaw, nose, flippers, ball.transform, bucket, impact, warningMaterial);
        }

        /// <summary>
        /// ビーチボールの網（半径 1。赤・白・青・白・黄・白の 6 枚の舟形と、上下の白い丸）。頂点の色が塗り（不透明度 0 で色を掛けない）、
        /// UV の x は部品の番号 0（Airerage/StreetActor）。舟形の境目は頂点を分けて、色がにじまないようにする。
        /// </summary>
        private static Mesh BeachBallMesh()
        {
            Color[] gores =
            {
                new Color(0.92f, 0.16f, 0.13f), new Color(0.97f, 0.97f, 0.95f), new Color(0.14f, 0.38f, 0.9f), new Color(0.97f, 0.97f, 0.95f),
                new Color(1f, 0.8f, 0.1f), new Color(0.97f, 0.97f, 0.95f),
            };
            Color cap = new Color(0.97f, 0.97f, 0.95f);
            const int perGore = 6;
            const int rings = 14;
            const float capLatitude = 72f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            void Strip(float lonFrom, float lonTo, int steps, float latFrom, float latTo, int latSteps, Color color)
            {
                int start = vertices.Count;
                for (int j = 0; j <= latSteps; j++)
                {
                    float lat = Mathf.Lerp(latFrom, latTo, j / (float)latSteps) * Mathf.Deg2Rad;
                    for (int i = 0; i <= steps; i++)
                    {
                        float lon = Mathf.Lerp(lonFrom, lonTo, i / (float)steps) * Mathf.Deg2Rad;
                        var n = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                        vertices.Add(n);
                        normals.Add(n);
                        colors.Add(new Color(color.r, color.g, color.b, 0f));
                        uvs.Add(Vector2.zero);
                    }
                }
                int row = steps + 1;
                for (int j = 0; j < latSteps; j++)
                {
                    for (int i = 0; i < steps; i++)
                    {
                        int a = start + j * row + i;
                        int b = a + row;
                        // 外向き（緯度が上がる向きと経度が増える向きから、表は外）。
                        triangles.Add(a);
                        triangles.Add(b);
                        triangles.Add(a + 1);
                        triangles.Add(a + 1);
                        triangles.Add(b);
                        triangles.Add(b + 1);
                    }
                }
            }
            for (int g = 0; g < gores.Length; g++)
            {
                Strip(g * 60f, (g + 1) * 60f, perGore, -capLatitude, capLatitude, rings, gores[g]);
            }
            Strip(0f, 360f, gores.Length * perGore, capLatitude, 90f, 2, cap);
            Strip(0f, 360f, gores.Length * perGore, -90f, -capLatitude, 2, cap);
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh("Aquarium", "BeachBall");
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
