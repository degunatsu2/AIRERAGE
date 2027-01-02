using Airerage.Editor.Characters;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 森の動物（秋の森。2026-12-02 の要望）の見た目: カワウソ・ニホンジカ・アオサギの 3D モデル（docs/16 6.33。プレハブは AnimalModelBuilder）を、
    /// 仕掛けの下に置く。動きは OtterView・DeerView・HeronView。頭はどれも +X を向く。水しぶき・土ぼこり・アンカーもここで作る。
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
            var root = Pivot("Otter", trap, Vector3.zero);
            var pose = Pivot("Pose", root, Vector3.zero);
            // 腰の関節を、体を傾けるときの中心にする。
            GameObject model = AnimalModelBuilder.Place("Otter", pose, -OtterView.Hip * OtterView.Scale, OtterView.Scale);
            // 木の実（オニグルミ。見やすいように、実物の 8 倍ほど）。
            Transform Nut(string name, Transform parent)
            {
                GameObject nut = AnimalModelBuilder.Place("Nut", parent, Vector3.zero, 8.6f);
                nut.name = name;
                nut.SetActive(false);
                return nut.transform;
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
            view.Configure(root, pose, model.GetComponent<AnimalRig>(), held, nuts, splash, drops);
            root.gameObject.SetActive(false);
        }

        // ---- ニホンジカ ----

        public static void CreateDeer(Transform trap, StageTrapAuthoring authoring, TrapSpec spec, StageDecor decor)
        {
            var root = Pivot("Deer", trap, Vector3.zero);
            var pose = Pivot("Pose", root, Vector3.zero);
            GameObject model = AnimalModelBuilder.Place("Deer", pose, -DeerView.Center * DeerView.Scale, DeerView.Scale);
            // 着地の土ぼこりと落ち葉。
            ParticleSystem dust = new ParticleFx
            {
                Name = "DeerDust", LifetimeMin = 0.5f, LifetimeMax = 1.1f, SpeedMin = 1f, SpeedMax = 2.6f, SizeMin = 0.3f, SizeMax = 0.7f, Gravity = 0.2f,
                ConeAngle = 70f, ConeRadius = 0.4f, GrowFrom = 0.5f, GrowTo = 1.4f, Colors = ParticleFx.Ramp(new[] { (new Color(0.66f, 0.5f, 0.32f), 0f),
                    (new Color(0.55f, 0.42f, 0.28f), 1f) }, new[] { (0.5f, 0f), (0f, 1f) }), MaxParticles = 60,
            }.Build(trap, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), decor.Folder);
            var view = trap.gameObject.AddComponent<DeerView>();
            view.Configure(root, pose, model.GetComponent<AnimalRig>(), dust);
            root.gameObject.SetActive(false);
        }

        // ---- アオサギ ----

        public static void CreateHeron(Transform trap, StageTrapAuthoring authoring, TrapSpec spec, StageDecor decor, Material anchorMaterial = null)
        {
            Material cord = decor.Lit("HeronCord", new Color(0.55f, 0.18f, 0.12f));
            Material charmMaterial = anchorMaterial != null ? anchorMaterial : decor.Lit("HeronCharm", new Color(1f, 0.78f, 0.3f));

            var root = Pivot("Heron", trap, Vector3.zero);
            var pose = Pivot("Pose", root, Vector3.zero);
            // 足首がアクセサリのほぼ真上（少し前）に来るように、体を前へ置く。ひもは飛ぶ向きの後ろへ少しなびく。
            GameObject model = AnimalModelBuilder.Place("Heron", pose, new Vector3(1.12f, 0f, 0f), HeronView.Scale);
            // 足から下げたアクセサリ（菱形のアンカー。位置は HeronView が Core のアンカーに合わせる）と、ひも。
            var charm = new GameObject("Charm").transform;
            charm.SetParent(root, false);
            charm.localPosition = new Vector3(0f, -1.3f, 0f);
            GameObject diamond = decor.Box("Diamond", charm, Vector3.zero, new Vector3(0.6f, 0.6f, 0.3f), charmMaterial);
            Part(diamond, false);
            // ひも（両足の間に結び、アクセサリまで垂れる。長さは HeronView が毎フレーム合わせる）。
            Transform line = Pivot("Cord", root, Vector3.zero);
            Part(decor.Cylinder("Line", line, new Vector3(0f, -0.5f, 0f), new Vector3(0.03f, 0.5f, 0.03f), cord), false);
            var view = trap.gameObject.AddComponent<HeronView>();
            view.Configure(root, pose, model.GetComponent<AnimalRig>(), charm, line);
            root.gameObject.SetActive(false);
        }
    }
}
