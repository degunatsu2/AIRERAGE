using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 秋の森の飾りの網（2026-12-02 の 2 回目の要望: 見た目がポリゴンすぎる。docs/16 6.16）。なめらかな陰の網を、形の式から作る:
    /// くりぬかれた巨大な幹（前を切り取った殻。穴・根元の張り出し・樹皮のでこぼこ）、管（枝・根・幹。たくさんを 1 つの網にまとめる）、
    /// でこぼこの岩（雑音でゆがめた球）、崖の地面（上の面・手前の面・崖の面を、雑音でゆがめた格子で）。
    /// 網はステージの網のフォルダに保存する（TerrainSculpt.LoadOrCreateMesh。作り直しても GUID を保つ）。
    /// </summary>
    internal sealed class ForestMeshes
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int>[] _triangles;

        public ForestMeshes(int submeshes = 1)
        {
            _triangles = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++)
            {
                _triangles[i] = new List<int>();
            }
        }

        public int VertexCount => _vertices.Count;

        /// <summary>頂点の色を網に残すか（葉の材質だけが読む。ほかの網では省いて、網のファイルを小さくする）。</summary>
        public bool KeepColors { get; set; }

        private int Add(Vector3 position, Vector3 normal, Vector2 uv, Color color)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            _colors.Add(color);
            return _vertices.Count - 1;
        }

        private void Triangle(int submesh, int a, int b, int c)
        {
            _triangles[submesh].Add(a);
            _triangles[submesh].Add(b);
            _triangles[submesh].Add(c);
        }

        /// <summary>
        /// 格子の面（u・v の 0〜1 を point が位置に変える。法線は網の形から求める）。表は Cross(dP/du, dP/dv) の向き（flip で逆）。
        /// keep が false を返すマスは作らない（穴）。
        /// </summary>
        public void Grid(int submesh, int nu, int nv, Func<float, float, Vector3> point, bool flip, Func<float, float, bool> keep = null, Color? color = null)
        {
            Grid(nu, nv, point, flip, (u, v) => keep == null || keep(u, v) ? submesh : -1, color);
        }

        /// <summary>
        /// 格子の面（マスごとに部分を選ぶ。part はマスの真ん中の u・v から部分の番号を返し、負ならそのマスは作らない）。頂点と法線は
        /// 部分の境目でも共有する（色の違う所で面が割れない。雪原と海の崖の地層・船の塗り分け）。
        /// </summary>
        public void Grid(int nu, int nv, Func<float, float, Vector3> point, bool flip, Func<float, float, int> part, Color? color = null)
        {
            int start = _vertices.Count;
            Color tone = color ?? Color.white;
            for (int j = 0; j <= nv; j++)
            {
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu;
                    float v = j / (float)nv;
                    Add(point(u, v), Vector3.zero, new Vector2(u, v), tone);
                }
            }
            int row = nu + 1;
            for (int j = 0; j < nv; j++)
            {
                for (int i = 0; i < nu; i++)
                {
                    int submesh = part((i + 0.5f) / nu, (j + 0.5f) / nv);
                    if (submesh < 0)
                    {
                        continue;
                    }
                    int a = start + j * row + i;
                    int b = a + 1;
                    int c = a + row;
                    int d = c + 1;
                    if (flip)
                    {
                        Triangle(submesh, a, b, c);
                        Triangle(submesh, b, d, c);
                    }
                    else
                    {
                        Triangle(submesh, a, c, b);
                        Triangle(submesh, b, c, d);
                    }
                }
            }
            // 法線は格子のこの面だけでならす（ほかの面と角を分ける）。
            for (int j = 0; j <= nv; j++)
            {
                for (int i = 0; i <= nu; i++)
                {
                    int index = start + j * row + i;
                    Vector3 du = _vertices[start + j * row + Mathf.Min(i + 1, nu)] - _vertices[start + j * row + Mathf.Max(i - 1, 0)];
                    Vector3 dv = _vertices[start + Mathf.Min(j + 1, nv) * row + i] - _vertices[start + Mathf.Max(j - 1, 0) * row + i];
                    Vector3 n = Vector3.Cross(dv, du);
                    if (flip)
                    {
                        n = -n;
                    }
                    _normals[index] = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                }
            }
        }

        /// <summary>管（path の点を通り、太さ radii。sides は周りの分割の数）。なめらかな陰。端の蓋は caps のとき。</summary>
        public void Tube(int submesh, IList<Vector3> path, IList<float> radii, int sides, bool caps, Func<int, int, float> bump = null)
        {
            int start = _vertices.Count;
            Vector3 up = Vector3.up;
            float along = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 forward = i == 0 ? path[1] - path[0] : i == path.Count - 1 ? path[i] - path[i - 1] : path[i + 1] - path[i - 1];
                forward.Normalize();
                if (Mathf.Abs(Vector3.Dot(forward, up)) > 0.95f)
                {
                    up = Mathf.Abs(forward.z) < 0.9f ? Vector3.forward : Vector3.right;
                }
                Vector3 right = Vector3.Cross(up, forward).normalized;
                Vector3 normalUp = Vector3.Cross(forward, right).normalized;
                up = normalUp;
                if (i > 0)
                {
                    along += Vector3.Distance(path[i], path[i - 1]);
                }
                float radius = radii[Mathf.Min(i, radii.Count - 1)];
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    Vector3 n = right * Mathf.Cos(angle) + normalUp * Mathf.Sin(angle);
                    float r = radius * (bump != null ? 1f + bump(i, s % sides) : 1f);
                    Add(path[i] + n * r, n, new Vector2((float)s / sides, along), Color.white);
                }
                if (i > 0)
                {
                    int a = start + (i - 1) * (sides + 1);
                    int b = start + i * (sides + 1);
                    for (int s = 0; s < sides; s++)
                    {
                        Triangle(submesh, a + s, a + s + 1, b + s);
                        Triangle(submesh, a + s + 1, b + s + 1, b + s);
                    }
                }
            }
            if (!caps)
            {
                return;
            }
            for (int end = 0; end < 2; end++)
            {
                int ring = start + (end == 0 ? 0 : (path.Count - 1) * (sides + 1));
                Vector3 axis = end == 0 ? (path[0] - path[1]).normalized : (path[path.Count - 1] - path[path.Count - 2]).normalized;
                int center = Add(end == 0 ? path[0] : path[path.Count - 1], axis, new Vector2(0.5f, 0.5f), Color.white);
                for (int s = 0; s < sides; s++)
                {
                    if (end == 0)
                    {
                        Triangle(submesh, center, ring + s + 1, ring + s);
                    }
                    else
                    {
                        Triangle(submesh, center, ring + s, ring + s + 1);
                    }
                }
            }
        }

        /// <summary>
        /// 平らな多角形の面 1 枚（陰は平ら。角を立てた岩の面と柱の面）。loop[0] から扇に分けるので、loop[0] から全体が見える形にする
        /// （凸の形か、星形の形の真ん中を loop[0] に置いて最後に loop[1] をもう一度入れる）。表は outward の側（loop の順は問わない）。
        /// </summary>
        public void Face(int submesh, IList<Vector3> loop, Vector3 outward)
        {
            Vector3 n = Vector3.zero;
            for (int i = 1; i + 1 < loop.Count; i++)
            {
                n += Vector3.Cross(loop[i] - loop[0], loop[i + 1] - loop[0]);
            }
            if (n.sqrMagnitude < 1e-12f)
            {
                return;
            }
            bool reverse = Vector3.Dot(n, outward) < 0f;
            n = (reverse ? -n : n).normalized;
            int start = _vertices.Count;
            for (int i = 0; i < loop.Count; i++)
            {
                // 扇の要（loop[0]）は逆の順でも先頭に残す。
                Vector3 p = loop[!reverse || i == 0 ? i : loop.Count - i];
                Add(p, n, new Vector2(p.x + p.z, p.y), Color.white);
            }
            for (int i = 1; i + 1 < loop.Count; i++)
            {
                Triangle(submesh, start, start + i, start + i + 1);
            }
        }

        /// <summary>板 1 枚（中心 center、右と上の半分の長さの向き right・up、法線 normal、絵の範囲 uv0〜uv0 + uvSize、頂点の色 color）。</summary>
        public void Card(int submesh, Vector3 center, Vector3 right, Vector3 up, Vector3 normal, Vector2 uv0, Vector2 uvSize, Color color)
        {
            int a = Add(center - right - up, normal, uv0, color);
            int b = Add(center + right - up, normal, uv0 + new Vector2(uvSize.x, 0f), color);
            int c = Add(center + right + up, normal, uv0 + uvSize, color);
            int d = Add(center - right + up, normal, uv0 + new Vector2(0f, uvSize.y), color);
            Triangle(submesh, a, c, b);
            Triangle(submesh, a, d, c);
        }

        /// <summary>
        /// でこぼこの岩（正二十面体を 3 回細かくした球を、雑音でゆがめる。上の面を flatTop の高さで平らに削れる）。なめらかな陰。
        /// </summary>
        public void Boulder(int submesh, Vector3 center, Vector3 radii, int seed, float roughness, float flatTop = float.PositiveInfinity, int detail = 2)
        {
            (List<Vector3> unit, List<int> faces) = Icosphere(detail);
            int start = _vertices.Count;
            var positions = new Vector3[unit.Count];
            for (int i = 0; i < unit.Count; i++)
            {
                Vector3 d = unit[i];
                float n = TerrainSculpt.Fbm(d.x * 1.7f + d.z * 0.6f + seed * 3.1f, d.y * 1.7f - d.z * 0.9f + seed * 1.7f, seed, 4) - 0.5f;
                float ridge = TerrainSculpt.Ridged(d.x * 2.3f + seed, d.y * 2.3f + d.z * 1.3f, seed + 11, 3) - 0.5f;
                Vector3 p = center + Vector3.Scale(d * (1f + roughness * (n * 1.2f + ridge * 0.5f)), radii);
                if (p.y > flatTop)
                {
                    p.y = flatTop + (p.y - flatTop) * 0.06f;
                }
                positions[i] = p;
            }
            var normals = new Vector3[unit.Count];
            for (int f = 0; f < faces.Count; f += 3)
            {
                Vector3 a = positions[faces[f]], b = positions[faces[f + 1]], c = positions[faces[f + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                normals[faces[f]] += n;
                normals[faces[f + 1]] += n;
                normals[faces[f + 2]] += n;
            }
            for (int i = 0; i < positions.Length; i++)
            {
                Add(positions[i], normals[i].normalized, new Vector2(unit[i].x, unit[i].y), Color.white);
            }
            for (int f = 0; f < faces.Count; f += 3)
            {
                Triangle(submesh, start + faces[f], start + faces[f + 1], start + faces[f + 2]);
            }
        }

        /// <summary>網に書き出す（ステージの網のフォルダの name。頂点の色は KeepColors のときだけ。接線は持たない〈写真の地面の材質は世界の位置から投影する〉）。</summary>
        public Mesh Save(string stage, string name)
        {
            Mesh mesh = TerrainSculpt.LoadOrCreateMesh(stage, name);
            // 前の網の頂点の形（色・接線の欄）を残さない（残すと 0 の色と接線がファイルに入る）。
            mesh.Clear(false);
            mesh.indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            if (KeepColors)
            {
                mesh.SetColors(_colors);
            }
            mesh.subMeshCount = _triangles.Length;
            for (int i = 0; i < _triangles.Length; i++)
            {
                mesh.SetTriangles(_triangles[i], i);
            }
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>網を置く（materials は部分ごと）。</summary>
        public GameObject Place(string stage, string name, Transform parent, params Material[] materials)
        {
            Mesh mesh = Save(stage, name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return go;
        }

        /// <summary>正二十面体を level 回細かくした単位球（頂点を共有する）。</summary>
        public static (List<Vector3>, List<int>) Icosphere(int level)
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var vertices = new List<Vector3>
            {
                new Vector3(-1f, g, 0f), new Vector3(1f, g, 0f), new Vector3(-1f, -g, 0f), new Vector3(1f, -g, 0f),
                new Vector3(0f, -1f, g), new Vector3(0f, 1f, g), new Vector3(0f, -1f, -g), new Vector3(0f, 1f, -g),
                new Vector3(g, 0f, -1f), new Vector3(g, 0f, 1f), new Vector3(-g, 0f, -1f), new Vector3(-g, 0f, 1f),
            };
            for (int i = 0; i < vertices.Count; i++)
            {
                vertices[i] = vertices[i].normalized;
            }
            var faces = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int l = 0; l < level; l++)
            {
                var midpoints = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!midpoints.TryGetValue(key, out int index))
                    {
                        index = vertices.Count;
                        vertices.Add(((vertices[a] + vertices[b]) * 0.5f).normalized);
                        midpoints.Add(key, index);
                    }
                    return index;
                }
                var next = new List<int>();
                for (int f = 0; f < faces.Count; f += 3)
                {
                    int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = next;
            }
            // Unity の表は時計回り（Cross(b - a, c - a) が内向きなら並べ替える）。
            for (int f = 0; f < faces.Count; f += 3)
            {
                Vector3 a = vertices[faces[f]], b = vertices[faces[f + 1]], c = vertices[faces[f + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f)
                {
                    (faces[f + 1], faces[f + 2]) = (faces[f + 2], faces[f + 1]);
                }
            }
            return (vertices, faces);
        }
    }
}
