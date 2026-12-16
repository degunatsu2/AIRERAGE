using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Simulation;
using Airerage.Runtime.DebugTools;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 練習場の機能（A-3。docs/23 T10-18）をトレーニング（App → Stage_Athletic ＋ Match_Training）で動かして確かめる
    /// （キーの代わりにメソッドを呼ぶ）。予測線と当たり判定の設定（PlayerPrefs）はテストの後に元へ戻す。
    /// </summary>
    public sealed class TrainingToolsTests
    {
        private const string TrajectoryKey = "Airerage.Training.Trajectory";
        private const string HitboxesKey = "Airerage.Training.Hitboxes";

        private int _trajectoryBefore;
        private int _hitboxesBefore;
        private bool _hadTrajectory;
        private bool _hadHitboxes;

        [SetUp]
        public void RememberPrefs()
        {
            _hadTrajectory = PlayerPrefs.HasKey(TrajectoryKey);
            _hadHitboxes = PlayerPrefs.HasKey(HitboxesKey);
            _trajectoryBefore = PlayerPrefs.GetInt(TrajectoryKey, 0);
            _hitboxesBefore = PlayerPrefs.GetInt(HitboxesKey, 0);
        }

        [TearDown]
        public void RestorePrefs()
        {
            Restore(TrajectoryKey, _hadTrajectory, _trajectoryBefore);
            Restore(HitboxesKey, _hadHitboxes, _hitboxesBefore);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator SaveAndLoad_PutsEveryoneAndTheTickBack()
        {
            yield return EnterTraining();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var tools = Object.FindFirstObjectByType<TrainingTools>();
            Assert.That(tools, Is.Not.Null, "トレーニングに TrainingTools がない");
            Assert.That(tools.HasSavedState, Is.False);
            Assert.That(tools.LoadState(), Is.False, "保存していないのに呼び出せた");

            tools.SaveState();
            Assert.That(tools.HasSavedState, Is.True);
            int savedTick = runner.CurrentTick;
            CharacterState player = runner.PlayerState;
            CharacterState[] dummies = Enumerable.Range(0, runner.DummyCount).Select(runner.GetDummyState).ToArray();

            // 自分を動かし、時間を進めてから呼び出す。
            CharacterState moved = runner.PlayerState;
            moved.Position += new System.Numerics.Vector3(6f, 4f, 0f);
            runner.SetPlayerState(moved);
            yield return Wait(0.4f);
            Assert.That(runner.CurrentTick, Is.GreaterThan(savedTick), "前提: 時間が進んでいない");

            Assert.That(tools.LoadState(), Is.True, "呼び出せない");
            Assert.That(runner.CurrentTick, Is.EqualTo(savedTick), "ティックが戻らない");
            Assert.That(runner.PlayerState, Is.EqualTo(player), "自分の状態が戻らない");
            for (int i = 0; i < dummies.Length; i++)
            {
                Assert.That(runner.GetDummyState(i), Is.EqualTo(dummies[i]), $"ダミー {i + 1} の状態が戻らない");
            }
        }

        [UnityTest]
        public IEnumerator PredictLaunch_DrawsThePath_AndLeavesTheWorldAsItWas()
        {
            yield return EnterTraining();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            runner.SpeedScale = 0f; // 予測の間にティックが進まないように止める
            yield return null;
            var path = new List<System.Numerics.Vector2>();

            // のけぞっていなければ予測しない。
            Assert.That(runner.PredictLaunch(runner.PlayerIndex, TrainingTools.TrajectoryMaxTicks, path, out _), Is.False);

            // 横へ強く吹き飛ばされたのけぞり: 道のりはステージの外で撃破になって終わる。
            CharacterState launched = runner.PlayerState;
            launched.Action = new ActionState { Kind = ActionKind.Hitstun, Duration = TrainingTools.TrajectoryMaxTicks };
            launched.Velocity = new System.Numerics.Vector3(140f, 20f, 0f);
            runner.SetPlayerState(launched);
            launched = runner.PlayerState;

            var before = new WorldSnapshot();
            var after = new WorldSnapshot();
            runner.SaveWorld(before);
            Assert.That(runner.PredictLaunch(runner.PlayerIndex, TrainingTools.TrajectoryMaxTicks, path, out bool knockedOut), Is.True);
            runner.SaveWorld(after);
            Assert.That(after.Checksum(), Is.EqualTo(before.Checksum()), "予測の後にワールドが元に戻っていない");
            Assert.That(runner.PlayerState, Is.EqualTo(launched), "予測の後に自分の状態が変わった");
            Assert.That(knockedOut, Is.True, "ステージの外まで飛ぶのに撃破にならない");
            Assert.That(path.Count, Is.GreaterThan(5));
            Assert.That(path[path.Count - 1].X, Is.GreaterThan(path[0].X + 20f), "道のりが吹き飛んだ向きへ伸びていない");

            // 弱いのけぞり: のけぞりが終わったところで止まり、撃破にはならない。
            CharacterState light = runner.PlayerState;
            light.Action = new ActionState { Kind = ActionKind.Hitstun, Duration = 12 };
            light.Velocity = new System.Numerics.Vector3(2f, 0f, 0f);
            runner.SetPlayerState(light);
            Assert.That(runner.PredictLaunch(runner.PlayerIndex, TrainingTools.TrajectoryMaxTicks, path, out bool lightKo), Is.True);
            Assert.That(lightKo, Is.False, "弱いのけぞりで撃破になった");
            Assert.That(path.Count, Is.LessThan(30), "のけぞりが終わっても道のりが続いた");
            runner.SpeedScale = 1f;
        }

        [UnityTest]
        public IEnumerator Trajectory_AppearsWhenADummyIsHit()
        {
            yield return EnterTraining();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var tools = Object.FindFirstObjectByType<TrainingTools>();
            var overlay = Object.FindFirstObjectByType<TrainingOverlay>();
            tools.TrajectoryEnabled = true;
            Assert.That(PlayerPrefs.GetInt(TrajectoryKey, 0), Is.EqualTo(1), "予測線の ON が保存されていない");

            // ダミー 1 の隣に立ち、ダミーに攻撃させる（F8。ダミーは自分の方を向いて攻撃する）。当てられた自分の予測線が出る。
            yield return StandNextToDummy(runner, 0);
            runner.DummiesAttack = true;
            int me = runner.PlayerIndex;
            yield return WaitUntil(() => overlay.TrajectoryOf(me) != null, 4f, "当てられても予測線が出ない");
            runner.DummiesAttack = false;
            Assert.That(overlay.TrajectoryOf(me).positionCount, Is.GreaterThan(1));

            // OFF にすると消え、設定も保存される。
            tools.TrajectoryEnabled = false;
            Assert.That(overlay.TrajectoryCount, Is.EqualTo(0), "OFF にしても予測線が残った");
            Assert.That(PlayerPrefs.GetInt(TrajectoryKey, 1), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Hitboxes_DrawTheBodiesOfEveryone_WhenTurnedOn()
        {
            yield return EnterTraining();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var tools = Object.FindFirstObjectByType<TrainingTools>();
            var overlay = Object.FindFirstObjectByType<TrainingOverlay>();
            tools.HitboxesEnabled = false;
            yield return null;
            Assert.That(overlay.BoxCount, Is.EqualTo(0), "OFF なのに判定を描いた");

            tools.HitboxesEnabled = true;
            yield return null;
            yield return null;
            Assert.That(PlayerPrefs.GetInt(HitboxesKey, 0), Is.EqualTo(1), "当たり判定の ON が保存されていない");
            Assert.That(overlay.BoxCount, Is.GreaterThanOrEqualTo(1 + runner.DummyCount), "全員の体の当たりを描いていない");

            // 攻撃の判定が出ている間は、体の当たりより多く描く（ダミーに攻撃させる。F8）。
            int bodies = overlay.BoxCount;
            runner.DummiesAttack = true;
            yield return WaitUntil(() => overlay.BoxCount > bodies, 3f, "攻撃の判定を描いていない");
            runner.DummiesAttack = false;
            tools.HitboxesEnabled = false;
        }

        [UnityTest]
        public IEnumerator RecordAndPlay_DrivesTheNearestDummy_AndMirrorsWhenItFacesTheOtherWay()
        {
            yield return EnterTraining();
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var tools = Object.FindFirstObjectByType<TrainingTools>();

            tools.TogglePlayback();
            Assert.That(tools.IsPlaying, Is.False, "録画がないのに再生した");

            tools.ToggleRecording();
            Assert.That(tools.IsRecording, Is.True);
            int dummy = tools.RecordDummy;
            Assert.That(dummy, Is.GreaterThanOrEqualTo(0));
            Assert.That(runner.ControlledDummy, Is.EqualTo(dummy), "録画の間、ダミーを動かしていない");
            int recordFacing = runner.GetDummyState(dummy).Facing >= 0 ? 1 : -1;
            float playerX = runner.PlayerState.Position.X;
            float dummyX = runner.GetDummyState(dummy).Position.X;

            // 0.5 秒右へ歩く入力。録画の間はダミーが動き、自分は止まる。
            runner.InputOverride = new ScriptedInput(Enumerable.Repeat(new PlayerInput(PlayerInput.AxisMax, 0, InputButtons.None), 30));
            yield return WaitUntil(() => runner.InputOverride == null, 2f, "入力が尽きない");
            tools.ToggleRecording();
            Assert.That(tools.IsRecording, Is.False);
            Assert.That(runner.ControlledDummy, Is.EqualTo(-1), "録画を終えてもダミーを動かしている");
            Assert.That(tools.RecordedTicks, Is.GreaterThanOrEqualTo(30));
            Assert.That(runner.GetDummyState(dummy).Position.X, Is.GreaterThan(dummyX + 1f), "録画の間にダミーが右へ動いていない");
            Assert.That(runner.PlayerState.Position.X, Is.EqualTo(playerX).Within(0.3f), "録画の間に自分が動いた");

            // 再生: 向きが録画の始めと同じなら同じ向きへ、逆なら左右を反転して動く。録画の終わりの勢いが残らないように、止まるまで待つ。
            yield return WaitUntil(() => Mathf.Abs(runner.GetDummyState(dummy).Velocity.X) < 0.05f && runner.GetDummyState(dummy).Grounded,
                3f, "前提: 録画の後にダミーが止まらない");
            int playFacing = runner.GetDummyState(dummy).Facing >= 0 ? 1 : -1;
            float startX = runner.GetDummyState(dummy).Position.X;
            tools.TogglePlayback();
            Assert.That(tools.IsPlaying, Is.True);
            yield return Wait(0.4f);
            float moved = runner.GetDummyState(dummy).Position.X - startX;
            float expected = playFacing == recordFacing ? 1f : -1f;
            Assert.That(Mathf.Sign(moved), Is.EqualTo(expected), $"再生の向きが違う（録画の始めの向き {recordFacing}、再生の始めの向き {playFacing}、動いた量 {moved}）");
            Assert.That(Mathf.Abs(moved), Is.GreaterThan(0.5f), "再生でダミーが動かない");

            tools.TogglePlayback();
            Assert.That(tools.IsPlaying, Is.False);
        }

        [Test]
        public void Mirror_FlipsTheSidewaysMoveAndAim_Only()
        {
            var input = new PlayerInput(100, -20, InputButtons.Attack | InputButtons.Jump, -PlayerInput.AxisMax, 50, 200);
            PlayerInput mirrored = TrainingTools.Mirror(input);
            Assert.That(mirrored.MoveX, Is.EqualTo(-100));
            Assert.That(mirrored.MoveY, Is.EqualTo(-20));
            Assert.That(mirrored.AimX, Is.EqualTo(PlayerInput.AxisMax));
            Assert.That(mirrored.AimY, Is.EqualTo(50));
            Assert.That(mirrored.AimReach, Is.EqualTo(200));
            Assert.That(mirrored.Buttons, Is.EqualTo(input.Buttons));
            Assert.That(TrainingTools.Mirror(mirrored), Is.EqualTo(input), "2 回で元に戻らない");
        }

        // 自分をダミー index の左隣の床の上に置き、ダミーの方を向かせる。
        private static IEnumerator StandNextToDummy(SimulationRunner runner, int index)
        {
            yield return WaitUntil(() => runner.GetDummyState(index).Grounded, 3f, "前提: ダミーが着地しない");
            CharacterState dummy = runner.GetDummyState(index);
            CharacterState me = runner.PlayerState;
            me.Position = dummy.Position - new System.Numerics.Vector3(1.2f, 0f, 0f);
            me.Velocity = System.Numerics.Vector3.Zero;
            me.Facing = 1;
            runner.SetPlayerState(me);
            yield return null;
        }

        private static IEnumerator EnterTraining()
        {
            if (Object.FindFirstObjectByType<GameFlow>() == null)
            {
                SceneManager.LoadScene("App");
                yield return null;
            }
            var flow = Object.FindFirstObjectByType<GameFlow>();
            yield return WaitUntil(() => !flow.IsLoading && (flow.Current == GameFlow.FlowScreen.Menu || flow.Current == GameFlow.FlowScreen.Training),
                10f, "メニューにならない");
            flow.StartTraining(flow.Stages.Stages.First(s => s.SceneName == "Stage_Athletic"));
            yield return WaitUntil(() => flow.Current == GameFlow.FlowScreen.Training && !flow.IsLoading
                && Object.FindFirstObjectByType<TrainingTools>() != null, 15f, "トレーニングにならない");
            yield return Wait(0.3f);
        }

        private static IEnumerator Wait(float seconds)
        {
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                yield return null;
            }
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string message)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > seconds)
                {
                    Assert.Fail(message);
                }
                yield return null;
            }
        }

        private static void Restore(string key, bool had, int value)
        {
            if (had)
            {
                PlayerPrefs.SetInt(key, value);
            }
            else
            {
                PlayerPrefs.DeleteKey(key);
            }
        }

        private sealed class ScriptedInput : ITickInputSource
        {
            private readonly IEnumerator<PlayerInput> _inputs;

            public ScriptedInput(IEnumerable<PlayerInput> inputs)
            {
                _inputs = inputs.GetEnumerator();
            }

            public bool TryGetNext(out PlayerInput input)
            {
                bool more = _inputs.MoveNext();
                input = more ? _inputs.Current : default;
                return more;
            }
        }
    }
}
