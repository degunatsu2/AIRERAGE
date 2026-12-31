using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Airerage.Core.Combat;
using Airerage.Core.Input;
using Airerage.Core.Items;
using Airerage.Core.Physics;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Core.Wire;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;
using Object = UnityEngine.Object;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// 人型の 3D モデルの動き（docs/27 12 章）: 動きのデータの読み込み、状態からの動きの選び方、攻撃のコマと判定のタイミング、試合用のプレハブの骨の
    /// 位置（Blender の道具の計算と同じになるか）、髪。
    /// </summary>
    public sealed class HumanoidMotionTests
    {
        private bool _anime;

        /// <summary>動きの切り替え（トレーニングの「7」）は PC に保存されるので、保存された値に左右されないように、初めの値で試す。</summary>
        [SetUp]
        public void ChooseTheAnimeMoves()
        {
            _anime = MotionSettings.Anime;
            MotionSettings.Anime = true;
        }

        [TearDown]
        public void RestoreTheChoice()
        {
            MotionSettings.Anime = _anime;
        }

        private const string Folder = "Assets/_Project/Models/Characters/StormRunner/";

        // Blender の側（tools/characters/kit/motion.py の Player.matrices）で計算した関節の位置（m。Unity の軸、身長 1.60 m の寸法）。
        private static readonly (string Clip, float Frame, (string Bone, Vector3 At)[] Joints)[] Reference =
        {
            ("run", 7f, new[] { ("Hand.L", new Vector3(0.0416f, 1.2103f, 0.3456f)), ("Hand.R", new Vector3(0.0957f, 0.9949f, -0.1623f)), ("Foot.L", new Vector3(-0.0220f, 0.3751f, -0.5463f)), ("Foot.R", new Vector3(0.0357f, 0.3616f, 0.2858f)), ("Head", new Vector3(-0.0150f, 1.3336f, 0.0952f)), ("ArmSwing.L", new Vector3(-0.1229f, 1.2075f, 0.1284f)), ("IndexDistal.R", new Vector3(0.0990f, 0.9085f, -0.1379f)) }),
            ("hang", 12f, new[] { ("Hand.L", new Vector3(-0.0144f, 1.7380f, 0.0221f)), ("Hand.R", new Vector3(0.0097f, 1.6808f, -0.0808f)), ("Foot.L", new Vector3(-0.0675f, 0.2968f, 0.0068f)), ("Foot.R", new Vector3(0.0826f, 0.3382f, -0.4389f)), ("Head", new Vector3(-0.0176f, 1.3412f, -0.0367f)), ("ArmSwing.L", new Vector3(-0.1073f, 1.3030f, 0.0251f)), ("IndexDistal.R", new Vector3(0.0183f, 1.7343f, -0.0418f)) }),
            ("burst", 14f, new[] { ("Hand.L", new Vector3(-0.3024f, 1.4976f, -0.4037f)), ("Hand.R", new Vector3(0.3617f, 0.7503f, -0.2303f)), ("Foot.L", new Vector3(-0.0679f, 0.5215f, 0.2151f)), ("Foot.R", new Vector3(0.0657f, 0.1838f, 0.5046f)), ("Head", new Vector3(-0.0039f, 1.2109f, -0.1926f)), ("ArmSwing.L", new Vector3(-0.1135f, 1.1833f, -0.1755f)), ("IndexDistal.R", new Vector3(0.4525f, 0.7000f, -0.1994f)) }),
            ("climb", 6f, new[] { ("Hand.L", new Vector3(-0.1956f, 1.3815f, 0.1805f)), ("Hand.R", new Vector3(0.1702f, 1.2474f, 0.2530f)), ("Foot.L", new Vector3(-0.0958f, 0.2127f, 0.2054f)), ("Foot.R", new Vector3(0.1111f, 0.3537f, 0.1906f)), ("Head", new Vector3(0.0055f, 1.3194f, 0.0480f)), ("ArmSwing.L", new Vector3(-0.1147f, 1.2518f, 0.0628f)), ("IndexDistal.R", new Vector3(0.1163f, 1.2757f, 0.2805f)) }),
        };

        /// <summary>体の骨と部品（足首のストックホルダーの中の物は、名前が体と重なるので除く）。</summary>
        private static Dictionary<string, Transform> BonesOf(Transform model)
        {
            return model.GetComponentsInChildren<Transform>().Where(t => t.GetComponentInParent<StockHolderView>(true) == null).ToDictionary(t => t.name);
        }

        private static HumanoidMotion Load()
        {
            var asset = AssetDatabase.LoadAssetAtPath<HumanoidMotionAsset>(Folder + "StormRunnerMotion.asset");
            Assert.That(asset, Is.Not.Null);
            return asset.Motion;
        }

        private static GameObject Prefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "StormRunnerMatch.prefab");
            Assert.That(prefab, Is.Not.Null);
            return prefab;
        }

        private static HumanoidAnimator NewAnimator()
        {
            return new HumanoidAnimator(Load(), Prefab().GetComponent<HumanoidModelView>().Moves, 1.125f);
        }

        // ---------------------------------------------------------------- データ

        [Test]
        public void Loops_CloseWithoutASeam()
        {
            HumanoidMotion motion = Load();
            var first = new HumanoidPose(motion.Bones.Length);
            var last = new HumanoidPose(motion.Bones.Length);
            foreach (HumanoidMotion.Clip clip in motion.Clips.Where(c => c.Loop))
            {
                clip.Sample(0f, first);
                clip.Sample(clip.Frames, last);
                Assert.That(Vector3.Distance(first.Hips, last.Hips), Is.LessThan(1e-4f), clip.Name);
                for (int i = 0; i < motion.Bones.Length; i++)
                {
                    Assert.That(Quaternion.Angle(first.Rotations[i], last.Rotations[i]), Is.LessThan(0.1f), clip.Name + " " + motion.Bones[i]);
                }
            }
        }

        [Test]
        public void ABrokenFile_IsRefusedWithAReason()
        {
            Assert.Throws<InvalidDataException>(() => HumanoidMotion.Read(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }));
            byte[] bytes = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "StormRunnerMotion.bytes").bytes;
            Assert.Throws<InvalidDataException>(() => HumanoidMotion.Read(bytes.Take(bytes.Length / 2).ToArray()));
        }

        [Test]
        public void EveryFace_UsesShapesThatTheModelHas()
        {
            HumanoidMotion motion = Load();
            var shapes = new HashSet<string>();
            foreach (SkinnedMeshRenderer renderer in Prefab().GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                for (int i = 0; i < renderer.sharedMesh.blendShapeCount; i++)
                {
                    shapes.Add(renderer.sharedMesh.GetBlendShapeName(i));
                }
            }
            foreach (HumanoidMotion.Face face in motion.Faces)
            {
                foreach (KeyValuePair<string, float> shape in face.Shapes)
                {
                    Assert.That(shapes, Does.Contain(shape.Key), face.Name);
                }
            }
        }

        // ---------------------------------------------------------------- アニメ調（コマ打ち。docs/26 8.8）

        // 足首の位置（m。画面の右・上・奥、身長 1.60 m の寸法）。道具（kit の motion joints）が、骨の伸び縮みと体のつぶしを入れて計算した値。
        private static readonly (int Tick, Vector3 Left, Vector3 Right)[] Kicks =
        {
            (4, new Vector3(0.1052f, 0.6399f, 0.0239f), new Vector3(0.9986f, 0.6527f, -0.3846f)),
            (5, new Vector3(0.3109f, 0.7236f, -0.0935f), new Vector3(0.8721f, 1.1591f, -0.7173f)),
            (12, new Vector3(1.0312f, 1.1133f, -0.7906f), new Vector3(0.2322f, 0.7086f, -0.1583f)),
            (13, new Vector3(1.3419f, 0.5993f, -0.5547f), new Vector3(0.3975f, 0.6544f, -0.2196f)),
        };

        private static void Render(HumanoidModelView view, CharacterState state, int tick)
        {
            view.SetMoment(new CharacterMoment { Previous = state, Alpha = 1f, Tick = tick });
            view.Render(state, Config.Combat, Config.Skills, 0f, Color.clear);
        }

        [Test]
        public void TheAnimeKick_StretchesTheLeg_LikeTheTool_AndLeavesASmear([Values(1, -1)] int facing)
        {
            GameObject model = Object.Instantiate(Prefab());
            try
            {
                var view = model.GetComponent<HumanoidModelView>();
                Dictionary<string, Transform> bones = BonesOf(view.Model);
                float scale = view.Model.localScale.x;
                int tick = 0;
                foreach ((int at, Vector3 left, Vector3 right) in Kicks)
                {
                    CharacterState state = Attacking(AttackSlot.AirSide, at);
                    state.Facing = facing;
                    Render(view, state, ++tick);
                    foreach ((string bone, Vector3 expected) in new[] { ("Foot.L", left), ("Foot.R", right) })
                    {
                        string name = facing > 0 ? bone : bone == "Foot.L" ? "Foot.R" : "Foot.L";
                        Vector3 foot = model.transform.InverseTransformPoint(bones[name].position);
                        var wanted = new Vector3(expected.x * facing, expected.y - 0.8f, expected.z) * scale;
                        Assert.That(Vector3.Distance(foot, wanted), Is.LessThan(0.006f), $"{at} {name}: {foot:F4}（{wanted:F4} のはず）");
                    }
                    Assert.That(view.Smear.TriangleCount, Is.GreaterThan(100), $"{at}: オバケが出る");
                    Bounds smear = view.Smear.Filter.sharedMesh.bounds;
                    Assert.That(facing > 0 ? smear.max.x : -smear.min.x, Is.GreaterThan(0.8f), $"{at}: 蹴った側に出る（{smear}）");
                }
                Render(view, Airborne(0f, 0f), ++tick);
                Assert.That(view.Smear.TriangleCount, Is.Zero, "技が終わったら消える");
                foreach (HumanoidModelView.Bone bone in Bones(view))
                {
                    Assert.That(bone.Transform.localScale, Is.EqualTo(Vector3.one), bone.Transform.name + " の大きさが元に戻る");
                }
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        private static HumanoidModelView.Bone[] Bones(HumanoidModelView view)
        {
            var serialized = new SerializedObject(view);
            SerializedProperty list = serialized.FindProperty("_bones");
            var bones = new HumanoidModelView.Bone[list.arraySize];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].Transform = (Transform)list.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue;
            }
            return bones;
        }

        private static readonly AttackSlot[] Slots =
        {
            AttackSlot.Ground, AttackSlot.AirNeutral, AttackSlot.AirSide, AttackSlot.AirUp, AttackSlot.AirDown, AttackSlot.Special1, AttackSlot.Special2, AttackSlot.Super,
        };

        /// <summary>どの技でも、1 枚の絵を止めて見せ、つながずに次の絵へ切り替える。</summary>
        [Test]
        public void EveryAnimeMove_HoldsEachDrawing_AndCutsToTheNext([ValueSource(nameof(Slots))] AttackSlot slot)
        {
            HumanoidAnimator animator = NewAnimator();
            int tick = 0;
            Hold(animator, slot == AttackSlot.Ground ? Standing() : Airborne(0f, 0f), 10, ref tick);
            var last = new HumanoidPose(animator.Shown.Rotations.Length);
            var seen = new List<HumanoidMotion.Cell>();
            float hair = 0f, passed = 0f;
            int total = Mathf.Min(Config.Combat.Get(slot).TotalTicks, 40);
            CharacterState At(int ticks)
            {
                CharacterState state = Attacking(slot, ticks);
                state.Grounded = slot == AttackSlot.Ground;
                state.Velocity = slot == AttackSlot.Ground ? new NVector3(14f, 0f, 0f) : default;
                return state;
            }
            CharacterState before = At(0);
            for (int ticks = 1; ticks < total; ticks++)
            {
                CharacterState now = At(ticks);
                foreach (float alpha in new[] { 0.25f, 0.5f, 0.75f, 1f })
                {
                    last.CopyFrom(animator.Shown);
                    animator.Update(before, now, alpha, (tick + alpha) / 60.0, tick + 1, Config.Combat, Config.Skills, default);
                    float turned = 0f;
                    for (int i = 0; i < last.Rotations.Length; i++)
                    {
                        turned = Mathf.Max(turned, Quaternion.Angle(last.Rotations[i], animator.Shown.Rotations[i]));
                    }
                    Assert.That(animator.Cell, Is.Not.Null, $"{ticks - 1 + alpha}: コマ打ちの絵を見せる（{animator.Clip} {animator.OverClip}）");
                    Assert.That(turned > 1f, Is.EqualTo(animator.CellChanged), $"{ticks - 1 + alpha}: 絵が変わったコマだけ、姿勢が変わる（{turned:0.0} 度）");
                    if (animator.CellChanged)
                    {
                        seen.Add(animator.Cell);
                    }
                    hair += animator.HairStep;
                    passed += animator.Step;
                }
                tick++;
                before = now;
            }
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(4), "絵が 4 枚以上");
            Assert.That(seen.Any(c => c.Sweeps.Length > 0), Is.True, "速く動く絵には、オバケが付く");
            Assert.That(seen.Any(c => Mathf.Abs(c.Squash.x - c.Squash.y) > 0.05f), Is.True, "つぶした絵・伸ばした絵がある");
            if (slot != AttackSlot.Ground)
            {
                Assert.That(seen.Distinct().Count(), Is.EqualTo(seen.Count), "同じ絵へは戻らない");
            }
            Assert.That(hair, Is.EqualTo(passed).Within(6f), "髪は、絵が変わったときにまとめて進む");
        }

        /// <summary>アニメ調の動きは、判定のコマが、なめらかな動きと同じティックに来る。</summary>
        [Test]
        public void EveryMove_HasBothVersions_AndTheSmoothOneCanBeChosen([ValueSource(nameof(Slots))] AttackSlot slot, [Values(false, true)] bool grounded)
        {
            CharacterState state = Attacking(slot, 3);
            state.Grounded = grounded;
            MotionSettings.Anime = false;
            HumanoidAnimator smooth = Shown(state, 1);
            MotionSettings.Anime = true;
            HumanoidAnimator anime = Shown(state, 1);
            string name = smooth.OverClip.Length > 0 ? smooth.OverClip : smooth.Clip;
            Assert.That(anime.OverClip.Length > 0 ? anime.OverClip : anime.Clip, Is.EqualTo(name + HumanoidMotion.AnimeTail));
            Assert.That(smooth.Cell, Is.Null);
            Assert.That(anime.Cell, Is.Not.Null);
        }

        /// <summary>つむじ風のアニメ調: 向きは絵が決めるので、体の箱の回転を打ち消す（判定のコマでは、いつも同じ向きで蹴る）。</summary>
        [Test]
        public void TheAnimeWhirl_KeepsItsOwnTurn([Values(1, -1)] int facing)
        {
            GameObject model = Object.Instantiate(Prefab());
            var box = new GameObject("Box");
            try
            {
                model.transform.SetParent(box.transform, false);
                var view = model.GetComponent<HumanoidModelView>();
                Transform hips = BonesOf(view.Model)["Hips"];
                AttackData attack = Config.Combat.Get(AttackSlot.AirNeutral);
                int tick = 0;
                foreach (int at in new[] { 12, 13, 18, 19 })
                {
                    CharacterState state = Attacking(AttackSlot.AirNeutral, at);
                    state.Facing = facing;
                    box.transform.rotation = Quaternion.Euler(0f, BoostAuraView.SpinAngle(attack, at) * facing, 0f);
                    Render(view, state, ++tick);
                    Quaternion turned = hips.rotation;
                    box.transform.rotation = Quaternion.identity;
                    float forward = Vector3.Dot(turned * Vector3.up, Vector3.forward);
                    Assert.That(Mathf.Abs(forward), Is.LessThan(0.5f), $"{at}: 体は画面の中で傾く（奥や手前へ倒れない。{forward:0.00}）");
                }
            }
            finally
            {
                Object.DestroyImmediate(box);
            }
        }

        // ---------------------------------------------------------------- 骨

        [Test]
        public void ThePrefab_PutsTheJointsWhereTheToolPutThem([Values(1, -1)] int facing)
        {
            HumanoidMotion motion = Load();
            GameObject model = Object.Instantiate(Prefab());
            try
            {
                var view = model.GetComponent<HumanoidModelView>();
                Dictionary<string, Transform> bones = BonesOf(view.Model);
                var pose = new HumanoidPose(motion.Bones.Length);
                foreach ((string clip, float frame, (string Bone, Vector3 At)[] joints) in Reference)
                {
                    motion[clip].Sample(frame, pose);
                    if (facing < 0)
                    {
                        pose.Mirror(motion.Opposite);
                    }
                    view.Apply(pose);
                    foreach ((string bone, Vector3 at) in joints)
                    {
                        string name = facing > 0 ? bone : bone.EndsWith(".L") ? bone.Replace(".L", ".R") : bone.Replace(".R", ".L");
                        Vector3 expected = facing > 0 ? at : new Vector3(-at.x, at.y, at.z);
                        Vector3 actual = view.Model.InverseTransformPoint(bones[name].position);
                        Assert.That(Vector3.Distance(actual, expected), Is.LessThan(0.003f), $"{clip} {name}: {actual:F4}（{expected:F4} のはず）");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        // ---------------------------------------------------------------- 状態から動きを選ぶ

        private static CharacterState Standing(int facing = 1)
        {
            CharacterState state = CharacterState.Spawn(new NVector3(0f, 0.9f, 0f), facing);
            state.Grounded = true;
            return state;
        }

        private static CharacterState Airborne(float vx, float vy)
        {
            CharacterState state = Standing();
            state.Position = new NVector3(0f, 8f, 0f);
            state.Grounded = false;
            state.Velocity = new NVector3(vx, vy, 0f);
            return state;
        }

        private static CharacterState Attacking(AttackSlot slot, int ticks, bool recast = false)
        {
            CharacterState state = Airborne(0f, 0f);
            state.Action.Kind = ActionKind.Attack;
            state.Action.Attack = slot;
            state.Action.Ticks = ticks;
            state.Action.Recast = recast;
            state.Action.Duration = 60;
            state.Combat.AttackSerial = 5;
            state.Combat.SkillAim = new NVector2(1f, 0f);
            return state;
        }

        private static readonly CharacterConfig Config = CharacterPresets.StormRunner();

        // 状態 state を ticks ティック続けて見せる（時計は続きから）。
        private static void Hold(HumanoidAnimator animator, CharacterState state, int ticks, ref int tick)
        {
            for (int i = 0; i < ticks; i++)
            {
                animator.Update(state, state, 1f, ++tick / 60.0, tick, Config.Combat, Config.Skills, default);
            }
        }

        private static HumanoidAnimator Shown(CharacterState state, int ticks = 20)
        {
            HumanoidAnimator animator = NewAnimator();
            int tick = 0;
            Hold(animator, state, ticks, ref tick);
            return animator;
        }

        [Test]
        public void WaitingForLong_WarmsUp_InTurn_AndSlowly()
        {
            HumanoidAnimator animator = NewAnimator();
            CharacterState state = Standing();
            var shown = new List<string>();
            var last = new Quaternion[Load().Bones.Length];
            int tick = 0;
            float fastest = 0f;
            for (int i = 0; i < 4200; i++)
            {
                Hold(animator, state, 1, ref tick);
                if (shown.Count == 0 || shown[shown.Count - 1] != animator.Clip)
                {
                    shown.Add(animator.Clip);
                }
                for (int bone = 0; bone < last.Length; bone++)
                {
                    if (i > 0 && animator.Clip == "idle" && animator.Frame > 30f)
                    {
                        fastest = Mathf.Max(fastest, Quaternion.Angle(last[bone], animator.Shown.Rotations[bone]));
                    }
                    last[bone] = animator.Shown.Rotations[bone];
                }
            }
            Assert.That(shown, Is.EqualTo(new[] { "idle", "rest", "idle", "rest2", "idle", "rest3", "idle", "rest", "idle" }.Take(shown.Count)));
            Assert.That(shown, Has.Count.GreaterThanOrEqualTo(7));
            Assert.That(fastest, Is.LessThan(0.5f), "待っている間は、呼吸と体重の移し替えだけ（1 コマに回る角度）");

            // 準備運動の途中でも、走り出せばすぐに走る。
            while (animator.Clip == "idle")
            {
                Hold(animator, state, 1, ref tick);
            }
            state.Velocity = new NVector3(9.5f, 0f, 0f);
            Hold(animator, state, 3, ref tick);
            Assert.That(animator.Clip, Is.EqualTo("run"));
        }

        [Test]
        public void States_ChooseTheirMotion()
        {
            Assert.That(Shown(Standing()).Clip, Is.EqualTo("idle"));
            CharacterState run = Standing();
            run.Velocity = new NVector3(9.5f, 0f, 0f);
            Assert.That(Shown(run).Clip, Is.EqualTo("run"));
            Assert.That(Shown(Airborne(3f, 5f)).Clip, Is.EqualTo("air"));

            CharacterState wall = Airborne(0f, -1f);
            wall.WallSide = 1;
            wall.Facing = -1;
            Assert.That(Shown(wall).Clip, Is.EqualTo("wall"));
            CharacterState ladder = Airborne(0f, 0f);
            ladder.OnLadder = true;
            Assert.That(Shown(ladder).Clip, Is.EqualTo("climb"));

            CharacterState guard = Standing();
            guard.Action.Kind = ActionKind.Guard;
            Assert.That(Shown(guard).Clip, Is.EqualTo("guard"));

            CharacterState wire = Airborne(5f, 0f);
            wire.Wire.Phase = WirePhase.Attached;
            wire.Wire.Anchor = new NVector3(4f, 14f, 0f);
            HumanoidAnimator hanging = Shown(wire);
            Assert.That(hanging.Clip, Is.EqualTo("hang"));
            Assert.That(hanging.HoldsWire, Is.True);
            Assert.That(Vector2.Angle(hanging.WireDirection, new Vector2(4f - wire.Position.X, 14f - wire.Position.Y)), Is.LessThan(8f), "ワイヤーの向きは接続点の方");

            CharacterState stunned = Standing();
            stunned.Combat.StunTicksLeft = 30;
            Assert.That(Shown(stunned).Clip, Is.EqualTo("stun"));
        }

        [Test]
        public void Hurt_FreezesThenFlies_TheWayItWasHit([Values(true, false)] bool fromFront)
        {
            CharacterState state = Airborne(fromFront ? -10f : 10f, 6f);
            state.Action.Kind = ActionKind.Hitstun;
            state.Combat.HitstopTicksLeft = 8;
            HumanoidAnimator animator = NewAnimator();
            int tick = 0;
            Hold(animator, Airborne(0f, 0f), 10, ref tick);
            Hold(animator, state, 4, ref tick);
            Assert.That(animator.Clip, Is.EqualTo("hit"));
            Assert.That(Mathf.Abs(animator.Shake.y), Is.GreaterThan(0.005f), "空中で受けたら縦に震える");
            state.Combat.HitstopTicksLeft = 0;
            Hold(animator, state, 6, ref tick);
            Assert.That(animator.Clip, Is.EqualTo(fromFront ? "fly" : "flyf"));
        }

        [Test]
        public void Throwing_WhileRunning_KeepsTheLegsRunning()
        {
            CharacterState run = Standing();
            run.Velocity = new NVector3(9.5f, 0f, 0f);
            HumanoidAnimator animator = NewAnimator();
            int tick = 0;
            Hold(animator, run, 30, ref tick);
            CharacterState cloak = Attacking(AttackSlot.Special1, 1);
            cloak.Grounded = true;
            cloak.Velocity = run.Velocity;
            Hold(animator, cloak, 6, ref tick);
            Assert.That(animator.Clip, Is.EqualTo("run"));
            Assert.That(animator.OverClip, Is.EqualTo("cloak_anime"));
        }

        /// <summary>照準の方向に出すアイテムは、狙っている間は構え、出したら投げる。自分に使うアイテムは掲げる。</summary>
        [Test]
        public void Items_AreAimedAndThrown_OrRaised()
        {
            CharacterState state = Standing();
            state.Items.Set(0, ItemId.GrappleBomb);
            state.Items.Set(1, ItemId.BubbleBarrier);
            HumanoidAnimator animator = NewAnimator();
            int tick = 0;
            Hold(animator, state, 10, ref tick);
            Assert.That(animator.OverClip, Is.Empty);
            state.Items.Armed = 1;
            state.Items.ActAim = new NVector2(-0.8f, 0.6f);
            Hold(animator, state, 5, ref tick);
            Assert.That(animator.OverClip, Is.EqualTo("aim"));
            Assert.That(animator.Facing, Is.EqualTo(-1), "後ろを狙ったら振り向く");
            state.Items.Armed = 0;
            state.Items.UseCount++;
            state.Items.LastUsed = (byte)ItemId.GrappleBomb;
            Hold(animator, state, 3, ref tick);
            Assert.That(animator.OverClip, Is.EqualTo("throw"));
            Hold(animator, state, 40, ref tick);
            Assert.That(animator.OverClip, Is.Empty, "投げ終わったら、元の動きに戻る");
            state.Items.UseCount++;
            state.Items.LastUsed = (byte)ItemId.BubbleBarrier;
            Hold(animator, state, 3, ref tick);
            Assert.That(animator.OverClip, Is.EqualTo("item"));
            Assert.That(animator.Facing, Is.EqualTo(1), "自分に使うアイテムでは振り向かない");
        }

        // ---------------------------------------------------------------- 攻撃のコマ

        [Test]
        public void FullAttacks_AreFullyExtended_ExactlyWhenTheHitStarts(
            [Values(AttackSlot.AirNeutral, AttackSlot.AirSide, AttackSlot.AirUp, AttackSlot.AirDown)] AttackSlot slot)
        {
            HumanoidMotion motion = Load();
            AttackData attack = Config.Combat.Get(slot);
            HumanoidAnimator animator = Shown(Attacking(slot, attack.FirstHitTick), 1);
            Assert.That(motion[animator.Clip].TryGetMark("a", out float strike), Is.True);
            Assert.That(animator.Frame, Is.EqualTo(strike).Within(0.01f), "判定が出る瞬間に、伸びきった姿勢になる");
            animator = Shown(Attacking(slot, attack.TotalTicks), 1);
            Assert.That(motion[animator.Clip].TryGetMark("c", out float end), Is.True);
            Assert.That(animator.Frame, Is.EqualTo(end).Within(0.01f), "技が終わる瞬間に、動きも終わる");
        }

        [Test]
        public void TheKoAttack_WaitsBeforeTheKick_WhileCharging()
        {
            HumanoidMotion motion = Load();
            HumanoidAnimator animator = Shown(Attacking(AttackSlot.AirDown, Config.Combat.KoChargeTick()), 1);
            Assert.That(motion[animator.Clip].TryGetMark("hold", out float hold), Is.True);
            Assert.That(animator.Frame, Is.EqualTo(hold).Within(0.01f));
            Assert.That(animator.Cell.Sweeps, Is.Empty, "ためている間は、丸まった絵のまま");
        }

        [Test]
        public void TheAttacker_StopsCompletely_DuringHitstop()
        {
            CharacterState attack = Attacking(AttackSlot.AirSide, 7);
            HumanoidAnimator animator = NewAnimator();
            int tick = 0;
            Hold(animator, attack, 6, ref tick);
            attack.Combat.HitstopTicksLeft = 8;
            Hold(animator, attack, 1, ref tick);
            var before = new HumanoidPose(animator.Shown.Rotations.Length);
            before.CopyFrom(animator.Shown);
            Hold(animator, attack, 6, ref tick);
            for (int i = 0; i < before.Rotations.Length; i++)
            {
                Assert.That(Quaternion.Angle(before.Rotations[i], animator.Shown.Rotations[i]), Is.LessThan(0.01f));
            }
            Assert.That(animator.Step, Is.Zero, "髪も止まる");
        }

        [Test]
        public void ThePausedClock_KeepsThePose_AndAJump_Snaps()
        {
            HumanoidAnimator animator = NewAnimator();
            int tick = 0;
            Hold(animator, Standing(), 40, ref tick);
            CharacterState state = Standing();
            float frame = animator.Frame;
            animator.Update(state, state, 1f, tick / 60.0, tick, Config.Combat, Config.Skills, default);
            Assert.That(animator.Frame, Is.EqualTo(frame), "時計が止まっていれば動かない");
            Assert.That(animator.Snapped, Is.False);
            animator.Update(state, state, 1f, tick / 60.0 + 5.0, tick + 300, Config.Combat, Config.Skills, default);
            Assert.That(animator.Snapped, Is.True, "リプレイで場面を移ったら、つながずに切り替える");
        }

        // ---------------------------------------------------------------- 本物のシミュレーション

        /// <summary>でたらめな入力で長く動かしても、姿勢が壊れない（骨の回転と腰の位置がいつも有効な値）。1 コマで飛ぶ角度も大きすぎない。</summary>
        [Test]
        public void RandomPlay_NeverBreaksThePose([Values(1, 2, 3)] int seed)
        {
            var random = new System.Random(seed);
            // 床・左右の壁・浮いた足場。
            BoxTerrain terrain = new BoxTerrain().AddBox(-30f, -2f, 30f, 0f).AddBox(-32f, -2f, -30f, 22f).AddBox(30f, -2f, 32f, 22f).AddBox(-5f, 8.5f, 5f, 9.5f);
            var world = new SimWorld(terrain);
            world.AddCharacter(Config, new NVector3(-4f, 1f, 0f), 1);
            world.AddCharacter(Config, new NVector3(4f, 1f, 0f), -1);
            HumanoidAnimator[] animators = { NewAnimator(), NewAnimator() };
            var inputs = new PlayerInput[2];
            var seen = new HashSet<string>();
            for (int tick = 0; tick < 3600; tick++)
            {
                CharacterState[] before = { world.GetState(0), world.GetState(1) };
                for (int i = 0; i < 2; i++)
                {
                    if (tick % 7 == i * 3)
                    {
                        var buttons = InputButtons.None;
                        foreach (InputButtons button in new[] { InputButtons.Jump, InputButtons.Wire, InputButtons.Attack, InputButtons.Guard, InputButtons.Special1, InputButtons.Special2, InputButtons.Super })
                        {
                            if (random.NextDouble() < (button == InputButtons.Attack || button == InputButtons.Jump || button == InputButtons.Wire ? 0.35 : 0.08))
                            {
                                buttons |= button;
                            }
                        }
                        inputs[i] = PlayerInput.FromAxes(random.Next(3) - 1, random.Next(3) - 1, buttons)
                            .WithAim(new NVector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.2f));
                    }
                }
                if (tick % 600 == 0)
                {
                    CharacterState full = world.GetState(0);
                    full.Combat.Gauge = CombatTuning.MaxGauge;
                    world.SetState(0, full);
                }
                if (tick % 240 == 120)
                {
                    // 離れたままだと一度も当たらないことがあるので、ときどき 1 人をもう 1 人と同じ所へ寄せる（そこなら地形に埋まらない）。
                    CharacterState near = world.GetState(1);
                    near.Position = world.GetState(0).Position;
                    world.SetState(1, near);
                }
                world.Step(inputs);
                for (int i = 0; i < 2; i++)
                {
                    animators[i].Update(before[i], world.GetState(i), 0.5f, (world.Tick - 0.5) / 60.0, world.Tick, Config.Combat, Config.Skills, default);
                    seen.Add(animators[i].Clip);
                    seen.Add(animators[i].OverClip);
                    HumanoidPose shown = animators[i].Shown;
                    Assert.That(shown.Hips.magnitude, Is.LessThan(1.5f), $"{tick}: {animators[i].Clip}");
                    foreach (Quaternion q in shown.Rotations)
                    {
                        float length = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                        Assert.That(length, Is.EqualTo(1f).Within(0.01f), $"{tick}: {animators[i].Clip} {animators[i].OverClip}");
                    }
                }
            }
            foreach (string clip in new[] { "run", "air", "gale_anime", "whirl_anime", "dash_anime", "hang", "hit", "guard" })
            {
                Assert.That(seen, Does.Contain(clip), "一度も出ていない動きがある（台本を見直す）");
            }
        }

        /// <summary>試合の間、描くたびにメモリを確保しない（確保すると、片付けのときに画面が止まる）。8 人が別々の動きをしたときの時間も書き出す。</summary>
        [Test]
        public void Rendering_AllocatesNothing()
        {
            const int People = 8;
            const int Frames = 600;
            var models = new HumanoidModelView[People];
            var world = new SimWorld(new BoxTerrain().AddBox(-30f, -2f, 30f, 0f).AddBox(-5f, 8.5f, 5f, 9.5f));
            var random = new System.Random(5);
            try
            {
                for (int i = 0; i < People; i++)
                {
                    models[i] = Object.Instantiate(Prefab()).GetComponent<HumanoidModelView>();
                    world.AddCharacter(Config, new NVector3(i * 3f - 10f, 1f, 0f), 1);
                }
                var inputs = new PlayerInput[People];
                var before = new CharacterState[People];
                var clock = new System.Diagnostics.Stopwatch();
                Recorder memory = Recorder.Get("GC.Alloc");
                memory.enabled = false;
                memory.FilterToCurrentThread();
                memory.enabled = true;
                byte[] probe = new byte[64];
                memory.enabled = false;
                Assert.That(memory.sampleBlockCount, Is.GreaterThan(0), $"確保を数えられていない（{probe.Length}）");
                int allocated = 0;
                double worst = 0;
                for (int frame = 0; frame < Frames; frame++)
                {
                    for (int i = 0; i < People; i++)
                    {
                        before[i] = world.GetState(i);
                        if (random.Next(9) == 0)
                        {
                            var buttons = (InputButtons)0;
                            foreach (InputButtons button in new[] { InputButtons.Jump, InputButtons.Wire, InputButtons.Attack })
                            {
                                buttons |= random.Next(3) == 0 ? button : 0;
                            }
                            inputs[i] = PlayerInput.FromAxes(random.Next(3) - 1, random.Next(3) - 1, buttons).WithAim(new NVector2((float)random.NextDouble() - 0.5f, 0.6f));
                        }
                    }
                    world.Step(inputs);
                    double start = clock.Elapsed.TotalMilliseconds;
                    memory.enabled = true;
                    clock.Start();
                    for (int i = 0; i < People; i++)
                    {
                        CharacterState state = world.GetState(i);
                        models[i].transform.position = new Vector3(state.Position.X, state.Position.Y, 0f);
                        models[i].SetMoment(new CharacterMoment { Previous = before[i], Alpha = 1f, Tick = world.Tick });
                        models[i].Render(state, Config.Combat, Config.Skills, 0f, Color.clear);
                    }
                    clock.Stop();
                    memory.enabled = false;
                    if (frame >= 60)                // 始めのうちは、使い回す物を作る
                    {
                        if (memory.sampleBlockCount > 0)
                        {
                            TestContext.WriteLine($"{frame} フレーム目に {memory.sampleBlockCount} 回: {string.Join("・", Array.ConvertAll(models, model => $"{model.Animator.Clip} {model.Animator.Frame:0.0}"))}");
                        }
                        allocated += memory.sampleBlockCount;
                        worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds - start);
                    }
                }
                TestContext.WriteLine($"{People} 人の姿勢・髪・表情: 1 フレーム平均 {clock.Elapsed.TotalMilliseconds / Frames:0.000} ms、最大 {worst:0.000} ms");
                Assert.That(allocated, Is.Zero);
            }
            finally
            {
                foreach (HumanoidModelView model in models)
                {
                    if (model != null)
                    {
                        Object.DestroyImmediate(model.gameObject);
                    }
                }
            }
        }

        // ---------------------------------------------------------------- 髪

        [Test]
        public void TheHair_RestsWhenStanding_AndStreamsBackWhenRunning()
        {
            GameObject model = Object.Instantiate(Prefab());
            try
            {
                var view = model.GetComponent<HumanoidModelView>();
                Dictionary<string, Transform> bones = BonesOf(view.Model);
                var pose = new HumanoidPose(Load().Bones.Length);
                pose.Reset();
                view.Apply(pose);
                HairSway hair = view.Hair;
                hair.Apply(Vector3.zero, Vector3.zero, 0f, true);
                Vector3 rest = bones["Ponytail5"].position;
                for (int i = 0; i < 180; i++)
                {
                    hair.Apply(Vector3.zero, Vector3.zero, 1f, false);
                }
                Assert.That(Vector3.Distance(bones["Ponytail5"].position, rest), Is.LessThan(0.08f), "立っているだけなら、元の形の近くにある");
                for (int i = 0; i < 60; i++)
                {
                    hair.Apply(Vector3.zero, view.Model.forward * 9.5f, 1f, false);
                }
                Assert.That(Vector3.Dot(bones["Ponytail5"].position - rest, view.Model.forward), Is.LessThan(-0.05f), "走ると後ろへ流れる");
                for (int i = 0; i < 60; i++)
                {
                    hair.Apply(Vector3.zero, view.Model.forward * -16f, 1f, false);
                    Vector3 tip = view.Model.InverseTransformPoint(bones["Ponytail5"].position) - view.Model.InverseTransformPoint(bones["Head"].position);
                    Assert.That(tip.z, Is.LessThan(0.05f), "後ろへ吹き飛んでも、後ろ髪が顔の前へ回り込まない");
                }
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }
    }
}
