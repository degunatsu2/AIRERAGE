using System.Collections.Generic;
using UnityEngine;
using Blob = Airerage.Editor.Stages.ForestFoliage.Blob;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷の真ん中の書院造の屋敷（見た目だけ。遊ぶ面は縁側の地形。2026-12-08 の要望。docs/16 6.19）。手前から:
    /// - 切目縁（板を軒と直角に張った縁側）と縁框・縁束と束石、床下の暗がり、雨落ちの玉石（YashikiDecor.Ground）、両端の戸袋。
    /// - 側柱の列（1 間 = 1.9m ごと）と内法長押・釘隠し・小壁・舟肘木・軒桁。入側（磨いた榑縁と竿縁天井）。
    /// - 座敷との境の障子（腰付き。夕方の明かりを透かす和紙と組子）と筬欄間。真ん中の座敷は障子を外して中を見せる。
    /// - 座敷（畳と縁、真ん中は上段の間）、金地の襖（左の部屋は老松、右の部屋は梅、金雲）、真ん中の奥に付書院・床の間（床框・床柱・落掛・
    ///   掛軸・花入）・違い棚（地袋・天袋）。行灯と金屏風。
    /// - 入母屋の本瓦葺きの屋根（軒の反り・寄棟の部分・妻の木連格子と破風板・大棟と鬼瓦・隅棟・降り棟）、前の流れの真ん中に千鳥破風（懸魚）、
    ///   軒裏と垂木、軒の釣灯籠。
    /// 軒先は遊ぶ面の奥（z 0.3）までにする（屋根が遊ぶ人を隠さないように）。
    /// </summary>
    internal static partial class YashikiDecor
    {
        private const float HouseX0 = YashikiStage.EngawaMinX;
        private const float HouseX1 = YashikiStage.EngawaMaxX;
        private const float HouseMid = (HouseX0 + HouseX1) * 0.5f;
        private const float HouseWidth = HouseX1 - HouseX0;
        private const float Floor = YashikiStage.Engawa;

        /// <summary>縁側の手前の端・側柱（雨戸の筋）・入側と座敷の境（障子）・座敷の奥の壁（z）。</summary>
        private const float DeckFront = -2f;
        private const float PostZ = 2.6f;
        private const float ShojiZ = 4.4f;
        private const float BackZ = 13f;

        /// <summary>柱の間（1 間）と間の数。座敷の床・上段の床・鴨居（内法）・天井・軒桁の上の高さ。</summary>
        private const float Bay = 1.9f;
        private const int Bays = 20;
        private const float RoomFloor = 0.8f;
        private const float UpperFloor = 0.95f;
        private const float Lintel = 3.0f;
        private const float Ceiling = 3.6f;
        private const float Beam = 4.4f;

        /// <summary>真ん中の座敷（7〜12 間目）と、上段の間の前の端（畳 5 枚目から）。畳 1 枚の奥行き。</summary>
        private const float CenterRoom0 = HouseX0 + 7 * Bay;
        private const float CenterRoom1 = HouseX0 + 13 * Bay;
        private const float TatamiDepth = (BackZ - ShojiZ) / 9f;
        private const float UpperZ = ShojiZ + 5 * TatamiDepth;

        /// <summary>屋根（入母屋）: 軒の出・軒先の高さ・棟までの高さ・反り（d/D の指数）・寄棟の部分の幅（軒先から妻まで）。</summary>
        private const float EaveOut = 2.3f;
        private const float RoofEave = 4.15f;
        private const float RoofRise = 6.2f;
        private const float RoofCurve = 1.3f;
        private const float GableSet = 3f;
        private const float RoofX0 = HouseX0 - EaveOut;
        private const float RoofX1 = HouseX1 + EaveOut;
        private const float RoofZ0 = PostZ - EaveOut;
        private const float RoofZ1 = BackZ + EaveOut;
        private const float RoofHalf = (RoofZ1 - RoofZ0) * 0.5f;

        private static void Mansion(StageDecor decor)
        {
            Transform root = Group(decor, "Mansion");
            Engawa(decor, root);
            Facade(decor, root);
            Shoji(decor, root);
            Rooms(decor, root);
            Alcoves(decor, root);
            Paintings(decor, root);
            Roof(decor, root);
            HangingLanterns(decor, root);
        }

        // 屋根の面の高さ（軒先からの距離 d。反りで棟の近くほど急）。
        private static float RoofY(float d)
        {
            return RoofEave + RoofRise * Mathf.Pow(Mathf.Clamp01(d / RoofHalf), RoofCurve);
        }

        // ---- 縁側 ----

        private static void Engawa(StageDecor decor, Transform root)
        {
            Material[] boards =
            {
                Photo(decor, "EngawaBoardA", new Color(0.52f, 0.39f, 0.27f), TerrainSculpt.Photos.WeatheredPlanks, new Color(0.56f, 0.42f, 0.29f),
                    TerrainSculpt.Photos.WeatheredPlanks, 1.3f, 0.55f),
                Photo(decor, "EngawaBoardB", new Color(0.47f, 0.35f, 0.24f), TerrainSculpt.Photos.WeatheredPlanks, new Color(0.5f, 0.37f, 0.25f),
                    TerrainSculpt.Photos.WeatheredPlanks, 1.3f, 0.55f),
                Photo(decor, "EngawaBoardC", new Color(0.58f, 0.44f, 0.31f), TerrainSculpt.Photos.WeatheredPlanks, new Color(0.62f, 0.47f, 0.33f),
                    TerrainSculpt.Photos.WeatheredPlanks, 1.3f, 0.55f),
            };
            Material frame = Wood(decor, "EngawaKamachi", new Color(0.3f, 0.2f, 0.13f), 0.6f);
            Material stone = Photo(decor, "EngawaTsukaishi", new Color(0.6f, 0.58f, 0.54f), TerrainSculpt.Photos.Concrete, new Color(0.6f, 0.58f, 0.54f),
                TerrainSculpt.Photos.Concrete, 1.2f, 0.5f);
            Material dark = decor.Lit("EngawaUnderfloor", new Color(0.035f, 0.03f, 0.026f));
            Material door = Photo(decor, "TobukuroBoard", new Color(0.34f, 0.26f, 0.19f), TerrainSculpt.Photos.WeatheredPlanks, new Color(0.34f, 0.26f, 0.19f),
                TerrainSculpt.Photos.WeatheredPlanks, 0.9f, 0.6f);
            var b = new TerrainSculpt.BoxBatch(8);
            const int Frame = 3, Stone = 4, Dark = 5, Door = 6;
            // 切目縁: 軒と直角に張った板（少しずつ色が違う）。
            float depth = PostZ - DeckFront;
            for (float x = HouseX0; x < HouseX1 - 0.01f; x += 0.24f)
            {
                float w = Mathf.Min(0.24f, HouseX1 - x);
                b.Add(new Vector3(x + w * 0.5f, Floor - 0.035f, (DeckFront + PostZ) * 0.5f), new Vector3(w - 0.008f, 0.07f, depth), decor.Random.Next(3));
            }
            // 縁框（縁の前の端の太い框）と、縁束・束石。床下は暗い。
            b.Add(new Vector3(HouseMid, Floor - 0.15f, DeckFront + 0.08f), new Vector3(HouseWidth + 0.1f, 0.18f, 0.2f), Frame);
            for (int i = 0; i <= Bays; i++)
            {
                float x = HouseX0 + i * Bay;
                b.Add(new Vector3(x, (0.1f + Floor - 0.24f) * 0.5f, DeckFront + 0.32f), new Vector3(0.12f, Floor - 0.34f, 0.12f), Frame);
                b.Add(new Vector3(x, 0.05f, DeckFront + 0.32f), new Vector3(0.34f, 0.1f, 0.34f), Stone);
            }
            b.Add(new Vector3(HouseMid, (Floor - 0.24f) * 0.5f - 0.1f, (DeckFront + 0.6f + BackZ) * 0.5f), new Vector3(HouseWidth - 0.1f, Floor - 0.04f, BackZ - DeckFront - 0.6f), Dark);
            // 雨戸の敷居（側柱の前）。
            b.Add(new Vector3(HouseMid, Floor + 0.02f, PostZ - 0.24f), new Vector3(HouseWidth + 0.2f, 0.04f, 0.22f), Frame);
            // 戸袋（両端の間に雨戸をしまう箱）。
            foreach (float x in new[] { HouseX0 + 0.56f, HouseX1 - 0.56f })
            {
                b.Add(new Vector3(x, (Floor + Lintel + 0.15f) * 0.5f, PostZ - 0.28f), new Vector3(0.86f, Lintel + 0.15f - Floor, 0.3f), Door);
                b.Add(new Vector3(x, Lintel + 0.19f, PostZ - 0.28f), new Vector3(0.96f, 0.08f, 0.38f), Frame);
                for (float y = Floor + 0.5f; y < Lintel; y += 0.55f)
                {
                    b.Add(new Vector3(x, y, PostZ - 0.44f), new Vector3(0.84f, 0.03f, 0.03f), Frame);
                }
            }
            b.Place(decor, Stage, "EngawaDeck", new[] { boards[0], boards[1], boards[2], frame, stone, dark, door, frame });
        }

        // ---- 正面（側柱の列・長押・小壁・桁） ----

        private static void Facade(StageDecor decor, Transform root)
        {
            Material post = Wood(decor, "MansionPost", new Color(0.4f, 0.28f, 0.18f), 0.4f);
            Material dark = Wood(decor, "MansionNageshi", new Color(0.3f, 0.2f, 0.13f), 0.5f);
            Material plaster = Wood(decor, "MansionPlaster", new Color(0.92f, 0.9f, 0.84f), 0.1f);
            Material gold = Metal(decor, "YashikiGold", new Color(0.88f, 0.68f, 0.3f), 0.85f, 0.7f);
            Material board = Photo(decor, "MansionKoshiBoard", new Color(0.36f, 0.26f, 0.18f), TerrainSculpt.Photos.WeatheredPlanks, new Color(0.36f, 0.26f, 0.18f),
                TerrainSculpt.Photos.WeatheredPlanks, 1f, 0.6f);
            var b = new TerrainSculpt.BoxBatch(5);
            const int Post = 0, Dark = 1, Plaster = 2, Gold = 3, Board = 4;
            for (int i = 0; i <= Bays; i++)
            {
                float x = HouseX0 + i * Bay;
                b.Add(new Vector3(x, (Floor + Beam) * 0.5f, PostZ), new Vector3(0.24f, Beam - Floor, 0.24f), Post);
                // 舟肘木（柱の頭で桁を受ける腕木）と、長押の釘隠し。
                b.Add(new Vector3(x, Beam - 0.3f, PostZ), new Vector3(0.78f, 0.13f, 0.26f), Dark);
                b.Add(new Vector3(x, Lintel + 0.08f, PostZ - 0.22f), new Vector3(0.11f, 0.11f, 0.02f), Gold);
            }
            b.Add(new Vector3(HouseMid, Lintel + 0.08f, PostZ - 0.16f), new Vector3(HouseWidth + 0.3f, 0.16f, 0.1f), Dark);
            b.Add(new Vector3(HouseMid, Lintel - 0.05f, PostZ), new Vector3(HouseWidth, 0.1f, 0.14f), Dark);
            b.Add(new Vector3(HouseMid, (Lintel + 0.16f + Beam - 0.24f) * 0.5f, PostZ + 0.04f), new Vector3(HouseWidth, Beam - 0.24f - Lintel - 0.16f, 0.1f), Plaster);
            b.Add(new Vector3(HouseMid, Beam - 0.1f, PostZ), new Vector3(HouseWidth + 0.7f, 0.26f, 0.32f), Dark);
            // 両端の壁（腰板と漆喰。柱と長押）。
            foreach (float x in new[] { HouseX0, HouseX1 })
            {
                float zMid = (PostZ + BackZ) * 0.5f;
                b.Add(new Vector3(x, (Floor + 1.5f) * 0.5f, zMid), new Vector3(0.12f, 1.5f - Floor, BackZ - PostZ), Board);
                b.Add(new Vector3(x, (1.5f + Beam) * 0.5f, zMid), new Vector3(0.1f, Beam - 1.5f, BackZ - PostZ), Plaster);
                b.Add(new Vector3(x, Lintel + 0.08f, zMid), new Vector3(0.18f, 0.16f, BackZ - PostZ), Dark);
                b.Add(new Vector3(x, 1.5f, zMid), new Vector3(0.16f, 0.06f, BackZ - PostZ), Dark);
                foreach (float z in new[] { ShojiZ, 6.6f, 8.8f, 11f, BackZ })
                {
                    b.Add(new Vector3(x, (Floor + Beam) * 0.5f, z), new Vector3(0.22f, Beam - Floor, 0.22f), Post);
                }
            }
            b.Place(decor, Stage, "MansionFacade", new[] { post, dark, plaster, gold, board });
        }

        // ---- 障子（入側と座敷の境）と入側 ----

        private static void Shoji(StageDecor decor, Transform root)
        {
            Material frame = Wood(decor, "ShojiFrame", new Color(0.66f, 0.54f, 0.4f), 0.35f);
            Material paper = decor.Unlit("ShojiPaper", new Color(1.02f, 0.83f, 0.6f));
            Material koshi = Wood(decor, "ShojiKoshi", new Color(0.48f, 0.36f, 0.24f), 0.4f);
            Material post = Wood(decor, "MansionPost", new Color(0.4f, 0.28f, 0.18f), 0.4f);
            Material dark = Wood(decor, "MansionNageshi", new Color(0.3f, 0.2f, 0.13f), 0.5f);
            Material floor = Wood(decor, "IrigawaFloor", new Color(0.36f, 0.24f, 0.15f), 0.78f);
            Material seam = decor.Lit("IrigawaSeam", new Color(0.12f, 0.08f, 0.05f));
            Material ceiling = Wood(decor, "MansionCeiling", new Color(0.42f, 0.32f, 0.22f), 0.3f);
            Material glow = decor.Unlit("RammaGlow", new Color(0.62f, 0.44f, 0.28f));
            var b = new TerrainSculpt.BoxBatch(9);
            const int Frame = 0, Paper = 1, Koshi = 2, Post = 3, Dark = 4, FloorBoard = 5, Seam = 6, CeilingBoard = 7, Glow = 8;
            // 入側の床（磨いた榑縁）と継ぎ目、竿縁天井。
            float corridor = ShojiZ - PostZ;
            b.Add(new Vector3(HouseMid, Floor - 0.02f, (PostZ + ShojiZ) * 0.5f), new Vector3(HouseWidth, 0.04f, corridor), FloorBoard);
            for (float z = PostZ + 0.2f; z < ShojiZ - 0.1f; z += 0.2f)
            {
                b.Add(new Vector3(HouseMid, Floor + 0.001f, z), new Vector3(HouseWidth, 0.004f, 0.008f), Seam);
            }
            b.Add(new Vector3(HouseMid, Ceiling + 0.02f, (PostZ + ShojiZ) * 0.5f), new Vector3(HouseWidth, 0.04f, corridor + 0.2f), CeilingBoard, 0f, true);
            for (float x = HouseX0 + 0.45f; x < HouseX1; x += 0.45f)
            {
                b.Add(new Vector3(x, Ceiling - 0.02f, (PostZ + ShojiZ) * 0.5f), new Vector3(0.04f, 0.04f, corridor), Dark, 0f, true);
            }
            // 柱・敷居・鴨居・内法長押・筬欄間（細い縦の桟の奥にほのかな明かり）。
            for (int i = 0; i <= Bays; i++)
            {
                b.Add(new Vector3(HouseX0 + i * Bay, (RoomFloor + Ceiling) * 0.5f, ShojiZ), new Vector3(0.2f, Ceiling - RoomFloor, 0.2f), Post);
            }
            b.Add(new Vector3(HouseMid, RoomFloor - 0.025f, ShojiZ), new Vector3(HouseWidth, 0.05f, 0.14f), Dark);
            b.Add(new Vector3(HouseMid, Lintel + 0.06f, ShojiZ), new Vector3(HouseWidth, 0.12f, 0.14f), Dark);
            b.Add(new Vector3(HouseMid, Lintel + 0.19f, ShojiZ - 0.1f), new Vector3(HouseWidth, 0.14f, 0.08f), Dark);
            b.Add(new Vector3(HouseMid, (Lintel + 0.26f + Ceiling) * 0.5f, ShojiZ + 0.08f), new Vector3(HouseWidth, Ceiling - Lintel - 0.26f, 0.02f), Glow);
            for (float x = HouseX0 + 0.05f; x < HouseX1; x += 0.09f)
            {
                b.Add(new Vector3(x, (Lintel + 0.26f + Ceiling) * 0.5f, ShojiZ), new Vector3(0.025f, Ceiling - Lintel - 0.26f, 0.03f), Frame);
            }
            // 障子: 1 間に 2 枚。真ん中の座敷は外して両端に寄せ、ほかの部屋は閉めて、ところどころ半分開ける。
            float w = (Bay - 0.2f) * 0.5f + 0.02f;
            for (int i = 0; i < Bays; i++)
            {
                float left = HouseX0 + i * Bay + 0.1f;
                float right = HouseX0 + (i + 1) * Bay - 0.1f;
                bool center = i >= 7 && i <= 12;
                if (center)
                {
                    if (i == 7 || i == 12)
                    {
                        // 外した障子を部屋の端に 2 枚重ねて立てる。
                        float cx = i == 7 ? left + w * 0.5f : right - w * 0.5f;
                        ShojiPanel(b, cx, ShojiZ - 0.03f, w, RoomFloor, Lintel, Frame, Paper, Koshi);
                        ShojiPanel(b, cx + (i == 7 ? 0.04f : -0.04f), ShojiZ + 0.03f, w, RoomFloor, Lintel, Frame, Paper, Koshi);
                    }
                    continue;
                }
                bool half = i % 3 == 1;
                ShojiPanel(b, right - w * 0.5f, ShojiZ - 0.03f, w, RoomFloor, Lintel, Frame, Paper, Koshi);
                ShojiPanel(b, half ? right - w * 0.5f - 0.04f : left + w * 0.5f, ShojiZ + 0.03f, w, RoomFloor, Lintel, Frame, Paper, Koshi);
            }
            b.Place(decor, Stage, "MansionShoji", new[] { frame, paper, koshi, post, dark, floor, seam, ceiling, glow });
        }

        // 腰付き障子 1 枚（框・腰板・和紙・組子）。組子は和紙の手前に出す（明かりの前の細い影）。
        private static void ShojiPanel(TerrainSculpt.BoxBatch b, float cx, float z, float w, float bottom, float top, int frame, int paper, int koshi)
        {
            float h = top - bottom;
            const float Kosi = 0.3f;
            float paperBottom = bottom + Kosi + 0.03f;
            float paperTop = top - 0.04f;
            float paperH = paperTop - paperBottom;
            b.Add(new Vector3(cx, (paperBottom + paperTop) * 0.5f, z + 0.006f), new Vector3(w - 0.06f, paperH, 0.006f), paper);
            b.Add(new Vector3(cx, bottom + 0.17f, z), new Vector3(w - 0.06f, 0.26f, 0.02f), koshi);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Add(new Vector3(cx + s * (w * 0.5f - 0.0225f), bottom + h * 0.5f, z), new Vector3(0.045f, h, 0.035f), frame);
            }
            b.Add(new Vector3(cx, top - 0.0225f, z), new Vector3(w, 0.045f, 0.035f), frame);
            b.Add(new Vector3(cx, bottom + Kosi + 0.01f, z), new Vector3(w, 0.05f, 0.035f), frame);
            b.Add(new Vector3(cx, bottom + 0.02f, z), new Vector3(w, 0.04f, 0.035f), frame);
            for (int k = 1; k <= 3; k++)
            {
                b.Add(new Vector3(cx - w * 0.5f + w * k / 4f, (paperBottom + paperTop) * 0.5f, z - 0.004f), new Vector3(0.016f, paperH, 0.02f), frame);
            }
            for (int k = 1; k <= 6; k++)
            {
                b.Add(new Vector3(cx, paperBottom + paperH * k / 7f, z - 0.004f), new Vector3(w - 0.06f, 0.016f, 0.02f), frame);
            }
        }

        // ---- 座敷（畳・上段・襖の仕切り・奥の壁の襖・行灯・屏風） ----

        private static void Rooms(StageDecor decor, Transform root)
        {
            Material tatamiA = Wood(decor, "TatamiA", new Color(0.72f, 0.67f, 0.42f), 0.28f);
            Material tatamiB = Wood(decor, "TatamiB", new Color(0.66f, 0.62f, 0.38f), 0.18f);
            Material heri = Wood(decor, "TatamiHeri", new Color(0.07f, 0.09f, 0.08f), 0.3f);
            Material lacquer = Wood(decor, "BlackLacquer", new Color(0.035f, 0.03f, 0.03f), 0.88f);
            Material gold = Metal(decor, "FusumaGold", new Color(0.8f, 0.6f, 0.27f), 0.6f, 0.55f);
            Material leaf = Metal(decor, "FusumaGoldLeaf", new Color(0.9f, 0.7f, 0.33f), 0.7f, 0.62f);
            Material post = Wood(decor, "MansionPost", new Color(0.4f, 0.28f, 0.18f), 0.4f);
            Material dark = Wood(decor, "MansionNageshi", new Color(0.3f, 0.2f, 0.13f), 0.5f);
            Material plaster = Wood(decor, "MansionPlaster", new Color(0.92f, 0.9f, 0.84f), 0.1f);
            Material andon = decor.Unlit("AndonPaper", new Color(1.25f, 0.9f, 0.55f));
            var b = new TerrainSculpt.BoxBatch(10);
            const int TatamiA = 0, TatamiB = 1, Heri = 2, Lacquer = 3, Gold = 4, Leaf = 5, Post = 6, Dark = 7, Plaster = 8, Andon = 9;
            // 畳（1 枚 1.9 × 0.955m。黒い縁）。真ん中の座敷の奥の半分は上段の間。
            for (int r = 0; r < 9; r++)
            {
                float z0 = ShojiZ + r * TatamiDepth;
                for (int c = 0; c < Bays; c++)
                {
                    float x = HouseX0 + (c + 0.5f) * Bay;
                    bool upper = x > CenterRoom0 && x < CenterRoom1 && r >= 5;
                    float top = upper ? UpperFloor : RoomFloor;
                    b.Add(new Vector3(x, top - 0.03f, z0 + TatamiDepth * 0.5f), new Vector3(Bay - 0.012f, 0.06f, TatamiDepth - 0.012f), (r + c) % 2 == 0 ? TatamiA : TatamiB);
                    b.Add(new Vector3(x, top - 0.028f, z0 + 0.018f), new Vector3(Bay - 0.01f, 0.062f, 0.036f), Heri);
                    b.Add(new Vector3(x, top - 0.028f, z0 + TatamiDepth - 0.018f), new Vector3(Bay - 0.01f, 0.062f, 0.036f), Heri);
                }
            }
            b.Add(new Vector3((CenterRoom0 + CenterRoom1) * 0.5f, (RoomFloor + UpperFloor) * 0.5f, UpperZ), new Vector3(CenterRoom1 - CenterRoom0, UpperFloor - RoomFloor + 0.02f, 0.1f), Lacquer);
            // 部屋の仕切り（金地の襖 4 枚ずつと黒い縁、上は欄間）と柱。
            foreach (float x in new[] { CenterRoom0, CenterRoom1 })
            {
                float zMid = (ShojiZ + BackZ) * 0.5f;
                float length = BackZ - ShojiZ;
                b.Add(new Vector3(x, (RoomFloor + Lintel) * 0.5f, zMid), new Vector3(0.06f, Lintel - RoomFloor, length), Gold);
                for (int k = 0; k <= 4; k++)
                {
                    b.Add(new Vector3(x, (RoomFloor + Lintel) * 0.5f, ShojiZ + length * k / 4f), new Vector3(0.08f, Lintel - RoomFloor, 0.04f), Lacquer);
                }
                b.Add(new Vector3(x, Lintel + 0.08f, zMid), new Vector3(0.16f, 0.16f, length), Dark);
                b.Add(new Vector3(x, (Lintel + 0.16f + Ceiling) * 0.5f, zMid), new Vector3(0.08f, Ceiling - Lintel - 0.16f, length), Dark);
                b.Add(new Vector3(x, (RoomFloor + Ceiling) * 0.5f, BackZ), new Vector3(0.22f, Ceiling - RoomFloor, 0.22f), Post);
            }
            // 奥の壁（左右の部屋）: 金地の襖（金箔の継ぎ目の格子）・黒い縁と引手・長押・小壁。
            foreach ((float x0, float x1) in new[] { (HouseX0, CenterRoom0), (CenterRoom1, HouseX1) })
            {
                float mid = (x0 + x1) * 0.5f;
                float width = x1 - x0;
                b.Add(new Vector3(mid, (RoomFloor + Lintel) * 0.5f, BackZ), new Vector3(width, Lintel - RoomFloor, 0.06f), Gold);
                const float Square = 0.32f;
                for (float y = RoomFloor + Square * 0.5f; y < Lintel - 0.05f; y += Square)
                {
                    for (float x = x0 + Square * 0.5f; x < x1 - 0.05f; x += Square)
                    {
                        if (decor.Random.NextDouble() < 0.45)
                        {
                            float sy = Mathf.Min(Square, Lintel - (y - Square * 0.5f)) - 0.008f;
                            b.Add(new Vector3(x, y, BackZ - 0.033f), new Vector3(Square - 0.008f, sy, 0.004f), Leaf);
                        }
                    }
                }
                int panels = Mathf.RoundToInt(width / Bay) * 2;
                float pw = width / panels;
                for (int k = 0; k <= panels; k++)
                {
                    b.Add(new Vector3(x0 + k * pw, (RoomFloor + Lintel) * 0.5f, BackZ - 0.045f), new Vector3(0.035f, Lintel - RoomFloor, 0.02f), Lacquer);
                    if (k < panels)
                    {
                        float hx = x0 + k * pw + (k % 2 == 0 ? pw - 0.12f : 0.12f);
                        b.Add(new Vector3(hx, RoomFloor + 0.85f, BackZ - 0.045f), new Vector3(0.07f, 0.1f, 0.02f), Lacquer);
                    }
                }
                b.Add(new Vector3(mid, Lintel - 0.02f, BackZ - 0.045f), new Vector3(width, 0.04f, 0.02f), Lacquer);
                b.Add(new Vector3(mid, RoomFloor + 0.02f, BackZ - 0.045f), new Vector3(width, 0.04f, 0.02f), Lacquer);
                b.Add(new Vector3(mid, Lintel + 0.08f, BackZ - 0.07f), new Vector3(width, 0.16f, 0.1f), Dark);
                b.Add(new Vector3(mid, (Lintel + 0.16f + Ceiling) * 0.5f, BackZ), new Vector3(width, Ceiling - Lintel - 0.16f, 0.08f), Plaster);
                for (float x = x0; x <= x1 + 0.01f; x += Bay)
                {
                    b.Add(new Vector3(x, Lintel + 0.08f, BackZ - 0.125f), new Vector3(0.1f, 0.1f, 0.02f), Gold);
                }
            }
            // 真ん中の座敷の奥の長押・小壁（床の間・違い棚の上）。
            float cMid = (CenterRoom0 + CenterRoom1) * 0.5f;
            b.Add(new Vector3(cMid, Lintel + 0.08f, BackZ - 0.07f), new Vector3(CenterRoom1 - CenterRoom0, 0.16f, 0.1f), Dark);
            b.Add(new Vector3(cMid, (Lintel + 0.4f + Ceiling) * 0.5f, BackZ), new Vector3(CenterRoom1 - CenterRoom0, Ceiling - Lintel - 0.4f, 0.08f), Plaster);
            // 行灯（四本の脚の木の枠に和紙。中の灯で光る）。
            foreach (Vector3 at in new[] { new Vector3(-8.2f, RoomFloor, 7.4f), new Vector3(8.6f, RoomFloor, 6.3f), new Vector3(16.4f, RoomFloor, 7.6f) })
            {
                b.Add(at + new Vector3(0f, 0.5f, 0f), new Vector3(0.3f, 0.52f, 0.3f), Andon);
                foreach (Vector2 c in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
                {
                    b.Add(at + new Vector3(c.x * 0.17f, 0.42f, c.y * 0.17f), new Vector3(0.03f, 0.84f, 0.03f), Dark);
                }
                b.Add(at + new Vector3(0f, 0.8f, 0f), new Vector3(0.38f, 0.03f, 0.38f), Dark);
                b.Add(at + new Vector3(0f, 0.2f, 0f), new Vector3(0.38f, 0.03f, 0.38f), Dark);
            }
            // 金屏風（右の部屋。6 枚を山と谷に折って立てる）。
            for (int k = 0; k < 6; k++)
            {
                float yaw = k % 2 == 0 ? 28f : -28f;
                var at = new Vector3(12.6f + k * 0.56f, RoomFloor + 0.8f, 10.6f);
                b.Add(at, new Vector3(0.6f, 1.6f, 0.03f), Leaf, yaw);
                b.Add(at + new Vector3(0f, 0.81f, 0f), new Vector3(0.62f, 0.03f, 0.05f), Lacquer, yaw);
            }
            b.Place(decor, Stage, "MansionRooms", new[] { tatamiA, tatamiB, heri, lacquer, gold, leaf, post, dark, plaster, andon });
        }

        // ---- 真ん中の座敷の奥: 付書院・床の間・違い棚 ----

        private static void Alcoves(StageDecor decor, Transform root)
        {
            Material lacquer = Wood(decor, "BlackLacquer", new Color(0.035f, 0.03f, 0.03f), 0.88f);
            Material polished = Wood(decor, "TokonomaBoard", new Color(0.42f, 0.28f, 0.17f), 0.8f);
            Material pillar = Wood(decor, "Tokobashira", new Color(0.5f, 0.34f, 0.21f), 0.75f);
            Material earth = decor.Lit("JurakuWall", new Color(0.74f, 0.6f, 0.43f));
            Material plaster = Wood(decor, "MansionPlaster", new Color(0.92f, 0.9f, 0.84f), 0.1f);
            Material dark = Wood(decor, "MansionNageshi", new Color(0.3f, 0.2f, 0.13f), 0.5f);
            Material gold = Metal(decor, "FusumaGold", new Color(0.8f, 0.6f, 0.27f), 0.6f, 0.55f);
            Material paper = decor.Unlit("ShojiPaper", new Color(1.02f, 0.83f, 0.6f));
            Material frame = Wood(decor, "ShojiFrame", new Color(0.66f, 0.54f, 0.4f), 0.35f);
            Material mount = decor.Lit("KakejikuMount", new Color(0.2f, 0.27f, 0.25f));
            Material scroll = decor.Lit("KakejikuPaper", new Color(0.86f, 0.82f, 0.7f));
            Material ink = decor.Lit("KakejikuInk", new Color(0.16f, 0.16f, 0.18f));
            Material seal = decor.Lit("KakejikuSeal", new Color(0.7f, 0.12f, 0.08f));
            Material bronze = Metal(decor, "TaikobashiGiboshi", new Color(0.42f, 0.34f, 0.2f), 0.75f, 0.6f);
            var b = new TerrainSculpt.BoxBatch(12);
            const int Lacquer = 0, Polished = 1, Earth = 2, Plaster = 3, Dark = 4, Gold = 5, Paper = 6, Frame = 7, Mount = 8, Scroll = 9, Ink = 10, Seal = 11;
            float shoin0 = CenterRoom0, shoin1 = CenterRoom0 + 3.3f;
            float toko0 = shoin1, toko1 = shoin1 + 3.8f;
            float tana0 = toko1, tana1 = CenterRoom1;
            // 付書院（張り出した机の地板と、明かりを透かす書院障子。上は欄間）。
            const float ShoinDepth = 0.85f;
            float desk = UpperFloor + 0.42f;
            b.Add(new Vector3((shoin0 + shoin1) * 0.5f, (UpperFloor + desk) * 0.5f, BackZ + 0.02f), new Vector3(shoin1 - shoin0, desk - UpperFloor, 0.06f), Dark);
            b.Add(new Vector3((shoin0 + shoin1) * 0.5f, desk + 0.03f, BackZ + ShoinDepth * 0.5f), new Vector3(shoin1 - shoin0, 0.06f, ShoinDepth + 0.06f), Polished);
            for (int k = 0; k < 4; k++)
            {
                float pw = (shoin1 - shoin0 - 0.2f) / 4f;
                float cx = shoin0 + 0.1f + (k + 0.5f) * pw;
                b.Add(new Vector3(cx, (desk + Lintel - 0.1f) * 0.5f, BackZ + ShoinDepth), new Vector3(pw - 0.04f, Lintel - 0.1f - desk - 0.06f, 0.01f), Paper);
                b.Add(new Vector3(cx - pw * 0.5f, (desk + Lintel - 0.1f) * 0.5f, BackZ + ShoinDepth - 0.01f), new Vector3(0.04f, Lintel - 0.1f - desk, 0.03f), Frame);
                for (int g = 1; g < 6; g++)
                {
                    b.Add(new Vector3(cx - pw * 0.5f + pw * g / 6f, (desk + Lintel - 0.1f) * 0.5f, BackZ + ShoinDepth - 0.015f), new Vector3(0.012f, Lintel - 0.16f - desk, 0.015f), Frame);
                }
                for (int g = 1; g < 9; g++)
                {
                    b.Add(new Vector3(cx, desk + (Lintel - 0.1f - desk) * g / 9f, BackZ + ShoinDepth - 0.015f), new Vector3(pw - 0.04f, 0.012f, 0.015f), Frame);
                }
            }
            b.Add(new Vector3((shoin0 + shoin1) * 0.5f, Lintel - 0.05f, BackZ + ShoinDepth * 0.5f), new Vector3(shoin1 - shoin0, 0.1f, ShoinDepth + 0.1f), Dark);
            b.Add(new Vector3((shoin0 + shoin1) * 0.5f, Lintel + 0.25f, BackZ + ShoinDepth), new Vector3(shoin1 - shoin0, 0.5f, 0.02f), Paper);
            foreach (float x in new[] { shoin0 + 0.06f, shoin1 - 0.06f })
            {
                b.Add(new Vector3(x, (UpperFloor + Ceiling) * 0.5f, BackZ + ShoinDepth * 0.5f), new Vector3(0.06f, Ceiling - UpperFloor, ShoinDepth), Plaster);
            }
            // 床の間（床框・床板・聚楽壁・落掛。床柱は丸い磨き丸太）。
            const float TokoDepth = 1.0f;
            float tokoFloor = UpperFloor + 0.18f;
            b.Add(new Vector3((toko0 + toko1) * 0.5f, (UpperFloor + tokoFloor) * 0.5f, BackZ + 0.04f), new Vector3(toko1 - toko0, tokoFloor - UpperFloor, 0.1f), Lacquer);
            b.Add(new Vector3((toko0 + toko1) * 0.5f, tokoFloor - 0.02f, BackZ + TokoDepth * 0.5f), new Vector3(toko1 - toko0, 0.04f, TokoDepth), Polished);
            b.Add(new Vector3((toko0 + toko1) * 0.5f, (tokoFloor + Ceiling) * 0.5f, BackZ + TokoDepth), new Vector3(toko1 - toko0, Ceiling - tokoFloor, 0.06f), Earth);
            foreach (float x in new[] { toko0 + 0.03f, toko1 - 0.03f })
            {
                b.Add(new Vector3(x, (tokoFloor + Ceiling) * 0.5f, BackZ + TokoDepth * 0.5f), new Vector3(0.06f, Ceiling - tokoFloor, TokoDepth), Earth);
            }
            float otoshi = Lintel + 0.27f;
            b.Add(new Vector3((toko0 + toko1) * 0.5f, otoshi, BackZ), new Vector3(toko1 - toko0, 0.09f, 0.1f), Dark);
            // 掛軸（表装・本紙の墨の山並み・落款・軸・風帯）。
            float sx = (toko0 + toko1) * 0.5f;
            float sz = BackZ + TokoDepth - 0.04f;
            b.Add(new Vector3(sx, 2.27f, sz), new Vector3(0.74f, 1.86f, 0.01f), Mount);
            b.Add(new Vector3(sx, 2.3f, sz - 0.008f), new Vector3(0.54f, 1.1f, 0.01f), Scroll);
            (float X, float Y, float Length, float Angle, float Width)[] strokes =
            {
                (-0.12f, 2.1f, 0.42f, 58f, 0.022f), (0.02f, 2.14f, 0.36f, -52f, 0.02f), (0.1f, 1.98f, 0.3f, 50f, 0.016f), (0.17f, 2.0f, 0.26f, -48f, 0.014f),
                (-0.05f, 2.45f, 0.28f, 62f, 0.012f), (0.04f, 2.46f, 0.22f, -60f, 0.012f), (-0.16f, 1.86f, 0.3f, 4f, 0.01f), (0.12f, 1.84f, 0.22f, -3f, 0.01f),
            };
            foreach (var s in strokes)
            {
                b.Add(new Vector3(sx + s.X, s.Y, sz - 0.016f), new Vector3(s.Width, s.Length, 0.004f), Ink, Quaternion.Euler(0f, 0f, s.Angle), false, false);
            }
            b.Add(new Vector3(sx + 0.19f, 2.66f, sz - 0.016f), new Vector3(0.05f, 0.05f, 0.004f), Seal);
            b.Add(new Vector3(sx, 1.33f, sz - 0.02f), new Vector3(0.86f, 0.05f, 0.05f), Lacquer);
            foreach (float x in new[] { -0.12f, 0.12f })
            {
                b.Add(new Vector3(sx + x, 2.98f, sz - 0.014f), new Vector3(0.05f, 0.42f, 0.004f), Mount);
            }
            // 違い棚（地袋・段違いの棚と海老束・筆返し・天袋）。
            const float TanaDepth = 0.9f;
            float tanaMid = (tana0 + tana1) * 0.5f;
            b.Add(new Vector3(tanaMid, (UpperFloor + Ceiling) * 0.5f, BackZ + TanaDepth), new Vector3(tana1 - tana0, Ceiling - UpperFloor, 0.06f), Plaster);
            b.Add(new Vector3(tana1 - 0.03f, (UpperFloor + Ceiling) * 0.5f, BackZ + TanaDepth * 0.5f), new Vector3(0.06f, Ceiling - UpperFloor, TanaDepth), Plaster);
            foreach ((float y0, float y1) in new[] { (UpperFloor, UpperFloor + 0.46f), (2.6f, Lintel + 0.05f) })
            {
                b.Add(new Vector3(tanaMid, (y0 + y1) * 0.5f, BackZ + TanaDepth * 0.5f), new Vector3(tana1 - tana0 - 0.1f, y1 - y0, TanaDepth - 0.05f), Dark);
                b.Add(new Vector3(tanaMid, y1 + 0.02f, BackZ + TanaDepth * 0.5f), new Vector3(tana1 - tana0 - 0.06f, 0.04f, TanaDepth), Polished);
                for (int k = 0; k < 2; k++)
                {
                    float pw = (tana1 - tana0 - 0.16f) * 0.5f;
                    float cx = tana0 + 0.08f + (k + 0.5f) * pw;
                    b.Add(new Vector3(cx, (y0 + y1) * 0.5f, BackZ + 0.02f), new Vector3(pw - 0.05f, y1 - y0 - 0.06f, 0.02f), Gold);
                    b.Add(new Vector3(cx + (k == 0 ? pw * 0.32f : -pw * 0.32f), (y0 + y1) * 0.5f, BackZ + 0.005f), new Vector3(0.05f, 0.08f, 0.01f), Lacquer);
                }
            }
            float shelfL = 1.95f, shelfR = 2.2f, split = tana0 + (tana1 - tana0) * 0.52f;
            b.Add(new Vector3((tana0 + 0.15f + split + 0.15f) * 0.5f, shelfL, BackZ + TanaDepth * 0.5f), new Vector3(split - tana0, 0.05f, TanaDepth - 0.12f), Lacquer);
            b.Add(new Vector3((split - 0.15f + tana1 - 0.15f) * 0.5f, shelfR, BackZ + TanaDepth * 0.5f), new Vector3(tana1 - split, 0.05f, TanaDepth - 0.12f), Lacquer);
            b.Add(new Vector3(split, (shelfL + shelfR) * 0.5f, BackZ + TanaDepth * 0.5f), new Vector3(0.05f, shelfR - shelfL, 0.05f), Lacquer);
            b.Add(new Vector3(tana0 + 0.17f, shelfL + 0.045f, BackZ + TanaDepth * 0.5f), new Vector3(0.04f, 0.05f, TanaDepth - 0.12f), Lacquer);
            b.Add(new Vector3(tana1 - 0.17f, shelfR + 0.045f, BackZ + TanaDepth * 0.5f), new Vector3(0.04f, 0.05f, TanaDepth - 0.12f), Lacquer);
            // 文箱（右の棚の上。黒漆に金の紐）。
            b.Add(new Vector3(split + 0.6f, shelfR + 0.08f, BackZ + 0.45f), new Vector3(0.36f, 0.1f, 0.26f), Lacquer);
            b.Add(new Vector3(split + 0.6f, shelfR + 0.08f, BackZ + 0.31f), new Vector3(0.03f, 0.105f, 0.005f), Gold);
            b.Place(decor, Stage, "MansionAlcoves", new[] { lacquer, polished, earth, plaster, dark, gold, paper, frame, mount, scroll, ink, seal });

            // 床柱（磨き丸太）と、花入（銅の壺に紅葉の枝）、香炉。
            decor.Cylinder("Tokobashira", root, new Vector3(toko1, (UpperFloor + Ceiling) * 0.5f, BackZ + 0.02f), new Vector3(0.26f, (Ceiling - UpperFloor) * 0.5f, 0.26f), pillar);
            Mesh vase = ProceduralMesh.Lathe(Stage, "Hanaire", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.1f, 0f), new Vector2(0.15f, 0.12f), new Vector2(0.14f, 0.28f), new Vector2(0.07f, 0.4f),
                new Vector2(0.06f, 0.48f), new Vector2(0.09f, 0.52f), new Vector2(0.001f, 0.52f),
            }, 16);
            var vaseAt = new Vector3(toko1 - 0.75f, tokoFloor, BackZ + 0.5f);
            ProceduralMesh.Place("Hanaire", root, vase, vaseAt, Quaternion.identity, Vector3.one, bronze);
            Mesh censer = ProceduralMesh.Lathe(Stage, "Koro", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.08f, 0f), new Vector2(0.11f, 0.06f), new Vector2(0.11f, 0.12f), new Vector2(0.07f, 0.16f),
                new Vector2(0.03f, 0.2f), new Vector2(0.001f, 0.21f),
            }, 14);
            ProceduralMesh.Place("Koro", root, censer, new Vector3(tana0 + 0.55f, shelfL + 0.025f, BackZ + 0.45f), Quaternion.identity, Vector3.one, bronze);
            var twig = new ForestMeshes(1);
            twig.Tube(0, new List<Vector3> { vaseAt + new Vector3(0f, 0.45f, 0f), vaseAt + new Vector3(-0.12f, 0.85f, -0.05f), vaseAt + new Vector3(-0.42f, 1.12f, -0.1f) },
                new List<float> { 0.018f, 0.012f, 0.006f }, 6, true);
            twig.Place(Stage, "HanaireTwig", root, pillar);
            Material maple = ForestFoliage.Material(decor, "YashikiMapleLeaves", Color.white, 0.85f, 0.08f, false, true);
            ForestFoliage.Crown(decor, Stage, "HanaireLeaves", root, vaseAt, new[]
            {
                new Blob(vaseAt + new Vector3(-0.32f, 1.08f, -0.1f), new Vector3(0.28f, 0.18f, 0.16f), 0, 1),
                new Blob(vaseAt + new Vector3(-0.1f, 0.86f, -0.06f), new Vector3(0.18f, 0.14f, 0.12f), 0),
            }, 60f, 0.12f, maple, false);
        }

        // ---- 襖絵（左の部屋は老松、右の部屋は梅。金雲） ----

        private static void Paintings(StageDecor decor, Transform root)
        {
            Material trunk = decor.Lit("PaintingTrunk", new Color(0.22f, 0.15f, 0.1f));
            Material needles = decor.Lit("PaintingPine", new Color(0.1f, 0.22f, 0.13f));
            Material cloud = Metal(decor, "PaintingGoldCloud", new Color(0.96f, 0.78f, 0.42f), 0.75f, 0.7f);
            Material blossom = decor.Lit("PaintingPlumWhite", new Color(0.96f, 0.93f, 0.9f));
            Material pink = decor.Lit("PaintingPlumPink", new Color(0.92f, 0.5f, 0.56f));
            float z = BackZ - 0.05f;
            var strokes = new TerrainSculpt.BoxBatch(3);
            // 老松: 低く這う太い幹から、長い枝が右へ伸びる。
            Vector2[] pine = { new Vector2(-12.7f, 0.85f), new Vector2(-12.2f, 1.45f), new Vector2(-11.3f, 1.95f), new Vector2(-10f, 2.2f), new Vector2(-8.2f, 2.3f),
                new Vector2(-6.4f, 2.2f), new Vector2(-4.6f, 2.42f) };
            for (int i = 0; i < pine.Length - 1; i++)
            {
                float width = Mathf.Lerp(0.34f, 0.1f, i / (float)(pine.Length - 2));
                strokes.Strut(new Vector3(pine[i].x, pine[i].y, z), new Vector3(pine[i + 1].x, pine[i + 1].y, z), width, 0.01f, 0);
            }
            strokes.Strut(new Vector3(-11.3f, 1.95f, z), new Vector3(-12.3f, 2.6f, z), 0.12f, 0.01f, 0);
            strokes.Strut(new Vector3(-8.2f, 2.3f, z), new Vector3(-8.8f, 2.75f, z), 0.07f, 0.01f, 0);
            // 梅: 折れ曲がる黒い幹と細い枝、白と紅の花。
            Vector2[] plum = { new Vector2(14.8f, 0.85f), new Vector2(14.5f, 1.35f), new Vector2(15.3f, 1.8f), new Vector2(16.6f, 2.05f), new Vector2(18.1f, 1.9f),
                new Vector2(19.6f, 2.3f), new Vector2(21f, 2.55f) };
            for (int i = 0; i < plum.Length - 1; i++)
            {
                float width = Mathf.Lerp(0.26f, 0.06f, i / (float)(plum.Length - 2));
                strokes.Strut(new Vector3(plum[i].x, plum[i].y, z), new Vector3(plum[i + 1].x, plum[i + 1].y, z), width, 0.01f, 0);
            }
            var twigs = new List<(Vector2, Vector2)>
            {
                (new Vector2(15.3f, 1.8f), new Vector2(14.9f, 2.6f)), (new Vector2(16.6f, 2.05f), new Vector2(16.9f, 2.8f)), (new Vector2(18.1f, 1.9f), new Vector2(18.4f, 1.3f)),
                (new Vector2(19.6f, 2.3f), new Vector2(19.3f, 2.85f)), (new Vector2(17.2f, 2.0f), new Vector2(17.9f, 2.6f)),
            };
            foreach ((Vector2 a, Vector2 c) in twigs)
            {
                strokes.Strut(new Vector3(a.x, a.y, z), new Vector3(c.x, c.y, z), 0.035f, 0.01f, 0);
                for (int k = 0; k < 9; k++)
                {
                    Vector2 p = Vector2.Lerp(a, c, decor.Range(0.2f, 1f)) + new Vector2(decor.Range(-0.12f, 0.12f), decor.Range(-0.1f, 0.1f));
                    strokes.Add(new Vector3(p.x, p.y, z - 0.008f), new Vector3(0.07f, 0.07f, 0.004f), decor.Random.NextDouble() < 0.6 ? 1 : 2, Quaternion.Euler(0f, 0f, 45f), false, false);
                }
            }
            strokes.Place(decor, Stage, "FusumaStrokes", new[] { trunk, blossom, pink });
            // 松の葉の塊（平たく縁の荒い形）と金雲（長く伸びた明るい金）。
            var pads = new ForestMeshes(2);
            Vector3[] clumps =
            {
                new Vector3(-12.6f, 2.8f, 0.7f), new Vector3(-11.5f, 1.75f, 0.55f), new Vector3(-10.4f, 2.55f, 0.75f), new Vector3(-8.9f, 2.72f, 0.6f),
                new Vector3(-7.3f, 2.55f, 0.8f), new Vector3(-5.6f, 2.62f, 0.7f), new Vector3(-4.3f, 2.5f, 0.55f), new Vector3(-9.6f, 1.95f, 0.5f),
            };
            int seed = 500;
            foreach (Vector3 c in clumps)
            {
                pads.Boulder(0, new Vector3(c.x, c.y, z - 0.012f), new Vector3(c.z, c.z * 0.32f, 0.012f), seed++, 0.4f);
            }
            foreach ((float x, float y, float length) in new[] { (-13.4f, 1.15f, 2.2f), (-7.6f, 1.05f, 2.6f), (-3.4f, 1.3f, 1.4f), (11.6f, 2.75f, 2.4f),
                (20.6f, 1.2f, 2.2f), (13.6f, 1.05f, 1.6f), (-6f, 2.9f, 1.8f) })
            {
                pads.Boulder(1, new Vector3(x, y, z + 0.008f), new Vector3(length * 0.5f, 0.17f, 0.008f), seed++, 0.3f);
            }
            pads.Place(Stage, "FusumaPads", root, needles, cloud);
        }

        // ---- 屋根（入母屋・本瓦葺き）と千鳥破風 ----

        private static void Roof(StageDecor decor, Transform root)
        {
            Material tile = Metal(decor, "YashikiKawara", new Color(0.2f, 0.21f, 0.24f), 0.2f, 0.45f);
            Material row = Metal(decor, "YashikiKawaraRow", new Color(0.28f, 0.29f, 0.32f), 0.3f, 0.6f);
            Material hafu = Wood(decor, "YashikiHafu", new Color(0.26f, 0.17f, 0.11f), 0.4f);
            Material lattice = Wood(decor, "YashikiKitsuneGoshi", new Color(0.13f, 0.09f, 0.07f), 0.3f);
            Material soffit = Wood(decor, "YashikiNokiura", new Color(0.52f, 0.4f, 0.28f), 0.3f);
            Material gold = Metal(decor, "YashikiGold", new Color(0.88f, 0.68f, 0.3f), 0.85f, 0.7f);
            Material mortar = Wood(decor, "YashikiMendo", new Color(0.9f, 0.88f, 0.82f), 0.1f);
            Material bar = Wood(decor, "YashikiLatticeBar", new Color(0.38f, 0.27f, 0.17f), 0.35f);
            var roof = new ForestMeshes(5);
            const int Tile = 0, Row = 1, Hafu = 2, Lattice = 3, Soffit = 4;
            float Left(float d) => RoofX0 + Mathf.Min(d, GableSet);
            float Right(float d) => RoofX1 - Mathf.Min(d, GableSet);
            // 前と奥の流れ（妻より下は寄棟の線で、上は妻の所で切る）。
            Patch(roof, Tile, 86, 25, (u, v) =>
            {
                float d = v * RoofHalf;
                return new Vector3(Mathf.Lerp(Left(d), Right(d), u), RoofY(d), RoofZ0 + d);
            }, new Vector3(0f, 1f, -1f));
            Patch(roof, Tile, 86, 25, (u, v) =>
            {
                float d = v * RoofHalf;
                return new Vector3(Mathf.Lerp(Left(d), Right(d), u), RoofY(d), RoofZ1 - d);
            }, new Vector3(0f, 1f, 1f));
            var bars = new TerrainSculpt.BoxBatch(4);
            float gableBottom = RoofY(GableSet);
            float ridgeY = RoofY(RoofHalf);
            float ridgeZ = RoofZ0 + RoofHalf;
            foreach (float side in new[] { -1f, 1f })
            {
                float end = side < 0f ? RoofX0 : RoofX1;
                // 寄棟の部分（妻の下まで）。
                Patch(roof, Tile, 30, 10, (u, v) =>
                {
                    float d = v * GableSet;
                    return new Vector3(end - side * d, RoofY(d), Mathf.Lerp(RoofZ0 + d, RoofZ1 - d, u));
                }, new Vector3(side, 1f, 0f));
                // 妻（木連格子の三角）と破風板。
                float gx = end - side * (GableSet + 0.05f);
                Patch(roof, Lattice, 30, 6, (u, v) =>
                {
                    float z = Mathf.Lerp(RoofZ0 + GableSet, RoofZ1 - GableSet, u);
                    float top = Mathf.Max(gableBottom, RoofY(Mathf.Min(z - RoofZ0, RoofZ1 - z)) - 0.15f);
                    return new Vector3(gx, Mathf.Lerp(gableBottom - 0.05f, top, v), z);
                }, new Vector3(side, 0f, 0f));
                float bx = end - side * (GableSet - 0.12f);
                Patch(roof, Hafu, 40, 1, (u, v) =>
                {
                    float z = Mathf.Lerp(RoofZ0 + GableSet - 0.2f, RoofZ1 - GableSet + 0.2f, u);
                    float top = RoofY(Mathf.Min(z - RoofZ0, RoofZ1 - z)) + 0.06f;
                    return new Vector3(bx, Mathf.Lerp(top - 0.48f, top, v), z);
                }, new Vector3(side, 0f, 0f));
                // 格子の桟（横と縦）。
                for (float y = gableBottom + 0.25f; y < ridgeY - 0.3f; y += 0.3f)
                {
                    float halfWidth = HalfDepthAt(y) - 0.15f;
                    if (halfWidth > 0.1f)
                    {
                        bars.Add(new Vector3(gx + side * 0.03f, y, ridgeZ), new Vector3(0.04f, 0.04f, halfWidth * 2f), 0);
                    }
                }
                for (float z = RoofZ0 + GableSet + 0.3f; z < RoofZ1 - GableSet - 0.2f; z += 0.3f)
                {
                    float top = RoofY(Mathf.Min(z - RoofZ0, RoofZ1 - z)) - 0.2f;
                    if (top > gableBottom + 0.1f)
                    {
                        bars.Add(new Vector3(gx + side * 0.03f, (gableBottom + top) * 0.5f, z), new Vector3(0.04f, top - gableBottom, 0.04f), 0);
                    }
                }
                // 懸魚（破風の頂の下の飾り板。金の六葉）。
                bars.Add(new Vector3(bx + side * 0.04f, ridgeY - 0.75f, ridgeZ), new Vector3(0.06f, 0.8f, 0.62f), 1);
                bars.Add(new Vector3(bx + side * 0.08f, ridgeY - 0.45f, ridgeZ), new Vector3(0.03f, 0.16f, 0.16f), 2);
                // 降り棟（破風の上）と隅棟（寄棟の角の線）。
                var fall = new List<Vector3>();
                var fallR = new List<float>();
                for (float z = RoofZ0 + GableSet - 0.1f; z <= RoofZ1 - GableSet + 0.11f; z += 0.45f)
                {
                    fall.Add(new Vector3(end - side * (GableSet - 0.05f), RoofY(Mathf.Min(z - RoofZ0, RoofZ1 - z)) + 0.17f, z));
                    fallR.Add(0.15f);
                }
                roof.Tube(Row, fall, fallR, 8, true);
                foreach (float front in new[] { 1f, -1f })
                {
                    var hip = new List<Vector3>();
                    var hipR = new List<float>();
                    for (int k = 0; k <= 8; k++)
                    {
                        float d = GableSet * k / 8f;
                        float z = front > 0f ? RoofZ0 + d : RoofZ1 - d;
                        hip.Add(new Vector3(end - side * d, RoofY(d) + 0.17f, z));
                        hipR.Add(0.15f);
                    }
                    roof.Tube(Row, hip, hipR, 8, true);
                    // 隅の小さな鬼瓦。
                    float cz = front > 0f ? RoofZ0 + 0.35f : RoofZ1 - 0.35f;
                    bars.Add(new Vector3(end - side * 0.35f, RoofY(0.35f) + 0.4f, cz), new Vector3(0.42f, 0.55f, 0.42f), 3, Quaternion.Euler(0f, 45f, 0f), true, true);
                }
                // 寄棟の部分の瓦の列。
                for (float z = RoofZ0 + 0.17f; z < RoofZ1 - 0.1f; z += 0.34f)
                {
                    float length = Mathf.Min(Mathf.Min(z - RoofZ0, RoofZ1 - z), GableSet);
                    float zz = z;
                    TileRow(roof, Row, d => new Vector3(end - side * d, RoofY(d), zz), length);
                }
            }
            // 前の流れの瓦の列（寄棟の線まで、真ん中は棟まで）。
            for (float x = RoofX0 + 0.17f; x < RoofX1 - 0.1f; x += 0.34f)
            {
                float e = Mathf.Min(x - RoofX0, RoofX1 - x);
                float xx = x;
                TileRow(roof, Row, d => new Vector3(xx, RoofY(d), RoofZ0 + d), e < GableSet ? e : RoofHalf);
            }
            // 軒裏（前と左右。化粧の野地）。
            Patch(roof, Soffit, 40, 2, (u, v) => new Vector3(Mathf.Lerp(RoofX0, RoofX1, u), Mathf.Lerp(RoofEave - 0.27f, Beam + 0.08f, v), Mathf.Lerp(RoofZ0, PostZ - 0.16f, v)),
                Vector3.down);
            foreach (float side in new[] { -1f, 1f })
            {
                float end = side < 0f ? RoofX0 : RoofX1;
                float wall = side < 0f ? HouseX0 - 0.13f : HouseX1 + 0.13f;
                Patch(roof, Soffit, 30, 2, (u, v) => new Vector3(Mathf.Lerp(end, wall, v), Mathf.Lerp(RoofEave - 0.27f, Beam + 0.08f, v), Mathf.Lerp(RoofZ0, RoofZ1, u)), Vector3.down);
            }
            ChidoriHafu(roof, bars, Tile, Row, Hafu, Lattice);
            roof.Place(Stage, "MansionRoof", root, tile, row, hafu, lattice, soffit);
            bars.Place(decor, Stage, "MansionRoofBars", new[] { bar, hafu, gold, row });

            // 大棟（台・白い面戸・熨斗瓦の段・冠瓦）と鬼瓦、軒先の茅負、垂木。
            var b = new TerrainSculpt.BoxBatch(4);
            const int Ridge = 0, Mortar = 1, Timber = 2, Gold = 3;
            float ridge0 = RoofX0 + GableSet - 0.15f, ridge1 = RoofX1 - GableSet + 0.15f;
            float ridgeMid = (ridge0 + ridge1) * 0.5f, ridgeLength = ridge1 - ridge0;
            b.Add(new Vector3(ridgeMid, ridgeY + 0.08f, ridgeZ), new Vector3(ridgeLength, 0.34f, 0.92f), Ridge, 0f, true);
            b.Add(new Vector3(ridgeMid, ridgeY + 0.28f, ridgeZ), new Vector3(ridgeLength - 0.1f, 0.06f, 0.8f), Mortar);
            for (int i = 0; i < 5; i++)
            {
                b.Add(new Vector3(ridgeMid, ridgeY + 0.36f + i * 0.09f, ridgeZ), new Vector3(ridgeLength - 0.2f, 0.085f, i % 2 == 0 ? 0.7f : 0.66f), Ridge);
            }
            b.Add(new Vector3(ridgeMid, ridgeY + 0.86f, ridgeZ), new Vector3(ridgeLength - 0.3f, 0.18f, 0.38f), Ridge);
            foreach (float x in new[] { ridge0, ridge1 })
            {
                b.Add(new Vector3(x, ridgeY + 0.72f, ridgeZ), new Vector3(0.34f, 1.5f, 1.2f), Ridge, 0f, true);
                b.Add(new Vector3(x, ridgeY + 1.0f, ridgeZ - 0.62f), new Vector3(0.36f, 0.12f, 0.03f), Gold);
            }
            b.Add(new Vector3((RoofX0 + RoofX1) * 0.5f, RoofEave - 0.13f, RoofZ0 + 0.06f), new Vector3(RoofX1 - RoofX0 + 0.12f, 0.3f, 0.14f), Timber);
            b.Add(new Vector3((RoofX0 + RoofX1) * 0.5f, RoofEave - 0.13f, RoofZ1 - 0.06f), new Vector3(RoofX1 - RoofX0 + 0.12f, 0.3f, 0.14f), Timber);
            foreach (float x in new[] { RoofX0 + 0.06f, RoofX1 - 0.06f })
            {
                b.Add(new Vector3(x, RoofEave - 0.13f, (RoofZ0 + RoofZ1) * 0.5f), new Vector3(0.14f, 0.3f, RoofZ1 - RoofZ0), Timber);
            }
            for (float x = RoofX0 + 0.25f; x < RoofX1 - 0.2f; x += 0.38f)
            {
                b.Strut(new Vector3(x, RoofEave - 0.33f, RoofZ0 + 0.12f), new Vector3(x, Beam + 0.04f, PostZ - 0.16f), 0.08f, 0.1f, Timber);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float end = side < 0f ? RoofX0 : RoofX1;
                float wall = side < 0f ? HouseX0 - 0.14f : HouseX1 + 0.14f;
                for (float z = RoofZ0 + 0.25f; z < RoofZ1 - 0.2f; z += 0.38f)
                {
                    b.Strut(new Vector3(end - side * 0.12f, RoofEave - 0.33f, z), new Vector3(wall, Beam + 0.04f, z), 0.1f, 0.08f, Timber);
                }
            }
            b.Place(decor, Stage, "MansionRidge", new[] { row, mortar, hafu, gold });
            // 鬼瓦の丸い頭と鳥衾。
            foreach (float x in new[] { ridge0, ridge1 })
            {
                decor.Cylinder("OnigawaraTop", root, new Vector3(x, ridgeY + 1.47f, ridgeZ), new Vector3(1.2f, 0.17f, 1.2f), row).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                float outward = x < ridgeMid ? -1f : 1f;
                decor.Cylinder("Torifusuma", root, new Vector3(x + outward * 0.35f, ridgeY + 1.75f, ridgeZ), new Vector3(0.2f, 0.45f, 0.2f), row)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, -outward * 55f);
            }
        }

        // 妻の三角の、高さ y での棟からの半分の奥行き（屋根の面の高さ y の所の、軒先からの距離を逆に解く）。
        private static float HalfDepthAt(float y)
        {
            float t = Mathf.Clamp01((y - RoofEave) / RoofRise);
            return RoofHalf - Mathf.Pow(t, 1f / RoofCurve) * RoofHalf;
        }

        /// <summary>
        /// 千鳥破風（前の流れの真ん中に載る三角の破風。正面を向く）。小さな切妻の屋根の面は奥へ伸ばして大きな屋根に埋める（埋まった所は
        /// 隠れる）。三角の妻は木連格子、前に破風板と懸魚、頂に鬼瓦。
        /// </summary>
        private static void ChidoriHafu(ForestMeshes roof, TerrainSculpt.BoxBatch bars, int tile, int row, int hafu, int lattice)
        {
            const float D = 2f;
            const float Slope = 0.85f;
            float c = HouseMid;
            float zg = RoofZ0 + D;
            float baseY = RoofY(D);
            float apex = baseY + 2.8f;
            float w = (apex - 0.3f - baseY) / Slope;
            float we = w + 0.7f;
            float ye = apex - Slope * we;
            float zFront = zg - 0.8f;
            float zBack = zg + 5f;
            float slopeLength = Mathf.Sqrt(we * we + (apex - ye) * (apex - ye));
            foreach (float side in new[] { -1f, 1f })
            {
                Patch(roof, tile, 12, 10, (u, v) => new Vector3(c + side * we * v, Mathf.Lerp(apex, ye, v), Mathf.Lerp(zFront, zBack, u)), new Vector3(side * Slope, 1f, 0f));
                for (float z = zFront + 0.17f; z < zg + 2.6f; z += 0.34f)
                {
                    float zz = z;
                    TileRow(roof, row, d =>
                    {
                        float t = d / slopeLength;
                        return new Vector3(c + side * we * (1f - t), Mathf.Lerp(ye, apex, t), zz);
                    }, slopeLength);
                }
                // 破風板（前の端の斜めの板）と、その上の降り棟。
                bars.Strut(new Vector3(c, apex - 0.22f, zFront + 0.06f), new Vector3(c + side * (we + 0.08f), ye - 0.22f, zFront + 0.06f), 0.44f, 0.12f, 1);
                var edge = new List<Vector3> { new Vector3(c, apex + 0.12f, zFront + 0.12f), new Vector3(c + side * we, ye + 0.12f, zFront + 0.12f) };
                roof.Tube(row, edge, new List<float> { 0.13f, 0.13f }, 8, true);
            }
            // 三角の妻（木連格子）と桟。
            Patch(roof, lattice, 16, 4, (u, v) =>
            {
                float x = Mathf.Lerp(c - w, c + w, u);
                float top = Mathf.Max(baseY, apex - 0.3f - Slope * Mathf.Abs(x - c));
                return new Vector3(x, Mathf.Lerp(baseY, top, v), zg);
            }, Vector3.back);
            for (float y = baseY + 0.25f; y < apex - 0.4f; y += 0.28f)
            {
                float half = (apex - 0.3f - y) / Slope;
                bars.Add(new Vector3(c, y, zg - 0.03f), new Vector3(half * 2f, 0.04f, 0.04f), 0);
            }
            for (float x = c - w + 0.28f; x < c + w - 0.2f; x += 0.28f)
            {
                float top = apex - 0.3f - Slope * Mathf.Abs(x - c);
                if (top > baseY + 0.1f)
                {
                    bars.Add(new Vector3(x, (baseY + top) * 0.5f, zg - 0.03f), new Vector3(0.04f, top - baseY, 0.04f), 0);
                }
            }
            // 棟（奥へ埋まる）・懸魚（金の縁と六葉）・頂の鬼瓦。
            roof.Tube(row, new List<Vector3> { new Vector3(c, apex + 0.14f, zFront), new Vector3(c, apex + 0.14f, zBack) }, new List<float> { 0.16f, 0.16f }, 10, true);
            bars.Add(new Vector3(c, apex - 0.85f, zFront + 0.02f), new Vector3(0.62f, 0.8f, 0.06f), 1);
            bars.Add(new Vector3(c, apex - 0.85f, zFront + 0.035f), new Vector3(0.7f, 0.88f, 0.03f), 2);
            bars.Add(new Vector3(c, apex - 0.55f, zFront - 0.02f), new Vector3(0.16f, 0.16f, 0.03f), 2);
            bars.Add(new Vector3(c, apex + 0.55f, zFront + 0.12f), new Vector3(0.8f, 1.0f, 0.3f), 3, 0f, true);
        }

        // ---- 軒の釣灯籠 ----

        private static void HangingLanterns(StageDecor decor, Transform root)
        {
            Material bronze = Metal(decor, "TsuriDoroBronze", new Color(0.3f, 0.26f, 0.17f), 0.7f, 0.5f);
            Material glow = decor.Unlit("TsuriDoroGlow", new Color(1.3f, 0.82f, 0.45f));
            Mesh kasa = ProceduralMesh.Lathe(Stage, "TsuriDoroKasa", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.25f, 0f), new Vector2(0.27f, 0.03f), new Vector2(0.13f, 0.13f), new Vector2(0.05f, 0.17f), new Vector2(0.03f, 0.22f),
                new Vector2(0.001f, 0.24f),
            }, 6);
            Mesh fire = ProceduralMesh.Lathe(Stage, "TsuriDoroFire", new[] { new Vector2(0.001f, 0f), new Vector2(0.15f, 0f), new Vector2(0.15f, 0.28f), new Vector2(0.001f, 0.28f) }, 6);
            Mesh foot = ProceduralMesh.Lathe(Stage, "TsuriDoroFoot", new[]
            {
                new Vector2(0.001f, 0f), new Vector2(0.11f, 0f), new Vector2(0.18f, 0.05f), new Vector2(0.18f, 0.08f), new Vector2(0.001f, 0.08f),
            }, 6);
            const float Z = 1.35f;
            float ceiling = Mathf.Lerp(RoofEave - 0.27f, Beam + 0.08f, (Z - RoofZ0) / (PostZ - 0.16f - RoofZ0));
            for (int i = 0; i < 5; i++)
            {
                float x = HouseX0 + Bay * (2 + i * 4);
                const float Bottom = 2.85f;
                ProceduralMesh.Place("TsuriDoroFoot", root, foot, new Vector3(x, Bottom, Z), Quaternion.identity, Vector3.one, bronze);
                NoShadow(ProceduralMesh.Place("TsuriDoroFire", root, fire, new Vector3(x, Bottom + 0.08f, Z), Quaternion.identity, Vector3.one, glow));
                ProceduralMesh.Place("TsuriDoroKasa", root, kasa, new Vector3(x, Bottom + 0.36f, Z), Quaternion.identity, Vector3.one, bronze);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3f;
                    decor.Box("TsuriDoroBar", root, new Vector3(x + Mathf.Cos(a) * 0.15f, Bottom + 0.22f, Z + Mathf.Sin(a) * 0.15f), new Vector3(0.025f, 0.3f, 0.025f), bronze);
                }
                float chainBottom = Bottom + 0.6f;
                decor.Box("TsuriDoroChain", root, new Vector3(x, (chainBottom + ceiling) * 0.5f, Z), new Vector3(0.025f, ceiling - chainBottom, 0.025f), bronze);
            }
        }
    }
}
