using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 宇宙ステーション（ORBITAL STATION）の足場の模型（2026-12-09。古いステージの足場と小物を秋の森とからくり屋敷の質感に上げる
    /// 第 4 弾。docs/16 6.24 に調べたことと出典）。地形の箱の見た目は外し（当たりとオレンジの縁は残る）、国際宇宙ステーション（ISS）の
    /// 実物の構造から作る:
    /// - 与圧モジュール（コア・左右のモジュール・ドッキングポート）: x の向きの円筒（当たりの高さと奥行きに収まる楕円の断面。いちばん上の
    ///   線が乗る面）。コアは Destiny のようなデブリ防護のアルミのパネル（目地と少し沈んだ継ぎ目）、左右のモジュールとドッキングポートは
    ///   Node のような白いベータクロスの断熱材（キルティングの膨らみとテープの継ぎ目）。両端は肩で絞った端の板に共通結合機構（CBM）の
    ///   輪・4 つのラッチ・16 本のボルト・閉じたハッチ。ドッキングポートの外の端は国際ドッキングアダプター（IDA）: 金色の断熱の帯の筒、
    ///   ソフトキャプチャーの輪、3 枚の案内の花びら。黄色の船外活動の手すり（支柱で浮かせた角の棒）、ロボットアームの把持部（PDGF）、
    ///   コアの丸い窓、航行灯（左は赤、右は緑、ドッキングポートの先は白）、ジャンプ台とマスドライバーの台座。
    /// - トラス: 当たりの高さ（0.6m）の箱の骨組み。上下の弦材、ワーレンの斜材（正面・奥・下の面）、上は縞鋼板の歩廊と黄色の縁。
    /// - 宇宙船（中が無重力の居住区）: 半径 4.5m の円筒の船体を遊ぶ面の正面（z −2）で切った断面の模型。床と天井の帯は船体の層
    ///   （外の断熱材・防護の板・すき間・与圧の殻・床下の構造・床の板）の切り口。中の奥の壁は ISS の標準ラック（約 1.05m 幅）の並び
    ///   （収納のロッカー・実験装置の画面・白い布の袋・電子機器の通気口）。両端は開いたエアロックの枠（上の梁・奥の柱・敷居・黄色と黒の
    ///   警告の縞・緑の灯）。船体の外は白い断熱材と黄色の手すり、奥の上に円い扇形の太陽電池（UltraFlex）。
    /// - 背景（遊ぶ面の奥 z 4.6）: コアとモジュール・ドッキングポート・トラス・宇宙船を結ぶ三角の格子の梁と、コアからトラスへの柱。
    /// 模型は遊ぶ面の当たり（x・y）の外に出さない（奥行きの z は自由。刺さる足場の正面は z −2.0 で縁に合わせ、上の面は当たりの上の面の
    /// 少し下）。遊ぶ面の奥（z が 2.4 より奥）は背景として当たりの外へ出てよい。
    /// </summary>
    internal static class SpaceStationDecor
    {
        private const string Stage = "OrbitalStation";

        /// <summary>
        /// モジュールの楕円の断面の奥行きの半径（当たりの奥行き 4m の半分より少し小さく）。断熱材のキルティングの胴は、膨らみ（Puff）が
        /// 当たりの外に出ないように少し小さく。
        /// </summary>
        private const float DepthRadius = 1.99f;
        private const float Puff = 0.022f;

        /// <summary>端の肩（端の板へ絞る所）の長さと、端の板の大きさ（胴の何倍か）。</summary>
        private const float Shoulder = 0.3f;
        private const float EndScale = 0.86f;

        /// <summary>背景の格子の梁の奥行き。</summary>
        private const float Behind = 4.6f;

        /// <summary>宇宙船の船体（半径・中心の高さ）と、正面の切り口（z −2）の上下の高さ。</summary>
        private const float HullRadius = 4.47f;
        private const float HullWall = 0.22f;
        private const float HullY = 27.5f;

        /// <summary>宇宙船の中の奥の壁（ラックの表）の奥行き。無重力の手すりの支柱（z 1.68 まで）より奥。</summary>
        private const float RackFront = 1.72f;

        // 部分（材質）の番号。どの網も同じ並びの材質を持つ（使わない部分は空）。
        private const int Blanket = 0;
        private const int Tape = 1;
        private const int Shield = 2;
        private const int Seam = 3;
        private const int Ring = 4;
        private const int Gold = 5;
        private const int Truss = 6;
        private const int Walkway = 7;
        private const int Handrail = 8;
        private const int Dark = 9;
        private const int Glass = 10;
        private const int Cut = 11;
        private const int Rack = 12;
        private const int RackFrame = 13;
        private const int RackBlue = 14;
        private const int Deck = 15;
        private const int Ceiling = 16;
        private const int Cloth = 17;
        private const int Solar = 18;
        private const int Lamp = 19;
        private const int RedLight = 20;
        private const int GreenLight = 21;
        private const int Screen = 22;
        private const int PartCount = 23;

        private enum End
        {
            /// <summary>共通結合機構（CBM）の輪と閉じたハッチ。</summary>
            Berth,

            /// <summary>国際ドッキングアダプター（IDA）。</summary>
            Dock,
        }

        private sealed class Module
        {
            public readonly string Name;
            public readonly float MinX;
            public readonly float MaxX;
            public readonly float MinY;
            public readonly float MaxY;
            public readonly bool Quilt;
            public readonly End West;
            public readonly End East;

            public Module(string name, float minX, float maxX, float minY, float maxY, bool quilt, End west, End east)
            {
                Name = name;
                MinX = minX;
                MaxX = maxX;
                MinY = minY;
                MaxY = maxY;
                Quilt = quilt;
                West = west;
                East = east;
            }

            public float Cy => (MinY + MaxY) * 0.5f;
            public float Ry => (MaxY - MinY) * 0.5f - (Quilt ? Puff + 0.008f : 0.01f);
            public float Rz => Quilt ? DepthRadius - Puff : DepthRadius;
            public float Mean => (Ry + Rz) * 0.5f;
            public float DiskWest => MinX + (West == End.Dock ? 0.8f : 0.15f);
            public float DiskEast => MaxX - (East == End.Dock ? 0.8f : 0.15f);
            public float BodyWest => DiskWest + Shoulder;
            public float BodyEast => DiskEast - Shoulder;

            /// <summary>断面の角度 phi（0 が下、π/2 が正面、π が上）の表の点（scale は胴に対する大きさ、offset は外への出）。</summary>
            public Vector3 Point(float x, float phi, float scale, float offset)
            {
                return new Vector3(x, Cy - (Ry * scale + offset) * Mathf.Cos(phi), -(Rz * scale + offset) * Mathf.Sin(phi));
            }

            public Vector3 Normal(float phi)
            {
                return new Vector3(0f, -Mathf.Cos(phi) / Ry, -Mathf.Sin(phi) / Rz).normalized;
            }

            public Vector3 Tangent(float phi)
            {
                return new Vector3(0f, Ry * Mathf.Sin(phi), -Rz * Mathf.Cos(phi)).normalized;
            }

            /// <summary>端の肩で絞る大きさ（端の板で EndScale、胴で 1。胴へなめらかにつなぐ）。</summary>
            public float Scale(float x)
            {
                float t = Mathf.Clamp01(Mathf.Min(x - DiskWest, DiskEast - x) / Shoulder);
                return EndScale + (1f - EndScale) * Mathf.Sin(t * Mathf.PI * 0.5f);
            }

            /// <summary>断熱材の膨らみを肩で消す割合。</summary>
            public float Fade(float x)
            {
                return Mathf.SmoothStep(0f, 1f, Mathf.Min(x - DiskWest, DiskEast - x) / Shoulder);
            }
        }

        // 地形のモジュール（SpaceStationStage.Terrain）。
        private static readonly Module[] Modules =
        {
            new Module("CoreModule", -8f, 8f, -4f, 0f, false, End.Berth, End.Berth),
            new Module("ModuleWest", -30f, -18f, 2f, 5f, true, End.Berth, End.Berth),
            new Module("ModuleEast", 18f, 30f, 2f, 5f, true, End.Berth, End.Berth),
            new Module("DockWest", -44f, -36f, 10f, 13f, true, End.Dock, End.Berth),
            new Module("DockEast", 36f, 44f, 10f, 13f, true, End.Berth, End.Dock),
        };

        // ジャンプ台とマスドライバーの台座（x の範囲と、乗る面の高さ）。台の見た目は StageSceneBuilder が作る。
        private static readonly (float MinX, float MaxX, float Top)[] Pads =
        {
            (-25f, -23f, 5f), (23f, 25f, 5f), (-41f, -39f, 13f), (39f, 41f, 13f), (-1f, 1f, 0f), (-8f, -6.4f, 0f), (6.4f, 8f, 0f),
        };

        /// <summary>
        /// 目地のくり返し（原点 Origin から Panel ごとに太い継ぎ目、その間を Sub に分けた細かいマス、マスごとに Per 個の点）。
        /// x（m）にも断面の角度（rad）にも使う。
        /// </summary>
        private readonly struct Pattern
        {
            public readonly float Origin;
            public readonly float Panel;
            public readonly int Sub;
            public readonly int Per;
            public readonly float Seam;

            public Pattern(float origin, float panel, int sub, int per, float seam)
            {
                Origin = origin;
                Panel = panel;
                Sub = sub;
                Per = per;
                Seam = seam;
            }

            public float SubLength => Panel / Sub;

            /// <summary>いちばん近い継ぎ目までの距離。</summary>
            public float Edge(float p)
            {
                float r = Mod(p - Origin, Panel);
                return Mathf.Min(r, Panel - r);
            }

            /// <summary>細かいマスの中の位置（0〜1）。</summary>
            public float SubFraction(float p)
            {
                return Mod(p - Origin, SubLength) / SubLength;
            }

            /// <summary>a〜b の間の点（継ぎ目の両側と真ん中、マスの中の点）を足す。</summary>
            public void Samples(float a, float b, List<float> into)
            {
                into.Add(a);
                into.Add(b);
                int k0 = Mathf.FloorToInt((a - Origin) / Panel) - 1;
                int k1 = Mathf.CeilToInt((b - Origin) / Panel) + 1;
                for (int k = k0; k <= k1; k++)
                {
                    float edge = Origin + k * Panel;
                    Add(edge - Seam, a, b, into);
                    Add(edge, a, b, into);
                    Add(edge + Seam, a, b, into);
                    for (int s = 0; s < Sub; s++)
                    {
                        for (int m = 0; m < Per; m++)
                        {
                            float p = edge + (s + m / (float)Per) * SubLength;
                            if (Mathf.Min(p - edge, edge + Panel - p) < Seam * 1.5f)
                            {
                                continue;
                            }
                            Add(p, a, b, into);
                        }
                    }
                }
            }

            private static void Add(float p, float a, float b, List<float> into)
            {
                if (p > a && p < b)
                {
                    into.Add(p);
                }
            }
        }

        public static void Dress(StageDecor decor)
        {
            HideTerrain(decor);
            var root = new GameObject("StationModels").transform;
            root.SetParent(decor.Root, false);
            Material[] parts = Parts(decor);

            var shells = new ForestMeshes(PartCount);
            var fittings = new TerrainSculpt.BoxBatch(PartCount);
            foreach (Module m in Modules)
            {
                ModuleShell(shells, m);
                ModuleEnd(shells, fittings, m, -1f, m.West);
                ModuleEnd(shells, fittings, m, 1f, m.East);
                Handrails(fittings, m, new[] { 128f, 54f });
                NavLights(fittings, m);
            }
            Pdgf(fittings, Modules[0], -3.4f, 90f);
            Pdgf(fittings, Modules[1], -20.6f, 90f);
            Pdgf(fittings, Modules[2], 20.6f, 90f);
            CoreWindow(shells, fittings, Modules[0], 3.6f, 70f);
            foreach (var pad in Pads)
            {
                // 台座（台の下の、船体に沈んだ鞍の形の台）。
                fittings.Add(new Vector3((pad.MinX + pad.MaxX) * 0.5f, pad.Top - 0.23f, 0f), new Vector3(pad.MaxX - pad.MinX, 0.44f, 1.9f), Ring);
            }

            var truss = new TerrainSculpt.BoxBatch(PartCount);
            MainTruss(truss);
            Connectors(truss);

            var hulls = new ForestMeshes(PartCount);
            var cabins = new TerrainSculpt.BoxBatch(PartCount);
            var random = new System.Random(4207);
            foreach (float side in new[] { -1f, 1f })
            {
                Ship(hulls, cabins, side, random);
            }

            Place(fittings, decor, root, "StationFittings", parts);
            Place(truss, decor, root, "StationTruss", parts);
            Place(cabins, decor, root, "StationCabins", parts);
            shells.Place(Stage, "StationShells", root, parts);
            hulls.Place(Stage, "StationHulls", root, parts);
        }

        // 地形の箱の見た目をすべて外す（当たりとオレンジの縁は残る）。模型の印として、名前 + "Model" の空の物体を置く（StageDressing は
        // ブロックを作らない。秋の森・火口・雪原と海・ビル街と同じ決まり）。
        private static void HideTerrain(StageDecor decor)
        {
            GameObject terrain = GameObject.Find("Terrain");
            if (terrain == null)
            {
                throw new InvalidOperationException("宇宙ステーションの地形（Terrain）が見つからない");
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

        // ---- 与圧モジュール ----

        // 胴（肩を含む）の表。コアはデブリ防護のアルミのパネル、ほかは白い断熱材のキルティング。
        private static void ModuleShell(ForestMeshes mesh, Module m)
        {
            float r = m.Mean;
            float length = m.BodyEast - m.BodyWest;
            Pattern px = m.Quilt ? new Pattern(m.BodyWest, Fit(length, 1.5f), 4, 3, 0.03f) : new Pattern(m.BodyWest, Fit(length, 1.6f), 1, 4, 0.025f);
            Pattern pp = m.Quilt
                ? new Pattern(Rad(22.5f), Rad(45f), 4, 3, 0.03f / r)
                : new Pattern(Rad(11.25f), Rad(22.5f), 1, 4, 0.025f / r);
            var xs = new List<float>();
            for (int i = 0; i <= 5; i++)
            {
                xs.Add(m.DiskWest + Shoulder * i / 5f);
                xs.Add(m.DiskEast - Shoulder * i / 5f);
            }
            px.Samples(m.BodyWest, m.BodyEast, xs);
            var ps = new List<float>();
            pp.Samples(0f, Mathf.PI * 2f, ps);
            float amplitude = m.Quilt ? Puff : 0f;
            Shell(mesh, Clean(xs), Clean(ps), (x, phi) =>
            {
                bool body = x >= m.BodyWest - 1e-4f && x <= m.BodyEast + 1e-4f;
                float edgeX = body ? px.Edge(x) : 1f;
                float edgeP = pp.Edge(phi);
                float offset;
                if (m.Quilt)
                {
                    offset = amplitude * Mathf.Sin(Mathf.PI * px.SubFraction(x)) * Mathf.Sin(Mathf.PI * pp.SubFraction(phi)) * m.Fade(x);
                }
                else
                {
                    // パネルの継ぎ目は少し沈める（目地の陰）。
                    offset = edgeX < px.Seam * 0.2f || edgeP < pp.Seam * 0.2f ? -0.014f : 0f;
                }
                return m.Point(x, phi, m.Scale(x), offset);
            }, (x, phi) =>
            {
                bool body = x >= m.BodyWest && x <= m.BodyEast;
                bool seam = (body && px.Edge(x) < px.Seam) || pp.Edge(phi) < pp.Seam;
                if (m.Quilt)
                {
                    return seam ? Tape : Blanket;
                }
                return seam ? Seam : Shield;
            });
        }

        // 端（dir −1 は西、+1 は東）: 端の板と、CBM（輪・ラッチ・ボルト・ハッチ）か IDA（筒・輪・花びら）。
        private static void ModuleEnd(ForestMeshes mesh, TerrainSculpt.BoxBatch fittings, Module m, float dir, End kind)
        {
            float disk = dir < 0f ? m.DiskWest : m.DiskEast;
            var center = new Vector3(disk, m.Cy, 0f);
            var loop = new List<Vector3>();
            for (int i = 0; i < 48; i++)
            {
                loop.Add(m.Point(disk, i * Mathf.PI * 2f / 48f, EndScale, 0f));
            }
            mesh.Face(Ring, loop, Vector3.right * dir);
            if (kind == End.Berth)
            {
                // 共通結合機構: 輪（端の板から少し出す）、4 つの捕捉ラッチ、16 本の動力ボルト、閉じたハッチと取っ手。
                float rc = 0.5f * Mathf.Min(m.Ry, m.Rz);
                mesh.Tube(Ring, Circle(center + Vector3.right * (dir * 0.065f), rc, 40), new[] { 0.055f }, 10, false);
                var hatch = new List<Vector3>();
                for (int i = 0; i < 32; i++)
                {
                    float a = i * Mathf.PI * 2f / 32f;
                    hatch.Add(center + new Vector3(dir * 0.02f, (rc - 0.1f) * Mathf.Cos(a), (rc - 0.1f) * Mathf.Sin(a)));
                }
                mesh.Face(Shield, hatch, Vector3.right * dir);
                fittings.Add(center + new Vector3(dir * 0.04f, 0f, -(rc - 0.32f)), new Vector3(0.04f, 0.1f, 0.34f), Dark);
                for (int i = 0; i < 4; i++)
                {
                    float a = Rad(45f + i * 90f);
                    fittings.Add(center + new Vector3(dir * 0.06f, (rc + 0.13f) * Mathf.Cos(a), (rc + 0.13f) * Mathf.Sin(a)), new Vector3(0.12f, 0.16f, 0.16f), Dark);
                }
                for (int i = 0; i < 16; i++)
                {
                    float a = Rad(11.25f + i * 22.5f);
                    fittings.Add(center + new Vector3(dir * 0.115f, rc * Mathf.Cos(a), rc * Mathf.Sin(a)), new Vector3(0.04f, 0.05f, 0.05f), Dark);
                }
                return;
            }
            // 国際ドッキングアダプター: 金色の断熱の帯を巻いた筒、ソフトキャプチャーの輪（緩衝の脚 6 本）、3 枚の案内の花びら。
            const float adapter = 0.9f;
            mesh.Tube(Ring, new[] { center, center + Vector3.right * (dir * 0.35f) }, new[] { adapter }, 32, true);
            mesh.Tube(Gold, new[] { center + Vector3.right * (dir * 0.08f), center + Vector3.right * (dir * 0.24f) }, new[] { adapter + 0.012f }, 32, false);
            Vector3 ringCenter = center + Vector3.right * (dir * 0.55f);
            const float ring = 0.78f;
            mesh.Tube(Ring, Circle(ringCenter, ring, 40), new[] { 0.05f }, 10, false);
            for (int i = 0; i < 6; i++)
            {
                float a = Rad(i * 60f);
                float b = Rad(i * 60f + 18f);
                fittings.Strut(center + new Vector3(dir * 0.35f, 0.7f * Mathf.Cos(a), 0.7f * Mathf.Sin(a)),
                    ringCenter + new Vector3(0f, ring * Mathf.Cos(b), ring * Mathf.Sin(b)), 0.05f, 0.05f, Ring);
            }
            foreach (float petal in new[] { 90f, 210f, 330f })
            {
                float a = Rad(petal);
                var tri = new List<Vector3>
                {
                    ringCenter + new Vector3(0f, ring * Mathf.Cos(a - 0.42f), ring * Mathf.Sin(a - 0.42f)),
                    ringCenter + new Vector3(0f, ring * Mathf.Cos(a + 0.42f), ring * Mathf.Sin(a + 0.42f)),
                    ringCenter + new Vector3(dir * 0.23f, 0.5f * Mathf.Cos(a), 0.5f * Mathf.Sin(a)),
                };
                Vector3 outward = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                mesh.Face(Ring, tri, outward);
                mesh.Face(Ring, tri, -outward);
            }
            // ドッキングポートの先の白い航行灯（ストロボ）。
            fittings.Add(center + new Vector3(dir * 0.2f, adapter + 0.05f, 0f), new Vector3(0.12f, 0.1f, 0.12f), Lamp);
        }

        // 船外活動の黄色の手すり（角の棒を支柱で表から浮かせる。区切りごとに間を空ける）。
        private static void Handrails(TerrainSculpt.BoxBatch batch, Module m, float[] angles)
        {
            float a = m.BodyWest + 0.2f;
            float b = m.BodyEast - 0.2f;
            int count = Mathf.Max(1, Mathf.RoundToInt((b - a) / 2.2f));
            float pitch = (b - a) / count;
            foreach (float degrees in angles)
            {
                float phi = Rad(degrees);
                Vector3 n = m.Normal(phi);
                Quaternion rotation = Quaternion.LookRotation(-n, m.Tangent(phi));
                for (int i = 0; i < count; i++)
                {
                    float x0 = a + i * pitch + 0.18f;
                    float x1 = a + (i + 1) * pitch - 0.18f;
                    Vector3 p = m.Point((x0 + x1) * 0.5f, phi, 1f, 0f);
                    batch.Add(p + n * 0.1f, new Vector3(x1 - x0, 0.045f, 0.055f), Handrail, rotation, true, true);
                    foreach (float x in new[] { x0 + 0.1f, (x0 + x1) * 0.5f, x1 - 0.1f })
                    {
                        batch.Add(m.Point(x, phi, 1f, 0f) + n * 0.045f, new Vector3(0.035f, 0.035f, 0.09f), Handrail, rotation, true, true);
                    }
                }
            }
        }

        // 航行灯（西の端は赤、東の端は緑。上の正面寄り）。
        private static void NavLights(TerrainSculpt.BoxBatch batch, Module m)
        {
            float phi = Rad(150f);
            Vector3 n = m.Normal(phi);
            Quaternion rotation = Quaternion.LookRotation(-n, m.Tangent(phi));
            batch.Add(m.Point(m.BodyWest + 0.25f, phi, 1f, 0f) + n * 0.03f, new Vector3(0.12f, 0.1f, 0.08f), RedLight, rotation, true, true);
            batch.Add(m.Point(m.BodyEast - 0.25f, phi, 1f, 0f) + n * 0.03f, new Vector3(0.12f, 0.1f, 0.08f), GreenLight, rotation, true, true);
        }

        // ロボットアームの把持部（PDGF）: 四角い台、真ん中のつかむ棒と的、3 つの位置合わせのカム。
        private static void Pdgf(TerrainSculpt.BoxBatch batch, Module m, float x, float degrees)
        {
            float phi = Rad(degrees);
            Vector3 n = m.Normal(phi);
            Vector3 t = m.Tangent(phi);
            Quaternion rotation = Quaternion.LookRotation(-n, t);
            Vector3 p = m.Point(x, phi, 1f, 0f);
            batch.Add(p + n * 0.03f, new Vector3(0.72f, 0.72f, 0.07f), Ring, rotation, true, true);
            batch.Add(p + n * 0.2f, new Vector3(0.11f, 0.11f, 0.3f), Shield, rotation, true, true);
            batch.Add(p + n * 0.36f, new Vector3(0.26f, 0.26f, 0.03f), Dark, rotation, true, true);
            for (int i = 0; i < 3; i++)
            {
                float a = Rad(90f + i * 120f);
                Vector3 offset = (Vector3.right * Mathf.Cos(a) + t * Mathf.Sin(a)) * 0.26f;
                batch.Add(p + offset + n * 0.1f, new Vector3(0.12f, 0.12f, 0.13f), Shield, rotation, true, true);
            }
        }

        // コアの丸い窓（科学観測の窓。枠の輪と、暗いガラス）。
        private static void CoreWindow(ForestMeshes mesh, TerrainSculpt.BoxBatch batch, Module m, float x, float degrees)
        {
            float phi = Rad(degrees);
            Vector3 n = m.Normal(phi);
            Vector3 t = m.Tangent(phi);
            Vector3 p = m.Point(x, phi, 1f, 0f) + n * 0.03f;
            var ring = new List<Vector3>();
            var glass = new List<Vector3>();
            for (int i = 0; i <= 32; i++)
            {
                float a = i * Mathf.PI * 2f / 32f;
                Vector3 d = Vector3.right * Mathf.Cos(a) + t * Mathf.Sin(a);
                ring.Add(p + d * 0.34f);
                if (i < 32)
                {
                    glass.Add(p + d * 0.32f);
                }
            }
            mesh.Tube(Ring, ring, new[] { 0.05f }, 8, false);
            mesh.Face(Glass, glass, n);
            // 窓の覆いの蝶番（上の小さな箱）。
            batch.Add(p + t * 0.42f, new Vector3(0.3f, 0.06f, 0.05f), Ring, Quaternion.LookRotation(-n, t), true, true);
        }

        // ---- トラス ----

        // 当たりの高さ（y 22〜22.6）の箱の骨組み: 上下の弦材、ワーレンの斜材（正面・奥・下の面）、端の板、縞鋼板の歩廊と黄色の縁、
        // 中のケーブルの受け。
        private static void MainTruss(TerrainSculpt.BoxBatch batch)
        {
            const float x0 = -14f;
            const float x1 = 14f;
            const float bottom = 22.05f;
            const float top = 22.47f;
            const float face = 1.95f;
            foreach (float z in new[] { -face, face })
            {
                batch.Add(new Vector3(0f, bottom, z), new Vector3(x1 - x0 - 0.04f, 0.09f, 0.09f), Truss);
                batch.Add(new Vector3(0f, top, z), new Vector3(x1 - x0 - 0.04f, 0.09f, 0.09f), Truss);
                for (int i = 0; i < 46; i++)
                {
                    float xa = x0 + 0.1f + i * 0.6f;
                    float xb = xa + 0.6f;
                    bool up = i % 2 == 0;
                    batch.Strut(new Vector3(xa, up ? bottom : top, z), new Vector3(xb, up ? top : bottom, z), 0.055f, 0.055f, Truss);
                }
                for (float x = x0 + 0.1f; x <= x1 - 0.09f; x += 2.4f)
                {
                    batch.Add(new Vector3(x, (bottom + top) * 0.5f, z), new Vector3(0.08f, top - bottom, 0.08f), Truss);
                }
            }
            for (int i = 0; i < 23; i++)
            {
                float xa = x0 + 0.1f + i * 1.2f;
                batch.Strut(new Vector3(xa, bottom, i % 2 == 0 ? -face : face), new Vector3(xa + 1.2f, bottom, i % 2 == 0 ? face : -face), 0.05f, 0.05f, Truss);
            }
            foreach (float x in new[] { x0 + 0.05f, x1 - 0.05f })
            {
                batch.Add(new Vector3(x, (bottom + top) * 0.5f, 0f), new Vector3(0.08f, top - bottom + 0.05f, face * 2f + 0.06f), Ring);
            }
            // 歩廊（上の面は当たりの上の面の少し下）と、正面の黄色の縁。
            batch.Add(new Vector3(0f, 22.54f, 0.04f), new Vector3(x1 - x0 - 0.06f, 0.08f, 3.84f), Walkway);
            batch.Add(new Vector3(0f, 22.54f, -1.94f), new Vector3(x1 - x0 - 0.06f, 0.08f, 0.12f), Handrail);
            // 中のケーブルの受けと束。
            batch.Add(new Vector3(0f, 22.22f, -0.4f), new Vector3(x1 - x0 - 0.4f, 0.06f, 0.4f), Dark);
            batch.Add(new Vector3(0f, 22.27f, 0.45f), new Vector3(x1 - x0 - 0.4f, 0.08f, 0.22f), RackBlue);
        }

        // 遊ぶ面の奥（z 4.6）の三角の格子の梁（コア〜モジュール〜ドッキングポート、トラス〜宇宙船、コア〜トラスの柱）と、
        // 足場の奥から梁への短い腕。
        private static void Connectors(TerrainSculpt.BoxBatch batch)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Lattice(batch, new Vector3(6.5f * s, -2f, Behind), new Vector3(19.5f * s, 3.5f, Behind), 0.9f);
                Lattice(batch, new Vector3(28.5f * s, 3.5f, Behind), new Vector3(37.5f * s, 11.5f, Behind), 0.8f);
                Lattice(batch, new Vector3(13f * s, 22.3f, Behind), new Vector3(23.5f * s, 24.8f, 3.3f), 0.8f);
                Arm(batch, new Vector3(6.5f * s, -2f, 1.6f));
                Arm(batch, new Vector3(19.5f * s, 3.5f, 1.6f));
                Arm(batch, new Vector3(28.5f * s, 3.5f, 1.6f));
                Arm(batch, new Vector3(37.5f * s, 11.5f, 1.6f));
                Arm(batch, new Vector3(13f * s, 22.3f, 1.9f));
            }
            Lattice(batch, new Vector3(0f, -2f, Behind), new Vector3(0f, 22.3f, Behind), 1.1f);
            Arm(batch, new Vector3(0f, -2f, 1.6f));
            Arm(batch, new Vector3(0f, 22.3f, 1.9f));
        }

        private static void Arm(TerrainSculpt.BoxBatch batch, Vector3 from)
        {
            batch.Add(new Vector3(from.x, from.y, (from.z + Behind) * 0.5f), new Vector3(0.3f, 0.3f, Behind - from.z), Truss);
        }

        // 三角の格子の梁（3 本の弦材と、ジグザグの斜材）。
        private static void Lattice(TerrainSculpt.BoxBatch batch, Vector3 a, Vector3 b, float width)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            Vector3 dir = along / length;
            Vector3 side = Vector3.Cross(dir, Vector3.forward);
            if (side.sqrMagnitude < 1e-4f)
            {
                side = Vector3.right;
            }
            side.Normalize();
            Vector3 deep = Vector3.Cross(side, dir).normalized;
            Vector3[] chords =
            {
                side * (width * 0.5f) - deep * (width * 0.29f),
                -side * (width * 0.5f) - deep * (width * 0.29f),
                deep * (width * 0.58f),
            };
            foreach (Vector3 c in chords)
            {
                batch.Strut(a + c, b + c, 0.08f, 0.08f, Truss);
            }
            int steps = Mathf.Max(2, Mathf.RoundToInt(length / width));
            for (int i = 0; i < steps; i++)
            {
                Vector3 p0 = a + along * (i / (float)steps);
                Vector3 p1 = a + along * ((i + 1) / (float)steps);
                for (int c = 0; c < 3; c++)
                {
                    batch.Strut(p0 + chords[c], p1 + chords[(c + 1) % 3], 0.045f, 0.045f, Truss);
                }
            }
        }

        // ---- 宇宙船 ----

        // 宇宙船（side −1 は西、+1 は東）: 正面を切った船体、床と天井の切り口、奥のラックの壁、両端のエアロックの枠、外の手すりと
        // 太陽電池。
        private static void Ship(ForestMeshes mesh, TerrainSculpt.BoxBatch batch, float side, System.Random random)
        {
            float xa = side < 0f ? -36f : 22f;
            float xb = side < 0f ? -22f : 36f;
            float cx = (xa + xb) * 0.5f;
            float cut = Mathf.Asin(2f / HullRadius);
            float from = Mathf.PI - cut;
            float to = Mathf.PI * 2f + cut;
            Vector3 Hull(float x, float phi, float offset)
            {
                return new Vector3(x, HullY - (HullRadius + offset) * Mathf.Cos(phi), -(HullRadius + offset) * Mathf.Sin(phi));
            }

            // 船体（白い断熱材のキルティング）。
            // 胴は両端の輪（0.12m）の内側。膨らみは当たりの外に出ない（半径 4.47 + 0.028）。
            Pattern px = new Pattern(xa + 0.12f, Fit(xb - xa - 0.24f, 1.75f), 4, 3, 0.03f);
            Pattern pp = new Pattern(Mathf.PI, Rad(22.5f), 4, 3, 0.03f / HullRadius);
            var xs = new List<float>();
            px.Samples(xa + 0.12f, xb - 0.12f, xs);
            var ps = new List<float>();
            pp.Samples(from, to, ps);
            Shell(mesh, Clean(xs), Clean(ps),
                (x, phi) => Hull(x, phi, 0.028f * Mathf.Sin(Mathf.PI * px.SubFraction(x)) * Mathf.Sin(Mathf.PI * pp.SubFraction(phi))),
                (x, phi) => px.Edge(x) < px.Seam || pp.Edge(phi) < pp.Seam ? Tape : Blanket);
            // 両端の輪と端の壁（開いた所は遊ぶ面より奥だけを塞ぐ）。
            foreach (float x in new[] { xa, xb })
            {
                float inward = x == xa ? 1f : -1f;
                var arc = new List<Vector3>();
                for (int i = 0; i <= 48; i++)
                {
                    arc.Add(Hull(x + inward * 0.06f, Mathf.Lerp(from, to, i / 48f), -0.03f));
                }
                mesh.Tube(Ring, arc, new[] { 0.06f }, 8, true);
                EndWall(mesh, x, -inward);
                Portal(mesh, batch, x, -inward);
            }

            // 床の切り口（下から: 外の断熱材・防護の板・すき間・与圧の殻・床下の構造・床の板）と床の板。
            float hullCut = HullY - Mathf.Sqrt(HullRadius * HullRadius - 4f);
            float innerCut = HullY - Mathf.Sqrt((HullRadius - HullWall) * (HullRadius - HullWall) - 4f);
            Layers(batch, xa, xb, new[] { hullCut, hullCut + 0.05f, hullCut + 0.1f, hullCut + 0.15f, innerCut, 23.92f },
                new[] { Blanket, Shield, Dark, Ring, Cut });
            batch.Add(new Vector3(cx, 23.95f, (RackFront - 2f) * 0.5f), new Vector3(xb - xa, 0.06f, RackFront + 2f), Deck);
            batch.Add(new Vector3(cx, (innerCut + 23.92f) * 0.5f, (RackFront - 1.86f) * 0.5f), new Vector3(xb - xa, 23.92f - innerCut, RackFront + 1.86f), Cut);
            Joists(batch, xa, xb, innerCut, 23.92f);
            // 天井の切り口（上から: 外の断熱材・防護の板・すき間・与圧の殻・天井の上の構造）と天井の板（目地のすき間から暗い裏が見える）。
            float roofCut = HullY + Mathf.Sqrt(HullRadius * HullRadius - 4f);
            float roofInner = HullY + Mathf.Sqrt((HullRadius - HullWall) * (HullRadius - HullWall) - 4f);
            Layers(batch, xa, xb, new[] { 31.06f, roofInner, roofInner + 0.07f, roofInner + 0.12f, roofInner + 0.17f, roofCut },
                new[] { Cut, Ring, Dark, Shield, Blanket });
            batch.Add(new Vector3(cx, (31.06f + roofInner) * 0.5f, (RackFront - 1.86f) * 0.5f), new Vector3(xb - xa, roofInner - 31.06f, RackFront + 1.86f), Cut);
            Joists(batch, xa, xb, 31.06f, roofInner);
            batch.Add(new Vector3(cx, 31.075f, (RackFront - 1.98f) * 0.5f), new Vector3(xb - xa, 0.03f, RackFront + 1.98f), Dark, 0f, true);
            for (float x = xa; x < xb - 0.01f; x += 1.4f)
            {
                float w = Mathf.Min(1.4f, xb - x) - 0.04f;
                batch.Add(new Vector3(x + 0.02f + w * 0.5f, 31.03f, (RackFront - 1.98f) * 0.5f), new Vector3(w, 0.06f, RackFront + 1.98f), Ceiling, 0f, true);
            }

            RackWall(batch, xa, xb, random);
            HullFittings(mesh, batch, xa, xb, cx, Hull);
        }

        // 切り口の層（下から上へ heights の間を parts の材質で。正面 z −2 から奥へ 0.14m）。
        private static void Layers(TerrainSculpt.BoxBatch batch, float xa, float xb, float[] heights, int[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                float y0 = heights[i];
                float y1 = heights[i + 1];
                batch.Add(new Vector3((xa + xb) * 0.5f, (y0 + y1) * 0.5f, -1.93f), new Vector3(xb - xa, y1 - y0, 0.14f), parts[i]);
            }
        }

        // 切り口の床下・天井の上の構造の梁の端（0.7m ごと）。
        private static void Joists(TerrainSculpt.BoxBatch batch, float xa, float xb, float y0, float y1)
        {
            for (float x = xa + 0.35f; x < xb - 0.2f; x += 0.7f)
            {
                batch.Add(new Vector3(x, (y0 + y1) * 0.5f, -1.985f), new Vector3(0.05f, y1 - y0, 0.04f), Truss);
            }
        }

        // 船体の端の壁（outward の向きの面と、内の面）。遊ぶ面の中の開いた所（y 24〜29 の z 2.4 より手前）は塞がない。
        private static void EndWall(ForestMeshes mesh, float x, float outward)
        {
            float r = HullRadius;
            Vector3 P(float y, float z) => new Vector3(x, y, z);
            float ZAt(float y) => Mathf.Sqrt(Mathf.Max(0f, r * r - (y - HullY) * (y - HullY)));
            var upper = new List<Vector3> { P(29f, -2f) };
            float topCut = HullY + Mathf.Sqrt(r * r - 4f);
            for (int i = 0; i <= 16; i++)
            {
                // 正面の切り口の上の端から、上を回って奥の y 29 まで。
                float a0 = Mathf.Atan2(-2f, topCut - HullY);
                float a1 = Mathf.Atan2(ZAt(29f), 29f - HullY);
                float a = Mathf.Lerp(a0, a1, i / 16f);
                upper.Add(P(HullY + r * Mathf.Cos(a), r * Mathf.Sin(a)));
            }
            var back = new List<Vector3> { P(24f, 2.4f), P(29f, 2.4f) };
            for (int i = 0; i <= 10; i++)
            {
                float y = Mathf.Lerp(29f, 24f, i / 10f);
                back.Add(P(y, ZAt(y)));
            }
            var lower = new List<Vector3> { P(24f, -2f) };
            float bottomCut = HullY - Mathf.Sqrt(r * r - 4f);
            for (int i = 0; i <= 16; i++)
            {
                float a0 = Mathf.Atan2(ZAt(24f), 24f - HullY);
                float a1 = Mathf.Atan2(-2f, bottomCut - HullY);
                float a = Mathf.Lerp(a0, a1 + (a1 < a0 ? Mathf.PI * 2f : 0f), i / 16f);
                lower.Add(P(HullY + r * Mathf.Cos(a), r * Mathf.Sin(a)));
            }
            foreach (List<Vector3> piece in new[] { upper, back, lower })
            {
                mesh.Face(Ring, piece, Vector3.right * outward);
                mesh.Face(Ring, piece, Vector3.left * outward);
            }
        }

        // 端のエアロックの枠（船体の外の 1m。上の梁・奥の柱・敷居、黄色と黒の警告の縞、開いている合図の緑の灯）。
        private static void Portal(ForestMeshes mesh, TerrainSculpt.BoxBatch batch, float x, float outward)
        {
            float cx = x + outward * 0.49f;
            batch.Add(new Vector3(cx, 30f, 1f), new Vector3(0.98f, 1.96f, 6f), Ring, 0f, true);
            batch.Add(new Vector3(cx, 26.5f, 3.225f), new Vector3(0.98f, 5f, 1.55f), Ring);
            batch.Add(new Vector3(cx, 23.47f, 1f), new Vector3(0.98f, 0.9f, 6f), Ring);
            batch.Add(new Vector3(cx, 23.95f, 0.2f), new Vector3(0.94f, 0.06f, 4.3f), Walkway);
            float x0 = Mathf.Min(x, x + outward * 0.98f);
            float x1 = Mathf.Max(x, x + outward * 0.98f);
            Stripes(mesh, x0, x1, 29.02f, 29.36f, -2.005f);
            Stripes(mesh, x0, x1, 23.6f, 23.9f, -2.005f);
            foreach (float t in new[] { 0.25f, 0.73f })
            {
                batch.Add(new Vector3(x + outward * t, 30.55f, -2.02f), new Vector3(0.12f, 0.12f, 0.04f), GreenLight);
            }
            // 枠の内側の気密の縁（黒いゴムの帯）。
            batch.Add(new Vector3(cx, 29.03f, 0.2f), new Vector3(0.9f, 0.05f, 4.3f), Dark, 0f, true);
        }

        // 黄色と黒の斜めの警告の縞（正面を向く細かい格子のマスを塗り分ける）。
        private static void Stripes(ForestMeshes mesh, float x0, float x1, float y0, float y1, float z)
        {
            const float cell = 0.025f;
            const float width = 0.14f;
            int nu = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / cell));
            int nv = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / cell));
            mesh.Grid(nu, nv, (u, v) => new Vector3(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, v), z), false, (u, v) =>
            {
                float s = (Mathf.Lerp(x0, x1, u) + Mathf.Lerp(y0, y1, v)) / width;
                return Mathf.FloorToInt(s) % 2 == 0 ? Handrail : Dark;
            });
        }

        // 中の奥の壁: ISS の標準ラック（約 1.05m 幅・2m 高さ）を 3 段に並べる。下の段は足元の板、上は配線の受け。
        private static void RackWall(TerrainSculpt.BoxBatch batch, float xa, float xb, System.Random random)
        {
            const float pitch = 1.11f;
            const float width = 1.05f;
            const int columns = 12;
            float margin = ((xb - xa) - columns * pitch) * 0.5f;
            float z = RackFront;
            // 裏の板（ラックの間のすき間から見える）。
            batch.Add(new Vector3((xa + xb) * 0.5f, 27.5f, z + 0.3f), new Vector3(xb - xa, 7f, 0.26f), RackFrame);
            // 足元の板と通気口、上の配線の受け。
            batch.Add(new Vector3((xa + xb) * 0.5f, 24.25f, z + 0.1f), new Vector3(xb - xa, 0.5f, 0.2f), RackFrame);
            batch.Add(new Vector3((xa + xb) * 0.5f, 24.12f, z - 0.005f), new Vector3(xb - xa - 0.4f, 0.08f, 0.02f), Dark);
            batch.Add(new Vector3((xa + xb) * 0.5f, 30.75f, z + 0.12f), new Vector3(xb - xa, 0.5f, 0.16f), Dark);
            batch.Add(new Vector3((xa + xb) * 0.5f, 30.78f, z + 0.03f), new Vector3(xb - xa - 0.2f, 0.12f, 0.06f), RackBlue);
            batch.Add(new Vector3((xa + xb) * 0.5f, 30.62f, z + 0.03f), new Vector3(xb - xa - 0.2f, 0.07f, 0.06f), Ring);
            // 両端の柱（配管）。
            foreach (float x in new[] { xa + margin * 0.5f, xb - margin * 0.5f })
            {
                batch.Add(new Vector3(x, 27.5f, z + 0.12f), new Vector3(margin, 6f, 0.16f), RackFrame);
                batch.Add(new Vector3(x, 27.5f, z + 0.02f), new Vector3(0.08f, 6f, 0.08f), Truss);
            }
            for (int row = 0; row < 3; row++)
            {
                float y0 = 24.5f + row * 2f;
                for (int c = 0; c < columns; c++)
                {
                    float x0 = xa + margin + c * pitch + (pitch - width) * 0.5f;
                    RackUnit(batch, x0, y0 + 0.03f, width, 1.94f, z, random);
                }
            }
        }

        // ラック 1 つ（枠の中に、収納のロッカー・実験装置・布の袋・電子機器のどれか）。
        private static void RackUnit(TerrainSculpt.BoxBatch batch, float x0, float y0, float w, float h, float z, System.Random random)
        {
            float cx = x0 + w * 0.5f;
            float cy = y0 + h * 0.5f;
            batch.Add(new Vector3(cx, cy, z + 0.14f), new Vector3(w, h, 0.12f), RackFrame);
            // 上のラベル（青）。
            batch.Add(new Vector3(x0 + 0.2f, y0 + h - 0.06f, z + 0.065f), new Vector3(0.28f, 0.06f, 0.02f), RackBlue);
            double kind = random.NextDouble();
            if (kind < 0.38)
            {
                // 収納のロッカー（2 列 × 4 段の扉、取っ手と小さなラベル）。
                for (int i = 0; i < 2; i++)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        float dx = x0 + 0.04f + i * (w - 0.08f) * 0.5f + (w - 0.12f) * 0.25f;
                        float dy = y0 + 0.06f + j * (h - 0.2f) / 4f + (h - 0.24f) / 8f;
                        batch.Add(new Vector3(dx, dy, z + 0.06f), new Vector3((w - 0.14f) * 0.5f, (h - 0.28f) / 4f, 0.06f), Rack);
                        batch.Add(new Vector3(dx, dy + 0.1f, z + 0.025f), new Vector3(0.16f, 0.03f, 0.03f), Dark);
                        if (random.NextDouble() < 0.5)
                        {
                            batch.Add(new Vector3(dx - 0.12f, dy - 0.1f, z + 0.028f), new Vector3(0.1f, 0.04f, 0.01f), RackBlue);
                        }
                    }
                }
            }
            else if (kind < 0.62)
            {
                // 実験装置（画面・ボタンの列・下の引き出し・配管のつなぎ口）。
                batch.Add(new Vector3(cx, y0 + h - 0.72f, z + 0.06f), new Vector3(w - 0.06f, 1.3f, 0.06f), Rack);
                batch.Add(new Vector3(cx - 0.12f, y0 + h - 0.55f, z + 0.025f), new Vector3(0.5f, 0.32f, 0.01f), Screen);
                for (int i = 0; i < 5; i++)
                {
                    batch.Add(new Vector3(x0 + 0.2f + i * 0.13f, y0 + h - 1.05f, z + 0.025f), new Vector3(0.07f, 0.07f, 0.03f), i == 4 ? GreenLight : Dark);
                }
                batch.Add(new Vector3(cx + 0.33f, y0 + h - 0.55f, z + 0.02f), new Vector3(0.1f, 0.1f, 0.06f), Truss);
                batch.Add(new Vector3(cx, y0 + 0.3f, z + 0.06f), new Vector3(w - 0.06f, 0.5f, 0.06f), Rack);
                batch.Add(new Vector3(cx, y0 + 0.42f, z + 0.025f), new Vector3(0.3f, 0.03f, 0.03f), Dark);
            }
            else if (kind < 0.84)
            {
                // 白い布の袋（貨物の袋）を重ねて、青い帯で留める。
                float y = y0 + 0.04f;
                while (y < y0 + h - 0.4f)
                {
                    float bag = Mathf.Min(0.45f + (float)random.NextDouble() * 0.35f, y0 + h - 0.05f - y);
                    float inset = 0.03f + (float)random.NextDouble() * 0.04f;
                    batch.Add(new Vector3(cx, y + bag * 0.5f, z + 0.07f), new Vector3(w - inset * 2f, bag - 0.03f, 0.14f - inset), Cloth);
                    batch.Add(new Vector3(cx, y + bag * 0.5f, z + 0.06f), new Vector3(0.05f, bag - 0.02f, 0.13f), RackBlue);
                    batch.Add(new Vector3(cx + 0.25f, y + bag * 0.7f, z + 0.012f), new Vector3(0.12f, 0.08f, 0.01f), Handrail);
                    y += bag;
                }
            }
            else
            {
                // 電子機器（暗い板、横の通気口、状態の灯）。
                batch.Add(new Vector3(cx, cy, z + 0.05f), new Vector3(w - 0.06f, h - 0.06f, 0.05f), Cut);
                for (int i = 0; i < 9; i++)
                {
                    batch.Add(new Vector3(cx, y0 + 0.4f + i * 0.1f, z + 0.022f), new Vector3(w - 0.3f, 0.025f, 0.01f), Dark);
                }
                int[] lights = { GreenLight, GreenLight, random.NextDouble() < 0.3 ? RedLight : Lamp };
                for (int i = 0; i < lights.Length; i++)
                {
                    batch.Add(new Vector3(x0 + 0.2f + i * 0.1f, y0 + h - 0.3f, z + 0.022f), new Vector3(0.05f, 0.05f, 0.02f), lights[i]);
                }
            }
        }

        // 船体の外: 上の正面寄りの黄色の手すり、奥の上の円い扇形の太陽電池（UltraFlex。10 枚の扇・骨・ブーム）。
        private static void HullFittings(ForestMeshes mesh, TerrainSculpt.BoxBatch batch, float xa, float xb, float cx, Func<float, float, float, Vector3> hull)
        {
            float phi = 2.86f;
            Vector3 n = (hull(cx, phi, 1f) - hull(cx, phi, 0f)).normalized;
            Vector3 t = (hull(cx, phi + 0.01f, 0f) - hull(cx, phi - 0.01f, 0f)).normalized;
            Quaternion rotation = Quaternion.LookRotation(-n, t);
            for (float x = xa + 0.6f; x < xb - 1.5f; x += 2.6f)
            {
                float x1 = Mathf.Min(x + 2.2f, xb - 0.6f);
                batch.Add(hull((x + x1) * 0.5f, phi, 0f) + n * 0.1f, new Vector3(x1 - x, 0.045f, 0.055f), Handrail, rotation, true, true);
                foreach (float s in new[] { x + 0.1f, x1 - 0.1f })
                {
                    batch.Add(hull(s, phi, 0f) + n * 0.045f, new Vector3(0.035f, 0.035f, 0.09f), Handrail, rotation, true, true);
                }
            }
            // 太陽電池の扇（カメラの方へ少し傾けた円い扇。表は暗い青のセル、裏は白い布）。
            var hub = new Vector3(cx, 36.6f, 6.8f);
            Vector3 face = new Vector3(0f, -0.28f, -1f).normalized;
            Vector3 e1 = Vector3.right;
            Vector3 e2 = Vector3.Cross(face, e1).normalized;
            const float radius = 3.3f;
            const int gores = 10;
            for (int i = 0; i < gores; i++)
            {
                float a0 = i * Mathf.PI * 2f / gores;
                float a1 = (i + 1) * Mathf.PI * 2f / gores;
                Vector3 r0 = hub + (e1 * Mathf.Cos(a0) + e2 * Mathf.Sin(a0)) * radius;
                Vector3 r1 = hub + (e1 * Mathf.Cos(a1) + e2 * Mathf.Sin(a1)) * radius;
                // セルの帯（扇を 3 つの帯に分け、帯の間を少し空ける）。
                for (int band = 0; band < 3; band++)
                {
                    float f0 = 0.12f + band * 0.3f;
                    float f1 = f0 + 0.28f;
                    var cell = new List<Vector3>
                    {
                        Vector3.Lerp(hub, r0, f0) + (r1 - r0) * 0.03f * f0, Vector3.Lerp(hub, r1, f0) - (r1 - r0) * 0.03f * f0,
                        Vector3.Lerp(hub, r1, f1) - (r1 - r0) * 0.03f, Vector3.Lerp(hub, r0, f1) + (r1 - r0) * 0.03f,
                    };
                    mesh.Face(Solar, cell, face);
                    mesh.Face(Cloth, cell, -face);
                }
                batch.Strut(hub, r0, 0.06f, 0.06f, Gold);
            }
            batch.Add(hub, new Vector3(0.5f, 0.5f, 0.5f), Ring);
            batch.Strut(new Vector3(cx, 31.0f, 2.6f), hub + Vector3.forward * 0.3f, 0.16f, 0.16f, Truss);
        }

        // ---- 網の道具 ----

        // x と角度の点の並びで格子の面を作る（part はマスの真ん中の x と角度から材質を返す）。
        private static void Shell(ForestMeshes mesh, float[] xs, float[] phis, Func<float, float, Vector3> point, Func<float, float, int> part)
        {
            int nu = xs.Length - 1;
            int nv = phis.Length - 1;
            mesh.Grid(nu, nv, (u, v) => point(xs[Mathf.RoundToInt(u * nu)], phis[Mathf.RoundToInt(v * nv)]), false, (u, v) =>
            {
                int i = Mathf.Clamp(Mathf.FloorToInt(u * nu), 0, nu - 1);
                int j = Mathf.Clamp(Mathf.FloorToInt(v * nv), 0, nv - 1);
                return part((xs[i] + xs[i + 1]) * 0.5f, (phis[j] + phis[j + 1]) * 0.5f);
            });
        }

        // y・z の面の円（x の軸のまわり。最初の点を最後にもう一度入れて閉じる）。
        private static List<Vector3> Circle(Vector3 center, float radius, int count)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                points.Add(center + new Vector3(0f, radius * Mathf.Cos(a), radius * Mathf.Sin(a)));
            }
            return points;
        }

        // 並べて、近すぎる点をまとめる。
        private static float[] Clean(List<float> values)
        {
            values.Sort();
            var result = new List<float>();
            foreach (float v in values)
            {
                if (result.Count == 0 || v - result[result.Count - 1] > 1e-3f)
                {
                    result.Add(v);
                }
            }
            return result.ToArray();
        }

        private static float Fit(float length, float target)
        {
            return length / Mathf.Max(1, Mathf.RoundToInt(length / target));
        }

        private static float Rad(float degrees)
        {
            return degrees * Mathf.Deg2Rad;
        }

        private static float Mod(float a, float m)
        {
            float r = a % m;
            return r < 0f ? r + m : r;
        }

        // ---- 材質（光るもののほかは Airerage/TerrainRock。写真の絵は世界の位置から投影する） ----

        private static Material[] Parts(StageDecor decor)
        {
            var parts = new Material[PartCount];
            // ベータクロスの白い断熱材（少し黄ばんだ白。布の目は写真の絵の細かい明暗）と、継ぎ目のテープ。
            parts[Blanket] = Surface(decor, "StationBlanket", new Color(0.86f, 0.85f, 0.81f), new Color(0.68f, 0.67f, 0.64f), new Color(0.9f, 0.89f, 0.86f),
                TerrainSculpt.Photos.Concrete, 1.6f, 0.22f, m => m.SetFloat("_Gloss", 0.08f));
            parts[Tape] = Surface(decor, "StationTape", new Color(0.66f, 0.67f, 0.67f), new Color(0.54f, 0.55f, 0.56f), new Color(0.7f, 0.71f, 0.71f),
                TerrainSculpt.Photos.Concrete, 1.2f, 0.15f, m => m.SetFloat("_Gloss", 0.35f));
            // デブリ防護のアルミのパネル（つや、細かい擦り傷）と、パネルの継ぎ目。
            parts[Shield] = Surface(decor, "StationShield", new Color(0.66f, 0.68f, 0.71f), new Color(0.5f, 0.52f, 0.55f), new Color(0.72f, 0.74f, 0.77f),
                TerrainSculpt.Photos.RustyMetal, 0.5f, 0.15f, m => m.SetFloat("_Gloss", 0.45f));
            parts[Seam] = Surface(decor, "StationSeam", new Color(0.3f, 0.31f, 0.33f), new Color(0.24f, 0.25f, 0.27f), new Color(0.34f, 0.35f, 0.37f),
                TerrainSculpt.Photos.Concrete, 1f, 0.1f, null);
            // 削り出しのアルミ（結合機構の輪・端の板・枠）と、金色のカプトンの断熱の帯。
            parts[Ring] = Surface(decor, "StationRing", new Color(0.6f, 0.62f, 0.66f), new Color(0.44f, 0.46f, 0.5f), new Color(0.66f, 0.68f, 0.71f),
                TerrainSculpt.Photos.Concrete, 0.8f, 0.2f, m => m.SetFloat("_Gloss", 0.55f));
            parts[Gold] = Surface(decor, "StationKapton", new Color(0.8f, 0.54f, 0.18f), new Color(0.56f, 0.35f, 0.1f), new Color(0.86f, 0.62f, 0.22f),
                TerrainSculpt.Photos.Concrete, 2f, 0.15f, m => m.SetFloat("_Gloss", 0.8f));
            // トラスの骨組み（明るい灰色の塗装）と、縞鋼板の歩廊。
            parts[Truss] = Surface(decor, "StationTrussFrame", new Color(0.58f, 0.6f, 0.63f), new Color(0.44f, 0.46f, 0.49f), new Color(0.64f, 0.66f, 0.69f),
                TerrainSculpt.Photos.RustyMetal, 0.6f, 0.2f, m => m.SetFloat("_Gloss", 0.3f));
            parts[Walkway] = Surface(decor, "StationWalkway", new Color(0.5f, 0.52f, 0.55f), new Color(0.38f, 0.4f, 0.43f), new Color(0.56f, 0.58f, 0.61f),
                TerrainSculpt.Photos.MetalPlate, 0.6f, 0.6f, m => m.SetFloat("_Gloss", 0.25f));
            // 船外活動の手すり（白・銀・黒の機体の中で目立つ黄色）と警告の縞の黄色。
            parts[Handrail] = Surface(decor, "StationHandrail", new Color(0.95f, 0.72f, 0.12f), new Color(0.76f, 0.55f, 0.08f), new Color(0.98f, 0.78f, 0.2f),
                TerrainSculpt.Photos.RustyMetal, 0.6f, 0.15f, m => m.SetFloat("_Gloss", 0.3f));
            parts[Dark] = Surface(decor, "StationDark", new Color(0.06f, 0.065f, 0.07f), new Color(0.04f, 0.045f, 0.05f), new Color(0.08f, 0.085f, 0.09f),
                TerrainSculpt.Photos.MetalPlate, 0.6f, 0.2f, null);
            parts[Glass] = Surface(decor, "StationWindowGlass", new Color(0.1f, 0.15f, 0.24f), new Color(0.06f, 0.09f, 0.15f), new Color(0.14f, 0.2f, 0.3f),
                TerrainSculpt.Photos.Concrete, 1f, 0f, m => m.SetFloat("_Gloss", 1f));
            // 切り口（床下と天井の上の構造の暗い灰色）。
            parts[Cut] = Surface(decor, "StationSection", new Color(0.25f, 0.26f, 0.28f), new Color(0.18f, 0.19f, 0.21f), new Color(0.28f, 0.29f, 0.31f),
                TerrainSculpt.Photos.Concrete, 0.8f, 0.3f, null);
            // 船内（照明の点の光でも照らし、日の光は弱く）: ラックの白い扉、枠の灰色、青い帯とラベル、床の板、天井の白い板、布の袋。
            parts[Rack] = Interior(decor, "StationRack", new Color(0.84f, 0.83f, 0.78f), TerrainSculpt.Photos.Concrete, 1.2f, 0.15f, 0.25f);
            parts[RackFrame] = Interior(decor, "StationRackFrame", new Color(0.48f, 0.5f, 0.53f), TerrainSculpt.Photos.RustyMetal, 0.8f, 0.15f, 0.3f);
            parts[RackBlue] = Interior(decor, "StationRackBlue", new Color(0.15f, 0.28f, 0.6f), TerrainSculpt.Photos.Concrete, 2f, 0.15f, 0.1f);
            parts[Deck] = Interior(decor, "StationDeck", new Color(0.56f, 0.58f, 0.6f), TerrainSculpt.Photos.MetalPlate, 0.7f, 0.55f, 0.3f);
            parts[Ceiling] = Interior(decor, "StationCeiling", new Color(0.9f, 0.9f, 0.88f), TerrainSculpt.Photos.Concrete, 1f, 0.1f, 0.15f);
            parts[Cloth] = Interior(decor, "StationBagCloth", new Color(0.88f, 0.87f, 0.82f), TerrainSculpt.Photos.Concrete, 2f, 0.25f, 0.05f);
            // 太陽電池のセル（暗い青。強いつや）。
            parts[Solar] = Surface(decor, "StationSolarCells", new Color(0.05f, 0.09f, 0.22f), new Color(0.03f, 0.05f, 0.14f), new Color(0.07f, 0.12f, 0.28f),
                TerrainSculpt.Photos.Concrete, 3f, 0.1f, m => m.SetFloat("_Gloss", 0.85f));
            // 光（照明・航行灯・画面）。
            parts[Lamp] = Emissive("StationLamp", new Color(1f, 0.96f, 0.88f), 1.6f, decor.Folder);
            parts[RedLight] = Emissive("StationNavRed", new Color(1f, 0.15f, 0.1f), 3f, decor.Folder);
            parts[GreenLight] = Emissive("StationNavGreen", new Color(0.25f, 1f, 0.45f), 2.6f, decor.Folder);
            parts[Screen] = Emissive("StationScreen", new Color(0.35f, 0.8f, 1f), 1.3f, decor.Folder);
            return parts;
        }

        private static Material Interior(StageDecor decor, string name, Color color, string photo, float scale, float strength, float gloss)
        {
            return Surface(decor, name, color, Tone(color, 0.78f), Tone(color, 1.04f), photo, scale, strength, m =>
            {
                m.SetFloat("_DirectLight", 0.5f);
                m.SetFloat("_PointLights", 1f);
                m.SetFloat("_Ambient", 1.15f);
                m.SetFloat("_Gloss", gloss);
            });
        }

        private static Color Tone(Color c, float k)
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
                m.SetFloat("_GlowHeight", -1000f);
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
    }
}
