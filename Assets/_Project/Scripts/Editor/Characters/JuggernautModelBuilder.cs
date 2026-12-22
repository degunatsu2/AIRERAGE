using System.Collections.Generic;
using System.Linq;
using Airerage.Core.Simulation;
using Airerage.Editor.Stages;
using Airerage.Runtime.Presentation;
using UnityEditor;
using UnityEngine;

namespace Airerage.Editor.Characters
{
    /// <summary>
    /// JUGGERNAUT の戦車のプレハブを作る（docs/13 3.37）: FBX の部品に材質を付け、体の真ん中が原点になるように置いて、JuggernautModelView を
    /// つなぐ。FBX の +X が前、地面が y = 0。シーンのビルダー（CostumeBuilder）が、キャラクターの箱の子にこのプレハブを置く。
    /// </summary>
    internal static class JuggernautModelBuilder
    {
        private const string Folder = CharacterModelImport.ModelFolder + "Juggernaut/";
        public const string PrefabPath = Folder + "Juggernaut.prefab";
        private const string ModelPath = Folder + "Juggernaut.fbx";

        // 部品の親子（子 → 親。tools/characters/juggernaut/design.py の kit.node と同じ。FBX は、軸の変換で位置がずれないように、どの部品も
        // 根のすぐ下に置いて書き出してある）。
        private static readonly (string Child, string Parent)[] Hierarchy =
        {
            ("Turret", "Body"), ("Gun", "Turret"), ("Barrel", "Gun"), ("Muzzle", "Barrel"), ("Hatch", "Turret"), ("Cabin", "Turret"), ("Antenna", "Turret"),
            ("SeatPoint", "Turret"), ("StandPoint", "Turret"), ("RimPoint", "Turret"), ("MineLauncher", "Turret"), ("ExhaustR", "Body"), ("ExhaustL", "Body"),
        };

