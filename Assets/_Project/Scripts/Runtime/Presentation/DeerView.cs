using System.Collections.Generic;
using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 鹿（秋の森。StageTrapKind.Deer。2026-12-02 の要望。表示だけ。ニホンジカの雄の冬毛）。位置と跳ね方は Core（StageTrap.TryGetDeer）。
    /// 動きは実際のシカを手本にした（docs/16 6.15 の出典）:
    /// - 奥の森から速歩（対角の足を同時に出す）で出てきて、遊ぶ面で横を向く。
    /// - 跳ね回る（バウンド。1 歩 3〜4.5m）: 踏み切りで後ろ足を伸ばし、宙では前足を前へ・後ろ足を後ろへ伸ばして長く浮き（ヤブや倒木を
    ///   跳び越える浮く時間の長い襲歩）、前足から着地する。警戒すると尾を立てて白い尻の毛を見せる。
    /// - その場で跳ねる（ストッティング）: 足をつっぱったまま 4 本同時に跳ね上がる。
    /// - 最後に奥の森へ跳ねて帰る。
    /// 見た目は 3D モデル（docs/16 6.33）。足は肩甲骨・太ももから、つなぎ（球節）まで、実際の関節ごとに曲がる。
    /// </summary>
    public sealed class DeerView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("体の向きと傾き（頭は +X）")]
        [SerializeField] private Transform _pose;
        [Tooltip("3D モデルの骨（docs/16 6.33）")]
        [SerializeField] private AnimalRig _rig;
        [SerializeField] private ParticleSystem _dust;

        /// <summary>奥の森の深さ（m。出てくる所と帰る所）。</summary>
        public const float BackDepth = 32f;

        private float _facing = 1f;
        private int _lastHop = -1;

        /// <summary>今見えているか（テスト用）。</summary>
        public bool Shown { get; private set; }

        /// <summary>モデルの大きさ（実物の何倍か）と、モデルの中の体の中心（跳ねるときに回す点。この高さが Core の体の中心の高さになる）。</summary>
        public const float Scale = 1.85f;
        public static readonly Vector3 Center = new Vector3(-0.06f, 0.73f, 0f);

        private static readonly string[] Sides = { ".L", ".R" };
        private static readonly string[] Fore = { "Scapula", "ForeUpper", "ForeLower", "ForeCannon", "ForeFoot" };
        private static readonly string[] Hind = { "Thigh", "Shank", "HindCannon", "HindFoot" };
        private static readonly string[] ForeLeft = Names(Fore, 0);
        private static readonly string[] ForeRight = Names(Fore, 1);
        private static readonly string[] HindLeft = Names(Hind, 0);
        private static readonly string[] HindRight = Names(Hind, 1);

        // 跳ね（1 回の跳ねの 0〜1。0 が着地）。前足: 肩甲骨・上腕・前腕・前の管・つなぎ。前足から着いて体重を受け、後ろへ払い、宙で深くたたんでから
        // 前へ伸ばす。後ろ足: 太もも・すね・後ろの管・つなぎ。前足のすぐ後ろに着いて強く蹴り、後ろへ伸びきってから、腹の下へ引き込む。
        private static readonly GaitCurve BoundFore = new GaitCurve(
            new[] { 0f, 10f, 12f, 4f, 0f, 8f }, new[] { 0.08f, 0f, -6f, 4f, 0f, 30f }, new[] { 0.17f, -10f, -26f, 6f, -12f, -10f }, new[] { 0.3f, -2f, -14f, 62f, -100f, -45f },
            new[] { 0.5f, 8f, 0f, 62f, -85f, -35f }, new[] { 0.72f, 14f, 14f, 34f, -34f, -20f }, new[] { 0.9f, 16f, 20f, 6f, 0f, -4f });
        private static readonly GaitCurve BoundHind = new GaitCurve(
            new[] { 0f, 30f, -8f, 10f, 4f }, new[] { 0.08f, 14f, 0f, 4f, 20f }, new[] { 0.18f, -22f, 14f, -22f, -10f }, new[] { 0.3f, -40f, 24f, -42f, -40f },
            new[] { 0.5f, -24f, -8f, 10f, -45f }, new[] { 0.72f, 14f, -34f, 40f, -25f }, new[] { 0.9f, 32f, -20f, 22f, -4f });

        // 速歩（1 本の足の 1 周。0〜0.5 が地面を踏んでいる間）。
        private static readonly GaitCurve TrotFore = new GaitCurve(
            new[] { 0f, 4f, 18f, 2f, 0f, 0f }, new[] { 0.25f, 0f, -2f, 2f, 0f, 12f }, new[] { 0.5f, -4f, -22f, 2f, 0f, -5f }, new[] { 0.7f, 0f, -4f, 38f, -70f, -30f },
            new[] { 0.88f, 4f, 18f, 18f, -15f, -10f });
        private static readonly GaitCurve TrotHind = new GaitCurve(
            new[] { 0f, 16f, -4f, 4f, 0f }, new[] { 0.25f, 0f, 0f, 0f, 12f }, new[] { 0.5f, -20f, 10f, -14f, -5f }, new[] { 0.7f, -2f, -22f, 26f, -30f },
            new[] { 0.88f, 18f, -14f, 14f, -10f });

        private static string[] Names(string[] joints, int side)
        {
            var names = new string[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                names[i] = joints[i] + Sides[side];
            }
            return names;
        }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, AnimalRig rig, ParticleSystem dust)
        {
            _root = root;
            _pose = pose;
            _rig = rig;
            _dust = dust;
        }

        public override Transform Body => _root;

        protected override int PreviewAge(StageTrap trap)
        {
            return trap.EnterTicks + 50;
        }

        protected override void Render()
        {
            if (_root == null || _rig == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between))
            {
                return;
            }
            Shown = trap.TryGetDeer(tick, seed, out int age, out int course, out System.Numerics.Vector2 p, out System.Numerics.Vector2 v, out bool onPlane);
            if (_root.gameObject.activeSelf != Shown)
            {
                _root.gameObject.SetActive(Shown);
            }
            if (!Shown)
            {
                _lastHop = -1;
                return;
            }
            float a = age + between;
            float time = a / 60f;
            IReadOnlyList<int> landings = trap.DeerLandingTicks(course);
            int length = trap.DeerPathLength(course);
            Vector3 position = ToVector3(p);
            if (onPlane && trap.TryGetDeer(tick + 1, seed, out int nextAge, out _, out System.Numerics.Vector2 next, out _, out bool nextOn) && nextOn && nextAge == age + 1)
            {
                position = Vector3.Lerp(position, ToVector3(next), between);
            }
            if (!onPlane && age < trap.EnterTicks)
            {
                // 奥の森から速歩で出てくる（最後の 3 割で横を向く）。
                float t = a / trap.EnterTicks;
                float first = FirstDirection(trap, course);
                _facing = first;
                position.z = Mathf.Lerp(BackDepth, 0f, Smooth(t));
                float trot = time * 2.4f * Mathf.PI * 2f;
                position.y += 0.06f * Mathf.Abs(Mathf.Sin(trot));
                float yaw = Mathf.Lerp(-90f, first > 0f ? 0f : 180f, Smooth((t - 0.65f) / 0.35f));
                Pose(position, yaw, 0f);
                Trot(trot / (Mathf.PI * 2f));
                Head(0f, time);
                Tail(-8f, time);
                return;
            }
            if (!onPlane)
            {
                // 奥の森へ跳ねて帰る。
                float t = (a - trap.EnterTicks - length) / trap.ExitTicks;
                float hops = time * 1.6f;
                position.z = Mathf.Lerp(0f, BackDepth, Smooth(t));
                position.y += 1.2f * Mathf.Abs(Mathf.Sin(hops * Mathf.PI));
                Pose(position, Mathf.Lerp(_facing > 0f ? 0f : 180f, -90f, Smooth(t / 0.3f)), 0f);
                Bound(Mathf.Repeat(hops, 1f));
                Head(0f, time);
                Tail(-112f, time);
                return;
            }
            // 跳ね回る: 今の跳ねのどのあたりか（着地のティックから）。
            float hopAge = a - trap.EnterTicks;
            int hop = 0;
            while (hop < landings.Count && landings[hop] <= hopAge)
            {
                hop++;
            }
            float start = hop == 0 ? 0f : landings[hop - 1];
            float end = hop < landings.Count ? landings[hop] : length;
            float f = Mathf.Clamp01((hopAge - start) / Mathf.Max(1f, end - start));
            if (hop != _lastHop)
            {
                if (_lastHop >= 0 && _dust != null)
                {
                    // 着地の土ぼこりと落ち葉。
                    _dust.transform.position = new Vector3(position.x, position.y - 1.3f, 0.2f);
                    _dust.Emit(14);
                }
                _lastHop = hop;
            }
            if (Mathf.Abs(v.X) > 0.6f)
            {
                _facing = Mathf.Sign(v.X);
            }
            bool stot = Mathf.Abs(v.X) < 0.6f;
            float pitch = stot ? 0f : Mathf.Clamp(Mathf.Atan2(v.Y, Mathf.Abs(v.X)) * Mathf.Rad2Deg * 0.45f, -18f, 18f);
            Pose(position, _facing > 0f ? 0f : 180f, pitch);
            if (stot)
            {
                Stot(f);
            }
            else
            {
                Bound(f);
            }
            Head(pitch, time);
            Tail(-118f, time);
        }

        // 最初の跳ねの向き（右なら +1）。
        private static float FirstDirection(StageTrap trap, int course)
        {
            IReadOnlyList<System.Numerics.Vector2> landings = trap.CourseLandings(course);
            for (int i = 1; i < landings.Count; i++)
            {
                float dx = landings[i].X - landings[0].X;
                if (Mathf.Abs(dx) > 0.1f)
                {
                    return Mathf.Sign(dx);
                }
            }
            return 1f;
        }

        private void Pose(Vector3 position, float yaw, float pitch)
        {
            _root.position = position;
            if (_pose != null)
            {
                _pose.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, pitch);
            }
        }

        // 首と頭: 跳ぶときに体が上を向いても、頭は行き先を見たまま（首で受ける）。耳はときどき後ろへ動く。
        private void Head(float pitch, float time)
        {
            float nod = 1.5f * Mathf.Sin(time * 5.1f);
            _rig.Turn("Neck", -pitch * 0.35f + nod);
            _rig.Turn("NeckTop", -pitch * 0.35f);
            _rig.Turn("Head", -pitch * 0.2f - nod);
            float flick = Mathf.Max(0f, Mathf.Sin(time * 2.3f) - 0.82f) * 5f;
            _rig.Turn("Ear.L", 0f, -24f * flick);
            _rig.Turn("Ear.R", 0f, 18f * Mathf.Max(0f, Mathf.Sin(time * 1.7f + 1f) - 0.85f) * 6f);
        }

        // 速歩: 対角の足（前左と後右、前右と後左）を同時に運ぶ。cycle は歩みの数。
        private void Trot(float cycle)
        {
            Legs(TrotFore, TrotHind, cycle, cycle + 0.5f, cycle + 0.5f, cycle);
            float sway = Mathf.Sin(cycle * Mathf.PI * 2f);
            _rig.Turn("Hips", 0f, 2f * sway);
            _rig.Turn("Spine", 0f, -1.5f * sway);
            _rig.Turn("Chest", 0f, -1.5f * sway);
        }

        // 跳ね（f は 1 回の跳ねの 0〜1）。左右の足は、わずかにずれる。背は、宙で伸びるときに反り、足を引き込むときに丸まる。
        private void Bound(float f)
        {
            Legs(BoundFore, BoundHind, f, f - 0.035f, f + 0.02f, f - 0.02f);
            float stretch = Mathf.Sin((f - 0.05f) * Mathf.PI * 2f);
            _rig.Turn("Hips", -3f * stretch);
            _rig.Turn("Spine", 5f * stretch);
            _rig.Turn("Chest", 3f * stretch);
        }

        // その場で跳ねる（ストッティング）: 4 本の足をつっぱったまま、少し開き、ひづめの先を下げる。
        private void Stot(float f)
        {
            float air = Mathf.Sin(f * Mathf.PI);
            for (int side = 0; side < 2; side++)
            {
                string[] fore = side == 0 ? ForeLeft : ForeRight;
                string[] hind = side == 0 ? HindLeft : HindRight;
                _rig.Turn(fore[0], 3f * air);
                _rig.Turn(fore[1], 6f * air);
                _rig.Turn(fore[2], 0f);
                _rig.Turn(fore[3], 0f);
                _rig.Turn(fore[4], -28f * air);
                _rig.Turn(hind[0], -12f * air);
                _rig.Turn(hind[1], 12f * air);
                _rig.Turn(hind[2], -14f * air);
                _rig.Turn(hind[3], -30f * air);
            }
            _rig.Turn("Hips", 0f);
            _rig.Turn("Spine", -4f * air);
            _rig.Turn("Chest", -3f * air);
        }

        // 4 本の足を、それぞれの時刻の姿勢にする。
        private void Legs(GaitCurve fore, GaitCurve hind, float foreLeft, float foreRight, float hindLeft, float hindRight)
        {
            for (int i = 0; i < Fore.Length; i++)
            {
                _rig.Turn(ForeLeft[i], fore.At(foreLeft, i));
                _rig.Turn(ForeRight[i], fore.At(foreRight, i));
            }
            for (int i = 0; i < Hind.Length; i++)
            {
                _rig.Turn(HindLeft[i], hind.At(hindLeft, i));
                _rig.Turn(HindRight[i], hind.At(hindRight, i));
            }
        }

        // 尾（+ で前へ、− で後ろ上へ立てる）。立てているときは、左右に小さく振る。
        private void Tail(float raise, float time)
        {
            float wag = raise < -60f ? 9f * Mathf.Sin(time * 15f) : 3f * Mathf.Sin(time * 2f);
            _rig.Turn("Tail", raise, 0f, wag);
            _rig.Turn("TailTip", raise * 0.12f, 0f, wag);
        }
    }
}
