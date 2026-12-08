using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 火口（VolcanoStage）の足場の模型（2026-12-08 の要望: 古いステージの足場と小物を、秋の森とからくり屋敷の質感に。docs/16 6.21。
    /// 調べたことと出典はそこに書く）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、実物の構造から作る:
    /// - 火口の縁と真ん中の柱: 柱状節理の玄武岩。溶岩が冷えて縮むときの割れ目で、ほぼ六角の柱が並び、柱の頭が段になる（ジャイアンツ・
    ///   コーズウェイ）。柱の横には球と受け口の継ぎ目の筋。遊ぶ面（奥行き ±2.4m）の柱の頭は当たりの上の面にそろえ、段の切れ目は当たりの
    ///   箱の端で切る。遊ぶ面の奥の柱は、縁では奥ほど高い壁に、柱では頭のそろわない柱の群れにする。
    /// - 黒曜石の段と頂の岩: 黒いガラスの板。貝殻状に割れた面が平らな面の集まりになり、ガラスのつやで光る。当たりの箱の中に収める。
    /// - 浮かぶ灰の岩（ワイヤーが刺さらない）: 軽石。白っぽく、泡の穴だらけの丸い塊。当たりの箱の中に収める。
    /// - 溶岩の湖: 冷えたかさぶたの板（パホイホイの表面。暗い銀色）と、板の間の光る割れ目（ハワイのハレマウマウの溶岩湖）。溶岩流が
    ///   噴き出す所（柱の左右の手前）は開いた溶岩のまま。
    /// </summary>
    internal static class VolcanoDecor
    {
        private const string Stage = "Volcano";

        /// <summary>柱の外接円の半径（m。幅は約 1.4m。ゲームの大きさで読める太さ）・継ぎ目の幅の半分・柱の頭の角の面取り。</summary>
        private const float ColumnRadius = 0.78f;
        private const float Joint = 0.035f;
        private const float Chamfer = 0.08f;

        /// <summary>柱の下の端（溶岩の湖の面 −19 の下）・溶岩の湖の面・遊ぶ面の奥の端（柱の中心の z がこれより奥なら遊ぶ面の奥の柱）。</summary>
        private const float ColumnBottom = -20.4f;
        private const float LavaTop = -19f;
        private const float LaneBack = 2.4f;

        /// <summary>柱の横の継ぎ目の出っ張り（m）。</summary>
        private const float JointLip = 0.05f;

        /// <param name="lakeRocks">溶岩の湖の岩（x、z、向き〈度〉、大きさ）。</param>
        public static void Dress(StageDecor decor, IList<Vector4> lakeRocks)
        {
            HideTerrain(decor);
            var root = new GameObject("VolcanoModels").transform;
            root.SetParent(decor.Root, false);
            // 乱数は自前（decor の乱数の並びを変えると、後で置く枯れ木と岩と火の粉の位置が変わる）。
            var random = new System.Random(4101);
            Columns(decor, root, random);
            Obsidian(decor, root, random);
            Pumice(decor, root);
            LavaCrust(decor, root, random);
            LakeBoulders(decor, root, lakeRocks);
        }

        // 地形の箱の見た目をすべて外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。秋の森と同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("火口の地形（Terrain）が見つからない");
            }
            foreach (Transform box in terrain.transform)
            {
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
                var model = new GameObject(box.name + "Model").transform;
                model.SetParent(decor.Root, false);
            }
        }

        // ---- 柱状節理の玄武岩 ----

        /// <summary>遊ぶ面の段（x0〜x1 の上の面 top。当たりの箱の上の面）。</summary>
        private readonly struct Ledge
        {
            public readonly float X0;
            public readonly float X1;
            public readonly float Top;

            public Ledge(float x0, float x1, float top)
            {
                X0 = x0;
                X1 = x1;
                Top = top;
            }
        }

        /// <summary>柱 1 本（xz の輪郭〈反時計回り〉、頭の高さ、横の継ぎ目の間隔と位置）。</summary>
        private sealed class Column
        {
            public List<Vector2> Outline;
            public Vector2 Center;
            public Vector2 Min;
            public Vector2 Max;
            public float Top;
            public float Floor;
            public float Joint;
            public float Segment;
            public float Phase;
        }

        private static void Columns(StageDecor decor, Transform root, System.Random random)
        {
            Material basalt = TerrainSculpt.RockMaterial(decor, "VolcanoBasalt", m =>
            {
                // 切り立った面ほど _RockDark に寄るので、暗い方も黒くしすぎない（玄武岩の濃い灰）。
                m.SetColor("_RockColor", new Color(0.34f, 0.32f, 0.33f));
                m.SetColor("_RockDark", new Color(0.21f, 0.2f, 0.205f));
                // 柱の頭は風化して明るい灰に。
                m.SetColor("_TopColor", new Color(0.42f, 0.4f, 0.38f));
                m.SetFloat("_TopSlope", 0.9f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 0.85f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.35f);
                // 溶岩の湖に近い根元は赤く熱を帯び、割れ目の筋も光る。
                m.SetColor("_GlowColor", new Color(3.2f, 0.9f, 0.12f));
                m.SetFloat("_GlowHeight", LavaTop);
                m.SetFloat("_GlowFade", 2.2f);
                m.SetFloat("_Cracks", 0.5f);
                m.SetFloat("_Ambient", 0.9f);
                TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Rock, TerrainSculpt.Photos.Rock, 0.45f, 0.7f, 0.8f);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", 0.1f);
                m.SetFloat("_WetHeight", -10000f);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
            var mesh = new ForestMeshes(1);
            // 火口の縁（外へ行くほど高い段。奥ほど高い柱の壁）。
            Func<float, float, float, float> wall = (x, z, top) =>
                top + 0.5f + 3.2f * TerrainSculpt.Smooth(LaneBack, 10f, z) + (TerrainSculpt.Fbm(x * 0.5f, z * 0.5f, 71, 2) - 0.5f) * 0.9f;
            Outcrop(mesh, random, new[] { new Ledge(-48f, -45f, 16f), new Ledge(-45f, -41f, 8f), new Ledge(-41f, -34f, 2f) }, 12f, wall, null);
            Outcrop(mesh, random, new[] { new Ledge(34f, 41f, 2f), new Ledge(41f, 45f, 8f), new Ledge(45f, 48f, 16f) }, 12f, wall, null);
            // 溶岩の湖の真ん中の柱（奥は頭のそろわない柱の群れ。奥の角は丸める）。
            Outcrop(mesh, random, new[] { new Ledge(-6f, 6f, 0f) }, 5.8f,
                (x, z, top) => top - 0.15f + (TerrainSculpt.Fbm(x * 0.7f, z * 0.7f, 73, 2) - 0.5f) * 0.9f,
                (x, z) => (x / 6.6f) * (x / 6.6f) + ((z - 1.4f) / 4.5f) * ((z - 1.4f) / 4.5f) <= 1f);
            mesh.Place(Stage, "BasaltColumns", root, basalt);
        }

        /// <summary>
        /// 段の並び（x の順に隣り合う）を柱の群れにする。遊ぶ面の柱は段の端で切り（上がる側の段の端は 0〜0.12m 引っ込めて、段の壁に
        /// 凹凸を出す）、奥の柱は behind（x, z, その下の段の上の面）の高さにする。keep が偽の柱は作らない（奥の形）。
        /// </summary>
        private static void Outcrop(ForestMeshes mesh, System.Random random, Ledge[] ledges, float zBack, Func<float, float, float, float> behind,
            Func<float, float, bool> keep)
        {
            float xMin = ledges[0].X0;
            float xMax = ledges[ledges.Length - 1].X1;
            float dx = Mathf.Sqrt(3f) * ColumnRadius;
            float dz = 1.5f * ColumnRadius;
            // いちばん手前の柱の先が、当たりの箱の手前の面（z −2。オレンジの縁がある）より前に出ないように。
            float z0 = -2f + ColumnRadius * 1.15f;
            var columns = new List<Column>();
            for (int row = 0; z0 + row * dz <= zBack; row++)
            {
                float cz = z0 + row * dz;
                float shift = (row % 2) * dx * 0.5f;
                int c0 = Mathf.FloorToInt((xMin - ColumnRadius - shift) / dx) - 1;
                int c1 = Mathf.CeilToInt((xMax + ColumnRadius - shift) / dx) + 1;
                for (int c = c0; c <= c1; c++)
                {
                    float cx = c * dx + shift;
                    if (keep != null && cz > LaneBack && !keep(cx, cz))
                    {
                        continue;
                    }
                    List<Vector2> hex = Hex(cx, cz, row, c, z0, dx);
                    if (cz <= LaneBack)
                    {
                        // 遊ぶ面: 段ごとに切る。
                        for (int i = 0; i < ledges.Length; i++)
                        {
                            Ledge ledge = ledges[i];
                            bool leftRiser = i == 0 || ledges[i - 1].Top < ledge.Top;
                            bool rightRiser = i == ledges.Length - 1 || ledges[i + 1].Top < ledge.Top;
                            float x0 = ledge.X0 + (leftRiser ? Range(random, 0f, 0.12f) : 0f);
                            float x1 = ledge.X1 - (rightRiser ? Range(random, 0f, 0.12f) : 0f);
                            List<Vector2> piece = ClipX(ClipX(hex, x0, true), x1, false);
                            AddColumn(columns, random, piece, ledge.Top - Range(random, 0f, 0.06f), ColumnBottom);
                        }
                    }
                    else
                    {
                        // 奥: 切らずに、外の端だけで切る。高さは真ん中の下の段から。
                        float top = ledges[0].Top;
                        foreach (Ledge ledge in ledges)
                        {
                            if (cx >= ledge.X0)
                            {
                                top = ledge.Top;
                            }
                        }
                        List<Vector2> piece = ClipX(ClipX(hex, xMin + Range(random, 0f, 0.12f), true), xMax - Range(random, 0f, 0.12f), false);
                        float height = behind(cx, cz, top);
                        AddColumn(columns, random, piece, height, Mathf.Min(height, top) - 0.8f);
                    }
                }
            }
            foreach (Column column in columns)
            {
                BuildColumn(mesh, column, columns);
            }
        }

        // 六角の柱の輪郭（角が −z を向く六角形）。角は隣の柱と同じ位置になるよう、格子の番号から決まる量だけずらす（柱ごとに形がゆがむ）。
        private static List<Vector2> Hex(float cx, float cz, int row, int column, float z0, float dx)
        {
            var hex = new List<Vector2>(6);
            for (int k = 0; k < 6; k++)
            {
                float angle = (30f + 60f * k) * Mathf.Deg2Rad;
                float x = cx + ColumnRadius * Mathf.Cos(angle);
                float z = cz + ColumnRadius * Mathf.Sin(angle);
                // 角の格子の番号（x は dx/2 ごと、z は半径の半分ごとに並ぶ）。
                int a = Mathf.RoundToInt(x / (dx * 0.5f));
                int b = Mathf.RoundToInt((z - z0) / (ColumnRadius * 0.5f));
                hex.Add(new Vector2(x, z) + Jitter(a, b, ColumnRadius * 0.17f));
            }
            return hex;
        }

        // floor: 隣の柱との継ぎ目の面を下ろす深さ（遊ぶ面の柱は下の端まで。継ぎ目のすき間から奥が透けて見えないように。奥の柱は
        // 遊ぶ面の段の高さの少し下まで）。
        private static void AddColumn(List<Column> columns, System.Random random, List<Vector2> piece, float top, float floor)
        {
            if (piece.Count < 3 || Mathf.Abs(Area(piece)) < 0.03f)
            {
                return;
            }
            if (Area(piece) < 0f)
            {
                piece.Reverse();
            }
            var column = new Column
            {
                Outline = piece, Center = Centroid(piece), Top = top, Floor = floor, Joint = Range(random, Joint, Joint + 0.045f),
                Segment = Range(random, 0.9f, 1.5f),
            };
            column.Phase = Range(random, 0.2f, column.Segment);
            column.Min = new Vector2(float.MaxValue, float.MaxValue);
            column.Max = new Vector2(float.MinValue, float.MinValue);
            foreach (Vector2 p in piece)
            {
                column.Min = Vector2.Min(column.Min, p);
                column.Max = Vector2.Max(column.Max, p);
            }
            columns.Add(column);
        }

        // 柱 1 本の網: 頭（面取りした角）と、横の面。横の面は、隣の柱の頭より 0.6m 下まで（継ぎ目の奥が見えないように）、隣がなければ
        // 下の端まで。長い面は球と受け口の継ぎ目で区切り、区切りの所に小さな段を付ける。
        private static void BuildColumn(ForestMeshes mesh, Column column, List<Column> columns)
        {
            List<Vector2> o = column.Outline;
            int n = o.Count;
            var ring = new Vector2[n];
            var inner = new Vector2[n];
            var direction = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 toCenter = column.Center - o[i];
                float distance = toCenter.magnitude;
                direction[i] = distance > 1e-4f ? -toCenter / distance : Vector2.zero;
                ring[i] = o[i] - direction[i] * Mathf.Min(column.Joint, distance * 0.3f);
                inner[i] = o[i] - direction[i] * Mathf.Min(column.Joint + Chamfer, distance * 0.5f);
            }
            float top = column.Top;
            float shoulder = top - Chamfer;
            var loop = new List<Vector3>(n);
            for (int i = 0; i < n; i++)
            {
                loop.Add(At(inner[i], top));
            }
            mesh.Face(0, loop, Vector3.up);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 edge = o[j] - o[i];
                var outward = new Vector3(edge.y, 0f, -edge.x).normalized;
                mesh.Face(0, new[] { At(ring[i], shoulder), At(ring[j], shoulder), At(inner[j], top), At(inner[i], top) }, outward + Vector3.up);

                // 隣の柱（辺の少し外の点を含む柱）。
                Vector2 probe = (o[i] + o[j]) * 0.5f + new Vector2(outward.x, outward.z) * 0.09f;
                Column neighbor = Find(columns, column, probe);
                float bottom = neighbor != null ? Mathf.Max(ColumnBottom, Mathf.Min(Mathf.Min(top, neighbor.Top) - 0.6f, column.Floor)) : ColumnBottom;
                if (bottom >= shoulder - 0.01f)
                {
                    continue;
                }
                // 継ぎ目の高さ（頭から下へ）。短い面は区切らない。
                var levels = new List<float> { shoulder };
                if (neighbor == null && shoulder - bottom > 1.6f)
                {
                    for (float y = top - column.Phase; y > bottom + 0.3f; y -= column.Segment)
                    {
                        if (y < shoulder - 0.3f)
                        {
                            levels.Add(y);
                        }
                    }
                }
                levels.Add(bottom);
                for (int k = 0; k + 1 < levels.Count; k++)
                {
                    float upperLip = k == 0 ? 0f : JointLip;
                    float lowerLip = k + 2 == levels.Count ? 0f : -JointLip;
                    Vector3 a0 = At(ring[i] + direction[i] * lowerLip, levels[k + 1]);
                    Vector3 b0 = At(ring[j] + direction[j] * lowerLip, levels[k + 1]);
                    Vector3 b1 = At(ring[j] + direction[j] * upperLip, levels[k]);
                    Vector3 a1 = At(ring[i] + direction[i] * upperLip, levels[k]);
                    mesh.Face(0, new[] { a0, b0, b1, a1 }, outward);
                    if (k + 2 < levels.Count)
                    {
                        // 継ぎ目の段（下の段の頭が少し外へ出る）。
                        float y = levels[k + 1];
                        mesh.Face(0, new[] { At(ring[i] - direction[i] * JointLip, y), At(ring[j] - direction[j] * JointLip, y),
                            At(ring[j] + direction[j] * JointLip, y), At(ring[i] + direction[i] * JointLip, y) }, Vector3.up);
                    }
                }
            }
        }

        private static Column Find(List<Column> columns, Column self, Vector2 p)
        {
            foreach (Column column in columns)
            {
                if (column == self || p.x < column.Min.x || p.x > column.Max.x || p.y < column.Min.y || p.y > column.Max.y)
                {
                    continue;
                }
                if (Inside(column.Outline, p))
                {
                    return column;
                }
            }
            return null;
        }

        // ---- 黒曜石 ----

        // 黒曜石の段（遊ぶ面の左右の黒曜石と、頂の岩）。当たりの箱の中に収めた、貝殻状に割れた黒いガラスの板。上の面は平らな足場。
        private static void Obsidian(StageDecor decor, Transform root, System.Random random)
        {
            // 地面と同じ材質（Airerage/TerrainRock）で、ほぼ黒・写真の絵は薄く・つやを最大に（面ごとに主の光の照りが変わる）。URP の Lit の
            // 映り込みは空の色を拾わず青く光ったのでやめた。
            Material glass = TerrainSculpt.RockMaterial(decor, "VolcanoObsidianGlass", m =>
            {
                m.SetColor("_RockColor", new Color(0.07f, 0.064f, 0.08f));
                m.SetColor("_RockDark", new Color(0.035f, 0.032f, 0.04f));
                m.SetColor("_TopColor", new Color(0.08f, 0.074f, 0.09f));
                m.SetFloat("_TopSlope", 0.9f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 1f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.8f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 0.9f);
                TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Rock, TerrainSculpt.Photos.Rock, 0.5f, 0.25f, 0.3f);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", 1f);
                m.SetFloat("_WetHeight", -10000f);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
            var mesh = new ForestMeshes(1);
            Slab(mesh, random, -10.5f, -6.5f, 13f, 13.8f);
            Slab(mesh, random, 6.5f, 10.5f, 13f, 13.8f);
            Slab(mesh, random, -9f, -5f, 22f, 22.6f);
            Slab(mesh, random, 5f, 9f, 22f, 22.6f);
            GameObject go = mesh.Place(Stage, "ObsidianSlabs", root, glass);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        // 板 1 枚: 上の輪郭（角を欠き、手前と奥の辺に欠けの凹み）→ 中ほどの輪郭（内へ寄せる）→ 下の輪郭（もっと内へ）。面は三角ごとに
        // 平らな陰（割れ口の面）。
        private static void Slab(ForestMeshes mesh, System.Random random, float x0, float x1, float y0, float y1)
        {
            const float depth = 2.25f;
            var topOutline = new List<Vector2>();
            // 角を欠いた長方形（反時計回り: 手前の左 → 手前の右 → 奥の右 → 奥の左）。手前と奥の長い辺には、内へ欠けた点を 3 つずつ。
            Vector2[] corners = { new Vector2(x0, -depth), new Vector2(x1, -depth), new Vector2(x1, depth), new Vector2(x0, depth) };
            for (int k = 0; k < 4; k++)
            {
                Vector2 corner = corners[k];
                Vector2 previous = corners[(k + 3) % 4];
                Vector2 next = corners[(k + 1) % 4];
                float cut = Range(random, 0.15f, 0.45f);
                topOutline.Add(corner + (previous - corner).normalized * cut);
                topOutline.Add(corner + (next - corner).normalized * cut);
                if (k % 2 == 0)
                {
                    // 長い辺（手前の辺は k = 0 → 1、奥の辺は k = 2 → 3）の欠け。
                    Vector2 inward = k == 0 ? Vector2.up : Vector2.down;
                    for (int s = 1; s <= 3; s++)
                    {
                        Vector2 along = Vector2.Lerp(corner, next, s / 4f + Range(random, -0.06f, 0.06f));
                        topOutline.Add(along + inward * Range(random, 0f, 0.22f));
                    }
                }
            }
            Vector2 center = Centroid(topOutline);
            float height = y1 - y0;
            var middle = new List<Vector2>();
            var bottom = new List<Vector2>();
            foreach (Vector2 p in topOutline)
            {
                Vector2 inward = (center - p).normalized;
                middle.Add(p + inward * Range(random, 0.05f, 0.3f));
                bottom.Add(p + inward * Range(random, 0.45f, 0.85f));
            }
            float yMiddle = y0 + height * Range(random, 0.4f, 0.6f);
            // 上の面の縁は、内へ 0.12〜0.3m の所から少し下がる欠けの面（貝殻状の割れ口）。
            float yEdge = y1 - 0.1f;
            var flat = new List<Vector2>();
            foreach (Vector2 p in topOutline)
            {
                flat.Add(p + (center - p).normalized * Range(random, 0.12f, 0.3f));
            }
            // 上の面と下の面（星形なので、真ん中から扇に分ける）。
            mesh.Face(0, Star(At(center, y1), flat, y1), Vector3.up);
            mesh.Face(0, Star(At(center, y0), bottom, y0), Vector3.down);
            int n = topOutline.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 edge = topOutline[j] - topOutline[i];
                var outward = new Vector3(edge.y, 0f, -edge.x).normalized;
                mesh.Face(0, new[] { At(topOutline[i], yEdge), At(topOutline[j], yEdge), At(flat[j], y1) }, outward + Vector3.up * 2f);
                mesh.Face(0, new[] { At(topOutline[i], yEdge), At(flat[j], y1), At(flat[i], y1) }, outward + Vector3.up * 2f);
                // 割れ口の面を三角ごとに（角が立って、つやが面ごとに変わる）。
                Vector3 t0 = At(topOutline[i], yEdge), t1 = At(topOutline[j], yEdge);
                Vector3 m0 = At(middle[i], yMiddle), m1 = At(middle[j], yMiddle);
                Vector3 b0 = At(bottom[i], y0), b1 = At(bottom[j], y0);
                mesh.Face(0, new[] { t0, t1, m1 }, outward);
                mesh.Face(0, new[] { t0, m1, m0 }, outward);
                mesh.Face(0, new[] { m0, m1, b1 }, outward + Vector3.down * 0.6f);
                mesh.Face(0, new[] { m0, b1, b0 }, outward + Vector3.down * 0.6f);
            }
        }

        // ---- 軽石 ----

        // 浮かぶ灰の岩（ワイヤーが刺さらない）を軽石の塊に（白っぽく、泡の穴の多い岩。写真の絵は穴の多いコンクリート）。当たりの箱の中に
        // 収め、上は平らに削る。
        private static void Pumice(StageDecor decor, Transform root)
        {
            Material pumice = TerrainSculpt.RockMaterial(decor, "VolcanoPumice", m =>
            {
                m.SetColor("_RockColor", new Color(0.74f, 0.72f, 0.68f));
                m.SetColor("_RockDark", new Color(0.52f, 0.5f, 0.47f));
                m.SetColor("_TopColor", new Color(0.8f, 0.78f, 0.74f));
                m.SetFloat("_TopSlope", 0.75f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 0.8f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.6f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 0.95f);
                TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Concrete, TerrainSculpt.Photos.Concrete, 0.9f, 0.95f, 1f);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", 0f);
                m.SetFloat("_WetHeight", -10000f);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
            var mesh = new ForestMeshes(1);
            foreach (float side in new[] { -1f, 1f })
            {
                // 当たり: x ±19〜±24、y 4〜5。大小 3 つの塊がくっついた形（輪郭がでこぼこ）。上は平らに削る。
                int seed = side < 0f ? 17 : 29;
                mesh.Boulder(0, new Vector3(side * 21.3f, 4.45f, 0.2f), new Vector3(1.45f, 0.52f, 1.9f), seed, 0.22f, 4.98f, 3);
                mesh.Boulder(0, new Vector3(side * 22.9f, 4.5f, -0.4f), new Vector3(0.95f, 0.46f, 1.4f), seed + 5, 0.25f, 4.95f, 3);
                mesh.Boulder(0, new Vector3(side * 19.9f, 4.55f, 0.6f), new Vector3(0.78f, 0.42f, 1.3f), seed + 9, 0.25f, 4.93f, 3);
            }
            GameObject go = mesh.Place(Stage, "PumiceRocks", root, pumice);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        // ---- 溶岩の湖の岩 ----

        // 溶岩の湖の岩（前は Kenney の Nature Kit の角ばった多面体の岩で、柱状節理の柱と並ぶと浮いて見えた）。柱と同じ玄武岩の材質の
        // ゴツゴツした岩塊（アア溶岩の岩塊。大小 2 つの塊）。根元だけ湖の溶岩で赤く光り（柱より短く 0.7m で消える）、割れ目の筋が光る。
        private static void LakeBoulders(StageDecor decor, Transform root, IList<Vector4> rocks)
        {
            Material rockMaterial = TerrainSculpt.RockMaterial(decor, "VolcanoLakeRock", m =>
            {
                m.SetColor("_RockColor", new Color(0.26f, 0.235f, 0.235f));
                m.SetColor("_RockDark", new Color(0.15f, 0.135f, 0.135f));
                m.SetColor("_TopColor", new Color(0.36f, 0.33f, 0.31f));
                m.SetFloat("_TopSlope", 0.8f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 0.6f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.45f);
                m.SetColor("_GlowColor", new Color(3.2f, 0.9f, 0.12f));
                m.SetFloat("_GlowHeight", LavaTop);
                m.SetFloat("_GlowFade", 0.7f);
                m.SetFloat("_Cracks", 0.8f);
                m.SetFloat("_Ambient", 0.85f);
                TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Rock, TerrainSculpt.Photos.Rock, 0.5f, 0.8f, 1f);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", 0.05f);
                m.SetFloat("_WetHeight", -10000f);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
            var mesh = new ForestMeshes(1);
            for (int i = 0; i < rocks.Count; i++)
            {
                Vector4 rock = rocks[i];
                float size = rock.w;
                float yaw = rock.z * Mathf.Deg2Rad;
                var side = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
                mesh.Boulder(0, new Vector3(rock.x, LavaTop - 0.8f + size * 0.3f, rock.y), new Vector3(size * 0.5f, size * 0.44f, size * 0.42f),
                    300 + i * 7, 0.42f, float.PositiveInfinity, 3);
                mesh.Boulder(0, new Vector3(rock.x + side.x * size * 0.48f, LavaTop - 0.4f + size * 0.1f, rock.y + side.y * size * 0.36f),
                    new Vector3(size * 0.3f, size * 0.22f, size * 0.26f), 303 + i * 7, 0.45f, float.PositiveInfinity, 3);
            }
            mesh.Place(Stage, "LakeBoulders", root, rockMaterial);
        }

        // ---- 溶岩の湖のかさぶた ----

        // 溶岩の湖の面を、冷えたかさぶたの板（暗い銀色の、少し盛り上がった板）で覆う。板の間（0.25〜0.5m）は下の溶岩が光って見える。板は
        // 3.2m ごとの点のボロノイの区画（ハレマウマウの湖の板の大きさに近い）。溶岩流が噴き出す所（柱の左右の手前）は開いた溶岩のまま
        // （小さな板が少し漂う）。柱の下には作らない。
        private static void LavaCrust(StageDecor decor, Transform root, System.Random random)
        {
            Material crust = TerrainSculpt.RockMaterial(decor, "VolcanoLavaCrust", m =>
            {
                m.SetColor("_RockColor", new Color(0.12f, 0.1f, 0.095f));
                m.SetColor("_RockDark", new Color(0.05f, 0.045f, 0.045f));
                m.SetColor("_TopColor", new Color(0.2f, 0.185f, 0.18f));
                m.SetFloat("_TopSlope", 0.75f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 0.7f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.5f);
                // 板の縁（溶岩に浸かった所）は赤く光る。
                m.SetColor("_GlowColor", new Color(4f, 1.1f, 0.15f));
                m.SetFloat("_GlowHeight", LavaTop - 0.05f);
                m.SetFloat("_GlowFade", 0.05f);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 0.8f);
                TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Rock, TerrainSculpt.Photos.Rock, 0.6f, 0.6f, 0.8f);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                // パホイホイの表面の銀色のつや。
                m.SetFloat("_Gloss", 0.25f);
                m.SetFloat("_WetHeight", -10000f);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
            const float spacing = 3.2f;
            const float minX = -70f, maxX = 70f, minZ = -15f, maxZ = 25f;
            int nx = Mathf.CeilToInt((maxX - minX) / spacing);
            int nz = Mathf.CeilToInt((maxZ - minZ) / spacing);
            var sites = new Vector2[nx, nz];
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    sites[i, j] = new Vector2(minX + (i + 0.5f + Range(random, -0.35f, 0.35f)) * spacing,
                        minZ + (j + 0.5f + Range(random, -0.35f, 0.35f)) * spacing);
                }
            }
            var mesh = new ForestMeshes(1);
            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nz; j++)
                {
                    Vector2 site = sites[i, j];
                    float ax = Mathf.Abs(site.x);
                    bool underColumns = (ax >= 33.5f && ax <= 48.5f && site.y >= -2.5f && site.y <= 12.5f) || (ax <= 6.5f && site.y >= -2.5f && site.y <= 6f);
                    bool open = ax > 6.6f && ax < 33.5f && Mathf.Abs(site.y) < 3.6f;
                    float roll = (float)random.NextDouble();
                    if (underColumns || (open && roll > 0.2f))
                    {
                        continue;
                    }
                    // ボロノイの区画（近くの点との垂直二等分線で切る）。
                    var cell = new List<Vector2>
                    {
                        site + new Vector2(-spacing * 2f, -spacing * 2f), site + new Vector2(spacing * 2f, -spacing * 2f),
                        site + new Vector2(spacing * 2f, spacing * 2f), site + new Vector2(-spacing * 2f, spacing * 2f),
                    };
                    for (int a = Mathf.Max(0, i - 2); a <= Mathf.Min(nx - 1, i + 2) && cell.Count >= 3; a++)
                    {
                        for (int b = Mathf.Max(0, j - 2); b <= Mathf.Min(nz - 1, j + 2) && cell.Count >= 3; b++)
                        {
                            if (a == i && b == j)
                            {
                                continue;
                            }
                            Vector2 other = sites[a, b];
                            Vector2 d = other - site;
                            cell = Clip(cell, d, Vector2.Dot((site + other) * 0.5f, d));
                        }
                    }
                    if (cell.Count < 3)
                    {
                        continue;
                    }
                    // 板の間の割れ目（開いた所の小さな板は大きく削る）。
                    float seam = open ? Range(random, 0.6f, 1f) : Range(random, 0.12f, 0.26f);
                    Plate(mesh, random, cell, site, seam);
                }
            }
            GameObject go = mesh.Place(Stage, "LavaCrust", root, crust);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // かさぶたの板 1 枚: 縁は溶岩の面の少し上、真ん中が少し盛り上がり、横の面は溶岩の中まで下げる。
        private static void Plate(ForestMeshes mesh, System.Random random, List<Vector2> cell, Vector2 site, float seam)
        {
            var outline = new List<Vector2>(cell.Count);
            foreach (Vector2 p in cell)
            {
                Vector2 toSite = site - p;
                float distance = toSite.magnitude;
                outline.Add(p + toSite / Mathf.Max(distance, 1e-4f) * Mathf.Min(seam, distance * 0.6f));
            }
            if (Area(outline) < 0f)
            {
                outline.Reverse();
            }
            float rim = LavaTop + 0.2f + Range(random, -0.03f, 0.05f);
            float crown = rim + Range(random, 0.04f, 0.12f);
            Vector2 center = Centroid(outline);
            int n = outline.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                mesh.Face(0, new[] { At(center, crown), At(outline[i], rim), At(outline[j], rim) }, Vector3.up);
                Vector2 edge = outline[j] - outline[i];
                var outward = new Vector3(edge.y, 0f, -edge.x).normalized;
                mesh.Face(0, new[] { At(outline[i], LavaTop - 0.3f), At(outline[j], LavaTop - 0.3f), At(outline[j], rim), At(outline[i], rim) }, outward);
            }
        }

        // ---- 形の道具 ----

        private static Vector3 At(Vector2 p, float y)
        {
            return new Vector3(p.x, y, p.y);
        }

        // 星形の面の輪（真ん中 → 輪郭 → 輪郭の最初の点。ForestMeshes.Face に渡す）。
        private static List<Vector3> Star(Vector3 center, List<Vector2> outline, float y)
        {
            var loop = new List<Vector3>(outline.Count + 2) { center };
            foreach (Vector2 p in outline)
            {
                loop.Add(At(p, y));
            }
            loop.Add(At(outline[0], y));
            return loop;
        }

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        // 格子の番号から決まるずれ（半径 amount の円の中）。
        private static Vector2 Jitter(int a, int b, float amount)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                float u = (h & 0xFFFFu) / 65535f;
                float v = (h >> 16) / 65535f;
                float angle = u * Mathf.PI * 2f;
                float r = Mathf.Sqrt(v) * amount;
                return new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
            }
        }

        // 多角形を x = limit の片側で切る（keepAbove なら x ≥ limit を残す）。
        private static List<Vector2> ClipX(List<Vector2> polygon, float limit, bool keepAbove)
        {
            return keepAbove ? Clip(polygon, new Vector2(-1f, 0f), -limit) : Clip(polygon, new Vector2(1f, 0f), limit);
        }

        // 多角形の Dot(p, normal) ≤ offset の側を残す（Sutherland–Hodgman）。
        private static List<Vector2> Clip(List<Vector2> polygon, Vector2 normal, float offset)
        {
            var result = new List<Vector2>(polygon.Count + 2);
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                float da = Vector2.Dot(a, normal) - offset;
                float db = Vector2.Dot(b, normal) - offset;
                if (da <= 0f)
                {
                    result.Add(a);
                }
                if ((da <= 0f) != (db <= 0f))
                {
                    result.Add(Vector2.Lerp(a, b, da / (da - db)));
                }
            }
            return result;
        }

        // 符号つきの面積（反時計回りなら正。x と z を平面の x と y として）。
        private static float Area(List<Vector2> polygon)
        {
            float sum = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                sum += a.x * b.y - b.x * a.y;
            }
            return sum * 0.5f;
        }

        private static Vector2 Centroid(List<Vector2> polygon)
        {
            Vector2 sum = Vector2.zero;
            foreach (Vector2 p in polygon)
            {
                sum += p;
            }
            return sum / polygon.Count;
        }

        // 凸の多角形（反時計回り）の中か。
        private static bool Inside(List<Vector2> polygon, Vector2 p)
        {
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Count];
                if ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x) < 0f)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
