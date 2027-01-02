using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>風の 3 色（docs/28 3 章）: 白に近い光・主な色・濃い縁。ストックホルダーのコアの色から作る。</summary>
    public readonly struct WindTone
    {
        public readonly Color Light;
        public readonly Color Mid;
        public readonly Color Deep;

        public WindTone(Color light, Color mid, Color deep)
        {
            Light = light;
            Mid = mid;
            Deep = deep;
        }

        /// <summary>主な色 mid から、光（色味を少し残した白）と縁（暗く、青の側へ寄せた色）を決める。</summary>
        public static WindTone From(Color mid)
        {
            Vector3 lab = OkLab.From(mid);
            Vector3 light = new Vector3(Mathf.Max(0.97f, lab.x), lab.y * 0.22f, lab.z * 0.22f);
            Vector3 deep = new Vector3(lab.x * 0.42f, lab.y * 0.62f, lab.z * 0.62f - 0.025f);
            return new WindTone(OkLab.ToColor(light), mid, OkLab.ToColor(deep));
        }

        /// <summary>主な色を other へ寄せた 3 色。</summary>
        public WindTone Toward(Color other, float amount)
        {
            return From(OkLab.ToColor(Vector3.Lerp(OkLab.From(Mid), OkLab.From(other), amount)));
        }
    }

    /// <summary>風の 1 枚の描き方。初めの値は「くっきりした三日月」。</summary>
    public struct WindSheet
    {
        /// <summary>筆の跡の絵の、流れの向き・横切る向きのくり返しと、流れる速さ（絵の幅/秒）、絵の位置のずれ。</summary>
        public Vector4 Flow;

        /// <summary>見せる所の先・尾（u）と、その境目のやわらかさ。</summary>
        public float Head, Tail, HeadSoft, TailSoft;

        /// <summary>削る量（0 → 1 で消える）・かすれ具合・内側の消え方・外側の縁の白さ。</summary>
        public float Cut, Rough, Inner, Rim;

        /// <summary>外側の縁のぼかし・フレネルの鋭さと効き・不透明度・いちばん明るい段の光。</summary>
        public float Outer, FresnelPower, Fresnel, Opacity, Glow;

        /// <summary>白く光り始める厚み（大きいほど白い所が減る）。</summary>
        public float Shine;

        /// <summary>いちばん薄い所の不透明度。</summary>
        public float Thin;

        public int Order;

        public static WindSheet Default => new WindSheet
        {
            Flow = new Vector4(1f, 1.6f, 2f, 0f), Head = 1.1f, Tail = -0.1f, HeadSoft = 0.05f, TailSoft = 0.45f, Cut = 0f, Rough = 0.75f, Inner = 0.7f, Rim = 1f,
            Outer = 0.05f, FresnelPower = 2f, Fresnel = 0f, Opacity = 1f, Glow = 1.7f, Shine = 0.6f, Thin = 0.32f,
        };
    }

    /// <summary>
    /// 透ける風の 1 枚の描き方（Airerage/WindVeil。docs/28 3.2）。体を包む竜巻・殻・風の帯のように、広い所を覆う風に使う（ユーザーの要望、
    /// 2026-12-25: 背景と混ざるように）。くっきりした三日月は WindSheet。
    /// </summary>
    public struct WindVeil
    {
        /// <summary>絵の、流れの向き・横切る向きのくり返しと、流れる速さ（絵の幅/秒）、絵の位置のずれ。</summary>
        public Vector4 Flow;

        /// <summary>見せる所の先・尾（u）と、その境目のやわらかさ。</summary>
        public float Head, Tail, HeadSoft, TailSoft;

        /// <summary>薄いもや・やわらかい筋・細い光の線の濃さと、背景を覆う割合（0 なら光を足すだけ）。</summary>
        public float Haze, Streak, Line, Body;

        /// <summary>内側・外側の縁のぼかしの幅（v）と、フレネルの鋭さ・効き。</summary>
        public float Inner, Outer, FresnelPower, Fresnel;

        /// <summary>消える進み具合（0 → 1）と、全体の濃さ。</summary>
        public float Cut, Opacity;

        public float Glow;
        public int Order;

        public static WindVeil Default => new WindVeil
        {
            Flow = new Vector4(1f, 1f, 1.6f, 0f), Head = 1.1f, Tail = -0.1f, HeadSoft = 0.25f, TailSoft = 0.45f, Haze = 0.16f, Streak = 0.42f, Line = 0.6f, Body = 0.9f,
            Inner = 0.4f, Outer = 0.4f, FresnelPower = 1.4f, Fresnel = 0f, Cut = 0f, Opacity = 1f, Glow = 1.25f, Order = 1,
        };
    }

    /// <summary>風のメッシュを、材質の値を入れて 1 枚ずつ描く（docs/28 3 章）。</summary>
    public static class WindPainter
    {
        private static readonly int LightId = Shader.PropertyToID("_Light");
        private static readonly int MidId = Shader.PropertyToID("_Mid");
        private static readonly int DeepId = Shader.PropertyToID("_Deep");
        private static readonly int FlowId = Shader.PropertyToID("_Flow");
        private static readonly int WindowId = Shader.PropertyToID("_Window");
        private static readonly int ShapeId = Shader.PropertyToID("_Shape");
        private static readonly int EdgeId = Shader.PropertyToID("_Edge");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");
        private static readonly int ShineId = Shader.PropertyToID("_Shine");
        private static readonly int ThinId = Shader.PropertyToID("_Thin");
        private static readonly int AgeId = Shader.PropertyToID("_Age");
        private static readonly int ReachId = Shader.PropertyToID("_Reach");
        private static readonly int DriftId = Shader.PropertyToID("_Drift");
        private static readonly int VeilId = Shader.PropertyToID("_Veil");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        public static void Draw(VfxPool pool, VfxKit kit, Mesh mesh, in WindSheet sheet, in WindTone tone, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (sheet.Cut >= 1f || sheet.Opacity <= 0.01f)
            {
                return;
            }
            MaterialPropertyBlock block = pool.Block;
            block.SetColor(LightId, tone.Light);
            block.SetColor(MidId, tone.Mid);
            block.SetColor(DeepId, tone.Deep);
            block.SetVector(FlowId, sheet.Flow);
            block.SetVector(WindowId, new Vector4(sheet.Head, sheet.Tail, sheet.HeadSoft, sheet.TailSoft));
            block.SetVector(ShapeId, new Vector4(sheet.Cut, sheet.Rough, sheet.Inner, sheet.Rim));
            block.SetVector(EdgeId, new Vector4(sheet.Outer, sheet.FresnelPower, sheet.Fresnel, sheet.Opacity));
            block.SetFloat(GlowId, sheet.Glow);
            block.SetFloat(ShineId, sheet.Shine);
            block.SetFloat(ThinId, sheet.Thin);
            pool.Draw(mesh, kit.Wind, position, rotation, scale, sheet.Order);
        }

        /// <summary>透ける風を 1 枚描く。</summary>
        public static void Veil(VfxPool pool, VfxKit kit, Mesh mesh, in WindVeil veil, in WindTone tone, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (veil.Cut >= 1f || veil.Opacity <= 0.01f)
            {
                return;
            }
            MaterialPropertyBlock block = pool.Block;
            block.SetColor(LightId, tone.Light);
            block.SetColor(MidId, tone.Mid);
            block.SetVector(FlowId, veil.Flow);
            block.SetVector(WindowId, new Vector4(veil.Head, veil.Tail, veil.HeadSoft, veil.TailSoft));
            block.SetVector(VeilId, new Vector4(veil.Haze, veil.Streak, veil.Line, veil.Body));
            block.SetVector(EdgeId, new Vector4(veil.Inner, veil.Outer, veil.FresnelPower, veil.Fresnel));
            block.SetVector(FadeId, new Vector4(veil.Cut, veil.Opacity, 0f, 0f));
            block.SetFloat(GlowId, veil.Glow);
            pool.Draw(mesh, kit.Veil, position, rotation, scale, veil.Order);
        }

        /// <summary>散るかけら。age は 0〜1、forward は +X の側へ寄せる割合。</summary>
        public static void Shards(VfxPool pool, VfxKit kit, in WindTone tone, Vector3 position, Quaternion rotation, float age, float reach, float size, float start,
            float forward, Vector3 drift, float flip = 1f)
        {
            if (age <= 0f || age >= 1f)
            {
                return;
            }
            MaterialPropertyBlock block = pool.Block;
            block.SetColor(LightId, tone.Light);
            block.SetColor(MidId, tone.Mid);
            block.SetFloat(AgeId, age);
            block.SetVector(ReachId, new Vector4(reach, size, start, forward));
            block.SetVector(DriftId, drift);
            block.SetFloat(GlowId, 1.7f);
            pool.Draw(kit.Shards2D, kit.Shards, position, rotation, new Vector3(flip, 1f, 1f), 4);
        }
    }
}
