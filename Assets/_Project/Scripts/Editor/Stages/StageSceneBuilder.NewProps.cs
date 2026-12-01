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
            // からくり屋敷の隠し梯子は木（節のある木の段と、黒い鉄の留め具）。ほかは鉄（継ぎ目の錆）。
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
                    batch.Add(new Vector3(side, y, 0.25f), new Vector3(0.06f, 0.06f, 0.5f), 0, 0f, true);
                }
            }
            GameObject ladder = batch.Place(decor, StageIdOf(decor), "Ladder_" + zone.Name, new[] { steel, rust });
            ladder.transform.SetParent(parent, false);
            ladder.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            ladder.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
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
    }
}
