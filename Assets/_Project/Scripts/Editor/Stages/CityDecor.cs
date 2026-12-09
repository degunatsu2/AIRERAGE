using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// ビル街の昼夜（CityStages。SKYLINE）の足場の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる
    /// 第 3 弾。docs/16 6.23 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、実物の構造から作る:
    /// - 超高層ビル（左右の塔）: ユニット式のガラスのカーテンウォール。方立（縦の枠）は柱の間隔ごと、無目（横の枠）は階ごとと腰の
    ///   ガラス（スパンドレル）の上。いちばん上は設備の階を隠す傾けたルーバーと、アルミの笠木の帯。ガラスは自前のシェーダー
    ///   （Airerage/CurtainWall）で、空と街の映り込み・板ごとのゆがみ・ブラインド・夜の窓の明かり。
    /// - 事務所ビル（左右の中くらいのビル）: 日本の事務所ビルに多い、プレキャストコンクリートの腰の帯と横に続く窓（横連窓）。
    /// - 真ん中のビル: 下はカーテンウォール。くりぬいた階は、柱を奥へ下げた吹き抜けのスカイロビー（石の床・白い天井・奥のガラス）。
    ///   上の階はルーバーで覆った設備の階。
    /// - 屋上（遊ぶ面の奥）: 塔屋（階段室と、奥のエレベーターの機械室）、通信のアンテナと避雷針、赤い航空障害灯、FRP のパネル
    ///   タンク（1m 角の板を組んだ高架水槽）と鋼の架台、事務所ビルの空調の室外機の列と架台・キュービクル（受変電設備）・冷却塔、
    ///   パラペットとアルミの笠木、ルーフドレン。
    /// - 浮いた足場: 鋼の床の歩廊（溝形鋼の桁・縞鋼板・下の横桁・奥の手すり）、ヘリポートの甲板（緑の床に黄色の枠と H）、
    ///   バルコニー（縞鋼板と方杖）、タワークレーンのジブ（三角の組の骨組み・歩廊）と、奥の格子のマスト・旋回体・運転室・A フレーム・
    ///   吊りの棒・カウンターウエイト。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（奥行きの z は自由。刺さる足場の正面は z −2.0 で縁に合わせ、上の面は当たりの上の面の
    /// 少し下）。遊ぶ面の奥（z が 2.4 より奥）は背景として当たりの外へ出てよい。
    /// </summary>
    internal static class CityDecor
    {
        private const string Stage = "CitySkyline";

        /// <summary>刺さる足場の正面（方立・無目・帯の表）と、ガラスの面。</summary>
        private const float Front = -2f;
        private const float GlassZ = -1.86f;
        private const float OfficeGlassZ = -1.75f;

        /// <summary>遊ぶ面の奥の端（地形の箱の奥 2.0 に余裕を足した所）。ここより奥は当たりの外に出てよい。</summary>
        private const float Behind = 2.6f;

        /// <summary>階の高さと、腰のガラスの割合（床から 1.12m）。</summary>
        private const float FloorHeight = 4f;
        private const float SpandrelFraction = 0.28f;

        /// <summary>事務所ビルのプレキャストコンクリートの腰の帯の高さ（階ごと）と出。</summary>
        private const float OfficeBand = 1.3f;

        /// <summary>塔の上の設備の階（ルーバーと笠木の帯）の高さ。</summary>
        private const float CrownHeight = 2.6f;

        /// <summary>真ん中のビルのくりぬいた階（スカイロビー）の床と天井、奥のガラスの面。</summary>
        private const float LobbyFloor = -10f;
        private const float LobbyCeiling = -4f;
        private const float LobbyGlassZ = 3.5f;

        private enum Kind
        {
            Tower,
            Office,
            Plaza,
        }

        private readonly struct Building
        {
            public readonly string Name;
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float Top;
            public readonly Kind Kind;
            public readonly int Bays;
            public readonly int SideBays;

            public Building(string name, float minX, float maxX, float top, Kind kind, int bays, int sideBays)
            {
                Name = name;
                MinX = minX;
                MaxX = maxX;
                Top = top;
                Kind = kind;
                Bays = bays;
                SideBays = sideBays;
            }

            public float Bay => (MaxX - MinX) / Bays;
            public float Back => Front + SideBays * Bay;
        }

        // 地形のビル（CityStages.Terrain の Tower・Office・Plaza〈とその下の PlazaBase〉）。柱の間隔は幅を割り切る数で、奥行きも同じ間隔の数。
        private static readonly Building[] Buildings =
        {
            new Building("TowerWest", -46f, -35f, 15f, Kind.Tower, 8, 8),
            new Building("OfficeWest", -29f, -18f, 4f, Kind.Office, 6, 6),
            new Building("Plaza", -9f, 9f, 0f, Kind.Plaza, 12, 9),
            new Building("OfficeEast", 18f, 29f, 4f, Kind.Office, 6, 6),
            new Building("TowerEast", 35f, 46f, 15f, Kind.Tower, 8, 8),
        };

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int Alu = 0;
        private const int Precast = 1;
        private const int Roof = 2;
        private const int Steel = 3;
        private const int Paint = 4;
        private const int Dark = 5;
        private const int Frp = 6;
        private const int CraneYellow = 7;
        private const int Concrete = 8;
        private const int DeckGreen = 9;
        private const int Marking = 10;
        private const int Stone = 11;
        private const int Soffit = 12;
        private const int Plenum = 13;
        private const int CabGlass = 14;
        private const int Bush = 15;
        private const int RedLight = 16;
        private const int GreenLight = 17;
        private const int Lamp = 18;
        private const int PartCount = 19;

        public static void Dress(StageDecor decor, bool night)
        {
            HideTerrain(decor);
            var root = new GameObject("SkylineModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor, night);

            var facades = new TerrainSculpt.BoxBatch(PartCount);
            var rooftops = new TerrainSculpt.BoxBatch(PartCount);
            var curves = new ForestMeshes(PartCount);
            var decks = new TerrainSculpt.BoxBatch(PartCount);
            var crane = new TerrainSculpt.BoxBatch(PartCount);
            foreach (Building b in Buildings)
            {
                switch (b.Kind)
                {
                    case Kind.Tower:
                        CurtainWall(root, decor, night, b, CityStreet.Ground, b.Top - CrownHeight, facades, Glass(decor, night, "CityTowerGlass", b));
                        Crown(facades, b, b.Top - CrownHeight, b.Top);
                        break;
                    case Kind.Office:
                        OfficeFacade(root, decor, night, b, facades);
                        break;
                    default:
                        PlazaFacade(root, decor, night, b, facades, curves);
                        break;
                }
                RoofAndParapet(facades, b);
            }
            for (int side = 0; side < 2; side++)
            {
                var kit = new Kit(rooftops, curves, side == 1);
                TowerRoof(kit);
                OfficeRoof(kit);
                var deckKit = new Kit(decks, curves, side == 1);
                Balcony(deckKit);
                SkyBridge(deckKit);
                Helideck(deckKit);
            }
            PlazaRoof(new Kit(rooftops, curves, false));
            Crane(new Kit(crane, curves, false));

            Place(facades, decor, root, "SkylineFacades", parts);
            Place(rooftops, decor, root, "SkylineRooftops", parts);
            Place(decks, decor, root, "SkylineDecks", parts);
            Place(crane, decor, root, "SkylineCrane", parts);
            curves.Place(Stage, "SkylineCurves", root, parts);
        }

        // 地形の箱の見た目をすべて外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。秋の森・火口・雪原と海と同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("ビル街の地形（Terrain）が見つからない");
            }
            foreach (Transform box in terrain.transform)
            {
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

        // ---- 材質（ガラスのほかは Airerage/TerrainRock。写真の絵は世界の位置から投影する） ----

        private static Material[] Parts(StageDecor decor, bool night)
        {
            // 夜は面の色を暗く（街の明かりとネオンの中で、足場のビルが黒い影の塊に沈みすぎない程度）。
            float k = night ? 0.62f : 1f;
            var parts = new Material[PartCount];
            // アルミの方立・無目・笠木・ルーバー（明るい灰色、少しつや）。
            parts[Alu] = Surface(decor, "SkylineAluminum", Scale(new Color(0.7f, 0.72f, 0.75f), k), Scale(new Color(0.55f, 0.57f, 0.6f), k),
                Scale(new Color(0.78f, 0.8f, 0.82f), k), TerrainSculpt.Photos.Concrete, 0.8f, 0.25f, m => m.SetFloat("_Gloss", 0.35f));
            // プレキャストコンクリートの帯とパラペット（明るいベージュ灰。目地と汚れは写真の絵）。
            parts[Precast] = Surface(decor, "SkylinePrecast", Scale(new Color(0.68f, 0.65f, 0.6f), k), Scale(new Color(0.5f, 0.48f, 0.45f), k),
                Scale(new Color(0.72f, 0.7f, 0.66f), k), TerrainSculpt.Photos.Concrete, 0.6f, 0.7f, null);
            // 屋上の押さえコンクリート（灰色。上の面は少し明るい）。
            parts[Roof] = Surface(decor, "SkylineRoof", Scale(new Color(0.5f, 0.5f, 0.49f), k), Scale(new Color(0.38f, 0.38f, 0.37f), k),
                Scale(new Color(0.6f, 0.6f, 0.58f), k), TerrainSculpt.Photos.Concrete, 0.45f, 0.8f, null);
            // 溶融亜鉛めっきの鋼（架台・歩廊・手すり。縞鋼板の写真）。
            parts[Steel] = Surface(decor, "SkylineSteel", Scale(new Color(0.52f, 0.54f, 0.55f), k), Scale(new Color(0.4f, 0.42f, 0.43f), k),
                Scale(new Color(0.6f, 0.62f, 0.63f), k), TerrainSculpt.Photos.MetalPlate, 0.6f, 0.6f, m => m.SetFloat("_Gloss", 0.25f));
            // 設備と塔屋の塗装（明るいアイボリー。錆の点は写真の絵）。
            parts[Paint] = Surface(decor, "SkylinePaint", Scale(new Color(0.8f, 0.79f, 0.74f), k), Scale(new Color(0.64f, 0.63f, 0.6f), k),
                Scale(new Color(0.84f, 0.83f, 0.8f), k), TerrainSculpt.Photos.RustyMetal, 0.5f, 0.35f, m => m.SetFloat("_Gloss", 0.2f));
            // 暗い所（室外機の吸い込みの奥・ルーバーの奥・扉の目地・ファンの網）。
            parts[Dark] = Surface(decor, "SkylineDark", new Color(0.06f, 0.065f, 0.07f), new Color(0.04f, 0.045f, 0.05f),
                new Color(0.08f, 0.085f, 0.09f), TerrainSculpt.Photos.MetalPlate, 0.6f, 0.3f, null);
            // FRP のパネルタンク（淡い青みの灰色。少しつや）。
            parts[Frp] = Surface(decor, "SkylineFrp", Scale(new Color(0.74f, 0.78f, 0.8f), k), Scale(new Color(0.58f, 0.62f, 0.66f), k),
                Scale(new Color(0.8f, 0.83f, 0.85f), k), TerrainSculpt.Photos.Concrete, 1f, 0.2f, m => m.SetFloat("_Gloss", 0.3f));
            // タワークレーンの黄色の塗装（汚れと錆の筋は写真の絵）。
            parts[CraneYellow] = Surface(decor, "SkylineCraneYellow", Scale(new Color(0.92f, 0.66f, 0.12f), k), Scale(new Color(0.7f, 0.48f, 0.08f), k),
                Scale(new Color(0.95f, 0.72f, 0.2f), k), TerrainSculpt.Photos.RustyPaintedMetal, 0.4f, 0.35f, m => m.SetFloat("_Gloss", 0.25f));
            // カウンターウエイトと台座のコンクリート。
            parts[Concrete] = Surface(decor, "SkylineConcrete", Scale(new Color(0.58f, 0.58f, 0.56f), k), Scale(new Color(0.44f, 0.44f, 0.43f), k),
                Scale(new Color(0.62f, 0.62f, 0.6f), k), TerrainSculpt.Photos.Concrete, 0.5f, 0.8f, null);
            // ヘリポートの緑の床と、黄色の標識（夜光塗料）。
            parts[DeckGreen] = Surface(decor, "SkylineHeliDeck", Scale(new Color(0.2f, 0.32f, 0.26f), k), Scale(new Color(0.15f, 0.24f, 0.2f), k),
                Scale(new Color(0.22f, 0.36f, 0.29f), k), TerrainSculpt.Photos.Concrete, 0.7f, 0.5f, null);
            parts[Marking] = Surface(decor, "SkylineMarking", new Color(0.95f, 0.78f, 0.15f), new Color(0.85f, 0.68f, 0.1f),
                new Color(0.98f, 0.82f, 0.2f), TerrainSculpt.Photos.Concrete, 0.7f, 0.3f, null);
            // 石の床（磨いた御影石。つや）と、白い天井。
            parts[Stone] = Surface(decor, "SkylineStone", Scale(new Color(0.55f, 0.53f, 0.52f), k), Scale(new Color(0.42f, 0.4f, 0.4f), k),
                Scale(new Color(0.62f, 0.6f, 0.58f), k), TerrainSculpt.Photos.Concrete, 1.4f, 0.5f, m => m.SetFloat("_Gloss", 0.6f));
            parts[Soffit] = Surface(decor, "SkylineSoffit", Scale(new Color(0.86f, 0.86f, 0.84f), k), Scale(new Color(0.75f, 0.75f, 0.73f), k),
                Scale(new Color(0.88f, 0.88f, 0.86f), k), TerrainSculpt.Photos.Concrete, 0.8f, 0.15f, m => m.SetFloat("_Ambient", 1.3f));
            // ルーバーの奥（設備の階）。夜は奥がネオンの色にうっすら光る（LED の間接照明）。
            parts[Plenum] = night
                ? Emissive("SkylinePlenumGlow", new Color(0.55f, 0.2f, 0.75f), 0.5f, decor.Folder)
                : Surface(decor, "SkylinePlenum", new Color(0.1f, 0.11f, 0.12f), new Color(0.07f, 0.08f, 0.09f), new Color(0.12f, 0.13f, 0.14f),
                    TerrainSculpt.Photos.Concrete, 0.6f, 0.2f, null);
            // 運転室・塔屋の小さな窓のガラス（暗く、強いつや）。
            parts[CabGlass] = Surface(decor, "SkylineCabGlass", new Color(0.1f, 0.14f, 0.2f), new Color(0.08f, 0.1f, 0.14f),
                new Color(0.1f, 0.14f, 0.2f), TerrainSculpt.Photos.Concrete, 1f, 0f, m => m.SetFloat("_Gloss", 1f));
            // 屋上緑化の植え込み（葉の写真）。
            parts[Bush] = Surface(decor, "SkylineBush", Scale(new Color(0.24f, 0.38f, 0.18f), k), Scale(new Color(0.14f, 0.24f, 0.1f), k),
                Scale(new Color(0.32f, 0.46f, 0.22f), k), TerrainSculpt.Photos.Grass, 0.5f, 0.8f, m => m.SetFloat("_PhotoColor", 0.5f));
            // 光（赤い航空障害灯・ヘリポートの縁の灯・天井と扉の上の灯）。昼は弱く、夜は強く光る。
            parts[RedLight] = Emissive("SkylineObstructionLight", new Color(1f, 0.12f, 0.08f), night ? 4f : 1.6f, decor.Folder);
            parts[GreenLight] = Emissive("SkylineHeliLight", new Color(0.3f, 1f, 0.45f), night ? 2.6f : 0.8f, decor.Folder);
            parts[Lamp] = Emissive("SkylineLamp", new Color(1f, 0.93f, 0.8f), night ? 1.4f : 1.1f, decor.Folder);
            return parts;
        }

        private static Color Scale(Color c, float k)
        {
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }

        private static Material Surface(StageDecor decor, string name, Color color, Color dark, Color top, string photo, float scale, float strength,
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
                m.SetFloat("_Ambient", 1f);
                TerrainSculpt.ApplyPhotos(m, photo, photo, scale, strength, strength);
                m.SetFloat("_PhotoColor", 0f);
                m.SetFloat("_DirectLight", 1f);
                m.SetFloat("_PointLights", 0f);
                m.SetFloat("_Gloss", 0f);
                m.SetFloat("_WetHeight", -10000f);
                m.SetColor("_WetTint", Color.white);
                m.SetVector("_DepthShade", new Vector4(0f, 1f, 0f, 0f));
                extra?.Invoke(m);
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

        // ガラスのカーテンウォールの材質（昼は空と街の映り込み、夜は窓ごとの明かり）。
        private static Material Glass(StageDecor decor, bool night, string name, Building b)
        {
            // 事務所ビルの格子は窓の上の端（帯の下の端）から下へ 4m ずつ。下の 1.3m は帯の後ろに隠れる所。
            float spandrel = b.Kind == Kind.Office ? OfficeBand / FloorHeight : SpandrelFraction;
            return GlassMaterial(decor, night, name, new Vector4(b.Bay, FloorHeight, spandrel, 0f), b.Kind);
        }

        private static Material GlassMaterial(StageDecor decor, bool night, string name, Vector4 cell, Kind kind)
        {
            bool lobby = cell.y > FloorHeight;
            return SandboxWireSceneBuilder.LoadOrCreateShaderMaterial(name, "Airerage/CurtainWall", m =>
            {
                m.SetVector("_Cell", cell);
                // スカイロビーの高い板は窓ごとの明かりにしない（夜も中の灯りがかすかに透けるだけ）。
                m.SetFloat("_Night", night && !lobby ? 1f : 0f);
                m.SetFloat("_WindowBoost", 1.6f);
                m.SetFloat("_Wobble", 0.06f);
                m.SetFloat("_Pillow", 0.05f);
                m.SetFloat("_SunGloss", 3f);
                if (night && lobby)
                {
                    m.SetColor("_ZenithColor", new Color(0.02f, 0.015f, 0.05f));
                    m.SetColor("_HorizonColor", new Color(0.12f, 0.05f, 0.16f));
                    m.SetColor("_CityColor", new Color(0.06f, 0.04f, 0.08f));
                    m.SetColor("_GroundColor", new Color(0.08f, 0.04f, 0.1f));
                    m.SetColor("_InteriorColor", new Color(0.07f, 0.06f, 0.05f));
                    m.SetColor("_SpandrelColor", new Color(0.05f, 0.045f, 0.04f));
                    m.SetColor("_BlindColor", new Color(0.05f, 0.05f, 0.06f));
                    m.SetFloat("_Reflectance", 0.12f);
                    m.SetFloat("_Blinds", 0f);
                    m.SetFloat("_CeilingGlow", 0.25f);
                    return;
                }
                if (night)
                {
                    // 夜空と、下のネオンの街の照り返し（紫）。
                    m.SetColor("_ZenithColor", new Color(0.02f, 0.015f, 0.05f));
                    m.SetColor("_HorizonColor", new Color(0.17f, 0.07f, 0.21f));
                    m.SetColor("_CityColor", new Color(0.07f, 0.045f, 0.1f));
                    m.SetColor("_GroundColor", new Color(0.12f, 0.05f, 0.15f));
                    m.SetColor("_InteriorColor", new Color(0.012f, 0.012f, 0.018f));
                    m.SetColor("_SpandrelColor", new Color(0.012f, 0.012f, 0.02f));
                    m.SetColor("_BlindColor", new Color(0.05f, 0.05f, 0.06f));
                    m.SetFloat("_Reflectance", kind == Kind.Office ? 0.2f : 0.3f);
                    m.SetFloat("_Blinds", 0f);
                    m.SetFloat("_CeilingGlow", 0f);
                    return;
                }
                switch (kind)
                {
                    case Kind.Tower:
                        // 青い熱線反射ガラス（外の映り込みが主で、中はほとんど見えない）。
                        m.SetColor("_ZenithColor", new Color(0.26f, 0.44f, 0.76f));
                        m.SetColor("_HorizonColor", new Color(0.66f, 0.76f, 0.88f));
                        m.SetColor("_CityColor", new Color(0.46f, 0.54f, 0.66f));
                        m.SetColor("_GroundColor", new Color(0.34f, 0.39f, 0.47f));
                        m.SetColor("_InteriorColor", new Color(0.07f, 0.09f, 0.12f));
                        m.SetColor("_SpandrelColor", new Color(0.09f, 0.12f, 0.17f));
                        m.SetColor("_BlindColor", new Color(0.58f, 0.6f, 0.6f));
                        m.SetFloat("_Reflectance", 0.55f);
                        m.SetFloat("_Blinds", 0.12f);
                        m.SetFloat("_CeilingGlow", 0.12f);
                        break;
                    case Kind.Office:
                        // 緑がかった灰色の普通のガラス（中が透けやすい）。
                        m.SetColor("_ZenithColor", new Color(0.3f, 0.44f, 0.56f));
                        m.SetColor("_HorizonColor", new Color(0.58f, 0.66f, 0.7f));
                        m.SetColor("_CityColor", new Color(0.42f, 0.47f, 0.5f));
                        m.SetColor("_GroundColor", new Color(0.32f, 0.35f, 0.38f));
                        m.SetColor("_InteriorColor", new Color(0.08f, 0.09f, 0.1f));
                        m.SetColor("_SpandrelColor", new Color(0.07f, 0.08f, 0.09f));
                        m.SetColor("_BlindColor", new Color(0.62f, 0.6f, 0.55f));
                        m.SetFloat("_Reflectance", 0.32f);
                        m.SetFloat("_Blinds", 0.25f);
                        m.SetFloat("_CeilingGlow", 0.2f);
                        break;
                    default:
                        if (lobby)
                        {
                            // スカイロビーの透明なガラス（中の明るい石の壁と照明が透ける）。
                            m.SetColor("_ZenithColor", new Color(0.4f, 0.52f, 0.7f));
                            m.SetColor("_HorizonColor", new Color(0.74f, 0.8f, 0.86f));
                            m.SetColor("_CityColor", new Color(0.46f, 0.5f, 0.56f));
                            m.SetColor("_GroundColor", new Color(0.2f, 0.2f, 0.22f));
                            m.SetColor("_InteriorColor", new Color(0.34f, 0.31f, 0.27f));
                            m.SetColor("_SpandrelColor", new Color(0.3f, 0.28f, 0.25f));
                            m.SetFloat("_Reflectance", 0.12f);
                            m.SetFloat("_Blinds", 0f);
                            m.SetFloat("_CeilingGlow", 0.5f);
                            break;
                        }
                        // 銀色の反射ガラス。
                        m.SetColor("_ZenithColor", new Color(0.38f, 0.52f, 0.74f));
                        m.SetColor("_HorizonColor", new Color(0.78f, 0.82f, 0.88f));
                        m.SetColor("_CityColor", new Color(0.54f, 0.58f, 0.64f));
                        m.SetColor("_GroundColor", new Color(0.38f, 0.4f, 0.44f));
                        m.SetColor("_InteriorColor", new Color(0.07f, 0.08f, 0.09f));
                        m.SetColor("_SpandrelColor", new Color(0.11f, 0.12f, 0.14f));
                        m.SetColor("_BlindColor", new Color(0.6f, 0.6f, 0.58f));
                        m.SetFloat("_Reflectance", 0.6f);
                        m.SetFloat("_Blinds", 0.1f);
                        m.SetFloat("_CeilingGlow", 0.1f);
                        break;
                }
            }, decor.Folder);
        }

        // ---- 外壁 ----

        // ユニット式のカーテンウォール（正面と左右の横の面）: ガラスの板（格子の原点はビルの左の正面の角、高さは glassTop）と、方立・無目。
        private static void CurtainWall(Transform root, StageDecor decor, bool night, Building b, float bottom, float glassTop, TerrainSculpt.BoxBatch f,
            Material glass)
        {
            float bay = b.Bay;
            float back = b.Back;
            GlassPanes(root, b.Name + "Glass", new Vector3(b.MinX, glassTop, Front), glass, b, bottom, glassTop, GlassZ, 0.14f);
            // 方立（縦の枠）。角は太く、内側に収める。塔は設備の階のルーバーの奥まで（ルーバーの支え）。
            float mullionTop = b.Kind == Kind.Tower ? b.Top - 0.62f : glassTop;
            for (int k = 0; k <= b.Bays; k++)
            {
                float x = b.MinX + k * bay;
                float x0 = k == 0 ? b.MinX : k == b.Bays ? b.MaxX - 0.18f : x - 0.05f;
                float x1 = k == 0 ? b.MinX + 0.18f : k == b.Bays ? b.MaxX : x + 0.05f;
                AddBox(f, x0, x1, bottom, mullionTop, Front, GlassZ, Alu);
            }
            for (int side = 0; side < 2; side++)
            {
                float sx0 = side == 0 ? b.MinX : b.MaxX - 0.14f;
                float sx1 = side == 0 ? b.MinX + 0.14f : b.MaxX;
                for (int k = 0; k <= b.SideBays; k++)
                {
                    float z = Front + k * bay;
                    float z0 = k == 0 ? Front : k == b.SideBays ? back - 0.18f : z - 0.05f;
                    float z1 = k == 0 ? Front + 0.18f : k == b.SideBays ? back : z + 0.05f;
                    AddBox(f, sx0, sx1, bottom, mullionTop, z0, z1, Alu);
                }
            }
            // 無目（横の枠）: 階ごと（太い）と、腰のガラスの上（細い）。
            for (float y = glassTop; y > bottom + 0.1f; y -= FloorHeight)
            {
                float y0 = Mathf.Max(bottom, y - 0.07f);
                float y1 = Mathf.Min(glassTop, y + 0.07f);
                AddBox(f, b.MinX, b.MaxX, y0, y1, Front, GlassZ, Alu);
                AddBox(f, b.MinX, b.MinX + 0.14f, y0, y1, Front, back, Alu);
                AddBox(f, b.MaxX - 0.14f, b.MaxX, y0, y1, Front, back, Alu);
                float waist = y - FloorHeight + FloorHeight * SpandrelFraction;
                if (waist > bottom + 0.05f)
                {
                    AddBox(f, b.MinX, b.MaxX, waist - 0.025f, waist + 0.025f, Front + 0.05f, GlassZ, Alu);
                    AddBox(f, b.MinX + 0.04f, b.MinX + 0.14f, waist - 0.025f, waist + 0.025f, Front, back, Alu);
                    AddBox(f, b.MaxX - 0.14f, b.MaxX - 0.04f, waist - 0.025f, waist + 0.025f, Front, back, Alu);
                }
            }
        }

        // ガラスの板（正面と左右の横の面の 3 枚の四角）。格子の原点（origin）を物体の位置にする（シェーダーが板の格子とビルごとの
        // 明かりの色を物体の位置から決める）。inset は横の面のガラスの、ビルの端からの奥まり。
        private static void GlassPanes(Transform root, string name, Vector3 origin, Material glass, Building b, float bottom, float top, float glassZ,
            float inset)
        {
            var mesh = new ForestMeshes(1);
            float back = b.Back;
            Quad(mesh, 0, origin, new Vector3(b.MinX, bottom, glassZ), new Vector3(b.MaxX, bottom, glassZ), new Vector3(b.MaxX, top, glassZ),
                new Vector3(b.MinX, top, glassZ), Vector3.back);
            float left = b.MinX + inset;
            float right = b.MaxX - inset;
            Quad(mesh, 0, origin, new Vector3(left, bottom, Front), new Vector3(left, bottom, back), new Vector3(left, top, back),
                new Vector3(left, top, Front), Vector3.left);
            Quad(mesh, 0, origin, new Vector3(right, bottom, Front), new Vector3(right, bottom, back), new Vector3(right, top, back),
                new Vector3(right, top, Front), Vector3.right);
            GameObject go = mesh.Place(Stage, name, root, glass);
            go.transform.position = origin;
        }

        private static void Quad(ForestMeshes mesh, int part, Vector3 origin, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            mesh.Face(part, new[] { a - origin, b - origin, c - origin, d - origin }, outward);
        }

        // 塔のいちばん上: 設備の階を隠す傾けたルーバー（奥は暗い。夜はうっすら光る）と、アルミの笠木の帯。
        private static void Crown(TerrainSculpt.BoxBatch f, Building b, float bottom, float top)
        {
            float back = b.Back;
            float bandBottom = top - 0.62f;
            // 笠木の帯（正面・左右・奥）。上の面は当たりの上の面の少し下。
            AddBox(f, b.MinX, b.MaxX, bandBottom, top - 0.02f, Front, -1.7f, Alu, true);
            AddBox(f, b.MinX, b.MinX + 0.3f, bandBottom, top - 0.02f, -1.7f, back, Alu, true);
            AddBox(f, b.MaxX - 0.3f, b.MaxX, bandBottom, top - 0.02f, -1.7f, back, Alu, true);
            Louvers(f, b, bottom, bandBottom);
        }

        // 傾けたルーバーの羽根（前の縁が下がる。雨を外へ流す向き）と、奥の暗い面。
        private static void Louvers(TerrainSculpt.BoxBatch f, Building b, float bottom, float top)
        {
            float back = b.Back;
            AddBox(f, b.MinX + 0.18f, b.MaxX - 0.18f, bottom, top, -1.62f, -1.5f, Plenum);
            AddBox(f, b.MinX + 0.36f, b.MinX + 0.48f, bottom, top, -1.5f, back - 0.2f, Plenum);
            AddBox(f, b.MaxX - 0.48f, b.MaxX - 0.36f, bottom, top, -1.5f, back - 0.2f, Plenum);
            for (float y = bottom + 0.17f; y < top - 0.1f; y += 0.33f)
            {
                f.Add(new Vector3((b.MinX + b.MaxX) * 0.5f, y, -1.84f), new Vector3(b.MaxX - b.MinX - 0.02f, 0.05f, 0.28f), Alu,
                    Quaternion.Euler(-35f, 0f, 0f), true, false);
                f.Add(new Vector3(b.MinX + 0.17f, y, (Front + back) * 0.5f), new Vector3(0.28f, 0.05f, back - Front - 0.02f), Alu,
                    Quaternion.Euler(0f, 0f, 35f), true, false);
                f.Add(new Vector3(b.MaxX - 0.17f, y, (Front + back) * 0.5f), new Vector3(0.28f, 0.05f, back - Front - 0.02f), Alu,
                    Quaternion.Euler(0f, 0f, -35f), true, false);
            }
        }

        // 事務所ビル: プレキャストコンクリートの腰の帯（上の階から 1.3m ずつ）と、その間に横へ続く窓（横連窓）。角はコンクリートの柱形。
        private static void OfficeFacade(Transform root, StageDecor decor, bool night, Building b, TerrainSculpt.BoxBatch f)
        {
            float back = b.Back;
            float bay = b.Bay;
            const float band = OfficeBand;
            const float depth = 0.25f;
            float glassTop = b.Top - band;
            GlassPanes(root, b.Name + "Glass", new Vector3(b.MinX, glassTop, Front), Glass(decor, night, "CityOfficeGlass", b), b, CityStreet.Ground,
                glassTop, OfficeGlassZ, depth);
            for (float y = b.Top; y > CityStreet.Ground + 0.5f; y -= FloorHeight)
            {
                float y1 = y >= b.Top ? b.Top - 0.02f : y;
                AddBox(f, b.MinX, b.MaxX, y - band, y1, Front, OfficeGlassZ, Precast, true);
                AddBox(f, b.MinX, b.MinX + depth, y - band, y1, OfficeGlassZ, back, Precast, true);
                AddBox(f, b.MaxX - depth, b.MaxX, y - band, y1, OfficeGlassZ, back, Precast, true);
                // 窓の下の水切り（アルミの細い板）。
                float sill = y - FloorHeight;
                if (sill > CityStreet.Ground + 0.5f)
                {
                    AddBox(f, b.MinX + 0.3f, b.MaxX - 0.3f, sill, sill + 0.06f, -1.88f, OfficeGlassZ, Alu);
                }
            }
            // 角の柱形（コンクリート）と、窓の方立（アルミ）。
            AddBox(f, b.MinX, b.MinX + 0.3f, CityStreet.Ground, glassTop, Front, Front + 0.3f, Precast);
            AddBox(f, b.MaxX - 0.3f, b.MaxX, CityStreet.Ground, glassTop, Front, Front + 0.3f, Precast);
            for (int k = 1; k < b.Bays; k++)
            {
                float x = b.MinX + k * bay;
                AddBox(f, x - 0.04f, x + 0.04f, CityStreet.Ground, glassTop, -1.8f, OfficeGlassZ, Alu);
            }
            for (int k = 1; k <= b.SideBays; k++)
            {
                float z = Front + k * bay;
                if (k == b.SideBays)
                {
                    // 奥の角の柱形。
                    AddBox(f, b.MinX, b.MinX + depth, CityStreet.Ground, glassTop, back - 0.3f, back, Precast);
                    AddBox(f, b.MaxX - depth, b.MaxX, CityStreet.Ground, glassTop, back - 0.3f, back, Precast);
                    continue;
                }
                // 横の面の方立（ガラスの面から帯の面の 0.05m 手前まで。正面の方立と同じ出）。
                AddBox(f, b.MinX + 0.2f, b.MinX + depth, CityStreet.Ground, glassTop, z - 0.04f, z + 0.04f, Alu);
                AddBox(f, b.MaxX - depth, b.MaxX - 0.2f, CityStreet.Ground, glassTop, z - 0.04f, z + 0.04f, Alu);
            }
        }

        // 真ん中のビル: 下はカーテンウォール、くりぬいた階は柱を奥へ下げたスカイロビー、上の階はルーバーの設備の階。
        private static void PlazaFacade(Transform root, StageDecor decor, bool night, Building b, TerrainSculpt.BoxBatch f, ForestMeshes curves)
        {
            float back = b.Back;
            const float slabBand = 0.8f;
            float glassTop = LobbyFloor - slabBand;
            CurtainWall(root, decor, night, b, CityStreet.Ground, glassTop, f, Glass(decor, night, "CityPlazaGlass", b));
            // ロビーの床の縁（石張りの床の帯）と床。
            AddBox(f, b.MinX, b.MaxX, glassTop, LobbyFloor - 0.02f, Front, -1.7f, Stone, true);
            AddBox(f, b.MinX, b.MinX + 0.3f, glassTop, LobbyFloor - 0.02f, -1.7f, back, Stone, true);
            AddBox(f, b.MaxX - 0.3f, b.MaxX, glassTop, LobbyFloor - 0.02f, -1.7f, back, Stone, true);
            AddBox(f, b.MinX + 0.3f, b.MaxX - 0.3f, LobbyFloor - 0.3f, LobbyFloor - 0.02f, -1.7f, LobbyGlassZ + 0.3f, Stone);
            // 天井（白い金属の板。下から見える）と、上の設備の階（ルーバーと笠木の帯、下の縁の帯）。
            AddBox(f, b.MinX + 0.3f, b.MaxX - 0.3f, LobbyCeiling, LobbyCeiling + 0.2f, -1.7f, LobbyGlassZ + 0.3f, Soffit, true);
            AddBox(f, b.MinX, b.MaxX, b.Top - 0.62f, b.Top - 0.02f, Front, -1.7f, Alu, true);
            AddBox(f, b.MinX, b.MinX + 0.3f, b.Top - 0.62f, b.Top - 0.02f, -1.7f, back, Alu, true);
            AddBox(f, b.MaxX - 0.3f, b.MaxX, b.Top - 0.62f, b.Top - 0.02f, -1.7f, back, Alu, true);
            AddBox(f, b.MinX, b.MaxX, LobbyCeiling, LobbyCeiling + 0.3f, Front, -1.7f, Alu, true);
            AddBox(f, b.MinX, b.MinX + 0.3f, LobbyCeiling, LobbyCeiling + 0.3f, -1.7f, back, Alu, true);
            AddBox(f, b.MaxX - 0.3f, b.MaxX, LobbyCeiling, LobbyCeiling + 0.3f, -1.7f, back, Alu, true);
            Louvers(f, b, LobbyCeiling + 0.3f, b.Top - 0.62f);
            for (int k = 0; k <= b.Bays; k++)
            {
                float x = b.MinX + k * b.Bay;
                float x0 = k == 0 ? b.MinX : k == b.Bays ? b.MaxX - 0.18f : x - 0.05f;
                float x1 = k == 0 ? b.MinX + 0.18f : k == b.Bays ? b.MaxX : x + 0.05f;
                AddBox(f, x0, x1, LobbyCeiling + 0.3f, b.Top - 0.62f, Front, GlassZ, Alu);
            }
            // スカイロビーの奥のガラス（天井まで 1 枚の高い板。中の明るい石の壁と照明が透ける）と、方立・扉の上の無目。
            var lobby = new Building(b.Name, b.MinX + 0.3f, b.MaxX - 0.3f, b.Top, b.Kind, b.Bays, b.SideBays);
            var mesh = new ForestMeshes(1);
            var origin = new Vector3(b.MinX, LobbyFloor, LobbyGlassZ);
            Quad(mesh, 0, origin, new Vector3(lobby.MinX, LobbyFloor, LobbyGlassZ), new Vector3(lobby.MaxX, LobbyFloor, LobbyGlassZ),
                new Vector3(lobby.MaxX, LobbyCeiling, LobbyGlassZ), new Vector3(lobby.MinX, LobbyCeiling, LobbyGlassZ), Vector3.back);
            GameObject go = mesh.Place(Stage, "LobbyGlass", root,
                GlassMaterial(decor, night, "CityLobbyGlass", new Vector4(b.Bay, LobbyCeiling - LobbyFloor, 0f, 0f), Kind.Plaza));
            go.transform.position = origin;
            for (int k = 1; k < b.Bays; k++)
            {
                float x = b.MinX + k * b.Bay;
                AddBox(f, x - 0.04f, x + 0.04f, LobbyFloor, LobbyCeiling, LobbyGlassZ - 0.1f, LobbyGlassZ, Alu);
            }
            AddBox(f, lobby.MinX, lobby.MaxX, -7.7f, -7.6f, LobbyGlassZ - 0.1f, LobbyGlassZ, Alu);
            // 奥へ下げた丸い柱（ステンレス張り。ガラスの手前）。遊ぶ面より奥。
            foreach (float x in new[] { -7.5f, -3f, 3f, 7.5f })
            {
                curves.Tube(Alu, new[] { new Vector3(x, LobbyFloor, 2.9f), new Vector3(x, LobbyCeiling, 2.9f) }, new[] { 0.42f }, 20, false);
            }
        }

        // 屋上の押さえコンクリートの床（上の面は当たりの上の面の少し下）、奥のパラペットとアルミの笠木、ルーフドレン。
        private static void RoofAndParapet(TerrainSculpt.BoxBatch f, Building b)
        {
            float back = b.Back;
            float edge = b.Kind == Kind.Office ? 0.25f : 0.3f;
            float front = b.Kind == Kind.Office ? OfficeGlassZ : -1.7f;
            float top = b.Top - 0.02f;
            AddBox(f, b.MinX + edge, b.MaxX - edge, top - 0.3f, top, front, back - 0.3f, Roof);
            // パラペット（奥の縁と、遊ぶ面より奥の左右の縁）。
            AddBox(f, b.MinX, b.MaxX, top, top + 1f, back - 0.3f, back, Precast);
            AddBox(f, b.MinX, b.MinX + edge, top, top + 1f, Behind, back - 0.3f, Precast);
            AddBox(f, b.MaxX - edge, b.MaxX, top, top + 1f, Behind, back - 0.3f, Precast);
            AddBox(f, b.MinX - 0.03f, b.MaxX + 0.03f, top + 1f, top + 1.08f, back - 0.36f, back + 0.03f, Alu, true);
            AddBox(f, b.MinX - 0.03f, b.MinX + edge + 0.06f, top + 1f, top + 1.08f, Behind, back - 0.36f, Alu, true);
            AddBox(f, b.MaxX - edge - 0.06f, b.MaxX + 0.03f, top + 1f, top + 1.08f, Behind, back - 0.36f, Alu, true);
            // パラペットの端（遊ぶ面の側）の見切り。
            AddBox(f, b.MinX, b.MinX + edge, top, top + 1f, Behind - 0.04f, Behind, Alu);
            AddBox(f, b.MaxX - edge, b.MaxX, top, top + 1f, Behind - 0.04f, Behind, Alu);
            // ルーフドレン（奥のパラペットの足もとの、暗い網の蓋）と、押さえコンクリートの伸縮目地。
            AddBox(f, b.MinX + 1.2f, b.MinX + 1.55f, top, top + 0.05f, back - 0.75f, back - 0.4f, Dark);
            AddBox(f, b.MaxX - 1.55f, b.MaxX - 1.2f, top, top + 0.05f, back - 0.75f, back - 0.4f, Dark);
            for (float x = b.MinX + 3f; x < b.MaxX - 1f; x += 3f)
            {
                AddBox(f, x - 0.02f, x + 0.02f, top, top + 0.004f, front, back - 0.3f, Dark);
            }
            for (float z = Front + 3f; z < back - 1f; z += 3f)
            {
                AddBox(f, b.MinX + edge, b.MaxX - edge, top, top + 0.004f, z - 0.02f, z + 0.02f, Dark);
            }
        }

        // ---- 屋上（遊ぶ面より奥。左右は鏡に映す） ----

        // 左右を鏡に映して部品を足す道具（作るのは西〈左〉の座標）。
        private sealed class Kit
        {
            public readonly TerrainSculpt.BoxBatch Boxes;
            public readonly ForestMeshes Curves;
            public readonly bool East;

            public Kit(TerrainSculpt.BoxBatch boxes, ForestMeshes curves, bool east)
            {
                Boxes = boxes;
                Curves = curves;
                East = east;
            }

            public float X(float x)
            {
                return East ? -x : x;
            }

            public Vector3 P(float x, float y, float z)
            {
                return new Vector3(X(x), y, z);
            }

            public void Box(float x0, float x1, float y0, float y1, float z0, float z1, int part, bool underside = false)
            {
                float a = X(x0);
                float b = X(x1);
                AddBox(Boxes, Mathf.Min(a, b), Mathf.Max(a, b), y0, y1, z0, z1, part, underside);
            }

            public void Strut(float ax, float ay, float az, float bx, float by, float bz, float width, int part)
            {
                Boxes.Strut(P(ax, ay, az), P(bx, by, bz), width, width, part);
            }

            public void Cylinder(int part, float x, float y0, float y1, float z, float radius, int sides = 16, bool caps = true)
            {
                Curves.Tube(part, new[] { P(x, y0, z), P(x, y1, z) }, new[] { radius }, sides, caps);
            }

            /// <summary>
            /// ふくらんだ板を並べた面（FRP のパネルタンク）: 角 corner から u・v の向きへ（長さはその大きさ）、板 1m ごとに bulge だけ
            /// 外へふくらむ。表は outward の側。
            /// </summary>
            public void Panels(int part, Vector3 corner, Vector3 u, Vector3 v, Vector3 outward, float bulge)
            {
                Vector3 c = P(corner.x, corner.y, corner.z);
                Vector3 du = new Vector3(East ? -u.x : u.x, u.y, u.z);
                Vector3 dv = new Vector3(East ? -v.x : v.x, v.y, v.z);
                Vector3 n = new Vector3(East ? -outward.x : outward.x, outward.y, outward.z);
                float lu = u.magnitude;
                float lv = v.magnitude;
                int nu = Mathf.Max(2, Mathf.RoundToInt(lu * 8f));
                int nv = Mathf.Max(2, Mathf.RoundToInt(lv * 8f));
                bool flip = Vector3.Dot(Vector3.Cross(dv, du), n) < 0f;
                Curves.Grid(part, nu, nv, (s, t) =>
                {
                    float a = s * lu;
                    float b = t * lv;
                    float pa = PanelPhase(a, lu);
                    float pb = PanelPhase(b, lv);
                    float swell = bulge * Mathf.Sin(Mathf.PI * pa) * Mathf.Sin(Mathf.PI * pb);
                    return c + du * s + dv * t + n * swell;
                }, flip);
            }
        }

        // 1m の板の中の位置（0〜1）。端の半端な板は、その幅で 0〜1。
        private static float PanelPhase(float a, float length)
        {
            float whole = Mathf.Floor(length);
            if (a >= whole && length - whole > 0.01f)
            {
                return (a - whole) / (length - whole);
            }
            return a - Mathf.Floor(Mathf.Min(a, whole - 1e-4f));
        }

        // 塔の屋上（西: x −46〜−35、上の面 15。遊ぶ面の塔屋の当たり RooftopHut は x −45〜−42、15〜17）。
        private static void TowerRoof(Kit k)
        {
            const float top = 15f - 0.02f;
            // 塔屋（階段室）: 正面は遊ぶ面（刺さらない）。扉と扉の上の灯、換気のガラリ。
            k.Box(-45f, -42f, top, 16.86f, -1.96f, 3.6f, Paint);
            k.Box(-45f, -42f, 16.86f, 16.98f, -2f, 3.65f, Alu);
            k.Box(-44.3f, -43.4f, 15f, 16.7f, -2f, -1.96f, Steel);
            k.Box(-43.55f, -43.47f, 15.75f, 15.95f, -2f, -1.99f, Dark);
            k.Box(-44.02f, -43.68f, 16.74f, 16.83f, -2f, -1.94f, Lamp);
            k.Box(-42.85f, -42.25f, 15.7f, 16.4f, -1.99f, -1.96f, Dark);
            for (float y = 15.76f; y < 16.38f; y += 0.12f)
            {
                k.Box(-42.85f, -42.25f, y, y + 0.03f, -2f, -1.97f, Alu);
            }
            // 奥のエレベーターの機械室（高い）と、ガラリ・笠木。
            k.Box(-45.6f, -41.4f, top, 18.3f, 3.6f, 7.6f, Paint);
            k.Box(-45.65f, -41.35f, 18.3f, 18.42f, 3.55f, 7.65f, Alu, true);
            k.Box(-43.2f, -41.9f, 16.2f, 17.6f, 3.56f, 3.6f, Dark);
            for (float y = 16.26f; y < 17.58f; y += 0.14f)
            {
                k.Box(-43.2f, -41.9f, y, y + 0.035f, 3.52f, 3.56f, Alu);
            }
            // 通信のアンテナの柱（パネルのアンテナ 3 枚と小さなパラボラ）と、いちばん上の避雷針・赤い航空障害灯。
            k.Cylinder(Steel, -44.4f, 18.42f, 24.6f, 5.6f, 0.08f, 10);
            k.Box(-44.84f, -44.7f, 22.6f, 23.9f, 5.45f, 5.75f, Paint);
            k.Box(-44.1f, -43.96f, 22.6f, 23.9f, 5.45f, 5.75f, Paint);
            k.Box(-44.55f, -44.25f, 22.6f, 23.9f, 5.16f, 5.3f, Paint);
            // マイクロ波のパラボラ（外へ斜めに向く。正面から見ると細い楕円）と、柱への腕。
            k.Strut(-44.4f, 21f, 5.6f, -44.7f, 21f, 5.3f, 0.05f, Steel);
            k.Curves.Tube(Paint, new[] { k.P(-44.72f, 21f, 5.28f), k.P(-44.84f, 21f, 5.16f) }, new[] { 0.4f, 0.36f }, 20, true);
            k.Curves.Tube(Steel, new[] { k.P(-44.4f, 24.6f, 5.6f), k.P(-44.4f, 26.6f, 5.6f) }, new[] { 0.035f, 0.008f }, 8, false);
            k.Box(-44.5f, -44.3f, 24.3f, 24.5f, 5.5f, 5.7f, RedLight);
            // 赤い航空障害灯（奥のパラペットの角）。
            k.Box(-45.75f, -45.55f, 16.06f, 16.26f, 8.6f, 8.8f, RedLight);
            k.Box(-35.45f, -35.25f, 16.06f, 16.26f, 8.6f, 8.8f, RedLight);
            k.Box(-45.79f, -45.51f, 15.98f, 16.06f, 8.56f, 8.84f, Dark);
            k.Box(-35.49f, -35.21f, 15.98f, 16.06f, 8.56f, 8.84f, Dark);

            // FRP のパネルタンク（1m 角の板を組んだ高架水槽。3 × 3 × 2.5m）と、鋼の架台（H 形鋼の脚と筋交い）、はしご、点検口。
            const float tx0 = -40f, tx1 = -37f, tz0 = 4f, tz1 = 7f, ty0 = 16.5f, ty1 = 19f;
            foreach (float x in new[] { tx0 + 0.08f, -38.5f, tx1 - 0.08f })
            {
                foreach (float z in new[] { tz0 + 0.08f, tz1 - 0.08f })
                {
                    k.Box(x - 0.08f, x + 0.08f, top, ty0 - 0.15f, z - 0.08f, z + 0.08f, Steel);
                }
            }
            k.Box(tx0, tx1, ty0 - 0.15f, ty0, tz0, tz0 + 0.16f, Steel, true);
            k.Box(tx0, tx1, ty0 - 0.15f, ty0, tz1 - 0.16f, tz1, Steel, true);
            k.Box(tx0, tx0 + 0.16f, ty0 - 0.15f, ty0, tz0, tz1, Steel, true);
            k.Box(tx1 - 0.16f, tx1, ty0 - 0.15f, ty0, tz0, tz1, Steel, true);
            k.Strut(tx0 + 0.1f, top + 0.1f, tz0 + 0.04f, -38.5f, ty0 - 0.2f, tz0 + 0.04f, 0.06f, Steel);
            k.Strut(-38.5f, top + 0.1f, tz0 + 0.04f, tx1 - 0.1f, ty0 - 0.2f, tz0 + 0.04f, 0.06f, Steel);
            k.Strut(tx0 + 0.04f, top + 0.1f, tz0 + 0.1f, tx0 + 0.04f, ty0 - 0.2f, tz1 - 0.1f, 0.06f, Steel);
            k.Strut(tx1 - 0.04f, top + 0.1f, tz1 - 0.1f, tx1 - 0.04f, ty0 - 0.2f, tz0 + 0.1f, 0.06f, Steel);
            k.Panels(Frp, new Vector3(tx0, ty0, tz0), new Vector3(3f, 0f, 0f), new Vector3(0f, 2.5f, 0f), Vector3.back, 0.045f);
            k.Panels(Frp, new Vector3(tx0, ty0, tz0), new Vector3(0f, 0f, 3f), new Vector3(0f, 2.5f, 0f), Vector3.left, 0.045f);
            k.Panels(Frp, new Vector3(tx1, ty0, tz0), new Vector3(0f, 0f, 3f), new Vector3(0f, 2.5f, 0f), Vector3.right, 0.045f);
            k.Panels(Frp, new Vector3(tx0, ty1, tz0), new Vector3(3f, 0f, 0f), new Vector3(0f, 0f, 3f), Vector3.up, 0.02f);
            k.Panels(Frp, new Vector3(tx0, ty0, tz1), new Vector3(3f, 0f, 0f), new Vector3(0f, 2.5f, 0f), Vector3.forward, 0.045f);
            k.Box(tx0, tx1, ty0, ty0 + 0.05f, tz0 - 0.04f, tz1 + 0.04f, Frp, true);
            k.Box(-37.75f, -37.7f, ty0, ty1 + 0.9f, tz0 - 0.35f, tz0 - 0.3f, Steel);
            k.Box(-37.4f, -37.35f, ty0, ty1 + 0.9f, tz0 - 0.35f, tz0 - 0.3f, Steel);
            for (float y = ty0 + 0.3f; y < ty1 + 0.8f; y += 0.3f)
            {
                k.Box(-37.7f, -37.4f, y, y + 0.03f, tz0 - 0.34f, tz0 - 0.31f, Steel);
            }
            k.Box(-37.75f, -37.35f, ty1 - 0.05f, ty1 + 0.02f, tz0 - 0.35f, tz0 + 0.02f, Steel);
            k.Cylinder(Frp, -38.4f, ty1, ty1 + 0.08f, 5.1f, 0.3f, 18);
            k.Cylinder(Steel, -39.3f, ty1, ty1 + 0.35f, 6.2f, 0.05f, 8);
            k.Cylinder(Frp, -39.3f, ty1 + 0.35f, ty1 + 0.42f, 6.2f, 0.14f, 12);
        }

        // 事務所ビルの屋上（西: x −29〜−18、上の面 4）: 空調の室外機の列と架台、キュービクル（受変電設備）、冷却塔、階段室。
        private static void OfficeRoof(Kit k)
        {
            const float top = 4f - 0.02f;
            OutdoorUnits(k, -28.5f, 4, top);
            // キュービクル（鋼の箱。前に 3 枚の扉と、扉の上下のガラリ、取っ手、黄色の注意の札）。
            k.Box(-23.9f, -20.3f, top, top + 0.15f, 3f, 4.9f, Concrete);
            k.Box(-23.7f, -20.5f, top + 0.15f, 6.33f, 3.2f, 4.7f, Paint);
            k.Box(-23.75f, -20.45f, 6.33f, 6.4f, 3.15f, 4.75f, Alu, true);
            foreach (float x in new[] { -22.63f, -21.57f })
            {
                k.Box(x - 0.012f, x + 0.012f, 4.2f, 6.27f, 3.17f, 3.2f, Dark);
            }
            for (int door = 0; door < 3; door++)
            {
                float x0 = -23.6f + door * 1.067f;
                k.Box(x0 + 0.15f, x0 + 0.85f, 4.35f, 4.6f, 3.17f, 3.2f, Dark);
                k.Box(x0 + 0.15f, x0 + 0.85f, 5.9f, 6.15f, 3.17f, 3.2f, Dark);
                k.Box(x0 + 0.82f, x0 + 0.88f, 5.05f, 5.35f, 3.14f, 3.2f, Alu);
            }
            k.Box(-22.25f, -21.95f, 5.3f, 5.5f, 3.17f, 3.19f, Marking);
            // 冷却塔（角形。下の吸い込みのルーバーと、上の送風機の筒と網）。
            k.Box(-28.4f, -25.2f, top, 6.9f, 5.6f, 8.6f, Paint);
            k.Box(-28.3f, -25.3f, 4.3f, 5.7f, 5.57f, 5.6f, Dark);
            for (float y = 4.36f; y < 5.68f; y += 0.15f)
            {
                k.Box(-28.3f, -25.3f, y, y + 0.04f, 5.5f, 5.57f, Alu);
            }
            k.Box(-28.45f, -25.15f, 6.9f, 6.98f, 5.55f, 8.65f, Alu, true);
            k.Cylinder(Paint, -26.8f, 6.98f, 7.85f, 7.1f, 1f, 24, false);
            k.Cylinder(Dark, -26.8f, 7.75f, 7.8f, 7.1f, 0.97f, 24);
            // 階段室（扉は手前を向く）。
            k.Box(-21.2f, -18.6f, top, 6.8f, 6f, 8.6f, Paint);
            k.Box(-21.25f, -18.55f, 6.8f, 6.9f, 5.95f, 8.65f, Alu, true);
            k.Box(-20.4f, -19.5f, top, 6f, 5.97f, 6f, Steel);
            k.Box(-20.1f, -19.8f, 6.05f, 6.13f, 5.9f, 6f, Lamp);
        }

        // 空調の室外機の列（上へ吹き出す型。前は吸い込みのルーバー、上は送風機の網）と、2 本の H 形鋼の架台。
        private static void OutdoorUnits(Kit k, float x0, int count, float top)
        {
            const float z0 = 3.15f, z1 = 4.1f;
            float x1 = x0 + count * 1f - 0.07f;
            k.Box(x0 - 0.1f, x1 + 0.1f, top, top + 0.27f, z0 + 0.05f, z0 + 0.2f, Steel);
            k.Box(x0 - 0.1f, x1 + 0.1f, top, top + 0.27f, z1 - 0.2f, z1 - 0.05f, Steel);
            for (int i = 0; i < count; i++)
            {
                float a = x0 + i * 1f;
                float b = a + 0.93f;
                k.Box(a, b, top + 0.27f, top + 1.93f, z0, z1, Paint);
                k.Box(a + 0.08f, b - 0.08f, top + 0.42f, top + 1.6f, z0 - 0.03f, z0, Dark);
                for (float y = top + 0.48f; y < top + 1.58f; y += 0.12f)
                {
                    k.Box(a + 0.08f, b - 0.08f, y, y + 0.03f, z0 - 0.05f, z0 - 0.03f, Alu);
                }
                k.Cylinder(Dark, (a + b) * 0.5f, top + 1.93f, top + 1.97f, (z0 + z1) * 0.5f, 0.36f, 18);
                k.Cylinder(Paint, (a + b) * 0.5f, top + 1.97f, top + 2.01f, (z0 + z1) * 0.5f, 0.06f, 8);
            }
        }

        // 真ん中のビルの屋上: タワークレーンの台座、室外機、屋上緑化の植え込み。
        private static void PlazaRoof(Kit k)
        {
            const float top = 0f - 0.02f;
            k.Box(3.7f, 6.3f, top, 0.55f, Behind, 4.9f, Concrete);
            OutdoorUnits(k, -7.6f, 3, top);
            var random = new System.Random(2209);
            foreach (float x0 in new[] { -8.4f, 0.8f })
            {
                float x1 = x0 + 7.6f;
                k.Box(x0, x1, top, 0.62f, 8.4f, 10.8f, Precast);
                k.Box(x0 + 0.12f, x1 - 0.12f, 0.55f, 0.6f, 8.52f, 10.68f, Dark);
                for (float x = x0 + 0.6f; x < x1 - 0.4f; x += 0.9f)
                {
                    float r = 0.45f + (float)random.NextDouble() * 0.25f;
                    k.Curves.Boulder(Bush, k.P(x, 0.62f + r * 0.4f, 9.6f + (float)(random.NextDouble() - 0.5) * 0.8f), new Vector3(r, r * 0.75f, r),
                        random.Next(), 0.25f, float.PositiveInfinity, 1);
                }
            }
        }

        // ---- 浮いた足場（左右は鏡に映す） ----

        // バルコニー（西: x −35〜−32.6、y 7〜7.4。塔の横の面から張り出す）: 縞鋼板の床、溝形鋼の縁、下の根太、奥の手すりと方杖。
        private static void Balcony(Kit k)
        {
            k.Box(-35f, -32.62f, 7.22f, 7.38f, -1.88f, 2.75f, Steel);
            k.Box(-35f, -32.6f, 7f, 7.38f, Front, -1.88f, Steel, true);
            k.Box(-35f, -32.6f, 7f, 7.38f, 1.88f, 2f, Steel, true);
            k.Box(-32.72f, -32.6f, 7f, 7.38f, -1.88f, 1.88f, Steel, true);
            foreach (float x in new[] { -34.6f, -33.8f, -33f })
            {
                k.Box(x - 0.05f, x + 0.05f, 7.02f, 7.22f, -1.88f, 1.88f, Steel, true);
            }
            Railing(k, -35f, -32.62f, 7.38f, 2.68f);
            k.Strut(-35f, 5.7f, 2.55f, -33f, 7.02f, 2.55f, 0.1f, Steel);
        }

        // 奥の手すり（支柱・笠木・中桟・幅木）。z は手すりの面。
        private static void Railing(Kit k, float x0, float x1, float floor, float z)
        {
            int posts = Mathf.Max(2, Mathf.CeilToInt((x1 - x0) / 1.2f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float x = Mathf.Lerp(x0 + 0.05f, x1 - 0.05f, i / (float)(posts - 1));
                k.Box(x - 0.03f, x + 0.03f, floor, floor + 1.1f, z - 0.03f, z + 0.03f, Steel);
            }
            k.Box(x0, x1, floor + 1.06f, floor + 1.12f, z - 0.04f, z + 0.04f, Steel, true);
            k.Box(x0, x1, floor + 0.55f, floor + 0.59f, z - 0.02f, z + 0.02f, Steel, true);
            k.Box(x0, x1, floor, floor + 0.12f, z - 0.01f, z + 0.01f, Steel);
        }

        // 歩廊（西: x −22〜−13、y 12〜12.5）: 溝形鋼の桁（前と奥）、縞鋼板の床、下の横桁、下の灯、奥の手すり。
        private static void SkyBridge(Kit k)
        {
            const float x0 = -22f, x1 = -13f, y0 = 12f, y1 = 12.5f;
            k.Box(x0, x1, y1 - 0.18f, y1 - 0.02f, -1.88f, 2.75f, Steel);
            foreach (float z in new[] { Front, 1.88f })
            {
                k.Box(x0, x1, y0, y1 - 0.02f, z, z + 0.12f, Steel, true);
                k.Box(x0, x1, y1 - 0.08f, y1 - 0.02f, z - (z < 0f ? 0f : 0.12f), z + (z < 0f ? 0.24f : 0.12f), Steel, true);
                k.Box(x0, x1, y0, y0 + 0.06f, z - (z < 0f ? 0f : 0.12f), z + (z < 0f ? 0.24f : 0.12f), Steel, true);
            }
            for (float x = x0 + 0.75f; x < x1; x += 1.5f)
            {
                k.Box(x - 0.06f, x + 0.06f, y0 + 0.06f, y1 - 0.18f, -1.88f, 1.88f, Steel, true);
            }
            for (float x = x0 + 1.5f; x < x1 - 0.5f; x += 3f)
            {
                k.Box(x - 0.2f, x + 0.2f, y0 + 0.16f, y0 + 0.2f, -0.12f, 0.12f, Lamp, true);
            }
            k.Box(x0, x0 + 0.1f, y0, y1 - 0.02f, -1.88f, 1.88f, Steel);
            k.Box(x1 - 0.1f, x1, y0, y1 - 0.02f, -1.88f, 1.88f, Steel);
            Railing(k, x0, x1, y1 - 0.02f, 2.68f);
        }

        // ヘリポートの甲板（西: x −31〜−25、y 21〜21.5）: 緑の床に黄色の枠（1 つの枠）と H と進入の向きの矢印、鋼の縁と下の梁、縁の灯、
        // 奥の転落防止の網。
        private static void Helideck(Kit k)
        {
            const float x0 = -31f, x1 = -25f, y0 = 21f, y1 = 21.5f;
            const float deck = y1 - 0.02f;
            k.Box(x0 + 0.1f, x1 - 0.1f, deck - 0.18f, deck, -1.9f, 1.9f, DeckGreen);
            k.Box(x0, x1, y0, deck, Front, -1.9f, Steel, true);
            k.Box(x0, x1, y0, deck, 1.9f, 2f, Steel, true);
            k.Box(x0, x0 + 0.1f, y0, deck, -1.9f, 1.9f, Steel, true);
            k.Box(x1 - 0.1f, x1, y0, deck, -1.9f, 1.9f, Steel, true);
            foreach (float z in new[] { -1.2f, 0f, 1.2f })
            {
                k.Box(x0 + 0.1f, x1 - 0.1f, y0 + 0.02f, deck - 0.18f, z - 0.09f, z + 0.09f, Steel, true);
            }
            for (float x = x0 + 0.75f; x < x1; x += 1.5f)
            {
                k.Box(x - 0.06f, x + 0.06f, y0 + 0.08f, deck - 0.18f, -1.9f, 1.9f, Steel, true);
            }
            // 標識（夜光塗料の黄色）: 枠、H、矢印。
            const float mark = deck + 0.006f;
            k.Box(x0 + 0.25f, x1 - 0.25f, deck, mark, -1.7f, -1.55f, Marking);
            k.Box(x0 + 0.25f, x1 - 0.25f, deck, mark, 1.55f, 1.7f, Marking);
            k.Box(x0 + 0.25f, x0 + 0.4f, deck, mark, -1.55f, 1.55f, Marking);
            k.Box(x1 - 0.4f, x1 - 0.25f, deck, mark, -1.55f, 1.55f, Marking);
            float cx = (x0 + x1) * 0.5f;
            k.Box(cx - 0.75f, cx - 0.5f, deck, mark, -1f, 1f, Marking);
            k.Box(cx + 0.5f, cx + 0.75f, deck, mark, -1f, 1f, Marking);
            k.Box(cx - 0.5f, cx + 0.5f, deck, mark, -0.12f, 0.12f, Marking);
            k.Box(x1 - 1.1f, x1 - 0.7f, deck, mark, -0.05f, 0.05f, Marking);
            // 縁の灯（正面の縁と奥の縁に並ぶ）。
            for (float x = x0 + 0.5f; x < x1; x += 1f)
            {
                k.Box(x - 0.08f, x + 0.08f, deck - 0.1f, deck - 0.02f, Front - 0.001f, Front + 0.06f, GreenLight);
            }
            // 奥の転落防止の網（外へ張り出す。枠と網の目）。
            k.Box(x0, x1, deck - 0.25f, deck - 0.2f, 2f, 3.4f, Dark);
            k.Box(x0, x1, deck - 0.27f, deck - 0.18f, 3.35f, 3.45f, Steel);
            for (float x = x0; x <= x1 + 0.01f; x += 1.5f)
            {
                k.Box(x - 0.03f, x + 0.03f, deck - 0.27f, deck - 0.18f, 2f, 3.45f, Steel);
            }
        }

        // ---- タワークレーン（ジブ: x −7〜7、y 27〜27.6。マストは遊ぶ面の奥 x 5 に立つ） ----

        private static void Crane(Kit k)
        {
            const float x0 = -7f, x1 = 7f, y0 = 27f, y1 = 27.6f;
            const float top = y1 - 0.02f;
            const float chord = 0.14f;
            // ジブ: 前と奥の 2 面の三角の組（上弦・下弦・斜材）、上の歩廊（網の床）、下の横の材と斜めの材、先端の枠。
            foreach (float z in new[] { Front, 2f - chord })
            {
                k.Box(x0, x1, top - chord, top, z, z + chord, CraneYellow, true);
                k.Box(x0, x1, y0, y0 + chord, z, z + chord, CraneYellow, true);
                float zc = z + chord * 0.5f;
                bool up = true;
                for (float x = x0 + 0.1f; x < x1 - 0.1f; x += 0.7f)
                {
                    float xb = Mathf.Min(x1 - 0.1f, x + 0.7f);
                    k.Strut(x, up ? y0 + chord : top - chord, zc, xb, up ? top - chord : y0 + chord, zc, 0.07f, CraneYellow);
                    up = !up;
                }
            }
            k.Box(x0, x1, top - 0.06f, top, Front + chord, 2f - chord, Steel);
            for (float x = x0 + 0.1f; x < x1; x += 1.4f)
            {
                k.Box(x - 0.04f, x + 0.04f, y0 + 0.02f, y0 + 0.12f, Front + chord, 2f - chord, CraneYellow, true);
                k.Strut(x, y0 + 0.07f, Front + chord, Mathf.Min(x1 - 0.1f, x + 1.4f), y0 + 0.07f, 2f - chord, 0.05f, CraneYellow);
            }
            k.Box(x0, x0 + 0.12f, y0, top, Front, 2f, CraneYellow, true);
            k.Box(x1 - 0.12f, x1, y0, top, Front, 2f, CraneYellow, true);
            // 走行するトロリー（ジブの下弦の間に止まる）。
            k.Box(-2.6f, -1.6f, y0 + 0.02f, y0 + 0.22f, Front + 0.3f, 2f - 0.3f, Steel, true);

            // マスト（四角い格子の塔。奥の x 4.1〜5.9、z 2.7〜4.5。屋上の台座から旋回体の下まで）。
            const float mx0 = 4.1f, mx1 = 5.9f, mz0 = 2.7f, mz1 = 4.5f, base0 = 0.55f, mastTop = 25.8f;
            foreach (float x in new[] { mx0, mx1 - 0.2f })
            {
                foreach (float z in new[] { mz0, mz1 - 0.2f })
                {
                    k.Box(x, x + 0.2f, base0, mastTop, z, z + 0.2f, CraneYellow);
                }
            }
            bool flip = false;
            for (float y = base0; y < mastTop - 0.5f; y += 1.8f)
            {
                float yb = Mathf.Min(mastTop, y + 1.8f);
                k.Box(mx0, mx1, y, y + 0.1f, mz0, mz0 + 0.1f, CraneYellow, true);
                k.Box(mx0, mx1, y, y + 0.1f, mz1 - 0.1f, mz1, CraneYellow, true);
                k.Box(mx0, mx0 + 0.1f, y, y + 0.1f, mz0, mz1, CraneYellow, true);
                k.Box(mx1 - 0.1f, mx1, y, y + 0.1f, mz0, mz1, CraneYellow, true);
                k.Strut(flip ? mx1 - 0.1f : mx0 + 0.1f, y + 0.1f, mz0 + 0.05f, flip ? mx0 + 0.1f : mx1 - 0.1f, yb, mz0 + 0.05f, 0.07f, CraneYellow);
                k.Strut(flip ? mx1 - 0.1f : mx0 + 0.1f, y + 0.1f, mz1 - 0.05f, flip ? mx0 + 0.1f : mx1 - 0.1f, yb, mz1 - 0.05f, 0.07f, CraneYellow);
                k.Strut(mx0 + 0.05f, y + 0.1f, flip ? mz1 - 0.1f : mz0 + 0.1f, mx0 + 0.05f, yb, flip ? mz0 + 0.1f : mz1 - 0.1f, 0.07f, CraneYellow);
                k.Strut(mx1 - 0.05f, y + 0.1f, flip ? mz1 - 0.1f : mz0 + 0.1f, mx1 - 0.05f, yb, flip ? mz0 + 0.1f : mz1 - 0.1f, 0.07f, CraneYellow);
                flip = !flip;
            }
            // 旋回体（旋回輪と旋回の台）。ジブの根元を奥から受ける金具。
            k.Box(3.8f, 6.2f, mastTop, mastTop + 0.5f, 2.5f, 4.7f, Steel, true);
            k.Box(3.6f, 6.4f, mastTop + 0.5f, y0, 2.45f, 4.75f, CraneYellow, true);
            k.Box(4f, 4.3f, y0, y0 + 0.4f, 1.86f, 2.6f, CraneYellow, true);
            k.Box(5.7f, 6f, y0, y0 + 0.4f, 1.86f, 2.6f, CraneYellow, true);
            // 運転室（旋回体の横。前と横はガラス）。
            k.Box(2.45f, 3.6f, mastTop + 0.5f, 28.3f, 2.6f, 4.3f, CraneYellow, true);
            k.Box(2.5f, 3.55f, mastTop + 1f, 28.1f, 2.57f, 2.6f, CabGlass);
            k.Box(2.42f, 2.45f, mastTop + 1f, 28.1f, 2.7f, 4.1f, CabGlass);
            k.Box(2.4f, 3.65f, 28.3f, 28.4f, 2.55f, 4.35f, Steel, true);
            // A フレーム（頂部）と、ジブ・カウンタージブへの吊りの棒。
            k.Strut(4.3f, y1, 3.6f, 5f, 30.8f, 3.6f, 0.16f, CraneYellow);
            k.Strut(5.7f, y1, 3.6f, 5f, 30.8f, 3.6f, 0.16f, CraneYellow);
            k.Box(4.8f, 5.2f, 30.7f, 31f, 3.4f, 3.8f, Steel, true);
            // 吊りの棒はジブの奥の弦の後ろの金具（遊ぶ面より奥）に留める。
            foreach (float x in new[] { -3.5f, 1f })
            {
                k.Box(x - 0.12f, x + 0.12f, top - 0.3f, top, 2f, 2.5f, CraneYellow, true);
                k.Strut(5f, 30.8f, 3.6f, x, top - 0.05f, 2.45f, 0.05f, Steel);
            }
            k.Strut(5f, 30.8f, 3.6f, 6.9f, top, 2.5f, 0.05f, Steel);
            // カウンターウエイト（コンクリートの板を重ねる。ジブの右の端の奥）。
            for (int i = 0; i < 4; i++)
            {
                k.Box(5.95f, 6.95f, y0 + i * 0.46f, y0 + i * 0.46f + 0.44f, 2.5f, 4.6f, Concrete, true);
            }
            // 赤い航空障害灯（頂部とジブの先端）。
            k.Box(4.9f, 5.1f, 31f, 31.2f, 3.5f, 3.7f, RedLight);
            k.Box(-6.95f, -6.75f, top, top + 0.15f, 2.45f, 2.6f, RedLight);
        }

        // ---- 道具 ----

        // 角の座標で箱を足す（BoxBatch は中心と大きさ）。
        private static void AddBox(TerrainSculpt.BoxBatch batch, float x0, float x1, float y0, float y1, float z0, float z1, int part,
            bool underside = false)
        {
            if (x1 - x0 <= 1e-4f || y1 - y0 <= 1e-4f || z1 - z0 <= 1e-4f)
            {
                return;
            }
            batch.Add(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), part, 0f, underside);
        }
    }
}
