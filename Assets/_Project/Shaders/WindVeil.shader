// 透ける風（docs/28 3.2）。背景が透けて見える空気の流れを、薄いもや・やわらかい筋・細い光の線の 3 つを重ねて描く。
// くっきりした三日月（Airerage/WindVfx）と違い、濃い縁取りと削れた形は作らず、どの端もぼかして背景になじませる。
// メッシュの uv は WindVfx と同じ: u = 流れの向き（0 が尾、1 が先）、v = 流れを横切る向き。値は描くたびに VfxPool が渡す。
Shader "Airerage/WindVeil"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R brush, G flow, B lines, A torn)", 2D) = "gray" {}
        _Light ("Light", Color) = (0.9, 1, 0.95, 1)
        _Mid ("Mid", Color) = (0.1, 0.85, 0.78, 1)
        _Flow ("Flow: tile u, tile v, speed, seed", Vector) = (1, 1, 1, 0)
        _Window ("Window: head, tail, head soft, tail soft", Vector) = (1.1, -0.1, 0.2, 0.4)
        _Veil ("Veil: haze, streak, line, body (1 = covers, 0 = adds light)", Vector) = (0.16, 0.4, 0.6, 0.8)
        _Edge ("Edge: inner fade, outer fade, fresnel power, fresnel amount", Vector) = (0.4, 0.4, 1.4, 0)
        _Fade ("Fade: dissolve 0-1, opacity", Vector) = (0, 1, 0, 0)
        _Glow ("Glow", Float) = 1.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+9" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            CBUFFER_START(UnityPerMaterial)
                half4 _Light;
                half4 _Mid;
                float4 _Flow;
                float4 _Window;
                float4 _Veil;
                float4 _Edge;
                float4 _Fade;
                float _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(world);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float u = input.uv.x;
                float v = input.uv.y;
                float slide = _Time.y * _Flow.z;
                float2 p = float2(u * _Flow.x, v * _Flow.y);
                // 流れの向きに長く引き伸ばして、速さを変えて 3 枚を重ねる。
                half haze = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(p.x * 0.45 - slide * 0.45 + _Flow.w, p.y * 0.5 + _Flow.w * 1.7)).g;
                half brush = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(p.x * 0.5 - slide * 0.75 + _Flow.w * 2.3, p.y * 0.8 + 0.31)).r;
                half fine = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(p.x * 0.6 - slide + _Flow.w * 3.1, p.y + 0.57)).b;
                half torn = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(p.x * 0.35 - slide * 0.3, p.y * 0.35 + _Flow.w)).a;

                // どの端も、広くぼかす。
                float head = 1.0 - smoothstep(_Window.x - _Window.z, _Window.x, u);
                float tail = smoothstep(_Window.y, _Window.y + _Window.w, u);
                float across = smoothstep(0.0, max(_Edge.x, 1e-3), v) * smoothstep(1.0, 1.0 - max(_Edge.y, 1e-3), v);
                float mask = input.color.a * head * tail * across;
                // 筒や殻は、こちらを向く面ほど薄い（空気の厚みは、横から見る縁ほど増える）。いちばん外の縁もぼかす。
                float facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                mask *= lerp(1.0, saturate(pow(1.0 - facing, _Edge.z) * 1.35) * smoothstep(0.0, 0.72, facing) * 1.25, _Edge.w);
                // 消えるときは、薄い所からむらになって消える。
                mask *= smoothstep(_Fade.x * 1.5 - 0.5, _Fade.x * 1.5, torn);

                half streak = brush * brush * (0.35 + 0.65 * haze);
                half thick = _Veil.x * (0.3 + 0.7 * haze) + _Veil.y * streak + _Veil.z * fine;
                half alpha = saturate(mask * thick) * _Fade.y;
                half pale = saturate(0.04 + 0.75 * streak + 0.9 * fine);
                // もやは主な色（白い背景の前でも、空気の形が残る）。筋と線だけを光らせる。
                half3 colour = lerp(_Mid.rgb * 0.92, _Light.rgb * _Glow, pale);
                return half4(colour * alpha, alpha * _Veil.w);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
