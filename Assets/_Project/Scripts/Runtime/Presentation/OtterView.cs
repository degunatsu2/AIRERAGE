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
    /// </summary>
    public sealed class OtterView : AnimalViewBase
    {
        [SerializeField] private Transform _root;
        [Tooltip("体の向きと傾き（頭は +X。座ると頭が上を向く）")]
        [SerializeField] private Transform _pose;
        [SerializeField] private Transform _head;
        [SerializeField] private Transform _tail;
        [Tooltip("前足（左・右）と後ろ足（左・右）の付け根")]
        [SerializeField] private Transform[] _fore = new Transform[0];
        [SerializeField] private Transform[] _hind = new Transform[0];
        [Tooltip("前足の間で転がす木の実（座っている体の前。この仕掛けの位置から）")]
        [SerializeField] private Transform _heldNut;
        [Tooltip("飛んでいる木の実（番号ごと。数は StageTrap.NutSlots 以上）")]
        [SerializeField] private Transform[] _nuts = new Transform[0];
        [SerializeField] private ParticleSystem _splash;
        [SerializeField] private ParticleSystem _drops;

        /// <summary>座ったときの体の傾き（度。頭が上）。</summary>
        public const float SitPitch = 68f;

        private long _splashedIn = -1;
        private long _splashedOut = -1;
        private long _shookIn = -1;

        /// <summary>今見えているか（テスト用）。</summary>
        public bool Shown { get; private set; }

        /// <summary>今飛んでいる木の実の数（テスト用）。</summary>
        public int FlyingNuts { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(Transform root, Transform pose, Transform head, Transform tail, Transform[] fore, Transform[] hind, Transform heldNut, Transform[] nuts,
            ParticleSystem splash, ParticleSystem drops)
        {
            _root = root;
            _pose = pose;
            _head = head;
            _tail = tail;
            _fore = fore;
            _hind = hind;
            _heldNut = heldNut;
            _nuts = nuts;
            _splash = splash;
            _drops = drops;
        }

        protected override int PreviewAge(StageTrap trap)
        {
            return trap.ThrowStartTicks + trap.ThrowIntervalTicks * 2 - 18;
        }

        protected override void Render()
        {
            if (_root == null || !Clock(out StageTrap trap, out int tick, out int seed, out float between))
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
                Place(p, side > 0f ? 0f : 180f, Mathf.Lerp(pitch, SitPitch * 0.3f, Smooth((t - 0.75f) / 0.25f)));
                Tuck(0.8f, time);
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
            Place(q, -side > 0f ? 0f : 180f, Mathf.Lerp(SitPitch, dive, Smooth(u / 0.35f)));
            Tuck(Mathf.Clamp01(u * 2f), time);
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
            // 息づかい（座って胸がわずかにふくらむ）。
            Vector3 p = seat + new Vector3(0f, 0.03f * Mathf.Sin(time * 3.1f), 0f);
            // 次（いま）の投げの向き。投げる前に体をその向きへ少しひねる（正面を向いて座り、投げる側へ 30° ほど）。
            int j = Mathf.Clamp(Mathf.FloorToInt((a - trap.ThrowStartTicks + 30f) / trap.ThrowIntervalTicks), 0, trap.ThrowCount - 1);
            float throwAt = trap.ThrowStartTicks + j * trap.ThrowIntervalTicks;
            float dir = ThrowSide(trap, n, j, seed);
            float yaw = 90f - dir * 30f * Smooth((a - (throwAt - 40f)) / 20f);
            Place(p, yaw, Mathf.Lerp(SitPitch * 0.3f, SitPitch, sit));
            // 体を震わせて水を切る（座ってから 0.3〜0.8 秒。頭からしっぽへ順に振る）。
            float shake = since > 18f && since < 48f ? Mathf.Sin((since - 18f) / 30f * Mathf.PI) : 0f;
            if (_head != null)
            {
                _head.localRotation = Quaternion.Euler(shake * 28f * Mathf.Sin(time * 52f), 0f, -SitPitch * sit * 0.75f + 6f * Mathf.Sin(time * 1.7f));
            }
            if (_tail != null)
            {
                _tail.localRotation = Quaternion.Euler(shake * 20f * Mathf.Sin(time * 52f - 1.2f), 10f * Mathf.Sin(time * 2.3f), -SitPitch * sit * 0.6f);
            }
            if (shake > 0.9f && _shookIn != n && _drops != null)
            {
                _shookIn = n;
                _drops.transform.position = p + Vector3.up * 0.4f;
                _drops.Emit(26);
            }
            // 前足: 投げる前の 0.5 秒は、前足の間で木の実を素早く転がす（石遊び）。投げる瞬間に投げる側の腕を振り抜く。
            float juggle = a >= throwAt - 30f && a < throwAt - 6f ? 1f : 0f;
            float windup = a >= throwAt - 6f && a < throwAt ? (a - (throwAt - 6f)) / 6f : 0f;
            float follow = a >= throwAt && a < throwAt + 12f ? 1f - (a - throwAt) / 12f : 0f;
            for (int i = 0; i < _fore.Length; i++)
            {
                if (_fore[i] == null)
                {
                    continue;
                }
                float wave = juggle * 26f * Mathf.Sin(time * 34f + i * Mathf.PI);
                // 投げる側の前足（右へ投げるなら右の前足 = 1 番）。
                bool thrower = (dir > 0f) == (i == 1);
                float arm = thrower ? -windup * 70f + follow * 95f : 0f;
                _fore[i].localRotation = Quaternion.Euler(0f, 0f, -60f * sit + 40f * sit + wave + arm);
            }
            for (int i = 0; i < _hind.Length; i++)
            {
                if (_hind[i] != null)
                {
                    // 座ると後ろ足を前へ投げ出す。
                    _hind[i].localRotation = Quaternion.Euler(0f, 0f, -SitPitch * sit + 10f);
                }
            }
            if (_heldNut != null)
            {
                bool held = juggle > 0f || windup > 0f;
                _heldNut.gameObject.SetActive(held);
                if (held)
                {
                    // 両の前足の間を左右に素早く行き来し、少し跳ねる。投げる直前は投げる側の手の上へ。
                    Vector3 chest = p + Vector3.up * 0.55f;
                    float x = windup > 0f ? dir * (0.15f + 0.25f * windup) : 0.14f * Mathf.Sin(time * 17f);
                    float y = windup > 0f ? 0.25f * windup : Mathf.Abs(Mathf.Cos(time * 17f)) * 0.16f;
                    _heldNut.position = chest + new Vector3(x, y, -0.32f);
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

        private void Place(Vector3 position, float yaw, float pitch)
        {
            _root.position = position;
            if (_pose != null)
            {
                _pose.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, pitch);
            }
        }

        // 跳ぶ・潜るときは足を体に沿わせ、しっぽをまっすぐ後ろへ。
        private void Tuck(float amount, float time)
        {
            for (int i = 0; i < _fore.Length; i++)
            {
                if (_fore[i] != null)
                {
                    _fore[i].localRotation = Quaternion.Euler(0f, 0f, -70f * amount);
                }
            }
            for (int i = 0; i < _hind.Length; i++)
            {
                if (_hind[i] != null)
                {
                    _hind[i].localRotation = Quaternion.Euler(0f, 0f, -80f * amount);
                }
            }
            if (_head != null)
            {
                _head.localRotation = Quaternion.identity;
            }
            if (_tail != null)
            {
                _tail.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(time * 9f));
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
