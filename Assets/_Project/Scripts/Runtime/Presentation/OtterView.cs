using Airerage.Core.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// カワウソ（秋の森。StageTrapKind.Otter。2026-12-02 の要望。表示だけ）。出番と木の実の道のりは Core（StageTrap.TryGetAnimalEvent・TryGetNut）。
    /// 動きは実際のカワウソを手本にした（docs/16 6.15 の出典）:
    /// - 水から跳び出す: 頭から水面を割って弧を描き（カワウソは泳ぐとき体を波打たせ、水面を跳ねるように進む）、石に着くと後ろ足で座る。
    /// - 体を震わせて水を切る（頭から順に体を振る）。
    /// - 木の実を投げる前に、両の前足の間で素早く転がす（コツメカワウソの「石遊び」= 前足の間で物を素早く行き来させる動き。
    ///   空腹のときに多い）。投げる側の腕を後ろへ引いて、投げる向きへ振り抜く。
    /// - 最後に頭から水へ潜る。
    /// 見た目は 3D モデル（docs/16 6.33）。座るときは背骨が 1 つずつ起き上がり、しっぽを石につけて支える。
    /// </summary>
    public sealed class OtterView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("体の向きと傾き（頭は +X。座ると頭が上を向く）")]
        [SerializeField] private Transform _pose;
        [Tooltip("3D モデルの骨（docs/16 6.33）")]
        [SerializeField] private AnimalRig _rig;
        [Tooltip("前足の間で転がす木の実（座っている体の前。この仕掛けの位置から）")]
        [SerializeField] private Transform _heldNut;
        [Tooltip("飛んでいる木の実（番号ごと。数は StageTrap.NutSlots 以上）")]
        [SerializeField] private Transform[] _nuts = new Transform[0];
        [SerializeField] private ParticleSystem _splash;
        [SerializeField] private ParticleSystem _drops;

        /// <summary>モデルの大きさ（実物の何倍か。頭と胴で約 1.3m）。</summary>
        public const float Scale = 1.75f;

        /// <summary>モデルの中の腰の関節（体を傾けるときに回す点）。</summary>
        public static readonly Vector3 Hip = new Vector3(-0.235f, 0.178f, 0f);

        /// <summary>座ったときの腰の傾き（度。頭が上）。背骨が続けて起き上がり、胸では 70° ほどになる。</summary>
        public const float SitPitch = 42f;

        // 腰から体の真ん中まで（跳ぶとき、体の真ん中が弧の上を通る）と、石の上に座ったときの腰の高さ（石の上の面から）。
        private const float HipToCenter = 0.2f * Scale;
        private const float SitHeight = 0.092f * Scale;
        // 座ったときの、しっぽの付け根の角度（しっぽは作ったとき後ろへ 15 度下がっているので、体の起きた分と合わせて戻すと、石に埋まらずに後ろへ伸びる）。
        private const float SitTail = -(SitPitch + 18f);
        private const float SeatAboveRock = 0.6f;

        private static readonly string[] Spine = { "Spine", "SpineTop", "Chest" };
        private static readonly string[] Tail = { "Tail1", "Tail2", "Tail3", "Tail4" };
        private static readonly string[] ForeUpper = { "ForeUpper.L", "ForeUpper.R" };
        private static readonly string[] ForeLower = { "ForeLower.L", "ForeLower.R" };
        private static readonly string[] ForeFoot = { "ForeFoot.L", "ForeFoot.R" };
        private static readonly string[] Thigh = { "Thigh.L", "Thigh.R" };
        private static readonly string[] Shank = { "Shank.L", "Shank.R" };
        private static readonly string[] HindFoot = { "HindFoot.L", "HindFoot.R" };

        // 前足の手のひら（モデルの中の位置。左）。
        private static readonly Vector3 Palm = new Vector3(0.186f, 0.004f, 0.069f);

        private long _splashedIn = -1;
        private long _splashedOut = -1;
        private long _shookIn = -1;

        /// <summary>今見えているか（テスト用）。</summary>
        public bool Shown { get; private set; }

        /// <summary>今飛んでいる木の実の数（テスト用）。</summary>
        public int FlyingNuts { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, AnimalRig rig, Transform heldNut, Transform[] nuts, ParticleSystem splash, ParticleSystem drops)
        {
            _root = root;
            _pose = pose;
            _rig = rig;
            _heldNut = heldNut;
            _nuts = nuts;
            _splash = splash;
            _drops = drops;
        }

        public override Transform Body => _root;

        protected override int PreviewAge(StageTrap trap)
        {
            return trap.ThrowStartTicks + trap.ThrowIntervalTicks * 2 - 18;
        }

        protected override void Render()
        {
            if (_root == null || _rig == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between))
            {
                return;
            }
            RenderNuts(trap, tick, seed, between);
            bool active = trap.TryGetAnimalEvent(tick, seed, out int age, out long n);
            Shown = active && RenderOtter(trap, age + between, n, seed);
            if (_root.gameObject.activeSelf != Shown)
            {
                _root.gameObject.SetActive(Shown);
            }
            if (_heldNut != null && !Shown)
            {
                _heldNut.gameObject.SetActive(false);
            }
        }

        private bool RenderOtter(StageTrap trap, float a, long n, int seed)
        {
            Vector3 seat = ToVector3(trap.Muzzle);
            Vector3 emerge = ToVector3(trap.EmergeFrom);
            float leap = trap.LeapTicks;
            float lastThrow = trap.ThrowStartTicks + (trap.ThrowCount - 1) * trap.ThrowIntervalTicks;
            float diveStart = lastThrow + 24f;
            float diveEnd = diveStart + trap.DiveTicks;
            float time = a / 60f;
            if (a >= diveEnd)
            {
                return false;
            }
            float side = Mathf.Sign(seat.x - emerge.x + 1e-4f);
            if (a < leap)
            {
                // 水から跳び出して、弧を描いて石へ（体は進む向きに沿う）。
                float t = a / leap;
                Vector3 p = Arc(emerge, seat, 1.8f, t);
                Vector3 d = Arc(emerge, seat, 1.8f, Mathf.Min(1f, t + 0.05f)) - p;
                float pitch = Mathf.Atan2(d.y, Mathf.Abs(d.x) + 1e-4f) * Mathf.Rad2Deg;
                PlaceCenter(p, side > 0f ? 0f : 180f, Mathf.Lerp(pitch, SitPitch * 0.3f, Smooth((t - 0.75f) / 0.25f)));
                Sit(0f, time);
                Swim(1f - Smooth((t - 0.7f) / 0.3f), t, time);
                if (_splashedOut != n && _splash != null)
                {
                    _splashedOut = n;
                    _splash.transform.position = new Vector3(emerge.x + side * 0.6f, -2.5f, 0f);
                    _splash.Emit(28);
                }
                HideHeld();
                return true;
            }
            if (a < diveStart)
            {
                RenderSitting(trap, a, n, seed, seat, time);
                return true;
            }
            // 頭から水へ潜る（投げ終わった向きと逆の側へ、小さな弧）。
            float u = (a - diveStart) / trap.DiveTicks;
            Vector3 into = seat + new Vector3(-side * 2.6f, -2.6f, 0f);
            Vector3 q = Arc(seat, into, 1.1f, u);
            Vector3 e = Arc(seat, into, 1.1f, Mathf.Min(1f, u + 0.05f)) - q;
            float dive = Mathf.Atan2(e.y, Mathf.Abs(e.x) + 1e-4f) * Mathf.Rad2Deg;
            float yaw = Mathf.LerpAngle(90f, -side > 0f ? 0f : 180f, Smooth(u / 0.3f));
            Vector3 sitting = Hips(seat, 1f);
            PlaceCenter(q, yaw, Mathf.Lerp(SitPitch, dive, Smooth(u / 0.35f)));
            _root.position = Vector3.Lerp(sitting, _root.position, Smooth(u / 0.3f));
            Sit(1f - Smooth(u / 0.3f), time);
            Swim(Smooth(u / 0.3f), 0.45f + u * 0.5f, time);
            HideHeld();
            if (u > 0.7f && _splashedIn != n && _splash != null)
            {
                _splashedIn = n;
                _splash.transform.position = new Vector3(into.x, -2.5f, 0f);
                _splash.Emit(22);
            }
            return true;
        }

        private void RenderSitting(StageTrap trap, float a, long n, int seed, Vector3 seat, float time)
        {
            float since = a - trap.LeapTicks;
            float sit = Smooth(since / 16f);
            // 次（いま）の投げの向き。投げる前に体をその向きへ少しひねる（正面を向いて座り、投げる側へ 30° ほど）。
            int j = Mathf.Clamp(Mathf.FloorToInt((a - trap.ThrowStartTicks + 30f) / trap.ThrowIntervalTicks), 0, trap.ThrowCount - 1);
            float throwAt = trap.ThrowStartTicks + j * trap.ThrowIntervalTicks;
            float dir = ThrowSide(trap, n, j, seed);
            float yaw = 90f - dir * 30f * Smooth((a - (throwAt - 40f)) / 20f);
            float turn = Smooth(since / 10f);
            float from = seat.x >= ToVector3(trap.EmergeFrom).x ? 0f : 180f;
            Place(Hips(seat, sit, from), Mathf.LerpAngle(from, yaw, turn), Mathf.Lerp(SitPitch * 0.3f, SitPitch, sit));
            Sit(sit, time);
            // 体を震わせて水を切る（座ってから 0.3〜0.8 秒。頭からしっぽへ順に振る）。
            float shake = since > 18f && since < 48f ? Mathf.Sin((since - 18f) / 30f * Mathf.PI) : 0f;
            if (shake > 0f)
            {
                float w = time * 52f;
                _rig.Turn("Head", -50f, 0f, shake * 30f * Mathf.Sin(w));
                _rig.Turn("Neck", -18f, 0f, shake * 20f * Mathf.Sin(w - 0.5f));
                _rig.Turn("Chest", 9f, 0f, shake * 12f * Mathf.Sin(w - 1.1f));
                _rig.Turn("SpineTop", 10f, 0f, shake * 9f * Mathf.Sin(w - 1.7f));
                _rig.Turn("Tail1", SitTail, shake * 16f * Mathf.Sin(w - 2.6f));
            }
            if (shake > 0.9f && _shookIn != n && _drops != null)
            {
                _shookIn = n;
                _drops.transform.position = seat + Vector3.up * 0.4f;
                _drops.Emit(26);
            }
            // 前足: 投げる前の 0.5 秒は、前足の間で木の実を素早く転がす（石遊び）。投げる瞬間に投げる側の腕を振り抜く。
            float juggle = a >= throwAt - 30f && a < throwAt - 6f ? 1f : 0f;
            float windup = a >= throwAt - 6f && a < throwAt ? (a - (throwAt - 6f)) / 6f : 0f;
            float follow = a >= throwAt && a < throwAt + 12f ? 1f - (a - throwAt) / 12f : 0f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                float wave = juggle * Mathf.Sin(time * 34f + i * Mathf.PI);
                // 投げる側の前足（カメラの方を向いて座るので、画面の右へ投げるなら自分の左の前足 = 0 番）。
                bool thrower = (dir > 0f) == (i == 0);
                float back = thrower ? windup : 0f;
                float swing = thrower ? follow : 0f;
                _rig.Turn(ForeUpper[i], Mathf.Lerp(0f, -12f, sit) + 9f * wave - 48f * back + 62f * swing, side * 34f * swing, -side * 20f * back);
                _rig.Turn(ForeLower[i], Mathf.Lerp(0f, 32f, sit) + 16f * wave + 58f * back - 30f * swing, side * 17f * sit * (1f - swing));
                _rig.Turn(ForeFoot[i], Mathf.Lerp(0f, -62f, sit) + 22f * wave - 20f * back + 80f * swing);
            }
            if (_heldNut != null)
            {
                bool held = juggle > 0f || windup > 0f;
                _heldNut.gameObject.SetActive(held);
                if (held)
                {
                    // 両の前足の手のひらの間を素早く行き来し、少し跳ねる。投げる直前は、投げる側の手のひらの上。
                    Vector3 left = _rig.Point(ForeFoot[0], Palm);
                    Vector3 right = _rig.Point(ForeFoot[1], new Vector3(Palm.x, Palm.y, -Palm.z));
                    float across = windup > 0f ? (dir > 0f ? 0f : 1f) : 0.5f + 0.42f * Mathf.Sin(time * 17f);
                    float hop = windup > 0f ? 0f : Mathf.Abs(Mathf.Cos(time * 17f)) * 0.07f;
                    _heldNut.position = Vector3.Lerp(left, right, across) + Vector3.up * (0.11f + hop);
                    _heldNut.rotation = Quaternion.Euler(time * 400f, time * 230f, 0f);
                }
            }
        }

        // j 個目の木の実を投げる向き（右なら +1、左なら -1）。
        private static float ThrowSide(StageTrap trap, long n, int j, int seed)
        {
            var path = trap.NutPath(trap.NutPattern(n, j, seed));
            return path.Count >= 2 && path[1].X < path[0].X ? -1f : 1f;
        }

        private void RenderNuts(StageTrap trap, int tick, int seed, float between)
        {
            int flying = 0;
            for (int slot = 0; slot < _nuts.Length; slot++)
            {
                Transform nut = _nuts[slot];
                if (nut == null)
                {
                    continue;
                }
                System.Numerics.Vector2 p = default;
                System.Numerics.Vector2 v = default;
                int j = -1;
                int age = 0;
                bool alive = slot < trap.NutSlots && trap.TryGetNut(tick, seed, slot, out p, out v, out j, out age);
                if (!alive)
                {
                    nut.gameObject.SetActive(false);
                    continue;
                }
                flying++;
                Vector3 now = ToVector3(p);
                if (trap.TryGetNut(tick + 1, seed, slot, out System.Numerics.Vector2 next, out _, out int nextJ, out int nextAge) && nextJ == j && nextAge == age + 1)
                {
                    now = Vector3.Lerp(now, ToVector3(next), between);
                }
                nut.gameObject.SetActive(true);
                nut.position = now;
                // 投げられた木の実は回転しながら飛ぶ。
                nut.rotation = Quaternion.Euler(0f, 0f, -(age + between) * 14f * Mathf.Sign(v.X + 1e-4f));
            }
            FlyingNuts = flying;
        }

        // 腰の位置・向き・傾き。
        private void Place(Vector3 hips, float yaw, float pitch)
        {
            _root.position = hips;
            if (_pose != null)
            {
                _pose.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, pitch);
            }
        }

        // 体の真ん中がその点に来るように置く（跳ぶ・潜るとき）。
        private void PlaceCenter(Vector3 center, float yaw, float pitch)
        {
            Place(center - Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, pitch) * new Vector3(HipToCenter, 0f, 0f), yaw, pitch);
        }

        // 石の上の腰の位置（sit 0 = 着いたとき、1 = 座ったとき）。yaw は着いたときの向き。
        private static Vector3 Hips(Vector3 seat, float sit, float yaw = 0f)
        {
            Vector3 landed = seat - Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, SitPitch * 0.3f) * new Vector3(HipToCenter, 0f, 0f);
            return Vector3.Lerp(landed, seat + new Vector3(0f, SitHeight - SeatAboveRock, 0f), sit);
        }

        // 座った姿勢（s は 0〜1）: 背骨が腰から胸へ続けて起き上がり、首と頭は前を向く。後ろ足はひざを立てて足の裏を石につけ、しっぽは石の上へ伸ばす。
        private void Sit(float s, float time)
        {
            float breath = 1.2f * Mathf.Sin(time * 3.1f);
            _rig.Turn("Spine", 9f * s);
            _rig.Turn("SpineTop", 10f * s + breath);
            _rig.Turn("Chest", 9f * s);
            _rig.Turn("Neck", -18f * s - breath);
            _rig.Turn("Head", -50f * s + 3f * Mathf.Sin(time * 1.7f), 8f * Mathf.Sin(time * 0.9f));
            _rig.Turn(Tail[0], SitTail * s);
            _rig.Turn(Tail[1], 0f, 6f * s * Mathf.Sin(time * 2.3f));
            _rig.Turn(Tail[2], -3f * s, 8f * s * Mathf.Sin(time * 2.3f - 0.6f));
            _rig.Turn(Tail[3], -5f * s, 10f * s * Mathf.Sin(time * 2.3f - 1.2f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                _rig.Turn(Thigh[i], 20f * s, -side * 24f * s);
                _rig.Turn(Shank[i], -70f * s);
                _rig.Turn(HindFoot[i], 8f * s);
                _rig.Turn(ForeUpper[i], -12f * s);
                _rig.Turn(ForeLower[i], 32f * s, side * 17f * s);
                _rig.Turn(ForeFoot[i], -62f * s);
            }
        }

        // 跳ぶ・潜るとき: 前足も後ろ足も体に沿わせて後ろへ伸ばし、背骨からしっぽまで弧に沿って反る（t は弧の 0〜1）。amount（0〜1）だけ、
        // 今の姿勢から寄せる。
        private void Swim(float amount, float t, float time)
        {
            if (amount <= 0f)
            {
                return;
            }
            float bend = Mathf.Lerp(6f, -15f, Smooth(t));
            foreach (string bone in Spine)
            {
                _rig.Turn(bone, bend, 0f, 0f, amount);
            }
            _rig.Turn("Neck", bend * 0.8f, 0f, 0f, amount);
            _rig.Turn("Head", bend * 0.5f + 6f, 0f, 0f, amount);
            for (int i = 0; i < Tail.Length; i++)
            {
                _rig.Turn(Tail[i], 14f * Mathf.Cos(time * 13f - i * 0.8f) - bend * 0.5f - (i == 0 ? 10f : 0f), 0f, 0f, amount);
            }
            for (int i = 0; i < 2; i++)
            {
                _rig.Turn(ForeUpper[i], -32f, 0f, 0f, amount);
                _rig.Turn(ForeLower[i], -62f, 0f, 0f, amount);
                _rig.Turn(ForeFoot[i], -70f, 0f, 0f, amount);
                _rig.Turn(Thigh[i], -74f, 0f, 0f, amount);
                _rig.Turn(Shank[i], 26f, 0f, 0f, amount);
                _rig.Turn(HindFoot[i], -86f, 0f, 0f, amount);
            }
        }

        private void HideHeld()
        {
            if (_heldNut != null)
            {
                _heldNut.gameObject.SetActive(false);
            }
        }

        private static Vector3 Arc(Vector3 from, Vector3 to, float height, float t)
        {
            t = Mathf.Clamp01(t);
            return Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t));
        }
    }
}
