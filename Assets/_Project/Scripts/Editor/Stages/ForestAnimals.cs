using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 森の動物（秋の森。2026-12-02 の要望）の見た目: カワウソ・ニホンジカ・アオサギを、図形を組み合わせた低ポリの模型で作り、関節ごとに
    /// 回せるように親子にする（動きは OtterView・DeerView・HeronView）。頭はどれも +X を向く。手本は docs/16 6.15。
    /// より精巧な見た目にするなら、骨と動きの入った 3D のアセット（docs/16 6.15 の候補）に差し替える。
    /// </summary>
    internal static class ForestAnimals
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

        // ---- カワウソ ----

        public static void CreateOtter(Transform trap, StageTrapAuthoring authoring, TrapSpec spec, StageDecor decor)
        {
            Material fur = decor.Lit("OtterFur", new Color(0.3f, 0.19f, 0.11f));
            Material belly = decor.Lit("OtterBelly", new Color(0.66f, 0.54f, 0.4f));
            Material dark = decor.Lit("OtterNose", new Color(0.05f, 0.04f, 0.04f));
            Material whisker = decor.Lit("OtterWhisker", new Color(0.85f, 0.82f, 0.75f));
            Material shell = decor.Lit("WalnutShell", new Color(0.45f, 0.29f, 0.14f));
            Material cap = decor.Lit("AcornCap", new Color(0.33f, 0.25f, 0.14f));

            const float S = 1.35f;
            var root = Pivot("Otter", trap, Vector3.zero);
            var pose = Pivot("Pose", root, Vector3.zero);
            // 胴（細長く、胸が少し太い）と、腹・のどの明るい毛。
            Part(decor.Sphere("Body", pose, Vector3.zero, new Vector3(0.95f, 0.38f, 0.38f) * S, fur));
            Part(decor.Sphere("Chest", pose, new Vector3(0.28f, 0.02f, 0f) * S, new Vector3(0.48f, 0.4f, 0.4f) * S, fur));
            Part(decor.Sphere("Belly", pose, new Vector3(0.18f, -0.06f, -0.02f) * S, new Vector3(0.62f, 0.3f, 0.34f) * S, belly), false);
            Transform head = Pivot("Head", pose, new Vector3(0.5f, 0.1f, 0f) * S);
            Part(decor.Sphere("Skull", head, new Vector3(0.1f, 0f, 0f) * S, new Vector3(0.3f, 0.24f, 0.26f) * S, fur));
            Part(decor.Sphere("Muzzle", head, new Vector3(0.22f, -0.04f, 0f) * S, new Vector3(0.16f, 0.12f, 0.17f) * S, belly));
            Part(decor.Sphere("Nose", head, new Vector3(0.3f, -0.01f, 0f) * S, new Vector3(0.06f, 0.045f, 0.07f) * S, dark), false);
            foreach (float z in new[] { -1f, 1f })
            {
                Part(decor.Sphere("Eye", head, new Vector3(0.17f, 0.05f, z * 0.09f) * S, Vector3.one * 0.04f * S, dark), false);
                Part(decor.Sphere("Ear", head, new Vector3(0.02f, 0.09f, z * 0.11f) * S, new Vector3(0.05f, 0.05f, 0.03f) * S, fur), false);
                for (int w = 0; w < 3; w++)
                {
                    GameObject hair = decor.Box("Whisker", head, new Vector3(0.24f, -0.04f + w * 0.015f, z * 0.13f) * S, new Vector3(0.006f, 0.006f, 0.12f) * S, whisker);
                    hair.transform.localRotation = Quaternion.Euler(0f, z * (20f + w * 10f), (w - 1) * 8f);
                    Part(hair, false);
                }
            }
            // 前足・後ろ足（付け根で回す。短い足と水かきの足先）。
            var fore = new Transform[2];
            var hind = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? 0.14f : -0.14f;
                fore[i] = Pivot(i == 0 ? "ForeLeft" : "ForeRight", pose, new Vector3(0.32f, -0.08f, z) * S);
                Part(decor.Cylinder("Leg", fore[i], new Vector3(0f, -0.1f, 0f) * S, new Vector3(0.08f, 0.1f, 0.08f) * S, fur));
                Part(decor.Sphere("Paw", fore[i], new Vector3(0.03f, -0.2f, 0f) * S, new Vector3(0.1f, 0.06f, 0.09f) * S, fur), false);
                hind[i] = Pivot(i == 0 ? "HindLeft" : "HindRight", pose, new Vector3(-0.3f, -0.1f, z * 1.05f) * S);
                Part(decor.Cylinder("Leg", hind[i], new Vector3(0f, -0.1f, 0f) * S, new Vector3(0.1f, 0.1f, 0.1f) * S, fur));
                Part(decor.Sphere("Foot", hind[i], new Vector3(0.06f, -0.2f, 0f) * S, new Vector3(0.17f, 0.05f, 0.12f) * S, fur), false);
            }
            // しっぽ（付け根が太く、先へ細くなる。体の後ろへまっすぐ）。
            Transform tail = Pivot("Tail", pose, new Vector3(-0.44f, -0.02f, 0f) * S);
            for (int k = 0; k < 3; k++)
            {
                float r = (0.17f - k * 0.05f) * S;
                GameObject segment = decor.Cylinder("TailSegment", tail, new Vector3(-(0.12f + k * 0.17f), -k * 0.02f, 0f) * S, new Vector3(r, 0.1f * S, r), fur);
                segment.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Part(segment);
            }
            // 木の実（クルミ。殻のしわの筋は小さな帯で）。
            Transform Nut(string name, Transform parent)
            {
                var nut = new GameObject(name).transform;
                nut.SetParent(parent, false);
                Part(decor.Sphere("Shell", nut, Vector3.zero, new Vector3(0.34f, 0.3f, 0.3f), shell));
                Part(decor.Box("Seam", nut, Vector3.zero, new Vector3(0.36f, 0.02f, 0.32f), cap), false);
                Part(decor.Sphere("Tip", nut, new Vector3(0.17f, 0f, 0f), Vector3.one * 0.06f, cap), false);
                nut.gameObject.SetActive(false);
                return nut;
            }
            Transform held = Nut("HeldNut", trap);
            var nutsRoot = Pivot("Nuts", trap, Vector3.zero);
            var nuts = new Transform[8];
            for (int i = 0; i < nuts.Length; i++)
            {
                nuts[i] = Nut($"Nut{i}", nutsRoot);
            }
            // 水しぶき（跳び出す・潜るとき）と、体を震わせて飛ぶしずく。
            ParticleSystem splash = new ParticleFx
            {
                Name = "OtterSplash", LifetimeMin = 0.4f, LifetimeMax = 0.9f, SpeedMin = 3f, SpeedMax = 7f, SizeMin = 0.12f, SizeMax = 0.3f, Gravity = 1.6f,
                ConeAngle = 35f, ConeRadius = 0.3f, Colors = ParticleFx.Ramp(new[] { (new Color(0.85f, 0.95f, 1f), 0f), (new Color(0.7f, 0.85f, 0.95f), 1f) },
                    new[] { (0.9f, 0f), (0f, 1f) }), MaxParticles = 80,
            }.Build(trap, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            ParticleSystem drops = new ParticleFx
            {
                Name = "OtterDrops", LifetimeMin = 0.3f, LifetimeMax = 0.6f, SpeedMin = 2f, SpeedMax = 4.5f, SizeMin = 0.05f, SizeMax = 0.12f, Gravity = 1.2f,
                ConeAngle = 80f, ConeRadius = 0.2f, Colors = ParticleFx.Ramp(new[] { (new Color(0.85f, 0.95f, 1f), 0f), (new Color(0.75f, 0.88f, 0.98f), 1f) },
                    new[] { (0.85f, 0f), (0f, 1f) }), MaxParticles = 60,
            }.Build(trap, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            var view = trap.gameObject.AddComponent<OtterView>();
            view.Configure(root, pose, head, tail, fore, hind, held, nuts, splash, drops);
            root.gameObject.SetActive(false);
        }

        // ---- ニホンジカ ----

        public static void CreateDeer(Transform trap, StageTrapAuthoring authoring, TrapSpec spec, StageDecor decor)
        {
            Material coat = decor.Lit("DeerCoat", new Color(0.36f, 0.29f, 0.22f));
            Material legs = decor.Lit("DeerLegs", new Color(0.3f, 0.24f, 0.18f));
            Material white = decor.Lit("DeerRump", new Color(0.92f, 0.9f, 0.86f));
            Material dark = decor.Lit("DeerDark", new Color(0.07f, 0.06f, 0.05f));
            Material antler = decor.Lit("DeerAntler", new Color(0.8f, 0.74f, 0.6f));

            const float S = 1.15f;
            var root = Pivot("Deer", trap, Vector3.zero);
            var pose = Pivot("Pose", root, Vector3.zero);
            // 胴（肩が少し高い）・白い尻の毛（黒い縁）。
            Part(decor.Sphere("Body", pose, new Vector3(0f, 0.05f, 0f) * S, new Vector3(1.5f, 0.72f, 0.58f) * S, coat));
            Part(decor.Sphere("Shoulder", pose, new Vector3(0.45f, 0.12f, 0f) * S, new Vector3(0.7f, 0.74f, 0.6f) * S, coat));
            Part(decor.Sphere("RumpPatch", pose, new Vector3(-0.68f, 0.1f, 0f) * S, new Vector3(0.22f, 0.46f, 0.44f) * S, white), false);
            Part(decor.Sphere("RumpEdge", pose, new Vector3(-0.64f, 0.1f, 0f) * S, new Vector3(0.22f, 0.5f, 0.48f) * S, dark), false);
            // 首と頭（首の付け根で回す）・耳・目・鼻・枝分かれした角（雄の冬。3 つの枝）。
            Transform neck = Pivot("Neck", pose, new Vector3(0.62f, 0.25f, 0f) * S);
            GameObject neckPart = decor.Cylinder("NeckPart", neck, new Vector3(0.14f, 0.28f, 0f) * S, new Vector3(0.28f, 0.3f, 0.28f) * S, coat);
            neckPart.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            Part(neckPart);
            Transform head = Pivot("Head", neck, new Vector3(0.32f, 0.58f, 0f) * S);
            Part(decor.Sphere("Skull", head, Vector3.zero, new Vector3(0.36f, 0.26f, 0.24f) * S, coat));
            Part(decor.Sphere("Snout", head, new Vector3(0.22f, -0.06f, 0f) * S, new Vector3(0.24f, 0.15f, 0.15f) * S, coat));
            Part(decor.Sphere("Nose", head, new Vector3(0.33f, -0.06f, 0f) * S, new Vector3(0.06f, 0.06f, 0.08f) * S, dark), false);
            foreach (float z in new[] { -1f, 1f })
            {
                Part(decor.Sphere("Eye", head, new Vector3(0.07f, 0.05f, z * 0.11f) * S, Vector3.one * 0.05f * S, dark), false);
                GameObject ear = decor.Sphere("Ear", head, new Vector3(-0.08f, 0.12f, z * 0.15f) * S, new Vector3(0.08f, 0.17f, 0.05f) * S, coat);
                ear.transform.localRotation = Quaternion.Euler(z * 30f, 0f, -20f);
                Part(ear, false);
                // 角: 幹と、前・後ろの枝。
                Transform beam = Pivot("Antler", head, new Vector3(-0.02f, 0.13f, z * 0.07f) * S);
                beam.localRotation = Quaternion.Euler(z * -18f, 0f, -12f);
                Part(decor.Cylinder("Beam", beam, new Vector3(0f, 0.22f, 0f) * S, new Vector3(0.035f, 0.22f, 0.035f) * S, antler));
                GameObject brow = decor.Cylinder("Brow", beam, new Vector3(0.07f, 0.1f, 0f) * S, new Vector3(0.025f, 0.09f, 0.025f) * S, antler);
                brow.transform.localRotation = Quaternion.Euler(0f, 0f, -55f);
                Part(brow, false);
                GameObject tine = decor.Cylinder("Tine", beam, new Vector3(-0.06f, 0.36f, 0f) * S, new Vector3(0.022f, 0.1f, 0.022f) * S, antler);
                tine.transform.localRotation = Quaternion.Euler(0f, 0f, 40f);
                Part(tine, false);
            }
            // しっぽ（付け根で立てる。裏が白い）。
            Transform tail = Pivot("Tail", pose, new Vector3(-0.74f, 0.28f, 0f) * S);
            Part(decor.Sphere("TailTop", tail, new Vector3(-0.08f, 0f, 0f) * S, new Vector3(0.2f, 0.1f, 0.12f) * S, coat), false);
            Part(decor.Sphere("TailUnder", tail, new Vector3(-0.08f, -0.03f, 0f) * S, new Vector3(0.19f, 0.08f, 0.13f) * S, white), false);
            // 足（付け根 → 膝 → ひづめ）。前左・前右・後左・後右。
            var upper = new Transform[4];
            var lower = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float z = i % 2 == 0 ? 0.17f : -0.17f;
                upper[i] = Pivot(front ? "Fore" : "Hind", pose, new Vector3(front ? 0.52f : -0.52f, -0.2f, z) * S);
                Part(decor.Cylinder("Thigh", upper[i], new Vector3(0f, -0.25f, 0f) * S, new Vector3(front ? 0.13f : 0.17f, 0.27f, 0.13f) * S, front ? coat : coat));
                lower[i] = Pivot("Knee", upper[i], new Vector3(0f, -0.52f, 0f) * S);
                Part(decor.Cylinder("Shin", lower[i], new Vector3(0f, -0.28f, 0f) * S, new Vector3(0.07f, 0.28f, 0.07f) * S, legs));
                Part(decor.Box("Hoof", lower[i], new Vector3(0.02f, -0.58f, 0f) * S, new Vector3(0.1f, 0.06f, 0.08f) * S, dark), false);
            }
            // 着地の土ぼこりと落ち葉。
            ParticleSystem dust = new ParticleFx
            {
                Name = "DeerDust", LifetimeMin = 0.5f, LifetimeMax = 1.1f, SpeedMin = 1f, SpeedMax = 2.6f, SizeMin = 0.3f, SizeMax = 0.7f, Gravity = 0.2f,
                ConeAngle = 70f, ConeRadius = 0.4f, GrowFrom = 0.5f, GrowTo = 1.4f, Colors = ParticleFx.Ramp(new[] { (new Color(0.66f, 0.5f, 0.32f), 0f),
                    (new Color(0.55f, 0.42f, 0.28f), 1f) }, new[] { (0.5f, 0f), (0f, 1f) }), MaxParticles = 60,
            }.Build(trap, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            var view = trap.gameObject.AddComponent<DeerView>();
            view.Configure(root, pose, neck, tail, upper, lower, dust);
            root.gameObject.SetActive(false);
        }

        // ---- アオサギ ----

        public static void CreateHeron(Transform trap, StageTrapAuthoring authoring, TrapSpec spec, StageDecor decor, Material anchorMaterial = null)
        {
            Material grey = decor.Lit("HeronGrey", new Color(0.56f, 0.59f, 0.62f));
            Material pale = decor.Lit("HeronPale", new Color(0.9f, 0.91f, 0.9f));
            Material black = decor.Lit("HeronBlack", new Color(0.08f, 0.08f, 0.09f));
            Material bill = decor.Lit("HeronBill", new Color(0.95f, 0.74f, 0.22f));
            Material leg = decor.Lit("HeronLeg", new Color(0.62f, 0.5f, 0.3f));
            Material cord = decor.Lit("HeronCord", new Color(0.55f, 0.18f, 0.12f));
            Material charmMaterial = anchorMaterial != null ? anchorMaterial : decor.Lit("HeronCharm", new Color(1f, 0.78f, 0.3f));

            const float S = 1.6f;
            var root = Pivot("Heron", trap, Vector3.zero);
            var pose = Pivot("Pose", root, Vector3.zero);
            // 胴（ずんぐり）・尾。
            Part(decor.Sphere("Body", pose, Vector3.zero, new Vector3(0.7f, 0.3f, 0.3f) * S, grey));
            Part(decor.Sphere("Breast", pose, new Vector3(0.2f, -0.03f, 0f) * S, new Vector3(0.36f, 0.26f, 0.26f) * S, pale), false);
            Part(decor.Box("Tail", pose, new Vector3(-0.38f, 0f, 0f) * S, new Vector3(0.16f, 0.03f, 0.18f) * S, grey), false);
            // 首を S 字に縮め、頭を肩に引き寄せる（首の前は白、頭に黒い冠羽、黄色いくちばし）。
            GameObject crop = decor.Sphere("NeckFold", pose, new Vector3(0.36f, -0.02f, 0f) * S, new Vector3(0.22f, 0.2f, 0.18f) * S, pale);
            Part(crop);
            Transform head = Pivot("Head", pose, new Vector3(0.46f, 0.07f, 0f) * S);
            Part(decor.Sphere("Skull", head, Vector3.zero, new Vector3(0.14f, 0.12f, 0.11f) * S, pale));
            GameObject beak = decor.Box("Bill", head, new Vector3(0.15f, -0.01f, 0f) * S, new Vector3(0.24f, 0.035f, 0.035f) * S, bill);
            beak.transform.localRotation = Quaternion.Euler(0f, 0f, -6f);
            Part(beak, false);
            GameObject crest = decor.Box("Crest", head, new Vector3(-0.1f, 0.03f, 0f) * S, new Vector3(0.18f, 0.012f, 0.02f) * S, black);
            crest.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            Part(crest, false);
            Part(decor.Box("Stripe", head, new Vector3(-0.01f, 0.035f, 0f) * S, new Vector3(0.12f, 0.03f, 0.115f) * S, black), false);
            // 足は尾の後ろへまっすぐ伸ばす。
            foreach (float z in new[] { -0.04f, 0.04f })
            {
                GameObject shank = decor.Cylinder("Leg", pose, new Vector3(-0.5f, -0.06f, z) * S, new Vector3(0.025f, 0.22f, 0.025f) * S, leg);
                shank.transform.localRotation = Quaternion.Euler(0f, 0f, 84f);
                Part(shank, false);
                GameObject toes = decor.Box("Toes", pose, new Vector3(-0.73f, -0.08f, z) * S, new Vector3(0.08f, 0.015f, 0.05f) * S, leg);
                Part(toes, false);
            }
            // 翼（付け根で羽ばたき、手首から先は遅れて動く。灰色の雨覆い、黒い風切）。左は +Z、右は -Z。
            var inner = new Transform[2];
            var outer = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? 1f : -1f;
                inner[i] = Pivot(i == 0 ? "WingLeft" : "WingRight", pose, new Vector3(0.08f, 0.08f, z * 0.13f) * S);
                Part(decor.Box("Arm", inner[i], new Vector3(-0.02f, 0f, z * 0.3f) * S, new Vector3(0.36f, 0.03f, 0.6f) * S, grey));
                Part(decor.Box("Secondaries", inner[i], new Vector3(-0.2f, -0.005f, z * 0.3f) * S, new Vector3(0.14f, 0.022f, 0.58f) * S, black), false);
                outer[i] = Pivot("Hand", inner[i], new Vector3(0f, 0f, z * 0.6f) * S);
                Part(decor.Box("Coverts", outer[i], new Vector3(0.0f, 0f, z * 0.22f) * S, new Vector3(0.28f, 0.025f, 0.44f) * S, grey));
                Part(decor.Box("Primaries", outer[i], new Vector3(-0.07f, -0.004f, z * 0.32f) * S, new Vector3(0.26f, 0.02f, 0.5f) * S, black), false);
            }
            // 足から下げたアクセサリ（菱形のアンカー。位置は HeronView が Core のアンカーに合わせる）と、ひも。
            var charm = new GameObject("Charm").transform;
            charm.SetParent(root, false);
            charm.localPosition = new Vector3(0f, -1.3f, 0f);
            GameObject diamond = decor.Box("Diamond", charm, Vector3.zero, new Vector3(0.6f, 0.6f, 0.3f), charmMaterial);
            Part(diamond, false);
            GameObject string1 = decor.Cylinder("Cord", root, new Vector3(-0.15f, -0.62f, 0f), new Vector3(0.025f, 0.42f, 0.025f), cord);
            string1.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            Part(string1, false);
            var view = trap.gameObject.AddComponent<HeronView>();
            view.Configure(root, pose, inner, outer, head, charm);
            root.gameObject.SetActive(false);
        }
    }
}
