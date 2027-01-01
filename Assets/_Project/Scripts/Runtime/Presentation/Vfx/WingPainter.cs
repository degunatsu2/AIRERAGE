using System.Collections.Generic;
using Airerage.Core.Common;
using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>足 1 つ分の様子（翼を付ける所）。</summary>
    public struct FootPose
    {
        /// <summary>かかとの後ろ（世界の座標）。</summary>
        public Vector3 Heel;

        /// <summary>つま先からかかとへの向き（世界の座標、長さ 1）。</summary>
        public Vector3 Back;

        /// <summary>足首からすねへの向き（世界の座標、長さ 1）。</summary>
        public Vector3 Shin;

        /// <summary>足の外側への向き（左足なら本人の左。世界の座標、長さ 1。Back と直角）。</summary>
        public Vector3 Out;

        /// <summary>体の外側への向き（もう片方の脚から離れる向き。世界の座標、長さ 1）。つま先を開いた足では、Out と違う向きになる。</summary>
        public Vector3 Side;

        /// <summary>heel と、つま先からかかと・足首からすねへの向きから作る。away は、もう片方の足からこの足の側への向き（外側を決める）。</summary>
        public static FootPose Of(Vector3 heel, Vector3 back, Vector3 shin, Vector3 away)
        {
            Vector3 side = Vector3.Cross(back, shin).normalized;
            return new FootPose { Heel = heel, Back = back.normalized, Shin = shin.normalized, Out = Vector3.Dot(side, away) < 0f ? -side : side, Side = away.normalized };
        }
    }

    /// <summary>
    /// 光の翼（STORM RUNNER の R「キャッスルインジエアー」。docs/28 3.4）: 足 1 つに、光の粒でできた小さな羽が 3 枚ずつ。かかとから少し離れた所に
    /// 1 枚ずつ浮き、かかとの後ろへ放射状に開く（上の羽がいちばん長い）。開く面は足の外側へ傾けてあるので、正面から見ると、それぞれの足首の外側に
    /// 開いて見える（2027-01-01 のユーザーの図のとおり）。
    /// 足の向きが変わると、羽は 1 枚ずつ少し遅れて付いていく。速く動くほど、進む向きの逆へなびく。
    /// 散る羽根は FeatherTrail（放した場所に残って消える）。
    /// </summary>
    public sealed class WingPainter
    {
        private static readonly int LightId = Shader.PropertyToID("_Light");
        private static readonly int MidId = Shader.PropertyToID("_Mid");
        private static readonly int OpenId = Shader.PropertyToID("_Open");
        private static readonly int BendId = Shader.PropertyToID("_Bend");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int FlowId = Shader.PropertyToID("_Flow");

        /// <summary>開くまで・消え始めてから消えるまで（秒）。</summary>
        public const float OpenSeconds = 0.5f;
        public const float CloseSeconds = 0.4f;

        /// <summary>羽の枚数（足 1 つにつき。上・真ん中・下）。</summary>
        public const int Feathers = 3;

        /// <summary>羽のメッシュの長さ（VfxKitBuilder の WingFeather と同じ値）。</summary>
        public const float MeshLength = 0.74f;

        // 羽の置き方（上から順に）: 長さ（m）、かかとの後ろを 0 度・すねの側を正とした向き、かかとから付け根までの後ろへの長さとすねの側への高さ（m）、
        // 足に付いていく速さ（小さいほど遅れる）、開き始めの遅れ（秒）。
        private static readonly float[] Lengths = { 0.150f, 0.128f, 0.104f };
        private static readonly float[] Degrees = { 14f, -10f, -34f };
        private static readonly Vector2[] Roots = { new Vector2(0.038f, 0.052f), new Vector2(0.046f, 0.006f), new Vector2(0.036f, -0.042f) };
        private static readonly float[] Follow = { 13f, 10.5f, 8f };
        private static readonly float[] Delay = { 0f, 0.05f, 0.10f };

        // 羽の並ぶ面を、足の真後ろから外側へ傾ける角度と、付け根を足の真ん中から外側へずらす長さ（m）。
        private const float OutDegrees = 44f;
        private const float OutShift = 0.028f;
        // 体の横の向きとの間の、最も大きい角度。つま先を開いて立つと、かかとが内側へ向き、羽が足の後ろに隠れるので、外側へ回して足首の横に出す。
        private const float SideRoom = 50f;

        // 真後ろへ戻ろうとする強さ（足の向きを 1 として）と、すねとの間に空ける角度（つま先を伸ばしても、上の羽がふくらはぎに入らない）。
        private const float RestPull = 0.35f;
        private const float ShinRoom = 62f;

        private readonly Quaternion[] _frames = new Quaternion[2 * Feathers];
        private float _drawnAt = float.NegativeInfinity;

        /// <summary>この足（0 左、1 右）の上の羽のあたり（羽根を放す所。最後に描いた形から）。t は付け根 0 → 先 1。</summary>
        public Vector3 PointOn(int side, float t) => _roots[side] + _reach[side] * t;

        private readonly Vector3[] _roots = new Vector3[2];
        private readonly Vector3[] _reach = new Vector3[2];

        /// <summary>age・left は出してからと残りの秒、velocity は動く速さ（m/s）。</summary>
        public void Draw(VfxPool pool, VfxKit kit, in WindTone tone, FootPose[] feet, int facing, float age, float left, Vector2 velocity)
        {
            float cut = 1f - Mathf.Clamp01(left / CloseSeconds);
            float speed01 = Mathf.Clamp01(velocity.magnitude / 22f);
            float passed = age - _drawnAt;
            bool restart = passed < 0f || passed > 0.25f;
            _drawnAt = age;
            // 打ち下ろしは速く、引き上げはゆっくり。
            float phase = age * Mathf.Lerp(3.2f, 7.5f, speed01);
            for (int side = 0; side < 2; side++)
            {
                bool far = feet[side].Heel.z > feet[1 - side].Heel.z;
                Quaternion target = Frame(feet[side], facing, velocity);
                for (int k = 0; k < Feathers; k++)
                {
                    // 足の向きを 1 枚ずつ少し遅れて追い、ずれた拍子で扇を開いたり閉じたりし、かかとから離れたり寄ったりして浮く。
                    int n = side * Feathers + k;
                    _frames[n] = restart ? target : Quaternion.Slerp(_frames[n], target, 1f - Mathf.Exp(-passed * Follow[k]));
                    Quaternion frame = _frames[n];
                    float own = phase - side * 0.7f - k * 0.55f;
                    float beat = Mathf.Sin(own + 0.45f * Mathf.Sin(own));
                    float degrees = Degrees[k] + beat * Mathf.Lerp(5f, 3f, speed01) * (1f - k) + beat * 1.5f;
                    float away = 1f + 0.16f * Mathf.Sin(own * 0.5f + 1.1f) + 0.25f * speed01;
                    Vector3 at = feet[side].Heel + feet[side].Out * OutShift + frame * new Vector3(Roots[k].x * away, Roots[k].y, 0f);
                    Quaternion turn = frame * Quaternion.AngleAxis(degrees, Vector3.forward);
                    float size = Lengths[k] / MeshLength;
                    Set(pool.Block, tone, Mathf.Clamp01((age - Delay[k]) / OpenSeconds), new Vector4(0.14f * Mathf.Sin(own - 0.9f), 0.06f * Mathf.Sin(own - 1.4f), 0.03f * beat, 0f),
                        new Vector4(cut, far ? 0.85f : 1f, 0.9f * Mathf.Clamp01(1f - age / 0.22f), 0f), age + n * 0.37f);
                    pool.Draw(kit.Wing, kit.Wings, at, turn, Vector3.one * size, far ? -1 : 2);
                    if (k == 0)
                    {
                        _roots[side] = at;
                        _reach[side] = turn * Vector3.right * Lengths[k];
                    }
                }
            }
        }

        // 羽の並ぶ面の向き: +X がかかとの後ろ（外側へ傾ける）、+Y がすねの側。
        private static Quaternion Frame(in FootPose foot, int facing, Vector2 velocity)
        {
            var wind = new Vector3(-velocity.x, -velocity.y, 0f) / 22f;
            Vector3 aim = foot.Back + Vector3.left * (facing * RestPull) + Vector3.ClampMagnitude(wind, 0.45f);
            // 足の外側の向きは、なびいても変えない。
            aim = Vector3.ProjectOnPlane(aim, foot.Out).normalized;
            Vector3 shin = Vector3.ProjectOnPlane(foot.Shin, foot.Out).normalized;
            float room = Vector3.Angle(aim, shin);
            if (room < ShinRoom)
            {
                aim = Vector3.RotateTowards(aim, -shin, (ShinRoom - room) * Mathf.Deg2Rad, 0f).normalized;
            }
            // すねの側を上にする（aim と直角）。
            Vector3 up = Vector3.ProjectOnPlane(shin, aim).normalized;
            Vector3 along = Quaternion.AngleAxis(Vector3.Dot(Vector3.Cross(up, aim), foot.Out) > 0f ? OutDegrees : -OutDegrees, up) * aim;
            Vector3 side = Vector3.ProjectOnPlane(foot.Side, up);
            float hidden = side.sqrMagnitude > 0.1f ? Vector3.Angle(along, side) - SideRoom : 0f;
            if (hidden > 0f)
            {
                along = Vector3.RotateTowards(along, side.normalized, hidden * Mathf.Deg2Rad, 0f).normalized;
            }
            return Quaternion.LookRotation(Vector3.Cross(along, up), up);
        }

        private static void Set(MaterialPropertyBlock block, in WindTone tone, float open, Vector4 bend, Vector4 fade, float flow)
        {
            Colour(block, tone);
            block.SetFloat(OpenId, open);
            block.SetVector(BendId, bend);
            block.SetVector(FadeId, fade);
            block.SetFloat(GlowId, 1.4f);
            block.SetFloat(FlowId, flow);
        }

        private static void Colour(MaterialPropertyBlock block, in WindTone tone)
        {
            block.SetColor(LightId, tone.Light);
            block.SetColor(MidId, tone.Mid);
        }

        /// <summary>散る羽根 1 枚の様子を入れる（apart = ほどけ具合。0 羽根のまま → 1 光の粒になって消える）。</summary>
        internal static void Plume(MaterialPropertyBlock block, in WindTone tone, float apart, float opacity, float flash, float flow)
        {
            Set(block, tone, 1f, Vector4.zero, new Vector4(apart, opacity, flash, 0f), flow);
        }
    }

    /// <summary>
    /// 散る羽根: 翼から放した所にそのまま残り、ゆっくり落ちながら回り、光の粒にほどけて消える（人が動いても付いていかない）。
    /// 放した場所と時刻を覚えておき、毎フレーム、試合の時刻から描き直す（一時停止・スロー・巻き戻しに合う）。
    /// </summary>
    public sealed class FeatherTrail
    {
        /// <summary>1 枚が見えている長さ（秒）。</summary>
        public const float Life = 1.7f;

        // 覚えておく数（これより多く放したら、いちばん古い羽根から消える）。
        private const int Most = 56;

        private struct Feather
        {
            public float Born;
            public Vector3 From;
            public Vector3 Push;
            public float Seed;
            public float Size;
        }

        private readonly List<Feather> _feathers = new List<Feather>(Most);
        private int _released;

        /// <summary>残っている羽根の数。</summary>
        public int Count => _feathers.Count;

        /// <summary>羽根 1 枚の、今の場所（テスト用）。</summary>
        public Vector3 PositionOf(int index, float now) => At(_feathers[index], now - _feathers[index].Born);

        /// <summary>from から 1 枚放す。push は放した勢い（m/s。すぐに弱まる）。</summary>
        public void Release(float now, Vector3 from, Vector3 push, float size = 0.21f)
        {
            if (_feathers.Count == Most)
            {
                _feathers.RemoveAt(0);
            }
            float seed = Mathf.Repeat(++_released * 0.6180340f, 1f);
            _feathers.Add(new Feather { Born = now, From = from, Push = push, Seed = seed, Size = size * Mathf.Lerp(0.72f, 1.12f, Mathf.Repeat(seed * 7.3f, 1f)) });
        }

        /// <summary>時刻 now（秒）で、残っている羽根を描く。時刻が戻った（巻き戻し・リプレイの移動）ら、まだ放していない羽根を消す。</summary>
        public void Draw(VfxPool pool, VfxKit kit, in WindTone tone, float now)
        {
            for (int i = _feathers.Count - 1; i >= 0; i--)
            {
                float age = now - _feathers[i].Born;
                if (age < -0.05f || age > Life)
                {
                    _feathers.RemoveAt(i);
                    continue;
                }
                age = Mathf.Max(0f, age);
                Feather feather = _feathers[i];
                float p = age / Life;
                // 最後の 4 割で、光の粒にほどけながら薄くなる。
                float apart = Mathf.Clamp01((p - 0.58f) / 0.42f);
                float shown = Mathf.Clamp01(age * 12f) * (1f - apart * apart);
                float spin = feather.Seed * 360f + age * Mathf.Lerp(-70f, 70f, Mathf.Repeat(feather.Seed * 5.1f, 1f));
                float roll = age * Mathf.Lerp(120f, 230f, feather.Seed) + feather.Seed * 300f;
                // 面がこちらを向いたときに、一瞬だけ強く光る。
                float facing = Mathf.Abs(Mathf.Cos(roll * Mathf.Deg2Rad));
                WingPainter.Plume(pool.Block, tone, apart, 0.95f * shown, 0.4f * Mathf.Pow(facing, 24f) + 0.8f * Mathf.Clamp01(1f - age * 7f), age + feather.Seed * 7f);
                Quaternion turn = Quaternion.AngleAxis(-55f + 0.35f * spin, Vector3.forward) * Quaternion.AngleAxis(roll, Vector3.right);
                pool.Draw(kit.Plume, kit.Wings, At(feather, age), turn, Vector3.one * feather.Size, 0);
            }
        }

        public void Clear()
        {
            _feathers.Clear();
        }

        private static Vector3 At(in Feather feather, float age)
        {
            // 放した勢いは 0.2 秒ほどで消え、その後は、葉のように左右へ揺れながらゆっくり落ちる。
            float glide = (1f - Mathf.Exp(-age * 5f)) / 5f;
            float sway = Mathf.Sin(age * 3.4f + feather.Seed * 6.283f) - Mathf.Sin(feather.Seed * 6.283f);
            return feather.From + feather.Push * glide + new Vector3(0.07f * sway, -0.30f * age * age / (age + 0.35f), 0f);
        }
    }
}
