using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// からくり屋敷（YashikiStage）の飾り。見た目だけ（当たりはない）。屋敷の断面: 畳（縁の黒い帯）と天井板、奥の障子（夕日を透かす
    /// 格子と和紙）と襖、柱と鴨居、床の間と掛け軸、押入れの隠し梯子の戸、縁側の板と雨戸の戸袋、瓦の屋根（奥へ上がる斜面に瓦の列と、棟の
    /// 鬼瓦）、軒の提灯。庭: 鯉の池の鯉（泳いで回る）、苔と白砂の砂紋、飛び石、石灯籠、紅葉（Kenney の Nature Kit の秋の木）、竹垣。
    /// 竹林: 奥まで何列も続く竹（節つき）。遠景: 夕焼けの山並みと、五重塔のシルエット。
    /// </summary>
    internal static class YashikiDecor
    {
        private const string Stage = "Yashiki";

        public static void Decorate(StageDecor decor)
        {
            Interior(decor);
            Roof(decor);
            Garden(decor);
            Bamboo(decor);
            Distance(decor);
        }

        private static void Interior(StageDecor decor)
        {
            Material tatami = decor.Lit("Tatami", new Color(0.72f, 0.7f, 0.46f));
            Material heri = decor.Lit("TatamiHeri", new Color(0.08f, 0.08f, 0.09f));
            Material post = decor.Lit("YashikiPost", new Color(0.32f, 0.2f, 0.12f));
            Material paper = decor.Unlit("ShojiPaper", new Color(1.05f, 0.82f, 0.58f));
            Material lattice = decor.Lit("ShojiLattice", new Color(0.36f, 0.24f, 0.14f));
            Material fusuma = decor.Lit("Fusuma", new Color(0.78f, 0.74f, 0.62f));
            Material fusumaArt = decor.Lit("FusumaArt", new Color(0.34f, 0.44f, 0.34f));
            Material plank = decor.Lit("EngawaPlank", new Color(0.48f, 0.34f, 0.22f));
            plank.SetFloat("_Smoothness", 0.5f);
            Material scroll = decor.Lit("Kakejiku", new Color(0.86f, 0.82f, 0.7f));
            Material ink = decor.Lit("KakejikuInk", new Color(0.12f, 0.12f, 0.14f));
            var b = new TerrainSculpt.BoxBatch(10);
            const int Tatami = 0, Heri = 1, Post = 2, Paper = 3, Lattice = 4, Fusuma = 5, FusumaArt = 6, Plank = 7, Scroll = 8, Ink = 9;
            // 畳（1 階・2 階・屋根裏の床の上。縁は黒い帯）。縁側（x -18〜-14）は板張り。
            (float MinX, float MaxX, float Top)[] floors =
            {
                (-14f, 30f, YashikiStage.Floor1), (-14f, -0.8f, YashikiStage.Floor2), (0.8f, 16f, YashikiStage.Floor2), (22f, 28f, YashikiStage.Floor2),
                (-10f, -0.8f, YashikiStage.Floor3), (0.8f, 22f, YashikiStage.Floor3),
            };
            foreach (var f in floors)
            {
                for (float x = f.MinX; x < f.MaxX - 0.2f; x += 1.8f)
                {
                    float w = Mathf.Min(1.8f, f.MaxX - x);
                    b.Add(new Vector3(x + w * 0.5f, f.Top + 0.006f, 0f), new Vector3(w - 0.04f, 0.012f, 3.9f), Tatami);
                    b.Add(new Vector3(x + w - 0.02f, f.Top + 0.008f, 0f), new Vector3(0.06f, 0.014f, 3.9f), Heri);
                }
            }
            for (float x = -18f; x < -14f; x += 0.25f)
            {
                b.Add(new Vector3(x + 0.125f, YashikiStage.Floor1 + 0.006f, 0f), new Vector3(0.23f, 0.012f, 3.9f), Plank);
            }
            // 奥の壁（z 2.4）: 障子（夕日を透かす和紙と格子）と襖、柱。1 階・2 階・屋根裏。
            (float Bottom, float Top)[] stories = { (YashikiStage.Floor1, YashikiStage.Floor2 - 0.4f), (YashikiStage.Floor2, YashikiStage.Floor3 - 0.4f),
                (YashikiStage.Floor3, YashikiStage.Roof) };
            for (int s = 0; s < stories.Length; s++)
            {
                (float bottom, float top) = stories[s];
                float minX = s == 2 ? -10f : -14f;
                float maxX = s == 2 ? 22f : 28f;
                int panel = 0;
                for (float x = minX; x < maxX; x += 1.8f)
                {
                    float cx = x + 0.9f;
                    bool shoji = s != 2 && (panel % 4 == 0 || panel % 4 == 1);
                    float h = top - bottom;
                    if (shoji)
                    {
                        b.Add(new Vector3(cx, bottom + h * 0.5f, 2.42f), new Vector3(1.76f, h - 0.1f, 0.04f), Paper);
                        for (float lx = cx - 0.8f; lx <= cx + 0.81f; lx += 0.4f)
                        {
                            b.Add(new Vector3(lx, bottom + h * 0.5f, 2.38f), new Vector3(0.04f, h - 0.1f, 0.03f), Lattice);
                        }
                        for (float ly = bottom + 0.4f; ly < top - 0.1f; ly += 0.55f)
                        {
                            b.Add(new Vector3(cx, ly, 2.38f), new Vector3(1.76f, 0.04f, 0.03f), Lattice);
                        }
                    }
                    else
                    {
                        b.Add(new Vector3(cx, bottom + h * 0.5f, 2.42f), new Vector3(1.76f, h - 0.1f, 0.04f), Fusuma);
                        if (s == 0 && panel % 4 == 2)
                        {
                            // 襖の絵（松と山の墨絵の代わりの、濃い緑の帯）。
                            b.Add(new Vector3(cx, bottom + h * 0.35f, 2.39f), new Vector3(1.5f, h * 0.25f, 0.02f), FusumaArt);
                        }
                    }
                    b.Add(new Vector3(x, bottom + h * 0.5f, 2.3f), new Vector3(0.18f, h, 0.18f), Post);
                    panel++;
                }
                // 鴨居（障子の上の横木）と長押。
                b.Add(new Vector3((minX + maxX) * 0.5f, top - 0.05f, 2.3f), new Vector3(maxX - minX, 0.14f, 0.2f), Post);
            }
            // 床の間の掛け軸（1 階の左の部屋）と、押入れの戸（隠し梯子の前。開いている）。
            b.Add(new Vector3(-6f, YashikiStage.Floor1 + 2.2f, 2.36f), new Vector3(0.7f, 2.2f, 0.02f), Scroll);
            b.Add(new Vector3(-6f, YashikiStage.Floor1 + 2.4f, 2.34f), new Vector3(0.1f, 1.4f, 0.01f), Ink);
            b.Add(new Vector3(-1.6f, YashikiStage.Floor1 + 1.9f, 2.0f), new Vector3(1.1f, 3.6f, 0.06f), Fusuma);
            GameObject inside = b.Place(decor, Stage, "YashikiInterior", new[] { tatami, heri, post, paper, lattice, fusuma, fusumaArt, plank, scroll, ink });
            inside.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 手前の柱（遊ぶ面の手前の端。床と天井の間。細く暗く、遊ぶ人を隠さないように少し手前）。
            foreach (float x in new[] { -14f, 8.5f, 29.8f })
            {
                decor.Box("FrontPost", new Vector3(x, (YashikiStage.Floor1 + YashikiStage.Floor2) * 0.5f - 0.2f, -2.15f), new Vector3(0.22f, YashikiStage.Floor2 - YashikiStage.Floor1 - 0.4f, 0.2f), post);
            }
            // 軒の提灯（赤い灯）。
            Material lantern = decor.Unlit("YashikiLantern", new Color(1.5f, 0.42f, 0.2f));
            Material black = decor.Lit("YashikiLanternCap", new Color(0.06f, 0.05f, 0.05f));
            foreach (Vector3 p in new[] { new Vector3(-17f, 4.6f, -1.2f), new Vector3(-12f, 11.8f, -1.6f), new Vector3(24f, 11.8f, -1.6f), new Vector3(30.5f, 11.6f, -1.2f) })
            {
                decor.Sphere("Chochin", p, new Vector3(0.5f, 0.7f, 0.5f), lantern).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                decor.Box("ChochinCap", p + new Vector3(0f, 0.4f, 0f), new Vector3(0.32f, 0.08f, 0.32f), black);
            }
        }

        // 瓦の屋根: 地形の屋根の段の奥へ上がる斜面（瓦の列）と、棟の鬼瓦、軒先の丸瓦。
        private static void Roof(StageDecor decor)
        {
            Material tile = decor.Lit("Kawara", new Color(0.24f, 0.26f, 0.3f));
            tile.SetFloat("_Smoothness", 0.55f);
            tile.SetFloat("_Metallic", 0.25f);
            Material ridge = decor.Lit("KawaraRidge", new Color(0.18f, 0.19f, 0.22f));
            var b = new TerrainSculpt.BoxBatch(2);
            (float MinX, float MaxX, float Eave)[] slopes = { (-20f, -10f, YashikiStage.Roof + 0.7f), (-10f, 22f, YashikiStage.Roof + 1.9f), (22f, 32f, YashikiStage.Roof + 0.7f) };
            foreach (var s in slopes)
            {
                // 斜面（奥へ 7m、高さ 3.5m 上がる）。手前は遊ぶ面の奥（z 2.05）から。
                var from = new Vector3(0f, s.Eave, 2.05f);
                var to = new Vector3(0f, s.Eave + 3.5f, 9f);
                for (float x = s.MinX; x < s.MaxX; x += 0.42f)
                {
                    b.Strut(new Vector3(x + 0.21f, from.y, from.z), new Vector3(x + 0.21f, to.y, to.z), 0.32f, 0.16f, 0);
                }
                b.Add(new Vector3((s.MinX + s.MaxX) * 0.5f, to.y + 0.2f, to.z), new Vector3(s.MaxX - s.MinX, 0.5f, 0.6f), 1, 0f, true);
            }
            // 棟の両端の鬼瓦。
            foreach (float x in new[] { -4f, 16f })
            {
                b.Add(new Vector3(x, YashikiStage.Roof + 3.4f, 0f), new Vector3(0.6f, 1.2f, 1f), 1, 0f, true);
            }
            GameObject roof = b.Place(decor, Stage, "YashikiRoof", new[] { tile, ridge });
            roof.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 軒先の丸瓦の列（地形の屋根の段の手前の縁）。
            Mesh round = ProceduralMesh.Lathe(Stage, "KawaraEnd", new[] { new Vector2(0.18f, -0.08f), new Vector2(0.18f, 0.08f) }, 10);
            foreach (var s in slopes)
            {
                for (float x = s.MinX + 0.2f; x < s.MaxX; x += 0.42f)
                {
                    ProceduralMesh.Place("TileEnd", decor.Root, round, new Vector3(x, s.Eave - 0.05f, -2.1f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, ridge)
                        .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        // 庭: 鯉、苔と白砂の砂紋、飛び石、石灯籠、紅葉と松の葉、竹垣。
        private static void Garden(StageDecor decor)
        {
            Material moss = decor.Lit("Moss", new Color(0.26f, 0.38f, 0.18f));
            Material gravel = decor.Lit("WhiteGravel", new Color(0.82f, 0.8f, 0.74f));
            Material rake = decor.Lit("GravelRake", new Color(0.66f, 0.64f, 0.58f));
            Material stone = decor.Lit("GardenStone", new Color(0.48f, 0.47f, 0.44f));
            Material pine = decor.Lit("PineNeedles", new Color(0.16f, 0.3f, 0.16f));
            Material fence = decor.Lit("BambooFence", new Color(0.62f, 0.56f, 0.32f));
            Material rope = decor.Lit("FenceRope", new Color(0.18f, 0.12f, 0.08f));
            Material[] koi = { decor.Lit("KoiRed", new Color(0.9f, 0.3f, 0.12f)), decor.Lit("KoiWhite", new Color(0.95f, 0.93f, 0.9f)),
                decor.Lit("KoiGold", new Color(0.95f, 0.72f, 0.2f)) };
            // 白砂と砂紋（庭の地面の上の奥寄り）、苔の島。
            decor.Box("Gravel", new Vector3(-40f, YashikiStage.Ground + 0.009f, 0.4f), new Vector3(19.6f, 0.012f, 3f), gravel);
            for (float z = -0.9f; z < 1.8f; z += 0.3f)
            {
                decor.Box("RakeLine", new Vector3(-40f, YashikiStage.Ground + 0.014f, z), new Vector3(19.4f, 0.006f, 0.04f), rake);
            }
            decor.Sphere("MossIsland", new Vector3(-44f, YashikiStage.Ground, 1.6f), new Vector3(3f, 0.6f, 1.6f), moss);
            decor.Sphere("MossIsland", new Vector3(-36.5f, YashikiStage.Ground, 1.7f), new Vector3(2.2f, 0.5f, 1.2f), moss);
            // 石灯籠（地形の小さな柱の見た目を外して、台座・竿・火袋・笠・宝珠の灯籠で見せる）。
            Transform box = GameObject.Find("Terrain").transform.Find("StoneLantern");
            Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            var lantern = new GameObject("StoneLanternModel").transform;
            lantern.SetParent(decor.Root, false);
            lantern.position = new Vector3(-30.9f, 0f, 0f);
            Material light = decor.Unlit("LanternLight", new Color(1.4f, 0.8f, 0.4f));
            decor.Box("Base", lantern, new Vector3(0f, 0.2f, 0f), new Vector3(1f, 0.4f, 1f), stone);
            decor.Cylinder("Pole", lantern, new Vector3(0f, 0.9f, 0f), new Vector3(0.4f, 0.5f, 0.4f), stone);
            decor.Box("Platform", lantern, new Vector3(0f, 1.5f, 0f), new Vector3(0.8f, 0.2f, 0.8f), stone);
            decor.Box("FireBox", lantern, new Vector3(0f, 1.85f, 0f), new Vector3(0.6f, 0.5f, 0.6f), stone);
            decor.Box("Fire", lantern, new Vector3(0f, 1.85f, -0.31f), new Vector3(0.26f, 0.26f, 0.02f), light);
            decor.Box("Kasa", lantern, new Vector3(0f, 2.25f, 0f), new Vector3(1.1f, 0.2f, 1.1f), stone);
            decor.Sphere("Hoju", lantern, new Vector3(0f, 2.5f, 0f), new Vector3(0.24f, 0.26f, 0.24f), stone);
            // 飛び石（庭の地面）。
            for (float x = -48f; x < -31f; x += 1.6f)
            {
                decor.Cylinder("SteppingStone", new Vector3(x, YashikiStage.Ground + 0.03f, decor.Range(-0.8f, 0.8f)), new Vector3(decor.Range(0.7f, 1f), 0.03f, decor.Range(0.6f, 0.9f)), stone);
            }
            // 鯉（池の水面の下を回る）。
            for (int i = 0; i < 3; i++)
            {
                var pivot = new GameObject("KoiOrbit").transform;
                pivot.SetParent(decor.Root, false);
                pivot.position = new Vector3(-24f + decor.Range(-2f, 2f), YashikiStage.Pond - 0.6f - i * 0.25f, 1.2f);
                var fish = new GameObject("Koi").transform;
                fish.SetParent(pivot, false);
                fish.localPosition = new Vector3(decor.Range(1.5f, 3.5f), 0f, 0f);
                decor.Sphere("Body", fish, Vector3.zero, new Vector3(0.22f, 0.16f, 0.7f), koi[i % koi.Length]);
                decor.Box("Tail", fish, new Vector3(0f, 0f, -0.42f), new Vector3(0.02f, 0.18f, 0.24f), koi[(i + 1) % koi.Length]);
                pivot.gameObject.AddComponent<Runtime.Presentation.BackdropMotion>().ConfigureSpin(new Vector3(0f, (i % 2 == 0 ? 1f : -1f) * decor.Range(18f, 30f), 0f));
            }
            // 松の幹と枝（ワイヤーが刺さる地形。箱の見た目を外して、赤みのある樹皮の丸い幹と横へ伸びる枝で見せる）。
            Material bark = decor.Lit("PineBark", new Color(0.36f, 0.22f, 0.15f));
            HideTerrain("PineTrunk");
            HideTerrain("PineBranch");
            decor.Cylinder("PineTrunkModel", new Vector3(-46.6f, (YashikiStage.Ground + 12f) * 0.5f, PlayfieldZ + 0.1f), new Vector3(0.8f, (12f - YashikiStage.Ground) * 0.5f, 0.8f), bark);
            decor.Cylinder("PineBranchModel", new Vector3(-45f, 9.2f, PlayfieldZ + 0.2f), new Vector3(0.4f, 3f, 0.4f), bark).transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            // 松の葉の塊（幹と枝の周りに、平たく整えた層）と、紅葉の木（Kenney の秋の木）。
            foreach (Vector3 p in new[] { new Vector3(-45f, 10f, 2.2f), new Vector3(-47.5f, 9.8f, 2.6f), new Vector3(-43f, 9.7f, 2.4f), new Vector3(-46.6f, 12.6f, 2.4f),
                new Vector3(-44.5f, 12.2f, 3f) })
            {
                decor.Sphere("PineLayer", p, new Vector3(3.4f, 1f, 2.4f), pine);
            }
            ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", "tree_oak_fall", new Vector3(-37f, 0f, 6f), 30f, 8f, new Color(1f, 0.6f, 0.5f), decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", "tree_detailed_fall", new Vector3(-26f, -0.8f, 7f), 200f, 7f, new Color(1f, 0.55f, 0.5f), decor.Folder);
            ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", "tree_default_fall", new Vector3(-49f, 0f, 8f), 90f, 8.5f, new Color(1f, 0.62f, 0.52f), decor.Folder);
            // 竹垣（庭の奥）。
            for (float x = -49.6f; x < -30.4f; x += 0.22f)
            {
                decor.Cylinder("FencePole", new Vector3(x, 0.9f, 3.4f), new Vector3(0.08f, 0.9f, 0.08f), fence);
            }
            foreach (float y in new[] { 0.5f, 1.3f })
            {
                decor.Box("FenceRail", new Vector3(-40f, y, 3.32f), new Vector3(19.2f, 0.08f, 0.08f), rope);
            }
        }

        // 竹林（右）: 奥まで何列も続く竹（節つき）。遊ぶ面の竹（地形）にも節を描く。
        private static void Bamboo(StageDecor decor)
        {
            Material stalk = decor.Lit("BambooStalk", new Color(0.46f, 0.6f, 0.28f));
            stalk.SetFloat("_Smoothness", 0.5f);
            Material node = decor.Lit("BambooNode", new Color(0.36f, 0.48f, 0.2f));
            Material leaf = decor.Lit("BambooLeaf", new Color(0.32f, 0.5f, 0.2f));
            var b = new TerrainSculpt.BoxBatch(3);
            for (int i = 0; i < 70; i++)
            {
                float x = decor.Range(30f, 58f);
                float z = decor.Range(2.5f, 30f);
                float h = decor.Range(16f, 30f);
                float r = decor.Range(0.12f, 0.22f);
                b.Add(new Vector3(x, h * 0.5f, z), new Vector3(r * 2f, h, r * 2f), 0, 0f, true);
                for (float y = 1.2f; y < h; y += decor.Range(1.3f, 1.8f))
                {
                    b.Add(new Vector3(x, y, z), new Vector3(r * 2.3f, 0.08f, r * 2.3f), 1);
                }
                for (int k = 0; k < 3; k++)
                {
                    b.Add(new Vector3(x + decor.Range(-1.2f, 1.2f), h - decor.Range(0.5f, 4f), z), new Vector3(decor.Range(1.2f, 2.2f), 0.1f, 0.4f), 2, decor.Range(0f, 180f));
                }
            }
            GameObject grove = b.Place(decor, Stage, "BambooGrove", new[] { stalk, node, leaf });
            grove.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 遊ぶ面の竹（ワイヤーが刺さる地形の細い柱）: 地形の箱の見た目を外して、節のある丸い稈と上の葉の房で見せる（2026-11-30: 奥行き 4m の
            // 箱のままでは茶色の板に見えた）。オレンジの縁は地形の正面（z −2）に出るので、稈はそのすぐ奥へ寄せる。
            var front = new TerrainSculpt.BoxBatch(3);
            foreach ((string name, float x, float h) in new[] { ("BambooA", 33.2f, 24f), ("BambooB", 38.2f, 30f), ("BambooC", 43.2f, 26f), ("BambooD", 47.2f, 22f) })
            {
                HideTerrain(name);
                decor.Cylinder(name + "Model", new Vector3(x, (YashikiStage.Ground + h) * 0.5f, PlayfieldZ), new Vector3(0.4f, (h - YashikiStage.Ground) * 0.5f, 0.4f), stalk)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (float y = 1.2f; y < h - 0.3f; y += 1.6f)
                {
                    front.Add(new Vector3(x, y, PlayfieldZ), new Vector3(0.46f, 0.1f, 0.46f), 1);
                }
                for (int k = 0; k < 6; k++)
                {
                    float y = h - decor.Range(0.2f, 4.5f);
                    float side = k % 2 == 0 ? -1f : 1f;
                    front.Add(new Vector3(x + side * decor.Range(0.6f, 1.3f), y, PlayfieldZ + decor.Range(0.2f, 1.2f)), new Vector3(decor.Range(1.2f, 2f), 0.08f, 0.3f), 2,
                        decor.Range(-25f, 25f));
                }
            }
            GameObject culms = front.Place(decor, Stage, "BambooPlayfield", new[] { stalk, node, leaf });
            culms.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ワイヤーが刺さる竹・松の模型の奥行き（地形の正面は z −2。オレンジの縁がそこに出る）。
        private const float PlayfieldZ = -1.7f;

        // 地形の箱の見た目を外す（当たりと、ワイヤーが刺さるオレンジの縁は残る）。
        private static void HideTerrain(string name)
        {
            Transform box = GameObject.Find("Terrain").transform.Find(name);
            Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(box.GetComponent<MeshFilter>());
        }

        // 遠景: 夕焼けの山並みと、五重塔のシルエット。
        private static void Distance(StageDecor decor)
        {
            Material mountain = TerrainSculpt.GroundMaterial(decor, "DuskMountain", new Color(0.34f, 0.26f, 0.3f), TerrainSculpt.Photos.Rock,
                new Color(0.46f, 0.32f, 0.3f), TerrainSculpt.Photos.Grass, 0.05f);
            TerrainSculpt.Place(decor, Stage, "FarMountains", new TerrainSculpt.Field(-360f, 360f, 90f, 280f, 5f, (x, z) =>
            {
                float rise = TerrainSculpt.Smooth(90f, 170f, z);
                return -8f + (Mathf.Pow(TerrainSculpt.Ridged(x * 0.009f, z * 0.009f, 41, 4), 1.3f) * 60f + TerrainSculpt.Fbm(x * 0.03f, z * 0.03f, 42, 3) * 6f) * rise;
            }), mountain);
            // 屋敷の奥の地面（苔と草。遠くの山のふもとまで。2026-11-30: 庭の奥に地面がなく、格子の床が見えていた）と、境内を囲む築地塀
            // （白い漆喰の壁に 5 本の筋と瓦の笠）、奥の木立（緑と紅葉）。
            Material lawn = TerrainSculpt.GroundMaterial(decor, "YashikiLawn", new Color(0.24f, 0.3f, 0.16f), TerrainSculpt.Photos.Grass,
                new Color(0.36f, 0.3f, 0.18f), TerrainSculpt.Photos.Soil, 0.15f);
            TerrainSculpt.Place(decor, Stage, "BackLawn", new TerrainSculpt.Field(-200f, 200f, 2.2f, 100f, 3f, (x, z) =>
                -0.06f - TerrainSculpt.Smooth(30f, 100f, z) * 1.5f + TerrainSculpt.Fbm(x * 0.05f, z * 0.05f, 43, 3) * 0.6f * TerrainSculpt.Smooth(8f, 24f, z)), lawn);
            Material plaster = decor.Lit("TsuijiPlaster", new Color(0.86f, 0.82f, 0.72f));
            Material line = decor.Lit("TsuijiLine", new Color(0.72f, 0.66f, 0.56f));
            Material capTile = decor.Lit("TsuijiTile", new Color(0.2f, 0.21f, 0.24f));
            var wall = new TerrainSculpt.BoxBatch(3);
            const float wallZ = 30f;
            wall.Add(new Vector3(0f, 1.1f, wallZ), new Vector3(240f, 2.6f, 0.9f), 0, 0f, true);
            for (int i = 0; i < 5; i++)
            {
                wall.Add(new Vector3(0f, 1.2f + i * 0.22f, wallZ - 0.46f), new Vector3(240f, 0.05f, 0.04f), 1);
            }
            wall.Add(new Vector3(0f, 2.5f, wallZ), new Vector3(240f, 0.22f, 1.5f), 2, 0f, true);
            wall.Add(new Vector3(0f, 2.68f, wallZ), new Vector3(240f, 0.16f, 0.5f), 2);
            GameObject tsuiji = wall.Place(decor, Stage, "TsuijiWall", new[] { plaster, line, capTile });
            tsuiji.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 木立は秋の木（夕日の赤い紅葉と、暗く沈んだ常緑の色の 2 通りに染める）。
            string[] trees = { "tree_oak_fall", "tree_default_fall", "tree_cone_fall", "tree_detailed_fall", "tree_fat_fall" };
            for (float x = -150f; x < 150f; x += decor.Range(7f, 12f))
            {
                float z = decor.Range(36f, 70f);
                string model = trees[decor.Random.Next(trees.Length)];
                Color tint = decor.Random.NextDouble() < 0.45 ? new Color(1f, 0.6f, 0.5f) : new Color(0.42f, 0.46f, 0.36f);
                ThirdPartyProps.PlaceMtl(decor, "Kenney/Nature", model, new Vector3(x, -1f - TerrainSculpt.Smooth(30f, 100f, z) * 1.5f, z), decor.Range(0f, 360f),
                    decor.Range(9f, 14f), tint, decor.Folder);
            }
            Material pagoda = decor.Lit("PagodaSilhouette", new Color(0.16f, 0.12f, 0.14f));
            var root = new GameObject("Pagoda").transform;
            root.SetParent(decor.Root, false);
            root.position = new Vector3(-70f, -2f, 80f);
            for (int i = 0; i < 5; i++)
            {
                float y = 3f + i * 5f;
                float w = 9f - i * 1.1f;
                decor.Box("Story", root, new Vector3(0f, y, 0f), new Vector3(w * 0.6f, 4f, w * 0.6f), pagoda);
                decor.Box("Eave", root, new Vector3(0f, y + 2.2f, 0f), new Vector3(w * 1.15f, 0.5f, w * 1.15f), pagoda);
            }
            decor.Cylinder("Sorin", root, new Vector3(0f, 31f, 0f), new Vector3(0.4f, 4f, 0.4f), pagoda);
        }
    }
}
