using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Blob = Airerage.Editor.Stages.ForestFoliage.Blob;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 秋の森（ForestStage）の飾り。見た目だけ（当たりは地形・動く足場・動物の仕掛け）。2026-12-02 の 2 回目の要望（見た目がポリゴンすぎる。
    /// 実際の紅葉の森とゲームの紅葉の森のステージを手本にクオリティアップ）で作り直した。手本にしたことと出典は docs/16 6.16。
    /// - 巨大な木: くりぬかれた太い幹を前で切り取った殻（ForestMeshes。根元の張り出し・幹のこぶ・樹皮の縦の筋、穴の縁は丸く巻き込んだ
    ///   樹皮〈カルス〉）。樹皮はケヤキの写真の絵（Poly Haven。CC0）。中の床は風雨にさらされた板、節の代わりはサルノコシカケ。
    /// - 樹冠: 紅葉の葉の房の絵を貼った板をたくさん重ねた、幹に釣り合う大きな塊（ForestFoliage。当たりの箱 CrownLower・CrownUpper に合わせる）。
    /// - ロープウェイ: 上下 2 本の綱を、両端の滑車（ブルホイール）で 1 つの輪にした索道。2 基の搬器は逆向きに動く（交走式）。
    /// - 地面: 落ち葉の写真の上の面と、岩の崖（左右の端と川岸）。下へ深く続く。
    /// - 奥の森: 形の式から作った紅葉の木（カエデの赤・橙、黄色の木、まだ緑の木、スギの濃い緑）を何列も。谷へ下る斜面、遠くの山、霧と光の筋。
    /// - 足もと: 散った落ち葉、茂み、苔むした岩、倒木と切り株、茸、舞い散る落ち葉。
    /// </summary>
    internal static class ForestDecor
    {
        private const string Stage = "Forest";

        // 巨大な木の幹（殻）の形。軸は x −35・z 0。外の半径 9・内の半径 6.6（当たりの壁と同じ）。前は −12° と 192° で切り取る。
        private const float TrunkX = (ForestStage.TreeLeft + ForestStage.TreeRight) * 0.5f;
        private const float OuterR = (ForestStage.TreeRight - ForestStage.TreeLeft) * 0.5f;
        private const float InnerR = OuterR - ForestStage.Wall;
        private const float FrontDeg = -12f;
        // 横の穴が開く角度の範囲（前の切り口から 48° まで）。
        private const float HoleDeg = 48f;
        // 切り口と穴の縁の巻き込んだ樹皮（管の中心の半径と太さ。穴は当たりの穴より LipGap だけ大きく開け、縁の管で覆う）。
        private const float LipR = (OuterR + InnerR) * 0.5f;
        private const float LipTube = 1.35f;
        private const float LipGap = 1.62f;
        private const float ShellBottom = -1.5f;
        private const float ShellTop = 33f;
        private const float DomeTop = 32f;

        // ロープウェイの綱は、搬器のアンカーの Hanger m 上。
        private const float Hanger = 1.4f;

        // 地面の板（左右とも、手前 z −4.5 から奥 z 40。上の面は y 0〈遊ぶ所の z ±2.4 は平ら〉）。
        private const float GroundFront = -4.5f;
        private const float GroundBack = 40f;
        private const float CliffBottom = -40f;

        public static void Decorate(StageDecor decor)
        {
            GiantTree(decor);
            GiantCrown(decor);
            Ropeway(decor);
            Ground(decor);
            Woods(decor);
            Undergrowth(decor);
            River(decor);
            OtterRock(decor);
            Mountains(decor);
            Atmosphere(decor);
            FallingLeaves(decor);
        }

        // ---- 材質 ----

        // 写真の絵の色合いも使う地面の材質（Airerage/TerrainRock の _PhotoColor）。tint は全体の色味。
        private static Material Photo(StageDecor decor, string name, Color tint, string side, Color topTint, string top, float scale, float topSlope = 0.6f,
            float photoColor = 1f, float strata = 0f)
        {
            return TerrainSculpt.RockMaterial(decor, name, m =>
            {
                m.SetColor("_RockColor", tint);
                m.SetColor("_RockDark", tint * 0.82f);
                m.SetColor("_TopColor", topTint);
                m.SetFloat("_TopSlope", topSlope);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 1f);
                m.SetFloat("_Strata", strata);
                m.SetFloat("_NoiseScale", 0.25f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 0.95f);
                TerrainSculpt.ApplyPhotos(m, side, top, scale, 1f, 0.8f);
                m.SetFloat("_PhotoColor", photoColor);
            });
        }

        private static Material Bark(StageDecor decor) => Photo(decor, "ForestBark", new Color(0.56f, 0.48f, 0.43f), TerrainSculpt.Photos.ZelkovaBark,
            new Color(0.56f, 0.48f, 0.43f), TerrainSculpt.Photos.ZelkovaBark, 0.42f, 2f);

        private static Material HollowWood(StageDecor decor) => Photo(decor, "ForestHollow", new Color(0.34f, 0.26f, 0.2f), TerrainSculpt.Photos.ZelkovaBark,
            new Color(0.4f, 0.31f, 0.24f), TerrainSculpt.Photos.ZelkovaBark, 0.5f, 2f);

        private static Material TreeBark(StageDecor decor) => Photo(decor, "ForestTreeBark", new Color(0.48f, 0.44f, 0.4f), TerrainSculpt.Photos.MapleBark,
            new Color(0.48f, 0.44f, 0.4f), TerrainSculpt.Photos.MapleBark, 0.7f, 2f);

        private static Material Planks(StageDecor decor) => Photo(decor, "ForestPlanks", new Color(0.78f, 0.66f, 0.54f), TerrainSculpt.Photos.WeatheredPlanks,
            new Color(0.78f, 0.66f, 0.54f), TerrainSculpt.Photos.WeatheredPlanks, 0.5f);

        // 地面: 上は落ち葉の写真（色合いは少し抑える）、横は暗い土色の岩（地層の縞）。
        private static Material GroundPhoto(StageDecor decor) => Photo(decor, "ForestGround", new Color(0.56f, 0.46f, 0.38f), TerrainSculpt.Photos.Rock,
            new Color(0.66f, 0.56f, 0.48f), TerrainSculpt.Photos.LeafLitter, 0.45f, 0.55f, 0.75f, 0.45f);

        private static Material MossRock(StageDecor decor) => Photo(decor, "ForestMossRock", new Color(0.58f, 0.55f, 0.5f), TerrainSculpt.Photos.Rock,
            new Color(0.46f, 0.56f, 0.32f), TerrainSculpt.Photos.Grass, 0.6f, 0.62f, 0.8f);

        // 地形の箱の見た目を外す（自前の模型で見せる。StageDressing はブロックを作らない）。模型の印として、名前 + "Model" の空の物体を置く
        // （路地裏の電柱やキッチンのトースターと同じ決まり）。
        private static void Hide(StageDecor decor, string name)
        {
            Transform box = GameObject.Find("Terrain").transform.Find(name);
            if (box == null)
            {
                return;
            }
            Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            var model = new GameObject(name + "Model").transform;
            model.SetParent(decor.Root, false);
        }

        private static void NoShadow(GameObject go)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // 写真の地面の材質（Airerage/TerrainRock）は影を落とさないので、同じ網で影だけを落とす物を重ねる（幹の影が地面と樹冠の下に落ちる）。
        private static void CastShadow(StageDecor decor, GameObject go)
        {
            var shadow = new GameObject(go.name + "Shadow");
            shadow.transform.SetParent(go.transform, false);
            Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
            shadow.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = shadow.AddComponent<MeshRenderer>();
            Material caster = decor.Lit("ForestShadowCaster", new Color(0.3f, 0.25f, 0.2f));
            var materials = new Material[mesh.subMeshCount];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = caster;
            }
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            renderer.receiveShadows = false;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- 巨大な木 ----

        // 幹の外の半径（角度 deg〈0 が右・90 が奥〉、高さ y）。根元の張り出し（板根）、ゆるい凹凸、樹皮の縦の筋。
        private static float OuterRadius(float deg, float y)
        {
            float t = deg * Mathf.Deg2Rad;
            float flare = 1.8f * Mathf.Exp(-(y - ShellBottom) / 2.4f) * (0.55f + 0.45f * Mathf.Cos(t * 5f + 0.8f));
            float lobes = 0.35f * Mathf.Sin(t * 2f) * (0.6f + 0.4f * Mathf.Sin(y * 0.13f));
            float bark = 0.22f * (TerrainSculpt.Fbm(t * 5f, y * 0.16f, 401, 4) - 0.5f) + 0.08f * TerrainSculpt.Ridged(t * 24f, y * 0.04f, 402, 2);
            float neck = -0.5f * TerrainSculpt.Smooth(30f, ShellTop, y);
            return OuterR + flare + lobes + bark + neck;
        }

        // 幹の内の半径（うろの壁。上は丸い天井でふさがる）。
        private static float InnerRadius(float deg, float y)
        {
            float t = deg * Mathf.Deg2Rad;
            float r = InnerR + 0.12f * (TerrainSculpt.Fbm(t * 4f, y * 0.2f, 403, 3) - 0.5f) + 0.05f * TerrainSculpt.Ridged(t * 18f, y * 0.06f, 404, 2);
            float dome = Mathf.Clamp01((y - 29.5f) / (DomeTop - 29.5f));
            return r * Mathf.Sqrt(Mathf.Max(0f, 1f - dome * dome));
        }

        // 殻の穴（右: 下の穴と上の穴、左: 下の穴と中ほどの穴。前の切り口から HoleDeg まで）。
        private static bool InOpening(float deg, float y)
        {
            bool right = deg < HoleDeg;
            bool left = deg > 180f - HoleDeg;
            if (!right && !left)
            {
                return false;
            }
            if (y < ForestStage.BottomHole + LipGap)
            {
                return true;
            }
            return right
                ? y > ForestStage.TopFloor - LipGap && y < ForestStage.TopHoleTop + LipGap
                : y > ForestStage.MidFloor - LipGap && y < ForestStage.MidHoleTop + LipGap;
        }

        private static Vector3 OnTrunk(float deg, float y, float radius)
        {
            float t = deg * Mathf.Deg2Rad;
            return new Vector3(TrunkX + radius * Mathf.Cos(t), y, radius * Mathf.Sin(t));
        }

        // 巨大な木のアスレチック（2026-12-02。くりぬかれた太い幹の前を切り取って中が見える形）。
        private static void GiantTree(StageDecor decor)
        {
            foreach (string name in new[] { "TrunkWestLow", "TrunkWestHigh", "TrunkEastLow", "TrunkEastHigh", "TreeCap", "KnotEast", "KnotWest", "MidFloor",
                "KnotWestHigh", "TopFloor", "BranchWest", "BranchEast" })
            {
                Hide(decor, name);
            }
            var root = new GameObject("GiantTree").transform;
            root.SetParent(decor.Root, false);
            Material bark = Bark(decor);
            Material hollow = HollowWood(decor);

            // 殻: 外の樹皮（部分 0）と、うろの内側（部分 1）。
            var shell = new ForestMeshes(2);
            const float From = FrontDeg;
            const float To = 180f - FrontDeg;
            shell.Grid(0, 100, 112, (u, v) =>
            {
                float deg = Mathf.Lerp(From, To, u);
                float y = Mathf.Lerp(ShellBottom, ShellTop, v);
                return OnTrunk(deg, y, OuterRadius(deg, y));
            }, false, (u, v) => !InOpening(Mathf.Lerp(From, To, u), Mathf.Lerp(ShellBottom, ShellTop, v)));
            shell.Grid(1, 100, 108, (u, v) =>
            {
                float deg = Mathf.Lerp(From, To, u);
                float y = Mathf.Lerp(ShellBottom, DomeTop, v);
                return OnTrunk(deg, y, InnerRadius(deg, y));
            }, true, (u, v) => !InOpening(Mathf.Lerp(From, To, u), Mathf.Lerp(ShellBottom, DomeTop, v)));
            GameObject trunk = shell.Place(Stage, "GiantTrunk", root, bark, hollow);
            CastShadow(decor, trunk);

            // 切り口と穴の縁（巻き込んだ樹皮の管）。
            var lips = new ForestMeshes(1);
            foreach (bool right in new[] { true, false })
            {
                // 太さを道に沿ってゆっくり変え（−12〜+18%）、細かいでこぼこも足す（管に見えないように）。
                int seed = right ? 405 : 406;
                lips.Tube(0, LipPath(right), new[] { LipTube }, 16, true, (i, s) => 0.3f * (TerrainSculpt.Noise(i * 0.11f, 3.7f, seed) - 0.4f)
                    + 0.08f * (TerrainSculpt.Noise(i * 0.4f, s * 0.9f, seed + 2) - 0.5f));
            }
            CastShadow(decor, lips.Place(Stage, "GiantTrunkLips", root, bark));

            // 根（奥と横へ張り出し、地面へ潜る）。前の穴はふさがない。
            var roots = new ForestMeshes(1);
            foreach (float deg in new[] { 58f, 76f, 96f, 112f, 128f, 36f, 144f })
            {
                float spread = deg < 50f || deg > 130f ? 0.75f : 1f;
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (int k = 0; k <= 8; k++)
                {
                    float f = k / 8f;
                    float r = Mathf.Lerp(OuterR - 0.6f, OuterR + 7.5f * spread, f);
                    float y = Mathf.Lerp(1.4f, -0.5f, Mathf.Pow(f, 0.7f));
                    float wobble = Mathf.Sin(f * 6f + deg) * 2.5f;
                    path.Add(OnTrunk(deg + wobble * (1f - f * 0.3f), y, r));
                    radii.Add(Mathf.Lerp(1.3f, 0.18f, f));
                }
                roots.Tube(0, path, radii, 10, true, (i, s) => 0.1f * (TerrainSculpt.Noise(i * 0.7f, s, 407) - 0.5f));
            }
            CastShadow(decor, roots.Place(Stage, "GiantRoots", root, bark));

            // 樹冠へ広がる太い枝（殻の上から外と上へ）。
            var limbs = new ForestMeshes(1);
            // 枝の先は葉の塊の中に収める（はみ出すと角のように見える）。
            foreach ((float deg, float reach, float rise) in new[] { (-6f, 4.5f, 2.2f), (24f, 3.5f, 3.8f), (62f, 3f, 4.2f), (98f, 2.5f, 4.6f), (136f, 3f, 4.2f), (166f, 3.5f, 3.8f), (190f, 4.5f, 2.2f) })
            {
                Vector3 start = OnTrunk(deg, ShellTop - 2.5f, OuterR - 1.8f);
                Vector3 mid = OnTrunk(deg, ShellTop + rise * 0.55f, OuterR + reach * 0.35f);
                Vector3 end = OnTrunk(deg, ShellTop + rise, OuterR + reach);
                end.z = Mathf.Max(end.z, -1.5f);
                mid.z = Mathf.Max(mid.z, -1f);
                limbs.Tube(0, new[] { start, mid, end }, new[] { 1.5f, 0.8f, 0.25f }, 10, true);
            }
            limbs.Place(Stage, "GiantLimbs", root, bark);

            // 中の床（板張り）と、枝のバルコニー（太い枝の上に板）。
            Material planks = Planks(decor);
            Floor(decor, root, ForestStage.TreeLeft + ForestStage.Wall, -34f, ForestStage.MidFloor, 0.7f, planks, true);
            Floor(decor, root, -36f, ForestStage.TreeRight - ForestStage.Wall, ForestStage.TopFloor, 0.7f, planks, true);
            Balconies(decor, root, bark, planks);
            Brackets(decor, root);
        }

        // 切り口と穴の縁の道（右か左）。(弧の長さ, 高さ) の折れ線の角を丸め、幹の LipR の円の上へ移す。
        private static List<Vector3> LipPath(bool right)
        {
            float front = FrontDeg * Mathf.Deg2Rad * LipR;
            float back = HoleDeg * Mathf.Deg2Rad * LipR;
            float low = ForestStage.BottomHole + LipGap;
            float holeBottom = (right ? ForestStage.TopFloor : ForestStage.MidFloor) - LipGap;
            float holeTop = (right ? ForestStage.TopHoleTop : ForestStage.MidHoleTop) + LipGap;
            var corners = new List<Vector2>
            {
                new Vector2(back, ShellBottom - 0.5f), new Vector2(back, low), new Vector2(front, low), new Vector2(front, holeBottom),
                new Vector2(back, holeBottom), new Vector2(back, holeTop), new Vector2(front, holeTop), new Vector2(front, DomeTop),
            };
            List<Vector2> smooth = Fillet(corners, 0.9f, 6, 0.3f);
            var path = new List<Vector3>(smooth.Count);
            foreach (Vector2 p in smooth)
            {
                float deg = p.x / LipR * Mathf.Rad2Deg;
                path.Add(OnTrunk(right ? deg : 180f - deg, p.y, LipR));
            }
            return path;
        }

        // 折れ線の角を半径 radius の弧で丸め、step m ごとに点を置く。
        private static List<Vector2> Fillet(List<Vector2> corners, float radius, int arcSteps, float step)
        {
            var points = new List<Vector2> { corners[0] };
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vector2 a = corners[i - 1], b = corners[i], c = corners[i + 1];
                Vector2 inDir = (b - a).normalized;
                Vector2 outDir = (c - b).normalized;
                float r = Mathf.Min(radius, Vector2.Distance(a, b) * 0.45f, Vector2.Distance(b, c) * 0.45f);
                Vector2 p0 = b - inDir * r;
                Vector2 p1 = b + outDir * r;
                AddLine(points, p0, step);
                for (int k = 1; k <= arcSteps; k++)
                {
                    float t = k / (float)arcSteps;
                    // 2 次のベジェ曲線（角を制御点にする）。
                    points.Add((1f - t) * (1f - t) * p0 + 2f * (1f - t) * t * b + t * t * p1);
                }
            }
            AddLine(points, corners[corners.Count - 1], step);
            return points;
        }

        private static void AddLine(List<Vector2> points, Vector2 to, float step)
        {
            Vector2 from = points[points.Count - 1];
            int count = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / step));
            for (int k = 1; k <= count; k++)
            {
                points.Add(Vector2.Lerp(from, to, k / (float)count));
            }
        }

        // 板の床（x0〜x1、上の面 y、厚さ thickness）。板は手前から奥へ渡し、うろの奥の壁まで届かせる（inside）。下に 2 本の根太。
        // 地形の面と同じ所に面を作らない（ちらつく）ように、板の上の面を 2cm 上げる。
        private static void Floor(StageDecor decor, Transform root, float x0, float x1, float y, float thickness, Material planks, bool inside)
        {
            float length = x1 - x0;
            int count = Mathf.Max(1, Mathf.RoundToInt(length / 0.42f));
            float top = y + 0.02f;
            float depth = Mathf.Min(0.16f, thickness - 0.07f);
            const float Front = -1.9f;
            for (int i = 0; i < count; i++)
            {
                float w = length / count;
                float x = x0 + w * (i + 0.5f);
                float dx = x - TrunkX;
                float back = inside ? Mathf.Sqrt(Mathf.Max(1f, (InnerR + 0.9f) * (InnerR + 0.9f) - dx * dx)) : 1.35f;
                float sag = (TerrainSculpt.Noise(i * 0.7f, y, 408) - 0.5f) * 0.03f;
                decor.Box("Board", root, new Vector3(x, top - depth * 0.5f + sag, (Front + back) * 0.5f), new Vector3(w - 0.035f, depth, back - Front), planks);
            }
            if (!inside)
            {
                return;
            }
            // 根太（床の下の太い角材。両端は幹の壁に差し込む）。
            foreach (float z in new[] { -0.6f, 2.6f })
            {
                decor.Box("Joist", root, new Vector3((x0 + x1) * 0.5f, top - depth - 0.24f, z), new Vector3(length + 1.4f, 0.4f, 0.34f), planks);
            }
        }

        // 枝のバルコニー（中ほどの左、上の右）: 幹から伸びる太い枝の上に板を渡し、小枝の手すり。枝は先で奥へ曲がり、葉の塊。
        private static void Balconies(StageDecor decor, Transform root, Material bark, Material planks)
        {
            var limbs = new ForestMeshes(1);
            var leaves = new List<Blob>();
            foreach ((float x0, float x1, float y, float dir) in new[] { (-49.8f, ForestStage.TreeLeft, ForestStage.MidFloor, -1f),
                (ForestStage.TreeRight, ForestStage.BalconyEnd, ForestStage.TopFloor, 1f) })
            {
                float inner = dir < 0f ? x1 : x0;
                float outer = dir < 0f ? x0 : x1;
                var path = new[]
                {
                    new Vector3(inner - dir * 3f, y - 1.05f, 0.6f), new Vector3(inner, y - 0.88f, 0.3f), new Vector3(Mathf.Lerp(inner, outer, 0.5f), y - 0.76f, 0.1f),
                    new Vector3(outer, y - 0.7f, 0f), new Vector3(outer + dir * 1.3f, y - 0.1f, 1.6f), new Vector3(outer + dir * 2.6f, y + 1.3f, 2.8f),
                    new Vector3(outer + dir * 3.6f, y + 2.8f, 3.6f),
                };
                limbs.Tube(0, path, new[] { 1.05f, 0.88f, 0.76f, 0.7f, 0.45f, 0.3f, 0.12f }, 12, true,
                    (i, s) => 0.06f * (TerrainSculpt.Noise(i * 0.8f, s * 0.7f, 409) - 0.5f));
                float lo = Mathf.Min(x0, x1);
                float hi = Mathf.Max(x0, x1);
                Floor(decor, root, lo, hi, y, 0.25f, planks, false);
                // 小枝の手すり（奥）。
                Material twig = TreeBark(decor);
                for (int k = 0; k < 4; k++)
                {
                    float x = Mathf.Lerp(lo + 0.4f, hi - 0.4f, k / 3f);
                    NoShadow(decor.Cylinder("Twig", root, new Vector3(x, y + 0.55f, 1.25f), new Vector3(0.09f, 0.55f, 0.09f), twig));
                }
                GameObject rail = decor.Cylinder("TwigRail", root, new Vector3((lo + hi) * 0.5f, y + 1.05f, 1.25f), new Vector3(0.07f, (hi - lo) * 0.5f, 0.07f), twig);
                rail.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                NoShadow(rail);
                leaves.Add(new Blob(new Vector3(outer + dir * 3.8f, y + 3.4f, 4f), new Vector3(2.6f, 2f, 2.4f), 0, 1, 2));
                leaves.Add(new Blob(new Vector3(outer + dir * 2.4f, y + 2.1f, 3.2f), new Vector3(1.6f, 1.3f, 1.6f), 0, 1));
            }
            CastShadow(decor, limbs.Place(Stage, "BalconyLimbs", root, bark));
            Material material = ForestFoliage.Material(decor, "ForestCrownLeaves", Color.white, 0.9f, 0.1f, false, true);
            ForestFoliage.Crown(decor, Stage, "BalconyLeaves", root, new Vector3(-35f, 20f, 0f), leaves, 1.4f, 1.4f, material, true);
        }

        // 節の代わりのサルノコシカケ（壁から張り出す棚のような茸。上は赤茶で縁が白っぽい、下は淡い色）。
        private static void Brackets(StageDecor decor, Transform root)
        {
            Mesh cap = ProceduralMesh.Lathe(Stage, "ForestBracket", new[]
            {
                new Vector2(0f, -0.3f), new Vector2(0.6f, -0.26f), new Vector2(0.88f, -0.2f), new Vector2(0.99f, -0.1f), new Vector2(1f, -0.02f),
                new Vector2(0.96f, 0.05f), new Vector2(0.84f, 0.11f), new Vector2(0.6f, 0.16f), new Vector2(0.3f, 0.19f), new Vector2(0f, 0.2f),
            }, 36);
            // つやのない写真の質感（URP の Lit は空を映して紫がかって見えた）。
            Material top = Photo(decor, "ForestBracketTop", new Color(0.66f, 0.4f, 0.2f), TerrainSculpt.Photos.Soil, new Color(0.66f, 0.4f, 0.2f),
                TerrainSculpt.Photos.Soil, 1.4f, 2f, 0.3f);
            Material rim = Photo(decor, "ForestBracketRim", new Color(0.95f, 0.88f, 0.72f), TerrainSculpt.Photos.Soil, new Color(0.95f, 0.88f, 0.72f),
                TerrainSculpt.Photos.Soil, 1.4f, 2f, 0.2f);
            // 右の下の棚は下の穴の上の縁の下にあるので、うろの床から生えた枯れた太い根の株に生やす。
            var snag = new ForestMeshes(1);
            snag.Tube(0, new[] { new Vector3(-29.1f, -0.4f, 1.7f), new Vector3(-29.2f, 1.8f, 1.5f), new Vector3(-29.4f, 3.7f, 1.2f) }, new[] { 0.95f, 0.75f, 0.62f }, 12, true,
                (i, s) => 0.08f * (TerrainSculpt.Noise(i, s * 0.9f, 413) - 0.5f));
            snag.Place(Stage, "BracketSnag", root, Bark(decor));
            foreach ((float wall, float side, float y) in new[] { (ForestStage.TreeRight - ForestStage.Wall, 1f, 4f), (ForestStage.TreeLeft + ForestStage.Wall, -1f, 8f),
                (ForestStage.TreeLeft + ForestStage.Wall, -1f, 16.5f) })
            {
                // 棚の中心を壁の面に置く（半分は壁に埋まる）。上の面を当たりの上の面にそろえる。
                var center = new Vector3(wall + side * 0.4f, y - 0.2f, 0.4f);
                ProceduralMesh.Place("Bracket", root, cap, center, Quaternion.identity, new Vector3(3.5f, 1f, 2.4f), top);
                NoShadow(ProceduralMesh.Place("BracketRim", root, cap, center + new Vector3(0f, -0.06f, 0f), Quaternion.identity, new Vector3(3.62f, 0.55f, 2.5f), rim));
                // 下に小さな棚を 2 つ重ねる（実際のサルノコシカケは段になって生える）。
                for (int k = 1; k <= 2; k++)
                {
                    var lower = center + new Vector3(side * -0.2f * k, -0.75f * k, 0.3f * k);
                    ProceduralMesh.Place("BracketSmall", root, cap, lower, Quaternion.Euler(0f, 0f, side * 4f), new Vector3(2.4f - 0.5f * k, 0.8f, 1.7f - 0.3f * k), top);
                }
            }
        }

        // 樹冠（2026-12-02 の 2 回目の要望: 幹に釣り合う大きさで、当たりがある）。当たりの箱（下の段 x −50〜−16・y 30〜36.5、上の段
        // x −42〜−24・y 36.5〜38.5）を葉の塊で満たし、上の面は当たりの上の面にそろえる（平らな塊を並べる）。奥へ厚く、手前は薄く。
        private static void GiantCrown(StageDecor decor)
        {
            Hide(decor, "CrownLower");
            Hide(decor, "CrownUpper");
            var blobs = new List<Blob>
            {
                // 下の段の大きな塊。
                new Blob(new Vector3(-46.8f, 33.2f, 1f), new Vector3(3.8f, 3.4f, 4.4f), 0, 1),
                new Blob(new Vector3(-41.5f, 33.6f, 1.5f), new Vector3(4.4f, 3.6f, 5.2f), 0, 1, 2),
                new Blob(new Vector3(-35f, 33.8f, 2f), new Vector3(5f, 3.6f, 5.8f), 0, 1, 3),
                new Blob(new Vector3(-28.5f, 33.6f, 1.5f), new Vector3(4.4f, 3.6f, 5.2f), 0, 1, 2),
                new Blob(new Vector3(-23.2f, 33.2f, 1f), new Vector3(3.8f, 3.4f, 4.4f), 1, 2),
                new Blob(new Vector3(-18.8f, 32.8f, 0.8f), new Vector3(3f, 3f, 3.6f), 0, 1),
                // 上の段。
                new Blob(new Vector3(-38.2f, 36.7f, 1.5f), new Vector3(4f, 2.2f, 4.4f), 0, 1, 2),
                new Blob(new Vector3(-33f, 37f, 2f), new Vector3(4.4f, 2f, 4.8f), 0, 1),
                new Blob(new Vector3(-27.8f, 36.7f, 1.5f), new Vector3(4f, 2.2f, 4.4f), 1, 2, 0),
                // 奥の厚み。
                new Blob(new Vector3(-41f, 33.5f, 6.5f), new Vector3(6f, 4f, 3.5f), 0, 1, 3),
                new Blob(new Vector3(-29f, 34f, 6.5f), new Vector3(6f, 4f, 3.5f), 1, 2, 0),
                new Blob(new Vector3(-35f, 37f, 5.5f), new Vector3(5f, 2.4f, 3f), 0, 2),
                // 下へ垂れる小さな塊。
                new Blob(new Vector3(-48.6f, 30.8f, 0.5f), new Vector3(2.4f, 1.8f, 2.8f), 0, 1),
                new Blob(new Vector3(-21f, 30.8f, 0.5f), new Vector3(2.6f, 1.8f, 2.8f), 1, 2),
                new Blob(new Vector3(-17.4f, 31f, 0.3f), new Vector3(1.8f, 1.6f, 2.4f), 0, 1),
                // 外側の下へ垂れる枝先（下の縁がまっすぐにならないように。遊ぶ面より奥）。
                new Blob(new Vector3(-49f, 29.3f, 1.8f), new Vector3(1.8f, 1.6f, 2.2f), 0, 1),
                new Blob(new Vector3(-44.6f, 29.7f, 2.6f), new Vector3(1.6f, 1.2f, 2f), 1, 2),
                new Blob(new Vector3(-20.6f, 29.5f, 2.2f), new Vector3(1.8f, 1.4f, 2.2f), 0, 2),
                new Blob(new Vector3(-16.6f, 29.9f, 1.2f), new Vector3(1.4f, 1.4f, 1.8f), 0, 1),
            };
            // 上の面をそろえる平たい塊（下の段の肩 y 36.5、上の段 y 38.5）。
            for (float x = ForestStage.CrownLeft + 1f; x <= ForestStage.CrownRight - 1f; x += 2.6f)
            {
                blobs.Add(new Blob(new Vector3(x, ForestStage.CrownMid - 1.1f, 1f), new Vector3(2.2f, 1.3f, 3.6f), 0, 1, 2));
            }
            for (float x = ForestStage.CrownTopLeft + 1f; x <= ForestStage.CrownTopRight - 1f; x += 2.4f)
            {
                blobs.Add(new Blob(new Vector3(x, ForestStage.CrownTop - 0.9f, 1.2f), new Vector3(2f, 1f, 3.4f), 0, 1, 2));
            }
            var root = new GameObject("GiantCrown").transform;
            root.SetParent(decor.Root, false);
            Material material = ForestFoliage.Material(decor, "ForestCrownLeaves", Color.white, 0.9f, 0.1f, false, true);
            ForestFoliage.Crown(decor, Stage, "GiantCrownLeaves", root, new Vector3(-35f, 34f, 0f), blobs, 1.05f, 1.7f, material, true);
        }

        // ---- ロープウェイ ----

        // 綱の輪（上の綱 A と下の綱 B を、両端の滑車で 1 つの輪にする。A は木から右へ、B は右から木へ）と、滑車の中心と半径。
        private static (List<Vector3> Loop, Vector2 TopWheel, Vector2 BottomWheel, float Radius) RopewayGeometry()
        {
            Vector2 topA = ForestStage.RopewayTopA + new Vector2(0f, Hanger);
            Vector2 bottomA = ForestStage.RopewayBottomA + new Vector2(0f, Hanger);
            Vector2 topB = topA + ForestStage.RopewayDrop;
            Vector2 dir = (bottomA - topA).normalized;
            var perp = new Vector2(-dir.y, dir.x);
            if (perp.y < 0f)
            {
                perp = -perp;
            }
            float radius = Vector2.Dot(topA - topB, perp) * 0.5f;
            Vector2 topWheel = (topA + topB) * 0.5f - dir * 1.5f;
            Vector2 bottomWheel = (bottomA + bottomA + ForestStage.RopewayDrop) * 0.5f + dir * 1.5f;
            var loop = new List<Vector3>();
            void Arc(Vector2 center, Vector2 from, Vector2 via)
            {
                // from から via の側を回って -from へ（半円）。
                for (int k = 0; k <= 24; k++)
                {
                    float t = k / 24f * Mathf.PI;
                    Vector2 p = center + (from * Mathf.Cos(t) + via * Mathf.Sin(t)) * radius;
                    loop.Add(new Vector3(p.x, p.y, 0f));
                }
            }
            Arc(topWheel, -perp, -dir);
            Arc(bottomWheel, perp, dir);
            loop.Add(loop[0]);
            return (loop, topWheel, bottomWheel, radius);
        }

        private static void Ropeway(StageDecor decor)
        {
            var root = new GameObject("Ropeway").transform;
            root.SetParent(decor.Root, false);
            Material steel = decor.Lit("RopewaySteel", new Color(0.3f, 0.34f, 0.32f));
            Material cable = decor.Lit("RopewayCable", new Color(0.16f, 0.16f, 0.17f));
            Material concrete = decor.Lit("RopewayFooting", new Color(0.58f, 0.56f, 0.52f));
            (List<Vector3> loop, Vector2 top, Vector2 bottom, float radius) = RopewayGeometry();
            var mesh = new ForestMeshes(1);
            mesh.Tube(0, loop, new[] { 0.055f }, 8, false);
            NoShadow(mesh.Place(Stage, "RopewayCable", root, cable));
            // 両端の滑車（輪・6 本の腕・軸）。
            var wheel = new ForestMeshes(1);
            foreach (Vector2 center in new[] { top, bottom })
            {
                var c = new Vector3(center.x, center.y, 0f);
                var rim = new List<Vector3>();
                for (int k = 0; k <= 40; k++)
                {
                    float t = k / 40f * Mathf.PI * 2f;
                    rim.Add(c + new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f) * (radius + 0.02f));
                }
                wheel.Tube(0, rim, new[] { 0.09f }, 8, false);
                for (int k = 0; k < 6; k++)
                {
                    float t = k / 6f * Mathf.PI * 2f;
                    wheel.Tube(0, new[] { c, c + new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f) * radius }, new[] { 0.06f }, 6, false);
                }
                // 軸（奥の支えまで）。
                wheel.Tube(0, new[] { c + new Vector3(0f, 0f, -0.25f), c + new Vector3(0f, 0f, 1.5f) }, new[] { 0.16f }, 12, true);
            }
            wheel.Place(Stage, "RopewayWheels", root, steel);
            // 上の駅: 幹から滑車の軸へ渡した鉄の梁と、上から吊る控えの綱（遊ぶ面より奥）。
            float trunkX = ForestStage.TreeRight - 0.6f;
            float beam = top.x - trunkX;
            decor.Box("TopBeam", root, new Vector3(trunkX + beam * 0.5f, top.y, 1.5f), new Vector3(beam + 0.6f, 0.4f, 0.3f), steel);
            decor.Box("TopBeamPlate", root, new Vector3(trunkX + 0.2f, top.y, 1.5f), new Vector3(0.12f, 1.4f, 1f), steel);
            var stay = new ForestMeshes(1);
            stay.Tube(0, new[] { new Vector3(trunkX, top.y + 4.2f, 1.5f), new Vector3(top.x, top.y + 0.2f, 1.5f) }, new[] { 0.045f }, 6, false);
            // 下の駅: 鉄の塔（2 本の脚・横と斜めの補強・コンクリートの基礎）。
            var legs = new ForestMeshes(1);
            var head = new Vector3(bottom.x, bottom.y + 0.3f, 1.5f);
            var footA = new Vector3(bottom.x - 2.2f, 0f, 1.5f);
            var footB = new Vector3(bottom.x + 2.2f, 0f, 1.5f);
            legs.Tube(0, new[] { footA, head }, new[] { 0.16f }, 8, false);
            legs.Tube(0, new[] { footB, head }, new[] { 0.16f }, 8, false);
            for (int k = 1; k <= 3; k++)
            {
                float f = k / 4f;
                Vector3 a = Vector3.Lerp(footA, head, f);
                Vector3 b = Vector3.Lerp(footB, head, f);
                legs.Tube(0, new[] { a, b }, new[] { 0.07f }, 6, false);
                if (k < 3)
                {
                    legs.Tube(0, new[] { a, Vector3.Lerp(footB, head, (k + 1) / 4f) }, new[] { 0.05f }, 6, false);
                }
            }
            legs.Place(Stage, "RopewayTower", root, steel);
            stay.Place(Stage, "RopewayStay", root, cable);
            foreach (Vector3 foot in new[] { footA, footB })
            {
                decor.Box("Footing", root, foot + new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.3f, 0.9f), concrete);
            }
        }

        /// <summary>
        /// ロープウェイの搬器（動く足場の見た目。ForestStage の Ropeway）。真ん中のアンカー（手前の菱形）と、黄色い滑車の塊、綱まで上る
        /// 吊り棒、綱に乗る 2 つの車輪の台車（綱の傾きに合わせる）。
        /// </summary>
        public static void RopewayCarrier(StageDecor decor, Transform visual, PlatformSpec spec)
        {
            Material steel = decor.Lit("RopewaySteel", new Color(0.3f, 0.34f, 0.32f));
            Material paint = decor.Lit("RopewayCarrierPaint", new Color(0.92f, 0.62f, 0.12f));
            Material dark = decor.Lit("RopewayCable", new Color(0.16f, 0.16f, 0.17f));
            GameObject block = decor.Cylinder("Block", visual, new Vector3(0f, 0f, 0.1f), new Vector3(0.78f, 0.2f, 0.78f), paint);
            block.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject hub = decor.Cylinder("Hub", visual, new Vector3(0f, 0f, -0.12f), new Vector3(0.3f, 0.06f, 0.3f), dark);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            decor.Cylinder("Hanger", visual, new Vector3(0f, (0.38f + Hanger - 0.12f) * 0.5f, 0.1f), new Vector3(0.09f, (Hanger - 0.5f) * 0.5f, 0.09f), steel);
            Vector2 span = ForestStage.RopewayBottomA - ForestStage.RopewayTopA;
            var trolley = new GameObject("Trolley").transform;
            trolley.SetParent(visual, false);
            trolley.localPosition = new Vector3(0f, Hanger, 0f);
            trolley.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(span.y, span.x) * Mathf.Rad2Deg);
            foreach (float z in new[] { -0.13f, 0.13f })
            {
                decor.Box("Plate", trolley, new Vector3(0f, 0.04f, z), new Vector3(0.9f, 0.34f, 0.04f), paint);
            }
            foreach (float x in new[] { -0.3f, 0.3f })
            {
                GameObject sheave = decor.Cylinder("Sheave", trolley, new Vector3(x, 0.15f, 0f), new Vector3(0.26f, 0.09f, 0.26f), steel);
                sheave.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            GameObject diamond = decor.Box("Anchor", visual, new Vector3(0f, 0f, -0.6f), new Vector3(0.6f, 0.6f, 0.3f), decor.Unlit("MovingAnchor", new Color(1f, 0.85f, 0.25f)));
            diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // ---- 地面 ----

        // 奥の地面の高さ（背景の格子と、手前の地面の板の奥の方。式を同じにして、つなぎ目をなくす）。真ん中は川、左右の崖の外は深い谷。
        private static float FieldHeight(float x, float z)
        {
            float ax = Mathf.Abs(x);
            float river = TerrainSculpt.Smooth(10f, 16f, ax);
            float h = Mathf.Lerp(-3.2f, -0.2f, river) + TerrainSculpt.Fbm(x * 0.08f, z * 0.08f, 31, 3) * 1.2f * river;
            float valley = TerrainSculpt.Smooth(50.5f, 57f, ax) * (1f - TerrainSculpt.Smooth(GroundBack, 95f, z));
            return h - valley * 42f;
        }

        // 手前の地面の板の上の面（遊ぶ所 z ±2.4 は y 0。手前の縁は丸く下がり、奥は少しずつ奥の地面の高さへ）。
        private static float GroundTop(float x, float z)
        {
            float front = TerrainSculpt.Smooth(-2.4f, GroundFront, z);
            float back = TerrainSculpt.Smooth(2.4f, 12f, z);
            float lumps = (TerrainSculpt.Fbm(x * 0.35f, z * 0.35f, 77, 3) - 0.5f) * 0.3f;
            return -0.75f * front * front + lumps * front + back * FieldHeight(x, z);
        }

        // 地面（左右の地形の箱の見た目を、写真の地面の板に差し替える）。上の面・手前の面・両端の崖（外の崖と川岸）。崖は下へ深く続く。
        private static void Ground(StageDecor decor)
        {
            Hide(decor, "GroundWest");
            Hide(decor, "GroundEast");
            var root = new GameObject("ForestGround").transform;
            root.SetParent(decor.Root, false);
            Material ground = GroundPhoto(decor);
            foreach ((string name, float x0, float x1) in new[] { ("GroundSlabWest", -50f, -10f), ("GroundSlabEast", 10f, 50f) })
            {
                var slab = new ForestMeshes(1);
                int nx = Mathf.RoundToInt((x1 - x0) / 0.8f);
                int nz = Mathf.RoundToInt((GroundBack - GroundFront) / 0.8f);
                // 上の面。
                slab.Grid(0, nx, nz, (u, v) =>
                {
                    float x = Mathf.Lerp(x0, x1, u);
                    float z = Mathf.Lerp(GroundFront, GroundBack, v);
                    return new Vector3(x, GroundTop(x, z), z);
                }, false);
                // 手前の面（下ほど細かさを減らす）。
                slab.Grid(0, nx, 26, (u, v) =>
                {
                    float x = Mathf.Lerp(x0, x1, u);
                    float topY = GroundTop(x, GroundFront);
                    float y = topY - (topY - CliffBottom) * (1f - v) * (1f - v);
                    // 大きなふくらみとくぼみ（岩と土の崖）と、細かいでこぼこ。上の縁と両端の角では 0（上の面・崖の面とつながる）。
                    float corner = Mathf.Min(TerrainSculpt.Smooth(0f, 2.5f, x - x0), TerrainSculpt.Smooth(0f, 2.5f, x1 - x)) * TerrainSculpt.Smooth(0f, 1.2f, topY - y);
                    float d = ((TerrainSculpt.Fbm(x * 0.07f, y * 0.07f, 79, 4) - 0.5f) * 2.6f + (TerrainSculpt.Fbm(x * 0.24f, y * 0.24f, 80, 3) - 0.5f) * 0.9f) * corner;
                    return new Vector3(x, y, GroundFront + d);
                }, false);
                // 両端の崖（外へだけふくらませる。遊ぶ面に岩がはみ出さないように、上の縁と手前の角では 0）。
                foreach (bool east in new[] { false, true })
                {
                    float edge = east ? x1 : x0;
                    float sign = east ? 1f : -1f;
                    int seed = east ? 81 : 83;
                    slab.Grid(0, nz, 26, (u, v) =>
                    {
                        float z = Mathf.Lerp(GroundFront, GroundBack, u);
                        float topY = GroundTop(edge, z);
                        float y = topY - (topY - CliffBottom) * (1f - v) * (1f - v);
                        float fade = TerrainSculpt.Smooth(0f, 1.2f, z - GroundFront) * TerrainSculpt.Smooth(0f, 0.8f, topY - y);
                        float d = TerrainSculpt.Fbm(z * 0.25f, y * 0.25f, seed, 4) * 0.55f * fade;
                        return new Vector3(edge + sign * d, y, z);
                    }, !east);
                }
                slab.Place(Stage, name, root, ground);
            }
        }

        // ---- 奥の森 ----

        // 木の種類（葉の房の組み合わせ）: カエデの赤・カエデの橙・黄葉・まだ緑の残る木。スギは別。
        private static readonly int[][] Species =
        {
            new[] { 0, 0, 1 }, new[] { 1, 1, 0, 2 }, new[] { 2, 2, 1 }, new[] { 0, 1, 2, 3 }, new[] { 3, 3, 2, 1 },
        };

        // 奥の森: 紅葉の木とスギを 5 列（奥ほど大きく、霧に溶ける）。木は谷の斜面にも立つ。列ごとに幹を 1 つの網、葉を 1 つの網にまとめる。
        private static void Woods(StageDecor decor)
        {
            var root = new GameObject("Woods").transform;
            root.SetParent(decor.Root, false);
            Material barkMaterial = TreeBark(decor);
            Material leaves = ForestFoliage.Material(decor, "ForestTreeLeaves", new Color(0.96f, 0.94f, 0.92f), 0.8f, 0.07f);
            Material conifer = ForestFoliage.Material(decor, "ForestConiferLeaves", new Color(0.5f, 0.62f, 0.5f), 0.25f, 0.04f);
            (float Z, float Step, float Card, float Density)[] rows = { (12f, 8f, 1.9f, 0.42f), (22f, 9f, 2.3f, 0.3f), (34f, 10f, 2.8f, 0.22f), (48f, 11f, 3.4f, 0.16f), (64f, 12f, 4f, 0.12f) };
            for (int r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                var trunks = new ForestMeshes(1);
                var deciduous = new List<Blob>();
                var cedars = new List<Blob>();
                for (float x = -140f; x < 140f; x += row.Step * decor.Range(0.75f, 1.25f))
                {
                    if (Mathf.Abs(x) < 15f)
                    {
                        // 川の上と川岸は空ける（奥へ流れる川面が見えるように）。
                        continue;
                    }
                    if (Mathf.Abs(x) > 47f && Mathf.Abs(x) < 63f && row.Z < GroundBack + 10f)
                    {
                        // 崖のすぐ外の急な斜面には立てない（地面の網が粗く、根元が浮いて見えた。2026-12-02 の指摘）。
                        continue;
                    }
                    float z = row.Z + decor.Range(-3f, 3f);
                    float px = x + decor.Range(-2f, 2f);
                    var foot = new Vector3(px, GroundAt(px, z), z);
                    float height = decor.Range(16f, 24f) * (1f + r * 0.12f);
                    if (decor.Random.NextDouble() < 0.16 + r * 0.04)
                    {
                        Cedar(decor, trunks, cedars, foot, height * 1.25f);
                    }
                    else
                    {
                        Deciduous(decor, trunks, deciduous, foot, height, Species[decor.Random.Next(Species.Length)]);
                    }
                }
                trunks.Place(Stage, $"WoodsTrunks{r}", root, barkMaterial).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                ForestFoliage.Crown(decor, Stage, $"WoodsLeaves{r}", root, new Vector3(0f, 0f, row.Z), deciduous, row.Density, row.Card, leaves, false);
                if (cedars.Count > 0)
                {
                    ForestFoliage.Crown(decor, Stage, $"WoodsCedars{r}", root, new Vector3(0f, 0f, row.Z), cedars, row.Density * 1.3f, row.Card * 0.8f, conifer, false);
                }
            }
            // 奥の地面（落ち葉の色。真ん中は川、左右の崖の外は深い谷）。手前の地面の板の下は低くして隠す。
            Material floor = TerrainSculpt.GroundMaterial(decor, "ForestFloor", new Color(0.4f, 0.28f, 0.17f), TerrainSculpt.Photos.Rock,
                new Color(0.62f, 0.38f, 0.18f), TerrainSculpt.Photos.LeafLitter, 0.2f);
            TerrainSculpt.Place(decor, Stage, "ForestFloor", new TerrainSculpt.Field(-200f, 200f, 4f, 120f, 3f, (x, z) =>
            {
                float h = FieldHeight(x, z);
                float ax = Mathf.Abs(x);
                return z < GroundBack + 1f && ax > 9.5f && ax < 50.5f ? Mathf.Min(h, -1.2f) : h;
            }), floor);
        }

        // その場所の地面の高さ（手前の地面の板の上か、奥の地面）。
        private static float GroundAt(float x, float z)
        {
            float ax = Mathf.Abs(x);
            return z < GroundBack && ax >= 10f && ax <= 50f ? GroundTop(x, z) : FieldHeight(x, z);
        }

        // 紅葉の木 1 本（少し傾いた幹、上で 3〜5 本の太い枝に分かれ、枝の先ごとに葉の塊）。
        private static void Deciduous(StageDecor decor, ForestMeshes trunks, List<Blob> blobs, Vector3 foot, float height, int[] tiles)
        {
            float radius = height * 0.021f;
            Vector3 lean = new Vector3(decor.Range(-0.1f, 0.1f), 1f, decor.Range(-0.06f, 0.06f)).normalized;
            float fork = height * decor.Range(0.36f, 0.48f);
            trunks.Tube(0, new[] { foot + Vector3.down * 2.5f, foot + lean * fork * 0.5f, foot + lean * fork, foot + lean * height * 0.7f },
                new[] { radius * 1.45f, radius, radius * 0.82f, radius * 0.4f }, 8, false);
            float crown = height * decor.Range(0.26f, 0.33f);
            Vector3 center = foot + lean * height * 0.68f;
            int branches = 3 + decor.Random.Next(3);
            float turn = decor.Range(0f, 360f);
            for (int b = 0; b < branches; b++)
            {
                float a = (turn + b * 360f / branches + decor.Range(-20f, 20f)) * Mathf.Deg2Rad;
                Vector3 start = foot + lean * (fork + decor.Range(0f, height * 0.12f));
                Vector3 end = center + new Vector3(Mathf.Cos(a) * crown * 0.8f, decor.Range(-0.15f, 0.4f) * crown, Mathf.Sin(a) * crown * 0.55f);
                Vector3 mid = Vector3.Lerp(start, end, 0.5f) + Vector3.up * crown * 0.18f;
                trunks.Tube(0, new[] { start, mid, end }, new[] { radius * 0.55f, radius * 0.36f, radius * 0.12f }, 6, false);
                blobs.Add(new Blob(end, new Vector3(crown * 0.55f, crown * 0.42f, crown * 0.5f) * decor.Range(0.85f, 1.15f), tiles));
            }
            blobs.Add(new Blob(center + Vector3.up * crown * 0.25f, new Vector3(crown * 0.75f, crown * 0.55f, crown * 0.65f), tiles));
        }

        // スギ 1 本（まっすぐな幹と、上ほど細る円錐の葉の重なり）。
        private static void Cedar(StageDecor decor, ForestMeshes trunks, List<Blob> blobs, Vector3 foot, float height)
        {
            float radius = height * 0.02f;
            trunks.Tube(0, new[] { foot + Vector3.down * 2.5f, foot + Vector3.up * height * 0.5f, foot + Vector3.up * height * 0.98f },
                new[] { radius * 1.3f, radius * 0.8f, radius * 0.15f }, 7, false);
            const int Tiers = 7;
            for (int k = 0; k < Tiers; k++)
            {
                float f = k / (float)(Tiers - 1);
                float y = height * Mathf.Lerp(0.32f, 0.93f, f);
                float r = height * 0.15f * (1f - f * 0.85f) + 0.4f;
                blobs.Add(new Blob(foot + new Vector3(decor.Range(-0.2f, 0.2f), y, decor.Range(-0.2f, 0.2f)), new Vector3(r, r * 0.5f, r), 3));
            }
        }

        // ---- 足もと ----

        // 足もとの飾り: 散った落ち葉（遊ぶ所の地面・木の中の床・バルコニー）、奥の茂み、苔むした岩、倒木と切り株、茸。
        private static void Undergrowth(StageDecor decor)
        {
            var root = new GameObject("Undergrowth").transform;
            root.SetParent(decor.Root, false);
            // 散った落ち葉（1 枚ずつの葉の絵の板を地面に寝かせる）。
            var scatter = new ForestMeshes(1) { KeepColors = true };
            (float MinX, float MaxX, float Top, float MinZ, float MaxZ, float Density)[] areas =
            {
                (-49.6f, -10.4f, 0f, -3.8f, 6f, 3.2f), (10.4f, 49.6f, 0f, -3.8f, 6f, 3.2f),
                (ForestStage.TreeLeft + ForestStage.Wall, -34f, ForestStage.MidFloor + 0.02f, -1.8f, 3f, 3f),
                (-36f, ForestStage.TreeRight - ForestStage.Wall, ForestStage.TopFloor + 0.02f, -1.8f, 3f, 3f),
            };
            foreach (var area in areas)
            {
                int count = Mathf.RoundToInt((area.MaxX - area.MinX) * (area.MaxZ - area.MinZ) * area.Density);
                for (int i = 0; i < count; i++)
                {
                    float x = decor.Range(area.MinX, area.MaxX);
                    float z = decor.Range(area.MinZ, area.MaxZ);
                    float y = (area.Top == 0f ? GroundTop(x, z) : area.Top) + decor.Range(0.015f, 0.04f);
                    float size = decor.Range(0.16f, 0.28f);
                    float spin = decor.Range(0f, Mathf.PI * 2f);
                    var right = new Vector3(Mathf.Cos(spin), decor.Range(-0.08f, 0.08f), Mathf.Sin(spin)) * size;
                    var up = new Vector3(-Mathf.Sin(spin), decor.Range(-0.08f, 0.08f), Mathf.Cos(spin)) * size;
                    int tile = decor.Random.Next(4);
                    var uv0 = new Vector2((tile % 2) * 0.5f, tile < 2 ? 0.5f : 0f);
                    float tone = decor.Range(0.75f, 1.05f);
                    scatter.Card(0, new Vector3(x, y, z), right, up, Vector3.up, uv0, new Vector2(0.5f, 0.5f), new Color(tone, tone, tone, 0.85f));
                }
            }
            Material fallen = ForestFoliage.Material(decor, "ForestFallenLeaves", new Color(0.92f, 0.88f, 0.84f), 0.3f, 0f, true);
            GameObject litter = scatter.Place(Stage, "FallenLeaves", root, fallen);
            litter.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 奥の茂み（遊ぶ所の奥 z 2.6〜6。シダとまだ緑の低い木と、紅葉した低木）。
            var shrubs = new List<Blob>();
            for (float x = -49f; x < 49f; x += decor.Range(1.6f, 3.2f))
            {
                if (Mathf.Abs(x) < 10.8f || (x > ForestStage.TreeLeft - 2f && x < ForestStage.TreeRight + 2f))
                {
                    continue;
                }
                float z = decor.Range(3f, 6f);
                float w = decor.Range(0.9f, 1.7f);
                shrubs.Add(new Blob(new Vector3(x, GroundTop(x, z) + w * 0.45f, z), new Vector3(w, w * 0.6f, w * 0.8f), decor.Random.NextDouble() < 0.55 ? new[] { 3, 3, 2 } : new[] { 0, 1, 2 }));
            }
            // 崖の上の手前の縁から垂れる草と落ち葉の茂み（遊ぶ面の高さより下に収める）と、垂れ下がる細い根。
            var hanging = new ForestMeshes(1);
            foreach ((float x0, float x1) in new[] { (-49.5f, -10.5f), (10.5f, 49.5f) })
            {
                for (float x = x0 + 0.6f; x < x1 - 0.6f; x += decor.Range(1.2f, 2.4f))
                {
                    float lip = GroundTop(x, GroundFront + 0.2f);
                    float w = decor.Range(0.7f, 1.2f);
                    shrubs.Add(new Blob(new Vector3(x, lip - 0.05f, GroundFront + 0.15f), new Vector3(w, 0.32f, 0.45f), new[] { 3, 3, 1, 2, 0 }));
                    if (decor.Random.NextDouble() < 0.55)
                    {
                        float length = decor.Range(0.8f, 2.8f);
                        var path = new List<Vector3>();
                        var radii = new List<float>();
                        for (int k = 0; k <= 6; k++)
                        {
                            float f = k / 6f;
                            path.Add(new Vector3(x + Mathf.Sin(f * 3f + x) * 0.25f, lip + 0.05f - length * f, GroundFront - 0.4f - 0.12f * Mathf.Sin(f * 2.4f)));
                            radii.Add(Mathf.Lerp(0.07f, 0.015f, f));
                        }
                        hanging.Tube(0, path, radii, 5, true);
                    }
                }
            }
            NoShadow(hanging.Place(Stage, "HangingRoots", root, TreeBark(decor)));
            Material shrubLeaves = ForestFoliage.Material(decor, "ForestShrubLeaves", new Color(0.9f, 0.9f, 0.86f), 0.7f, 0.06f);
            ForestFoliage.Crown(decor, Stage, "Shrubs", root, new Vector3(0f, 0f, 4f), shrubs, 2.2f, 0.9f, shrubLeaves, false);

            // 苔むした岩（奥・川岸・崖の上の縁の近く）。
            Material mossRock = MossRock(decor);
            var rocks = new ForestMeshes(1);
            int seed = 500;
            foreach ((float x, float z, float size) in new[] { (-47.5f, 3.6f, 1.3f), (-21f, 4.2f, 0.9f), (-13.6f, 3.4f, 1.6f), (-11.2f, 6.5f, 1.2f), (12f, 3.2f, 1.4f),
                (16f, 5.4f, 0.8f), (27f, 4.6f, 1.1f), (45f, 4f, 1.6f), (48.2f, 6.2f, 1f), (-30f, 5.8f, 0.8f) })
            {
                rocks.Boulder(0, new Vector3(x, GroundTop(x, z) + size * 0.25f, z), new Vector3(size * 1.3f, size * 0.8f, size), seed++, 0.35f);
            }
            // 崖の面から張り出す岩（外の崖と川岸）。
            foreach ((float x, float y, float z, float size) in new[] { (-50.2f, -2.5f, -2.5f, 1.4f), (-50.4f, -6f, 0.5f, 1.8f), (50.2f, -3f, -1.5f, 1.6f), (50.3f, -7f, 1.5f, 1.4f),
                (-9.8f, -3.2f, -2.8f, 1.1f), (9.8f, -3.4f, -2.6f, 1.2f) })
            {
                rocks.Boulder(0, new Vector3(x, y, z), new Vector3(size * 0.7f, size, size * 1.1f), seed++, 0.4f);
            }
            // 崖の手前の面に埋まった岩。
            foreach ((float x, float y, float size) in new[] { (-44f, -2.2f, 1.2f), (-33f, -4.5f, 1.6f), (-24f, -1.8f, 0.9f), (-15f, -3.6f, 1.3f), (14f, -2.4f, 1.1f),
                (22f, -5f, 1.7f), (31f, -1.9f, 1f), (40f, -3.8f, 1.4f), (47f, -1.6f, 0.9f) })
            {
                rocks.Boulder(0, new Vector3(x, y, GroundFront - 0.1f), new Vector3(size * 1.3f, size, size * 0.7f), seed++, 0.4f);
            }
            rocks.Place(Stage, "MossRocks", root, mossRock);

            // 倒木と切り株（トウカエデの樹皮）。
            Material treeBark = TreeBark(decor);
            var logs = new ForestMeshes(1);
            logs.Tube(0, new[] { new Vector3(33f, 0.45f, 4.6f), new Vector3(37f, 0.5f, 4.2f), new Vector3(42.5f, 0.42f, 3.6f) }, new[] { 0.55f, 0.5f, 0.44f }, 14, true,
                (i, s) => 0.05f * (TerrainSculpt.Noise(i, s, 511) - 0.5f));
            logs.Tube(0, new[] { new Vector3(-24f, 0.3f, 4.8f), new Vector3(-19.5f, 0.32f, 5.4f) }, new[] { 0.36f, 0.3f }, 12, true);
            foreach ((float x, float z, float r, float h) in new[] { (44.5f, 2.9f, 0.7f, 0.9f), (-15.5f, 3.1f, 0.55f, 0.7f), (24f, 5.2f, 0.6f, 0.5f) })
            {
                logs.Tube(0, new[] { new Vector3(x, -0.3f, z), new Vector3(x, h * 0.6f, z), new Vector3(x, h, z) }, new[] { r * 1.3f, r, r * 0.95f }, 14, true,
                    (i, s) => 0.07f * (TerrainSculpt.Noise(i * 0.5f, s * 0.8f, 512) - 0.5f));
            }
            logs.Place(Stage, "LogsAndStumps", root, treeBark);

            // 茸（倒木と切り株の根元）。
            Mesh capMesh = ProceduralMesh.Lathe(Stage, "ForestMushroomCap", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.85f, 0.02f), new Vector2(1f, 0.12f), new Vector2(0.92f, 0.32f), new Vector2(0.6f, 0.52f), new Vector2(0f, 0.6f),
            }, 24);
            Mesh stemMesh = ProceduralMesh.Lathe(Stage, "ForestMushroomStem", new[]
            {
                new Vector2(0f, 0f), new Vector2(0.22f, 0f), new Vector2(0.18f, 0.5f), new Vector2(0.16f, 1f), new Vector2(0f, 1f),
            }, 12);
            Material capColor = Photo(decor, "ForestMushroomCap", new Color(0.6f, 0.34f, 0.18f), TerrainSculpt.Photos.Soil, new Color(0.6f, 0.34f, 0.18f),
                TerrainSculpt.Photos.Soil, 2f, 2f, 0.3f);
            Material stemColor = Photo(decor, "ForestMushroomStem", new Color(0.92f, 0.86f, 0.74f), TerrainSculpt.Photos.Soil, new Color(0.92f, 0.86f, 0.74f),
                TerrainSculpt.Photos.Soil, 2f, 2f, 0.15f);
            foreach ((float x, float z) in new[] { (35.5f, 3.4f), (43.6f, 2.3f), (-16.3f, 2.6f), (-23f, 4.1f), (25f, 4.5f) })
            {
                for (int k = 0; k < 3; k++)
                {
                    float s = decor.Range(0.12f, 0.24f);
                    var p = new Vector3(x + decor.Range(-0.4f, 0.4f), GroundTop(x, z), z + decor.Range(-0.3f, 0.3f));
                    float tilt = decor.Range(-12f, 12f);
                    NoShadow(ProceduralMesh.Place("MushroomStem", root, stemMesh, p, Quaternion.Euler(0f, 0f, tilt), new Vector3(s, s * 1.4f, s), stemColor));
                    NoShadow(ProceduralMesh.Place("MushroomCap", root, capMesh, p + Quaternion.Euler(0f, 0f, tilt) * new Vector3(0f, s * 1.35f, 0f), Quaternion.Euler(0f, 0f, tilt),
                        new Vector3(s * 1.1f, s * 0.9f, s * 1.1f), capColor));
                }
            }
        }

        // ---- 川 ----

        // 奥へ続く川面と、川の両岸の苔むした岩。
        private static void River(StageDecor decor)
        {
            // 川の水は川床（崖の下の深さ）まで満たす（前は水面の厚さ 2m だけで、水中の奥に向こうの景色が見えた。2026-12-02 の指摘）。
            // 水の体は断面の材質（深いほど暗い）で、その上の面は水面の材質の板（断面の材質を上の面に使うと、水面の泡の線が白い帯に見える）。
            Material body = decor.Water("ForestRiverBody", new Color(0.3f, 0.5f, 0.42f), new Color(0.06f, 0.16f, 0.14f), true, -2.5f, true);
            decor.Box("RiverBody", new Vector3(0f, (CliffBottom - 2.6f) * 0.5f, 48f), new Vector3(22f, -2.6f - CliffBottom, 92f), body);
            Material water = decor.Water("ForestRiver", new Color(0.3f, 0.5f, 0.42f), new Color(0.06f, 0.16f, 0.14f), false, -2.5f, true);
            GameObject surface = decor.Quad("RiverSurface", new Vector3(0f, -2.5f, 48f), new Vector2(22f, 92f), water);
            surface.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var rocks = new ForestMeshes(1);
            int seed = 600;
            foreach (float side in new[] { -1f, 1f })
            {
                for (float z = 8f; z < 90f; z += decor.Range(3.5f, 7f))
                {
                    float size = decor.Range(0.9f, 2f);
                    float x = side * decor.Range(9.6f, 12f);
                    rocks.Boulder(0, new Vector3(x, -2.9f + size * 0.3f, z), new Vector3(size * 1.3f, size * 0.75f, size), seed++, 0.35f);
                }
            }
            rocks.Place(Stage, "RiverRocks", decor.Root, MossRock(decor)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // 川の中の石（カワウソが座る。水面から頭を出した、丸く削れた岩。上の面は地形の石の上の面〈y −1.8〉に平らにそろえ、上は苔）。
        private static void OtterRock(StageDecor decor)
        {
            Hide(decor, "OtterRock");
            var root = new GameObject("OtterRock").transform;
            root.SetParent(decor.Root, false);
            var rocks = new ForestMeshes(1);
            rocks.Boulder(0, new Vector3(0f, -2.75f, 0.2f), new Vector3(1.95f, 1.05f, 1.8f), 700, 0.18f, -1.8f, 3);
            rocks.Boulder(0, new Vector3(1.4f, -2.95f, -0.7f), new Vector3(0.9f, 0.6f, 0.9f), 701, 0.3f);
            rocks.Boulder(0, new Vector3(-1.5f, -3f, 1f), new Vector3(1.1f, 0.7f, 1f), 702, 0.3f);
            rocks.Place(Stage, "OtterRockStones", root, MossRock(decor));
        }

        // 夕日に染まる遠くの山（紅葉の斜面。霧に溶ける）。
        private static void Mountains(StageDecor decor)
        {
            // 日本の紅葉の山のような、丸みのある連なり（とがった岩山にしない）。色は霞んだ赤茶と黄土（遠いほど霧に溶ける）。
            Material material = TerrainSculpt.GroundMaterial(decor, "AutumnMountain", new Color(0.42f, 0.3f, 0.24f), TerrainSculpt.Photos.Rock,
                new Color(0.62f, 0.4f, 0.26f), TerrainSculpt.Photos.Grass, 0.05f);
            TerrainSculpt.Place(decor, Stage, "FarMountains", new TerrainSculpt.Field(-360f, 360f, 110f, 300f, 5f, (x, z) =>
            {
                float rise = TerrainSculpt.Smooth(110f, 190f, z);
                float hills = Mathf.Pow(TerrainSculpt.Fbm(x * 0.006f, z * 0.006f, 77, 4), 1.6f) * 110f;
                return -6f + (hills + TerrainSculpt.Fbm(x * 0.025f, z * 0.025f, 78, 3) * 8f) * rise;
            }), material);
        }

        // 森の空気（木々の列の間の、夕日に染まった薄い霧と、木の間から差す光の筋）。
        private static void Atmosphere(StageDecor decor)
        {
            var root = new GameObject("ForestAtmosphere").transform;
            root.SetParent(decor.Root, false);
            (float Z, float Density, float Seed)[] layers = { (17f, 0.32f, 1f), (29f, 0.42f, 2f), (42f, 0.5f, 3f), (58f, 0.6f, 4f) };
            foreach (var layer in layers)
            {
                Material mist = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial($"ForestMist{layer.Seed}", "Airerage/FogSheet", m =>
                {
                    m.SetColor("_Color", new Color(1f, 0.82f, 0.62f, 0.42f));
                    m.SetColor("_LowColor", new Color(0.86f, 0.7f, 0.56f, 1f));
                    m.SetFloat("_Density", layer.Density);
                    m.SetFloat("_NoiseScale", 0.04f);
                    m.SetVector("_Drift", new Vector4(0.35f, 0.02f, 0f, 0f));
                    m.SetFloat("_TopFade", 0.8f);
                    m.SetFloat("_BottomFade", 0.05f);
                    m.SetFloat("_EdgeFade", 0.08f);
                    m.SetFloat("_Seed", layer.Seed + 10f);
                }, decor.Folder);
                GameObject sheet = decor.Quad("ForestMist", root, new Vector3(0f, 4f, layer.Z), new Vector2(300f, 34f), mist);
                sheet.GetComponent<Renderer>().receiveShadows = false;
            }
            // 崖の下の方を暗くする陰のもや（崖の手前。上は透明、下ほど濃い。深い所へ続いて見える。川と崖の外は空ける）。
            Material shade = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("ForestCliffShade", "Airerage/FogSheet", m =>
            {
                m.SetColor("_Color", new Color(0.14f, 0.09f, 0.07f, 0.88f));
                m.SetColor("_LowColor", new Color(0.1f, 0.07f, 0.06f, 1f));
                m.SetFloat("_Density", 1.4f);
                m.SetFloat("_NoiseScale", 0.06f);
                m.SetVector("_Drift", new Vector4(0.15f, 0.04f, 0f, 0f));
                m.SetFloat("_TopFade", 0.95f);
                m.SetFloat("_BottomFade", 0f);
                m.SetFloat("_EdgeFade", 0.02f);
                m.SetFloat("_Seed", 21f);
            }, decor.Folder);
            foreach (float x in new[] { -30f, 30f })
            {
                GameObject sheet = decor.Quad("ForestCliffShade", root, new Vector3(x, -22f, GroundFront - 0.9f), new Vector2(40.4f, 40f), shade);
                sheet.GetComponent<Renderer>().receiveShadows = false;
            }
            // 木の間から差す光の筋（足し合わせて描く。とても薄く）。
            Material ray = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("ForestSunRay", "Airerage/CityGlow", m =>
            {
                m.SetColor("_Color", new Color(0.22f, 0.15f, 0.07f));
                m.SetFloat("_Falloff", 1.4f);
                m.SetFloat("_EdgeSoftness", 0.45f);
                m.SetFloat("_Shimmer", 0.15f);
            }, decor.Folder);
            foreach ((float x, float width, float z) in new[] { (-70f, 6f, 26f), (-52f, 9f, 40f), (34f, 7f, 30f), (62f, 10f, 46f), (88f, 6f, 34f) })
            {
                GameObject shaft = decor.Quad("ForestSunRay", root, new Vector3(x, 22f, z), new Vector2(width, 90f), ray);
                shaft.transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
            }
        }

        // 舞い散る落ち葉（1 枚ずつの葉の絵。くるくる回りながら、風に流されて落ちる）。
        private static void FallingLeaves(StageDecor decor)
        {
            var root = new GameObject("FallingLeafFx").transform;
            root.SetParent(decor.Root, false);
            Material material = ForestFoliage.Material(decor, "ForestFallingLeaves", Color.white, 0.6f, 0f, true);
            new ParticleFx
            {
                Name = "Leaves", Rate = 14f, LifetimeMin = 28f, LifetimeMax = 34f, SpeedMin = 1f, SpeedMax = 1.6f, SizeMin = 0.32f, SizeMax = 0.5f, Gravity = 0.01f,
                ConeAngle = 20f, BoxSize = new Vector3(120f, 0.1f, 16f), Spin = 260f, Turbulence = 0.9f, MaxParticles = 600,
                WorldVelocity = new Vector3(0.7f, -1.5f, 0f), CustomMaterial = material, SheetTiles = 2,
                SizeCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.04f, 1f), new Keyframe(0.92f, 1f), new Keyframe(1f, 0f)),
            }.Build(root, new Vector3(0f, 47f, 4f), Quaternion.Euler(90f, 0f, 0f), decor.Folder);
        }
    }
}
