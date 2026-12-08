using System.Collections.Generic;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷の仕掛けの見た目（2026-12-08 の要望）: 右の訓練場の木人と、庭の池で跳ねる鯉。動きは WoodenDummyView・KoiLeapView。
    /// 手本は docs/16 6.19:
    /// - 木人: 詠春拳の木人樁のうち、地面に埋めて立てる地樁（じとう）。太い丸太の胴に、上の 2 本の腕（肩の高さで斜め前へ）・真ん中の 1 本の腕・
    ///   膝の高さの L 字の脚。胴は漆を塗った濃い木、腕と脚は少し明るい木。根元に締めの縄。
    /// - 鯉: 紅白（白地に緋の模様）の錦鯉。紡錘形の体・背びれ・胸びれ・腹びれ・二つに割れた尾びれ・口ひげ。
    /// </summary>
    internal static class YashikiProps
    {
        private const string Stage = "Yashiki";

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

        private static Material Wood(StageDecor decor, string name, Color color, float smoothness)
        {
            Material material = decor.Lit(name, color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---- 木人 ----

        /// <summary>
        /// 木人（地樁）。spec.BodySize が体（胴と腕）の大きさ、spec.Yaw が正面の向き（度。0 で右を向く）。原点は根元（地面の高さ）。
        /// 組み立て: 根元 → Body（揺れと飛ぶ体を回す。原点は根元）→ Yaw（正面の向き）→ 部品。地面の中と根元の短い所（Buried）は折れたら隠し、
        /// 折れ口のささくれ（Teeth）と地面に残る切り株（Stump。根元の子）は折れたら出す。
        /// </summary>
        public static void CreateWoodenDummy(Transform trap, TrapSpec spec, StageDecor decor)
        {
            Material trunkWood = Wood(decor, "DummyTrunk", new Color(0.36f, 0.2f, 0.11f), 0.5f);
            Material armWood = Wood(decor, "DummyArm", new Color(0.55f, 0.34f, 0.18f), 0.45f);
            Material endGrain = decor.Lit("DummyEndGrain", new Color(0.78f, 0.6f, 0.38f));
            Material rope = decor.Lit("DummyRope", new Color(0.72f, 0.62f, 0.42f));

            float height = Mathf.Max(1f, spec.BodySize.y);
            float S = height / 1.7f;
            const float Radius = 0.13f;
            const float BreakY = 0.22f;
            Mesh trunk = ProceduralMesh.Lathe(Stage, "DummyTrunk", new[]
            {
                new Vector2(Radius, BreakY), new Vector2(Radius, 1.52f), new Vector2(Radius * 0.92f, 1.62f), new Vector2(Radius * 0.6f, 1.68f),
                new Vector2(0f, 1.7f),
            }, 20);
            Mesh trunkLow = ProceduralMesh.Lathe(Stage, "DummyTrunkLow", new[] { new Vector2(Radius, -0.5f), new Vector2(Radius, BreakY) }, 20);
            Mesh limb = ProceduralMesh.Lathe(Stage, "DummyLimb", new[]
            {
                new Vector2(0.032f, 0f), new Vector2(0.03f, 0.46f), new Vector2(0.026f, 0.5f), new Vector2(0f, 0.505f),
            }, 10);

            var root = Pivot("WoodenDummy", trap, Vector3.zero);
            Transform body = Pivot("Body", root, Vector3.zero);
            Transform yaw = Pivot("Yaw", body, Vector3.zero);
            yaw.localRotation = Quaternion.Euler(0f, spec.Yaw, 0f);
            yaw.localScale = Vector3.one * S;
            Part(ProceduralMesh.Place("Trunk", yaw, trunk, Vector3.zero, Quaternion.identity, Vector3.one, trunkWood));
            // 胴を締める 2 本の帯（腕の差し込みの上下）。
            foreach (float y in new[] { 1.33f, 0.86f })
            {
                Part(decor.Cylinder("Band", yaw, new Vector3(0f, y, 0f), new Vector3(Radius * 2.08f, 0.012f, Radius * 2.08f), armWood), false);
            }
            // 上の 2 本の腕（肩の高さで、正面から左右へ開いて少し上へ）・真ん中の腕（正面へまっすぐ、少し下へ）。腕の付け根は胴に埋める。
            void Arm(string name, float y, float spread, float rise)
            {
                Quaternion turn = Quaternion.Euler(0f, spread, 0f) * Quaternion.Euler(0f, 0f, -90f + rise);
                Vector3 start = turn * new Vector3(0f, 0.08f, 0f);
                Part(ProceduralMesh.Place(name, yaw, limb, new Vector3(start.x, y + start.y, start.z), turn, Vector3.one, armWood));
                Vector3 tip = turn * new Vector3(0f, 0.57f, 0f);
                Part(decor.Sphere(name + "Tip", yaw, new Vector3(tip.x, y + tip.y, tip.z), Vector3.one * 0.05f, armWood), false);
            }
            Arm("UpperArmLeft", 1.2f, 18f, 8f);
            Arm("UpperArmRight", 1.2f, -18f, 8f);
            Arm("MiddleArm", 0.98f, 0f, -6f);
            // 脚（膝の高さから前へ出て、下へ曲がる L 字。つま先は地面に届かない）。
            Quaternion forward = Quaternion.Euler(0f, 0f, -90f);
            Part(ProceduralMesh.Place("LegThigh", yaw, limb, new Vector3(0.06f, 0.48f, 0f), forward * Quaternion.Euler(0f, 0f, -12f), new Vector3(1.25f, 0.85f, 1.25f),
                armWood));
            Part(decor.Sphere("LegKnee", yaw, new Vector3(0.48f, 0.39f, 0f), Vector3.one * 0.08f, armWood));
            Part(ProceduralMesh.Place("LegShin", yaw, limb, new Vector3(0.48f, 0.39f, 0f), Quaternion.Euler(0f, 0f, 180f), new Vector3(1.2f, 0.42f, 1.2f), armWood));
            // 根元の短い所と地面の中（折れたら隠す）。締めの縄（3 巻き）。
            Transform buried = Pivot("Buried", yaw, Vector3.zero);
            Part(ProceduralMesh.Place("TrunkLow", buried, trunkLow, Vector3.zero, Quaternion.identity, Vector3.one, trunkWood));
            for (int i = 0; i < 3; i++)
            {
                Part(decor.Cylinder("Rope", buried, new Vector3(0f, 0.06f + i * 0.045f, 0f), new Vector3(Radius * 2.18f, 0.02f, Radius * 2.18f), rope), false);
            }
            // 折れ口のささくれ（胴の下の端から下へ。折れたら出す）。
            Transform teeth = Pivot("Teeth", yaw, new Vector3(0f, BreakY, 0f));
            Splinters(teeth, decor, armWood, endGrain, -1f, 7, 11);
            teeth.gameObject.SetActive(false);
            // 地面に残る切り株（根元の子。揺れない）。上の端に上向きのささくれ。
            Transform stump = Pivot("Stump", root, Vector3.zero);
            stump.localRotation = Quaternion.Euler(0f, spec.Yaw, 0f);
            stump.localScale = Vector3.one * S;
            Part(ProceduralMesh.Place("StumpTrunk", stump, trunkLow, Vector3.zero, Quaternion.identity, Vector3.one, trunkWood));
            for (int i = 0; i < 3; i++)
            {
                Part(decor.Cylinder("StumpRope", stump, new Vector3(0f, 0.06f + i * 0.045f, 0f), new Vector3(Radius * 2.18f, 0.02f, Radius * 2.18f), rope), false);
            }
            Transform stumpTop = Pivot("StumpTeeth", stump, new Vector3(0f, BreakY, 0f));
            Splinters(stumpTop, decor, armWood, endGrain, 1f, 8, 23);
            stump.gameObject.SetActive(false);

            // 粒: 打たれた削りくず・折れた破片・跳ねた土ぼこり・直る前に集まる光・直ったときの光と削りくず。
            Gradient woodColors = ParticleFx.Ramp(new[] { (new Color(0.72f, 0.52f, 0.3f), 0f), (new Color(0.5f, 0.33f, 0.18f), 1f) },
                new[] { (1f, 0f), (1f, 0.7f), (0f, 1f) });
            ParticleSystem chips = new ParticleFx
            {
                Name = "DummyChips", LifetimeMin = 0.45f, LifetimeMax = 0.9f, SpeedMin = 2f, SpeedMax = 5f, SizeMin = 0.04f, SizeMax = 0.09f, Gravity = 1.3f,
                ConeAngle = 55f, ConeRadius = 0.08f, Softness = 0.15f, Spin = 6f, Colors = woodColors, MaxParticles = 60,
            }.Build(root, Vector3.zero, Quaternion.Euler(-60f, 0f, 0f), decor.Folder);
            ParticleSystem splinters = new ParticleFx
            {
                Name = "DummySplinters", LifetimeMin = 0.7f, LifetimeMax = 1.4f, SpeedMin = 3f, SpeedMax = 8.5f, SizeMin = 0.06f, SizeMax = 0.17f, Gravity = 1.5f,
                ConeAngle = 70f, ConeRadius = 0.12f, Softness = 0.1f, Spin = 9f, Stretch = 0.4f, Colors = woodColors, MaxParticles = 120,
            }.Build(root, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            ParticleSystem dust = new ParticleFx
            {
                Name = "DummyDust", LifetimeMin = 0.7f, LifetimeMax = 1.3f, SpeedMin = 0.5f, SpeedMax = 1.6f, SizeMin = 0.35f, SizeMax = 0.75f, Gravity = -0.05f,
                ConeAngle = 80f, ConeRadius = 0.3f, GrowFrom = 0.6f, GrowTo = 1.7f, Softness = 0.9f,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.66f, 0.58f, 0.46f), 0f), (new Color(0.6f, 0.55f, 0.48f), 1f) },
                    new[] { (0.55f, 0f), (0f, 1f) }), MaxParticles = 60,
            }.Build(root, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            ParticleSystem gather = new ParticleFx
            {
                Name = "DummyGather", LifetimeMin = 0.45f, LifetimeMax = 0.7f, SpeedMin = 0.3f, SpeedMax = 0.9f, SizeMin = 0.05f, SizeMax = 0.12f, Additive = true,
                ConeAngle = 10f, ConeRadius = 1.3f, Radial = -2.4f, Rate = 46f, Intensity = 1.6f,
                Colors = ParticleFx.Ramp(new[] { (new Color(1f, 0.86f, 0.45f), 0f), (new Color(1f, 0.95f, 0.75f), 1f) },
                    new[] { (0f, 0f), (1f, 0.4f), (0f, 1f) }), MaxParticles = 80,
            }.Build(root, new Vector3(0f, 0.25f, 0f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            ParticleSystem.EmissionModule gatherEmission = gather.emission;
            gatherEmission.enabled = false;
            ParticleSystem.MainModule gatherMain = gather.main;
            gatherMain.prewarm = false;
            ParticleSystem repairBurst = new ParticleFx
            {
                Name = "DummyRepairBurst", LifetimeMin = 0.4f, LifetimeMax = 0.85f, SpeedMin = 2f, SpeedMax = 5.5f, SizeMin = 0.05f, SizeMax = 0.14f, Gravity = 0.4f,
                Additive = true, ConeAngle = 85f, ConeRadius = 0.2f, Intensity = 1.8f,
                Colors = ParticleFx.Ramp(new[] { (new Color(1f, 0.97f, 0.85f), 0f), (new Color(1f, 0.8f, 0.35f), 1f) },
                    new[] { (1f, 0f), (0f, 1f) }), MaxParticles = 90,
            }.Build(root, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);

            var view = trap.gameObject.AddComponent<WoodenDummyView>();
            view.Configure(body, buried.gameObject, teeth.gameObject, stump.gameObject, chips, splinters, dust, gather, repairBurst);
        }

        // 折れ口のささくれ: 胴の縁から細い木片を上向き（direction 1）か下向き（-1）に、ばらばらの長さで。真ん中は明るい木口。
        private static void Splinters(Transform parent, StageDecor decor, Material wood, Material grain, float direction, int count, int seed)
        {
            var random = new System.Random(seed);
            Part(decor.Cylinder("BreakFace", parent, Vector3.zero, new Vector3(0.24f, 0.005f, 0.24f), grain), false);
            for (int i = 0; i < count; i++)
            {
                float angle = (i + (float)random.NextDouble() * 0.6f) / count * Mathf.PI * 2f;
                float length = 0.05f + (float)random.NextDouble() * 0.13f;
                float radius = 0.07f + (float)random.NextDouble() * 0.05f;
                var at = new Vector3(Mathf.Cos(angle) * radius, direction * length * 0.5f, Mathf.Sin(angle) * radius);
                GameObject shard = decor.Box("Splinter", parent, at, new Vector3(0.05f, length, 0.03f), i % 3 == 0 ? grain : wood);
                shard.transform.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, direction * (6f + (float)random.NextDouble() * 14f));
                Part(shard, false);
            }
        }

        // ---- 鯉 ----

        /// <summary>
        /// 跳ねる鯉（紅白の錦鯉）と、水しぶき・波紋。体の長さは spec.BodySize.x。頭は +X、原点は体の真ん中。尾びれは付け根（Tail）で振る。
        /// 動きと警告は KoiLeapView（warningMaterial は警告の縞の材質）。
        /// </summary>
        public static void CreateKoi(Transform trap, TrapSpec spec, StageDecor decor, Material warningMaterial)
        {
            float length = Mathf.Max(0.6f, spec.BodySize.x);
            Material skin = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("KoiSkin", "Airerage/StreetActor", m =>
            {
                m.SetFloat("_Smoothness", 0.78f);
                m.SetFloat("_Fade", 1f);
                m.SetFloat("_StepRate", 0f);
                m.SetFloat("_Lights", 0f);
            }, decor.Folder);
            Material eye = Wood(decor, "KoiEye", new Color(0.02f, 0.02f, 0.02f), 0.95f);

            var fish = Pivot("Koi", trap, Vector3.zero);
            Part(ProceduralMesh.Place("KoiBody", fish, KoiBodyMesh(), Vector3.zero, Quaternion.identity, Vector3.one * length, skin));
            foreach (float z in new[] { -1f, 1f })
            {
                Part(decor.Sphere("Eye", fish, new Vector3(0.39f, 0.035f, z * 0.07f) * length, Vector3.one * 0.03f * length, eye), false);
            }
            // 尾びれ（付け根で左右に振る）。
            Transform tail = Pivot("Tail", fish, new Vector3(-0.46f, 0f, 0f) * length);
            Part(ProceduralMesh.Place("KoiTail", tail, KoiTailMesh(), Vector3.zero, Quaternion.identity, Vector3.one * length, skin), false);

            // 水しぶき（白い粒と細かい霧）と、跳ね出す所の波紋（水面に寝かせた淡い輪）。
            ParticleSystem splash = new ParticleFx
            {
                Name = "KoiSplash", LifetimeMin = 0.45f, LifetimeMax = 1f, SpeedMin = 3f, SpeedMax = 7.5f, SizeMin = 0.05f, SizeMax = 0.15f, Gravity = 1.4f,
                ConeAngle = 28f, ConeRadius = 0.35f, Softness = 0.35f, Stretch = 0.25f,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.94f, 0.98f, 1f), 0f), (new Color(0.75f, 0.88f, 0.95f), 1f) },
                    new[] { (0.95f, 0f), (0.6f, 0.6f), (0f, 1f) }), MaxParticles = 160,
            }.Build(trap, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            ParticleSystem ripples = new ParticleFx
            {
                Name = "KoiRipples", LifetimeMin = 1f, LifetimeMax = 1.4f, SpeedMin = 0f, SpeedMax = 0.01f, SizeMin = 0.5f, SizeMax = 0.8f, GrowFrom = 0.3f,
                GrowTo = 4f, ConeAngle = 0f, ConeRadius = 0.6f, Softness = 0.9f, Rate = 7f,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.9f, 0.96f, 1f), 0f), (new Color(0.85f, 0.93f, 1f), 1f) },
                    new[] { (0f, 0f), (0.32f, 0.15f), (0f, 1f) }), MaxParticles = 30,
            }.Build(trap, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), decor.Folder);
            var rippleRenderer = ripples.GetComponent<ParticleSystemRenderer>();
            rippleRenderer.alignment = ParticleSystemRenderSpace.Local;
            ParticleSystem.EmissionModule rippleEmission = ripples.emission;
            rippleEmission.enabled = false;
            ParticleSystem.MainModule rippleMain = ripples.main;
            rippleMain.prewarm = false;

            var view = trap.gameObject.AddComponent<KoiLeapView>();
            view.Configure(fish, tail, splash, ripples, warningMaterial);
            fish.gameObject.SetActive(false);
        }

        /// <summary>
        /// 池を泳ぐ錦鯉（見た目だけ。跳ねる鯉の仕掛けとは別）。center の周りを、鯉ごとに半径・始めの角度・高さのずれ・体の長さ・回る速さ
        /// （度/秒。負なら逆回り）で回る（BackdropMotion のその場の回転）。尾びれは付けない（体だけ。遠目には分からない）。
        /// </summary>
        public static void CreateSwimmingKoi(Transform parent, StageDecor decor, Vector3 center, (float Radius, float Angle, float Depth, float Length, float Speed)[] fish)
        {
            Material skin = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("KoiSkin", "Airerage/StreetActor", m =>
            {
                m.SetFloat("_Smoothness", 0.78f);
                m.SetFloat("_Fade", 1f);
                m.SetFloat("_StepRate", 0f);
                m.SetFloat("_Lights", 0f);
            }, decor.Folder);
            Mesh body = KoiBodyMesh();
            Mesh tail = KoiTailMesh();
            var school = Pivot("SwimmingKoi", parent, center);
            for (int i = 0; i < fish.Length; i++)
            {
                (float radius, float angle, float depth, float length, float speed) = fish[i];
                var orbit = Pivot($"KoiOrbit{i}", school, new Vector3(0f, depth, 0f));
                orbit.localRotation = Quaternion.Euler(0f, angle, 0f);
                orbit.gameObject.AddComponent<BackdropMotion>().ConfigureSpin(new Vector3(0f, speed, 0f));
                // 回る向き（Y の正の回りでは +X の点は -Z へ進む）へ頭を向ける。
                var koi = Pivot("Koi", orbit, new Vector3(radius, 0f, 0f));
                koi.localRotation = Quaternion.Euler(0f, speed >= 0f ? 90f : -90f, 0f);
                Part(ProceduralMesh.Place("KoiBody", koi, body, Vector3.zero, Quaternion.identity, Vector3.one * length, skin), false);
                Part(ProceduralMesh.Place("KoiTail", koi, tail, new Vector3(-0.46f, 0f, 0f) * length, Quaternion.Euler(0f, (i % 2 == 0 ? 12f : -12f), 0f),
                    Vector3.one * length, skin), false);
            }
        }

        // 紅白の模様: 白地に、背の側の緋の斑（頭・胴の真ん中・尾の手前の 3 つ。縁を波打たせる）。t は尾 0〜口 1、angle は背 0〜腹 π。
        private static Color KoiColor(float t, float angle)
        {
            var white = new Color(0.97f, 0.96f, 0.93f, 0f);
            var red = new Color(0.86f, 0.17f, 0.07f, 0f);
            float back = Mathf.Abs(angle);
            float edge = 1.1f + 0.22f * Mathf.Sin(t * 37f) + 0.12f * Mathf.Sin(angle * 5f + t * 13f);
            if (back > edge)
            {
                return white;
            }
            float wobble = 0.025f * Mathf.Sin(angle * 4f + t * 21f);
            bool patch = (t > 0.74f + wobble && t < 0.93f + wobble) || (t > 0.44f + wobble && t < 0.66f - wobble) || (t > 0.17f - wobble && t < 0.33f + wobble);
            return patch ? red : white;
        }

        // 体の網（長さ 1。頭は +X、尾の付け根は x −0.46）。輪ごとの楕円の断面（高さと幅）を尾から口へ並べ、背びれ・胸びれ・腹びれを足す。
        private static Mesh KoiBodyMesh()
        {
            // (t, 半分の高さ, 半分の幅)。t は尾の付け根 0〜口 1。
            (float T, float H, float W)[] rings =
            {
                (0f, 0.035f, 0.022f), (0.08f, 0.055f, 0.034f), (0.2f, 0.09f, 0.058f), (0.35f, 0.125f, 0.082f), (0.5f, 0.15f, 0.098f),
                (0.62f, 0.155f, 0.104f), (0.74f, 0.142f, 0.1f), (0.85f, 0.112f, 0.086f), (0.93f, 0.075f, 0.064f), (0.98f, 0.04f, 0.04f), (1f, 0f, 0f),
            };
            const int Sides = 18;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            float X(float t) => Mathf.Lerp(-0.46f, 0.46f, t);
            for (int r = 0; r < rings.Length; r++)
            {
                for (int s = 0; s <= Sides; s++)
                {
                    float angle = (s / (float)Sides) * Mathf.PI * 2f - Mathf.PI;
                    // angle 0 が背（+Y）、±π が腹。
                    float y = Mathf.Cos(angle) * rings[r].H;
                    float z = Mathf.Sin(angle) * rings[r].W;
                    // 腹は少し平らに。
                    if (y < 0f)
                    {
                        y *= 0.85f;
                    }
                    vertices.Add(new Vector3(X(rings[r].T), y, z));
                    var n = new Vector3(0f, rings[r].H > 0f ? Mathf.Cos(angle) / Mathf.Max(0.01f, rings[r].H) : 0f,
                        rings[r].W > 0f ? Mathf.Sin(angle) / Mathf.Max(0.01f, rings[r].W) : 0f);
                    normals.Add(r == rings.Length - 1 ? Vector3.right : n.normalized);
                    colors.Add(KoiColor(rings[r].T, angle));
                }
            }
            int row = Sides + 1;
            for (int r = 0; r < rings.Length - 1; r++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * row + s;
                    int b = a + row;
                    triangles.Add(a);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(b + 1);
                    triangles.Add(b);
                }
            }
            // 尾の付け根の蓋。
            int center = vertices.Count;
            vertices.Add(new Vector3(X(0f), 0f, 0f));
            normals.Add(Vector3.left);
            colors.Add(new Color(0.97f, 0.96f, 0.93f, 0f));
            for (int s = 0; s < Sides; s++)
            {
                triangles.Add(center);
                triangles.Add(s + 1);
                triangles.Add(s);
            }
            var white = new Color(0.96f, 0.95f, 0.92f, 0f);
            var fin = new Color(0.98f, 0.9f, 0.84f, 0f);
            // 背びれ（胴の真ん中から尾の手前まで。前が高い）。
            Fin(vertices, normals, colors, triangles, new[]
            {
                new Vector3(X(0.62f), 0.15f, 0f), new Vector3(X(0.58f), 0.24f, 0f), new Vector3(X(0.4f), 0.2f, 0f), new Vector3(X(0.28f), 0.11f, 0f),
            }, white);
            // 胸びれ（えらの後ろの下、外へ開く）と腹びれ。
            foreach (float side in new[] { -1f, 1f })
            {
                Fin(vertices, normals, colors, triangles, new[]
                {
                    new Vector3(X(0.8f), -0.07f, side * 0.08f), new Vector3(X(0.64f), -0.15f, side * 0.2f), new Vector3(X(0.7f), -0.11f, side * 0.07f),
                }, fin);
                Fin(vertices, normals, colors, triangles, new[]
                {
                    new Vector3(X(0.48f), -0.11f, side * 0.06f), new Vector3(X(0.36f), -0.19f, side * 0.12f), new Vector3(X(0.4f), -0.11f, side * 0.05f),
                }, fin);
                // 口ひげ（2 対の短いひげを、口の下から細い三角で）。
                Fin(vertices, normals, colors, triangles, new[]
                {
                    new Vector3(X(0.985f), -0.02f, side * 0.025f), new Vector3(X(1.04f), -0.07f, side * 0.06f), new Vector3(X(0.975f), -0.03f, side * 0.03f),
                }, white);
            }
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh(Stage, "KoiBody");
            return Finish(mesh, vertices, normals, colors, triangles);
        }

        // 尾びれ（付け根が原点。二つに割れた扇形）。
        private static Mesh KoiTailMesh()
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            var color = new Color(0.98f, 0.92f, 0.86f, 0f);
            Fin(vertices, normals, colors, triangles, new[]
            {
                new Vector3(0.02f, 0.03f, 0f), new Vector3(-0.2f, 0.17f, 0f), new Vector3(-0.15f, 0.02f, 0f), new Vector3(-0.2f, -0.15f, 0f),
                new Vector3(0.02f, -0.03f, 0f),
            }, color);
            // 付け根の緋の小さな斑。
            Fin(vertices, normals, colors, triangles, new[] { new Vector3(0.02f, 0.025f, 0f), new Vector3(-0.04f, 0.04f, 0f), new Vector3(-0.04f, -0.02f, 0f) },
                new Color(0.86f, 0.2f, 0.1f, 0f));
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh(Stage, "KoiTail");
            return Finish(mesh, vertices, normals, colors, triangles);
        }

        // 平たいひれ: 点の並びを扇に張り、表と裏の両方の面を作る。
        private static void Fin(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles, Vector3[] outline, Color color)
        {
            Vector3 normal = Vector3.Cross(outline[1] - outline[0], outline[outline.Length - 1] - outline[0]).normalized;
            if (normal == Vector3.zero)
            {
                normal = Vector3.forward;
            }
            for (int side = 0; side < 2; side++)
            {
                int start = vertices.Count;
                Vector3 n = side == 0 ? normal : -normal;
                foreach (Vector3 p in outline)
                {
                    vertices.Add(p);
                    normals.Add(n);
                    colors.Add(color);
                }
                for (int i = 1; i < outline.Length - 1; i++)
                {
                    if (side == 0)
                    {
                        triangles.Add(start);
                        triangles.Add(start + i + 1);
                        triangles.Add(start + i);
                    }
                    else
                    {
                        triangles.Add(start);
                        triangles.Add(start + i);
                        triangles.Add(start + i + 1);
                    }
                }
            }
        }

        private static Mesh Finish(Mesh mesh, List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, new List<Vector2>(new Vector2[vertices.Count]));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
