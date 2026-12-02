using System.Collections.Generic;
using System.IO;
using Airerage.Core.Simulation;
using Airerage.Runtime.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 2026-11-30 の要望で作った 4 つのステージ（路地裏と下水道・秋の森・水族館・からくり屋敷）のギミックの見た目: 梯子・どんでん返しの
    /// 板・クラゲ・ししおどし。当たりはない（判定は Core のギミック）。
    /// </summary>
    internal static partial class StageSceneBuilder
    {
        // 網を置くフォルダの名前（材質のフォルダ Materials/Stages/{Id} の Id）。
        private static string StageIdOf(StageDecor decor)
        {
            return Path.GetFileName(decor.Folder.TrimEnd('/'));
        }

        /// <summary>
        /// 梯子（StageZoneKind.Ladder。2026-11-30 の要望: マンホールに掛かった梯子）。範囲の高さいっぱいに、2 本の縦の手すりと 30cm ごとの
        /// 足掛け（鉄の丸棒）。上の端は穴の縁から 1m ほど上へ伸びる手掛かり（マンホールの梯子の上の「つかまり棒」）。遊ぶ面の少し奥に置き、
        /// 上り下りする人がその手前に重なる。
        /// </summary>
        private static GameObject CreateLadder(Transform parent, ZoneSpec zone, StageDecor decor)
        {
            Vector2 size = zone.Size;
            float half = Mathf.Min(0.42f, size.x * 0.5f - 0.05f);
            // 素材は元の鉄（からくり屋敷の隠し梯子は木）のまま、縁をぼかした淡い白い光で覆う（2026-12-01 の 2 回目の要望: 前回の白く光る
            // 素材をやめた。梯子が背景に溶けず、使える物に見えるように）。継ぎ目と留め具は、からくり屋敷は黒い鉄、ほかは錆。
            bool wooden = StageIdOf(decor) == "Yashiki";
            Material steel = wooden ? decor.Lit("LadderWood", new Color(0.46f, 0.32f, 0.2f)) : decor.Lit("LadderSteel", new Color(0.55f, 0.56f, 0.58f));
            steel.SetFloat("_Metallic", wooden ? 0f : 0.75f);
            steel.SetFloat("_Smoothness", wooden ? 0.25f : 0.5f);
            Material rust = wooden ? decor.Lit("LadderIron", new Color(0.12f, 0.11f, 0.1f)) : decor.Lit("LadderRust", new Color(0.42f, 0.26f, 0.16f));
            var batch = new TerrainSculpt.BoxBatch(2);
            foreach (float side in new[] { -half, half })
            {
                batch.Add(new Vector3(side, 0f, 0f), new Vector3(0.08f, size.y, 0.08f), 0, 0f, true);
                // 手すりの継ぎ目の錆。
                for (float y = -size.y * 0.5f + 1.5f; y < size.y * 0.5f; y += 3f)
                {
                    batch.Add(new Vector3(side, y, 0f), new Vector3(0.1f, 0.12f, 0.1f), 1, 0f, true);
                }
            }
            for (float y = -size.y * 0.5f + 0.3f; y < size.y * 0.5f - 0.15f; y += 0.3f)
            {
                batch.Add(new Vector3(0f, y, 0f), new Vector3(half * 2f, 0.045f, 0.045f), 0, 0f, true);
            }
            // 壁へ留める金具（1.5m ごと）。
            for (float y = -size.y * 0.5f + 0.75f; y < size.y * 0.5f; y += 1.5f)
            {
                foreach (float side in new[] { -half, half })
                {
                    batch.Add(new Vector3(side, y, 0.25f), new Vector3(0.06f, 0.06f, 0.5f), 1, 0f, true);
                }
            }
            GameObject ladder = batch.Place(decor, StageIdOf(decor), "Ladder_" + zone.Name, new[] { steel, rust });
            ladder.transform.SetParent(parent, false);
            ladder.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            ladder.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 淡い白い光: 手すりと足掛けに沿った、縁のぼけた光の帯（Airerage/GlowLine。幅の真ん中ほど明るく縁へ消える）と、梯子の全体を
            // 包むさらに淡い光。梯子の少し手前に重ねる（光なので影は落とさない）。材質は前回の白く光る素材の名前を使い回す。ぼかしは控えめに
            // （帯を細くして、ぼける幅を狭める。2026-12-02 の要望）。
            var strips = new List<(Vector3, Vector3, float, Color)>();
            float bottom = -size.y * 0.5f;
            float top = size.y * 0.5f;
            strips.Add((new Vector3(0f, bottom, 0f), new Vector3(0f, top, 0f), half * 2f + 0.6f, new Color(1f, 1f, 1f, 0.045f)));
            foreach (float side in new[] { -half, half })
            {
                strips.Add((new Vector3(side, bottom, 0f), new Vector3(side, top, 0f), 0.24f, new Color(1f, 1f, 1f, 0.1f)));
            }
            for (float y = bottom + 0.3f; y < top - 0.15f; y += 0.3f)
            {
                strips.Add((new Vector3(-half - 0.04f, y, 0f), new Vector3(half + 0.03f, y, 0f), 0.12f, new Color(1f, 1f, 1f, 0.075f)));
            }
            Material haloMaterial = SandboxWireSceneBuilder.LoadOrCreateShaderMaterial("LadderGlowGlow", "Airerage/GlowLine", m =>
            {
                m.SetFloat("_Intensity", 0.8f);
                m.SetFloat("_Core", 0.25f);
            }, decor.Folder);
            Mesh haloMesh = ProceduralMesh.GlowStrips(StageIdOf(decor), "LadderHalo_" + zone.Name, strips);
            GameObject halo = ProceduralMesh.Place("LadderHalo", ladder.transform, haloMesh, new Vector3(0f, 0f, -0.12f), Quaternion.identity, Vector3.one,
                haloMaterial);
            MeshRenderer haloRenderer = halo.GetComponent<MeshRenderer>();
            haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
            haloRenderer.receiveShadows = false;
            return ladder;
        }

        /// <summary>
        /// どんでん返し（ワープゲート + ZoneLook.Revolving。からくり屋敷）: 壁にはめた漆喰の板と、回る軸の上下の金具、板の縁の木の枠。
        /// 伊賀流忍者博物館の忍者屋敷にある「どんでん返し」（壁の板を押すと軸で回り、隣の部屋へ抜ける。docs/16 6.10 の出典）が手本。
        /// </summary>
        private static GameObject CreateRevolvingPanel(Transform parent, ZoneSpec zone, StageDecor decor)
        {
            Vector2 size = zone.Size;
            Material plaster = decor.Lit("RevolvingPlaster", new Color(0.86f, 0.82f, 0.72f));
            Material wood = decor.Lit("RevolvingWood", new Color(0.36f, 0.22f, 0.13f));
            Material iron = decor.Lit("RevolvingIron", new Color(0.18f, 0.18f, 0.2f));
            var panel = new GameObject("RevolvingPanel").transform;
            panel.SetParent(parent, false);
            panel.localPosition = new Vector3(0f, 0f, 0.4f);
            decor.Box("Plaster", panel, Vector3.zero, new Vector3(size.x * 0.9f, size.y * 0.96f, 0.12f), plaster);
            decor.Box("FrameTop", panel, new Vector3(0f, size.y * 0.48f, -0.04f), new Vector3(size.x, 0.12f, 0.16f), wood);
            decor.Box("FrameBottom", panel, new Vector3(0f, -size.y * 0.48f, -0.04f), new Vector3(size.x, 0.12f, 0.16f), wood);
            foreach (float side in new[] { -1f, 1f })
            {
                decor.Box("FrameSide", panel, new Vector3(side * size.x * 0.47f, 0f, -0.04f), new Vector3(0.1f, size.y, 0.16f), wood);
            }
            // 回る軸（板の真ん中の縦の線）の上下の金具。
            decor.Box("PivotTop", panel, new Vector3(0f, size.y * 0.5f, 0f), new Vector3(0.18f, 0.2f, 0.18f), iron);
            decor.Box("PivotBottom", panel, new Vector3(0f, -size.y * 0.5f, 0f), new Vector3(0.18f, 0.2f, 0.18f), iron);
            return panel.gameObject;
        }

        /// <summary>
        /// クラゲ（跳ね返す物 + ZoneLook.Jellyfish。水族館）: 半透明の傘（回転体）と、4 つ葉の生殖腺の光、縁から下がる細い触手と口腕。
        /// 傘はゆっくり脈打つ（JellyfishView）。浮き沈みは Core のギミックの往復。
        /// </summary>
        private static GameObject CreateJellyfish(Transform parent, ZoneSpec zone, Color color, StageDecor decor)
        {
            float radius = Mathf.Min(zone.Size.x, zone.Size.y) * 0.5f;
            var root = new GameObject("Jellyfish").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(0f, radius * 0.2f, 0.2f);
            Material bellMaterial = decor.Transparent("JellyBell", new Color(color.r, color.g, color.b, 0.38f));
            Material glow = decor.Unlit("JellyGlow", Color.Lerp(color, Color.white, 0.35f) * 1.6f);
            Material tentacleMaterial = decor.Transparent("JellyTentacle", new Color(color.r, color.g, color.b, 0.45f));
            // 傘: 上が丸く、縁が少し反る回転体。
            var profile = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
            {
                float a = i / 12f * Mathf.PI * 0.5f;
                profile.Add(new Vector2(Mathf.Sin(a) * 1f, Mathf.Cos(a) * 0.62f));
            }
            profile.Add(new Vector2(1.04f, -0.06f));
            profile.Add(new Vector2(0.9f, -0.03f));
            profile.Reverse();
            Mesh bellMesh = ProceduralMesh.Lathe("Gimmicks", "JellyfishBell", profile.ToArray(), 28);
            var bell = new GameObject("Bell").transform;
            bell.SetParent(root, false);
            bell.localScale = Vector3.one * radius;
            ProceduralMesh.Place("Mesh", bell, bellMesh, Vector3.zero, Quaternion.identity, Vector3.one, bellMaterial)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 4 つ葉の生殖腺（ミズクラゲの目印）。
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                decor.Sphere("Gonad", bell, new Vector3(Mathf.Cos(a) * 0.32f, 0.22f, Mathf.Sin(a) * 0.32f), new Vector3(0.3f, 0.12f, 0.3f), glow)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // 触手（縁から細く長く）と、真ん中の口腕（短く太い 4 本）。
            var tentacles = new List<Transform>();
            Mesh strand = ProceduralMesh.Tube("Gimmicks", "JellyfishStrand", new[] { Vector3.zero, new Vector3(0f, -0.5f, 0.05f), new Vector3(0f, -1f, -0.05f) },
                new[] { 0.03f, 0.02f, 0.008f }, 5);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                var t = new GameObject("Tentacle").transform;
                t.SetParent(root, false);
                t.localPosition = new Vector3(Mathf.Cos(a) * radius * 0.92f, -radius * 0.05f, Mathf.Sin(a) * radius * 0.92f);
                t.localScale = new Vector3(1f, radius * decor.Range(1.4f, 2.2f), 1f);
                ProceduralMesh.Place("Mesh", t, strand, Vector3.zero, Quaternion.identity, Vector3.one, tentacleMaterial)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                tentacles.Add(t);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var arm = new GameObject("OralArm").transform;
                arm.SetParent(root, false);
                arm.localPosition = new Vector3(Mathf.Cos(a) * 0.12f, -radius * 0.05f, Mathf.Sin(a) * 0.12f);
                arm.localScale = new Vector3(3.2f, radius * 1.1f, 3.2f);
                ProceduralMesh.Place("Mesh", arm, strand, Vector3.zero, Quaternion.identity, Vector3.one, bellMaterial)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                tentacles.Add(arm);
            }
            root.gameObject.AddComponent<JellyfishView>().Configure(bell, tentacles.ToArray(), decor.Range(0.55f, 0.8f));
            return root.gameObject;
        }

        /// <summary>
        /// 大きなししおどし（周期のある発射台 + ZoneLook.ShishiOdoshi。からくり屋敷の庭）: 2 本の支柱と軸、斜めに切った口の竹の筒（節つき）、
        /// 尻が打つ石、水を落とす筧（かけい）。発射台の範囲は竹の口の上。竹の傾きは ShishiOdoshiView、跳ね戻る瞬間の水しぶきは効いて
        /// いる間だけ出す物（この関数が返す物）。
        /// </summary>
        private static GameObject CreateShishiOdoshi(Transform parent, Transform root, ZoneSpec zone, StageDecor decor)
        {
            Vector2 size = zone.Size;
            float floor = -size.y * 0.5f;
            // 口が範囲の真ん中に来るように、軸は口から反対側へ。口は Direction の横の向きの逆側（打ち上げる向きが右上なら口は左）。
            float side = zone.Direction.x >= 0f ? -1f : 1f;
            Material bamboo = decor.Lit("ShishiBamboo", new Color(0.62f, 0.66f, 0.32f));
            bamboo.SetFloat("_Smoothness", 0.55f);
            Material node = decor.Lit("ShishiNode", new Color(0.5f, 0.52f, 0.25f));
            Material cut = decor.Lit("ShishiCut", new Color(0.86f, 0.8f, 0.56f));
            Material post = decor.Lit("ShishiPost", new Color(0.3f, 0.2f, 0.12f));
            Material stone = decor.Lit("ShishiStone", new Color(0.42f, 0.42f, 0.4f));
            Material water = decor.Transparent("ShishiWater", new Color(0.7f, 0.85f, 1f, 0.55f));
            const float Length = 5.2f;
            const float Radius = 0.42f;
            // 軸は、竹の口の先が範囲の真ん中に来る所（口は軸から Length * 0.68 先。ふだんは少し上を向く）。
            var pivotAt = new Vector3(-side * 3.3f, floor + 1.4f, 0.6f);
            // 支柱と軸。
            foreach (float z in new[] { -0.75f, 0.75f })
            {
                decor.Box("ShishiPost", root, pivotAt + new Vector3(0f, -0.6f, z + 0.6f - 0.6f), new Vector3(0.22f, 1.6f, 0.22f), post);
            }
            decor.Cylinder("ShishiAxle", root, pivotAt, new Vector3(0.1f, 0.85f, 0.1f), post).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // 竹（軸の周りに回る）。原点が軸。口は side の向きへ Length * 0.7、尻は逆へ Length * 0.3。
            var tube = new GameObject("ShishiTube").transform;
            tube.SetParent(root, false);
            tube.localPosition = pivotAt;
            var holder = new GameObject("Holder").transform;
            holder.SetParent(tube, false);
            holder.localScale = new Vector3(side, 1f, 1f);
            float mouth = Length * 0.68f;
            float butt = Length * 0.32f;
            GameObject body = decor.Cylinder("ShishiBody", holder, new Vector3((mouth - butt) * 0.5f, 0f, 0f), new Vector3(Radius * 2f, Length * 0.5f, Radius * 2f), bamboo);
            body.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (float x in new[] { -butt + 0.3f, 0.9f, mouth - 1.3f })
            {
                GameObject ring = decor.Cylinder("ShishiNode", holder, new Vector3(x, 0f, 0f), new Vector3(Radius * 2.12f, 0.06f, Radius * 2.12f), node);
                ring.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            // 斜めに切った口（明るい切り口の楕円）。
            GameObject lip = decor.Cylinder("ShishiCut", holder, new Vector3(mouth - 0.05f, 0.06f, 0f), new Vector3(Radius * 1.9f, 0.02f, Radius * 2.6f), cut);
            lip.transform.localRotation = Quaternion.Euler(0f, 0f, 90f - 35f);
            // 尻が打つ石。
            decor.Sphere("ShishiStone", root, pivotAt + new Vector3(side * (butt + 0.15f), -1.05f, 0f), new Vector3(1.2f, 0.7f, 1.1f), stone);
            // 筧（竹の樋）と、口へ落ちる細い水。
            var kakeiAt = pivotAt + new Vector3(side * (mouth - 0.2f), 2.6f, 0f);
            GameObject kakei = decor.Cylinder("ShishiKakei", root, kakeiAt + new Vector3(side * 1.2f, 0.2f, 0f), new Vector3(0.22f, 1.3f, 0.22f), bamboo);
            kakei.transform.localRotation = Quaternion.Euler(0f, 0f, side * 80f);
            decor.Box("ShishiKakeiPost", root, kakeiAt + new Vector3(side * 2.2f, -1.4f, 0.1f), new Vector3(0.18f, 3.2f, 0.18f), post);
            decor.Box("ShishiTrickle", root, kakeiAt + new Vector3(0f, -0.9f, 0f), new Vector3(0.05f, 1.6f, 0.05f), water)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // 傾いて水を吐く間の水の筋（ShishiOdoshiView が出す）。
            GameObject pour = decor.Box("ShishiPour", root, pivotAt + new Vector3(side * (mouth - 0.1f), -1f, 0f), new Vector3(0.16f, 1.8f, 0.16f), water);
            pour.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            pour.SetActive(false);
            root.gameObject.AddComponent<ShishiOdoshiView>().Configure(root.GetComponent<StageZoneView>(), tube, 16f, -30f, pour);

            // 効いている間だけ出す物: 跳ね戻ったときに口から散る水しぶき。
            var splash = new GameObject("ShishiSplash").transform;
            splash.SetParent(parent, false);
            Material spray = decor.Transparent("ShishiSpray", new Color(0.85f, 0.93f, 1f, 0.5f));
            for (int i = 0; i < 9; i++)
            {
                float a = (i / 8f - 0.5f) * 1.4f;
                decor.Sphere("Drop", splash, new Vector3(Mathf.Sin(a) * 1.1f, floor + 2.2f + Mathf.Cos(a) * 0.8f, 0.4f), Vector3.one * decor.Range(0.12f, 0.24f), spray)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            return splash.gameObject;
        }

        /// <summary>
        /// 下水道の放流（周期のある水 + ZoneLook.Flood。2026-12-01 の要望）: 満ちる濁流の見た目。水の手前の面（床から水面まで。水路の上は
        /// 水路の水面まで下へ）、水面（手前の通路の端から奥の壁の向こうまで）、流れの筋（手前の面と水面に重ねて右へ流す）、水面の泡と
        /// 白波・しぶき・霧の粒、流れていくごみ。水位と粒の出し入れは FloodSurgeView が時間割に合わせる。
        /// </summary>
        private static GameObject CreateFloodSurge(Transform parent, Transform root, ZoneSpec zone, StageDecor decor)
        {
            float top = zone.Center.y + zone.Size.y * 0.5f;
            float floor = zone.FloodFloorY;
            float width = zone.Size.x;
            float front = zone.FrontZ < zone.BackZ ? zone.FrontZ - 0.08f : -2.4f;
            float back = zone.FrontZ < zone.BackZ ? zone.BackZ + 3f : 2f;
            var rig = new GameObject("Flood").transform;
            rig.SetParent(parent, false);
            // 泥で濁った水（浅い所は黄土色がかった灰緑、深い所は暗い茶）。光の網と差し込む光は弱く、波を高く。
            Color shallow = new Color(0.42f, 0.4f, 0.3f);
            Color deep = new Color(0.1f, 0.09f, 0.06f);
            Material body = decor.Water($"Water{zone.Name}", shallow, deep, true, top, false);
            body.SetFloat("_DepthRange", 4f);
            body.SetFloat("_Opacity", 0.78f);
            body.SetFloat("_DeepOpacity", 0.95f);
            body.SetFloat("_Caustics", 0.15f);
            body.SetFloat("_Shafts", 0.05f);
            body.SetFloat("_WaveHeight", 0.32f);
            body.SetFloat("_FoamWidth", 0.3f);
            body.SetColor("_FoamColor", new Color(0.92f, 0.9f, 0.82f));
            // 放流の水は、ほかの水（水路の水面など）より後に描く（透明な物の並べ替えで、水路の水面が濁流の手前に透けて見えないように）。
            body.renderQueue = (int)RenderQueue.Transparent + 10;
            Material surfaceMaterial = decor.Water($"Water{zone.Name}Surface", shallow, deep, false, top, false);
            surfaceMaterial.SetFloat("_RippleScale", 0.8f);
            surfaceMaterial.SetFloat("_Glint", 0.3f);
            surfaceMaterial.SetColor("_SkyColor", new Color(0.3f, 0.28f, 0.22f));
            surfaceMaterial.SetColor("_HorizonColor", new Color(0.5f, 0.46f, 0.36f));
            surfaceMaterial.renderQueue = (int)RenderQueue.Transparent + 10;
            Vector3 center = root.position;
            // 手前の面: 床から水面まで（ローカルの y は範囲の真ん中から）。水路の上だけ、範囲の底まで。
            float bottomLocal = floor - 0.25f - center.y;
            float topLocal = top + 0.6f - center.y;
            GameObject frontFace = decor.Quad("FloodFront", rig, new Vector3(0f, (bottomLocal + topLocal) * 0.5f, front), new Vector2(width, topLocal - bottomLocal), body);
            if (zone.FloodDeepX.y > zone.FloodDeepX.x)
            {
                // 深い所（水路の上）は、水路の水の手前の面と同じく、範囲の底のさらに 30m 下まで（水路の水と放流の水の境目を見せない）。
                float deepBottom = zone.Center.y - zone.Size.y * 0.5f - 30f - center.y;
                GameObject channel = decor.Quad("FloodFrontDeep", frontFace.transform, Vector3.zero, Vector2.one, body);
                channel.transform.SetParent(rig, false);
                float deepWidth = zone.FloodDeepX.y - zone.FloodDeepX.x;
                channel.transform.localPosition = new Vector3((zone.FloodDeepX.x + zone.FloodDeepX.y) * 0.5f - center.x, (deepBottom + bottomLocal + 0.1f) * 0.5f, front - 0.01f);
                channel.transform.localScale = new Vector3(deepWidth, bottomLocal + 0.1f - deepBottom, 1f);
                channel.transform.SetParent(frontFace.transform, true);
            }
            GameObject surface = decor.Quad("FloodSurface", rig, new Vector3(0f, top - center.y, (front + back) * 0.5f), new Vector2(width, back - front), surfaceMaterial);
            surface.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // 流れの筋（右へ速く流れる白い泡の筋。板の上〈v〉が流れの向き。手前の面の前と、水面の上）。
            float flow = zone.FloodFlowSpeed > 0f ? zone.FloodFlowSpeed : 16f;
            Material streakMaterial = StreamMaterial($"FloodStreak{zone.Name}", new Color(0.5f, 0.47f, 0.36f, 0.22f), new Color(0.3f, 0.27f, 0.2f, 0.5f),
                new Color(0.95f, 0.93f, 0.86f, 0.85f), flow / width, new Vector2(7f, width / 5f), 0.55f, 0f, decor.Folder);
            GameObject frontStreak = decor.Quad("FloodStreakFront", rig, new Vector3(0f, floor - center.y + 0.5f, front - 0.06f), new Vector2(1f, width), streakMaterial);
            frontStreak.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            GameObject surfaceStreak = decor.Quad("FloodStreakSurface", surface.transform, Vector3.zero, Vector2.one, streakMaterial);
            surfaceStreak.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            surfaceStreak.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            surfaceStreak.transform.localScale = new Vector3(1f, 1f, 1f);
            // 水面の泡と白波（手前の縁に沿って右へ流れる）、跳ねるしぶき、ごう音とともに立つ霧。どれも水位の高さから出る（FloodSurgeView が
            // 動かす）ので、霧の大きさとしぶきの高さは、水面から天井までの空き（headroom）の中に収める（2026-12-02 の指摘: 霧が通りまで届いた）。
            float headroom = float.IsInfinity(zone.FloodCeilingY) ? 6f : Mathf.Max(0.6f, zone.FloodCeilingY - top);
            float mistSize = Mathf.Min(5.5f, headroom * 0.85f);
            float sprayGravity = 1.4f;
            float spraySpeed = Mathf.Min(6.5f, Mathf.Sqrt(2f * 9.81f * sprayGravity * headroom * 0.6f));
            // 乱れで持ち上がった粒も、天井の面（下向き）に触れたら消す（手前の地形のない所でも通りの高さへ出ない）。
            Transform ceiling = null;
            if (!float.IsInfinity(zone.FloodCeilingY))
            {
                ceiling = new GameObject("FloodCeiling").transform;
                ceiling.SetParent(rig, false);
                ceiling.position = new Vector3(center.x, zone.FloodCeilingY - 0.1f, 0f);
                ceiling.rotation = Quaternion.Euler(180f, 0f, 0f);
            }
            var foam = new List<ParticleSystem>();
            float visible = Mathf.Min(width, 150f);
            foam.Add(new ParticleFx
            {
                Name = "FloodFoam", Rate = 220f, LifetimeMin = 1.2f, LifetimeMax = 2.2f, SpeedMin = 0f, SpeedMax = 0.4f, SizeMin = 0.35f, SizeMax = 0.9f,
                GrowFrom = 0.6f, GrowTo = 1.4f, ConeAngle = 0f, BoxSize = new Vector3(visible, 0.2f, back - front), WorldVelocity = new Vector3(flow, 0f, 0f),
                VelocityJitter = 0.25f, EdgeNoise = 0.6f, Softness = 0.6f, Turbulence = 0.4f, MaxParticles = 700, CeilingPlane = ceiling,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.95f, 0.94f, 0.88f), 0f), (new Color(0.78f, 0.74f, 0.62f), 1f) }, new[] { (0f, 0f), (0.85f, 0.1f), (0.6f, 0.7f), (0f, 1f) }),
            }.Build(rig, new Vector3(0f, top - center.y, (front + back) * 0.5f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder));
            foam.Add(new ParticleFx
            {
                Name = "FloodSpray", Rate = 90f, LifetimeMin = 0.5f, LifetimeMax = 0.9f, SpeedMin = spraySpeed * 0.45f, SpeedMax = spraySpeed, SizeMin = 0.08f,
                SizeMax = 0.2f, Gravity = sprayGravity, ConeAngle = 35f, BoxSize = new Vector3(visible, 0.1f, 2f), WorldVelocity = new Vector3(flow * 0.8f, 0f, 0f), Stretch = 0.12f,
                Softness = 0.3f, MaxParticles = 300, CeilingPlane = ceiling,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.92f, 0.92f, 0.86f), 0f), (new Color(0.75f, 0.72f, 0.62f), 1f) }, new[] { (0.9f, 0f), (0.6f, 0.6f), (0f, 1f) }),
            }.Build(rig, new Vector3(0f, top - center.y, front + 1.2f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder));
            foam.Add(new ParticleFx
            {
                Name = "FloodMist", Rate = 14f * 5.5f / mistSize, LifetimeMin = 1.8f, LifetimeMax = 3f, SpeedMin = 0.05f, SpeedMax = 0.15f,
                SizeMin = mistSize * 0.6f, SizeMax = mistSize, GrowFrom = 0.8f, GrowTo = 1.1f, ConeAngle = 40f, BoxSize = new Vector3(visible, 0.3f, 3f),
                WorldVelocity = new Vector3(flow * 0.5f, 0f, 0f), EdgeNoise = 0.7f, Softness = 1f, Turbulence = 0.2f, MaxParticles = 160, CeilingPlane = ceiling,
                Colors = ParticleFx.Ramp(new[] { (new Color(0.8f, 0.82f, 0.8f), 0f), (new Color(0.6f, 0.62f, 0.62f), 1f) }, new[] { (0f, 0f), (0.18f, 0.3f), (0f, 1f) }),
            }.Build(rig, new Vector3(0f, top - center.y + 0.6f, front + 2f), Quaternion.Euler(-90f, 0f, 0f), decor.Folder));
            // 流れていくごみ（空き缶・ペットボトル・段ボール・板切れ・ポリ袋・発泡スチロール・カラーコーン。手前の面と遊ぶ面の間）。
            Material can = decor.Lit("FloodCan", new Color(0.75f, 0.15f, 0.12f));
            can.SetFloat("_Metallic", 0.7f);
            Material bottle = decor.Transparent("FloodBottle", new Color(0.75f, 0.9f, 0.95f, 0.55f));
            Material cardboard = decor.Lit("FloodCardboard", new Color(0.55f, 0.4f, 0.24f));
            Material plank = decor.Lit("FloodPlank", new Color(0.42f, 0.3f, 0.18f));
            Material bag = decor.Lit("FloodBag", new Color(0.86f, 0.86f, 0.82f));
            Material foamBlock = decor.Lit("FloodStyrofoam", new Color(0.92f, 0.92f, 0.9f));
            Material cone = decor.Lit("FloodCone", new Color(0.95f, 0.38f, 0.08f));
            var debris = new List<Transform>();
            var random = new System.Random(zone.Name.Length * 977);
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int i = 0; i < 14; i++)
            {
                var piece = new GameObject($"Debris{i + 1}").transform;
                piece.SetParent(rig, false);
                piece.position = new Vector3(Range(-80f, 80f), top, Range(front + 0.6f, Mathf.Min(-2.6f, back)));
                switch (i % 7)
                {
                    case 0:
                        decor.Cylinder("Can", piece, Vector3.zero, new Vector3(0.14f, 0.12f, 0.14f), can).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        break;
                    case 1:
                        decor.Cylinder("Bottle", piece, Vector3.zero, new Vector3(0.18f, 0.28f, 0.18f), bottle).transform.localRotation = Quaternion.Euler(0f, 30f, 90f);
                        break;
                    case 2:
                        decor.Box("Cardboard", piece, Vector3.zero, new Vector3(0.9f, 0.6f, 0.7f), cardboard).transform.localRotation = Quaternion.Euler(10f, 25f, 15f);
                        break;
                    case 3:
                        decor.Box("Plank", piece, Vector3.zero, new Vector3(2.2f, 0.12f, 0.3f), plank).transform.localRotation = Quaternion.Euler(0f, 15f, 8f);
                        break;
                    case 4:
                        decor.Sphere("Bag", piece, Vector3.zero, new Vector3(0.7f, 0.35f, 0.5f), bag);
                        break;
                    case 5:
                        decor.Box("Styrofoam", piece, Vector3.zero, new Vector3(0.8f, 0.25f, 0.5f), foamBlock).transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
                        break;
                    default:
                        decor.Cylinder("Cone", piece, Vector3.zero, new Vector3(0.36f, 0.35f, 0.36f), cone).transform.localRotation = Quaternion.Euler(0f, 0f, 75f);
                        break;
                }
                foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                debris.Add(piece);
            }
            var view = root.GetComponent<StageZoneView>();
            rig.gameObject.AddComponent<FloodSurgeView>().Configure(view, floor, top, flow, new Vector2(-80f, 80f), frontFace.GetComponent<Renderer>(),
                surface.transform, new[] { frontStreak.transform }, foam.ToArray(), debris.ToArray());
            // 作ったときは引いている（試合では時間割に合わせて満ちる）。
            rig.GetComponent<FloodSurgeView>().Show(0f, 0f);
            return rig.gameObject;
        }
    }
}
