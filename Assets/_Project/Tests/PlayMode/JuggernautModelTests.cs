using System.Collections;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// JUGGERNAUT の戦車の 3D モデル（JuggernautModelView。docs/13 3.37）を、シーンの物から写して、状態を直接入れて動かす:
    /// 砲口の位置（地上技の判定の先と合う）、向き、履帯、砲の上下、砲塔の回転、反動、ハッチと操縦士の場所、色。
    /// </summary>
    public sealed class JuggernautModelTests
    {
        private CombatTuning _combat;
        private JuggernautModelView _model;
        private readonly List<GameObject> _made = new List<GameObject>();

        private IEnumerator Load()
        {
            SceneManager.LoadScene("Sandbox_Wire");
            yield return null;
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            _combat = CharacterPresets.Juggernaut().Combat;
            _model = Copy(runner, new Vector3(0f, 60f, 0f));
            _made.Add(_model.gameObject);
        }

        /// <summary>シーンのキャラクターの戦車を、position へ写す（姿勢の画像を撮るテストも使う）。</summary>
        internal static JuggernautModelView Copy(SimulationRunner runner, Vector3 position)
        {
            var source = runner.PlayerView.GetComponentInChildren<JuggernautModelView>(true);
            Assert.That(source, Is.Not.Null, "キャラクターの表示に戦車のモデルがない");
            JuggernautModelView copy = Object.Instantiate(source, position, Quaternion.identity);
            copy.transform.localScale = Vector3.one;
            copy.gameObject.SetActive(true);
            copy.Paint(0);
            return copy;
        }

        [TearDown]
        public void RemoveCopies()
        {
            foreach (GameObject go in _made)
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }
            _made.Clear();
        }

        internal static CharacterState Standing(int facing)
        {
            CharacterState state = CharacterState.Spawn(System.Numerics.Vector3.Zero, facing);
            state.Grounded = true;
            state.GroundedTicks = 60;
            return state;
        }

        internal static CharacterState Attacking(int facing, AttackSlot slot, int ticks, int serial = 1)
        {
            CharacterState state = Standing(facing);
            state.Grounded = slot == AttackSlot.Ground;
            state.Action.Kind = ActionKind.Attack;
            state.Action.Attack = slot;
            state.Action.Ticks = ticks;
            state.Combat.AttackSerial = serial;
            return state;
        }

        // state のまま seconds だけ描き続ける。
        private IEnumerator Hold(CharacterState state, float seconds, float sweep = 0f)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                _model.Render(state, _combat, null, sweep, Color.clear);
                yield return null;
            }
        }

        private Vector3 MuzzleOffset => _model.Muzzle.position - _model.transform.position;

        [UnityTest]
        public IEnumerator Muzzle_FollowsFacing_Sweep_AndAim()
        {
            yield return Load();
            AttackHit tip = _combat.Ground.Hits[0];
            yield return Hold(Standing(1), 0.4f);
            Assert.That(MuzzleOffset.x, Is.EqualTo(tip.OffsetX).Within(0.12f), "砲口が、地上技の砲塔の先の判定の所にない");
            Assert.That(MuzzleOffset.y, Is.EqualTo(tip.OffsetY).Within(0.12f), "砲口の高さが、地上技の判定と合わない");

            yield return Hold(Standing(-1), 0.6f);
            Assert.That(MuzzleOffset.x, Is.EqualTo(-tip.OffsetX).Within(0.12f), "左を向いても砲が左を向かない");

            // 回る地上技: 90 度で手前、180 度で後ろ（判定の動きと同じ）。
            foreach (int facing in new[] { 1, -1 })
            {
                yield return Hold(Standing(facing), 0.6f);
                yield return Hold(Attacking(facing, AttackSlot.Ground, 9), 0.05f, 90f);
                Assert.That(MuzzleOffset.z, Is.LessThan(-1f), "砲塔が手前を通って回らない");
                yield return Hold(Attacking(facing, AttackSlot.Ground, 14), 0.05f, 180f);
                Assert.That(MuzzleOffset.x * facing, Is.LessThan(-1f), "砲塔が半周しても後ろを向かない");
            }

            // フラックの構え: 照準の方向（後ろも）。
            CharacterState stance = Standing(1);
            stance.Combat.FlakStance = true;
            stance.Combat.SkillAim = new System.Numerics.Vector2(0.5f, 0.866f);
            yield return Hold(stance, 0.6f);
            Assert.That(_model.GunPitch, Is.EqualTo(60f).Within(2f), "構えた砲が照準の高さを向かない");
            stance.Combat.SkillAim = new System.Numerics.Vector2(-0.7f, 0.7f);
            yield return Hold(stance, 0.6f);
            Assert.That(MuzzleOffset.x, Is.LessThan(-0.4f), "後ろの照準へ砲塔が回らない");
            Assert.That(MuzzleOffset.y, Is.GreaterThan(0.7f));

            // 空中の上と下。
            yield return Hold(Attacking(1, AttackSlot.AirUp, 16), 0.5f);
            Assert.That(MuzzleOffset.y, Is.GreaterThan(1.1f), "上の技で砲が上を向かない");
            yield return Hold(Attacking(1, AttackSlot.AirDown, 16, 2), 0.5f);
            Assert.That(MuzzleOffset.y, Is.LessThan(-1f), "下の技で砲が下を向かない");
        }

        [UnityTest]
        public IEnumerator Tracks_Roll_Shots_Recoil_AndHatch()
        {
            yield return Load();
            yield return Hold(Standing(1), 0.3f);
            float before = _model.Rolled;
            CharacterState run = Standing(1);
            run.Velocity = new System.Numerics.Vector3(10f, 0f, 0f);
            float start = Time.time;
            yield return Hold(run, 0.5f);
            float expected = 10f * (Time.time - start);
            Assert.That(Mathf.Repeat(_model.Rolled - before, 1000f), Is.InRange(expected * 0.75f, expected * 1.05f), "履帯が走った長さだけ回らない");

            // 1 回の技で 1 発（フラックは撃った数だけ）。ヒットストップで同じ所にいても増えない。
            int shots = _model.ShotsShown;
            yield return Hold(Attacking(1, AttackSlot.AirSide, 12, 5), 0.1f);
            Assert.That(_model.ShotsShown, Is.EqualTo(shots), "撃つ前に反動が出る");
            yield return Hold(Attacking(1, AttackSlot.AirSide, 16, 5), 0.2f);
            Assert.That(_model.ShotsShown, Is.EqualTo(shots + 1), "撃っても反動が 1 回出ない");
            CharacterState flak = Standing(1);
            flak.Combat.AttackSerial = 5;
            flak.Combat.FlakShotCount = 1;
            yield return Hold(flak, 0.1f);
            Assert.That(_model.ShotsShown, Is.EqualTo(shots + 2), "フラックで反動が出ない");

            // ハッチ: 閉まっている間は中を描かない。開けると中が見え、立つ所が司令塔の下、縁が司令塔の上にある。
            Transform cabin = FindPart("Cabin");
            Assert.That(cabin.gameObject.activeSelf, Is.False, "ハッチが閉まっているのに中を描いている");
            _model.HatchOpen = 1f;
            yield return Hold(flak, 0.5f);
            Assert.That(_model.HatchShown, Is.EqualTo(1f));
            Assert.That(cabin.gameObject.activeSelf, Is.True, "ハッチを開けても中を描かない");
            Assert.That(Vector3.Angle(FindPart("Hatch").up, Vector3.up), Is.InRange(90f, 125f), "ハッチが開かない");
            Assert.That(_model.RimPoint.position.y - _model.StandPoint.position.y, Is.InRange(0.9f, 1.2f), "立つ所から縁までの高さが、操縦士の胸の高さでない");
            _model.HatchOpen = 0f;
            yield return Hold(flak, 0.5f);
            Assert.That(cabin.gameObject.activeSelf, Is.False, "ハッチを閉めても中を描いている");
        }

        [UnityTest]
        public IEnumerator Colors_FollowPalette_AndOwner()
        {
            yield return Load();
            var owner = new Color(1f, 0.4f, 0.2f);
            _model.SetOwnerColor(owner);
            _model.Paint(3);
            yield return Hold(Standing(1), 0.1f);
            foreach (string part in new[] { "Turret", "Gear_R" })
            {
                var block = new MaterialPropertyBlock();
                FindPart(part).GetComponent<Renderer>().GetPropertyBlock(block);
                AssertColor(block.GetColor("_IdentColor"), owner, part + " のプレイヤーの色");
                AssertColor(block.GetColor("_PaintColor"), _model.PaintColor, part + " の塗装の色");
            }
            Color painted = _model.PaintColor;
            _model.Paint(0);
            Assert.That(_model.PaintColor, Is.Not.EqualTo(painted), "色違いを戻しても塗装の色が変わらない");
        }

        private static void AssertColor(Color actual, Color expected, string what)
        {
            Assert.That(Mathf.Abs(actual.r - expected.r) + Mathf.Abs(actual.g - expected.g) + Mathf.Abs(actual.b - expected.b), Is.LessThan(0.02f),
                $"{what}: {actual}（{expected} のはず）");
        }

        private Transform FindPart(string name)
        {
            foreach (Transform part in _model.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == name)
                {
                    return part;
                }
            }
            Assert.Fail($"戦車の部品 {name} がない");
            return null;
        }
    }
}
