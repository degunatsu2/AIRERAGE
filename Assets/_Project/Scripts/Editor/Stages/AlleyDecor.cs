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

        public static void Decorate(StageDecor decor)
        {
            Materials m = new Materials(decor);
            ReplaceWithModels(decor, m);
            SnackSign(decor, m);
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
            for (float x = -37.5f; x < 37.5f;)
            {
                float width = Mathf.Min(decor.Range(4.6f, 7.4f), 37.5f - x);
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
            for (float x = -36f; x <= 36f; x += 18f)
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
            for (float x = -30f; x <= 30f; x += decor.Range(5f, 8f))
            {
                Vector3 from = poles[Mathf.Clamp(Mathf.RoundToInt((x + 36f) / 18f), 0, poles.Count - 1)];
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

        // 通り: 濡れた路面の水たまり、マンホールの枠と外した蓋、路面の白線、側溝の蓋。
        private static void Street(StageDecor decor, Materials m)
        {
            float top = AlleyStage.Street;
            for (float x = -36f; x < 37f; x += decor.Range(4f, 9f))
            {
                if (System.Array.Exists(AlleyStage.ManholeXs, h => Mathf.Abs(h - x) < 2.5f))
                {
                    continue;
                }
                decor.Box("Puddle", new Vector3(x, top + 0.006f, decor.Range(-1.2f, 1.2f)), new Vector3(decor.Range(1.2f, 3.2f), 0.004f, decor.Range(0.6f, 1.6f)), m.Puddle)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (float x in AlleyStage.ManholeXs)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    decor.Box("ManholeFrame", new Vector3(x + side * (AlleyStage.Hole * 0.5f + 0.08f), top + 0.02f, 0f), new Vector3(0.16f, 0.04f, 1.8f), m.Steel);
                }
                // 外して脇に立てかけた蓋（奥）。
                GameObject cover = decor.Cylinder("ManholeCover", new Vector3(x + 1.6f, top + 0.55f, 1.8f), new Vector3(1.1f, 0.04f, 1.1f), m.Steel);
                cover.transform.rotation = Quaternion.Euler(80f, 0f, 0f);
                // 黄色と黒の工事のバリケード（奥）。
                decor.Box("Barrier", new Vector3(x - 1.8f, top + 0.5f, 1.6f), new Vector3(1.2f, 0.18f, 0.06f), decor.Lit("BarrierYellow", new Color(0.95f, 0.75f, 0.1f)));
                decor.Box("BarrierLeg", new Vector3(x - 2.3f, top + 0.3f, 1.6f), new Vector3(0.06f, 0.6f, 0.06f), m.Black);
                decor.Box("BarrierLeg", new Vector3(x - 1.3f, top + 0.3f, 1.6f), new Vector3(0.06f, 0.6f, 0.06f), m.Black);
            }
            // 側溝の蓋（奥の店の前に沿って）。
            for (float x = -37f; x < 37f; x += 1.2f)
            {
                if (System.Array.Exists(AlleyStage.ManholeXs, h => Mathf.Abs(h - x) < 1.5f))
                {
                    continue;
                }
                decor.Box("Gutter", new Vector3(x, top + 0.01f, 2.6f), new Vector3(1.1f, 0.02f, 0.5f), m.Concrete);
            }
        }

        // 下水道: 奥の壁（アーチの開口）、開口の向こうの調圧水槽の柱の列、灯り、配管のフランジ、吐き口の鉄格子、水路の縁のぬめり。
        private static void Sewer(StageDecor decor, Materials m)
        {
            float floor = AlleyStage.Floor;
            float ceiling = AlleyStage.StreetUnder;
            float height = ceiling - floor;
            var materials = new[] { m.SewerWall, m.Slime, m.Concrete, m.Steel, m.Rust, m.Sodium, m.Black };
            var b = new TerrainSculpt.BoxBatch(materials.Length);
            // 奥の壁（z 2.4〜3.2）: 12m ごとに幅 6m の半円のアーチの開口（首都圏外郭放水路のような地下の放水路）。
            // 開口の上の角は 0.2m の薄い段で円に沿って埋め、手前に石の迫石の輪と要石を付ける。
            const float ArchRadius = 3f;
            float spring = ceiling - 0.5f - ArchRadius;
            for (float x = -48f; x < 48f; x += 12f)
            {
                b.Add(new Vector3(x + 3f, (floor + ceiling) * 0.5f, 2.8f), new Vector3(6f, height, 0.8f), 0);
                float ox = x + 9f;
                for (float y = spring; y < ceiling - 0.5f - 0.001f; y += 0.2f)
                {
                    float h = y + 0.1f - spring;
                    float half = Mathf.Sqrt(Mathf.Max(0f, ArchRadius * ArchRadius - h * h));
                    float fill = ArchRadius - half;
                    if (fill > 0.01f)
                    {
                        b.Add(new Vector3(ox - ArchRadius + fill * 0.5f, y + 0.1f, 2.8f), new Vector3(fill, 0.2f, 0.8f), 0);
                        b.Add(new Vector3(ox + ArchRadius - fill * 0.5f, y + 0.1f, 2.8f), new Vector3(fill, 0.2f, 0.8f), 0);
                    }
                }
                b.Add(new Vector3(ox, ceiling - 0.25f, 2.8f), new Vector3(6f, 0.5f, 0.8f), 0);
                for (int k = 0; k <= 12; k++)
                {
                    float angle = Mathf.PI * k / 12f;
                    var at = new Vector3(ox + Mathf.Cos(angle) * (ArchRadius + 0.18f), spring + Mathf.Sin(angle) * (ArchRadius + 0.18f), 2.34f);
                    var size = k == 6 ? new Vector3(0.62f, 0.5f, 0.14f) : new Vector3(0.52f, 0.36f, 0.1f);
                    b.Add(at, size, 2, Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f), false, false);
                }
                // 開口の両脇の柱の帯（迫石の下へ続く）。
                b.Add(new Vector3(ox - ArchRadius - 0.18f, (floor + spring) * 0.5f, 2.34f), new Vector3(0.36f, spring - floor, 0.1f), 2);
                b.Add(new Vector3(ox + ArchRadius + 0.18f, (floor + spring) * 0.5f, 2.34f), new Vector3(0.36f, spring - floor, 0.1f), 2);
                // 壁の下のぬめり（水の跡）。
                b.Add(new Vector3(x + 3f, floor + 0.6f, 2.38f), new Vector3(6f, 1.2f, 0.04f), 1);
            }
            // 調圧水槽（奥の開口の向こう）: 床（水の膜）と、太い柱の列（幅 2m・奥行き 6m）。天井は通りの下。
            b.Add(new Vector3(0f, floor - 1.5f, 40f), new Vector3(140f, 1f, 74f), 2);
            for (int row = 0; row < 4; row++)
            {
                float z = 12f + row * 15f;
                for (float x = -54f + (row % 2) * 6f; x <= 54f; x += 12f)
                {
                    b.Add(new Vector3(x, (floor - 1f + ceiling + 1f) * 0.5f, z), new Vector3(2f, ceiling - floor + 2f, 6f), 2, 0f, true);
                    // 柱の上のナトリウム灯（橙）。
                    b.Add(new Vector3(x, ceiling - 1f, z - 3.05f), new Vector3(0.5f, 0.2f, 0.1f), 5);
                }
            }
            b.Add(new Vector3(0f, ceiling + 0.5f, 40f), new Vector3(140f, 1f, 74f), 2, 0f, true);
            // 通路の縁のぬめりと、檻のついた壁の灯り、配管のフランジ。
            foreach (float side in new[] { -1f, 1f })
            {
                b.Add(new Vector3(side * 14.05f, floor - 0.4f, 0f), new Vector3(0.12f, 0.8f, 4f), 1);
                for (float x = 18f; x < 46f; x += 4f)
                {
                    b.Add(new Vector3(side * x, ceiling - 0.7f, 0.5f), new Vector3(0.16f, 0.64f, 0.16f), 3);
                }
            }
            for (float x = -46f; x <= 46f; x += 8f)
            {
                b.Add(new Vector3(x, floor + 4.6f, 2.32f), new Vector3(0.36f, 0.24f, 0.1f), 5);
                b.Add(new Vector3(x, floor + 4.6f, 2.28f), new Vector3(0.44f, 0.04f, 0.04f), 6);
                b.Add(new Vector3(x, floor + 4.72f, 2.28f), new Vector3(0.04f, 0.3f, 0.04f), 6);
            }
            // 右の端の吐き口の鉄格子（放流の行き先）。
            for (float y = floor + 0.4f; y < ceiling; y += 0.5f)
            {
                b.Add(new Vector3(48.4f, y, -0.5f), new Vector3(0.12f, 0.1f, 3f), 4);
            }
            GameObject sewer = b.Place(decor, Stage, "AlleySewer", materials);
            sewer.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // 遠くの夜のビル群（路地の店の屋根の向こう）。
        private static void Skyline(StageDecor decor)
        {
            string[] models = { "building-a", "building-b", "building-c", "building-d", "building-e", "building-f", "building-g", "building-h", "building-skyscraper-a",
                "building-skyscraper-b", "building-skyscraper-c" };
            var tint = new Color(0.4f, 0.41f, 0.52f);
            var glow = new Color(1.4f, 1.4f, 1.4f);
            for (int row = 0; row < 2; row++)
            {
                float z = 50f + row * 45f;
                for (float x = -160f; x < 160f; x += decor.Range(14f, 24f))
                {
                    string model = models[decor.Random.Next(models.Length)];
                    float scale = decor.Range(7f, 11f) * (1f + row * 0.4f);
                    ThirdPartyProps.Place(decor, ThirdPartyProps.CityCommercial, model, new Vector3(x, -2f, z + decor.Range(-4f, 4f)), scale, 180f, tint, decor.Folder,
                        ThirdPartyProps.CityCommercialNightEmission, glow, true);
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
