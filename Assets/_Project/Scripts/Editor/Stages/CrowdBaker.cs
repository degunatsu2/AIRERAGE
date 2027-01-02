using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 観客の網を焼き込む（2026-11-30 の要望: 競技場の観客を Kenney の Mini Characters〈CC0。ユーザーが追加〉で精巧に）。
    /// FBX の人の模型に、FBX の中の動き（sit・emote-yes など）の 1 コマを当てて、肌を曲げた形（SkinnedMeshRenderer.BakeMesh）を
    /// 動かない網として保存する。足もとが原点、左右と奥行きの真ん中が原点、前は +Z。描くのは CrowdView（インスタンシング）。
    /// </summary>
    internal static class CrowdBaker
    {
        public const string Folder = "Assets/_Project/ThirdParty/Kenney/MiniCharacters";
        public const string Texture = "colormap.png";

        /// <summary>観客に使う人（兵士・騎士・ロボットなどの役の人は除いた、ふつうの服の 13 人）。</summary>
        public static readonly string[] People =
        {
            "male-a", "male-b", "male-c", "male-d", "male-e", "male-f", "male-g",
            "female-a", "female-b", "female-c", "female-d", "female-e", "female-f",
        };

        /// <summary>焼き込む姿勢（FBX の中の動きの名前と、その動きの長さに対する割合）。</summary>
        public readonly struct Pose
        {
            public readonly string Clip;
            public readonly float At;

            public Pose(string clip, float at)
            {
                Clip = clip;
                At = at;
            }
        }

        /// <summary>
        /// 人 × 姿勢の網を焼き込む（stage は網のフォルダ。並びは姿勢ごとに People の順）。standingHeight は「static」の姿勢の
        /// 背の高さ（倍率を決めるのに使う）。
        /// </summary>
        public static Mesh[] Bake(string stage, Pose[] poses, out float standingHeight)
        {
            var meshes = new List<Mesh>();
            standingHeight = 0f;
            foreach (Pose pose in poses)
            {
                foreach (string person in People)
                {
                    meshes.Add(BakeOne(stage, person, pose, out float _));
                }
            }
            BakeOne(stage, People[0], new Pose("static", 0f), out standingHeight, save: false);
            return meshes.ToArray();
        }

        private static Mesh BakeOne(string stage, string person, Pose pose, out float height, bool save = true)
        {
            string path = $"{Folder}/character-{person}.fbx";
            PrepareImporter(path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
            {
                throw new InvalidOperationException($"観客の模型がない（{path}）。Kenney の Mini Characters を ThirdParty/Kenney/MiniCharacters に置く");
            }
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal) && c.name == pose.Clip);
            if (clip == null)
            {
                string names = string.Join(", ", AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Select(c => c.name));
                throw new InvalidOperationException($"観客の模型に動き「{pose.Clip}」がない（{path}。あるもの: {names}）");
            }
            var instance = (GameObject)Object.Instantiate(model);
            try
            {
                clip.SampleAnimation(instance, clip.length * pose.At);
                // 体と頭は別の肌の網（body-mesh・head-mesh）。両方を焼いて 1 つにまとめる。
                SkinnedMeshRenderer[] skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
                if (skins.Length == 0)
                {
                    throw new InvalidOperationException($"観客の模型に肌（SkinnedMeshRenderer）がない（{path}）");
                }
                var vertexList = new List<Vector3>();
                var normalList = new List<Vector3>();
                var uvList = new List<Vector2>();
                var triangles = new List<int>();
                foreach (SkinnedMeshRenderer skin in skins)
                {
                    var baked = new Mesh();
                    skin.BakeMesh(baked, true);
                    // 焼いた頂点は肌の物体の位置と回りから見た値（倍率は掛かっている）。世界の座標へ直す。
                    Transform t = skin.transform;
                    int start = vertexList.Count;
                    foreach (Vector3 v in baked.vertices)
                    {
                        vertexList.Add(t.position + t.rotation * v);
                    }
                    foreach (Vector3 n in baked.normals)
                    {
                        normalList.Add(t.rotation * n);
                    }
                    uvList.AddRange(baked.uv);
                    for (int s = 0; s < baked.subMeshCount; s++)
                    {
                        foreach (int index in baked.GetTriangles(s))
                        {
                            triangles.Add(start + index);
                        }
                    }
                    Object.DestroyImmediate(baked);
                }
                Vector3[] vertices = vertexList.ToArray();
                var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                foreach (Vector3 v in vertices)
                {
                    min = Vector3.Min(min, v);
                    max = Vector3.Max(max, v);
                }
                // 足もとを原点に（左右と奥行きは真ん中）。
                var origin = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] -= origin;
                }
                height = max.y - min.y;
                if (!save)
                {
                    return null;
                }
                Mesh mesh = TerrainSculpt.LoadOrCreateMesh(stage, $"Fan_{person}_{pose.Clip}");
                mesh.Clear();
                mesh.vertices = vertices;
                mesh.normals = normalList.ToArray();
                mesh.uv = uvList.ToArray();
                mesh.subMeshCount = 1;
                // 色の絵は 1 枚なので、材質ごとの分かれ目もまとめて 1 つに。
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                return mesh;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // FBX の材質は作らない（色の絵から自前の材質を作る）。動きは Generic で読む。
        private static void PrepareImporter(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
            {
                throw new InvalidOperationException($"観客の模型が読み込まれていない（{path}）");
            }
            bool changed = false;
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                changed = true;
            }
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                changed = true;
            }
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        /// <summary>観客の材質（色の絵。PropLit。インスタンシングを有効に）。</summary>
        public static Material Material(string folder)
        {
            string texturePath = $"{Folder}/{Texture}";
            if (AssetImporter.GetAtPath(texturePath) is TextureImporter textureImporter && (!textureImporter.sRGBTexture || !textureImporter.mipmapEnabled))
            {
                textureImporter.sRGBTexture = true;
                textureImporter.mipmapEnabled = true;
                textureImporter.SaveAndReimport();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                throw new InvalidOperationException($"観客の色の絵がない（{texturePath}）");
            }
            Material material = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("CrowdMiniCharacters", ThirdPartyProps.PropShader, m =>
            {
                m.SetTexture("_BaseMap", texture);
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.2f);
                m.SetFloat("_Metallic", 0f);
                m.SetColor("_EmissionColor", Color.black);
            }, folder);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
