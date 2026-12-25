using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 人型の 3D モデル（STORM RUNNER。docs/26 8 章、docs/27 12 章）を本物の試合の仕組みで動かす: 選んだ最初の 1 コマから姿勢が付くこと、仮の箱を
    /// 隠すこと、足が地面に着くこと、向き、ワイヤーが手から出ること、プレイヤーの色と色違いを当てる所。
    /// </summary>
    public sealed class HumanoidModelViewTests
    {
        private const string Character = "StormRunner";

        private SimulationRunner _runner;
        private HumanoidModelView _model;
        private Dictionary<string, Transform> _bones;
        private readonly Hands _hands = new Hands();

        /// <summary>ずっと同じ入力を渡す。</summary>
        private sealed class Hands : ITickInputSource
        {
            public SimInput Input;

            public bool TryGetNext(out SimInput input)
            {
                input = Input;
                return true;
            }
        }

        private IEnumerator Load()
        {
            // 1 フレームで 1 ティック進める（描くのが遅い PC でも、同じ長さだけ動く）。
            Time.captureDeltaTime = 1f / 60f;
            SceneManager.LoadScene("Sandbox_Wire");
            yield return null;
            _runner = Object.FindFirstObjectByType<SimulationRunner>();
            _hands.Input = default;
            _runner.InputOverride = _hands;
            for (int i = 0; i < _runner.Roster.Count && _runner.PlayerCharacter.name != Character; i++)
            {
                _runner.CycleCharacter();
            }
            Assert.That(_runner.PlayerCharacter.name, Is.EqualTo(Character));
            yield return null;
            _model = _runner.PlayerView.Costume.Model as HumanoidModelView;
            Assert.That(_model, Is.Not.Null, "STORM RUNNER が 3D モデルになっていない");
            _bones = _model.Model.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
        }

        [TearDown]
        public void RestoreTime()
        {
            Time.captureDeltaTime = 0f;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private void Place(NVector3 position, int facing, bool grounded)
        {
            CharacterState state = CharacterState.Spawn(position, facing);
            state.Grounded = grounded;
            _runner.SetPlayerState(state);
        }

        [UnityTest]
        public IEnumerator TheRunner_StandsOnTheGround_AndFacesTheWayItRuns()
        {
            yield return Load();
            Assert.That(_model.Animator.Clip, Is.Not.Empty, "選んだ最初の 1 コマに姿勢が付いていない（腕を広げた形が見える）");
            Assert.That(_runner.PlayerView.GetComponent<Renderer>().forceRenderingOff, Is.True, "仮の箱が隠れていない");

            Place(new NVector3(0f, 0.9f, 0f), 1, true);
            yield return Frames(60);
            Assert.That(_model.Animator.Clip, Is.EqualTo("idle"));
            Transform body = _runner.PlayerView.transform;
            float ground = body.position.y - 0.9f;
            foreach (string foot in new[] { "Foot.L", "Foot.R" })
            {
                Assert.That(_bones[foot].position.y - ground, Is.InRange(0.04f, 0.2f), "立っているのに足首が地面の近くにない");
            }
            Assert.That(_bones["Head"].position.y - ground, Is.InRange(1.4f, 1.7f));

            foreach (int side in new[] { 1, -1 })
            {
                _hands.Input = SimInput.FromAxes(side, 0f, InputButtons.None);
                yield return Frames(30);
                Assert.That(_model.Animator.Clip, Is.EqualTo("run"));
                Assert.That(_model.Model.forward.x * side, Is.GreaterThan(0.7f), "走る方を向いていない");
                Assert.That(_model.Model.forward.z, Is.LessThan(0.1f), "カメラに背中を向けて走っている");
            }
        }

        [UnityTest]
        public IEnumerator TheWire_ComesOutOfTheRaisedHand()
        {
            yield return Load();
            Place(new NVector3(0f, 0.9f, 0f), 1, true);
            yield return Frames(5);
            // 何もない斜め上へ撃つ（約 11 ティック飛んで外れる）。手は数コマで上がり、線はその手から出る。
            _hands.Input = SimInput.FromAxes(0f, 0f, InputButtons.Wire).WithAim(new NVector2(0.3f, 1f));
            int fired = 0;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                CharacterState state = _runner.PlayerState;
                if (state.Wire.Phase != WirePhase.Firing && state.Wire.Phase != WirePhase.Attached)
                {
                    continue;
                }
                fired++;
                Vector3? hand = _runner.PlayerView.WireHand;
                Assert.That(hand.HasValue, Is.True, "ワイヤーを持つ手がない");
                Vector3 body = _runner.PlayerView.transform.position;
                Assert.That(Vector3.Distance(hand.Value, body), Is.InRange(0.2f, 1.4f));
                if (fired > 6)
                {
                    Assert.That(hand.Value.y, Is.GreaterThan(body.y + 0.4f), "上へ撃っているのに手が上がっていない");
                    LineRenderer drawn = Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None)
                        .FirstOrDefault(l => l.enabled && l.positionCount > 1 && Vector3.Distance(l.GetPosition(0), hand.Value) < 0.05f);
                    Assert.That(drawn, Is.Not.Null, "ワイヤーの線が手から出ていない");
                }
            }
            Assert.That(fired, Is.GreaterThan(8), "ワイヤーを撃っていない");
        }

        [UnityTest]
        public IEnumerator Colors_ReachTheRightParts()
        {
            yield return Load();
            var owner = new Color(0.2f, 0.6f, 1f);
            _model.SetOwnerColor(owner);
            _model.Paint(2);
            // SetCostume が毎フレーム戻すので、同じフレームのうちに 1 回描いて調べる。
            _model.Render(_runner.PlayerState, CharacterPresets.StormRunner().Combat, CharacterPresets.StormRunner().Skills, 0f, Color.clear);
            var clothes = new HashSet<string> { "SR_Jacket", "SR_Shirt", "SR_Shorts", "SR_CompressionShorts", "SR_Socks", "SR_Shoe_L", "SR_Shoe_R" };
            var block = new MaterialPropertyBlock();
            foreach (SkinnedMeshRenderer renderer in _model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.GetPropertyBlock(block);
                Color shown = block.GetColor("_OwnerColor");
                Assert.That(Mathf.Abs(shown.r - owner.r) + Mathf.Abs(shown.g - owner.g) + Mathf.Abs(shown.b - owner.b), Is.LessThan(0.02f), renderer.name + " のプレイヤーの色");
                Assert.That(block.GetVector("_Palette").x, Is.EqualTo(clothes.Contains(renderer.name) ? 1f : 0f), renderer.name + " の色違い（肌・髪・目は変えない）");
            }
        }
    }
}
