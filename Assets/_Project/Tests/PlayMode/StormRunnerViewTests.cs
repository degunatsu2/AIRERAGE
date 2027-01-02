using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Objects;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Presentation.Vfx;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// STORM RUNNER の表示（docs/14 1.2、docs/13 T5-6）: 一覧で選べる、走る線、ウインドクロークの風と突風、スカイロケットの風の帯、
    /// キャッスルインジエアーの風、札の GUST、音。Sandbox_Wire で F3 の代わりに CycleCharacter を呼ぶ。
    /// </summary>
    public sealed class StormRunnerViewTests
    {
        [UnityTest]
        public IEnumerator StormRunner_ShowsTheRun_TheCloak_TheGust_TheWindZone_AndTheCastle()
        {
            SceneManager.LoadScene("Sandbox_Wire");
            yield return null;
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var boost = Object.FindFirstObjectByType<BoostAuraView>();
            var objectsView = Object.FindFirstObjectByType<WorldObjectsView>();
            var hud = Object.FindFirstObjectByType<SkillHud>();
            var audio = Object.FindFirstObjectByType<GameAudio>();
            Assert.That(boost, Is.Not.Null, "強化の表示がない");

            runner.CycleCharacter();
            CharacterConfigAsset character = runner.CycleCharacter();
            Assert.That(character.DisplayName, Is.EqualTo(CharacterPresets.StormRunnerName), "一覧に STORM RUNNER がない");
            yield return WaitSeconds(0.6f);

            // 地上技で走る（後ろへ流れる線）。
            runner.InputOverride = new Script(new List<SimInput> { new SimInput(0, 0, InputButtons.Attack), default, default, default });
            yield return WaitSeconds(0.3f);
            Assert.That(runner.PlayerState.Action.Kind, Is.EqualTo(ActionKind.Attack), "前提: 走っている");
            Assert.That(boost.ShowsRun(0), Is.True, "走る線とオーラを出さない");
            Assert.That(boost.PartsOf(0), Is.GreaterThan(3), "走る風の部品を描いていない");
            runner.InputOverride = new Script(new List<SimInput> { new SimInput(0, 0, InputButtons.Guard), default });
            yield return WaitSeconds(0.8f);

            // 空中でつむじ風: 竜巻をまとって回り、終わったら元の向き（0 度）で止まる。
            CharacterState air = runner.PlayerState;
            air.Position = new System.Numerics.Vector3(air.Position.X, air.Position.Y + 10f, 0f);
            air.Velocity = System.Numerics.Vector3.Zero;
            air.Grounded = false;
            runner.SetPlayerState(air);
            yield return null;
            runner.InputOverride = new Script(new List<SimInput> { new SimInput(0, 0, InputButtons.Attack), default });
            bool sawTornado = false;
            float maxSpin = 0f;
            float spinStart = Time.time;
            while (Time.time - spinStart < 0.5f)
            {
                sawTornado |= boost.ShowsTornado(0);
                maxSpin = Mathf.Max(maxSpin, Mathf.Abs(runner.PlayerView.SpinDegrees));
                yield return null;
            }
            Assert.That(sawTornado, Is.True, "つむじ風で竜巻を出さない");
            Assert.That(maxSpin, Is.GreaterThan(90f), "つむじ風で回らない");
            Assert.That(runner.PlayerView.SpinDegrees, Is.EqualTo(0f), "回り終わっても元の向きに戻らない");
            yield return WaitSeconds(0.6f);

            // Q: ウインドクローク。札は GUST（もう一度押すと突風）。残りのゲージには縁。
            runner.InputOverride = new Script(new List<SimInput> { new SimInput(0, 0, InputButtons.Special1), default });
            yield return WaitSeconds(0.3f);
            Assert.That(boost.ShowsCloak(0), Is.True, "ウインドクロークの風を出さない");
            Assert.That(runner.PlayerView.CloakGauge.IsShowing, Is.True, "ウインドクロークの残りのゲージを出さない");
            Assert.That(runner.PlayerView.CloakGauge.ShowsFrame, Is.True, "残りのゲージに縁がない");
            Assert.That(hud.SlotOf(0).Text, Is.EqualTo("GUST"), "効果中の札が GUST でない");
            runner.InputOverride = new Script(new List<SimInput> { new SimInput(0, 0, InputButtons.Special1, 0, 127), default });
            bool sawGust = false;
            bool sawWindup = false;
            bool gustWind = false;
            float start = Time.time;
            while (Time.time - start < 0.6f)
            {
                ISimulationFeed feed = runner;
                sawWindup |= boost.ShowsGustWindup(0);
                foreach (WorldObject gust in feed.Objects.Items.Where(o => o.Kind == WorldObjectKind.Gust))
                {
                    sawGust |= objectsView.ShownCount > 0;
                    gustWind |= objectsView.ShowsWind(gust.Id);
                }
                yield return null;
            }
            Assert.That(sawWindup, Is.True, "突風の溜めを表示しない");
            Assert.That(sawGust, Is.True, "突風を表示しない");
            Assert.That(gustWind, Is.True, "突風の風を描いていない");
            Assert.That(audio.History.Contains(SoundId.Gust), Is.True, "突風の音が鳴らない");
            Assert.That(boost.ShowsCloak(0), Is.False, "解いたのにウインドクロークの風が残る");

            // E: 上へ吹く風の帯。
            runner.InputOverride = new Script(new List<SimInput> { new SimInput(0, 0, InputButtons.Special2, 0, 127), default });
            yield return WaitSeconds(0.3f);
            ISimulationFeed feed2 = runner;
            Assert.That(feed2.Objects.Items.Any(o => o.Kind == WorldObjectKind.WindZone), Is.True, "前提: 風の帯を置いた");
            Assert.That(audio.History.Contains(SoundId.SkyRocket), Is.True, "風の帯の音が鳴らない");

            // R: キャッスルインジエアー。
            CharacterState state = runner.PlayerState;
            state.Combat.Gauge = CombatTuning.MaxGauge;
            runner.SetPlayerState(state);
            runner.InputOverride = new Script(new List<SimInput> { new SimInput(0, 0, InputButtons.Super), default });
            yield return WaitSeconds(0.3f);
            Assert.That(boost.ShowsCastle(0), Is.True, "キャッスルインジエアーの風を出さない");
            // 足ごとに 3 枚の羽が、かかとから少し離れた所に 1 枚ずつ浮き、かかとの後ろへ放射状に、足の外側へ傾いて開く（2027-01-01 のユーザーの図）。
            Transform[] wings = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                .Where(part => part.sharedMesh == VfxKit.Load().Wing && part.GetComponent<MeshRenderer>().enabled).Select(part => part.transform).ToArray();
            Assert.That(wings.Length, Is.EqualTo(2 * WingPainter.Feathers), "光の翼の羽が、足ごとに 3 枚でない");
            CharacterView view = feed2.ViewOf(0);
            var feet = new FootPose[2];
            Assert.That(view.TryGetFeet(feet), Is.True, "足の位置が取れない");
            Assert.That(Vector3.Dot(feet[0].Out, feet[1].Out), Is.LessThan(-0.5f), "左右の足の外側が、反対の向きでない");
            foreach (FootPose foot in feet)
            {
                FootPose other = foot.Heel == feet[0].Heel ? feet[1] : feet[0];
                Transform[] own = wings.Where(wing => Vector3.Dot(wing.right, foot.Out) > Vector3.Dot(wing.right, other.Out)).ToArray();
                Assert.That(own.Length, Is.EqualTo(WingPainter.Feathers), "羽が、それぞれの足の外側へ 3 枚ずつ開いていない");
                Vector3 up = Vector3.ProjectOnPlane(foot.Shin, foot.Back).normalized;
                Transform[] fan = own.OrderByDescending(wing => Vector3.Dot(wing.right, up)).ToArray();
                for (int k = 0; k < fan.Length; k++)
                {
                    Assert.That((fan[k].position - foot.Heel).magnitude, Is.InRange(0.03f, 0.1f), "羽がかかとから少し離れて浮いていない");
                    Assert.That(Vector3.Dot(fan[k].right, (foot.Back + foot.Side).normalized), Is.GreaterThan(0.5f), "羽がかかとの後ろから外側へ伸びていない");
                    Assert.That(Vector3.Dot(fan[k].right, foot.Side), Is.GreaterThan(0.3f), "羽が体の外側へ開いていない（正面から足の後ろに隠れる）");
                    Assert.That(Vector3.Dot(fan[k].right, foot.Out), Is.GreaterThan(0.2f), "羽が足の外側へ傾いていない");
                    if (k > 0)
                    {
                        Assert.That(Vector3.Angle(fan[k].right, fan[k - 1].right), Is.InRange(8f, 45f), "羽が放射状に開いていない");
                        Assert.That(fan[k].localScale.x, Is.LessThan(fan[k - 1].localScale.x), "下の羽ほど短くない");
                        Assert.That(Vector3.Dot(fan[k].position - fan[k - 1].position, up), Is.LessThan(-0.015f), "羽の付け根が上から順に並んでいない");
                    }
                }
                Assert.That(foot.Heel.y, Is.LessThan(view.transform.position.y - 0.3f), "足の位置が、体の下にない");
            }
            // R の間は、ストックホルダーのコアが光る。
            HumanoidModelView model = view.GetComponentInChildren<HumanoidModelView>();
            Assert.That(model.TryGetCore(out _, out float charge) && charge > 0.9f, Is.True, "R の間にコアが光らない");
            // 散った羽根は、人が動いても付いていかず、その場に残って消える。
            yield return WaitSeconds(0.9f);
            FeatherTrail trail = boost.TrailOf(0);
            Assert.That(trail.Count, Is.GreaterThan(0), "羽根が散らない");
            Vector3 left = trail.PositionOf(trail.Count - 1, view.ShownSeconds);
            Vector3 from = view.transform.position;
            state = runner.PlayerState;
            state.Position.X += 3f;
            runner.SetPlayerState(state);
            yield return WaitSeconds(0.1f);
            Assert.That(view.transform.position.x, Is.GreaterThan(from.x + 2f), "前提: 人が動いた");
            Assert.That(Enumerable.Range(0, trail.Count).Min(i => Vector3.Distance(trail.PositionOf(i, view.ShownSeconds), left)), Is.LessThan(0.25f), "羽根が人に付いていった");
            state = runner.PlayerState;
            state.Combat.SkyBoostTicksLeft = 0;
            runner.SetPlayerState(state);
            yield return WaitSeconds(FeatherTrail.Life + 0.3f);
            Assert.That(trail.Count, Is.Zero, "羽根が消えない");
            Assert.That(model.TryGetCore(out _, out charge) && charge > 0.05f, Is.False, "R が終わってもコアが光っている");
            runner.CycleCharacter();
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        private sealed class Script : ITickInputSource
        {
            private readonly List<SimInput> _inputs;
            private int _next;

            public Script(List<SimInput> inputs)
            {
                _inputs = inputs;
            }

            public bool TryGetNext(out SimInput input)
            {
                input = _next < _inputs.Count ? _inputs[_next] : default;
                return _next++ < _inputs.Count;
            }
        }
    }
}
