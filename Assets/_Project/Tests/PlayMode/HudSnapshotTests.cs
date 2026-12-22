using System;
using System.Collections;
using System.Collections.Generic;
using Airerage.Core.Ai;
using Airerage.Core.Economy;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime.Flow;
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

        [UnityTest]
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
            yield return WaitFor(() => runner.CurrentTick > runner.World.Rules.CountdownTicks + 60);
            Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            OnGuiCapture.SaveAll($"{Folder}/Hud_TimeAttack_1.png", camera);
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
            OnGuiCapture.SaveAll($"{Folder}/Hud_TimeAttack_2.png", camera);

            // 試合: 1P の連鎖が 12 のときと、そのまま拠点に着いたとき。
            var four = new List<LocalPlayerSetup> { new LocalPlayerSetup(new InputDevice[] { keyboard }, "KEYBOARD", 0) };
            for (int i = 1; i < 4; i++)
            {
                four.Add(LocalPlayerSetup.Cpu(i, CpuLevel.Easy));
            }
            flow.StartLocal(flow.Stages.Stages[0], four, timed: true, single: true);
            yield return Wait(0.5f);
            yield return WaitFor(() => Ready(flow, out runner) && runner.CharacterCount == 4);
            yield return WaitFor(() => runner.CurrentTick > runner.World.Rules.CountdownTicks + 60);
            camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindFirstObjectByType<Camera>();
            world = runner.World;
            CharacterState holder = world.GetState(0);
            holder.Coins.Held = 34;
            holder.CoinChain = 12;
            holder.CoinChainTick = world.Tick;
            world.SetState(0, holder);
            yield return Wait(0.5f);
            OnGuiCapture.SaveAll($"{Folder}/Hud_Chain_1.png", camera);
            holder = world.GetState(0);
            holder.Position = At(world.BankSpots[BankRules.SpotAt(world.Rules, world.BankSpots.Count, world.Tick)].Position);
            holder.Velocity = default;
            holder.CoinChainTick = world.Tick;
            world.SetState(0, holder);
            yield return Wait(0.4f);
            OnGuiCapture.SaveAll($"{Folder}/Hud_Chain_2.png", camera);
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

        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(40f), "待っても進まない");
                yield return null;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }
    }
}