        /// <summary>プレハブを作り直して返す。</summary>
        public static GameObject Build()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null)
            {
                throw new System.InvalidOperationException($"戦車のモデル {ModelPath} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            Material body = LoadMaterial("Juggernaut", gear: false);
            Material gear = LoadMaterial("JuggernautGear", gear: true);

            var root = new GameObject("Juggernaut");
            try
            {
                var pose = new GameObject("Pose").transform;
                pose.SetParent(root.transform, false);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, pose);
                // 部品の親子を組み替えるので、FBX の写しではなく、部品（網は FBX のもの）を持つふつうの物にする。
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = "Model";
                model.transform.localPosition = Vector3.down * CharacterPresets.Juggernaut().Movement.HalfHeight;
                Dictionary<string, Transform> parts = model.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name);
                foreach ((string child, string parent) in Hierarchy)
                {
                    parts[child].SetParent(parts[parent], true);
                }
                foreach (Transform part in parts.Values)
                {
                    if (part != model.transform && Quaternion.Angle(part.localRotation, Quaternion.identity) > 0.01f)
                    {
                        throw new System.InvalidOperationException($"戦車の部品 {part.name} が回って取り込まれた（{part.localEulerAngles}）");
                    }
                }
                var painted = new List<Renderer>();
                foreach (MeshRenderer part in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool isGear = part.name.StartsWith("Gear_");
                    part.sharedMaterial = isGear ? gear : body;
                    if (!isGear)
                    {
                        painted.Add(part);
                    }
                }
                var view = root.AddComponent<JuggernautModelView>();
                view.Configure(pose, parts["Body"], parts["Turret"], parts["Gun"], parts["Barrel"], parts["Hatch"], parts["Antenna"], parts["Cabin"].gameObject,
                    parts["SeatPoint"], parts["StandPoint"], parts["RimPoint"], parts["Muzzle"], painted.ToArray(),
                    parts["Gear_R"].GetComponent<Renderer>(), parts["Gear_L"].GetComponent<Renderer>());
                parts["Cabin"].gameObject.SetActive(false);
                view.ConfigureParticles(MuzzleSmoke(parts["Muzzle"]), Dust(model.transform), Exhaust(parts["ExhaustR"]));
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Material LoadMaterial(string name, bool gear)
        {
            string path = Folder + name + ".mat";
            Shader shader = Shader.Find("Airerage/CharacterLit");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetTexture("_BaseMap", Texture("Base"));
            material.SetTexture("_PaintMap", Texture("Paint"));
            material.SetTexture("_MaskMap", Texture("Mask"));
            material.SetTexture("_BumpMap", Texture("Normal"));
            material.SetFloat("_Gear", gear ? 1f : 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D Texture(string kind)
        {
            string path = $"{Folder}Juggernaut_{kind}.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new System.InvalidOperationException($"戦車の絵 {path} が読み込めない（Git LFS を取り込んだか確かめる）");
            }
            return texture;
        }

        // 撃った瞬間の、砲口の前へ広がる薄い煙（出すのは JuggernautModelView。1 発ごとに 14 個）。
        private static ParticleSystem MuzzleSmoke(Transform muzzle)
        {
            return new ParticleFx
            {
                Name = "MuzzleSmoke", LifetimeMin = 0.25f, LifetimeMax = 0.6f, SpeedMin = 1.5f, SpeedMax = 6f, SizeMin = 0.22f, SizeMax = 0.5f, ConeAngle = 32f,
                ConeRadius = 0.08f, GrowFrom = 0.6f, GrowTo = 1.8f, EdgeNoise = 0.5f, Softness = 0.8f, Spin = 90f, MaxParticles = 60,
                Colors = ParticleFx.Ramp(new[] { (new Color(1f, 0.93f, 0.8f), 0f), (new Color(0.62f, 0.62f, 0.64f), 0.3f), (new Color(0.5f, 0.5f, 0.53f), 1f) },
                    new[] { (0.75f, 0f), (0.45f, 0.3f), (0f, 1f) }),
            }.Build(muzzle, Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Folder.TrimEnd('/'));
        }

        // 走る間の、履帯の後ろの薄い土ぼこり（量は JuggernautModelView が速さに合わせる）。
        private static ParticleSystem Dust(Transform model)
        {
            return new ParticleFx
            {
                Name = "TrackDust", LifetimeMin = 0.3f, LifetimeMax = 0.6f, SpeedMin = 0.4f, SpeedMax = 1.4f, SizeMin = 0.18f, SizeMax = 0.42f, ConeAngle = 40f,
                ConeRadius = 0.25f, GrowFrom = 0.6f, GrowTo = 1.7f, EdgeNoise = 0.6f, Softness = 0.9f, Spin = 60f, MaxParticles = 50,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.78f, 0.75f, 0.7f), 0f), (new Color(0.7f, 0.69f, 0.67f), 1f) },
                    new[] { (0f, 0f), (0.3f, 0.2f), (0f, 1f) }),
            }.Build(model, new Vector3(-0.7f, 0.08f, 0f), Quaternion.Euler(-35f, -90f, 0f), Folder.TrimEnd('/'));
        }

        // 排気管の先の細い煙。
        private static ParticleSystem Exhaust(Transform pipe)
        {
            return new ParticleFx
            {
                Name = "Exhaust", LifetimeMin = 0.35f, LifetimeMax = 0.7f, SpeedMin = 0.4f, SpeedMax = 0.9f, SizeMin = 0.07f, SizeMax = 0.14f, ConeAngle = 10f,
                ConeRadius = 0.02f, GrowFrom = 0.6f, GrowTo = 2f, EdgeNoise = 0.5f, Softness = 0.9f, Spin = 60f, MaxParticles = 30,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.45f, 0.45f, 0.47f), 0f), (new Color(0.6f, 0.6f, 0.62f), 1f) },
                    new[] { (0f, 0f), (0.26f, 0.15f), (0f, 1f) }),
            }.Build(pipe, Vector3.zero, Quaternion.Euler(-40f, -90f, 0f), Folder.TrimEnd('/'));
        }
    }
}
