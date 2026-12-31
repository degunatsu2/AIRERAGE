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
    }

    /// <summary>
    /// 光の翼（STORM RUNNER の R「キャッスルインジエアー」。docs/28 3.4）: かかとの後ろに、硬い骨組みを 1 本ずつ（1 対）。その外に少し離れて、光の粒でできた
    /// 羽が上と下に 1 組ずつ浮く（2 対。2026-12-31 のユーザーの要望）。
    /// 立っているときは後ろの上へ開き、速く動くほど進む向きの逆へなびく。足の向きにも少し付いて回る。羽は骨組みに遅れて付いていく（つながっていない）。
    /// 散る羽根は FeatherTrail（放した場所に残って消える）。
    /// </summary>
    public sealed class WingPainter
    {
        private static readonly int LightId = Shader.PropertyToID("_Light");
        private static readonly int MidId = Shader.PropertyToID("_Mid");
        private static readonly int DeepId = Shader.PropertyToID("_Deep");
        private static readonly int OpenId = Shader.PropertyToID("_Open");
        private static readonly int BendId = Shader.PropertyToID("_Bend");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int FlowId = Shader.PropertyToID("_Flow");

        // 暗い面の色（主な色から青へ寄せる）。
        private static readonly Color TipColor = new Color(0.02f, 0.18f, 0.52f);

        /// <summary>開くまで・消え始めてから消えるまで（秒）。</summary>
        public const float OpenSeconds = 0.5f;
        public const float CloseSeconds = 0.4f;

        // 大きさ（メッシュの長さ 1 が何 m か。上の羽の先までは、この 1.2 倍）。
        private const float NearSize = 0.53f;
        private const float FarSize = 0.45f;

        // 立っているときの翼の向き（後ろを 0 度、上を 90 度とした、メッシュの +X の向き）。
        private const float RestAngle = 21f;

        /// <summary>羽の組の数（足 1 つにつき。上と下）。</summary>
        public const int Sets = 2;

        // 羽の組の置き方（メッシュの長さで）: 真ん中の羽の付け根の場所（骨組みから離れた所）、向き、大きさ、骨組みに付いていく速さ（小さいほど遅れる）。
        private static readonly Vector2[] SetAt = { new Vector2(0.375f, 0.225f), new Vector2(0.300f, -0.185f) };
        private static readonly float[] SetDegrees = { 14f, -28f };
        private static readonly float[] SetSize = { 1f, 0.68f };
        private static readonly float[] SetFollow = { 10f, 7.5f };

        private readonly float[] _angles = new float[2];
        private readonly float[] _setAngles = new float[2 * Sets];
        private float _drawnAt = float.NegativeInfinity;

        /// <summary>この足（0 左、1 右）の上の羽のあたり（羽根を放す所。最後に描いた形から）。t は付け根 0 → 先 1。</summary>
        public Vector3 PointOn(int side, float t) => _roots[side] + _reach[side] * t;

        private readonly Vector3[] _roots = new Vector3[2];
        private readonly Vector3[] _reach = new Vector3[2];

        /// <summary>age・left は出してからと残りの秒、velocity は動く速さ（m/s）。</summary>
        public void Draw(VfxPool pool, VfxKit kit, in WindTone tone, FootPose[] feet, int facing, float age, float left, Vector2 velocity)
        {
            float open = Mathf.Clamp01(age / OpenSeconds);
            float cut = 1f - Mathf.Clamp01(left / CloseSeconds);
            float speed01 = Mathf.Clamp01(velocity.magnitude / 22f);
            float passed = age - _drawnAt;
            bool restart = passed < 0f || passed > 0.25f;
            _drawnAt = age;
            // 打ち下ろしは速く、引き上げはゆっくり。
            float phase = age * Mathf.Lerp(3.2f, 7.5f, speed01);
            for (int side = 0; side < 2; side++)
            {
                // 手前（カメラの側）の足は、画面の奥行きで決める（向きで左右の足が入れ替わる）。
                bool far = feet[side].Heel.z > feet[1 - side].Heel.z;
                float target = Aim(feet[side].Back, facing, velocity);
                _angles[side] = restart ? target : Mathf.LerpAngle(_angles[side], target, 1f - Mathf.Exp(-passed * 18f));
                float size = far ? FarSize : NearSize;
                float opacity = far ? 0.85f : 1f;
                var scale = new Vector3(-size * facing, size, size);
                Vector3 root = feet[side].Heel;

                // 骨組み（足に付いて回る。羽ばたかない）。
                Set(pool.Block, tone, open, Vector4.zero, new Vector4(cut, opacity, 0.9f * Mathf.Clamp01(1f - age / 0.22f), 0f), age);
                Quaternion turn = Turn(_angles[side] + (far ? 10f : 0f), facing, far);
                pool.Draw(kit.WingFrame, kit.Wings, root, turn, scale, far ? -2 : 1);

                for (int k = 0; k < Sets; k++)
                {
                    // 羽: 骨組みの向きを少し遅れて追い、上と下で違う拍子に羽ばたき、骨組みから離れたり寄ったりして浮く。
                    int n = side * Sets + k;
                    _setAngles[n] = restart ? target : Mathf.LerpAngle(_setAngles[n], target, 1f - Mathf.Exp(-passed * SetFollow[k]));
                    float own = phase - side * 0.7f - k * 0.9f;
                    float beat = Mathf.Sin(own + 0.45f * Mathf.Sin(own));
                    float degrees = _setAngles[n] + (far ? 10f : 0f) + beat * Mathf.Lerp(7f, 4f, speed01) * (k == 0 ? 1f : -0.8f);
                    Quaternion set = Turn(degrees, facing, far);
                    float away = 1f + 0.10f * Mathf.Sin(own * 0.5f + 1.1f) + 0.12f * speed01;
                    Vector3 at = root + set * Vector3.Scale(SetAt[k] * away, scale);
                    Set(pool.Block, tone, open, new Vector4(0.10f * Mathf.Sin(own - 0.9f), 0.05f * Mathf.Sin(own - 1.4f), 0.04f + 0.04f * beat, 0f),
                        new Vector4(cut, opacity, 0.9f * Mathf.Clamp01(1f - age / 0.22f), 0f), age + n * 0.37f);
                    pool.Draw(kit.Wing, kit.Wings, at, set * Quaternion.AngleAxis(-SetDegrees[k] * facing, Vector3.forward), scale * SetSize[k], far ? -1 : 2);
                    if (k == 0)
                    {
                        _roots[side] = at;
                        _reach[side] = set * new Vector3(-size * facing * 0.8f, size * 0.28f, 0f);
                    }
                }
            }
        }

        // 後ろ（−facing）へ伸ばす。メッシュは +X が先、+Y が上なので、左右の向きは大きさの符号で裏返す。
        private static Quaternion Turn(float degrees, int facing, bool far)
        {
            return Quaternion.AngleAxis(-degrees * facing, Vector3.forward) * Quaternion.AngleAxis((far ? 16f : -12f) * facing, Vector3.up);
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

        // 翼の向き（度。後ろが 0、上が 90）。
        private static float Aim(Vector3 back, int facing, Vector2 velocity)
        {
            var rest = new Vector2(Mathf.Cos(RestAngle * Mathf.Deg2Rad), Mathf.Sin(RestAngle * Mathf.Deg2Rad));
            var foot = new Vector2(-back.x * facing, back.y);
            var wind = new Vector2(velocity.x * facing, -velocity.y) / 11f;
            Vector2 aim = rest + foot * 0.35f + Vector2.ClampMagnitude(wind, 1.8f);
            // 前（体の側）へは倒れない。足を通り抜けて見えるのを防ぐ。
            float degrees = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            return Mathf.Clamp(degrees, -80f, 62f);
        }

        private static void Colour(MaterialPropertyBlock block, in WindTone tone)
        {
            block.SetColor(LightId, tone.Light);
            block.SetColor(MidId, tone.Mid);
            block.SetColor(DeepId, Color.Lerp(tone.Mid, TipColor, 0.8f));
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
        public void Release(float now, Vector3 from, Vector3 push, float size = 0.32f)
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
