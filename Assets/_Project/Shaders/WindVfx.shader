// アニメ調の風（docs/28 3 章）。三日月・帯・筒・円すい・板のどのメッシュにも貼る。メッシュの uv は、u = 流れの向き（0 が尾、1 が先）、
// v = 流れを横切る向き（0 が内側、1 が外側の縁）。
// - 形: 筆の跡の絵（VfxNoise の R）を流れの向きに流し、薄い所から削る。削る量を増やすと、ちぎれながら消える。
// - 色: 濃い縁 → 主な色 → 白に近い光の 3 段。白は外側の縁と流れの筋だけ、内側ほど透ける。縁が濃いので、明るい空の前でも形が分かる。
// - 光: いちばん明るい段だけ 1 より明るくして、画面のにじみ（ブルーム）を出す。
// 値は描くたびに VfxPool が渡す（MaterialPropertyBlock）。
Shader "Airerage/WindVfx"
{
    Properties
    {
        [NoScaleOffset] _Noise ("Noise (R brush, G flow, B lines, A torn)", 2D) = "gray" {}
        _Light ("Light", Color) = (0.9, 1, 0.95, 1)
        _Mid ("Mid", Color) = (0.1, 0.85, 0.78, 1)
        _Deep ("Deep", Color) = (0.02, 0.3, 0.34, 1)
        _Flow ("Flow: tile u, tile v, speed, seed", Vector) = (1, 1, 1, 0)
        _Window ("Window: head, tail, head soft, tail soft", Vector) = (1.1, -0.1, 0.05, 0.4)
        _Shape ("Shape: cut, rough, inner fade, rim", Vector) = (0, 0.6, 0.6, 0.6)
        _Edge ("Edge: outer fade, fresnel power, fresnel amount, opacity", Vector) = (0.06, 2, 0, 1)
        _Glow ("Glow", Float) = 1.8
        _Shine ("Shine: how thick a part must be to turn white", Float) = 0.62
        _Thin ("Opacity of the thinnest parts", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
                half4 _Deep;
                float4 _Flow;
                float4 _Window;
                float4 _Shape;
                float4 _Edge;
                float _Glow;
                float _Shine;
                float _Thin;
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
                float2 p = float2(u * _Flow.x - slide + _Flow.w, v * _Flow.y + _Flow.w * 1.73);
                half4 near = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p);
                half4 far = SAMPLE_TEXTURE2D(_Noise, sampler_Noise, float2(p.x * 0.55 + 0.31 - slide * 0.2, p.y * 0.8 + 0.17));
                half brush = saturate(near.r * 0.75 + far.g * 0.55 - 0.12);
                // 絵が細かくなりすぎる所（筒や殻の縁）は、ならしてざらつきを消す。
                float2 fine = fwidth(float2(u * _Flow.x, v * _Flow.y));
                half blur = saturate((max(fine.x, fine.y) - 0.012) * 45.0);
                brush = lerp(brush, 0.55, blur);
                half torn = lerp(far.a, 0.5, blur);

                // 流れの中で見せる所（先は鋭く、尾は長く消える）。
                float head = 1.0 - smoothstep(_Window.x - _Window.z, _Window.x, u);
                float tail = smoothstep(_Window.y, _Window.y + _Window.w, u);
                float across = smoothstep(0.0, max(_Shape.z, 1e-3), v) * smoothstep(1.0, 1.0 - max(_Edge.x, 1e-3), v);
                float mask = input.color.a * head * tail * across;
                float facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                mask *= lerp(1.0, saturate(pow(1.0 - facing, _Edge.y) * 1.6) * smoothstep(0.0, 0.26, facing), _Edge.z);

                // 薄い所ほど、筆の跡のない所から先に削れる。
                float body = mask - (1.0 - brush) * _Shape.y * (1.15 - 0.55 * mask) - _Shape.x * (0.55 + 0.75 * torn);
                float soft = 0.05 + 2.0 * fwidth(body);
                float alpha = smoothstep(0.0, soft, body);

                // 白く光るのは、外側の縁（rim）と流れの筋だけ。面は主な色のまま、薄い所・内側ほど透ける。
                float rim = smoothstep(1.0 - _Edge.x - 0.42, 1.0 - _Edge.x - 0.04, v) * _Shape.w;
                float grain = near.b * 0.5 + max(near.r - 0.62, 0.0) * 0.9;
                float tone = saturate(body) * (0.42 + 0.42 * rim + grain);
                half3 colour = lerp(_Deep.rgb, _Mid.rgb, smoothstep(0.02, 0.20, tone));
                half shine = smoothstep(_Shine, _Shine + 0.16, tone);
                colour = lerp(colour, _Light.rgb * _Glow, shine);
                alpha *= _Edge.w * lerp(_Thin, 1.0, smoothstep(0.08, 0.50, tone));
                return half4(colour * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
