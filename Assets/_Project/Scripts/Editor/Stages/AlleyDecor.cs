using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 路地裏と下水道（AlleyStage）の飾り。見た目だけ（当たりはない）。
    /// 路地: 奥に並ぶ 2 階建ての店（飲み屋の赤ちょうちんと暖簾、縦のネオン看板、シャッター、2 階の窓の明かり、室外機と配管とメーター）、
    /// 奥の電柱と絡まる電線、遊ぶ面の電柱（コンクリートの柱・腕木・碍子・変圧器）、自販機（光る前面と商品の列）、たばこ屋の売店（トタン屋根）、
    /// 濡れた路面の水たまり、マンホールの枠と外した蓋、細い雨、遠くの夜のビル群（Kenney の City Kit Commercial。窓のネオン）。
    /// 下水道: 奥の壁のアーチの開口から見える、地下神殿のような調圧水槽（太い柱の列と、ナトリウム灯）、壁の配管のフランジ、檻のついた灯り、
    /// 右の端の吐き口の鉄格子、水路の縁のぬめり。
    /// </summary>
    internal static class AlleyDecor
    {
        private const string Stage = "Alley";

        // 路地と下水道の飾りを並べる横の範囲（通りと下水道は撃破の線の外まで地続き。カメラの端より外まで並べる。2026-12-01 の要望）。
        private const float Span = 112f;

        public static void Decorate(StageDecor decor)
        {
            Materials m = new Materials(decor);
            ReplaceWithModels(decor, m);
            SnackSign(decor, m);
            LadderSigns(decor, m);
            Shopfronts(decor, m);
            FrontFacades(decor, m);
            Wires(decor, m);
            Street(decor, m);
            Sewer(decor, m);
            Skyline(decor);
            Rain(decor);
        }

        private sealed class Materials
        {
            public readonly Material Plaster, Wood, DarkWood, Tile, Shutter, Concrete, Steel, White, Black, Glass, Asphalt, Puddle;
            public readonly Material WarmWindow, ShopGlow, Lantern, LanternCap, Noren, NorenRed, NeonPink, NeonCyan, NeonYellow, NeonGreen;
            public readonly Material Sodium, SewerWall, Slime, Rust, Wire;

            public Materials(StageDecor decor)
            {
                Plaster = decor.Lit("AlleyPlaster", new Color(0.55f, 0.5f, 0.44f));
                Wood = decor.Lit("AlleyWood", new Color(0.34f, 0.24f, 0.16f));
                DarkWood = decor.Lit("AlleyDarkWood", new Color(0.18f, 0.13f, 0.1f));
                Tile = decor.Lit("AlleyTile", new Color(0.42f, 0.44f, 0.46f));
                Shutter = decor.Lit("AlleyShutter", new Color(0.5f, 0.52f, 0.54f));
                Shutter.SetFloat("_Metallic", 0.5f);
                Concrete = decor.Lit("AlleyConcrete", new Color(0.45f, 0.45f, 0.46f));
                Steel = decor.Lit("AlleySteel", new Color(0.3f, 0.31f, 0.34f));
                Steel.SetFloat("_Metallic", 0.6f);
                White = decor.Lit("AlleyWhite", new Color(0.82f, 0.83f, 0.82f));
                Black = decor.Lit("AlleyBlack", new Color(0.05f, 0.05f, 0.06f));
                Glass = decor.Lit("AlleyGlass", new Color(0.08f, 0.1f, 0.14f));
                Glass.SetFloat("_Smoothness", 0.9f);
                Asphalt = decor.Lit("AlleyAsphalt", new Color(0.12f, 0.12f, 0.13f));
                Puddle = decor.Lit("AlleyPuddle", new Color(0.03f, 0.03f, 0.05f));
                Puddle.SetFloat("_Smoothness", 0.97f);
                Puddle.SetFloat("_Metallic", 0.2f);
                WarmWindow = decor.Unlit("AlleyWarmWindow", new Color(1.1f, 0.78f, 0.45f));
                ShopGlow = decor.Unlit("AlleyShopGlow", new Color(0.9f, 0.62f, 0.32f));
                Lantern = decor.Unlit("AlleyLantern", new Color(1.6f, 0.32f, 0.18f));
                LanternCap = Black;
                Noren = decor.Lit("AlleyNoren", new Color(0.12f, 0.18f, 0.42f));
                NorenRed = decor.Lit("AlleyNorenRed", new Color(0.55f, 0.1f, 0.1f));
                NeonPink = decor.Unlit("AlleyNeonPink", new Color(2.2f, 0.35f, 1.3f));
                NeonCyan = decor.Unlit("AlleyNeonCyan", new Color(0.3f, 1.8f, 2.2f));
                NeonYellow = decor.Unlit("AlleyNeonYellow", new Color(2.2f, 1.7f, 0.4f));
                NeonGreen = decor.Unlit("AlleyNeonGreen", new Color(0.4f, 2.1f, 0.8f));
                Sodium = decor.Unlit("AlleySodium", new Color(1.4f, 0.75f, 0.3f));
                SewerWall = decor.Lit("AlleySewerWall", new Color(0.3f, 0.31f, 0.3f));
                Slime = decor.Lit("AlleySlime", new Color(0.16f, 0.22f, 0.14f));
                Slime.SetFloat("_Smoothness", 0.8f);
                Rust = decor.Lit("AlleyRust", new Color(0.36f, 0.2f, 0.12f));
                Wire = decor.Unlit("AlleyWire", new Color(0.03f, 0.03f, 0.04f));
            }

            public Material Neon(int i)
            {
                switch (((i % 4) + 4) % 4)
                {
                    case 0: return NeonPink;
                    case 1: return NeonCyan;
                    case 2: return NeonYellow;
                    default: return NeonGreen;
                }
            }
        }

        // 地形の見た目を外して、自前の模型で見せる（電柱・腕木・アンテナ・自販機・売店）。名前 + "Model" の飾り。
        // スナックの看板（跳ね返す物。範囲 1.4 × 3.2m の板）: 渡り廊下（下の面 14.5m）から 2 本の鎖で吊り、正面に黒い枠と、白く光る面に
        // 縦書きの 4 文字を思わせる濃い色の札（店の名前）。
        private static void SnackSign(StageDecor decor, Materials m)
        {
            float x = AlleyStage.SnackSignX;
            const float bottom = 9.8f;
            const float top = 13f;
            const float face = -0.66f;
            Material glow = decor.Unlit("SnackFace", new Color(1.3f, 1.05f, 1.15f));
            Material letter = decor.Unlit("SnackLetter", new Color(0.75f, 0.06f, 0.32f));
            var b = new TerrainSculpt.BoxBatch(4);
            b.Add(new Vector3(x, (bottom + top) * 0.5f, face), new Vector3(1.1f, top - bottom - 0.3f, 0.02f), 0);
            for (int i = 0; i < 4; i++)
            {
                float y = top - 0.55f - i * 0.68f;
                b.Add(new Vector3(x, y, face - 0.012f), new Vector3(0.5f, 0.08f, 0.01f), 1);
                b.Add(new Vector3(x - 0.08f, y - 0.14f, face - 0.012f), new Vector3(0.08f, 0.32f, 0.01f), 1);
                b.Add(new Vector3(x + 0.12f, y - 0.2f, face - 0.012f), new Vector3(0.26f, 0.07f, 0.01f), 1);
            }
            foreach ((float y, float h) in new[] { (top - 0.08f, 0.16f), (bottom + 0.08f, 0.16f) })
            {
                b.Add(new Vector3(x, y, face - 0.01f), new Vector3(1.36f, h, 0.04f), 2);
            }
            foreach (float side in new[] { -0.6f, 0.6f })
            {
                b.Add(new Vector3(x + side, (bottom + top) * 0.5f, face - 0.01f), new Vector3(0.14f, top - bottom, 0.04f), 2);
                // 吊りの鎖（看板の上から渡り廊下の下の面まで）。
                for (float y = top + 0.1f; y < 14.45f; y += 0.18f)
                {
                    b.Add(new Vector3(x + side * 0.7f, y + 0.07f, 0f), new Vector3(0.05f, 0.14f, 0.05f), 3);
                }
            }
            GameObject sign = b.Place(decor, Stage, "SnackSign", new[] { glow, letter, m.Black, m.Steel });
            sign.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // 梯子の降り口と登り口の看板（2026-12-01 の要望: 梯子が背景に溶けて、使える物に見えない。降り口の近くに下向きの矢印、登り口の
        // 近くに上向きの矢印の看板。古く朽ちた、まわりに合う見た目）。錆びた鉄の支柱に、色あせた黄色の鉄板（錆の染みと、はげた塗装、
        // 黒い縁、ボルト）。矢印は夜でも読めるように少しだけ光る白い塗料。少し傾けて立てる。
        private static void LadderSigns(StageDecor decor, Materials m)
        {
            Material paint = decor.Lit("SignPaint", new Color(0.62f, 0.54f, 0.22f));
            Material stain = decor.Lit("SignRust", new Color(0.3f, 0.15f, 0.07f));
            Material peel = decor.Lit("SignPeel", new Color(0.45f, 0.44f, 0.4f));
            Material arrow = decor.Unlit("SignArrow", new Color(1.05f, 1.02f, 0.92f));
            Material[] materials = { m.Rust, paint, stain, peel, arrow, m.Black };
            const int Post = 0, Paint = 1, Stain = 2, Peel = 3, Arrow = 4, Border = 5;
            var b = new TerrainSculpt.BoxBatch(materials.Length);
            float street = AlleyStage.Street;
            var signs = new List<(Vector3 Foot, bool Up, float Lean)>();
            foreach (float x in AlleyStage.ManholeXs)
            {
                // 降り口（通りのマンホールの左）と、登り口（下水道の床の梯子の右）。
                signs.Add((new Vector3(x - 1.35f, street, 1.5f), false, 4f));
                signs.Add((new Vector3(x + 1.4f, AlleyStage.Floor, 1.4f), true, -3f));
            }
            // 建物の非常はしご: 通りに登り口、屋上に降り口。
            signs.Add((new Vector3(-35.8f, street, 1.4f), true, -5f));
            signs.Add((new Vector3(-39.4f, 10f, 1.1f), false, 3f));
            signs.Add((new Vector3(35.8f, street, 1.4f), true, 5f));
            signs.Add((new Vector3(39.4f, 14f, 1.1f), false, -4f));
            foreach (var sign in signs)
            {
                Quaternion tilt = Quaternion.Euler(0f, sign.Lean * 2f, sign.Lean);
                void Put(Vector3 local, Vector3 size, int material, float roll = 0f)
                {
                    b.Add(sign.Foot + tilt * local, size, material, tilt * Quaternion.Euler(0f, 0f, roll), false, false);
                }
                const float plateY = 1.55f;
                Put(new Vector3(0f, 0.85f, 0.08f), new Vector3(0.08f, 1.7f, 0.08f), Post);
                Put(new Vector3(0f, plateY, 0f), new Vector3(0.84f, 0.84f, 0.04f), Paint);
                // 黒い縁（4 辺）。
                Put(new Vector3(0f, plateY + 0.4f, -0.025f), new Vector3(0.84f, 0.04f, 0.01f), Border);
                Put(new Vector3(0f, plateY - 0.4f, -0.025f), new Vector3(0.84f, 0.04f, 0.01f), Border);
                Put(new Vector3(0.4f, plateY, -0.025f), new Vector3(0.04f, 0.84f, 0.01f), Border);
                Put(new Vector3(-0.4f, plateY, -0.025f), new Vector3(0.04f, 0.84f, 0.01f), Border);
                // 矢印（軸と、頭の 2 本の斜めの棒）。
                float dir = sign.Up ? 1f : -1f;
                Put(new Vector3(0f, plateY - dir * 0.06f, -0.03f), new Vector3(0.1f, 0.44f, 0.01f), Arrow);
                Put(new Vector3(-0.09f, plateY + dir * 0.13f, -0.031f), new Vector3(0.1f, 0.3f, 0.01f), Arrow, dir * -45f);
                Put(new Vector3(0.09f, plateY + dir * 0.13f, -0.031f), new Vector3(0.1f, 0.3f, 0.01f), Arrow, dir * 45f);
                // 錆の染み（上の縁から垂れる筋と、角の広い染み）と、はげた塗装、ボルト。
                for (int i = 0; i < 4; i++)
                {
                    float sx = decor.Range(-0.34f, 0.34f);
                    float length = decor.Range(0.12f, 0.36f);
                    Put(new Vector3(sx, plateY + 0.38f - length * 0.5f, -0.026f), new Vector3(decor.Range(0.03f, 0.06f), length, 0.008f), Stain);
                }
                Put(new Vector3(decor.Range(-0.3f, 0.3f), plateY - 0.3f, -0.027f), new Vector3(0.22f, 0.14f, 0.008f), Stain, decor.Range(-20f, 20f));
                Put(new Vector3(decor.Range(-0.28f, 0.28f), plateY + decor.Range(-0.2f, 0.2f), -0.027f), new Vector3(0.12f, 0.08f, 0.008f), Peel, decor.Range(-30f, 30f));
                Put(new Vector3(0f, plateY + 0.3f, -0.03f), new Vector3(0.05f, 0.05f, 0.02f), Post);
                Put(new Vector3(0f, plateY - 0.3f, -0.03f), new Vector3(0.05f, 0.05f, 0.02f), Post);
            }
            GameObject placed = b.Place(decor, Stage, "LadderSigns", materials);
            placed.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ワイヤーが刺さる電柱・腕木・アンテナの模型の奥行き（オレンジの縁は地形の正面 z −2 に出るので、模型をそのすぐ奥へ寄せる）。
        private const float PoleZ = -1.75f;

        private static void ReplaceWithModels(StageDecor decor, Materials m)
        {
            Transform terrain = GameObject.Find("Terrain").transform;
            Transform Hide(string name)
            {
                Transform box = terrain.Find(name);
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
                var model = new GameObject(name + "Model").transform;
                model.SetParent(decor.Root, false);
                return model;
            }

            // 電柱（コンクリートの丸い柱。上の方に腕木と白い碍子、片方に変圧器、足掛けの金具）。
            foreach ((string pole, string arm, float x, bool transformer) in new[] { ("PoleWest", "CrossarmWest", -12f, true), ("PoleEast", "CrossarmEast", 12f, false) })
            {
                Transform p = Hide(pole);
                decor.Cylinder("Pole", p, new Vector3(x, 6.5f, PoleZ), new Vector3(0.42f, 6.5f, 0.42f), m.Concrete);
                for (float y = 2.5f; y < 12f; y += 0.45f)
                {
                    decor.Box("Step", p, new Vector3(x + (Mathf.Repeat(y, 0.9f) < 0.45f ? 0.28f : -0.28f), y, PoleZ), new Vector3(0.22f, 0.04f, 0.04f), m.Steel);
                }
                if (transformer)
                {
                    decor.Cylinder("Transformer", p, new Vector3(x + 0.55f, 9.6f, PoleZ + 0.2f), new Vector3(0.6f, 0.55f, 0.6f), m.Tile);
                    decor.Box("TransformerBand", p, new Vector3(x + 0.35f, 9.6f, PoleZ + 0.2f), new Vector3(0.12f, 0.12f, 0.12f), m.Steel);
                }
                Transform a = Hide(arm);
                decor.Box("Crossarm", a, new Vector3(x, 12.15f, PoleZ), new Vector3(3f, 0.22f, 0.18f), m.Steel);
                foreach (float dx in new[] { -1.3f, -0.45f, 0.45f, 1.3f })
                {
                    decor.Cylinder("Insulator", a, new Vector3(x + dx, 12.42f, PoleZ), new Vector3(0.14f, 0.12f, 0.14f), m.White);
                }
                decor.Box("PoleCap", a, new Vector3(x, 13.05f, PoleZ), new Vector3(0.48f, 0.1f, 0.48f), m.Steel);
            }
            // アンテナ（屋上の細い柱と、横に張り出した素子）。
            Transform antenna = Hide("Antenna");
            decor.Cylinder("Mast", antenna, new Vector3(45.2f, 17f, PoleZ), new Vector3(0.12f, 3f, 0.12f), m.Steel);
            for (int i = 0; i < 6; i++)
            {
                decor.Box("Element", antenna, new Vector3(45.2f, 18.2f + i * 0.28f, PoleZ), new Vector3(1.6f - i * 0.12f, 0.04f, 0.04f), m.Steel);
            }
            // 自販機 3 台（光る前面・商品の見本の列・ボタン・取り出し口）。上に乗れる（地形の上の面 2.4m）。
            Transform vending = Hide("VendingMachines");
            Material[] bodies = { decor.Lit("VendingRed", new Color(0.7f, 0.08f, 0.08f)), decor.Lit("VendingWhite", new Color(0.85f, 0.86f, 0.86f)),
                decor.Lit("VendingBlue", new Color(0.12f, 0.24f, 0.62f)) };
            Material front = decor.Unlit("VendingFront", new Color(1.1f, 1.08f, 1.02f));
            Material[] cans = { m.NeonYellow, m.NeonCyan, m.NeonPink, m.NeonGreen };
            for (int i = 0; i < 3; i++)
            {
                float cx = -22f + 0.67f + i * 1.33f;
                decor.Box("Body", vending, new Vector3(cx, 1.2f, 0f), new Vector3(1.28f, 2.4f, 2.2f), bodies[i]);
                decor.Box("Display", vending, new Vector3(cx, 1.62f, -1.11f), new Vector3(1.04f, 1.1f, 0.02f), front);
                for (int row = 0; row < 3; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        decor.Box("Can", vending, new Vector3(cx - 0.4f + col * 0.2f, 1.25f + row * 0.36f, -1.13f), new Vector3(0.1f, 0.2f, 0.02f), cans[(row + col + i) % cans.Length]);
                    }
                }
                decor.Box("Slot", vending, new Vector3(cx, 0.32f, -1.11f), new Vector3(0.8f, 0.22f, 0.02f), m.Black);
                decor.Box("Buttons", vending, new Vector3(cx + 0.4f, 0.85f, -1.11f), new Vector3(0.14f, 0.4f, 0.02f), m.Steel);
            }
            // たばこ屋のような売店（板の壁・下ろしたシャッター・トタンの波板の屋根・小さな看板の灯）。上に乗れる（地形の上の面 3.2m）。
            Transform kiosk = Hide("Kiosk");
            decor.Box("Walls", kiosk, new Vector3(20f, 1.4f, 0f), new Vector3(6f, 2.8f, 3.4f), m.Wood);
            decor.Box("Shutter", kiosk, new Vector3(20f, 1.3f, -1.71f), new Vector3(4.4f, 2f, 0.02f), m.Shutter);
            for (float y = 0.4f; y < 2.3f; y += 0.16f)
            {
                decor.Box("ShutterRib", kiosk, new Vector3(20f, y, -1.73f), new Vector3(4.4f, 0.03f, 0.02f), m.Steel);
            }
            decor.Box("Roof", kiosk, new Vector3(20f, 3f, 0f), new Vector3(6.4f, 0.4f, 4f), m.Rust);
            for (float x = 17f; x <= 23f; x += 0.35f)
            {
                decor.Box("Corrugation", kiosk, new Vector3(x, 3.21f, 0f), new Vector3(0.1f, 0.03f, 3.98f), m.Steel);
            }
            decor.Box("SignLight", kiosk, new Vector3(20f, 2.55f, -1.75f), new Vector3(3f, 0.32f, 0.04f), m.ShopGlow);
        }

        // 奥の店の並び（遊ぶ面の後ろ。路地の幅 x -38〜38）。2 階建てで、1 階は店、2 階は住まい。
        private static void Shopfronts(StageDecor decor, Materials m)
        {
            Material[] facades = { m.Plaster, m.Wood, m.Tile, decor.Lit("AlleyPlasterWarm", new Color(0.62f, 0.52f, 0.4f)) };
            var materials = new List<Material> { m.Plaster, m.Wood, m.Tile, facades[3], m.DarkWood, m.Shutter, m.Steel, m.White, m.Black, m.Glass, m.WarmWindow,
                m.ShopGlow, m.Noren, m.NorenRed, m.NeonPink, m.NeonCyan, m.NeonYellow, m.NeonGreen, m.Lantern };
            int Index(Material material) => materials.IndexOf(material);
            var b = new TerrainSculpt.BoxBatch(materials.Count);
            int shop = 0;
            for (float x = -Span; x < Span;)
            {
                float width = Mathf.Min(decor.Range(4.6f, 7.4f), Span - x);
                if (width < 3f)
                {
                    break;
                }
                float height = decor.Range(6f, 9.5f);
                float cx = x + width * 0.5f;
                const float z = 6.5f;
                const float depth = 6f;
                Material facade = facades[decor.Random.Next(facades.Length)];
                b.Add(new Vector3(cx, height * 0.5f, z), new Vector3(width - 0.15f, height, depth), Index(facade));
                float front = z - depth * 0.5f;
                // 1 階: 店の奥の明かり（ガラス越し）か、下ろしたシャッター。
                bool open = decor.Random.NextDouble() < 0.7;
                if (open)
                {
                    b.Add(new Vector3(cx, 1.3f, front - 0.02f), new Vector3(width - 1.2f, 2.4f, 0.04f), Index(m.ShopGlow));
                    b.Add(new Vector3(cx, 2.65f, front - 0.06f), new Vector3(width - 0.9f, 0.3f, 0.12f), Index(m.DarkWood));
                    // 暖簾（3〜4 枚の布）と、飲み屋は赤ちょうちんを左右に。
                    int panels = width > 6f ? 4 : 3;
                    Material noren = decor.Random.NextDouble() < 0.5 ? m.Noren : m.NorenRed;
                    for (int i = 0; i < panels; i++)
                    {
                        float px = cx - (panels - 1) * 0.42f + i * 0.84f;
                        b.Add(new Vector3(px, 2.05f, front - 0.1f), new Vector3(0.76f, 0.9f, 0.02f), Index(noren));
                    }
                    if (decor.Random.NextDouble() < 0.6)
                    {
                        foreach (float side in new[] { -1f, 1f })
                        {
                            b.Add(new Vector3(cx + side * (width * 0.5f - 0.6f), 2.3f, front - 0.4f), new Vector3(0.42f, 0.6f, 0.42f), Index(m.Lantern));
                            b.Add(new Vector3(cx + side * (width * 0.5f - 0.6f), 2.63f, front - 0.4f), new Vector3(0.3f, 0.06f, 0.3f), Index(m.Black));
                        }
                    }
                }
                else
                {
                    b.Add(new Vector3(cx, 1.25f, front - 0.02f), new Vector3(width - 0.8f, 2.5f, 0.04f), Index(m.Shutter));
                    for (float y = 0.2f; y < 2.5f; y += 0.18f)
                    {
                        b.Add(new Vector3(cx, y, front - 0.05f), new Vector3(width - 0.8f, 0.03f, 0.02f), Index(m.Steel));
                    }
                }
                // 1 階と 2 階の間の庇。
                b.Add(new Vector3(cx, 3.05f, front - 0.45f), new Vector3(width - 0.3f, 0.12f, 0.9f), Index(m.DarkWood), 0f, true);
                // 2 階の窓（点いている・消えている）と、窓の格子。
                int windows = width > 6f ? 3 : 2;
                for (int i = 0; i < windows; i++)
                {
                    float wx = cx - (windows - 1) * 0.5f * 1.7f + i * 1.7f;
                    bool lit = decor.Random.NextDouble() < 0.55;
                    b.Add(new Vector3(wx, 4.6f, front - 0.02f), new Vector3(1.1f, 1.1f, 0.04f), Index(lit ? m.WarmWindow : m.Glass));
                    b.Add(new Vector3(wx, 4.6f, front - 0.05f), new Vector3(0.04f, 1.1f, 0.03f), Index(m.DarkWood));
                    b.Add(new Vector3(wx, 4.6f, front - 0.05f), new Vector3(1.1f, 0.04f, 0.03f), Index(m.DarkWood));
                }
                // 室外機（白い箱と黒い丸い吹き出し）と、配管・電気のメーター。
                if (decor.Random.NextDouble() < 0.7)
                {
                    float ax = cx + decor.Range(-width * 0.3f, width * 0.3f);
                    b.Add(new Vector3(ax, 5.9f, front - 0.3f), new Vector3(0.9f, 0.6f, 0.5f), Index(m.White));
                    b.Add(new Vector3(ax - 0.12f, 5.9f, front - 0.56f), new Vector3(0.42f, 0.42f, 0.02f), Index(m.Black));
                }
                b.Add(new Vector3(cx + width * 0.5f - 0.35f, height * 0.5f, front - 0.08f), new Vector3(0.1f, height, 0.1f), Index(m.Steel));
                b.Add(new Vector3(cx - width * 0.5f + 0.5f, 1.5f, front - 0.1f), new Vector3(0.3f, 0.4f, 0.14f), Index(m.White));
                // 縦のネオン看板（ところどころ）。
                if (decor.Random.NextDouble() < 0.55)
                {
                    float sx = cx + (decor.Random.NextDouble() < 0.5 ? -1f : 1f) * (width * 0.5f - 0.4f);
                    float top = Mathf.Min(height - 0.4f, decor.Range(6f, 8.5f));
                    b.Add(new Vector3(sx, top - 1.6f, front - 0.6f), new Vector3(0.6f, 3.2f, 0.18f), Index(m.Black));
                    b.Add(new Vector3(sx, top - 1.6f, front - 0.7f), new Vector3(0.46f, 3f, 0.02f), Index(m.Neon(shop)));
                    for (int k = 0; k < 4; k++)
                    {
                        b.Add(new Vector3(sx, top - 0.5f - k * 0.72f, front - 0.72f), new Vector3(0.3f, 0.4f, 0.02f), Index(m.Black));
                    }
                }
                // 屋上の縁と、ところどころの給水タンクやアンテナ。
                b.Add(new Vector3(cx, height + 0.2f, z), new Vector3(width - 0.1f, 0.4f, depth + 0.2f), Index(m.Tile));
                if (decor.Random.NextDouble() < 0.35)
                {
                    b.Add(new Vector3(cx + decor.Range(-1f, 1f), height + 1.1f, z + 1f), new Vector3(1.4f, 1.4f, 1.4f), Index(m.White));
                }
                x += width;
                shop++;
            }
            GameObject row = b.Place(decor, Stage, "AlleyShopfronts", materials.ToArray());
            row.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // 遊ぶ面の建物（左の飲み屋、右のアパート）の正面の飾り（地形の正面〈z -2〉のすぐ手前。地形の面とは重ねない）。
        private static void FrontFacades(StageDecor decor, Materials m)
        {
            const float face = -2.04f;
            // 左の飲み屋: 1 階の格子戸と暖簾と赤ちょうちん、2 階の窓、屋号の行灯。
            decor.Box("BarDoorGlow", new Vector3(-41.5f, 1.25f, face - 0.01f), new Vector3(3.6f, 2.3f, 0.02f), m.ShopGlow);
            for (float x = -43.1f; x <= -39.9f; x += 0.4f)
            {
                decor.Box("BarLattice", new Vector3(x, 1.25f, face - 0.04f), new Vector3(0.05f, 2.3f, 0.03f), m.DarkWood);
            }
            for (int i = 0; i < 3; i++)
            {
                decor.Box("BarNoren", new Vector3(-42.4f + i * 0.9f, 2.25f, face - 0.08f), new Vector3(0.82f, 0.85f, 0.02f), m.Noren);
            }
            foreach (float x in new[] { -44.6f, -38.6f })
            {
                decor.Sphere("Chochin", new Vector3(x, 2.4f, face - 0.45f), new Vector3(0.55f, 0.75f, 0.55f), m.Lantern);
                decor.Box("ChochinCap", new Vector3(x, 2.82f, face - 0.45f), new Vector3(0.36f, 0.08f, 0.36f), m.Black);
            }
            for (int i = 0; i < 3; i++)
            {
                float x = -47.5f + i * 3.6f;
                decor.Box("BarWindow", new Vector3(x, 6.6f, face - 0.01f), new Vector3(2.2f, 1.6f, 0.02f), i == 1 ? m.Glass : m.WarmWindow);
                decor.Box("BarWindowBar", new Vector3(x, 6.6f, face - 0.03f), new Vector3(0.05f, 1.6f, 0.02f), m.DarkWood);
            }
            decor.Box("BarSignBox", new Vector3(-45f, 3.6f, face - 0.15f), new Vector3(3.2f, 0.7f, 0.3f), m.DarkWood);
            decor.Box("BarSignGlow", new Vector3(-45f, 3.6f, face - 0.31f), new Vector3(3f, 0.52f, 0.02f), m.NeonYellow);
            // 右のアパート: 各階の窓（明かり・カーテン）と、外廊下の手すり。
            for (int floor = 0; floor < 4; floor++)
            {
                float y = 1.8f + floor * 3.3f;
                for (int i = 0; i < 3; i++)
                {
                    float x = 40.5f + i * 3.4f;
                    bool lit = (floor * 3 + i) % 3 != 1;
                    decor.Box("AptWindow", new Vector3(x, y, face - 0.01f), new Vector3(1.6f, 1.3f, 0.02f), lit ? m.WarmWindow : m.Glass);
                }
                decor.Box("AptRail", new Vector3(44f, y - 1.05f, face - 0.2f), new Vector3(11.6f, 0.08f, 0.08f), m.Steel);
            }
        }

        // 電線: 電柱の腕木から、奥の電柱と隣の電柱へ垂れ下がる線（たくさん絡まる）。
        private static void Wires(StageDecor decor, Materials m)
        {
            var root = new GameObject("Wires").transform;
            root.SetParent(decor.Root, false);
            var poles = new List<Vector3>();
            for (float x = -108f; x <= 108f; x += 18f)
            {
                var top = new Vector3(x, 11.5f + decor.Range(-0.4f, 0.4f), 3.2f);
                decor.Cylinder("BackPole", new Vector3(x, top.y * 0.5f, 3.2f), new Vector3(0.34f, top.y * 0.5f, 0.34f), m.Concrete);
                decor.Box("BackArm", new Vector3(x, top.y - 0.4f, 3.2f), new Vector3(2.4f, 0.16f, 0.16f), m.Steel);
                poles.Add(top);
            }
            poles.Add(new Vector3(-12f, 12.45f, PoleZ));
            poles.Add(new Vector3(12f, 12.45f, PoleZ));
            poles.Sort((a, b) => a.x.CompareTo(b.x));
            int line = 0;
            for (int i = 0; i + 1 < poles.Count; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    Vector3 offset = new Vector3(0f, -k * 0.18f, k * 0.12f);
                    Catenary(root, $"Wire{line++}", poles[i] + offset, poles[i + 1] + offset + new Vector3(0f, decor.Range(-0.2f, 0.2f), 0f), decor.Range(0.6f, 1.4f), m.Wire);
                }
            }
            // 店へ引き込む線。
            for (float x = -102f; x <= 102f; x += decor.Range(5f, 8f))
            {
                Vector3 from = poles[Mathf.Clamp(Mathf.RoundToInt((x + 108f) / 18f), 0, poles.Count - 1)];
                Catenary(root, $"Drop{line++}", from, new Vector3(x, 5.8f, 3.4f), decor.Range(0.4f, 0.9f), m.Wire);
            }
        }

        private static void Catenary(Transform root, string name, Vector3 a, Vector3 b, float sag, Material material)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.useWorldSpace = true;
            line.sharedMaterial = material;
            line.startWidth = line.endWidth = 0.05f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            const int Points = 12;
            line.positionCount = Points;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                line.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * sag * 4f * t * (1f - t));
            }
        }

        // 通り: 濡れた路面の水たまり、マンホール（Manhole）、側溝の蓋。通りは撃破の線の外まで地続きなので、地形の外（±80 より外）の路面の
        // 板と断面も続ける（2026-12-01 の要望）。
        private static void Street(StageDecor decor, Materials m)
        {
            float top = AlleyStage.Street;
            for (float x = -Span + 2f; x < Span - 2f; x += decor.Range(4f, 9f))
            {
                if (System.Array.Exists(AlleyStage.ManholeXs, h => Mathf.Abs(h - x) < 3f))
                {
                    continue;
                }
                decor.Box("Puddle", new Vector3(x, top + 0.006f, decor.Range(-1.2f, 1.2f)), new Vector3(decor.Range(1.2f, 3.2f), 0.004f, decor.Range(0.6f, 1.6f)), m.Puddle)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (float x in AlleyStage.ManholeXs)
            {
                Manhole(decor, m, x, top);
            }
            // 側溝の蓋（奥の店の前に沿って）。
            for (float x = -Span; x < Span; x += 1.2f)
            {
                if (System.Array.Exists(AlleyStage.ManholeXs, h => Mathf.Abs(h - x) < 1.5f))
                {
                    continue;
                }
                decor.Box("Gutter", new Vector3(x, top + 0.01f, 2.6f), new Vector3(1.1f, 0.02f, 0.5f), m.Concrete);
            }
            // 地形の外（左右の撃破の線の向こう）の通りの板と、下水道の天井・床の続き（地形と同じ奥行き。面は地形と重ねない）。
            float reach = AlleyStage.Reach;
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = reach + 0.02f;
                float outer = Span + 40f;
                float cx = side * (inner + outer) * 0.5f;
                decor.Box("StreetBeyond", new Vector3(cx, (AlleyStage.StreetUnder + top) * 0.5f, 0f), new Vector3(outer - inner, top - AlleyStage.StreetUnder, 4f), m.Asphalt);
                decor.Box("SewerFloorBeyond", new Vector3(cx, (AlleyStage.Floor - 70f) * 0.5f, 0.2f), new Vector3(outer - inner, AlleyStage.Floor + 70f, 4.4f), m.SewerWall);
            }
        }

        // マンホール（2026-12-01 の要望: 降り口のマンホールを精巧に。地面に平らに置き、入るために蓋を少しずらした様子）。地形の穴は幅 1.6m の
        // 溝なので、路面には丸い穴だけが見えるように、穴の手前と奥を路面の板でふさぎ、丸い鋳鉄の受け枠を路面と同じ高さにはめる。蓋は
        // 模様（同心円の溝と放射状の突起、真ん中の紋）のある鋳物で、受け枠の右へ少しずらして平らに置く（左の縁が受け枠に掛かる）。
        // 横に蓋を開けるための鍵（L 字の鉄の棒）。穴の中は丸い縦穴（コンクリートの壁と、足掛けの金物）。
        private static void Manhole(StageDecor decor, Materials m, float x, float top)
        {
            float radius = AlleyStage.Hole * 0.5f;
            Material iron = decor.Lit("ManholeIron", new Color(0.17f, 0.16f, 0.15f));
            iron.SetFloat("_Metallic", 0.6f);
            iron.SetFloat("_Smoothness", 0.35f);
            Material worn = decor.Lit("ManholeWorn", new Color(0.46f, 0.43f, 0.4f));
            worn.SetFloat("_Metallic", 0.85f);
            worn.SetFloat("_Smoothness", 0.62f);
            Material rust = decor.Lit("ManholeRust", new Color(0.36f, 0.19f, 0.1f));
            Material shaft = decor.Lit("ManholeShaft", new Color(0.2f, 0.2f, 0.21f));
            // 穴の手前と奥の路面（溝をふさいで丸い穴にする）。
            foreach (float side in new[] { -1f, 1f })
            {
                float near = radius - 0.02f;
                decor.Box("ManholeSlotCover", new Vector3(x, top + 0.004f, side * (near + 2f) * 0.5f), new Vector3(AlleyStage.Hole + 0.02f, 0.008f, 2f - near), m.Asphalt)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // 受け枠（路面と同じ高さの鋳鉄の輪。内側の段に蓋が載る）と、穴の中の丸い縦穴。
            Mesh frame = ProceduralMesh.Lathe(Stage, "ManholeFrame", new[]
            {
                new Vector2(radius + 0.38f, 0.004f), new Vector2(radius + 0.34f, 0.016f), new Vector2(radius + 0.06f, 0.016f), new Vector2(radius, 0.012f),
                new Vector2(radius, -0.12f),
            }, 40, false);
            ProceduralMesh.Place("ManholeFrame", decor.Root, frame, new Vector3(x, top, 0f), Quaternion.identity, Vector3.one, iron);
            Mesh well = ProceduralMesh.Lathe(Stage, "ManholeShaft", new[]
            {
                new Vector2(radius - 0.01f, -0.12f), new Vector2(radius - 0.01f, AlleyStage.StreetUnder - top + 0.05f),
            }, 32, false);
            // 輪郭を下へたどるので、面は軸の側（穴の中）を向く。
            GameObject wellObject = ProceduralMesh.Place("ManholeShaft", decor.Root, well, new Vector3(x, top, 0f), Quaternion.identity, Vector3.one, shaft);
            wellObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 蓋: 同心円の溝のある鋳物の円盤（回転体）と、放射状の突起と真ん中の紋（すり減って明るい）。右へずらして平らに置く。
            Mesh lid = ProceduralMesh.Lathe(Stage, "ManholeLid", new[]
            {
                new Vector2(0f, 0f), new Vector2(radius - 0.04f, 0f), new Vector2(radius - 0.04f, 0.05f), new Vector2(radius - 0.1f, 0.06f),
                new Vector2(radius - 0.12f, 0.045f), new Vector2(radius - 0.24f, 0.045f), new Vector2(radius - 0.26f, 0.06f), new Vector2(radius - 0.34f, 0.06f),
                new Vector2(radius - 0.36f, 0.045f), new Vector2(0.14f, 0.045f), new Vector2(0.12f, 0.065f), new Vector2(0f, 0.065f),
            }, 40);
            var lidRoot = new GameObject("ManholeLid").transform;
            lidRoot.SetParent(decor.Root, false);
            lidRoot.position = new Vector3(x + radius * 1.72f, top + 0.004f, 0.32f);
            lidRoot.rotation = Quaternion.Euler(0f, 17f, 0f);
            ProceduralMesh.Place("Lid", lidRoot, lid, Vector3.zero, Quaternion.identity, Vector3.one, iron);
            var ribs = new TerrainSculpt.BoxBatch(3);
            for (int i = 0; i < 16; i++)
            {
                float a = i * 360f / 16f;
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.right;
                ribs.Add(dir * ((radius - 0.38f + 0.16f) * 0.5f + 0.1f), new Vector3(radius - 0.5f, 0.018f, 0.045f), 1, a);
                ribs.Add(dir * (radius - 0.18f), new Vector3(0.09f, 0.016f, 0.05f), 1, a);
            }
            ribs.Add(new Vector3(0f, 0.07f, 0f), new Vector3(0.12f, 0.012f, 0.12f), 1);
            // 錆の染み（蓋の縁と受け枠の内側）。
            for (int i = 0; i < 6; i++)
            {
                float a = decor.Range(0f, 360f);
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.right;
                ribs.Add(dir * decor.Range(radius - 0.12f, radius - 0.06f) + Vector3.up * 0.012f, new Vector3(decor.Range(0.12f, 0.26f), 0.004f, decor.Range(0.05f, 0.1f)), 2, a + 90f);
            }
            GameObject lidDetail = ribs.Place(decor, Stage, $"ManholeLidDetail{(x < 0f ? "West" : "East")}", new[] { iron, worn, rust });
            lidDetail.transform.SetParent(lidRoot, false);
            lidDetail.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            // 蓋を開ける鍵（L 字の鉄の棒）。
            GameObject bar = decor.Box("ManholeKey", new Vector3(x - radius - 0.9f, top + 0.03f, 0.9f), new Vector3(1.1f, 0.05f, 0.05f), m.Steel);
            bar.transform.rotation = Quaternion.Euler(0f, -24f, 0f);
            GameObject hook = decor.Box("ManholeKeyHook", new Vector3(x - radius - 0.4f, top + 0.03f, 0.71f), new Vector3(0.05f, 0.05f, 0.22f), m.Steel);
            hook.transform.rotation = Quaternion.Euler(0f, -24f, 0f);
        }

        // 下水道（2026-12-01 の要望で作り直した）: 奥の壁（半円のアーチの開口が並ぶ。開口の奥は暗くて見えない横穴）、壁の灯り、水路の
        // 両側から手前へ続く通路（縁石と手すり）、通りより下の何もない所は全部地面（土とコンクリート）でふさぐ（奥の空間が見えないように）。
        private static void Sewer(StageDecor decor, Materials m)
        {
            float floor = AlleyStage.Floor;
            float ceiling = AlleyStage.StreetUnder;
            float height = ceiling - floor;
            float back = AlleyStage.BackWall;
            float front = AlleyStage.ChannelFront;
            Material earth = decor.Lit("AlleyEarth", new Color(0.13f, 0.11f, 0.1f));
            Material dark = decor.Unlit("SewerDarkness", new Color(0.004f, 0.005f, 0.007f));
            var materials = new[] { m.SewerWall, m.Slime, m.Concrete, m.Steel, m.Rust, m.Sodium, m.Black, earth, dark };
            const int Wall = 0, Slime = 1, Concrete = 2, Steel = 3, Rust = 4, Sodium = 5, Black = 6, Earth = 7, Dark = 8;
            var b = new TerrainSculpt.BoxBatch(materials.Length);
            // 奥の壁（z back〜back+0.8）: 12m ごとに幅 6m の半円のアーチの開口（首都圏外郭放水路のような地下の放水路）。開口の上の角は
            // 0.2m の薄い段で円に沿って埋め、手前に石の迫石の輪と要石。開口の奥は短い横穴で、奥ほど暗く、突き当たりは真っ暗（2026-12-01 の
            // 要望: 奥が見えると上の路地と合わないので、奥が暗くて見えない通路に）。
            const float ArchRadius = 3f;
            float spring = ceiling - 0.5f - ArchRadius;
            float wallZ = back + 0.4f;
            for (float x = -Span - 12f; x < Span + 12f; x += 12f)
            {
                b.Add(new Vector3(x + 3f, (floor + ceiling) * 0.5f, wallZ), new Vector3(6f, height, 0.8f), Wall);
                float ox = x + 9f;
                for (float y = spring; y < ceiling - 0.5f - 0.001f; y += 0.2f)
                {
                    float h = y + 0.1f - spring;
                    float half = Mathf.Sqrt(Mathf.Max(0f, ArchRadius * ArchRadius - h * h));
                    float fill = ArchRadius - half;
                    if (fill > 0.01f)
                    {
                        b.Add(new Vector3(ox - ArchRadius + fill * 0.5f, y + 0.1f, wallZ), new Vector3(fill, 0.2f, 0.8f), Wall);
                        b.Add(new Vector3(ox + ArchRadius - fill * 0.5f, y + 0.1f, wallZ), new Vector3(fill, 0.2f, 0.8f), Wall);
                    }
                }
                b.Add(new Vector3(ox, ceiling - 0.25f, wallZ), new Vector3(6f, 0.5f, 0.8f), Wall);
                for (int k = 0; k <= 12; k++)
                {
                    float angle = Mathf.PI * k / 12f;
                    var at = new Vector3(ox + Mathf.Cos(angle) * (ArchRadius + 0.18f), spring + Mathf.Sin(angle) * (ArchRadius + 0.18f), back - 0.06f);
                    var size = k == 6 ? new Vector3(0.62f, 0.5f, 0.14f) : new Vector3(0.52f, 0.36f, 0.1f);
                    b.Add(at, size, Concrete, Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f), false, false);
                }
                b.Add(new Vector3(ox - ArchRadius - 0.18f, (floor + spring) * 0.5f, back - 0.06f), new Vector3(0.36f, spring - floor, 0.1f), Concrete);
                b.Add(new Vector3(ox + ArchRadius + 0.18f, (floor + spring) * 0.5f, back - 0.06f), new Vector3(0.36f, spring - floor, 0.1f), Concrete);
                // 横穴: 左右の壁と天井（アーチの形に段で）、濡れた床。突き当たり（z back+6）は真っ暗。
                float tunnelZ = wallZ + 0.4f + 2.6f;
                b.Add(new Vector3(ox - ArchRadius - 0.2f, (floor + ceiling) * 0.5f, tunnelZ), new Vector3(0.4f, height, 5.2f), Wall);
                b.Add(new Vector3(ox + ArchRadius + 0.2f, (floor + ceiling) * 0.5f, tunnelZ), new Vector3(0.4f, height, 5.2f), Wall);
                b.Add(new Vector3(ox, ceiling - 0.2f, tunnelZ), new Vector3(ArchRadius * 2f + 0.8f, 0.4f, 5.2f), Wall, 0f, true);
                b.Add(new Vector3(ox, floor - 0.1f, tunnelZ), new Vector3(ArchRadius * 2f, 0.2f, 5.2f), Slime);
                b.Add(new Vector3(ox, (floor + ceiling) * 0.5f, tunnelZ + 2.65f), new Vector3(ArchRadius * 2f + 0.8f, height, 0.1f), Dark);
                // 横穴の奥へ暗くなる幕（3 枚。奥ほど不透明に見えるよう、暗い板を縦に細く重ねる代わりに、横穴の中ほどに低い段差の暗がり）。
                b.Add(new Vector3(ox, floor + 0.02f, tunnelZ + 1.2f), new Vector3(ArchRadius * 2f, 0.04f, 2.4f), Dark);
                // 壁の下のぬめり（水の跡）。
                b.Add(new Vector3(x + 3f, floor + 0.6f, back - 0.02f), new Vector3(6f, 1.2f, 0.04f), Slime);
            }
            // 檻のついた壁の灯り（ナトリウム灯の橙。8m ごと）。
            for (float x = -Span; x <= Span; x += 8f)
            {
                if (Mathf.Repeat(x + 3f, 12f) > 6.5f)
                {
                    continue;
                }
                b.Add(new Vector3(x, floor + 4.6f, back - 0.08f), new Vector3(0.36f, 0.24f, 0.1f), Sodium);
                b.Add(new Vector3(x, floor + 4.6f, back - 0.12f), new Vector3(0.44f, 0.04f, 0.04f), Black);
                b.Add(new Vector3(x, floor + 4.72f, back - 0.12f), new Vector3(0.04f, 0.3f, 0.04f), Black);
            }
            // 奥の壁の後ろと下は地面（土）でふさぐ（横穴の向こう・床より下・通りより下の何もない所が見えないように）。
            b.Add(new Vector3(0f, (floor - 80f + 0.4f) * 0.5f - 0.2f, back + 9f), new Vector3((Span + 60f) * 2f, 80f + floor, 13f), Earth);
            b.Add(new Vector3(0f, (ceiling + floor) * 0.5f, back + 12f), new Vector3((Span + 60f) * 2f, height + 1f, 7f), Earth);
            // 水路の両側の通路を手前へ（z front〜−2。上の面は下水道の床と同じ高さ）。水路の側の縁石と手すり、通路の目地。
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = 14f;
                float outer = Span + 60f;
                float cx = side * (inner + outer) * 0.5f;
                b.Add(new Vector3(cx, (floor - 80f) * 0.5f, (front - 2.04f) * 0.5f), new Vector3(outer - inner, 80f + floor, -2.04f - front), Concrete);
                b.Add(new Vector3(side * (inner + 0.2f), floor + 0.08f, (front - 2.04f) * 0.5f), new Vector3(0.4f, 0.16f, -2.04f - front), Concrete);
                for (float z = front + 0.6f; z < -2.3f; z += 2.2f)
                {
                    b.Add(new Vector3(side * (inner + 0.25f), floor + 0.7f, z), new Vector3(0.08f, 1.1f, 0.08f), Steel);
                }
                b.Add(new Vector3(side * (inner + 0.25f), floor + 1.25f, (front - 2.04f) * 0.5f), new Vector3(0.07f, 0.07f, -2.04f - front), Rust);
                b.Add(new Vector3(side * (inner + 0.25f), floor + 0.75f, (front - 2.04f) * 0.5f), new Vector3(0.05f, 0.05f, -2.04f - front), Rust);
                for (float x = inner + 3f; x < outer; x += 3f)
                {
                    b.Add(new Vector3(side * x, floor + 0.003f, (front - 2.04f) * 0.5f), new Vector3(0.04f, 0.006f, -2.04f - front), Slime);
                }
                // 水路の側の壁（通路の縁から水路の底へ）。
                b.Add(new Vector3(side * (inner - 0.1f), (floor + AlleyStage.Bottom - 30f) * 0.5f, (front + back) * 0.5f), new Vector3(0.1f, floor - AlleyStage.Bottom + 30f, back - front), Wall);
            }
            // 水路の底より下（手前の通路と奥の壁の間）。
            b.Add(new Vector3(0f, AlleyStage.Bottom - 36f, (front + back) * 0.5f), new Vector3(28f, 12f, back - front), Earth);
            GameObject sewer = b.Place(decor, Stage, "AlleySewer", materials);
            sewer.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // 遠くの夜のビル群（路地の店の屋根の向こう）。
        private static void Skyline(StageDecor decor)
        {
            // 路地の店の屋根の向こうに、雑居ビルを肩を寄せ合うように何列も（2026-12-01 の要望: 背景の都市部の密度をもっと上げる）。
            // 手前ほど低く間を詰め、奥ほど高く、いちばん奥は高層ビル。その向こうに実在の西新宿（StageLook の PLATEAU）。
            string[] low = { "building-a", "building-b", "building-c", "building-d", "building-e", "building-f", "building-g", "building-h" };
            string[] tall = { "building-skyscraper-a", "building-skyscraper-b", "building-skyscraper-c", "building-skyscraper-d", "building-skyscraper-e" };
            var tint = new Color(0.4f, 0.41f, 0.52f);
            var glow = new Color(1.4f, 1.4f, 1.4f);
            (float Z, float Step, float Scale, float TallChance)[] rows =
            {
                (20f, 7f, 6.5f, 0f), (34f, 8f, 7.5f, 0.05f), (52f, 10f, 8.5f, 0.15f), (75f, 12f, 9.5f, 0.3f), (105f, 15f, 11f, 0.5f), (140f, 18f, 13f, 0.7f),
            };
            foreach (var row in rows)
            {
                for (float x = -Span - 40f; x < Span + 40f; x += row.Step * decor.Range(0.8f, 1.25f))
                {
                    bool high = decor.Random.NextDouble() < row.TallChance;
                    string[] pool = high ? tall : low;
                    string model = pool[decor.Random.Next(pool.Length)];
                    float scale = row.Scale * decor.Range(0.85f, 1.2f);
                    ThirdPartyProps.Place(decor, ThirdPartyProps.CityCommercial, model, new Vector3(x, -2f, row.Z + decor.Range(-3f, 3f)), scale,
                        180f + 90f * decor.Random.Next(4), tint, decor.Folder, ThirdPartyProps.CityCommercialNightEmission, glow, true);
                }
            }
        }

        // 細い雨（遊ぶ面の手前から奥まで。表示だけ）。
        private static void Rain(StageDecor decor)
        {
            var root = new GameObject("Rain").transform;
            root.SetParent(decor.Root, false);
            new ParticleFx
            {
                Name = "RainStreaks", Rate = 260f, LifetimeMin = 1.2f, LifetimeMax = 1.6f, SpeedMin = 24f, SpeedMax = 28f, SizeMin = 0.02f, SizeMax = 0.03f,
                ConeAngle = 4f, ConeRadius = 0.1f, BoxSize = new Vector3(110f, 0.1f, 22f), Stretch = 0.06f, Softness = 0.3f, MaxParticles = 600,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.75f, 0.8f, 0.95f), 0f), (new Color(0.7f, 0.75f, 0.9f), 1f) }, new[] { (0f, 0f), (0.35f, 0.1f), (0.35f, 0.85f), (0f, 1f) }),
            }.Build(root, new Vector3(0f, 34f, 6f), Quaternion.Euler(90f, 0f, 0f), decor.Folder);
        }
    }
}
