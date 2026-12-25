using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>
    /// 光の翼（STORM RUNNER の R「キャッスルインジエアー」。docs/28 3.4）: 1 対 2 枚。横から見た鳥のように、手前の翼は後ろの上へ、奥の翼は
    /// その前の上へ開いて「V」になる。速く動くほど後ろへ倒れて少したたみ、止まっているとゆっくり羽ばたく。舞う羽根が後ろへ流れる。
    /// </summary>
    public static class WingPainter
    {
        private static readonly int LightId = Shader.PropertyToID("_Light");
        private static readonly int MidId = Shader.PropertyToID("_Mid");
        private static readonly int DeepId = Shader.PropertyToID("_Deep");
        private static readonly int OpenId = Shader.PropertyToID("_Open");
        private static readonly int BendId = Shader.PropertyToID("_Bend");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");

        // 羽根の先の色（主な色から青へ抜ける）。
        private static readonly Color TipColor = new Color(0.16f, 0.42f, 0.95f);

        private const float OpenSeconds = 0.55f;
        private const float NearSize = 2.1f;
        private const float FarSize = 1.75f;

        /// <summary>back は背中の付け根、age・left は秒、speed01 は動く速さ（0〜1）。</summary>
        public static void Draw(VfxPool pool, VfxKit kit, in WindTone tone, Vector3 back, int facing, float age, float left, float speed01)
        {
            float open = Mathf.Clamp01(age / OpenSeconds);
            float cut = 1f - Mathf.Clamp01(left / 0.55f);
            // 打ち下ろしは速く、引き上げはゆっくり。
            float phase = age * Mathf.Lerp(2.6f, 5.2f, speed01);
            float beat = Mathf.Sin(phase + 0.45f * Mathf.Sin(phase));
            float lag = Mathf.Sin(phase - 0.9f + 0.45f * Mathf.Sin(phase - 0.9f));
            float swing = Mathf.Lerp(7f, 5f, speed01);
            float unfold = open * Mathf.Lerp(1f, 0.80f, speed01);
            float rise = Overshoot(open);
            for (int side = 0; side < 2; side++)
            {
                bool far = side == 0;
                // 前の縁の向き（右を向いたときの、後ろを 180 度とした角度）。
                float rest = far ? Mathf.Lerp(120f, 150f, speed01) : Mathf.Lerp(164f, 180f, speed01);
                float degrees = Mathf.Lerp(rest + 46f, rest, rise) + swing * beat * (far ? 0.8f : 1f);
                float size = (far ? FarSize : NearSize) * Mathf.Lerp(0.55f, 1f, rise);
                MaterialPropertyBlock block = pool.Block;
                block.SetColor(LightId, tone.Light);
                block.SetColor(MidId, tone.Mid);
                block.SetColor(DeepId, Color.Lerp(tone.Mid, TipColor, 0.6f));
                block.SetFloat(OpenId, unfold);
                // メッシュは後ろ向き（−X）へ裏返して描くので、しなりの向きも逆になる。
                block.SetVector(BendId, new Vector4(-0.05f * lag, -0.16f * lag, 0f, 0f));
                block.SetVector(FadeId, new Vector4(cut, far ? 0.72f : 0.95f, 0f, 0f));
                block.SetFloat(GlowId, 1.4f);
                Quaternion turn = Quaternion.AngleAxis((degrees - 180f) * facing, Vector3.forward) * Quaternion.AngleAxis((far ? 20f : -10f) * facing, Vector3.up);
                Vector3 root = back + new Vector3((far ? 0.05f : 0f) * facing, far ? 0.04f : 0f, far ? 0.42f : 0.30f);
                pool.Draw(kit.Wing, kit.Wings, root, turn, new Vector3(-size * facing, size, size), far ? -1 : 0);
            }
            Plumes(pool, kit, tone, back, facing, age, left, speed01);
        }

        // 舞う羽根: 翼から離れて、回りながらゆっくり落ちる。1 枚ずつ、出る所・速さ・回り方を変える。
        private static void Plumes(VfxPool pool, VfxKit kit, in WindTone tone, Vector3 back, int facing, float age, float left, float speed01)
        {
            const int count = 5;
            const float life = 1.5f;
            for (int i = 0; i < count; i++)
            {
                float time = (age - 0.35f) / life + i / (float)count;
                int lap = Mathf.FloorToInt(time);
                if (lap < 1)
                {
                    continue;
                }
                float p = time - lap;
                float a = Mathf.Repeat(lap * 0.618f + i * 0.382f, 1f);
                float b = Mathf.Repeat(lap * 0.755f + i * 0.569f, 1f);
                float drift = p * life;
                var at = new Vector3(
                    -(0.6f + 1.1f * a + drift * Mathf.Lerp(0.25f, 2.6f, speed01)) * facing + 0.16f * Mathf.Sin(age * 3f + i * 2f),
                    0.95f - 0.8f * a - drift * 0.55f + 0.07f * Mathf.Sin(age * 4.4f + i), 0.35f);
                float shown = Mathf.Clamp01(p * 6f) * Mathf.Clamp01((1f - p) * 2.2f) * Mathf.Clamp01(left * 2f);
                MaterialPropertyBlock block = pool.Block;
                block.SetColor(LightId, tone.Light);
                block.SetColor(MidId, tone.Mid);
                block.SetColor(DeepId, tone.Mid);
                block.SetFloat(OpenId, 1f);
                block.SetVector(BendId, new Vector4(0.25f * Mathf.Sin(age * 5f + i), 0f, 0f, 0f));
                block.SetVector(FadeId, new Vector4(0f, 0.8f * shown, 0f, 0f));
                block.SetFloat(GlowId, 1.4f);
                Quaternion turn = Quaternion.AngleAxis((200f + 90f * b + 50f * Mathf.Sin(age * 2.4f + i * 1.7f)) * facing, Vector3.forward)
                    * Quaternion.AngleAxis(age * 130f + 80f * i, Vector3.right);
                float size = Mathf.Lerp(0.24f, 0.36f, b);
                pool.Draw(kit.Plume, kit.Wings, back + at, turn, new Vector3(size, size, size), 0);
            }
        }

        // 行きすぎてから落ち着く（0 → 1）。
        private static float Overshoot(float t)
        {
            float rest = Mathf.Clamp01(t) - 1f;
            return 1f + 2.0f * rest * rest * rest + 1.0f * rest * rest;
        }
    }
}
