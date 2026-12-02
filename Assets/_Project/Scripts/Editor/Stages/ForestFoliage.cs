using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 秋の森の葉（2026-12-02 の 2 回目の要望: 見た目がポリゴンすぎる。docs/16 6.16）。紅葉の葉の房の絵（tools/assets/leaf_atlas.py が描いた
    /// Assets/_Project/Textures/Forest/AutumnLeafAtlas.png）を貼った小さな板を、樹冠の塊（楕円体）の中にたくさん重ねる。板の法線は塊の中心から
    /// 外向きにするので、樹冠は 1 つのやわらかい塊として陰になる（シェーダー Airerage/Foliage）。ゲームの木の葉でよく使う描き方。
    /// 頂点の色の rgb は葉ごとの色のばらつき、a は塊の中の深さ（外ほど 1。陰と風の揺れの大きさ）。
    /// </summary>
    internal static class ForestFoliage
    {
        private const string AtlasPath = "Assets/_Project/Textures/Forest/AutumnLeafAtlas.png";

        /// <summary>1 枚ずつの葉の絵（2 × 2。赤・橙・黄・茶。舞い散る葉と地面に散る葉）。</summary>
        private const string SinglesPath = "Assets/_Project/Textures/Forest/AutumnLeafSingles.png";

        /// <summary>樹冠の塊（中心と、3 つの向きの半径）と、使う房（絵の 4 つの房の番号。0 赤・1 橙・2 黄・3 まだ緑の葉）。</summary>
        public readonly struct Blob
        {
            public Blob(Vector3 center, Vector3 radii, params int[] tiles)
            {
                Center = center;
                Radii = radii;
                Tiles = tiles.Length > 0 ? tiles : new[] { 0, 1, 2, 3 };
            }

            public Vector3 Center { get; }

            public Vector3 Radii { get; }

            public int[] Tiles { get; }
        }

        // 葉の板の頂点（ファイルを小さくするため、法線と絵の位置は半精度、色は 8 ビット。位置だけ 32 ビット）。
        [StructLayout(LayoutKind.Sequential)]
        private struct LeafVertex
        {
            public Vector3 Position;
            public ushort NX, NY, NZ, NW;
            public Color32 Color;
            public ushort U, V;

            public LeafVertex(Vector3 position, Vector3 normal, Color color, Vector2 uv)
            {
                Position = position;
                NX = Mathf.FloatToHalf(normal.x);
                NY = Mathf.FloatToHalf(normal.y);
                NZ = Mathf.FloatToHalf(normal.z);
                NW = 0;
                Color = color;
                U = Mathf.FloatToHalf(uv.x);
                V = Mathf.FloatToHalf(uv.y);
            }
        }

        /// <summary>葉の房の絵（切り抜きの縁が縮小でも残るように読み込みの設定を整える）。singles なら 1 枚ずつの葉の絵。</summary>
        public static Texture2D Atlas(bool singles = false)
        {
            string path = singles ? SinglesPath : AtlasPath;
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                if (!importer.alphaIsTransparency || !importer.mipMapsPreserveCoverage || importer.wrapMode != TextureWrapMode.Clamp
                    || importer.anisoLevel < 4)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = true;
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = true;
                    importer.mipMapsPreserveCoverage = true;
                    importer.alphaTestReferenceValue = 0.45f;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.anisoLevel = 4;
                    importer.SaveAndReimport();
                }
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new System.InvalidOperationException($"紅葉の葉の絵がない: {path}（python3 -I tools/assets/leaf_atlas.py {AtlasPath} {SinglesPath} で描く）");
            }
            return texture;
        }

        /// <summary>葉の材質（Airerage/Foliage）。tint は全体の色味、translucency は逆光で透ける強さ。singles なら 1 枚ずつの葉の絵。</summary>
        public static Material Material(StageDecor decor, string name, Color tint, float translucency, float wind, bool singles = false, bool receiveShadows = false)
        {
            Texture2D atlas = Atlas(singles);
            Material material = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial(name, "Airerage/Foliage", m =>
            {
                m.SetTexture("_BaseMap", atlas);
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_Cutoff", 0.45f);
                m.SetFloat("_Wrap", 0.5f);
                m.SetFloat("_Translucency", translucency);
                m.SetColor("_TransColor", new Color(1f, 0.6f, 0.25f));
                m.SetFloat("_AmbientBoost", 1.05f);
                m.SetFloat("_WindStrength", wind);
                m.SetFloat("_WindSpeed", 1.2f);
                m.SetFloat("_ReceiveShadows", receiveShadows ? 1f : 0f);
            }, decor.Folder);
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetFloat("_ReceiveShadows", receiveShadows ? 1f : 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// 塊 blobs の中に葉の板を並べた網を作って置く（網はステージの網のフォルダに name で保存）。density は 1 立方メートルあたりの板の数、
        /// card は板の大きさ（m）。板はほぼカメラの方を向き（横から見て薄くならないように、傾きは ±40° まで）、少しずつ回す。
        /// </summary>
        public static GameObject Crown(StageDecor decor, string stage, string name, Transform parent, Vector3 origin, IList<Blob> blobs, float density, float card,
            Material material, bool shadows)
        {
            var vertices = new List<LeafVertex>();
            var triangles = new List<int>();
            foreach (Blob blob in blobs)
            {
                float volume = 4.18879f * blob.Radii.x * blob.Radii.y * blob.Radii.z;
                int count = Mathf.Clamp(Mathf.RoundToInt(volume * density), 6, 4000);
                for (int i = 0; i < count; i++)
                {
                    // 塊の中の点（外側ほど多く: 半径の分布を外へ寄せる）。
                    var dir = new Vector3(decor.Range(-1f, 1f), decor.Range(-1f, 1f), decor.Range(-1f, 1f));
                    if (dir.sqrMagnitude < 1e-4f)
                    {
                        dir = Vector3.up;
                    }
                    dir.Normalize();
                    float depth = Mathf.Pow(decor.Range(0.15f, 1f), 0.45f);
                    Vector3 local = Vector3.Scale(dir * depth, blob.Radii);
                    Vector3 center = blob.Center + local;
                    // 外向きの法線（塊の楕円の形に合わせる）。
                    Vector3 normal = new Vector3(local.x / (blob.Radii.x * blob.Radii.x), local.y / (blob.Radii.y * blob.Radii.y),
                        local.z / (blob.Radii.z * blob.Radii.z)).normalized;
                    if (normal.sqrMagnitude < 1e-4f)
                    {
                        normal = Vector3.up;
                    }
                    // 深さ（外ほど 1）と、下ほど暗い陰。
                    float outer = Mathf.Clamp01(depth * 0.85f + 0.15f) * Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(dir.y * 0.5f + 0.5f));
                    float size = card * decor.Range(0.75f, 1.25f) * Mathf.Lerp(1f, 0.8f, depth);
                    Quaternion facing = Quaternion.Euler(decor.Range(-40f, 40f), decor.Range(-40f, 40f), decor.Range(0f, 360f));
                    Vector3 right = facing * Vector3.right * size * 0.5f;
                    Vector3 up = facing * Vector3.up * size * 0.5f;
                    int tile = blob.Tiles[decor.Random.Next(blob.Tiles.Length)];
                    var uv0 = new Vector2((tile % 2) * 0.5f, tile < 2 ? 0.5f : 0f);
                    float tone = decor.Range(0.88f, 1.08f);
                    var color = new Color(tone * decor.Range(0.96f, 1.04f), tone, tone * decor.Range(0.94f, 1.02f), outer);
                    int start = vertices.Count;
                    Vector3 p = center - origin;
                    vertices.Add(new LeafVertex(p - right - up, normal, color, uv0));
                    vertices.Add(new LeafVertex(p + right - up, normal, color, uv0 + new Vector2(0.5f, 0f)));
                    vertices.Add(new LeafVertex(p + right + up, normal, color, uv0 + new Vector2(0.5f, 0.5f)));
                    vertices.Add(new LeafVertex(p - right + up, normal, color, uv0 + new Vector2(0f, 0.5f)));
                    triangles.Add(start);
                    triangles.Add(start + 2);
                    triangles.Add(start + 1);
                    triangles.Add(start);
                    triangles.Add(start + 3);
                    triangles.Add(start + 2);
                }
            }
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh(stage, name);
            mesh.Clear(false);
            mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertexBufferParams(vertices.Count,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float16, 4),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2));
            mesh.SetVertexBufferData(vertices, 0, 0, vertices.Count);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }
    }
}
