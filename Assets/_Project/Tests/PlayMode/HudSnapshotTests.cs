using System;
using System.Collections;
using System.Collections.Generic;
using Airerage.Core.Ai;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 試合中の画面（3D の絵の上に OnGUI の表示を重ねた、遊んでいるときと同じ見え方）を Logs/Snapshots/Hud_*.png に保存する（名前で選んだ
    /// ときだけ。見た目の確認用。docs/23 6.30）: タイムアタック（人を追うカメラ・時間・ミニマップ）と、コインの連鎖と拠点で受け取るボーナス。
    /// </summary>
    [Explicit("画像を撮るときだけ")]
    public sealed class HudSnapshotTests
    {
        private const string Folder = "Logs/Snapshots";

        // 画面を CPU で描くので、撮り終わるまでに時間がかかる（ミリ秒）。
        private const int CaptureTimeout = 600000;

        [UnityTest, Timeout(CaptureTimeout)]
        public IEnumerator CaptureTimeAttackAndTheCoinChain()
        {
            // 描き先を差し替えるとエンジンが無害な警告を出す（OnGuiCapture）。
            LogAssert.ignoreFailingMessages = true;
            OnGuiCapture.SetScreen(1920, 1080);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading);

            var keyboard = InputSystem.AddDevice<Keyboard>();
            // タイムアタック: 始まってすぐと、コインの所へ動かして集めた後（区切りと残りのコインの誘導）。
            var one = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 0) };
            flow.StartLocal(flow.Stages.Stages[0], one, timed: false, single: true, timeAttack: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() => Ready(flow, out runner));
            yield return WaitDark(Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>(), () => runner.CurrentTick > runner.World.Rules.CountdownTicks + 60);
            Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            Shoot($"{Folder}/Hud_TimeAttack_1.png", camera);
            SimWorld world = runner.World;
            for (int i = 0; i < 6 && i < world.CoinSpawns.Count; i++)
            {
                CharacterState state = world.GetState(0);
                state.Position = At(world.CoinSpawns[i].Position);
                state.Velocity = default;
                world.SetState(0, state);
                yield return Wait(0.2f);
            }
            yield return Wait(0.6f);
            Shoot($"{Folder}/Hud_TimeAttack_2.png", camera);

            // 試合: 1P の連鎖が 12 のときと、そのまま拠点に着いたとき。
            var four = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 0) };
            for (int i = 1; i < 4; i++)
            {
                four.Add(LocalPlayerSetup.Cpu(i, CpuLevel.Easy));
            }
            flow.StartLocal(flow.Stages.Stages[0], four, timed: true, single: true);
            yield return Wait(0.5f);
            yield return WaitFor(() => Ready(flow, out runner) && runner.CharacterCount == 4);
            LogAssert.ignoreFailingMessages = true;
            yield return WaitDark(Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>(), () => runner.CurrentTick > runner.World.Rules.CountdownTicks + 60);
            camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            world = runner.World;
            CharacterState holder = world.GetState(0);
            holder.Coins.Held = 34;
            holder.CoinChain = 12;
            holder.CoinChainTick = world.Tick;
            world.SetState(0, holder);
            yield return Wait(0.5f);
            Shoot($"{Folder}/Hud_Chain_1.png", camera);
            holder = world.GetState(0);
            holder.Position = At(world.BankSpots[BankRules.SpotAt(world.Rules, world.BankSpots.Count, world.Tick)].Position);
            holder.Velocity = default;
            holder.CoinChainTick = world.Tick;
            world.SetState(0, holder);
            yield return Wait(0.4f);
            Shoot($"{Folder}/Hud_Chain_2.png", camera);
        }

        /// <summary>結果の画面（下の REMATCH などの項目と一緒に。2026-12-22 の指摘: 項目を暗くしない）。</summary>
        [UnityTest, Timeout(CaptureTimeout)]
        public IEnumerator CaptureResultsWithTheMenu()
        {
            LogAssert.ignoreFailingMessages = true;
            OnGuiCapture.SetScreen(1920, 1080);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var four = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 0) };
            for (int i = 1; i < 4; i++)
            {
                four.Add(LocalPlayerSetup.Cpu(i, CpuLevel.Easy));
            }
            flow.StartLocal(flow.Stages.Stages[0], four, timed: true, single: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() => Ready(flow, out runner));
            runner.MatchRules.CountdownTicks = 10;
            runner.MatchRules.DurationTicks = 60;
            runner.Restart();
            var results = UnityEngine.Object.FindFirstObjectByType<Airerage.Runtime.UI.ResultsMenu>();
            yield return WaitFor(() => results.IsOpen);
            yield return Wait(2f);
            Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            Shoot($"{Folder}/Hud_Results.png", camera, canvases: true);
            UnityEngine.Object.FindFirstObjectByType<MatchHud>().Results.Turn(1);
            yield return Wait(1.5f);
            Shoot($"{Folder}/Hud_Results_Stats.png", camera, canvases: true);
        }

        /// <summary>チーム対戦（6 人・3 チーム）の、始まりの帯・試合中の表示・結果の 2 ページ。</summary>
        [UnityTest, Timeout(CaptureTimeout)]
        public IEnumerator CaptureTeamMatch()
        {
            LogAssert.ignoreFailingMessages = true;
            OnGuiCapture.SetScreen(1920, 1080);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var six = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 2) { Team = 1 } };
            for (int i = 1; i < 6; i++)
            {
                LocalPlayerSetup cpu = LocalPlayerSetup.Cpu(i, CpuLevel.Normal);
                cpu.Team = (byte)(1 + i % 3);
                six.Add(cpu);
            }
            flow.StartLocal(flow.Stages.Stages[2], six, timed: true, single: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() => Ready(flow, out runner));
            Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            foreach (int tick in new[] { 40, 86, 122, 164 })
            {
                yield return WaitFor(() => runner.CurrentTick >= tick);
                LogAssert.ignoreFailingMessages = true;
                Shoot($"{Folder}/Hud_Intro_{tick:000}.png", camera, canvases: true);
            }
            yield return WaitDark(camera, () => runner.CurrentTick > runner.MatchRules.CountdownTicks + 600);
            Shoot($"{Folder}/Hud_Team_Match.png", camera, canvases: true);
            runner.MatchRules.DurationTicks = runner.CurrentTick - runner.MatchRules.CountdownTicks + 5;
            var results = UnityEngine.Object.FindFirstObjectByType<Airerage.Runtime.UI.ResultsMenu>();
            // 決着の場面とハイライトは、描くのが遅い撮影では長くかかるので飛ばす。
            yield return WaitDark(camera, () =>
            {
                if (runner.InstantReplay != null && runner.InstantReplay.CanSkip)
                {
                    runner.InstantReplay.Skip();
                }
                return results.IsOpen;
            }, 280f);
            yield return Wait(2f);
            Shoot($"{Folder}/Hud_Team_Results.png", camera, canvases: true);
            UnityEngine.Object.FindFirstObjectByType<MatchHud>().Results.Turn(1);
            yield return Wait(1.5f);
            Shoot($"{Folder}/Hud_Team_Stats.png", camera, canvases: true);
        }

        /// <summary>ミニマップ（docs/23 6.31）: いくつかのステージで、人を追うカメラ（タイムアタック）の画面と、地図の部分の拡大を撮る。</summary>
        [UnityTest, Timeout(CaptureTimeout)]
        public IEnumerator CaptureMinimaps()
        {
            LogAssert.ignoreFailingMessages = true;
            OnGuiCapture.SetScreen(1920, 1080);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            string only = Environment.GetEnvironmentVariable("AIRERAGE_MAP_STAGES");
            for (int index = 0; index < flow.Stages.Stages.Count; index++)
            {
                var stage = flow.Stages.Stages[index];
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), stage.SceneName) < 0)
                {
                    continue;
                }
                var one = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 0) };
                flow.StartLocal(stage, one, timed: false, single: true, timeAttack: true);
                yield return Wait(0.3f);
                LocalMatchRunner runner = null;
                yield return WaitFor(() => Ready(flow, out runner) && flow.TargetStage == stage);
                // 地図だけを見るので、3D は描かない（速く進める）。
                Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
                camera.cullingMask = 0;
                yield return WaitFor(() => runner.CurrentTick > runner.World.Rules.CountdownTicks + 20);
                runner.World.Objects.Add(new Airerage.Core.Objects.WorldObject { Kind = Airerage.Core.Objects.WorldObjectKind.DroppedItem, Owner = -1,
                    Position = new System.Numerics.Vector2(-14f, 12f), Variant = 4 });
                yield return Wait(0.2f);
                Shoot($"{Folder}/Map_{index:00}_{stage.SceneName}.png", camera);
            }
        }

        /// <summary>コインの導線（docs/16 6.32）: ステージの全体を引きの画面で撮る（始まってすぐ。1 回に 3 つまで。AIRERAGE_MAP_STAGES で選ぶ）。</summary>
        [UnityTest]
        public IEnumerator CaptureCoinRoutes()
        {
            LogAssert.ignoreFailingMessages = true;
            OnGuiCapture.SetScreen(1920, 1080);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            string only = Environment.GetEnvironmentVariable("AIRERAGE_MAP_STAGES");
            for (int index = 0; index < flow.Stages.Stages.Count; index++)
            {
                var stage = flow.Stages.Stages[index];
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), stage.SceneName) < 0)
                {
                    continue;
                }
                var one = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 0) };
                flow.StartLocal(stage, one, timed: false, single: true, timeAttack: true);
                yield return Wait(0.3f);
                LocalMatchRunner runner = null;
                yield return WaitFor(() => Ready(flow, out runner) && flow.TargetStage == stage);
                Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
                int mask = camera.cullingMask;
                camera.cullingMask = 0;
                yield return WaitFor(() => runner.CurrentTick > runner.World.Rules.CountdownTicks + 20);
                camera.cullingMask = mask;
                foreach (Behaviour part in camera.GetComponents<Behaviour>())
                {
                    if (part.GetType().Name == "CinemachineBrain")
                    {
                        part.enabled = false;
                    }
                }
                var bounds = runner.World.Bounds.Value;
                float height = bounds.MaxY - bounds.MinY;
                camera.fieldOfView = 30f;
                camera.transform.rotation = Quaternion.identity;
                float distance = Mathf.Max(height, (bounds.MaxX - bounds.MinX) * 9f / 16f) * 0.5f / Mathf.Tan(15f * Mathf.Deg2Rad);
                camera.transform.position = new Vector3((bounds.MinX + bounds.MaxX) * 0.5f, (bounds.MinY + bounds.MaxY) * 0.5f, -distance);
                yield return null;
                var target = new RenderTexture(1920, 1080, 24);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                System.IO.Directory.CreateDirectory(Folder);
                System.IO.File.WriteAllBytes($"{Folder}/CoinRoutes_{index:00}_{stage.SceneName}.png", image.EncodeToPNG());
                RenderTexture.active = null;
                camera.targetTexture = null;
            }
        }

        private static bool Ready(GameFlow flow, out LocalMatchRunner runner)
        {
            runner = UnityEngine.Object.FindFirstObjectByType<LocalMatchRunner>();
            return flow.Current == GameFlow.FlowScreen.Local && !flow.IsLoading && runner != null && runner.World != null;
        }

        private static System.Numerics.Vector3 At(System.Numerics.Vector2 point)
        {
            return new System.Numerics.Vector3(point.X, point.Y, 0f);
        }

        private static IEnumerator WaitFor(Func<bool> condition, float limit = 120f)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(limit), "待っても進まない");
                LogAssert.ignoreFailingMessages = true;
                yield return null;
            }
        }

        /// <summary>試合中の表示の重さ（docs/15 6.84）: 8 人の試合で、OnGUI の部品ごとの 1 フレームの時間と、メモリの確保の回数をログに書く。</summary>
        [UnityTest, Timeout(CaptureTimeout)]
        public IEnumerator MeasureHudCost()
        {
            const int Frames = 240;
            LogAssert.ignoreFailingMessages = true;
            OnGuiCapture.SetScreen(1920, 1080);
            SceneManager.LoadScene("App");
            yield return null;
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            yield return WaitFor(() => flow.Current == GameFlow.FlowScreen.Menu && !flow.IsLoading);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var eight = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 2) };
            for (int i = 1; i < 8; i++)
            {
                eight.Add(LocalPlayerSetup.Cpu(i, CpuLevel.Hard));
            }
            flow.StartLocal(flow.Stages.Stages[0], eight, timed: true, single: true);
            LocalMatchRunner runner = null;
            yield return WaitFor(() => Ready(flow, out runner));
            Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            yield return WaitDark(camera, () => runner.CurrentTick > runner.MatchRules.CountdownTicks + 120);
            LogAssert.ignoreFailingMessages = true;
            // 3D は小さく描く（カメラは要る。頭上の札などの置き場所を決めるため）。
            RenderTexture small = RenderTexture.GetTemporary(64, 36, 16);
            camera.targetTexture = small;
            var costs = new Dictionary<string, (double Milliseconds, int Allocations)>();
            double worst = 0;
            for (int frame = 0; frame < Frames; frame++)
            {
                double before = Total(costs);
                LogAssert.ignoreFailingMessages = true;
                camera.ResetAspect();
                camera.aspect = 16f / 9f;
                OnGuiCapture.Measure(costs);
                worst = Math.Max(worst, Total(costs) - before);
                yield return null;
            }
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(small);
            var text = new System.Text.StringBuilder($"[HudCost] 8 人・{Frames} フレーム。1 フレームの合計 {Total(costs) / Frames:0.000} ms、最大 {worst:0.000} ms");
            var names = new List<string>(costs.Keys);
            names.Sort((a, b) => costs[b].Milliseconds.CompareTo(costs[a].Milliseconds));
            foreach (string name in names)
            {
                text.Append($"\n[HudCost] {name}: {costs[name].Milliseconds / Frames:0.000} ms、確保 {(float)costs[name].Allocations / Frames:0.0} 回");
            }
            Debug.Log(text.ToString());
        }

        private static double Total(Dictionary<string, (double Milliseconds, int Allocations)> costs)
        {
            double total = 0;
            foreach ((double Milliseconds, int Allocations) cost in costs.Values)
            {
                total += cost.Milliseconds;
            }
            return total;
        }

        // 描き先を差し替えるとエンジンが無害な警告を出す（OnGuiCapture）。場面を読み込むと無視の設定が戻るので、撮るたびに入れる。
        private static void Shoot(string path, Camera camera, bool canvases = false)
        {
            LogAssert.ignoreFailingMessages = true;
            OnGuiCapture.SaveAll(path, camera, canvases);
        }

        // 長く待つ間は 3D を描かない（クラウドは CPU で描くので、1 試合分を描くと数分かかる）。
        private static IEnumerator WaitDark(Camera camera, Func<bool> condition, float limit = 120f)
        {
            camera.enabled = false;
            yield return WaitFor(condition, limit);
            camera.enabled = true;
            yield return Wait(0.2f);
        }

        private static IEnumerator Wait(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                LogAssert.ignoreFailingMessages = true;
                yield return null;
            }
        }
    }
}
