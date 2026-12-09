using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// キッチン（SWEET KITCHEN）の足場と小物の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる第 8 弾。
    /// docs/16 6.28 に調べたことと出典）。台所は人の約 26 倍の大きさ（調理台の高さ 85cm が約 22m）なので、実物の寸法を 26 倍して作る。
    /// 地形の箱の見た目は外し（当たりとオレンジの縁は残る）、日本のシステムキッチンの実物の作りから作る:
    /// - 天板: 左は人工大理石（樹脂に石の粉を混ぜた白い板。細かい粒）、右はステンレスのヘアライン（シンクと一体の天板）。厚さ 4cm、
    ///   正面の角は丸く、扉より手前へ少し出る。奥は壁まで（奥行き 65cm）。
    /// - 戸棚: 扉を枠の前に重ねる作り（フルフラットの扉）。オークの突板の引き出しを 3 段（浅い・中・深い）、扉の間の 6mm の目地、
    ///   棒の取っ手（2 本の脚）、奥へ引っ込んだ巾木（台輪）、扉と同じ化粧側板。シンクの下は観音開きの扉、排水の管の下は 2 段。
    /// - コンロ: ステンレスの台にビルトインのガスコンロ（黒いガラスの天板とステンレスの縁、鋳物の五徳〈5 本の爪と外の輪〉とバーナー
    ///   と黒いキャップ、奥の小さなバーナー、グリルの排気口）、正面は黒いガラスの帯に魚焼きグリルの扉（窓と取っ手）とつまみ 4 つと点火の灯、
    ///   下はステンレスの引き出し。オーブンの下は台の戸棚。
    /// - 棚: 壁に付けたオークの板（正面の角は丸い）と、黒い鉄の三角の金具（壁の縦の板・板の下の腕・斜めの支え）。
    /// - ケーキスタンド: 白い磁器の皿 2 枚（金の縁の線）と、真ん中の真鍮の柱と飾りの玉、上の輪の取っ手。天井から鎖で吊る。柱は
    ///   遊ぶ面の奥（z 2.8）を通し、皿は円（遊ぶ面の z 0 での幅が当たりの幅になる半径）。奥の半分にカップケーキとマカロン。
    /// - まな板: ニスを塗った木の板（角の丸い四角）、上の溝と吊るす穴。ボウルの当たり（平たい板）は、ゼリーを冷やし固めるステンレスの
    ///   バット（角の丸い浅い四角の皿・巻いた縁）に、中に透けるミントのゼリー。
    /// - 排水の管の壁と天井: 管を支えるステンレスの板（正面の縁の折り返しとボルト）と、管を抱く亜鉛めっきの帯（クランプ）と吊り具。
    /// - おたまとフライ返し（アンカーの所）: ステンレスの柄と、手前を向いたおたまの器・穴のあいたフライ返しの板、上の掛ける穴と輪。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（正面は z −2.0 付近、上の面は当たりの上の面）。遊ぶ面の奥（z が 2.4 より奥）は
    /// 背景として当たりの外へ出てよい（天板と戸棚は奥の壁まで、ケーキスタンドの柱と鎖）。
    /// </summary>
    internal static class KitchenDecor
    {
        private const string Stage = "SweetKitchen";

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int Stone = 0;
        private const int Steel = 1;
        private const int Oak = 2;
        private const int Reveal = 3;
        private const int Plinth = 4;
        private const int Handle = 5;
        private const int BlackGlass = 6;
        private const int CastIron = 7;
        private const int Burner = 8;
        private const int Chrome = 9;
        private const int Porcelain = 10;
        private const int Gold = 11;
        private const int BoardWood = 12;
        private const int Galvanized = 13;
        private const int BracketBlack = 14;
        private const int ShelfOak = 15;
        private const int Cream = 16;
        private const int Berry = 17;
        private const int Liner = 18;
        private const int Pistachio = 19;
        private const int Raspberry = 20;
        private const int BoardDark = 21;
        private const int Indicator = 22;
        private const int Rubber = 23;
        private const int GrillWindow = 24;
        private const int PartCount = 25;

        // 奥の壁の手前の面、床の上の面、巾木の上の端、扉の正面と奥。
        private const float WallZ = 14.9f;
        private const float FloorY = -21f;
        private const float PlinthTop = -19.4f;
        private const float FaceFront = -2f;
        private const float FaceBack = -1.56f;
        private const float Gap = 0.16f;

        // ケーキスタンドの柱の奥行き（遊ぶ面より奥）と、皿の上の面の高さ。
        private const float StandZ = 2.8f;

        public static void Dress(StageDecor decor)
        {
            HideTerrain(decor);
            var root = new GameObject("KitchenModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor);

            var counters = new ForestMeshes(PartCount);
            var cabinets = new TerrainSculpt.BoxBatch(PartCount);
            var stove = new TerrainSculpt.BoxBatch(PartCount);
            var fittings = new TerrainSculpt.BoxBatch(PartCount);
            var round = new ForestMeshes(PartCount);

            Counters(counters);
            Cabinets(cabinets, round);
            Stove(stove, round);
            Shelves(counters, fittings);
            CakeStand(round);
            CuttingBoard(round, fittings);
            Tray(decor, round);
            DrainFrame(fittings, round);
            Utensils(round);

            counters.Place(Stage, "KitchenCounters", root, parts);
            Place(cabinets, decor, root, "KitchenCabinets", parts);
            Place(stove, decor, root, "KitchenStove", parts);
            Place(fittings, decor, root, "KitchenFittings", parts);
            round.Place(Stage, "KitchenRoundParts", root, parts);
        }

        // 地形の箱の見た目を外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。ほかの作り直したステージと同じ決まり）。トースターは KitchenStage.Toaster が自前の模型で見せる。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("キッチンの地形（Terrain）が見つからない");
            }
            foreach (Transform box in terrain.transform)
            {
                if (box.name == "Toaster")
                {
                    continue;
                }
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
                var model = new GameObject(box.name + "Model").transform;
                model.SetParent(decor.Root, false);
            }
        }

        private static void Place(TerrainSculpt.BoxBatch batch, StageDecor decor, Transform root, string name, Material[] parts)
        {
            GameObject go = batch.Place(decor, Stage, name, parts);
            go.transform.SetParent(root, false);
        }

        // ---- 天板 ----

        // 左は人工大理石、右はステンレス（シンクの左・シンクの奥・シンクの右の手前）。シンクの口（x 34〜42、奥行き z 2.1 まで）は空ける。
        private static void Counters(ForestMeshes m)
        {
            Slab(m, Stone, -48f, -26f, 1f, 2f, -2.3f, WallZ, 0.32f);
            Slab(m, Steel, 26f, 34f, 1f, 2f, -2.3f, WallZ, 0.18f);
            Slab(m, Steel, 34f, 46f, 1f, 2f, 2.15f, WallZ, 0.04f);
            Slab(m, Steel, 42f, 46.4f, 1f, 2f, -2.3f, 2.15f, 0.18f);
        }

        // 正面の角を丸めた板（x0〜x1 に伸ばす。奥の面は壁に付くので作らない）。断面は奥の上 → 手前の上 → 丸み → 正面 → 丸み → 奥の下。
        private static void Slab(ForestMeshes m, int part, float x0, float x1, float y0, float y1, float zFront, float zBack, float r)
        {
            var profile = new List<Vector2> { new Vector2(zBack, y1), new Vector2(zFront + r, y1) };
            if (r > 0f)
            {
                // 平らな面と丸みの境目は同じ点を 2 回置く（平らな面の陰をならさない）。
                profile.Add(new Vector2(zFront + r, y1));
                for (int i = 1; i <= 5; i++)
                {
                    float a = Mathf.Lerp(90f, 180f, i / 5f) * Mathf.Deg2Rad;
                    profile.Add(new Vector2(zFront + r + Mathf.Cos(a) * r, y1 - r + Mathf.Sin(a) * r));
                }
                profile.Add(profile[profile.Count - 1]);
            }
            profile.Add(new Vector2(zFront, y0 + r));
            if (r > 0f)
            {
                profile.Add(new Vector2(zFront, y0 + r));
                for (int i = 1; i <= 5; i++)
                {
                    float a = Mathf.Lerp(180f, 270f, i / 5f) * Mathf.Deg2Rad;
                    profile.Add(new Vector2(zFront + r + Mathf.Cos(a) * r, y0 + r + Mathf.Sin(a) * r));
                }
                profile.Add(profile[profile.Count - 1]);
            }
            profile.Add(new Vector2(zBack, y0));
            int n = profile.Count - 1;
            m.Grid(part, n, 1, (u, v) =>
            {
                Vector2 p = profile[Mathf.RoundToInt(u * n)];
                return new Vector3(Mathf.Lerp(x0, x1, v), p.y, p.x);
            }, false);
            foreach (float x in new[] { x0, x1 })
            {
                var loop = new List<Vector3>();
                foreach (Vector2 p in profile)
                {
                    loop.Add(new Vector3(x, p.y, p.x));
                }
                m.Face(part, loop, x == x0 ? Vector3.left : Vector3.right);
            }
        }

        // ---- 戸棚 ----

        private static void Cabinets(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            // 左の調理台の下: 2 列の引き出し 3 段。
            Carcass(b, -47f, -27f, 1f, Oak);
            Drawers(b, m, -47f, -27f, 1f, 2, new[] { 0.21f, 0.33f, 0.46f }, Oak);
            // 右: シンクの左は 1 列 3 段、シンクの下は観音開きの扉、排水の管の下は 2 段。
            Carcass(b, 27f, 34f, 1f, Oak);
            Drawers(b, m, 27f, 34f, 1f, 1, new[] { 0.21f, 0.33f, 0.46f }, Oak);
            Carcass(b, 34f, 42f, -6f, Oak);
            Doors(b, m, 34f, 42f, -6f, Oak);
            Carcass(b, 42f, 49.8f, -2.45f, Oak);
            Drawers(b, m, 42f, 49.8f, -2.45f, 1, new[] { 0.42f, 0.58f }, Oak);
            // ガラスの排水の管の奥（戸棚の中の背板。管越しに奥の壁が見えないように）。
            Box(b, 42f, 46.2f, -2.45f, 1f, 1.9f, 2.3f, Reveal);
        }

        // 戸棚の箱（化粧側板は扉と同じ面材）と、奥へ引っ込んだ巾木、扉の目地の奥に見える暗い枠。
        private static void Carcass(TerrainSculpt.BoxBatch b, float x0, float x1, float top, int face)
        {
            Box(b, x0, x1, PlinthTop, top, FaceBack + 0.06f, WallZ, face);
            Box(b, x0 + 0.04f, x1 - 0.04f, PlinthTop + 0.02f, top - 0.02f, FaceBack, FaceBack + 0.06f, Reveal);
            Box(b, x0 + 0.25f, x1 - 0.25f, FloorY, PlinthTop, -0.4f, WallZ, Plinth);
        }

        // 引き出しの面（列 columns・段の高さの割合 rows〈上から〉）と、棒の取っ手。
        private static void Drawers(TerrainSculpt.BoxBatch b, ForestMeshes m, float x0, float x1, float top, int columns, float[] rows, int face)
        {
            float width = (x1 - x0 - 0.12f - Gap * (columns - 1)) / columns;
            float height = top - 0.1f - (PlinthTop + 0.06f) - Gap * (rows.Length - 1);
            for (int c = 0; c < columns; c++)
            {
                float fx0 = x0 + 0.06f + c * (width + Gap);
                float fx1 = fx0 + width;
                float fy1 = top - 0.1f;
                foreach (float share in rows)
                {
                    float fy0 = fy1 - height * share;
                    Box(b, fx0, fx1, fy0, fy1, FaceFront, FaceBack, face);
                    float length = Mathf.Min(width * 0.55f, 5.2f);
                    BarHandle(b, m, (fx0 + fx1) * 0.5f, fy1 - Mathf.Min(1.1f, (fy1 - fy0) * 0.22f), length);
                    fy1 = fy0 - Gap;
                }
            }
        }

        // 観音開きの扉 2 枚（真ん中の近くに縦の棒の取っ手）。
        private static void Doors(TerrainSculpt.BoxBatch b, ForestMeshes m, float x0, float x1, float top, int face)
        {
            float mid = (x0 + x1) * 0.5f;
            float fy1 = top - 0.1f;
            float fy0 = PlinthTop + 0.06f;
            Box(b, x0 + 0.06f, mid - Gap * 0.5f, fy0, fy1, FaceFront, FaceBack, face);
            Box(b, mid + Gap * 0.5f, x1 - 0.06f, fy0, fy1, FaceFront, FaceBack, face);
            float y = fy1 - 4.2f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = mid + s * 0.75f;
                m.Tube(Handle, new[] { new Vector3(x, y - 2.4f, -2.42f), new Vector3(x, y + 2.4f, -2.42f) }, new[] { 0.13f }, 10, true);
                foreach (float dy in new[] { -1.9f, 1.9f })
                {
                    Box(b, x - 0.09f, x + 0.09f, y + dy - 0.09f, y + dy + 0.09f, -2.42f, FaceFront, Handle);
                }
            }
        }

        // 棒の取っ手（横。2 本の脚で扉から手前へ離す）。
        private static void BarHandle(TerrainSculpt.BoxBatch b, ForestMeshes m, float x, float y, float length)
        {
            const float z = -2.42f;
            m.Tube(Handle, new[] { new Vector3(x - length * 0.5f, y, z), new Vector3(x + length * 0.5f, y, z) }, new[] { 0.13f }, 10, true);
            foreach (float s in new[] { -1f, 1f })
            {
                float px = x + s * (length * 0.5f - 0.4f);
                Box(b, px - 0.09f, px + 0.09f, y - 0.09f, y + 0.09f, z, FaceFront, Handle);
            }
        }

        // ---- コンロ ----

        // 五徳の中心（x, z）と大きさ（手前の 2 つは遊ぶ面の上。奥の 1 つは小さい）。
        private static readonly (float X, float Z, float Size)[] Burners = { (-4.6f, 0f, 1f), (4.6f, 0f, 1f), (0f, 3.7f, 0.8f) };

        private static void Stove(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            // 台（ステンレス）と巾木、オーブンの下の台。
            Box(b, -9f, 9f, PlinthTop, -0.6f, FaceBack + 0.06f, 6.3f, Steel);
            Box(b, -8.96f, 8.96f, PlinthTop + 0.02f, -2.9f, FaceBack, FaceBack + 0.06f, Reveal);
            Box(b, -8.7f, 8.7f, FloorY, PlinthTop, -0.4f, 6.3f, Plinth);
            Box(b, -13f, 13f, PlinthTop, -5f, 6.3f, 14.4f, Steel);
            Box(b, -12.7f, 12.7f, FloorY, PlinthTop, 6.6f, 14.4f, Plinth);
            // 下の引き出し（ステンレスの面。2 列 2 段）。
            Drawers(b, m, -9f, 9f, -2.85f, 2, new[] { 0.4f, 0.6f }, Steel);

            // 正面の黒いガラスの帯と、魚焼きグリルの扉（黒いガラス・窓・取っ手）、つまみ 4 つと点火の灯。
            Box(b, -9f, 9f, -2.85f, -0.6f, FaceFront, FaceBack, BlackGlass);
            Box(b, -4f, 4f, -2.65f, -0.8f, -2.12f, FaceFront, BlackGlass);
            Box(b, -3.3f, 3.3f, -2.35f, -1.3f, -2.15f, -2.12f, GrillWindow);
            // グリルの扉のステンレスの縁（黒い帯の中で扉の形が分かるように）。
            Box(b, -4.05f, 4.05f, -2.7f, -2.62f, -2.15f, -2.1f, Steel);
            Box(b, -4.05f, 4.05f, -0.83f, -0.75f, -2.15f, -2.1f, Steel);
            Box(b, -4.05f, -3.97f, -2.7f, -0.75f, -2.15f, -2.1f, Steel);
            Box(b, 3.97f, 4.05f, -2.7f, -0.75f, -2.15f, -2.1f, Steel);
            m.Tube(Chrome, new[] { new Vector3(-3.1f, -1.02f, -2.52f), new Vector3(3.1f, -1.02f, -2.52f) }, new[] { 0.1f }, 10, true);
            foreach (float x in new[] { -2.7f, 2.7f })
            {
                Box(b, x - 0.08f, x + 0.08f, -1.1f, -0.94f, -2.52f, -2.12f, Chrome);
            }
            foreach (float x in new[] { -7.4f, -5.6f, 5.6f, 7.4f })
            {
                m.Tube(Rubber, new[] { new Vector3(x, -1.75f, FaceFront), new Vector3(x, -1.75f, -2.38f) }, new[] { 0.5f }, 16, true);
                m.Tube(Chrome, new[] { new Vector3(x, -1.75f, -2.38f), new Vector3(x, -1.75f, -2.46f) }, new[] { 0.44f }, 16, true);
                Box(b, x - 0.05f, x + 0.05f, -1.72f, -1.38f, -2.48f, -2.46f, Rubber);
            }
            foreach (float x in new[] { -6.5f, 6.5f })
            {
                Box(b, x - 0.14f, x + 0.14f, -0.98f, -0.84f, -2.03f, FaceFront, Indicator);
            }

            // 天板: 黒いガラスの板とステンレスの縁。
            Box(b, -8.85f, 8.85f, -0.6f, -0.42f, -2.15f, 6.15f, BlackGlass);
            Box(b, -9f, 9f, -0.62f, -0.3f, -2.25f, -2.05f, Steel);
            Box(b, -9f, 9f, -0.62f, -0.3f, 6.05f, 6.3f, Steel);
            Box(b, -9f, -8.82f, -0.62f, -0.3f, -2.25f, 6.3f, Steel);
            Box(b, 8.82f, 9f, -0.62f, -0.3f, -2.25f, 6.3f, Steel);
            // グリルの排気口（奥の右。黒い鋳物のふたと細い穴）。
            Box(b, 4.6f, 8.4f, -0.42f, -0.16f, 4.3f, 5.85f, CastIron);
            for (int i = 0; i < 6; i++)
            {
                float x = 5f + i * 0.6f;
                Box(b, x - 0.12f, x + 0.12f, -0.16f, -0.15f, 4.55f, 5.6f, Rubber);
            }

            // バーナーと五徳（爪の上の面が遊ぶ面の上の面 y 0）。
            foreach (var burner in Burners)
            {
                float s = burner.Size;
                var c = new Vector3(burner.X, 0f, burner.Z);
                m.Tube(Burner, new[] { c + new Vector3(0f, -0.42f, 0f), c + new Vector3(0f, -0.2f, 0f) }, new[] { 0.95f * s }, 24, true);
                m.Tube(CastIron, new[] { c + new Vector3(0f, -0.2f, 0f), c + new Vector3(0f, -0.08f, 0f) }, new[] { 0.7f * s }, 24, true);
                // 外の輪（爪より低い）。
                var ring = new List<Vector3>();
                for (int i = 0; i <= 24; i++)
                {
                    float a = i * Mathf.PI * 2f / 24f;
                    ring.Add(c + new Vector3(Mathf.Cos(a) * 2.5f * s, -0.3f, Mathf.Sin(a) * 2.5f * s));
                }
                m.Tube(CastIron, ring, new[] { 0.13f }, 8, false);
                // 5 本の爪（内の端から外の輪へ。上の面は y 0）。
                for (int k = 0; k < 5; k++)
                {
                    float yaw = 90f + k * 72f;
                    float a = yaw * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    Vector3 center = c + dir * (1.85f * s) + new Vector3(0f, -0.21f, 0f);
                    b.Add(center, new Vector3(0.24f, 0.42f, 1.3f * s), CastIron, yaw);
                }
            }
        }

        // ---- 棚 ----

        // 壁に付けたオークの板と、黒い鉄の三角の金具（2 つずつ）。
        private static void Shelves(ForestMeshes m, TerrainSculpt.BoxBatch b)
        {
            foreach ((float x0, float x1) in new[] { (-46.4f, -37.5f), (37.5f, 46.4f) })
            {
                Slab(m, ShelfOak, x0, x1, 14f, 14.6f, -2.2f, WallZ, 0.12f);
                foreach (float x in new[] { x0 + 1.3f, x1 - 1.3f })
                {
                    Box(b, x - 0.17f, x + 0.17f, 9.6f, 14f, 14.55f, WallZ, BracketBlack);
                    Box(b, x - 0.17f, x + 0.17f, 13.62f, 14f, 6.2f, 14.55f, BracketBlack, true);
                    b.Strut(new Vector3(x, 10.1f, 14.4f), new Vector3(x, 13.7f, 7.6f), 0.3f, 0.3f, BracketBlack);
                    foreach (float y in new[] { 10.4f, 12.6f })
                    {
                        Box(b, x - 0.07f, x + 0.07f, y - 0.07f, y + 0.07f, 14.48f, 14.55f, Chrome);
                    }
                }
            }
        }

        // ---- ケーキスタンド ----

        // 2 段のケーキスタンド（天井から鎖で吊る）。皿の中心は柱（z 2.8）で、遊ぶ面（z 0）を通る所の幅が当たりの幅（下の皿 ±6、上の皿 ±3）
        // になる半径。
        private static void CakeStand(ForestMeshes m)
        {
            float baseRadius = 0.12f + Mathf.Sqrt(6f * 6f + StandZ * StandZ);
            float topRadius = 0.1f + Mathf.Sqrt(3f * 3f + StandZ * StandZ);
            Plate(m, new Vector3(0f, 20f, StandZ), baseRadius, 0.6f);
            Plate(m, new Vector3(0f, 25f, StandZ), topRadius, 0.5f);
            // 真鍮の柱と飾りの玉、上の輪の取っ手。
            m.Tube(Gold, new[] { new Vector3(0f, 19.4f, StandZ), new Vector3(0f, 27.1f, StandZ) }, new[] { 0.16f }, 12, true);
            foreach ((float y, float r) in new[] { (19.4f, 0.3f), (20.88f, 0.28f), (25.76f, 0.26f), (27.05f, 0.22f) })
            {
                Lathe(m, Gold, new Vector3(0f, y, StandZ), Ball(r), 16);
            }
            var handle = new List<Vector3>();
            for (int i = 0; i <= 28; i++)
            {
                float a = i * Mathf.PI * 2f / 28f;
                handle.Add(new Vector3(Mathf.Sin(a) * 0.7f, 27.95f - Mathf.Cos(a) * 0.7f, StandZ));
            }
            m.Tube(Gold, handle, new[] { 0.1f }, 8, false);
            // 鎖（輪の取っ手から天井へ。輪の向きを交互に）。
            for (int i = 0; i < 60; i++)
            {
                float y = 29.05f + i * 0.72f;
                Link(m, new Vector3(0f, y, StandZ), i % 2 == 0);
            }
            // 奥の半分のお菓子: 下の皿にカップケーキ 3 つ、上の皿にマカロン 3 つ。
            foreach (Vector2 at in new[] { new Vector2(-3.2f, 6.1f), new Vector2(0f, 7.3f), new Vector2(3.2f, 6.1f) })
            {
                Cupcake(m, new Vector3(at.x, 20.6f, at.y), at.x == 0f);
            }
            (Vector2 At, int Color)[] macarons = { (new Vector2(-1.6f, 4.9f), Pistachio), (new Vector2(1.6f, 4.9f), Raspberry), (new Vector2(0f, 6.1f), Pistachio) };
            foreach (var macaron in macarons)
            {
                Macaron(m, new Vector3(macaron.At.x, 25.5f, macaron.At.y), macaron.Color);
            }
        }

        // 磁器の皿（上の面は平ら、縁は丸く、裏は高台から縁へ上がる）と、縁の金の線。
        private static void Plate(ForestMeshes m, Vector3 center, float radius, float thickness)
        {
            float t = thickness;
            var profile = new List<Vector2>
            {
                new Vector2(0f, t * 0.12f), new Vector2(2f, t * 0.12f), new Vector2(2.1f, 0f), new Vector2(2.4f, 0f), new Vector2(2.5f, t * 0.18f),
                new Vector2(radius - 0.12f, t * 0.55f), new Vector2(radius, t * 0.7f), new Vector2(radius, t * 0.82f), new Vector2(radius - 0.12f, t),
                new Vector2(0f, t),
            };
            Lathe(m, Porcelain, center, profile, 72);
            var rim = new List<Vector3>();
            for (int i = 0; i <= 72; i++)
            {
                float a = i * Mathf.PI * 2f / 72f;
                rim.Add(center + new Vector3(Mathf.Cos(a) * (radius + 0.01f), t * 0.76f, Mathf.Sin(a) * (radius + 0.01f)));
            }
            m.Tube(Gold, rim, new[] { 0.05f }, 6, false);
        }

        // 回転体（profile は〈半径, 高さ〉。下の真ん中から外を回って上の真ん中へ）。
        private static void Lathe(ForestMeshes m, int part, Vector3 center, IList<Vector2> profile, int sides)
        {
            int n = profile.Count - 1;
            m.Grid(part, sides, n, (u, v) =>
            {
                Vector2 p = profile[Mathf.RoundToInt(v * n)];
                float a = u * Mathf.PI * 2f;
                return center + new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x);
            }, false);
        }

        private static List<Vector2> Ball(float r)
        {
            var profile = new List<Vector2>();
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-90f, 90f, i / 8f) * Mathf.Deg2Rad;
                profile.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return profile;
        }

        // 鎖の輪 1 つ（縦に長い輪。face なら正面を向き、そうでなければ横を向く）。
        private static void Link(ForestMeshes m, Vector3 center, bool face)
        {
            var path = new List<Vector3>();
            for (int i = 0; i <= 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                float x = Mathf.Cos(a) * 0.2f;
                float y = Mathf.Sin(a) * 0.2f + (Mathf.Sin(a) >= 0f ? 0.26f : -0.26f);
                path.Add(center + (face ? new Vector3(x, y, 0f) : new Vector3(0f, y, x)));
            }
            m.Tube(Chrome, path, new[] { 0.065f }, 6, false);
        }

        // カップケーキ（紙のカップのひだ・絞ったクリームの山・いちごか、さくらんぼ）。
        private static void Cupcake(ForestMeshes m, Vector3 bottom, bool strawberry)
        {
            Lathe(m, Liner, bottom, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.85f, 0f), new Vector2(1.08f, 1.3f), new Vector2(0.95f, 1.3f) }, 20);
            var profile = new List<Vector2> { new Vector2(0f, 1.2f), new Vector2(1.12f, 1.2f) };
            for (int i = 0; i <= 10; i++)
            {
                float k = i / 10f;
                float wave = Mathf.Sin(k * Mathf.PI * 3.5f) * 0.12f * (1f - k);
                profile.Add(new Vector2(Mathf.Lerp(1.12f, 0.08f, k) + wave, 1.3f + k * 1.3f));
            }
            profile.Add(new Vector2(0f, 2.62f));
            Lathe(m, Cream, bottom, profile, 20);
            Lathe(m, Berry, bottom + new Vector3(0f, 2.75f, 0f), Ball(strawberry ? 0.36f : 0.28f), 12);
        }

        // マカロン（上下の殻と、間のクリーム）。
        private static void Macaron(ForestMeshes m, Vector3 bottom, int shell)
        {
            var lower = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.62f, 0.02f), new Vector2(0.78f, 0.15f), new Vector2(0.74f, 0.3f), new Vector2(0f, 0.3f) };
            Lathe(m, shell, bottom, lower, 20);
            Lathe(m, Cream, bottom + new Vector3(0f, 0.3f, 0f), new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.66f, 0f), new Vector2(0.68f, 0.1f), new Vector2(0.66f, 0.2f), new Vector2(0f, 0.2f) }, 20);
            var upper = new List<Vector2> { new Vector2(0f, 0.5f), new Vector2(0.74f, 0.5f), new Vector2(0.78f, 0.62f), new Vector2(0.62f, 0.82f), new Vector2(0.32f, 0.88f), new Vector2(0f, 0.9f) };
            Lathe(m, shell, bottom, upper, 20);
        }

        // ---- まな板とバット ----

        // まな板（角の丸い木の板、上の溝と吊るす穴）。
        private static void CuttingBoard(ForestMeshes m, TerrainSculpt.BoxBatch b)
        {
            RoundedPlate(m, BoardWood, new Vector2(-18f, 0f), 3f, 2f, 0.6f, 6f, 6.5f);
            // 汁を受ける溝（縁から 0.4m 内側の暗い線）と、左の端の吊るす穴。
            Box(b, -20.4f, -15.6f, 6.5f, 6.52f, -1.66f, -1.54f, BoardDark);
            Box(b, -20.4f, -15.6f, 6.5f, 6.52f, 1.54f, 1.66f, BoardDark);
            Box(b, -20.66f, -20.54f, 6.5f, 6.52f, -1.66f, 1.66f, BoardDark);
            Box(b, -15.46f, -15.34f, 6.5f, 6.52f, -1.66f, 1.66f, BoardDark);
            m.Tube(Reveal, new[] { new Vector3(-20.1f, 6.5f, 0f), new Vector3(-20.1f, 6.53f, 0f) }, new[] { 0.26f }, 16, true);
        }

        // ゼリーを冷やし固めるステンレスのバット（角の丸い浅い四角い皿・巻いた縁）と、中の透けるミントのゼリー。
        private static void Tray(StageDecor decor, ForestMeshes m)
        {
            var center = new Vector2(18f, 0f);
            const float hx = 3f;
            const float hz = 2f;
            const float corner = 0.5f;
            RoundedPlate(m, Steel, center, hx, hz, corner, 6f, 6.12f);
            List<Vector3> outer = RoundedLoop(center, hx, hz, corner, 0f);
            List<Vector3> inner = RoundedLoop(center, hx - 0.1f, hz - 0.1f, corner - 0.1f, 0f);
            Wall(m, Steel, outer, 6.12f, 6.42f, false);
            Wall(m, Steel, inner, 6.12f, 6.42f, true);
            var rim = new List<Vector3>();
            foreach (Vector3 p in RoundedLoop(center, hx - 0.05f, hz - 0.05f, corner - 0.05f, 6.42f))
            {
                rim.Add(p);
            }
            rim.Add(rim[0]);
            m.Tube(Steel, rim, new[] { 0.08f }, 8, false);
            Material jelly = decor.Transparent("TrayJelly", new Color(0.55f, 0.95f, 0.72f, 0.55f));
            jelly.SetFloat("_Smoothness", 0.9f);
            decor.Box("TrayJelly", new Vector3(center.x, 6.28f, 0f), new Vector3(hx * 2f - 0.24f, 0.32f, hz * 2f - 0.24f), jelly);
        }

        // 角の丸い四角（xz）を上から見て左回りに並べた点（最後の点は最初の点に戻らない）。
        private static List<Vector3> RoundedLoop(Vector2 center, float hx, float hz, float r, float y)
        {
            var loop = new List<Vector3>();
            (float Cx, float Cz, float Start)[] corners = { (hx - r, -hz + r, -90f), (hx - r, hz - r, 0f), (-hx + r, hz - r, 90f), (-hx + r, -hz + r, 180f) };
            foreach (var c in corners)
            {
                for (int i = 0; i <= 4; i++)
                {
                    float a = (c.Start + i * 22.5f) * Mathf.Deg2Rad;
                    loop.Add(new Vector3(center.x + c.Cx + Mathf.Cos(a) * r, y, center.y + c.Cz + Mathf.Sin(a) * r));
                }
            }
            return loop;
        }

        // 角の丸い板（上の面・下の面・まわりの面）。
        private static void RoundedPlate(ForestMeshes m, int part, Vector2 center, float hx, float hz, float r, float y0, float y1)
        {
            List<Vector3> loop = RoundedLoop(center, hx, hz, r, 0f);
            Wall(m, part, loop, y0, y1, false);
            foreach ((float y, Vector3 outward) in new[] { (y1, Vector3.up), (y0, Vector3.down) })
            {
                var face = new List<Vector3>();
                foreach (Vector3 p in loop)
                {
                    face.Add(new Vector3(p.x, y, p.z));
                }
                m.Face(part, face, outward);
            }
        }

        // まわりの面（閉じた輪 loop を y0〜y1 へ立ち上げる。inside なら内側を表に）。
        private static void Wall(ForestMeshes m, int part, List<Vector3> loop, float y0, float y1, bool inside)
        {
            int n = loop.Count;
            m.Grid(part, n, 1, (u, v) =>
            {
                Vector3 p = loop[Mathf.RoundToInt(u * n) % n];
                return new Vector3(p.x, Mathf.Lerp(y0, y1, v), p.z);
            }, inside);
        }

        // ---- 排水の管の壁と天井 ----

        // 管を支えるステンレスの板（正面の縁の折り返しとボルト）、管を抱く亜鉛めっきの帯（クランプ）と、上の管の吊り具。
        private static void DrainFrame(TerrainSculpt.BoxBatch b, ForestMeshes m)
        {
            (float X0, float X1, float Y0, float Y1)[] plates =
            {
                (46f, 46.4f, 2f, 14f), (49.4f, 49.8f, -2.4f, 18.2f), (43f, 49.8f, 17.6f, 18.2f),
            };
            foreach (var p in plates)
            {
                Box(b, p.X0, p.X1, p.Y0, p.Y1, -1.86f, 2f, Steel);
                // 正面の縁の折り返し（少し手前へ出る）と、裏の縁。
                Box(b, p.X0, p.X1, p.Y0, p.Y1, -2.04f, -1.86f, Galvanized);
                bool vertical = p.Y1 - p.Y0 > p.X1 - p.X0;
                float length = vertical ? p.Y1 - p.Y0 : p.X1 - p.X0;
                int bolts = Mathf.Max(2, Mathf.RoundToInt(length / 2.4f));
                for (int i = 0; i < bolts; i++)
                {
                    float k = (i + 0.5f) / bolts;
                    float bx = vertical ? (p.X0 + p.X1) * 0.5f : Mathf.Lerp(p.X0, p.X1, k);
                    float by = vertical ? Mathf.Lerp(p.Y0, p.Y1, k) : (p.Y0 + p.Y1) * 0.5f;
                    m.Tube(Chrome, new[] { new Vector3(bx, by, -2.04f), new Vector3(bx, by, -2.12f) }, new[] { 0.12f }, 6, true);
                }
            }
            // 縦の管（中心 x 47.9・半径 1.45）のクランプ 2 つと、両側の板への耳。
            foreach (float y in new[] { 4.6f, 9.8f })
            {
                var band = new List<Vector3>();
                for (int i = 0; i <= 32; i++)
                {
                    float a = i * Mathf.PI * 2f / 32f;
                    band.Add(new Vector3(47.9f + Mathf.Cos(a) * 1.53f, y, Mathf.Sin(a) * 1.53f));
                }
                m.Tube(Galvanized, band, new[] { 0.1f }, 6, false);
                Box(b, 46.4f, 46.5f, y - 0.25f, y + 0.25f, -0.3f, 0.3f, Galvanized);
                Box(b, 49.3f, 49.4f, y - 0.25f, y + 0.25f, -0.3f, 0.3f, Galvanized);
            }
            // 上の管（中心 y 16.1）の吊り具: 管を抱く帯と、天井の板へ上がる棒。
            var hanger = new List<Vector3>();
            for (int i = 0; i <= 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f;
                hanger.Add(new Vector3(44.6f, 16.1f + Mathf.Cos(a) * 1.53f, Mathf.Sin(a) * 1.53f));
            }
            m.Tube(Galvanized, hanger, new[] { 0.1f }, 6, false);
            m.Tube(Galvanized, new[] { new Vector3(44.6f, 17.63f, 0f), new Vector3(44.6f, 17.6f, 0f) }, new[] { 0.14f }, 8, true);
        }

        // ---- おたまとフライ返し ----

        // アンカーの所に吊るす（おたまは器が手前を向き、フライ返しは穴のあいた板）。柄の上の端に掛ける穴の輪。
        private static void Utensils(ForestMeshes m)
        {
            (Vector2 At, bool Turner)[] tools =
            {
                (new Vector2(-15f, 25f), false), (new Vector2(15f, 25f), false), (new Vector2(0f, 36f), false),
                (new Vector2(-28f, 27f), true), (new Vector2(28f, 27f), true),
            };
            const float z = 0.9f;
            foreach (var tool in tools)
            {
                float x = tool.At.x;
                float y = tool.At.y;
                float top = y + 6.6f;
                if (tool.Turner)
                {
                    // フライ返し: 少し反った板（縦の長い穴 4 本）と、柄。
                    m.Tube(Chrome, new[] { new Vector3(x, y + 1.3f, z), new Vector3(x, top - 0.6f, z) }, new[] { 0.13f, 0.11f }, 10, true);
                    var outline = new List<Vector3>
                    {
                        new Vector3(x - 0.25f, y + 1.35f, z), new Vector3(x - 0.95f, y - 1.1f, z + 0.25f), new Vector3(x - 0.95f, y - 1.6f, z + 0.3f),
                        new Vector3(x + 0.95f, y - 1.6f, z + 0.3f), new Vector3(x + 0.95f, y - 1.1f, z + 0.25f), new Vector3(x + 0.25f, y + 1.35f, z),
                    };
                    m.Face(Chrome, outline, Vector3.back);
                    m.Face(Chrome, outline, Vector3.forward);
                    for (int i = 0; i < 4; i++)
                    {
                        float sx = x - 0.6f + i * 0.4f;
                        m.Tube(Rubber, new[] { new Vector3(sx, y - 1.4f, z + 0.27f), new Vector3(sx, y - 0.6f, z + 0.22f) }, new[] { 0.07f }, 6, true);
                    }
                }
                else
                {
                    // おたま: 手前を向いた半球の器（外は磨いたステンレス）と、器の上の縁から上へ伸びる柄。
                    var bowl = new List<Vector2>();
                    for (int i = 0; i <= 8; i++)
                    {
                        float a = Mathf.Lerp(0f, 90f, i / 8f) * Mathf.Deg2Rad;
                        bowl.Add(new Vector2(Mathf.Sin(a) * 1.05f, -Mathf.Cos(a) * 1.05f));
                    }
                    var cup = new Vector3(x, y - 0.1f, z + 1.05f);
                    // 器の軸は手前（−z）向き: 回転体の高さを −z に、半径を xy に。内と外の両方を表にする（手前から内側が見える）。
                    foreach (bool flip in new[] { false, true })
                    {
                        m.Grid(Chrome, 24, bowl.Count - 1, (u, v) =>
                        {
                            Vector2 p = bowl[Mathf.RoundToInt(v * (bowl.Count - 1))];
                            float a = u * Mathf.PI * 2f;
                            return cup + new Vector3(Mathf.Cos(a) * p.x, Mathf.Sin(a) * p.x, -p.y - 1.05f);
                        }, flip);
                    }
                    m.Tube(Chrome, new[] { new Vector3(x, y + 0.95f, z), new Vector3(x, y + 1.6f, z + 0.1f), new Vector3(x, top - 0.6f, z + 0.1f) },
                        new[] { 0.13f, 0.12f, 0.11f }, 10, true);
                }
                // 柄の上の端の掛ける輪。
                var loop = new List<Vector3>();
                for (int i = 0; i <= 16; i++)
                {
                    float a = i * Mathf.PI * 2f / 16f;
                    loop.Add(new Vector3(x + Mathf.Sin(a) * 0.34f, top - Mathf.Cos(a) * 0.34f, z + 0.1f));
                }
                m.Tube(Chrome, loop, new[] { 0.08f }, 6, false);
            }
        }

        // ---- 箱の手伝い ----

        // 世界の座標の箱（範囲の向きは問わない）。
        private static void Box(TerrainSculpt.BoxBatch b, float x0, float x1, float y0, float y1, float z0, float z1, int part, bool under = false)
        {
            float xa = Mathf.Min(x0, x1);
            float xb = Mathf.Max(x0, x1);
            float ya = Mathf.Min(y0, y1);
            float yb = Mathf.Max(y0, y1);
            float za = Mathf.Min(z0, z1);
            float zb = Mathf.Max(z0, z1);
            b.Add(new Vector3((xa + xb) * 0.5f, (ya + yb) * 0.5f, (za + zb) * 0.5f), new Vector3(xb - xa, yb - ya, zb - za), part, 0f, under);
        }

        // ---- 材質（光るもののほかは Airerage/TerrainRock。写真の絵は世界の位置から投影する） ----

        private static Material[] Parts(StageDecor decor)
        {
            var parts = new Material[PartCount];
            string stone = TerrainSculpt.Photos.EngineeredStone;
            string steel = TerrainSculpt.Photos.HairlineSteel;
            string oak = TerrainSculpt.Photos.OakVeneer;
            string concrete = TerrainSculpt.Photos.Concrete;
            // 天板（人工大理石・ステンレスのヘアライン）。
            parts[Stone] = Surface(decor, "KitchenEngineeredStone", new Color(0.94f, 0.93f, 0.91f), new Color(0.84f, 0.83f, 0.81f),
                new Color(0.96f, 0.95f, 0.93f), stone, 0.1f, 0.55f, 0.65f);
            parts[Steel] = Surface(decor, "KitchenHairlineSteel", new Color(0.7f, 0.72f, 0.75f), new Color(0.55f, 0.57f, 0.6f),
                new Color(0.76f, 0.78f, 0.81f), steel, 0.08f, 0.7f, 0.85f);
            // 戸棚（オークの突板・目地の奥の枠・巾木）、取っ手。
            parts[Oak] = Surface(decor, "KitchenOakVeneer", new Color(0.62f, 0.42f, 0.3f), new Color(0.5f, 0.33f, 0.23f),
                new Color(0.66f, 0.46f, 0.33f), oak, 0.12f, 0.75f, 0.35f);
            parts[Reveal] = Surface(decor, "KitchenCabinetReveal", new Color(0.13f, 0.09f, 0.07f), new Color(0.09f, 0.06f, 0.05f),
                new Color(0.15f, 0.1f, 0.08f), oak, 0.2f, 0.3f, 0.05f);
            parts[Plinth] = Surface(decor, "KitchenPlinth", new Color(0.16f, 0.15f, 0.15f), new Color(0.11f, 0.1f, 0.1f),
                new Color(0.18f, 0.17f, 0.17f), concrete, 0.5f, 0.2f, 0.2f);
            parts[Handle] = Surface(decor, "KitchenHandle", new Color(0.82f, 0.84f, 0.86f), new Color(0.66f, 0.68f, 0.7f),
                new Color(0.88f, 0.9f, 0.92f), steel, 0.4f, 0.4f, 0.95f);
            // コンロ（黒いガラス・鋳物の五徳・バーナー・つまみ・グリルの窓・点火の灯）。
            parts[BlackGlass] = Surface(decor, "KitchenBlackGlass", new Color(0.035f, 0.035f, 0.04f), new Color(0.035f, 0.035f, 0.04f),
                new Color(0.04f, 0.04f, 0.045f), stone, 0.2f, 0f, 1f);
            parts[CastIron] = Surface(decor, "KitchenCastIron", new Color(0.07f, 0.07f, 0.075f), new Color(0.05f, 0.05f, 0.055f),
                new Color(0.09f, 0.09f, 0.095f), concrete, 1f, 0.45f, 0.3f);
            parts[Burner] = Surface(decor, "KitchenBurner", new Color(0.46f, 0.46f, 0.48f), new Color(0.34f, 0.34f, 0.36f),
                new Color(0.5f, 0.5f, 0.52f), concrete, 1f, 0.35f, 0.4f);
            parts[Chrome] = Surface(decor, "KitchenChrome", new Color(0.88f, 0.89f, 0.92f), new Color(0.7f, 0.71f, 0.74f),
                new Color(0.92f, 0.93f, 0.95f), steel, 0.5f, 0.15f, 1f);
            parts[Rubber] = Surface(decor, "KitchenKnobBlack", new Color(0.05f, 0.05f, 0.055f), new Color(0.035f, 0.035f, 0.04f),
                new Color(0.06f, 0.06f, 0.065f), concrete, 1f, 0.1f, 0.5f);
            parts[GrillWindow] = Surface(decor, "KitchenGrillWindow", new Color(0.16f, 0.08f, 0.05f), new Color(0.16f, 0.08f, 0.05f),
                new Color(0.18f, 0.09f, 0.06f), stone, 0.2f, 0f, 1f);
            parts[Indicator] = Emissive("KitchenIndicator", new Color(1f, 0.45f, 0.1f), 1.6f, decor.Folder);
            // ケーキスタンド（白い磁器・金の縁と真鍮の柱）とお菓子（クリーム・いちご・カップ・マカロン 2 色）。
            parts[Porcelain] = Surface(decor, "KitchenPorcelain", new Color(0.97f, 0.96f, 0.94f), new Color(0.86f, 0.85f, 0.83f),
                new Color(0.98f, 0.97f, 0.96f), stone, 0.2f, 0.05f, 0.9f);
            parts[Gold] = Surface(decor, "KitchenGold", new Color(0.86f, 0.66f, 0.24f), new Color(0.66f, 0.48f, 0.16f),
                new Color(0.92f, 0.74f, 0.32f), steel, 0.5f, 0.1f, 0.95f);
            parts[Cream] = Surface(decor, "KitchenCream", new Color(1f, 0.97f, 0.9f), new Color(0.92f, 0.88f, 0.8f),
                new Color(1f, 0.98f, 0.93f), concrete, 1.5f, 0.12f, 0.35f);
            parts[Berry] = Surface(decor, "KitchenStrawberry", new Color(0.82f, 0.08f, 0.1f), new Color(0.6f, 0.05f, 0.07f),
                new Color(0.88f, 0.14f, 0.14f), concrete, 2f, 0.15f, 0.8f);
            parts[Liner] = Surface(decor, "KitchenCupcakeLiner", new Color(0.95f, 0.62f, 0.72f), new Color(0.8f, 0.48f, 0.58f),
                new Color(0.97f, 0.68f, 0.76f), steel, 0.6f, 0.4f, 0.2f);
            parts[Pistachio] = Surface(decor, "KitchenMacaronPistachio", new Color(0.62f, 0.8f, 0.5f), new Color(0.5f, 0.66f, 0.4f),
                new Color(0.68f, 0.84f, 0.56f), concrete, 1.5f, 0.15f, 0.3f);
            parts[Raspberry] = Surface(decor, "KitchenMacaronRaspberry", new Color(0.95f, 0.45f, 0.62f), new Color(0.8f, 0.34f, 0.5f),
                new Color(0.97f, 0.52f, 0.68f), concrete, 1.5f, 0.15f, 0.3f);
            // まな板（ニスの木と溝）、棚の板、金具、管の帯。
            parts[BoardWood] = Surface(decor, "KitchenCuttingBoard", new Color(0.8f, 0.6f, 0.4f), new Color(0.66f, 0.48f, 0.3f),
                new Color(0.84f, 0.64f, 0.44f), TerrainSculpt.Photos.KitchenWood, 0.15f, 0.8f, 0.3f);
            parts[BoardDark] = Surface(decor, "KitchenCuttingBoardGroove", new Color(0.5f, 0.35f, 0.22f), new Color(0.4f, 0.27f, 0.17f),
                new Color(0.54f, 0.38f, 0.24f), TerrainSculpt.Photos.KitchenWood, 0.15f, 0.5f, 0.2f);
            parts[ShelfOak] = Surface(decor, "KitchenShelfOak", new Color(0.72f, 0.52f, 0.36f), new Color(0.58f, 0.41f, 0.28f),
                new Color(0.76f, 0.56f, 0.4f), oak, 0.12f, 0.75f, 0.35f);
            parts[BracketBlack] = Surface(decor, "KitchenBracket", new Color(0.09f, 0.09f, 0.1f), new Color(0.06f, 0.06f, 0.07f),
                new Color(0.11f, 0.11f, 0.12f), concrete, 1f, 0.2f, 0.5f);
            parts[Galvanized] = Surface(decor, "KitchenGalvanized", new Color(0.62f, 0.64f, 0.66f), new Color(0.48f, 0.5f, 0.52f),
                new Color(0.68f, 0.7f, 0.72f), concrete, 0.8f, 0.35f, 0.6f);
            return parts;
        }

        private static Material Surface(StageDecor decor, string name, Color color, Color dark, Color top, string photo, float scale, float strength,
            float gloss)
        {
            return TerrainSculpt.RockMaterial(decor, name, m =>
            {
                m.SetColor("_RockColor", color);
                m.SetColor("_RockDark", dark);
                m.SetColor("_TopColor", top);
                m.SetFloat("_TopSlope", 0.6f);
                m.SetFloat("_TopHeight", -1000f);
                m.SetFloat("_TopAmount", 1f);
                m.SetFloat("_Strata", 0f);
                m.SetFloat("_NoiseScale", 0.4f);
                m.SetColor("_GlowColor", Color.black);
                m.SetFloat("_GlowHeight", -1000f);
                m.SetFloat("_GlowFade", 1f);
                m.SetFloat("_Cracks", 0f);
                m.SetFloat("_Ambient", 1f);
                TerrainSculpt.ApplyPhotos(m, photo, photo, scale, strength, strength);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", gloss);
                m.SetFloat("_WetHeight", -10000f);
                m.SetColor("_WetTint", Color.white);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
            });
        }

        private static Material Emissive(string name, Color color, float intensity, string folder)
        {
            return SandboxWireSceneBuilder.LoadOrCreateShaderMaterial(name, "Airerage/Emissive", m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Intensity", intensity);
            }, folder);
        }
    }
}
