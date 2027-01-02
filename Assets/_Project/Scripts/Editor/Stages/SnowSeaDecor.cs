using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 雪原と海（SnowSeaStage。FROST COAST）の足場の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる
    /// 第 2 弾。docs/16 6.22 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、実物の構造から作る:
    /// - 左の雪原: 流氷の寄る海の、雪をかぶった岩の海食崖（知床のような。針葉樹が立つので氷河ではなく陸地）。節理で割れた溶岩の岩が
    ///   層になって並び、上は雪の庇（雪庇）が崖の縁から張り出す。雪面の奥は風で削られた雪の畝（サスツルギ。風上の側が切り立つ）。
    ///   水際には波しぶきが凍った氷の帯（アイスフット）。崖の下の通路は海食洞（奥の壁はぬれて青く光る。つららと氷筍、床の凍った水たまり）。
    /// - 流氷（ワイヤーが刺さる）: 押し合って重なった海氷の板の積み重なり（乗り上げ。座礁した氷丘〈スタムーハ〉ほどの高さ）。
    ///   奥には押し上げられた氷のかけらの尾根（プレッシャーリッジ）。
    /// - 氷山と浮かぶ氷の棚: 氷河の氷の割れ口の面の集まり。気泡の少ない青い氷の筋、波で削られた水際のくぼみ（ウェーブカット・ノッチ）、
    ///   奥にそびえる尖塔。
    /// - 船: 氷に押しつぶされて横腹が裂けた鋼の砕氷船（フラム号のような丸い船底）。赤い塗装と、氷で塗装がはがれて錆びた水線の帯（アイス
    ///   ベルト）、肋骨の間で凹んだ外板、しぶきが凍って付いた氷（船体着氷）。裂け目から船倉の床・縦の隔壁・甲板の梁が見える。
    /// - 背景: 遠くの氷山を割れ口の面の塊に、海にはパンケーキ氷（縁の盛り上がった丸い氷）と砕けた氷のかけら。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（奥行きの z は自由。刺さる足場の正面は z −2.0 で縁に合わせ、上の面は当たりの上の面の
    /// 少し下）。遊ぶ面の奥（z が約 2.4 より奥）は背景として上へ出てよい。
    /// </summary>
    internal static class SnowSeaDecor
    {
        private const string Stage = "SnowSea";

        private const float SeaLevel = -6f;
        private const float LaneFront = -2f;

        // 左の雪原の当たり（Snowfield・SnowfieldEnd・SnowfieldBase・Ridge）。
        private const float CliffLeft = -48f;
        private const float CliffRight = -24f;
        private const float SnowTop = 6f;
        private const float CaveCeiling = 2f;
        private const float CaveFloor = -3f;
        private const float CaveLeft = -46.5f;
        private const float RidgeRight = -38f;
        private const float RidgeTop = 12f;

        /// <summary>雪面の奥の端（z）・雪庇の手前の端（z。崖の岩の正面〈−2.35〜−1.75〉より手前）・崖の岩の奥の端（z）。</summary>
        private const float SnowBack = 16f;
        private const float LipFront = -2.45f;
        private const float CliffBack = 2.6f;

        // 船（ShipHull 37〜47 × 2〜3、ShipKeel 37〜47 × 〜−1.5、ShipBow 35〜37 × 〜−1.5）。船の中心線は z 1.5、幅の半分は 3.5。
        private const float ShipCenterZ = 1.5f;
        private const float HalfBeam = 3.5f;
        private const float KeelY = -10.4f;
        private const float SternX = 46.9f;
        private const float HoldFloor = -1.5f;
        private const float HoldCeiling = 2f;
        private const float DeckY = 3f;
        private const float BulwarkTop = 4f;
        private const float HoldBack = 1.9f;
        private const float DeckUnderside = 2.25f;
        private const float MastX = 42f;
        private const float MastRadius = 0.2f;

        /// <summary>
        /// 左の雪原の雪面の高さ（遊ぶ面〈z 2.4 より手前〉は当たりの上の面 6、尾根は 12）。木と岩を置く高さにも使う。奥では尾根の
        /// 後ろが下り、風で削られた雪の畝（サスツルギ）が乗る。
        /// </summary>
        public static float SnowHeight(float x, float z)
        {
            float ridge = 6f * (1f - TerrainSculpt.Smooth(3.6f, 9f, z)) * TerrainSculpt.Smooth(2.4f, 3.6f, z) *
                          (1f - TerrainSculpt.Smooth(RidgeRight, -36.2f, x));
            return SnowTop + ridge + TerrainSculpt.Smooth(4f, 5f, z) * Sastrugi(x, z);
        }

        /// <param name="snow">雪面の材質（SnowGround）。</param>
        /// <param name="caveIcicles">洞窟の天井のつらら（x、長さ、z〈−1.5〜1.5〉）。前の飾りの乱数の値をそのまま使う。</param>
        /// <param name="farIcebergs">遠くの氷山（幅、高さ、x、z）。</param>
        public static void Dress(StageDecor decor, Material snow, IList<Vector3> caveIcicles, IList<Vector4> farIcebergs)
        {
            HideTerrain(decor);
            var root = new GameObject("SnowSeaModels").transform;
            root.SetParent(decor.Root, false);
            // 乱数は自前（decor の乱数の並びを変えると、後で置く木と雪の粒の位置が変わる）。
            var random = new System.Random(5209);
            var m = new Materials(decor);
            Coast(root, random, m, snow, caveIcicles);
            SeaIce(root, random, m);
            Glacier(root, random, m);
            Ship(root, random, m);
            Background(root, random, m, farIcebergs);
        }

        // 地形の箱の見た目をすべて外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。秋の森・火口と同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("雪原と海の地形（Terrain）が見つからない");
            }
            foreach (Transform box in terrain.transform)
            {
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
                var model = new GameObject(box.name + "Model").transform;
                model.SetParent(decor.Root, false);
            }
        }

        // ---- 材質（どれも Airerage/TerrainRock。写真の絵は世界の位置から投影する） ----

        private sealed class Materials
        {
            public readonly Material CliffRock;
            public readonly Material CaveRock;
            public readonly Material CaveIce;
            public readonly Material Rime;
            public readonly Material SeaIce;
            public readonly Material GlacierIce;
            public readonly Material BlueIce;
            public readonly Material HullTopside;
            public readonly Material HullIceBelt;
            public readonly Material HullBottom;
            public readonly Material Deck;
            public readonly Material WhitePaint;
            public readonly Material HoldShell;
            public readonly Material Glass;

            public Materials(StageDecor decor)
            {
                // 岩の海食崖（溶岩の暗い灰色）。上を向いた面（段・崖の上）に雪。高い所ほど雪が多く、水際（−6 の下）はぬれて暗い。
                CliffRock = Surface(decor, "SnowSeaCliffRock", new Color(0.36f, 0.35f, 0.36f), new Color(0.2f, 0.2f, 0.22f),
                    new Color(0.9f, 0.93f, 0.97f), TerrainSculpt.Photos.Rock, 0.45f, m =>
                    {
                        m.SetFloat("_TopSlope", 0.55f);
                        m.SetFloat("_TopHeight", 3f);
                        m.SetFloat("_Strata", 0.3f);
                        m.SetFloat("_NoiseScale", 0.35f);
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Rock, TerrainSculpt.Photos.Snow, 0.45f, 0.7f, 0.8f);
                        m.SetFloat("_Gloss", 0.12f);
                        m.SetFloat("_WetHeight", SeaLevel + 0.1f);
                        m.SetColor("_WetTint", new Color(0.55f, 0.6f, 0.65f));
                    });
                // 海食洞の奥の岩（ぬれて光り、海の照り返しで青く淡く光る。奥ほど暗い）。
                CaveRock = Surface(decor, "SnowSeaCaveRock", new Color(0.46f, 0.44f, 0.42f), new Color(0.3f, 0.29f, 0.28f),
                    new Color(0.72f, 0.82f, 0.92f), TerrainSculpt.Photos.Rock, 0.5f, m =>
                    {
                        m.SetFloat("_TopAmount", 0.6f);
                        m.SetFloat("_Strata", 0.35f);
                        m.SetFloat("_Ambient", 1.4f);
                        m.SetColor("_GlowColor", new Color(0.012f, 0.03f, 0.05f));
                        m.SetFloat("_GlowHeight", 100f);
                        m.SetFloat("_GlowFade", 1f);
                        m.SetFloat("_DirectLight", 0.35f);
                        m.SetFloat("_Gloss", 0.5f);
                        m.SetFloat("_WetHeight", 100f);
                        m.SetColor("_WetTint", new Color(0.74f, 0.74f, 0.74f));
                        m.SetVector("_DepthShade", new Vector4(-1f, CliffBack, 0.25f, 0f));
                    });
                // 洞窟の氷（床の凍った水たまり・氷筍・つらら）。透き通った青白い氷のつや。
                CaveIce = Surface(decor, "SnowSeaCaveIce", new Color(0.62f, 0.8f, 0.9f), new Color(0.42f, 0.62f, 0.78f),
                    new Color(0.75f, 0.88f, 0.96f), TerrainSculpt.Photos.Snow, 0.6f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Snow, TerrainSculpt.Photos.Snow, 0.6f, 0.2f, 0.25f);
                        m.SetColor("_GlowColor", new Color(0.04f, 0.1f, 0.16f));
                        m.SetFloat("_GlowHeight", 100f);
                        m.SetFloat("_GlowFade", 1f);
                        m.SetFloat("_DirectLight", 0.5f);
                        m.SetFloat("_Gloss", 1f);
                    });
                // しぶきの凍った氷（アイスフット・船体着氷・つらら）。白く、少しつや。
                Rime = Surface(decor, "SnowSeaRime", new Color(0.88f, 0.93f, 0.97f), new Color(0.7f, 0.8f, 0.88f),
                    new Color(0.95f, 0.97f, 1f), TerrainSculpt.Photos.Snow, 0.6f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Snow, TerrainSculpt.Photos.Snow, 0.6f, 0.5f, 0.6f);
                        m.SetFloat("_Gloss", 0.35f);
                    });
                // 海氷（流氷の板。断面は青緑がかり、層の筋。上は雪。水際はぬれて濃い）。
                SeaIce = Surface(decor, "SnowSeaSeaIce", new Color(0.8f, 0.9f, 0.92f), new Color(0.55f, 0.74f, 0.8f),
                    new Color(0.9f, 0.95f, 0.98f), TerrainSculpt.Photos.Snow, 0.5f, m =>
                    {
                        // 段の上の雪は薄く（板の段ごとに白い四角が光らないように）。
                        m.SetFloat("_TopSlope", 0.8f);
                        m.SetFloat("_TopAmount", 0.75f);
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Snow, TerrainSculpt.Photos.Snow, 0.5f, 0.35f, 0.4f);
                        m.SetFloat("_Strata", 0.55f);
                        m.SetFloat("_NoiseScale", 0.5f);
                        m.SetFloat("_Ambient", 1f);
                        m.SetFloat("_Gloss", 0.25f);
                        m.SetFloat("_WetHeight", SeaLevel + 0.15f);
                        m.SetColor("_WetTint", new Color(0.42f, 0.66f, 0.7f));
                    });
                // 氷河の氷（白っぽい青。層の筋）と、気泡の少ない青い氷。
                GlacierIce = Surface(decor, "SnowSeaGlacierIce", new Color(0.82f, 0.91f, 0.96f), new Color(0.56f, 0.73f, 0.86f),
                    new Color(0.95f, 0.97f, 1f), TerrainSculpt.Photos.Snow, 0.4f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Snow, TerrainSculpt.Photos.Snow, 0.4f, 0.3f, 0.35f);
                        m.SetFloat("_Strata", 0.4f);
                        m.SetFloat("_NoiseScale", 0.3f);
                        m.SetFloat("_Ambient", 1f);
                        m.SetFloat("_Gloss", 0.55f);
                        m.SetFloat("_WetHeight", SeaLevel + 0.2f);
                        m.SetColor("_WetTint", new Color(0.55f, 0.75f, 0.85f));
                    });
                BlueIce = Surface(decor, "SnowSeaBlueIce", new Color(0.36f, 0.64f, 0.82f), new Color(0.2f, 0.46f, 0.66f),
                    new Color(0.6f, 0.8f, 0.95f), TerrainSculpt.Photos.Snow, 0.4f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.Snow, TerrainSculpt.Photos.Snow, 0.4f, 0.15f, 0.25f);
                        m.SetFloat("_TopAmount", 0.5f);
                        m.SetFloat("_Ambient", 1f);
                        m.SetColor("_GlowColor", new Color(0.02f, 0.06f, 0.12f));
                        m.SetFloat("_GlowHeight", 100f);
                        m.SetFloat("_GlowFade", 1f);
                        m.SetFloat("_Gloss", 0.75f);
                    });
                // 船の外板: 水線より上は赤い塗装（縦の錆の筋）、水線の帯は塗装のはがれた錆びた鋼、船底は暗い赤（船底塗料）。
                HullTopside = Surface(decor, "SnowSeaHullTopside", new Color(0.3f, 0.3f, 0.3f), new Color(0.26f, 0.26f, 0.26f),
                    new Color(0.9f, 0.93f, 0.97f), TerrainSculpt.Photos.RustyPaintedMetal, 0.35f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.RustyPaintedMetal, TerrainSculpt.Photos.Snow, 0.35f, 0.9f, 0.6f);
                        m.SetFloat("_PhotoColor", 1f);
                        m.SetFloat("_TopSlope", 0.7f);
                        m.SetFloat("_Gloss", 0.25f);
                    });
                HullIceBelt = Surface(decor, "SnowSeaHullIceBelt", new Color(0.26f, 0.25f, 0.24f), new Color(0.22f, 0.21f, 0.2f),
                    new Color(0.9f, 0.93f, 0.97f), TerrainSculpt.Photos.RustyMetal, 0.4f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.RustyMetal, TerrainSculpt.Photos.Snow, 0.4f, 0.9f, 0.7f);
                        m.SetFloat("_PhotoColor", 0.75f);
                        m.SetFloat("_TopSlope", 0.7f);
                        m.SetFloat("_Gloss", 0.2f);
                        m.SetFloat("_WetHeight", SeaLevel + 0.1f);
                        m.SetColor("_WetTint", new Color(0.6f, 0.6f, 0.62f));
                    });
                HullBottom = Surface(decor, "SnowSeaHullBottom", new Color(0.13f, 0.1f, 0.1f), new Color(0.11f, 0.09f, 0.09f),
                    new Color(0.5f, 0.5f, 0.5f), TerrainSculpt.Photos.RustyPaintedMetal, 0.35f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.RustyPaintedMetal, TerrainSculpt.Photos.RustyPaintedMetal, 0.35f, 0.8f, 0.6f);
                        m.SetFloat("_PhotoColor", 0.6f);
                        m.SetFloat("_TopAmount", 0f);
                        m.SetFloat("_Gloss", 0.2f);
                    });
                // 甲板と船倉の床（縞鋼板）。甲板の上はところどころ雪（高い見張り台ほど多い）。船倉の中には積もらない。
                Deck = Surface(decor, "SnowSeaDeck", new Color(0.42f, 0.42f, 0.42f), new Color(0.3f, 0.3f, 0.3f),
                    new Color(0.92f, 0.94f, 0.98f), TerrainSculpt.Photos.MetalPlate, 0.6f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.MetalPlate, TerrainSculpt.Photos.Snow, 0.6f, 0.85f, 0.9f);
                        m.SetFloat("_PhotoColor", 0.5f);
                        m.SetFloat("_TopSlope", 0.6f);
                        m.SetFloat("_TopHeight", 4.2f);
                        m.SetFloat("_Gloss", 0.3f);
                    });
                // 白い塗装（マスト・甲板室・手すり。錆の点）。
                WhitePaint = Surface(decor, "SnowSeaWhitePaint", new Color(0.84f, 0.84f, 0.82f), new Color(0.7f, 0.7f, 0.69f),
                    new Color(0.95f, 0.97f, 1f), TerrainSculpt.Photos.RustyMetal, 0.5f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.RustyMetal, TerrainSculpt.Photos.Snow, 0.5f, 0.6f, 0.5f);
                        m.SetFloat("_PhotoColor", 0.35f);
                        m.SetFloat("_TopSlope", 0.65f);
                        m.SetFloat("_Gloss", 0.3f);
                    });
                // 船倉の中の鋼（暗い灰緑の塗装。日の光は弱い）。
                HoldShell = Surface(decor, "SnowSeaHoldShell", new Color(0.34f, 0.36f, 0.35f), new Color(0.27f, 0.29f, 0.28f),
                    new Color(0.4f, 0.42f, 0.42f), TerrainSculpt.Photos.RustyPaintedMetal, 0.4f, m =>
                    {
                        TerrainSculpt.ApplyPhotos(m, TerrainSculpt.Photos.RustyPaintedMetal, TerrainSculpt.Photos.RustyPaintedMetal, 0.4f, 0.7f, 0.6f);
                        m.SetFloat("_PhotoColor", 0.25f);
                        m.SetFloat("_TopAmount", 0f);
                        m.SetFloat("_Ambient", 1f);
                        m.SetFloat("_DirectLight", 0.5f);
                        m.SetFloat("_Gloss", 0.2f);
                    });
                Glass = Surface(decor, "SnowSeaGlass", new Color(0.08f, 0.12f, 0.16f), new Color(0.06f, 0.09f, 0.12f),
                    new Color(0.08f, 0.12f, 0.16f), TerrainSculpt.Photos.Concrete, 1f, m =>
                    {
                        m.SetFloat("_TexStrength", 0f);
                        m.SetFloat("_NormalStrength", 0f);
                        m.SetFloat("_TopAmount", 0f);
                        m.SetFloat("_Gloss", 1f);
                    });
            }

            private static Material Surface(StageDecor decor, string name, Color color, Color dark, Color top, string photo, float scale,
                Action<Material> extra)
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
                    m.SetFloat("_GlowHeight", 0f);
                    m.SetFloat("_GlowFade", 1f);
                    m.SetFloat("_Cracks", 0f);
                    m.SetFloat("_Ambient", 0.9f);
                    TerrainSculpt.ApplyPhotos(m, photo, photo, scale, 0.6f, 0.6f);
                    m.SetFloat("_PhotoColor", 0f);
                    m.SetFloat("_DirectLight", 1f);
                    m.SetFloat("_PointLights", 0f);
                    m.SetFloat("_Gloss", 0f);
                    m.SetFloat("_WetHeight", -10000f);
                    m.SetColor("_WetTint", Color.white);
                    m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
                    extra(m);
                });
            }
        }

        // ---- 割れ口の面の塊（凸の多面体を平面で切っていく。岩の塊・氷の板・氷山・船の部材） ----

        private sealed class Hull
        {
            private readonly List<List<Vector3>> _faces = new List<List<Vector3>>();
            private readonly List<Vector3> _normals = new List<Vector3>();

            public static Hull Box(Vector3 min, Vector3 max)
            {
                var h = new Hull();
                Vector3 a = min, b = max;
                h.Add(Vector3.left, new Vector3(a.x, a.y, a.z), new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, a.y, b.z));
                h.Add(Vector3.right, new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z));
                h.Add(Vector3.down, new Vector3(a.x, a.y, a.z), new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, a.y, a.z));
                h.Add(Vector3.up, new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z));
                h.Add(Vector3.back, new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z));
                h.Add(Vector3.forward, new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, a.y, b.z));
                return h;
            }

            private void Add(Vector3 normal, params Vector3[] loop)
            {
                _faces.Add(new List<Vector3>(loop));
                _normals.Add(normal);
            }

            /// <summary>Dot(n, p) ≤ d の側を残す（切り口は新しい面。n は長さ 1）。</summary>
            public void Cut(Vector3 n, float d)
            {
                var cap = new List<Vector3>();
                for (int f = _faces.Count - 1; f >= 0; f--)
                {
                    List<Vector3> polygon = _faces[f];
                    var kept = new List<Vector3>(polygon.Count + 2);
                    for (int i = 0; i < polygon.Count; i++)
                    {
                        Vector3 p = polygon[i];
                        Vector3 q = polygon[(i + 1) % polygon.Count];
                        float dp = Vector3.Dot(n, p) - d;
                        float dq = Vector3.Dot(n, q) - d;
                        if (dp <= 0f)
                        {
                            kept.Add(p);
                        }
                        if ((dp <= 0f) != (dq <= 0f))
                        {
                            Vector3 x = Vector3.Lerp(p, q, dp / (dp - dq));
                            kept.Add(x);
                            cap.Add(x);
                        }
                    }
                    if (kept.Count >= 3)
                    {
                        _faces[f] = kept;
                    }
                    else
                    {
                        _faces.RemoveAt(f);
                        _normals.RemoveAt(f);
                    }
                }
                var unique = new List<Vector3>();
                foreach (Vector3 p in cap)
                {
                    if (!unique.Exists(u => (u - p).sqrMagnitude < 1e-8f))
                    {
                        unique.Add(p);
                    }
                }
                if (unique.Count < 3)
                {
                    return;
                }
                Vector3 center = Vector3.zero;
                foreach (Vector3 p in unique)
                {
                    center += p;
                }
                center /= unique.Count;
                Vector3 axisU = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 axisV = Vector3.Cross(n, axisU);
                unique.Sort((p, q) =>
                    Mathf.Atan2(Vector3.Dot(p - center, axisV), Vector3.Dot(p - center, axisU))
                        .CompareTo(Mathf.Atan2(Vector3.Dot(q - center, axisV), Vector3.Dot(q - center, axisU))));
                _faces.Add(unique);
                _normals.Add(n);
            }

            public float Support(Vector3 n)
            {
                float best = float.NegativeInfinity;
                foreach (List<Vector3> face in _faces)
                {
                    foreach (Vector3 p in face)
                    {
                        best = Mathf.Max(best, Vector3.Dot(n, p));
                    }
                }
                return best;
            }

            /// <summary>n の向きの端から depth だけ削る（角・稜の欠け、割れ口の面）。</summary>
            public void Chip(Vector3 n, float depth)
            {
                n.Normalize();
                Cut(n, Support(n) - depth);
            }

            public void Transform(Matrix4x4 matrix)
            {
                for (int f = 0; f < _faces.Count; f++)
                {
                    List<Vector3> face = _faces[f];
                    for (int i = 0; i < face.Count; i++)
                    {
                        face[i] = matrix.MultiplyPoint3x4(face[i]);
                    }
                    _normals[f] = matrix.MultiplyVector(_normals[f]).normalized;
                }
            }

            /// <summary>面ごとに部分を選んで網へ（part は面の真ん中と法線から部分の番号を返す。負なら作らない）。</summary>
            public void Emit(ForestMeshes mesh, Func<Vector3, Vector3, int> part)
            {
                for (int f = 0; f < _faces.Count; f++)
                {
                    List<Vector3> face = _faces[f];
                    Vector3 center = Vector3.zero;
                    foreach (Vector3 p in face)
                    {
                        center += p;
                    }
                    center /= face.Count;
                    int submesh = part(center, _normals[f]);
                    if (submesh >= 0)
                    {
                        mesh.Face(submesh, face, _normals[f]);
                    }
                }
            }

            public void Emit(ForestMeshes mesh, int submesh)
            {
                Emit(mesh, (c, n) => submesh);
            }
        }

        /// <summary>欠けの決まり（稜と角の欠け・正面の割れ口の面の数と深さ、上と下を向いた欠けの深さの上限）。</summary>
        private readonly struct Wear
        {
            public readonly int Edges;
            public readonly float EdgeDepth;
            public readonly int Facets;
            public readonly float FacetDepth;
            public readonly float TopLimit;
            public readonly float BottomLimit;

            public Wear(int edges, float edgeDepth, int facets, float facetDepth, float topLimit, float bottomLimit)
            {
                Edges = edges;
                EdgeDepth = edgeDepth;
                Facets = facets;
                FacetDepth = facetDepth;
                TopLimit = topLimit;
                BottomLimit = bottomLimit;
            }
        }

        // 塊の手前側（−z）の稜と角を欠き、正面を割れ口の面にする。足を乗せる面（上）と天井（下）は浅くしか欠かない。
        private static Hull Weathered(System.Random random, Vector3 min, Vector3 max, Wear wear)
        {
            Hull hull = Hull.Box(min, max);
            for (int i = 0; i < wear.Edges; i++)
            {
                float sx = random.NextDouble() < 0.5 ? -1f : 1f;
                float sy = random.NextDouble() < 0.5 ? -1f : 1f;
                var n = new Vector3(sx * Range(random, 0.3f, 1f), sy * Range(random, 0.3f, 1f), -Range(random, 0.25f, 1f));
                double kind = random.NextDouble();
                if (kind < 0.2)
                {
                    n.x = 0f;
                }
                else if (kind < 0.4)
                {
                    n.y = 0f;
                }
                n.Normalize();
                hull.Chip(n, Limit(n, wear.EdgeDepth * Range(random, 0.3f, 1f), wear));
            }
            for (int i = 0; i < wear.Facets; i++)
            {
                var n = new Vector3(Range(random, -0.45f, 0.45f), Range(random, -0.45f, 0.45f), -1f).normalized;
                hull.Chip(n, Limit(n, wear.FacetDepth * Range(random, 0.15f, 1f), wear));
            }
            return hull;
        }

        private static float Limit(Vector3 n, float depth, Wear wear)
        {
            if (n.y > 0.2f)
            {
                return Mathf.Min(depth, wear.TopLimit);
            }
            if (n.y < -0.2f)
            {
                return Mathf.Min(depth, wear.BottomLimit);
            }
            return depth;
        }

        // ---- 格子の正面の塊（岩の崖・海氷の板・氷山の割れ口。正面は z = front(x, y) の格子で、端と蓋は正面の縁から奥へ） ----

        [Flags]
        private enum Caps
        {
            None = 0,
            Left = 1,
            Right = 2,
            Top = 4,
            Bottom = 8,
        }

        /// <summary>
        /// 正面を z = front(x, y) の格子にした塊（x0〜x1 × y0〜y1。格子の目は step）。part はマスの真ん中の x・y から部分の番号を返す
        /// （負なら作らない）。caps の端（左右）と蓋（上下）は正面の縁から奥 back まで張り、塊の内側へ少しでこぼこさせる（正面の縁では 0）。
        /// 正面の格子と端の格子は縁で同じ点を通る（すき間が出ない）。
        /// </summary>
        private static void Slab(ForestMeshes mesh, float x0, float x1, float y0, float y1, float back, float step, Func<float, float, float> front,
            Func<float, float, int> part, int capPart, Caps caps, int seed)
        {
            int nu = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / step));
            int nv = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / step));
            Func<float, float> xAt = u => Mathf.Lerp(x0, x1, u);
            Func<float, float> yAt = v => Mathf.Lerp(y0, y1, v);
            mesh.Grid(nu, nv, (u, v) => new Vector3(xAt(u), yAt(v), front(xAt(u), yAt(v))), false, (u, v) => part(xAt(u), yAt(v)));
            float depth = back - front((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
            int nd = Mathf.Clamp(Mathf.RoundToInt(depth / 0.3f), 3, 40);
            Func<float, float, float, float> bump = (a, b, t) => 0.14f * TerrainSculpt.Fbm(a * 0.8f, b * 0.8f, seed, 3) * TerrainSculpt.Smooth(0f, 0.15f, t);
            if ((caps & Caps.Left) != 0)
            {
                mesh.Grid(capPart, nd, nv, (u, v) =>
                {
                    float y = yAt(v);
                    float z = Mathf.Lerp(front(x0, y), back, u);
                    return new Vector3(x0 + bump(z, y, u), y, z);
                }, true);
            }
            if ((caps & Caps.Right) != 0)
            {
                mesh.Grid(capPart, nd, nv, (u, v) =>
                {
                    float y = yAt(v);
                    float z = Mathf.Lerp(front(x1, y), back, u);
                    return new Vector3(x1 - bump(z, y, u), y, z);
                }, false);
            }
            if ((caps & Caps.Top) != 0)
            {
                mesh.Grid(capPart, nu, nd, (u, v) =>
                {
                    float x = xAt(u);
                    float z = Mathf.Lerp(front(x, y1), back, v);
                    return new Vector3(x, y1 - bump(x, z, v), z);
                }, false);
            }
            if ((caps & Caps.Bottom) != 0)
            {
                mesh.Grid(capPart, nu, nd, (u, v) =>
                {
                    float x = xAt(u);
                    float z = Mathf.Lerp(front(x, y0), back, v);
                    return new Vector3(x, y0 + bump(x, z, v), z);
                }, true);
            }
        }

        // ---- 左の雪原: 雪をかぶった岩の海食崖と海食洞 ----

        /// <summary>
        /// 溶岩が冷えて縦に割れた柱（柱状節理）の並び。柱の幅は 0.55〜1.5m で、少し傾いてゆるく曲がる。柱ごとに引っ込みと正面のふくらみ、
        /// 横の割れ目の間隔がちがう（割れ目の上下で欠け方がちがう）。
        /// </summary>
        private sealed class Columns
        {
            public readonly List<float> Edges = new List<float>();
            public readonly List<float> Recess = new List<float>();
            public readonly List<float> Bulge = new List<float>();
            public readonly List<float> Spacing = new List<float>();
            public readonly List<float> Phase = new List<float>();

            public Columns(int seed, float from, float to)
            {
                var random = new System.Random(seed);
                float x = from;
                Edges.Add(x);
                while (x < to)
                {
                    x += Range(random, 0.55f, 1.5f);
                    Edges.Add(x);
                    Recess.Add(Range(random, 0f, 0.22f));
                    Bulge.Add(Range(random, 0.08f, 0.2f));
                    Spacing.Add(Range(random, 0.9f, 2.6f));
                    Phase.Add(Range(random, 0f, 3f));
                }
            }

            public int At(float x)
            {
                for (int i = 0; i + 2 < Edges.Count; i++)
                {
                    if (x < Edges[i + 1])
                    {
                        return i;
                    }
                }
                return Edges.Count - 2;
            }
        }

        private static readonly Columns Basalt = new Columns(5301, -54f, -18f);

        /// <summary>崖の岩の正面（z。−2.34〜−1.5。雪庇〈−2.45〜〉の下に収まる）。柱の並び・大きな崩れ・水際の波の削り（ノッチ）。</summary>
        private static float CliffFrontZ(float x, float y)
        {
            float xs = x + 0.05f * y + 0.35f * Mathf.Sin(y * 0.13f + 0.6f);
            int c = Basalt.At(xs);
            float left = Basalt.Edges[c];
            float right = Basalt.Edges[c + 1];
            float t = Mathf.Abs((xs - left) / (right - left) * 2f - 1f);
            float bulge = Basalt.Bulge[c] * Mathf.Min(1f, (1f - t) / 0.45f);
            float spacing = Basalt.Spacing[c];
            float yj = (y + Basalt.Phase[c] + 0.1f * Mathf.Sin(xs * 2.7f + c)) / spacing;
            float seg = Mathf.Floor(yj);
            float within = (yj - seg) * spacing;
            float joint = 0.05f * (1f - TerrainSculpt.Smooth(0f, 0.08f, Mathf.Min(within, spacing - within)));
            float broken = 0.3f * Hash(new Vector3(c * 1.37f, seg * 2.11f, 0.5f));
            float broad = 0.4f * TerrainSculpt.Fbm(x * 0.11f + 3f, y * 0.11f, 53, 3);
            float notch = 0.35f * Mathf.Exp(-Sq((y - SeaLevel - 0.5f) / 0.7f));
            float fine = 0.05f * TerrainSculpt.Fbm(x * 1.4f, y * 1.4f, 59, 2);
            return Mathf.Clamp(-2.45f + Basalt.Recess[c] + broken + broad - bulge + joint + notch + fine, -2.34f, -1.5f);
        }

        private static void Coast(Transform root, System.Random random, Materials m, Material snow, IList<Vector3> caveIcicles)
        {
            var cliff = new ForestMeshes(1);
            Func<float, float, int> rock = (x, y) => 0;
            // 柱状節理の崖（当たりの箱ごとに分けるが、正面は同じ式なので継ぎ目なくつながる。格子の目 0.125m は箱の端にそろう）。
            // 洞窟の床（−3.03）・天井（2）・左の柱の右の面・尾根の右の面は正面の縁から奥へ。上の面は雪の下。
            const float step = 0.125f;
            Slab(cliff, CliffLeft, CliffRight, -14f, CaveFloor - 0.03f, CliffBack, step, CliffFrontZ, rock, 0, Caps.Left | Caps.Right | Caps.Top, 81);
            Slab(cliff, CliffLeft, CaveLeft, CaveFloor - 0.03f, CaveCeiling, CliffBack, step, CliffFrontZ, rock, 0, Caps.Left | Caps.Right, 82);
            Slab(cliff, CliffLeft, CliffRight, CaveCeiling, SnowTop - 0.03f, CliffBack, step, CliffFrontZ, rock, 0,
                Caps.Left | Caps.Right | Caps.Top | Caps.Bottom, 83);
            Slab(cliff, CliffLeft, RidgeRight, SnowTop - 0.03f, RidgeTop - 0.03f, 3.6f, step, CliffFrontZ, rock, 0, Caps.Left | Caps.Right | Caps.Top, 84);
            // 遊ぶ面の奥の左右の端の岩肌（雪面の下まで）。
            Skirt(cliff, CliffLeft, false);
            Skirt(cliff, CliffRight, true);
            GameObject cliffRock = cliff.Place(Stage, "CoastCliff", root, m.CliffRock);
            cliffRock.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;

            // 海食洞の奥の壁（波に磨かれて丸くえぐれたぬれた岩。床から天井まで）。
            var cave = new ForestMeshes(1);
            Slab(cave, CaveLeft, CliffRight, CaveFloor - 0.06f, CaveCeiling + 0.03f, CliffBack, 0.15f, (x, y) =>
                1.95f + 0.4f * TerrainSculpt.Fbm(x * 0.3f, y * 0.45f, 67, 3) + 0.06f * TerrainSculpt.Fbm(x * 1.6f, y * 1.6f, 71, 2) +
                0.12f * Mathf.Exp(-Sq((y - CaveFloor - 0.4f) / 0.5f)), rock, 0, Caps.None, 85);
            GameObject wall = cave.Place(Stage, "SeaCaveWall", root, m.CaveRock);
            wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;

            SnowCover(root, snow);
            CaveIce(root, random, m, caveIcicles);
            IceFoot(root, m);
        }

        // 遊ぶ面の奥（z 2.6〜16）の左右の端の岩肌（水の下から雪面の縁の下まで。少しでこぼこ）。
        private static void Skirt(ForestMeshes mesh, float x, bool right)
        {
            mesh.Grid(0, 54, 40, (u, v) =>
            {
                float z = Mathf.Lerp(CliffBack - 0.2f, SnowBack, u);
                float top = SnowHeight(x, z) - 0.23f;
                float y = Mathf.Lerp(-9f, top, v);
                float bump = 0.25f * TerrainSculpt.Fbm(z * 0.7f, y * 0.7f, right ? 31 : 37, 3);
                return new Vector3(x + (right ? -bump : bump), y, z);
            }, !right);
        }

        // 雪面（遊ぶ面は当たりの上の面 6 と尾根 12。手前の縁は崖より張り出した雪庇で、丸く垂れる。裏も張る）。
        private static void SnowCover(Transform root, Material snow)
        {
            var mesh = new ForestMeshes(1);
            // 雪原（尾根の手前の範囲は除く）。手前の 1m は細かく、z 3.6 が格子の線になるように分ける。
            Func<float, float> fieldZ = v =>
            {
                float t = v * 78f;
                return t < 8f ? Mathf.Lerp(LipFront, -1.25f, t / 8f) : t < 28f ? Mathf.Lerp(-1.25f, 3.6f, (t - 8f) / 20f) : Mathf.Lerp(3.6f, SnowBack, (t - 28f) / 50f);
            };
            mesh.Grid(96, 78, (u, v) =>
            {
                float x = Mathf.Lerp(CliffLeft, CliffRight, u);
                float z = fieldZ(v);
                return new Vector3(x, Cap(x, z, CliffLeft, CliffRight, SnowHeight(x, z)), z);
            }, false, (u, v) =>
            {
                // 尾根の岩の下（尾根の前の雪庇は残す: 尾根の根元に寄った雪）。
                float z = fieldZ(v);
                return Mathf.Lerp(CliffLeft, CliffRight, u) < RidgeRight && z >= -1.75f && z < 3.6f ? -1 : 0;
            });
            // 尾根の上（12）。
            Func<float, float> ridgeZ = v =>
            {
                float t = v * 28f;
                return t < 8f ? Mathf.Lerp(LipFront, -1.25f, t / 8f) : Mathf.Lerp(-1.25f, 3.6f, (t - 8f) / 20f);
            };
            mesh.Grid(0, 40, 28, (u, v) =>
            {
                float x = Mathf.Lerp(CliffLeft, RidgeRight, u);
                float z = ridgeZ(v);
                return new Vector3(x, Cap(x, z, CliffLeft, RidgeRight, RidgeTop), z);
            }, false);
            // 雪庇の裏（下を向く。手前の縁で表と合わさり、奥は岩の上の面にもぐる）。
            Func<float, float> lipZ = v => Mathf.Lerp(LipFront, -1.2f, v);
            mesh.Grid(0, 96, 8, (u, v) =>
            {
                float x = Mathf.Lerp(CliffLeft, CliffRight, u);
                float z = lipZ(v);
                return new Vector3(x, Cap(x, z, CliffLeft, CliffRight, SnowTop) - 0.22f * TerrainSculpt.Smooth(LipFront, LipFront + 0.3f, z), z);
            }, true);
            mesh.Grid(0, 40, 8, (u, v) =>
            {
                float x = Mathf.Lerp(CliffLeft, RidgeRight, u);
                float z = lipZ(v);
                return new Vector3(x, Cap(x, z, CliffLeft, RidgeRight, RidgeTop) - 0.22f * TerrainSculpt.Smooth(LipFront, LipFront + 0.3f, z), z);
            }, true);
            GameObject go = mesh.Place(Stage, "SnowCover", root, snow);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        // 雪面の高さに、手前の雪庇と左右・奥の端の丸い垂れを足す。
        private static float Cap(float x, float z, float left, float right, float height)
        {
            float lip = z < -1.75f ? 0.35f * Sq((-1.75f - z) / (-1.75f - LipFront)) : 0f;
            float side = 0.2f * (Sq(Mathf.Max(0f, 0.4f - (x - left)) / 0.4f) + Sq(Mathf.Max(0f, 0.4f - (right - x)) / 0.4f) +
                                 Sq(Mathf.Max(0f, z - (SnowBack - 0.4f)) / 0.4f));
            float grain = 0.012f * (TerrainSculpt.Fbm(x * 2.3f, z * 2.3f, 41, 2) - 0.5f);
            return height - lip - side + grain;
        }

        /// <summary>雪の畝（サスツルギ。x、z、高さ、長さ、幅）。風は左（−x）から吹き、風上の端が切り立つ。</summary>
        private static readonly Vector4[] Drifts = MakeDrifts();
        private static readonly float[] DriftWidths = MakeDriftWidths();

        private static Vector4[] MakeDrifts()
        {
            var random = new System.Random(5207);
            var drifts = new Vector4[26];
            for (int i = 0; i < drifts.Length; i++)
            {
                drifts[i] = new Vector4(Range(random, -48f, -27f), Range(random, 4.5f, 15f), Range(random, 0.15f, 0.45f), Range(random, 1.5f, 4f));
            }
            return drifts;
        }

        private static float[] MakeDriftWidths()
        {
            var random = new System.Random(5208);
            var widths = new float[26];
            for (int i = 0; i < widths.Length; i++)
            {
                widths[i] = Range(random, 0.3f, 0.7f);
            }
            return widths;
        }

        private static float Sastrugi(float x, float z)
        {
            float best = 0f;
            for (int i = 0; i < Drifts.Length; i++)
            {
                Vector4 d = Drifts[i];
                float t = (x - d.x) / d.w;
                if (t < 0f || t > 1f)
                {
                    continue;
                }
                float along = TerrainSculpt.Smooth(0f, 0.1f, t) * Mathf.Pow(1f - t, 1.2f);
                float across = Mathf.Exp(-Sq((z - d.y) / DriftWidths[i]));
                best = Mathf.Max(best, d.z * along * across);
            }
            return best;
        }

        // 海食洞の氷: 天井の奥のつらら（前の飾りの位置。落ちてくるつららの手前は空ける）、奥の壁の下の氷筍、床の凍った水たまり。
        // 洞窟の口の屋根と雪庇の縁にも短いつらら。
        private static void CaveIce(Transform root, System.Random random, Materials m, IList<Vector3> caveIcicles)
        {
            var ice = new ForestMeshes(1);
            foreach (Vector3 c in caveIcicles)
            {
                float z = 1.2f + (c.z + 1.5f) / 3f * 0.7f;
                Icicle(ice, 0, new Vector3(c.x, CaveCeiling + 0.03f, z), c.y, Range(random, 0.06f, 0.11f));
            }
            for (int i = 0; i < 12; i++)
            {
                float x = Range(random, CaveLeft + 0.5f, CliffRight - 0.8f);
                float height = Range(random, 0.25f, 1f);
                float radius = Range(random, 0.12f, 0.3f);
                float z = Range(random, 1.5f, 1.85f);
                var path = new[]
                {
                    new Vector3(x, CaveFloor - 0.05f, z),
                    new Vector3(x + Range(random, -0.03f, 0.03f), CaveFloor + height * 0.35f, z),
                    new Vector3(x + Range(random, -0.03f, 0.03f), CaveFloor + height * 0.75f, z),
                    new Vector3(x + Range(random, -0.04f, 0.04f), CaveFloor + height, z),
                };
                ice.Tube(0, path, new[] { radius, radius * 0.75f, radius * 0.4f, 0.01f }, 7, false);
            }
            // 床の凍った水たまり（岩のくぼみにたまった水が凍った平らな氷。縁は丸くゆがむ。床の岩のわずか上）。
            for (int i = 0; i < 10; i++)
            {
                var center = new Vector3(Range(random, CaveLeft + 1f, CliffRight - 1.2f), CaveFloor - 0.024f, Range(random, -1.1f, 1.3f));
                float rx = Range(random, 0.5f, 1.6f);
                float rz = Range(random, 0.25f, 0.55f);
                int seed = random.Next(1000);
                var loop = new List<Vector3> { center };
                const int points = 22;
                for (int k = 0; k < points; k++)
                {
                    float a = k * Mathf.PI * 2f / points;
                    float r = 0.75f + 0.45f * TerrainSculpt.Fbm(Mathf.Cos(a) * 1.3f + seed, Mathf.Sin(a) * 1.3f, 43, 2);
                    loop.Add(center + new Vector3(Mathf.Cos(a) * rx * r, 0f, Mathf.Sin(a) * rz * r));
                }
                loop.Add(loop[1]);
                ice.Face(0, loop, Vector3.up);
            }
            // 洞窟の口の屋根の手前の縁の短いつらら（通る人の頭より上に収まる長さ）。
            for (float x = CaveLeft + Range(random, 0.1f, 0.4f); x < CliffRight - 0.1f; x += Range(random, 0.25f, 0.6f))
            {
                float edge = CliffFrontZ(x, CaveCeiling);
                Icicle(ice, 0, new Vector3(x, CaveCeiling + 0.03f, edge + Range(random, 0.08f, 0.2f)), Range(random, 0.1f, 0.35f), Range(random, 0.03f, 0.06f));
            }
            GameObject caveIce = ice.Place(Stage, "SeaCaveIce", root, m.CaveIce);
            caveIce.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 雪庇の縁のつらら（崖の岩の面の手前に垂れる）。
            var rime = new ForestMeshes(1);
            for (float x = CliffLeft + 0.5f; x < CliffRight - 0.4f; x += Range(random, 0.3f, 0.9f))
            {
                float top = Cap(x, -2.38f, CliffLeft, CliffRight, x < RidgeRight ? RidgeTop : SnowTop) - 0.12f;
                Icicle(rime, 0, new Vector3(x, top, -2.38f), Range(random, 0.2f, 0.9f), Range(random, 0.04f, 0.09f));
            }
            GameObject icicles = rime.Place(Stage, "CliffIcicles", root, m.Rime);
            icicles.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // つらら 1 本（根元 top から下へ length。根元は少しもぐらせる。ところどころ太さが波打つ）。
        private static void Icicle(ForestMeshes mesh, int submesh, Vector3 top, float length, float radius)
        {
            var path = new Vector3[6];
            var radii = new float[6];
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / (path.Length - 1f);
                path[i] = top + Vector3.down * (length * t - 0.05f * (1f - t));
                float ripple = 1f + 0.12f * Mathf.Sin(t * 19f + top.x * 7f);
                radii[i] = Mathf.Max(0.004f, radius * Mathf.Pow(1f - t, 0.8f) * ripple);
            }
            mesh.Tube(submesh, path, radii, 6, false);
        }

        // 水際の氷の帯（アイスフット。波しぶきと潮の満ち引きで崖の水際に凍り付いた、上の平らな氷の棚。正面は波に削られてでこぼこ）。
        private static void IceFoot(Transform root, Materials m)
        {
            var mesh = new ForestMeshes(1);
            Slab(mesh, CliffLeft, CliffRight, SeaLevel - 0.9f, SeaLevel + 0.85f, -1.2f, 0.14f, (x, y) =>
                -2.85f + 0.35f * TerrainSculpt.Fbm(x * 0.4f, y * 0.8f, 73, 3) + 0.05f * TerrainSculpt.Fbm(x * 2f, y * 2f, 77, 2) +
                0.12f * TerrainSculpt.Smooth(SeaLevel + 0.4f, SeaLevel + 0.85f, y), (x, y) => 0, 0, Caps.Left | Caps.Right | Caps.Top, 79);
            GameObject go = mesh.Place(Stage, "IceFoot", root, m.SeaIce);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        // ---- 流氷: 重なった海氷の板 ----

        private static void SeaIce(Transform root, System.Random random, Materials m)
        {
            var mesh = new ForestMeshes(1);
            Floe(mesh, random, -18f, -11f, 0.5f);
            Floe(mesh, random, -5f, 5f, 1f);
            Floe(mesh, random, 26f, 32f, 2f);
            GameObject go = mesh.Place(Stage, "SeaIceFloes", root, m.SeaIce);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        // 1 つの流氷（当たり x0〜x1、上の面 top）。押し合って乗り上げた海氷の板の重なり: 板ごとに正面の引っ込みがちがい、板の下の縁は
        // 波に削られて奥へえぐれ、割れ口はでこぼこ。水の下の板ほど厚い（竜骨〈キール〉）。上は雪。奥には押し上げられた氷のかけらの尾根。
        private static void Floe(ForestMeshes mesh, System.Random random, float x0, float x1, float top)
        {
            var tops = new List<float> { top - 0.02f };
            var recess = new List<float>();
            var phase = new List<float>();
            var tilt = new List<float>();
            var blocks = new List<float>();
            float y = top - 0.02f;
            while (y > -12f)
            {
                y -= y > SeaLevel ? Range(random, 0.5f, 1.2f) : Range(random, 1.2f, 2.6f);
                tops.Add(y);
                recess.Add(recess.Count == 0 ? Range(random, 0f, 0.05f) : Range(random, 0.05f, 0.4f));
                phase.Add(Range(random, 0f, 50f));
                tilt.Add(Range(random, -0.025f, 0.025f));
                blocks.Add(Range(random, 1.1f, 2.6f));
            }
            int seed = random.Next(1000);
            float middle = (x0 + x1) * 0.5f;
            // 板の境目（いちばん上は平らな上の面。下の境目は少し傾いて波打つ）。
            Func<int, float, float> boundary = (i, x) => i == 0 ? tops[0] :
                tops[i] + tilt[i - 1] * (x - middle) + 0.12f * Mathf.Sin(x * 0.6f + phase[i - 1]) + 0.2f * (TerrainSculpt.Fbm(x * 0.35f, phase[i - 1], seed + 3, 2) - 0.5f);
            Func<float, float, float> front = (x, yy) =>
            {
                int i = 0;
                while (i + 2 < tops.Count && yy < boundary(i + 1, x))
                {
                    i++;
                }
                float upper = boundary(i, x);
                float lower = boundary(i + 1, x);
                float t = Mathf.Clamp01((upper - yy) / Mathf.Max(0.2f, upper - lower));
                // 板の割れ口は x の向きにも割れて、割れたかけらごとに引っ込みがちがう。
                float w = blocks[i];
                float cell = (x - x0 + phase[i]) / w;
                float k = Mathf.Floor(cell);
                float blend = TerrainSculpt.Smooth(1f - 0.18f / w, 1f, cell - k);
                float block = 0.28f * Mathf.Lerp(Hash(new Vector3(i * 1.7f, k * 0.93f, seed)), Hash(new Vector3(i * 1.7f, (k + 1f) * 0.93f, seed)), blend);
                float undercut = 0.12f * t * t;
                float broken = 0.2f * TerrainSculpt.Fbm(x * 0.7f + phase[i], yy * 0.5f, seed, 3);
                float fine = 0.04f * TerrainSculpt.Fbm(x * 2.2f, yy * 2.2f, seed + 1, 2);
                float lip = 0.08f * TerrainSculpt.Smooth(top - 0.3f, top, yy);
                return LaneFront + (i == 0 ? recess[i] : recess[i] + block) + undercut + broken + fine + lip;
            };
            Slab(mesh, x0, x1, tops[tops.Count - 1], top - 0.02f, 4f, 0.14f, front, (x, yy) => 0, 0, Caps.Left | Caps.Right | Caps.Top, seed + 2);
            // 奥の氷の尾根（傾いた氷のかけらの積み重なり。遊ぶ面より奥なので上へ出てよい）。
            int count = Mathf.RoundToInt((x1 - x0) * 0.8f);
            for (int i = 0; i < count; i++)
            {
                var size = new Vector3(Range(random, 0.8f, 2.2f), Range(random, 0.4f, 1.1f), Range(random, 0.8f, 2f));
                Hull block = Weathered(random, -size * 0.5f, size * 0.5f, new Wear(6, 0.35f, 2, 0.2f, 0.3f, 0.3f));
                var center = new Vector3(Range(random, x0 + 0.4f, x1 - 0.4f), top - 0.25f + Range(random, 0f, 0.5f), Range(random, 3.2f, 6.2f));
                block.Transform(Matrix4x4.TRS(center, Quaternion.Euler(Range(random, -35f, 35f), Range(random, 0f, 360f), Range(random, -35f, 35f)), Vector3.one));
                block.Emit(mesh, 0);
            }
        }

        // ---- 氷山と浮かぶ氷の棚: 氷河の氷 ----

        /// <summary>
        /// 氷山の割れ口の面（氷河の端から崩れ落ちた面。縦長の割れ口の面の集まりで、面ごとに傾きと引っ込みがちがう）。隣の面とは稜で
        /// 交わる（境目の 0.35m で 2 つの面をならす。段にすると格子の目が階段に見える）。
        /// </summary>
        private sealed class Facets
        {
            private readonly List<Vector2> _sites = new List<Vector2>();
            private readonly List<Vector3> _planes = new List<Vector3>();

            public Facets(int seed, float x0, float x1, float y0, float y1)
            {
                var random = new System.Random(seed);
                for (float y = y0; y < y1; y += 2.2f)
                {
                    for (float x = x0; x < x1; x += 1.6f)
                    {
                        _sites.Add(new Vector2(x + Range(random, -0.6f, 0.6f), y + Range(random, -0.8f, 0.8f)));
                        _planes.Add(new Vector3(Range(random, -0.24f, 0.24f), Range(random, -0.24f, 0.2f), Range(random, 0.15f, 0.55f)));
                    }
                }
            }

            private float PlaneZ(int i, float x, float y)
            {
                Vector3 plane = _planes[i];
                return plane.z + plane.x * (x - _sites[i].x) + plane.y * (y - _sites[i].y);
            }

            public float Front(float x, float y)
            {
                // 縦長の面（割れ目は縦に走りやすい）。境目は雑音で少し曲げる。
                float wobble = 0.5f * (TerrainSculpt.Fbm(x * 0.45f, y * 0.45f, 89, 2) - 0.5f);
                int a = 0;
                int b = 0;
                float da = float.MaxValue;
                float db = float.MaxValue;
                for (int i = 0; i < _sites.Count; i++)
                {
                    float dx = x - _sites[i].x + wobble;
                    float dy = (y - _sites[i].y) * 0.7f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < da)
                    {
                        b = a;
                        db = da;
                        a = i;
                        da = d;
                    }
                    else if (d < db)
                    {
                        b = i;
                        db = d;
                    }
                }
                float za = PlaneZ(a, x, y);
                float z = Mathf.Lerp((za + PlaneZ(b, x, y)) * 0.5f, za, TerrainSculpt.Smooth(0f, 0.35f, db - da));
                // 融けた水の流れた縦の溝・水際の波の削り（くぼみの上の縁は張り出す）・細かいでこぼこ。
                z += 0.035f * Mathf.Sin(x * 6f + 3f * TerrainSculpt.Fbm(x * 0.5f, y * 0.3f, 97, 2));
                z += 1f * TerrainSculpt.Smooth(SeaLevel - 0.7f, SeaLevel + 0.1f, y) * (1f - TerrainSculpt.Smooth(SeaLevel + 0.9f, SeaLevel + 1.5f, y));
                z += 0.04f * TerrainSculpt.Fbm(x * 2f, y * 2f, 101, 2);
                return Mathf.Max(LaneFront, LaneFront + z);
            }
        }

        private static void Glacier(Transform root, System.Random random, Materials m)
        {
            var mesh = new ForestMeshes(2);
            Func<Vector3, Vector3, int> part = (c, n) =>
            {
                if (n.y > 0.55f)
                {
                    return 0;
                }
                // 水の下と、割れ口の 2 割ほどは気泡の少ない青い氷。
                return c.y < SeaLevel - 0.3f || Hash(c) < 0.2f ? 1 : 0;
            };
            // 氷山（当たり 12〜20 × 〜12）。正面は割れ口の面の集まり、上は雪、水際のくぼみと水の下は気泡の少ない青い氷。
            var facets = new Facets(5311, 12f, 20f, -12f, 12f);
            Slab(mesh, 12f, 20f, -12f, 11.98f, 3.5f, 0.14f, facets.Front, (x, y) => y < SeaLevel + 1.3f ? 1 : 0, 0,
                Caps.Left | Caps.Right | Caps.Top, 5312);
            // 奥にそびえる尖塔（遊ぶ面の奥。上を切妻のように切り、割れ口の面を多く）。
            Hull spire = Weathered(random, new Vector3(12.4f, -6.5f, 3.5f), new Vector3(19.6f, 16.5f, 9f), new Wear(10, 1.1f, 8, 0.7f, 1.5f, 0.3f));
            spire.Chip(new Vector3(-0.8f, 1f, -0.2f), 2.6f);
            spire.Chip(new Vector3(0.9f, 1f, 0.1f), 3.2f);
            spire.Chip(new Vector3(0.1f, 1f, -0.7f), 1.4f);
            spire.Chip(new Vector3(-0.5f, 0.7f, -0.9f), 1.8f);
            spire.Chip(new Vector3(0.6f, 0.4f, -1f), 1.2f);
            spire.Emit(mesh, part);
            // 浮かぶ氷の棚（0.6m の板。下の面と稜を欠き、奥にかけらを足す。つららは遊ぶ面の奥にだけ垂らす）。
            Shelf(mesh, random, -16f, -10f, 14f, 14.6f, part);
            Shelf(mesh, random, -4f, 4f, 24f, 24.6f, part);
            Shelf(mesh, random, 24f, 30f, 16f, 16.6f, part);
            GameObject go = mesh.Place(Stage, "GlacierIce", root, m.GlacierIce, m.BlueIce);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        private static void Shelf(ForestMeshes mesh, System.Random random, float x0, float x1, float y0, float y1, Func<Vector3, Vector3, int> part)
        {
            Weathered(random, new Vector3(x0, y0, LaneFront), new Vector3(x1, y1 - 0.02f, 3.4f), new Wear(5, 0.3f, 3, 0.12f, 0.05f, 0.25f)).Emit(mesh, part);
            for (int i = 0; i < 3; i++)
            {
                float cx = Range(random, x0 + 0.6f, x1 - 0.6f);
                var size = new Vector3(Range(random, 1f, 2.2f), Range(random, 0.5f, 1.2f), Range(random, 1f, 1.8f));
                Hull chunk = Weathered(random, -size * 0.5f, size * 0.5f, new Wear(4, 0.3f, 2, 0.2f, 0.3f, 0.3f));
                chunk.Transform(Matrix4x4.TRS(new Vector3(cx, y1 - 0.1f + Range(random, -0.3f, 0.2f), Range(random, 3.2f, 4.4f)),
                    Quaternion.Euler(Range(random, -20f, 20f), Range(random, 0f, 360f), Range(random, -20f, 20f)), Vector3.one));
                chunk.Emit(mesh, part);
            }
            for (float x = x0 + 0.3f; x < x1 - 0.2f; x += Range(random, 0.35f, 0.8f))
            {
                Icicle(mesh, 0, new Vector3(x, y0 + 0.05f, Range(random, 2.3f, 3.3f)), Range(random, 0.3f, 1.4f), Range(random, 0.05f, 0.1f));
            }
        }

        // ---- 船: 氷に押しつぶされて横腹の裂けた鋼の砕氷船 ----

        // 船首の線（y の高さの船首の x。下ほど後ろへ傾く）。
        private static float Stem(float y)
        {
            return 35.05f + 0.29f * Mathf.Clamp(HoldFloor - y, 0f, 9f);
        }

        // 船の幅の半分（丸い船底〈フラム号のような〉。船首は丸く細る）。
        private static float HalfBreadth(float x, float y)
        {
            float section = 1f;
            if (y < -7.2f)
            {
                float t = Mathf.Clamp01((-7.2f - y) / (-7.2f - KeelY));
                section = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, 2.6f)), 1f / 2.6f);
            }
            float b = Mathf.Clamp01((x - Stem(Mathf.Min(y, HoldFloor))) / 5.2f);
            float bow = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(1f - b, 2.2f)), 1f / 2.2f);
            return HalfBeam * section * bow;
        }

        private static float NearZ(float x, float y)
        {
            return ShipCenterZ - HalfBreadth(x, y);
        }

        private static float FarZ(float x, float y)
        {
            return ShipCenterZ + HalfBreadth(x, y);
        }

        /// <summary>裂け目の下の縁（x の所の外板の上の端）と上の縁（甲板の下の外板の下の端）。v の字の裂け目は（x、半分の幅、深さ）。</summary>
        private static readonly Vector3[] LowTears =
        {
            new Vector3(36.2f, 0.45f, 0.7f), new Vector3(38.6f, 0.55f, 0.9f), new Vector3(41.1f, 0.4f, 0.6f), new Vector3(43.8f, 0.7f, 1.05f),
            new Vector3(45.9f, 0.35f, 0.5f),
        };
        private static readonly Vector3[] HighTears = { new Vector3(39.8f, 0.5f, 0.45f), new Vector3(44.6f, 0.6f, 0.5f) };

        private static float LowEdge(float x)
        {
            float y = HoldFloor - 0.06f - 0.3f * TerrainSculpt.Fbm(x * 1.3f, 3.1f, 11, 3) - 0.1f * TerrainSculpt.Fbm(x * 7f, 1.7f, 12, 2);
            foreach (Vector3 tear in LowTears)
            {
                y -= tear.z * Mathf.Max(0f, 1f - Mathf.Abs(x - tear.x) / tear.y);
            }
            return Mathf.Max(y, -2.7f);
        }

        private static float HighEdge(float x)
        {
            float y = HoldCeiling + 0.05f + 0.22f * TerrainSculpt.Fbm(x * 1.7f, 7.7f, 13, 3) + 0.08f * TerrainSculpt.Fbm(x * 8f, 2.3f, 14, 2);
            foreach (Vector3 tear in HighTears)
            {
                y += tear.z * Mathf.Max(0f, 1f - Mathf.Abs(x - tear.x) / tear.y);
            }
            return Mathf.Min(y, DeckY - 0.25f);
        }

        /// <summary>氷のへこみ（x、y、半径、深さ。水線の近く）。</summary>
        private static readonly Vector4[] Dents =
        {
            new Vector4(36.8f, -5.2f, 0.9f, 0.22f), new Vector4(39.4f, -6.1f, 1f, 0.18f), new Vector4(42.3f, -5.4f, 0.8f, 0.25f),
            new Vector4(44.9f, -6.3f, 1f, 0.15f), new Vector4(40.8f, -4.6f, 0.6f, 0.12f),
        };

        // 手前の外板の z（肋骨〈0.7m ごと〉の間で内へ凹み、氷のへこみ、裂け目の縁は外へめくれる）。
        private static float ShellZ(float x, float y)
        {
            float z = NearZ(x, y);
            float frames = Mathf.Sin(Mathf.PI * (x - 37f) / 0.7f);
            z += 0.03f * frames * frames;
            foreach (Vector4 dent in Dents)
            {
                z += dent.w * Mathf.Exp(-(Sq(x - dent.x) + Sq(y - dent.y)) / Sq(dent.z));
            }
            float below = LowEdge(x) - y;
            if (below >= 0f && below < 0.35f)
            {
                z -= 0.1f * Sq(1f - below / 0.35f);
            }
            if (x >= 37f)
            {
                float above = y - HighEdge(x);
                if (above >= 0f && above < 0.35f)
                {
                    z -= 0.1f * Sq(1f - above / 0.35f);
                }
            }
            return z;
        }

        // 外板の塗り分け（水線の上は赤、水線の帯〈−7.5〜−4.2〉は錆びた鋼、船底は暗い赤）。
        private static int HullPart(float y)
        {
            return y > -4.2f ? 0 : y > -7.5f ? 1 : 2;
        }

        private static void Ship(Transform root, System.Random random, Materials m)
        {
            // 部分: 0 赤い外板、1 水線の帯、2 船底、3 甲板と床、4 白い塗装、5 船倉の中の鋼、6 着氷、7 ガラス、8 海氷。
            var mesh = new ForestMeshes(9);
            const int deck = 3, white = 4, hold = 5, rime = 6, glass = 7, seaIce = 8;

            // 手前の外板: 裂け目の下（船底から下の縁まで）と、上（甲板の下、x 37 より後ろ）。
            mesh.Grid(100, 70, (u, v) =>
            {
                float yRef = Mathf.Lerp(KeelY, HoldFloor, v);
                float x = Mathf.Lerp(Stem(yRef), SternX, u);
                float y = Mathf.Lerp(KeelY, LowEdge(x), v);
                return new Vector3(x, y, ShellZ(x, y));
            }, false, (u, v) => HullPart(Mathf.Lerp(KeelY, HoldFloor, v)));
            mesh.Grid(84, 8, (u, v) =>
            {
                float x = Mathf.Lerp(37f, SternX, u);
                float y = Mathf.Lerp(HighEdge(x), DeckY, v);
                return new Vector3(x, y, ShellZ(x, y));
            }, false, (u, v) => 0);
            // 奥の外板（外を向く。裂けていない。上は甲板の上の舷墻〈ブルワーク〉まで）。
            mesh.Grid(40, 30, (u, v) =>
            {
                float yRef = Mathf.Lerp(KeelY, HoldFloor, v);
                float x = Mathf.Lerp(Stem(yRef), SternX, u);
                return new Vector3(x, yRef, FarZ(x, yRef));
            }, true, (u, v) => HullPart(Mathf.Lerp(KeelY, HoldFloor, v)));
            mesh.Grid(40, 12, (u, v) =>
            {
                float x = Mathf.Lerp(37f, SternX, u);
                float y = Mathf.Lerp(HoldFloor, BulwarkTop, v);
                return new Vector3(x, y, FarZ(x, y));
            }, true, (u, v) => 0);
            // 舷墻の内側と上（甲板から見える）。
            mesh.Grid(white, 40, 3, (u, v) =>
            {
                float x = Mathf.Lerp(37f, SternX, u);
                return new Vector3(x, Mathf.Lerp(DeckY, BulwarkTop, v), FarZ(x, DeckY) - 0.12f);
            }, false);
            mesh.Grid(white, 40, 1, (u, v) =>
            {
                float x = Mathf.Lerp(37f, SternX, u);
                return new Vector3(x, BulwarkTop, Mathf.Lerp(FarZ(x, DeckY) - 0.12f, FarZ(x, BulwarkTop), v));
            }, false);
            // 船尾の板（人が抜ける裂け目の通路と、甲板の上の遊ぶ面は空ける）。
            mesh.Grid(24, 60, (u, v) =>
            {
                float y = Mathf.Lerp(KeelY, BulwarkTop, v);
                float half = HalfBreadth(SternX, y);
                return new Vector3(SternX, y, Mathf.Lerp(ShipCenterZ - half, ShipCenterZ + half, u));
            }, false, (u, v) =>
            {
                float y = Mathf.Lerp(KeelY, BulwarkTop, v);
                float half = HalfBreadth(SternX, y);
                float z = Mathf.Lerp(ShipCenterZ - half, ShipCenterZ + half, u);
                if (y > HoldFloor && y < DeckUnderside && z < HoldBack + 0.05f)
                {
                    return -1;
                }
                if (y > DeckY && z < 2f)
                {
                    return -1;
                }
                return y > DeckY ? white : HullPart(y);
            });
            // 船首の側の裂け目の壁（x 37。甲板の破れた縁と、船倉の縦の隔壁より奥の横の隔壁）。
            mesh.Grid(30, 18, (u, v) =>
            {
                float y = Mathf.Lerp(HoldFloor, DeckY, v);
                return new Vector3(37f, y, Mathf.Lerp(NearZ(37f, y), FarZ(37f, y), u));
            }, true, (u, v) =>
            {
                float y = Mathf.Lerp(HoldFloor, DeckY, v);
                float z = Mathf.Lerp(NearZ(37f, y), FarZ(37f, y), u);
                return y >= HoldCeiling || z >= HoldBack ? hold : -1;
            });
            // 甲板（縞鋼板。ところどころ雪）。
            mesh.Grid(deck, 60, 20, (u, v) =>
            {
                float x = Mathf.Lerp(37f, SternX, u);
                return new Vector3(x, DeckY, Mathf.Lerp(NearZ(x, DeckY), FarZ(x, DeckY) - 0.12f, v));
            }, false);
            // 船倉の床（船首の側は奥の外板まで、x 37 より後ろは縦の隔壁まで）と、床の手前の縁（裂け目から見える）。
            mesh.Grid(deck, 16, 12, (u, v) =>
            {
                float x = Mathf.Lerp(Stem(HoldFloor), 37f, u);
                return new Vector3(x, HoldFloor, Mathf.Lerp(NearZ(x, HoldFloor), FarZ(x, HoldFloor), v));
            }, false);
            mesh.Grid(deck, 60, 8, (u, v) =>
            {
                float x = Mathf.Lerp(37f, SternX, u);
                return new Vector3(x, HoldFloor, Mathf.Lerp(NearZ(x, HoldFloor), HoldBack, v));
            }, false);
            mesh.Grid(hold, 80, 6, (u, v) =>
            {
                float x = Mathf.Lerp(Stem(HoldFloor), SternX, u);
                float bottom = Mathf.Max(-2.8f, HoldFloor - (x - Stem(HoldFloor)) / 0.29f);
                float y = Mathf.Lerp(bottom, HoldFloor, v);
                return new Vector3(x, y, NearZ(x, y) + 0.04f);
            }, false);
            // 甲板の裏と梁、縦の隔壁と補強の骨、横の帯。
            mesh.Grid(hold, 60, 8, (u, v) =>
            {
                float x = Mathf.Lerp(37f, SternX, u);
                return new Vector3(x, DeckUnderside, Mathf.Lerp(NearZ(x, DeckUnderside), HoldBack, v));
            }, true);
            for (float bx = 37.4f; bx < SternX - 0.2f; bx += 0.75f)
            {
                Hull.Box(new Vector3(bx - 0.06f, HoldCeiling, NearZ(bx, DeckUnderside) + 0.05f), new Vector3(bx + 0.06f, DeckUnderside + 0.01f, HoldBack))
                    .Emit(mesh, hold);
            }
            mesh.Grid(hold, 60, 12, (u, v) => new Vector3(Mathf.Lerp(37f, SternX, u), Mathf.Lerp(HoldFloor, DeckUnderside, v), HoldBack), false);
            for (float sx = 37.6f; sx < SternX - 0.2f; sx += 0.8f)
            {
                Hull.Box(new Vector3(sx - 0.05f, HoldFloor, HoldBack - 0.2f), new Vector3(sx + 0.05f, DeckUnderside, HoldBack + 0.01f)).Emit(mesh, hold);
            }
            Hull.Box(new Vector3(37f, 0.55f, HoldBack - 0.17f), new Vector3(SternX, 0.65f, HoldBack + 0.01f)).Emit(mesh, hold);
            // ドラム缶（縦の隔壁の前。遊ぶ面の奥）。
            foreach (Vector2 drum in new[] { new Vector2(38.2f, 1.55f), new Vector2(38.82f, 1.58f), new Vector2(45.4f, 1.55f), new Vector2(46.02f, 1.58f) })
            {
                mesh.Tube(0, new[] { new Vector3(drum.x, HoldFloor, drum.y), new Vector3(drum.x, HoldFloor + 0.88f, drum.y) }, new[] { 0.29f, 0.29f }, 14, true);
            }

            Rigging(mesh, random, white, deck, rime);
            Superstructure(mesh, white, glass, deck);
            Icing(mesh, random, rime, seaIce);

            GameObject go = mesh.Place(Stage, "Ship", root, m.HullTopside, m.HullIceBelt, m.HullBottom, m.Deck, m.WhitePaint, m.HoldShell, m.Rime, m.Glass,
                m.SeaIce);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        // マスト（当たり 41.7〜42.3 × 3〜16。白い鋼の管、正面にはしご、風上〈左〉に着氷の羽）と見張り台（40.5〜43.5 × 16〜16.4）、
        // 奥の舷墻へ張る支索、手前の舷縁の丸い縁。
        private static void Rigging(ForestMeshes mesh, System.Random random, int white, int deck, int rime)
        {
            mesh.Tube(white, new[] { new Vector3(MastX, DeckY - 0.05f, 0f), new Vector3(MastX, 16.02f, 0f) }, new[] { MastRadius, MastRadius * 0.92f }, 16, false);
            float railZ = -MastRadius - 0.1f;
            foreach (float side in new[] { -0.17f, 0.17f })
            {
                mesh.Tube(white, new[] { new Vector3(MastX + side, DeckY, railZ), new Vector3(MastX + side, 15.9f, railZ) }, new[] { 0.025f, 0.025f }, 6, false);
            }
            for (float y = DeckY + 0.3f; y < 15.8f; y += 0.3f)
            {
                mesh.Tube(white, new[] { new Vector3(MastX - 0.17f, y, railZ), new Vector3(MastX + 0.17f, y, railZ) }, new[] { 0.018f, 0.018f }, 5, false);
            }
            for (float y = DeckY + 0.6f; y < 15.6f; y += Range(random, 0.25f, 0.6f))
            {
                // 霧氷の羽（風上の左へ伸びる。当たりの左の端 41.7 を越えない）。
                mesh.Boulder(rime, new Vector3(MastX - MastRadius + 0.02f, y, Range(random, -0.12f, 0.12f)),
                    new Vector3(0.08f, Range(random, 0.1f, 0.2f), Range(random, 0.08f, 0.14f)), random.Next(1000), 0.35f, float.PositiveInfinity, 1);
            }
            // 見張り台（格子の床・角の面取り・奥の半分の手すり・奥の支え）。
            Hull platform = Hull.Box(new Vector3(40.5f, 16f, -1.9f), new Vector3(43.5f, 16.38f, 1.9f));
            foreach (Vector3 corner in new[] { new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f) })
            {
                platform.Chip(corner, 0.35f);
            }
            platform.Chip(new Vector3(0f, -1f, -1f), 0.08f);
            platform.Emit(mesh, (c, n) => n.y > 0.5f ? deck : white);
            for (float px = 40.7f; px < 43.4f; px += 0.7f)
            {
                mesh.Tube(white, new[] { new Vector3(px, 16.36f, 1.75f), new Vector3(px, 17.45f, 1.75f) }, new[] { 0.03f, 0.03f }, 6, false);
            }
            foreach (float ry in new[] { 16.9f, 17.45f })
            {
                mesh.Tube(white, new[] { new Vector3(40.62f, ry, 1.75f), new Vector3(43.38f, ry, 1.75f) }, new[] { 0.035f, 0.035f }, 6, true);
            }
            foreach (float bx in new[] { 40.8f, 43.2f })
            {
                mesh.Tube(white, new[] { new Vector3(MastX, 14.9f, 1.4f), new Vector3(bx, 15.98f, 1.4f) }, new[] { 0.05f, 0.05f }, 6, true);
            }
            // 支索（マストの上から奥の舷墻へ）。
            foreach (float sx in new[] { 40.4f, 43.6f })
            {
                mesh.Tube(white, new[] { new Vector3(MastX, 15.6f, 0.15f), new Vector3(sx, BulwarkTop, FarZ(sx, BulwarkTop) - 0.08f) }, new[] { 0.025f, 0.025f }, 5,
                    false);
            }
            // 手前の舷縁（甲板の手前の縁の丸い材）と、奥の舷墻の上の手すり。
            var gunwale = new List<Vector3>();
            var far = new List<Vector3>();
            for (float x = 37f; x <= SternX + 0.001f; x += 0.4f)
            {
                gunwale.Add(new Vector3(x, DeckY + 0.01f, NearZ(x, DeckY) + 0.04f));
                far.Add(new Vector3(x, BulwarkTop + 0.07f, FarZ(x, BulwarkTop) - 0.06f));
            }
            mesh.Tube(white, gunwale, new[] { 0.07f }, 8, true);
            mesh.Tube(white, far, new[] { 0.06f }, 8, true);
        }

        // 甲板の上の物（遊ぶ面の奥）: 甲板室（窓とひさし）、通風筒、係船柱、巻き上げ機。
        private static void Superstructure(ForestMeshes mesh, int white, int glass, int deck)
        {
            float back = FarZ(45f, DeckY) - 0.2f;
            Hull house = Hull.Box(new Vector3(43.5f, DeckY - 0.05f, 2.6f), new Vector3(46.5f, 5.6f, back));
            house.Chip(new Vector3(-1f, 1f, -1f), 0.08f);
            house.Chip(new Vector3(1f, 1f, -1f), 0.08f);
            house.Emit(mesh, white);
            Hull roof = Hull.Box(new Vector3(43.35f, 5.6f, 2.45f), new Vector3(46.65f, 5.75f, back + 0.1f));
            roof.Emit(mesh, (c, n) => n.y > 0.5f ? deck : white);
            for (int i = 0; i < 3; i++)
            {
                float wx = 43.95f + i * 0.95f;
                Hull.Box(new Vector3(wx - 0.27f, 4.45f, 2.57f), new Vector3(wx + 0.27f, 4.95f, 2.62f)).Emit(mesh, glass);
            }
            Hull door = Hull.Box(new Vector3(46.52f, DeckY, 3f), new Vector3(46.56f, 5f, 3.75f));
            door.Emit(mesh, white);
            // 通風筒（曲がった管の口）。
            mesh.Tube(white, new[] { new Vector3(40f, DeckY - 0.02f, 3.3f), new Vector3(40f, 3.9f, 3.3f), new Vector3(40f, 4.18f, 3.1f), new Vector3(40f, 4.28f, 2.85f) },
                new[] { 0.16f, 0.16f, 0.2f, 0.3f }, 12, false);
            // 係船柱（2 本の短い柱）と巻き上げ機。
            foreach (float bx in new[] { 37.8f, 38.3f, 46f, 46.5f })
            {
                mesh.Tube(white, new[] { new Vector3(bx, DeckY - 0.02f, 2.5f), new Vector3(bx, DeckY + 0.42f, 2.5f) }, new[] { 0.11f, 0.11f }, 10, true);
            }
            Hull.Box(new Vector3(38.9f, DeckY - 0.02f, 3.1f), new Vector3(39.1f, 3.6f, 3.9f)).Emit(mesh, white);
            Hull.Box(new Vector3(40.1f, DeckY - 0.02f, 3.1f), new Vector3(40.3f, 3.6f, 3.9f)).Emit(mesh, white);
            mesh.Tube(white, new[] { new Vector3(39.1f, 3.4f, 3.5f), new Vector3(40.1f, 3.4f, 3.5f) }, new[] { 0.22f, 0.22f }, 12, true);
        }

        // 船体着氷（しぶきが凍った氷の塊。船首ほど多い）、裂け目の上の縁と舷縁のつらら、水際に押し寄せた海氷のかけら。
        private static void Icing(ForestMeshes mesh, System.Random random, int rime, int seaIce)
        {
            // しぶきの凍った氷の皮（船体着氷。外板に薄く張り付いた平たい塊。船首と水際のしぶきのかかる帯、裂け目の上の縁に多い）。
            for (int i = 0; i < 46; i++)
            {
                float x = 35.4f + (SternX - 35.6f) * (float)(random.NextDouble() * random.NextDouble());
                var radii = new Vector3(Range(random, 0.3f, 0.8f), Range(random, 0.12f, 0.3f), Range(random, 0.04f, 0.08f));
                float y;
                if (x >= 37.2f && random.NextDouble() < 0.35)
                {
                    radii *= 0.45f;
                    float low = HighEdge(x) + radii.y + 0.02f;
                    float high = DeckY - radii.y - 0.02f;
                    if (high <= low)
                    {
                        continue;
                    }
                    y = Range(random, low, high);
                }
                else
                {
                    float top = Mathf.Min(LowEdge(x) - radii.y - 0.05f, SeaLevel + 1.6f);
                    if (top <= SeaLevel + 0.1f)
                    {
                        continue;
                    }
                    y = Range(random, SeaLevel + 0.1f, top);
                }
                if (x - radii.x < Stem(y) + 0.1f)
                {
                    continue;
                }
                mesh.Boulder(rime, new Vector3(x, y, ShellZ(x, y) - radii.z * 0.1f), radii, random.Next(1000), 0.5f, float.PositiveInfinity, 1);
            }
            for (float x = 37.3f; x < SternX - 0.2f; x += Range(random, 0.3f, 0.8f))
            {
                float top = HighEdge(x) + 0.03f;
                Icicle(mesh, rime, new Vector3(x, top, ShellZ(x, top) + 0.03f), Range(random, 0.12f, 0.4f), Range(random, 0.03f, 0.06f));
                if (random.NextDouble() < 0.5)
                {
                    float gx = x + Range(random, -0.1f, 0.1f);
                    Icicle(mesh, rime, new Vector3(gx, DeckY - 0.02f, NearZ(gx, DeckY) - 0.04f), Range(random, 0.2f, 0.7f), Range(random, 0.03f, 0.07f));
                }
            }
            // 水際の海氷のかけら（船の手前に押し寄せて傾く。船の当たりの外に出ないように切る）。
            for (int i = 0; i < 16; i++)
            {
                var size = new Vector3(Range(random, 0.8f, 2.2f), Range(random, 0.35f, 0.9f), Range(random, 0.8f, 1.8f));
                Hull block = Weathered(random, -size * 0.5f, size * 0.5f, new Wear(4, 0.3f, 2, 0.2f, 0.3f, 0.3f));
                block.Transform(Matrix4x4.TRS(new Vector3(Range(random, 35.6f, 46.4f), Range(random, -6.3f, -5.2f), Range(random, -3.4f, -2.2f)),
                    Quaternion.Euler(Range(random, -25f, 25f), Range(random, -40f, 40f), Range(random, -30f, 30f)), Vector3.one));
                block.Cut(Vector3.left, -35.1f);
                block.Cut(Vector3.right, 46.95f);
                block.Cut(Vector3.up, -2f);
                block.Emit(mesh, seaIce);
            }
        }

        // ---- 背景: 遠くの氷山・パンケーキ氷・氷のかけら ----

        private static void Background(Transform root, System.Random random, Materials m, IList<Vector4> farIcebergs)
        {
            var bergs = new ForestMeshes(2);
            foreach (Vector4 berg in farIcebergs)
            {
                float half = berg.x * 0.5f;
                Hull hull = Hull.Box(new Vector3(berg.z - half, -9f, berg.w - half), new Vector3(berg.z + half, SeaLevel + berg.y, berg.w + half));
                int peaks = 3 + random.Next(3);
                for (int i = 0; i < peaks; i++)
                {
                    hull.Chip(new Vector3(Range(random, -1f, 1f), Range(random, 0.5f, 1.5f), Range(random, -1f, 1f)), Range(random, 0.1f, 0.35f) * berg.y);
                }
                for (int i = 0; i < 9; i++)
                {
                    hull.Chip(new Vector3(Range(random, -1f, 1f), Range(random, -0.4f, 0.6f), Range(random, -1f, 1f)), Range(random, 0.05f, 0.2f) * berg.x);
                }
                hull.Emit(bergs, (c, n) => n.y > 0.55f ? 0 : Hash(c) < 0.25f ? 1 : 0);
            }
            GameObject far = bergs.Place(Stage, "FarIcebergs", root, m.GlacierIce, m.BlueIce);
            far.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 海の氷（遊ぶ面の奥。崖・流氷・氷山・船の足もとは避ける）。
            var keepOut = new[]
            {
                new Rect(-48.5f, -3f, 25f, 20f), new Rect(-18.5f, -3f, 8f, 12f), new Rect(-5.5f, -3f, 11f, 12f), new Rect(11.5f, -3f, 9f, 13f),
                new Rect(25.5f, -3f, 7f, 12f), new Rect(34.5f, -3f, 13f, 9f),
            };
            var ice = new ForestMeshes(1);
            int placed = 0;
            for (int attempt = 0; attempt < 400 && placed < 90; attempt++)
            {
                var center = new Vector2(Range(random, -62f, 62f), Range(random, 2.5f, 40f));
                float radius = Range(random, 0.4f, 1.6f);
                if (Blocked(keepOut, center, radius))
                {
                    continue;
                }
                placed++;
                int seed = random.Next(1000);
                ice.Grid(0, 18, 3, (u, v) =>
                {
                    float angle = u * Mathf.PI * 2f;
                    float r = radius * v * (1f + 0.14f * (TerrainSculpt.Fbm(Mathf.Cos(angle) * 1.5f + seed, Mathf.Sin(angle) * 1.5f, seed, 2) - 0.5f));
                    float y = SeaLevel + 0.03f + 0.06f * TerrainSculpt.Smooth(0.6f, 0.92f, v) - 0.04f * TerrainSculpt.Smooth(0.92f, 1f, v);
                    return new Vector3(center.x + Mathf.Cos(angle) * r, y, center.y + Mathf.Sin(angle) * r);
                }, true);
            }
            int brash = 0;
            for (int attempt = 0; attempt < 300 && brash < 50; attempt++)
            {
                var center = new Vector2(Range(random, -62f, 62f), Range(random, 2.5f, 30f));
                var size = new Vector3(Range(random, 0.3f, 0.9f), Range(random, 0.2f, 0.5f), Range(random, 0.3f, 0.9f));
                if (Blocked(keepOut, center, size.x))
                {
                    continue;
                }
                brash++;
                Hull block = Weathered(random, -size * 0.5f, size * 0.5f, new Wear(4, 0.15f, 1, 0.1f, 0.15f, 0.15f));
                block.Transform(Matrix4x4.TRS(new Vector3(center.x, SeaLevel + Range(random, -0.05f, 0.08f), center.y),
                    Quaternion.Euler(Range(random, -15f, 15f), Range(random, 0f, 360f), Range(random, -15f, 15f)), Vector3.one));
                block.Emit(ice, 0);
            }
            GameObject pancakes = ice.Place(Stage, "PancakeIce", root, m.SeaIce);
            pancakes.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static bool Blocked(Rect[] keepOut, Vector2 center, float radius)
        {
            foreach (Rect rect in keepOut)
            {
                if (center.x + radius > rect.xMin && center.x - radius < rect.xMax && center.y + radius > rect.yMin && center.y - radius < rect.yMax)
                {
                    return true;
                }
            }
            return false;
        }

        // ---- 道具 ----

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        private static float Sq(float v)
        {
            return v * v;
        }

        // 位置から決まる 0〜1 の値（面の色分け）。
        private static float Hash(Vector3 p)
        {
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(p.x * 37f) * 73856093u ^ (uint)Mathf.RoundToInt(p.y * 37f) * 19349663u ^ (uint)Mathf.RoundToInt(p.z * 37f) * 83492791u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (h & 0xFFFFu) / 65535f;
            }
        }
    }
}
