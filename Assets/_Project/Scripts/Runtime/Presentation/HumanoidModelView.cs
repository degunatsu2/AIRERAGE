using System;
using System.Collections.Generic;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Core.Wire;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.Presentation.Vfx;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 人型のキャラクターの 3D モデルを試合で動かす（docs/27 12 章）。姿勢は HumanoidAnimator が状態から決め、ここでは骨・髪・表情・色に当てるだけ。
    /// 動き・技の割り当て・揺れる髪・色を替える部品はデータで持つので、キャラクターごとのコードは要らない。プレハブはエディタのビルダーが作る。
    /// 前後の構成: このオブジェクト（体の真ん中）→ _pose（画面の中の回転）→ _model（足もと。向きと大きさ）→ 骨。
    /// </summary>
    public sealed class HumanoidModelView : CharacterModelView
    {
        /// <summary>
        /// 骨 1 本。動きのデータの回転（モデルの軸で、元の姿勢からの差）R を、骨の回転 Before * R * After にする。
        /// Before と After は元の姿勢から決まる値（ビルダーが計算する）。
        /// </summary>
        [Serializable]
        public struct Bone
        {
            public Transform Transform;
            public Quaternion Before;
            public Quaternion After;
        }

        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int OwnerColorId = Shader.PropertyToID("_OwnerColor");
        private static readonly int OwnerPixelsId = Shader.PropertyToID("_OwnerPixels");
        private static readonly int OutlinePixelsId = Shader.PropertyToID("_OutlinePixels");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int RecolorId = Shader.PropertyToID("_Recolor");
        private static readonly int ZoneRolesId = Shader.PropertyToID("_ZoneRoles");
        private static readonly int ZoneTurnId = Shader.PropertyToID("_ZoneTurn");
        private static readonly int[] ZoneFromIds = Ids("_ZoneFrom");
        private static readonly int[] ZoneToIds = Ids("_ZoneTo");
        private static readonly int[] ShadeToIds = Ids("_ShadeTo");

        // まばたき（コマ）: 閉じる・閉じている・開く。次のまばたきまでは 2〜5 秒。
        private const float BlinkClose = 3f;
        private const float BlinkHold = 2f;
        private const float BlinkOpen = 5f;
        private const float FaceFrames = 4f;                // 表情が変わりきるまでのコマ
        private const float HandOver = 0.12f;               // ワイヤーを持つ手が移る間の、手と手の差（m）

        // 試合の画面は遠いので、輪郭線を少し太くする（画面のピクセル）。だれのキャラクターかを示す色の縁は、画面の高さが 1080 のときのピクセル。
        private const float LinePixels = 1.1f;
        private const float OwnerPixels = 2f;

        [SerializeField] private HumanoidMotionAsset _motion;
        [SerializeField] private HumanoidMove[] _moves = Array.Empty<HumanoidMove>();
        [SerializeField] private Transform _pose;
        [SerializeField] private Transform _model;
        [Tooltip("動きのデータの骨の順（HumanoidMotion.Bones）")]
        [SerializeField] private Bone[] _bones = Array.Empty<Bone>();
        [Tooltip("腰の元の位置（親から見た）と、モデルの軸の移動を親の軸へ直す回転・倍率")]
        [SerializeField] private Vector3 _hipsRest;
        [SerializeField] private Quaternion _hipsTurn = Quaternion.identity;
        [SerializeField] private float _hipsScale = 1f;
        [SerializeField] private HelperBoneFollow _helpers;
        [SerializeField] private HairSway _hair = new HairSway();
        [Tooltip("アニメ調の動きで、速く振った手足が残す絵")]
        [SerializeField] private LimbSmear _smear = new LimbSmear();
        [Tooltip("身に付けたストックホルダー（なければ空）")]
        [SerializeField] private StockHolderView _holder;
        [Tooltip("ワイヤーを握る所（手の骨と、手のひらまでのずれ。[0] = 左手、[1] = 右手）")]
        [SerializeField] private Transform[] _hands = Array.Empty<Transform>();
        [SerializeField] private Vector3[] _palms = Array.Empty<Vector3>();
        [Tooltip("足の骨と、かかとの後ろまでのずれ、かかとの向き（骨の軸。[0] = 左足、[1] = 右足）")]
        [SerializeField] private Transform[] _feet = Array.Empty<Transform>();
        [SerializeField] private Vector3[] _heels = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] _heelwards = Array.Empty<Vector3>();

        private HumanoidAnimator _animator;
        private Vector3[] _along;           // 骨の先の向き（骨の軸で、いちばん近い軸。先の骨がなければ 0）
        private bool _resized;
        private Renderer[] _renderers;
        private Surface[] _surfaces;
        private MaterialPropertyBlock _block;
        private Shape[] _shapes;
        private Color _owner = Color.clear;
        private Color _flash = Color.clear;
        private int _palette;
        private bool _colorsChanged = true;
        private CharacterMoment _moment;
        private double _clock;
        private int _ticks;
        private float _blinkAt = 90f;
        private float _blinkTime;
        private uint _random = 0x9E3779B9;

        // 部品の材質 1 つ。Roles は、塗り分けの絵の R・G・B・A の役（ColorRole。-1 なら替えない）。
        private struct Surface
        {
            public Renderer Renderer;
            public int Index;
            public Material Material;
            public int[] Roles;
        }

        // 表情の形 1 つ（同じ名前の形を持つ部品は、まとめて動かす）。
        private sealed class Shape
        {
            public string Name;
            public List<KeyValuePair<SkinnedMeshRenderer, int>> Parts = new List<KeyValuePair<SkinnedMeshRenderer, int>>();
            public float Now;
            public float Sent = -1f;
            public float Target;
        }

        public override bool HandlesSweep => false;

        /// <summary>姿勢を決めている部分（テストとデバッグに使う）。</summary>
        public HumanoidAnimator Animator
        {
            get
            {
                Prepare();
                return _animator;
            }
        }

        public HairSway Hair => _hair;
        public LimbSmear Smear => _smear;
        public Transform Model => _model;
        public HumanoidMove[] Moves => _moves;
        public StockHolderView Holder => _holder;

        /// <summary>今の色違い（CharacterPalettes の番号）。</summary>
        public int Palette => _palette;

        /// <summary>ストックホルダーのコアの色（魔法陣・ワイヤー・ガードの光も同じ色にする）。</summary>
        public override Color CoreColor => CharacterLooks.Of(_palette)[ColorRole.Core];

        /// <summary>部品をつなぐ（エディタのビルダーが呼ぶ）。</summary>
        public void Configure(HumanoidMotionAsset motion, HumanoidMove[] moves, Transform pose, Transform model, Bone[] bones, Transform hips, HelperBoneFollow helpers,
            StockHolderView holder, Transform[] hands, Vector3[] palms, Transform[] feet, Vector3[] heels, Vector3[] heelwards)
        {
            _motion = motion;
            _moves = moves;
            _pose = pose;
            _model = model;
            _bones = bones;
            _helpers = helpers;
            _holder = holder;
            _hands = hands;
            _palms = palms;
            _feet = feet;
            _heels = heels;
            _heelwards = heelwards;
            _hipsRest = hips.localPosition;
            _hipsTurn = Quaternion.Inverse(hips.parent.rotation) * model.rotation;
            _hipsScale = model.lossyScale.x / hips.parent.lossyScale.x;
            _animator = null;
        }

        public override void Paint(int palette)
        {
            palette = CharacterPalettes.Clamp(palette);
            _colorsChanged |= palette != _palette;
            _palette = palette;
        }

        public override void SetOwnerColor(Color color)
        {
            _colorsChanged |= color != _owner;
            _owner = color;
        }

        public override void SetMoment(in CharacterMoment moment)
        {
            _moment = moment;
        }

        /// <summary>手のひらの高さの高い方（世界の座標。手を上げた姿勢で、絵の枠を合わせるのに使う）。</summary>
        public float TopOfHands
        {
            get
            {
                float top = float.NegativeInfinity;
                for (int i = 0; i < _hands.Length; i++)
                {
                    top = Mathf.Max(top, _hands[i].TransformPoint(_palms[i]).y);
                }
                return top;
            }
        }

        public override bool TryGetCore(out Vector3 point, out float charge)
        {
            point = _holder != null ? _holder.transform.position : default;
            charge = _holder != null ? _holder.Charge : 0f;
            return _holder != null;
        }

        public override bool TryGetWireHand(out Vector3 point)
        {
            if (_animator == null || !_animator.HoldsWire || _hands.Length < 2)
            {
                point = default;
                return false;
            }
            // ワイヤーの先に近い方の手から出る。両手で握り替えている間は、手から手へなめらかに移る。
            Vector3 left = _hands[0].TransformPoint(_palms[0]);
            Vector3 right = _hands[1].TransformPoint(_palms[1]);
            float lead = Vector2.Dot(right - left, _animator.WireDirection);
            point = Vector3.Lerp(left, right, Mathf.SmoothStep(0f, 1f, 0.5f + lead * 0.5f / HandOver));
            return true;
        }

        public override bool TryGetFeet(FootPose[] feet)
        {
            if (_feet.Length < 2)
            {
                return false;
            }
            for (int i = 0; i < 2; i++)
            {
                // 足の骨の親はすねの骨、その親はももの骨。外側は、もう片方のももの付け根から離れる向き（脚が交わっても入れ替わらない）。
                Transform knee = _feet[i].parent;
                feet[i] = FootPose.Of(_feet[i].TransformPoint(_heels[i]), _feet[i].TransformDirection(_heelwards[i]), knee.position - _feet[i].position,
                    knee.parent.position - _feet[1 - i].parent.parent.position);
            }
            return true;
        }

        public override void Render(in CharacterState state, CombatTuning combat, SkillTuning skills, float sweepDegrees, Color flash)
        {
            Prepare();
            if (state.Combat.IsWaitingToRespawn)
            {
                _animator.Reset();
            }
            // 見せる時刻は試合のティックから作る（一時停止・スロー・早送りに合う）。ティックが分からないときは、流れた時間で進める。
            bool ticking = _moment.Tick >= 0;
            float alpha = ticking ? _moment.Alpha : 1f;
            _clock = ticking ? (_moment.Tick - 1 + (double)alpha) * SimTime.DeltaTime : _clock + Time.deltaTime;
            _ticks = ticking ? _moment.Tick : _ticks + 1;
            CharacterState previous = ticking ? _moment.Previous : state;
            _animator.Update(previous, state, alpha, _clock, _ticks, combat, skills, new HumanoidSurroundings { InCoil = _moment.InCoil, Drift = _moment.Drift });

            if (_holder != null)
            {
                // ワイヤーかガードを出している間と、R（キャッスルインジエアー）の間は、コアが光る（ユーザーの要望、2026-12-25）。すぐに光り、離すと 0.3 秒で戻る。
                bool resonating = state.Wire.Phase == WirePhase.Firing || state.Wire.Phase == WirePhase.Attached || state.Wire.Phase == WirePhase.Retracting
                    || state.Action.Kind == ActionKind.Guard || state.Combat.SkyBoostTicksLeft > 0;
                _holder.Charge = Mathf.MoveTowards(_holder.Charge, resonating ? 1f : 0f, _animator.Step / 60f * (resonating ? 12f : 3.3f));
            }
            Show(SpinOf(previous, state, alpha, combat), Vector3.Lerp(previous.Velocity.ToUnity(), state.Velocity.ToUnity(), alpha), flash);
        }

        /// <summary>この名前の動きがあるか（キャラクター選択の、決めたときの動きなど）。</summary>
        public bool HasClip(string clip) => _motion != null && _motion.Motion.Has(clip);

        /// <summary>動きの長さ（コマ）。</summary>
        public float LengthOf(string clip) => _motion.Motion[clip].Length;

        /// <summary>動きを作ったときの、体の正面をカメラの側へ向けた角度（度。90 = 正面）。</summary>
        public float TurnOf(string clip) => _motion.Motion[clip].Turn;

        /// <summary>試合の外で、決めた動きを見せる（HumanoidAnimator.Present と同じ。turn は体の正面をカメラの側へ向ける角度）。</summary>
        public void Present(string clip, float frame, float turn, float step, bool starts, float easeFrames, Color flash)
        {
            Prepare();
            _animator.Present(clip, frame, 90f + turn, step, starts, easeFrames);
            Show(0f, Vector3.zero, flash);
        }

        // 決まった姿勢を、骨・髪・表情・色に当てる。
        private void Show(float spin, Vector3 velocity, Color flash)
        {
            HumanoidPose pose = _animator.Shown;
            _pose.localPosition = _animator.Shake;
            _pose.localRotation = Quaternion.Euler(0f, spin, 0f) * Quaternion.Euler(0f, 0f, pose.Roll);
            _model.localRotation = Quaternion.Euler(0f, _animator.Yaw, 0f);
            Apply(pose);
            HumanoidMotion.Cell cell = _animator.Cell;
            if (_animator.CellChanged)
            {
                Resize(cell);
                if (cell != null)
                {
                    _smear.Draw(cell, _animator.Facing, _palette);
                }
                else
                {
                    _smear.Clear();
                }
            }
            _hair.Apply(transform.position, velocity, _animator.HairStep, _animator.Snapped);
            RenderFace(_animator.Face, _animator.Step, _animator.Snapped || cell != null);
            RenderColors(flash);
        }

        // コマ打ちの絵 cell の、体のつぶしと骨の伸び縮み（null なら元に戻す）。伸ばした骨の先の骨も、一緒に伸びる（kit/motion.py の matrices と同じ）。
        private void Resize(HumanoidMotion.Cell cell)
        {
            if (_resized)
            {
                foreach (Bone bone in _bones)
                {
                    bone.Transform.localScale = Vector3.one;
                }
                _pose.localScale = Vector3.one;
                _resized = false;
            }
            if (cell == null)
            {
                return;
            }
            _resized = true;
            _pose.localScale = new Vector3(cell.Squash.x, cell.Squash.y, 1f);
            foreach (HumanoidMotion.Size size in cell.Sizes)
            {
                int i = _animator.Facing > 0 ? size.Bone : _motion.Motion.Opposite[size.Bone];
                Vector3 along = _along[i];
                _bones[i].Transform.localScale = along == Vector3.zero ? Vector3.one * size.Along : Vector3.one * size.Thick + along * (size.Along - size.Thick);
            }
        }

        /// <summary>姿勢を骨に当てる（髪は HairSway が動かす）。</summary>
        public void Apply(HumanoidPose pose)
        {
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].Transform.localRotation = _bones[i].Before * pose.Rotations[i] * _bones[i].After;
            }
            _bones[0].Transform.localPosition = _hipsRest + _hipsTurn * pose.Hips * _hipsScale;
            if (_helpers != null)
            {
                _helpers.Apply();
            }
        }

        // 回る技（判定ごとに 1 回転）は、体の箱がティックごとに回る。間の角度をここで足して、なめらかに見せる。
        // アニメ調の動きは、向きも 1 枚ずつ絵で決めてあるので、箱の回転を打ち消す。
        private float SpinOf(in CharacterState previous, in CharacterState state, float alpha, CombatTuning combat)
        {
            if (state.Action.Kind == ActionKind.Attack && _animator.Cell != null)
            {
                AttackData drawn = combat.Get(state.Action.Attack);
                return drawn.SpinPerHit ? -BoostAuraView.SpinAngle(drawn, state.Action.Ticks) * state.Facing : 0f;
            }
            if (state.Action.Kind != ActionKind.Attack || previous.Action.Kind != ActionKind.Attack || previous.Combat.AttackSerial != state.Combat.AttackSerial
                || state.Combat.HitstopTicksLeft > 0)
            {
                return 0f;
            }
            AttackData attack = combat.Get(state.Action.Attack);
            if (!attack.SpinPerHit)
            {
                return 0f;
            }
            float shown = BoostAuraView.SpinAngle(attack, Mathf.Lerp(previous.Action.Ticks, state.Action.Ticks, alpha));
            return (shown - BoostAuraView.SpinAngle(attack, state.Action.Ticks)) * state.Facing;
        }

        private void Awake()
        {
            Prepare();
        }

        private void OnEnable()
        {
            _animator?.Reset();
            _colorsChanged = true;
        }

        private void OnDestroy()
        {
            _smear.Destroy();
        }

        private void Prepare()
        {
            if (_animator != null)
            {
                return;
            }
            HumanoidMotion motion = _motion.Motion;
            if (_bones.Length != motion.Bones.Length)
            {
                throw new InvalidOperationException($"{name}: 骨の数 {_bones.Length} が、動きのデータの {motion.Bones.Length} と違う（プレハブを作り直す）");
            }
            _animator = new HumanoidAnimator(motion, _moves, _model.localScale.x);
            _along = new Vector3[_bones.Length];
            for (int i = 0; i < _along.Length; i++)
            {
                _along[i] = AlongOf(motion.Bones, i);
            }
            if (motion.HasAnime)
            {
                _smear.Prepare(_palette);
            }
            // ストックホルダーと、それに合わせて光る線は、色の決め方（StockHolderView）が別なので、ここでは塗らない。
            var renderers = new List<Renderer>();
            var surfaces = new List<Surface>();
            foreach (Renderer renderer in _model.GetComponentsInChildren<Renderer>(true))
            {
                if (_holder != null && (renderer.transform.IsChildOf(_holder.transform) || _holder.Paints(renderer)))
                {
                    continue;
                }
                renderers.Add(renderer);
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Vector4 roles = materials[i] != null && materials[i].HasProperty(ZoneRolesId) ? materials[i].GetVector(ZoneRolesId) : -Vector4.one;
                    surfaces.Add(new Surface
                    {
                        Renderer = renderer, Index = i, Material = materials[i],
                        Roles = new[] { Mathf.RoundToInt(roles.x), Mathf.RoundToInt(roles.y), Mathf.RoundToInt(roles.z), Mathf.RoundToInt(roles.w) },
                    });
                }
            }
            _renderers = renderers.ToArray();
            _surfaces = surfaces.ToArray();
            _block = new MaterialPropertyBlock();
            var shapes = new Dictionary<string, Shape>(StringComparer.Ordinal);
            foreach (Renderer renderer in _renderers)
            {
                if (!(renderer is SkinnedMeshRenderer skin) || skin.sharedMesh == null)
                {
                    continue;
                }
                for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                {
                    string shape = skin.sharedMesh.GetBlendShapeName(i);
                    if (!shapes.TryGetValue(shape, out Shape found))
                    {
                        found = new Shape { Name = shape };
                        shapes.Add(shape, found);
                    }
                    found.Parts.Add(new KeyValuePair<SkinnedMeshRenderer, int>(skin, i));
                }
            }
            _shapes = new Shape[shapes.Count];
            shapes.Values.CopyTo(_shapes, 0);
            // 同じキャラクターが並んでも、まばたきがそろわないようにする。
            _random ^= (uint)GetInstanceID() * 2654435761u;
        }

        // 腕と脚の骨の、先の骨への向き（骨の軸のうち、いちばん近いもの）。ほかの骨は 0（伸ばすときは全体の大きさ）。
        private Vector3 AlongOf(string[] names, int bone)
        {
            string name = names[bone];
            string side = name.Substring(Mathf.Max(0, name.Length - 2));
            string next = name.StartsWith("UpperLeg", StringComparison.Ordinal) ? "LowerLeg" + side
                : name.StartsWith("LowerLeg", StringComparison.Ordinal) ? "Foot" + side
                : name.StartsWith("UpperArm", StringComparison.Ordinal) ? "LowerArm" + side
                : name.StartsWith("LowerArm", StringComparison.Ordinal) ? "Hand" + side : null;
            int found = next == null ? -1 : Array.IndexOf(names, next);
            if (found < 0)
            {
                return Vector3.zero;
            }
            Vector3 to = _bones[found].Transform.localPosition;
            var size = new Vector3(Mathf.Abs(to.x), Mathf.Abs(to.y), Mathf.Abs(to.z));
            return size.x > size.y && size.x > size.z ? Vector3.right : size.y > size.z ? Vector3.up : Vector3.forward;
        }

        // ---------------------------------------------------------------- 表情

        private void RenderFace(HumanoidMotion.Face face, float step, bool snap)
        {
            float blink = Blink(step);
            float reach = snap ? 1f : step / FaceFrames;
            foreach (Shape shape in _shapes)
            {
                shape.Target = 0f;
                if (face != null)
                {
                    foreach (KeyValuePair<string, float> part in face.Shapes)
                    {
                        if (part.Key == shape.Name)
                        {
                            shape.Target = part.Value;
                        }
                    }
                }
                shape.Now = Mathf.MoveTowards(shape.Now, shape.Target, reach);
                float weight = shape.Name.StartsWith("Blink", StringComparison.Ordinal) ? Mathf.Max(shape.Now, blink) : shape.Now;
                if (Mathf.Abs(weight - shape.Sent) < 0.005f)
                {
                    continue;
                }
                shape.Sent = weight;
                foreach (KeyValuePair<SkinnedMeshRenderer, int> part in shape.Parts)
                {
                    part.Key.SetBlendShapeWeight(part.Value, weight * 100f);
                }
            }
        }

        private float Blink(float step)
        {
            _blinkTime += step;
            float t = _blinkTime - _blinkAt;
            if (t < 0f)
            {
                return 0f;
            }
            if (t >= BlinkClose + BlinkHold + BlinkOpen)
            {
                _blinkTime = 0f;
                _random ^= _random << 13;
                _random ^= _random >> 17;
                _random ^= _random << 5;
                _blinkAt = 120f + _random % 180u;
                return 0f;
            }
            // 笑って細めている目は、まばたきしない（閉じた形が重なって崩れる）。
            foreach (Shape shape in _shapes)
            {
                if (shape.Now > 0.3f && shape.Name.StartsWith("EyeJoy", StringComparison.Ordinal))
                {
                    return 0f;
                }
            }
            return t < BlinkClose ? t / BlinkClose : t < BlinkClose + BlinkHold ? 1f : 1f - (t - BlinkClose - BlinkHold) / BlinkOpen;
        }

        // ---------------------------------------------------------------- 色

        private void RenderColors(Color flash)
        {
            if (!_colorsChanged && flash == _flash)
            {
                return;
            }
            _flash = flash;
            _colorsChanged = false;
            CharacterLook look = CharacterLooks.Of(_palette);
            foreach (Surface surface in _surfaces)
            {
                _block.Clear();
                _block.SetFloat(FlashId, flash.a);
                _block.SetColor(FlashColorId, new Color(flash.r, flash.g, flash.b));
                _block.SetColor(OwnerColorId, _owner);
                _block.SetFloat(OwnerPixelsId, OwnerPixels);
                _block.SetFloat(OutlinePixelsId, LinePixels);
                if (_palette != 0)
                {
                    Recolor(_block, surface, look);
                }
                surface.Renderer.SetPropertyBlock(_block, surface.Index);
            }
            if (_holder != null)
            {
                _holder.Resonance = look[ColorRole.Core];
                _holder.Flash = flash;
            }
        }

        // 材質 1 つの役ごとに、新しい色（明るい面・影の面・輪郭線）を渡す。0 番の色は絵のままなので、何も渡さない。
        private static void Recolor(MaterialPropertyBlock block, in Surface surface, CharacterLook look)
        {
            bool any = false;
            Vector4 turn = Vector4.one;
            for (int i = 0; i < surface.Roles.Length; i++)
            {
                if (surface.Roles[i] < 0)
                {
                    continue;
                }
                var role = (ColorRole)surface.Roles[i];
                Color color = look[role];
                float from = surface.Material.GetVector(ZoneFromIds[i]).x;
                if (role == ColorRole.Eye)
                {
                    turn[i] = CharacterLooks.EyeTurn(color);
                }
                else if (role == ColorRole.Hair && surface.Roles[0] == (int)ColorRole.Eye)
                {
                    color = CharacterLooks.LashOf(color);
                }
                block.SetVector(ZoneToIds[i], Target(color, from));
                block.SetVector(ShadeToIds[i], Target(CharacterLooks.ShadeOf(color, role), from));
                if (!any)
                {
                    // 線の色は、いちばん広い役（R）の影の色を、さらに暗くした色。
                    Vector3 line = OkLab.From(CharacterLooks.ShadeOf(color, role));
                    line.x *= 0.64f;
                    block.SetColor(OutlineColorId, OkLab.ToColor(line));
                }
                any = true;
            }
            block.SetVector(ZoneTurnId, turn);
            block.SetFloat(RecolorId, any ? 1f : 0f);
        }

        // 新しい色（OKLab）と、暗い所の出し方。暗い色（髪など）を明るい色へ移すときは、毛の筋の濃さの差が広がりすぎないように弱める。
        private static Vector4 Target(Color color, float fromLightness)
        {
            Vector3 lab = OkLab.From(color);
            return new Vector4(lab.x, lab.y, lab.z, Mathf.Lerp(1f, 0.42f, Mathf.Clamp01((lab.x - fromLightness) / 0.5f)));
        }

        private static int[] Ids(string name)
        {
            var ids = new int[4];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = Shader.PropertyToID(name + i);
            }
            return ids;
        }
    }
}
