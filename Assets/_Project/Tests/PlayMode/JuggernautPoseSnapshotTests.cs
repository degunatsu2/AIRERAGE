using System.Collections;
using System.Collections.Generic;
using System.IO;
using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Core.Wire;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// JUGGERNAUT の戦車の姿勢の画像（見た目の確認用。名前で選んだときだけ動く）。描画が要るので、仮想の画面で動かす
    /// （JuggernautSnapshotTests と同じ。-nographics では Unity が落ちる）。
    /// </summary>
    [Explicit("画像を撮るときだけ")]
    public sealed class JuggernautPoseSnapshotTests
    {
        /// <summary>姿勢を 16 並べて撮る（Logs/Snapshots/Tank_Poses.png）。xvfb-run と -force-glcore で動かす。</summary>
        [UnityTest]
        public IEnumerator CaptureTankPoses()
        {
            SceneManager.LoadScene("Sandbox_Wire");
            yield return null;
            CombatTuning combat = CharacterPresets.Juggernaut().Combat;
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            CharacterState run = JuggernautModelTests.Standing(1);
            run.Velocity = new System.Numerics.Vector3(14f, 0f, 0f);
            CharacterState jump = JuggernautModelTests.Standing(1);
            jump.Grounded = false;
            jump.Velocity = new System.Numerics.Vector3(4f, 9f, 0f);
            CharacterState squat = JuggernautModelTests.Standing(1);
            squat.JumpSquatTicksLeft = 6;
            CharacterState wall = JuggernautModelTests.Standing(1);
            wall.Grounded = false;
            wall.WallSide = 1;
            wall.Velocity = new System.Numerics.Vector3(0f, -1f, 0f);
            CharacterState wire = JuggernautModelTests.Standing(1);
            wire.Grounded = false;
            wire.Wire.Phase = WirePhase.Attached;
            wire.Wire.Anchor = new System.Numerics.Vector3(6f, 9f, 0f);
            CharacterState flakRight = JuggernautModelTests.Standing(1);
            flakRight.Combat.FlakStance = true;
            flakRight.Combat.SkillAim = new System.Numerics.Vector2(0.7f, 0.7f);
            CharacterState flakBack = flakRight;
            flakBack.Combat.SkillAim = new System.Numerics.Vector2(-0.8f, 0.6f);
            CharacterState hurt = JuggernautModelTests.Standing(-1);
            hurt.Grounded = false;
            hurt.Action.Kind = ActionKind.Hitstun;
            hurt.Velocity = new System.Numerics.Vector3(10f, 5f, 0f);
            CharacterState guard = JuggernautModelTests.Standing(-1);
            guard.Action.Kind = ActionKind.Guard;
            var poses = new (CharacterState State, float Sweep, Color Flash, bool Hatch)[]
            {
                (JuggernautModelTests.Standing(1), 0f, Color.clear, false), (guard, 0f, Color.clear, false), (run, 0f, Color.clear, false), (jump, 0f, Color.clear, false),
                (squat, 0f, Color.clear, false), (wall, 0f, Color.clear, false), (wire, 0f, Color.clear, false), (flakRight, 0f, Color.clear, false),
                (flakBack, 0f, Color.clear, false), (JuggernautModelTests.Attacking(1, AttackSlot.Ground, 9), 90f, Color.clear, false), (JuggernautModelTests.Attacking(1, AttackSlot.Ground, 14), 200f, Color.clear, false),
                (JuggernautModelTests.Attacking(1, AttackSlot.AirUp, 16), 0f, Color.clear, false), (JuggernautModelTests.Attacking(1, AttackSlot.AirDown, 16), 0f, Color.clear, false),
                (JuggernautModelTests.Attacking(1, AttackSlot.AirSide, 16), 0f, Color.clear, false), (hurt, 0f, new Color(1f, 1f, 1f, 0.75f), false), (JuggernautModelTests.Standing(1), 0f, Color.clear, true),
            };
            var models = new List<JuggernautModelView>();
            for (int i = 0; i < poses.Length; i++)
            {
                JuggernautModelView copy = JuggernautModelTests.Copy(runner, new Vector3((i % 4 - 1.5f) * 4.6f, 68f - i / 4 * 3.6f, 0f));
                copy.HatchOpen = poses[i].Hatch ? 1f : 0f;
                models.Add(copy);
            }
            float end = Time.time + 0.75f;
            while (Time.time < end)
            {
                for (int i = 0; i < poses.Length; i++)
                {
                    CharacterState state = poses[i].State;
                    if (state.Action.Kind == ActionKind.Attack && state.Action.Attack != AttackSlot.Ground && Time.time < end - 0.05f)
                    {
                        // 撃つ瞬間の少し後を撮る（それまでは撃つ前で構える）。
                        state.Action.Ticks = 13;
                    }
                    models[i].Render(state, combat, null, poses[i].Sweep, poses[i].Flash);
                }
                yield return null;
            }
            var go = new GameObject("PoseCamera");
            Camera camera = go.AddComponent<Camera>();
            camera.fieldOfView = 20f;
            camera.transform.position = new Vector3(0f, 63.8f, -42f);
            camera.transform.LookAt(new Vector3(0f, 62.6f, 0f));
            var texture = new RenderTexture(2000, 1600, 24);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            Directory.CreateDirectory("Logs/Snapshots");
            File.WriteAllBytes("Logs/Snapshots/Tank_Poses.png", image.EncodeToPNG());
            Object.Destroy(image);
            Object.Destroy(texture);
        }
    }
}
